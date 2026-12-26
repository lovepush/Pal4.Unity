// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended tests of the grass and the flowers that packs add.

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
        /// -plants Q02/Q02,Q08/Q08 (or all, or a part of the names): the grass and flowers of the pack. The same views without and with them, what it costs, the switches, and whether any stands in water, under a roof or in a thing. -views 0 leaves the pictures out, -spots 3 is how many places, -stroll takes a picture while walking.
        IEnumerator PlantsTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Options.Info = 0; Visuals see = Visuals.Instance; Pack own = Packs.All.Find(p => p.Is("base-meadow")); Expect(own != null && own.BuiltIn && own.Works, "the pack of the program works: " + own?.Problem); if (own == null) { Finish(); yield break; } string[] all = own.Entries.Where(e => e.Target == PackFiles.Plants).SelectMany(e => e.Maps).ToArray(), ask = Arg("-plants").Split(','); int spots = int.Parse(Arg("-spots") ?? "2"); bool first = true;
            IEnumerator Turn(bool on) { Packs.Turn(Packs.All.Find(p => p.Is("base-meadow")), on); see.Changed(false); float to = Time.realtimeSinceStartup + 8; yield return null; while (SceneView.Live.Plants.Grows != on && Time.realtimeSinceStartup < to) yield return null; yield return Wait(2); }
            foreach (string place in all.Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a, StringComparison.OrdinalIgnoreCase))))
            {
                ScenePlants.On = new List<(string picture, Vector3 at)>(); string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; } _g.Ui.CloseTalk(); _g.Ui.ClearFade(); s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; yield return Wait(4);
                ScenePlants g = s.Plants; for (int i = 0; i < 600 && !g.Grows; i++) yield return null; var on = ScenePlants.On; ScenePlants.On = null; string Pictures(IEnumerable<(string picture, Vector3 at)> l) => string.Join(" ", l.GroupBy(x => x.picture).OrderByDescending(x => x.Count()).Take(60).Select(x => x.Key + ":" + x.Count())); Expect(g.Grows && g.Grass > 0, $"{place}: {g.Grass} of grass, {g.Flowers} flowers, {g.Took * 1000:0} ms, {g.Held * 1000:0} ms at once"); if (!g.Grows) continue; int wrong = 0, n = 0; foreach (var (kind, at) in g.Every()) { if (++n % 7 != 0) continue; if (s.Solid.Ray(at + Vector3.up * 2, Vector3.up, 60) < 60 || s.Solid.Ray(at + Vector3.up * 2, Vector3.down, 20) > 6) wrong++; } Expect(wrong <= n / 7 / 500, $"  {wrong} of {n / 7} looked at stand wrong"); Note("  on " + Pictures(on));
                if (Arg("-views") != "0")
                {
                    var from = new List<Vector3>(); foreach (Vector3 r in g.Rich(40)) { if (from.Count >= spots) break; bool got = false; for (int i = 0; i < 40 && !got; i++) { float a = i * 2.4f, far = i * 9; Vector3 q = r + new Vector3(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far); if (s.Floor.Floor(q, 60, 60, out float y) && !s.Hanging(new Vector3(q.x, y + 90, q.z), 90).Pieces().Any()) { from.Add(new Vector3(q.x, y, q.z)); got = true; } } }
                    foreach (Vector3 at in from) Note("  around a spot on " + Pictures(on.Where(x => (x.at - at).sqrMagnitude < 400 * 400))); var eyes = new List<(Vector3 eye, Vector3 at)>(); foreach (Vector3 at in from) { float best = -1; Vector3 eye = at; for (int k = 0; k < 16; k++) { float a = k * Mathf.PI / 8; Vector3 d = new Vector3(Mathf.Cos(a), 0.36f, Mathf.Sin(a)).normalized, mid = at + Vector3.up * 50; float clear = Mathf.Min(380, s.Solid.Ray(mid, d, 400) - 15), open = Mathf.Min(1500, s.Solid.Ray(mid, new Vector3(-d.x, 0.02f, -d.z).normalized, 1500)), good = clear * 4 + open * 0.4f; if (good > best) { best = good; eye = mid + d * clear; } } eyes.Add((eye, at + Vector3.up * 50)); }
                    for (int turn = 0; turn < 2; turn++) { yield return Turn(turn == 1); for (int i = 0; i < eyes.Count; i++) { _g.Player.transform.position = eyes[i].at - Vector3.up * 50; _g.Rig.Fix(eyes[i].eye, eyes[i].at); yield return Wait(6); yield return Shot($"{p[0]}{p[1]}_{i}_{(turn == 0 ? "without" : "with")}"); if (turn == 1) Note($"  drawn {g.Drawn}"); } }
                }
                if (Arg("-stroll") != null)
                {
                    /* walking through it: the camera moves along, the grass gives way at the feet */ Vector3 way = Vector3.zero, start = _g.Player.transform.position; float best = 0; for (int k = 0; k < 24; k++) { float a = k * Mathf.PI / 12; Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); float far = 0; while (far < 600 && s.Floor.Floor(start + d * (far + 20), 80, 80, out _) && s.Solid.Ray(start + d * far + Vector3.up * 50, d, 60) > 50) far += 20; if (far > best) { best = far; way = d; } }
                    float speed = 160, gone = 0; bool shot = false; Vector3 side = new Vector3(way.z, 0, -way.x); while (gone < best) { gone += Time.deltaTime * speed; Vector3 q = start + way * gone; if (s.Floor.Floor(q, 80, 80, out float y)) q.y = y; _g.Player.transform.position = q; _g.Player.transform.rotation = Quaternion.LookRotation(way); _g.Rig.Fix(q + side * 190 + Vector3.up * 105, q + Vector3.up * 35); if (!shot && gone > best * 0.6f) { shot = true; yield return Shot($"{p[0]}{p[1]}_walking"); } yield return null; } Note($"  walked {best:0}");
                }
                if (!first) { _g.Rig.Follow(); continue; } first = false; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; _still = true; var cost = new float[2]; for (int turn = 0; turn < 6; turn++) { int k = turn % 2; yield return Turn(k == 1); yield return new WaitForSecondsRealtime(0.2f); int frames = Time.frameCount; float at = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(0.8f); cost[k] += (Time.realtimeSinceStartup - at) * 1000 / 3 / Mathf.Max(1, Time.frameCount - frames); } _still = false; Visuals.Pace(); Note($"pace {place}: without {cost[0]:0.00} ms, with plants {cost[1]:0.00} ms, {g.Drawn} drawn"); { var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 100; i++) g.Draw(); Note($"  handing them over takes {clock.Elapsed.TotalMilliseconds / 100:0.000} ms"); }
                yield return Turn(false); Expect(!g.Grows, "switched off, nothing grows"); yield return Turn(true); Expect(g.Grows, "and there they are again"); Options.Enhanced = false; see.Changed(false); yield return Wait(3); Expect(!g.Grows, "the original look has none"); Options.Enhanced = true; see.Changed(false); for (int i = 0; i < 400 && !g.Grows; i++) yield return null; Expect(g.Grows, "the enhanced one has"); _g.Rig.Follow();
            }
            Finish();
        }
        /// -ground Q02/Q02,M03/1: which pictures lie on the ground where people walk, how much of it, and how green they are. One sheet with the pictures for every place.
        IEnumerator GroundTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true;
            foreach (string place in Arg("-ground").Split(','))
            {
                string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; }
                Transform world = s.transform.Find("world"); if (world == null) { Note(place + ": no world"); continue; } var found = new Dictionary<string, (double area, Texture pic)>(); double all = 0;
                foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Mesh m = r.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; double area = 0; var dice = new System.Random(3);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]] - a, c = v[t[i + 2]] - a, n = Vector3.Cross(b, c); float big = n.magnitude; if (big < 1 || Mathf.Abs(n.y) < 0.75f * big) continue; int k = Mathf.Clamp((int)(big / 4000), 1, 12), hit = 0;
                        for (int j = 0; j < k; j++) { float x = (float)dice.NextDouble(), y = (float)dice.NextDouble(); if (x + y > 1) { x = 1 - x; y = 1 - y; } Vector3 q = a + b * x + c * y; if (s.Floor.Floor(q, 12, 12, out _)) hit++; } area += big / 2 * hit / k;
                    }
                    if (area <= 0) continue; all += area; found.TryGetValue(r.name, out var f); found[r.name] = (f.area + area, r.sharedMaterial.GetTexture("_MainTex"));
                }
                var top = found.Where(f => f.Value.area > all * 0.004 && f.Value.pic != null).OrderByDescending(f => f.Value.area).Take(24).ToList(); Note($"{place}: {all / 1e4:0} squares of 100, {found.Count} pictures"); const int S = 128, W = 8; var sheet = new Texture2D(S * W, S * ((top.Count + W - 1) / W), TextureFormat.RGB24, false); int at = 0;
                foreach (var f in top)
                {
                    Texture2D pic = Small(f.Value.pic); Color32[] px = pic.GetPixels32(); int green = 0; double cr = 0, cg = 0, cb = 0; foreach (Color32 c in px) { cr += c.r; cg += c.g; cb += c.b; if (c.g > c.r * 1.03f && c.g > c.b * 1.12f) green++; } int row = sheet.height - S - at / W * S, col = at % W * S; for (int x = 0; x < S; x++) for (int y = 0; y < S; y++) sheet.SetPixel(col + x, row + y, px[y * pic.height / S * pic.width + x * pic.width / S]); Note($"  {at,2} {f.Key} {f.Value.area / all * 100:0.0}% green {green * 100 / px.Length}% colour {cr / px.Length:0} {cg / px.Length:0} {cb / px.Length:0}"); Destroy(pic); at++;
                }
                if (at > 0) { sheet.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"{p[0]}{p[1]}.jpg"), sheet.EncodeToJPG(88)); } Destroy(sheet);
            }
            Finish();
        }
    }
}
