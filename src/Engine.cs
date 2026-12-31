using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Streamlet
{
static class Engine
{
    public const string Version = "2026.12.12";
    public const string Release = "2.3.0";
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
                                         "range_plan.py", "range_http.py", "range_cache.py", "range_transfer.py",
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
}
}
