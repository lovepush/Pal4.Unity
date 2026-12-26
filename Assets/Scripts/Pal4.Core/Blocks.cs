// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;

namespace Pal4.Core
{
    /// A picture as graphics cards keep it (BC1 or BC3) with all its smaller copies, bottom row first. The blocks of a DDS file are taken as they are, only turned over; the smaller copies are made here. Any thread may do it.
    public sealed class Blocks
    {
        public int Width, Height, Levels; /* BC3, else BC1 */ public bool Alpha; public byte[] Data;
        /// Null when the file is none of this kind; the picture is the same file, decoded.
        public static Blocks From(byte[] b, Image im)
        {
            if (im == null || b == null || b.Length < 136 || b[0] != 'D' || b[1] != 'D' || b[2] != 'S' || (ByteReader.U32At(b, 80) & 4) == 0) return null; int w = im.Width, h = im.Height; if ((w & 3) != 0 || (h & 3) != 0) return null; uint cc = ByteReader.U32At(b, 84); int kind = cc == 0x31545844 ? 1 : cc == 0x32545844 || cc == 0x33545844 ? 3 : cc == 0x34545844 || cc == 0x35545844 ? 5 : 0; if (kind == 0) return null;
            bool alpha = false; for (int i = 3; i < im.Rgba.Length && !alpha; i += 4) alpha = im.Rgba[i] != 255; int size = alpha ? 16 : 8, levels = 1, all = 0; for (int m = Math.Max(w, h); m > 1; m >>= 1) levels++; for (int l = 0; l < levels; l++) all += Wide(w >> l) * Wide(h >> l) * size;
            var o = new Blocks { Width = w, Height = h, Levels = levels, Alpha = alpha, Data = new byte[all] }; int bw = w / 4, bh = h / 4, from = kind == 1 ? 8 : 16;
            for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++)
            {
                int s = 128 + (y * bw + x) * from, d = ((bh - 1 - y) * bw + x) * size, sc = kind == 1 ? s : s + 8, dc = alpha ? d + 8 : d; bool four = kind != 1 || (b[sc] | b[sc + 1] << 8) > (b[sc + 2] | b[sc + 3] << 8);
                if (alpha && !four) Colour(im.Rgba, w, h, x * 4, (bh - 1 - y) * 4, o.Data, dc); else if (!alpha && kind != 1 && (b[sc] | b[sc + 1] << 8) <= (b[sc + 2] | b[sc + 3] << 8)) Colour(im.Rgba, w, h, x * 4, (bh - 1 - y) * 4, o.Data, dc); else { for (int i = 0; i < 4; i++) { o.Data[dc + i] = b[sc + i]; o.Data[dc + 4 + i] = b[sc + 7 - i]; } }
                if (!alpha) continue; if (kind != 5) { Clear(im.Rgba, w, h, x * 4, (bh - 1 - y) * 4, o.Data, d); continue; }
                o.Data[d] = b[s]; o.Data[d + 1] = b[s + 1]; ulong q = 0, r = 0; for (int i = 0; i < 6; i++) q |= (ulong)b[s + 2 + i] << 8 * i; for (int i = 0; i < 4; i++) r |= (q >> 12 * i & 0xfff) << 12 * (3 - i); for (int i = 0; i < 6; i++) o.Data[d + 2 + i] = (byte)(r >> 8 * i);
            }
            byte[] c = im.Rgba; int at = bw * bh * size, cw = w, ch = h; for (int l = 1; l < levels; l++)
            {
                int nw = Math.Max(1, cw >> 1), nh = Math.Max(1, ch >> 1); c = Half(c, cw, ch, nw, nh); cw = nw; ch = nh; int ww = Wide(cw), hh = Wide(ch); byte[] p = c;
                for (int y = 0; y < hh; y++) for (int x = 0; x < ww; x++) { int d = at + (y * ww + x) * size; if (alpha) Clear(p, cw, ch, x * 4, y * 4, o.Data, d); Colour(p, cw, ch, x * 4, y * 4, o.Data, alpha ? d + 8 : d); } at += ww * hh * size;
            }
            return o;
        }
        static int Wide(int n) => (Math.Max(1, n) + 3) / 4;
        static byte[] Half(byte[] c, int w, int h, int nw, int nh)
        {
            var o = new byte[nw * nh * 4]; int dx = w > 1 ? 4 : 0, dy = h > 1 ? w * 4 : 0; for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) { int s = (Math.Min(y * 2, h - 1) * w + Math.Min(x * 2, w - 1)) * 4, d = (y * nw + x) * 4; for (int k = 0; k < 4; k++) o[d + k] = (byte)(c[s + k] + c[s + dx + k] + c[s + dy + k] + c[s + dx + dy + k] + 2 >> 2); } return o;
        }
        static int At(int w, int h, int x, int y) => (Math.Min(y, h - 1) * w + Math.Min(x, w - 1)) * 4;
        /// Eight steps between the least and the most.
        static void Clear(byte[] c, int w, int h, int x, int y, byte[] o, int d)
        {
            int min = 255, max = 0; for (int i = 0; i < 16; i++) { int a = c[At(w, h, x + (i & 3), y + (i >> 2)) + 3]; if (a < min) min = a; if (a > max) max = a; } o[d] = (byte)max; o[d + 1] = (byte)min; ulong q = 0;
            if (max > min) for (int i = 0; i < 16; i++) { int a = c[At(w, h, x + (i & 3), y + (i >> 2)) + 3], n = ((max - a) * 14 + (max - min)) / (2 * (max - min)); /* 0 the most ... 7 the least */ q |= (ulong)(n == 0 ? 0 : n == 7 ? 1 : n + 1) << 3 * i; } for (int i = 0; i < 6; i++) o[d + 2 + i] = (byte)(q >> 8 * i);
        }
        /// Two colours along the way in which the sixteen differ most, and two between them.
        static void Colour(byte[] c, int w, int h, int x, int y, byte[] o, int d)
        {
            Span<int> p = stackalloc int[48]; /* a hole is black in the original: it must not darken its rim */ int holes = 0, tr = 0, tg = 0, tb = 0, tn = 0; for (int i = 0; i < 16; i++) { int s = At(w, h, x + (i & 3), y + (i >> 2)); if (c[s + 3] == 0 && c[s] + c[s + 1] + c[s + 2] == 0) holes |= 1 << i; else { tr += c[s]; tg += c[s + 1]; tb += c[s + 2]; tn++; } } if (tn > 0) { tr /= tn; tg /= tn; tb /= tn; }
            int r0 = 255, g0 = 255, b0 = 255, r1 = 0, g1 = 0, b1 = 0, mr = 0, mg = 0, mb = 0; for (int i = 0; i < 16; i++) { int s = At(w, h, x + (i & 3), y + (i >> 2)), r = c[s], g = c[s + 1], b = c[s + 2]; if ((holes >> i & 1) != 0) { r = tr; g = tg; b = tb; } p[i * 3] = r; p[i * 3 + 1] = g; p[i * 3 + 2] = b; mr += r; mg += g; mb += b; if (r < r0) r0 = r; if (r > r1) r1 = r; if (g < g0) g0 = g; if (g > g1) g1 = g; if (b < b0) b0 = b; if (b > b1) b1 = b; }
            int e0, e1; if (r1 - r0 + g1 - g0 + b1 - b0 < 4) { e0 = To(mr / 16, mg / 16, mb / 16); e1 = e0; }
            else
            {
                long rr = 0, gg = 0, bb = 0, rg = 0, rb = 0, gb = 0; for (int i = 0; i < 16; i++) { int r = p[i * 3] * 16 - mr, g = p[i * 3 + 1] * 16 - mg, b = p[i * 3 + 2] * 16 - mb; rr += r * r; gg += g * g; bb += b * b; rg += r * g; rb += r * b; gb += g * b; }
                float vr = r1 - r0, vg = g1 - g0, vb = b1 - b0; if (gg >= rr && gg >= bb) { if (rg < 0) vr = -vr; if (gb < 0) vb = -vb; } else if (rr >= bb) { if (rg < 0) vg = -vg; if (rb < 0) vb = -vb; } else { if (rb < 0) vr = -vr; if (gb < 0) vg = -vg; }
                for (int k = 0; k < 3; k++) { float a = vr * rr + vg * rg + vb * rb, e = vr * rg + vg * gg + vb * gb, f = vr * rb + vg * gb + vb * bb, m = Math.Max(Math.Abs(a), Math.Max(Math.Abs(e), Math.Abs(f))); if (m < 1e-6f) break; vr = a / m; vg = e / m; vb = f / m; }
                float lo = float.MaxValue, hi = float.MinValue; int il = 0, ih = 0; for (int i = 0; i < 16; i++) { float t = p[i * 3] * vr + p[i * 3 + 1] * vg + p[i * 3 + 2] * vb; if (t < lo) { lo = t; il = i; } if (t > hi) { hi = t; ih = i; } } e0 = To(p[ih * 3], p[ih * 3 + 1], p[ih * 3 + 2]); e1 = To(p[il * 3], p[il * 3 + 1], p[il * 3 + 2]);
            }
            if (e0 < e1) (e0, e1) = (e1, e0); uint bits = 0; if (e0 == e1) { /* one colour: both ends would mean three steps and a hole */ if (e0 > 0) e1 = e0 - 1; else { e0 = 1; bits = 0x55555555; } }
            else { Span<int> q = stackalloc int[12]; Open(e0, q, 0); Open(e1, q, 3); for (int k = 0; k < 3; k++) { q[6 + k] = (2 * q[k] + q[3 + k]) / 3; q[9 + k] = (q[k] + 2 * q[3 + k]) / 3; } for (int i = 0; i < 16; i++) { int best = 0, least = int.MaxValue; for (int k = 0; k < 4; k++) { int r = p[i * 3] - q[k * 3], g = p[i * 3 + 1] - q[k * 3 + 1], b = p[i * 3 + 2] - q[k * 3 + 2], far = r * r + g * g * 2 + b * b; if (far < least) { least = far; best = k; } } bits |= (uint)best << 2 * i; } }
            o[d] = (byte)e0; o[d + 1] = (byte)(e0 >> 8); o[d + 2] = (byte)e1; o[d + 3] = (byte)(e1 >> 8); for (int i = 0; i < 4; i++) o[d + 4 + i] = (byte)(bits >> 8 * i);
        }
        static int To(int r, int g, int b) => (r * 31 + 127) / 255 << 11 | (g * 63 + 127) / 255 << 5 | (b * 31 + 127) / 255;
        static void Open(int c, Span<int> o, int at) { int r = c >> 11, g = c >> 5 & 63, b = c & 31; o[at] = r << 3 | r >> 2; o[at + 1] = g << 2 | g >> 4; o[at + 2] = b << 3 | b >> 2; }
        /// One of the copies as a file, for the tests: decoded it is the picture, upside down.
        public byte[] File(int level)
        {
            int at = 0, size = Alpha ? 16 : 8, w = Width, h = Height; for (int l = 0; l < level; l++) { at += Wide(w) * Wide(h) * size; w = Math.Max(1, w >> 1); h = Math.Max(1, h >> 1); } var f = new byte[128 + Wide(w) * Wide(h) * size]; f[0] = (byte)'D'; f[1] = (byte)'D'; f[2] = (byte)'S'; f[3] = (byte)' '; void U(int p, int v) { for (int i = 0; i < 4; i++) f[p + i] = (byte)(v >> 8 * i); } U(12, h); U(16, w); U(80, 4); U(84, Alpha ? 0x35545844 : 0x31545844); Buffer.BlockCopy(Data, at, f, 128, f.Length - 128); return f;
        }
    }
}
