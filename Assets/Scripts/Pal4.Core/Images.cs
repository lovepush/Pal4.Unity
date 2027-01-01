// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.IO;

namespace Pal4.Core
{
    /// How a surface is drawn that wears a picture with soft places. Edges: solid with a soft border. Veil: cloth, beads, clouded stone; one looks through, but not at its own far side. Thin: light, water.
    public enum Cover { Unknown, Solid, Holes, Edges, Veil, Thin }
    /// The alpha of a picture, kept small, to find out what the triangles that wear it show of it: a wall is a solid wall when only a corner of its picture is soft that no wall uses.
    public sealed class AlphaMap
    {
        const int Most = 128; readonly int _w, _h; readonly byte[] _a;
        public AlphaMap(byte[] rgba, int w, int h) { _w = Math.Min(w, Most); _h = Math.Min(h, Most); _a = new byte[_w * _h]; for (int y = 0; y < _h; y++) for (int x = 0; x < _w; x++) _a[y * _w + x] = rgba[((int)((y + 0.5f) * h / _h) * w + (int)((x + 0.5f) * w / _w)) * 4 + 3]; }
        /// Adds what a triangle shows to four sums: nothing, faint, half, solid. V counts from the bottom of the picture.
        public void Add(float[] sums, float area, float u0, float v0, float u1, float v1, float u2, float v2)
        {
            float wide = Math.Max(u0, Math.Max(u1, u2)) - Math.Min(u0, Math.Min(u1, u2)), high = Math.Max(v0, Math.Max(v1, v2)) - Math.Min(v0, Math.Min(v1, v2)), far = Math.Max(wide * _w, high * _h); if (!(area > 0) || !(far < 1e6f)) return; int n = Math.Min(14, 2 + (int)(far / 3)); float part = area * 2 / (n * (n + 1));
            for (int s = 0; s < n; s++) for (int r = 0; r + s < n; r++) { float k = (s + 0.333f) / n, h = (r + 0.333f) / n, o = 1 - k - h, u = u0 * o + u1 * k + u2 * h, v = v0 * o + v1 * k + v2 * h; int x = Math.Min(_w - 1, (int)((u - (float)Math.Floor(u)) * _w)), y = Math.Min(_h - 1, (int)((v - (float)Math.Floor(v)) * _h)); byte a = _a[y * _w + x]; sums[a < 8 ? 0 : a < 128 ? 1 : a < 204 ? 2 : 3] += part; }
        }
        public static Cover Of(float[] sums)
        {
            float seen = sums[1] + sums[2] + sums[3], all = sums[0] + seen; if (!(seen > all * 0.001f)) return Cover.Unknown; float half = sums[2] / seen, solid = sums[3] / seen;
            if (solid >= 0.97f) return sums[0] > all * 0.005f ? Cover.Holes : Cover.Solid; if (solid >= 0.2f && solid >= half && solid + half >= 0.5f) return Cover.Edges; return solid + half >= 0.75f ? Cover.Veil : Cover.Thin;
        }
    }
    /// 32-bit image, bottom row first (Unity's texture order).
    public sealed class Image
    {
        public int Width, Height; public byte[] Rgba;
        /// 0 opaque, 1 nearly binary alpha (cut out), 2 real translucency.
        public static int AlphaKind(byte[] rgba)
        {
            int low = 0, mid = 0, n = rgba.Length / 4; for (int i = 3; i < rgba.Length; i += 4) { byte a = rgba[i]; if (a < 40) low++; else if (a < 215) mid++; }
            if (low + mid <= n / 2000) return 0; return mid * 5 < n && low > 0 ? 1 : 2;
        }
        /// DDS or TGA. Null when the data is another format (PNG goes through the engine).
        public static Image Decode(byte[] b)
        {
            if (b.Length > 128 && b[0] == 'D' && b[1] == 'D' && b[2] == 'S' && b[3] == ' ') return Dds(b);
            if (b.Length > 18 && b[1] == 0 && (b[2] == 2 || b[2] == 10) && (b[16] == 24 || b[16] == 32)) return Tga(b);
            return null;
        }
        static Image Dds(byte[] b)
        {
            int h = (int)ByteReader.U32At(b, 12), w = (int)ByteReader.U32At(b, 16); uint pf = ByteReader.U32At(b, 80), cc = ByteReader.U32At(b, 84); if (w < 1 || h < 1 || w > 8192 || h > 8192) throw new InvalidDataException("DDS size");
            var o = new Image { Width = w, Height = h, Rgba = new byte[w * h * 4] };
            if ((pf & 4) != 0)
            {
                int kind = cc == 0x31545844 ? 1 : cc == 0x32545844 || cc == 0x33545844 ? 3 : cc == 0x34545844 || cc == 0x35545844 ? 5 : throw new InvalidDataException($"DDS code {cc:x}");
                int size = kind == 1 ? 8 : 16, p = 128; var c = new byte[16]; var al = new byte[8]; if (b.Length - 128 < (w + 3) / 4 * ((h + 3) / 4) * size) throw new InvalidDataException("DDS truncated");
                for (int by = 0; by < h; by += 4) for (int bx = 0; bx < w; bx += 4, p += size)
                {
                    int q = kind == 1 ? p : p + 8; int c0 = b[q] | b[q + 1] << 8, c1 = b[q + 2] | b[q + 3] << 8; Expand(c0, c, 0); Expand(c1, c, 4); bool four = kind != 1 || c0 > c1;
                    for (int k = 0; k < 3; k++) { c[8 + k] = (byte)(four ? (2 * c[k] + c[4 + k]) / 3 : (c[k] + c[4 + k]) / 2); c[12 + k] = (byte)(four ? (c[k] + 2 * c[4 + k]) / 3 : 0); } c[11] = 255; c[15] = (byte)(four ? 255 : 0);
                    uint bits = ByteReader.U32At(b, q + 4); ulong ab = 0;
                    if (kind == 5) { int a0 = al[0] = b[p], a1 = al[1] = b[p + 1]; for (int i = 1; i < 7; i++) al[i + 1] = (byte)(a0 > a1 ? ((7 - i) * a0 + i * a1) / 7 : i < 5 ? ((5 - i) * a0 + i * a1) / 5 : i == 5 ? 0 : 255); for (int i = 0; i < 6; i++) ab |= (ulong)b[p + 2 + i] << (8 * i); }
                    else if (kind == 3) for (int i = 0; i < 8; i++) ab |= (ulong)b[p + i] << (8 * i);
                    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                    {
                        int i = y * 4 + x; if (bx + x >= w || by + y >= h) continue; int s = (int)(bits >> (2 * i) & 3) * 4, d = ((h - 1 - by - y) * w + bx + x) * 4;
                        o.Rgba[d] = c[s]; o.Rgba[d + 1] = c[s + 1]; o.Rgba[d + 2] = c[s + 2]; o.Rgba[d + 3] = kind == 1 ? c[s + 3] : kind == 5 ? al[(int)(ab >> (3 * i) & 7)] : (byte)((int)(ab >> (4 * i) & 15) * 17);
                    }
                }
                return o;
            }
            int bpp = (int)ByteReader.U32At(b, 88) / 8; var mask = new uint[4]; for (int i = 0; i < 4; i++) mask[i] = ByteReader.U32At(b, 92 + 4 * i); if ((pf & 1) == 0) mask[3] = 0; if (bpp < 1 || bpp > 4 || b.Length - 128 < (long)w * h * bpp) throw new InvalidDataException("DDS pixel format");
            if ((pf & 0x20000) != 0) mask[1] = mask[2] = mask[0];
            for (int y = 0, p = 128; y < h; y++) for (int x = 0; x < w; x++, p += bpp)
            {
                uint v = 0; for (int i = 0; i < bpp; i++) v |= (uint)b[p + i] << (8 * i); int d = ((h - 1 - y) * w + x) * 4;
                for (int i = 0; i < 4; i++) { uint m = mask[i]; if (m == 0) { o.Rgba[d + i] = (byte)(i == 3 ? 255 : 0); continue; } int s = 0; while ((m >> s & 1) == 0) s++; o.Rgba[d + i] = (byte)((ulong)((v & m) >> s) * 255 / (m >> s)); }
            }
            return o;
        }
        static void Expand(int c, byte[] o, int at) { int r = c >> 11, g = c >> 5 & 63, b = c & 31; o[at] = (byte)(r << 3 | r >> 2); o[at + 1] = (byte)(g << 2 | g >> 4); o[at + 2] = (byte)(b << 3 | b >> 2); o[at + 3] = 255; }
        static Image Tga(byte[] b)
        {
            int w = b[12] | b[13] << 8, h = b[14] | b[15] << 8, n = b[16] / 8, p = 18 + b[0]; bool top = (b[17] & 0x20) != 0; var o = new Image { Width = w, Height = h, Rgba = new byte[w * h * 4] }; int run = 0; bool rle = false;
            for (int i = 0; i < w * h; i++)
            {
                if (b[2] == 10) { if (run == 0) { int c = b[p++]; rle = c > 127; run = (c & 127) + 1; } }
                int y = i / w, d = ((top ? h - 1 - y : y) * w + i % w) * 4; o.Rgba[d] = b[p + 2]; o.Rgba[d + 1] = b[p + 1]; o.Rgba[d + 2] = b[p]; o.Rgba[d + 3] = n == 4 ? b[p + 3] : (byte)255;
                if (b[2] != 10) p += n; else if (--run == 0 || !rle) p += n;
            }
            return o;
        }
    }
    /// Named moments of an actor action (.amf) and what belongs to them (.amd): ATK is the blow, ef1 starts an effect at a
    /// marked point of the body and efs1 ends it, wphide and wpshow put the weapon away and take it out again, hold waits.
    public sealed class ActionEvent { public string Name = ""; public float Time; }
    public static class ActionEvents
    {
        const int Record = 332;
        public static System.Collections.Generic.List<ActionEvent> Read(byte[] b)
        {
            var l = new System.Collections.Generic.List<ActionEvent>(); if (b == null || b.Length < 68) return l; int n = (int)ByteReader.U32At(b, 64);
            for (int i = 0, p = 68; i < n && p + Record <= b.Length; i++, p += Record) { int e = p + 128; while (e < p + 192 && b[e] != 0) e++; float t = BitConverter.ToSingle(b, p + 192); if (e > p + 128 && t >= 0 && t < 600) l.Add(new ActionEvent { Name = Gbk.Decode(b, p + 128, e - p - 128).Trim().ToLowerInvariant(), Time = t }); }
            l.Sort((x, y) => x.Time.CompareTo(y.Time)); return l;
        }
        public static float HoldTime(byte[] b) { foreach (ActionEvent e in Read(b)) if (e.Name == "hold") return e.Time; return -1; }
        /// Event name, then key and value ("ef" and "bind").
        public static System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>> Details(byte[] b)
        {
            var all = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase); if (b == null || b.Length < 8) return all; var q = new ByteReader(b); if (q.I32() != 20070323) return all;
            int n = q.I32(); for (int i = 0; i < n && i < 64; i++) { string name = q.Text(); int k = q.I32(); var d = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); for (int j = 0; j < k && j < 64; j++) { string key = q.Text(); d[key] = q.Text(); } all[name.Trim()] = d; } return all;
        }
    }
}
