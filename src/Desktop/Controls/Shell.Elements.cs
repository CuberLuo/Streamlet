using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace Streamlet
{
    public partial class Shell
    {
        const string Ink = "#1C2943", Blue = "#375EF1", Muted = "#687790", Line = "#E1E7F0", Gray = "#F4F7FC",
                     Pale = "#E8EEFF", Green = "#058363", Red = "#D44850", White = "#FFFFFF", Clear = "Transparent";
        const string Download = "\uE896", Folder = "\uE8B7", Gear = "\uE713", Help = "\uE897", History = "\uE930",
                     Pause = "\uE769", Play = "\uE768", CloseX = "\uE711", Trash = "\uE74D", Check = "\uE73E",
                     Paste = "\uE77F", Link = "\uE71B", Tune = "\uE9E9", Alert = "\uE7BA", Copy = "\uE8C8",
                     Retry = "\uE72C", More = "\uE712";

        static TextBlock T(string label, double size = 13, string color = Ink, bool bold = false)
        {
            return new TextBlock { Text = label,
                                   FontSize = size,
                                   Foreground = B(color),
                                   FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                                   VerticalAlignment = VerticalAlignment.Center,
                                   TextTrimming = TextTrimming.CharacterEllipsis };
        }

        static TextBlock Para(string s, double size = 13, string color = Muted)
        {
            var t = T(s, size, color);
            t.TextWrapping = TextWrapping.Wrap;
            t.LineHeight = Math.Ceiling(size * 1.66);
            return t;
        }

        static TextBlock I(string code, double size = 16, string color = Muted)
        {
            var t = T(code, size, color);
            t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            t.TextAlignment = TextAlignment.Center;
            return t;
        }

        static Border Box(UIElement child, string fill = White, string stroke = null, double round = 10, double pad = 0)
        {
            return new Border { Child = child,
                                Background = B(fill),
                                CornerRadius = new CornerRadius(round),
                                Padding = new Thickness(pad),
                                BorderBrush = stroke == null ? null : B(stroke),
                                BorderThickness = new Thickness(stroke == null ? 0 : 1) };
        }

        static Button Btn(string title, Action action, string glyph = null, string style = "", string tip = null)
        {
            string fg = style == "main"     ? AlwaysWhite
                        : style == "link"   ? Blue
                        : style == "danger" ? Red
                        : style == "flat"   ? Muted
                                            : Ink;
            var h = Stack(true);
            if (glyph != null)
                Add(h, I(glyph, title == "" ? 16 : 15, fg)).Margin = M(0, 0, title == "" ? 0 : 7);
            if (title != "")
                Add(h, T(title, 13, fg, style == "main"));
            var btn =
                new Button { Content = h, HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = tip };
            if (style != "")
            {
                btn.Background = B(style == "main" ? Strong : Clear);
                btn.BorderThickness = new Thickness(0);
            }
            if (title == "")
            {
                btn.Width = 34;
                btn.Height = 34;
                btn.Padding = new Thickness(0);
            }
            else if (style == "flat" || style == "link" || style == "danger")
                btn.Padding = M(8, 0, 8);
            if (action != null)
                btn.Click += (s, e) => action();
            AutomationProperties.SetName(btn, title == "" ? tip ?? Locale.Text("common.action") : title);
            return btn;
        }

        static ComboBox Combo(string[] labels, int index, double width = Double.NaN)
        {
            return new ComboBox { ItemsSource = labels, SelectedIndex = Math.Max(0, index), Width = width,
                                  FontSize = 13 };
        }

        static CheckBox Tick(string text, bool value)
        {
            return new CheckBox { Content = T(text), IsChecked = value, VerticalAlignment = VerticalAlignment.Center,
                                  Margin = M(0, 6, 18, 6) };
        }

        static ScrollViewer Scroll(UIElement item)
        {
            return new ScrollViewer { Content = item, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                      HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                                      PanningMode = PanningMode.VerticalOnly };
        }
    }
}
