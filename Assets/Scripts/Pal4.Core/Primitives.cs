// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Pal4.Core
{
    public static class Gbk
    {
        static char[] _table;
        public static string Decode(byte[] b, int offset, int count)
        {
            if (_table == null)
            {
                byte[] raw = Convert.FromBase64String(GbkTable.Data);
                var t = new char[raw.Length / 2];
                Buffer.BlockCopy(raw, 0, t, 0, raw.Length);
                _table = t;
            }
            var sb = new StringBuilder(count);
            for (int i = offset, end = offset + count; i < end; i++)
            {
                byte h = b[i];
                if (h < 0x80) { sb.Append((char)h); continue; }
                if (h == 0x80) { sb.Append('€'); continue; }
                if (h == 0xff || i + 1 >= end || b[i + 1] < 0x40) { sb.Append('\ufffd'); continue; }
                char c = _table[(h - 0x81) * 192 + b[++i] - 0x40];
                sb.Append(c == '\0' ? '\ufffd' : c);
            }
            return sb.ToString();
        }
        static Dictionary<char, ushort> _reverse;
        public static byte[] Encode(string s)
        {
            Decode(System.Array.Empty<byte>(), 0, 0);
            if (_reverse == null) { var r = new Dictionary<char, ushort>(); for (int i = 0; i < _table.Length; i++) if (_table[i] != 0 && !r.ContainsKey(_table[i])) r[_table[i]] = (ushort)((i / 192 + 0x81) << 8 | i % 192 + 0x40); _reverse = r; }
            var o = new List<byte>(s.Length * 2); foreach (char ch in s) if (ch < 0x80) o.Add((byte)ch); else if (_reverse.TryGetValue(ch, out ushort g)) { o.Add((byte)(g >> 8)); o.Add((byte)g); } else o.Add((byte)'?'); return o.ToArray();
        }
        public static string Decode(byte[] b) => Decode(b, 0, b.Length);
    }

    /// Bounds-checked little-endian reader.
    public sealed class ByteReader
    {
        public readonly byte[] Data; public int Pos; public readonly int End;
        public ByteReader(byte[] data, int pos = 0, int end = -1) { Data = data; Pos = pos; End = end < 0 ? data.Length : end; }
        public int Remaining => End - Pos;
        public void Need(int n) { if (n < 0 || n > End - Pos) throw new InvalidDataException($"truncated data at {Pos}, need {n}"); }
        public byte U8() { Need(1); return Data[Pos++]; }
        public ushort U16() { Need(2); ushort v = (ushort)(Data[Pos] | Data[Pos + 1] << 8); Pos += 2; return v; }
        public uint U32() { Need(4); uint v = U32At(Data, Pos); Pos += 4; return v; }
        public int I32() => (int)U32();
        public ulong U64() { ulong lo = U32(); return lo | (ulong)U32() << 32; }
        public float F32() { Need(4); float v = BitConverter.ToSingle(Data, Pos); Pos += 4; return v; }
        public Vec3 V3() => new Vec3(F32(), F32(), F32());
        public byte[] Bytes(int n) { Need(n); var r = new byte[n]; Buffer.BlockCopy(Data, Pos, r, 0, n); Pos += n; return r; }
        public int Count(int max = 1000000) { uint n = U32(); if (n > max) throw new InvalidDataException($"count {n} exceeds {max} at {Pos - 4}"); return (int)n; }
        /// Length-prefixed text, cut at the first NUL.
        public string Text()
        {
            int n = Count(1 << 20); Need(n); int e = Pos; while (e < Pos + n && Data[e] != 0) e++;
            string s = Gbk.Decode(Data, Pos, e - Pos); Pos += n; return s;
        }
        public static uint U32At(byte[] b, int p) => (uint)(b[p] | b[p + 1] << 8 | b[p + 2] << 16 | b[p + 3] << 24);
    }

    public struct Vec2 { public float X, Y; public Vec2(float x, float y) { X = x; Y = y; } }
    public struct Vec3
    {
        public float X, Y, Z; public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public override string ToString() => $"({X:0.##},{Y:0.##},{Z:0.##})";
    }
    /// Column-major affine matrix, RenderWare convention: rows of the file are the basis vectors.
    public struct Mat
    {
        public Vec3 Right, Up, At, Pos;
        public static readonly Mat Identity = new Mat { Right = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0), At = new Vec3(0, 0, 1) };
        public Vec3 Dir(Vec3 v) => new Vec3(Right.X * v.X + Up.X * v.Y + At.X * v.Z, Right.Y * v.X + Up.Y * v.Y + At.Y * v.Z, Right.Z * v.X + Up.Z * v.Y + At.Z * v.Z);
        public Vec3 Point(Vec3 v) => Dir(v) + Pos;
        public static Mat operator *(Mat parent, Mat local) => new Mat { Right = parent.Dir(local.Right), Up = parent.Dir(local.Up), At = parent.Dir(local.At), Pos = parent.Point(local.Pos) };
    }
}
