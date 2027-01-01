// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the feet: whoever walks or runs must not slide with the foot that stands.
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
        sealed class Lane
        {
            public Actor A; public Gait G; public float Speed, Turn; public bool Orders; static List<Vector3>[] Two() => new[] { new List<Vector3>(), new List<Vector3>() }; public readonly List<Vector3>[] Tip = Two(), Heel = Two(), Knee = Two(); public readonly List<bool>[] On = { new List<bool>(), new List<bool>() }; public float Drop; public int Told, Early; public bool Fits = true;
            /// How far a standing foot has gone over the ground, on average and at most, for every step after the given picture.
            public (float all, float most, int n) Slide(int from, Func<int, int, bool> stands)
            {
                float all = 0, most = 0; int n = 0; for (int k = 0; k < 2; k++) for (int i = from; i < Tip[k].Count; i++)
                {
                    if (!stands(k, i)) continue; int j = i; while (j + 1 < Tip[k].Count && stands(k, j + 1)) j++; if (j - i >= 2 && (i > from || !stands(k, i - 1)) && j + 1 < Tip[k].Count) { Vector3 d = Tip[k][j] - Tip[k][i]; d.y = 0; float m = d.magnitude; all += m; most = Mathf.Max(most, m); n++; } i = j;
                }
                return (n > 0 ? all / n : 0, most, n);
            }
            public readonly List<float> Time = new List<float>(), Sunk = new List<float>(); public readonly List<Vector3> Body = new List<Vector3>(); public readonly List<Vector3>[] Hip = Two(); public string Trace(int i) { string s = $"   {Time[i]:0.000} sinks {Sunk[i]:0.0}"; for (int k = 0; k < 2; k++) { Vector3 t = Tip[k][i] - Body[i], h = Heel[k][i] - Body[i], q = Hip[k][i] - Body[i], n = Knee[k][i]; s += $" | {(On[k][i] ? (char)42 : (char)32)} tip {t.y:0.0} {t.z:0.0} heel {h.y:0.0} {h.z:0.0} hip {q.y:0.0} {q.z:0.0} reach {Vector3.Distance(q, h) / (Vector3.Distance(q, n) + Vector3.Distance(n, h)):0.000} jerk {(Knee[k][i + 1] - 2 * n + Knee[k][i - 1]).magnitude:0.0}"; } return s; }
            /// The hardest jerk of a joint, seen from the body.
            public float Jerk(List<Vector3>[] l, int from) { float m = 0; for (int k = 0; k < 2; k++) for (int i = from + 1; i + 1 < l[k].Count; i++) m = Mathf.Max(m, (l[k][i + 1] - 2 * l[k][i] + l[k][i - 1]).magnitude); return m; }
            /// The whole sole is near the ground, whatever the steps are said to be.
            public bool Flat(int k, int j) => j >= 0 && Tip[k][j].y - A.transform.position.y < G.Legs[k].Low + 1.2f * G.Unit && Heel[k][j].y - A.transform.position.y < G.Legs[k].Heel + 1.2f * G.Unit; public bool Stand(int k, int j) => j >= 0 && On[k][j];
        }
        /// Every way to walk that the given people have.
        List<(string id, string act, float speed, float tempo, bool orders)> Walks(string[] ids)
        {
            var cases = new List<(string id, string act, float speed, float tempo, bool orders)>(); var none = new List<string>(); int feet = 0; foreach (string id in ids)
            {
                ActorModel m = ActorModel.Load(id); if (m == null || Array.Exists(ActorModel.FeetOf(m.Clump), x => x < 0)) continue; bool hero = id.Length == 3 && string.CompareOrdinal(id, "101") >= 0 && string.CompareOrdinal(id, "107") <= 0; feet++; foreach (string act in new[] { "C02", "C03", "Z02" })
                {
                    ActionClip c = m.Clip(act); if (c == null) continue; if (c.Walk(m.Clump) == null) { none.Add(id + act); continue; } if (act == "C02") { cases.Add((id, act, Actor.WalkSpeed, 1, true)); cases.Add((id, act, 40, 1, false)); cases.Add((id, act, -Actor.BackSpeed, 1, true)); } else if (act == "C03") { cases.Add((id, act, Actor.RunSpeed, 1, true)); if (hero) cases.Add((id, act, Actor.RunSpeed * 1.5f, 1.4f, false)); } else { cases.Add((id, act, 50, 1, false)); cases.Add((id, act, 120, 1, false)); cases.Add((id, act, 460, 1, false)); }
                }
            }
            Note($"{feet} have feet, {cases.Count} ways to walk; without steps of their own: {string.Join(" ", none)}"); return cases;
        }
        /// -evens 2716,2716 [-times 6] [-level 40] [-progress 10602]: the same fights with the steps of the original and with those of now have to take as long for as many turns. The dice fall alike, but not every fight goes the same way.
        IEnumerator EvensTest()
        {
            yield return Ready("M02/1", int.Parse(Arg("-progress") ?? "10602"), int.Parse(Arg("-level") ?? "40")); int times = int.Parse(Arg("-times") ?? "6"); float[] all = new float[2];
            for (int seed = 1; seed <= times; seed++)
            {
                var took = new float[2]; var turns = new int[2]; var ends = new bool[2]; for (int plain = 1; plain >= 0; plain--)
                {
                    BattleView.Seed = seed; Footwork.Off = plain == 1; for (int i = 0; i < 4; i++) _g.Party.Restore(i); var s = new BattleSetup { Stage = "M02A", First = 1, CanLose = true }; foreach (string m in Arg("-evens").Split((char)44)) s.Monsters.Add(int.Parse(m)); Time.captureDeltaTime = 1 / 20f; _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) { if (_g.Battle.Opening) _g.AutoConfirm = true; yield return null; } BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); continue; } Battle rules = b.Rules; float from = Time.time, last = from, end = Time.realtimeSinceStartup + 60;
                    while (_g.Battle != null && Time.realtimeSinceStartup < end) { if (!b.Auto) b.ToggleAuto(); foreach (Fighter f in rules.Party) f.Hp = f.MaxHp; if (!rules.Over) last = Time.time; if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } took[plain] = last - from; turns[plain] = rules.Party.Concat(rules.Enemies).Sum(f => f.TurnCount); ends[plain] = _g.Battle == null; Time.captureDeltaTime = 0; yield return new WaitForSeconds(0.3f);
                }
                all[0] += took[0]; all[1] += took[1]; Expect(ends[0] && ends[1] && (turns[0] != turns[1] || Mathf.Abs(took[0] - took[1]) < 0.1f * took[1] + 1), $"fight {seed}: {turns[1]} turns in {took[1]:0.0} s before, {turns[0]} in {took[0]:0.0} s now{(ends[0] && ends[1] ? "" : ", no end")}");
            }
            BattleView.Seed = null; Footwork.Off = false; Note($"all fights: {all[1]:0} s before, {all[0]:0} s now"); Finish();
        }
        /// -slides all or 101,103 [-part 0/4] [-rough 1: pictures of uneven length] [-turn 90: round a bend]: two of each walk side by side, one as in the original.
        IEnumerator SlidesTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); int[] part = (Arg("-part") ?? "0/1").Split((char)47).Select(int.Parse).ToArray(); bool rough = Arg("-rough") != null; float bend = float.Parse(Arg("-turn") ?? "0"); string asked = Arg("-slides");
            var ids = asked != "all" ? asked.Split((char)44) : GameData.Archive("palactor.cpk").ListFiles().Where(f => f.EndsWith(".dff", StringComparison.OrdinalIgnoreCase)).Select(f => f.Split((char)92, (char)47)).Where(p => p.Length == 2 && p[1].Length == p[0].Length + 4 && p[1].StartsWith(p[0], StringComparison.OrdinalIgnoreCase)).Select(p => p[0].ToUpperInvariant()).Distinct().OrderBy(x => x).ToArray();
            var cases = Walks(ids.Where((x, i) => i % part[1] == part[0]).ToArray()); var dice = new System.Random(5); var root = new GameObject("slides").transform; root.position = new Vector3(0, 9000, 0); float was = 0, now = 0; var sums = new float[4]; float Sum(int i, float x) { sums[i] += x; return x; } int bad = 0, count = 0, loose = 0;
            for (int at = 0; at < cases.Count; at += 14)
            {
                var lanes = new List<Lane>(); for (int i = at; i < cases.Count && i < at + 14; i++) for (int plain = 1; plain >= 0; plain--)
                {
                    var c = cases[i]; Actor a = Actor.Create(c.id, root, "slide"); a.Work.Plain = plain == 1; a.Place(root.position + new Vector3((i - at) * 300, 0, plain * 3000), 0); a.Tempo = c.tempo; var l = new Lane { A = a, G = a.Model.Clip(c.act).Walk(a.Model.Clump), Speed = c.speed, Orders = c.orders && bend == 0, Turn = bend }; a.Foot = left => { l.Told++; if ((l.A.Work.Plain || l.A.Work.Tells) && !l.G.Down(l.G.Legs[left ? 0 : 1], a.ActionTime)) l.Early++; }; lanes.Add(l);
                }
                Time.captureDeltaTime = 1 / 60f; yield return null; yield return null; for (int i = 0; i < lanes.Count; i++) { Lane l = lanes[i]; string act = cases[at + i / 2].act; if (l.Orders) l.A.MoveTo(l.A.transform.position + Vector3.forward * Mathf.Sign(l.Speed) * 5000, act == "C03", l.Speed < 0); else l.A.Play(act); }
                for (int n = 0; n < 210; n++)
                {
                    if (rough) Time.captureDeltaTime = 1 / (25f + 120 * (float)dice.NextDouble()); foreach (Lane l in lanes) if (!l.Orders) { if (l.Turn != 0) l.A.Face(l.A.Yaw + l.Turn * Time.captureDeltaTime); l.A.transform.position += l.A.transform.forward * l.Speed * Time.captureDeltaTime; } yield return null;
                    foreach (Lane l in lanes) { l.Time.Add(l.A.ActionTime); l.Sunk.Add(l.A.Work.Drop); l.Body.Add(l.A.transform.position); for (int k = 0; k < 2; k++) l.Hip[k].Add(l.A.Frame(l.G.Legs[k].Hip).position); if (n > 40) { l.Drop = Mathf.Max(l.Drop, l.A.Work.Drop); l.Fits &= l.A.Work.Plain || l.A.Work.Fits; } for (int k = 0; k < 2; k++) { Gait.Leg g = l.G.Legs[k]; l.Tip[k].Add(l.A.Frame(g.Tip).position); l.Heel[k].Add(l.A.Frame(g.Ankle).position); l.Knee[k].Add(l.A.Frame(g.Knee).position - l.A.transform.position); l.On[k].Add(l.G.Stands(g, l.A.ActionTime) >= 0); } }
                }
                /* and then they stop */ float[] strides = lanes.Select(l => l.A.Work.Stretch).ToArray(); var after = lanes.Select(l => new[] { new List<Vector3>(), new List<Vector3>() }).ToArray(); foreach (Lane l in lanes) if (l.Orders) l.A.MoveTo(l.A.transform.position + Vector3.forward * Mathf.Sign(l.Speed) * 0.05f, false, l.Speed < 0); else l.A.Play(l.A.Idle); for (int n = 0; n < 40; n++) { yield return null; for (int i = 0; i < lanes.Count; i++) for (int k = 0; k < 2; k++) after[i][k].Add(lanes[i].A.Frame(lanes[i].G.Legs[k].Tip).position); }
                /* how far a foot moves while it is on the ground */ float Slips(Lane l, List<Vector3>[] feet, int to) { float all = 0, size = l.G.Unit * l.A.transform.lossyScale.y; for (int k = 0; k < 2; k++) { float low = l.Tip[k].Min(q => q.y) + 1.2f * size; for (int n = 1; n < to && n < feet[k].Count; n++) { Vector3 p = feet[k][n - 1], q = feet[k][n]; if (p.y < low && q.y < low) all += new Vector2(q.x - p.x, q.z - p.z).magnitude; } } return all; }
                for (int i = 0; i < lanes.Count; i += 2)
                {
                    Lane o = lanes[i], w = lanes[i + 1]; var c = cases[at + i / 2]; float u = w.G.Unit, own = w.G.Pace, far = Mathf.Max(0.01f, strides[i + 1]); var a = o.Slide(40, o.Stand); var b = w.Slide(40, w.Stand); var a2 = o.Slide(40, o.Flat); var b2 = w.Slide(40, w.Flat);
                    bool ok = !w.Fits || b.n > 0 && (b.most < (bend != 0 || rough ? 2.5f : 1) * u || /* as far as the legs reach */ w.Drop > 4.9f * u * w.A.transform.lossyScale.y && b.all < (bend != 0 ? 0.3f : 0.2f) * a.all); count++; if (!ok) bad++; if (!w.Fits) loose++; else { was += a.all; now += b.all; } string s = $"{c.id} {c.act} {c.speed:0}: slides {a.all:0.0} ({a.most:0.0}) -> {b.all:0.0} ({b.most:0.0}) in {b.n} steps, flat {a2.all:0.0} ({a2.most:0.0}) -> {b2.all:0.0} ({b2.most:0.0}), from the start {o.Slide(0, o.Stand).most:0.0} -> {w.Slide(0, w.Stand).most:0.0}, begins {Sum(0, Slips(o, o.Tip, 20)):0.0} -> {Sum(1, Slips(w, w.Tip, 20)):0.0}, stops {Sum(2, Slips(o, after[i], 40)):0.0} -> {Sum(3, Slips(w, after[i + 1], 40)):0.0}; own pace {own:0}, steps {far:0.00} as long, {Mathf.Abs(c.speed) / own / far:0.00} as quick, sinks {w.Drop:0.0}, knee {o.Jerk(o.Knee, 40):0.0} -> {w.Jerk(w.Knee, 40):0.0}, told {w.Told} early {w.Early}, unit {u:0.00}{(w.Fits ? "" : ", too fast or slow")}"; if (ok) Note(s); else Debug.LogError("wrong: " + s);
                }
                if (Arg("-trace") != null) foreach (Lane l in lanes) { var c = cases[at + lanes.IndexOf(l) / 2]; if ($"{c.act}{c.speed:0}" != Arg("-trace")) continue; Note($"-- {c.id} {c.act} {c.speed:0} {(l.A.Work.Plain ? "before" : "now")}"); for (int i = 100; i < 170 && i < l.Tip[0].Count; i++) Note(l.Trace(i)); }
                foreach (Lane l in lanes) Destroy(l.A.gameObject); yield return null;
            }
            Time.captureDeltaTime = 0; int sure = Mathf.Max(1, count - loose); Note($"{count} ways: {bad} slide, {loose} too fast or slow for their legs; on average {was / sure:0.0} before, {now / sure:0.00} now; when they begin {sums[0] / Mathf.Max(1, count):0.0} before, {sums[1] / Mathf.Max(1, count):0.0} now, when they stop {sums[2] / Mathf.Max(1, count):0.0} before, {sums[3] / Mathf.Max(1, count):0.0} now"); Expect(count > 0, "somebody walked"); Finish();
        }
    }
}
