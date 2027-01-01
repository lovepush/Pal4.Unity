// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tests of things that players have found: thefts, the purse, medicine for the fallen, clicks beside the monsters, effects that stay, music, the wheel.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -mends M02/1 [-progress n] [-stage M02A] [-parts sky,theft,purse,revive,click,end] or [-parts stunts -garb 1 [-stunts 5501,5502]] or [-parts music,tunes,wheel,walk,notes,aim]
        IEnumerator MendsTest()
        {
            yield return Ready(Arg("-mends"), int.Parse(Arg("-progress") ?? "10602")); string[] parts = (Arg("-parts") ?? "sky,theft,purse,revive,click,end").Split(','); bool Has(string p) => parts.Contains(p);
            if (Arg("-garb") == "1") for (int i = 0; i < 4; i++) _g.Garb(i, true); yield return Wait(5); yield return Shot("place"); if (Has("music")) yield return MusicMend(); if (Has("tunes")) yield return TunesMend(); if (Has("wheel")) yield return WheelMend(); if (Has("walk")) yield return WalkMend(); if (Has("aim")) yield return AimMend(); if (Has("notes")) { foreach (SceneObjectView v in _g.Scene.Objects.Where(x => x.Data.Type == 7 && Main.Usable(x)).Take(2).ToArray()) { Vector3 stand = v.Position; for (int a = 0; a < 12; a++) { Vector3 c = v.Position + Quaternion.Euler(0, a * 30, 0) * Vector3.forward * 30; if (_g.Scene.Ground(c) is float g && Mathf.Abs(g - v.Position.y) < 60) { stand = c; stand.y = g; break; } } _g.PlaceLeader(stand); yield return Wait(20); Expect(_g.Ui.PromptFramed && _g.Ui.PromptText.Contains("拾取"), $"beside {v.Data.Name}, range {v.Range}: {_g.Ui.PromptText}"); yield return Shot("prompt"); } _g.Ui.Toast("已存档"); yield return Wait(5); yield return Shot("saved"); _g.Ui.Notice("背景音乐：65%"); yield return Wait(3); yield return Shot("notice"); } if (parts.All(p => p == "music" || p == "tunes" || p == "wheel" || p == "walk" || p == "notes" || p == "aim")) { Finish(); yield break; }
            var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1 }; foreach (string m in (Arg("-monsters") ?? "2505,2505,2505").Split(',')) s.Monsters.Add(int.Parse(m)); BattleResult? result = null; _g.State.Money = 1000; foreach (int id in new[] { 3029, 3030 }) _g.State.Give(id, 5); _g.Fight(s, r => result = r); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); Finish(); yield break; }
            IEnumerator Turn(float most = 40) { float end = Time.time + most; while (_g.Battle == b && b.Waiting != "command" && Time.time < end) { if (b.Waiting == "joint") _g.AutoCancel = true; yield return null; } yield return null; }
            yield return Turn(); if (Has("sky")) yield return Shot("stage"); foreach (Fighter f in b.Rules.All) { f.Gauge = 0; }
            Fighter Hero(int p) => b.Rules.Party.First(x => x.Id == 1001 + p); Row Of(string table, int id) => _g.Party.Tables.Find(table, id);
            /* what would never end, and is not one of the lasting effects of a state */ List<EffectView> Left() => UnityEngine.Object.FindObjectsByType<EffectView>(FindObjectsSortMode.None).Where(v => v.Ends && !v.Finished && /* the ground effect of the stage stays */ !v.name.StartsWith("effect CA") && (v.Idle || v.GetComponentInParent<Actor>() != null) && (v.transform.parent == null || v.transform.parent.GetComponentInParent<EffectView>() == null)).ToList();
            bool Armed(Fighter f) => b.BodyOf(f).GetComponentsInChildren<Transform>(true).Where(t => t.name == "weapon").All(t => t.gameObject.activeInHierarchy);
            if (Has("theft")) foreach (bool second in new[] { false, true })
            {
                int won = 0, failed = 0; for (int i = 0; i < 6; i++)
                {
                    int id = i % 2 == 0 ? 5507 : 5508; Fighter thief = Hero(1), foe = b.Rules.Enemies.Where(x => x.Active).ElementAt(i % b.Rules.Enemies.Count(x => x.Active)); foreach (Fighter f in b.Rules.Enemies) f.Hp = f.MaxHp; thief.Rage = 100; thief.Stunts.Add(id); b.Said.Clear(); int money = _g.State.Money, bag = _g.State.Items.Sum(x => x.Value); int n = i; if (second) b.Rules.Forget();
                    yield return b.Try(r => { r.BeginTurn(thief); r.Cast(thief, Of("Stunt", id), false, foe); }, () => b.Said.Any(x => x.StartsWith("news") || x.Contains("偷窃失败")) && _shots < 60 ? Shot("theft" + id) : null);
                    bool got = _g.State.Money > money - Of("Stunt", id).I("CONSUMED_MONEY") || _g.State.Items.Sum(x => x.Value) > bag, news = b.Said.Any(x => x.StartsWith("news 获得")), fail = b.Said.Any(x => x.Contains("偷窃失败")), miss = b.Said.Any(x => x.Contains("luokong") || x.Contains("mianyi")); Expect(got == news && !(got && fail) && (got || fail || miss), $"theft {id}: got {got}, told {news}, failed {fail}: {string.Join(" | ", b.Said.Where(x => !x.StartsWith("fx")))}"); if (got) won++; else failed++;
                    yield return new WaitForSeconds(0.6f); List<EffectView> left = Left(); Expect(left.Count == 0, "nothing stays on the hands: " + string.Join(", ", left.Select(v => v.name + " on " + v.transform.parent?.name))); Expect(Armed(thief), "the weapon is back");
                }
                Note($"thefts: {won} brought something, {failed} did not"); if (!second) { yield return Shot("after_theft"); }
            }
            if (Has("bars")) yield return BarsMend(b); if (Has("immune")) yield return VainMend(b);
            if (Has("purse"))
            {
                Fighter ape = b.Rules.Enemies.First(x => x.Active), hero = Hero(0); ape.Rage = 100; foreach (int purse in new[] { 1000, 12, 0 }) { _g.State.Money = purse; b.Said.Clear(); ape.Rage = 100; yield return b.Try(r => { r.BeginTurn(ape); r.Cast(ape, Of("Stunt", 15004), false, hero); }, () => b.Said.Any(x => x.StartsWith("news") || x.Contains("偷窃失败")) ? Shot("ape" + purse) : null); int want = Math.Max(0, purse - 30); bool told = b.Said.Any(x => x.Contains(purse == 0 ? "偷窃失败" : "失去金钱×" + (purse - want))); if (b.Said.Any(x => x.Contains("luokong"))) { Note("the ape missed"); continue; } Expect(_g.State.Money == want && told, $"the ape takes money: {purse} -> {_g.State.Money}: {string.Join(" | ", b.Said)}"); } _g.State.Money = 1000;
                b.Said.Clear(); yield return b.Try(r => { r.BeginTurn(ape); r.Attack(ape, hero); }, null); Expect(b.Said.Any(x => x.StartsWith("number " + hero.Name) || x.StartsWith("told " + hero.Name)) || b.Landed > 0, "the ape strikes: " + string.Join(" | ", b.Said));
            }
            if (Has("revive")) foreach (int item in new[] { 3030, 3029 })
            {
                Fighter dead = Hero(2), giver = Hero(0); yield return b.Try(r => { dead.Hp = 0; r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Death, Actor = b.Rules.Enemies[0], Target = dead }); }, null); Expect(b.ShownHp(dead) == 0, "fallen"); var seen = new List<int>(); IEnumerator Watch() { while (seen != null) { int h = b.ShownHp(dead); if (seen.Count == 0 || seen[seen.Count - 1] != h) seen.Add(h); yield return null; } } Coroutine w = StartCoroutine(Watch());
                yield return b.Try(r => { r.BeginTurn(giver); r.UseItem(giver, item, dead); }, null); StopCoroutine(w); bool up = true; for (int i = 1; i < seen.Count; i++) up &= seen[i] > seen[i - 1]; Expect(up && dead.Hp > 1 && seen.Last() == dead.Hp, $"the bar only rises: {string.Join(" -> ", seen)}, really {dead.Hp} of {dead.MaxHp}"); yield return Shot("revived" + item);
            }
            if (Has("crit")) { Fighter foe = b.Rules.Enemies.First(x => x.Active), me = Hero(0); int k = 0; for (int i = 0; i < 2; i++) { Fighter on = i == 0 ? foe : me, by = i == 0 ? me : foe; yield return b.Try(r => r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Damage, Actor = by, Target = on, Value = 5, Critical = true }), () => k < 8 ? Shot("critical" + k++) : null); } }
            if (Has("stunts")) foreach (int id in (Arg("-stunts") ?? string.Join(",", Enumerable.Range(5501, 24))).Split(',').Select(int.Parse))
            {
                Row r = Of("Stunt", id); if (r == null || r.S("ANIMATION").Length == 0 || !b.Rules.Party.Any(x => x.Id == 1001 + (id - 5501) / 6)) continue; Fighter me = Hero((id - 5501) / 6); float t0 = Time.time; Time.timeScale = 2; bool over = false; IEnumerator Go() { yield return b.Show(id); over = true; } StartCoroutine(Go()); while (!over && Time.time - t0 < 30) yield return null; Time.timeScale = 1; float calm = Time.time + 6; do yield return new WaitForSeconds(0.3f); while (Left().Count > 0 && Time.time < calm); List<EffectView> left = Left(); Expect(over && left.Count == 0 && Armed(me), $"{id} {r.S("NAME")} of {b.BodyOf(me).name}: {Time.time - t0:0.0} s, left: {string.Join(", ", left.Select(v => v.name + " on " + v.transform.parent?.name))}, armed {Armed(me)}"); if (left.Count > 0) { yield return Shot("left" + id); foreach (EffectView v in left) Destroy(v.gameObject); }
            }
            if (Has("click"))
            {
                Vector2 Screenly(Vector2 at) => new Vector2((0.5f + (at.x - 400) / (600 * _g.Rig.Camera.aspect)) * Screen.width, (600 - at.y) / 600 * Screen.height); foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; f.Gauge = 0; } Hero(0).Gauge = CombatFormulas.FullGauge; yield return Turn(); Expect(b.Waiting == "command", "a turn: " + b.Waiting); Fighter last = null; for (int round = 0; round < 3; round++)
                {
                    foreach (Fighter f in b.Rules.Enemies) f.Hp = f.MaxHp; List<Fighter> foes = b.Rules.Enemies.Where(x => x.Active).ToList(); Fighter wish = round == 1 ? foes.First(x => x != last) : last; b.Given.Clear(); _g.AutoPointer = Screenly(round == 1 ? b.Middle(wish) : new Vector2(400, 60)); yield return Wait(3); if (b.Waiting != "command") yield return Turn(); _g.AutoClick = true; yield return Wait(2); string did = b.Given.LastOrDefault() ?? "nothing"; Expect(b.Given.Count == 1 && did.StartsWith("Attack") && (wish == null || b.Meant == wish), $"a click {(round == 1 ? "on a monster" : "beside everything")}: {did}"); last = b.Meant; _g.AutoPointer = null; yield return Turn();
                }
                b.Given.Clear(); _g.AutoPointer = Screenly(new Vector2(400, 60)); last = b.Meant; bool stands = last.Active; Expect(b.Order("BtnAttack"), "attack"); float until = Time.time + 5; while (b.Waiting != "target" && Time.time < until) yield return null; yield return Wait(4); Fighter aimed = b.Aimed; Expect(aimed != null && (aimed == last || !stands), $"the one attacked before is aimed at: {aimed?.Name}, it stands {stands}"); _g.AutoPointer = Screenly(new Vector2(400, 60)); yield return Wait(3); _g.AutoClick = true; yield return Wait(3); Expect(b.Given.Count == 1 && b.Meant == aimed, $"a click beside everyone takes the chosen one: {b.Given.LastOrDefault()}"); _g.AutoPointer = null; yield return Turn();
            }
            if (Has("end"))
            {
                foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; if (!b.Auto) b.ToggleAuto(); float until = Time.realtimeSinceStartup + 60; while (_g.Battle == b && b.Waiting != "ending" && Time.realtimeSinceStartup < until) yield return null; if (_g.Battle == b) { yield return new WaitForSeconds(0.5f); yield return Shot("ending"); LayoutView v = UnityEngine.Object.FindObjectsByType<LayoutView>(FindObjectsSortMode.None).FirstOrDefault(x => x.At("PanelProp") != null); if (v != null && v.At("PanelProp").gameObject.activeSelf) { float a = v.transform.InverseTransformPoint(v.At("StaticMoney").position).x, c = v.transform.InverseTransformPoint(v.At("EditPropLeft").position).x; Expect(Mathf.Abs(a - c) < 0.5f, $"money and things begin at one line: {a:0.0} {c:0.0}"); } } while (_g.Battle == b && Time.realtimeSinceStartup < until) { _g.AutoConfirm = true; yield return null; yield return null; } yield return new WaitForSecondsRealtime(1.5f); Expect(result == BattleResult.Won, "won: " + result); Expect(_g.Sound.Music == _g.AreaMusic.Replace(".mp3", ""), $"the tune of the place is back: {_g.Sound.Music} / {_g.AreaMusic}");
            }
            Finish();
        }
        /// What an effect throws points along its way: the swords of 上清破云剑 and 千方残光剑 and the ice of 风雪冰天 fall with the point down, the crystals of 燃冰焚炎 rise with the point up.
        IEnumerator AimMend()
        {
            Vector3 at = _g.Player.transform.position; foreach ((string name, bool falls, float most) in new[] { ("H_TM02_3", true, 15f), ("H_TM04_3", true, 60f), ("H_XS005", true, 35f), ("H_B20_X01.1", true, 35f), ("H_B21_X01.1", false, 35f) })
            {
                EffectView v = EffectView.Create(name, null, at, Quaternion.identity, 1, 1); var angles = new Dictionary<Transform, float>(); bool shot = false; for (float end = Time.time + 6; v != null && !v.Finished && Time.time < end;)
                {
                    foreach (EffectView e in v.GetComponentsInChildren<EffectView>()) foreach (Transform t in e.Aimed) if (t != null && t.GetComponentsInChildren<Renderer>().Any(r => r.enabled)) angles[t] = Vector3.Angle(t.forward, Vector3.up);
                    if (!shot && angles.Count > 0) { shot = true; yield return Shot("aim_" + name); } yield return null;
                }
                List<float> off = angles.Values.Select(a => falls ? 180 - a : a).ToList(); Expect(off.Count > 0 && off.Average() < most, $"{name}: {off.Count} things, {(off.Count > 0 ? off.Average() : 0):0} degrees from {(falls ? "straight down" : "straight up")} (at most {most:0}): {string.Join(" ", off.Select(a => a.ToString("0")))}"); if (v != null) Destroy(v.gameObject); yield return Wait(3);
            }
        }

        /// Rage and magic of the party are on show at the moment they change: with the blow, with the wound, with the first step of a skill. Nothing is left for the moment when everybody stands in their places again.
        IEnumerator BarsMend(BattleView b)
        {
            Fighter me = b.Rules.Party.First(x => x.Id == 1001), foe = b.Rules.Enemies.First(x => x.Active); CombatTables t = _g.Party.Tables; int shots = 0;
            IEnumerator Look(string name, Fighter struck, bool magic, bool before, Action<Battle> what)
            {
                for (int go = 0; go < 12; go++)
                {
                    foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; f.Mp = f.MaxMp; f.Rage = f == me && before ? 100 : 10; } if (magic) me.Mp = me.MaxMp / 2; yield return b.Try(r => { }, null); int bar0 = magic ? b.ShownMp(me) : b.ShownRage(me), hp0 = struck == null ? 0 : b.ShownHp(struck), last = bar0, mine = b.ShownHp(me), its = b.ShownHp(foe), late = 0, frame = 0, bar = -1, hit = -1, home = -1; bool over = false, been = false; Vector3 stand = b.Places().First(x => x.f == me).home; Fighter goes = struck == me ? foe : me; if (goes != me) stand = b.Places().First(x => x.f == goes).home; var told = new List<string>();
                    IEnumerator Go() { yield return b.Try(what, () => { if (b.Waiting == "joint") _g.AutoCancel = true; return null; }); over = true; } StartCoroutine(Go()); float end = Time.time + 40;
                    while (!over && Time.time < end)
                    {
                        int now = magic ? b.ShownMp(me) : b.ShownRage(me); float off = Vector3.Distance(b.BodyOf(goes).transform.position, stand); if (off > 20) been = true; if (hit < 0 && struck != null && b.ShownHp(struck) != hp0) hit = frame; if (now != last) { if (bar < 0) bar = frame; /* whoever strikes back finds this one at home */ if (been && off < 2 && b.ShownHp(me) == mine && b.ShownHp(foe) == its) late++; told.Add($"{last}->{now} in {frame}, {off:0} from home"); last = now; if (shots < 6) { shots++; yield return Shot("bars_" + name); } } mine = b.ShownHp(me); its = b.ShownHp(foe); if (been && home < 0 && bar >= 0 && off < 2) home = frame; frame++; yield return null;
                    }
                    int real = magic ? me.Mp : me.Rage; /* a miss and a block give nothing */ if (struck != null && hit < 0 || real == bar0 && bar < 0) continue; Expect(over && bar >= 0 && last == real && late == 0 && (struck == null || (before ? bar < hit : bar == hit)) && (home < 0 || bar < home), $"{name}: {string.Join(", ", told)}; wound in frame {hit}, home in {home}, over in {frame}, really {real}"); yield break;
                }
                Debug.LogError(name + ": never struck");
            }
            foe.AddedRage = 7; /* it has to live through all of this */ foe.Base[Stat.MaxHp] = 90000; foe.Rebuild(); yield return Look("attack", foe, false, false, r => { r.BeginTurn(me); r.Attack(me, foe); }); /* a weak monster hardly ever strikes home, a lucky blow always does */ foe.Base.Rate[0] = 5; foe.Rebuild(); yield return Look("wounded", me, false, false, r => { r.BeginTurn(foe); r.Attack(foe, me); });
            foreach (Row s in t.All("Stunt").Where(x => x.I("ID") > 5500 && x.I("ID") < 5507 && x.I("TARGET") == 2 && x.I("CONSUMED_RAGE") > 0).Take(3).ToList()) { me.Stunts.Add(s.I("ID")); IBattleBag bag = b.Rules.Bag; bag.Money += s.I("CONSUMED_MONEY") * 12; if (s.I("NEED_PROP_ID") != 0) bag.Add(s.I("NEED_PROP_ID"), 1); for (int i = 1; i <= 5; i++) if (s.I("SCP_ID_" + i) != 0) bag.Add(s.I("SCP_ID_" + i), s.I($"SCP_ID_{i}_NUMBER") * 12); yield return Look("stunt " + s.I("ID"), foe, false, true, r => { r.BeginTurn(me); r.Cast(me, s, false, foe); }); }
            Row spell = t.All("Magic").First(x => x.I("TARGET") == 2 && x.I("CONSUMED_MP") > 0 && x.I("CONSUMED_MP") < me.MaxMp / 2); yield return Look("spell " + spell.I("ID"), foe, true, true, r => { r.BeginTurn(me); r.Cast(me, spell, true, foe); });
            Row food = t.All("Property").FirstOrDefault(p => { Row k = t.Find("Skill", p.I("PA_ATTACHED_SKILL")); return k != null && k.I("FUNCTION") == 9100 && (k.F("SKILL_PARAM_4") == 3 && k.F("SKILL_PARAM_5") > 0 || k.F("SKILL_PARAM_7") == 3 && k.F("SKILL_PARAM_8") > 0); }); if (food == null) { Note("no thing fills the rage"); yield break; } int id = food.I("ID"); _g.State.Give(id, 13); Note("eats " + _g.ItemName(id)); yield return Look("food", null, false, false, r => { r.BeginTurn(me); r.UseItem(me, id, me); });
        }
        /// A blow at somebody who is immune to it: the word is shown and the rage of the party stays as it is, on show and in truth. A blow that wounds fills it as ever.
        IEnumerator VainMend(BattleView b)
        {
            Fighter me = b.Rules.Party.First(x => x.Id == 1001), foe = b.Rules.Enemies.First(x => x.Active); foe.AddedRage = 0; foe.Base[Stat.MaxHp] = 90000; Row gift = _g.Party.Tables.Find("Skill", 7017); me.Effects.Add(new Fighter.Effect { Skill = gift, Source = me }); me.Rebuild(); foreach (bool proof in new[] { true, false })
            {
                foe.Base.Resist[0] = proof ? 1 : 0; foe.Rebuild(); int seen = 0, want = proof ? 5 : 2; for (int go = 0; go < 14 && seen < want; go++)
                {
                    foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; f.Rage = 10; } yield return b.Try(r => { }, null); b.Said.Clear(); int most = b.ShownRage(me), hp = b.ShownHp(foe), low = hp; bool over = false, shot = false; IEnumerator Go() { yield return b.Try(r => { r.BeginTurn(me); r.Attack(me, foe); }, () => { if (b.Waiting == "joint") _g.AutoCancel = true; return null; }); over = true; } StartCoroutine(Go()); float end = Time.time + 40;
                    while (!over && Time.time < end) { most = Math.Max(most, b.ShownRage(me)); low = Math.Min(low, b.ShownHp(foe)); if (!shot && seen == 0 && (b.Said.Any(x => x.EndsWith("mianyi")) || low < hp - 1)) { shot = true; yield return Shot(proof ? "immune" : "wounded"); } yield return null; }
                    bool told = b.Said.Any(x => x.EndsWith("mianyi")), hurt = low < hp - 1; if (proof ? !told : !hurt) continue; seen++; Expect(over && (proof ? !hurt && most == 10 && me.Rage == 10 : !told && most > 10 && most == me.Rage), $"{(proof ? "immune" : "wounded")} {seen}: rage 10 -> {me.Rage}, shown up to {most}, health {hp} -> {low}");
                }
                Expect(seen == want, $"{(proof ? "immune" : "wounded")}: seen {seen} times");
            }
        }
        IEnumerator MusicMend()
        {
            Jukebox j = _g.Tune; IEnumerator Till(string want, float most) { float end = Time.realtimeSinceStartup + most; while (Time.realtimeSinceStartup < end && !(_g.Sound.Music.Equals(want, StringComparison.OrdinalIgnoreCase) && _g.Sound.Playing)) yield return null; } string home = _g.AreaMusic.Replace(".mp3", ""); Note($"tune of {_g.Scene.name}: {home}, plays {_g.Sound.Music} {_g.Sound.Playing}"); Expect(home.Length > 0, "the place has a tune"); yield return Till(home, 8); Expect(_g.Sound.Music == home && _g.Sound.Playing, "it plays");
            j.Play("P23", 2, 0, 0); yield return Till("P23", 8); Expect(_g.Sound.Music == "P23" && _g.Sound.Playing, "a scene of the story has its own"); j.Stop(0, 2.5f); yield return Till(home, 8); yield return new WaitForSecondsRealtime(3); Expect(_g.Sound.Music == home && _g.Sound.Playing && _g.Sound.Endless, "afterwards the tune of the place is back: " + j.State);
            j.Play("wa15", 1, 0, 1); yield return Till("wa15", 8); /* its name is known before it is loaded */ for (float end = Time.realtimeSinceStartup + 8; _g.Sound.Endless && Time.realtimeSinceStartup < end;) yield return null; Expect(_g.Sound.Music == "wa15" && !_g.Sound.Endless, "one that plays once"); yield return Till(home, 25); Expect(_g.Sound.Music == home && _g.Sound.Playing, "and is over: " + j.State);
            j.Play("P23", 0, 0, 0); yield return Till("P23", 8); string there = Arg("-there") ?? "Q01/Q01"; string[] at = there.Split('/'); yield return Fresh(at[0], at[1], int.Parse(Arg("-progress") ?? "10602")); Expect(_g.Sound.Music == "P23", "mode 0 goes on in the next place: " + _g.Sound.Music); j.Stop(0, 1); home = _g.AreaMusic.Replace(".mp3", ""); yield return Till(home, 8); Expect(home.Length > 0 && _g.Sound.Music == home, $"until it is stopped: {_g.Sound.Music}"); /* nobody is led to a proper place there: the leader stands in a rock */ at = Arg("-mends").Split('/'); yield return Fresh(at[0], at[1], int.Parse(Arg("-progress") ?? "10602"));
        }
        /// The wheel in a scene of the story, with the devices.
        IEnumerator WheelMend()
        {
            Devices(out Action back); Mouse m = InputSystem.AddDevice<Mouse>(); m.MakeCurrent(); IEnumerator Roll(float d) { InputSystem.QueueStateEvent(m, new MouseState { position = new Vector2(5, 5), scroll = new Vector2(0, d) }); yield return null; InputSystem.QueueStateEvent(m, new MouseState { position = new Vector2(5, 5) }); yield return null; yield return null; }
            float was = Options.Music = 0.5f; if (!_g.Scripts.Busy) { yield return Roll(120); Expect(Mathf.Approximately(Options.Music, was), "in the field the wheel moves the camera only"); } string entry = Arg("-entry") ?? "func2001"; Expect(_g.Scripts.Push(_g.Scene.World, entry), "script " + entry); float until = Time.realtimeSinceStartup + 30; while (!_g.Ui.DialogOpen && Time.realtimeSinceStartup < until) { if (!_g.Movie.Finished) { yield return null; yield return null; _g.Movie.Close(); } yield return null; } Expect(_g.Story.Scene && _g.Ui.DialogOpen, "a talk"); yield return Shot("talk"); Options.Music = 0.5f;
            yield return Roll(120); yield return Roll(120); yield return Roll(120); Expect(Mathf.Abs(Options.Music - 0.65f) < 0.001f && _g.Ui.WordText.Contains("65%"), $"louder: {Options.Music} {_g.Ui.WordText}"); yield return Shot("louder"); for (int i = 0; i < 15; i++) yield return Roll(-120); Expect(Options.Music == 0 && _g.Ui.WordText.Contains("静音"), $"quiet: {Options.Music} {_g.Ui.WordText}"); Options.Music = 0.7f; InputSystem.RemoveDevice(m); back(); _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Locked = false;
        }
        IEnumerator WalkMend()
        {
            _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.CloseWindows(); yield return Wait(3); Devices(out Action back); Mouse m = InputSystem.AddDevice<Mouse>(); m.MakeCurrent(); Vector2 at = new Vector2(Screen.width * 0.5f, Screen.height * 0.45f); IEnumerator Middle() { InputSystem.QueueStateEvent(m, new MouseState { position = at }.WithButton(MouseButton.Middle)); yield return null; yield return null; InputSystem.QueueStateEvent(m, new MouseState { position = at }); yield return null; yield return null; }
            Vector3 home = _g.Player.transform.position; float yaw = _g.Rig.Yaw, far = 0; for (int i = 0; i < 4 && far < 40; i++) { _g.PlaceLeader(home); _g.Rig.Yaw = yaw + i * 90; yield return Wait(3); yield return Middle(); Expect(_g.Striding, "the middle button sets off"); yield return new WaitForSeconds(0.8f); far = Vector3.Distance(home, _g.Player.transform.position); if (i == 0 || far > 40) yield return Shot("walks_alone"); Note($"  way {i}: {far:0}, busy {_g.Scripts.Busy}, locked {_g.Locked}, on {_g.Striding}"); if (_g.Striding) yield return Middle(); Expect(!_g.Striding, "and stops"); } Expect(far > 40, $"walked {far:0} alone"); Vector3 stop = _g.Player.transform.position; yield return new WaitForSeconds(0.3f); Expect(Vector3.Distance(stop, _g.Player.transform.position) < 3, "stands");
            yield return Middle(); _g.AutoMove = new Vector2(0, -1); yield return Wait(3); Expect(!_g.Striding, "walking by hand ends it"); _g.AutoMove = null; yield return Middle(); Expect(_g.Striding, "again"); GameWindow.Open<SettingsWindow>(_g); yield return Wait(3); Expect(!_g.Striding, "a window ends it"); _g.CloseWindows(); InputSystem.RemoveDevice(m); back();
        }
        void Devices(out Action back)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; bool was = Application.runInBackground; Application.runInBackground = true;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            back = () => Application.runInBackground = was;
        }
    }
}
