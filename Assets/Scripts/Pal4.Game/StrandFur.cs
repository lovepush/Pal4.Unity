// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Fur that is made of nothing but hairs. The painted pelt tells where they grow, which way they lie, how far the fringes reach and which colour they have. Of the pelt itself only the bare hide below the hairs is left (Pal4Scene.shader); the painted fringes are gone.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using Random = System.Random;

namespace Pal4.Game
{
    public sealed partial class StrandGrowth
    {
        const int FurMost = 8000, FurDrawn = 96000; /* how many hairs are drawn for each one that is moved, and how much light comes to them */ public int FurEach = 1; /* and which part of the pelt has few of them */ public float FurClear, FurBare; /* the colour of the hide below them */ public Vector3 Hide;
        sealed partial class Sheet
        {
            /// Cloth is stored twice, once for each side. A pelt is folded over at the neck: its outer side is the one that goes on over every edge, and not the one that looks away from the middle.
            void Sides()
            {
                var edge = new Dictionary<(int, int), List<int>>(); var done = new HashSet<(int, int, int)>(); var order = new List<(float far, int t)>(); var next = new Queue<int>(); (int, int, int) Key(int t) { int a = Id[t * 3], b = Id[t * 3 + 1], c = Id[t * 3 + 2], lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)); return (lo, a + b + c - lo - hi, hi); } (int, int) Edge(int a, int b) => a < b ? (a, b) : (b, a);
                bool Against(int t) => Vector3.Dot(Vector3.Cross(P[t * 3 + 1] - P[t * 3], P[t * 3 + 2] - P[t * 3]), Normal(t, Vector3.one / 3)) < 0; for (int t = 0; t < Triangles; t++) { int a = Id[t * 3], b = Id[t * 3 + 1], c = Id[t * 3 + 2]; if (!Rule(t).Scalp || a == b || b == c || a == c) continue; Vector3 m = At(t, Vector3.one / 3); order.Add((-Vector3.Dot(Normal(t, Vector3.one / 3), (m - Middle).normalized), t)); for (int k = 0; k < 3; k++) { var e = Edge(Id[t * 3 + k], Id[t * 3 + (k + 1) % 3]); if (!edge.TryGetValue(e, out List<int> l)) edge[e] = l = new List<int>(); l.Add(t); } }
                void Take(int t) { done.Add(Key(t)); foreach (int x in edge[Edge(Id[t * 3], Id[t * 3 + 1])]) if (Key(x) == Key(t)) _use[x] = false; _use[t] = true; next.Enqueue(t); } order.Sort(); foreach (var (_, first) in order)
                {
                    if (done.Contains(Key(first))) continue; Take(first); while (next.Count > 0) { int t = next.Dequeue(); for (int k = 0; k < 3; k++) { int a = Id[t * 3 + k], b = Id[t * 3 + (k + 1) % 3]; foreach (int x in edge[Edge(a, b)]) { if (done.Contains(Key(x))) continue; bool back = false; for (int i = 0; i < 3; i++) back |= Id[x * 3 + i] == b && Id[x * 3 + (i + 1) % 3] == a; if (back == (Against(x) == Against(t))) Take(x); } } }
                }
            }
            /// Which way the tips of a fringe lie: away from the edge that holds it to the pelt. What is painted agrees, or it is a tuft that lies next to it in the picture.
            void Tips()
            {
                int n = Triangles; var far = new Dictionary<int, int>(); for (int t = 0; t < n; t++) if (_use[t] && Rule(t).Scalp) for (int k = 0; k < 3; k++) far[Id[t * 3 + k]] = 0; for (int step = 1; step < 6; step++) { var more = new List<int>(); for (int t = 0; t < n; t++) { if (!_use[t] || Rule(t).Scalp) continue; bool near = false; for (int k = 0; k < 3; k++) near |= far.TryGetValue(Id[t * 3 + k], out int d) && d == step - 1; if (near) for (int k = 0; k < 3; k++) if (!far.ContainsKey(Id[t * 3 + k])) more.Add(Id[t * 3 + k]); } foreach (int i in more) far[i] = step; }
                for (int t = 0; t < n; t++)
                {
                    if (!_use[t] || Rule(t).Scalp || Down[t] == Vector3.zero) continue; Vector3 e1 = P[t * 3 + 1] - P[t * 3], e2 = P[t * 3 + 2] - P[t * 3], c = Vector3.Cross(e1, e2), v = Vector3.zero; for (int k = 0; k < 4; k++) { Vector3 b = Vector3.one * (k == 3 ? 1 / 3f : 0.15f); if (k < 3) b[k] = 0.7f; Vector2 q = Shares(t, Brushes[R[t]].Tip(Picture(t, b))); v += e1 * q.x + e2 * q.y; } v = v.normalized; int F(int k) => far.TryGetValue(Id[t * 3 + k], out int d) ? d : 0;
                    Vector3 off = (Vector3.Cross(e2, c) * (F(1) - F(0)) + Vector3.Cross(c, e1) * (F(2) - F(0))).normalized; if (off == Vector3.zero) { if (v != Vector3.zero) Down[t] = v; } else Down[t] = Vector3.Dot(v, off) > 0.3f ? (off + v * 0.5f).normalized : off;
                }
            }
            /// How a pelt lies: up from the neck, over the ridge of the collar and down. It is one even stream, so that the fur parts nowhere. The painted strokes only bend it a little, and near a fringe it turns towards that.
            void Drape(Vector3 neck)
            {
                Tips();
                int n = Triangles; var at = new Dictionary<int, List<int>>(); var up = new Vector3[n]; var size = new float[n]; var want = new Vector3[n]; Vector3 third = Vector3.one / 3;
                for (int t = 0; t < n; t++)
                {
                    if (!_use[t]) continue; Vector3 e1 = P[t * 3 + 1] - P[t * 3], e2 = P[t * 3 + 2] - P[t * 3], c = Vector3.Cross(e1, e2); size[t] = c.magnitude / 2; if (size[t] < 1e-4f || Down[t] == Vector3.zero) { _use[t] = false; Down[t] = Vector3.zero; continue; } Vector3 u = up[t] = c.normalized; for (int k = 0; k < 3; k++) { if (!at.TryGetValue(Id[t * 3 + k], out List<int> l)) at[Id[t * 3 + k]] = l = new List<int>(); l.Add(t); }
                    if (!Rule(t).Scalp) { want[t] = (Down[t] + Vector3.ProjectOnPlane(Vector3.down, u) * 0.3f).normalized; continue; }
                    Vector3 side = At(t, third) - neck; side.y = 0; side.Normalize(); float over = Vector3.Dot(Normal(t, third), side); Vector3 way = Vector3.ProjectOnPlane(side + Vector3.down * Mathf.Lerp(-0.9f, 2.2f, Mathf.SmoothStep(0, 1, (over + 0.35f) / 0.8f)), u).normalized, ink = Vector3.zero;
                    for (int k = 0; k < 4; k++) { Vector3 b = Vector3.one * (k == 3 ? 1 / 3f : 0.15f); if (k < 3) b[k] = 0.7f; float s = Brushes[R[t]].Read(Picture(t, b), out Vector2 d, out _); Vector2 q = Shares(t, Turned(d, Rule(t).Turn)); Vector3 v = (e1 * q.x + e2 * q.y).normalized; float with = Vector3.Dot(v, way); /* those that lie across tell nothing: they could be meant either way */ ink += v * (Mathf.Sign(with) * s * 0.25f * Mathf.SmoothStep(0, 1, (Mathf.Abs(with) - 0.45f) * 2.5f)); } want[t] = (way + ink * 0.6f).normalized;
                }
                for (int t = 0; t < n; t++) { if (!_use[t] || !Rule(t).Scalp) continue; Vector3 over = Vector3.zero; for (int k = 0; k < 3; k++) foreach (int x in at[Id[t * 3 + k]]) if (!Rule(x).Scalp) over += Down[x]; over = Vector3.ProjectOnPlane(over, up[t]); if (over.sqrMagnitude > 1e-6f && Vector3.Dot(over.normalized, want[t]) > -0.3f) want[t] = (want[t] + over.normalized * 0.7f).normalized; }
                var now = (Vector3[])want.Clone(); for (int turn = 0; turn < 16; turn++)
                {
                    var o = new Vector3[n]; for (int t = 0; t < n; t++) { if (!_use[t]) continue; Vector3 sum = Vector3.zero; float all = 0; for (int k = 0; k < 3; k++) foreach (int x in at[Id[t * 3 + k]]) { if (x == t || Rule(x).Scalp != Rule(t).Scalp) continue; float w = size[x] * Mathf.Max(0, 0.3f + Vector3.Dot(now[t], now[x])); sum += now[x] * w; all += w; } Vector3 v = Vector3.ProjectOnPlane(want[t] * (Rule(t).Scalp ? 0.5f : 1.5f) + (all > 0 ? sum / all : Vector3.zero), up[t]); o[t] = v.sqrMagnitude > 1e-8f ? v.normalized : now[t]; } now = o;
                }
                _flow = new Vector3[n * 3]; for (int t = 0; t < n; t++) { Down[t] = now[t]; if (_use[t]) for (int k = 0; k < 3; k++) { Vector3 v = now[t] * (size[t] * 0.2f); foreach (int x in at[Id[t * 3 + k]]) v += now[x] * (size[x] * Mathf.Max(0, Vector3.Dot(now[t], now[x]) - 0.1f)); _flow[t * 3 + k] = v.normalized; } }
            }
        }
        /// All pelts of a body as one: hairs go on from the pelt over its edge onto the fringe.
        List<Strand> Coat(Sheet s, float strength, float unit, int seed)
        {
            var broad = new List<Broad>(); for (int i = 0; i < s.Rules.Count; i++) broad.Add(new Broad(s.Images[i], s.Rules[i].Area, 10)); int want = Mathf.Clamp(Mathf.RoundToInt(s.Area / (unit * unit) * strength), 24, FurMost); var l = new List<Strand>(want); Until(l, want * 0.75f, want * 9, seed, dice => Fur(s, broad, dice, unit)); FurBare = Close(s, broad, seed, unit, l, want); int skins = 0; for (int i = 0; i < broad.Count; i++) if (s.Rules[i].Scalp) { Hide += broad[i].Mean * (0.6f / 255); skins++; } Hide /= Mathf.Max(1, skins);
            FurEach = Mathf.Clamp(Mathf.RoundToInt(FurDrawn / (float)Mathf.Max(1, l.Count)), 1, 14); if (l.Count == 0) return l; var one = new Random(seed); Gather(l, one, unit, true); FurClear = Light(l, unit, null, FurEach, one, 0.18f, s); return l;
        }
        /// Where the fur parts the hide would show: some more hairs grow there.
        static float Close(Sheet s, List<Broad> broad, int seed, float unit, List<Strand> l, int most)
        {
            float cell = 0.42f * unit; var near = new Dictionary<Vector3Int, List<Vector3>>(); void Lay(Strand h) { for (int k = 2; k < Points; k++) { Vector3Int c = Vector3Int.FloorToInt(h.P[k] / cell); if (!near.TryGetValue(c, out List<Vector3> q)) near[c] = q = new List<Vector3>(); q.Add(h.P[k]); } } foreach (Strand h in l) Lay(h);
            int Count(Vector3 p, int enough) { Vector3Int c = Vector3Int.FloorToInt(p / cell); int n = 0; for (int z = -1; z < 2; z++) for (int y = -1; y < 2; y++) for (int x = -1; x < 2; x++) if (near.TryGetValue(c + new Vector3Int(x, y, z), out List<Vector3> q)) foreach (Vector3 v in q) if ((v - p).sqrMagnitude < cell * cell && ++n >= enough) return n; return n; }
            /* as in Fill */ const int Round = 512; int all = (int)(s.Plain / (unit * unit) * 14); var place = new Vector3[Round]; var made = new Strand[Round]; for (int least = 12; least <= 36; least += 12) for (int from = 0; from < all && l.Count < most; from += Round)
            {
                int n = Mathf.Min(Round, all - from), first = from, wish = least; Share(n, i => { Random dice = Dice.Of(seed + wish, first + i); float R() => (float)dice.NextDouble(); int t = s.Pick(R() * s.Area); float x = Mathf.Sqrt(R()), y = R(); var b = new Vector3(1 - x, x * (1 - y), x * y); place[i] = s.At(t, b); made[i] = Count(place[i], wish) >= wish ? null : Fur(s, broad, dice, unit, t, b); }); for (int i = 0; i < n && l.Count < most; i++) if (made[i] != null && Count(place[i], least) < least) { l.Add(made[i]); Lay(made[i]); }
            }
            int seen = 0, few = 0; var luck = new Random(seed); float L() => (float)luck.NextDouble(); for (int i = 0; i < 1500; i++) { int t = s.Pick(L() * s.Area); float x = Mathf.Sqrt(L()), y = L(); var b = new Vector3(1 - x, x * (1 - y), x * y); if (Alpha(s.Image(t), s.Picture(t, b)) < 200) continue; seen++; if (Count(s.At(t, b), 8) < 8) few++; } return seen == 0 ? 0 : (float)few / seen;
        }
        /// One hair. It starts anywhere on the pelt or on a painted fringe, follows the strokes and ends soon after the paint does: the outline stays as it was.
        static Strand Fur(Sheet s, List<Broad> broad, Random dice, float unit, int only = -1, Vector3 start = default)
        {
            float R() => (float)dice.NextDouble(); int t = only < 0 ? s.Pick(R() * s.Area) : only; float x = Mathf.Sqrt(R()), y = R(); Vector3 b = only < 0 ? new Vector3(1 - x, x * (1 - y), x * y) : start; /* a triangle belongs to the pelt as a whole, even where it reaches out of its part of the picture */ bool Painted() => Alpha(s.Image(t), s.Picture(t, b)) >= 90; if (!Painted()) return null; StrandRule r = s.Rule(t); bool loose = !r.Scalp; Vector3 Own() { Vector2 uv = s.Picture(t, b); return Vector3.Lerp(broad[s.R[t]].At(uv), Colour(s.Image(t), uv, 1), 0.5f); } Vector3 ink = Own(); if (r.Dark < 1 && ink.x * 0.3f + ink.y * 0.6f + ink.z * 0.1f > r.Dark * 255) return null;
            float step = 1.9f * unit * r.Length * (0.55f + 0.7f * R()) / (Points - 1), past = 0; bool on = true; Vector3 way = s.Way(t, b); var p = new Vector3[Points]; var m = new Vector3[Points]; var c = new Vector3[Points]; var ids = new uint[Points]; var ws = new uint[Points]; p[0] = s.At(t, b); m[0] = s.Normal(t, b); c[0] = ink; Bones(s, t, b, out ids[0], out ws[0]); int n = 1;
            for (; n < Points; n++)
            {
                Vector3 was = p[n - 1]; if (on && (on = s.Walk(ref t, ref b, 1, step))) { Vector3 to = s.At(t, b) - was; float l = to.magnitude; if (l > 1e-5f && Vector3.Dot(to, way) < 0.3f * l) on = false; else { p[n] = was + to; if (l > 1e-5f) way = to / l; } } /* over the side of a piece: it hangs on for a while */ if (!on) { way = (way + Vector3.down * 0.14f).normalized; p[n] = was + way * (step * 0.9f); }
                bool seen = on && Painted(); if (seen) { past = 0; ink = Vector3.Lerp(ink, Own(), 0.5f); } else if ((past += step) > (on ? 0.5f : 1.6f) * unit) break; m[n] = on ? s.Normal(t, b) : m[n - 1]; c[n] = ink; Bones(s, t, b, out ids[n], out ws[n]);
            }
            float far = step * (n - 1); if (n < 4 || n < Points && far < (only < 0 ? 0.8f : 0.45f) * unit) return null;
            /* it rises from the hide at once and lies down towards its tip; fringes stand off by themselves */ float high = (loose ? 0.07f + 0.12f * R() : 0.14f + 0.20f * R()) * r.Lift * far, sway = (R() - 0.5f) * 0.34f * far, bend = R() * 6.28f, turn = 0.05f * far; var o = new Strand { Fur = true, Stiff = r.Stiff * (0.9f + 0.2f * R()), Length = far, Wide = r.Width };
            for (int i = 0; i < Points; i++)
            {
                float g = i / (Points - 1f), at = g * (n - 1); int k = Mathf.Min((int)at, n - 2); float f = at - k; Vector3 v = Vector3.Lerp(p[k], p[k + 1], f), d = Vector3.Slerp(m[k], m[k + 1], f).normalized, round = v - s.Middle; round.y *= 0.5f; round.Normalize(); if (loose && Vector3.Dot(d, round) < 0) d = -d; Vector3 side = Vector3.Cross((p[k + 1] - p[k]).normalized, d);
                o.P[i] = v + d * (high * (1 - (1 - g) * (1 - g)) - 0.05f * unit * (1 - Mathf.SmoothStep(0, 1, g * 14))) + side * (g * sway + (Mathf.Sin(g * 4 + bend) - Mathf.Sin(bend)) * turn * g); o.N[i] = Vector3.Slerp(d, round, loose ? 0.5f : 0.2f).normalized; int q = f < 0.5f ? k : k + 1; o.B[i] = ids[q]; o.W[i] = ws[q]; o.C[i] = Vector3.Lerp(c[k], c[k + 1], f);
            }
            /* no hair has a corner */ for (int j = 0; j < 3; j++) { Vector3 was = o.P[0]; for (int i = 1; i < Points - 1; i++) { Vector3 now = o.P[i]; o.P[i] = now * 0.5f + (was + o.P[i + 1]) * 0.25f; was = now; } } return o;
        }
    }
}
