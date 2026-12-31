using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shell;

namespace Streamlet
{
    public partial class Shell
    {
        TextBox query;
        TextBlock queueTitle;
        Button groupAction, clearAction;
        StackPanel cards;
        Grid listArea;
        ScrollViewer scroll;
        int take = 40;
        readonly Dictionary<Media, Action> bindings = new Dictionary<Media, Action>();

        void ShowJobs()
        {
            take = 40;
            var pageGrid = Add(main, Rows(0, 0, 0, -1));
            var head = Add(pageGrid, Col(-1, 0));
            var titleRow = Add(head, Stack(true));
            var badge = Add(titleRow, Box(I(page == 0 ? Link : page == 1 ? Check : Alert, 16, Blue), Pale, null, 8));
            badge.Width = 30;
            badge.Height = 30;
            Add(titleRow, T(new[] {
                    Locale.Text("form.title"), Locale.Text("history.saved"), Locale.Text("issues.title")
                }[page], 16, Ink, true)).Margin = M(10);
            Add(head, Btn(Locale.Text("files.openFolder"), () => OpenDir(P.Folder), Folder), 1);
            head.Margin = M(0, 0, 0, 12);
            if (page == 0)
                BuildDownloadForm(pageGrid, titleRow);
            var toolsRow = Add(pageGrid, Col(-1, 0, 0, 0, 0), 0, 2);
            toolsRow.Margin = M(0, page == 0 ? 14 : 3, 0, 8);
            queueTitle = Add(toolsRow, T("", 16, Ink, true));
            query = Add(toolsRow,
                        new TextBox { Width = 170, Height = 34, Visibility = Visibility.Collapsed,
                                      ToolTip = Locale.Text("search.hint") },
                        1);
            query.TextChanged += delegate
            {
                take = 40;
                Refresh();
            };
            Add(toolsRow, Btn("", Find, "\uE721", "flat", Locale.Text("search.open")), 2);
            groupAction = Add(
                toolsRow,
                Btn(page == 0 ? Locale.Text("queue.pauseAll") : Locale.Text("queue.retryAll"), Group, null, "flat"), 3);
            clearAction = Add(toolsRow, Btn(Locale.Text("history.clear"), ClearHistory, Trash, "flat"), 4);
            listArea = Add(pageGrid, new Grid(), 0, 3);
            cards = Stack();
            scroll = Add(listArea, Scroll(cards));
        }

        void Find()
        {
            if (query.Visibility != Visibility.Visible)
            {
                query.Visibility = Visibility.Visible;
                query.Focus();
            }
            else
            {
                query.Clear();
                query.Visibility = Visibility.Collapsed;
            }
        }

        bool Match(Media m)
        {
            if (page == 1 && m.State != "done" || page == 2 && m.State != "fail" && m.State != "cancel")
                return false;
            return String.IsNullOrWhiteSpace(query.Text) ||
                   (m.Title + " " + m.Url + " " + m.Author)
                           .IndexOf(query.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void ClearHistory()
        {
            var toClear = lib.Items.Where(Match)
                              .Where(x => x.State == "done" || x.State == "fail" || x.State == "cancel")
                              .ToList();
            if (toClear.Count == 0)
                return;
            Dialog(Locale.Text("history.clear"), Para(Locale.Text("history.prompt", toClear.Count)),
                   Btn(Locale.Text("history.remove"),
                       () =>
                       {
                           foreach (var m in toClear)
                               lib.Items.Remove(m);
                           HideDialog();
                           Save();
                           Refresh();
                       },
                       null, "main"),
                   null, Locale.Text("common.cancel"));
        }

        void UpdateTaskbar()
        {
            var running = lib.Items.Where(x => x.State == "run").ToList();
            var bar = TaskbarItemInfo;
            if (running.Count == 0)
            {
                bar.ProgressState = lib.Items.Any(x => x.State == "pause") ? TaskbarItemProgressState.Paused
                                                                           : TaskbarItemProgressState.None;
                if (bar.ProgressState == TaskbarItemProgressState.Paused)
                    bar.ProgressValue =
                        Math.Max(.02, lib.Items.Where(x => x.State == "pause").Average(x => x.Percent) / 100);
                return;
            }
            bar.ProgressValue = Math.Min(1, running.Average(x => x.Percent) / 100);
            bar.ProgressState =
                bar.ProgressValue > 0 ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.Indeterminate;
        }

        void Refresh()
        {
            UpdateTaskbar();
            int done = lib.Items.Count(x => x.State == "done"),
                err = lib.Items.Count(x => x.State == "fail" || x.State == "cancel");
            int active = lib.Items.Count - done - err;
            int[] numbers = { active, done, err };
            for (int k = 0; k < 3; k++)
                counts[k].Text = numbers[k] == 0 ? "" : numbers[k].ToString();
            bindings.Clear();
            if (page >= 3)
                return;
            double offset = scroll.VerticalOffset;
            var subset = lib.Items.Where(Match).ToList();
            queueTitle.Text = (page == 0   ? Locale.Text("queue.title")
                               : page == 1 ? Locale.Text("history.title")
                                           : Locale.Text("issues.history")) +
                              "   " + subset.Count;
            groupAction.Visibility = page == 1 || numbers[page] == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (page == 0)
                groupAction.Content = T(lib.Items.Any(QueuePolicy.Occupied) ? Locale.Text("queue.pauseAll")
                                                                            : Locale.Text("queue.resumeAll"),
                                        13, Muted);
            clearAction.Visibility = page > 0 && subset.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            cards.Children.Clear();
            while (listArea.Children.Count > 1)
                listArea.Children.RemoveAt(1);
            if (subset.Count == 0)
            {
                var blank = Add(listArea, Stack());
                blank.VerticalAlignment = VerticalAlignment.Center;
                blank.HorizontalAlignment = HorizontalAlignment.Center;
                var art = Add(blank, Art());
                art.Margin = M(0, -8, 0, 9);
                bool searching = !String.IsNullOrEmpty(query.Text);
                Add(blank, T(searching ? Locale.Text("search.empty") : new[] {
                        Locale.Text("queue.empty"), Locale.Text("history.empty"), Locale.Text("issues.empty")
                    }[page], 16, Ink, true)).HorizontalAlignment = HorizontalAlignment.Center;
                var caption = Add(blank, T(searching ? Locale.Text("search.tryAgain") : new[] {
                                      Locale.Text("queue.hint"), Locale.Text("history.hint"), Locale.Text("issues.hint")
                                  }[page], 13, Muted));
                caption.HorizontalAlignment = HorizontalAlignment.Center;
                caption.Margin = M(0, 8, 0, 9);
            }
            else
            {
                foreach (var m in subset
                             .OrderBy(x => page == 0 && (x.State == "run" || x.State == "wait" || x.State == "pause")
                                               ? 0
                                               : 1)
                             .Take(take))
                    Card(m);
                if (subset.Count > take)
                    Add(cards, Btn(Locale.Text("queue.loadMore"),
                                   () =>
                                   {
                                       take += 40;
                                       Refresh();
                                   },
                                   null, "link"));
            }
            scroll.ScrollToVerticalOffset(offset);
        }
    }
}
