using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Streamlet
{
    internal sealed class ToolPaths
    {
        public string Python;
        public string FFmpeg;
        public string Node;
    }

    internal static class ToolDiscovery
    {
        public static ToolPaths Find(string baseDirectory)
        {
            var directories =
                new[] { Path.Combine(baseDirectory, "tools") }
                    .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
                    .Select(path => path.Trim().Trim('"'))
                    .Where(path => path.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(path) &&
                                   path.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) < 0);

            return new ToolPaths {
                Python = Candidates(directories, "python.exe").Concat(RegisteredPython()).FirstOrDefault(Supported),
                FFmpeg =
                    Candidates(directories, "ffmpeg.exe")
                        .FirstOrDefault(path => File.Exists(Path.Combine(Path.GetDirectoryName(path), "ffprobe.exe"))),
                Node = Candidates(directories, "node.exe").FirstOrDefault() ??
                       Candidates(directories, "deno.exe").FirstOrDefault()
            };
        }

        static IEnumerable<string> Candidates(IEnumerable<string> directories, string file)
        {
            return directories.Select(directory => Path.Combine(directory, file)).Where(File.Exists);
        }

        static IEnumerable<string> RegisteredPython()
        {
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using (var key = hive.OpenSubKey(@"SOFTWARE\Python\PythonCore"))
                {
                    if (key == null)
                        continue;
                    foreach (var version in key.GetSubKeyNames().OrderByDescending(x => x))
                    {
                        using (var install = key.OpenSubKey(version + @"\InstallPath"))
                        {
                            if (install == null)
                                continue;
                            var directory = Convert.ToString(install.GetValue(""));
                            if (String.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory))
                                continue;
                            var path = Path.Combine(directory, "python.exe");
                            if (File.Exists(path))
                                yield return path;
                        }
                    }
                }
            }
        }

        static bool Supported(string path)
        {
            try
            {
                var info = FileVersionInfo.GetVersionInfo(path);
                return (info.FileMajorPart == 3 && info.FileMinorPart >= 11) ||
                       (info.ProductMajorPart == 3 && info.ProductMinorPart >= 11);
            }
            catch
            {
                return false;
            }
        }
    }
}
