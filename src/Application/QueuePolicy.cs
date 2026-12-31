using System;
using System.Collections.Generic;
using System.Linq;

namespace Streamlet
{
    // Queue decisions are independent of WPF, worker processes and the filesystem.
    internal static class QueuePolicy
    {
        internal static bool Occupied(Media m)
        {
            return m.State == "run" || m.State == "wait";
        }

        internal static bool SameOutput(Media a, Media b)
        {
            return a.Url == b.Url && a.Mode == b.Mode && a.Quality == b.Quality &&
                   String.Equals((a.Folder ?? "").TrimEnd('\\', '/'), (b.Folder ?? "").TrimEnd('\\', '/'),
                                 StringComparison.OrdinalIgnoreCase);
        }

        internal static bool HasCompleted(IEnumerable<Media> queue, Media item, Func<string, bool> exists)
        {
            return queue.Any(j => j.State == "done" && SameOutput(j, item) && j.Sub == item.Sub &&
                                  j.Cover == item.Cover && j.AutoSub == item.AutoSub && j.Naming == item.Naming &&
                                  exists(j.File));
        }

        internal static bool Conflicts(IEnumerable<Media> queue, Media item, bool includePaused)
        {
            return queue.Any(j => j != item && (Occupied(j) || (includePaused && j.State == "pause")) &&
                                  SameOutput(j, item));
        }

        internal static Media[] Next(IList<Media> queue, int maxJobs)
        {
            int slots = Math.Max(0, Math.Min(4, maxJobs) - queue.Count(m => m.State == "run"));
            // Items are displayed newest first, but start in insertion order.
            return queue.Reverse().Where(m => m.State == "wait").Take(slots).ToArray();
        }
    }
}
