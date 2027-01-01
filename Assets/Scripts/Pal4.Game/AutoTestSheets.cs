// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Whether the surface of every running water is whole: no gaps, no steps, nothing twice.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -sheets all (or M09/1,Q05/Q05): the level water of the original, point by point, against the sheets of the fluid that run in its place.
        IEnumerator SheetsTest()
        {
            bool begun = false; foreach (string place in Arg("-sheets") == "all" ? RiverPlan.Places.ToArray() : Arg("-sheets").Split((char)44))
            {
                string[] p = place.Split((char)47); if (!begun) { yield return Ready(place, 80100); begun = true; } else yield return Fresh(p[0], p[1], 80100); SceneView s = SceneView.Live; float to = Time.realtimeSinceStartup + 20; while (s.Working && Time.realtimeSinceStartup < to) yield return null;
                Expect(s.Fluid.On, $"{place}: {s.Fluid.Told}"); if (s.Fluid.On) Sheets(place, s.Fluid);
            }
            Finish();
        }
        void Sheets(string place, SceneFluid f)
        {
            const float Size = 64; var p = new List<Vector3>(); var k = new List<Vector4>(); var t = new List<int>(); foreach (Renderer r in f.Parts) if (r.name == "brook") { Mesh m = r.GetComponent<MeshFilter>().sharedMesh; int from = p.Count; var uv = new List<Vector4>(); m.GetUVs(0, uv); k.AddRange(uv); foreach (Vector3 v in m.vertices) p.Add(r.transform.TransformPoint(v)); foreach (int i in m.triangles) t.Add(from + i); }
            var at = new Dictionary<(int, int), List<int>>(); int Cell(float x) => Mathf.FloorToInt(x / Size); for (int i = 0; i < t.Count; i += 3) { Vector3 a = p[t[i]], b = p[t[i + 1]], c = p[t[i + 2]]; for (int x = Cell(Mathf.Min(a.x, Mathf.Min(b.x, c.x))); x <= Cell(Mathf.Max(a.x, Mathf.Max(b.x, c.x))); x++) for (int z = Cell(Mathf.Min(a.z, Mathf.Min(b.z, c.z))); z <= Cell(Mathf.Max(a.z, Mathf.Max(b.z, c.z))); z++) { if (!at.TryGetValue((x, z), out List<int> l)) at[(x, z)] = l = new List<int>(); l.Add(i); } }
            /* how many sheets lie near this height here, and how high the nearest one is */ int Over(float x, float z, float y, float apart, out float high, out float inside) { int n = 0; high = inside = 0; float near = apart; if (!at.TryGetValue((Cell(x), Cell(z)), out List<int> l)) return 0; foreach (int i in l) { Vector3 a = p[t[i]], b = p[t[i + 1]], c = p[t[i + 2]]; float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-4f) continue; float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d; if (u < 0 || v < 0 || u + v > 1) continue; float h = u * a.y + v * b.y + (1 - u - v) * c.y; if (Mathf.Abs(h - y) > apart) continue; float s = u * k[t[i]].x + v * k[t[i + 1]].x + (1 - u - v) * k[t[i + 2]].x; if (s <= 0.02f) continue; n++; if (Mathf.Abs(h - y) <= near) { near = Mathf.Abs(h - y); high = h; inside = s; } } return n; }
            string Worst(List<Vector3> l) => l.Count == 0 ? "" : " at" + string.Concat(l.GroupBy(q => (Mathf.FloorToInt(q.x / 200), Mathf.FloorToInt(q.y / 60), Mathf.FloorToInt(q.z / 200))).OrderByDescending(g => g.Count()).Take(5).Select(g => FormattableString.Invariant($" ({g.Average(q => q.x):0},{g.Average(q => q.y):0},{g.Average(q => q.z):0})x{g.Count()}")));
            int spots = 0, rocks = 0; var gaps = new List<Vector3>(); var twice = new List<Vector3>(); var off = new List<Vector3>(); var steps = new List<Vector3>(); var hard = new List<Vector3>(); var sudden = new List<Vector3>();
            foreach (MeshFilter o in f.Flows.Select(x => x.GetComponent<MeshFilter>()).Concat(f.Waters.Select(x => x.GetComponent<MeshFilter>())))
            {
                Mesh m = o.sharedMesh; if (m == null || !m.isReadable) continue; Vector3[] v = m.vertices; int[] e = m.triangles;
                for (int i = 0; i + 2 < e.Length; i += 3)
                {
                    Vector3 a = o.transform.TransformPoint(v[e[i]]), b = o.transform.TransformPoint(v[e[i + 1]]) - a, c = o.transform.TransformPoint(v[e[i + 2]]) - a, n = Vector3.Cross(b, c); if (n.magnitude < 1 || Mathf.Abs(n.y) / n.magnitude < 0.97f) continue; int parts = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(b.magnitude, c.magnitude) / 24), 1, 160);
                    for (int x = 0; x < parts; x++) for (int y = 0; x + y < parts; y++)
                    {
                        Vector3 q = a + b * ((x + 0.317f) / parts) + c * ((y + 0.341f) / parts); float deep = f.Bed.Deep(q, out float level), wide = f.Bed.Cell * 3; int many = Over(q.x, q.z, q.y, 45, out float high, out float _);
                        /* in rock and at the shore there needs to be none, unless there is some on both sides of it */ bool Wet(float dx, float dz) => Over(q.x + dx, q.z + dz, q.y, 45, out float _, out float _) > 0; if (deep <= 0 && level < q.y + 45) rocks++; else spots++; if (many == 0) { /* hidden by what stands there */ if (deep <= 0 && level < q.y + 45 && f.Bed.Ground(q) > q.y - 1) continue; if (Wet(wide, 0) && Wet(-wide, 0) || Wet(0, wide) && Wet(0, -wide)) { gaps.Add(q); if (gaps.Count % 7 == 1 && gaps.Count < 60) { string near = ""; if (at.TryGetValue((Cell(q.x), Cell(q.z)), out List<int> l)) foreach (int j in l) { Vector3 g = (p[t[j]] + p[t[j + 1]] + p[t[j + 2]]) / 3 - q; if (new Vector2(g.x, g.z).magnitude < wide) near += $" {g:0.0} {k[t[j]].x:0.00} {k[t[j + 1]].x:0.00} {k[t[j + 2]].x:0.00};"; } Note($"  gap {q:0.0} deep {deep:0.0} level {level:0.0} ground {f.Bed.Ground(q):0.0}:{near}"); } } } else if (many > 1) twice.Add(q); else if (Mathf.Abs(high - q.y) > 15) off.Add(q);
                    }
                }
            }
            /* beyond the water of the original, where no ground hides it, one must not see any */ var beyond = new List<Vector3>(); if (!f.Bed.Plan.Home) for (int i = 0; i < t.Count; i += 3) foreach (var (u, v) in new[] { (0.33f, 0.33f), (0.7f, 0.15f), (0.15f, 0.7f), (0.15f, 0.15f) }) { Vector3 q = p[t[i]] * u + p[t[i + 1]] * v + p[t[i + 2]] * (1 - u - v); if (k[t[i]].x * u + k[t[i + 1]].x * v + k[t[i + 2]].x * (1 - u - v) < 0.2f || f.Bed.Ground(q) > q.y - 1) continue; f.Bed.Deep(q, out float top); if (top > q.y + 20 || f.Bed.Level(q, f.Bed.Cell * 1.45f, 45, out float _)) continue; beyond.Add(q); if (beyond.Count % 20 == 1 && beyond.Count < 200) { string Of(int j) => FormattableString.Invariant($"{p[j]:0.0} {k[j].x:0.00} ground {f.Bed.Ground(p[j] + new Vector3(0.1f, 0, 0.1f)):0} deep {f.Bed.Deep(p[j] + new Vector3(0.1f, 0, 0.1f), out float _):0}"); Note($"  beyond {q:0.0}: {Of(t[i])} / {Of(t[i + 1])} / {Of(t[i + 2])}"); } }
            /* an edge with only one triangle is an end: on the other side of it there must be no water of nearly the same height */ var edges = new Dictionary<(Vector3Int, Vector3Int), (int n, int a, int b)>(); Vector3Int Key(Vector3 q) => Vector3Int.RoundToInt(q * 8); var inside = new Dictionary<Vector3Int, (float least, float most)>();
            for (int i = 0; i < t.Count; i += 3) for (int j = 0; j < 3; j++)
            {
                int a = t[i + j], b = t[i + (j + 1) % 3]; Vector3Int x = Key(p[a]), y = Key(p[b]); var key = x.x < y.x || x.x == y.x && (x.z < y.z || x.z == y.z && x.y < y.y) ? (x, y) : (y, x); edges.TryGetValue(key, out var had); edges[key] = (had.n + 1, a, b); float s = k[a].x; inside[x] = inside.TryGetValue(x, out var w) ? (Mathf.Min(w.least, s), Mathf.Max(w.most, s)) : (s, s); if (Mathf.Abs(Mathf.Min(1, k[a].z) - Mathf.Min(1, k[b].z)) > 0.6f) { sudden.Add(p[a]); if (sudden.Count % 97 == 1) { string Of(int q) { float deep = f.Bed.Deep(p[q] + new Vector3(0.1f, 0, 0.1f), out float level); return FormattableString.Invariant($"{p[q]:0.0} {k[q]:0.00} level {level:0} deep {deep:0}"); } Note($"  sudden {Of(a)} / {Of(b)}"); } }
            }
            foreach (var w in inside) if (Mathf.Clamp01(w.Value.most * 2) - Mathf.Clamp01(w.Value.least * 2) > 0.3f) hard.Add((Vector3)w.Key / 8);
            foreach (var w in edges.Values) { if (w.n != 1) continue; Vector3 a = p[w.a], b = p[w.b], mid = (a + b) / 2, side = new Vector3(b.z - a.z, 0, a.x - b.x).normalized * 1.3f; if (Over(mid.x + side.x, mid.z + side.z, mid.y, 45, out float h, out float _) > 0 && Over(mid.x - side.x, mid.z - side.z, mid.y, 45, out float g, out float _) > 0 && Mathf.Abs(h - g) > 1.5f) steps.Add(mid); }
            Note($"  {t.Count / 3} triangles; of {spots} points (and {rocks} in rock) {gaps.Count} without water{Worst(gaps)}, {twice.Count} twice{Worst(twice)}, {off.Count} too high or low{Worst(off)}; of {edges.Count} edges {steps.Count} are steps{Worst(steps)}; {hard.Count} points end sharply{Worst(hard)}; at {sudden.Count} it stops suddenly{Worst(sudden)}; {beyond.Count} points beyond its banks{Worst(beyond)}");
            Expect(gaps.Count <= spots * 0.0001f + 2 && twice.Count <= spots * 0.0005f + 2 && steps.Count <= edges.Count * 0.0005f && hard.Count <= 5 && sudden.Count <= edges.Count * 0.0005f && beyond.Count <= t.Count * 0.001f, $"{place}: its sheets are whole");
        }
    }
}
