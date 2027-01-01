// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of everything that stands in the way: doors, barriers, traps, turning rings and gates.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        static readonly Vector3 Hip = Vector3.up * 25.2f;
        /// Whether a face of the thing lies between two places.
        static bool Cut(SceneObjectView v, Vector3 a, Vector3 b) { Vector3 d = b - a; float m = d.magnitude; return m > 0.001f && v.Ray(a, d / m, m) <= m; }
        /// All around somebody are faces of the thing, and two of them so near that nobody fits in between.
        static bool Shut(SceneObjectView v, Vector3 c) { var l = new float[8]; for (int k = 0; k < 8; k++) { l[k] = v.Ray(c, Quaternion.Euler(0, k * 45, 0) * Vector3.forward, 400); if (l[k] > 400) return false; } for (int k = 0; k < 4; k++) if (l[k] + l[k + 4] < 60) return true; return false; }
        static List<(Vector3 a, Vector3 b, Vector3 c)> Faces(SceneObjectView v) { Transform t = v.Object.transform; return v.Shape().Pieces().Select(x => (t.TransformPoint(x.a), t.TransformPoint(x.b), t.TransformPoint(x.c))).ToList(); }
        /// Walks straight and at a slant against the upright faces of a thing, from both sides. The way of the middle must never go through one of them.
        (int tried, int through, string where) Against(SceneView s, SceneObjectView v)
        {
            var l = new List<(float big, Vector3 at, Vector3 n)>(); foreach (var (a, b, c) in Faces(v))
            {
                Vector3 n = Vector3.Cross(b - a, c - a); float area = n.magnitude / 2; if (area < 4) continue; n /= area * 2; if (Mathf.Abs(n.y) > 0.5f) continue; n.y = 0; n.Normalize(); Vector3 mid = (a + b + c) / 3; l.Add((area, mid, n)); if (area > 1500) foreach (Vector3 far in new[] { a, b, c }) { l.Add((area * 0.5f, Vector3.Lerp(mid, far, 0.5f), n)); l.Add((area * 0.4f, Vector3.Lerp(mid, far, 0.8f), n)); }
            }
            l = l.OrderByDescending(x => x.big).Take(300).ToList(); int left = 0, tried = 0, through = 0, step = Mathf.Max(1, l.Count / 14); string where = "";
            for (int i = 0; i < l.Count && tried < 60; i += step) foreach (int side in new[] { 1, -1 })
            {
                Vector3 n = l[i].n * side, start = l[i].at + n * 45; if (!s.Floor.Floor(start, 40, 220, out float y)) continue; start.y = y; Vector3 hip = start + Hip; float hit = v.Ray(hip, -n, 90); if (hit > 90 || hit < 16 || v.Near(hip, 14, out _) || s.Wall.Near(hip, 14, out _) || /* inside of a thick rock: he may leave */ v.Holds(hip, 14, n)) continue; Vector3 end = start - n * (hit + 25); if (!s.Floor.Floor(end, 25, 60, out _) || s.Wall.Blocks(hip, end + Hip)) continue;
                foreach (float slant in new[] { 0f, 35, -35 }) { tried++; Vector3 q = start, way = Quaternion.Euler(0, slant, 0) * -n; for (int k = 0; k < 30; k++) { Vector3 was = q; q = s.Move(q, way * 6, 14); if (!Cut(v, was + Hip, q + Hip)) continue; /* out of a rock, through the back of its faces: whoever is inside may leave */ if (v.Ray(was + Hip, (q - was).normalized, (q - was).magnitude, true) > 60) { left++; break; } through++; if (where.Length < 60) where += " " + Own(q); if (only1) { Vector3 e = start; for (int j = 0; j <= k; j++) { float d = v.Near(e + Hip, 30, out Vector3 z) ? (e + Hip - z).magnitude : 99; Note($"    step {j}: {e - v.Position:0.00}, {d:0.0} from {z - v.Position:0.0}, shut in {v.Holds(e + Hip, 14, e + Hip - z)}, wall {s.Wall.Near(e + Hip, 14, out _)}, open {s.Open(e, 14)}, around {string.Join(" ", Enumerable.Range(0, 8).Select(i => { float a = v.Ray(e + Hip, Quaternion.Euler(0, i * 45, 0) * Vector3.forward, 400); return a > 400 ? "-" : a.ToString("0"); }))}"); e = s.Move(e, way * 6, 14); } } break; } }
            }
            return (tried, through, (left > 0 ? $", {left} times out of it from inside" : "") + (where.Length > 0 ? " at" + where : ""));
        }
        static bool only1 => Arg("-names") != null;
        /// Places where a machine is the only ground: nobody can stand there when it carries nobody.
        void OnlyGround(SceneView s, SceneObjectView v, string name)
        {
            int alone = 0, beside = 0; string at = ""; foreach (var (a, b, c) in Faces(v)) { Vector3 n = Vector3.Cross(b - a, c - a); if (n.magnitude < 40 || Mathf.Abs(n.normalized.y) < 0.8f) continue; Vector3 q = (a + b + c) / 3; if (s.Floor.Floor(q, 60, 60, out _)) continue; alone++; bool near = false; for (int k = 0; k < 16 && !near; k++) for (float r = 20; r <= 80 && !near; r += 20) near = s.Floor.Floor(q + Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * r, 25, 25, out _); if (near) { beside++; if (at.Length < 40) at += " " + Own(q); } }
            if (beside > 0) Note($"  GROUND {name}: {alone} faces without a floor below, {beside} of them next to a floor{at}");
        }
        /// Somebody stands in the way of a machine that moves, and then keeps walking against it. Nobody is lifted, shut in or passed through by a turning wall.
        IEnumerator Moving(SceneView s, SceneObjectView o, string name)
        {
            Transform t = o.Object.transform, me = _g.Player.transform; _g.Scripts.Reset(); _g.Locked = false; if (!o.Machine.Running) o.Machine.Touch(); Vector3 first = t.position; Quaternion turned = t.rotation; yield return new WaitForSeconds(0.5f); bool ring = Quaternion.Angle(turned, t.rotation) > 1 && (first - t.position).magnitude < 0.1f; void Again() { o.Machine.Reset(); o.Uses = o.Made; if (!o.Machine.Running) o.Machine.Touch(); } o.Machine.Reset(); yield return null; var f = Faces(o); Bounds b = new Bounds(f[0].a, Vector3.zero); foreach (var x in f) { b.Encapsulate(x.a); b.Encapsulate(x.b); b.Encapsulate(x.c); }
            var places = new List<Vector3>(); if (ring) { var hit = new float[36]; for (int k = 0; k < 36; k++) hit[k] = o.Ray(b.center + Vector3.up * (t.position.y + 25 - b.center.y), Quaternion.Euler(0, k * 10, 0) * Vector3.forward, 1200); float near = hit.Min(); for (int k = 0; k < 36 && places.Count < 4; k++) if (hit[k] > near + 80) { places.Add(b.center + Quaternion.Euler(0, k * 10, 0) * Vector3.forward * (near + 12)); k += 5; } } else places.Add(b.center);
            foreach (Vector3 place in places)
            {
                Vector3 p = place; if (!s.Floor.Floor(p, 200, 400, out float y)) { Note($"  {name}: no floor in its way"); continue; } p.y = y; Again(); if (!o.Visible) s.SetObject(o.Data.Name, true, false); _g.PlaceLeader(p); yield return null; Vector3 own = t.InverseTransformPoint(me.position + Hip); float lift = 0, shut = 0, most = 0, end = Time.time + (ring ? 12 : 16); int swept = 0, squeezed = 0; Time.timeScale = 3; bool left = false;
                while (Time.time < end)
                {
                    yield return null; if (_g.Scripts.Busy) _g.Scripts.Reset(); _g.Locked = false; if (s.Floor.Floor(me.position, 60, 400, out float g)) lift = Mathf.Max(lift, me.position.y - g); if (ring && Cut(o, t.TransformPoint(own), me.position + Hip)) { Vector3 h = me.position + Hip, w = t.TransformPoint(own); if (s.Wall.Near(h, 24, out _) || s.Wall.Blocks(h, w) || !s.Footing(w - Hip, 25, 60, out _)) squeezed++; else { swept++; Note(FormattableString.Invariant($"    passed through at {Own(me.position)} by {(h - w).magnitude:0.0} in {Time.deltaTime:0.000} s, floor {s.Footing(w - Hip, 25, 60, out _)}, wall between {s.Wall.Blocks(h, w)}, wall {(s.Wall.Near(h, 60, out Vector3 z) ? (h - z).magnitude : 99):0}, others {string.Join(" ", s.Objects.Where(x => x != o && x.Solid && x.Near(h, 30, out _)).Select(x => x.Data.Name))}")); } } own = t.InverseTransformPoint(me.position + Hip); shut = Shut(o, me.position + Hip) ? shut + Time.deltaTime : 0; most = Mathf.Max(most, shut);
                }
                int free = 0; for (end = Time.time + 12; free < 2 && Time.time < end;) { yield return null; free = 0; for (int k = 0; k < 8; k++) { Vector3 q = me.position; for (int i = 0; i < 10; i++) q = s.Move(q, Quaternion.Euler(0, k * 45, 0) * Vector3.forward * 6, 14); if ((q - me.position).magnitude > 40) free++; } } Time.timeScale = 1; left = free >= 2;
                Expect(lift < 6 && most < 1 && swept == 0 && left, $"{name}: somebody stands in its way at {Own(p)}, lifted {lift:0}, shut in {most:0.0} s, passed through {swept} times{(squeezed > 0 ? $" ({squeezed} times with a wall behind)" : "")}, then at {Own(me.position)} with {free} ways to go");
            }
            if (ring || places.Count == 0) { o.Machine.Reset(); yield break; } bool thin = b.size.x < b.size.z; Vector3 dir = thin ? Vector3.right : Vector3.forward; { Vector3 p = b.center - dir * 70; if (!s.Floor.Floor(p, 200, 400, out float y)) { Note($"  {name}: no floor before it"); yield break; } p.y = y; Again(); _g.PlaceLeader(p); yield return null; }
            { int cuts = 0, passes = 0; float end = Time.time + 16; Time.timeScale = 3; while (Time.time < end) { yield return null; if (_g.Scripts.Busy) _g.Scripts.Reset(); _g.Locked = false; Vector3 p = me.position, q = s.Move(p, dir * Actor.RunSpeed * Time.deltaTime, 14); if (Cut(o, p + Hip, q + Hip)) cuts++; me.position = q; float now = Vector3.Dot(q - b.center, dir); if (now > 60) { passes++; dir = -dir; } } Time.timeScale = 1; Expect(cuts == 0, $"{name}: walked against while it moves, {passes} times through the opening, {cuts} times through its face"); } o.Machine.Reset();
        }
        /// The hall with the nine balls: the barriers burn and hold, the gate goes up as soon as it is touched, comes down when the script says so, stays there, and is found like that again.
        IEnumerator LastHall()
        {
            _g.NewState(); for (int i = 0; i < 3; i++) { _g.State.Team[i] = true; _g.Party.SetLevel(i, 40); _g.Party.SetHp(i, int.MaxValue); } Transform me = _g.Player.transform; yield return Fresh("M17", "5", 131500); SceneView s = _g.Scene; me = _g.Player.transform; _g.Safe = 1000; foreach (string n in new[] { "JA01", "JA02" })
            {
                SceneObjectView v = s.Object(n); foreach (int side in new[] { 1, -1 }) { Vector3 p = Space.V(420, 0, Space.Back(v.Position).Z + side * 60); if (!s.Floor.Floor(p, 60, 60, out float y)) { Note($"  {n}: no floor at {Own(p)}"); continue; } p.y = y; _g.PlaceLeader(p); _g.Ailments.Clear(); int l = _g.State.Leader; _g.Party.SetHp(l, int.MaxValue); int hp = _g.Party.Hp(l); yield return null; float end = Time.time + 1.5f; Vector3 dir = new Vector3(0, 0, -side); while (Time.time < end) { me.position = s.Move(me.position, dir * Actor.RunSpeed * Time.deltaTime, 14); yield return null; } float now = (Space.Back(me.position).Z - Space.Back(v.Position).Z) * side; Expect(now > 5 && _g.Party.Hp(l) < hp, $"{n} from side {side}: {now:0} before it, strength {hp} to {_g.Party.Hp(l)}"); }
            }
            foreach (string c in new[] { "yellow", "red", "blue" }) for (int i = 1; i < 4; i++) s.SetObject(c + "Ball0" + i, true); SceneObjectView gate = s.Object("MO002"); float High() => Space.Back(gate.Position).Y; float low = High(); _g.PlaceLeader(Space.V(700, 0, 500)); Expect(_g.Scripts.Push("M17", "func7001"), "the ninth ball is laid down"); float touched = -1, rises = -1, up = -1, over = -1, began = Time.time; while (Time.time - began < 75) { yield return null; if (touched < 0 && gate.Machine.Running) touched = Time.time; if (rises < 0 && High() > low + 2) rises = Time.time; if (up < 0 && High() > 447) up = Time.time; if (over < 0 && touched > 0 && !_g.Scripts.Busy) over = Time.time; if (up > 0 && over > 0) break; }
            Expect(touched > 0 && rises - touched < 1 && rises > 0, $"the gate goes up {rises - touched:0.0} s after it is touched"); Expect(up > 0 && up - touched < 17, $"it is up {up - touched:0.0} s after that"); Note($"  the view of it ends {over - touched:0.0} s after the touch"); foreach (string n in new[] { "JA01", "JA02", "move7", "move8" }) Expect(!s.Object(n).Visible, n + " is gone"); { Vector3 p = Space.V(0, 0, -200); s.Floor.Floor(p, 200, 200, out p.y); for (int i = 0; i < 40; i++) p = s.Move(p, new Vector3(0, 0, -6), 14); Expect(Space.Back(p).Z < -400, "somebody walks through below it to " + Own(p)); }
            /* somebody who skips the view gets there while it still goes up */ gate.Machine.Reset(); yield return null; _g.Locked = false; gate.Machine.Touch(); yield return new WaitForSeconds(5); float half = High(); _g.PlaceLeader(Space.V(0, 0, -470)); if (!_g.Scripts.Busy) _g.Scripts.Push("M17", "func7002"); yield return new WaitForSeconds(24); bool done = false; yield return Settle(10, x => done = x); Expect(Mathf.Abs(High() - 168.4f) < 1, $"the gate comes down from {half:0} and stays at {High():0}");
            _g.PlaceLeader(Space.V(0, 0, -600)); yield return null; if (_g.SaveGame(3)) { _g.LoadGame(3); yield return null; while (_g.Loading) yield return null; yield return Settle(8, x => done = x); s = _g.Scene; gate = s.Object("MO002"); Expect(Mathf.Abs(High() - 168.4f) < 1, $"after loading it is at {High():0}"); } else Expect(false, "saved");
            yield return Fresh("M17", "5", 140100); s = _g.Scene; gate = s.Object("MO002"); Expect(Mathf.Abs(High() - 448.4f) < 1 && !s.Object("JA01").Visible && !s.Object("move7").Visible, $"after the story the way is open, the gate at {High():0}"); foreach (float high in new[] { 60f, 111f }) { /* saved on top of a door */ Vector3 p = Space.V(420, 0, 400); s.Floor.Floor(p, 60, 60, out p.y); p.y += high; _g.PlaceLeader(p); yield return null; me = _g.Player.transform; me.position = p; _g.Locked = false; if (!_g.SaveGame(3)) { Expect(false, "saved"); break; } _g.LoadGame(3); yield return null; while (_g.Loading) yield return null; yield return Settle(8, x => done = x); s = _g.Scene; me = _g.Player.transform; p = me.position; Vector3 q = s.Move(p, new Vector3(20, 0, 0), 14); Expect((q - p).magnitude > 15, $"saved {high:0} above the floor, somebody is at {Own(p)} and can walk {(q - p).magnitude:0} far"); }
        }
        /// -gates M17/5 or all [-progress n] [-part 0/4] [-names JA01,move1]: everything that the scene files mark as solid is walked against from both sides; machines that move are met standing and walking.
        IEnumerator GatesTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; for (int i = 0; i < 3; i++) { _g.State.Team[i] = true; _g.Party.SetLevel(i, 40); _g.Party.SetHp(i, int.MaxValue); } string only = Arg("-names"); string[] ask = Arg("-gates").Split((char)44), part = (Arg("-part") ?? "0/1").Split((char)47); int n = 0, places = 0, things = 0, alone = 0, met = 0; bool Named(SceneObjectView v) => only == null || only.Split((char)44).Contains(v.Data.Name);
            foreach (string place in Places().Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a + "/", StringComparison.OrdinalIgnoreCase))).ToList())
            {
                if (n++ % int.Parse(part[1]) != int.Parse(part[0])) continue; string[] p = place.Split((char)47); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = int.Parse(Arg("-progress") ?? "80100"); Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); SceneView s = SceneView.Live; if (s == null || s.Error != null) { Debug.LogError("wrong: " + place + " did not load"); continue; } places++; _g.Safe = 1000; s.Events.Clear(); float slice = Time.realtimeSinceStartup;
                foreach (SceneObjectView o in s.Objects.Where(x => x.Object != null && x.Data.Type != 8 && x.Data.Flags[1] != 0 && Named(x)).ToList())
                {
                    things++; bool was = o.Visible; if (!was) s.SetObject(o.Data.Name, true, false); var (tried, through, where) = Against(s, o); if (tried == 0) alone++; else { met++; Expect(through == 0, $"{place} {o.Data.Name} type {o.Data.Type}: walked against {tried} times, {through} times through it{where}"); } if (!was) s.SetObject(o.Data.Name, false, false); if (Time.realtimeSinceStartup - slice > 0.2f) { yield return null; slice = Time.realtimeSinceStartup; }
                }
                foreach (SceneObjectView o in s.Objects.Where(x => x.Object != null && x.Machine != null && x.Machine.Type == 5 && !x.Machine.Chest && Named(x)).ToList()) { string name = $"{place} {o.Data.Name}"; bool was = o.Visible; if (!was) s.SetObject(o.Data.Name, true, false); OnlyGround(s, o, name); if (o.Machine.Travels && o.Data.Flags[1] != 0) yield return Moving(s, o, name); if (!was) s.SetObject(o.Data.Name, false, false); }
                if (place.Equals("M17/5", StringComparison.OrdinalIgnoreCase) && (only == null || only == "hall")) yield return LastHall();
            }
            Note($"{places} places looked at, {things} solid things, {met} walked against, {alone} that nobody gets to"); Expect(places > 0, "something was looked at"); Finish();
        }
    }
}
