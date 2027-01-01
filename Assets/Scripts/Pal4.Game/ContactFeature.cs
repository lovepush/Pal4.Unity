// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The small dark place where things touch. The shading of corners (OcclusionFeature.cs) is too wide for it, the shadows in the sun begin a little away from the foot that throws them, and most places have no sun at all.
// So a short way is followed from every point of the picture, towards the sun and to all sides, to see whether somebody or something lies across it (Pal4Contact.shader); grass, leaves and walls do not count. The surfaces take it into their colour themselves (Pal4Scene.shader).

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    public sealed class ContactFeature : ScriptableRendererFeature
    {
        /* a person is 70 high: as far as the sun is followed, and the sky, and where it ends in the distance */ const float SunReach = 14, SkyReach = 11, Far = 1100;
        static readonly int OnId = Shader.PropertyToID("_PalContact"), TexId = Shader.PropertyToID("_PalContactTex"); /* for the tests */ public static int Pictures { get; private set; }
        /// Before every camera: mirrors and the pictures in the menus have none of their own, and must not take that of the scene.
        public static void Clear() => Shader.SetGlobalVector(OnId, Vector4.zero);
        Pass _pass; Material _paint; bool _missing;
        public override void Create() { Dispose(true); _missing = false; }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Visuals v = Visuals.Instance; if (v == null || v.Eye != data.cameraData.camera || !v.Contact || _missing) return;
            if (_paint == null) { var sh = Resources.Load<Shader>("Shaders/Pal4Contact"); if (sh == null || !sh.isSupported) { _missing = true; Debug.LogWarning("[contact] not possible here"); return; } _paint = CoreUtils.CreateEngineMaterial(sh); _pass = new Pass(_paint); }
            renderer.EnqueuePass(_pass); Pictures++;
        }
        protected override void Dispose(bool disposing) { _pass?.Release(); _pass = null; CoreUtils.Destroy(_paint); _paint = null; }

        sealed class Pass : ScriptableRenderPass
        {
            /* as they stand in the shader */ const int March = 0, Even = 1, Blocks = 2, Around = 3, Block16 = 16; static readonly ShaderTagId Tag = new ShaderTagId("Pal4Touch"); static readonly int DepthId = Shader.PropertyToID("_PalContactDepth"), ThingsId = Shader.PropertyToID("_PalContactThings"), ThickId = Shader.PropertyToID("_PalContactThick"), NearId = Shader.PropertyToID("_PalContactNear"), SizeId = Shader.PropertyToID("_PalContactSize"), EyeId = Shader.PropertyToID("_PalContactEye"), SunId = Shader.PropertyToID("_PalContactSun"), UpId = Shader.PropertyToID("_PalContactUp"), FromId = Shader.PropertyToID("_BlitTexture"), PlaceId = Shader.PropertyToID("_BlitScaleBias");
            readonly Material _m; RTHandle _done; sealed class Painted { public Material M; public int Part; public TextureHandle Depth, Things, Thick, Near, From; public Vector4 Size, Eye, Sun, Up, On; } sealed class Drawn { public RendererListHandle List; } static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Pass(Material m) { _m = m; /* the depths are drawn before everything else, like those for the corners */ renderPassEvent = RenderPassEvent.AfterRenderingPrePasses + 1; ConfigureInput(ScriptableRenderPassInput.Depth); }
            public void Release() { _done?.Release(); _done = null; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var cam = frame.Get<UniversalCameraData>(); TextureHandle depth = frame.Get<UniversalResourceData>().cameraDepthTexture; if (!depth.IsValid()) return;
                RenderTextureDescriptor s = cam.cameraTargetDescriptor; s.msaaSamples = 1; s.bindMS = false; s.useMipMap = false; s.depthStencilFormat = GraphicsFormat.None; s.graphicsFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R8G8_UNorm, GraphicsFormatUsage.Render) ? GraphicsFormat.R8G8_UNorm : GraphicsFormat.R8G8B8A8_UNorm;
                /* kept from picture to picture: it is read by whatever is drawn later, and nobody tells the graph about that */ RenderingUtils.ReAllocateHandleIfNeeded(ref _done, s, FilterMode.Point, TextureWrapMode.Clamp, name: "_PalContactTex"); TextureHandle done = graph.ImportTexture(_done), rough = UniversalRenderer.CreateRenderGraphTexture(graph, s, "Contact rough", false, FilterMode.Point, TextureWrapMode.Clamp);
                RenderTextureDescriptor deep = s; deep.graphicsFormat = GraphicsFormat.None; deep.depthStencilFormat = CoreUtils.GetDefaultDepthOnlyFormat(); TextureHandle things = UniversalRenderer.CreateRenderGraphTexture(graph, deep, "Contact things", true, FilterMode.Point, TextureWrapMode.Clamp);
                RenderTextureDescriptor flat = s; flat.graphicsFormat = s.graphicsFormat; TextureHandle thick = UniversalRenderer.CreateRenderGraphTexture(graph, flat, "Contact thick", true, FilterMode.Point, TextureWrapMode.Clamp);
                using (var b = graph.AddRasterRenderPass<Drawn>("Contact things", out Drawn d)) { UniversalRenderingData data = frame.Get<UniversalRenderingData>(); DrawingSettings draw = RenderingUtils.CreateDrawingSettings(Tag, data, cam, frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque); d.List = graph.CreateRendererList(new RendererListParams(data.cullResults, draw, new FilteringSettings(RenderQueueRange.all, cam.camera.cullingMask))); b.UseRendererList(d.List); b.SetRenderAttachment(thick, 0, AccessFlags.Write); b.SetRenderAttachmentDepth(things, AccessFlags.Write); b.AllowPassCulling(false); b.SetRenderFunc(static (Drawn x, RasterGraphContext c) => c.cmd.DrawRendererList(x.List)); }
                Matrix4x4 view = cam.GetViewMatrix(), lens = cam.GetProjectionMatrix(); Vector4 Seen(Vector3 way, float w) { Vector3 q = view.MultiplyVector(way).normalized; return new Vector4(q.x, q.y, -q.z, w); }
                SceneSun sun = SceneView.Live != null ? SceneView.Live.Sun : null; bool shines = sun != null && sun.On; Vector3 to = shines ? -(Quaternion.Euler(sun.Look.Pitch, sun.Look.Yaw, 0) * Vector3.forward) : Vector3.up;
                Vector4 size = new Vector4(s.width, s.height, 1f / s.width, 1f / s.height), eye = new Vector4(1 / lens.m00, 1 / lens.m11, SunReach, SkyReach), light = Seen(to, shines ? 1 : 0), up = Seen(Vector3.up, Far); /* clouds before the sun: as in Sun.cs */ var on = new Vector4(shines ? 1 - 0.9f * WeatherView.Dull : 0, 1, 0, 1);
                /* where nobody is near, nothing has to be looked for */ RenderTextureDescriptor few = s; few.width = (s.width + Block16 - 1) / Block16; few.height = (s.height + Block16 - 1) / Block16; few.graphicsFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, GraphicsFormatUsage.Render) ? GraphicsFormat.R16_SFloat : GraphicsFormat.R16G16B16A16_SFloat; TextureHandle blocks = UniversalRenderer.CreateRenderGraphTexture(graph, few, "Contact blocks", false, FilterMode.Point, TextureWrapMode.Clamp), near = UniversalRenderer.CreateRenderGraphTexture(graph, few, "Contact near", false, FilterMode.Point, TextureWrapMode.Clamp);
                void Step(string name, int part, TextureHandle from, TextureHandle into)
                {
                    using (var b = graph.AddRasterRenderPass<Painted>(name, out Painted d))
                    {
                        d.M = _m; d.Part = part; d.Depth = depth; d.Things = things; d.Thick = thick; d.Near = near; d.From = from; d.Size = size; d.Eye = eye; d.Sun = light; d.Up = up; d.On = on; if (part == March || part == Even) { b.UseTexture(depth); b.UseTexture(near); } if (part == March) { b.UseTexture(things); b.UseTexture(thick); } if (from.IsValid()) b.UseTexture(from); b.SetRenderAttachment(into, 0, AccessFlags.WriteAll); if (part == Even) { b.AllowGlobalStateModification(true); b.SetGlobalTextureAfterPass(into, TexId); } b.SetRenderFunc(static (Painted x, RasterGraphContext c) => Paint(x, c));
                    }
                }
                Step("Contact blocks", Blocks, things, blocks); Step("Contact near", Around, blocks, near); Step("Contact", March, default, rough); Step("Contact even", Even, rough, done);
            }
            static void Paint(Painted x, RasterGraphContext c)
            {
                Block.Clear(); if (x.Part == March || x.Part == Even) { Block.SetTexture(DepthId, x.Depth); Block.SetTexture(NearId, x.Near); } if (x.Part == March) { Block.SetTexture(ThingsId, x.Things); Block.SetTexture(ThickId, x.Thick); } if (x.From.IsValid()) Block.SetTexture(FromId, x.From); Block.SetVector(PlaceId, new Vector4(1, 1, 0, 0)); Block.SetVector(SizeId, x.Size); Block.SetVector(EyeId, x.Eye); Block.SetVector(SunId, x.Sun); Block.SetVector(UpId, x.Up); c.cmd.DrawProcedural(Matrix4x4.identity, x.M, x.Part, MeshTopology.Triangles, 3, 1, Block); if (x.Part == Even) c.cmd.SetGlobalVector(OnId, x.On);
            }
        }
    }
}
