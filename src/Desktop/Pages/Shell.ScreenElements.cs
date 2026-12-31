using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        static TextBlock Section(Panel host, string label, double top = 15)
        {
            var t = Add(host, T(label, 14, Ink, true));
            t.Margin = M(0, top, 0, 9);
            return t;
        }

        static TextBox ReadOnlyText(string text, double max = 135)
        {
            return new TextBox { Text = text ?? "",
                                 TextWrapping = TextWrapping.Wrap,
                                 IsReadOnly = true,
                                 MaxHeight = max,
                                 VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                 Background = B(Gray),
                                 BorderThickness = M(),
                                 Padding = new Thickness(10),
                                 FontSize = 12,
                                 Foreground = B("#52617B") };
        }

        StackPanel Block(Panel parent, string label)
        {
            Section(parent, label, 16);
            var body = Stack();
            var box = Add(parent, Box(body, White, Line, 12, 17));
            box.Padding = M(18, 10, 18, 9);
            box.Margin = M(0, 0, 6, 3);
            return body;
        }
    }
}
