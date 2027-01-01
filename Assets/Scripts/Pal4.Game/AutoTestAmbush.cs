// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Attacks from behind in the field: whether they are possible, what brings the monsters to the leader and back, and how the fight begins then.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        static readonly FieldInfo SetupOf = typeof(BattleView).GetField("_setup", BindingFlags.NonPublic | BindingFlags.Instance); static BattleSetup Began(BattleView b) => (BattleSetup)SetupOf.GetValue(b);
        /// Walks in a direction of the world, as somebody with the keys would.
        void Walk(Vector3 d) { d.y = 0; if (d.sqrMagnitude < 1e-4f) { _g.AutoMove = null; return; } d.Normalize(); Vector3 f = _g.Rig.transform.forward; f.y = 0; f.Normalize(); _g.AutoMove = new Vector2(Vector3.Dot(d, new Vector3(f.z, 0, -f.x)), Vector3.Dot(d, f)); }
        /// Wins the fight that is going on, fast.
        IEnumerator Beat() { float end = Time.realtimeSinceStartup + 90; while (_g.Battle != null && Time.realtimeSinceStartup < end) { BattleView b = _g.Battle; if (b.Ready && b.Rules != null) { b.Rules.CanFlee = false; if (b.Opening) _g.AutoConfirm = true; if (!b.Auto) b.ToggleAuto(); foreach (Fighter f in b.Rules.Enemies) f.Hp = Mathf.Min(f.Hp, 1); foreach (Fighter f in b.Rules.Party) f.Hp = f.MaxHp; Time.timeScale = 6; if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; } yield return null; } Time.timeScale = 1; Expect(_g.Battle == null, "the fight ends"); yield return new WaitForSeconds(0.5f); }
        /// Open ground around a monster: the way out, or null.
        Vector3? Room(Vector3 at, float far) { Vector3? best = null; float most = 0; for (int i = 0; i < 24; i++) { Vector3 d = Quaternion.Euler(0, i * 15, 0) * Vector3.forward, s = Quaternion.Euler(0, 90, 0) * d; Vector3 q = _g.Scene.Move(at, d * far, 14); float got = Mathf.Min((q - at).magnitude / far, Mathf.Min((_g.Scene.Move(q, s * 90, 14) - q).magnitude, (_g.Scene.Move(q, s * -90, 14) - q).magnitude) / 90); if (got > most) { most = got; best = q; } } return most > 0.85f ? best : null; }
        /// Dances round a monster that is after the leader and runs at it as soon as its back shows. Tells who began the fight, -1 for no fight.
        IEnumerator Dance(SceneMonsterView m, Vector3 start, Action<int> told)
        {
            _g.PlaceLeader(start); _g.Player.Face(Space.YawOf(m.Actor.transform.position - start)); _g.Rig.Follow(); _g.Locked = false; _g.Safe = 0; float end = Time.time + 12, safe = m.Actor.Radius + 18 + 14, turn = 0; while (_g.Battle == null && Time.time < end)
            {
                Vector3 a = m.Actor.transform.position, d = _g.Player.transform.position - a, f = m.Actor.transform.forward; d.y = f.y = 0; float far = d.magnitude, back = Vector3.Angle(d, -f);
                if (far > 260) { Walk(-d); yield return null; continue; } if (back < 30) { Walk(-d); yield return null; continue; }
                float side = Mathf.Sign(Vector3.Cross(d, -f).y); if (turn == 0 || back < 150) turn = side; Vector3 round = Quaternion.Euler(0, 90 * turn, 0) * d.normalized; Walk(round + d.normalized * Mathf.Clamp((safe + 6 - far) / 12, -1, 1.5f)); yield return null;
            }
            _g.AutoMove = null; told(_g.Battle == null ? -1 : Began(_g.Battle).First);
        }
        bool Put(Vector3 q, Vector3 look) { float? g = _g.Scene.Ground(q); if (!g.HasValue) { Debug.LogError($"no ground at {q}"); return false; } _g.PlaceLeader(new Vector3(q.x, g.Value, q.z)); _g.Player.Face(Space.YawOf(look)); _g.Rig.Follow(); return true; }
        static float Off(Actor a, Vector3 to) => Mathf.Abs(Mathf.DeltaAngle(a.Yaw, Space.YawOf(to - a.transform.position))); static uint Bits(float v) => BitConverter.ToUInt32(BitConverter.GetBytes(v), 0);
        IEnumerator Till(Func<bool> ok, float seconds) { float end = Time.time + seconds; while (!ok() && Time.time < end) yield return null; }
        /// Only these monsters are there, each at its own place.
        void Alone(params SceneMonsterView[] who) { _g.Safe = 1000; foreach (SceneMonsterView v in _g.Scene.Monsters) { bool on = who.Contains(v); if (v.Visible != on) _g.Scene.SetMonster(v.Data.Name, on); if (on) { _g.Scene.Wild.Reset(v); v.Rest = v.Dazed = 0; } } }
        /// How a fight begins: who has the first move, who stands with the back to the others, what is said, and that they turn round together.
        IEnumerator Opens(int first, int groups, string name)
        {
            yield return Till(() => _g.Battle != null, 5); _g.AutoMove = null; if (_g.Battle == null) { Debug.LogError("wrong: " + name + ": no fight"); yield break; } BattleView b = _g.Battle; BattleSetup s = Began(b); Expect(s.First == first && s.Groups == groups, $"{name}: first {s.First}, {s.Groups} groups"); float end = Time.realtimeSinceStartup + 25; while (b != null && !b.Ready && Time.realtimeSinceStartup < end) yield return null; yield return Wait(2);
            float Most(IEnumerable<Fighter> l) => l.Where(f => f.Active).Select(b.Turned).DefaultIfEmpty(0).Max(); float Least(IEnumerable<Fighter> l) => l.Where(f => f.Active).Select(b.Turned).DefaultIfEmpty(0).Min(); List<Fighter> we = b.Rules.Party.ToList(), they = b.Rules.Enemies.ToList(), back = first == 1 ? they : we;
            Expect((first == 2 ? Least(we) > 170 : Most(we) < 5) && (first == 1 ? Least(they) > 170 : Most(they) < 5), $"{name}: the party looks away {Least(we):0}-{Most(we):0}, the monsters {Least(they):0}-{Most(they):0}"); yield return new WaitForSeconds(0.5f); yield return Shot("opens_" + name.Replace((char)32, (char)95));
            string word = first == 1 ? "我方先攻" : first == 2 ? "遭到偷袭" : "混战"; while (b != null && b.Opening && Time.realtimeSinceStartup < end) { _g.AutoConfirm = true; yield return null; } yield return Wait(3); if (first != 0 || groups > 1) Expect(b.Said.Any(x => x.StartsWith("hint", StringComparison.Ordinal) && x.Contains(word) && (groups < 2 || x.Contains(groups + "队"))), name + ": said " + string.Join(" | ", b.Said));
            if (first != 0) { if (!b.Auto) b.ToggleAuto(); int from = b.Said.Count; bool Hit() => b == null || b.Said.Skip(from).Any(x => x.StartsWith("number", StringComparison.Ordinal) && back.Any(f => x.Contains(f.Name))); end = Time.realtimeSinceStartup + 25; while (!Hit() && Time.realtimeSinceStartup < end) { foreach (Fighter f in back) if (f.Active) f.Hp = f.MaxHp; yield return null; } yield return new WaitForSeconds(1.6f); if (b != null) Expect(Hit() && back.Where(f => f.Active).Count(f => b.Turned(f) > 5) <= 1, $"{name}: after the first blow they have turned round, still away {Most(back):0}"); }
            yield return Beat();
        }
        IEnumerator Chases(List<SceneMonsterView> l)
        {
            Hunting w = _g.Scene.Wild; SceneMonsterView m = l[0]; Alone(m); Vector3 q = Room(m.At, 150).Value; _g.Cheats.Peace = true; _g.Safe = 0; Put(q, m.At - q); yield return Till(() => m.Going, 2); yield return Wait(3); Expect(m.Chasing && Off(m.Actor, q) < 10, $"{m.Data.Name} notices the leader at 150 of {m.Notice:0} and runs there");
            float yaw = m.Actor.Yaw, t = Time.time, turned = -1; Vector3 s = Quaternion.Euler(0, 90, 0) * (q - m.At).normalized * 90; if ((_g.Scene.Move(q, s, 14) - q - s).magnitude > 10) s = -s; Put(q + s, m.At - q); while (Time.time < t + 1.6f) { yield return null; if (turned < 0 && Mathf.Abs(Mathf.DeltaAngle(yaw, m.Actor.Yaw)) > 15) turned = Time.time - t; } Expect(turned > 0.5f && turned < 1.2f, $"it looks for the leader again after {turned:0.00} s");
            /* the story holds the leader */ Vector3 from = m.From; _g.Locked = true; yield return Wait(2); Expect(m.Mode == Chase.Back, "it gives up when the leader is held"); t = Time.time; yield return Till(() => m.Mode == Chase.None, 10); Expect(m.Mode == Chase.None && ((m.At - from).magnitude < 1 || (m.At - m.Home).magnitude < 1), $"it is back after {Time.time - t:0.0} s, {(m.At - from).magnitude:0.0} from where it was"); _g.Locked = false;
            /* the time of rest after a flight */ yield return Till(() => m.Chasing, 3); _g.Safe = 3; yield return Wait(2); Expect(m.Mode != Chase.After, "nobody hunts in the time of rest"); yield return Till(() => m.Mode == Chase.None, 8); yield return Till(() => m.Chasing, 4); Expect(m.Chasing, "and afterwards it hunts again");
            /* calling others */ SceneMonsterView a = l[1], b = l[2]; uint[] fa = (uint[])a.Data.Fields.Clone(), fb = (uint[])b.Data.Fields.Clone(); foreach (float call in new[] { 0f, 120f }) { Alone(a, b); q = Room(a.At, 120).Value; b.Actor.Place(a.At + (a.At - q).normalized * 60, 0); a.Data.Fields[2] = Bits(call); b.Data.Fields[1] = Bits(1); _g.Safe = 0; Put(q, a.At - q); yield return Till(() => a.Chasing, 2); yield return Wait(3); Expect(a.Chasing && b.Chasing == call > 0, $"call {call:0}: the first hunts {a.Chasing}, the other {b.Chasing}"); }
            a.Data.Fields[3] = Bits(200); _g.Player.Face(Space.YawOf(q - a.At)); _g.Cheats.Peace = false; yield return Opens(2, 2, "two groups"); a.Data.Fields = fa; b.Data.Fields = fb;
        }
        IEnumerator Backs(List<SceneMonsterView> l)
        {
            Hunting w = _g.Scene.Wild; _g.Cheats.Peace = false; SceneMonsterView m = l[0]; Alone(m); Vector3 q = Room(m.At, 80).Value; w.Hold(m, 5); m.Actor.Face(Space.YawOf(m.At - q)); Put(q, m.At - q); _g.Safe = 0; yield return Wait(2); Walk(m.At - q); yield return Opens(1, 1, "in a snare");
            m = l[1]; Alone(m); q = Room(m.At, 170).Value; w.Rouse(m); m.From = q; m.Since = 5; w.GoBack(m); Vector3 d = (q - m.At).normalized; Put(m.At - d * (m.Actor.Radius + 18 + 8), d); _g.Safe = 0; Walk(d); yield return Opens(1, 1, "on the way back");
            m = l[2]; Alone(m); q = Room(m.At, 120).Value; Put(q, q - m.At); _g.Safe = 0; yield return Opens(2, 1, "caught");
            m = l[3]; Alone(m); q = Room(m.At, 120).Value; Put(q, m.At - q); _g.Safe = 0; yield return Opens(0, 1, "face to face");
        }
        /// The monsters walk the ways that the scene gives them; the others stay where they are.
        IEnumerator Ways()
        {
            _g.Safe = 1000; var l = _g.Scene.Monsters.Where(v => v.Visible && v.Actor != null).ToList(); foreach (SceneMonsterView v in l) _g.Scene.Wild.Reset(v); var was = l.ToDictionary(v => v, v => v.At); var far = l.ToDictionary(v => v, v => 0f); int astray = 0, steps = 0, glides = 0; Time.timeScale = 4; float end = Time.time + 24; while (Time.time < end) { var old = l.ToDictionary(v => v, v => v.At); yield return null; foreach (SceneMonsterView v in l) { Vector3 d = v.At - old[v]; d.y = 0; if (d.magnitude > 0.2f) { steps++; if (!v.Actor.Strides) glides++; if (Off(v.Actor, v.At + d * 100) > 20) astray++; } far[v] = Mathf.Max(far[v], (v.At - was[v]).magnitude); } } Time.timeScale = 1;
            int ways = l.Count(v => v.Patrol != null), go = l.Count(v => v.Patrol != null && far[v] > 5), stray = l.Count(v => v.Patrol == null && far[v] > 1), off = l.Count(v => !_g.Scene.Ground(v.At).HasValue); Note(string.Join(", ", l.Select(v => $"{v.Data.Name} {far[v]:0}"))); Expect(go > ways / 2 && stray == 0 && off == 0 && astray < steps / 50 + 1 && glides < steps / 50 + 1, $"{glides} steps gliding, {go} of {ways} walk their ways, {stray} without one have moved, {off} off the ground, {astray} of {steps} steps sideways"); yield return Shot("ways");
        }
        /// Monsters with a script of their own: it runs when their fight is won. Those that stand for nobody have no fight: touching them runs it at once.
        IEnumerator Scripted()
        {
            var l = _g.Scene.Monsters.Where(v => v.Script.Length > 0).ToList(); Note($"{l.Count} monsters with a script: {string.Join(", ", l.Select(v => v.Data.Name + " " + v.Script))}"); string Bag() => string.Join(",", _g.State.Items.OrderBy(i => i.Key, StringComparer.Ordinal).Select(i => i.Key + "x" + i.Value)); foreach (SceneMonsterView m in l)
            {
                if (m == null || m.Actor == null) { _g.Scene.SetMonster(m.Data.Name, true); yield return Wait(2); } Alone(m); Vector3? q = Room(m.At, 90) ?? Room(m.At, 60); if (q == null) { Note("no room at " + m.Data.Name); continue; } Put(q.Value, m.At - q.Value); string had = Bag(); int calls = _g.Scripts.Calls; _g.Safe = 0; _g.Locked = false; bool fights = m.Data.Values.Length > 0; Walk(m.At - q.Value); yield return Till(() => _g.Battle != null || !fights && _g.Scripts.Calls > calls, 6); _g.AutoMove = null; if (!fights) { bool over = false; yield return Settle(12, x => over = x); while (_g.Loading) yield return null; Expect(_g.Battle == null && over && _g.Scripts.Calls > calls, $"{m.Data.Name} {m.Script}: no fight, {_g.Scripts.Calls - calls} calls"); if (_g.Scene == null || !_g.Scene.Monsters.Contains(m)) { Note("it leads into another place"); yield break; } continue; } if (_g.Battle == null) { Debug.LogError("wrong: " + m.Data.Name + ": no fight"); continue; } yield return Beat(); bool ok = false; yield return Settle(12, x => ok = x); string now = Bag(); Expect(ok && !m.Visible && _g.Scripts.Calls > calls, $"{m.Data.Name} {m.Script}: visible {m.Visible}, {_g.Scripts.Calls - calls} calls, {(had == now ? "nothing new" : "things changed")}, says {_g.Ui.ToastText.Replace((char)10, (char)47)}"); yield return Shot("key_" + m.Data.Name);
            }
        }
        /// Nobody glides: whoever moves in the field moves the legs, after the leader, on the way back and when a story sends it somewhere. A frog leaves the ground.
        IEnumerator Strides()
        {
            _g.Cheats.Peace = true; var done = new HashSet<string>(); foreach (SceneMonsterView m in _g.Scene.Monsters.Where(v => v.Actor != null).ToList())
            {
                if (!done.Add(m.Data.Resource)) continue; _g.Safe = 1000; _g.Scene.Wild.Reset(m); /* near enough to be noticed */ Vector3? q = Room(m.At, Mathf.Clamp(m.Notice * 0.8f, 70, 170)); if (q == null) { done.Remove(m.Data.Resource); continue; } string name = $"{_g.Party.Tables.Find("Monster", m.Data.Values.Length > 0 ? (int)m.Data.Values[0] : 0)?.S("MA_NAME")} ({m.Data.Resource})"; Alone(m); yield return Wait(2); float still = 0, l0 = m.Actor.Lift(); for (float t = 0; t < 1; t += Time.deltaTime) { still = Mathf.Max(still, Mathf.Abs(m.Actor.Lift() - l0)); yield return null; }
                IEnumerator Watch(string way, Func<bool> on, Action<string> told) { int steps = 0, glides = 0; float low = float.MaxValue, high = float.MinValue; string clip = ""; Vector3 was = m.At; for (float t = 0; t < 3 && on(); t += Time.deltaTime) { yield return null; Vector3 d = m.At - was; was = m.At; d.y = 0; if (d.magnitude < 0.05f) continue; steps++; if (!m.Actor.Strides) glides++; clip = m.Actor.Action; if (t > 0.3f) { float h = m.Actor.Lift(); low = Mathf.Min(low, h); high = Mathf.Max(high, h); } } /* the last step ends in standing */ bool frog = m.Data.Resource == "401" || m.Data.Resource == "501" || m.Data.Resource == "502" || m.Data.Resource == "503"; Expect(steps > 5 && glides <= 1 && (!frog || high - low > 10), $"{name} {way}: {steps} steps, {glides} of them gliding, {clip}, lifts {high - low:0.0}"); told($"{way} {high - low:0.0}"); }
                string all = ""; bool shown = false; IEnumerator Film() { yield return new WaitForSeconds(0.45f); if (!shown) { shown = true; for (int i = 0; i < 3; i++) { yield return Shot($"stride_{m.Data.Resource}_{i}"); yield return new WaitForSeconds(0.1f); } } }
                m.Actor.MoveTo(Vector3.Lerp(m.At, q.Value, 0.8f), false); yield return Watch("sent", () => m.Actor.Moving, s => all += s + ", "); Alone(m); Put(q.Value, m.At - q.Value); _g.Safe = 0; yield return Till(() => m.Going, 2); if (!m.Going) Note($"  {name} at {m.At} does not hunt: notices at {m.Notice:0}, leader {(_g.Player.transform.position - m.At).magnitude:0} away and {_g.Player.transform.position.y - m.At.y:0} above, round {_g.Player.Radius:0}, wall {_g.Scene.Wall.Blocks(m.At + Vector3.up * m.Actor.Height / 2, _g.Player.transform.position + Vector3.up * _g.Player.Height / 2)}, held {_g.Locked}, story {_g.Scripts.Busy}, safe {_g.Safe:0}, mode {m.Mode}, visible {m.Visible}, script {m.Script}"); if (Arg("-film") != null) StartCoroutine(Film()); yield return Watch("after the leader", () => m.Chasing && m.Going, s => all += s + ", "); _g.Safe = 1000; yield return Till(() => m.Mode == Chase.Back, 1); yield return Watch("on the way back", () => m.Mode == Chase.Back, s => all += s); Note($"  {name}: still {still:0.0}, {all}");
            }
            _g.Cheats.Peace = false; foreach (SceneMonsterView v in _g.Scene.Monsters) if (v.Actor != null) _g.Scene.Wild.Reset(v);
        }
        /// -ambush M02/1 [-parts dance,chase,backs,ways,strides,keys] [-skip 3] [-times 8] [-progress 10602]
        IEnumerator AmbushTest()
        {
            yield return Ready(Arg("-ambush"), int.Parse(Arg("-progress") ?? "10602"), int.Parse(Arg("-level") ?? "8")); _g.Locked = false; yield return Wait(5); string parts = Arg("-parts") ?? "dance"; if (parts.Contains("dance"))
            {
                int many = int.Parse(Arg("-times") ?? "8"), n = 0; var got = new int[4]; foreach (SceneMonsterView m in _g.Scene.Monsters.Where(v => v.Visible && v.Actor != null && v.Script.Length == 0).Skip(int.Parse(Arg("-skip") ?? "0")).ToList())
                {
                    if (n >= many) break; Vector3? q = Room(m.Actor.transform.position, 170); if (q == null) continue; n++; int who = 0; yield return Dance(m, q.Value, x => who = x); got[who + 1]++; Note($"{m.Data.Name}: speed {m.Speed:0}, round {m.Actor.Radius:0}, first {who}"); if (_g.Battle != null) yield return Beat(); _g.Safe = 1000; _g.Scene.SetMonster(m.Data.Name, false);
                }
                Expect(got[2] > 0, $"the back of a monster can be reached: {got[2]} of {n} from behind, {got[1]} face to face, {got[3]} caught, {got[0]} without a fight");
            }
            var fit = _g.Scene.Monsters.Where(v => v.Actor != null && v.Script.Length == 0 && v.Data.Values.Length > 0 && v.Speed >= 100 && v.Notice >= 160 && Room(v.At, 170) != null).ToList(); if (parts.Contains("ways")) yield return Ways(); if (parts.Contains("strides")) yield return Strides(); if (parts.Contains("keys")) yield return Scripted(); if (parts.Contains("chase") || parts.Contains("backs")) { Note($"{fit.Count} monsters with room"); if (fit.Count < 4) Debug.LogError("too few monsters with room"); else { if (parts.Contains("chase")) yield return Chases(fit); if (parts.Contains("backs")) yield return Backs(fit); } }
            Finish();
        }
    }
}
