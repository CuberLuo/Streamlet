using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Streamlet
{
public partial class Shell
{
    const string Stage = "#F5F7FB", Strong = "#3167EC", AlwaysWhite = "#FFFEFF";
    static bool dark = true;
    static readonly Dictionary<string, SolidColorBrush> paint = new Dictionary<string, SolidColorBrush>();
    static readonly Dictionary<string, string> night =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { Ink, "#F2F4FA" },       { Muted, "#A4AFC5" },     { White, "#242833" },     { Blue, "#82ACFF" },
            { Strong, "#427DF1" },    { Line, "#343A49" },      { Gray, "#1E222C" },      { Stage, "#191C24" },
            { Green, "#62DABB" },     { Red, "#FF858A" },       { Pale, "#2D4060" },      { "#F4F6FC", "#222630" },
            { "#E7EBF3", "#303542" }, { "#E1E9FF", "#2D4876" }, { "#576580", "#C0CADE" }, { "#35415A", "#DAE1F1" },
            { "#DDE3ED", "#3C4557" }, { "#DBE1EB", "#404958" }, { "#F5F8FF", "#252934" }, { "#DFE6F7", "#333946" },
            { "#D8E0F1", "#3D4659" }, { "#EFF3FF", "#2D4162" }, { "#8796B1", "#8999B6" }, { "#8491AA", "#919EB7" },
            { "#52617C", "#B5BFD2" }, { "#52617B", "#C1CCDF" }, { "#687693", "#A5B6CD" }, { "#273552", "#E3E9F7" },
            { "#ECF1FF", "#304878" }, { "#345AF6", "#9CBFFF" }, { "#E3EBFF", "#36435B" }, { "#DBE2F0", "#404B60" },
            { "#DCE3EF", "#404858" }, { "#BAC5D9", "#58647A" }, { "#E9EEFB", "#394254" }, { "#570C1C3B", "#99090B12" },
            { "#202F4C", "#3D4B64" }, { "#EAF0FF", "#313C53" }, { "#D8E2FF", "#3A5079" }, { "#BFCFFF", "#34456A" },
            { "#D1DCFF", "#4B5D81" }, { "#BDCEFF", "#486DA7" }, { "#9EB4FC", "#557CC4" }, { "#D5DFFF", "#3C5071" },
            { "#F0F4FF", "#212A3B" }, { "#EDF2FD", "#1D212B" }, { "#B3C1DA", "#52647E" }, { "#95ABCD", "#7185A3" },
            { "#EBF8F4", "#1E3939" }, { "#D4DEEF", "#393F50" }, { "#91A2BA", "#8998B5" }, { "#F1F5FF", "#2B3C5F" },
            { "#F7F9FC", "#202430" }, { "#FAFBFF", "#202530" }, { "#E6EDFA", "#3F4B60" }, { "#D2DFF9", "#415274" },
            { "#E9EBF2", "#383F4D" }, { "#5575EE", "#779EFF" }, { "#375B91", "#A4C1FB" }, { "#A6B5CC", "#536279" },
            { "#52688B", "#AEBCD4" }
        };
    static string Tone(string input)
    {
        string output;
        if (dark && night.TryGetValue(input, out output))
            return output;
        return input;
    }
    static Brush B(string key)
    {
        SolidColorBrush brush;
        if (!paint.TryGetValue(key, out brush))
        {
            brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Tone(key)));
            paint.Add(key, brush);
        }
        return brush;
    }
    readonly Dictionary<bool, ResourceDictionary> styles = new Dictionary<bool, ResourceDictionary>();
    void Skin()
    {
        dark = P.Dark;
        foreach (var kv in paint)
            if (!kv.Value.IsFrozen)
                kv.Value.Color = (Color)ColorConverter.ConvertFromString(Tone(kv.Key));
        if (!styles.ContainsKey(dark))
        {
            using (var sr = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")))
            {
                var xml = sr.ReadToEnd()
                              .Replace("Background=\"White\"", "Background=\"#FFFFFF\"")
                              .Replace("Value=\"White\"", "Value=\"#FFFFFF\"");
                xml = Regex.Replace(xml, @"#[0-9a-fA-F]{6}\b", m => Tone(m.Value));
                styles[dark] = (ResourceDictionary)XamlReader.Parse(xml);
            }
        }
        Resources = styles[dark];
    }
    Button themeToggle;
    TranslateTransform thumbPosition;
    Border thumbSurface, trackSurface;
    FrameworkElement sun, moon;
    Image previousTheme;
    AnimationClock revealClock, sliderClock;
    bool CanAnimate
    {
        get {
            return P.Motion && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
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
        transition.KeyFrames.Add(new SplineDoubleKeyFrame(radius, KeyTime.FromPercent(1), new KeySpline(.42, 0, 1, 1)));
        transition.Completed += delegate
        {
            if (previousTheme == photo)
                ClearReveal();
        };
        revealClock = transition.CreateClock(true) as AnimationClock;
        aperture.ApplyAnimationClock(EllipseGeometry.RadiusXProperty, revealClock);
        aperture.ApplyAnimationClock(EllipseGeometry.RadiusYProperty, revealClock);
    }
    void Switch(bool toDark, bool animated = false)
    {
        if (P.Dark == toDark || overlay.Visibility == Visibility.Visible)
            return;
        bool motion = animated && CanAnimate;
        Image photo = null;
        if (motion)
        {
            try
            {
                photo = CaptureTheme();
            }
            catch (Exception)
            {
                photo = null;
            }
        }
        ClearReveal();
        P.Dark = toDark;
        Skin();
        ReflectTheme(motion);
        if (photo != null)
            RevealTheme(photo);
        Save();
    }
    void ReflectTheme(bool animate = false)
    {
        double start = thumbPosition.X, end = P.Dark ? 26 : 0;
        double oldMoon = moon.Opacity;
        if (sliderClock != null)
        {
            sliderClock.Controller.Remove();
            sliderClock = null;
        }
        thumbPosition.BeginAnimation(TranslateTransform.XProperty, null);
        thumbPosition.X = end;
        sun.BeginAnimation(OpacityProperty, null);
        moon.BeginAnimation(OpacityProperty, null);
        sun.Opacity = P.Dark ? 0 : 1;
        moon.Opacity = 1 - sun.Opacity;
        trackSurface.Background = B(P.Dark ? "#343D50" : "#DCE5F4");
        trackSurface.BorderBrush = B(P.Dark ? "#52627E" : "#CCD7E7");
        thumbSurface.Background = B(P.Dark ? "#141922" : AlwaysWhite);
        themeToggle.ToolTip = P.Dark ? Locale.Text("theme.light") : Locale.Text("theme.dark");
        AutomationPropertiesName(themeToggle, (string)themeToggle.ToolTip);
        if (!animate)
            return;
        var slide = new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(300)) {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        };
        sliderClock = slide.CreateClock(true) as AnimationClock;
        thumbPosition.ApplyAnimationClock(TranslateTransform.XProperty, sliderClock);
        moon.BeginAnimation(OpacityProperty,
                            new DoubleAnimation(oldMoon, moon.Opacity,
                                                TimeSpan.FromMilliseconds(200)) { FillBehavior = FillBehavior.Stop });
        sun.BeginAnimation(OpacityProperty,
                           new DoubleAnimation(1 - oldMoon, sun.Opacity,
                                               TimeSpan.FromMilliseconds(200)) { FillBehavior = FillBehavior.Stop });
    }
    Border ThemeButtons()
    {
        themeToggle = Btn("", () => Switch(!P.Dark, true), null, "flat", Locale.Text("theme.toggle"));
        themeToggle.Width = 56;
        themeToggle.Height = 34;
        themeToggle.Padding = M();
        var track = new Grid { Width = 50, Height = 24 };
        trackSurface = Box(track, Clear, Line, 14);
        var glyphs = new Grid();
        var rays = Add(glyphs, new Grid { Width = 16, Height = 16 });
        Add(rays, new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = B("#EF981D") });
        Add(rays,
            Vector(
                "M8,1 L8,2.5 M8,13.5 L8,15 M1,8 L2.5,8 M13.5,8 L15,8 M3,3 L4,4 M12,12 L13,13 M3,13 L4,12 M12,4 L13,3",
                null, "#D88117", 1.4));
        sun = rays;
        var crescent = Vector("M8.8,1.3 A6.65,6.65 0 1 0 14.7,9.4 A5.92,5.92 0 0 1 8.8,1.3 Z", "#DCE9FF");
        crescent.Width = 16;
        crescent.Height = 16;
        moon = Add(glyphs, crescent);
        thumbPosition = new TranslateTransform();
        thumbSurface = Add(track, Box(glyphs, White, null, 10));
        thumbSurface.Width = 20;
        thumbSurface.Height = 20;
        thumbSurface.HorizontalAlignment = HorizontalAlignment.Left;
        thumbSurface.Margin = M(2);
        thumbSurface.RenderTransform = thumbPosition;
        themeToggle.Content = trackSurface;
        ReflectTheme();
        SizeChanged += delegate
        {
            if (previousTheme != null)
                ClearReveal();
        };
        return Box(themeToggle, Clear, null, 12);
    }
}
}
