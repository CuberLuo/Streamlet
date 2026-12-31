using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        void ShowInfo(WorkerEvent e, string url)
        {
            var body = Stack();
            Add(body, Para(e.title, 17, Ink)).FontWeight = FontWeights.SemiBold;
            Add(body, Para(String.Join("   ·   ",
                                       new[] { e.author, Duration(e.duration),
                                               e.height == 0 ? "" : Locale.Text("analyze.highest") + e.height + "p" }
                                           .Where(x => !String.IsNullOrEmpty(x)))))
                .Margin = M(0, 6);
            Section(body, Locale.Text("analyze.selection"), 20);
            var row = Add(body, Col(-1, 12, -1));
            var fmt = Add(row, Combo(labels, Array.IndexOf(modes, P.Mode)));
            var qual = Add(row, Combo(new string[0], 0), 2);
            var available = UpdateAnalysisQuality(qual, modes[fmt.SelectedIndex], e);
            fmt.SelectionChanged += delegate
            {
                available = UpdateAnalysisQuality(qual, modes[fmt.SelectedIndex], e);
            };
            if (e.heights != null && e.heights.Length > 0)
                Add(body,
                    Para(Locale.Text("analyze.available") + String.Join("   /   ", e.heights.Select(x => x + "p")),
                         12))
                    .Margin = M(0, 12);
            Add(body, Para(Locale.Text("analyze.saveTo") + P.Folder, 12)).Margin = M(0, 6);
            Dialog(Locale.Text("analyze.result"), body,
                   Btn(Locale.Text("form.download"),
                       () =>
                       {
                           var task = Create(url, e);
                           task.Mode = modes[fmt.SelectedIndex];
                           task.Quality = available[qual.SelectedIndex];
                           HideDialog();
                           Queue(new List<Media> { task });
                       },
                       Download, "main"),
                   null, Locale.Text("common.back"));
        }

        int[] UpdateAnalysisQuality(ComboBox qual, string mode, WorkerEvent e)
        {
            bool rate = mode == "MP3";
            var available = rate          ? rates
                            : Audio(mode) ? new[] { 0 }
                                          : new[] { 0 }.Concat(e.heights ?? new int[0]).ToArray();
            qual.ItemsSource = available
                                   .Select(x => rate          ? x + " kbps"
                                                : Audio(mode) ? Locale.Text("common.auto")
                                                : x == 0      ? Locale.Text("quality.best")
                                                              : x + "p")
                                   .ToArray();
            int ix = Array.IndexOf(available, P.Quality);
            if (!Audio(mode) && P.Quality > 0 && !Audio(P.Mode) && ix < 0)
                ix = Array.FindIndex(available, x => x > 0 && x <= P.Quality);
            qual.SelectedIndex = ix >= 0 ? ix : rate ? 2 : 0;
            qual.IsEnabled = available.Length > 1;
            return available;
        }
    }
}
