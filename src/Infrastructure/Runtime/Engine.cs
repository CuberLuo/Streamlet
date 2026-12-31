using System;
using System.IO;

namespace Streamlet
{
    internal static class Engine
    {
        public const string Version = BuildInfo.EngineVersion;
        public const string Release = BuildInfo.Release;
#if FULL
        public static readonly bool Full = true;
#else
        public static readonly bool Full = false;
#endif
        public static string Edition
        {
            get {
                return Locale.Text(Full ? "edition.full" : "edition.lite");
            }
        }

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

        public static bool Ready
        {
            get {
                return !String.IsNullOrEmpty(Python) && String.IsNullOrEmpty(InitIssue);
            }
        }

        public static void Init()
        {
            try
            {
                var tools = Full ? RuntimeDeployment.DeployTools(Root) : ToolDiscovery.Find(Base);
                RuntimeDeployment.DeployWorker(Runtime);
                Python = tools.Python;
                FFmpeg = tools.FFmpeg;
                Node = tools.Node;
                initError = null;
            }
            catch (Exception e)
            {
                initError = e.Message;
            }
        }
    }
}
