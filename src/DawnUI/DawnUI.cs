using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

public static partial class DawnUI
{
    const BindingFlags All =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static FieldInfo motion;
    static ConditionalWeakTable<Window, Shell> shells = new ConditionalWeakTable<Window, Shell>();

    public static object Field(object obj, string name)
    {
        if (obj == null)
            return null;
        for (Type t = obj as Type ?? obj.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, All | BindingFlags.DeclaredOnly);
            if (f != null)
                return f.GetValue(f.IsStatic ? null : obj);
        }
        return null;
    }

    static T F<T>(object obj, string name)
    {
        return (T)Field(obj, name);
    }

    public static bool Motion()
    {
        return (motion == null || (bool)motion.GetValue(null)) && SystemParameters.ClientAreaAnimation;
    }

    internal static void Attach(Window w)
    {
        motion = w.GetType().GetField("Motion", All);
        DawnDialogs.Attach(w);
        Shell shell = new Shell(w);
        shells.Add(w, shell);
        shell.Setup();
    }

    // Studio selects its first tab before the new layout is attached.
    internal static void PageChanged(Window w)
    {
        Shell shell;
        if (shells.TryGetValue(w, out shell))
            shell.Page(true);
    }

    internal static void SettingsChanged(Window w)
    {
        Shell shell;
        if (shells.TryGetValue(w, out shell))
            shell.Sync();
    }

    internal static void PreviewChanged(Window w)
    {
        Shell shell;
        if (shells.TryGetValue(w, out shell))
            shell.Preview();
    }

    internal static void UpdateCounts(Window w)
    {
        Shell shell;
        if (shells.TryGetValue(w, out shell))
            shell.Count();
    }

    static Brush Ink(string s)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + s));
        b.Freeze();
        return b;
    }

    static void Bg(Border b, string key)
    {
        b.SetResourceReference(Border.BackgroundProperty, key);
    }

    static void Fg(FrameworkElement t, string key)
    {
        t.SetResourceReference(t is TextBlock ? TextBlock.ForegroundProperty : Control.ForegroundProperty, key);
    }

    static TextBlock Text(string s, double sz, string color, bool bold)
    {
        var t = new TextBlock
        {
            Text = s,
            FontSize = sz,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Fg(t, color);
        return t;
    }

    static TimeSpan Ms(double v)
    {
        return TimeSpan.FromMilliseconds(v);
    }

    static void Key(
        DoubleAnimationUsingKeyFrames a,
        double x,
        int time,
        double x1,
        double y1,
        double x2,
        double y2
    )
    {
        a.KeyFrames.Add(
            new SplineDoubleKeyFrame(x, KeyTime.FromTimeSpan(Ms(time)), new KeySpline(x1, y1, x2, y2))
        );
    }

    static DoubleAnimationUsingKeyFrames Glide(double from, double to, int ms, int delay, double extra)
    {
        var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(Ms(0))));
        if (delay > 0)
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(Ms(delay))));
        if (extra == 0)
            Key(a, to, delay + ms, .18, .74, .22, 1);
        else
        {
            Key(a, to + extra, delay + ms * 68 / 100, .20, .8, .25, 1);
            Key(a, to, delay + ms, .36, 0, .3, 1);
        }
        return a;
    }

    static void To(Animatable a, DependencyProperty dp, double end, int ms, double over)
    {
        var from = (double)a.GetValue(dp);
        a.BeginAnimation(dp, null);
        a.SetValue(dp, end);
        if (Motion() && Math.Abs(from - end) > .001)
            a.BeginAnimation(dp, Glide(from, end, ms, 0, over));
    }

    public static void Rise(FrameworkElement e, int delay)
    {
        if (!Motion() || e == null)
            return;
        TranslateTransform t = e.RenderTransform as TranslateTransform;
        if (t == null && e.RenderTransform.Value.IsIdentity)
            e.RenderTransform = t = new TranslateTransform();
        if (t != null && !t.IsFrozen)
            t.BeginAnimation(TranslateTransform.YProperty, Glide(11, 0, 350, delay, -.7));
        e.BeginAnimation(
            UIElement.OpacityProperty,
            Glide(.04, (double)e.GetAnimationBaseValue(UIElement.OpacityProperty), 245, delay, 0)
        );
    }

    static Dictionary<string, ControlTemplate> templates = new Dictionary<string, ControlTemplate>();

    static ControlTemplate Template(string kind)
    {
        ControlTemplate temp;
        if (templates.TryGetValue(kind, out temp))
            return temp;
        string r =
            kind == "card" ? "16"
            : kind == "row" ? "12"
            : "24";
        var x =
            @"<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
   <Grid Background='Transparent'>
    <Border x:Name='face' CornerRadius='RR' Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}'/>
    <Border x:Name='hover' IsHitTestVisible='False' CornerRadius='RR' Background='{DynamicResource Hover}' Opacity='0'/>
    <ContentPresenter x:Name='label' RecognizesAccessKey='True' Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' SnapsToDevicePixels='{TemplateBinding SnapsToDevicePixels}'/>
    <Border x:Name='focus' IsHitTestVisible='False' CornerRadius='RR' BorderBrush='{DynamicResource Accent}' BorderThickness='2' Opacity='0'/>
   </Grid>
   <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Opacity' Value='1'/></Trigger>
     <Trigger Property='IsPressed' Value='True'><Setter TargetName='label' Property='Opacity' Value='.63'/><Setter TargetName='face' Property='Opacity' Value='.78'/></Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focus' Property='Opacity' Value='.94'/></Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.44'/><Setter TargetName='hover' Property='Opacity' Value='0'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>".Replace("RR", r);
        temp = (ControlTemplate)XamlReader.Parse(x);
        templates[kind] = temp;
        return temp;
    }

    static readonly DependencyProperty Wired = DependencyProperty.RegisterAttached(
        "Wired",
        typeof(bool),
        typeof(DawnUI),
        new PropertyMetadata(false)
    );

    public static void Button(Button b, string kind)
    {
        if (b == null)
            return;
        b.Template = Template(kind == "card" || kind == "row" ? kind : "button");
        b.BorderThickness = new Thickness(0);
        b.Cursor = Cursors.Hand;
        if (kind == "primary")
        {
            b.SetResourceReference(Control.BackgroundProperty, "Txt");
            Fg(b, "Bg");
        }
        else if (kind == "soft" || kind == "card")
        {
            b.SetResourceReference(Control.BackgroundProperty, "Well");
        }
        else
        {
            b.Background = Brushes.Transparent;
            if (kind == "danger")
                Fg(b, "Bad");
        }
        if (!(bool)b.GetValue(Wired))
        {
            b.SetValue(Wired, true);
            b.MouseEnter += delegate
            {
                if (!Motion() || !b.IsEnabled)
                    return;
                var h = b.Template.FindName("hover", b) as Border;
                if (h != null)
                    h.BeginAnimation(UIElement.OpacityProperty, Glide(0, 1, 155, 0, 0));
            };
            b.PreviewMouseLeftButtonDown += delegate
            {
                if (!Motion())
                    return;
                var l = b.Template.FindName("label", b) as FrameworkElement;
                if (l == null)
                    return;
                var t = l.RenderTransform as TranslateTransform;
                if (t == null || t.IsFrozen)
                {
                    l.RenderTransform = t = new TranslateTransform();
                }
                t.BeginAnimation(TranslateTransform.YProperty, Glide(1.7, t.Y, 175, 0, -.35));
            };
        }
    }

    internal static void SwitchStyle(Button b, bool animate)
    {
        var choice = b.GetValue(Choice) as Check;
        if (choice != null)
        {
            choice.Paint(F<bool>(b, "State"), animate);
            return;
        }
        var ball = F<Border>(b, "ball");
        if (ball == null)
            return;
        var track = F<Border>(b, "track");
        var move = F<TranslateTransform>(b, "move");
        var on = F<bool>(b, "State");
        Bg(track, on ? "Txt" : "Off");
        Bg(ball, on ? "Bg" : "Well");
        var group = ball.RenderTransform as TransformGroup;
        if (group == null)
        {
            group = new TransformGroup();
            group.Children.Add(new ScaleTransform(1, 1, 7, 7));
            group.Children.Add(move);
            ball.RenderTransform = group;
            track.CornerRadius = new CornerRadius(11);
            ball.CornerRadius = new CornerRadius(8);
        }
        var sc = (ScaleTransform)group.Children[0];
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        double start = move.X,
            end = on ? 16 : 0;
        move.BeginAnimation(TranslateTransform.XProperty, null);
        move.X = end;
        if (animate && Motion() && b.IsVisible)
        {
            move.BeginAnimation(TranslateTransform.XProperty, Glide(start, end, 335, 0, on ? .85 : -.85));
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            Key(a, 1, 0, 0, 0, 1, 1);
            Key(a, 1.38, 72, .35, 0, .25, 1);
            Key(a, .93, 157, .35, 0, .3, 1);
            Key(a, 1, 320, .17, .7, .31, 1);
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        }
    }
}
