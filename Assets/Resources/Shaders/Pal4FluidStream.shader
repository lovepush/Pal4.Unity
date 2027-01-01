// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The surface of brooks and rivers. How fast it runs, where it is pressed up and where it carries foam comes from the fluid (Pal4Fluid.compute). One sees the bed through it, bent and lit by the waves, and the slopes, the sky and the fall in it.
Shader "Pal4/FluidStream"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-95" }
        Pass
        {
            Name "Stream"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Pal4Fluid.hlsl"
            #include "Pal4Mirror.hlsl"
            TEXTURE2D(_BrookBed); SAMPLER(sampler_BrookBed); TEXTURE2D(_BrookSpeed); SAMPLER(sampler_BrookSpeed); TEXTURE2D(_BrookPress); SAMPLER(sampler_BrookPress); TEXTURE2D(_BrookFoam); SAMPLER(sampler_BrookFoam); TEXTURE2D(_BrookMore); SAMPLER(sampler_BrookMore);
            float4 _BrookGrid; // where the window begins (x, z), 1 / its size
            float4 _BrookMap; // the same of the map of the whole place
            float4 _BrookLive; // points of the window, how many of them it takes to pass from one to the other (0: the window is the map), usual speed
            float4 _BrookLook; // size of a point, height for each unit of pressure, how bright the net of light on the bed is, 0 in 青鸾峰, else 1
            struct A { float4 p : POSITION; float3 k : TEXCOORD0; }; // k: how much inside of the banks, how near to the edge it falls over, how little one knows of how it moves (below other water, and a little before that)
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float2 g : TEXCOORD1; float3 k : TEXCOORD2; float high : TEXCOORD3; }; // high: how high it lies without the waves
            /// How much of the window there is here; further off the water goes its usual way.
            float Live(float2 g) { if (_BrookLive.z < 0.5) return 1.0; float2 d = min(g, 1.0 - g) * _BrookLive.xy; return smoothstep(1.0, _BrookLive.z, min(d.x, d.y)); }
            float2 Speed(float2 g, float3 w, float live) { float2 v = SAMPLE_TEXTURE2D_LOD(_BrookSpeed, sampler_BrookSpeed, g, 0).xy; if (live > 0.999) return v; float4 bed = SAMPLE_TEXTURE2D_LOD(_BrookBed, sampler_BrookBed, (w.xz - _BrookMap.xy) * _BrookMap.zw, 0); return lerp(bed.zw * _BrookLive.w * clamp(sqrt(90.0 / max(bed.x, 20.0)), 0.45, 1.35), v, live); }
            float2 Air(float2 g, float3 w, float live) { float2 f = SAMPLE_TEXTURE2D_LOD(_BrookFoam, sampler_BrookFoam, g, 0).xy; if (live > 0.999) return f; float4 more = SAMPLE_TEXTURE2D_LOD(_BrookMore, sampler_BrookMore, (w.xz - _BrookMap.xy) * _BrookMap.zw, 0); return lerp(saturate(float2(more.x * 0.9 + more.w * 0.25, more.x + more.w * 0.2)), f, live); }
            /// Of water that lies below other water nothing is worked out: it drifts. But where a fall lands it boils.
            /* it lands on the uppermost water, never on the one below that: there it is 2 */ float Still(float3 w, float still) { if (still < 0.001) return 0.0; return min(still, 1.0) * (1.0 - saturate(2.0 - still) * saturate(SAMPLE_TEXTURE2D_LOD(_BrookMore, sampler_BrookMore, (w.xz - _BrookMap.xy) * _BrookMap.zw, 0).x * 4.0)); }
            float2 Drift(float2 v, float still) { return lerp(v, float2(0.12, 0.07) * _BrookLive.w, still); }
            float Press(float2 g) { return SAMPLE_TEXTURE2D_LOD(_BrookPress, sampler_BrookPress, g, 0).r; }
            float High(float2 g)
            {
                float2 e = _BrookLook.x * _BrookGrid.zw; float near_ = (Press(g + e * float2(1.5, 1.5)) + Press(g + e * float2(-1.5, 1.5)) + Press(g + e * float2(1.5, -1.5)) + Press(g - e * 1.5)) * 0.25, wide = (Press(g + e * float2(16, 0)) + Press(g - e * float2(16, 0)) + Press(g + e * float2(0, 16)) + Press(g - e * float2(0, 16))) * 0.25; float h = (near_ - wide) * _BrookLook.y; return h / (1.0 + abs(h) / 7.0);
            }
            V vert(A i)
            {
                V o; float still = i.k.z; float3 w = TransformObjectToWorld(i.p.xyz), at = w; i.k.z = Still(w, i.k.z); o.g = (at.xz - _BrookGrid.xy) * _BrookGrid.zw; float live = Live(o.g), air = Air(o.g, at, live).y * (1.0 - i.k.z); float2 v = Drift(Speed(o.g, at, live), i.k.z);
                float t = _FluidClock.x, a = frac(t * 1.5), b = frac(a + 0.5); float wave = lerp(SAMPLE_TEXTURE2D_LOD(_FluidRipple, sampler_FluidRipple, (w.xz - v * (a - 0.5) / 1.5) / 260.0, 1).z, SAMPLE_TEXTURE2D_LOD(_FluidRipple, sampler_FluidRipple, (w.xz - v * (b - 0.5) / 1.5) / 260.0 + 0.37, 1).z, abs(a * 2.0 - 1.0)) - 0.5;
                float rise = (High(o.g) * live * (1.0 - i.k.z) + wave * (3.0 + 16.0 * air + 5.0 * saturate(length(v) / 300.0))) * saturate(i.k.x);
                /* where it is shallow the troughs do not reach down to the bed */ if (_BrookLook.w > 0.5 && rise < 0.0 && i.k.z < 0.99) { float most = 0.5 * max(0.1, SAMPLE_TEXTURE2D_LOD(_BrookBed, sampler_BrookBed, (at.xz - _BrookMap.xy) * _BrookMap.zw, 0).x); rise = rise / (1.0 - rise / most); }
                o.high = w.y; w.y += rise - i.k.y * i.k.y * 26.0; o.w = w; o.p = TransformWorldToHClip(w); o.k = i.k; o.k.z = still; return o;
            }
            /// Waves of three sizes: slope, height, small cells.
            float4 Waves(float2 p, float close) { float4 a = Ripple(p / 210.0), b = Ripple(p.yx / 97.0 + 0.31), c = Ripple(p / 37.0 + 0.67); return float4((a.xy - 0.5) * 1.1 + (b.yx - 0.5) * 1.2 + (c.xy - 0.5) * 0.9 * close, a.z * 0.5 + b.z * 0.3 + c.z * 0.2, c.w); }
            float3 Froth(float2 p, float close) { float4 a = Grain(p / 150.0), b = Grain(p / 58.0 + 0.4), c = Grain(p / 23.0 + 0.7); return float3(a.z * 0.55 + b.z * 0.45, b.x * 0.5 + c.w * 0.5 * close + 0.25 * (1.0 - close), c.z); }
            half4 frag(V i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos - i.w; float far = length(eye); eye /= max(far, 0.01); float2 g = i.g, e = _BrookLook.x * _BrookGrid.zw; float live = Live(g); i.k.z = Still(i.w, i.k.z); float2 v = Drift(Speed(g, i.w, live), i.k.z), foam = Air(g, i.w, live) * (1.0 - i.k.z); float fast = length(v), close = 1.0 - smoothstep(700.0, 2600.0, far);
                /* what swims goes along with the water; before it is drawn out too far it begins anew, unseen, while the other half shows */ float a = frac(_FluidClock.x * 1.5 + Grain(i.w.xz / 700.0).x), b = frac(a + 0.5), other = abs(a * 2.0 - 1.0); float2 pa = i.w.xz - v * (a - 0.5) / 1.5, pb = i.w.xz - v * (b - 0.5) / 1.5 + float2(311.0, 173.0); float4 s = lerp(Waves(pa, close), Waves(pb, close), other); s.xy /= sqrt(other * other + (1.0 - other) * (1.0 - other)); float3 f = lerp(Froth(pa, close), Froth(pb, close), other);
                float2 rise = float2(Press(g + e * float2(1.5, 0)) - Press(g - e * float2(1.5, 0)), Press(g + e * float2(0, 1.5)) - Press(g - e * float2(0, 1.5))) * _BrookLook.y / (3.0 * _BrookLook.x); rise = clamp(rise, -0.55, 0.55) * live * (1.0 - i.k.z); float rough = 0.13 + 0.26 * smoothstep(40.0, 330.0, fast) + 0.42 * foam.y; float3 n = normalize(float3(-rise.x * 0.8 - s.x * rough, 1.0, -rise.y * 0.8 - s.y * rough));
                float2 pix = GetNormalizedScreenSpaceUV(i.p); float z = max(0.01, LinearEyeDepth(i.p.z, _ZBufferParams)), room = max(0.0, Room(pix, z)), path = room * far / z;
                /* the bed, bent */ float2 lens = TransformWorldToViewDir(float3(n.x, 0, n.z)).xy * min(0.05, 22.0 / z) * smoothstep(0.0, 30.0, path), below = pix + lens; float under = Room(below, z); if (under < 0.0) { below = pix; under = room; } float way = under * far / z; float3 bed = i.w - eye * way; float deep = max(0.0, i.w.y - bed.y);
                float4 c0 = Grain(bed.xz / 190.0 + _FluidClock.x * float2(0.03125, 0.046875) + n.xz * 0.05), c1 = Grain(bed.zx / 143.0 - _FluidClock.x * float2(0.046875, 0.015625)); float net = min(c0.y, c1.y); net = net * net * net * _BrookLook.z * smoothstep(2.0, 16.0, deep) * exp(-deep / 85.0) * (0.25 + 0.75 * _FluidSun.w) * (1.0 - foam.y);
                /* wet stones are darker than dry ones */ half3 ground = SampleSceneColor(below) * lerp(1.0, 0.74, smoothstep(0.0, 6.0, deep)) * (1.0 + net); half3 water = Deep(ground, way, foam.y * 0.85 + 0.10 * s.z);
                float3 m = normalize(lerp(float3(0, 1, 0), n, 0.55)), r = reflect(-eye, m); /* near the bank it must not look past what stands there */ float off = smoothstep(0.0, 12.0, path) * (0.35 + 0.65 * close); float there; half4 level = Mirror(i.w, i.high, n.xz * float2(0.16, 0.45) * off * lerp(0.4, 1.0, saturate(path / 110.0)), 0.12 * (0.7 + rough) * off, there); /* not the same thing twice */ half3 seen = Sky(r); [branch] if (there < 0.99) seen = lerp(Mirrored(i.w, r, i.p.xy, 24.0), seen, there); seen = FallIn(i.w, r, seen); seen = seen * (1.0 - level.a) + level.rgb; float film = smoothstep(0.0, 5.0, path); water = lerp(water, seen, saturate(Fresnel(dot(eye, normalize(lerp(n, m, level.a * 0.8)))) * (0.95 + 0.45 * level.a) + 0.015 + 0.02 * level.a) * film); /* the sun breaks into sparks */ float2 tiny = lerp(Ripple(pa / 19.0).xy, Ripple(pb / 19.0).xy, other) - 0.5; float3 spark = normalize(float3(n.x - tiny.x * 0.55, n.y, n.z - tiny.y * 0.55)); water += _FluidTone.rgb * Glint(spark, eye, 1500.0) * 1.2 * film * close;
                /* foam: a net between bubbles where there is little, closed where there is much */ float much = foam.x * 1.25 + 0.10 * smoothstep(0.55, 0.9, s.z) * smoothstep(120.0, 360.0, fast); float lace = smoothstep(0.92 - much, 1.22 - much * 0.92, f.x * 0.95 + (f.y - 0.5) * 0.55) * smoothstep(0.03, 0.22, much); float veil = foam.x * 0.24; float bump = f.y - 0.5; float3 q = normalize(n + float3(s.x, 0, s.y) * -0.35 + float3(bump, 0, bump) * 0.35); half3 white = FogOver(White(q, eye, saturate(lerp(0.22, 0.08, _BrookLook.w) + 0.46 * lace + lerp(0.75, 1.0, _BrookLook.w) * (s.z - 0.30) + lerp(0.45, 0.8, _BrookLook.w) * bump)), FogLeft(z));
                water = lerp(water, white, saturate(max(lace * 0.94, veil))); float alpha = smoothstep(0.0, 4.0, path) * smoothstep(0.0, 0.5, i.k.x) * smoothstep(12.0, 60.0, z); return half4(water, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
