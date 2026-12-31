"""Offline transfer regression tests for Streamlet. Uses synthetic bytes only."""

from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import os
import sys
import json
import re
import subprocess
import tempfile
import threading
from pathlib import Path
import time

payload = os.urandom(4 * 1024 * 1024 + 132991)
calls = []
root = Path(__file__).resolve().parent.parent / "src"


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        match = re.fullmatch(r"bytes=(\d+)-(\d*)", self.headers.get("Range", ""))
        partial = match is not None and self.path != "/single.mp4"
        start = int(match[1]) if partial else 0
        end = int(match[2]) if partial and match[2] else len(payload) - 1
        if partial:
            calls.append((start, end))
        self.send_response(206 if partial else 200)
        self.send_header("Content-Type", "video/mp4")
        self.send_header("Content-Length", str(end - start + 1))
        if partial:
            self.send_header("Content-Range", f"bytes {start}-{end}/{len(payload)}")
        if self.path != "/novalidator.mp4":
            self.send_header("ETag", '"v1"')
        self.end_headers()
        try:
            for i in range(start, end + 1, 16384):
                self.wfile.write(payload[i : min(i + 16384, end + 1)])
                if partial and end - start > 4096:
                    time.sleep(0.006)
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError):
            pass


def check():
    with (
        ThreadingHTTPServer(("127.0.0.1", 0), Handler) as server,
        tempfile.TemporaryDirectory() as tmp,
    ):
        threading.Thread(target=server.serve_forever, daemon=True).start()

        def start(name, case, strict=False, language=None):
            calls.clear()
            job = dict(
                Url=f"http://127.0.0.1:{server.server_port}/{name}.mp4",
                Mode="Auto",
                Quality=0,
                Folder=str(Path(tmp) / case),
                ForceRange=strict,
                Fragments=4,
                Language=language,
                HttpConnections=16 if language == "en" else 4,
            )
            proc = subprocess.Popen(
                [
                    sys.executable,
                    "-I",
                    "-B",
                    "-X",
                    "utf8",
                    "-u",
                    str(root / "worker.py"),
                ],
                stdout=subprocess.PIPE,
                stdin=subprocess.PIPE,
            )
            proc.stdin.write(json.dumps(job).encode() + b"\n")
            proc.stdin.close()
            return proc

        def get(proc, success=True):
            data = [json.loads(raw) for raw in proc.stdout]
            assert (proc.wait(timeout=30) == 0) == success, data[-4:]
            if success:
                assert (
                    data[-1]["kind"] == "file"
                    and Path(data[-1]["path"]).read_bytes() == payload
                ), data[-4:]
            else:
                assert data[-1]["kind"] == "error", data[-4:]
            return data

        def seed(case, content):
            d = Path(tmp) / case
            d.mkdir()
            f = d / "legacy [legacy] [原格式].mp4.part"
            f.write_bytes(content)
            return f

        try:
            for n in [0, 32555, 524288, 1740985, len(payload)]:
                case = f"prefix{n}"
                f = seed(case, payload[:n])
                data = get(start("legacy", case))
                e = next(e for e in data if e["kind"] == "segments")
                assert e["method"] == "Range" and e["reused"] == n and not f.exists(), e
                assert all(a >= n for a, b in calls if b - a + 1 > 4096), calls
                print("reuse", n, "OK", flush=True)
            bad = seed("bad", b"x" * 1200000)
            data = get(start("legacy", "bad"), False)
            assert bad.read_bytes() == b"x" * 1200000 and "抽样" in data[-1]["text"]
            print("mismatch retained OK", flush=True)
            data = get(start("single", "fallback"))
            assert any(
                e.get("method") == "HTTP" and "HTTP 200" in e["text"] for e in data
            )
            data = get(start("single", "strict", True), False)
            assert "HTTP 200" in data[-1]["text"] and "强制" in data[-1]["text"]
            for language, expected in [
                ("en", "Parallel download failed"),
                ("zh-TW", "強制多執行緒"),
            ]:
                data = get(start("single", language, True, language), False)
                assert expected in data[-1]["text"], data[-1]
            print("automatic + strict (3 languages) OK", flush=True)
            for name in ["legacy", "novalidator"]:
                case = "restart" + name
                if name == "legacy":
                    seed(case, payload[:702771])
                p = start(name, case)
                for line in p.stdout:
                    evt = json.loads(line)
                    if evt["kind"] == "progress" and evt["got"] > 1200000:
                        p.kill()
                        p.wait()
                        break
                assert p.returncode != 0
                data = get(start(name, case, language="en"))
                assert (
                    next(e for e in data if e["kind"] == "segments")["reused"] > 1100000
                )
                print("restart", name, "OK", flush=True)
        finally:
            server.shutdown()


if __name__ == "__main__":
    check()
