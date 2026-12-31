using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Streamlet
{
    public partial class Shell
    {
        sealed class Strip : FrameworkElement
        {
            internal Transfer Data;
            internal Media Task;
            internal int Index;
            // Index zero is the overview. A positive index identifies a single detail row.
            bool UsesByteRanges
            {
                get {
                    return Index == 0 && Data.Size > 0 && Data.Method == "Range";
                }
            }

            public Strip()
            {
                ToolTip = Locale.Text("parts.progress");
                MouseMove += (s, e) =>
                {
                    if (Data == null || Data.Count < 1)
                        return;
                    int i = Index > 0
                                ? Index
                                : Math.Min(Data.Count,
                                           1 + (int)(e.GetPosition(this).X * Data.Count / Math.Max(1, ActualWidth)));
                    var p = Data.At(i);
                    if (UsesByteRanges)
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
                if (UsesByteRanges)
                    DrawByteRanges(dc);
                else
                    DrawCells(dc);
            }

            void DrawByteRanges(DrawingContext dc)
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
            }

            void DrawCells(DrawingContext dc)
            {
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
    }
}
