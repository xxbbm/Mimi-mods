using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Windows;

internal static class DesktopRuntime
{
    internal static byte[] Bytes(string name)
    {
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var mem = new MemoryStream())
        {
            if (input == null) throw new FileNotFoundException("缺少启动器组件。", name);
            input.CopyTo(mem);
            return mem.ToArray();
        }
    }

    static Assembly core, wpf;
    static Assembly Resolve(object sender, ResolveEventArgs e)
    {
        switch (new AssemblyName(e.Name).Name)
        {
            case "Microsoft.Web.WebView2.Core": return core ?? (core = Assembly.Load(Bytes("Web.Core")));
            case "Microsoft.Web.WebView2.Wpf": return wpf ?? (wpf = Assembly.Load(Bytes("Web.Wpf")));
            default: return null;
        }
    }

    internal static string Loader(string settings)
    {
        string folder = Path.Combine(settings, "Browser", "1.0.3405.78-x64");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "WebView2Loader.dll");
        if (!File.Exists(file))
        {
            using (var writer = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] b = Bytes("Web.Loader");
                writer.Write(b, 0, b.Length);
            }
        }
        using (var f = File.OpenRead(file))
        using (var sha = SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "") !=
                "AE26D6EF7C8F6B533585EAD76318B6CBF8EFAD708064953A312DD97F4761BA45")
                throw new InvalidDataException("WebView2 加载器校验失败。");
        return folder;
    }

    internal static Window Create(string settings, bool test = false)
    {
        AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        try { return Open(settings,test); }
        catch (Exception e)
        {
            Diagnostics(settings, e);
            if (test) throw;
            return new Studio(settings);
        }
    }

    // Resolve the embedded managed SDK before the JIT encounters a WebView2 type.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static Window Open(string settings, bool test) { return new Studio.DesktopWindow(settings,test); }

    internal static void Diagnostics(string dir, Exception error)
    {
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "renderer.log"), DateTime.UtcNow.ToString("u") + "\r\n" + error);
        }
        catch { }
    }
}
