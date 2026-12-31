using System;
using System.IO;

namespace Streamlet
{
    // Field names are part of the library-v2.json format.
    public class Profile
    {
        public const string DefaultLanguage = "zh-CN";

        public string Language = DefaultLanguage;
        public bool Dark = true;
        public bool Motion = true;
        public bool StartupAnimation = true;

        public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "拾流");
        public string Mode = "MP4";
        public int Quality, Sub, Naming;
        public bool AutoSub, Cover, Playlist;

        public string Proxy = "";
        public int Parallel = 2;
        public int Fragments = NetworkSettings.DefaultNative;
        // Zero means the saved profile predates separate HTTP and fragment limits.
        public int HttpConnections;
        public int Limit;
        public bool ForceRange;
    }
}
