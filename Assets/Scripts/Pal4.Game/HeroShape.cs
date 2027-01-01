// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Rounder bodies. Every edge of the original becomes a curve that leaves its two corners at right angles to the direction the surface has there, and every triangle a small curved patch between three of them (after Vlachos, Peters, Boyd and Mitchell, "Curved PN Triangles", 2001). The corners stay where they are, the bones and the pictures too. It is cut only as finely as the curves need it.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    public static class HeroShape
    {
        /// The corners of a body and its triangles, one list for each material.
        public sealed class Body { public Vector3[] V, N; public Vector2[] Uv; public BoneWeight[] W; public int[][] Subs; public int Triangles { get { int n = 0; foreach (int[] s in Subs) n += s.Length / 3; return n; } } }
        /* an edge ends up as this many pieces at most */ const int Most = 8; /* corners closer than this are one */ const float Near = 0.004f; /* from here on two corners hang on different bones */ public const float Joint = 0.3f;

        public static int[] Weld(IList<Vector3> v)
        {
            var id = new int[v.Count]; var cells = new Dictionary<(int, int, int), List<int>>(); int n = 0; const float Cell = 0.05f; int F(float x) => Mathf.FloorToInt(x / Cell); for (int i = 0; i < v.Count; i++)
            {
                int x = F(v[i].x), y = F(v[i].y), z = F(v[i].z), got = -1; bool edge(float p) { float q = p / Cell - Mathf.Floor(p / Cell); return q < 0.1f || q > 0.9f; } int r = edge(v[i].x) || edge(v[i].y) || edge(v[i].z) ? 1 : 0; for (int a = -r; a <= r && got < 0; a++) for (int b = -r; b <= r && got < 0; b++) for (int c = -r; c <= r && got < 0; c++) if (cells.TryGetValue((x + a, y + b, z + c), out List<int> l)) foreach (int k in l) if ((v[k] - v[i]).sqrMagnitude < Near * Near) { got = id[k]; break; }
                if (got < 0) { got = n++; if (!cells.TryGetValue((x, y, z), out List<int> l)) cells[(x, y, z)] = l = new List<int>(); l.Add(i); } id[i] = got;
            }
            return id;
        }
        static long Key(int a, int b) => (long)a << 32 | (uint)b;
        /// How different two corners hang on the bones: 0 the same, 2 on others altogether.
        public static float Apart(BoneWeight a, BoneWeight b)
        {
            float Of(BoneWeight w, int bone) => (w.boneIndex0 == bone ? w.weight0 : 0) + (w.boneIndex1 == bone ? w.weight1 : 0) + (w.boneIndex2 == bone ? w.weight2 : 0) + (w.boneIndex3 == bone ? w.weight3 : 0); float d = 0; void Add(BoneWeight w, float s) { foreach (var (i, x) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) }) if (x > 0) d += Mathf.Max(0, x - (s > 0 ? Of(b, i) : Of(a, i))); } Add(a, 1); Add(b, -1); return d;
        }
        static BoneWeight Blend(BoneWeight a, BoneWeight b, BoneWeight c, float x, float y, float z, int[] ids, float[] much)
        {
            int n = 0; void Add(int bone, float w) { if (w <= 0) return; for (int i = 0; i < n; i++) if (ids[i] == bone) { much[i] += w; return; } ids[n] = bone; much[n++] = w; } void All(BoneWeight w, float s) { if (s <= 0) return; Add(w.boneIndex0, w.weight0 * s); Add(w.boneIndex1, w.weight1 * s); Add(w.boneIndex2, w.weight2 * s); Add(w.boneIndex3, w.weight3 * s); } All(a, x); All(b, y); All(c, z);
            for (int i = 0; i < 4 && i < n; i++) { int best = i; for (int k = i + 1; k < n; k++) if (much[k] > much[best]) best = k; (ids[i], ids[best]) = (ids[best], ids[i]); (much[i], much[best]) = (much[best], much[i]); } for (int i = n; i < 4; i++) { ids[i] = 0; much[i] = 0; } float sum = Mathf.Max(1e-6f, much[0] + much[1] + much[2] + much[3]); return new BoneWeight { boneIndex0 = ids[0], boneIndex1 = ids[1], boneIndex2 = ids[2], boneIndex3 = ids[3], weight0 = much[0] / sum, weight1 = much[1] / sum, weight2 = much[2] / sum, weight3 = much[3] / sum };
        }
        /// One piece of the original and how far its patch leaves it: nothing at the corners, the most in the middle.
        struct Patch
        {
            public Vector3 A, B, C, N, D01, D10, D12, D21, D20, D02, Mid; public int P, Q, R; public float Twice, HemA, HemB, HemC;
            public Vector3 Off(float x, float y, float z) => (D01 * x + D10 * y) * (3 * x * y) + (D12 * y + D21 * z) * (3 * y * z) + (D20 * z + D02 * x) * (3 * z * x) + Mid * (6 * x * y * z);
        }
        /// What lies close under or over something else stays on its side of it, however far the two curve: the arm in its sleeve, the lining of a collar. Where the lower one would come out further than the upper one it goes along with it, and the other way round.
        sealed class Layers
        {
            const float Cell = 1.5f, Reach = 1, Hem = 0.3f, Share = 0.4f; readonly Patch[] _all; readonly Dictionary<(int, int, int), List<int>> _near = new Dictionary<(int, int, int), List<int>>(); static int F(float x) => Mathf.FloorToInt(x / Cell);
            public Layers(Patch[] all) { _all = all; for (int i = 0; i < all.Length; i++) { ref Patch p = ref all[i]; if (p.Twice < 1e-6f) continue; Vector3 lo = Vector3.Min(p.A, Vector3.Min(p.B, p.C)), hi = Vector3.Max(p.A, Vector3.Max(p.B, p.C)); for (int x = F(lo.x - Reach); x <= F(hi.x + Reach); x++) for (int y = F(lo.y - Reach); y <= F(hi.y + Reach); y++) for (int z = F(lo.z - Reach); z <= F(hi.z + Reach); z++) { if (!_near.TryGetValue((x, y, z), out List<int> l)) _near[(x, y, z)] = l = new List<int>(); l.Add(i); } } }
            /// at: a place of piece own, n: where its surface looks to, off: how far it would go from there.
            public Vector3 Hold(int own, Vector3 at, Vector3 n, Vector3 off)
            {
                if (!_near.TryGetValue((F(at.x), F(at.y), F(at.z)), out List<int> l)) return off; float most = float.MaxValue, least = float.MinValue; ref Patch me = ref _all[own]; foreach (int i in l)
                {
                    if (i == own) continue; ref Patch p = ref _all[i]; float turn = Vector3.Dot(n, p.N); if (Mathf.Abs(turn) < 0.25f) continue; float far = Vector3.Dot(p.A - at, p.N) / turn, gap = Mathf.Abs(far); if (gap > Reach || gap < 1e-4f) continue; Vector3 h = at + n * far; float x = Vector3.Dot(Vector3.Cross(p.C - p.B, h - p.B), p.N) / p.Twice, y = Vector3.Dot(Vector3.Cross(p.A - p.C, h - p.C), p.N) / p.Twice, z = 1 - x - y;
                    /* a little beyond its border it counts as well, but not for what hangs together with it */ bool joined = p.P == me.P || p.P == me.Q || p.P == me.R || p.Q == me.P || p.Q == me.Q || p.Q == me.R || p.R == me.P || p.R == me.Q || p.R == me.R; if (joined || gap < 0.03f ? x < 0 || y < 0 || z < 0 : x < -p.HemA || y < -p.HemB || z < -p.HemC) continue; if (x < 0 || y < 0 || z < 0) { x = Mathf.Max(0, x); y = Mathf.Max(0, y); z = Mathf.Max(0, z); float sum = x + y + z; x /= sum; y /= sum; z /= sum; }
                    float its = Vector3.Dot(p.Off(x, y, z), n); if (far > 0) most = Mathf.Min(most, Mathf.Max(its, 0) + gap * Share); else least = Mathf.Max(least, Mathf.Min(its, 0) - gap * Share);
                }
                float mine = Vector3.Dot(off, n); return off + n * (Mathf.Clamp(mine, least, most) - mine);
            }
            public static float Border(float twice, float edge) => Hem * edge / Mathf.Max(1e-6f, twice);
        }
        /// Any thread. fine: how far a cut may stay away from its curve, 0 for no cuts, only smooth light. skin: materials whose light is evened out as well, as on a face. straight: pieces that stay as they are, by their numbers when all are put in the order of their corners. taut: pieces of cloth whose edges stay straight where they run from one bone to the next: cut there, a long piece bends otherwise than the one beside it, and gets creases.
        public static Body Round(Body b, bool[] skin, float fine, HashSet<int> straight = null, HashSet<int> taut = null)
        {
            int n = b.V.Length; int[] id = Weld(b.V); int places = 0; foreach (int i in id) places = Mathf.Max(places, i + 1); var at = new Vector3[places]; var hang = new BoneWeight[places]; for (int i = n - 1; i >= 0; i--) { at[id[i]] = b.V[i]; hang[id[i]] = b.W[i]; }
            /* directions: corners in one place that look nearly the same way share one, so that no seam of the picture shows; the two sides of a cloth and sharp edges keep their own */ var groups = new List<(Vector3 sum, List<int> of)>[places]; var used = new bool[n]; foreach (int[] s in b.Subs) foreach (int i in s) used[i] = true; for (int i = 0; i < n; i++) { if (!used[i]) continue; List<(Vector3 sum, List<int> of)> l = groups[id[i]] ?? (groups[id[i]] = new List<(Vector3, List<int>)>()); int g = l.FindIndex(q => Vector3.Dot(q.sum.normalized, b.N[i]) > 0.42f); if (g < 0) l.Add((b.N[i], new List<int> { i })); else { l[g].of.Add(i); l[g] = (l[g].sum + b.N[i], l[g].of); } } var dir = (Vector3[])b.N.Clone(); foreach (var l in groups) if (l != null) foreach (var g in l) { Vector3 d = g.sum.normalized; if (d.sqrMagnitude > 0.5f) foreach (int i in g.of) dir[i] = d; }
            /* the ends of a cloth: how many pieces meet at an edge, back and front counted once */ var seen = new HashSet<(int, int, int)>(); var meet = new Dictionary<long, int>(); foreach (int[] s in b.Subs) for (int i = 0; i + 2 < s.Length; i += 3) { int x = id[s[i]], y = id[s[i + 1]], z = id[s[i + 2]]; if (x == y || y == z || z == x) continue; int lo = Math.Min(x, Math.Min(y, z)), hi = Math.Max(x, Math.Max(y, z)); if (!seen.Add((lo, x + y + z - lo - hi, hi))) continue; foreach (var (p, q) in new[] { (x, y), (y, z), (z, x) }) { long k = Key(Math.Min(p, q), Math.Max(p, q)); meet.TryGetValue(k, out int c); meet[k] = c + 1; } }
            var ends = new List<int>[places]; foreach (var e in meet) if (e.Value == 1) { int p = (int)(e.Key >> 32), q = (int)(e.Key & 0xffffffff); (ends[p] ?? (ends[p] = new List<int>())).Add(q); (ends[q] ?? (ends[q] = new List<int>())).Add(p); } var rim = new Vector3[places]; for (int i = 0; i < places; i++) if (ends[i] != null && ends[i].Count == 2) { Vector3 u = (at[i] - at[ends[i][0]]).normalized, v = (at[ends[i][1]] - at[i]).normalized; if (Vector3.Dot(u, v) > 0.42f) rim[i] = (u + v).normalized; }
            /* where each edge leaves its corner; all pieces that meet there have a say, so that no gap opens between them */ var lead = new Dictionary<long, (Vector3 sum, int n)>(); /* wide: how far the piece reaches from this edge; nothing curves out further than it is wide, or a pin in the hair becomes a leaf */ void Lead(int i, int j, float wide) { int p = id[i], q = id[j]; if (p == q) return; Vector3 way = at[q] - at[p], c; bool end = meet.TryGetValue(Key(Math.Min(p, q), Math.Max(p, q)), out int m) && m == 1; if (end && rim[p] != Vector3.zero) { float d = Vector3.Dot(rim[p], way); c = at[p] + rim[p] * (Mathf.Sign(d) * way.magnitude / 3); } else c = at[p] + (way - Mathf.Clamp(Vector3.Dot(way, dir[i]), -wide, wide) * dir[i]) / 3; long k = Key(p, q); lead.TryGetValue(k, out var l); lead[k] = (l.sum + c, l.n + 1); } foreach (int[] s in b.Subs) for (int i = 0; i + 2 < s.Length; i += 3) { float twice = Vector3.Cross(b.V[s[i + 1]] - b.V[s[i]], b.V[s[i + 2]] - b.V[s[i]]).magnitude; for (int k = 0; k < 3; k++) { int p = s[i + k], q = s[i + (k + 1) % 3]; float wide = twice / Mathf.Max(1e-4f, Vector3.Distance(b.V[p], b.V[q])); Lead(p, q, wide); Lead(q, p, wide); } }
            var stiff = new HashSet<long>(); if (straight != null && straight.Count > 0 || taut != null && taut.Count > 0) { var order = new List<(int, int, int)>(); foreach (int[] s in b.Subs) for (int i = 0; i + 2 < s.Length; i += 3) { int lo = Math.Min(s[i], Math.Min(s[i + 1], s[i + 2])), hi = Math.Max(s[i], Math.Max(s[i + 1], s[i + 2])); order.Add((lo, s[i] + s[i + 1] + s[i + 2] - lo - hi, hi)); } order.Sort(); void Hold(HashSet<int> which, float least) { if (which != null) foreach (int k in which) if (k < order.Count) { int x = id[order[k].Item1], y = id[order[k].Item2], z = id[order[k].Item3]; foreach (var (p, q) in new[] { (x, y), (y, z), (z, x) }) if (Apart(hang[p], hang[q]) >= least) stiff.Add(Key(Math.Min(p, q), Math.Max(p, q))); } } Hold(straight, 0); Hold(taut, Joint); }
            Vector3 Led(int p, int q) => stiff.Contains(Key(Math.Min(p, q), Math.Max(p, q))) ? (at[p] * 2 + at[q]) / 3 : lead.TryGetValue(Key(p, q), out var l) ? l.sum / l.n : at[p]; var cuts = new Dictionary<long, int>(); int Cuts(int p, int q)
            {
                if (p == q || fine <= 0) return 1; if (p > q) (p, q) = (q, p); long k = Key(p, q); if (stiff.Contains(k)) return 1; if (cuts.TryGetValue(k, out int c)) return c; float off = ((at[p] + 3 * Led(p, q) + 3 * Led(q, p) + at[q]) / 8 - (at[p] + at[q]) / 2).magnitude, joint = Apart(hang[p], hang[q]), far = Vector3.Distance(at[p], at[q]); c = 1; while (c < Most && off / (c * c) > fine) c *= 2; if (far > 0.8f) c = Math.Max(c, joint > 0.9f ? 4 : joint > Joint ? 2 : 1); return cuts[k] = c;
            }
            var V = new List<Vector3>(n * 5); var N = new List<Vector3>(n * 5); var U = new List<Vector2>(n * 5); var W = new List<BoneWeight>(n * 5); var corner = new int[n]; for (int i = 0; i < n; i++) corner[i] = -1; var between = new Dictionary<(int, int, int), int>(); /* what lies on an edge lies there for everybody who shares it, to the last digit: otherwise light comes through */ var shared = new Dictionary<(int, int, int), (Vector3 v, BoneWeight w)>(); var ids = new int[12]; var much = new float[12]; var subs = new int[b.Subs.Length][]; var own = new Dictionary<int, int>();
            var all = new Patch[b.Triangles]; int piece = 0; foreach (int[] s in b.Subs) for (int f = 0; f + 2 < s.Length; f += 3)
            {
                int a = id[s[f]], c = id[s[f + 1]], e = id[s[f + 2]]; Vector3 p0 = at[a], p1 = at[c], p2 = at[e], cross = Vector3.Cross(p1 - p0, p2 - p0), mid = (Led(a, c) + Led(c, a) + Led(c, e) + Led(e, c) + Led(e, a) + Led(a, e)) / 6; float twice = cross.magnitude;
                all[piece++] = new Patch { A = p0, B = p1, C = p2, P = a, Q = c, R = e, N = twice > 0 ? cross / twice : Vector3.zero, Twice = twice, D01 = Led(a, c) - (p0 * 2 + p1) / 3, D10 = Led(c, a) - (p1 * 2 + p0) / 3, D12 = Led(c, e) - (p1 * 2 + p2) / 3, D21 = Led(e, c) - (p2 * 2 + p1) / 3, D20 = Led(e, a) - (p2 * 2 + p0) / 3, D02 = Led(a, e) - (p0 * 2 + p2) / 3, Mid = (mid - (p0 + p1 + p2) / 3) * 1.5f, HemA = Layers.Border(twice, (p2 - p1).magnitude), HemB = Layers.Border(twice, (p0 - p2).magnitude), HemC = Layers.Border(twice, (p1 - p0).magnitude) };
            }
            var layers = fine > 0 ? new Layers(all) : null; piece = -1; for (int sub = 0; sub < subs.Length; sub++)
            {
                int[] s = b.Subs[sub]; var t = new List<int>(s.Length * 5); for (int f = 0; f + 2 < s.Length; f += 3)
                {
                    int i0 = s[f], i1 = s[f + 1], i2 = s[f + 2], a = id[i0], c = id[i1], e = id[i2]; int n01 = Cuts(a, c), n12 = Cuts(c, e), n20 = Cuts(e, a), /* inside it is cut only when all three edges are: what lies in the middle of a long piece between two bones would leave it otherwise */ most = Math.Min(n01, Math.Min(n12, n20)) == 1 ? 1 : Math.Max(n01, Math.Max(n12, n20)); int here = ++piece; own.Clear();
                    /* a place in the patch: three shares of eight */ int Point((int x, int y, int z) p)
                    {
                        int from = p.x == Most ? i0 : p.y == Most ? i1 : p.z == Most ? i2 : -1; if (from >= 0) { if (corner[from] < 0) { corner[from] = V.Count; V.Add(at[id[from]]); N.Add(dir[from]); U.Add(b.Uv[from]); W.Add(Apart(b.W[from], hang[id[from]]) < 0.02f ? hang[id[from]] : b.W[from]); } return corner[from]; }
                        int side = p.z == 0 ? 0 : p.x == 0 ? 1 : p.y == 0 ? 2 : -1, k0 = side == 0 ? i0 : side == 1 ? i1 : i2, k1 = side == 0 ? i1 : side == 1 ? i2 : i0, share = side == 0 ? p.y : side == 1 ? p.z : p.x; var edge = k0 < k1 ? (k0, k1, share) : (k1, k0, Most - share); int code = p.x * 81 + p.y * 9 + p.z, got; if (side >= 0 ? between.TryGetValue(edge, out got) : own.TryGetValue(code, out got)) return got;
                        float x = p.x / (float)Most, y = p.y / (float)Most, z = p.z / (float)Most; (int, int, int) place = side < 0 ? default : id[k0] < id[k1] ? (id[k0], id[k1], share) : (id[k1], id[k0], Most - share); bool known = shared.TryGetValue(place, out var s0) && side >= 0; got = V.Count; Vector3 look = (dir[i0] * x + dir[i1] * y + dir[i2] * z).normalized; if (known) V.Add(s0.v); else { ref Patch p1 = ref all[here]; Vector3 flat = p1.A * x + p1.B * y + p1.C * z; V.Add(flat + layers.Hold(here, flat, look, p1.Off(x, y, z))); } N.Add(look); U.Add(b.Uv[i0] * x + b.Uv[i1] * y + b.Uv[i2] * z); W.Add(known ? s0.w : Blend(b.W[i0], b.W[i1], b.W[i2], x, y, z, ids, much)); if (side >= 0 && !known) shared[place] = (V[got], W[got]); if (side >= 0) between[edge] = got; else own[code] = got; return got;
                    }
                    bool Cut((int x, int y, int z) p, (int x, int y, int z) q) { int far = Math.Max(Math.Abs(p.x - q.x), Math.Max(Math.Abs(p.y - q.y), Math.Abs(p.z - q.z))); int into = p.z == 0 && q.z == 0 ? n01 : p.x == 0 && q.x == 0 ? n12 : p.y == 0 && q.y == 0 ? n20 : most; return far > Most / into && ((p.x - q.x) & 1) == 0 && ((p.y - q.y) & 1) == 0 && ((p.z - q.z) & 1) == 0; } (int, int, int) Half((int x, int y, int z) p, (int x, int y, int z) q) => ((p.x + q.x) / 2, (p.y + q.y) / 2, (p.z + q.z) / 2);
                    void Tri((int x, int y, int z) p, (int x, int y, int z) q, (int x, int y, int z) r)
                    {
                        bool pq = Cut(p, q), qr = Cut(q, r), rp = Cut(r, p); int many = (pq ? 1 : 0) + (qr ? 1 : 0) + (rp ? 1 : 0); if (many == 0) { t.Add(Point(p)); t.Add(Point(q)); t.Add(Point(r)); return; } if (many == 3) { var u = Half(p, q); var v = Half(q, r); var w = Half(r, p); Tri(p, u, w); Tri(u, q, v); Tri(w, v, r); Tri(u, v, w); return; }
                        /* turned so that the cut edges come first */ if (many == 1) { if (qr) { Tri(q, r, p); return; } if (rp) { Tri(r, p, q); return; } var u = Half(p, q); Tri(p, u, r); Tri(u, q, r); return; } if (!pq) { Tri(q, r, p); return; } if (!qr) { Tri(r, p, q); return; } var m1 = Half(p, q); var m2 = Half(q, r); Tri(m1, q, m2); Tri(p, m1, m2); Tri(p, m2, r);
                    }
                    Tri((Most, 0, 0), (0, Most, 0), (0, 0, Most));
                }
                subs[sub] = t.ToArray();
            }
            var o = new Body { V = V.ToArray(), N = N.ToArray(), Uv = U.ToArray(), W = W.ToArray(), Subs = subs }; for (int k = 0; k < subs.Length; k++) if (skin != null && skin[k]) Even(o, subs[k], fine > 0 ? 5 : 1); return o;
        }
        /// Light glides over a face: the directions are evened out with those around them, the places stay.
        static void Even(Body b, int[] s, int turns)
        {
            var own = new List<int>(new HashSet<int>(s)); int[] id = Weld(own.ConvertAll(i => b.V[i])); int n = 0; foreach (int i in id) n = Math.Max(n, i + 1); var of = new Dictionary<int, int>(); for (int i = 0; i < own.Count; i++) of[own[i]] = id[i]; var dir = new Vector3[n]; for (int i = 0; i < own.Count; i++) dir[id[i]] += b.N[own[i]]; for (int i = 0; i < n; i++) dir[i] = dir[i].normalized; var pairs = new HashSet<long>(); for (int i = 0; i + 2 < s.Length; i += 3) for (int k = 0; k < 3; k++) { int p = of[s[i + k]], q = of[s[i + (k + 1) % 3]]; if (p != q) pairs.Add(Key(Math.Min(p, q), Math.Max(p, q))); }
            for (int turn = 0; turn < turns; turn++) { var sum = new Vector3[n]; foreach (long k in pairs) { int p = (int)(k >> 32), q = (int)(k & 0xffffffff); if (Vector3.Dot(dir[p], dir[q]) < 0.2f) continue; sum[p] += dir[q]; sum[q] += dir[p]; } for (int i = 0; i < n; i++) if (sum[i].sqrMagnitude > 1e-6f) dir[i] = (dir[i] * 0.45f + sum[i].normalized * 0.55f).normalized; } foreach (int i in own) if (Vector3.Dot(b.N[i], dir[of[i]]) > 0.2f) b.N[i] = dir[of[i]];
        }
    }
}
