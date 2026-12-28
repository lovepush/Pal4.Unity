// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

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
        /// -repairs M03/1 -progress 10602 -parts title,story,fly,drag,map,blows,strength,flight: what has been put right on 2026-12-26.
        IEnumerator RepairsTest()
        {
            string[] parts = (Arg("-parts") ?? "strength").Split(','); bool Has(string p) => parts.Contains(p);
            if (Has("title")) yield return TitlePages();
            yield return Ready(Arg("-repairs"), int.Parse(Arg("-progress") ?? "10602")); if (Arg("-garb") == "1") for (int i = 0; i < 4; i++) _g.Garb(i, true); yield return Wait(5);
            if (Has("map")) yield return MapPart(); if (Has("look")) { yield return new WaitForSecondsRealtime(1.5f); yield return Shot("map"); Vector3 from = _g.Player.transform.position; _g.AutoMove = new Vector2(0, 1); yield return new WaitForSecondsRealtime(3); _g.AutoMove = null; yield return Wait(5); Note($"walked {(_g.Player.transform.position - from).magnitude:0}, map at {_g.GetComponent<Hud>()?.MapAt}"); yield return Shot("map_walked"); GameWindow w = GameWindow.Open<SystemWindow>(_g); yield return new WaitForSecondsRealtime(0.5f); yield return Shot("menu"); _g.CloseWindows(); yield return new WaitForSecondsRealtime(1); yield return Shot("map_again"); }
            if (Has("drag")) yield return DragPart();
            if (Has("fly")) yield return FlyPart();
            if (Has("story")) yield return StoryPart();
            if (Has("blows") || Has("strength")) yield return FightPart(Has("blows"), Has("strength"));
            if (Has("joint")) yield return JointPart(); if (Has("flight")) yield return FlightPart();
            Finish();
        }

        /// The pages of the title: the backdrop is to be seen beside every one of them.
        IEnumerator TitlePages()
        {
            float t0 = Time.realtimeSinceStartup; while (!_g.Ui.TitleOpen && Time.realtimeSinceStartup - t0 < 20) yield return null; Keep(); yield return new WaitForSecondsRealtime(1.5f); yield return Shot("title");
            IEnumerator Page(string name, Action open) { open(); yield return new WaitForSecondsRealtime(0.4f); yield return Shot(name); float dark = Darkest(); Expect(dark > 20, $"{name}: the backdrop shows, the darker side has {dark:0.0} of 255"); while (_g.Windows.Count > 0) _g.CloseWindows(); yield return Wait(2); }
            yield return Page("gallery", () => GameWindow.Open<GalleryWindow>(_g)); yield return Page("picture", () => { GameWindow.Open<GalleryWindow>(_g); Top.Tick(new Controls { Confirm = true }); }); yield return Page("films", () => GameWindow.Open<GalleryWindow>(_g, w => w.Films = true)); yield return Page("introduction", () => GameWindow.Open<IntroductionWindow>(_g)); yield return Page("staff", () => GameWindow.Open<IntroductionWindow>(_g, w => w.Staff = true)); yield return Page("load", () => GameWindow.Open<LoadWindow>(_g)); yield return Page("settings", () => GameWindow.Open<SettingsWindow>(_g));
        }
        /// The mean brightness of the darker one of the two sides, between the frame of the page and what it shows.
        float Darkest()
        {
            Texture2D t = _lastShot; if (t == null) return -1; Color32[] c = t.GetPixels32(); int w = t.width, h = t.height; float Mean(int x0, int y0, int x1, int y1) { double sum = 0; int n = 0; for (int y = y0; y < y1; y += 2) for (int x = x0; x < x1; x += 2) { Color32 p = c[y * w + x]; sum += Mathf.Max(p.r, Mathf.Max(p.g, p.b)); n++; } return (float)(sum / Mathf.Max(1, n)); }
            return Mathf.Min(Mean(w * 6 / 100, h * 3 / 10, w * 12 / 100, h * 7 / 10), Mean(w * 88 / 100, h * 35 / 100, w * 94 / 100, h * 7 / 10));
        }

        /// The small map has its picture in every case: closed on entering, opened later, after a fight, a page, loading, another window size.
        IEnumerator MapPart()
        {
            var hud = _g.GetComponent<Hud>(); IEnumerator See(string what) { yield return new WaitForSecondsRealtime(0.8f); yield return Shot("map_" + what); Color32[] c = _lastShot.GetPixels32(); int w = _lastShot.width, h = _lastShot.height, white = 0, n = 0; float k = h / 600f; var tones = new HashSet<int>(); for (int y = (int)(40 * k); y < (int)(195 * k); y++) for (int x = (int)(6 * k); x < (int)(168 * k); x++) { Color32 p = c[(h - 1 - y) * w + x]; n++; if (p.r > 248 && p.g > 248 && p.b > 248) white++; tones.Add(p.r >> 3 << 10 | p.g >> 3 << 5 | p.b >> 3); } Expect(white < n / 8 && tones.Count > 40, $"{what}: {100 * white / Mathf.Max(1, n)} of 100 dots of the map are white, {tones.Count} colours, map at {hud.MapAt}"); }
            IEnumerator Walk(float seconds) { _g.AutoMove = new Vector2(0, 1); yield return new WaitForSecondsRealtime(seconds); _g.AutoMove = null; yield return Wait(3); } string world = _g.Scene.World, variant = _g.Scene.Variant; int progress = _g.State.Shared[0]; void Key() => hud.Toggle();
            if ((Arg("-put") ?? "").Contains("map=0")) { yield return new WaitForSecondsRealtime(1); Key(); } yield return See("first"); if (Arg("-short") != null) yield break; yield return Walk(1.5f); yield return See("walked"); Key(); yield return new WaitForSecondsRealtime(0.6f); Key(); yield return See("again");
            Key(); yield return new WaitForSecondsRealtime(0.6f); yield return Fresh(world, variant, progress); _g.Safe = 1000; yield return new WaitForSecondsRealtime(0.8f); Key(); yield return See("closed_on_entering"); hud.Redress(); yield return See("dressed_again"); Key(); yield return new WaitForSecondsRealtime(0.6f); hud.Redress(); yield return new WaitForSecondsRealtime(0.3f); Key(); yield return See("dressed_while_closed");
            GameWindow.Open<SystemWindow>(_g); yield return new WaitForSecondsRealtime(0.4f); _g.CloseWindows(); yield return See("after_a_page"); _g.SaveGame(3); yield return Wait(3); _g.LoadGame(3); yield return null; while (_g.Loading) yield return null; yield return See("loaded");
            var s = new BattleSetup { Stage = "M02A", CanLose = true }; s.Monsters.Add(2500); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; if (_g.Battle != null) { foreach (Fighter f in _g.Battle.Rules.Enemies) f.Hp = 1; if (!_g.Battle.Auto) _g.Battle.ToggleAuto(); } Time.timeScale = 5; float end = Time.realtimeSinceStartup + 20; while (_g.Battle != null && Time.realtimeSinceStartup < end) { if (_g.Battle.Waiting.Length > 0 && _g.Battle.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; yield return See("after_a_fight");
            if (OnScreen) { foreach ((int x, int y) in new[] { (1600, 900), (1280, 720) }) { Screen.SetResolution(x, y, false); yield return new WaitForSecondsRealtime(1); yield return See($"window_{x}"); } foreach (string other in (Arg("-others") ?? "").Split(',').Where(o => o.Contains("/"))) { string[] o = other.Split('/'); yield return Fresh(o[0], o[1], progress); _g.Safe = 1000; yield return See(o[0] + o[1]); } }
        }

        /// The picture turns with the right button held, with a mouse that tells its way and with one that only tells its place.
        IEnumerator DragPart()
        {
            Devices(out Action back); Mouse m = InputSystem.AddDevice<Mouse>(); m.MakeCurrent(); Vector2 middle = new Vector2(Screen.width, Screen.height) * 0.5f;
            foreach (string kind in new[] { "way", "place", "wild" })
            {
                _g.Rig.Follow(); /* not at the end of its way */ _g.Rig.Pitch = 35; yield return Wait(5); float yaw = _g.Rig.Yaw, pitch = _g.Rig.Pitch; InputSystem.QueueStateEvent(m, new MouseState { position = middle }); yield return Wait(3);
                for (int i = 0; i <= 20; i++) { Vector2 at = middle + new Vector2(8, 3) * i; var s = new MouseState { position = at, delta = i == 0 || kind == "place" ? Vector2.zero : kind == "wild" ? new Vector2(30000, 20000) : new Vector2(8, 3) }.WithButton(MouseButton.Right); InputSystem.QueueStateEvent(m, s); yield return null; }
                yield return null; float turned = Mathf.DeltaAngle(yaw, _g.Rig.Yaw), tipped = _g.Rig.Pitch - pitch; InputSystem.QueueStateEvent(m, new MouseState { position = middle }); yield return Wait(4); float rest = Mathf.Abs(Mathf.DeltaAngle(yaw + turned, _g.Rig.Yaw)); Expect(Mathf.Abs(turned) > 20 && Mathf.Abs(turned) < 80 && Mathf.Abs(tipped) > 2 && rest < 1, $"right button, a mouse with its {kind}: turned {turned:0.0}, tipped {tipped:0.0}, afterwards {rest:0.0}"); _g.CloseWindows(); yield return Wait(3);
            }
            InputSystem.RemoveDevice(m); back();
        }

        /// Cranes and butterflies: they beat their wings, and they fly with the head in front.
        IEnumerator FlyPart()
        {
            if (Arg("-effect") != null) { EffectView.Create(Arg("-effect"), _g.Scene.transform, _g.Player.transform.position + _g.Player.transform.forward * 60, Quaternion.identity, 1); yield return Wait(3); }
            List<Actor> all = UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None).Where(a => a.Model != null && a.Model.Id[0] == '#').ToList(); Note($"{all.Count} creatures: {string.Join(", ", all.GroupBy(a => a.Model.Id).Select(g => g.Key + " x" + g.Count()))}"); Expect(all.Count > 0, "there are creatures"); Camera eye = _g.Rig.Camera;
            foreach (Actor a in all.Where(x => x.isActiveAndEnabled).GroupBy(x => x.Model.Id + x.GetComponentInParent<EffectView>()?.transform.position).Select(g => g.First()).Take(2))
            {
                Transform[] bones = a.GetComponentsInChildren<Transform>(); Quaternion[] was = bones.Select(b => b.localRotation).ToArray(); Vector3 from = a.transform.position; float beat = 0; for (float t = 0; t < 1.2f; t += Time.deltaTime) { for (int i = 1; i < bones.Length; i++) beat = Mathf.Max(beat, Quaternion.Angle(was[i], bones[i].localRotation)); yield return null; } Vector3 go = a.transform.position - from; Expect(beat > 3, $"{a.Model.Id} moves: joints up to {beat:0} degrees, flies {go.magnitude / 1.2f:0} a second, action {a.Action}, length {a.Model.Clip(a.Action)?.Animation.Duration:0.00}");
                Bounds box = default; bool any = false; foreach (Renderer r in a.GetComponentsInChildren<Renderer>()) { if (!any) box = r.bounds; else box.Encapsulate(r.bounds); any = true; } float size = Mathf.Max(5, box.size.magnitude); Vector3 way = go.sqrMagnitude > 1 ? go.normalized : a.transform.forward, side = Vector3.Cross(Vector3.up, way).normalized; Note($"  {box.size} at {box.center}, way {way}, own forward {a.transform.forward}, up {a.transform.up}");
                foreach ((string n, Vector3 d) in new[] { ("side", side), ("front", (way + side * 0.5f).normalized), ("above", (Vector3.up + side * 0.2f).normalized) }) for (int k = 0; k < 2; k++) { yield return new WaitForSeconds(0.25f); any = false; foreach (Renderer r in a.GetComponentsInChildren<Renderer>()) { if (!any) box = r.bounds; else box.Encapsulate(r.bounds); any = true; } Vector3 ahead = box.center + way * (go.magnitude / 1.2f * Time.deltaTime * 2); _g.Rig.Fix(ahead + d * size * 1.1f, ahead); yield return Shot($"{a.Model.Id.Substring(a.Model.Id.LastIndexOf('\\') + 1)}_{n}"); }
            }
            _g.Rig.Follow(); yield return Wait(3);
        }

        /// A story takes the monsters away while it plays and brings them back; loading shows the same ones.
        IEnumerator StoryPart()
        {
            string[] names = (Arg("-names") ?? "m02-01-01,m03-05-04").Split(','); string entry = Arg("-entry") ?? "func2001"; string Now() => string.Join(" ", _g.Scene.Monsters.Select(v => v.Data.Name + (v.Visible ? "+" : "-"))); bool Shown(string n) => _g.Scene.Monster(n)?.Visible == true;
            string before = Now(); Note("before: " + before); foreach (string n in names) Expect(Shown(n), n + " is there on the first visit"); if (!_g.Scripts.Push(_g.Scene.World, entry)) { Debug.LogError("no script " + entry); yield break; }
            float end = Time.realtimeSinceStartup + 70; bool away = false; int k = 0; Time.timeScale = 5; while (_g.Scripts.Busy && Time.realtimeSinceStartup < end) { away |= names.All(n => !Shown(n)); if (++k % 4 == 0) _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; yield return Wait(5); Expect(!_g.Scripts.Busy, "the scene is over"); Expect(away, "no monsters during the scene");
            string after = Now(); Note("after: " + after); foreach (string n in names) Expect(Shown(n), n + " is there after the scene"); _g.SaveGame(3); yield return Wait(3); string place = _g.Scene.World + "/" + _g.Scene.Variant; _g.LoadGame(3); yield return null; while (_g.Loading) yield return null; yield return Wait(10); string loaded = Now(); Expect(place == _g.Scene.World + "/" + _g.Scene.Variant && loaded == after, "the same monsters after loading: " + loaded);
        }

        IEnumerator FightPart(bool blows, bool strength)
        {
            var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; foreach (string m in (Arg("-monsters") ?? "2505,2505").Split(',')) s.Monsters.Add(int.Parse(m)); foreach (int id in new[] { 3000, 3029, 3030 }) _g.State.Give(id, 9); _g.State.Money = 100000; _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; }
            float lim = Time.time + 40; while (_g.Battle == b && b.Waiting != "command" && Time.time < lim) yield return null; foreach (Fighter f in b.Rules.All) f.Gauge = 0; Fighter Hero(int p) => b.Rules.Party.FirstOrDefault(x => x.Id == 1001 + p); Row Of(string table, int id) => _g.Party.Tables.Find(table, id); void Clear() { b.Said.Clear(); b.SaidAt.Clear(); } float At(Func<string, bool> what) { int i = b.Said.FindIndex(x => what(x)); return i < 0 ? -1 : b.SaidAt[i]; } float Last(Func<string, bool> what) { int i = b.Said.FindLastIndex(x => what(x)); return i < 0 ? -1 : b.SaidAt[i]; } string All() => string.Join(" | ", b.Said.Select((x, i) => $"{b.SaidAt[i] - b.SaidAt[0]:0.00} {x}").Where(x => !x.Contains(" fx ")));
            if (blows)
            {
                var late = new List<string>(); IEnumerable<int> list = Arg("-stunts") != null ? Arg("-stunts").Split(',').Select(int.Parse) : Enumerable.Range(5501, 24); foreach (int id in list)
                {
                    Row r = Of("Stunt", id); Fighter me = Hero((id - 5501) / 6); if (r == null || me == null || r.I("TARGET") != 2 && r.I("TARGET") != 4) continue; Fighter foe = b.Rules.Enemies.First(x => x.Active); foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; f.Effects.RemoveAll(e => !f.Passive.Contains(e.Skill.I("ID"))); } foreach (Fighter f in b.Rules.Enemies) f.Hp = 9000000; me.Rage = 100; if (!me.Stunts.Contains(id)) me.Stunts.Add(id); if (r.I("NEED_PROP_ID") != 0) _g.State.Give(r.I("NEED_PROP_ID"), 1); for (int i = 1; i <= 5; i++) if (r.I("SCP_ID_" + i) != 0) _g.State.Give(r.I("SCP_ID_" + i), 20);
                    for (int go = 0; go < 4; go++) { Clear(); int k = 0; yield return b.Try(q => { q.BeginTurn(me); q.Cast(me, r, false, foe); }, () => id == 5508 && b.Said.Any(x => x.StartsWith("number")) && k++ < 1 ? Shot("grip") : null); if (At(x => x.StartsWith("number")) >= 0 || At(x => x == "done") < 0) break; }
                    float act = At(x => x.StartsWith("does")), done = Last(x => x == "done"), first = At(x => x.StartsWith("number")), final = Last(x => x.StartsWith("number")), news = At(x => x.StartsWith("news")); Note($"{id} {r.S("NAME")} of {b.BodyOf(me).Model.Id}: action {done - act:0.00} s, numbers {first - act:0.00} to {final - act:0.00}, news {(news < 0 ? "none" : (news - act).ToString("0.00"))}: {All()}"); if (first < 0) { Note("  never hit"); continue; } if (first > done + 0.05f) late.Add($"{id} by {first - done:0.00}"); if (news >= 0) Expect(news >= final, $"{id}: the news come after the number"); if (id == 5508) Expect(first - act < 1.1f && first < done, "凌空摘星 hurts while the hand is on the enemy"); yield return new WaitForSeconds(0.3f);
                }
                Note("first number after the action: " + (late.Count == 0 ? "none" : string.Join(", ", late)));
            }
            if (strength)
            {
                foreach (Fighter f in b.Rules.All) f.Hp = f.MaxHp; Fighter weak = Hero(0), giver = Hero(1) ?? Hero(2); Actor body = b.BodyOf(weak); IEnumerator Fall(int left) { yield return b.Try(q => { weak.Hp = left; if (left == 0) q.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Death, Actor = b.Rules.Enemies[0], Target = weak }); }, null); yield return new WaitForSeconds(1.2f); }
                foreach (string how in new[] { "herb", "little", "revive3029", "revive3030", "spells" })
                {
                    if (how == "spells") { foreach (int id in (Arg("-spells") ?? "").Split(',').Where(x => x.Length > 0).Select(int.Parse)) { Row r = Of("Magic", id); bool dead = b.Rules.ForDead(r, "ATTACHED_SKILL"); yield return Fall(dead ? 0 : Mathf.Max(1, weak.MaxHp / 6)); yield return One($"{id} {r.S("NAME")}", dead, q => { giver.Mp = giver.MaxMp; q.BeginTurn(giver); q.Cast(giver, r, true, weak); }); } continue; }
                    bool down = how.StartsWith("revive"); int item = down ? int.Parse(how.Substring(6)) : 3000; yield return Fall(down ? 0 : Mathf.Max(1, how == "herb" ? weak.MaxHp * 17 / 100 : weak.MaxHp / 20)); yield return One(how, down, q => { q.BeginTurn(giver); q.UseItem(giver, item, weak); });
                }
                IEnumerator One(string how, bool dead, Action<Battle> what)
                {
                    string pose = body.Action; Expect(pose == "Z11" || pose == "Z09" || pose == "Z10" || dead, $"{how}: {weak.Name} lies or kneels at first: {pose}"); Clear(); float stood = -1; bool over = false; IEnumerator Watch() { while (!over) { string a = body.Action; if (stood < 0 && a != pose) { stood = Time.time; Note($"  {how}: {pose} -> {a}"); } yield return null; } } StartCoroutine(Watch()); int k = 0; yield return b.Try(what, () => b.Said.Any(x => x.StartsWith("number " + weak.Name)) && k++ < 2 ? Shot(how + k) : null); for (float t = 0; t < 1.5f && stood < 0; t += Time.deltaTime) yield return null; over = true; yield return Shot(how + "_up");
                    float number = At(x => x.StartsWith("number " + weak.Name + " +")), up = At(x => x == "up " + weak.Name); if (how == "little") Expect(number >= 0 && up < 0 && stood < 0 && body.Action == pose, $"{how}: still weak, stays down: {All()}"); else Expect(number >= 0 && up > number && stood > number + 0.2f, $"{how}: the number at {number - b.SaidAt[0]:0.00}, up at {up - b.SaidAt[0]:0.00}, other pose at {stood - b.SaidAt[0]:0.00}, now {body.Action}: {All()}"); Expect(b.ShownHp(weak) == weak.Hp && weak.Hp > weak.MaxHp * 0.2f == (body.Action != "Z11"), $"{weak.Hp} of {weak.MaxHp}, shown {b.ShownHp(weak)}, pose {body.Action}");
                }
            }
            foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; if (!b.Auto) b.ToggleAuto(); Time.timeScale = 6; float end = Time.realtimeSinceStartup + 25; while (_g.Battle != null && Time.realtimeSinceStartup < end) { if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; yield return Wait(5);
        }

        /// Joint attacks in the ordinary run of a fight: whoever joins in keeps the own turn, nobody jumps, nobody starts an action anew. Orders by hand and by itself.
        IEnumerator JointPart()
        {
            var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; s.Monsters.AddRange(new[] { 2505, 2505 }); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; }
            var odds = (float[])typeof(CombatTables).GetField("_formula", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(_g.Party.Tables); float o15 = odds[15], o16 = odds[16]; Note($"chance {o15}, gauge above {o16}"); odds[15] = Arg("-combo") != null ? -1 : 1; if (Arg("-low") != null) odds[16] = 0; Row again = _g.Party.Tables.Find("Skill", 7019); int combos = 0;
            if (Arg("-combo") != null) foreach (Fighter f in b.Rules.Party) { for (int i = 0; i < 4; i++) f.Effects.Add(new Fighter.Effect { Skill = again, Source = f }); Note($"{f.Name}: skills {string.Join(",", f.Effects.Select(x => x.Skill.I("ID")))}"); }
            var was = new Dictionary<Fighter, (float g, Vector3 at, string act, int turns)>(); float opened = -1, mine = 0; Fighter who = null; int mashed = 0, kept = 0; int joints = 0, seen = 0, resets = 0, jumps = 0, lost = 0; Fighter turn = null; float t0 = Time.time; var open = new Dictionary<Fighter, float>(); int told = 0;
            void Look() { foreach (Fighter f in b.Rules.All) { Actor a = b.BodyOf(f); if (a == null) continue; float g = f.Gauge / CombatFormulas.FullGauge; Vector3 at = a.transform.position; string act = a.Action; if (was.TryGetValue(f, out var o)) { if (g < o.g - 0.001f) { bool own = f.TurnCount > 0 && turn == f; Note($"  {Time.time - t0:0.00} {f.Name} gauge {o.g:0.00} -> {g:0.00}{(own ? "" : " NOT ITS TURN")}"); if (!own && f.Active && f.IsPlayer) resets++; } if (f.TurnCount != o.turns) { turn = f; Note($"  {Time.time - t0:0.00} turn {f.TurnCount} of {f.Name}, gauges {string.Join(" ", b.Rules.All.Select(x => x.Name + " " + (x.Gauge / CombatFormulas.FullGauge).ToString("0.00")))}"); } if ((at - o.at).magnitude > 120 && f.Active) { jumps++; Note($"  {Time.time - t0:0.00} {f.Name} jumps {(at - o.at).magnitude:0}, {o.act} -> {act}"); } if (act != o.act) Note($"  {Time.time - t0:0.00} {f.Name}: {o.act} -> {act} at {(at - o.at).magnitude:0}"); } was[f] = (g, at, act, f.TurnCount); } while (told < b.Said.Count) Note($"  {b.SaidAt[told] - t0:0.00} said {b.Said[told++]}"); }
            foreach (bool auto in new[] { false, true })
            {
                if (b.Auto != auto) b.ToggleAuto(); float end = Time.time + (Arg("-long") != null ? 60 : 30); string before = ""; while (_g.Battle == b && Time.time < end) { foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; if (!f.IsPlayer) f.Hp = 9000000; } Look(); string w = b.Waiting; if (w != before) { Note($"  {Time.time - t0:0.00} waiting '{w}'"); if (w == "joint") joints++; before = w; } if (Arg("-mash") != null && w != "target") { /* the space bar again and again after the hint */ if (w == "command" && opened < 0) { opened = Time.time; who = b.Turn; mine = who.Gauge; } if (w != "command") opened = -1; if (joints > mashed && Time.time - t0 > 0) { _g.AutoConfirm = Time.frameCount % 12 == 0 || w == "joint"; if (w == "command" && opened > 0 && Time.time - opened > 1.1f) { kept++; mashed = joints; Note($"  {who.Name} still has the turn after {b.Swallowed} blows too many"); } } else if (w == "command") b.Order("BtnAttack"); else if (w.Length > 0) _g.AutoConfirm = true; } else if (w == "command") { b.Order("BtnAttack"); } else if (w.Length > 0) _g.AutoConfirm = true; yield return null; }
            }
            odds[15] = o15; odds[16] = o16; combos = b.Said.Count(x => x.StartsWith("again")); Expect((Arg("-combo") != null ? combos : joints) > 1 && resets == 0 && jumps == 0, $"{joints} joint attacks offered, {combos} blows again, {resets} gauges set back out of turn, {jumps} jumps, {kept} times the turn was kept"); if (Arg("-mash") != null) Expect(kept > 0 && b.Swallowed > 0, $"{b.Swallowed} blows too many were no orders, {kept} turns kept"); foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; Time.timeScale = 6; float lim = Time.realtimeSinceStartup + 20; while (_g.Battle != null && Time.realtimeSinceStartup < lim) { if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; yield return Wait(5);
        }

        /// The leap out of the fight: nobody is seen at the old place again.
        IEnumerator FlightPart()
        {
            var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A" }; s.Monsters.Add(2500); BattleResult? r = null; _g.Fight(s, x => r = x); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; } List<Actor> mine = b.Rules.Party.Select(f => b.BodyOf(f)).ToList(); Vector3[] home = mine.Select(a => a.transform.position).ToArray();
            for (int go = 0; go < 12 && _g.Battle == b && !b.Rules.Fled; go++) { float lim = Time.time + 40; while (_g.Battle == b && b.Waiting != "command" && Time.time < lim) { foreach (Fighter f in b.Rules.Party) f.Hp = f.MaxHp; yield return null; } foreach (Fighter f in b.Rules.Party) f.Stats[Stat.Luck] = 9999; b.Said.Clear(); b.SaidAt.Clear(); if (!b.Order("BtnFlee")) { Debug.LogError("no flight"); yield break; } yield return Wait(3); while (_g.Battle == b && b.Waiting != "command" && !b.Rules.Fled) yield return null; }
            Expect(b.Rules.Fled, "they flee"); bool leapt = false, back = false; float from = Time.time, gone = -1; int k = 0; string odd = ""; while (_g.Battle != null && Time.time - from < 12)
            {
                int seen = 0; foreach (Actor a in mine) { if (a == null || !a.Visible) continue; seen++; if (a.Action == "Z17") leapt = true; else if (leapt) { back = true; odd = a.name + " " + a.Action; } } if (leapt && seen == 0 && gone < 0) { gone = Time.time; yield return Shot("flown"); } if (leapt && gone >= 0 && seen > 0) back = true; if (leapt && gone < 0 && k < 5 && Time.time - from > 0.35f * k) { k++; yield return Shot("leap"); } if (b.Waiting == "ending" || b.Waiting == "prize") _g.AutoConfirm = true; yield return null;
            }
            Expect(leapt && gone > 0 && !back, $"the leap, gone after {gone - from:0.00} s, nobody comes back {odd}, the fight ends {Time.time - gone:0.00} s later"); Expect(r == BattleResult.Fled, "result " + r); yield return new WaitForSecondsRealtime(0.5f); yield return Shot("after"); Expect(_g.Player.Visible, "the leader stands in the field again");
        }
    }
}
