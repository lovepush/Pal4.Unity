// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of dead ends: wherever a script puts the leader down, there has to be a way on from there.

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
        sealed class Landing { public Outlook O; public int First, Last, Times; public HashSet<string> Out = new HashSet<string>(), Hops = new HashSet<string>(); }
        static readonly string[] Books = Enumerable.Range(1, 20).Select(i => $"M{i:00}").Concat(Enumerable.Range(1, 14).Select(i => $"Q{i:00}")).Concat(new[] { "worldMap", "script" }).ToArray(); string Stage => _g.Scene.World + "/" + _g.Scene.Variant;
        /// -traps all [-part 0/4] [-progress 150100-161200] [-dry 1]: every place where a script puts the leader down, at every step of the story: can he walk to something that leads out of there?
        /// -traps gates: the way between 琼华派 and 太一仙径 before and after it has risen, by the scripts of the gates and the big map, old saves behind the barrier, and the way out of the menu.
        IEnumerator TrapsTest() { yield return Ready("M09/1", 150100); _g.Cheats.Peace = true; _g.Cheats.Floor = 1; DryHost.Stands = true; _plan = _plan ?? new Planner(_g, Books); if (Arg("-traps") == "gates") yield return RisenGates(); else yield return Landings(); Finish(); }

        /// Tries the scripts without the game: from the big map and from every story that moves on, through all gates, as long as the story stays where it is.
        IEnumerator Landings()
        {
            float began = Time.realtimeSinceStartup, slice = began; var values = new SortedSet<int>(); foreach (string b in Books) { CsbModule m = _g.Scripts.Module(b)?.Module; if (m == null) continue; foreach (CsbFunction f in m.Functions) for (int i = 1; i < f.Code.Length; i++) { int v = (int)(uint)f.Code[i].Operand, w = (int)(uint)f.Code[i - 1].Operand; if (f.Code[i].Op == 95 && f.Code[i - 1].Op == 99 && w == -1) values.Add(v); if (f.Code[i].Op == 100 && v == -1 && f.Code[i - 1].Op == 2) values.Add(w); } } values.RemoveWhere(v => v < 10000 || v > 170000);
            string At(Outlook o) => o.Place + "|" + (o.Lands.HasValue ? DryHost.Around(o.Lands.Value) : "?"); var roots = new Dictionary<int, Dictionary<string, Outlook>>(); void Root(Outlook o) { int p = o.Shared[0]; if (p >= 50100 && o.Shared[6] == 0) o.Shared[6] = 1; if (!roots.TryGetValue(p, out var l)) l = roots[p] = new Dictionary<string, Outlook>(); if (!l.ContainsKey(At(o))) l[At(o)] = o; } Outlook Enter(string w, string s, int p) { var o = new Outlook { Shared = Told(p) }; new DryHost(_g, o, new List<int>()).Arrive(w, s, ""); return o; }
            foreach (string place in Places())
            {
                string[] at = place.Split((char)47); PlaceFiles f = PlaceFiles.Of(at[0], at[1]); if (!_plan.Tells(at[0], $"{at[0]}_{at[1]}_init") && !f.Events.Any(e => _plan.Tells(at[0], e.Script)) && !f.Npcs.Any(e => _plan.Tells(at[0], e.Script)) && !f.Objects.Any(e => _plan.Tells(at[0], e.Script)) && !f.Monsters.Any(e => _plan.Tells(at[0], e.Cache.Text("AAB_MST_ESSBEH_script_func")))) continue;
                foreach (int p in values) { if (Passing(p) && place != "Q06/Q06Q" && (p != 60800 || at[0] == "Q06")) continue; Outlook o = Enter(at[0], at[1], p); if (o.Shared[0] != p) { if (!o.Over) Root(o); continue; } foreach (Deal d in _plan.Deals(o, true)) if (_plan.Tells(at[0], d.Script)) foreach (Outlook n in _plan.Try(o, d)) if (!n.Over && n.Shared[0] > p) Root(n); if (Time.realtimeSinceStartup - slice > 0.2f) { yield return null; slice = Time.realtimeSinceStartup; } }
            }
            foreach (int p in roots.Keys) values.Add(p); string[] range = (Arg("-progress") ?? "0-999999").Split((char)45); Note($"{values.Count} steps of the story, {roots.Sum(x => x.Value.Count)} places where one of them begins, {Time.realtimeSinceStartup - began:0} s");
            string State(Outlook o, bool people = false) => string.Join(",", o.Shared) + string.Join(",", o.Seen.Where(x => people || x.Key.StartsWith("object/") || x.Key.StartsWith("event/")).Select(x => x.Key + x.Value).OrderBy(x => x)); /* what can be done in a place does not depend on where he stands */ var acts = new Dictionary<string, List<(string name, List<Outlook> all)>>();
            /* there it does */ var climbs = new HashSet<string>(Books.Where(b => _g.Scripts.Module(b) is ModuleState m && m.Module.Functions.Any(f => _plan.Calls(b, f.Name, "giPlayerCurrentGetPosY"))), StringComparer.OrdinalIgnoreCase); string[] only = Arg("-of")?.Split((char)44);
            var found = new Dictionary<string, Landing>(); int nodes = 0, blind = 0; foreach (int p in values.Where(v => v >= int.Parse(range[0]) && v <= int.Parse(range[1])).ToList())
            {
                var todo = new Queue<Outlook>(); var seen = new HashSet<string>(); void Add(Outlook o) { if (seen.Add(At(o))) todo.Enqueue(o); } if (roots.TryGetValue(p, out var first)) foreach (Outlook o in first.Values) Add(o);
                if (!Passing(p)) { var map = new DryHost(_g, new Outlook { Shared = Told(p) }, new List<int>()); map.Run("worldMap", "init"); foreach (string c in WorldMapWindow.Codes) if (map.Opens(c)) { var h = new DryHost(_g, new Outlook { Shared = Told(p) }, new List<int>()); h.Run("worldMap", c); h.O.Lands = h.Lands; Add(h.O); } }

                while (todo.Count > 0)
                {
                    Outlook o = todo.Dequeue(); nodes++; var l = new Landing { O = o, First = o.Shared[0], Last = o.Shared[0], Times = 1 }; string here = o.Place + State(o, true) + (climbs.Contains(o.World) ? At(o) : ""); if (!acts.TryGetValue(here, out var can)) { can = acts[here] = new List<(string, List<Outlook>)>(); foreach (Deal d in _plan.Deals(o, true))
                    {
                        if (d.Kind == (char)106 || d.Kind == (char)102 || d.Kind == (char)101 || d.Kind != (char)111 && !_plan.Tells(o.World, d.Script) && !_plan.Calls(o.World, d.Script, "giArenaLoad", "giShowWorldMap", "giPlayerCurrentSetPos", "giPlayerCurrentWalkTo", "giPlayerCurrentMovment")) continue; can.Add((d.Kind + ":" + d.Name, _plan.Try(o, d))); if (Time.realtimeSinceStartup - slice > 0.2f) { yield return null; slice = Time.realtimeSinceStartup; }
                    } }
                    foreach (var (name, results) in can)
                    {
                        foreach (Outlook n in results)
                        {
                            if (n.Over || n.Shared[0] != p) { l.Out.Add(name); continue; } if (n.Place != o.Place) { l.Out.Add(name); Add(n); } else if (n.Put && (!o.Lands.HasValue || Far(n.Lands.Value, o.Lands.Value) > 100)) { l.Hops.Add(name); Add(n); }
                        }
                    }
                    if (!o.Lands.HasValue) { blind++; continue; } if (only != null && !only.Contains(o.World)) continue; string key = At(o) + "|" + string.Join(",", o.Seen.Where(x => x.Key.StartsWith("object/") || x.Key.StartsWith("event/")).Select(x => x.Key + x.Value).OrderBy(x => x)) + "|" + string.Join(",", l.Out.OrderBy(x => x)) + "|" + string.Join(",", l.Hops.OrderBy(x => x)); if (found.TryGetValue(key, out Landing had)) { had.Times++; had.Last = Math.Max(had.Last, o.Shared[0]); } else found[key] = l;
                }
            }
            List<Landing> all = found.Values.OrderBy(l => l.O.Place, StringComparer.Ordinal).ThenBy(l => l.First).ToList(); Note($"{nodes} landings, {blind} more by a story that does not say where, {all.Count} different ones, {Time.realtimeSinceStartup - began:0} s"); if (Arg("-dry") != null) { foreach (Landing l in all) Note($"{l.O.Place} {Own(Space.V(l.O.Lands.Value))} {l.First}-{l.Last} x{l.Times}: {string.Join(" ", l.Out)} / {string.Join(" ", l.Hops)}"); yield break; }
            /* those that find the place in the same state need it only once */ var turns = all.GroupBy(l => l.O.Place + "|" + State(l.O)).ToList(); Note($"{turns.Count} states of places");
            string[] part = (Arg("-part") ?? "0/1").Split((char)47); int turn = 0, good = 0; foreach (var same in turns)
            {
                if (turn++ % int.Parse(part[1]) != int.Parse(part[0])) continue; bool loaded = false; foreach (Landing l in same) { Outlook o = l.O; string what = $"{o.Place} {Own(Space.V(o.Lands.Value))} at {l.First}{(l.Last > l.First ? "-" + l.Last : "")}"; if (!loaded) { _g.NewState(); _g.InGame = true; Array.Copy(o.Shared, _g.State.Shared, 64); yield return Fresh(o.World, o.Scene + (o.Variant != o.Scene ? ":" + o.Variant : ""), l.First); if (_g.Scripts.Busy || _g.Loading) { /* a story begins there */ bool told = false; float till = Time.realtimeSinceStartup + 60; while (!told && Time.realtimeSinceStartup < till) { if (_g.Battle != null) yield return Won(); Time.timeScale = 5; yield return Settle(8, b => told = b); } Time.timeScale = 1; if (_g.Battle != null) { Debug.LogError("wrong: a fight that does not end: " + what); yield break; } if (!told) { Note($"-- {what}: a story that does not end in a minute, {_g.Scripts.Where}"); _g.Scripts.Reset(); while (_g.Loading) yield return null; break; } } if (_g.Scene == null) { if (_g.Ui.TitleShown) { Note($"-- {what}: a story with a limit of time, over"); _g.LeaveTitle(); _g.Ui.CloseMenu(); } else Debug.LogError("wrong: not loaded: " + what); break; } if (o.Place == "M07/4" && l.First >= 41000 && l.First < 50100) { /* the story there has opened this one */ _g.Scene.Object("MO001")?.Machine?.Touch(); yield return new WaitForSeconds(5); } } if (_g.State.Shared[0] != l.First || !Stage.Equals(o.Place, StringComparison.OrdinalIgnoreCase)) { Note($"-- {what}: the story goes on by itself, to {Stage} at {_g.State.Shared[0]}"); break; }
                if (!loaded) foreach (var x in o.Seen) { int i = x.Key.IndexOf((char)47); string n = x.Key.Substring(i + 1); if (x.Key.StartsWith("event/")) _g.Scene.SetEvent(n, x.Value); else if (x.Key.StartsWith("object/")) _g.Scene.SetObject(n, x.Value); } loaded = true; _g.PlaceLeader(Space.V(o.Lands.Value)); yield return null; string way = null; int size = 0; yield return WayOut(l.Out, l.Hops, (w, n) => { way = w; size = n; }); if (way != null) { good++; if (way.StartsWith("hop") || way.StartsWith("float") || way.StartsWith("leap") || way.StartsWith("fight") || _tried.Length > 0) Note($"-- {what}: {size} places, {way}"); } else Debug.LogError($"wrong: {what}: {size} places and no way on, nearest{_tried}, came by {o.By}; there should be {string.Join(" ", l.Out)} / {string.Join(" ", l.Hops)}"); }
            }
            Note($"{good} landings have a way on, {Time.realtimeSinceStartup - began:0} s");
        }
        /// A fight of the story is won at once; a scene that is loaded while one goes on would wait for it for ever.
        IEnumerator Won()
        {
            float end = Time.realtimeSinceStartup + 40; Time.timeScale = 8; while (_g.Battle != null && Time.realtimeSinceStartup < end) { BattleView b = _g.Battle; if (b.Ready && b.Rules != null && !b.Rules.Over) { if (!b.Auto) b.ToggleAuto(); b.Rules.Defeat(); } _g.AutoConfirm = true; yield return null; } _g.AutoConfirm = false; Time.timeScale = 1;
        }
        /// Steps in the middle of a story: from 太一仙径 it takes him through the front yard straight into the hall, and from one dream to the next. Nobody is led by the keys there.
        static bool Passing(int p) => p == 60800 || p == 140800;
        static int[] Told(int p) { var a = new int[64]; a[0] = p; /* the machine of M07 has been worked before the story gets there */ if (p >= 50100) a[6] = 1; return a; } static float Far(Vec3 a, Vec3 b) => (Space.V(a) - Space.V(b)).magnitude;

        string _tried = ""; /// Walks from where the leader stands until he comes to one of these; the first kind leads out, the second only to somewhere else in the same place. When there is none, he works what he can reach and looks again; at last a float will do.
        IEnumerator WayOut(HashSet<string> out1, HashSet<string> hops, Action<string, int> done)
        {
            SceneView s = _g.Scene; const float r = 14; _tried = ""; bool Asked(string n) => out1.Contains(n) || hops.Contains(n); var near = new List<(string n, Func<Vector3> at, float far, bool high)>(); foreach (SceneNpcView n in s.Npcs) if (n.Visible && Asked("n:" + n.Name)) near.Add(("n:" + n.Name, () => n.Actor != null ? n.Actor.transform.position : n.Position, 100, true)); foreach (SceneObjectView v in s.Objects) if (v.Visible && Asked("o:" + v.Data.Name)) near.Add(("o:" + v.Data.Name, () => v.Position, v.Range + 14, v.High)); foreach (SceneMonsterView m in s.Monsters) if (m.Visible && Asked("m:" + m.Data.Name)) near.Add(("m:" + m.Data.Name, () => m.Actor != null ? m.Actor.transform.position : m.Home, 300, true));
            string Hit(Vector3 p) { string hop = null; Vector3 c = p + Vector3.up * r * 1.8f; foreach (SceneEventView e in s.Events) { if (!e.Active) continue; string n = (e.Data.Type == 1 ? "t:" : "c:") + e.Data.Name; if (!Asked(n) || !e.Shape.Near(c, r * 1.4f, out _) && !e.Shape.Holds(p, r)) continue; if (out1.Contains(n)) return n; hop = n; } foreach (var x in near) { Vector3 d = x.at() - p; float up = Mathf.Abs(d.y); d.y = 0; if ((!x.high || up < 90) && d.magnitude < x.far) { if (out1.Contains(x.n)) return x.n; hop = x.n; } } return hop == null ? null : "hop " + hop; }
            Vector3 start = _g.Player.transform.position; if (!s.Footing(start, 60, 60, out float y0)) { done(null, 0); yield break; } start.y = y0; string best = null; var all = new List<Vector3>(); var worked = new HashSet<SceneObjectView>(); for (int round = 0; round < 5; round++)
            {
                foreach (float cell in new[] { 30f, 18f })
                {
                    (int, int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / 40), Mathf.RoundToInt(p.z / cell)); all.Clear(); all.Add(start); var seen = new HashSet<(int, int, int)> { Key(start) }; var todo = new Queue<Vector3>(); todo.Enqueue(start); float until = Time.realtimeSinceStartup + 40, slice = Time.realtimeSinceStartup;
                    while (todo.Count > 0 && Time.realtimeSinceStartup < until) { Vector3 p = todo.Dequeue(); string hit = Hit(p); if (hit != null) { best = hit; if (!hit.StartsWith("hop")) break; } for (int a = 0; a < 8; a++) { Vector3 q = s.Move(p, Quaternion.Euler(0, a * 45, 0) * Vector3.forward * (a % 2 == 0 ? cell : cell * 1.414f), r); if (seen.Add(Key(q))) { todo.Enqueue(q); all.Add(q); } } if (Time.realtimeSinceStartup - slice > 0.2f) { yield return null; slice = Time.realtimeSinceStartup; } } if (best != null || all.Count > 3000) break;
                }

                if (best != null) break; float Far2(SceneObjectView v) { float far = float.MaxValue; foreach (Vector3 p in all) if (!v.High || Mathf.Abs(p.y - v.Position.y) < 90) far = Mathf.Min(far, new Vector2(p.x - v.Position.x, p.z - v.Position.z).magnitude); return far; } var next = s.Objects.Where(v => Main.Usable(v) && v.Machine != null && !v.Machine.Chest && !v.Saver && v.Data.Type != 2 && !worked.Contains(v) && Far2(v) < v.Range + 10).ToList(); if (next.Count == 0) break; Time.timeScale = 6; foreach (SceneObjectView v in next) { worked.Add(v); _tried += " " + v.Data.Name; v.Machine.Touch(); } float end = Time.time + 25; yield return new WaitForSeconds(5); bool over = false; yield return Settle(6, b => over = b); while (Time.time < end && s != null && s.Objects.Any(v => v.Data.Type == 5 && v.Machine != null && v.Machine.Running && v.Machine.Uses != 0)) yield return null; Time.timeScale = 1; if (_g.Scene != s) { done("worked" + _tried, all.Count); yield break; }
            }
            if (best != null && _tried.Length > 0) best += " after" + _tried; if (best == null) foreach (SceneObjectView v in s.Objects) if (v.Data.Type == 2 && v.Visible && all.Any(p => Mathf.Abs(p.y - v.Position.y) < 150 && new Vector2(p.x - v.Position.x, p.z - v.Position.z).magnitude < 200)) { best = "float " + v.Data.Name; break; }
            if (best == null) foreach (SceneEventView e in s.Events) if (e.Active && e.Data.Type == 2 && e.Data.Points.Any(q => { Vector3 at = Space.V(q); return all.Any(p => (p - at).magnitude < 200); })) { best = "leap " + e.Data.Name; break; }
            if (best == null) foreach (SceneMonsterView m in s.Monsters) if (m.Visible) { Vector3 at = m.Actor != null ? m.Actor.transform.position : m.Home; if (all.Any(p => (p - at).magnitude < 300)) { best = "fight " + m.Data.Name; break; } }
            if (best == null) { foreach (var x in near) _tried += $" {x.n} {all.Min(p => (p - x.at()).magnitude):0}"; foreach (SceneEventView e in s.Events) if (e.Active && (Asked("t:" + e.Data.Name) || Asked("c:" + e.Data.Name))) { float far = 9999; foreach (Vector3 p in all) if (e.Shape.Near(p + Vector3.up * 25, Mathf.Min(far, 600), out Vector3 z)) far = Mathf.Min(far, (z - p).magnitude); _tried += $" {e.Data.Name} {far:0}"; } } done(best, all.Count);
        }

        /// Runs a script as its area would, gives this answer to its question, flies to this place and waits until all is over.
        IEnumerator Answer(string world, string func, int pick, string fly, Action<bool> done)
        {
            if (!_g.Scripts.Push(world, func)) { done(false); yield break; } float end = Time.realtimeSinceStartup + 45; int idle = 0; while (idle < 12 && Time.realtimeSinceStartup < end)
            {
                if (!_g.Movie.Finished) _g.Movie.Close(); else if (_g.Ui.DialogOpen) { _g.Ui.CompleteText(); _g.Ui.CloseTalk(); _g.Sound.StopVoice(); } else if (_g.Ui.MenuOpen) { if (_g.Windows.Count == 0 && pick >= 0) { _g.Ui.Highlight(pick); pick = -1; } _g.Ui.Confirm(); for (int i = 0; i < 6 && _g.Ui.MenuOpen; i++) yield return null; } else if (Top is WorldMapWindow w) { if (fly != null) { w.Choose(Array.IndexOf(WorldMapWindow.Codes, fly)); fly = null; } } else if (_g.Windows.Count > 0) Dismiss(); else if (_g.Loading || _g.Scripts.Busy) idle = 0; else idle++; yield return null;
            }
            done(idle >= 12);
        }
        /// He can be led by the keys, and gets to a way out on foot.
        IEnumerator FreeHere(string what)
        {
            Vector3 from = _g.Player.transform.position; float went = 0; bool locked = _g.Locked || _g.Scripts.Busy; foreach (Vector2 d in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left }) { Vector3 was = _g.Player.transform.position; _g.AutoMove = d; yield return new WaitForSecondsRealtime(0.4f); _g.AutoMove = null; went = Mathf.Max(went, (_g.Player.transform.position - was).magnitude); if (_g.Scripts.Busy || _g.Loading) break; } bool ran = _g.Scripts.Busy || _g.Loading; if (ran) { bool over = false; yield return Settle(20, b => over = b); while (_g.Loading) yield return null; } _g.PlaceLeader(from); yield return null; var ways = new HashSet<string>(_g.Scene.Events.Where(e => e.Active && e.Data.Type == 1 && _plan.Calls(_g.Scene.World, e.Data.Script, "giArenaLoad", "giShowWorldMap")).Select(e => "t:" + e.Data.Name)); string way = null; int size = 0; yield return WayOut(ways, new HashSet<string>(), (w, n) => { way = w; size = n; });
            Expect(!locked && went > 20 && way != null, $"{what}: in {Stage} at {Own(from)}, locked {locked}, goes {went:0}, way out {way ?? "none"} after {size} places");
        }
        IEnumerator RisenGates()
        {
            int gate = Array.IndexOf(WorldMapWindow.Codes, "Q06"); foreach (int p in new[] { 150100, 160200, 161000, 161100, 161200 })
            {
                yield return Fresh("M09", "1", p); foreach (string c in WorldMapWindow.Codes) _g.State.Set("map/" + c, 1); WorldMapWindow w = _g.WorldMap(null); yield return Wait(5); string open = string.Join(" ", WorldMapWindow.Codes.Where(c => _g.State.Get("map/" + c, 0) == 1)); Expect(open.Contains("Q06") == p < 160200 && open.Contains("M19") == p >= 161100, $"the map at {p}: {open}"); if (p >= 160200) { w.Choose(gate); yield return new WaitForSecondsRealtime(1); Expect(Top == w && _g.Scene.World == "M09", "nobody flies to a place that is not there"); } _g.CloseWindows(); _g.Ui.CloseMenu(); yield return Wait(3);
            }
            foreach (int p in (Arg("-at") ?? "70200,70500,90100,100100,120200,140100,150100,160200,161100,161200").Split((char)44).Select(int.Parse)) { yield return Fresh("Q06", "Q06Q", p); bool ok = false; yield return Answer("Q06", "func1069", 0, null, b => ok = b); Expect(ok && Stage == "M09/3", $"down from 琼华派 at {p}: {Stage}, the script is over: {ok}"); yield return FreeHere($"after the gate at {p}"); }
            foreach (int p in new[] { 161200 }) { yield return Fresh("M19", "1", p); bool ok = false; yield return Answer("M19", "func1003", 0, "M09", b => ok = b); Expect(ok && Stage == "M09/1", $"from the risen 琼华派 to 太一仙径 at {p}: {Stage}, the script is over: {ok}"); yield return FreeHere($"after the flight at {p}"); }

            Vector3 trap = Space.V(-1458.64f, 1122.77f, 2866.75f); foreach (int p in new[] { 150100, 160200, 161200 })
            {
                yield return Fresh("M09", "3", p); _g.Player.transform.position = trap; if (!_g.SaveGame(3)) { Debug.LogError("wrong: not saved"); continue; } _g.LoadGame(3); yield return null; while (_g.Loading) yield return null; bool ok = false; yield return Settle(10, b => ok = b); yield return Wait(5); Vector3 at = _g.Player.transform.position; Expect((at - trap).magnitude > 300 == p >= 160200, $"a save behind the barrier at {p}: {Own(trap)} -> {Own(at)}"); yield return FreeHere($"after loading at {p}");
                yield return Fresh("M09", "3", p); float r = _g.Player.Radius, t = Time.realtimeSinceStartup; HashSet<(int, int, int)> closed = _g.Scene.Pocket(trap, r); float t1 = Time.realtimeSinceStartup; Expect((closed != null) == p >= 160200, $"the ground there is closed at {p}: {closed != null}, {closed?.Count ?? 0} places, {(t1 - t) * 1000:0} ms"); if (closed != null) { Vector3? q = _g.Scene.Beyond(trap, r, closed); Expect(q.HasValue && Space.Back(q.Value).Z < 2420, $"the nearest ground outside, before the barrier: {(q.HasValue ? Own(q.Value) : "none")}, {(Time.realtimeSinceStartup - t1) * 1000:0} ms"); }
                _g.Player.transform.position = trap; Expect(_g.Escape(), "the way out of the menu works"); yield return Wait(5); yield return FreeHere($"after 脱困 at {p}");
            }
            { yield return Fresh("M09", "3", 160200); bool ok = false; yield return Answer("M09", "EarthBall", -1, null, b => ok = b); Expect(ok && Stage == "M09/1", "土灵珠 leads to " + Stage); yield return FreeHere("after 土灵珠"); }
        }
    }
}
