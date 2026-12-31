"""Build metadata and playlist events from yt-dlp extraction results."""

from localize import tr
from worker_events import emit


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


def _playlist_rows(info, entries, url):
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
    return rows


def probe(ydl, url, playlist):
    info = ydl.extract_info(url, download=False)
    if info.get("entries") is not None:
        entries = [entry for entry in info["entries"] if entry]
        if playlist and len(entries) > 1:
            rows = _playlist_rows(info, entries, url)
            emit("list", items=rows, more=len(entries) > 100)
            return
        if not entries:
            raise ValueError(tr("worker.empty"))
        info = entries[0]
    heights = sorted(
        {
            int(f["height"])
            for f in info.get("formats", [])
            if f.get("height") and f.get("vcodec") != "none" and not f.get("has_drm")
        },
        reverse=True,
    )
    emit("meta", heights=heights, **summary(info))
