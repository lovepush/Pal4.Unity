// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Whoever dies in a fight falls to the ground instead of lying there at once, and gets up over the knees.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        sealed class Way { public readonly List<float> At = new List<float>(), Head = new List<float>(), Hip = new List<float>(), Low = new List<float>(); public float Full; public string Lowest = ""; /* the seconds until the head is below a part of its height for the first time, and above it for the last */ public float Under(float part) { int i = Head.FindIndex(y => y < Full * part); return i < 0 ? -1 : At[i]; } public float Over(float part) { int i = Head.FindIndex(y => y > Full * part); return i < 0 ? -1 : At[i]; }
            /* the fastest that the head sinks or rises, over at least 0.05 seconds */ public float Pace() { float most = 0; for (int i = 0, k = 0; i < At.Count; i++) { while (k < At.Count && At[k] - At[i] < 0.05f) k++; if (k < At.Count) most = Mathf.Max(most, Mathf.Abs(Head[k] - Head[i]) / (At[k] - At[i])); } return most; }
            public string Line(float every) { var l = new List<string>(); float next = 0; for (int i = 0; i < At.Count; i++) if (At[i] >= next) { l.Add($"{At[i]:0.0}:{Head[i]:0}/{Hip[i]:0}"); next += every; } return string.Join(" ", l); } }
        static readonly uint[] Limbs = { 1000, 1094, 1040, 1001, 1002, 1019, 1024, 1056, 1073, 1078, 1021, 1075, 1039, 1093 };
        /// Watches how high the head is while something happens, and takes pictures of it on the way.
        IEnumerator Watch(Actor a, Way w, float seconds, string name, params float[] shots)
        {
            Transform[] all = Limbs.Select(x => a.Bone(x)).Where(x => x != null).ToArray(); Transform head = a.Bone(1001u), hip = a.Bone(1000u); float start = Time.time, y = a.transform.position.y; int n = 0;
            while (a != null && Time.time - start < seconds)
            {
                yield return new WaitForEndOfFrame(); float t = Time.time - start; if (a == null) yield break; w.At.Add(t); w.Head.Add(head.position.y - y); w.Hip.Add(hip.position.y - y); Transform deep = all.OrderBy(x => x.position.y).First(); w.Low.Add(deep.position.y - y); if (w.Low[w.Low.Count - 1] <= w.Low.Min()) w.Lowest = $"{Limbs.First(x => a.Bone(x) == deep)} at {t:0.00}";
                if (name != null && n < shots.Length && t >= shots[n]) { float was = Time.timeScale; Time.timeScale = 0; yield return null; yield return Shot($"{name}_{shots[n] * 100:000}"); Time.timeScale = was; n++; } else yield return null;
            }
        }
        /// The ways themselves, for every body of the party.
        IEnumerator Downs()
        {
            Vector3 at = _g.Player.transform.position; foreach (string id in new[] { "101", "102", "103", "104", "105", "106", "107" })
            {
                ActorModel m = ActorModel.Load(id); m.Clip("Z01"); var clock = System.Diagnostics.Stopwatch.StartNew(); ActionClip fall = m.Clip(ActorModel.Falls), rise = m.Clip(ActorModel.Rises), kneel = m.Clip(ActorModel.Kneels); float cost = (float)clock.Elapsed.TotalMilliseconds; Expect(fall != null && rise != null && kneel != null, $"{id} has its ways, made in {cost:0} ms"); if (fall == null) { if (Arg("-plain") == null) continue; }
                Actor a = Actor.Create(id, _g.Scene.transform, "topple" + id); a.Steps = false; a.Place(at, 0); a.Idle = "Z01"; a.Play("Z01"); yield return new WaitForSeconds(0.4f); Transform head = a.Bone(1001u); float full = head.position.y - at.y;
                var w = new Way { Full = full }; if (!a.Once(ActorModel.Falls)) a.Once("Z12"); yield return Watch(a, w, 1.7f, null); Note($"  {id} falls, head/hip: {w.Line(0.1f)}"); float knees = w.Under(0.7f), down = w.Under(0.2f);
                Expect(knees > 0.25f && knees < 0.65f && down > 0.85f && down < 1.2f && down - knees > 0.35f, $"{id} is on the knees after {knees:0.00} s and on the ground after {down:0.00} s"); Expect(w.Pace() < 260, $"{id} the head never falls faster than {w.Pace():0} a second"); Expect(w.Low.Min() > -6, $"{id} nothing sinks into the ground: {w.Low.Min():0.0}");
                Vector3[] mine = Limbs.Select(x => a.Bone(x).position).ToArray(); Quaternion[] turns = Limbs.Select(x => a.Bone(x).rotation).ToArray(); Actor b = Actor.Create(id, _g.Scene.transform, "lies"); b.Steps = false; b.Place(at, 0); b.Once("Z12"); yield return new WaitForSeconds(0.6f); float off = 0, turned = 0; for (int i = 0; i < Limbs.Length; i++) { off = Mathf.Max(off, Vector3.Distance(mine[i], b.Bone(Limbs[i]).position)); turned = Mathf.Max(turned, Quaternion.Angle(turns[i], b.Bone(Limbs[i]).rotation)); } Expect(off < 1.5f && turned < 8, $"{id} lies as the original does: {off:0.00} and {turned:0.0} degrees off"); Destroy(b.gameObject);
                foreach (string way in new[] { ActorModel.Rises, ActorModel.Kneels })
                {
                    a.Once(ActorModel.Falls, 1.5f); yield return new WaitForSeconds(0.3f); var up = new Way { Full = full }; bool whole = way == ActorModel.Rises; a.Idle = whole ? "Z01" : "Z11"; if (!a.Play(way, 1)) a.Stop(); yield return Watch(a, up, 1.8f, null); float half = up.Over(0.35f), stands = up.Over(whole ? 0.95f : 0.4f), last = up.Head[up.Head.Count - 1] / full;
                    Note($"  {id} gets up, head/hip: {up.Line(0.1f)}"); Expect(half > 0.2f && stands > (whole ? 0.8f : 0.25f) && up.Pace() < 260 && up.Low.Min() > -6 && a.Action == a.Idle && (whole ? last > 0.95f : last > 0.4f && last < 0.75f), $"{id} {(whole ? "stands" : "kneels")} after {stands:0.00} s, at most {up.Pace():0} a second, lowest {up.Low.Min():0.0}, then {a.Action}");
                }
                Destroy(a.gameObject); yield return null;
            }
        }
        /// In a fight: from standing, from the knees, out of a guard, two at once, and up again.
        IEnumerator Topples()
        {
            BattleView b = null; yield return Stand(x => b = x, 2505, 2505); if (b == null) yield break; List<Fighter> we = b.Rules.Party.ToList(); Fighter foe = b.Rules.Enemies[0]; foreach (Fighter f in b.Rules.Enemies) Strong(f); float[] shots = { 0.05f, 0.2f, 0.35f, 0.5f, 0.7f, 0.85f, 0.95f, 1.05f, 1.3f }; bool pictures = Arg("-pictures") != null; void Look(Actor a) { if (!pictures) return; Vector3 at = a.transform.position + Vector3.up * 26; _g.Rig.Fix(at + Quaternion.Euler(0, a.Yaw + 90, 0) * Vector3.forward * 170 + Vector3.up * 34, at); }
            void Kill(Battle r, Fighter f, params BattleEventKind[] first) { foreach (BattleEventKind k in first) r.Events.Enqueue(new BattleEvent { Kind = k, Actor = foe, Target = f }); r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Damage, Actor = foe, Target = f, Value = f.Hp }); f.Hp = 0; r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Death, Actor = foe, Target = f }); }
            /* the fall begins when it is told */ IEnumerator Fell(Fighter f, Way w, int from, string name) { yield return Till(() => Told(b, from, "falls " + f.Name) >= 0, 6); yield return Watch(b.BodyOf(f), w, 1.6f, name, shots); }
            foreach (Fighter f in we)
            {
                Actor a = b.BodyOf(f); float full = a.Bone(1001u).position.y - a.transform.position.y; Look(a);
                foreach (string how in new[] { "well", "weak", "guards" })
                {
                    Fresh(b); f.Hp = how == "weak" ? Mathf.Max(1, f.MaxHp / 10) : f.MaxHp; yield return b.Try(r => { }, null); yield return new WaitForSeconds(how == "weak" ? 1.2f : 0.5f); string before = a.Action; var w = new Way { Full = full }; int from = b.Said.Count; Coroutine c = StartCoroutine(Fell(f, w, from, pictures ? $"{f.Id}_{how}" : null)); float began = Time.time;
                    yield return b.Try(r => { if (how == "guards") Kill(r, f, BattleEventKind.FendOff); else Kill(r, f); }, null); float free = Time.time - began; yield return c; Note($"  {a.name} {how} ({before}): {w.Line(0.1f)}; the fight goes on after {free:0.00} s");
                    float down = w.Under(0.2f), most = w.Head.Max() / full; bool weak = how == "weak"; Expect(weak ? down > 0.35f && down < 0.8f && most < 0.8f : down > 0.8f && down < 1.25f && w.Under(0.7f) > 0.2f, $"{f.Name} {how}: on the ground after {down:0.00} s, highest {most:0.00}"); Expect(w.Pace() < 280 && w.Low.Min() > -6 && a.Down && f.Dead, $"{f.Name} {how}: at most {w.Pace():0} a second, lowest {w.Low.Min():0.0} ({w.Lowest}, at first {w.Low[0]:0.0})");
                    /* raised with little strength one stays on the knees, a strong medicine brings one to the feet */ bool little = weak; var up = new Way { Full = full }; from = b.Said.Count; IEnumerator Rose() { yield return Till(() => Told(b, from, "up " + f.Name) >= 0, 8); yield return Watch(a, up, 1.8f, pictures && !weak ? $"{f.Id}_up" : null, 0.05f, 0.3f, 0.5f, 0.7f, 0.9f, 1.2f); } c = StartCoroutine(Rose()); yield return b.Try(r => { f.Hp = little ? Mathf.Max(1, f.MaxHp / 10) : f.MaxHp; r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Revive, Actor = foe, Target = f, Value = f.Hp }); }, null); yield return c;
                    float stands = up.Over(little ? 0.4f : 0.95f); Expect(up.Head.Count > 5 && stands > (little ? 0.2f : 0.7f) && up.Pace() < 260 && a.Action == (little ? "Z11" : "Z01"), $"{f.Name} is up after {stands:0.00} s, at most {up.Pace():0} a second, then {a.Action}");
                }
            }
            _g.Rig.Follow(); if (we.Count < 3) yield break; /* two at once, and one is left */ Fresh(b); yield return b.Try(r => { }, null); yield return new WaitForSeconds(0.5f);
            { int from = b.Said.Count; var two = new[] { new Way(), new Way() }; var c = new List<Coroutine>(); for (int i = 0; i < 2; i++) { two[i].Full = b.BodyOf(we[i]).Bone(1001u).position.y - b.BodyOf(we[i]).transform.position.y; c.Add(StartCoroutine(Fell(we[i], two[i], from, null))); } yield return b.Try(r => { Kill(r, we[0]); Kill(r, we[1]); }, null); foreach (Coroutine x in c) yield return x; float gap = Mathf.Abs(Told(b, from, "falls " + we[0].Name) - Told(b, from, "falls " + we[1].Name)); Expect(gap < 0.8f && two.All(w => w.Under(0.2f) > 0.8f), $"two fall {gap:0.00} s apart, on the ground after {two[0].Under(0.2f):0.00} and {two[1].Under(0.2f):0.00} s"); }
            /* and the fight goes on with the last one, whose order is asked for */ Fresh(b); yield return b.Try(r => { }, null); yield return Till(() => b.Waiting == "command", 10); Expect(b.Waiting == "command" && we[0].Dead && b.BodyOf(we[0]).Down, "the fallen stay down and the next order is asked for");
            /* the last one falls as well before the fight is lost */ int at = b.Said.Count; StartCoroutine(b.Try(r => { foreach (Fighter f in we) if (!f.Dead) Kill(r, f); }, null)); float fell = -1, over = -1, end = Time.time + 15; while (Time.time < end && over < 0) { if (fell < 0) fell = Told(b, at, "falls "); if (b == null || b.Ends) over = Time.time; yield return null; } Expect(fell > 0 && over - fell > Collapse.Lands, $"the fight is lost {over - fell:0.00} s after the last one began to fall");
        }
        /// -topple M02/1 [-parts ways,fight] [-team 0123] [-garb 012] [-pictures 1] [-plain 1]: plain is the original, that has to fail.
        IEnumerator ToppleTest()
        {
            ActorModel.Plain = Arg("-plain") != null; yield return Ready(Arg("-topple"), int.Parse(Arg("-progress") ?? "10602")); foreach (char x in Arg("-garb") ?? "") _g.Garb(x - (char)48, true); _g.Locked = false; yield return Wait(5); string parts = Arg("-parts") ?? "ways,fight"; if (parts.Contains("ways")) yield return Downs(); if (parts.Contains("fight")) yield return Topples(); ActorModel.Plain = false; Finish();
        }
    }
}
