"""Scheduler invariants and deterministic HTTP/1.1 fixtures on loopback only."""

from collections import Counter
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import hashlib
import json
from types import SimpleNamespace
import os
from pathlib import Path
import random
import re
import subprocess
import sys
import tempfile
from threading import Lock, Thread
import time
import unittest

SRC = Path(__file__).resolve().parents[1] / "src"
sys.path.insert(0, str(SRC))
from range_plan import MIB, RangePlan  # noqa: E402


from range_cache import RangeCache, UnsafeResume  # noqa: E402


class CacheTest(unittest.TestCase):
    def test_v22_fixed_blocks_and_prefix(self):
        with tempfile.TemporaryDirectory() as tmp:
            data = os.urandom(3 * MIB + 1)
            target = Path(tmp) / "legacy.mp4"
            legacy = target.with_suffix(".mp4.part")
            legacy.write_bytes(data[:700000])
            remote = SimpleNamespace(
                size=len(data),
                validator='"v1"',
                sample=lambda p, n: data[p : p + n],
                limit=16,
            )
            info = {"id": "demo", "format_id": "auto"}
            block = MIB // 2
            raw = json.dumps(
                [target.name, len(data), block, remote.validator, "demo", "auto"],
                ensure_ascii=True,
            ).encode()
            path = target.parent / (
                ".streamlet-" + hashlib.sha256(raw).hexdigest()[:24]
            )
            path.mkdir()
            (path / "00001.part").write_bytes(data[block : 2 * block])
            (path / "00004.part").write_bytes(data[4 * block : 5 * block])

            def silent(*a, **kw):
                pass

            cache = RangeCache(target, legacy, info, remote, silent)
            plan = RangePlan(len(data), cache.extents, 16)
            self.assertEqual(plan.received, 3 * block)
            while True:
                p, _ = plan.claim()
                if not p:
                    break
                cache.part(p.start).write_bytes(data[p.start : p.end])
                plan.commit(p, plan.reserve(p, p.size))
            cache.assemble(plan, silent)
            self.assertTrue(target.read_bytes() == data)
            self.assertFalse(legacy.exists())
            self.assertFalse(path.exists())

    def test_modified_cache_is_preserved(self):
        with tempfile.TemporaryDirectory() as tmp:
            target = Path(tmp) / "demo.mp4"
            remote = SimpleNamespace(size=MIB, validator='"v1"', limit=16)
            source = target.with_suffix(".part")
            cache = RangeCache(target, source, {}, remote, print)
            cache.part(0).write_bytes(b"n" * MIB)
            cache = RangeCache(target, source, {}, remote, print)
            plan = RangePlan(MIB, cache.extents, 16)
            cache.part(0).write_bytes(b"x")
            with self.assertRaises(UnsafeResume):
                cache.assemble(plan, print)
            self.assertFalse(target.exists())
            self.assertTrue(cache.part(0).exists())


class PolicyTest(unittest.TestCase):
    def test_initial_budget(self):
        for size, limit, expected in [
            (MIB, 16, 2),
            (8 * MIB, 16, 16),
            (80 * MIB, 40, 32),
            (123, 16, 2),
        ]:
            plan = RangePlan(size, [], limit, strict=True)
            self.assertEqual(plan.parallelism, expected)
        self.assertEqual(RangePlan(8 * MIB, [(0, 8 * MIB)], 16).parallelism, 0)

    def test_live_tail(self):
        plan = RangePlan(12 * MIB, [], 2)
        slow, _ = plan.claim()
        fast, _ = plan.claim()
        self.assertEqual(plan.claim(), (None, None))
        plan.commit(slow, plan.reserve(slow, 65536))
        outstanding = plan.reserve(slow, 65536)
        plan.commit(fast, plan.reserve(fast, fast.size))
        before = slow.available
        helper, donor = plan.claim()
        self.assertIs(donor, slow)
        self.assertEqual(helper.start, slow.end)
        self.assertEqual(helper.size, before // 2)
        self.assertEqual(slow.available, before - before // 2)
        plan.commit(slow, outstanding)
        self.assertEqual(slow.cursor, 131072)

    def test_unclaimed_neighbor(self):
        plan = RangePlan(8 * MIB, [(MIB, 2 * MIB), (3 * MIB, 4 * MIB)], 2)
        p, donor = plan.claim(2 * MIB)
        self.assertEqual(p.start, 2 * MIB)
        self.assertIsNone(donor)

    def test_permutations(self):
        rnd = random.Random(2026)
        for _ in range(80):
            n = rnd.randrange(1, 96) * MIB + rnd.randrange(1024)
            plan = RangePlan(
                n, [(0, n // 8), (n // 2, n // 2 + 137)], rnd.randint(2, 32)
            )
            active = []
            while plan.received < n:
                while True:
                    p, _ = plan.claim()
                    if not p:
                        break
                    active.append(p)
                self.assertLessEqual(len(active), plan.limit)
                p = rnd.choice(active)
                plan.commit(p, plan.reserve(p, rnd.randrange(1, MIB)))
                if p.state == "done":
                    active.remove(p)
            cursor = 0
            for p in sorted(plan.parts, key=lambda p: p.start):
                self.assertEqual(p.start, cursor)
                self.assertEqual(p.size, p.got)
                cursor = p.end
            self.assertEqual(cursor, n)


class Fixture(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *args):
        pass

    def do_GET(self):
        match = re.fullmatch(r"bytes=(\d+)-(\d*)", self.headers.get("Range", ""))
        data = self.server.data
        left = int(match[1]) if match else 0
        right = int(match[2]) if match and match[2] else len(data) - 1
        body = match and right - left > 4096
        reject = False
        if body:
            with self.server.guard:
                self.server.times.append(time.monotonic())
                self.server.calls.append((left, right, self.client_address[1]))
                if self.path == "/busy.mp4" and len(self.server.calls) == 1:
                    reject = True
        if reject:
            self.send_response(429)
            self.send_header("Content-Length", "0")
            self.send_header("Retry-After", "1")
            self.end_headers()
            return
        self.send_response(206 if match else 200)
        self.send_header("Content-Type", "video/mp4")
        self.send_header("Content-Length", str(right - left + 1))
        if match:
            self.send_header("Content-Range", f"bytes {left}-{right}/{len(data)}")
        changed = body and self.path == "/changed.mp4"
        self.send_header("ETag", '"v2"' if changed else '"v1"')
        self.end_headers()
        try:
            for i in range(left, right + 1, 32768):
                self.wfile.write(data[i : min(i + 32768, right + 1)])
                if body and left == 0:
                    time.sleep(0.007)
        except OSError:
            self.close_connection = True


class TransferTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.server = ThreadingHTTPServer(("127.0.0.1", 0), Fixture)
        cls.server.data = os.urandom(8 * MIB + 201)
        cls.server.guard = Lock()
        Thread(target=cls.server.serve_forever, daemon=True).start()

    @classmethod
    def tearDownClass(cls):
        cls.server.shutdown()
        cls.server.server_close()

    def download(self, name, success=True):
        self.server.calls = []
        self.server.times = []
        with tempfile.TemporaryDirectory() as tmp:
            job = dict(
                Url=f"http://127.0.0.1:{self.server.server_port}/{name}.mp4",
                Mode="Auto",
                Folder=tmp,
                Fragments=1,
                HttpConnections=2,
                Language="en",
            )
            env = {
                k: v for k, v in os.environ.items() if not k.lower().endswith("_proxy")
            }
            env["NO_PROXY"] = "127.0.0.1"
            run = subprocess.run(
                [sys.executable, "-I", "-B", "-X", "utf8", str(SRC / "worker.py")],
                input=json.dumps(job).encode(),
                stdout=subprocess.PIPE,
                env=env,
                timeout=55,
            )
            events = [json.loads(line) for line in run.stdout.splitlines()]
            self.assertEqual(run.returncode == 0, success, events[-3:])
            if success:
                self.assertEqual(events[-1]["kind"], "file")
                self.assertTrue(
                    Path(events[-1]["path"]).read_bytes() == self.server.data
                )
            else:
                self.assertFalse(any(Path(tmp).glob("*.mp4")))
            return events

    def test_skew_and_keepalive(self):
        events = self.download("skew")
        rows = {
            p["index"]: p for e in events if e["kind"] == "parts" for p in e["parts"]
        }
        self.assertGreater(len(rows), 2)
        self.assertTrue(all(p["state"] == "done" for p in rows.values()))
        self.assertEqual(sum(p["total"] for p in rows.values()), len(self.server.data))
        connections = Counter(port for _, _, port in self.server.calls)
        self.assertGreater(max(connections.values()), 1, self.server.calls)
        print(
            "Dynamic ranges:",
            len(rows),
            "requests per TCP connection:",
            sorted(connections.values()),
            flush=True,
        )

    def test_busy(self):
        events = self.download("busy")
        self.assertGreaterEqual(self.server.times[-1] - self.server.times[0], 0.9)
        self.assertTrue(any(e["kind"] == "warn" and "429" in e["text"] for e in events))
        self.assertTrue(any(e["kind"] == "parts" and e["limit"] == 1 for e in events))

    def test_changed(self):
        events = self.download("changed", success=False)
        self.assertFalse(any(e.get("method") == "HTTP" for e in events))
        self.assertIn("changed", events[-1]["text"])


if __name__ == "__main__":
    unittest.main(verbosity=2)
