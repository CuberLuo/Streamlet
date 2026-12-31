using System;
using System.Collections.Generic;

namespace Streamlet
{
    // Start, Stop and both callbacks run on the same dispatcher.
    internal interface IWorkerProcess
    {
        void Start(Media item, Profile profile, bool probe, Action<WorkerEvent> report, Action<int, string> done);
        void Stop();
    }

    // Only this registry owns active processes. A persisted Media can never retain one.
    internal sealed class DownloadSessions
    {
        private readonly Func<IWorkerProcess> create;
        private readonly Dictionary<Media, IWorkerProcess> running = new Dictionary<Media, IWorkerProcess>();

        internal DownloadSessions(Func<IWorkerProcess> create)
        {
            this.create = create;
        }

        internal void Start(Media item, Profile profile, Action<WorkerEvent> report, Action<int, string> done)
        {
            var worker = create();
            running.Add(item, worker);
            try
            {
                worker.Start(item, profile, false,
                             message =>
                             {
                                 if (Current(item, worker))
                                     report(message);
                             },
                             (code, error) =>
                             {
                                 if (!Current(item, worker))
                                     return;
                                 running.Remove(item);
                                 done(code, error);
                             });
            }
            catch
            {
                if (Current(item, worker))
                    Stop(item);
                throw;
            }
        }

        internal void Stop(Media item)
        {
            IWorkerProcess worker;
            if (!running.TryGetValue(item, out worker))
                return;
            // Invalidate before stopping. Stop may itself cause a final callback.
            running.Remove(item);
            worker.Stop();
        }

        private bool Current(Media item, IWorkerProcess worker)
        {
            IWorkerProcess active;
            return running.TryGetValue(item, out active) && ReferenceEquals(active, worker);
        }
    }
}
