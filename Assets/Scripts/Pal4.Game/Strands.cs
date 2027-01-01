// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Hair and fur made of single strands, moved by the graphics card (Pal4Strands.compute) and drawn by Pal4Strands.shader. Which pictures show hair is told by packs (actor/hair). As long as a body has strands its painted sheets of hair and fringes of fur are not drawn at all; the skull below the hair shows as dark skin at the roots, and a pelt as the bare hide below its fur.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    /// Corners without a place, the same for all bodies: first those of the skull, then two for each knot of each strand. The graphics card finds their places by their numbers.
    static class StrandMesh
    {
        public static readonly float[] Parts = { 1, 0.36f, 0.12f }; public static readonly int[] Knots = { 20, 12, 7 }, /* fur is short */ FurKnots = { 9, 6, 4 }; const int Block = 4096; static readonly Dictionary<(int, int, int), Mesh> Known = new Dictionary<(int, int, int), Mesh>(); static readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int, int), Lazy<int[]>> Corners = new System.Collections.Concurrent.ConcurrentDictionary<(int, int, int), Lazy<int[]>>();
        static int Blocks(int strands, int part) => strands == 0 ? 0 : (Mathf.CeilToInt(strands * Parts[part]) + 2 + Block - 1) / Block; static (int, int, int) Key(int hairs, int furs, int part) => (Blocks(hairs, part), Blocks(furs, part), part);
        /// The number of the first corner of fur: it comes behind all hair.
        public static int FurFrom(int hairs, int part) => StrandGrowth.Skull.Count + Blocks(hairs, part) * Block * Knots[part] * 2;
        /// How many strands find room.
        public static int Room(int strands, int part) => Blocks(strands, part) * Block;
        static int[] Make((int hair, int fur, int part) key)
        {
            int n = key.hair * Block, k = Knots[key.part], n2 = key.fur * Block, k2 = FurKnots[key.part], e = 0, first = StrandGrowth.Skull.Count, round = StrandGrowth.Skull.Round; var t = new int[round * StrandGrowth.Skull.High * 6 + (n * (k - 1) + n2 * (k2 - 1)) * 6]; void Four(int a, int b, int c, int d) { t[e++] = a; t[e++] = b; t[e++] = c; t[e++] = c; t[e++] = b; t[e++] = d; }
            for (int y = 0; y < StrandGrowth.Skull.High; y++) for (int x = 0; x < round; x++) Four(y * round + x, y * round + (x + 1) % round, (y + 1) * round + x, (y + 1) * round + (x + 1) % round); void All(int from, int many, int knots) { for (int s = 0; s < many; s++) for (int i = 0; i + 1 < knots; i++) { int c = from + (s * knots + i) * 2; Four(c, c + 1, c + 2, c + 3); } } All(first, n, k); All(first + n * k * 2, n2, k2); return t;
        }
        /// Any thread.
        public static void Prepare(int hairs, int furs) { for (int i = 0; i < Parts.Length; i++) { var key = Key(hairs, furs, i); _ = Corners.GetOrAdd(key, q => new Lazy<int[]>(() => Make(q))).Value; } }
        public static Mesh Of(int hairs, int furs, int part)
        {
            var key = Key(hairs, furs, part); if (Known.TryGetValue(key, out Mesh m) && m != null) return m; int[] t = Corners.GetOrAdd(key, q => new Lazy<int[]>(() => Make(q))).Value; int n = FurFrom(hairs, part) + key.Item2 * Block * FurKnots[part] * 2; m = new Mesh { name = "strands" }; const MeshUpdateFlags Quick = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;
            m.SetVertexBufferParams(n, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.UNorm8, 4)); m.SetIndexBufferParams(t.Length, IndexFormat.UInt32); m.SetIndexBufferData(t, 0, 0, t.Length, Quick); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, t.Length) { vertexCount = n }, Quick); m.bounds = new Bounds(Vector3.zero, Vector3.one * 200); m.UploadMeshData(true); Known[key] = m; Corners.TryRemove(key, out _); return m;
        }
        public static void Close() { foreach (Mesh m in Known.Values) if (m != null) UnityEngine.Object.Destroy(m); Known.Clear(); Corners.Clear(); }
    }

    /// What all bodies of one model share.
    public sealed class StrandModel
    {
        static readonly Dictionary<string, StrandModel> Known = new Dictionary<string, StrandModel>(StringComparer.OrdinalIgnoreCase); static readonly Dictionary<string, HairFile> Files = new Dictionary<string, HairFile>(); static ComputeShader _step; public static ComputeShader Program { get { if (_step == null) _step = Resources.Load<ComputeShader>("Shaders/Pal4Strands"); return _step; } }
        public static bool Can => SystemInfo.supportsComputeShaders && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && SystemInfo.maxComputeBufferInputsVertex >= 4;
        Task<StrandGrowth> _task; public StrandGrowth Growth { get; private set; } public GraphicsBuffer Rest, Kind, Tone; public List<StrandRule> Rules; public bool Nothing { get; private set; }
        /// The first pack that knows a model counts.
        public static StrandModel Of(ActorModel m)
        {
            if (!Can || m == null || m.Id.Length == 0 || m.Id[0] == '@' || m.Id[0] == '#') return null; foreach (var (pack, path) in Packs.For(PackFiles.Hair)) try
            {
                string key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!Files.TryGetValue(key, out HairFile f)) Files[key] = f = HairFile.Parse(File.ReadAllText(path)); List<StrandRule> rules = f.For(m.Id); if (rules.Count == 0) continue; key += "|" + m.Id; if (Known.TryGetValue(key, out StrandModel s)) return s; s = new StrandModel { Rules = rules, _strength = f.Strength }; s._task = s.Again(m); Known[key] = s; return s;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Debug.LogWarning($"[{PackFiles.Hair}] {pack.Id}: {e.Message}"); }
            return null;
        }
        /* one body after the other, each with all threads: the first ones are ready sooner, and the game keeps some for itself */ static Task _line = Task.CompletedTask;
        float _strength; internal Task<StrandGrowth> Again(ActorModel m)
        {
            string id = m.Id; RwClump c = m.Clump; List<StrandRule> rules = Rules; float tall = m.Height, strength = _strength; Task<StrandGrowth> job = _line.ContinueWith(_ => { StrandGrowth g = StrandGrowth.Grow(c, rules, n => { byte[] b = GameData.Read("palactor.cpk", id + "\\" + n + ".dds") ?? GameData.Read("palactor.cpk", id + "\\" + n + ".png") ?? GameData.Read("palactor.cpk", id + "\\" + n + ".tga"); return b == null ? null : Decode(b); }, strength, tall); if (g != null) StrandMesh.Prepare(g.Hairs * g.Each, g.Furs * g.FurEach); return g; }, System.Threading.CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default); _line = job; return job;
        }
        /// Any thread.
        public static Image Decode(byte[] b) => Image.Decode(b) ?? Png.Decode(b);
        /// True when it can be drawn. Main thread.
        public bool Ready()
        {
            if (Rest != null) return true; if (Nothing || _task == null || !_task.IsCompleted) return false; if (_task.IsFaulted) { Debug.LogWarning("[hair] " + _task.Exception.GetBaseException()); Nothing = true; return false; } Growth = _task.Result; _task = null; if (Growth == null) { Nothing = true; return false; }
            StrandGrowth g = Growth; int n = g.Count, q = StrandGrowth.Points; Rest = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n * q, StrandPoint.Size); Rest.SetData(g.Rest); Kind = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, 16); Kind.SetData(g.Kind); Tone = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n * q, 4); Tone.SetData(g.Tone);
            Debug.Log($"[hair] {g.Hairs} strands of hair ({g.Hairs * g.Each} drawn, {g.Led} go along with others), {g.Furs} of fur ({g.Furs * g.FurEach} drawn, light {g.FurClear:0.00}, sparse {100 * g.FurBare:0}%), light {g.Clear:0.00}, sparse {100 * g.Bare:0}% and {100 * g.Gaps:0}%, skull {(g.Head == null ? "none" : g.Head.Bone + " at " + g.Head.Middle.ToString("0.0"))}, {g.Took:0} ms"); g.Rest = null; g.Tone = null; g.Kind = null; return true;
        }
        void Free() { Rest?.Dispose(); Kind?.Dispose(); Tone?.Dispose(); Rest = null; }
        public static void Close() { foreach (StrandModel m in Known.Values) m.Free(); Known.Clear(); StrandMesh.Close(); }
    }

    /// The strands of one body. Runs after all bodies have moved and before anything is drawn.
    [DefaultExecutionOrder(-200)] public sealed class Strands : MonoBehaviour
    {
        static readonly int BrowId = Shader.PropertyToID("_Brow"), RestId = Shader.PropertyToID("_Rest"), BonesId = Shader.PropertyToID("_Bones"), KindId = Shader.PropertyToID("_Kind"), ToneId = Shader.PropertyToID("_Tone"), NowId = Shader.PropertyToID("_Now"), PastId = Shader.PropertyToID("_Past"), SpeedId = Shader.PropertyToID("_Speed"), AimId = Shader.PropertyToID("_Aim"), CountId = Shader.PropertyToID("_Count"), StepId = Shader.PropertyToID("_Step"), BreezeId = Shader.PropertyToID("_Breeze"), RideId = Shader.PropertyToID("_Ride"), StreamId = Shader.PropertyToID("_Stream"), TurnId = Shader.PropertyToID("_Turn"), ShareId = Shader.PropertyToID("_Share"), VeilId = Shader.PropertyToID("_Veil"), SoftId = Shader.PropertyToID("_Soft"), FrameId = Shader.PropertyToID("_FrameCount"), WideId = Shader.PropertyToID("_Wide"), WindId = Shader.PropertyToID("_WindWay"), HairNId = Shader.PropertyToID("_HairN"), FurNId = Shader.PropertyToID("_FurN"), KnotsId = Shader.PropertyToID("_Knots"), FurKnotsId = Shader.PropertyToID("_FurKnots"), FurFromId = Shader.PropertyToID("_FurFrom");
        Actor _a; StrandModel _m; MeshRenderer _r; MeshFilter _f; Material _mat; GraphicsBuffer _now, _past, _speed, _aim, _bones; Vector4[] _rows; bool _anew = true, _on; Vector3 _from, _run; int _part = -1; float _idle; static Shader _shader; public static int Moved; public bool Drawn => _r != null && _r.enabled && _on; public Renderer Renderer => _r; public StrandModel Model => _m; internal GraphicsBuffer Points => _now; internal GraphicsBuffer Aims => _aim; public float Share { get; private set; }
        /// Gives a body its strands or takes them away, as the settings say.
        public static void On(Actor a)
        {
            if (a == null || a.Model == null) return; StrandModel m = Visuals.Hair ? StrandModel.Of(a.Model) : null; Strands s = a.Strands; if (s != null && s._m == m) return; if (s != null) { s.Bald(); a.Strands = null; DestroyImmediate(s.gameObject); a.MaterialsChanged?.Invoke(); } if (m == null) return;
            var o = new GameObject("strands"); o.layer = a.gameObject.layer; o.transform.SetParent(a.transform, false); s = o.AddComponent<Strands>(); s._a = a; s._m = m; a.Strands = s;
        }
        /// How a bone has moved what hangs on it, from the resting body to the world.
        internal Matrix4x4 Skin(int bone) { Matrix4x4 m = Matrix4x4.identity; for (int i = 0; i < 3; i++) m.SetRow(i, _rows[bone * 3 + i]); return m; }
        void Bald() { _a.Bare(false); if (_on) { _on = false; _a.Model.Ground(_m.Rules, false, default, default); } }
        bool Begin()
        {
            if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Strands"); if (_shader == null || StrandModel.Program == null) return false; int n = _m.Growth.Count * StrandGrowth.Points; GraphicsBuffer New(int c) => new GraphicsBuffer(GraphicsBuffer.Target.Structured, c, 16); _now = New(n); _past = New(n); _speed = New(n); _aim = New(n); int bones = _m.Growth.Bind.Length; _bones = New(bones * 3); _rows = new Vector4[bones * 3];
            float unit = Unit; StrandGrowth g = _m.Growth; _mat = new Material(_shader) { name = "strands", renderQueue = 2460 }; _mat.SetFloat(WideId, StrandGrowth.Thick * unit); _mat.SetFloat("_Unit", unit); _mat.SetFloat("_Guides", g.Hairs); _mat.SetFloat("_Each", g.Each); _mat.SetFloat("_Furs", g.Furs); _mat.SetFloat("_FurEach", g.FurEach); _mat.SetFloat("_Skull", g.Head == null ? 0 : 1); _mat.SetVector("_Root", g.Root);
            Bind(); _f = gameObject.AddComponent<MeshFilter>(); _r = gameObject.AddComponent<MeshRenderer>(); _r.sharedMaterial = _mat; _r.shadowCastingMode = ShadowCastingMode.Off; _r.receiveShadows = false; _r.motionVectorGenerationMode = MotionVectorGenerationMode.Object; _r.enabled = false; _a.StrandsCame(); _a.MaterialsChanged?.Invoke(); return true;
        }
        void Bind() { _mat.SetBuffer(NowId, _now); _mat.SetBuffer(PastId, _past); _mat.SetBuffer(KindId, _m.Kind); _mat.SetBuffer(ToneId, _m.Tone); }
        /// Another colour for the skin at the roots (tests).
        internal void Paint(Vector4 root, Vector4 skull) { _mat.SetVector("_Root", skull); _a.Model.Ground(_m.Rules, true, root, _m.Growth.Hide); }
        public void Veil(float left) { if (_mat != null) _mat.SetFloat(VeilId, left); }
        void OnEnable() => _anew = true;
        void LateUpdate()
        {
            if (_a == null || !_m.Ready() || _r == null && !Begin()) return; if (!_on) { _on = true; _a.Model.Ground(_m.Rules, true, _m.Growth.Root, _m.Growth.Hide); }
            Renderer body = _a.Body; if (body == null) return; Bounds b = body.bounds; b.Expand(16 * Unit); _r.bounds = b; Visuals v = Visuals.Instance; Camera eye = v == null ? null : v.Eye; float far = eye == null ? 300 : Vector3.Distance(eye.transform.position, b.center), dots = eye == null ? 3 : eye.pixelHeight / (2 * Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(1, far - b.extents.magnitude * 0.5f));
            /* a body that nobody sees rests */ if (_r.isVisible || !_r.enabled) _idle = 0; else _idle += Time.unscaledDeltaTime; bool rest = _idle > 1 || body.forceRenderingOff || dots < 0.2f; _r.enabled = dots >= 0.2f; /* the painted hair shows as long as there is nothing else */ _a.Bare(_r.enabled); if (rest) { _anew = true; if (_idle > 1.2f || !_r.enabled) return; }
            Share = Mathf.Clamp(dots * 0.075f, 0.07f, 1); int part = Share <= StrandMesh.Parts[2] ? 2 : Share <= StrandMesh.Parts[1] ? 1 : 0; if (part != _part) { _part = part; StrandGrowth g = _m.Growth; float some = part == 0 ? 1 : StrandMesh.Parts[part]; _f.sharedMesh = StrandMesh.Of(g.Hairs * g.Each, g.Furs * g.FurEach, part); _r.bounds = b; /* the cores of the locks, which come first, are always there */ float Some(int guides, int each) => Mathf.Max(Mathf.CeilToInt(guides * each * some), Mathf.Min(guides, StrandMesh.Room(guides * each, part))); _mat.SetFloat(HairNId, Some(g.Hairs, g.Each)); _mat.SetFloat(FurNId, Some(g.Furs, g.FurEach)); _mat.SetFloat(KnotsId, StrandMesh.Knots[part]); _mat.SetFloat(FurKnotsId, StrandMesh.FurKnots[part]); _mat.SetFloat(FurFromId, StrandMesh.FurFrom(g.Hairs * g.Each, part)); } _mat.SetFloat(ShareId, Share); _mat.SetFloat(SoftId, v == null ? 1 : Mathf.Max(1, v.Samples)); _mat.SetInteger(FrameId, Time.frameCount);
            Matrix4x4[] bind = _m.Growth.Bind; for (int i = 0; i < bind.Length; i++) { Matrix4x4 m = _a.Bone(i).localToWorldMatrix * bind[i]; _rows[i * 3] = m.GetRow(0); _rows[i * 3 + 1] = m.GetRow(1); _rows[i * 3 + 2] = m.GetRow(2); } _bones.SetData(_rows);
            /* the locks before the forehead of one of the party are drawn a little nearer than they are, or the rounder skin would swallow parts of them: the shader has to know where the face looks */ var head = _m.Growth.Head; Vector3 brow = Vector3.zero; if (head != null && _a.Body != null && (Visuals.HeroShape || Visuals.HeroLight) && Heroes.Of(_a.Model.Id) != null) brow = (_a.Bone(head.Bone).localToWorldMatrix * bind[head.Bone]).MultiplyVector(_a.Body.transform.InverseTransformDirection(_a.transform.forward)).normalized; _mat.SetVector(BrowId, new Vector4(brow.x, brow.y, brow.z, brow == Vector3.zero ? 0 : 1));
            Vector4 wind = Shader.GetGlobalVector(WindId); SceneView s = SceneView.Live; bool open = s != null && s.Wind != null && s.Wind.isActiveAndEnabled && wind.z > 0.01f; Vector2 way = new Vector2(wind.x, wind.y); if (way.sqrMagnitude < 0.01f) way = new Vector2(0.8f, 0.6f); way.Normalize();
            ComputeShader c = StrandModel.Program; int count = _m.Growth.Count; c.SetBuffer(0, RestId, _m.Rest); c.SetBuffer(0, BonesId, _bones); c.SetBuffer(0, KindId, _m.Kind); c.SetBuffer(0, NowId, _now); c.SetBuffer(0, PastId, _past); c.SetBuffer(0, SpeedId, _speed); c.SetBuffer(0, AimId, _aim); c.SetInt(CountId, count);
            /* how the body as a whole gets along, evened out: starting, stopping and turning still leave the hair behind */ float dt = Time.deltaTime; Vector3 at = _a.transform.position, gone = at - _from; _from = at; if (_anew || gone.sqrMagnitude > 3600) _run = Vector3.zero; else if (dt > 0) _run = Vector3.Lerp(_run, gone / dt, 1 - Mathf.Exp(-8 * dt)); float fast = _run.magnitude; Vector3 to = fast < 1 ? Vector3.zero : _run / -fast; c.SetVector(RideId, _run * dt); c.SetVector(StreamId, new Vector4(to.x, to.y, to.z, fast < 1 ? 0 : Mathf.Min(1.25f, fast / (Actor.RunSpeed * Unit))));
            c.SetVector(StepId, new Vector4(Mathf.Min(Time.deltaTime, 0.05f), _anew ? 1 : 0, Time.time % 1000, 1)); c.SetVector(BreezeId, new Vector4(way.x, way.y, open ? 0.26f * Mathf.Clamp(wind.z, 0.4f, 1.8f) : 0.07f, Unit)); c.SetInt(TurnId, 0); c.Dispatch(0, (count + 63) / 64, 1, 1); if (_m.Growth.Led > 0) { c.SetInt(TurnId, 1); c.Dispatch(0, (_m.Growth.Hairs + 63) / 64, 1, 1); } _anew = false; Moved++;
        }
        float Unit => Mathf.Clamp(_a.Height / 72, 0.5f, 3);
        void OnDestroy() { _now?.Dispose(); _past?.Dispose(); _speed?.Dispose(); _aim?.Dispose(); _bones?.Dispose(); if (_mat != null) Destroy(_mat); }
    }
}
