"""Small local JSON-lines adapter for the official yt-dlp Python API."""

import json
import sys
import time
import re
from threading import RLock
from pathlib import Path

base = Path(__file__).resolve().parent
sys.path[:0] = [str(base / "engine.whl"), str(base / "ejs.whl"), str(base)]
from localize import tr, select  # noqa: E402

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


def summary(info):
    return dict(
        title=info.get("title") or info.get("id") or tr("track.video"),
        author=info.get("uploader")
        or info.get("channel")
        or info.get("extractor_key")
        or "",
        duration=int(info.get("duration") or 0),
        height=max(
            (
                int(x.get("height") or 0)
                for x in info.get("formats", [])
                if x.get("vcodec") != "none" and not x.get("has_drm")
            ),
            default=0,
        ),
    )


def run(job):
    select(job.get("Language"))
    import yt_dlp
    from yt_dlp.postprocessor import PostProcessor

    probe = job.get("Probe")
    playlist = probe and job.get("Playlist")
    url = job["Url"]
    if not url.lower().startswith(("http://", "https://")):
        raise ValueError(tr("worker.url"))
    opts = dict(
        quiet=True,
        no_warnings=False,
        noprogress=True,
        logger=Logger(),
        socket_timeout=22,
        retries=4,
        fragment_retries=4,
        extractor_retries=2,
        noplaylist=not playlist,
        playlistend=101 if playlist else 1,
        windowsfilenames=True,
        cachedir=False,
        color="never",
        ignoreerrors=False,
        js_runtimes={"deno": {}, "node": {}},
    )
    if job.get("Node") and Path(job["Node"]).name.lower() == "node.exe":
        opts["js_runtimes"] = {"node": {"path": job["Node"]}}
    if job.get("Proxy"):
        opts["proxy"] = job["Proxy"]
    if job.get("FFmpeg"):
        opts["ffmpeg_location"] = job["FFmpeg"]
    if probe:
        if playlist:
            opts.update(extract_flat="in_playlist", lazy_playlist=True)
        with yt_dlp.YoutubeDL(opts) as ydl:
            info = ydl.extract_info(url, download=False)
            if info.get("entries") is not None:
                entries = [entry for entry in info["entries"] if entry]
                if playlist and len(entries) > 1:
                    rows = []
                    for i, e in enumerate(entries[:100], 1):
                        link = (
                            e.get("url")
                            if e.get("_type") in ("url", "url_transparent")
                            else e.get("webpage_url")
                        )
                        if info.get("extractor_key") == "Twitter":
                            link = url.split("?")[0].rstrip("/") + "/video/" + str(i)
                        if link and link.lower().startswith(("http://", "https://")):
                            rows.append(dict(url=link, **summary(e)))
                    if not rows:
                        raise ValueError(tr("worker.noLinks"))
                    emit("list", items=rows, more=len(entries) > 100)
                    return
                if not entries:
                    raise ValueError(tr("worker.empty"))
                info = entries[0]
            heights = sorted(
                {
                    int(f["height"])
                    for f in info.get("formats", [])
                    if f.get("height")
                    and f.get("vcodec") != "none"
                    and not f.get("has_drm")
                },
                reverse=True,
            )
            emit("meta", heights=heights, **summary(info))
        return

    from segments import install

    from range_plan import DEFAULT_CONNECTIONS

    native = max(1, min(16, int(job.get("Fragments", 8))))
    install(
        emit,
        strict=bool(job.get("ForceRange")),
        connections=job.get(
            "HttpConnections", job.get("Fragments", DEFAULT_CONNECTIONS)
        ),
    )
    mode = job["Mode"]
    quality = job.get("Quality", 0)
    audio = mode in ("MP3", "M4A", "WAV", "FLAC", "Audio")
    cap = "[height<=%d]" % quality if quality and not audio else ""
    post = []
    if audio:
        fmt = "ba/b" if mode != "M4A" else "ba[ext=m4a]/ba/b"
        post.append(
            dict(
                key="FFmpegExtractAudio",
                preferredcodec=mode.lower() if mode != "Audio" else "best",
                preferredquality=str(quality or 192),
                nopostoverwrites=True,
            )
        )
    else:
        fmt = "bv*" + cap + "+ba/b" + cap
        if mode == "MP4" and re.match(
            r"https?://(?:www\.)?(?:x|twitter)\.com/", url, re.I
        ):
            fmt = "b[protocol=https][ext=mp4]" + cap + "/" + fmt
        if mode == "MP4":
            opts["format_sort"] = ["res", "vcodec:h264", "acodec:aac", "ext:mp4:m4a"]
        if mode in ("MP4", "MKV"):
            opts["merge_output_format"] = mode.lower()
            post.append(dict(key="FFmpegVideoRemuxer", preferedformat=mode.lower()))
        if not job.get("FFmpeg"):
            if mode not in ("Auto", "MP4"):
                raise ValueError(tr("worker.needsFFmpeg"))
            fmt = "b" + cap + ("[ext=mp4]" if mode == "MP4" else "")
            post.clear()
    if audio and not job.get("FFmpeg"):
        raise ValueError(tr("worker.audioFFmpeg"))

    directory = Path(job["Folder"]).resolve()
    directory.mkdir(parents=True, exist_ok=True)
    # Include the media ID and requested preset so different exports do not overwrite each other.
    # Keep legacy filename tags stable so changing locales never breaks resume.
    tag = mode if mode not in ("Auto", "Audio") else ("原音" if audio else "原格式")
    if quality:
        tag += "-" + str(quality) + ("k" if audio else "p")
    name = [
        "%(title).90B",
        "%(uploader,channel,extractor).32B - %(title).64B",
        "%(upload_date|NA)s - %(title).76B",
    ][job.get("Naming", 0)]
    template = name + " [%(id).55B] [" + tag + "].%(ext)s"
    opts.update(
        format=fmt,
        paths={"home": str(directory)},
        outtmpl={"default": template},
        continuedl=True,
        overwrites=False,
        postprocessors=post,
        concurrent_fragment_downloads=native,
        ratelimit=(job.get("Limit") or 0) * 1024 or None,
        writethumbnail=bool(job.get("Cover")),
    )
    lang = job.get("Sub", 0)
    if lang:
        langs = [
            [],
            ["zh.*", "cmn.*"],
            ["en.*"],
            ["zh.*", "cmn.*", "en.*"],
            ["all", "-live_chat"],
        ][lang]
        opts.update(
            writesubtitles=True,
            writeautomaticsub=bool(job.get("AutoSub")),
            subtitleslangs=langs,
            subtitlesformat="srt/vtt/best",
        )
        if job.get("FFmpeg"):
            post.append(
                dict(key="FFmpegSubtitlesConvertor", format="srt", when="before_dl")
            )

    last = [0.0]

    def progress(data):
        if data["status"] != "downloading":
            return
        now = time.monotonic()
        if now - last[0] < 0.24:
            return
        last[0] = now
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

    opts["progress_hooks"] = [progress]
    with yt_dlp.YoutubeDL(opts) as ydl:
        ydl.add_post_processor(Start(), when="pre_process")
        ydl.add_post_processor(End(), when="after_move")
        code = ydl.download([url])
        if code:
            raise RuntimeError(tr("worker.failed"))


if __name__ == "__main__":
    try:
        run(json.loads(sys.stdin.buffer.readline().decode("utf-8-sig")))
    except Exception as exc:
        emit("error", text=clean(exc))
        sys.exit(1)
