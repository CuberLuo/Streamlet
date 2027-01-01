using System;
using System.IO;
using System.Linq;

namespace Streamlet
{
    public static class QA
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qa-" + Guid.NewGuid().ToString("N"));
                Engine.Root = root;
                PolicyTests.Run();
                StorageTests.Run();
                TransferTests.Run();
                SessionTests.Run();
                ApplicationTests.Run();
                if (args.Contains("--policy"))
                    return 0;

                Engine.Root = Path.Combine(root, "ui");
                Directory.CreateDirectory(Engine.Root);
                File.WriteAllText(Engine.Store, "{\"P\":{\"Motion\":false,\"HttpConnections\":16},\"Items\":[]}");
                Shell.RunUiTests(args.Contains("--screenshots"));
                Console.WriteLine("Isolated profile: " + Engine.Root);
                return 0;
            }
            catch (Exception err)
            {
                Console.WriteLine(err);
                return 1;
            }
        }
    }
}
