using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using VbFiles = Microsoft.VisualBasic.FileIO;

namespace Streamlet
{
    internal sealed class Scrap
    {
        internal readonly string Path, Stamp;
        internal readonly bool Directory;
        internal readonly long Size;

        internal Scrap(string path, bool directory, long size, string stamp)
        {
            Path = path;
            Directory = directory;
            Size = size;
            Stamp = stamp;
        }
    }

    internal static class TemporaryFiles
    {
        static readonly Regex SegmentFolder = new Regex(@"^\.streamlet-[a-f0-9]{24}$", RegexOptions.CultureInvariant);
        static readonly Regex SegmentFile = new Regex(
            @"^(?:[0-9]{5,9}\.part|r[0-9]{1,19}\.part|joining\.tmp|seeding\.tmp)$", RegexOptions.CultureInvariant);
        static readonly Regex LegacyPartial = new Regex(
            @"^.+ \[[^\[\]\\/:]+?\] " +
                @"\[(?:MP4|MKV|MP3|M4A|FLAC|WAV|原音|原格式)(?:-\d+[pk])?\](?:\.f[\w-]+)?\.(?:mp4|m4a|m4v|mkv|webm|" +
                @"mp3|ts|mov|ogg|opus|flac|wav|aac|3gp|flv|avi)(?:\.ytdl|\.part(?:-Frag\d+(?:\.part)?)?)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string NormalizeDirectory(string path)
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        internal static bool IsLocalFixed(string folder)
        {
            return !folder.StartsWith(@"\\", StringComparison.Ordinal) &&
                   new DriveInfo(Path.GetPathRoot(folder)).DriveType == DriveType.Fixed;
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
            var file = entry as FileInfo;
            if (file != null)
            {
                if (!LegacyPartial.IsMatch(file.Name))
                    return null;
                return new Scrap(file.FullName, false, file.Length, file.LastWriteTimeUtc.Ticks + "-" + file.Length);
            }

            var directory = (DirectoryInfo)entry;
            if (!SegmentFolder.IsMatch(directory.Name))
                return null;
            // Never recycle a folder if even one entry is unfamiliar, linked or nested.
            var contents = directory.GetFileSystemInfos();
            if (contents.Length == 0 ||
                contents.Any(f => !(f is FileInfo) || !SegmentFile.IsMatch(f.Name) ||
                                  (f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0))
                return null;
            var files = contents.Cast<FileInfo>().OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
            string stamp =
                String.Join("|", files.Select(f => f.Name + "-" + f.Length + "-" + f.LastWriteTimeUtc.Ticks));
            return new Scrap(directory.FullName, true, files.Sum(f => f.Length), stamp);
        }

        internal static List<Scrap> Scan(string folder)
        {
            var result = new List<Scrap>();
            folder = NormalizeDirectory(folder);
            if (!IsLocalFixed(folder))
                throw new IOException(Locale.Text("storage.local"));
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

        internal static int Recycle(string folder, IEnumerable<Scrap> selected, Func<bool> busy)
        {
            folder = NormalizeDirectory(folder);
            int removed = 0;
            foreach (var old in selected)
            {
                try
                {
                    // A download may have resumed or the path may have changed during confirmation.
                    if (busy() || !IsLocalFixed(folder) || !PlainPath(folder))
                        break;
                    FileSystemInfo entry =
                        old.Directory ? (FileSystemInfo) new DirectoryInfo(old.Path) : new FileInfo(old.Path);
                    var now = InspectScrap(folder, entry);
                    if (now == null || now.Stamp != old.Stamp)
                        continue;
                    SendToRecycleBin(now);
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
            }
            return removed;
        }

        static void SendToRecycleBin(Scrap item)
        {
            if (item.Directory)
                VbFiles.FileSystem.DeleteDirectory(item.Path, VbFiles.UIOption.OnlyErrorDialogs,
                                                   VbFiles.RecycleOption.SendToRecycleBin,
                                                   VbFiles.UICancelOption.ThrowException);
            else
                VbFiles.FileSystem.DeleteFile(item.Path, VbFiles.UIOption.OnlyErrorDialogs,
                                              VbFiles.RecycleOption.SendToRecycleBin,
                                              VbFiles.UICancelOption.ThrowException);
        }
    }
}
