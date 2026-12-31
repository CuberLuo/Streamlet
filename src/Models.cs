using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Streamlet
{
public class Profile
{
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "拾流");
    public string Mode = "MP4", Proxy = "";
    public string Language = Locale.Default;
    public bool Dark = true, Motion = true, ForceRange;
    public int Quality, Parallel = 2, Fragments = NetworkSettings.DefaultNative, HttpConnections, Limit, Sub, Naming;
    public bool AutoSub, Cover, Playlist;
}
public class Media
{
    public string Url, Title, Author, File, Mode, Folder, Error, State = "wait", Log = "";
    public int Quality, Duration, Sub, Naming, Height;
    public long Size;
    public bool AutoSub, Cover;
    public string Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
    [ScriptIgnore]
    public Runner Run;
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
    public string TransferNote;
    public void Note(string s)
    {
        if (String.IsNullOrWhiteSpace(s))
            return;
        Log += DateTime.Now.ToString("HH:mm:ss") + "   " + s.Trim() + "\n";
        if (Log.Length > 5400)
            Log = Log.Substring(Log.Length - 5400);
    }
}
public class Library
{
    public Profile P = new Profile { HttpConnections = NetworkSettings.DefaultHttp };
    public List<Media> Items = new List<Media>();
}
public class Row
{
    public string title, url, author;
    public int duration, height;
}
public class Piece
{
    public int index;
    public long got, total, speed, start;
    public string state;
}
public class Transfer
{
    public string Key, Method, TrackKey, Reason;
    public string Track
    {
        get {
            return Locale.Text(TrackKey);
        }
    }
    public int Count, Prefix, Limit;
    public long Size;
    public Dictionary<int, Piece> Rows = new Dictionary<int, Piece>();
    public int Done
    {
        get {
            return Prefix + Rows.Values.Count(x => x.state == "done" && x.index > Prefix);
        }
    }
    public int Active
    {
        get {
            return Rows.Values.Count(x => x.state == "active");
        }
    }
    public Piece At(int i)
    {
        Piece p;
        return Rows.TryGetValue(i, out p) ? p : new Piece { index = i, state = i <= Prefix ? "done" : "wait" };
    }
}
public class Event : Row
{
    public int count, prefix, limit;
    public long reused;
    public string group, method;
    public Piece[] parts;
    public string kind, text, path, track, phase;
    public long got, total, speed, size;
    public double percent;
    public int eta;
    public int[] heights;
    public Row[] items;
    public bool more, checking;
}

}
