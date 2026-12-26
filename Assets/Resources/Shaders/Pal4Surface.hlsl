// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Finer ground and walls (packs with scene/textures) and light on the material (packs with scene/surfaceart).
// After SceneSurfaceDetail.shader and SurfaceArt.hlsl of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0),
// for the painted light of this game: there may be no sun, one picture often holds grass and paths or walls and windows, and the camera is free.
#ifndef PAL4_SURFACE
#define PAL4_SURFACE
TEXTURE2D(_GroundRelief); SAMPLER(sampler_GroundRelief); TEXTURE2D_ARRAY(_ArtAtlas); SAMPLER(sampler_ArtAtlas);
#define METRE 0.05
/* 1 on telephones: what can hardly be seen on a small screen is left out. A shader of its own, because asking at every point would cost more than it saves. */
#if defined(_PAL4_THRIFTY)
#define THRIFTY 1
#else
#define THRIFTY 0
#endif
static const half3 Grey = half3(0.25, 0.65, 0.10);
/// How much of a point is grass: pictures of meadows also show paths, kerbs and stones.
half Green(half3 t) { half m = max(t.g, 0.04); return smoothstep(0.02, 0.17, (t.g - t.b) / m) * smoothstep(-0.10, 0.06, (t.g - t.r) / m); }

// ---- finer ground and walls. _Detail: z = kind, w = strength
/// The relief seen from the side a surface faces, so that it is stretched nowhere: k = how much each of the three sides counts.
half3 Sides(float3 p, half3 n)
{
    /* the corners of a face may lean although the face does not, so the face itself counts more */
    half3 f = abs(normalize(cross(ddy(p), ddx(p)))), k = 0.3 * abs(n) + 0.7 * f; k *= k; k *= k * k * smoothstep(0.12, 0.4, f); k = max(k - (THRIFTY ? 0.3 : 0.06) * max(k.x, max(k.y, k.z)), 0.0); return k / max(k.x + k.y + k.z, 0.0001);
}
half4 Rough(float2 uv, float2 x, float2 y) { return SAMPLE_TEXTURE2D_GRAD(_GroundRelief, sampler_GroundRelief, uv, x, y); }
half4 Around(float3 p, float3 x, float3 y, half3 k, float2 off)
{
    #if THRIFTY
    float2 a = p.xy, u = x.xy, v = y.xy; if (k.x > 0.5) { a = p.zy; u = x.zy; v = y.zy; } else if (k.y > 0.5) { a = p.xz; u = x.xz; v = y.xz; } return Rough(a + off, u, v);
    #else
    half4 r = 0; UNITY_BRANCH if (k.x > 0.0) r += k.x * Rough(p.zy + off, x.zy, y.zy);
    UNITY_BRANCH if (k.y > 0.0) r += k.y * Rough(p.xz + off, x.xz, y.xz);
    UNITY_BRANCH if (k.z > 0.0) r += k.z * Rough(p.xy + off, x.xy, y.xy); return r;
    #endif
}
/// Telephones look from one side only; where two sides meet, neighbouring points take turns.
half3 One(half3 k, float2 at) { if (!THRIFTY) return k; float r = frac(52.9829189 * frac(dot(at, float2(0.06711056, 0.00583715)))); return r < k.x ? half3(1, 0, 0) : r < k.x + k.y ? half3(0, 1, 0) : half3(0, 0, 1); }
half3 Finer(half3 c, half3 t, float3 w, half3 n, float2 uv, float far, float2 at)
{
    int kind = (int)_Detail.z; float3 p = w * METRE; half close = 1.0 - smoothstep(320.0, 1500.0, far), level = saturate(abs(n.y)); half3 o = c;
    float2 q = p.xz + float2(0.37, 0.88) * p.y; /* only its large shapes: the fine ones would twist the grain into finger prints */ half4 clouds = SAMPLE_TEXTURE2D_BIAS(_GroundRelief, sampler_GroundRelief, q * 0.071, 3.5), detail, chips; half3 k = One(Sides(w, n), at); float3 dx = ddx(p), dy = ddy(p); half turf = kind == 0 ? Green(t) : 0.0; bool built = kind == 3 || kind == 6 || kind == 7 || kind == 8 || kind == 14;
    /* farther away the fine grain is one even tone */ half fine = THRIFTY ? 1.0 - smoothstep(450.0, 850.0, far) : 1.0; half4 even = 0.5; UNITY_BRANCH if (fine < 1.0) even = SAMPLE_TEXTURE2D_LOD(_GroundRelief, sampler_GroundRelief, q, 9.0); detail = even; chips = even; /* only what stands or grows needs these two */ UNITY_BRANCH if (fine > 0.0 && (built || turf > 0.0)) detail = lerp(even, Around(p * 0.38, dx * 0.38, dy * 0.38, k, clouds.rg * 0.064), fine); UNITY_BRANCH if (built || turf > 0.0) chips = Around(p * 0.145, dx * 0.145, dy * 0.145, k, 0.0);
    half3 grass = c * (1.0 + clamp(dot(detail.rga - 0.5, half3(0.15, 0.20, 0.32)) + 0.12 * (chips.a - 0.5), -0.2, 0.2) * (0.3 + 0.7 * close)) * lerp(half3(0.93, 0.96, 0.98), half3(1.06, 1.035, 0.99), smoothstep(0.2, 0.8, clouds.r));
    UNITY_BRANCH if (turf >= 1.0) return lerp(c, grass, _Detail.w); /* nothing but grass here */
    UNITY_BRANCH if (built)
    {
        /* the joints and boards are in the paint already: they get an upper and a lower edge. Nothing is assumed about the size of bricks. */
        float2 d = _MainTex_TexelSize.xy * float2(1.22, -0.93); half3 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + d).rgb, b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - d).rgb;
        half slope = clamp(dot(b - a, Grey), -0.23, 0.23), crease = clamp(dot(t - (a + b) * 0.5, Grey), -0.15, 0.15), ground = smoothstep(0.56, 0.97, level), grain = 0.21 * (detail.g - 0.5) + 0.23 * (detail.a - 0.5) + 0.16 * (chips.a - 0.5);
        half old = ground * saturate(1.0 - 4.0 * (max(t.r, t.g) - min(t.r, t.g))), crack = old * (1.0 - smoothstep(0.01, 0.068, chips.b)) * smoothstep(0.38, 0.72, clouds.r);
        o *= 1.0 + close * clamp(1.15 * crease + 0.42 * slope + grain * (0.55 + 0.45 * ground) - 0.16 * crack, -0.34, 0.32);
        half change = smoothstep(0.14, 0.79, clouds.r * 0.76 + chips.g * 0.25); o *= lerp(half3(0.91, 0.945, 0.965), half3(1.075, 1.045, 1.01), change);
        return lerp(c, lerp(o, grass, kind == 3 ? Green(t) * ground : 0.0), _Detail.w);
    }
    half4 coarse = clouds; bool stone = kind == 4 || kind == 5; if (stone) { p.y *= 1.38; dx.y *= 1.38; dy.y *= 1.38; } float2 off = (coarse.rg - 0.5) * 0.34;
    half4 rock = Around(p * 0.156, dx * 0.156, dy * 0.156, k, off * 0.156), grain = even; UNITY_BRANCH if (fine > 0.0) grain = lerp(even, Around(p * 0.46, dx * 0.46, dy * 0.46, k, off * 0.46), fine); half broken = saturate(1.54 * coarse.r + 0.52 * rock.g - 0.51), pores = (grain.g - 0.5) * 0.28 + (grain.r - 0.5) * 0.23 + (grain.a - 0.5) * 0.31;
    UNITY_BRANCH if (stone)
    {
        half moss = smoothstep(0.32, 0.78, broken + 0.24 * grain.r - 0.22), slot = (1.0 - smoothstep(0.012, 0.096, rock.b)) * (0.42 + 0.6 * broken), lip = smoothstep(0.046, 0.12, rock.b) * (1.0 - smoothstep(0.12, 0.22, rock.b));
        /* moss only where the painter had some green */ moss *= saturate((t.g - max(t.r, t.b)) * 9.0 + 0.25); o *= lerp(half3(1.02, 1.01, 0.99), half3(0.74, 0.86, 0.62), moss * 0.8); o *= 0.97 + close * (pores + (0.105 * lip - 0.27 * slot) * (1.0 - moss * 0.65) + 0.21 * (rock.r - 0.5));
    }
    else if (kind == 13) o *= half3(0.985, 0.995, 1.01) * (1.0 + close * pores * 0.3);
    else { half gravel = kind == 12 ? 0.27 : 0.09; o *= 1.0 + (0.25 + 0.75 * close) * (pores + (rock.g - 0.5) * 0.15 + (smoothstep(0.12, 0.41, grain.b) - 0.5) * gravel) * (kind == 2 ? 0.55 : 1.0); o *= lerp(half3(1.035, 1.02, 0.97), half3(0.93, 0.95, 0.965), broken); }
    return lerp(c, lerp(o, grass, turf), _Detail.w);
}

// ---- light on the material. _Detail: x = kind, y = strength
static const float Repeats[12] = { 1.0 / 1.6, 1.0 / 1.6, 1.0 / 1.4, 1.0 / 2.4, 1.0 / 4.0, 1.0 / 2.0, 1.0 / 1.6, 1.0 / 1.2, 1.0 / 1.8, 1.0 / 0.8, 1.0 / 1.2, 1.0 / 1.2 };
half4 Art(float2 uv, float2 x, float2 y, int kind) { half4 d = SAMPLE_TEXTURE2D_ARRAY_GRAD(_ArtAtlas, sampler_ArtAtlas, uv, kind, x, y); d.rg = d.rg * 2.0 - 1.0; return d; }
half4 Art(float2 uv, int kind) { half4 d = SAMPLE_TEXTURE2D_ARRAY(_ArtAtlas, sampler_ArtAtlas, uv, kind); d.rg = d.rg * 2.0 - 1.0; return d; }
/// How the surface leans at this point, how rough it is and how open. Bedding of cliffs runs on around their corners.
void Lean(int kind, float3 w, half3 n, half3 t, float2 at, out half3 lean, out half2 finish)
{
    float3 p = w * METRE * Repeats[kind], dx = ddx(w) * METRE, dy = ddy(w) * METRE; float own = Repeats[kind];
    UNITY_BRANCH if (kind == 4 || kind == 5) { half3 k = One(Sides(w, n), at); /* layers are seen on the walls of a cliff, not on top of it */ half4 x = 0, y = 0, z = 0; UNITY_BRANCH if (k.x > 0.0) x = Art(p.zy, dx.zy * own, dy.zy * own, kind) * k.x; UNITY_BRANCH if (k.y > 0.0) y = Art(w.xz * METRE * Repeats[5], dx.xz * Repeats[5], dy.xz * Repeats[5], 5) * k.y; UNITY_BRANCH if (k.z > 0.0) z = Art(p.xy, dx.xy * own, dy.xy * own, kind) * k.z; lean = half3(y.r + z.r, x.g + z.g, x.r + y.g) * (kind == 4 ? 0.72 : 1.0); finish = x.ba + y.ba + z.ba; return; }
    float3 u = float3(1, 0, 0), v = float3(0, 0, 1); if (kind == 6 && abs(n.y) < 0.995) { u = normalize(float3(n.z, 0, -n.x)); v = cross(u, n); } else if (kind != 0 && abs(n.y) < 0.72) { u = abs(n.x) > abs(n.z) ? float3(0, 0, 1) : float3(1, 0, 0); v = float3(0, 1, 0); }
    half4 d = Art(float2(dot(p, u), dot(p, v)), kind); UNITY_BRANCH if (kind == 0 || kind == 3) { half bare = kind == 0 ? 0.85 * (1.0 - Green(t)) : 0.64 * smoothstep(0.055, 0.20, 1.0 - d.a); UNITY_BRANCH if (bare > 0.004) d = lerp(d, Art(w.xz * METRE * Repeats[1], dx.xz * Repeats[1], dy.xz * Repeats[1], 1), bare); }
    /* the wind draws its lines on level sand, here more and there less, not on banks and walls */ UNITY_BRANCH if (kind == 2) d = lerp(Art(float2(dot(p, u), dot(p, v)) * (Repeats[1] / Repeats[2]), 1), d, smoothstep(0.86, 0.97, abs(n.y)) * (0.25 + 0.6 * smoothstep(0.35, 0.65, SAMPLE_TEXTURE2D(_GroundRelief, sampler_GroundRelief, w.xz * (METRE * 0.047)).r)));
    lean = u * d.r + v * d.g; finish = d.ba;
}
/// Changes only what the relief changes of the light, so that the painted light and its shadows stay. Open: how much of the sun gets here.
half3 Lights(half3 c, half3 t, float3 w, half3 n, half3 to, half3 light, half open, float far, float2 at)
{
    int kind = (int)_Detail.x; half fade = 1.0 - smoothstep(420.0, THRIFTY ? 950.0 : 1500.0, far); UNITY_BRANCH if (fade <= 0.0) return c;
    half3 lean; half2 finish; Lean(kind, w, n, t, at, lean, finish); half cavity = saturate(1.0 - finish.y); lean -= n * dot(n, lean); half3 m = normalize(n + lean * (0.95 * fade));
    half nl = dot(n, to), ml = dot(m, to), relief = clamp(ml - nl, -0.38, 0.38) * smoothstep(-0.35, 0.32, nl), wet = kind == 1 ? 1.0 - smoothstep(0.47, 0.68, finish.x) : 0.0; light *= lerp(0.45, 1.0, open);
    half3 o = c * (1.0 - fade * (0.76 * cavity + 0.09 * wet)) * (1.0 + light * (0.83 * relief));
    /* a soft highlight, smaller on what is polished or damp; none where the painter has put a shadow */
    half gloss = saturate(1.0 - finish.x + 0.23 * wet); float3 eye = normalize(_WorldSpaceCameraPos - w); half nh = saturate(dot(m, normalize(eye + to))), lobe = smoothstep(0.875 + 0.089 * gloss, 0.97 + 0.029 * gloss, nh), spec = lobe * gloss * gloss * smoothstep(0.02, 0.38, ml) * finish.y * open, value = dot(c, Grey);
    o += light * (kind == 9 ? c * 0.72 : half3(0.14, 0.15, 0.16) * saturate(value * 3.0)) * (spec * fade); return lerp(c, o, _Detail.y);
}
#endif
