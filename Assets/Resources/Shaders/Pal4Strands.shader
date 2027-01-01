// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Draws hair and fur as thin ribbons that face the camera, and the skull below the hair. Nothing of the painted sheets of the original is drawn: they only tell where the hair lies and which colour it has.
// Every strand that is moved (Pal4Strands.compute) is drawn as several around it. The corners come without a place; their number alone says to which strand they belong.
// The light runs along the strands in clear bands (after Kajiya and Kay, Marschner, and Scheuermann), and less of it comes to those that lie below others (StrandShape.cs).
Shader "Pal4/Strands"
{
    Properties
    {
        _Away ("Lost in the distance", Range(0, 1)) = 0
        _Veil ("How much of the body can be seen", Range(0, 1)) = 1
        _Wide ("Width of a strand", Float) = 0.034
        _Gloss ("Highlight", Float) = 1
        _Soft ("How many samples the picture has for each point", Float) = 1
        _ZWrite ("ZWrite", Float) = 1
        _MainTex ("Not used", 2D) = "white" {}
        _Brow ("Where the face of one of the party looks", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest" }
        HLSLINCLUDE
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #define POINTS 16
            #define SKULL 684u
            uint _FrameCount; static float Few = 1.0; /* which part of the thin strands is drawn, for passes that do not need them all */
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _Root; float _Away; float _Veil; float _Wide; float _Gloss; float _ZWrite; float _Soft; float _Share; float _Unit; float _HairN; float _FurN; float _Guides; float _Each; float _Furs; float _Knots; float _Skull; float _FurEach; float _FurKnots; float _FurFrom; float4 _Brow;
            CBUFFER_END
            StructuredBuffer<float4> _Now, _Past, _Kind; StructuredBuffer<uint> _Tone;
            float3 Unpack(float f) { uint u = asuint(f) - 0x01000000u; float2 e = float2(u >> 15 & 32767u, u & 32767u) / 32767.0 * 2.0 - 1.0; float3 n = float3(e, 1.0 - abs(e.x) - abs(e.y)); if (n.z < 0.0) n.xy = (1.0 - abs(n.yx)) * float2(n.x >= 0.0 ? 1.0 : -1.0, n.y >= 0.0 ? 1.0 : -1.0); return normalize(n); }
            float3 Side(float f) { uint u = asuint(f) - 0x01000000u; return (float3(u & 1023u, u >> 10 & 1023u, u >> 20 & 1023u) / 1023.0 - 0.5) * 3.0; }
            float4 Ink(uint c) { return float4(c & 255u, c >> 8 & 255u, c >> 16 & 255u, c >> 24) / 255.0; }
            float4 Luck(uint n) { uint4 x = n * 1664525u + uint4(1013904223u, 374761393u, 668265263u, 2147483647u); x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; x ^= x >> 16; return float4(x >> 8) / 16777216.0; }
            float3 Bow(float3 a, float3 b, float3 c, float3 d, float f) { return 0.5 * (2.0 * b + f * (c - a + f * (2.0 * a - 5.0 * b + 4.0 * c - d + f * (3.0 * (b - c) + d - a)))); }
            float3 Run(float3 a, float3 b, float3 c, float3 d, float f) { return 0.5 * (c - a + f * (2.0 * (2.0 * a - 5.0 * b + 4.0 * c - d) + f * 3.0 * (3.0 * (b - c) + d - a))); }
            struct Hair { float3 w, was, mid, along, n, way; float4 tone, luck; float t, side, kind /* 0 hair, 1 fur, 2 skull */, lock_, cover, clear_ /* how well one strand can be told from the next */, loose /* hangs away from the head */; bool gone; };
            Hair Find(uint id)
            {
                Hair o = (Hair)0; o.cover = 1.0; uint first = ((uint)_Guides + (uint)_Furs) * POINTS;
                if (id < SKULL) { o.kind = 2.0; o.gone = _Skull < 0.5; if (o.gone) return o; float4 q = _Now[first + id]; o.w = o.mid = q.xyz; o.was = _Past[first + id].xyz; o.n = Unpack(q.w); o.along = float3(0, 1, 0); o.tone = float4(_Root.rgb, 1); return o; }
                bool fur = id >= (uint)_FurFrom; id -= fur ? (uint)_FurFrom : SKULL; float knots = fur ? _FurKnots : _Knots; uint two = (uint)knots * 2u, slot = id / two, r = id - slot * two, guides = (uint)_Guides, furs = (uint)_Furs; o.side = float(r & 1u) * 2.0 - 1.0; float t = o.t = float(r >> 1) / (knots - 1.0), rank; uint g; o.gone = slot >= (uint)(fur ? _FurN : _HairN); if (o.gone) return o; /* the first one on each guide is the core of its lock: broad, dark and dense, a little below the others and moved like them. Without it the thin ones would be all there is at the outline, and what lies behind would shine through */ bool core = slot < (fur ? furs : guides);
                if (fur) { g = guides + slot % furs; rank = (slot + 0.5) / (_Furs * _FurEach); } else { g = slot % guides; rank = (slot + 0.5) / (_Guides * _Each); }
                /* far away fewer strands are drawn, each as much wider; none is thinner than what the picture can show */ o.gone = rank > _Share * Few && !core; if (o.gone) return o; float4 kind = _Kind[g], h = o.luck = Luck(slot * 7u + 3u); o.kind = fur ? 1.0 : 0.0; o.lock_ = frac(kind.z); o.loose = !fur && kind.z >= 1.0 ? 1.0 : 0.0; bool rooted = kind.x >= 4096.0; float whole = kind.w;
                /* a good part of the hairs of a pelt are its short and thick wool, the others lie above it */ bool wool = fur && !core && h.w < 0.42; float s = t * (core ? 1.0 : wool ? 0.16 : fur ? lerp(0.70, 1.0, h.z) : lerp(0.8, 1.0, h.w)), x = min(s * (POINTS - 1.0), POINTS - 1.001); uint i = (uint)x, b = g * POINTS, i0 = b + (i == 0u ? 0u : i - 1u), i1 = b + i, i2 = i1 + 1u, i3 = b + min(i + 2u, POINTS - 1u); float f_ = x - i;
                float4 a0 = _Now[i0], a1 = _Now[i1], a2 = _Now[i2], a3 = _Now[i3], p1 = _Past[i1], p2 = _Past[i2]; float3 p = Bow(a0.xyz, a1.xyz, a2.xyz, a3.xyz, f_), old = Bow(_Past[i0].xyz, p1.xyz, p2.xyz, _Past[i3].xyz, f_); o.along = normalize(Run(a0.xyz, a1.xyz, a2.xyz, a3.xyz, f_) + float3(0, -1e-5, 0)); o.n = normalize(lerp(Unpack(a1.w), Unpack(a2.w), f_)); o.way = lerp(Side(p1.w), Side(p2.w), f_); o.tone = lerp(Ink(_Tone[i1]), Ink(_Tone[i2]), f_); float wide = frac(kind.x) * 8.0, shape = 1.0, broad = 0.0;
                float3 up = normalize(o.n - o.along * dot(o.n, o.along) + 1e-5), across = cross(o.along, up);
                if (core)
                {
                    shape = fur ? lerp(0.5, 1.0, smoothstep(0.0, 0.2, t)) * (1.0 - 0.94 * smoothstep(0.30, 1.0, t)) : lerp(rooted ? 0.30 : 0.10, 1.0, smoothstep(0.0, 0.16, t)) * (1.0 - 0.92 * smoothstep(0.55, 1.0, t));
                    broad = (fur ? 0.62 : 0.34) * wide * shape * _Unit; float3 off = up * (-0.5 * broad - 0.03 * _Unit); p += off; old += off; o.tone.rgb *= fur ? 0.82 : 0.74; o.tone.a *= 0.8;
                }
                else if (fur)
                {
                    float a = h.x * 2.0 - 1.0, b_ = h.y * 2.0 - 1.0; float3 off;
                    if (wool)
                    {
                        /* it stands off the hide in no order and lies down towards its tips: where the fur opens it is seen, and not the hide */ float turn = h.w * 14.96 + h.x * 9.0; off = across * (a * 0.44 + cos(turn) * 0.50 * t) + o.along * (b_ * 0.40 + (sin(turn) * 0.42 + 0.14) * t) + (across * sin(turn * 3.0 + t * 7.0) + o.along * cos(turn * 5.0 + t * 6.0)) * (0.05 * t) + up * (t * (1.0 - 0.45 * t) * (0.34 + 0.40 * h.z));
                        shape = 1.35 * (1.0 - 0.6 * t * t); o.along = normalize(o.along * 0.5 + across * cos(turn) + up * (0.6 - 0.6 * t));
                    }
                    else
                    {
                        /* spread over the hide at the roots, in small tufts at the tips; each one wavers a little, and some stand off */ float run = s * 3.4 + h.w * 25.0; off = (across * a * 0.46 + o.along * b_ * 0.38) * (1.0 - 0.58 * s) + up * ((h.z - 0.35) * 0.34 * s) + (across * sin(run) + up * (0.7 * sin(run * 1.7 + 2.0))) * (0.075 * s); if (h.y > 0.90) off += (up * (0.25 + 0.5 * h.x) + across * (a * 0.6)) * (s * s);
                        shape = (1.0 - 0.93 * t * t) * lerp(0.55, 1.0, smoothstep(0.0, 0.25, t));
                    }
                    /* pale and dark hairs among the others; the roots are dull, the tips have the sun in them */ float dye = frac(h.x * 17.3 + h.y * 5.1), lum = dot(o.tone.rgb, float3(0.3, 0.6, 0.1)); o.tone.rgb = wool ? lerp(o.tone.rgb, lum * float3(1.40, 0.97, 0.70), 0.25) * (0.92 + 0.12 * t) : lerp(o.tone.rgb, lum * float3(1.35, 0.97, 0.72), 0.22 * (1.0 - t)) * lerp(0.84, 1.16, t) * (dye < 0.12 ? 0.72 : dye > 0.88 ? 1.22 : 1.0);
                    off *= _Unit; p += off; old += off;
                }
                else
                {
                    /* those around it: spread at the roots, near to each other at the tips, a few go their own way */ float a = h.x * 2.0 - 1.0, out_ = smoothstep(0.0, 0.14, s), run = s * whole / _Unit;
                    float3 off = across * (a * 0.13 * (1.0 - 0.6 * smoothstep(0.1, 0.95, s))) + up * (lerp(-0.12, 0.08, h.y) * out_ * (1.0 - 0.55 * s)); off += (across * sin(run * 0.55 + h.z * 6.283) + up * (0.6 * sin(run * 0.8 + h.w * 6.283))) * (0.03 * out_);
                    if (h.z > 0.965) { float free = min(whole / _Unit * 0.06, 0.8) * s * s; off += (up * (0.25 + 0.75 * h.y) + across * a) * free; } off *= _Unit; p += off; old += off; o.tone.a = saturate(o.tone.a + (h.y - 0.55) * 0.16);
                    shape = (1.0 - 0.8 * smoothstep(0.6, 1.0, t)) * (rooted ? 1.0 : lerp(0.45, 1.0, smoothstep(0.0, 0.12, t))) * (0.8 + 0.4 * h.w);
                }
                float3 eye = p - _WorldSpaceCameraPos; float point_ = 2.0 * length(eye) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), own = core ? broad : _Wide * wide * shape / max(_Share, 0.05) * smoothstep(_Share, _Share * 0.8, rank), least = 0.9 * point_; o.clear_ = 0.3 + 0.7 * saturate(_Wide * wide / least); o.cover = saturate(own / least) * (1.0 - 0.4 * smoothstep(0.8, 1.0, t)); if (!rooted) o.cover *= smoothstep(-0.02, 0.05, t);
                float3 side = normalize(cross(o.along, eye) + 1e-6) * (o.side * 0.5 * max(own, least)); o.mid = p; o.w = p + side; o.was = old + side; return o;
            }
            /// One of the party (_Brow: where the face looks, and whether it is one): a lock that lies on the forehead is drawn a little nearer than it is, or the rounder skin would swallow parts of it.
            float4 Near(Hair h) { float4 p = TransformWorldToHClip(h.w); if (h.kind < 0.5 && _Brow.w > 0.5) { float3 e = _WorldSpaceCameraPos - h.w; float far = length(e), most = 0.5 * _Unit * smoothstep(0.1, 0.5, dot(h.n, _Brow.xyz)); /* not at the sides, where the ears look out */ float4 q = TransformWorldToHClip(h.w + e * (min(most, far * 0.2) / far)); p.z = q.z / q.w * p.w; } return p; }
            float Noise(float2 at) { return frac(52.9829189 * frac(dot(at, float2(0.06711056, 0.00583715)))); }
            /// A strand that is thinner than a point of the picture covers some of its samples, each strand others; where there is only one sample it covers some of the points.
            uint Samples(float cover, float luck, float2 at)
            {
                uint n = (uint)_Soft; if (n < 2u) { clip(cover - 0.001 - 0.96 * Noise(at + 5.588238 * (_FrameCount & 63) + luck * 91.7)); return 0xffffffffu; } if (cover > 0.98) return 0xffffffffu;
                float q = Noise(at + luck * 91.7); uint k = (uint)(cover * n + q), turn = (uint)(frac(q * 37.31 + luck * 11.3) * n); clip((int)k - 1); uint m = (1u << k) - 1u; return (m << turn | m >> (n - turn)) & ((1u << n) - 1u);
            }
            void Thin(float keep, float2 at) { uint2 c = uint2(at) & 3; const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; clip(keep - (m[c.y * 4 + c.x] + 0.5) / 16.0); }
            /// For the depth of the picture, which has one sample for each point: always the same points, or it would flicker.
            struct Deep { float4 p : SV_POSITION; half3 n : TEXCOORD0; half cover : TEXCOORD1; };
            Deep deep(uint id : SV_VertexID) { Deep o; Few = 0.35; Hair h = Find(id); o.p = h.gone ? float4(0, 0, -2, 1) : Near(h); o.n = h.n; o.cover = h.cover; return o; }
            void Solid(Deep i) { float keep = (1.0 - _Away) * _Veil; if (keep < 1.0) Thin(keep, i.p.xy); clip(i.cover - 0.3); }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Pal4Fog.hlsl"
            float4 _SunShade; float4 _FireReach; float4 _HeroKey, _HeroRim; // the light of the party (Pal4Hero.hlsl)
            struct V { float4 p : SV_POSITION; half4 c : TEXCOORD0; float3 w : TEXCOORD1; half4 t : TEXCOORD2; half4 n : TEXCOORD3; half4 k : TEXCOORD4; half3 way : TEXCOORD5; half2 root : TEXCOORD6; };
            V vert(uint id : SV_VertexID)
            {
                V o; Hair h = Find(id); o.w = h.w; o.p = h.gone ? float4(0, 0, -2, 1) : Near(h); o.c = h.tone; if (h.kind < 1.5) o.c.rgb *= 0.86 + 0.18 * lerp(0.5, h.luck.x, h.clear_) + 0.10 * h.lock_; o.t = half4(h.along, lerp(0.5, h.luck.z, h.clear_)); o.n = half4(h.n, h.side); o.k = half4(lerp(0.5, h.luck.y, h.clear_) * 0.45 + h.lock_ * 0.55, h.kind, h.cover, h.luck.z); o.way = h.way; /* roots turn out of the skin: no shine there */ o.root = half2(h.kind > 0.5 ? 1.0 : smoothstep(0.02, 0.2, h.t), 1.0 - 0.9 * h.loose); return o;
            }
            /// How much of the light from one side gets here.
            half Open(V i, half3 to) { return saturate(i.c.a + dot(i.way, to)); }
            half4 frag(V i, out uint seen : SV_Coverage) : SV_Target
            {
                float keep = (1.0 - _Away) * _Veil; if (keep < 1.0) Thin(keep, i.p.xy);
                float3 eye = normalize(_WorldSpaceCameraPos - i.w), n = normalize(i.n.xyz), t = normalize(i.t.xyz); bool sun = _SunShade.w > 0.5; float3 to = sun ? _MainLightPosition.xyz : normalize(float3(0.45, 0.8, -0.35)); uint u = unity_RendererUserValue, who = u >> 24 & 127u; bool hero = who >= 64u && who < 72u && dot(_HeroKey.xyz, _HeroKey.xyz) > 0.5; if (hero) to = _HeroKey.xyz; half3 lit = u >> 24 == 0 ? 1.0 : half3(u & 255u, u >> 8 & 255u, u >> 16 & 255u) / 255.0; half fur = i.k.y;
                float left = FogLeft(-TransformWorldToView(i.w).z); if (fur > 1.5) { seen = 0xffffffffu; return half4(FogOver(i.c.rgb * lit * (0.8 + 0.2 * saturate(dot(n, to))), left), 1.0); } seen = Samples(i.k.z, i.k.w, i.p.xy);
                /* a strand is round: its sides look away from the camera */ float3 side = normalize(cross(t, eye)), m = normalize(n + side * (i.n.w * 0.35)); half nl = dot(m, to), tl = dot(t, to), thread = sqrt(saturate(1.0 - tl * tl)), all = saturate(i.c.a * 1.9), key = lerp(Open(i, to), saturate(nl * 0.55 + 0.45), 0.35 + 0.15 * fur), bright = dot(i.c.rgb, half3(0.3, 0.6, 0.1));
                half3 c = i.c.rgb * lerp(0.12 + 0.46 * all + 0.62 * key * (0.35 + 0.65 * thread), 0.50 + 0.62 * all + 0.56 * key * (0.5 + 0.5 * thread), fur);
                /* two bands: a clear one from the surface, moved towards the roots, and a wide one that has gone through the strand and has its colour. They break up from strand to strand and from lock to lock */
                half3 tint = i.c.rgb / max(max(i.c.r, max(i.c.g, i.c.b)), 0.04); /* dark hair shines nearly white */ tint = lerp(dot(tint, half3(0.3, 0.6, 0.1)), tint, lerp(0.6, 1.0, fur)); float shift = (i.k.x - 0.5) * 0.16; half spark = 0.55 + 0.9 * i.t.w, power = _Gloss * (1.0 - 0.6 * fur); float3 h = normalize(to + eye); float t1 = dot(normalize(t + n * (shift - 0.10)), h), t2 = dot(normalize(t + n * (0.14 + shift)), h);
                half s1 = pow(saturate(1.0 - t1 * t1), 60.0), s2 = pow(saturate(1.0 - t2 * t2), 13.0), see = key * saturate(nl * 1.3 + 0.45) * (sun ? 1.0 : 0.85); half3 shine = (lerp(1.0, tint, 0.35) * (0.22 * s1 * spark) + tint * (0.15 * s2 * (0.85 + 0.3 * i.k.x))) * see;
                /* the ring that lies around every head of hair, wherever it is seen from */ float3 over = normalize(eye + float3(0, 0.9, 0)), h2 = normalize(over + eye); float t3 = dot(normalize(t + n * (shift * 0.8)), h2); half round_ = saturate(1.0 - t3 * t3); shine += (lerp(1.0, tint, 0.45) * (0.30 * pow(round_, 42.0) * spark) + tint * (0.13 * pow(round_, 7.0) * (0.75 + 0.5 * i.k.x))) * (all * i.root.y * saturate(dot(n, over) * 1.2 + 0.1));
                c += shine * (i.root.x * power * (0.55 + 1.3 * saturate(bright * 1.6)));
                /* light from behind shines through the edge of the hair */ half rim = pow(saturate(1.0 - abs(dot(n, eye))), 3.0) * saturate(dot(-eye, to) * 0.6 + 0.4); c += tint * (rim * key * lerp(0.08 * power, 0.10, fur)); if (hero) { half edge = pow(saturate(1.0 - abs(dot(n, eye))), 2.5); c += (i.c.rgb * 0.8 + 0.05) * (edge * saturate(dot(n, _HeroRim.xyz) * 0.8 + 0.3) * all * _HeroRim.w * 0.85); } c *= lit;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount(); float most = max(1.0, _FireReach.x); for (uint q = 0; q < count; q++) { int idx = GetPerObjectLightIndex(q); float3 l = _AdditionalLightsPosition[idx].xyz - i.w; float d = length(l); if (d >= most) continue; float reach = 1.0 - d / most; reach *= reach; l /= max(d, 0.01); Light f = GetAdditionalPerObjectLight(idx, i.w); float a = dot(t, normalize(l + eye)); half in_ = lerp(Open(i, l), saturate(dot(n, l) * 0.7 + 0.3), 0.4); c += f.color * reach * in_ * (i.c.rgb * 0.62 + lerp(1.0, tint, 0.5) * (0.20 * pow(saturate(1.0 - a * a), 36.0) * spark)); }
                #endif
                return half4(FogOver(c, left), 1.0);
            }
            ENDHLSL
        }
        /* With ambient occlusion the depth of the picture is drawn beforehand, by these two. Mist, the lens, the glare and the upscalers read it: hair that is missing there is treated like what lies far behind it, and looks as if one could see through */
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            float4 frag(Deep i) : SV_Target { Solid(i); return i.p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex deep
            #pragma fragment frag
            half4 frag(Deep i) : SV_Target { Solid(i); return half4(normalize(i.n), 0.0); }
            ENDHLSL
        }
        // What the strands of the party throw on its face and shoulders (HeroLamp.cs).
        Pass
        {
            Name "HeroShadow"
            Tags { "LightMode" = "Pal4HeroShadow" }
            ColorMask 0
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex cast
            #pragma fragment frag
            float4x4 _HeroCast;
            Deep cast(uint id : SV_VertexID) { Deep o; Few = 0.3; Hair h = Find(id); o.p = h.gone ? float4(0, 0, -2, 1) : mul(_HeroCast, float4(h.w, 1.0)); o.n = h.n; o.cover = h.cover; return o; }
            half4 frag(Deep i) : SV_Target { clip(i.cover - 0.25); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex move
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct G { float4 p : SV_POSITION; float4 now : TEXCOORD0; float4 was : TEXCOORD1; };
            G move(uint id : SV_VertexID) { G o; Hair h = Find(id); o.p = h.gone ? float4(0, 0, -2, 1) : Near(h); o.now = mul(_NonJitteredViewProjMatrix, float4(h.w, 1)); o.was = mul(_PrevViewProjMatrix, float4(h.was, 1)); return o; }
            float4 frag(G i) : SV_Target { float keep = (1.0 - _Away) * _Veil; if (keep < 1.0) Thin(keep, i.p.xy); return float4(CalcNdcMotionVectorFromCsPositions(i.now, i.was), 0, 0); }
            ENDHLSL
        }
    }
}
