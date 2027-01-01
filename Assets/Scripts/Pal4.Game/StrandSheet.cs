// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The painted sheets of the original as one surface, and the way that the hair takes over it.
// Sheets that touch each other are one: a strand goes on over the seam from one picture to the next.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class StrandGrowth
    {
        /// Three corners for each triangle, each triangle once, looking outwards.
        sealed partial class Sheet
        {
            public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<(int b0, int b1, int b2, int b3, Vector4 w)> W = new List<(int, int, int, int, Vector4)>(); /* the rule of each triangle */ public readonly List<int> R = new List<int>(); public readonly List<StrandRule> Rules = new List<StrandRule>(); public readonly List<Image> Images = new List<Image>(); public readonly List<Brush> Brushes = new List<Brush>();
            public int[] Id, Next; public Vector3[] Down; public float[] Sum; public float Plain; public Vector3 Middle; Vector4[] _turn; Vector3[] _flow; bool[] _use;
            public int Triangles => P.Count / 3; public StrandRule Rule(int t) => _rule[t]; public Image Image(int t) => _image[t]; public float Area => Sum == null || Sum.Length == 0 ? 0 : Sum[Sum.Length - 1];
            public Vector3 At(int t, Vector3 b) => _p[t * 3] * b.x + _p[t * 3 + 1] * b.y + _p[t * 3 + 2] * b.z;
            public Vector3 Normal(int t, Vector3 b) => (_n[t * 3] * b.x + _n[t * 3 + 1] * b.y + _n[t * 3 + 2] * b.z).normalized;
            public Vector2 Picture(int t, Vector3 b) => _uv[t * 3] * b.x + _uv[t * 3 + 1] * b.y + _uv[t * 3 + 2] * b.z;
            /// Hair is painted here, and not the clear part around it.
            public bool Shown(int t, Vector3 b, int least) { Vector2 uv = Picture(t, b); return _rule[t].Area.Has(uv.x, uv.y) && Alpha(_image[t], uv) >= least; }
            static Vector2 Turned(Vector2 d, float turn) { if (turn == 0) return d; float s = Mathf.Sin(turn * Mathf.Deg2Rad), q = Mathf.Cos(turn * Mathf.Deg2Rad); return new Vector2(d.x * q + d.y * s, d.y * q - d.x * s); }
            /// A way in the picture as a change of the second and third share.
            Vector2 Shares(int t, Vector2 d) { Vector4 m = _turn[t]; return new Vector2(d.x * m.x + d.y * m.y, d.x * m.z + d.y * m.w); }
            /// The way on at a point: in the space of the body, and as a change of the three shares.
            Vector3 Way(int t, Vector3 b, out Vector3 slope)
            {
                Vector3 e1 = _p[t * 3 + 1] - _p[t * 3], e2 = _p[t * 3 + 2] - _p[t * 3]; Vector2 c; if (_flow != null) { Vector3 f = (_flow[t * 3] * b.x + _flow[t * 3 + 1] * b.y + _flow[t * 3 + 2] * b.z).normalized, up = Vector3.Cross(e1, e2); /* the fine turns of the strokes, where they are clear */ if (Rule(t).Fur || !Rule(t).Scalp) { float s = _brush[t].Read(Picture(t, b), out Vector2 d, out bool flat); if ((!flat || Rule(t).Fur) && s > 0.05f) { Vector2 q = Shares(t, Turned(d, Rule(t).Turn)); Vector3 w = (e1 * q.x + e2 * q.y).normalized; if (Rule(t).Fur && Vector3.Dot(w, f) < 0) w = -w; if (Vector3.Dot(w, f) > 0.5f) f = Vector3.Lerp(f, w, (Rule(t).Fur ? 0.4f : 0.75f) * s); } } float two = Mathf.Max(1e-8f, up.sqrMagnitude); c = new Vector2(Vector3.Dot(Vector3.Cross(f, e2), up), Vector3.Dot(Vector3.Cross(e1, f), up)) / two; } else c = Shares(t, Turned(_brush[t].At(Picture(t, b)), Rule(t).Turn));
                Vector3 v = e1 * c.x + e2 * c.y; float l = Mathf.Max(1e-5f, v.magnitude); slope = new Vector3(-(c.x + c.y), c.x, c.y) / l; return v / l;
            }
            public Vector3 Way(int t, Vector3 b) => Way(t, b, out _);
            /// weight: how many strands a rule wants for the same area.
            public void Close(Func<StrandRule, float> weight, bool hair, Vector3 crown)
            {
                Copy(); int n = Triangles; Id = new int[n * 3]; var one = new Dictionary<Vector3Int, int>(); for (int i = 0; i < Id.Length; i++) { Vector3Int k = Vector3Int.RoundToInt(P[i] * 50); if (!one.TryGetValue(k, out int d)) one[k] = d = one.Count; Id[i] = d; } foreach (Vector3 p in P) Middle += p; Middle /= Mathf.Max(1, P.Count);
                /* cloth and hair are stored twice, once for each side: the outer one stays */ var kept = new Dictionary<(int, int, int), int>(); _use = new bool[n]; for (int t = 0; t < n; t++) { int a = Id[t * 3], b = Id[t * 3 + 1], c = Id[t * 3 + 2]; if (a == b || b == c || a == c) continue; int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)); var k = (lo, a + b + c - lo - hi, hi); if (!kept.TryGetValue(k, out int o)) { kept[k] = t; _use[t] = true; } else if (Out(t) > Out(o)) { _use[o] = false; _use[t] = true; kept[k] = t; } }
                float Out(int t) { Vector3 m = At(t, Vector3.one / 3) - Middle; if (hair) m = At(t, Vector3.one / 3) - Axis(crown, At(t, Vector3.one / 3)); return Vector3.Dot(Normal(t, Vector3.one / 3), m.normalized); }
                if (!hair) Sides(); Next = new int[n * 3]; Down = new Vector3[n]; _turn = new Vector4[n]; Sum = new float[n]; float all = 0; for (int i = 0; i < Next.Length; i++) Next[i] = -1;
                for (int t = 0; t < n; t++) { if (!_use[t]) continue; Vector3 e1 = P[t * 3 + 1] - P[t * 3], e2 = P[t * 3 + 2] - P[t * 3]; Vector2 u1 = Uv[t * 3 + 1] - Uv[t * 3], u2 = Uv[t * 3 + 2] - Uv[t * 3]; float det = u1.x * u2.y - u1.y * u2.x; if (Mathf.Abs(det) < 1e-7f) continue; _turn[t] = new Vector4(u2.y, -u2.x, -u1.y, u1.x) / det; Vector2 c = Shares(t, Turned(Vector2.up, Rule(t).Turn)); Vector3 d = e1 * c.x + e2 * c.y; if (d.sqrMagnitude > 1e-10f) Down[t] = d.normalized; }
                if (hair) Comb(crown); else if (Rules.Exists(r => r.Fur)) Drape(crown); Join(); for (int t = 0; t < n; t++) { if (Down[t] != Vector3.zero) { float much = Vector3.Cross(P[t * 3 + 1] - P[t * 3], P[t * 3 + 2] - P[t * 3]).magnitude * 0.5f; Plain += much; all += much * weight(Rule(t)); } Sum[t] = all; } Map();
            }
            /// What lies in the middle of the hair at this height: long hair falls around the body and not around the head.
            public static Vector3 Axis(Vector3 head, Vector3 p) => new Vector3(head.x, Mathf.Min(p.y, head.y), head.z);
            /// Hair does not turn from one triangle to the next. What is painted clearly leads; where nothing can be seen (much of the original is plain black, with its picture turned any way) the hair goes on as it does around, and down.
            void Comb(Vector3 crown)
            {
                int n = Triangles; var at = new Dictionary<int, List<int>>(); var up = new Vector3[n]; var size = new float[n]; var ink = new Vector3[n]; var sure = new float[n]; var rest = new Vector3[n]; var now = new Vector3[n];
                for (int t = 0; t < n; t++)
                {
                    if (!_use[t]) continue; Vector3 e1 = P[t * 3 + 1] - P[t * 3], e2 = P[t * 3 + 2] - P[t * 3], c = Vector3.Cross(e1, e2); size[t] = c.magnitude / 2; if (size[t] < 1e-4f) { _use[t] = false; Down[t] = Vector3.zero; continue; } Vector3 u = up[t] = c.normalized; for (int k = 0; k < 3; k++) { if (!at.TryGetValue(Id[t * 3 + k], out List<int> l)) at[Id[t * 3 + k]] = l = new List<int>(); l.Add(t); }
                    bool scalp = Rule(t).Scalp; if (Down[t] != Vector3.zero) for (int k = 0; k < 4; k++) { Vector3 b = Vector3.one * (k == 3 ? 1 / 3f : 0.15f); if (k < 3) b[k] = 0.7f; float s = Brushes[R[t]].Read(Picture(t, b), out Vector2 d, out bool flat); /* on the sheets hair is painted from above to below; on the head itself it may lie any way in the picture */ if (flat && !scalp) continue; Vector2 q = Shares(t, Turned(d, Rule(t).Turn)); Vector3 v = (e1 * q.x + e2 * q.y).normalized; if (scalp && Vector3.Dot(ink[t], v) < 0) v = -v; ink[t] += v * s; }
                    sure[t] = Mathf.Min(1, ink[t].magnitude / 4); ink[t] = ink[t].normalized; Vector3 fall = Vector3.ProjectOnPlane(Vector3.down, u), off = Vector3.ProjectOnPlane(At(t, Vector3.one / 3) - crown, u).normalized; rest[t] = scalp ? fall * 0.5f + off * 0.2f : Down[t] * 0.12f + fall * 0.3f + off * 0.05f; if (scalp && Vector3.Dot(ink[t], rest[t]) < 0) ink[t] = -ink[t]; now[t] = (ink[t] * (sure[t] * 1.5f) + rest[t] * (1 - 0.85f * sure[t]) + off * 1e-3f).normalized;
                }
                for (int turn = 0; turn < 40; turn++)
                {
                    var o = new Vector3[n]; for (int t = 0; t < n; t++)
                    {
                        if (!_use[t]) continue; Vector3 sum = Vector3.zero; float all = 0; for (int k = 0; k < 3; k++) foreach (int x in at[Id[t * 3 + k]]) { if (x == t || Mathf.Abs(Vector3.Dot(up[t], up[x])) < 0.1f) continue; float w = size[x] * Mathf.Max(0, 0.2f + Vector3.Dot(now[t], now[x])); sum += now[x] * w; all += w; }
                        Vector3 lead = ink[t] * sure[t]; if (Rule(t).Scalp && Vector3.Dot(lead, now[t]) < 0) lead = -lead; /* clear strokes are kept: tufts stand out as they are painted */ float free = 1 - 0.85f * sure[t]; Vector3 v = Vector3.ProjectOnPlane(lead * 1.5f + rest[t] * free + (all > 0 ? sum / all * (1.3f * free) : Vector3.zero), up[t]); o[t] = v.sqrMagnitude > 1e-8f ? v.normalized : now[t];
                    }
                    now = o;
                }
                _flow = new Vector3[n * 3]; for (int t = 0; t < n; t++) { Down[t] = _use[t] ? now[t] : Vector3.zero; if (_use[t]) for (int k = 0; k < 3; k++) { Vector3 v = now[t] * (size[t] * 0.2f); foreach (int x in at[Id[t * 3 + k]]) v += now[x] * (size[x] * Mathf.Max(0, Vector3.Dot(now[t], now[x]) - 0.1f)); _flow[t * 3 + k] = v.normalized; } }
            }
            /// Which triangle comes behind each edge (the one across from corner k). Where several meet the one that the hair goes on to.
            void Join()
            {
                var edge = new Dictionary<(int, int), List<int>>(); (int, int) Key(int t, int k) { int a = Id[t * 3 + (k + 1) % 3], b = Id[t * 3 + (k + 2) % 3]; return a < b ? (a, b) : (b, a); } for (int t = 0; t < Triangles; t++) if (Down[t] != Vector3.zero) for (int k = 0; k < 3; k++) { var key = Key(t, k); if (!edge.TryGetValue(key, out List<int> l)) edge[key] = l = new List<int>(); l.Add(t); }
                for (int t = 0; t < Triangles; t++) if (Down[t] != Vector3.zero) for (int k = 0; k < 3; k++) { float best = -0.1f; foreach (int x in edge[Key(t, k)]) { if (x == t) continue; float d = Vector3.Dot(Down[t], Down[x]) + (R[x] == R[t] ? 0.05f : 0) - (Rule(x).Scalp && !Rule(t).Scalp ? 0.1f : 0); if (d > best) { best = d; Next[t * 3 + k] = x; } } }
            }
            /// Something painted lies right above this place.
            public bool Covers(Vector3 o, Vector3 d, float reach) => Hit(o, d, reach, true, false) >= 0;
            /// How far it is to the painted surface that way (or only to the head itself), below 0 when there is none.
            public float Hit(Vector3 o, Vector3 d, float reach, bool any, bool scalp)
            {
                if (any) o += d * (reach * 0.03f); float best = -1;
                int[] near = Near(o.x, o.y, o.z, reach, out int first, out int last); for (int at = first; at < last; at++) { int k = near[at]; Vector4 c = _ball[k]; float cx = c.x - o.x, cy = c.y - o.y, cz = c.z - o.z, r = c.w + reach; if (cx * cx + cy * cy + cz * cz > r * r || scalp && !_rule[k].Scalp) continue; Vector3 a = _p[k * 3], e = _p[k * 3 + 1] - a, f = _p[k * 3 + 2] - a, h = Vector3.Cross(d, f); float det = Vector3.Dot(e, h); if (det < 1e-6f && det > -1e-6f) continue; float i = 1 / det; Vector3 s = o - a; float u = i * Vector3.Dot(s, h); if (u < 0 || u > 1) continue; Vector3 q = Vector3.Cross(s, e); float v = i * Vector3.Dot(d, q); if (v < 0 || u + v > 1) continue; float far = i * Vector3.Dot(f, q); if (far <= 0 || far >= reach || best >= 0 && far >= best) continue; if (Shown(k, new Vector3(1 - u - v, u, v), 110)) { best = far; if (any) return best; } } return best;
            }
            public int Pick(float x) { int i = Array.BinarySearch(Sum, x); if (i < 0) i = ~i; i = Mathf.Min(i, Sum.Length - 1); while (i > 0 && Sum[i - 1] >= Sum[i]) i--; return i; }
            /// Some sheets only lie next to each other: from the edge of one to the next that goes the same way.
            public bool Leap(ref int t, ref Vector3 b, float sign, float reach)
            {
                Vector3 p = At(t, b), d = Way(t, b, out _), to = p + d * (sign * reach * 0.5f), at = b; float best = reach * reach; int got = -1;
                int[] near = Near(to.x, to.y, to.z, reach, out int first, out int last); for (int i = first; i < last; i++)
                {
                    int k = near[i]; Vector4 c = _ball[k]; float cx = c.x - to.x, cy = c.y - to.y, cz = c.z - to.z, r = c.w + reach; if (cx * cx + cy * cy + cz * cz > r * r || k == t || Vector3.Dot(Down[k], d) < 0.75f) continue; Vector3 a = _p[k * 3], e = _p[k * 3 + 1] - a, f = _p[k * 3 + 2] - a, q = to - a; float ee = Vector3.Dot(e, e), ef = Vector3.Dot(e, f), ff = Vector3.Dot(f, f), qe = Vector3.Dot(q, e), qf = Vector3.Dot(q, f), det = ee * ff - ef * ef; if (det < 1e-9f) continue;
                    float v = Mathf.Max(0, (ff * qe - ef * qf) / det), w = Mathf.Max(0, (ee * qf - ef * qe) / det); if (v + w > 1) { float m = v + w; v /= m; w /= m; } var s = new Vector3(1 - v - w, v, w); Vector3 x = a + e * v + f * w; float far = (x - to).sqrMagnitude; if (far >= best || Vector3.Dot(x - p, d) * sign < reach * 0.05f || !Shown(k, s, 110)) continue; best = far; got = k; at = s;
                }
                if (got < 0) return false; t = got; b = at; return true;
            }
            /// Goes on along the hair (or against it) by one step. False at the edge of the sheet.
            public bool Walk(ref int t, ref Vector3 b, float sign, float step)
            {
                for (int guard = 0; guard < 24; guard++)
                {
                    if (Down[t] == Vector3.zero) return false; Way(t, b, out Vector3 d); d *= sign; float far = step; int k = -1; for (int i = 0; i < 3; i++) if (d[i] < -1e-7f) { float x = Mathf.Max(0, b[i]) / -d[i]; if (x < far) { far = x; k = i; } } b += d * far; step -= far; if (k < 0) return true; int o = Next[t * 3 + k]; if (o < 0) return false;
                    Vector3 c = Vector3.zero; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (Id[o * 3 + i] == Id[t * 3 + j]) c[i] = Mathf.Max(0, b[j]); float m = c.x + c.y + c.z; if (m < 1e-6f) return false; b = c / m; t = o;
                }
                return false;
            }
        }
    }
}
