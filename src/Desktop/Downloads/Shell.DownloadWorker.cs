using System;
using System.IO;

namespace Streamlet
{
    public partial class Shell
    {
        readonly DownloadSessions sessions = new DownloadSessions(() => new Runner());

        void Start(Media m)
        {
            DownloadQueue.Begin(m);
            m.Note(Locale.Text("queue.started") + Preset(m));
            sessions.Start(m, P, e => ReportDownload(m, e), (code, error) => FinishDownload(m, code, error));
        }

        void ReportDownload(Media m, WorkerEvent e)
        {
            switch (e.kind)
            {
            case "segments":
            case "parts":
                SegmentEvent(m, e);
                break;
            case "start":
                m.Title = e.title;
                m.Duration = e.duration;
                m.Author = e.author;
                m.PhaseKey = "status.connecting";
                m.Note(e.title);
                break;
            case "progress":
                m.PhaseKey = e.phase ?? "status.downloading";
                m.SecondsLeft = e.eta;
                m.Percent = e.percent;
                m.ProgressText =
                    (e.total > 0 ? e.percent.ToString("0.0") + "%   ·   " + Bytes(e.got) + " / " + Bytes(e.total)
                                 : Bytes(e.got)) +
                    (e.speed > 0 ? "   ·   " + Bytes(e.speed) + "/s" : "");
                break;
            case "stage":
                m.PhaseKey = e.phase ?? "worker.processing";
                m.ProgressText = "";
                m.Percent = e.checking ? 0 : 100;
                break;
            case "warn":
                m.Note(e.text);
                break;
            case "error":
                m.Error = e.text;
                m.Note(e.text);
                break;
            case "file":
                m.File = e.path;
                m.Size = e.size;
                m.Height = e.height;
                break;
            }
            Action update;
            if (bindings.TryGetValue(m, out update))
                update();
            if (e.kind == "progress" || e.kind == "stage")
                UpdateTaskbar();
        }

        void FinishDownload(Media m, int code, string error)
        {
            if (closing)
                return;
            if (code == 0 && !String.IsNullOrEmpty(m.File) && File.Exists(m.File))
            {
                m.State = "done";
                m.Note(Locale.Text("files.saved") + m.File);
            }
            else
            {
                m.State = "fail";
                m.Error = m.Error ?? (!String.IsNullOrEmpty(error) ? error : Locale.Text("files.incomplete"));
                m.Note(m.Error);
            }
            Pump();
        }
    }
}
