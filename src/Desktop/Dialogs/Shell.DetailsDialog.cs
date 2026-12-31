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
            Add(body, ReadOnlyText(m.Url, 78));
            Section(body, Locale.Text("detail.destination"));
            Add(body, ReadOnlyText(m.File ?? m.Folder, 86));
            Section(body, Locale.Text("detail.log"));
            Add(body, ReadOnlyText(String.IsNullOrEmpty(m.Log) ? Locale.Text("detail.waiting") : m.Log.TrimEnd(), 160));
            var line = Add(body, Stack(true));
            line.Margin = M(0, 12);
            Add(line, Btn(Locale.Text("detail.copy"), () => CopyText(m.Url), Copy, "link"));

            Add(line, Btn(Locale.Text("detail.refill"), () => RefillFromDetails(m), Link, "link",
                          Locale.Text("detail.refillHint")));
            if (!QueuePolicy.Occupied(m))
                Add(line, Btn(Locale.Text("history.remove"), () => RemoveFromDetails(m), Trash, "danger"));
            var locate = m.State == "done" ? Btn(Locale.Text("detail.locate"), () => Reveal(m), Folder, "main") : null;
            Dialog(Locale.Text("detail.title"), body, locate, null, Locale.Text("common.close"), 572);
        }

        void RefillFromDetails(Media m)
        {
            HideDialog();
            draft = m.Url ?? "";
            Navigate(0);
            Fold(false);
            input.Focus();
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
