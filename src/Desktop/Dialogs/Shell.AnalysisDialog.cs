using System;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        void Analyze()
        {
            var links = Links();
            if (links == null)
                return;
            if (links.Count != 1)
            {
                Toast(Locale.Text("analyze.single"));
                return;
            }
            var m = Create(links[0]);
            var wait = Stack();
            Add(wait, T(P.Playlist ? Locale.Text("analyze.playlist") : Locale.Text("analyze.video"), 14));
            Add(wait, new ProgressBar { Height = 4, Margin = M(0, 16, 0, 5), IsIndeterminate = true,
                                        Foreground = B(Blue), BorderThickness = M() });

            var runner = new Runner();
            Dialog(Locale.Text("form.analyze"), wait, null, () => CancelAnalysis(runner),
                   Locale.Text("analyze.cancel"));
            probe = runner;
            WorkerEvent result = null;
            string warning = null;
            runner.Start(m, P, true,
                         e =>
                         {
                             if (e.kind == "error" || e.kind == "warn")
                                 warning = e.text;
                             if (e.kind == "meta" || e.kind == "list")
                                 result = e;
                         },
                         (code, error) => FinishAnalysis(runner, m.Url, result, code,
                                                         String.IsNullOrEmpty(warning) ? error : warning));
        }

        void CancelAnalysis(Runner runner)
        {
            if (probe != runner)
                return;
            runner.Stop();
            probe = null;
        }

        void FinishAnalysis(Runner runner, string url, WorkerEvent result, int code, string error)
        {
            if (probe != runner || closing)
                return;
            probe = null;
            HideDialog();
            if (code != 0 || result == null)
                ShowAnalysisError(error);
            else if (result.kind == "list")
                ListResult(result);
            else
                ShowInfo(result, url);
        }

        void ShowAnalysisError(string raw)
        {
            var body = Stack();
            Add(body, Para(Friendly(raw), 14, Red));
            if (!String.IsNullOrEmpty(raw))
                Add(body, ReadOnlyText(raw)).Margin = M(0, 12);
            Dialog(Locale.Text("analyze.failed"), body, Btn(Locale.Text("queue.retry"), RetryAnalysis, Retry, "main"));
        }

        void RetryAnalysis()
        {
            HideDialog();
            Analyze();
        }
    }
}
