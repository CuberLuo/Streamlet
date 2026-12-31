using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Streamlet
{
    internal static class Locale
    {
        internal const string Default = Profile.DefaultLanguage;
        internal static readonly string[] Codes = { Default, "zh-TW", "en" };
        internal static readonly string[] Names = { "简体中文", "繁體中文", "English" };
        static readonly Dictionary<string, string> fallback = Load(Default);
        static Dictionary<string, string> active = fallback;

        internal static int Index { get; private set; }
        internal static string Code
        {
            get {
                return Codes[Index];
            }
        }

        static Dictionary<string, string> Load(string code)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(code + ".json"))
            using (var reader = new StreamReader(stream))
            {
                return JsonCodec.Create().Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
            }
        }

        internal static void Select(string code)
        {
            int next = Math.Max(0, Array.IndexOf(Codes, code));
            if (Index == next)
                return;
            active = next == 0 ? fallback : Load(Codes[next]);
            Index = next;
        }

        internal static string Text(string key, params object[] args)
        {
            string value;
            if (!active.TryGetValue(key, out value) && !fallback.TryGetValue(key, out value))
                return key;
            return args.Length == 0 ? value : String.Format(value, args);
        }
    }
}
