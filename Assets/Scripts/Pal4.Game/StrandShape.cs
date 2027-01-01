// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What makes single strands a head of hair: the skull they grow from, how much light gets through the others to each of them, and their colour without the shine that is painted on the original.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using Random = System.Random;

namespace Pal4.Game
{
    public sealed partial class StrandGrowth
    {
        /// The head below the hair: how far it reaches in every direction, a little less than the first thing that lies there.
        public sealed class Skull
        {
            public const int Round = 36, High = 18, Count = Round * (High + 1); public readonly Vector3 Middle; public readonly int Bone; public readonly float[] Far = new float[Round * (High + 1)];
            public static Vector3 Way(int x, int y) { float a = x * Mathf.PI * 2 / Round, b = y * Mathf.PI / High, s = Mathf.Sin(b); return new Vector3(Mathf.Cos(a) * s, Mathf.Cos(b), Mathf.Sin(a) * s); }
            public float At(Vector3 d) { float y = Mathf.Acos(Mathf.Clamp(d.y, -1, 1)) / Mathf.PI * High, x = Mathf.Atan2(d.z, d.x) / (Mathf.PI * 2) * Round; if (x < 0) x += Round; int i = (int)x, j = Mathf.Min((int)y, High - 1); float f = x - i, g = y - j; i %= Round; int k = (i + 1) % Round; return Mathf.Lerp(Mathf.Lerp(Far[j * Round + i], Far[j * Round + k], f), Mathf.Lerp(Far[(j + 1) * Round + i], Far[(j + 1) * Round + k], f), g); }
            public bool Inside(Vector3 p) { Vector3 d = p - Middle; float l = d.magnitude; return l < 0.01f || l < At(d / l); }
            /// All triangles of the head and of the hair, three corners each.
            public Skull(Vector3 middle, int bone, List<Vector3> all, int hair, float unit)
            {
                Middle = middle; Bone = bone; int n = all.Count / 3; var known = new List<float>(); Share(High + 1, y => { for (int x = 0; x < Round; x++)
                {
                    Vector3 d = Way(x, y); float best = -1; for (int k = 0; k < n; k++) { Vector3 a = all[k * 3], e = all[k * 3 + 1] - a, f = all[k * 3 + 2] - a, h = Vector3.Cross(d, f); float det = Vector3.Dot(e, h); if (det < 1e-7f && det > -1e-7f) continue; float i = 1 / det; Vector3 s = middle - a; float u = i * Vector3.Dot(s, h); if (u < -0.01f || u > 1.01f) continue; Vector3 q = Vector3.Cross(s, e); float v = i * Vector3.Dot(d, q); if (v < -0.01f || u + v > 1.01f) continue; float far = i * Vector3.Dot(f, q); /* the eyes lie deeper than what is around them */ if (k * 3 >= hair) far *= 0.68f; if (far > 1.5f * unit && (best < 0 || far < best)) best = far; }
                    Far[y * Round + x] = best;
                } }); for (int y = 1; y < High / 2; y++) for (int x = 0; x < Round; x++) if (Far[y * Round + x] > 0) known.Add(Far[y * Round + x]);
                known.Sort(); float usual = known.Count == 0 ? 4 * unit : known[known.Count / 2]; for (int i = 0; i < Far.Length; i++) Far[i] = (Far[i] < 0 ? usual * 0.8f : Mathf.Min(Far[i], usual * 1.12f)) * 0.95f;
                foreach (int y in new[] { 0, High }) { float least = 1e9f; for (int x = 0; x < Round; x++) least = Mathf.Min(least, Far[y * Round + x]); for (int x = 0; x < Round; x++) Far[y * Round + x] = least; }
                /* round, but never further out than what was found */ for (int turn = 0; turn < 3; turn++) { var o = (float[])Far.Clone(); for (int y = 1; y < High; y++) for (int x = 0; x < Round; x++) Far[y * Round + x] = Mathf.Min(o[y * Round + x], (o[y * Round + x] * 2 + o[y * Round + (x + 1) % Round] + o[y * Round + (x + Round - 1) % Round] + o[(y - 1) * Round + x] + o[(y + 1) * Round + x]) / 6 + 0.04f * unit); }
            }
        }

        /// Hair as a cloud: how thick it lies in each small box of space.
        sealed class Cloud
        {
            readonly float[] _d; readonly int _x, _y, _z; readonly float _s; readonly Vector3 _lo; static readonly Vector3[] Ways = Make(); static readonly float[] Steps = { 0.5f, 0.7f, 0.9f, 1.2f, 1.6f, 2.1f, 2.8f, 3.6f };
            static Vector3[] Make() { var l = new List<Vector3> { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }; for (int i = 0; i < 8; i++) l.Add(new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1).normalized); return l.ToArray(); }
            public Cloud(Vector3 lo, Vector3 hi, float size) { Vector3 all = hi - lo; while ((all.x / size + 4) * (all.y / size + 4) * (all.z / size + 4) > 500000) size *= 1.15f; _s = size; _lo = lo - Vector3.one * (size * 1.5f); _x = (int)(all.x / size) + 5; _y = (int)(all.y / size) + 5; _z = (int)(all.z / size) + 5; _d = new float[_x * _y * _z]; }
            /// Length times width of what lies here.
            public void Add(Vector3 p, float much) { p = (p - _lo) / _s; int x = (int)p.x, y = (int)p.y, z = (int)p.z; if (x < 0 || y < 0 || z < 0 || x + 1 >= _x || y + 1 >= _y || z + 1 >= _z) return; float u = p.x - x, v = p.y - y, w = p.z - z; much /= _s * _s * _s; for (int k = 0; k < 8; k++) _d[((z + (k >> 2)) * _y + y + (k >> 1 & 1)) * _x + x + (k & 1)] += much * ((k & 1) == 0 ? 1 - u : u) * ((k & 2) == 0 ? 1 - v : v) * (k < 4 ? 1 - w : w); }
            float At(Vector3 p) { p = (p - _lo) / _s; int x = (int)p.x, y = (int)p.y, z = (int)p.z; if (x < 0 || y < 0 || z < 0 || x + 1 >= _x || y + 1 >= _y || z + 1 >= _z) return 0; float u = p.x - x, v = p.y - y, w = p.z - z, o = 0; for (int k = 0; k < 8; k++) o += _d[((z + (k >> 2)) * _y + y + (k >> 1 & 1)) * _x + x + (k & 1)] * ((k & 1) == 0 ? 1 - u : u) * ((k & 2) == 0 ? 1 - v : v) * (k < 4 ? 1 - w : w); return o; }
            /// Which part of the light from all around comes to a place, and from which side more of it: light from d is all + way * d.
            public void Open(Vector3 p, Skull head, out float all, out Vector3 way)
            {
                all = 0; way = Vector3.zero; foreach (Vector3 d in Ways) { float dark = 0, far = 0.3f * _s; foreach (float k in Steps) { float step = k * _s; Vector3 q = p + d * (far + step * 0.5f); far += step; dark += At(q) * step; if (head != null && head.Inside(q)) { dark += 3; break; } if (dark > 5) break; } float left = Mathf.Exp(-dark); all += left; way += d * left; } all /= Ways.Length; way *= 3f / Ways.Length;
            }
        }

        static uint Side(Vector3 v) { uint F(float x) => (uint)Mathf.RoundToInt(Mathf.Clamp01(x / 3 + 0.5f) * 1023); return F(v.x) | F(v.y) << 10 | F(v.z) << 20; }
        /// How much light comes to every point of the hair. Those that get most of it come first. Gives the middle of all.
        static float Light(List<Strand> l, float unit, Skull head, int each, Random dice, float dark = 0.07f, Sheet hide = null)
        {
            Vector3 lo = Vector3.one * 1e9f, hi = -lo; foreach (Strand s in l) foreach (Vector3 p in s.P) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); } float cell = 0.5f * unit; var cloud = new Cloud(lo, hi, cell); /* hair is not black: light goes through one strand and on from it to the next. dark: how much of it stays. None comes through the hide below fur */ if (hide != null) for (int t = 0; t < hide.Triangles; t++) { if (hide.Down[t] == Vector3.zero || !hide.Rule(t).Scalp) continue; float area = Vector3.Cross(hide.P[t * 3 + 1] - hide.P[t * 3], hide.P[t * 3 + 2] - hide.P[t * 3]).magnitude / 2; int n = Mathf.CeilToInt(area / (0.15f * unit * unit)); for (int i = 0; i < n; i++) { float x = Mathf.Sqrt((0.5f + i * 0.7548777f) % 1), y = (0.5f + i * 0.5698403f) % 1; var b = new Vector3(1 - x, x * (1 - y), x * y); cloud.Add(hide.At(t, b) - hide.Normal(t, b) * (0.45f * unit), 5 * area / n); } }
            foreach (Strand s in l) { float much = Thick * unit * each * s.Wide * dark; for (int k = 0; k + 1 < Points; k++) { Vector3 a = s.P[k], b = s.P[k + 1]; float far = Vector3.Distance(a, b); int n = Mathf.Max(1, Mathf.CeilToInt(far / cell)); for (int i = 0; i < n; i++) cloud.Add(Vector3.Lerp(a, b, (i + 0.5f) / n), far / n * much * (1 - 0.6f * k / Points)); } }
            var order = new float[l.Count]; var all = l.ToArray(); Share(all.Length, i => { Strand s = all[i]; s.Open = new float[Points]; s.Way = new Vector3[Points]; for (int k = 0; k < Points; k += k == Points - 2 ? 1 : 2) cloud.Open(s.P[k], head, out s.Open[k], out s.Way[k]); for (int k = 1; k < Points - 1; k += 2) { s.Open[k] = (s.Open[k - 1] + s.Open[k + 1]) / 2; s.Way[k] = (s.Way[k - 1] + s.Way[k + 1]) / 2; } float sum = 0; for (int k = 3; k < Points; k++) sum += s.Open[k]; order[i] = -sum / (Points - 3); }); float middle = 0; foreach (float x in order) middle -= x / order.Length;
            for (int i = 0; i < order.Length; i++) order[i] += (float)dice.NextDouble() * 0.12f; Array.Sort(order, all); l.Clear(); l.AddRange(all); return middle;
        }
        /// The head as the hair tells: the bone that most of its upper corners hang on, and what lies around the middle of it.
        static Skull HeadOf(RwClump c, List<StrandRule> rules, float unit)
        {
            bool Mine(string texture, float u, float v) { foreach (StrandRule r in rules) if (!r.Fur && r.Texture.Equals(texture, StringComparison.OrdinalIgnoreCase) && r.Area.Has(u, v)) return true; return false; } int Bone(RwMesh g, int j) { int best = 0; for (int k = 1; k < 4; k++) if (g.BoneWeights[j * 4 + k] > g.BoneWeights[j * 4 + best]) best = k; return g.BoneIndices[j * 4 + best]; }
            var hair = new List<Vector3>(); var on = new List<int>(); var rest = new List<(int bone, Vector3 a, Vector3 b, Vector3 c)>(); foreach (RwAtomic a in c.Atomics) { RwMesh g = c.Geometries[a.Geometry]; if (!a.Visible || g.Hook.Length > 0 || g.BoneIndices == null || g.Uv0 == null) continue; foreach (var part in g.Parts) { List<int> l = part.Value; for (int i = 0; i + 2 < l.Count; i += 3) { float u = (g.Uv0[l[i]].X + g.Uv0[l[i + 1]].X + g.Uv0[l[i + 2]].X) / 3, v = (g.Uv0[l[i]].Y + g.Uv0[l[i + 1]].Y + g.Uv0[l[i + 2]].Y) / 3; if (Mine(part.Key.Texture, u, v)) for (int k = 0; k < 3; k++) { hair.Add(Space.V(g.Positions[l[i + k]])); on.Add(Bone(g, l[i + k])); } else rest.Add((Bone(g, l[i]), Space.V(g.Positions[l[i]]), Space.V(g.Positions[l[i + 1]]), Space.V(g.Positions[l[i + 2]]))); } } }
            if (hair.Count == 0) return null; float top = -1e9f; foreach (Vector3 p in hair) top = Mathf.Max(top, p.y); var votes = new Dictionary<int, int>(); int bone = -1; for (int i = 0; i < hair.Count; i++) if (hair[i].y > top - 9 * unit) { votes.TryGetValue(on[i], out int n); votes[on[i]] = ++n; if (bone < 0 || n > votes[bone]) bone = on[i]; }
            Vector3 lo = Vector3.one * 1e9f, hi = -lo; for (int i = 0; i < hair.Count; i++) if (on[i] == bone && hair[i].y > top - 9 * unit) { lo = Vector3.Min(lo, hair[i]); hi = Vector3.Max(hi, hair[i]); } int own = hair.Count; foreach (var t in rest) if (t.bone == bone) { hair.Add(t.a); hair.Add(t.b); hair.Add(t.c); } return new Skull(new Vector3((lo.x + hi.x) / 2, top - 4.8f * unit, (lo.z + hi.z) / 2), bone, hair, own, unit);
        }

        /// The colour of hair without the single strokes and the shine that are painted: an eighth as large, and soft.
        sealed class Broad
        {
            readonly int _w, _h; readonly Vector4[] _c; public readonly Vector3 Mean;
            public Broad(Image m, BodyArea area, int least = 0)
            {
                _w = Mathf.Max(1, m.Width / 8); _h = Mathf.Max(1, m.Height / 8); _c = new Vector4[_w * _h]; var all = Vector4.zero; for (int y = 0; y < m.Height; y++) for (int x = 0; x < m.Width; x++) { int i = (y * m.Width + x) * 4; if (m.Rgba[i + 3] < 60 || !area.Has((x + 0.5f) / m.Width, 1 - (y + 0.5f) / m.Height)) continue; var v = new Vector4(m.Rgba[i], m.Rgba[i + 1], m.Rgba[i + 2], 1); /* what is plain black there is no fur */ if (v.x < least && v.y < least && v.z < least) continue; all += v; _c[Mathf.Min(_h - 1, y / 8) * _w + Mathf.Min(_w - 1, x / 8)] += v; } Mean = all.w < 1 ? new Vector3(60, 45, 40) : (Vector3)all / all.w;
                for (int turn = 0; turn < 3; turn++) { var o = (Vector4[])_c.Clone(); for (int y = 0; y < _h; y++) for (int x = 0; x < _w; x++) { Vector4 s = Vector4.zero; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) s += o[Mathf.Clamp(y + b, 0, _h - 1) * _w + (x + a + _w) % _w]; _c[y * _w + x] = s / 9; } }
            }
            public Vector3 At(Vector2 uv) { float u = uv.x - Mathf.Floor(uv.x), v = uv.y - Mathf.Floor(uv.y); Vector4 c = _c[Mathf.Clamp((int)((1 - v) * _h), 0, _h - 1) * _w + Mathf.Min(_w - 1, (int)(u * _w))]; return c.w < 0.5f ? Mean : (Vector3)c / c.w; }
        }
    }
}
