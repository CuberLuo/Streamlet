using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Streamlet
{
public class Profile
{
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "拾流");
    public string Mode = "MP4", Proxy = "";
    public string Language = Locale.Default;
    public bool Dark = true, Motion = true, ForceRange;
    public int Quality, Parallel = 2, Fragments = 4, Limit, Sub, Naming;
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
    public Profile P = new Profile();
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
    public long got, total, speed;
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
    public int Count, Prefix;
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
    public int count, prefix;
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

static class Engine
{
    public const string Version = "2026.12.12";
    public const string Release = "2.2.0";
#if FULL
    public static readonly bool Full = true;
    public static string Edition
    {
        get {
            return Locale.Text("edition.full");
        }
    }
#else
    public static readonly bool Full = false;
    public static string Edition
    {
        get {
            return Locale.Text("edition.lite");
        }
    }
#endif
    public static string Root =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Streamlet");
    public static string Base = AppDomain.CurrentDomain.BaseDirectory;
    public static string Runtime
    {
        get {
            return Path.Combine(Root, "runtime", Version + "-v" + Release);
        }
    }
    public static string Store
    {
        get {
            return Path.Combine(Root, "library-v2.json");
        }
    }
    public static string Python, FFmpeg, Node;
    static string initError;
    public static string InitIssue
    {
        get {
            return initError ?? (Python == null ? Locale.Text("runtime.missingPython") : "");
        }
    }
    public static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024, RecursionLimit = 64 };
    }
    static IEnumerable<string> Candidates(string file)
    {
        foreach (var dir in new[] { Path.Combine(Base, "tools") }.Concat(
                     (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')))
        {
            var s = dir.Trim().Trim('"');
            if (String.IsNullOrEmpty(s) || !Path.IsPathRooted(s) ||
                s.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            string p = Path.Combine(s, file);
            if (File.Exists(p))
                yield return p;
        }
        if (file == "python.exe")
        {
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using (var k = hive.OpenSubKey(@"SOFTWARE\Python\PythonCore"))
                {
                    if (k == null)
                        continue;
                    foreach (var ver in k.GetSubKeyNames().OrderByDescending(x => x))
                    {
                        using (var d = k.OpenSubKey(ver + @"\InstallPath"))
                        {
                            if (d == null)
                                continue;
                            var path = Path.Combine(Convert.ToString(d.GetValue("")), "python.exe");
                            if (File.Exists(path))
                                yield return path;
                        }
                    }
                }
            }
        }
    }
    static bool Supported(string path)
    {
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            return v.FileMajorPart == 3 && v.FileMinorPart >= 11 || v.ProductMajorPart == 3 && v.ProductMinorPart >= 11;
        }
        catch
        {
            return false;
        }
    }
    public static bool Ready
    {
        get {
            return !String.IsNullOrEmpty(Python) && String.IsNullOrEmpty(InitIssue);
        }
    }
    static void DeployTools()
    {
        string target = Path.Combine(Root, "runtime", "tools-2.0.0-x64");
        Python = Path.Combine(target, "python", "python.exe");
        Node = Path.Combine(target, "node", "node.exe");
        FFmpeg = Path.Combine(target, "media", "ffmpeg.exe");
        string flag = Path.Combine(target, ".ready");
        if (File.Exists(flag) && File.Exists(Python) && File.Exists(Node) && File.Exists(FFmpeg) &&
            File.Exists(Path.Combine(target, "media", "ffprobe.exe")) &&
            File.Exists(Path.Combine(target, "python", "python313.zip")))
            return;
        Directory.CreateDirectory(target);
        if (File.Exists(flag))
            File.Delete(flag);
        string prefix = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("runtime.zip")) using (
            var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            foreach (var item in archive.Entries)
            {
                if (item.Name.Length == 0)
                    continue;
                string file = Path.GetFullPath(Path.Combine(target, item.FullName));
                if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (var input = item.Open()) using (var output = File.Create(file))
                {
                    input.CopyTo(output);
                }
            }
        }
        File.WriteAllText(flag, Release);
    }
    public static string ReadLanguage()
    {
        try
        {
            return Json().Deserialize<Library>(File.ReadAllText(Store)).P.Language;
        }
        catch
        {
            return Locale.Default;
        }
    }
    public static void Init()
    {
        try
        {
            Directory.CreateDirectory(Runtime);
            if (Full)
                DeployTools();
            else
            {
                Python = Candidates("python.exe").FirstOrDefault(Supported);
                FFmpeg = Candidates("ffmpeg.exe")
                             .FirstOrDefault(x => File.Exists(Path.Combine(Path.GetDirectoryName(x), "ffprobe.exe")));
                Node = Candidates("node.exe").FirstOrDefault() ?? Candidates("deno.exe").FirstOrDefault();
            }
            foreach (var name in new[] { "engine.whl", "ejs.whl", "worker.py", "segments.py", "localize.py",
                                         "zh-CN.json", "zh-TW.json", "en.json" })
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                {
                    string path = Path.Combine(Runtime, name);
                    using (var mem = new MemoryStream())
                    {
                        stream.CopyTo(mem);
                        var bytes = mem.ToArray();
                        if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
                            File.WriteAllBytes(path, bytes);
                    }
                }
            }
        }
        catch (Exception e)
        {
            initError = e.Message;
        }
    }
    public static Library Read()
    {
        string previous = Path.Combine(Root, "library.json");
        if (!File.Exists(Store) && File.Exists(previous))
            File.Copy(previous, Store, false);
        if (File.Exists(Store))
        {
            try
            {
                Library data = Json().Deserialize<Library>(File.ReadAllText(Store));
                foreach (var item in data.Items)
                    if (item.State == "run" || item.State == "wait")
                        item.State = "pause";
                return data;
            }
            catch
            {
                File.Copy(Store, Store + "." + DateTime.Now.Ticks + ".bak");
            }
        }
        return new Library();
    }
    public static void Save(Library data)
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(Store + ".new", Json().Serialize(data), new UTF8Encoding(false));
        if (File.Exists(Store))
            File.Replace(Store + ".new", Store, null);
        else
            File.Move(Store + ".new", Store);
    }
}

// Each transfer owns its Python process and its FFmpeg / JavaScript child processes.
public sealed class Runner
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateJobObject(IntPtr sa, string name);
    [DllImport("kernel32.dll")]
    static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")]
    static extern bool TerminateJobObject(IntPtr job, uint code);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    IntPtr group;
    Process proc;
    volatile bool stopped;
    Dispatcher ui;
    public void Start(Media m, Profile p, bool probe, Action<Event> report, Action<int, string> done)
    {
        ui = Dispatcher.CurrentDispatcher;
        string json =
            Engine.Json().Serialize(new { m.Url, m.Mode, m.Folder, m.Quality, m.Sub, m.AutoSub, m.Cover, m.Naming,
                                          p.Language, p.Fragments, p.ForceRange, p.Limit, p.Proxy, p.Playlist,
                                          Probe = probe, FFmpeg = Engine.FFmpeg, Node = Engine.Node });
        string error = "";
        try
        {
            if (!Engine.Ready)
                throw new Exception(Engine.InitIssue);
            var info = new ProcessStartInfo(Engine.Python,
                                            "-I -B -X utf8 -u worker.py") { UseShellExecute = false,
                                                                            CreateNoWindow = true,
                                                                            RedirectStandardInput = true,
                                                                            RedirectStandardOutput = true,
                                                                            RedirectStandardError = true,
                                                                            StandardOutputEncoding = Encoding.UTF8,
                                                                            StandardErrorEncoding = Encoding.UTF8,
                                                                            WorkingDirectory = Engine.Runtime };
            info.EnvironmentVariables["PATH"] =
                Engine.Full ? String.Join(";", Path.GetDirectoryName(Engine.FFmpeg), Path.GetDirectoryName(Engine.Node),
                                          Path.GetDirectoryName(Engine.Python), Environment.SystemDirectory,
                                          Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                            : Path.Combine(Engine.Base, "tools") + ";" + info.EnvironmentVariables["PATH"];
            proc = new Process { StartInfo = info };
            proc.Start();
            group = CreateJobObject(IntPtr.Zero, null);
            if (group != IntPtr.Zero && !AssignProcessToJobObject(group, proc.Handle))
            {
                CloseHandle(group);
                group = IntPtr.Zero;
            }
            proc.ErrorDataReceived += (s, e) =>
            {
                if (!String.IsNullOrEmpty(e.Data))
                    error = e.Data.Substring(0, Math.Min(e.Data.Length, 450));
            };
            proc.BeginErrorReadLine();
            byte[] raw = Encoding.UTF8.GetBytes(json + "\n");
            proc.StandardInput.BaseStream.Write(raw, 0, raw.Length);
            proc.StandardInput.Close();
            ThreadPool.QueueUserWorkItem(delegate {
                int exit = -1;
                try
                {
                    var parser = Engine.Json();
                    string line;
                    while ((line = proc.StandardOutput.ReadLine()) != null)
                    {
                        if (stopped || !line.StartsWith("{"))
                            continue;
                        Event evt;
                        try
                        {
                            evt = parser.Deserialize<Event>(line);
                        }
                        catch
                        {
                            continue;
                        }
                        ui.BeginInvoke(new Action(() =>
                                                  {
                                                      if (!stopped)
                                                          report(evt);
                                                  }));
                    }
                    proc.WaitForExit();
                    exit = proc.ExitCode;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                ui.BeginInvoke(new Action(() =>
                                          {
                                              Release();
                                              if (!stopped)
                                                  done(exit, error);
                                          }));
            });
        }
        catch (Exception e)
        {
            Stop();
            Release();
            ui.BeginInvoke(new Action(() => done(-1, e.Message)));
        }
    }
    void Release()
    {
        if (group != IntPtr.Zero)
        {
            CloseHandle(group);
            group = IntPtr.Zero;
        }
        if (proc != null)
            proc.Dispose();
    }
    public void Stop()
    {
        stopped = true;
        try
        {
            if (group == IntPtr.Zero || !TerminateJobObject(group, 2))
            {
                if (proc != null && !proc.HasExited)
                    proc.Kill();
            }
            if (proc != null)
                proc.WaitForExit(1200);
        }
        catch
        {
        }
        if (group != IntPtr.Zero)
        {
            CloseHandle(group);
            group = IntPtr.Zero;
        }
    }
}
}
