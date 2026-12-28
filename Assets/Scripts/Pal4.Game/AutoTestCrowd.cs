// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test: several packs in one fight, monsters that call others, and what is still closed at the beginning of the story.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -crowd M07/1 [-pull 3]: that many packs run after the leader and all come to the same fight; everybody of them stands there in turn and falls.
        /// -crowd M07/1 -called 2521,2521: monsters that call others, against a party that hardly hits.
        /// -crowd M01/1 -early C:\…\saves.zip: what a save from before the first great fight still keeps closed.
        IEnumerator CrowdTest()
        {
            string place = Arg("-crowd"), early = Arg("-early"), called = Arg("-called");
            if (early != null)
            {
                yield return new WaitForSecondsRealtime(1); Keep(); GameState.ImportArchive(early); foreach (int slot in new[] { 0, 1, 2 })
                {
                    _g.Scripts.Reset(); _g.LoadGame(slot); yield return null; while (_g.Loading) yield return null; yield return new WaitForSecondsRealtime(1); bool open = _g.State.Shared[0] > 11200; Note($"  {slot}: progress {_g.State.Shared[0]}, spells {_g.Opens(3)}, right 19 {_g.Granted(19)} 20 {_g.Granted(20)}"); if (slot < 1) Expect(!_g.Opens(3), slot + ": the page of the spells is closed"); else Expect(_g.Opens(3), slot + ": it is open later");
                    SystemWindow w = GameWindow.Open<SystemWindow>(_g); yield return Wait(4); w.Show(3); yield return Wait(4); yield return Shot("early_page_" + slot); _g.CloseWindows(); foreach (int m in new[] { 2500 }) { var s = new BattleSetup { CanLose = true }; s.Monsters.Add(m); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; float to = Time.realtimeSinceStartup + 15; while (b != null && b.Waiting != "command" && Time.realtimeSinceStartup < to) yield return null; yield return Wait(6); yield return Shot("early_fight_" + slot); Fighter f = b.Turn; Note($"  {slot}: turn {f?.Name}, spells {f?.Magic.Count}, stunts {f?.Stunts.Count}"); if (!b.Auto) b.ToggleAuto(); to = Time.realtimeSinceStartup + 40; Time.timeScale = 4; while (_g.Battle != null && Time.realtimeSinceStartup < to) { _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; }
                }
                Finish(); yield break;
            }
            yield return Ready(place, int.Parse(Arg("-progress") ?? "40000"), int.Parse(Arg("-level") ?? (called == null ? "90" : "60"))); GameState st = _g.State; int want; List<SceneMonsterView> packs = new List<SceneMonsterView>();
            if (called != null)
            {
                for (int p = 0; p < 4; p++) { st.Set(Party.Extra(p, 0), 20000); st.Set(Party.Extra(p, 3), -9999); _g.Party.SetHp(p, int.MaxValue); } var s = new BattleSetup { CanLose = true }; foreach (string x in called.Split(',')) s.Monsters.Add(int.Parse(x)); want = s.Monsters.Count; _g.Fight(s, r => Note("  result " + r));
            }
            else
            {
                int pull = int.Parse(Arg("-pull") ?? "3"); packs = _g.Scene.Monsters.Where(m => m.Visible && m.Actor != null && m.Script.Length == 0).OrderByDescending(m => m.Data.Values.Length).Take(pull).ToList(); want = packs.Sum(m => m.Data.Values.Length); Expect(packs.Count == pull, $"{packs.Count} packs with {string.Join("+", packs.Select(m => m.Data.Values.Length))} monsters"); if (packs.Count == 0) { Finish(); yield break; }
                Vector3 at = packs[0].Actor.transform.position; _g.PlaceLeader(at + Vector3.forward * 60); foreach (SceneMonsterView m in packs) { m.Actor.transform.position = at + new Vector3(packs.IndexOf(m) * 6, 0, 0); m.Home = m.Actor.transform.position; m.Chasing = true; m.Pause = 0; } _g.Safe = 0; float w = Time.realtimeSinceStartup + 12; while (_g.Battle == null && Time.realtimeSinceStartup < w) yield return null;
            }
            float until = Time.realtimeSinceStartup + 20; while (_g.Battle != null && !_g.Battle.Ready && Time.realtimeSinceStartup < until) yield return null; BattleView v = _g.Battle; if (v == null) { Debug.LogError("no fight"); Finish(); yield break; } Battle rules = v.Rules; rules.CanFlee = false; /* in a bad hour the automatic orders run away, by the table of the original */ int foes = rules.Foes; Expect(foes == want, $"{foes} monsters in the fight, {rules.Waiting.Count} of them wait, {want} came"); Expect(rules.Waiting.Count == Mathf.Max(0, want - Battle.MaxEnemies), "six stand, the others wait");
            int exp = _g.Party.Experience(0), most = 0, shots = 0; var seen = new HashSet<Fighter>(); int last = 0; if (!v.Auto) v.ToggleAuto(); yield return Wait(10); yield return Shot("crowd"); Time.timeScale = 5; until = Time.realtimeSinceStartup + float.Parse(Arg("-seconds") ?? "50"); float tell = 0; while (_g.Battle != null && Time.realtimeSinceStartup < until)
            {
                if (Time.realtimeSinceStartup > tell) { tell = Time.realtimeSinceStartup + 6; Note("  now: " + string.Join("  ", rules.Party.Concat(rules.Enemies.Where(x => x.Active)).Select(x => $"{x.Name} {x.Hp}/{x.MaxHp} mp {x.Mp} turns {x.TurnCount} gauge {x.Gauge:0}")) + $"  waits for {v.Waiting}, auto {v.Auto}, events {rules.Events.Count}"); }
                foreach (Fighter f in rules.Enemies) if (seen.Add(f) && seen.Count > Mathf.Min(want, 6)) Note($"  comes: {f.Name}, place {f.Place}, {rules.Enemies.Count(x => x.Active)} stand, {rules.Waiting.Count} wait"); most = Mathf.Max(most, rules.Enemies.Count(x => x.Active)); if (seen.Count > Mathf.Min(want, 6) && seen.Count != last && shots < 5) { last = seen.Count; shots++; Time.timeScale = 1; yield return new WaitForSecondsRealtime(1.2f); yield return Shot("comes"); Time.timeScale = 5; } /* this party knows no spells, and some monsters cannot be wounded with weapons */ if (called == null && seen.Count == want && rules.Waiting.Count == 0 && !rules.Over && rules.Enemies.Where(x => x.Active).All(x => x.Row.F("CA_ATTACK_PHYSICAL_EXTRACT") >= 1)) { Note("  only those are left that no weapon wounds"); rules.Defeat(); } _g.AutoConfirm = true; yield return null;
            }
            Time.timeScale = 1; Note($"  {seen.Count} were there, at most {most} at once, {seen.Count(f => f.Dead)} fell, over {_g.Battle == null}, experience +{_g.Party.Experience(0) - exp}"); Expect(most <= Battle.MaxEnemies, "never more than six at once"); if (called == null) { Expect(_g.Battle == null && seen.Count == want, "everybody had their turn to stand there"); yield return new WaitForSecondsRealtime(0.5f); Expect(packs.All(m => !m.Visible), "all packs are gone from the maze"); Expect(_g.Party.Experience(0) > exp, "experience for them"); } else Expect(seen.Count > want, "somebody answered the call");
            Finish();
        }
    }
}
