using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace Streamlet
{
    public partial class Shell
    {
        Runner probe;

        List<string> Links()
        {
            string errorKey;
            var links = LinkParser.Parse(draft, out errorKey);
            if (errorKey != null)
            {
                Toast(Locale.Text(errorKey));
                if (errorKey == "input.missing" || errorKey == "input.invalid")
                    input.Focus();
            }
            return links;
        }

        Media Create(string link, MediaSummary row = null)
        {
            return DownloadQueue.Create(P, link, row);
        }

        void Submit()
        {
            if (folded)
                Fold(false);
            var links = Links();
            if (links == null)
                return;
            if (P.Playlist)
            {
                if (links.Count != 1)
                {
                    Toast(Locale.Text("input.playlist"));
                    return;
                }
                Analyze();
                return;
            }
            Queue(links.Select(x => Create(x)).ToList());
        }

        void Queue(List<Media> jobs)
        {
            if (!Engine.Ready)
            {
                Toast(Engine.InitIssue);
                return;
            }
            int existing;
            int n = DownloadQueue.Add(lib.Items, jobs, File.Exists, out existing);
            if (n == 0)
            {
                Toast(existing > 0 ? Locale.Text("queue.exists") : Locale.Text("queue.duplicate"));
                return;
            }
            input.Clear();
            query.Clear();
            scroll.ScrollToTop();
            Toast(Locale.Text("queue.added", n) + (jobs.Count > n ? Locale.Text("queue.skipped") : ""));
            Pump();
        }

        bool Pump()
        {
            if (closing)
                return false;
            foreach (var m in QueuePolicy.Next(lib.Items, P.Parallel))
                Start(m);
            bool saved = Save();
            Refresh();
            return saved;
        }

        void Stop(Media m, string state)
        {
            sessions.Stop(m);
            m.State = state;
            m.Note(state == "pause" ? Locale.Text("status.paused") : Locale.Text("status.canceled"));
        }

        void StopAndPump(Media m, string state)
        {
            Stop(m, state);
            Pump();
        }

        void Resume(Media m)
        {
            if (!DownloadQueue.TryResume(lib.Items, m))
            {
                Toast(Locale.Text("queue.alreadyRunning"));
                return;
            }
            m.Error = null;
            Pump();
        }

        void PauseAll()
        {
            foreach (var m in lib.Items.Where(QueuePolicy.Occupied))
                Stop(m, "pause");
        }

        void Group()
        {
            if (page == 0 && lib.Items.Any(QueuePolicy.Occupied))
                PauseAll();
            else
                DownloadQueue.ResumeAll(lib.Items, page != 0);
            if (page == 2)
                Navigate(0);
            Pump();
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            closing = true;
            if (probe != null)
                probe.Stop();
            PauseAll();
            Save();
        }
    }
}
