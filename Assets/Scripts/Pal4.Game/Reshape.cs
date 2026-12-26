// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Rounder hills and mountains (packs with scene/landform), broken edges of rocks and worn edges of buildings (packs with scene/geometry).
// The ideas come from Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0); there most shapes are prepared beforehand, here they are worked out for every place while it loads.
// What people walk on, and every edge that meets something else, stays exactly where it was: feet do not sink in, and no gaps open.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// Works on copies, on other threads.
    sealed class Shaper
    {
        [Flags] public enum Kind { None = 0, Curve = 1, Rough = 2, Bevel = 4, /* trunks */ Round = 8 }
        public sealed class Piece { public Kind Kind; /* doors, stairs, houses: the land around them fits them and stays */ public bool Built; public Vector3[] V; /* worn edges only: how the walls looked before */ public Vector3[] N; public Vector2[] Uv, Uv2; public Color32[] C; public int[] T; /* what comes out; null: as it was */ public List<Vector3> OV; public List<Vector3> ON; public List<Vector2> OUv, OUv2; public List<Vector2> OEdge; public List<Color32> OC; public List<int> OT; }
        readonly List<Piece> _all; readonly Collision _floor; readonly float _curve, _rough, _bevel; readonly HashSet<long> _near = new HashSet<long>(Mixed.One); const float Step = 200; public int Added, Bent; /* leaves, vines, moss */ public readonly List<(Vector3[] v, int[] t)> Cards = new List<(Vector3[], int[])>(); /* doors and machines, which are not part of the land */ public readonly List<(Vector3[] v, int[] t)> Things = new List<(Vector3[], int[])>(); public string Times = ""; public float Most;
        public Shaper(List<Piece> all, Collision floor, float curve, float rough, float bevel) { _all = all; _floor = floor; _curve = curve; _rough = rough; _bevel = bevel; }

        // ---- corners of all meshes that are in the same place are one corner
        int[][] _id; readonly List<Vector3> _p = new List<Vector3>(); Vector3[] _n; float[] _even; bool[] _held; readonly Dictionary<long, Side> _sides = new Dictionary<long, Side>(Mixed.One); struct Side { public int Count; public bool Other; public Vector3 A, B; public Kind Kinds, Both; } static long Key(int a, int b) => a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
        /// Corners closer than this are the same one, also across the border of two boxes.
        int Same(Dictionary<long, int> place, Vector3 q)
        {
            const float Tie = 0.15f; int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y), z = Mathf.FloorToInt(q.z), x1 = Mathf.FloorToInt(q.x + Tie), y1 = Mathf.FloorToInt(q.y + Tie), z1 = Mathf.FloorToInt(q.z + Tie);
            for (int i = Mathf.FloorToInt(q.x - Tie); i <= x1; i++) for (int j = Mathf.FloorToInt(q.y - Tie); j <= y1; j++) for (int k = Mathf.FloorToInt(q.z - Tie); k <= z1; k++) if (place.TryGetValue(Box(i, j, k), out int first)) for (int n = first; n >= 0; n = _next[n]) if ((_p[n] - q).sqrMagnitude < Tie * Tie) return n;
            long at = Box(x, y, z); _next.Add(place.TryGetValue(at, out int old) ? old : -1); _p.Add(q); return place[at] = _p.Count - 1;
        }
        readonly List<int> _next = new List<int>(); static long Box(int x, int y, int z) => (long)(x & 0x1fffff) << 42 | (long)(y & 0x1fffff) << 21 | (long)(z & 0x1fffff);

        // ---- what lies close to a rock without being joined to it. Beside an open side that is stuck into it the rock does not go back, or light would come through; beside vines and moss it does not come out, or it would swallow them
        sealed class Cloud
        {
            readonly Dictionary<long, List<Vector3>> _all = new Dictionary<long, List<Vector3>>(Mixed.One); readonly float _hold, _reach, _apart; public Cloud(float hold, float reach, float apart) { _hold = hold; _reach = reach; _apart = apart * apart; }
            public void Add(Vector3 q) { long k = Box(Mathf.FloorToInt(q.x / _reach), Mathf.FloorToInt(q.y / _reach), Mathf.FloorToInt(q.z / _reach)); if (!_all.TryGetValue(k, out List<Vector3> l)) _all[k] = l = new List<Vector3>(); foreach (Vector3 o in l) if ((o - q).sqrMagnitude < _apart) return; l.Add(q); }
            /// How far a place may move: 0 beside such things, 1 away from them.
            public float Loose(Vector3 q)
            {
                float best = _reach * _reach; int x = Mathf.FloorToInt(q.x / _reach), y = Mathf.FloorToInt(q.y / _reach), z = Mathf.FloorToInt(q.z / _reach); for (int i = x - 1; i <= x + 1; i++) for (int j = y - 1; j <= y + 1; j++) for (int k = z - 1; k <= z + 1; k++) if (_all.TryGetValue(Box(i, j, k), out List<Vector3> l)) foreach (Vector3 o in l) best = Mathf.Min(best, (o - q).sqrMagnitude); return Mathf.SmoothStep(0, 1, (Mathf.Sqrt(best) - _hold) / (_reach - _hold));
            }
        }
        /* the first is wide because a face up to 62 long goes back as a whole when one of its corners does */ readonly Cloud _open = new Cloud(46, 90, 18), _cards = new Cloud(16, 48, 10), _built = new Cloud(85, 145, 36);
        void Touches()
        {
            const float Every = 20; void Open() { foreach (var kv in _sides) { if (kv.Value.Count == 2) continue; Vector3 a = _p[(int)(kv.Key >> 32)], b = _p[(int)(kv.Key & 0xffffffff)]; int n = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / Every), 1, 200); for (int i = 0; i <= n; i++) { Vector3 q = Vector3.Lerp(a, b, i / (float)n); if (Near(q)) _open.Add(q); } } }
            void Cover(Cloud to, Vector3[] v, int[] t, float every)
            {
                for (int i = 0; i + 2 < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]] - a, c = v[t[i + 2]] - a; if (!Near(a)) continue; int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(b.magnitude, c.magnitude) / every), 1, 40); for (int x = 0; x <= n; x++) for (int y = 0; x + y <= n; y++) to.Add(a + b * (x / (float)n) + c * (y / (float)n)); }
            }
            bool bent = false; foreach (Piece p in _all) bent |= (p.Kind & (Kind.Curve | Kind.Rough)) != 0; if (!bent) return; /* only what is bent asks for these; each of the three has a list of its own */ Parallel.Invoke(Open, () => { foreach (var (v, t) in Cards) Cover(_cards, v, t, Every); }, () => { foreach (Piece p in _all) if (p.Built) Cover(_built, p.V, p.T, 40); foreach (var (v, t) in Things) Cover(_built, v, t, 40); });
        }
        internal bool Near(Vector3 q) => _near.Contains(Mixed.Of(Mathf.FloorToInt(q.x / Step), Mathf.FloorToInt(q.z / Step)));

        public void Work()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); void Tell(string s) { Times += $"{s} {clock.ElapsedMilliseconds} "; clock.Restart(); }
            foreach (var (a, b, c) in _near.Count > 0 ? System.Linq.Enumerable.Empty<(Vector3, Vector3, Vector3)>() : _floor.Pieces()) { Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)); if ((hi.x - lo.x) * (hi.z - lo.z) > 4e8f) continue; const int M = 5; for (int x = Mathf.FloorToInt(lo.x / Step) - M; x <= Mathf.FloorToInt(hi.x / Step) + M; x++) for (int z = Mathf.FloorToInt(lo.z / Step) - M; z <= Mathf.FloorToInt(hi.z / Step) + M; z++) _near.Add(Mixed.Of(x, z)); }
            Tell("near"); var place = new Dictionary<long, int>(Mixed.One); _id = new int[_all.Count][]; for (int k = 0; k < _all.Count; k++) { Vector3[] v = _all[k].V; var id = _id[k] = new int[v.Length]; for (int i = 0; i < v.Length; i++) id[i] = Same(place, v[i]); }
            Tell("weld"); _n = new Vector3[_p.Count]; var total = new float[_p.Count]; _held = new bool[_p.Count]; _even = new float[_p.Count];
            for (int k = 0; k < _all.Count; k++)
            {
                Piece p = _all[k]; int[] id = _id[k]; for (int i = 0; i + 2 < p.T.Length; i += 3)
                {
                    int a = id[p.T[i]], b = id[p.T[i + 1]], c = id[p.T[i + 2]]; if (a == b || b == c || a == c) continue; Vector3 n = Vector3.Cross(_p[b] - _p[a], _p[c] - _p[a]); float big = n.magnitude; if (big < 1e-3f) continue; n /= big; /* a face without width only closes a side that is divided differently on both sides; bent it would become a bright line */ bool thin = big < 0.6f * Mathf.Max((_p[b] - _p[a]).magnitude, Mathf.Max((_p[c] - _p[b]).magnitude, (_p[a] - _p[c]).magnitude)); for (int j = 0; j < 3; j++) { int s = j == 0 ? a : j == 1 ? b : c, t = j == 0 ? b : j == 1 ? c : a, u = j == 0 ? c : j == 1 ? a : b; float angle = Vector3.Angle(_p[t] - _p[s], _p[u] - _p[s]); if (!thin) { _n[s] += n * angle; total[s] += angle; } if ((p.Kind & Kind.Bevel) == 0) _held[s] = true; _sides.TryGetValue(Key(s, t), out Side e); if (e.Count++ == 0) { e.A = n; e.Both = p.Kind; } else e.B = n; e.Kinds |= p.Kind; e.Both &= p.Kind; if (p.Kind == Kind.None || thin) e.Other = true; _sides[Key(s, t)] = e; }
                }
            }
            for (int i = 0; i < _n.Length; i++) { if (total[i] > 0) _even[i] = _n[i].magnitude / total[i]; _n[i] = _n[i].normalized; } Tell("sides"); Touches(); Tell("touch"); if (_bevel > 0) Corners(); Tell("corners"); float most = 0; object gate = new object();
            Parallel.For(0, _all.Count, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 2) }, k => { Piece p = _all[k]; if (p.Kind == Kind.None || p.T.Length == 0) return; var w = new Worker(this, p, _id[k]); if ((p.Kind & Kind.Bevel) != 0) w.Bevel(); else w.Bend(); if (w.Done) lock (gate) { Added += p.OT.Count / 3 - p.T.Length / 3; Bent += w.Moved; most = Mathf.Max(most, w.Most); } else p.OV = null; }); Most = most; Tell("work"); Normals(); Tell("normals"); if (Checked) Check();
        }

        /// The way the new faces look, the same on both sides of a seam.
        void Normals()
        {
            var place = new Shaper(_all, _floor, 0, 0, 0); var boxes = new Dictionary<long, int>(Mixed.One); var id = new int[_all.Count][]; var sum = new List<Vector3>(); bool Bent(Piece p) => p.OV != null && (p.Kind & Kind.Bevel) == 0;
            for (int k = 0; k < _all.Count; k++) { Piece p = _all[k]; if (!Bent(p)) continue; var own = id[k] = new int[p.OV.Count]; for (int i = 0; i < own.Length; i++) { int w = own[i] = place.Same(boxes, p.OV[i]); if (w == sum.Count) sum.Add(Vector3.zero); } for (int i = 0; i + 2 < p.OT.Count; i += 3) { int a = p.OT[i], b = p.OT[i + 1], c = p.OT[i + 2]; Vector3 m = Vector3.Cross(p.OV[b] - p.OV[a], p.OV[c] - p.OV[a]); sum[own[a]] += m; sum[own[b]] += m; sum[own[c]] += m; } }
            for (int k = 0; k < _all.Count; k++) { Piece p = _all[k]; if (!Bent(p)) continue; for (int i = 0; i < id[k].Length; i++) { Vector3 n = sum[id[k][i]].normalized; if (i < _id[k].Length) n = (n + _n[_id[k][i]]).normalized; if (n != Vector3.zero) p.ON[i] = n; } }
        }

        // ---- worn edges
        Vector3[] _shift; HashSet<long> _worn; const float Wide = 2.4f;
        /// Finds the outer edges between two walls, and how far their ends go inwards.
        void Corners()
        {
            _shift = new Vector3[_p.Count]; var count = new int[_p.Count]; _worn = new HashSet<long>(Mixed.One); var edges = new List<(int a, int b, Vector3 way)>();
            foreach (var kv in _sides)
            {
                Side s = kv.Value; if (s.Count != 2 || s.Other || (s.Kinds & Kind.Bevel) == 0 || (s.Kinds & ~Kind.Bevel) != 0) continue; float turn = Vector3.Dot(s.A, s.B); if (turn > 0.64f || turn < -0.64f) continue; int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffff); if ((_p[a] - _p[b]).sqrMagnitude < 26 * 26 || !Near((_p[a] + _p[b]) / 2)) continue; edges.Add((a, b, -(s.A + s.B).normalized));
            }
            // an edge is an outer one when the third corner of the face beside it lies behind the other face
            var third = new Dictionary<long, Vector3>(Mixed.One); var slim = new HashSet<long>(Mixed.One); for (int k = 0; k < _all.Count; k++) if ((_all[k].Kind & Kind.Bevel) != 0) { int[] t = _all[k].T, id = _id[k]; for (int i = 0; i + 2 < t.Length; i += 3) for (int j = 0; j < 3; j++) { int a = id[t[i + j]], b = id[t[i + (j + 1) % 3]], c = id[t[i + (j + 2) % 3]]; long e = Key(a, b); if (!third.ContainsKey(e)) third[e] = _p[c]; /* posts and boards of a few inches would lose half of their width */ if (!Slope(_p[a], _p[b], _p[c], out _, out _)) slim.Add(e); } }
            foreach (var (a, b, way) in edges) { long e = Key(a, b); if (slim.Contains(e) || !third.TryGetValue(e, out Vector3 c)) continue; Vector3 m = c - _p[a]; Side s = _sides[e]; Vector3 other = Mathf.Abs(Vector3.Dot(m, s.A)) > Mathf.Abs(Vector3.Dot(m, s.B)) ? s.A : s.B; if (Vector3.Dot(m, other) > -1) continue; _worn.Add(e); _shift[a] += way; _shift[b] += way; count[a]++; count[b]++; }
            for (int i = 0; i < _shift.Length; i++) _shift[i] = _held[i] || count[i] == 0 ? Vector3.zero : _shift[i] / count[i] * (Wide * 0.42f * _bevel);
            // where the slopes cut the other sides of their faces: the face beyond that side needs the same points, or a slit opens
            for (int k = 0; k < _all.Count; k++) if ((_all[k].Kind & Kind.Bevel) != 0) { int[] t = _all[k].T, id = _id[k]; for (int i = 0; i + 2 < t.Length; i += 3) for (int j = 0; j < 3; j++) { int a = id[t[i + j]], b = id[t[i + (j + 1) % 3]], c = id[t[i + (j + 2) % 3]]; if (!_worn.Contains(Key(a, b)) || !Slope(_p[a], _p[b], _p[c], out _, out float high)) continue; float at = Wide / high; void Mark(int end) { long e = Key(end, c); int share = Mathf.RoundToInt(10000 * (end < c ? at : 1 - at)); if (!_marks.TryGetValue(e, out List<int> l)) _marks[e] = l = new List<int>(); if (!l.Contains(share)) l.Add(share); } Mark(a); Mark(b); } }
        }

        /// For tests: sides that are open now and were not before, so that light comes through. Only what was bent; worn edges are looked at by eye.
        public static bool Checked; public int Gaps; public string Gap = "";
        void Check()
        {
            var w = new Shaper(_all, _floor, 0, 0, 0); var place = new Dictionary<long, int>(Mixed.One); var count = new Dictionary<long, int>(Mixed.One); var from = new Dictionary<long, int>(Mixed.One); var was = new Dictionary<long, List<(Vector3 a, Vector3 b)>>(Mixed.One);
            foreach (var kv in _sides) if (kv.Value.Count != 2) { Vector3 a = _p[(int)(kv.Key >> 32)], b = _p[(int)(kv.Key & 0xffffffff)]; Vector3 lo = Vector3.Min(a, b), hi = Vector3.Max(a, b); if ((hi - lo).magnitude > 6000) continue; int n = Mathf.CeilToInt((b - a).magnitude / 50); long last = -1; for (int i = 0; i <= n; i++) { Vector3 q = Vector3.Lerp(a, b, i / (float)Mathf.Max(1, n)) / 100; for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) { long k = Box(Mathf.FloorToInt(q.x) + x, Mathf.FloorToInt(q.y) + y, Mathf.FloorToInt(q.z) + z); if (k == last) continue; if (!was.TryGetValue(k, out var l)) was[k] = l = new List<(Vector3, Vector3)>(); if (l.Count == 0 || l[l.Count - 1] != (a, b)) l.Add((a, b)); } } }
            for (int k = 0; k < _all.Count; k++) { Piece p = _all[k]; IList<Vector3> v = p.OV != null ? (IList<Vector3>)p.OV : p.V; IList<int> t = p.OV != null ? (IList<int>)p.OT : p.T; var id = new int[v.Count]; for (int i = 0; i < id.Length; i++) id[i] = w.Same(place, v[i]); for (int i = 0; i + 2 < t.Count; i += 3) { int a = id[t[i]], b = id[t[i + 1]], c = id[t[i + 2]]; if (a == b || b == c || a == c) continue; foreach (long e in new[] { Key(a, b), Key(b, c), Key(c, a) }) { count.TryGetValue(e, out int n); count[e] = n + 1; from[e] = k; } } }
            foreach (var kv in count)
            {
                if (kv.Value != 1) continue; Vector3 a = w._p[(int)(kv.Key >> 32)], b = w._p[(int)(kv.Key & 0xffffffff)], m = (a + b) / 2; bool old = false; if (was.TryGetValue(Box(Mathf.FloorToInt(m.x / 100), Mathf.FloorToInt(m.y / 100), Mathf.FloorToInt(m.z / 100)), out var l)) foreach (var (c, d) in l) { Vector3 way = d - c; float t = Mathf.Clamp01(Vector3.Dot(m - c, way) / Mathf.Max(1e-6f, way.sqrMagnitude)); if ((c + way * t - m).sqrMagnitude < ((_all[from[kv.Key]].Kind & Kind.Bevel) != 0 ? 2.5f : 0.3f)) { old = true; break; } }
                if (old) continue; Gaps++; if (Gaps % 40 != 1 || Gaps > 400) continue; int ia = _p.FindIndex(q => (q - a).sqrMagnitude < 0.03f), ib = _p.FindIndex(q => (q - b).sqrMagnitude < 0.03f); string side = ia >= 0 && ib >= 0 && _sides.TryGetValue(Key(ia, ib), out Side so) ? $"{so.Count} {so.Kinds} other {so.Other} walk {_floor.Floor(m, 14, 14, out _)} near {Near(m)}" : ""; Gap += $"\n   {from[kv.Key]} {_all[from[kv.Key]].Kind} {a}-{b} {ia} {ib} {side} next {string.Join(" ", w._p.Where(q => (q - a).magnitude < 0.6f || (q - b).magnitude < 0.6f).Take(5))}";
            }
        }

        readonly Dictionary<long, List<int>> _marks = new Dictionary<long, List<int>>(Mixed.One);
        static bool Slope(Vector3 a, Vector3 b, Vector3 c, out Vector3 m, out float high) { Vector3 way = (b - a).normalized; m = c - a; m -= way * Vector3.Dot(m, way); high = m.magnitude; if (high < Wide * 5) return false; m /= high; return true; }

        static float Noise(Vector3 q) { float a = Mathf.PerlinNoise(q.x * 0.021f + q.y * 0.013f + 71, q.z * 0.021f - q.y * 0.017f + 37), b = Mathf.PerlinNoise(q.y * 0.034f + q.x * 0.008f + 19, q.x * 0.011f + q.z * 0.012f + 93), c = Mathf.PerlinNoise(q.x * 0.057f - q.z * 0.03f + 11, q.y * 0.06f + q.z * 0.024f + 51); return (a + b * 0.8f + c * 0.5f) / 2.3f - 0.5f; }

        /// One mesh.
        sealed class Worker
        {
            readonly Shaper _s; readonly Piece _p; readonly int[] _id; public bool Done; public int Moved; public float Most;
            public Worker(Shaper s, Piece p, int[] id) { _s = s; _p = p; _id = id; p.OV = new List<Vector3>(p.V); p.ON = new List<Vector3>(); p.OUv = new List<Vector2>(p.Uv); p.OUv2 = new List<Vector2>(p.Uv2.Length == p.V.Length ? p.Uv2 : p.Uv); p.OC = p.C.Length == p.V.Length ? new List<Color32>(p.C) : null; p.OT = new List<int>(p.T.Length * 2); bool own = p.N != null && p.N.Length == id.Length; for (int i = 0; i < id.Length; i++) p.ON.Add(own ? p.N[i] : s._n[id[i]]); }
            int Between(int a, int b, float t, Vector3 at, Vector3 n) { _p.OV.Add(at); _p.ON.Add(n); _p.OUv.Add(Vector2.Lerp(_p.OUv[a], _p.OUv[b], t)); _p.OUv2.Add(Vector2.Lerp(_p.OUv2[a], _p.OUv2[b], t)); if (_p.OC != null) _p.OC.Add(Color32.Lerp(_p.OC[a], _p.OC[b], t)); if (_p.OEdge != null) _p.OEdge.Add(Vector2.zero); return _p.OV.Count - 1; }

            // ---- rounder and rougher: triangles are divided until their sides are short; both sides of an edge do the same
            struct Edge { public bool Held; public float Even, Target; public Kind Kind; public int Level; public Edge Half() { Edge e = this; e.Level++; return e; } } readonly Dictionary<long, int> _mid = new Dictionary<long, int>(Mixed.One); static bool Before(Vector3 a, Vector3 b) => a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z;
            public void Bend()
            {
                for (int i = 0; i + 2 < _p.T.Length; i += 3)
                {
                    int a = _p.T[i], b = _p.T[i + 1], c = _p.T[i + 2]; Edge Of(int x, int y) { int u = _id[x], v = _id[y]; Vector3 m = (_s._p[u] + _s._p[v]) / 2; if (u == v || !_s._sides.TryGetValue(Key(u, v), out Side s)) return new Edge { Held = true, Target = 1e9f }; bool own = s.Count == 2 && !s.Other && (s.Kinds & Kind.Bevel) == 0; return new Edge { Held = !own || (s.Both & Kind.Round) == 0 && Walk(m), Even = Mathf.Min(_s._even[u], _s._even[v]), /* where the other side is not divided this one is not either: points on a straight line still let light through */ Target = own && _s.Near(m) ? Goal : 1e9f, Kind = s.Both }; }
                    Cut(a, b, c, Of(a, b), Of(b, c), Of(c, a));
                }
                Done = _p.OT.Count > _p.T.Length; if (!Done) return;
            }
            const float Fine = 62; float Goal => (_p.Kind & Kind.Round) != 0 ? 26 : Fine; float Len(int a, int b) => (_p.OV[a] - _p.OV[b]).magnitude;
            bool Walk(Vector3 m) => _s._floor.Floor(m, 14, 14, out _);
            void Cut(int a, int b, int c, Edge ab, Edge bc, Edge ca)
            {
                bool Long(int x, int y, Edge e) => e.Level < 6 && (_p.OV[x] - _p.OV[y]).sqrMagnitude > e.Target * e.Target; bool p = Long(a, b, ab), q = Long(b, c, bc), r = Long(c, a, ca); if (!p && !q && !r) { _p.OT.Add(a); _p.OT.Add(b); _p.OT.Add(c); return; } Vector3 mid = (_p.OV[a] + _p.OV[b] + _p.OV[c]) / 3; var inner = new Edge { Held = (_p.Kind & Kind.Round) == 0 && Walk(mid) && Vector3.Cross(_p.OV[b] - _p.OV[a], _p.OV[c] - _p.OV[a]).normalized.y > 0.7f, Even = Mathf.Min(ab.Even, Mathf.Min(bc.Even, ca.Even)), /* beside a side that stays long the inside is coarser too, or there would be no end */ Target = Mathf.Max(Goal, 0.8f * Mathf.Max(p ? 0 : Len(a, b), Mathf.Max(q ? 0 : Len(b, c), r ? 0 : Len(c, a)))), Kind = _p.Kind };
                int d = p ? Mid(a, b, ab) : -1, e = q ? Mid(b, c, bc) : -1, f = r ? Mid(c, a, ca) : -1; if (p) ab = ab.Half(); if (q) bc = bc.Half(); if (r) ca = ca.Half();
                if (p && q && r) { Cut(a, d, f, ab, inner, ca); Cut(d, b, e, ab, bc, inner); Cut(f, e, c, inner, bc, ca); Cut(d, e, f, inner, inner, inner); }
                else if (p && q) { Cut(d, b, e, ab, bc, inner); Cut(a, d, e, ab, inner, inner); Cut(a, e, c, inner, bc, ca); } else if (q && r) { Cut(f, e, c, inner, bc, ca); Cut(a, b, e, ab, bc, inner); Cut(a, e, f, inner, inner, ca); } else if (p && r) { Cut(a, d, f, ab, inner, ca); Cut(d, b, c, ab, bc, inner); Cut(d, c, f, inner, ca, inner); }
                else if (p) { Cut(a, d, c, ab, inner, ca); Cut(d, b, c, ab, bc, inner); } else if (q) { Cut(a, b, e, ab, bc, inner); Cut(a, e, c, inner, bc, ca); } else { Cut(a, b, f, ab, inner, ca); Cut(f, b, c, inner, bc, ca); }
            }
            int Mid(int a, int b, Edge e)
            {
                long k = Key(a, b); if (_mid.TryGetValue(k, out int m)) return m; Vector3 A = _p.OV[a], B = _p.OV[b], na = _p.ON[a], nb = _p.ON[b]; if (Before(B, A)) { (A, B) = (B, A); (na, nb) = (nb, na); } Vector3 at = (A + B) / 2, n = (na + nb).normalized; if (n == Vector3.zero) n = na;
                if (!e.Held && (e.Kind & Kind.Round) != 0)
                {
                    Vector3 d = B - A, bow = (Vector3.Dot(d, nb) * nb - Vector3.Dot(d, na) * na) / 8 * _s._curve; float len = d.magnitude; if (bow.magnitude > len * 0.17f) bow *= len * 0.17f / bow.magnitude; at += bow + n * (Noise(at * 3) * Mathf.Min(len * 0.06f, 1.4f) * _s._rough); Moved++; Most = Mathf.Max(Most, bow.magnitude);
                }
                else if (!e.Held)
                {
                    Vector3 d = B - A, move = Vector3.zero; float len = d.magnitude; if ((e.Kind & Kind.Curve) != 0 && _s._curve > 0) { /* the middle of a curve that leaves both ends at right angles to their way */ Vector3 bow = (Vector3.Dot(d, nb) * nb - Vector3.Dot(d, na) * na) / 8; bool rock = (e.Kind & Kind.Rough) != 0; bow *= _s._curve * (rock ? 1.25f * Mathf.SmoothStep(0, 1, (e.Even - 0.3f) / 0.35f) : Mathf.SmoothStep(0, 1, (e.Even - 0.55f) / 0.3f)); float most = rock ? Mathf.Min(len * 0.1f, 24) : Mathf.Min(len * 0.07f, 16); if (bow.magnitude > most) bow *= most / bow.magnitude; move += bow; }
                    if ((e.Kind & Kind.Rough) != 0 && _s._rough > 0) move += n * (Noise(at) * Mathf.Min(len * 0.16f, 15) * _s._rough);
                    if (move != Vector3.zero) { bool inside = Vector3.Dot(move, n) <= 0; float loose = Mathf.Min(_s._built.Loose(at), inside ? 1 : _s._cards.Loose(at)); if (inside || n.y > 0.5f) loose = Mathf.Min(loose, _s._open.Loose(at)); move *= loose; } /* nothing grows into the ways: neither upwards through the floor nor sideways over it */ if (move != Vector3.zero) { Vector3 to = at + move; if (_s._floor.Floor(to + Vector3.up * 2, 60, 130, out float y) && (Mathf.Abs(y - at.y) < 26 || !_s._floor.Floor(at + Vector3.up * 2, 60, 130, out _))) move = Vector3.zero; } at += move; if (move != Vector3.zero) { Moved++; Most = Mathf.Max(Most, move.magnitude); }
                }
                return _mid[k] = Between(a, b, 0.5f, at, n);
            }

            // ---- a narrow slope instead of a sharp edge
            public void Bevel()
            {
                _p.OEdge = new List<Vector2>(new Vector2[_p.OV.Count]); bool any = false; var shifted = new Dictionary<(int, bool), int>();
                for (int i = 0; i + 2 < _p.T.Length; i += 3)
                {
                    int a = _p.T[i], b = _p.T[i + 1], c = _p.T[i + 2]; bool p = Worn(a, b), q = Worn(b, c), r = Worn(c, a), marked = _s._marks.ContainsKey(Key(_id[a], _id[b])) || _s._marks.ContainsKey(Key(_id[b], _id[c])) || _s._marks.ContainsKey(Key(_id[c], _id[a])); if (!p && !q && !r && !marked && _s._shift[_id[a]] == Vector3.zero && _s._shift[_id[b]] == Vector3.zero && _s._shift[_id[c]] == Vector3.zero) { _p.OT.Add(a); _p.OT.Add(b); _p.OT.Add(c); continue; }
                    any = true; _on.Clear(); for (int j = 0; j < 3; j++) { int u = j == 0 ? a : j == 1 ? b : c, v = j == 0 ? b : j == 1 ? c : a; if (!_s._marks.TryGetValue(Key(_id[u], _id[v]), out List<int> l)) continue; bool turned = _id[u] > _id[v]; foreach (int t in l) _on.Add((j, turned ? 10000 - t : t, Mark(turned ? v : u, turned ? u : v, t))); }
                    var parts = new List<List<int>> { new List<int> { a, b, c } }; if (p) Split(parts, a, b, c); if (q) Split(parts, b, c, a); if (r) Split(parts, c, a, b);
                    /* only the strip along a worn edge is round and bright. A face that touches the edge with nothing but a corner stays as it was, or that corner would shine across all of it */ int Turn(int v) => Go(v, v == a && (p || r) || v == b && (p || q) || v == c && (q || r));
                    foreach (List<int> l in parts) { if (_on.Count > 0) Fill(l, a, b, c); /* the fan starts where the shape is least flat, so that points on a straight side do not spoil it */ int from = 0; float best = -1; for (int k = 0; k < l.Count; k++) { Vector3 o = _p.OV[l[k]]; float flat = Vector3.Cross((_p.OV[l[(k + 1) % l.Count]] - o).normalized, (_p.OV[l[(k + l.Count - 1) % l.Count]] - o).normalized).sqrMagnitude; if (flat > best) { best = flat; from = k; } } for (int k = 1; k + 1 < l.Count; k++) { int x = Turn(l[from]), y = Turn(l[(from + k) % l.Count]), z = Turn(l[(from + k + 1) % l.Count]); if ((x == y) || (y == z) || (x == z)) continue; _p.OT.Add(x); _p.OT.Add(y); _p.OT.Add(z); } }
                }
                Done = any;
                bool Worn(int x, int y) => _s._worn.Contains(Key(_id[x], _id[y]));
                /* a corner that is moved: one copy for each corner of the mesh, bright at the edge itself */
                int Go(int v, bool edge) { if (v >= _id.Length) return v; Vector3 s = _s._shift[_id[v]]; if (s == Vector3.zero) return v; if (shifted.TryGetValue((v, edge), out int w)) return w; w = Between(v, v, 0, _p.OV[v] + s, edge ? _s._n[_id[v]] : _p.ON[v]); if (edge) _p.OEdge[w] = new Vector2(1, 0); Moved++; Most = Mathf.Max(Most, s.magnitude); return shifted[(v, edge)] = w; }
            }
            /* the points on the three sides of the face at hand: side, share of its length, corner */ readonly List<(int side, int share, int v)> _on = new List<(int, int, int)>();
            int Mark(int lo, int hi, int t) { if (_cuts.TryGetValue((lo, hi, -1 - t), out int w)) return w; float s = t / 10000f; return _cuts[(lo, hi, -1 - t)] = Between(lo, hi, s, Vector3.Lerp(_s._p[_id[lo]], _s._p[_id[hi]], s), Vector3.Lerp(_p.ON[lo], _p.ON[hi], s)); }
            /// Puts the points that lie on the sides of a face into the part of it that has that side.
            void Fill(List<int> l, int a, int b, int c)
            {
                int Share(int v, int side) { int from = side == 0 ? a : side == 1 ? b : c, to = side == 0 ? b : side == 1 ? c : a; if (v == from) return 0; if (v == to) return 10000; foreach (var o in _on) if (o.v == v && o.side == side) return o.share; return -1; }
                for (int k = 0; k < l.Count; k++) for (int side = 0; side < 3; side++) { int u = l[k], v = l[(k + 1) % l.Count], su = Share(u, side), sv = Share(v, side); if (su < 0 || sv < 0 || su == sv) continue; int pick = -1, share = 0; foreach (var o in _on) if (o.side == side && (o.share - su) * (long)(o.share - sv) < 0 && (pick < 0 || Math.Abs(o.share - su) < Math.Abs(share - su))) { pick = o.v; share = o.share; } if (pick >= 0) { l.Insert(k + 1, pick); break; } }
            }
            readonly Dictionary<(int, int, int), int> _cuts = new Dictionary<(int, int, int), int>();
            /// Cuts a strip along one side off every part.
            void Split(List<List<int>> parts, int a, int b, int c)
            {
                Vector3 A = _p.OV[a]; if (!Slope(A, _p.OV[b], _p.OV[c], out Vector3 m, out _)) return; for (int i = parts.Count - 1; i >= 0; i--)
                {
                    List<int> l = parts[i], far = new List<int>(), near = new List<int>(); for (int k = 0; k < l.Count; k++) { int u = l[k], v = l[(k + 1) % l.Count]; float du = Vector3.Dot(_p.OV[u] - A, m) - Wide, dv = Vector3.Dot(_p.OV[v] - A, m) - Wide; if (du >= 0) far.Add(u); if (du <= 0) near.Add(u); if (du * dv < 0) { int lo = Math.Min(u, v), hi = Math.Max(u, v), t = Mathf.RoundToInt(10000 * (u == lo ? du / (du - dv) : dv / (dv - du))); if (!_cuts.TryGetValue((lo, hi, t), out int w)) { float s = t / 10000f; Vector3 q = Vector3.Lerp(_p.OV[lo], _p.OV[hi], s); w = -1; foreach (var o in _on) if ((_p.OV[o.v] - q).sqrMagnitude < 0.01f) w = o.v; if (w < 0) _cuts[(lo, hi, t)] = w = Between(lo, hi, s, q, Vector3.Lerp(_p.ON[lo], _p.ON[hi], s)); } far.Add(w); near.Add(w); } }
                    if (near.Count < 3 || far.Count < 3) continue; parts[i] = far; parts.Add(near);
                }
            }
        }
    }

    public sealed class SceneShape : MonoBehaviour
    {
        static readonly Dictionary<string, ShapeFile> Lands = new Dictionary<string, ShapeFile>(), Edges = new Dictionary<string, ShapeFile>(); SceneView _scene; string _key = ""; int _turn; readonly List<(MeshFilter f, Mesh was, Mesh now)> _done = new List<(MeshFilter, Mesh, Mesh)>(); Collision _solid; public int Added { get; private set; } public int Meshes => _done.Count; public float Took { get; private set; } /* everything that it needs of the scene has been read */ public bool Copied { get; private set; }
        public string Look(SceneView s, out ShapeFile land, out ShapeFile edge) { string key = ""; land = SceneSurfaces.Ask(PackFiles.Landform, s, Lands, t => ShapeFile.Parse(t, true), ref key); key += "+"; edge = SceneSurfaces.Ask(PackFiles.Outlines, s, Edges, t => ShapeFile.Parse(t, false), ref key); return key; }
        void Back() { foreach (var (f, was, now) in _done) { if (f != null) { f.sharedMesh = was; f.GetComponent<MeshRenderer>().sharedMaterial.SetFloat("_Worn", 0); } Destroy(now); } _done.Clear(); Added = 0; if (_solid != null) { _scene.Reshape(_solid); _solid = null; } }
        /// Changes the shapes as the packs say now. True when something is different from before.
        public IEnumerator Run(SceneView s, Action<bool> told)
        {
            _scene = s; string key = Look(s, out ShapeFile land, out ShapeFile edge); if (key == _key) { told(false); yield break; } _key = key; int turn = ++_turn; Back(); s.Shape = ""; if (land == null && edge == null) { told(true); yield break; } Transform world = s.transform.Find("world"); if (world == null) { told(true); yield break; }
            float from = Time.realtimeSinceStartup, slice = from; var pieces = new List<Shaper.Piece>(); var filters = new List<MeshFilter>(); var cards = new List<(Vector3[], int[])>(); UvAnimator flows = world.GetComponent<UvAnimator>();
            foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>(); Mesh m = f?.sharedMesh; if (m == null || r.GetComponent<WaterFace>() != null) continue; Shaper.Kind kind = Shaper.Kind.None; bool plain = r.GetComponent<PlantFace>() == null && (flows == null || !flows.Drives(r.sharedMaterial)) && r.sharedMaterial.GetFloat("_ZWrite") > 0.5f;
                if (plain) { if (land != null && (land.Rock.Has(r.name) || land.Slope.Has(r.name))) kind |= Shaper.Kind.Curve; if (edge != null && edge.Rock.Has(r.name)) kind |= Shaper.Kind.Rough; if (kind == Shaper.Kind.None && edge != null && edge.Building.Has(r.name)) kind = Shaper.Kind.Bevel; }
                var p = new Shaper.Piece { Kind = kind, V = m.vertices, T = m.triangles, Built = plain && (kind == Shaper.Kind.None || kind == Shaper.Kind.Bevel) && !r.sharedMaterial.IsKeywordEnabled("_PAL4_CLIP") }; if (kind != Shaper.Kind.None) { p.Uv = m.uv; p.Uv2 = m.uv2; p.C = m.colors32; if ((kind & Shaper.Kind.Bevel) != 0) p.N = m.normals; if (p.Uv.Length != p.V.Length) p.Kind = Shaper.Kind.None; } pieces.Add(p); filters.Add(f); if (kind == Shaper.Kind.None && (!plain || r.sharedMaterial.IsKeywordEnabled("_PAL4_CLIP"))) cards.Add((p.V, p.T)); if (Time.realtimeSinceStartup - slice > s.Slice) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            foreach (string layer in new[] { "clip", "clipNA", "trans" }) { Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true)) { Mesh m = SceneTrees.Plain(r.GetComponent<MeshFilter>()); if (m == null || r.GetComponent<WaterFace>() != null || r.GetComponent<CrownFace>() != null) continue; cards.Add((m.vertices, m.triangles)); if (Time.realtimeSinceStartup - slice > s.Slice) { yield return null; slice = Time.realtimeSinceStartup; } } }
            var work = new Shaper(pieces, s.Floor, land?.Strength ?? 0, edge?.Strength ?? 0, edge?.Strength ?? 0); work.Cards.AddRange(cards); Transform things = s.transform.Find("objects"); if (things != null) foreach (MeshFilter f in things.GetComponentsInChildren<MeshFilter>(true)) { Mesh m = f.sharedMesh; if (m == null || !m.isReadable || f.GetComponent<MeshRenderer>() == null) continue; Bounds b = f.GetComponent<MeshRenderer>().bounds; if (Mathf.Max(b.size.x, b.size.z) < 60 || b.size.y < 60 || b.size.magnitude > 3000) continue; Vector3[] v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = f.transform.TransformPoint(v[i]); work.Things.Add((v, m.triangles)); } Collision solid = null; Task job = Task.Run(() => { work.Work(); solid = new Collision(128); foreach (Shaper.Piece p in pieces) if (p.OV != null) for (int i = 0; i + 2 < p.OT.Count; i += 3) solid.Add(p.OV[p.OT[i]], p.OV[p.OT[i + 1]], p.OV[p.OT[i + 2]]); else for (int i = 0; i + 2 < p.T.Length; i += 3) solid.Add(p.V[p.T[i]], p.V[p.T[i + 1]], p.V[p.T[i + 2]]); });
            Copied = true; while (!job.IsCompleted) yield return null; if (this == null || turn != _turn) { told(false); yield break; } if (job.IsFaulted) { Debug.LogException(job.Exception.GetBaseException()); told(true); yield break; } slice = Time.realtimeSinceStartup;
            for (int k = 0; k < pieces.Count; k++)
            {
                Shaper.Piece p = pieces[k]; if (p.OV == null || filters[k] == null || /* the trees were here first */ SceneTrees.Plain(filters[k]) != filters[k].sharedMesh) continue; var m = new Mesh { name = filters[k].sharedMesh.name, indexFormat = p.OV.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(p.OV); m.SetNormals(p.ON); if (p.OC != null) m.SetColors(p.OC); m.SetUVs(0, p.OUv); m.SetUVs(1, p.OUv2); if (p.OEdge != null) m.SetUVs(3, p.OEdge); m.SetTriangles(p.OT, 0); m.RecalculateBounds(); _done.Add((filters[k], filters[k].sharedMesh, m)); filters[k].sharedMesh = m; filters[k].GetComponent<MeshRenderer>().sharedMaterial.SetFloat("_Worn", p.OEdge != null ? 1 : 0); Added += p.OT.Count / 3 - p.T.Length / 3; if (Time.realtimeSinceStartup - slice > s.Slice) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            _solid = s.Solid; s.Reshape(solid); s.Shape = key; Took = Time.realtimeSinceStartup - from; Debug.Log($"[shape] {s.World}/{s.Scene}: {_done.Count} meshes, {Added} more triangles, {work.Bent} corners moved by at most {work.Most:0.0}, {work.Times}gaps {work.Gaps}{work.Gap} all {Took * 1000:0} ms"); told(true);
        }
        /// The same later: what lies on the ground follows it.
        public void Again() { if (_scene == null || !isActiveAndEnabled) return; if (Look(_scene, out _, out _) == _key) return; StartCoroutine(Later()); }
        IEnumerator Later() { SceneView s = _scene; s.Jobs++; bool other = false; yield return Run(s, o => other = o); s.Jobs--; if (!other || s != SceneView.Live) yield break; if (s.Plants != null) s.Plants.Again(); if (s.Scatter != null) s.Scatter.Again(); }
        void OnDestroy() { foreach (var (_, was, now) in _done) { Destroy(was); Destroy(now); } }
    }
}
