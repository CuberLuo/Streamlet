"""Run dynamic byte ranges. Policy, HTTP validation and cache layout live separately."""

from concurrent.futures import ThreadPoolExecutor
from http.client import HTTPException
from ssl import SSLCertVerificationError
import threading
import time

from localize import tr
from range_cache import RangeCache, UnsafeResume, linked
from range_http import RangeSession, ServerBusy, retry_after
from range_plan import RangePlan
from retry_policy import DOWNLOAD_RETRIES, retry_delay
from yt_dlp.networking.exceptions import (
    CertificateVerifyError,
    HTTPError,
    TransportError,
)


class RangeTransfer:
    def __init__(self, fd, filename, info, remote, emit, strict, pieces_type):
        self.fd = fd
        self.info = info
        self.emit = emit
        self.filename = filename
        self.remote = remote
        self.cache = RangeCache(
            filename, fd.temp_name(filename), info, self.remote, emit
        )
        self.plan = RangePlan(
            self.remote.size, self.cache.extents, remote.limit, strict
        )
        self.initial = self.plan.received
        reason = (
            tr("resume.restored")
            if self.cache.prefix
            else tr("resume.segments")
            if self.initial
            else ""
        )
        self.pieces = pieces_type(
            emit,
            "Range",
            len(self.plan.parts),
            info,
            reason=reason,
            reused=self.initial,
            size=self.remote.size,
            limit=self.plan.limit,
        )
        self.stop = threading.Event()
        self.lock = threading.Lock()
        self.rate = fd.params.get("ratelimit") or 0
        self.chunk = max(4096, min(65536, int(self.rate / 20))) if self.rate else 65536
        self.began = self.next_read = time.monotonic()
        self.last = 0
        self.cooldown = 0

    def publish(self, p):
        self.pieces.update(p.index, p.got, p.size, p.speed, p.state, start=p.start)

    def report(self, force=False):
        now = time.monotonic()
        if not force and now - self.last < 0.18:
            return
        self.last = now
        total = self.plan.received
        elapsed = max(0.001, now - self.began)
        speed = (total - self.initial) / elapsed
        self.fd._hook_progress(
            dict(
                status="downloading",
                downloaded_bytes=total,
                total_bytes=self.remote.size,
                filename=self.filename,
                tmpfilename=str(self.cache.directory),
                elapsed=elapsed,
                speed=speed,
                eta=(self.remote.size - total) / speed if speed else 0,
            ),
            self.info,
        )

    def throttle(self, n):
        if not self.rate:
            return
        with self.lock:
            self.next_read = max(self.next_read, time.monotonic()) + n / self.rate
            delay = self.next_read - time.monotonic()
        self.stop.wait(max(0, delay))

    def fetch(self, session, p):
        path = self.cache.part(p.start)
        with self.lock:
            offset = p.got
            start, end = p.cursor, p.end - 1
        began = time.monotonic()
        with session.read_range(start, end) as response:
            if linked(path) or (path.stat().st_size if path.exists() else 0) != offset:
                raise UnsafeResume(tr("resume.changed"))
            with path.open("ab", buffering=0) as out:
                while not self.stop.is_set():
                    with self.lock:
                        n = self.plan.reserve(p, self.chunk)
                    data = response.read(n)
                    if not data:
                        raise EOFError("Short HTTP range")
                    self.throttle(len(data))
                    if self.stop.is_set():
                        return
                    if out.write(data) != len(data):
                        raise UnsafeResume(tr("resume.truncated"))
                    with self.lock:
                        self.plan.commit(p, len(data))
                        p.speed = (p.got - offset) / max(
                            0.001, time.monotonic() - began
                        )
                        self.publish(p)
                        self.report()
                        if p.state == "done":
                            return

    def transfer(self, session, p):
        while not self.stop.is_set():
            try:
                while True:
                    with self.lock:
                        delay = self.cooldown - time.monotonic()
                    if delay <= 0:
                        break
                    if self.stop.wait(delay):
                        return
                self.fetch(session, p)
                return
            except Exception as exc:
                session.close()
                if isinstance(exc, HTTPError):
                    exc.close()
                status = getattr(exc, "status", None)
                busy = isinstance(exc, ServerBusy) or status in (429, 503)
                with self.lock:
                    p.reserved = 0
                    if (
                        p.state == "done"
                        or isinstance(
                            exc,
                            (
                                UnsafeResume,
                                PermissionError,
                                ValueError,
                                CertificateVerifyError,
                                SSLCertVerificationError,
                            ),
                        )
                        or (isinstance(exc, OSError) and exc.errno in (28, 30, 36))
                        or (
                            not busy
                            and not isinstance(
                                exc, (OSError, EOFError, HTTPException, TransportError)
                            )
                            and not status
                        )
                    ):
                        raise
                    p.retries += 1
                    if p.retries > DOWNLOAD_RETRIES:
                        raise RuntimeError(
                            f"{tr('parts.retryFailed', p.index, DOWNLOAD_RETRIES)} {exc}"
                        ) from exc
                    delay = retry_delay(p.retries)
                    if busy:
                        delay = max(delay, retry_after(exc))
                        if delay > 60:
                            raise
                        self.cooldown = max(self.cooldown, time.monotonic() + delay)
                        self.plan.backoff(p)
                        self.pieces.limit = self.plan.limit
                        self.emit(
                            "warn", text=tr("range.backoff", status, self.plan.limit)
                        )
                    else:
                        p.state = "retry"
                    self.publish(p)
                    self.emit(
                        "warn",
                        text=tr("parts.retry", p.index, p.retries, DOWNLOAD_RETRIES),
                    )
                if busy or self.stop.wait(delay):
                    return
                with self.lock:
                    p.state = "active"
                    self.publish(p)

    def worker(self):
        session = RangeSession(self.remote)
        adjacent = None
        part = None
        try:
            while not self.stop.is_set():
                with self.lock:
                    part, donor = self.plan.claim(adjacent)
                    if part is None:
                        return
                    if donor is not None:
                        self.publish(donor)
                    self.publish(part)
                self.transfer(session, part)
                adjacent = part.end
        except Exception:
            self.stop.set()
            with self.lock:
                if part is not None:
                    part.state = "failed"
                    self.publish(part)
                    self.pieces.flush()
            raise
        finally:
            session.close()

    def run(self):
        for part in self.plan.parts:
            self.publish(part)
        self.pieces.flush()
        if self.initial:
            self.report(True)
        if self.plan.parallelism:
            with ThreadPoolExecutor(max_workers=self.plan.parallelism) as pool:
                futures = [
                    pool.submit(self.worker) for _ in range(self.plan.parallelism)
                ]
                for future in futures:
                    future.result()
        self.pieces.flush()
        if self.plan.received != self.remote.size or any(
            p.state != "done" for p in self.plan.parts
        ):
            raise UnsafeResume(tr("resume.truncated"))
        self.report(True)
        self.emit("stage", phase="range.merging")
        self.cache.assemble(self.plan, self.emit)
        self.fd._hook_progress(
            dict(
                status="finished",
                downloaded_bytes=self.remote.size,
                total_bytes=self.remote.size,
                filename=self.filename,
                elapsed=time.monotonic() - self.began,
            ),
            self.info,
        )
        return True
