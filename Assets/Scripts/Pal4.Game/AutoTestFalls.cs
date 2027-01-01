// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /* errors made on purpose do not count */ int _meant; void Meant(string m, string s, LogType t) { if ((t == LogType.Error || t == LogType.Exception) && (m.Contains("made for the test") || m.Contains("nothing new for"))) _meant++; }
        /// -falls Q01/Q01 [-parts looks,core,slow,fight,keep]: every step of the way into a place fails once, or never ends. The loading screen must not stay, whoever can go on goes on, and otherwise the title asks whether to return. -parts all [-share 0/4]: every place and every ground of a fight as it is, or each fourth of them; nothing may be left out.
        IEnumerator FallsTest()
        {
            string place = Arg("-falls"), parts = Arg("-parts") ?? "looks,core,slow,fight,keep"; string[] at = place.Split((char)47); int progress = int.Parse(Arg("-progress") ?? "10201"); Application.logMessageReceived += Meant;
            IEnumerator Come(float most) { float end = Time.realtimeSinceStartup + most; yield return null; while (_g.Loading && Time.realtimeSinceStartup < end) yield return null; }
            IEnumerator Begin() { yield return Ready(place, progress); _g.Locked = false; for (int i = 0; i < 300 && !_g.CanEscape; i++) yield return null; Expect(_g.CanEscape, "the leader may walk"); }
            void Purge() { _errors -= _meant; _meant = 0; }
            /* the title is there, the camera sees again, and one can go back */ IEnumerator Fallen(string what, bool back)
            {
                Careful.Fault = Careful.Stuck = null; yield return Wait(8); Expect(!_g.Loading && !_g.InGame && _g.Battle == null && _g.Scene == null && _g.Ui.TitleOpen, $"{what}: the title is there (loading {_g.Loading}, in the game {_g.InGame}, fight {_g.Battle != null})"); Expect(_g.Rig.Camera.cullingMask != 0 && !_g.Ui.LoadingShown, what + ": the camera sees, no loading screen"); Expect(_g.Recovery.Asks && _g.Ui.MenuOpen, what + ": the title asks"); yield return Shot(what); Purge();
                if (!back || !_g.Recovery.Asks) yield break; _g.Ui.Highlight(0); _g.Ui.Confirm(); yield return Come(40); yield return Settle(8, b => { }); _g.Locked = false; yield return Wait(5); Expect(_g.InGame && !_g.Loading && _g.Scene != null && _g.Scene.Missing.Count == 0 && _g.CanEscape, what + ": and it goes on");
            }
            IEnumerator Point() { if (!_g.InGame) yield return Begin(); for (int i = 0; i < 300 && !_g.CanEscape; i++) yield return null; int had = _g.Recovery.Points; _g.Recovery.Point(); yield return Wait(3); Expect(_g.Recovery.Points > had && _g.Recovery.Kept, "a point to go back to"); }
            yield return Begin(); Expect(_g.Scene.Missing.Count == 0, "nothing is missing at first");
            if (parts.Contains("looks"))
                foreach (string x in (Arg("-steps") ?? "shape:0,shape:3,shape:9,trees:0,trees:2,trees:6,wind:0,wind:2,surfaces:0,clouds:0,clouds:3,sun:0,sun:1,scatter:0,scatter:1,scatter:3,plants:0,plants:3,life:0,prints:0,pictures:0,thing:0,thing:5,machine:0,person:0,monster:0,patrols:0,hunting:0,fires:0").Split((char)44))
                {
                    int cut = x.IndexOf((char)58), had = _errors; Careful.After = int.Parse(x.Substring(cut + 1)); Careful.Fault = x.Substring(0, cut); _g.LoadScene(at[0], at[1]); yield return Come(30); bool fell = Careful.Fault == null; Careful.Fault = null; if (_g.Loading) { Debug.LogError(x + ": the loading screen stays"); yield return Shot("stays"); Finish(); yield break; }
                    SceneView s = _g.Scene; Expect(_g.InGame && s != null && s.Done && !s.Broken && s.Missing.Count == (fell ? 1 : 0), $"{x}: {(fell ? "left out" : "never came to it")}, the place is there"); yield return Settle(8, b => { }); _g.Locked = false; yield return Wait(40); Expect(_g.CanEscape && _errors - had == _meant, $"{x}: one can walk, {_errors - had - _meant} other errors"); Purge();
                }
            if (parts.Contains("core"))
                foreach (string x in "place:0,place:3,place:12,arrive:0,arrive:2,after:0".Split((char)44))
                {
                    yield return Point(); int cut = x.IndexOf((char)58); string what = x.Substring(0, cut); Careful.After = int.Parse(x.Substring(cut + 1)); Careful.Fault = what; if (what == "after") _g.LoadScene(at[0], at[1], () => Careful.Trip(what)); else _g.LoadScene(at[0], at[1]);
                    yield return Come(30); if (_g.Loading) { Debug.LogError(x + ": the loading screen stays"); yield return Shot("stays"); Finish(); yield break; } yield return Fallen(x, true);
                }
            if (parts.Contains("slow"))
            {
                float looks = SceneView.Patience, all = Main.Patience; yield return Point(); SceneView.Patience = 2; Careful.Stuck = "plants"; _g.LoadScene(at[0], at[1]); yield return Come(30); Careful.Stuck = null; SceneView.Patience = looks; Expect(!_g.Loading && _g.InGame && _g.Scene != null && _g.Scene.Missing.Contains("late"), "nobody waits for a pack that never ends"); yield return Settle(8, b => { }); _g.Locked = false;
                yield return Point(); Main.Patience = 3; Careful.Stuck = "shape"; float t = Time.realtimeSinceStartup; _g.LoadScene(at[0], at[1]); yield return Come(40); Main.Patience = all; Expect(!_g.Loading, $"given up after {Time.realtimeSinceStartup - t:0.0} s"); yield return Fallen("never ends", true);
            }
            if (parts.Contains("fight"))
                foreach (int n in new[] { 0, 4, 60, 400 })
                {
                    yield return Point(); var set = new BattleSetup { CanLose = true }; set.Monsters.Add(2500); Careful.After = n; Careful.Fault = "battle"; _g.Fight(set, r => { }); float end = Time.realtimeSinceStartup + 40; while (Careful.Fault != null && _g.Battle != null && Time.realtimeSinceStartup < end) yield return null; yield return Fallen("fight " + n, true);
                }
            if (parts.Contains("keep"))
            {
                IEnumerator Ended() { _g.Recovery.Leave(); _g.Recovery.Keep(); _g.ToTitle(); yield return Wait(3); _g.Recovery.Offer(); yield return Wait(3); }
                yield return Point(); Expect(_g.SaveGame(3), "saved"); int had = _g.Recovery.Points; float t = Time.unscaledTime; while (Time.unscaledTime - t < 12) yield return null; Expect(_g.Recovery.Points == had, "no point right after a save"); if (!Recovery.Phone) { yield return Ended(); Expect(!_g.Recovery.Asks, "whoever has just saved is not asked"); }
                yield return Begin(); had = _g.Recovery.Points; t = Time.unscaledTime; while (_g.Recovery.Points == had && Time.unscaledTime - t < 30) yield return null; Expect(_g.Recovery.Points > had && _g.Recovery.Kept, $"a point comes by itself after {Time.unscaledTime - t:0} s"); yield return Ended(); Expect(_g.Recovery.Asks, "it is offered after the program has ended"); yield return Shot("kept"); _g.Ui.CloseMenu();
                yield return Begin(); yield return Point(); _g.Recovery.Forget(); Expect(!_g.Recovery.Kept, "whoever leaves without saving is taken at their word");
            }
            if (parts.Contains("all"))
            {
                int[] share = (Arg("-share") ?? "0/1").Split((char)47).Select(int.Parse).ToArray(); int whole = 0, n = 0; float most = 0; string slow = "";
                foreach (string p in Places().Concat(Grounds.Select(x => "CombatWorld/" + x)))
                {
                    if (n++ % share[1] != share[0]) continue; string[] w = p.Split((char)47); bool fight = w[0] == "CombatWorld"; _g.Scripts.Reset(); _g.Locked = false; float from = Time.realtimeSinceStartup; SceneView s = null; if (fight) { s = new GameObject("stage").AddComponent<SceneView>(); yield return s.Load(p, w[1], w[1], _g.State); } else { Go(w[0], w[1]); yield return Come(60); if (_g.Loading) { Debug.LogError(p + ": the loading screen stays"); Finish(); yield break; } s = _g.Scene; } float took = Time.realtimeSinceStartup - from; _g.Scripts.Reset();
                    if (s == null || s.Error != null || s.Broken || s.Missing.Count > 0) Debug.LogError($"{p}: {(s == null ? "not there" : s.Error + " " + string.Join(", ", s.Missing))}"); else whole++; if (took > most) { most = took; slow = p; } if (fight && s != null) Destroy(s.gameObject); if (!_g.InGame) yield return Begin(); _g.Ui.CloseTalk();
                }
                Note($"{whole} places came whole, the slowest was {slow} with {most:0.0} s");
            }
            Application.logMessageReceived -= Meant; Finish();
        }
    }
}
