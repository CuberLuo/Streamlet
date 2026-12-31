using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Threading;

namespace Streamlet
{
    // Each probe or download gets a separate runner and cancellation lifetime.
    internal sealed class Runner : IWorkerProcess
    {
        const int ErrorLimit = 450;
        const int StopTimeoutMs = 1200;
        readonly object lifetime = new object();
        volatile bool stopped;
        Dispatcher ui;
        Process worker;
        WorkerJob job;
        string lastError = "";

        public void Start(Media m, Profile p, bool probe, Action<WorkerEvent> report, Action<int, string> done)
        {
            ui = Dispatcher.CurrentDispatcher;
            try
            {
                if (!Engine.Ready)
                    throw new InvalidOperationException(Engine.InitIssue);

                // Snapshot mutable UI settings before handing work to the pool.
                byte[] command = WorkerCommand.Encode(m, p, probe);
                var info = WorkerCommand.StartInfo();
                ThreadPool.QueueUserWorkItem(delegate { Run(info, command, report, done); });
            }
            catch (Exception ex)
            {
                Post(() => done(-1, ex.Message));
            }
        }

        void Run(ProcessStartInfo info, byte[] command, Action<WorkerEvent> report, Action<int, string> done)
        {
            int exitCode = -1;
            string error;
            try
            {
                lock (lifetime)
                {
                    if (stopped)
                        return;
                    worker = Process.Start(info);
                    // Attach before sending the command, while Python is waiting for stdin.
                    job = WorkerJob.Attach(worker);
                }

                worker.ErrorDataReceived += RecordError;
                worker.BeginErrorReadLine();
                using (var input = worker.StandardInput)
                {
                    input.BaseStream.Write(command, 0, command.Length);
                }

                ReadEvents(worker.StandardOutput, report);
                worker.WaitForExit(); // Also drains the asynchronous stderr reader.
                exitCode = worker.ExitCode;
                error = lastError;
            }
            catch (Exception ex)
            {
                lock (lifetime)
                {
                    TerminateWorker();
                }
                error = ex.Message;
            }
            finally
            {
                // Release on the worker thread even if the dispatcher is shutting down.
                lock (lifetime)
                {
                    if (job != null)
                        job.Dispose();
                    if (worker != null)
                        worker.Dispose();
                    job = null;
                    worker = null;
                }
            }
            Post(() => done(exitCode, error));
        }

        void RecordError(object sender, DataReceivedEventArgs args)
        {
            if (!String.IsNullOrEmpty(args.Data))
                lastError = args.Data.Substring(0, Math.Min(args.Data.Length, ErrorLimit));
        }

        void ReadEvents(TextReader output, Action<WorkerEvent> report)
        {
            var parser = JsonCodec.Create();
            string line;
            while (!stopped && (line = output.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] != '{')
                    continue;

                WorkerEvent item;
                try
                {
                    item = parser.Deserialize<WorkerEvent>(line);
                }
                catch (Exception)
                {
                    // Ignore malformed output without losing subsequent worker events.
                    continue;
                }
                if (item != null)
                    Post(() => report(item));
            }
        }

        void Post(Action callback)
        {
            // Stop may run while a report or completion is already queued on the UI.
            if (!stopped && !ui.HasShutdownStarted)
                ui.BeginInvoke(new Action(() =>
                                          {
                                              if (!stopped)
                                                  callback();
                                          }));
        }

        public void Stop()
        {
            lock (lifetime)
            {
                if (stopped)
                    return;
                stopped = true;
                TerminateWorker();
            }
        }

        void TerminateWorker()
        {
            if (worker == null)
                return;
            try
            {
                if ((job == null || !job.Terminate()) && !worker.HasExited)
                    worker.Kill();
                worker.WaitForExit(StopTimeoutMs);
            }
            catch (InvalidOperationException)
            {
                // The worker exited between the check and the kill request.
            }
            catch (Win32Exception ex)
            {
                Trace.TraceWarning("Could not stop worker: {0}", ex.Message);
            }
        }
    }
}
