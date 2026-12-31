using System;
using System.Collections.Generic;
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
public partial class Shell
{
    void TickUI()
    {
        Dispatcher.Invoke(DispatcherPriority.Background, new Action(() =>
                                                                    {}));
        UpdateLayout();
    }

    void Snapshot(string name)
    {
        TickUI();
        if (!QA.Screenshots)
            return;
        var image = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth), (int)Math.Ceiling(root.ActualHeight),
                                           96, 96, PixelFormats.Pbgra32);
        image.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var file = File.Create(Path.Combine(Engine.Root, Locale.Code + "-" + name + ".png"))) encoder.Save(file);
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

    void CheckLanguage(string target)
    {
        Navigate(3);
        TickUI();
        var controls = ChildrenOf(main).ToList();
        var drop = controls.OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) ==
                                                           Locale.Text("settings.displayLanguage"));
        var save =
            controls.OfType<Button>().Single(c => AutomationProperties.GetName(c) == Locale.Text("settings.save"));
        drop.SelectedIndex = Array.IndexOf(Locale.Codes, target);
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (Engine.Read().P.Language != target || Locale.Code != target ||
            headerTitle.Text != Locale.Text("nav.settings"))
            throw new Exception("Language did not persist: " + target);
        timeout.Stop();
        notice.Visibility = Visibility.Collapsed;
        Snapshot("settings");
        if (!Engine.Ready)
            throw new Exception(Engine.InitIssue);
        if (Engine.Full && !Engine.Python.StartsWith(Engine.Root))
            throw new Exception("Expected the bundled runtime");
        var testRunner = new Runner();
        string output = null;
        bool done = false;
        testRunner.Start(new Media { Url = "invalid" }, P, true,
                         e =>
                         {
                             if (e.kind == "error")
                                 output = e.text;
                         },
                         (status, message) =>
                         { done = true; });
        var deadline = DateTime.Now.AddSeconds(35);
        while (!done && DateTime.Now < deadline)
        {
            TickUI();
            Thread.Sleep(25);
        }
        if (!done || output != Locale.Text("worker.url"))
            throw new Exception("Embedded worker locale: " + output);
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
        Options();
        Snapshot("options");
        HideDialog();
        ListResult(new Event { items = new[] { new Row { title = "Sample", url = "https://example.org/" } } });
        Snapshot("list");
        HideDialog();
        ShowInfo(new Event { title = "Sample", height = 1080, heights = new[] { 1080, 720 } }, "https://example.org/");
        Snapshot("formats");
        HideDialog();
        var job = Create("https://example.org/demo.mp4");
        job.Title = "Mountains at sunrise  ·  4K";
        job.State = "run";
        job.Expanded = true;
        SegmentEvent(job,
                     new Event { kind = "segments", group = "1", track = "track.media", method = "Range", count = 12 });
        var rows = new List<Piece>();
        for (int j = 1; j <= 6; j++)
        {
            var sent = new int[] { 4194304, 4194304, 2516582, 3271557, 1048576, 1593835 }[j - 1];
            rows.Add(new Piece { index = j, got = sent, total = 4194304, speed = j <= 2 ? 0 : 325621 + j * 88651,
                                 state = j <= 2 ? "done" : "active" });
        }
        SegmentEvent(job, new Event { kind = "parts", group = "1", count = 12, parts = rows.ToArray() });
        job.Percent = 33.4;
        job.PhaseKey = "status.downloading";
        job.ProgressText = "33.4%   ·   16.0 MB / 48.0 MB   ·   2.8 MB/s";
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
        Console.WriteLine("PASS " + target + " / " + Engine.Edition);
    }

    internal void Test()
    {
        if (Locale.Code != "zh-CN" || !P.Dark)
            throw new Exception("Defaults");
        P.Folder = @"C:\Videos\Streamlet";
        Width = 1070;
        Height = 752;
        foreach (var target in new[] { "en", "zh-TW", "zh-CN" })
            CheckLanguage(target);
        Locale.Select("unsupported");
        if (Locale.Code != "zh-CN")
            throw new Exception("Fallback failed");
    }
}
public class QA
{
    public static bool Screenshots;
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Screenshots = args.Contains("--screenshots");
            Engine.Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qa-" + Guid.NewGuid().ToString("N"));
            var app = new Application();
            var w = new Shell {
                ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,         Top = -10000,          Opacity = 0
            };
            w.Show();
            w.Test();
            w.Close();
            Console.WriteLine("Isolated profile: " + Engine.Root);
            return 0;
        }
        catch (Exception err)
        {
            Console.WriteLine(err.ToString());
            return 1;
        }
    }
}
}
