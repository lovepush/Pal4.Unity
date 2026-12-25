// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Pal4.Core
{
    /// PAL4 CPK archive: CRC-indexed table (XXTEA protected at both ends), LZO1X or raw members.
    public sealed class CpkArchive : IDisposable
    {
        public struct Entry { public uint Crc, Flags, Parent, Offset, Packed, Size, NameLength, Encryption; public int Codec => (int)(Flags >> 16); public bool IsDir => (Flags & 2) != 0; }
        static readonly uint[] Key = MakeKey(); static readonly uint[] CrcTable = MakeCrc();
        readonly Stream _s; readonly Entry[] _entries; readonly object _lock = new object();
        Dictionary<uint, string> _names;
        public IReadOnlyList<Entry> Entries => _entries;

        public CpkArchive(string path) : this(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16)) { }
        public CpkArchive(Stream s)
        {
            _s = s; byte[] h = At(0, 128);
            if (ByteReader.U32At(h, 0) != 0x1a545352) throw new InvalidDataException("not a CPK archive");
            uint capacity = ByteReader.U32At(h, 16), count = ByteReader.U32At(h, 32);
            if (capacity > 32768 || count > capacity) throw new InvalidDataException("bad CPK table size");
            // The original decrypts the whole zero-filled 1 MiB table buffer, not only the stored part.
            var table = new byte[0x100000]; byte[] stored = At(128, (int)capacity * 32); Buffer.BlockCopy(stored, 0, table, 0, stored.Length);
            Decrypt(table, 0, 4096); Decrypt(table, table.Length - 4096 - 1, 4096);
            var list = new Entry[count];
            for (int i = 0; i < count; i++)
            {
                var r = new ByteReader(table, i * 32);
                uint crc = r.U32(), flags = r.U32(), parent = r.U32(), offset = r.U32(), packed = r.U32(), size = r.U32(), name = r.U32(), enc = r.U32();
                list[i] = new Entry { Crc = crc, Flags = flags, Parent = parent, Offset = offset, Packed = packed, Size = size, NameLength = name, Encryption = enc };
                if (i > 0 && crc < list[i - 1].Crc) throw new InvalidDataException("unsorted CPK table");
            }
            _entries = list;
        }
        public void Dispose() => _s.Dispose();
        byte[] At(long offset, int n)
        {
            var b = new byte[n]; lock (_lock) { _s.Position = offset; int got = 0; while (got < n) { int k = _s.Read(b, got, n - got); if (k <= 0) throw new EndOfStreamException("truncated CPK"); got += k; } }
            return b;
        }
        public static uint Crc(string path)
        {
            byte[] n = Gbk.Encode(path.Replace('/', '\\')); for (int i = 0; i < n.Length; i++) if (n[i] >= 'A' && n[i] <= 'Z') n[i] += 32;
            if (n.Length == 0) return 0;
            uint v = 0; int c = 0; for (; c < 4 && c < n.Length; c++) v |= (uint)n[c] << (24 - c * 8);
            v = ~v; for (; c < n.Length; c++) v = CrcTable[v >> 24] ^ (v << 8 | n[c]); return ~v;
        }
        int Find(string path)
        {
            uint crc = Crc(path); int lo = 0, hi = _entries.Length - 1;
            while (lo <= hi)
            {
                int m = (lo + hi) >> 1; uint c = _entries[m].Crc;
                if (c == crc) return (_entries[m].Flags & 1) != 0 && (_entries[m].Flags & 0x10) == 0 ? m : -1;
                if (c < crc) lo = m + 1; else hi = m - 1;
            }
            return -1;
        }
        public bool Exists(string path) { int i = Find(path); return i >= 0 && !_entries[i].IsDir; }
        public byte[] TryRead(string path) { int i = Find(path); return i < 0 || _entries[i].IsDir ? null : Read(_entries[i]); }
        public byte[] Read(string path) => TryRead(path) ?? throw new FileNotFoundException("missing CPK member: " + path);
        public byte[] Read(Entry e)
        {
            byte[] data;
            if (e.Codec == 1) data = At(e.Offset, (int)e.Size);
            else if (e.Codec == 2) data = Lzo.Decompress(At(e.Offset, (int)e.Packed), (int)e.Size);
            else throw new InvalidDataException("unknown CPK codec " + e.Codec);
            if (e.Encryption != 0) Decrypt(data, 0, data.Length);
            return data;
        }
        /// Full member paths, rebuilt from the name stored behind each payload and the parent CRC.
        public IEnumerable<string> ListFiles()
        {
            if (_names == null)
            {
                var raw = new Dictionary<uint, string>(); var parent = new Dictionary<uint, uint>();
                foreach (Entry e in _entries)
                {
                    if ((e.Flags & 1) == 0 || (e.Flags & 0x10) != 0 || e.NameLength == 0 || e.NameLength >= 324) continue;
                    byte[] n = At((long)e.Offset + e.Packed, (int)e.NameLength); int z = Array.IndexOf(n, (byte)0); raw[e.Crc] = Gbk.Decode(n, 0, z < 0 ? n.Length : z); parent[e.Crc] = e.Parent;
                }
                var full = new Dictionary<uint, string>();
                string Path(uint crc, int depth) { if (full.TryGetValue(crc, out string f)) return f; if (depth > 16 || !raw.TryGetValue(crc, out string n)) return null; uint p = parent[crc]; string d = p == 0 ? null : Path(p, depth + 1); return full[crc] = d == null ? n : d + "\\" + n; }
                foreach (uint c in new List<uint>(raw.Keys)) Path(c, 0); _names = full;
            }
            foreach (Entry e in _entries) if (!e.IsDir && _names.TryGetValue(e.Crc, out string n)) yield return n;
        }
        static uint[] MakeKey() { byte[] k = Encoding.ASCII.GetBytes("Vampire.C.J at Softstar"); var w = new uint[4]; for (int i = 0; i < 4; i++) w[i] = ByteReader.U32At(k, i * 4); return w; }
        static uint[] MakeCrc() { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint v = i << 24; for (int b = 0; b < 8; b++) v = v << 1 ^ ((v & 0x80000000) != 0 ? 0x04c11db7u : 0); t[i] = v; } return t; }
        static void Decrypt(byte[] b, int offset, int length)
        {
            int n = length / 4; if (n < 2) return; var w = new uint[n]; Buffer.BlockCopy(b, offset, w, 0, n * 4);
            uint rounds = 6 + (uint)(52 / n), sum = unchecked(rounds * 0x9e3779b9), y = w[0];
            unchecked
            {
                while (rounds-- != 0)
                {
                    uint e = sum >> 2 & 3; int p = n - 1; uint z;
                    for (; p > 0; p--) { z = w[p - 1]; y = w[p] -= ((z >> 5 ^ y << 2) + (y >> 3 ^ z << 4)) ^ ((sum ^ y) + (Key[(p & 3) ^ e] ^ z)); }
                    z = w[n - 1]; y = w[0] -= ((z >> 5 ^ y << 2) + (y >> 3 ^ z << 4)) ^ ((sum ^ y) + (Key[e] ^ z)); sum -= 0x9e3779b9;
                }
            }
            Buffer.BlockCopy(w, 0, b, offset, n * 4);
        }
    }

    /// Strict LZO1X decoder (state machine follows the public format description).
    public static class Lzo
    {
        public static byte[] Decompress(byte[] src, int size)
        {
            var o = new byte[size]; int ip = 0, op = 0, prev = 0;
            int Next() { if (ip >= src.Length) throw new InvalidDataException("LZO input overrun"); return src[ip++]; }
            int Ext(int v, int mask) { if (v != 0) return v; int b; while ((b = Next()) == 0) mask += 255; return mask + b; }
            void Lit(int n) { if (n > o.Length - op || n > src.Length - ip) throw new InvalidDataException("LZO literal overrun"); Buffer.BlockCopy(src, ip, o, op, n); ip += n; op += n; }
            int t = Next();
            if (t > 17) { prev = t - 17; Lit(prev); t = Next(); }
            while (true)
            {
                if (t < 16 && prev == 0) { prev = Ext(t, 15) + 3; Lit(prev); t = Next(); }
                int dist, len, tail;
                if (t >= 64) { len = (t >> 5) + 1; dist = 1 + (t >> 2 & 7) + (Next() << 3); tail = t & 3; }
                else if (t >= 16)
                {
                    int mask = t >= 32 ? 31 : 7; len = Ext(t & mask, mask) + 2; int off = Next(); off |= Next() << 8; tail = off & 3; dist = off >> 2;
                    if (t >= 32) dist++;
                    else { dist += (t & 8) << 11; if (dist == 0) { if (op != size) throw new InvalidDataException("LZO size mismatch"); return o; } dist += 0x4000; }
                }
                else { len = prev >= 4 ? 3 : 2; dist = (prev >= 4 ? 2049 : 1) + (t >> 2) + (Next() << 2); tail = t & 3; }
                if (dist > op || len > size - op) throw new InvalidDataException("bad LZO match");
                for (int i = 0; i < len; i++, op++) o[op] = o[op - dist];
                prev = tail; Lit(tail); t = Next();
            }
        }
    }
}
