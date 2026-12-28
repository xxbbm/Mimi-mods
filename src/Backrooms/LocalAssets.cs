using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Optional resources from the user's original 4.11 copy. No code is run from that copy.
internal static class LocalAssets
{
    private const string Expected = "196A01D2579AD72686DE4E8F5BB28B029FE37CCDBC204DF7CF2188561B8241D4";
    internal const string Help =
        "盖亚武器需要 4.11 原版程序中的菜单图片。请将配套的 mmsjdy-mods.exe 和 mmsjdy-mods.pack 放在 Mimi-mods.exe 旁。";
    private static readonly Lazy<Assembly> Original = new Lazy<Assembly>(ReadOriginal);
    internal static bool HasOriginal
    {
        get { return Original.Value != null; }
    }

    private static Assembly ReadOriginal()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mmsjdy-mods.exe");
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length != 12381696)
                return null;
            byte[] source = File.ReadAllBytes(path);
            using (var stream = new MemoryStream(source, false))
            {
                if (Package.Hash(stream) != Expected)
                    return null;
            }
            return Assembly.ReflectionOnlyLoad(source);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    internal static Stream Open(string name)
    {
        if (!HasOriginal)
            throw new InvalidDataException(Help);
        Stream stream = Original.Value.GetManifestResourceStream(name);
        if (stream == null)
            throw new InvalidDataException("缺少原版资源 " + name);
        return stream;
    }

    private static readonly Lazy<Assembly> IconLibrary = new Lazy<Assembly>(ReadIconLibrary);

    private static Assembly ReadIconLibrary()
    {
        using (var stream = Open("MMSJDY.DawnUI"))
        using (var reader = new BinaryReader(stream))
            return Assembly.ReflectionOnlyLoad(reader.ReadBytes(checked((int)stream.Length)));
    }

    internal static Stream GameIcon(string name)
    {
        if (HasOriginal)
        {
            Stream icon = IconLibrary.Value.GetManifestResourceStream(name);
            if (icon != null)
                return icon;
        }
        string fallback = name == "backrooms.ico" ? "MMSJDY.AppIcon" : "Night.ico";
        return typeof(LocalAssets).Assembly.GetManifestResourceStream(fallback);
    }

    internal static BitmapSource Wallpaper()
    {
        if (HasOriginal)
        {
            using (var s = Open("Wall"))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = s;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }
        return Corridor();
    }

    // A perspective grid and pool of light. No bundled game or workshop image.
    private static BitmapSource Corridor()
    {
        var scene = new DrawingVisual();
        using (DrawingContext g = scene.RenderOpen())
        {
            g.DrawRectangle(
                new LinearGradientBrush(Color.FromRgb(19, 31, 41), Color.FromRgb(6, 14, 22), 90),
                null,
                new Rect(0, 0, 1600, 1000)
            );
            var light = new RadialGradientBrush(Color.FromArgb(230, 252, 192, 87), Colors.Transparent);
            g.DrawEllipse(light, null, new Point(900, 454), 650, 580);
            var line = new Pen(new SolidColorBrush(Color.FromArgb(80, 215, 200, 170)), 1.5);
            for (int i = 0; i < 11; i++)
            {
                double scale = Math.Pow(1.36, i);
                var opening = new Rect(900 - 39 * scale, 454 - 60 * scale, 78 * scale, 120 * scale);
                g.DrawRectangle(null, line, opening);
                g.DrawRectangle(
                    new SolidColorBrush(Color.FromArgb(180, 255, 234, 178)),
                    null,
                    new Rect(900 - 10 * scale, opening.Top - scale, 20 * scale, 2 * scale)
                );
            }
            foreach (int dx in new[] { -39, 39 })
            foreach (int dy in new[] { -60, 60 })
                g.DrawLine(line, new Point(900 + dx, 454 + dy), new Point(900 + dx * 24, 454 + dy * 24));
            g.DrawRectangle(Brushes.LemonChiffon, null, new Rect(877, 399, 46, 114));
            g.DrawRectangle(
                new LinearGradientBrush(Colors.Transparent, Color.FromArgb(215, 8, 15, 24), 90),
                null,
                new Rect(0, 550, 1600, 450)
            );
        }
        var result = new RenderTargetBitmap(1600, 1000, 96, 96, PixelFormats.Pbgra32);
        result.Render(scene);
        result.Freeze();
        return result;
    }
}
