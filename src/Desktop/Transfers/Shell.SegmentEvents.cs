using System;
using System.Linq;

namespace Streamlet
{
    public partial class Shell
    {
        static void SegmentEvent(Media media, WorkerEvent message)
        {
            if (message.kind == "segments")
            {
                var transfer = TransferProgress.Begin(media, message);
                media.PartPage = Math.Max(0, transfer.Prefix / PartsPerPage);
                if (message.reused > 0)
                    transfer.Reason += " " + Bytes(message.reused);
                media.Note(Locale.Text(transfer.TrackKey) + "   ·   " + Protocol(transfer) +
                           (transfer.Count > 1 ? "   ·   " + transfer.Count + Locale.Text("parts.unit") : "") +
                           (transfer.Reason == "" ? "" : "   ·   " + transfer.Reason));
            }
            else if (!TransferProgress.Update(media, message))
                return;

            media.TransferNote = String.Join("    /    ", media.Streams.Select(DescribeTransfer));
        }

        static string DescribeTransfer(Transfer transfer)
        {
            string description = Locale.Text(transfer.TrackKey) + "  " + Protocol(transfer);
            if (transfer.Count > 1)
                description += "  " + transfer.Done + " / " + transfer.Count + Locale.Text("parts.unit");
            return description;
        }
    }
}
