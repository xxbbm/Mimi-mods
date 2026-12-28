using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

internal partial class Studio
{
    // The offsets below describe the external 4.11 pack.
    // Keep the section table in the exe and never load assemblies from the pack.
    internal sealed class PackWindow : Stream
    {
        const string FileName = "mmsjdy-mods.pack";
        internal const long SplitAt = 333161614L;
        static readonly Dictionary<string, long> starts = new Dictionary<string, long>();
        static readonly Dictionary<string, long> sizes = new Dictionary<string, long>();
        static readonly string identity;
        static readonly long length;
        internal const long WorkshopOffset = 493299076L;

        static PackWindow()
        {
            identity = "MMSJDY01022B6048E15CEBE6E1FE099B7EB9A0075ED29FC890380AF9540423C1B1620348";
            length = 3102277884L;
            Section("Files", 72, 333161542);
            Section("L4D2.Files", SplitAt, 18148748);
            Section("Starry.Files", 351310362, 103102010);
            Section("Menu.Audio", 454412372, 19697884);
            Section("Menu.Silent", 474110256, 19188820);
            Section("Workshop", WorkshopOffset, length - WorkshopOffset - 24);
        }

        static void Section(string name, long start, long size)
        {
            starts.Add(name, start);
            sizes.Add(name, size);
        }

        // Offsets in the manifest refer to the original USB pack. The optional
        // download starts at SplitAt, so map those offsets to the second file.
        internal static long Origin(Stream stream)
        {
            return stream.Length == length - SplitAt ? SplitAt : 0L;
        }

        internal static bool HasOptional
        {
            get
            {
                string folder = AppDomain.CurrentDomain.BaseDirectory;
                return File.Exists(Path.Combine(folder, FileName))
                    || File.Exists(Path.Combine(folder, "Mimi-4.11-l4d2.pack"));
            }
        }

        internal static FileStream OpenPack(string executable, bool backrooms = false)
        {
            string folder = Path.GetDirectoryName(executable);
            string split = Path.Combine(folder, backrooms ? "Mimi-4.11-backrooms.pack" : "Mimi-4.11-l4d2.pack");
            bool separate = File.Exists(split);
            string path = separate ? split : Path.Combine(folder, FileName);
            long expected = separate ? (backrooms ? SplitAt : length - SplitAt) : length;
            FileStream s = null;
            try
            {
                s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.None);
                if (s.Length != expected)
                    throw new InvalidDataException("资源包不完整。请在原目录重新运行安装器。\n" + path);
                if (separate && !backrooms)
                {
                    // L4D2 is the only section without a copy of the USB header.
                    // Verify its trailer before returning a stream to any reader.
                    using (var tail = new BinaryReader(s, Encoding.UTF8, true))
                    {
                        s.Seek(-24, SeekOrigin.End);
                        if (
                            tail.ReadInt64() != WorkshopOffset
                            || tail.ReadInt64() != length - WorkshopOffset - 24
                            || tail.ReadInt64() != 0x4D4D534A44594C34L
                        )
                            throw new InvalidDataException("求生之路 2 资源版本不匹配。请用安装器重新下载。");
                    }
                    s.Position = 0;
                }
                else
                {
                    using (var header = new BinaryReader(s, Encoding.UTF8, true))
                        if (Encoding.ASCII.GetString(header.ReadBytes(72)) != identity)
                            throw new InvalidDataException("资源包版本不匹配。请使用 4.11 的资源。");
                }
                return s;
            }
            catch (FileNotFoundException e)
            {
                if (s != null)
                    s.Dispose();
                throw new IOException(
                    backrooms
                        ? "未找到后室资源。请打开 Mimi-mods 安装器，选择启动器所在文件夹并开始安装。"
                        : "还没下载求生之路 2 模组。请重新打开安装器，勾选「求生之路 2」，安装到同一文件夹。",
                    e
                );
            }
            catch
            {
                if (s != null)
                    s.Dispose();
                throw;
            }
        }

        internal static Stream Resource(Assembly owner, string key)
        {
            if (!starts.ContainsKey(key))
                return owner.GetManifestResourceStream(key);
            return Open(key);
        }

        internal static Stream Open(string key)
        {
            return new PackWindow(starts[key], sizes[key]);
        }

        private readonly long first,
            count;
        private FileStream source;

        internal PackWindow(long start, long size)
        {
            count = size;
            source = OpenPack(Assembly.GetExecutingAssembly().Location, start < SplitAt);
            first = start - Origin(source);
            try
            {
                source.Position = first;
            }
            catch
            {
                source.Dispose();
                throw;
            }
        }

        public override bool CanRead
        {
            get { return source != null; }
        }
        public override bool CanSeek
        {
            get { return source != null; }
        }
        public override bool CanWrite
        {
            get { return false; }
        }
        public override long Length
        {
            get { return count; }
        }
        public override long Position
        {
            get { return source.Position - first; }
            set { Seek(value, SeekOrigin.Begin); }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target = offset;
            checked
            {
                if (origin == SeekOrigin.Current)
                    target += Position;
                else if (origin == SeekOrigin.End)
                    target += count;
                else if (origin != SeekOrigin.Begin)
                    throw new ArgumentException();
            }
            if (target < 0 || target > count)
                throw new InvalidDataException("模组资源包中的位置无效。");
            source.Position = first + target;
            return target;
        }

        public override int Read(byte[] data, int offset, int size)
        {
            return source.Read(data, offset, (int)Math.Min((long)size, count - Position));
        }

        public override void Flush() { }

        public override void Write(byte[] b, int o, int n)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && source != null)
            {
                source.Dispose();
                source = null;
            }
            base.Dispose(disposing);
        }
    }
}
