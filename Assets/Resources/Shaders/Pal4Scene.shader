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
        _Own ("Drawn into a picture that is laid over another one", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _LightTex_ST; float4 _Color; float4 _Saturation; float4 _Lit; float4 _Scroll; float4 _UvRow0; float4 _UvRow1; float _Cutoff; float _SrcBlend; float _DstBlend; float _ZWrite; float _Cull; float _Fade; float _Away; float4 _MainTex_TexelSize; float4 _Detail; float _Worn; float _Crisp; float4 _Twig; float4 _BarkRun; float _Env; float _Own;
            CBUFFER_END
            float2 AnimUv(float2 uv) { return float2(dot(uv, _UvRow0.xy) + _UvRow0.z, dot(uv, _UvRow1.xy) + _UvRow1.z) + _Scroll.xy * _Time.y; }
            float4 _See; // x: distance of the player while the camera follows, 0 = off; y: aspect
            /// How much of a surface between the camera and the player is left.
            float Keep(float3 q)
            {
                /* fuller crowns would hide more: right before the lens they give way */ float near = _Crisp > 0.5 ? smoothstep(25.0, 105.0, q.z) : 1.0;
                if (_Fade < 0.5 || _See.x <= 150.0 || q.z >= _See.x * 0.64) return (1.0 - _Away) * near;
                float away = length(q.xy / q.z * float2(_See.y, 1.0)); float keep = max(smoothstep(0.3, 0.8, away), smoothstep(0.5, 0.64, q.z / _See.x)); return max(0.1, keep) * smoothstep(0.08, 0.35, q.z / _See.x) * (1.0 - _Away) * near;
            }
            /// The light somebody stands in, set for each body: red, green, blue, and a mark that there is one.
            float3 Body() { uint u = unity_RendererUserValue; return u >> 24 == 0 || _Lit.z < 0.5 ? 1.0 : float3(u & 255, u >> 8 & 255, u >> 16 & 255) / 255.0; }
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
            #pragma multi_compile_local_fragment _ _PAL4_DETAIL
            #pragma multi_compile_fragment _ _PAL4_THRIFTY
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(_SCREEN_SPACE_OCCLUSION)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            /// The shading is measured on flat triangles, so every edge between two of them shows. It is spread over the neighbourhood on the same surface, small differences are left out, and rounded bodies take less of it.
            half Shade(float4 at, float depth)
            {
                if (depth > 2850.0) return 1.0;
                float2 uv = GetNormalizedScreenSpaceUV(at); float reach = clamp(5.0 * abs(UNITY_MATRIX_P._m11) * 0.5 * _ScreenSize.y / max(depth, 1.0), 2.0, 26.0);
                half sum = SampleAmbientOcclusion(uv), all = 1.0;
                half blend = saturate((reach - 2.0) * (1.0 / 1.6));
                if (blend > 0.01)
                {
                    float turn = frac(52.9829189 * frac(dot(at.xy, float2(0.06711056, 0.00583715)))) * 6.2831853; float s, c; sincos(turn, s, c); float2x2 r = float2x2(c, -s, s, c); float2 scale = _ScreenSize.zw * reach;
                    static const float2 disk[6] = { float2(0.288675, 0.0), float2(-0.368684, 0.337745), float2(0.056433, -0.643025), float2(0.464685, 0.606137), float2(-0.852762, -0.150987), float2(0.807821, -0.513899) };
                    [unroll] for (int k = 0; k < 6; k++) { float2 q = uv + mul(r, disk[k]) * scale; float d = LinearEyeDepth(SampleSceneDepth(q), _ZBufferParams); half w = saturate(1.0 - abs(d - depth) * (1.0 / 9.0)) * blend; sum += SampleAmbientOcclusion(q) * w; all += w; }
                }
                half dark = 1.0 - sum / all; dark = saturate((dark - 0.13) * (1.0 / 0.87)); return 1.0 - dark * (_Lit.z > 0.5 ? 0.42 : 0.72);
            }
            #endif
            #if defined(_PAL4_DETAIL)
            #include "Pal4Surface.hlsl"
            #endif
            #include "Pal4Mist.hlsl"
            TEXTURE2D(_BarkRelief); SAMPLER(sampler_BarkRelief);
            TEXTURE2D(_EnvTex); SAMPLER(sampler_EnvTex);
            float4 _FireReach; // x: how far the light of a fire goes
            float4 _SunShade, _SunDim; // how bright the ground is in the shade (w: the sun shines), and which part of the light is left there
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 worn : TEXCOORD3; SWAY };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; /* z: a worn edge */ float3 uv1 : TEXCOORD1; float3 q : TEXCOORD2; float3 w : TEXCOORD3; float3 n : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.w = BLOWN(i); o.p = TransformWorldToHClip(o.w); o.q = o.p.xyw; o.uv = AnimUv(i.uv); o.uv1 = float3(i.uv1, _Worn > 0.5 ? i.worn.x : 0.0); o.c = i.c * _Color;
                o.n = TransformObjectToWorldNormal(i.n); float l = _Lit.x + _Lit.y * saturate(dot(o.n, normalize(float3(0.45, 0.8, -0.35)))); o.c.rgb *= lerp(1.0, l, _Lit.z) * Body(); return o;
            }
            half4 frag(V i, half side : VFACE) : SV_Target
            {
                half4 d = Skin(i.uv); half4 l = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv1.xy);
                half4 r = i.c * d; if (_Crisp > 1.5) r.a = Fringe(d.a, i.uv, i.c.a); r.rgb *= l.rgb * (1.0 + _Saturation.a) * _Saturation.rgb;
                half deep = 0.92;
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
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (_SunShade.w > 0.5 && _Lit.z < 0.5 && _DstBlend != 1.0)
                {
                    /* where the painted light is as dark as a shadow already, nothing more is taken away */
                    half gone = 1.0 - lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.w)), 1.0, GetMainLightShadowFade(i.w));
                    #if defined(_PAL4_DETAIL)
                    open = 1.0 - gone;
                    #endif
                    if (gone > 0.004) { half3 e = l.rgb * (1.0 + _Saturation.a) * _Saturation.rgb; r.rgb *= lerp(1.0, _Lit.w > 0.5 ? min(1.0, _SunShade.rgb / max(e, 0.01)) : _SunDim.rgb, gone * deep); }
                }
                #endif
                #if defined(_PAL4_DETAIL)
                {
                    float far = distance(i.w, _WorldSpaceCameraPos); half3 m = normalize(i.n) * (side < 0 ? -1.0 : 1.0); if (_Detail.z > -0.5) r.rgb = Finer(r.rgb, d.rgb, i.w, m, i.uv, far, i.p.xy);
                    if (_Detail.x > -0.5) { bool sun = _SunShade.w > 0.5; r.rgb = Lights(r.rgb, d.rgb, i.w, m, sun ? _MainLightPosition.xyz : normalize(half3(0.45, 0.8, -0.35)), sun ? 1.0 : 0.75, open, far, i.p.xy); }
                }
                #endif
                if (_ZWrite > 0.5)
                {
                    #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    if (count > 0)
                    {
                        float maxReach = max(1.0, _FireReach.x), invReach = 1.0 / maxReach, maxReachSq = maxReach * maxReach;
                        float3 n = normalize(i.n) * (side < 0 ? -1.0 : 1.0); half3 own = d.rgb * _Color.rgb; bool body = _Lit.z > 0.5;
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
                    #if defined(_SCREEN_SPACE_OCCLUSION)
                    r.rgb *= lerp(1.0, Shade(i.p, i.q.z), deep < 0.9 ? 0.4 : 1.0);
                    #endif
                }
                /* the picture lies around the eye, not around the thing; its left is on the right, as in a mirror */
                UNITY_BRANCH if (_Env > 0.0) { float3 n = normalize(i.n); r.rgb += SAMPLE_TEXTURE2D(_EnvTex, sampler_EnvTex, 0.5 + 0.5 * float2(-dot(UNITY_MATRIX_V[0].xyz, n), dot(UNITY_MATRIX_V[1].xyz, n))).rgb * _Env; }
                #if defined(_PAL4_THRIFTY)
                r.rgb = Air(r.rgb, i.w, _DstBlend == 1.0);
                #endif
                /* the picture keeps how much is covered: light covers nothing, solid things all */ if (_Own > 0.5) { if (_DstBlend == 1.0) r = half4(r.rgb * r.a, 0.0); else if (_ZWrite > 0.5) r.a = 1.0; }
                return r;
            }
            ENDHLSL
        }
        // Veils, wings and halos of people: the thin part that the pass above leaves out.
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
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = AnimUv(i.uv); o.c = i.c * _Color; o.c.rgb *= _Lit.x * Body(); return o; }
            half4 frag(V i) : SV_Target { half4 r = i.c * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); clip(_Cutoff - r.a); clip(r.a - 0.02); r.a *= 1.0 - _Away; return r; }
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
                Holes(i.f);
                #endif
                return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.was), 0, 0);
            }
            ENDHLSL
        }
    }
}
