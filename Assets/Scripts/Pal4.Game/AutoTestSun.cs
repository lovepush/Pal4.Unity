// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the shadows in the sun, and the tool that finds where the sun of a place stands.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -suns Q02/Q02,Q08/Q08: for every direction, how well "nothing stands between the ground and the sun" agrees with the light painted on the ground. The best one is written as a line for Resources/Sun.txt.
        /// "all:M01,Q0": every place out of doors in these worlds; the names of rooms have an N and a number.
        static IEnumerable<string> SunPlaces(string arg)
        {
            if (!arg.StartsWith("all:")) return arg.Split(','); var l = new List<string>(); foreach (string w in arg.Substring(4).Split(',')) { Pal4.Core.CpkArchive a = GameData.Archive($"PALWorld/{w}.cpk"); if (a == null) continue; foreach (string f in a.ListFiles()) { var m = System.Text.RegularExpressions.Regex.Match(f, @"^([^\\/]+)[\\/]([^\\/]+)\.bsp$", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (m.Success && m.Groups[1].Value.Equals(m.Groups[2].Value, StringComparison.OrdinalIgnoreCase) && !System.Text.RegularExpressions.Regex.IsMatch(m.Groups[1].Value, "N\\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) l.Add(w + "/" + m.Groups[1].Value); } } return l.OrderBy(x => x);
        }
        IEnumerator SunFind()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true;
            foreach (string place in SunPlaces(Arg("-suns")))
            {
                string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; /* no story here */ _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; } if (s.transform.Find("sky") == null) { Note($"{place}: no sky"); continue; } GroundLight g = s.Sun.Ground; if (g == null) { yield return s.Sun.Begin(s, true); g = s.Sun.Ground; } for (int i = 0; i < 60 && !g.Ready; i++) yield return null; if (!g.Ready) { Note($"{place}: no painted light"); continue; }
                float began = Time.realtimeSinceStartup; float[] sums = g.Sums(); var dice = new System.Random(7); var at = new List<Vector3>(); var light = new List<Color>(); for (int i = 0; i < 120000 && at.Count < 2500; i++) if (g.Any(dice, sums, out Vector3 q) && s.Ground(q) is float y && Mathf.Abs(y - q.y) < 12 && g.At(q, 3, 3, out Color c) && /* not what nobody sees, nor what lies under a roof */ GroundLight.Bright(c) > 0.03f && s.Solid.Ray(q + Vector3.up * 3, Vector3.up, 2000) >= 2000) { at.Add(q + Vector3.up * 3); light.Add(c); } if (at.Count < 500) { Note($"{place}: only {at.Count} places on the ground"); continue; }
                var trees = new Collision(128); foreach (string layer in new[] { "clip", "clipNA" }) { Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true)) { Mesh m = r.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; for (int i = 0; i + 2 < t.Length; i += 3) trees.Add(v[t[i]], v[t[i + 1]], v[t[i + 2]]); } }
                float[] b = light.Select(GroundLight.Bright).ToArray(); (float score, bool[] free) Try(float yaw, float pitch, int step) { Vector3 to = -(Quaternion.Euler(pitch, yaw, 0) * Vector3.forward); var free = new bool[at.Count]; double n = 0, sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0; for (int i = 0; i < at.Count; i += step) { free[i] = s.Solid.Ray(at[i], to, 3000) >= 3000 && trees.Ray(at[i], to, 3000) >= 3000; double x = free[i] ? 1 : 0, y = b[i]; n++; sx += x; sy += y; sxx += x * x; syy += y * y; sxy += x * y; } double d = Math.Sqrt(Math.Max(1e-9, (n * sxx - sx * sx) * (n * syy - sy * sy))); return ((float)((n * sxy - sx * sy) / d), free); }
                var all = new List<(float yaw, float pitch, float score)>(); for (int a = 0; a < 360; a += 12) for (int h = 20; h <= 80; h += 10) all.Add((a, h, 0)); int near = Mathf.Max(1, at.Count / 1000); Task job = Task.Run(() => Parallel.For(0, all.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => { var x = all[i]; x.score = Try(x.yaw, x.pitch, near).score; lock (all) all[i] = x; })); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogException(job.Exception); continue; }
                var best = all.OrderByDescending(x => x.score).First(); var other = all.Where(x => Mathf.Abs(Mathf.DeltaAngle(x.yaw, best.yaw)) > 45).OrderByDescending(x => x.score).First(); var fine = new List<(float yaw, float pitch, float score)>(); for (int a = -9; a <= 9; a += 3) for (int h = -8; h <= 8; h += 4) fine.Add((Mathf.Repeat(best.yaw + a, 360), Mathf.Clamp(best.pitch + h, 12, 86), 0)); job = Task.Run(() => Parallel.For(0, fine.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => { var x = fine[i]; x.score = Try(x.yaw, x.pitch, 1).score; lock (fine) fine[i] = x; })); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogException(job.Exception); continue; }
                best = fine.OrderByDescending(x => x.score).First(); bool[] open = Try(best.yaw, best.pitch, 1).free; Color Middle(bool want, float from, float to) { var l = Enumerable.Range(0, at.Count).Where(i => open[i] == want).OrderBy(i => b[i]).Select(i => light[i]).ToList(); int i0 = (int)(l.Count * from), i1 = Mathf.Max(i0 + 1, (int)(l.Count * to)); Color c = Color.clear; for (int i = i0; i < i1 && i < l.Count; i++) c += l[i]; return c / Mathf.Max(1, i1 - i0); }
                Color dark = Middle(false, 0.04f, 0.2f), lit = Middle(true, 0.4f, 0.8f); string N(float v) => v.ToString("0.00", CultureInfo.InvariantCulture); Note($"SUN {place} {best.yaw:0} {best.pitch:0} {N(dark.r)} {N(dark.g)} {N(dark.b)} {N(lit.r)} {N(lit.g)} {N(lit.b)} # agrees {N(best.score)}, elsewhere {other.yaw:0}/{other.pitch:0} {N(other.score)}, open {100 * open.Count(x => x) / at.Count}% of {at.Count}, {Time.realtimeSinceStartup - began:0.0} s");
            }
            Finish();
        }

        /// -sun Q02/Q02: somebody in the sun and in the shade, without and with shadows, what it costs, and the switches.
        IEnumerator SunTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Visuals see = Visuals.Instance; Options.Info = 0;
            Color32[] Look() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); var c = t.GetPixels32(); Destroy(t); RenderTexture.active = old; return c; } void Turn(bool on) { Options.Sun = on; see.Changed(false); }
            foreach (string place in Arg("-sun").Split(','))
            {
                string[] p = place.Split('/'); yield return Fresh(p[0], p[1], int.Parse(Arg("-progress") ?? "80100")); SceneView s = SceneView.Live; s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; SceneSun sun = s.Sun; Expect(sun.Look != null, $"{place}: the sun is known, {sun.Ground?.Triangles} pieces of ground, {sun.Took * 1000:0} ms"); if (sun.Look == null) continue; yield return new WaitForSecondsRealtime(4); Expect(sun.On && sun.Ground.Ready, "it shines");
                Vector3 home = _g.Player.transform.position; Vector3? bright = InSun(s, home), dark = SunSpot(s, bright ?? home, false, 60); float yaw = sun.Look.Yaw; var views = new List<(string name, Vector3 stand, float turn, float up, float far)> { ("usual", home, _g.Rig.Yaw, 20, 380) }; if (bright is Vector3 q) { views.Add(("sun", q, 0, 24, 230)); views.Add(("wide", q, 40, 32, 620)); } if (dark is Vector3 r) views.Add(("shade", r, 0, 24, 230)); Expect(bright != null, "a place in the sun"); if (dark == null) Note(place + ": no shade near by");
                foreach (var (name, stand, turn, up, far) in views)
                {
                    _g.PlaceLeader(stand); _g.Player.Face(yaw); yield return Wait(3); Vector3 look = _g.Player.transform.position + Vector3.up * 38, eye = Clear(s, look, far, up); _g.Rig.Fix(eye, look); Hidden(true); Turn(false); yield return Wait(6); Expect(_g.Player.Tinted == 0, "plain light without the sun"); yield return Shot($"{p[1]}_{name}_off"); Color32[] a = Look(); Turn(true); yield return new WaitForSecondsRealtime(0.8f); yield return Shot($"{p[1]}_{name}_on"); Color32[] b = Look(); int n = 0; for (int i = 0; i < a.Length; i++) if (Darker(a[i], b[i])) n++; sun.Ground.Under(_g.Player.transform.position, out float under); Note($"{place} {name}: {100f * n / a.Length:0.00}% of the picture darker, ground {under:0.00}, sun on the player {_g.Player.Sun:0.00}, tint {_g.Player.Tinted:x}"); if (name == "sun") { Expect(n > a.Length / 2000, "a shadow is seen"); Expect(_g.Player.Sun > 0.7f, "bright in the sun"); } if (name == "shade") Expect(_g.Player.Sun < 0.5f, "darker in the shade");
                }
                if (bright is Vector3 from && dark is Vector3 to) { /* from the sun into the shade: the light on the player changes little by little */ _g.PlaceLeader(from); yield return new WaitForSecondsRealtime(0.8f); float was = _g.Player.Sun, first = was, most = 0; for (float t0 = Time.time, t = 0; t < 2.5f; t = Time.time - t0) { _g.PlaceLeader(Vector3.Lerp(from, to, t / 1.5f)); yield return null; most = Mathf.Max(most, Mathf.Abs(_g.Player.Sun - was) / Mathf.Max(0.001f, Time.deltaTime)); was = _g.Player.Sun; } Note($"{place} walk: sun on the player {first:0.00} to {was:0.00}, at most {most:0.0} a second"); Expect(first > 0.7f && was < 0.5f && most < 3, "it gets dark softly on the way into the shade"); }
                /* what it costs, in turns */ Application.targetFrameRate = 1000; QualitySettings.vSyncCount = 0; _still = true; _g.PlaceLeader(home); _g.Rig.Follow(); var cost = new float[2]; for (int k = 0; k < 6; k++) { Turn(k % 2 == 1); yield return new WaitForSecondsRealtime(0.3f); int frames = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(0.8f); cost[k % 2] += (Time.realtimeSinceStartup - t0) * 1000 / 3 / Mathf.Max(1, Time.frameCount - frames); } _still = false; Visuals.Pace(); Note($"pace {place}: without {cost[0]:0.00} ms, with {cost[1]:0.00} ms");
                Options.Enhanced = false; see.Changed(false); yield return Wait(4); Expect(!sun.On && !s.Sunny && _g.Player.Tinted == 0, "the original look has no sun"); Options.Enhanced = true; see.Changed(false); yield return Wait(4); Expect(sun.On && _g.Player.Tinted != 0, "and it is back"); Hidden(false); _g.Rig.Follow();
            }
            Finish();
        }
        /// -sunall M0,Q04 or all: four places on a sheet; without the sun, with it, and in the shade.
        IEnumerator SunAll()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Visuals see = Visuals.Instance; Options.Info = 0; string[] want = Arg("-sunall").Split(','); const int W = 426, H = 240, Rows = 4; var sheet = new Texture2D(W * 3, H * Rows, TextureFormat.RGB24, false); int row = 0, sheets = 0; string on = "";
            void Take(int column) { RenderTexture small = RenderTexture.GetTemporary(W, H, 0), old = RenderTexture.active; Graphics.Blit(_rt, small); RenderTexture.active = small; sheet.ReadPixels(new Rect(0, 0, W, H), column * W, (Rows - 1 - row) * H); RenderTexture.active = old; RenderTexture.ReleaseTemporary(small); } void Write() { if (row == 0) return; sheet.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"sheet_{sheets:00}.jpg"), sheet.EncodeToJPG(88)); Note($"sheet {sheets:00}: {on}"); sheets++; row = 0; on = ""; sheet.SetPixels32(new Color32[W * 3 * H * Rows]); }
            foreach (string place in SunLook.Places.Where(m => want.Any(x => x == "all" || m.StartsWith(x, StringComparison.OrdinalIgnoreCase))).OrderBy(x => x).ToArray())
            {
                string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; } s.Monsters.ForEach(m => { if (m.Actor != null) m.Actor.Visible = false; }); s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; _g.Ui.CloseTalk(); _g.Ui.ClearFade(); Hidden(true); for (int i = 0; i < 40 && !s.Sun.Ground.Ready; i++) yield return null; yield return Wait(3);
                Vector3 home = _g.Player.transform.position; foreach (SceneNpcView v in s.Npcs) if (v.Actor != null && v.Visible) { home = v.Actor.transform.position; break; } Vector3? bright = InSun(s, home), dark = SunSpot(s, bright ?? home, false, 60); if (bright == null) Note($"{place}: no place all in the sun"); if (dark == null) Note($"{place}: no place all in the shade"); Vector3 q = bright ?? home;
                IEnumerator Stand(Vector3 at) { _g.PlaceLeader(at); _g.Player.Face(s.Sun.Look.Yaw + 90); yield return Wait(2); Vector3 look = _g.Player.transform.position + Vector3.up * 30; _g.Rig.Fix(Clear(s, look, 250, 28), look); }
                yield return Stand(q); Options.Sun = false; see.Changed(false); yield return Wait(4); Take(0); Color32[] a = sheet.GetPixels32(); Options.Sun = true; see.Changed(false); yield return new WaitForSecondsRealtime(0.5f); Take(1); Color32[] b = sheet.GetPixels32(); int n = 0; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = ((Rows - 1 - row) * H + y) * W * 3 + x; if (Darker(a[i], b[i + W])) n++; }
                float sunny = _g.Player.Sun; if (dark is Vector3 r) { yield return Stand(r); yield return new WaitForSecondsRealtime(0.6f); Take(2); } Note($"{place}: {100f * n / (W * H):0.00}% darker, sun {sunny:0.00} and {_g.Player.Sun:0.00}, {s.Sun.Took * 1000:0} ms"); if (bright != null && n < W * H / 2500) Debug.LogWarning(place + ": hardly a shadow"); on += place + " "; if (++row == Rows) Write();
            }
            Write(); Finish();
        }
        /// Nights have shadows too: a part of the light is gone, whatever there was of it.
        static bool Darker(Color a, Color b) { float x = GroundLight.Bright(a), y = GroundLight.Bright(b); return x - y > Mathf.Max(0.012f, x * 0.12f); }
        /// A place in the sun, near by if there is one.
        static Vector3? InSun(SceneView s, Vector3 home) { Vector3? q = SunSpot(s, home, true, 60); var dice = new System.Random(5); float[] sums = s.Sun.Ground.Sums(); for (int i = 0; i < 400 && q == null; i++) if (s.Sun.Ground.Any(dice, sums, out Vector3 z)) q = SunSpot(s, z, true, 1); return q; }
        /// The nearest place with sun all around, or in the shade, where somebody can stand.
        static Vector3? SunSpot(SceneView s, Vector3 home, bool bright, int rings)
        {
            float lo = GroundLight.Bright(s.Sun.Look.Shade), hi = GroundLight.Bright(s.Sun.Look.Lit); for (int ring = 0; ring < rings; ring++) for (int k = 0; k < Mathf.Max(1, ring * 5); k++) { float a = k * Mathf.PI * 2 / Mathf.Max(1, ring * 5); Vector3 q = home + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * ring * 35; if (!(s.Ground(q + Vector3.up * 10) is float y)) continue; q.y = y; if (s.Wall.Near(q + Vector3.up * 25, 40, out _)) continue; bool ok = true; for (int i = 0; ok && i < 8; i++) { Vector3 z = q + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (bright ? 45 : 18); ok = s.Sun.Ground.Under(z, out float b) && (bright ? b > Mathf.Lerp(lo, hi, 0.85f) : b < Mathf.Lerp(lo, hi, 0.2f)); } if (ok) return q; } return null;
        }
    }
}
