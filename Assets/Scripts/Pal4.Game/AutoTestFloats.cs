// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the floats that carry people.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -floats M18/1 or all [-part 0/4]: the leader stands on every float there is, is carried all the way without falling off or slipping, and finds ground next to a place where it stops or turns back.
        IEnumerator FloatsTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; string only = Arg("-names"); string[] ask = Arg("-floats").Split((char)44), part = (Arg("-part") ?? "0/1").Split((char)47); int n = 0, seen = 0, places = 0;
            foreach (string place in Places().Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a + "/", StringComparison.OrdinalIgnoreCase))).ToList())
            {
                if (n++ % int.Parse(part[1]) != int.Parse(part[0])) continue; string[] p = place.Split((char)47); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); SceneView s = SceneView.Live; if (s == null || s.Error != null) { Debug.LogError("wrong: " + place + " did not load"); continue; } places++; _g.Safe = 1000; s.Events.Clear();
                foreach (SceneObjectView o in s.Objects.Where(x => x.Machine != null && x.Machine.Type == 2 && (only == null || only.Split((char)44).Contains(x.Data.Name))).ToList())
                {
                    if (!o.Machine.Travels) { Note($"  {place} {o.Data.Name}: a tile that only calls something"); continue; } seen++; _g.Scripts.Reset(); _g.Locked = false; string name = $"{place} {o.Data.Name}"; if (!o.Visible) s.SetObject(o.Data.Name, true, false); yield return Wait(2); if (o.Object == null) { Expect(false, name + ": it has no body"); continue; } Transform t = o.Object.transform;
                    Vector3? top = null; foreach (float r in new[] { 0f, 25, 50, 80, 120, 170 }) for (int k = 0; k < 8 && top == null; k++) { Vector3 q = t.position + Quaternion.Euler(0, k * 45, 0) * Vector3.forward * r; if (o.Machine.Floor(q, 300, 300, out float y)) { q.y = y; top = q; } } if (top == null) { Expect(false, name + ": nothing to stand on"); continue; }
                    Transform me = _g.Player.transform; _g.PlaceLeader(top.Value); yield return null; Vector3 own = t.InverseTransformPoint(me.position), was = t.position, first = t.position; Quaternion turned = t.rotation; float way = 0, turn = 0, slip = 0, fall = 0, begin = Time.time, still = 0; bool moved = false; var ends = new List<Vector3>(); Vector3 dir = Vector3.zero; Time.timeScale = 3; float stop = Time.realtimeSinceStartup + 14, told = 0;
                    while (Time.realtimeSinceStartup < stop)
                    {
                        yield return null; if (!moved && !o.Machine.Running && Time.time - begin > 1) { begin = Time.time; if (o.Machine.Uses == 0) break; o.Machine.Touch(); /* some come flying from far away, with nobody on them */ if ((t.position - was).magnitude > 30) { _g.PlaceLeader(t.TransformPoint(own)); was = t.position; } } Vector3 d = t.position - was; float a = Quaternion.Angle(t.rotation, turned); if (d.sqrMagnitude > 1e-6f || a > 0.01f) { moved = true; still = 0; way += d.magnitude; turn += a; if (d.sqrMagnitude > 1e-4f) { if (dir != Vector3.zero && Vector3.Dot(dir, d.normalized) < 0) ends.Add(was); dir = d.normalized; } } else { still += Time.deltaTime; if (moved && still > 0.5f && (ends.Count == 0 || (ends[ends.Count - 1] - t.position).magnitude > 5)) ends.Add(t.position); } was = t.position; turned = t.rotation;
                        Vector3 want = t.TransformPoint(own), off = me.position - want; /* a plate that sinks into the ground leaves its guest there */ if (s.Floor.Floor(me.position, 2, 2, out _) && off.y > 0) off.y = 0; if (only != null && Time.time > told) { told = Time.time + 0.25f; Note(FormattableString.Invariant($"    {Time.time - begin:0.00} {o.Machine.Told} at {t.position:0.0} guest {me.position:0.0}, its top {(o.Machine.Floor(me.position, 30, 30, out float h) ? h : -9999):0.0}, ground {(s.Floor.Floor(me.position, 30, 30, out float gr) ? gr : -9999):0.0}, others below {string.Join(" ", s.Objects.Where(x => x != o && x.Machine != null && x.Machine.Type == 2 && x.Visible && x.Machine.Floor(me.position, 12, 15, out _)).Select(x => x.Data.Name))}")); } fall = Mathf.Max(fall, Mathf.Abs(off.y)); off.y = 0; slip = Mathf.Max(slip, off.magnitude); if (moved && (!o.Machine.Running && still > 1 || ends.Count > 1)) break;
                    }
                    Time.timeScale = 1; string land = string.Join("; ", ends.Select(e => { float best = 9999, rise = 0; for (float r = 0; r <= 300; r += 20) for (int k = 0; k < 24; k++) { Vector3 q = e + (top.Value - first) + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * r; if (s.Floor.Floor(q, 60, 60, out float y) && r < best) { best = r; rise = y - q.y; } } return best > 9000 ? "no ground" : $"ground {best:0} away, {rise:0} higher"; }));
                    Expect(moved && slip < 3 && fall < 3, $"{name}: {(moved ? "moves" : "does not move")} {way:0} far, turns {turn:0}, the leader slips {slip:0.0}, falls {fall:0.0}, ends: {(land.Length > 0 ? land : "none")}");
                }
            }
            Note($"{places} places looked at, {seen} floats"); Expect(places > 0, "something was looked at"); Finish();
        }
    }
}

