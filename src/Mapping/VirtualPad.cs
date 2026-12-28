using System;
using System.IO;
using System.Reflection;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace PadMapping
{
    internal interface IOutput : IDisposable
    {
        void Apply(int mask);
    }

    internal static class PadFactory
    {
        private static Assembly client;

        private static void LoadClient()
        {
            if (client == null)
            {
                using (Stream r = typeof(PadFactory).Assembly.GetManifestResourceStream("Pad.Client"))
                using (var reader = new BinaryReader(r))
                    client = Assembly.Load(reader.ReadBytes((int)r.Length));
                AppDomain.CurrentDomain.AssemblyResolve += ResolveClient;
            }
        }

        internal static void Probe()
        {
            LoadClient();
            ConnectOnly();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void ConnectOnly()
        {
            using (var live = new ViGEmClient()) { }
        }

        internal static IOutput Open()
        {
            try
            {
                LoadClient();
                return Create();
            }
            catch (Exception e)
            {
                throw new InvalidOperationException("虚拟手柄连接失败。请检查 ViGEmBus 驱动及手柄空位。", e);
            }
        }

        private static Assembly ResolveClient(object sender, ResolveEventArgs a)
        {
            return a.Name == client.FullName ? client : null;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static IOutput Create()
        {
            return new VirtualPad();
        }
    }

    internal sealed class VirtualPad : IOutput
    {
        ViGEmClient client;
        IXbox360Controller pad;
        int last = -1;

        internal VirtualPad()
        {
            try
            {
                client = new ViGEmClient();
                pad = client.CreateXbox360Controller();
                pad.AutoSubmitReport = false;
                pad.Connect();
                Apply(0);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        static short Axis(int mask, int negative, int positive)
        {
            return (short)((((mask >> positive) & 1) - ((mask >> negative) & 1)) * 32767);
        }

        public void Apply(int mask)
        {
            if (last == mask)
                return;
            int buttons =
                ((mask & 15) << 12)
                | ((mask & 48) << 4)
                | ((mask & 256) >> 3)
                | ((mask & 512) >> 5)
                | ((mask & 3072) >> 4)
                | ((mask >> 12) & 15);
            pad.SetButtonsFull((ushort)buttons);
            pad.SetSliderValue(Xbox360Slider.LeftTrigger, (byte)((mask & 64) != 0 ? 255 : 0));
            pad.SetSliderValue(Xbox360Slider.RightTrigger, (byte)((mask & 128) != 0 ? 255 : 0));
            pad.SetAxisValue(Xbox360Axis.LeftThumbX, Axis(mask, 18, 19));
            pad.SetAxisValue(Xbox360Axis.LeftThumbY, Axis(mask, 17, 16));
            pad.SetAxisValue(Xbox360Axis.RightThumbX, Axis(mask, 22, 23));
            pad.SetAxisValue(Xbox360Axis.RightThumbY, Axis(mask, 21, 20));
            pad.SubmitReport();
            last = mask;
        }

        public void Dispose()
        {
            if (pad != null)
            {
                try
                {
                    Apply(0);
                }
                catch { }
                try
                {
                    pad.Disconnect();
                }
                catch { }
                pad = null;
            }
            if (client != null)
            {
                try
                {
                    client.Dispose();
                }
                catch { }
                client = null;
            }
        }
    }
}
