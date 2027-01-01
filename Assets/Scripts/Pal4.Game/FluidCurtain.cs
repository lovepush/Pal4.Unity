// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Falls that are long curtains along a winding bank, with gaps where rocks stand before them: they are cut into stretches side by side, and in each of them the water comes straight down.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    static partial class FallFinder
    {
        /* how wide a stretch is, and how much of it lies over each neighbour */ const float Stretch = 440; public const float Over = 0.04f;
        /// How much of a fall does not take the steepest way down (by more than 30 degrees), from 0 to 1.
        public static float Askew(IReadOnlyList<Vector3[]> l)
        {
            double bad = 0, all = 0; for (int y = 0; y + 1 < l.Count; y++) for (int x = 0; x + 1 < l[y].Length; x++) { Vector3 way = l[y + 1][x] + l[y + 1][x + 1] - l[y][x] - l[y][x + 1], over = l[y][x + 1] + l[y + 1][x + 1] - l[y][x] - l[y + 1][x], n = Vector3.Cross(way, over); float big = n.magnitude; if (big < 1e-3f) continue; n /= big; if (Mathf.Abs(n.y) > 0.97f) continue; all += big; if (Vector3.Angle(way, Vector3.ProjectOnPlane(Vector3.down, n)) > 30) bad += big; } return all > 0 ? (float)(bad / all) : 0;
        }
        /// A curtain before its rock: it runs over what stands out a little, it is not seen behind what stands out far, and its foot reaches the water below. Tells how much of it is seen.
        public static float Fit(Found f, Collision solid, RiverBed bed)
        {
            const int K = FallWay.Grain, W = K + 1; int n = f.Lines.Count; var o = new Vector3[W]; float vote = 0; for (int x = 0; x <= K; x++) { o[x] = Flat(Vector3.Cross(Vector3.up, f.Lines[0][Mathf.Min(K, x + 1)] - f.Lines[0][Mathf.Max(0, x - 1)])).normalized; /* inside is the water it comes from, outside the one it falls into */ Vector3 lip = f.Lines[0][x], foot = f.Lines[n - 1][x]; for (float s = 8; s < 70; s += 8) { bool On(Vector3 p, Vector3 at) { bed.Deep(p, out float level); return Mathf.Abs(level - at.y) < 16; } vote += (On(lip - o[x] * s, lip) ? 1 : 0) - (On(lip + o[x] * s, lip) ? 1 : 0) + (On(foot + o[x] * s, foot) ? 1 : 0) - (On(foot - o[x] * s, foot) ? 1 : 0); } } if (vote < 0) for (int x = 0; x <= K; x++) o[x] = -o[x];
            { Vector3 a = f.Lines[n / 2 - 1][K / 2], way = f.Lines[n / 2][K / 2] - a, over = f.Lines[n / 2][K / 2 + 1] - f.Lines[n / 2][K / 2 - 1]; f.Side = Vector3.Dot(Vector3.Cross(way, over), o[K / 2]) < 0 ? -1 : 1; }
            var push = new float[n * W]; f.Shown = new float[n * W]; float seen = 0; var inside = new float[n * W]; for (int y = 0; y < n; y++) for (int x = 0; x <= K; x++)
            {
                /* whoever looks out from it and sees a rock from its inner side is behind it */ Vector3 p = f.Lines[y][x] + o[x] * 0.5f; float any = solid.Ray(p, o[x], 260), front = solid.Ray(p, o[x], 260, true); inside[y * W + x] = any < front - 0.01f ? any : 0;
            }
            /* a small bump it runs over, a nose hides it */ var done = new bool[n * W]; var part = new List<int>(); for (int s = 0; s < done.Length; s++)
            {
                if (inside[s] <= 0) { f.Shown[s] = 1; seen++; continue; } if (done[s]) continue; part.Clear(); part.Add(s); done[s] = true; float most = 0; bool open = false; for (int k = 0; k < part.Count; k++) { int i = part[k], x = i % W, y = i / W; most = Mathf.Max(most, inside[i]); open |= x == 0 || x == K; void Go(int u, int v) { if (u < 0 || v < 0 || u > K || v >= n || done[v * W + u] || inside[v * W + u] <= 0) return; done[v * W + u] = true; part.Add(v * W + u); } Go(x - 1, y); Go(x + 1, y); Go(x, y - 1); Go(x, y + 1); } if (!open && most <= 20 && part.Count * 12 <= done.Length) foreach (int i in part) { push[i] = inside[i] + 3; f.Shown[i] = 1; seen++; }
            }
            for (int turn = 0; turn < 3; turn++) { var was = (float[])push.Clone(); for (int y = 0; y < n; y++) for (int x = 0; x <= K; x++) { float most = 0, sum = 0; int c = 0; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { int v = y + a, u = x + b; if (v < 0 || u < 0 || v >= n || u > K) continue; most = Mathf.Max(most, was[v * W + u]); sum += was[v * W + u]; c++; } push[y * W + x] = turn == 0 ? most : Mathf.Max(sum / c, was[y * W + x] * 0.85f); } }
            /* what no one sees stays well behind the rock, so that no wave of it comes through */ for (int y = 0; y < n; y++) for (int x = 0; x <= K; x++) { bool deep = true; for (int a = -1; a <= 1 && deep; a++) for (int b = -1; b <= 1 && deep; b++) { int v = y + a, u = x + b; deep = v < 0 || u < 0 || v >= n || u > K || f.Shown[v * W + u] < 0.5f; } if (deep) push[y * W + x] = -14; }
            var gap = new float[W]; var at = new float[W]; for (int x = 0; x <= K; x++) { gap[x] = -1; if (f.Shown[(n - 1) * W + x] < 0.5f && f.Shown[(n - 2) * W + x] < 0.5f) continue; Vector3 p = f.Lines[n - 1][x]; for (float s = 0; s <= 66; s += 3) if (bed.Deep(p + o[x] * s, out float level) > 3 && Mathf.Abs(level - p.y) < 30) { gap[x] = s > 0 ? s + 6 : 0; at[x] = level; break; } }
            for (int turn = 0; turn < 2; turn++) { var was = (float[])gap.Clone(); for (int x = 0; x <= K; x++) { if (was[x] < 0) continue; float l = x > 0 && was[x - 1] >= 0 ? was[x - 1] : was[x], r = x < K && was[x + 1] >= 0 ? was[x + 1] : was[x]; gap[x] = Mathf.Max(was[x], (l + r) / 2); } }
            for (int x = 0; x <= K; x++) { for (int y = 0; y < n; y++) { float e = (float)y / (n - 1); float d = push[y * W + x]; f.Lines[y][x] += o[x] * (d < 0 ? d : Mathf.Max(d * Mathf.Min(1, 0.4f + e * 4), Mathf.Max(0, gap[x]) * Mathf.Pow(e, 1.3f))); } if (gap[x] >= 0) f.Lines[n - 1][x].y = Mathf.Min(f.Lines[n - 1][x].y, at[x] - 5); } Crest(f, o, bed); return seen / (n * W);
        }
        /// The edge it comes over stands out of the water by a hand: the sheet begins a little before it and slides over it. Where the edge is a dry bank it stays below.
        static void Crest(Found f, Vector3[] o, RiverBed bed)
        {
            const int K = FallWay.Grain, W = K + 1; int n = f.Lines.Count; float back = Mathf.Clamp(f.High / (n - 1), 14, 26); var first = new Vector3[W]; var over = new Vector3[W]; var shown = new float[(n + 1) * W]; Array.Copy(f.Shown, 0, shown, W, n * W); var lift = new float[W]; var from = new float[W]; for (int x = 0; x <= K; x++)
            {
                Vector3 lip = f.Lines[0][x]; float top = lip.y; for (float s = -5; s <= back; s += 2.5f) { float g = bed.Ground(lip - o[x] * s); if (g < lip.y + 30) top = Mathf.Max(top, g); } bool wet = bed.Deep(lip - o[x] * back, out float level) > 0 && Mathf.Abs(level - lip.y) < 16 && top - lip.y <= 5; lift[x] = wet ? top + 3 - lip.y : -1; from[x] = wet ? level + 1.5f : lip.y - 3; shown[x] = wet ? f.Shown[x] : 0;
            }
            for (int x = 0; x <= K; x++) { Vector3 lip = f.Lines[0][x]; first[x] = lip - o[x] * back; first[x].y = from[x]; over[x] = lip - o[x] * 6; over[x].y = lip.y + lift[x]; if (lift[x] > 0) f.Lines[0][x].y += lift[x] - 0.5f; } f.Lines.Insert(0, over); f.Lines.Insert(0, first); f.Shown = shown;
        }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        static List<Found> Curtain(List<Vector3> of, List<(int a, int b, int c)> part)
        {
            var all = new List<Found>(); Vector3[] look = Look(of, part); Vector3 whole = Vector3.zero; foreach (Vector3 n in look) whole += n; var count = new Dictionary<(int, int), (int n, int t)>(); for (int i = 0; i < part.Count; i++) foreach (var (x, y) in new[] { (part[i].a, part[i].b), (part[i].b, part[i].c), (part[i].c, part[i].a) }) { var k = x < y ? (x, y) : (y, x); count.TryGetValue(k, out var c); count[k] = (c.n + 1, i); }
            /* the edges it comes over, all in the same sense; what has water above it is only the lower side of a gap */ var lips = new List<(int a, int b)>(); foreach (var e in count)
            {
                if (e.Value.n != 1) continue; var (x, y) = e.Key; var (a, b, c) = part[e.Value.t]; Vector3 n = look[e.Value.t].normalized, g = Vector3.ProjectOnPlane(Vector3.down, n).normalized, d = (of[y] - of[x]).normalized, into = Vector3.ProjectOnPlane((of[a] + of[b] + of[c]) / 3 - of[x], d).normalized; if (Mathf.Abs(Vector3.Dot(d, g)) > 0.72f || Vector3.Dot(into, g) <= 0 || Flat(d).magnitude < 0.3f) continue; lips.Add(Vector3.Dot(Vector3.Cross(Vector3.up, d), n) < 0 ? (y, x) : (x, y));
            }
            lips = lips.FindAll(e => { Vector3 m = (of[e.a] + of[e.b]) / 2; return !lips.Exists(o => { Vector3 p = of[o.a], q = of[o.b] - p; Vector3 c = p + q * Mathf.Clamp01(Vector3.Dot(Flat(m - p), Flat(q)) / Mathf.Max(0.01f, Flat(q).sqrMagnitude)); return c.y > m.y + 12 && Flat(c - m).magnitude < 45; }); });
            /* one behind the other they are the edge of a curtain */ var runs = new List<List<Vector3>>(); var left = new List<(int a, int b)>(lips); while (left.Count > 0)
            {
                var (a, b) = left[left.Count - 1]; left.RemoveAt(left.Count - 1); var run = new LinkedList<int>(); run.AddLast(a); run.AddLast(b); for (bool more = true; more;) { more = false; for (int i = 0; i < left.Count; i++) { if (left[i].a == run.Last.Value) run.AddLast(left[i].b); else if (left[i].b == run.First.Value) run.AddFirst(left[i].a); else continue; left.RemoveAt(i); more = true; break; } } var l = new List<Vector3>(); foreach (int i in run) l.Add(of[i]); runs.Add(l);
            }
            for (bool more = true; more;) { more = false; for (int i = 0; i < runs.Count && !more; i++) for (int j = 0; j < runs.Count && !more; j++) if (i != j && Flat(runs[i][runs[i].Count - 1] - runs[j][0]).magnitude < 80) { runs[i].AddRange(runs[j]); runs.RemoveAt(j); more = true; } }
            float total = 0; foreach (List<Vector3> run in runs) for (int i = 1; i < run.Count; i++) total += Flat(run[i] - run[i - 1]).magnitude; float wide = Mathf.Max(Stretch, total / 14); foreach (List<Vector3> run in runs) Along(run, of, part, wide, whole, all); return all;
        }
        static void Along(List<Vector3> run, List<Vector3> of, List<(int a, int b, int c)> part, float wide, Vector3 whole, List<Found> all)
        {
            var at = new float[run.Count]; for (int i = 1; i < run.Count; i++) at[i] = at[i - 1] + Flat(run[i] - run[i - 1]).magnitude; float end = at[run.Count - 1]; if (end < 30) return; Vector3 On(float s) { s = Mathf.Clamp(s, 0, end); int i = 1; while (i < run.Count - 1 && at[i] < s) i++; return Vector3.Lerp(run[i - 1], run[i], Mathf.InverseLerp(at[i - 1], at[i], s)); }
            /* what an upright cut across it at this place of the edge shows: how far it stands out on which height */ List<(float y, float d)> Cut(float s, out Vector3 c, out Vector3 o)
            {
                s = Mathf.Clamp(s, 1, end - 1); c = On(s); Vector3 t = Flat(On(s + 50) - On(s - 50)).normalized; o = Vector3.Cross(Vector3.up, t); var cuts = new List<(float y0, float d0, float y1, float d1)>(); foreach (var (a, b, e) in part)
                {
                    Vector3 p = of[a] - c, q = of[b] - c, r = of[e] - c; float x = Vector3.Dot(p, t), y = Vector3.Dot(q, t), z = Vector3.Dot(r, t); int n = 0; Vector3 u = default, v = default; void Cross(Vector3 m, float f, Vector3 w, float g) { if (f < 0 == g < 0) return; Vector3 k = Vector3.Lerp(m, w, f / (f - g)); if (n++ == 0) u = k; else v = k; } Cross(p, x, q, y); Cross(q, y, r, z); Cross(r, z, p, x); if (n < 2) continue; if (u.y < v.y) (u, v) = (v, u); float f0 = Vector3.Dot(u, o), f1 = Vector3.Dot(v, o); if (Mathf.Min(Mathf.Abs(f0), Mathf.Abs(f1)) < 250) cuts.Add((c.y + u.y, f0, c.y + v.y, f1));
                }
                var l = new List<(float, float)>(); float low = 1e9f, was = 0; foreach (var k in cuts) low = Mathf.Min(low, k.y1); l.Add((c.y, 0)); for (float y = c.y - 1; y > low - 6; y -= 6) { float yy = Mathf.Max(y, low + 0.05f), best = 50, d = 0; foreach (var k in cuts) { if (k.y0 < yy || k.y1 > yy) continue; float f = Mathf.Lerp(k.d0, k.d1, (k.y0 - yy) / Mathf.Max(0.01f, k.y0 - k.y1)); if (Mathf.Abs(f - was) < best) { best = Mathf.Abs(f - was); d = f; } } if (best < 50) { l.Add((yy, d)); was = d; } } return l;
            }
            const float Step = 20; int m = Mathf.Max(2, Mathf.CeilToInt(end / Step)); var foot = new float[m + 1]; var top = new float[m + 1]; for (int i = 0; i <= m; i++) { var l = Cut(end * i / m, out Vector3 c, out _); top[i] = c.y; foot[i] = l[l.Count - 1].y; }
            /* where its foot is missing between two others, rocks stand before it; where it ends on another height, another stretch begins */ var full = new float[m + 1]; int far = Mathf.CeilToInt(600 / (end / m)); for (int i = 0; i <= m; i++) { float a = foot[i], b = foot[i]; for (int k = 1; k <= far; k++) { if (i >= k) a = Mathf.Min(a, foot[i - k]); if (i + k <= m) b = Mathf.Min(b, foot[i + k]); } full[i] = Mathf.Max(a, b); }
            for (int from = 0; from < m;)
            {
                int to = from; while (to < m && Mathf.Abs(full[to + 1] - full[to]) < 30) to++; float s0 = from == 0 ? 0 : end * (from - 0.5f) / m, s1 = to == m ? end : end * (to + 0.5f) / m, long_ = s1 - s0; int first = from, last = to; from = to + 1; if (long_ < 50) continue; int pieces = Mathf.Max(1, Mathf.RoundToInt(long_ / wide)); for (int p = 0; p < pieces; p++)
                {
                    /* also where the next one only ends on another height the curtain goes on above */ bool left = p > 0 || first > 0, right = p + 1 < pieces || last < m; const int K = FallWay.Grain; float each = long_ / pieces, a = s0 + each * (p - (left ? Over : 0)), b = s0 + each * (p + 1 + (right ? Over : 0)), high = 0; var ways = new List<(float y, float d)>[K + 1]; var c = new Vector3[K + 1]; var o = new Vector3[K + 1]; var low = new float[K + 1]; for (int x = 0; x <= K; x++) { float s = Mathf.Lerp(a, b, (float)x / K); ways[x] = Cut(s, out c[x], out o[x]); float f = Mathf.Clamp(s / end * m, first, last); int i = Mathf.Min((int)f, last - 1 < first ? first : last - 1); low[x] = Mathf.Lerp(full[i], full[Mathf.Min(last, i + 1)], f - i); high += (c[x].y - low[x]) / (K + 1); }
                    if (high < 14) continue; int N = Mathf.Clamp(Mathf.RoundToInt(high / 20), 5, 170); var grid = new Vector3[(N + 1) * (K + 1)]; for (int x = 0; x <= K; x++) { List<(float y, float d)> l = ways[x]; int i = 0; for (int y = 0; y <= N; y++) { float h = Mathf.Lerp(c[x].y, low[x], (float)y / N); while (i + 2 < l.Count && l[i + 1].y > h) i++; float d = l.Count < 2 ? 0 : Mathf.Lerp(l[i].d, l[i + 1].d, Mathf.InverseLerp(l[i].y, l[i + 1].y, h)); Vector3 q = c[x] + o[x] * d; q.y = h; grid[y * (K + 1) + x] = q; } }
                    var found = new Found { Wide = b - a, Long = high, High = high, Area = (b - a) * high, Plumb = whole.y < whole.magnitude * 0.05f, Joined = (left ? 1 : 0) | (right ? 2 : 0), Cut = true }; Smooth(grid, N, whole, found); all.Add(found);
                }
            }
        }
    }
}
