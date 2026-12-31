using System;

namespace Streamlet
{
    internal static class TransferTests
    {
        internal static void Run()
        {
            var media = new Media();
            var video = TransferProgress.Begin(media, new WorkerEvent
            {
                group = "video", track = "track.video", method = "Range", count = 4, prefix = 2, limit = 4
            });
            var parts = new WorkerEvent
            {
                group = "video", count = 6, limit = 2,
                parts = new[]
                {
                    new Piece { index = 2, state = "done" },
                    new Piece { index = 3, state = "done" },
                    new Piece { index = 4, state = "active" }
                }
            };
            TransferProgress.Update(media, parts);
            TransferProgress.Update(media, parts);
            if (video.Done != 3 || video.Active != 1 || video.Count != 6 || video.Limit != 2 ||
                video.At(1).state != "done" || video.At(6).state != "wait")
                throw new Exception("Repeated part events or resumed prefix counted incorrectly");

            TransferProgress.Begin(media, new WorkerEvent { group = "audio", track = "track.audio", method = "Range" });
            var fallback = TransferProgress.Begin(media, new WorkerEvent
            {
                group = "single", track = "track.audio", method = "HTTP", count = 1
            });
            if (media.Streams.Count != 2 || media.Current != 1 || media.Streams[0] != video || media.Streams[1] != fallback)
                throw new Exception("Audio fallback affected the wrong track");

            parts.group = "audio";
            if (TransferProgress.Update(media, parts) || fallback.Rows.Count != 0)
                throw new Exception("Stale parts changed a replacement stream");
            Console.WriteLine("PASS resumed segments, adaptive limits and track fallback");
        }
    }
}
