// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the legs of a walk or a run do: when each foot stands on the ground, and how fast the ground goes by under it. The original moves a body at one speed and plays its steps at another, so that the feet slide.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    sealed class Gait
    {
        const int N = 96; const float Clear = 2.2f /* so high is a foot lifted at least that goes ahead */;
        /// The frames of a leg; when its foot comes down, for how long it stands, and when the whole sole is on the ground. A, B, X: how far the foot has to be moved so that it stands still on the ground: ahead by A + B * pace, to the side by X. In the air the way from one step to the next is even, and there Y lifts a foot that would be dragged along the ground.
        public sealed class Leg { public int Hip, Knee, Ankle, Tip; public float On, Long, Flat, Pace, Low, Heel, Fold /* 1: the knee bends as that of a man, -1: the other way */; internal readonly float[] A = new float[N + 1], B = new float[N + 1], X = new float[N + 1], Y = new float[N + 1]; }
        public readonly Leg[] Legs = { new Leg(), new Leg() }; public float Length, Pace /* units in a second under a standing foot, as the action is made */, Unit /* 1 for somebody with legs like those of the party */; public int Root; Vector3[][] _tips;
        static float Of(float[] l, float x) { x = Mathf.Repeat(x, 1) * N; int i = Mathf.Min(N - 1, (int)x); return Mathf.Lerp(l[i], l[i + 1], x - i); }
        public Vector3 Shift(Leg l, float time, float pace) { float x = time / Length; return new Vector3(Of(l.X, x), Of(l.Y, x), Of(l.A, x) + pace * Of(l.B, x)); }
        /// How high the foot is in the action.
        public float High(int k, float time) { float x = Mathf.Repeat(time / Length, 1) * N; int i = Mathf.Min(N - 1, (int)x); return Mathf.Lerp(_tips[k][i].y, _tips[k][(i + 1) % N].y, x - i) + Of(Legs[k].Y, x / N); }
        /// Since when the foot stands, in seconds of the action; below 0 while it is in the air.
        public float Stands(Leg l, float time) { float t = Mathf.Repeat(time - l.On, Length); return t <= l.Long ? t : -1; }
        /// 1 while the foot stands, and less the longer it has been in the air or still will be.
        public float Bears(Leg l, float time) { float t = Mathf.Repeat(time - l.On, Length); return t <= l.Long ? 1 : Mathf.SmoothStep(1, 0, Mathf.Min(t - l.Long, Length - t) / 0.16f); }
        public bool Down(Leg l, float time) => Stands(l, time) >= l.Flat;
        /// The time of the action at which the feet are nearest to two places beside the body; held: the foot that has to stand then, or -1.
        public float Match(Vector3 a, Vector3 b, float pace, int held)
        {
            float best = float.MaxValue; int at = 0; for (int n = 0; n < N; n++) { float time = n * Length / N, c = 0; for (int k = 0; k < 2; k++) { Leg l = Legs[k]; Vector3 d = _tips[k][n] + Shift(l, time, pace) - (k == 0 ? a : b); bool stands = Stands(l, time) >= 0; c += (Mathf.Abs(d.z) + 0.3f * Mathf.Abs(d.x)) * (stands ? 2 : 1) + 0.5f * Mathf.Abs(d.y); if (k == held && !stands) c += 8 * Unit; } if (c < best) { best = c; at = n; } } return at * Length / N;
        }

        /// Null for whoever has no feet, hovers, leaps with both feet at once or does not get along.
        public static Gait Make(RwClump c, ActionClip clip)
        {
            ActionClip.PoseKey[][] keys = clip.Baked; float len = clip.Animation == null ? 0 : clip.Animation.Duration; int[] f = ActorModel.FeetOf(c); if (keys == null || len < 0.3f || len > 3.5f || Array.Exists(f, x => x < 0)) return null;
            var track = new Dictionary<int, int>(); for (int i = 0; i < c.Hierarchy.Length && i < keys.Length; i++) if (keys[i].Length > 0) track[c.Hierarchy[i]] = i; int Up(int i) => i < 0 ? -1 : c.Frames[i].Parent;
            var g = new Gait { Length = len, Root = -1 }; var tip = new Vector3[2][]; var heel = new Vector3[2][]; float dt = len / N;
            for (int k = 0; k < 2; k++)
            {
                Leg l = g.Legs[k]; l.Ankle = f[2 * k]; l.Tip = f[2 * k + 1]; l.Knee = Up(l.Ankle); l.Hip = Up(l.Knee); if (l.Hip < 0 || !track.ContainsKey(l.Ankle) || !track.ContainsKey(l.Knee) || !track.ContainsKey(l.Hip)) return null;
                var way = new List<int>(); for (int i = l.Tip; i >= 0; i = Up(i)) way.Insert(0, i); int from = way.IndexOf(l.Hip), ankle = way.IndexOf(l.Ankle); if (ankle != from + 2) return null; int top = way.Find(track.ContainsKey); if (top == l.Hip || k == 1 && top != g.Root) return null; g.Root = top;
                var still = new (Quaternion q, Vector3 p)[way.Count]; for (int i = 0; i < still.Length; i++) { Matrix4x4 m = i == 0 ? Matrix4x4.identity : Space.M(c.Frames[way[i]].Local); still[i] = (Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)), m.GetColumn(3)); }
                tip[k] = new Vector3[N]; heel[k] = new Vector3[N]; var hint = new int[way.Count]; for (int n = 0; n < N; n++)
                {
                    Quaternion r = Quaternion.identity; Vector3 p = Vector3.zero, hip = p, knee = p; for (int i = 0; i < still.Length; i++) { (Quaternion q, Vector3 o) = still[i]; if (track.TryGetValue(way[i], out int t)) Actor.Sample(keys[t], n * dt, ref hint[i], out q, out o); p += r * o; r *= q; if (i == from) hip = p; else if (i == from + 1) knee = p; else if (i == ankle) heel[k][n] = p; }
                    tip[k][n] = p; l.Fold += Vector3.Cross(knee - hip, heel[k][n] - hip).x; if (n == 0) g.Unit += (Vector3.Distance(hip, knee) + Vector3.Distance(knee, heel[k][0])) / 66;
                }
            }
            foreach (Leg l in g.Legs) l.Fold = l.Fold < 0 ? -1 : 1; if (g.Unit < 0.2f) return null; for (int k = 0; k < 2; k++) if (!g.Stance(g.Legs[k], tip[k], heel[k], dt)) return null;
            /* one after the other, and about alike */ Leg a = g.Legs[0], b = g.Legs[1]; float apart = Mathf.Repeat(b.On + b.Long / 2 - a.On - a.Long / 2, len) / len; if (apart < 0.25f || apart > 0.75f || a.Pace > 2.6f * b.Pace || b.Pace > 2.6f * a.Pace) return null; g._tips = tip; g.Pace = (a.Pace * a.Long + b.Pace * b.Long) / (a.Long + b.Long); return g;
        }
        bool Stance(Leg l, Vector3[] tip, Vector3[] heel, float dt)
        {
            int I(int i) => (i % N + N) % N; l.Low = l.Heel = float.MaxValue; for (int i = 0; i < N; i++) { l.Low = Mathf.Min(l.Low, tip[i].y); l.Heel = Mathf.Min(l.Heel, heel[i].y); } if (Mathf.Abs(l.Low) > 8 * Unit) return false;
            Vector3 V(int i) => (tip[I(i + 1)] - tip[I(i - 1)]) / (2 * dt); float H(int i) => Mathf.Min(tip[I(i)].y - l.Low, heel[I(i)].y - l.Heel); bool On(int i) => V(i).z < 0 && H(i) < 2.2f * Unit;
            /* the longest time in which it goes back near the ground */ int at = 0, n = 0; for (int i = 0; i < N; i++) { if (!On(i) || On(i - 1)) continue; int m = 1; while (m < N && On(i + m)) m++; if (m > n) { n = m; at = i; } } if (n < 4 || n > 0.88f * N) return false;
            float Mean() => (tip[I(at)].z - tip[I(at + n - 1)].z) / ((n - 1) * dt); float v = Mean(); while (n > 4 && (-V(at).z < 0.4f * v || H(at) > 1.4f * Unit)) { at++; n--; } while (n > 4 && -V(at + n - 1).z < 0.4f * v) n--; v = Mean(); if (v < 10 * Unit) return false;
            l.Pace = v; l.On = I(at) * dt; l.Long = (n - 1) * dt; int flat = 0; while (flat < n / 2 && tip[I(at + flat)].y - l.Low > 0.8f * Unit) flat++; l.Flat = flat * dt;
            float x = 0, z = 0, mid = (n - 1) / 2f; for (int i = 0; i < n; i++) { x += tip[I(at + i)].x / n; z += tip[I(at + i)].z / n; }
            void Fill(float[] to, Func<int, float> own, Func<int, float> slope)
            {
                for (int i = 0; i < n; i++) to[I(at + i)] = own(i); int gap = N - n + 1; float y0 = own(n - 1), y1 = own(0), m0 = slope(n - 1), m1 = slope(0), soon = Mathf.Min(gap * dt, 0.14f); /* the pace of the ground is soon left and only taken on again before the next step, or the leg would be drawn after it */ float Bump(float t) => t < soon ? t * (1 - t / soon) * (1 - t / soon) : 0;
                for (int i = 1; i < gap; i++) { float s = (float)i / gap; to[I(at + n - 1 + i)] = Mathf.Lerp(y0, y1, s * s * (3 - 2 * s)) + m0 * Bump(i * dt) - m1 * Bump((gap - i) * dt); } to[N] = to[0];
            }
            Fill(l.A, i => z - tip[I(at + i)].z, i => -V(at + i).z); Fill(l.B, i => (mid - i) * dt, i => -1); Fill(l.X, i => x - tip[I(at + i)].x, i => -V(at + i).x);
            float floor = 0; for (int i = 0; i < n; i++) floor += tip[I(at + i)].y / n; for (int i = n; i < N; i++) l.Y[I(at + i)] = Mathf.Max(0, floor + Clear * Unit * Mathf.Sin(Mathf.PI * (i - n + 1) / (N - n + 1)) - tip[I(at + i)].y); l.Y[N] = l.Y[0]; return true;
        }
    }
}
