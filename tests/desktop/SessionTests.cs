using System;
using System.Collections.Generic;

namespace Streamlet
{
    internal static class SessionTests
    {
        sealed class Worker : IWorkerProcess
        {
            internal Media Item;
            internal Profile Settings;
            internal Action<WorkerEvent> Report;
            internal Action<int, string> Done;
            internal Action OnStart;
            internal int Stops;

            public void Start(Media item, Profile profile, bool probe, Action<WorkerEvent> report,
                              Action<int, string> done)
            {
                if (probe)
                    throw new Exception("Download started as a probe");
                Item = item;
                Settings = profile;
                Report = report;
                Done = done;
                if (OnStart != null)
                    OnStart();
            }

            public void Stop()
            {
                Stops++;
                // A worker may call back before Stop returns.
                Report(new WorkerEvent { kind = "error" });
                Done(-1, "stopped");
            }
        }

        internal static void Run()
        {
            CheckCompletion();
            CheckStopAndRestart();
            CheckStartFailure();
            CheckReentrantCompletion();
            Console.WriteLine("PASS download session lifecycle and isolation");
        }

        static DownloadSessions CreateSessions(params Worker[] workers)
        {
            var queue = new Queue<Worker>(workers);
            return new DownloadSessions(() => queue.Dequeue());
        }

        static void CheckCompletion()
        {
            var worker = new Worker();
            var sessions = CreateSessions(worker);
            var item = new Media();
            var profile = new Profile();
            var progress = new WorkerEvent { kind = "progress" };
            var reports = new List<WorkerEvent>();
            int completions = 0;
            sessions.Start(item, profile, reports.Add,
                           (code, error) =>
                           {
                               if (code != 7 || error != "failed")
                                   throw new Exception("Worker result changed");
                               completions++;
                           });
            worker.Report(progress);
            worker.Done(7, "failed");
            worker.Report(new WorkerEvent());
            worker.Done(7, "failed");
            sessions.Stop(item);
            if (worker.Item != item || worker.Settings != profile || reports.Count != 1 || reports[0] != progress ||
                completions != 1 || worker.Stops != 0)
                throw new Exception("Download forwarding or completion cleanup");
        }

        static void CheckStopAndRestart()
        {
            var item = new Media { Url = "https://example.org/a" };
            var other = new Media { Url = item.Url };
            var profile = new Profile();
            var old = new Worker();
            var parallel = new Worker();
            var retry = new Worker();
            var sessions = CreateSessions(old, parallel, retry);
            var log = new List<string>();
            sessions.Start(item, profile, e => log.Add("old"), (c, s) => log.Add("old done"));
            sessions.Start(other, profile, e => log.Add("other"), (c, s) => log.Add("other done"));
            sessions.Stop(item);
            sessions.Stop(item);
            sessions.Start(item, profile, e => log.Add("retry"), (c, s) => log.Add("retry done"));
            old.Report(new WorkerEvent());
            old.Done(0, "");
            parallel.Report(new WorkerEvent());
            retry.Report(new WorkerEvent());
            parallel.Done(0, "");
            retry.Done(0, "");
            if (old.Stops != 1 || parallel.Stops != 0 || retry.Stops != 0 ||
                String.Join(", ", log) != "other, retry, other done, retry done")
                throw new Exception("Stopping or restarting a download leaked callbacks or disturbed another session");
        }

        static void CheckStartFailure()
        {
            var failure = new InvalidOperationException("start failed");
            var broken = new Worker { OnStart = () =>
                                      { throw failure; } };
            var retry = new Worker();
            var sessions = CreateSessions(broken, retry);
            var item = new Media();
            int callbacks = 0;
            try
            {
                sessions.Start(item, new Profile(), e => callbacks++, (c, s) => callbacks++);
                throw new Exception("Start failure swallowed");
            }
            catch (InvalidOperationException ex)
            {
                if (ex != failure)
                    throw;
            }
            sessions.Start(item, new Profile(), e => callbacks++, (c, s) => callbacks++);
            sessions.Stop(item);
            if (broken.Stops != 1 || retry.Stops != 1 || callbacks != 0)
                throw new Exception("Failed start did not release the session cleanly");
        }

        static void CheckReentrantCompletion()
        {
            var first = new Worker();
            first.OnStart = () => first.Done(0, "");
            var next = new Worker();
            var sessions = CreateSessions(first, next);
            var item = new Media();
            var profile = new Profile();
            int completions = 0;
            sessions.Start(item, profile,
                           e =>
                           {},
                           (code, error) =>
                           {
                               completions++;
                               sessions.Start(item, profile,
                                              e =>
                                              {},
                                              (c, s) => completions++);
                           });
            first.Done(0, "");
            next.Done(0, "");
            if (completions != 2 || first.Stops != 0 || next.Stops != 0)
                throw new Exception("Completion could not start a replacement session");
        }
    }
}
