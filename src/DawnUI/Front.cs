using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

public static partial class DawnUI
{
    sealed partial class Shell
    {
        Grid hero;
        Border feature;
        bool wallHome;
        Image gamePicture;
        TextBlock gameEnglish,
            libraryInfo;
        Button switchArt;
        TextBlock heroTitle;
        Grid wire;
        TextBlock overview;
        Border portrait,
            rim;
        Grid print;

        void Hero()
        {
            hero = new Grid { Margin = new Thickness(25, 0, 25, 0) };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.47, GridUnitType.Star) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Add(body, hero, 0, 0);
            var canvas = new Grid();
            feature = new Border
            {
                Child = canvas,
                CornerRadius = new CornerRadius(22),
                Margin = new Thickness(0, 0, 12, 0),
            };
            Add(hero, feature, 0, 0);
            feature.SizeChanged += delegate
            {
                feature.Clip = new RectangleGeometry(
                    new Rect(0, 0, feature.ActualWidth, feature.ActualHeight),
                    22,
                    22
                );
                Preview();
            };
            wire = new Grid
            {
                IsHitTestVisible = false,
                Opacity = .49,
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = 65,
            };
            var waves = new Canvas { Width = 640, Height = 162 };
            for (int i = 0; i < 22; i++)
            {
                double f = i / 21.0;
                var geom = new StreamGeometry();
                using (var s = geom.Open())
                {
                    s.BeginFigure(new Point(25, 195 + f * 56), false, false);
                    s.BezierTo(
                        new Point(205, 180 - 55 * f),
                        new Point(244, 93 - 170 * f),
                        new Point(402, 104 - 45 * f),
                        true,
                        false
                    );
                    s.BezierTo(
                        new Point(520, 113 + 48 * f),
                        new Point(584, 53 - 16 * f),
                        new Point(690, -32 + 126 * f),
                        true,
                        false
                    );
                }
                geom.Freeze();
                waves.Children.Add(
                    new Path
                    {
                        Data = geom,
                        Stroke = Ink("89FF7439"),
                        StrokeThickness = .62,
                    }
                );
            }
            wire.Children.Add(new Viewbox { Stretch = Stretch.Fill, Child = waves });
            canvas.Children.Add(wire);
            portrait = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(5),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true,
            };
            portrait.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 14,
                ShadowDepth = 3,
                Direction = 270,
                Color = Color.FromRgb(60, 38, 19),
                Opacity = .15,
                RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance,
            };
            canvas.Children.Add(portrait);
            print = new Grid();
            portrait.Child = print;
            gamePicture = new Image
            {
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false,
                Opacity = .95,
            };
            RenderOptions.SetBitmapScalingMode(gamePicture, BitmapScalingMode.HighQuality);
            gamePicture.SizeChanged += delegate
            {
                double size = Math.Min(gamePicture.ActualWidth, gamePicture.ActualHeight);
                if (size > 0)
                    gamePicture.Clip = new RectangleGeometry(new Rect(0, 0, size, size), size * .20, size * .20);
            };
            print.Children.Add(gamePicture);
            rim = new Border
            {
                BorderThickness = new Thickness(1),
                BorderBrush = Grad("65FFFFFF", "230E0B08"),
                Background = Grad("13FFFFFF", "00FFFFFF"),
                IsHitTestVisible = false,
            };
            print.Children.Add(rim);
            var title = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(27, 0, 0, 0),
            };
            var eyebrow = new StackPanel { Orientation = Orientation.Horizontal };
            var dot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = Ink("FF570D"),
                Margin = new Thickness(0, 1, 8, 0),
            };
            eyebrow.Children.Add(dot);
            var en = gameEnglish = Text("ESCAPE THE BACKROOMS", 11.5, "Muted", true);
            en.FontFamily = new FontFamily("Segoe UI");
            en.FontWeight = FontWeights.Bold;
            eyebrow.Children.Add(en);
            title.Children.Add(eyebrow);
            heroTitle = Text("逃离后室", 35, "Txt", true);
            heroTitle.FontWeight = FontWeights.Bold;
            heroTitle.Margin = new Thickness(-2, 4, 0, 0);
            title.Children.Add(heroTitle);
            overview = Text("正在检查游戏目录…", 12, "Dim", false);
            overview.Margin = new Thickness(0, 6, 0, 0);
            title.Children.Add(overview);
            libraryInfo = Text("93 款模组", 13, "Muted", false);
            libraryInfo.Margin = new Thickness(0, 6, 0, 0);
            title.Children.Add(libraryInfo);
            canvas.Children.Add(title);
            WallpaperChoice();
        }

        void Entrance()
        {
            if (!Motion())
                return;
            Rise(feature, 10);
            if (tools != null)
                foreach (Button b in tools.Children)
                    Rise(b, 70 + Grid.GetColumn(b) * 40);
            if (libraryTools != null && libraryTools.IsVisible)
                foreach (Button b in libraryTools.Children)
                    Rise(b, 70 + Grid.GetColumn(b) * 40);
        }

        void Totals(bool scanning, int installed, int add, int remove)
        {
            overview.Text = scanning
                ? "正在检查游戏目录…"
                : "已安装 "
                    + installed
                    + " 项"
                    + (add == 0 ? "" : "   ·   待安装 " + add + " 项")
                    + (remove == 0 ? "" : "   ·   待移除 " + remove + " 项");
        }

        void ColorHero()
        {
            if (theme == 0)
                feature.Background = Grad("FFFFFF", "FFF3E9");
            else if (theme == 1)
                feature.Background = Grad("1D1E22", "22252C");
            else if (theme == 2)
                feature.Background = Grad("213932", "202A23");
            else
                feature.Background = Grad("FBFDFF", "E2EAF6");
            portrait.Background = IsDay(theme) ? Grad("E8FFFFFF", "70FFFFFF") : Grad("4BFFFFFF", "18FFFFFF");
            portrait.BorderBrush = IsDay(theme) ? Grad("FFFFFFFF", "CAFFFFFF") : Grad("7BFFFFFF", "25FFFFFF");
            wire.Opacity =
                theme == 0 ? .46
                : theme == 3 ? .28
                : .32;
            Paper();
        }
    }
}
