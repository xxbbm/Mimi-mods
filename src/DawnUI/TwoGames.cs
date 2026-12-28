using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public static partial class DawnUI
{
    sealed class NumberOnly : IValueConverter
    {
        public object Convert(object value, Type dest, object parameter, CultureInfo culture)
        {
            string num = new string((value as string ?? "").Where(char.IsDigit).ToArray());
            return num.Length > 0 ? num : "0";
        }

        public object ConvertBack(object value, Type type, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    sealed partial class Shell
    {
        Border veil,
            l4dir;
        int lastMask = -1;
        Grid library,
            libraryTools;
        BitmapSource etb,
            l4;
        string flag;
        int lastTheme = -1;
        bool painted;

        void Paper()
        {
            if (theme < 0 || lastTheme == theme && painted == wallHome)
                return;
            painted = wallHome;
            lastTheme = theme;
            var paper = new SolidColorBrush { Opacity = wallHome ? .82 : 1 };
            var source = w.TryFindResource("Well") as SolidColorBrush;
            if (source != null)
                BindingOperations.SetBinding(
                    paper,
                    SolidColorBrush.ColorProperty,
                    new Binding("Color") { Source = source, Mode = BindingMode.OneWay }
                );
            main.Resources["DawnPaper"] = paper;
            feature.Opacity = wallHome ? .96 : 1;
        }

        void WallpaperChoice()
        {
            flag = System.IO.Path.Combine(Get<string>("prefDir"), "dawn-no-wallpaper.flag");
            // Start with the clean launcher surface when the optional wallpaper is absent.
            // Keep the USB edition's preference and any personal background.
            wallHome =
                !System.IO.File.Exists(flag)
                && (LocalAssets.HasOriginal || Get<bool>("custom") || System.IO.File.Exists(flag + ".visible"));
            var panel = (StackPanel)((ScrollViewer)pages[2]).Content;
            switchArt = new Button
            {
                Height = 32,
                MinWidth = 96,
                Margin = new Thickness(0, 0, 7, 0),
                Padding = new Thickness(11, 0, 11, 0),
                Content = wallHome ? "无背景" : "显示壁纸",
            };
            Button(switchArt, "soft");
            Fg(switchArt, "Txt");
            var g = (Grid)panel.Children[2];
            var view = g.Children.OfType<Button>().First();
            g.Children.Remove(view);
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            right.Children.Add(switchArt);
            right.Children.Add(view);
            Add(g, right, 1, 0);
            switchArt.Click += delegate
            {
                ChooseBackground(!wallHome);
            };
            Get<Button>("built").Click += delegate
            {
                ChooseBackground(true);
            };
            Get<Button>("import").Click += delegate
            {
                if (Get<bool>("custom"))
                    ChooseBackground(true);
            };
            w.Drop += delegate
            {
                if (Get<bool>("custom"))
                    ChooseBackground(true);
            };
        }

        void ChooseBackground(bool use)
        {
            if (use == wallHome)
                return;
            try
            {
                if (use)
                {
                    if (!System.IO.File.Exists(flag + ".visible"))
                    {
                        using (
                            var marker = new System.IO.FileStream(
                                flag + ".visible",
                                System.IO.FileMode.CreateNew,
                                System.IO.FileAccess.Write
                            )
                        )
                            marker.WriteByte(1);
                    }
                    if (System.IO.File.Exists(flag))
                    {
                        if (System.IO.File.ReadAllText(flag) != "off")
                            throw new InvalidOperationException();
                        System.IO.File.Delete(flag);
                    }
                }
                else
                {
                    using (
                        var f = new System.IO.FileStream(
                            flag,
                            System.IO.FileMode.CreateNew,
                            System.IO.FileAccess.Write
                        )
                    )
                    {
                        byte[] bytes = System.Text.Encoding.ASCII.GetBytes("off");
                        f.Write(bytes, 0, bytes.Length);
                    }
                }
                wallHome = use;
                switchArt.Content = wallHome ? "无背景" : "显示壁纸";
                Preview();
                if (wallHome && Motion())
                    cover.BeginAnimation(UIElement.OpacityProperty, Glide(0, 1, 230, 0, 0));
            }
            catch (System.IO.IOException)
            {
                switchArt.Content = "重试保存";
            }
            catch (UnauthorizedAccessException)
            {
                switchArt.Content = "无法写入设置";
            }
            catch (InvalidOperationException)
            {
                switchArt.Content = "无法读取设置";
            }
        }

        static BitmapSource Icon(string name)
        {
            using (var s = LocalAssets.GameIcon(name))
            {
                var decoder = new IconBitmapDecoder(
                    s,
                    BitmapCreateOptions.PreservePixelFormat,
                    BitmapCacheOption.OnLoad
                );
                var f = decoder.Frames.OrderByDescending(x => x.PixelWidth).First();
                if (f.CanFreeze)
                    f.Freeze();
                return f;
            }
        }

        void ArrangeGame(int n)
        {
            bool second = n == 3;
            if (l4dir != null)
                l4dir.Visibility = second ? Visibility.Visible : Visibility.Collapsed;
            if (n != 0 && !second)
                return;
            if (second && library == null)
            {
                library = (Grid)pages[3];
                var model = library.Tag;
                library.RowDefinitions[0].Height = body.RowDefinitions[0].Height;
                var folder = F<TextBlock>(model, "folder");
                var contents = (Grid)folder.Parent;
                l4dir = (Border)contents.Parent;
                library.Children.Remove(l4dir);
                Add(head, l4dir, 0, 0);
                l4dir.HorizontalAlignment = HorizontalAlignment.Right;
                l4dir.Margin = new Thickness(0);
                l4dir.CornerRadius = new CornerRadius(20);
                l4dir.Height = 37;
                l4dir.Width = directory.Width;
                l4dir.BorderThickness = new Thickness(0);
                Bg(l4dir, "Well");
                folder.FontSize = 12.5;
                var browse = F<Button>(model, "browse");
                Button(browse, "soft");
                browse.SetResourceReference(Control.BackgroundProperty, "Raised");
                browse.Height = 29;
                browse.MinHeight = 0;
                browse.Padding = new Thickness(12, 0, 12, 0);
                Fg(browse, "Txt");
                var count = F<TextBlock>(model, "countText");
                var already = F<Button[]>(model, "subTabs")[4];
                var macro = contents
                    .Children.OfType<Button>()
                    .FirstOrDefault(b => AutomationProperties.GetName(b) == "按键宏");
                if (macro != null)
                {
                    libraryTools = MakeTools(hero, new[] { already, macro }, true);
                    var top = (Grid)already.Parent;
                    top.ColumnDefinitions[6].Width = new GridLength(0);
                }
                libraryInfo.Text =
                    (F<System.Collections.IList>(model, "modRows").Count + 2).ToString() + " 款模组";
            }
            Grid host = second ? library : body;
            if (hero.Parent != host)
            {
                ((Grid)hero.Parent).Children.Remove(hero);
                hero.Margin = second ? new Thickness(0) : new Thickness(25, 0, 25, 0);
                Add(host, hero, 0, 0);
            }
            if (tools != null)
                tools.Visibility = second ? Visibility.Collapsed : Visibility.Visible;
            if (libraryTools != null)
                libraryTools.Visibility = second ? Visibility.Visible : Visibility.Collapsed;
            heroTitle.Text = second ? "求生之路 2" : "逃离后室";
            gameEnglish.Text = second ? "LEFT 4 DEAD 2" : "ESCAPE THE BACKROOMS";
            libraryInfo.Visibility = second ? Visibility.Visible : Visibility.Collapsed;
            overview.Visibility = second ? Visibility.Collapsed : Visibility.Visible;
            if (!second && etb == null)
                etb = Icon("backrooms.ico");
            if (second && l4 == null)
                l4 = Icon("left4dead2.ico");
            gamePicture.Source = second ? l4 : etb;
        }
    }
}
