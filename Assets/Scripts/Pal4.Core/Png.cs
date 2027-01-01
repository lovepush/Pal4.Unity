// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Reads PNG pictures without Unity, so that it can be done on any thread. Eight bits for each channel; interlaced ones are left to Unity.

using System;
using System.IO;
using System.IO.Compression;

namespace Pal4.Core
{
    public static class Png
    {
        /// Null when it is something else or of a rare kind.
        public static Image Decode(byte[] b)
        {
            if (b == null || b.Length < 45 || b[0] != 137 || b[1] != 80 || b[2] != 78 || b[3] != 71) return null; int U(int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]; int w = U(16), h = U(20), kind = b[25]; if (b[24] != 8 || b[28] != 0 || w <= 0 || h <= 0 || w > 8192 || h > 8192) return null; int n = kind == 0 ? 1 : kind == 2 ? 3 : kind == 3 ? 1 : kind == 4 ? 2 : kind == 6 ? 4 : 0; if (n == 0) return null;
            byte[] colours = null, clear = null; var packed = new MemoryStream(); for (int p = 8; p + 12 <= b.Length;) { int l = U(p); if (l < 0 || p + 12 + (long)l > b.Length) break; string t = "" + (char)b[p + 4] + (char)b[p + 5] + (char)b[p + 6] + (char)b[p + 7]; if (t == "PLTE") { colours = new byte[l]; Buffer.BlockCopy(b, p + 8, colours, 0, l); } else if (t == "tRNS") { clear = new byte[l]; Buffer.BlockCopy(b, p + 8, clear, 0, l); } else if (t == "IDAT") packed.Write(b, p + 8, l); else if (t == "IEND") break; p += 12 + l; } if (packed.Length < 6 || kind == 3 && colours == null) return null;
            int row = w * n; var raw = new byte[(row + 1) * h]; packed.Position = 2; using (var z = new DeflateStream(packed, CompressionMode.Decompress)) { int at = 0, got; while (at < raw.Length && (got = z.Read(raw, at, raw.Length - at)) > 0) at += got; if (at < raw.Length) return null; }
            var o = new Image { Width = w, Height = h, Rgba = new byte[w * h * 4] };
            for (int y = 0; y < h; y++)
            {
                int s = y * (row + 1) + 1, up = s - row - 1, f = raw[s - 1]; for (int x = 0; x < row; x++) { int a = x >= n ? raw[s + x - n] : 0, c = y > 0 ? raw[up + x] : 0, d = x >= n && y > 0 ? raw[up + x - n] : 0, add = 0; if (f == 1) add = a; else if (f == 2) add = c; else if (f == 3) add = (a + c) / 2; else if (f == 4) { int e = a + c - d, i = Math.Abs(e - a), j = Math.Abs(e - c), k = Math.Abs(e - d); add = i <= j && i <= k ? a : j <= k ? c : d; } raw[s + x] = (byte)(raw[s + x] + add); }
                int to = (h - 1 - y) * w * 4; for (int x = 0; x < w; x++, to += 4) { int i = s + x * n; byte r, g, q, a = 255; if (kind == 3) { int c = raw[i]; if (c * 3 + 2 >= colours.Length) return null; r = colours[c * 3]; g = colours[c * 3 + 1]; q = colours[c * 3 + 2]; if (clear != null && c < clear.Length) a = clear[c]; } else if (n < 3) { r = g = q = raw[i]; if (n == 2) a = raw[i + 1]; } else { r = raw[i]; g = raw[i + 1]; q = raw[i + 2]; if (n == 4) a = raw[i + 3]; } o.Rgba[to] = r; o.Rgba[to + 1] = g; o.Rgba[to + 2] = q; o.Rgba[to + 3] = a; }
            }
            return o;
        }
    }
}
