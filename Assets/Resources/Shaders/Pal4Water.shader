// The level water of PAL4 with its own picture, moved by waves: one sees the ground through it, and the surroundings in it.
Shader "Pal4/Water"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _LightTex ("Light map", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Saturation ("Saturation (rgb), brightness (a)", Vector) = (1,1,1,0)
        _Scroll ("UV scroll", Vector) = (0,0,0,0)
        _UvRow0 ("UV Row 0", Vector) = (1,0,0,0)
        _UvRow1 ("UV Row 1", Vector) = (0,1,0,0)
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero, One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex); TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex); TEXTURE2D(_MirrorTex2); SAMPLER(sampler_MirrorTex2);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _LightTex_ST; float4 _Color; float4 _Saturation; float4 _Scroll; float4 _UvRow0; float4 _UvRow1;
            CBUFFER_END
            float4x4 _MirrorVP; float4 _MirrorLevel; // x: height of primary water mirror, y: active
            float4x4 _MirrorVP2; float4 _MirrorLevel2; // x: height of secondary water mirror, y: active
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 w : TEXCOORD2; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv = float2(dot(i.uv, _UvRow0.xy) + _UvRow0.z, dot(i.uv, _UvRow1.xy) + _UvRow1.z) + _Scroll.xy * _Time.y; o.uv1 = i.uv1; o.c = i.c * _Color; return o; }
            float2 Dice(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453) * 2.0 - 1.0; }
            /// Height and slope of soft random hills.
            float3 Hills(float2 p)
            {
                float2 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6 - 15) + 10), du = 30 * f * f * (f * (f - 2) + 1); float2 a = Dice(i), b = Dice(i + float2(1, 0)), c = Dice(i + float2(0, 1)), d = Dice(i + 1);
                float va = dot(a, f), vb = dot(b, f - float2(1, 0)), vc = dot(c, f - float2(0, 1)), vd = dot(d, f - 1); return float3(va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * (va - vb - vc + vd), a + u.x * (b - a) + u.y * (c - a) + u.x * u.y * (a - b - c + d) + du * (u.yx * (va - vb - vc + vd) + float2(vb, vc) - va));
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y; float2 p = i.w.xz; float3 eye = _WorldSpaceCameraPos - i.w; float far = length(eye); eye /= max(far, 0.01); float calm = 1.0 - smoothstep(700.0, 3200.0, far);
                float3 a = Hills(p * 0.021 + float2(0.24, 0.17) * t), b = Hills(p * 0.047 + float2(-0.31, 0.22) * t + 7.3), c = calm > 0.01 ? Hills(p * 0.11 + float2(0.2, -0.43) * t + 3.1) : float3(0, 0, 0);
                float2 s = (a.yz * 0.5 + b.yz * 0.34 + c.yz * (0.16 * calm)); float3 n = normalize(float3(-s.x * 0.16, 1.0, -s.y * 0.16)); float up = saturate(abs(dot(eye, n)));
                float2 at = GetNormalizedScreenSpaceUV(i.p); float z = max(0.01, LinearEyeDepth(i.p.z, _ZBufferParams)), deep = max(0.0, LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams) - z) * max(0.15, abs(eye.y));
                float2 bend = s * min(0.03, 9.0 / z) * smoothstep(0.0, 25.0, deep), below = at + bend; if (LinearEyeDepth(SampleSceneDepth(below), _ZBufferParams) < z) below = at; half3 ground = SampleSceneColor(below);
                half4 d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + s * 0.018) * i.c; half3 l = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv1).rgb * (1.0 + _Saturation.a) * _Saturation.rgb; d.rgb *= l;
                /* the clearness is the one of the original; only the edge at the shore is softer */ half shore = smoothstep(0.0, 14.0, deep), own = saturate(d.a) * lerp(0.35, 1.0, shore); half3 r = lerp(ground, d.rgb, own);
                float fresnel = 1.0 - up, shine = fresnel * fresnel * fresnel;
                if (_MirrorLevel.y > 0.5 && abs(i.w.y - _MirrorLevel.x) < 6.0)
                {
                    float4 q = mul(_MirrorVP, float4(i.w, 1)); if (q.w > 0.01) { float2 m = q.xy / q.w * 0.5 + 0.5 + s * float2(0.014, 0.03); half4 k = SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, saturate(m)); r = lerp(r, k.rgb, k.a * shore * saturate(0.16 + 0.62 * shine)); }
                }
                else if (_MirrorLevel2.y > 0.5 && abs(i.w.y - _MirrorLevel2.x) < 6.0)
                {
                    float4 q = mul(_MirrorVP2, float4(i.w, 1)); if (q.w > 0.01) { float2 m = q.xy / q.w * 0.5 + 0.5 + s * float2(0.014, 0.03); half4 k = SAMPLE_TEXTURE2D(_MirrorTex2, sampler_MirrorTex2, saturate(m)); r = lerp(r, k.rgb, k.a * shore * saturate(0.16 + 0.62 * shine)); }
                }
                half bright = saturate(dot(l, half3(0.3, 0.5, 0.2))); float glint = smoothstep(0.34, 0.62, a.x * 0.5 + b.x * 0.6 + c.x * 0.35) * calm; r += (half3(0.16, 0.18, 0.18) * glint + 0.05 * (a.x + b.x)) * bright * shore; float foam = (1.0 - smoothstep(1.0, 9.0 + 5.0 * b.x, deep)) * smoothstep(-0.1, 0.5, c.x + 0.4 * a.x); r += foam * 0.14 * bright;
                return half4(r, 1.0);
            }
            ENDHLSL
        }
    }
}
