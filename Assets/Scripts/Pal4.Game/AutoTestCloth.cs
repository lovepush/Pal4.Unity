// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the clothes of the party.

using System.Collections;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// The clothes of one body: what is made for them (as pictures, and how long it takes), how they look from near and far, that they keep their colours, and that nothing in them flickers when the camera goes by.
        IEnumerator Clothes(Actor a, Vector3 at, Quaternion front)
        {
            string id = a.Model.Id; var seen = new HashSet<string>(); float took = 0; Visuals see = Visuals.Instance; void Set(bool on) { Options.Attire = on; see.Changed(false); } IEnumerator Ready2() { float end = Time.realtimeSinceStartup + 20; yield return Wait(3); while (Time.realtimeSinceStartup < end && AttireLook.Busy) yield return null; yield return Wait(4); }
            foreach (RwMesh g in a.Model.Clump.Geometries) foreach (var p in g.Parts)
            {
                string name = p.Key.Texture; if (AttireLook.Rule(name) == null || !seen.Add(name)) continue; Image from = AttireLook.Picture(id, name); float t0 = Time.realtimeSinceStartup; Image o = Fabrics.Relief(from, Fabrics.Corners(a.Model.Clump, name), true); took += Time.realtimeSinceStartup - t0; int w = o.Width; var c = new Color32[w * 2 * o.Height]; float steep = 0; int full = 0;
                for (int i = 0; i < w * o.Height; i++) { byte r = o.Rgba[i * 4], u = o.Rgba[i * 4 + 1]; int d = i / w * w * 2 + i % w; c[d] = new Color32(r, u, 255, 255); c[d + w] = new Color32(o.Rgba[i * 4 + 2], o.Rgba[i * 4 + 3], 0, 255); float x = (r - 127.5f) / 85, y = (u - 127.5f) / 85; steep += Mathf.Sqrt(x * x + y * y); if (r < 3 || r > 252 || u < 3 || u > 252) full++; } var t = new Texture2D(w * 2, o.Height, TextureFormat.RGB24, false); t.SetPixels32(c); File.WriteAllBytes(Path.Combine(_dir, $"relief_{name}.png"), t.EncodeToPNG()); Destroy(t); Note($"{id} {name}: slope {steep / (w * o.Height):0.000}, too steep {100f * full / (w * o.Height):0.0}%");
            }
            Note($"{id}: {seen.Count} pictures of clothes, made in {took * 1000:0} ms, handed over in {AttireLook.Longest:0.0} ms at most"); Expect(seen.Count > 0, id + " wears something"); Set(true); yield return Ready2(); int fine = 0; foreach (Renderer r in a.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) if (m != null && (m.IsKeywordEnabled("_PAL4_FABRIC") || m.IsKeywordEnabled("_PAL4_HERO") && m.GetVector("_Fabric").x > 0)) fine++; Expect(fine >= seen.Count, $"{id}: {fine} materials show them");
            foreach (var (name, turn, up, far, high) in new[] { ("chest", 10f, 0f, 48f, 0.66f), ("waist", -20f, 6f, 52f, 0.45f), ("near", 14f, 0f, 20f, 0.64f), ("front", 0f, 4f, 130f, 0.55f), ("rear", 165f, 6f, 62f, 0.55f), ("side", 80f, 4f, 60f, 0.5f), ("street", 30f, 16f, 260f, 0.5f), ("far", 30f, 25f, 420f, 0.5f) })
            {
                Vector3 look = at + Vector3.up * (a.Height * high), off = front * Quaternion.Euler(-up, turn, 0) * Vector3.forward * far, side = Vector3.Cross(Vector3.up, off).normalized * (0.0005f * far / 3); _g.Rig.Fix(look + off, look); Set(true); yield return Ready2(); yield return Shot($"{id}_{name}_cloth"); if (name == "near" || name == "side") continue;
                /* plain, and with the clothes, each also from a third of a point to the side */ float scale = Time.timeScale; Time.timeScale = 0; var c = new Color32[4][]; for (int k = 0; k < 4; k++) { if (k % 2 == 0) { Set(k == 2); yield return Ready2(); } Vector3 move = k % 2 == 0 ? Vector3.zero : side; _g.Rig.Fix(look + off + move, look + move); yield return Wait(4); c[k] = Points(); } Time.timeScale = scale;
                Vector3 was = Vector3.zero, get = Vector3.zero; int n = 0, burnt = 0; double f0 = 0, f1 = 0, e0 = 0, e1 = 0; float L(Color32 q) => q.r * 0.3f + q.g * 0.59f + q.b * 0.11f; for (int i = 1; i < c[0].Length; i++) { Color32 p = c[0][i], q = c[2][i]; if (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) < 5) continue; n++; was += new Vector3(p.r, p.g, p.b); get += new Vector3(q.r, q.g, q.b); if (q.g > 250 && p.g <= 250) burnt++; f0 += Mathf.Abs(L(p) - L(c[1][i])); f1 += Mathf.Abs(L(q) - L(c[3][i])); e0 += Mathf.Abs(L(p) - L(c[0][i - 1])); e1 += Mathf.Abs(L(q) - L(c[2][i - 1])); }
                if (n == 0) { Note($"{id} {name}: out of sight here"); continue; } float all = n; was /= all; get /= all; Note($"{id} {name}: {n} points, {was.x:0} {was.y:0} {was.z:0} -> {get.x:0} {get.y:0} {get.z:0}, burnt {100 * burnt / all:0.0}%, fine {e0 / all:0.0} -> {e1 / all:0.0}, flicker {f0 / all:0.0} -> {f1 / all:0.0}"); Expect(n > 100 && Mathf.Abs(L(new Color32((byte)was.x, (byte)was.y, (byte)was.z, 255)) - L(new Color32((byte)get.x, (byte)get.y, (byte)get.z, 255))) < 16, $"{id} {name} keeps its colours");
            }
        }
    }
}
