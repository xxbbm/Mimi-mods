using System;
using System.IO;
using System.Text;

// Small, independent user preferences shared by Setup and the desktop UI.
// No game paths, file names or arbitrary write destinations come from the UI.
internal sealed class InterfacePreferences
{
    readonly string root;

    internal InterfacePreferences(string profile)
    {
        root = Path.Combine(profile, "Interface");
    }

    internal static string Profile
    {
        get
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MMSJDY", "ModManager");
        }
    }

    internal static bool Valid(string name, string value)
    {
        switch (name)
        {
            case "language": return value == "zh-CN" || value == "zh-TW" || value == "en";
            case "motion":
            case "setupNight": return value == "on" || value == "off";
            case "setupGuide":
            case "guide":
            case "padGuide":
            case "macroGuide": return value == "started" || value == "complete" || value == "skipped"
                || (value != null && value.Length == 5 && value.StartsWith("step",StringComparison.Ordinal) &&
                    value[4] >= '1' && value[4] <= '6');
            default: return false;
        }
    }

    internal string Get(string key)
    {
        if (key != "language" && key != "motion" && key != "setupNight" && key != "guide" && key != "setupGuide" && key != "padGuide" && key != "macroGuide")
            return null;
        try
        {
            var path = new FileInfo(Path.Combine(root, key + ".txt"));
            if (path.Exists && path.Length <= 40)
            {
                string value = File.ReadAllText(path.FullName).Trim();
                if (Valid(key, value)) return value;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    internal bool Set(string key, string value)
    {
        if (!Valid(key, value)) return false;
        string temp = null;
        try
        {
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, key + ".txt");
            if (Get(key) == value) return true;
            temp = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
            using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.ASCII.GetBytes(value);
                f.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        finally
        {
            if (temp != null) try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    internal object Desktop()
    {
        var motion = Get("motion");
        return new { language=Get("language"), guide=Get("guide"),
            padGuide=Get("padGuide"), macroGuide=Get("macroGuide"), motion=motion==null?(bool?)null:motion=="on" };
    }
}
