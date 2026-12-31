"""Offline test for the packaged adapter. Only loopback HTTP is used."""

from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import shutil
import subprocess
import sys
import threading

ROOT = Path(__file__).resolve().parent.parent / "src"


class Handler(SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass


def events_for(**job):
    p = subprocess.run(
        [sys.executable, "-I", "-B", "-X", "utf8", str(ROOT / "worker.py")],
        input=json.dumps(job).encode(),
        stdout=subprocess.PIPE,
        timeout=60,
    )
    events = [json.loads(raw) for raw in p.stdout.splitlines()]
    if p.returncode or not events:
        raise RuntimeError(events)
    return events


def invoke(**job):
    return events_for(**job)[-1]


def main():
    ffmpeg = shutil.which("ffmpeg")
    ffprobe = shutil.which("ffprobe")
    if not (ffmpeg and ffprobe):
        raise SystemExit("FFmpeg and ffprobe are required")
    with TemporaryDirectory() as tmp:
        base = Path(tmp)
        subprocess.run(
            [
                ffmpeg,
                "-v",
                "error",
                "-f",
                "lavfi",
                "-i",
                "testsrc2=size=320x180:rate=15",
                "-f",
                "lavfi",
                "-i",
                "anullsrc=r=44100:cl=stereo",
                "-t",
                "1.2",
                "-c:v",
                "mpeg4",
                "-c:a",
                "aac",
                str(base / "sample.mp4"),
            ],
            check=True,
        )
        (base / "sample.vtt").write_text(
            "WEBVTT\n\n00:00:00.100 --> 00:00:00.700\nExample\n", encoding="utf8"
        )
        (base / "test.html").write_text(
            "<html><title>Example</title><body><video controls>"
            '<source src="sample.mp4" type="video/mp4">'
            '<track kind="subtitles" srclang="en" src="sample.vtt"></video></body></html>',
            encoding="utf8",
        )
        with ThreadingHTTPServer(
            ("127.0.0.1", 0), partial(Handler, directory=tmp)
        ) as server:
            threading.Thread(target=server.serve_forever, daemon=True).start()
            try:
                url = "http://127.0.0.1:%d/" % server.server_port
                output = base / "本地 测试"
                config = dict(FFmpeg=ffmpeg, Quality=0, Folder=str(output))
                assert (
                    invoke(**config, Url=url + "sample.mp4", Probe=True)["kind"]
                    == "meta"
                )
                for mode in [
                    "MP4",
                    "Auto",
                    "MKV",
                    "MP3",
                    "M4A",
                    "WAV",
                    "FLAC",
                    "Audio",
                ]:
                    event = invoke(**config, Mode=mode, Url=url + "sample.mp4")
                    assert event["kind"] == "file" and event["size"] > 0, event
                    probe = subprocess.check_output(
                        [
                            ffprobe,
                            "-v",
                            "error",
                            "-show_entries",
                            "stream=codec_type",
                            "-of",
                            "json",
                            event["path"],
                        ]
                    )
                    tracks = {x["codec_type"] for x in json.loads(probe)["streams"]}
                    expected = (
                        {"video", "audio"}
                        if mode in ("MP4", "Auto", "MKV")
                        else {"audio"}
                    )
                    assert tracks == expected, (mode, tracks)
                    print(mode, "OK", flush=True)
                invoke(**config, Mode="MP4", Url=url + "test.html", Sub=2)
                assert any(output.glob("*.srt"))
                print("SRT OK", flush=True)
                subprocess.run(
                    [
                        ffmpeg,
                        "-v",
                        "error",
                        "-i",
                        str(base / "sample.mp4"),
                        "-c:v",
                        "libx264",
                        "-g",
                        "5",
                        "-c:a",
                        "aac",
                        "-f",
                        "hls",
                        "-hls_time",
                        "0.33",
                        "-hls_list_size",
                        "0",
                        str(base / "stream.m3u8"),
                    ],
                    check=True,
                )
                events = events_for(
                    **config, Mode="MP4", Url=url + "stream.m3u8", Language="zh-TW"
                )
                stream = next(e for e in events if e.get("method") == "HLS")
                finished = {
                    p["index"]
                    for e in events
                    if e.get("group") == stream["group"]
                    for p in e.get("parts", [])
                    if p["state"] == "done"
                }
                assert len(finished) == stream["count"] > 1, events
                assert events[-1]["kind"] == "file"
                print("HLS segment progress OK", flush=True)
            finally:
                server.shutdown()


if __name__ == "__main__":
    main()
