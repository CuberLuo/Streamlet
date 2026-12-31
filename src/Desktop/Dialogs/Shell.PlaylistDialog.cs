using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        void ListResult(WorkerEvent e)
        {
            var body = Stack();
            var choose = new List<CheckBox>();
            var toolbar = Add(body, Stack(true));
            var selected = T(Locale.Text("playlist.count", 0, e.items.Length), 13, Blue, true);
            RoutedEventHandler refresh = delegate
            {
                selected.Text = Locale.Text("playlist.count", choose.Count(x => x.IsChecked == true), choose.Count);
            };
            Add(toolbar, selected).Margin = M(0, 0, 18);
            Add(toolbar, Btn(Locale.Text("playlist.all"), () => choose.ForEach(c => c.IsChecked = true), null, "link"));
            Add(toolbar,
                Btn(Locale.Text("playlist.none"), () => choose.ForEach(c => c.IsChecked = false), null, "flat"));
            if (e.more)
                Add(body, Para(Locale.Text("playlist.truncated")));
            foreach (var item in e.items)
            {
                var cb = Add(body, Tick(item.title ?? item.url, false));
                cb.ToolTip = item.url;
                ((TextBlock)cb.Content).MaxWidth = 430;
                cb.Checked += refresh;
                cb.Unchecked += refresh;
                choose.Add(cb);
            }
            Dialog(Locale.Text("playlist.title"), body,
                   Btn(Locale.Text("playlist.download"), () => QueuePlaylist(e, choose), Download, "main"), null,
                   Locale.Text("common.cancel"), 570);
        }

        void QueuePlaylist(WorkerEvent playlist, IList<CheckBox> choices)
        {
            var jobs = playlist.items.Where((item, i) => choices[i].IsChecked == true)
                           .Select(item => Create(item.url, item))
                           .ToList();
            if (jobs.Count == 0)
            {
                Toast(Locale.Text("playlist.empty"));
                return;
            }
            HideDialog();
            Queue(jobs);
        }
    }
}
