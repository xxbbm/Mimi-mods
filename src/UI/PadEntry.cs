using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

internal partial class Studio
{
    internal sealed class PadEntry
    {
        internal static void Attach(Studio window)
        {
            var bar = (StackPanel)window.bulk[0].Parent;
            Studio.shapes["pad"] =
                "M8 5 H16 Q20 5 21 10 L22 17 Q22 21 19 20 L15 16 H9 L5 20 Q2 21 2 17 L3 10 Q4 5 8 5 Z M6 11 H10 M8 9 V13 M15 12 H15.4 M17.6 9.6 H18";
            var b = Studio.Btn("手柄映射", null, "Soft", "pad", "自定义键鼠与手柄的双向映射", 18);
            b.Margin = new Thickness(0, 0, 12, 0);
            bar.Children.Insert(0, b);
            try
            {
                new PadMapping.Manager(window, b, window.prefDir);
            }
            catch (Exception e)
            {
                b.IsEnabled = false;
                b.ToolTip = e.GetBaseException().Message;
            }
        }
    }
}
