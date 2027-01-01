using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Streamlet
{
    public partial class Shell
    {
        StartupScene startupScene;
        Task engineStartup;
        readonly Stopwatch startupClock = new Stopwatch();
        double departure;
        bool skipRequested;

        void ShowStartup(Task initialization)
        {
            skipRequested = false;
            departure = Double.PositiveInfinity;
            engineStartup = initialization;
            bool english = Locale.Code == "en";
            string title = english ? brandName.Text : brandTitle.Text;
            string subtitle = english ? brandVersion.Text : brandName.Text;
            startupScene = Add(root, new StartupScene(Icon, FontFamily, title, subtitle, B(Stage), B(Ink), B(Muted),
                                                      ThemeColor(Blue)));
            layout.IsEnabled = false;
            brandIcon.Opacity = 0;
            if (IsLoaded)
                StartClock();
            else
                Loaded += BeginStartup;
            Closed += StopStartup;
            PreviewMouseDown += SkipOnClick;
            PreviewKeyDown += SkipOnEscape;
        }

        void BeginStartup(object sender, RoutedEventArgs args)
        {
            Loaded -= BeginStartup;
            StartClock();
        }

        void StartClock()
        {
            startupClock.Restart();
            CompositionTarget.Rendering += AdvanceStartup;
        }

        void AdvanceStartup(object sender, EventArgs args)
        {
            if (startupScene == null)
                return;
            double elapsed = startupClock.Elapsed.TotalSeconds;
            if (engineStartup.IsCompleted)
            {
                if (skipRequested || !MotionAllowed || WindowState == WindowState.Minimized)
                {
                    FinishStartup();
                    return;
                }
                if (elapsed >= StartupScene.IntroSeconds && Double.IsInfinity(departure))
                {
                    departure = elapsed;
                    layout.IsEnabled = true;
                }
            }

            double progress = Math.Max(0, (elapsed - departure) / StartupScene.DockSeconds);
            if (progress >= 1)
                FinishStartup();
            else
                RenderStartup(skipRequested ? 1.1 : elapsed, progress);
        }

        void RenderStartup(double elapsed, double progress)
        {
            var anchor = brandIcon.TranslatePoint(new Point(), root);
            startupScene.SetFrame(elapsed, progress, new Rect(anchor, brandIcon.RenderSize));
        }

        void SkipOnClick(object sender, MouseButtonEventArgs args)
        {
            if (args.ChangedButton == MouseButton.Left)
            {
                args.Handled = true;
                SkipStartup();
            }
        }

        void SkipOnEscape(object sender, KeyEventArgs args)
        {
            if (args.Key == Key.Escape)
            {
                args.Handled = true;
                SkipStartup();
            }
        }

        void SkipStartup()
        {
            skipRequested = true;
            if (engineStartup.IsCompleted)
                FinishStartup();
        }

        void FinishStartup()
        {
            RemoveStartup();
            if (!Engine.Ready)
                Toast(Engine.InitIssue);
        }

        void StopStartup(object sender, EventArgs args)
        {
            RemoveStartup();
        }

        void RemoveStartup()
        {
            Loaded -= BeginStartup;
            Closed -= StopStartup;
            PreviewMouseDown -= SkipOnClick;
            PreviewKeyDown -= SkipOnEscape;
            CompositionTarget.Rendering -= AdvanceStartup;
            startupClock.Stop();
            root.Children.Remove(startupScene);
            startupScene = null;
            engineStartup = null;
            layout.IsEnabled = true;
            brandIcon.Opacity = 1;
        }
    }
}
