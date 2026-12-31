using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Streamlet
{
    internal static class ApplicationTests
    {
        const string Link = "https://example.org/video";

        internal static void Run()
        {
            CheckQueue();
            CheckLinks();
            CheckSettings();
            CheckScan();
            Console.WriteLine("PASS download queue, link parsing, settings and temporary file scan");
        }

        static void CheckQueue()
        {
            var profile = new Profile { Folder = Engine.Root, Mode = "MKV", Quality = 720, Cover = true };
            var row = new MediaSummary { title = "Clip", author = "Creator", duration = 90 };
            var clip = DownloadQueue.Create(profile, Link, row);
            if (clip.Url != Link || clip.Title != row.title || clip.Author != row.author || clip.Duration != 90 ||
                clip.Folder != Engine.Root || clip.Mode != "MKV" || clip.Quality != 720 || !clip.Cover)
                throw new Exception("Download options or playlist metadata missing");

            var done = DownloadQueue.Create(profile, Link + "/done", null);
            done.State = "done";
            done.File = Path.Combine(Engine.Root, "done.mkv");
            var queue = new List<Media> { done };
            var batch = new[] { clip, DownloadQueue.Create(profile, Link, null), new Media { Url = "invalid" },
                                DownloadQueue.Create(profile, done.Url, null) };
            int existing;
            int added = DownloadQueue.Add(queue, batch, path => path == done.File, out existing);
            if (added != 1 || existing != 1 || !queue.SequenceEqual(new[] { clip, done }))
                throw new Exception("Batch filtering or existing file count");

            clip.State = "pause";
            var failed = new Media { Url = Link + "/failed", State = "fail", Error = "timeout", Percent = 50 };
            queue.Add(failed);
            DownloadQueue.ResumeAll(queue, false);
            if (clip.State != "wait" || failed.State != "fail")
                throw new Exception("Resume should only affect paused downloads");
            DownloadQueue.ResumeAll(queue, true);
            if (failed.State != "wait" || done.State != "done")
                throw new Exception("Retry failed downloads");
            DownloadQueue.Begin(failed);
            if (failed.State != "run" || failed.Error != null || failed.Percent != 0)
                throw new Exception("Retry retained stale progress or error");
        }

        static void CheckLinks()
        {
            string error;
            var links = LinkParser.Parse(" " + Link + "\r\n" + Link + "/2\t" + Link, out error);
            if (error != null || !links.SequenceEqual(new[] { Link, Link + "/2" }))
                throw new Exception("Link order or deduplication");
            if (LinkParser.Parse("  ", out error) != null || error != "input.missing" ||
                LinkParser.Parse(Link + " https://user@example.org/", out error) != null ||
                error != "input.invalid" || LinkParser.Valid("ftp://example.org/file"))
                throw new Exception("Empty or invalid links");
            var hundred = String.Join(" ", Enumerable.Range(1, 100).Select(n => Link + "/" + n));
            if (LinkParser.Parse(hundred, out error).Count != 100 ||
                LinkParser.Parse(hundred + " " + Link, out error) != null || error != "input.limit")
                throw new Exception("Link batch size limit");
        }

        static void CheckSettings()
        {
            int value;
            if (!SettingsValidation.TryParseLimit("0", out value) || value != 0 ||
                SettingsValidation.TryParseLimit("-1", out value) || SettingsValidation.TryParseLimit("2MB", out value))
                throw new Exception("Rate limit validation");
            if (SettingsValidation.ValidConnections(true, 1) || !SettingsValidation.ValidConnections(true, 2) ||
                !SettingsValidation.ValidConnections(false, 1))
                throw new Exception("Forced range connection minimum");
            if (!SettingsValidation.ValidProxy("") || !SettingsValidation.ValidProxy("socks5h://localhost:1080/") ||
                SettingsValidation.ValidProxy("http://user@localhost/") ||
                SettingsValidation.ValidProxy("http://localhost/path"))
                throw new Exception("Proxy validation");
        }

        static void CheckScan()
        {
            string folder = Path.Combine(Engine.Root, "scan-" + Guid.NewGuid().ToString("N"));
            string parts = Path.Combine(folder, ".streamlet-0123456789abcdef01234567");
            Directory.CreateDirectory(parts);
            File.WriteAllBytes(Path.Combine(parts, "00001.part"), new byte[3]);
            File.WriteAllBytes(Path.Combine(parts, "joining.tmp"), new byte[2]);
            string legacy = Path.Combine(folder, "Clip [abc] [MP4-720p].mp4.part");
            File.WriteAllBytes(legacy, new byte[4]);
            File.WriteAllText(Path.Combine(folder, "unrelated.part"), "keep");
            var items = TemporaryFiles.Scan(folder);
            if (items.Count != 2 || !items[0].Directory || items[0].Path != parts || items[0].Size != 5 ||
                items[1].Directory || items[1].Path != legacy || items[1].Size != 4)
                throw new Exception("Temporary file selection, size or sorting");
            File.WriteAllText(Path.Combine(parts, "notes.txt"), "keep");
            if (TemporaryFiles.Scan(folder).Single().Path != legacy)
                throw new Exception("Folder containing unfamiliar files offered for cleanup");
        }
    }
}
