// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Draws the clouds and the mist of SceneClouds: a ray walk at half the size, joined with the pictures before it, laid over the scene before the glass and the water are drawn.

using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    /// The renderer keeps this by the name of its file: it has to stay in a file of its own.
    public sealed class CloudFeature : ScriptableRendererFeature
    {
        sealed class Set { public Material M; public Pass P; public Behind B; public readonly RTHandle[] Past = new RTHandle[2]; public int Now, Frame = -10; public Matrix4x4 Was; public Quaternion Turn; public int W, H; public SceneClouds Of; public TextureHandle Done; public bool Rests; public void Drop() { CoreUtils.Destroy(M); M = null; P = null; B = null; for (int i = 0; i < 2; i++) { Past[i]?.Release(); Past[i] = null; } } }
        readonly Dictionary<Camera, Set> _sets = new Dictionary<Camera, Set>(); bool _missing;
        public override void Create() { Drop(); _missing = false; }
        void Drop() { foreach (Set s in _sets.Values) s.Drop(); _sets.Clear(); }
        protected override void Dispose(bool disposing) => Drop();
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Visuals v = Visuals.Instance; Camera c = data.cameraData.camera; SceneView s = SceneView.Live; Breathe(v, c, s); if (v == null || _missing || s == null || s.Clouds == null || !s.Clouds.On || !Visuals.Enhanced || c != v.Eye && !(s.Clouds.Skyey && v.IsMirror(c))) return; /* who looks at the ground sees no clouds, and then nothing of all this has to be done */ bool sky = s.Clouds.Skyey && (c != v.Eye || Highest(c) > Mathf.Sin(s.Clouds.File.Low * Mathf.Deg2Rad)); bool mist = s.Clouds.File.Misty && c == v.Eye && !Visuals.Thrifty; if (!sky && !mist) return;
            if (!_sets.TryGetValue(c, out Set q)) _sets[c] = q = new Set(); if (q.M == null) { var sh = Resources.Load<Shader>("Shaders/Pal4Clouds"); if (sh == null || !sh.isSupported) { _missing = true; Debug.LogWarning("[clouds] not possible here"); return; } q.M = CoreUtils.CreateEngineMaterial(sh); q.P = new Pass(q); q.B = new Behind(q); }
            q.P.Look = s.Clouds; q.P.Skyey = sky; q.P.Eye = c; q.P.Main = c == v.Eye; /* telephones: where only the sky is to be drawn, it goes behind everything without a look at the depth */ bool blind = Visuals.Thrifty && q.P.Main; q.P.Set(blind); renderer.EnqueuePass(q.P); if (blind) renderer.EnqueuePass(q.B);
        }
        static readonly int AirBand = Shader.PropertyToID("_AirBand"), AirColor = Shader.PropertyToID("_AirColor"), AirMore = Shader.PropertyToID("_AirMore"), AirNoise = Shader.PropertyToID("_AirNoise"); static bool _airy;
        /// Telephones: the surfaces work out the mist themselves (Pal4Mist.hlsl). Mirrors show none.
        static void Breathe(Visuals v, Camera c, SceneView s)
        {
            bool on = Visuals.Thrifty && v != null && Visuals.Enhanced && c == v.Eye && s != null && s.Clouds != null && s.Clouds.On && s.Clouds.File.Misty && CloudNoise.Flat != null; if (!on) { if (_airy) Shader.SetGlobalVector(AirBand, Vector4.zero); _airy = false; return; }
            _airy = true; SceneClouds k = s.Clouds; CloudsFile f = k.File; float way = f.Direction * Mathf.Deg2Rad, far = k.Drift * 0.022f * 0.9f; Shader.SetGlobalTexture(AirNoise, CloudNoise.Flat); Shader.SetGlobalVector(AirBand, Band(k)); Shader.SetGlobalVector(AirColor, new Vector4(k.Haze.r, k.Haze.g, k.Haze.b, 1 / f.MistSize / 620)); Shader.SetGlobalVector(AirMore, new Vector4(Mathf.Repeat(Mathf.Sin(way) * far, 1), Mathf.Repeat(Mathf.Cos(way) * far, 1), 1 / Mathf.Clamp(f.MistTo, 40, 700), 0));
        }
        /// Where the mist lies, how dense it is, and how much of a thing it may hide.
        static Vector4 Band(SceneClouds k) { CloudsFile f = k.File; return new Vector4(k.Level + f.MistFrom, k.Level + f.MistTo, -Mathf.Log(1 - Mathf.Min(f.Mist, 0.98f)) / 1000 * 2.2f, f.MistMost); }

        /// How far up the highest point of the picture lies: the sine of its height above the horizon.
        static float Highest(Camera c) { float most = -1; for (int i = 0; i <= 8; i++) for (int y = 0; y < 2; y++) most = Mathf.Max(most, c.ViewportPointToRay(new Vector3(i / 8f, y, 0)).direction.y); return most; }
        /// Lays the finished clouds behind everything, within the pass that draws the rest.
        sealed class Behind : ScriptableRenderPass
        {
            readonly Set _q; sealed class Data { public TextureHandle From; public Material M; public TextureHandle To; } public Behind(Set q) { _q = q; renderPassEvent = RenderPassEvent.AfterRenderingSkybox; /* may draw on the screen itself: a picture between would cost as much as the clouds */ requiresIntermediateTexture = false; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); TextureHandle done = _q.Done; _q.Done = TextureHandle.nullHandle; if (!done.IsValid() || !res.activeColorTexture.IsValid()) return;
                using (var b = graph.AddRasterRenderPass<Data>("Clouds behind", out Data d)) { d.From = done; d.M = _q.M; d.To = res.activeColorTexture; b.UseTexture(done); b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read); b.SetRenderFunc(static (Data x, RasterGraphContext c) => { x.M.SetTexture(DoneTex, x.From); /* the screen may count from below */ Blitter.BlitTexture(c.cmd, x.From, c.GetTextureUVOrigin(x.From) == c.GetTextureUVOrigin(x.To) ? new Vector4(1, 1, 0, 0) : new Vector4(1, -1, 0, 1), x.M, 5); }); }
            }
            static readonly int DoneTex = Shader.PropertyToID("_CloudDone");
        }
        sealed class Pass : ScriptableRenderPass
        {
            public bool Skyey, Blind; public void Set(bool blind) { Blind = blind; renderPassEvent = blind ? RenderPassEvent.BeforeRenderingOpaques : RenderPassEvent.BeforeRenderingTransparents; ConfigureInput(blind ? ScriptableRenderPassInput.None : ScriptableRenderPassInput.Depth); requiresIntermediateTexture = !blind; }
            static readonly int NowId = Shader.PropertyToID("_CloudNow"), PastId = Shader.PropertyToID("_CloudPast"), DoneId = Shader.PropertyToID("_CloudDone"), MistId = Shader.PropertyToID("_CloudMist"); readonly Set _q; public SceneClouds Look; public Camera Eye; public bool Main;
            public Pass(Set q) { _q = q; renderPassEvent = RenderPassEvent.BeforeRenderingTransparents; /* the sky is laid over a picture, never over the screen itself */ requiresIntermediateTexture = true; ConfigureInput(ScriptableRenderPassInput.Depth); }
            sealed class Data { public TextureHandle From; public Material M; public int Pass; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var cam = frame.Get<UniversalCameraData>(); var res = frame.Get<UniversalResourceData>(); TextureHandle color = res.activeColorTexture, depth = Blind ? graph.defaultResources.blackTexture : res.cameraDepthTexture; CloudsFile f = Look.File; if (!color.IsValid() || !depth.IsValid() || f == null) return; Material m = _q.M; int part = Blind ? 4 : Visuals.Thrifty ? 3 : 2, w = Mathf.Max(1, (cam.cameraTargetDescriptor.width + part - 1) / part), h = Mathf.Max(1, (cam.cameraTargetDescriptor.height + part - 1) / part); bool sky = Skyey, mist = f.Misty && Main && !Blind;
                /* rays: the picture of a mirror is turned over and cut off aslant, so they come from its own matrix */ Matrix4x4 p = Main ? Eye.nonJitteredProjectionMatrix : Eye.projectionMatrix, back = p.inverse, view = Eye.worldToCameraMatrix; Matrix4x4 turn = view; turn.SetColumn(3, new Vector4(0, 0, 0, 1)); Matrix4x4 world = turn.inverse; Vector3 Ray(float x, float y) { Vector4 q = back * new Vector4(x, y, 0.3f, 1); Vector3 d = new Vector3(q.x, q.y, q.z) / q.w; d /= -d.z; /* one unit deep */ return world.MultiplyVector(d); }
                Vector3 r0 = Ray(-1, -1), rx = Ray(1, -1) - r0, ry = Ray(-1, 1) - r0; m.SetVector("_CloudRay0", r0); m.SetVector("_CloudRayX", rx); m.SetVector("_CloudRayY", ry); Vector3 at = view.inverse.MultiplyPoint3x4(Vector3.zero); m.SetVector("_CloudHalf", new Vector4(1f / w, 1f / h, w, h)); float way = f.Direction * Mathf.Deg2Rad; Vector2 wind = new Vector2(Mathf.Sin(way), Mathf.Cos(way)) * (Look.Drift * 0.022f); bool same = _q.W == w && _q.H == h && _q.Of == Look && Time.frameCount - _q.Frame <= 2 && Quaternion.Angle(_q.Turn, Eye.transform.rotation) < 25; float keep = Main && same ? 0.9f : 0;
                m.SetVector("_CloudWind", new Vector4(wind.x, wind.y, Look.Drift * 0.03f, keep)); m.SetVector("_CloudEye", new Vector4(at.x * 1.2e-4f, Mathf.Clamp(at.y * 2e-5f, -0.3f, 0.3f), at.z * 1.2e-4f, Main && !Visuals.Thrifty ? 112 : Main ? 64 : 48)); m.SetMatrix("_CloudWas", _q.Was); m.SetTexture("_CloudNoise", CloudNoise.Big); m.SetTexture("_CloudFine", CloudNoise.Fine);
                /* light is counted as light and not as numbers of a picture */ Vector4 L(Color c, float k) => new Vector4(c.r * c.r, c.g * c.g, c.b * c.b, k); m.SetVector("_CloudSun", Look.Sun); m.SetVector("_CloudLit", L(Look.Lit, 1.15f)); m.SetVector("_CloudShade", L(Look.Shade, 1)); float thick = 1.9f * f.Height; m.SetVector("_CloudShape", new Vector4(/* an overcast sky */ f.Cover > 0 ? Mathf.Lerp(f.Cover, Mathf.Max(f.Cover, 0.8f), WeatherView.Dull) : 0, f.Density, 1.25f, thick)); m.SetVector("_CloudMore", new Vector4(Mathf.Sin(f.Low * Mathf.Deg2Rad), Mathf.Sin(f.Full * Mathf.Deg2Rad), f.Size, Main ? Time.frameCount % 64 : 0));
                m.SetVector("_MistBand", Band(Look)); m.SetVector("_MistColor", new Vector4(Look.Haze.r, Look.Haze.g, Look.Haze.b, 1 / f.MistSize)); m.SetVector("_MistEye", new Vector4(at.x, at.y, at.z, Mathf.Clamp(f.MistTo, 40, 700))); CoreUtils.SetKeyword(m, "_PAL4_CLOUDS", sky); CoreUtils.SetKeyword(m, "_PAL4_MIST", mist); if (!sky && !mist) return;
                /* telephones make them anew for every second picture; for the one between, the last are moved along with the camera */ if (Blind) { bool rest = same && !_q.Rests && _q.Past[0] != null && Quaternion.Angle(_q.Turn, Eye.transform.rotation) < 5; _q.Rests = rest; if (rest) { _q.Frame = Time.frameCount; m.SetMatrix("_CloudThen", _q.Was); _q.Done = graph.ImportTexture(_q.Past[_q.Now]); return; } }
                var small = new TextureDesc(w, h) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, clearBuffer = false }; small.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat; TextureHandle Small(string name) { small.name = name; return graph.CreateTexture(small); }
                void Draw(string name, TextureHandle to, int pass, int id, params TextureHandle[] reads) { using (var b = graph.AddRasterRenderPass<Data>(name, out Data d)) { d.From = reads[0]; d.M = m; d.Pass = pass; foreach (TextureHandle r in reads) b.UseTexture(r); b.SetRenderAttachment(to, 0, pass == 3 ? AccessFlags.ReadWrite : AccessFlags.WriteAll); if (id != 0) b.SetGlobalTextureAfterPass(to, id); b.SetRenderFunc(static (Data x, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, x.From, new Vector4(1, 1, 0, 0), x.M, x.Pass)); } }
                TextureHandle done = depth, fog = depth; if (sky)
                {
                    TextureHandle now = Small("Clouds"); Draw("Clouds", now, Blind ? 4 : 0, NowId, depth); if (Main)
                    {
                        if (_q.W != w || _q.H != h || _q.Past[0] == null) for (int i = 0; i < 2; i++) { _q.Past[i]?.Release(); _q.Past[i] = RTHandles.Alloc(w, h, UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat, filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: "Clouds before " + i); }
                        _q.W = w; _q.H = h; m.SetTexture(PastId, _q.Past[_q.Now]); TextureHandle past = graph.ImportTexture(_q.Past[_q.Now]); _q.Now = 1 - _q.Now; done = graph.ImportTexture(_q.Past[_q.Now]); Draw("Clouds settle", done, 1, DoneId, now, past); Matrix4x4 all = p * turn; _q.Was = all; _q.Turn = Eye.transform.rotation; _q.Frame = Time.frameCount; _q.Of = Look; if (Blind) { m.SetMatrix("_CloudThen", all); _q.Done = done; return; }
                    }
                    else { done = Small("Clouds of the mirror"); Draw("Clouds settle", done, 1, DoneId, now); }
                }
                if (mist) { fog = Small("Mist"); Draw("Mist", fog, 2, MistId, depth); } if (sky && mist) Draw("Clouds and mist", color, 3, 0, depth, done, fog); else Draw("Clouds and mist", color, 3, 0, depth, sky ? done : fog);
            }
        }
    }
}
