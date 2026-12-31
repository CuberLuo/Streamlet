using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Streamlet
{
    // A job groups one worker with the FFmpeg and JavaScript processes it launches.
    internal sealed class WorkerJob : SafeHandleZeroOrMinusOneIsInvalid
    {
        WorkerJob() : base(true)
        {
        }

        public static WorkerJob Attach(Process worker)
        {
            var job = CreateJobObject(IntPtr.Zero, null);
            if (!job.IsInvalid && AssignProcessToJobObject(job, worker.Handle))
                return job;

            // A host job can forbid nested jobs. Runner can still stop Python directly.
            job.Dispose();
            return null;
        }

        public bool Terminate()
        {
            return TerminateJobObject(this, 2);
        }

        protected override bool ReleaseHandle()
        {
            return CloseHandle(handle);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern WorkerJob CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll")]
        static extern bool AssignProcessToJobObject(WorkerJob job, IntPtr process);

        [DllImport("kernel32.dll")]
        static extern bool TerminateJobObject(WorkerJob job, uint exitCode);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
    }
}
