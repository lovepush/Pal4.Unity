// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What strong light does inside a lens: a soft glow around it, a streak across the picture and faint mirror images on the other side of the middle. Only the light of effects does that (spells, the trails
// and sparks of weapons, signs on the ground): it is drawn once more by itself, small, behind whatever stands before it, so that a white wall or a bright sky never shines.

using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    public sealed class GlareFeature : ScriptableRendererFeature
    {
        /// Renderers with this mark give the light.
        const uint Mark = 1u << 7; static int _shone = -9; public static void Join(Renderer r) => r.renderingLayerMask |= Mark; public static void Leave(Renderer r) => r.renderingLayerMask &= ~Mark; public static bool Joined(Renderer r) => (r.renderingLayerMask & Mark) != 0; /* called in every picture in which such a thing is there; without any nothing is done at all */ public static void Shine() => _shone = Time.frameCount; public static bool Lit => Time.frameCount - _shone <= 1; /* for the tests */ public static int Pictures { get; private set; }
        Pass _pass; Material _paint; bool _missing;
        public override void Create() { CoreUtils.Destroy(_paint); _paint = null; _pass = null; _missing = false; }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Visuals v = Visuals.Instance; if (v == null || v.Eye != data.cameraData.camera || !Visuals.Glare || !Lit || _missing) return;
            if (_paint == null) { var sh = Resources.Load<Shader>("Shaders/Pal4Glare"); if (sh == null || !sh.isSupported) { _missing = true; Debug.LogWarning("[glare] not possible here"); return; } _paint = CoreUtils.CreateEngineMaterial(sh); _pass = new Pass(_paint); }
            renderer.EnqueuePass(_pass); Pictures++;
        }
        protected override void Dispose(bool disposing) { CoreUtils.Destroy(_paint); _paint = null; }

        sealed class Pass : ScriptableRenderPass
        {
            /* as they stand in the shader */ const int Bright = 0, Down = 1, Up = 2, Streak = 3, Whole = 4; static readonly ShaderTagId Tag = new ShaderTagId("Pal4Glare"); static readonly int SizeId = Shader.PropertyToID("_PalGlareSize"), FromId = Shader.PropertyToID("_BlitTexture"), PlaceId = Shader.PropertyToID("_BlitScaleBias"), OneId = Shader.PropertyToID("_PalGlareOne"), TwoId = Shader.PropertyToID("_PalGlareTwo"), ThreeId = Shader.PropertyToID("_PalGlareThree"), LookId = Shader.PropertyToID("_PalGlareLook");
            readonly Material _m; sealed class Drawn { public RendererListHandle List; public Vector4 Size; } sealed class Painted { public Material M; public int Part; public TextureHandle From, One, Two, Three; public Vector4 Size, Look; } static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Pass(Material m) { _m = m; renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1; requiresIntermediateTexture = true; ConfigureInput(ScriptableRenderPassInput.Depth); }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var cam = frame.Get<UniversalCameraData>(); var res = frame.Get<UniversalResourceData>(); TextureHandle source = res.activeColorTexture, depth = res.cameraDepthTexture; if (!source.IsValid() || !depth.IsValid() || res.isActiveTargetBackBuffer) return; int w = cam.cameraTargetDescriptor.width, h = cam.cameraTargetDescriptor.height; float wide = (float)w / h;
                TextureDesc full = source.GetDescriptor(graph); full.msaaSamples = MSAASamples.None; full.bindTextureMS = false; full.clearBuffer = false; full.name = "glare"; TextureHandle done = graph.CreateTexture(full); GraphicsFormat soft = SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Render) ? GraphicsFormat.B10G11R11_UFloatPack32 : GraphicsFormat.R16G16B16A16_SFloat;
                Vector2Int Size(int high) => new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(high * wide)), Mathf.Max(1, high)); TextureHandle Small(int high, string name, GraphicsFormat f, bool clear = false) { TextureDesc d = full; Vector2Int s = Size(high); d.sizeMode = TextureSizeMode.Explicit; d.width = s.x; d.height = s.y; d.format = f; d.filterMode = FilterMode.Bilinear; d.wrapMode = TextureWrapMode.Clamp; d.clearBuffer = clear; d.clearColor = Color.clear; d.name = name; return graph.CreateTexture(d); }
                /* the same number of lines whatever the picture has: the glow is as wide on every screen */ int lines = Mathf.Min(h, Visuals.Thrifty ? 270 : 480), first = Mathf.Min(h / 2, Visuals.Thrifty ? 160 : 240); TextureHandle light = Small(lines, "Glare light", GraphicsFormat.R16G16B16A16_SFloat, true);
                using (var b = graph.AddRasterRenderPass<Drawn>("Glare light", out Drawn d))
                {
                    UniversalRenderingData data = frame.Get<UniversalRenderingData>(); DrawingSettings draw = RenderingUtils.CreateDrawingSettings(Tag, data, cam, frame.Get<UniversalLightData>(), SortingCriteria.CommonTransparent); var only = new FilteringSettings(RenderQueueRange.all, cam.camera.cullingMask, Mark); d.List = graph.CreateRendererList(new RendererListParams(data.cullResults, draw, only)); Vector2Int s = Size(lines); d.Size = new Vector4(1f / s.x, 1f / s.y, s.x, s.y);
                    b.UseRendererList(d.List); b.UseTexture(depth); b.SetRenderAttachment(light, 0); b.AllowGlobalStateModification(true); b.SetRenderFunc(static (Drawn x, RasterGraphContext c) => { c.cmd.SetGlobalVector(SizeId, x.Size); c.cmd.DrawRendererList(x.List); });
                }
                TextureHandle Step(string name, int part, TextureHandle from, int fromHigh, TextureHandle to, float look = 0, TextureHandle one = default, TextureHandle two = default, TextureHandle three = default)
                {
                    using (var b = graph.AddRasterRenderPass<Painted>(name, out Painted d)) { Vector2Int s = Size(fromHigh); d.M = _m; d.Part = part; d.From = from; d.One = one; d.Two = two; d.Three = three; d.Size = new Vector4(1f / s.x, 1f / s.y, s.x, s.y); d.Look = new Vector4(look, wide, 0, 0); b.UseTexture(from); if (one.IsValid()) b.UseTexture(one); if (two.IsValid()) b.UseTexture(two); if (three.IsValid()) b.UseTexture(three); b.SetRenderAttachment(to, 0); b.SetRenderFunc(static (Painted x, RasterGraphContext c) => Paint(x, c)); } return to;
                }
                const int Levels = 5; var down = new TextureHandle[Levels]; int High(int i) => Mathf.Max(2, first >> i); down[0] = Step("Glare bright", Bright, light, lines, Small(High(0), "Glare 0", soft)); for (int i = 1; i < Levels; i++) down[i] = Step("Glare smaller", Down, down[i - 1], High(i - 1), Small(High(i), "Glare " + i, soft));
                TextureHandle glow = down[Levels - 1]; for (int i = Levels - 2; i >= 0; i--) glow = Step("Glare wider", Up, glow, High(i + 1), Small(High(i), "Glare glow " + i, soft), 0, down[i]);
                TextureHandle streak = down[1]; for (int i = 0; i < 3; i++) streak = Step("Glare streak", Streak, streak, High(1), Small(High(1), "Glare streak " + i, soft), i == 0 ? 1 : i == 1 ? 3 : 9);
                Step("Glare", Whole, source, h, done, Visuals.Thrifty ? 0 : 1, glow, streak, down[2]); res.cameraColor = done;
            }
            static void Paint(Painted x, RasterGraphContext c)
            {
                Block.Clear(); Block.SetTexture(FromId, x.From); if (x.One.IsValid()) Block.SetTexture(OneId, x.One); if (x.Two.IsValid()) Block.SetTexture(TwoId, x.Two); if (x.Three.IsValid()) Block.SetTexture(ThreeId, x.Three); Block.SetVector(PlaceId, new Vector4(1, 1, 0, 0)); Block.SetVector(SizeId, x.Size); Block.SetVector(LookId, x.Look); c.cmd.DrawProcedural(Matrix4x4.identity, x.M, x.Part, MeshTopology.Triangles, 3, 1, Block);
            }
        }
    }
}
