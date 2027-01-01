"""Translate Streamlet job fields into yt-dlp options."""

import re
from pathlib import Path

from localize import tr
from retry_policy import DOWNLOAD_RETRIES
from worker_events import Logger


def common_options(job, playlist):
    opts = dict(
        quiet=True,
        no_warnings=False,
        noprogress=True,
        logger=Logger(),
        socket_timeout=22,
        retries=DOWNLOAD_RETRIES,
        fragment_retries=DOWNLOAD_RETRIES,
        skip_unavailable_fragments=False,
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
    if playlist:
        opts.update(extract_flat="in_playlist", lazy_playlist=True)
    return opts


def _format_options(job, audio):
    opts = {}
    url = job["Url"]
    mode = job["Mode"]
    quality = job.get("Quality", 0)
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
    opts.update(format=fmt, postprocessors=post)
    return opts


def _output_template(job, audio):
    mode = job["Mode"]
    quality = job.get("Quality", 0)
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
    return name + " [%(id).55B] [" + tag + "].%(ext)s"


def _add_subtitles(job, opts):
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
            opts["postprocessors"].append(
                dict(key="FFmpegSubtitlesConvertor", format="srt", when="before_dl")
            )


def download_options(job):
    native = max(1, min(16, int(job.get("Fragments", 8))))
    audio = job["Mode"] in ("MP3", "M4A", "WAV", "FLAC", "Audio")
    opts = _format_options(job, audio)
    directory = Path(job["Folder"]).resolve()
    directory.mkdir(parents=True, exist_ok=True)
    opts.update(
        paths={"home": str(directory)},
        outtmpl={"default": _output_template(job, audio)},
        continuedl=True,
        overwrites=False,
        concurrent_fragment_downloads=native,
        ratelimit=(job.get("Limit") or 0) * 1024 or None,
        writethumbnail=bool(job.get("Cover")),
    )
    _add_subtitles(job, opts)
    return opts
