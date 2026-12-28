// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// RenderWare is right-handed. X is mirrored everywhere, so triangles are written in reverse order.
    public static class Space
    {
        public static Vector3 V(Vec3 v) => new Vector3(-v.X, v.Y, v.Z);
        public static Vector3 V(float x, float y, float z) => new Vector3(-x, y, z);
        public static Vec3 Back(Vector3 v) => new Vec3(-v.x, v.y, v.z);
        /// Original order: X, then Y, then Z, in degrees.
        public static Quaternion Euler(Vec3 r) => Quaternion.AngleAxis(-r.Z, Vector3.forward) * Quaternion.AngleAxis(-r.Y, Vector3.up) * Quaternion.AngleAxis(r.X, Vector3.right);
        public static Quaternion Yaw(float degrees) => Quaternion.AngleAxis(-degrees, Vector3.up);
        public static float YawOf(Vector3 direction) => Mathf.Repeat(Mathf.Atan2(-direction.x, direction.z) * Mathf.Rad2Deg, 360);
        public static Quaternion Q(float x, float y, float z, float w) => new Quaternion(x, -y, -z, w);
        public static Matrix4x4 M(Mat m)
        {
            var r = Matrix4x4.identity; r.SetColumn(0, new Vector4(m.Right.X, -m.Right.Y, -m.Right.Z)); r.SetColumn(1, new Vector4(-m.Up.X, m.Up.Y, m.Up.Z)); r.SetColumn(2, new Vector4(-m.At.X, m.At.Y, m.At.Z)); r.SetColumn(3, new Vector4(-m.Pos.X, m.Pos.Y, m.Pos.Z, 1)); return r;
        }
    }

    public struct SceneLook { public Vector4 Saturation; public static SceneLook Default => new SceneLook { Saturation = new Vector4(1, 1, 1, 0.3f) }; }

    public static class Render
    {
        static Shader _shader; static readonly int MainTex = Shader.PropertyToID("_MainTex");
        public enum Kind { World, Layer, Water, Sky, Actor, Object, Glow }
        /// People and cloth are modelled twice in the same place, once for each side. Such a mesh must not show its back faces, or the two layers fight.
        public static bool TwoLayers(IReadOnlyList<Vector3> v, IReadOnlyList<int> t)
        {
            var one = new Dictionary<Vector3, int>(); int Of(int i) { if (!one.TryGetValue(v[i], out int k)) one[v[i]] = k = one.Count; return k; }
            var seen = new HashSet<(int, int, int)>(); (int, int, int) From(int a, int b, int c) => a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b); int all = 0, paired = 0; for (int i = 0; i + 2 < t.Count; i += 3) seen.Add(From(Of(t[i]), Of(t[i + 1]), Of(t[i + 2])));
            foreach (var x in seen) { all++; if (seen.Contains(From(x.Item1, x.Item3, x.Item2))) paired++; } return all > 0 && paired >= all * 0.95f;
        }
        public static Material Material(LoadedTexture t, LoadedTexture light, uint color, Kind kind, SceneLook look)
        {
            if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Scene"); var m = new Material(_shader); if (t != null) m.SetTexture(MainTex, t.Texture); int alpha = t == null ? 0 : t.Alpha; float a = (color >> 24) / 255f; if (kind == Kind.World && t != null) color |= 0xffffff; /* the original draws the ground with its textures and lights alone; the grey that its tool has left in the materials (0.59) is never used there, and would make skies and floors much too dark */
            if (light != null) { m.SetTexture("_LightTex", light.Texture); m.SetVector("_Saturation", look.Saturation); m.SetVector("_Lit", new Vector4(1, 0, 0, 1)); }
            m.SetColor("_Color", new Color((color & 255) / 255f, (color >> 8 & 255) / 255f, (color >> 16 & 255) / 255f, a)); if (a < 0.99f) alpha = 2; if (kind == Kind.Actor || kind == Kind.Object) m.SetVector("_Lit", new Vector4(1, 0, 1, 0)); /* the original has nothing but full light from everywhere */
            bool soft = kind == Kind.Actor && alpha == 2; if (soft) alpha = 1; // hair and cloth edges must keep writing depth; what is thinner is drawn in a pass of its own
            if (alpha == 1 && (kind == Kind.Glow || kind == Kind.Water)) alpha = 2; int queue = 2000; if (alpha == 1) { queue = 2450; m.SetFloat("_Cutoff", 0.35f); m.SetFloat("_Cull", 0); }
            else if (alpha == 2 || kind == Kind.Water || kind == Kind.Glow) { queue = kind == Kind.Water ? 2900 : 3000; m.SetFloat("_Cutoff", 0.01f); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", kind == Kind.Glow ? 1 : 10); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); }
            if (kind == Kind.Layer || kind == Kind.World && alpha > 0) m.SetFloat("_Fade", 1); if (kind == Kind.Actor) m.SetFloat("_Cull", 0); if (kind == Kind.Water) m.SetVector("_Scroll", new Vector4(0.01f, 0.015f)); if (kind == Kind.Sky) { queue = 1000 + (alpha > 0 ? 1 : 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); } m.renderQueue = queue; m.SetShaderPassEnabled("Pal4Soft", soft);
            /* pure opaque surfaces skip alpha-clip and dither fade so Early-Z and texture-free depth passes stay active */
            if (alpha > 0 || kind == Kind.Layer) m.EnableKeyword("_PAL4_CLIP");
            if (m.GetFloat("_ZWrite") < 0.5f) foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors" }) m.SetShaderPassEnabled(pass, false); return m;
        }
        static readonly Dictionary<Material, Material> _fadeCache = new Dictionary<Material, Material>();
        /// A clip-enabled variant of an opaque material, used only inside the narrow distance-fade band.
        public static Material FadeOf(Material m) { if (m == null || m.IsKeywordEnabled("_PAL4_CLIP")) return m; if (!_fadeCache.TryGetValue(m, out Material f) || f == null) { f = new Material(m); f.EnableKeyword("_PAL4_CLIP"); _fadeCache[m] = f; } return f; }
        public static void ClearFadeCache() { foreach (Material f in _fadeCache.Values) if (f != null) Object.Destroy(f); _fadeCache.Clear(); }
    }

    /// The shine of polished things. A file beside the model (JQV_JQV1.eff) names a picture that the surface reflects, and how strongly.
    public static class Gloss
    {
        const string Cpk = "matfx.cpk", Home = "gamedata\\MatFX\\"; static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string dir, string name, float share)> Known = new System.Collections.Concurrent.ConcurrentDictionary<string, (string, string, float)>(System.StringComparer.OrdinalIgnoreCase); static readonly int EnvId = Shader.PropertyToID("_Env"), TexId = Shader.PropertyToID("_EnvTex");
        /// May run on any thread. The share is 0 for what does not shine; the files with other kinds of light in them (relief) belong to those.
        static (string dir, string name, float share) Of(string cpk, string dir, string model, string picture)
        {
            if (string.IsNullOrEmpty(picture)) return default; return Known.GetOrAdd(cpk + "|" + dir + model + "_" + picture + ".eff", _ =>
            {
                try
                {
                    byte[] b = GameData.Read(cpk, dir + model + "_" + picture + ".eff"); if (b == null) return default; var r = new ByteReader(b); var w = new uint[8]; for (int i = 0; i < 8; i++) w[i] = r.U32(); r.Text(); string p = r.Text(); float share = System.BitConverter.ToSingle(System.BitConverter.GetBytes(w[6]), 0);
                    if (w[0] != 0 || w[2] != 0 || w[3] != 0 || w[4] == 0 || !(share > 0 && share <= 4) || !p.StartsWith(Home, System.StringComparison.OrdinalIgnoreCase) || !GameData.Has(Cpk, p.Substring(Home.Length))) return default; p = p.Substring(Home.Length); int cut = p.LastIndexOf('\\') + 1; return (p.Substring(0, cut), p.Substring(cut), share);
                }
                catch (System.Exception e) when (!(e is System.OutOfMemoryException)) { Debug.LogWarning($"shine of {model}: {e.Message}"); return default; }
            });
        }
        public static void Collect(string cpk, string dir, string model, string picture, HashSet<(string, string, string)> to) { var g = Of(cpk, dir, model, picture); if (g.share > 0) to.Add((Cpk, g.dir, g.name)); }
        public static void On(Material m, string cpk, string dir, string model, string picture) { var g = Of(cpk, dir, model, picture); if (g.share <= 0 || m == null || !m.HasProperty(EnvId)) return; LoadedTexture t = Textures.Get(Cpk, g.dir, g.name); if (t?.Texture == null) return; m.SetTexture(TexId, t.Texture); m.SetFloat(EnvId, g.share); }
        /// Only what is stiff and has directions of its own can reflect.
        public static void On(List<Batch.Piece> l, string cpk, string dir, string model, string picture) { if (l.TrueForAll(p => p.Normals)) foreach (Batch.Piece p in l) On(p.Material, cpk, dir, model, picture); }
        public static void On(Actor a, string dir, string picture)
        {
            if (a.Model == null || !a.Model.Clump.Geometries.TrueForAll(g => g.Hook.Length > 0 || g.Normals != null && g.BoneIndices == null)) return; foreach (Renderer r in a.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) On(m, "palobject.cpk", dir + "\\", dir, picture);
        }
    }

    /// Triangles that share one material, collected from many sectors or atomics.
    public sealed class Batch
    {
        public RwMaterial Material; readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>(); readonly List<Color32> _c = new List<Color32>(); readonly List<Vector2> _a = new List<Vector2>(), _b = new List<Vector2>(); readonly List<int> _i = new List<int>(); bool _normals;
        public int Triangles => _i.Count / 3;
        public void Add(RwMesh g, List<int> triangles, Mat? frame, bool lit = false, bool turned = false)
        {
            var map = new int[g.Positions.Length];
            foreach (int s in triangles)
            {
                if (map[s] == 0)
                {
                    Vec3 p = g.Positions[s]; if (frame.HasValue) p = frame.Value.Point(p); _v.Add(Space.V(p)); map[s] = _v.Count; Vec3 n = g.Normals != null ? g.Normals[s] : new Vec3(0, 1, 0); _normals |= g.Normals != null; if (frame.HasValue) n = frame.Value.Dir(n); _n.Add(turned ? -Space.V(n) : Space.V(n));
                    uint c = g.Colors != null && !lit ? g.Colors[s] : 0xffffffff; _c.Add(new Color32((byte)c, (byte)(c >> 8), (byte)(c >> 16), (byte)(c >> 24))); _a.Add(Uv(g.Uv0, s)); _b.Add(Uv(g.Uv1 ?? g.Uv0, s));
                }
            }
            for (int i = 0; i < triangles.Count; i += 3) { int two = turned ? 1 : 2; _i.Add(map[triangles[i]] - 1); _i.Add(map[triangles[i + two]] - 1); _i.Add(map[triangles[i + 3 - two]] - 1); }
        }
        static Vector2 Uv(Vec2[] u, int i) => u == null ? Vector2.zero : new Vector2(u[i].X, 1 - u[i].Y);
        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = _v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(_v); m.SetNormals(_n); m.SetColors(_c); m.SetUVs(0, _a); m.SetUVs(1, _b); m.SetTriangles(_i, 0); if (!_normals) m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        /// Level pieces of a water surface, one for every height, and one with whatever slopes.
        List<(Batch piece, bool flat)> Levels()
        {
            var d = new Dictionary<int, Batch>(); for (int i = 0; i + 2 < _i.Count; i += 3) { float a = _v[_i[i]].y, b = _v[_i[i + 1]].y, c = _v[_i[i + 2]].y, lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)); int k = hi - lo < 1 ? Mathf.RoundToInt((lo + hi) / 8) : int.MinValue; if (!d.TryGetValue(k, out Batch p)) d[k] = p = new Batch { Material = Material, _normals = _normals }; for (int j = 0; j < 3; j++) { int s = _i[i + j]; p._i.Add(p._v.Count); p._v.Add(_v[s]); p._n.Add(_n[s]); p._c.Add(_c[s]); p._a.Add(_a[s]); p._b.Add(_b[s]); } }
            var l = new List<(Batch, bool)>(); foreach (var p in d) l.Add((p.Value, p.Key != int.MinValue)); return l;
        }
        static string Key(RwMaterial m) => m.Texture + "|" + m.Lightmap + "|" + m.Color + "|" + m.UvAnimKey;
        public static List<Batch> World(List<RwMesh> sectors) { var d = new Dictionary<string, Batch>(); foreach (RwMesh g in sectors) foreach (var p in g.Parts) Of(d, p.Key).Add(g, p.Value, null); return new List<Batch>(d.Values); }
        /// "Thing": an object that is carried or stands about; one whose own light is black gets that of the scene. "Side" knows the parts that are stored inside out.
        public static List<Batch> Clump(RwClump c, bool rootIdentity = false, bool thing = false, System.Func<int, RwMaterial, int, Shells.Side> side = null)
        {
            var d = new Dictionary<string, Batch>(); Mat[] w = c.WorldFrames(rootIdentity);
            for (int i = 0; i < c.Atomics.Count; i++)
            {
                RwAtomic a = c.Atomics[i]; RwMesh g = c.Geometries[a.Geometry]; if (!a.Visible || g.Hook.Length > 0) continue; foreach (var p in g.Parts)
                {
                    bool lit = thing && g.Unlit && p.Key.Texture.Length > 0; Shells.Side s = side == null ? Shells.Side.AsStored : side(i, p.Key, p.Value.Count / 3); Batch b = Of(d, p.Key); if (s != Shells.Side.Outside) b.Add(g, p.Value, w[a.Frame], lit); if (s != Shells.Side.AsStored) b.Add(g, p.Value, w[a.Frame], lit, true);
                }
            }
            return new List<Batch>(d.Values);
        }
        static Batch Of(Dictionary<string, Batch> d, RwMaterial m) { string k = Key(m); if (!d.TryGetValue(k, out Batch b)) d[k] = b = new Batch { Material = m }; return b; }
        public static void Collect(List<Batch> l, string cpk, string dir, HashSet<(string, string, string)> to) { foreach (Batch b in l) { if (!string.IsNullOrEmpty(b.Material.Texture)) to.Add((cpk, dir, b.Material.Texture)); if (!string.IsNullOrEmpty(b.Material.Lightmap)) to.Add((cpk, dir, b.Material.Lightmap)); } }
        public void AddTo(Collision c) { for (int i = 0; i + 2 < _i.Count; i += 3) c.Add(_v[_i[i]], _v[_i[i + 1]], _v[_i[i + 2]]); }
        public sealed class Piece { public string Name; public Mesh Mesh; public Material Material; public bool Water, Flat, Normals; public string[] UvAnims; }
        public static List<Piece> Prepare(List<Batch> l, string cpk, string dir, Render.Kind kind, SceneLook look, LoadedTexture replacement = null)
        {
            var todo = new List<(Batch b, bool water, bool flat)>(); foreach (Batch b in l) { if (b.Triangles > 0 && (kind == Render.Kind.Water || kind == Render.Kind.Layer) && WaterFace.Is(System.IO.Path.GetFileNameWithoutExtension(b.Material.Texture ?? ""))) foreach (var p in b.Levels()) todo.Add((p.piece, true, p.flat)); else todo.Add((b, false, false)); }
            var pieces = new List<Piece>(todo.Count);
            foreach (var (b, water, flat) in todo)
            {
                if (b.Triangles == 0) continue; string n = b.Material.Texture.Length > 0 ? b.Material.Texture : "untextured"; Mesh mesh = b.Build(n);
                Material mat = Render.Material(replacement ?? Textures.Get(cpk, dir, b.Material.Texture), Textures.Get(cpk, dir, b.Material.Lightmap), b.Material.Color, kind, look);
                if ((kind == Render.Kind.Actor || kind == Render.Kind.Object || kind == Render.Kind.Water) && mat.GetFloat("_Cull") == 0 && Render.TwoLayers(b._v, b._i)) mat.SetFloat("_Cull", 2);
                pieces.Add(new Piece { Name = n, Mesh = mesh, Material = mat, Water = water, Flat = flat, Normals = b._normals, UvAnims = b.Material.UvAnims });
            }
            return pieces;
        }
        public static GameObject Instantiate(List<Piece> pieces, string name, Transform parent, Dictionary<string, RwUvAnim> uvDict = null)
        {
            var root = new GameObject(name); root.transform.SetParent(parent, false);
            UvAnimator animator = null;
            foreach (Piece p in pieces)
            {
                var o = new GameObject(p.Name); o.transform.SetParent(root.transform, false); o.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = o.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sharedMaterial = p.Material;
                WaterFace wf = p.Water ? o.AddComponent<WaterFace>() : null; wf?.Begin(p.Flat);
                if (uvDict != null && uvDict.Count > 0 && p.UvAnims != null && p.UvAnims.Length > 0)
                {
                    var bound = new List<RwUvAnim>();
                    foreach (string an in p.UvAnims) if (uvDict.TryGetValue(an, out RwUvAnim anim)) bound.Add(anim);
                    if (bound.Count > 0)
                    {
                        p.Material.SetVector("_Scroll", Vector4.zero);
                        if (animator == null) animator = root.AddComponent<UvAnimator>();
                        animator.Bind(p.Material, wf, bound); if (wf == null && FlowFace.Is(p.Name)) { var run = o.AddComponent<FlowFace>(); if (run.Begin(bound)) run.Apply(); else Object.Destroy(run); }
                    }
                }
            }
            return root;
        }
        public static GameObject Create(List<Batch> l, string name, Transform parent, string cpk, string dir, Render.Kind kind, SceneLook look, LoadedTexture replacement = null, Dictionary<string, RwUvAnim> uvDict = null) => Instantiate(Prepare(l, cpk, dir, kind, look, replacement), name, parent, uvDict);
    }

    /// Drives RenderWare RpUVAnim (.uva) transforms on scene/sky/water/title materials every frame.
    public sealed class UvAnimator : MonoBehaviour
    {
        static readonly int Row0Id = Shader.PropertyToID("_UvRow0"), Row1Id = Shader.PropertyToID("_UvRow1");
        sealed class Entry { public Material Material; public WaterFace Water; public List<RwUvAnim> Anims; }
        readonly List<Entry> _entries = new List<Entry>(); float _time;
        public int Count => _entries.Count; public float Elapsed => _time; public bool Drives(Material m) => _entries.Exists(e => e.Material == m);
        public void Bind(Material mat, WaterFace water, List<RwUvAnim> anims) { _entries.Add(new Entry { Material = mat, Water = water, Anims = anims }); Apply(_entries[_entries.Count - 1]); }
        void Apply(Entry e)
        {
            RwUvAnim.EvaluateUnity(e.Anims, _time, out float r0x, out float r0y, out float r0z, out float r1x, out float r1y, out float r1z);
            var r0 = new Vector4(r0x, r0y, r0z, 0); var r1 = new Vector4(r1x, r1y, r1z, 0);
            if (e.Material != null) { e.Material.SetVector(Row0Id, r0); e.Material.SetVector(Row1Id, r1); }
            e.Water?.SetUvTransform(r0, r1);
        }
        void Update() { if (_entries.Count == 0) return; _time += Time.deltaTime; for (int i = 0; i < _entries.Count; i++) Apply(_entries[i]); }
    }

    /// Drives original PAL4 sequence.xml water texture flipbooks (e.g. w0001..w0030 at 20 fps) on both plain and enhanced water materials.
    public sealed class SequenceAnimator : MonoBehaviour
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        sealed class Track { public List<Material> Targets; public List<WaterFace> Waters; public List<Texture2D> Frames; public float Fps; public int Last = -1; }
        readonly List<Track> _tracks = new List<Track>(); float _time;
        public int Count => _tracks.Count;
        public void Add(List<Material> targets, List<Texture2D> frames, float fps, List<WaterFace> waters = null)
        {
            if ((targets == null || targets.Count == 0) && (waters == null || waters.Count == 0) || frames == null || frames.Count < 2 || fps <= 0) return;
            if (targets != null) foreach (Material m in targets) if (m != null) m.SetVector("_Scroll", Vector4.zero);
            var tr = new Track { Targets = targets, Waters = waters, Frames = frames, Fps = fps }; _tracks.Add(tr); Apply(tr);
        }
        void Apply(Track tr)
        {
            int idx = Mathf.FloorToInt(_time * tr.Fps) % tr.Frames.Count;
            if (idx == tr.Last) return; tr.Last = idx; Texture2D tex = tr.Frames[idx];
            if (tr.Targets != null) for (int i = 0; i < tr.Targets.Count; i++) if (tr.Targets[i] != null) tr.Targets[i].SetTexture(MainTexId, tex);
            if (tr.Waters != null) for (int i = 0; i < tr.Waters.Count; i++) if (tr.Waters[i] != null) tr.Waters[i].SetTexture(tex);
        }
        void Update() { if (_tracks.Count == 0) return; _time += Time.deltaTime; for (int i = 0; i < _tracks.Count; i++) Apply(_tracks[i]); }
    }

    /// Triangle soup with a flat grid: highest floor lookup and wall push-out.
    public sealed class Collision
    {
        Vector3[] _t = new Vector3[768]; /* the room each piece takes, a little more: most questions end here */ Bounds2[] _box = new Bounds2[256]; uint[] _tone = new uint[256]; /* the colour that at least two corners share, 0 without */ int _n; struct Bounds2 { public float X0, X1, Z0, Z1, Y0, Y1; } readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>(Mixed.One); readonly float Cell; public Collision(float cell = 64) { Cell = cell; } public int Count => _n;
        static long Key(int x, int z) => (long)x << 32 | (uint)z;
        public void Add(RwClump c)
        {
            if (c == null) return; Mat[] w = c.WorldFrames();
            if (c.Atomics.Count > 0) foreach (RwAtomic a in c.Atomics) Add(c.Geometries[a.Geometry], w[a.Frame]); else foreach (RwMesh g in c.Geometries) Add(g, Mat.Identity);
        }
        void Add(RwMesh g, Mat m) { foreach (var p in g.Parts) for (int i = 0; i + 2 < p.Value.Count; i += 3) { int x = p.Value[i], y = p.Value[i + 1], z = p.Value[i + 2]; uint tone = 0; if (g.Colors != null) { uint a = g.Colors[x] | 0xff000000, b = g.Colors[y] | 0xff000000, c = g.Colors[z] | 0xff000000; tone = a == b || a == c ? a : b == c ? b : 0; } Add(Space.V(m.Point(g.Positions[x])), Space.V(m.Point(g.Positions[y])), Space.V(m.Point(g.Positions[z])), tone); } }
        public void Add(Vector3 a, Vector3 b, Vector3 c, uint tone = 0)
        {
            int id = _n++; if (id == _box.Length) { System.Array.Resize(ref _box, id * 2); System.Array.Resize(ref _t, id * 6); System.Array.Resize(ref _tone, id * 2); } _tone[id] = tone; _t[id * 3] = a; _t[id * 3 + 1] = b; _t[id * 3 + 2] = c; { float lx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), hx = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), ly = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), hy = Mathf.Max(a.y, Mathf.Max(b.y, c.y)), lz = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), hz = Mathf.Max(a.z, Mathf.Max(b.z, c.z)), more = 0.02f + 0.005f * (hx - lx + hy - ly + hz - lz); _box[id] = new Bounds2 { X0 = lx - more, X1 = hx + more, Y0 = ly - more, Y1 = hy + more, Z0 = lz - more, Z1 = hz + more }; } int x0 = F(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = F(Mathf.Max(a.x, Mathf.Max(b.x, c.x))), z0 = F(Mathf.Min(a.z, Mathf.Min(b.z, c.z))), z1 = F(Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { long k = Key(x, z); if (!_grid.TryGetValue(k, out List<int> l)) _grid[k] = l = new List<int>(); l.Add(id); }
        }
        int F(float v) => Mathf.FloorToInt(v / Cell);
        /// Every piece, for whoever needs to know where there is any.
        public IEnumerable<(Vector3 a, Vector3 b, Vector3 c)> Pieces() { for (int i = 0; i < _n * 3; i += 3) yield return (_t[i], _t[i + 1], _t[i + 2]); }
        /// Highest surface within [y-below, y+above].
        public bool Floor(Vector3 p, float above, float below, out float y) => Under(p, above, below, out y) >= 0;
        /// The colour of the piece that somebody stands on; it tells what the ground is made of.
        public uint Tone(Vector3 p, float above, float below) { int id = Under(p, above, below, out _); return id < 0 ? 0 : _tone[id]; }
        int Under(Vector3 p, float above, float below, out float y)
        {
            int best = -1; y = float.MinValue; if (!_grid.TryGetValue(Key(F(p.x), F(p.z)), out List<int> l)) return best;
            foreach (int id in l)
            {
                { ref Bounds2 q = ref _box[id]; if (p.x < q.X0 || p.x > q.X1 || p.z < q.Z0 || p.z > q.Z1 || q.Y0 > p.y + above || q.Y1 < p.y - below) continue; } Vector3 a = _t[id * 3], b = _t[id * 3 + 1], c = _t[id * 3 + 2]; float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-6f) continue;
                float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d, v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d; const float e = -0.002f; if (u < e || v < e || 1 - u - v < e) continue;
                float h = u * a.y + v * b.y + (1 - u - v) * c.y; if (h <= p.y + above && h >= p.y - below && h > y) { y = h; best = id; }
            }
            return best;
        }
        /// True when something stands between two points.
        public bool Blocks(Vector3 a, Vector3 b) { Vector3 d = b - a; float m = d.magnitude; return m > 0.01f && Count > 0 && Ray(a, d / m, m) < m - 0.01f; }
        /// The same for the eye: a wall seen from its back is not drawn and hides nothing.
        public bool Covers(Vector3 eye, Vector3 b) { Vector3 d = b - eye; float m = d.magnitude; return m > 0.01f && Count > 0 && Ray(eye, d / m, m, true) < m - 0.01f; }
        /// First hit of a ray, from either side of a triangle or only from its front. Distance is limited by max.
        public float Ray(Vector3 o, Vector3 d, float max, bool front = false)
        {
            float best = max; Vector3 end = o + d * Mathf.Min(max, 1e6f); float lx = Mathf.Min(o.x, end.x), hx = Mathf.Max(o.x, end.x), ly = Mathf.Min(o.y, end.y), hy = Mathf.Max(o.y, end.y), lz = Mathf.Min(o.z, end.z), hz = Mathf.Max(o.z, end.z); int x = F(o.x), z = F(o.z); float tx = Next(o.x, d.x, x), tz = Next(o.z, d.z, z), sx = Mathf.Abs(d.x) < 1e-6f ? float.MaxValue : Cell / Mathf.Abs(d.x), sz = Mathf.Abs(d.z) < 1e-6f ? float.MaxValue : Cell / Mathf.Abs(d.z), at = 0;
            for (int guard = 0; guard < 4096 && at <= best; guard++)
            {
                if (_grid.TryGetValue(Key(x, z), out List<int> l)) foreach (int id in l) { ref Bounds2 q = ref _box[id]; if (q.X0 > hx || q.X1 < lx || q.Z0 > hz || q.Z1 < lz || q.Y0 > hy || q.Y1 < ly) continue; float t = Hit(o, d, _t[id * 3], _t[id * 3 + 1], _t[id * 3 + 2], front); if (t >= 0 && t < best) best = t; }
                if (tx < tz) { at = tx; tx += sx; x += d.x > 0 ? 1 : -1; } else { at = tz; if (tz >= float.MaxValue) break; tz += sz; z += d.z > 0 ? 1 : -1; }
            }
            return best;
        }
        float Next(float o, float d, int cell) => Mathf.Abs(d) < 1e-6f ? float.MaxValue : ((d > 0 ? cell + 1 : cell) * Cell - o) / d;
        static float Hit(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, bool front)
        {
            Vector3 e = b - a, f = c - a, h = Vector3.Cross(d, f); float k = Vector3.Dot(e, h); if (Mathf.Abs(k) < 1e-9f || front && k < 0) return -1; k = 1 / k; Vector3 s = o - a; float u = k * Vector3.Dot(s, h); if (u < 0 || u > 1) return -1; Vector3 q = Vector3.Cross(s, e); float v = k * Vector3.Dot(d, q); return v < 0 || u + v > 1 ? -1 : k * Vector3.Dot(f, q);
        }
        /// Nearest distance from a point to any triangle, up to the radius.
        public bool Near(Vector3 p, float radius, out Vector3 closest)
        {
            closest = default; float best = radius * radius; bool hit = false; int x0 = F(p.x - radius), x1 = F(p.x + radius), z0 = F(p.z - radius), z1 = F(p.z + radius);
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) if (_grid.TryGetValue(Key(x, z), out List<int> l)) foreach (int id in l) { ref Bounds2 r = ref _box[id]; if (r.X0 > p.x + radius || r.X1 < p.x - radius || r.Z0 > p.z + radius || r.Z1 < p.z - radius || r.Y0 > p.y + radius || r.Y1 < p.y - radius) continue; Vector3 q = Closest(p, _t[id * 3], _t[id * 3 + 1], _t[id * 3 + 2]); float d = (q - p).sqrMagnitude; if (d < best) { best = d; closest = q; hit = true; } }
            return hit;
        }
        /// True for a figure standing in an area: next to its outline, or on or under a flat piece of it.
        public bool Holds(Vector3 feet, float radius) => Near(feet + Vector3.up * radius * 1.8f, radius, out _) || Floor(feet, 30, 30, out _);
        public Vector3 PushOut(Vector3 center, float radius)
        {
            for (int i = 0; i < 4; i++) { if (!Near(center, radius, out Vector3 q)) break; Vector3 d = center - q; d.y = 0; float m = d.magnitude; if (m < 1e-4f) break; float need = Mathf.Sqrt(Mathf.Max(0, radius * radius - (center.y - q.y) * (center.y - q.y))) - m; if (need <= 1e-3f) break; center += d / m * need; }
            return center;
        }
        public static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0 && d2 <= 0) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) return b; float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / Mathf.Max(1e-12f, d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) return c; float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / Mathf.Max(1e-12f, d2 - d6));
            float va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / Mathf.Max(1e-12f, d4 - d3 + (d5 - d6))); float s = va + vb + vc; if (Mathf.Abs(s) < 1e-12f) return a; return a + ab * (vb / s) + ac * (vc / s);
        }
    }
}
