// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Skills and effects in a fight: the pictures of the party, where effects lie and how large they are, how near one runs up, how somebody falls; and what a step raises in the field.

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
        int Beast(string model) => _g.Party.Tables.Index("Monster").First(x => x.Value.S("MA_MODEL") == model).Key;
        /// A fight that waits for an order.
        IEnumerator Stand(Action<BattleView> told, params int[] foes)
        {
            var s = new BattleSetup { Stage = "M02A", CanLose = true }; s.Monsters.AddRange(foes); _g.Fight(s, r => { }); float end = Time.realtimeSinceStartup + 60; while ((_g.Battle == null || !_g.Battle.Ready || _g.Battle.Waiting != "command") && Time.realtimeSinceStartup < end) { if (_g.Battle != null && _g.Battle.Opening) _g.AutoConfirm = true; if (_g.Battle?.Rules != null) foreach (Fighter f in _g.Battle.Rules.Party) f.Hp = f.MaxHp; yield return null; }
            BattleView b = _g.Battle; if (b == null || b.Waiting != "command") { Debug.LogError("no fight"); yield break; } foreach (Fighter f in b.Rules.All) f.Gauge = 0; Fresh(b); yield return b.Try(r => { }, null); yield return Wait(2); told(b);
        }
        static void Fresh(BattleView b) { foreach (Fighter f in b.Rules.All) if (f.Hp > 0) { f.Hp = f.MaxHp; f.Mp = f.MaxMp; f.Rage = 100; } }
        static void Strong(Fighter f) { f.Base.Main[0] = 90000; f.Rebuild(); f.Hp = f.MaxHp; }
        /// Every effect of the fight, as it was in the first picture that had it.
        sealed class Spied { public string Name; public Vector3 At; public float Size, When; public Quaternion Way; } readonly List<Spied> _spied = new List<Spied>(); readonly HashSet<EffectView> _known = new HashSet<EffectView>(); bool _spies;
        IEnumerator Spy() { _spies = true; while (_spies) { foreach (EffectView v in FindObjectsByType<EffectView>(FindObjectsInactive.Exclude)) if (_known.Add(v)) _spied.Add(new Spied { Name = v.name.Replace("effect ", ""), At = v.transform.position, Size = v.transform.localScale.x, When = Time.time, Way = v.transform.rotation }); yield return new WaitForEndOfFrame(); } }
        List<Spied> Seen(string name) => _spied.Where(x => x.Name == name).ToList(); static float Across(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); } static float Told(BattleView b, int from, string what) { for (int i = from; i < b.Said.Count; i++) if (b.Said[i].StartsWith(what, StringComparison.Ordinal)) return b.SaidAt[i]; return -1; }

        /// The pictures of the party: black for the fallen, two colours in turn for the weak, else the colour of the poison.
        IEnumerator Faces()
        {
            BattleView b = null; yield return Stand(x => b = x, 2505, 2505); if (b == null) yield break; List<Fighter> we = b.Rules.Party.ToList(); Fighter foe = b.Rules.Enemies[0]; Strong(foe); string Of(int i) => ColorUtility.ToHtmlStringRGB(b.ShadeOf(i)); const string White = "FFFFFF", Black = "000000"; string All() => string.Join(" ", we.Select((f, i) => Of(i)));
            Expect(we.Select((f, i) => Of(i)).All(x => x == White), "everybody is well: " + All()); string[] poison = { "6B91EB", "E68264", "CD96E6", "A1D290", "C89040" };
            for (int k = 0; k < 5; k++) { int id = 17006 + k; yield return b.Try(r => r.Skills.Apply(we[0], id, foe), null); yield return Wait(2); Expect(we[0].Status[0] == k + 1 && Of(0) == poison[k] && Of(1) == White, $"poison {we[0].Status[0]}: {All()}"); if (k == 1) yield return Shot("poisoned"); yield return b.Try(r => r.Skills.Remove(we[0], e => e.Skill.I("ID") == id), null); yield return Wait(2); Expect(Of(0) == White, "the poison is gone: " + All()); }
            we[1].Hp = (int)(we[1].MaxHp * 0.2f); we[2].Hp = (int)(we[2].MaxHp * 0.2f) + 2; yield return b.Try(r => { }, null); yield return Wait(2); var got = new List<string>(); for (float t = 0; t < 2.2f; t += Time.deltaTime) { string c = Of(1); if (got.Count == 0 || got[got.Count - 1] != c) got.Add(c); yield return null; } Expect(got.All(x => x == "9391CA" || x == "D1CEE9") && got.Count >= 4 && got.Count <= 6 && Of(2) == White, $"the weak one changes: {string.Join(",", got)}, just above: {Of(2)}"); yield return Shot("weak"); Fresh(b);
            /* the fall itself: black with the number, not before */ we[0].Hp = 1; yield return b.Try(r => { }, null); int from = b.Said.Count; float black = -1; yield return b.Try(r => { for (int i = 0; i < 20 && we[0].Hp > 0; i++) r.Attack(foe, we[0]); }, () => { if (black < 0 && Of(0) == Black) black = Time.time; foreach (int i in new[] { 1, 2 }) if (we[i].Hp > 0 && we[i].Hp < we[i].MaxHp / 2) we[i].Hp = we[i].MaxHp; return null; }); float number = Told(b, from, "number " + we[0].Name + " -"), falls = Told(b, from, "falls " + we[0].Name); yield return Wait(3); Expect(we[0].Dead && falls > 0 && black >= number - 0.01f && Mathf.Abs(black - falls) < 0.7f && Of(0) == Black && Of(1) != Black && Of(2) != Black, $"{we[0].Name} has fallen: number {number:0.00}, falls {falls:0.00}, black {black:0.00}: {All()}"); yield return Shot("fallen");
            yield return b.Try(r => r.Raise(we[0]), null); yield return Wait(2); Expect(Of(0) != Black, "raised: " + All()); Fresh(b); yield return b.Try(r => { }, null); yield return Wait(2); Expect(Of(0) == White, "well again: " + All()); yield return Shot("raised");
            if (b.CanSwap) { we[1].Hp = 1; yield return b.Try(r => { }, null); yield return Wait(2); b.Swap(1); yield return Till(() => b.Rules.Party[1] != we[1], 6); yield return new WaitForSeconds(1.2f); Expect(b.Rules.Party[1] != we[1] && Of(1) == White, $"{b.Rules.Party[1].Name} comes for the weak one: {All()}"); yield return Shot("exchanged"); } else Note("nobody waits outside"); yield return Beat();
        }
        /// Where the effects of a fight lie and how large they are.
        IEnumerator Sizes()
        {
            BattleView b = null; yield return Stand(x => b = x, 2505, Beast("B03"), 2505); if (b == null) yield break; List<Fighter> we = b.Rules.Party.ToList(), foes = b.Rules.Enemies.ToList(); foreach (Fighter f in foes) { Strong(f); Note($"  {f.Name}: round {b.BodyOf(f).Radius:0}, tall {b.BodyOf(f).Height:0}"); } Fighter me = we[0], big = foes[1]; StartCoroutine(Spy()); yield return Wait(2); _spied.Clear(); float Wide(Fighter f) => f.IsPlayer ? 1 : b.BodyOf(f).Radius * 0.025f;
            yield return b.Try(r => { r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.FendOff, Actor = big, Target = me }); r.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.FendOff, Actor = me, Target = big }); }, null); yield return Wait(2); List<Spied> l = Seen("EFF4"); Expect(l.Count == 1 && Across(l[0].At, b.BodyOf(big).transform.position) < 5, $"the light of a parry: {l.Count}, only at the monster");
            foreach (int id in new[] { 3087, 3089 })
            {
                var item = _g.Party.Tables.Find("Property", id); string name = item.S("PA_NAME"); _spied.Clear(); int thrown = b.Thrown, shots = 0; float yaw = -1; b.Rules.Bag.Add(id, 1); Fresh(b); bool all = item.I("TARGET") >= 3, rain = item.I("PA_ATK_TYPE") != 0; int from = b.Said.Count;
                yield return b.Try(r => r.UseItem(me, id, foes[0]), () => { Actor o = b.Ground.GetComponentsInChildren<Actor>().FirstOrDefault(x => x.name == name); if (o != null && yaw < 0) yaw = Mathf.Abs(Mathf.DeltaAngle(o.Yaw, 0)); return shots == 0 && Seen("EFF14").Count > 0 && shots++ == 0 ? Shot("item_" + id) : null; }); l = Seen("EFF14"); List<Fighter> on = all ? foes : foes.Take(1).ToList();
                Expect(l.Count == on.Count && on.All(f => l.Any(s => Mathf.Abs(s.Size - Wide(f)) < 0.01f && Across(s.At, b.BodyOf(f).transform.position) < b.BodyOf(f).Radius)), $"{name}: {l.Count} hits for {on.Count}, sizes {string.Join(", ", l.Select(s => s.Size.ToString("0.00")))}, wanted {string.Join(", ", on.Select(f => Wide(f).ToString("0.00")))}");
                List<Spied> area = Seen("EFF15"), hand = Seen("EFF13"); if (rain) Expect(area.Count == 1 && Across(area[0].At, BattleView.Middle(false)) < 1 && b.Thrown == thrown, $"{name}: its rain falls on the middle of the others: {string.Join(", ", area.Select(s => s.At))}"); else Expect(b.Thrown == thrown + 1 && yaw >= 0 && yaw < 1 && hand.Count == 1 && area.Count == 0, $"{name}: thrown {b.Thrown - thrown}, turned {yaw:0}");
            }
            /* the ring under the one who is aimed at */ var choose = typeof(BattleView).GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Instance); var bodies = (IDictionary)typeof(BattleView).GetField("_bodies", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(b); foreach (Fighter f in new[] { foes[0], big, me }) { _spied.Clear(); choose.Invoke(b, new[] { bodies[f] }); yield return Wait(3); l = Seen("pick"); Expect(l.Count == 1 && Mathf.Abs(l[0].Size - Wide(f)) < 0.01f, $"the ring under {f.Name}: {string.Join(", ", l.Select(s => s.Size.ToString("0.00")))} of {Wide(f):0.00}"); yield return new WaitForSeconds(0.4f); yield return Shot("ring_" + f.Id); } choose.Invoke(b, new object[] { null });
            _spies = false; yield return Beat();
        }
        /// How near one runs up before the blow, and where the others look.
        IEnumerator RunsUp()
        {
            foreach (int[] kinds in new[] { new[] { 2505, Beast("B03") }, new[] { Beast("B14") } })
            {
                BattleView b = null; yield return Stand(x => b = x, kinds); if (b == null) yield break; List<Fighter> we = b.Rules.Party.ToList(), foes = b.Rules.Enemies.ToList(); foreach (Fighter f in foes) Strong(f);
                IEnumerator One(Fighter a, Fighter t)
                {
                    Fresh(b); foreach (Fighter f in b.Rules.All) f.Gauge = 0; int from = b.Said.Count, shots = 0; b.Aims.Clear(); Transform A = b.BodyOf(a).transform, T = b.BodyOf(t).transform; float near = Across(A.position, T.position), start = near, want = Mathf.Clamp(b.BodyOf(t).Radius + 10, 70, 190); bool Struck() => Told(b, from, "blow") > 0;
                    yield return b.Try(r => { r.BeginTurn(a); r.Attack(a, t); }, () => { if (!Struck()) { near = Mathf.Min(near, Across(A.position, T.position)); return null; } return shots++ == 0 && (t.Boss || a.Boss) ? Shot($"reach_{a.Id}_{t.Id}") : null; }); string aim = b.Aims.FirstOrDefault() ?? "none"; float off = aim == "none" ? 999 : float.Parse(aim.Substring(aim.LastIndexOf((char)32) + 1), System.Globalization.CultureInfo.InvariantCulture);
                    if (a.Ranged) Expect(Mathf.Abs(near - start) < 1 && off < 1.5f, $"{a.Name} stays and looks at {(a.AttacksAll ? "the middle" : t.Name)}: {aim}"); else Expect(Mathf.Abs(near - Mathf.Min(want, start)) < 3 && off < 1.5f, $"{a.Name} runs up to {t.Name}: {near:0.0} of {want:0.0}, {aim}");
                }
                foreach (Fighter a in we) foreach (Fighter t in foes) yield return One(a, t); foreach (Fighter a in foes) foreach (Fighter t in we) yield return One(a, t); yield return Beat();
            }
        }
        /// How somebody falls: together when one blow does it, a monster fades away afterwards, and the fight does not wait for that.
        IEnumerator Falling()
        {
            BattleView b = null; yield return Stand(x => b = x, 2505, 2505, 2505); if (b == null) yield break; List<Fighter> we = b.Rules.Party.ToList(), foes = b.Rules.Enemies.ToList(); foreach (Fighter f in foes) Strong(f); Fighter me = we[0]; StartCoroutine(Spy()); yield return Wait(2); _spied.Clear(); int Row() => _g.Party.Tables.Index("Magic").First(x => x.Value.I("TARGET") == 4 && x.Value.I("AI_CMD_TYPE") == 0 && x.Value.I("FELEMENTS") >= 0 && x.Value.I("CONSUMED_MP") > 0).Key; int spell = Row();
            /* one falls to a blow; the next one strikes while that one still lies there */ foes[0].Hp = 1; int from = b.Said.Count, shots = 0; yield return b.Try(r => { }, null); yield return b.Try(r => { r.BeginTurn(me); for (int i = 0; i < 20 && foes[0].Hp > 0; i++) r.Attack(me, foes[0]); }, () => b.Fallen > 0 && shots++ == 0 ? Shot("falls") : null); float free = Time.time; int then = b.Said.Count; bool lay = b.Fallen > 0; yield return b.Try(r => { r.BeginTurn(we[1]); r.Attack(we[1], foes[1]); }, null); yield return Till(() => b.Fallen == 0, 9); float falls = Told(b, from, "falls " + foes[0].Name), gone = Told(b, from, "gone " + foes[0].Name), blow = Told(b, then, "blow"); List<Spied> l = Seen("EFF6");
            Expect(foes[0].Dead && falls > 0 && gone - falls > 1.8f && gone - falls < 2.6f && !b.BodyOf(foes[0]).Visible, $"{foes[0].Name} falls and is gone after {gone - falls:0.00} s"); Expect(lay && blow > 0, $"the next blow {blow - falls:0.00} s after the fall, the fight went on after {free - falls:0.00} s"); Expect(l.Count == 1 && Mathf.Abs(l[0].Size - b.BodyOf(foes[0]).Radius * 0.025f) < 0.01f && Quaternion.Angle(l[0].Way, Quaternion.identity) < 1 && l[0].When - falls < 0.2f, $"its light: {l.Count}, size {(l.Count > 0 ? l[0].Size : 0):0.00}");
            /* a spell strikes the two others at once */ foreach (Fighter f in foes.Skip(1)) f.Hp = 1; Fighter who = we.First(f => !f.Dead); who.Magic.Add(spell); who.Mp = who.MaxMp; from = b.Said.Count; shots = 0; _spied.Clear(); var row = _g.Party.Tables.Find("Magic", spell); Note($"  spell {row.S("NAME")} {spell}, may {b.Rules.CanUseSkill(who, row, true)}"); yield return b.Try(r => { r.BeginTurn(who); r.Cast(who, row, true, foes[1]); }, () => b.Fallen > 1 && shots++ == 0 ? Shot("fall_together") : null);
            var at = new List<float>(); for (int i = from; i < b.Said.Count; i++) if (b.Said[i].StartsWith("falls ", StringComparison.Ordinal)) at.Add(b.SaidAt[i]); Expect(foes.All(f => f.Dead) && at.Count == 2 && at[1] - at[0] < 0.2f, $"two fall together: {string.Join(", ", at.Select(x => (x - at[0]).ToString("0.00")))}");
            float end = Time.time + 20; while (b != null && !b.Ends && Time.time < end) yield return null; Expect(b != null && b.Ends && b.Fallen == 0 && foes.All(f => !b.BodyOf(f).Visible), $"the end is told when all of them are gone: {b.Fallen} left"); yield return Shot("end"); _spies = false; yield return Beat();
        }
        /// What a step raises from every kind of ground of this scene, and what it costs.
        IEnumerator Feet()
        {
            SceneView s = _g.Scene; var found = new Dictionary<string, (Vector3 at, Vector3 way)>(); Vector3 c = _g.Player.transform.position; var spots = new List<Vector3> { c }; spots.AddRange(s.Monsters.Where(v => v.Actor != null).Select(v => v.At)); spots.AddRange(s.Objects.Select(o => o.Position)); if (Arg("-wide") != null) for (int x = -14; x <= 14; x++) for (int z = -14; z <= 14; z++) spots.Add(c + new Vector3(x * 160, 25, z * 160)); foreach (Vector3 p in spots.ToList()) for (int i = 0; i < 6; i++) spots.Add(p + Quaternion.Euler(0, i * 60, 0) * Vector3.forward * 220 + Vector3.up * 20);
            foreach (Vector3 p in spots) { float? g = s.Ground(p); if (!g.HasValue) continue; Vector3 q = new Vector3(p.x, g.Value, p.z); string sound = s.Step(q); if (sound == null || found.ContainsKey(sound)) continue; Vector3? to = Room(q, 110); if (to == null || s.Step(to.Value) != sound || s.Step((q + to.Value) / 2) != sound) continue; found[sound] = (q, (to.Value - q).normalized); } Expect(found.Count > 0, "grounds: " + string.Join(", ", found.Keys));
            foreach (var k in found)
            {
                string want = SceneView.Dust(k.Key); if (!Put(k.Value.at, k.Value.way)) continue; _g.Locked = false; yield return Wait(4); int was = _g.Dusts; Walk(k.Value.way); float end = Time.time + 2.5f; while (Time.time < end && _g.Dusts < was + 2 && (_g.Player.transform.position - k.Value.at).magnitude < 100) yield return null; yield return new WaitForSeconds(0.15f); int got = _g.Dusts - was; _g.AutoMove = null; if (s == null || _g.Scene != s) { Note("the way led out of the scene"); yield break; } /* the picture is of the place of the step: the leader has run on, or stands before it */ var body = _g.Player.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList(); foreach (Renderer r in body) r.enabled = false; EffectView last = FindObjectsByType<EffectView>(FindObjectsInactive.Exclude).FirstOrDefault(v => v.name.Contains("foot_") && !v.Finished); Vector3 near = (last != null ? last.transform.position : _g.Player.transform.position) + Vector3.up * 6; Time.timeScale = 0; _g.Rig.Fix(Clear(s, near, 90, 34), near); yield return Wait(4); yield return Shot($"step_{k.Key}_{(want.Length > 0 ? want : "none")}");
                /* the same moment without it: what it changes in the picture */ Color32[] with = _lastShot.GetPixels32(); var dust = FindObjectsByType<EffectView>(FindObjectsInactive.Exclude).Where(v => v.name.Contains("foot_") && !v.Finished).ToList(); foreach (EffectView v in dust) v.gameObject.SetActive(false); yield return Wait(2); yield return Shot($"step_{k.Key}_without"); foreach (EffectView v in dust) Destroy(v.gameObject); Color32[] without = _lastShot.GetPixels32(); int changed = 0; for (int i = 0; i < with.Length; i++) if (Mathf.Abs(with[i].r - without[i].r) + Mathf.Abs(with[i].g - without[i].g) + Mathf.Abs(with[i].b - without[i].b) > 9) changed++; Note($"  {k.Key}: {changed} points of the picture change, {dust.Count} at once"); if (want.Length > 0) Expect(changed > 200, $"{want} can be seen on {k.Key}"); foreach (Renderer r in body) if (r != null) r.enabled = true; Time.timeScale = 1; _g.Rig.Follow(); Expect(want.Length > 0 ? got >= 1 && _g.Dusted == want : got == 0, $"a step on {k.Key} raises {(got > 0 ? _g.Dusted : "nothing")} x{got}, wanted {(want.Length > 0 ? want : "nothing")}");
            }
            yield return new WaitForSeconds(5.5f); int left = FindObjectsByType<EffectView>(FindObjectsInactive.Exclude).Count(v => v.name.Contains("foot_")); Expect(left == 0, $"{left} of them are left"); foreach (string n in new[] { "foot_0", "foot_1", "foot_2" }) { var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 40; i++) EffectView.Create(n, s.transform, _g.Player.transform.position, Quaternion.identity, 1, 1)?.Loose(); Note($"  {n}: {w.Elapsed.TotalMilliseconds / 40:0.000} ms for one"); yield return new WaitForSeconds(3); }
        }
        /// -arts M02/1 [-parts faces,sizes,reach,falls,feet] [-team 0123]
        IEnumerator ArtsTest()
        {
            yield return Ready(Arg("-arts"), int.Parse(Arg("-progress") ?? "10602"), int.Parse(Arg("-level") ?? "40")); _g.Locked = false; yield return Wait(5); string parts = Arg("-parts") ?? "faces,sizes,reach,falls,feet"; if (parts.Contains("feet")) yield return Feet(); if (parts.Contains("faces")) yield return Faces(); if (parts.Contains("sizes")) yield return Sizes(); if (parts.Contains("reach")) yield return RunsUp(); if (parts.Contains("falls")) yield return Falling(); Finish();
        }
    }
}
