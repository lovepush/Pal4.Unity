// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tests of arriving at a place, of coming back to it, of a story that is left out before a fight, and of the direction in which people strike.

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
        /// -returns Q02/Q02 [-progress n] -parts arrive -doors func1001,func1002 | chest [-from Q02/N02] | dark -entry func2002 [-pace 10] | map | aim
        IEnumerator ReturnsTest()
        {
            string home = Arg("-returns"); int progress = int.Parse(Arg("-progress") ?? "10602"); yield return Ready(home, progress); string[] parts = (Arg("-parts") ?? "arrive").Split(',');
            if (parts.Contains("arrive")) yield return Arrivals(); if (parts.Contains("chest")) yield return Emptied(home, Arg("-from") ?? "Q02/N02", progress); if (parts.Contains("dark")) yield return LeftOut(); if (parts.Contains("map")) yield return MapInTheDark(); if (parts.Contains("aim")) yield return AimAgain(); Finish();
        }
        /// Goes through doors with the scripts of the game: the first picture has the leader from behind.
        IEnumerator Arrivals()
        {
            foreach (string f in (Arg("-doors") ?? "func1001,func1002").Split(','))
            {
                string was = _g.Scene.World + "/" + _g.Scene.Variant; _g.Rig.Yaw = 33; if (!_g.Scripts.Push(_g.Scene.World, f)) { Debug.LogError("no " + f); continue; } float end = Time.realtimeSinceStartup + 25, worst = 0; bool seen = false; yield return null; while (Time.realtimeSinceStartup < end && (_g.Loading || _g.Scripts.Busy)) { if (_g.Ui.MenuOpen) _g.Ui.Confirm(); if (_g.Ui.DialogOpen) { seen = true; _g.Ui.CloseTalk(); } yield return null; }
                for (int i = 0; i < 4; i++) { yield return null; worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(_g.Rig.Yaw, _g.Player.Yaw))); } if (seen) { yield return new WaitForSecondsRealtime(0.8f); worst = Mathf.Abs(Mathf.DeltaAngle(_g.Rig.Yaw, _g.Player.Yaw)); } Vector3 look = _g.Rig.transform.forward; float apart = Mathf.Abs(Mathf.DeltaAngle(Space.YawOf(look), _g.Player.Yaw)); Expect(_g.Rig.Scripted || _g.Rig.Kept || worst < 1 && apart < 2, $"{f}: {was} -> {_g.Scene.World}/{_g.Scene.Variant}, leader {_g.Player.Yaw:0}, view {_g.Rig.Yaw:0}, apart {worst:0.0} {apart:0.0}, a story {seen}, collides {_g.Rig.Collide}, kept {_g.Rig.Kept}"); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("door_" + f); if (_g.Rig.Fitted) { float low = _g.Rig.Pitch; _g.PlaceLeader(_g.Player.transform.position + _g.Player.transform.forward * 220); yield return new WaitForSecondsRealtime(2.5f); Expect(!_g.Rig.Fitted, $"the view is as usual a few steps on: {low:0} -> {_g.Rig.Pitch:0}"); yield return Shot("on_" + f); }
            }
            if (Arg("-doors") == "all") yield break; /* a loaded game is an arrival as well */ _g.Player.Face(77); _g.SaveGame(1); yield return Wait(3); _g.ToTitle(); yield return Wait(3); _g.LoadGame(1); yield return null; while (_g.Loading) yield return null; bool ok = false; yield return Settle(6, b => ok = b); yield return Wait(3); Expect(Mathf.Abs(Mathf.DeltaAngle(_g.Rig.Yaw, _g.Player.Yaw)) < 1 && Mathf.Abs(Mathf.DeltaAngle(77, _g.Player.Yaw)) < 1, $"a loaded game: leader {_g.Player.Yaw:0}, view {_g.Rig.Yaw:0}"); yield return Shot("loaded");
        }
        /// Empties every chest and takes everything that lies about, goes away and comes back.
        IEnumerator Emptied(string home, string from, int progress)
        {
            string[] at = home.Split('/'), away = from.Split('/'); IEnumerator Before(SceneObjectView o, string n) { if (Stand(_g.Scene, o.Position, out Vector3 stand)) { _g.PlaceLeader(stand); _g.Player.Face(Space.YawOf(o.Position - stand)); _g.Rig.Follow(); _g.Rig.Yaw = Space.YawOf(o.Position - stand) + 25; _g.Rig.Pitch = 24; _g.Rig.Distance = 200; } yield return Wait(12); yield return Shot(n + "_" + o.Data.Name); }
            var used = new List<string>(); int k = 0; foreach (SceneObjectView o in _g.Scene.Objects.Where(o => (o.Machine != null && o.Machine.Chest || o.Data.Type == 7) && Main.Usable(o)).OrderBy(o => o.Machine == null).ToList())
            {
                bool chest = o.Machine != null; if (chest || k < 1) yield return Before(o, "full"); if (o.Data.Type == 7) { _g.Pickup(o); k++; } else _g.Touched(o); bool ok = false; yield return Settle(9, b => ok = b); for (float t = 0; chest && o.Machine.Running && t < 8; t += Time.deltaTime) yield return null; used.Add(o.Data.Name); if (chest) { Actor a = o.Object.GetComponentInChildren<Actor>(true); Expect(a != null && a.Held, $"{o.Data.Name} of {o.Data.Model} stands open: {a?.Action}"); yield return Shot("open_" + o.Data.Name); }
            }
            for (int round = 0; round < 2; round++)
            {
                yield return Fresh(away[0], away[1], progress); if (round == 1) { _g.SaveGame(1); yield return Wait(3); _g.ToTitle(); yield return Wait(3); _g.LoadGame(1); yield return null; while (_g.Loading) yield return null; } yield return Fresh(at[0], at[1], progress);
                foreach (string n in used) { SceneObjectView o = _g.Scene.Object(n); if (o == null) { Debug.LogError(n + " is missing"); continue; } if (o.Machine == null) { Expect(!o.Visible && !Main.Usable(o), n + " is gone"); continue; } Actor a = o.Object.GetComponentInChildren<Actor>(true); Expect(!Main.Usable(o) && a != null && a.Held, $"{n} is still open: uses {o.Uses}, {a?.Action}, held {a?.Held}"); if (round == 0) yield return Before(o, "back"); }
            }
        }
        /// Holds the key through a story that makes the picture dark and starts a fight (or lets it run at a high speed), and looks whether the fight can be seen.
        IEnumerator LeftOut()
        {
            string f = Arg("-entry") ?? "func2002", pace = Arg("-pace"); if (!_g.Scripts.Push(_g.Scene.World, f)) { Debug.LogError("no script " + f); yield break; } float t0 = Time.realtimeSinceStartup, most = 0; if (pace != null) { Options.AutoStory = true; Options.StorySpeed = float.Parse(pace); Expect(Options.StorySpeed == float.Parse(pace), "the speed is kept: " + Options.StorySpeed); }
            bool shot = false; while (_g.Battle == null && _g.Scripts.Busy && Time.realtimeSinceStartup - t0 < 100) { most = Mathf.Max(most, Time.timeScale); if (pace == null && !_g.Story.Skipping) _g.Story.Finger = Time.realtimeSinceStartup - t0 > 1; if (_g.Ui.MenuOpen) _g.Ui.Confirm(); if (pace != null && !shot && _g.Ui.DialogOpen) { shot = true; yield return Shot("speed"); } yield return null; }
            /* the finger stays down for a while, as it does with people */ Note($"  {f}: a fight after {Time.realtimeSinceStartup - t0:0.0} s, {_g.Story.Turned} lines, {_g.Story.Skips} skips, pace {most}"); if (pace != null) Expect(most == float.Parse(pace), "pace " + most); BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); _g.Story.Finger = null; Options.AutoStory = false; Options.StorySpeed = 1; yield break; }
            t0 = Time.realtimeSinceStartup; while (_g.Battle == b && !b.Ready && Time.realtimeSinceStartup - t0 < 40) yield return null; yield return new WaitForSecondsRealtime(1.5f); _g.Story.Finger = null; Expect(b.Ready && _g.Ui.FadeAlpha < 0.02f && !_g.Ui.Covered && !_g.Ui.Standing && Time.timeScale == 1, $"the fight can be seen: ready {b.Ready}, dark {_g.Ui.FadeAlpha:0.00}, covered {_g.Ui.Covered}, old picture {_g.Ui.Standing}, pace {Time.timeScale}"); yield return Shot("fight");
            Options.AutoStory = false; Options.StorySpeed = 1; if (!b.Auto) b.ToggleAuto(); Time.timeScale = 6; t0 = Time.realtimeSinceStartup; while (_g.Battle != null && Time.realtimeSinceStartup - t0 < 60) { foreach (Fighter e in b.Rules.Enemies) if (e.Hp > 1) e.Hp = 1; foreach (Fighter p in b.Rules.Party) p.Hp = p.MaxHp; if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; Expect(_g.Battle == null, "the fight is over"); int skips = _g.Story.Skips; t0 = Time.realtimeSinceStartup; while (_g.Scripts.Busy && Time.realtimeSinceStartup - t0 < 60) { if (!_g.Story.Skipping) _g.Story.Finger = _g.Story.Skips == skips ? true : !(_g.Story.Finger ?? false); if (_g.Ui.MenuOpen) _g.Ui.Confirm(); if (_g.Windows.Count > 0) Dismiss(); yield return null; } _g.Story.Finger = null; yield return new WaitForSecondsRealtime(2.5f); Expect(!_g.Scripts.Busy && _g.Ui.FadeAlpha < 0.02f && !_g.Ui.Covered, $"afterwards the place can be seen: busy {_g.Scripts.Busy} {_g.Scripts.Where}, dark {_g.Ui.FadeAlpha:0.00}"); yield return Shot("afterwards");
        }
        IEnumerator MapInTheDark()
        {
            foreach (bool dark in new[] { true, false }) { if (dark) _g.Ui.Fade(Color.black, true, 0.05f); yield return new WaitForSecondsRealtime(0.3f); WorldMapWindow w = _g.WorldMap(null); yield return Wait(5); Expect(_g.Ui.Lifted(w.transform) == dark, $"the big map lies {(dark ? "before the dark" : "at its usual place")}"); yield return Shot("map_" + (dark ? "dark" : "light")); w.Close(); yield return Wait(3); if (dark) { Expect(_g.Ui.Dims, "dark"); yield return new WaitForSecondsRealtime(2.5f); Expect(!_g.Ui.Dims && _g.Ui.FadeAlpha < 0.02f, "nobody walks in the dark"); } }
        }
        /// Everybody strikes one enemy after the other in every way from the own place.
        IEnumerator AimAgain()
        {
            var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; for (int i = 0; i < 3; i++) s.Monsters.Add(2505); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; } float end = Time.time + 30; while (b.Waiting != "command" && Time.time < end) yield return null; foreach (Fighter f in b.Rules.All) f.Gauge = 0;
            void Give(Fighter who, int id) { var r = _g.Party.Tables.Find("Stunt", id); int need = r.I("NEED_PROP_ID"); if (need != 0) b.Rules.Bag.Add(need, 1); if (r.I("CONSUMED_MONEY") > b.Rules.Bag.Money) b.Rules.Bag.Money += r.I("CONSUMED_MONEY"); for (int i = 1; i <= 5; i++) if (r.I("SCP_ID_" + i) != 0) b.Rules.Bag.Add(r.I("SCP_ID_" + i), r.I($"SCP_ID_{i}_NUMBER") * 3); }
            void Well() { foreach (Fighter f in b.Rules.All) if (f.Hp > 0) { f.Hp = f.IsPlayer ? f.MaxHp : 90000; f.Rage = 100; f.Mp = f.MaxMp; } } IEnumerator Do(Fighter me, string what, Fighter on, Action<Battle> act) { string did = ""; Well(); b.Aims.Clear(); yield return b.Try(r => { r.BeginTurn(me); act(r); did = string.Join(",", r.Events.Select(e => e.Kind)); }, null); string first = b.Aims.FirstOrDefault(x => x.StartsWith(me.Name + "->" + on.Name)); float off = first == null ? -1 : float.Parse(first.Substring(first.LastIndexOf(' ') + 1), System.Globalization.CultureInfo.InvariantCulture); Expect(first != null && off < 1.5f, $"{what} of {me.Name} at {b.Rules.Enemies.IndexOf(on) + 1}: {string.Join(" | ", b.Aims)}{(first == null ? did : "")}"); yield return new WaitForSeconds(0.4f); }
            foreach (int p in (Arg("-who") ?? "0,1,2,3").Split(',').Select(int.Parse).Where(x => x < 3))
            {
                Fighter me = b.Rules.Party.First(x => x.Id == 1001 + p); float ahead = b.BodyOf(me).Yaw; List<Fighter> foes = b.Rules.Enemies.ToList(); var stunts = _g.Party.Tables.Index("Stunt").Keys.Where(id => id > 5500 + p * 6 && id <= 5506 + p * 6 && _g.Party.Tables.Find("Stunt", id).I("TARGET") == 2).Take(2).ToList(); int spell = _g.Party.Tables.Index("Magic").Keys.FirstOrDefault(id => _g.Party.Tables.Find("Magic", id).I("TARGET") == 2);
                foreach (int i in new[] { 0, 2, 1 }) { Fighter on = foes[i]; yield return Do(me, "a blow", on, r => r.Attack(me, on)); } foreach (int id in stunts) foreach (int i in new[] { 0, 2, 1 }) { Fighter on = foes[i]; me.Stunts.Add(id); Give(me, id); yield return Do(me, "stunt " + id, on, r => r.Cast(me, _g.Party.Tables.Find("Stunt", id), false, on)); } if (spell > 0) foreach (int i in new[] { 2, 0 }) { Fighter on = foes[i]; yield return Do(me, "spell " + spell, on, r => r.Cast(me, _g.Party.Tables.Find("Magic", spell), true, on)); }
                Expect(Mathf.Abs(Mathf.DeltaAngle(b.BodyOf(me).Yaw, ahead)) < 1, $"{me.Name} looks ahead again: {b.BodyOf(me).Yaw:0}, {ahead:0}");
            }
            if (!(Arg("-who") ?? "3").Contains("3")) yield break; foreach (Fighter foe in b.Rules.Enemies.Take(1)) foreach (Fighter on in b.Rules.Party) yield return Do(foe, "a blow", on, r => r.Attack(foe, on));
            /* as it was told: the first falls to the arrows, the second is next */ Fighter archer = b.Rules.Party.First(x => x.Id == 1001), one = b.Rules.Enemies[0], two = b.Rules.Enemies[1]; int arrows = 5501; archer.Stunts.Add(arrows); Give(archer, arrows); var what = _g.Party.Tables.Find("Stunt", arrows); int need = what.I("NEED_PROP_ID"); Note($"  arrows {what.S("NAME")}: rage {what.I("CONSUMED_RAGE")}, kind {what.I("AI_CMD_TYPE")}, money {what.I("CONSUMED_MONEY")}, needs {need}, after {what.I("SKILL_DEPENDED")}, may {b.Rules.CanUseSkill(archer, what, false)}, forbidden {archer.Forbidden.Contains(arrows)}"); foreach (Fighter on in new[] { one, two }) { archer.Rage = 100; if (on == one) one.Hp = 1; b.Aims.Clear(); int n = 0; string tag = on == one ? "first" : "second"; yield return b.Try(r => { r.BeginTurn(archer); r.Cast(archer, _g.Party.Tables.Find("Stunt", arrows), false, on); }, () => n++ < 3 ? Shot("arrows_" + tag) : null); Expect(b.Aims.Count > 0 && b.Aims.All(x => float.Parse(x.Substring(x.LastIndexOf(' ') + 1), System.Globalization.CultureInfo.InvariantCulture) < 1.5f), $"arrows at the {tag}: {string.Join(" | ", b.Aims)}, fallen {one.Dead}"); }
        }
    }
}
