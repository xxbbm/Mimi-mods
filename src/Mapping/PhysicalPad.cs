using System;
using System.Runtime.InteropServices;

namespace PadMapping
{
    // The owner supplies only foreground-game samples, or zero on focus loss.
    internal sealed class PhysicalPad : IDisposable
    {
        private const int WheelUp = 256,
            WheelDown = 257;
        private readonly Action<int, bool> send;
        private readonly int[] sources = new int[WheelDown + 1];
        private readonly int[] targets = new int[24];
        private readonly bool[] held = new bool[WheelDown + 1];
        private int count;
        private bool disposed;

        internal PhysicalPad(int[] bindings)
            : this(bindings, Send) { }

        // A custom output sink allows tests to observe transitions without sending input.
        internal PhysicalPad(int[] bindings, Action<int, bool> send)
        {
            if (bindings == null || bindings.Length != 24)
                throw new ArgumentException("需要 24 个手柄键位。", "bindings");
            if (send == null)
                throw new ArgumentNullException("send");
            this.send = send;
            // Group multiple sources by output. Hold modifiers before ordinary keys.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < bindings.Length; i++)
                {
                    int key = bindings[i];
                    if (key == 0)
                        continue;
                    if (key < 0 || key == 255 || key > WheelDown)
                        throw new ArgumentException("键鼠按键编号无效。", "bindings");
                    bool modifier =
                        (key >= 16 && key <= 18) || (key >= 160 && key <= 165) || key == 91 || key == 92;
                    if (modifier != (pass == 0))
                        continue;
                    if (sources[key] == 0)
                        targets[count++] = key;
                    sources[key] |= 1 << i;
                }
            }
        }

        internal void Apply(int mask)
        {
            if (disposed)
                return;
            if (mask < 0)
                mask = 0;
            Exception failure = null;
            for (int i = count - 1; i >= 0; i--)
            {
                int key = targets[i];
                if (!held[key] || (mask & sources[key]) != 0)
                    continue;
                try
                {
                    if (key < WheelUp)
                        send(key, false);
                    held[key] = false;
                }
                catch (Exception e)
                {
                    failure = e;
                }
            }
            if (failure != null)
                throw failure;
            for (int i = 0; i < count; i++)
            {
                int key = targets[i];
                if (held[key] || (mask & sources[key]) == 0)
                    continue;
                send(key, true);
                held[key] = true;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            try
            {
                Apply(0);
            }
            catch
            {
                try
                {
                    Apply(0);
                }
                catch { }
            }
            disposed = true;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct State
        {
            public uint Packet;
            public ushort Buttons;
            public byte LT,
                RT;
            public short LX,
                LY,
                RX,
                RY;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState", ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetState(uint slot, out State state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState", ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetLegacyState(uint slot, out State state);

        private static bool legacy;

        internal static int Read(int slot)
        {
            if (slot < 0 || slot > 3)
                return -1;
            State s;
            uint result;
            try
            {
                try
                {
                    result = legacy ? GetLegacyState((uint)slot, out s) : GetState((uint)slot, out s);
                }
                catch (DllNotFoundException)
                {
                    legacy = true;
                    result = GetLegacyState((uint)slot, out s);
                }
            }
            catch (DllNotFoundException)
            {
                return -1;
            }
            if (result != 0)
                return -1;
            return Decode(s.Buttons, s.LT, s.RT, s.LX, s.LY, s.RX, s.RY);
        }

        // A B X Y | LB RB LT RT | Back Start LS RS | D-pad, left stick, right stick (U D L R).
        internal static int Decode(ushort buttons, int lt, int rt, int lx, int ly, int rx, int ry)
        {
            int mask =
                (buttons >> 12)
                | ((buttons & 0x300) >> 4)
                | ((buttons & 0x20) << 3)
                | ((buttons & 0x10) << 5)
                | ((buttons & 0xC0) << 4)
                | ((buttons & 0xF) << 12);
            if (lt > 30)
                mask |= 1 << 6;
            if (rt > 30)
                mask |= 1 << 7;
            return mask | (Directions(lx, ly) << 16) | (Directions(rx, ry) << 20);
        }

        private static int Directions(int x, int y)
        {
            const int threshold = 16384;
            return (
                    y >= threshold ? 1
                    : y <= -threshold ? 2
                    : 0
                )
                | (
                    x <= -threshold ? 4
                    : x >= threshold ? 8
                    : 0
                );
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public int X,
                Y;
            public uint Data,
                Flags,
                Time;
            public UIntPtr Extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            public ushort VirtualKey,
                Scan;
            public uint Flags,
                Time;
            public UIntPtr Extra;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct Payload
        {
            [FieldOffset(0)]
            public MouseInput Mouse;

            [FieldOffset(0)]
            public KeyboardInput Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint Type;
            public Payload Data;
        }

        private static readonly int InputSize = Marshal.SizeOf(typeof(Input));

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern uint SendInput(uint count, ref Input input, int size);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern uint MapVirtualKeyW(uint key, uint method);

        private static Input MakeInput(int key, bool down)
        {
            Input input = new Input();
            switch (key)
            {
                case 1:
                    input.Data.Mouse.Flags = down ? 2u : 4u;
                    break;
                case 2:
                    input.Data.Mouse.Flags = down ? 8u : 16u;
                    break;
                case 4:
                    input.Data.Mouse.Flags = down ? 32u : 64u;
                    break;
                case 5:
                case 6:
                    input.Data.Mouse.Flags = down ? 128u : 256u;
                    input.Data.Mouse.Data = (uint)(key - 4);
                    break;
                case WheelUp:
                case WheelDown:
                    input.Data.Mouse.Flags = 0x800;
                    input.Data.Mouse.Data = key == WheelUp ? 120u : unchecked((uint)-120);
                    break;
                default:
                    input.Type = 1;
                    uint code = MapVirtualKeyW((uint)key, 4); // MAPVK_VK_TO_VSC_EX
                    KeyboardInput kb = new KeyboardInput();
                    if (!down)
                        kb.Flags = 2; // KEYEVENTF_KEYUP
                    if (code == 0 || (code >> 8) == 0xE1 || key == 19 || key == 44)
                        kb.VirtualKey = (ushort)key;
                    else
                    {
                        kb.Scan = (ushort)(code & 255);
                        kb.Flags |= 8; // KEYEVENTF_SCANCODE
                        // Some layouts report the number-pad scan code for navigation keys.
                        if (
                            (code >> 8) == 0xE0
                            || (key >= 33 && key <= 40)
                            || key == 45
                            || key == 46
                            || key == 144
                        )
                            kb.Flags |= 1;
                    }
                    input.Data.Keyboard = kb;
                    break;
            }
            return input;
        }

        internal static void Send(int key, bool down)
        {
            Input input = MakeInput(key, down);
            if (key == 69)
                input.Data.Keyboard.Extra = (UIntPtr)0x4D4D454Bu;
            if (SendInput(1, ref input, InputSize) != 1)
                throw new InvalidOperationException("无法发送键鼠输入，请检查游戏与安装器是否以相同权限运行。");
        }
    }
}
