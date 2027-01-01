// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// Things of a scene that do something by themselves: chests, levers, doors, floats that carry people, lava and rolling stones.
    /// Each has a list of steps in the scene file; a step begins some time after the one before it has ended.
    public sealed class Machine
    {
        const float Radius = 14, Middle = 25; public readonly SceneObjectView V; readonly SceneView _s; readonly XmlNode _box, _own, _trap; readonly List<Step> _steps = new List<Step>(); List<Step> _run; float _clock, _fade; bool _on, _stood, _locked, _shook; static Main G => Main.Instance;
        /// 2 a float, 5 a machine, 10 a trap.
        public int Type => (int)V.Data.Type; public bool Running => _run != null; /* how often it still works, below 0 without end */ public int Uses { get => V.Uses; private set => V.Uses = value; } public bool Chest => (int)_box.Float("PAL4-GameObject-object-marker") == 4; bool Store => V.Store; bool Vanishes => _box.Float("PAL4-GameObject-object-auto-disappear") != 0 && Type != 2;

        /// The kinds of steps, with the numbers of the scene files.
        const int Move = 0, Rotate = 1, Script = 2, Act = 3, Rewind = 6, Item = 7, Gear = 8, Money = 9, MoveTurn = 10, Shots = 11, Seek = 12, Lock = 13, Unlock = 14, Switch = 15, Place = 16, TouchOther = 17, Spin = 18, Pause = 19, Quake = 20, Calm = 21, Roll = 22;
        sealed class Step
        {
            public int Type, Mode; public float Wait, Time, At, Ended; public int Phase; /* on the way back */ public bool Back; public XmlNode X; public Step Forth; public Vector3 From, To; public Vec3 TurnFrom, TurnTo; public Quaternion Pose; public EffectView Glow; public Actor Body; public Machine Other; public Func<bool> Wait2;
            float F(string k, string c, float d) { if (X.Attributes.ContainsKey("PAL4_GOMTask_" + k)) return X.Float("PAL4_GOMTask_" + k, d); return X.Float("CSTR_GOMTask_" + k, c == null ? d : X.Float(c, d)); } public float F(string k, float d = 0) => F(k, null, d); public string S(string k) { string s = X.Text("PAL4_GOMTask_" + k); return s.Length > 0 ? s : X.Text("CSTR_GOMTask_" + k); } public Vec3 V3(string k) => new Vec3(F(k + "X"), F(k + "Y"), F(k + "Z"));
        }

        public static bool Has(SceneObject o) => o.Type == 2 || o.Type == 5 || o.Type == 10;
        public Machine(SceneView s, SceneObjectView v)
        {
            _s = s; V = v; _box = v.Data.Config; _own = SceneView.Find(_box, v.Data.Type == 2 ? "PAL4_GAMEOBJECT_float" : v.Data.Type == 10 ? "PAL4_GameObject-obstacle" : "PAL4_GameObject-machine") ?? new XmlNode(); _trap = v.Data.Type == 10 ? _own : null; if (Type == 2 && _own.Float("PAL4_GAMEOBJECT_float_touch_type", 1) == 1) Uses = -1;
            XmlNode l = SceneView.Find(_own, "PAL4_GameObject-machine-tasks") ?? SceneView.Find(_box, "PAL4_GameObject-machine-tasks"); if (l != null) foreach (XmlNode x in l.Children) { var t = new Step { X = x }; if (!x.Attributes.ContainsKey("PAL4_GOMTask_type") && !x.Attributes.ContainsKey("CSTR_GOMTask_type")) continue; t.Type = (int)t.F("type"); t.Mode = (int)t.F("wait_mode", 1); t.Wait = t.F("wait_time"); t.Time = t.F("expt_time"); _steps.Add(t); }
            Turn = v.Data.Rotation; Restore(); if (_trap != null && _trap.Float("PAL4_GameObject-obstacle_selfvisible", 1) == 0 && v.Object != null) foreach (Renderer r in v.Object.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        // ---- where it is, and what a save keeps of it
        Vec3 Turn; Transform T => V.Object == null ? null : V.Object.transform; void Put(Vector3 p) { if (T != null) T.position = p; } void Put(Vec3 r) { Turn = r; if (T != null) T.rotation = Space.Euler(r); }
        static int Bits(float f) => BitConverter.ToInt32(BitConverter.GetBytes(f), 0); static float Of(int i) => BitConverter.ToSingle(BitConverter.GetBytes(i), 0); static readonly string[] Axis = { "x", "y", "z", "a", "b", "c" };
        void Keep(Vec3 p, Vec3 r, int act) { if (!Store) return; float[] f = { p.X, p.Y, p.Z, r.X, r.Y, r.Z }; for (int i = 0; i < 6; i++) _s.State.Set(_s.Key("machine-" + Axis[i], V.Data.Name), Bits(f[i])); _s.State.Set(_s.Key("machine", V.Data.Name), 1 + act); }
        void Restore()
        {
            if (!Store || _s.State == null) return; if (Uses == 0 && Vanishes) { V.Visible = false; if (V.Object != null) V.Object.SetActive(false); return; } int k = _s.State.Get(_s.Key("machine", V.Data.Name), 0); if (k == 0) return; var f = new float[6]; for (int i = 0; i < 6; i++) f[i] = Of(_s.State.Get(_s.Key("machine-" + Axis[i], V.Data.Name), 0)); Put(Space.V(f[0], f[1], f[2])); Put(new Vec3(f[3], f[4], f[5]));
            if (k > 1 && k - 2 < _steps.Count && V.Object != null) { Actor a = _s.Body(V); a?.Last(Movement(a, _steps[k - 2].S("action_name"))); }
        }
        /// Many chests name the movement of another kind of chest. A thing has only one, with the name of its model: that one is meant.
        static string Movement(Actor a, string name) { if (a?.Model == null || a.Model.Clip(name) != null) return name; string own = a.Model.Id.TrimStart('@'); return a.Model.Clip(own) != null ? own : name; }
        /// The place it will have in the end. It is saved at the start, so that nothing hangs halfway in a save.
        void KeepEnd() { Vec3 p = T == null ? V.Data.Position : Space.Back(T.position), r = Turn; int act = 0; for (int i = 0; i < _steps.Count; i++) { Step t = _steps[i]; switch (t.Type) { case Rewind: return; case Move: p = t.V3("move_target_"); break; case Rotate: r = Yawed(r, t.V3("rotate_target_")); break; case MoveTurn: p = t.V3("movment_tPos"); r = Yawed(r, t.V3("movment_tRot")); break; case Place: p = t.V3("start_pos"); r = t.V3("start_rot"); break; case Act: act = i + 1; break; } } Keep(p, r, act); }

        // ---- being touched
        public bool Ready => V.Visible && Uses != 0 && V.Research; 
        /// Something sets it going: a hand, a script, another machine, or somebody who steps on it.
        public bool Touch()
        {
            if (Running || Uses == 0) return false; if (!Pays()) return false; if (_steps.Count == 0) { Spend(); return true; } if (Uses > 0) { Uses--; Used(); KeepEnd(); } Give(); Begin(_steps, false); Debug.Log($"[machine] {V.Data.Name} {_steps.Count} steps, left {Uses}"); Tick(0, true); return true;
        }
        void Used() { if (Store) _s.State.Set(_s.Key("uses", V.Data.Name), Uses); } /* worn out without a step to take */ void Spend() { if (Uses <= 0) return; Uses--; Used(); if (Uses == 0 && Vanishes) _s.SetObject(V.Data.Name, false, Store); }
        /// Things that are needed and used up.
        bool Pays()
        {
            XmlNode m = SceneView.Find(_box, "PAL4_GameObject-machine"); if (m == null || G == null) return true; var need = new List<(int id, int n)>(); foreach (XmlNode x in m.Children) if (x.Name == "PAL4_GameObject-machine-condition") { int id = (int)x.Float("PAL4_GameObject-machine-propid", -1), n = Mathf.Max(1, (int)x.Float("PAL4_GameObject-machine-propnum", 1)); if (id > 0) need.Add((id, n)); } if (need.Count == 0) return true;
            string s = ""; foreach (var x in need) if (G.State.Count(x.id) < x.n) s += G.Say(247, "需要%s ×%d<br/>", G.ItemName(x.id), x.n); bool ok = s.Length == 0; if (ok) foreach (var x in need) { G.State.Give(x.id, -x.n); s += G.Say(249, "使用%s ×%d<br/>", G.ItemName(x.id), x.n); } G.Hud.Hint(s, 0.5f, 0.15f, 1); return ok;
        }
        /// What is inside belongs to the player at once; the news comes piece by piece.
        void Give() { foreach (Step t in _steps) if (t.Type == Item || t.Type == Gear) { int id = (int)t.F("getitem_id"); if (id > 0) G.State.Give(id, t.Type == Gear ? 1 : Mathf.Max(1, (int)t.F("getitem_num", 1))); } else if (t.Type == Money) G.State.Money = Mathf.Clamp(G.State.Money + (int)t.F("getitem_money"), 0, 9999999); }
        void Begin(List<Step> l, bool back) { foreach (Step t in l) { t.Phase = 0; t.At = t.Ended = 0; } _run = l; _clock = 0; _led = false; } /* a script has taken it somewhere else in the meantime */ bool _led;
        /// Scripts and other machines show and hide it.
        public void Shown() { Halt(); _stood = false; if (V.Visible && _own.Float(Type == 2 ? "PAL4_GAMEOBJECT_float_auto_touch" : "PAL4_GameObject-machine-auto-touch") != 0) Touch(); }
        /// Everything it holds on to is let go.
        public void Halt() { if (_run != null) foreach (Step t in _run) Leave(t); _run = null; Free(); if (_fx != null) UnityEngine.Object.Destroy(_fx.gameObject); _fx = null; }
        void Free() { if (_locked && G != null) G.Locked = false; _locked = false; Still(); }
        /* the picture shakes beside the steps: how long still, how far and how fast */ float _shakes, _wide, _often; void Still() { if (_shook && G != null) G.Rig.Shake = Vector3.zero; _shook = false; _shakes = 0; }
        void Shake(float dt) { if (!_shook) return; _shakes -= dt; if (_shakes <= 0) { Still(); return; } float s = Time.time * _often * 2; G.Rig.Shake = new Vector3(Mathf.PerlinNoise(s, 3) - 0.5f, Mathf.PerlinNoise(s, 8) - 0.5f, Mathf.PerlinNoise(s, 13) - 0.5f) * _wide; }
        /// Back to its place in the scene file.
        public void Reset() { Halt(); Put(Space.V(V.Data.Position)); Put(V.Data.Rotation); Keep(V.Data.Position, V.Data.Rotation, 0); }
        /// A script moves it. The original keeps the place where a thing is when the scene is left, whoever has brought it there: a lift that has gone down is not up again at the next visit.
        public void Moved(Vector3 to) { /* a way of its own that it is still on ends there: the gate that a story lets down does not go up again */ if (_run != null) foreach (Step t in _run) if (t.Phase == 1 && (t.Type == Move || t.Type == MoveTurn || t.Type == Roll)) { Leave(t); t.Phase = 2; t.Ended = _clock; _led = true; } if (Store && _s.State != null) Keep(Space.Back(to), Turn, Mathf.Max(0, _s.State.Get(_s.Key("machine", V.Data.Name), 0) - 1)); }

        // ---- the steps
        bool Due(int i)
        {
            Step t = _run[i]; if (t.Type == Rewind) { float last = 0; foreach (Step o in _run) if (o != t) { if (o.Phase != 2) return false; last = Mathf.Max(last, o.Ended); } return _clock - (t.Mode == 1 ? last : 0) >= t.Wait; }
            if (t.Mode == 3) return true; if (t.Mode == 1 && i > 0) return _run[i - 1].Phase == 2 && _clock - _run[i - 1].Ended >= t.Wait; return _clock >= t.Wait;
        }
        public void Tick(float dt, bool first = false)
        {
            Shake(dt); if (_fade > 0) { _fade -= dt; if (T != null) T.localScale = Vector3.one * (V.Data.Scale * Mathf.Clamp01(_fade)); if (_fade <= 0) { _s.SetObject(V.Data.Name, false, Store); if (T != null) T.localScale = Vector3.one * V.Data.Scale; } return; }
            if (_run == null) return; Actor p = G.Player; bool carried = !first && Type != 10 && T != null && p != null && !G.Leap.Flying && Under(p.transform.position); Vector3 was = T == null ? Vector3.zero : T.position; Quaternion turned = T == null ? Quaternion.identity : T.rotation;
            _clock += dt; bool all = true; List<Step> run = _run; for (int i = 0; i < run.Count; i++)
            {
                Step t = run[i]; if (t.Phase == 0 && Due(i)) { if (t.Type == Rewind) { Rewound(); break; } t.Phase = 1; t.At = 0; Enter(t); if (_run != run) return; } if (t.Phase == 1 && Go(t, dt)) { if (_run != run) return; Leave(t); t.Phase = 2; t.Ended = _clock; } if (_run != run) return; all &= t.Phase == 2;
            }
            if (carried && (T.position != was || T.rotation != turned)) Carry(p, was, turned); if (all && _run == run) Finish();
        }
        /// The way back, the last step first; then everything begins again. Ferries and lava never rest.
        void Rewound() { var l = new List<Step>(); for (int i = _run.Count - 1; i >= 0; i--) { Step t = _run[i]; if (t.Type == Move || t.Type == Rotate || t.Type == MoveTurn || t.Type == Roll || t.Type == Spin || t.Type == Pause || t.Type == Place || t.Type == Act) l.Add(new Step { Type = t.Type, Mode = 1, Wait = t.Wait, Time = t.Time, X = t.X, Back = true, Forth = t }); } Begin(l, true); }
        /// For the tests: whether it goes anywhere when it is touched.
        public bool Travels => _steps.Exists(t => t.Type == Move || t.Type == MoveTurn || t.Type == Roll || t.Type == Rotate || t.Type == Spin);
        /// For the tests: how far it has got.
        public string Told => _run == null ? "-" : string.Join(",", _run.ConvertAll(t => t.Type + ":" + t.Phase));
        void Finish()
        {
            bool back = _run.Count > 0 && _run[0].Back || _run != _steps; _run = null; if (back) { Begin(_steps, false); return; } if (!_led && (Type != 10 || Uses != 0)) KeepNow(); if (_own.Float("PAL4_GameObject-machine-repeat") != 0 && Uses != 0) { Touch(); return; } if (Uses == 0 && Vanishes) _fade = 1;
        }
        void KeepNow() { if (!Store) return; int act = 0; for (int i = 0; i < _steps.Count; i++) if (_steps[i].Type == Act) act = i + 1; bool moves = act > 0; foreach (Step t in _steps) moves |= t.Type == Move || t.Type == Rotate || t.Type == MoveTurn || t.Type == Place; if (moves) Keep(T == null ? V.Data.Position : Space.Back(T.position), Turn, act); }
        void Noise(Step t, string kind) { string s = t.S(kind + "_sound_name"); if (s.Length > 0) G.Sound.Effect(s, 1); string fx = t.S(kind + "_effect_name"); if (fx.Length > 0 && T != null && EffectView.Document(fx) != null) t.Glow = EffectView.Create(fx, T, T.position, T.rotation, 1); }
        void Enter(Step t)
        {
            t.From = T == null ? Space.V(V.Data.Position) : T.position; t.TurnFrom = Turn; t.Pose = T == null ? Quaternion.identity : T.rotation; switch (t.Type)
            {
                case Move: t.To = t.Back ? t.Forth.From : Space.V(t.V3("move_target_")); Noise(t, "move"); break;
                case Rotate: t.TurnTo = Yawed(t.TurnFrom, t.Back ? t.Forth.TurnFrom : t.V3("rotate_target_")); Noise(t, "rotate"); break;
                case MoveTurn: t.To = t.Back ? t.Forth.From : Space.V(t.V3("movment_tPos")); t.TurnTo = Yawed(t.TurnFrom, t.Back ? t.Forth.TurnFrom : t.V3("movment_tRot")); Noise(t, "movment"); break;
                case Roll: t.To = t.Back ? t.Forth.From : t.F("moveAndSelfRot_direct") != 0 && T != null ? t.From + T.forward * t.F("moveAndSelfRot_directDist") : Space.V(t.V3("moveAndSelfRot_target_")); Noise(t, "moveAndSelfRot"); break;
                case Spin: Noise(t, "even_rotate"); break;
                case Place: Put(Space.V(t.V3("start_pos"))); Put(t.V3("start_rot")); break;
                case Act: if (V.Object != null) { t.Body = _s.Body(V); if (t.Body != null && !t.Body.Once(Movement(t.Body, t.S("action_name")))) t.Body = null; } break;
                case Item: case Gear: { int id = (int)t.F("getitem_id"); if (id > 0) G.Tell(id, t.Type == Gear ? 1 : Mathf.Max(1, (int)t.F("getitem_num", 1))); break; }
                case Money: G.TellMoney((int)t.F("getitem_money")); break;
                case Shots: { bool held = G.Locked; G.Rig.Prepare(t.S("camera_filename")); Func<bool> end = G.Rig.RunAll(); if (end == null) break; G.Locked = _locked = true; bool seek = t.F("camera_autoseek") != 0; t.Wait2 = () => { if (!end()) return false; G.Locked = held; _locked = held; if (seek) G.Rig.Follow(); return true; }; break; }
                case Seek: G.Rig.Follow(); break;
                case Lock: G.Locked = _locked = true; if (G.Player != null) { G.Player.CancelMove(); G.Player.Play(G.Player.Idle); } break;
                case Unlock: G.Locked = _locked = false; break;
                case Switch: _s.SetObject(t.S("active_object_name"), t.F("active_object_ctrl") != 0); break;
                case TouchOther: { SceneObjectView o = _s.Object(t.S("touch_other_name")); if (o == null) { Debug.LogWarning($"machine {V.Data.Name}: nothing called {t.S("touch_other_name")}"); break; } t.Other = o.Machine; G.Touched(o); break; }
                case Pause: t.Time = UnityEngine.Random.Range(t.F("time_wait_minval"), t.F("time_wait_maxval")); break;
                /* as in the original this only sets the camera shaking; the next step does not wait for it */ case Quake: _shook = true; _shakes = t.F("camera_quake_time"); _wide = t.F("camera_quake_amplitude"); _often = Mathf.Clamp(t.F("camera_quake_frequency"), 1, 60); break; case Calm: Still(); break;
            }
        }
        /// As in the original a thing turns about the upright axis only, and the short way round. Its other two angles stay as they are: from 360 to 0 they would throw it over, and the leader off it.
        static Vec3 Yawed(Vec3 from, Vec3 to) => new Vec3(from.X, from.Y + Mathf.DeltaAngle(from.Y, to.Y), from.Z);
        static float L(float a, float b, float k) => (1 - k) * a + k * b; static Vec3 L(Vec3 a, Vec3 b, float k) => new Vec3(L(a.X, b.X, k), L(a.Y, b.Y, k), L(a.Z, b.Z, k));
        /// True when the step is over.
        bool Go(Step t, float dt)
        {
            t.At += dt; float k = t.Time <= 0 ? 1 : Mathf.Clamp01(t.At / t.Time); switch (t.Type)
            {
                case Move: Put(Vector3.Lerp(t.From, t.To, k)); return k >= 1;
                case Rotate: Put(L(t.TurnFrom, t.TurnTo, k)); return k >= 1;
                case MoveTurn: Put(Vector3.Lerp(t.From, t.To, k)); Put(L(t.TurnFrom, t.TurnTo, k)); return k >= 1;
                case Roll: { Put(Vector3.Lerp(t.From, t.To, k)); Vec3 v = t.V3("moveAndSelfRot_speed_"); float a = (t.Back ? -1 : 1) * Mathf.Min(t.At, t.Time); if (T != null) T.rotation = t.Pose * Space.Euler(new Vec3(v.X * a, v.Y * a, v.Z * a)); return k >= 1; }
                case Spin: { float y = (t.Back ? -1 : 1) * t.F("even_rotate_speedY") * dt; if (T != null) { T.rotation = Quaternion.AngleAxis(-y, Vector3.up) * T.rotation; Turn = new Vec3(Turn.X, Turn.Y + y, Turn.Z); } return k >= 1; }
                case Pause: return k >= 1; case Act: return t.Body == null || t.Body.Held || !t.Body.Playing;
                case Script: { string f = t.S("script_func"); if (t.Wait2 != null) return t.Wait2(); if (f.Length == 0) return true; if (G.Scripts.Beside(_s.World, f)) { if (t.F("script_wait") == 0) return true; t.Wait2 = () => !G.Scripts.Goes(f); return false; } if (G.Scripts.Busy) return false; if (G.Player != null) { G.Player.CancelMove(); G.Player.Play(G.Player.Idle); } if (!G.Scripts.Push(_s.World, f)) { Debug.LogWarning($"machine {V.Data.Name}: no {_s.World}.{f}"); return true; } if (t.F("script_wait") == 0) return true; t.Wait2 = () => !G.Scripts.Busy; return false; }
                case Item: case Gear: case Money: return t.At > 0.2f && !G.Ui.ToastShown; case Shots: return t.Wait2 == null || t.Wait2();
                case TouchOther: return t.F("touch_other_wait") == 0 || t.Other == null || !t.Other.Running || !t.Other.V.Visible;
            }
            return true;
        }
        static void Leave(Step t) { if (t.Glow != null) UnityEngine.Object.Destroy(t.Glow.gameObject); t.Glow = null; t.Body = null; t.Other = null; t.Wait2 = null; }

        // ---- its body: ground to stand on, and something to run into
        Collision _shape => V.Shape(); float _size => V.BodySize;
        Collision Shape() => V.Shape(); bool Close(Vector3 p, float more) => V.Close(p, more);
        /// The highest place of it between two heights. As in the original only floats are ground: a door that comes up lifts nobody.
        public bool Floor(Vector3 p, float above, float below, out float y) { y = 0; if (Type != 2 || !Close(p, above + below)) return false; float s = T.localScale.x; if (s < 0.01f) return false; Vector3 o = p + Vector3.up * above; float far = (above + below) / s, d = _shape.Ray(T.InverseTransformPoint(o), Quaternion.Inverse(T.rotation) * Vector3.down, far + 0.01f); if (d > far) return false; y = o.y - d * s; return true; }
        /// Somebody stands on it.
        bool Under(Vector3 feet) => Floor(feet, 12, 15, out float y) && (!_s.Floor.Floor(feet, 12, 15, out float g) || g <= y + 0.5f || /* it brings him up to the ground above */ g > feet.y + 3);
        bool Near(Vector3 c, float r, out Vector3 q) => V.Near(c, r, out q);
        void Carry(Actor p, Vector3 was, Quaternion turned)
        {
            float yaw = Mathf.DeltaAngle(Space.YawOf(turned * Vector3.forward), Space.YawOf(T.rotation * Vector3.forward)); if ((turned * Vector3.forward).y > 0.99f) yaw = 0; Vector3 at = T.position + Space.Yaw(yaw) * (p.transform.position - was); if (Floor(at, 20, 20, out float y)) at.y = y; p.Work.Carried(at - p.transform.position); p.transform.position = at; if (Mathf.Abs(yaw) > 0.001f) p.Face(p.Yaw + yaw);
        }

        // ---- the player and it
        EffectView _fx; float _launch, _push; Vector3 _way; int _phase; float F(string k) => _trap.Float(_trap.Attributes.ContainsKey("PAL4_GameObject-obstacle_" + k) ? "PAL4_GameObject-obstacle_" + k : _trap.Attributes.ContainsKey("PAL4_GAMEOBJECT_obstacle_" + k) ? "PAL4_GAMEOBJECT_obstacle_" + k : "CSTR_GAMEOBJECT_obstacle_" + k);
        /// Called in every picture while the player walks about.
        public void Meet(Actor p, float dt)
        {
            if (!V.Visible) return; if (Type == 2) { bool on = !G.Leap.Flying && Under(p.transform.position); if (on && !_stood && _own.Float("PAL4_GAMEOBJECT_float_touch_type", 1) == 0) { _stood = true; Touch(); } _stood = on; return; }
            if (_trap == null) return; Vector3 at = p.transform.position, c = at + Vector3.up * Middle; bool hit = Uses != 0 && Near(c, Radius + 2, out _); if (hit && !_on) { _on = true; if (Contact(p)) return; } _on = hit; Vector3 d = V.Position - at; bool level = Mathf.Abs(d.y) < p.Height; d.y = 0; float far = d.magnitude, reach = (Radius + Reach()) * 0.8f; bool near = level && far <= V.Range;
            if (near && far > reach && F("suction") > 0) p.transform.position = _s.Move(at, d / far * Mathf.Min(far - reach, F("suction") * dt), Radius); if (near && F("thrust") > 0 && _push <= 0 && Uses != 0) { Harm(); _way = F("applyDirect") != 0 && T != null ? T.forward * far : -d; _way.y = 0; _push = F("thrust"); }
            if (_push > 0) { p.transform.position = _s.Move(p.transform.position, _way * _push * dt, Radius); _push -= 45 * dt; } Launch(dt);
        }
        /// Somebody touches it in the middle of a leap.
        public bool Pass(Actor p) { if (_trap == null) return false; bool hit = V.Visible && Uses != 0 && Near(p.transform.position + Vector3.up * Middle, Radius + 2, out _), first = hit && !_on; _on = hit; return first && Contact(p); }
        float Reach() { if (T == null) return 0; Shape(); return Mathf.Min(_size * T.localScale.x, V.Range); }
        bool Contact(Actor p) { string f = V.Data.Script; bool said = false; if (f.Length > 0) { p.CancelMove(); said = G.Scripts.Push(_s.World, f); if (said) { if (!G.Leap.Flying) p.Play(p.Idle); } else Debug.LogWarning($"trap {V.Data.Name}: no {_s.World}.{f}"); } if (F("thrust") <= 0) Harm(); if (!Running) Touch(); return said; }
        void Harm() { float hurt = F("effHurt"); switch ((int)F("effType")) { case 1: if (hurt > 0) G.Ailments.Hurt(hurt); break; case 2: if (hurt > 0) G.Ailments.Burn(F("effTime"), F("effDuration"), hurt); break; case 3: G.Ailments.Drag(F("effTime")); break; } }
        /// Throws another thing of the scene again and again.
        void Launch(float dt)
        {
            string n = _trap.Text("CSTR_GAMEOBJECT_obstacle_launch_name"); if (n.Length == 0) return; if (_phase == 0) { _launch = UnityEngine.Random.Range(F("launch_tMin"), F("launch_tMax")); _phase = 1; } _launch -= dt; if (_launch > 0) return;
            if (_phase == 1) { _phase = 2; string fx = _trap.Text("CSTR_GAMEOBJECT_obstacle_launchEff"); if (fx.Length > 0 && T != null && EffectView.Document(fx) != null) _fx = EffectView.Create(fx, T, T.position, T.rotation, 1, 1); } if (_fx != null && !_fx.Finished && _launch > -3) return; _fx = null; _phase = 0;
            SceneObjectView o = _s.Object(n); if (o == null || o.Machine == null || T == null) return; o.Machine.Halt(); o.Machine._fade = 0; o.Machine._on = false; o.Uses = o.Made; _s.SetObject(n, true, false); if (o.Object != null) { o.Object.transform.localScale = Vector3.one * o.Data.Scale; o.Object.transform.position = T.position; } o.Machine.Touch();
        }
    }
}
