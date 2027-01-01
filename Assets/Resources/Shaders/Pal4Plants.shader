// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Grass and flowers that packs add. Many of them are drawn at once; every one has the colour and the light of the ground it stands on.
// That plants get smaller before they are gone in the distance comes from Pal3.Unity (Foliage.shader, https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0).
Shader "Pal4/Plants"
{
    Properties
    {
        _Mineral ("Grain of stones", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+30" "AlwaysRenderMotionVectors" = "true" }
        Cull Off
        ZWrite On
        HLSLINCLUDE
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Plant { float3 at; float size; float yaw; uint ground; uint light; uint up; };
            StructuredBuffer<Plant> _Plants; float4 _PlantEye; // w: how far any of them are seen
            float4 _PlantRule; // x: the share of that for the first to go, 0 = the rule of grass; y: whether they give way before the lens
            float4 _WindWay; float _WindPast; float4 _WindNear, _WindFeet[8];
            struct A { float3 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 own : TEXCOORD0; uint id : SV_InstanceID; };
            float4 Four(uint c) { return float4(c & 255, c >> 8 & 255, c >> 16 & 255, c >> 24) / 255.0; }
            /// Where a corner is without wind. A third is seen far away, most only near by; none stands right before the lens.
            float3 Stand(A i, Plant q, out float3 up, out float3 n)
            {
                up.xz = float2(q.up & 65535, q.up >> 16) / 65535.0 * 2.0 - 1.0; up.y = sqrt(saturate(1.0 - dot(up.xz, up.xz))); float s, c; sincos(q.yaw, s, c); float3 v = i.p; v.xz = float2(c * v.x + s * v.z, c * v.z - s * v.x); float3 m = i.n; m.xz = float2(c * m.x + s * m.z, c * m.z - s * m.x);
                float rank = (q.ground >> 24) / 255.0, far = distance(q.at, _PlantEye.xyz), end = _PlantEye.w * (_PlantRule.x > 0.0 ? lerp(1.0, _PlantRule.x, rank) : rank < 0.3 ? 1.0 - 0.8 * rank : lerp(0.72, 0.36, (rank - 0.3) / 0.7)), left = (1.0 - smoothstep(end * 0.68, end, far)) * (_PlantRule.y > 0.5 ? smoothstep(45.0, 110.0, far) : 1.0);
                v *= q.size * left; /* the foot of a lawn follows the slope, blades grow upwards */ float slope = -dot(v.xz, up.xz) / max(up.y, 0.4); n = m; return q.at + v + float3(0, slope, 0);
            }
            /// The breeze of the other plants (Pal4Scene), for one plant as a whole.
            float3 Sway(float3 w, Plant q, float weight, float t)
            {
                float high = max(w.y - q.at.y, 0.0); if (weight <= 0.0 || high <= 0.0) return w; float2 way = _WindWay.xy, side = float2(-way.y, way.x), at = lerp(q.at.xz, w.xz, 0.5); float along = dot(at, way), across = dot(at, side), own = frac(q.yaw * 7.31);
                float gust = 0.65 + 0.35 * sin(along * 0.0075 - t * 0.7 + 0.9 * sin(across * 0.006 + t * 0.21)), wave = sin(along * 0.024 - t * 1.55 + 0.8 * sin(across * 0.017 + t * 0.43)), tremble = sin(dot(at, float2(0.11, 0.093)) + own * 6.2831853 + t * 4.3) * gust, lean = (0.3 + 0.7 * wave) * gust;
                /* low grass would hardly be seen to move if it bent like the tall one: it lies over further */ float reach = high * 0.34 + min(high, 9.0) * 0.46;
                float2 to = (way * lean + side * 0.25 * sin(along * 0.031 + t * 1.13)) * reach + (way + side) * tremble * (high * 0.055 + min(high, 9.0) * 0.035); w.xz += to * _WindWay.z; w.y -= min(0.45 * high, 0.5 * dot(to, to) / max(high, 1.0)) * _WindWay.z;
                float3 best = 0; if (distance(q.at.xz, _WindNear.xy) < _WindNear.z) for (int i = 0; i < 8; i++) { float2 d = q.at.xz - _WindFeet[i].xz; float far = length(d), push = _WindFeet[i].w * saturate(1.0 - far / 34.0) * saturate(2.0 - abs(q.at.y - _WindFeet[i].y) / 20.0); if (push > best.z) best = float3(d / max(far, 1.0), push); }
                float bent = smoothstep(0.0, 0.7, best.z); w.xz += best.xy * (bent * min(high * 0.75, 13.0)); w.y -= bent * high * 0.55; return w;
            }
            struct F { float4 p : SV_POSITION; float3 n : TEXCOORD0; };
            F deep(A i) { Plant q = _Plants[i.id]; float3 up, n; F o; o.p = TransformWorldToHClip(Sway(Stand(i, q, up, n), q, i.c.a, _WindWay.w)); o.n = up; return o; }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _PAL4_STONE
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Pal4Mist.hlsl"
            float4 _SunShade; TEXTURE2D_X(_PalContactTex); float4 _PalContact; // where a foot stands (ContactFeature.cs)
            struct V { float4 p : SV_POSITION; half3 c : COLOR; half3 e : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; half4 m : TEXCOORD3; };
            #if defined(_PAL4_STONE)
            TEXTURE2D(_Mineral); SAMPLER(sampler_Mineral);
            /// Grain from three sides, so that no broken face is stretched.
            half3 Grain(half3 c, float3 w, half3 n)
            {
                half3 k = n * n; k *= k; k /= max(0.001, k.x + k.y + k.z); float3 p = w * 0.043; half s = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.zy).r * k.x + SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.xz).r * k.y + SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, p.xy).r * k.z, g = SAMPLE_TEXTURE2D(_Mineral, sampler_Mineral, float2(p.x + p.z * 0.59, p.y - p.z * 0.83) * 3.7).r;
                return c * (0.94 + 0.83 * (s - 0.5) + 0.42 * (g - 0.5) - 0.23 * (1.0 - smoothstep(0.13, 0.39, s))) + c * smoothstep(0.68, 0.92, s) * 0.3;
            }
            #endif
            V vert(A i)
            {
                Plant q = _Plants[i.id]; float3 up, n; V o; o.w = Sway(Stand(i, q, up, n), q, i.c.a, _WindWay.w); o.p = TransformWorldToHClip(o.w); /* blades are small and lie over each other: once for each corner is enough */ o.m = Before(o.w); { /* the fog of the place lies behind the mist */ float left = FogLeft(o.p.w); o.m.rgb += _PalFogColor.rgb * ((1.0 - left) * o.m.a); o.m.a *= left; }
                float4 ground = Four(q.ground), light = Four(q.light); float own = i.own.x, bright = dot(i.c.rgb, float3(0.3, 0.59, 0.11)) / max(i.own.y, 0.05);
                /* leaves: the colour of the ground, the shades of the model, and a little of its own green; petals keep theirs */ float level = dot(ground.rgb, float3(0.3, 0.59, 0.11)); bright = lerp(1.0, bright, 0.8); float3 leaf = lerp(ground.rgb * bright, i.c.rgb * (level / max(i.own.y, 0.05)), 0.3) * lerp(0.80, 1.10, light.w), petal = i.c.rgb * lerp(0.72, 0.92, light.w);
                #if defined(_PAL4_STONE)
                /* as bright as the ground they lie on, a little greyer */ float own2 = dot(petal, float3(0.3, 0.59, 0.11)); petal = lerp(petal / max(own2, 0.05), ground.rgb / max(level, 0.05), 0.35) * (0.05 + 0.95 * level) * lerp(0.95, 1.5, light.w);
                #endif
                /* the waves that run over a meadow: where it lies over, the pale side of the blades is seen */ float2 way = _WindWay.xy; float along = dot(q.at.xz, way), across = dot(q.at.xz, float2(-way.y, way.x)), roll = sin(along * 0.024 - _WindWay.w * 1.55 + 0.8 * sin(across * 0.017 + _WindWay.w * 0.43)); leaf *= 1.0 + (0.17 * roll + 0.05) * _WindWay.z * step(0.001, i.c.a) * (0.65 + 0.35 * sin(along * 0.0075 - _WindWay.w * 0.7));
                o.n = n; o.e = light.rgb * 2.0; o.c = lerp(leaf, petal, own) * o.e; return o;
            }
            half4 frag(V i) : SV_Target
            {
                half3 r = i.c;
                #if defined(_PAL4_STONE)
                /* the painted light is that of the ground: a face that looks away from the sky or the sun has less of it */
                half3 n = normalize(i.n), to = _SunShade.w > 0.5 ? _MainLightPosition.xyz : normalize(half3(0.45, 0.8, -0.35)); r = Grain(r, i.w, n) * (0.62 + 0.24 * n.y + 0.34 * saturate(dot(n, to)));
                #endif
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                if (_SunShade.w > 0.5) { half gone = 1.0 - lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.w)), 1.0, GetMainLightShadowFade(i.w)); r *= lerp(1.0, min(1.0, _SunShade.rgb / max(i.e, 0.01)), gone * 0.92); }
                #endif
                UNITY_BRANCH if (_PalContact.w > 0.5) r *= 1.0 - 0.5 * SAMPLE_TEXTURE2D_X_LOD(_PalContactTex, sampler_PointClamp, GetNormalizedScreenSpaceUV(i.p), 0).g * _PalContact.y;
                return half4(r * i.m.a + i.m.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            half4 frag(F i) : SV_Target { return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            // the way the ground faces: so the shading of corners sees a meadow and not thousands of blades
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            half4 frag(F i) : SV_Target { return half4(normalize(i.n), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma vertex move
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct G { float4 p : SV_POSITION; float4 now : TEXCOORD0; float4 was : TEXCOORD1; };
            G move(A i) { Plant q = _Plants[i.id]; float3 up, n, v = Stand(i, q, up, n), a = Sway(v, q, i.c.a, _WindWay.w), b = Sway(v, q, i.c.a, _WindPast); G o; o.p = TransformWorldToHClip(a); o.now = mul(_NonJitteredViewProjMatrix, float4(a, 1)); o.was = mul(_PrevViewProjMatrix, float4(b, 1)); return o; }
            float4 frag(G i) : SV_Target { return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.was), 0, 0); }
            ENDHLSL
        }
    }
}
