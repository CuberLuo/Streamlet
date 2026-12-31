using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Streamlet
{
    // One temporary WPF visual. All coordinates are in device-independent pixels.
    internal sealed class StartupScene : FrameworkElement
    {
        internal const double IntroSeconds = .76;
        internal const double DockSeconds = .42;

        readonly Brush surface, glow, highlight;
        readonly FormattedText name, subtitle, status;
        readonly ImageSource icon;
        readonly LinearGradientBrush tile = new LinearGradientBrush(
            Color.FromRgb(44, 134, 251), Color.FromRgb(70, 71, 231), 55);
        readonly Geometry tray = Geometry.Parse("M -28 13 V 21 Q -28 27 -22 27 H 22 Q 28 27 28 21 V 13");
        readonly Geometry arrow = Geometry.Parse("M 0 -28 V 11 M -19 -8 L 0 11 L 19 -8");
        readonly Pen stroke = new Pen(Brushes.White, 8.5)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };

        double time, dock, wait;
        Rect destination;

        internal StartupScene(ImageSource icon, FontFamily font, string title, string caption,
                              Brush background, Brush ink, Brush muted, Color accent)
        {
            this.icon = icon;
            surface = background;
            highlight = new SolidColorBrush(accent);
            glow = new RadialGradientBrush(Color.FromArgb(37, 58, 112, 255), Color.FromArgb(0, 58, 112, 255));
            var type = new Typeface(font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            name = Label(title, type, 39, ink);
            subtitle = Label(caption, type, 18, muted);
            status = Label(Locale.Text("startup.preparing"), type, 13, muted);
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        FormattedText Label(string text, Typeface type, double size, Brush brush)
        {
            return new FormattedText(text, CultureInfo.GetCultureInfo(Locale.Code), FlowDirection.LeftToRight,
                                     type, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        static double Ramp(double value)
        {
            return Math.Max(0, Math.Min(1, value));
        }

        static double Smooth(double value)
        {
            double x = Ramp(value);
            return x * x * (3 - 2 * x);
        }

        internal void SetFrame(double elapsed, double departure, Rect target)
        {
            time = elapsed;
            dock = Smooth(departure);
            // Freeze the waiting state during departure. A warm launch never flashes a loading label.
            wait = Smooth((elapsed - departure * DockSeconds - IntroSeconds - .12) / .22);
            destination = target;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (name.PixelsPerDip != dpi)
                name.PixelsPerDip = subtitle.PixelsPerDip = status.PixelsPerDip = dpi;
            double cx = ActualWidth / 2, cy = ActualHeight / 2;
            double spread = Smooth((time - .29) / .27);
            double labelWidth = Math.Max(name.Width, subtitle.Width);
            double x = cx - spread * (labelWidth + 23) / 2;
            double endX = destination.X + destination.Width / 2;
            double endY = destination.Y + destination.Height / 2;
            var center = new Point(x + (endX - x) * dock, cy + (endY - cy) * dock - 35 * Math.Sin(Math.PI * dock));

            dc.PushOpacity(1 - Smooth((dock - .12) / .85));
            dc.DrawRectangle(surface, null, new Rect(RenderSize));
            dc.DrawEllipse(glow, null, new Point(cx, cy), 350, 280);
            DrawRipple(dc, new Point(cx, cy), time - .21);
            DrawRipple(dc, new Point(cx, cy), time - .31);
            dc.Pop();

            dc.PushOpacity(1 - Smooth(dock / .42));
            double left = x + 68;
            DrawLabel(dc, name, left, cy - 14 - name.Height / 2, (time - .32) / .20);
            DrawLabel(dc, subtitle, left + 1, cy + 23 - subtitle.Height / 2, (time - .39) / .20);
            if (wait > 0)
                DrawWaitIndicator(dc, cx, cy + 94);
            dc.Pop();

            double size = 92 * (.55 + .49 * Smooth(time / .22) - .04 * Smooth((time - .22) / .12));
            DrawMark(dc, center, size + (destination.Width - size) * dock);
        }

        static void DrawLabel(DrawingContext dc, FormattedText label, double x, double y, double progress)
        {
            double reveal = Smooth(progress);
            dc.PushOpacity(reveal);
            dc.DrawText(label, new Point(x, y + 10 * (1 - reveal)));
            dc.Pop();
        }

        void DrawRipple(DrawingContext dc, Point center, double age)
        {
            if (age <= 0 || age >= .48)
                return;
            double k = age / .48;
            double radius = 42 + 122 * (1 - (1 - k) * (1 - k));
            dc.PushOpacity(.32 * (1 - k) * (1 - k));
            dc.DrawEllipse(null, new Pen(highlight, 1.5), center, radius, radius);
            dc.Pop();
        }

        void DrawMark(DrawingContext dc, Point center, double side)
        {
            dc.PushTransform(new TranslateTransform(center.X, center.Y));
            dc.PushTransform(new ScaleTransform(side / 100, side / 100));
            var bounds = new Rect(-50, -50, 100, 100);
            dc.DrawRoundedRectangle(tile, null, bounds, 26, 26);
            dc.PushOpacity(Smooth(time / .15));
            dc.DrawGeometry(null, stroke, tray);
            dc.Pop();

            // The arrow lands in the tray and springs back to its position in logo.ico.
            double landing = Smooth((time - .045) / .20);
            double offset = -17 + 24 * landing - 7 * Smooth((time - .245) / .15);
            dc.PushOpacity(Smooth((time - .045) / .14));
            dc.PushTransform(new TranslateTransform(0, offset));
            dc.DrawGeometry(null, stroke, arrow);
            dc.Pop();
            dc.Pop();
            if (dock > .55)
            {
                dc.PushOpacity(Smooth((dock - .55) / .4));
                dc.DrawImage(icon, bounds);
                dc.Pop();
            }
            dc.Pop();
            dc.Pop();
        }

        void DrawWaitIndicator(DrawingContext dc, double x, double y)
        {
            dc.PushOpacity(wait);
            dc.DrawText(status, new Point(x - status.Width / 2, y));
            for (int i = -1; i <= 1; i++)
            {
                double wave = (1 + Math.Cos(6 * time - i * .95)) / 2;
                dc.PushOpacity(.35 + .65 * wave);
                dc.DrawEllipse(highlight, null, new Point(x + 12 * i, y - 16 - 3 * wave), 2.6, 2.6);
                dc.Pop();
            }
            dc.Pop();
        }
    }
}
