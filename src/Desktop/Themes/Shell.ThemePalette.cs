using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace Streamlet
{
    public partial class Shell
    {
        const string Stage = "#F5F7FB", Strong = "#3167EC", AlwaysWhite = "#FFFEFF";
        static bool dark = true;
        static readonly Dictionary<string, SolidColorBrush> themeBrushes = new Dictionary<string, SolidColorBrush>();
        readonly Dictionary<bool, ResourceDictionary> themeResources = new Dictionary<bool, ResourceDictionary>();

        static readonly Dictionary<string, string> darkPalette = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase) {
            { Ink, "#F2F4FA" },       { Muted, "#A4AFC5" },     { White, "#242833" },     { Blue, "#82ACFF" },
            { Strong, "#427DF1" },    { Line, "#343A49" },      { Gray, "#1E222C" },      { Stage, "#191C24" },
            { Green, "#62DABB" },     { Red, "#FF858A" },       { Pale, "#2D4060" },      { "#F4F6FC", "#222630" },
            { "#E7EBF3", "#303542" }, { "#E1E9FF", "#2D4876" }, { "#576580", "#C0CADE" }, { "#35415A", "#DAE1F1" },
            { "#DDE3ED", "#3C4557" }, { "#DBE1EB", "#404958" }, { "#F5F8FF", "#252934" }, { "#DFE6F7", "#333946" },
            { "#D8E0F1", "#3D4659" }, { "#EFF3FF", "#2D4162" }, { "#8796B1", "#8999B6" }, { "#8491AA", "#919EB7" },
            { "#52617C", "#B5BFD2" }, { "#52617B", "#C1CCDF" }, { "#687693", "#A5B6CD" }, { "#273552", "#E3E9F7" },
            { "#ECF1FF", "#304878" }, { "#345AF6", "#9CBFFF" }, { "#E3EBFF", "#36435B" }, { "#DBE2F0", "#404B60" },
            { "#DCE3EF", "#404858" }, { "#BAC5D9", "#58647A" }, { "#E9EEFB", "#394254" }, { "#570C1C3B", "#99090B12" },
            { "#202F4C", "#3D4B64" }, { "#EAF0FF", "#313C53" }, { "#D8E2FF", "#3A5079" }, { "#BFCFFF", "#34456A" },
            { "#D1DCFF", "#4B5D81" }, { "#BDCEFF", "#486DA7" }, { "#9EB4FC", "#557CC4" }, { "#D5DFFF", "#3C5071" },
            { "#F0F4FF", "#212A3B" }, { "#EDF2FD", "#1D212B" }, { "#B3C1DA", "#52647E" }, { "#95ABCD", "#7185A3" },
            { "#EBF8F4", "#1E3939" }, { "#D4DEEF", "#393F50" }, { "#91A2BA", "#8998B5" }, { "#F1F5FF", "#2B3C5F" },
            { "#F7F9FC", "#202430" }, { "#FAFBFF", "#202530" }, { "#E6EDFA", "#3F4B60" }, { "#D2DFF9", "#415274" },
            { "#E9EBF2", "#383F4D" }, { "#5575EE", "#779EFF" }, { "#375B91", "#A4C1FB" }, { "#A6B5CC", "#536279" },
            { "#52688B", "#AEBCD4" }
        };

        static string Tone(string input)
        {
            string output;
            if (dark && darkPalette.TryGetValue(input, out output))
                return output;
            return input;
        }

        static Color ThemeColor(string key)
        {
            return (Color)ColorConverter.ConvertFromString(Tone(key));
        }

        static Brush B(string key)
        {
            SolidColorBrush brush;
            if (!themeBrushes.TryGetValue(key, out brush))
            {
                brush = new SolidColorBrush(ThemeColor(key));
                themeBrushes.Add(key, brush);
            }
            return brush;
        }

        static ResourceDictionary LoadThemeResources()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (var reader = new StreamReader(assembly.GetManifestResourceStream("Theme.xaml")))
            {
                var xml = reader.ReadToEnd()
                              .Replace("Background=\"White\"", "Background=\"#FFFFFF\"")
                              .Replace("Value=\"White\"", "Value=\"#FFFFFF\"");
                xml = Regex.Replace(xml, @"#[0-9a-fA-F]{6}\b", m => Tone(m.Value));
                return (ResourceDictionary)XamlReader.Parse(xml);
            }
        }

        void Skin()
        {
            dark = P.Dark;
            // Existing controls hold references to these brushes.
            foreach (var item in themeBrushes)
                if (!item.Value.IsFrozen)
                    item.Value.Color = ThemeColor(item.Key);

            if (!themeResources.ContainsKey(dark))
                themeResources[dark] = LoadThemeResources();
            Resources = themeResources[dark];
        }
    }
}
