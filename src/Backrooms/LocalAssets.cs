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
        "原版动态壁纸需要配套的 mmsjdy-mods.exe。";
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

    internal static Stream GameIcon(string name)
    {
        return typeof(LocalAssets).Assembly.GetManifestResourceStream(name);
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
        return Scene("LevelZero");
    }

    // Original offline artwork. The launcher never needs a network request for an image.
    internal static BitmapSource Scene(string name)
    {
        using (var stream = typeof(LocalAssets).Assembly.GetManifestResourceStream(name))
        {
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.StreamSource = stream;
            picture.EndInit();
            picture.Freeze();
            return picture;
        }
    }
}
