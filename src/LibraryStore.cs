using System;
using System.IO;
using System.Text;

namespace Streamlet
{
internal static class LibraryStore
{
    public static Library Read()
    {
        string previous = Path.Combine(Engine.Root, "library.json");
        if (!File.Exists(Engine.Store) && File.Exists(previous))
            File.Copy(previous, Engine.Store, false);
        if (File.Exists(Engine.Store))
        {
            try
            {
                Library data = Engine.Json().Deserialize<Library>(File.ReadAllText(Engine.Store));
                if (data == null || data.P == null || data.Items == null)
                    throw new InvalidDataException();
                NetworkSettings.Normalize(data.P);
                foreach (var item in data.Items)
                    if (item.State == "run" || item.State == "wait")
                        item.State = "pause";
                return data;
            }
            catch
            {
                File.Copy(Engine.Store, Engine.Store + "." + DateTime.Now.Ticks + ".bak");
            }
        }
        return new Library();
    }
    public static void Save(Library data)
    {
        Directory.CreateDirectory(Engine.Root);
        File.WriteAllText(Engine.Store + ".new", Engine.Json().Serialize(data), new UTF8Encoding(false));
        if (File.Exists(Engine.Store))
            File.Replace(Engine.Store + ".new", Engine.Store, null);
        else
            File.Move(Engine.Store + ".new", Engine.Store);
    }
}

}
