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
            Section("L4D2.Files", 333161614, 18148748);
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

        internal static FileStream OpenPack(string executable)
        {
            string path = Path.Combine(Path.GetDirectoryName(executable), FileName);
            FileStream s = null;
            try
            {
                s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.None);
                if (s.Length != length)
                    throw new InvalidDataException(
                        "资源包不完整或版本不匹配，请重新复制配套的两个文件。\n" + path
                    );
                byte[] bytes = new byte[72];
                int p = 0;
                while (p < bytes.Length)
                {
                    int n = s.Read(bytes, p, bytes.Length - p);
                    if (n == 0)
                        break;
                    p += n;
                }
                if (p != bytes.Length || Encoding.ASCII.GetString(bytes) != identity)
                    throw new InvalidDataException(
                        "资源包与安装器版本不匹配，请把配套的两个文件放在同一目录。\n" + path
                    );
                return s;
            }
            catch (InvalidDataException)
            {
                if (s != null)
                    s.Dispose();
                throw;
            }
            catch (IOException)
            {
                if (s != null)
                    s.Dispose();
                throw new IOException("无法读取模组资源包。请把配套的 mmsjdy-mods.pack 放在启动器旁边。\n" + path);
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
            first = start;
            count = size;
            source = OpenPack(Assembly.GetExecutingAssembly().Location);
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
