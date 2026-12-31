using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace Streamlet
{
    internal static class RuntimeDeployment
    {
        public static void DeployWorker(string directory)
        {
            Directory.CreateDirectory(directory);
            var assembly = Assembly.GetExecutingAssembly();
            foreach (var name in assembly.GetManifestResourceNames())
            {
                var extension = Path.GetExtension(name);
                if (extension != ".whl" && extension != ".py" && extension != ".json")
                    continue;
                if (name != Path.GetFileName(name))
                    throw new InvalidDataException(name);

                string path = Path.Combine(directory, name);
                using (var stream = assembly.GetManifestResourceStream(name))
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    var bytes = memory.ToArray();
                    if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
                        File.WriteAllBytes(path, bytes);
                }
            }
        }

        public static ToolPaths DeployTools(string root)
        {
            // The bundled tools have their own cache lifetime across application releases.
            string target = Path.Combine(root, "runtime", "tools-2.0.0-x64");
            var tools = new ToolPaths { Python = Path.Combine(target, "python", "python.exe"),
                                        Node = Path.Combine(target, "node", "node.exe"),
                                        FFmpeg = Path.Combine(target, "media", "ffmpeg.exe") };
            string flag = Path.Combine(target, ".ready");
            if (File.Exists(flag) && File.Exists(tools.Python) && File.Exists(tools.Node) &&
                File.Exists(tools.FFmpeg) && File.Exists(Path.Combine(target, "media", "ffprobe.exe")) &&
                File.Exists(Path.Combine(target, "python", "python313.zip")))
                return tools;

            Directory.CreateDirectory(target);
            File.Delete(flag);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("runtime.zip"))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                Extract(archive, target);
            }
            File.WriteAllText(flag, BuildInfo.Release);
            return tools;
        }

        static void Extract(ZipArchive archive, string target)
        {
            string prefix = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
            foreach (var item in archive.Entries)
            {
                if (item.Name.Length == 0)
                    continue;
                string file = Path.GetFullPath(Path.Combine(target, item.FullName));
                if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(item.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (var input = item.Open())
                using (var output = File.Create(file))
                {
                    input.CopyTo(output);
                }
            }
        }
    }
}
