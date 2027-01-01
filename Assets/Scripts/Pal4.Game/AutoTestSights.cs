// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test: pictures of single things in a place, found by the name of their texture, or from given points.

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
        /// (the name ! stands for everything that has no picture at all)
        /// -sights Q03/Q03S [-names tiezeju,qizi] [-look x,y,z,x,y,z;...] [-progress 21900] [-far 260]: looks at whatever wears such a texture from four sides, and from the given points; tells how it is drawn.
        IEnumerator SightsTest()
        {
            foreach (string place in Arg("-sights").Split(','))
            {
                yield return Ready(place, int.Parse(Arg("-progress") ?? "21900")); _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); SceneView s = _g.Scene; string tag = place.Replace("/", ""); { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; } if (_g.Player != null) _g.Player.Visible = false;
                foreach (string v in (Arg("-look") ?? "").Split(';').Where(x => x.Length > 0)) { float[] n = v.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); _g.Rig.Fix(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5])); yield return Wait(8); yield return Shot(tag + "_view"); }
                if (Arg("-rim") != null)
                {
                    /* from the outermost places where one can stand, out over the edge */ int ways = int.Parse(Arg("-rim")); var spots = s.Floor.Pieces().Where(t => Vector3.Cross(t.b - t.a, t.c - t.a).normalized.y is var up && Mathf.Abs(up) > 0.7f).Select(t => (t.a + t.b + t.c) / 3).ToList(); Vector3 mid = _g.Player != null ? _g.Player.transform.position : spots.Aggregate(Vector3.zero, (x, y) => x + y) / Mathf.Max(1, spots.Count); Note($"  middle {mid:0}, {spots.Count} spots");
                    for (int i = 0; i < ways; i++) { Vector3 d = Quaternion.Euler(0, 360f / ways * i, 0) * Vector3.forward; Vector3 at = spots.OrderByDescending(p => { Vector3 q = p - mid; q.y = 0; return Vector3.Dot(q, d) - Vector3.Cross(q, d).magnitude * 1.5f; }).First(); _g.Rig.Fix(at + Vector3.up * 260 - d * 150, at + Vector3.up * 150 + d * 700); yield return Wait(5); Note($"  way {i} from {at:0}"); yield return Shot($"{tag}_rim_{i}"); _g.Rig.Fix(at + Vector3.up * 260, at - Vector3.up * 160 + d * 700); yield return Wait(5); yield return Shot($"{tag}_down_{i}"); }
                }
                if (Arg("-names") == "?") { foreach (string t in s.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_MainTex") && m.mainTexture != null).GroupBy(m => m.mainTexture.name + " " + m.shader.name).Select(x => x.Key).OrderBy(x => x)) Note("  " + t); continue; }
                foreach (string name in (Arg("-names") ?? "").Split(',').Where(x => x.Length > 0))
                {
                    int seen = 0; foreach (Renderer r in s.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] all = r.sharedMaterials; int k = Array.FindIndex(all, m => m != null && m.HasProperty("_MainTex") && (name == "!" ? m.mainTexture == null && r.enabled && r.gameObject.activeInHierarchy : m.mainTexture != null && m.mainTexture.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)); if (k < 0) continue; Material mat = all[k]; Mesh mesh = r is SkinnedMeshRenderer q ? q.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; Bounds box = r.bounds;
                        if (mesh != null && mesh.isReadable && k < mesh.subMeshCount) { Vector3[] vs = mesh.vertices; bool first = true; foreach (int i in mesh.GetIndices(k)) { Vector3 w = r.transform.TransformPoint(vs[i]); if (first) { box = new Bounds(w, Vector3.zero); first = false; } else box.Encapsulate(w); } }
                        Note(FormattableString.Invariant($"  {name}: {r.transform.parent?.name}/{r.name} on {r.enabled && r.gameObject.activeInHierarchy} shader {mat.shader.name} queue {mat.renderQueue} texture {mat.mainTexture?.name ?? "none"} {mat.mainTexture?.width}x{mat.mainTexture?.height} color {(mat.HasProperty("_Color") ? mat.color.ToString() : "-")} normals {mesh?.normals?.Length} colors {mesh?.colors32?.Length} first {(mesh != null && mesh.isReadable && mesh.colors32.Length > 0 ? mesh.colors32[mesh.GetIndices(k)[0]].ToString() : "-")} keys {string.Join(" ", mat.shaderKeywords)} box {box.min:0} {box.max:0}"));
                        if (seen++ >= 3) continue; float far = float.Parse(Arg("-far") ?? "0", CultureInfo.InvariantCulture); if (far <= 0) far = Mathf.Clamp(box.extents.magnitude * 2.6f, 90, 900); for (int a = 0; a < 4; a++) { Vector3 d = Quaternion.Euler(0, a * 90 + 20, 0) * Vector3.forward; _g.Rig.Fix(box.center + d * far + Vector3.up * far * 0.15f, box.center); yield return Wait(4); yield return Shot($"{tag}_{(name == "!" ? "bare" : name)}_{seen}_{a}"); }
                    }
                    if (seen == 0) Note($"  nothing wears {name} in {place}");
                }
            }
            Finish();
        }
    }
}
