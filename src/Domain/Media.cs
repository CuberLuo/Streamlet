using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Streamlet
{
    public class Media
    {
        public string Url, Title, Author, File, Mode, Folder, Error, State = "wait", Log = "";
        public int Quality, Duration, Sub, Naming, Height;
        public long Size;
        public bool AutoSub, Cover;
        public string Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        public string TransferNote;

        // Only the summary is saved. A resumed worker rebuilds live progress from its cache.
        [ScriptIgnore]
        public string PhaseKey = "status.resolving", ProgressText = "";
        [ScriptIgnore]
        public int SecondsLeft;
        [ScriptIgnore]
        public double Percent;
        [ScriptIgnore]
        public List<Transfer> Streams = new List<Transfer>();
        [ScriptIgnore]
        public bool Expanded;
        [ScriptIgnore]
        public int Current = -1, PartPage;

        public void Note(string s)
        {
            if (String.IsNullOrWhiteSpace(s))
                return;
            Log += DateTime.Now.ToString("HH:mm:ss") + "   " + s.Trim() + "\n";
            if (Log.Length > 5400)
                Log = Log.Substring(Log.Length - 5400);
        }
    }
}
