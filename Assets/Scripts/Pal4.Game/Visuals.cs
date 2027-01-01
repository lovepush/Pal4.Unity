// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Resolution and picture settings. The choice of upscalers and their steps follow the PAL3 version (https://github.com/0x7c13/Pal3.Unity), GPL-3.0.

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE
using UnityEngine.NVIDIA;
#endif
#if ENABLE_AMD && ENABLE_AMD_MODULE
using UnityEngine.AMD;
#endif

namespace Pal4.Game
{
    /// The numbers are kept in the settings of the player.
    public enum Scaling { Native = 1, Basic = 2, Stp = 5, Fsr1 = 6, Dlss = 7, Fsr2 = 8, Fsr3 = 9, Fsr4 = 10 }
    public enum Sharpness { Custom = 0, Quality = 1, Balanced = 2, Performance = 3 }

    [DefaultExecutionOrder(900)] public sealed class Visuals : MonoBehaviour
    {
        public static Visuals Instance { get; private set; } Main _g; UniversalRenderPipelineAsset _asset; UniversalRenderPipeline _pipe; UniversalAdditionalCameraData _data; public Camera Eye { get; private set; }
        public static Visuals Create(Main g) { var v = g.gameObject.AddComponent<Visuals>(); v._g = g; v.Eye = g.Rig.Camera; v._data = v.Eye.GetUniversalAdditionalCameraData(); v._asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Instance = v; Thrift(Thrifty); /* made at the title, so that the first place need not wait for it */ if (Enhanced) CloudNoise.Ready(); MetricsFeature.Drawn += v.Seen; RenderPipelineManager.beginCameraRendering += v.Begins; RenderPipelineManager.endCameraRendering += v.Ends; Pace(); return v; }
        void OnDestroy() { MetricsFeature.Drawn -= Seen; RenderPipelineManager.beginCameraRendering -= Begins; RenderPipelineManager.endCameraRendering -= Ends; _mirror1.Release(); _mirror2.Release(); StrandModel.Close(); HeroLamp.Close(); if (Instance == this) Instance = null; }

        /// Telephones: what costs much and can hardly be seen on a small screen is left out. A test may ask for it on a computer.
        public static bool Thrifty = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-thrifty") >= 0;
        public static void Thrift(bool on) { Thrifty = on; if (on) Shader.EnableKeyword("_PAL4_THRIFTY"); else Shader.DisableKeyword("_PAL4_THRIFTY"); }
        // ---- original or enhanced
        /// Read while pictures are loaded, also before the first scene.
        public static bool Enhanced => Options.Enhanced; public bool Occlusion => Enhanced && Options.Occlusion && !Film; public bool Contact => Enhanced && Options.Contact && !Film; public static bool Water => Enhanced && Options.Water; /* falls, brooks and rivers as a fluid */ public static bool Fluid => Water && Options.Fluid; public static bool Fire => Enhanced && Options.Fire; public static bool Sun => Enhanced && Options.Sun; public static bool Glare => Enhanced && Options.Glare; public static bool Prints => Enhanced && Options.Prints; public static bool Hair => Enhanced && Options.Hair; public static bool Attire => Enhanced && Options.Attire; public static bool HeroSkin => Enhanced && Options.HeroSkin; public static bool HeroShape => Enhanced && Options.HeroShape; /* it goes on from what the clothes are made of */ public static bool HeroLight => Attire && Options.HeroLight; public static bool HeroLife => Enhanced && Options.HeroLife; public static bool Lens => Enhanced && Options.Lens != Blur.Off; public readonly Focus Focus = new Focus(); bool Film => _g.Hud != null && _g.Hud.LookNow >= 0;
        /// Takes over a changed choice at once.
        public void Changed(bool pictures) { if (pictures) { Atlas.Forget(); _g.Redress(); } _dirty = true; Actor.Again(); SceneView s = SceneView.Live; if (s != null) { foreach (WaterFace w in s.Waters) w.Apply(); foreach (FlowFace f in s.Flows) f.Apply(); if (s.Fluid != null) s.Fluid.Again(); s.Shadows(Fire); if (s.Shaped != null) s.Shaped.Again(); if (s.Trees != null) s.Trees.Again(); if (s.Wind != null) s.Wind.Again(); if (s.Surfaces != null) s.Surfaces.Again(); if (s.Scatter != null) s.Scatter.Again(); if (s.Life != null) s.Life.Again(); if (s.Plants != null) s.Plants.Again(); if (s.Clouds != null) s.Clouds.Again(); if (s.Prints != null) s.Prints.Again(); } }

        // ---- pace
        public static readonly int[] Rates = { 0, 30, 60, 90, 120, 144, 165, 240, -1 };
        public static void Pace() { bool phone = Application.isMobilePlatform; bool vsync = Options.VSync && !phone; QualitySettings.vSyncCount = vsync ? 1 : 0; int cap = Options.Rate; double hz = Screen.currentResolution.refreshRateRatio.value; int autoCap = phone ? 60 : hz > 75 && !vsync ? Mathf.FloorToInt((float)hz) - 3 : Mathf.RoundToInt((float)(hz > 1 ? hz : 60)); if (phone) { /* there is no "as many as there are": without a number a telephone gives 30 */ _pace.Set(cap < 0 ? hz : cap > 0 ? cap : autoCap, hz); _from = -1; Application.targetFrameRate = Mathf.RoundToInt((float)_pace.Ask); return; } Application.targetFrameRate = cap < 0 ? -1 : cap > 0 ? cap : Mathf.Clamp(autoCap, 30, 360); }
        static readonly PaceKeeper _pace = new PaceKeeper(); static float _from = -1; static int _counted; static readonly Easing _ease = new Easing(); public static void Unease() { _ease.Clear(); if (Instance != null) Instance._dirty = true; }
        /// Telephones: is the wish for a pace what comes out of it?
        void Update()
        {
            if (!Application.isMobilePlatform) return; float now = Time.realtimeSinceStartup; bool still = !_g.Loading && Application.isFocused && Time.unscaledDeltaTime < 0.2f && Application.targetFrameRate == Mathf.RoundToInt((float)_pace.Ask); if (!still || _from < 0) { /* half a second to settle */ _from = now + 0.5f; _counted = 0; return; }
            if (now < _from) { _counted = 0; return; } _counted++; if (now - _from < 1) return; float got = _counted / (now - _from); _from = now; _counted = 0; if (!_pace.Take(got)) { if (Options.Eased && Now == Scaling.Native && !Film && _ease.Take(got, Math.Min(_pace.Wish, _pace.Screen))) { _dirty = true; _from = -1; Debug.Log($"[pace] {got:0} of {_pace.Wish:0} a second: the scene is drawn at {_ease.Share * 100:0} %"); } return; }
            Application.targetFrameRate = Mathf.RoundToInt((float)_pace.Ask); _from = -1; Debug.Log($"[pace] {got:0} a second for a wish of {_pace.Wish:0}: now asking for {_pace.Ask:0}");
        }

        // ---- upscaling
        public static string Id(Scaling m) { switch (m) { case Scaling.Stp: return "unity.stp"; case Scaling.Fsr1: return "amd.fsr1"; case Scaling.Dlss: return "nvidia.dlss4"; case Scaling.Fsr2: return "amd.fsr2"; case Scaling.Fsr3: return "amd.fsr3"; case Scaling.Fsr4: return "amd.fsr4"; default: return "unity.bilinear"; } }
        public static string Label(Scaling m) { switch (m) { case Scaling.Native: return "原生分辨率"; case Scaling.Basic: return "普通缩放"; case Scaling.Stp: return "STP"; case Scaling.Fsr1: return "FSR 1"; case Scaling.Dlss: return "DLSS"; case Scaling.Fsr2: return "FSR 2"; case Scaling.Fsr3: return "FSR 3"; default: return "FSR 4"; } }
        public static string Label(Sharpness q) => q == Sharpness.Quality ? "质量" : q == Sharpness.Balanced ? "均衡" : q == Sharpness.Performance ? "性能" : "自定义";
        /// These build a sharp picture out of several frames.
        public static bool Temporal(Scaling m) => m >= Scaling.Stp && m != Scaling.Fsr1;
        public static float Scale(Scaling m, Sharpness q, float own) => m == Scaling.Native ? 1 : q == Sharpness.Quality ? 2f / 3 : q == Sharpness.Balanced ? 1 / 1.7f : q == Sharpness.Performance ? 0.5f : own > 0.95f ? 1 : Mathf.Clamp(own, 0.5f, 1);
        public readonly List<Scaling> Ready = new List<Scaling> { Scaling.Native, Scaling.Basic }; public Scaling Now { get; private set; } = Scaling.Native; bool _dirty = true, _first = true; Sharpness _step; int _w, _h, _tw, _th; bool _post; Vector3 _at; Quaternion _turn = Quaternion.identity; readonly HashSet<Scaling> _broken = new HashSet<Scaling>();
        /// As the list shows them: the numbers are what is saved and grew over time, here every family stands together.
        static readonly Scaling[] Order = { Scaling.Native, Scaling.Basic, Scaling.Stp, Scaling.Dlss, Scaling.Fsr1, Scaling.Fsr2, Scaling.Fsr3, Scaling.Fsr4 };
        void Look() { Ready.Clear(); foreach (Scaling m in Order) { if (m <= Scaling.Basic) { Ready.Add(m); continue; } if (!UpscalerRegistry.s_RegisteredUpscalers.TryGetValue(Id(m), out var r)) continue; try { if (((IUpscaler)Activator.CreateInstance(r.UpscalerType)).isSupportedOnDevice) Ready.Add(m); } catch (Exception e) { Debug.Log($"[scale] {m}: {e.GetBaseException().Message}"); } } Debug.Log("[scale] ready: " + string.Join(", ", Ready.ConvertAll(Label))); }
        void Choose()
        {
            if (_asset == null || !(RenderPipelineManager.currentPipeline is UniversalRenderPipeline p)) return; bool other = p != _pipe; if (other) { _pipe = p; Look(); _dirty = true; } if (!_dirty) return; _dirty = false; Scaling want = Film ? Scaling.Native : Options.Method; if (!Ready.Contains(want)) want = want <= Scaling.Basic ? want : Scaling.Basic; Sharpness q = Options.Sharp; float scale = Scale(want, q, Options.Scale); if (want == Scaling.Native && Application.isMobilePlatform && Options.Eased && !Film) scale = (float)_ease.Share; if (_broken.Contains(want)) want = Scaling.Basic;
            if (!other && want == Now && q == _step && Mathf.Approximately(scale, _asset.renderScale) && !_first) return; _first = false; if (!_pipe.SetUpscaler(Id(want))) { if (want > Scaling.Basic) { _broken.Add(want); Ready.Remove(want); want = Scaling.Basic; _pipe.SetUpscaler(Id(want)); } }
            Now = want; _step = q; _w = 0; string id = Id(want); UpscalerOptions o = _asset.upscalerOptions.Find(x => x != null && x.upscalerId == id); Step(o, q, scale); _asset.renderScale = scale; /* the ones that gather frames smooth edges themselves */ bool gathers = Temporal(want); _asset.msaaSampleCount = gathers ? 1 : Thrifty ? 2 : 4; Eye.allowMSAA = !gathers; _data.antialiasing = gathers ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.None; _data.renderPostProcessing = want >= Scaling.Stp; Eye.allowDynamicResolution = false; _data.resetHistory = true; Debug.Log($"[scale] {Label(want)} {Label(q)} {scale:0.00}");
        }
        /// The makers of DLSS and FSR name steps of their own; the rest takes the plain number.
        static void Step(UpscalerOptions o, Sharpness q, float scale)
        {
            if (o == null) return;
#if (ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE) || (ENABLE_AMD && ENABLE_AMD_MODULE)
            UpscalerResolutionMode mode = q == Sharpness.Custom ? UpscalerResolutionMode.CustomScaling : UpscalerResolutionMode.QualityMode;
#endif
#if ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE
            if (o is DLSSOptions d) { d.resolutionMode = mode; d.dlssQualityMode = q == Sharpness.Performance ? DLSSQuality.MaximumPerformance : q == Sharpness.Balanced ? DLSSQuality.Balanced : q == Sharpness.Quality ? DLSSQuality.MaximumQuality : scale >= 1 ? DLSSQuality.DLAA : scale < 0.544f ? DLSSQuality.MaximumPerformance : scale < 0.627f ? DLSSQuality.Balanced : DLSSQuality.MaximumQuality; return; }
#endif
#if ENABLE_AMD && ENABLE_AMD_MODULE
            if (o is FSR2Options a) { a.resolutionMode = mode; a.fsr2QualityMode = q == Sharpness.Performance ? FSR2Quality.Performance : q == Sharpness.Balanced ? FSR2Quality.Balanced : FSR2Quality.Quality; return; }
            if (o is FSR3Options b) { b.resolutionMode = mode; b.fsr3QualityMode = q == Sharpness.Performance ? FSR3Quality.Performance : q == Sharpness.Balanced ? FSR3Quality.Balanced : FSR3Quality.Quality; return; }
            if (o is FSR4Options c) { c.resolutionMode = mode; c.fsr4QualityMode = q == Sharpness.Performance ? FSR4Quality.Performance : q == Sharpness.Balanced ? FSR4Quality.Balanced : FSR4Quality.Quality; return; }
#endif
            o.resolutionMode = UpscalerResolutionMode.CustomScaling;
        }
        public void Rescale() => _dirty = true; public void Cut() { if (_data != null) _data.resetHistory = true; }
        void Seen(Camera c, int w, int h, bool post) { if (c != Eye) return; _w = w; _h = h; _tw = c.pixelWidth; _th = c.pixelHeight; _post = post; }
        /// What is really done, for the settings and the line with the state of the game.
        public string State { get { if (_pipe == null) return "等待图形初始化"; if (_w <= 0) return "正在应用画面设置"; if (Now >= Scaling.Stp && !_post) return "当前相机未执行超分辨率"; return $"{Label(Now)}{(Now != Options.Method && !Film ? "（已回退）" : "")} · {_w}×{_h} → {_tw}×{_th}"; } }

        internal int Samples => _asset == null || Eye == null || !Eye.allowMSAA ? 1 : _asset.msaaSampleCount;
        // ---- every frame, after the camera has moved
        bool _film; void LateUpdate()
        {
            if (AttireLook.Busy && AttireLook.Take()) Actor.Follow(); Actor.Settle(); if (ActorModel.Shapes && ActorModel.TakeShapes()) Actor.Reshapes(); if (Film != _film) { _film = Film; _dirty = true; } Choose(); Transform t = Eye.transform; if (Temporal(Now) && (Vector3.Distance(_at, t.position) > 150 || Quaternion.Angle(_turn, t.rotation) > 45)) _data.resetHistory = true; _at = t.position; _turn = t.rotation; SceneView s = SceneView.Live; bool hasWater = Water && !Film && s != null && s.isActiveAndEnabled && (s.Waters.Count > 0 || s.Flows.Count > 0); /* what only the mirrors see: water that cannot be drawn there as it is here */ if ((Eye.cullingMask & 1 << 3) != 0) Eye.cullingMask &= ~(1 << 3); _mirror1.Disable(); _mirror2.Disable(); if (hasWater) Mirror(s); else { _mirror1.ClearGlobal(); _mirror2.ClearGlobal(); } if (hasWater != _wet || _firstWater) { _wet = hasWater; _firstWater = false; _data.requiresColorOption = hasWater ? CameraOverrideOption.On : CameraOverrideOption.Off; _data.requiresDepthOption = hasWater ? CameraOverrideOption.On : CameraOverrideOption.Off; }
            HeroLamp.Aim(Eye, HeroLight); Focus.Aim(_g, Eye, Lens && !Film); if (s != null && s.Shines) GlareFeature.Shine();
            if (s != null && s.Sun != null) s.Sun.Shine(Sun && !Film);
            if (s != null) s.Burn(Fire && !Film, _g.Player != null && _g.Battle == null ? _g.Player.transform.position : t.position + t.forward * 300);
            float far = s != null && s.Sunny ? SceneSun.Far : Fire && !Film && s != null && s.Fires.Count > 0 ? 2400 : 0; if (_asset != null && _asset.shadowDistance != far) _asset.shadowDistance = far;
        }

        // ---- planar reflection for up to two distinct flat water heights in view (e.g. M03/1 lake + forest stream)
        sealed class MirrorRig
        {
            public Camera Camera;
            public RenderTexture Picture;
            public readonly int TexId, VpId, LevelId;
            public float Height;
            public MirrorRig(string tex, string vp, string level) { TexId = Shader.PropertyToID(tex); VpId = Shader.PropertyToID(vp); LevelId = Shader.PropertyToID(level); }
            public void Disable() { if (Camera != null) Camera.enabled = false; }
            public void ClearGlobal() { Shader.SetGlobalVector(LevelId, Vector4.zero); }
            public void Release() { if (Picture != null) { Picture.Release(); Picture = null; } }
        }
        bool _wet, _firstWater = true; readonly MirrorRig _mirror1 = new MirrorRig("_MirrorTex", "_MirrorVP", "_MirrorLevel"), _mirror2 = new MirrorRig("_MirrorTex2", "_MirrorVP2", "_MirrorLevel2"); readonly Plane[] _view = new Plane[6]; public int Mirrored { get; private set; } public float MirrorHeight { get; private set; } public float MirrorHeight2 => _mirror2.Camera != null && _mirror2.Camera.enabled ? _mirror2.Height : float.NaN;
        static readonly int See = Shader.PropertyToID("_See");
        public void Reflect() { if (_mirror1.Camera != null && _mirror1.Camera.enabled) _mirror1.Camera.Render(); if (_mirror2.Camera != null && _mirror2.Camera.enabled) _mirror2.Camera.Render(); }
        internal bool IsMirror(Camera c) => c != null && (c == _mirror1.Camera || c == _mirror2.Camera);
        /// Nothing stands between the mirror and the player.
        Vector4 _see; void Begins(ScriptableRenderContext x, Camera c) { ContactFeature.Clear(); HeroLamp.Begin(c, IsMirror(c)); if (!IsMirror(c)) return; _see = Shader.GetGlobalVector(See); Shader.SetGlobalVector(See, Vector4.zero); } void Ends(ScriptableRenderContext x, Camera c) { if (!IsMirror(c)) return; Shader.SetGlobalVector(See, _see); Mirrored++; /* waves make soft what one sees in the water (Pal4Mirror.hlsl) */ CommandBuffer b = CommandBufferPool.Get("mirror"); b.GenerateMips(c.targetTexture); x.ExecuteCommandBuffer(b); x.Submit(); CommandBufferPool.Release(b); }
        static float WaterScore(Camera eye, Bounds b)
        {
            Vector3 at = eye.transform.position, fwd = eye.transform.forward;
            Vector3 nearest = b.ClosestPoint(at);
            float distSq = Mathf.Max(25f, (nearest - at).sqrMagnitude);
            float area = Mathf.Max(100f, b.size.x * b.size.z);
            float align = Mathf.Max(Vector3.Dot(fwd, (b.center - at).normalized), Vector3.Dot(fwd, (nearest - at).normalized));
            float dirWeight = Mathf.Lerp(0.35f, 1.4f, Mathf.Clamp01(align * 0.5f + 0.5f));
            return Mathf.Sqrt(area) * dirWeight / Mathf.Sqrt(distSq);
        }
        void RenderMirror(MirrorRig rig, float y, float depth, string label)
        {
            if (rig.Camera == null)
            {
                rig.Camera = new GameObject(label).AddComponent<Camera>(); rig.Camera.transform.SetParent(transform, false); rig.Camera.enabled = false;
                rig.Camera.cullingMask = ~(1 << 5 | 1 << 4); rig.Camera.clearFlags = CameraClearFlags.SolidColor; rig.Camera.backgroundColor = Color.clear;
                rig.Camera.allowHDR = false; rig.Camera.allowMSAA = false;
                var d = rig.Camera.GetUniversalAdditionalCameraData(); d.renderShadows = false; d.renderPostProcessing = false; d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off;
            }
            int high = Mathf.Clamp(Eye.pixelHeight / 2, 240, 540), wide = Mathf.Max(16, Mathf.RoundToInt(high * Eye.aspect));
            if (rig.Picture == null || rig.Picture.width != wide || rig.Picture.height != high) { rig.Release(); rig.Camera.targetTexture = null; rig.Picture = new RenderTexture(wide, high, 24) { name = label, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, useMipMap = true, autoGenerateMips = false }; }
            Vector3 at = Eye.transform.position;
            var flip = Matrix4x4.identity; flip.m11 = -1; flip.m13 = 2 * y;
            Matrix4x4 view = Eye.worldToCameraMatrix * flip;
            rig.Camera.targetTexture = rig.Picture; rig.Camera.nearClipPlane = Eye.nearClipPlane; rig.Camera.farClipPlane = Eye.farClipPlane; rig.Camera.fieldOfView = Eye.fieldOfView; rig.Camera.aspect = Eye.aspect;
            Vector3 under = at; under.y = 2 * y - at.y; rig.Camera.transform.position = under;
            Vector3 rf = Eye.transform.forward; rf.y = -rf.y; Vector3 ru = Eye.transform.up; ru.y = -ru.y;
            if (rf.sqrMagnitude > 1e-6f && ru.sqrMagnitude > 1e-6f) rig.Camera.transform.rotation = Quaternion.LookRotation(rf, -ru);
            rig.Camera.worldToCameraMatrix = view; rig.Camera.ResetProjectionMatrix();
            /* clip geometry under the water plane when the camera looks downward enough for a well-conditioned oblique near plane */
            Vector3 p = view.MultiplyPoint(new Vector3(0, y - 0.5f, 0)), n = view.MultiplyVector(Vector3.up).normalized;
            Matrix4x4 proj = Vector3.Dot(p, n) > 0.5f && n.z < -0.05f ? rig.Camera.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n))) : rig.Camera.projectionMatrix;
            Matrix4x4 lens = Matrix4x4.Scale(new Vector3(-1, 1, 1)) * proj;
            rig.Camera.projectionMatrix = lens; rig.Camera.depth = depth; rig.Camera.enabled = true; rig.Height = y;
            Shader.SetGlobalTexture(rig.TexId, rig.Picture); Shader.SetGlobalMatrix(rig.VpId, lens * view); Shader.SetGlobalVector(rig.LevelId, new Vector4(y, 1, high));
        }
        bool Mirror(SceneView s)
        {
            GeometryUtility.CalculateFrustumPlanes(Eye, _view);
            WaterFace best1 = null, best2 = null; float score1 = -1, score2 = -1; bool any = false; Vector3 at = Eye.transform.position;
            var candidates = new List<(WaterFace w, float y, float score)>();
            foreach (WaterFace w in s.Waters)
            {
                if (w == null || !w.isActiveAndEnabled) continue; Bounds b = w.Bounds;
                if (!GeometryUtility.TestPlanesAABB(_view, b)) continue; any = true;
                if (!w.Flat || at.y < b.center.y + 0.1f) continue;
                float sc = WaterScore(Eye, b);
                candidates.Add((w, b.center.y, sc));
                if (sc > score1) { score1 = sc; best1 = w; }
            }
            if (best1 == null) { _mirror1.ClearGlobal(); _mirror2.ClearGlobal(); return any; }
            float y1 = best1.Bounds.center.y;
            foreach (var c in candidates) if (Mathf.Abs(c.y - y1) >= 5.5f && c.score > score2) { score2 = c.score; best2 = c.w; }
            RenderMirror(_mirror1, y1, Eye.depth - 2, "mirror"); MirrorHeight = y1;
            if (best2 != null) RenderMirror(_mirror2, best2.Bounds.center.y, Eye.depth - 1, "mirror2");
            else _mirror2.ClearGlobal();
            return true;
        }
    }

    /// One level piece of water: the plain picture of the original, or the same picture with waves, depth and a mirror.
    public sealed class WaterFace : MonoBehaviour
    {
        static readonly Regex Names = new Regex("^w\\d{4}$", RegexOptions.IgnoreCase); public static bool Is(string texture) => Names.IsMatch(texture); static Shader _shader; Renderer _r; Material _plain, _wet; Texture _seqTex; Vector4 _r0 = new Vector4(1, 0, 0, 0), _r1 = new Vector4(0, 1, 0, 0); bool _uvBound; public bool Flat; public Bounds Bounds => _r.bounds; public Material Plain => _plain; /* a fluid runs in its place (Fluid.cs) */ public bool Covered { get; private set; } internal void Cover(bool on) { if (Covered == on) return; Covered = on; if (_r != null) _r.forceRenderingOff = on; }
        public void Begin(bool flat) { _r = GetComponent<Renderer>(); _plain = _r.sharedMaterial; Flat = flat; gameObject.layer = 4; Apply(); }
        public void SetTexture(Texture2D tex) { if (tex == null) return; _seqTex = tex; if (_plain != null) _plain.SetTexture("_MainTex", tex); if (_wet != null) _wet.SetTexture("_MainTex", tex); }
        public void SetUvTransform(Vector4 r0, Vector4 r1) { _uvBound = true; _r0 = r0; _r1 = r1; if (_wet != null) { _wet.SetVector("_Scroll", Vector4.zero); _wet.SetVector("_UvRow0", r0); _wet.SetVector("_UvRow1", r1); } }
        public void Apply() { if (Visuals.Water && _wet == null) { if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Water"); if (_shader == null) return; _wet = new Material(_shader); _wet.SetTexture("_MainTex", _seqTex != null ? _seqTex : _plain.GetTexture("_MainTex")); _wet.SetTexture("_LightTex", _plain.GetTexture("_LightTex")); foreach (string n in new[] { "_Color", "_Saturation", "_Scroll" }) _wet.SetVector(n, _plain.GetVector(n)); /* sheets that lie back to back show one side each */ _wet.SetFloat("_Cull", _plain.GetFloat("_Cull")); if (_uvBound) { _wet.SetVector("_Scroll", Vector4.zero); _wet.SetVector("_UvRow0", _r0); _wet.SetVector("_UvRow1", _r1); } _wet.renderQueue = 2900; } _r.sharedMaterial = Visuals.Water ? _wet : _plain; }
        void OnDestroy() { if (_wet != null) Destroy(_wet); }
    }
}
