"""Per-transfer observers for yt-dlp 2026.12.12, plus validated HTTP range transfers."""

from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import math
import shutil
from pathlib import Path
import re
import threading
import time

from yt_dlp.downloader.fragment import FragmentFD, HttpQuietDownloader
from yt_dlp.downloader.http import HttpFD
from localize import tr
from yt_dlp.networking import Request
from yt_dlp.utils.networking import HTTPHeaderDict


def track_key(info):
    return (
        "track.audio"
        if info.get("vcodec") == "none"
        else "track.video"
        if info.get("acodec") == "none"
        else "track.media"
    )


class Pieces:
    def __init__(self, emit, kind, count, info, prefix=0, reason="", reused=0):
        self.emit = emit
        self.count = count
        self.kind = kind
        self.lock = threading.Lock()
        self.last = 0
        self.dirty = {}
        self.key = str(time.monotonic_ns())
        self.emit(
            "segments",
            group=self.key,
            method=kind,
            count=count,
            prefix=prefix,
            track=track_key(info),
            text=reason,
            reused=reused,
        )

    def update(self, index, got, total, speed, state, force=False):
        with self.lock:
            self.count = max(self.count, index)
            self.dirty[index] = dict(
                index=index,
                got=int(got or 0),
                total=int(total or 0),
                speed=int(speed or 0) if state == "active" else 0,
                state=state,
            )
            self.flush(force)

    def flush(self, force=True):
        now = time.monotonic()
        if self.dirty and (force or now - self.last >= 0.14):
            self.emit(
                "parts",
                group=self.key,
                count=self.count,
                parts=list(self.dirty.values()),
            )
            self.last = now
            self.dirty.clear()

    def from_http(self, data):
        if data["status"] not in ("downloading", "finished"):
            return
        match = re.search(
            r"-Frag(\d+)(?:\.part)?$",
            str(data.get("filename") or data.get("tmpfilename") or ""),
        )
        if not match:
            return
        finish = data["status"] == "finished"
        got = data.get("downloaded_bytes") or 0
        total = data.get("total_bytes") or 0
        self.update(
            int(match[1]),
            got or (total if finish else 0),
            total or (got if finish else 0),
            data.get("speed"),
            "done" if finish else "active",
        )


class NotSegmentable(Exception):
    """A server or stream which cannot be split safely."""


class UnsafeResume(Exception):
    """A partial file cannot safely be joined with the selected stream."""


def describe_error(exc):
    if isinstance(exc, NotSegmentable):
        return str(exc)
    if getattr(exc, "status", None):
        return tr("range.denied", exc.status)
    if isinstance(exc, EOFError):
        return tr("range.incomplete")
    if "timeout" in type(exc).__name__.lower() or "timed out" in str(exc).lower():
        return tr("range.timeout")
    return tr("range.exception", type(exc).__name__)


def install(emit, strict=False):
    # Observe each inner HttpQuietDownloader before native progress aggregation.
    start_frag = FragmentFD._start_frag_download
    finish_frag = FragmentFD._finish_frag_download
    original = HttpFD.real_download

    def start(self, ctx, info):
        method = (
            "HLS"
            if "m3u8" in str(info.get("protocol")) or "Hls" in type(self).__name__
            else "DASH"
        )
        observer = Pieces(
            emit,
            method,
            ctx.get("total_frags") or 0,
            info,
            ctx.get("fragment_index") or 0,
        )
        ctx["_observer"] = observer
        ctx["dl"].add_progress_hook(observer.from_http)
        return start_frag(self, ctx, info)

    def finish(self, ctx, info):
        if "_observer" in ctx:
            ctx["_observer"].flush()
        return finish_frag(self, ctx, info)

    def http(self, filename, info):
        if (
            isinstance(self, HttpQuietDownloader)
            or "frag_resume_len" in info
            or not isinstance(filename, str)
        ):
            return original(self, filename, info)
        workers = max(
            1, min(16, int(self.params.get("concurrent_fragment_downloads") or 1))
        )
        if (
            self.params.get("test")
            or filename == "-"
            or info.get("ext")
            in (
                "srt",
                "ass",
                "vtt",
                "lrc",
                "ttml",
                "json3",
                "srv1",
                "srv2",
                "srv3",
                "jpg",
                "webp",
                "png",
            )
        ):
            return original(self, filename, info)
        if workers < 2:
            reason = tr("range.disabled")
        elif info.get("is_live"):
            reason = tr("range.live")
        elif (info.get("http_headers") or {}).get("Range"):
            reason = tr("range.limited")
        elif (
            info.get("request_data")
            or info.get("impersonate")
            or not info.get("url", "").startswith(("http://", "https://"))
        ):
            reason = tr("range.native")
        else:
            try:
                return ranges(self, filename, info, workers, emit, strict)
            except (UnsafeResume, PermissionError, FileExistsError):
                raise
            except Exception as exc:
                if isinstance(exc, OSError) and exc.errno in (28, 30, 36):
                    raise
                reason = describe_error(exc)
        if strict:
            raise NotSegmentable(tr("range.required", tr(track_key(info)), reason))
        recorder = Pieces(emit, "HTTP", 1, info, reason=reason)

        def one(data):
            if data.get("filename") != filename:
                return
            done = data["status"] == "finished"
            recorder.update(
                1,
                data.get("downloaded_bytes"),
                data.get("total_bytes"),
                data.get("speed"),
                "done" if done else "active",
                done,
            )

        self.add_progress_hook(one)
        return original(self, filename, info)

    FragmentFD._start_frag_download = start
    FragmentFD._finish_frag_download = finish
    HttpFD.real_download = http


def ranges(fd, filename, info, workers, emit, strict=False):
    # Probe actual server behavior. The Accept-Ranges header alone is insufficient.
    def request(a, b, validator=None):
        headers = HTTPHeaderDict(info.get("http_headers") or {})
        headers["Accept-Encoding"] = "identity"
        headers["Range"] = f"bytes={a}-{b}"
        if validator:
            headers["If-Range"] = validator
        return fd.ydl.urlopen(Request(info["url"], headers=headers))

    with request(0, 0) as reply:
        check = re.fullmatch(
            r"bytes 0-0/(\d+)", reply.headers.get("Content-Range", ""), re.I
        )
        if reply.status != 206:
            raise NotSegmentable(tr("range.unsupported", reply.status))
        if not check or len(reply.read(2)) != 1:
            raise NotSegmentable(tr("range.invalid"))
        size = int(check[1])
        etag = reply.headers.get("ETag", "")
        validator = (
            etag
            if etag and not etag.startswith("W/")
            else reply.headers.get("Last-Modified")
        )
    unit = 1024 * 1024
    if size < unit and not strict:
        raise NotSegmentable(tr("range.small"))
    if size < 2:
        raise NotSegmentable(tr("range.tooSmall"))
    target = Path(filename)
    legacy = Path(fd.temp_name(filename))
    has_legacy = legacy != target and legacy.is_file()
    if legacy.is_symlink() or (has_legacy and Path(str(target) + ".ytdl").exists()):
        raise UnsafeResume(tr("resume.wrongType"))
    snapshot = legacy.stat() if has_legacy else None
    old_size = snapshot.st_size if snapshot else 0
    if old_size > size:
        raise UnsafeResume(tr("resume.oversize"))

    def sample(start, length):
        end = start + length - 1
        with request(start, end, validator) as resp:
            if (
                resp.status != 206
                or resp.headers.get("Content-Range", "").lower()
                != f"bytes {start}-{end}/{size}"
                or resp.headers.get("Content-Encoding", "identity").lower()
                != "identity"
                or (etag and resp.headers.get("ETag", etag) != etag)
            ):
                raise NotSegmentable(tr("resume.invalidRange"))
            data = resp.read(length + 1)
            if len(data) != length:
                raise EOFError("incomplete sample")
            return data

    def positions(length):
        span = min(length, 4096)
        return [(x, span) for x in sorted({0, (length - span) // 2, length - span})]

    # Legacy partials have no version metadata. Validate three windows, leave the
    # original prefix intact until the final file is assembled and committed.
    if old_size:
        emit("stage", checking=True, phase="resume.checking")
        with legacy.open("rb") as old:
            for pos, n in positions(old_size):
                old.seek(pos)
                if old.read(n) != sample(pos, n):
                    raise UnsafeResume(tr("resume.mismatch"))

    # Keep the 2.0 cache key for stable resources. With no HTTP validator, use a
    # few windows of the remote file instead of discarding every paused chunk.
    identity = validator
    if not identity:
        identity = (
            "samples-"
            + hashlib.sha256(
                b"".join(sample(pos, n) for pos, n in positions(size))
            ).hexdigest()
        )
    block = math.ceil(size / (256 * unit)) * unit if size > 16 * unit else unit // 2
    if strict and size < unit:
        block = max(1, math.ceil(size / min(4, workers)))
    count = math.ceil(size / block)
    workers = min(workers, count)
    whole = old_size // block
    remainder = old_size % block
    ident = json.dumps(
        [target.name, size, block, identity, info.get("id"), info.get("format_id")],
        ensure_ascii=True,
    ).encode()
    key = hashlib.sha256(ident).hexdigest()[:24]
    directory = target.parent / (".streamlet-" + key)
    if directory.is_symlink() or (
        hasattr(directory, "is_junction") and directory.is_junction()
    ):
        raise UnsafeResume(tr("resume.redirected"))
    directory.mkdir(exist_ok=True)
    files = [directory / f"{i:05}.part" for i in range(count)]
    lengths = [min(block, size - i * block) for i in range(count)]
    if any(
        f.is_symlink()
        for f in [*files, directory / "joining.tmp", directory / "seeding.tmp"]
    ):
        raise UnsafeResume(tr("resume.linked"))
    received = [
        f.stat().st_size if f.is_file() and f.stat().st_size <= lengths[i] else 0
        for i, f in enumerate(files)
    ]
    # Reference whole prefix blocks directly. Only the partial boundary block
    # needs seeding so that all remaining range files retain the 2.0 layout.
    for i in range(whole):
        received[i] = lengths[i]
    if remainder and received[whole] < remainder:
        seed = directory / "seeding.tmp"
        with legacy.open("rb") as old, seed.open("wb") as boundary:
            old.seek(whole * block)
            remaining = remainder
            while remaining:
                data = old.read(min(unit, remaining))
                if not data:
                    raise UnsafeResume(tr("resume.changed"))
                boundary.write(data)
                remaining -= len(data)
        seed.replace(files[whole])
        received[whole] = remainder
    reused = sum(received)
    reason = (
        tr("resume.restored") if old_size else tr("resume.segments") if reused else ""
    )
    pieces = Pieces(emit, "Range", count, info, reason=reason, reused=reused)
    for i, already in enumerate(received):
        pieces.update(
            i + 1, already, lengths[i], 0, "done" if already == lengths[i] else "wait"
        )
    pieces.flush()
    rate = fd.params.get("ratelimit") or 0
    guard = threading.Lock()
    stop = threading.Event()
    initial = sum(received)
    began = time.monotonic()
    last = [0.0]
    pace = [began]

    def report(force=False):
        with guard:
            now = time.monotonic()
            if now - last[0] < 0.18 and not force:
                return
            last[0] = now
            total = sum(received)
            elapsed = max(0.001, now - began)
            speed = (total - initial) / elapsed
            fd._hook_progress(
                dict(
                    status="downloading",
                    downloaded_bytes=total,
                    total_bytes=size,
                    filename=filename,
                    tmpfilename=str(directory),
                    elapsed=elapsed,
                    speed=speed,
                    eta=(size - total) / speed if speed else 0,
                ),
                info,
            )

    if initial:
        report(True)

    def download(i):
        length = lengths[i]
        if received[i] >= length or stop.is_set():
            return
        pieces.update(i + 1, received[i], length, 0, "active")
        for attempt in range(3):
            if stop.is_set():
                return
            try:
                offset = received[i]
                start = i * block + offset
                end = i * block + length - 1
                began_part = time.monotonic()
                with request(start, end, validator) as resp:
                    cr = resp.headers.get("Content-Range", "")
                    if (
                        resp.status != 206
                        or cr.lower() != f"bytes {start}-{end}/{size}"
                        or resp.headers.get("Content-Encoding", "identity").lower()
                        != "identity"
                        or (etag and resp.headers.get("ETag", etag) != etag)
                    ):
                        raise NotSegmentable(tr("range.changed"))
                    with open(files[i], "ab" if offset else "wb") as out:
                        while received[i] < length:
                            if stop.is_set():
                                return
                            data = resp.read(
                                min(
                                    length - received[i],
                                    max(4096, min(65536, int(rate / 20)))
                                    if rate
                                    else 65536,
                                )
                            )
                            if not data:
                                raise EOFError("short range")
                            if rate:
                                with guard:
                                    pace[0] = (
                                        max(pace[0], time.monotonic())
                                        + len(data) / rate
                                    )
                                    delay = pace[0] - time.monotonic()
                                if stop.wait(max(0, delay)):
                                    return
                            out.write(data)
                            received[i] += len(data)
                            speed = (received[i] - offset) / max(
                                0.001, time.monotonic() - began_part
                            )
                            pieces.update(
                                i + 1,
                                received[i],
                                length,
                                speed,
                                "done" if received[i] == length else "active",
                            )
                            report()
                return
            except Exception as err:
                if attempt == 2 or isinstance(
                    err, (ValueError, PermissionError, NotSegmentable)
                ):
                    pieces.update(i + 1, received[i], length, 0, "failed", True)
                    stop.set()
                    raise
                pieces.update(i + 1, received[i], length, 0, "retry")
                if stop.wait(0.5 * (attempt + 1)):
                    return

    with ThreadPoolExecutor(max_workers=workers) as pool:
        list(pool.map(download, range(count)))
    pieces.flush()
    report(True)
    if received != lengths:
        raise EOFError("incomplete")
    emit("stage", phase="range.merging")

    # Keep completed segments resumable until the assembled file is committed.
    def original_intact():
        if not snapshot:
            return True
        try:
            current = legacy.stat()
            return (
                current.st_size == old_size
                and current.st_mtime_ns == snapshot.st_mtime_ns
                and current.st_ino == snapshot.st_ino
                and not legacy.is_symlink()
            )
        except OSError:
            return False

    if not original_intact():
        raise UnsafeResume(tr("resume.sourceChanged"))
    temp = directory / "joining.tmp"
    with temp.open("wb") as dest:
        if whole:
            with legacy.open("rb") as old:
                remaining = whole * block
                while remaining:
                    data = old.read(min(unit, remaining))
                    if not data:
                        raise UnsafeResume(tr("resume.truncated"))
                    dest.write(data)
                    remaining -= len(data)
        for i, part in enumerate(files):
            if i < whole:
                continue
            if part.stat().st_size != lengths[i]:
                raise EOFError("size mismatch")
            with part.open("rb") as source:
                shutil.copyfileobj(source, dest, 1024 * 1024)
    if temp.stat().st_size != size:
        raise EOFError("size mismatch")
    if target.exists():
        raise FileExistsError(filename)
    if not original_intact():
        raise UnsafeResume(tr("resume.mergeChanged"))
    temp.rename(target)
    if snapshot and original_intact():
        try:
            legacy.unlink()
        except OSError:
            emit("warn", text=tr("resume.inUse"))
    fd._hook_progress(
        dict(
            status="finished",
            downloaded_bytes=size,
            total_bytes=size,
            filename=filename,
            elapsed=time.monotonic() - began,
        ),
        info,
    )
    for f in files:
        try:
            f.unlink()
        except OSError:
            pass
    try:
        directory.rmdir()
    except OSError:
        pass
    return True
