using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Streamlet
{
    // The Python worker reads exactly one UTF-8 JSON line from stdin.
    internal static class WorkerCommand
    {
        public static byte[] Encode(Media media, Profile profile, bool probe)
        {
            var request =
                new { media.Url,         media.Mode,         media.Folder,  media.Quality,    media.Sub,
                      media.AutoSub,     media.Cover,        media.Naming,  profile.Language, profile.HttpConnections,
                      profile.Fragments, profile.ForceRange, profile.Limit, profile.Proxy,    profile.Playlist,
                      Probe = probe,     Engine.FFmpeg,      Engine.Node };
            return Encoding.UTF8.GetBytes(JsonCodec.Create().Serialize(request) + "\n");
        }

        public static ProcessStartInfo StartInfo()
        {
            var info = new ProcessStartInfo(Engine.Python,
                                            "-I -B -X utf8 -u worker.py") { WorkingDirectory = Engine.Runtime,
                                                                            UseShellExecute = false,
                                                                            CreateNoWindow = true,
                                                                            RedirectStandardInput = true,
                                                                            RedirectStandardOutput = true,
                                                                            RedirectStandardError = true,
                                                                            StandardOutputEncoding = Encoding.UTF8,
                                                                            StandardErrorEncoding = Encoding.UTF8 };
            info.EnvironmentVariables["PATH"] = SearchPath(info.EnvironmentVariables["PATH"]);
            return info;
        }

        static string SearchPath(string inherited)
        {
            if (!Engine.Full)
                return Path.Combine(Engine.Base, "tools") + ";" + inherited;

            // The full edition resolves executables only from its bundle and Windows.
            return String.Join(";", Path.GetDirectoryName(Engine.FFmpeg), Path.GetDirectoryName(Engine.Node),
                               Path.GetDirectoryName(Engine.Python), Environment.SystemDirectory,
                               Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        }
    }
}
