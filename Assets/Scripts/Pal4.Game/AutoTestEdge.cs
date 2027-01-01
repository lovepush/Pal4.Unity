// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the edges of hair and fur: what lies behind may not shine through.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        static readonly (string name, float turn, float up, float far, float high)[] EdgeViews = { ("side", 90f, 4f, 50f, -2f), ("rear", 160f, 8f, 60f, -5f), ("left", -60f, 4f, 50f, -2f), ("side far", 90f, 8f, 130f, -6f), ("rear far", 170f, 12f, 130f, -6f), ("front far", 20f, 10f, 130f, -6f) };
        /// Somebody stands and runs before one plain colour, which is nowhere on a body. How much of it is seen through the hair? The painted hair of the original is measured in the same way.
        IEnumerator Edges(Actor a, Vector3 at, Quaternion front)
        {
            AfterBodies(); Camera eye = _g.Rig.Camera; /* on a layer of its own: nothing else is drawn */ const int Alone = 30; Vector3 player = _g.Player.transform.position; int mask = eye.cullingMask, layer = a.gameObject.layer; void Layer(int to) { foreach (Transform t in a.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = to; }
            CameraClearFlags flags = eye.clearFlags; Color ground = eye.backgroundColor; bool fog = RenderSettings.fog; RenderSettings.fog = false; SceneClouds air = SceneView.Live != null ? SceneView.Live.Clouds : null; if (air != null) air.enabled = false; /* gusts would push the hair differently each time */ var gusts = SceneView.Live != null ? SceneView.Live.Wind : null; bool blew = gusts != null && gusts.enabled; if (blew) gusts.enabled = false; string id = a.Model.Id; int bone = a.Strands.Model.Growth.Head?.Bone ?? 0; Vector3 way = front * Vector3.forward, home = at + Vector3.up * 700; Time.captureDeltaTime = 1 / 60f; int count = EdgeViews.Length; const int Tile = 400; float unit = Mathf.Clamp(a.Height / 72, 0.5f, 3);
            foreach (var (clip, speed, what) in new[] { ("C01", 0f, "stands"), ("C03", Actor.RunSpeed, "runs") })
            {
                if (a.Model.Clip(clip) == null) continue; var sheet = new Texture2D(Tile * count, Tile * 2, TextureFormat.RGB24, false); Color32[][] bare = new Color32[count][], clear = new Color32[count][]; Blur lens = Options.Lens;
                /* the colour alone behind the bald body, then behind the strands without the lens: that is their outline (they have to hang as they do afterwards, so there is a picture before a bright sky first, while they come to rest). Then with it, and the painted hair in the same way */ foreach (int pass in new[] { 0, 2, 5, 1, 6, 3, 4 })
                {
                    Options.Lens = pass is 5 or 6 ? Blur.Off : lens; bool strands = pass is 1 or 2, pale = pass is 2 or 4; if (pass == 6) { Options.Hair = false; Visuals.Instance.Changed(false); yield return Wait(4); } if (a.Strands != null) a.Strands.Renderer.forceRenderingOff = pass == 0; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = pale ? new Color(0.72f, 0.82f, 0.95f) : new Color(0, 1, 0); a.Place(home, a.Yaw); a.Play(clip, -1, 0, true);
                    for (int f = 0; f < 40 + count * 22; f++)
                    {
                        a.transform.position += way * (speed / 60); /* the lens keeps the player sharp */ _g.Player.transform.position = a.transform.position; int k = Mathf.Max(0, (f - 40) / 22); var (name, turn, up, far, high) = EdgeViews[k]; Vector3 look = a.Bone(bone).position + Vector3.up * (high * unit); _g.Rig.Fix(look + front * Quaternion.Euler(-up, turn, 0) * Vector3.forward * far, look); eye.clearFlags = CameraClearFlags.SolidColor; eye.cullingMask = 1 << Alone; Layer(Alone); yield return null; if (f < 40 || (f - 40) % 22 != 21) continue; Color32[] c = Points(); int w = _rt.width, h = _rt.height;
                        if (pale) { int side = Mathf.Min(h, (int)(h * (far > 100 ? 0.36f : 0.8f))), x0 = (w - side) / 2, y0 = (h - side) / 2; var t = new Color32[Tile * Tile]; for (int y = 0; y < Tile; y++) for (int x = 0; x < Tile; x++) t[y * Tile + x] = c[(y0 + y * side / Tile) * w + x0 + x * side / Tile]; sheet.SetPixels32(k * Tile, strands ? Tile : 0, Tile, Tile, t); continue; }
                        if (pass == 0) { bare[k] = c; continue; } if (pass is 5 or 6) { clear[k] = c; continue; } float dots = h / (2 * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * far); float leak = Through(bare[k], clear[k], c, w, h, Mathf.Max(2, Mathf.RoundToInt(dots * unit * 0.3f))); Note($"{id} edge {what} {name} {(strands ? "strands" : "painted")}: {(leak < 0 ? "too little hair before the colour" : $"{leak:0.0}% shines through")}; {(Visuals.Instance.Focus.On ? $"sharp from {Visuals.Instance.Focus.SharpFrom:0} to {Visuals.Instance.Focus.SharpTo:0}, player {-eye.worldToCameraMatrix.MultiplyPoint3x4(Focus.Middle(_g.Player)).z:0}, body {-eye.worldToCameraMatrix.MultiplyPoint3x4(a.Bone(bone).position).z:0}" : "no lens")}"); if (strands && leak >= 0) _leak.Add(leak); if (Arg("-map") != null) { const int S = 700; var t = new Texture2D(S * 3, S, TextureFormat.RGB24, false); var p = new Color32[S * 3 * S]; float full = 1; for (int i = 0; i < 2000; i++) full = Mathf.Max(full, c[i].g - Mathf.Max(c[i].r, c[i].b)); for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { int i = (h / 2 - S / 2 + y) * w + w / 2 - S / 2 + x; Color32 q = c[i], z = bare[k][i]; p[y * S * 3 + x] = q; p[y * S * 3 + S + x] = clear[k][i]; float v = Mathf.Clamp01((q.g - Mathf.Max(q.r, q.b)) / full), o = Mathf.Clamp01((z.g - Mathf.Max(z.r, z.b)) / full); byte l = (byte)(v * 255); /* what is counted: dark where it is covered, red where it is not */ p[y * S * 3 + S * 2 + x] = _counted[i] ? new Color32((byte)Mathf.Min(255, 60 + l), 0, 0, 255) : o < 0.6f ? new Color32(0, 0, 90, 255) : new Color32(l, l, l, 255); } t.SetPixels32(p); System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"{id}_{what}_{name.Replace((char)32, (char)45)}_{(strands ? "strands" : "painted")}_map.png"), t.EncodeToPNG()); Destroy(t); }
                    }
                    if (a.Strands != null) a.Strands.Renderer.forceRenderingOff = false;
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dir, $"{id}_edge_{what}.jpg"), sheet.EncodeToJPG(93)); Destroy(sheet); Options.Hair = true; Visuals.Instance.Changed(false); float end = Time.realtimeSinceStartup + 15; while (Time.realtimeSinceStartup < end && (a.Strands == null || !a.Strands.Drawn)) yield return null;
            }
            eye.clearFlags = flags; eye.backgroundColor = ground; RenderSettings.fog = fog; if (air != null) air.enabled = true; if (blew) gusts.enabled = true; eye.cullingMask = mask; Layer(layer); _g.Player.transform.position = player; Time.captureDeltaTime = 0; a.Stop(); a.Place(at, a.Yaw); float all = 0; foreach (float x in _leak) all += x / _leak.Count; /* short hair never swings the same way twice, a few parts in a hundred are that; hair which the lens takes for the background: 20 to 45 */ Expect(all > 0 && all < 10, $"{id} nothing shines through its hair: {all:0.00}%"); _leak.Clear();
        }
        readonly List<float> _leak = new List<float>(); static bool[] _counted;
        /// Where nothing but hair hides the colour behind: how much of it is left well inside the outline (the outline runs where, over some points, half of it is seen).
        static float Through(Color32[] bare, Color32[] clear, Color32[] with, int w, int h, int reach)
        {
            float full = 1; for (int i = 0; i < 2000; i++) full = Mathf.Max(full, with[i].g - Mathf.Max(with[i].r, with[i].b)); float Of(Color32 c) => Mathf.Clamp01((c.g - Mathf.Max(c.r, c.b)) / full); float[] b = new float[w * h], seen = new float[w * h]; System.Threading.Tasks.Parallel.For(0, w * h, i => { float open = Of(bare[i]); b[i] = open < 0.6f ? -1 : Mathf.Min(1, Of(clear[i]) / open); if (b[i] > 0.96f) b[i] = 1; seen[i] = open < 0.6f ? 0 : Mathf.Min(1, Of(with[i]) / open); });
            /* sums over boxes, of the points that count */ var sum = new double[(w + 1) * (h + 1)]; var n = new int[(w + 1) * (h + 1)]; for (int y = 0; y < h; y++) { double s = 0; int m = 0; for (int x = 0; x < w; x++) { float v = b[y * w + x]; if (v >= 0) { s += v; m++; } sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + s; n[(y + 1) * (w + 1) + x + 1] = n[y * (w + 1) + x + 1] + m; } }
            float Mean(int x, int y, int r) { int x0 = Mathf.Max(0, x - r), x1 = Mathf.Min(w, x + r + 1), y0 = Mathf.Max(0, y - r), y1 = Mathf.Min(h, y + r + 1); int A = y1 * (w + 1) + x1, B = y0 * (w + 1) + x1, C = y1 * (w + 1) + x0, D = y0 * (w + 1) + x0, m = n[A] - n[B] - n[C] + n[D]; return m == 0 ? 1 : (float)((sum[A] - sum[B] - sum[C] + sum[D]) / m); }
            double leak = 0; int area = 0; _counted = new bool[w * h]; for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; if (b[i] < 0) continue; if (Mean(x, y, reach) >= 0.3f) continue; area++; leak += seen[i]; _counted[i] = true; } return area < 60 ? -1 : (float)(100 * leak / area);
        }
    }
}
