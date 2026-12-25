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
        _Lit ("Ambient, diffuse, lit", Vector) = (1,0,0,0)
        _Scroll ("UV scroll", Vector) = (0,0,0,0)
        _Cutoff ("Alpha cutoff", Float) = 0
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        _Cull ("Cull", Float) = 2
        _Fade ("Thin out in front of the player", Float) = 0
        _Away ("Lost in the distance", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _LightTex_ST; float4 _Color; float4 _Saturation; float4 _Lit; float4 _Scroll; float _Cutoff; float _SrcBlend; float _DstBlend; float _ZWrite; float _Cull; float _Fade; float _Away;
            CBUFFER_END
            float4 _See; // x: distance of the player while the camera follows, 0 = off; y: aspect
            /// How much of a surface between the camera and the player is left.
            float Keep(float3 q)
            {
                if (_Fade < 0.5 || _See.x <= 150.0 || q.z >= _See.x * 0.64) return 1.0 - _Away;
                float away = length(q.xy / q.z * float2(_See.y, 1.0)); float keep = max(smoothstep(0.3, 0.8, away), smoothstep(0.5, 0.64, q.z / _See.x)); return max(0.1, keep) * smoothstep(0.08, 0.35, q.z / _See.x) * (1.0 - _Away);
            }
            void Thin(float keep, float2 at) { uint2 c = uint2(at) & 3; const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; clip(keep - (m[c.y * 4 + c.x] + 0.5) / 16.0); }
            struct D { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct F { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 uva : TEXCOORD1; float3 q : TEXCOORD2; };
            F deep(D i) { F o; o.p = TransformObjectToHClip(i.p.xyz); o.q = o.p.xyw; o.n = TransformObjectToWorldNormal(i.n); o.uva = float3(i.uv + _Scroll.xy * _Time.y, i.c.a * _Color.a); return o; }
            /// Leaves out the same pixels as the picture does.
            void Holes(F i) { clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uva.xy).a * i.uva.z - _Cutoff); float k = Keep(i.q); if (k < 1.0) Thin(k, i.p.xy); }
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
                float2 uv = GetNormalizedScreenSpaceUV(at); float reach = clamp(5.0 * abs(UNITY_MATRIX_P._m11) * 0.5 * _ScreenSize.y / max(depth, 1.0), 2.0, 26.0);
                float turn = frac(52.9829189 * frac(dot(at.xy, float2(0.06711056, 0.00583715)))) * 6.2831853; float s, c; sincos(turn, s, c); float2x2 r = float2x2(c, -s, s, c); half sum = SampleAmbientOcclusion(uv), all = 1.0;
                for (int k = 0; k < 12; k++) { float a = k * 2.3999632; float2 o = mul(r, float2(cos(a), sin(a))) * sqrt((k + 0.7) / 12.0) * reach; float2 q = uv + o * _ScreenSize.zw; float d = LinearEyeDepth(SampleSceneDepth(q), _ZBufferParams); half w = saturate(1.0 - abs(d - depth) / 9.0); sum += SampleAmbientOcclusion(q) * w; all += w; }
                half dark = 1.0 - sum / all; dark = saturate((dark - 0.13) / 0.87); return 1.0 - dark * (_Lit.z > 0.5 ? 0.42 : 0.72);
            }
            #endif
            float4 _FireReach; // x: how far the light of a fire goes
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 q : TEXCOORD2; float3 w : TEXCOORD3; float3 n : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.q = o.p.xyw; o.uv = i.uv + _Scroll.xy * _Time.y; o.uv1 = i.uv1; o.c = i.c * _Color;
                o.n = TransformObjectToWorldNormal(i.n); float l = _Lit.x + _Lit.y * saturate(dot(o.n, normalize(float3(0.45, 0.8, -0.35)))); o.c.rgb *= lerp(1.0, l, _Lit.z); return o;
            }
            half4 frag(V i, half side : VFACE) : SV_Target
            {
                half4 d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); half4 l = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv1);
                half4 r = i.c * d; r.rgb *= l.rgb * (1.0 + _Saturation.a) * _Saturation.rgb; clip(r.a - _Cutoff);
                float keep = Keep(i.q); if (keep < 1.0) { if (_ZWrite < 0.5) r.a *= keep; else Thin(keep, i.p.xy); }
                if (_ZWrite > 0.5)
                {
                    #if defined(_ADDITIONAL_LIGHTS)
                    float3 n = normalize(i.n) * (side < 0 ? -1.0 : 1.0); half3 own = d.rgb * _Color.rgb; uint count = GetAdditionalLightsCount();
                    for (uint k = 0; k < count; k++)
                    {
                        Light f = GetAdditionalLight(k, i.w, half4(1, 1, 1, 1)); float3 to = _AdditionalLightsPosition[GetPerObjectLightIndex(k)].xyz - i.w; float far = length(to), reach = saturate(1.0 - far / max(1.0, _FireReach.x)); reach *= reach; float facing = saturate(dot(n, to / max(far, 0.01)) * 0.7 + 0.3);
                        /* the light map already has the fire in it: it flickers a little brighter where the flame is seen, and what stands in its way takes some of it away */ if (_Lit.z > 0.5) r.rgb += own * f.color * reach * facing * 0.55; else r.rgb *= 1.0 + f.color * reach * facing * f.shadowAttenuation * 0.7 - (1.0 - f.shadowAttenuation) * saturate(reach * 1.6) * 0.27;
                    }
                    #endif
                    #if defined(_SCREEN_SPACE_OCCLUSION)
                    r.rgb *= Shade(i.p, i.q.z);
                    #endif
                }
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
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c * _Color; o.c.rgb *= _Lit.x; return o; }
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
            half4 frag(F i) : SV_Target { Holes(i); return i.p.z; }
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
            half4 frag(F i, half side : VFACE) : SV_Target { Holes(i); return half4(normalize(i.n) * (side < 0 ? -1.0 : 1.0), 0.0); }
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            F cast(D i)
            {
                F o = deep(i); float3 w = TransformObjectToWorld(i.p.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 to = normalize(_LightPosition - w);
                #else
                float3 to = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, o.n, to))); return o;
            }
            half4 frag(F i) : SV_Target { clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uva.xy).a * i.uva.z - max(_Cutoff, 0.01)); return 0; }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct M { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; float3 old : TEXCOORD4; };
            struct G { F f; float4 now : TEXCOORD4; float4 was : TEXCOORD5; };
            G move(M i)
            {
                D d; d.p = i.p; d.n = i.n; d.c = i.c; d.uv = i.uv; G o; o.f = deep(d); o.now = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, float4(i.p.xyz, 1)));
                float4 old = unity_MotionVectorsParams.x == 1 ? float4(i.old, 1) : float4(i.p.xyz, 1); o.was = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, old)); return o;
            }
            float4 frag(G i) : SV_Target { Holes(i.f); return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.was), 0, 0); }
            ENDHLSL
        }
    }
}
