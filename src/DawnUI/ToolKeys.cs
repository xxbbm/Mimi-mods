// WPF adaptation of DawnUI Key Press and Hotkey Recorder for the two tool entrances.
// Key surface and its inset rim adapted from sahilxkhadka, Uiverse Galaxy (MIT).
// Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

public static partial class DawnUI
{
    sealed partial class Shell
    {
        // The preview never injects input or reads keys. All motion stays inside the button.
        sealed class TravelKey
        {
            readonly TranslateTransform down = new TranslateTransform();
            readonly Border light;
            readonly double reach, spring, damping;

            internal TravelKey(Canvas panel, double x, double y, double width, double height,
                string legend, string text, string cap, string baseColour, int tune, bool round)
            {
                reach = new[] { 4.4, 5.2, 6.0 }[tune];
                spring = new[] { 900.0, 420.0, 180.0 }[tune];
                damping = new[] { 16.0, 22.0, 26.0 }[tune];
                var corners = new CornerRadius(round ? width / 2 : 8);
                var bottom = new Border
                {
                    Width = width, Height = height + reach, CornerRadius = corners,
                    Background = Ink(baseColour),
                };
                Position(panel, bottom, x, y);
                bottom.Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Opacity = .16, Color = Color.FromRgb(18, 21, 28),
                    ShadowDepth = 3.5, Direction = 270, BlurRadius = 7,
                };
                var content = new Grid();
                bool dark = round;
                bool accent = cap == "F15B33";
                var shell = round
                    ? Grad("53565D", "15171B")
                    : accent ? Grad("FF8D65", "BA3E20") : Grad("F9F9F9", "BFBFC3");
                var face = new Border
                {
                    Width = width, Height = height, CornerRadius = corners,
                    Background = shell, Child = content, RenderTransform = down,
                    BorderThickness = new Thickness(1), BorderBrush = Ink("280A0D12"),
                };
                var surface = new Border
                {
                    Margin = dark ? new Thickness(1.6, 1.4, 1.6, 2.2) : new Thickness(3.2, 1.2, 3.2, 4.7),
                    CornerRadius = dark ? corners : new CornerRadius(6.5),
                    Background = dark ? Grad("353840", cap) : Grad(cap, accent ? "F36940" : "E9E9EB"),
                    BorderThickness = new Thickness(.7),
                    BorderBrush = Ink(dark ? "33000000" : "70FFFFFF"),
                };
                content.Children.Add(surface);
                light = new Border
                {
                    Background = Brushes.White, Opacity = 0, CornerRadius = corners,
                };
                content.Children.Add(light);
                var symbol = new TextBlock
                {
                    Text = legend, FontSize = round ? 16 : width > 50 ? 16 : 18,
                    Foreground = Ink(text), FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    FontFamily = new FontFamily("Segoe UI"), Margin = new Thickness(0, round ? -2 : -4, 0, 0),
                };
                content.Children.Add(symbol);
                Position(panel, face, x, y);
            }

            internal void Tap(int delay)
            {
                if (!Motion())
                    return;
                var travel = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                Key(travel, down.Y, 0, 0, 0, 1, 1);
                if (delay > 0)
                    Key(travel, 0, delay, .2, .8, .2, 1);
                Key(travel, reach, delay + 68, .25, .72, .3, 1);
                Key(travel, reach, delay + 130, 0, 0, 1, 1);
                double z = damping / 2, w = Math.Sqrt(spring - z * z);
                for (int i = 1; i < 36; i++)
                {
                    double t = i / 60.0;
                    double v = Math.Exp(-z * t) * (Math.Cos(w * t) + z / w * Math.Sin(w * t));
                    travel.KeyFrames.Add(new LinearDoubleKeyFrame(
                        v * reach, KeyTime.FromTimeSpan(Ms(delay + 130 + i * 16))));
                }
                Key(travel, 0, delay + 730, .2, .8, .2, 1);
                down.BeginAnimation(TranslateTransform.YProperty, travel);
                var glow = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                Key(glow, 0, delay, 0, 0, 1, 1);
                Key(glow, .24, delay + 80, .2, .8, .2, 1);
                Key(glow, 0, delay + 350, .2, .8, .2, 1);
                light.BeginAnimation(UIElement.OpacityProperty, glow);
            }
        }

        internal static Canvas Device(bool pad, Button owner = null)
        {
            var panel = new Canvas
            {
                Width = 148, Height = 100,
                IsHitTestVisible = false, SnapsToDevicePixels = true,
            };
            var keys = new List<TravelKey>();
            if (pad)
            {
                keys.Add(new TravelKey(panel, 57, 60, 34, 34, "A", "92E1AF", "26292F", "101114", 1, true));
                keys.Add(new TravelKey(panel, 87, 31, 34, 34, "B", "FF9478", "26292F", "101114", 0, true));
                keys.Add(new TravelKey(panel, 57, 2, 34, 34, "Y", "FFD880", "26292F", "101114", 1, true));
                keys.Add(new TravelKey(panel, 27, 31, 34, 34, "X", "90C0FF", "26292F", "101114", 0, true));
            }
            else
            {
                keys.Add(new TravelKey(panel, 11, 25, 70, 45, "Shift", "292B30", "F6F6F4", "B1B3B8", 2, false));
                keys.Add(new TravelKey(panel, 89, 25, 47, 45, "E", "FFFFFF", "F15B33", "B7391B", 0, false));
            }
            if (owner != null)
            {
                Action preview = delegate
                {
                    if (!owner.IsEnabled || !Motion())
                        return;
                    for (int i = 0; i < keys.Count; i++)
                        keys[i].Tap(i * (pad ? 84 : 111));
                };
                owner.MouseEnter += delegate { preview(); };
                owner.GotKeyboardFocus += delegate { if (!owner.IsMouseOver) preview(); };
                owner.PreviewMouseLeftButtonDown += delegate { keys[0].Tap(0); };
            }
            return panel;
        }
    }
}
