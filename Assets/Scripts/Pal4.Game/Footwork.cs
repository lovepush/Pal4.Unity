// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// A foot that has come down stays where it is until it is lifted again. How fast somebody gets along is left alone; the steps follow it, partly by coming quicker or slower and partly by being longer or shorter.

using System;
using UnityEngine;

namespace Pal4.Game
{
    sealed class Footwork
    {
        /// For the tests: as in the original.
        internal static bool Off; const float Least = 0.45f, Most = 1.5f /* of the own length of a step */, Slow = 0.4f, Quick = 1.8f /* of the own pace of the action */, Beat = 0.2f /* a foot takes that long to come beside the other one when he stops */, Lead = 10 /* how far a foot is held against the action, when somebody turns */, Start = 8 /* and while he only begins to walk */;
        internal bool Plain; bool Skips => Off || Plain; readonly Actor _a; ActionClip _clip; Gait _g; Vector3 _was; bool _anew = true, _fits; float _v, _pace, _on, _drop; readonly bool[] _down = new bool[2], _held = new bool[2]; readonly Vector3[] _spot = new Vector3[2], _late = new Vector3[2], _to = new Vector3[2]; readonly float[] _most = new float[2]; Gait _old; float _since; int _first;
        public Footwork(Actor a) { _a = a; }
        /// The steps are known, and it is told from here when a foot comes down.
        public bool Tells => _g != null; /* he has stopped and brings his feet together */ public bool Rests => _g == null && _old != null; internal Gait Gait => _g; internal float On => _on; internal float Going => _v; internal float Stretch => _g == null ? 1 : _pace / _g.Pace; internal float Drop => _drop; internal bool Fits => _fits && _on > 0.99f;
        /// Something carries him along: that is no step.
        public void Carried(Vector3 by) { _was += by; for (int k = 0; k < 2; k++) _spot[k] += by; }

        /// How far the action goes on in this picture. Called in every one of them, after the body has been moved.
        public float Advance(ActionClip clip, float time, bool free, float dt, float tempo, bool turns, bool flies)
        {
            Transform t = _a.transform; Vector3 way = t.position - _was; _was = t.position; way.y = 0; if (dt <= 0) return 0; bool fresh = clip != _clip || _anew; Gait was = _g; int held = _held[0] == _held[1] ? -1 : _held[0] ? 0 : 1; _anew = false; _clip = clip; _g = Skips || flies || clip == null ? null : clip.Walk(_a.Model.Clump); if (_g == null) { if (was != null && free && !Skips && !flies && clip != null && clip.Name.Equals(_a.Idle, StringComparison.OrdinalIgnoreCase)) Stop(was, way, held); _held[0] = _held[1] = false; _on = 0; return dt * tempo; }
            float size = Mathf.Max(0.01f, t.lossyScale.y), own = _g.Pace, by = Vector3.Dot(way, t.forward) / size, v = by / dt; if (fresh) { _late[0] = _late[1] = Vector3.zero; _held[0] = _held[1] = false; _drop = 0; _old = null; }
            /* put somewhere else */ if (way.magnitude > 700 * size * dt + 2) { by = _v * dt; v = _v; _held[0] = _held[1] = false; } _v = fresh ? v : Mathf.Lerp(v, _v, Mathf.Exp(-18 * dt)); float fast = Mathf.Abs(_v); bool goes = fast > 0.2f * own; _on = fresh ? goes || turns ? 1 : 0 : Mathf.MoveTowards(_on, goes || turns ? 1 : 0, dt * 7); if (fresh) _pace = own;
            if (!goes) { /* on the spot: he turns there, or a wall holds him up */ _fits = turns; if (turns) _pace = fresh ? 0 : Mathf.MoveTowards(_pace, 0, own * 7 * dt); return dt * tempo; }
            float need = fast / own; if (!free) { /* how long it takes belongs to the story: only the length of the steps is free */ float only = need / tempo; _fits = _v > 0 && only > Least && only < Most + 0.05f; _pace = own * Mathf.Clamp(only, Least, Most); return dt * tempo; } float quick = Mathf.Clamp(tempo * Mathf.Pow(need / tempo, 0.55f), 0.6f * tempo, 1.35f * tempo), far = need / quick; if (far > Most) quick = need / Most; else if (far < Least) quick = need / Least; quick = Mathf.Clamp(quick, Slow, Quick); far = need / quick; _fits = far > Least - 0.01f && far < Most + 0.05f; _pace = own * Mathf.Clamp(far, Least, Most); float on = _fits ? by / _pace : dt * quick * Mathf.Sign(_v); if (!fresh || !free) return on;
            /* he begins with the step for which his feet are in the right place already, and not with the first one of the action */ Vector3 low = _a.Base - t.position; float at = _g.Match(t.InverseTransformPoint(_a.Frame(_g.Legs[0].Tip).position - low), t.InverseTransformPoint(_a.Frame(_g.Legs[1].Tip).position - low), _pace, held); for (int k = 0; k < 2; k++) _down[k] = _g.Down(_g.Legs[k], at); return at - time + on;
        }

        /// After the action has set its pose; share: how much of the pose is that of this action already.
        public void Plant(Transform[] f, float time, float share, float dt, Action<bool> tell)
        {
            if (_g == null) { if (_old != null) Settle(f, dt, tell); return; } Transform t = _a.transform; float size = t.lossyScale.y, unit = _g.Unit * size, on = _on * share, need = 0, lead = Mathf.Lerp(Start, Lead, on * on * on) * unit; bool moves = false;
            for (int k = 0; k < 2; k++)
            {
                Gait.Leg l = _g.Legs[k]; Vector3 by = t.TransformVector(_g.Shift(l, time, _pace)) * on, tip = f[l.Tip].position + by; if (_fits && on > 0 && _g.Stands(l, time) >= 0)
                {
                    if (!_held[k]) { _held[k] = true; _spot[k] = tip + _late[k]; } Vector3 e = _spot[k] - tip; e.y = 0; float m = e.magnitude; if (m > lead) { e *= lead / m; _spot[k] = tip + e; } _late[k] = e;
                }
                else { _held[k] = false; _late[k] *= Mathf.Exp(-14 * dt); /* out of another pose it is lifted first, and does not slide away */ if (share < 1) by.y += Mathf.Max(0, _g.High(k, time) * size - (tip.y - _a.Base.y)) * Mathf.Min(1, 3 * share) * _on; }
                by += _late[k]; moves |= by.sqrMagnitude > 1e-4f; float bears = _g.Bears(l, time); Aim(f, k, l, by, bears * on, (1 - bears) * on, ref need);
            }
            Set(f, _g, need, moves, unit, dt); for (int k = 0; k < 2; k++) { bool now = _g.Down(_g.Legs[k], time), tells = now && !_down[k] && (_on > 0.5f || _clip.Marked); _down[k] = now; if (tells) tell?.Invoke(k == 0); }
        }
        void Aim(Transform[] f, int k, Gait.Leg l, Vector3 by, float bears, float air, ref float need)
        {
            _to[k] = f[l.Ankle].position + by; /* a leg is only so long: the body sinks a little for a wide step */ Vector3 hip = f[l.Hip].position, d = _to[k] - hip; float full = (0.9995f - 0.03f * air /* nobody stretches a leg in the air to its end */) * (Vector3.Distance(hip, f[l.Knee].position) + Vector3.Distance(f[l.Knee].position, f[l.Ankle].position)), far = d.magnitude, flat = d.x * d.x + d.z * d.z; /* and it is not stretched to its end all at once, or the knee would snap */ float easy = Mathf.Clamp(Vector3.Distance(hip, f[l.Ankle].position), 0.95f * full, 0.999f * full), rest = full - easy; _most[k] = far <= easy ? full : easy + rest * (1 - Mathf.Exp((easy - far) / rest)); if (far > easy) need = Mathf.Max(need, (-d.y - Mathf.Sqrt(Mathf.Max(0, _most[k] * _most[k] - flat))) * bears);
        }
        void Set(Transform[] f, Gait g, float need, bool moves, float unit, float dt)
        {
            _drop = Mathf.Max(Mathf.Min(need, 5 * unit), _drop - 25 * unit * dt); if (!moves && _drop <= 0.01f) return; if (_drop > 0.01f) f[g.Root].position += Vector3.down * _drop; for (int k = 0; k < 2; k++) Bend(f, g.Legs[k], _to[k], _a.transform.right, _most[k]);
        }
        /// He stands now: the feet stay where they are, and then one after the other is lifted and put where it stands in the new action.
        void Stop(Gait g, Vector3 way, int held)
        {
            _old = g; _since = 0; _drop = 0; Transform t = _a.transform; for (int k = 0; k < 2; k++) { _spot[k] = _a.Frame(g.Legs[k].Tip).position - way; _down[k] = false; } /* first the one in the air, or else the one behind */ _first = held >= 0 ? 1 - held : Vector3.Dot(_spot[0] - _spot[1], t.forward) < 0 ? 0 : 1;
        }
        void Settle(Transform[] f, float dt, Action<bool> tell)
        {
            _since += dt; Gait g = _old; float unit = g.Unit * _a.transform.lossyScale.y, need = 0; for (int k = 0; k < 2; k++)
            {
                Gait.Leg l = g.Legs[k]; float p = Mathf.Clamp01((_since - (k == _first ? 0 : Beat)) / Beat), up = Mathf.Sin(Mathf.PI * p); Vector3 way = _spot[k] - f[l.Tip].position; float far = new Vector2(way.x, way.z).magnitude; if (far > 45 * unit) { /* he is somewhere else */ _old = null; return; }
                Aim(f, k, l, way * (1 - Mathf.SmoothStep(0, 1, p)) + Vector3.up * (up * Mathf.Min(3 * unit, 0.35f * far)), 1 - up, up, ref need); if (p >= 1 && !_down[k]) { _down[k] = true; if (far > 5 * unit) tell?.Invoke(k == 0); }
            }
            /* then it is over, also for somebody who stands with straight legs */ Set(f, g, _since < 2 * Beat ? need : 0, true, unit, dt); if (_since >= 2 * Beat && _drop <= 0.01f) _old = null;
        }
        /// A new action has begun: the foot on which it begins has not come down now.
        public void Begin(ActionClip clip, float time) { Gait g = Skips || clip == null || _a.Model == null ? null : clip.Walk(_a.Model.Clump); for (int k = 0; k < 2; k++) _down[k] = g != null && g.Down(g.Legs[k], time); }

        /// The knee stays in the plane in which the action bends it, the foot keeps its bearing.
        internal static void Bend(Transform[] f, Gait.Leg l, Vector3 to, Vector3 side, float most)
        {
            Transform hip = f[l.Hip], knee = f[l.Knee], foot = f[l.Ankle]; Vector3 a = hip.position, b = knee.position, c = foot.position, u = b - a, w = c - b, d = to - a; Quaternion own = foot.rotation, calf = knee.rotation; float one = u.magnitude, two = w.magnitude, far = d.magnitude; if (one < 1e-3f || two < 1e-3f || far < 1e-3f) return;
            d /= far; far = Mathf.Clamp(far, Mathf.Abs(one - two) + 0.01f * one, Mathf.Min(most, (one + two) * 0.9995f)); /* a straight leg has no plane, and one that is bent a little too far has the wrong one: then the knee goes where it goes in the rest of the action */ Vector3 n = Vector3.Cross(u, c - a), way = side * l.Fold; float least = 0.06f * one * two, right = Vector3.Dot(n, way); if (right < least) n += way * (least - right); float along = (one * one - two * two + far * far) / (2 * far); Vector3 out_ = Vector3.Cross(d, n).normalized, joint = a + d * along + out_ * Mathf.Sqrt(Mathf.Max(0, one * one - along * along));
            hip.rotation = Quaternion.FromToRotation(u, joint - a) * hip.rotation; knee.rotation = Quaternion.FromToRotation(w, a + d * far - joint) * calf; foot.rotation = own;
        }
    }
}
