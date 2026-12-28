using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

internal static class InstallLocation
{
    const string Name = "Mimi-mods";

    internal static bool OnSystemDrive(string path)
    {
        string root = Path.GetPathRoot(Path.GetFullPath(path));
        return String.Equals(root, @"C:\", StringComparison.OrdinalIgnoreCase)
            || String.Equals(root, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool Started(string path)
    {
        return File.Exists(Path.Combine(path, "Mimi-4.11-backrooms.pack"))
            || File.Exists(Path.Combine(path, "Mimi-4.11-backrooms.pack.downloading"));
    }

    internal static string Inside(string selected)
    {
        string full = Path.GetFullPath(selected);
        if (String.Equals(new DirectoryInfo(full).Name, Name, StringComparison.OrdinalIgnoreCase)
            || Started(full))
            return full;
        return Path.Combine(full, Name);
    }

    // Only inspect fixed data drives. A removable D: often belongs to a USB stick.
    internal sealed class Disk
    {
        internal string Root;
        internal long Available;
        internal DriveType Type;
    }

    internal static string Choose(IEnumerable<Disk> disks, long needed, string systemRoot)
    {
        var preferred = disks.Where(d =>
                d.Type == DriveType.Fixed
                && !String.Equals(d.Root, @"C:\", StringComparison.OrdinalIgnoreCase)
                && !String.Equals(d.Root, systemRoot, StringComparison.OrdinalIgnoreCase)
                && d.Available >= needed)
            .OrderByDescending(d => String.Equals(d.Root, @"D:\", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(d => d.Available)
            .ThenBy(d => d.Root, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        return preferred == null ? null : Path.Combine(preferred.Root, Name);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern uint QueryDosDevice(string name, StringBuilder target, int length);

    // Some virtual drives and SUBST aliases report DriveType.Fixed, even when
    // they are cloud mounts or aliases of C:. Leave them to manual selection.
    static bool IsLocalVolume(string root)
    {
        var target = new StringBuilder(1024);
        return QueryDosDevice(root.Substring(0, 2), target, target.Capacity) != 0
            && target.ToString().StartsWith(@"\Device\HarddiskVolume", StringComparison.OrdinalIgnoreCase);
    }

    internal static string Suggest(bool extra, string skip)
    {
        var candidates = new List<Disk>();
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!IsLocalVolume(drive.Name) || drive.DriveType != DriveType.Fixed
                        || OnSystemDrive(drive.Name) || !drive.IsReady)
                        continue;
                    string path = Path.Combine(drive.Name, Name);
                    if (String.Equals(path, skip, StringComparison.OrdinalIgnoreCase) || File.Exists(path))
                        continue;
                    if (Directory.Exists(path) &&
                        (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                        continue;
                    candidates.Add(new Disk
                    {
                        Root = drive.Name,
                        Type = drive.DriveType,
                        Available = drive.AvailableFreeSpace,
                    });
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        return Choose(candidates, Downloader.Total(extra) + 4 * 1024 * 1024, Path.GetPathRoot(Environment.SystemDirectory))
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name);
    }

    // Run only after Start. Keep the permission check on the chosen disk, not in %TEMP%.
    internal static bool Prepare(string path)
    {
        try
        {
            if (!IsLocalVolume(Path.GetPathRoot(path)) || new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed)
                return false;
            var folder = Directory.CreateDirectory(path);
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                return false;
            string test = Path.Combine(folder.FullName, ".mimi-write-" + Guid.NewGuid().ToString("N"));
            using (var file = new FileStream(test, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.DeleteOnClose))
                file.WriteByte(1);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
