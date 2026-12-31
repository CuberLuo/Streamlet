using System;
using System.IO;
using System.Text;

namespace Streamlet
{
    internal static class LibraryStore
    {
        static string LegacyPath
        {
            get {
                return Path.Combine(Engine.Root, "library.json");
            }
        }

        // A second instance only needs the language for its startup message.
        sealed class Preferences
        {
            public Profile P { get; set; }
        }

        public static string ReadLanguage()
        {
            try
            {
                string json = ReadIfPresent(Engine.Store) ?? ReadIfPresent(LegacyPath);
                var saved = Decode<Preferences>(json);
                if (saved != null && saved.P != null && !String.IsNullOrWhiteSpace(saved.P.Language))
                    return saved.P.Language;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            return Profile.DefaultLanguage;
        }

        public static Library Read()
        {
            string json = ReadIfPresent(Engine.Store);
            if (json == null)
            {
                json = ReadIfPresent(LegacyPath);
                if (json == null)
                    return new Library();
                WriteSnapshot(json, false);
            }

            var data = Decode<Library>(json);
            if (data == null || data.P == null || data.Items == null || data.Items.Contains(null))
            {
                // Only start fresh when the damaged snapshot has been backed up successfully.
                File.Copy(Engine.Store, Engine.Store + "." + DateTime.UtcNow.Ticks + ".bak");
                return new Library();
            }

            NetworkSettings.Normalize(data.P);
            foreach (var item in data.Items)
                if (item.State == "run" || item.State == "wait")
                    item.State = "pause";
            return data;
        }

        // File.Exists also returns false for access errors. Only missing files mean first run.
        static string ReadIfPresent(string path)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        static T Decode<T>(string json)
            where T : class
        {
            if (String.IsNullOrWhiteSpace(json))
                return null;
            try
            {
                return JsonCodec.Create().Deserialize<T>(json);
            }
            catch (Exception error)
            {
                // The framework's numeric converters wrap format errors in System.Exception.
                var cause = error.GetBaseException();
                if (cause is ArgumentException || cause is InvalidOperationException || cause is InvalidCastException ||
                    cause is FormatException || cause is OverflowException || cause is NotSupportedException)
                    return null;
                throw;
            }
        }

        public static void Save(Library data)
        {
            WriteSnapshot(JsonCodec.Create().Serialize(data), true);
        }

        static void WriteSnapshot(string json, bool replace)
        {
            Directory.CreateDirectory(Engine.Root);
            string path = Engine.Store;
            string pending = path + "." + Guid.NewGuid().ToString("N") + ".new";
            try
            {
                File.WriteAllText(pending, json, new UTF8Encoding(false));
                if (replace && File.Exists(path))
                    File.Replace(pending, path, null);
                else
                    File.Move(pending, path);
            }
            finally
            {
                File.Delete(pending);
            }
        }
    }
}
