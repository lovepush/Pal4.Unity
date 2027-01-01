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
        /// The degrees that make this turn, as the original takes them from a matrix: X and Z all the way round, Y a quarter to each side.
        public static Vector3 Degrees(Quaternion q) { Matrix4x4 m = Matrix4x4.Rotate(q); float y = Mathf.Asin(Mathf.Clamp(m.m20, -1, 1)); bool flat = Mathf.Abs(Mathf.Cos(y)) < 0.002f; return new Vector3(flat ? 0 : Mathf.Atan2(m.m21, m.m22), y, flat ? Mathf.Atan2(m.m01, m.m11) : Mathf.Atan2(-m.m10, m.m00)) * Mathf.Rad2Deg; }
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
        /// Solid things hide what is behind them. Neither veils of cloth nor light that adds up do.
        public static bool Solid(Material m) => m.GetFloat("_ZWrite") > 0.5f && m.renderQueue <= 2500;
        /// "Cover": what the surface shows of a picture with soft places, if somebody has looked.
        public static Material Material(LoadedTexture t, LoadedTexture light, uint color, Kind kind, SceneLook look, Cover cover = Cover.Unknown)
        {
            if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Scene"); var m = new Material(_shader); if (t != null) m.SetTexture(MainTex, t.Texture); int alpha = t == null ? 0 : t.Alpha; float a = (color >> 24) / 255f; if (kind == Kind.World && t != null) color |= 0xffffff; /* the original draws the ground with its textures and lights alone; the grey that its tool has left in the materials (0.59) is never used there, and would make skies and floors much too dark */
            if (light != null) { m.SetTexture("_LightTex", light.Texture); m.SetVector("_Saturation", look.Saturation); m.SetVector("_Lit", new Vector4(1, 0, 0, 1)); }
            m.SetColor("_Color", new Color((color & 255) / 255f, (color >> 8 & 255) / 255f, (color >> 16 & 255) / 255f, a)); if (a < 0.99f) { alpha = 2; cover = Cover.Unknown; } if (alpha != 2) cover = Cover.Unknown; else if (cover == Cover.Solid) alpha = 0; else if (cover == Cover.Holes) alpha = 1; if (kind == Kind.Actor || kind == Kind.Object) m.SetVector("_Lit", new Vector4(1, 0, 1, 0)); /* the original has nothing but full light from everywhere */ if (kind == Kind.Actor) m.SetFloat("_Person", 1);
            bool soft = kind == Kind.Actor && alpha == 2; if (soft) alpha = 1; // hair and cloth edges must keep writing depth; what is thinner is drawn in a pass of its own
            if (alpha == 1 && (kind == Kind.Glow || kind == Kind.Water)) alpha = 2; int queue = 2000; if (alpha == 1) { queue = 2450; m.SetFloat("_Cutoff", 0.35f); m.SetFloat("_Cull", 0); }
            else if (alpha == 2 || kind == Kind.Water || kind == Kind.Glow) { queue = kind == Kind.Water ? 2900 : 3000; m.SetFloat("_Cutoff", 0.01f); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", kind == Kind.Glow ? 1 : 10); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); }
            /* as in the original, whatever is not mere light writes its depth, or one would see its far side through it; the soft border of a solid thing is drawn after it, like that of people */ bool veil = cover == Cover.Veil; if (veil || cover == Cover.Edges) { m.SetFloat("_ZWrite", 1); if (!veil) { queue = 2470; m.SetFloat("_Cutoff", 0.5f); soft = true; } }
            if (kind == Kind.Layer || kind == Kind.World && alpha > 0) m.SetFloat("_Fade", 1); if (kind == Kind.Actor) m.SetFloat("_Cull", 0); if (kind == Kind.Sky) { queue = 1000 + (alpha > 0 ? 1 : 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0); } m.renderQueue = queue; m.SetShaderPassEnabled("Pal4Soft", soft);
            /* pure opaque surfaces skip alpha-clip and dither fade so Early-Z and texture-free depth passes stay active */
            if (alpha > 0 || kind == Kind.Layer) m.EnableKeyword("_PAL4_CLIP");
            if (veil || m.GetFloat("_ZWrite") < 0.5f) foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors" }) m.SetShaderPassEnabled(pass, false); /* what counts as something that touches */ m.SetShaderPassEnabled("Pal4Touch", (kind == Kind.Actor || kind == Kind.Object) && !veil && m.GetFloat("_ZWrite") > 0.5f); return m;
        }
        /// The arrows: where a leap ends and what a script points at (JDumy), where one can climb (OM01), the enemy that is chosen (OM03). They are no part of the place: as in the original they are in full light everywhere, and they throw no shade.
        public static bool IsMark(string model) { if (string.IsNullOrEmpty(model)) return false; string n = model.Substring(model.LastIndexOf('\\') + 1).TrimStart('@', '#'); foreach (string m in new[] { "JDumy", "OM01", "OM03" }) if (n.Equals(m, System.StringComparison.OrdinalIgnoreCase)) return true; return false; }
        public static void Plain(Material m) { m.SetFloat("_Plain", 1); m.SetShaderPassEnabled("Pal4Touch", false); m.SetShaderPassEnabled("ShadowCaster", false); }
        static readonly Dictionary<Material, Material> _fadeCache = new Dictionary<Material, Material>();
        /// A clip-enabled variant of an opaque material, used only inside the narrow distance-fade band.
        public static Material FadeOf(Material m) { if (m == null || m.IsKeywordEnabled("_PAL4_CLIP") || m.shader.name == "Pal4/Strands") return m; if (!_fadeCache.TryGetValue(m, out Material f) || f == null) { f = new Material(m); Heroes.Gaze(f, Vector2.zero, 0, true); f.EnableKeyword("_PAL4_CLIP"); _fadeCache[m] = f; } return f; }
        internal static void FollowFades() { foreach (var p in _fadeCache) AttireLook.Follow(p.Value, p.Key, true); }
        public static void ClearFadeCache() { foreach (Material f in _fadeCache.Values) if (f != null) Object.Destroy(f); _fadeCache.Clear(); }
    }

    /// The shine of polished things. A file beside the model (JQV_JQV1.eff) names a picture that the surface reflects, and how strongly.
    public static class Gloss
    {
        const string Cpk = "matfx.cpk", Home = "gamedata\\MatFX\\"; static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string dir, string name, float share, bool own)> Known = new System.Collections.Concurrent.ConcurrentDictionary<string, (string, string, float, bool)>(System.StringComparer.OrdinalIgnoreCase); static readonly int OwnId = Shader.PropertyToID("_EnvOwn"), EnvId = Shader.PropertyToID("_Env"), TexId = Shader.PropertyToID("_EnvTex");
        /// May run on any thread. The share is 0 for what does not shine; the files with other kinds of light in them (relief) belong to those.
        /// The arrows have relief and shine together: there the original multiplies what is reflected with the picture of the thing (its program: picture * (light + reflection * share)). The relief itself, made from the same smooth picture, is left out.
        static (string dir, string name, float share, bool own) Of(string cpk, string dir, string model, string picture)
        {
            if (string.IsNullOrEmpty(picture)) return default; return Known.GetOrAdd(cpk + "|" + dir + model + "_" + picture + ".eff", _ =>
            {
                try
                {
                    byte[] b = GameData.Read(cpk, dir + model + "_" + picture + ".eff"); if (b == null) return default; var r = new ByteReader(b); var w = new uint[8]; for (int i = 0; i < 8; i++) w[i] = r.U32(); r.Text(); string p = r.Text(); bool own = w[2] != 0 && w[4] == 0 && w[7] != 0 && Render.IsMark(model); float share = System.BitConverter.ToSingle(System.BitConverter.GetBytes(w[own ? 5 : 6]), 0);
                    if (w[0] != 0 || w[3] != 0 || !own && (w[2] != 0 || w[4] == 0) || !(share > 0 && share <= 4) || !p.StartsWith(Home, System.StringComparison.OrdinalIgnoreCase) || !GameData.Has(Cpk, p.Substring(Home.Length))) return default; p = p.Substring(Home.Length); int cut = p.LastIndexOf('\\') + 1; return (p.Substring(0, cut), p.Substring(cut), share, own);
                }
                catch (System.Exception e) when (!(e is System.OutOfMemoryException)) { Debug.LogWarning($"shine of {model}: {e.Message}"); return default; }
            });
        }
        public static void Collect(string cpk, string dir, string model, string picture, HashSet<(string, string, string)> to) { var g = Of(cpk, dir, model, picture); if (g.share > 0) to.Add((Cpk, g.dir, g.name)); }
        public static void On(Material m, string cpk, string dir, string model, string picture) { var g = Of(cpk, dir, model, picture); if (g.share <= 0 || m == null || !m.HasProperty(EnvId)) return; LoadedTexture t = Textures.Get(Cpk, g.dir, g.name); if (t?.Texture == null) return; m.SetTexture(TexId, t.Texture); m.SetFloat(EnvId, g.share); m.SetFloat(OwnId, g.own ? 1 : 0); }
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
        public void Add(RwMesh g, List<int> triangles, Mat? frame, bool turned = false)
        {
            var map = new int[g.Positions.Length];
            foreach (int s in triangles)
            {
                if (map[s] == 0)
                {
                    Vec3 p = g.Positions[s]; if (frame.HasValue) p = frame.Value.Point(p); _v.Add(Space.V(p)); map[s] = _v.Count; Vec3 n = g.Normals != null ? g.Normals[s] : new Vec3(0, 1, 0); _normals |= g.Normals != null; if (frame.HasValue) n = frame.Value.Dir(n); _n.Add(turned ? -Space.V(n) : Space.V(n));
                    uint c = g.Lit(s, Material); _c.Add(new Color32((byte)c, (byte)(c >> 8), (byte)(c >> 16), (byte)(c >> 24))); _a.Add(Uv(g.Uv0, s)); _b.Add(Uv(g.Uv1 ?? g.Uv0, s));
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
        /// The outer border of a ring goes as far as the mountains of the sky.
        Mesh Reach(string n, Mesh was)
        {
            Bounds box = was.bounds; float far = Mathf.Max(box.extents.x, box.extents.z); if (far < 15000) return was; Object.Destroy(was); for (int i = 0; i < _v.Count; i++) { Vector3 d = _v[i] - box.center; d.y = 0; if (d.magnitude > far * 0.96f) _v[i] += d * 0.078f; }
            /* and there it rises before their feet and thins out, as the original does it at the foot of the own mountain */ float rim = far * 1.03f, high = far * 0.1f; float low = float.MaxValue; int inner = -1; for (int i = 0; i < _v.Count; i++) { Vector3 d = _v[i] - box.center; d.y = 0; if (d.magnitude < low) { low = d.magnitude; inner = i; } } bool Out(int i) { Vector3 d = _v[i] - box.center; d.y = 0; return d.magnitude > rim; }
            var done = new HashSet<(int, int)>(); for (int i = 0, all = _i.Count; i + 2 < all; i += 3) for (int k = 0; k < 3; k++) { int p = _i[i + k], q = _i[i + (k + 1) % 3]; if (!Out(p) || !Out(q) || (_v[p] - _v[q]).sqrMagnitude < 1) continue; Vector3 m = _v[p] + _v[q]; if (!done.Add((Mathf.RoundToInt(m.x / 50), Mathf.RoundToInt(m.z / 50)))) continue; int s = _v.Count; foreach (int e in new[] { p, q }) for (int top = 0; top < 2; top++) { _v.Add(_v[e] + Vector3.up * (high * top)); _n.Add(_n[e]); _c.Add(_c[e]); Vector2 a = _a[e]; if (top == 1) a.y = _a[inner].y; _a.Add(a); _b.Add(a); } _i.AddRange(new[] { s, s + 1, s + 2, s + 2, s + 1, s + 3, s, s + 2, s + 1, s + 2, s + 3, s + 1 }); }
            return Build(n);
        }
        /// Level pieces of a water surface, one for every height, and one with whatever slopes.
        List<(Batch piece, bool flat)> Levels()
        {
            var d = new Dictionary<int, Batch>(); for (int i = 0; i + 2 < _i.Count; i += 3) { float a = _v[_i[i]].y, b = _v[_i[i + 1]].y, c = _v[_i[i + 2]].y, lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)); int k = hi - lo < 1 ? Mathf.RoundToInt((lo + hi) / 8) : int.MinValue; if (!d.TryGetValue(k, out Batch p)) d[k] = p = new Batch { Material = Material, _normals = _normals }; for (int j = 0; j < 3; j++) { int s = _i[i + j]; p._i.Add(p._v.Count); p._v.Add(_v[s]); p._n.Add(_n[s]); p._c.Add(_c[s]); p._a.Add(_a[s]); p._b.Add(_b[s]); } }
            var l = new List<(Batch, bool)>(); foreach (var p in d) l.Add((p.Value, p.Key != int.MinValue)); return l;
        }
        static string Key(RwMaterial m) => m.Texture + "|" + m.Lightmap + "|" + m.Color + "|" + m.UvAnimKey;
        public static List<Batch> World(List<RwMesh> sectors)
        {
            var d = new Dictionary<string, Batch>(); foreach (RwMesh g in sectors)
            {
                var from = new int[g.Parts.Count]; for (int i = 0; i < from.Length; i++) { Batch b = Of(d, g.Parts[i].Key); from[i] = b._i.Count; b.Add(g, g.Parts[i].Value, null); }
                foreach (var (part, at, above) in RenderWare.Covered(g)) { Batch b = Of(d, g.Parts[part].Key), over = Of(d, g.Parts[above].Key); if (b != over) (b._under ??= new List<(int, Batch)>()).Add((from[part] + at, over)); }
            }
            return new List<Batch>(d.Values);
        }
        /* where a triangle begins that lies exactly under one of another batch */ List<(int at, Batch over)> _under; /* for the tests */ public static int Bared;
        /// Leaves out what lies under a later piece of the same wall. The graphics card would draw now the one, now the other, depending on where the camera stands: beside the entrance to the forest of swords a strip of rock without the light of the night shone out.
        void Bare(string cpk, string dir)
        {
            if (_under == null) return; var hides = new Dictionary<Batch, bool>(); var gone = new HashSet<int>(); foreach (var (at, over) in _under) { if (!hides.TryGetValue(over, out bool h)) { LoadedTexture t = Textures.Get(cpk, dir, over.Material.Texture); hides[over] = h = over.Material.Color >> 24 > 251 && (t == null || t.Alpha == 0 || over.Shows(t, out _) == Cover.Solid); } if (h) gone.Add(at); }
            _under = null; if (gone.Count == 0) return; var rest = new List<int>(_i.Count); for (int i = 0; i + 2 < _i.Count; i += 3) if (!gone.Contains(i)) { rest.Add(_i[i]); rest.Add(_i[i + 1]); rest.Add(_i[i + 2]); } _i.Clear(); _i.AddRange(rest); Bared += gone.Count;
        }
        /// "Side" knows the parts that are stored inside out.
        public static List<Batch> Clump(RwClump c, bool rootIdentity = false, System.Func<int, RwMaterial, int, Shells.Side> side = null)
        {
            var d = new Dictionary<string, Batch>(); Mat[] w = c.WorldFrames(rootIdentity);
            for (int i = 0; i < c.Atomics.Count; i++)
            {
                RwAtomic a = c.Atomics[i]; RwMesh g = c.Geometries[a.Geometry]; if (!a.Visible || g.Hook.Length > 0) continue; foreach (var p in g.Parts)
                {
                    Shells.Side s = side == null ? Shells.Side.AsStored : side(i, p.Key, p.Value.Count / 3); Batch b = Of(d, p.Key); if (s != Shells.Side.Outside) b.Add(g, p.Value, w[a.Frame]); if (s != Shells.Side.AsStored) b.Add(g, p.Value, w[a.Frame], true);
                }
            }
            return new List<Batch>(d.Values);
        }
        /// The stone doors were painted only on the side from which they are seen first; all of their back has one dark spot of the picture. It gets the picture of the front.
        public static void Backs(List<Batch> l) { foreach (Batch b in l) b.Back(); }
        void Back()
        {
            var room = new float[6]; var paint = new float[6]; var side = new int[_i.Count / 3]; var great = new int[6]; var most = new float[6];
            for (int t = 0; t < side.Length; t++)
            {
                int i = _i[t * 3], j = _i[t * 3 + 1], k = _i[t * 3 + 2]; Vector3 n = Vector3.Cross(_v[j] - _v[i], _v[k] - _v[i]); float a = n.magnitude / 2; Vector3 m = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)); int x = m.x >= m.y && m.x >= m.z ? 0 : m.y >= m.z ? 1 : 2, s = side[t] = x * 2 + (n[x] < 0 ? 1 : 0); Vector2 u = _a[j] - _a[i], w = _a[k] - _a[i]; float p = Mathf.Abs(u.x * w.y - u.y * w.x) / 2; room[s] += a; paint[s] += p; if (p > most[s]) { most[s] = p; great[s] = t; }
            }
            for (int s = 0; s < 6; s++)
            {
                int o = s ^ 1; float all = 0; foreach (float r in room) all += r; if (room[s] < all * 0.2f || room[o] < room[s] * 0.6f || paint[o] <= 0 || paint[s] / room[s] > paint[o] / room[o] * 0.04f) continue; int x = s / 2, p = (x + 1) % 3, q = (x + 2) % 3, g = great[o] * 3; Vector3 A = _v[_i[g]], B = _v[_i[g + 1]] - A, C = _v[_i[g + 2]] - A; Vector2 ua = _a[_i[g]], ub = _a[_i[g + 1]] - ua, uc = _a[_i[g + 2]] - ua; float det = B[p] * C[q] - B[q] * C[p]; if (Mathf.Abs(det) < 1e-3f) continue;
                for (int t = 0; t < side.Length; t++) if (side[t] == s) for (int e = 0; e < 3; e++) { int i = _i[t * 3 + e]; Vector3 d = _v[i] - A; float h = (d[p] * C[q] - d[q] * C[p]) / det, f = (B[p] * d[q] - B[q] * d[p]) / det; Vector2 uv = ua + ub * h + uc * f; _v.Add(_v[i]); _n.Add(_n[i]); _c.Add(_c[i]); _b.Add(_b[i] == _a[i] ? uv : _b[i]); _a.Add(uv); _i[t * 3 + e] = _v.Count - 1; } Turned++;
            }
        }
        /* for the tests */ public static int Turned;
        static Batch Of(Dictionary<string, Batch> d, RwMaterial m) { string k = Key(m); if (!d.TryGetValue(k, out Batch b)) d[k] = b = new Batch { Material = m }; return b; }
        public static void Collect(List<Batch> l, string cpk, string dir, HashSet<(string, string, string)> to) { foreach (Batch b in l) { if (!string.IsNullOrEmpty(b.Material.Texture)) to.Add((cpk, dir, b.Material.Texture)); if (!string.IsNullOrEmpty(b.Material.Lightmap)) to.Add((cpk, dir, b.Material.Lightmap)); } }
        public void AddTo(Collision c) { for (int i = 0; i + 2 < _i.Count; i += 3) c.Add(_v[_i[i]], _v[_i[i + 1]], _v[_i[i + 2]]); }
        public sealed class Piece { public string Name; public Mesh Mesh; public Material Material; public bool Water, Flat, Normals; public string[] UvAnims; }
        /// What the triangles show of a picture with soft places. "Leafy": much of it is not there at all.
        Cover Shows(LoadedTexture t, out bool leafy)
        {
            leafy = false; if (t?.Map == null) return Cover.Unknown; foreach (Color32 c in _c) if (c.a < 250) return Cover.Unknown; var sums = new float[4]; for (int i = 0; i + 2 < _i.Count; i += 3) { int p = _i[i], q = _i[i + 1], r = _i[i + 2]; t.Map.Add(sums, Vector3.Cross(_v[q] - _v[p], _v[r] - _v[p]).magnitude / 2, _a[p].x, _a[p].y, _a[q].x, _a[q].y, _a[r].x, _a[r].y); }
            leafy = sums[0] > (sums[0] + sums[1] + sums[2] + sums[3]) * 0.2f; return AlphaMap.Of(sums);
        }
        /// How thick a model is at its thinnest, whatever way it lies in its file: across one of its larger faces, and without the few parts that stick out, like the guard of a sword.
        static float Thick(List<Batch> l)
        {
            var ways = new Dictionary<Vector3Int, Vector3>(); var parts = new List<(Vector3 mid, float size)>(); float all = 0;
            foreach (Batch b in l) for (int i = 0; i + 2 < b._i.Count; i += 3)
            {
                Vector3 p = b._v[b._i[i]], q = b._v[b._i[i + 1]], r = b._v[b._i[i + 2]], c = Vector3.Cross(q - p, r - p); float s = c.magnitude; if (s < 1e-5f) continue; parts.Add(((p + q + r) / 3, s)); all += s;
                /* both sides of a sheet are one way */ if (c.x < -0.01f * s || c.x < 0.01f * s && (c.y < -0.01f * s || c.y < 0.01f * s && c.z < 0)) c = -c; Vector3Int k = Vector3Int.RoundToInt(c / s * 6); ways.TryGetValue(k, out Vector3 w); ways[k] = w + c;
            }
            if (parts.Count == 0) return 10; var most = new List<Vector3>(ways.Values); most.Sort((x, y) => y.sqrMagnitude.CompareTo(x.sqrMagnitude)); if (most.Count > 16) most.RemoveRange(16, most.Count - 16); most.Add(Vector3.right); most.Add(Vector3.up); most.Add(Vector3.forward); float least = float.MaxValue; var line = new List<(float at, float size)>(parts.Count);
            foreach (Vector3 w in most)
            {
                /* the narrowest slice that holds nine tenths of the surface */ Vector3 n = w.normalized; line.Clear(); foreach (var p in parts) line.Add((Vector3.Dot(p.mid, n), p.size)); line.Sort((x, y) => x.at.CompareTo(y.at)); float held = 0; for (int a = 0, z = 0; z < line.Count; z++) { held += line[z].size; while (held - line[a].size >= all * 0.9f) held -= line[a++].size; if (held >= all * 0.9f) least = Mathf.Min(least, line[z].at - line[a].at); }
            }
            return least;
        }
        /// "AsIs": the picture alone says how it is drawn.
        public static List<Piece> Prepare(List<Batch> l, string cpk, string dir, Render.Kind kind, SceneLook look, LoadedTexture replacement = null, float grow = 1, bool asIs = false)
        {
            var todo = new List<(Batch b, bool water, bool flat)>(); foreach (Batch b in l) b.Bare(cpk, dir); foreach (Batch b in l) { if (b.Triangles > 0 && (kind == Render.Kind.Water || kind == Render.Kind.Layer) && WaterFace.Is(System.IO.Path.GetFileNameWithoutExtension(b.Material.Texture ?? ""))) foreach (var p in b.Levels()) todo.Add((p.piece, true, p.flat)); else todo.Add((b, false, false)); }
            var pieces = new List<Piece>(todo.Count); float thick = kind == Render.Kind.Object || kind == Render.Kind.Actor ? Thick(l) : 10;
            foreach (var (b, water, flat) in todo)
            {
                if (b.Triangles == 0) continue; string n = b.Material.Texture.Length > 0 ? b.Material.Texture : "untextured"; if ((kind == Render.Kind.Water || kind == Render.Kind.Layer) && b.Material.UvAnims != null && b.Material.UvAnims.Length > 0 && Haze.Is(n)) { Haze.Round(b._v, b._n, b._c, b._a, b._b, b._i); Haze.Soften(b._v, b._n, b._c, b._a, b._b, b._i, grow); } else if (kind == Render.Kind.Water && n.StartsWith("tk", System.StringComparison.OrdinalIgnoreCase)) Haze.Round(b._v, b._n, b._c, b._a, b._b, b._i); Mesh mesh = b.Build(n); LoadedTexture picture = replacement ?? Textures.Get(cpk, dir, b.Material.Texture);
                /* only water moves by itself where the original has given no movement: banks of clouds, plants and lava stay as they are */ bool runs = kind == Render.Kind.Water && water; if (picture != null) { bool across = !runs && (b.Material.UvAnims == null || b.Material.UvAnims.Length == 0), up = across; for (int i = 0; i < b._a.Count && (across || up); i++) { Vector2 at = b._a[i]; across &= at.x > -0.004f && at.x < 1.004f; up &= at.y > -0.004f && at.y < 1.004f; } picture.Once(across, up); }
                /* the bank of clouds around the mountain ended short of the far mountains, and the sheet below looked through the gap */ if (kind == Render.Kind.Water && n.Equals("bai", System.StringComparison.OrdinalIgnoreCase)) mesh = b.Reach(n, mesh);
                bool leafy = false, still = b.Material.UvAnims == null || b.Material.UvAnims.Length == 0; Cover cover = !asIs && still && !water && (kind == Render.Kind.World || kind == Render.Kind.Layer || kind == Render.Kind.Object) ? b.Shows(picture, out leafy) : Cover.Unknown; Material mat = Render.Material(picture, Textures.Get(cpk, dir, b.Material.Lightmap), b.Material.Color, kind, look, cover); /* bodies of the ground show only their outer side, plants on it both */ if (kind == Render.Kind.World && !leafy && (cover == Cover.Edges || cover == Cover.Veil) && mat.GetFloat("_ZWrite") > 0.5f) mat.SetFloat("_Cull", 2); if (runs) mat.SetVector("_Scroll", new Vector4(0.01f, 0.015f)); /* the parts of a sky lie one upon the other in the order of the file: far sheet, mountains, clouds */ if (kind == Render.Kind.Sky) { mat.renderQueue += Mathf.Min(pieces.Count, 40) * 2; /* painted mountains hide what lies behind them, such as the corners of a sheet of clouds */ if (n.StartsWith("yj", System.StringComparison.OrdinalIgnoreCase) && (picture == null || picture.Alpha == 0)) mat.SetFloat("_ZWrite", 1); }
                if ((kind == Render.Kind.Actor || kind == Render.Kind.Object || kind == Render.Kind.Water) && mat.GetFloat("_Cull") == 0 && Render.TwoLayers(b._v, b._i)) mat.SetFloat("_Cull", 2); mat.SetFloat("_Thick", thick);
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
        public static GameObject Create(List<Batch> l, string name, Transform parent, string cpk, string dir, Render.Kind kind, SceneLook look, LoadedTexture replacement = null, Dictionary<string, RwUvAnim> uvDict = null, float grow = 1, bool asIs = false) => Instantiate(Prepare(l, cpk, dir, kind, look, replacement, grow, asIs), name, parent, uvDict);
    }

    /// Clouds and mist that drift over a flat sheet. The picture moves, the sheet does not: where it ends the clouds were cut off in a straight line, which wide screens show all the more. Here they thin out before the end.
    public static class Haze
    {
        static readonly System.Text.RegularExpressions.Regex Names = new System.Text.RegularExpressions.Regex("^(yun|y\\d\\d$|baiyun)", System.Text.RegularExpressions.RegexOptions.IgnoreCase); public static bool Is(string texture) => Names.IsMatch(System.IO.Path.GetFileNameWithoutExtension(texture ?? ""));
        /// A sheet of clouds as wide as the land lies in a ring of painted mountains, but it is a rectangle: its corners looked out behind the peaks. It becomes round.
        public static void Round(List<Vector3> v, List<Vector3> n, List<Color32> c, List<Vector2> a, List<Vector2> b, List<int> t)
        {
            if (v.Count == 0) return; Bounds box = new Bounds(v[0], Vector3.zero); foreach (Vector3 p in v) box.Encapsulate(p); float far = Mathf.Min(box.extents.x, box.extents.z); if (far < 5000 || box.size.y > far * 0.05f) return; Vector3 mid = box.center; float Off(int i) => new Vector2(v[i].x - mid.x, v[i].z - mid.z).magnitude;
            var old = t.ToArray(); t.Clear(); var half = new Dictionary<(int, int), int>(); int Half(int x, int y) { var k = x < y ? (x, y) : (y, x); if (half.TryGetValue(k, out int m)) return m; m = v.Count; v.Add((v[x] + v[y]) / 2); n.Add((n[x] + n[y]).normalized); c.Add(Color32.Lerp(c[x], c[y], 0.5f)); a.Add((a[x] + a[y]) / 2); b.Add((b[x] + b[y]) / 2); half[k] = m; return m; }
            /* only what crosses the circle is made finer, so the border is smooth and the rest stays as it was */ float fine = far * 0.03f; void Cut(int x, int y, int z, int deep)
            {
                float xy = Vector3.Distance(v[x], v[y]), yz = Vector3.Distance(v[y], v[z]), zx = Vector3.Distance(v[z], v[x]), most = Mathf.Max(xy, Mathf.Max(yz, zx)); int inside = (Off(x) <= far ? 1 : 0) + (Off(y) <= far ? 1 : 0) + (Off(z) <= far ? 1 : 0); if (inside == 3) { t.Add(x); t.Add(y); t.Add(z); return; } if (most <= fine || deep == 0) { if (inside > 0) { t.Add(x); t.Add(y); t.Add(z); } return; }
                if (most == xy) { int m = Half(x, y); Cut(x, m, z, deep - 1); Cut(m, y, z, deep - 1); } else if (most == yz) { int m = Half(y, z); Cut(x, y, m, deep - 1); Cut(x, m, z, deep - 1); } else { int m = Half(z, x); Cut(x, y, m, deep - 1); Cut(m, y, z, deep - 1); }
            }
            for (int i = 0; i + 2 < old.Length; i += 3) Cut(old[i], old[i + 1], old[i + 2], 16);
        }
        /// "Grow": how much larger the sheet becomes; its picture goes on in the same size.
        public static void Soften(List<Vector3> v, List<Vector3> n, List<Color32> c, List<Vector2> a, List<Vector2> b, List<int> t, float grow)
        {
            if (v.Count == 0) return; Bounds all = new Bounds(v[0], Vector3.zero); foreach (Vector3 p in v) all.Encapsulate(p); float near = Mathf.Max(0.5f, all.size.magnitude * 0.002f);
            /* corners in the same place are one, and sheets that lie back to back count once */ var ids = new int[v.Count]; var at = new List<Vector3>(); for (int i = 0; i < v.Count; i++) { int k = at.FindIndex(p => (p - v[i]).sqrMagnitude < near * near); if (k < 0) { k = at.Count; at.Add(v[i]); } ids[i] = k; }
            var up = new int[at.Count]; for (int i = 0; i < up.Length; i++) up[i] = i; int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } var seen = new HashSet<(int, int, int)>(); var edges = new Dictionary<(int, int), int>();
            for (int i = 0; i + 2 < t.Count; i += 3) { int x = ids[t[i]], y = ids[t[i + 1]], z = ids[t[i + 2]]; if (x == y || y == z || x == z) continue; up[Top(x)] = Top(y); up[Top(y)] = Top(z); int lo = Mathf.Min(x, Mathf.Min(y, z)), hi = Mathf.Max(x, Mathf.Max(y, z)); if (!seen.Add((lo, x + y + z - lo - hi, hi))) continue; foreach (var (p, q) in new[] { (x, y), (y, z), (z, x) }) { var e = p < q ? (p, q) : (q, p); edges.TryGetValue(e, out int k); edges[e] = k + 1; } }
            var box = new Dictionary<int, Bounds>(); for (int i = 0; i < at.Count; i++) { int k = Top(i); if (box.TryGetValue(k, out Bounds q)) { q.Encapsulate(at[i]); box[k] = q; } else box[k] = new Bounds(at[i], Vector3.zero); }
            float Wide(Vector3 s) { float most = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), least = Mathf.Min(s.x, Mathf.Min(s.y, s.z)); return Mathf.Min(most, s.x + s.y + s.z - most - least); }
            if (grow > 1.001f)
            {
                var moved = new Vector3[v.Count]; var ua = new Vector2[v.Count]; var ub = new Vector2[v.Count]; var done = new bool[v.Count];
                for (int i = 0; i + 2 < t.Count; i += 3) { int x = t[i], y = t[i + 1], z = t[i + 2]; Vector3 e = v[y] - v[x], f = v[z] - v[x]; float ee = Vector3.Dot(e, e), ff = Vector3.Dot(f, f), ef = Vector3.Dot(e, f), det = ee * ff - ef * ef; if (det < 1e-3f) continue; foreach (int s in new[] { x, y, z }) { if (done[s]) continue; done[s] = true; Vector3 d = (v[s] - box[Top(ids[s])].center) * (grow - 1); float de = Vector3.Dot(d, e), df = Vector3.Dot(d, f), g = (de * ff - df * ef) / det, h = (df * ee - de * ef) / det; moved[s] = v[s] + d; ua[s] = a[s] + (a[y] - a[x]) * g + (a[z] - a[x]) * h; ub[s] = b[s] + (b[y] - b[x]) * g + (b[z] - b[x]) * h; } }
                for (int i = 0; i < v.Count; i++) if (done[i]) { v[i] = moved[i]; a[i] = ua[i]; b[i] = ub[i]; at[ids[i]] = moved[i]; } foreach (int k in new List<int>(box.Keys)) { Bounds q = box[k]; q.size *= grow; box[k] = q; }
            }
            var ends = new Dictionary<int, List<(Vector3 p, Vector3 q)>>(); foreach (var e in edges) if (e.Value == 1) { int k = Top(e.Key.Item1); if (!ends.TryGetValue(k, out var l)) ends[k] = l = new List<(Vector3, Vector3)>(); l.Add((at[e.Key.Item1], at[e.Key.Item2])); } if (ends.Count == 0) return;
            /* small enough triangles, so that every corner can say how much is left there */ var old = t.ToArray(); t.Clear(); var half = new Dictionary<(int, int), int>(); int Half(int x, int y) { var k = x < y ? (x, y) : (y, x); if (half.TryGetValue(k, out int m)) return m; m = v.Count; v.Add((v[x] + v[y]) / 2); n.Add((n[x] + n[y]).normalized); c.Add(Color32.Lerp(c[x], c[y], 0.5f)); a.Add((a[x] + a[y]) / 2); b.Add((b[x] + b[y]) / 2); half[k] = m; return m; }
            void Split(int x, int y, int z, float size, int deep) { float xy = Vector3.Distance(v[x], v[y]), yz = Vector3.Distance(v[y], v[z]), zx = Vector3.Distance(v[z], v[x]), most = Mathf.Max(xy, Mathf.Max(yz, zx)); if (most <= size || deep == 0) { t.Add(x); t.Add(y); t.Add(z); return; } if (most == xy) { int m = Half(x, y); Split(x, m, z, size, deep - 1); Split(m, y, z, size, deep - 1); } else if (most == yz) { int m = Half(y, z); Split(x, y, m, size, deep - 1); Split(x, m, z, size, deep - 1); } else { int m = Half(z, x); Split(x, y, m, size, deep - 1); Split(m, y, z, size, deep - 1); } }
            var part = new List<int>(); int first = v.Count; for (int i = 0; i + 2 < old.Length; i += 3) { int k = Top(ids[old[i]]); int from = v.Count; Split(old[i], old[i + 1], old[i + 2], Wide(box[k].size) * 0.07f, 13); for (int j = from; j < v.Count; j++) part.Add(k); }
            for (int i = 0; i < v.Count; i++) { int k = i < first ? Top(ids[i]) : part[i - first]; if (!ends.TryGetValue(k, out var l)) continue; float far = float.MaxValue; foreach (var (p, q) in l) { Vector3 d = q - p; far = Mathf.Min(far, Vector3.Distance(v[i], p + d * Mathf.Clamp01(Vector3.Dot(v[i] - p, d) / Mathf.Max(1e-4f, d.sqrMagnitude)))); } Color32 col = c[i]; col.a = (byte)Mathf.RoundToInt(col.a * Mathf.SmoothStep(0, 1, far / (Wide(box[k].size) * 0.2f))); c[i] = col; }
        }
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
