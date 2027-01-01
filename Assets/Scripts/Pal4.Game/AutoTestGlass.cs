// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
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
        sealed class Pane { public MeshRenderer R; public Material M; public Cover Kind; public Vector3 At, Way; public float Far; }
        /* the grounds of battles have archives of their own */ static readonly string[] Grounds = "M01 M02A M02C M03A M03B M03C M04 M05 M06 M07A M07B M07C M07D M08 M09A M09B M09C M10A M10C M11 M12 M13A M13B M14 M15A M15B M15C M16 M17A M17B M17C M17D M18 M19A M19B M19C M20A M20B Q02".Split((char)32);
        /// -glass M19/2, CombatWorld/M19A or all [-part 0/3] [-tell 1] [-shots 1]: nothing solid may be seen through. Each surface has to be drawn as it uses its picture; and behind each one with a soft picture a bright sheet is held that is drawn last: where the surface is solid nothing of it may be seen. With -shots each of them is photographed from the front, drawn as now and as it was when the whole picture decided.
        IEnumerator GlassTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; string[] ask = Arg("-glass").Split((char)44); string[] part = (Arg("-part") ?? "0/1").Split((char)47); int mine = int.Parse(part[0]), of = int.Parse(part[1]), n = 0, places = 0, all = 0, held = 0; bool proven = false, tell = Arg("-tell") != null; var kinds = new int[6];
            foreach (string place in Places().Concat(Grounds.Select(x => "CombatWorld/" + x)).Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a + "/", StringComparison.OrdinalIgnoreCase))))
            {
                if (n++ % of != mine) continue; string[] p = place.Split((char)47); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; bool fight = p[0] == "CombatWorld"; SceneView stage = null; if (!fight || SceneView.Live == null) { Go(fight ? "Q01" : p[0], fight ? "Q01" : p[1]); while (_g.Loading) yield return null; } _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); if (fight) { stage = new GameObject("stage").AddComponent<SceneView>(); yield return stage.Load(place, p[1], p[1], _g.State); } SceneView s = fight ? stage : SceneView.Live; if (s == null || s.Error != null) { Debug.LogError("wrong: " + place + " did not load"); if (stage != null) Destroy(stage.gameObject); continue; } { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; }
                places++; var maps = new Dictionary<Texture, (AlphaMap map, int kind)>(); var wrong = new List<string>(); var look = new List<Pane>();
                foreach (string layer in new[] { "world", "clip", "clipNA", "trans", "objects" }) foreach (Transform root in s.transform) if (root.name == layer) foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material m = r.sharedMaterial; Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || mesh == null || !mesh.isReadable || m.shader.name != "Pal4/Scene" && m.shader.name != "Pal4/Wind" || m.mainTexture == null || m.GetFloat("_DstBlend") == 1 || m.GetColor("_Color").a < 0.99f || r.GetComponent<WaterFace>() != null || r.GetComponent<FlowFace>() != null || r.GetComponent<CrownFace>() != null || r.GetComponentInParent<EffectView>(true) != null || r.forceRenderingOff || r.GetComponentsInParent<UvAnimator>(true).Any(u => u.Drives(m)) || mesh.colors32.Any(c => c.a < 250)) continue;
                    if (!maps.TryGetValue(m.mainTexture, out var map)) maps[m.mainTexture] = map = MapOf(m.mainTexture); if (map.kind == 0) continue; Vector3[] v = mesh.vertices; Vector2[] uv = mesh.uv; int[] t = mesh.triangles; if (uv.Length != v.Length || t.Length == 0) continue; var sums = new float[4]; float most = 0; int big = 0;
                    for (int i = 0; i + 2 < t.Length; i += 3) { int a = t[i], b = t[i + 1], c = t[i + 2]; var one = new float[4]; map.map.Add(one, Vector3.Cross(v[b] - v[a], v[c] - v[a]).magnitude / 2, uv[a].x, uv[a].y, uv[b].x, uv[b].y, uv[c].x, uv[c].y); for (int k = 0; k < 4; k++) sums[k] += one[k]; if (one[3] > most) { most = one[3]; big = i; } }
                    float seen = sums[1] + sums[2] + sums[3]; if (seen <= 0) continue; float solid = sums[3] / seen, half = sums[2] / seen; Cover kind = AlphaMap.Of(sums); bool stands = Render.Solid(m), deep = m.GetFloat("_ZWrite") > 0.5f, soft = map.kind == 2; all++; if (soft) kinds[(int)kind]++;
                    string how = FormattableString.Invariant($"{layer}/{r.name}: solid {solid:0.000}, half {half:0.000}, nothing {sums[0] / (seen + sums[0]):0.000}, {kind}, queue {m.renderQueue}, depth {m.GetFloat("_ZWrite")}, sides {m.GetFloat("_Cull")}"); if (tell && soft) Note("  " + how);
                    if (solid > 0.985f && !stands || solid + half > 0.8f && !deep || solid + half < 0.45f && deep && soft) wrong.Add(how); if (!soft || solid < 0.3f && Arg("-shots") == null || !deep || !r.gameObject.activeInHierarchy || !r.enabled) continue;
                    Transform q = r.transform; Vector3 A = q.TransformPoint(v[t[big]]), B = q.TransformPoint(v[t[big + 1]]), C = q.TransformPoint(v[t[big + 2]]), up = Vector3.Cross(B - A, C - A); look.Add(new Pane { R = r, M = m, Kind = kind, At = (A + B + C) / 3, Way = up.normalized, Far = Mathf.Clamp(Mathf.Sqrt(up.magnitude) * 1.4f, 60, 1200) });
                }
                Material Before(Material m) { var o = new Material(m) { renderQueue = 3000 }; o.SetFloat("_ZWrite", 0); o.SetFloat("_SrcBlend", 5); o.SetFloat("_DstBlend", 10); o.SetFloat("_Cutoff", 0.01f); o.SetFloat("_Cull", 0); o.EnableKeyword("_PAL4_CLIP"); foreach (string pass in new[] { "Pal4Soft", "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors" }) o.SetShaderPassEnabled(pass, false); return o; }
                if (Arg("-shots") != null) { Hidden(true); if (_g.Player != null) _g.Player.Visible = false; int k = 0; foreach (Pane x in look) { Vector3 side = Vector3.Cross(Vector3.up, x.Way); if (side.sqrMagnitude < 0.01f) side = Vector3.right; Vector3 from = (x.Way + side.normalized * 0.45f + Vector3.up * 0.25f).normalized; _g.Rig.Fix(x.At + from * Mathf.Clamp(x.Far * 1.6f, 110, 700), x.At + Vector3.up * 0.01f); string name = $"{place.Replace((char)47, (char)95)}_{k++}_{x.R.name}_{x.Kind}"; Material old = Before(x.M); x.R.sharedMaterial = old; yield return Wait(4); yield return Shot(name + "_a"); x.R.sharedMaterial = x.M; yield return Wait(4); yield return Shot(name + "_b"); Destroy(old); } Hidden(false); }
                if (look.Count > 0)
                {
                    /* only the thing and the sheet are there */ var off = new List<Renderer>(); foreach (Renderer x in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (!x.forceRenderingOff) { x.forceRenderingOff = true; off.Add(x); } GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Quad); Material paint = Render.Material(null, null, 0xffffffff, Render.Kind.Object, SceneLook.Default); paint.SetFloat("_Cull", 0); sheet.GetComponent<Renderer>().sharedMaterial = paint; float worst = 0; Camera cam = _g.Rig.Camera;
                    void When(bool late) { paint.renderQueue = late ? 3001 : 2000; paint.SetFloat("_ZWrite", late ? 0 : 1); }
                    Color32[] Snap(Color x) { paint.SetColor("_Color", x); Texture2D pic = _g.Rig.Snapshot(240, 136); Color32[] px = pic.GetPixels32(); Destroy(pic); return px; }
                    /* how much of the sheet reaches the eye: what changes with its colour */ float[] Seen() { Color32[] a = Snap(new Color(0.6f, 0.15f, 0.15f)), d = Snap(new Color(0.15f, 0.6f, 0.15f)); var o = new float[a.Length]; for (int k = 0; k < o.Length; k++) o[k] = Mathf.Abs(a[k].r - d[k].r) + Mathf.Abs(a[k].g - d[k].g); return o; }
                    /* soft borders lie over one another in a meadow and hide as much as something solid: they are left out */ float Shown(MeshRenderer r, out int covered) { Material own = r.sharedMaterial; bool border = own.GetShaderPassEnabled("Pal4Soft"); own.SetShaderPassEnabled("Pal4Soft", false); When(false); r.forceRenderingOff = true; float[] bare = Seen(); r.forceRenderingOff = false; float[] first = Seen(); When(true); float[] last = Seen(); r.forceRenderingOff = true; own.SetShaderPassEnabled("Pal4Soft", border); covered = 0; int shines = 0; for (int k = 0; k < bare.Length; k++) { if (bare[k] < 30 || first[k] > bare[k] * 0.3f) continue; covered++; if (last[k] > bare[k] * 0.45f) shines++; } return covered == 0 ? 0 : (float)shines / covered; }
                    foreach (Pane x in look)
                    {
                        _g.Rig.Fix(x.At + x.Way * x.Far, x.At + Vector3.up * 0.01f); yield return Wait(2); Vector3 eye = cam.transform.position, to = cam.transform.forward; Bounds b = x.R.bounds; float deep = 0; for (int k = 0; k < 8; k++) deep = Mathf.Max(deep, Vector3.Dot(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1)) - eye, to)); deep = Mathf.Min(deep + 20, cam.farClipPlane * 0.8f); sheet.transform.SetPositionAndRotation(eye + to * deep, Quaternion.LookRotation(to)); sheet.transform.localScale = Vector3.one * (deep * 6);
                        string name = $"{x.R.transform.parent.name}/{x.R.name}"; float share = Shown(x.R, out int there); if (there < 60) { if (tell) Note($"  {name} cannot be seen from {eye:0}"); continue; } held++; worst = Mathf.Max(worst, share); if (tell) Note($"  {name}: {there} points, {share:P1} drawn over"); if (share > 0.02f) wrong.Add($"{name}: what lies behind it is drawn over {share:P1} of it, {x.Kind}");
                        if (proven || x.Kind != Cover.Solid) continue; proven = true; Material old = Before(x.M); x.R.sharedMaterial = old; float then = Shown(x.R, out _); x.R.sharedMaterial = x.M; Destroy(old); Expect(then > 0.9f, $"the test finds the old fault: drawn as before, {then:P0} of {name} is covered by what lies behind it");
                    }
                    Destroy(sheet); Destroy(paint); foreach (Renderer x in off) if (x != null) x.forceRenderingOff = false; _g.Rig.Follow(); if (tell) Note($"  {place}: at most {worst:P2} is drawn over");
                }
                foreach (string w in wrong) Debug.LogError($"wrong: {place} {w}"); Note($"{place}: {maps.Count} pictures, {look.Count} surfaces with a soft one, {wrong.Count} wrong"); if (stage != null) { Destroy(stage.gameObject); yield return null; }
            }
            Note($"{places} places, {all} surfaces with a picture that is not solid everywhere, {held} held before the sheet; " + string.Join(", ", Enumerable.Range(0, 6).Select(i => $"{(Cover)i} {kinds[i]}"))); Expect(places > 0 && all > 0, "something was looked at"); Finish();
        }
        static (AlphaMap, int) MapOf(Texture t)
        {
            int w = Mathf.Min(512, t.width), h = Mathf.Min(512, t.height); RenderTexture r = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, r); RenderTexture.active = r; var c = new Texture2D(w, h, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, w, h), 0, 0); byte[] b = c.GetRawTextureData(); Destroy(c); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); return (new AlphaMap(b, w, h), Pal4.Core.Image.AlphaKind(b));
        }
    }
}
