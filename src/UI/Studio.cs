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

internal partial class Studio : Window
{
    private sealed class Switch : System.Windows.Controls.Button
    {
        private readonly Border track;

        private readonly Border ball;

        private readonly TranslateTransform move = new TranslateTransform();

        public bool State;

        public Switch(string name, Action<bool> set)
        {
            Switch obj = this;
            base.Style = (Style)System.Windows.Application.Current.FindResource("Bare");
            base.Padding = new Thickness(0.0);
            base.Width = 46.0;
            base.Height = 32.0;
            AutomationProperties.SetName(this, name);
            ball = new Border
            {
                Width = 14.0,
                Height = 14.0,
                Background = System.Windows.Media.Brushes.White,
                CornerRadius = new CornerRadius(7.0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Margin = new Thickness(3.0, 0.0, 0.0, 0.0),
                RenderTransform = move,
            };
            track = Box(ball, "Off", 12);
            track.Width = 36.0;
            track.Height = 20.0;
            base.Content = track;
            RoutedEventHandler value = delegate
            {
                obj.Set(!obj.State, true);
                set(obj.State);
            };
            base.Click += value;
        }

        public void Set(bool value, bool anim = false)
        {
            State = value;
            Back(track, value ? "Solid" : "Off");
            double num = (value ? 16 : 0);
            if (anim)
            {
                Ease(move, TranslateTransform.XProperty, move.X, num, 160);
            }
            else
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                move.X = num;
            }
            AutomationProperties.SetItemStatus(this, value ? "已开启" : "已关闭");
            DawnUI.SwitchStyle(this, anim);
        }
    }

    private sealed class Row
    {
        public Module spec;

        public Switch toggle;

        public System.Windows.Controls.Button label;

        public Border wrap;

        public Viewbox icon;

        public TextBlock status;

        public bool installed;
    }

    private sealed class FolderHost : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle { get; private set; }

        public FolderHost(Window w)
        {
            Handle = new WindowInteropHelper(w).Handle;
        }
    }

    private static readonly Dictionary<string, string> shapes = new Dictionary<string, string>
    {
        { "logo", "M4 21 V3 H18 V6 M4 21 H18 V18 M9 12 H22 M17 7 L22 12 17 17 M4 3 L12 5 V9 M12 15 V19 L4 21" },
        { "mod", "M3 3 H10 V10 H3 Z M14 3 H21 V10 H14 Z M3 14 H10 V21 H3 Z M14 14 H21 V21 H14 Z" },
        {
            "key",
            "M3 5 H21 Q22 5 22 7 V17 Q22 19 20 19 H4 Q2 19 2 17 V7 Q2 5 3 5 M6 9 H6.8 M10 9 H10.8 M14 9 H14.8 M18 9 H18.2 M6 12 H6.8 M10 12 H10.8 M14 12 H14.8 M18 12 H18.2 M8 15 H16"
        },
        { "paint", "M9 3 L3 6 1 11 6 13 7 11 V21 H17 V11 L18 13 23 11 21 6 15 3 Q12 9 9 3 Z" },
        { "folder", "M3 6 Q3 4 5 4 H10 L12.5 6.5 H20 Q22 6.5 22 8 V18 Q22 20 20 20 H5 Q3 20 3 18 Z M3 10 H22" },
        { "refresh", "M21 10 A9 9 0 0 0 5 6 L3 9 M3 4 V9 H8 M3 14 A9 9 0 0 0 19 18 L21 15 M21 20 V15 H16" },
        { "undo", "M9 5 L3 11 9 17 M4 11 H14 Q21 11 21 19" },
        { "trash", "M3 6 H21 M9 6 V3 H15 V6 M5 6 L6.2 21 H17.8 L19 6 M10 10 V17 M14 10 V17" },
        { "apply", "M12 3 V15 M7 10 L12 15 17 10 M4 15 V20 H20 V15" },
        { "tick", "M4 12 L10 18 20 6" },
        { "close", "M5 5 L19 19 M5 19 L19 5" },
        { "max", "M4 4 H20 V20 H4 Z" },
        { "restore", "M4 8 H16 V20 H4 Z M8 8 V4 H20 V16 H16" },
        { "min", "M4 12 H20" },
        {
            "image",
            "M5 3 H19 Q21 3 21 5 V19 Q21 21 19 21 H5 Q3 21 3 19 V5 Q3 3 5 3 Z M3 17 L8 12 12 16 16 11 21 16 M9 7 A1.55 1.55 0 1 1 8.99 7"
        },
        { "expand", "M3 9 V3 H9 M15 3 H21 V9 M3 15 V21 H9 M15 21 H21 V15" },
        { "info", "M12 2 A10 10 0 1 0 12.01 2 M12 11 V16 M12 7.6 V8" },
        { "arrow", "M5 12 H20 M14 6 L20 12 14 18" },
        { "back", "M10 5 L3 12 10 19 M3 12 H21" },
        { "guide", "M4 10 L21 3 14 21 11 13 4 10 Z" },
        {
            "gaia",
            "M3 8 H20 V12 H16 L14 15 H10 L9 20 H4 L6 12 H3 Z M12 12 H6 M10 15 L11 12 M18 8 V6 M6 8 V6 M20 10 H22"
        },
        {
            "chat",
            "M3 5 Q3 3 5 3 H19 Q21 3 21 5 V15 Q21 17 19 17 H10 L5 21 V17 Q3 17 3 15 Z M7.5 8 H16.5 M7.5 12 H13"
        },
        { "fog", "M3 8 H13 A3 3 0 1 0 10 5 M3 12 H19 A2.5 2.5 0 1 1 16.5 14.5 M3 16 H10 A3 3 0 1 1 7 19" },
        { "font", "M2 18 L8 4 14 18 M4.5 13 H11.5 M16 10 Q22 7 22 12 V18 M22 14 Q15 12 15 16 Q15 21 22 16" },
        { "model", "M12 2 L21 7 V17 L12 22 3 17 V7 Z M3 7 L12 12 21 7 M12 12 V22 M7 5 L16 10" },
        { "cn", "M2 6 H14 M8 3 V6 M12 6 Q10 15 3 18 M5 10 Q7 14 12 16 M12 21 L17 9 22 21 M14 17 H20" },
        { "fov", "M2 12 Q12 -2 22 12 Q12 26 2 12 Z M12 8.6 A3.4 3.4 0 1 1 11.99 8.6" },
        {
            "room",
            "M9 4 A3.6 3.6 0 1 1 8.99 4 M2 20 Q2 14 9 14 Q16 14 16 20 M16 4 Q22 7 16 11 M18 14 Q22 15 22 20"
        },
        {
            "music",
            "M9 17 V6 L20 3 V15 M9 10 L20 7 M9 17 A3.3 2.7 0 1 1 8.99 16.96 M20 15 A3.3 2.7 0 1 1 19.99 14.96"
        },
        { "plus", "M4 12 H20 M12 4 V20" },
        { "save", "M4 3 H16 L21 8 V21 H4 Z M8 3 V9 H16 V3 M8 21 V14 H17 V21" },
        { "external", "M9 5 H4 V20 H19 V15 M11 13 L21 3 M14 3 H21 V10" },
        { "escquick", "M4 4 V10 H10 M4 10 A8.5 8.5 0 1 1 4 16 M12 8 V12 L15 14" },
        {
            "hostpanel",
            "M12 2 L21 6 V12 Q21 18 12 22 Q3 18 3 12 V6 Z M9 10 A3 3 0 1 1 15 10 A3 3 0 1 1 9 10 Z M7 17 Q12 11 17 17"
        },
    };

    private static readonly string[] themeNames = new string[4] { "晨曦", "深海", "青竹", "初雪" };

    private static readonly string[] tokens =
        "Bg Raised Well Line Txt Muted Dim Accent Solid Hover Glow Good Bad Off".Split(' ');

    private static readonly string[] themes = new string[4]
    {
        "F3F3F2 EDEDEB FFFFFF E2E2DF 151515 525252 696965 E0450D C73708 090E0D09 14FF5506 0D7752 B63730 CCCCC8",
        "101113 23242A 1B1C20 34353B F6F6F9 C2C4CA A0A3AD 8BB9FF 3263C8 13FFFFFF 224488FB 65DDBE FFA7AE 44546B",
        "0F1918 233732 172622 30433F F0FAF6 BCD0C7 99B2AA 67DAB5 007F62 13FFFFFF 2042D4AA 71E1B1 FFA7A5 425F56",
        "F4F5F7 E9EBEF FFFFFF E0E3E8 191C22 474D58 626A77 295AB1 214B98 0D111110 103361AE 16714E BF3835 C2C8D1",
    };

    private static bool Motion = true;

    private string prefDir;

    private int theme;

    private bool animated = true;

    private bool audio;

    private bool custom;

    private bool preview;

    private bool turning;

    private bool invalidFlow;

    private double horizontal = 60.0;

    private double vertical = 50.0;

    private double darkness;

    private BitmapSource stock;

    private BitmapSource personal;

    private Border art = new Border();

    private Border shade = new Border { IsHitTestVisible = false };

    private Grid leftFrame;

    private Grid mark;

    private Grid large;

    private Grid mainPane;

    private Grid root;

    private Grid artWrap;

    private ImageBrush image;

    private FlowEffect flow;

    private Meter meter;

    private readonly DispatcherTimer play = new DispatcherTimer(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(32.0),
    };

    private readonly DispatcherTimer saveTimer = new DispatcherTimer
    {
        Interval = TimeSpan.FromMilliseconds(315.0),
    };

    private readonly Stopwatch elapsed = new Stopwatch();

    private TextBlock optionsMessage;

    private TextBlock sourceTitle;

    private Border[] looks = new Border[4];

    private System.Windows.Controls.Button built;

    private System.Windows.Controls.Button import;

    private System.Windows.Controls.Button forget;

    private Slider horizontalBar;

    private Slider verticalBar;

    private Slider shadeBar;

    private Switch live;

    private Switch beat;

    private Switch ui;

    private bool settingsDirty;

    private bool syncing;

    private Border thumb;

    private readonly System.Windows.Controls.Button[] tabs = new System.Windows.Controls.Button[4];

    private readonly Grid board = new Grid();

    private readonly Border marker = new Border
    {
        Height = 3.0,
        CornerRadius = new CornerRadius(1.5),
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Bottom,
    };

    private readonly TranslateTransform slide = new TranslateTransform();

    private FrameworkElement[] pages = new FrameworkElement[4];

    private int active;

    private System.Windows.Controls.Button zoomButton;

    private bool busy;

    private bool testing;

    private readonly List<Row> mods = new List<Row>();

    private readonly List<System.Windows.Controls.Button> bulk = new List<System.Windows.Controls.Button>();

    private TextBlock count;

    private TextBlock location;

    private TextBlock status;

    private System.Windows.Controls.Button apply;

    private System.Windows.Controls.Button refresh;

    private System.Windows.Controls.Button browse;

    private System.Windows.Controls.Button undo;

    private System.Windows.Controls.Button remove;

    private Border bar;

    private Grid body;

    private ScrollViewer list;

    private Manager manager;

    private bool pending;

    private bool canRestore;
    private bool scriptUpdate;

    private string[] tips = new string[12]
    {
        "M 打开导航与设置",
        "B 选枪 · 左键射击 · R 换弹 · Y 检视",
        "Enter 输入 · Esc 取消",
        "进游戏自动生效",
        "支持中文翻译",
        "含第 7 张便条兼容补丁",
        "语言选择简体中文",
        "游戏设置中调节视野",
        "创建房间时设置人数",
        "最后一名队友倒下时播放",
        "1 秒内按 3 次 ESC 重开当前关卡",
        "F1 打开面板 · 仅房主可用",
    };

    private InputStore keyStore;

    private BindAction chosen;

    private System.Windows.Controls.TextBox search;

    private System.Windows.Controls.ComboBox group;

    private System.Windows.Controls.ComboBox device;

    private System.Windows.Controls.ComboBox keyCode;

    private System.Windows.Controls.CheckBox ctrl;

    private System.Windows.Controls.CheckBox alt;

    private System.Windows.Controls.CheckBox shift;

    private StackPanel actionList;

    private ScrollViewer actionsBox;

    private TextBlock keyStatus;

    private TextBlock keyInfo;

    private TextBlock keyName;

    private TextBlock help;

    private TextBlock noResult;

    private TextBlock comboHint;

    private Border captureScreen;

    private Grid keyRoot;

    private WrapPanel shortcuts;

    private WrapPanel currentKeys;

    private System.Windows.Controls.Button recover;

    private System.Windows.Controls.Button saveKeys;

    private System.Windows.Controls.Button preset;

    private bool capturing;

    private FrameworkElement keyEdit;

    private Dictionary<string, System.Windows.Controls.Button> actionButtons =
        new Dictionary<string, System.Windows.Controls.Button>();

    private string Config
    {
        get { return System.IO.Path.Combine(prefDir, "look.txt"); }
    }

    private string UserArt
    {
        get { return System.IO.Path.Combine(prefDir, "wall.dat"); }
    }

    private InputModel Model
    {
        get { return keyStore.Model; }
    }

    private static System.Windows.Media.Color C(string hex)
    {
        return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#" + hex);
    }

    private static SolidColorBrush BrushOf(string hex)
    {
        return new SolidColorBrush(C(hex));
    }

    private static void Res(FrameworkElement e, DependencyProperty p, string name)
    {
        e.SetResourceReference(p, name);
    }

    private static void Fore(FrameworkElement e, string key)
    {
        Res(
            e,
            (e is TextBlock) ? TextBlock.ForegroundProperty : System.Windows.Controls.Control.ForegroundProperty,
            key
        );
    }

    private static void Back(FrameworkElement e, string k)
    {
        Res(
            e,
            (e is System.Windows.Controls.Panel)
                ? System.Windows.Controls.Panel.BackgroundProperty
                : ((e is Border) ? Border.BackgroundProperty : System.Windows.Controls.Control.BackgroundProperty),
            k
        );
    }

    private static void Tip(FrameworkElement e, string value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            e.ToolTip = value;
            ToolTipService.SetInitialShowDelay(e, 350);
            ToolTipService.SetShowDuration(e, 16000);
            AutomationProperties.SetName(e, value.Split('\n')[0]);
        }
    }

    private static ColumnDefinition Col(double star = 1.0)
    {
        ColumnDefinition columnDefinition = new ColumnDefinition();
        columnDefinition.Width = (
            (star > 0.0)
                ? new GridLength(star, GridUnitType.Star)
                : ((star == 0.0) ? GridLength.Auto : new GridLength(0.0 - star))
        );
        return columnDefinition;
    }

    private static Grid GridOf(params double[] sizes)
    {
        Grid grid = new Grid();
        foreach (double star in sizes)
        {
            grid.ColumnDefinitions.Add(Col(star));
        }
        return grid;
    }

    private static Grid Rows(params double[] sizes)
    {
        Grid grid = new Grid();
        foreach (double star in sizes)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = Col(star).Width });
        }
        return grid;
    }

    private static T Put<T>(Grid g, T ui, int column = 0, int row = 0)
        where T : UIElement
    {
        Grid.SetRow(ui, row);
        Grid.SetColumn(ui, column);
        g.Children.Add(ui);
        return ui;
    }

    private static T Pad<T>(T t, double l = 0.0, double top = 0.0, double r = 0.0, double b = 0.0)
        where T : FrameworkElement
    {
        t.Margin = new Thickness(l, top, r, b);
        return t;
    }

    private static StackPanel Line(params UIElement[] items)
    {
        StackPanel stackPanel = new StackPanel();
        stackPanel.Orientation = System.Windows.Controls.Orientation.Horizontal;
        stackPanel.VerticalAlignment = VerticalAlignment.Center;
        StackPanel stackPanel2 = stackPanel;
        foreach (UIElement element in items)
        {
            stackPanel2.Children.Add(element);
        }
        return stackPanel2;
    }

    private static TextBlock T(string text, double size = 14.0, string key = "Txt", bool strong = false)
    {
        TextBlock textBlock = new TextBlock();
        textBlock.Text = text;
        textBlock.VerticalAlignment = VerticalAlignment.Center;
        textBlock.FontSize = size;
        textBlock.FontWeight = (strong ? FontWeights.SemiBold : FontWeights.Normal);
        textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        TextBlock textBlock2 = textBlock;
        if (key != null)
        {
            Fore(textBlock2, key);
        }
        return textBlock2;
    }

    private static TextBlock Note(string text, double size = 13.0, string key = "Muted")
    {
        TextBlock textBlock = T(text, size, key);
        textBlock.TextWrapping = TextWrapping.Wrap;
        textBlock.LineHeight = size * 1.7;
        textBlock.TextTrimming = TextTrimming.None;
        return textBlock;
    }

    private static Border Box(UIElement child, string back = "Well", int corner = 7, bool edge = false)
    {
        Border border = new Border();
        border.Child = child;
        border.CornerRadius = new CornerRadius(corner);
        Border border2 = border;
        if (back != null)
        {
            Back(border2, back);
        }
        if (edge)
        {
            border2.BorderThickness = new Thickness(1.0);
            Res(border2, Border.BorderBrushProperty, "Line");
        }
        return border2;
    }

    private static Border Rule()
    {
        Border border = Box(null, "Line", 0);
        border.Height = 1.0;
        return border;
    }

    private static Viewbox I(string name, double n = 18.0, string color = null, double stroke = 1.8)
    {
        System.Windows.Shapes.Path path = new System.Windows.Shapes.Path();
        path.Data = Geometry.Parse(shapes[name]);
        path.StrokeThickness = stroke;
        path.StrokeLineJoin = PenLineJoin.Round;
        path.StrokeStartLineCap = PenLineCap.Round;
        path.StrokeEndLineCap = PenLineCap.Round;
        System.Windows.Shapes.Path path2 = path;
        if (color != null)
        {
            Res(path2, Shape.StrokeProperty, color);
        }
        else
        {
            path2.SetBinding(
                Shape.StrokeProperty,
                new System.Windows.Data.Binding("Foreground")
                {
                    RelativeSource = new RelativeSource(
                        RelativeSourceMode.FindAncestor,
                        typeof(System.Windows.Controls.Control),
                        1
                    ),
                }
            );
        }
        Grid grid = new Grid();
        grid.Width = 24.0;
        grid.Height = 24.0;
        Grid grid2 = grid;
        grid2.Children.Add(path2);
        Viewbox viewbox = new Viewbox();
        viewbox.Width = n;
        viewbox.Height = n;
        viewbox.Child = grid2;
        viewbox.VerticalAlignment = VerticalAlignment.Center;
        return viewbox;
    }

    private static System.Windows.Controls.Button Btn(
        string text,
        Action click,
        string style = "Soft",
        string icon = null,
        string tip = null,
        double sz = 17.0
    )
    {
        System.Windows.Controls.Button button = new System.Windows.Controls.Button();
        button.Style = (Style)System.Windows.Application.Current.FindResource(style);
        button.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Controls.Button button2 = button;
        if (icon != null)
        {
            Viewbox viewbox = I(icon, sz);
            button2.Content = (
                string.IsNullOrEmpty(text)
                    ? ((object)viewbox)
                    : (
                        (object)Line(
                            Pad(viewbox, 0.0, 0.0, 7.0),
                            T(text, (style == "Primary") ? 14 : 13, null, style == "Primary")
                        )
                    )
            );
        }
        else
        {
            button2.Content = text;
        }
        if (click != null)
        {
            button2.Click += delegate
            {
                click();
            };
        }
        Tip(button2, tip);
        if (!string.IsNullOrEmpty(text))
        {
            AutomationProperties.SetName(button2, text);
        }
        return button2;
    }

    private static ScrollViewer Scroll(UIElement child)
    {
        ScrollViewer scrollViewer = new ScrollViewer();
        scrollViewer.Content = child;
        scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        scrollViewer.PanningMode = PanningMode.VerticalOnly;
        scrollViewer.Focusable = false;
        return scrollViewer;
    }

    private static void Ease(Animatable obj, DependencyProperty prop, double a, double b, int ms)
    {
        Curve.Ease(obj, prop, a, b, ms);
    }

    private static void Fade(UIElement el, double a, double b, int ms)
    {
        Curve.Fade(el, a, b, ms);
    }

    private static void Reveal(FrameworkElement el, int shift = 9)
    {
        Curve.Reveal(el, shift);
    }

    private static void UsePalette(int i, bool transition)
    {
        string[] array = themes[i].Split(' ');
        for (int j = 0; j < array.Length; j++)
        {
            string text = tokens[j];
            SolidColorBrush solidColorBrush =
                System.Windows.Application.Current.TryFindResource(text) as SolidColorBrush;
            SolidColorBrush solidColorBrush2 = BrushOf(array[j]);
            if (transition && Motion && solidColorBrush != null)
            {
                solidColorBrush2.BeginAnimation(
                    SolidColorBrush.ColorProperty,
                    new ColorAnimation(
                        solidColorBrush.Color,
                        solidColorBrush2.Color,
                        TimeSpan.FromMilliseconds(210.0)
                    )
                    {
                        FillBehavior = FillBehavior.Stop,
                    }
                );
            }
            System.Windows.Application.Current.Resources[text] = solidColorBrush2;
        }
    }

    private static void LoadStyles()
    {
        using (Stream stream = Package.Resource("Styles"))
        {
            System.Windows.Application.Current.Resources.MergedDictionaries.Add(
                (ResourceDictionary)XamlReader.Load(stream)
            );
        }
    }

    private static string ErrorText(Exception e)
    {
        return e.GetBaseException().Message;
    }

    private static BitmapSource LoadImage(Stream s)
    {
        BitmapDecoder bitmapDecoder = BitmapDecoder.Create(
            s,
            BitmapCreateOptions.IgnoreColorProfile,
            BitmapCacheOption.Default
        );
        Package.Check(
            bitmapDecoder is PngBitmapDecoder
                || bitmapDecoder is JpegBitmapDecoder
                || bitmapDecoder is BmpBitmapDecoder,
            "请选择 JPG、PNG 或 BMP 图片。"
        );
        BitmapFrame bitmapFrame = bitmapDecoder.Frames[0];
        int pixelWidth = bitmapFrame.PixelWidth;
        int pixelHeight = bitmapFrame.PixelHeight;
        Package.Check(
            pixelWidth >= 1
                && pixelHeight >= 1
                && pixelWidth <= 24000
                && pixelHeight <= 24000
                && (long)pixelWidth * (long)pixelHeight <= 80000000,
            "图片太大，请选择 8000 万像素以内的图片。"
        );
        ushort num = 1;
        try
        {
            BitmapMetadata bitmapMetadata = bitmapFrame.Metadata as BitmapMetadata;
            if (bitmapMetadata != null && bitmapDecoder is JpegBitmapDecoder)
            {
                num = Convert.ToUInt16(bitmapMetadata.GetQuery("/app1/ifd/{ushort=274}"));
            }
        }
        catch { }
        s.Position = 0L;
        BitmapImage bitmapImage = new BitmapImage();
        bitmapImage.BeginInit();
        bitmapImage.StreamSource = s;
        bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
        bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (Math.Max(pixelWidth, pixelHeight) > 3840)
        {
            if (pixelWidth > pixelHeight)
            {
                bitmapImage.DecodePixelWidth = 3840;
            }
            else
            {
                bitmapImage.DecodePixelHeight = 3840;
            }
        }
        if (num == 6)
        {
            bitmapImage.Rotation = Rotation.Rotate90;
        }
        if (num == 3)
        {
            bitmapImage.Rotation = Rotation.Rotate180;
        }
        if (num == 8)
        {
            bitmapImage.Rotation = Rotation.Rotate270;
        }
        bitmapImage.EndInit();
        bitmapImage.Freeze();
        return bitmapImage;
    }

    private static byte[] ReadPicture(string file)
    {
        FileInfo fileInfo = new FileInfo(file);
        Package.Check(
            fileInfo.Exists && fileInfo.Length > 0 && fileInfo.Length <= 41943040,
            "请选择不超过 40 MB 的本地图片。"
        );
        return File.ReadAllBytes(file);
    }

    private void ReadSettings()
    {
        theme = 3;
        stock = LocalAssets.Wallpaper();
        invalidFlow = !LocalAssets.HasOriginal;
        try
        {
            if (File.Exists(Config) && new FileInfo(Config).Length < 200)
            {
                int[] array = File.ReadAllText(Config).Trim().Split(',').Select(int.Parse).ToArray();
                if (
                    array.Length == 8
                    && array.All((int i) => i >= 0 && i <= 100)
                    && array[0] < 4
                    && array[7] <= 65
                )
                {
                    theme = array[0];
                    animated = array[1] == 1;
                    Motion = array[2] == 1;
                    audio = array[3] == 1;
                    custom = array[4] == 1;
                    horizontal = array[5];
                    vertical = array[6];
                    darkness = array[7];
                }
            }
            if (File.Exists(UserArt))
            {
                using (MemoryStream s = new MemoryStream(ReadPicture(UserArt)))
                {
                    personal = LoadImage(s);
                }
            }
        }
        catch { }
        if (custom && personal == null)
        {
            custom = false;
            horizontal = 60.0;
            vertical = 50.0;
        }
        UsePalette(theme, false);
        saveTimer.Tick += delegate
        {
            SavePrefs();
        };
    }

    private void Atomic(string file, byte[] bytes)
    {
        Directory.CreateDirectory(prefDir);
        GamePath.NoLink(prefDir);
        GamePath.NoLink(file);
        string text = System.IO.Path.Combine(prefDir, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (
                FileStream fileStream = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None)
            )
            {
                fileStream.Write(bytes, 0, bytes.Length);
                fileStream.Flush(true);
            }
            if (File.Exists(file))
            {
                File.Replace(text, file, null);
            }
            else
            {
                File.Move(text, file);
            }
        }
        finally
        {
            if (File.Exists(text))
            {
                File.Delete(text);
            }
        }
    }

    private void SavePrefs()
    {
        saveTimer.Stop();
        if (!settingsDirty)
        {
            return;
        }
        try
        {
            int[] values = new int[8]
            {
                theme,
                animated ? 1 : 0,
                Motion ? 1 : 0,
                audio ? 1 : 0,
                custom ? 1 : 0,
                (int)horizontal,
                (int)vertical,
                (int)darkness,
            };
            Atomic(Config, Encoding.ASCII.GetBytes(string.Join(",", values)));
            settingsDirty = false;
        }
        catch
        {
            if (optionsMessage != null)
            {
                optionsMessage.Text = "外观暂时只在本次打开时生效，无法保存到本机。";
            }
        }
    }

    private void Remember()
    {
        settingsDirty = true;
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void PlayState()
    {
        if (
            animated
            && !custom
            && !invalidFlow
            && base.WindowState != WindowState.Minimized
            && leftFrame.IsVisible
        )
        {
            try
            {
                if (flow == null)
                {
                    flow = new FlowEffect();
                }
                if (image != null)
                {
                    flow.Crop(image.Viewbox);
                }
                if (audio && meter == null)
                {
                    try
                    {
                        meter = new Meter();
                    }
                    catch
                    {
                        AudioUnavailable();
                    }
                }
                if (!audio)
                {
                    StopMeter();
                }
                art.Effect = flow;
                elapsed.Start();
                play.Start();
                return;
            }
            catch
            {
                DisableFlow();
                return;
            }
        }
        play.Stop();
        elapsed.Stop();
        StopMeter();
        art.Effect = null;
    }

    private void DisableFlow()
    {
        invalidFlow = true;
        art.Effect = null;
        play.Stop();
        elapsed.Stop();
        StopMeter();
        Sync();
        if (optionsMessage != null)
        {
            optionsMessage.Text = "图形效果暂不可用，已切换到静态原图。";
        }
    }

    private void AudioUnavailable()
    {
        StopMeter();
        audio = false;
        if (beat != null)
        {
            beat.Set(false);
        }
        if (optionsMessage != null)
        {
            optionsMessage.Text = "当前没有可用的扬声器音量数据，其他效果照常播放。";
        }
    }

    private void StopMeter()
    {
        if (meter != null)
        {
            meter.Dispose();
            meter = null;
        }
    }

    private void PaintTick()
    {
        if (flow == null || !play.IsEnabled)
        {
            return;
        }
        double volume = 0.0;
        if (meter != null)
        {
            try
            {
                volume = meter.Read();
            }
            catch
            {
                AudioUnavailable();
            }
        }
        try
        {
            flow.Time(elapsed.Elapsed.TotalSeconds, volume);
        }
        catch
        {
            DisableFlow();
        }
    }

    private void SetArt(bool fade = true)
    {
        image = new ImageBrush(custom ? personal : stock)
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
        };
        art.Background = image;
        PositionArt();
        PlayState();
        if (fade)
        {
            Fade(art, 0.25, 1.0, 320);
        }
    }

    private void PositionArt()
    {
        if (image == null || leftFrame == null)
        {
            return;
        }
        double actualWidth = leftFrame.ActualWidth;
        double actualHeight = leftFrame.ActualHeight;
        if (actualWidth < 1.0 || actualHeight < 1.0)
        {
            return;
        }
        BitmapSource bitmapSource = (custom ? personal : stock);
        double num = (double)bitmapSource.PixelWidth / (double)bitmapSource.PixelHeight;
        double num2 = (custom ? 1.0 : 0.975);
        if (preview)
        {
            art.Width = Math.Min(actualWidth, actualHeight * num / num2);
            art.Height = art.Width / num * num2;
            image.Viewbox = new Rect(0.0, 0.0, 1.0, num2);
        }
        else
        {
            art.Width = double.NaN;
            art.Height = double.NaN;
            double num3 = Math.Min(1.0, actualWidth / actualHeight / num * num2);
            double num4 = Math.Min(num2, num * actualHeight / actualWidth);
            double num5 = horizontal / 100.0;
            if (!custom)
            {
                double num6 = Math.Max(0.31, Math.Min(0.8, (0.565 - 0.485 * num3) / Math.Max(0.0001, 1.0 - num3)));
                num5 = ((num5 < 0.6) ? (num5 * num6 / 0.6) : (num6 + (num5 - 0.6) * (1.0 - num6) / 0.4));
            }
            image.Viewbox = new Rect(num5 * (1.0 - num3), vertical / 100.0 * (num2 - num4), num3, num4);
        }
        if (flow != null)
        {
            flow.Crop(image.Viewbox);
        }
        shade.Opacity = darkness / 100.0;
        if (horizontalBar != null)
        {
            horizontalBar.IsEnabled = image.Viewbox.Width < 0.999;
            verticalBar.IsEnabled = image.Viewbox.Height < num2 - 0.001;
        }
    }

    private Grid Artwork()
    {
        leftFrame = new Grid { Background = BrushOf("101016"), ClipToBounds = true };
        artWrap = Put(leftFrame, new Grid());
        Put(artWrap, art);
        Put(artWrap, shade);
        shade.Background = System.Windows.Media.Brushes.Black;
        mark = Put(leftFrame, new Grid());
        LinearGradientBrush linearGradientBrush = new LinearGradientBrush();
        linearGradientBrush.StartPoint = new System.Windows.Point(0.0, 0.0);
        linearGradientBrush.EndPoint = new System.Windows.Point(0.0, 1.0);
        LinearGradientBrush linearGradientBrush2 = linearGradientBrush;
        GradientStop[] array = new GradientStop[5]
        {
            new GradientStop(C("83070A16"), 0.0),
            new GradientStop(C("000A0914"), 0.18),
            new GradientStop(C("00090915"), 0.47),
            new GradientStop(C("610B0B16"), 0.655),
            new GradientStop(C("F70C0D15"), 1.0),
        };
        foreach (GradientStop value in array)
        {
            linearGradientBrush2.GradientStops.Add(value);
        }
        mark.Background = linearGradientBrush2;
        Viewbox viewbox = I("logo", 27.0, "Paper", 2.0);
        StackPanel stackPanel = Line(
            viewbox,
            Pad(T("Mimi-mods", 17.0, "Paper", true), 9.0),
            Pad(T("v" + ReleaseUpdate.Current.ToString(), 12.0, "Paper"), 10.0, 2.0)
        );
        stackPanel.Children[2].Opacity = 0.77;
        stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        stackPanel.VerticalAlignment = VerticalAlignment.Top;
        Put(mark, Pad(stackPanel, 26.0, 23.0));
        StackPanel stackPanel2 = new StackPanel();
        stackPanel2.VerticalAlignment = VerticalAlignment.Bottom;
        stackPanel2.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
        StackPanel stackPanel3 = stackPanel2;
        TextBlock textBlock = T("逃离后室", 54.0, "Paper", true);
        textBlock.FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI");
        textBlock.FontWeight = FontWeights.Bold;
        textBlock.RenderTransform = new SkewTransform(-8.0, 0.0);
        textBlock.Effect = new DropShadowEffect
        {
            Color = Colors.Black,
            BlurRadius = 19.0,
            Opacity = 0.32,
            ShadowDepth = 3.0,
        };
        TextBlock textBlock2 = T("E S C A P E   T H E   B A C K R O O M S", 11.7, "Paper", true);
        textBlock2.Opacity = 0.87;
        StackPanel stackPanel4 = new StackPanel();
        stackPanel4.Children.Add(Pad(textBlock, 4.0));
        stackPanel4.Children.Add(Pad(textBlock2, 0.0, 3.0));
        Viewbox viewbox2 = new Viewbox();
        viewbox2.Stretch = Stretch.Uniform;
        viewbox2.StretchDirection = StretchDirection.DownOnly;
        viewbox2.Child = stackPanel4;
        viewbox2.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        Viewbox element = viewbox2;
        stackPanel3.Children.Add(element);
        Grid grid = GridOf(0.0, 0.0, 1.0);
        Put(grid, Btn("更换背景", Pick, "Glass", "image"));
        Put(
            grid,
            Pad(
                Btn(
                    "",
                    delegate
                    {
                        PreviewArt(true);
                    },
                    "Glass",
                    "expand",
                    "查看完整壁纸"
                ),
                9.0
            ),
            1
        );
        stackPanel3.Children.Add(Pad(grid, 0.0, 25.0));
        Put(mark, Pad(stackPanel3, 30.0, 0.0, 24.0, 31.0));
        large = Put(
            leftFrame,
            new Grid { Visibility = Visibility.Collapsed, Background = System.Windows.Media.Brushes.Transparent }
        );
        System.Windows.Controls.Button button = Btn(
            "返回",
            delegate
            {
                PreviewArt(false);
            },
            "Glass",
            "back",
            "返回管理器  Esc"
        );
        button.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
        button.VerticalAlignment = VerticalAlignment.Top;
        Put(large, Pad(button, 0.0, 20.0, 20.0));
        leftFrame.SizeChanged += delegate
        {
            PositionArt();
        };
        leftFrame.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs ev)
        {
            if (!InsideButton(ev.OriginalSource))
            {
                if (ev.ClickCount == 2)
                {
                    PreviewArt(!preview);
                }
                else if (ev.LeftButton == MouseButtonState.Pressed)
                {
                    DragMove();
                }
            }
        };
        play.Tick += delegate
        {
            PaintTick();
        };
        return leftFrame;
    }

    private void PreviewArt(bool on)
    {
        if (!busy && !capturing)
        {
            preview = on;
            Grid grid = mainPane;
            Visibility visibility = (mark.Visibility = (on ? Visibility.Collapsed : Visibility.Visible));
            grid.Visibility = visibility;
            large.Visibility = ((!on) ? Visibility.Collapsed : Visibility.Visible);
            Grid.SetColumnSpan(leftFrame, (!on) ? 1 : 2);
            Fit();
            PositionArt();
            Fade(art, 0.32, 1.0, 220);
            DawnUI.PreviewChanged(this);
        }
    }

    private void Pick()
    {
        if (!busy && !turning)
        {
            Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog();
            openFileDialog.Title = "选择一张本地背景";
            openFileDialog.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp";
            openFileDialog.Multiselect = false;
            openFileDialog.CheckFileExists = true;
            Microsoft.Win32.OpenFileDialog openFileDialog2 = openFileDialog;
            if (openFileDialog2.ShowDialog(this) == true)
            {
                ImportPicture(openFileDialog2.FileName);
            }
        }
    }

    private void ImportPicture(string file)
    {
        if (busy || turning)
        {
            return;
        }
        turning = true;
        try
        {
            byte[] array = ReadPicture(file);
            BitmapSource bitmapSource;
            using (MemoryStream s = new MemoryStream(array))
            {
                bitmapSource = LoadImage(s);
            }
            Atomic(UserArt, array);
            personal = bitmapSource;
            ChoosePicture(true);
        }
        catch (Exception e)
        {
            Alert("背景未更改", "请使用不超过 40 MB 的 JPG、PNG 或 BMP 图片。\n" + ErrorText(e));
        }
        finally
        {
            turning = false;
        }
    }

    private void ChoosePicture(bool which)
    {
        if (which && personal == null)
        {
            Pick();
            return;
        }
        custom = which;
        horizontal = (which ? 50 : 60);
        vertical = 50.0;
        darkness = 0.0;
        SetArt();
        Sync();
        Remember();
    }

    private void Forget()
    {
        if (!Ask("移除自选图片", "将移除管理器保存的本地副本，原图会保留。", "移除副本"))
        {
            return;
        }
        try
        {
            GamePath.NoLink(UserArt);
            File.Delete(UserArt);
            personal = null;
            ChoosePicture(false);
        }
        catch (Exception e)
        {
            Alert("无法移除", ErrorText(e));
        }
    }

    private Grid pair(string name, string desc, UIElement widget)
    {
        Grid grid = GridOf(1.0, 0.0);
        StackPanel stackPanel = new StackPanel();
        stackPanel.VerticalAlignment = VerticalAlignment.Center;
        StackPanel stackPanel2 = stackPanel;
        stackPanel2.Children.Add(T(name, 14.0, "Txt", true));
        if (desc != null)
        {
            stackPanel2.Children.Add(Pad(T(desc, 12.5, "Dim"), 0.0, 3.0));
        }
        Put(grid, Pad(stackPanel2, 0.0, 0.0, 14.0));
        Put(grid, widget, 1);
        grid.MinHeight = ((desc == null) ? 39 : 57);
        return grid;
    }

    private Slider Slide(string title, int max, Action<double> change)
    {
        Slider sl = new Slider
        {
            Minimum = 0.0,
            Maximum = max,
            TickFrequency = 1.0,
            IsSnapToTickEnabled = true,
            IsMoveToPointEnabled = true,
            Width = 236.0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(sl, title);
        sl.ValueChanged += delegate
        {
            if (!syncing)
            {
                change(sl.Value);
                PositionArt();
                Remember();
            }
        };
        return sl;
    }

    private void Sync()
    {
        if (sourceTitle != null)
        {
            syncing = true;
            built.Content = (custom ? "使用默认" : "正在使用");
            built.IsEnabled = custom;
            thumb.Background = new ImageBrush(custom ? personal : stock)
            {
                Stretch = Stretch.UniformToFill,
                Viewbox = (custom ? new Rect(0.0, 0.0, 1.0, 1.0) : new Rect(0.3, 0.0, 0.55, 0.97)),
            };
            sourceTitle.Text = (
                custom ? "自选背景"
                : LocalAssets.HasOriginal ? "makima csm rainbow eyes"
                : "零层 · 迷廊"
            );
            optionsMessage.Text = (
                custom
                    ? ("本机静态图片  ·  " + personal.PixelWidth + " × " + personal.PixelHeight)
                    : "Wallpaper Engine  ·  2560 × 1440"
            );
            if (invalidFlow && !custom)
            {
                optionsMessage.Text = LocalAssets.HasOriginal
                    ? "当前图形效果不可用，已显示静态原图。"
                    : "内置静态背景  ·  1600 × 1000";
            }
            if (personal == null)
            {
                import.Content = "选择图片";
            }
            else if (custom)
            {
                import.Content = "更换图片";
            }
            else
            {
                import.Content = "使用自选";
            }
            forget.Visibility = ((personal == null) ? Visibility.Collapsed : Visibility.Visible);
            live.IsEnabled = !custom && !invalidFlow;
            beat.IsEnabled = live.IsEnabled && animated;
            live.Set(animated && live.IsEnabled);
            beat.Set(audio && beat.IsEnabled);
            ui.Set(Motion);
            shadeBar.Value = darkness;
            horizontalBar.Value = horizontal;
            verticalBar.Value = vertical;
            PositionArt();
            for (int i = 0; i < 4; i++)
            {
                Border border = looks[i];
                Res(border, Border.BorderBrushProperty, (theme == i) ? "Accent" : "Line");
                border.BorderThickness = new Thickness((theme != i) ? 1 : 2);
                ((Grid)border.Child).Children[2].Visibility = (
                    (theme != i) ? Visibility.Hidden : Visibility.Visible
                );
            }
            syncing = false;
            DawnUI.SettingsChanged(this);
        }
    }

    private void SelectLook(int x)
    {
        theme = x;
        UsePalette(theme, true);
        Sync();
        Remember();
    }

    private FrameworkElement OptionPage()
    {
        StackPanel stackPanel = new StackPanel();
        Grid grid = GridOf(1.0, 0.0);
        Put(grid, T("主题颜色", 17.0, "Txt", true));
        Put(
            grid,
            Btn(
                "恢复默认外观",
                delegate
                {
                    theme = 3;
                    Motion = true;
                    audio = false;
                    animated = true;
                    UsePalette(3, true);
                    ChoosePicture(false);
                },
                "Bare",
                "undo"
            ),
            1
        );
        stackPanel.Children.Add(Pad(grid, 0.0, 14.0, 0.0, 12.0));
        Grid grid2 = GridOf(1.0, 1.0, 1.0, 1.0);
        for (int num = 0; num < 4; num++)
        {
            int id = num;
            string[] array = themes[num].Split(' ');
            Grid grid3 = GridOf(0.0, 1.0, 0.0);
            StackPanel stackPanel2 = Line();
            int[] array2 = new int[3] { 2, 3, 8 };
            foreach (int num3 in array2)
            {
                stackPanel2.Children.Add(
                    Pad(
                        new Ellipse
                        {
                            Width = 18.0,
                            Height = 18.0,
                            Fill = BrushOf(array[num3]),
                            Stroke = BrushOf(array[4]),
                            StrokeThickness = 0.25,
                        },
                        -4.0
                    )
                );
            }
            Put(grid3, Pad(stackPanel2, 13.0, 0.0, 6.0));
            TextBlock textBlock = T(themeNames[num], 13.0, null, true);
            textBlock.Foreground = BrushOf(array[4]);
            Put(grid3, textBlock, 1);
            Viewbox t = I("tick", 15.0, "Accent", 2.8);
            Put(grid3, Pad(t, 0.0, 0.0, 5.0), 2);
            Border border = (looks[num] = Box(grid3, null, 7, true));
            border.Height = 54.0;
            border.Background = BrushOf(array[0]);
            System.Windows.Controls.Button button = Btn(
                "",
                delegate
                {
                    SelectLook(id);
                },
                "Bare"
            );
            button.Content = border;
            button.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch;
            button.Padding = new Thickness(0.0);
            AutomationProperties.SetName(button, themeNames[num] + "主题");
            Put(grid2, Pad(button, (num != 0) ? 4 : 0, 0.0, (num != 3) ? 4 : 0), num);
        }
        stackPanel.Children.Add(grid2);
        Grid grid4 = GridOf(1.0, 0.0);
        Put(grid4, T("背景图片", 17.0, "Txt", true));
        Put(
            grid4,
            Btn(
                "查看原图",
                delegate
                {
                    PreviewArt(true);
                },
                "Bare",
                "expand"
            ),
            1
        );
        stackPanel.Children.Add(Pad(grid4, 0.0, 23.0, 0.0, 10.0));
        Grid grid5 = GridOf(0.0, 1.0, 0.0);
        thumb = Box(null, null, 5);
        RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.HighQuality);
        thumb.Width = 62.0;
        thumb.Height = 51.0;
        Put(grid5, thumb);
        StackPanel stackPanel3 = new StackPanel();
        stackPanel3.VerticalAlignment = VerticalAlignment.Center;
        StackPanel stackPanel4 = stackPanel3;
        sourceTitle = T("", 14.0, "Txt", true);
        optionsMessage = T("", 12.0, "Dim");
        stackPanel4.Children.Add(sourceTitle);
        stackPanel4.Children.Add(Pad(optionsMessage, 0.0, 4.0));
        Put(grid5, Pad(stackPanel4, 12.0, 0.0, 8.0), 1);
        built = Btn(
            "",
            delegate
            {
                ChoosePicture(false);
            }
        );
        import = Btn(
            "",
            delegate
            {
                if (!custom && personal != null)
                {
                    ChoosePicture(true);
                }
                else
                {
                    Pick();
                }
            }
        );
        forget = Btn("", Forget, "Bare", "trash", "移除本地自选副本");
        Put(grid5, Line(built, Pad(import, 7.0), Pad(forget, 4.0)), 2);
        Border border2 = Box(Pad(grid5, 13.0, 12.0, 12.0, 12.0), "Well", 8, true);
        border2.AllowDrop = true;
        border2.DragOver += delegate(object o, System.Windows.DragEventArgs e)
        {
            e.Effects = (
                e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)
                    ? System.Windows.DragDropEffects.Copy
                    : System.Windows.DragDropEffects.None
            );
            e.Handled = true;
        };
        border2.Drop += delegate(object o, System.Windows.DragEventArgs e)
        {
            string[] array3 = e.Data.GetData(System.Windows.DataFormats.FileDrop) as string[];
            if (array3 != null && array3.Length == 1)
            {
                ImportPicture(array3[0]);
            }
            e.Handled = true;
        };
        stackPanel.Children.Add(border2);
        stackPanel.Children.Add(
            Pad(T("可拖入 JPG、PNG 或 BMP 图片，最大 40 MB。仅保存在本机。", 12.0, "Dim"), 0.0, 7.0, 0.0, 6.0)
        );
        horizontalBar = Slide(
            "水平位置",
            100,
            delegate(double v)
            {
                horizontal = v;
            }
        );
        verticalBar = Slide(
            "垂直位置",
            100,
            delegate(double v)
            {
                vertical = v;
            }
        );
        shadeBar = Slide(
            "背景压暗",
            65,
            delegate(double v)
            {
                darkness = v;
            }
        );
        stackPanel.Children.Add(pair("水平位置", null, horizontalBar));
        stackPanel.Children.Add(pair("垂直位置", null, verticalBar));
        stackPanel.Children.Add(pair("背景压暗", null, shadeBar));
        stackPanel.Children.Add(Pad(Rule(), 0.0, 10.0, 0.0, 9.0));
        live = new Switch(
            "动态壁纸",
            delegate(bool v)
            {
                animated = v;
                Sync();
                PlayState();
                Remember();
            }
        );
        beat = new Switch(
            "音量联动",
            delegate(bool v)
            {
                audio = v;
                PlayState();
                Remember();
            }
        );
        ui = new Switch(
            "界面动画",
            delegate(bool v)
            {
                Motion = v;
                Remember();
            }
        );
        stackPanel.Children.Add(
            pair("动态壁纸", LocalAssets.HasOriginal ? "最小化时暂停" : "需在同目录提供原版 4.11 程序", live)
        );
        stackPanel.Children.Add(pair("音量联动", "随扬声器输出强度变色，不录音", beat));
        stackPanel.Children.Add(pair("界面动画", "切换页面、开关与主题时显示过渡", ui));
        System.Windows.Controls.Button button2 = Btn(
            "壁纸来源 · makima csm rainbow eyes",
            delegate
            {
                try
                {
                    Process.Start("https://steamcommunity.com/sharedfiles/filedetails/?id=3597692749");
                }
                catch (Exception ex)
                {
                    Alert("无法打开链接", ex.Message);
                }
            },
            "Bare",
            "external",
            "在浏览器中打开创意工坊页面",
            14.0
        );
        button2.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        if (LocalAssets.HasOriginal)
            stackPanel.Children.Add(Pad(button2, 0.0, 8.0, 0.0, 14.0));
        Sync();
        return Scroll(Pad(stackPanel, 28.0, 0.0, 28.0));
    }

    internal Studio(string settings, bool test = false)
    {
        testing = test;
        prefDir = settings;
        ReadSettings();
        base.Title = "Mimi-mods · 逃离后室模组管理器";
        base.FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI, Segoe UI");
        base.FontSize = 13.0;
        using (Icon icon = TrayHost.WindowIcon(Assembly.GetExecutingAssembly().Location))
        {
            if (icon != null)
            {
                base.Icon = Imaging.CreateBitmapSourceFromHIcon(
                    icon.Handle,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions()
                );
                base.Icon.Freeze();
            }
        }
        base.WindowStyle = WindowStyle.None;
        base.ResizeMode = ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(
            this,
            new WindowChrome
            {
                CaptionHeight = 0.0,
                ResizeBorderThickness = new Thickness(5.0),
                GlassFrameThickness = new Thickness(0.0),
                CornerRadius = new CornerRadius(0.0),
                UseAeroCaptionButtons = false,
            }
        );
        base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Rect workArea = SystemParameters.WorkArea;
        base.Width = Math.Min(1080.0, workArea.Width - 28.0);
        base.Height = Math.Min(720.0, workArea.Height - 24.0);
        base.MinWidth = Math.Min(920.0, base.Width);
        base.MinHeight = Math.Min(570.0, base.Height);
        base.Background = BrushOf("15151C");
        Fore(this, "Txt");
        base.UseLayoutRounding = true;
        base.SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        System.Windows.Application.Current.Resources["Paper"] = System.Windows.Media.Brushes.White;
        root = GridOf(-450.0, 1.0);
        base.Content = Box(root, "Bg", 0, true);
        Put(root, Artwork());
        mainPane = Put(root, Rows(-68.0, 1.0), 1);
        Back(mainPane, "Bg");
        Grid grid = GridOf(1.0, 0.0);
        Put(mainPane, grid);
        StackPanel stackPanel = Line();
        stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        Put(grid, Pad(stackPanel, 19.0));
        Put(grid, Rule()).VerticalAlignment = VerticalAlignment.Bottom;
        string[] array = new string[3] { "逃离后室", "后室按键", "外观" };
        string[] array2 = new string[3] { "mod", "key", "paint" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            System.Windows.Controls.Button button = (
                tabs[i] = Btn(
                    "",
                    delegate
                    {
                        Navigate(idx);
                    },
                    "Bare"
                )
            );
            button.Content = Line(Pad(I(array2[i]), 0.0, 0.0, 8.0), T(array[i], 15.0, null, true));
            button.Padding = new Thickness(12.0, 0.0, 12.0, 0.0);
            button.Height = 39.0;
            AutomationProperties.SetName(button, array[i]);
            stackPanel.Children.Add(Pad(button, 0.0, 0.0, 6.0));
        }
        System.Windows.Controls.Button button2 = Btn(
            "",
            delegate
            {
                TrayHost.Keep(this);
            },
            "Chrome",
            "min",
            "最小化到托盘",
            15.0
        );
        zoomButton = Btn("", Zoom, "Chrome", "max", "最大化", 14.0);
        System.Windows.Controls.Button button3 = Btn("", ShowExitOptions, "Close", "close", "关闭", 16.0);
        StackPanel t = Line(button2, zoomButton, button3);
        Put(grid, Pad(t, 0.0, 0.0, 12.0), 1);
        Back(marker, "Solid");
        marker.RenderTransform = slide;
        Put(grid, marker);
        grid.Background = System.Windows.Media.Brushes.Transparent;
        grid.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (!InsideButton(e.OriginalSource))
            {
                if (e.ClickCount == 2)
                {
                    Zoom();
                }
                else if (e.LeftButton == MouseButtonState.Pressed)
                {
                    DragMove();
                }
            }
        };
        Put(mainPane, board, 0, 1);
        board.ClipToBounds = true;
        L4Page.Attach(this);
        pages[0] = ModPage();
        L4Page.AttachMapping(this);
        pages[2] = OptionPage();
        Put(board, pages[0]);
        Put(board, pages[2]).Visibility = Visibility.Collapsed;
        SetArt(false);
        L4Page.Style(this);
        Navigate(0);
        base.SourceInitialized += delegate
        {
            Fit();
        };
        base.Loaded += delegate
        {
            PixelShader.InvalidPixelShaderEncountered += BadShader;
            if (RenderCapability.Tier >> 16 == 0)
            {
                play.Interval = TimeSpan.FromMilliseconds(54.0);
            }
            Fit();
            Indicator(false);
            Reveal(mainPane);
            PlayState();
            if (!testing)
            {
                Locate(null);
                CheckClassicUpdate();
            }
        };
        base.SizeChanged += delegate
        {
            Fit();
            Indicator(false);
        };
        base.StateChanged += delegate
        {
            bool flag = base.WindowState == WindowState.Maximized;
            zoomButton.Content = I(flag ? "restore" : "max", 14.0);
            Tip(zoomButton, flag ? "还原窗口" : "最大化");
            if (base.Content is Border)
            {
                ((Border)base.Content).Padding = (
                    flag ? new Thickness(SystemParameters.ResizeFrameVerticalBorderWidth) : new Thickness(0.0)
                );
            }
            PlayState();
        };
        base.Closing += delegate(object sender, CancelEventArgs e)
        {
            if (busy || turning)
            {
                e.Cancel = true;
            }
            else if (
                !RemovalWindow.Leaving && keyStore != null
                && keyStore.Model.Changes > 0
                && !Ask("按键尚未保存", "退出会放弃本次按键修改。", "放弃并退出")
            )
            {
                e.Cancel = true;
            }
            else
            {
                SavePrefs();
            }
        };
        base.Closed += delegate
        {
            PixelShader.InvalidPixelShaderEncountered -= BadShader;
            play.Stop();
            saveTimer.Stop();
            StopMeter();
        };
        base.PreviewKeyDown += KeyPress;
        base.PreviewMouseDown += MousePress;
        base.PreviewMouseWheel += WheelPressed;
        TrayHost.Attach(this);
        DawnUI.Attach(this);
    }

    private void BadShader(object sender, EventArgs e)
    {
        if (!base.Dispatcher.CheckAccess())
        {
            base.Dispatcher.BeginInvoke(new Action(DisableFlow));
        }
        else
        {
            DisableFlow();
        }
    }

    private void Zoom()
    {
        base.WindowState = (
            (base.WindowState != WindowState.Maximized) ? WindowState.Maximized : WindowState.Normal
        );
    }

    private static bool InsideButton(object source)
    {
        DependencyObject dependencyObject = source as DependencyObject;
        while (dependencyObject is Visual)
        {
            if (dependencyObject is System.Windows.Controls.Primitives.ButtonBase)
            {
                return true;
            }
            dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
        }
        return false;
    }

    private void Fit()
    {
        if (root != null && !(base.ActualWidth < 5.0) && base.WindowState != WindowState.Minimized)
        {
            double num = Math.Min(1.0, Math.Min(base.ActualWidth / 914.0, base.ActualHeight / 550.0));
            if (num < 0.99)
            {
                root.LayoutTransform = new ScaleTransform(num, num);
            }
            else
            {
                root.LayoutTransform = Transform.Identity;
            }
            double num2 = base.ActualWidth / num;
            double val = (
                (active == 1) ? Math.Min(num2 * 0.265, num2 - 711.0) : Math.Min(num2 * 0.306, num2 - 648.0)
            );
            root.ColumnDefinitions[0].Width = new GridLength(
                Math.Max(178.0, Math.Min(val, base.ActualHeight * 0.87 / num))
            );
            FitMods();
        }
    }

    private void Indicator(bool animate)
    {
        if (base.IsLoaded && tabs[active] != null && !(tabs[active].ActualWidth < 2.0))
        {
            System.Windows.Controls.Button button = tabs[active];
            marker.Width = button.ActualWidth - 24.0;
            double x = button.TranslatePoint(new System.Windows.Point(12.0, 0.0), (UIElement)marker.Parent).X;
            if (animate)
            {
                Ease(slide, TranslateTransform.XProperty, slide.X, x, 230);
                return;
            }
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            slide.X = x;
        }
    }

    private void Navigate(int idx)
    {
        if (busy || capturing || preview)
        {
            return;
        }
        if (idx == 1 && pages[1] == null)
        {
            try
            {
                keyStore = keyStore ?? InputStore.Open();
                pages[1] = KeyPage();
                Put(board, pages[1]);
            }
            catch (Exception e)
            {
                Alert("按键设置无法打开", ErrorText(e));
                return;
            }
        }
        active = idx;
        for (int i = 0; i < 4; i++)
        {
            if (pages[i] != null)
            {
                pages[i].Visibility = ((i != idx) ? Visibility.Collapsed : Visibility.Visible);
            }
            Fore(tabs[i], (i == idx) ? "Accent" : "Muted");
        }
        Fit();
        L4Page.Activate(this);
        Indicator(true);
        if (base.IsLoaded)
        {
            Reveal(pages[idx]);
        }
        DawnUI.PageChanged(this);
    }

    private bool Dialog(string title, string message, string ok, bool question, bool danger = false)
    {
        Window dialog = new Window
        {
            Title = title,
            Owner = this,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.None,
            Width = Math.Min(480.0, base.Width - 36.0),
            MaxHeight = Math.Max(360.0, Math.Min(620.0, base.ActualHeight - 36.0)),
            SizeToContent = SizeToContent.Height,
            FontFamily = base.FontFamily,
            FontSize = 13.0,
            UseLayoutRounding = true,
        };
        Grid layout = Rows(0.0, 1.0, 0.0);
        Border border = Box(layout, "Bg", 0, true);
        border.Padding = new Thickness(25.0, 22.0, 25.0, 19.0);
        dialog.Content = border;
        Put(layout, T(title, 19.0, "Txt", true));
        TextBlock textBlock = Note(message, 14.0);
        textBlock.LineHeight = 24.0;
        Put(layout, Pad(Scroll(textBlock), 0.0, 15.0, 0.0, 24.0), 0, 1);
        StackPanel stackPanel = Line();
        stackPanel.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
        System.Windows.Controls.Button cancel = null;
        if (question)
        {
            cancel = Btn(
                "取消",
                delegate
                {
                    dialog.DialogResult = false;
                }
            );
            cancel.IsCancel = true;
            cancel.MinHeight = 40.0;
            cancel.MinWidth = 87.0;
            stackPanel.Children.Add(Pad(cancel, 0.0, 0.0, 10.0));
        }
        System.Windows.Controls.Button accept = Btn(
            ok,
            delegate
            {
                dialog.DialogResult = true;
            },
            "Primary"
        );
        accept.MinWidth = 100.0;
        accept.IsDefault = !question;
        if (danger)
        {
            accept.Background = BrushOf("C7274B");
        }
        stackPanel.Children.Add(accept);
        Put(layout, stackPanel, 0, 2);
        dialog.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                dialog.DialogResult = false;
                e.Handled = true;
            }
        };
        dialog.Loaded += delegate
        {
            (cancel ?? accept).Focus();
            Reveal(layout, 5);
        };
        return dialog.ShowDialog() == true;
    }

    private void Alert(string title, string message)
    {
        Dialog(title, message, "知道了", false);
    }

    private bool Ask(string title, string message, string ok = "确认")
    {
        return Dialog(title, message, ok, true);
    }

    internal void RequestRemoval()
    {
        if(RemovalWindow.FocusExisting())return;
        var left=pages[3].Tag as L4Page;
        if(busy || turning || (left!=null && left.Working))
        {
            System.Windows.MessageBox.Show(this,"操作还没结束，请稍后重试。","Mimi-mods");return;
        }
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        RemovalWindow.Open(this,delegate{
            if(busy || turning || (left!=null && left.Working))return false;
            Close();
            return !System.Windows.Application.Current.Windows.Cast<Window>().Contains(this);
        },manager==null?null:manager.Root,left==null?null:left.GameFolder,false,testing);
    }

    internal static void Setup()
    {
        LoadStyles();
    }

    private FrameworkElement ModPage()
    {
        body = Rows(-61.0, -48.0, 1.0, -98.0);
        Grid grid = GridOf(0.0, 1.0, 0.0, 0.0);
        Put(grid, Pad(I("folder", 18.0, "Muted"), 14.0, 0.0, 9.0));
        location = T("正在查找游戏目录…", 13.0, "Muted");
        Put(grid, location, 1);
        refresh = Btn(
            "",
            delegate
            {
                Locate((manager == null) ? null : manager.Root, true);
            },
            "Bare",
            "refresh",
            "重新检测游戏目录与已装模组",
            16.0
        );
        browse = Btn("选择目录", Choose, "Bare");
        Fore(browse, "Txt");
        Put(grid, Pad(refresh, 3.0), 2);
        Put(grid, Pad(browse, 0.0, 0.0, 5.0), 3);
        Border t = Box(grid, "Well", 6);
        Put(body, Pad(t, 28.0, 12.0, 28.0, 5.0));
        Grid grid2 = GridOf(1.0, 0.0);
        count = T("", 15.0, "Txt", true);
        Put(grid2, count);
        bulk.Add(
            Btn(
                "全选",
                delegate
                {
                    SelectMods(1);
                },
                "Bare"
            )
        );
        bulk.Add(
            Btn(
                "反选",
                delegate
                {
                    SelectMods(2);
                },
                "Bare"
            )
        );
        bulk.Add(
            Btn(
                "清空",
                delegate
                {
                    SelectMods(0);
                },
                "Bare"
            )
        );
        bulk.Add(
            Btn(
                "还原选择",
                delegate
                {
                    SelectMods(3);
                },
                "Bare",
                "undo",
                "还原为当前检测到的安装状态，不改动游戏文件",
                15.0
            )
        );
        Put(grid2, Line(bulk.ToArray()), 1);
        Put(body, Pad(grid2, 30.0, 0.0, 23.0), 0, 1);
        StackPanel stackPanel = new StackPanel();
        foreach (Module module in Package.Modules)
        {
            Row row = new Row { spec = module };
            Grid grid3 = GridOf(1.0, 0.0, 0.0);
            Grid grid4 = GridOf(-35.0, -184.0, 1.0, 0.0);
            row.icon = I(module.Key, 20.0, "Muted", 1.7);
            row.icon.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            Put(grid4, row.icon);
            Put(grid4, T(module.Title, 14.5, "Txt", true), 1);
            Put(grid4, Pad(T(tips[mods.Count], 12.5, "Dim"), 0.0, 0.0, 6.0), 2);
            row.status = T("", 12.0, "Good");
            Put(grid4, row.status, 3);
            row.toggle = new Switch(
                module.Title,
                delegate
                {
                    UpdateMod(row);
                    Counter();
                }
            );
            row.label = Btn(
                "",
                delegate
                {
                    row.toggle.Set(!row.toggle.State, true);
                    UpdateMod(row);
                    Counter();
                },
                "Bare"
            );
            row.label.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch;
            row.label.VerticalAlignment = VerticalAlignment.Stretch;
            row.label.Padding = new Thickness(10.0, 0.0, 4.0, 0.0);
            row.label.Content = grid4;
            Tip(row.label, module.Desc + "\n" + module.Hint);
            AutomationProperties.SetName(row.label, module.Title);
            Put(grid3, row.label);
            Put(
                grid3,
                Btn(
                    "",
                    delegate
                    {
                        Details(row);
                    },
                    "Bare",
                    "info",
                    "查看 " + module.Title + " 的说明",
                    15.0
                ),
                1
            );
            Put(grid3, Pad(row.toggle, 3.0, 0.0, 2.0), 2);
            row.wrap = Box(grid3, null, 6);
            mods.Add(row);
            stackPanel.Children.Add(row.wrap);
            if (mods.Count < 12)
            {
                stackPanel.Children.Add(Pad(Rule(), 11.0, 0.0, 8.0));
            }
        }
        list = Scroll(Pad(stackPanel, 18.0, 0.0, 20.0));
        Put(body, list, 0, 2);
        list.SizeChanged += delegate
        {
            FitMods();
        };
        Grid g = Rows(-2.0, -33.0, 1.0);
        Put(g, Box(null, "Line", 0));
        bar = Box(null, "Solid", 0);
        bar.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        bar.Width = 0.0;
        Put(g, bar);
        status = T("正在检查游戏文件…", 12.5, "Dim");
        Put(g, Pad(status, 30.0, 0.0, 28.0), 0, 1);
        Grid grid5 = GridOf(0.0, 0.0, 1.0, 0.0);
        undo = Btn("恢复上一步", Undo, "Bare", "undo", "恢复上一次操作前的文件");
        remove = Btn(
            "卸载模组",
            delegate
            {
                Submit(true);
            },
            "Bare",
            "trash",
            "仅移出可识别的套装文件"
        );
        apply = Btn(
            "应用并更新",
            delegate
            {
                if (busy || pending)
                    return;
                if (manager == null)
                    Choose();
                else
                    Submit(false);
            },
            "Primary",
            "apply",
            "更新勾选的模组，移出未勾选的已装模组",
            18.0
        );
        apply.MinWidth = 158.0;
        Put(grid5, undo);
        Put(grid5, Pad(remove, 5.0), 1);
        Put(grid5, apply, 3);
        Put(g, Pad(grid5, 20.0, 0.0, 28.0, 15.0), 0, 2);
        Put(body, g, 0, 3);
        Counter();
        return body;
    }

    private void FitMods()
    {
        if (list != null && !(list.ActualHeight <= 1.0))
        {
            double height = Math.Max(48.0, Math.Floor((list.ActualHeight - 11.0) / 10.0));
            for (int i = 0; i < mods.Count; i++)
            {
                mods[i].wrap.Height = height;
            }
        }
    }

    private void Details(Row row)
    {
        Module spec = row.spec;
        string text =
            spec.Desc
            + "\n\n"
            + spec.Hint
            + ((spec.Deps.Length > 0) ? ("\n\n随模组安装  " + string.Join("、", spec.Deps)) : "");
        if (spec.Key == "model" || spec.Key == "cn")
        {
            text += "\n\n与另一项同时勾选时会自动附带第 7 张便条的中文兼容补丁。";
        }
        Alert(spec.Title, text);
    }

    private string[] Selected()
    {
        return (from r in mods where r.toggle.State select r.spec.Key).ToArray();
    }

    private void UpdateMod(Row row)
    {
        bool state = row.toggle.State;
        row.status.Text = ((!row.installed) ? (state ? "待安装" : "") : (state ? "已安装" : "待移出"));
        Fore(row.status, (!row.installed) ? "Accent" : (state ? "Good" : "Bad"));
        System.Windows.Shapes.Path e = (System.Windows.Shapes.Path)((Grid)row.icon.Child).Children[0];
        Res(e, Shape.StrokeProperty, state ? "Accent" : "Muted");
        AutomationProperties.SetItemStatus(row.label, row.status.Text);
        ModLine.SetState(row.wrap, row.toggle.State);
    }

    private void SelectMods(int mode)
    {
        foreach (Row mod in mods)
        {
            mod.toggle.Set(mode == 1 || (mode == 2 && !mod.toggle.State) || (mode == 3 && mod.installed), true);
            UpdateMod(mod);
        }
        Counter();
    }

    private void UpdatePrimaryAction()
    {
        var content = (StackPanel)apply.Content;
        var label = content.Children.OfType<TextBlock>().First();
        bool choose = manager == null;
        string next = choose ? "选择游戏目录" : "应用并更新";
        if (label.Text == next)
            return;
        label.Text = next;
        var icon = (Grid)content.Children.OfType<Viewbox>().First().Child;
        ((System.Windows.Shapes.Path)icon.Children[0]).Data = Geometry.Parse(shapes[choose ? "folder" : "apply"]);
        Tip(apply, choose
            ? "选择逃离后室的游戏文件夹或 Steam 游戏库"
            : "更新勾选的模组，移出未勾选的已装模组");
        AutomationProperties.SetName(apply, next);
    }

    private void Counter()
    {
        int num = Selected().Length;
        count.Inlines.Clear();
        count.Inlines.Add("已选  ");
        Run run = new Run(num.ToString());
        run.FontSize = 18.0;
        Run run2 = run;
        run2.SetResourceReference(TextElement.ForegroundProperty, "Accent");
        count.Inlines.Add(run2);
        count.Inlines.Add(" / " + mods.Count);
        System.Windows.Controls.Button[] array = tabs;
        foreach (System.Windows.Controls.Button button in array)
        {
            button.IsEnabled = !busy;
        }
        System.Windows.Controls.Button button2 = refresh;
        bool isEnabled = (browse.IsEnabled = !busy);
        button2.IsEnabled = isEnabled;
        list.IsEnabled = !busy && !pending;
        foreach (System.Windows.Controls.Button item in bulk)
        {
            item.IsEnabled = !busy && !pending;
        }
        remove.IsEnabled = manager != null && !busy && !pending;
        apply.IsEnabled = !busy && !pending;
        UpdatePrimaryAction();
        undo.IsEnabled = !busy && manager != null && canRestore;
        DawnUI.UpdateCounts(this);
        if (busy || manager == null || pending)
        {
            if (!busy && !pending && manager == null)
                Say("请选择《逃离后室》的安装文件夹或 Steam 游戏库。");
            return;
        }
        int num2 = mods.Count((Row x) => x.installed && !x.toggle.State);
        int num3 = mods.Count((Row x) => !x.installed && x.toggle.State);
        if (num2 + num3 > 0)
        {
            string text =
                ((num3 > 0) ? ("待安装 " + num3 + " 项  ") : "")
                + ((num2 > 0) ? ("待移出 " + num2 + " 项  ") : "");
            if (Selected().Contains("model") && Selected().Contains("cn"))
            {
                text += "·  已包含第 7 张便条兼容补丁";
            }
            Say(text, (num2 > 0) ? "Bad" : "Dim");
        }
        else
        {
            if (scriptUpdate)
                Say("有联机修复待安装，请点「应用并更新」。", "Accent");
            else
                Say("已安装 " + mods.Count((Row x) => x.installed) + " 项   ·   应用前会列出文件变更");
        }
    }

    private void Say(string text, string color = "Dim")
    {
        status.Text = text.Replace("\r\n", "  ");
        Fore(status, color);
        Tip(status, status.Text);
    }

    private void Busy(bool yes, string msg)
    {
        busy = yes;
        bar.Width = 0.0;
        Counter();
        Say(msg);
    }

    private void RefreshState()
    {
        pending = manager != null && manager.Pending;
        canRestore = manager != null && manager.CanRestore;
        HashSet<string> hashSet = ((manager == null) ? new HashSet<string>() : manager.Detected());
        scriptUpdate = manager != null && manager.NeedsScriptUpdate(hashSet);
        foreach (Row mod in mods)
        {
            mod.installed = hashSet.Contains(mod.spec.Key);
            mod.toggle.Set(mod.installed);
            UpdateMod(mod);
        }
        Counter();
        if (pending)
        {
            Say("检测到中断的操作，请先恢复上一步。", "Bad");
        }
    }

    private void ResetError(Exception e)
    {
        busy = false;
        bar.Width = 0.0;
        try
        {
            RefreshState();
        }
        catch
        {
            manager = null;
            Counter();
        }
        Say(ErrorText(e), "Bad");
        Alert("操作未完成", ErrorText(e));
    }

    private async void Locate(string dir, bool inform = false)
    {
        if (busy)
        {
            return;
        }
        Manager old = manager;
        string[] chosen = old == null ? Selected() : new string[0];
        Busy(true, "正在核对游戏目录和模组…");
        try
        {
            manager = await Task.Run(() => Finder.Find(dir));
            location.Text = manager.Root;
            Tip(location, manager.Root);
            busy = false;
            RefreshState();
            // Keep choices made while browsing, and never remove detected mods on first connection.
            if (!pending && chosen.Length != 0)
            {
                foreach (var row in mods.Where(r => chosen.Contains(r.spec.Key) && !r.installed))
                {
                    row.toggle.Set(true, false);
                    UpdateMod(row);
                }
                Counter();
            }
        }
        catch (Exception e)
        {
            manager = old;
            busy = false;
            if (old == null)
            {
                location.Text = "还没找到游戏，请选择游戏目录";
                if (chosen.Length == 0)
                    RefreshState();
            }
            else
            {
                location.Text = old.Root;
            }
            Counter();
            if (inform || old != null)
                Say(ErrorText(e), "Bad");
            if (inform)
            {
                Alert("请检查游戏目录", ErrorText(e));
            }
        }
    }

    private void Choose()
    {
        using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog())
        {
            folderBrowserDialog.Description = "选择 EscapeTheBackrooms 游戏目录或 Steam 游戏库";
            folderBrowserDialog.ShowNewFolderButton = false;
            if (manager != null)
            {
                folderBrowserDialog.SelectedPath = manager.Root;
            }
            if (folderBrowserDialog.ShowDialog(new FolderHost(this)) == System.Windows.Forms.DialogResult.OK)
            {
                Locate(folderBrowserDialog.SelectedPath, true);
            }
        }
    }

    private void Report(int val)
    {
        base.Dispatcher.BeginInvoke(
            (Action)
                delegate
                {
                    if (busy)
                    {
                        bar.Width = (double)Math.Max(0, Math.Min(100, val)) * body.ActualWidth / 100.0;
                    }
                }
        );
    }

    private async void Submit(bool uninstall)
    {
        if (busy || pending || manager == null)
        {
            return;
        }
        string[] chosen = (uninstall ? new string[0] : Selected());
        Busy(true, "正在核对文件版本和依赖…");
        try
        {
            Plan p = await Task.Run(() => manager.Preview(chosen));
            if (p.Work.Count == 0)
            {
                busy = false;
                RefreshState();
                Say("无需更改。  " + p.Summary, "Good");
                return;
            }
            string keep = string.Join("、", from m in Package.Modules where chosen.Contains(m.Key) select m.Title);
            string drop = string.Join(
                "、",
                from m in Package.Modules
                where p.Work.Any((Change c) => !c.A.Retired && c.A.Owner == m.Key && c.Next == "-")
                select m.Title
            );
            int retired = p.Work.Count((Change c) => c.A.Retired && c.Next == "-");
            if (
                !Dialog(
                    message: ((keep == "") ? "本次不保留套装模组。" : ("安装或保留\u3000" + keep))
                        + ((drop.Length == 0) ? "" : ("\n移出\u3000" + drop))
                        + ((retired == 0) ? "" : ("\n备份并移出旧版音频 " + retired + " 个。"))
                        + "\n\n"
                        + p.Summary
                        + "\n变更前会备份至游戏目录下的 .mmsjdy-mods-backups，可恢复上一步。\n\n"
                        + manager.Root,
                    title: (keep == "") ? "确认卸载模组" : "确认应用更改",
                    ok: (keep == "") ? "确认卸载" : "应用更改",
                    question: true,
                    danger: keep == ""
                )
            )
            {
                Busy(false, "已取消，游戏文件未改变。");
                return;
            }
            Say("正在备份并校验写入内容…");
            await Task.Run(
                delegate
                {
                    manager.Apply(p, Report);
                }
            );
            busy = false;
            RefreshState();
            bar.Width = body.ActualWidth;
            Say("已完成。  " + p.Summary, "Good");
        }
        catch (Exception e)
        {
            ResetError(e);
        }
    }

    private async void Undo()
    {
        if (
            busy
            || manager == null
            || !canRestore
            || !Ask(
                "恢复上一步",
                "恢复上次操作前的文件？期间自行修改的文件不会被强制覆盖。\n\n" + manager.Root,
                "恢复文件"
            )
        )
        {
            return;
        }
        Busy(true, "正在恢复并校验备份…");
        try
        {
            await Task.Run(
                delegate
                {
                    manager.Restore(Report);
                }
            );
            busy = false;
            RefreshState();
            bar.Width = body.ActualWidth;
            Say("已恢复上一步。", "Good");
        }
        catch (Exception e)
        {
            ResetError(e);
        }
    }

    private static System.Windows.Controls.CheckBox Flag(string label)
    {
        System.Windows.Controls.CheckBox checkBox = new System.Windows.Controls.CheckBox();
        checkBox.Content = label;
        checkBox.VerticalAlignment = VerticalAlignment.Center;
        return Pad(checkBox, 0.0, 0.0, 13.0);
    }

    private static System.Windows.Controls.ComboBox CB(string name)
    {
        System.Windows.Controls.ComboBox comboBox = new System.Windows.Controls.ComboBox();
        comboBox.VerticalContentAlignment = VerticalAlignment.Center;
        System.Windows.Controls.ComboBox comboBox2 = comboBox;
        AutomationProperties.SetName(comboBox2, name);
        return comboBox2;
    }

    private FrameworkElement KeyPage()
    {
        keyRoot = Rows(1.0, -83.0);
        Grid grid = GridOf(0.315, -1.0, 0.685);
        Put(keyRoot, Pad(grid, 21.0, 19.0, 20.0, 5.0));
        Grid grid2 = Rows(0.0, 0.0, 1.0);
        Put(grid, Pad(grid2, 0.0, 0.0, 15.0));
        Put(grid, Box(null, "Line", 0), 1);
        search = new System.Windows.Controls.TextBox { ToolTip = "输入操作名或按键筛选" };
        AutomationProperties.SetName(search, "搜索操作");
        Grid g = GridOf(1.0, 0.0);
        Put(g, search);
        Grid.SetColumnSpan(search, 2);
        TextBlock hint = Pad(T("搜索动作或按键", 13.0, "Dim"), 13.0);
        hint.IsHitTestVisible = false;
        Put(g, hint);
        System.Windows.Controls.Button clear = Btn(
            "",
            delegate
            {
                search.Clear();
            },
            "Bare",
            "close",
            "清除搜索",
            13.0
        );
        Put(g, clear, 1);
        clear.Visibility = Visibility.Collapsed;
        Put(grid2, g);
        group = CB("动作分类");
        group.Items.Add("全部操作");
        foreach (string item in Model.Actions.Select((BindAction a) => a.Group).Distinct())
        {
            group.Items.Add(item);
        }
        group.SelectedIndex = 0;
        Put(grid2, Pad(group, 0.0, 9.0, 0.0, 12.0), 0, 1);
        actionList = new StackPanel();
        actionsBox = Scroll(actionList);
        Put(grid2, actionsBox, 0, 2);
        keyEdit = new StackPanel();
        StackPanel stackPanel = (StackPanel)keyEdit;
        Put(grid, Scroll(Pad(stackPanel, 19.0, 0.0, 6.0, 8.0)), 2);
        noResult = Put(grid, T("没找到匹配的动作", 15.0, "Dim"), 2);
        noResult.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
        Grid grid3 = GridOf(1.0, 0.0);
        keyName = T("", 21.0, "Txt", true);
        Put(grid3, keyName);
        Put(
            grid3,
            Btn(
                "恢复此项",
                delegate
                {
                    if (chosen != null)
                    {
                        chosen.Set(chosen.Defaults);
                        ShowKeys();
                    }
                },
                "Bare",
                "undo"
            ),
            1
        );
        stackPanel.Children.Add(grid3);
        help = Note("");
        stackPanel.Children.Add(Pad(help, 0.0, 6.0, 0.0, 13.0));
        stackPanel.Children.Add(T("当前按键", 14.0, "Txt", true));
        currentKeys = new WrapPanel();
        stackPanel.Children.Add(Pad(currentKeys, 0.0, 10.0, 0.0, 3.0));
        keyInfo = Note("", 12.5, "Dim");
        stackPanel.Children.Add(keyInfo);
        stackPanel.Children.Add(Pad(Rule(), 0.0, 14.0, 0.0, 14.0));
        Grid grid4 = GridOf(1.0, 0.0);
        Put(grid4, T("快捷添加", 14.0, "Txt", true));
        preset = Btn(
            "滚轮双向 + 右键",
            delegate
            {
                AddBindings("MouseWheelAxis", "RightMouseButton");
            },
            "Bare",
            "plus"
        );
        Fore(preset, "Accent");
        Put(grid4, preset, 1);
        stackPanel.Children.Add(grid4);
        shortcuts = new WrapPanel();
        stackPanel.Children.Add(Pad(shortcuts, 0.0, 8.0, 0.0, 5.0));
        Grid grid5 = GridOf(0.44, 0.56, 0.0);
        device = CB("设备或按键分类");
        keyCode = CB("选择一个按键");
        foreach (string item2 in BindKeys.All.Select((BindKey k) => k.Category).Distinct())
        {
            device.Items.Add(item2);
        }
        device.SelectedIndex = 0;
        device.SelectionChanged += delegate
        {
            LoadCodes();
        };
        Put(grid5, Pad(device, 0.0, 0.0, 6.0));
        Put(grid5, Pad(keyCode, 0.0, 0.0, 8.0), 1);
        Put(
            grid5,
            Btn(
                "添加",
                delegate
                {
                    BindKey bindKey = keyCode.SelectedItem as BindKey;
                    if (bindKey != null)
                    {
                        AddBindings(bindKey.Id);
                    }
                },
                "Soft",
                "plus"
            ),
            2
        );
        stackPanel.Children.Add(Pad(grid5, 0.0, 6.0, 0.0, 11.0));
        ctrl = Flag("Ctrl");
        shift = Flag("Shift");
        alt = Flag("Alt");
        comboHint = T("组合键", 12.0, "Dim");
        stackPanel.Children.Add(Line(ctrl, shift, alt, comboHint));
        System.Windows.Controls.Button button = Btn(
            "直接录入",
            StartCapture,
            "Soft",
            "key",
            "按下要绑定的键，也可点击鼠标或滚动滚轮"
        );
        button.Height = 40.0;
        stackPanel.Children.Add(Pad(button, 0.0, 18.0));
        Grid g2 = Rows(-1.0, 1.0);
        Put(g2, Rule());
        Grid grid6 = GridOf(1.0, 0.0, 0.0, 0.0);
        keyStatus = T("", 13.0, "Muted");
        Put(grid6, keyStatus);
        recover = Btn(
            "恢复备份",
            delegate
            {
                if (
                    keyStore.CanUndo
                    && Ask("恢复按键备份", "将恢复上次保存前的按键文件，并放弃当前未保存的更改。", "恢复")
                )
                {
                    WriteKeys(true);
                }
            },
            "Bare",
            "undo"
        );
        Put(grid6, Pad(recover, 5.0), 1);
        Put(grid6, Btn("全部恢复默认", ResetKeys, "Bare"), 2);
        saveKeys = Btn(
            "保存按键",
            delegate
            {
                WriteKeys(false);
            },
            "Primary",
            "save"
        );
        Put(grid6, Pad(saveKeys, 12.0), 3);
        Put(g2, Pad(grid6, 26.0, 4.0, 28.0, 7.0), 0, 1);
        Put(keyRoot, g2, 0, 1);
        search.TextChanged += delegate
        {
            clear.Visibility = ((search.Text.Length <= 0) ? Visibility.Collapsed : Visibility.Visible);
            hint.Visibility = ((search.Text.Length > 0) ? Visibility.Collapsed : Visibility.Visible);
            Filter(null);
        };
        group.SelectionChanged += delegate
        {
            Filter(null);
        };
        double[] sizes = new double[3];
        Grid grid7 = Rows(sizes);
        Put(grid7, T("请按下要绑定的键", 20.0, "Txt", true)).HorizontalAlignment = System
            .Windows
            .HorizontalAlignment
            .Center;
        Put(grid7, Pad(Note("支持键盘、鼠标按键和滚轮", 14.0), 0.0, 10.0, 0.0, 18.0), 0, 1).HorizontalAlignment =
            System.Windows.HorizontalAlignment.Center;
        Put(grid7, Pad(T("按 Esc 取消", 13.0, "Accent", true)), 0, 2).HorizontalAlignment = System
            .Windows
            .HorizontalAlignment
            .Center;
        Border border = Box(grid7, "Bg", 9, true);
        border.Padding = new Thickness(40.0, 32.0, 40.0, 32.0);
        border.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
        border.VerticalAlignment = VerticalAlignment.Center;
        captureScreen = Box(border, null, 0);
        captureScreen.Background = BrushOf("B3000000");
        captureScreen.Visibility = Visibility.Collapsed;
        captureScreen.Focusable = true;
        Put(root, captureScreen);
        Grid.SetColumnSpan(captureScreen, 2);
        Filter("Crouch");
        return keyRoot;
    }

    private void Filter(string token)
    {
        if (token == null && chosen != null)
        {
            token = chosen.Token;
        }
        string value = search
            .Text.Trim()
            .Replace("蹲下", "下蹲")
            .Replace("左倾", "左探头")
            .Replace("右倾", "右探头");
        actionList.Children.Clear();
        actionButtons.Clear();
        BindAction bindAction = null;
        BindAction bindAction2 = null;
        foreach (BindAction action2 in Model.Actions)
        {
            if (
                (group.SelectedIndex <= 0 || !(action2.Group != (string)group.SelectedItem))
                && (
                    action2.Title
                    + " "
                    + action2.Id
                    + " "
                    + action2.Group
                    + " "
                    + action2.Summary
                    + " "
                    + string.Join(" ", action2.Keys)
                ).IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0
            )
            {
                if (bindAction == null)
                {
                    bindAction = action2;
                }
                if (action2.Token == token)
                {
                    bindAction2 = action2;
                }
                BindAction action = action2;
                System.Windows.Controls.Button button = Btn(
                    "",
                    delegate
                    {
                        ChooseKey(action);
                    },
                    "Bare"
                );
                button.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch;
                button.Padding = new Thickness(11.0, 6.0, 9.0, 6.0);
                button.Margin = new Thickness(0.0, 0.0, 3.0, 3.0);
                actionList.Children.Add(button);
                actionButtons.Add(action2.Token, button);
            }
        }
        chosen = null;
        ChooseKey(bindAction2 ?? bindAction);
        actionsBox.ScrollToHome();
        if (bindAction == null)
        {
            actionList.Children.Add(Pad(T("无匹配动作", 13.0, "Dim"), 8.0, 8.0));
        }
    }

    private void UpdateEntry(BindAction a)
    {
        if (a != null && actionButtons.ContainsKey(a.Token))
        {
            System.Windows.Controls.Button button = actionButtons[a.Token];
            double[] sizes = new double[2];
            Grid grid = Rows(sizes);
            Grid g = GridOf(1.0, 0.0);
            Put(g, T(a.Title, 13.5, (a == chosen) ? "Accent" : "Txt", true));
            Put(g, T(a.Dirty ? "已改" : a.Group, 11.0, a.Dirty ? "Accent" : "Dim"), 1);
            Put(grid, g);
            Put(grid, Pad(T(a.Summary, 12.0, "Muted"), 0.0, 3.0), 0, 1);
            button.Content = grid;
            if (a == chosen)
            {
                Back(button, "Glow");
            }
            else
            {
                button.Background = System.Windows.Media.Brushes.Transparent;
            }
            Tip(button, a.Title + "   " + a.Summary);
        }
    }

    private void ChooseKey(BindAction action)
    {
        BindAction bindAction = chosen;
        chosen = action;
        keyEdit.Visibility = ((chosen == null) ? Visibility.Collapsed : Visibility.Visible);
        noResult.Visibility = ((chosen != null) ? Visibility.Collapsed : Visibility.Visible);
        foreach (BindAction action2 in Model.Actions)
        {
            if (
                action2 == bindAction
                || action2 == action
                || (actionButtons.ContainsKey(action2.Token) && actionButtons[action2.Token].Content is string)
            )
            {
                UpdateEntry(action2);
            }
        }
        if (action == null)
        {
            KeyStatus();
            return;
        }
        keyName.Text = action.Title;
        bool flag = action.Id == "Crouch";
        help.Text = (
            flag
                ? "滚轮轻蹲，按住右键持续下蹲。添加后保留已有按键。"
                : (
                    action.Axis
                        ? "按住单键持续移动，竖直移动仅在相应场景生效。"
                        : "可以添加多个按键，点击按键旁的叉号移除。"
                )
        );
        System.Windows.Controls.CheckBox checkBox = ctrl;
        System.Windows.Controls.CheckBox checkBox2 = alt;
        bool flag2 = (shift.IsEnabled = !action.Axis);
        bool isEnabled = (checkBox2.IsEnabled = flag2);
        checkBox.IsEnabled = isEnabled;
        System.Windows.Controls.CheckBox checkBox3 = ctrl;
        System.Windows.Controls.CheckBox checkBox4 = alt;
        bool? flag5 = (shift.IsChecked = false);
        bool? isChecked = (checkBox4.IsChecked = flag5);
        checkBox3.IsChecked = isChecked;
        comboHint.Text = (action.Axis ? "仅支持单键" : "勾选后再添加组合键");
        preset.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
        shortcuts.Children.Clear();
        string[] array = new string[6]
        {
            "MouseWheelAxis",
            "MouseScrollUp",
            "MouseScrollDown",
            "RightMouseButton",
            "ThumbMouseButton",
            "ThumbMouseButton2",
        };
        foreach (string text in array)
        {
            if (!flag || !text.StartsWith("MouseScroll"))
            {
                string item = text;
                System.Windows.Controls.Button button = Btn(
                    BindKeys.Pretty(item).Replace("鼠标侧键 ", "侧键 "),
                    delegate
                    {
                        AddBindings(item);
                    }
                );
                button.Padding = new Thickness(10.0, 0.0, 10.0, 0.0);
                shortcuts.Children.Add(Pad(button, 0.0, 0.0, 6.0, 7.0));
            }
        }
        LoadCodes();
        ShowKeys();
    }

    private void LoadCodes()
    {
        object selectedItem = keyCode.SelectedItem;
        keyCode.Items.Clear();
        foreach (BindKey item in BindKeys.All)
        {
            if (
                item.Category == (string)device.SelectedItem
                && (chosen == null || !(chosen.Id == "Crouch") || !item.Id.StartsWith("MouseScroll"))
            )
            {
                keyCode.Items.Add(item);
            }
        }
        if (selectedItem != null && keyCode.Items.Contains(selectedItem))
        {
            keyCode.SelectedItem = selectedItem;
        }
        else if (keyCode.Items.Count > 0)
        {
            keyCode.SelectedIndex = 0;
        }
    }

    private void ShowKeys()
    {
        if (chosen == null)
        {
            return;
        }
        currentKeys.Children.Clear();
        foreach (string key2 in chosen.Keys)
        {
            string key = key2;
            System.Windows.Controls.Button button = Btn(
                "",
                delegate
                {
                    chosen.Keys.Remove(key);
                    ShowKeys();
                },
                "Bare",
                "close",
                "移除 " + BindKeys.Pretty(key),
                13.0
            );
            button.Padding = new Thickness(7.0, 0.0, 9.0, 0.0);
            StackPanel child = Line(
                Pad(T(BindKeys.Pretty(key), 13.0, chosen.Original.Contains(key) ? "Txt" : "Accent", true), 12.0),
                button
            );
            currentKeys.Children.Add(Pad(Box(child, "Well", 6, true), 0.0, 0.0, 7.0, 7.0));
        }
        string[] array = Model.Shared(chosen);
        keyInfo.Text = (
            (chosen.Keys.Count == 0)
                ? "当前未绑定键鼠按键。"
                : (
                    (
                        chosen.Id == "Crouch"
                        && chosen.Keys.Any((string k) => k.StartsWith("MouseScroll"))
                        && !chosen.Keys.Contains("MouseWheelAxis")
                    )
                        ? "检测到旧版单向滚轮，请添加滚轮双向。"
                        : (
                            (array.Length > 0)
                                ? ("和「" + string.Join("、", array) + "」共用按键，可能同时触发。")
                                : "每个按键可单独使用，手柄和 VR 绑定保持不变。"
                        )
                )
        );
        Fore(keyInfo, (array.Length > 0) ? "Bad" : "Dim");
        UpdateEntry(chosen);
        KeyStatus();
    }

    private void KeyStatus()
    {
        int changes = Model.Changes;
        saveKeys.IsEnabled = changes > 0;
        recover.IsEnabled = keyStore.CanUndo;
        keyStatus.Text = (
            (changes > 0) ? ("已改 " + changes + " 项，退出游戏后保存") : ("共 " + Model.Actions.Count + " 项操作")
        );
        Tip(keyStatus, keyStore.PathName);
    }

    private void AddBindings(params string[] keys)
    {
        if (chosen != null)
        {
            string text = (
                (keys.Length > 1 || chosen.Axis)
                    ? ""
                    : (
                        ((ctrl.IsChecked == true) ? "Ctrl+" : "")
                        + ((shift.IsChecked == true) ? "Shift+" : "")
                        + ((alt.IsChecked == true) ? "Alt+" : "")
                    )
            );
            bool flag = false;
            foreach (string text2 in keys)
            {
                flag |= chosen.Add(
                    text + ((chosen.Id == "Crouch" && text2.StartsWith("MouseScroll")) ? "MouseWheelAxis" : text2)
                );
            }
            System.Windows.Controls.CheckBox checkBox = ctrl;
            System.Windows.Controls.CheckBox checkBox2 = alt;
            bool? flag2 = (shift.IsChecked = false);
            bool? isChecked = (checkBox2.IsChecked = flag2);
            checkBox.IsChecked = isChecked;
            ShowKeys();
            if (!flag)
            {
                keyInfo.Text = "已经绑定，无需重复添加。";
            }
        }
    }

    private void ResetKeys()
    {
        if (!Ask("恢复游戏默认按键", "将重置所有游戏动作的键鼠绑定，保存后生效。", "恢复默认"))
        {
            return;
        }
        foreach (
            BindAction item in Model.Actions.Where(
                (BindAction v) =>
                    v.Group != "其他"
                    || v.Id.StartsWith("DPad", StringComparison.OrdinalIgnoreCase)
                    || v.Id == "ResetVR"
            )
        )
        {
            item.Set(item.Defaults);
        }
        Filter(null);
    }

    private void WriteKeys(bool undoKeys)
    {
        if (!undoKeys)
        {
            string[] array = (
                from a in Model.Actions
                where a.Dirty && a.Keys.Count == 0 && a.Original.Count > 0
                select a.Title
            ).ToArray();
            if (
                array.Length > 0
                && !Ask(
                    "部分操作将没有按键",
                    "以下操作将失去键鼠绑定，仍然保存吗？\n" + string.Join("、", array),
                    "保存"
                )
            )
            {
                return;
            }
        }
        try
        {
            if (undoKeys)
            {
                keyStore.Undo();
            }
            else
            {
                keyStore.Apply();
            }
            Filter(null);
            keyStatus.Text = (undoKeys ? "已恢复" : "已保存") + "，下次启动游戏生效";
        }
        catch (Exception e)
        {
            Alert("按键未保存", ErrorText(e));
        }
    }

    private void StartCapture()
    {
        capturing = true;
        captureScreen.Visibility = Visibility.Visible;
        captureScreen.Focus();
        Fade(captureScreen, 0.0, 1.0, 140);
    }

    private void EndCapture(string id = null)
    {
        capturing = false;
        captureScreen.Visibility = Visibility.Collapsed;
        if (id != null)
        {
            AddBindings(id);
        }
    }

    private void KeyPress(object sender, System.Windows.Input.KeyEventArgs e)
    {
        Key key = ((e.Key == Key.System) ? e.SystemKey : e.Key);
        if (capturing)
        {
            e.Handled = true;
            if (key == Key.Escape || (key == Key.F4 && Keyboard.Modifiers == ModifierKeys.Alt))
            {
                EndCapture();
                return;
            }
            string text = BindKeys.FromCode((Keys)KeyInterop.VirtualKeyFromKey(key), 0L);
            if (text != null)
            {
                EndCapture(text);
            }
        }
        else if (preview && key == Key.Escape)
        {
            PreviewArt(false);
            e.Handled = true;
        }
        else if (!preview && !busy && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (key == Key.S && active == 1 && Model.Changes > 0)
            {
                WriteKeys(false);
                e.Handled = true;
            }
            if (key == Key.F && active == 1)
            {
                search.Focus();
                search.SelectAll();
                e.Handled = true;
            }
            if (key == Key.A && active == 0 && !pending)
            {
                SelectMods(1);
                e.Handled = true;
            }
        }
    }

    private void MousePress(object sender, MouseButtonEventArgs e)
    {
        if (capturing)
        {
            e.Handled = true;
            string[] array = new string[5]
            {
                "LeftMouseButton",
                "MiddleMouseButton",
                "RightMouseButton",
                "ThumbMouseButton",
                "ThumbMouseButton2",
            };
            int changedButton = (int)e.ChangedButton;
            if (changedButton < array.Length)
            {
                EndCapture(array[changedButton]);
            }
        }
    }

    private void WheelPressed(object sender, MouseWheelEventArgs e)
    {
        if (capturing && e.Delta != 0)
        {
            e.Handled = true;
            EndCapture((e.Delta > 0) ? "MouseScrollUp" : "MouseScrollDown");
        }
    }

    private void ShowExitOptions()
    {
        ExitPrompt.Show(this);
    }
}
