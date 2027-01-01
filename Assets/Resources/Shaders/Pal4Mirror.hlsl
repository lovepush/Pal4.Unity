// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The mirrors of level water (Visuals.cs, RenderMirror): what stands beyond the water, seen from below. Waves draw out what one sees in water, and never leave it an edge as sharp as that of the thing itself.
#ifndef PAL4_MIRROR
#define PAL4_MIRROR
TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex); TEXTURE2D(_MirrorTex2); SAMPLER(sampler_MirrorTex2);
float4x4 _MirrorVP; float4 _MirrorLevel; float4x4 _MirrorVP2; float4 _MirrorLevel2; // height, whether there is one, rows of its picture
/// soft: how far it is drawn out, a share of the height of the picture, mostly towards the eye (upwards on what is seen): beyond the foot of a wall there is nothing in the mirror.
half4 Drawn(TEXTURE2D_PARAM(pic, how), float4x4 see, float3 at, float2 bend, float soft, float rows)
{
    float4 q = mul(see, float4(at, 1)); if (q.w < 0.01) return 0; float2 uv = q.xy / q.w * 0.5 + 0.5 + bend; float lod = log2(max(1.0, soft * rows / 6.0)); half4 s = 0; float all = 0;
    [unroll] for (int k = 0; k < 9; k++) { float w = sin((k + 0.5) * 0.349); s += SAMPLE_TEXTURE2D_LOD(pic, how, saturate(uv + float2(((uint)k % 3 - 1.0) * 0.22, 0.125 - k * 0.125) * soft), lod) * w; all += w; }
    return s / all;
}
/// What is seen in the water (its colour times a), a: how much of it there is. high: how high the water lies here when it is calm. there: 1 where the water has a mirror, whatever is in it.
half4 Mirror(float3 w, float high, float2 bend, float soft, out float there)
{
    half4 s = 0; float left = 1.0; if (_MirrorLevel.y > 0.5) { float k = 1.0 - smoothstep(5.0, 12.0, abs(high - _MirrorLevel.x)); if (k > 0.0) { s = Drawn(TEXTURE2D_ARGS(_MirrorTex, sampler_MirrorTex), _MirrorVP, float3(w.x, _MirrorLevel.x, w.z), bend, soft, _MirrorLevel.z) * k; left -= k; } }
    if (left > 0.01 && _MirrorLevel2.y > 0.5) { float k = left * (1.0 - smoothstep(5.0, 12.0, abs(high - _MirrorLevel2.x))); if (k > 0.0) s += Drawn(TEXTURE2D_ARGS(_MirrorTex2, sampler_MirrorTex2), _MirrorVP2, float3(w.x, _MirrorLevel2.x, w.z), bend, soft, _MirrorLevel2.z) * k; left -= k; }
    there = 1.0 - left; return s;
}
#endif
