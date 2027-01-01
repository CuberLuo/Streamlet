"""Worker options and JSON lines with in-memory extraction results only."""

from contextlib import redirect_stdout
from io import StringIO
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import Mock, patch

from worker_runner import WORKER_DIR

sys.path.insert(0, str(WORKER_DIR))
from localize import select, tr  # noqa: E402
from media_probe import probe  # noqa: E402
from worker_events import Logger, progress_hook  # noqa: E402
from worker_options import common_options, download_options  # noqa: E402

URL = "https://example.invalid/watch"


class OptionsTest(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.job = dict(Url=URL, Folder=str(Path(tmp.name) / "测试"), Mode="MP4")

    def test_playlist_limits_and_runtime(self):
        opts = common_options(dict(Node="node.exe", Proxy="http://proxy.invalid"), True)
        self.assertEqual(opts["js_runtimes"], {"node": {"path": "node.exe"}})
        self.assertEqual(opts["proxy"], "http://proxy.invalid")
        self.assertEqual(opts["playlistend"], 101)
        self.assertTrue(opts["lazy_playlist"])
        self.assertEqual(opts["extract_flat"], "in_playlist")
        single = common_options({}, False)
        self.assertTrue(single["noplaylist"])
        self.assertEqual(single["playlistend"], 1)
        self.assertNotIn("extract_flat", single)
        self.assertEqual(single["retries"], 3)
        self.assertEqual(single["fragment_retries"], 3)
        self.assertFalse(single["skip_unavailable_fragments"])

    def test_without_ffmpeg(self):
        opts = download_options(dict(self.job, Quality=720, Fragments=0, Limit=32))
        self.assertEqual(opts["format"], "b[height<=720][ext=mp4]")
        self.assertEqual(opts["postprocessors"], [])
        self.assertEqual(opts["concurrent_fragment_downloads"], 1)
        self.assertEqual(opts["ratelimit"], 32768)
        for mode, key in [("MKV", "worker.needsFFmpeg"), ("MP3", "worker.audioFFmpeg")]:
            with self.subTest(mode=mode), self.assertRaises(ValueError) as error:
                download_options(dict(self.job, Mode=mode))
            self.assertEqual(str(error.exception), tr(key))

    def test_remux_and_subtitles(self):
        opts = download_options(
            dict(
                self.job,
                FFmpeg="ffmpeg",
                Quality=720,
                Sub=3,
                AutoSub=True,
                Fragments=20,
            )
        )
        self.assertEqual(opts["format"], "bv*[height<=720]+ba/b[height<=720]")
        self.assertEqual(opts["concurrent_fragment_downloads"], 16)
        self.assertTrue(opts["writeautomaticsub"])
        self.assertEqual(opts["subtitleslangs"], ["zh.*", "cmn.*", "en.*"])
        self.assertEqual(
            opts["postprocessors"],
            [
                dict(key="FFmpegVideoRemuxer", preferedformat="mp4"),
                dict(key="FFmpegSubtitlesConvertor", format="srt", when="before_dl"),
            ],
        )

    def test_audio_resume_name_is_locale_independent(self):
        self.addCleanup(select, None)
        job = dict(self.job, Mode="Audio", FFmpeg="ffmpeg", Quality=256, Naming=2)
        for language in ("zh-CN", "zh-TW", "en"):
            select(language)
            opts = download_options(job)
            self.assertEqual(opts["format"], "ba/b")
            self.assertEqual(opts["postprocessors"][0]["preferredquality"], "256")
            self.assertEqual(
                opts["outtmpl"]["default"],
                "%(upload_date|NA)s - %(title).76B [%(id).55B] [原音-256k].%(ext)s",
            )


class EventsTest(unittest.TestCase):
    def extract(self, info, url=URL):
        ydl = Mock()
        ydl.extract_info.return_value = info
        with redirect_stdout(StringIO()) as output:
            probe(ydl, url, playlist=True)
        ydl.extract_info.assert_called_once_with(url, download=False)
        self.assertTrue(output.getvalue().isascii())
        return json.loads(output.getvalue())

    def test_single_entry_metadata(self):
        entry = dict(
            title="视频",
            channel="News",
            duration=7.8,
            formats=[
                dict(height=2160, has_drm=True),
                dict(height=1440, vcodec="none"),
                dict(height=360),
                dict(height=720),
                dict(height=360),
            ],
        )
        self.assertEqual(
            self.extract(dict(entries=[None, entry])),
            dict(
                kind="meta",
                title="视频",
                author="News",
                duration=7,
                height=720,
                heights=[720, 360],
            ),
        )

    def test_playlist_limit_and_links(self):
        entries = [dict(_type="url", url=f"{URL}/{i}", id=str(i)) for i in range(101)]
        event = self.extract(dict(entries=entries))
        self.assertEqual(event["kind"], "list")
        self.assertTrue(event["more"])
        self.assertEqual(len(event["items"]), 100)
        self.assertEqual(
            event["items"][-1],
            dict(title="99", url=URL + "/99", author="", duration=0, height=0),
        )
        entries = [dict(webpage_url=URL), dict(_type="url", url="file:///skip")]
        event = self.extract(dict(entries=entries))
        self.assertFalse(event["more"])
        self.assertEqual([item["url"] for item in event["items"]], [URL])

    def test_twitter_playlist(self):
        url = "https://x.com/example/status/42"
        event = self.extract(
            dict(extractor_key="Twitter", entries=[dict(id="a"), dict(id="b")]),
            url + "/?ref=link",
        )
        self.assertEqual(
            [item["url"] for item in event["items"]],
            [url + "/video/1", url + "/video/2"],
        )

    def test_log_redaction(self):
        logger = Logger()
        with redirect_stdout(StringIO()) as output:
            logger.debug("[Merger] merging")
            logger.warning("\x1b[31mFailed\x1b[0m " + URL + "?token=private")
        self.assertEqual(
            [json.loads(line) for line in output.getvalue().splitlines()],
            [
                dict(kind="stage", phase="worker.processing"),
                dict(kind="warn", text="Failed [URL]"),
            ],
        )

    def test_progress_throttle_and_estimate(self):
        progress = progress_hook()
        data = dict(status="downloading", downloaded_bytes=1, total_bytes_estimate=3)
        with (
            patch("worker_events.time.monotonic", side_effect=[1, 1.1, 1.3]),
            redirect_stdout(StringIO()) as output,
        ):
            progress(dict(data, info_dict=dict(vcodec="none"), speed=8.5, eta=2))
            progress(data)
            progress(dict(data, info_dict=dict(acodec="none"), downloaded_bytes=4))
            progress(dict(status="finished"))
        self.assertEqual(
            [json.loads(line) for line in output.getvalue().splitlines()],
            [
                dict(
                    kind="progress",
                    phase="worker.audio",
                    got=1,
                    total=3,
                    speed=8,
                    eta=2,
                    percent=33.33,
                ),
                dict(
                    kind="progress",
                    phase="worker.video",
                    got=4,
                    total=3,
                    speed=0,
                    eta=0,
                    percent=100,
                ),
            ],
        )


if __name__ == "__main__":
    unittest.main()
