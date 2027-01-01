// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tests of what can be reached on foot, of doors, lifts and hidden things, and of people who leave a story.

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
        static Vector3 Spot(string s) { float[] f = s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return Space.V(f[0], f[1], f[2]); }
        static string Own(Vector3 p) { Vec3 v = Space.Back(p); return $"({v.X:0},{v.Y:0},{v.Z:0})"; }
        void Judge(bool ok, string line) { if (ok) Note("ok " + line); else Debug.LogError("wrong: " + line); }
        /// -walk M07/6 -progress n -from x,y,z [-want NO006_key,ev_M07_6_3] [-touch NO006,dy] : where can the leader get to on foot from there, and what is within reach? With -part hidden|doors|skip|stuck|wine|leave the other tests.
        IEnumerator WalkTest()
        {
            string place = Arg("-walk"), part = Arg("-part") ?? "reach"; yield return Ready(place, int.Parse(Arg("-progress") ?? "80100")); _g.Locked = false; _g.Rig.SetMode(0);
            if (part == "reach") yield return Reaches(); else if (part == "hidden") yield return Hiddens(); else if (part == "doors") yield return Doors(); else if (part == "skip") yield return Skips(); else if (part == "stuck") yield return Stucks(); else if (part == "wine") yield return Wines(); else if (part == "leave") yield return Leaves(); else if (part == "block") yield return Blocks(); else if (part == "watch") yield return Watches(); else Debug.LogError("no part " + part); Finish();
        }
        IEnumerator Reaches()
        {
            SceneView s = _g.Scene; foreach (string t in (Arg("-touch") ?? "").Split(',')) if (t.StartsWith("func")) { bool ok = false; Judge(_g.Scripts.Push(s.World, t), t + " is run"); yield return Settle(40, b => ok = b); Judge(ok, t + " comes to its end"); } else if (t.Length > 0) { s.Object(t)?.Machine?.Touch(); foreach (SceneEventView e in s.Events) if (e.Data.Name == t) e.Active = false; } if (Arg("-touch") != null) yield return new WaitForSeconds(8);
            if (Arg("-from") is string from) _g.PlaceLeader(Spot(from)); Vector3 start = _g.Player.transform.position; const float r = 14; /* as wide as somebody is who walks */ bool stands = s.Footing(start, 60, 60, out float y0); if (stands) start.y = y0; Expect(stands, $"there is ground at the start {Own(start)}, radius {r:0}");
            const float cell = 24; (int, int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / 40), Mathf.RoundToInt(p.z / cell)); var seen = new HashSet<(int, int, int)> { Key(start) }; var todo = new Queue<Vector3>(); todo.Enqueue(start); var all = new List<Vector3> { start }; float until = Time.realtimeSinceStartup + 45, slice = Time.realtimeSinceStartup;
            while (todo.Count > 0 && Time.realtimeSinceStartup < until) { Vector3 p = todo.Dequeue(); for (int a = 0; a < 8; a++) { Vector3 q = s.Move(p, Quaternion.Euler(0, a * 45, 0) * Vector3.forward * (a % 2 == 0 ? cell : cell * 1.414f), r); if (seen.Add(Key(q))) { todo.Enqueue(q); all.Add(q); } } if (Time.realtimeSinceStartup - slice > 0.2f) { yield return null; slice = Time.realtimeSinceStartup; } }
            Bounds b = new Bounds(all[0], Vector3.zero); foreach (Vector3 p in all) b.Encapsulate(p); Note($"{all.Count} places reached from {Own(start)}{(todo.Count > 0 ? ", NOT FINISHED" : "")}, x {-b.max.x:0}..{-b.min.x:0} y {b.min.y:0}..{b.max.y:0} z {b.min.z:0}..{b.max.z:0}"); string[] want = (Arg("-want") ?? "").Split(',');
            foreach (SceneObjectView v in s.Objects) { bool asked = want.Contains(v.Data.Name); if (!asked && !Main.Usable(v)) continue; float best = float.MaxValue; foreach (Vector3 p in all) { if (v.High && Mathf.Abs(p.y - v.Position.y) >= 90) continue; best = Mathf.Min(best, new Vector2(p.x - v.Position.x, p.z - v.Position.z).magnitude); } string line = $"{v.Data.Name} type {v.Data.Type} at {Own(v.Position)} range {v.Range:0}: nearest {best:0}{(v.Visible ? "" : ", not shown")}"; if (asked || best < v.Range + 10) Judge(best < v.Range + 10, line); else Note("-- not reached: " + line); }
            foreach (SceneEventView e in s.Events) { if (e.Data.Type != 1 && e.Data.Type != 5) continue; bool ok = all.Any(p => e.Shape.Holds(p, r)); string line = $"area {e.Data.Name} {e.Data.Script}{(e.Active ? "" : " (off)")}"; if (ok || want.Contains(e.Data.Name)) Judge(ok, line); else Note("-- not reached: " + line); }
        }
        /// Runs the story -touch and then notes for -seconds when the -names come and go, and whether somebody could walk through them then.
        IEnumerator Watches()
        {
            if (Arg("-touch") is string t) { bool ok = false; Judge(_g.Scripts.Push(_g.Scene.World, t), t + " is run"); yield return Settle(60, b => ok = b); Judge(ok, t + " comes to its end"); } if (Arg("-from") is string at) _g.PlaceLeader(Spot(at)); if (Arg("-sizes") is string shown) { foreach (string n in shown.Split((char)44)) if (_g.Scene.Npc(n) != null) _g.Scene.SetNpc(n, true); yield return new WaitForSeconds(3); } if (Arg("-sizes") is string sizes) foreach (string n in sizes.Split((char)44)) foreach (Transform body in new[] { _g.Scene.Object(n)?.Object?.transform, _g.Scene.Npc(n)?.Actor?.transform }) { if (body == null) continue; bool first = true; Bounds b = default; foreach (Renderer x in body.GetComponentsInChildren<Renderer>(true)) { Bounds o = x.bounds; if (x is SkinnedMeshRenderer m && m.sharedMesh != null && o.size.magnitude < 1) o = new Bounds(m.transform.position, m.sharedMesh.bounds.size); if (first) b = o; else b.Encapsulate(o); first = false; } Note($"{n} {(body.GetComponent<Actor>() != null ? "figure" : "thing")} at {Own(body.position)}: x {-b.max.x:0}..{-b.min.x:0} y {b.min.y:0}..{b.max.y:0} z {b.min.z:0}..{b.max.z:0}"); } float end = Time.time + int.Parse(Arg("-seconds") ?? "75"); var was = new Dictionary<string, bool>(); string[] names = Arg("-names").Split((char)44); Time.timeScale = 4;
            while (Time.time < end) { foreach (string n in names) { SceneObjectView v = _g.Scene.Object(n); if (v == null || was.TryGetValue(n, out bool b) && b == v.Visible) continue; was[n] = v.Visible; Vector3 c = v.Position; if (_g.Scene.Footing(c + v.Object.transform.forward * 60, 200, 200, out float y)) c.y = y; Vector3 p = c + v.Object.transform.forward * 60; for (int i = 0; i < 12; i++) p = _g.Scene.Move(p, -v.Object.transform.forward * 12, 14); bool through = Vector3.Dot(p - c, v.Object.transform.forward) < -30; Judge(through != v.Visible || !v.Solid, $"{Time.time:0.0} {n} {(v.Visible ? "closed" : "open")}, somebody gets through: {through}"); } yield return null; } Time.timeScale = 1; if (Arg("-item") is string item) Note($"{item}: {_g.State.Items.Where(i => i.Key == item).Sum(i => i.Value)}"); Note($"at the end: script {_g.Scripts.Where}, {_g.Scripts.Doing}, locked {_g.Locked}, pages {_g.Ui.DialogOpen} {_g.Ui.ToastShown}, on their way {_g.Glides.Count}, machines {string.Join(" ", _g.Scene.Objects.Where(o => o.Machine != null && o.Machine.Running).Select(o => o.Data.Name + "=" + o.Machine.Told))}");
        }
        /// Every scene of -places M07/6:41602,M16/1: what can be reached on foot with the solid things and what could be without them?
        IEnumerator Blocks()
        {
            string[] part = (Arg("-of") ?? "0/1").Split((char)47); int turn = 0; foreach (string one in Arg("-places") == "all" ? Places().ToArray() : Arg("-places").Split((char)44))
            {
                if (turn++ % int.Parse(part[1]) != int.Parse(part[0])) continue; string[] w = one.Split((char)64), at = w[0].Split((char)47); yield return Fresh(at[0], at[1], w.Length > 1 ? int.Parse(w[1]) : 80100); SceneView s = _g.Scene; List<SceneObjectView> hard = s.Objects.Where(o => o.Solid && o.Visible).ToList(); if (hard.Count == 0) { Note(one + ": nothing solid"); continue; }
                List<Vector3> from = new List<Vector3> { _g.Player.transform.position }; if (w.Length > 2) from.Insert(0, Spot(w[2].Replace((char)59, (char)44))); from.AddRange(s.Objects.Where(Main.Usable).OrderByDescending(o => o.Saver).Select(o => o.Position)); HashSet<string> without = null, with = null; int a = 0, b = 0; foreach (Vector3 p in from) { foreach (SceneObjectView o in hard) o.Solid = false; List<Vector3> free = null; yield return Flood(p, l => free = l); foreach (SceneObjectView o in hard) o.Solid = true; if (free == null || free.Count < 150) continue; List<Vector3> held = null; yield return Flood(p, l => held = l); a = free.Count; b = held.Count; if (b < a * 0.97f) foreach (SceneObjectView o in hard) { o.Solid = false; List<Vector3> less = null; yield return Flood(p, l => less = l); o.Solid = true; Bounds size = new Bounds(o.Position, Vector3.zero); foreach (Renderer x in o.Object.GetComponentsInChildren<Renderer>()) size.Encapsulate(x.bounds); if (less.Count > b * 1.03f) Note($"   without {o.Data.Name} at {Own(o.Position)} {less.Count} places, size {size.size.x:0} {size.size.y:0} {size.size.z:0}, bottom {size.min.y:0}"); } without = Names(free); with = Names(held); Note($"{one}: from {Own(p)} {b} of {a} places, solid {string.Join(" ", hard.Select(o => o.Data.Name + "/" + o.Data.Model))}"); break; }
                if (without == null) Note(one + ": NO START"); else { without.ExceptWith(with); if (without.Count > 0) Note("   CUT OFF " + string.Join(" ", without)); }
            }
        }
        HashSet<string> Names(List<Vector3> all) { var h = new HashSet<string>(); foreach (SceneObjectView v in _g.Scene.Objects.Where(Main.Usable)) if (all.Any(p => Mathf.Abs(p.y - v.Position.y) < 90 && new Vector2(p.x - v.Position.x, p.z - v.Position.z).magnitude < v.Range + 10)) h.Add(v.Data.Name); foreach (SceneEventView e in _g.Scene.Events) if ((e.Data.Type == 1 || e.Data.Type == 5) && all.Any(p => e.Shape.Holds(p, 14))) h.Add(e.Data.Name + "=" + e.Data.Script); return h; }
        IEnumerator Flood(Vector3 start, Action<List<Vector3>> done)
        {
            SceneView s = _g.Scene; const float r = 14, cell = 30; if (!s.Footing(start, 60, 60, out float y0)) { done(null); yield break; } start.y = y0; (int, int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / 60), Mathf.RoundToInt(p.z / cell)); var seen = new HashSet<(int, int, int)> { Key(start) }; var todo = new Queue<Vector3>(); todo.Enqueue(start); var all = new List<Vector3> { start }; float until = Time.realtimeSinceStartup + 30, slice = Time.realtimeSinceStartup; while (todo.Count > 0 && Time.realtimeSinceStartup < until) { Vector3 p = todo.Dequeue(); for (int a = 0; a < 8; a++) { Vector3 q = s.Move(p, Quaternion.Euler(0, a * 45, 0) * Vector3.forward * (a % 2 == 0 ? cell : cell * 1.414f), r); if (seen.Add(Key(q))) { todo.Enqueue(q); all.Add(q); } } if (Time.realtimeSinceStartup - slice > 0.2f) { yield return null; slice = Time.realtimeSinceStartup; } } if (todo.Count > 0) Note("   not finished"); done(all);
        }
        /// Things that show themselves only to somebody who comes close.
        IEnumerator Hiddens()
        {
            int n = 0; foreach (SceneObjectView v in _g.Scene.Objects.Where(o => o.Hidden).ToList())
            {
                n++; float r = _g.Player.Radius; Vector3 far = v.Position + new Vector3(r * 3.4f, 0, 0), near = v.Position + new Vector3(r * 2.5f, 0, 0); if (_g.Scene.Ground(near) is float y && Mathf.Abs(y - v.Position.y) < 60) near.y = far.y = y; Note($"{v.Data.Name} at {Own(v.Position)}: shown {v.Visible}, usable {v.Research}, uses {v.Uses}"); if (v.Visible) continue; Judge(_g.Scene.Reveal(far, r) == null && !v.Visible, "not seen from farther away"); _g.PlaceLeader(near); yield return Wait(3); bool came = _g.Scene.Reveal(_g.Player.transform.position, r) == v; Judge(came && v.Visible, v.Data.Name + " shows itself"); yield return new WaitForSeconds(2); Judge(v.Coming <= 0 && Main.Usable(v), "it is all there and can be used"); int Bag() => _g.State.Money + _g.State.Items.Sum(i => i.Value); int had = Bag(); _g.Touched(v); bool ok = false; yield return Settle(12, b => ok = b); yield return Wait(20); Note($"  gave {Bag() - had}, {(ok ? "" : "still busy, ")}{_g.Ui.ToastText.Replace("\n", " / ")}");
            }
            Judge(n > 0, n + " hidden things");
        }
        /// The camera stays on the leader's side of a closed door, nobody walks through it, it is drawn from afar and its back has a picture.
        IEnumerator Doors()
        {
            Note($"{Batch.Turned} backs got the picture of the front"); SceneView s = _g.Scene; Vector3 up = Vector3.up * 45; foreach (SceneObjectView v in s.Objects.Where(o => o.Barrier && o.Visible && o.Object != null && (o.Data.Type == 0 || o.Data.Type == 5) && o.Object.GetComponentInChildren<Renderer>().bounds.size.magnitude > 120 && Mathf.Min(o.Object.GetComponentInChildren<Renderer>().bounds.size.x, o.Object.GetComponentInChildren<Renderer>().bounds.size.z) < 40).ToList())
            {
                Bounds box = v.Object.GetComponentInChildren<Renderer>().bounds; Vector3 mid = box.center; int tried = 0, bad = 0, passed = 0; Vector3 thin = box.size.x < box.size.z ? Vector3.right : Vector3.forward; for (int a = 0; a < 6; a++)
                {
                    Vector3 d = Quaternion.Euler(0, a % 2 * 180 + (a / 2 - 1) * 35, 0) * thin, at = mid + d * 60; at.y = box.min.y; if (!s.Footing(at, 60, 120, out float y)) continue; at.y = y; if (s.Solid.Blocks(at + up, at + up - d * 40) || v.Ray(at + up, -d, 200) >= 200) continue; tried++; _g.PlaceLeader(at); _g.Player.Face(Space.YawOf(d)); _g.Rig.SetMode(0); _g.Rig.Follow(); _g.Rig.Collide = true; _g.Rig.Yaw = Space.YawOf(d); _g.Rig.Pitch = 12; _g.Rig.Distance = 300; yield return Wait(4); Vector3 way = _g.Rig.Camera.transform.position - at - up; if (v.Ray(at + up, way.normalized, way.magnitude) < way.magnitude - 1) bad++;
                    if (v.Solid) { Vector3 q = at; string way2 = ""; for (int i = 0; i < 20; i++) { q = s.Move(q, -d * 8, 14); way2 += $" {Vector3.Dot(q - mid, thin):0}{(v.Near(q + Vector3.up * 25, 14, out _) ? "*" : "")}"; } if (Vector3.Dot(q - mid, thin) * Vector3.Dot(at - mid, thin) < 0) { passed++; Note($"  way {Own(at)} -> {Own(q)} box {Own(box.min)} {Own(box.max)}:{way2}"); } }
                }
                Judge(bad == 0 && passed == 0, $"{v.Data.Name} type {v.Data.Type} at {Own(v.Position)}: {tried} places before it, camera behind it {bad}, walked through {passed}, always drawn {v.Always}");
            }
        }
        /// -funcs func7005,func1023: skips the story after each of several times; afterwards the leader stands on the ground.
        IEnumerator Skips()
        {
            string[] at = Arg("-walk").Split('/'); int progress = _g.State.Shared[0]; foreach (string f in (Arg("-funcs") ?? "func7005").Split(',')) foreach (float after in new[] { 0.3f, 1.5f, 3f, 5f, 7f, 99f })
            {
                yield return Fresh(at[0], at[1], progress); _g.Safe = 1000; if (!_g.Scripts.Push(at[0], f)) { Debug.LogError("no " + f); break; } if (after < 99) { yield return new WaitForSeconds(after); _g.Story.Skip(); } float until = Time.realtimeSinceStartup + 30; while ((_g.Scripts.Busy || _g.Loading) && Time.realtimeSinceStartup < until) { if (_g.Ui.DialogOpen) { _g.Ui.CompleteText(); _g.Ui.CloseTalk(); } if (_g.Windows.Count > 0) Dismiss(); if (_g.Ui.MenuOpen) _g.Ui.Confirm(); yield return null; } yield return new WaitForSeconds(after < 99 ? 6 : 1); Vector3 p = _g.Player.transform.position; Judge(_g.Scene.Footing(p, 12, 12, out _) && !_g.Scripts.Busy && !_g.Locked, $"{f} {(after < 99 ? $"skipped after {after:0.0} s" : "played to its end")}: {_g.Scene.name} {Own(p)}, busy {_g.Scripts.Busy}, locked {_g.Locked}, moving {_g.Glides.Count}");
            }
        }
        /// Loads a game that was kept in the air, under the place or beside it; also the way out of the menu.
        IEnumerator Stucks()
        {
            Vector3 good = _g.Player.transform.position; foreach (string where in (Arg("-at") ?? "0,-400,0;9000,0,9000").Split(';')) foreach (bool load in new[] { true, false })
            {
                Vector3 bad = Spot(where); _g.PlaceLeader(good); yield return Wait(2); _g.Player.transform.position = bad; if (load) { if (!_g.SaveGame(3)) { Debug.LogError("not saved"); continue; } _g.Player.transform.position = good; _g.LoadGame(3); yield return null; while (_g.Loading) yield return null; bool ok = false; yield return Settle(10, b => ok = b); } else if (!_g.Escape()) Debug.LogError("no way out from " + where); yield return Wait(10); Vector3 p = _g.Player.transform.position; int free = 0; for (int a = 0; a < 8; a++) if ((_g.Scene.Move(p, Quaternion.Euler(0, a * 45, 0) * Vector3.forward * 30, 14) - p).magnitude > 15) free++; bool ground = _g.Scene.Footing(p, 20, 20, out _); Judge(ground && free >= 3, $"{(load ? "loaded" : "got out")} from {where}: {Own(p)}, ground {ground}, {free} of 8 ways open");
            }
        }
        /// The wine that has to be caught in the air.
        IEnumerator Wines()
        {
            yield return Settle(60, b => { }); Judge(_g.Leap.Always, "here one may leap everywhere"); yield return Wait(3); int Had() => _g.State.Items.Where(i => i.Key == "3253").Sum(i => i.Value); var l = _g.Scene.Objects.Where(o => o.Data.Name.StartsWith("wine") && o.Visible).ToList(); int got = 0, tried = 0; Note(l.Count + " jars");
            foreach (SceneObjectView v in l)
            {
                if (tried >= 12) break; float best = float.MaxValue; Vector3 from = default; for (int a = 0; a < 24; a++) for (float r = 30; r <= 75; r += 15) { Vector3 q = v.Position + Quaternion.Euler(0, a * 15, 0) * Vector3.forward * r; if (!_g.Scene.Footing(q, 10, 80, out float y)) continue; float d = Mathf.Abs(r - 50); if (d < best) { best = d; from = new Vector3(q.x, y, q.z); } } if (best > 60) continue; tried++; yield return new WaitForSeconds(1.2f); _g.PlaceLeader(from); Vector3 to = v.Position - from; to.y = 0; _g.Player.Face(Space.YawOf(to)); yield return Wait(3); int had = Had(); bool may = _g.Leap.Inside, flew = false; _g.AutoHold = true; yield return new WaitForSeconds(0.5f); _g.AutoHold = false; for (float t = 0; t < 3 && (t < 0.3f || _g.Leap.Flying); t += Time.deltaTime) { flew |= _g.Leap.Flying; yield return null; } bool done = false; yield return Settle(6, b => done = b); if (Had() > had) got++; Note($"  {v.Data.Name}: stood {Own(from)}, {v.Position.y - from.y:0} above, may leap {may}, flew {flew}, jars {had} -> {Had()}, gone {!v.Visible}");
            }
            Judge(tried > 0 && got * 2 >= tried, $"{got} of {tried} jars caught");
        }
        /// -funcs func2002 : at every line of the talk, who stands beside the original picture and is still drawn?
        IEnumerator Leaves()
        {
            foreach (string f in Arg("-funcs").Split(','))
            {
                if (!_g.Scripts.Push(_g.Scene.World, f)) { Debug.LogError("no " + f); continue; } float until = Time.realtimeSinceStartup + 50; int said = 0, hidden = 0, idle = 0; Camera c = _g.Rig.Camera; var still = new Dictionary<string, int>(); while (Time.realtimeSinceStartup < until && idle < 5)
                {
                    Time.timeScale = 5; if (!_g.Movie.Finished) _g.Movie.Close(); if (_g.Ui.DialogOpen)
                    {
                        said++; yield return new WaitForSeconds(0.7f); hidden = Mathf.Max(hidden, _g.Wings.Hidden); foreach (SceneNpcView v in _g.Scene.Npcs) { if (!v.Visible || v.Actor == null || !v.Actor.Visible) continue; float at = Wings.Across(c, v.Actor, out float half); if (Mathf.Abs(at) > 2 || Mathf.Abs(at) - half < 1 || Mathf.Abs(at) - half > c.aspect / (4f / 3f)) continue; bool drawn = v.Actor.GetComponentsInChildren<Renderer>().Any(x => !x.forceRenderingOff); string k = v.Name + (drawn ? " drawn" : " faded"); still.TryGetValue(k, out int n); still[k] = n + 1; if (Arg("-each") != null) Note($"  {v.Name} at {at:0.00} (half {half:0.00}) {(drawn ? "drawn" : "faded")}, moving {v.Actor.Moving}: {_g.Ui.DialogPlain.Replace("\n", " ")}"); } _g.Ui.CompleteText(); _g.Ui.CloseTalk(); _g.Sound.StopVoice();
                    }
                    else if (_g.Ui.MenuOpen) _g.Ui.Confirm(); else if (_g.Windows.Count > 0) { Dismiss(); yield return Wait(2); } else if (!_g.Loading && !_g.Scripts.Busy) idle++; else idle = 0; yield return null;
                }
                Time.timeScale = 1; Note($"{f}: {said} lines, {hidden} faded at most; beside the original picture: {string.Join(", ", still.Select(x => x.Key + " " + x.Value))}, over {!_g.Scripts.Busy}, left hidden {_g.Wings.Hidden}");
            }
        }
    }
}
