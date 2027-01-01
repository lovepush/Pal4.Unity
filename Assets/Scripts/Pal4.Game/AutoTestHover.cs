// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the feet: whoever stands in a story has to stand on the ground, neither above it nor in it.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        sealed class Hovering { public string Place, Who, Act, Ran, Words = "", Faces = "", Feet = "-"; public bool Leader, Loose; public float Down; public float Gap = -99, Sole, Root, Seen, Low, High = -999; public Vector3 At; public int Frames; public float Time; public bool None; }
        readonly Dictionary<string, Hovering> _stands = new Dictionary<string, Hovering>(); /* how fast the leader is drawn up or down while he goes along */ readonly Dictionary<string, List<float>> _bob = new Dictionary<string, List<float>>(); Vector3 _bobAt; float _bobWas; readonly HashSet<string> _hoverStages = new HashSet<string>(); int _stood, _faced; string _lastRan = "";
        readonly Dictionary<string, List<float>> _under = new Dictionary<string, List<float>>(); static Mesh _baked; static readonly List<Vector3> _skin = new List<Vector3>();
        /// Everything that is drawn above or below a point, whatever it is made of: how high, on which layer, and its name.
        static string Faces(SceneView s, Vector3 p, float above, float below)
        {
            var l = new List<(float y, string n)>(); foreach (MeshRenderer r in s.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds b = r.bounds; if (!r.enabled || p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z || b.max.y < p.y - below || b.min.y > p.y + above || r.GetComponentInParent<Actor>() != null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_ZWrite")) continue; Mesh m = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || !m.isReadable) { if (m != null) l.Add((-99, "unreadable:" + r.name)); continue; } Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 to = r.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]);
                for (int i = 0; i + 2 < t.Length; i += 3) { Vector3 a = v[t[i]], e = v[t[i + 1]] - a, f = v[t[i + 2]] - a; float d = e.x * f.z - f.x * e.z; if (Mathf.Abs(d) < 1e-3f) continue; float x = p.x - a.x, z = p.z - a.z, u = (x * f.z - f.x * z) / d, w = (e.x * z - x * e.z) / d; if (u < 0 || w < 0 || u + w > 1) continue; float y = a.y + e.y * u + f.y * w - p.y; if (y > above || y < -below) continue; Transform top = r.transform; while (top.parent != null && top.parent != s.transform) top = top.parent; l.Add((y, $"{top.name}/{r.name}{(Render.Solid(r.sharedMaterial) ? "" : "~")}{(d < 0 ? "+" : "-")}")); }
            }
            return string.Join(" ", l.OrderByDescending(x => x.y).Take(6).Select(x => $"{x.y:0.0}={x.n}"));
        }
        /// The lowest point of the body as it is drawn.
        static Vector3? Lowest(Actor a)
        {
            Vector3? best = null; if (_baked == null) _baked = new Mesh(); if (a.Body is SkinnedMeshRenderer k && k.sharedMesh != null) { k.BakeMesh(_baked, true); _baked.GetVertices(_skin); foreach (Vector3 v in _skin) { Vector3 q = k.transform.TransformPoint(v); if (best == null || q.y < best.Value.y) best = q; } }
            return best;
        }
        /// -hover 1 beside -playthrough, -tale and others: writes down how high everybody stands over the ground who does not move, in every picture.
        IEnumerator HoverWatch()
        {
            Application.logMessageReceived += (m, t, k) => { if (m.StartsWith("[script] ")) _lastRan = m.Split((char)32)[1]; }; while (true)
            {
                yield return null; if (_g.Battle != null && Time.frameCount % 40 == 0) { SceneView stage = null; foreach (SceneView v in FindObjectsByType<SceneView>(FindObjectsSortMode.None)) if (v.Fight) stage = v; if (stage != null && stage.Done && _hoverStages.Add(stage.World)) { yield return new WaitForSeconds(0.5f); foreach (Actor a in stage == null ? new Actor[0] : stage.GetComponentsInChildren<Actor>()) if (Mathf.Abs(a.transform.position.y) < 0.01f) _log.Add($"STAGE {stage.World} {a.Model?.Id} {a.Action} low {a.Stance.Now:0.0} sole {(Lowest(a)?.y ?? -99):0.0}: {Faces(stage, a.transform.position, 6, 25)}"); } } SceneView s = _g.Scene; if (s == null || !s.Done || _g.Battle != null || _g.Loading) continue; string here = s.World + "/" + s.Variant;
                void See(Actor a, string who, bool leader)
                {
                    if (a == null || a.Model == null || !a.Visible) return; Vector3 p = a.transform.position; if (leader) { float way = (p - _bobAt).magnitude, now = a.Stance.Now; if (way > 0.5f && way < 30 && Time.deltaTime > 0) { if (!_bob.TryGetValue(here, out List<float> b)) _bob[here] = b = new List<float>(); b.Add(Mathf.Abs(now - _bobWas) / Time.deltaTime); } _bobAt = p; _bobWas = now; } if (a.Moving || a.Turning) return; bool any = s.Footing(p, 60, 400, out float y), under = s.Footing(p, 1, 400, out float y2); if (under && (!any || Mathf.Abs(p.y - y2) < Mathf.Abs(p.y - y))) y = y2; any |= under; float low = 999; foreach (int i in a.Model.Clump.Hierarchy) low = Mathf.Min(low, a.Frame(i).position.y); _stood++;
                    float root = any ? p.y - y : 0, foot = any ? low - y : 0, seen = -99; TreadGround g = s.Prints?.Ground; if (g != null && g.Count > 0 && g.Top(a.Base, 6, 400, out float on)) seen = a.Base.y - on; if (leader && seen > -50) { if (!_under.TryGetValue(here, out List<float> l)) _under[here] = l = new List<float>(); l.Add(seen); } if (leader && a.Action != "C01" && a.Action.StartsWith("C0") && _plan != null && string.IsNullOrEmpty(_g.Ui.DialogPlain)) return; string key = $"{here} {who} {a.Action} {p.x:0} {p.y:0} {p.z:0}"; if (!_stands.TryGetValue(key, out Hovering d)) _stands[key] = d = new Hovering { Place = here, Who = who + ":" + a.Model.Id, Act = a.Action, Ran = _lastRan, Leader = leader, At = p, None = !any, Root = root }; if (Mathf.Abs(root) > Mathf.Abs(d.Root)) d.Root = root; d.Seen = seen; if ((d.Frames == 5 || d.Frames == 30) && Lowest(a) is Vector3 q) { d.Sole = q.y - p.y; if (g != null && g.Count > 0 && g.Top(q, 8, 60, out float o2)) d.Gap = q.y - o2; d.Down = a.Stance.Now; d.Feet = a.Stance.Told; d.Loose = a.Stance.Loose; if (Mathf.Abs(seen) > 2 && Mathf.Abs(seen) < 25 && _faced++ < 400) d.Faces = Faces(s, p, 4, 25); } d.Low = d.Frames == 0 ? foot : Mathf.Min(d.Low, foot); d.High = Mathf.Max(d.High, foot); d.Frames++; d.Time += Time.deltaTime; if (d.Words == "" && _g.Ui.DialogPlain != null) d.Words = _g.Ui.DialogPlain;
                }
                for (int i = 0; i < 4; i++) See(_g.PlayerNow(i), "player" + i, i == _g.State.Leader); foreach (SceneNpcView v in s.Npcs) if (v.Visible) See(v.Actor, v.Data.Name, false);
            }
        }
        /// -stand M05/1,Q01/Q01 [-spots 30] [-pics 1]: the party stands all over a place, as in the original, then with the body on the ground, then with each foot on its own ground. How far is every sole above what is drawn under it, or in it?
        IEnumerator StandTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Time.captureDeltaTime = 0.05f; var dice = new System.Random(5); int spots = int.Parse(Arg("-spots") ?? "30"); var sum = new List<float>[3]; for (int i = 0; i < 3; i++) sum[i] = new List<float>(); int bent = 0;
            foreach (string place in Arg("-stand").Split((char)44))
            {
                string[] at = place.Split((char)47); yield return Fresh(at[0], at[1], int.Parse(Arg("-progress") ?? "80100")); SceneView s = SceneView.Live; s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; _g.Ui.CloseTalk(); _g.Ui.ClearFade(); for (int i = 0; i < 900 && !s.Prints.Ready; i++) yield return null; if (!s.Prints.Ready) { Debug.LogError(place + ": the ground was not read"); continue; }
                TreadGround g = s.Prints.Ground; var all = s.Floor.Pieces().Where(t => Vector3.Cross(t.b - t.a, t.c - t.a).magnitude > 60).ToList(); var area = all.Select(t => (double)Mathf.Min(4000, Vector3.Cross(t.b - t.a, t.c - t.a).magnitude)).ToList(); double whole = area.Sum(); var here = new List<float>[3]; for (int i = 0; i < 3; i++) here[i] = new List<float>(); int tries = 0;
                for (int n = 0; n < spots && tries < spots * 6; tries++)
                {
                    double r = dice.NextDouble() * whole; int j = 0; while (j < all.Count - 1 && (r -= area[j]) > 0) j++; float u = (float)dice.NextDouble(), v = (float)dice.NextDouble(); if (u + v > 1) { u = 1 - u; v = 1 - v; } Vector3 mid = all[j].a + (all[j].b - all[j].a) * u + (all[j].c - all[j].a) * v; if (s.Wall.Near(mid + Vector3.up * 26, 20, out _) || !g.Top(mid, 6, 18, out _)) continue; n++; var who = new List<Actor>();
                    for (int i = 0; i < 4; i++) { Actor a = _g.PlayerAt(i); Vector3 p = mid + new Vector3(i % 2 * 24, 0, i / 2 * 24); float? y = s.Ground(p); a.Visible = y.HasValue; if (!y.HasValue || Mathf.Abs(y.Value - mid.y) > 25) { a.Visible = false; continue; } p.y = y.Value; a.CancelMove(); a.Stop(); a.Place(p, dice.Next(360)); who.Add(a); } _g.Rig.Fix(mid + new Vector3(90, 70, 90), mid + Vector3.up * 14);
                    for (int k = 0; k < 3; k++)
                    {
                        Stance.Off = k == 0; Stance.Flat = k == 1; foreach (Actor a in who) a.Stance.Anew(); for (int w = 0; w < 26; w++) yield return null; if (Arg("-pics") != null && n <= 3 && k != 1) yield return Shot($"stand_{at[1]}_{n}_{k}"); foreach (Actor a in who) { float[] f = Clear(a, g); if (f == null) continue; for (int i = 0; i < 2; i++) if (f[i] < 50) { here[k].Add(f[i]); sum[k].Add(f[i]); if (k == 2 && a.Stance.Told != "0.0/0.0/0/0") bent++; } }
                    }
                }
                Stance.Off = Stance.Flat = false; { var w = System.Diagnostics.Stopwatch.StartNew(); int looks = 0; foreach (SceneNpcView v in s.Npcs) if (v.Actor != null) for (int i = 0; i < 20; i++) { Stance.Look(s, v.Actor.transform.position, false, out _); looks++; } Note($"{place}: a look takes {w.Elapsed.TotalMilliseconds * 1000 / Mathf.Max(1, looks):0.0} us, {s.Npcs.Count} people, {s.Objects.Count} things, {g.Count} pieces, read in {s.Prints.Took * 1000:0} ms"); } Note($"{place}: {here[2].Count} soles. Original {Soles(here[0])}; body {Soles(here[1])}; feet {Soles(here[2])}");
            }
            Note($"all: original {Soles(sum[0])}; body {Soles(sum[1])}; feet {Soles(sum[2])}; {bent} feet on ground of their own"); float Off(List<float> l) => l.Count == 0 ? 0 : l.Average(x => Mathf.Abs(x)); Expect(sum[2].Count > 20 && Off(sum[2]) < Off(sum[0]) * 0.6f, $"the soles are nearer to the ground: {Off(sum[0]):0.00} before, {Off(sum[2]):0.00} now"); Finish();
        }
        static string Soles(List<float> l) => l.Count == 0 ? "none" : $"above by over 1: {100f * l.Count(x => x > 1) / l.Count:0}%, over 2: {100f * l.Count(x => x > 2) / l.Count:0}%, in it by over 1: {100f * l.Count(x => x < -1) / l.Count:0}%, over 2: {100f * l.Count(x => x < -2) / l.Count:0}%, most {l.Max():0.0} and {l.Min():0.0}, off by {l.Average(x => Mathf.Abs(x)):0.00}";
        /// The least room between each sole and what is drawn under it, below 0 when it is in the ground.
        static float[] Clear(Actor a, TreadGround g)
        {
            if (Lowest(a) == null || !a.Sole(true, out Vector3 l, out _, out float hl) || !a.Sole(false, out Vector3 r, out _, out float hr)) return null; var room = new float[] { 99, 99 }; Transform t = a.Body.transform; float y = a.Base.y; foreach (Vector3 v in _skin) { Vector3 q = t.TransformPoint(v); if (q.y > y + 9) continue; for (int k = 0; k < 2; k++) { Vector3 c = k == 0 ? l : r; if (new Vector2(q.x - c.x, q.z - c.z).magnitude > hl) continue; if (g.Top(new Vector3(q.x, y, q.z), 9, 14, out float h)) room[k] = Mathf.Min(room[k], q.y - h); } } return room;
        }
        void HoverSaid()
        {
            foreach (Hovering d in _stands.Values.OrderBy(d => d.Place).ThenBy(d => d.Who).ThenByDescending(d => Mathf.Abs(d.Root))) _log.Add($"HOVER {d.Place} {d.Who}{(d.Leader ? "*" : "")} {d.Act} root {(d.None ? "none" : d.Root.ToString("0.0"))} seen {(d.Seen < -90 ? "none" : d.Seen.ToString("0.0"))} moved {d.Down:0.0}{(d.Loose ? "!" : "")} feet {d.Feet} sole {d.Sole:0.0} gap {(d.Gap < -90 ? "none" : d.Gap.ToString("0.0"))} for {d.Time:0.0} s at {Own(d.At)} after {d.Ran}: {(d.Words.Length > 24 ? d.Words.Substring(0, 24) : d.Words)} | {d.Faces}".Replace((char)10, (char)32)); foreach (var x in _under.OrderBy(x => x.Key)) { List<float> l = x.Value; l.Sort(); _log.Add($"UNDER {x.Key} {l.Count} looks: the leader over the ground that is seen {l[l.Count / 20]:0.0} {l[l.Count / 2]:0.0} {l[l.Count * 19 / 20]:0.0}, most {l[l.Count - 1]:0.0}"); } foreach (var x in _bob.OrderBy(x => x.Key)) { List<float> l = x.Value; l.Sort(); if (l.Count > 20) _log.Add($"BOB {x.Key} {l.Count} steps: up or down by {l[l.Count / 2]:0.0} {l[l.Count * 19 / 20]:0.0} in a second, most {l[l.Count - 1]:0.0}"); } Note($"{_stood} looks, {_stands.Count} stand above or below the ground");
        }
    }
}
