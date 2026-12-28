// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unpacks the player's own data package (*.pal4data or an ordinary ZIP of the game folder).

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Pal4.Core
{
    /// A package that cannot be used; the message is for the player.
    public sealed class PackageException : Exception { public PackageException(string m) : base(m) { } }

    /// Reads the directory of a ZIP file, 64-bit sizes included, and unpacks the game data in it. The package itself is only read.
    public sealed class DataPackage
    {
        public sealed class Entry { public string Name; public long Packed, Size, Offset; public uint Crc; public int Method, Flags; public bool Link; public string To; public byte[] Sha; }
        public const string Marker = ".pal4-import"; const int Block = 1 << 20;
        /// Which of the files that the game cannot do without are not in this folder.
        public static List<string> Missing(string folder) { var l = new List<string>(); foreach (string n in Needed) if (!System.IO.File.Exists(Path.Combine(folder, n.Replace('/', Path.DirectorySeparatorChar)))) l.Add(n); return l; }
        static readonly string[] Needed = { "script.cpk", "ui.cpk", "database.cpk", "scenedata.cpk", "palactor.cpk", "palobject.cpk", "PALWorld/Q01.cpk" };
        readonly Func<Stream> _open; public readonly List<Entry> All = new List<Entry>(), Wanted = new List<Entry>(); public bool Listed { get; private set; }
        /// Bytes to unpack and bytes done; Name is the file being written. May be read from any thread.
        public long Total { get; private set; } long _done; public long Done => Interlocked.Read(ref _done); public volatile string Name = ""; public volatile bool Cancel;

        public DataPackage(Func<Stream> open) { _open = open; using (Stream s = open()) { Directory(s); Choose(s); } }
        /// A path, or OpenFile.Prefix and the number of a file that is open already.
        public static DataPackage File(string path) => path.StartsWith(OpenFile.Prefix, StringComparison.Ordinal) && int.TryParse(path.Substring(OpenFile.Prefix.Length), out int fd) ? new DataPackage(() => new BufferedStream(new OpenFile(fd), 1 << 16)) : new DataPackage(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16));

        // ---- the directory at the end of the file
        static byte[] Take(Stream s, long at, int n) { s.Position = at; var b = new byte[n]; Fill(s, b, n); return b; }
        static void Fill(Stream s, byte[] b, int n) { for (int i = 0; i < n;) { int k = s.Read(b, i, n - i); if (k <= 0) throw new PackageException("数据包不完整：文件提前结束了。"); i += k; } }
        static ushort U2(byte[] b, int i) => (ushort)(b[i] | b[i + 1] << 8); static uint U4(byte[] b, int i) => (uint)(b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24); static long U8(byte[] b, int i) => (long)(U4(b, i) | (ulong)U4(b, i + 4) << 32);
        void Directory(Stream s)
        {
            long size = s.Length; int tail = (int)Math.Min(size, 65557); if (tail < 22) throw new PackageException("这个文件不是数据包。"); byte[] t = Take(s, size - tail, tail); int e = -1; for (int i = tail - 22; i >= 0; i--) if (U4(t, i) == 0x06054b50 && i + 22 + U2(t, i + 20) <= tail) { e = i; break; }
            if (e < 0) throw new PackageException("这个文件不是数据包，或者没有复制完整。"); long count = U2(t, e + 10), length = U4(t, e + 12), start = U4(t, e + 16);
            if (count == 0xffff || length == 0xffffffff || start == 0xffffffff)
            {
                long at = size - tail + e - 20; if (at < 0) throw new PackageException("数据包的目录坏了。"); byte[] l = Take(s, at, 20); if (U4(l, 0) != 0x07064b50) throw new PackageException("数据包的目录坏了。"); byte[] z = Take(s, U8(l, 8), 56); if (U4(z, 0) != 0x06064b50) throw new PackageException("数据包的目录坏了。"); count = U8(z, 32); length = U8(z, 40); start = U8(z, 48);
            }
            if (start < 0 || length < 0 || start + length > size || length > 256 << 20 || count > 1000000) throw new PackageException("数据包的目录坏了。"); byte[] d = Take(s, start, (int)length); int p = 0;
            for (long i = 0; i < count; i++)
            {
                if (p + 46 > d.Length || U4(d, p) != 0x02014b50) throw new PackageException("数据包的目录坏了。"); int n = U2(d, p + 28), x = U2(d, p + 30), c = U2(d, p + 32); if (p + 46 + n + x + c > d.Length) throw new PackageException("数据包的目录坏了。");
                var a = new Entry { Flags = U2(d, p + 8), Method = U2(d, p + 10), Crc = U4(d, p + 16), Packed = U4(d, p + 20), Size = U4(d, p + 24), Offset = U4(d, p + 42) }; var raw = new byte[n]; Array.Copy(d, p + 46, raw, 0, n); a.Name = ((a.Flags & 0x800) != 0 ? Encoding.UTF8.GetString(raw) : Gbk.Decode(raw)).Replace('\\', '/'); a.Link = d[p + 5] == 3 && (U4(d, p + 38) >> 28) == 10;
                for (int q = p + 46 + n, end = q + x; q + 4 <= end;) { int id = U2(d, q), m = U2(d, q + 2), v = q + 4; if (id == 1) { int stop = Math.Min(end, v + m); if (a.Size == 0xffffffff && v + 8 <= stop) { a.Size = U8(d, v); v += 8; } if (a.Packed == 0xffffffff && v + 8 <= stop) { a.Packed = U8(d, v); v += 8; } if (a.Offset == 0xffffffff && v + 8 <= stop) a.Offset = U8(d, v); } q += 4 + m; }
                p += 46 + n + x + c; if (a.Name.EndsWith("/", StringComparison.Ordinal)) continue; if (a.Size < 0 || a.Packed < 0 || a.Offset < 0 || a.Offset + a.Packed > size) throw new PackageException("数据包的目录坏了：" + a.Name); All.Add(a);
            }
        }
        /// Finds the folder with script.cpk; what lies in it and the optional sharper interface pictures are wanted.
        void Choose(Stream s)
        {
            Entry script = All.Where(a => a.Name.Equals("script.cpk", StringComparison.OrdinalIgnoreCase) || a.Name.EndsWith("/script.cpk", StringComparison.OrdinalIgnoreCase)).OrderBy(a => a.Name.Length).FirstOrDefault(); if (script == null) throw new PackageException("这不是《仙剑奇侠传四》的数据包：里面没有 script.cpk。");
            string root = script.Name.Substring(0, script.Name.Length - "script.cpk".Length), up = root.TrimEnd('/'); up = up.Substring(0, up.LastIndexOf('/') + 1); string mods = up + "mods/"; var had = new HashSet<string>(StringComparer.OrdinalIgnoreCase); Total = 0;
            foreach (Entry a in All)
            {
                if (a.Name.StartsWith(mods, StringComparison.OrdinalIgnoreCase) && Picture(a.Name.Substring(up.Length))) a.To = a.Name.Substring(up.Length); else if (a.Name.StartsWith(root, StringComparison.OrdinalIgnoreCase) && !(root.Length == 0 && a.Name == "manifest.tsv")) a.To = "gamedata/" + a.Name.Substring(root.Length); else continue;
                if (!Safe(a.To)) throw new PackageException("数据包里有不允许的文件名：" + a.Name); if (a.Link) throw new PackageException("数据包里有链接文件，不能导入：" + a.Name); if ((a.Flags & 1) != 0) throw new PackageException("数据包有密码，不能导入。"); if (a.Method != 0 && a.Method != 8) throw new PackageException("数据包用了不支持的压缩方法，请用普通 ZIP：" + a.Name); if (a.Method == 0 && a.Packed != a.Size) throw new PackageException("数据包的目录坏了：" + a.Name); if (!had.Add(a.To)) throw new PackageException("数据包里有重复的文件：" + a.Name); Total += a.Size; Wanted.Add(a);
            }
            string[] missing = Needed.Where(n => !had.Contains("gamedata/" + n)).ToArray(); if (missing.Length > 0) throw new PackageException("数据包缺少文件：" + string.Join("、", missing)); Entry list = All.Find(a => a.Name == up + "manifest.tsv"); if (list != null && list.Size < 64 << 20) Manifest(list, s);
        }
        /// manifest.tsv: size, SHA-256 and path of every file.
        void Manifest(Entry list, Stream s)
        {
            string text; using (var m = new MemoryStream()) { using (Stream d = Data(s, list)) d.CopyTo(m); text = Encoding.UTF8.GetString(m.ToArray()); } string[] lines = text.Split('\n'); if (!lines[0].StartsWith("OPENPAL4-DATA", StringComparison.Ordinal)) return; string up = list.Name.Substring(0, list.Name.Length - "manifest.tsv".Length); var by = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase); foreach (Entry a in Wanted) by[a.Name] = a;
            for (int i = 1; i < lines.Length; i++) { string[] c = lines[i].TrimEnd('\r').Split('\t'); if (c.Length < 3) continue; if (!by.TryGetValue(up + c[2].Replace('\\', '/'), out Entry a)) { if (Listable(c[2])) throw new PackageException("数据包缺少清单里的文件：" + c[2]); continue; } if (!long.TryParse(c[0], out long size) || size != a.Size || c[1].Length != 64) throw new PackageException("数据包和它的清单对不上：" + c[2]); a.Sha = new byte[32]; for (int k = 0; k < 32; k++) a.Sha[k] = Convert.ToByte(c[1].Substring(k * 2, 2), 16); } Listed = true;
        }
        static bool Listable(string p) => p.StartsWith("gamedata/", StringComparison.OrdinalIgnoreCase) || Picture(p);
        /* the sharper interface, under its name and under the one it had before */ static bool Picture(string p) => p.StartsWith("mods/Pal4.Unity.HD/", StringComparison.OrdinalIgnoreCase) || p.StartsWith("mods/openpal4/", StringComparison.OrdinalIgnoreCase);
        internal static bool Safe(string p)
        {
            if (p.Length > 200) return false; foreach (string part in p.Split('/')) { if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)) return false; foreach (char c in part) if (c < 32 || c == 0xfffd || "<>:\"|?*".IndexOf(c) >= 0) return false; string stem = part.Split('.')[0].ToUpperInvariant(); if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" || stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(stem[3])) return false; } return true;
        }

        // ---- unpacking
        sealed class Slice : Stream
        {
            readonly Stream _s; long _left; public Slice(Stream s, long n) { _s = s; _left = n; } public override int Read(byte[] b, int o, int n) { if (_left <= 0) return 0; int k = _s.Read(b, o, (int)Math.Min(n, _left)); _left -= k; return k; }
            public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); } public override void Flush() { } public override long Seek(long o, SeekOrigin w) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
        }
        static Stream Data(Stream s, Entry a) { byte[] h = Take(s, a.Offset, 30); if (U4(h, 0) != 0x04034b50) throw new PackageException("数据包坏了：" + a.Name); s.Position = a.Offset + 30 + U2(h, 26) + U2(h, 28); var l = new Slice(s, a.Packed); return a.Method == 0 ? (Stream)l : new DeflateStream(l, CompressionMode.Decompress); }
        /// Unpacks into a folder that must not exist yet. A folder that is left half done has the marker file in it and is removed.
        public void Extract(string folder, int workers)
        {
            if (System.IO.Directory.Exists(folder) || System.IO.File.Exists(folder)) throw new PackageException("目标文件夹已经存在：" + folder); System.IO.Directory.CreateDirectory(folder); System.IO.File.WriteAllText(Path.Combine(folder, Marker), "unfinished\n"); _done = 0;
            try
            {
                foreach (string d in Wanted.Select(a => Path.GetDirectoryName(Path.Combine(folder, a.To))).Distinct()) System.IO.Directory.CreateDirectory(d); var queue = new Queue<Entry>(Wanted.OrderBy(a => a.Offset)); Exception error = null; var threads = new List<Thread>();
                for (int i = 0; i < Math.Max(1, workers); i++) { var t = new Thread(() => { try { using (Stream s = _open()) using (SHA256 sha = SHA256.Create()) { var b = new byte[Block]; while (error == null && !Cancel) { Entry a; lock (queue) { if (queue.Count == 0) return; a = queue.Dequeue(); } One(s, a, Path.Combine(folder, a.To), sha, b); } } } catch (Exception e) { lock (queue) error = error ?? e; } }) { IsBackground = true, Name = "unpack" }; threads.Add(t); t.Start(); }
                foreach (Thread t in threads) t.Join(); if (error != null) throw error is PackageException || error is IOException ? error : new PackageException("数据包读不出来：" + error.Message); if (Cancel) throw new OperationCanceledException();
            }
            catch { Discard(folder); throw; }
        }
        void One(Stream s, Entry a, string to, SHA256 sha, byte[] b)
        {
            Name = a.To; long n = 0; uint crc = 0xffffffff; bool list = a.Sha != null; if (list) sha.Initialize(); using (Stream d = Data(s, a)) using (var f = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096)) { if (a.Size > 0) f.SetLength(a.Size); for (; ; ) { if (Cancel) return; int k = d.Read(b, 0, b.Length); if (k <= 0) break; n += k; if (n > a.Size) break; if (list) sha.TransformBlock(b, 0, k, null, 0); else crc = Crc(crc, b, k); f.Write(b, 0, k); Interlocked.Add(ref _done, k); } }
            bool ok = n == a.Size; if (list) { sha.TransformFinalBlock(b, 0, 0); ok = ok && sha.Hash.SequenceEqual(a.Sha); } else ok = ok && ~crc == a.Crc; if (!ok) throw new PackageException("数据包里的文件坏了，请重新复制数据包：" + a.Name);
        }
        static readonly uint[] Table = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ c >> 1 : c >> 1; return c; }).ToArray();
        static uint Crc(uint c, byte[] b, int n) { for (int i = 0; i < n; i++) c = Table[(c ^ b[i]) & 255] ^ c >> 8; return c; }
        /// Removes a folder of an unfinished import, and nothing else.
        public static bool Discard(string folder) { try { if (!System.IO.File.Exists(Path.Combine(folder, Marker))) return false; System.IO.Directory.Delete(folder, true); return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        /// Unpacks next to its final place and gives it the final name last, so that a broken import never looks like a finished one. Returns the finished folder; what was there before stays.
        public string Install(string parent, string name, int workers)
        {
            System.IO.Directory.CreateDirectory(parent); string stage = Path.Combine(parent, name + ".importing"); Discard(stage); for (int i = 2; System.IO.Directory.Exists(stage); i++) { stage = Path.Combine(parent, $"{name}.importing{i}"); Discard(stage); }
            long free = Free(parent); if (free >= 0 && free < Total + (200L << 20)) throw new PackageException($"空间不够：需要 {Size(Total + (200L << 20))}，{parent} 只剩 {Size(free)}。"); Extract(stage, workers); string to = Path.Combine(parent, name); for (int i = 2; System.IO.Directory.Exists(to) || System.IO.File.Exists(to); i++) to = Path.Combine(parent, name + "-" + i);
            try { System.IO.Directory.Move(stage, to); } catch { Discard(stage); throw; } System.IO.File.Delete(Path.Combine(to, Marker)); return to;
        }
        internal static long Free(string folder) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace; } catch (Exception e) when (!(e is OutOfMemoryException)) { return -1; } }
        public static string Size(long n) => n >= 1L << 30 ? (n / (double)(1L << 30)).ToString("0.00") + " GB" : (n / (double)(1L << 20)).ToString("0") + " MB";
        /// Packages in the given folder, in the folders above it, and in the folders beside those.
        public static List<string> Around(string folder, int up)
        {
            var l = new List<string>(); void Look(string d) { try { foreach (string f in System.IO.Directory.GetFiles(d, "*.pal4data")) if (!l.Contains(f)) l.Add(f); } catch (Exception e) when (!(e is OutOfMemoryException)) { } }
            for (var d = new DirectoryInfo(folder); d != null && up >= 0; d = d.Parent, up--) { Look(d.FullName); if (d.Parent == null) break; try { foreach (DirectoryInfo c in d.GetDirectories()) Look(c.FullName); } catch (Exception e) when (!(e is OutOfMemoryException)) { } } return l;
        }
    }

    /// Reads a file that the system chooser of Android has opened for the game, through that very descriptor. Opening /proc/self/fd/N instead opens the file anew under the rights of the game itself,
    /// which has none in the shared storage: "access denied" from Android 11 on. Every reader keeps a place of its own, so several threads can share one descriptor; it stays open when a reader is closed.
    public sealed class OpenFile : Stream
    {
        public const string Prefix = "/proc/self/fd/"; const int Interrupted = 4, End = 2;
        [DllImport("libc", EntryPoint = "pread64", SetLastError = true)] static extern IntPtr Read(int fd, ref byte to, UIntPtr n, long at); [DllImport("libc", EntryPoint = "lseek64", SetLastError = true)] static extern long Seek(int fd, long at, int from);
        readonly int _fd; readonly long _length; long _at;
        public OpenFile(int fd) { _fd = fd; _length = Seek(fd, 0, End); if (_length < 0) throw new PackageException("这个位置的文件不能直接读取（例如网盘）。请先把数据包保存到本机的“下载”文件夹，再选择它。"); }
        public override int Read(byte[] b, int o, int n)
        {
            if (n <= 0) return 0; for (; ; ) { long k = Read(_fd, ref b[o], (UIntPtr)(uint)n, _at).ToInt64(); if (k >= 0) { _at += k; return (int)k; } int e = Marshal.GetLastWin32Error(); if (e != Interrupted) throw new IOException($"选中的文件读不出来（错误 {e}）"); }
        }
        public override long Seek(long o, SeekOrigin w) => Position = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? _at + o : _length + o; public override long Position { get => _at; set => _at = value >= 0 ? value : throw new IOException("before the beginning"); }
        public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false; public override long Length => _length; public override void Flush() { } public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
    }

    /// Starts another program on Windows. The class Process does not work in a program that was turned into C++.
    public static class Program
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "ShellExecuteW")] static extern IntPtr ShellExecute(IntPtr owner, string verb, string file, string words, string folder, int show);
        public static bool Start(string file, string folder, string words = null) => ShellExecute(IntPtr.Zero, "open", Path.GetFullPath(file), words, folder, 1).ToInt64() > 32;
        [DllImport("kernel32.dll")] static extern int GetCurrentProcessId(); [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int rights, bool inherit, int id); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        public static int Me => GetCurrentProcessId();
        /// Waits until that program has ended.
        public static bool Gone(int id, int ms) { const int synchronize = 0x100000; IntPtr h = id == 0 ? IntPtr.Zero : OpenProcess(synchronize, false, id); if (h == IntPtr.Zero) return true; try { return WaitForSingleObject(h, (uint)ms) == 0; } finally { CloseHandle(h); } }
    }

    /// The file dialog of Windows. Called on Windows only.
    public static class FileDialog
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct Request { public int Size; public IntPtr Owner, Instance; public string Filter; public IntPtr CustomFilter; public int MaxCustomFilter, FilterIndex; public IntPtr File; public int MaxFile; public IntPtr FileTitle; public int MaxFileTitle; public string Folder, Title; public int Flags; public short FileOffset, FileExtension; public string Extension; public IntPtr Data, Hook; public string Template; public IntPtr Reserved; public int Reserved2, FlagsEx; }
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")] static extern bool GetOpenFileName(ref Request r); [DllImport("comdlg32.dll")] static extern int CommDlgExtendedError(); [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        /// Returns null when the player cancels. Filter: pairs of a name and patterns.
        public static string Open(string title, string folder, string file, params string[] filter)
        {
            const int room = 4096; IntPtr b = Marshal.AllocHGlobal(room * 2); try
            {
                char[] first = ((file ?? "") + "\0").ToCharArray(); Marshal.Copy(first, 0, b, Math.Min(first.Length, room)); var r = new Request { Owner = GetActiveWindow(), Filter = string.Join("\0", filter) + "\0", FilterIndex = 1, File = b, MaxFile = room, Folder = folder, Title = title, Flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008 | 0x00000004 }; r.Size = Marshal.SizeOf(r);
                if (GetOpenFileName(ref r)) return Marshal.PtrToStringUni(b); int e = CommDlgExtendedError(); if (e != 0) throw new IOException($"文件窗口打不开（{e:X}）"); return null;
            }
            finally { Marshal.FreeHGlobal(b); }
        }
    }
}
