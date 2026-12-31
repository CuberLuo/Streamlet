using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

namespace Streamlet
{
public partial class Shell
{
    static string Friendly(string raw)
    {
        if (String.IsNullOrWhiteSpace(raw))
            return Locale.Text("error.general");
        string s = raw.ToLowerInvariant();
        if (s.Contains("404") || s.Contains("video is unavailable"))
            return Locale.Text("error.unavailable");
        if (s.Contains("unsupported url"))
            return Locale.Text("error.unsupported");
        if (s.Contains("sign in") || s.Contains("login") || s.Contains("authentication"))
            return Locale.Text("error.login");
        if (s.Contains("timed out") || s.Contains("connection") || s.Contains("name resolution") ||
            s.Contains("getaddrinfo"))
            return Locale.Text("error.network");
        if (s.Contains("requested format") || s.Contains("no video formats"))
            return Locale.Text("error.format");
        if (s.Contains("403"))
            return Locale.Text("error.forbidden");
        if (s.Contains("429"))
            return Locale.Text("error.busy");
        if (s.Contains("no space"))
            return Locale.Text("error.space");
        if (s.Contains("permission denied"))
            return Locale.Text("error.access");
        return raw.Replace("ERROR: ", "");
    }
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
    void Options()
    {
        var body = Stack();
        Section(body, Locale.Text("subtitles.title"), 0);
        var sub = Add(body, Combo(new[] { Locale.Text("subtitles.none"), Locale.Text("subtitles.chinese"),
                                          Locale.Text("subtitles.english"), Locale.Text("subtitles.both"),
                                          Locale.Text("subtitles.all") },
                                  P.Sub));
        var autosub = Add(body, Tick(Locale.Text("subtitles.automatic"), P.AutoSub));
        autosub.Margin = M(0, 12);
        Add(body, Para(Locale.Text("subtitles.hint"), 12)).Margin = M(0, 6);
        Section(body, Locale.Text("options.extra"), 20);
        var cover = Add(body, Tick(Locale.Text("options.thumbnail"), P.Cover));
        var list = Add(body, Tick(Locale.Text("options.playlist"), P.Playlist));
        Add(body, Para(Locale.Text("options.hintPlaylist"), 12));
        Dialog(Locale.Text("options.title"), body,
               Btn(Locale.Text("options.save"),
                   () =>
                   {
                       P.Sub = sub.SelectedIndex;
                       P.AutoSub = autosub.IsChecked == true;
                       P.Cover = cover.IsChecked == true;
                       P.Playlist = list.IsChecked == true;
                       ShowOptionState();
                       Save();
                       HideDialog();
                       Toast(Locale.Text("options.saved"));
                   },
                   null, "main"),
               null, Locale.Text("common.cancel"));
    }
    void Analyze()
    {
        var links = Links();
        if (links == null)
            return;
        if (links.Count != 1)
        {
            Toast(Locale.Text("analyze.single"));
            return;
        }
        var m = Create(links[0]);
        var wait = Stack();
        Add(wait, T(P.Playlist ? Locale.Text("analyze.playlist") : Locale.Text("analyze.video"), 14));
        Add(wait, new ProgressBar { Height = 4, Margin = M(0, 16, 0, 5), IsIndeterminate = true, Foreground = B(Blue),
                                    BorderThickness = M() });
        var r = new Runner();
        Dialog(Locale.Text("form.analyze"), wait, null,
               () =>
               {
                   if (probe == r)
                   {
                       r.Stop();
                       probe = null;
                   }
               },
               Locale.Text("analyze.cancel"));
        probe = r;
        Event result = null;
        string err = "";
        r.Start(m, P, true,
                e =>
                {
                    if (e.kind == "error" || e.kind == "warn")
                        err = e.text;
                    if (e.kind == "meta" || e.kind == "list")
                        result = e;
                },
                (code, error) =>
                {
                    if (probe != r || closing)
                        return;
                    probe = null;
                    HideDialog();
                    if (code != 0 || result == null)
                    {
                        var body = Stack();
                        string raw = String.IsNullOrEmpty(err) ? error : err;
                        Add(body, Para(Friendly(raw), 14, Red));
                        if (!String.IsNullOrEmpty(raw))
                            Add(body, ReadOnlyText(raw)).Margin = M(0, 12);
                        Dialog(Locale.Text("analyze.failed"), body,
                               Btn(Locale.Text("queue.retry"),
                                   () =>
                                   {
                                       HideDialog();
                                       Analyze();
                                   },
                                   Retry, "main"));
                        return;
                    }
                    if (result.kind == "list")
                        ListResult(result);
                    else
                        ShowInfo(result, m.Url);
                });
    }
    void ShowInfo(Event e, string url)
    {
        var body = Stack();
        Add(body, Para(e.title, 17, Ink)).FontWeight = FontWeights.SemiBold;
        Add(body,
            Para(String.Join("   ·   ", new[] { e.author, Duration(e.duration),
                                                e.height == 0 ? "" : Locale.Text("analyze.highest") + e.height + "p" }
                                            .Where(x => !String.IsNullOrEmpty(x)))))
            .Margin = M(0, 6);
        Section(body, Locale.Text("analyze.selection"), 20);
        var row = Add(body, Col(-1, 12, -1));
        var fmt = Add(row, Combo(labels, Array.IndexOf(modes, P.Mode)));
        var qual = Add(row, Combo(new string[0], 0), 2);
        int[] available = null;
        Action update = delegate
        {
            string mode = modes[fmt.SelectedIndex];
            bool rate = mode == "MP3";
            available = rate          ? rates
                        : Audio(mode) ? new[] { 0 }
                                      : new[] { 0 }.Concat(e.heights ?? new int[0]).ToArray();
            qual.ItemsSource = available
                                   .Select(x => rate          ? x + " kbps"
                                                : Audio(mode) ? Locale.Text("common.auto")
                                                : x == 0      ? Locale.Text("quality.best")
                                                              : x + "p")
                                   .ToArray();
            int ix = Array.IndexOf(available, P.Quality);
            if (!Audio(mode) && P.Quality > 0 && !Audio(P.Mode) && ix < 0)
                ix = Array.FindIndex(available, x => x > 0 && x <= P.Quality);
            qual.SelectedIndex = ix >= 0 ? ix : rate ? 2 : 0;
            qual.IsEnabled = available.Length > 1;
        };
        fmt.SelectionChanged += delegate
        {
            update();
        };
        update();
        if (e.heights != null && e.heights.Length > 0)
            Add(body,
                Para(Locale.Text("analyze.available") + String.Join("   /   ", e.heights.Select(x => x + "p")), 12))
                .Margin = M(0, 12);
        Add(body, Para(Locale.Text("analyze.saveTo") + P.Folder, 12)).Margin = M(0, 6);
        Dialog(Locale.Text("analyze.result"), body,
               Btn(Locale.Text("form.download"),
                   () =>
                   {
                       var task = Create(url, e);
                       task.Mode = modes[fmt.SelectedIndex];
                       task.Quality = available[qual.SelectedIndex];
                       HideDialog();
                       Queue(new List<Media> { task });
                   },
                   Download, "main"),
               null, Locale.Text("common.back"));
    }
    void ListResult(Event e)
    {
        var body = Stack();
        var choose = new List<CheckBox>();
        var toolbar = Add(body, Stack(true));
        var selected = T("", 13, Blue, true);
        Action refresh = delegate
        {
            selected.Text = Locale.Text("playlist.count", choose.Count(x => x.IsChecked == true), choose.Count);
        };
        Add(toolbar, selected).Margin = M(0, 0, 18);
        Add(toolbar, Btn(Locale.Text("playlist.all"), () => choose.ForEach(c => c.IsChecked = true), null, "link"));
        Add(toolbar, Btn(Locale.Text("playlist.none"), () => choose.ForEach(c => c.IsChecked = false), null, "flat"));
        if (e.more)
            Add(body, Para(Locale.Text("playlist.truncated")));
        foreach (var item in e.items)
        {
            var cb = Add(body, Tick(item.title ?? item.url, false));
            cb.ToolTip = item.url;
            ((TextBlock)cb.Content).MaxWidth = 430;
            cb.Checked += delegate
            {
                refresh();
            };
            cb.Unchecked += delegate
            {
                refresh();
            };
            choose.Add(cb);
        }
        refresh();
        Dialog(Locale.Text("playlist.title"), body,
               Btn(Locale.Text("playlist.download"),
                   () =>
                   {
                       var jobs =
                           e.items.Where((v, i) => choose[i].IsChecked == true).Select(x => Create(x.url, x)).ToList();
                       if (jobs.Count == 0)
                       {
                           Toast(Locale.Text("playlist.empty"));
                           return;
                       }
                       HideDialog();
                       Queue(jobs);
                   },
                   Download, "main"),
               null, Locale.Text("common.cancel"), 570);
    }
    void Details(Media m)
    {
        var body = Stack();
        Add(body, Para(m.Title ?? m.Url, 16, Ink)).FontWeight = FontWeights.SemiBold;
        Add(body, Para(Preset(m) + "   ·   " + m.Created)).Margin = M(0, 6);
        if (!String.IsNullOrEmpty(m.Error))
            Add(body, Para(Friendly(m.Error), 13, Red)).Margin = M(0, 9);
        if (!String.IsNullOrEmpty(m.TransferNote))
            Add(body, Para(m.TransferNote, 12, Blue)).Margin = M(0, 9);
        Section(body, Locale.Text("detail.source"));
        Add(body, ReadOnlyText(m.Url, 78));
        Section(body, Locale.Text("detail.destination"));
        Add(body, ReadOnlyText(m.File ?? m.Folder, 86));
        Section(body, Locale.Text("detail.log"));
        Add(body, ReadOnlyText(String.IsNullOrEmpty(m.Log) ? Locale.Text("detail.waiting") : m.Log.TrimEnd(), 160));
        var line = Add(body, Stack(true));
        line.Margin = M(0, 12);
        Add(line, Btn(Locale.Text("detail.copy"), () => CopyText(m.Url), Copy, "link"));
        Add(line, Btn(Locale.Text("detail.refill"),
                      () =>
                      {
                          HideDialog();
                          draft = m.Url;
                          Navigate(0);
                          Fold(false);
                          input.Focus();
                      },
                      Link, "link", Locale.Text("detail.refillHint")));
        if (m.State != "run" && m.State != "wait")
            Add(line, Btn(Locale.Text("history.remove"),
                          () =>
                          {
                              lib.Items.Remove(m);
                              HideDialog();
                              Save();
                              Refresh();
                              Toast(Locale.Text("detail.removed"));
                          },
                          Trash, "danger"));
        if (m.State == "done")
            Dialog(Locale.Text("detail.title"), body,
                   Btn(Locale.Text("detail.locate"), () => Reveal(m), Folder, "main"), null,
                   Locale.Text("common.close"), 572);
        else
            Dialog(Locale.Text("detail.title"), body, null, null, Locale.Text("common.close"), 572);
    }

    Grid Setting(Panel host, string title, string sub, Control field)
    {
        var g = Add(host, Col(-1, 0));
        g.Margin = M(0, 7, 0, 11);
        var s = Add(g, Stack());
        Add(s, T(title, 14, Ink, true));
        if (sub != "")
            Add(s, Para(sub, 12)).Margin = M(0, 4, 14);
        Add(g, field, 1).VerticalAlignment = VerticalAlignment.Center;
        return g;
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
    void ShowSettings()
    {
        var g = Add(main, Rows(0, -1));
        var head = Add(g, Col(-1, 0));
        Add(head, T(Locale.Text("settings.title"), 17, Ink, true));
        var s = Stack();
        Add(g, Scroll(s), 0, 1).Margin = M(0, 6);
        var appearance = Block(s, Locale.Text("settings.displayLanguage"));
        var language = Combo(Locale.Names, Locale.Index, 210);
        AutomationPropertiesName(language, Locale.Text("settings.displayLanguage"));
        Setting(appearance, Locale.Text("settings.language"), Locale.Text("settings.languageHint"), language);
        var paths = Block(s, Locale.Text("settings.storage"));
        var row = Add(paths, Col(-1, 0));
        dir = Add(row, T("", 13));
        dir.Margin = M(0, 0, 18);
        UpdateFolder();
        Add(row, Btn(Locale.Text("settings.folder"), Pick, Folder), 1);
        Add(paths, Para(Locale.Text("settings.folderHint"), 12)).Margin = M(0, 4, 0, 9);
        var naming = Combo(new[] { Locale.Text("names.title"), Locale.Text("names.author"), Locale.Text("names.date") },
                           P.Naming, 196);
        Setting(paths, Locale.Text("settings.filename"), Locale.Text("settings.filenameHint"), naming);
        var net = Block(s, Locale.Text("settings.network"));
        var parallel = Combo(new[] { Locale.Text("tasks.one"), Locale.Text("tasks.two"), Locale.Text("tasks.three"),
                                     Locale.Text("tasks.four") },
                             P.Parallel - 1, 196);
        Setting(net, Locale.Text("settings.concurrent"), Locale.Text("settings.concurrentHint"), parallel);
        var limits = NetworkSettings.Connections;
        var connections =
            Combo(limits.Select(x => x == 1 ? Locale.Text("parts.single") : Locale.Text("settings.connectionCount", x))
                      .ToArray(),
                  Array.IndexOf(limits, P.HttpConnections), 196);
        AutomationPropertiesName(connections, Locale.Text("settings.connections"));
        Setting(net, Locale.Text("settings.connections"), Locale.Text("settings.connectionsHint"), connections);
        var nums = NetworkSettings.Fragments;
        var frag =
            Combo(nums.Select(x => x == 1 ? Locale.Text("settings.oneSegment") : x + Locale.Text("settings.segments"))
                      .ToArray(),
                  Array.IndexOf(nums, P.Fragments), 196);
        Setting(net, Locale.Text("settings.parallel"), Locale.Text("settings.parallelHint"), frag);
        var force = Combo(new[] { Locale.Text("range.auto"), Locale.Text("range.force") }, P.ForceRange ? 1 : 0, 196);
        Setting(net, Locale.Text("settings.http"), Locale.Text("settings.httpHint"), force);
        var limit = new TextBox { Text = P.Limit.ToString(), Width = 196, Height = 36 };
        Setting(net, Locale.Text("settings.limit"), Locale.Text("settings.limitHint"), limit);
        var proxy = new TextBox { Text = P.Proxy, Width = 235, Height = 36 };
        Setting(net, Locale.Text("settings.proxy"), Locale.Text("settings.proxyHint"), proxy);
        var misc = Block(s, Locale.Text("settings.appearance"));
        var motion =
            Combo(new[] { Locale.Text("theme.circular"), Locale.Text("theme.instant") }, P.Motion ? 0 : 1, 196);
        Setting(misc, Locale.Text("settings.motion"), Locale.Text("settings.motionHint"), motion);
        Setting(misc, Locale.Text("settings.temporary"), Locale.Text("settings.cleanupHint"),
                Btn(Locale.Text("storage.cleanup"), ShowCleanup, Trash));
        Add(head,
            Btn(Locale.Text("settings.save"),
                () =>
                {
                    int value;
                    Uri server;
                    string txt = proxy.Text.Trim();
                    if (!Int32.TryParse(limit.Text, out value) || value < 0)
                    {
                        Toast(Locale.Text("settings.limitError"));
                        limit.Focus();
                        return;
                    }
                    if (txt != "" && (!Uri.TryCreate(txt, UriKind.Absolute, out server) ||
                                      !(new[] { "http", "https", "socks5", "socks5h" }).Contains(server.Scheme) ||
                                      server.UserInfo != "" || server.AbsolutePath != "/" || server.Query != "" ||
                                      server.Fragment != ""))
                    {
                        Toast(Locale.Text("settings.proxyError"));
                        proxy.Focus();
                        return;
                    }
                    if (force.SelectedIndex == 1 && limits[connections.SelectedIndex] < 2)
                    {
                        Toast(Locale.Text("settings.parallelError"));
                        connections.Focus();
                        return;
                    }
                    P.ForceRange = force.SelectedIndex == 1;
                    P.Motion = motion.SelectedIndex == 0;
                    P.Proxy = txt;
                    P.Limit = value;
                    P.Naming = naming.SelectedIndex;
                    P.HttpConnections = limits[connections.SelectedIndex];
                    P.Fragments = nums[frag.SelectedIndex];
                    P.Parallel = parallel.SelectedIndex + 1;
                    if (language.SelectedIndex >= 0 && language.SelectedIndex != Locale.Index)
                        ApplyLanguage(Locale.Codes[language.SelectedIndex]);
                    Pump();
                    Toast(Locale.Text("settings.saved"));
                },
                Check, "main"),
            1);
        var tools = Block(s, Locale.Text("runtime.title"));
        foreach (var pair in new[] { new[] { "yt-dlp", Engine.Version + Locale.Text("runtime.bundled") },
                                     new[] { "Python", Engine.Python }, new[] { "FFmpeg", Engine.FFmpeg },
                                     new[] { "Node / Deno", Engine.Node } })
        {
            var line = Add(tools, Col(122, -1, 0));
            line.Margin = M(0, 7, 0, 7);
            Add(line, T(pair[0], 13, Ink, true));
            Add(line, T(pair[1] ?? Locale.Text("runtime.missing"), 12, Muted), 1).ToolTip = pair[1];
            Add(line,
                T(pair[1] != null ? Locale.Text("runtime.ready") : Locale.Text("runtime.absent"), 12,
                  pair[1] != null ? Green : Red),
                2)
                .Margin = M(10);
        }
        Add(tools, Para(Engine.Full ? Locale.Text("runtime.full") : Locale.Text("runtime.lite"), 12)).Margin = M(0, 5);
        Add(tools, Btn(Locale.Text("runtime.releases"), () => Launch("https://github.com/yt-dlp/yt-dlp/releases"), Link,
                       "link"))
            .HorizontalAlignment = HorizontalAlignment.Left;
    }
    void ShowHelp()
    {
        var g = Add(main, Rows(0, -1));
        Add(g, T("Streamlet  " + Engine.Release, 19, Ink, true));
        var body = Stack();
        Add(g, Scroll(body), 0, 1);
        var brand = Block(body, Locale.Text("about.title"));
        var intro = Add(brand, Col(0, -1, 0));
        intro.Margin = M(0, 4, 0, 4);
        Add(intro, new Image { Source = Icon, Width = 45, Height = 45, Margin = M(0, 0, 13) });
        var description = Add(intro, Stack(), 1);
        Add(description, T(Locale.Text("about.author"), 15, Ink, true));
        Add(description,
            T(Locale.Text("about.version") + Engine.Release + "   ·   " + Engine.Edition + "   ·   Windows x64", 12,
              Muted))
            .Margin = M(0, 6);
        Add(intro, Btn(Locale.Text("about.data"), () => OpenDir(Engine.Root), Folder, "flat"), 2);
        var faq = Block(body, Locale.Text("help.faq"));
        foreach (var pair in new[] { new[] { Locale.Text("help.batchTitle"), Locale.Text("help.batch") },
                                     new[] { Locale.Text("help.formatTitle"), Locale.Text("help.format") },
                                     new[] { Locale.Text("help.duplicateTitle"), Locale.Text("help.duplicate") },
                                     new[] { Locale.Text("help.segmentsTitle"), Locale.Text("help.segments") },
                                     new[] { Locale.Text("help.dynamicTitle"), Locale.Text("help.dynamic") },
                                     new[] { Locale.Text("help.resumeTitle"), Locale.Text("help.resume") },
                                     new[] { Locale.Text("help.singleTitle"), Locale.Text("help.single") },
                                     new[] { Locale.Text("help.pauseTitle"), Locale.Text("help.pause") },
                                     new[] { Locale.Text("help.progressTitle"), Locale.Text("help.progress") },
                                     new[] { Locale.Text("help.failedTitle"), Locale.Text("help.failed") },
                                     new[] { Locale.Text("help.dataTitle"), Locale.Text("help.data") } })
        {
            Section(faq, pair[0], 10);
            Add(faq, Para(pair[1])).Margin = M(0, 0, 0, 9);
        }
    }
}
}
