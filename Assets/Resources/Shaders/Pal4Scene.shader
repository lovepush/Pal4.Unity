// Fixed-function look of PAL4. The light map term is the original ltMap.fx:
// VColor * (diffuse*light + diffuse*light*Brightness) * Saturation.
// The enhanced look adds contact shading and the shadows and glow of fires; without them the picture is the original one.
Shader "Pal4/Scene"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _LightTex ("Light map", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Saturation ("Saturation (rgb), brightness (a)", Vector) = (1,1,1,0)
        _Lit ("Ambient, diffuse, lit, has a light map", Vector) = (1,0,0,0)
        _Scroll ("UV scroll", Vector) = (0,0,0,0)
        _UvRow0 ("UV Row 0", Vector) = (1,0,0,0)
        _UvRow1 ("UV Row 1", Vector) = (0,1,0,0)
        _Cutoff ("Alpha cutoff", Float) = 0
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        _Cull ("Cull", Float) = 2
        _Fade ("Thin out in front of the player", Float) = 0
        _Away ("Lost in the distance", Range(0, 1)) = 0
        _Detail ("Light on the material (kind, strength), finer surface (kind, strength)", Vector) = (-1,0,-1,0)
        _Worn ("Has worn edges", Float) = 0
        _Crisp ("Trees: smooth edges of the leaves", Float) = 0
        _Twig ("Part of the picture with the twig", Vector) = (0,0,1,1)
        _BarkRun ("Size of the bark", Vector) = (1,1,0,0)
        _EnvTex ("What a polished surface reflects", 2D) = "black" {}
        _Env ("How strongly it does", Float) = 0
        _EnvOwn ("What it reflects takes on the colours of its own picture", Float) = 0
        _Attire ("Finish of what somebody wears (strength, has a picture of its own)", Vector) = (0,0,0,0)
        _FabricMore ("How thick its threads are, how uneven it is", Vector) = (1,1,0,0)
        _UnderA ("Part of the picture with painted hair, whose place strands take", Vector) = (0,0,0,0)
        _UnderB ("Another one", Vector) = (0,0,0,0) [HideInInspector] _UnderC ("A third one", Vector) = (0,0,0,0) [HideInInspector] _UnderD ("A fourth one", Vector) = (0,0,0,0) [HideInInspector] _UnderWhat ("What becomes of each: 0 gone, 1 skin at the roots, 2 the hide below fur, 3 a fringe of it", Vector) = (0,0,0,0)
        _Scalp ("Skin at the roots; painted on the head itself", Vector) = (0,0,0,0)
        _AttireTex ("What is metal, silk, leather, skin", 2D) = "black" {}
        _FabricTex ("Relief and shine of the cloth", 2D) = "gray" {}
        _Fabric ("Its weave (0 none), and the strength of relief, threads and shine", Vector) = (0,0,0,0)
        _Hero ("One of the party in a light of its own, has a relief of its own, is a face, needs no picture of its parts", Vector) = (0,0,0,0)
        _EyeA ("Where one eye lies in the picture", Vector) = (0,0,0,0) [HideInInspector] _EyeB ("The other one", Vector) = (0,0,0,0) [HideInInspector] _Ears ("The ears", Vector) = (0,0,0,0) [HideInInspector] _Gaze ("Where the eyes look to, how far they are shut, whether they can be seen", Vector) = (0,0,0,1)
        _LidTex ("The same face with closed eyes", 2D) = "white" {}
        _Own ("Drawn into a picture that is laid over another one", Float) = 0
        _NoFog ("Drawn as if there were no fog", Float) = 0
        _Apart ("An effect: drawn in a picture of its own while there is a lens; how much of it is spread out of focus, how much of a halo it gets there, and whether it belongs to a spell", Vector) = (0,0,0,0)
        _Person ("Somebody, who takes less of the shade where things touch", Float) = 0
        _Thick ("How thick it is at its thinnest: what is thin throws only a narrow shade where it lies", Float) = 10
        _Plain ("A mark that points at something: in full light, as the original draws everything", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _LightTex_ST; float4 _Color; float4 _Saturation; float4 _Lit; float4 _Scroll; float4 _UvRow0; float4 _UvRow1; float _Cutoff; float _SrcBlend; float _DstBlend; float _ZWrite; float _Cull; float _Fade; float _Away; float4 _MainTex_TexelSize; float4 _Detail; float _Worn; float _Crisp; float4 _Twig; float4 _BarkRun; float _Env; float _Own; float4 _Attire; float4 _Fabric; float4 _FabricMore; float4 _FabricTex_TexelSize; float4 _UnderA; float4 _UnderB; float4 _UnderC; float4 _UnderD; float4 _UnderWhat; float4 _Scalp; float _Person; float _Thick; float _NoFog; float4 _Hero; float4 _EyeA; float4 _EyeB; float4 _Ears; float4 _Gaze; float4 _Apart; float _Plain; float _EnvOwn;
            CBUFFER_END
            #include "Pal4Fog.hlsl"
            // Effects and the depth of field (LensFeature.cs). x: 1 they are left out here, 2 this is the picture of their own. Then for behind and before the sharp part: 1 / where it begins, radius for each unit of 1 / distance, largest radius, the smaller of the two circles; in points of a picture of half the size.
            float4 _PalApart, _PalApartFar, _PalApartNear, _PalApartSpell; // the last one: 1 / where it begins for the light of spells, behind and before
            /// How wide a point of an effect is spread at that distance: negative before the sharp part, positive behind it.
            float Spread(float z) { float i = 1.0 / max(z, 0.001); float2 from = lerp(float2(_PalApartFar.x, _PalApartNear.x), _PalApartSpell.xy, _Apart.w); return clamp((from.x - i) * _PalApartFar.y, 0.0, _PalApartFar.z) - clamp((i - from.y) * _PalApartNear.y, 0.0, _PalApartNear.z); }
            /// How far it is out of focus: 0 not at all, 1 altogether.
            float Softened(float r) { return smoothstep(0.3, 1.5, abs(r)); }
            float2 AnimUv(float2 uv) { return float2(dot(uv, _UvRow0.xy) + _UvRow0.z, dot(uv, _UvRow1.xy) + _UvRow1.z) + _Scroll.xy * _Time.y; }
            float4 _See; // x: distance of the player while the camera follows, 0 = off; y: aspect
            /// How much of a surface between the camera and the player is left.
            float Keep(float3 q)
            {
                /* fuller crowns would hide more: right before the lens they give way */ float near = _Crisp > 0.5 ? smoothstep(25.0, 105.0, q.z) : 1.0;
                if (_Fade < 0.5 || _See.x <= 150.0 || q.z >= _See.x * 0.64) return (1.0 - _Away) * near;
                float away = length(q.xy / q.z * float2(_See.y, 1.0)); float keep = max(smoothstep(0.3, 0.8, away), smoothstep(0.5, 0.64, q.z / _See.x)); return max(0.1, keep) * smoothstep(0.08, 0.35, q.z / _See.x) * (1.0 - _Away) * near;
            }
            /// The light somebody stands in, set for each body: red, green, blue, and a mark that there is one. The highest bit: this body has strands of hair.
            float3 Body() { uint u = unity_RendererUserValue; return (u >> 24 & 127u) == 0 || _Lit.z < 0.5 || _Plain > 0.5 ? 1.0 : float3(u & 255, u >> 8 & 255, u >> 16 & 255) / 255.0; }
            void Thin(float keep, float2 at) { uint2 c = uint2(at) & 3; const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; clip(keep - (m[c.y * 4 + c.x] + 0.5) / 16.0); }
            // Plants in the wind. TEXCOORD2 of a corner: how far it sways, how much it trembles, its height above the ground if feet bend it, and a number of its own.
            #if defined(_PAL4_WIND)
            #define SWAY float4 k : TEXCOORD2;
            float4 _WindWay; // where it blows to, how strongly, and its clock
            float _WindPast; // the clock one picture ago
            float4 _WindNear; float4 _WindFeet[8]; // where somebody walks or has walked; w: how much is left of it
            float3 Blow(float3 w, float4 k, float t)
            {
                float2 way = _WindWay.xy, side = float2(-way.y, way.x); float along = dot(w.xz, way), across = dot(w.xz, side); float3 o = w;
                float gust = 0.65 + 0.35 * sin(along * 0.0075 - t * 0.7 + 0.9 * sin(across * 0.006 + t * 0.21)), wave = sin(along * 0.024 - t * 1.55 + 0.8 * sin(across * 0.017 + t * 0.43)), tremble = sin(dot(w, float3(0.11, 0.07, 0.093)) + k.w * 6.2831853 + t * 4.3) * gust;
                float lean = (0.3 + 0.7 * wave) * gust * k.x; w.xz += (way * lean + side * (0.25 * k.x * sin(along * 0.031 + t * 1.13)) + (way + side) * (0.5 * tremble * k.y)) * _WindWay.z; w.y += (0.6 * tremble * k.y - 0.12 * abs(lean)) * _WindWay.z;
                if (k.z > 0.0 && distance(o.xz, _WindNear.xy) < _WindNear.z) { float3 best = 0; for (int i = 0; i < 8; i++) { float2 d = o.xz - _WindFeet[i].xz; float far = length(d), push = _WindFeet[i].w * saturate(1.0 - far / 36.0) * saturate(2.0 - abs(o.y - k.z - _WindFeet[i].y) / 20.0); if (push > best.z) best = float3(d / max(far, 1.0), push); } best.z = smoothstep(0.0, 0.75, best.z); w.xz += best.xy * (best.z * min(k.z * 0.8, 16.0)); w.y -= best.z * k.z * 0.5; }
                return w;
            }
            #define BLOWN(i) Blow(TransformObjectToWorld((i).p.xyz), (i).k, _WindWay.w)
            #else
            #define SWAY
            #define BLOWN(i) TransformObjectToWorld((i).p.xyz)
            #endif
            struct D { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; SWAY };
            struct F { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 uva : TEXCOORD1; float3 q : TEXCOORD2; };
            F deep(D i) { F o; o.p = TransformWorldToHClip(BLOWN(i)); o.q = o.p.xyw; o.n = TransformObjectToWorldNormal(i.n); o.uva = float3(AnimUv(i.uv), i.c.a * _Color.a); return o; }
            /// The picture of a tree. Close by it is drawn with round contours instead of the corners of its pixels, far away the leaves do not get lost.
            half4 Skin(float2 uv)
            {
                if (_Crisp < 0.5) return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float2 size = _MainTex_TexelSize.zw, dx = ddx(uv), dy = ddy(uv); float big = max(dot(dx * size, dx * size), dot(dy * size, dy * size)); half4 r;
                UNITY_BRANCH if (big < 0.7)
                {
                    float2 p = uv * size - 0.5, f = frac(p); p -= f; float2 f2 = f * f, f3 = f2 * f, w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0, w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0, w3 = f3 / 6.0, w2 = 1.0 - w0 - w1 - w3, a = w0 + w1, b = w2 + w3, p0 = (p - 0.5 + w1 / a) / size, p1 = (p + 1.5 + w3 / b) / size;
                    r = (SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, p0, 0) * a.x + SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(p1.x, p0.y), 0) * b.x) * a.y + (SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(p0.x, p1.y), 0) * a.x + SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, p1, 0) * b.x) * b.y; r.a *= 1.12;
                }
                else { r = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx, dy); r.a *= 1.0 + 0.16 * max(0.0, 0.5 * log2(big)); }
                r.a = min(r.a, 1.0); return r;
            }
            /// The pieces of a crown that is put together from the picture of a whole tree end in leaves and not in a straight cut.
            half Fringe(half a, float2 uv, half left) { if (_Crisp < 1.5) return a * left; half b = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, frac(uv * 1.9 + 0.17) * 0.6 + float2(0.2, 0.36), -0.9).a; return a * saturate(left * 1.9 - 0.95 * (1.0 - b) - 0.1); }
            /// The painted hair of a body that has strands (Strands.cs) is not drawn. It still gives depth and shadow. What is painted on the head itself is the skin at the roots, and a pelt the bare hide below its fur. 0: not here, 1: gone, 2: skin, 3: hide, 4: a fringe, whose hide ends well before the tips of its hairs do.
            bool Sheet(float2 uv, float4 r) { if (r.z <= r.x) return false; float2 q = float2(frac(uv.x), 1.0 - frac(uv.y)); return all(q >= r.xy) && all(q <= r.zw); }
            int Lies(float2 uv) { return Sheet(uv, _UnderA) ? 1 + (int)_UnderWhat.x : Sheet(uv, _UnderB) ? 1 + (int)_UnderWhat.y : Sheet(uv, _UnderC) ? 1 + (int)_UnderWhat.z : Sheet(uv, _UnderD) ? 1 + (int)_UnderWhat.w : 0; }
            int Below(float2 uv) { return _UnderA.z <= 0.0 || _Lit.z < 0.5 || (unity_RendererUserValue >> 31) == 0 ? 0 : Lies(uv); }
            /// The picture without a single stroke, as if it had only so many points on each side.
            half4 Plain(float2 uv, float side) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, max(0.0, log2(_MainTex_TexelSize.z / side))); }
            bool Lost(int what, float2 uv) { return what == 1 || what == 4 && Plain(uv, 32.0).a < 0.86; }
            /// Leaves out the same pixels as the picture does.
            void Holes(F i) { clip(Fringe(Skin(i.uva.xy).a, i.uva.xy, i.uva.z) - _Cutoff); float k = Keep(i.q); if (k < 1.0) Thin(k, i.p.xy); }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_vertex _ _PAL4_WIND
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            #pragma multi_compile_local _ _PAL4_DETAIL _PAL4_ATTIRE _PAL4_FABRIC _PAL4_HERO
            #pragma multi_compile_fragment _ _PAL4_THRIFTY
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            /* the party has all that the clothes have */
            #if defined(_PAL4_HERO)
            #define _PAL4_FABRIC
            #endif
            #if defined(_SCREEN_SPACE_OCCLUSION)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            /// The shading is measured on flat triangles, so every edge between two of them shows. It is spread over the neighbourhood on the same surface, small differences are left out, and rounded bodies take less of it.
            half Shade(float4 at, float depth)
            {
                if (depth > 2850.0) return 1.0;
                float2 uv = GetNormalizedScreenSpaceUV(at); bool body = _Person > 0.5; float reach = clamp((body ? 7.0 : 3.5) * abs(UNITY_MATRIX_P._m11) * 0.5 * _ScreenSize.y / max(depth, 1.0), 2.0, body ? 48.0 : 26.0);
                half sum = SampleAmbientOcclusion(uv), all = 1.0;
                half blend = saturate((reach - 2.0) * (1.0 / 1.6));
                if (blend > 0.01)
                {
                    float turn = frac(52.9829189 * frac(dot(at.xy, float2(0.06711056, 0.00583715)))) * 6.2831853; float s, c; sincos(turn, s, c); float2x2 r = float2x2(c, -s, s, c); float2 scale = _ScreenSize.zw * reach;
                    static const float2 disk[6] = { float2(0.288675, 0.0), float2(-0.368684, 0.337745), float2(0.056433, -0.643025), float2(0.464685, 0.606137), float2(-0.852762, -0.150987), float2(0.807821, -0.513899) };
                    /* a body is round, but made of few large triangles, and skin shows every grain: more and wider there */ static const float2 round[14] = { float2(0.1890, 0.0), float2(-0.2414, 0.2211), float2(0.0369, -0.4210), float2(0.3042, 0.3968), float2(-0.5583, -0.0988), float2(0.5288, -0.3364), float2(-0.1769, 0.6580), float2(-0.3374, -0.6496), float2(0.7319, 0.2673), float2(-0.7614, 0.3143), float2(0.3671, -0.7844), float2(0.2713, 0.8648), float2(-0.8176, -0.4738), float2(0.9591, -0.2108) };
                    UNITY_BRANCH if (body) { [unroll] for (int j = 0; j < 14; j++) { float2 q = uv + mul(r, round[j]) * scale; float d = LinearEyeDepth(SampleSceneDepth(q), _ZBufferParams); half w = saturate(1.0 - abs(d - depth) * (1.0 / 14.0)) * blend; sum += SampleAmbientOcclusion(q) * w; all += w; } }
                    else [unroll] for (int k = 0; k < 6; k++) { float2 q = uv + mul(r, disk[k]) * scale; float d = LinearEyeDepth(SampleSceneDepth(q), _ZBufferParams); half w = saturate(1.0 - abs(d - depth) * (1.0 / 9.0)) * blend; sum += SampleAmbientOcclusion(q) * w; all += w; }
                }
                half dark = 1.0 - sum / all, least = body ? 0.2 : 0.13; dark = saturate((dark - least) / (1.0 - least)); return 1.0 - dark * (_Lit.z < 0.5 ? 0.72 : body ? (_Hero.x > 0.5 ? 0.34 : 0.26) : 0.6);
            }
            #endif
            #if defined(_PAL4_DETAIL)
            #include "Pal4Surface.hlsl"
            #endif
            #if defined(_PAL4_ATTIRE) || defined(_PAL4_FABRIC)
            #include "Pal4Attire.hlsl"
            #endif
            #include "Pal4Mist.hlsl"
            TEXTURE2D(_BarkRelief); SAMPLER(sampler_BarkRelief);
            TEXTURE2D(_EnvTex); SAMPLER(sampler_EnvTex);
            TEXTURE2D_X(_PalContactTex); float4 _PalContact; // where things touch (ContactFeature.cs): something stands before the sun, something covers the sky; how much of each counts, w: there is such a picture
            float4 _FireReach; // x: how far the light of a fire goes
            float4 _SunShade, _SunDim; // how bright the ground is in the shade (w: the sun shines), and which part of the light is left there
            #if defined(_PAL4_FABRIC)
            #include "Pal4Fabric.hlsl"
            #if defined(_PAL4_HERO)
            #include "Pal4Hero.hlsl"
            #endif
            /* the place and the direction of a corner before the body moved */ #define BODYIN float3 rest : TEXCOORD5; float3 facing : TEXCOORD6;
            #else
            #define BODYIN
            #endif
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 worn : TEXCOORD3; SWAY BODYIN };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; /* z: a worn edge */ float3 uv1 : TEXCOORD1; float3 q : TEXCOORD2; float3 w : TEXCOORD3; float3 n : TEXCOORD4; BODYIN };
            V vert(A i)
            {
                V o; o.w = BLOWN(i); o.p = TransformWorldToHClip(o.w); o.q = o.p.xyw; if (_PalApart.x == 1.0 && _Apart.x > 0.5) o.p = float4(2.0, 2.0, 2.0, 1.0); o.uv = AnimUv(i.uv); o.uv1 = float3(i.uv1, _Worn > 0.5 ? i.worn.x : 0.0); o.c = i.c * _Color;
                o.n = TransformObjectToWorldNormal(i.n); float l = _Lit.x + _Lit.y * saturate(dot(o.n, normalize(float3(0.45, 0.8, -0.35)))); o.c.rgb *= lerp(1.0, l, _Lit.z) * Body();
                #if defined(_PAL4_FABRIC)
                o.rest = i.rest; o.facing = i.facing;
                #endif
                return o;
            }
            half4 frag(V i, half side : VFACE) : SV_Target
            {
                #if defined(_PAL4_ATTIRE) || defined(_PAL4_FABRIC)
                int root = Below(i.uv); if (Lost(root, i.uv)) discard;
                #endif
                half4 d = Skin(i.uv); half4 l = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv1.xy);
                half4 r = i.c * d; if (_Crisp > 1.5) r.a = Fringe(d.a, i.uv, i.c.a); r.rgb *= l.rgb * (1.0 + _Saturation.a) * _Saturation.rgb;
                half3 pure = r.rgb; half deep = 0.92;
                UNITY_BRANCH if (_Crisp > 0.5)
                {
                    /* the surface of a crown looks outwards, whichever side of a leaf is seen */ side = 1.0; float2 q = frac(i.uv); q.y = 1.0 - q.y; float2 run = i.uv * _BarkRun.xy, rx = ddx(run), ry = ddy(run);
                    if (all(q >= _Twig.xy - 0.004) && all(q <= _Twig.zw + 0.004)) { /* leaves let light through: a crown is never as dark as the shade of a wall, however many twigs lie above */ deep = 0.42; r.rgb *= 1.24 + 0.2 * normalize(i.n).y; if (_SunShade.w > 0.5) { half back = saturate(dot(normalize(i.w - _WorldSpaceCameraPos), _MainLightPosition.xyz)); r.rgb *= 1.0 + half3(0.34, 0.30, 0.10) * (back * back); } }
                    else { half b = SAMPLE_TEXTURE2D_GRAD(_BarkRelief, sampler_BarkRelief, run, rx, ry).r * 2.0; r.rgb *= lerp(1.0, 0.25 + 0.75 * b, 0.75 * (1.0 - smoothstep(300.0, 1300.0, i.q.z))) * 1.08; }
                }
                if (i.uv1.z > 0.0) r.rgb *= 1.0 + 0.26 * i.uv1.z * i.uv1.z * (1.0 - smoothstep(500.0, 1500.0, i.q.z));
                #if defined(_PAL4_CLIP)
                clip(r.a - _Cutoff);
                float keep = Keep(i.q); if (keep < 1.0) { if (_ZWrite < 0.5) r.a *= keep; else Thin(keep, i.p.xy); }
                #endif
                #if defined(_PAL4_DETAIL)
                half open = 1.0;
                #endif
                /* leaves touch each other everywhere, and veils are not in the picture of the depths */ half2 touch = 0.0;
                UNITY_BRANCH if (_PalContact.w > 0.5 && _ZWrite > 0.5 && _Crisp < 0.5 && (_DstBlend < 0.5 || _Cutoff > 0.3)) touch = SAMPLE_TEXTURE2D_X_LOD(_PalContactTex, sampler_PointClamp, GetNormalizedScreenSpaceUV(i.p), 0).rg * _PalContact.xy;
                /* a blade or a cord shades what it lies on, and stays clean itself: it is too narrow for the picture of the depths to tell which way it faces */ if (_Lit.z > 0.5) touch *= smoothstep(1.0, 8.0, _Thick);
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (_SunShade.w > 0.5 && _Lit.z < 0.5 && _DstBlend != 1.0)
                {
                    /* where the painted light is as dark as a shadow already, nothing more is taken away */
                    half gone = 1.0 - lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.w)), 1.0, GetMainLightShadowFade(i.w)); /* the shadow begins a little away from the foot: here is the rest of it */ gone = max(gone, touch.r);
                    #if defined(_PAL4_DETAIL)
                    open = 1.0 - gone;
                    #endif
                    if (gone > 0.004) { half3 e = l.rgb * (1.0 + _Saturation.a) * _Saturation.rgb; r.rgb *= lerp(1.0, _Lit.w > 0.5 ? min(1.0, _SunShade.rgb / max(e, 0.01)) : _SunDim.rgb, gone * deep); }
                }
                #endif
                /* people and things take no shadows from each other but this one, and none where the ground is in the shade and they are darker already (Sun.cs) */
                if (_Lit.z > 0.5 && touch.r > 0.004) { half low = lerp(1.0, _SunDim.g, 0.6), sunny = saturate((Body().g - low) / max(0.02, 1.0 - low)); r.rgb *= lerp(1.0, _SunDim.rgb, touch.r * sunny * (_Person > 0.5 ? 0.35 : 0.85)); }
                #if defined(_PAL4_DETAIL)
                {
                    float far = distance(i.w, _WorldSpaceCameraPos); half3 m = normalize(i.n) * (side < 0 ? -1.0 : 1.0); if (_Detail.z > -0.5) r.rgb = Finer(r.rgb, d.rgb, i.w, m, i.uv, far, i.p.xy);
                    if (_Detail.x > -0.5) { bool sun = _SunShade.w > 0.5; r.rgb = Lights(r.rgb, d.rgb, i.w, m, sun ? _MainLightPosition.xyz : normalize(half3(0.45, 0.8, -0.35)), sun ? 1.0 : 0.75, open, far, i.p.xy); }
                }
                #endif
                half3 worn = 0; /* the relief of the clothes, for the fires below */
                #if defined(_PAL4_ATTIRE) || defined(_PAL4_FABRIC)
                /* no stroke of the painted pelt is left to be seen */ if (root > 1) r.rgb = lerp(_Scalp.rgb, (root > 2 ? Plain(i.uv, 16.0).rgb : d.rgb) * 0.6, 0.5) * (root > 2 ? 1.2 : 1.0) * i.c.rgb * (0.85 + 0.15 * saturate(dot(normalize(i.n) * (side < 0 ? -1.0 : 1.0), _SunShade.w > 0.5 ? _MainLightPosition.xyz : normalize(half3(0.45, 0.8, -0.35)))));
                else if (_Attire.x > 0.0)
                {
                    bool sun = _SunShade.w > 0.5; half3 n = normalize(i.n) * (side < 0 ? -1.0 : 1.0), to = sun ? _MainLightPosition.xyz : normalize(half3(0.45, 0.8, -0.35));
                    #if defined(_PAL4_HERO)
                    /* what the place has taken away so far stays away */ /* a part of a colour that is not there at all tells nothing: there the others count, or a lid over a pupil without green would be magenta */ half3 had = i.c.rgb * d.rgb, gone = saturate(lerp((dot(r.rgb, 1.0) + 0.002) / (dot(had, 1.0) + 0.002), r.rgb / max(had, 0.004), saturate(had * 40.0))); r.rgb = Hero(d.rgb * _Color.rgb, i.w, n, i.uv, i.rest, i.facing, Body(), i.p.xy, worn) * gone;
                    #elif defined(_PAL4_FABRIC)
                    r.rgb = Fabric(r.rgb, d.rgb, i.w, n, i.uv, i.rest, i.facing, to, sun ? 1.0 : 0.6, i.c.rgb, worn);
                    #else
                    r.rgb = Attire(r.rgb, d.rgb, i.w, n, i.uv, to, sun ? 1.0 : 0.6, i.c.rgb);
                    #endif
                }
                #endif
                if (_ZWrite > 0.5)
                {
                    #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    if (count > 0)
                    {
                        float maxReach = max(1.0, _FireReach.x), invReach = 1.0 / maxReach, maxReachSq = maxReach * maxReach;
                        float3 n = dot(worn, worn) > 0.5 ? worn : normalize(i.n) * (side < 0 ? -1.0 : 1.0); half3 own = d.rgb * _Color.rgb; bool body = _Lit.z > 0.5;
                        for (uint k = 0; k < count; k++)
                        {
                            int idx = GetPerObjectLightIndex(k); float3 to = _AdditionalLightsPosition[idx].xyz - i.w; float distSq = dot(to, to); if (distSq >= maxReachSq) continue;
                            float far = sqrt(distSq), reach = 1.0 - far * invReach; reach *= reach; float facing = saturate(dot(n, to / max(far, 0.01)) * 0.7 + 0.3);
                            /* the light map already has the fire in it: it flickers a little brighter where the flame is seen, and what stands in its way takes some of it away */
                            if (body) { Light f = GetAdditionalPerObjectLight(idx, i.w); r.rgb += own * f.color * (reach * facing * 0.55); }
                            else { Light f = GetAdditionalLight(k, i.w, half4(1, 1, 1, 1)); r.rgb *= 1.0 + f.color * (reach * facing * f.shadowAttenuation * 0.7) - (1.0 - f.shadowAttenuation) * saturate(reach * 1.6) * 0.27; }
                        }
                    }
                    #endif
                    /* both tell of the same thing: the darker one counts, and of the other one a part */ half shade = 1.0, small = 1.0 - touch.g * (_Lit.z < 0.5 ? 0.75 : _Person > 0.5 ? 0.3 : 0.65);
                    #if defined(_SCREEN_SPACE_OCCLUSION)
                    /* veils are not in the picture of the depths: the shading there belongs to what is behind them */ if (_DstBlend < 0.5 || _Cutoff > 0.3) shade = lerp(1.0, Shade(i.p, i.q.z), deep < 0.9 ? 0.4 : 1.0);
                    #endif
                    r.rgb *= min(shade, small) * lerp(1.0, max(shade, small), 0.7);
                }
                /* a mark is no part of the place: nothing there shades it or lights it */ if (_Plain > 0.5) r.rgb = pure;
                /* the picture lies around the eye, not around the thing; its left is on the right, as in a mirror */
                UNITY_BRANCH if (_Env > 0.0) { float3 n = normalize(i.n); r.rgb += SAMPLE_TEXTURE2D(_EnvTex, sampler_EnvTex, 0.5 + 0.5 * float2(-dot(UNITY_MATRIX_V[0].xyz, n), dot(UNITY_MATRIX_V[1].xyz, n))).rgb * _Env * (_EnvOwn > 0.5 ? d.rgb : 1.0); }
                /* light that is only added gets weaker in the fog; everything else takes on its colour */ if (_PalFog.x > 0.5 && _NoFog < 0.5) { float left = FogLeft(i.q.z); r.rgb = _DstBlend == 1.0 ? r.rgb * left : FogOver(r.rgb, left); }
                #if defined(_PAL4_THRIFTY)
                r.rgb = Air(r.rgb, i.w, _DstBlend == 1.0);
                #endif
                /* the picture keeps how much is covered: light covers nothing, solid things all */ if (_Own > 0.5) { if (_DstBlend == 1.0) r = half4(r.rgb * r.a, 0.0); else if (_ZWrite > 0.5 && _DstBlend < 0.5) r.a = 1.0; }
                /* in the picture of the effects all is there with its own share already, less what the lens spreads */ if (_PalApart.x > 1.5) { half share = saturate(r.a); r = half4(saturate(r.rgb) * (_SrcBlend > 4.5 ? share : 1.0), _DstBlend == 1.0 ? 0.0 : _DstBlend < 0.5 ? 1.0 : share) * (1.0 - Softened(Spread(i.q.z)) * _Apart.y); }
                return r;
            }
            ENDHLSL
        }
        // The light of an effect by itself, drawn small for the glare in the lens (GlareFeature.cs). Light adds up, smoke and solid things lie before what is behind them.
        Pass
        {
            Name "Glare"
            Tags { "LightMode" = "Pal4Glare" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _PalGlareSize; // one point of the small picture, and how many there are
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float3 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = float3(AnimUv(i.uv), o.p.w); o.c = i.c * _Color; return o; }
            half4 frag(V i) : SV_Target
            {
                float there = LinearEyeDepth(SampleSceneDepth(i.p.xy * _PalGlareSize.xy), _ZBufferParams); clip(there - i.uv.z + 1.0 + 0.004 * i.uv.z); half4 r = i.c * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                if (_ZWrite > 0.5 && _DstBlend < 0.5) { clip(r.a - _Cutoff); return half4(r.rgb * 0.15, 1.0); } return half4(r.rgb * r.a, _DstBlend == 1.0 ? 0.0 : r.a);
            }
            ENDHLSL
        }
        // What the lens spreads of an effect (LensFeature.cs), drawn small: behind the sharp part and before it, each shared out to a smaller and a wider circle.
        Pass
        {
            Name "Haze"
            Tags { "LightMode" = "Pal4Haze" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _PalHazeSize; // one point of the small picture, and how many there are
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float3 uv : TEXCOORD0; };
            struct T { half4 far : SV_Target0; half4 farther : SV_Target1; half4 near : SV_Target2; half4 nearer : SV_Target3; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = float3(AnimUv(i.uv), o.p.w); o.c = i.c * _Color; if (_Apart.y + _Apart.z < 0.01) o.p = float4(2.0, 2.0, 2.0, 1.0); return o; }
            T frag(V i)
            {
                float s = Spread(i.uv.z), h = Softened(s) * (_Apart.y + (_DstBlend == 1.0 ? _Apart.z : 0.0)), there = LinearEyeDepth(SampleSceneDepth(i.p.xy * _PalHazeSize.xy), _ZBufferParams); clip(min(h - 0.004, there - i.uv.z + 1.0 + 0.004 * i.uv.z)); half4 r = i.c * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy); clip(r.a - _Cutoff);
                half share = saturate(r.a); r = half4(saturate(r.rgb) * (_SrcBlend > 4.5 ? share : 1.0), _DstBlend == 1.0 ? 0.0 : _DstBlend < 0.5 ? 1.0 : share) * h; float4 k = s > 0.0 ? _PalApartFar : _PalApartNear; half wide = saturate((abs(s) - k.w) / max(k.z - k.w, 0.001)); /* the two are put together as light, which goes by the square of the numbers */ half4 one = half4(r.rgb * sqrt(1.0 - wide), r.a * (1.0 - wide)), two = half4(r.rgb * sqrt(wide), r.a * wide);
                T o; o.far = s > 0.0 ? one : 0.0; o.farther = s > 0.0 ? two : 0.0; o.near = s > 0.0 ? 0.0 : one; o.nearer = s > 0.0 ? 0.0 : two; return o;
            }
            ENDHLSL
        }
        // The thin part that the first pass leaves out: veils, wings and halos of people, the soft border of leaves and railings.
        Pass
        {
            Name "Soft"
            Tags { "LightMode" = "Pal4Soft" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_vertex _ _PAL4_WIND
            #pragma multi_compile_fragment _ _PAL4_THRIFTY
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Pal4Mist.hlsl"
            float4 _SunShade, _SunDim;
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; SWAY };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float3 q : TEXCOORD1; float3 w : TEXCOORD2; };
            V vert(A i) { V o; o.w = BLOWN(i); o.p = TransformWorldToHClip(o.w); o.q = o.p.xyw; o.uv = float4(AnimUv(i.uv), i.uv1); o.c = i.c * _Color; o.c.rgb *= _Lit.x * Body(); return o; }
            half4 frag(V i) : SV_Target
            {
                /* the leaves of finer trees have a sharp border */ if (_Crisp > 0.5) discard;
                half4 r = i.c * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy); clip(_Cutoff - r.a); clip(r.a - 0.02); if (Below(i.uv.xy) > 0) discard; half3 l = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv.zw).rgb * (1.0 + _Saturation.a) * _Saturation.rgb; r.rgb *= l;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (_SunShade.w > 0.5 && _Lit.z < 0.5) { half gone = 1.0 - lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.w)), 1.0, GetMainLightShadowFade(i.w)); r.rgb *= lerp(1.0, _Lit.w > 0.5 ? min(1.0, _SunShade.rgb / max(l, 0.01)) : _SunDim.rgb, gone * 0.92); }
                #endif
                if (_NoFog < 0.5) r.rgb = FogOver(r.rgb, FogLeft(i.q.z));
                #if defined(_PAL4_THRIFTY)
                r.rgb = Air(r.rgb, i.w, false);
                #endif
                r.a *= Keep(i.q); return r;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_vertex _ _PAL4_WIND
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            half4 frag(F i) : SV_Target {
                #if defined(_PAL4_CLIP)
                Holes(i);
                #endif
                return i.p.z;
            }
            ENDHLSL
        }
        // People and things alone, for the small shade where they touch something (ContactFeature.cs). Render.Material turns it off for everything else.
        Pass
        {
            Name "Touch"
            Tags { "LightMode" = "Pal4Touch" }
            ZWrite On
            ColorMask RG
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            half4 frag(F i) : SV_Target {
                #if defined(_PAL4_CLIP)
                Holes(i);
                #endif
                return half4(saturate(_Thick / 16.0), _Person, 0, 0); // as in Pal4Contact.shader
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_vertex _ _PAL4_WIND
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            half4 frag(F i, half side : VFACE) : SV_Target {
                #if defined(_PAL4_CLIP)
                Holes(i);
                #endif
                return half4(normalize(i.n) * (side < 0 ? -1.0 : 1.0), 0.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex cast
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_vertex _ _PAL4_WIND
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            F cast(D i)
            {
                F o = deep(i); float3 w = BLOWN(i);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 to = normalize(_LightPosition - w);
                #else
                float3 to = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, o.n, to))); return o;
            }
            half4 frag(F i) : SV_Target {
                #if defined(_PAL4_CLIP)
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uva.xy).a * i.uva.z - max(_Cutoff, 0.01));
                #endif
                return 0;
            }
            ENDHLSL
        }
        // The shadow that one of the party throws on himself (HeroLamp.cs).
        Pass
        {
            Name "HeroShadow"
            Tags { "LightMode" = "Pal4HeroShadow" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex cast
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            float4x4 _HeroCast; float _HeroBald;
            F cast(D i) { F o = deep(i); o.p = mul(_HeroCast, float4(TransformObjectToWorld(i.p.xyz), 1.0)); return o; }
            half4 frag(F i) : SV_Target {
                #if defined(_PAL4_CLIP)
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uva.xy).a * i.uva.z - max(_Cutoff, 0.01));
                #endif
                /* strands throw their own */ if (_HeroBald > 0.5 && _UnderA.z > 0.0 && Lost(Lies(i.uva.xy), i.uva.xy)) discard; return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex move
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local_vertex _ _PAL4_WIND
            #pragma multi_compile_local_fragment _ _PAL4_CLIP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct M { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float3 old : TEXCOORD4; SWAY };
            struct G { F f; float4 now : TEXCOORD4; float4 was : TEXCOORD5; };
            G move(M i)
            {
                D d; d.p = i.p; d.n = i.n; d.c = i.c; d.uv = i.uv; G o;
                #if defined(_PAL4_WIND)
                d.k = i.k; o.f = deep(d); o.now = mul(_NonJitteredViewProjMatrix, float4(BLOWN(i), 1)); o.was = mul(_PrevViewProjMatrix, float4(Blow(mul(UNITY_PREV_MATRIX_M, float4(i.p.xyz, 1)).xyz, i.k, _WindPast), 1)); return o;
                #endif
                o.f = deep(d); o.now = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, float4(i.p.xyz, 1)));
                float4 old = unity_MotionVectorsParams.x == 1 ? float4(i.old, 1) : float4(i.p.xyz, 1); o.was = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, old)); return o;
            }
            float4 frag(G i) : SV_Target {
                #if defined(_PAL4_CLIP)
                Holes(i.f); if (Lost(Below(i.f.uva.xy), i.f.uva.xy)) discard;
                #endif
                return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.was), 0, 0);
            }
            ENDHLSL
        }
    }
}
