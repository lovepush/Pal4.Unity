// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the party does by itself, laid over the actions of the original: cloth and tassels swing after the body, the chest rises and falls, the eyes blink and look around, and the head turns to whoever speaks. The actions stay as they are: every frame starts from their pose, and what is added here is taken away again before the next one.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed class HeroLife
    {
        sealed class Link { public Transform Bone, End; public float Soft, Most, Long; public Vector3 At, Speed; public Quaternion Own, With; public bool First; }
        readonly Actor _a; readonly HeroRule _r; readonly List<Link> _links = new List<Link>(); readonly Transform _chest, _neck, _head, _left, _right, _leftArm, _rightArm; readonly Transform[] _more; readonly Quaternion[] _own, _with; bool _laid, _anew = true; Vector3 _at; Quaternion _turn; float _calm = 1, _loose = 1, _faint, _breath, _yaw, _pitch, _yawRun, _pitchRun, _heed, _heedRun, _blinkIn = 2, _blink = -1, _dartIn = 1; Vector2 _gaze, _dart; string _face = "";
        /* for the tests */ public float Swing { get; private set; } public float Turned => _yaw; public float Shut { get; private set; } public int Blinks { get; private set; } public Actor Heeds { get; private set; } internal int Links => _links.Count; internal Actor Told; internal float Held = -1, Lids = -1;
        static Transform Arm(Transform collar) { for (int i = 0; collar != null && i < collar.childCount; i++) if (collar.GetChild(i).name[0] == 'f') return collar.GetChild(i); return null; }
        HeroLife(Actor a, HeroRule r)
        {
            _a = a; _r = r; _chest = a.Bone(r.Chest); _neck = a.Bone(r.Neck); _head = a.Bone(r.Head); _left = a.Bone(r.LeftCollar); _right = a.Bone(r.RightCollar); _leftArm = Arm(_left); _rightArm = Arm(_right); _more = new[] { _chest, _neck, _head, _left, _right, _leftArm, _rightArm }; _own = new Quaternion[_more.Length]; _with = new Quaternion[_more.Length];
            foreach (HeroSway s in r.Sway) { Transform b = a.Bone(s.Bone); if (b == null) { Debug.LogWarning($"[{PackFiles.Hero}] {r.Model}: no bone {s.Bone}"); continue; } bool first = true; while (true) { Transform end = null; for (int i = 0; i < b.childCount && end == null; i++) if (b.GetChild(i).name[0] == 'f') end = b.GetChild(i); if (end == null) break; _links.Add(new Link { Bone = b, End = end, Soft = s.Soft * (first ? 0.8f : 1.1f), Most = s.Most * (first ? 0.8f : 1), First = first }); b = end; first = false; } }
            _blinkIn = UnityEngine.Random.Range(1f, 4f); _breath = UnityEngine.Random.value;
        }
        /// Gives somebody a life of his own or takes it away, as the settings say.
        public static void On(Actor a) { if (a == null || a.Model == null) return; HeroRule r = Visuals.HeroLife ? Heroes.Of(a.Model.Id) : null; if (a.Life != null && a.Life._r == r) return; if (a.Life != null) { a.Life.Undo(); a.Life = null; a.Repose(); if (r == null) a.OwnFace(); } if (r != null) { a.Life = new HeroLife(a, r); a.OwnFace(); } }
        /// The pose of the action again.
        public void Undo() { if (!_laid) return; _laid = false; for (int i = 0; i < _more.Length; i++) if (_more[i] != null) { _with[i] = _more[i].localRotation; _more[i].localRotation = _own[i]; } foreach (Link l in _links) { l.With = l.Bone.localRotation; l.Bone.localRotation = l.Own; } }
        /// And back to what was shown, if nothing has changed since.
        public void Redo() { if (_laid) return; _laid = true; for (int i = 0; i < _more.Length; i++) if (_more[i] != null) _more[i].localRotation = _with[i]; foreach (Link l in _links) l.Bone.localRotation = l.With; }
        /// After a jump to another place nothing swings.
        public void Anew() => _anew = true;

        // ---- whom one looks at
        static int _asked = -1; static Actor _speaks, _before; static bool _talk;
        static void Ask() { if (_asked == Time.frameCount) return; _asked = Time.frameCount; Main g = Main.Instance; SceneView s = SceneView.Live; _talk = g != null && s != null && g.Battle == null && g.Ui != null && g.Ui.DialogOpen; if (!_talk) { if (_speaks != null) _before = _speaks = null; return; } Actor now = Focus.Speaker(g, s); if (now != null && now != _speaks) { _before = _speaks; _speaks = now; } }
        /// Whoever speaks; whoever speaks looks at the one before him or at the nearest one; and on the way at people one passes.
        Actor Heed()
        {
            if (Told != null) return Told; Main g = Main.Instance; SceneView s = SceneView.Live; if (g == null || s == null || !g.InGame || g.Battle != null) return null; Ask(); if (_talk && _speaks != null && _speaks != _a) return _speaks; if (_talk && _speaks == _a && _before != null && _before != _a) return _before;
            Actor best = null; float most = _talk ? 260 : 125; Vector3 me = _a.transform.position; void Try(Actor o) { if (o == null || o == _a || !o.Visible || !o.gameObject.activeInHierarchy || o.Model == null) return; Vector3 d = o.transform.position - me; float far = d.magnitude; if (far >= most || far < 12 || Vector3.Angle(_a.transform.forward, new Vector3(d.x, 0, d.z)) > (o == Heeds ? 85 : 65)) return; most = far; best = o; }
            foreach (SceneNpcView v in s.Npcs) if (v.Visible && !v.Far && v.Actor != null) Try(v.Actor); if (_talk) for (int i = 0; i < 4; i++) Try(g.PlayerNow(i)); return best;
        }
        static readonly int WindId = Shader.PropertyToID("_WindWay");
        /// After the pose of the action has been set.
        public void Step(float dt)
        {
            for (int i = 0; i < _more.Length; i++) if (_more[i] != null) _own[i] = _more[i].localRotation; foreach (Link l in _links) l.Own = l.Bone.localRotation; _laid = true; dt = Mathf.Min(dt, 0.05f); Transform t = _a.transform; Vector3 up = Vector3.up, side = t.right; float unit = Mathf.Clamp(_a.Height / 72, 0.5f, 3) * t.lossyScale.y; string act = _a.Action; bool stands = act == "C01" || act == "Z01", walks = act == "C02" || act == "C03" || act == "Z02";
            /* breath: a slow wave, shallow while something else is going on */ _calm = Mathf.MoveTowards(_calm, _a.Down ? 0 : stands ? 1 : walks ? 0.45f : 0.2f, dt * 1.5f); _loose = Mathf.MoveTowards(_loose, stands ? 1 : walks && act != "C03" ? 0.75f : 0.4f, dt * 3); _breath = Mathf.Repeat(_breath + dt / (stands ? 3.8f : 2.4f), 1); if (Held >= 0) _breath = Held; float air = Mathf.Sin(_breath * 6.2831853f) + 0.22f * Mathf.Sin(_breath * 12.566371f + 0.6f); air *= _calm; void Turn(Transform b, float by, Vector3 round) { if (b != null) b.rotation = Quaternion.AngleAxis(by, round) * b.rotation; } Turn(_chest, -1.1f * air, side); Turn(_neck, 0.75f * air, side); /* up, whichever side it is on; the arm rises with the shoulder and does not turn with it, or hands that lie together would move into each other's sleeves */ void Lift(Transform b, Transform arm) { if (arm == null) return; Quaternion was = arm.rotation; Turn(b, Vector3.Dot(arm.position - b.position, side) > 0 ? 1.5f * air : -1.5f * air, t.forward); arm.rotation = was; } Lift(_left, _leftArm); Lift(_right, _rightArm);
            /* the head: only where the action leaves it alone */ Actor whom = stands || walks || act == "" ? Heed() : null; float yaw = 0, pitch = 0, want = 0; if (whom != null && _head != null) { Vector3 d = whom.transform.position + up * (whom.Height * 0.9f) - _head.position; float round = Vector3.SignedAngle(t.forward, new Vector3(d.x, 0, d.z), up), rise = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; if (Mathf.Abs(round) < (whom == Heeds ? 125 : 110)) { bool talk = _talk || Told != null; want = talk ? 1 : 0.7f; yaw = Mathf.Clamp(round, -58, 58); pitch = Mathf.Clamp(rise, -20, 22); } } Heeds = want > 0 ? whom : null;
            if (dt > 0) { _heed = Mathf.SmoothDamp(_heed, want, ref _heedRun, want > _heed ? 0.22f : 0.35f, 99, dt); if (want > 0) { _yaw = Mathf.SmoothDamp(_yaw, yaw, ref _yawRun, 0.24f, 240, dt); _pitch = Mathf.SmoothDamp(_pitch, pitch, ref _pitchRun, 0.26f, 160, dt); } else { _yaw = Mathf.SmoothDamp(_yaw, 0, ref _yawRun, 0.35f, 240, dt); _pitch = Mathf.SmoothDamp(_pitch, 0, ref _pitchRun, 0.35f, 160, dt); } } float turn = _yaw * 0.86f, nod = _pitch * 0.8f; if (Mathf.Abs(turn) + Mathf.Abs(nod) > 0.02f) { Turn(_neck, turn * 0.35f, up); Turn(_neck, nod * 0.3f, side); Turn(_head, turn * 0.65f, up); Turn(_head, nod * 0.7f, side); }
            Eyes(dt, want > 0 ? yaw - turn : 0, want > 0 ? pitch - nod : 0, stands || walks); Hang(dt, t, unit);
        }
        void Eyes(float dt, float yaw, float pitch, bool free)
        {
            bool shut = _r.Shut(_face); if (dt > 0)
            {
                /* the eyes are ahead of the head, and never quite at rest */ _dartIn -= dt; if (_dartIn <= 0) { _dartIn = UnityEngine.Random.Range(0.7f, 2.8f); _dart = UnityEngine.Random.value < 0.4f ? Vector2.zero : new Vector2(UnityEngine.Random.Range(-0.22f, 0.22f), UnityEngine.Random.Range(-0.1f, 0.1f)); if (UnityEngine.Random.value < 0.12f) _blinkIn = Mathf.Min(_blinkIn, 0.05f); } Vector2 to = new Vector2(Mathf.Clamp(yaw / 26, -1, 1), Mathf.Clamp(-pitch / 22, -1, 1)) + (free ? _dart : Vector2.zero); _gaze = Vector2.Lerp(_gaze, to, 1 - Mathf.Exp(-22 * dt));
                _blinkIn -= dt; if (_blinkIn <= 0 && _blink < 0) { _blink = 0; Blinks++; _blinkIn = UnityEngine.Random.value < 0.15f ? 0.28f : UnityEngine.Random.Range(2.2f, 5.8f); } if (_blink >= 0) { _blink += dt; if (_blink > 0.24f) _blink = -1; }
            }
            float down = _blink < 0 ? 0 : _blink < 0.07f ? _blink / 0.07f : _blink < 0.11f ? 1 : 1 - (_blink - 0.11f) / 0.13f; /* whoever has fallen lies there with closed eyes */ _faint = Mathf.MoveTowards(_faint, _a.Down ? 1 : 0, Mathf.Max(0, dt) * 4); down = Mathf.Max(down, _faint); Shut = Lids >= 0 ? Lids : Mathf.SmoothStep(0, 1, down); Heroes.Gaze(_a.FaceMaterial, _gaze, shut ? 0 : Shut, !shut);
        }
        /// The picture of the face that is shown now.
        internal void Face(string picture) => _face = picture ?? "";
        void Hang(float dt, Transform t, float unit)
        {
            Vector3 gone = t.position - _at; Quaternion spun = t.rotation * Quaternion.Inverse(_turn); bool anew = _anew || gone.sqrMagnitude > 3600 * unit * unit; _anew = false; Vector4 wind = Shader.GetGlobalVector(WindId); bool open = SceneView.Live != null && SceneView.Live.Wind != null && SceneView.Live.Wind.isActiveAndEnabled && wind.z > 0.01f; Vector3 way = new Vector3(wind.x, 0, wind.y).normalized; float clock = Time.time, blow = (open ? 7 * Mathf.Clamp(wind.z, 0.4f, 1.8f) : 1.2f) * unit, most = 0;
            foreach (Link l in _links)
            {
                Vector3 from = l.Bone.position, aim = l.End.position, d = aim - from; float len = d.magnitude; if (len < 0.2f * unit) continue; if (anew) { l.At = aim; l.Speed = Vector3.zero; }
                if (dt > 0)
                {
                    /* most of the way of the whole body is shared: the action already shows how cloth trails behind a runner. What starts, stops and turns is left to swing */ if (!anew) { l.At += gone * 0.86f; Vector3 arm = l.At - t.position; l.At += (spun * arm - arm) * 0.55f; } int steps = dt > 0.012f ? 2 : 1; float h = dt / steps, loose = l.Soft * _loose, pull = 150 / loose, drag = 9.5f / Mathf.Sqrt(loose); for (int i = 0; i < steps; i++) { float gust = 0.55f + 0.45f * Mathf.Sin(clock * 1.7f + from.x * 0.05f + from.z * 0.04f) + 0.35f * Mathf.Sin(clock * 4.3f + from.y * 0.3f + from.x * 0.1f); Vector3 push = (aim - l.At) * pull + way * (blow * gust * l.Soft * 4); l.Speed = (l.Speed + push * h) / (1 + drag * h); l.At += l.Speed * h; }
                    /* never into the legs: what goes inwards is held back */ Vector3 out_ = aim - (t.position + Vector3.up * (aim.y - t.position.y)); out_.y = 0; if (out_.sqrMagnitude > 1) { out_.Normalize(); float into = Vector3.Dot(l.At - aim, -out_); if (into > 0) { l.At += out_ * (into * 0.85f); float s = Vector3.Dot(l.Speed, -out_); if (s > 0) l.Speed += out_ * (s * 0.85f); } }
                }
                Vector3 e = l.At - from; if (e.sqrMagnitude < 1e-6f) e = d; float off = Vector3.Angle(d, e); float limit = l.Most * _loose; if (off > limit) { e = Vector3.RotateTowards(d, e, limit * Mathf.Deg2Rad, 0); off = limit; l.At = from + e.normalized * len; l.Speed *= 0.7f; } else l.At = from + e.normalized * len; most = Mathf.Max(most, off); l.Bone.rotation = Quaternion.FromToRotation(d, e) * l.Bone.rotation;
            }
            Swing = most; _at = t.position; _turn = t.rotation;
        }
    }
}
