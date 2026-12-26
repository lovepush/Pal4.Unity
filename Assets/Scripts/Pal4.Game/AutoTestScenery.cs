// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the packs that change the scenery: ground and walls, trees, stones, leaves, borders, mountains.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -scenery Q02/Q02,M03 (or all, or beginnings of names) -of base-terrain,base-surfaceart: the same views without and with these packs, what they cost, and the switches. -views 3 is how many, 0 leaves the pictures out; -dist 200 is how far the camera stands; -look x,y,z,x,y,z;... gives eyes and what they look at instead; -rich Stones looks where most of these are; -pace measures.
        /// The same numbers, but for a few things: people and chests move, and nothing grows where they stand.
        static bool Alike(string a, string b) { int[] N(string t) => System.Text.RegularExpressions.Regex.Matches(t, "[0-9]+").Cast<System.Text.RegularExpressions.Match>().Select(m => int.Parse(m.Value)).ToArray(); int[] x = N(a), y = N(b); return x.Length == y.Length && x.Zip(y, (u, v) => Mathf.Abs(u - v) <= Mathf.Max(u, v) * 0.03f + 3).All(k => k); }

        /// What lies behind points of the picture (shares of its width and height from the top left), nearest first.
        void Probe(SceneView s, string points)
        {
            foreach (string point in points.Split(';'))
            {
                float[] n = point.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); Ray ray = _g.Rig.Camera.ViewportPointToRay(new Vector3(n[0], 1 - n[1], 0)); var hits = new List<(float d, string what)>();
                foreach (MeshFilter f in s.GetComponentsInChildren<MeshFilter>()) { Mesh m = f.sharedMesh; if (m == null || !m.isReadable) continue; Vector3[] v = m.vertices, look = m.normals; int[] t = m.triangles; for (int i = 0; i + 2 < t.Length; i += 3) { Vector3 a = f.transform.TransformPoint(v[t[i]]), b = f.transform.TransformPoint(v[t[i + 1]]), c = f.transform.TransformPoint(v[t[i + 2]]), e1 = b - a, e2 = c - a, h = Vector3.Cross(ray.direction, e2); float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-7f) continue; Vector3 o = ray.origin - a; float u = Vector3.Dot(o, h) / det; if (u < -0.002f || u > 1.002f) continue; Vector3 q = Vector3.Cross(o, e1); float w = Vector3.Dot(ray.direction, q) / det; if (w < -0.002f || u + w > 1.002f) continue; float d = Vector3.Dot(e2, q) / det; if (d > 0) hits.Add((d, FormattableString.Invariant($"{d:0.0} {f.transform.parent?.name}/{f.name} {(det > 0 ? "front" : "back")} u {u:0.000} w {w:0.000} {a} {b} {c} {(look.Length > 0 ? look[t[i]].ToString() : "")}"))); } }
                hits.Sort((x, y) => x.d.CompareTo(y.d)); Debug.Log($"[probe] {point}\n   " + string.Join("\n   ", hits.Take(5).Select(h => h.what)));
            }
        }

        IEnumerator SceneryTest()
        { Shaper.Checked = true;
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Options.Info = 0; Visuals see = Visuals.Instance; string[] ids = (Arg("-of") ?? "base-terrain,base-surfaceart").Split(','), ask = Arg("-scenery").Split(','); int spots = int.Parse(Arg("-views") ?? "3"); float near = float.Parse(Arg("-dist") ?? "300", CultureInfo.InvariantCulture); bool first = true;
            foreach (string id in ids) { Pack p = Packs.All.Find(q => q.Is(id)); Expect(p != null && p.BuiltIn && p.Works, $"{id} works: {p?.Problem}"); if (p == null) { Finish(); yield break; } }
            IEnumerator Turn(bool on) { if (Arg("-flows") != null) Options.Water = on; else foreach (string id in ids) Packs.Turn(Packs.All.Find(p => p.Is(id)), on); see.Changed(false); yield return null; float to = Time.realtimeSinceStartup + 12; while (SceneView.Live.Working && Time.realtimeSinceStartup < to) yield return null; if (SceneView.Live.Working) Debug.LogError("still working after 12 s"); /* what grows comes back a little later */ yield return new WaitForSecondsRealtime(1.2f); }
            foreach (string place in Packs.All.Where(p => ids.Any(p.Is)).SelectMany(p => p.Entries).SelectMany(e => e.Maps).Distinct(StringComparer.OrdinalIgnoreCase).Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a, StringComparison.OrdinalIgnoreCase))).OrderBy(m => m).ToArray())
            {
                string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; float from = Time.realtimeSinceStartup; Go(p[0], p[1]); while (_g.Loading) yield return null; float took = Time.realtimeSinceStartup - from; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; } _g.Ui.CloseTalk(); _g.Ui.ClearFade(); s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; yield return Wait(4); { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; } Expect(!s.Working, $"{place}: ready in {took:0.0} s; {s.Told()}");
                if (spots > 0)
                {
                    var eyes = new List<(Vector3 eye, Vector3 at)>(); if (Arg("-look") is string given) foreach (string v in given.Split(';')) { float[] n = v.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); eyes.Add((new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]))); }
                    else if (Arg("-flows") != null)
                    {
                        /* falls and streams, seen from where somebody can stand */
                        var goals = new List<(Vector3 p, bool steep, float a)>(); foreach (FlowFace face in s.Flows) { Mesh m = face.GetComponent<MeshFilter>().sharedMesh; Note($"  {face.name} {face.Bounds.min:0} {face.Bounds.max:0} speed {face.Speed:0.00} puffs {face.Puffs}"); if (!m.isReadable) continue; Vector3[] v = m.vertices; int[] t = m.triangles; for (int i = 0; i < t.Length; i += 3) { Vector3 a = face.transform.TransformPoint(v[t[i]]), b = face.transform.TransformPoint(v[t[i + 1]]), c = face.transform.TransformPoint(v[t[i + 2]]), n = Vector3.Cross(b - a, c - a); goals.Add(((a + b + c) / 3, Mathf.Abs(n.normalized.y) < 0.5f, n.magnitude)); } }
                        var floor = s.Floor.Pieces().Select(t => (t.a + t.b + t.c) / 3).ToList(); int step = Mathf.Max(1, floor.Count / 2500);
                        foreach (var g in goals.OrderByDescending(x => x.a * (x.steep ? 6 : 1))) { if (eyes.Count >= spots) break; if (eyes.Any(x => (x.at - g.p).magnitude < 500)) continue; Vector3 best = default; float found = 1e9f; for (int i = 0; i < floor.Count; i += step) { Vector3 q = floor[i] + Vector3.up * 110, d = g.p - q; float far = d.magnitude; if (far < 220 || far > 1500 || Mathf.Abs(far - 520) >= found) continue; if (s.Solid.Ray(q, d / far, far) < far - 40) continue; found = Mathf.Abs(far - 520); best = q; } if (found > 1e8f) continue; eyes.Add((best, g.p)); Note(FormattableString.Invariant($"  view {eyes.Count - 1}: {best.x:0},{best.y:0},{best.z:0},{g.p.x:0},{g.p.y:0},{g.p.z:0} {(g.steep ? "a fall" : "a stream")}")); }
                    }
                    else if (Arg("-skies") != null)
                    {
                        /* where one sees the most of the sky: over the shoulder, a little upwards; the second one looks the other way */
                        var all = s.Floor.Pieces().Select(t => (t.a + t.b + t.c) / 3).Where(q => s.Solid.Ray(q + Vector3.up * 40, Vector3.up, 1200) > 1150).ToList(); int step = Mathf.Max(1, all.Count / 150); var seen = new List<(float open, Vector3 q, float a)>();
                        for (int i = 0; i < all.Count; i += step) for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6, open = 0; Vector3 mid = all[i] + Vector3.up * 60; for (int j = -2; j <= 2; j++) foreach (float up in new[] { 0.06f, 0.25f }) open += Mathf.Min(6000, s.Solid.Ray(mid, new Vector3(Mathf.Cos(a + j * 0.25f), up, Mathf.Sin(a + j * 0.25f)).normalized, 6000)) / 10; Vector3 back = -new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); if (s.Solid.Ray(mid, back, 320) < 300) continue; seen.Add((open, all[i], a)); }
                        foreach (var (open, q, a) in seen.OrderByDescending(x => x.open)) { if (eyes.Count >= spots) break; Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); if (eyes.Any(x => Vector3.Angle(new Vector3(x.at.x - x.eye.x, 0, x.at.z - x.eye.z), d) < 80)) continue; Vector3 mid = q + Vector3.up * 45, eye = mid - d * 280 + Vector3.up * 5; eyes.Add((eye, mid + Vector3.up * 60)); Note(FormattableString.Invariant($"  view {eyes.Count - 1}: {eye.x:0},{eye.y:0},{eye.z:0} towards {a * Mathf.Rad2Deg:0}, open {open:0}")); }
                        if (eyes.Count == 0) { Vector3 q = _g.Player.transform.position; eyes.Add((q + new Vector3(0, 60, -280), q + Vector3.up * 105)); }
                    }
                    else
                    {
                        /* places far from each other where somebody can walk, and from there the side with the most to see near by */
                        Vector3 home = _g.Player.transform.position; var all = s.Floor.Pieces().Select(t => (t.a + t.b + t.c) / 3).Where(q => (q - home).magnitude < 6000 && s.Solid.Ray(q + Vector3.up * 40, Vector3.up, 200) > 150).ToList(); var picked = new List<Vector3> { home }; if (Arg("-rich") == "Trees") { picked.Clear(); var step = all.Where((q, i) => i % Mathf.Max(1, all.Count / 1500) == 0).Select(q => (q, n: s.Trees.Spots.Count(x => { float d = (new Vector2(x.x, x.z) - new Vector2(q.x, q.z)).magnitude; return d > 50 && d < 280 && Mathf.Abs(x.y - q.y - 120) < 160; }))).OrderByDescending(x => x.n).ToList(); foreach (var (q, n) in step) if (picked.Count < spots && n > 0 && picked.All(x => (x - q).magnitude > 500)) picked.Add(q); if (picked.Count == 0) picked.Add(home); } if (Arg("-rich") is string rich && rich != "Trees" && s.Scatter.Things((ScatterKind)Enum.Parse(typeof(ScatterKind), rich)) is Crowd crowd) { picked.Clear(); foreach (Vector3 q in crowd.Rich(40)) { if (picked.Count >= spots || all.Count == 0) break; Vector3 b = all[0]; foreach (Vector3 x in all) if ((x - q).sqrMagnitude < (b - q).sqrMagnitude) b = x; if ((b - q).magnitude < 260) picked.Add(b); } if (picked.Count == 0) picked.Add(home); } while (picked.Count < spots && all.Count > 0) { Vector3 best = all[0]; float far = -1; foreach (Vector3 q in all) { float d = picked.Min(x => (x - q).sqrMagnitude); if (d > far) { far = d; best = q; } } if (far < 300 * 300) break; picked.Add(best); }
                        foreach (Vector3 q in picked) { Vector3 mid = q + Vector3.up * 45, eye = mid; float best = float.MinValue, seen = 0; for (int k = 0; k < 24; k++) { float a = k * Mathf.PI / 12; Vector3 d = new Vector3(Mathf.Cos(a), 0.27f, Mathf.Sin(a)).normalized; float clear = Mathf.Min(near, s.Solid.Ray(mid, d, near + 20) - 15), open = s.Solid.Ray(mid, new Vector3(-d.x, 0.05f, -d.z).normalized, 2500), good = clear * 5 - Mathf.Abs(open - 350) * 0.5f; if (good > best) { best = good; eye = mid + d * clear; seen = open; } } eyes.Add((eye, mid)); Note(FormattableString.Invariant($"  view {eyes.Count - 1}: {eye.x:0},{eye.y:0},{eye.z:0},{mid.x:0},{mid.y:0},{mid.z:0}, a wall after {seen:0}")); }
                    }
                    for (int turn = 0; turn < 2; turn++) { yield return Turn(turn == 1); for (int i = 0; i < eyes.Count; i++) { Vector3 at = eyes[i].at - Vector3.up * (Arg("-skies") != null ? 105 : 45); if (Arg("-look") == null && Arg("-flows") == null) _g.Player.transform.position = at; _g.Rig.Fix(eyes[i].eye, eyes[i].at); yield return Wait(Arg("-skies") != null ? 20 : 6); yield return Shot($"{p[0]}{p[1]}_{i}_{(turn == 0 ? "a" : "b")}"); if (Arg("-probe") != null) Probe(s, Arg("-probe")); } }
                }
                if (Arg("-pace") != null) { Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; _still = true; var cost = new float[2]; for (int turn = 0; turn < 6; turn++) { int k = turn % 2; yield return Turn(k == 1); yield return new WaitForSecondsRealtime(0.2f); int frames = Time.frameCount; float at = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(0.8f); cost[k] += (Time.realtimeSinceStartup - at) * 1000 / 3 / Mathf.Max(1, Time.frameCount - frames); } _still = false; Visuals.Pace(); Note($"pace {place}: without {cost[0]:0.00} ms, with {cost[1]:0.00} ms"); }
                if (first) { first = false; string on = s.Told(); yield return Turn(false); string off = s.Told(); Expect(off != on || Arg("-flows") != null, "switched off: " + off); yield return Turn(true); Expect(Alike(s.Told(), on), "and on again: " + s.Told()); Options.Enhanced = false; see.Changed(false); yield return Wait(3); Note("  the original look: " + s.Told()); if (spots > 0) yield return Shot($"{p[0]}{p[1]}_original"); Options.Enhanced = true; see.Changed(false); yield return Wait(3); while (s.Working) yield return null; Expect(Alike(s.Told(), on), "and the enhanced one"); } _g.Rig.Follow();
            }
            Finish();
        }
    }
}
