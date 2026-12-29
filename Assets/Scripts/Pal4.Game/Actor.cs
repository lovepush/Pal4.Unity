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
        public static ActorModel Load(string id) { if (Cache.TryGetValue(id, out ActorModel m)) return m; try { m = new ActorModel(id); } catch (Exception e) { Debug.LogWarning($"actor {id}: {e.Message}"); m = null; } Cache[id] = m; return m; }
        // ---- worker thread half: parsing only
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, RwClump> ReadyModels = new System.Collections.Concurrent.ConcurrentDictionary<string, RwClump>(); static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ActionClip> ReadyClips = new System.Collections.Concurrent.ConcurrentDictionary<string, ActionClip>();
        static RwClump ReadModel(string id) { byte[] b = GameData.Read(Cpk(id), $"{Dir(id)}\\{File(id)}.dff"); if (b == null) throw new Exception("model missing"); RwClump c = RenderWare.ReadClump(b); /* whoever stands in the game is placed and turned by it: as in the original engine that takes the place of the own frame at the root, which lies crosswise in the coach, the horses and some beasts */ if (c.Frames.Count > 0) c.Frames[0].Local = Mat.Identity; return c; }
        static ActionClip ReadClip(string id, string action) { byte[] b = GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.anm"); return b == null ? null : new ActionClip { Name = action, Animation = RenderWare.ReadAnimation(b), Hold = -1 }.With(GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.amf"), GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.amd")).Struck(id); }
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
            public (Mesh mesh, Material[] mats, int rootBone, Bounds bounds) Build(string name)
            {
                int n = V.Count; var white = new Color32[n]; for (int i = 0; i < n; i++) white[i] = new Color32(255, 255, 255, 255);
                var m = new Mesh { name = name, indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, subMeshCount = Subs.Count };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, Uv); m.colors32 = white; m.boneWeights = W.ToArray(); m.bindposes = Bind;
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
                if (!matCache.TryGetValue(mk, out Material mat)) { mat = Render.Material(Textures.Get(Cpk(id), Dir(id) + "\\", rm.Texture), null, rm.Color, Render.Kind.Actor, SceneLook.Default); if (twoSidedCull) mat.SetFloat("_Cull", 2); matCache[mk] = mat; }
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
                    var m = new Mesh { name = id, indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, vertices = v, normals = nm, uv = uv, subMeshCount = g.Parts.Count }; var white = new Color32[n]; for (int i = 0; i < n; i++) white[i] = new Color32(255, 255, 255, 255); m.colors32 = white;
                    var mats = new Material[g.Parts.Count]; for (int p = 0; p < mats.Length; p++) { List<int> src = g.Parts[p].Value; var idx = new int[src.Count]; for (int i = 0; i < idx.Length; i += 3) { idx[i] = src[i]; idx[i + 1] = src[i + 2]; idx[i + 2] = src[i + 1]; } m.SetTriangles(idx, p); mats[p] = SharedMat(g.Parts[p].Key, Render.TwoLayers(v, src)); }
                    m.RecalculateBounds(); if (g.Leg) { Leg = _parts.Count; LegPart = 0; } if (g.Face) { Face = _parts.Count; FacePart = Mathf.Max(0, g.Parts.FindIndex(q => q.Key.Texture == g.FaceTexture)); }
                    if (fallbackFace < 0 && fallbackFaceTex != null) { int fp = g.Parts.FindIndex(q => q.Key.Texture.Equals(fallbackFaceTex, StringComparison.OrdinalIgnoreCase)); if (fp >= 0) { fallbackFace = _parts.Count; fallbackFacePart = fp; } }
                    _parts.Add((a.Frame, m, mats, false, -1, m.bounds));
                }
            }
            foreach (SkinGroup grp in skinGroups)
            {
                if (grp.V.Count == 0) continue; var built = grp.Build(id);
                if (grp.LegSub >= 0) { Leg = _parts.Count; LegPart = grp.LegSub; } if (grp.FaceSub >= 0) { Face = _parts.Count; FacePart = grp.FaceSub; }
                if (fallbackFace < 0 && grp.FallbackFaceSub >= 0) { fallbackFace = _parts.Count; fallbackFacePart = grp.FallbackFaceSub; }
                _parts.Add((0, built.mesh, built.mats, true, built.rootBone, built.bounds));
            }
            if (Face < 0 && fallbackFace >= 0) { Face = fallbackFace; FacePart = fallbackFacePart; }
            if (_parts.Count == 0) throw new Exception("no visible geometry"); if (top > 1) Height = top; float r = Clump.BindSphereRadius(); Radius = r > 0 ? r : Mathf.Max(15, Height * 0.35f);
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
            foreach (var p in _parts)
            {
                var o = new GameObject("mesh"); o.transform.SetParent(p.skin ? root : f[p.frame], false); Renderer r;
                if (p.skin) { var k = o.AddComponent<SkinnedMeshRenderer>(); k.sharedMesh = p.mesh; k.bones = bones; if (p.rootBone >= 0 && p.rootBone < bones.Length) k.rootBone = bones[p.rootBone]; k.localBounds = p.bounds; k.quality = SkinQuality.Bone4; k.updateWhenOffscreen = false; r = k; } else { o.AddComponent<MeshFilter>().sharedMesh = p.mesh; r = o.AddComponent<MeshRenderer>(); }
                r.sharedMaterials = p.materials; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; renderers.Add(r);
            }
            return f;
        }
        public ActionClip Clip(string action)
        {
            if (string.IsNullOrEmpty(action)) return null; if (_clips.TryGetValue(action, out ActionClip c)) return c;
            if (!ReadyClips.TryRemove((Id + "|" + action).ToLowerInvariant(), out c)) try { c = ReadClip(Id, action); } catch (Exception e) { Debug.LogWarning($"action {Id}/{action}: {e.Message}"); }
            _clips[action] = c; return c;
        }
    }
    public sealed class ActionClip
    {
        public struct PoseKey { public float Time; public Quaternion Q; public Vector3 P; }
        public string Name; public RwAnimation Animation; public float Hold = -1; public List<ActionEvent> Events = new List<ActionEvent>(); public Dictionary<string, Dictionary<string, string>> Details;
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
    public sealed class Actor : MonoBehaviour
    {
        public const float RunSpeed = 169.9f, WalkSpeed = RunSpeed * 0.4f; public ActorModel Model; public string Idle = "C01"; Transform[] _frames; readonly List<Renderer> _renderers = new List<Renderer>();
        ActionClip _clip; float _time, _blend, _blendLen = 0.2f; int _loops, _done, _endAt = -1; bool _scripted, _released, _ending, _stay, _posedHeld, _dirtyPose; Quaternion[] _fromQ; Vector3[] _fromP; int[] _keyHint; public string Action => _clip == null ? "" : _clip.Name; public float ActionTime => _time; public int ActionDone => _done; public bool Held { get; private set; }
        bool _culled; public bool Culled { get => _culled; set { if (_culled == value) return; _culled = value; if (!value) _dirtyPose = true; } }
        /// How fast the actions run; running hard is one and a half times as fast with quicker steps.
        public float Tempo = 1; public float Yaw; float _turnTo = float.NaN; Vector3? _target; float _speed; string _moveAction; public bool Moving => _target.HasValue; public bool Turning => !float.IsNaN(_turnTo); public bool Playing => _scripted || _loops != 0; public Func<Vector3, float?> Ground;
        public static Actor Create(string id, Transform parent, string name)
        {
            ActorModel m = ActorModel.Load(id); var o = new GameObject(name); o.transform.SetParent(parent, false); var a = o.AddComponent<Actor>(); a.Model = m; if (m != null) { a._frames = m.Instantiate(o.transform, a._renderers); int n = m.Clump.Hierarchy.Length; a._fromQ = new Quaternion[n]; a._fromP = new Vector3[n]; a._keyHint = new int[n]; if (m.Clip("C01") == null) a.Idle = m.Clip("Z01") != null ? "Z01" : ""; a.Play(a.Idle); } return a;
        }
        /// The marked point of the model with this name (hands, chest, ground), or null.
        public Transform Hook(string name) { if (Model == null || _frames == null) return null; foreach (RwAtomic x in Model.Clump.Atomics) if (Model.Clump.Geometries[x.Geometry].Hook.Equals(name, StringComparison.OrdinalIgnoreCase)) return _frames[x.Frame]; return null; }
        readonly Dictionary<(int, int), Material> _overrides = new Dictionary<(int, int), Material>();
        float _alpha = 1f; readonly Dictionary<Renderer, (Material[] orig, Material[] clones)> _alphaClones = new Dictionary<Renderer, (Material[], Material[])>();
        public float Alpha => _alpha;
        public Action MaterialsChanged;
        /// How much of the sun falls on somebody, where that is going, and the colour it gives (0: plain light).
        internal float Sun = -1, SunTo = 1; uint _tint; public uint Tinted => _tint; public void Tint(uint c) { if (c == 0) Sun = -1; if (c == _tint) return; _tint = c; foreach (Renderer r in _renderers) if (r != null) SceneSun.Tint(r, c); }
        void ApplySlotMaterial(int part, int slot, Material baseMat)
        {
            Renderer r = _renderers[part]; if (r == null) return;
            if (_alpha < 0.99f && _alphaClones.TryGetValue(r, out var entry))
            {
                if (slot < entry.orig.Length) entry.orig[slot] = baseMat;
                if (slot < entry.clones.Length && entry.clones[slot] != null && baseMat != null) entry.clones[slot].mainTexture = baseMat.mainTexture;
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
            if (string.IsNullOrEmpty(texture))
            {
                if (_overrides.TryGetValue(key, out Material oldMat)) { if (oldMat != null) Destroy(oldMat); _overrides.Remove(key); }
                ApplySlotMaterial(part, slot, orig[slot]);
                return;
            }
            LoadedTexture t = Textures.Get("palactor.cpk", Model.Id + "\\", texture); if (t == null || t.Texture == null) return;
            Material clone = new Material(orig[slot]) { mainTexture = t.Texture };
            if (_overrides.TryGetValue(key, out Material prev)) { if (prev != null) Destroy(prev); }
            _overrides[key] = clone;
            ApplySlotMaterial(part, slot, clone);
        }
        /// Fades the whole character (e.g. Wind Stealth / Fenggui Yunyin at 0.05 alpha) and restores original materials at >= 0.99.
        public void SetAlpha(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (Mathf.Approximately(_alpha, alpha)) return;
            _alpha = alpha;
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
                        c.SetFloat("_ZWrite", 0);
                        c.SetFloat("_Cutoff", 0.01f);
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
            c.Frames[0].Local = Mat.Identity; List<Batch.Piece> pieces = Batch.Prepare(Batch.Clump(c, false, kind == Render.Kind.Object), cpk, dir, kind, SceneLook.Default, string.IsNullOrEmpty(texture) ? null : Textures.Get(cpk, dir, texture)); Gloss.On(pieces, cpk, dir, model, texture); GameObject o = Batch.Instantiate(pieces, name, hand); Quaternion turn = Quaternion.AngleAxis(mirrored && left ? -90 : 90, Vector3.right); if (!left) turn = Quaternion.AngleAxis(180, Vector3.forward) * turn;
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
        /// Not drawn, but there all the same.
        internal void Unseen(bool on) { _unseen = on; Hide(); } bool _unseen, _close; void Hide() { foreach (Renderer r in _renderers) if (r != null) r.forceRenderingOff = _unseen || _close; }
        /// The camera stands right behind the head, before a gate that it cannot go through: a body would fill the whole picture.
        internal bool Close { get => _close; set { if (_close == value) return; _close = value; Hide(); } }
        public void ClearActionCompleted() => _done = 0;
        public void SeekAction(float time) { if (_clip == null) return; float len = Mathf.Max(0.01f, _clip.Animation.Duration); _time = time > 0 ? time % len : 0; if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); _dirtyPose = true; }
        public void Place(Vector3 p, float yaw) { transform.position = p; Face(yaw); _target = null; }
        public void Face(float yaw) { Yaw = Mathf.Repeat(yaw, 360); _turnTo = float.NaN; Stand(); transform.rotation = Space.Yaw(Yaw); }
        /// Turns on the spot with steps, as the original does: it plays the walk while it turns and stands still afterwards. In a battle the turn belongs to the blow and has none.
        public bool Steps = true; string _step; float _turnFrom, _turnBy, _turnTime, _turnLength, _stepPace = 1; public int Stepped { get; private set; } public bool Stepping => _step != null;
        public void Turn(float yaw)
        {
            yaw = Mathf.Repeat(yaw, 360); float by = Mathf.DeltaAngle(Yaw, yaw), far = Mathf.Abs(by); if (Turning && Mathf.Abs(Mathf.DeltaAngle(_turnTo, yaw)) < 0.5f) return; if (far < 0.5f) { Face(yaw); return; } _turnTo = yaw; _turnFrom = Yaw; _turnBy = by; _turnTime = 0; _turnLength = !Steps ? far / 480 : 0.15f + far / 300; if (!Steps || Moving || (_scripted && _loops <= 0) || Held || far < 8) return;
            string s = Model?.Clip("C02") != null ? "C02" : Model?.Clip("Z02") != null ? "Z02" : null; if (s == null || !Play(s)) return; _step = s; Stepped++; /* one step for every quarter */ _stepPace = Mathf.Clamp(Mathf.Max(1, Mathf.Round(far / 90)) * _clip.Animation.Duration / 2 / _turnLength, 0.6f, 2);
        }
        void Stand() { if (_step == null) return; bool own = !Playing && _clip != null && _clip.Name.Equals(_step, StringComparison.OrdinalIgnoreCase) && !Moving; _step = null; if (own) Play(Idle); }
        public void TurnTo(Vector3 p) { Vector3 d = p - transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) Turn(Space.YawOf(d)); }
        /// loops 0: repeat (free idle/walk when !scripted, or scripted loop until EndAction when scripted); -1: repeat or hold until ended; n: play n times, then idle.
        public bool Play(string action, int loops = 0, float blend = 0.2f, bool scripted = false)
        {
            if (Drawn && !scripted) Sheathe();
            ActionClip c = Model?.Clip(action); if (c == null) return false; if (!scripted && loops == 0 && c == _clip && !_scripted && _loops == 0) return true;
            if (_clip != null) { int[] h = Model.Clump.Hierarchy; for (int i = 0; i < h.Length; i++) { _fromQ[i] = _frames[h[i]].localRotation; _fromP[i] = _frames[h[i]].localPosition; } _blend = Mathf.Max(0, blend); _blendLen = Mathf.Max(0.01f, _blend); }
            _clip = c; _time = 0; _loops = loops; _scripted = scripted; _done = 0; _endAt = -1; _released = _ending = Held = _stay = _posedHeld = false; _dirtyPose = true; if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); return true;
        }
        /// Plays an action once and keeps its last picture.
        public bool Once(string action) { if (!Play(action, 1)) return false; _stay = true; return true; }
        /// Stands in the last picture of an action, as if it had been played before.
        public void Last(string action) { if (!Once(action)) return; _time = Mathf.Max(0.01f, _clip.Animation.Duration) - 0.0001f; _blend = 0; _done = 1; Held = true; _posedHeld = false; _dirtyPose = true; }
        public bool HasHold => _clip != null && _clip.Hold >= 0;
        public bool ReachedHoldOrEnd => (!_scripted && _loops == 0) || Held || _done > 0;
        public void Release() { _released = true; Held = false; _posedHeld = false; }
        /// Ends a scripted action at the end of its current pass. True when the actor is idle again.
        public bool End()
        {
            if (!_scripted && _loops == 0) return true;
            if (_clip == null) { Stop(); return true; }
            if (!_ending) { _ending = true; _endAt = _done + 1; if (Held) { if (_stay) { Stop(); return true; } Release(); } }
            if (_done >= _endAt) { Stop(); return true; }
            return false;
        }
        public void Stop() { _scripted = false; _loops = 0; _ending = false; _endAt = -1; _stay = false; Play(Idle); }
        /// Put down by a story, somebody of the place stands: C01, and Z01 where there is none.
        public void Rest() { Stop(); if (!Play("C01")) Play("Z01"); }
        public void MoveTo(Vector3 p, bool run) { _target = p; _speed = run ? RunSpeed : WalkSpeed; _moveAction = run ? "C03" : "C02"; _turnTo = float.NaN; if (!Play(_moveAction)) Play("C02"); }
        public void FinishMove() { if (_target.HasValue) { transform.position = _target.Value; _target = null; Play(Idle); } }
        public void CancelMove() => _target = null;

        /// Told when a foot comes down, true for the left one.
        public Action<bool> Foot; void Feet(float from, float to) { foreach (ActionEvent e in _clip.Events) if (e.Time > from && e.Time <= to && (e.Name == "fl" || e.Name == "fr")) Foot(e.Name == "fl"); }
        void Update()
        {
            float dt = Time.deltaTime;
            if (_target.HasValue)
            {
                Vector3 p = transform.position, d = _target.Value - p; d.y = 0; float m = d.magnitude, s = _speed * dt; if (m > 0.01f) { Yaw = Mathf.MoveTowardsAngle(Yaw, Space.YawOf(d), 900 * dt); transform.rotation = Space.Yaw(Yaw); }
                if (m <= s) { Vector3 e = _target.Value; float? g = Ground?.Invoke(e); if (g.HasValue) e.y = g.Value; transform.position = e; _target = null; Play(Idle); } else { p += d / m * s; float? g = Ground?.Invoke(p); p.y = g ?? Mathf.MoveTowards(p.y, _target.Value.y, s * 0.5f); transform.position = p; }
            }
            else if (Turning) { _turnTime += dt; Yaw = Mathf.Repeat(_turnFrom + _turnBy * Mathf.Clamp01(_turnTime / _turnLength), 360); if (_turnTime >= _turnLength) { Yaw = _turnTo; _turnTo = float.NaN; Stand(); } transform.rotation = Space.Yaw(Yaw); }
            if (_clip == null) return; float len = Mathf.Max(0.01f, _clip.Animation.Duration);
            if (!Held)
            {
                float was = _time; _time += dt * (_step != null && !Playing ? _stepPace : Tempo); if (Foot != null) Feet(was, Mathf.Min(_time, len));
                float holdAt = _loops == -1 && !_released && _clip.Hold >= 0 ? Mathf.Min(_clip.Hold, len) : -1;
                if (holdAt >= 0 && _time >= holdAt) { _time = holdAt; Held = true; _posedHeld = false; }
                else if (_time >= len && _stay && !_ending) { _time = len - 0.0001f; _done = 1; Held = true; _posedHeld = false; }
                else if (_time >= len)
                {
                    _done++;
                    if (_loops > 0 && _done >= _loops || Playing && _ending && _done >= _endAt || _loops == -1 && _released) Stop();
                    else { _time %= len; if (Foot != null) Feet(-1, _time); if (_keyHint != null) Array.Clear(_keyHint, 0, _keyHint.Length); }
                }
            }
            if (_culled && !_dirtyPose && !Moving && !Turning && !Playing) return;
            if (Held && _blend <= 0 && _posedHeld && !_dirtyPose) return;
            Pose(dt); _dirtyPose = false; if (Held && _blend <= 0) _posedHeld = true;
        }
        void Pose(float dt)
        {
            int[] h = Model.Clump.Hierarchy; ActionClip.PoseKey[][] tracks = _clip.Baked; if (tracks == null) return;
            float k = 1; if (_blend > 0) { _blend = Mathf.Max(0, _blend - dt); k = 1 - _blend / _blendLen; }
            int count = Mathf.Min(h.Length, tracks.Length);
            for (int i = 0; i < count; i++)
            {
                ActionClip.PoseKey[] tr = tracks[i]; if (tr.Length == 0) continue;
                Sample(tr, _time, ref _keyHint[i], out Quaternion q, out Vector3 p);
                if (k < 1) { q = Quaternion.Slerp(_fromQ[i], q, k); p = Vector3.Lerp(_fromP[i], p, k); }
                _frames[h[i]].SetLocalPositionAndRotation(p, q);
            }
        }
        static void Sample(ActionClip.PoseKey[] l, float time, ref int hint, out Quaternion q, out Vector3 p)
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
