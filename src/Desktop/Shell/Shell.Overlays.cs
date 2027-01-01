using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Streamlet
{
    public partial class Shell
    {
        Grid overlay;
        Border notice;
        TextBlock noticeText;
        DispatcherTimer timeout;
        Action dismiss;

        void BuildOverlays()
        {
            overlay = Add(root, new Grid { Visibility = Visibility.Collapsed, Background = B("#570C1C3B") });
            noticeText = Para("", 13, AlwaysWhite);
            notice = Add(root, Box(noticeText, "#202F4C", null, 9));
            notice.Visibility = Visibility.Collapsed;
            notice.Padding = M(18, 11, 18, 11);
            notice.MaxWidth = 560;
            notice.HorizontalAlignment = HorizontalAlignment.Center;
            notice.VerticalAlignment = VerticalAlignment.Bottom;
            notice.Margin = M(0, 0, 0, 26);
            notice.IsHitTestVisible = false;
            timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.7) };
            timeout.Tick += delegate
            {
                notice.Visibility = Visibility.Collapsed;
                timeout.Stop();
            };
        }

        void Toast(string message)
        {
            timeout.Stop();
            noticeText.Text = message;
            notice.Visibility = Visibility.Visible;
            timeout.Start();
        }

        void HideDialog()
        {
            if (dismiss != null)
            {
                var x = dismiss;
                dismiss = null;
                x();
            }
            overlay.Visibility = Visibility.Collapsed;
            overlay.Children.Clear();
            main.IsEnabled = true;
            layout.IsEnabled = true;
        }

        void Dialog(string title, UIElement content, Button action = null, Action onDismiss = null,
                    string cancel = null, double width = 518, bool showDismissButton = true)
        {
            HideDialog();
            dismiss = onDismiss;
            var body = Rows(0, -1, 0);
            var top = Add(body, Col(-1, 0));
            Add(top, T(title, 19, Ink, true));
            Add(top, Btn("", HideDialog, CloseX, "flat", Locale.Text("common.close")), 1);
            var scroll = Add(body, Scroll(content), 0, 1);
            scroll.Margin = M(0, 15, 0, action != null || showDismissButton ? 19 : 0);
            if (action != null || showDismissButton)
            {
                var footer = Add(body, Stack(true), 0, 2);
                footer.HorizontalAlignment = HorizontalAlignment.Right;
                if (showDismissButton)
                    Add(footer, Btn(cancel ?? Locale.Text("common.close"), HideDialog));
                if (action != null)
                    Add(footer, action).Margin = showDismissButton ? M(10) : M();
            }
            var pop = Add(overlay, Box(body, White, null, 16, 24));
            pop.Width = Math.Min(width, ActualWidth > 0 ? ActualWidth - 60 : width);
            pop.MaxHeight = Math.Max(350, (ActualHeight > 0 ? ActualHeight : Height) - 80);
            pop.VerticalAlignment = VerticalAlignment.Center;
            layout.IsEnabled = false;
            overlay.Visibility = Visibility.Visible;
            overlay.Focusable = true;
            overlay.Focus();
        }
    }
}
