// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Grass and flowers on the meadows, which the original only paints on the ground. Which places have them is told by packs (scene/plants).
// The models (Resources/Plants.bytes) and the idea of patches, species that keep together and thinner grass far away come from
// Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0). Where they grow, their colours and light are taken from the painted ground of this game.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    /// The models of all plants: four lawns, eight tufts, seven flowers.
    static class PlantShapes
    {
        public const int Lawns = 4, Tufts = 8, Flowers = 7, All = Lawns + Tufts + Flowers; /* how many units of this game one of the models is */ public const float Unit = 20; static Mesh[] _all;
        /// Corners: place, the way they face, colour and how far they give way (alpha), and whether they keep their colour.
        public static Mesh[] Read()
        {
            if (_all != null && _all[0] != null) return _all; TextAsset t = Resources.Load<TextAsset>("Plants"); if (t == null) throw new InvalidDataException("the models of the plants are missing"); var all = new Mesh[All]; using (var r = new BinaryReader(new MemoryStream(t.bytes, false)))
            {
                if (r.ReadUInt32() != 0x31544C50 || r.ReadUInt16() != All) throw new InvalidDataException("the models of the plants cannot be read"); for (int k = 0; k < All; k++)
                {
                    int n = r.ReadUInt16(), m = r.ReadUInt16(); var v = new Vector3[n]; var c = new Color32[n]; var own = new Vector2[n]; var i = new int[m]; double light = 0; int leaves = 0;
                    for (int a = 0; a < n; a++) { v[a] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * (Unit / 8192); c[a] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); bool petal = k >= Lawns + Tufts && !(c[a].g > c[a].r * 1.06f && c[a].g > c[a].b * 1.15f); own[a].x = petal ? 1 : 0; if (!petal) { light += c[a].r * 0.3 + c[a].g * 0.59 + c[a].b * 0.11; leaves++; } }
                    /* how bright the leaves of this plant are on the whole */ for (int a = 0; a < n; a++) own[a].y = (float)(leaves == 0 ? 0.4 : light / leaves / 255); for (int a = 0; a < m; a++) i[a] = r.ReadUInt16(); var mesh = new Mesh { name = "plant" + k, vertices = v, colors32 = c, uv = own, triangles = i }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.UploadMeshData(true); all[k] = mesh;
                }
            }
            return _all = all;
        }
    }

    /// The plants of one place.
    [DefaultExecutionOrder(860)] public sealed class ScenePlants : MonoBehaviour
    {
        const float Sight = 1500; const int Most = 260000; static readonly Dictionary<string, PlantsFile> Files = new Dictionary<string, PlantsFile>(); static Material _paint;
        SceneView _scene; string _key = ""; Crowd _all; int _turnOf; public int Grass { get; private set; } public int Flowers { get; private set; } public int Drawn => _all?.Drawn ?? 0; public bool Grows => _all != null; public float Took { get; private set; } public float Held { get; private set; } internal PlantsFile File_ { get; private set; }

        // ---- what a piece of ground looks like
        sealed class Picture { public Color32[] Px; public int W, H; public Color32 At(Vector2 uv) => Px[Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1) * H), 0, H - 1) * W + Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1) * W), 0, W - 1)]; }
        sealed class Piece { public string Name; public Vector3[] V; public Vector2[] Uv, Uv2; public Color32[] C; public int[] T; public Picture Skin, Lamp; public Vector4 Look; }
        /// A small copy of a picture; what is left of stones and blades in it is spread, so that the colour of the place remains.
        static IEnumerator Copy(Texture t, int most, Picture to)
        {
            int w = Mathf.Min(most, t.width), h = Mathf.Min(most, t.height); to.W = w; to.H = h; RenderTexture r = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, r); RenderTexture.active = was;
            if (SystemInfo.supportsAsyncGPUReadback) { bool done = false; AsyncGPUReadback.Request(r, 0, TextureFormat.RGBA32, q => { if (!q.hasError) to.Px = q.GetData<Color32>().ToArray(); done = true; RenderTexture.ReleaseTemporary(r); }); while (!done) yield return null; }
            else { RenderTexture.active = r; var c = new Texture2D(w, h, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, w, h), 0, 0); to.Px = c.GetPixels32(); Destroy(c); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); }
        }

        /// Looks what the packs say about this place now. The first pack that knows it counts.
        public IEnumerator Look(SceneView s)
        {
            _scene = s; PlantsFile file = null; string key = ""; if (Visuals.Enhanced) foreach (var (pack, path) in Packs.For(PackFiles.Plants, s.Place)) try { key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!Files.TryGetValue(key, out file)) Files[key] = file = PlantsFile.Parse(File.ReadAllText(path)); break; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { key = ""; Debug.LogWarning($"[plants] {pack.Id}: {e.Message}"); }
            if (key.Length > 0) key += s.Shape; if (key == _key) yield break; int turn = ++_turnOf; _key = key; Clear(); File_ = file; if (file == null || !SystemInfo.supportsInstancing || SystemInfo.maxGraphicsBufferSize < 1 << 20) yield break; if (_paint == null) { var paint = Resources.Load<Shader>("Shaders/Pal4Plants"); if (paint == null || !paint.isSupported) { Debug.LogWarning("[plants] no shader"); yield break; } _paint = new Material(paint) { name = "Pal4Plants" }; }
            float from = Time.realtimeSinceStartup, slice = from, held = 0; Transform world = s.transform.Find("world"); if (world == null) yield break; var pieces = new List<Piece>(); var skins = new Dictionary<Texture, Picture>(); var lamps = new Dictionary<Texture, Picture>(); var copies = new List<IEnumerator>();
            foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!file.On(r.name) || r.GetComponent<WaterFace>() != null) continue; Material m = r.sharedMaterial; Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || mesh == null || !m.HasProperty("_LightTex") || m.GetFloat("_ZWrite") < 0.5f) continue; Texture skin = m.GetTexture("_MainTex"), lamp = m.GetVector("_Lit").w > 0.5f ? m.GetTexture("_LightTex") : null; if (skin == null) continue;
                Picture Of(Dictionary<Texture, Picture> all, Texture t, int most) { if (t == null) return null; if (!all.TryGetValue(t, out Picture p)) { all[t] = p = new Picture(); IEnumerator c = Copy(t, most, p); c.MoveNext(); copies.Add(c); } return p; }
                pieces.Add(new Piece { Name = r.name, V = mesh.vertices, Uv = mesh.uv, Uv2 = mesh.uv2, C = mesh.colors32, T = mesh.triangles, Skin = Of(skins, skin, 128), Lamp = Of(lamps, lamp, 512), Look = m.GetVector("_Saturation") }); if (Time.realtimeSinceStartup - slice > s.Slice) { held = Mathf.Max(held, Time.realtimeSinceStartup - slice); yield return null; slice = Time.realtimeSinceStartup; }
            }
            SceneGround.Hurry(s, copies); foreach (IEnumerator c in copies) while (c.MoveNext()) yield return null; slice = Time.realtimeSinceStartup;
            var things = new List<Vector3>(); foreach (SceneObjectView v in s.Objects) { if (v.Object == null || v.Data.Type == 8) continue; Bounds b = default; bool any = false; foreach (Renderer r in v.Object.GetComponentsInChildren<Renderer>(true)) if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } if (any && Mathf.Max(b.size.x, b.size.z) < 260) things.Add(new Vector3(b.center.x, b.center.z, Mathf.Max(b.extents.x, b.extents.z) * 0.8f + 4)); }
            var water = new Collision(200); foreach (WaterFace w in s.Waters) { Mesh m = w.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 to = w.transform.localToWorldMatrix; for (int i = 0; i + 2 < t.Length; i += 3) water.Add(to.MultiplyPoint3x4(v[t[i]]), to.MultiplyPoint3x4(v[t[i + 1]]), to.MultiplyPoint3x4(v[t[i + 2]])); }
            held = Mathf.Max(held, Time.realtimeSinceStartup - slice); string name = (s.Place).ToLowerInvariant(); int seed = 17; foreach (char c in name) seed = seed * 31 + c; Collision solid = s.Solid, floor = s.Floor; Task<Crowd.Order> job = Task.Run(() => Crowd.Sort(Grow(file, pieces, solid, floor, water, things, seed))); while (!job.IsCompleted) yield return null;
            if (job.IsFaulted) { Debug.LogException(job.Exception.GetBaseException()); yield break; } if (turn != _turnOf || this == null) yield break; slice = Time.realtimeSinceStartup; try { Settle(job.Result); } catch (InvalidDataException e) { Debug.LogWarning("[plants] " + e.Message); Clear(); } Held = Mathf.Max(held, Time.realtimeSinceStartup - slice); Took = Time.realtimeSinceStartup - from; Debug.Log($"[plants] {s.Place}: {Grass} of grass, {Flowers} flowers, {Took * 1000:0} ms, {Held * 1000:0} ms at once");
        }
        /// The same later, when the player has changed something.
        public void Again() { if (_scene != null && isActiveAndEnabled) StartCoroutine(Look(_scene)); }
        void Clear() { _all?.Dispose(); _all = null; Grass = Flowers = 0; }
        void OnDestroy() => Clear();

        /// Finds the places. On other threads.
        static List<Crowd.Thing>[] Grow(PlantsFile f, List<Piece> pieces, Collision solid, Collision floor, Collision water, List<Vector3> things, int seed)
        {
            var all = new List<Crowd.Thing>[PlantShapes.All]; for (int i = 0; i < all.Length; i++) all[i] = new List<Crowd.Thing>(); var near = new Dictionary<(int, int), List<Vector3>>(); foreach (Vector3 t in things) for (int x = Mathf.FloorToInt((t.x - t.z) / 100); x <= Mathf.FloorToInt((t.x + t.z) / 100); x++) for (int z = Mathf.FloorToInt((t.y - t.z) / 100); z <= Mathf.FloorToInt((t.y + t.z) / 100); z++) { if (!near.TryGetValue((x, z), out var l)) near[(x, z)] = l = new List<Vector3>(); l.Add(t); }
            // only around the places where somebody can walk: mountains and the bottoms of clouds have none
            var walk = new HashSet<long>(Mixed.One); const float Step = 100; foreach (var (a, b, c) in floor.Pieces()) { Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)); if ((hi.x - lo.x) * (hi.z - lo.z) > 4e8f) continue; for (int x = Mathf.FloorToInt(lo.x / Step) - 5; x <= Mathf.FloorToInt(hi.x / Step) + 5; x++) for (int z = Mathf.FloorToInt(lo.z / Step) - 5; z <= Mathf.FloorToInt(hi.z / Step) + 5; z++) walk.Add(Mixed.Of(x, z)); } var gate = new object();
            Parallel.For(0, pieces.Count, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 2) }, at =>
            {
                Piece p = pieces[at]; if (p.Skin.Px == null || p.Uv.Length < p.V.Length) return; var dice = new System.Random(seed + at * 7919); float R() => (float)dice.NextDouble(); var mine = new List<(int kind, Crowd.Thing p)>(); bool lit = p.Lamp != null && p.Lamp.Px != null && p.Uv2.Length == p.V.Length;
                bool Green(Color32 c) => c.g > c.r * f.Green && c.g > c.b * f.Blue && c.g > 22;
                for (int i = 0; i + 2 < p.T.Length; i += 3)
                {
                    int a = p.T[i], b = p.T[i + 1], c = p.T[i + 2]; Vector3 A = p.V[a], U = p.V[b] - A, W = p.V[c] - A, n = Vector3.Cross(U, W); float big = n.magnitude; if (big < 4 || Mathf.Abs(n.y) < 0.8f * big) continue; Vector3 up = n / big; if (up.y < 0) up = -up; { Vector3 lo = Vector3.Min(A, Vector3.Min(p.V[b], p.V[c])), hi = Vector3.Max(A, Vector3.Max(p.V[b], p.V[c])); int x0 = Mathf.FloorToInt(lo.x / Step), x1 = Mathf.FloorToInt(hi.x / Step), z0 = Mathf.FloorToInt(lo.z / Step), z1 = Mathf.FloorToInt(hi.z / Step); bool any = (long)(x1 - x0) * (z1 - z0) > 20000; for (int x = x0; x <= x1 && !any; x++) for (int z = z0; z <= z1 && !any; z++) any = walk.Contains(Mixed.Of(x, z)); if (!any) continue; } float area = big / 2; Vector2 ua = p.Uv[a], uu = p.Uv[b] - ua, uw = p.Uv[c] - ua;
                    /* how the picture runs over the ground: for a look at what lies a step away */ float det = U.x * W.z - W.x * U.z; if (Mathf.Abs(det) < 1e-4f) continue; Vector2 dx = (uu * W.z - uw * U.z) / det, dz = (uw * U.x - uu * W.x) / det;
                    void Try(bool flower)
                    {
                        float x = R(), y = R(), pick = R(), size = R(), tone = R(), yaw = R() * 6.2831853f, rank = R(); if (x + y > 1) { x = 1 - x; y = 1 - y; } Vector3 q = A + U * x + W * y; Vector2 uv = ua + uu * x + uw * y; if (!walk.Contains(Mixed.Of(Mathf.FloorToInt(q.x / Step), Mathf.FloorToInt(q.z / Step)))) return;
                        float patch = Mathf.PerlinNoise(q.x * 0.011f + 131, q.z * 0.011f + 112), fine = Mathf.PerlinNoise(q.x * 0.037f + 57, q.z * 0.037f + 23); if (flower && pick > Mathf.SmoothStep(0, 1, (patch - 0.36f) * 3.2f) * (0.35f + 0.65f * fine)) return;
                        Color32 g = p.Skin.At(uv); if (!Green(g)) return; float r = 8, sr = g.r, sg = g.g, sb = g.b; for (int k = 0; k < 4; k++) { Color32 o = p.Skin.At(uv + (k == 0 ? dx : k == 1 ? -dx : k == 2 ? dz : -dz) * r); if (!Green(o)) return; sr += o.r; sg += o.g; sb += o.b; } sr /= 1275; sg /= 1275; sb /= 1275;
                        if (near.TryGetValue((Mathf.FloorToInt(q.x / 100), Mathf.FloorToInt(q.z / 100)), out var l)) foreach (Vector3 t in l) if ((t.x - q.x) * (t.x - q.x) + (t.y - q.z) * (t.y - q.z) < t.z * t.z) return;
                        /* under a bridge, a roof, another layer of ground or water nothing grows */ if (solid.Ray(q + Vector3.up * 0.6f, Vector3.up, 75) < 75 || water.Ray(q - Vector3.up * 2, Vector3.up, 600) < 600) return;
                        float er = 1, eg = 1, eb = 1; if (lit) { Color32 e = p.Lamp.At(p.Uv2[a] + (p.Uv2[b] - p.Uv2[a]) * x + (p.Uv2[c] - p.Uv2[a]) * y); float s = (1 + p.Look.w) / 255; er = e.r * s * p.Look.x; eg = e.g * s * p.Look.y; eb = e.b * s * p.Look.z; } if (p.C.Length == p.V.Length) { Color32 e = p.C[a]; er *= e.r / 255f; eg *= e.g / 255f; eb *= e.b / 255f; }
                        int kind; float scale; if (flower)
                        {
                            float group = Mathf.PerlinNoise(q.x * 0.0065f + 83, q.z * 0.0065f + 7), which = size < 0.22f ? size / 0.22f : Mathf.Clamp01((group - 0.24f) * 1.9f); kind = PlantShapes.Lawns + PlantShapes.Tufts + (int)f.Kinds[Mathf.Min(f.Kinds.Count - 1, (int)(which * f.Kinds.Count))]; scale = 0.62f + 0.4f * tone;
                        }
                        else
                        {
                            float tall = Mathf.Clamp01((patch - 0.42f) * 2.6f); if (pick < 0.62f) { kind = (pick < 0.31f ? 0 : 1) + (fine > 0.52f ? 2 : 0); scale = 0.72f + 0.3f * size + 0.16f * tall; } else { float mix = 0.55f * size + 0.45f * tall; kind = PlantShapes.Lawns + (mix < 0.24f ? 0 : mix < 0.4f ? 7 : mix < 0.52f ? 1 : mix < 0.64f ? 4 : mix < 0.74f ? 2 : mix < 0.84f ? 3 : mix < 0.93f ? 5 : 6); scale = 0.66f + 0.3f * tone + 0.12f * tall; if (tall < 0.15f && kind > PlantShapes.Lawns + 4 && kind < PlantShapes.Lawns + 7) kind = PlantShapes.Lawns + 1; }
                        }
                        mine.Add((kind, new Crowd.Thing { At = q, Size = scale * f.Height, Yaw = yaw, Ground = Crowd.Pack(sr, sg, sb, rank), Light = Crowd.Pack(er / 2, eg / 2, eb / 2, tone), Up = Crowd.Lean(up) }));
                    }
                    float want = Mathf.Min(300000, area * 0.0062f * f.Grass); int count = (int)want + (R() < want - (int)want ? 1 : 0); for (int k = 0; k < count; k++) Try(false); want = Mathf.Min(40000, area * 0.0005f * f.Flowers); count = (int)want + (R() < want - (int)want ? 1 : 0); for (int k = 0; k < count; k++) Try(true);
                }
                lock (gate) foreach (var (kind, plant) in mine) { all[kind].Add(plant); On?.Add((p.Name, plant.At)); }
            });
            /* a very large place has fewer of all kinds, everywhere alike */ int total = 0; foreach (List<Crowd.Thing> l in all) total += l.Count; if (total > Most) { var dice = new System.Random(seed); double keep = (double)Most / total; foreach (List<Crowd.Thing> l in all) l.RemoveAll(_ => dice.NextDouble() > keep); } return all;
        }
        /// Gives them to the graphics card.
        void Settle(Crowd.Order o) { if (o == null) return; _all = new Crowd(o, PlantShapes.Read(), _paint, Sight); for (int k = 0; k < PlantShapes.All; k++) if (k < PlantShapes.Lawns + PlantShapes.Tufts) Grass += _all.Of(k); else Flowers += _all.Of(k); }

        /// For the tests: on which picture each plant stands, when a list is given.
        internal static List<(string picture, Vector3 at)> On;
        /// For the tests: places with much around them, far from each other.
        internal List<Vector3> Rich(int most) => _all?.Rich(most) ?? new List<Vector3>();
        internal IEnumerable<(int kind, Vector3 at)> Every() => _all?.Every() ?? new List<(int, Vector3)>();
        /// After the camera has found its place.
        void LateUpdate() => Draw();
        internal void Draw() { if (_all == null || SceneView.Live != _scene || !_scene.Done) return; Camera c = Main.Instance?.Rig.Camera; if (c != null) _all.Draw(c); }
    }
}
