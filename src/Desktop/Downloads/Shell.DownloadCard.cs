using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        void Card(Media m)
        {
            bool run = m.State == "run", done = m.State == "done", paused = m.State == "pause",
                 wait = m.State == "wait", bad = m.State == "fail";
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
            var bar =
                Add(text, new ProgressBar { Height = 4, Maximum = 100, Foreground = B(Blue), BorderThickness = M(),
                                            Background = B("#E9EEFB"), Margin = M(0, 10, 0, 0) });
            bar.Visibility = run || paused ? Visibility.Visible : Visibility.Collapsed;
            var actions = Add(g, Stack(true), 2);
            actions.VerticalAlignment = VerticalAlignment.Center;
            BuildCardActions(m, actions);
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
                string info = Preset(m);
                Uri source;
                if (!String.IsNullOrWhiteSpace(m.Author))
                    info += "   ·   " + m.Author;
                else if (Uri.TryCreate(m.Url, UriKind.Absolute, out source))
                    info += "   ·   " + source.Host;
                if (m.Duration > 0)
                    info += "   ·   " + Duration(m.Duration);
                if (done)
                    info += "   ·   " + Bytes(m.Size) + "   ·   " + m.Created;
                if (bad)
                    info = Friendly(m.Error);
                if (run && !String.IsNullOrEmpty(m.ProgressText))
                    info = m.ProgressText +
                           (m.SecondsLeft > 0 ? Locale.Text("progress.eta") + Duration(m.SecondsLeft) : "");
                meta.Text = info;
                meta.ToolTip = info;
            };
            bindings[m]();
        }

        void BuildCardActions(Media m, StackPanel actions)
        {
            bool paused = m.State == "pause";
            if (QueuePolicy.Occupied(m))
            {
                Add(actions, Btn("", () => StopAndPump(m, "pause"), Pause, "link", Locale.Text("queue.pause")));
                AddCancelButton(m, actions);
            }
            else if (m.State == "done")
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
                    AddCancelButton(m, actions);
            }
            Add(actions, Btn("", () => Details(m), More, "flat", Locale.Text("queue.more")));
        }

        void AddCancelButton(Media m, StackPanel actions)
        {
            Add(actions, Btn("", () => StopAndPump(m, "cancel"), CloseX, "flat", Locale.Text("queue.cancel")));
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
    }
}
