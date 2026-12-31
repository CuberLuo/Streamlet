using System;
using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        TextBox input;
        TextBlock dir;
        ComboBox mode, quality;
        Button options;
        string draft = "";
        bool folded;
        Border composer;
        Button foldButton;

        void BuildDownloadForm(Grid pageGrid, StackPanel titleRow)
        {
            var create = Stack();
            composer = Add(pageGrid, Box(create, White, Line, 12, 16), 0, 1);
            foldButton = Add(titleRow, Btn("", () => Fold(!folded), "\uE70E", "flat", Locale.Text("form.collapse")));
            Fold(folded);
            BuildLinkEditor(create);
            BuildFormatBar(create);
            BuildFolderPicker(create);
        }

        void BuildLinkEditor(StackPanel create)
        {
            var pasteZone = Col(0, -1, 0);
            var editor = Add(create, Box(pasteZone, "#F7F9FC", "#D8E0F1", 9));
            editor.Padding = M(12, 9, 8, 9);
            var chain = Add(pasteZone, I(Link, 17, "#8796B1"));
            chain.VerticalAlignment = VerticalAlignment.Top;
            chain.Margin = M(1, 8, 8);
            var layer = Add(pasteZone, new Grid(), 1);
            var hint = Add(layer, T(Locale.Text("form.placeholder"), 14, "#8491AA"));
            hint.VerticalAlignment = VerticalAlignment.Top;
            hint.Margin = M(3, 6);
            input =
                Add(layer, new TextBox { Height = 56, FontSize = 14, VerticalContentAlignment = VerticalAlignment.Top,
                                         VerticalScrollBarVisibility = ScrollBarVisibility.Auto, AcceptsReturn = true,
                                         TextWrapping = TextWrapping.Wrap, Text = draft, BorderThickness = M(),
                                         Background = B(Clear), Padding = M(0, 5, 2, 2) });
            AutomationPropertiesName(input, Locale.Text("form.url"));
            var tools = Add(pasteZone, Stack(true), 2);
            tools.VerticalAlignment = VerticalAlignment.Top;
            var clear = Add(tools, Btn("", () => input.Clear(), CloseX, "flat", Locale.Text("form.clear")));
            var paste = Add(tools, Btn(Locale.Text("form.paste"), PasteLinks, Paste, "link"));
            paste.Background = B("#EFF3FF");
            paste.Height = 32;
            Action changed = delegate
            {
                draft = input.Text;
                hint.Visibility = draft.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                clear.Visibility = draft.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            input.TextChanged += delegate
            {
                changed();
            };
            changed();
            input.GotKeyboardFocus += delegate
            {
                editor.BorderBrush = B("#6487F6");
            };
            input.LostKeyboardFocus += delegate
            {
                editor.BorderBrush = B("#D8E0F1");
            };
        }

        void PasteLinks()
        {
            try
            {
                var txt = Clipboard.GetText().Trim();
                if (txt.Length == 0)
                {
                    Toast(Locale.Text("clipboard.empty"));
                    return;
                }
                input.Text =
                    String.IsNullOrWhiteSpace(input.Text) ? txt : input.Text.TrimEnd() + Environment.NewLine + txt;
                input.CaretIndex = input.Text.Length;
                input.ScrollToEnd();
                input.Focus();
            }
            catch
            {
                Toast(Locale.Text("clipboard.readFailed"));
            }
        }

        void BuildFormatBar(StackPanel create)
        {
            var bar = Add(create, Col(0, 0, 0, -1, 0, 0));
            bar.Margin = M(0, 14);
            mode = Add(bar, Combo(labels, Array.IndexOf(modes, P.Mode), 148));
            mode.ToolTip = Locale.Text("form.format");
            quality = Add(bar, Combo(new string[0], 0, 124), 1);
            quality.Margin = M(10);
            quality.ToolTip = Locale.Text("form.quality");
            SetQuality();
            mode.SelectionChanged += delegate
            {
                P.Mode = modes[mode.SelectedIndex];
                P.Quality = 0;
                SetQuality();
                Save();
            };
            quality.SelectionChanged += delegate
            {
                if (quality.SelectedIndex >= 0)
                {
                    P.Quality = choices[quality.SelectedIndex];
                    Save();
                }
            };
            options =
                Add(bar, Btn(Locale.Text("options.title"), Options, Tune, "flat", Locale.Text("options.hint")), 2);
            options.Margin = M(7);
            ShowOptionState();
            Add(bar, Btn(Locale.Text("form.analyze"), Analyze, "\uE721"), 4).Height = 38;
            var go =
                Add(bar, Btn(Locale.Text("form.download"), Submit, Download, "main", Locale.Text("form.download")), 5);
            go.Height = 38;
            go.Margin = M(10);
            go.Padding = M(17, 0, 17);
        }

        void BuildFolderPicker(StackPanel create)
        {
            var location = Add(create, Col(0, 0, -1, 0));
            location.Margin = M(1, 12, 0, -5);
            Add(location, I(Folder, 15));
            Add(location, T(Locale.Text("form.location"), 12, Muted), 1).Margin = M(8, 0, 8);
            dir = Add(location, T("", 12, "#52617C"), 2);
            UpdateFolder();
            var edit = Add(location, Btn(Locale.Text("form.change"), Pick, null, "link"), 3);
            edit.Height = 28;
        }

        void UpdateFolder()
        {
            dir.Text = P.Folder;
            dir.ToolTip = P.Folder;
        }

        void Fold(bool hide)
        {
            folded = hide;
            if (page != 0 || composer == null)
                return;
            composer.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)((StackPanel)foldButton.Content).Children[0]).Text = folded ? "\uE70D" : "\uE70E";
            foldButton.ToolTip = folded ? Locale.Text("form.expand") : Locale.Text("form.collapseHint");
        }

        static void AutomationPropertiesName(UIElement e, string name)
        {
            System.Windows.Automation.AutomationProperties.SetName(e, name);
        }

        void ShowOptionState()
        {
            options.Background = B(P.Sub != 0 || P.Cover || P.Playlist ? Pale : Clear);
        }
    }
}
