using System;
using System.IO;
using System.Linq;

namespace Streamlet
{
    internal static class StorageTests
    {
        internal static void Run()
        {
            string root = Engine.Root;
            try
            {
                Engine.Root = Path.Combine(root, "storage");
                Directory.CreateDirectory(Engine.Root);
                CheckLegacyCopy();
                CheckLockedSnapshot();
                CheckDamagedSnapshot();
                Console.WriteLine("PASS library migration, file locks and backup recovery");
            }
            finally
            {
                Engine.Root = root;
            }
        }

        static void CheckLegacyCopy()
        {
            const string snapshot = "{\"P\":{\"Language\":\"en\"},\"Items\":[{\"Title\":\"demo\",\"State\":\"wait\"}]}";
            string previous = Path.Combine(Engine.Root, "library.json");
            File.WriteAllText(previous, snapshot);
            if (LibraryStore.ReadLanguage() != "en" || File.Exists(Engine.Store))
                throw new Exception("Reading a language must not migrate a library");

            var library = LibraryStore.Read();
            if (library.Items.Single().State != "pause" || File.ReadAllText(previous) != snapshot)
                throw new Exception("Legacy migration changed a saved job");
            library.P.Language = "zh-TW";
            LibraryStore.Save(library);
            if (LibraryStore.ReadLanguage() != "zh-TW" || File.ReadAllText(previous) != snapshot)
                throw new Exception("Current library should take precedence");
        }

        static void CheckLockedSnapshot()
        {
            string before = File.ReadAllText(Engine.Store);
            using (File.Open(Engine.Store, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                try
                {
                    LibraryStore.Read();
                    throw new Exception("Locked library treated as empty");
                }
                catch (IOException) { }
                try
                {
                    LibraryStore.Save(new Library());
                    throw new Exception("Locked library overwritten");
                }
                catch (IOException) { }
            }
            if (File.ReadAllText(Engine.Store) != before || Directory.GetFiles(Engine.Root, "*.new").Any())
                throw new Exception("Failed save changed the snapshot or left pending output");
        }

        static void CheckDamagedSnapshot()
        {
            const string damaged = "{\"P\":";
            File.WriteAllText(Engine.Store, damaged);
            var fresh = LibraryStore.Read();
            var backup = Directory.GetFiles(Engine.Root, "*.bak").Single();
            if (fresh.Items.Count != 0 || File.ReadAllText(backup) != damaged)
                throw new Exception("Damaged library was not backed up");
        }
    }
}
