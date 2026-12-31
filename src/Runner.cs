using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Streamlet
{
// Each transfer owns its Python process and its FFmpeg / JavaScript child processes.
public sealed class Runner
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateJobObject(IntPtr sa, string name);
    [DllImport("kernel32.dll")]
    static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")]
    static extern bool TerminateJobObject(IntPtr job, uint code);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);
    IntPtr group;
    Process proc;
    volatile bool stopped;
    Dispatcher ui;
    public void Start(Media m, Profile p, bool probe, Action<Event> report, Action<int, string> done)
    {
        ui = Dispatcher.CurrentDispatcher;
        string json =
            Engine.Json().Serialize(new { m.Url, m.Mode, m.Folder, m.Quality, m.Sub, m.AutoSub, m.Cover, m.Naming,
                                          p.Language, p.HttpConnections, p.Fragments, p.ForceRange, p.Limit, p.Proxy,
                                          p.Playlist, Probe = probe, FFmpeg = Engine.FFmpeg, Node = Engine.Node });
        string error = "";
        try
        {
            if (!Engine.Ready)
                throw new Exception(Engine.InitIssue);
            var info = new ProcessStartInfo(Engine.Python,
                                            "-I -B -X utf8 -u worker.py") { UseShellExecute = false,
                                                                            CreateNoWindow = true,
                                                                            RedirectStandardInput = true,
                                                                            RedirectStandardOutput = true,
                                                                            RedirectStandardError = true,
                                                                            StandardOutputEncoding = Encoding.UTF8,
                                                                            StandardErrorEncoding = Encoding.UTF8,
                                                                            WorkingDirectory = Engine.Runtime };
            info.EnvironmentVariables["PATH"] =
                Engine.Full ? String.Join(";", Path.GetDirectoryName(Engine.FFmpeg), Path.GetDirectoryName(Engine.Node),
                                          Path.GetDirectoryName(Engine.Python), Environment.SystemDirectory,
                                          Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                            : Path.Combine(Engine.Base, "tools") + ";" + info.EnvironmentVariables["PATH"];
            proc = new Process { StartInfo = info };
            proc.Start();
            group = CreateJobObject(IntPtr.Zero, null);
            if (group != IntPtr.Zero && !AssignProcessToJobObject(group, proc.Handle))
            {
                CloseHandle(group);
                group = IntPtr.Zero;
            }
            proc.ErrorDataReceived += (s, e) =>
            {
                if (!String.IsNullOrEmpty(e.Data))
                    error = e.Data.Substring(0, Math.Min(e.Data.Length, 450));
            };
            proc.BeginErrorReadLine();
            byte[] raw = Encoding.UTF8.GetBytes(json + "\n");
            proc.StandardInput.BaseStream.Write(raw, 0, raw.Length);
            proc.StandardInput.Close();
            ThreadPool.QueueUserWorkItem(delegate {
                int exit = -1;
                try
                {
                    var parser = Engine.Json();
                    string line;
                    while ((line = proc.StandardOutput.ReadLine()) != null)
                    {
                        if (stopped || !line.StartsWith("{"))
                            continue;
                        Event evt;
                        try
                        {
                            evt = parser.Deserialize<Event>(line);
                        }
                        catch
                        {
                            continue;
                        }
                        ui.BeginInvoke(new Action(() =>
                                                  {
                                                      if (!stopped)
                                                          report(evt);
                                                  }));
                    }
                    proc.WaitForExit();
                    exit = proc.ExitCode;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
                ui.BeginInvoke(new Action(() =>
                                          {
                                              Release();
                                              if (!stopped)
                                                  done(exit, error);
                                          }));
            });
        }
        catch (Exception e)
        {
            Stop();
            Release();
            ui.BeginInvoke(new Action(() => done(-1, e.Message)));
        }
    }
    void Release()
    {
        if (group != IntPtr.Zero)
        {
            CloseHandle(group);
            group = IntPtr.Zero;
        }
        if (proc != null)
            proc.Dispose();
    }
    public void Stop()
    {
        stopped = true;
        try
        {
            if (group == IntPtr.Zero || !TerminateJobObject(group, 2))
            {
                if (proc != null && !proc.HasExited)
                    proc.Kill();
            }
            if (proc != null)
                proc.WaitForExit(1200);
        }
        catch
        {
        }
        if (group != IntPtr.Zero)
        {
            CloseHandle(group);
            group = IntPtr.Zero;
        }
    }
}
}
