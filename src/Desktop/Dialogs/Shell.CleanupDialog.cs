using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        bool BusyFolder(string folder)
        {
            return lib.Items.Any(m => QueuePolicy.Occupied(m) &&
                                      String.Equals(TemporaryFiles.NormalizeDirectory(m.Folder), folder,
                                                    StringComparison.OrdinalIgnoreCase));
        }

        void ShowCleanup()
        {
            try
            {
                string folder = TemporaryFiles.NormalizeDirectory(P.Folder);
                if (BusyFolder(folder))
                {
                    Toast(Locale.Text("storage.busy"));
                    return;
                }
                if (!TemporaryFiles.IsLocalFixed(folder))
                {
                    Toast(Locale.Text("storage.local"));
                    return;
                }
                ReviewScraps(folder, TemporaryFiles.Scan(folder));
            }
            catch (Exception e)
            {
                Toast(Locale.Text("storage.readFailed") + e.Message);
            }
        }

        void ReviewScraps(string folder, List<Scrap> items)
        {
            var view = Stack();
            Add(view, Para(folder, 12, Blue));
            if (items.Count == 0)
            {
                Add(view, Para(Locale.Text("storage.empty"))).Margin = M(0, 15);
                Dialog(Locale.Text("storage.cleanup"), view);
                return;
            }

            Add(view, Para(Locale.Text("storage.review"), 13)).Margin = M(0, 8, 0, 12);
            var picked = new List<Scrap>();
            var counter = Add(view, T("", 13, Ink, true));
            counter.Margin = M(0, 0, 0, 10);
            var confirm = Btn(Locale.Text("storage.recycle"), () => ConfirmCleanup(folder, picked), Trash, "main");
            Action update = () =>
            {
                confirm.IsEnabled = picked.Count > 0;
                counter.Text = Locale.Text("storage.count", picked.Count, items.Count, Bytes(picked.Sum(x => x.Size)));
            };
            foreach (var item in items)
            {
                var row = Add(view, Col(-1, 0));
                row.Margin = M(0, 2, 8, 2);
                var box =
                    Add(row, Tick((item.Directory ? Locale.Text("storage.segments") : Locale.Text("storage.partial")) +
                                      System.IO.Path.GetFileName(item.Path),
                                  false));
                ((TextBlock)box.Content).MaxWidth = 395;
                box.ToolTip = item.Path;
                Add(row, T(Bytes(item.Size), 12, Muted), 1);
                box.Checked += delegate
                {
                    picked.Add(item);
                    update();
                };
                box.Unchecked += delegate
                {
                    picked.Remove(item);
                    update();
                };
            }
            update();
            Dialog(Locale.Text("storage.cleanup"), view, confirm, null, Locale.Text("common.cancel"), 590);
        }

        void ConfirmCleanup(string folder, List<Scrap> picked)
        {
            if (picked.Count == 0)
                return;
            var prompt = Stack();
            Add(prompt, Para(Locale.Text("storage.confirm", picked.Count, Bytes(picked.Sum(x => x.Size))), 14, Ink));
            Add(prompt, ReadOnlyText(String.Join("\n", picked.Select(x => x.Path)), 170)).Margin = M(0, 12);
            Dialog(Locale.Text("storage.title"), prompt,
                   Btn(Locale.Text("storage.commit"), () => RecycleScraps(folder, picked), null, "main"), null,
                   Locale.Text("common.cancel"), 554);
        }

        void RecycleScraps(string folder, List<Scrap> selected)
        {
            int removed;
            try
            {
                removed = TemporaryFiles.Recycle(folder, selected, () => BusyFolder(folder));
            }
            catch (Exception e)
            {
                HideDialog();
                Toast(Locale.Text("storage.recycleError") + e.Message);
                return;
            }
            HideDialog();
            Toast(Locale.Text("storage.recycled", removed) +
                  (removed < selected.Count ? Locale.Text("storage.skipped") : ""));
        }
    }
}
