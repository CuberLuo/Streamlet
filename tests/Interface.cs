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
        if (LibraryStore.Read().P.Language != target || Locale.Code != target ||
            headerTitle.Text != Locale.Text("nav.settings"))
            throw new Exception("Language did not persist: " + target);
        timeout.Stop();
        notice.Visibility = Visibility.Collapsed;
        Snapshot("settings");
        var grips = ChildrenOf(main).OfType<Border>().Where(b => b.Name == "Grip" && b.IsVisible).ToArray();
        if (grips.Length < 1 || grips.Any(b => b.ActualWidth > 6 || b.ActualWidth < 3))
            throw new Exception("Scrollbar width");
        var conn = ChildrenOf(main).OfType<ComboBox>().Single(c => AutomationProperties.GetName(c) ==
                                                                   Locale.Text("settings.connections"));
        if (NetworkSettings.Connections[conn.SelectedIndex] != 16 || conn.Items.Count != 9)
            throw new Exception("HTTP selector");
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
        SegmentEvent(job, new Event { kind = "segments", group = "1", track = "track.media", method = "Range",
                                      count = 12, size = 48 * 1048576, limit = 8 });
        var rows = new List<Piece>();
        for (int j = 1; j <= 12; j++)
        {
            var sent = new int[] { 4194304, 4194304, 2516582, 3271557, 1048576, 1593835,
                                   1283456, 2640301, 4194304, 4194304, 4194304, 4194304 }[j - 1];
            bool completed = j <= 2 || j > 8;
            rows.Add(new Piece { index = j, start = (j - 1) * 4194304, got = sent, total = 4194304,
                                 speed = completed ? 0 : 325621 + j * 88651, state = completed ? "done" : "active" });
        }
        SegmentEvent(job, new Event { kind = "parts", group = "1", count = 12, parts = rows.ToArray() });
        job.Percent = 100.0 * rows.Sum(r => r.got) / (48 * 1048576);
        job.PhaseKey = "status.downloading";
        job.ProgressText = job.Percent.ToString("0.0") + "%   ·   " + Bytes(rows.Sum(r => r.got)) +
                           " / 48.0 MB   ·   " + Bytes(rows.Sum(r => r.speed)) + "/s";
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
    static void PolicyChecks()
    {
        Directory.CreateDirectory(Engine.Root);
        File.WriteAllText(Engine.Store, "{\"P\":{\"Fragments\":4},\"Items\":[{\"State\":\"run\"}]}");
        var previous = LibraryStore.Read();
        if (previous.P.HttpConnections != 16 || previous.P.Fragments != 8 || previous.Items.Single().State != "pause")
            throw new Exception("Default migration");
        File.WriteAllText(Engine.Store, "{\"P\":{\"Fragments\":6},\"Items\":[]}");
        var profile = LibraryStore.Read().P;
        if (profile.HttpConnections != 6 || profile.Fragments != 6)
            throw new Exception("Legacy preference");
        profile.HttpConnections = 4;
        profile.Fragments = 4;
        LibraryStore.Save(new Library { P = profile });
        var current = LibraryStore.Read().P;
        if (current.Fragments != 4 || current.HttpConnections != 4)
            throw new Exception("Explicit setting overwritten");
        var oldest = new Media { Url = "https://example.org/1", Folder = @"C:\Videos" };
        var newest = new Media { Url = "https://example.org/2" };
        var active = new Media { Url = "https://example.org/3", State = "run" };
        var list = new[] { newest, oldest, active };
        if (QueuePolicy.Next(list, 2).Single() != oldest || QueuePolicy.Next(list, 1).Length != 0)
            throw new Exception("FIFO or slot limit");
        var other = new Media { Url = oldest.Url, Folder = @"c:\VIDEOS\" };
        if (!QueuePolicy.Conflicts(list, other, false))
            throw new Exception("Equivalent folder");
        oldest.State = "pause";
        if (QueuePolicy.Conflicts(list, other, false) || !QueuePolicy.Conflicts(list, other, true))
            throw new Exception("Pause collision");
        oldest.State = "done";
        if (!QueuePolicy.HasCompleted(list, other, x => true) || QueuePolicy.HasCompleted(list, other, x => false))
            throw new Exception("Duplicate detection");
        Console.WriteLine("PASS queue policy and profile migration");
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Screenshots = args.Contains("--screenshots");
            Engine.Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qa-" + Guid.NewGuid().ToString("N"));
            PolicyChecks();
            if (args.Contains("--policy"))
                return 0;
            Engine.Root = Path.Combine(Engine.Root, "ui");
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
