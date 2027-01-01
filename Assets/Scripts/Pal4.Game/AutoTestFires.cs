// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// Time stands still and only the flames go on: how far do the shadows jump that they throw, and how much of the picture changes from one moment to the next?
        IEnumerator Steadiness(string tag, bool film)
        {
            SceneView s = _g.Scene; yield return Shot(tag); const int W = 480, H = 270; float pace = Time.timeScale, from = Time.time; Time.timeScale = 0; yield return Wait(2); var last = new Dictionary<(Flame, string, int), Vector3>(); var first = new Dictionary<(Flame, string, int), Vector3>(); /* everybody and everything that can stand in the light: where it stands and how high it is */ var all = new List<(string name, Vector3 feet, float tall, bool person, Renderer r)>(); void Person(Actor a) { if (a != null && a.Visible && a.isActiveAndEnabled) all.Add((a.name, a.transform.position, a.Height, true, a.GetComponentInChildren<Renderer>())); } foreach (SceneNpcView v in s.Npcs) if (v.Visible) Person(v.Actor); foreach (SceneMonsterView v in s.Monsters) if (v.Visible) Person(v.Actor); for (int i = 0; i < 4; i++) Person(_g.PlayerNow(i)); foreach (SceneObjectView v in s.Objects) if (v.Visible && v.Data.Type != 8 && v.Object != null && v.Object.GetComponentsInChildren<Renderer>().FirstOrDefault(x => x.enabled && !x.forceRenderingOff) is Renderer r) { Bounds b = r.bounds; all.Add(("thing " + v.Data.Name, new Vector3(b.center.x, b.min.y, b.center.z), b.size.y, false, r)); } float jump = 0, span = 0, near = float.MaxValue; string who = "nobody"; byte[] was = null; int most = 0; float strongest = 0; foreach (var (f, l, g) in s.Lit()) Note($"  {tag}: {f.Source.Data.Name} at {f.At}, light {l.transform.position}, thing {f.Source.Position}, glow {g:0.00}, shadows {(l.shadows == LightShadows.None ? 0 : l.shadowStrength):0.00}");
            for (int k = 0; k < 45; k++)
            {
                SceneView.FlameTime = from + k / 30f; yield return null; Texture2D t = _g.Rig.Snapshot(W, H); Color32[] c = t.GetPixels32(); Destroy(t); var now = new byte[c.Length]; for (int i = 0; i < c.Length; i++) now[i] = (byte)((c[i].r + 2 * c[i].g + c[i].b) / 4); if (was != null) { int n = 0; for (int i = 0; i < now.Length; i++) if (Mathf.Abs(now[i] - was[i]) > 14) n++; most = Mathf.Max(most, n); } was = now;
                foreach (var (f, l, g) in s.Lit()) { float strength = l.shadows == LightShadows.None ? 0 : l.shadowStrength * g; Vector3 at = l.transform.position; foreach (var a in all) { Vector3 feet = a.feet; float d = Vector3.Distance(at, new Vector3(feet.x, Mathf.Clamp(at.y, feet.y, feet.y + a.tall), feet.z)); if (d > SceneView.FireReach) continue; bool throws = a.r != null && a.r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off; if (k == 0 && d < 40) Note($"    {a.name} is {d:0} from {f.Source.Data.Name}, {at.y - feet.y:0} up of {a.tall:0}, throws a shadow: {throws && strength > 0.03f}"); /* what stands still throws a shadow that stands still */ if (d < near && a.person) { near = d; strongest = throws ? strength : 0; } if (strength < 0.03f || !throws) continue; for (int h = 1; h < 4; h++) { Vector3 p = feet + Vector3.up * a.tall * h * 0.31f, way = p - at; float down = at.y - p.y, far = down > 1 ? (at.y - feet.y) / down : float.MaxValue; Vector3 end = at + (way.magnitude * far > SceneView.FireReach ? way.normalized * SceneView.FireReach : way * far); var key = (f, a.name, h); if (last.TryGetValue(key, out Vector3 old)) { float j = (end - old).magnitude * strength, r = (end - first[key]).magnitude * strength; if (j > jump) { jump = j; who = $"{a.name} by {f.Source.Data.Name}, {d:0} away"; } span = Mathf.Max(span, r); } else first[key] = end; last[key] = end; } } }
                if (film && k % 5 == 0) yield return Shot($"{tag}_t{k:00}");
            }
            SceneView.FlameTime = null; Time.timeScale = pace; if (Arg("-live") != null) { /* a second and a half as one sees it */ Time.captureFramerate = 30; for (int k = 0; k < 45; k++) { yield return null; if (k % 3 == 0) yield return Shot($"{tag}_live{k:00}"); } Time.captureFramerate = 0; } string how = $"{tag}: a shadow jumps {jump:0.0} at most ({who}), wanders {span:0.0}, {most * 100f / (W * H):0.00}% of the picture changes at once; {(near > 1000 ? "nobody near a flame" : $"the nearest one is {near:0} from a flame, shadow {strongest:0.00}")}"; Expect(jump < 2.5f && most < W * H / 200 && (near > 14 || strongest < 0.05f), how);
        }
        /// -fires M19/2 -entry func2002 -progress 161200 -words a,b: in a story, while these words are said. -fires all [-part 0/4]: next to the flames of all places.
        IEnumerator FiresTest()
        {
            string entry = Arg("-entry"); Options.Fire = true; if (entry != null)
            {
                yield return Ready(Arg("-fires"), int.Parse(Arg("-progress") ?? "161200")); foreach (Flame f in _g.Scene.Fires) Note($"flame {f.Source.Data.Name} at {f.At}, colour {f.Color}, seen {f.Source.Visible}"); var words = (Arg("-words") ?? "").Split((char)44).ToList(); float end = Time.realtimeSinceStartup + float.Parse(Arg("-seconds") ?? "100"); int idle = 0, k = 0; string said = ""; if (!_g.Scripts.Push(_g.Scene.World, entry)) Debug.LogError("no script " + entry);
                while (words.Count > 0 && Time.realtimeSinceStartup < end && idle < 4)
                {
                    if (!_g.Movie.Finished) { yield return null; yield return null; _g.Movie.Close(); }
                    else if (_g.Battle != null) { BattleView b = _g.Battle; if (b.Ready) { if (!b.Auto) b.ToggleAuto(); foreach (var f in b.Rules.Enemies) f.Hp = Mathf.Min(f.Hp, 1); foreach (var f in b.Rules.Party) if (f.Hp > 0) f.Hp = f.MaxHp; Time.timeScale = 6; } if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; }
                    else if (_g.Ui.DialogOpen) { Time.timeScale = 1; if (_g.Ui.DialogPlain != said) { said = _g.Ui.DialogPlain; _dialogs++; _g.Ui.CompleteText(); string hit = words.FirstOrDefault(said.Contains); if (hit != null) { words.Remove(hit); Note("  " + said.Replace("\n", " ")); yield return new WaitForSeconds(1.5f); yield return Steadiness("words" + k++, true); } } _g.Ui.CompleteText(); _g.Ui.CloseTalk(); _g.Sound.StopVoice(); }
                    else if (_g.Ui.MenuOpen) _g.Ui.Confirm(); else if (_g.Windows.Count > 0) { Time.timeScale = 1; Dismiss(); yield return Wait(2); } else if (!_g.Loading && !_g.Scripts.Busy) idle++; else { Time.timeScale = 5; idle = 0; }
                    yield return null;
                }
                Time.timeScale = 1; Expect(words.Count == 0, "all the words were said" + (words.Count > 0 ? ", not " + string.Join(",", words) : "")); Finish(); yield break;
            }
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; string[] ask = Arg("-fires").Split((char)44), part = (Arg("-part") ?? "0/1").Split((char)47); int mine = int.Parse(part[0]), of = int.Parse(part[1]), places = 0, seen = 0, turn = 0; var kinds = new HashSet<string>();
            foreach (string place in Places().Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a + "/", StringComparison.OrdinalIgnoreCase))))
            {
                if (turn++ % of != mine) continue; string[] p = place.Split((char)47); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); SceneView s = SceneView.Live; if (s == null || s.Error != null) { Debug.LogError("wrong: " + place + " did not load"); continue; } _g.Safe = 1000; { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; } if (s.Fires.Count == 0 || _g.Player == null) continue; places++;
                string tag = place.Replace((char)47, (char)95).Replace((char)58, (char)45); int here = 0; Hidden(true); foreach (Flame f in s.Fires.Where(x => x.Source.Visible).GroupBy(x => SceneView.EffectOf(x.Source.Data)).Select(x => x.First()).Take(3).ToList())
                {
                    if (!Stand(s, f.At, out Vector3 stand)) continue; Vector3 off = stand - f.At; off.y = 0; if (off.magnitude > 200) continue; off = off.magnitude < 1 ? Vector3.forward : off.normalized; kinds.Add(SceneView.EffectOf(f.Source.Data)); _g.PlaceLeader(stand); _g.Rig.Fix(stand + Quaternion.Euler(0, 60, 0) * off * 230 + Vector3.up * 190, stand + off * 30); yield return new WaitForSeconds(0.9f); Expect(s.Burning > 0, $"{tag} {f.Source.Data.Name}: it burns"); yield return Steadiness($"{tag}_{here++}", false); seen++;
                }
                Hidden(false); _g.Rig.Follow();
            }
            Note($"{places} places with flames, {seen} flames looked at, {kinds.Count} kinds: {string.Join(" ", kinds)}"); Expect(seen > 0, "something was looked at"); Finish();
        }
    }
}
