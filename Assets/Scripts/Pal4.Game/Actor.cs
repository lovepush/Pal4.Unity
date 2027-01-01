// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed class ActorModel
    {
        /* a name that begins with @ is a thing, not a person, and one with # is a creature of an effect, with its whole way */ static string Cpk(string id) => id[0] == '@' ? "palobject.cpk" : id[0] == '#' ? "effect.cpk" : "palactor.cpk"; static string Dir(string id) => id[0] == '@' ? id.Substring(1) : id[0] == '#' ? id.Substring(1, id.LastIndexOf('\\') - 1) : id; static string File(string id) => id[0] == '#' ? id.Substring(id.LastIndexOf('\\') + 1) : Dir(id); static readonly Dictionary<string, ActorModel> Cache = new Dictionary<string, ActorModel>(StringComparer.OrdinalIgnoreCase);
        public string Id; public RwClump Clump; readonly Dictionary<string, ActionClip> _clips = new Dictionary<string, ActionClip>(StringComparer.OrdinalIgnoreCase); readonly List<(int frame, Mesh mesh, Material[] materials, bool skin, int rootBone, Bounds bounds)> _parts = new List<(int, Mesh, Material[], bool, int, Bounds)>(); public float Height = 60, Radius = 15; public int Face { get; private set; } = -1; public int FacePart { get; private set; } public int Leg { get; private set; } = -1; public int LegPart { get; private set; }
        public Material[] PartMaterials(int part) => part >= 0 && part < _parts.Count ? _parts[part].materials : null;
        public int PartCount => _parts.Count;
        readonly List<(string texture, Material material)> _cloth = new List<(string, Material)>(); bool Person => Id[0] != '@' && Id[0] != '#';
        /// Takes over what the packs and settings say about cloth and metal.
        void Dress() { if (!Person) return; foreach (var c in _cloth) Dress(c.material, c.texture); Round(); } void Dress(Material m, string picture) { Heroes.Paint(m, Cpk(Id), Dir(Id) + "\\", Id, picture); AttireLook.On(m, Id, picture, Clump); Heroes.Eyes(m, Id, picture); }
        // ---- the same body with round edges (HeroShape.cs), worked out once and on another thread; until then the one of the original stands there
        /* 0: round, 1: the shape of the original with smooth light on it, for whoever wants the new light alone */ readonly Mesh[][] _round = new Mesh[2][]; readonly System.Threading.Tasks.Task<HeroShape.Body[]>[] _work = new System.Threading.Tasks.Task<HeroShape.Body[]>[2]; static readonly List<(ActorModel, int)> Shaping = new List<(ActorModel, int)>(); internal static double Longest; internal static int Rounded; internal static bool Shapes => Shaping.Count > 0;
        static int Kind => Visuals.HeroShape ? 0 : Visuals.HeroLight ? 1 : -1; internal Mesh Shape(int part) { int kind = Kind; Mesh[] l = kind < 0 || Heroes.Of(Id) == null ? null : _round[kind]; return l != null && l[part] != null ? l[part] : _parts[part].mesh; }
        void Round()
        {
            int kind = Kind; if (kind < 0 || _round[kind] != null || _work[kind] != null) return; HeroRule rule = Heroes.Of(Id); if (rule == null) return; var all = new HeroShape.Body[_parts.Count]; var skin = new bool[_parts.Count][]; for (int i = 0; i < all.Length; i++)
            {
                if (!_parts[i].skin) continue; Mesh m = _parts[i].mesh; Material[] mats = _parts[i].materials; var b = all[i] = new HeroShape.Body { V = m.vertices, N = m.normals, Uv = m.uv, W = m.boneWeights, Subs = new int[m.subMeshCount][] }; skin[i] = new bool[b.Subs.Length]; for (int s = 0; s < b.Subs.Length; s++) { b.Subs[s] = m.GetTriangles(s); skin[i][s] = _cloth.Exists(c => c.material == mats[s] && c.texture.Equals(rule.Face, StringComparison.OrdinalIgnoreCase)); }
            }
            _work[kind] = System.Threading.Tasks.Task.Run(() => Array.ConvertAll(all, b => b == null ? null : HeroShape.Round(b, skin[Array.IndexOf(all, b)], kind == 0 ? 0.014f : 0, b.Triangles == rule.Pieces ? rule.Straight : null, b.Triangles == rule.Pieces ? rule.Taut : null))); Shaping.Add((this, kind));
        }
        /// True when somebody has got a rounder body. Main thread, every frame.
        internal static bool TakeShapes()
        {
            for (int i = Shaping.Count - 1; i >= 0; i--)
            {
                var (m, kind) = Shaping[i]; if (!m._work[kind].IsCompleted) continue; Shaping.RemoveAt(i); var work = m._work[kind]; m._work[kind] = null; var round = m._round[kind] = new Mesh[m._parts.Count]; if (work.IsFaulted) { Debug.LogWarning("[hero] " + work.Exception.GetBaseException()); return false; } var clock = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < round.Length; k++)
                {
                    HeroShape.Body b = work.Result[k]; if (b == null) continue; Mesh was = m._parts[k].mesh; int n = b.V.Length; var o = new Mesh { name = was.name + (kind == 0 ? " round" : " smooth"), indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; var white = new Color32[n]; Array.Fill(white, new Color32(255, 255, 255, 255)); o.vertices = b.V; o.normals = b.N; o.uv = b.Uv; Woven(o, new List<Vector3>(b.V), new List<Vector3>(b.N)); o.colors32 = white; o.boneWeights = b.W; o.bindposes = was.bindposes; o.subMeshCount = b.Subs.Length; for (int s = 0; s < b.Subs.Length; s++) o.SetTriangles(b.Subs[s], s, false); o.bounds = was.bounds; round[k] = o; Debug.Log($"[hero] {m.Id}: {was.triangles.Length / 3} pieces, now {b.Triangles} with {n} corners");
                }
                Rounded++; Longest = Math.Max(Longest, clock.Elapsed.TotalMilliseconds); return true;
            }
            return false;
        }
        internal static void DressAll(IEnumerable<ActorModel> more) { var all = new HashSet<ActorModel>(Cache.Values); all.UnionWith(more); foreach (ActorModel m in all) if (m != null) m.Dress(); }
        /// Where the painted hair is, and the colour of the skin at the roots: whoever has strands goes without it (Bare).
        internal void Ground(List<StrandRule> rules, bool on, Vector3 root, Vector3 hide) { foreach (var c in _cloth) { List<StrandRule> l = rules.FindAll(r => r.Texture.Equals(c.texture, StringComparison.OrdinalIgnoreCase)); if (l.Count > 0) AttireLook.Under(c.material, on ? l : null, l[0].Fur ? hide : root); } Actor.Follow(); }
        int[] _feet; /// The frames of the ankle and of the tip of a foot. Beasts, floating ghosts and things have none.
        /* the tip has to hang on its own ankle: 柳梦璃 and 慕容紫英 carry the numbers of the two tips the other way round */ static readonly uint[] Tips = { 2001, 2002, 1026, 1080, 1024, 1078 };
        internal static int[] FeetOf(RwClump c) { int Of(uint id, int on) { for (int i = 0; i < c.Frames.Count; i++) if (c.Frames[i].HAnimId == id) { int k = on < 0 ? on : c.Frames[i].Parent; while (k >= 0 && k != on) k = c.Frames[k].Parent; if (k == on) return i; } return -1; } int Tip(int ankle) { if (ankle >= 0) foreach (uint id in Tips) { int i = Of(id, ankle); if (i >= 0) return i; } return -1; } int l = Of(1019, -1), r = Of(1073, -1); return new[] { l, Tip(l), r, Tip(r) }; }
        /* from the ankle to the tip as the model is made, left and right: whatever the feet do meanwhile */ Vector2 _long; internal Vector2 Long => _long;
        internal bool Foot(bool left, out int ankle, out int tip) { if (_feet == null) { _feet = FeetOf(Clump); Mat[] w = Clump.WorldFrames(); float Long(int from, int to) => from < 0 || to < 0 ? 0 : Vector3.Distance(Space.M(w[from]).GetColumn(3), Space.M(w[to]).GetColumn(3)); _long = new Vector2(Long(_feet[0], _feet[1]), Long(_feet[2], _feet[3])); } ankle = _feet[left ? 0 : 2]; tip = _feet[left ? 1 : 3]; return ankle >= 0 && tip >= 0; }
        public static ActorModel Load(string id) { if (Cache.TryGetValue(id, out ActorModel m)) return m; try { m = new ActorModel(id); } catch (Exception e) { Debug.LogWarning($"actor {id}: {e.Message}"); m = null; } Cache[id] = m; return m; }
        // ---- worker thread half: parsing only
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, RwClump> ReadyModels = new System.Collections.Concurrent.ConcurrentDictionary<string, RwClump>(); static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ActionClip> ReadyClips = new System.Collections.Concurrent.ConcurrentDictionary<string, ActionClip>();
        static RwClump ReadModel(string id) { byte[] b = GameData.Read(Cpk(id), $"{Dir(id)}\\{File(id)}.dff"); if (b == null) throw new Exception("model missing"); RwClump c = RenderWare.ReadClump(b); /* whoever stands in the game is placed and turned by it: as in the original engine that takes the place of the own frame at the root, which lies crosswise in the coach, the horses and some beasts */ if (c.Frames.Count > 0) c.Frames[0].Local = Mat.Identity; return c; }
        static ActionClip ReadClip(string id, string action) { byte[] b = GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.anm"); return b == null ? null : new ActionClip { Name = action, Animation = RenderWare.ReadAnimation(b), Hold = -1 }.With(GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.amf"), GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.amd")).Struck(id); }
        /// The ways to the ground and up again. Nobody of the original has an action that falls, only the party has one that lies there (Z12): the ways are made from its poses. A pack whose Z12 falls by itself keeps it.
        public const string Falls = "+falls", Sinks = "+sinks" /* from the knees */, Rises = "+rises", Kneels = "+kneels" /* and stays there */; /* for the tests: at once, as in the original */ internal static bool Plain;
        static ActionClip Made(string id, RwClump c, string action)
        {
            RwAnimation Of(string a) => ReadClip(id, a)?.Animation; RwAnimation lies = Of("Z12"), stand = Of("Z01"), weak = Of("Z11"); if (stand == null || weak == null || lies == null || !Collapse.Lies(c, stand, lies)) return null;
            return new ActionClip { Name = action, Animation = action == Falls ? Collapse.Fall(c, stand, Of("Z04"), weak, lies) : action == Sinks ? Collapse.Fall(c, weak, null, weak, lies) : Collapse.Rise(c, lies, weak, action == Rises ? stand : null) };
        }
        /// Makes them while the fight begins, so that nobody has to wait for it later.
        internal void Ahead()
        {
            if (!Person || _clips.ContainsKey(Falls)) return; string id = Id, k = (id + "|").ToLowerInvariant(); RwClump c = Clump;
            System.Threading.Tasks.Task.Run(() => { try { foreach (string a in new[] { Falls, Sinks, Rises, Kneels }) { if (ReadyClips.ContainsKey(k + a)) continue; ActionClip m = Made(id, c, a); if (m == null) return; ReadyClips[k + a] = m; } } catch (Exception e) when (!(e is OutOfMemoryException)) { /* it is told when the way is wanted */ } });
        }
        /// The second clothes of a member move as the first ones do, but the marks of the blows are missing in one of their actions (无影连剑诀): then those of the first clothes count, which lie at the same moments.
        internal static List<ActionEvent> Strikes(string model, string action, List<ActionEvent> own, float length)
        {
            string first = model == "102" ? "101" : model == "104" ? "103" : model == "107" ? "106" : null; if (first == null || own.Exists(e => e.Name.StartsWith("atk"))) return own; byte[] b = GameData.Read("palactor.cpk", $"{first}\\{action}.amf"); if (b == null) return own;
            List<ActionEvent> hers = ActionEvents.Read(b).FindAll(e => e.Name.StartsWith("atk") && e.Time < length); if (hers.Count == 0) return own; var all = new List<ActionEvent>(own); all.AddRange(hers); all.Sort((x, y) => x.Time.CompareTo(y.Time)); return all;
        }
        /// Reads a model, its textures and some actions ahead of time. Problems surface later on the main thread.
        public static void Prepare(string id, IEnumerable<string> actions)
        {
            try { string k = id.ToLowerInvariant(); RwClump c = ReadModel(id); foreach (RwMesh g in c.Geometries) foreach (var p in g.Parts) Textures.Prepare(Cpk(id), Dir(id) + "\\", p.Key.Texture); ReadyModels[k] = c; foreach (string a in actions) { ActionClip clip = ReadClip(id, a); if (clip != null) ReadyClips[k + "|" + a.ToLowerInvariant()] = clip; } } catch (Exception e) when (!(e is OutOfMemoryException)) { }
        }
        /// Forgets everyone except the given models; called between scenes.
        public static void Release(ICollection<string> keep) { var dead = new List<string>(); foreach (string k in Cache.Keys) if (!keep.Contains(k)) dead.Add(k); foreach (string k in dead) Cache.Remove(k); ReadyModels.Clear(); ReadyClips.Clear(); Textures.Release(k => { foreach (string p in keep) if (k.StartsWith("palactor.cpk|" + p + "\\")) return true; return false; }); }

        /// Combines skinned atomics that share compatible bind poses into a single multi-submesh SkinnedMeshRenderer.
        sealed class SkinGroup
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<BoneWeight> W = new List<BoneWeight>();
            public readonly List<Material> Mats = new List<Material>(); public readonly List<List<int>> Subs = new List<List<int>>(); readonly Dictionary<string, int> _subByKey = new Dictionary<string, int>();
            public readonly Matrix4x4[] Bind; public readonly bool[] Used; public readonly float[] BoneWeights; public int FaceSub = -1, FallbackFaceSub = -1, LegSub = -1;
            public SkinGroup(int bones) { Bind = new Matrix4x4[bones]; for (int i = 0; i < bones; i++) Bind[i] = Matrix4x4.identity; Used = new bool[bones]; BoneWeights = new float[bones]; }
            static bool Same(in Matrix4x4 a, in Matrix4x4 b)
            {
                return Mathf.Abs(a.m00 - b.m00) < 1e-3f && Mathf.Abs(a.m01 - b.m01) < 1e-3f && Mathf.Abs(a.m02 - b.m02) < 1e-3f && Mathf.Abs(a.m03 - b.m03) < 1e-3f &&
                       Mathf.Abs(a.m10 - b.m10) < 1e-3f && Mathf.Abs(a.m11 - b.m11) < 1e-3f && Mathf.Abs(a.m12 - b.m12) < 1e-3f && Mathf.Abs(a.m13 - b.m13) < 1e-3f &&
                       Mathf.Abs(a.m20 - b.m20) < 1e-3f && Mathf.Abs(a.m21 - b.m21) < 1e-3f && Mathf.Abs(a.m22 - b.m22) < 1e-3f && Mathf.Abs(a.m23 - b.m23) < 1e-3f;
            }
            public bool Compatible(Matrix4x4[] bind, bool[] used) { for (int i = 0; i < used.Length; i++) if (used[i] && Used[i] && !Same(Bind[i], bind[i])) return false; return true; }
            public int SubMesh(string key, Material mat, bool unique) { if (!unique && _subByKey.TryGetValue(key, out int idx)) return idx; idx = Subs.Count; Subs.Add(new List<int>()); Mats.Add(mat); if (!unique) _subByKey[key] = idx; return idx; }
            public (Mesh mesh, Material[] mats, int rootBone, Bounds bounds) Build(string name, bool person)
            {
                int n = V.Count; var white = new Color32[n]; for (int i = 0; i < n; i++) white[i] = new Color32(255, 255, 255, 255);
                var m = new Mesh { name = name, indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, subMeshCount = Subs.Count };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, Uv); if (person) Woven(m, V, N); m.colors32 = white; m.boneWeights = W.ToArray(); m.bindposes = Bind;
                for (int s = 0; s < Subs.Count; s++) m.SetTriangles(Subs[s], s);
                m.RecalculateBounds();
                int rootBone = -1; float bestW = 0;
                for (int i = 0; i < BoneWeights.Length; i++)
                {
                    if (BoneWeights[i] <= bestW || !Used[i]) continue;
                    Matrix4x4 b = Bind[i]; if (((Vector3)b.GetColumn(0)).sqrMagnitude < 1e-6f || ((Vector3)b.GetColumn(1)).sqrMagnitude < 1e-6f || ((Vector3)b.GetColumn(2)).sqrMagnitude < 1e-6f) continue;
                    bestW = BoneWeights[i]; rootBone = i;
                }
                Bounds bounds;
                if (rootBone >= 0)
                {
                    Matrix4x4 toRoot = Bind[rootBone]; Vector3 lo = Vector3.one * float.MaxValue, hi = -lo;
                    for (int i = 0; i < n; i++) { Vector3 q = toRoot.MultiplyPoint3x4(V[i]); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); }
                    bounds = new Bounds((lo + hi) * 0.5f, hi - lo);
                }
                else bounds = m.bounds;
                bounds.Expand(bounds.size * 0.6f + Vector3.one * 25f);
                return (m, Mats.ToArray(), rootBone, bounds);
            }
        }
        /// Each corner remembers where it was before the body moved: threads lie on the cloth and go with it (Pal4Fabric.hlsl).
        static void Woven(Mesh m, List<Vector3> at, List<Vector3> up) { m.SetUVs(5, at); m.SetUVs(6, up); }
        static Vector3[] ComputeNormals(Vector3[] v, List<KeyValuePair<RwMaterial, List<int>>> parts)
        {
            var nm = new Vector3[v.Length];
            foreach (var p in parts) { List<int> s = p.Value; for (int i = 0; i + 2 < s.Count; i += 3) { int i0 = s[i], i1 = s[i + 2], i2 = s[i + 1]; Vector3 fn = Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]); nm[i0] += fn; nm[i1] += fn; nm[i2] += fn; } }
            for (int i = 0; i < nm.Length; i++) { float m = nm[i].sqrMagnitude; nm[i] = m > 1e-12f ? nm[i] / Mathf.Sqrt(m) : Vector3.up; }
            return nm;
        }
        ActorModel(string id)
        {
            Id = id; Clump = ReadyModels.TryRemove(id.ToLowerInvariant(), out RwClump ready) ? ready : ReadModel(id); float top = 0; Mat[] world = Clump.WorldFrames();
            int boneCount = Clump.Hierarchy.Length; var skinGroups = new List<SkinGroup>(); var matCache = new Dictionary<string, Material>();
            int fallbackFace = -1, fallbackFacePart = 0; string fallbackFaceTex = id[0] == '@' || id[0] == '#' ? null : id + "_1";
            Material SharedMat(RwMaterial rm, bool twoSidedCull)
            {
                string mk = $"{rm.Texture}|{rm.Color}|{(twoSidedCull ? 2 : 0)}";
                if (!matCache.TryGetValue(mk, out Material mat)) { mat = Render.Material(Textures.Get(Cpk(id), Dir(id) + "\\", rm.Texture), null, rm.Color, Render.Kind.Actor, SceneLook.Default); if (twoSidedCull) mat.SetFloat("_Cull", 2); if (Render.IsMark(id)) Render.Plain(mat); matCache[mk] = mat; _cloth.Add((rm.Texture, mat)); if (Person) Dress(mat, rm.Texture); }
                return mat;
            }
            foreach (RwAtomic a in Clump.Atomics)
            {
                RwMesh g = Clump.Geometries[a.Geometry]; if (!a.Visible || g.Hook.Length > 0 || g.TriangleCount == 0) continue; int n = g.Positions.Length; var v = new Vector3[n]; var uv = new Vector2[n]; bool skin = g.BoneIndices != null && boneCount > 0;
                Vector3[] nm = g.Normals != null ? new Vector3[n] : null;
                for (int i = 0; i < n; i++) { v[i] = Space.V(g.Positions[i]); if (nm != null) nm[i] = Space.V(g.Normals[i]); if (g.Uv0 != null) uv[i] = new Vector2(g.Uv0[i].X, 1 - g.Uv0[i].Y); top = Mathf.Max(top, world[a.Frame].Point(g.Positions[i]).Y); }
                if (nm == null) nm = ComputeNormals(v, g.Parts);
                if (skin)
                {
                    var bind = new Matrix4x4[boneCount]; for (int i = 0; i < boneCount; i++) bind[i] = i < g.InverseBind.Length ? Space.M(g.InverseBind[i]) : Matrix4x4.identity;
                    var used = new bool[boneCount]; var weights = new BoneWeight[n];
                    for (int i = 0; i < n; i++)
                    {
                        int b0 = g.BoneIndices[i * 4], b1 = g.BoneIndices[i * 4 + 1], b2 = g.BoneIndices[i * 4 + 2], b3 = g.BoneIndices[i * 4 + 3];
                        float w0 = g.BoneWeights[i * 4], w1 = g.BoneWeights[i * 4 + 1], w2 = g.BoneWeights[i * 4 + 2], w3 = g.BoneWeights[i * 4 + 3];
                        weights[i] = new BoneWeight { boneIndex0 = b0, boneIndex1 = b1, boneIndex2 = b2, boneIndex3 = b3, weight0 = w0, weight1 = w1, weight2 = w2, weight3 = w3 };
                        if (w0 > 1e-4f && b0 < boneCount) used[b0] = true; if (w1 > 1e-4f && b1 < boneCount) used[b1] = true; if (w2 > 1e-4f && b2 < boneCount) used[b2] = true; if (w3 > 1e-4f && b3 < boneCount) used[b3] = true;
                    }
                    SkinGroup grp = null; foreach (SkinGroup c in skinGroups) if (c.Compatible(bind, used)) { grp = c; break; }
                    if (grp == null) { grp = new SkinGroup(boneCount); skinGroups.Add(grp); }
                    for (int i = 0; i < boneCount; i++) if (used[i]) { grp.Bind[i] = bind[i]; grp.Used[i] = true; }
                    int baseV = grp.V.Count;
                    for (int i = 0; i < n; i++)
                    {
                        grp.V.Add(v[i]); grp.N.Add(nm[i]); grp.Uv.Add(uv[i]); BoneWeight bw = weights[i]; grp.W.Add(bw);
                        if (bw.weight0 > 1e-4f && bw.boneIndex0 < boneCount) grp.BoneWeights[bw.boneIndex0] += bw.weight0;
                        if (bw.weight1 > 1e-4f && bw.boneIndex1 < boneCount) grp.BoneWeights[bw.boneIndex1] += bw.weight1;
                        if (bw.weight2 > 1e-4f && bw.boneIndex2 < boneCount) grp.BoneWeights[bw.boneIndex2] += bw.weight2;
                        if (bw.weight3 > 1e-4f && bw.boneIndex3 < boneCount) grp.BoneWeights[bw.boneIndex3] += bw.weight3;
                    }
                    int facePart = g.Face ? Mathf.Max(0, g.Parts.FindIndex(q => q.Key.Texture == g.FaceTexture)) : -1;
                    for (int p = 0; p < g.Parts.Count; p++)
                    {
                        RwMaterial rm = g.Parts[p].Key; bool two = Render.TwoLayers(v, g.Parts[p].Value); Material mat = SharedMat(rm, two);
                        bool isFace = g.Face && p == facePart && grp.FaceSub < 0, isLeg = g.Leg && p == 0 && grp.LegSub < 0;
                        bool isFallbackFace = !isFace && fallbackFaceTex != null && grp.FallbackFaceSub < 0 && rm.Texture.Equals(fallbackFaceTex, StringComparison.OrdinalIgnoreCase);
                        int sub = grp.SubMesh($"{rm.Texture}|{rm.Color}|{(two ? 2 : 0)}", mat, isFace || isFallbackFace || isLeg);
                        if (isFace) grp.FaceSub = sub; if (isFallbackFace) grp.FallbackFaceSub = sub; if (isLeg) grp.LegSub = sub;
                        List<int> src = g.Parts[p].Value, dst = grp.Subs[sub];
                        for (int i = 0; i + 2 < src.Count; i += 3) { dst.Add(baseV + src[i]); dst.Add(baseV + src[i + 2]); dst.Add(baseV + src[i + 1]); }
                    }
                }
                else
                {
                    var m = new Mesh { name = id, indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, vertices = v, normals = nm, uv = uv, subMeshCount = g.Parts.Count }; var white = new Color32[n]; for (int i = 0; i < n; i++) white[i] = new Color32(255, 255, 255, 255); m.colors32 = white; if (Person) Woven(m, new List<Vector3>(v), new List<Vector3>(nm));
                    var mats = new Material[g.Parts.Count]; for (int p = 0; p < mats.Length; p++) { List<int> src = g.Parts[p].Value; var idx = new int[src.Count]; for (int i = 0; i < idx.Length; i += 3) { idx[i] = src[i]; idx[i + 1] = src[i + 2]; idx[i + 2] = src[i + 1]; } m.SetTriangles(idx, p); mats[p] = SharedMat(g.Parts[p].Key, Render.TwoLayers(v, src)); }
                    m.RecalculateBounds(); if (g.Leg) { Leg = _parts.Count; LegPart = 0; } if (g.Face) { Face = _parts.Count; FacePart = Mathf.Max(0, g.Parts.FindIndex(q => q.Key.Texture == g.FaceTexture)); }
                    if (fallbackFace < 0 && fallbackFaceTex != null) { int fp = g.Parts.FindIndex(q => q.Key.Texture.Equals(fallbackFaceTex, StringComparison.OrdinalIgnoreCase)); if (fp >= 0) { fallbackFace = _parts.Count; fallbackFacePart = fp; } }
                    _parts.Add((a.Frame, m, mats, false, -1, m.bounds));
                }
            }
            foreach (SkinGroup grp in skinGroups)
            {
                if (grp.V.Count == 0) continue; var built = grp.Build(id, Person);
                if (grp.LegSub >= 0) { Leg = _parts.Count; LegPart = grp.LegSub; } if (grp.FaceSub >= 0) { Face = _parts.Count; FacePart = grp.FaceSub; }
                if (fallbackFace < 0 && grp.FallbackFaceSub >= 0) { fallbackFace = _parts.Count; fallbackFacePart = grp.FallbackFaceSub; }
                _parts.Add((0, built.mesh, built.mats, true, built.rootBone, built.bounds));
            }
            if (Face < 0 && fallbackFace >= 0) { Face = fallbackFace; FacePart = fallbackFacePart; }
            if (_parts.Count == 0) throw new Exception("no visible geometry"); if (top > 1) Height = top; float r = Clump.BindSphereRadius(); Radius = r > 0 ? r : Mathf.Max(15, Height * 0.35f); if (Person) Round();
        }
        public Transform[] Instantiate(Transform root, List<Renderer> renderers)
        {
            var f = new Transform[Clump.Frames.Count];
            for (int i = 0; i < f.Length; i++)
            {
                RwFrame s = Clump.Frames[i]; var t = new GameObject("f" + i).transform; f[i] = t; t.SetParent(s.Parent < 0 ? root : f[s.Parent], false); Matrix4x4 m = Space.M(s.Local); t.localPosition = m.GetColumn(3); Vector3 y = m.GetColumn(1), z = m.GetColumn(2), x = m.GetColumn(0);
                if (y.sqrMagnitude > 1e-8f && z.sqrMagnitude > 1e-8f) t.localRotation = Quaternion.LookRotation(z, y); t.localScale = new Vector3(x.magnitude * Mathf.Sign(Vector3.Dot(Vector3.Cross(y, z), x)), y.magnitude, z.magnitude);
            }
            var bones = new Transform[Clump.Hierarchy.Length]; for (int i = 0; i < bones.Length; i++) bones[i] = f[Clump.Hierarchy[i]];
            for (int part = 0; part < _parts.Count; part++)
            {
                var p = _parts[part]; var o = new GameObject("mesh"); o.transform.SetParent(p.skin ? root : f[p.frame], false); Renderer r;
                if (p.skin) { var k = o.AddComponent<SkinnedMeshRenderer>(); k.sharedMesh = Shape(part); k.bones = bones; if (p.rootBone >= 0 && p.rootBone < bones.Length) k.rootBone = bones[p.rootBone]; k.localBounds = p.bounds; k.quality = SkinQuality.Bone4; k.updateWhenOffscreen = false; r = k; } else { o.AddComponent<MeshFilter>().sharedMesh = p.mesh; r = o.AddComponent<MeshRenderer>(); }
                r.sharedMaterials = p.materials; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; renderers.Add(r);
            }
            return f;
        }
        public ActionClip Clip(string action)
        {
            if (string.IsNullOrEmpty(action) || Plain && action[0] == '+') return null; if (_clips.TryGetValue(action, out ActionClip c)) return c;
            if (!ReadyClips.TryRemove((Id + "|" + action).ToLowerInvariant(), out c)) try { c = action[0] == '+' ? Made(Id, Clump, action) : ReadClip(Id, action); } catch (Exception e) { Debug.LogWarning($"action {Id}/{action}: {e.Message}"); }
            _clips[action] = c; return c;
        }
    }
    public sealed class ActionClip
    {
        public struct PoseKey { public float Time; public Quaternion Q; public Vector3 P; }
        public string Name; public RwAnimation Animation; public float Hold = -1; public List<ActionEvent> Events = new List<ActionEvent>(); public Dictionary<string, Dictionary<string, string>> Details; bool? _marked; /// It tells when the feet come down. Only the walks of the party do.
        Gait _gait; bool _asked; /// How its feet meet the ground; null for everything that is no walk and no run.
        internal Gait Walk(RwClump c) { if (_asked) return _gait; _asked = true; if (Name == "C02" || Name == "C03" || Name == "Z02") try { _gait = Gait.Make(c, this); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"steps of {Name}: {e.Message}"); } return _gait; }
        public bool Marked => _marked ?? (_marked = Events.Exists(e => e.Name == "fl" || e.Name == "fr")).Value;
        PoseKey[][] _baked;
        public PoseKey[][] Baked
        {
            get
            {
                if (_baked != null || Animation == null) return _baked;
                var tracks = Animation.Tracks; var b = new PoseKey[tracks.Count][];
                for (int i = 0; i < tracks.Count; i++) { List<AnimKey> src = tracks[i]; var dst = new PoseKey[src.Count]; for (int k = 0; k < src.Count; k++) { AnimKey a = src[k]; dst[k] = new PoseKey { Time = a.Time, Q = Space.Q(a.X, a.Y, a.Z, a.W), P = Space.V(a.Pos) }; } b[i] = dst; }
                return _baked = b;
            }
        }
        public ActionClip With(byte[] events, byte[] details) { try { Events = ActionEvents.Read(events); Hold = ActionEvents.HoldTime(events); if (details != null) Details = ActionEvents.Details(details); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"events of {Name}: {e.Message}"); } return this; }
        internal ActionClip Struck(string model) { Events = ActorModel.Strikes(model, Name, Events, Animation?.Duration ?? float.MaxValue); return this; }
        public string Detail(string name, string key) => Details != null && Details.TryGetValue(name, out var d) && d.TryGetValue(key, out string v) ? v : "";
    }

    /// A player, NPC or monster: animation, turning, walking to a point.
    [DefaultExecutionOrder(10)] /* after whoever moves it */ public sealed class Actor : MonoBehaviour
    {
        public const float RunSpeed = 169.9f, WalkSpeed = RunSpeed * 0.4f; public ActorModel Model; public string Idle = "C01"; Transform[] _frames; readonly List<Renderer> _renderers = new List<Renderer>();
        ActionClip _clip; float _time, _blend, _blendLen = 0.2f; int _loops, _done, _endAt = -1; bool _scripted, _released, _ending, _stay, _posedHeld, _dirtyPose; Quaternion[] _fromQ; Vector3[] _fromP; int[] _keyHint; public string Action => _clip == null ? "" : _clip.Name; public float ActionTime => _time; public int ActionDone => _done; public bool Held { get; private set; }
        bool _culled; public bool Culled { get => _culled; set { if (_culled == value) return; _culled = value; if (!value) _dirtyPose = true; } }
        Footwork _work; float _share = 1; internal Footwork Work => _work ?? (_work = new Footwork(this)); internal Transform Frame(int i) => _frames[i];
        /// How fast the actions run; running hard is one and a half times as fast with quicker steps.
        public float Tempo = 1; public float Yaw; float _turnTo = float.NaN; Vector3? _target; float _speed; public bool Moving => _target.HasValue; public bool Turning => !float.IsNaN(_turnTo); public bool Playing => _scripted || _loops != 0; public Func<Vector3, float?> Ground;
        static readonly List<Actor> Living = new List<Actor>(); internal Strands Strands; internal Renderer Body { get; private set; } internal Transform Bone(int i) => _frames[Model.Clump.Hierarchy[i]];
        /// Hair and clothes of everybody as the settings and packs say now.
        internal static void Again() { Living.RemoveAll(a => a == null); ActorModel.DressAll(Living.ConvertAll(a => a.Model)); foreach (Actor a in Living.ToArray()) { Strands.On(a); a.Groom(); } Follow(); }
        // ---- one of the party with the look of a newer game (Heroes.cs)
        internal static List<Actor> All => Living; internal bool Hero { get; private set; } internal HeroLife Life; int _slot; Transform _waist; internal bool Seen => gameObject.activeInHierarchy && !_unseen && !_close;
        internal Transform Bone(uint id) { if (id == 0 || Model == null) return null; int i = Model.Clump.Frames.FindIndex(f => f.HAnimId == id); return i < 0 ? null : _frames[i]; }
        internal Vector3 Middle { get { if (_waist == null) _waist = Bone(1000u); return _waist != null ? _waist.position : transform.position + Vector3.up * (Height * 0.5f); } }
        /// Which part of the picture with the shadows is his, 0 for none.
        internal void Place(int slot) { if (_slot == slot) return; _slot = slot; Mark(); StrandsCame(); }
        internal void Parts(List<Renderer> into) { foreach (Renderer r in _renderers) if (r != null) into.Add(r); Renderer s = Strands == null ? null : Strands.Renderer; if (s != null) into.Add(s); }
        void Groom() { if (Model == null) return; Hero = Visuals.HeroLight && Heroes.Of(Model.Id) != null; if (!Hero) _slot = 0; Mark(); StrandsCame(); Reshape(); HeroLife.On(this); }
        /* another mesh is handed over after all that is drawn by hand (menus, small pictures) and just before the bones move the corners: one whose corners have not been moved yet cannot be drawn */ static bool _due, _hooked; void Reshape() { for (int i = 0; i < Model.PartCount && i < _renderers.Count; i++) if (_renderers[i] is SkinnedMeshRenderer k && k.sharedMesh != Model.Shape(i)) _due = true; if (!_due || _hooked) return; var all = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(); for (int i = 0; i < all.subSystemList.Length; i++) { if (all.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.PostLateUpdate)) continue; var s = new List<UnityEngine.LowLevel.PlayerLoopSystem>(all.subSystemList[i].subSystemList); s.Insert(0, new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(Actor), updateDelegate = HandOver }); all.subSystemList[i].subSystemList = s.ToArray(); _hooked = true; } UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(all); } static void HandOver() { if (!_due) return; _due = false; foreach (Actor a in Living) if (a != null && a.Model != null) a.Change(); } void Change() { for (int i = 0; i < Model.PartCount && i < _renderers.Count; i++) if (_renderers[i] is SkinnedMeshRenderer k && k.sharedMesh != Model.Shape(i)) { /* somebody who is hidden gets it when he appears: until then nobody works out his corners */ if (!k.gameObject.activeInHierarchy) { _due = true; continue; } int at = Fresh.FindIndex(q => q.k == k); Bounds b = at >= 0 ? Fresh[at].b : k.localBounds; if (at >= 0) Fresh.RemoveAt(at); k.sharedMesh = null; k.sharedMesh = Model.Shape(i); k.localBounds = b; k.updateWhenOffscreen = true; /* where its corners were before is known only for the other mesh */ k.skinnedMotionVectors = false; Fresh.Add((k, b, Time.frameCount + 2)); } } /* a body that has just got another mesh is worked out in any case, seen or not: otherwise the first picture would be drawn from the old one */ static readonly List<(SkinnedMeshRenderer k, Bounds b, int till)> Fresh = new List<(SkinnedMeshRenderer, Bounds, int)>(); internal static void Settle() { for (int i = Fresh.Count - 1; i >= 0; i--) if (Time.frameCount > Fresh[i].till) { var (k, b, _) = Fresh[i]; Fresh.RemoveAt(i); if (k != null) { k.updateWhenOffscreen = false; k.localBounds = b; k.skinnedMotionVectors = true; } } } internal static void Reshapes() { Living.RemoveAll(a => a == null); foreach (Actor a in Living) if (a.Model != null) a.Reshape(); }
        /* the pictures of a part that is not as the model has it, null for the usual one */ readonly Dictionary<(int, int), string> _shown = new Dictionary<(int, int), string>(); (int, int) FaceKey => (Model.Face, Model.FacePart);
        /// The face of this body alone, which can look around. Null as long as all bodies share one.
        internal Material FaceMaterial => Model != null && _overrides.TryGetValue(FaceKey, out Material m) ? m : null; internal void OwnFace() { _shown.TryGetValue(FaceKey, out string s); SwapPartTexture(Model.Face, Model.FacePart, s); } internal void Repose() => _dirtyPose = true;
        void Wear((int part, int slot) key, Material m)
        {
            _shown.TryGetValue(key, out string s); Material[] own = Model.PartMaterials(key.part); if (s == null) m.mainTexture = own[key.slot].mainTexture; else { Heroes.Paint(m, "palactor.cpk", Model.Id + "\\", Model.Id, s); AttireLook.Own(m, Model.Id, s); } if (key != FaceKey) return; HeroRule r = Heroes.Of(Model.Id); if (Life != null) Life.Face(s); else Heroes.Gaze(m, Vector2.zero, 0, r == null || !r.Shut(s));
        }
        /// Copies of the materials of a model (another face, half seen, in the distance) look like those they were made from.
        internal static void Follow()
        {
            Living.RemoveAll(a => a == null); foreach (Actor a in Living) { foreach (var o in a._overrides) { Material[] own = a.Model.PartMaterials(o.Key.Item1); if (own != null && o.Key.Item2 < own.Length) { AttireLook.Follow(o.Value, own[o.Key.Item2]); a.Wear(o.Key, o.Value); } } foreach (var c in a._alphaClones.Values) for (int i = 0; i < c.clones.Length; i++) AttireLook.Follow(c.clones[i], c.orig[i], true); } Render.FollowFades();
        }
        /// The strands can be drawn from now on: they get the light and what can be seen of the body.
        internal void StrandsCame() { Renderer r = Strands == null ? null : Strands.Renderer; if (r == null) return; SceneSun.Tint(r, Sign); Strands.Veil(_alpha < 0.99f ? _alpha : 1); r.forceRenderingOff = _unseen || _close; }
        public static Actor Create(string id, Transform parent, string name)
        {
            ActorModel m = ActorModel.Load(id); var o = new GameObject(name); o.transform.SetParent(parent, false); var a = o.AddComponent<Actor>(); a.Model = m; if (m != null) { a._frames = m.Instantiate(o.transform, a._renderers); a._low = new GameObject("low").transform; a._low.SetParent(o.transform, false); foreach (Transform f in a._frames) if (f.parent == o.transform) f.SetParent(a._low, false); int n = m.Clump.Hierarchy.Length; a._fromQ = new Quaternion[n]; a._fromP = new Vector3[n]; a._keyHint = new int[n]; if (m.Clip("C01") == null) a.Idle = m.Clip("Z01") != null ? "Z01" : ""; a.Play(a.Idle); foreach (Renderer r in a._renderers) if (r is SkinnedMeshRenderer k && (a.Body == null || k.sharedMesh.vertexCount > ((SkinnedMeshRenderer)a.Body).sharedMesh.vertexCount)) a.Body = k; Living.Add(a); Strands.On(a); a.Groom(); } return a;
        }
        /// The marked point of the model with this name (hands, chest, ground), or null.
        public Transform Hook(string name) { if (Model == null || _frames == null) return null; foreach (RwAtomic x in Model.Clump.Atomics) if (Model.Clump.Geometries[x.Geometry].Hook.Equals(name, StringComparison.OrdinalIgnoreCase)) return _frames[x.Frame]; return null; }
        readonly Dictionary<(int, int), Material> _overrides = new Dictionary<(int, int), Material>();
        float _alpha = 1f; readonly Dictionary<Renderer, (Material[] orig, Material[] clones)> _alphaClones = new Dictionary<Renderer, (Material[], Material[])>();
        public float Alpha => _alpha;
        public Action MaterialsChanged;
        /// How much of the sun falls on somebody, where that is going, and the colour it gives (0: plain light).
        internal float Sun = -1, SunTo = 1; uint _tint; public uint Tinted => _tint; public void Tint(uint c) { if (c == 0) Sun = -1; if (c == _tint) return; _tint = c; Mark(); StrandsCame(); }
        /* the highest bit of the mark: the painted hair is not drawn, strands are there in its place (Pal4Scene.shader) */ bool _bare; internal bool Bald => _bare; internal void Bare(bool on) { if (_bare == on) return; _bare = on; Mark(); } /* the party: a number of its own, which tells where the shadows are that it throws on itself (Pal4Hero.hlsl) */ uint Sign => Hero ? (_tint == 0 ? 0xffffff : _tint & 0xffffff) | (uint)(0x40 | _slot) << 24 : _tint == 0 ? 0 : _tint & 0xffffff | 0x7f000000; void Mark() { uint c = Sign; if (_bare) c |= 0x80000000; foreach (Renderer r in _renderers) if (r != null) SceneSun.Tint(r, c); }
        void ApplySlotMaterial(int part, int slot, Material baseMat)
        {
            Renderer r = _renderers[part]; if (r == null) return;
            if (_alpha < 0.99f && _alphaClones.TryGetValue(r, out var entry))
            {
                if (slot < entry.orig.Length) entry.orig[slot] = baseMat;
                if (slot < entry.clones.Length && entry.clones[slot] != null && baseMat != null) AttireLook.Follow(entry.clones[slot], baseMat, true);
                return;
            }
            Material[] cur = r.sharedMaterials;
            if (slot < cur.Length) { cur[slot] = baseMat; r.sharedMaterials = cur; }
            MaterialsChanged?.Invoke();
        }
        void SwapPartTexture(int part, int slot, string texture)
        {
            if (Model == null || part < 0 || part >= _renderers.Count) return; Renderer r = _renderers[part]; if (r == null) return; Material[] orig = Model.PartMaterials(part); if (orig == null || orig.Length == 0) return;
            slot = Mathf.Clamp(slot, 0, orig.Length - 1); var key = (part, slot);
            /* whoever looks around has a face of his own, also with the usual picture */ bool own = Life != null && key == FaceKey; if (string.IsNullOrEmpty(texture)) _shown.Remove(key);
            if (string.IsNullOrEmpty(texture) && !own)
            {
                if (_overrides.TryGetValue(key, out Material oldMat)) { if (oldMat != null) Destroy(oldMat); _overrides.Remove(key); }
                ApplySlotMaterial(part, slot, orig[slot]);
                return;
            }
            Material clone; if (string.IsNullOrEmpty(texture)) clone = new Material(orig[slot]); else { LoadedTexture t = Textures.Get("palactor.cpk", Model.Id + "\\", texture); if (t == null || t.Texture == null) return; _shown[key] = texture; clone = new Material(orig[slot]) { mainTexture = t.Texture }; }
            if (_overrides.TryGetValue(key, out Material prev)) { if (prev != null) Destroy(prev); }
            _overrides[key] = clone; Wear(key, clone);
            ApplySlotMaterial(part, slot, clone);
        }
        /// Fades the whole character (e.g. Wind Stealth / Fenggui Yunyin at 0.05 alpha) and restores original materials at >= 0.99.
        public void SetAlpha(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (Mathf.Approximately(_alpha, alpha)) return;
            _alpha = alpha; StrandsCame();
            if (_alpha >= 0.99f) { ClearAlphaClones(); MaterialsChanged?.Invoke(); return; }
            ApplyAlphaToRenderers();
            MaterialsChanged?.Invoke();
        }
        void ApplyAlphaToRenderers()
        {
            for (int p = 0; p < _renderers.Count; p++)
            {
                Renderer r = _renderers[p]; if (r == null) continue;
                if (!_alphaClones.TryGetValue(r, out var entry))
                {
                    Material[] src = r.sharedMaterials;
                    var origCopy = (Material[])src.Clone();
                    var clones = new Material[src.Length];
                    for (int s = 0; s < src.Length; s++)
                    {
                        Material m = src[s]; if (m == null) continue;
                        var c = new Material(m);
                        c.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        c.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

                        /* what has faded away altogether hides nothing */ c.SetFloat("_Cutoff", 0.002f); c.EnableKeyword("_PAL4_CLIP");
                        c.renderQueue = 3000;
                        c.SetShaderPassEnabled("Pal4Soft", false);
                        clones[s] = c;
                    }
                    entry = (origCopy, clones);
                    _alphaClones[r] = entry;
                    r.sharedMaterials = clones;
                }
                for (int s = 0; s < entry.clones.Length; s++)
                {
                    Material c = entry.clones[s]; if (c == null) continue;
                    if (c.HasProperty("_Color")) { Color col = c.GetColor("_Color"); col.a = _alpha; c.SetColor("_Color", col); }
                }
            }
        }
        void ClearAlphaClones()
        {
            if (_alphaClones.Count == 0) return;
            for (int p = 0; p < _renderers.Count; p++)
            {
                Renderer r = _renderers[p]; if (r == null || !_alphaClones.TryGetValue(r, out var entry)) continue;
                Material[] baseMats = Model != null && p < Model.PartCount ? Model.PartMaterials(p) : null;
                if (baseMats != null)
                {
                    var restored = (Material[])baseMats.Clone();
                    for (int s = 0; s < restored.Length; s++) if (_overrides.TryGetValue((p, s), out Material ov) && ov != null) restored[s] = ov;
                    r.sharedMaterials = restored;
                }
                else r.sharedMaterials = entry.orig;
            }
            foreach (var kv in _alphaClones) foreach (Material c in kv.Value.clones) if (c != null) Destroy(c);
            _alphaClones.Clear();
        }
        void OnDestroy()
        {
            Living.Remove(this);
            foreach (var kv in _alphaClones) foreach (Material c in kv.Value.clones) if (c != null) Destroy(c);
            _alphaClones.Clear();
            foreach (Material m in _overrides.Values) if (m != null) Destroy(m);
            _overrides.Clear();
        }
        /// Another face for a scene: a texture of the same model folder. Null brings the usual one back.
        public void Emotion(string texture) => SwapPartTexture(Model != null ? Model.Face : -1, Model != null ? Model.FacePart : 0, texture);
        /// A wounded leg: another texture from the folder of the model. Nothing brings the usual one back.
        public void Legs(string texture) => SwapPartTexture(Model != null ? Model.Leg : -1, Model != null ? Model.LegPart : 0, texture);
        /// Things given into a hand by a script; the same call with null takes them away.
        public void Carry(bool left, SceneObject thing, string effect, string kind)
        {
            foreach (string h in new[] { "hook_LHWeapon", "hook_RHWeapon" }) { Transform t = Hook(h) ?? transform; for (int i = t.childCount - 1; i >= 0; i--) if (t.GetChild(i).name == kind) Destroy(t.GetChild(i).gameObject); } Transform hand = Hook(left ? "hook_LHWeapon" : "hook_RHWeapon") ?? transform, tip = hand;
            if (thing != null) try
            {
                GameData.Split(thing.Directory, out string cpk, out string dir); byte[] b = GameData.Read(cpk, dir + thing.Model + ".dff"); if (b == null) Debug.LogWarning("nothing to carry: " + thing.Model); else { GameObject o = Grasp(left, RenderWare.ReadClump(b), kind, hand, cpk, dir, thing.Model, Render.Kind.Object, thing.Variant, false, thing.Scale); tip = o.transform.Find("tip") ?? o.transform; }
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"carrying {thing.Name}: {e.Message}"); }
            if (!string.IsNullOrEmpty(effect)) { EffectView e = EffectView.Create(effect, tip, tip.position, tip.rotation, 1); if (e != null) e.name = tip == hand ? kind : "glow"; }
        }
        /// A thing in a hand: its own "hook_hand" point meets the hand, turned as in the original engine. Its "hook_effect" point becomes the child "tip".
        static GameObject Grasp(bool left, RwClump c, string name, Transform hand, string cpk, string dir, string model, Render.Kind kind, string texture, bool mirrored, float scale)
        {
            Matrix4x4 grip = Matrix4x4.identity; int end = -1; foreach (RwAtomic x in c.Atomics) { string h = c.Geometries[x.Geometry].Hook; if (h.Equals("hook_hand", StringComparison.OrdinalIgnoreCase)) grip = Space.M(c.Frames[x.Frame].Local).inverse; else if (h.Equals("hook_effect", StringComparison.OrdinalIgnoreCase)) end = x.Frame; }
            c.Frames[0].Local = Mat.Identity; List<Batch.Piece> pieces = Batch.Prepare(Batch.Clump(c), cpk, dir, kind, SceneLook.Default, string.IsNullOrEmpty(texture) ? null : Textures.Get(cpk, dir, texture)); Gloss.On(pieces, cpk, dir, model, texture); GameObject o = Batch.Instantiate(pieces, name, hand); Quaternion turn = Quaternion.AngleAxis(mirrored && left ? -90 : 90, Vector3.right); if (!left) turn = Quaternion.AngleAxis(180, Vector3.forward) * turn;
            Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, turn, Vector3.one * scale) * grip; o.transform.localPosition = m.GetColumn(3); o.transform.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); o.transform.localScale = Vector3.one * scale;
            if (end >= 0) { Matrix4x4 t = Space.M(c.WorldFrames()[end]); var tip = new GameObject("tip").transform; tip.SetParent(o.transform, false); tip.localPosition = t.GetColumn(3); tip.localRotation = Quaternion.LookRotation(t.GetColumn(2), t.GetColumn(1)); } return o;
        }
        /// Puts a weapon into a hand. "Glows" are the trail of the blade and the spell in it, if there are any.
        public bool Hold(bool left, string weapon, string texture, bool mirrored, params string[] glows)
        {
            Transform hand = Hook(left ? "hook_LHWeapon" : "hook_RHWeapon"); if (hand == null || string.IsNullOrEmpty(weapon)) return false; Transform old = hand.Find("weapon"); if (old != null) { old.name = "old"; Destroy(old.gameObject); }
            try
            {
                const string cpk = "palweapon.cpk"; string dir = weapon + "\\"; byte[] b = GameData.Read(cpk, $"{dir}{weapon}.dff"); if (b == null) { Debug.LogWarning("weapon missing: " + weapon); return false; } _renderers.RemoveAll(r => r == null); RwClump c = RenderWare.ReadClump(b); GameObject o = Grasp(left, c, "weapon", hand, cpk, dir, weapon, Render.Kind.Actor, texture, mirrored, 1); _renderers.AddRange(o.GetComponentsInChildren<Renderer>()); EffectView.Glow.On(o, c, glows); if (_alpha < 0.99f) ApplyAlphaToRenderers(); return true;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"weapon {weapon}: {e.Message}"); return false; }
        }
        /// The story has let somebody draw the own weapon for a stance; as in the original it is put away again with the next step, turn or other action.
        public bool Drawn { get; private set; } public void Draw(Action<Actor> arm) { if (Drawn) return; arm(this); Drawn = true; }
        public void Sheathe() { if (!Drawn) return; Drawn = false; foreach (string h in new[] { "hook_LHWeapon", "hook_RHWeapon" }) { Transform hand = Hook(h), w = hand == null ? null : hand.Find("weapon"); if (w == null) continue; w.name = "old"; foreach (Renderer r in w.GetComponentsInChildren<Renderer>(true)) _renderers.Remove(r); w.gameObject.SetActive(false); Destroy(w.gameObject); } }
        /// Shows or hides what is held in the hands.
        public void Armed(bool on) { foreach (string h in new[] { "hook_LHWeapon", "hook_RHWeapon" }) { Transform t = Hook(h), w = t == null ? null : t.Find("weapon"); if (w != null) w.gameObject.SetActive(on); } }
        public bool Visible { get => gameObject.activeSelf; set => gameObject.SetActive(value); }
        public float Height => Model == null ? 60 : Model.Height;
        public float Radius => Model == null ? 15 : Model.Radius;
        /// From where to where somebody reaches before the camera, as far as the picture shows them. Measured at the bones: an action can carry them far from the place they belong to, and a shot may show no more than a hand.
        public bool Reach(Camera eye, ref float first, ref float last)
        {
            if (!Visible || !gameObject.activeInHierarchy || Model == null || _frames == null) return false; const float Thick = 12; Matrix4x4 to = eye.worldToCameraMatrix, flat = eye.projectionMatrix; bool any = false;
            foreach (int i in Model.Clump.Hierarchy) { Vector3 v = to.MultiplyPoint3x4(_frames[i].position); float z = -v.z; if (z <= eye.nearClipPlane || Mathf.Abs(v.x) - Thick > z / flat.m00 || Mathf.Abs(v.y) - Thick > z / flat.m11) continue; any = true; first = Mathf.Min(first, z); last = Mathf.Max(last, z); } return any;
        }
        /// Not drawn, but there all the same.
        internal void Unseen(bool on) { _unseen = on; Hide(); } bool _unseen, _close; void Hide() { foreach (Renderer r in _renderers) if (r != null) r.forceRenderingOff = _unseen || _close; StrandsCame(); }
        /// The camera stands right behind the head, before a gate that it cannot go through: a body would fill the whole picture.
        internal bool Close { get => _close; set { if (_close == value) return; _close = value; Hide(); } }
        public void ClearActionCompleted() => _done = 0;
        public void SeekAction(float time) { if (_clip == null) return; float len = Mathf.Max(0.01f, _clip.Animation.Duration); _time = time > 0 ? time % len : 0; if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); _dirtyPose = true; Work.Begin(_clip, _time); }
        public void Place(Vector3 p, float yaw) { transform.position = p; Face(yaw); _target = null; Stance.Anew(); }
        /* the ground that is seen: Stance.cs */ internal Func<SceneView> Stage; Stance _stance; internal Stance Stance => _stance ?? (_stance = new Stance(this)); Transform _low; /* where the feet belong, as it is drawn */ internal Vector3 Base => transform.position + Vector3.up * (_stance == null ? 0 : _stance.Now); internal void Sink(float by) { if (_low != null && _low.localPosition.y != by) _low.localPosition = new Vector3(0, by, 0); }
        /// Puts him somewhere without turning him.
        public void Put(Vector3 p) { transform.position = p; Stance.Anew(); }
        public void Face(float yaw) { Yaw = Mathf.Repeat(yaw, 360); _turnTo = float.NaN; Stand(); transform.rotation = Space.Yaw(Yaw); }
        /// Turns on the spot with steps, as the original does: it plays the walk while it turns and stands still afterwards. In a battle the turn belongs to the blow and has none.
        public bool Steps = true; string _step; float _turnFrom, _turnBy, _turnTime, _turnLength, _stepPace = 1; public int Stepped { get; private set; } public bool Stepping => _step != null;
        public void Turn(float yaw)
        {
            yaw = Mathf.Repeat(yaw, 360); float by = Mathf.DeltaAngle(Yaw, yaw), far = Mathf.Abs(by); if (Turning && Mathf.Abs(Mathf.DeltaAngle(_turnTo, yaw)) < 0.5f) return; if (far < 0.5f) { Face(yaw); return; } _turnTo = yaw; _turnFrom = Yaw; _turnBy = by; _turnTime = 0; _turnLength = !Steps ? far / 480 : 0.15f + far / 300; if (!Steps || Moving || (_scripted && _loops <= 0) || Held || far < 8) return;
            string s = Model?.Clip("C02") != null ? "C02" : Model?.Clip("Z02") != null ? "Z02" : null; if (s == null || !Play(s)) return; _step = s; Stepped++; /* one step for every quarter */ _stepPace = Mathf.Clamp(Mathf.Max(1, Mathf.Round(far / 90)) * _clip.Animation.Duration / 2 / _turnLength, 0.6f, 2);
        }
        /// The pose in which the place has put somebody: lying, sitting, on the knees. The first order of a story ends it, and whatever comes to its end after that leaves him standing (C01, or Z01 where there is none), as in the original.
        string _pose, _left; public void Begin(string pose) { if (Model?.Clip(pose) == null) return; if (!pose.Equals(Idle, StringComparison.OrdinalIgnoreCase)) _pose = pose; Idle = pose; Play(pose); }
        public void Rise() { if (_pose == null) return; _left = _pose; _pose = null; if (Model.Clip("C01") != null) Idle = "C01"; else if (Model.Clip("Z01") != null) Idle = "Z01"; }
        /// Still in the pose that he has been told to leave, with nothing to do.
        bool Leaves => _left != null && !_scripted && _loops == 0 && _step == null && !Moving && _clip != null && _clip.Name.Equals(_left, StringComparison.OrdinalIgnoreCase);
        /// A turn too small for a step ends the pose as well.
        public void Straighten() { if (Leaves) Play(Idle); }
        void Stand() { if (_step == null) return; bool own = !Playing && _clip != null && _clip.Name.Equals(_step, StringComparison.OrdinalIgnoreCase) && !Moving; _step = null; if (own) Play(Idle); }
        public void TurnTo(Vector3 p) { Vector3 d = p - transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) Turn(Space.YawOf(d)); }
        /// loops 0: repeat (free idle/walk when !scripted, or scripted loop until EndAction when scripted); -1: repeat or hold until ended; n: play n times, then idle.
        public bool Play(string action, int loops = 0, float blend = 0.2f, bool scripted = false)
        {
            if (Drawn && !scripted) Sheathe();
            ActionClip c = Model?.Clip(action); if (c == null) return false; if (!scripted && loops == 0 && c == _clip && !_scripted && _loops == 0) return true;
            if (_clip != null) { /* from the pose of the action, without what the body does by itself */ Life?.Undo(); int[] h = Model.Clump.Hierarchy; for (int i = 0; i < h.Length; i++) { _fromQ[i] = _frames[h[i]].localRotation; _fromP[i] = _frames[h[i]].localPosition; } _blend = Mathf.Max(0, blend); _blendLen = Mathf.Max(0.01f, _blend); Life?.Redo(); }
            _clip = c; _time = 0; _loops = loops; _scripted = scripted; _done = 0; _endAt = -1; _released = _ending = Held = _stay = _posedHeld = false; _dirtyPose = true; if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); Work.Begin(c, 0); return true;
        }
        /// Plays an action once, perhaps not from its beginning, and keeps its last picture.
        public bool Once(string action, float from = 0, float blend = 0.2f) { if (!Play(action, 1, blend)) return false; _stay = true; _time = from; return true; }
        /// Has fallen and lies on the ground.
        public bool Down => _clip != null && (_clip.Name == ActorModel.Falls || _clip.Name == ActorModel.Sinks) && _time > Collapse.Lands;
        /// Stands in the last picture of an action, as if it had been played before.
        public void Last(string action) { if (!Once(action)) return; _time = Mathf.Max(0.01f, _clip.Animation.Duration) - 0.0001f; _blend = 0; _done = 1; Held = true; _posedHeld = false; _dirtyPose = true; }
        public bool HasHold => _clip != null && _clip.Hold >= 0;
        public bool ReachedHoldOrEnd => (!_scripted && _loops == 0) || Held || _done > 0;
        public void Release() { _released = true; Held = false; _posedHeld = false; }
        /// Ends a scripted action at the end of its current pass. True when the actor is idle again.
        public bool End()
        {
            if (Leaves) _scripted = true; /* he gets up when this pass is over */ if (!_scripted && _loops == 0) return true;
            if (_clip == null) { Stop(); return true; }
            if (!_ending) { _ending = true; _endAt = _done + 1; if (Held) { if (_stay) { Stop(); return true; } Release(); } }
            if (_done >= _endAt) { Stop(); return true; }
            return false;
        }
        public void Stop() { _scripted = false; _loops = 0; _ending = false; _endAt = -1; _stay = false; Play(Idle); }
        /// Put down by a story, somebody of the place stands: C01, and Z01 where there is none.
        public void Rest() { Rise(); Stop(); if (!Play("C01")) Play("Z01"); }
        /// "Back": steps backwards with the eyes on what is in front, at the pace of the original.
        public const float BackSpeed = 45; bool _back; public void MoveTo(Vector3 p, bool run, bool back = false) { _target = p; _fly = false; _back = back; _speed = back ? BackSpeed : run ? RunSpeed : WalkSpeed; _turnTo = float.NaN; Stride(run); }
        /// Through the air as in the original: straight to a point at any height, at a pace of its own, and never drawn to the ground. The body looks there at once (the angle is taken from the whole way, its rise as well) and the wings go on when it has come.
        public const float FlySpeed = 69; bool _fly; public bool Flying => _fly && _target.HasValue;
        public void FlyTo(Vector3 p) { Vector3 d = (p - transform.position).normalized; float yaw = Mathf.Acos(Mathf.Clamp(d.z, -1, 1)) * Mathf.Rad2Deg; Face(d == Vector3.zero ? Yaw : d.x > 0 ? 360 - yaw : yaw); _target = p; _fly = true; _speed = FlySpeed; Play("C02"); }
        /// The steps of somebody who walks or runs. Most monsters have only those of a fight, one kind for both: a frog leaps with them. Without them it would glide over the ground.
        public bool Stride(bool run) => run && Play("C03") || Play("C02") || Play("Z02"); /* does it move its legs now? */ public bool Strides => Action == "C02" || Action == "C03" || Action == "Z02";
        /// How high the body is above the ground on which it stands, the middle of all bones.
        internal float Lift() { float all = 0, own = Base.y; foreach (int f in Model.Clump.Hierarchy) all += _frames[f].position.y - own; return all / Model.Clump.Hierarchy.Length; }
        public void FinishMove() { if (_target.HasValue) { transform.position = _target.Value; _target = null; Play(Idle); } }
        public void CancelMove() => _target = null;

        /// Told when a foot comes down, true for the left one.
        public Action<bool> Foot; void Feet(float from, float to) { foreach (ActionEvent e in _clip.Events) if (e.Time > from && e.Time <= to && (e.Name == "fl" || e.Name == "fr")) Foot(e.Name == "fl"); }
        /// Without marks for the steps a foot comes down where it has swung out to the front of the other one. Some walk with both feet behind the middle of the body.
        void Swing() { if (!Model.Foot(true, out _, out _) || !Model.Foot(false, out _, out _)) return; Vector2 feet = Ahead(); for (int k = 0; k < 2; k++) { float z = feet[k] - feet[1 - k]; if (z < 0) _swung[k] = 0; else if (_swung[k] >= 0 && z > 2 && z < _swung[k] - 0.05f) { _swung[k] = -1; Foot(k == 0); } else if (_swung[k] >= 0) _swung[k] = Mathf.Max(_swung[k], z); } } readonly float[] _swung = { -1, -1 };
        internal Vector2 Ahead() { float Of(bool left) { Model.Foot(left, out _, out int tip); return transform.InverseTransformPoint(_frames[tip].position).z; } return new Vector2(Of(true), Of(false)); }
        /// For the tests: the bones near the ground, seen from the body: right, up, ahead.
        internal string Low() { var l = new List<string>(); int[] h = Model.Clump.Hierarchy; for (int i = 0; i < h.Length; i++) { Vector3 q = transform.InverseTransformPoint(_frames[h[i]].position); if (q.y < 14) l.Add($"{i}/{Model.Clump.Frames[h[i]].HAnimId}^{Array.IndexOf(h, Model.Clump.Frames[h[i]].Parent)} {q.x:0.0} {q.y:0.0} {q.z:0.0}"); } return string.Join("; ", l); }
        /// Where a foot is that has just come down, where it points to, and half the length of what it leaves.
        internal bool Sole(bool left, out Vector3 at, out Vector2 way, out float half)
        {
            at = Base; way = Vector2.up; half = 0; if (Model == null || !Model.Foot(left, out int ankle, out int tip)) return false; Vector3 f = transform.forward, a = _frames[ankle].position, t = _frames[tip].position, d = t - a; float long_ = d.magnitude, size = transform.lossyScale.y, own = (left ? Model.Long.x : Model.Long.y) * size, whole = Mathf.Max(Model.Long.x, Model.Long.y) * size; if (own < 2 || whole > 30) return false; Vector2 to = new Vector2(d.x, d.z), ahead = new Vector2(f.x, f.z).normalized; float flat = to.magnitude;
            /* a foot that hangs down or is turned away by an odd action points to where the body looks */ way = flat > 0.4f * long_ && Vector2.Dot(to, ahead) > 0.5f * flat ? to / flat : ahead; /* both feet of somebody are alike, at a walk and at a run, though the bones of one may end sooner */ half = (whole + 3) / 2; float on = 1 + whole - own - half; at.x = t.x + way.x * on; at.z = t.z + way.y * on; return true;
        }
        void Update() { if (Life == null) { Act(); Stance.Step(Time.deltaTime); return; } Life.Undo(); Act(); Stance.Step(Time.deltaTime); if (!_culled) Life.Step(Time.deltaTime); }
        void Act()
        {
            float dt = Time.deltaTime;
            if (Flying) { Vector3 p = transform.position, to = _target.Value; float s = _speed * dt; if ((to - p).magnitude <= s) { transform.position = to; _target = null; } else transform.position = Vector3.MoveTowards(p, to, s); }
            else if (_target.HasValue)
            {
                Vector3 p = transform.position, d = _target.Value - p; d.y = 0; float m = d.magnitude, s = _speed * dt; if (m > 0.01f) { Yaw = Mathf.MoveTowardsAngle(Yaw, Space.YawOf(d) + (_back ? 180 : 0), 900 * dt); transform.rotation = Space.Yaw(Yaw); }
                if (m <= s) { Vector3 e = _target.Value; float? g = Ground?.Invoke(e); if (g.HasValue) e.y = g.Value; transform.position = e; _target = null; Play(Idle); } else { p += d / m * s; float? g = Ground?.Invoke(p); p.y = g ?? Mathf.MoveTowards(p.y, _target.Value.y, s * 0.5f); transform.position = p; }
            }
            else if (Turning) { _turnTime += dt; Yaw = Mathf.Repeat(_turnFrom + _turnBy * Mathf.Clamp01(_turnTime / _turnLength), 360); if (_turnTime >= _turnLength) { Yaw = _turnTo; _turnTo = float.NaN; Stand(); } transform.rotation = Space.Yaw(Yaw); }
            if (_clip == null) return; float len = Mathf.Max(0.01f, _clip.Animation.Duration), on = Work.Advance(_clip, _time, _loops == 0, dt, _step != null && !Playing ? _stepPace : Tempo, Turning, Flying);
            if (!Held)
            {
                float was = _time; _time += on; if (_time < 0) { /* backwards */ _time = Mathf.Repeat(_time, len); _done++; if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); if (Playing && _ending && _done >= _endAt) Stop(); } if (Foot != null && !Work.Tells) Feet(was, Mathf.Min(_time, len));
                float holdAt = _loops == -1 && !_released && _clip.Hold >= 0 ? Mathf.Min(_clip.Hold, len) : -1;
                if (holdAt >= 0 && _time >= holdAt) { _time = holdAt; Held = true; _posedHeld = false; }
                else if (_time >= len && _stay && !_ending) { _time = len - 0.0001f; _done = 1; Held = true; _posedHeld = false; }
                else if (_time >= len)
                {
                    _done++;
                    if (_loops > 0 && _done >= _loops || Playing && _ending && _done >= _endAt || _loops == -1 && _released) Stop();
                    else { _time %= len; if (Foot != null && !Work.Tells) Feet(-1, _time); if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); }
                }
            }
            if (_culled && !_dirtyPose && !Moving && !Turning && !Playing) return;
            if (Held && _blend <= 0 && _posedHeld && !_dirtyPose) return;
            Pose(dt); _dirtyPose = false; if (Work.Tells || Work.Rests) Work.Plant(_frames, _time, _share, dt, Foot); else { if (Foot != null && Moving && !_fly && !_clip.Marked) Swing(); _stance?.Feet(_frames, _share); } if (Held && _blend <= 0) _posedHeld = true;
        }
        void Pose(float dt)
        {
            int[] h = Model.Clump.Hierarchy; ActionClip.PoseKey[][] tracks = _clip.Baked; if (tracks == null) return;
            float k = 1; if (_blend > 0) { _blend = Mathf.Max(0, _blend - dt); k = 1 - _blend / _blendLen; } _share = k;
            int count = Mathf.Min(h.Length, tracks.Length);
            for (int i = 0; i < count; i++)
            {
                ActionClip.PoseKey[] tr = tracks[i]; if (tr.Length == 0) continue;
                Sample(tr, _time, ref _keyHint[i], out Quaternion q, out Vector3 p);
                if (k < 1) { q = Quaternion.Slerp(_fromQ[i], q, k); p = Vector3.Lerp(_fromP[i], p, k); }
                _frames[h[i]].SetLocalPositionAndRotation(p, q);
            }
        }
        internal static void Sample(ActionClip.PoseKey[] l, float time, ref int hint, out Quaternion q, out Vector3 p)
        {
            int n = l.Length, lo = hint;
            if (lo < 0 || lo >= n || l[lo].Time > time) lo = 0;
            if (lo + 1 < n && l[lo + 1].Time <= time)
            {
                if (lo + 2 < n && l[lo + 2].Time > time) lo++;
                else { int hi = n - 1; while (lo < hi) { int m = (lo + hi + 1) >> 1; if (l[m].Time <= time) lo = m; else hi = m - 1; } }
            }
            hint = lo; ActionClip.PoseKey a = l[lo]; q = a.Q; p = a.P;
            if (lo + 1 < n) { ActionClip.PoseKey b = l[lo + 1]; float s = b.Time - a.Time; if (s > 1e-6f) { float t = Mathf.Clamp01((time - a.Time) / s); q = Quaternion.Slerp(q, b.Q, t); p = Vector3.Lerp(p, b.P, t); } }
        }
    }
}
