// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Footprints. They only make the ground under them darker or lighter, so its picture, its painted light and the shadows on it stay as they are.
Shader "Pal4/Footprints"
{
    Properties
    {
        _Clock ("Now", Float) = 0
        _Steps ("Steps", Vector) = (14, 6, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Geometry+460" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            /* twice the product: one half changes nothing */ Blend DstColor SrcColor, Zero One
            Cull Off
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Clock;
                float4 _Steps; // how finely the relief is looked at, and its shade
            CBUFFER_END
            #include "Pal4Fog.hlsl"
            float4 _SunShade; // w: the sun shines
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; /* across, along; z: where the foot points to */ float4 at : TEXCOORD0; /* made when, lasts how long, how strong, how ragged */ float4 own : TEXCOORD1; /* half as long as the sole, how high the rim, how lumpy, and a number of its own */ float4 form : TEXCOORD2; };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 at : TEXCOORD0; /* where the light comes from, seen from the foot; w: how strong */ float4 l : TEXCOORD1; /* the same for the eye; w: how ragged */ float4 v : TEXCOORD2; float4 form : TEXCOORD3; };
            V vert(A i)
            {
                V o; float3 w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(w); o.c = half4(i.c.rgb * 2.0, i.c.a); o.at = i.at.xy * 1.5; o.form = i.form;
                float3 n = normalize(i.n), way = float3(i.at.z, 0, i.at.w); way = normalize(way - n * dot(way, n)); /* a left foot is a right one in the mirror */ float3 side = cross(n, way) * sign(i.own.z); float3 to = _SunShade.w > 0.5 ? _MainLightPosition.xyz : normalize(float3(0.45, 0.8, -0.35)), eye = _WorldSpaceCameraPos - w;
                /* it always comes a little from the side, or nothing would look raised at noon */ float2 l = float2(dot(to, side), dot(to, way)); float low = length(l); l = low > 0.08 ? l / low : normalize(float2(dot(float3(0.45, 0, -0.35), side), dot(float3(0.45, 0, -0.35), way)) + 0.001); float high = clamp(dot(to, n) / max(low, 0.08), 0.6, 0.85);
                float age = saturate((_Clock - i.own.x) / max(i.own.y, 0.01)); o.l = float4(l, high, abs(i.own.z) * (1.0 - smoothstep(0.35, 1.0, age)) * (1.0 - smoothstep(550.0, 900.0, length(eye))) * /* the ground around it has as much of its colour left */ FogLeft(o.p.w)); o.v = float4(dot(eye, side), dot(eye, way), dot(eye, n), i.own.w); return o;
            }
            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3.0 - 2.0 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y); }
            /// How far a point is outside of the sole of a boot: the ball, the heel, and the narrow part between them.
            float Sole(float2 p)
            {
                float ball = (length((p - float2(0.015, 0.32)) / float2(0.27, 0.46)) - 1.0) * 0.27, heel = (length((p - float2(-0.01, -0.52)) / float2(0.205, 0.27)) - 1.0) * 0.205, waist = length(float2(p.x + 0.005, max(abs(p.y + 0.14) - 0.3, 0.0))) - 0.125;
                float k = 0.06, h = saturate(0.5 + 0.5 * (heel - ball) / k), d = lerp(heel, ball, h) - k * h * (1.0 - h); h = saturate(0.5 + 0.5 * (waist - d) / k); return lerp(waist, d, h) - k * h * (1.0 - h);
            }
            /// The shape of the ground: -1 at the bottom of the print, 0 where nobody has trodden, above that what the foot has pushed aside.
            float High(float2 p, float rough, float4 f, out float pit)
            {
                float2 q = p * f.x + f.w; float n = Noise(q * 0.9) * 0.6 + Noise(q * 2.3 + 17.0) * 0.4, d = Sole(p) + (n - 0.5) * 0.2 * rough; pit = 1.0 - smoothstep(-0.14, 0.04, d);
                float x = d - 0.01, m = max(x - 0.09, 0.0), r = smoothstep(0.0, 0.1, x) * exp(-m * m / 0.02), clod = smoothstep(0.25, 0.95, Noise(q * 0.95 + 53.0)); return r * (f.y * (0.75 + 0.5 * Noise(q * 0.35 + 31.0)) + f.z * 0.7 * clod) - pit * (0.75 + 0.45 * (n - 0.3));
            }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.at; float4 f = i.form; float rough = i.v.w, deep = 0.16 * i.c.a, pit, e = max(0.03, 0.7 * max(fwidth(p.x), fwidth(p.y))); half inside = saturate((0.75 - abs(p.x)) * 8.0) * saturate((1.5 - abs(p.y)) * 8.0); half3 r;
                if (deep < 0.01) { High(p, rough, f, pit); r = lerp(1.0, i.c.rgb, pit * (1.0 - 0.45 * rough * Noise(p * f.x * 0.9 + f.w))); }
                else
                {
                    /* the eye meets the rim before the ground behind it, and the far wall of the print before its bottom */ float far = length(i.v.xyz), top = f.y * 1.25 + f.z * 0.7, h = 0.0; float2 run = i.v.xy / max(i.v.z, 0.35 * far) * deep * (1.0 - smoothstep(350.0, 500.0, far));
                    if (far < 500.0) { int many = (int)max(4.0, _Steps.x * (1.0 - 0.0014 * far)); float by = (top + 1.05) / many, over = 1.0; h = top; for (int k = 0; k < many; k++) { float next = h - by, now = High(p + run * next, rough, f, pit) - next; if (now >= 0.0) { h = next + by * now / max(now + over, 0.001); break; } over = -now; h = next; } p += run * h; }
                    h = High(p, rough, f, pit); float no; float2 slope = float2(High(p + float2(e, 0), rough, f, no) - h, High(p + float2(0, e), rough, f, no) - h) * deep / e; float3 to = normalize(i.l.xyz), n = normalize(float3(-slope, 1));
                    /* the rim throws its shade into the print and on the ground behind it */ float2 on = to.xy / to.z * deep; float hid = 0.0; for (int s = 1; s <= (int)_Steps.y; s++) { float up = max(top - h, 0.0) * s / _Steps.y; hid = max(hid, High(p + on * up, rough, f, no) - h - up); }
                    /* light shines through snow, not through earth */ float sky = lerp(0.46, 0.66, saturate(i.c.g * 4.0 - 2.4)) + (_SunShade.w > 0.5 ? 0.0 : 0.05), lit = saturate(dot(n, to)) / to.z * (1.0 - 0.75 * saturate(hid * 3.0)); /* what lies in the shade has the colour of the sky or of the earth */ half3 dim = i.c.rgb / max(i.c.r, max(i.c.g, i.c.b)); dim *= sqrt(dim); float light = clamp((sky * (1.0 - 0.2 * pit) + (1.0 - sky) * lit) * (1.0 + 0.18 * saturate(h)) * (1.0 + 0.5 * f.z * saturate(abs(h) * 4.0) * (Noise(p * f.x * 4.0 + f.w) - 0.5)), 0.2, 1.9); r = lerp(1.0, i.c.rgb, pit) * light * lerp(dim, 1.0, saturate(light));
                }
                half3 o = saturate(lerp(1.0, r, saturate(i.l.w) * inside) * 0.5), off = abs(o - 0.5); /* untouched ground stays exactly as it is */ clip(max(off.r, max(off.g, off.b)) - 0.0015); return half4(o, 1.0);
            }
            ENDHLSL
        }
    }
}
