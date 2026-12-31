using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Streamlet
{
    public partial class Shell
    {
        const int PartsPerPage = 6;

        Action TransferBox(Media m, Grid parent, ProgressBar fallback)
        {
            var host = Add(parent, Stack(), 0, 1);
            host.Margin = M(0, 10, 5, 0);
            var strip = Add(host, new Strip { Height = 9, Task = m, Cursor = Cursors.Hand });
            var line = Add(host, Col(0, -1, 0, 0));
            line.Margin = M(0, 4, 0, -4);
            var type = Add(line, T("", 12, Blue, true));
            type.Margin = M(0, 0, 12);
            var summary = Add(line, T("", 12, Muted), 1);
            var tracks = Add(line, Btn("", null, "\uE8AB", "flat", Locale.Text("parts.switch")), 2);
            var toggle = Add(line, Btn(Locale.Text("parts.details"), null, "\uE70D", "link"), 3);
            toggle.Height = 28;

            var body = Stack();
            var detail = Add(host, Box(body, "#F7F9FC", null, 8, 10));
            detail.Margin = M(0, 9, 0, 0);
            var columns = new double[] { 55, -1, 68, 160, 92, 85 };
            var header = Add(body, Col(columns));
            header.Margin = M(0, 0, 0, 5);
            string[] headings = {
                Locale.Text("parts.label"), Locale.Text("parts.progressColumn"), "",
                Locale.Text("parts.bytes"), Locale.Text("parts.speed"),          Locale.Text("parts.state")
            };
            for (int i = 0; i < headings.Length; i++)
                Add(header, T(headings[i], 11.5, Muted), i);
            var entries = new Grid[PartsPerPage];
            var bars = new Strip[PartsPerPage];
            var texts = new TextBlock[PartsPerPage, columns.Length];
            for (int r = 0; r < entries.Length; r++)
            {
                entries[r] = Add(body, Col(columns));
                entries[r].Height = 25;
                bars[r] = Add(entries[r],
                              new Strip { Task = m, Height = 6, Margin = M(0, 0, 12, 0),
                                          VerticalAlignment = VerticalAlignment.Center },
                              1);
                for (int k = 0; k < columns.Length; k++)
                    if (k != 1)
                        texts[r, k] = Add(entries[r], T("", 12, Ink), k);
            }

            var pages = Add(body, Col(-1, 0, 0, 0));
            pages.Margin = M(0, 5, 0, 0);
            var jump = Add(pages, Btn(Locale.Text("parts.jump"), null, null, "link"));
            jump.HorizontalAlignment = HorizontalAlignment.Left;
            jump.Padding = M();
            jump.Height = 26;
            var prev = Add(pages, Btn("", null, "\uE76B", "flat", Locale.Text("parts.previous")), 1);
            prev.Height = 26;
            var pageLabel = Add(pages, T("", 12, Muted), 2);
            var next = Add(pages, Btn("", null, "\uE76C", "flat", Locale.Text("parts.next")), 3);
            next.Height = 26;

            Func<Transfer> current = () => m.Current >= 0 && m.Current < m.Streams.Count ? m.Streams[m.Current] : null;
            Action paintRows = delegate
            {
                var t = current();
                bool show = t != null && (m.State != "done" || m.Expanded);
                host.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                fallback.Visibility =
                    !show && (m.State == "run" || m.State == "pause") ? Visibility.Visible : Visibility.Collapsed;
                if (!show)
                    return;
                strip.Data = t;
                strip.InvalidateVisual();
                type.Text = Protocol(t) + (m.Streams.Count > 1 ? " · " + Locale.Text(t.TrackKey) : "");
                summary.Text =
                    t.Method == "HTTP"
                        ? Locale.Text("parts.single")
                        : t.Done + " / " + t.Count + Locale.Text("parts.finished") +
                              (m.State == "run" && t.Active > 0
                                   ? "   ·   " + (t.Limit > 0 ? Locale.Text("parts.connections", t.Active, t.Limit)
                                                              : t.Active + Locale.Text("parts.running"))
                                   : "");
                if (!String.IsNullOrWhiteSpace(t.Reason))
                    summary.Text += "    ·    " + t.Reason;
                summary.ToolTip = summary.Text;
                tracks.Visibility = m.Streams.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                var content = (StackPanel)toggle.Content;
                ((TextBlock)content.Children[0]).Text = m.Expanded ? "\uE70E" : "\uE70D";
                ((TextBlock)content.Children[1]).Text =
                    m.Expanded ? Locale.Text("parts.collapse") : Locale.Text("parts.details");
                detail.Visibility = m.Expanded ? Visibility.Visible : Visibility.Collapsed;
                if (!m.Expanded)
                    return;
                int last = Math.Max(0, (t.Count - 1) / PartsPerPage);
                m.PartPage = Math.Min(last, Math.Max(0, m.PartPage));
                pages.Visibility = last == 0 ? Visibility.Collapsed : Visibility.Visible;
                prev.IsEnabled = m.PartPage > 0;
                next.IsEnabled = m.PartPage < last;
                jump.Visibility = t.Active > 0 && m.State == "run" ? Visibility.Visible : Visibility.Hidden;
                pageLabel.Text = (m.PartPage + 1) + "  /  " + (last + 1);
                for (int r = 0; r < entries.Length; r++)
                {
                    int id = 1 + r + m.PartPage * PartsPerPage;
                    entries[r].Visibility = id > t.Count ? Visibility.Collapsed : Visibility.Visible;
                    if (id > t.Count)
                        continue;
                    var p = t.At(id);
                    bars[r].Data = t;
                    bars[r].Index = id;
                    bars[r].InvalidateVisual();
                    texts[r, 0].Text = "#" + id.ToString("00");
                    texts[r, 2].Text = FractionLabel(p);
                    texts[r, 3].Text = Volume(p);
                    texts[r, 4].Text = p.speed > 0 && m.State == "run" ? Bytes(p.speed) + "/s" : "—";
                    texts[r, 5].Text = PieceState(p, m.State);
                    texts[r, 5].Foreground = B(PieceColor(p));
                }
            };

            Action expand = () =>
            {
                m.Expanded = !m.Expanded;
                if (!m.Expanded && m.State == "done")
                {
                    Refresh();
                    return;
                }
                if (m.Expanded && page == 0 && ActualHeight < 710 && draft.Length == 0)
                    Fold(true);
                paintRows();
                if (m.Expanded)
                    Dispatcher.BeginInvoke(new Action(() => host.BringIntoView()));
            };
            toggle.Click += delegate
            {
                expand();
            };
            strip.MouseLeftButtonUp += delegate
            {
                expand();
            };
            prev.Click += delegate
            {
                m.PartPage--;
                paintRows();
            };
            next.Click += delegate
            {
                m.PartPage++;
                paintRows();
            };
            tracks.Click += delegate
            {
                m.Current = (m.Current + 1) % m.Streams.Count;
                m.PartPage = 0;
                paintRows();
            };
            jump.Click += delegate
            {
                var t = current();
                var p = t.Rows.Values.Where(x => x.state == "active").OrderBy(x => x.index).FirstOrDefault();
                if (p != null)
                    m.PartPage = (p.index - 1) / PartsPerPage;
                paintRows();
            };
            return paintRows;
        }
    }
}
