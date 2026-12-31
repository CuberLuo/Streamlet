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
        return queue.Any(j => j.State == "done" && SameOutput(j, item) && j.Sub == item.Sub && j.Cover == item.Cover &&
                              j.AutoSub == item.AutoSub && j.Naming == item.Naming && exists(j.File));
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

internal static class NetworkSettings
{
    internal const int DefaultHttp = 16;
    internal const int DefaultNative = 8;
    internal static readonly int[] Connections = { 1, 2, 4, 6, 8, 12, 16, 24, 32 };
    internal static readonly int[] Fragments = { 1, 2, 4, 6, 8, 12, 16 };

    internal static void Normalize(Profile p)
    {
        // v2.2 used 4 for both transports. Preserve its other explicit choices.
        if (p.HttpConnections == 0)
        {
            bool oldDefault = p.Fragments == 4;
            p.HttpConnections = oldDefault ? DefaultHttp : p.Fragments;
            if (oldDefault)
                p.Fragments = DefaultNative;
        }
        if (!Connections.Contains(p.HttpConnections))
            p.HttpConnections = DefaultHttp;
        if (!Fragments.Contains(p.Fragments))
            p.Fragments = DefaultNative;
        p.Parallel = Math.Max(1, Math.Min(4, p.Parallel));
        if (p.HttpConnections == 1)
            p.ForceRange = false;
    }
}
}
