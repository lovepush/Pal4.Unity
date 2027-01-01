// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Whoever stands somewhere touches the ground. The floor on which the game moves people is only a rough copy of the ground that is drawn and lies above it in many places, and the stories put some people down by hand, a little above it or in it. Only what is drawn of a body is moved here, up or down, and on a slope each foot of somebody who stands goes to its own ground; the place that the game reckons with stays as it is.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    sealed class Stance
    {
        /// For the tests: as in the original, and only without the feet.
        internal static bool Off, Flat;
        readonly Actor _a; Vector3 _at; float _now, _to, _wait, _over; int _seen = -9, _rise; bool _anew = true, _loose; public Stance(Actor a) { _a = a; }
        /// How much lower (below 0) or higher the body is drawn.
        public float Now => _now; internal bool Loose => _loose; internal string Told => $"{_foot[0]:0.0}/{_foot[1]:0.0}/{_lean[0]:0}/{_lean[1]:0}{(Bends && _ik < 0.99f ? $"x{_ik:0.0}" : "")}";
        /// He has been put somewhere: there he stands at once.
        public void Anew() { _anew = true; _loose = false; _rise = 0; Step(0); }
        public void Step(float dt)
        {
            if (_a.Stage == null || _a.Model == null) return; Vector3 p = _a.transform.position; float size = Mathf.Max(0.01f, _a.transform.lossyScale.y), far = (p - _at).magnitude; bool away = Time.frameCount - _seen > 1 || far > 700 * dt + 20; _seen = Time.frameCount; if (away) { _anew = true; _loose = false; _rise = 0; }
            /* a walk is followed every few steps, and what stands is looked at again now and then: a thing under it may come or go */ if (_anew || far > 3 || (_wait -= dt) < 0 || _a.Flying)
            {
                SceneView s = _a.Stage(); bool walks = _a.Moving || !_anew && far > 0.5f; float over = 0; float? by = Off ? 0 : Look(s, p, walks, out over); _at = p; _wait = 0.4f + 0.2f * UnityEngine.Random.value; if (!by.HasValue) return; /* something carries him up into the air, or he flies: then he is meant to be there until he has come down again */ if (over < 1) { _loose = false; _rise = 0; } else if (!_anew && over > _over + 0.05f) { if (++_rise > 2) _loose = true; } else _rise = 0; if (_a.Flying) _loose = true; _over = over;
                _to = _loose ? 0 : by.Value; /* who lies there has his back on the ground and not the soles, and the stories have reckoned with that for some */ bool lies = !_a.Moving && _a.Lift() < 0.22f * _a.Height * size; if (_to < 0 && lies) _to = Mathf.Min(0, _to - Low());
                Feel(Off || Flat || _loose || lies || walks || _a.Turning ? null : s, p.y + _to); if (_anew) { _anew = false; _now = _to; for (int k = 0; k < 2; k++) { _foot[k] = _footTo[k]; _lean[k] = _leanTo[k]; } _a.Repose(); }
            }
            if (_now != _to) _now = Near(_now, _to, dt); _a.Sink(_now / size); bool moves = false; for (int k = 0; k < 2; k++) { if (_foot[k] != _footTo[k]) { _foot[k] = Near(_foot[k], _footTo[k], dt); moves = true; } if (_lean[k] != _leanTo[k]) { _lean[k] = Mathf.MoveTowards(_lean[k], _leanTo[k], 60 * dt); moves = true; } }
            float ik = _a.Work.Tells || _a.Work.Rests || _a.Moving ? 0 : Mathf.MoveTowards(_ik, 1, 4 * dt); if (ik != _ik) { _ik = ik; moves |= Bends; } if (moves) _a.Repose();
        }
        static float Near(float now, float to, float dt) => Mathf.MoveTowards(now, to, (3 + 7 * Mathf.Abs(to - now)) * dt);

        static Mesh _skin; static readonly List<Vector3> _all = new List<Vector3>(); string _pose; float _low;
        /// How far the body reaches down below the place where it is, in the action of now.
        float Low()
        {
            string pose = _a.Held || _a.ActionDone > 0 ? _a.Action + _a.Held : null; if (pose != null && pose == _pose) return _low; _pose = pose; _low = 0; if (!(_a.Body is SkinnedMeshRenderer k) || k.sharedMesh == null || !k.sharedMesh.isReadable) return 0;
            if (_skin == null) _skin = new Mesh(); k.BakeMesh(_skin, true); _skin.GetVertices(_all); Matrix4x4 to = k.transform.localToWorldMatrix; float y = float.MaxValue; foreach (Vector3 v in _all) y = Mathf.Min(y, to.MultiplyPoint3x4(v).y); return _low = Mathf.Min(0, y - _a.Base.y);
        }

        // ---- the feet of somebody who stands on a slope or on a step
        const float Reach = 7 /* so much higher or lower than the body a foot can stand */, Sight = 800; readonly float[] _foot = new float[2], _footTo = new float[2], _lean = new float[2], _leanTo = new float[2], _fore = new float[2]; float _ik; bool Bends => _foot[0] != 0 || _foot[1] != 0 || _lean[0] != 0 || _lean[1] != 0; Gait _legs; bool _asked; static int _read;
        /* the legs are those of the walk. It may have to be read first: never two in one picture */ Gait Legs { get { if (!_asked && Time.frameCount != _read) { _read = Time.frameCount; _asked = true; _legs = _a.Model.Id[0] != (char)64 ? _a.Model.Clip("C02")?.Walk(_a.Model.Clump) : null; } return _legs; } }
        void Feel(SceneView s, float y)
        {
            _footTo[0] = _footTo[1] = _leanTo[0] = _leanTo[1] = 0; TreadGround g = Known(s); if (g == null || !_a.Seen || _a.Culled || Main.Instance == null || (_a.transform.position - Main.Instance.Rig.transform.position).sqrMagnitude > Sight * Sight) return; bool any = false;
            for (int k = 0; k < 2; k++)
            {
                if (!_a.Sole(k == 0, out Vector3 at, out Vector2 way, out float half)) return; Vector3 d = new Vector3(way.x, 0, way.y) * (0.7f * half); at.y = y; bool a = Highest(s, g, at + d, Reach, Reach, out float toe), b = Highest(s, g, at - d, Reach, Reach, out float heel); if (!a && !b) continue;
                float up = a && b ? Mathf.Max(toe, heel) : a ? toe : heel; if (a && b && Mathf.Abs(toe - heel) < 0.8f * half) { up = (toe + heel) / 2; _leanTo[k] = Mathf.Atan2(toe - heel, 1.4f * half) * Mathf.Rad2Deg; } _footTo[k] = up - y; Vector3 e = at - _a.Frame(Ankle(k)).position; _fore[k] = e.x * way.x + e.z * way.y; any |= Mathf.Abs(up - y) > 0.4f || Mathf.Abs(_leanTo[k]) > 5;
            }
            /* they are read a little later when somebody else is at it */ if (any && Legs == null && !_asked) _wait = 0.05f; if (!any || _legs == null) _footTo[0] = _footTo[1] = _leanTo[0] = _leanTo[1] = 0;
        }
        int Ankle(int k) { _a.Model.Foot(k == 0, out int ankle, out _); return ankle; }
        /// After the action has set its pose; share: how much of the pose is that of this action already.
        public void Feet(Transform[] f, float share)
        {
            float w = _ik * share; if (w <= 0 || !Bends || _legs == null) return; float size = _a.transform.lossyScale.y, unit = _legs.Unit * size, y = _a.Base.y, low; Vector3 up = Vector3.up; float d0 = 0, d1 = 0, f0 = 0, f1 = 0;
            for (int k = 0; k < 2; k++) { /* a foot that the action holds up, or on which he kneels, stays as it is */ float free = Mathf.Clamp01(1.4f - (f[_legs.Legs[k].Ankle].position.y - y - _legs.Legs[k].Heel * size) / (4 * unit)) * w, d = _foot[k] * free - _fore[k] * Mathf.Sin(_lean[k] * free * Mathf.Deg2Rad); if (k == 0) { d0 = d; f0 = free; } else { d1 = d; f1 = free; } }
            /* the lower foot carries him: his body goes down with it, or up when both stand higher */ low = Mathf.Min(d0, d1); if (low != 0) f[_legs.Root].position += up * low;
            for (int k = 0; k < 2; k++)
            {
                Gait.Leg l = _legs.Legs[k]; float d = (k == 0 ? d0 : d1) - low, lean = _lean[k] * (k == 0 ? f0 : f1); if (d > 0.02f) { Vector3 knee = f[l.Knee].position; Footwork.Bend(f, l, f[l.Ankle].position + up * d, _a.transform.right, 0.9995f * (Vector3.Distance(f[l.Hip].position, knee) + Vector3.Distance(knee, f[l.Ankle].position))); }
                if (Mathf.Abs(lean) > 0.2f) { Vector3 way = f[l.Tip].position - f[l.Ankle].position; way.y = 0; f[l.Ankle].rotation = Quaternion.AngleAxis(-lean, Vector3.Cross(up, way.normalized)) * f[l.Ankle].rotation; }
            }
        }

        // ---- where the ground is
        const float Put = 12 /* so far above the floor the stories put somebody who is meant to stand on it; who is higher up floats */, Rough = 16 /* so far the floor lies above the ground that is drawn */, Sunk = 4 /* or below it */, Deep = 13 /* so deep in the floor somebody is put by mistake */;
        static readonly Vector2[] Round = { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) };
        static TreadGround Known(SceneView s) { ScenePrints prints = s == null ? null : s.Prints; return prints != null && prints.Ready ? prints.Ground : null; }
        /// The highest thing there on which somebody can stand: the ground, a rug, the water, or something that lies or stands there.
        static bool Highest(SceneView s, TreadGround g, Vector3 p, float above, float below, out float y)
        {
            if (!g.Top(p, above, below, out y)) y = float.MinValue; foreach (SceneObjectView v in s.Objects) if (v.Top(p, Mathf.Min(above, 2), below, out float t) && t > y) y = t; return y > float.MinValue;
        }
        /// How much lower or higher somebody has to be drawn to touch the ground that is seen, null as long as it is not known. over: how high he is above the floor.
        internal static float? Look(SceneView s, Vector3 p, bool walks, out float over)
        {
            over = 0; TreadGround g = Known(s); if (g == null) return null; bool any = s.Footing(p, Deep, 40, out float f); if (any) over = p.y - f; if (over > Put) return 0; float below = Mathf.Max(0, over) + Rough, above = Mathf.Max(0, -over) + Sunk; if (!Highest(s, g, p, above, below, out float y)) return 0;
            /* on stairs and stones the highest place under the feet counts, and the slope of the floor does not */ float least = p.y - y, most = least, wide = walks ? 12 : 5; foreach (Vector2 r in Round) { Vector3 q = p + new Vector3(r.x, 0, r.y) * wide; if (any) { if (!s.Floor.Floor(new Vector3(q.x, f, q.z), 12, 12, out float h)) continue; q.y += h - f; } if (!g.Top(q, above, below, out float k)) continue; least = Mathf.Min(least, q.y - k); most = Mathf.Max(most, q.y - k); }
            return least > 0 ? -least : most < 0 ? -most : 0;
        }
    }
}
