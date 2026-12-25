// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Resolution and picture settings. The choice of upscalers and their steps follow the PAL3 version (https://github.com/0x7c13/Pal3.Unity), GPL-3.0.

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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
        public static Visuals Create(Main g) { var v = g.gameObject.AddComponent<Visuals>(); v._g = g; v.Eye = g.Rig.Camera; v._data = v.Eye.GetUniversalAdditionalCameraData(); v._asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; Instance = v; MetricsFeature.Drawn += v.Seen; RenderPipelineManager.beginCameraRendering += v.Begins; RenderPipelineManager.endCameraRendering += v.Ends; Pace(); return v; }
        void OnDestroy() { MetricsFeature.Drawn -= Seen; RenderPipelineManager.beginCameraRendering -= Begins; RenderPipelineManager.endCameraRendering -= Ends; if (_mirrorPicture != null) _mirrorPicture.Release(); if (Instance == this) Instance = null; }

        // ---- original or enhanced
        /// Read while pictures are loaded, also before the first scene.
        public static bool Enhanced => Options.Enhanced; public bool Occlusion => Enhanced && Options.Occlusion && !Film; public static bool Water => Enhanced && Options.Water; public static bool Fire => Enhanced && Options.Fire; bool Film => _g.Hud != null && _g.Hud.LookNow >= 0;
        /// Takes over a changed choice at once.
        public void Changed(bool pictures) { if (pictures) { Atlas.Forget(); _g.Redress(); } _dirty = true; SceneView s = SceneView.Live; if (s != null) { foreach (WaterFace w in s.Waters) w.Apply(); s.Shadows(Fire); } }

        // ---- pace
        public static readonly int[] Rates = { 0, 30, 60, 90, 120, 144, 165, 240 };
        public static void Pace() { bool phone = Application.isMobilePlatform; QualitySettings.vSyncCount = Options.VSync && !phone ? 1 : 0; int cap = Options.Rate; double hz = Screen.currentResolution.refreshRateRatio.value; Application.targetFrameRate = cap > 0 ? cap : phone ? 60 : Mathf.Clamp(Mathf.RoundToInt((float)(hz > 1 ? hz : 60)), 30, 360); }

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
            if (_asset == null || !(RenderPipelineManager.currentPipeline is UniversalRenderPipeline p)) return; bool other = p != _pipe; if (other) { _pipe = p; Look(); _dirty = true; } if (!_dirty) return; _dirty = false; Scaling want = Film ? Scaling.Native : Options.Method; if (!Ready.Contains(want)) want = want <= Scaling.Basic ? want : Scaling.Basic; Sharpness q = Options.Sharp; float scale = Scale(want, q, Options.Scale); if (_broken.Contains(want)) want = Scaling.Basic;
            if (!other && want == Now && q == _step && Mathf.Approximately(scale, _asset.renderScale) && !_first) return; _first = false; if (!_pipe.SetUpscaler(Id(want))) { if (want > Scaling.Basic) { _broken.Add(want); Ready.Remove(want); want = Scaling.Basic; _pipe.SetUpscaler(Id(want)); } }
            Now = want; _step = q; _w = 0; string id = Id(want); UpscalerOptions o = _asset.upscalerOptions.Find(x => x != null && x.upscalerId == id); Step(o, q, scale); _asset.renderScale = scale; /* the ones that gather frames smooth edges themselves */ bool gathers = Temporal(want); _asset.msaaSampleCount = gathers ? 1 : 4; Eye.allowMSAA = !gathers; _data.antialiasing = gathers ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.None; _data.renderPostProcessing = want >= Scaling.Stp; Eye.allowDynamicResolution = false; _data.resetHistory = true; Debug.Log($"[scale] {Label(want)} {Label(q)} {scale:0.00}");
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

        // ---- every frame, after the camera has moved
        bool _film; void LateUpdate()
        {
            if (Film != _film) { _film = Film; _dirty = true; } Choose(); Transform t = Eye.transform; if (Temporal(Now) && (Vector3.Distance(_at, t.position) > 150 || Quaternion.Angle(_turn, t.rotation) > 45)) _data.resetHistory = true; _at = t.position; _turn = t.rotation; SceneView s = SceneView.Live; bool wet = Water && !Film && s != null && s.isActiveAndEnabled && s.Waters.Count > 0; if (_mirror != null) _mirror.enabled = false; if (wet) wet = Mirror(s); if (wet != _wet || _firstWater) { _wet = wet; _firstWater = false; _data.requiresColorOption = wet ? CameraOverrideOption.On : CameraOverrideOption.Off; _data.requiresDepthOption = wet ? CameraOverrideOption.On : CameraOverrideOption.Off; }
            float far = Fire && s != null && s.Fires.Count > 0 ? 2400 : 0; if (_asset != null && _asset.shadowDistance != far) _asset.shadowDistance = far; if (s != null) s.Burn(Fire && !Film, _g.Player != null && _g.Battle == null ? _g.Player.transform.position : t.position + t.forward * 300);
        }

        // ---- the mirror picture of the nearest water in sight
        bool _wet, _firstWater = true; Camera _mirror; RenderTexture _mirrorPicture; readonly Plane[] _view = new Plane[6]; public int Mirrored { get; private set; } public float MirrorHeight { get; private set; }
        static readonly int Picture = Shader.PropertyToID("_MirrorTex"), Matrix = Shader.PropertyToID("_MirrorVP"), Level = Shader.PropertyToID("_MirrorLevel"), See = Shader.PropertyToID("_See");
        public void Reflect() { if (_mirror != null && _mirror.enabled) _mirror.Render(); }
        /// Nothing stands between the mirror and the player.
        Vector4 _see; void Begins(ScriptableRenderContext x, Camera c) { if (c != _mirror || c == null) return; _see = Shader.GetGlobalVector(See); Shader.SetGlobalVector(See, Vector4.zero); } void Ends(ScriptableRenderContext x, Camera c) { if (c != _mirror || c == null) return; Shader.SetGlobalVector(See, _see); Mirrored++; }
        bool Mirror(SceneView s)
        {
            GeometryUtility.CalculateFrustumPlanes(Eye, _view); WaterFace best = null; float near = float.MaxValue; bool any = false; Vector3 at = Eye.transform.position; foreach (WaterFace w in s.Waters) { if (w == null || !w.isActiveAndEnabled) continue; Bounds b = w.Bounds; if (!GeometryUtility.TestPlanesAABB(_view, b)) continue; any = true; if (!w.Flat || at.y < b.center.y + 1) continue; float d = b.SqrDistance(at); if (d < near) { near = d; best = w; } }
            if (best == null) { Shader.SetGlobalVector(Level, new Vector4(0, 0)); return any; }
            if (_mirror == null) { _mirror = new GameObject("mirror").AddComponent<Camera>(); _mirror.transform.SetParent(transform, false); _mirror.enabled = false; _mirror.cullingMask = ~(1 << 5 | 1 << 4); _mirror.clearFlags = CameraClearFlags.SolidColor; _mirror.backgroundColor = Color.clear; _mirror.allowHDR = false; _mirror.allowMSAA = false; var d = _mirror.GetUniversalAdditionalCameraData(); d.renderShadows = false; d.renderPostProcessing = false; d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off; }
            int high = Mathf.Clamp(Eye.pixelHeight / 2, 240, 540), wide = Mathf.Max(16, Mathf.RoundToInt(high * Eye.aspect)); if (_mirrorPicture == null || _mirrorPicture.width != wide || _mirrorPicture.height != high) { if (_mirrorPicture != null) _mirrorPicture.Release(); _mirror.targetTexture = null; _mirrorPicture = new RenderTexture(wide, high, 24) { name = "mirror", wrapMode = TextureWrapMode.Clamp }; }
            float y = best.Bounds.center.y; var flip = Matrix4x4.identity; flip.m11 = -1; flip.m13 = 2 * y; Matrix4x4 view = Eye.worldToCameraMatrix * flip; _mirror.targetTexture = _mirrorPicture; _mirror.nearClipPlane = Eye.nearClipPlane; _mirror.farClipPlane = Eye.farClipPlane; _mirror.fieldOfView = Eye.fieldOfView; _mirror.aspect = Eye.aspect; Vector3 under = at; under.y = 2 * y - at.y; _mirror.transform.position = under;
            /* what lies below the water is cut off; the picture is turned left to right, so that front faces stay front faces */ Vector3 p = view.MultiplyPoint(new Vector3(0, y + 0.5f, 0)), n = view.MultiplyVector(Vector3.up).normalized; _mirror.worldToCameraMatrix = view; _mirror.ResetProjectionMatrix(); Matrix4x4 lens = Matrix4x4.Scale(new Vector3(-1, 1, 1)) * _mirror.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n))); _mirror.projectionMatrix = lens;
            /* drawn with the frame, just before the eye: a picture of its own would wait for the card once more */ _mirror.depth = Eye.depth - 1; _mirror.enabled = true; MirrorHeight = y; Shader.SetGlobalTexture(Picture, _mirrorPicture); Shader.SetGlobalMatrix(Matrix, lens * view); Shader.SetGlobalVector(Level, new Vector4(y, 1)); return true;
        }
    }

    /// One level piece of water: the plain picture of the original, or the same picture with waves, depth and a mirror.
    public sealed class WaterFace : MonoBehaviour
    {
        static readonly Regex Names = new Regex("^w\\d{4}$", RegexOptions.IgnoreCase); public static bool Is(string texture) => Names.IsMatch(texture); static Shader _shader; Renderer _r; Material _plain, _wet; public bool Flat; public Bounds Bounds => _r.bounds;
        public void Begin(bool flat) { _r = GetComponent<Renderer>(); _plain = _r.sharedMaterial; Flat = flat; gameObject.layer = 4; Apply(); }
        public void Apply() { if (Visuals.Water && _wet == null) { if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Water"); if (_shader == null) return; _wet = new Material(_shader); _wet.SetTexture("_MainTex", _plain.GetTexture("_MainTex")); _wet.SetTexture("_LightTex", _plain.GetTexture("_LightTex")); foreach (string n in new[] { "_Color", "_Saturation", "_Scroll" }) _wet.SetVector(n, _plain.GetVector(n)); _wet.renderQueue = 2900; } _r.sharedMaterial = Visuals.Water ? _wet : _plain; }
        void OnDestroy() { if (_wet != null) Destroy(_wet); }
    }
}
