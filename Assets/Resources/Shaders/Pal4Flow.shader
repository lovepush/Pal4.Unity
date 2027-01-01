// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Water that runs: falls and brooks. The picture of the original stays, but it no longer slides past as one piece: threads of water run at different speeds, break up and turn white where it
// is steep, meets rocks or lands; where it is level one sees the ground through it and what stands around in it. The second pass is the spray at the foot of a fall.
Shader "Pal4/Flow"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _LightTex ("Light map", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Saturation ("Saturation (rgb), brightness (a)", Vector) = (1,1,1,0)
        _Run ("Where the picture runs to (uv), its speed in lengths of the picture", Vector) = (0,1,0.5,0)
        _Size ("Size of the picture in the world: across and along; size of the threads", Vector) = (300,300,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-90" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _LightTex_ST; float4 _Color; float4 _Saturation; float4 _Run; float4 _Size;
            CBUFFER_END
            #include "Pal4Fog.hlsl"
            float4 _SunShade; // w: the sun shines here
            float2 Dice(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy) * 2.0 - 1.0; }
            /// Height and slope of soft random hills.
            float3 Hills(float2 p)
            {
                float2 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6 - 15) + 10), du = 30 * f * f * (f * (f - 2) + 1); float2 a = Dice(i), b = Dice(i + float2(1, 0)), c = Dice(i + float2(0, 1)), d = Dice(i + 1);
                float va = dot(a, f), vb = dot(b, f - float2(1, 0)), vc = dot(c, f - float2(0, 1)), vd = dot(d, f - 1); return float3(va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * (va - vb - vc + vd), a + u.x * (b - a) + u.y * (c - a) + u.x * u.y * (a - b - c + d) + du * (u.yx * (va - vb - vc + vd) + float2(vb, vc) - va));
            }
            /// How far what stands behind this point is behind it.
            float Room(float2 at, float z) { return max(0.0, LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams) - z); }
        ENDHLSL
        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 k : TEXCOORD2; }; // k: how far across and along the water, how level it is, how long the whole piece is
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 w : TEXCOORD2; float4 k : TEXCOORD3; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv = i.uv; o.uv1 = i.uv1; o.k = i.k; o.c = i.c * _Color; return o; }
            half4 Skin(float2 uv, float2 slip) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + slip); }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y; float2 run = _Run.xy, side = float2(-run.y, run.x); float3 eye = _WorldSpaceCameraPos - i.w; float far = length(eye); eye /= max(far, 0.01);
                float3 px = ddx(i.w), py = ddy(i.w), n = normalize(cross(py, px)); if (dot(n, eye) < 0) n = -n; float steep = smoothstep(0.12, 0.72, 1.0 - i.k.z);
                /* the directions of the picture on the surface */ float2 ux = ddx(i.uv), uy = ddy(i.uv); float det = ux.x * uy.y - ux.y * uy.x; det = abs(det) < 1e-12 ? 1e-12 : det; float3 du = (px * uy.y - py * ux.y) / det, dv = (py * ux.x - px * uy.x) / det, down = normalize(du * run.x + dv * run.y + 1e-5), over = normalize(du * side.x + dv * side.y + 1e-5);
                /* in units of the world: across the water, and along it in the way it runs */ float2 q = i.k.xy / _Size.z; float v = _Run.z * _Size.y / _Size.z; float close = 1.0 - smoothstep(500.0, 2200.0, far / _Size.z);
                float wide = lerp(2.0, 1.0, steep), tall = lerp(0.35, 1.0, steep);
                float3 a = Hills(float2(q.x / (31.0 * wide), (q.y - v * t) / (430.0 * tall))), b = Hills(float2(q.x / (10.0 * wide) + 1.1 * a.x + 5.1, (q.y - v * 1.31 * t) / (210.0 * tall) + 3.7)), c = close > 0.01 ? Hills(float2(q.x / (3.6 * wide) + 0.8 * b.x, (q.y - v * 1.72 * t) / (95.0 * tall) + 9.2)) * close : 0;
                /* gusts of more and of less water */ float surge = Hills(float2(q.x / 120.0, (q.y - v * 1.12 * t) / 520.0)).x;
                /* the picture twice, at two speeds, so that one no longer sees it come round */ float2 bend = side * (0.02 * a.x + 0.012 * b.x) + run * 0.03 * b.x; float2 slip = -run * _Run.z * t; half4 d0 = Skin(i.uv, slip + bend), d1 = Skin(i.uv, slip * 1.37 + bend * 1.6 + run * 0.37), still = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + slip); half4 d = lerp(d0, d1, saturate(0.5 + 1.4 * a.x)); d.a = max(d.a, still.a * 0.75) * i.c.a;
                half3 l = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv1).rgb * (1.0 + _Saturation.a) * _Saturation.rgb; d.rgb *= i.c.rgb * l; half3 mean = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, 6).rgb * i.c.rgb * l; float bright = max(mean.r, max(mean.g, mean.b)); half3 white = lerp(mean / max(bright, 0.02), 1.0, 0.72) * min(1.0, bright * 1.22 + 0.05);
                float2 at = GetNormalizedScreenSpaceUV(i.p); float z = max(0.01, LinearEyeDepth(i.p.z, _ZBufferParams)), room = Room(at, z);
                float thread = a.x * 0.75 + b.x * 0.85 + c.x * 0.6 + surge * 0.55; float foam = smoothstep(-0.05, 0.85, thread) * lerp(0.36, 0.72, steep) * saturate(_Run.z * 2.4); float gap = smoothstep(0.1, 0.75, -thread) * steep;
                /* where it runs against something */ float touch = (1.0 - smoothstep(2.0, 16.0 * min(_Size.z, 3.0) * (1.0 + b.x + 0.5 * c.x), room)) * smoothstep(-0.35, 0.35, b.x + c.x); foam = saturate(foam + 0.55 * touch * lerp(1.0, 0.45, steep));
                /* the surface with its threads; light from above and from the sun */ float rough = lerp(0.34, 0.6, steep); float3 m = normalize(n - (over * (a.y * 0.5 + b.y * 0.8 + c.y * 0.6) * 0.45 + down * (a.z * 0.5 + b.z * 0.6 + c.z * 0.5) * 0.35) * rough);
                half3 body = d.rgb * (1.0 + 0.24 * thread + 0.16 * (m.y - n.y)); float up = saturate(dot(eye, m)), fresnel = 1.0 - up; fresnel *= fresnel * fresnel;
                float glint = 0; if (_SunShade.w > 0.5) { float3 h = normalize(eye + _MainLightPosition.xyz); float s = saturate(dot(h, m)); s *= s; s *= s; s *= s; s *= s; s *= s; glint = s * s * (0.35 + 0.65 * close); } else { float s = saturate(dot(normalize(eye + float3(0, 1, 0)), m)); s *= s; s *= s; s *= s; s *= s; glint = s * s * 0.45; }
                /* the bed below and what is seen in the water have their fog already */ float left = FogLeft(z); body = FogOver(body, left); white = FogOver(white, left); half3 water = body;
                float flat = 1.0 - steep;
                if (flat > 0.01)
                {
                    /* through the level water one sees its bed, and in it what stands behind */ float deep = room * max(0.15, abs(eye.y)); float2 lens = m.xz * min(0.03, 8.0 / z) * smoothstep(0.0, 20.0, deep), below = at + lens; if (LinearEyeDepth(SampleSceneDepth(below), _ZBufferParams) < z) below = at; half3 ground = SampleSceneColor(below) * lerp(1.0, saturate(mean * 1.5 + 0.25), smoothstep(0.0, 60.0, deep) * 0.6);
                    half3 clear = lerp(ground, body, saturate(d.a * lerp(0.5, 0.82, smoothstep(0.0, 40.0, deep))));
                    float3 r = reflect(-eye, normalize(lerp(float3(0, 1, 0), m, 0.35))); r.y = abs(r.y) + 0.02; half3 seen = white * 0.92; float got = 0; float step1 = 26.0 * min(_Size.z, 4.0); float3 p = i.w + r * step1 * (0.4 + 0.6 * frac(52.9829189 * frac(dot(i.p.xy, float2(0.06711056, 0.00583715)))));
                    [loop] for (int k = 0; k < 10; k++)
                    {
                        if (TransformWorldToHClip(p).w < 1.0) break; float2 s = ComputeNormalizedDeviceCoordinates(p, UNITY_MATRIX_VP); if (any(s < 0.01) || any(s > 0.99)) break; float own = TransformWorldToHClip(p).w, e = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, s, 0).r, _ZBufferParams);
                        if (e < own && own - e < step1 * 2.5) { float2 rim = smoothstep(0.0, 0.12, min(s, 1.0 - s)); got = rim.x * rim.y; seen = lerp(seen, SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, s, 0).rgb, got); break; }
                        step1 *= 1.45; p += r * step1;
                    }
                    clear = lerp(clear, seen, saturate(0.10 + 0.7 * fresnel) * smoothstep(0.0, 10.0, deep)); water = lerp(water, clear, flat);
                }
                water = lerp(water, white, foam); water += (white * glint * lerp(0.75, 0.4, steep) + white * fresnel * 0.18 * steep) * left;
                /* thinner between the threads, soft where it touches the rocks */ float edge = smoothstep(0.0, 0.25, d.a), alpha = saturate(d.a * (1.0 - 0.55 * gap) + foam * 0.5 * edge); alpha = lerp(alpha, edge, flat) * smoothstep(0.0, lerp(3.0, 9.0, steep) * min(_Size.z, 3.0), room);
                /* a piece of quick water that lies on a slow one does not end in a straight line */ float slope = 1.0 - i.k.z, ends = smoothstep(0.0, 1.0, min(i.k.y, i.k.w - i.k.y) / min(70.0 * _Size.z, 0.4 * i.k.w + 1.0) + 0.5 * b.x); alpha *= lerp(1.0, ends, smoothstep(0.06, 0.16, slope) * (1.0 - smoothstep(0.55, 0.75, slope)));
                return half4(water, alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Spray"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            // corner: xy = -1..1, z = size, w = a number of its own
            struct A { float4 p : POSITION; float4 c : COLOR; float4 k : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; float life = frac(_Time.y * (0.16 + 0.1 * frac(i.k.w * 7.31)) + i.k.w), size = i.k.z * (0.45 + 0.9 * life); float3 w = TransformObjectToWorld(i.p.xyz); float turn = i.k.w * 40.0 + _Time.y * (0.12 + 0.2 * (frac(i.k.w * 3.7) - 0.5));
                w += float3(sin(i.k.w * 91.0), 0, cos(i.k.w * 57.0)) * i.k.z * (0.15 + 0.7 * life); w.y += i.k.z * (0.95 * life - 0.55 * life * life); float2 e = i.k.xy; float s, c; sincos(turn, s, c); e = float2(e.x * c - e.y * s, e.x * s + e.y * c);
                float3 v = TransformWorldToView(w); v.xy += e * size; o.p = TransformWViewToHClip(v); o.uv = float4(i.k.xy, i.k.w * 13.7, -v.z); o.c = half4(_Color.rgb * i.c.rgb, i.c.a * sin(life * 3.14159) * (1.0 - 0.35 * life) * smoothstep(size * 0.35, size * 1.6, -v.z)); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float r = dot(i.uv.xy, i.uv.xy); clip(1.0 - r); float a = 0.5 + 0.9 * Hills(i.uv.xy * 1.6 + i.uv.z + _Time.y * 0.15).x + 0.5 * Hills(i.uv.xy * 3.7 - i.uv.z).x; float room = Room(GetNormalizedScreenSpaceUV(i.p), i.uv.w);
                return half4(FogOver(i.c.rgb, FogLeft(i.uv.w)), saturate(i.c.a * saturate(a) * (1.0 - r) * (1.0 - r) * smoothstep(0.0, 45.0, room)));
            }
            ENDHLSL
        }
    }
}
