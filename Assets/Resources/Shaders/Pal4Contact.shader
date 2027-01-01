// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The small dark place where things touch: under a sole, below an arm on a table. ContactFeature.cs has it looked for in the picture of the depths, a short way from every point.
// First pass: red = something close by stands before the sun, green = something close by covers the sky. Second pass: the same without grain.
// Before them, small: the nearest of people and things in every block of the picture, and which blocks are near enough to one. Everywhere else nothing has to be looked for.
Shader "Pal4/Contact"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    // everything, and people and things alone: neither blades of grass nor leaves nor walls count as something that touches
    TEXTURE2D_X_FLOAT(_PalContactDepth);
    TEXTURE2D_X_FLOAT(_PalContactThings);
    // how thick they are, in sixteenths of 16: the depths tell only where their near side is; and whether it is somebody
    TEXTURE2D_X(_PalContactThick);
    // points of the picture, and the size of one
    float4 _PalContactSize;
    // half of the view at distance 1; how far to look for the sun and for the sky
    float4 _PalContactEye;
    // towards the sun and upwards, as the eye sees it: right, up, ahead; w: the sun shines
    float4 _PalContactSun, _PalContactUp;

    #if defined(_PAL4_THRIFTY)
    #define SUN_STEPS 6
    #define SKY_STEPS 4
    #define SKY_WAYS 1
    #else
    #define SUN_STEPS 10
    #define SKY_STEPS 6
    #define SKY_WAYS 3
    #endif

    #define BLOCK 16
    #define AROUND 14
    float Unit(float z) { return 2.0 * z * _PalContactEye.y * _PalContactSize.w; } // size of a point there
    float4 Blocks(Varyings i) : SV_Target
    {
        uint2 from = uint2(i.positionCS.xy) * BLOCK, end = uint2(_PalContactSize.xy) - 1; float most = UNITY_RAW_FAR_CLIP_VALUE;
        [loop] for (uint y = 0; y < BLOCK; y++) [loop] for (uint x = 0; x < BLOCK; x++) { float d = LOAD_TEXTURE2D_X(_BlitTexture, min(from + uint2(x, y), end)).r;
            #if UNITY_REVERSED_Z
            most = max(most, d);
            #else
            most = min(most, d);
            #endif
        }
        return most == UNITY_RAW_FAR_CLIP_VALUE ? 1e5 : min(LinearEyeDepth(most, _ZBufferParams), 6e4);
    }
    float4 Around(Varyings i) : SV_Target
    {
        int2 at = int2(i.positionCS.xy), end = (int2(_PalContactSize.xy) + BLOCK - 1) / BLOCK - 1; float reach = 1.25 * max(_PalContactEye.z, _PalContactEye.w);
        [loop] for (int y = -AROUND; y <= AROUND; y++) [loop] for (int x = -AROUND; x <= AROUND; x++)
        {
            int2 q = at + int2(x, y); if (any(q < 0) || any(q > end)) continue; float z = LOAD_TEXTURE2D_X(_BlitTexture, q).r; if (z >= _PalContactUp.w) continue;
            float2 gap = max(abs(float2(x, y)) - 1.0, 0.0) * BLOCK; if (length(gap) * Unit(z) <= reach) return 1;
        }
        return 0;
    }
    TEXTURE2D_X(_PalContactNear);
    bool Alone(float2 px) { return LOAD_TEXTURE2D_X(_PalContactNear, uint2(px) / BLOCK).r < 0.5; }

    float Eye(float2 px) { return LinearEyeDepth(LOAD_TEXTURE2D_X(_PalContactDepth, uint2(clamp(px, 0.0, _PalContactSize.xy - 1.0))).r, _ZBufferParams); }
    float Thing(float2 px) { return LinearEyeDepth(LOAD_TEXTURE2D_X(_PalContactThings, uint2(px)).r, _ZBufferParams); }
    float3 Place(float2 px, float z) { return float3((px * _PalContactSize.zw * 2.0 - 1.0) * _PalContactEye.xy * z, z); }
    float2 Seen(float3 p) { return (p.xy / (p.z * _PalContactEye.xy) * 0.5 + 0.5) * _PalContactSize.xy; }

    // The way a surface faces, from the nearer neighbour on each side, so that no edge is rounded off.
    float3 Facing(float2 px, float3 p)
    {
        const float2 x = float2(1, 0), y = float2(0, 1); float l = Eye(px - x), r = Eye(px + x), d = Eye(px - y), u = Eye(px + y);
        float3 a = abs(l - p.z) < abs(r - p.z) ? p - Place(px - x, l) : Place(px + x, r) - p, b = abs(d - p.z) < abs(u - p.z) ? p - Place(px - y, d) : Place(px + y, u) - p;
        float3 n = cross(b, a); return n / max(length(n), 1e-6);
    }
    // How near the first thing is that lies across the way: 1 right here, 0 none.
    float Across(float3 p, float3 way, float reach, int steps, float grain, float slack, float thick, bool body)
    {
        float near = 0;
        [unroll] for (int k = 0; k < steps; k++)
        {
            float s = (k + grain) / steps; s *= 0.35 + 0.65 * s; float3 q = p + way * (reach * s); float2 at = Seen(q); if (near > 0.0 || q.z < 5.5 || any(at < 0.0) || any(at >= _PalContactSize.xy)) continue;
            /* what lies far behind the first surface is not hidden by it: nobody is a wall, and a sword on a bed is no beam. It is seen aslant, so the way through it is longer than it is thick */ float behind = q.z - Thing(at); if (behind <= slack || behind >= thick) continue;
            /* and what is low covers little of the sky a few steps away */ float2 what = LOAD_TEXTURE2D_X(_PalContactThick, uint2(at)).rg; float low = 16.0 * what.r;
            /* arms, clothes and the sword on the back touch the body all the time, and it has few triangles: each of them would show. Only what is not a body itself darkens one */ if (body && what.g > 0.5) continue;
            if (behind < 0.4 + 1.5 * low) near = saturate(1.0 - s * max(1.0, reach / (1.0 + 1.5 * low)));
        }
        return near;
    }

    float4 March(Varyings i) : SV_Target
    {
        float2 px = floor(i.texcoord * _PalContactSize.xy) + 0.5; UNITY_BRANCH if (Alone(px)) return 0; float z = Eye(px); if (z >= _PalContactUp.w) return 0;
        /* sixteen beginnings, which the second pass brings together again */ const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; uint2 c = uint2(px) & 3; float v = m[c.y * 4 + c.x], grain = (fmod(v * 7.0, 16.0) + 0.5) / 16.0;
        float3 p = Place(px, z), n = Facing(px, p), up = _PalContactUp.xyz; float unit = Unit(z), slack = 0.15 + 0.5 * unit, most = (AROUND - 1) * BLOCK * unit; /* right before the lens no further than the blocks are looked at */ float2 reach = min(_PalContactEye.zw, most); /* hair is not among the things, but lies close before them */ bool body = LOAD_TEXTURE2D_X(_PalContactThick, uint2(px)).g > 0.5 && abs(Thing(px) - z) < 12.0; p += n * (0.15 + unit); float sun = 0, sky = 0;
        if (_PalContactSun.w > 0.5) { float open = dot(n, _PalContactSun.xyz); if (open > 0.02) sun = saturate(1.6 * Across(p, _PalContactSun.xyz, reach.x, SUN_STEPS, grain, slack, 10.0, body)) * smoothstep(0.02, 0.2, open); }
        float3 axis = normalize(n * 0.7 + up * 0.45), a = normalize(cross(axis, abs(axis.z) < 0.9 ? float3(0, 0, 1) : float3(1, 0, 0))), b = cross(axis, a);
        [unroll] for (int w = 0; w < SKY_WAYS; w++) { float s, k; sincos((v / 16.0 + w) / SKY_WAYS * 6.2831853, s, k); sky += Across(p, axis * 0.5 + (a * k + b * s) * 0.866, reach.y, SKY_STEPS, frac(grain + w * 0.37), slack, 8.0, body); }
        return float4(sun, saturate(1.7 * sky / SKY_WAYS), 0, 0) * (1.0 - smoothstep(0.6, 1.0, z / _PalContactUp.w));
    }

    float4 Even(Varyings i) : SV_Target
    {
        float2 px = floor(i.texcoord * _PalContactSize.xy) + 0.5, sum = 0; UNITY_BRANCH if (Alone(px)) return 0; float z = Eye(px), all = 0; if (z >= _PalContactUp.w) return 0;
        [unroll] for (int y = -2; y < 2; y++) [unroll] for (int x = -2; x < 2; x++) { float2 q = clamp(px + float2(x, y), 0.5, _PalContactSize.xy - 0.5); float w = saturate(1.0 - abs(Eye(q) - z) / (1.2 + 0.008 * z)) + 0.001; sum += LOAD_TEXTURE2D_X(_BlitTexture, uint2(q)).rg * w; all += w; }
        return float4(sum / all, 0, 0);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_fragment _ _PAL4_THRIFTY
            #pragma vertex Vert
            #pragma fragment March
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Even
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Blocks
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Around
            ENDHLSL }
    }
}
