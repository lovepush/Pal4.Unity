// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the plants in the wind.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -wind Q01/Q01,Q08/Q08 [-film 90]: the same places still and moving, what it costs, the switches, and grass under feet. With -film every picture of three seconds is written, half of them still.
        IEnumerator WindTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; int film = int.Parse(Arg("-film") ?? "0"); Visuals see = Visuals.Instance; Options.Info = 0;
            Color32[] Look() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); var c = t.GetPixels32(); Destroy(t); RenderTexture.active = old; return c; }
            float Apart(Color32[] a, Color32[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 24) n++; return 100f * n / a.Length; }
            Pal4.Core.Pack own = Packs.All.Find(p => p.Is("base-wind")); Expect(own != null && own.BuiltIn && own.Works, "the pack of the program works: " + own?.Problem); if (own == null) { Finish(); yield break; } void Turn(bool on) { Packs.Turn(Packs.All.Find(p => p.Is("base-wind")), on); see.Changed(false); }
            foreach (string place in Arg("-wind").Split(','))
            {
                string[] p = place.Split('/'); yield return Fresh(p[0], p[1], int.Parse(Arg("-progress") ?? "80100")); SceneView s = SceneView.Live; s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; SceneWind w = s.Wind; Expect(w.Blows && w.Moving > 100, $"{place}: {w.Faces} meshes, {w.Moving} triangles, {w.Took * 1000:0} ms"); if (!w.Blows) continue; yield return new WaitForSecondsRealtime(4); // the name of the place goes away
                // where the camera stands: as in play, in the grass, and before a tree
                Vector3 home = _g.Player.transform.position; var views = new List<(string name, Vector3? stand, Vector3 eye, Vector3 look)> { ("usual", null, home + CameraRig.Offset(_g.Rig.Yaw, 20, 380), home + Vector3.up * 45) }; if (!Open(s, views[0].eye, views[0].look)) views[0] = ("usual", null, Clear(s, home + Vector3.up * 45, 380, 20), home + Vector3.up * 45); Vector3? grass = Spot(s, home, true), tree = Spot(s, home, false);
                if (grass is Vector3 q) { views.Add(("grass", q, Clear(s, q + Vector3.up * 30, 300, 18), q + Vector3.up * 25)); } if (tree is Vector3 r) views.Add(("tree", null, Clear(s, r, 520, 6), r));
                foreach (var (name, stand, eye, look) in views)
                {
                    if (stand is Vector3 at) { _g.PlaceLeader(at); yield return new WaitForSecondsRealtime(0.5f); } _g.Rig.Fix(eye, look); Hidden(true); yield return Wait(4); Turn(false); yield return Wait(4); yield return Shot($"{p[1]}_{name}_still"); Color32[] a = Look(); yield return new WaitForSecondsRealtime(0.8f); float quiet = Apart(a, Look()); Turn(true); yield return Wait(4); yield return Shot($"{p[1]}_{name}_wind"); a = Look(); yield return new WaitForSecondsRealtime(0.8f); float moved = Apart(a, Look()); yield return Shot($"{p[1]}_{name}_later"); string told = $"{place} {name}: {moved:0.00}% of the picture moves, {quiet:0.00}% without"; if (quiet > 3) Note(told + " (water, cannot be told apart)"); else Expect(moved > quiet + 0.2f, told);
                    if (film > 0 && (name != "usual" || tree == null)) { Time.captureDeltaTime = 1f / 30; foreach (bool on in new[] { false, true }) { Turn(on); for (int i = 0; i < 6; i++) yield return null; Vector3 from = _g.Player.transform.position, side = Vector3.Cross(Vector3.up, look - eye); side.y = 0; side = side.normalized * 190; if (stand != null) { _g.PlaceLeader(from - side); yield return null; _g.Player.MoveTo(from + side, true); } for (int i = 0; i < film; i++) { _g.Rig.Fix(eye, look); yield return null; RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); RenderTexture.active = old; string d = System.IO.Path.Combine(_dir, $"film_{p[1]}_{name}_{(on ? "wind" : "still")}"); System.IO.Directory.CreateDirectory(d); System.IO.File.WriteAllBytes(System.IO.Path.Combine(d, $"{i:000}.jpg"), t.EncodeToJPG(90)); Destroy(t); } if (stand != null) { _g.PlaceLeader(from); _g.Player.Play(_g.Player.Idle); } } Time.captureDeltaTime = 0; }
                }
                // the ways to enlarge a smaller picture: they need to know how leaves have moved, or they smear them
                if (Arg("-scales") != null) { var (_, _, eye, look) = views[views.Count - 1]; _g.Rig.Fix(eye, look); foreach (Scaling m in see.Ready.ToArray()) { Options.Method = m; Options.Sharp = Sharpness.Quality; see.Rescale(); yield return Wait(60); yield return Shot($"{p[1]}_scale_{m}"); } Options.Method = Scaling.Native; see.Rescale(); yield return Wait(4); }
                // what it costs: in turns, because other programs use the same card
                _g.Rig.Fix(views[0].eye, views[0].look); Application.targetFrameRate = 1000; QualitySettings.vSyncCount = 0; _still = true; var cost = new float[2]; for (int turn = 0; turn < 6; turn++) { int k = turn % 2; Turn(k == 1); yield return new WaitForSecondsRealtime(0.3f); int frames = Time.frameCount; float from = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(0.8f); cost[k] += (Time.realtimeSinceStartup - from) * 1000 / 3 / Mathf.Max(1, Time.frameCount - frames); } _still = false; Visuals.Pace(); Note($"pace {place}: still {cost[0]:0.00} ms, wind {cost[1]:0.00} ms");
                // the original look and the switch bring the plain materials back
                bool Plain() => !s.GetComponentsInChildren<MeshRenderer>(true).Any(x => x.sharedMaterial != null && x.sharedMaterial.shader.name == "Pal4/Wind"); Expect(!Plain(), "moving materials are used"); Options.Enhanced = false; see.Changed(false); Expect(Plain() && !w.Blows, "the original look stands still"); Options.Enhanced = true; see.Changed(false); Expect(w.Blows, "and moves again"); Turn(false); Expect(Plain(), "switched off"); Turn(true); Hidden(false); _g.Rig.Follow();
            }
            Finish();
        }
        /// -windall Q04,M or all: every kind of plant of every place the packs tell about, with whatever moves painted red. What moves without the wind (water) is left alone.
        IEnumerator WindAll()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Visuals see = Visuals.Instance; Options.Info = 0; string[] want = Arg("-windall").Split(','); var told = new HashSet<string>(); int shots = 0; Pal4.Core.Pack own = Packs.All.Find(p => p.Is("base-wind")); if (own == null || !own.Works) { Debug.LogError("no wind: " + own?.Problem); Finish(); yield break; }
            Color32[] Look() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); var c = t.GetPixels32(); Destroy(t); RenderTexture.active = old; return c; } void Turn(bool on) { Packs.Turn(Packs.All.Find(p => p.Is("base-wind")), on); see.Changed(false); }
            foreach (string place in own.Entries.Where(e => e.Target == Pal4.Core.PackFiles.Wind).SelectMany(e => e.Maps).Distinct().Where(m => want.Any(x => x == "all" || m.StartsWith(x, StringComparison.OrdinalIgnoreCase))))
            {
                string[] p = place.Split('/'); yield return Fresh(p[0], p[1], int.Parse(Arg("-progress") ?? "80100")); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; } s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; SceneWind w = s.Wind; Expect(w.Blows && w.Moving > 0, $"{place}: {w.Faces} meshes, {w.Moving} triangles, {w.Took * 1000:0} ms"); if (!w.Blows) continue; Hidden(true); Vector3 home = _g.Player.transform.position;
                var views = new List<(string name, Vector3? stand, Vector3 eye, Vector3 look)>(); if (Spot(s, home, true) is Vector3 q) views.Add(("grass", q, Clear(s, q + Vector3.up * 30, 220, 20), q + Vector3.up * 25));
                foreach (PlantFace f in s.GetComponentsInChildren<PlantFace>()) { if (!f.On || !told.Add(f.name + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(f.Of) + (Arg("-every") == null ? "" : place))) continue; Mesh m = f.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; var k = new List<Vector4>(); m.GetUVs(2, k); var best = Enumerable.Range(0, v.Length).Where(i => k[i].x > 0.2f).GroupBy(i => (Mathf.FloorToInt(v[i].x / 150), Mathf.FloorToInt(v[i].z / 150))).OrderByDescending(g => Mathf.Min(g.Count(), 60)).ThenBy(g => (v[g.First()] - home).sqrMagnitude).FirstOrDefault(); if (best == null) { Debug.LogWarning($"{place} {f.name}: nothing sways"); continue; }
                    var b = new Bounds(v[best.First()], Vector3.zero); foreach (int i in best) b.Encapsulate(v[i]); views.Add((f.name, null, Clear(s, b.center, Mathf.Clamp(b.size.magnitude * 1.5f, 130, 1100), 8), b.center)); }
                foreach (var (name, stand, eye, look) in views)
                {
                    if (stand is Vector3 at) { _g.PlaceLeader(at); yield return Wait(12); } _g.Rig.Fix(eye, look); Turn(false); Time.captureDeltaTime = 0.3f; yield return Wait(3); Color32[] a = Look(); var quiet = new bool[a.Length]; for (int n = 0; n < 3; n++) { yield return null; Color32[] c = Look(); for (int i = 0; i < c.Length; i++) if (Far(a[i], c[i])) quiet[i] = true; }
                    Turn(true); yield return Wait(3); Color32[] first = Look(); var moved = new bool[a.Length]; for (int n = 0; n < 4; n++) { yield return null; Color32[] c = Look(); for (int i = 0; i < c.Length; i++) if (Far(first[i], c[i])) moved[i] = true; } Time.captureDeltaTime = 0; int W = _rt.width, H = _rt.height, count = 0; var o = new Color32[W / 2 * (H / 2)]; for (int y = 0; y < H / 2; y++) for (int x = 0; x < W / 2; x++) { int i = y * 2 * W + x * 2; bool hit = moved[i] && !quiet[i]; Color32 c = first[i]; if (hit) count++; o[y * (W / 2) + x] = hit && name != "grass" ? new Color32((byte)(128 + c.r / 2), (byte)(c.g / 2), (byte)(c.b / 2), 255) : c; }
                    var t = new Texture2D(W / 2, H / 2, TextureFormat.RGB24, false); t.SetPixels32(o); System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"{shots++:000}_{place.Replace('/', '-')}_{name}.jpg"), t.EncodeToJPG(88)); Destroy(t); if (name != "grass" && count * 400f / a.Length < 0.02f) Debug.LogWarning($"{place} {name}: does not seem to move");
                }
                Hidden(false); _g.Rig.Follow();
            }
            Finish();
        }
        static bool Far(Color32 a, Color32 b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 30;
        /// The interface is left out of the pictures.
        void Hidden(bool on) { CanvasGroup c = _g.Ui.GetComponent<CanvasGroup>(); if (c == null) c = _g.Ui.gameObject.AddComponent<CanvasGroup>(); c.alpha = on ? 0 : 1; }
        /// An eye with nothing between it and what it looks at.
        Vector3 Clear(SceneView s, Vector3 at, float far, float up) { for (int i = 0; i < 16; i++) { Vector3 e = at + CameraRig.Offset(_g.Rig.Yaw + (i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * 22.5f, up, far); if (Open(s, e, at) && Leaves(s, e, far * 0.38f) < 6 && Leaves(s, (e * 2 + at) / 3, far * 0.17f) < 6) return e; } return at + CameraRig.Offset(_g.Rig.Yaw, up, far); }
        /// Nothing that is drawn, other than plants, stands between the two.
        static bool Open(SceneView s, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float len = d.magnitude; d /= len; len *= 0.94f; var ray = new Ray(a, d); foreach (MeshRenderer r in s.GetComponentsInChildren<MeshRenderer>()) { if (r.GetComponent<PlantFace>() != null || !r.bounds.IntersectRay(ray, out float near) || near > len) continue; Mesh m = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || !m.isReadable) continue; Matrix4x4 to = r.transform.localToWorldMatrix; Vector3[] v = m.vertices; int[] t = m.triangles;
                for (int i = 0; i < t.Length; i += 3) { Vector3 o = to.MultiplyPoint3x4(v[t[i]]), e = to.MultiplyPoint3x4(v[t[i + 1]]) - o, f = to.MultiplyPoint3x4(v[t[i + 2]]) - o, q = Vector3.Cross(d, f); float k = Vector3.Dot(e, q); if (Mathf.Abs(k) < 1e-6f) continue; Vector3 w = a - o; float x = Vector3.Dot(w, q) / k; if (x < 0 || x > 1) continue; Vector3 c = Vector3.Cross(w, e); float y = Vector3.Dot(d, c) / k; if (y < 0 || x + y > 1) continue; float z = Vector3.Dot(f, c) / k; if (z > 0 && z < len) return false; } } return true;
        }
        static int Leaves(SceneView s, Vector3 at, float far) { int n = 0; foreach (PlantFace f in s.GetComponentsInChildren<PlantFace>()) { Mesh m = f.GetComponent<MeshFilter>().sharedMesh; if (m.bounds.SqrDistance(at) > far * far) continue; foreach (Vector3 v in m.vertices) if ((v - at).sqrMagnitude < far * far) n++; } return n; }
        /// The nearest place with much grass where somebody can stand, or the middle of leaves near by.
        static Vector3? Spot(SceneView s, Vector3 home, bool grass)
        {
            var cells = new Dictionary<(int, int), (int n, Vector3 sum)>(); foreach (PlantFace f in s.GetComponentsInChildren<PlantFace>()) { Mesh m = f.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; var k = new List<Vector4>(); m.GetUVs(2, k); for (int i = 0; i < v.Length && i < k.Count; i++) { if (grass ? k[i].z <= 0 : k[i].z > 0 || k[i].x < 1) continue; var c = (Mathf.FloorToInt(v[i].x / 120), Mathf.FloorToInt(v[i].z / 120)); cells.TryGetValue(c, out var o); cells[c] = (o.n + 1, o.sum + v[i]); } }
            foreach (var c in cells.Values.Where(c => c.n >= (grass ? 24 : 60)).OrderBy(c => (c.sum / c.n - home).magnitude)) { Vector3 q = c.sum / c.n; if (!grass) { if ((q - home).magnitude > 250 && s.Ground(q) is float g && q.y - g > 50 && q.y - g < 900) return q; continue; } if (s.Ground(q + Vector3.up * 20) is float y && Mathf.Abs(y - q.y) < 40 && !s.Wall.Near(new Vector3(q.x, y + 25, q.z), 14, out _)) return new Vector3(q.x, y, q.z); } return null;
        }
    }
}
