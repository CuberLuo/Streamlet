using System;

namespace Streamlet
{
    // A worker can switch transports or send parts from several tracks in one job.
    internal static class TransferProgress
    {
        internal static Transfer Begin(Media media, WorkerEvent message)
        {
            var transfer = new Transfer { Key = message.group,     TrackKey = message.track ?? "track.media",
                                          Method = message.method, Count = message.count,
                                          Limit = message.limit,   Size = message.size,
                                          Prefix = message.prefix, Reason = message.text ?? "" };

            // A single HTTP stream supersedes only the last Range attempt on the same track.
            var streams = media.Streams;
            if (streams.Count > 0 && transfer.Method == "HTTP")
            {
                var previous = streams[streams.Count - 1];
                if (previous.Method == "Range" && previous.TrackKey == transfer.TrackKey)
                    streams.RemoveAt(streams.Count - 1);
            }
            streams.Add(transfer);
            media.Current = streams.Count - 1;
            media.Percent = 0;
            media.ProgressText = "";
            media.PhaseKey = "status.connecting";
            return transfer;
        }

        internal static bool Update(Media media, WorkerEvent message)
        {
            var transfer = media.Streams.Find(stream => stream.Key == message.group);
            if (transfer == null || message.parts == null)
                return false;

            transfer.Count = Math.Max(transfer.Count, message.count);
            if (message.limit > 0)
                transfer.Limit = message.limit;
            foreach (var part in message.parts)
                if (part != null && part.index > 0)
                    transfer.Rows[part.index] = part;
            return true;
        }
    }
}
