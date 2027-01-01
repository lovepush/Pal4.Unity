// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the clothes of the party are made of (Pal4Fabric.hlsl): the relief of what is painted on them, made from the picture in the game of the player; the threads of linen, cotton, twill and satin and the grain of leather; and what a smooth thing sees around it. All of it is worked out here, on other threads: none of it comes as a file.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public static class Fabrics
    {
        /* points of a weave on each side, how many weaves there are, and points of the surroundings */ public const int Side = 256, Layers = 6, Room = 64; /* the slope that 0 and 1 stand for, in the threads and in the relief: as in Pal4Fabric.hlsl */ const float Steep = 2, Slope = 1.5f;
        static readonly int WeaveId = Shader.PropertyToID("_PalWeaves"), RoomId = Shader.PropertyToID("_PalRoom"); static readonly Lazy<(byte[][] weaves, byte[][][] room)> Made = new Lazy<(byte[][], byte[][][])>(() => (Weaves(), Surroundings())); static Texture2DArray _weaves; static Cubemap _room;
        /// Works out what all clothes share. Any thread; only the first call takes time.
        public static void Prepare() { _ = Made.Value; }
        /// Hands it to the shader. Main thread, after Prepare.
        public static void Show()
        {
            if (_weaves != null && _room != null) return; _weaves = new Texture2DArray(Side, Side, Layers, TextureFormat.RGBA32, true, true) { name = "weaves", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; for (int i = 0; i < Layers; i++) _weaves.SetPixelData(Made.Value.weaves[i], 0, i); _weaves.Apply(true, true);
            _room = new Cubemap(Room, TextureFormat.RGBA32, true) { name = "surroundings", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; for (int l = 0; l < Made.Value.room.Length; l++) for (int f = 0; f < 6; f++) _room.SetPixelData(Made.Value.room[l][f], l, (CubemapFace)f); _room.Apply(false, true); Shader.SetGlobalTexture(WeaveId, _weaves); Shader.SetGlobalTexture(RoomId, _room);
        }

        // ---- numbers that look like chance and repeat where the picture does
        static int Mod(int a, int n) { a %= n; return a < 0 ? a + n : a; }
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Chance(int a, int b, int c) { unchecked { uint h = (uint)a * 374761393u + (uint)b * 668265263u + (uint)c * 2246822519u; h = (h ^ h >> 13) * 1274126177u; h = (h ^ h >> 15) * 3266489917u; return ((h ^ h >> 16) & 0xffffff) / 16777215f; } }
        static float Soft(float x, float y, int nx, int ny, int seed) { int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y); float u = x - a, v = y - b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int a0 = Mod(a, nx), a1 = Mod(a + 1, nx), b0 = Mod(b, ny), b1 = Mod(b + 1, ny); return Mathf.Lerp(Mathf.Lerp(Chance(a0, b0, seed), Chance(a1, b0, seed), u), Mathf.Lerp(Chance(a0, b1, seed), Chance(a1, b1, seed), u), v); }

        // ---- threads
        /* linen: thick and uneven; cotton: fine and even; twill: slanting ribs; satin: long threads side by side; the grain of leather; and the small unevenness that all cloth has */
        static byte[][] Weaves() => new[] { Threads(24, 0.75f, (i, j) => (i + j & 1) == 0, 11, 0.30f), Threads(32, 0.35f, (i, j) => (i + j & 1) == 0, 23, 0.26f), Threads(32, 0.3f, (i, j) => (i + j & 3) < 2, 37, 0.28f), Threads(32, 0.25f, (i, j) => (i * 3 + j & 7) != 0, 41, 0.20f), Grain(18, 53), Uneven(5, 67) };
        /// over: whether the long thread i lies over the cross thread j.
        static byte[] Threads(int n, float slub, Func<int, int, bool> over, int seed, float deep)
        {
            var high = new float[Side * Side]; var tone = new float[Side * Side]; int k = n / 4; float Lies(int i, int j) => over(Mod(i, n), Mod(j, n)) ? 1 : -1;
            for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++)
            {
                float u = (x + 0.5f) * n / Side, v = (y + 0.5f) * n / Side, a = Soft(u / 4, v / 4, k, k, seed) - 0.5f, b = Soft(u / 4, v / 4, k, k, seed + 1) - 0.5f; u += slub * a; v += slub * b; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v), wi = Mod(i, n), wj = Mod(j, n);
                float along = Soft(v / 4, 0.5f, k, 1, seed + 100 + wi), across = Soft(u / 4, 0.5f, k, 1, seed + 300 + wj), pu = (u - i - 0.5f) / (0.5f * (1 + slub * 0.5f * (along - 0.5f))), pv = (v - j - 0.5f) / (0.5f * (1 + slub * 0.5f * (across - 0.5f)));
                int j0 = Mathf.FloorToInt(v - 0.5f), i0 = Mathf.FloorToInt(u - 0.5f); float s = Mathf.Lerp(Lies(i, j0), Lies(i, j0 + 1), Smooth(0, 1, v - 0.5f - j0)), t = -Mathf.Lerp(Lies(i0, j), Lies(i0 + 1, j), Smooth(0, 1, u - 0.5f - i0));
                float one = Mathf.Sqrt(Mathf.Max(0, 1 - pu * pu)) * (0.55f + 0.45f * s) * (1 + slub * 0.4f * (along - 0.5f)), two = Mathf.Sqrt(Mathf.Max(0, 1 - pv * pv)) * (0.55f + 0.45f * t) * (1 + slub * 0.4f * (across - 0.5f)); int at = y * Side + x; high[at] = Mathf.Max(one, two);
                /* no two threads took the same of the dye */ tone[at] = one > two ? 0.6f * Chance(wi, 0, seed + 7) + 0.4f * along : 0.6f * Chance(wj, 1, seed + 7) + 0.4f * across;
            }
            return Packed(high, tone, deep * Side / n);
        }
        /// Small cushions with creases between them.
        static byte[] Grain(int n, int seed)
        {
            var high = new float[Side * Side]; var tone = new float[Side * Side]; for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++)
            {
                float u = (x + 0.5f) * n / Side, v = (y + 0.5f) * n / Side, first = 9, second = 9; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v), own = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int wi = Mod(i + a, n), wj = Mod(j + b, n); float du = i + a + 0.15f + 0.7f * Chance(wi, wj, seed) - u, dv = j + b + 0.15f + 0.7f * Chance(wi, wj, seed + 1) - v, d = Mathf.Sqrt(du * du + dv * dv); if (d < first) { second = first; first = d; own = wj * n + wi; } else if (d < second) second = d; }
                int at = y * Side + x; high[at] = Smooth(0, 0.34f, second - first) * (0.7f + 0.3f * Chance(own, 3, seed)) + 0.12f * Soft(u * 4, v * 4, n * 4, n * 4, seed + 5); tone[at] = 0.5f * Chance(own, 4, seed) + 0.5f * Soft(u / 3, v / 3, n / 3, n / 3, seed + 6);
            }
            return Packed(high, tone, 0.24f * Side / n);
        }
        static byte[] Uneven(int n, int seed)
        {
            var high = new float[Side * Side]; var tone = new float[Side * Side]; for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) { float sum = 0, much = 0.5f; for (int o = 0, k = n; o < 5; o++, k *= 2, much *= 0.52f) { float a = Soft((x + 0.5f) * k / Side, (y + 0.5f) * k / Side, k, k, seed + o); /* soft hills below, small creases above */ sum += much * (o < 2 ? a : 1 - Mathf.Abs(2 * a - 1)); } high[y * Side + x] = sum; tone[y * Side + x] = Soft((x + 0.5f) * n * 2 / Side, (y + 0.5f) * n * 2 / Side, n * 2, n * 2, seed + 9); }
            return Packed(high, tone, 0.3f * Side / n);
        }
        /// r and g: the slope to the right and up; b: the height; a: the tone. On an average flat and grey, so that far away nothing is left of it.
        static byte[] Packed(float[] high, float[] tone, float deep)
        {
            double h = 0, t = 0; for (int i = 0; i < high.Length; i++) { h += high[i]; t += tone[i]; } h /= high.Length; t /= tone.Length; var o = new byte[Side * Side * 4]; byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255), 0, 255);
            for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) { int at = y * Side + x, i = at * 4; float a = (high[y * Side + (x + 1) % Side] - high[y * Side + (x + Side - 1) % Side]) * 0.5f * deep, b = (high[(y + 1) % Side * Side + x] - high[(y + Side - 1) % Side * Side + x]) * 0.5f * deep; o[i] = B(0.5f + a / (2 * Steep)); o[i + 1] = B(0.5f + b / (2 * Steep)); o[i + 2] = B(0.5f + (high[at] - (float)h) * 0.6f); o[i + 3] = B(0.5f + (tone[at] - (float)t)); } return o;
        }

        // ---- what lies around: r the open sky, g what shines (the bright line above the ground, clouds with the sun on them), b the ground and what stands on it. The colours come from the place (Pal4Fabric.hlsl).
        static Vector3 Seen(Vector3 d)
        {
            float round = Mathf.Atan2(d.x, d.z), top = 0.07f + 0.05f * Mathf.Sin(round * 3 + 0.4f) + 0.035f * Mathf.Sin(round * 7 + 1.9f) + 0.02f * Mathf.Sin(round * 17 + 0.8f), sky = Smooth(-0.03f, 0.05f, d.y - top); float Patch(float x, float y, float z, float wide) => Smooth(Mathf.Cos(wide), Mathf.Cos(wide * 0.45f), Vector3.Dot(d, new Vector3(x, y, z).normalized));
            float shine = Mathf.Exp(-Mathf.Abs(d.y - top - 0.05f) * 9) * (0.55f + 0.45f * Mathf.Sin(round * 3 + 0.7f)) * sky + 0.9f * Patch(0.45f, 0.8f, -0.35f, 0.5f) + 0.55f * Patch(-0.8f, 0.5f, 0.3f, 0.42f) + 0.45f * Patch(0.3f, 0.45f, 0.85f, 0.38f) + 0.4f * Patch(-0.35f, 0.6f, -0.7f, 0.36f); return new Vector3(sky * (0.8f + 0.2f * d.y), Mathf.Min(1, shine), (1 - sky) * (0.55f + 0.45f * Smooth(-0.9f, 0.1f, d.y)));
        }
        /// The faces of a cube, sharp in the first picture and softer in each smaller one.
        static byte[][][] Surroundings()
        {
            const int Many = 40; var wide = new[] { 0f, 0.12f, 0.24f, 0.42f, 0.7f, 1.05f, 1.5f }; var o = new byte[wide.Length][][];
            for (int l = 0; l < wide.Length; l++)
            {
                int s = Room >> l; o[l] = new byte[6][]; for (int f = 0; f < 6; f++) { byte[] a = o[l][f] = new byte[s * s * 4]; for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float u = (x + 0.5f) * 2 / s - 1, v = (y + 0.5f) * 2 / s - 1; Vector3 d = (f == 0 ? new Vector3(1, -v, -u) : f == 1 ? new Vector3(-1, -v, u) : f == 2 ? new Vector3(u, 1, v) : f == 3 ? new Vector3(u, -1, -v) : f == 4 ? new Vector3(u, -v, 1) : new Vector3(-u, -v, -1)).normalized, sum = Vector3.zero;
                    if (l == 0) sum = Seen(d); else { Vector3 p = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized, q = Vector3.Cross(d, p); for (int k = 0; k < Many; k++) { float far = Mathf.Sqrt((k + 0.5f) / Many) * wide[l], turn = k * 2.3999632f; sum += Seen(d * Mathf.Cos(far) + (p * Mathf.Cos(turn) + q * Mathf.Sin(turn)) * Mathf.Sin(far)); } sum /= Many; }
                    int i = (y * s + x) * 4; for (int k = 0; k < 3; k++) a[i + k] = (byte)Mathf.Clamp(Mathf.RoundToInt(sum[k] * 255), 0, 255); a[i + 3] = 255; } }
            }
            return o;
        }

        // ---- the relief of a painted picture
        /// The corners of all triangles of a body that show this picture, in shares of it, from below.
        public static List<Vector2> Corners(RwClump c, string picture) { var l = new List<Vector2>(); if (c != null) foreach (RwMesh g in c.Geometries) if (g.Uv0 != null) foreach (var p in g.Parts) if (p.Key.Texture.Equals(picture, StringComparison.OrdinalIgnoreCase)) foreach (int i in p.Value) l.Add(new Vector2(g.Uv0[i].X, 1 - g.Uv0[i].Y)); return l; }
        /// Which points of the picture lie on the body. The rest is empty: a border to it is no fold.
        static bool[] Covered(Image p, List<Vector2> at)
        {
            int w = p.Width, h = p.Height; var on = new bool[w * h]; bool any = false; for (int t = 0; t + 2 < at.Count; t += 3)
            {
                Vector2 a = at[t], b = at[t + 1], c = at[t + 2]; a.x *= w; b.x *= w; c.x *= w; a.y *= h; b.y *= h; c.y *= h; float turn = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Mathf.Abs(turn) < 1e-3f) continue; if (turn < 0) { Vector2 s = b; b = c; c = s; } int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))) - 1, x1 = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1, y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))) - 1, y1 = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1; if (x1 - x0 > w * 6 || y1 - y0 > h * 6) continue;
                /* half a point more all around */ bool In(Vector2 e, Vector2 f, float x, float y) { float dx = f.x - e.x, dy = f.y - e.y; return dx * (y - e.y) - dy * (x - e.x) >= -0.6f * (Mathf.Abs(dx) + Mathf.Abs(dy)); } for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (In(a, b, x + 0.5f, y + 0.5f) && In(b, c, x + 0.5f, y + 0.5f) && In(c, a, x + 0.5f, y + 0.5f)) on[Mod(y, h) * w + Mod(x, w)] = true;
            }
            for (int i = 0; i < on.Length; i++) { if (p.Rgba[i * 4 + 3] < 60) on[i] = false; any |= on[i]; } if (!any) for (int i = 0; i < on.Length; i++) on[i] = true; return on;
        }
        /// The colours at the edge go on into what is empty.
        static void Fill(float[][] c, bool[] on, int w, int h)
        {
            var sizes = new List<(int w, int h, float[][] c, float[] much)>(); var much = new float[w * h]; for (int i = 0; i < much.Length; i++) { much[i] = on[i] ? 1 : 0; if (!on[i]) for (int k = 0; k < 3; k++) c[k][i] = 0; } sizes.Add((w, h, c, much));
            while (w > 1 || h > 1) { var (pw, ph, pc, pm) = sizes[sizes.Count - 1]; w = Mathf.Max(1, pw / 2); h = Mathf.Max(1, ph / 2); var q = new[] { new float[w * h], new float[w * h], new float[w * h] }; var m = new float[w * h]; for (int y = 0; y < ph; y++) for (int x = 0; x < pw; x++) { int d = Mathf.Min(h - 1, y * h / ph) * w + Mathf.Min(w - 1, x * w / pw), s = y * pw + x; float a = pm[s]; m[d] += a; for (int k = 0; k < 3; k++) q[k][d] += pc[k][s] * a; } for (int i = 0; i < m.Length; i++) if (m[i] > 0) { for (int k = 0; k < 3; k++) q[k][i] /= m[i]; m[i] = 1; } sizes.Add((w, h, q, m)); }
            for (int l = sizes.Count - 2; l >= 0; l--) { var (pw, ph, pc, pm) = sizes[l]; var (qw, qh, qc, _) = sizes[l + 1]; for (int y = 0; y < ph; y++) for (int x = 0; x < pw; x++) { int i = y * pw + x; if (pm[i] > 0) continue; float u = Mathf.Clamp((x + 0.5f) * qw / pw - 0.5f, 0, qw - 1), v = Mathf.Clamp((y + 0.5f) * qh / ph - 0.5f, 0, qh - 1); int a = (int)u, b = (int)v, a1 = Mathf.Min(a + 1, qw - 1), b1 = Mathf.Min(b + 1, qh - 1); u -= a; v -= b; for (int k = 0; k < 3; k++) pc[k][i] = Mathf.Lerp(Mathf.Lerp(qc[k][b * qw + a], qc[k][b * qw + a1], u), Mathf.Lerp(qc[k][b1 * qw + a], qc[k][b1 * qw + a1], u), v); } }
        }
        static readonly float[] Fall = Falling(); static float[] Falling() { var f = new float[1025]; for (int i = 0; i < 1024; i++) f[i] = Mathf.Exp(-i / 128f); return f; } static float E(float x) => x >= 8 ? 0 : Fall[(int)(x * 128)];
        static float[] Blur(float[] a, int w, int h, float wide)
        {
            if (wide >= 4) { /* three plain means are as good as the curve, and as quick for any width */ int half = Mathf.Max(1, Mathf.RoundToInt((Mathf.Sqrt(4 * wide * wide + 1) - 1) / 2)); float[] s1 = a; for (int turn = 0; turn < 3; turn++) s1 = Mean(Mean(s1, w, h, half, true), w, h, half, false); return s1; }
            int r = Mathf.CeilToInt(wide * 2.6f); var k = new float[r + 1]; float all = 0; for (int i = 0; i <= r; i++) { k[i] = Mathf.Exp(-0.5f * i * i / (wide * wide)); all += i == 0 ? k[i] : 2 * k[i]; } for (int i = 0; i <= r; i++) k[i] /= all; var t = new float[a.Length]; var o = new float[a.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; float s = a[i] * k[0]; for (int d = 1; d <= r; d++) s += k[d] * (a[y * w + (x - d < 0 ? 0 : x - d)] + a[y * w + (x + d >= w ? w - 1 : x + d)]); t[i] = s; }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; float s = t[i] * k[0]; for (int d = 1; d <= r; d++) s += k[d] * (t[(y - d < 0 ? 0 : y - d) * w + x] + t[(y + d >= h ? h - 1 : y + d) * w + x]); o[i] = s; } return o;
        }
        static float[] Mean(float[] a, int w, int h, int r, bool side)
        {
            var o = new float[a.Length]; int lines = side ? h : w, end = side ? w : h, step = side ? 1 : w, next = side ? w : 1; float share = 1f / (2 * r + 1); for (int l = 0; l < lines; l++) { int at = l * next, last = at + (end - 1) * step; float s = a[at] * (r + 1); for (int i = 1; i <= r; i++) s += a[at + (i < end ? i : end - 1) * step]; for (int i = 0; i < end; i++) { o[at + i * step] = s * share; int gone = i - r, come = i + r + 1; s += (come < end ? a[at + come * step] : a[last]) - (gone > 0 ? a[at + gone * step] : a[at]); } } return o;
        }
        /// The packing of the pictures left small squares: they go, edges stay.
        static void Clean(float[][] c, int w, int h)
        {
            var o = new[] { new float[w * h], new float[w * h], new float[w * h] }; float[] a = c[0], b = c[1], g = c[2]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; float s0 = 0, s1 = 0, s2 = 0, all = 0; for (int v = -2; v <= 2; v++) { int q = y + v; if (q < 0 || q >= h) continue; for (int u = -2; u <= 2; u++) { int p = x + u; if (p < 0 || p >= w) continue; int j = q * w + p; float d0 = a[j] - a[i], d1 = b[j] - b[i], d2 = g[j] - g[i], m = E((u * u + v * v) * 0.3f + (d0 * d0 + 0.6f * (d1 * d1 + d2 * d2)) * 260); s0 += a[j] * m; s1 += b[j] * m; s2 += g[j] * m; all += m; } } o[0][i] = s0 / all; o[1][i] = s1 / all; o[2][i] = s2 / all; } for (int k = 0; k < 3; k++) c[k] = o[k];
        }
        /// The light of each piece of cloth without its folds. Other colours are other pieces. common: how much of the neighbourhood has the same colour; borders and flowers have little of it.
        static float[] Even(float[][] c, int w, int h, int reach, out float[] common)
        {
            float[] a = c[0], b = c[1], g = c[2], from = a; common = new float[w * h]; for (int i = 0; i < common.Length; i++) common[i] = 1; var k = new float[reach + 1]; float all = 0; for (int d = 0; d <= reach; d++) { k[d] = Mathf.Exp(-2.2f * d * d / (reach * reach)); if (d < 4 || d % 2 == 0) all += d == 0 ? k[d] : 2 * k[d]; }
            for (int way = 0; way < 2; way++) { var o = new float[w * h]; int step = way == 0 ? 1 : w; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x, at = way == 0 ? x : y, end = way == 0 ? w : h; float s = from[i] * k[0], m = k[0]; for (int d = 1; d <= reach; d += d < 4 ? 1 : 2) for (int e = -1; e <= 1; e += 2) { int p = at + d * e; if (p < 0 || p >= end) continue; int j = i + d * e * step; float d0 = a[j] - a[i], d1 = b[j] - b[i], d2 = g[j] - g[i], f = k[d] * E(d0 * d0 * 9 + (d1 * d1 + d2 * d2) * 170); s += from[j] * f; m += f; } o[i] = s / m; common[i] = Mathf.Min(common[i], m / all); } from = o; } return from;
        }
        /// The picture without its thin dark lines.
        static float[] Closed(float[] a, int w, int h, int r)
        {
            float[] Pass(float[] s, bool most, bool side) { var o = new float[s.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float m = s[y * w + x]; for (int d = -r; d <= r; d++) { float v = side ? s[y * w + Mathf.Clamp(x + d, 0, w - 1)] : s[Mathf.Clamp(y + d, 0, h - 1) * w + x]; if (most ? v > m : v < m) m = v; } o[y * w + x] = m; } return o; } return Pass(Pass(Pass(Pass(a, true, true), true, false), false, true), false, false);
        }
        /// Twice as large, without corners between the points.
        static float[] Larger(float[] a, int w, int h)
        {
            /* a new point lies a quarter before or behind an old one */ const float A = 27 / 384f, B = 235 / 384f, C = 121 / 384f, D = 1 / 384f; float[] Row(float[] s, int sw, int sh, bool side)
            {
                int ow = side ? sw * 2 : sw, oh = side ? sh : sh * 2, end = side ? sw : sh, lines = side ? sh : sw, step = side ? 1 : sw, next = side ? sw : 1, ostep = side ? 1 : ow, onext = side ? ow : 1; var o = new float[ow * oh];
                for (int l = 0; l < lines; l++) for (int i = 0; i < end; i++) { int at = l * next, to = l * onext + 2 * i * ostep; float a2 = s[at + (i > 1 ? i - 2 : 0) * step], a1 = s[at + (i > 0 ? i - 1 : 0) * step], a0 = s[at + i * step], b1 = s[at + (i + 1 < end ? i + 1 : end - 1) * step], b2 = s[at + (i + 2 < end ? i + 2 : end - 1) * step]; o[to] = D * a2 + C * a1 + B * a0 + A * b1; o[to + ostep] = A * a1 + B * a0 + C * b1 + D * b2; } return o;
            }
             return Row(Row(a, w, h, true), w * 2, h, false);
        }
        /// Where a piece of the picture ends another one goes on, often the same one turned around: a slope across the seam would break there. xy: the way across it, z: how close it is. at: as Corners gives them.
        static Vector3[] Seams(List<Vector2> at, int w, int h, float reach)
        {
            (int, int) Key(Vector2 p) => (Mathf.RoundToInt(p.x * 4096), Mathf.RoundToInt(p.y * 4096)); var edges = new Dictionary<((int, int), (int, int)), (int n, Vector2 a, Vector2 b)>(); var seen = new HashSet<((int, int), (int, int), (int, int))>(); for (int t = 0; t + 2 < at.Count; t += 3)
            {
                /* cloth has two sides, and both arms the same picture: once is enough */ var k = new[] { Key(at[t]), Key(at[t + 1]), Key(at[t + 2]) }; Array.Sort(k); if (!seen.Add((k[0], k[1], k[2]))) continue; for (int i = 0; i < 3; i++) { Vector2 a = at[t + i], b = at[t + (i + 1) % 3]; var p = Key(a); var q = Key(b); if (p.CompareTo(q) > 0) (p, q) = (q, p); edges[(p, q)] = (edges.TryGetValue((p, q), out var e) ? e.n + 1 : 1, a, b); }
            }
            var o = new Vector3[w * h]; foreach (var e in edges.Values)
            {
                if (e.n > 1) continue; Vector2 a = new Vector2(e.a.x * w, e.a.y * h), d = new Vector2(e.b.x * w, e.b.y * h) - a; float l = d.magnitude; if (l < 0.5f || l > (w + h) * 2) continue; d /= l; int x0 = Mathf.FloorToInt(Mathf.Min(a.x, a.x + d.x * l) - reach), x1 = Mathf.CeilToInt(Mathf.Max(a.x, a.x + d.x * l) + reach), y0 = Mathf.FloorToInt(Mathf.Min(a.y, a.y + d.y * l) - reach), y1 = Mathf.CeilToInt(Mathf.Max(a.y, a.y + d.y * l) + reach);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float u = x + 0.5f - a.x, v = y + 0.5f - a.y, on = Mathf.Clamp(u * d.x + v * d.y, 0, l), far = Mathf.Sqrt((u - d.x * on) * (u - d.x * on) + (v - d.y * on) * (v - d.y * on)); if (far >= reach) continue; float near = 1 - Smooth(reach * 0.25f, reach, far); int i = Mod(y, h) * w + Mod(x, w); if (near > o[i].z) o[i] = new Vector3(d.y, -d.x, near); }
            }
            return o;
        }
        /// How far the light and dark around a point runs in one direction, as folds and pleats do; mere stains do not.
        static float[] Runs(float[] a, int w, int h)
        {
            int n = w * h; float[] xx = new float[n], yy = new float[n], xy = new float[n]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; float u = a[x + 1 < w ? i + 1 : i] - a[x > 0 ? i - 1 : i], v = a[y + 1 < h ? i + w : i] - a[y > 0 ? i - w : i]; xx[i] = u * u; yy[i] = v * v; xy[i] = u * v; } xx = Blur(xx, w, h, 5); yy = Blur(yy, w, h, 5); xy = Blur(xy, w, h, 5);
            for (int i = 0; i < n; i++) { float d = xx[i] - yy[i]; xx[i] = 0.2f + 1.1f * Smooth(0.2f, 0.75f, Mathf.Sqrt(d * d + 4 * xy[i] * xy[i]) / (xx[i] + yy[i] + 1e-6f)); } return xx;
        }
        /// The picture and all its smaller ones, down to a single point.
        public static byte[][] Sizes(Image p)
        {
            var l = new List<byte[]> { p.Rgba }; int w = p.Width, h = p.Height; while (w > 1 || h > 1) { byte[] s = l[l.Count - 1]; int ow = Mathf.Max(1, w / 2), oh = Mathf.Max(1, h / 2), right = w > 1 ? 4 : 0, up = h > 1 ? w * 4 : 0; var o = new byte[ow * oh * 4]; for (int y = 0; y < oh; y++) for (int x = 0; x < ow; x++) { int d = (y * ow + x) * 4, i = (y * (h > 1 ? 2 : 1) * w + x * (w > 1 ? 2 : 1)) * 4; for (int k = 0; k < 4; k++, d++, i++) o[d] = (byte)((s[i] + s[i + right] + s[i + up] + s[i + right + up] + 2) >> 2); } l.Add(o); w = ow; h = oh; } return l.ToArray();
        }
        /// r and g: the slope to the right and up; b: how open a place is, dark in seams; a: how smooth it is. fine: twice as large as the picture.
        public static Image Relief(Image p, List<Vector2> corners, bool fine)
        {
            if (p == null) return null; int w = p.Width, h = p.Height, n = w * h; var c = new[] { new float[n], new float[n], new float[n] }; for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) c[k][i] = p.Rgba[i * 4 + k] / 255f; Fill(c, Covered(p, corners), w, h);
            /* light and colour apart: folds are painted with light, borders and flowers with colour */ for (int i = 0; i < n; i++) { float r = c[0][i], g = c[1][i], b = c[2][i]; c[0][i] = 0.3f * r + 0.6f * g + 0.1f * b; c[1][i] = r - g; c[2][i] = b - (r + g) / 2; } Clean(c, w, h); float[] light = c[0], ground = Even(c, w, h, 14, out float[] common), soft = Blur(light, w, h, 1.3f), near = Blur(light, w, h, 2.2f), shut = Closed(light, w, h, 2), fold = new float[n], wild = new float[n], high = new float[n], open = new float[n], smooth = new float[n];
            for (int i = 0; i < n; i++) { float f = Mathf.Log((soft[i] + 0.07f) / (ground[i] + 0.07f)); fold[i] = f /= 1 + 1.2f * Mathf.Abs(f); wild[i] = f * f; } wild = Blur(wild, w, h, 10); float[] run = Runs(fold, w, h);
            for (int i = 0; i < n; i++)
            {
                /* faint folds are lifted, deep ones held back */ float f = fold[i] * 0.15f / (Mathf.Sqrt(wild[i]) + 0.09f) * run[i], d = (light[i] - near[i]) / (near[i] + 0.14f); d = Mathf.Sign(d) * Mathf.Max(0, Mathf.Abs(d) - 0.02f); d /= 1 + 2 * Mathf.Abs(d);
                float seam = Smooth(0.04f, 0.24f, (shut[i] - light[i]) / (shut[i] + 0.1f)), rise = 1 - Smooth(0.3f, 0.75f, common[i]); high[i] = f * 9 + d * 4 - seam * 0.8f + rise * 0.9f; open[i] = 1 - 0.55f * seam; smooth[i] = Mathf.Clamp01(0.45f + 0.9f * f + 0.3f * rise - 0.3f * seam);
            }
            high = Blur(high, w, h, 0.6f); if (fine) { high = Larger(high, w, h); open = Larger(open, w, h); smooth = Larger(smooth, w, h); w *= 2; h *= 2; } var o = new Image { Width = w, Height = h, Rgba = new byte[w * h * 4] }; float per = fine ? 1 : 0.5f; Vector3[] seams = Seams(corners, w, h, fine ? 6 : 3); byte B(float v, float by) { int q = (int)(v * 255 + by); return (byte)(q < 0 ? 0 : q > 255 ? 255 : q); }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; float a = (high[y * w + Mathf.Min(x + 1, w - 1)] - high[y * w + Mathf.Max(x - 1, 0)]) * per, b = (high[Mathf.Min(y + 1, h - 1) * w + x] - high[Mathf.Max(y - 1, 0) * w + x]) * per; Vector3 seam = seams[i]; if (seam.z > 0) { float across = (a * seam.x + b * seam.y) * seam.z; a -= across * seam.x; b -= across * seam.y; } float l = 1 / Mathf.Sqrt(1 + 0.5f * (a * a + b * b)), by = Chance(x, y, 5); o.Rgba[i * 4] = B(0.5f + a * l / (2 * Slope), by); o.Rgba[i * 4 + 1] = B(0.5f + b * l / (2 * Slope), 1 - by); o.Rgba[i * 4 + 2] = B(open[i], by); o.Rgba[i * 4 + 3] = B(smooth[i], 1 - by); } return o;
        }
    }
}
