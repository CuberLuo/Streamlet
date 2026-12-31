"""Serialize JSON lines and translate yt-dlp callbacks into UI events."""

import json
import re
import time
from threading import RLock

output_lock = RLock()


def emit(kind, **kwargs):
    with output_lock:
        print(
            json.dumps(dict(kind=kind, **kwargs), ensure_ascii=True, default=str),
            flush=True,
        )


def clean(text):
    text = re.sub(r"\x1b\[[0-9;]*[mK]", "", str(text))
    text = re.sub(r"https?://\S+", "[URL]", text)
    return text[:1200]


class Logger:
    def debug(self, msg):
        if msg.startswith(
            ("[Merger]", "[ExtractAudio]", "[VideoRemuxer]", "[SubtitlesConvertor]")
        ):
            emit("stage", phase="worker.processing")

    def info(self, msg):
        pass

    def warning(self, msg):
        emit("warn", text=clean(msg))

    def error(self, msg):
        emit("warn", text=clean(msg))


def progress_hook():
    last = 0.0

    def progress(data):
        nonlocal last
        if data["status"] != "downloading":
            return
        now = time.monotonic()
        if now - last < 0.24:
            return
        last = now
        total = data.get("total_bytes") or data.get("total_bytes_estimate") or 0
        got = data.get("downloaded_bytes") or 0
        part = data.get("info_dict") or {}
        phase = (
            "worker.audio"
            if part.get("vcodec") == "none"
            else "worker.video"
            if part.get("acodec") == "none"
            else "status.downloading"
        )
        emit(
            "progress",
            phase=phase,
            got=int(got),
            total=int(total),
            speed=int(data.get("speed") or 0),
            eta=int(data.get("eta") or 0),
            percent=round(min(100, 100 * got / total), 2) if total else 0,
        )

    return progress
