// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Lists where in the game water runs.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -currents all: currents.txt has a line for every surface with a picture that moves, of every place and every ground of a battle.
        IEnumerator CurrentsTest()
        {
            if (Arg("-currents") != "all") { yield return CurrentsLook(); yield break; }
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; var seen = new HashSet<string>(); using var text = new StreamWriter(Path.Combine(_dir, "currents.txt"));
            foreach (string place in Places().Concat(Grounds.Select(x => "CombatWorld/" + x)))
            {
                bool fight = place.StartsWith("CombatWorld/"); string[] p = place.Split((char)47); string cpk = fight ? $"PALWorld/{place}.cpk" : $"PALWorld/{p[0]}.cpk", dir = p[1] + "\\"; CpkArchive a = GameData.Archive(cpk); if (a == null) { Note(place + " no archive"); continue; } List<string> files; lock (a) files = a.ListFiles().Select(f => f.Replace((char)47, (char)92)).Where(f => f.StartsWith(dir, StringComparison.OrdinalIgnoreCase) && (f.EndsWith(".dff", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase))).ToList();
                foreach (string f in files)
                {
                    try
                    {
                        byte[] b = GameData.Read(cpk, f), u = GameData.Read(cpk, f.Substring(0, f.Length - 4) + ".uva"); if (b == null) continue; Dictionary<string, RwUvAnim> uv = u == null ? new Dictionary<string, RwUvAnim>() : RenderWare.ReadUvAnimDict(u); List<Batch> l = f.EndsWith("bsp", StringComparison.OrdinalIgnoreCase) ? Batch.World(RenderWare.ReadWorld(b)) : Batch.Clump(RenderWare.ReadClump(b));
                        foreach (Batch x in l)
                        {
                            string n = x.Material.Texture ?? ""; bool level = WaterFace.Is(Path.GetFileNameWithoutExtension(n)), run = FlowFace.Is(n); var bound = new List<RwUvAnim>(); foreach (string k in x.Material.UvAnims) if (uv.TryGetValue(k, out RwUvAnim anim)) bound.Add(anim); if (!level && !run && bound.Count == 0) continue;
                            Mesh m = x.Build(n); Vector3[] v = m.vertices; int[] t = m.triangles; double flat = 0, slope = 0, up = 0; for (int i = 0; i + 2 < t.Length; i += 3) { Vector3 c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); float big = c.magnitude, y = Mathf.Abs(c.y) / Mathf.Max(big, 1e-6f); if (y > 0.9f) flat += big / 2; else if (y > 0.4f) slope += big / 2; else up += big / 2; }
                            RwUvAnim.EvaluateUnity(bound, 0, out float a0, out float b0, out float x0, out float _, out float _, out float y0); RwUvAnim.EvaluateUnity(bound, 0.05f, out float a1, out float b1, out float x1, out float _, out float _, out float y1); LoadedTexture pic = Textures.Get(cpk, dir, n); string color = "-"; if (pic?.Texture != null) { Color32[] px = Thumb(pic.Texture, 32); double cr = 0, cg = 0, cb = 0, ca = 0; foreach (Color32 c in px) { cr += c.r; cg += c.g; cb += c.b; ca += c.a; } color = $"{cr / 1024:0} {cg / 1024:0} {cb / 1024:0} {ca / 1024:0}"; string key = n.ToLowerInvariant() + "_" + color.Replace((char)32, (char)95); if (seen.Add(key)) { RenderTexture r = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(pic.Texture, r); RenderTexture.active = r; var o = new Texture2D(256, 256, TextureFormat.RGB24, false); o.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); File.WriteAllBytes(Path.Combine(_dir, $"pic_{Path.GetFileNameWithoutExtension(key.Replace(".", ""))}.png"), o.EncodeToPNG()); Destroy(o); } }
                            text.WriteLine(FormattableString.Invariant($"{place}|{f.Substring(dir.Length)}|{n}|{(run ? "run" : level ? "level" : "")}|{(x1 - x0) / 0.05f:0.000} {(y1 - y0) / 0.05f:0.000} {(Mathf.Abs(a1 - a0) + Mathf.Abs(b1 - b0) > 1e-4f ? "turns" : "")}|{t.Length / 3}|{flat:0} {slope:0} {up:0}|{m.bounds.min.x:0} {m.bounds.min.y:0} {m.bounds.min.z:0} .. {m.bounds.max.x:0} {m.bounds.max.y:0} {m.bounds.max.z:0}|{color}")); Destroy(m);
                        }
                    }
                    catch (Exception e) { Note($"{place} {f}: {e.Message}"); }
                }
                if (!fight || p.Length > 1)
                {
                    byte[] g = fight ? null : GameData.Read("scenedata.cpk", $"{p[0]}\\{p[1]}\\GameObjs.gob"); if (g != null) foreach (SceneObject o in SceneData.Objects(g)) { string fx = SceneView.EffectOf(o); if (fx.Length > 0) text.WriteLine(FormattableString.Invariant($"{place}|effect|{fx}|{o.Name}|scale {o.Scale:0.00}|{o.Position.X:0} {o.Position.Y:0} {o.Position.Z:0}")); else { GameData.Split(o.Directory, out string oc, out string od); if (o.Model.Length > 0 && GameData.Read(oc, od + o.Model + ".uva") != null) text.WriteLine($"{place}|thing|{o.Model}|{o.Name}"); } }
                }
                yield return null;
            }
            Finish();
        }
        /// Points on the water of a place, and which way it lies there.
        static List<(Vector3 p, float steep, float a)> WaterSpots(SceneView s, float apart)
        {
            var l = new List<(Vector3, float, float)>(); foreach (MeshFilter f in s.Flows.Select(x => x.GetComponent<MeshFilter>()).Concat(s.Waters.Select(x => x.GetComponent<MeshFilter>()))) { Mesh m = f.sharedMesh; if (m == null || !m.isReadable) continue; Vector3[] v = m.vertices; int[] t = m.triangles; for (int i = 0; i + 2 < t.Length; i += 3) { Vector3 a = f.transform.TransformPoint(v[t[i]]), b = f.transform.TransformPoint(v[t[i + 1]]) - a, c = f.transform.TransformPoint(v[t[i + 2]]) - a, n = Vector3.Cross(b, c); float big = n.magnitude; if (big < 1) continue; int k = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(b.magnitude, c.magnitude) / apart), 1, 60); for (int x = 0; x < k; x++) for (int y = 0; x + y < k; y++) { float e = (x + 0.33f) / k, g = (y + 0.33f) / k; l.Add((a + b * e + c * g, 1 - Mathf.Abs(n.y / big), big / k / k)); } } } return l;
        }
        /// -currents M09/1,Q05/Q05 [-views 4] [-look x,y,z,x,y,z;...] [-old 1]: pictures of the running water of these places; with -old also as it is with the switch off.
        IEnumerator CurrentsLook()
        {
            bool begun = false; int spots = int.Parse(Arg("-views") ?? "4");
            foreach (string place in Arg("-currents").Split((char)44))
            {
                string[] p = place.Split((char)47); if (!begun) { yield return Ready(place, 80100); begun = true; } else yield return Fresh(p[0], p[1], 80100); SceneView s = SceneView.Live; float to = Time.realtimeSinceStartup + 20; while (s.Working && Time.realtimeSinceStartup < to) yield return null; _g.Ui.CloseTalk(); _g.Ui.ClearFade(); s.Monsters.Clear(); s.Events.Clear(); Options.Info = 0; Hidden(true); Note($"{place} {_g.PlaceName(p[0], p[1])}: {s.Flows.Count} flows, {s.Waters.Count} waters, fluid {s.Fluid.On} {s.Fluid.Told}"); foreach (string x in s.Fluid.Notes) Note("  " + x); if (Arg("-levels") is string some && s.Fluid.Bed != null) foreach (string v in some.Split((char)59)) { float[] n = v.Split((char)44).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); float deep = s.Fluid.Bed.Deep(new Vector3(n[0], 0, n[1]), out float level); Note(FormattableString.Invariant($"  at {n[0]:0} {n[1]:0}: {level:0.0}, {deep:0} deep")); } if (s.Fluid.Bed != null) { Texture2D map = s.Fluid.Bed.Map(1400); File.WriteAllBytes(Path.Combine(_dir, $"map_{p[0]}{p[1]}.png"), map.EncodeToPNG()); Destroy(map); }
                foreach (SceneObjectView v in s.Objects) { string fx = SceneView.EffectOf(v.Data); if (fx.Length > 0 && v.Visible) Note(FormattableString.Invariant($"  {fx} {v.Data.Name} {v.Seat.position:0} x{v.Data.Scale:0.0}")); }
                var eyes = new List<(Vector3 eye, Vector3 at)>(); if (Arg("-look") is string given) foreach (string v in given.Split((char)59)) { float[] n = v.Split((char)44).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); eyes.Add((new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]))); }
                else eyes = WaterViews(s, spots);
                for (int turn = Arg("-old") != null ? 0 : 1; turn < 2; turn++) { if (Arg("-old") != null) { Options.Fluid = turn == 1; Visuals.Instance.Changed(false); for (int i = 0; i < 600 && turn == 1 && s.Fluid.Working; i++) yield return null; yield return Wait(4); } for (int i = 0; i < eyes.Count; i++) { _g.Rig.Fix(eyes[i].eye, eyes[i].at); yield return Wait(turn == 0 ? 10 : 70); yield return Shot(Name(p, i, turn)); if (turn == 1) Note(FormattableString.Invariant($"  picture {i}: mirrors at {Visuals.Instance.MirrorHeight:0} and {Visuals.Instance.MirrorHeight2:0}, looked at {eyes[i].at.y:0}")); if (Arg("-probe") != null) Probe(s, Arg("-probe")); /* only some of the parts of it */ if (Arg("-only") is string only) { foreach (string x in only.Split((char)43)) { foreach (Renderer r in s.Fluid.Parts) r.forceRenderingOff = !r.name.Contains(x); yield return Wait(3); yield return Shot(Name(p, i, turn) + "_" + x.Replace((char)32, (char)95)); } foreach (Renderer r in s.Fluid.Parts) r.forceRenderingOff = false; } } } Hidden(false); _g.Rig.Follow();
            }
            Finish();
        }
        static string Name(string[] p, int i, int turn) => $"{p[0]}{p[1]}_{i}_{(turn == 0 ? "a" : "b")}";
        /// Places somebody could stand at from which running water is seen, the greatest and steepest first.
        List<(Vector3 eye, Vector3 at)> WaterViews(SceneView s, int spots)
        {
                var eyes = new List<(Vector3 eye, Vector3 at)>();
                {
                    var goals = WaterSpots(s, 220); var floor = s.Floor.Pieces().Select(t => (t.a + t.b + t.c) / 3).ToList(); int step = Mathf.Max(1, floor.Count / 1200); float from = Time.realtimeSinceStartup;
                    foreach (var g in goals.OrderByDescending(x => Mathf.Min(x.a, 60000) * (1 + 8 * x.steep))) { if (eyes.Count >= spots || Time.realtimeSinceStartup - from > 6) break; if (eyes.Any(x => (x.at - g.p).magnitude < 700)) continue; Vector3 best = default; float found = 1e9f; for (int i = 0; i < floor.Count; i += step) { Vector3 q = floor[i] + Vector3.up * 130, d = g.p + Vector3.up * 3 - q; float far = d.magnitude; if (far < 200 || far > 1600 || Mathf.Abs(far - 560) >= found) continue; if (s.Solid.Ray(q, d / far, far) < far - 30) continue; found = Mathf.Abs(far - 560); best = q; } if (found > 1e8f) continue; eyes.Add((best, g.p)); Note(FormattableString.Invariant($"  view {eyes.Count - 1}: {best.x:0},{best.y:0},{best.z:0},{g.p.x:0},{g.p.y:0},{g.p.z:0} steep {g.steep:0.00}")); }
                }
                return eyes;
        }
    }
}
