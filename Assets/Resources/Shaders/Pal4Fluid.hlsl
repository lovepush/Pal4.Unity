// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the falls, the brook and the spray of the fluid (Fluid.cs) have in common: light on white water, what one sees through clear water and in it.
#ifndef PAL4_FLUID
#define PAL4_FLUID
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#include "Pal4Fog.hlsl"
TEXTURE2D(_FluidGrain); SAMPLER(sampler_FluidGrain); TEXTURE2D(_FluidRipple); SAMPLER(sampler_FluidRipple); TEXTURE2D(_FallTex); SAMPLER(sampler_FallTex);
float4 _FluidTone; // white water in the light of the place
float4 _FluidSun; // where the light comes from; how much of it comes straight from there
float4 _FluidClock; // seconds (they begin anew after 64), seconds since the last step of the falls, seconds for the spray, 1 / columns of the picture of the falls
float4 _FluidDeep; // what clear water gives back; how murky it is
float4 Grain(float2 uv) { return SAMPLE_TEXTURE2D(_FluidGrain, sampler_FluidGrain, uv); }
float4 GrainAt(float2 uv, float lod) { return SAMPLE_TEXTURE2D_LOD(_FluidGrain, sampler_FluidGrain, uv, lod); }
float4 Ripple(float2 uv) { return SAMPLE_TEXTURE2D(_FluidRipple, sampler_FluidRipple, uv); }
/// How far what stands behind this point is behind it.
float Room(float2 at, float z) { return LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams) - z; }
/// White water scatters the light many times: its shade is soft and never dark, and some of the light comes through from behind.
half3 White(float3 n, float3 eye, float hollow)
{
    float sun = dot(n, _FluidSun.xyz), wrap = saturate(sun * 0.55 + 0.45), sky = saturate(n.y * 0.4 + 0.62), through = pow(saturate(dot(-eye, _FluidSun.xyz)), 3.0) * 0.25; float light = lerp(sky, wrap, 0.35 + 0.35 * _FluidSun.w) + through; light *= lerp(0.52, 1.0, hollow);
    return _FluidTone.rgb * lerp(half3(0.36, 0.45, 0.47), half3(0.98, 0.99, 0.98), saturate(light * 1.12));
}
/// The sky, or dark slopes where the ray runs flat.
half3 Sky(float3 r) { return _FluidTone.rgb * lerp(half3(0.20, 0.27, 0.20), half3(0.72, 0.80, 0.86), smoothstep(0.10, 0.75, abs(r.y) + 0.02)); }
/// What a ray along the surface runs into, as far as it is on the screen; else the sky.
half3 Mirrored(float3 w, float3 r, float2 pixel, float step1)
{
    half3 seen = Sky(r); r.y = abs(r.y) + 0.02; float3 p = w + r * step1 * (0.4 + 0.6 * frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))));
    [loop] for (int k = 0; k < 12; k++)
    {
        float4 c = TransformWorldToHClip(p); if (c.w < 1.0) break; float2 s = ComputeNormalizedDeviceCoordinates(p, UNITY_MATRIX_VP); if (any(s < 0.01) || any(s > 0.99)) break; float e = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, s, 0).r, _ZBufferParams);
        if (e < c.w && c.w - e < step1 * 2.5) { float2 rim = smoothstep(0.0, 0.12, min(s, 1.0 - s)); seen = lerp(seen, SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, s, 0).rgb, rim.x * rim.y); break; }
        step1 *= 1.4; p += r * step1;
    }
    return seen;
}
float4 _FallBack; // the main fall as a leaning plane: z at its foot, y there, how far back for each unit up, how high
float4 _FallWide; // its left end, 1 / width, rows a second, first column and columns / 1024 (whole and broken part)
float4 _FallWhen[4]; // seconds on the way at 16 heights from the foot up
/// The great fall as it is seen in the water.
half3 FallIn(float3 w, float3 r, half3 seen)
{
    float lean = r.z + r.y * _FallBack.z; if (_FallBack.w < 1.0 || lean > -0.02) return seen; float t = (_FallBack.x - (w.y - _FallBack.y) * _FallBack.z - w.z) / lean; if (t < 0.0) return seen; float3 p = w + r * t; float u = (p.x - _FallWide.x) * _FallWide.y, h = (p.y - _FallBack.y) / _FallBack.w; if (u < 0.0 || u > 1.0 || h < 0.0 || h > 1.0) return seen;
    float k = h * 15.0; uint i = min(14u, (uint)k); float when = lerp(_FallWhen[i >> 2][i & 3], _FallWhen[(i + 1) >> 2][(i + 1) & 3], k - i); float4 d = SAMPLE_TEXTURE2D_LOD(_FallTex, sampler_FallTex, float2((frac(_FallWide.w) * 1024.0 * u + floor(_FallWide.w)) * _FluidClock.w, (when - _FluidClock.y) * _FallWide.z / 1024.0), 0); float a = saturate(1.0 - exp(-d.x * 2.0 - d.z * 0.4)) * smoothstep(0.0, 0.05, min(u, 1.0 - u)) * smoothstep(1.0, 0.8, h);
    return lerp(seen, FogOver(_FluidTone.rgb * lerp(0.62, 0.90, saturate(d.x * 0.6)), FogLeft(t)), a * 0.9);
}
float Fresnel(float up) { float f = 1.0 - saturate(up); float f2 = f * f; return 0.02 + 0.98 * f2 * f2 * f; }
/// Clear mountain water swallows red first; what little it gives back is blue green.
half3 Deep(half3 ground, float path, float air) { half3 left = exp(-path * float3(0.0125, 0.0046, 0.0056) * _FluidDeep.w * (1.0 + air)); return ground * left + _FluidTone.rgb * lerp(_FluidDeep.rgb, _FluidDeep.rgb * 0.45 + half3(0.42, 0.55, 0.54), saturate(air)) * (1.0 - left); }
float Glint(float3 n, float3 eye, float sharp) { float s = saturate(dot(normalize(eye + _FluidSun.xyz), n)); return pow(s, sharp) * (0.25 + 0.75 * _FluidSun.w); }
#endif
