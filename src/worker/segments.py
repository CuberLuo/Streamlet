"""Per-transfer observers for yt-dlp 2026.12.12, plus validated HTTP range transfers."""

import re
import threading
import time

from range_http import NotSegmentable, RemoteFile
from range_plan import DEFAULT_CONNECTIONS, MAX_CONNECTIONS
from range_transfer import RangeTransfer
from retry_policy import DOWNLOAD_RETRIES, retry_delay
from yt_dlp.downloader.fragment import FragmentFD, HttpQuietDownloader
from yt_dlp.downloader.http import HttpFD
from yt_dlp.networking.exceptions import (
    CertificateVerifyError,
    HTTPError,
    TransportError,
)
from yt_dlp.utils import ContentTooShortError, DownloadError
from localize import tr


def track_key(info):
    return (
        "track.audio"
        if info.get("vcodec") == "none"
        else "track.video"
        if info.get("acodec") == "none"
        else "track.media"
    )


class Pieces:
    def __init__(
        self, emit, kind, count, info, prefix=0, reason="", reused=0, size=0, limit=0
    ):
        self.emit = emit
        self.count = count
        self.kind = kind
        self.limit = limit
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
            size=size,
            limit=limit,
        )

    def update(self, index, got, total, speed, state, force=False, start=0):
        with self.lock:
            self.count = max(self.count, index)
            self.dirty[index] = dict(
                index=index,
                start=start,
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
                limit=self.limit,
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


def install(emit, strict=False, connections=DEFAULT_CONNECTIONS):
    workers = max(1, min(MAX_CONNECTIONS, int(connections)))
    # Observe each inner HttpQuietDownloader before native progress aggregation.
    start_frag = FragmentFD._start_frag_download
    finish_frag = FragmentFD._finish_frag_download
    fetch_frag = FragmentFD._download_fragment
    original = HttpFD.real_download

    def raise_http_error(error, *_):
        # Keep the network exception intact so the fragment can retry it once per attempt.
        raise error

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
        # The fragment owns the budget. Switch off the nested HTTP retry loop.
        ctx["dl"].params["retries"] = 0
        ctx["dl"].report_retry = raise_http_error
        ctx["dl"].add_progress_hook(observer.from_http)
        return start_frag(self, ctx, info)

    def download_fragment(self, ctx, url, info, headers=None, request_data=None):
        index = ctx["fragment_index"]
        for attempt in range(DOWNLOAD_RETRIES + 1):
            try:
                return fetch_frag(self, ctx, url, info, headers, request_data)
            except CertificateVerifyError:
                raise
            except (HTTPError, TransportError, ContentTooShortError) as exc:
                if isinstance(exc, HTTPError):
                    exc.close()
                if attempt == DOWNLOAD_RETRIES:
                    # yt-dlp treats DownloadError as already retried by the downloader.
                    raise DownloadError(
                        f"{tr('parts.retryFailed', index, DOWNLOAD_RETRIES)} {exc}"
                    ) from exc
                retry = attempt + 1
                emit("warn", text=tr("parts.retry", index, retry, DOWNLOAD_RETRIES))
                time.sleep(retry_delay(retry))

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
                remote = RemoteFile(self, info, workers, strict)
            except Exception as exc:
                if getattr(exc, "status", None) in (429, 503):
                    raise
                reason = describe_error(exc)
            else:
                # Only a probe may fall back. Never append to a partial on a validation or disk error.
                return RangeTransfer(
                    self, filename, info, remote, emit, strict, Pieces
                ).run()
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
    FragmentFD._download_fragment = download_fragment
    FragmentFD._finish_frag_download = finish
    HttpFD.real_download = http
