using System;
using System.Windows;

namespace Streamlet
{
    public partial class Shell
    {
        static string Friendly(string raw)
        {
            if (String.IsNullOrWhiteSpace(raw))
                return Locale.Text("error.general");
            string s = raw.ToLowerInvariant();
            if (s.Contains("404") || s.Contains("video is unavailable"))
                return Locale.Text("error.unavailable");
            if (s.Contains("unsupported url"))
                return Locale.Text("error.unsupported");
            if (s.Contains("sign in") || s.Contains("login") || s.Contains("authentication"))
                return Locale.Text("error.login");
            if (s.Contains("timed out") || s.Contains("connection") || s.Contains("name resolution") ||
                s.Contains("getaddrinfo"))
                return Locale.Text("error.network");
            if (s.Contains("requested format") || s.Contains("no video formats"))
                return Locale.Text("error.format");
            if (s.Contains("403"))
                return Locale.Text("error.forbidden");
            if (s.Contains("429"))
                return Locale.Text("error.busy");
            if (s.Contains("no space"))
                return Locale.Text("error.space");
            if (s.Contains("permission denied"))
                return Locale.Text("error.access");
            return raw.Replace("ERROR: ", "");
        }

        void Details(Media m)
        {
            var body = Stack();
            Add(body, Para(m.Title ?? m.Url, 16, Ink)).FontWeight = FontWeights.SemiBold;
            Add(body, Para(Preset(m) + "   ·   " + m.Created)).Margin = M(0, 6);
            if (!String.IsNullOrEmpty(m.Error))
                Add(body, Para(Friendly(m.Error), 13, Red)).Margin = M(0, 9);
            if (!String.IsNullOrEmpty(m.TransferNote))
                Add(body, Para(m.TransferNote, 12, Blue)).Margin = M(0, 9);
            Section(body, Locale.Text("detail.source"));
            var source = Col(-1, 0);
            Add(body, Box(source, Gray, null, 8));
            Add(source, ReadOnlyText(m.Url, 78)).Background = B(Clear);
            var copy = Add(source, Btn("", () => CopyText(m.Url), Copy, "link", Locale.Text("detail.copy")), 1);
            copy.Margin = M(0, 0, 3);
            copy.VerticalAlignment = VerticalAlignment.Center;
            copy.IsEnabled = !String.IsNullOrEmpty(m.Url);
            Section(body, Locale.Text("detail.destination"));
            Add(body, ReadOnlyText(m.File ?? m.Folder, 86));
            Section(body, Locale.Text("detail.log"));
            Add(body, ReadOnlyText(String.IsNullOrEmpty(m.Log) ? Locale.Text("detail.waiting") : m.Log.TrimEnd(), 160));
            if (!QueuePolicy.Occupied(m))
            {
                var remove = Add(body, Btn(Locale.Text("history.remove"), () => RemoveFromDetails(m), Trash, "danger"));
                remove.HorizontalAlignment = HorizontalAlignment.Left;
                remove.Margin = M(0, 8);
            }
            var locate = m.State == "done" ? Btn(Locale.Text("detail.locate"), () => Reveal(m), Folder, "main") : null;
            Dialog(Locale.Text("detail.title"), body, locate, width: 572, showDismissButton: false);
        }

        void RemoveFromDetails(Media m)
        {
            lib.Items.Remove(m);
            HideDialog();
            if (Save())
                Toast(Locale.Text("detail.removed"));
            Refresh();
        }
    }
}
