// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What people wear takes the light as cloth, silk, leather, metal, jade or skin does. The painted folds and seams give the relief; a small picture made from packs (actor/attire) tells which part is what. The painted light and its colours stay: only what the relief and the finish change is added.
#ifndef PAL4_ATTIRE
#define PAL4_ATTIRE
TEXTURE2D(_AttireTex); SAMPLER(sampler_AttireTex); // r metal, g silk, b leather, a skin; metal and skin together: jade and jewels
static const half3 Weigh = half3(0.3, 0.6, 0.1);
half Bright(float2 uv) { return dot(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb, Weigh); }
/// What a polished thing sees around it: sky above, a bright line at the horizon, ground below.
half3 Around(float3 r) { half up = smoothstep(-0.12, 0.35, r.y), line_ = exp(-abs(r.y - 0.06) * 7.0), side = 0.5 + 0.5 * sin(atan2(r.x, r.z) * 3.0 + 0.7); return lerp(half3(0.16, 0.14, 0.12), half3(0.50, 0.56, 0.64), up) + half3(0.52, 0.48, 0.42) * line_ * (0.45 + 0.55 * side); }
half3 Attire(half3 c, half3 t, float3 w, half3 n, float2 uv, half3 to, half sunny, half3 body)
{
    float3 dx = ddx(w), dy = ddy(w); float2 ux = ddx(uv), uy = ddy(uv); float2 size = _MainTex_TexelSize.zw; float grain = max(length(ux * size), length(uy * size)); /* points of the picture for each point of the screen */ half near = 1.0 - smoothstep(1.2, 4.0, grain);
    float3 eye = normalize(_WorldSpaceCameraPos - w); float det = ux.x * uy.y - ux.y * uy.x; float3 u = 0, v = 0; if (abs(det) > 1e-14) { u = (dx * uy.y - dy * ux.y) / det; v = (dy * ux.x - dx * uy.x) / det; } u -= n * dot(n, u); v -= n * dot(n, v); float lu = max(length(u), 1e-5), lv = max(length(v), 1e-5); u /= lu; v /= lv;
    half4 k = _Attire.y > 0.5 ? SAMPLE_TEXTURE2D(_AttireTex, sampler_AttireTex, uv) : half4(0, 0, 0, 0); half jewel = saturate(2.0 * min(k.r, k.a)), metal = saturate(k.r - jewel), skin = saturate(k.a - jewel), silk = k.g, hide = k.b, cloth = saturate(1.0 - jewel - metal - skin - silk - hide);
    /* the relief, from what is painted: fine seams and wide folds */ float2 e = _MainTex_TexelSize.xy * clamp(grain, 1.0, 4.0); half a = Bright(uv + float2(e.x, 0)) - Bright(uv - float2(e.x, 0)), b = Bright(uv + float2(0, e.y)) - Bright(uv - float2(0, e.y)); e *= 3.0; half a3 = Bright(uv + float2(e.x, 0)) - Bright(uv - float2(e.x, 0)), b3 = Bright(uv + float2(0, e.y)) - Bright(uv - float2(0, e.y));
    /* what the packing of the picture has left is no fold */ a = sign(a) * max(0.0, abs(a) - 0.025); b = sign(b) * max(0.0, abs(b) - 0.025); a3 = sign(a3) * max(0.0, abs(a3) - 0.03); b3 = sign(b3) * max(0.0, abs(b3) - 0.03);
    half depth = (cloth * 1.1 + silk * 0.75 + hide * 1.5 + metal * 1.2 + jewel * 1.2 + skin * 0.35) * _Attire.x; half2 lean = -clamp((half2(a, b) * 0.4 + half2(a3, b3) * 0.6) * depth, -0.75, 0.75) * lerp(0.35, 1.0, near);
    lean = clamp(lean, -0.5, 0.5); half3 m = normalize(n + u * lean.x + v * lean.y); half nl = dot(n, to), ml = dot(m, to), nv = saturate(dot(m, eye)); half3 h = normalize(to + eye); half nh = saturate(dot(m, h)), power = lerp(0.7, 1.0, sunny) * _Attire.x;
    half shape = lerp(0.92, 1.06, smoothstep(-0.7, 0.85, nl)), relief = clamp(ml - nl, -0.35, 0.35) * smoothstep(-0.5, 0.3, nl); /* light goes a little way into skin: its shade is warm and soft */ half3 o = c * lerp(1.0, lerp(shape, lerp(0.94, 1.04, smoothstep(-0.6, 0.8, nl)), skin), saturate(_Attire.x)) * (1.0 + relief * (0.85 - 0.6 * skin) * power); o *= 1.0 + half3(0.05, 0.0, -0.03) * (skin * saturate(1.0 - abs(nl) * 2.5));
    half3 ground = o; o = 0; /* what shines is laid over the light that is there: bright cloth keeps its folds */ half away = pow(1.0 - nv, 3.0); half3 tint = t * body, lit = saturate(ml * 1.2 + 0.25);
    /* loose fibres catch the light at the edge of cloth */ o += tint * (away * 0.42 * cloth * power);
    /* silk: a long soft band across the threads, with the colour of the cloth, and an edge that shines */ half th = dot(normalize(u + m * 0.02), h), band = pow(saturate(1.0 - th * th), 26.0) * saturate(nh * 1.6 - 0.35), soft = pow(nh, 10.0); o += (tint * 0.62 + 0.07 * body) * (silk * power * lit * (0.34 * soft + 0.30 * band)) + (tint * 0.8 + 0.05 * body) * (silk * away * 0.45 * power);
    /* leather: a broad dull highlight, stronger where it is worn smooth */ o += (tint * 0.5 + 0.10 * body) * (hide * power * lit * (0.62 * pow(nh, 18.0) + 0.30 * away));
    o = ground + o * saturate(1.15 - ground); ground = o;
    /* metal has no colour of its own besides what it reflects */ half worth = saturate(dot(t, Weigh) * 2.2 + 0.15); half3 pure = t / max(max(t.r, max(t.g, t.b)), 0.08); half3 round = Around(reflect(-eye, m)); half3 shine = pure * round * (1.15 * worth) + pure * (pow(nh, 90.0) * 1.3 * worth * lit); shine *= body; o = lerp(o, o * 0.84 + shine * (0.42 * saturate(0.25 + 1.3 * dot(t, Weigh))) * saturate(1.3 - o), metal * min(1.0, _Attire.x)); ground = o; o = 0;
    /* jade and jewels: light gathers inside, on the side that lies away from it, below a smooth skin */ half inner = pow(saturate(dot(eye, -normalize(to + m * 0.5)) * 0.5 + 0.5), 2.0), facet = pow(nh, 160.0), wide = pow(nh, 22.0); o += (tint * (0.42 * inner + 0.30 * wide) + body * (0.95 * facet + 0.10 * wide) + round * body * (0.04 + 0.42 * away)) * (jewel * power);
    o += half3(0.10, 0.085, 0.075) * body * (skin * power * lit * pow(nh, 14.0) * 0.55) + tint * half3(1.0, 0.72, 0.62) * (skin * away * 0.16 * power);
    return ground + o * saturate(1.15 - ground);
}
#endif
