// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Draws the characters of a TrueType font that lies in the game data. Unity can only use fonts that are installed or built in.

using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    /// One face of a .ttf or .ttc file: which character is which shape, how wide it is, and its picture at a size.
    public sealed class TrueType
    {
        public struct Shape { public int Left, Top, Width, Height; public byte[] Cover; }
        readonly byte[] _b; readonly Dictionary<string, (int at, int length)> _tables = new Dictionary<string, (int, int)>(); readonly int _loca, _glyf, _glyfEnd, _hmtx, _wide, _count, _map; readonly bool _long; public readonly int Units, Ascent, Descent;
        int U1(int i) => _b[i]; int U2(int i) => _b[i] << 8 | _b[i + 1]; int S2(int i) => (short)U2(i); long U4(int i) => (long)U2(i) << 16 | (long)U2(i + 2);
        public TrueType(byte[] data)
        {
            _b = data; int at = 0; try { if (U4(0) == 0x74746366) at = (int)U4(12); int n = U2(at + 4); for (int i = 0; i < n; i++) { int e = at + 12 + 16 * i; string tag = "" + (char)_b[e] + (char)_b[e + 1] + (char)_b[e + 2] + (char)_b[e + 3]; long o = U4(e + 8), l = U4(e + 12); if (o + l <= data.Length) _tables[tag] = ((int)o, (int)l); } } catch (IndexOutOfRangeException) { throw new InvalidDataException("not a TrueType font"); }
            int T(string t) => _tables.TryGetValue(t, out var x) ? x.at : throw new InvalidDataException("font table missing: " + t); int head = T("head"), hhea = T("hhea"); Units = Math.Max(1, U2(head + 18)); _long = S2(head + 50) != 0; Ascent = S2(hhea + 4); Descent = -S2(hhea + 6); _wide = U2(hhea + 34); _count = U2(T("maxp") + 4); _hmtx = T("hmtx"); _loca = T("loca"); _glyf = T("glyf"); _glyfEnd = _glyf + _tables["glyf"].length;
            int cmap = T("cmap"), k = U2(cmap + 2); for (int i = 0; i < k; i++) { int e = cmap + 4 + 8 * i, p = U2(e), q = U2(e + 2), sub = cmap + (int)U4(e + 4); if ((p == 3 && q == 1 || p == 0) && U2(sub) == 4) _map = sub; } if (_map == 0) throw new InvalidDataException("font has no Unicode table");
        }
        public int Glyph(char c)
        {
            int n = U2(_map + 6) / 2, ends = _map + 14, starts = ends + n * 2 + 2, deltas = starts + n * 2, offsets = deltas + n * 2, lo = 0, hi = n - 1; while (lo < hi) { int m = (lo + hi) / 2; if (U2(ends + m * 2) < c) lo = m + 1; else hi = m; }
            int s = U2(starts + lo * 2); if (c < s || c > U2(ends + lo * 2)) return 0; int d = U2(deltas + lo * 2), o = U2(offsets + lo * 2); if (o == 0) return (c + d) & 0xffff; int at = offsets + lo * 2 + o + (c - s) * 2; if (at + 2 > _b.Length) return 0; int g = U2(at); return g == 0 ? 0 : (g + d) & 0xffff;
        }
        public float Advance(int glyph) => U2(_hmtx + 4 * Math.Min(glyph, _wide - 1)) / (float)Units;

        // ---- outlines
        struct P { public float X, Y; public bool On; }
        void Outline(int glyph, float a, float b, float c, float d, float dx, float dy, List<List<P>> to, int depth)
        {
            if (glyph < 0 || glyph >= _count || depth > 6) return; long s = _long ? U4(_loca + 4 * glyph) : 2L * U2(_loca + 2 * glyph), e = _long ? U4(_loca + 4 * glyph + 4) : 2L * U2(_loca + 2 * glyph + 2); int i = _glyf + (int)s; if (e <= s || _glyf + e > _glyfEnd) return; int n = S2(i); i += 10;
            if (n < 0)
            {
                for (int flags = 32; (flags & 32) != 0;)
                {
                    flags = U2(i); int part = U2(i + 2); i += 4; float x, y; if ((flags & 1) != 0) { x = S2(i); y = S2(i + 2); i += 4; } else { x = (sbyte)_b[i]; y = (sbyte)_b[i + 1]; i += 2; } if ((flags & 2) == 0) x = y = 0; float p = 1, q = 0, r = 0, t = 1; float F() { float v = S2(i) / 16384f; i += 2; return v; }
                    if ((flags & 8) != 0) p = t = F(); else if ((flags & 64) != 0) { p = F(); t = F(); } else if ((flags & 128) != 0) { p = F(); q = F(); r = F(); t = F(); } Outline(part, a * p + c * q, b * p + d * q, a * r + c * t, b * r + d * t, a * x + c * y + dx, b * x + d * y + dy, to, depth + 1);
                }
                return;
            }
            var ends = new int[n]; for (int k = 0; k < n; k++) { ends[k] = U2(i); i += 2; } i += 2 + U2(i); int count = n == 0 ? 0 : ends[n - 1] + 1; var f = new byte[count]; for (int k = 0; k < count;) { byte v = _b[i++]; f[k++] = v; if ((v & 8) != 0) for (int r = _b[i++]; r > 0 && k < count; r--) f[k++] = v; }
            var xs = new int[count]; var ys = new int[count]; int w = 0; for (int k = 0; k < count; k++) { if ((f[k] & 2) != 0) { int v = _b[i++]; w += (f[k] & 16) != 0 ? v : -v; } else if ((f[k] & 16) == 0) { w += S2(i); i += 2; } xs[k] = w; } w = 0; for (int k = 0; k < count; k++) { if ((f[k] & 4) != 0) { int v = _b[i++]; w += (f[k] & 32) != 0 ? v : -v; } else if ((f[k] & 32) == 0) { w += S2(i); i += 2; } ys[k] = w; }
            for (int k = 0, first = 0; k < n; first = ends[k] + 1, k++) { var l = new List<P>(); for (int m = first; m <= ends[k] && m < count; m++) l.Add(new P { X = a * xs[m] + c * ys[m] + dx, Y = b * xs[m] + d * ys[m] + dy, On = (f[m] & 1) != 0 }); if (l.Count > 1) to.Add(l); }
        }
        /// The picture of a shape, one byte of cover for each pixel, rows from the top. Left and Top are measured from the pen on the base line; Top upwards.
        public Shape Draw(int glyph, float pixels)
        {
            var l = new List<List<P>>(); float k = pixels / Units; try { Outline(glyph, k, 0, 0, k, 0, 0, l, 0); } catch (IndexOutOfRangeException) { return default; } if (l.Count == 0) return default; float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue; foreach (List<P> c in l) foreach (P p in c) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); }
            int left = (int)Math.Floor(x0), top = (int)Math.Ceiling(y1), w = (int)Math.Ceiling(x1) - left + 2, h = top - (int)Math.Floor(y0) + 1; if (w > 2048 || h > 2048) return default; var a = new float[w * h + 2]; void Line(float ax, float ay, float bx, float by) => Edge(a, w, h, ax - left, top - ay, bx - left, top - by);
            foreach (List<P> c in l)
            {
                int n = c.Count; P Mid(P p, P q) => new P { X = (p.X + q.X) / 2, Y = (p.Y + q.Y) / 2, On = true }; P start = c[0].On ? c[0] : c[n - 1].On ? c[n - 1] : Mid(c[0], c[n - 1]), pen = start; P? bend = null; void Curve(P m, P e) { int steps = Math.Max(2, Math.Min(12, (int)(Math.Sqrt(Math.Abs(pen.X - 2 * m.X + e.X) + Math.Abs(pen.Y - 2 * m.Y + e.Y)) * 2) + 1)); float px = pen.X, py = pen.Y; for (int s = 1; s <= steps; s++) { float t = s / (float)steps, u = 1 - t, qx = u * u * pen.X + 2 * u * t * m.X + t * t * e.X, qy = u * u * pen.Y + 2 * u * t * m.Y + t * t * e.Y; Line(px, py, qx, qy); px = qx; py = qy; } pen = e; }
                for (int i = c[0].On ? 1 : 0; i < n; i++) { P p = c[i]; if (p.On) { if (bend.HasValue) Curve(bend.Value, p); else { Line(pen.X, pen.Y, p.X, p.Y); pen = p; } bend = null; } else { if (bend.HasValue) Curve(bend.Value, Mid(bend.Value, p)); bend = p; } } if (bend.HasValue) Curve(bend.Value, start); else Line(pen.X, pen.Y, start.X, start.Y);
            }
            var o = new byte[w * h]; for (int y = 0; y < h; y++) { float sum = 0; for (int x = 0; x < w; x++) { sum += a[y * w + x]; o[y * w + x] = (byte)(Math.Min(1, Math.Abs(sum)) * 255 + 0.5f); } } return new Shape { Left = left, Top = top, Width = w, Height = h, Cover = o };
        }
        /// Adds the area to the right of an edge: every pixel keeps how much the cover changes there, the sum along a row gives the picture.
        static void Edge(float[] a, int w, int h, float px, float py, float qx, float qy)
        {
            if (py == qy) return; float dir = 1; if (py > qy) { dir = -1; float t = px; px = qx; qx = t; t = py; py = qy; qy = t; } float slope = (qx - px) / (qy - py), x = px;
            for (int y = Math.Max(0, (int)py); y < Math.Min(h, (int)Math.Ceiling(qy)); y++)
            {
                int row = y * w; float dy = Math.Min(y + 1, qy) - Math.Max(y, py), next = x + slope * dy, d = dy * dir, x0 = Math.Min(x, next), x1 = Math.Max(x, next), f0 = (float)Math.Floor(x0), c1 = (float)Math.Ceiling(x1); int i0 = Math.Max(0, (int)f0), i1 = Math.Min(w - 1, (int)c1);
                if (i1 <= i0 + 1) { float m = 0.5f * (x + next) - f0; a[row + i0] += d - d * m; a[row + i0 + 1] += d * m; }
                else
                {
                    float s = 1 / (x1 - x0), g = x0 - f0, a0 = 0.5f * s * (1 - g) * (1 - g), j = x1 - c1 + 1, am = 0.5f * s * j * j; a[row + i0] += d * a0; if (i1 == i0 + 2) a[row + i0 + 1] += d * (1 - a0 - am);
                    else { float b = s * (1.5f - g); a[row + i0 + 1] += d * (b - a0); for (int i = i0 + 2; i < i1 - 1; i++) a[row + i] += d * s; a[row + i1 - 1] += d * (1 - (b + (i1 - i0 - 3) * s) - am); } a[row + i1] += d * am;
                }
                x = next;
            }
        }
    }
}
