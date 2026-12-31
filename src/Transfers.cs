using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;

namespace Streamlet
{
public partial class Shell
{
    static string Protocol(Transfer t)
    {
        return t.Method == "Range"  ? Locale.Text("protocol.range")
               : t.Method == "HTTP" ? Locale.Text("protocol.single")
                                    : t.Method;
    }
    static void SegmentEvent(Media m, Event e)
    {
        if (e.kind == "segments")
        {
            var t = new Transfer {
                Key = e.group,     TrackKey = e.track ?? "track.media",
                Method = e.method, Count = e.count,
                Limit = e.limit,   Size = e.size,
                Prefix = e.prefix, Reason = (e.text ?? "") + (e.reused > 0 ? " " + Bytes(e.reused) : "")
            };
            if (m.Streams.Count > 0 && m.Streams.Last().TrackKey == t.TrackKey && t.Method == "HTTP" &&
                m.Streams.Last().Method == "Range")
                m.Streams.RemoveAt(m.Streams.Count - 1);
            m.Streams.Add(t);
            m.Current = m.Streams.Count - 1;
            m.PartPage = Math.Max(0, e.prefix / 6);
            m.Percent = 0;
            m.ProgressText = "";
            m.PhaseKey = "status.connecting";
            m.Note(t.Track + "   ·   " + Protocol(t) +
                   (t.Count > 1 ? "   ·   " + t.Count + Locale.Text("parts.unit") : "") +
                   (t.Reason == "" ? "" : "   ·   " + t.Reason));
        }
        else
        {
            var t = m.Streams.Find(x => x.Key == e.group);
            if (t == null || e.parts == null)
                return;
            t.Count = Math.Max(t.Count, e.count);
            if (e.limit > 0)
                t.Limit = e.limit;
            foreach (var p in e.parts)
                if (p.index > 0)
                    t.Rows[p.index] = p;
        }
        m.TransferNote = String.Join(
            "    /    ",
            m.Streams.Select(t => t.Track + "  " + Protocol(t) +
                                  (t.Count > 1 ? "  " + t.Done + " / " + t.Count + Locale.Text("parts.unit") : "")));
    }
    static string PieceState(Piece p, string state)
    {
        if (p.state == "done")
            return Locale.Text("status.done");
        if (p.state == "failed")
            return Locale.Text("status.failed");
        if (state == "pause")
            return Locale.Text("status.paused");
        if (state == "cancel")
            return Locale.Text("status.canceled");
        if (state == "fail")
            return Locale.Text("status.incomplete");
        if (p.state == "retry")
            return Locale.Text("status.retrying");
        if (p.state == "active")
            return Locale.Text("status.downloading");
        return Locale.Text("status.waiting");
    }
    static double Fraction(Piece p)
    {
        return p.state == "done" ? 1 : p.total <= 0 ? 0 : Math.Max(0, Math.Min(1, p.got / (double)p.total));
    }
    static string FractionLabel(Piece p)
    {
        return p.state == "done" ? "100%"
               : p.total > 0     ? (Fraction(p) * 100).ToString("0.0") + "%"
               : p.got > 0       ? "—"
                                 : "0%";
    }
    static string PieceColor(Piece p)
    {
        return p.state == "done" ? Green : p.state == "failed" ? Red : p.state == "active" ? Blue : Muted;
    }
    static string Volume(Piece p)
    {
        if (p.total > 0)
            return Bytes(p.got) + " / " + Bytes(p.total);
        if (p.got > 0)
            return Bytes(p.got);
        return "—";
    }

    sealed class Strip : FrameworkElement
    {
        internal Transfer Data;
        internal Media Task;
        internal int Index;
        public Strip()
        {
            ToolTip = Locale.Text("parts.progress");
            MouseMove += (s, e) =>
            {
                if (Data == null || Data.Count < 1)
                    return;
                int i = Index > 0 ? Index
                                  : Math.Min(Data.Count,
                                             1 + (int)(e.GetPosition(this).X * Data.Count / Math.Max(1, ActualWidth)));
                var p = Data.At(i);
                if (Index == 0 && Data.Size > 0 && Data.Method == "Range")
                {
                    long offset = (long)(Data.Size * e.GetPosition(this).X / Math.Max(1, ActualWidth));
                    p = Data.Rows.Values.FirstOrDefault(piece => piece.start <= offset &&
                                                                 offset < piece.start + piece.total);
                    if (p == null)
                        return;
                    i = p.index;
                }
                ToolTip = Locale.Text("parts.number", i) + "     " + PieceState(p, Task.State) + "     " +
                          FractionLabel(p) + "     " + Volume(p);
            };
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (Data == null || Data.Count < 1 || ActualWidth <= 0 || ActualHeight <= 0)
                return;
            if (Index == 0 && Data.Size > 0 && Data.Method == "Range")
            {
                // A split changes a live segment's endpoint. Draw its byte interval, not an equal-width cell.
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
                double scale = ActualWidth / Data.Size;
                foreach (var p in Data.Rows.Values)
                {
                    double span = p.total * scale;
                    double left = p.start * scale;
                    double barWidth = Math.Max(0, span - Math.Min(3, span * .10));
                    if (barWidth <= 0)
                        continue;
                    double corner = Math.Min(Math.Min(3, ActualHeight / 2), barWidth / 2);
                    dc.DrawRoundedRectangle(B(p.state == "active" ? "#D2DFF9" : "#E6EDFA"), null,
                                            new Rect(left, 0, barWidth, ActualHeight), corner, corner);
                    double fill = barWidth * Fraction(p);
                    if (fill > 0)
                        dc.DrawRoundedRectangle(B(PieceColor(p)), null, new Rect(left, 0, fill, ActualHeight),
                                                Math.Min(corner, fill / 2), corner);
                }
                return;
            }
            int n = Index > 0 ? 1 : Data.Count;
            int cells = Math.Min(n, Math.Max(1, (int)(ActualWidth / 4.5)));
            double step = ActualWidth / cells, gap = cells == 1 ? 0 : Math.Min(4, step * .16);
            double width = step - gap;
            double radius = Math.Min(width * .18, Math.Min(ActualHeight / 2, 3));
            for (int k = 0; k < cells; k++)
            {
                int a = Index > 0 ? Index : 1 + (int)((long)k * n / cells);
                int b = Index > 0 ? Index : (int)((long)(k + 1) * n / cells);
                double fraction = 0;
                bool active = false, failed = false, finished = true;
                for (int j = a; j <= b; j++)
                {
                    Piece p;
                    if (j <= Data.Prefix)
                    {
                        fraction++;
                        continue;
                    }
                    if (!Data.Rows.TryGetValue(j, out p))
                    {
                        finished = false;
                        continue;
                    }
                    active |= p.state == "active";
                    failed |= p.state == "failed";
                    finished &= p.state == "done";
                    fraction += Fraction(p);
                }
                fraction /= (b - a + 1);
                double left = k * step;
                var rect = new Rect(left, 0, width, ActualHeight);
                dc.DrawRoundedRectangle(B(active ? "#D2DFF9" : "#E6EDFA"), null, rect, radius, radius);
                if (fraction > 0)
                {
                    double fill = Math.Min(width, Math.Max(1.0, width * fraction));
                    dc.DrawRoundedRectangle(B(failed     ? Red
                                              : finished ? Green
                                                         : Blue),
                                            null, new Rect(left, 0, fill, ActualHeight), Math.Min(fill / 2, radius),
                                            radius);
                }
            }
        }
    }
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
        var entries = new Grid[6];
        var bars = new Strip[6];
        var texts = new TextBlock[6, 6];
        for (int r = 0; r < entries.Length; r++)
        {
            entries[r] = Add(body, Col(columns));
            entries[r].Height = 25;
            bars[r] = Add(entries[r],
                          new Strip { Task = m, Height = 6, Margin = M(0, 0, 12, 0),
                                      VerticalAlignment = VerticalAlignment.Center },
                          1);
            for (int k = 0; k < 6; k++)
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
        Action paintRows = null;
        Func<Transfer> current = () => m.Current >= 0 && m.Current < m.Streams.Count ? m.Streams[m.Current] : null;
        paintRows = delegate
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
            type.Text = Protocol(t) + (m.Streams.Count > 1 ? " · " + t.Track : "");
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
            int last = Math.Max(0, (t.Count - 1) / 6);
            m.PartPage = Math.Min(last, Math.Max(0, m.PartPage));
            pages.Visibility = last == 0 ? Visibility.Collapsed : Visibility.Visible;
            prev.IsEnabled = m.PartPage > 0;
            next.IsEnabled = m.PartPage < last;
            jump.Visibility = t.Active > 0 && m.State == "run" ? Visibility.Visible : Visibility.Hidden;
            pageLabel.Text = (m.PartPage + 1) + "  /  " + (last + 1);
            for (int r = 0; r < 6; r++)
            {
                int id = 1 + r + m.PartPage * 6;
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
                m.PartPage = (p.index - 1) / 6;
            paintRows();
        };
        return paintRows;
    }
}
}
