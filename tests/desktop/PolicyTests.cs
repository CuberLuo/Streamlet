using System;
using System.IO;
using System.Linq;

namespace Streamlet
{
    internal static class PolicyTests
    {
        internal static void Run()
        {
            CheckProfileMigration();
            CheckQueuePolicy();
            Console.WriteLine("PASS queue policy and profile migration");
        }

        static void CheckProfileMigration()
        {
            Directory.CreateDirectory(Engine.Root);
            File.WriteAllText(Engine.Store, "{\"P\":{\"Fragments\":4},\"Items\":[{\"State\":\"run\"}]}");
            var previous = LibraryStore.Read();
            if (!previous.P.StartupAnimation)
                throw new Exception("Older profiles should enable startup animation by default");
            if (previous.P.HttpConnections != 16 || previous.P.Fragments != 8 ||
                previous.Items.Single().State != "pause")
                throw new Exception("Default migration");

            File.WriteAllText(Engine.Store, "{\"P\":{\"Fragments\":6},\"Items\":[]}");
            var profile = LibraryStore.Read().P;
            if (profile.HttpConnections != 6 || profile.Fragments != 6)
                throw new Exception("Legacy preference");

            profile.HttpConnections = 4;
            profile.Fragments = 4;
            LibraryStore.Save(new Library { P = profile });
            var current = LibraryStore.Read().P;
            if (current.Fragments != 4 || current.HttpConnections != 4)
                throw new Exception("Explicit setting overwritten");
        }

        static void CheckQueuePolicy()
        {
            var oldest = new Media { Url = "https://example.org/1", Folder = @"C:\Videos" };
            var newest = new Media { Url = "https://example.org/2" };
            var active = new Media { Url = "https://example.org/3", State = "run" };
            var list = new[] { newest, oldest, active };
            if (QueuePolicy.Next(list, 2).Single() != oldest || QueuePolicy.Next(list, 1).Length != 0)
                throw new Exception("FIFO or slot limit");

            var other = new Media { Url = oldest.Url, Folder = @"c:\VIDEOS\" };
            if (!QueuePolicy.Conflicts(list, other, false))
                throw new Exception("Equivalent folder");
            oldest.State = "pause";
            if (QueuePolicy.Conflicts(list, other, false) || !QueuePolicy.Conflicts(list, other, true))
                throw new Exception("Pause collision");
            oldest.State = "done";
            if (!QueuePolicy.HasCompleted(list, other, x => true) || QueuePolicy.HasCompleted(list, other, x => false))
                throw new Exception("Duplicate detection");
        }
    }
}
