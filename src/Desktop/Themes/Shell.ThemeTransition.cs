using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Streamlet
{
    public partial class Shell
    {
        Image previousTheme;
        AnimationClock revealClock;

        static bool MotionAllowed
        {
            get { return SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast; }
        }

        bool CanAnimate
        {
            get {
                return P.Motion && MotionAllowed;
            }
        }

        void Switch(bool toDark, bool animated = false)
        {
            if (P.Dark == toDark || overlay.Visibility == Visibility.Visible)
                return;

            bool motion = animated && CanAnimate;
            Image photo = motion ? TryCaptureTheme() : null;
            ClearReveal();
            P.Dark = toDark;
            Skin();
            ReflectTheme(motion);
            if (photo != null)
                RevealTheme(photo);
            Save();
        }

        Image TryCaptureTheme()
        {
            try
            {
                return CaptureTheme();
            }
            catch (Exception)
            {
                // A failed snapshot should only skip the circular reveal.
                return null;
            }
        }

        // A single immutable image retains the old palette. An expanding circular
        // opening reveals the actual, still-interactive window, including live progress.
        Image CaptureTheme()
        {
            if (!IsLoaded || !IsVisible || root.ActualWidth < 1 || root.ActualHeight < 1)
                return null;
            double w = root.ActualWidth, h = root.ActualHeight;
            var source = PresentationSource.FromVisual(root);
            double scale = source == null ? 1 : source.CompositionTarget.TransformToDevice.M11;
            scale = Math.Min(scale, Math.Sqrt(6000000.0 / (w * h)));
            var pixels = new RenderTargetBitmap((int)Math.Ceiling(w * scale), (int)Math.Ceiling(h * scale), 96 * scale,
                                                96 * scale, PixelFormats.Pbgra32);
            pixels.Render(root);
            pixels.Freeze();
            return new Image { Source = pixels, Stretch = Stretch.Fill, IsHitTestVisible = false, Focusable = false,
                               SnapsToDevicePixels = true };
        }

        void ClearReveal()
        {
            var old = previousTheme;
            previousTheme = null;
            if (revealClock != null)
            {
                revealClock.Controller.Remove();
                revealClock = null;
            }
            if (old != null)
            {
                root.Children.Remove(old);
                old.Clip = null;
                old.Source = null;
            }
        }

        void RevealTheme(Image photo)
        {
            double w = root.ActualWidth, h = root.ActualHeight;
            var point =
                themeToggle.TranslatePoint(new Point(themeToggle.ActualWidth / 2, themeToggle.ActualHeight / 2), root);
            double dx = Math.Max(point.X, w - point.X), dy = Math.Max(point.Y, h - point.Y);
            double radius = Math.Sqrt(dx * dx + dy * dy) + 4;
            var mask = new GeometryGroup { FillRule = FillRule.EvenOdd };
            mask.Children.Add(new RectangleGeometry(new Rect(-1, -1, w + 2, h + 2)));
            var aperture = new EllipseGeometry(point, 0, 0);
            mask.Children.Add(aperture);
            photo.Clip = mask;
            previousTheme = Add(root, photo);
            var transition = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(500) };
            transition.KeyFrames.Add(
                new SplineDoubleKeyFrame(radius, KeyTime.FromPercent(1), new KeySpline(.42, 0, 1, 1)));
            transition.Completed += delegate
            {
                if (previousTheme == photo)
                    ClearReveal();
            };
            revealClock = transition.CreateClock(true) as AnimationClock;
            aperture.ApplyAnimationClock(EllipseGeometry.RadiusXProperty, revealClock);
            aperture.ApplyAnimationClock(EllipseGeometry.RadiusYProperty, revealClock);
        }

        void OnThemeRevealResize(object sender, SizeChangedEventArgs e)
        {
            if (previousTheme != null)
                ClearReveal();
        }
    }
}
