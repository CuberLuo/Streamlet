"""Run one Streamlet job from stdin in an isolated Python process."""

import json
import sys
from pathlib import Path

# Python -I omits the script directory. Packaged wheels sit next to this file.
base = Path(__file__).resolve().parent
wheels = base if (base / "engine.whl").is_file() else base.parent.parent / "vendor"
sys.path[:0] = [str(wheels / "engine.whl"), str(wheels / "ejs.whl"), str(base)]

from localize import select, tr  # noqa: E402
from media_probe import probe, summary  # noqa: E402
from worker_events import clean, emit, progress_hook  # noqa: E402
from worker_options import common_options, download_options  # noqa: E402


def _download(job, opts):
    import yt_dlp
    from yt_dlp.postprocessor import PostProcessor

    from range_plan import DEFAULT_CONNECTIONS
    from segments import install

    install(
        emit,
        strict=bool(job.get("ForceRange")),
        connections=job.get(
            "HttpConnections", job.get("Fragments", DEFAULT_CONNECTIONS)
        ),
    )
    opts.update(download_options(job))
    opts["progress_hooks"] = [progress_hook()]
    mode = job["Mode"]

    class Start(PostProcessor):
        def run(self, info):
            emit("start", **summary(info))
            return [], info

    class End(PostProcessor):
        def run(self, info):
            file = Path(info["filepath"]).resolve()
            if (
                mode in ("MP3", "M4A", "FLAC", "WAV", "MP4", "MKV")
                and file.suffix.lower() != "." + mode.lower()
            ):
                target = file.with_suffix("." + mode.lower())
                if not target.is_file():
                    raise ValueError(tr("worker.formatError"))
                file = target
            if not file.is_file() or file.stat().st_size == 0:
                raise ValueError(tr("worker.missing"))
            emit(
                "file",
                path=str(file),
                size=file.stat().st_size,
                height=int(info.get("height") or 0),
            )
            return [], info

    with yt_dlp.YoutubeDL(opts) as ydl:
        ydl.add_post_processor(Start(), when="pre_process")
        ydl.add_post_processor(End(), when="after_move")
        code = ydl.download([job["Url"]])
        if code:
            raise RuntimeError(tr("worker.failed"))


def run(job):
    select(job.get("Language"))
    import yt_dlp

    url = job["Url"]
    if not url.lower().startswith(("http://", "https://")):
        raise ValueError(tr("worker.url"))
    playlist = job.get("Probe") and job.get("Playlist")
    opts = common_options(job, playlist)
    if job.get("Probe"):
        with yt_dlp.YoutubeDL(opts) as ydl:
            probe(ydl, url, playlist)
    else:
        _download(job, opts)


if __name__ == "__main__":
    try:
        run(json.loads(sys.stdin.buffer.readline().decode("utf-8-sig")))
    except Exception as exc:
        emit("error", text=clean(exc))
        sys.exit(1)
