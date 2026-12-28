using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PadMapping
{
    internal sealed partial class MacroEditor
    {
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        readonly DispatcherTimer showTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        readonly Stopwatch clock = new Stopwatch();
        Border overlay;
        Button finish,
            cancel,
            pair;
        TextBlock capTitle,
            capHint,
            capPad,
            capCount,
            capRead;
        Recorder recorder;
        bool capturing;
        int capture,
            waitingMod;
        int cursor = -1;
        long until;

        internal void Summary()
        {
            var p = Current;
            int total = p.Steps.Sum(s => s.Ms);
            bool repeats = p.Mode != 0 || p.Repeat != 1;
            if (gap != null)
                gap.IsEnabled = repeats && !Live;
            long cycle = total + (repeats ? p.Gap : 0);
            duration.Text = p.Steps.Count + " / 256 步    ·    每轮 " + cycle + " ms";
            if (p.Steps.Count > 0 && p.Mode != 0 && cycle > 0)
                duration.Text += "    ·    理论 " + (1000.0 / cycle).ToString("0.##") + " 轮/秒";
            else if (p.Mode == 0 && p.Repeat > 1)
                duration.Text += "    ·    共 " + ((cycle * p.Repeat - p.Gap) / 1000.0).ToString("0.##") + " 秒";
            if (p.Steps.Count == 0)
                duration.Text = "录制一段动作，或逐步添加按键和等待";
            if (record != null)
            {
                record.IsEnabled = insert.IsEnabled = pause.IsEnabled = !Live && p.Steps.Count < 256;
                clear.IsEnabled = !Live && p.Steps.Count > 0;
                preview.IsEnabled = !Live && p.Steps.Count > 0;
            }
        }

        internal void DrawSteps()
        {
            sequence.Children.Clear();
            var steps = Current.Steps;
            if (steps.Count == 0)
            {
                var instructions = new StackPanel { Margin = new Thickness(15, 20, 15, 22) };
                var label = Text("从一个按键开始", 15, "Txt", true);
                instructions.Children.Add(label);
                var details = Text(
                    "点击“录制”，或用“＋ 按键”添加键盘、鼠标和组合键。\n长按一个键时，可依次插入按下、等待和松开。",
                    13,
                    "Muted"
                );
                details.LineHeight = 22;
                details.TextWrapping = TextWrapping.Wrap;
                Space(details, 0, 8);
                instructions.Children.Add(details);
                sequence.Children.Add(Tile(instructions, "Well", 8));
            }
            for (int i = 0; i < steps.Count; i++)
            {
                int number = i;
                var step = steps[i];
                var row = Cols(35, 94, 0, 8, 100, 30, 30, 34);
                row.Height = 48;
                Space(row, 6, 0, 6, 0);
                var order = Text((i + 1).ToString("00"), 12, "Dim", true);
                order.HorizontalAlignment = HorizontalAlignment.Center;
                Put(row, order, 0);
                var kind = new ComboBox
                {
                    ItemsSource = new[] { "点击", "按下", "松开", "等待" },
                    SelectedIndex = step.Kind,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Space(kind, 0, 0, 8, 0);
                Put(row, kind, 1);
                AutomationProperties.SetName(kind, "第 " + (i + 1) + " 步类型");
                kind.SelectionChanged += delegate
                {
                    if (kind.SelectedIndex < 0 || kind.SelectedIndex == step.Kind)
                        return;
                    int next = kind.SelectedIndex;
                    if (next == 3)
                    {
                        step.Kind = 3;
                        step.Key = step.Mods = 0;
                        step.Ms = 100;
                        Dirty();
                        DrawSteps();
                        return;
                    }
                    if (step.Kind == 3 || (step.Key > 255 && next > 0) || (step.Mods != 0 && next > 0))
                    {
                        kind.SelectedIndex = step.Kind;
                        Capture(number, next);
                        return;
                    }
                    step.Kind = next;
                    step.Ms = next == 0 ? 40 : 0;
                    Dirty();
                    DrawSteps();
                };
                if (step.Kind == 3)
                {
                    var wait = Text("等待后继续", 13, "Muted");
                    wait.HorizontalAlignment = HorizontalAlignment.Center;
                    Put(row, wait, 2);
                }
                else
                {
                    var key = ButtonFor(
                        Combo(step.Key, step.Mods),
                        delegate
                        {
                            Capture(number);
                        }
                    );
                    key.Padding = new Thickness(5, 0, 5, 0);
                    key.FontWeight = FontWeights.SemiBold;
                    Hint(key, "点击重新录入按键");
                    Put(row, key, 2);
                }
                if (step.Kind == 3 || step.Kind == 0 && step.Key < 256)
                {
                    var times = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        VerticalAlignment = VerticalAlignment.Center,
                    };
                    var n = Number(
                        step.Ms,
                        1,
                        60000,
                        delegate(int value)
                        {
                            step.Ms = value;
                            Dirty();
                            Summary();
                        },
                        step.Kind == 3 ? "等待时间（毫秒）" : "按住时长（毫秒）"
                    );
                    times.Children.Add(n);
                    var unit = Text("ms", 12, "Dim");
                    Space(unit, 6);
                    times.Children.Add(unit);
                    Put(row, times, 4);
                }
                else
                {
                    var info = Text(
                        step.Key > 255 ? "一格"
                            : step.Kind == 1 ? "持续按住"
                            : "立即松开",
                        12,
                        "Dim"
                    );
                    Space(info, 9);
                    Put(row, info, 4);
                }
                var up = ButtonFor(
                    "↑",
                    delegate
                    {
                        Move(number, -1);
                    },
                    "Bare"
                );
                up.IsEnabled = i > 0;
                var down = ButtonFor(
                    "↓",
                    delegate
                    {
                        Move(number, 1);
                    },
                    "Bare"
                );
                down.IsEnabled = i + 1 < steps.Count;
                var del = ButtonFor(
                    "×",
                    delegate
                    {
                        steps.RemoveAt(number);
                        Dirty();
                        DrawSteps();
                    },
                    "Bare"
                );
                int column = 5;
                foreach (var b in new[] { up, down, del })
                {
                    Width(b, 29);
                    b.FontSize = 16;
                    string a =
                        column == 5 ? "上移"
                        : column == 6 ? "下移"
                        : "删除";
                    Hint(b, a + "第 " + (i + 1) + " 步");
                    AutomationProperties.SetName(b, (string)b.ToolTip);
                    Put(row, b, column++);
                }
                var card = Tile(row, "Well", 7);
                Space(card, 0, 0, 4, 5);
                sequence.Children.Add(card);
            }
            Summary();
        }

        internal void Append(Step step)
        {
            if (Current.Steps.Count >= 256)
                return;
            Current.Steps.Add(step);
            Dirty();
            DrawSteps();
            timeline.ScrollToBottom();
        }

        internal void Move(int i, int d)
        {
            var steps = Current.Steps;
            if (i + d < 0 || i + d >= steps.Count)
                return;
            var before = steps[i];
            steps.RemoveAt(i);
            steps.Insert(i + d, before);
            Dirty();
            DrawSteps();
            ((FrameworkElement)sequence.Children[i + d]).BringIntoView();
        }

        void Preview()
        {
            if (showTimer.IsEnabled)
            {
                StopPreview();
                Note("预览已停止。");
                return;
            }
            if (Live || Current.Steps.Count == 0)
                return;
            cursor = -1;
            until = 0;
            clock.Restart();
            Caption(preview, "停止预览");
            showTimer.Start();
            Highlight();
        }

        void StopPreview()
        {
            if (!showTimer.IsEnabled)
                return;
            showTimer.Stop();
            clock.Stop();
            Caption(preview, "▷ 预览一轮");
            if (cursor >= 0 && cursor < sequence.Children.Count)
                ((Border)sequence.Children[cursor]).SetResourceReference(Border.BackgroundProperty, "Well");
            cursor = -1;
        }

        void Highlight()
        {
            if (clock.ElapsedMilliseconds < until)
                return;
            if (cursor >= 0 && cursor < sequence.Children.Count)
                ((Border)sequence.Children[cursor]).SetResourceReference(Border.BackgroundProperty, "Well");
            cursor++;
            if (cursor >= Current.Steps.Count)
            {
                StopPreview();
                Note("预览完成，没有输出实际按键。");
                return;
            }
            var card = (Border)sequence.Children[cursor];
            card.SetResourceReference(Border.BackgroundProperty, "Glow");
            card.BringIntoView();
            var step = Current.Steps[cursor];
            until = clock.ElapsedMilliseconds + Math.Max(160, step.Ms);
            Note("预览第 " + (cursor + 1) + " 步    ·    短动作放慢显示，不发送按键。");
        }

        void MakeCapture()
        {
            var body = Cols(0);
            Rows(body, -1, -1, 0, -1, -1);
            Space(body, 32, 28, 32, 28);
            capTitle = Text("", 21, "Txt", true);
            Put(body, capTitle, 0);
            capHint = Text("", 14, "Muted");
            capHint.TextWrapping = TextWrapping.Wrap;
            capHint.LineHeight = 23;
            Space(capHint, 0, 9, 0, 22);
            Put(body, capHint, 0, 1);
            var pad = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            capPad = Text("", 23, "Accent", true);
            capPad.HorizontalAlignment = HorizontalAlignment.Center;
            capCount = Text("", 14, "Muted");
            capCount.HorizontalAlignment = HorizontalAlignment.Center;
            Space(capCount, 0, 16);
            capRead = Text("", 14, "Dim");
            capRead.HorizontalAlignment = HorizontalAlignment.Center;
            Space(capRead, 0, 12);
            capRead.TextAlignment = TextAlignment.Center;
            pad.Children.Add(capPad);
            pad.Children.Add(capCount);
            pad.Children.Add(capRead);
            var card = Tile(pad, "Well", 10);
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
            card.BorderThickness = new Thickness(1);
            Put(body, card, 0, 2);
            var foot = Text("仅此面板接收录入，切换窗口会取消。不会记录鼠标移动或改变灵敏度。", 13, "Dim");
            foot.TextWrapping = TextWrapping.Wrap;
            Space(foot, 0, 16, 0, 14);
            Put(body, foot, 0, 3);
            var actions = Cols(0, -1, -1);
            pair = ButtonFor("设为 E + 鼠标左键", Pair);
            pair.Height = 38;
            pair.HorizontalAlignment = HorizontalAlignment.Left;
            Put(actions, pair, 0);
            cancel = ButtonFor("取消  Esc", Cancel);
            cancel.Height = 38;
            finish = ButtonFor("完成录制  F11", Finish, "Primary");
            Space(finish, 10);
            Put(actions, cancel, 1);
            Put(actions, finish, 2);
            Put(body, actions, 0, 4);
            overlay = Tile(body, "Bg", 0);
            overlay.Visibility = Visibility.Collapsed;
            overlay.Focusable = true;
            root.Children.Add(overlay);
            timer.Tick += delegate
            {
                UpdateCount();
                if (clock.ElapsedMilliseconds >= 60000)
                    Finish();
            };
            showTimer.Tick += delegate
            {
                Highlight();
            };
            window.PreviewKeyDown += KeyPressed;
            window.PreviewKeyUp += KeyReleased;
            window.PreviewMouseDown += MouseAction;
            window.PreviewMouseUp += MouseAction;
            window.PreviewMouseWheel += WheelAction;
            window.Deactivated += delegate
            {
                if (capturing)
                    Cancel();
                StopPreview();
            };
        }

        int captureKind;

        internal void Capture(int code, int kind = -1)
        {
            if (Live || capturing)
                return;
            StopPreview();
            capture = code;
            waitingMod = 0;
            captureKind = kind < 0 ? (code >= 0 ? Current.Steps[code].Kind : 0) : kind;
            capturing = true;
            capRead.Text = "";
            capCount.Text = "";
            ((UIElement)root.Children[0]).IsEnabled = false;
            overlay.Visibility = Visibility.Visible;
            Keyboard.Focus(overlay);
            pair.Visibility = code == -1 ? Visibility.Visible : Visibility.Collapsed;
            finish.Visibility = code == -2 ? Visibility.Visible : Visibility.Collapsed;
            if (code == -2)
            {
                recorder = new Recorder();
                clock.Restart();
                timer.Start();
                capTitle.Text = "●  正在录制";
                capPad.Text = "在这里按键或点击鼠标";
                capHint.Text = "录制会追加到当前序列末尾，自动保留按键时长和间隔。按 F11 完成，Esc 取消。";
                UpdateCount();
            }
            else
            {
                capTitle.Text =
                    code == -1 ? "绑定触发键"
                    : code == -3 ? "添加按键动作"
                    : "修改第 " + (code + 1) + " 步";
                capPad.Text = "请按键盘或点击鼠标";
                capHint.Text =
                    code == -1
                        ? "支持 Ctrl、Shift、Alt 组合触发。鼠标可用左右键、中键和两个侧键。"
                        : "可使用键盘、鼠标五键和滚轮。点击动作可直接按下组合键。";
                capCount.Text = "F12 保留用于紧急停用    ·    Esc 取消";
            }
        }

        void UpdateCount()
        {
            if (recorder != null)
                capCount.Text =
                    recorder.Count
                    + " 步    ·    "
                    + (clock.ElapsedMilliseconds / 1000.0).ToString("0.0")
                    + " / 60 秒";
        }

        void Cancel()
        {
            capturing = false;
            timer.Stop();
            clock.Reset();
            recorder = null;
            waitingMod = 0;
            overlay.Visibility = Visibility.Collapsed;
            root.Children[0].IsEnabled = true;
        }

        internal void Finish()
        {
            if (!capturing || recorder == null)
                return;
            var recorded = recorder.Finish((int)clock.ElapsedMilliseconds);
            bool limited = recorder.Full || clock.ElapsedMilliseconds >= 60000;
            Cancel();
            if (recorded.Count == 0)
            {
                Note("没有记录到按键。");
                return;
            }
            if (recorded.Count + Current.Steps.Count > 256)
            {
                if (!Confirm("追加后会超过 256 步。要用本次录制替换原来的步骤吗？"))
                    return;
                Current.Steps.Clear();
            }
            Current.Steps.AddRange(recorded);
            Dirty();
            DrawSteps();
            timeline.ScrollToBottom();
            Note(
                (limited ? "达到录制上限，已结束。" : "")
                    + "已添加 "
                    + recorded.Count
                    + " 步，可修改时长或调整顺序。"
            );
        }

        static bool Modifier(int key)
        {
            var k = MacroStore.Family(key);
            return k == 16 || k == 17 || k == 18;
        }

        static int Modifiers()
        {
            var m = Keyboard.Modifiers;
            return ((m & ModifierKeys.Control) != 0 ? 1 : 0)
                | ((m & ModifierKeys.Shift) != 0 ? 2 : 0)
                | ((m & ModifierKeys.Alt) != 0 ? 4 : 0);
        }

        void Pair()
        {
            if (capture != -1 || !capturing)
                return;
            Cancel();
            Current.Trigger = 258;
            Current.Mods = 0;
            Current.Mode = 1;
            Current.HoldMs = 0;
            Dirty();
            Refresh();
        }

        internal void Take(int key, bool down, int mods)
        {
            if (!capturing)
                return;
            if (!MacroStore.ValidKey(key))
            {
                capRead.Text = "该按键不可用，F12 为紧急停用键。";
                return;
            }
            if (recorder != null)
            {
                recorder.Add(key, down, (int)clock.ElapsedMilliseconds);
                capPad.Text = Label(key);
                capRead.Text =
                    key >= 256 ? "滚动"
                    : down ? "按下"
                    : "松开";
                UpdateCount();
                if (recorder.Full)
                    Finish();
                return;
            }
            if (Modifier(key))
            {
                if (down)
                {
                    waitingMod = key;
                    capPad.Text = Label(key) + " + …";
                    return;
                }
                if (capture == -1 || waitingMod != key)
                {
                    capPad.Text = "请按主键或组合键";
                    return;
                }
                mods = 0;
            }
            else if (!down)
                return;
            if (
                capture == -1
                && (
                    (key == 69 && Mouse.LeftButton == MouseButtonState.Pressed)
                    || (key == 1 && Keyboard.IsKeyDown(Key.E))
                )
            )
            {
                Pair();
                return;
            }
            if (capture == -1 && key > 254)
            {
                capRead.Text = "滚轮可作为动作，请另选键盘或鼠标按键触发。";
                return;
            }
            if (captureKind != 0 && key >= 256)
            {
                capRead.Text = "滚轮仅支持点击动作。";
                return;
            }
            int id = capture;
            Cancel();
            if (id == -1)
            {
                var p = Current;
                if (p.Trigger == 258 && key == 69 && mods == 0 && p.HoldMs == 0)
                    p.HoldMs = 300;
                p.Trigger = key;
                p.Mods = mods;
                NormalizeTiming(p, true);
                Dirty();
                Refresh();
                return;
            }
            int time =
                id >= 0 && Current.Steps[id].Kind == 0 && Current.Steps[id].Ms > 0 ? Current.Steps[id].Ms : 40;
            var step = new Step
            {
                Key = key,
                Kind = captureKind,
                Ms = key >= 256 || captureKind != 0 ? 0 : time,
                Mods = captureKind != 0 ? 0 : mods,
            };
            if (id < 0)
                Append(step);
            else
            {
                Current.Steps[id] = step;
                Dirty();
                DrawSteps();
            }
        }

        static int Translate(KeyEventArgs e)
        {
            Key k =
                e.Key == Key.System ? e.SystemKey
                : e.Key == Key.ImeProcessed ? e.ImeProcessedKey
                : e.Key;
            return KeyInterop.VirtualKeyFromKey(k);
        }

        void KeyPressed(object o, KeyEventArgs e)
        {
            int key = Translate(e);
            if (!capturing)
            {
                if (key == 123 && Live)
                {
                    hub.Stop("F12 已紧急停用全部宏。", false);
                    e.Handled = true;
                }
                if (key == 27)
                {
                    e.Handled = true;
                    if (showTimer.IsEnabled)
                        StopPreview();
                    else
                        window.Close();
                }
                return;
            }
            e.Handled = true;
            if (e.IsRepeat)
                return;
            if (key == 27 || key == 123)
            {
                Cancel();
                return;
            }
            if (key == 122 && recorder != null)
            {
                Finish();
                return;
            }
            Take(key, true, Modifiers());
        }

        void KeyReleased(object o, KeyEventArgs e)
        {
            if (!capturing)
                return;
            e.Handled = true;
            Take(Translate(e), false, Modifiers());
        }

        void MouseAction(object o, MouseButtonEventArgs e)
        {
            if (!capturing || cancel.IsMouseOver || finish.IsMouseOver || pair.IsMouseOver)
                return;
            e.Handled = true;
            int k =
                e.ChangedButton == MouseButton.Left ? 1
                : e.ChangedButton == MouseButton.Right ? 2
                : e.ChangedButton == MouseButton.Middle ? 4
                : e.ChangedButton == MouseButton.XButton1 ? 5
                : 6;
            Take(k, e.RoutedEvent == Mouse.PreviewMouseDownEvent, Modifiers());
        }

        void WheelAction(object o, MouseWheelEventArgs e)
        {
            if (!capturing)
                return;
            e.Handled = true;
            if (e.Delta != 0)
                Take(e.Delta > 0 ? 256 : 257, true, Modifiers());
        }
    }
}
