using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Streamlet
{
    public partial class Shell
    {
        Image brandIcon;
        TextBlock brandTitle, brandName, brandVersion;
        Button[] nav = new Button[5];
        TextBlock[] counts = new TextBlock[3];
        int page = -1;

        void BuildNavigation()
        {
            var side = Rows(0, 0, -1, 0, 0);
            var rail = Add(layout, Box(side, "#F4F6FC", "#E7EBF3", 0));
            rail.BorderThickness = M(0, 0, 1);
            side.Margin = M(12, 15, 12, 14);
            var logo = Add(side, Col(0, -1));
            logo.Margin = M(8, 0, 0, 24);
            brandIcon = Add(logo, new Image { Source = Icon, Width = 37, Height = 37, Margin = M(0, 0, 11) });
            RenderOptions.SetBitmapScalingMode(brandIcon, BitmapScalingMode.HighQuality);
            var brand = Add(logo, Stack(), 1);
            brand.VerticalAlignment = VerticalAlignment.Center;
            brandTitle = Add(brand, T("拾流", 19, Ink, true));
            brandTitle.Margin = M(0, -3);
            var versionLine = Add(brand, Col(0, 0));
            brandName = Add(versionLine, T("Streamlet", 11.5, Muted, true));
            brandVersion = Add(versionLine, T("v" + Engine.Release, 10.5, Muted), 1);
            brandVersion.Margin = M(6);
            var sections = Add(side, Stack(), 0, 1);
            var lower = Add(side, Stack(), 0, 3);
            Add(lower, Box(null, "#D4DEEF", null, 0)).Height = 1;
            lower.Children[0].SetValue(FrameworkElement.MarginProperty, M(8, 0, 8, 12));
            var labels = PageNames();
            string[] icons = { Download, "\uE73E", Alert, Gear, Help };
            for (int i = 0; i < 5; i++)
            {
                int ix = i;
                var row = Col(22, -1, 0);
                Add(row, I(icons[i], 17));
                Add(row, T(labels[i], 14, Muted), 1).Margin = M(10);
                if (i < 3)
                    counts[i] = Add(row, T("", 12, Muted, true), 2);
                var b = Add(i < 3 ? sections : lower, Btn(labels[i], () => Navigate(ix), null, "flat"));
                b.Content = row;
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.Height = 44;
                b.Padding = M(13, 0, 13);
                b.Margin = M(0, 0, 0, 5);
                nav[i] = b;
            }
        }

        static string[] PageNames()
        {
            return new[] { Locale.Text("nav.downloads"), Locale.Text("status.done"), Locale.Text("nav.issues"),
                           Locale.Text("nav.settings"), Locale.Text("nav.help") };
        }

        void Navigate(int ix)
        {
            if (overlay.Visibility == Visibility.Visible)
                return;
            ApplyPendingSettings();
            page = ix;
            headerTitle.Text = PageNames()[ix];
            main.Children.Clear();
            for (int k = 0; k < nav.Length; k++)
            {
                var b = nav[k];
                b.Background = B(k == ix ? "#E1E9FF" : Clear);
                foreach (TextBlock text in ((Grid)b.Content).Children)
                {
                    text.Foreground = B(k == ix ? "#375B91" : "#576580");
                    if (text.FontSize == 14)
                        text.FontWeight = k == ix ? FontWeights.SemiBold : FontWeights.Normal;
                }
            }
            if (ix < 3)
                ShowJobs();
            else if (ix == 3)
                ShowSettings();
            else
                ShowHelp();
            Refresh();
        }
    }
}
