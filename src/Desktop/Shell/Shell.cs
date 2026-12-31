using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace Streamlet
{
    public partial class Shell : Window
    {
        Grid root, layout, main;
        Library lib;
        bool closing;

        Profile P
        {
            get {
                return lib.P;
            }
        }

        public Shell()
        {
            lib = LibraryStore.Read();
            Locale.Select(P.Language);
            P.Language = Locale.Code;
            // Tool extraction can take several seconds on the first Full launch.
            Task startup = null;
            if (P.StartupAnimation && MotionAllowed)
                startup = Task.Run((Action)Engine.Init);
            else
                Engine.Init();
            Skin();
            ConfigureWindow();

            root = new Grid { Background = B(Stage) };
            Content = root;
            layout = Add(root, Col(192, -1));
            BuildNavigation();
            BuildCaption();
            main = Add(layout, new Grid { Margin = M(22, 77, 22, 17) }, 1);
            BuildOverlays();

            Closing += OnClosing;
            TaskbarItemInfo = new TaskbarItemInfo();
            LocalizeFrame();
            Navigate(0);
            if (startup != null)
                ShowStartup(startup);
            else if (!Engine.Ready)
                Toast(Engine.InitIssue);
        }

        void ConfigureWindow()
        {
            Title = WindowTitle();
            Background = B(Stage);
            Foreground = B(Ink);
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
            FontSize = 13;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = Math.Min(1070, SystemParameters.WorkArea.Width - 20);
            Height = Math.Min(752, SystemParameters.WorkArea.Height - 16);
            MinWidth = Math.Min(935, Width);
            MinHeight = Math.Min(628, Height);
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(
                this, new WindowChrome { CaptionHeight = 52, ResizeBorderThickness = new Thickness(6),
                                         GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0),
                                         UseAeroCaptionButtons = false });
            var ico = BitmapDecoder
                          .Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico"),
                                  BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
                          .Frames.OrderByDescending(x => x.PixelWidth)
                          .First();
            Icon = ico;
        }

        bool Save()
        {
            try
            {
                LibraryStore.Save(lib);
                return true;
            }
            catch (Exception ex)
            {
                Toast(Locale.Text("settings.saveFailed") + ex.Message);
                return false;
            }
        }
    }
}
