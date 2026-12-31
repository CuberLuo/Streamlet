using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Streamlet
{
    public partial class Shell
    {
        void WaitForStartup()
        {
            var timer = Stopwatch.StartNew();
            while (startupScene != null && timer.Elapsed < TimeSpan.FromSeconds(45))
            {
                TickUI();
                Thread.Sleep(10);
            }
            if (startupScene != null || !layout.IsEnabled || brandIcon.Opacity != 1 ||
                engineStartup != null || startupClock.IsRunning)
                throw new Exception("Startup did not restore the desktop");
            Console.WriteLine("PASS startup completed in {0} ms after Show", timer.ElapsedMilliseconds);
        }

        void CheckStartup()
        {
            if (!P.StartupAnimation || (startupScene != null) != MotionAllowed)
                throw new Exception("Startup animation preference or system policy");
            WaitForStartup();
            if (!MotionAllowed)
                return;

            var pending = new TaskCompletionSource<bool>();
            ShowStartup(pending.Task);
            var source = PresentationSource.FromVisual(this);
            RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Escape)
            {
                RoutedEvent = PreviewKeyDownEvent
            });
            if (!skipRequested || startupScene == null || layout.IsEnabled)
                throw new Exception("Escape must not enable an uninitialized engine");
            pending.SetResult(true);
            WaitForStartup();

            int original = root.Children.Count;
            ShowStartup(pending.Task);
            RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            {
                RoutedEvent = PreviewMouseDownEvent
            });
            if (startupScene != null || root.Children.Count != original || !layout.IsEnabled)
                throw new Exception("Click did not dismiss the startup visual");
            Console.WriteLine("PASS startup keyboard and pointer dismissal");
        }
    }
}
