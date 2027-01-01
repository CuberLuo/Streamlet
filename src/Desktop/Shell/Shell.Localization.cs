using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Streamlet
{
    public partial class Shell
    {
        string WindowTitle()
        {
            return "Streamlet   " + Engine.Release + "   ·   " + Engine.Edition;
        }

        static void SetHint(Button button, string label)
        {
            button.ToolTip = label;
            AutomationPropertiesName(button, label);
        }

        void LocalizeFrame()
        {
            Title = WindowTitle();
            bool english = Locale.Code == "en";
            brandTitle.Visibility = english ? Visibility.Collapsed : Visibility.Visible;
            brandName.FontSize = english ? 16 : 11.5;
            brandName.Foreground = B(english ? Ink : Muted);
            var names = PageNames();
            for (int k = 0; k < nav.Length; k++)
            {
                ((TextBlock)((Grid)nav[k].Content).Children[1]).Text = names[k];
                AutomationPropertiesName(nav[k], names[k]);
            }
            SetHint(minimizeButton, Locale.Text("window.minimize"));
            SetHint(maximize, Locale.Text("window.maximize"));
            SetHint(closeButton, Locale.Text("common.close"));
            ReflectTheme();
            Language = System.Windows.Markup.XmlLanguage.GetLanguage(Locale.Code);
            FontFamily = new FontFamily(Locale.Code == "zh-TW" ? "Segoe UI, Microsoft JhengHei UI, Microsoft JhengHei"
                                                               : "Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
        }

        void ApplyLanguage(string code)
        {
            Locale.Select(code);
            P.Language = Locale.Code;
            LocalizeFrame();
            Navigate(page);
        }
    }
}
