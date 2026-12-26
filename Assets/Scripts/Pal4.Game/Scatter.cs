// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ferns and shrubs under trees, fallen leaves, stones, and creepers at walls and cliffs. Which pictures they belong to is told by packs; the places are found here.
// The models (Resources/Scatter.bytes, Resources/Surfaces/Mineral.bytes) and the four ideas come from Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0).
// Their colours and light are taken from the painted ground and leaves of this game.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using Spot = Pal4.Game.SceneGround.Spot;

namespace Pal4.Game
{
    static class ScatterShapes
    {
        static Mesh[] _all; static readonly Dictionary<string, int> Names = new Dictionary<string, int>(); public static int Count => 57; const float Unit = 20;
        /// The models in the order of the file. Corners: colour, how far they give way (alpha), whether they keep their colour, and how bright the model is.
        public static Mesh[] Read()
        {
            if (_all != null && _all[0] != null) return _all; TextAsset t = Resources.Load<TextAsset>("Scatter"); if (t == null) throw new InvalidDataException("the models are missing"); using (var r = new BinaryReader(new MemoryStream(t.bytes, false)))
            {
                if (r.ReadInt32() != 1 || r.ReadInt32() != Count) throw new InvalidDataException("the models cannot be read"); var all = new Mesh[Count]; for (int k = 0; k < Count; k++)
                {
                    string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); int n = r.ReadInt32(), m = r.ReadInt32(); if (n < 3 || n > 65535 || m < 3 || m > 1 << 20) throw new InvalidDataException("the models cannot be read"); var v = new Vector3[n]; var c = new Color32[n]; var own = new Vector2[n]; var i = new int[m]; double light = 0; bool leaf = name.StartsWith("Shrub") || name.StartsWith("Fern") || name.StartsWith("Runner") || name.StartsWith("Fringe") || name.StartsWith("Lip") || name.StartsWith("Fall"), fallen = name.StartsWith("Dry");
                    for (int a = 0; a < n; a++) { v[a] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) * Unit; c[a] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); if (c[a].a > 200) c[a].a = 0; light += c[a].r * 0.3 + c[a].g * 0.59 + c[a].b * 0.11; } for (int a = 0; a < n; a++) own[a] = new Vector2(leaf ? 0.45f : fallen ? 0.35f : 1, (float)(light / n / 255)); for (int a = 0; a < m; a++) i[a] = r.ReadUInt16();
                    var mesh = new Mesh { name = name, vertices = v, colors32 = c, uv = own, triangles = i }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.UploadMeshData(true); all[k] = mesh; Names[name] = k;
                }
                return _all = all;
            }
        }
        public static int Of(string name) => Names[name];
    }

    [DefaultExecutionOrder(861)] public sealed class SceneScatter : MonoBehaviour
    {
        sealed class Layer { public ScatterKind Kind; public string Target, Key = ""; public ScatterFile File; public Crowd Crowd; public int Count, Turn; public Func<SceneGround, ScatterFile, List<Crowd.Thing>[]> Grow; /* how far they are seen, and the share of it for the first to go */ public float Sight, Least; }
        static readonly Dictionary<string, ScatterFile>[] Files = Enumerable.Range(0, 4).Select(_ => new Dictionary<string, ScatterFile>()).ToArray(); static Material _paint, _stone; /* held here, or it is thrown away as unused with the first change of place */ static Texture2D _grit; SceneView _scene;
        readonly Layer[] _layers = { new Layer { Kind = ScatterKind.Understory, Target = PackFiles.Understory, Grow = Understory, Sight = 1600, Least = 0.6f }, new Layer { Kind = ScatterKind.Litter, Target = PackFiles.Litter, Grow = Litter, Sight = 1100, Least = 0.45f }, new Layer { Kind = ScatterKind.Stones, Target = PackFiles.Stones, Grow = Stones, Sight = 2600, Least = 0.35f }, new Layer { Kind = ScatterKind.Borders, Target = PackFiles.Borders, Grow = Borders, Sight = 1800, Least = 0.6f } };
        public int Of(ScatterKind k) => _layers[(int)k].Count; public float Took { get; private set; } internal Crowd Things(ScatterKind k) => _layers[(int)k].Crowd;

        /// Looks what the packs say about this place now, and changes what is different.
        public void Look(SceneView s)
        {
            _scene = s; var todo = new List<Layer>(); foreach (Layer l in _layers) { string key = ""; ScatterFile f = SceneSurfaces.Ask(l.Target, s, Files[(int)l.Kind], t => ScatterFile.Parse(t, l.Kind), ref key); if (key.Length > 0) key += s.Shape; if (key == l.Key) continue; l.Key = key; l.File = f; l.Turn++; l.Crowd?.Dispose(); l.Crowd = null; l.Count = 0; if (f != null) todo.Add(l); }
            if (todo.Count == 0 || !SystemInfo.supportsInstancing || SystemInfo.maxGraphicsBufferSize < 1 << 20 || !Paint()) return; s.Jobs++; StartCoroutine(Run(s, todo, todo.Select(l => l.Turn).ToArray()));
        }
        public void Again() { if (_scene != null && isActiveAndEnabled) Look(_scene); }
        static bool Paint()
        {
            if (_paint != null) return true; var shader = Resources.Load<Shader>("Shaders/Pal4Plants"); TextAsset t = Resources.Load<TextAsset>("Surfaces/Mineral"); if (shader == null || !shader.isSupported || t == null || t.dataSize != 512 * 512) { Debug.LogWarning("[scatter] no shader or picture"); return false; }
            var grit = new Texture2D(512, 512, TextureFormat.R8, true, true) { name = "mineral", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear }; grit.SetPixelData(t.bytes, 0); grit.Apply(true, true); _grit = grit; _stone = new Material(shader) { name = "Pal4Stones" }; _stone.EnableKeyword("_PAL4_STONE"); _stone.SetTexture("_Mineral", grit); _paint = new Material(shader) { name = "Pal4Scatter" }; return true;
        }
        IEnumerator Run(SceneView s, List<Layer> todo, int[] turns)
        {
            float from = Time.realtimeSinceStartup; try { ScatterShapes.Read(); } catch (InvalidDataException e) { Debug.LogWarning("[scatter] " + e.Message); s.Jobs--; yield break; } var g = new SceneGround(); string[] grounds = { "ground", "moss", "earth", "shore", "slate" }; /* as they are now: a layer switched off meanwhile has none any more */ var files = todo.Select(l => l.File).ToArray(); bool In(string n, params string[] lists) => files.Any(f => lists.Any(k => f.Is(k, n)));
            yield return g.Read(s, n => In(n, "ground", "moss", "earth", "shore", "slate", "trees", "needles", "walls", "cliffs"));
            Task<Crowd.Order[]> job = Task.Run(() => { g.Sort(n => In(n, grounds), n => In(n, "trees", "needles"), n => In(n, "needles")); var got = new Crowd.Order[todo.Count]; Parallel.For(0, got.Length, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 2) }, i => got[i] = Crowd.Sort(todo[i].Grow(g, files[i]), 100)); return got; }); while (!job.IsCompleted) yield return null; s.Jobs--;
            if (job.IsFaulted) { Debug.LogException(job.Exception.GetBaseException()); yield break; } for (int i = 0; i < todo.Count; i++) { Layer l = todo[i]; if (l.Turn != turns[i] || job.Result[i] == null) continue; l.Crowd = new Crowd(job.Result[i], ScatterShapes.Read(), l.Kind == ScatterKind.Stones ? _stone : _paint, l.Sight, l.Least, l.Kind == ScatterKind.Understory || l.Kind == ScatterKind.Borders); l.Count = job.Result[i].Count; }
            Took = Time.realtimeSinceStartup - from; Debug.Log($"[scatter] {s.World}/{s.Scene}: {string.Join(", ", todo.Select(l => l.Count + " " + l.Kind))}, {g.Trees.Count} trees, {g.Things.Count} things, {Took * 1000:0} ms");
        }
        void OnDestroy() { foreach (Layer l in _layers) { l.Crowd?.Dispose(); l.Crowd = null; } }
        void LateUpdate() { if (SceneView.Live != _scene || _scene == null || !_scene.Done) return; Camera c = Main.Instance?.Rig.Camera; if (c == null) return; foreach (Layer l in _layers) l.Crowd?.Draw(c); }

        // ---- the places. On other threads.
        static float Noise(Vector3 q, float every, float x) => Mathf.PerlinNoise(q.x / every + x, q.z / every + x * 1.7f);
        static void Add(List<Crowd.Thing>[] to, string name, System.Random dice, Vector3 at, Vector3 up, float size, float yaw, Color ground, Color light) { int k = ScatterShapes.Of(name); (to[k] ?? (to[k] = new List<Crowd.Thing>())).Add(new Crowd.Thing { At = at, Size = size, Yaw = yaw, Ground = Crowd.Pack(ground.r, ground.g, ground.b, (float)dice.NextDouble()), Light = Crowd.Pack(light.r / 2, light.g / 2, light.b / 2, (float)dice.NextDouble()), Up = Crowd.Lean(up) }); }
        static float Dark(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        static bool Green(Color c) => c.g > c.r * 1.02f && c.g > c.b * 1.05f;

        /// Around the feet of trees, and in patches where leaves hide the sky.
        static List<Crowd.Thing>[] Understory(SceneGround g, ScatterFile f)
        {
            var to = new List<Crowd.Thing>[ScatterShapes.Count]; var dice = new System.Random(g.Seed + 337); float R() => (float)dice.NextDouble(); var taken = new HashSet<(int, int)>();
            void Set(Spot s, bool root, float cover)
            {
                if (s.Up.y < 0.72f || !taken.Add((Mathf.FloorToInt(s.At.x / 9), Mathf.FloorToInt(s.At.z / 9))) || !g.Free(s.At, 60)) return; g.Dress(s, 6, out Color c, out Color e); float damp = Noise(s.At, 140, 31), pick = R(); string name; float size; if (!Green(c)) { if (pick > 0.3f) return; }
                if (pick < 0.10f && damp > 0.45f) { name = "Cap"; size = 0.7f + 0.7f * R(); } else if (pick < 0.55f + 0.3f * (damp - 0.5f)) { name = "Fern"; size = 1.25f + 1.1f * R(); } else { name = "Shrub"; size = (root ? 1.2f : 1.0f) + 1.1f * R(); } /* where people walk only low ones */ if (g.Floor.Floor(s.At, 25, 25, out _)) size *= 0.72f; Add(to, name + dice.Next(3), dice, s.At - Vector3.up * 0.4f, s.Up, size * f.Size, R() * 6.2831853f, c, e);
            }
            foreach (SceneGround.Tree t in g.Trees) { if (!g.Walked(t.Foot)) continue; int n = Mathf.RoundToInt((3 + 6 * R()) * f.Density * Mathf.Clamp(t.Wide / 70, 0.7f, 2)); float turn = R() * 6.28f; for (int i = 0; i < n; i++) { float a = turn + (R() * 0.6f + i) * 2.4f, far = 7 + Mathf.Min(75, t.Wide * 0.75f) * Mathf.Pow(R(), 1.4f); if (g.Find(t.Foot.x + Mathf.Cos(a) * far, t.Foot.z + Mathf.Sin(a) * far, t.Foot.y, 40, 60, out Spot s) && f.Is("ground", s.P.Name)) Set(s, true, 1); } }
            foreach (Spot s in g.Spread(n => f.Is("ground", n), 9 * f.Density, dice)) { float patch = Noise(s.At, 65, 14); if (patch < 0.5f) continue; float cover = g.Leaves(s.At, out _, out _); if (cover < 0.12f || R() > (patch - 0.4f) * 1.6f * Mathf.Min(1, cover * 2)) continue; Set(s, false, cover); } return to;
        }

        /// On the ground below leaves, with the colour of these leaves.
        static List<Crowd.Thing>[] Litter(SceneGround g, ScatterFile f)
        {
            var to = new List<Crowd.Thing>[ScatterShapes.Count]; var dice = new System.Random(g.Seed + 674); float R() => (float)dice.NextDouble(); int left = 60000;
            foreach (Spot s in g.Spread(n => f.Is("ground", n), 70 * f.Density, dice))
            {
                if (left <= 0) break; float cover = g.Leaves(s.At, out Color leaf, out float needles); if (cover < 0.03f) continue; float patch = 0.55f * Noise(s.At, 48, 14) + 0.45f * Noise(s.At, 17, 53); if (R() > Mathf.Clamp01((patch - 0.33f) * 2.6f) * Mathf.Min(1, 0.12f + cover * 1.3f) || !g.Free(s.At, 40)) continue;
                g.Dress(s, 3, out Color c, out Color e); float pick = R(), fresh = R(); bool twig = pick < 0.07f, pine = !twig && R() < needles; /* fallen leaves are drier than those above; red and yellow ones stay as they are */ float most = Mathf.Max(leaf.r, Mathf.Max(leaf.g, leaf.b)) + 0.01f; Color dry = Color.Lerp(new Color(0.52f, 0.40f, 0.20f), leaf / most * 0.62f, leaf.g > leaf.r * 1.05f ? 0.25f + 0.3f * fresh : 0.75f); if (twig || pine) dry = c;
                Add(to, (twig ? "Twig" : pine ? "Needle" : "Dry") + dice.Next(3), dice, s.At + s.Up * 0.12f, s.Up, (twig ? 0.8f : 0.62f) * (0.8f + 0.7f * R()) * f.Size, R() * 6.2831853f, dry, e); left--;
            }
            return to;
        }

        /// Pebbles in groups on open ground, larger stones at the feet of slopes and beside the ways, never in them.
        static List<Crowd.Thing>[] Stones(SceneGround g, ScatterFile f)
        {
            var to = new List<Crowd.Thing>[ScatterShapes.Count]; var dice = new System.Random(g.Seed + 1011); float R() => (float)dice.NextDouble(); string Sort(string n) => f.Is("moss", n) ? "Moss" : f.Is("earth", n) ? "Earth" : f.Is("shore", n) ? "Shore" : f.Is("slate", n) ? "Slate" : null; var large = new Dictionary<(int, int), List<Vector3>>(); int left = 30000;
            bool Room(Vector3 q, float r) { int x0 = Mathf.FloorToInt(q.x / 100), z0 = Mathf.FloorToInt(q.z / 100); for (int x = -1; x < 2; x++) for (int z = -1; z < 2; z++) if (large.TryGetValue((x0 + x, z0 + z), out var l)) foreach (Vector3 o in l) if ((o.x - q.x) * (o.x - q.x) + (o.y - q.z) * (o.y - q.z) < (o.z + r) * (o.z + r)) return false; if (r > 4) { if (!large.TryGetValue((x0, z0), out var m)) large[(x0, z0)] = m = new List<Vector3>(); m.Add(new Vector3(q.x, q.z, r)); } return true; }
            bool Lay(Spot s, float size)
            {
                float r = size * 20; bool walk = g.Floor.Floor(s.At, 30, 30, out _); if (walk) { /* nothing to stumble over: who walks here goes through it */ size = Mathf.Min(size, 0.2f); r = size * 20; } else if (size > 0.3f) for (int k = 0; k < 6; k++) if (g.Floor.Floor(s.At + new Vector3(Mathf.Cos(k * 1.05f), 0, Mathf.Sin(k * 1.05f)) * (r + 6), 40, 40, out _)) { size = 0.22f + 0.08f * R(); r = size * 20; break; }
                if (!Room(s.At, r) || !g.Free(s.At, 30 + r, r)) return false; string sort = Sort(s.P.Name); if (sort == null) return false; g.Dress(s, 5, out Color c, out Color e); float yaw = s.Up.y < 0.993f && R() < 0.6f ? -Mathf.Atan2(s.Up.z, s.Up.x) + (R() - 0.5f) * 1.1f : R() * 6.2831853f; Add(to, sort + dice.Next(6), dice, s.At - Vector3.up * (r * 0.06f), s.Up, size, yaw, c, e); left--; return true;
            }
            foreach (Spot s in g.Spread(n => Sort(n) != null, 5 * f.Density, dice, 0.6f)) { if (left <= 0) break; float patch = 0.6f * Noise(s.At, 210, 21) + 0.4f * Noise(s.At, 60, 77); if (R() > Mathf.Clamp01((patch - 0.46f) * 3.2f)) continue; float size = 0.05f + 0.13f * Mathf.Pow(R(), 2); if (R() < 0.06f) size = 0.3f + 0.5f * R() * R(); if (!Lay(s, size * f.Size)) continue; /* small ones around a larger one */ for (int k = dice.Next(size > 0.25f ? 6 : 3); k > 0; k--) { float a = R() * 6.28f, far = size * 20 + 3 + 14 * R(); if (g.Find(s.At.x + Mathf.Cos(a) * far, s.At.z + Mathf.Sin(a) * far, s.At.y, 12, 12, out Spot t)) Lay(t, (0.035f + 0.07f * R()) * f.Size); } }
            if (f.Any("cliffs")) foreach (var (q, n, top) in Feet(g, p => f.Is("cliffs", p), 34, dice)) { if (left <= 0) break; if (Noise(q, 130, 5) < 0.42f || R() > 0.5f * f.Density) continue; float far = 4 + 16 * R(); if (g.Find(q.x + n.x * far, q.z + n.z * far, q.y, 25, 30, out Spot s)) Lay(s, (0.12f + 0.75f * Mathf.Pow(R(), 2.2f)) * f.Size); } return to;
        }

        /// Where steep faces stand on the ground: the point, the way the face looks, and how high it is there.
        static IEnumerable<(Vector3 at, Vector3 way, float top)> Feet(SceneGround g, Func<string, bool> on, float every, System.Random dice)
        {
            foreach (SceneGround.Piece p in g.Pieces) if (on(p.Name)) for (int i = 0; i + 2 < p.T.Length; i += 3)
            {
                Vector3 a = p.V[p.T[i]], b = p.V[p.T[i + 1]], c = p.V[p.T[i + 2]], n = Vector3.Cross(b - a, c - a); float big = n.magnitude; if (big < 60 || Mathf.Abs(n.y) > 0.6f * big || !g.Walked(a)) continue; n.y = 0; n.Normalize(); if (a.y > c.y) (a, c) = (c, a); if (b.y > c.y) (b, c) = (c, b); if (c.y - Mathf.Max(a.y, b.y) < 8 || Mathf.Abs(a.y - b.y) > 0.8f * (b - a).magnitude) continue; float len = (b - a).magnitude, want = len / every; int count = Mathf.Min(400, (int)want + (dice.NextDouble() < want - (int)want ? 1 : 0)); for (int k = 0; k < count; k++) { float x = (float)dice.NextDouble(); yield return (Vector3.Lerp(a, b, x), n, c.y); }
            }
        }

        /// At the feet of walls and slopes, and over the rims of cliffs.
        static List<Crowd.Thing>[] Borders(SceneGround g, ScatterFile f)
        {
            var to = new List<Crowd.Thing>[ScatterShapes.Count]; var dice = new System.Random(g.Seed + 1348); float R() => (float)dice.NextDouble(); var taken = new HashSet<(int, int, int)>(); int left = 24000; bool Take(Vector3 q, float wide, int which) => taken.Add((Mathf.FloorToInt(q.x / wide), Mathf.FloorToInt(q.z / wide), which));
            foreach (var (q, n, top) in Feet(g, p => f.Is("walls", p) || f.Is("cliffs", p), 5.5f / f.Density, dice))
            {
                if (left <= 0) break; float patch = 0.62f * Noise(q, 95, 14) + 0.38f * Noise(q, 24, 39); if (patch < 0.43f) continue; float far = 1.2f + 5 * R() * R(); if (!g.Find(q.x + n.x * far, q.z + n.z * far, q.y, 14, 22, out Spot s) || !f.Is("ground", s.P.Name) || s.Up.y < 0.7f) continue; bool climb = top - s.At.y > 22 && patch > 0.56f && R() < 0.4f; if (!Take(s.At, climb ? 9 : 5, climb ? 1 : 0) || !g.Free(s.At, 14, 4)) continue; g.Dress(s, 6, out Color c, out Color e); if (!Green(c)) { if (patch < 0.6f || R() < 0.6f) continue; }
                float yaw = Mathf.Atan2(n.x, n.z); if (climb) { Vector3 at = q + n * 1.4f; at.y = s.At.y - 0.4f; Add(to, "Runner" + dice.Next(3), dice, at, Vector3.up, Mathf.Min((0.85f + 0.9f * R()) * f.Size, (top - s.At.y) / 17), yaw + (R() - 0.5f) * 0.3f, c, e); } else Add(to, "Fringe" + dice.Next(3), dice, s.At - Vector3.up * 0.3f, s.Up, (0.9f + 1.0f * R()) * f.Size, R() * 6.2831853f, c, e); left--;
            }
            // edges of the ground with nothing beyond
            foreach (SceneGround.Piece p in g.Pieces)
            {
                if (!f.Is("ground", p.Name)) continue; var edges = new Dictionary<((int, int, int), (int, int, int)), (Vector3 a, Vector3 b, Vector3 c, int i)>(); (int, int, int) K(Vector3 v) => (Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                for (int i = 0; i + 2 < p.T.Length; i += 3) { Vector3 n = Vector3.Cross(p.V[p.T[i + 1]] - p.V[p.T[i]], p.V[p.T[i + 2]] - p.V[p.T[i]]); if (n.y < 0.75f * n.magnitude || n.magnitude < 20 || !g.Walked(p.V[p.T[i]])) continue; for (int k = 0; k < 3; k++) { Vector3 a = p.V[p.T[i + k]], b = p.V[p.T[i + (k + 1) % 3]], c = p.V[p.T[i + (k + 2) % 3]]; if (edges.Remove((K(b), K(a)))) continue; edges[(K(a), K(b))] = (a, b, c, i); } }
                foreach (var (a, b, c, i) in edges.Values)
                {
                    Vector3 way = b - a; float len = way.magnitude; if (len < 4) continue; Vector3 o = Vector3.Cross(Vector3.up, way); o.y = 0; if (o.sqrMagnitude < 1) continue; o.Normalize(); if (Vector3.Dot(o, c - a) > 0) o = -o; int count = Mathf.Min(300, (int)(len / 9 * f.Density + R()));
                    for (int k = 0; k < count && left > 0; k++)
                    {
                        Vector3 q = a + way * R(); float patch = 0.6f * Noise(q, 120, 63) + 0.4f * Noise(q, 30, 8); if (patch < 0.4f) continue; Vector3 beyond = q + o * 9 + Vector3.up * 8; float deep = g.Solid.Ray(beyond, Vector3.down, 90); if (deep < 55 || g.Solid.Ray(q + Vector3.up * 8, o, 10) < 10) continue; Vector3 inner = q - o * 1.5f; if (!g.Find(inner.x, inner.z, inner.y, 6, 6, out Spot s) || !Take(s.At, 8, 2) || !g.Free(s.At, 30)) continue; g.Dress(s, 6, out Color d, out Color e); bool green = Green(d); if (!green && R() < 0.75f) continue; float yaw = Mathf.Atan2(o.x, o.z), size = (0.75f + 0.55f * R()) * f.Size, pick = R();
                        if (green && pick < 0.3f && deep > 70) Add(to, "Fall" + dice.Next(3), dice, q + o * 1.2f, Vector3.up, size, yaw, d, e); else if (green && pick < 0.75f) Add(to, "Lip" + dice.Next(3), dice, q - o * 2.2f, s.Up, size * 1.1f, yaw, d, e); else Add(to, "Fringe" + dice.Next(3), dice, s.At, s.Up, size * 1.3f, R() * 6.28f, d, e); left--;
                    }
                }
            }
            return to;
        }
    }
}
