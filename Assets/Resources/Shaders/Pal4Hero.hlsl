// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The party in a light of its own (HeroLamp.cs), worked out as light really adds up and only then turned into the colours of the picture. Skin lets the light in: it goes a little way around every curve, and the edge of a shadow is red. Eyes are round and wet, whatever is painted on the flat face. Cloth keeps its relief and its threads (Pal4Fabric.hlsl).
#ifndef PAL4_HERO
#define PAL4_HERO
float4 _HeroKey, _HeroFill, _HeroRim; // where the main light, the weak one and the one from behind come from; w: how strong
float4 _HeroShadow; // xy: one point of the picture of the shadows, z: how deep it is, w: there is one
float4x4 _HeroVP[5]; TEXTURE2D(_HeroShadowTex); TEXTURE2D(_LidTex);
half3 Lin(half3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
half3 Gam(half3 c) { return max(1.055 * pow(max(c, 1e-5), 0.416666667) - 0.055, 0.0); }
/// The same for a light that is multiplied with a colour.
half3 Dim(half3 l) { return pow(max(l, 1e-4), 1.0 / 2.2); }
float2 Spun(int i, float n, float turn) { float r = sqrt((i + 0.5) / n), a = i * 2.3999632 + turn; float s, c; sincos(a, s, c); return float2(c, s) * r; }
/// How much of the main light gets here. Close to what throws the shadow its edge is sharp, further away soft.
half Reach(float3 w, float3 n, float2 at)
{
    uint u = unity_RendererUserValue >> 24 & 127u, s = u & 63u; if (_HeroShadow.w < 0.5 || u < 64u || s == 0u || s > 5u) return 1.0;
    float4x4 m = _HeroVP[s - 1u]; float wide = length(m[0].xyz); /* the share of the picture that one step of the world takes */ float2 per = float2(wide, length(m[1].xyz)); float slope = saturate(1.0 - dot(n, _HeroKey.xyz)); float3 q = mul(m, float4(w + n * (0.16 + 0.34 * slope) + _HeroKey.xyz * 0.12, 1.0)).xyz; if (q.x <= 0.0 || q.y <= 0.0 || q.x >= 1.0 || q.y >= 1.0) return 1.0;
    float turn = 6.2831853 * frac(52.9829189 * frac(dot(at, float2(0.06711056, 0.00583715)))), sum = 0.0, many = 0.0; [loop] for (int i = 0; i < 8; i++) { float d = SAMPLE_TEXTURE2D_LOD(_HeroShadowTex, sampler_PointClamp, q.xy + Spun(i, 8.0, turn) * per * 1.5, 0).r;
        #if UNITY_REVERSED_Z
        float over = d - q.z;
        #else
        float over = q.z - d;
        #endif
        if (over > 0.0005) { sum += over; many += 1.0; } }
    if (many < 0.5) return 1.0; /* hair on a face throws a soft one */ float soft = clamp(sum / many * _HeroShadow.z * 0.11, _Hero.z > 0.5 ? 0.45 : 0.16, _Hero.z > 0.5 ? 1.7 : 1.25); half lit = 0.0; [loop] for (int k = 0; k < 18; k++) lit += SAMPLE_TEXTURE2D_SHADOW(_HeroShadowTex, sampler_LinearClampCompare, float3(q.xy + Spun(k, 18.0, turn) * per * soft, q.z)); return lit / 18.0;
}
struct Lamp { half3 key, sky, ground, fill, rim; half shade; };
/// The colours of the lights: those of the place, and in its shade less of the main one and more of the sky.
Lamp Lamps(half3 body)
{
    Lamp o; bool sun = _SunShade.w > 0.5; half bright = dot(body, half3(0.3, 0.6, 0.1)); o.shade = sun ? saturate((1.0 - bright) * 2.6) : 0.0; o.key = (sun ? half3(1.0, 0.975, 0.93) : half3(1.0, 0.97, 0.93)) * (0.92 * _HeroKey.w * (1.0 - 0.40 * o.shade)); o.sky = (sun ? half3(0.51, 0.53, 0.56) : half3(0.51, 0.515, 0.525)) * (1.0 + 0.25 * o.shade); o.ground = sun ? half3(0.43, 0.41, 0.375) : half3(0.41, 0.39, 0.365); o.fill = half3(0.235, 0.24, 0.25) * _HeroFill.w; o.rim = (sun ? half3(1.0, 0.95, 0.86) : half3(0.86, 0.90, 1.0)) * (_HeroRim.w * (1.0 - 0.35 * o.shade)); return o;
}
half3 Skies(Lamp o, half3 n) { half f = saturate(dot(n, _HeroFill.xyz) * 0.5 + 0.5); return lerp(o.ground, o.sky, n.y * 0.5 + 0.5) + o.fill * (f * f); }
/// A smooth skin over something: how it shines under one light. a: how rough.
half Shine(half3 n, half3 eye, half3 to, half a, half least) { half3 h = normalize(eye + to); half nh = saturate(dot(n, h)), nl = saturate(dot(n, to)), nv = saturate(dot(n, eye)) + 0.05, vh = saturate(dot(eye, h)), a2 = a * a; a2 *= a2; half d = nh * nh * (a2 - 1.0) + 1.0; half k = a * a * 0.5; return min(a2 / (3.1416 * d * d + 1e-5) * (least + (1.0 - least) * pow(max(1.0 - vh, 0.0), 5.0)) / (4.0 * (nv * (1.0 - k) + k) * (nl * (1.0 - k) + k)) * nl, 6.0); }
/// Bright places run softly into white, as on film.
half3 Film(half3 o, half skin) { half3 x = max(o - 0.80, 0.0); o = min(o, 0.80) + 0.20 * (1.0 - exp(-x / 0.20)); o = lerp(o, o * o * (3.0 - 2.0 * o), 0.04); half l = dot(o, half3(0.3, 0.6, 0.1)); return max(lerp(l, o, lerp(1.04, 0.97, skin)), 0.0); }
/// One of the two eyes: xy: -1 to 1 from corner to corner and from below to above, z: 1 near it. at: where it lies in the picture.
float3 Eye(float2 uv, out float4 at) { float2 q = float2(frac(uv.x), 1.0 - frac(uv.y)); at = q.x < (_EyeA.z + _EyeB.x) * 0.5 ? _EyeA : _EyeB; float2 e = (q - (at.xy + at.zw) * 0.5) / max((at.zw - at.xy) * 0.5, 1e-4); return float3(e.x, -e.y, _EyeA.z > 0.0 && all(abs(e) < float2(2.2, 2.0)) ? 1.0 : 0.0); }
/// The upper lid comes down (_Gaze.z). The skin between brow and eye unrolls and its lashes ride on its edge, from the arc of the open eye to the line of the closed one, so there is only ever one row of them. _LidTex: the face with its eyes shut; its brow lies elsewhere and is kept out, the brow of the face that is shown stays. x: towards the nose, y: up, high: half an eye in the picture, down: how much of the eye is covered here.
half3 Lids(half3 t, float2 uv, float2 dx, float2 dy, float x, float y, float high, out half down)
{
    float z = _Gaze.z, s = clamp(x, -1.3, 1.0), arc = 0.95 - 1.125 * s * s - 0.65 * s * s * s, shut = -0.62 + 0.22 * s * s - 0.1 * s, edge = lerp(arc, shut, z), top = lerp(1.5, 0.75, smoothstep(0.2, 1.35, x)); down = 0.0;
    float here = (1.0 - smoothstep(1.75, 2.1, -x)) * (1.0 - smoothstep(1.08, 1.35, x)) * (1.0 - smoothstep(1.5, 1.8, -y)) * (1.0 - smoothstep(top - 0.25, top, y)) * smoothstep(0.0, 0.12, z); if (here <= 0.0) return t;
    #define LID(q) SAMPLE_TEXTURE2D_GRAD(_LidTex, sampler_MainTex, uv + float2(0.0, ((q) - y) * high), dx, dy).rgb
    float above = smoothstep(edge - 0.06, edge + 0.06, y), up = top - (top - y) * (top - shut) / max(top - edge, 0.05); half3 skin = LID(up); /* a brow or old lashes are darker than skin */ skin = lerp(skin, max(max(skin, t), LID(0.2 + 0.33 * up) * 0.93), smoothstep(0.7, 0.95, up));
    half3 lash = LID(shut + (y - edge) / lerp(0.5, 1.0, z)), plain = LID(-1.75); float low = smoothstep(0.6, 1.0, z); half3 below = lerp(t * min(lash / max(plain, 0.02), 1.0), lash, low); down = here * max(above, low); return lerp(t, lerp(below, skin, above), here);
    #undef LID
}
/// The picture of the face with the eyes turned and the lids lowered. open: how much of the wet eye is seen here.
half3 Look(half3 t, float2 uv, float2 dx, float2 dy, float3 e, float4 at, float2 deep, out half open)
{
    float round = sqrt(saturate(1.0 - e.x * e.x)) * 0.94; open = saturate((round - abs(e.y - 0.02)) * 7.0) * _Gaze.w; float2 size = (at.zw - at.xy) * 0.5; float middle = (1.0 - smoothstep(0.42, 1.0, abs(e.x))) * (1.0 - smoothstep(0.5, 1.2, abs(e.y)));
    if (_Gaze.w > 0.5) { float2 by = (float2(-_Gaze.x * 0.24, _Gaze.y * 0.20) - deep * 0.035) * middle; t = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv - by * size, dx, dy).rgb; }
    if (_Gaze.z > 0.002) { half down; t = Lids(t, uv, dx, dy, at.x < _EyeB.x ? e.x : -e.x, e.y, size.y, down); open *= 1.0 - down; } return t;
}
/// t: the picture, body: the colour that the place gives. m: the direction with the relief.
half3 Hero(half3 t, float3 w, half3 n, float2 uv, float3 rest, float3 facing, half3 body, float2 at, out half3 m)
{
    float3 eye = normalize(_WorldSpaceCameraPos - w), key = _HeroKey.xyz; half4 k = _Attire.y > 0.5 ? SAMPLE_TEXTURE2D(_AttireTex, sampler_AttireTex, uv) : half4(0, 0, 0, 0); half skin = _Hero.z > 0.5 ? 1.0 : saturate(k.a - saturate(2.0 * min(k.r, k.a))), r = Reach(w, n, at), nl = dot(n, key), away = 1.0 - saturate(dot(n, eye)); Lamp o = Lamps(body); m = n; half3 cloth = 0, flesh = 0;
    float3 wx = ddx(w), wy = ddy(w); float2 ux = ddx(uv), uy = ddy(uv); half4 f = SAMPLE_TEXTURE2D(_FabricTex, sampler_AttireTex, uv); half rim = saturate(dot(n, _HeroRim.xyz) * 0.8 + 0.2);
    if (_Hero.z < 0.5)
    {
        half lit = saturate(nl * 0.84 + 0.16) * lerp(0.12, 1.0, r); /* jade lets light through: it is never dark, whichever side is seen, not even below a chin */ lit = max(lit, 0.62 * saturate(2.0 * min(k.r, k.a))); half3 c = t * body * Dim(o.key * lit + Skies(o, n) * 1.16); cloth = Fabric(c, t, w, n, uv, rest, facing, key, lerp(0.35, 1.0, r), body * lerp(0.45, 1.0, r), m); half edge = 1.0 - saturate(dot(m, eye)); cloth += (t * 0.65 + 0.06) * o.rim * body * (0.85 * edge * edge * sqrt(edge + 1e-4) * rim);
    }
    if (skin > 0.004)
    {
        /* the picture runs along u and v over the body */ float det = ux.x * uy.y - ux.y * uy.x; float3 u = 0, v = 0; if (abs(det) > 1e-14) { u = (wx * uy.y - wy * ux.y) / det; v = (wy * ux.x - wx * uy.x) / det; } u -= n * dot(n, u); v -= n * dot(n, v); float lu = max(length(u), 1e-5), lv = max(length(v), 1e-5); u /= lu; v /= lv;
        half oil = _Hero.y > 0.5 ? (_Hero.z > 0.5 ? f.a : 0.30) : 0.35, open = 0.0, shadow = 1.0; half2 pore = (f.rg - 0.5) * 3.0 * (_Hero.y > 0.5 ? 1.0 : 0.0) * (_Hero.z > 0.5 ? 1.0 : 0.35); half3 fine = normalize(n - (u * pore.x + v * pore.y) * 0.30), broad = normalize(n - (u * pore.x + v * pore.y) * 0.10);
        float4 place; float3 e = Eye(uv, place); float iris = 0.0; if (_Hero.z > 0.5 && e.z > 0.5)
        {
            float2 deep = float2(dot(eye, u), dot(eye, v)); t = Look(t, uv, ux, uy, e, place, deep, open); iris = 1.0 - smoothstep(0.40, 0.52, length((e.xy - float2(-_Gaze.x * 0.24, _Gaze.y * 0.20 + 0.06)) * float2(1.0, 0.48)));
            /* the lid shades the ball below it, and the eyes lie a little deeper than the brow */ float top = sqrt(saturate(1.0 - e.x * e.x)) * 0.94 - e.y; shadow = lerp(1.0, lerp(0.52, 1.0, smoothstep(0.0, 0.8, top)), open) * (1.0 - 0.13 * exp(-(e.x * e.x * 0.9 + (e.y - 1.15) * (e.y - 1.15) * 1.6)));
        }
        half3 a = Lin(t); half nd = dot(broad, key), self = lerp(1.0, r, smoothstep(-0.22, 0.22, nl)); /* red light goes further around a curve and into the edge of a shadow than blue */ half3 wide = half3(0.42, 0.28, 0.23), lit = saturate((nd + wide) / (1.0 + wide)); self = lerp(_Hero.z > 0.5 ? 0.30 : 0.12, 1.0, self); lit *= half3(pow(self, 0.72), self, pow(self, 1.10)); half3 falls = (o.key * lit + Skies(o, broad) * half3(1.01, 0.99, 0.975)) * half3(1.11, 1.12, 1.17); half light = dot(lit, 0.3333);
        half3 l = a * lerp(half3(1.03, 0.965, 0.94), 1.0, light) * falls * shadow; /* pieces that are seen from the edge must not sparkle */ half a1 = min(away, 0.86), a2 = a1 * a1, a3 = a2 * a1;
        half gloss = oil * (1.0 - open); l += o.key * r * (gloss * (1.15 * Shine(fine, eye, key, 0.50, 0.028) + 0.42 * Shine(fine, eye, key, 0.33, 0.028))); half f5 = 0.028 + 0.60 * a2 * a3; l += Lin(Room(reflect(-eye, fine), 0.7)) * (f5 * gloss * 0.8 * (0.4 + 0.6 * light)); /* the edge: down that catches the light, and the light from behind */ l += a * falls * (0.16 * a3) + (a * 0.85 + 0.05) * o.rim * (0.95 * a3 * rim);
        /* an ear before the light glows */ float2 q = float2(frac(uv.x), 1.0 - frac(uv.y)); if (_Hero.z > 0.5 && _Ears.z > _Ears.x && all(q >= _Ears.xy) && all(q <= _Ears.zw)) { float2 s = (q - _Ears.xy) / (_Ears.zw - _Ears.xy); half thin = smoothstep(0.0, 0.25, min(min(s.x, 1.0 - s.x), min(s.y, 1.0 - s.y))); l += half3(0.50, 0.10, 0.05) * a.r * (thin * (0.55 * saturate(-nl * 0.8 + 0.15) + 0.35 * saturate(dot(-eye, _HeroRim.xyz)) * _HeroRim.w)); }
        if (open > 0.01)
        {
            /* the ball: round, whatever the face is; the light shines through the clear part onto the far side of the iris */ half3 ball = normalize(n + u * (e.x * 0.62) + v * (e.y * 0.40)); float2 side = float2(dot(key, u), dot(key, v)); l *= 1.0 + open * iris * (0.15 + 0.9 * saturate(dot(e.xy * float2(1.0, 0.48), -side) * 2.0)); half3 back = reflect(-eye, ball); half mirror = 0.03 + 0.35 * pow(max(1.0 - saturate(dot(ball, eye)), 0.0), 4.0);
            half3 h = normalize(eye + key); l += open * lerp(0.5, 1.0, r) * o.key * (0.55 * pow(saturate(dot(ball, h)), 260.0)) + Lin(Room(back, 0.18)) * (open * mirror * 1.6);
            /* a point of light that never leaves the eyes */ float2 c = clamp(side * float2(0.30, 0.42), -0.36, 0.36) + float2(0.0, 0.16); float far = length((e.xy - c) * float2(1.0, 0.48)), one = fwidth(e.x); l += open * iris * o.key * (0.75 * (1.0 - smoothstep(0.045, 0.085 + one, far)) * saturate(1.4 - one * 3.0));
        }
        flesh = Gam(l) * body; m = normalize(lerp(m, fine, skin));
    }
    return Film(lerp(cloth, flesh, skin), skin);
}
#endif
