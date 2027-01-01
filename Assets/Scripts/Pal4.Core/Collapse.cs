// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Falling down and getting up. The original has only the picture of somebody who lies there (Z12), and its people are on the ground at once. Here the way between the poses that it has is made: a start from the blow, the knees give way (Z11), and the body falls forward; first the hip, then the chest, then head and arms.

using System;
using System.Collections.Generic;

namespace Pal4.Core
{
    public sealed class Collapse
    {
        /// Seconds of a fall: the body begins to tip over, the knees are down, the body has landed, nothing moves any more. And of getting up: on the knees, on the feet.
        public const float Tips = 0.46f, Kneels = 0.52f, Lands = 1.04f, Rests = 1.26f, Knees = 0.68f, Stands = 1.22f; const float Rate = 30, Gives = 0.1f, Latest = 0.16f;
        struct Q
        {
            public float X, Y, Z, W; public Q(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
            public static Q operator *(Q a, Q b) => new Q(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X, a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
            public Q Back => new Q(-X, -Y, -Z, W);
            public Vec3 On(Vec3 v) { Vec3 u = new Vec3(X, Y, Z), t = Cross(u, v); t = t + t; return v + Mul(t, W) + Cross(u, t); }
            public Q Unit() { float n = (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W); return n < 1e-9f ? new Q(0, 0, 0, 1) : new Q(X / n, Y / n, Z / n, W / n); }
            public static Q Mix(Q a, Q b, float t)
            {
                if (t <= 0) return a; if (t >= 1) return b; float d = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W, s = 1; if (d < 0) { d = -d; s = -1; } float p = 1 - t, q = t;
                if (d < 0.9995f) { double w = Math.Acos(d), n = Math.Sin(w); p = (float)(Math.Sin(p * w) / n); q = (float)(Math.Sin(q * w) / n); } q *= s; return new Q(a.X * p + b.X * q, a.Y * p + b.Y * q, a.Z * p + b.Z * q, a.W * p + b.W * q).Unit();
            }
            public static Q Axes(Vec3 x, Vec3 y, Vec3 z)
            {
                float t = x.X + y.Y + z.Z; if (t > 0) { float s = (float)Math.Sqrt(t + 1) * 2; return new Q((y.Z - z.Y) / s, (z.X - x.Z) / s, (x.Y - y.X) / s, s / 4).Unit(); }
                if (x.X > y.Y && x.X > z.Z) { float s = (float)Math.Sqrt(1 + x.X - y.Y - z.Z) * 2; return new Q(s / 4, (y.X + x.Y) / s, (z.X + x.Z) / s, (y.Z - z.Y) / s).Unit(); }
                if (y.Y > z.Z) { float s = (float)Math.Sqrt(1 + y.Y - x.X - z.Z) * 2; return new Q((y.X + x.Y) / s, s / 4, (z.Y + y.Z) / s, (z.X - x.Z) / s).Unit(); }
                { float s = (float)Math.Sqrt(1 + z.Z - x.X - y.Y) * 2; return new Q((z.X + x.Z) / s, (z.Y + y.Z) / s, s / 4, (x.Y - y.X) / s).Unit(); }
            }
            public static Q About(Vec3 axis, float angle) { float s = (float)Math.Sin(angle / 2); return new Q(axis.X * s, axis.Y * s, axis.Z * s, (float)Math.Cos(angle / 2)); }
        }
        static Vec3 Mul(Vec3 v, float k) => new Vec3(v.X * k, v.Y * k, v.Z * k); static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z; static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); static float Size(Vec3 v) => (float)Math.Sqrt(Dot(v, v));
        static Vec3 Unit(Vec3 v, Vec3 or) { float n = Size(v); return n < 1e-5f ? or : Mul(v, 1 / n); } static float Mix(float a, float b, float t) => a + (b - a) * t; static Vec3 Mix(Vec3 a, Vec3 b, float t) => a + Mul(b - a, t); static float Part(float t, float from, float to) => Math.Max(0, Math.Min(1, (t - from) / (to - from)));
        sealed class Pose { public Q[] Own, All; public Vec3[] From, At; }
        sealed class Limb { public int Root, Middle, End; public int[] Rest; public bool Left; }

        readonly RwClump _c; readonly int[] _track, _parent; readonly bool[] _trunk; readonly float[] _late; readonly Limb[] _legs, _arms; readonly Q[] _still; readonly int _hip;
        Collapse(RwClump c)
        {
            _c = c; int n = c.Frames.Count; _track = new int[n]; _parent = new int[n]; _trunk = new bool[n]; _late = new float[n]; _still = new Q[n];
            for (int i = 0; i < n; i++) { _track[i] = -1; _parent[i] = c.Frames[i].Parent; Mat m = c.Frames[i].Local; _still[i] = i == 0 ? new Q(0, 0, 0, 1) : Q.Axes(m.Right, m.Up, m.At); } for (int i = 0; i < c.Hierarchy.Length; i++) _track[c.Hierarchy[i]] = i;
            int Of(uint id) { for (int i = 0; i < n; i++) if (c.Frames[i].HAnimId == id) return i; throw new InvalidOperationException("no bone " + id); }
            bool Under(int i, int root) { while (i >= 0 && i != root) i = _parent[i]; return i == root; } int[] Below(int root, bool body) { var l = new List<int>(); for (int i = root + 1; i < n; i++) if (Under(i, root) && (!body || c.Frames[i].HAnimId < 2000)) l.Add(i); return l.ToArray(); }
            /* hip, loins, chest, neck, head: the higher, the later */ uint[] trunk = { 1000, 1045, 1094, 1095, 1096, 1040, 1001 }; float[] late = { 0, 0, 0.01f, 0.025f, 0.04f, 0.07f, 0.1f }; _hip = Of(1000);
            for (int i = 0; i < n; i++) _late[i] = 0.05f; for (int i = 0; i < trunk.Length; i++) { int f = Of(trunk[i]); _trunk[f] = true; _late[f] = late[i]; }
            Limb Leg(uint a, uint b, uint e, bool left) { var l = new Limb { Root = Of(a), Middle = Of(b), End = Of(e), Left = left }; l.Rest = Below(l.End, true); foreach (int i in new[] { l.Root, l.Middle, l.End }) _late[i] = 0; foreach (int i in Below(l.End, false)) _late[i] = 0; return l; }
            _legs = new[] { Leg(1023, 1002, 1019, true), Leg(1077, 1056, 1073, false) };
            Limb Arm(uint a, uint hand, bool left) { var l = new Limb { Root = Of(a), End = Of(hand), Left = left }; l.Middle = _parent[l.End]; l.Rest = Below(l.Root, true); foreach (int i in Below(l.Root, false)) _late[i] = Latest - 0.02f; _late[l.Root] = 0.08f; _late[l.Middle] = 0.11f; _late[l.End] = 0.13f; return l; }
            _arms = new[] { Arm(1039, 1021, true), Arm(1093, 1075, false) };
        }
        static (Q, Vec3) Key(List<AnimKey> l, float t)
        {
            int i = 0; while (i + 1 < l.Count && l[i + 1].Time <= t) i++; AnimKey a = l[i]; Q q = new Q(a.X, a.Y, a.Z, a.W); if (i + 1 >= l.Count) return (q, a.Pos); AnimKey b = l[i + 1]; float k = b.Time - a.Time > 1e-6f ? Part(t, a.Time, b.Time) : 0; return (Q.Mix(q, new Q(b.X, b.Y, b.Z, b.W), k), Mix(a.Pos, b.Pos, k));
        }
        Pose Read(RwAnimation a, float t)
        {
            int n = _parent.Length; var p = new Pose { Own = new Q[n], All = new Q[n], From = new Vec3[n], At = new Vec3[n] };
            for (int i = 0; i < n; i++) { int k = _track[i]; if (k >= 0 && k < a.Tracks.Count && a.Tracks[k].Count > 0) (p.Own[i], p.From[i]) = Key(a.Tracks[k], t); else { p.Own[i] = _still[i]; p.From[i] = i == 0 ? default : _c.Frames[i].Local.Pos; } } Stand(p, 0); return p;
        }
        /// Where every bone is, from the given one on.
        void Stand(Pose p, int from) { for (int i = from; i < _parent.Length; i++) { int u = _parent[i]; if (u < 0) { p.All[i] = p.Own[i]; p.At[i] = p.From[i]; } else { p.All[i] = p.All[u] * p.Own[i]; p.At[i] = p.At[u] + p.All[u].On(p.From[i]); } } }
        static float Low(Pose p, Limb l, bool root) { float y = root ? p.At[l.End].Y : Math.Min(p.At[l.Middle].Y, p.At[l.End].Y); foreach (int i in l.Rest) y = Math.Min(y, p.At[i].Y); return y; }


        /// How a leg reaches from the hip to the ankle: the knee is a hinge, and may still turn about the line between the two.
        sealed class Reach { public Vec3 Hip, To, Way, Front, Side; public Q Foot; public float Along, Off, Turn, Floor, One, Two; public Vec3 Knee(float x) => Hip + Mul(Way, Along) + Mul(Mul(Front, (float)Math.Cos(x)) + Mul(Side, (float)Math.Sin(x)), Off); }
        static readonly Vec3 Hinge = new Vec3(-1, 0, 0); static Vec3 Across(Vec3 v, Vec3 way) => Unit(v - Mul(way, Dot(v, way)), v);
        static float TurnOf(Pose p, Limb l) { Vec3 d = Unit(p.At[l.End] - p.At[l.Root], new Vec3(0, -1, 0)), side = Across(Hinge, d), h = Across(p.All[l.Root].On(new Vec3(0, 0, 1)), d); return (float)Math.Atan2(Dot(h, Cross(d, side)), Dot(h, side)); }
        static float Round(float a, float b, float t) { float d = (float)Math.IEEERemainder(b - a, 2 * Math.PI); return a + d * t; }
        /// And slides away over the ground by push, for a knee that sweeps from the front to the back needs a leg that is not folded.
        Reach Leg(Pose p, Limb l, Pose a, Pose b, Pose c, float u, float v, float push)
        {
            float M(float x, float y, float z) => Mix(Mix(x, y, u), z, v); var r = new Reach { Hip = p.At[l.Root], To = Mix(Mix(a.At[l.End], b.At[l.End], u), c.At[l.End], v), Foot = Q.Mix(Q.Mix(a.All[l.End], b.All[l.End], u), c.All[l.End], v), One = Size(p.From[l.Middle]), Two = Size(p.From[l.End]) };
            /* the foot keeps to the ground, whatever it turns to */ p.At[l.End] = r.To; p.All[l.End] = r.Foot; foreach (int i in l.Rest) { int up = _parent[i]; p.All[i] = p.All[up] * p.Own[i]; p.At[i] = p.At[up] + p.All[up].On(p.From[i]); } r.To.Y += M(Low(a, l, true), Low(b, l, true), Low(c, l, true)) - Low(p, l, true);
            Vec3 d = r.To - r.Hip; if (push > 0) { Vec3 flat = new Vec3(d.X, 0, d.Z); r.To = r.To + Mul(Unit(flat + new Vec3(0, 0, -0.5f * Size(d)), new Vec3(0, 0, -1)), push); d = r.To - r.Hip; } float far = Size(d), most = r.One + r.Two - 0.001f, least = Math.Abs(r.One - r.Two) + 0.5f; r.Way = Unit(d, new Vec3(0, -1, 0)); if (far > most || far < least) { far = Math.Max(least, Math.Min(most, far)); r.To = r.Hip + Mul(r.Way, far); }
            r.Along = (r.One * r.One - r.Two * r.Two + far * far) / (2 * far); r.Off = (float)Math.Sqrt(Math.Max(0, r.One * r.One - r.Along * r.Along)); r.Side = Across(Hinge, r.Way); r.Front = Cross(r.Side, r.Way); r.Turn = Round(Round(TurnOf(a, l), TurnOf(b, l), u), TurnOf(c, l), v);
            /* the knee goes the straight way from where it was to where it will be, as near as the leg lets it; a straight leg only turns */ Vec3 near = Mix(Mix(a.At[l.Middle], b.At[l.Middle], u), c.At[l.Middle], v) - r.Hip - Mul(r.Way, r.Along) + Mul(Mul(r.Front, (float)Math.Cos(r.Turn)) + Mul(r.Side, (float)Math.Sin(r.Turn)), 2); r.Turn = (float)Math.Atan2(Dot(near, r.Side), Dot(near, r.Front)); r.Floor = M(Math.Min(3, a.At[l.Middle].Y), Math.Min(3, b.At[l.Middle].Y), Math.Min(3, c.At[l.Middle].Y)); return r;
        }
        /// How far something has to turn to be above its floor; the highest it can come, if that is not enough.
        static float Needs(Func<float, float> high, float floor, float most) { if (high(0) >= floor) return 0; float lo = 0, hi = 0, best = high(0), at = 0; for (float x = 0.05f; x < most; x += 0.05f) { float y = high(x); if (y > best) { best = y; at = x; } if (y >= floor) { hi = x; break; } lo = x; } if (hi == 0) return at; for (int i = 0; i < 10; i++) { float m = (lo + hi) / 2; if (high(m) < floor) lo = m; else hi = m; } return hi; }
        void Bend(Pose p, Limb l, Reach r, float x)
        {
            Vec3 knee = r.Knee(x), h = Mul(r.Side, (float)Math.Cos(x)) + Mul(Cross(r.Way, r.Side), (float)Math.Sin(x)), x1 = Mul(knee - r.Hip, 1 / r.One), x2 = Mul(r.To - knee, 1 / r.Two); Q thigh = Q.Axes(x1, Cross(h, x1), h), calf = Q.Axes(x2, Cross(h, x2), h); p.Own[l.Root] = p.All[_parent[l.Root]].Back * thigh; p.Own[l.Middle] = thigh.Back * calf; p.Own[l.End] = calf.Back * r.Foot;
        }
        /// An arm that would go below the ground is lifted from the shoulder, about this axis and by so much.
        static Vec3 Lifts(Pose p, Limb l) { Vec3 r = p.At[l.End] - p.At[l.Root]; return Cross(Unit(new Vec3(r.X, 0, r.Z) + new Vec3(0, 0, 0.4f * Size(r)), new Vec3(0, 0, 1)), new Vec3(0, 1, 0)); }
        float Arm(Pose p, Limb l, Pose a, Pose b, Pose c, float u, float v)
        {
            float floor = Math.Min(1.5f, Mix(Mix(Low(a, l, false), Low(b, l, false), u), Low(c, l, false), v)); Vec3 s = p.At[l.Root], axis = Lifts(p, l); var points = new List<Vec3> { p.At[l.Middle] - s, p.At[l.End] - s }; foreach (int i in l.Rest) points.Add(p.At[i] - s);
            return Needs(x => { Q q = Q.About(axis, x); float y = float.MaxValue; foreach (Vec3 o in points) y = Math.Min(y, s.Y + q.On(o).Y); return y; }, floor, 1.9f);
        }
        /// Nothing jerks: what is needed for one picture begins a little earlier and ends a little later.
        static float[] Calm(float[] x) { int n = x.Length; float At(int i) => x[Math.Max(0, Math.Min(n - 1, i))]; var y = new float[n]; for (int i = 0; i < n; i++) y[i] = Math.Max(At(i), Math.Max(At(i - 1), At(i + 1))); return Even(Even(y, n), n); }
        static float[] Even(float[] y, int n) { float At(int i) => y[Math.Max(0, Math.Min(n - 1, i))]; var z = new float[y.Length]; for (int i = 0; i < n; i++) z[i] = (At(i - 2) + 2 * At(i - 1) + 3 * At(i) + 2 * At(i + 1) + At(i + 2)) / 9; return z; }
        /// The way from a over b to c, as far as the hand of the clock says; the legs have a clock of their own. From end on nothing is added any more.
        RwAnimation Film(float length, float end, Func<float, Pose> a, Pose b, Pose c, Func<float, float> one, Func<float, float> two, Func<float, float> legs, Func<float, float> lift, Func<float, Pose> after)
        {
            int n = _parent.Length, count = (int)Math.Ceiling(length * Rate) + 1; var film = new Pose[count]; var from = new Pose[count]; var reach = new Reach[2, count]; var need = new float[6][]; for (int k = 0; k < 6; k++) need[k] = new float[count]; float When(int k) => Math.Min(length, k / Rate);
            /* a knee gives way to the side on which it comes to lie; in doubt to its own */ Pose lying = after != null ? c : a(0); var side = new float[2]; for (int j = 0; j < 2; j++) { float by = TurnOf(lying, _legs[j]); side[j] = Math.Abs(by) > 0.25f ? Math.Sign(by) : _legs[j].Left ? -1 : 1; }
            for (int k = 0; k < count; k++)
            {
                float t = When(k); if (after != null && t >= end) { film[k] = after(t - end); continue; } Pose s = from[k] = a(t); var p = film[k] = new Pose { Own = new Q[n], All = new Q[n], From = new Vec3[n], At = new Vec3[n] };
                for (int i = 0; i < n; i++)
                {
                    float u = one(t - _late[i]), v = two(t - _late[i]); int up = _parent[i]; p.From[i] = Mix(Mix(s.From[i], b.From[i], u), c.From[i], v); if (i == _hip) p.From[i].Y += lift(t); p.Own[i] = _trunk[i] ? p.All[up].Back * Q.Mix(Q.Mix(s.All[i], b.All[i], u), c.All[i], v) : Q.Mix(Q.Mix(s.Own[i], b.Own[i], u), c.Own[i], v);
                    if (up < 0) { p.All[i] = p.Own[i]; p.At[i] = p.From[i]; } else { p.All[i] = p.All[up] * p.Own[i]; p.At[i] = p.At[up] + p.All[up].On(p.From[i]); }
                }
                for (int j = 0; j < 2; j++) { Limb l = _legs[j]; need[4 + j][k] = Needs(x => { Reach r = Leg(p, l, s, b, c, one(t), legs(t), x * 10); return r.Knee(r.Turn).Y - r.Floor; }, -0.3f, 2.4f); need[2 + j][k] = Arm(p, _arms[j], s, b, c, one(t - 0.1f), two(t - 0.1f)); }
            }

            float Still(float t) => 1 - Soft(Part(t, end - 0.12f, end)); for (int j = 0; j < 2; j++) { need[4 + j] = Calm(need[4 + j]); for (int k = 0; k < count; k++) if (from[k] != null) { float t = When(k), way = side[j]; Reach r = reach[j, k] = Leg(film[k], _legs[j], from[k], b, c, one(t), legs(t), need[4 + j][k] * 10 * Still(t)); need[j][k] = Needs(x => r.Knee(r.Turn + way * x).Y, r.Floor - 0.5f, 1.5f); } } for (int k = 0; k < 4; k++) need[k] = Calm(need[k]); int made = Array.FindLastIndex(from, x => x != null) + 1;
            for (int j = 0; j < 2; j++) { for (int k = 0; k < made; k++) { float to = reach[j, k].Turn + side[j] * need[j][k] * Still(When(k)); need[j][k] = k == 0 ? to : Round(need[j][k - 1], to, 1); } need[j] = Even(need[j], made); }
            var film2 = new RwAnimation { Duration = length }; for (int i = 0; i < _c.Hierarchy.Length; i++) film2.Tracks.Add(new List<AnimKey>(count));
            for (int k = 0; k < count; k++)
            {
                float t = When(k); Pose p = film[k]; if (from[k] != null) { float still = Still(t); for (int j = 0; j < 2; j++) { Bend(p, _legs[j], reach[j, k], need[j][k]); int s = _arms[j].Root; if (need[2 + j][k] > 0) p.Own[s] = p.All[_parent[s]].Back * (Q.About(Lifts(p, _arms[j]), need[2 + j][k] * still) * p.All[s]); } }
                for (int i = 0; i < _c.Hierarchy.Length; i++) { int f = _c.Hierarchy[i]; Q q = p.Own[f]; film2.Tracks[i].Add(new AnimKey { Time = t, X = q.X, Y = q.Y, Z = q.Z, W = q.W, Pos = p.From[f] }); }
            }
            return film2;
        }
        static float Soft(float x) => x * x * (3 - 2 * x); static float Grow(float t, float from, float to, double by) => (float)Math.Pow(Part(t, from, to), by);
        /// Does somebody lie from the first picture on? An action that falls by itself is left alone.
        public static bool Lies(RwClump c, RwAnimation stand, RwAnimation lies) { int head = c.Frames.FindIndex(f => f.HAnimId == 1001); if (head < 0) return false; try { var b = new Collapse(c); return b.Read(lies, 0).At[head].Y < b.Read(stand, 0).At[head].Y * 0.35f; } catch (InvalidOperationException) { return false; } }
        /// From the feet over the knees to the ground; hit is what a blow does, and afterwards the action of lying goes on.
        public static RwAnimation Fall(RwClump c, RwAnimation stand, RwAnimation hit, RwAnimation weak, RwAnimation lies)
        {
            var x = new Collapse(c); hit = hit ?? stand; return x.Film(Rests + lies.Duration, Rests, t => x.Read(hit, Math.Min(t, 0.2f)), x.Read(weak, 0), x.Read(lies, 0), t => Grow(t, Gives, Kneels, 1.6), t => Grow(t, Tips, Lands, 2.2), t => Grow(t, Tips, Lands, 1.6), t => 1.3f * (float)Math.Sin(Math.PI * Part(t, Lands, Rests)), t => x.Read(lies, t));
        }
        /// From the ground to the knees, and on to the feet when there is a pose to stand in.
        public static RwAnimation Rise(RwClump c, RwAnimation lies, RwAnimation weak, RwAnimation stand)
        {
            var x = new Collapse(c); Pose down = x.Read(lies, lies.Duration), knees = x.Read(weak, 0), up = stand == null ? knees : x.Read(stand, 0); float end = (stand == null ? Knees : Stands) + Latest; float Two(float t) => stand == null ? 0 : Soft(Part(t, Knees - 0.1f, Stands));
            return x.Film(end, end, t => down, knees, up, t => Soft(Part(t, 0, Knees)), Two, Two, t => 0, null);
        }
    }
}
