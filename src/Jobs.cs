using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.ComponentModel;
using System.Windows.Shell;

namespace Streamlet
{
public partial class Shell
{
    string[] modes = { "MP4", "Auto", "MKV", "MP3", "M4A", "WAV", "FLAC", "Audio" };
    string[] labels
    {
        get {
            return new[] { Locale.Text("media.mp4"),  Locale.Text("media.original"), Locale.Text("media.mkv"),
                           Locale.Text("media.mp3"),  Locale.Text("media.m4a"),      Locale.Text("media.wav"),
                           Locale.Text("media.flac"), Locale.Text("media.auto") };
        }
    }
    int[] heights = { 0, 4320, 2160, 1440, 1080, 720, 480, 360, 240 };
    int[] rates = { 320, 256, 192, 128, 96 };
    int[] choices;
    TextBox input, query;
    TextBlock dir, queueTitle;
    ComboBox mode, quality;
    Button options, groupAction, clearAction;
    StackPanel cards;
    Grid listArea;
    ScrollViewer scroll;
    string draft = "";
    int take = 40;
    bool folded;
    Border composer;
    Button foldButton;
    Runner probe;
    Dictionary<Media, Action> bindings = new Dictionary<Media, Action>();
    static bool Audio(string mode)
    {
        return mode != "MP4" && mode != "MKV" && mode != "Auto";
    }
    static string Preset(Media m)
    {
        string name = m.Mode == "Auto"    ? Locale.Text("track.video")
                      : m.Mode == "Audio" ? Locale.Text("track.audio")
                                          : m.Mode;
        return name + (Audio(m.Mode) ? (m.Quality == 0 ? "" : "  ·  " + m.Quality + " kbps")
                                     : (m.State == "done" && m.Height > 0 ? "  ·  " + m.Height + "p"
                                        : m.Quality > 0                   ? "  ·  ≤ " + m.Quality + "p"
                                                                          : Locale.Text("quality.bestLabel")));
    }
    void SetQuality()
    {
        bool rate = P.Mode == "MP3";
        choices = rate ? rates : Audio(P.Mode) ? new int[] { 0 } : heights;
        quality.ItemsSource = choices
                                  .Select(q => rate            ? q + " kbps"
                                               : Audio(P.Mode) ? Locale.Text("common.auto")
                                               : q == 0        ? Locale.Text("quality.best")
                                                               : Locale.Text("quality.upTo", q))
                                  .ToArray();
        quality.SelectedIndex = Array.IndexOf(choices, P.Quality) >= 0 ? Array.IndexOf(choices, P.Quality)
                                : rate                                 ? 2
                                                                       : 0;
        quality.IsEnabled = choices.Length > 1;
        P.Quality = choices[quality.SelectedIndex];
    }
    void UpdateFolder()
    {
        dir.Text = P.Folder;
        dir.ToolTip = P.Folder;
    }
    void Fold(bool hide)
    {
        folded = hide;
        if (page != 0 || composer == null)
            return;
        composer.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        ((TextBlock)((StackPanel)foldButton.Content).Children[0]).Text = folded ? "\uE70D" : "\uE70E";
        foldButton.ToolTip = folded ? Locale.Text("form.expand") : Locale.Text("form.collapseHint");
    }
    void ShowJobs()
    {
        take = 40;
        var pageGrid = Add(main, Rows(0, 0, 0, -1));
        var head = Add(pageGrid, Col(-1, 0));
        var titleRow = Add(head, Stack(true));
        var badge = Add(titleRow, Box(I(page == 0 ? Link : page == 1 ? Check : Alert, 16, Blue), Pale, null, 8));
        badge.Width = 30;
        badge.Height = 30;
        Add(titleRow, T(new[] {
                Locale.Text("form.title"), Locale.Text("history.saved"), Locale.Text("issues.title")
            }[page], 16, Ink, true)).Margin = M(10);
        Add(head, Btn(Locale.Text("files.openFolder"), () => OpenDir(P.Folder), Folder), 1);
        head.Margin = M(0, 0, 0, 12);
        if (page == 0)
        {
            var create = Stack();
            composer = Add(pageGrid, Box(create, White, Line, 12, 16), 0, 1);
            foldButton = Add(titleRow, Btn("", () => Fold(!folded), "\uE70E", "flat", Locale.Text("form.collapse")));
            Fold(folded);
            var pasteZone = Col(0, -1, 0);
            var editor = Add(create, Box(pasteZone, "#F7F9FC", "#D8E0F1", 9));
            editor.Padding = M(12, 9, 8, 9);
            var chain = Add(pasteZone, I(Link, 17, "#8796B1"));
            chain.VerticalAlignment = VerticalAlignment.Top;
            chain.Margin = M(1, 8, 8);
            var layer = Add(pasteZone, new Grid(), 1);
            var hint = Add(layer, T(Locale.Text("form.placeholder"), 14, "#8491AA"));
            hint.VerticalAlignment = VerticalAlignment.Top;
            hint.Margin = M(3, 6);
            input =
                Add(layer, new TextBox { Height = 56, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Top,
                                         VerticalScrollBarVisibility = ScrollBarVisibility.Auto, AcceptsReturn = true,
                                         TextWrapping = TextWrapping.Wrap, Text = draft, BorderThickness = M(),
                                         Background = B(Clear), Padding = M(0, 5, 2, 2) });
            AutomationPropertiesName(input, Locale.Text("form.url"));
            var tools = Add(pasteZone, Stack(true), 2);
            tools.VerticalAlignment = VerticalAlignment.Top;
            var clear = Add(tools, Btn("", () => input.Clear(), CloseX, "flat", Locale.Text("form.clear")));
            var paste = Add(tools, Btn(Locale.Text("form.paste"),
                                       () =>
                                       {
                                           try
                                           {
                                               var txt = Clipboard.GetText().Trim();
                                               if (txt.Length == 0)
                                               {
                                                   Toast(Locale.Text("clipboard.empty"));
                                                   return;
                                               }
                                               input.Text = String.IsNullOrWhiteSpace(input.Text)
                                                                ? txt
                                                                : input.Text.TrimEnd() + Environment.NewLine + txt;
                                               input.CaretIndex = input.Text.Length;
                                               input.ScrollToEnd();
                                               input.Focus();
                                           }
                                           catch
                                           {
                                               Toast(Locale.Text("clipboard.readFailed"));
                                           }
                                       },
                                       Paste, "link"));
            paste.Background = B("#EFF3FF");
            paste.Height = 32;
            Action changed = delegate
            {
                draft = input.Text;
                hint.Visibility = draft.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                clear.Visibility = draft.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            input.TextChanged += delegate
            {
                changed();
            };
            changed();
            input.GotKeyboardFocus += delegate
            {
                editor.BorderBrush = B("#6487F6");
            };
            input.LostKeyboardFocus += delegate
            {
                editor.BorderBrush = B("#D8E0F1");
            };
            var bar = Add(create, Col(0, 0, 0, -1, 0, 0));
            bar.Margin = M(0, 14);
            mode = Add(bar, Combo(labels, Array.IndexOf(modes, P.Mode), 148));
            mode.ToolTip = Locale.Text("form.format");
            quality = Add(bar, Combo(new string[0], 0, 124), 1);
            quality.Margin = M(10);
            quality.ToolTip = Locale.Text("form.quality");
            SetQuality();
            mode.SelectionChanged += delegate
            {
                P.Mode = modes[mode.SelectedIndex];
                P.Quality = 0;
                SetQuality();
                Save();
            };
            quality.SelectionChanged += delegate
            {
                if (quality.SelectedIndex >= 0)
                {
                    P.Quality = choices[quality.SelectedIndex];
                    Save();
                }
            };
            options =
                Add(bar, Btn(Locale.Text("options.title"), Options, Tune, "flat", Locale.Text("options.hint")), 2);
            options.Margin = M(7);
            ShowOptionState();
            Add(bar, Btn(Locale.Text("form.analyze"), Analyze, "\uE721"), 4).Height = 38;
            var go =
                Add(bar, Btn(Locale.Text("form.download"), Submit, Download, "main", Locale.Text("form.download")), 5);
            go.Height = 38;
            go.Margin = M(10);
            go.Padding = M(17, 0, 17);
            var location = Add(create, Col(0, 0, -1, 0));
            location.Margin = M(1, 12, 0, -5);
            Add(location, I(Folder, 15));
            Add(location, T(Locale.Text("form.location"), 12, Muted), 1).Margin = M(8, 0, 8);
            dir = Add(location, T("", 12, "#52617C"), 2);
            UpdateFolder();
            var edit = Add(location, Btn(Locale.Text("form.change"), Pick, null, "link"), 3);
            edit.Height = 28;
        }
        var toolsRow = Add(pageGrid, Col(-1, 0, 0, 0, 0), 0, 2);
        toolsRow.Margin = M(0, page == 0 ? 14 : 3, 0, 8);
        queueTitle = Add(toolsRow, T("", 16, Ink, true));
        query = Add(toolsRow,
                    new TextBox { Width = 170, Height = 34, Visibility = Visibility.Collapsed,
                                  ToolTip = Locale.Text("search.hint") },
                    1);
        query.TextChanged += delegate
        {
            take = 40;
            Refresh();
        };
        Add(toolsRow, Btn("", Find, "\uE721", "flat", Locale.Text("search.open")), 2);
        groupAction =
            Add(toolsRow,
                Btn(page == 0 ? Locale.Text("queue.pauseAll") : Locale.Text("queue.retryAll"), Group, null, "flat"), 3);
        clearAction = Add(toolsRow, Btn(Locale.Text("history.clear"), ClearHistory, Trash, "flat"), 4);
        listArea = Add(pageGrid, new Grid(), 0, 3);
        cards = Stack();
        scroll = Add(listArea, Scroll(cards));
    }
    static void AutomationPropertiesName(UIElement e, string name)
    {
        System.Windows.Automation.AutomationProperties.SetName(e, name);
    }
    void ShowOptionState()
    {
        options.Background = B(P.Sub != 0 || P.Cover || P.Playlist ? Pale : Clear);
    }
    void Find()
    {
        if (query.Visibility != Visibility.Visible)
        {
            query.Visibility = Visibility.Visible;
            query.Focus();
        }
        else
        {
            query.Clear();
            query.Visibility = Visibility.Collapsed;
        }
    }
    List<string> Links()
    {
        if (draft.Length > 1048576)
        {
            Toast(Locale.Text("input.tooLong"));
            return null;
        }
        var raw = Regex.Split(draft.Trim(), @"\s+").Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (raw.Count < 1)
        {
            Toast(Locale.Text("input.missing"));
            input.Focus();
            return null;
        }
        if (raw.Count > 100)
        {
            Toast(Locale.Text("input.limit"));
            return null;
        }
        foreach (var link in raw)
            if (!Valid(link))
            {
                Toast(Locale.Text("input.invalid"));
                input.Focus();
                return null;
            }
        return raw;
    }
    static bool Valid(string link)
    {
        Uri uri;
        return Uri.TryCreate(link, UriKind.Absolute, out uri) && (uri.Scheme == "http" || uri.Scheme == "https") &&
               !String.IsNullOrEmpty(uri.Host) && String.IsNullOrEmpty(uri.UserInfo) && link.Length < 8192;
    }
    Media Create(string link, Row row = null)
    {
        return new Media { Url = link,
                           Folder = P.Folder,
                           Mode = P.Mode,
                           Quality = P.Quality,
                           Sub = P.Sub,
                           AutoSub = P.AutoSub,
                           Cover = P.Cover,
                           Naming = P.Naming,
                           Title = row == null ? null : row.title,
                           Author = row == null ? null : row.author,
                           Duration = row == null ? 0 : row.duration };
    }
    void Submit()
    {
        if (folded)
            Fold(false);
        var links = Links();
        if (links == null)
            return;
        if (P.Playlist)
        {
            if (links.Count != 1)
            {
                Toast(Locale.Text("input.playlist"));
                return;
            }
            Analyze();
            return;
        }
        Queue(links.Select(x => Create(x)).ToList());
    }
    void Queue(List<Media> jobs)
    {
        if (!Engine.Ready)
        {
            Toast(Engine.InitIssue);
            return;
        }
        int n = 0, existing = 0;
        foreach (var item in jobs)
        {
            if (lib.Items.Any(j => j.State == "done" && j.Url == item.Url && j.Mode == item.Mode &&
                                   j.Quality == item.Quality && j.Folder == item.Folder && j.Sub == item.Sub &&
                                   j.Cover == item.Cover && j.AutoSub == item.AutoSub && j.Naming == item.Naming &&
                                   File.Exists(j.File)))
            {
                existing++;
                continue;
            }
            if (!Valid(item.Url) || lib.Items.Any(j => j.Url == item.Url && j.Mode == item.Mode &&
                                                       j.Quality == item.Quality && j.Folder == item.Folder &&
                                                       (j.State == "run" || j.State == "pause" || j.State == "wait")))
                continue;
            lib.Items.Insert(0, item);
            n++;
        }
        if (n == 0)
        {
            Toast(existing > 0 ? Locale.Text("queue.exists") : Locale.Text("queue.duplicate"));
            return;
        }
        input.Clear();
        query.Clear();
        scroll.ScrollToTop();
        Toast(Locale.Text("queue.added", n) + (jobs.Count > n ? Locale.Text("queue.skipped") : ""));
        Pump();
    }
    void Pump()
    {
        if (closing)
            return;
        int slots = P.Parallel - lib.Items.Count(x => x.State == "run");
        foreach (var m in lib.Items.Where(x => x.State == "wait").Reverse().Take(Math.Max(0, slots)).ToArray())
            Start(m);
        Save();
        Refresh();
    }
    void Start(Media m)
    {
        m.Streams.Clear();
        m.TransferNote = null;
        m.Current = -1;
        m.PartPage = 0;
        m.State = "run";
        m.PhaseKey = "status.resolving";
        m.Percent = 0;
        m.ProgressText = "";
        m.Error = null;
        m.File = null;
        m.Note(Locale.Text("queue.started") + Preset(m));
        var runner = new Runner();
        m.Run = runner;
        runner.Start(m, P, false,
                     e =>
                     {
                         if (m.Run != runner)
                             return;
                         switch (e.kind)
                         {
                         case "segments":
                         case "parts":
                             SegmentEvent(m, e);
                             break;
                         case "start":
                             m.Title = e.title;
                             m.Duration = e.duration;
                             m.Author = e.author;
                             m.PhaseKey = "status.connecting";
                             m.Note(e.title);
                             break;
                         case "progress":
                             m.PhaseKey = e.phase ?? "status.downloading";
                             m.SecondsLeft = e.eta;
                             m.Percent = e.percent;
                             m.ProgressText = (e.total > 0 ? e.percent.ToString("0.0") + "%   ·   " + Bytes(e.got) +
                                                                 " / " + Bytes(e.total)
                                                           : Bytes(e.got)) +
                                              (e.speed > 0 ? "   ·   " + Bytes(e.speed) + "/s" : "");
                             break;
                         case "stage":
                             m.PhaseKey = e.phase ?? "worker.processing";
                             m.ProgressText = "";
                             m.Percent = e.checking ? 0 : 100;
                             break;
                         case "warn":
                             m.Note(e.text);
                             break;
                         case "error":
                             m.Error = e.text;
                             m.Note(e.text);
                             break;
                         case "file":
                             m.File = e.path;
                             m.Size = e.size;
                             m.Height = e.height;
                             break;
                         }
                         if (bindings.ContainsKey(m))
                             bindings[m]();
                         if (e.kind == "progress" || e.kind == "stage")
                             UpdateTaskbar();
                     },
                     (code, error) =>
                     {
                         if (closing || m.Run != runner)
                             return;
                         m.Run = null;
                         if (code == 0 && !String.IsNullOrEmpty(m.File) && File.Exists(m.File))
                         {
                             m.State = "done";
                             m.Note(Locale.Text("files.saved") + m.File);
                         }
                         else
                         {
                             m.State = "fail";
                             m.Error =
                                 m.Error ?? (!String.IsNullOrEmpty(error) ? error : Locale.Text("files.incomplete"));
                             m.Note(m.Error);
                         }
                         Pump();
                     });
    }
    void Stop(Media m, string state)
    {
        if (m.Run != null)
        {
            m.Run.Stop();
            m.Run = null;
        }
        m.State = state;
        m.Note(state == "pause" ? Locale.Text("status.paused") : Locale.Text("status.canceled"));
    }
    void Resume(Media m)
    {
        if (lib.Items.Any(x => x != m && (x.State == "run" || x.State == "wait") && x.Url == m.Url &&
                               x.Mode == m.Mode && x.Quality == m.Quality && x.Folder == m.Folder))
        {
            Toast(Locale.Text("queue.alreadyRunning"));
            return;
        }
        m.State = "wait";
        m.Error = null;
        Pump();
    }
    void Group()
    {
        if (page == 0 && lib.Items.Any(m => m.State == "run" || m.State == "wait"))
        {
            foreach (var m in lib.Items.Where(x => x.State == "run" || x.State == "wait"))
                Stop(m, "pause");
        }
        else
        {
            foreach (var m in lib.Items.Where(x => page == 0 ? x.State == "pause"
                                                             : x.State == "fail" || x.State == "cancel"))
            {
                if (!lib.Items.Any(x => x != m && (x.State == "run" || x.State == "wait") && x.Url == m.Url &&
                                        x.Mode == m.Mode && x.Quality == m.Quality && x.Folder == m.Folder))
                    m.State = "wait";
            }
        }
        if (page == 2)
            Navigate(0);
        Pump();
    }
    bool Match(Media m)
    {
        if (page == 1 && m.State != "done" || page == 2 && m.State != "fail" && m.State != "cancel")
            return false;
        return String.IsNullOrWhiteSpace(query.Text) ||
               (m.Title + " " + m.Url + " " + m.Author)
                       .IndexOf(query.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }
    void ClearHistory()
    {
        var toClear =
            lib.Items.Where(Match).Where(x => x.State == "done" || x.State == "fail" || x.State == "cancel").ToList();
        if (toClear.Count == 0)
            return;
        Dialog(Locale.Text("history.clear"), Para(Locale.Text("history.prompt", toClear.Count)),
               Btn(Locale.Text("history.remove"),
                   () =>
                   {
                       foreach (var m in toClear)
                           lib.Items.Remove(m);
                       HideDialog();
                       Save();
                       Refresh();
                   },
                   null, "main"),
               null, Locale.Text("common.cancel"));
    }
    void UpdateTaskbar()
    {
        var running = lib.Items.Where(x => x.State == "run").ToList();
        var bar = TaskbarItemInfo;
        if (running.Count == 0)
        {
            bar.ProgressState = lib.Items.Any(x => x.State == "pause") ? TaskbarItemProgressState.Paused
                                                                       : TaskbarItemProgressState.None;
            if (bar.ProgressState == TaskbarItemProgressState.Paused)
                bar.ProgressValue =
                    Math.Max(.02, lib.Items.Where(x => x.State == "pause").Average(x => x.Percent) / 100);
            return;
        }
        bar.ProgressValue = Math.Min(1, running.Average(x => x.Percent) / 100);
        bar.ProgressState =
            bar.ProgressValue > 0 ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.Indeterminate;
    }
    void Refresh()
    {
        UpdateTaskbar();
        int done = lib.Items.Count(x => x.State == "done"),
            err = lib.Items.Count(x => x.State == "fail" || x.State == "cancel");
        int active = lib.Items.Count - done - err;
        int[] numbers = { active, done, err };
        for (int k = 0; k < 3; k++)
            counts[k].Text = numbers[k] == 0 ? "" : numbers[k].ToString();
        bindings.Clear();
        if (page >= 3)
            return;
        double offset = scroll.VerticalOffset;
        var subset = lib.Items.Where(Match).ToList();
        queueTitle.Text = (page == 0   ? Locale.Text("queue.title")
                           : page == 1 ? Locale.Text("history.title")
                                       : Locale.Text("issues.history")) +
                          "   " + subset.Count;
        groupAction.Visibility = page == 1 || numbers[page] == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (page == 0)
            groupAction.Content =
                T(lib.Items.Any(x => x.State == "run" || x.State == "wait") ? Locale.Text("queue.pauseAll")
                                                                            : Locale.Text("queue.resumeAll"),
                  13, Muted);
        clearAction.Visibility = page > 0 && subset.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        cards.Children.Clear();
        while (listArea.Children.Count > 1)
            listArea.Children.RemoveAt(1);
        if (subset.Count == 0)
        {
            var blank = Add(listArea, Stack());
            blank.VerticalAlignment = VerticalAlignment.Center;
            blank.HorizontalAlignment = HorizontalAlignment.Center;
            var art = Add(blank, Art());
            art.Margin = M(0, -8, 0, 9);
            bool searching = !String.IsNullOrEmpty(query.Text);
            Add(blank, T(searching ? Locale.Text("search.empty") : new[] {
                    Locale.Text("queue.empty"), Locale.Text("history.empty"), Locale.Text("issues.empty")
                }[page], 16, Ink, true)).HorizontalAlignment = HorizontalAlignment.Center;
            var caption = Add(blank, T(searching ? Locale.Text("search.tryAgain") : new[] {
                                  Locale.Text("queue.hint"), Locale.Text("history.hint"), Locale.Text("issues.hint")
                              }[page], 13, Muted));
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            caption.Margin = M(0, 8, 0, 9);
        }
        else
        {
            foreach (var m in subset
                         .OrderBy(x => page == 0 && (x.State == "run" || x.State == "wait" || x.State == "pause") ? 0
                                                                                                                  : 1)
                         .Take(take))
                Card(m);
            if (subset.Count > take)
                Add(cards, Btn(Locale.Text("queue.loadMore"),
                               () =>
                               {
                                   take += 40;
                                   Refresh();
                               },
                               null, "link"));
        }
        scroll.ScrollToVerticalOffset(offset);
    }
    void Card(Media m)
    {
        bool run = m.State == "run", done = m.State == "done", paused = m.State == "pause", wait = m.State == "wait",
             bad = m.State == "fail";
        var content = Rows(0, 0);
        var g = Add(content, Col(0, -1, 0));
        var box = Add(cards, Box(content, White, Line, 11));
        box.Margin = M(0, 0, 5, 10);
        box.Padding = M(15, 13, 10, 13);
        var tile = Add(g, Box(I(Audio(m.Mode) ? "\uE8D6" : "\uE714", 20, Blue), Pale, null, 10));
        tile.Width = 42;
        tile.Height = 42;
        tile.VerticalAlignment = VerticalAlignment.Top;
        tile.Margin = M(0, 2, 14);
        var text = Add(g, Stack(), 1);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.Margin = M(0, 0, 10);
        var title = Add(text, T("", 14, Ink, true));
        title.ToolTip = m.Url;
        var line = Add(text, Col(0, -1));
        line.Margin = M(0, 6);
        string status = run      ? Locale.Text("status.analyzing")
                        : wait   ? Locale.Text("status.waiting")
                        : done   ? Locale.Text("status.done")
                        : paused ? Locale.Text("status.paused")
                        : bad    ? Locale.Text("status.failed")
                                 : Locale.Text("status.canceled");
        var state = Add(line, T(status, 12, run ? Blue : done ? Green : bad ? Red : Muted, true));
        state.Margin = M(0, 0, 11);
        var meta = Add(line, T("", 12, Muted), 1);
        var bar = Add(text, new ProgressBar { Height = 4, Maximum = 100, Foreground = B(Blue), BorderThickness = M(),
                                              Background = B("#E9EEFB"), Margin = M(0, 10, 0, 0) });
        bar.Visibility = run || paused ? Visibility.Visible : Visibility.Collapsed;
        var actions = Add(g, Stack(true), 2);
        actions.VerticalAlignment = VerticalAlignment.Center;
        if (run || wait)
        {
            Add(actions, Btn("",
                             () =>
                             {
                                 Stop(m, "pause");
                                 Pump();
                             },
                             Pause, "link", Locale.Text("queue.pause")));
            Add(actions, Btn("",
                             () =>
                             {
                                 Stop(m, "cancel");
                                 Pump();
                             },
                             CloseX, "flat", Locale.Text("queue.cancel")));
        }
        else if (done)
        {
            if (m.Streams.Count > 0 && !m.Expanded)
                Add(actions, Btn("",
                                 () =>
                                 {
                                     m.Expanded = true;
                                     Refresh();
                                 },
                                 "\uE9D9", "flat", Locale.Text("queue.segments")));
            Add(actions, Btn("", () => PlayFile(m), Play, "link", Locale.Text("files.play")));
            Add(actions, Btn("", () => Reveal(m), Folder, "flat", Locale.Text("files.reveal")));
        }
        else
        {
            Add(actions, Btn(paused ? Locale.Text("queue.resume") : Locale.Text("queue.retry"), () => Resume(m),
                             paused ? Play : Retry, "link"));
            if (paused)
                Add(actions, Btn("",
                                 () =>
                                 {
                                     Stop(m, "cancel");
                                     Pump();
                                 },
                                 CloseX, "flat", Locale.Text("queue.cancel")));
        }
        Add(actions, Btn("", () => Details(m), More, "flat", Locale.Text("queue.more")));
        Action transfer =
            run || paused || m.Expanded || m.Streams.Count > 0 && !done ? TransferBox(m, content, bar) : null;
        bindings[m] = delegate
        {
            if (transfer != null)
                transfer();
            title.Text = String.IsNullOrWhiteSpace(m.Title) ? m.Url : m.Title;
            title.ToolTip = title.Text;
            if (run)
                state.Text = Locale.Text(m.PhaseKey);
            if (paused && m.Percent > 0)
                state.Text = Locale.Text("status.pausedLabel") + m.Percent.ToString("0.0") + "%";
            bar.Value = Math.Min(100, Math.Max(0, m.Percent));
            bar.IsIndeterminate = run && m.Percent <= 0;
            string info = Preset(m) + "   ·   " + (m.Author ?? new Uri(m.Url).Host);
            if (m.Duration > 0)
                info += "   ·   " + Duration(m.Duration);
            if (done)
                info += "   ·   " + Bytes(m.Size) + "   ·   " + m.Created;
            if (bad)
                info = Friendly(m.Error);
            if (run && !String.IsNullOrEmpty(m.ProgressText))
                info =
                    m.ProgressText + (m.SecondsLeft > 0 ? Locale.Text("progress.eta") + Duration(m.SecondsLeft) : "");
            meta.Text = info;
            meta.ToolTip = info;
        };
        bindings[m]();
    }
    void PlayFile(Media m)
    {
        if (!File.Exists(m.File))
        {
            Toast(Locale.Text("files.missing"));
            return;
        }
        if (!Regex.IsMatch(Path.GetExtension(m.File),
                           @"^\.(mp4|m4a|m4v|mp3|mkv|webm|mov|aac|wav|flac|opus|ogg|oga|avi|flv|ts|wmv|3gp)$",
                           RegexOptions.IgnoreCase))
        {
            Reveal(m);
            return;
        }
        Launch(m.File);
    }
    void Reveal(Media m)
    {
        try
        {
            if (!File.Exists(m.File))
            {
                Toast(Locale.Text("files.missing"));
                return;
            }
            Process.Start("explorer.exe", "/select,\"" + m.File + "\"");
        }
        catch (Exception e)
        {
            Toast(e.Message);
        }
    }
    void OnClosing(object sender, CancelEventArgs e)
    {
        closing = true;
        if (probe != null)
            probe.Stop();
        foreach (var item in lib.Items.Where(x => x.State == "run" || x.State == "wait"))
            Stop(item, "pause");
        Save();
    }
}
}
