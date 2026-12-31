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
            }
            finally
            {
                window.Close();
            }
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
            var save = FindControl<Button>("settings.save");
            var startup = FindControl<CheckBox>("startup.title");
            startup.IsChecked = target != "en";
            drop.SelectedIndex = Array.IndexOf(Locale.Codes, target);
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var persisted = LibraryStore.Read().P;
            if (persisted.StartupAnimation != (target != "en") || persisted.Language != target || Locale.Code != target ||
                headerTitle.Text != Locale.Text("nav.settings"))
                throw new Exception("Language did not persist: " + target);
            timeout.Stop();
            notice.Visibility = Visibility.Collapsed;
            Snapshot("settings");

            using (File.Open(Engine.Store, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                FindControl<Button>("settings.save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (!noticeText.Text.StartsWith(Locale.Text("settings.saveFailed")))
                    throw new Exception("Save error was hidden");
            }
            timeout.Stop();
            notice.Visibility = Visibility.Collapsed;

            var grips = ChildrenOf(main).OfType<Border>().Where(b => b.Name == "Grip" && b.IsVisible).ToArray();
            if (grips.Length < 1 || grips.Any(b => b.ActualWidth > 6 || b.ActualWidth < 3))
                throw new Exception("Scrollbar width");
            var conn = FindControl<ComboBox>("settings.connections");
            if (conn.Items.Count != 9 || conn.SelectedIndex < 0 ||
                NetworkSettings.Connections[conn.SelectedIndex] != 16)
                throw new Exception("HTTP selector");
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
            HideDialog();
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
            Snapshot("light");
            Switch(true);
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
            HideDialog();
            ClearHistory();
            Snapshot("clear");
            HideDialog();
            lib.Items.Clear();
        }
    }
}
