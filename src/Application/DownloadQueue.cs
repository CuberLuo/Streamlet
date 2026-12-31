using System;
using System.Collections.Generic;

namespace Streamlet
{
    internal static class DownloadQueue
    {
        internal static Media Create(Profile profile, string link, MediaSummary row)
        {
            return new Media { Url = link,
                               Folder = profile.Folder,
                               Mode = profile.Mode,
                               Quality = profile.Quality,
                               Sub = profile.Sub,
                               AutoSub = profile.AutoSub,
                               Cover = profile.Cover,
                               Naming = profile.Naming,
                               Title = row == null ? null : row.title,
                               Author = row == null ? null : row.author,
                               Duration = row == null ? 0 : row.duration };
        }

        internal static int Add(IList<Media> queue, IEnumerable<Media> jobs, Func<string, bool> exists,
                                out int existing)
        {
            int added = 0;
            existing = 0;
            foreach (var item in jobs)
            {
                if (QueuePolicy.HasCompleted(queue, item, exists))
                {
                    existing++;
                    continue;
                }
                if (!LinkParser.Valid(item.Url) || QueuePolicy.Conflicts(queue, item, true))
                    continue;
                // Insert immediately so subsequent items in the same batch see this output.
                queue.Insert(0, item);
                added++;
            }
            return added;
        }

        internal static bool TryResume(IEnumerable<Media> queue, Media item)
        {
            if (QueuePolicy.Conflicts(queue, item, false))
                return false;
            item.State = "wait";
            return true;
        }

        internal static void ResumeAll(IList<Media> queue, bool retryFailures)
        {
            foreach (var item in queue)
            {
                bool eligible = retryFailures ? item.State == "fail" || item.State == "cancel" : item.State == "pause";
                if (eligible)
                    TryResume(queue, item);
            }
        }

        internal static void Begin(Media m)
        {
            m.Streams.Clear();
            m.TransferNote = null;
            m.Current = -1;
            m.PartPage = 0;
            m.State = "run";
            m.PhaseKey = "status.resolving";
            m.Percent = 0;
            m.ProgressText = "";
            m.Error = null;
            m.File = null;
        }
    }
}
