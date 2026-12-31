using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;

namespace Streamlet
{
    public partial class Shell
    {
        TextBlock headerTitle;
        Button minimizeButton, maximize, closeButton;

        void BuildCaption()
        {
            var top = Col(-1, 0, 0);
            var caption = Add(layout, Box(top, "#F4F6FC", "#E7EBF3", 0), 1);
            caption.VerticalAlignment = VerticalAlignment.Top;
            caption.Height = 58;
            caption.BorderThickness = M(0, 0, 0, 1);
            headerTitle = Add(top, T(Locale.Text("nav.downloads"), 19, Ink, true));
            headerTitle.Margin = M(24);
            var selector = Add(top, ThemeButtons(), 1);
            selector.Margin = M(0, 0, 18);
            WindowChrome.SetIsHitTestVisibleInChrome(selector, true);

            var win = Add(top, Stack(true), 2);
            win.HorizontalAlignment = HorizontalAlignment.Right;
            win.VerticalAlignment = VerticalAlignment.Center;
            win.Margin = M(0, 0, 8);
            WindowChrome.SetIsHitTestVisibleInChrome(win, true);
            minimizeButton = Add(win, Btn("", () => WindowState = WindowState.Minimized, "\uE921", "flat",
                                          Locale.Text("window.minimize")));
            maximize = Add(win, Btn("",
                                    () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal
                                                                                             : WindowState.Maximized,
                                    "\uE922", "flat", Locale.Text("window.maximize")));
            closeButton = Add(win, Btn("", Close, "\uE8BB", "flat", Locale.Text("common.close")));
            foreach (Button b in win.Children)
            {
                b.Width = 44;
                b.Height = 30;
                ((TextBlock)((StackPanel)b.Content).Children[0]).FontSize = 11;
            }
            StateChanged += delegate
            {
                ((TextBlock)((StackPanel)maximize.Content).Children[0]).Text =
                    WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            };
        }
    }
}
