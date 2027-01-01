// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Depth of field. The player turns the view here, so while walking about only the far distance and what hangs right before the camera get soft; a talk softens what is behind the two, and only the
// shots of a story and the fights have somebody in focus as in a film. The idea to look for the speaker first and then for whoever fills the picture most is that of Pal3.Unity
// (https://github.com/0x7c13/Pal3.Unity), GPL-3.0, Copyright (c) 2026, Jiaqi (0x7c13) Liu.

using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    public enum Blur { Off = 0, Light = 1, Full = 2 }

    /// What a point of light far out of focus looks like: the opening of the lens.
    public enum Opening { Cinema = 0, Hexagon = 1, Heart = 2, Star = 3 }

    /// From where to where the picture is sharp.
    public sealed class Focus
    {
        public enum View { Free, Talk, Story, Fight }
        /// Where it begins to get soft, in units before the camera, and how wide a point is spread at the very end, as a part of the height of the picture: with a real lens that
        /// grows by one over the distance. Before the sharp part also where it is as soft as it gets.
        struct Range { public float FarFrom, Far, NearFrom, NearTo, Near; }
        public bool On { get; private set; } public View Mode { get; private set; } /* the distance of who or what matters */ public float Far { get; private set; } public Actor Subject { get; private set; } Vector3 _at; Quaternion _turn = Quaternion.identity; Vector3 _far, _near; /* the last two who spoke, and for how long nobody has */ Actor _now, _other; float _quiet;
        /// Everything between these two is as sharp as without the effect.
        public float SharpFrom => 1 / _near.x; public float SharpTo => 1 / _far.x;
        /// For the shader, which counts in one over the distance and in points of a picture of that height.
        public Vector4 Behind(float high) => new Vector4(_far.x, _far.y * high / Mathf.Max(1e-7f, _far.x), _far.y * high, 0); public Vector4 Before(float high) => new Vector4(_near.x, _near.z * high / Mathf.Max(1e-7f, _near.y - _near.x), _near.z * high, 0);
        /// In a fight everybody from the one who acts to the last one it is meant for is sharp, and so would be all the light between them. The light of a spell gets soft a little sooner on the way from the one who acts: 1 / where it begins, behind and before.
        public Vector4 Spell { get { if (Mode != View.Fight || Far <= 1) return new Vector4(_far.x, _near.x, 0, 0); return new Vector4(Mathf.Lerp(_far.x, Mathf.Max(_far.x, 1 / (Far * 1.08f + 45)), 0.5f), Mathf.Lerp(_near.x, Mathf.Min(_near.x, 1 / Mathf.Max(12, Far * 0.88f - 25)), 0.5f), 0, 0); } }
        /// Every frame, after the camera has moved.
        public void Aim(Main g, Camera eye, bool want)
        {
            SceneView s = SceneView.Live; if (!want) { On = false; Subject = null; return; } BattleView fight = g.Battle != null && !g.Battle.Quick ? g.Battle : null; if (!g.InGame || g.Loading || s == null || !s.Done || (fight != null ? !fight.Ready || !Options.LensFight : g.Player == null)) { On = false; Subject = _now = _other = null; return; }
            Transform t = eye.transform; bool story = fight != null || g.Rig.Scripted || EffectView.Watched, /* a wall pulls the view of the player nearer at once: no cut */ jump = !On || Quaternion.Angle(_turn, t.rotation) > 30 || (story || Mode >= View.Story) && Vector3.Distance(_at, t.position) > 150; _at = t.position; _turn = t.rotation; Actor who = fight == null && g.Ui.DialogOpen ? Speaker(g, s) : null; if (who != null && (Weight(eye, who) <= 0 || Hidden(eye, who, s))) who = null; Range r; View mode; float to; float wide = Options.Lens == Blur.Full ? 1 : 0.55f;
            /* both sides of a talk stay sharp, whoever speaks: two who answer each other would make the picture swing to and fro. It lasts until nobody has said anything for a moment; the shots of a story take longer between two lines */ if (who != null && who != _now) { _other = _now; _now = who; } if (g.Ui.DialogOpen) _quiet = 0; else if ((_quiet += Time.unscaledDeltaTime) > (story ? 4 : 0.5f)) _now = _other = null;
            float first = float.MaxValue, last = 0; void Keep(Actor a) { if (a == null || Weight(eye, a) <= 0 || Hidden(eye, a, s)) return; float z = Depth(eye, Middle(a)); first = Mathf.Min(first, z); last = Mathf.Max(last, z); } if (fight == null) { Keep(_now); Keep(_other); }
            bool acts = false; if (fight != null)
            {
                /* who acts and whom it is meant for, and while orders are given everybody; the shots of an effect show one of them close by, sometimes nobody */ mode = View.Fight; /* the lowest camera is the usual view of the fight */ bool shot = EffectView.Cameras > 1; Subject = null; void Whole(Actor a) { if (a != null && a.Reach(eye, ref first, ref last) && Subject == null) Subject = a; } Whole(fight.Doer); foreach (Actor a in fight.MeantFor) Whole(a); acts = last > 0;
                if (!acts) { float most = 0; foreach (Actor a in fight.Standing) { float w = Weight(eye, a) * (a == Subject ? 1.35f : 1); if (w > most) { most = w; Subject = a; } if (!shot) Keep(a); } if (shot) Keep(Subject); }
                to = Subject != null ? Depth(eye, Middle(Subject)) : 420; if (last <= 0) first = last = to; else to = Mathf.Clamp(to, first, last); r = new Range { FarFrom = last * 1.08f + 45, Far = 0.021f * wide * (Subject == null ? 0.4f : 1), NearFrom = Mathf.Max(12, first * 0.88f - 25), Near = 0.02f * wide }; r.NearTo = r.NearFrom * 0.35f;
            }
            else if (story)
            {
                mode = View.Story; Subject = who ?? Largest(g, eye, s); to = Depth(eye, Subject != null ? Middle(Subject) : g.Rig.Looked); if (to <= eye.nearClipPlane + 1) { On = false; return; }
                /* a view of the place without anybody is there to be looked at; and the further away somebody is, the less a lens takes away around them */ float k = Subject == null ? 0.45f : 1 - 0.5f * Mathf.SmoothStep(0, 1, (to - 450) / 1000); r = new Range { FarFrom = to * 1.2f + 45, Far = 0.021f * wide * k, NearFrom = to * 0.74f, NearTo = to * 0.25f, Near = 0.022f * wide * k };
                if (last > 0) { r.FarFrom = Mathf.Max(r.FarFrom, last * 1.1f + 40); r.NearFrom = Mathf.Min(r.NearFrom, first * 0.85f); r.NearTo = Mathf.Min(r.NearTo, r.NearFrom * 0.36f); }
            }
            else
            {
                Subject = who ?? g.Player; float own = to = Depth(eye, Middle(g.Player)); if (own <= eye.nearClipPlane + 1) { On = false; return; } if (who != null) to = Depth(eye, Middle(who)); mode = _now != null ? View.Talk : View.Free; last = Mathf.Max(last, own);
                /* the leaves before the camera, never the ground at the feet of the leader */ float before = Mathf.Min(Mathf.Min(170, own * 0.4f), first * 0.85f); r = new Range { NearFrom = before, NearTo = before * 0.35f, Near = 0.018f * wide };
                if (mode == View.Talk) { r.FarFrom = last * 1.3f + 130; r.Far = 0.017f * wide; } else { r.FarFrom = Mathf.Max(own * 2.3f, own + 480); r.Far = 0.0085f * wide; }
            }
            Mode = mode; Vector3 far = new Vector3(1 / r.FarFrom, r.Far, 0), near = new Vector3(1 / r.NearFrom, 1 / r.NearTo, r.Near);
            /* the eye needs a moment for somebody else, and longer when a talk begins or ends, but not after a cut */ float step = jump ? 1 : 1 - Mathf.Exp((story ? -9 : -4) * Time.unscaledDeltaTime); Far = Mathf.Lerp(Far, to, step); _far = Vector3.Lerp(_far, far, step); _near = Vector3.Lerp(_near, near, step); On = true;
            /* but whoever acts in a fight is never soft: a leap is quicker than the eye */ if (acts) { _far.x = Mathf.Min(_far.x, 1 / (last * 1.03f + 12)); float close = 1 / Mathf.Max(8, first * 0.95f - 12); if (_near.x < close) { _near.x = close; _near.y = Mathf.Max(_near.y, close * 2); } }
        }
        public static Vector3 Middle(Actor a) => a.transform.position + Vector3.up * a.Height * 0.5f; static float Depth(Camera eye, Vector3 p) => -eye.worldToCameraMatrix.MultiplyPoint3x4(p).z;
        /// Whoever is large and near the middle of a shot, and not somebody else at every step.
        Actor Largest(Main g, Camera eye, SceneView s)
        {
            Actor best = null; float most = 0; void Try(Actor a) { if (a == null) return; float w = Weight(eye, a) * (a == Subject ? 1.35f : 1); if (w > most && !Hidden(eye, a, s)) { most = w; best = a; } }
            for (int i = 0; i < 4; i++) Try(g.PlayerNow(i)); foreach (SceneNpcView v in s.Npcs) if (v.Visible && !v.Far) Try(v.Actor); return best;
        }
        /// Behind a wall: neither the head nor the body can be seen.
        static bool Hidden(Camera eye, Actor a, SceneView s) { Vector3 from = eye.transform.position; return s.Solid.Covers(from, Middle(a)) && s.Solid.Covers(from, a.transform.position + Vector3.up * a.Height * 0.93f); }
        /// The portrait beside the words carries the number of the model: 103A is somebody who looks like 103.
        internal static Actor Speaker(Main g, SceneView s)
        {
            string face = g.Speaker; int n = 0; while (!string.IsNullOrEmpty(face) && n < face.Length && char.IsDigit(face[n])) n++; if (n == 0) return null; string id = face.Substring(0, n); for (int i = 0; i < 4; i++) if (g.IsFace(i, id)) return g.PlayerNow(i);
            foreach (SceneNpcView v in s.Npcs) if (v.Visible && !v.Far && v.Actor != null && v.Actor.Model != null && v.Actor.Model.Id == id) return v.Actor; return null;
        }
        /// 0 outside the picture; more the larger somebody is and the nearer to its middle.
        static float Weight(Camera eye, Actor a)
        {
            if (a == null || !a.Visible || !a.gameObject.activeInHierarchy) return 0; Vector3 body = eye.WorldToViewportPoint(Middle(a)), head = eye.WorldToViewportPoint(a.transform.position + Vector3.up * a.Height * 0.93f); float near = eye.nearClipPlane; if (body.z <= near && head.z <= near) return 0;
            float m = Mathf.Max(body.z > near ? Margin(body) : 0, head.z > near ? Margin(head) : 0); return m <= 0 ? 0 : Mathf.SmoothStep(0, 1, m / 0.15f) * m * Mathf.Min(0.55f, a.Height / Mathf.Max(near, body.z)) * /* somebody's back right before the camera is not what it looks at */ Mathf.Clamp01((body.z - 30) / 40);
        }
        static float Margin(Vector3 v) => 0.5f - Mathf.Max(Mathf.Abs(v.x - 0.5f), Mathf.Abs(v.y - 0.5f));
    }

    public sealed class LensFeature : ScriptableRendererFeature
    {
        /// Effects have a picture of their own while there is a lens: they are not in the picture of the depths, and with everything else they would get as soft as whatever lies behind them. The renderers with this mark are left out at first (Pal4Scene.shader) and laid over the finished picture afterwards.
        const uint Mark = 1u << 6; static readonly int SoftId = Shader.PropertyToID("_Apart"), ApartId = Shader.PropertyToID("_PalApart");
        /// How soft it may get out of focus: 0 is always sharp, 1 as soft as anything else at that distance; between the two a sharp core is left. The halo comes on top of that, around light that has to stay sharp.
        public static void Apart(Renderer r, float soft, float halo = 0, bool spell = false) { r.renderingLayerMask |= Mark; if (r.sharedMaterial != null) r.sharedMaterial.SetVector(SoftId, new Vector4(1, soft, halo, spell ? 1 : 0)); }
        public static void Among(Renderer r) { r.renderingLayerMask &= ~Mark; if (r.sharedMaterial != null) r.sharedMaterial.SetVector(SoftId, Vector4.zero); }
        /* for the tests, the first one: as if they had no picture of their own */ public static bool Plain; public static bool Stands(Renderer r) => (r.renderingLayerMask & Mark) != 0; public static float Softness(Renderer r) => r.sharedMaterial != null ? r.sharedMaterial.GetVector(SoftId).y : 0; public static int Pictures { get; private set; }
        Pass _pass; Aside _aside; Material _paint; bool _missing;
        public override void Create() { CoreUtils.Destroy(_paint); _paint = null; _pass = null; _missing = false; }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Visuals v = Visuals.Instance; if (v == null || v.Eye != data.cameraData.camera || !v.Focus.On || _missing) return;
            if (_paint == null) { var sh = Resources.Load<Shader>("Shaders/Pal4Lens"); if (sh == null || !sh.isSupported) { _missing = true; Debug.LogWarning("[lens] not possible here"); return; } _paint = CoreUtils.CreateEngineMaterial(sh); _pass = new Pass(_paint); }
            _pass.At = v.Focus; _pass.Lit = GlareFeature.Lit && !Plain; if (_pass.Lit) { renderer.EnqueuePass(_aside ??= new Aside()); Pictures++; } renderer.EnqueuePass(_pass);
        }
        /// Tells the scene to leave the effects out until the lens draws them.
        sealed class Aside : ScriptableRenderPass
        {
            sealed class Nothing { } public Aside() { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame) { using (var b = graph.AddUnsafePass<Nothing>("Effects aside", out _)) { b.AllowPassCulling(false); b.AllowGlobalStateModification(true); b.SetRenderFunc(static (Nothing x, UnsafeGraphContext c) => c.cmd.SetGlobalVector(ApartId, new Vector4(1, 0, 0, 0))); } }
        }
        protected override void Dispose(bool disposing) { CoreUtils.Destroy(_paint); _paint = null; }

        // ---- the opening
        /// How far it is from the middle to the rim in that direction.
        static float Rim(Opening shape, float angle, Vector2[] rim)
        {
            if (shape == Opening.Cinema) { /* the squeezed glass of the films makes upright ovals */ float x = Mathf.Cos(angle) / 0.7f, y = Mathf.Sin(angle); return 1 / Mathf.Sqrt(x * x + y * y); }
            Vector2 d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)); float far = 0; for (int i = 0; i < rim.Length; i++) { Vector2 a = rim[i], e = rim[(i + 1) % rim.Length] - a; float c = d.x * e.y - d.y * e.x; if (Mathf.Abs(c) < 1e-6f) continue; float t = (a.x * e.y - a.y * e.x) / c, u = (a.x * d.y - a.y * d.x) / c; if (t > 0 && u >= -1e-4f && u <= 1.0001f) far = Mathf.Max(far, t); } return far;
        }
        static Vector2[] Corners(Opening shape)
        {
            if (shape == Opening.Hexagon) { var h = new Vector2[6]; for (int i = 0; i < 6; i++) h[i] = new Vector2(Mathf.Cos(i * Mathf.PI / 3), Mathf.Sin(i * Mathf.PI / 3)); return h; }
            if (shape == Opening.Star) { var s = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? 1 : 0.44f; s[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; } return s; }
            if (shape == Opening.Heart) { var s = new Vector2[64]; for (int i = 0; i < 64; i++) { float t = i * Mathf.PI / 32, x = Mathf.Sin(t); s[i] = new Vector2(16 * x * x * x, 13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t) + 2) / 16; } return s; } return null;
        }
        /// Points in rings from the middle to the rim, each with the area it stands for; every opening lets as much light through as a round one. Returns how many.
        public static int Points(Opening shape, bool fine, Vector4[] to)
        {
            Vector2[] rim = Corners(shape); int step = shape == Opening.Star ? 10 : shape == Opening.Heart ? 8 : 6, rings = fine ? (shape == Opening.Star ? 4 : 5) : 3, n = 0; float area = 0; for (int i = 0; i < 360; i++) { float r = Rim(shape, i * Mathf.Deg2Rad, rim); area += r * r / 360; } float size = 1 / Mathf.Sqrt(area), first = shape == Opening.Star ? Mathf.PI / 2 : 0;
            /* a point here gets the light of a point there, so the opening is turned round */ for (int k = 1; k <= rings; k++) for (int i = 0; i < k * step; i++) { float a = first + i * 2 * Mathf.PI / (k * step), r = Rim(shape, a, rim) * size, at = (float)k / rings; to[n++] = new Vector4(-Mathf.Cos(a) * r * at, -Mathf.Sin(a) * r * at, at, r * r * (k == rings ? 0.75f : 1)); } return n;
        }

        sealed class Pass : ScriptableRenderPass
        {
            /* as they stand in the shader */ const int Half = 0, Little = 1, Tile = 2, Widen = 3, Back = 4, Front = 5, Close = 6, Whole = 7, Shrink = 8, Tell = 9, Discs = 10; static readonly int HalfId = Shader.PropertyToID("_PalLensHalf"), HalfSizeId = Shader.PropertyToID("_PalLensHalf_TexelSize"), LittleId = Shader.PropertyToID("_PalLensSmall"), TileId = Shader.PropertyToID("_PalLensTile"), BackId = Shader.PropertyToID("_PalLensBack"), NearId = Shader.PropertyToID("_PalLensNear"), LensId = Shader.PropertyToID("_PalLens"), FrontId = Shader.PropertyToID("_PalLensFront"), LookId = Shader.PropertyToID("_PalLensLook"), ShapeId = Shader.PropertyToID("_PalLensShape"), SumId = Shader.PropertyToID("_PalLensSum");
            static readonly int OwnId = Shader.PropertyToID("_PalLensOwn"), WithId = Shader.PropertyToID("_PalLensApart"), HazeSizeId = Shader.PropertyToID("_PalHazeSize"), ReachId = Shader.PropertyToID("_PalHazeReach"), TellId = Shader.PropertyToID("_PalHazeTell"), HazeFarId = Shader.PropertyToID("_PalHazeFar"), HazeNearId = Shader.PropertyToID("_PalHazeNear"), ApartFarId = Shader.PropertyToID("_PalApartFar"), ApartNearId = Shader.PropertyToID("_PalApartNear"), SpellId = Shader.PropertyToID("_PalApartSpell"), FromId = Shader.PropertyToID("_PalHazeFrom"), PlaceId = Shader.PropertyToID("_BlitScaleBias"); static readonly int[] PartIds = { Shader.PropertyToID("_PalHazeA"), Shader.PropertyToID("_PalHazeB"), Shader.PropertyToID("_PalHazeC"), Shader.PropertyToID("_PalHazeD") };
            static readonly ShaderTagId Scene = new ShaderTagId("UniversalForward"), Haze = new ShaderTagId("Pal4Haze"); static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock(); sealed class Drawn { public RendererListHandle Solid, Thin; public Vector4 Mode, Far, Near, Spell, Size; } sealed class Painted { public Material M; public int Part; public Vector4 Size, Reach; public readonly TextureHandle[] From = new TextureHandle[4]; public TextureHandle Tell; }
            readonly Material _m; public Focus At; /* there are effects */ public bool Lit; readonly Vector4[] _points = new Vector4[128]; int _count, _made = -1;
            public Pass(Material m) { _m = m; renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing; requiresIntermediateTexture = true; ConfigureInput(ScriptableRenderPassInput.Depth); }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var cam = frame.Get<UniversalCameraData>(); var res = frame.Get<UniversalResourceData>(); TextureHandle source = res.activeColorTexture, depth = res.cameraDepthTexture; if (!source.IsValid() || !depth.IsValid() || res.isActiveTargetBackBuffer) { if (Lit && source.IsValid()) Effects(graph, frame, source, false); return; }
                int w = cam.cameraTargetDescriptor.width, h = cam.cameraTargetDescriptor.height, hw = Mathf.Max(1, (w + 1) / 2), hh = Mathf.Max(1, (h + 1) / 2), want = (int)Options.LensShape * 2 + (Options.Lens == Blur.Full ? 1 : 0);
                if (want != _made || _m.GetFloat(SumId) <= 0) { _made = want; _count = Points(Options.LensShape, Options.Lens == Blur.Full, _points); float sum = 1; for (int i = 0; i < _count; i++) sum += _points[i].w; _m.SetVectorArray(ShapeId, _points); _m.SetFloat(SumId, sum); }
                _m.SetVector(LensId, At.Behind(hh)); _m.SetVector(FrontId, At.Before(hh)); _m.SetVector(LookId, new Vector4(Options.Swirl ? 1 : 0, Options.Vignette ? 0.62f : 0, _count, (float)w / h)); _m.SetVector(HalfSizeId, new Vector4(1f / hw, 1f / hh, hw, hh));
                TextureDesc full = source.GetDescriptor(graph); full.msaaSamples = MSAASamples.None; full.bindTextureMS = false; full.clearBuffer = false; full.name = "lens"; TextureHandle done = graph.CreateTexture(full);
                TextureHandle Small(int part, string name) { TextureDesc d = full; d.sizeMode = TextureSizeMode.Explicit; d.width = Mathf.Max(1, (w + part - 1) / part); d.height = Mathf.Max(1, (h + part - 1) / part); d.format = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat; d.filterMode = FilterMode.Bilinear; d.name = name; return graph.CreateTexture(d); }
                TextureHandle Step(TextureHandle from, int part, int pass, string name, int id, params TextureHandle[] reads) { TextureHandle to = Small(part, name); using (var p = graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(from, to, _m, pass), name, true)) { foreach (TextureHandle r in reads) p.UseTexture(r); if (id != 0) p.SetGlobalTextureAfterPass(to, id); } return to; }
                TextureHandle half = Step(source, 2, Half, "Lens half", HalfId, depth), small = Step(half, 4, Little, "Lens small", LittleId), tile = Step(Step(small, 16, Tile, "Lens squares", 0), 16, Widen, "Lens reach", TileId);
                TextureHandle back = Step(Step(half, 2, Back, "Lens behind", 0, small), 2, Close, "Lens behind closed", BackId), front = Step(Step(half, 2, Front, "Lens before", 0, small, tile), 2, Close, "Lens before closed", NearId);
                TextureHandle own = default, far = default, near = default; _m.SetFloat(WithId, Lit ? 1 : 0); _m.SetVector(FromId, new Vector4(At.Spell.x, Spread(hh).far.y, 0, 0)); if (Lit)
                {
                    TextureDesc d = res.activeDepthTexture.GetDescriptor(graph); d.format = GraphicsFormat.R8G8B8A8_UNorm; d.bindTextureMS = false; d.clearBuffer = true; d.clearColor = Color.clear; d.filterMode = FilterMode.Point; d.name = "Effects apart"; own = graph.CreateTexture(d); Effects(graph, frame, own, true); Light(graph, frame, full, depth, w, h, out far, out near);
                }
                using (var p = graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, done, _m, Whole), "Lens", true)) { p.UseTexture(depth); p.UseTexture(back); p.UseTexture(front); if (Lit) { p.UseTexture(own); p.UseTexture(far); p.UseTexture(near); } } res.cameraColor = done;
            }
            /// How far the light of an effect is spread behind and before the sharp part. Light is worth more of it than a wall: it is what a lens makes pictures of its opening from. The last number is the smaller of the two circles.
            (Vector4 far, Vector4 near) Spread(int high) { Vector4 a = At.Behind(high), b = At.Before(high); const float More = 1.35f; a.y *= More; a.z *= More; b.y *= More; b.z *= More; a.w = Mathf.Max(1.5f, a.z * 0.3f); b.w = Mathf.Max(1.5f, b.z * 0.3f); return (a, b); }
            /// The effects by themselves, behind whatever stands before them; or, if there can be no lens, where they would have been.
            void Effects(RenderGraph graph, ContextContainer frame, TextureHandle to, bool apart)
            {
                var cam = frame.Get<UniversalCameraData>(); var res = frame.Get<UniversalResourceData>(); var data = frame.Get<UniversalRenderingData>(); using (var b = graph.AddRasterRenderPass<Drawn>("Effects apart", out Drawn d))
                {
                    RendererListHandle List(RenderQueueRange which)
                    {
                        DrawingSettings draw = RenderingUtils.CreateDrawingSettings(Scene, data, cam, frame.Get<UniversalLightData>(), SortingCriteria.CommonTransparent); var p = new RendererListParams(data.cullResults, draw, new FilteringSettings(which, cam.camera.cullingMask, Mark)); if (!apart) return graph.CreateRendererList(p);
                        /* everything comes with its own share in it already */ var over = new RenderTargetBlendState(ColorWriteMask.All, BlendMode.One, BlendMode.OneMinusSrcAlpha, BlendMode.One, BlendMode.OneMinusSrcAlpha); p.tagValues = new NativeArray<ShaderTagId>(1, Allocator.Temp) { [0] = ShaderTagId.none }; p.stateBlocks = new NativeArray<RenderStateBlock>(1, Allocator.Temp) { [0] = new RenderStateBlock(RenderStateMask.Blend) { blendState = new BlendState { blendState0 = over } } }; p.isPassTagName = false; return graph.CreateRendererList(p);
                    }
                    /* solid ones first, as in the scene */ d.Solid = List(RenderQueueRange.opaque); d.Thin = List(RenderQueueRange.transparent); (d.Far, d.Near) = Spread(Mathf.Max(1, (cam.cameraTargetDescriptor.height + 1) / 2)); d.Spell = At.Spell; d.Mode = new Vector4(apart ? 2 : 0, 0, 0, 0);
                    b.UseRendererList(d.Solid); b.UseRendererList(d.Thin); b.UseAllGlobalTextures(true); b.SetRenderAttachment(to, 0); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.ReadWrite); b.AllowPassCulling(false); b.AllowGlobalStateModification(true); if (apart) b.SetGlobalTextureAfterPass(to, OwnId);
                    b.SetRenderFunc(static (Drawn x, RasterGraphContext c) => { c.cmd.SetGlobalVector(ApartFarId, x.Far); c.cmd.SetGlobalVector(ApartNearId, x.Near); c.cmd.SetGlobalVector(SpellId, x.Spell); c.cmd.SetGlobalVector(ApartId, x.Mode); c.cmd.DrawRendererList(x.Solid); c.cmd.DrawRendererList(x.Thin); c.cmd.SetGlobalVector(ApartId, Vector4.zero); });
                }
            }
            /// What is spread of them, as pictures of the opening. The same number of lines whatever the picture has.
            void Light(RenderGraph graph, ContextContainer frame, TextureDesc full, TextureHandle depth, int w, int h, out TextureHandle far, out TextureHandle near)
            {
                var cam = frame.Get<UniversalCameraData>(); var data = frame.Get<UniversalRenderingData>(); int hw = Mathf.Max(1, (w + 1) / 2), hh = Mathf.Max(1, (h + 1) / 2), lines = Mathf.Max(8, Mathf.Min(hh / 2, Visuals.Thrifty ? 180 : 270)), row = Mathf.Max(8, Mathf.RoundToInt((float)lines * w / h)); (Vector4 a, Vector4 z) = Spread(hh); float part = (float)lines / hh; Vector4 One(int x, int y) => new Vector4(1f / x, 1f / y, x, y); var reach = new Vector4(a.w, a.z, z.w, z.z) * part;
                TextureHandle Make(int x, int y, GraphicsFormat f, string name, bool clear) { TextureDesc d = full; d.sizeMode = TextureSizeMode.Explicit; d.width = x; d.height = y; d.format = f; d.filterMode = FilterMode.Bilinear; d.wrapMode = TextureWrapMode.Clamp; d.clearBuffer = clear; d.clearColor = Color.clear; d.name = name; return graph.CreateTexture(d); }
                var light = new TextureHandle[4]; var small = new TextureHandle[4]; for (int i = 0; i < 4; i++) { light[i] = Make(hw, hh, GraphicsFormat.R8G8B8A8_UNorm, "Haze " + i, true); small[i] = Make(row, lines, GraphicsFormat.R16G16B16A16_SFloat, "Haze small " + i, false); }
                using (var b = graph.AddRasterRenderPass<Drawn>("Haze", out Drawn d))
                {
                    DrawingSettings draw = RenderingUtils.CreateDrawingSettings(Haze, data, cam, frame.Get<UniversalLightData>(), SortingCriteria.CommonTransparent); d.Thin = graph.CreateRendererList(new RendererListParams(data.cullResults, draw, new FilteringSettings(RenderQueueRange.all, cam.camera.cullingMask, Mark))); d.Far = a; d.Near = z; d.Spell = At.Spell; d.Size = One(hw, hh);
                    b.UseRendererList(d.Thin); b.UseTexture(depth); for (int i = 0; i < 4; i++) b.SetRenderAttachment(light[i], i); b.AllowGlobalStateModification(true); b.SetRenderFunc(static (Drawn x, RasterGraphContext c) => { c.cmd.SetGlobalVector(HazeSizeId, x.Size); c.cmd.SetGlobalVector(ApartFarId, x.Far); c.cmd.SetGlobalVector(ApartNearId, x.Near); c.cmd.SetGlobalVector(SpellId, x.Spell); c.cmd.DrawRendererList(x.Thin); });
                }
                void Step(string name, int pass, TextureHandle[] from, Vector4 size, TextureHandle tell, params TextureHandle[] to)
                {
                    using (var b = graph.AddRasterRenderPass<Painted>(name, out Painted d)) { d.M = _m; d.Part = pass; d.Size = size; d.Reach = reach; d.Tell = tell; for (int i = 0; i < 4; i++) { d.From[i] = from[i]; b.UseTexture(from[i]); } if (tell.IsValid()) b.UseTexture(tell); for (int i = 0; i < to.Length; i++) b.SetRenderAttachment(to[i], i); if (pass == Discs) { b.SetGlobalTextureAfterPass(to[0], HazeFarId); b.SetGlobalTextureAfterPass(to[1], HazeNearId); } b.SetRenderFunc(static (Painted x, RasterGraphContext c) => Paint(x, c)); }
                }
                TextureHandle told = Make((row + 7) / 8, (lines + 7) / 8, GraphicsFormat.R8G8B8A8_UNorm, "Haze told", false); far = Make(row, lines, GraphicsFormat.R16G16B16A16_SFloat, "Haze behind", false); near = Make(row, lines, GraphicsFormat.R16G16B16A16_SFloat, "Haze before", false);
                Step("Haze small", Shrink, light, One(hw, hh), default, small); Step("Haze told", Tell, small, One(row, lines), default, told); Step("Haze discs", Discs, small, One(row, lines), told, far, near);
            }
            static void Paint(Painted x, RasterGraphContext c) { Block.Clear(); for (int i = 0; i < 4; i++) Block.SetTexture(PartIds[i], x.From[i]); if (x.Tell.IsValid()) Block.SetTexture(TellId, x.Tell); Block.SetVector(PlaceId, new Vector4(1, 1, 0, 0)); Block.SetVector(HazeSizeId, x.Size); Block.SetVector(ReachId, x.Reach); c.cmd.DrawProcedural(Matrix4x4.identity, x.M, x.Part, MeshTopology.Triangles, 3, 1, Block); }
        }
    }
}
