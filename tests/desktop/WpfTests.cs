using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Streamlet
{
    // Compiled into QA only, so the tests can exercise the shell's own controls and event handlers.
    public partial class Shell
    {
        bool captureScreenshots;

        internal static void RunUiTests(bool screenshots)
        {
            new Application();
            var window = new Shell { captureScreenshots = screenshots,
                                     ShowInTaskbar = false,
                                     ShowActivated = false,
                                     WindowStartupLocation = WindowStartupLocation.Manual,
                                     Left = -10000,
                                     Top = -10000,
                                     Opacity = 0,
                                     Width = 1070,
                                     Height = 752 };
            window.Show();
            try
            {
                if (Locale.Code != "zh-CN" || !window.P.Dark)
                    throw new Exception("Defaults");
                window.CheckStartup();
                window.CheckThemeTransition();
                window.P.Folder = @"C:\Videos\Streamlet";
                window.CheckIncompleteHistory();
                foreach (var target in new[] { "en", "zh-TW", "zh-CN" })
                {
                    window.CheckSettings(target);
                    window.CheckWorkerLanguage();
                    window.CheckNavigation(target);
                    window.CheckDialogs();
                    window.CheckTransferViews();
                    Console.WriteLine("PASS " + target + " / " + Engine.Edition);
                }
                Locale.Select("unsupported");
                if (Locale.Code != "zh-CN")
                    throw new Exception("Fallback failed");
                window.Navigate(3);
                window.TickUI();
                window.FindControl<TextBox>("settings.limit").Text = "42";
                window.FindControl<TextBox>("settings.proxy").Text = "http://127.0.0.1:7891";
            }
            finally
            {
                window.Close();
            }
            var last = LibraryStore.Read().P;
            if (last.Limit != 42 || last.Proxy != "http://127.0.0.1:7891")
                throw new Exception("Closing discarded pending settings");
            Console.WriteLine("PASS pending settings saved on close");
        }

        void CheckIncompleteHistory()
        {
            lib.Items.Add(new Media { Title = "Legacy entry", State = "pause" });
            Refresh();
            TickUI();
            lib.Items.Clear();
            Refresh();
        }

        void TickUI()
        {
            Dispatcher.Invoke(DispatcherPriority.Background, new Action(() =>
                                                                        {}));
            UpdateLayout();
        }

        void Snapshot(string name)
        {
            TickUI();
            if (!captureScreenshots)
                return;
            var image = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),
                                               (int)Math.Ceiling(root.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            image.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(Path.Combine(Engine.Root, Locale.Code + "-" + name + ".png")))
                encoder.Save(file);
        }

        static IEnumerable<DependencyObject> ChildrenOf(DependencyObject rootElement)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(rootElement); i++)
            {
                var child = VisualTreeHelper.GetChild(rootElement, i);
                yield return child;
                foreach (var nested in ChildrenOf(child))
                    yield return nested;
            }
        }

        TControl FindControl<TControl>(string key)
            where TControl : Control
        {
            string name = Locale.Text(key);
            return ChildrenOf(main).OfType<TControl>().Single(c => AutomationProperties.GetName(c) == name);
        }

        void CheckSettings(string target)
        {
            Navigate(3);
            TickUI();
            var drop = FindControl<ComboBox>("settings.displayLanguage");
            var startup = FindControl<CheckBox>("startup.title");
            startup.IsChecked = target != "en";
            if (LibraryStore.Read().P.StartupAnimation != (target != "en"))
                throw new Exception("Startup animation did not autosave");
            drop.SelectedIndex = Array.IndexOf(Locale.Codes, target);
            var persisted = LibraryStore.Read().P;
            if (persisted.StartupAnimation != (target != "en") || persisted.Language != target ||
                Locale.Code != target || headerTitle.Text != Locale.Text("nav.settings"))
                throw new Exception("Language did not persist: " + target);
            timeout.Stop();
            notice.Visibility = Visibility.Collapsed;
            Snapshot("settings");

            drop = FindControl<ComboBox>("settings.displayLanguage");
            var label = ChildrenOf(main).OfType<TextBlock>().Single(t => t.Text == Locale.Text("settings.language"));
            double labelY = label.TranslatePoint(new Point(0, label.ActualHeight / 2), main).Y;
            double comboY = drop.TranslatePoint(new Point(0, drop.ActualHeight / 2), main).Y;
            if (Math.Abs(labelY - comboY) > 1)
                throw new Exception("Language label is not centered with its dropdown");
            if (ChildrenOf(main).OfType<Button>().Any(b => AutomationProperties.GetName(b).Contains("yt-dlp")))
                throw new Exception("The yt-dlp release button is still present");
            var versionRow = (Grid)brandVersion.Parent;
            var versionRight = brandVersion.TranslatePoint(new Point(brandVersion.ActualWidth, 0), versionRow);
            if (brandName.Text != "Streamlet" || brandVersion.Text != "v" + Engine.Release ||
                brandName.Parent != versionRow || versionRight.X > versionRow.ActualWidth)
                throw new Exception("Sidebar name and version do not fit on the same line");

            var obsolete =
                new[] { "保存设置", "儲存設定", "Save settings", "主题切换", "主題切換", "Theme transition" };
            if (ChildrenOf(main).OfType<TextBlock>().Any(t => obsolete.Contains(t.Text)))
                throw new Exception("Old settings controls are still present");

            startup = FindControl<CheckBox>("startup.title");
            using (File.Open(Engine.Store, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                startup.IsChecked = !startup.IsChecked;
                if (!noticeText.Text.StartsWith(Locale.Text("settings.saveFailed")))
                    throw new Exception("Save error was hidden");
            }
            startup.IsChecked = target != "en";
            timeout.Stop();
            notice.Visibility = Visibility.Collapsed;

            var grips = ChildrenOf(main).OfType<Border>().Where(b => b.Name == "Grip" && b.IsVisible).ToArray();
            if (grips.Length < 1 || grips.Any(b => b.ActualWidth > 6 || b.ActualWidth < 3))
                throw new Exception("Scrollbar width");
            var conn = FindControl<ComboBox>("settings.connections");
            if (conn.Items.Count != 9 || conn.SelectedIndex < 0 ||
                NetworkSettings.Connections[conn.SelectedIndex] != 16)
                throw new Exception("HTTP selector");
            CheckAutomaticSettings(conn);
            FindControl<Button>("storage.cleanup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (overlay.Visibility != Visibility.Visible ||
                !ChildrenOf(overlay).OfType<TextBlock>().Any(text => text.Text == Locale.Text("storage.cleanup")))
                throw new Exception("Cache cleanup dialog did not open");
            HideDialog();
        }

        void CheckAutomaticSettings(ComboBox connections)
        {
            var naming = FindControl<ComboBox>("settings.filename");
            var parallel = FindControl<ComboBox>("settings.concurrent");
            var fragments = FindControl<ComboBox>("settings.parallel");
            var policy = FindControl<ComboBox>("settings.http");
            var limit = FindControl<TextBox>("settings.limit");
            var proxy = FindControl<TextBox>("settings.proxy");

            naming.SelectedIndex = 2;
            parallel.SelectedIndex = 2;
            fragments.SelectedIndex = Array.IndexOf(NetworkSettings.Fragments, 12);
            policy.SelectedIndex = 1;
            var saved = LibraryStore.Read().P;
            if (saved.Naming != 2 || saved.Parallel != 3 || saved.Fragments != 12 || !saved.ForceRange)
                throw new Exception("Dropdowns did not autosave");
            connections.SelectedIndex = 0;
            saved = LibraryStore.Read().P;
            if (saved.HttpConnections != 1 || saved.ForceRange || policy.IsEnabled || policy.SelectedIndex != 0)
                throw new Exception("Single-connection settings conflict");
            connections.SelectedIndex = Array.IndexOf(NetworkSettings.Connections, 16);
            if (!policy.IsEnabled)
                throw new Exception("Required mode was not re-enabled");

            limit.Text = "-1";
            proxy.Text = "http://127.0.0.1:7890";
            WaitForUi(() => P.Proxy == proxy.Text, "Proxy did not apply while the speed limit was invalid");
            saved = LibraryStore.Read().P;
            if (saved.Proxy != proxy.Text || saved.Limit != 0 ||
                !ChildrenOf(main).OfType<TextBlock>().Any(t => t.Text == Locale.Text("settings.limitError") &&
                                                               t.Visibility == Visibility.Visible))
                throw new Exception("Invalid speed limit handling");

            proxy.Text = "ftp://localhost";
            limit.Text = "256";
            WaitForUi(() => P.Limit == 256, "Speed limit did not apply while the proxy was invalid");
            saved = LibraryStore.Read().P;
            if (saved.Limit != 256 || saved.Proxy == proxy.Text ||
                !ChildrenOf(main).OfType<TextBlock>().Any(t => t.Text == Locale.Text("settings.proxyError") &&
                                                               t.Visibility == Visibility.Visible))
                throw new Exception("Invalid proxy handling");

            naming.SelectedIndex = 0;
            parallel.SelectedIndex = 1;
            fragments.SelectedIndex = Array.IndexOf(NetworkSettings.Fragments, 8);
            limit.Text = "0";
            proxy.Clear();
            Navigate(0);
            saved = LibraryStore.Read().P;
            if (saved.Limit != 0 || saved.Proxy != "")
                throw new Exception("Navigation discarded pending settings");
            Navigate(3);
            TickUI();
        }

        void WaitForUi(Func<bool> ready, string failure)
        {
            var watch = Stopwatch.StartNew();
            while (!ready() && watch.Elapsed < TimeSpan.FromSeconds(3))
            {
                TickUI();
                Thread.Sleep(15);
            }
            if (!ready())
                throw new TimeoutException(failure);
        }

        void CheckThemeTransition()
        {
            TickUI();
            for (int i = 0; i < 2; i++)
            {
                themeToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var mask = previousTheme == null ? null : previousTheme.Clip as GeometryGroup;
                if (mask == null || !(mask.Children.Last() is EllipseGeometry) || revealClock == null ||
                    P.Dark != (i == 1))
                    throw new Exception("Expected a circular theme transition");
                WaitForUi(() => previousTheme == null, "Theme reveal did not finish");
            }
            Console.WriteLine("PASS circular theme reveal in both directions");
        }

        void CheckWorkerLanguage()
        {
            if (!Engine.Ready)
                throw new Exception(Engine.InitIssue);
            if (Engine.Full && !Engine.Python.StartsWith(Engine.Root))
                throw new Exception("Expected the bundled runtime");

            var runner = new Runner();
            string output = null;
            bool done = false;
            runner.Start(new Media { Url = "invalid" }, P, true,
                         e =>
                         {
                             if (e.kind == "error")
                                 output = e.text;
                         },
                         (status, message) => done = true);
            var timer = Stopwatch.StartNew();
            while (!done && timer.Elapsed < TimeSpan.FromSeconds(35))
            {
                TickUI();
                Thread.Sleep(25);
            }
            if (!done)
            {
                runner.Stop();
                throw new TimeoutException("Embedded worker locale: " + Locale.Code);
            }
            if (output != Locale.Text("worker.url"))
                throw new Exception("Embedded worker locale: " + output);
        }

        void CheckNavigation(string target)
        {
            for (int i = 0; i < nav.Length; i++)
            {
                nav[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                TickUI();
                if (headerTitle.Text != PageNames()[i] || AutomationProperties.GetName(nav[i]) != headerTitle.Text)
                    throw new Exception("Wrong navigation text");
            }
            Snapshot("help");
            Navigate(0);
            var label = target == "en" ? "Downloads" : target == "zh-TW" ? "下載工作" : "下载任务";
            if (headerTitle.Text != label || AllowDrop)
                throw new Exception("Initial page");
            Snapshot("home");
            input.Text = "https://example.org/a\nhttps://example.org/b";
            if (Links().Count != 2)
                throw new Exception("Multi-link paste failed");
            input.Clear();
        }

        void CheckDialogs()
        {
            Options();
            Snapshot("options");
            HideDialog();
            ListResult(new WorkerEvent { items = new[] { new MediaSummary { title = "Sample",
                                                                            url = "https://example.org/" } } });
            Snapshot("list");
            HideDialog();
            ShowInfo(new WorkerEvent { title = "Sample", height = 1080, heights = new[] { 1080, 720 } },
                     "https://example.org/");
            Snapshot("formats");
            var actions = ChildrenOf(overlay).OfType<Button>().ToArray();
            if (actions.Length != 2 ||
                !actions.Any(b => AutomationProperties.GetName(b) == Locale.Text("form.download")))
                throw new Exception("Analysis should have only a download action and header close");
            DismissWithHeader();
        }

        void DismissWithHeader()
        {
            var close = ChildrenOf(overlay).OfType<Button>().Single(b => AutomationProperties.GetName(b) ==
                                                                         Locale.Text("common.close"));
            if (((StackPanel)close.Content).Children.Count != 1 || !Equals(close.ToolTip, Locale.Text("common.close")))
                throw new Exception("Expected a header close icon");
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (overlay.Visibility != Visibility.Collapsed || !layout.IsEnabled)
                throw new Exception("Header close did not dismiss the dialog");
        }

        Media SampleTransfer()
        {
            const int partSize = 4 * 1048576;
            int[] sent = { partSize, partSize, 2516582,  3271557,  1048576,  1593835,
                           1283456,  2640301,  partSize, partSize, partSize, partSize };
            int size = sent.Length * partSize;
            var job = Create("https://example.org/demo.mp4");
            job.Title = "Mountains at sunrise  ·  4K";
            job.State = "run";
            job.Expanded = true;
            ReportDownload(job, new WorkerEvent { kind = "segments", group = "1", track = "track.media",
                                                  method = "Range", count = sent.Length, size = size, limit = 8 });
            var rows = new Piece[sent.Length];
            for (int i = 0; i < sent.Length; i++)
            {
                bool completed = sent[i] == partSize;
                rows[i] = new Piece { index = i + 1,
                                      start = i * partSize,
                                      got = sent[i],
                                      total = partSize,
                                      speed = completed ? 0 : 325621 + (i + 1) * 88651,
                                      state = completed ? "done" : "active" };
            }
            ReportDownload(job, new WorkerEvent { kind = "parts", group = "1", count = rows.Length, parts = rows });
            long received = rows.Sum(r => r.got);
            ReportDownload(job, new WorkerEvent { kind = "progress", percent = 100.0 * received / size, got = received,
                                                  total = size, speed = rows.Sum(r => r.speed) });
            return job;
        }

        void CheckTransferViews()
        {
            var job = SampleTransfer();
            lib.Items.Add(job);
            Refresh();
            Snapshot("segments");
            Switch(false);
            ClearReveal();
            Snapshot("light");
            Switch(true);
            ClearReveal();
            Width = MinWidth;
            Height = MinHeight;
            Snapshot("small");
            Width = 1070;
            Height = 752;

            job.State = "fail";
            job.Error = "timed out";
            Navigate(2);
            Details(job);
            Snapshot("details");
            var actions = ChildrenOf(overlay).OfType<Button>().ToArray();
            var copy = actions.Single(b => AutomationProperties.GetName(b) == Locale.Text("detail.copy"));
            var source = (Grid)copy.Parent;
            var sourceBox = source.Parent as Border;
            if (actions.Length != 3 || !copy.IsEnabled || !Equals(copy.ToolTip, Locale.Text("detail.copy")) ||
                sourceBox == null || sourceBox.Background != B(Gray) ||
                !source.Children.OfType<TextBox>().Any(t => t.Text == job.Url && t.Background == B(Clear)) ||
                ((StackPanel)copy.Content).Children.Count != 1)
                throw new Exception("Expected the copy icon inside the source URL field");
            DismissWithHeader();
            ClearHistory();
            Snapshot("clear");
            HideDialog();
            lib.Items.Clear();
        }
    }
}
