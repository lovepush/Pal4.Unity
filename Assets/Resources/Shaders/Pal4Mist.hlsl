// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The mist of SceneClouds for telephones: every surface works out for itself how much of it lies before it. Pal4Clouds.shader does it better, but has to read the depth in the middle of the picture,
// and a telephone then puts the whole picture away and fetches it again; that cost more than everything else that stood in it.
#ifndef PAL4_MIST
#define PAL4_MIST
#include "Pal4Fog.hlsl"
TEXTURE2D(_AirNoise); SAMPLER(sampler_AirNoise); // a slice of the noise: asking for one in three dimensions is slow there
float4 _AirBand; // from, to, density for each unit, most: 0 = no mist, or it is laid over the finished picture
float4 _AirColor; // w: 1 / size of the swathes
float4 _AirMore; // how far it has drifted (x, z); z: 1 / how deep under its top it gets as dense as it is
/// The mist before a place: its colour, already multiplied with how much it hides, and how much of the place is left.
half4 Before(float3 w)
{
    const half4 NONE = half4(0, 0, 0, 1); UNITY_BRANCH if (_AirBand.w <= 0.0) return NONE;
    float3 o = _WorldSpaceCameraPos, d = w - o; float len = length(d); d /= max(len, 1e-3); /* right before the lens there is none */ float from = 60.0, to = min(len, 9000.0);
    float hi = _AirBand.y - o.y, lo = _AirBand.x - o.y; if (abs(d.y) > 1e-4) { float a = hi / d.y, b = lo / d.y; from = max(from, min(a, b)); to = min(to, max(a, b)); } else if (hi < 0.0 || lo > 0.0) to = 0.0;
    UNITY_BRANCH if (to <= from) return NONE;
    /* three places on the way, the more of them the nearer: how far they are, how deep they lie, how dense it is there */ const float3 AT = float3(1.0, 9.0, 25.0) / 36.0; const half3 PART = half3(1.0, 3.0, 5.0) / 9.0; float3 s = from + (to - from) * AT; half3 h = saturate((_AirBand.y - o.y - d.y * s) * _AirMore.z), n;
    float2 q = (o.xz + o.y * float2(0.96, 1.28)) * _AirColor.w + _AirMore.xy, r = (d.xz + d.y * float2(0.96, 1.28)) * _AirColor.w;
    n.x = SAMPLE_TEXTURE2D_LOD(_AirNoise, sampler_AirNoise, q + r * s.x, 0).r; n.y = SAMPLE_TEXTURE2D_LOD(_AirNoise, sampler_AirNoise, q + r * s.y, 0).r; n.z = SAMPLE_TEXTURE2D_LOD(_AirNoise, sampler_AirNoise, q + r * s.z, 0).r; n = n * 0.8 + 0.1;
    half3 gone = smoothstep(0.30, 0.78, n) * h * h * (3.0 - 2.0 * h) * smoothstep(60.0, 420.0, s) * PART; float deep = dot(gone, 1.0) * (to - from) * _AirBand.z * 1.3; half part = (1.0 - exp(-deep)) * _AirBand.w;
    /* most of it lies somewhere on the way: there it stands in the fog of the place itself */ return half4(FogOver(_AirColor.rgb, FogLeft(to * 0.6)) * (part * (0.72 + 0.4 * dot(gone, n) / max(dot(gone, 1.0), 1e-3))), 1.0 - part);
}
/// glow: c only adds light.
half3 Air(half3 c, float3 w, bool glow) { half4 m = Before(w); return c * m.a + (glow ? 0.0 : m.rgb); }
#endif
