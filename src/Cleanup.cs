using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using VbFiles = Microsoft.VisualBasic.FileIO;

namespace Streamlet
{
public partial class Shell
{
    static readonly Regex SegmentFolder = new Regex(@"^\.streamlet-[a-f0-9]{24}$", RegexOptions.CultureInvariant);
    static readonly Regex SegmentFile =
        new Regex(@"^(?:[0-9]{5,9}\.part|r[0-9]{1,19}\.part|joining\.tmp|seeding\.tmp)$", RegexOptions.CultureInvariant);
    static readonly Regex LegacyPartial =
        new Regex(@"^.+ \[[^\[\]\\/:]+?\] " +
                  @"\[(?:MP4|MKV|MP3|M4A|FLAC|WAV|原音|原格式)(?:-\d+[pk])?\](?:\.f[\w-]+)?\.(?:mp4|m4a|m4v|mkv|webm|" +
                  @"mp3|ts|mov|ogg|opus|flac|wav|aac|3gp|flv|avi)(?:\.ytdl|\.part(?:-Frag\d+(?:\.part)?)?)$",
                  RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal sealed class Scrap
    {
        public string Path, Stamp;
        public bool Directory;
        public long Size;
    }
    static string NormalizeDirectory(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    }
    static bool PlainPath(string folder)
    {
        for (var dir = new DirectoryInfo(folder); dir != null; dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                return false;
        return true;
    }
    static Scrap InspectScrap(string folder, FileSystemInfo entry)
    {
        entry.Refresh();
        if (!entry.Exists || (entry.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0)
            return null;
        if (!String.Equals(NormalizeDirectory(Path.GetDirectoryName(entry.FullName)), folder,
                           StringComparison.OrdinalIgnoreCase))
            return null;
        var d = entry as DirectoryInfo;
        var s = new Scrap { Path = entry.FullName, Directory = d != null };
        if (d == null)
        {
            if (!LegacyPartial.IsMatch(entry.Name))
                return null;
            s.Size = ((FileInfo)entry).Length;
            s.Stamp = entry.LastWriteTimeUtc.Ticks + "-" + s.Size;
        }
        else
        {
            if (!SegmentFolder.IsMatch(d.Name))
                return null;
            var contents = d.GetFileSystemInfos();
            if (contents.Length == 0 ||
                contents.Any(f => !(f is FileInfo) || !SegmentFile.IsMatch(f.Name) ||
                                  (f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0))
                return null;
            var files = contents.Cast<FileInfo>().OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
            s.Size = files.Sum(f => f.Length);
            s.Stamp = String.Join("|", files.Select(f => f.Name + "-" + f.Length + "-" + f.LastWriteTimeUtc.Ticks));
        }
        return s;
    }
    static List<Scrap> ScanScraps(string folder)
    {
        var result = new List<Scrap>();
        folder = NormalizeDirectory(folder);
        if (!Directory.Exists(folder))
            return result;
        if (!PlainPath(folder))
            throw new IOException(Locale.Text("storage.redirected"));
        foreach (var f in new DirectoryInfo(folder).EnumerateFileSystemInfos())
        {
            if (!SegmentFolder.IsMatch(f.Name) && !LegacyPartial.IsMatch(f.Name))
                continue;
            try
            {
                var item = InspectScrap(folder, f);
                if (item != null)
                    result.Add(item);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        return result.OrderByDescending(s => s.Size).ToList();
    }
    bool BusyFolder(string folder)
    {
        return lib.Items.Any(
            m => (m.State == "run" || m.State == "wait") &&
                 String.Equals(NormalizeDirectory(m.Folder), folder, StringComparison.OrdinalIgnoreCase));
    }
    void ShowCleanup()
    {
        try
        {
            string folder = NormalizeDirectory(P.Folder);
            if (BusyFolder(folder))
            {
                Toast(Locale.Text("storage.busy"));
                return;
            }
            if (folder.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(folder)).DriveType != DriveType.Fixed)
            {
                Toast(Locale.Text("storage.local"));
                return;
            }
            var items = ScanScraps(folder);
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
            var confirm =
                Btn(Locale.Text("storage.recycle"),
                    () =>
                    {
                        if (picked.Count == 0)
                            return;
                        var prompt = Stack();
                        Add(prompt, Para(Locale.Text("storage.confirm", picked.Count, Bytes(picked.Sum(x => x.Size))),
                                         14, Ink));
                        Add(prompt, ReadOnlyText(String.Join("\n", picked.Select(x => x.Path)), 170)).Margin = M(0, 12);
                        Dialog(Locale.Text("storage.title"), prompt,
                               Btn(Locale.Text("storage.commit"), () => RecycleScraps(folder, picked), null, "main"),
                               null, Locale.Text("common.cancel"), 554);
                    },
                    Trash, "main");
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
                                      Path.GetFileName(item.Path),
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
        catch (Exception e)
        {
            Toast(Locale.Text("storage.readFailed") + e.Message);
        }
    }
    void RecycleScraps(string folder, List<Scrap> selected)
    {
        int removed = 0;
        foreach (var old in selected)
        {
            try
            {
                if (BusyFolder(folder) || !PlainPath(folder))
                    break;
                FileSystemInfo entry =
                    old.Directory ? (FileSystemInfo) new DirectoryInfo(old.Path) : new FileInfo(old.Path);
                var now = InspectScrap(folder, entry);
                if (now == null || now.Stamp != old.Stamp)
                    continue;
                if (old.Directory)
                    VbFiles.FileSystem.DeleteDirectory(old.Path, VbFiles.UIOption.OnlyErrorDialogs,
                                                       VbFiles.RecycleOption.SendToRecycleBin,
                                                       VbFiles.UICancelOption.ThrowException);
                else
                    VbFiles.FileSystem.DeleteFile(old.Path, VbFiles.UIOption.OnlyErrorDialogs,
                                                  VbFiles.RecycleOption.SendToRecycleBin,
                                                  VbFiles.UICancelOption.ThrowException);
                removed++;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (Exception e)
            {
                HideDialog();
                Toast(Locale.Text("storage.recycleError") + e.Message);
                return;
            }
        }
        HideDialog();
        Toast(Locale.Text("storage.recycled", removed) +
              (removed < selected.Count ? Locale.Text("storage.skipped") : ""));
    }
}
}
