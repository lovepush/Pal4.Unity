// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The clothes of the party. Two things make the relief: what is painted (folds, seams, borders and flowers, worked out in Fabrics.cs) and the threads, which lie on the body as it was made and so neither stretch with the picture nor swim when it moves. A picture of what lies around is seen in silk, leather and metal. The painted colours stay: on an average nothing gets lighter or darker.
#ifndef PAL4_FABRIC
#define PAL4_FABRIC
TEXTURE2D(_FabricTex); // rg slope of the painted relief, b how open, a how smooth
TEXTURE2D_ARRAY(_PalWeaves); SAMPLER(sampler_PalWeaves); // rg slope, b height, a tone; linen, cotton, twill, satin, leather, unevenness
TEXTURECUBE(_PalRoom); SAMPLER(sampler_PalRoom); // r sky, g what shines, b ground
static const float Tile[6] = { 3.1, 2.7, 2.9, 1.8, 3.6, 24.0 }; // how much of a body one picture of threads covers (a person is about 70 high)
/// What a thing sees around it, in the colours of the place. blur: 0 a mirror, 1 only light and dark.
half3 Room(float3 r, half blur) { half3 k = SAMPLE_TEXTURECUBE_LOD(_PalRoom, sampler_PalRoom, r, blur * 6.0).rgb; bool sun = _SunShade.w > 0.5; half3 sky = sun ? half3(0.50, 0.58, 0.68) : half3(0.34, 0.33, 0.33), shine = sun ? half3(1.0, 0.95, 0.84) : half3(0.80, 0.72, 0.60), ground = sun ? half3(0.24, 0.22, 0.18) : half3(0.17, 0.15, 0.13); if (_PalFog.x > 0.5 && _NoFog < 0.5) sky = lerp(sky, _PalFogColor.rgb, 0.45); return sky * k.r + shine * k.g + ground * k.b; }
/// Adds the threads of one kind, laid on from three sides. s: the slope along the axes of the body.
void Lay(int kind, float size, float3 p, float3 px, float3 py, half3 side, half much, inout float3 s, inout half2 look)
{
    p /= size; px /= size; py /= size; half4 a;
    UNITY_BRANCH if (side.x > 0.02) { a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_PalWeaves, sampler_PalWeaves, p.zy, kind, px.zy, py.zy) - 0.5; s.zy += a.rg * (4.0 * side.x * much); look += a.ba * (side.x * much); }
    UNITY_BRANCH if (side.y > 0.02) { a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_PalWeaves, sampler_PalWeaves, p.xz, kind, px.xz, py.xz) - 0.5; s.xz += a.rg * (4.0 * side.y * much); look += a.ba * (side.y * much); }
    UNITY_BRANCH if (side.z > 0.02) { a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_PalWeaves, sampler_PalWeaves, p.xy, kind, px.xy, py.xy) - 0.5; s.xy += a.rg * (4.0 * side.z * much); look += a.ba * (side.z * much); }
}
/// p, pn: the place and the direction on the body as it was made. m: the direction with the relief.
half3 Fabric(half3 c, half3 t, float3 w, half3 n, float2 uv, float3 p, float3 pn, half3 to, half sunny, half3 body, out half3 m)
{
    float3 dx = ddx(w), dy = ddy(w), px = ddx(p), py = ddy(p); float2 ux = ddx(uv) * _FabricTex_TexelSize.zw, uy = ddy(uv) * _FabricTex_TexelSize.zw; float3 eye = normalize(_WorldSpaceCameraPos - w), ax = cross(dy, n), ay = cross(n, dx); float det = dot(dx, ax), whole = max(abs(det), 1e-10); pn = normalize(pn);
    half4 k = _Attire.y > 0.5 ? SAMPLE_TEXTURE2D(_AttireTex, sampler_AttireTex, uv) : half4(0, 0, 0, 0), f = SAMPLE_TEXTURE2D(_FabricTex, sampler_AttireTex, uv); /* a picture that is no cloth, like a jade by itself, has no relief and no shine of its own: nothing is hidden in a fold there */ bool bare = _Fabric.x < 0.5; if (bare) f = half4(0.5, 0.5, 1.0, 0.5); half jewel = saturate(2.0 * min(k.r, k.a)), metal = saturate(k.r - jewel), skin = saturate(k.a - jewel), silk = k.g, hide = k.b, cloth = saturate(1.0 - jewel - metal - skin - silk - hide), power = _Attire.x;
    /* how much a step to the next point of the screen rises: from the painting, whose points are as high as they are wide */ half depth = (cloth * 1.0 + silk * 0.9 + hide * 1.1 + metal * 0.9 + jewel * 1.2 + skin * 0.3) * _Fabric.y * power; float per = sqrt(whole / max(abs(ux.x * uy.y - ux.y * uy.x), 1e-6)); float2 q = (f.rg - 0.5) * (3.0 * depth), rise = per * float2(dot(q, ux), dot(q, uy));
    /* and from the threads, as long as they are wider than a point of the screen */ half3 side = pow(abs(pn) + 1e-3, 5.0); side /= side.x + side.y + side.z; float foot = max(length(px), length(py)); float3 s = 0; half2 look = 0; half woven = saturate(2.0 * (cloth + silk + hide) - 1.0) * _Fabric.z * min(1.0, power); int kind = silk > max(cloth, hide) ? 3 : hide > cloth ? 4 : (int)(_Fabric.x - 0.5);
    float size = Tile[kind] * _FabricMore.x; UNITY_BRANCH if (woven > 0.01 && foot < size * 0.05) Lay(kind, size, p, px, py, side, woven * (1.0 - smoothstep(0.02, 0.05, foot / size)), s, look); /* light comes from above and would show the threads that lie across much more than the upright ones */ s *= float3(1.3, 0.6, 1.3) * (silk > max(cloth, hide) ? 0.6 : 0.7);
    #if !defined(_PAL4_THRIFTY)
    half2 rough = 0; UNITY_BRANCH if (woven > 0.01) Lay(5, Tile[5], p, px, py, side, saturate(2.0 * (cloth + silk + hide) - 1.0) * _FabricMore.y * min(1.0, power) * 0.4, s, rough); look.y += rough.x + rough.y;
    #endif
    rise += float2(dot(s, px), dot(s, py)); float3 lean = (rise.x * ax + rise.y * ay) * ((det < 0.0 ? -1.0 : 1.0) / whole); float far = length(lean); lean *= far > 0.9 ? (0.9 + 0.3 * (1.0 - 0.9 / far)) / far : 1.0; m = normalize(n - lean);
    half nl = dot(n, to), ml = dot(m, to), nv = saturate(dot(m, eye)); half3 h = normalize(to + eye); half nh = saturate(dot(m, h)), shine = lerp(0.7, 1.0, sunny) * power * (bare ? 1.0 : _Fabric.w), sleek = f.a;
    /* the light that falls on the relief, less what the flat cloth has: from the sun, from above, and a little from where one stands */ half relief = (ml - nl) * lerp(0.45, 0.62, sunny) * smoothstep(-0.7, 0.2, nl) + (m.y - n.y) * 0.22 + (dot(m, eye) - dot(n, eye)) * 0.25; relief = clamp(relief, -0.42, 0.42) * lerp(1.0, 0.35, skin);
    half shape = lerp(lerp(0.92, 1.06, smoothstep(-0.7, 0.85, nl)), lerp(0.94, 1.04, smoothstep(-0.6, 0.8, nl)), skin); half3 o = c * lerp(1.0, shape, saturate(power)) * (1.0 + relief) * lerp(1.0, f.b, 0.8 * (1.0 - skin)) * (1.0 + look.x * lerp(0.32, 0.22, silk) + look.y * 0.16) * (1.0 - 0.09 * silk * min(1.0, shine)); o *= 1.0 + half3(0.05, 0.0, -0.03) * (skin * saturate(1.0 - abs(nl) * 2.5));
    half3 ground = o; o = 0; half away = pow(1.0 - nv, 3.0), wear = 0.35 + 1.3 * sleek; half3 tint = t * body, lit = saturate(ml * 1.2 + 0.25); float3 back = reflect(-eye, m);
    /* cloth: loose fibres catch the light at the edge, and the threads have a dull shine */ o += tint * (cloth * shine * (away * (0.42 + 0.5 * look.x) + wear * (0.16 * pow(nh, 7.0) * lit)));
    /* silk: a band of light across the long threads, a soft one around it, and the sky in it; what is embroidered is smoother than the ground */ UNITY_BRANCH if (silk > 0.01)
    {
        float3 up = abs(pn.y) < 0.92 ? float3(0, 1, 0) : float3(1, 0, 0); up -= pn * dot(up, pn); float a = dot(px, px), b = dot(px, py), d = dot(py, py), e = dot(px, up), g = dot(py, up), z = a * d - b * b; float3 along = abs(z) > 1e-16 ? (dx * (e * d - g * b) + dy * (g * a - e * b)) / z : float3(0, 1, 0); along = normalize(along - m * dot(along, m) + 1e-5); float3 across = cross(m, along);
        float l = dot(h, along) / 0.24, r = dot(h, across) / 0.7; half band = exp(-(l * l + r * r) / max(nh * nh, 0.05)), wide = pow(nh, 7.0); half3 sees = Room(back, 0.62 - 0.22 * sleek);
        o += silk * shine * wear * ((tint * 0.75 + 0.10 * body) * (lit * (0.50 * band + 0.30 * wide)) + (tint * 0.85 + 0.09 * body) * sees * (0.32 + 1.0 * away));
    }
    /* leather: a broad dull shine, stronger where it is worn smooth */ UNITY_BRANCH if (hide > 0.01) o += hide * shine * wear * ((tint * 0.5 + 0.10 * body) * (lit * 0.55 * pow(nh, 20.0)) + (tint * 0.4 + 0.22 * body) * Room(back, 0.55) * (0.16 + 0.7 * away));
    o = ground + o * saturate(1.06 - ground); ground = o;
    /* metal has no colour of its own besides what it reflects */ UNITY_BRANCH if (metal > 0.01) { half worth = saturate(dot(t, Weigh) * 2.2 + 0.15); half3 pure = t / max(max(t.r, max(t.g, t.b)), 0.08), bright = (pure * Room(back, 0.30) * (1.5 * worth) + pure * (pow(nh, 80.0) * 1.2 * worth * lit)) * body; o = lerp(o, o * 0.80 + bright * (0.50 * saturate(0.25 + 1.3 * dot(t, Weigh))) * saturate(1.3 - o), metal * min(1.0, power)); } ground = o; o = 0;
    /* jade and jewels: light gathers inside, on the side that lies away from it, below a smooth skin */ UNITY_BRANCH if (jewel > 0.01) { half inner = pow(saturate(dot(eye, -normalize(to + m * 0.5)) * 0.5 + 0.5), 2.0), wide = pow(nh, 22.0); o += (tint * (0.42 * inner + 0.30 * wide) + body * (0.95 * pow(nh, 160.0) + 0.10 * wide) + Room(back, 0.12) * body * (0.05 + 0.50 * away)) * (jewel * shine); }
    o += half3(0.10, 0.085, 0.075) * body * (skin * power * lit * pow(nh, 14.0) * 0.5) + tint * half3(1.0, 0.72, 0.62) * (skin * away * 0.16 * power);
    return ground + o * saturate(1.06 - ground);
}
#endif
