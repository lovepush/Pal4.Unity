// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Fish under the water, and the rings they leave on it. They are drawn after the water, laid on its surface along the line of sight. The beat of the tail and the laying on the surface come from Pal3.Unity
// (WildlifeWater.shader, https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2026 Jiaqi (0x7c13) Liu, GPL-3.0), with sizes, light and waves for this game.
Shader "Pal4/Fish"
{
    Properties
    {
        _Life ("Tail, height of the water, how much is seen, age of the ring", Vector) = (0,0,1,0)
        _Tint ("Light of the place", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Life; float4 _Tint;
            CBUFFER_END
            #include "Pal4Fog.hlsl"
            struct A { float4 p : POSITION; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; half3 ring : TEXCOORD0; };
            V vert(A i)
            {
                V o; float3 v = i.p.xyz;
                if (i.c.a > 0.5) { /* a ring: its corners are 1 away from the middle */ float t = _Life.w; float3 r = TransformObjectToWorld(v); o.p = TransformWorldToHClip(r); o.ring = half3(v.xz, 1); o.c = half4(FogOver(half3(0.86, 0.95, 0.98) * _Tint.rgb, FogLeft(o.p.w)), 0.42 * _Life.z * smoothstep(0.0, 0.1, t) * (1.0 - smoothstep(0.06, 1.0, t))); return o; }
                float back = saturate((0.52 - v.z) * 0.72); v.x += (0.015 + 0.25 * back * back) * sin(_Life.x - 4.9 * back); float3 w = TransformObjectToWorld(v);
                /* the water moves what is seen in it */ float t = _Time.y; w.x += 0.7 * sin(w.z * 0.17 + t * 1.9) + 0.35 * sin(w.z * 0.41 - t * 2.7); w.z += 0.7 * sin(w.x * 0.15 - t * 1.6);
                float3 ray = GetCameraPositionWS() - w; float deep = _Life.y - w.y, facing = saturate(ray.y * rsqrt(max(0.01, dot(ray, ray)))); w += ray * ((deep + 0.25) / max(1.0, ray.y));
                o.p = TransformWorldToHClip(w); o.ring = 0; o.c = half4(FogOver(i.c.rgb * _Tint.rgb, FogLeft(o.p.w)), _Life.z * smoothstep(0.05, 0.42, facing) * smoothstep(2.0, 12.0, ray.y) * saturate(0.86 - deep * 0.055) * smoothstep(-0.10, 0.04, v.y)); return o;
            }
            half4 frag(V i) : SV_Target { half a = i.c.a; if (i.ring.z > 0.5) { half d = dot(i.ring.xy, i.ring.xy); a *= saturate(1.0 - abs(d - 0.82) * 10.0); } return half4(i.c.rgb, a); }
            ENDHLSL
        }
    }
}
