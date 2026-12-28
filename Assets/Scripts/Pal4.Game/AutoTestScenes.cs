// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended tests: blows and medicine in a battle, the story by itself, faster and left out, steps while turning, portraits, messages, the reach of the wheel.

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
        /// -blows 1 [-monster 2520]: one action after the other, and what was seen of it.
        IEnumerator BlowTest()
        {
            yield return Ready("Q01/Q01", 10602, 40); const int herb = 3000; foreach (int id in new[] { herb, 3006, 3100 }) _g.State.Give(id, 5);
            foreach (string spec in (Arg("-blows") ?? "1:BtnAttack:0:2").Split(','))
            {
                string[] q = spec.Split(':'); int who = int.Parse(q[0]), id = int.Parse(q[2]), want = int.Parse(q[3]); string order = q[1]; for (int i = 0; i < 4; i++) _g.State.Team[i] = i == who; _g.Party.SetHp(who, int.MaxValue); _g.Party.SetRage(who, 100); _g.Party.SetMp(who, int.MaxValue); if (_g.Party.Mp(who) < 90) Note($"  only {_g.Party.Mp(who)} mp"); if (order == "BtnArticle") { foreach (Flag x in _g.State.Items.ToList()) _g.State.Give(int.Parse(System.Text.RegularExpressions.Regex.Match(x.Key, "\\d+$").Value), -x.Value); _g.State.Give(id, 5); }
                var s = new BattleSetup { CanLose = true }; s.Monsters.Add(int.Parse(Arg("-monster") ?? "2500")); BattleResult? result = null; _g.Fight(s, r => result = r); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no battle"); break; } Fighter me = b.Rules.Party[0]; if (order == "BtnStunt") { me.Stunts.Clear(); me.Stunts.Add(id); int need = _g.Party.Tables.Find("Stunt", id).I("NEED_PROP_ID"); if (need != 0) _g.State.Give(need, 1); } if (order == "BtnMagic") { me.Magic.Clear(); me.Magic.Add(id); } while (b.Waiting != "command") { foreach (Fighter f in b.Rules.Enemies) f.Hp = 9000000; yield return null; }
                me.Hp = Mathf.Max(1, me.MaxHp - (q.Length > 4 ? int.Parse(q[4]) : 0)); me.Rage = 100; int had = me.Hp; b.Said.Clear(); int was = b.Landed; float t0 = Time.time; Expect(b.Order(order), $"{who} {order} {id}"); yield return null; bool shot = false; int shots = 0;
                while (b != null && _g.Battle == b && (b.Waiting != "command" || Time.time - t0 < 0.5f) && Time.time - t0 < 25) { if (b.Waiting == "list" || b.Waiting == "target") { _g.AutoConfirm = true; yield return null; yield return null; } else if (b.Said.Count > (shot ? shots : 0) && shots < 40) { shot = true; shots = b.Said.Count; if (shots < 8) { yield return new WaitForSeconds(0.08f); yield return Shot($"{who}_{order}_{id}"); } } yield return null; }
                int blows = b.Said.Count(x => b.Rules.Enemies.Any(e => x.StartsWith("number " + e.Name) || x.StartsWith("told " + e.Name))); Note($"  {who} {order} {id}: {blows} blows on the enemy, thrown {b.Thrown}; {string.Join(" | ", b.Said.Take(40))}"); if (want > 0) Expect(blows == want, $"{who} {order} {id}: {blows} blows, meant {want}"); if (order == "BtnArticle" && id == herb) { int gain = me.MaxHp - had; gain = Math.Min(300, gain); Expect(b.Said.Contains($"number {me.Name} +{gain}"), $"the herb gives {gain}"); Expect(b.Said.Any(x => x.StartsWith("fx TX2 ")), "the effect of the herb is TX2"); Expect(!b.Said.Any(x => x.StartsWith("fx EFF14")), "no blow on the one who takes it"); }
                foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; if (b != null && !b.Auto) b.ToggleAuto(); Time.timeScale = 6; float end = Time.realtimeSinceStartup + 25; while (_g.Battle != null && Time.realtimeSinceStartup < end) { if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; yield return Wait(5);
            }
            Finish();
        }

        /// -scenes M01/1 -entry func2004: the story turns its pages, runs faster, and is left out; films as well.
        IEnumerator SceneTest()
        {
            yield return Ready(Arg("-scenes"), int.Parse(Arg("-progress") ?? "10602")); string entry = Arg("-entry") ?? "func2004"; Sprite face = Atlas.Portrait("103A");
            // steps
            Actor p = _g.Player; foreach (float by in new[] { 90f, 180f, -60f }) { int n = p.Stepped; float from = p.Yaw, t0 = Time.time; _g.Rig.Follow(); _g.Rig.Distance = 220; _g.Rig.Pitch = 8; var feet = p.GetComponentsInChildren<Transform>(); Quaternion[] pose = feet.Select(x => x.localRotation).ToArray(); p.Turn(from + by); float moved = 0; bool half = false; string during = p.Action; while (p.Turning && Time.time - t0 < 3) { yield return null; for (int i = 1; i < feet.Length; i++) moved = Mathf.Max(moved, Quaternion.Angle(pose[i], feet[i].localRotation)); if (!half && Time.time - t0 > 0.2f) { half = true; yield return Shot("turn"); } } yield return Wait(2); Expect(p.Stepped == n + 1 && during != p.Idle && p.Action == p.Idle && moved > 12, $"turn by {by}: {during} for {Time.time - t0:0.00} s, joints up to {moved:0} degrees, then {p.Action}"); Expect(Mathf.Abs(Mathf.DeltaAngle(p.Yaw, from + by)) < 0.6f, "it ends where it should"); }
            // portraits keep their shape
            foreach (string f in new[] { "101A", "103A", "105A", "106A", "213A" }) { Sprite s = Atlas.Portrait(f); if (s == null) { Note("no portrait " + f); continue; } for (int go = 0; go < 4; go++) { _g.Talk("韩菱纱：立绘的宽度和高度应当和原图一致。", "", f); _g.Ui.CompleteText(); yield return Wait(3); if (_g.Ui.PortraitShown == s) break; Note("  the story spoke in between: " + _g.Ui.DialogPlain); } Vector2 own = Atlas.Size(s), on = _g.Ui.PortraitSize; Expect(Mathf.Abs(own.x / own.y - on.x / on.y) < 0.01f, $"portrait {f} {own.x:0}x{own.y:0} drawn {on.x:0}x{on.y:0}"); if (f == "103A" || f == "213A") yield return Shot("portrait_" + f); _g.Ui.CloseTalk(); }
            // pages
            string all = string.Concat(Enumerable.Range(1, 14).Select(i => $"第{i}句是很长的一句话，用来检查对话框放不下的时候会不会分页。")); _g.Talk(all, "", "103A"); string got = ""; int pages = 0; do { pages++; _g.Ui.CompleteText(); yield return Wait(2); got += _g.Ui.PagePlain; if (pages <= 2) yield return Shot("page"); } while (_g.Ui.NextPage() && pages < 20); Expect(got == all && pages > 1, $"{all.Length} characters on {pages} pages"); _g.Ui.CloseTalk(); yield return Wait(2);
            // by itself, at each speed
            var took = new List<float>(); foreach (float speed in new[] { 1f, 3f }) { Options.AutoStory = true; Options.StorySpeed = speed; yield return Fresh(_g.State.World, _g.State.Scene, int.Parse(Arg("-progress") ?? "10602")); _g.Safe = 1000; _g.Scripts.Push(_g.Scene.World, entry); int turned = _g.Story.Turned; float t0 = Time.realtimeSinceStartup; bool pic = false; float pace = 0; while (Time.realtimeSinceStartup - t0 < 40 && _g.Story.Turned < turned + 3 && _g.Battle == null) { if (_g.Ui.MenuOpen) _g.Ui.Confirm(); pace = Mathf.Max(pace, Time.timeScale); if (_g.Ui.DialogOpen && _g.Ui.TextComplete && !pic) { pic = true; yield return Shot("auto" + speed); } yield return null; } took.Add(Time.realtimeSinceStartup - t0); Expect(_g.Story.Turned >= turned + 3, $"three lines turned by themselves in {took.Last():0.0} s, pace {pace}, voice {_g.Sound.Spoke}"); Expect(Mathf.Approximately(pace, speed), "the pace is " + pace); }
            Expect(took[1] < took[0] * 0.75f, $"faster: {took[0]:0.0} s and {took[1]:0.0} s"); Options.AutoStory = false; Options.StorySpeed = 1;
            // a voice goes with the speed
            string voice = System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(GameData.Loose("PALSound/wa01.wav")), "*.mp3").OrderByDescending(x => new System.IO.FileInfo(x).Length).Skip(3).FirstOrDefault(); if (voice != null) { voice = System.IO.Path.GetFileNameWithoutExtension(voice); var l = new List<float>(); foreach (float speed in new[] { 1f, 2f }) { Options.StorySpeed = speed; _g.Sound.Voice(voice); float t0 = Time.realtimeSinceStartup; while (!_g.Sound.VoicePlaying && Time.realtimeSinceStartup - t0 < 6) yield return null; l.Add(_g.Sound.VoiceLength); Note($"  voice {voice} at {speed}: {l.Last():0.00} s, ready after {Time.realtimeSinceStartup - t0:0.00} s"); } _g.Sound.StopVoice(); Options.StorySpeed = 1; Expect(l[1] > 0 && Mathf.Abs(l[0] / l[1] - 2) < 0.15f, "twice the speed, half the length"); }
            // left out
            yield return Hold("scene", () => !_g.Story.Skipping && !_g.Scripts.Busy || _g.Battle != null || _g.Ui.MenuOpen, 60); yield return Wait(2); Note($"after the scene: progress {_g.State.Shared[0]}, busy {_g.Scripts.Busy} {_g.Scripts.Where}, battle {_g.Battle != null}, question {_g.Ui.MenuOpen}, place {_g.Scene?.name}"); Expect(!_g.Ui.Covered && (Time.timeScale == 1 || _g.Battle != null) && !_g.Sound.Hush, $"everything is as usual again: covered {_g.Ui.Covered}, pace {Time.timeScale}, hushed {_g.Sound.Hush}"); yield return new WaitForSecondsRealtime(0.5f); yield return Shot("skipped");
            Finish();
        }
        IEnumerator Hold(string name, Func<bool> over, float most)
        {
            float begin = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - begin < 15 && !_g.Ui.DialogOpen && _g.Scripts.Busy) yield return null; int skips = _g.Story.Skips; _g.Story.Finger = true; float t0 = Time.realtimeSinceStartup; var told = new List<string>(); while (_g.Story.Skips == skips && Time.realtimeSinceStartup - t0 < 6) { string h = _g.Ui.HoldText; if (h.Length > 0 && (told.Count == 0 || told.Last() != h)) { told.Add(h); yield return Shot("hold_" + name); } yield return null; } float held = Time.realtimeSinceStartup - t0; Expect(_g.Story.Skips == skips + 1 && held > 2.9f && held < 4.2f && told.Count == 3, $"held for {held:0.0} s: {string.Join(" / ", told)}"); yield return null; yield return Shot("covered_" + name); _g.Story.Finger = false; t0 = Time.realtimeSinceStartup; while (!over() && Time.realtimeSinceStartup - t0 < most) yield return null; Note($"  {name} was over after {Time.realtimeSinceStartup - t0:0.0} s, {_g.Story.Turned} lines turned, {_g.Story.Films} films"); Expect(over(), name + " is left out"); _g.Story.Finger = null;
        }

        /// -near M01/1: the reach of the wheel, messages, levels in the numerals of the game, a film that is left out, pictures out of shape.
        IEnumerator NearTest()
        {
            yield return Ready(Arg("-near"), int.Parse(Arg("-progress") ?? "10602"), 25); CameraRig rig = _g.Rig; rig.SetMode(0); rig.Collide = false; foreach (bool near in new[] { false, true, false }) { Options.Near = near; for (int i = 0; i < 40; i++) rig.Orbit(0, 0, 1.1f); yield return new WaitForSecondsRealtime(1.2f); float d = Vector3.Distance(rig.Camera.transform.position, rig.Looked); Expect(Mathf.Abs(d - (near ? 600 : 900)) < 5, $"near {near}: the furthest view is {d:0} away"); yield return Shot(near ? "reach_near" : "reach_far"); } rig.SetMode(0);
            _g.Ui.ShowPlace("石沉溪洞"); _g.Ui.Prompt("【空格】存档"); yield return new WaitForSecondsRealtime(0.6f); Expect(_g.Ui.PlaceFramed, "the name of the place has a frame"); yield return Shot("place"); SceneObjectView save = _g.Scene.Objects.FirstOrDefault(o => o.Saver); if (save != null && Stand(_g.Scene, save.Position, out Vector3 stand)) { stand = save.Position + (stand - save.Position).normalized * 34; _g.PlaceLeader(stand); _g.Player.Face(Space.YawOf(save.Position - stand)); yield return Wait(10); Note("prompt " + _g.Ui.PromptText); Expect(_g.Ui.PromptFramed, "the prompt has a frame"); yield return Shot("prompt"); }
            _g.Hud.StartClock(12, "nothing"); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("clock"); _g.Hud.StopClock(); _g.Hud.Number("-35", _g.Player, Color.red); yield return new WaitForSecondsRealtime(0.3f); yield return Shot("hurt");
            SystemWindow w = GameWindow.Open<SystemWindow>(_g); yield return Wait(3); LayoutView view = w.View; Note("level " + view.Figures("RoleLevel1")?.Replace("\n", "/")); Expect(view.Figures("RoleLevel1") != null, "levels in the numerals of the game"); for (int i = 0; i < SystemWindow.Tabs.Length; i++) { w.Show(i); yield return Wait(3); yield return Shot("page" + i); } _g.CloseWindows(); yield return Wait(2);
            GameWindow.Open<SettingsWindow>(_g, x => x.Start = SettingsWindow.Play); yield return Wait(3); yield return Shot("settings"); _g.CloseWindows(); yield return Wait(2);
            string film = Arg("-film") ?? "1A.bik"; if (_g.Movie.Play(film)) { yield return new WaitForSecondsRealtime(1.5f); int films = _g.Story.Films; yield return Hold("film", () => _g.Movie.Finished, 3); Expect(_g.Story.Films == films + 1, "the film is left out"); } else Note(_g.Movie.Error); Finish();
        }
        /// Every picture that is drawn in another shape than its own, unless the layout of the original says so.
        readonly HashSet<string> _bent = new HashSet<string>(); void Shapes(string where)
        {
            foreach (UnityEngine.UI.Image i in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Exclude)) { Sprite s = i.sprite; if (s == null || !i.enabled || i.color.a < 0.05f || i.type != UnityEngine.UI.Image.Type.Simple) continue; Vector2 own = s.rect.size, on = i.rectTransform.rect.size; if (own.x < 60 || own.y < 60 || on.x < 40 || on.y < 40) continue; float k = own.x / own.y / (on.x / on.y); if (k > 0.94f && k < 1.06f) continue; string id = $"{i.name}/{i.transform.parent?.name}/{own}/{on}"; if (!_bent.Add(id) || _bent.Count > 60) continue; Note($"  shape {where}: {i.name} in {i.transform.parent?.name}, picture {own.x:0}x{own.y:0}, drawn {on.x:0}x{on.y:0}, {k:0.00}"); }
        }
    }
}
