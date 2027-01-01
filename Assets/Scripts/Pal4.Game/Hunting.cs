// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
// The monsters of the field: the ways they walk, the hunt for the leader, the way back, and who takes part in a fight.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// At its own business, after the leader, or on the way back to where it noticed the leader.
    public enum Chase { None, After, Back }

    /// A monster walking about in the field; touching it starts a fight.
    public sealed class SceneMonsterView
    {
        public SceneMonster Data; public Actor Actor; public bool Visible, Store; public float Away; public bool Far => Away >= 1; public string Script = ""; internal Renderer[] Renderers; internal Material[][] BaseMats; internal bool CastsShadow;
        /// Its place in the scene, and how fast it runs.
        public Vector3 Home; public float Speed;
        /// Seconds in a snare; under a scent that confuses; in which touching it does nothing.
        public float Held, Dazed, Rest;
        public Chase Mode { get; internal set; } public bool Chasing => Mode == Chase.After;
        /* where it noticed the leader, where it runs to, since when it knows that place, how long it has been after the leader and on the way back, how long something is in its way */ internal Vector3 From, Goal; internal bool Going; internal float Aimed, Since, Backed, Stuck; internal NpcPatrolAgent Patrol;
        static float Number(uint v) => BitConverter.ToSingle(BitConverter.GetBytes(v), 0);
        /// How near the leader has to come to be noticed; how far the one who notices calls others; how far away the others may be to take part in its fight.
        public float Notice => Number(Data.Fields[1]); public float Call => Number(Data.Fields[2]); public float Group => Number(Data.Fields[3]);
        public int Seat(int i) => (int)Data.Cache.Float("AAB_MST_ESSBEH_combat_pos_" + i, i);
        public Vector3 At => Actor.transform.position;
    }

    /// A monster looks for the leader once a second and runs to where the leader was then. Whoever steps aside lets it run past and sees its back: that is what makes an attack from behind possible.
    public sealed class Hunting
    {
        public const float Look = 1, Leash = 1000, Body = 18; const float Arm = 12, There = 0.05f, Patience = 1;
        readonly SceneView _s; NpcPatrolWorld _world; readonly List<SceneMonsterView> _walkers = new List<SceneMonsterView>(); /* the last picture in which the monsters could hunt */ int _hunted;
        public Hunting(SceneView s) { _s = s; }
        public int Walkers => _walkers.Count;
        static bool Here(SceneMonsterView v) => v.Visible && v.Actor != null;
        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
        static Vector3 Middle(Actor a) => a.transform.position + Vector3.up * a.Height / 2;
        /// The ways that the scene file gives to some of them. The others stand where they are.
        public void Bind(List<ScenePath> paths)
        {
            _walkers.Clear(); _world = new NpcPatrolWorld(paths) { Beasts = true, PrimeColdStartSpeed = false };
            foreach (SceneMonsterView v in _s.Monsters) { NpcBehaviorGroup g = NpcBehaviorGroup.Parse(v.Data.Behavior, "MSTINFO", "MST"); if (g == null) continue; SceneMonsterView own = v; v.Patrol = new NpcPatrolAgent(_world, g, new SceneView.PatrolBridge(_s, v.Data.Name, () => own.Actor, () => own.Visible, null)); _walkers.Add(v); }
            _walkers.Sort((a, b) => string.CompareOrdinal(a.Data.Name, b.Data.Name));
        }
        public void Clear() { foreach (SceneMonsterView v in _walkers) v.Patrol?.Suspend(); }


        // ---- what they do
        void Stand(SceneMonsterView v) { if (v.Actor == null) return; v.Actor.CancelMove(); if (!v.Actor.Play("C01")) v.Actor.Play("Z01"); }
        static void Run(SceneMonsterView v) { if (!v.Actor.Play("Z02") && !v.Actor.Play("C03")) v.Actor.Play("C02"); }
        /// It has seen the leader or was called. It comes back to this place later.
        public void Rouse(SceneMonsterView v) { if (!Here(v)) return; v.Patrol?.Suspend(); v.Actor.CancelMove(); v.Mode = Chase.After; v.From = v.Goal = v.At; v.Going = false; v.Aimed = Look; v.Since = v.Backed = v.Stuck = 0; }
        /// It gives up and runs back to where it was when it noticed the leader. On the way it does not look round.
        public void GoBack(SceneMonsterView v) { if (v.Mode != Chase.After) return; v.Mode = Chase.Back; v.Goal = v.From; v.Going = true; v.Backed = v.Stuck = 0; if (Here(v)) Stand(v); }
        /// Everybody gives up: a script says so, the leader is held or leaps.
        public void StopAll() { foreach (SceneMonsterView v in _s.Monsters) GoBack(v); }
        void Settle(SceneMonsterView v) { v.Mode = Chase.None; v.Going = false; v.Since = v.Backed = v.Stuck = 0; if (Here(v)) Stand(v); v.Patrol?.Resume(); }
        /// Back to the place that the scene file gives it, at once.
        public void Reset(SceneMonsterView v) { v.Held = 0; if (v.Actor != null) v.Actor.Place(v.Home, v.Data.Rotation.Y); Settle(v); }
        /// Caught in a snare: it cannot move, but it can be touched, and it still comes to a fight nearby.
        public void Hold(SceneMonsterView v, float seconds) { v.Patrol?.Suspend(); v.Held = seconds; Stand(v); }
        /// Runs on towards its goal and looks where it runs. False when something has been in its way for a while.
        bool Step(SceneMonsterView v, float dt)
        {
            if (!v.Going) return true; Vector3 at = v.At, d = v.Goal - at; d.y = 0; float far = d.magnitude; if (far <= There) { v.Going = false; return true; }
            float go = Mathf.Min(far, v.Speed * dt); if (go < 1e-4f) return true; Vector3 to = _s.Move(at, d / far * go, Arm), way = to - at; way.y = 0; v.Actor.transform.position = to; bool free = way.magnitude > go * 0.1f; if (free) v.Actor.Face(Space.YawOf(way)); v.Stuck = free ? 0 : v.Stuck + dt; return v.Stuck < Patience;
        }
        /// Their own affairs, which go on while the leader talks: the ways they walk, the run back, the end of a snare.
        public void Work(float dt)
        {
            if (dt <= 0) return; foreach (SceneMonsterView v in _s.Monsters)
            {
                if (v.Dazed > 0) v.Dazed -= dt; if (v.Rest > 0) v.Rest -= dt; if (!Here(v)) continue; if (v.Held > 0) { if ((v.Held -= dt) <= 0) GoBack(v); continue; } if (v.Mode != Chase.Back) continue;
                /* somebody who does not find the way back in three times the time of the hunt is put there */ if ((v.Backed += dt) > v.Since * 3) { Reset(v); continue; } Run(v); Step(v, dt); if (Flat(v.From - v.At) <= There) { v.Actor.transform.position = v.From; Settle(v); }
            }
            if (_walkers.Count == 0) return; float left = Mathf.Min(dt, 0.25f); while (left > 0) { float step = Mathf.Min(left, 0.05f); left -= step; _world.Advance(step); foreach (SceneMonsterView v in _walkers) if (v.Mode == Chase.None && v.Held <= 0) v.Patrol.Advance(step); }
        }
        /// While a window holds everybody, whoever was running waits as well; without that it would run on the spot.
        public void Wait() { if (Time.frameCount - _hunted > 1) foreach (SceneMonsterView v in _s.Monsters) if (v.Chasing && v.Actor != null && v.Held <= 0) Stand(v); }
        /// Near enough on the same floor, and no wall between. Where it looks does not matter.
        bool Notices(SceneMonsterView v, Actor p) => Level(v, p, 2) && Flat(p.transform.position - v.At) <= v.Notice && !_s.Wall.Blocks(Middle(v.Actor), Middle(p));
        static bool Level(SceneMonsterView v, Actor p, float times) => Mathf.Abs(p.transform.position.y - v.At.y) < p.Radius * times;
        /// Moves whoever is after the leader and lets the others look round. Returns the one that has touched the leader. Calm: nobody hunts, as during the time of rest after a flight.
        public SceneMonsterView Hunt(Actor p, float dt, bool calm)
        {
            _hunted = Time.frameCount; Vector3 me = p.transform.position; SceneMonsterView hit = null; foreach (SceneMonsterView v in _s.Monsters)
            {
                if (!Here(v)) continue; bool near = Touches(v, p); if (near && hit == null && v.Rest <= 0) hit = v; if (v.Held > 0) continue;
                if (v.Mode == Chase.None && !calm && Notices(v, p)) { Rouse(v); foreach (SceneMonsterView o in _s.Monsters) if (o != v && Here(o) && o.Mode == Chase.None && o.Held <= 0 && Called(o, v, p)) Rouse(o); } if (v.Mode != Chase.After) continue;
                v.Since += dt; if (calm || Flat(v.At - v.From) >= Leash) { GoBack(v); continue; } if (near) { Stand(v); continue; } Run(v);
                if (v.Aimed < Look) v.Aimed += dt; else { v.Aimed = 0; if (!_s.Ground(me).HasValue) { GoBack(v); continue; } v.Goal = me; v.Going = true; v.Stuck = 0; } if (!Step(v, dt)) GoBack(v);
            }
            return hit;
        }
        /// As far apart as the leader is round and the monster is large.
        static bool Touches(SceneMonsterView v, Actor p) => Level(v, p, 2) && Flat(p.transform.position - v.At) <= Body + v.Actor.Radius;
        /// The one who notices the leader calls those around it.
        bool Called(SceneMonsterView o, SceneMonsterView by, Actor p) => Mathf.Abs(o.At.y - by.At.y) < p.Radius * 4 && Flat(o.At - by.At) <= by.Call && !_s.Wall.Blocks(Middle(by.Actor), Middle(o.Actor));
        /// Whether a monster comes to the fight another one has begun: both are after the leader, on the same ground, not too far apart and with no wall between. There is no limit to how many do.
        public bool Joins(SceneMonsterView o, SceneMonsterView m, Actor p) => o != m && Here(o) && o.Chasing && m.Chasing && o.Script.Length == 0 && Mathf.Abs(o.At.y - m.At.y) < p.Radius * 2 && Flat(o.At - m.At) <= m.Group && !_s.Wall.Blocks(Middle(m.Actor), Middle(o.Actor));
        /// Who begins the fight. When both look the same way, within 45 degrees, the one behind has caught the other from behind: 1 the party, 2 the monsters. Otherwise nobody: 0.
        public static int First(Transform p, Transform m)
        {
            Vector3 d = m.position - p.position, a = p.forward, b = m.forward; a.y = b.y = d.y = 0; if (a.sqrMagnitude < 1e-4f || b.sqrMagnitude < 1e-4f || Vector3.Angle(a, b) >= 45) return 0; return Vector3.Dot(d, a) > 0 ? 1 : 2;
        }
    }
}
