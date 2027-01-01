// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Birds and butterflies: the wings are bent here, the light is the one of the place. How wings move comes from Pal3.Unity
// (WildlifeWings.shader, https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2026 Jiaqi (0x7c13) Liu, GPL-3.0), with sizes, light, shadows and depth for this game.
Shader "Pal4/Wings"
{
    Properties
    {
        _Life ("Wing angle and fold, now and one picture ago", Vector) = (0,0,0,0)
        _Tint ("Light of the place, bird", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Cull Off
        ZWrite On
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Life; float4 _Tint;
            CBUFFER_END
            #include "Pal4Fog.hlsl"
            float4 _LifeSun; // where the light comes from
            /// The alpha of a corner is 1 on a wing and 0 on the body. The wings of a bird turn at the shoulder and their tips fold; those of a butterfly turn along the whole body.
            float3 Wing(float3 v, float wing, float2 life, inout float3 n)
            {
                if (wing < 0.5) return v; float side = sign(v.x), span = abs(v.x), sn, cs;
                if (_Tint.w > 0.5)
                {
                    float fold = life.y * smoothstep(0.38, 1.25, span); sincos(life.x - 0.36 * fold, sn, cs); float reach = max(0.0, span - 0.07), high = v.y;
                    v.x = side * (span + reach * (cs - 1.0) - high * sn); v.y = reach * sn + high * cs; v.z -= 0.14 * fold; n.xy = float2(cs * n.x - side * sn * n.y, side * sn * n.x + cs * n.y); return v;
                }
                sincos(life.x, sn, cs); v.x *= cs; v.y += span * sn; n = float3(-side * sn, cs, 0.0); return v;
            }
            struct D { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
            struct F { float4 p : SV_POSITION; float3 n : TEXCOORD0; };
            F deep(D i) { F o; float3 n = i.n; o.p = TransformObjectToHClip(Wing(i.p.xyz, i.c.a, _Life.xy, n)); o.n = TransformObjectToWorldNormal(n); return o; }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            struct V { float4 p : SV_POSITION; half3 c : COLOR; };
            V vert(D i)
            {
                V o; float3 n = i.n; o.p = TransformObjectToHClip(Wing(i.p.xyz, i.c.a, _Life.xy, n)); float3 w = TransformObjectToWorldNormal(n); half sun = dot(w, _LifeSun.xyz);
                /* feathers are dark below; thin wings are bright from either side */ half light = _Tint.w > 0.5 ? 0.70 + 0.10 * w.y + 0.34 * saturate(0.44 + 0.56 * sun) : i.c.a > 0.5 ? 0.74 + 0.32 * abs(sun) : 0.8;
                o.c = FogOver(i.c.rgb * light * _Tint.rgb, FogLeft(o.p.w)); return o;
            }
            half4 frag(V i) : SV_Target { return half4(i.c, 1); }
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
            #pragma target 3.5
            half4 frag(F i) : SV_Target { return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            #pragma target 3.5
            half4 frag(F i, half side : VFACE) : SV_Target { return half4(normalize(i.n), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex cast
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            F cast(D i)
            {
                F o; float3 n = i.n, w = TransformObjectToWorld(Wing(i.p.xyz, i.c.a, _Life.xy, n)); o.n = TransformObjectToWorldNormal(n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 to = normalize(_LightPosition - w);
                #else
                float3 to = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, o.n, to))); return o;
            }
            half4 frag(F i) : SV_Target { return 0; }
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
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct G { float4 p : SV_POSITION; float4 now : TEXCOORD0; float4 was : TEXCOORD1; };
            G move(D i)
            {
                G o; float3 n = i.n; float4 v = float4(Wing(i.p.xyz, i.c.a, _Life.xy, n), 1), w = float4(Wing(i.p.xyz, i.c.a, _Life.zw, n), 1);
                o.p = TransformObjectToHClip(v.xyz); o.now = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, v)); o.was = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, w)); return o;
            }
            float4 frag(G i) : SV_Target { return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.was), 0, 0); }
            ENDHLSL
        }
    }
}
