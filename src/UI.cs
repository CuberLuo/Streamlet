using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Windows.Automation;
using Shape = System.Windows.Shapes.Path;
using Forms = System.Windows.Forms;

[assembly:AssemblyTitle("Streamlet 2.3")]
[assembly:AssemblyCompany("CuberLuo")]
[assembly:AssemblyCopyright("© CuberLuo")]
[assembly:AssemblyMetadata("Author", "CuberLuo")]
[assembly:AssemblyProduct("Streamlet")]
[assembly:AssemblyDescription("A native Windows video downloader powered by yt-dlp")]
[assembly:AssemblyVersion("2.3.0.0")]
[assembly:AssemblyFileVersion("2.3.0.0")]
namespace Streamlet
{
public partial class Shell : Window
{
    const string Ink = "#1C2943", Blue = "#375EF1", Muted = "#687790", Line = "#E1E7F0", Gray = "#F4F7FC",
                 Pale = "#E8EEFF", Green = "#058363", Red = "#D44850", White = "#FFFFFF", Clear = "Transparent";
    const string Download = "\uE896", Folder = "\uE8B7", Gear = "\uE713", Help = "\uE897", History = "\uE930",
                 Pause = "\uE769", Play = "\uE768", CloseX = "\uE711", Trash = "\uE74D", Check = "\uE73E",
                 Paste = "\uE77F", Link = "\uE71B", Tune = "\uE9E9", Alert = "\uE7BA", Copy = "\uE8C8",
                 Retry = "\uE72C", More = "\uE712";
    TextBlock headerTitle;
    static Thickness M(double x = 0, double y = 0, double r = 0, double b = 0)
    {
        return new Thickness(x, y, r, b);
    }
    static T Add<T>(Panel host, T item, int col = 0, int row = 0)
        where T : UIElement
    {
        if (col != 0)
            Grid.SetColumn(item, col);
        if (row != 0)
            Grid.SetRow(item, row);
        host.Children.Add(item);
        return item;
    }
    static Grid Col(params double[] sizes)
    {
        var g = new Grid();
        foreach (var size in sizes)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = size < 0 ? new GridLength(-size, GridUnitType.Star)
                                                                   : size == 0 ? GridLength.Auto
                                                                               : new GridLength(size) });
        return g;
    }
    static Grid Rows(params double[] sizes)
    {
        var g = new Grid();
        foreach (var size in sizes)
            g.RowDefinitions.Add(new RowDefinition { Height = size < 0    ? new GridLength(-size, GridUnitType.Star)
                                                              : size == 0 ? GridLength.Auto
                                                                          : new GridLength(size) });
        return g;
    }
    static StackPanel Stack(bool row = false)
    {
        return new StackPanel { Orientation = row ? Orientation.Horizontal : Orientation.Vertical };
    }
    static TextBlock T(string label, double size = 13, string color = Ink, bool bold = false)
    {
        return new TextBlock { Text = label,
                               FontSize = size,
                               Foreground = B(color),
                               FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               VerticalAlignment = VerticalAlignment.Center,
                               TextTrimming = TextTrimming.CharacterEllipsis };
    }
    static TextBlock Para(string s, double size = 13, string color = Muted)
    {
        var t = T(s, size, color);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = Math.Ceiling(size * 1.66);
        return t;
    }
    static TextBlock I(string code, double size = 16, string color = Muted)
    {
        var t = T(code, size, color);
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.TextAlignment = TextAlignment.Center;
        return t;
    }
    static Border Box(UIElement child, string fill = White, string stroke = null, double round = 10, double pad = 0)
    {
        return new Border { Child = child,
                            Background = B(fill),
                            CornerRadius = new CornerRadius(round),
                            Padding = new Thickness(pad),
                            BorderBrush = stroke == null ? null : B(stroke),
                            BorderThickness = new Thickness(stroke == null ? 0 : 1) };
    }
    static Button Btn(string title, Action action, string glyph = null, string style = "", string tip = null)
    {
        string fg = style == "main"     ? AlwaysWhite
                    : style == "link"   ? Blue
                    : style == "danger" ? Red
                    : style == "flat"   ? Muted
                                        : Ink;
        var h = Stack(true);
        if (glyph != null)
            Add(h, I(glyph, title == "" ? 16 : 15, fg)).Margin = M(0, 0, title == "" ? 0 : 7);
        if (title != "")
            Add(h, T(title, 13, fg, style == "main"));
        var btn = new Button { Content = h, HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = tip };
        if (style != "")
        {
            btn.Background = B(style == "main" ? Strong : Clear);
            btn.BorderThickness = new Thickness(0);
        }
        if (title == "")
        {
            btn.Width = 34;
            btn.Height = 34;
            btn.Padding = new Thickness(0);
        }
        else if (style == "flat" || style == "link" || style == "danger")
            btn.Padding = M(8, 0, 8);
        if (action != null)
            btn.Click += (s, e) => action();
        AutomationProperties.SetName(btn, title == "" ? tip ?? Locale.Text("common.action") : title);
        return btn;
    }
    static ComboBox Combo(string[] labels, int index, double width = Double.NaN)
    {
        return new ComboBox { ItemsSource = labels, SelectedIndex = Math.Max(0, index), Width = width, FontSize = 13 };
    }
    static CheckBox Tick(string text, bool value)
    {
        return new CheckBox { Content = T(text), IsChecked = value, VerticalAlignment = VerticalAlignment.Center,
                              Margin = M(0, 6, 18, 6) };
    }
    static ScrollViewer Scroll(UIElement item)
    {
        return new ScrollViewer { Content = item, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                  HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                                  PanningMode = PanningMode.VerticalOnly };
    }
    static Shape Vector(string data, string fill, string stroke = null, double thickness = 1.5)
    {
        return new Shape { Data = Geometry.Parse(data),
                           Fill = fill == null ? null : B(fill),
                           Stroke = stroke == null ? null : B(stroke),
                           StrokeThickness = thickness,
                           StrokeStartLineCap = PenLineCap.Round,
                           StrokeEndLineCap = PenLineCap.Round,
                           StrokeLineJoin = PenLineJoin.Round };
    }
    static FrameworkElement Art()
    {
        var c = new Canvas { Width = 178, Height = 112, HorizontalAlignment = HorizontalAlignment.Center };
        Add(c, Vector("M18,94 Q9,81 29,61 C50,37 59,10 94,14 C128,18 120,38 149,57 Q178,76 153,94 Z", "#F0F4FF"));
        Add(c, Vector("M14,95 H165 M5,95 H9 M169,95 H174", null, "#D5DFFF"));
        Add(c, Vector("M45,47 Q43,41 51,39 L118,27 Q126,26 127,33 L134,77 L51,83 Z", "#BFCFFF"));
        Add(c, Vector("M56,32 Q56,26 63,26 H129 Q137,26 137,34 V80 H56 Z", "#D8E2FF", "#BDCEFF"));
        var hero = Box(null, White, "#9EB4FC", 9);
        hero.Width = 89;
        hero.Height = 58;
        Canvas.SetLeft(hero, 43);
        Canvas.SetTop(hero, 37);
        Add(c, hero);
        var screen = Box(null, "#EAF0FF", null, 5);
        screen.Width = 74;
        screen.Height = 35;
        Canvas.SetLeft(screen, 50.5);
        Canvas.SetTop(screen, 44.5);
        Add(c, screen);
        Add(c, Vector("M81,55 Q81,52 84,54 L95,60 Q98,62 95,64 L84,70 Q81,72 81,69 Z", "#6C8DFC"));
        Add(c, Vector("M53,87 H110", null, "#D1DCFF", 3));
        Add(c, Vector("M53,87 H76", null, "#7295FF", 3));
        Add(c, Vector("M126,65 A18,18 0 1 1 125.99,65 Z", Blue, White, 2.4));
        Add(c, Vector("M126,75 V90 M119,83 L126,90 133,83", null, White, 2.5));
        Add(c, Vector("M33,22 V32 M28,27 H38 M150,39 V46 M146.5,42.5 H153.5", null, "#88A3FF", 2));
        Add(c, Vector("M23,62 a3,3 0 1 0 .01,0 M119,11 a2,2 0 1 0 .01,0", "#9AB4FF"));
        return c;
    }
    static string Duration(int seconds)
    {
        if (seconds <= 0)
            return "";
        return TimeSpan.FromSeconds(seconds).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
    }
    static string Bytes(long n)
    {
        if (n < 1024)
            return n + " B";
        if (n < 1048576)
            return (n / 1024d).ToString("0") + " KB";
        if (n < 1073741824)
            return (n / 1048576d).ToString("0.0") + " MB";
        return (n / 1073741824d).ToString("0.00") + " GB";
    }

    Grid root, main, overlay;
    Border notice;
    TextBlock noticeText;
    DispatcherTimer timeout;
    Button[] nav = new Button[5];
    TextBlock[] counts = new TextBlock[3];
    int page = -1;
    Library lib;
    Profile P
    {
        get {
            return lib.P;
        }
    }
    bool closing;
    Action dismiss;
    public Shell()
    {
        lib = LibraryStore.Read();
        Locale.Select(P.Language);
        P.Language = Locale.Code;
        Engine.Init();
        Skin();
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
        root = new Grid { Background = B(Stage) };
        Content = root;
        var layout = Add(root, Col(192, -1));
        var side = Rows(0, 0, -1, 0, 0);
        var rail = Add(layout, Box(side, "#F4F6FC", "#E7EBF3", 0));
        rail.BorderThickness = M(0, 0, 1);
        side.Margin = M(12, 15, 12, 14);
        var logo = Add(side, Stack(true));
        logo.Margin = M(8, 0, 0, 24);
        RenderOptions.SetBitmapScalingMode(
            Add(logo, new Image { Source = ico, Width = 37, Height = 37, Margin = M(0, 0, 11) }),
            BitmapScalingMode.HighQuality);
        var brand = Add(logo, Stack());
        brandTitle = Add(brand, T("", 19, Ink, true));
        brandTitle.Margin = M(0, -3);
        brandSubtitle = Add(brand, T("", 11.5, Muted, true));
        brandSubtitle.Margin = M(1, 0);
        var sections = Add(side, Stack(), 0, 1);
        var lower = Add(side, Stack(), 0, 3);
        Add(lower, Box(null, "#D4DEEF", null, 0)).Height = 1;
        lower.Children[0].SetValue(FrameworkElement.MarginProperty, M(8, 0, 8, 12));
        var labels = PageNames();
        string[] icons = { Download, "\uE73E", Alert, Gear, Help };
        for (int i = 0; i < 5; i++)
        {
            int ix = i;
            var row = Col(22, -1, 0);
            Add(row, I(icons[i], 17));
            Add(row, T(labels[i], 14, Muted), 1).Margin = M(10);
            if (i < 3)
                counts[i] = Add(row, T("", 12, Muted, true), 2);
            var b = Add(i < 3 ? sections : lower, Btn(labels[i], () => Navigate(ix), null, "flat"));
            b.Content = row;
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Height = 44;
            b.Padding = M(13, 0, 13);
            b.Margin = M(0, 0, 0, 5);
            nav[i] = b;
        }
        var top = Col(-1, 0, 0);
        var caption = Add(layout, Box(top, "#F4F6FC", "#E7EBF3", 0), 1);
        caption.VerticalAlignment = VerticalAlignment.Top;
        caption.Height = 58;
        caption.BorderThickness = M(0, 0, 0, 1);
        headerTitle = Add(top, T(Locale.Text("nav.downloads"), 19, Ink, true));
        headerTitle.Margin = M(24);
        var selector = Add(top, ThemeButtons(), 1);
        selector.Margin = M(0, 0, 18);
        WindowChrome.SetIsHitTestVisibleInChrome(selector, true);
        main = Add(layout, new Grid { Margin = M(22, 77, 22, 17) }, 1);
        var win = Add(top, Stack(true), 2);
        win.HorizontalAlignment = HorizontalAlignment.Right;
        win.VerticalAlignment = VerticalAlignment.Center;
        win.Margin = M(0, 0, 8);
        WindowChrome.SetIsHitTestVisibleInChrome(win, true);
        minimizeButton = Add(
            win, Btn("", () => WindowState = WindowState.Minimized, "\uE921", "flat", Locale.Text("window.minimize")));
        maximize = Add(win, Btn("",
                                () => WindowState =
                                    WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized,
                                "\uE922", "flat", Locale.Text("window.maximize")));
        closeButton = Add(win, Btn("", Close, "\uE8BB", "flat", Locale.Text("common.close")));
        foreach (Button b in win.Children)
        {
            b.Width = 44;
            b.Height = 30;
            ((TextBlock)((StackPanel)b.Content).Children[0]).FontSize = 11;
        }
        StateChanged += delegate
        {
            ((TextBlock)((StackPanel)maximize.Content).Children[0]).Text =
                WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        };
        overlay = Add(root, new Grid { Visibility = Visibility.Collapsed, Background = B("#570C1C3B") });
        noticeText = Para("", 13, AlwaysWhite);
        notice = Add(root, Box(noticeText, "#202F4C", null, 9));
        notice.Visibility = Visibility.Collapsed;
        notice.Padding = M(18, 11, 18, 11);
        notice.MaxWidth = 560;
        notice.HorizontalAlignment = HorizontalAlignment.Center;
        notice.VerticalAlignment = VerticalAlignment.Bottom;
        notice.Margin = M(0, 0, 0, 26);
        notice.IsHitTestVisible = false;
        timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.7) };
        timeout.Tick += delegate
        {
            notice.Visibility = Visibility.Collapsed;
            timeout.Stop();
        };

        Closing += OnClosing;
        TaskbarItemInfo = new TaskbarItemInfo();
        LocalizeFrame();
        Navigate(0);
        if (!Engine.Ready)
            Toast(Engine.InitIssue);
    }
    TextBlock brandTitle, brandSubtitle;
    Button minimizeButton, maximize, closeButton;
    string WindowTitle()
    {
        return "Streamlet   " + Engine.Release + "   ·   " + Engine.Edition;
    }
    static string[] PageNames()
    {
        return new[] { Locale.Text("nav.downloads"), Locale.Text("status.done"), Locale.Text("nav.issues"),
                       Locale.Text("nav.settings"), Locale.Text("nav.help") };
    }
    static void SetHint(Button button, string label)
    {
        button.ToolTip = label;
        AutomationPropertiesName(button, label);
    }
    void LocalizeFrame()
    {
        Title = WindowTitle();
        brandTitle.Text = Locale.Code == "en" ? "Streamlet" : "拾流";
        brandSubtitle.Text = Locale.Code == "en" ? "v" + Engine.Release : "Streamlet";
        var names = PageNames();
        for (int k = 0; k < nav.Length; k++)
        {
            ((TextBlock)((Grid)nav[k].Content).Children[1]).Text = names[k];
            AutomationPropertiesName(nav[k], names[k]);
        }
        SetHint(minimizeButton, Locale.Text("window.minimize"));
        SetHint(maximize, Locale.Text("window.maximize"));
        SetHint(closeButton, Locale.Text("common.close"));
        ReflectTheme();
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(Locale.Code);
        FontFamily = new FontFamily(Locale.Code == "zh-TW" ? "Segoe UI, Microsoft JhengHei UI, Microsoft JhengHei"
                                                           : "Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
    }
    void ApplyLanguage(string code)
    {
        Locale.Select(code);
        P.Language = Locale.Code;
        LocalizeFrame();
        Navigate(page);
    }
    void Toast(string message)
    {
        timeout.Stop();
        noticeText.Text = message;
        notice.Visibility = Visibility.Visible;
        timeout.Start();
    }
    void Save()
    {
        try
        {
            LibraryStore.Save(lib);
        }
        catch (Exception ex)
        {
            Toast(Locale.Text("settings.saveFailed") + ex.Message);
        }
    }
    void HideDialog()
    {
        if (dismiss != null)
        {
            var x = dismiss;
            dismiss = null;
            x();
        }
        overlay.Visibility = Visibility.Collapsed;
        overlay.Children.Clear();
        main.IsEnabled = true;
        ((UIElement)root.Children[0]).IsEnabled = true;
    }
    void Dialog(string title, UIElement content, Button action = null, Action onDismiss = null, string cancel = null,
                double width = 518)
    {
        HideDialog();
        dismiss = onDismiss;
        var body = Rows(0, -1, 0);
        var top = Add(body, Col(-1, 0));
        Add(top, T(title, 19, Ink, true));
        Add(top, Btn("", HideDialog, CloseX, "flat", Locale.Text("common.close")), 1);
        var scroll = Add(body, Scroll(content), 0, 1);
        scroll.Margin = M(0, 15, 0, 19);
        var footer = Add(body, Stack(true), 0, 2);
        footer.HorizontalAlignment = HorizontalAlignment.Right;
        Add(footer, Btn(cancel ?? Locale.Text("common.close"), HideDialog));
        if (action != null)
            Add(footer, action).Margin = M(10);
        var pop = Add(overlay, Box(body, White, null, 16, 24));
        pop.Width = Math.Min(width, ActualWidth > 0 ? ActualWidth - 60 : width);
        pop.MaxHeight = Math.Max(350, (ActualHeight > 0 ? ActualHeight : Height) - 80);
        pop.VerticalAlignment = VerticalAlignment.Center;
        ((UIElement)root.Children[0]).IsEnabled = false;
        overlay.Visibility = Visibility.Visible;
        overlay.Focusable = true;
        overlay.Focus();
    }
    void Navigate(int ix)
    {
        if (overlay.Visibility == Visibility.Visible)
            return;
        page = ix;
        headerTitle.Text = PageNames()[ix];
        main.Children.Clear();
        for (int k = 0; k < nav.Length; k++)
        {
            var b = nav[k];
            b.Background = B(k == ix ? "#E1E9FF" : Clear);
            foreach (TextBlock text in ((Grid)b.Content).Children)
            {
                text.Foreground = B(k == ix ? "#375B91" : "#576580");
                if (text.FontSize == 14)
                    text.FontWeight = k == ix ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
        if (ix < 3)
            ShowJobs();
        else if (ix == 3)
            ShowSettings();
        else
            ShowHelp();
        Refresh();
    }
    void OpenDir(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start("explorer.exe", "\"" + path + "\"");
        }
        catch (Exception e)
        {
            Toast(e.Message);
        }
    }
    void Pick()
    {
        using (var picker = new Forms.FolderBrowserDialog())
        {
            picker.Description = Locale.Text("files.chooseFolder");
            picker.SelectedPath = Directory.Exists(P.Folder) ? P.Folder : Path.GetDirectoryName(P.Folder);
            if (picker.ShowDialog() != Forms.DialogResult.OK)
                return;
            P.Folder = picker.SelectedPath;
            Save();
            UpdateFolder();
        }
    }
    void CopyText(string text)
    {
        try
        {
            Clipboard.SetText(text);
            Toast(Locale.Text("clipboard.copied"));
        }
        catch
        {
            Toast(Locale.Text("clipboard.unavailable"));
        }
    }
    void Launch(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Toast(ex.Message);
        }
    }
}

static class Program
{
    [STAThread]
    public static void Main()
    {
        bool first;
        using (var m = new Mutex(true, @"Local\Streamlet.Desktop.2.0", out first))
        {
            if (!first)
            {
                Locale.Select(Engine.ReadLanguage());
                MessageBox.Show(Locale.Text("window.alreadyRunning"), "Streamlet");
                return;
            }
            try
            {
                var app = new Application();
                app.Run(new Shell());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), Locale.Text("window.startupError"));
            }
        }
    }
}
}
