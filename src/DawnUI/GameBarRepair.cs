using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

// This only fills an absent handler at the user's explicit request. It never
// changes the chosen application or the Xbox, Game DVR, ViGEm or device settings.
internal static class GameBarRepair
{
    internal enum Result
    {
        Missing,
        Applied,
        Already,
        Restored,
        Installed,
        Occupied,
        Unavailable,
        Denied,
        Failure,
    }

    const string Name = "ms-gamebar";
    const string Marker = "MMSJDY.MissingGameBar";
    const string Family = "Microsoft.XboxGamingOverlay_8wekyb3d8bbwe";
    static readonly string Stub = Path.Combine(Environment.SystemDirectory, "systray.exe");
    static readonly string Command = "\"" + Stub + "\"";
    static readonly object Gate = new object();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int GetPackagesByPackageFamily(
        string family,
        ref uint count,
        IntPtr names,
        ref uint size,
        IntPtr buffer
    );

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int RegRenameKey(SafeRegistryHandle parent, string oldName, string newName);

    [DllImport("sfc.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern bool SfcIsFileProtected(IntPtr unused, string path);

    [DllImport("shell32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern void SHChangeNotify(uint change, uint flags, IntPtr first, IntPtr second);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int AssocQueryStringW(
        uint flags,
        uint what,
        string protocol,
        string verb,
        IntPtr value,
        ref uint size
    );

    static bool Exists(RegistryKey root, string subkey)
    {
        using (var key = root.OpenSubKey(subkey, false))
            return key != null;
    }

    static bool Registered(string scheme)
    {
        // ASSOCF_IS_PROTOCOL and ASSOCSTR_EXECUTABLE, no launch or picker.
        uint length = 0;
        int hr = AssocQueryStringW(0x1000, 2, scheme, "open", IntPtr.Zero, ref length);
        return (hr == 0 || hr == 1) && length > 1;
    }

    internal static Result Preflight()
    {
        uint count = 0,
            chars = 0;
        int rc = GetPackagesByPackageFamily(Family, ref count, IntPtr.Zero, ref chars, IntPtr.Zero);
        if (rc == 122 || count != 0)
            return Result.Installed;
        if (rc != 0)
            return Result.Unavailable;
        if (
            Exists(Registry.ClassesRoot, Name)
            || Exists(
                Registry.CurrentUser,
                @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\" + Name
            )
            || Registered(Name)
        )
            return Result.Occupied;
        // Use only the protected OS stub at a fixed path. No URL, drive letter
        // of this installer, script, shell interpreter or user input is passed.
        if (
            !File.Exists(Stub)
            || (File.GetAttributes(Stub) & FileAttributes.ReparsePoint) != 0
            || !String.Equals(
                FileVersionInfo.GetVersionInfo(Stub).OriginalFilename,
                "systray.exe",
                StringComparison.OrdinalIgnoreCase
            )
            || !SfcIsFileProtected(IntPtr.Zero, Stub)
        )
            return Result.Unavailable;
        return Result.Missing;
    }

    static bool ValueIs(RegistryKey key, string name, string expected)
    {
        return key.GetValueNames().Contains(name)
            && key.GetValueKind(name) == RegistryValueKind.String
            && String.Equals(
                key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string,
                expected,
                StringComparison.OrdinalIgnoreCase
            );
    }

    static bool Owns(RegistryKey key)
    {
        if (
            key == null
            || key.ValueCount != 4
            || key.SubKeyCount != 1
            || !ValueIs(key, Marker, "1")
            || !ValueIs(key, "", "URL:" + Name)
            || !ValueIs(key, "URL Protocol", "")
            || !ValueIs(key, "NoOpenWith", "")
        )
            return false;
        using (var shell = key.OpenSubKey("shell"))
        {
            if (shell == null || shell.ValueCount != 0 || shell.SubKeyCount != 1)
                return false;
            using (var open = shell.OpenSubKey("open"))
            {
                if (open == null || open.ValueCount != 0 || open.SubKeyCount != 1)
                    return false;
                using (var command = open.OpenSubKey("command"))
                    return command != null
                        && command.ValueCount == 1
                        && command.SubKeyCount == 0
                        && ValueIs(command, "", Command);
            }
        }
    }

    static void ErasePrivate(RegistryKey root, string temp)
    {
        // Only ever deal with this invocation's unique temporary name.
        if (Exists(root, temp))
            root.DeleteSubKeyTree(temp, false);
    }

    static void Rename(RegistryKey parent, string before, string after)
    {
        int code = RegRenameKey(parent.Handle, before, after);
        if (code != 0)
            throw new Win32Exception(code);
    }

    // A fully prepared key is published with a single no-replace rename.
    // Independent roots let the test suite use isolated disposable fixtures.
    internal static Result Change(RegistryKey root, bool undo, Func<Result> inspect)
    {
        using (var prior = root.OpenSubKey(Name))
        {
            if (prior != null)
            {
                if (!Owns(prior))
                    return Result.Occupied;
                if (!undo)
                    return Result.Already;
            }
            else if (undo)
                return Result.Missing;
        }
        string scratch = "MMSJDY.GameBar." + Guid.NewGuid().ToString("N");
        if (undo)
        {
            Rename(root, Name, scratch);
            try
            {
                using (var moved = root.OpenSubKey(scratch))
                {
                    if (!Owns(moved))
                    {
                        Rename(root, scratch, Name);
                        return Result.Occupied;
                    }
                }
                ErasePrivate(root, scratch);
                return Result.Restored;
            }
            catch
            {
                if (Exists(root, scratch) && !Exists(root, Name))
                    Rename(root, scratch, Name);
                throw;
            }
        }
        var status = inspect();
        if (status != Result.Missing)
            return status;
        try
        {
            using (var key = root.CreateSubKey(scratch))
            {
                key.SetValue(Marker, "1");
                key.SetValue("", "URL:" + Name);
                key.SetValue("URL Protocol", "");
                key.SetValue("NoOpenWith", "");
                using (var command = key.CreateSubKey(@"shell\open\command"))
                    command.SetValue("", Command);
                if (!Owns(key))
                    throw new IOException("Registry verification failed");
            }
            status = inspect();
            if (status != Result.Missing)
                return status;
            Rename(root, scratch, Name);
            using (var actual = root.OpenSubKey(Name))
                return Owns(actual) ? Result.Applied : Result.Failure;
        }
        finally
        {
            ErasePrivate(root, scratch);
        }
    }

    internal static bool Active()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + Name))
                return key != null && Owns(key);
        }
        catch { return false; }
    }

    internal static Result Run(bool undo)
    {
        lock (Gate)
        {
            try
            {
                using (var root = Registry.CurrentUser.OpenSubKey(@"Software\Classes", true))
                {
                    if (root == null)
                        return Result.Denied;
                    Result result = Change(root, undo, Preflight);
                    if (result == Result.Applied || result == Result.Restored)
                        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                    return result;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return Result.Denied;
            }
            catch (SecurityException)
            {
                return Result.Denied;
            }
            catch (Win32Exception e)
            {
                return e.NativeErrorCode == 5 ? Result.Denied : Result.Failure;
            }
            catch (EntryPointNotFoundException)
            {
                return Result.Unavailable;
            }
            catch (DllNotFoundException)
            {
                return Result.Unavailable;
            }
            catch (Exception)
            {
                return Result.Failure;
            }
        }
    }
}
