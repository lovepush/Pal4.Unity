// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The body of a fall. How much water there is, and where, comes from the fluid (Pal4Fluid.compute): it pushes the sheet out, tears holes into it through which one sees the wet rock, and turns white the longer it falls.
Shader "Pal4/FluidFall"
{
    Properties
    {
        _Chute ("Rows a second; rows; first column; columns", Vector) = (240,1024,0,500)
        _Build ("How far the water stands out; how far this sheet hangs before the first one; which sheet; seconds until it is white", Vector) = (30,0,0,1)
        _Ends ("Over how far it begins and ends; 1: it stays in front of the rock behind it; sides at which another fall goes on: 1 left, 2 right, 3 both", Vector) = (60,12,0,0)
        _Look ("Wet rock behind it; how fast it turns into mist (1 / s) and after how many seconds; a number of its own", Vector) = (1,0,9,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-88" }
        Pass
        {
            Name "Fall"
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
                float4 _Chute; float4 _Build; float4 _Look; float4 _Ends;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 k : TEXCOORD0; float4 m : TEXCOORD1; float hid : TEXCOORD2; }; // hid: 1 where a rock stands before it; k: share of the width, seconds on the way, seconds of falling, speed; m: width there, how steep, how far from its begin, how far to its end
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float4 k : TEXCOORD2; float4 m : TEXCOORD3; float hid : TEXCOORD4; };
            float2 Atlas(float2 k) { return float2((_Chute.z + 0.5 + saturate(k.x) * (_Chute.w - 1.0)) * _FluidClock.w, (clamp(k.y * _Chute.x, 0.0, _Chute.y) + 0.5 - _FluidClock.y * _Chute.x) / 1024.0); }
            bool2 Joined() { return bool2(_Ends.w > 0.5 && _Ends.w < 1.5 || _Ends.w > 2.5, _Ends.w > 1.5); }
            /// How far the next bank is, as a share of the width; where two falls lie over each other one comes in before the other goes.
            float Bank(float x) { bool2 j = Joined(); return min(j.x ? 1.0 : x, j.y ? 1.0 : 1.0 - x); }
            float Join(float x) { bool2 j = Joined(); return (j.x ? smoothstep(0.0, 0.037, x) : 1.0) * (j.y ? smoothstep(0.0, 0.037, 1.0 - x) : 1.0); }
            /// The second sheet shows other water: it is taken from the other side of the fall.
            float2 Of(float2 k) { return _Build.z > 0.5 ? float2(1.0 - k.x, k.y) : k; }
            float4 Water(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_FallTex, sampler_FallTex, uv, 0); }
            V vert(A i)
            {
                V o; float grown = smoothstep(0.1, 1.3, i.k.z / _Build.w); float2 at = Atlas(Of(i.k.xy)), e = float2(6.0 * _FluidClock.w, 11.0 / 1024.0); float d = (Water(at).x * 2.0 + Water(at + float2(e.x, 0)).x + Water(at - float2(e.x, 0)).x + Water(at + float2(0, e.y)).x + Water(at - float2(0, e.y)).x) / 6.0;
                float rim = smoothstep(0.0, 0.06, Bank(i.k.x)) * (1.0 - i.hid); o.w = TransformObjectToWorld(i.p.xyz) + i.n * ((d - lerp(0.4, 0.08, _Ends.z)) * lerp(4.0, _Build.x, grown * smoothstep(0.4, 2.4, i.k.z / _Build.w)) + _Build.y * grown * grown) * rim; o.p = TransformWorldToHClip(o.w); o.n = i.n; o.k = i.k; o.m = i.m; o.hid = i.hid; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos - i.w; float far = length(eye); eye /= max(far, 0.01); float3 n = normalize(i.n); if (dot(n, eye) < 0) n = -n; float grown = smoothstep(0.0, 1.0, i.k.z / _Build.w), white = smoothstep(0.12, 1.0, i.k.z / _Build.w);
                float2 at = Atlas(Of(i.k.xy)), px = float2(_FluidClock.w, 0), py = float2(0, 1.0) / 1024.0; float4 d = Water(at);
                /* finer than the points of the fluid: threads and drops that go along with it; the threads of a small fall are finer */ float x = i.k.x * i.m.x + _Look.w * 40.0, own = i.k.y - _FluidClock.x; float close = 1.0 - smoothstep(900.0, 3600.0, far); x *= lerp(1.9, 1.0, saturate(i.m.x / 700.0)); float4 h = Grain(float2(x / 205.0, own * 0.5 + 0.2)), g = Grain(float2(x / 78.0 + d.y * 0.1, own)), f = Grain(float2(x / 33.0 - d.y * 0.15, own * 2.0 + 0.4));
                /* the front of a lump runs out into fingers */ float facing = abs(dot(n, eye)); at.y += smoothstep(0.02, 0.35, facing) * ((g.x - 0.5) * 95.0 + (f.x - 0.5) * 55.0 + (f.w - 0.5) * 24.0) * grown * _Chute.x / max(i.k.w, 200.0) / 1024.0; d = Water(at); float l = Water(at - px * 1.5).x, r = Water(at + px * 1.5).x, u = Water(at - py * 3.0).x, o = Water(at + py * 3.0).x; float round_ = (Water(at - px * 7.0).x + Water(at + px * 7.0).x + Water(at - py * 16.0 + px * 3.0).x + Water(at + py * 16.0 - px * 3.0).x) * 0.25;
                float thread = (h.x - 0.5) * 1.5 + (g.x - 0.5) * 1.1 + (f.x - 0.5) * 0.9 * close + (f.w - 0.5) * 0.4 * close;
                /* its sides are frayed */ float s0 = min(1.0, i.m.x / 900.0), side = Bank(i.k.x) * i.m.x, taper = smoothstep(0.0, 1.0, (side - (150.0 * s0 * saturate(h.w * 0.7 + g.x * 0.5 - 0.25)) * grown + 3.0) / lerp(6.0, 26.0 + 60.0 * s0, grown)); float w = max(0.0, d.x * taper * (1.0 + 1.3 * thread * grown) - 0.17 * grown), spray = d.z * smoothstep(0.0, 1.0, side / (70.0 * s0 + 5.0));
                /* high falls that end nowhere turn into mist */ float lost = saturate((i.k.y - _Look.z) * _Look.y); w *= 1.0 - 0.93 * lost; spray *= 1.0 - 0.72 * lost;
                float cell = i.m.x / max(_Chute.w - 1.0, 1.0), run = max(i.k.w, 60.0) / _Chute.x; float2 slope = float2((r - l) / (3.0 * cell), (o - u) / (6.0 * run)) * _Build.x * lerp(0.25, 0.9, grown); slope = slope / (1.0 + 0.6 * abs(slope)); slope.x += (g.x - 0.5) * 0.35 * grown * close; if (_Build.z > 0.5) slope.x = -slope.x;
                float3 down = normalize(cross(cross(n, float3(0, -1, 0.001)), n)), over = normalize(cross(down, n)); float3 px3 = ddx(i.w), py3 = ddy(i.w); float sx = dot(px3, over) * ddx(i.k.x) + dot(py3, over) * ddy(i.k.x); if (sx < 0) over = -over; float3 m = normalize(n - over * clamp(slope.x, -1.6, 1.6) - down * clamp(slope.y, -1.0, 1.0));
                float2 pix = GetNormalizedScreenSpaceUV(i.p); float z = max(0.01, LinearEyeDepth(i.p.z, _ZBufferParams)), room = Room(pix, z);
                /* the deeper between the lumps, the less light gets there */ float hollow = saturate(0.20 + 0.95 * w / (w + 0.55) + (w - round_ * taper) * 0.35); half3 foam = White(m, eye, hollow) * lerp(half3(0.80, 0.93, 0.95), 1.0, hollow);
                /* spray is many small drops, seen from afar a haze */ float dust = lerp(0.62, smoothstep(0.42, 0.78, f.w * 0.6 + g.w * 0.4), close * 0.75); float cover = 1.0 - exp(-w * lerp(1.5, 2.5, white)), veil = (1.0 - exp(-spray * 0.7)) * white * 0.42 * dust; float churned = saturate(white * (0.30 + 1.15 * w) + (d.w - 0.35) * 0.5 * white);
                half3 body = foam; float solid = cover;
                if (white < 0.98 && _Build.z < 0.5)
                {
                    /* before it breaks up it is clear: one sees through it and in it */ float4 a = Ripple(float2(x / 160.0, own * 0.5)), b = Ripple(float2(x / 61.0, own * 1.0 + 0.3)); float2 s = (a.xy + b.xy - 1.0) * 1.1; float3 c = normalize(n + over * s.x * 0.24 + down * s.y * 0.20 - over * slope.x * 0.35); float2 below = pix + (c.xz - n.xz) * min(0.05, 14.0 / z); if (Room(below, z) < 0.0) below = pix;
                    float path = max(0.0, Room(below, z)) * far / z; half3 clear = Deep(SampleSceneColor(below) * 0.8, min(path, 90.0) + 26.0 * d.x, 0.25 * white + 0.12 * a.z); clear = FogOver(lerp(clear, Mirrored(i.w, reflect(-eye, c), i.p.xy, 26.0), Fresnel(dot(eye, c)) * 0.85) + _FluidTone.rgb * Glint(c, eye, 160.0) * 0.7, 1.0);
                    body = lerp(clear, foam, churned); solid = lerp(saturate(0.25 + d.x * 1.4), cover, white);
                }
                float alpha = 1.0 - (1.0 - solid) * (1.0 - veil); half3 color = lerp(White(n, eye, 0.92), body, saturate(solid / max(alpha, 0.001)));
                /* what shines through behind it is wet and dark */ float inside = smoothstep(0.0, 0.10, Bank(i.k.x)) * _Look.x * grown * 0.36; float all = 1.0 - (1.0 - alpha) * (1.0 - inside); color = lerp(half3(0.045, 0.06, 0.05) * _FluidTone.rgb, color, alpha / max(all, 0.001)); if (_Build.z > 0.5) all = saturate((w - 0.95) * 1.3) * 0.85 * white * (1.0 - lost) * smoothstep(0.12, 0.40, facing);
                /* where it still lies level on the water it comes from it takes over slowly */ float ends = smoothstep(0.0, lerp(_Ends.x, max(_Ends.x, 90.0), smoothstep(0.85, 0.97, abs(normalize(i.n).y))), i.m.z) * smoothstep(0.0, _Ends.y, i.m.w) * Join(i.k.x) * smoothstep(0.75, 0.40, i.hid); /* seen along its surface it is a soft line and no comb */ all *= ends * smoothstep(0.0, 0.10, facing) * smoothstep(0.0, lerp(lerp(3.0, 12.0, grown), 2.5, _Ends.z), room) * smoothstep(12.0, 90.0, z); return half4(FogOver(color, FogLeft(z)), saturate(all));
            }
            ENDHLSL
        }
    }
}
