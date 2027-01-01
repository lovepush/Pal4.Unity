// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Pal4.Core;
using Row = Pal4.Core.CombatTables.Row;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -audit Q01/Q01 -touch: what the change lists of OpenPAL4 pointed at: sound after a change of the output, broken saves, archives, going on after the program was ended, monsters that give up, orbs, steps, pads that lie about, the board game under a finger. -parts chooses.
        IEnumerator AuditTest()
        {
            string home = Arg("-audit"), parts = Arg("-parts") ?? "sound,saves,resume,monsters,orbs,steps,pads,puzzle,glow,shake,night,broken"; yield return Ready(home, int.Parse(Arg("-progress") ?? "10201")); _g.Locked = false; IEnumerator Arrive() { yield return null; while (_g.Loading) yield return null; yield return Wait(5); } /* turns the view until the way ahead is free */ IEnumerator Free() { if (_g.Scripts.Busy) { Note($"the story runs in {_g.Scripts.Where}"); yield return Settle(20, b => { }); } _g.Locked = false; float yaw = _g.Rig.Yaw; if (!_g.Scene.Ground(_g.Player.transform.position).HasValue) { /* without the script of a door the leader stands where the last place had them */ foreach (Vector3 q in _g.Scene.Npcs.Where(x => x.Visible && x.Actor != null).Select(x => x.Actor.transform.position).Concat(_g.Scene.Monsters.Where(x => x.Visible && x.Actor != null).Select(x => x.Actor.transform.position))) { Vector3 near = q + new Vector3(30, 0, 0); if (!_g.Scene.Ground(near).HasValue) continue; _g.PlaceLeader(near); break; } yield return Wait(5); } Vector3 home0 = _g.Player.transform.position; for (int i = 0; i < 8; i++) { _g.Rig.Yaw = yaw + i * 45; _g.AutoMove = new Vector2(0, 1); yield return new WaitForSeconds(0.6f); _g.AutoMove = null; float far = Vector3.Distance(home0, _g.Player.transform.position); _g.PlaceLeader(home0); yield return Wait(3); if (far > 20) yield break; } yield return Shot("stuck"); Debug.LogError($"nobody can walk at {home0}, floor {_g.Scene.Ground(home0)}, in {_g.Scene.name}: busy {_g.Scripts.Busy}, locked {_g.Locked}, {_g.Scripts.Where}"); } string Home(string n) => Path.Combine(GameState.Home, n);
            if (parts.Contains("sound"))
            {
                for (int i = 0; i < 300 && !_g.Sound.Playing; i++) yield return null; string tune = _g.Sound.Music; yield return new WaitForSecondsRealtime(4); float at = _g.Sound.MusicAt; int mended = _g.Sound.Mended; bool done = AudioSettings.Reset(AudioSettings.GetConfiguration()); Note($"reset {done}, {tune} at {at:0.0}"); yield return new WaitForSecondsRealtime(3); Expect(_g.Sound.Mended > mended, "the change was noticed"); Expect(_g.Sound.Playing && _g.Sound.Music == tune && _g.Sound.MusicAt > at - 0.5f, $"the tune goes on at {_g.Sound.MusicAt:0.0}");
            }
            if (parts.Contains("saves"))
            {
                Expect(_g.SaveGame(4), "saved"); yield return Wait(3); int money = _g.State.Money; _g.State.Money = money + 77; Expect(_g.SaveGame(4), "saved again"); yield return Wait(3); File.WriteAllText(Home("save4.json"), "{\"Version\":1,\"Sha"); Expect(GameState.Peek(4) != null, "a broken save shows its copy"); Expect(_g.LoadGame(4), "a broken save is loaded from its copy"); yield return Arrive(); Expect(_g.State.Money == money && _g.State.Restored, "the money of the copy");
                Expect(_g.SaveGame(4), "saved over the broken one"); yield return Wait(3); Expect(GameState.Parse(Home("save4.json")) != null && GameState.Parse(Home("save4.json.bak")).Money == money, "the good copy was not replaced by the broken file"); File.WriteAllText(Home("save5.json"), "nothing"); string where = _g.Scene.name; Expect(!_g.LoadGame(5) && _g.Scene != null && _g.Scene.name == where, "what cannot be read changes nothing");
                string zip = Home("audit.zip"); File.Delete(zip); using (ZipArchive z = ZipFile.Open(zip, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("save8.json").Open())) w.Write(File.ReadAllText(Home("save4.json"))); Expect(GameState.ImportArchive(zip) == 1 && GameState.At(8) && !GameState.At(4), "an archive takes the place of the saves"); string aside = GameState.Aside == null ? null : Home(GameState.Aside); Expect(aside != null && File.Exists(Path.Combine(aside, "save4.json")) && File.Exists(Path.Combine(aside, "save5.json")), "the old saves were moved aside: " + aside); Expect(Directory.GetDirectories(GameState.Home, "import_*").Length == 0, "nothing is left of the stage");
            }
            if (parts.Contains("resume"))
            {
                {
                    yield return Ready(home, 10201); _g.Locked = false; for (int i = 0; i < 900 && _g.Recovery.Points == 0; i++) yield return null; Expect(_g.Recovery.Points > 0 && _g.Recovery.Kept, "a point to go on from"); foreach (string f in Directory.GetFiles(GameState.Home, "save*.json")) File.SetLastWriteTime(f, DateTime.Now.AddHours(-1)); _g.State.Money = 4321; for (int i = 0; i < 200 && !_g.CanEscape; i++) yield return null; Vector3 stood = _g.Player.transform.position; if (Recovery.Phone) _g.Recovery.Leave(); else _g.Recovery.Point(); _g.Recovery.Keep(); _g.ToTitle(); yield return Wait(5); Expect(_g.Recovery.Kept, "the title keeps it when the program was ended"); _g.Recovery.Offer(); yield return Wait(3); Expect(_g.Recovery.Asks && _g.Ui.MenuOpen, "the title asks"); yield return Shot("resume");
                    if (_g.Ui.MenuOpen) { _g.Ui.Highlight(0); _g.Ui.Confirm(); yield return Arrive(); Expect(_g.InGame && _g.State.Money == 4321 && Vector3.Distance(_g.Player.transform.position, stood) < 30, "the game goes on where it was"); } _g.ToTitle(); yield return Wait(3); Expect(!_g.Recovery.Kept, "whoever goes to the title is not asked"); _g.Recovery.Offer(); Expect(!_g.Recovery.Asks, "no question without a file");
                }
            }
            if (parts.Contains("steps"))
            {
                int total = 0; foreach (string place in (Arg("-grounds") ?? "Q02/Q02,M02/1,Q05/Q05").Split(',')) { yield return Ready(place, place[0] == 'M' ? 10602 : 20100); yield return Free(); int had = _g.Sound.Steps; float yaw = _g.Rig.Yaw; for (int way = 0; way < 4; way++) { _g.Rig.Yaw = yaw + way * 90; _g.AutoMove = new Vector2(0, 1); yield return new WaitForSeconds(1.2f); if (_g.Scripts.Busy) break; } _g.AutoMove = null; Note($"{place}: {_g.Sound.Steps - had} steps, last {_g.Sound.Trod}"); total += _g.Sound.Steps - had; } Expect(total > 6, "steps are heard: " + total);
            }
            if (parts.Contains("monsters"))
            {
                yield return Ready(Arg("-hunt") ?? "M02/1", 10602); yield return Free(); SceneMonsterView m = _g.Scene.Monsters.FirstOrDefault(v => v.Visible && v.Actor != null); if (m == null) Debug.LogError("no monster here"); else
                {
                    bool Runs() => m.Actor.Action == "C03" || m.Actor.Action == "Z02"; _g.Cheats.Peace = true; _g.Safe = 0; for (int i = 0; i < 12 && !m.Chasing; i++) { Vector3 q = m.Actor.transform.position + Quaternion.Euler(0, i * 30, 0) * Vector3.forward * 90; if (_g.Scene.Ground(q).HasValue) { _g.PlaceLeader(q); m.Held = 0; yield return Wait(8); } } Expect(m.Chasing, $"it runs after the leader (safe {_g.Safe:0}, sight {m.Notice:0}, held {m.Held:0.0})"); _g.Locked = true; yield return Wait(6); Expect(!m.Chasing, "it gives up when the story holds the leader"); float back = Time.time + 12; while (m.Mode != Chase.None && Time.time < back) yield return null; Expect(m.Mode == Chase.None && !Runs(), "and stands where it was before: " + m.Actor.Action); _g.Locked = false; _g.Cheats.Peace = false;
                }
            }
            if (parts.Contains("orbs"))
            {
                yield return Ready("M17/5", 11801); _g.Locked = false; SceneObjectView red = _g.Scene.Object("red"); if (red == null) Debug.LogError("no machine for the red orbs"); else
                {
                    int bright = _g.Scene.GetComponentsInChildren<Renderer>(true).SelectMany(x => x.sharedMaterials).Count(m => m != null && m.HasProperty("_Env") && m.GetFloat("_Env") > 0 && m.GetTexture("_EnvTex") != null); Expect(bright > 0, "polished things reflect: " + bright); Expect(red.Store && red.Uses != 0, "the machine waits for its orbs"); foreach (string n in new[] { "redBall01", "redBall02", "redBall03" }) _g.Scene.SetObject(n, true); yield return Wait(5); SceneObjectView ball = _g.Scene.Object("redBall01"); if (ball != null) { _g.Rig.Fix(ball.Position + new Vector3(50, 30, 70), ball.Position); yield return Wait(3); } yield return Shot("orbs"); foreach (Renderer x in _g.Scene.GetComponentsInChildren<Renderer>().Where(x => x.sharedMaterials.Any(m => m != null && m.HasProperty("_Env") && m.GetFloat("_Env") > 0)).Take(4).ToArray()) { Vector3 at = x.bounds.center; float far = Mathf.Max(30, x.bounds.extents.magnitude * 2.5f); Note($"  shines: {x.transform.parent?.name}/{x.name} at {at}"); _g.Rig.Fix(at + new Vector3(0.6f, 0.45f, 0.8f) * far, at); yield return Wait(3); yield return Shot("shine"); } _g.LoadScene("M17", "5"); yield return Arrive(); red = _g.Scene.Object("red"); Expect(red != null && red.Uses == 0, "an old save with the orbs in place asks for no others: " + red?.Uses);
                }
            }
            if (parts.Contains("pads"))
            {
                yield return Ready("Q02/Q02", 20100); yield return Free(); Gamepad pad = InputSystem.AddDevice<Gamepad>(); InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0.4f, 0.1f) }); yield return Wait(4); int was = _g.Device; Vector3 at = _g.Player.transform.position; yield return new WaitForSeconds(0.5f); Expect(_g.Device == was && Vector3.Distance(at, _g.Player.transform.position) < 2, "a stick that never rests does nothing"); InputSystem.QueueStateEvent(pad, new GamepadState()); yield return Wait(3); InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0, 1) }); yield return new WaitForSeconds(0.5f); Expect(_g.Device == 2 && Vector3.Distance(at, _g.Player.transform.position) > 5, "a stick that is pushed walks"); if (Fingers.Phone) { Expect(!_g.Ui.Fingers.Shown, "the buttons go away for a pad"); Options.TouchAlways = true; yield return Wait(3); Expect(_g.Ui.Fingers.Shown, "and stay when that is wanted"); Options.TouchAlways = false; } InputSystem.QueueStateEvent(pad, new GamepadState()); yield return Wait(3); InputSystem.RemoveDevice(pad); yield return Wait(3); Expect(_g.Device != 2, "a pad that is gone is not in use");
            }
            if (parts.Contains("puzzle"))
            {
                PuzzleWindow w = GameWindow.Open<PuzzleWindow>(_g, x => { x.Channel = false; x.Level = 0; }); yield return Wait(4); bool moved = false; foreach (PuzzlePiece p in w.Game.Pieces.ToList()) { foreach (Vector2Int d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down }) { int x = p.X, y = p.Y; w.Hold(x, y); w.Drag(x + d.x, y + d.y); if (p.X == x + d.x && p.Y == y + d.y) { moved = true; w.Drag(x, y); Expect(p.X == x && p.Y == y, "the piece follows the finger back"); break; } } if (moved) break; } Expect(moved, "a piece follows the finger"); yield return Shot("puzzle"); _g.CloseWindows(); yield return Wait(3);
            }
            if (parts.Contains("glow"))
            {
                CombatTables t = _g.Party.Tables; var kinds = new System.Collections.Generic.HashSet<string>(); foreach (int id in t.Index("Equip").Keys) kinds.Add(t.Find("Equip", id).S("EA_EF1")); foreach (int id in t.Index("Prescription").Keys) foreach (string k in new[] { "PRA_EF2", "PRA_EF3", "PRA_EF4" }) kinds.Add(t.Find("Prescription", id).S(k)); kinds.Remove(""); var bad = kinds.Where(k => EffectView.Glow.Of(k) == null).ToList(); Expect(kinds.Count > 20 && bad.Count == 0, $"{kinds.Count} glows of weapons can be read; not: {string.Join(" ", bad)}");
                int n = 0; foreach (int spell in (Arg("-spells") ?? "8061,8077,8051,8155").Split(',').Select(int.Parse)) foreach (int p in (Arg("-who") ?? "0123").Select(c => c - '0'))
                {
                    int id = t.Index("Equip").Keys.Where(k => { Row r = t.Find("Equip", k); return Party.Slot(r) == 0 && r.S("EA_EF1").Length > 0 && _g.Party.Fits(p, r); }).OrderBy(k => k).Skip(n / 4).FirstOrDefault(); if (id == 0) { Note($"nothing with a trail for {p}"); id = t.Index("Equip").Keys.First(k => { Row r = t.Find("Equip", k); return Party.Slot(r) == 0 && r.S("EA_MODEL").Length > 0 && _g.Party.Fits(p, r); }); } yield return Ready("Q02/Q02", 20100, 60); for (int i = 0; i < 4; i++) _g.State.Team[i] = i == p;
                    /* a piece of its own with a spell in it */ int piece = Forge.First + 500 + n++; _g.State.Set($"made/{piece - Forge.First}/base", id); _g.State.Set($"made/{piece - Forge.First}/skill", spell); _g.Party.WearGiven(p, piece); Expect(_g.Party.Forge.Enchantment(_g.Party.Worn(p, 0)) != null, "the spell is in the weapon");
                    var s = new BattleSetup { CanLose = true }; s.Monsters.Add(2500); _g.Fight(s, x => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no battle"); break; } while (b.Waiting != "command") yield return null; foreach (Fighter f in b.Rules.Enemies) f.Hp = 9000000; EffectView.Glow[] glows = b.BodyOf(b.Rules.Party[0]).GetComponentsInChildren<EffectView.Glow>(true); int trails = glows.Sum(g => g.Trails), swarms = glows.Sum(g => g.Swarms); yield return new WaitForSeconds(0.8f); int sparks = glows.Sum(g => g.Sparks), rest = glows.Sum(g => g.Edges), most = 0; yield return Shot($"glow_{p}_{spell}");
                    Expect(b.Order("BtnAttack"), "a blow"); float t0 = Time.time; int shots = 0; Transform tip = b.BodyOf(b.Rules.Party[0]).GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "hook_blade_b"); Vector3 last = tip == null ? default : tip.position; float fast = 0; string waits = ""; yield return null; while (b != null && _g.Battle == b && (b.Waiting != "command" || Time.time - t0 < 0.5f) && Time.time - t0 < 25) { if (b.Waiting == "target" || b.Waiting == "ending") { _g.AutoConfirm = true; yield return null; } int now = glows.Sum(g => g == null ? 0 : g.Edges); if (b != null && !waits.EndsWith(b.Waiting + ",")) waits += b.Waiting + ","; if (tip != null && Time.deltaTime > 0) { float v = Vector3.Distance(tip.position, last) / Time.deltaTime; last = tip.position; fast = Mathf.Max(fast, v); if (v > 400 && shots < 3 && Time.time - t0 > 0.4f) { shots++; yield return Shot($"trail_{p}_{spell}"); if (tip != null) last = tip.position; } } most = Mathf.Max(most, now); yield return null; }
                    Row w = t.Find("Equip", id); Note($"  {p} {id} {w.S("EA_NAME")} {w.S("EA_MODEL")} + {w.S("EA_EF1")} + {spell}: trails {trails}, swarms {swarms}, sparks {sparks}, edges at rest {rest}, in the blow {most}, tip up to {fast:0}/s, {Time.time - t0:0} s, {waits} {string.Join("|", b == null ? new string[0] : b.Said.Take(12))}"); if (w.S("EA_EF1").Length > 0) Expect(trails > 0 && most > 3, "the blade leaves a trail"); if (t.Find("Prescription", spell).S(p == 1 ? "PRA_EF3" : p == 2 ? "PRA_EF4" : "PRA_EF2").Length > 0) Expect(swarms > 0 && sparks > 0, "the spell shows on the weapon");
                    foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; if (b != null && !b.Auto) b.ToggleAuto(); Time.timeScale = 6; float end = Time.realtimeSinceStartup + 20; while (_g.Battle != null && Time.realtimeSinceStartup < end) { if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; Expect(_g.Battle == null, "the fight is over"); yield return Wait(5);
                }
            }
            if (parts.Contains("shake"))
            {
                yield return Ready("Q02/Q02", 20100); yield return Free(); foreach (string name in (Arg("-shakes") ?? "H_082,H_102").Split(','))
                {
                    yield return Wait(20); Transform c = _g.Rig.Camera.transform; Vector3 from = c.position; Quaternion look = c.rotation; EffectView v = EffectView.Create(name, null, _g.Player.transform.position, Quaternion.identity, 1); if (v == null) { Debug.LogError("no effect " + name); continue; } float most = 0, turn = 0, side = 0; for (float t0 = Time.time; Time.time - t0 < 4 && v != null;) { yield return null; Vector3 d = c.position - from; most = Mathf.Max(most, d.magnitude); side = Mathf.Max(side, Mathf.Abs(d.x), Mathf.Abs(d.z)); turn = Mathf.Max(turn, Quaternion.Angle(look, c.rotation)); } if (v != null) UnityEngine.Object.Destroy(v.gameObject);
                    Expect(most > 0.5f && most < 12 && side < 1.6f && turn < 0.5f, $"{name} shakes the picture where it is: up to {most:0.0}, sideways {side:0.0}, turned {turn:0.0}"); yield return Wait(10); Expect(Vector3.Distance(c.position, from) < 0.5f, "and the picture is where it was");
                }
            }
            if (parts.Contains("night")) foreach (string place in new[] { "Q01/Q01", "Q01/Q01Y" }) { yield return Ready(place, 10201); yield return new WaitForSecondsRealtime(1); Note($"{place}: {_g.Sound.Music}"); yield return Shot("night"); }
            if (parts.Contains("broken")) { /* said on purpose */ int errors = _errors; _g.LoadScene("Q01", "Nowhere"); yield return Arrive(); yield return Wait(5); Expect(_g.Ui.TitleOpen && !_g.InGame, "a place that cannot be read leads to the title"); _errors = Mathf.Max(errors, _errors - 1); yield return Shot("broken"); }
            Finish();
        }
    }
}
