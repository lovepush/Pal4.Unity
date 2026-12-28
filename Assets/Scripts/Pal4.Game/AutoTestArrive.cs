// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tests of what is seen between the loading picture and the first picture of a story, or of the place itself.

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
        /// One drawn picture: when, how much of the place could be seen in it, how long it stood on the screen, where the camera was.
        struct Drawn { public float At, Seen, Took; public Vector3 Eye; public int Rank; }
        readonly List<Drawn> _drawnAll = new List<Drawn>(); bool _watching;
        void Watch() { if (!_watching) return; if (_drawnAll.Count > 0) { Drawn d = _drawnAll[_drawnAll.Count - 1]; d.Took = Time.unscaledDeltaTime; _drawnAll[_drawnAll.Count - 1] = d; } _drawnAll.Add(new Drawn { At = Time.realtimeSinceStartup, Seen = _g.Loading ? 0 : (1 - _g.Ui.Veil) * (1 - _g.Ui.FadeAlpha), Eye = _g.Rig.Camera.transform.position }); }
        /// -arrive M03/1:20600,Q02/Q02:20300 : arrives there; -arrive M03/1:20900:func2003 : plays that story up to the first place that it loads. -bare shows it as it was before the loading picture waited. -pics takes pictures of it.
        IEnumerator ArriveTest()
        {
            Main.Veils = Array.IndexOf(Environment.GetCommandLineArgs(), "-bare") < 0; bool pics = Arg("-pics") != null; string[] all = Arg("-arrive").Split(','); int glimpses = 0, late = 0; float longest = 0; yield return Ready("Q02/Q02", 80100);
            foreach (string one in all)
            {
                string[] p = one.Split(':'), at = p[0].Split('/'); int progress = int.Parse(p[1]); string play = p.Length > 2 ? p[2] : null; _g.CloseWindows(); _g.Movie.Close(); Time.timeScale = 1;
                if (play != null)
                {
                    yield return Fresh(at[0], at[1], 7); /* no story of its own there */ while (_g.Ui.LoadingShown) yield return null; _g.State.Shared[0] = progress; if (!_g.Scripts.Push(at[0], play)) { Debug.LogError($"no {one}"); continue; } float until = Time.realtimeSinceStartup + 40; Time.timeScale = 8;
                    while (!_g.Loading && _g.Scripts.Busy && Time.realtimeSinceStartup < until) { if (!_g.Movie.Finished) _g.Movie.Close(); if (_g.Ui.DialogOpen) { _g.Ui.CompleteText(); _g.Ui.CloseTalk(); _g.Sound.StopVoice(); } if (_g.Ui.MenuOpen) _g.Ui.Confirm(); if (_g.Battle != null) { if (_g.Battle.Ready) { if (!_g.Battle.Auto) _g.Battle.ToggleAuto(); foreach (var f in _g.Battle.Rules.Enemies) f.Hp = 1; } _g.AutoConfirm = true; } else if (_g.Windows.Count > 0) Dismiss(); yield return null; } Time.timeScale = 1;
                    if (!_g.Loading) { Note($"-- {one}: loads nothing"); continue; }
                }
                else { _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.CloseMenu(); _g.Locked = false; _g.Ui.ClearFade(); _g.State.Shared[0] = progress; Go(at[0], at[1]); }
                int before = _g.Late; bool white = _g.Ui.FadeAlpha > 0.9f; _drawnAll.Clear(); _watching = true; while (_g.Loading) yield return null; float ready = Time.realtimeSinceStartup, shown = -1; int shot = 0; string first = _g.Scripts.Where;
                while (Time.realtimeSinceStartup - ready < 9 && (shown < 0 || Time.realtimeSinceStartup - shown < 2.6f))
                {
                    if (shown < 0 && _drawnAll.Any(d => d.At >= ready && d.Seen > 0.1f)) shown = Time.realtimeSinceStartup; if (_g.Battle != null || !_g.Movie.Finished) break; if (_g.Loading) break;
                    if (pics && shot < 5 && Time.realtimeSinceStartup - ready > new[] { 0f, 0.15f, 0.45f, 0.9f, 1.8f }[shot]) { shot++; yield return Shot($"{at[0]}_{at[1]}_{progress}_{shot}"); } yield return null;
                }
                _watching = false; List<Drawn> l = _drawnAll.Where(d => d.At >= ready).ToList(); int i0 = l.FindIndex(d => d.Seen > 0.1f); string where = (_g.Scene == null ? "nowhere" : _g.Scene.World + "/" + _g.Scene.Variant);
                if (i0 < 0) { if (_g.Battle != null || !_g.Movie.Finished) Note($"ok {one} -> {where}: a film or a fight comes first"); else if (_g.Loading || _g.Ui.DialogOpen) Note($"ok {one} -> {where}: stays dark, {(_g.Loading ? "another place follows" : "somebody speaks in the dark")}"); else Debug.LogError($"wrong: {one} -> {where}: nothing can be seen after {Time.realtimeSinceStartup - ready:0.0} s, veil {_g.Ui.Veil:0.00}, dark {_g.Ui.FadeAlpha:0.00}, {_g.Scripts.Where}"); }
                else
                {
                    float t0 = l[i0].At, dark = l.Skip(i0).Where(d => d.At - t0 < 1.5f && d.Seen < 0.05f).Select(d => d.At - t0).DefaultIfEmpty(-1).First(), jump = -1; for (int i = i0 + 1; i < l.Count && l[i].At - t0 < 0.8f; i++) if (Vector3.Distance(l[i].Eye, l[i - 1].Eye) > 120) { jump = l[i].At - t0; break; } float hitch = l.Skip(i0).Where(d => d.At - t0 < 0.5f).Max(d => d.Took), wait = t0 - ready, steep = 0; for (int i = Math.Max(1, i0 - 3); i < l.Count && l[i].At - t0 < 1; i++) steep = Mathf.Max(steep, l[i].Seen - l[i - 1].Seen);
                    longest = Mathf.Max(longest, wait); bool ok = dark < 0 && jump < 0; if (!ok) glimpses++; if (_g.Late > before) late++; string said = $"{one} -> {where} {(_g.Scripts.Busy ? "story" : "walk")}{(white ? " from the dark" : "")}: covered {wait:0.00} s, greatest step {steep:0.00}, longest picture {hitch * 1000:0} ms{(dark >= 0 ? $", DARK AGAIN after {dark:0.00} s" : "")}{(jump >= 0 ? $", ANOTHER VIEW after {jump:0.00} s" : "")}{(_g.Late > before ? ", LATE" : "")}"; if (ok) Note("ok " + said); else if (Main.Veils) Debug.LogError("wrong: " + said); else Note("glimpse " + said);
                }
                _g.Scripts.Reset(); _g.Locked = false; if (_g.Battle != null) { Note("-- ends with a fight"); break; }
            }
            Note($"{all.Length} arrivals, {glimpses} with a glimpse, {late} that nobody announced, covered {longest:0.00} s at most"); Finish();
        }
        /// -cast Q03/Q03X:22100:func2005,… plays these stories (or those of -castlist FILE, with -every i/n) and looks at everybody in every picture: nobody of the party may be there twice, none of them on a fighting ground, and when it is over the one who walks ahead has to be there. -lead 1 lets another one walk ahead at the beginning. -snap WORDS takes a picture when they are said, -melts 1 while somebody appears or vanishes.
        IEnumerator CastTest()
        {
            string[] all = Arg("-castlist") != null ? System.IO.File.ReadAllLines(Arg("-castlist")).Where(l => l.Length > 3).ToArray() : Arg("-cast").Split(','); if (Arg("-every") is string e) { int[] n = e.Split('/').Select(int.Parse).ToArray(); all = all.Where((x, i) => i % n[1] == n[0] % n[1]).ToArray(); }
            int lead = int.Parse(Arg("-lead") ?? "0"), wrong = 0, done = 0; string snap = Arg("-snap"); float most = float.Parse(Arg("-each") ?? "45"); yield return Ready("Q02/Q02", 7);
            foreach (string one in all)
            {
                string[] p = one.Trim().Split(':'), at = p[0].Split('/'); if (_g.Battle != null) { Note("-- a fight did not end"); break; } if (_g.Ui.TitleShown) { /* the story was the last one */ _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.InGame = true; } _g.CloseWindows(); _g.Movie.Close(); Time.timeScale = 1; for (int i = 0; i < 4; i++) { _g.State.Team[i] = i < 3; _g.Party.SetHp(i, int.MaxValue); } _g.Name(0); _g.Scripts.Reset();
                yield return Fresh(at[0], at[1].Replace('~', ':'), 7); if (_g.Scene == null) { Debug.LogError("no place " + one); break; } _g.Settle(); _g.Safe = 1000; float calm = Time.realtimeSinceStartup + 40; while (_g.Battle != null && Time.realtimeSinceStartup < calm) { Time.timeScale = 8; if (_g.Battle.Ready) { if (!_g.Battle.Auto) _g.Battle.ToggleAuto(); foreach (Fighter f in _g.Battle.Rules.Enemies) f.Hp = Mathf.Min(f.Hp, 1); } if (_g.Battle.Waiting.Length > 0 && _g.Battle.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; _g.Safe = 1000; if (lead > 0) _g.Lead(lead); yield return null; _g.State.Shared[0] = int.Parse(p[1]); int unseen = _g.Unseen; if (!_g.Scripts.Push(at[0], p[2], p.Length > 4 ? int.Parse(p[4]) : 0)) { Debug.LogError($"no {one}"); continue; }
                string melts = Arg("-melts"); int melted = 0; var twice = new HashSet<string>(); int together = 0, idle = 0, fights = 0, said = 0; string words = "", with = ""; float until = Time.realtimeSinceStartup + most; BattleView was = null;
                while (Time.realtimeSinceStartup < until && idle < 5)
                {
                    Time.timeScale = 8; bool dark = _g.Loading || _g.Ui.Veiled || _g.Ui.FadeAlpha > 0.95f; with = "";
                    if (!dark) for (int i = 0; i < 4; i++) { Actor a = _g.PlayerNow(i); if (a == null || !a.Visible) continue; if (_g.Battle != null) { if (_g.Battle.Ready) with += $" {i} on the fighting ground"; continue; } foreach (SceneNpcView v in _g.Scene.Npcs) if (v.Visible && v.Actor != null && v.Actor.Visible && v.Actor.Model != null && _g.IsFace(i, v.Actor.Model.Id) && !(p[2] == "func2007" && v.Name == "MN003") /* “怎么会……有两个梦璃？！” */) with += $" {i} and {v.Name} ({v.Actor.Model.Id})"; }
                    if (with.Length == 0) together = 0; else if (++together >= 4 && twice.Add(with)) { wrong++; Debug.LogError($"wrong: {one}: twice{with} in {_g.Scene.World}/{_g.Scene.Variant} at {_g.Scripts.Where}, after “{words}”"); if (twice.Count < 3) yield return Shot("twice_" + p[2]); }
                    if (_g.Melting && melts != null && melted < 8 && !dark) { melted++; Time.timeScale = 0.6f; yield return new WaitForSeconds(0.25f); yield return Shot("melt_" + p[2]); }
                    if (!_g.Movie.Finished) _g.Movie.Close();
                    else if (_g.Battle != null) { BattleView b = _g.Battle; if (b != was) { was = b; fights++; until += 25; } if (b.Ready) { if (!b.Auto) b.ToggleAuto(); foreach (Fighter f in b.Rules.Enemies) f.Hp = Mathf.Min(f.Hp, 1); foreach (Fighter f in b.Rules.Party) f.Hp = f.MaxHp; } if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; }
                    else if (_g.Ui.DialogOpen) { said++; words = _g.Ui.DialogPlain.Replace("\n", " "); if (snap != null && snap.Split(',').Any(words.Contains)) { Time.timeScale = 1; _g.Ui.CompleteText(); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("snap"); } for (int k = 0; k < 2; k++) yield return null; _g.Ui.CompleteText(); _g.Ui.CloseTalk(); _g.Sound.StopVoice(); }
                    else if (_g.Ui.MenuOpen) _g.Ui.Confirm(); else if (_g.Windows.Count > 0) { if (Top is SystemWindow w && w.Page == 3) for (int i = 0; i < 8; i++) { _g.AutoConfirm = true; yield return Wait(2); } /* a spell has to be learnt */ Dismiss(); yield return Wait(2); } else if (!_g.Loading && !_g.Scripts.Busy) idle++; else idle = 0; yield return null;
                }
                Time.timeScale = 1; done++; bool over = !_g.Scripts.Busy && !_g.Loading && _g.Battle == null; string party = string.Join("", Enumerable.Range(0, 4).Select(i => _g.PlayerNow(i) != null && _g.PlayerNow(i).Visible ? i.ToString() : "-")), team = string.Join("", Enumerable.Range(0, 4).Select(i => _g.State.Team[i] ? i.ToString() : "-"));
                if (over && !_g.Locked && !_g.Ui.TitleShown && !(_g.Player != null && _g.Player.Visible && _g.State.Team[_g.State.Leader])) { wrong++; Debug.LogError($"wrong: {one}: nobody walks ahead, leader {_g.State.Leader}, seen {party}, team {team}"); }
                Note($"{(over ? "ok" : "-- not over: " + _g.Scripts.Where)} {one}: leader {_g.State.Leader}, seen {party}, team {team}, said {said}{(p.Length > 3 && int.Parse(p[3]) > 2 * said + 2 ? " of " + p[3] + " CUT" : "")}, {(_g.Locked ? "locked, " : "")}fights {fights}, in {_g.State.World}/{_g.State.Variant}{(_g.Unseen > unseen ? ", LEFT HIDDEN" : "")}");
                if (_g.Battle != null) { float end = Time.realtimeSinceStartup + 40; Time.timeScale = 8; while (_g.Battle != null && Time.realtimeSinceStartup < end) { if (_g.Battle.Ready) foreach (Fighter f in _g.Battle.Rules.Enemies) f.Hp = Mathf.Min(f.Hp, 1); _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; }
                _g.Scripts.Reset(); _g.Locked = false; while (_g.Loading) yield return null;
            }
            Note($"{done} of {all.Length} stories, {wrong} wrong"); Finish();
        }
        /// The last picture of a lost fight on screens of any shape.
        IEnumerator Fallen(Func<string, IEnumerator> all)
        {
            var s = new BattleSetup(); s.Monsters.Add(2500); _g.Fight(s, r => { }); while (_g.Battle != null && _g.Battle.Waiting != "command") yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; } foreach (Fighter f in b.Rules.Party) f.Hp = 0; b.ToggleAuto(); float end = Time.realtimeSinceStartup + 25; while (b != null && b.Waiting != "gameover" && Time.realtimeSinceStartup < end) { if (b.Waiting == "lost") _g.AutoConfirm = true; yield return null; }
            Panorama p = UnityEngine.Object.FindFirstObjectByType<Panorama>(); Expect(p != null, "the picture of the defeat"); Time.timeScale = 0; yield return all("lost"); Time.timeScale = 4; while (_g.Battle != null && Time.realtimeSinceStartup < end) yield return null; Time.timeScale = 1; yield return Wait(5); Expect(_g.Ui.TitleShown, "then the title");
        }
    }
}
