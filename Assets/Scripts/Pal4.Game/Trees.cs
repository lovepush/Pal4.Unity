// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Fuller trees (packs with scene/trees): twigs are bent and get a second one across, trunks become round, crowns get depth and shade.
// The idea and the relief of the bark (Resources/Surfaces/Bark.bytes) come from Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0). There whole trees are exchanged
// for prepared models; this game has far more kinds of trees, so here every tree keeps its own shape, pictures and colours, and grows out of what is there.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    /// Marks a mesh that was not in the original: those who measure trees leave it out.
    public sealed class CrownFace : MonoBehaviour { }

    /// Works on copies, on other threads.
    sealed class Grower
    {
        public sealed class Piece
        {
            public MeshFilter From; public Mesh Was; public Vector3[] V; public Vector2[] Uv, Uv2; public Color32[] C; public int[] T; public bool Whole; public TreesFile.Twig Twig; public SceneGround.Picture Skin;
            /* what comes out: the mesh, and a second one with the crowns of whole trees */ public Shape Mesh, Crown; public Vector2 Bark; public bool Hangs; internal Vector2 Foot, Heart; internal List<Card> Cards = new List<Card>(); internal List<int> Rest = new List<int>(), Trunk = new List<int>();
        }
        public sealed class Shape { public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(), Uv2 = new List<Vector2>(); public readonly List<Color32> C = new List<Color32>(); public readonly List<int> T = new List<int>(); public int Add(Vector3 v, Vector3 n, Vector2 uv, Vector2 uv2, Color32 c) { V.Add(v); N.Add(n); Uv.Add(uv); Uv2.Add(uv2); C.Add(c); return V.Count - 1; } }
        /// A flat picture of a twig or a tree. A point of it lies at Mid + (u - Um) * U + (v - Vm) * W.
        internal sealed class Card { public Vector3 Mid, U, W; public Vector2 Lo, Hi, M, L, Lu, Lw; public readonly List<int> T = new List<int>(); public float Front, Back; public Vector4 C; public int Group; public Vector3 At(float u, float v) => Mid + U * (u - M.x) + W * (v - M.y); public float High => W.magnitude * (Hi.y - Lo.y); public float Wide => U.magnitude * (Hi.x - Lo.x); }

        readonly List<Piece> _all; readonly Collision _floor; readonly float _much; public int Twigs, Trunks, Crowns, Added; public string Times = ""; Shaper _round;
        public Grower(List<Piece> all, Collision floor, float much) { _all = all; _floor = floor; _much = much; }

        public void Work()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); void Tell(string s) { Times += $"{s} {clock.ElapsedMilliseconds} "; clock.Restart(); } var half = new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 2) };
            Parallel.ForEach(_all, half, Sort); Tell("sort"); var trunks = _all.Select(p => new Shaper.Piece { Kind = p.Trunk.Count > 0 ? Shaper.Kind.Round : Shaper.Kind.None, V = p.Trunk.Count > 0 ? p.V : new Vector3[0], T = p.Trunk.ToArray(), Uv = p.Uv, Uv2 = p.Uv2, C = p.C }).ToList(); _round = new Shaper(trunks, _floor, Mathf.Min(1.1f, _much), _much, 0); _round.Work(); Tell("trunks");
            foreach (Piece p in _all) Fill(p); Blur(); Tell("shade"); Parallel.For(0, _all.Count, half, k => Build(_all[k], trunks[k])); foreach (Piece p in _all) { if (p.Mesh != null) Added += (p.Mesh.T.Count - p.T.Length) / 3; if (p.Crown != null) Added += p.Crown.T.Count / 3; Twigs += p.Whole ? 0 : p.Cards.Count; Trunks += p.Trunk.Count / 3; } Tell("build");
        }

        /// Which triangles are twigs and which are bark, and which of them belong to one flat picture.
        void Sort(Piece p)
        {
            int n = p.V.Length; var place = new Dictionary<(int, int, int), int>(n); var id = new int[n]; for (int i = 0; i < n; i++) { var k = (Mathf.RoundToInt(p.V[i].x * 5), Mathf.RoundToInt(p.V[i].y * 5), Mathf.RoundToInt(p.V[i].z * 5)); if (!place.TryGetValue(k, out id[i])) place[k] = id[i] = place.Count; }
            var up = new int[place.Count]; for (int i = 0; i < up.Length; i++) up[i] = i; int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } var twig = new bool[p.T.Length / 3]; float bu = 0, bw = 0, ba = 0;
            for (int i = 0; i < twig.Length; i++)
            {
                Vector2 m = (p.Uv[p.T[i * 3]] + p.Uv[p.T[i * 3 + 1]] + p.Uv[p.T[i * 3 + 2]]) / 3; if (twig[i] = p.Whole || p.Twig.Has(m.x - Mathf.Floor(m.x), 1 - (m.y - Mathf.Floor(m.y)))) { int a = Top(id[p.T[i * 3]]); up[Top(id[p.T[i * 3 + 1]])] = a; up[Top(id[p.T[i * 3 + 2]])] = Top(a); continue; }
                for (int j = 0; j < 3; j++) p.Trunk.Add(p.T[i * 3 + j]); if (Flat(p, i, out Vector3 u, out Vector3 w, out float area)) { bu += u.magnitude * area; bw += w.magnitude * area; ba += area; }
            }
            if (ba > 0) p.Bark = new Vector2(bu, bw) / ba; var parts = new Dictionary<int, List<Card>>();
            for (int i = 0; i < twig.Length; i++)
            {
                if (!twig[i]) continue; int a = p.T[i * 3], b = p.T[i * 3 + 1], c = p.T[i * 3 + 2]; if (!Flat(p, i, out Vector3 u, out Vector3 w, out float area)) { p.Rest.Add(i); continue; } Vector2 q = (p.Uv[a] + p.Uv[b] + p.Uv[c]) / 3, cell = new Vector2(Mathf.Floor(q.x), Mathf.Floor(q.y)), mid = cell + (p.Whole ? new Vector2(0.5f, 0.5f) : new Vector2((p.Twig.Left + p.Twig.Right) / 2, 1 - (p.Twig.Top + p.Twig.Bottom) / 2)); Vector3 at = p.V[a] + u * (mid.x - p.Uv[a].x) + w * (mid.y - p.Uv[a].y);
                int top = Top(id[a]); if (!parts.TryGetValue(top, out List<Card> l)) parts[top] = l = new List<Card>(); float near = 0.02f * (u.magnitude + w.magnitude) + 0.3f; Card k = l.Find(o => (o.Mid - at).sqrMagnitude < near * near && (o.U - u).sqrMagnitude < 9 * near * near && (o.W - w).sqrMagnitude < 9 * near * near && (o.M - mid).sqrMagnitude < 0.01f);
                if (k == null) { k = new Card { Mid = at, U = u, W = w, M = mid, Lo = Vector2.one * 1e9f, Hi = Vector2.one * -1e9f, Group = top }; l.Add(k); p.Cards.Add(k); if (p.Uv2.Length == n) { Vector2 d1 = p.Uv[b] - p.Uv[a], d2 = p.Uv[c] - p.Uv[a], e1 = p.Uv2[b] - p.Uv2[a], e2 = p.Uv2[c] - p.Uv2[a]; float det = d1.x * d2.y - d2.x * d1.y; k.Lu = (e1 * d2.y - e2 * d1.y) / det; k.Lw = (e2 * d1.x - e1 * d2.x) / det; k.L = p.Uv2[a] + k.Lu * (mid.x - p.Uv[a].x) + k.Lw * (mid.y - p.Uv[a].y); } }
                k.T.Add(i); foreach (int v in new[] { a, b, c }) { k.Lo = Vector2.Min(k.Lo, p.Uv[v]); k.Hi = Vector2.Max(k.Hi, p.Uv[v]); Color32 e = p.C.Length == n ? p.C[v] : new Color32(255, 255, 255, 255); k.C += new Vector4(e.r, e.g, e.b, e.a); } if (area > 0) k.Front += area; else k.Back -= area;
            }
            // only whole rectangles are pictures of a twig; everything else stays as it is
            for (int i = p.Cards.Count - 1; i >= 0; i--) { Card k = p.Cards[i]; k.C /= k.T.Count * 3; float all = (k.Hi.x - k.Lo.x) * (k.Hi.y - k.Lo.y) * 2, has = Mathf.Max(k.Front, k.Back); if (all > 0 && has > all * 0.9f && has < all * 1.1f && k.High > 6 && k.Wide > 4) continue; p.Rest.AddRange(k.T); p.Cards.RemoveAt(i); }
        }
        /// How the picture runs over a triangle: the way of its two sides in the world.
        static bool Flat(Piece p, int i, out Vector3 u, out Vector3 w, out float area)
        {
            int a = p.T[i * 3], b = p.T[i * 3 + 1], c = p.T[i * 3 + 2]; Vector2 d1 = p.Uv[b] - p.Uv[a], d2 = p.Uv[c] - p.Uv[a]; area = d1.x * d2.y - d2.x * d1.y; u = w = default; if (Mathf.Abs(area) < 1e-6f) return false; Vector3 e1 = p.V[b] - p.V[a], e2 = p.V[c] - p.V[a]; u = (e1 * d2.y - e2 * d1.y) / area; w = (e2 * d1.x - e1 * d2.x) / area; return true;
        }

        // ---- how thick the leaves are around a point: for the shade inside of a crown and for the way its surface looks
        const float Cell = 32; Thickness _thick = new Thickness(); static long Box(Vector3 q) => Mixed.Of(Mathf.FloorToInt(q.x / Cell), Mathf.FloorToInt(q.y / Cell), Mathf.FloorToInt(q.z / Cell));
        void Put(Vector3 q, float area) { _thick.Add(Box(q), area / (Cell * Cell)); }
        void Fill(Piece p) { foreach (Card k in p.Cards) { if (p.Whole) continue; Vector2 s = k.Hi - k.Lo; float a = k.High * k.Wide * 0.55f / 9; for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++) Put(k.At(k.Lo.x + s.x * (x + 0.5f) / 3, k.Lo.y + s.y * (y + 0.5f) / 3), a); } if (p.Whole) foreach (Tree t in Trees(p)) foreach (Leaf l in t.Leaves) Put(l.At, l.Size.x * l.Size.y * 0.7f); }
        void Blur()
        {
            var o = new Thickness(); foreach (var kv in _thick.All()) { int x = Back(kv.Key >> 42), y = Back(kv.Key >> 21), z = Back(kv.Key); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) { float w = (i == 0 ? 0.5f : 0.25f) * (j == 0 ? 0.5f : 0.25f) * (k == 0 ? 0.5f : 0.25f); o.Add(Mixed.Of(x + i, y + j, z + k), kv.Value * w); } } _thick = o;
        }
        /// A number of 21 bits with its sign.
        static int Back(long part) => (int)((part & 0x1fffff) << 43 >> 43);
        float Thick(Vector3 q)
        {
            q = q / Cell - Vector3.one * 0.5f; int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y), z = Mathf.FloorToInt(q.z); float a = q.x - x, b = q.y - y, c = q.z - z, s = 0; for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) for (int k = 0; k < 2; k++) s += _thick[Mixed.Of(x + i, y + j, z + k)] * (i == 0 ? 1 - a : a) * (j == 0 ? 1 - b : b) * (k == 0 ? 1 - c : c); return s;
        }
        /// The part of the light that is left at a point, and the way out of the crown.
        float Shade(Vector3 q, out Vector3 way)
        {
            float above = 0; for (int i = 1; i <= 5; i++) above += Thick(q + new Vector3(i * 7, i * Cell * 0.9f, i * -5)); const float D = Cell * 0.8f; way = new Vector3(Thick(q - Vector3.right * D) - Thick(q + Vector3.right * D), Thick(q - Vector3.up * D) - Thick(q + Vector3.up * D), Thick(q - Vector3.forward * D) - Thick(q + Vector3.forward * D)); float m = way.magnitude; way = m < 1e-4f ? Vector3.up : (way / m + Vector3.up * 0.35f).normalized;
            return Mathf.Lerp(1, 0.7f + 0.3f * Mathf.Exp(-0.45f * above), Mathf.Min(1, _much));
        }
        static Color32 Dim(Vector4 c, float s) => new Color32((byte)Mathf.Min(255, c.x * s), (byte)Mathf.Min(255, c.y * s), (byte)Mathf.Min(255, c.z * s), (byte)Mathf.Min(255, c.w)); static Vector4 Of(Color32 c) => new Vector4(c.r, c.g, c.b, c.a);

        // ---- the new meshes
        void Build(Piece p, Shaper.Piece round)
        {
            if (p.Whole) { Crown(p); return; } Stalk(p, p.Hangs); var o = p.Mesh = new Shape(); int n = p.V.Length; bool two = p.Uv2.Length == n; var normal = new Vector3[n];
            // the trunk
            if (p.Trunk.Count > 0) { IList<Vector3> v = round.OV != null ? (IList<Vector3>)round.OV : p.V, look = round.OV != null ? (IList<Vector3>)round.ON : null; IList<int> t = round.OV != null ? (IList<int>)round.OT : round.T; if (look == null) { for (int i = 0; i + 2 < t.Count; i += 3) { Vector3 m = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); for (int j = 0; j < 3; j++) normal[t[i + j]] += m; } look = normal; } var to = new Dictionary<int, int>(); foreach (int i in t) { if (!to.TryGetValue(i, out int k)) { Vector4 c = round.OV != null && round.OC != null ? Of(round.OC[i]) : i < p.C.Length ? Of(p.C[i]) : Vector4.one * 255; to[i] = k = o.Add(v[i], look[i].normalized, round.OV != null ? round.OUv[i] : p.Uv[i], round.OV != null ? round.OUv2[i] : two ? p.Uv2[i] : p.Uv[i], Dim(c, 0.25f + 0.75f * Shade(v[i], out _))); } o.T.Add(k); } }
            void Raw(int i) { for (int j = 0; j < 3; j++) { int v = p.T[i * 3 + j]; float s = Shade(p.V[v], out Vector3 way); o.T.Add(o.Add(p.V[v], way, p.Uv[v], two ? p.Uv2[v] : p.Uv[v], Dim(v < p.C.Length ? Of(p.C[v]) : Vector4.one * 255, s))); } } foreach (int i in p.Rest) Raw(i);
            var crossed = p.Cards.GroupBy(k => k.Group).ToDictionary(g => g.Key, g => g.Count()); var first = new HashSet<int>();
            foreach (Card k in p.Cards)
            {
                if (!_round.Near(k.Mid)) { foreach (int i in k.T) Raw(i); continue; } var dice = new System.Random(Mathf.RoundToInt(k.Mid.x * 7 + k.Mid.y * 131 + k.Mid.z * 1009)); float R() => (float)dice.NextDouble(); bool whole = p.Twig.All || (k.Hi.x - k.Lo.x) > 0.75f * (p.Twig.Right - p.Twig.Left) && (k.Hi.y - k.Lo.y) > 0.6f * (p.Twig.Bottom - p.Twig.Top); float side = R() < 0.5f ? -1 : 1; Sheet(o, p, k, 0, 1, whole ? side : 0);
                if (whole && (crossed[k.Group] == 1 || first.Add(k.Group))) Sheet(o, p, k, (R() < 0.5f ? -1 : 1) * (58 + 26 * R()), 0.82f + 0.14f * R(), -side);
            }
        }
        /// Where the twig on a picture is held, and where the middle of its leaves is; both in shares of the picture, upwards.
        static void Stalk(Piece p, bool hangs)
        {
            float l = p.Twig.Left, r = p.Twig.Right, lo = 1 - p.Twig.Bottom, hi = 1 - p.Twig.Top; p.Foot = new Vector2((l + r) / 2, hangs ? hi : lo); p.Heart = new Vector2((l + r) / 2, (lo + hi) / 2); SceneGround.Picture s = p.Skin; if (s?.Px == null) return;
            int x0 = Mathf.CeilToInt(l * s.W), x1 = Mathf.Min(s.W, Mathf.FloorToInt(r * s.W)), y0 = Mathf.CeilToInt(lo * s.H), y1 = Mathf.Min(s.H, Mathf.FloorToInt(hi * s.H)); Vector2 all = Vector2.zero, side = all, end = all; int n = 0, m = 0, e = 0, last = -1; bool Full(int x, int y) => s.Px[y * s.W + x].a > 110;
            for (int k = 0; k < y1 - y0; k++) { int y = hangs ? y1 - 1 - k : y0 + k; for (int x = x0; x < x1; x++) { if (!Full(x, y)) continue; all += new Vector2(x, y); n++; if (last < 0) last = k; if (k < last + s.H / 32) { end += new Vector2(x, y); e++; } if (!hangs && x >= x1 - s.W / 40 && k < (y1 - y0) * 0.36f) { side += new Vector2(x, y); m++; } } } if (n == 0) return;
            var one = new Vector2(1f / s.W, 1f / s.H); p.Heart = Vector2.Scale(all / n, one); p.Foot = Vector2.Scale(m > 1 ? side / m : end / e, one); if ((p.Foot - p.Heart).magnitude < 0.1f) p.Foot = new Vector2((l + r) / 2, hangs ? hi : lo);
        }
        /// A bent twig: the picture on twelve triangles. A turned one stands across the first, on the same stalk.
        void Sheet(Shape o, Piece p, Card k, float turn, float size, float bend)
        {
            const int X = 2, Y = 3; Vector2 cell = new Vector2(Mathf.Floor(k.M.x), Mathf.Floor(k.M.y)); Vector3 foot = k.At(cell.x + p.Foot.x, cell.y + p.Foot.y), stalk = (k.At(cell.x + p.Heart.x, cell.y + p.Heart.y) - foot).normalized, face = Vector3.Cross(k.U, k.W).normalized; Quaternion by = Quaternion.AngleAxis(turn, stalk); Vector3 across = Vector3.Cross(face, stalk); float high = 1, wide = 1; for (int i = 0; i < 4; i++) { Vector3 d = k.At(i % 2 == 0 ? k.Lo.x : k.Hi.x, i < 2 ? k.Lo.y : k.Hi.y) - foot; high = Mathf.Max(high, Vector3.Dot(d, stalk)); wide = Mathf.Max(wide, Mathf.Abs(Vector3.Dot(d, across))); }
            face = by * face; float bow = Mathf.Min(high, wide * 2) * 0.17f * bend * size * Mathf.Min(1.3f, _much); int start = o.V.Count;
            for (int y = 0; y <= Y; y++) for (int x = 0; x <= X; x++)
            {
                float u = Mathf.Lerp(k.Lo.x, k.Hi.x, x / (float)X), v = Mathf.Lerp(k.Lo.y, k.Hi.y, y / (float)Y); Vector3 d = k.At(u, v) - foot; float t = Mathf.Clamp01(Vector3.Dot(d, stalk) / high), q = Vector3.Dot(d, across) / wide; Vector3 at = foot + by * d * size + face * (bow * (t * t * 1.1f - 0.25f * t + 0.4f * q * q * t)); if (bend != 0) at.y -= high * 0.05f * t * t; float s = Shade(at, out Vector3 way); Vector3 f = Vector3.Dot(face, way) < 0 ? -face : face;
                o.Add(at, (way * 0.75f + f * 0.25f).normalized, new Vector2(u, v), k.L + k.Lu * (u - k.M.x) + k.Lw * (v - k.M.y), Dim(k.C, s));
            }
            for (int y = 0; y < Y; y++) for (int x = 0; x < X; x++) { int i = start + y * (X + 1) + x; o.T.Add(i); o.T.Add(i + X + 1); o.T.Add(i + 1); o.T.Add(i + 1); o.T.Add(i + X + 1); o.T.Add(i + X + 2); }
        }

        // ---- pictures of whole trees, two of them across each other: the leaves of the picture are put around the trunk a second time, in small pieces
        struct Leaf { public Vector3 At, Out; public Vector2 Size, Lo, Hi; public float Turn; } sealed class Tree { public Vector4 C; public readonly List<Leaf> Leaves = new List<Leaf>(); } readonly Dictionary<Piece, List<Tree>> _trees = new Dictionary<Piece, List<Tree>>(); const int Net = 9;
        List<Tree> Trees(Piece p)
        {
            if (_trees.TryGetValue(p, out List<Tree> done)) return done; _trees[p] = done = new List<Tree>(); if (p.Skin?.Px == null || !Leafy(p.Skin, out float[,] full, out float stem)) return done;
            foreach (Card k in p.Cards)
            {
                if (Mathf.Abs(k.W.normalized.y) < 0.8f || k.Hi.x - k.Lo.x < 0.8f || k.Hi.y - k.Lo.y < 0.8f || k.High < 60) continue; Vector3 foot = k.At(Mathf.Floor(k.M.x) + stem, k.Lo.y); if (!_round.Near(foot)) continue; bool same = false; foreach (var (at, wide) in _feet) if ((at - foot).sqrMagnitude < wide * wide) { same = true; break; } if (same) continue; float big = k.Wide; _feet.Add((foot, big * 0.2f));
                var dice = new System.Random(Mathf.RoundToInt(foot.x * 7 + foot.z * 1009)); float R() => (float)dice.NextDouble(); var t = new Tree { C = k.C }; float cw = big / Net, ch = k.High / Net, v0 = k.Lo.y, upright = Mathf.Sign(k.W.y); for (int x = 0; x < Net; x++) for (int y = 0; y < Net; y++)
                {
                    if (full[x, y] < 0.3f) continue; float dx = (x + 0.5f) / Net - stem, r = Mathf.Abs(dx) * big; int many = r < big * 0.1f ? 1 : r < big * 0.26f ? 2 : 3; float turn = R() * 360;
                    for (int i = 0; i < many; i++) { float a = (turn + 360f * i / many + 50 * R()) * Mathf.Deg2Rad; Vector3 way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); float grow = 1.05f + 0.35f * R(); Vector2 mid = new Vector2(Mathf.Clamp((x + 0.5f) / Net, grow / Net, 1 - grow / Net), Mathf.Clamp((y + 0.5f) / Net, grow / Net, 1 - grow / Net)), half = Vector2.one * (grow / Net); t.Leaves.Add(new Leaf { At = foot + Vector3.up * ((y + 0.35f + 0.3f * R()) * ch) + way * (r * (0.55f + 0.4f * R())), Out = (way + Vector3.up * (0.1f + 0.5f * R())).normalized, Size = new Vector2(cw, ch) * grow * 2, Lo = mid - half, Hi = mid + half, Turn = 50 * (R() - 0.5f) }); }
                }
                if (t.Leaves.Count > 0) done.Add(t);
            }
            return done;
        }
        readonly List<(Vector3, float)> _feet = new List<(Vector3, float)>();
        /// Which parts of the picture of a tree are its crown, and where its trunk stands. Grass at its foot does not count.
        static bool Leafy(SceneGround.Picture s, out float[,] full, out float stem)
        {
            full = new float[Net, Net]; int w = s.W, h = s.H; var has = new int[h]; var mid = new float[h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (s.Px[y * w + x].a > 100) { has[y]++; mid[y] += x; } int most = has.Skip(h / 4).Max(); stem = 0.5f; if (most < w / 5) return false;
            int thin = h / 12; for (int y = h / 20; y < h / 2; y++) if (has[y] > 0 && has[y] < has[thin] || has[thin] == 0) thin = y; if (has[thin] > 0) stem = mid[thin] / has[thin] / w; if (stem < 0.25f || stem > 0.75f) stem = 0.5f; int low = thin; while (low < h && has[low] < most * 0.4f) low++;
            for (int y = low; y < h; y++) for (int x = 0; x < w; x++) if (s.Px[y * w + x].a > 100) full[Mathf.Min(Net - 1, x * Net / w), Mathf.Min(Net - 1, y * Net / h)]++; float cell = w * h / (float)(Net * Net); for (int x = 0; x < Net; x++) for (int y = 0; y < Net; y++) full[x, y] /= cell; return true;
        }
        void Crown(Piece p)
        {
            List<Tree> trees = Trees(p); if (trees.Count == 0) return; lock (_trees) Crowns += trees.Count; var o = p.Crown = new Shape();
            foreach (Tree t in trees) foreach (Leaf l in t.Leaves)
            {
                Vector3 right = Vector3.Cross(Vector3.up, l.Out).normalized, up = Vector3.Cross(l.Out, right); Quaternion q = Quaternion.AngleAxis(l.Turn, l.Out); right = q * right * (l.Size.x / 2); up = q * up * (l.Size.y / 2); float s = Shade(l.At, out Vector3 way); Vector3 n = (way + l.Out * 0.5f).normalized; int mid = o.Add(l.At + l.Out * (l.Size.x * 0.12f), n, (l.Lo + l.Hi) / 2, Vector2.zero, Dim(t.C, s)); Color32 rim = Dim(t.C, s); rim.a = 50;
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4, x = Mathf.Cos(a), y = Mathf.Sin(a); Vector3 at = l.At + right * x + up * y; o.Add(at, n, new Vector2(Mathf.Lerp(l.Lo.x, l.Hi.x, x / 2 + 0.5f), Mathf.Lerp(l.Lo.y, l.Hi.y, y / 2 + 0.5f)), Vector2.zero, rim); } for (int i = 0; i < 8; i++) { o.T.Add(mid); o.T.Add(mid + 1 + i); o.T.Add(mid + 1 + (i + 1) % 8); }
            }
        }
    }

    /// The trees of one place.
    public sealed class SceneTrees : MonoBehaviour
    {
        static readonly Dictionary<string, TreesFile> Files = new Dictionary<string, TreesFile>(); static readonly Dictionary<MeshFilter, Mesh> Was = new Dictionary<MeshFilter, Mesh>(); static readonly int CrispId = Shader.PropertyToID("_Crisp"), TwigId = Shader.PropertyToID("_Twig"), RunId = Shader.PropertyToID("_BarkRun"); static Texture2D _bark;
        SceneView _scene; string _key = ""; int _turn; readonly List<(MeshFilter f, Mesh was, Mesh now)> _done = new List<(MeshFilter, Mesh, Mesh)>(); readonly List<Material> _set = new List<Material>(); readonly List<GameObject> _crowns = new List<GameObject>(); readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>(); public int Added { get; private set; } public int Count { get; private set; } public float Took { get; private set; } /* for tests: where the twigs are */ internal readonly List<Vector3> Spots = new List<Vector3>();
        /// The mesh as the original has it: for those who look for trees.
        internal static Mesh Plain(MeshFilter f) => f != null && Was.TryGetValue(f, out Mesh m) && m != null ? m : f?.sharedMesh;
        internal void Back() { foreach (var (f, was, now) in _done) { if (f != null) { f.sharedMesh = was; Was.Remove(f); } Destroy(now); } _done.Clear(); foreach (Material m in _set) if (m != null) m.SetFloat(CrispId, 0); _set.Clear(); foreach (GameObject g in _crowns) if (g != null) { g.SetActive(false); g.transform.SetParent(null); Destroy(g); } _crowns.Clear(); foreach (UnityEngine.Object o in _own) Destroy(o); _own.Clear(); Added = Count = 0; }
        static void Pictures() { if (_bark != null) return; TextAsset a = Resources.Load<TextAsset>("Surfaces/Bark"); _bark = new Texture2D(256, 256, TextureFormat.R8, true, true) { name = "bark", wrapMode = TextureWrapMode.Mirror, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; if (a != null && a.dataSize == 65536) { _bark.SetPixelData(a.bytes, 0); Resources.UnloadAsset(a); } else { Debug.LogWarning("[trees] the relief of the bark is missing"); _bark.SetPixelData(Enumerable.Repeat((byte)128, 65536).ToArray(), 0); } _bark.Apply(true, true); Shader.SetGlobalTexture("_BarkRelief", _bark); }
        void Set(Material m, Vector4 twig, Vector4 run, float crisp = 1) { if (m == null || !m.HasProperty(CrispId)) return; m.SetFloat(CrispId, crisp); m.SetVector(TwigId, twig); m.SetVector(RunId, run); _set.Add(m); }

        /// Changes the trees as the packs say now. True when something is different from before.
        public IEnumerator Run(SceneView s, Action<bool> told)
        {
            _scene = s; string key = ""; TreesFile file = SceneSurfaces.Ask(PackFiles.Trees, s, Files, TreesFile.Parse, ref key); if (key == _key) { told(false); yield break; } _key = key; int turn = ++_turn; Back(); s.Grown = ""; if (file == null) { told(true); yield break; } Pictures(); float from = Time.realtimeSinceStartup, slice = from; var pieces = new List<Grower.Piece>(); var skins = new Dictionary<Texture, SceneGround.Picture>(); var copies = new List<IEnumerator>();
            foreach (string layer in new[] { "world", "clip", "clipNA", "trans" })
            {
                Transform l = s.transform.Find(layer); if (l == null) continue; UvAnimator flows = l.GetComponent<UvAnimator>(); foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool twig = file.Twigs.TryGetValue(r.name, out TreesFile.Twig area), whole = !twig && file.Whole.Has(r.name); if (!twig && !whole || r.GetComponent<WaterFace>() != null || flows != null && flows.Drives(r.sharedMaterial) || !r.sharedMaterial.IsKeywordEnabled("_PAL4_CLIP")) continue; MeshFilter f = r.GetComponent<MeshFilter>(); Mesh m = f?.sharedMesh; if (m == null) continue; var p = new Grower.Piece { From = f, Was = m, V = m.vertices, Uv = m.uv, Uv2 = m.uv2, C = m.colors32, T = m.triangles, Twig = area, Whole = whole, Hangs = r.name.StartsWith("yangliu", StringComparison.OrdinalIgnoreCase) }; if (p.Uv.Length != p.V.Length || p.T.Length == 0) continue;
                    { Texture t = r.sharedMaterial.GetTexture("_MainTex"); if (t == null) continue; if (!skins.TryGetValue(t, out p.Skin)) { skins[t] = p.Skin = new SceneGround.Picture(); IEnumerator c = SceneGround.Copy(t, 128, p.Skin); c.MoveNext(); copies.Add(c); } } pieces.Add(p); if (Time.realtimeSinceStartup - slice > s.Slice) { yield return null; slice = Time.realtimeSinceStartup; }
                }
            }
            SceneGround.Hurry(s, copies); foreach (IEnumerator c in copies) while (c.MoveNext()) yield return null; if (pieces.Count == 0) { told(true); yield break; } var work = new Grower(pieces, s.Floor, file.Strength); Task job = Task.Run(work.Work); while (!job.IsCompleted) yield return null; if (this == null || turn != _turn) { told(false); yield break; } if (job.IsFaulted) { Debug.LogException(job.Exception.GetBaseException()); told(true); yield break; } slice = Time.realtimeSinceStartup;
            Mesh Make(Grower.Shape o, string name, bool two) { var m = new Mesh { name = name, indexFormat = o.V.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(o.V); m.SetNormals(o.N); m.SetColors(o.C); m.SetUVs(0, o.Uv); if (two) m.SetUVs(1, o.Uv2); m.SetTriangles(o.T, 0); m.RecalculateBounds(); return m; }
            foreach (Grower.Piece p in pieces)
            {
                if (p.From == null) continue; MeshRenderer r = p.From.GetComponent<MeshRenderer>(); PlantFace face = r.GetComponent<PlantFace>(); Vector4 twig = p.Whole ? new Vector4(0, 0, 1, 1) : new Vector4(p.Twig.Left, p.Twig.Top, p.Twig.Right, p.Twig.Bottom), run = new Vector4(p.Bark.x / 46, p.Bark.y / 90, 0, 0); if (p.Mesh != null && p.Mesh.T.Count > 0 && ReferenceEquals(p.From.sharedMesh, p.Was)) { Mesh was = p.From.sharedMesh, now = Make(p.Mesh, was.name, p.Uv2.Length == p.V.Length); _done.Add((p.From, was, now)); Was[p.From] = was; p.From.sharedMesh = now; }
                if (face != null) { Set(face.Plain, twig, run); Set(face.Moved, twig, run); } else Set(r.sharedMaterial, twig, run);
                if (p.Crown != null) { var g = new GameObject(r.name) { layer = r.gameObject.layer }; g.transform.SetParent(r.transform.parent, false); g.AddComponent<CrownFace>(); Mesh m = Make(p.Crown, r.name, false); g.AddComponent<MeshFilter>().sharedMesh = m; var x = new Material(face != null ? face.Plain : r.sharedMaterial) { renderQueue = 2450 }; x.SetFloat("_Cutoff", 0.4f); x.SetFloat("_SrcBlend", 1); x.SetFloat("_DstBlend", 0); x.SetFloat("_ZWrite", 1); x.SetFloat("_Cull", 0); x.SetShaderPassEnabled("Pal4Soft", false); foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors" }) x.SetShaderPassEnabled(pass, true); MeshRenderer q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = x; q.shadowCastingMode = ShadowCastingMode.On; q.receiveShadows = true; Set(x, twig, run, 2); _own.Add(m); _own.Add(x); _crowns.Add(g); }
                if (Time.realtimeSinceStartup - slice > s.Slice) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            Spots.Clear(); foreach (Grower.Piece p in pieces) foreach (Grower.Card k in p.Cards) Spots.Add(k.Mid); Added = work.Added; Count = work.Twigs + work.Crowns; s.Grown = key; Took = Time.realtimeSinceStartup - from; Debug.Log($"[trees] {s.World}/{s.Scene}: {_done.Count} meshes, {work.Twigs} twigs, {work.Trunks} triangles of trunks, {work.Crowns} crowns, {Added} more triangles, {work.Times}all {Took * 1000:0} ms"); told(true);
        }
        /// The same later. The wind and the surfaces look at the new meshes again.
        public void Again() { if (_scene != null && isActiveAndEnabled) StartCoroutine(Later()); }
        IEnumerator Later() { SceneView s = _scene; s.Jobs++; bool other = false; yield return Run(s, o => other = o); s.Jobs--; if (!other || s != SceneView.Live) yield break; if (s.Wind != null) s.Wind.Again(); if (s.Surfaces != null) s.Surfaces.Again(); }
        void OnDestroy() { foreach (var (f, was, now) in _done) { Was.Remove(f); Destroy(was); Destroy(now); } foreach (UnityEngine.Object o in _own) Destroy(o); }
    }
}
