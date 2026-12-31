using System;
using System.Linq;

namespace Streamlet
{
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
