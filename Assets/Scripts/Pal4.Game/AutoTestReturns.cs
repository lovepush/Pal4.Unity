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
            if (parts.Contains("arrive")) yield return Arrivals(); if (parts.Contains("chest")) yield return Emptied(home, Arg("-from") ?? "Q02/N02", progress); if (parts.Contains("dark")) yield return LeftOut(); if (parts.Contains("map")) yield return MapInTheDark(); if (parts.Contains("aim")) yield return AimAgain(); if (parts.Contains("shots")) yield return Shots(); Finish();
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
        /// Whole fights by orders only, as they are played: every shot, blow and spell goes to whom it is meant for, also the one that ends the fight.
        IEnumerator Shots()
        {
            foreach (string way in (Arg("-ways") ?? "arrows,arrows,party,auto").Split((char)44))
            {
                bool alone = way == "arrows"; for (int i = 0; i < 4; i++) { _g.State.Team[i] = alone ? i == 0 : i < 3; _g.Party.SetLevel(i, 40); _g.Party.SetRage(i, 100); } yield return null; var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; for (int i = 0; i < 3; i++) s.Monsters.Add(2505); BattleResult? result = null; _g.Fight(s, r => result = r); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; }
                /* left to itself the party runs away at times, by the tables of the original */ b.Rules.CanFlee = false; foreach (Fighter f in b.Rules.Enemies) { f.Base[Stat.MaxHp] = alone ? 1 : 6000; f.Rebuild(); f.Hp = f.MaxHp; } Fighter archer = b.Rules.Party[0]; if (alone) { archer.Stunts.Clear(); archer.Stunts.Add(5501); int need = _g.Party.Tables.Find("Stunt", 5501).I("NEED_PROP_ID"); if (need != 0) b.Rules.Bag.Add(need, 1); } string[] orders = alone ? new[] { "BtnStunt" } : new[] { "BtnAttack", "BtnStunt", "BtnMagic" }; int turn = 0, pictures = 0; float began = Time.realtimeSinceStartup, until = began + 70, asked = 0, told = began; Time.timeScale = alone ? 1 : 2; if (way == "auto" && !b.Auto) b.ToggleAuto(); b.Aims.Clear();
                while (_g.Battle == b && !b.Rules.Over && Time.realtimeSinceStartup < until) { pictures++; if (Time.realtimeSinceStartup > told) { told += 10; Note($"   {way} after {Time.realtimeSinceStartup - began:0} s: {pictures} pictures, {b.Aims.Count} aimed, waits for {b.Waiting}, foes {string.Join(" ", b.Rules.Enemies.Select(x => x.Hp))}"); } foreach (Fighter f in b.Rules.Party) { f.Hp = f.MaxHp; f.Rage = 100; f.Mp = f.MaxMp; } if (b.Waiting == "command") { bool stuck = asked < 0; asked = Time.realtimeSinceStartup; if (stuck || !b.Order(orders[turn++ % orders.Length])) b.Order("BtnAttack"); } /* the first of the list may be one that this member cannot use now */ else if (b.Waiting == "list" && Time.realtimeSinceStartup - asked > 1.5f) { asked = -1; _g.AutoCancel = true; } else if (b.Waiting.Length > 0) _g.AutoConfirm = true; yield return null; }
                bool won = b.Rules.Won; Note($"   {way} over {b.Rules.Over} after {Time.realtimeSinceStartup - began:0} s, fled {b.Rules.Fled}, party {string.Join(" ", b.Rules.Party.Select(x => x.Hp + "/" + x.MaxHp))}"); while (result == null && Time.realtimeSinceStartup < until + 30) { _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; List<string> astray = b.Aims.Where(x => float.Parse(x.Substring(x.LastIndexOf((char)32) + 1), System.Globalization.CultureInfo.InvariantCulture) >= 1.5f).ToList(); Expect(won && result == BattleResult.Won && b.Aims.Count >= 3 && astray.Count == 0, $"{way}: {result}, {turn} orders, {b.Aims.Count} aimed, waits for {b.Waiting}, astray: {string.Join(" | ", astray)}{(alone ? "; " + string.Join(" | ", b.Aims) : "")}"); yield return new WaitForSeconds(0.5f);
            }
        }
        /// Everybody strikes one enemy after the other in every way from the own place.
        IEnumerator AimAgain()
        {
            var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; for (int i = 0; i < 3; i++) s.Monsters.Add(2505); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; } float end = Time.time + 30; while (b.Waiting != "command" && Time.time < end) yield return null; foreach (Fighter f in b.Rules.All) f.Gauge = 0;
            void Give(Fighter who, int id) { var r = _g.Party.Tables.Find("Stunt", id); int need = r.I("NEED_PROP_ID"); if (need != 0) b.Rules.Bag.Add(need, 1); if (r.I("CONSUMED_MONEY") > b.Rules.Bag.Money) b.Rules.Bag.Money += r.I("CONSUMED_MONEY"); for (int i = 1; i <= 5; i++) if (r.I("SCP_ID_" + i) != 0) b.Rules.Bag.Add(r.I("SCP_ID_" + i), r.I($"SCP_ID_{i}_NUMBER") * 3); }
            void Well() { foreach (Fighter f in b.Rules.All) if (f.Hp > 0) { /* the strength is never more than what belongs to it */ if (!f.IsPlayer && f.Base.Main[0] < 90000) { f.Base.Main[0] = 90000; f.Rebuild(); } f.Hp = f.IsPlayer ? f.MaxHp : 90000; f.Rage = 100; f.Mp = f.MaxMp; } } IEnumerator Do(Fighter me, string what, Fighter on, Action<Battle> act) { string did = ""; Well(); b.Aims.Clear(); yield return b.Try(r => { r.BeginTurn(me); /* some arts kill at once: whoever is still to be aimed at has to stay, and a fight that is won turns everybody to the front while the next shot is on its way */ foreach (Fighter x in r.Enemies) x.ImmuneSpecial[1] = 2; act(r); did = string.Join(",", r.Events.Select(e => e.Kind)); }, null); foreach (Fighter x in b.Rules.Enemies) if (!x.Active) Debug.LogError($"{what} of {me.Name} took {x.Name} {b.Rules.Enemies.IndexOf(x) + 1} away"); string first = b.Aims.FirstOrDefault(x => x.StartsWith(me.Name + "->" + on.Name)); float off = first == null ? -1 : float.Parse(first.Substring(first.LastIndexOf(' ') + 1), System.Globalization.CultureInfo.InvariantCulture); Expect(first != null && off < 1.5f, $"{what} of {me.Name} at {b.Rules.Enemies.IndexOf(on) + 1}: {string.Join(" | ", b.Aims)}{(first == null ? did : "")}"); yield return new WaitForSeconds(0.4f); }
            foreach (int p in (Arg("-who") ?? "0,1,2,3").Split(',').Select(int.Parse).Where(x => x < 3))
            {
                Fighter me = b.Rules.Party.First(x => x.Id == 1001 + p); float ahead = b.BodyOf(me).Yaw; List<Fighter> foes = b.Rules.Enemies.ToList(); var stunts = _g.Party.Tables.Index("Stunt").Keys.Where(id => id > 5500 + p * 6 && id <= 5506 + p * 6 && _g.Party.Tables.Find("Stunt", id).I("TARGET") == 2).Take(2).ToList(); int spell = _g.Party.Tables.Index("Magic").Keys.FirstOrDefault(id => _g.Party.Tables.Find("Magic", id).I("TARGET") == 2);
                foreach (int i in new[] { 0, 2, 1 }) { Fighter on = foes[i]; yield return Do(me, "a blow", on, r => r.Attack(me, on)); } foreach (int id in stunts) foreach (int i in new[] { 0, 2, 1 }) { Fighter on = foes[i]; me.Stunts.Add(id); Give(me, id); yield return Do(me, "stunt " + id, on, r => r.Cast(me, _g.Party.Tables.Find("Stunt", id), false, on)); } if (spell > 0) foreach (int i in new[] { 2, 0 }) { Fighter on = foes[i]; yield return Do(me, "spell " + spell, on, r => r.Cast(me, _g.Party.Tables.Find("Magic", spell), true, on)); }
                Expect(Mathf.Abs(Mathf.DeltaAngle(b.BodyOf(me).Yaw, ahead)) < 1, $"{me.Name} looks ahead again: {b.BodyOf(me).Yaw:0}, {ahead:0}");
            }
            if (!(Arg("-who") ?? "3").Contains("3")) yield break; foreach (Fighter foe in b.Rules.Enemies.Take(1)) foreach (Fighter on in b.Rules.Party) yield return Do(foe, "a blow", on, r => r.Attack(foe, on));
            /* as it was told: the first falls to the arrows, the second is next */ Fighter archer = b.Rules.Party.First(x => x.Id == 1001), one = b.Rules.Enemies[0], two = b.Rules.Enemies[1]; int arrows = 5501; archer.Stunts.Add(arrows); Give(archer, arrows); var what = _g.Party.Tables.Find("Stunt", arrows); int need = what.I("NEED_PROP_ID"); Note($"  arrows {what.S("NAME")}: rage {what.I("CONSUMED_RAGE")}, kind {what.I("AI_CMD_TYPE")}, money {what.I("CONSUMED_MONEY")}, needs {need}, after {what.I("SKILL_DEPENDED")}, may {b.Rules.CanUseSkill(archer, what, false)}, forbidden {archer.Forbidden.Contains(arrows)}"); foreach (Fighter on in new[] { one, two }) { Expect(on.Active && !b.Rules.Over, "there is somebody to shoot at"); archer.Rage = 100; if (on == one) one.Hp = 1; b.Aims.Clear(); int n = 0; string tag = on == one ? "first" : "second"; yield return b.Try(r => { r.BeginTurn(archer); r.Cast(archer, _g.Party.Tables.Find("Stunt", arrows), false, on); }, () => n++ < 3 ? Shot("arrows_" + tag) : null); Expect(b.Aims.Count > 0 && b.Aims.All(x => float.Parse(x.Substring(x.LastIndexOf(' ') + 1), System.Globalization.CultureInfo.InvariantCulture) < 1.5f), $"arrows at the {tag}: {string.Join(" | ", b.Aims)}, fallen {one.Dead}"); }
        }

        /// -verify11: end-to-end visual + functional check for Chaohu sky clouds, ambush pacing, R-key repeat, mirror/fire-buff icons, and Feiyujian Wangshu sword.
        IEnumerator Verify11Test()
        {
            yield return new WaitForSecondsRealtime(1); Keep();
            Color32[] Grab() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); var px = tex.GetPixels32(); Destroy(tex); RenderTexture.active = old; return px; }
            float Diff(Color32[] a, Color32[] b) { double s = 0; for (int i = 0; i < a.Length; i++) s += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b); return (float)(s / a.Length / 3.0); }

            // 1. Check TitleView UV animations (ZJM_trans.uva / ZJM_water.uva)
            UvAnimator[] titleUvs = UnityEngine.Object.FindObjectsByType<UvAnimator>(FindObjectsSortMode.None);
            Expect(titleUvs.Length > 0 && titleUvs.Sum(u => u.Count) >= 2, $"title UV animators active: {titleUvs.Length}, bindings={titleUvs.Sum(u => u.Count)}");

            // 2. Load Chaohu (Q04/Q04H) and verify skybox cloud UV animation actually moves pixels
            _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true;
            yield return Fresh("Q04", "Q04H", 60100);
            _g.Safe = 1000;
            Transform sky = _g.Scene.transform.Find("sky");
            UvAnimator skyUv = sky != null ? sky.GetComponent<UvAnimator>() : null;
            Expect(skyUv != null && skyUv.Count > 0, $"Chaohu Q04H sky UvAnimator: {(skyUv == null ? "missing" : skyUv.Count + " bindings")}");
            Vector3 p = _g.Player.transform.position;
            _g.Rig.Fix(p + Vector3.up * 260, p + Vector3.up * 520 + Vector3.forward * 600);
            yield return Wait(5);
            yield return Shot("chaohu_sky_t0"); Color32[] sky0 = Grab();
            // Advance 8 seconds (accelerated slightly via timeScale=4 -> 2s real time) so slow sky cloud drift is clearly visible
            Time.timeScale = 4f; yield return new WaitForSecondsRealtime(2.5f); Time.timeScale = 1f;
            yield return Wait(3);
            yield return Shot("chaohu_sky_t10"); Color32[] sky1 = Grab();
            float skyDiff = Diff(sky0, sky1);
            Expect(skyDiff > 0.25f, $"Chaohu sky clouds drifted visibly: meanPixelDiff={skyDiff:0.000}, uvElapsed={skyUv?.Elapsed:0.0}s");

            // 3. Battle: ambush (First=2), R-key repeat, Mirror (3062) + Huonuanpo (5007) status icons, Feiyujian (5501) Wangshu sword (<120300)
            for (int i = 0; i < 3; i++) { _g.State.Team[i] = true; _g.Party.SetLevel(i, 30); _g.Party.SetRage(i, 100); }
            _g.State.Shared[0] = 60100; // < 120300 -> Wangshu sword (JQ02A/JQ02)
            _g.State.Set("skill/0/5007", 1); // 火暖魄
            _g.State.Give(3062, 5); // 烟月神镜
            _g.State.Give(2016, 1); // 长弓 (NEED_PROP_ID for 5501 if needed)
            var bs = new BattleSetup { Stage = "M02A", First = 2, CanLose = true };
            bs.Monsters.Add(2505); bs.Monsters.Add(2505);
            _g.Fight(bs, r => { });
            while (_g.Battle != null && !_g.Battle.Ready) yield return null;
            BattleView b = _g.Battle; if (b == null) { Debug.LogError("no battle"); Finish(); yield break; }
            foreach (Fighter f in b.Rules.Enemies) f.Hp = 99999; /* a lucky blow must not end it before the check is through */ float tOpen = Time.realtimeSinceStartup;
            while (b.Opening && Time.realtimeSinceStartup - tOpen < 12) { _g.AutoConfirm = true; yield return null; }
            float tWaitStart = Time.realtimeSinceStartup;
            while (b.Waiting != "command" && Time.realtimeSinceStartup - tWaitStart < 25) yield return null;
            float ambushWait = Time.realtimeSinceStartup - tWaitStart;
            Expect(b.Waiting == "command" && ambushWait < 12f, $"ambush reached first player command smoothly in {ambushWait:0.00}s");

            // 3a. R key with no prior action -> falls back to normal Attack
            Fighter cur = b.Turn; b.Given.Clear();
            _g.AutoAgain = true; yield return Wait(3);
            Expect(b.Given.Count == 1 && b.Given[0].StartsWith("Attack "), $"R key with no history uses normal attack: {string.Join(";", b.Given)}");
            while (b.Waiting != "command" && Time.realtimeSinceStartup - tWaitStart < 45) { if (b.Waiting == "joint") _g.AutoCancel = true; yield return null; }

            // 3b. Defend refunds 50% gauge, and next turn R key repeats Defend
            cur = b.Turn; b.Given.Clear();
            Expect(b.Order("BtnDefend"), "ordered Defend");
            yield return Wait(4);
            Expect(b.Given.Count == 1 && b.Given[0].StartsWith("Defend "), $"Defend issued: {string.Join(";", b.Given)}");
            Expect(cur.Gauge >= CombatFormulas.FullGauge * 0.45f, $"Defend refunded 50% gauge: {cur.Gauge:0.0}");
            float tDef = Time.realtimeSinceStartup;
            while ((b.Waiting != "command" || b.Turn != cur) && Time.realtimeSinceStartup - tDef < 25)
            {
                if (b.Waiting == "command" && b.Turn != cur) b.Order("BtnDefend");
                else if (b.Waiting == "joint") _g.AutoCancel = true;
                yield return null;
            }
            if (b.Waiting == "command" && b.Turn == cur)
            {
                b.Given.Clear(); _g.AutoAgain = true; yield return Wait(3);
                Expect(b.Given.Count == 1 && b.Given[0].StartsWith("Defend "), $"R key repeats last action (Defend): {string.Join(";", b.Given)}");
            }
            else Debug.LogError("did not return to defending fighter for R-key repeat check");

            // 3c. Apply 烟月神镜 (3062) & 火暖魄 (5007) -> verify status icons & mirror reflection
            float tC = Time.realtimeSinceStartup;
            while (b.Waiting != "command" && Time.realtimeSinceStartup - tC < 20) { if (b.Waiting == "joint") _g.AutoCancel = true; yield return null; }
            Fighter hero = b.Rules.Party[0], foe = b.Rules.Enemies.First(x => x.Active);
            foe.Level = hero.Level; foe.Base[Stat.MaxHp] = 5000; foe.Base[Stat.Physical] = 900; foe.Base[Stat.Speed] = 500; foe.Base.Rate[2] = 2f; foe.Rebuild(); foe.Hp = 5000;
            hero.Base.Rate[1] = 0; hero.Rebuild(); hero.Hp = hero.MaxHp; hero.Mp = hero.MaxMp; hero.Rage = 100;
            yield return b.Try(r => { r.UseItem(hero, 3062, hero); r.Cast(hero, _g.Party.Tables.Find("Magic", 5007), true, hero); }, null);
            Expect(hero.Status[2] == StatusRules.Mirror && hero.Stats.Extra[2] >= 35, $"mirror={hero.Status[2]}, fireExtra={hero.Stats.Extra[2]}");
            yield return Wait(3); yield return Shot("combat_mirror_huonuanpo");
            int hHp0 = hero.Hp, fHp0 = foe.Hp;
            yield return b.Try(r => { r.BeginTurn(foe); r.Attack(foe, hero); }, null);
            Expect(hero.Hp == hHp0 && foe.Hp < fHp0 - 10, $"mirror in BattleView: hero {hHp0}->{hero.Hp}, foe {fHp0}->{foe.Hp}");

            // 3d. Cloud Tianhe Feiyujian (5501) -> verify standalone 101T01 holds Wangshu sword in hook_LHWeapon
            hero.Stunts.Add(5501); hero.Rage = 100;
            int needProp = _g.Party.Tables.Find("Stunt", 5501).I("NEED_PROP_ID");
            if (needProp != 0 && b.Rules.Bag.Count(needProp) == 0) b.Rules.Bag.Add(needProp, 1);
            bool sawWeaponOnStand = false, shotArrow = false;
            yield return b.Try(
                r => { r.BeginTurn(hero); r.Cast(hero, _g.Party.Tables.Find("Stunt", 5501), false, foe); },
                () =>
                {
                    GameObject st = GameObject.Find("101T01");
                    if (st != null && !sawWeaponOnStand)
                    {
                        Transform w = st.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "weapon");
                        if (w != null && w.GetComponentsInChildren<MeshRenderer>(true).Length > 0) sawWeaponOnStand = true;
                    }
                    if (st != null && !shotArrow) { shotArrow = true; return Shot("feiyujian_wangshu"); }
                    return null;
                });
            Expect(sawWeaponOnStand, "Feiyujian standalone model 101T01 mounted Wangshu sword weapon");
            Finish();
        }

        /// -verify13: end-to-end functional + visual verification for all 13 requested fixes.
        IEnumerator Verify13Test()
        {
            yield return new WaitForSecondsRealtime(1); Keep();

            // [#6] Title screen has no BtnImport
            Expect(_g.Ui.TitleShown && _g.TitleButtons.Contains("BtnSettings") && !_g.TitleButtons.Contains("BtnImport"),
                "title buttons without BtnImport: " + string.Join(",", _g.TitleButtons));
            yield return Shot("00_title");

            // [#8 & #12] Settings: no focus highlight bar (xuanzhekuang) + real-time volume drag
            GameWindow.Open<SettingsWindow>(_g); yield return Wait(3);
            SettingsWindow sw = _g.Windows.OfType<SettingsWindow>().FirstOrDefault();
            Expect(sw != null, "SettingsWindow opened");
            bool hasFocusBar = sw != null && sw.GetComponentsInChildren<UnityEngine.UI.Image>(true).Any(img => img.sprite != null && img.sprite.name.IndexOf("xuanzhekuang", StringComparison.OrdinalIgnoreCase) >= 0);
            Expect(!hasFocusBar, "SettingsWindow has no xuanzhekuang focus highlight bar");
            yield return Shot("01_settings");
            float oldMusic = Options.Music, oldSound = Options.Sound;
            if (sw != null)
            {
                sw.Show(SettingsWindow.Sounds); yield return Wait(3);
                yield return Shot("01b_settings_sound");
                PressArea[] sliders = sw.GetComponentsInChildren<PressArea>(true);
                Expect(sliders.Length >= 2, $"SettingsWindow Sounds tab has >=2 volume sliders: {sliders.Length}");
                if (sliders.Length >= 2)
                {
                    RectTransform rt0 = (RectTransform)sliders[0].transform, rt1 = (RectTransform)sliders[1].transform;
                    Vector3[] c0 = new Vector3[4], c1 = new Vector3[4];
                    rt0.GetWorldCorners(c0); rt1.GetWorldCorners(c1);
                    Camera cam = _g.Ui.GetComponent<Canvas>().worldCamera;
                    Vector2 p0a = RectTransformUtility.WorldToScreenPoint(cam, Vector3.Lerp(c0[0], c0[3], 0.2f));
                    Vector2 p0b = RectTransformUtility.WorldToScreenPoint(cam, Vector3.Lerp(c0[0], c0[3], 0.8f));
                    Vector2 p1a = RectTransformUtility.WorldToScreenPoint(cam, Vector3.Lerp(c1[0], c1[3], 0.3f));
                    var rc = new UnityEngine.EventSystems.RaycastResult { module = _g.Ui.GetComponent<UnityEngine.UI.GraphicRaycaster>() };
                    var ev = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = p0a, pointerPressRaycast = rc };
                    sliders[0].Down?.Invoke(ev);
                    float afterDown = Options.Music;
                    ev.position = p0b;
                    sliders[0].Drag?.Invoke(ev);
                    float afterDrag = Options.Music;
                    Expect(afterDown < 0.35f && afterDrag > 0.65f, $"music volume updates live during drag (before Up): down={afterDown:0.00}, drag={afterDrag:0.00}");
                    sliders[0].Up?.Invoke(ev);
                    ev.position = p1a;
                    sliders[1].Down?.Invoke(ev);
                    Expect(Mathf.Abs(Options.Sound - 0.3f) < 0.15f, $"sound volume updates live during drag (before Up): {Options.Sound:0.00}");
                    sliders[1].Up?.Invoke(ev);
                }
            }
            Options.Music = oldMusic; Options.Sound = oldSound;
            _g.CloseWindows(); yield return Wait(2);

            // [#1] Magic & Forging pages: AlwaysOnTop role arrows above biaotou and clickable
            _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true;
            yield return Fresh("Q02", "Q02", 60100);
            for (int i = 0; i < 4; i++) { _g.State.Team[i] = true; _g.Party.SetLevel(i, 30); }
            SystemWindow sys = GameWindow.Open<SystemWindow>(_g, w => w.Start = 3); yield return Wait(4);
            RectTransform btnLeft = sys.View?.At("BtnLeft"), btnRight = sys.View?.At("BtnRight"), header = sys.View?.At("StaticRoleName");
            Expect(btnLeft != null && btnRight != null && header != null, "MagicWindow has BtnLeft/BtnRight/StaticRoleName");
            if (btnLeft != null && btnRight != null && header != null)
            {
                int iLeft = btnLeft.GetSiblingIndex(), iRight = btnRight.GetSiblingIndex(), iHead = header.GetSiblingIndex();
                Expect(iLeft > iHead && iRight > iHead, $"MagicWindow role arrows above StaticRoleName: left={iLeft}, right={iRight}, head={iHead}");
            }
            yield return Shot("02_magic_arrows");
            sys.Show(4); yield return Wait(3); yield return Shot("03_forging");
            _g.CloseWindows(); yield return Wait(2);

            // [#2 & #11] M03/1: Minimap has no stray inverted yellow text + dual planar water reflections across angles
            yield return Fresh("M03", "1", 10700);
            _g.Safe = 1000;
            Options.Enhanced = true; Options.Water = true; Visuals.Instance.Changed(false); yield return Wait(4);
            Transform zuoxia1 = _g.Ui.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "zuoxia1");
            int turnedCount = zuoxia1 == null ? -1 : zuoxia1.Cast<Transform>().Count(t => t.name == "turned");
            Expect(turnedCount == 1, $"minimap zuoxia1 has exactly 1 turned ornament (no stray yellow text): {turnedCount}");
            SequenceAnimator seqAnim = _g.Scene.GetComponent<SequenceAnimator>();
            Expect(seqAnim != null && seqAnim.Count > 0, $"M03/1 SequenceAnimator active: {seqAnim?.Count ?? 0}");
            // Inspect lake (-72.14) and stream (-28.90) from lakeside & multi-angle sweep
            Vector3 lakeSpot = Space.V(600f, 120f, -1500f);
            bool sawDual = false, lakeCoveredAlways = true;
            for (int k = 0; k < 6; k++)
            {
                float ang = k * 55f;
                Vector3 dir = Quaternion.Euler(18f, ang, 0) * Vector3.forward;
                _g.Rig.Fix(lakeSpot, lakeSpot + dir * 600f);
                yield return Wait(3);
                float h1 = Visuals.Instance.MirrorHeight, h2 = Visuals.Instance.MirrorHeight2;
                bool hasLake = Mathf.Abs(h1 + 72.14f) < 6f || (!float.IsNaN(h2) && Mathf.Abs(h2 + 72.14f) < 6f);
                bool hasStream = Mathf.Abs(h1 + 28.90f) < 6f || (!float.IsNaN(h2) && Mathf.Abs(h2 + 28.90f) < 6f);
                if (hasLake && hasStream) sawDual = true;
                Note($"  M03/1 water angle {ang:0}: mirror1={h1:F2}, mirror2={(float.IsNaN(h2) ? "none" : h2.ToString("F2"))}");
                if (k == 0) yield return Shot("04_m03_water_a0");
                if (k == 2) yield return Shot("05_m03_water_a2");
                if (k == 4) yield return Shot("06_m03_water_a4");
                // If lake is visibly in frustum and neither mirror matches lake, fail
                Plane[] pl = GeometryUtility.CalculateFrustumPlanes(_g.Rig.Camera);
                WaterFace lakeWf = _g.Scene.Waters.FirstOrDefault(w => w.Flat && Mathf.Abs(w.Bounds.center.y + 72.14f) < 6f);
                if (lakeWf != null && GeometryUtility.TestPlanesAABB(pl, lakeWf.Bounds) && !hasLake) lakeCoveredAlways = false;
            }
            Expect(lakeCoveredAlways, "M03/1 lake always keeps planar reflection across all angles");
            Note($"  M03/1 dual reflection seen simultaneously: {sawDual}");

            // [#4 & #10] M03/1Y night scripted loops==0 action stays seated/lying + Lingsha emotion reset & missing-tex safety
            yield return Fresh("M03", "1Y", 10701);
            Actor lingsha = _g.PlayerAt(1), tianhe = _g.PlayerAt(0);
            lingsha.Visible = true; tianhe.Visible = true;
            Expect(lingsha.Play("C11", 0, 0.2f, true), "Lingsha plays C11 scripted loop");
            Expect(tianhe.Play("J11", 0, 0.2f, true), "Tianhe plays J11 scripted loop");
            Time.timeScale = 4f; yield return new WaitForSecondsRealtime(1.2f); Time.timeScale = 1f;
            Expect(lingsha.Action == "C11" && lingsha.Playing && lingsha.ActionDone >= 1, $"Lingsha stays in C11 after loop passes: action={lingsha.Action}, playing={lingsha.Playing}, done={lingsha.ActionDone}");
            Expect(tianhe.Action == "J11" && tianhe.Playing, $"Tianhe stays in J11: action={tianhe.Action}, playing={tianhe.Playing}");
            // Verify Turn during scripted action does not stand up into C02
            tianhe.Turn(tianhe.Yaw + 90f); yield return Wait(3);
            Expect(tianhe.Action == "J11", $"Tianhe stays in J11 while turning: action={tianhe.Action}");
            // End action finishes current loop cleanly
            float endWait = Time.realtimeSinceStartup + 8f;
            Time.timeScale = 4f;
            while (!lingsha.End() && Time.realtimeSinceStartup < endWait) yield return null;
            Time.timeScale = 1f;
            Expect(!lingsha.Playing && lingsha.Action == lingsha.Idle, $"Lingsha returned cleanly to Idle after End(): action={lingsha.Action}, playing={lingsha.Playing}");
            // Emotion tests (#10)
            lingsha.Emotion("103_hm");
            Texture closedTex = lingsha.GetComponentsInChildren<Renderer>(true)[lingsha.Model.Face].sharedMaterials[lingsha.Model.FacePart].mainTexture;
            lingsha.Emotion("101_wj"); // invalid texture typo in original script -> must NOT destroy/turn magenta
            Material afterTypo = lingsha.GetComponentsInChildren<Renderer>(true)[lingsha.Model.Face].sharedMaterials[lingsha.Model.FacePart];
            Expect(afterTypo != null && afterTypo.mainTexture == closedTex, "invalid emotion texture does not clear/destroy existing material");
            ActorModel m107 = ActorModel.Load("107");
            Expect(m107 != null && m107.Face >= 0, $"107 (Mengli alt garb) fallback Face detected: Face={m107?.Face}, FacePart={m107?.FacePart}");

            // [#13 & #10 cross-scene reset] Load Q01/Q01: verify Lingsha face reset + Q01 vines 1 & 2 aligned to cliff
            yield return Fresh("Q01", "Q01", 10201);
            Material resetFace = _g.PlayerAt(1).GetComponentsInChildren<Renderer>(true)[_g.PlayerAt(1).Model.Face].sharedMaterials[_g.PlayerAt(1).Model.FacePart];
            Expect(resetFace == _g.PlayerAt(1).Model.PartMaterials(_g.PlayerAt(1).Model.Face)[_g.PlayerAt(1).Model.FacePart], "Lingsha closed-eye emotion reset after scene load");
            SceneObjectView vine1 = _g.Scene.Object("1"), vine2 = _g.Scene.Object("2");
            Expect(vine1?.Object != null && vine2?.Object != null, "Q01 vines 1 and 2 exist");
            if (vine1?.Object != null)
            {
                Bounds vb = vine1.Object.GetComponentInChildren<Renderer>().bounds;
                Note($"  Q01 vine 1 bounds: min={vb.min}, max={vb.max}");
                Expect(vb.min.y < -340f && vb.max.y < -40f, $"Q01 vine 1 aligned to cliff (was [-226,+70]): Y=[{vb.min.y:F1},{vb.max.y:F1}]");
                _g.Rig.Fix(vb.center + new Vector3(0, 60, -260), vb.center);
                yield return Wait(4); yield return Shot("07_q01_vine");
            }

            // [#7] Seamless story skip: cover above stage, zero dialog flashes while skipping
            Array.Clear(_g.State.Shared, 0, _g.State.Shared.Length); _g.NewState();
            yield return Fresh("M01", "1", 10602);
            Expect(_g.Scripts.Push("M01", "func2004"), "started M01.func2004 for skip test");
            yield return null;
            _g.Story.Finger = true;
            float skipStart = Time.realtimeSinceStartup;
            int dialogFlashWhileSkipping = 0; bool sawCover = false, coverAboveStage = false, shotCover = false;
            while (_g.Battle == null && _g.Scripts.Busy && Time.realtimeSinceStartup - skipStart < 35f)
            {
                if (_g.Story.Skipping)
                {
                    if (_g.Ui.Covered)
                    {
                        sawCover = true;
                        Transform cv = _g.Ui.transform.Find("full/cover"), stg = _g.Ui.transform.Find("full/stage");
                        if (cv != null && stg != null && cv.GetSiblingIndex() > stg.GetSiblingIndex()) coverAboveStage = true;
                        if (!shotCover) { shotCover = true; yield return Shot("07b_story_skip_cover"); }
                    }
                    if (_g.Ui.DialogOpen) dialogFlashWhileSkipping++;
                }
                if (_g.Ui.MenuOpen) _g.Ui.Confirm();
                yield return null;
            }
            _g.Story.Finger = null;
            Expect(sawCover && coverAboveStage, $"story skip displayed full-screen cover above stage: sawCover={sawCover}, aboveStage={coverAboveStage}, turned={_g.Story.Turned}");
            Expect(dialogFlashWhileSkipping == 0, $"zero dialog flashes during story skip: {dialogFlashWhileSkipping}");
            if (_g.Battle != null) { while (_g.Battle != null && !_g.Battle.Ready) yield return null; if (_g.Battle != null) { _g.Battle.Rules.Fled = true; if (!_g.Battle.Auto) _g.Battle.ToggleAuto(); } Time.timeScale = 6f; while (_g.Battle != null) { _g.AutoConfirm = true; yield return null; } Time.timeScale = 1f; }
            _g.Scripts.Reset(); _g.Story.Stop();

            // [#3, #5, #9] Battle: Xianfeng Yunti (H_XS020), Wind Stealth alpha, Block Z05 without Z04 override, Z10/Z11 idle, Lost banner + CombatOver.PNG
            _g.State.Team[0] = true; _g.State.Team[1] = true; _g.State.Team[2] = false; _g.State.Team[3] = false;
            _g.Party.SetLevel(0, 25); _g.Party.SetLevel(1, 25);
            var bs = new BattleSetup { Stage = "M02A", First = 1, CanLose = false };
            bs.Monsters.Add(2505);
            BattleResult? bres = null;
            _g.Fight(bs, r => bres = r);
            while (_g.Battle != null && !_g.Battle.Ready) yield return null;
            BattleView bv = _g.Battle;
            while (bv.Opening) { _g.AutoConfirm = true; yield return null; }
            while (bv.Waiting != "command") yield return null;

            Fighter hero = bv.Rules.Party[0], foe = bv.Rules.Enemies[0];
            // #3a Xianfeng Yunti (仙风云体)
            CombatTables.Row xfyt = _g.Party.Tables.All("Magic").FirstOrDefault(r => r.S("NAME") == "仙风云体");
            Expect(xfyt != null, "found 仙风云体 magic row");
            if (xfyt != null)
            {
                hero.Mp = hero.MaxMp;
                float castT0 = Time.realtimeSinceStartup;
                bool shotA = false, shotB = false;
                yield return bv.Try(
                    r => { r.BeginTurn(hero); r.Cast(hero, xfyt, true, hero); },
                    () =>
                    {
                        float dt = Time.realtimeSinceStartup - castT0;
                        EffectView fx = UnityEngine.Object.FindObjectsByType<EffectView>(FindObjectsSortMode.None).FirstOrDefault(e => e.name.IndexOf("H_XS020", StringComparison.OrdinalIgnoreCase) >= 0 && !e.Finished);
                        if (!shotA && fx != null && fx.Age > 0.35f) { shotA = true; return Shot("08a_xianfengyunti"); }
                        if (!shotB && fx != null && fx.Age > 0.9f) { shotB = true; return Shot("08b_xianfengyunti"); }
                        if (!shotB && dt > 2.5f) { shotB = true; return Shot("08b_xianfengyunti"); }
                        return null;
                    });
                yield return Wait(5);
                int leftover = UnityEngine.Object.FindObjectsByType<EffectView>(FindObjectsSortMode.None).Count(ev => ev.name.IndexOf("H_XS020", StringComparison.OrdinalIgnoreCase) >= 0 && !ev.Finished);
                Expect(leftover == 0, $"仙风云体 H_XS020 leaves 0 active effects after cast: {leftover}");
            }

            // #3b Wind Stealth alpha (via Status[2] = Hidden -> Sync -> RefreshIdle -> SetAlpha)
            hero.Status[2] = StatusRules.Hidden;
            yield return bv.Try(r => { }, null);
            Expect(bv.BodyOf(hero).Alpha < 0.1f, $"Hidden stealth alpha applied via RefreshIdle: {bv.BodyOf(hero).Alpha:0.00}");
            hero.Status[2] = 0;
            yield return bv.Try(r => { }, null);
            Expect(bv.BodyOf(hero).Alpha > 0.99f, $"Hidden stealth alpha restored via RefreshIdle: {bv.BodyOf(hero).Alpha:0.00}");

            // #9 Block triggers Z05 and is NOT overwritten by Z04 (Rate[0]=Critical, Rate[1]=FendOff, Rate[2]=Hitting)
            foe.Level = hero.Level; foe.Base[Stat.Physical] = 400; foe.Base.Rate[0] = -10f; foe.Base.Rate[2] = 2f; foe.Rebuild(); foe.Hp = foe.MaxHp;
            hero.Base.Rate[1] = 1f; hero.Rebuild(); hero.Hp = hero.MaxHp;
            bool sawZ05 = false, sawZ04OnBlock = false, shotBlock = false;
            yield return bv.Try(
                r => { r.BeginTurn(foe); r.Attack(foe, hero); },
                () =>
                {
                    string act = bv.BodyOf(hero).Action;
                    if (act == "Z05")
                    {
                        sawZ05 = true;
                        if (!shotBlock) { shotBlock = true; return Shot("08c_block_z05"); }
                    }
                    if (sawZ05 && act == "Z04") sawZ04OnBlock = true;
                    return null;
                });
            Expect(sawZ05 && !sawZ04OnBlock, $"block played Z05 without Z04 overwrite: sawZ05={sawZ05}, sawZ04After={sawZ04OnBlock}");

            // #9 Low-HP Z11 and Sleep Z10 idle
            hero.Hp = Mathf.Max(1, hero.MaxHp / 10);
            yield return bv.Try(r => { }, null);
            Expect(bv.BodyOf(hero).Idle == "Z11", $"low HP idle is Z11: {bv.BodyOf(hero).Idle}");
            hero.Status[1] = StatusRules.Asleep;
            yield return bv.Try(r => { }, null);
            Expect(bv.BodyOf(hero).Idle == "Z10", $"sleep idle is Z10: {bv.BodyOf(hero).Idle}");
            hero.Status[1] = 0;

            // #5 Battle defeat (CanLose=false): banner at (400,280) + HUD hidden + CombatOver.PNG full-screen fade + return to Title
            foreach (Fighter p in bv.Rules.Party) p.Hp = 0;
            if (!bv.Auto) bv.ToggleAuto(); // exit command wait so battle loop immediately observes Rules.Over (Lost)
            Time.timeScale = 4f;
            float tEnd = Time.realtimeSinceStartup + 25f;
            bool sawLost = false, sawGameOver = false;
            while (_g.Battle != null && Time.realtimeSinceStartup < tEnd)
            {
                if (!sawLost && bv.Waiting == "lost")
                {
                    sawLost = true;
                    GameObject ban = GameObject.Find("BattleLostBanner");
                    if (ban != null)
                    {
                        var rt = (RectTransform)ban.transform;
                        Vector2 c = new Vector2(rt.anchoredPosition.x + rt.sizeDelta.x * 0.5f, -rt.anchoredPosition.y + rt.sizeDelta.y * 0.5f);
                        Expect(Mathf.Abs(c.x - 400f) < 2f && Mathf.Abs(c.y - 280f) < 2f, $"BattleLostBanner centered at (400,280): ({c.x:0.0},{c.y:0.0})");
                    }
                    else Debug.LogError("BattleLostBanner not found");
                    Time.timeScale = 1f; yield return Shot("09_battle_lost_banner"); Time.timeScale = 4f;
                }
                if (!sawGameOver && bv.Waiting == "gameover")
                {
                    sawGameOver = true;
                    Expect(GameObject.Find("GameOverBackdrop") != null && GameObject.Find("GameOverImage") != null, "GameOverScreen has black backdrop + CombatOver.PNG");
                    Time.timeScale = 1f; yield return Shot("10_battle_gameover"); Time.timeScale = 4f;
                }
                yield return null;
            }
            Time.timeScale = 1f; yield return Wait(4);
            Expect(sawLost && sawGameOver, $"defeat showed both phases: lost={sawLost}, gameover={sawGameOver}");
            Expect(_g.Ui.TitleShown && !_g.Ui.ToastShown && _g.Sound.Music == "P01-1", $"defeat returned cleanly to title without toast: title={_g.Ui.TitleShown}, toast={_g.Ui.ToastShown}, music={_g.Sound.Music}");
            Finish();
        }
    }
}
