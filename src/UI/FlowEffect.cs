using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal sealed class FlowEffect : ShaderEffect
{
    private static readonly DependencyProperty InputProperty = ShaderEffect.RegisterPixelShaderSamplerProperty(
        "Input",
        typeof(FlowEffect),
        0,
        SamplingMode.Bilinear
    );

    private static readonly DependencyProperty FieldProperty = ShaderEffect.RegisterPixelShaderSamplerProperty(
        "Field",
        typeof(FlowEffect),
        1,
        SamplingMode.Bilinear
    );

    private static readonly DependencyProperty LevelProperty = ShaderEffect.RegisterPixelShaderSamplerProperty(
        "Level",
        typeof(FlowEffect),
        2,
        SamplingMode.Bilinear
    );

    private static readonly DependencyProperty AreaProperty = DependencyProperty.Register(
        "Area",
        typeof(Point4D),
        typeof(FlowEffect),
        new UIPropertyMetadata(new Point4D(0.0, 0.0, 1.0, 1.0), ShaderEffect.PixelShaderConstantCallback(0))
    );

    private static readonly DependencyProperty WindProperty = DependencyProperty.Register(
        "Wind",
        typeof(Point4D),
        typeof(FlowEffect),
        new UIPropertyMetadata(default(Point4D), ShaderEffect.PixelShaderConstantCallback(1))
    );

    private static readonly DependencyProperty HueProperty = DependencyProperty.Register(
        "Hue",
        typeof(System.Windows.Point),
        typeof(FlowEffect),
        new UIPropertyMetadata(default(System.Windows.Point), ShaderEffect.PixelShaderConstantCallback(2))
    );

    private static PixelShader code;

    private static System.Windows.Media.Brush field;

    private static System.Windows.Media.Brush level;

    private Rect area = new Rect(0.0, 0.0, 1.0, 1.0);

    private static double[] speeds = new double[8]
    {
        1.0,
        -0.16161616,
        0.0083333,
        -0.00019841,
        -0.5,
        0.041666666,
        -0.0013888889,
        2.4801587E-05,
    };

    private static System.Windows.Media.Brush Map(Stream s, PixelFormat fmt, int stride)
    {
        byte[] array = new byte[720 * stride];
        int num;
        for (int i = 0; i < array.Length; i += num)
        {
            num = s.Read(array, i, array.Length - i);
            if (num == 0)
            {
                throw new EndOfStreamException();
            }
        }
        BitmapSource bitmapSource = BitmapSource.Create(1280, 720, 96.0, 96.0, fmt, null, array, stride);
        bitmapSource.Freeze();
        ImageBrush imageBrush = new ImageBrush(bitmapSource);
        imageBrush.Stretch = Stretch.Fill;
        ImageBrush imageBrush2 = imageBrush;
        imageBrush2.Freeze();
        return imageBrush2;
    }

    public FlowEffect()
    {
        if (code == null)
        {
            PixelShader pixelShader = new PixelShader();
            using (Stream streamSource = LocalAssets.Open("Flow"))
            {
                pixelShader.SetStreamSource(streamSource);
            }
            pixelShader.Freeze();
            using (GZipStream s = new GZipStream(LocalAssets.Open("Field"), CompressionMode.Decompress))
            {
                field = Map(s, PixelFormats.Bgra32, 5120);
                level = Map(s, PixelFormats.Gray8, 1280);
            }
            code = pixelShader;
        }
        base.PixelShader = code;
        SetValue(InputProperty, Effect.ImplicitInput);
        SetValue(FieldProperty, field);
        SetValue(LevelProperty, level);
        DependencyProperty[] array = new DependencyProperty[6]
        {
            InputProperty,
            FieldProperty,
            LevelProperty,
            AreaProperty,
            WindProperty,
            HueProperty,
        };
        foreach (DependencyProperty dp in array)
        {
            UpdateShaderValue(dp);
        }
    }

    internal void Crop(Rect r)
    {
        area = r;
        SetValue(AreaProperty, new Point4D(r.X, r.Y, r.Width, r.Height));
    }

    internal void Time(double seconds, double volume)
    {
        double num = 0.0;
        double num2 = 0.0;
        double num3 = 0.0;
        double num4 = 0.0;
        for (int i = 0; i < 4; i++)
        {
            double num5 = speeds[i] * 5.0 * seconds;
            double num6 = 0.4 + speeds[i + 4] * 5.0 * seconds;
            num += Math.Cos(num5);
            num2 += Math.Sin(num5);
            num3 += Math.Cos(num6);
            num4 += Math.Sin(num6);
        }
        double num7 = -1.5906107;
        double num8 = 8.0 / 15.0;
        double num9 = (Math.Cos(num7) / num8 - Math.Sin(num7) * num8) * 0.0008 / area.Width;
        double num10 = (Math.Sin(num7) / num8 + Math.Cos(num7) * num8) * 0.0008 / area.Height;
        SetValue(WindProperty, new Point4D(num * num9, num2 * num9, num3 * num10, num4 * num10));
        SetValue(HueProperty, new System.Windows.Point(seconds * 0.25 % 1.0, volume));
    }
}

internal sealed class Meter : IDisposable
{
    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class Devices { }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    private interface IDevices
    {
        void Enum(int a, int b, out IntPtr c);

        void Default(int direction, int role, out IDevice d);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    private interface IDevice
    {
        void Activate(ref Guid g, int flags, IntPtr init, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [ComImport]
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPeak
    {
        void GetPeakValue(out float level);
    }

    private IPeak peak;

    private double last;

    internal Meter()
    {
        IDevices devices = (IDevices)new Devices();
        IDevice d = null;
        try
        {
            devices.Default(0, 1, out d);
            Guid g = typeof(IPeak).GUID;
            object o;
            d.Activate(ref g, 23, IntPtr.Zero, out o);
            peak = (IPeak)o;
        }
        finally
        {
            if (d != null)
            {
                Marshal.ReleaseComObject(d);
            }
            Marshal.ReleaseComObject(devices);
        }
    }

    public double Read()
    {
        float level;
        peak.GetPeakValue(out level);
        double num = Math.Max(0.0, Math.Min(1.0, ((double)level - 0.5) * 2.0));
        last = last * 0.73 + 0.27 * num * num * (3.0 - 2.0 * num);
        return last;
    }

    public void Dispose()
    {
        if (peak != null)
        {
            Marshal.ReleaseComObject(peak);
            peak = null;
        }
    }
}
