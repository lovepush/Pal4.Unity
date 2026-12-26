// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// A list of everything the places are painted with, for packs that tell what each picture shows.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// Every place of the game that has a model of its own; rooms (N…) too.
        static List<string> Places()
        {
            var l = new List<string>(); foreach (string w in Enumerable.Range(1, 20).Select(i => $"M{i:00}").Concat(Enumerable.Range(1, 14).Select(i => $"Q{i:00}"))) { CpkArchive a = GameData.Archive($"PALWorld/{w}.cpk"); if (a == null) continue; lock (a) foreach (string f in a.ListFiles()) { string[] p = f.Replace('/', '\\').Split('\\'); if (p.Length == 2 && p[1].Equals(p[0] + ".bsp", StringComparison.OrdinalIgnoreCase)) l.Add(w + "/" + p[0].ToUpperInvariant()); } } return l;
        }
        /// -materials all, or Q02,M03/1: materials.txt has a line for each picture of each place: place, layer, picture, number of the image, how it is cut out, triangles, area lying flat, sloping and upright, height, colour. images.bin has the images, 80 by 80.
        IEnumerator MaterialsTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; string[] ask = Arg("-materials").Split(','); List<string> all = Places(); File.WriteAllLines(Path.Combine(_dir, "places.txt"), all); var known = new Dictionary<string, int>(); string part = Arg("-part"); int n = 0, of = 1, mine = 0; if (part != null) { string[] q = part.Split('/'); mine = int.Parse(q[0]); of = int.Parse(q[1]); }
            using (var text = new StreamWriter(Path.Combine(_dir, "materials.txt"))) using (var bin = new BinaryWriter(File.Create(Path.Combine(_dir, "images.bin"))))
                foreach (string place in all.Where(m => ask.Contains("all") && !m.Split('/')[1].StartsWith("N") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a, StringComparison.OrdinalIgnoreCase))))
                {
                    if (n++ % of != mine) continue; string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null || s.Error != null) { Note(place + " did not load"); continue; } int lines = 0;
                    foreach (string layer in new[] { "world", "clip", "clipNA", "trans" })
                    {
                        foreach (Transform root in s.transform) if (root.name == layer) foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            Mesh m = r.GetComponent<MeshFilter>()?.sharedMesh; Material mat = r.sharedMaterial; if (m == null || mat == null || !mat.HasProperty("_MainTex") || mat.GetTexture("_MainTex") == null) continue; Vector3[] v = m.vertices; int[] t = m.triangles; double flat = 0, slope = 0, up = 0; for (int i = 0; i + 2 < t.Length; i += 3) { Vector3 c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); float big = c.magnitude, y = Mathf.Abs(c.y) / Mathf.Max(big, 1e-6f); if (y > 0.85f) flat += big / 2; else if (y > 0.35f) slope += big / 2; else up += big / 2; }
                            Texture tex = mat.GetTexture("_MainTex"); Color32[] px = Thumb(tex, 80); ulong h = 1469598103934665603; foreach (Color32 c in px) { h = (h ^ (ulong)(c.r >> 2)) * 1099511628211; h = (h ^ (ulong)(c.g >> 2)) * 1099511628211; h = (h ^ (ulong)(c.b >> 2)) * 1099511628211; } string key = r.name.ToLowerInvariant() + h; if (!known.TryGetValue(key, out int id)) { known[key] = id = known.Count; foreach (Color32 c in px) { bin.Write(c.r); bin.Write(c.g); bin.Write(c.b); bin.Write(c.a); } }
                            double cr = 0, cg = 0, cb = 0, ca = 0; foreach (Color32 c in px) { cr += c.r; cg += c.g; cb += c.b; ca += c.a; } string cut = mat.GetFloat("_ZWrite") < 0.5f ? "blend" : mat.IsKeywordEnabled("_PAL4_CLIP") ? "clip" : "solid"; string F(double x) => x.ToString("0", CultureInfo.InvariantCulture); double k = px.Length;
                            text.WriteLine(string.Join("|", place, layer, r.name, id, h.ToString("x16"), cut, t.Length / 3, F(flat), F(slope), F(up), F(m.bounds.size.y), $"{F(cr / k)} {F(cg / k)} {F(cb / k)} {F(ca / k)}", tex.width + "x" + tex.height, mat.GetVector("_Lit").w > 0.5f ? "lit" : "")); lines++;
                        }
                    }
                    if (Arg("-trees") != null) Trees(s, place);
                    Note($"{place}: {lines} pictures");
                }
            Finish();
        }
        /// With -trees 1: the pictures of the plants that move, and how the first trees of each are built: joined parts with their size, and the part of the picture they use.
        void Trees(SceneView s, string place)
        {
            foreach (PlantFace f in s.GetComponentsInChildren<PlantFace>(true))
            {
                string name = place.Replace('/', '-') + "_" + f.name; Mesh m = f.GetComponent<MeshFilter>().sharedMesh; Texture t = f.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_MainTex"); int w = Mathf.Min(512, t.width), h = Mathf.Min(512, t.height); RenderTexture r = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, r); RenderTexture.active = r; var c = new Texture2D(w, h, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, w, h), 0, 0); File.WriteAllBytes(Path.Combine(_dir, name + ".png"), c.EncodeToPNG()); Destroy(c); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r);
                Vector3[] v = m.vertices; Vector2[] uv = m.uv; int[] tri = m.triangles; var place_ = new Dictionary<Vector3Int, int>(); var id = v.Select(p => { var k = Vector3Int.RoundToInt(p * 4); if (!place_.TryGetValue(k, out int n)) place_[k] = n = place_.Count; return n; }).ToArray(); var up = Enumerable.Range(0, place_.Count).ToArray(); int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } for (int i = 0; i < tri.Length; i += 3) { int a = Top(id[tri[i]]); up[Top(id[tri[i + 1]])] = a; up[Top(id[tri[i + 2]])] = Top(a); }
                using (var o = new StreamWriter(Path.Combine(_dir, name + ".txt"))) { var groups = Enumerable.Range(0, tri.Length / 3).GroupBy(i => Top(id[tri[i * 3]])).ToArray(); o.WriteLine($"{groups.Length} parts, {tri.Length / 3} triangles, picture {t.width}x{t.height}"); foreach (var g in groups.Take(60)) { Vector3 lo = Vector3.one * 1e9f, hi = -lo; Vector2 ul = Vector2.one * 1e9f, uh = -ul; foreach (int i in g) for (int j = 0; j < 3; j++) { int k = tri[i * 3 + j]; lo = Vector3.Min(lo, v[k]); hi = Vector3.Max(hi, v[k]); ul = Vector2.Min(ul, uv[k]); uh = Vector2.Max(uh, uv[k]); } o.WriteLine(FormattableString.Invariant($"{g.Count()} tri, at {(lo.x + hi.x) / 2:0},{lo.y:0},{(lo.z + hi.z) / 2:0} size {hi.x - lo.x:0},{hi.y - lo.y:0},{hi.z - lo.z:0} uv {ul.x:0.00},{ul.y:0.00}-{uh.x:0.00},{uh.y:0.00}")); } }
            }
        }
        static Color32[] Thumb(Texture t, int n) { RenderTexture r = RenderTexture.GetTemporary(n * 2, n * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), h = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, r); Graphics.Blit(r, h); RenderTexture.active = h; var c = new Texture2D(n, n, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, n, n), 0, 0); Color32[] px = c.GetPixels32(); Destroy(c); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); RenderTexture.ReleaseTemporary(h); return px; }
    }
}
