// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Pointer pictures of the original: .cur (one picture) and .ani (pictures one after the other).

using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    /// One picture of a pointer, bottom row first, and how long it is shown.
    public sealed class CursorPicture { public int Width, Height, HotX, HotY; public byte[] Rgba; public float Seconds; }

    public static class CursorFile
    {
        public static List<CursorPicture> Read(byte[] b)
        {
            var l = new List<CursorPicture>(); if (b == null || b.Length < 22) throw new InvalidDataException("pointer file too short");
            if (!Is(b, 0, "RIFF")) { l.Add(Picture(b, 0, b.Length)); return l; }
            if (!Is(b, 8, "ACON")) throw new InvalidDataException("not a pointer animation"); var shots = new List<CursorPicture>(); int steps = 0, jiffies = 10; int[] rates = null, order = null; int end = Math.Min(b.Length, 8 + Int(b, 4));
            for (int p = 12; p + 8 <= end;)
            {
                int size = Int(b, p + 4), at = p + 8; if (size < 0 || at + (long)size > b.Length) throw new InvalidDataException("pointer animation cut off");
                if (Is(b, p, "anih") && size >= 36) { steps = Int(b, at + 8); jiffies = Int(b, at + 28); } else if (Is(b, p, "rate")) rates = Ints(b, at, size); else if (Is(b, p, "seq ")) order = Ints(b, at, size);
                else if (Is(b, p, "LIST") && size >= 4 && Is(b, at, "fram")) for (int q = at + 4; q + 8 <= at + size;) { int n = Int(b, q + 4); if (n < 0 || q + 8 + (long)n > at + size) throw new InvalidDataException("pointer picture cut off"); if (Is(b, q, "icon")) shots.Add(Picture(b, q + 8, n)); q += 8 + n + (n & 1); }
                p = at + size + (size & 1);
            }
            if (shots.Count == 0) throw new InvalidDataException("pointer animation without pictures"); if (steps <= 0 || steps > 256) steps = order?.Length ?? shots.Count;
            for (int i = 0; i < steps; i++) { int k = order != null && i < order.Length ? order[i] : i % shots.Count; if (k < 0 || k >= shots.Count) throw new InvalidDataException("pointer picture " + k); CursorPicture s = shots[k]; int j = rates != null && i < rates.Length ? rates[i] : jiffies; l.Add(new CursorPicture { Width = s.Width, Height = s.Height, HotX = s.HotX, HotY = s.HotY, Rgba = s.Rgba, Seconds = Math.Max(1, j) / 60f }); }
            return l;
        }
        static bool Is(byte[] b, int p, string s) { if (p + s.Length > b.Length) return false; for (int i = 0; i < s.Length; i++) if (b[p + i] != s[i]) return false; return true; }
        static int Int(byte[] b, int p) => (int)ByteReader.U32At(b, p); static int Short(byte[] b, int p) => b[p] | b[p + 1] << 8;
        static int[] Ints(byte[] b, int p, int size) { var r = new int[size / 4]; for (int i = 0; i < r.Length; i++) r[i] = Int(b, p + i * 4); return r; }
        /// The largest picture with full colours in a file of the icon family.
        static CursorPicture Picture(byte[] b, int o, int length)
        {
            if (length < 22 || Short(b, o) != 0 || Short(b, o + 2) != 1 && Short(b, o + 2) != 2) throw new InvalidDataException("not a pointer"); int best = -1, score = -1; for (int i = 0, n = Short(b, o + 4); i < n && 6 + (i + 1) * 16 <= length; i++) { int e = o + 6 + i * 16, at = Int(b, e + 12); if (at < 0 || at + 40 > length) continue; int s = Math.Abs(Int(b, o + at + 4)) * 100 + Short(b, o + at + 14); if (s > score) { score = s; best = e; } } if (best < 0) throw new InvalidDataException("pointer without picture");
            int d = o + Int(b, best + 12), w = Int(b, d + 4), h = Int(b, d + 8) / 2, bits = Short(b, d + 14); if (w < 1 || h < 1 || w > 256 || h > 256 || bits != 32 && bits != 24 || Int(b, d + 16) != 0) throw new InvalidDataException($"pointer picture {w}x{h}, {bits} bits"); int row = (w * bits / 8 + 3) & ~3, mask = (w / 8 + (w % 8 > 0 ? 1 : 0) + 3) & ~3, c = d + Int(b, d), m = c + row * h; bool masked = m + mask * h <= o + length; if (m > o + length) throw new InvalidDataException("pointer picture cut off");
            var r = new byte[w * h * 4]; bool alpha = false; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int s = c + y * row + x * bits / 8, t = (y * w + x) * 4; r[t] = b[s + 2]; r[t + 1] = b[s + 1]; r[t + 2] = b[s]; r[t + 3] = bits == 32 ? b[s + 3] : (byte)0; alpha |= r[t + 3] != 0; }
            if (!alpha) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) r[(y * w + x) * 4 + 3] = (byte)(masked && (b[m + y * mask + x / 8] >> (7 - x % 8) & 1) != 0 ? 0 : 255);
            return new CursorPicture { Width = w, Height = h, HotX = Short(b, o + 2) == 2 ? Short(b, best + 4) : 0, HotY = Short(b, o + 2) == 2 ? Short(b, best + 6) : 0, Rgba = r };
        }
    }
}
