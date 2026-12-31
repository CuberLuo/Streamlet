using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Streamlet
{
    public partial class Shell
    {
        Button themeToggle;
        TranslateTransform thumbPosition;
        Border thumbSurface, trackSurface;
        FrameworkElement sun, moon;
        AnimationClock sliderClock;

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
            if (animate)
                AnimateThemeToggle(start, end, oldMoon);
        }

        void AnimateThemeToggle(double start, double end, double oldMoon)
        {
            var slide = new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(300)) {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
            };
            sliderClock = slide.CreateClock(true) as AnimationClock;
            thumbPosition.ApplyAnimationClock(TranslateTransform.XProperty, sliderClock);
            var fade = TimeSpan.FromMilliseconds(200);
            moon.BeginAnimation(OpacityProperty,
                                new DoubleAnimation(oldMoon, moon.Opacity, fade) { FillBehavior = FillBehavior.Stop });
            sun.BeginAnimation(OpacityProperty, new DoubleAnimation(1 - oldMoon, sun.Opacity,
                                                                    fade) { FillBehavior = FillBehavior.Stop });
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
            Add(rays, Vector("M8,1 L8,2.5 M8,13.5 L8,15 M1,8 L2.5,8 M13.5,8 L15,8 M3,3 L4,4 M12,12 L13,13 M3,13 " +
                             "L4,12 M12,4 L13,3",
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
            SizeChanged += OnThemeRevealResize;
            return Box(themeToggle, Clear, null, 12);
        }
    }
}
