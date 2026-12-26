// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the ground, the walls and the trees of a place look like, for those who put something on them. The main thread only copies; everything else is done on other threads.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    sealed class SceneGround
    {
        public sealed class Picture { public Color32[] Px; public int W, H; public Color32 At(Vector2 uv) => Px[Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1) * H), 0, H - 1) * W + Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1) * W), 0, W - 1)]; }
        public sealed class Piece { public string Name; public Vector3[] V; public Vector2[] Uv, Uv2; public Color32[] C; public int[] T; public Picture Skin, Lamp; public Vector4 Look; public bool Lit => Lamp != null && Lamp.Px != null && Uv2.Length == V.Length; }
        public readonly List<Piece> Pieces = new List<Piece>(); public readonly List<Vector3> Things = new List<Vector3>(); public Collision Solid, Floor; public readonly Collision Water = new Collision(200); public int Seed = 17; readonly Dictionary<Texture, Picture> _skins = new Dictionary<Texture, Picture>(), _lamps = new Dictionary<Texture, Picture>();

        internal static IEnumerator Copy(Texture t, int most, Picture to)
        {
            int w = Mathf.Min(most, t.width), h = Mathf.Min(most, t.height); to.W = w; to.H = h; RenderTexture r = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, r); RenderTexture.active = was;
            if (SystemInfo.supportsAsyncGPUReadback) { bool done = false; AsyncGPUReadback.Request(r, 0, TextureFormat.RGBA32, q => { if (!q.hasError) to.Px = q.GetData<Color32>().ToArray(); done = true; RenderTexture.ReleaseTemporary(r); }); while (!done) yield return null; }
            else { RenderTexture.active = r; var c = new Texture2D(w, h, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, w, h), 0, 0); to.Px = c.GetPixels32(); UnityEngine.Object.Destroy(c); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); }
        }
        /// While a place loads nobody plays: the copies are waited for at once instead of some pictures later.
        internal static void Hurry(SceneView s, List<IEnumerator> copies) { if (!s.Done && copies.Count > 0 && SystemInfo.supportsAsyncGPUReadback) AsyncGPUReadback.WaitAllRequests(); }
        /// Copies the meshes and pictures that somebody wants, a little in every frame.
        public IEnumerator Read(SceneView s, Func<string, bool> want)
        {
            Solid = s.Solid; Floor = s.Floor; foreach (char c in (s.Place).ToLowerInvariant()) Seed = Seed * 31 + c; float slice = Time.realtimeSinceStartup; var copies = new List<IEnumerator>(); Picture Of(Dictionary<Texture, Picture> all, Texture t, int most) { if (t == null) return null; if (!all.TryGetValue(t, out Picture p)) { all[t] = p = new Picture(); IEnumerator c = Copy(t, most, p); c.MoveNext(); copies.Add(c); } return p; }
            foreach (string layer in new[] { "world", "clip", "clipNA", "trans" })
            {
                Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!want(r.name) || r.GetComponent<WaterFace>() != null || r.GetComponent<CrownFace>() != null) continue; Material m = r.sharedMaterial; Mesh mesh = SceneTrees.Plain(r.GetComponent<MeshFilter>()); if (m == null || mesh == null || !m.HasProperty("_LightTex")) continue; Texture skin = m.GetTexture("_MainTex"), lamp = m.GetVector("_Lit").w > 0.5f ? m.GetTexture("_LightTex") : null; if (skin == null) continue; Vector3[] v = mesh.vertices; if (mesh.uv.Length < v.Length) continue;
                    Pieces.Add(new Piece { Name = r.name, V = v, Uv = mesh.uv, Uv2 = mesh.uv2, C = mesh.colors32, T = mesh.triangles, Skin = Of(_skins, skin, 128), Lamp = Of(_lamps, lamp, 512), Look = m.GetVector("_Saturation") }); if (Time.realtimeSinceStartup - slice > (s.Done ? 0.006f : s.Slice)) { yield return null; slice = Time.realtimeSinceStartup; }
                }
            }
            Hurry(s, copies); foreach (IEnumerator c in copies) while (c.MoveNext()) yield return null; Pieces.RemoveAll(p => p.Skin.Px == null);
            foreach (SceneObjectView v in s.Objects) { if (v.Object == null || v.Data.Type == 8) continue; Bounds b = default; bool any = false; foreach (Renderer r in v.Object.GetComponentsInChildren<Renderer>(true)) if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } if (any && Mathf.Max(b.size.x, b.size.z) < 260) Things.Add(new Vector3(b.center.x, b.center.z, Mathf.Max(b.extents.x, b.extents.z) * 0.8f + 4)); }
            foreach (WaterFace w in s.Waters) { Mesh m = w.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 to = w.transform.localToWorldMatrix; for (int i = 0; i + 2 < t.Length; i += 3) Water.Add(to.MultiplyPoint3x4(v[t[i]]), to.MultiplyPoint3x4(v[t[i + 1]]), to.MultiplyPoint3x4(v[t[i + 2]])); }
        }

        // ---- on other threads
        const float Step = 100, Cell = 64; readonly HashSet<long> _walk = new HashSet<long>(Mixed.One); readonly Dictionary<(int, int), List<Vector3>> _near = new Dictionary<(int, int), List<Vector3>>(); readonly Dictionary<long, List<(int piece, int at)>> _grid = new Dictionary<long, List<(int, int)>>(Mixed.One);
        /// A tree: where it stands, how high and how wide it is.
        public struct Tree { public Vector3 Foot; public float High, Wide; } public readonly List<Tree> Trees = new List<Tree>(); struct Shade { public float Area, Low, High, R, G, B, Needles; } readonly Dictionary<long, Shade> _crowns = new Dictionary<long, Shade>(Mixed.One); const float Crown = 40;
        /// Sorts what has been read: where people walk, which ground lies where, and where the trees stand.
        public void Sort(Func<string, bool> ground, Func<string, bool> trees, Func<string, bool> needles)
        {
            foreach (Vector3 t in Things) for (int x = Mathf.FloorToInt((t.x - t.z) / 100); x <= Mathf.FloorToInt((t.x + t.z) / 100); x++) for (int z = Mathf.FloorToInt((t.y - t.z) / 100); z <= Mathf.FloorToInt((t.y + t.z) / 100); z++) { if (!_near.TryGetValue((x, z), out var l)) _near[(x, z)] = l = new List<Vector3>(); l.Add(t); }
            foreach (var (a, b, c) in Floor.Pieces()) { Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)); if ((hi.x - lo.x) * (hi.z - lo.z) > 4e8f) continue; for (int x = Mathf.FloorToInt(lo.x / Step) - 5; x <= Mathf.FloorToInt(hi.x / Step) + 5; x++) for (int z = Mathf.FloorToInt(lo.z / Step) - 5; z <= Mathf.FloorToInt(hi.z / Step) + 5; z++) _walk.Add(Mixed.Of(x, z)); }
            for (int k = 0; k < Pieces.Count; k++)
            {
                Piece p = Pieces[k]; if (trees(p.Name)) { Look(p, needles(p.Name)); continue; } if (!ground(p.Name)) continue;
                for (int i = 0; i + 2 < p.T.Length; i += 3) { Vector3 a = p.V[p.T[i]], b = p.V[p.T[i + 1]], c = p.V[p.T[i + 2]], n = Vector3.Cross(b - a, c - a); if (n.y < 0.5f * n.magnitude) continue; Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)); int x0 = Mathf.FloorToInt(lo.x / Cell), x1 = Mathf.FloorToInt(hi.x / Cell), z0 = Mathf.FloorToInt(lo.z / Cell), z1 = Mathf.FloorToInt(hi.z / Cell); if ((long)(x1 - x0) * (z1 - z0) > 40000) continue; for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!Walked(new Vector3((x + 0.5f) * Cell, 0, (z + 0.5f) * Cell))) continue; if (!_grid.TryGetValue(Mixed.Of(x, z), out var l)) _grid[Mixed.Of(x, z)] = l = new List<(int, int)>(); l.Add((k, i)); } }
            }
        }
        /// Finds the single trees of a mesh, and where leaves hang.
        void Look(Piece p, bool needles)
        {
            var place = new Dictionary<(int, int, int), int>(); var id = new int[p.V.Length]; for (int i = 0; i < id.Length; i++) { Vector3 v = p.V[i]; var k = (Mathf.RoundToInt(v.x * 4), Mathf.RoundToInt(v.y * 4), Mathf.RoundToInt(v.z * 4)); if (!place.TryGetValue(k, out id[i])) place[k] = id[i] = place.Count; } int n = place.Count; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            for (int i = 0; i + 2 < p.T.Length; i += 3)
            {
                int a = Top(id[p.T[i]]); up[Top(id[p.T[i + 1]])] = a; up[Top(id[p.T[i + 2]])] = Top(a); Vector3 A = p.V[p.T[i]], B = p.V[p.T[i + 1]], C = p.V[p.T[i + 2]]; float area = Vector3.Cross(B - A, C - A).magnitude / 2; if (area < 1) continue; Vector2 ua = p.Uv[p.T[i]], ub = p.Uv[p.T[i + 1]], uc = p.Uv[p.T[i + 2]]; int parts = Mathf.Clamp((int)(area / 1200), 1, 16);
                for (int k = 0; k < parts; k++) { float x = Mathf.Repeat(k * 0.7549f + 0.31f, 1), y = Mathf.Repeat(k * 0.5698f + 0.27f, 1); if (x + y > 1) { x = 1 - x; y = 1 - y; } Color32 c = p.Skin.At(ua + (ub - ua) * x + (uc - ua) * y); if (c.a < 100) continue; Vector3 q = A + (B - A) * x + (C - A) * y; long key = Mixed.Of(Mathf.FloorToInt(q.x / Crown), Mathf.FloorToInt(q.z / Crown)); float w = area / parts; if (!_crowns.TryGetValue(key, out Shade s)) s = new Shade { Low = float.MaxValue, High = float.MinValue }; s.Area += w; s.Low = Mathf.Min(s.Low, q.y); s.High = Mathf.Max(s.High, q.y); s.R += c.r * w; s.G += c.g * w; s.B += c.b * w; if (needles) s.Needles += w; _crowns[key] = s; }
            }
            var low = new Vector3[n]; var high = new Vector3[n]; for (int i = 0; i < n; i++) { low[i] = Vector3.one * float.MaxValue; high[i] = -low[i]; } for (int i = 0; i < id.Length; i++) { int a = Top(id[i]); low[a] = Vector3.Min(low[a], p.V[i]); high[a] = Vector3.Max(high[a], p.V[i]); } var foot = new Vector4[n]; for (int i = 0; i < id.Length; i++) { int a = Top(id[i]); if (p.V[i].y < low[a].y + Mathf.Min(12, (high[a].y - low[a].y) * 0.12f)) foot[a] += new Vector4(p.V[i].x, p.V[i].z, 0, 1); }
            for (int a = 0; a < n; a++) if (up[a] == a && foot[a].w > 0 && high[a].y - low[a].y > 55) Trees.Add(new Tree { Foot = new Vector3(foot[a].x / foot[a].w, low[a].y, foot[a].y / foot[a].w), High = high[a].y - low[a].y, Wide = Mathf.Min(260, Mathf.Max(high[a].x - low[a].x, high[a].z - low[a].z) / 2) });
        }
        /// How much of the sky is hidden by leaves above a point (0 to 1), their colour, and which part of them are needles.
        public float Leaves(Vector3 q, out Color colour, out float needles)
        {
            float area = 0, r = 0, g = 0, b = 0, n = 0; int cx = Mathf.FloorToInt(q.x / Crown), cz = Mathf.FloorToInt(q.z / Crown); for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) if (_crowns.TryGetValue(Mixed.Of(cx + x, cz + z), out Shade s) && s.High > q.y + 25 && s.Low < q.y + 900) { float w = 1f / (1 + x * x + z * z); area += s.Area * w; r += s.R * w; g += s.G * w; b += s.B * w; n += s.Needles * w; } if (area <= 0) { colour = Color.gray; needles = 0; return 0; } colour = new Color(r / area / 255, g / area / 255, b / area / 255); needles = n / area; return Mathf.Clamp01(area / (Crown * Crown * 9));
        }
        /// Only around the places where somebody can walk: mountains and the bottoms of clouds have nothing.
        public bool Walked(Vector3 q) => _walk.Contains(Mixed.Of(Mathf.FloorToInt(q.x / Step), Mathf.FloorToInt(q.z / Step)));
        /// No chest or other thing stands here, no bridge or roof is close above, no other layer of ground, no water.
        public bool Free(Vector3 q, float above = 75, float round = 0) { if (_near.TryGetValue((Mathf.FloorToInt(q.x / 100), Mathf.FloorToInt(q.z / 100)), out var l)) foreach (Vector3 t in l) if ((t.x - q.x) * (t.x - q.x) + (t.y - q.z) * (t.y - q.z) < (t.z + round) * (t.z + round)) return false; return Solid.Ray(q + Vector3.up * 0.6f, Vector3.up, above) >= above && Water.Ray(q - Vector3.up * 2, Vector3.up, 600) >= 600; }

        /// A point on the ground.
        public struct Spot { public Piece P; public int I; public float X, Y; public Vector3 At, Up; }
        /// The highest ground near a height.
        public bool Find(float x, float z, float y, float above, float below, out Spot best)
        {
            best = default; float top = float.MinValue; if (!_grid.TryGetValue(Mixed.Of(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)), out var l)) return false;
            foreach (var (k, i) in l) { Piece p = Pieces[k]; Vector3 a = p.V[p.T[i]], b = p.V[p.T[i + 1]] - a, c = p.V[p.T[i + 2]] - a; float d = b.x * c.z - c.x * b.z; if (Mathf.Abs(d) < 1e-4f) continue; float px = x - a.x, pz = z - a.z, u = (px * c.z - c.x * pz) / d, v = (b.x * pz - px * b.z) / d; if (u < -0.002f || v < -0.002f || u + v > 1.002f) continue; float h = a.y + b.y * u + c.y * v; if (h > y + above || h < y - below || h <= top) continue; top = h; best = new Spot { P = p, I = i, X = u, Y = v, At = new Vector3(x, h, z), Up = Vector3.Cross(b, c).normalized }; }
            return top > float.MinValue;
        }
        /// The colour of the ground around a point, and the painted light on it.
        public void Dress(in Spot s, float reach, out Color ground, out Color light)
        {
            Piece p = s.P; int ia = p.T[s.I], ib = p.T[s.I + 1], ic = p.T[s.I + 2]; Vector3 U = p.V[ib] - p.V[ia], W = p.V[ic] - p.V[ia]; Vector2 ua = p.Uv[ia], uu = p.Uv[ib] - ua, uw = p.Uv[ic] - ua, uv = ua + uu * s.X + uw * s.Y; float det = U.x * W.z - W.x * U.z; Vector2 dx = Vector2.zero, dz = dx; if (Mathf.Abs(det) > 1e-4f) { dx = (uu * W.z - uw * U.z) / det; dz = (uw * U.x - uu * W.x) / det; } int r = 0, g = 0, b = 0; for (int k = 0; k < 5; k++) { Color32 o = p.Skin.At(uv + (k == 1 ? dx : k == 2 ? -dx : k == 3 ? dz : k == 4 ? -dz : Vector2.zero) * reach); r += o.r; g += o.g; b += o.b; } ground = new Color(r / 1275f, g / 1275f, b / 1275f);
            light = Color.white; if (p.Lit) { Color32 e = p.Lamp.At(p.Uv2[ia] + (p.Uv2[ib] - p.Uv2[ia]) * s.X + (p.Uv2[ic] - p.Uv2[ia]) * s.Y); float k = (1 + p.Look.w) / 255; light = new Color(e.r * k * p.Look.x, e.g * k * p.Look.y, e.b * k * p.Look.z); } if (p.C.Length == p.V.Length) { Color32 e = p.C[ia]; light *= new Color(e.r / 255f, e.g / 255f, e.b / 255f); }
        }
        /// Points spread over the ground of some pictures: so many for a square of 100.
        public IEnumerable<Spot> Spread(Func<string, bool> on, float many, System.Random dice, float level = 0.8f)
        {
            many /= 10000; foreach (Piece p in Pieces) if (on(p.Name)) for (int i = 0; i + 2 < p.T.Length; i += 3)
            {
                Vector3 a = p.V[p.T[i]], b = p.V[p.T[i + 1]] - a, c = p.V[p.T[i + 2]] - a, n = Vector3.Cross(b, c); float big = n.magnitude; if (big < 4 || n.y < level * big) continue; float want = Mathf.Min(200000, big / 2 * many); int count = (int)want + (dice.NextDouble() < want - (int)want ? 1 : 0);
                for (int k = 0; k < count; k++) { float x = (float)dice.NextDouble(), y = (float)dice.NextDouble(); if (x + y > 1) { x = 1 - x; y = 1 - y; } Vector3 q = a + b * x + c * y; if (Walked(q)) yield return new Spot { P = p, I = i, X = x, Y = y, At = q, Up = n / big }; }
            }
        }
    }
}
