// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tests of the moment when a state takes hold that somebody gives to the own side.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -buffs M02/1 [-team 013] [-part 0 -of 4] [-only 5503,5012] [-kinds Stunt,Magic,Property]: every stunt, spell and thing that gives a state to its own side. The signs on the board come when the action and everything it has started are over, and nobody waits longer for it than before. The lasting light of the state comes with the blow, as in the original, and takes over from the effect of the cast: at no time after the blow is there nothing to be seen, not when it is cast again and not when another guard replaces it. What the enemy gets is there with the blow and not before.
        IEnumerator BuffsTest()
        {
            yield return Ready(Arg("-buffs"), int.Parse(Arg("-progress") ?? "10602"), 60); CombatTables t = _g.Party.Tables; _g.State.Money = 100000; var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1 }; foreach (string m in (Arg("-monsters") ?? "2505,2505").Split(',')) s.Monsters.Add(int.Parse(m)); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); Finish(); yield break; }
            float most = Time.time + 40; while (b.Waiting != "command" && Time.time < most) yield return null; yield return null; int N(Row r, int i) => r.I("SKILL_PARAM_" + i);
            bool Lasts(int id, int deep) { for (int go = 0; go < 16 && id != 0 && deep < 6; go++) { Row r = t.Find("Skill", id); if (r == null) return false; if (r.I("EXIST_TIME") != 0) return true; int f = r.I("FUNCTION"), from = f == 9001 ? 4 : f == 9136 ? 3 : f == 9134 ? 2 : 2, to = f == 9000 || f == 9119 || f == 9133 ? 9 : f == 9001 ? 4 : f == 9134 ? 3 : f == 9136 ? 4 : 0; for (int i = from; i <= to; i++) if (Lasts(N(r, i), deep + 1)) return true; id = r.I("ATTACHED_SKILL"); } return false; }
            string[] kinds = (Arg("-kinds") ?? "Stunt,Magic,Property").Split(','); int[] only = Arg("-only")?.Split(',').Select(int.Parse).ToArray(); var all = new List<(string kind, Row row)>(); foreach (string k in kinds) foreach (Row r in t.All(k)) { int id = r.I("ID"); if (only != null ? only.Contains(id) : Lasts(r.I(k == "Property" ? "PA_ATTACHED_SKILL" : "ATTACHED_SKILL"), 0)) all.Add((k, r)); }
            int part = int.Parse(Arg("-part") ?? "0"), of = int.Parse(Arg("-of") ?? "1"), shown = 0, early = 0, shots = 0, twice = 0; float extra = 0; CombatAids.Floor = 1; var none = new List<string>(); Note($"{all.Count} rows can leave a state"); Time.timeScale = 2;
            for (int n = part; n < all.Count; n += of)
            {
                (string kind, Row r) = all[n]; int id = r.I("ID"), reach = r.I("TARGET"); bool thing = kind == "Property", magic = kind == "Magic", foe = kind == "Stunt" ? id < 5501 || id > 5524 : magic && id >= 5700; string name = r.S(thing ? "PA_NAME" : "NAME"); List<Fighter> own = foe ? b.Rules.Enemies : b.Rules.Party, other = foe ? b.Rules.Party : b.Rules.Enemies; Fighter me = foe ? own[0] : kind == "Stunt" ? own.FirstOrDefault(x => x.Id == 1001 + (id - 5501) / 6) : own[n % own.Count]; if (me == null) continue;
                if (b.Rules.ForDead(r, thing ? "PA_ATTACHED_SKILL" : "ATTACHED_SKILL")) { Note($"{kind} {id} {name} is for the dead"); continue; }
                List<BattleEvent> gives = null, all4 = null; bool harm = false; string was = "", tops = ""; string Now() => string.Join(" ", (harm ? other : own).Select(f => harm ? b.SignsOf(f) + "/" + b.LightsOf(f) : b.SignsOf(f).ToString())); string Lit() => string.Join(" ", own.Select(f => b.LightsOf(f))); int Solid() => FindObjectsByType<EffectView>(FindObjectsInactive.Exclude).Where(v => !v.Inside).Sum(v => v.Bodies); bool Glows() => gives != null && gives.Any(e => e.Row.S("EF").Length > 0 && EffectView.Document(e.Row.S("EF")) != null); string Tops() => string.Join(" ", own.Concat(other).Select(f => f.MaxHp + "/" + f.MaxMp));
                for (int go = 0; go < 4 && (gives == null || gives.Count == 0); go++)
                {
                    yield return b.Try(q => { foreach (Fighter f in q.All) { q.Skills.Remove(f, e => !f.Passive.Contains(e.Skill.I("ID"))); f.Hp = f.MaxHp; f.Mp = f.MaxMp; f.Rage = 100; f.Gauge = 0; } }, null); for (int i = 1; i <= 5; i++) if (kind == "Stunt" && !foe && r.I("SCP_ID_" + i) is int need && need != 0) _g.State.Give(need, r.I("SCP_ID_" + i + "_NUMBER")); if (thing) _g.State.Give(id, 1);
                    Fighter on = reach == 2 || reach == 4 ? other.First(x => x.Active) : reach == 1 ? own.FirstOrDefault(x => x != me && x.Active) ?? me : me; string was1 = Now(); harm = !harm; string was2 = Now(); harm = !harm; was = was1; tops = Tops(); int landed = b.Landed; bool over = false; b.Said.Clear(); b.SaidAt.Clear(); float t0 = Time.time, seen = -1, act = 0, effect = 0, blow = -1, lit = -1, gap = 0, dark = 0; string then = "", running = "", dim = Lit(); int solid = Solid();
                    IEnumerator Go() { yield return b.Try(q => { q.BeginTurn(me); if (thing) q.UseItem(me, id, on); else q.Cast(me, r, magic, on); all4 = q.Events.ToList(); gives = all4.Where(e => e.Kind == BattleEventKind.StatusOn && e.Target.IsPlayer == me.IsPlayer).ToList(); harm = false; if (gives.Count == 0 && !thing) { gives = all4.Where(e => e.Kind == BattleEventKind.StatusOn && !e.Target.Dead).ToList(); harm = gives.Count > 0; if (harm) was = was2; } if (gives.Count == 0) q.Events.Clear(); }, null); over = true; } StartCoroutine(Go()); if (gives != null && gives.Count == 0) { while (!over) yield return null; continue; }
                    while (!over && Time.time - t0 < 40) { float now = Time.time - t0; if (blow < 0 && b.Landed > landed) blow = now; if (b.Acts) act = now; string f = b.Films; if (f.Length > 0) { effect = now; running = f; } string x = Now(); if (seen < 0 && x != was) { seen = now; then = x; } if (!harm && Glows()) { if (lit < 0 && Lit() != dim) lit = now; if (blow >= 0) { gap = Solid() > solid ? 0 : gap + Time.deltaTime; dark = Mathf.Max(dark, gap); } } yield return null; }
                    float end = Time.time - t0, due = Mathf.Max(act, effect); /* a picture stops the clock for a moment, so it comes last */ if (seen >= 0 && shots < 8) { shots++; yield return Shot("buff" + id); } bool good = over && (harm ? blow >= 0 && seen >= blow - 0.05f : seen >= due - 0.05f); shown++; if (tops != Tops()) Note($"the strength changes at most: {tops} -> {Tops()}"); string flash = string.Join(",", all4.Where(e => e.Kind == BattleEventKind.Effect).Select(e => e.Row.S("EF1")).Distinct()); if (!good && seen >= 0) early++; if (!harm) extra = Mathf.Max(extra, end - due); string line = $"{kind} {id} {name} by {me.Name}{(harm ? $" against the enemy, the blow at {blow:0.00}" : "")}{(flash.Length > 0 ? " with " + flash : "")}, for {reach}: {string.Join(",", gives.Select(e => e.Id).Distinct())}; {was} -> {then} after {seen:0.00} s; the action ends at {act:0.00}, the effects at {effect:0.00} ({running}), all at {end:0.00}"; if (seen < 0) Note("no sign: " + line); else Expect(good, line); if (!harm && Glows()) Expect(lit >= 0 && Mathf.Abs(lit - blow) < 0.15f && dark < 0.05f, $"{kind} {id} {name}: the blow at {blow:0.00}, its light at {lit:0.00}, after the blow nothing is to be seen for {dark:0.00} s"); if (b.Rules.Over) break;
                    if (!harm && !foe && seen >= 0 && twice < 8)
                    {
                        /* once more on top of it: what is replaced goes and comes in one moment */ twice++; string All4() => Now() + " with light " + Lit(); string full = All4(), odd = ""; float off = 0, most4 = 0; over = false; IEnumerator Again() { yield return b.Try(q => { foreach (Fighter f in q.All) { f.Mp = f.MaxMp; f.Rage = 100; f.Gauge = 0; } for (int i = 1; i <= 5; i++) if (kind == "Stunt" && r.I("SCP_ID_" + i) is int need && need != 0) _g.State.Give(need, r.I("SCP_ID_" + i + "_NUMBER")); if (thing) _g.State.Give(id, 1); q.BeginTurn(me); if (thing) q.UseItem(me, id, on); else q.Cast(me, r, magic, on); }, null); over = true; } StartCoroutine(Again()); float till = Time.time + 40;
                        while (!over && Time.time < till) { if (All4() != full) odd = All4(); off = !Glows() || Solid() > solid ? 0 : off + Time.deltaTime; most4 = Mathf.Max(most4, off); yield return null; } Expect(over && odd.Length == 0 && most4 < 0.05f, $"{kind} {id} {name} once more: {full}, then {(odd.Length == 0 ? "the same all the time" : odd)}, nothing to be seen for {most4:0.00} s"); if (b.Rules.Over) break;
                        /* another guard on top of it: the light of the old one goes and that of the new one comes in one moment, and so do their signs */ Row next = kind != "Stunt" || !Glows() ? null : new[] { 5520, 5522 }.Where(i => i != id).Select(i => t.Find("Stunt", i)).FirstOrDefault();
                        if (next != null)
                        {
                            string way = ""; off = most4 = 0; over = false; IEnumerator Other() { yield return b.Try(q => { foreach (Fighter f in q.All) { f.Mp = f.MaxMp; f.Rage = 100; f.Gauge = 0; } q.BeginTurn(me); q.Cast(me, next, false, me); }, null); over = true; } StartCoroutine(Other()); till = Time.time + 40;
                            while (!over && Time.time < till) { string x = b.SignsOf(me) + "/" + b.LightsOf(me); if (!way.EndsWith(x)) way += " " + x; off = Solid() > solid ? 0 : off + Time.deltaTime; most4 = Mathf.Max(most4, off); yield return null; } Expect(over && most4 < 0.05f && way.Trim().Split((char)32).All(x => x.EndsWith("/1") && !x.StartsWith("0")), $"{name}, then {next.S("NAME")}: signs and lights{way}, nothing to be seen for {most4:0.00} s"); if (b.Rules.Over) break;
                        }
                    }
                }
                if (gives == null || gives.Count == 0) none.Add(id.ToString()); if (b.Rules.Over) { Debug.LogError("the fight is over"); break; }
            }
            Time.timeScale = 1; CombatAids.Floor = 0; Note("without a state: " + string.Join(" ", none)); Note($"{shown} shown, {early} took hold too early, at most {extra:0.00} s from the end of the show to the end of the turn"); /* whoever has turned to a companion turns back again, a large monster takes most of a second for it */ Expect(shown > 0 && extra < 1f, "something was shown, and nobody waits for the state"); Finish();
        }
    }
}

