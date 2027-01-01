// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What comes loose from the water: lumps that fall in front of the sheet with a tail behind them, drops that are thrown up where it lands and where the brook hits rocks, and the mist that hangs in the air.
Shader "Pal4/FluidSpray"
{
    Properties { _Kind ("0 lumps, 1 drops, 2 mist", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-80" }
        Pass
        {
            Name "Spray"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Pal4Fluid.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Kind;
            CBUFFER_END
            TEXTURE2D(_FallPath); SAMPLER(sampler_FallPath); TEXTURE2D(_BrookFoam); SAMPLER(sampler_BrookFoam); TEXTURE2D(_BrookSpeed); SAMPLER(sampler_BrookSpeed); float4 _BrookGrid;
            float4 _FallRow[32]; // rows a second, rows, first column, columns
            float4 _FallMore[32]; // seconds on the way, seconds of them before it falls, seconds until it is white, how far it stands out
            struct A { float4 p : POSITION; float4 k : TEXCOORD0; float4 m : TEXCOORD1; }; // k: corner, size, a number of its own; m: lumps: which fall; drops: where to, how fast up, from the brook; mist: how it moves, how dense
            struct V { float4 p : SV_POSITION; float4 uv : TEXCOORD0; float4 c : TEXCOORD1; }; // uv: corner, own, depth; c: light, how much
            float Dice(float n) { return frac(sin(n * 12.9898 + 4.1414) * 43758.5453); }
            float4 Path(float which, float u, float s) { float t = saturate(s / _FallMore[(int)which].x); return SAMPLE_TEXTURE2D_LOD(_FallPath, sampler_FallPath, float2((u * 15.0 + 0.5) / 16.0, (which * 128.0 + 0.5 + t * 127.0) / 4096.0), 0); }
            V Gone() { V o; o.p = float4(0, 0, -5, 1); o.uv = 0; o.c = 0; return o; }
            /// A flat piece that is as long as it is drawn out by its speed, turned to the eye.
            float3 Drawn(float3 w, float3 way, float2 e, float wide, float long_) { float3 eye = normalize(_WorldSpaceCameraPos - w), side = normalize(cross(way, eye) + 1e-5); return w + side * e.x * wide + way * e.y * long_; }
            V vert(A i)
            {
                V o; float2 e = i.k.xy; float size = i.k.z, own = i.k.w, clock = _FluidClock.z; float3 w = i.p.xyz;
                if (_Kind < 0.5)
                {
                    float which = i.m.x; float4 more = _FallMore[(int)which], row = _FallRow[(int)which]; float turn = clock / more.x + own, s = frac(turn) * more.x; float u = saturate(0.02 + 0.96 * Dice(own * 71.0 + fmod(floor(turn), 97.0))); float fell = s - more.y; if (fell < more.z * 0.8) return Gone();
                    float4 d = SAMPLE_TEXTURE2D_LOD(_FallTex, sampler_FallTex, float2((row.z + 0.5 + u * (row.w - 1.0)) * _FluidClock.w, (s * row.x + 0.5 - _FluidClock.y * row.x) / 1024.0), 0); float much = smoothstep(0.35, 1.3, d.x) * smoothstep(0.04, 0.16, min(u, 1.0 - u)); if (much < 0.02) return Gone();
                    float4 a = Path(which, u, s); /* a rock stands before it */ if (a.w <= 0.0) return Gone(); float4 b = Path(which, u, s + 0.06), l = Path(which, 0.0, s), r = Path(which, 1.0, s); float3 way = normalize(b.xyz - a.xyz + 1e-4), over = normalize(r.xyz - l.xyz), out_ = normalize(cross(way, over)); if (out_.y < 0) out_ = -out_; float grown = saturate(fell / more.z); float dice = Dice(own * 13.0 + 3.0);
                    w = a.xyz + out_ * (more.w * (0.25 + 0.6 * d.x) * grown + dice * dice * min(34.0, more.w * 2.3) * grown) + over * (Dice(own * 5.0) - 0.5) * 26.0 * saturate(fell * 0.5) * saturate(more.w * 0.1); size *= 0.7 + 0.6 * d.x; w = Drawn(w, way, e, size, size * (2.2 + a.w / 190.0)); float3 v = TransformWorldToView(w); o.p = TransformWViewToHClip(v); o.uv = float4(e, own, -v.z);
                    o.c = float4(White(out_, normalize(_WorldSpaceCameraPos - w), 0.72 + 0.28 * dice), much * smoothstep(0.75, 1.0, grown) * smoothstep(0.02, 0.14, 1.0 - frac(turn)) * 0.6); return o;
                }
                if (_Kind < 1.5)
                {
                    float life = 0.38 + 0.55 * Dice(own * 17.0), turn = clock / life + own * 7.0, t = frac(turn) * life, n = own * 91.0 + fmod(floor(turn), 113.0); float3 dice = float3(Dice(n), Dice(n + 1.7), Dice(n + 3.1)); float much = 1.0; float3 v0;
                    if (i.m.w > 0.5) { float2 g = (w.xz - _BrookGrid.xy) * _BrookGrid.zw; if (any(g < 0.02) || any(g > 0.98)) return Gone(); float2 v = SAMPLE_TEXTURE2D_LOD(_BrookSpeed, sampler_BrookSpeed, g, 0).xy; much = smoothstep(0.45, 0.85, SAMPLE_TEXTURE2D_LOD(_BrookFoam, sampler_BrookFoam, g, 0).x) * step(dice.z, 0.6); v0 = float3(v.x * 0.25 + (dice.x - 0.5) * 80.0, 40.0 + 90.0 * dice.y * dice.y, v.y * 0.25 + (dice.z - 0.5) * 80.0); }
                    else v0 = float3(i.m.x + (dice.x - 0.5) * 190.0, i.m.y * (0.35 + 0.9 * dice.y * dice.y), i.m.z * (0.2 + 1.1 * dice.z)); if (much < 0.02) return Gone();
                    w += v0 * t; w.y -= 245.0 * t * t; float3 v1 = v0 - float3(0, 490.0 * t, 0); float speed = length(v1); size *= 0.6 + 0.8 * dice.x; w = Drawn(w, v1 / max(speed, 1.0), e, size, size + speed * 0.012); float3 v = TransformWorldToView(w); o.p = TransformWViewToHClip(v); o.uv = float4(e, own, -v.z); o.c = float4(White(float3(0, 1, 0), normalize(_WorldSpaceCameraPos - w), 1.0), much * 0.8 * sin(3.14159 * saturate(t / life * 0.94 + 0.06))); return o;
                }
                float life = 4.5 + 3.5 * Dice(own * 3.0), turn = clock / life + own * 5.0, t = frac(turn), n = own * 57.0 + fmod(floor(turn), 101.0); w += float3((Dice(n) - 0.5) * 170.0, 0, (Dice(n + 2.0) - 0.5) * 70.0) + i.m.xyz * life * (t - 0.32 * t * t); size *= 0.55 + 0.85 * t; float s_, c_; sincos(own * 40.0 + (Dice(own) - 0.5) * clock * 0.12, s_, c_); float2 q = float2(e.x * c_ - e.y * s_, e.x * s_ + e.y * c_); float3 v = TransformWorldToView(w); v.xy += q * size;
                o.p = TransformWViewToHClip(v); o.uv = float4(e, own * 13.0 + clock * 0.012, -v.z); o.c = float4(White(float3(0, 1, 0), normalize(_WorldSpaceCameraPos - w), 0.86), i.m.w * sin(3.14159 * t) * smoothstep(size * 0.4, size * 1.7, -v.z)); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float z = i.uv.w, room = Room(GetNormalizedScreenSpaceUV(i.p), z), a; float2 e = i.uv.xy; half3 color = i.c.rgb;
                if (_Kind < 0.5)
                {
                    /* round and dense below, torn into threads behind */ float down = e.y * 0.5 + 0.5, wide = lerp(0.18, 0.85, smoothstep(0.0, 0.75, down)); float x = e.x / wide; float body = saturate(1.0 - x * x) * smoothstep(0.0, 0.55, down) * smoothstep(1.0, 0.86, down + 0.10 * x * x); float4 g = Grain(float2(e.x * 0.22 + i.uv.z * 7.0, down * 0.11 + i.uv.z * 3.0)); a = smoothstep(0.30, 0.95, body * (0.05 + 1.5 * g.x + 0.5 * (g.w - 0.5))); color *= 0.86 + 0.22 * g.x; a *= smoothstep(0.0, 14.0, room);
                }
                else if (_Kind < 1.5) { float r = dot(e, e); a = smoothstep(1.0, 0.25, r) * smoothstep(0.0, 4.0, room); }
                else { float r = dot(e, e); float soft = saturate(1.0 - r); float4 g = Grain(e * 0.14 + i.uv.z), h = Grain(e * 0.33 - i.uv.z * 1.7); a = soft * soft * saturate(0.15 + 1.25 * g.x * (0.55 + 0.9 * h.x)) * smoothstep(0.0, 90.0, room); }
                a *= i.c.a * smoothstep(14.0, 70.0, z); clip(a - 0.003); return half4(FogOver(color, FogLeft(z)), saturate(a));
            }
            ENDHLSL
        }
    }
}
