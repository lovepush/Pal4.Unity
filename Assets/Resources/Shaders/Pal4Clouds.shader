// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Clouds with a body, and mist on the ground. A ray through every point of the sky walks through a layer of air a few kilometres thick; how dense the air is there comes from noise in three dimensions,
// how bright from the way the light of the sun has gone through the cloud. That is done at half the size and spread over several pictures. Mist is walked through in the same way, up to what stands there.
// The way of doing it is the well known one of A. Schneider, "The Real-time Volumetric Cloudscapes of Horizon Zero Dawn" (SIGGRAPH 2015); the code is our own.
Shader "Pal4/Clouds"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    TEXTURE3D(_CloudNoise); SAMPLER(sampler_CloudNoise); TEXTURE3D(_CloudFine); SAMPLER(sampler_CloudFine);
    TEXTURE2D_X(_CloudNow); TEXTURE2D_X(_CloudPast); TEXTURE2D_X(_CloudDone); TEXTURE2D_X(_CloudMist); float4 _CloudHalf; // size of the small pictures: 1/w, 1/h, w, h
    float4 _CloudRay0, _CloudRayX, _CloudRayY; // the ray through a point of the picture, one unit deep
    float4x4 _CloudThen; // the same for the picture the clouds were made for
    float4x4 _CloudWas; // where a direction was in the last picture
    float4 _CloudSun; // towards the light
    float4 _CloudLit, _CloudShade; // colours; w of the first: how strong the light is
    float4 _CloudShape; // cover, density, height and thickness of the layer (km)
    float4 _CloudMore; // sine of the height above the horizon where they begin and where all of them is seen; size; number of the picture
    float4 _CloudWind; // how far they have drifted (km), how far they have changed, share of the last picture
    float4 _CloudEye; // where one stands (km); w: steps
    float4 _MistBand; // from, to, density for each unit, most
    float4 _MistColor; // w: 1 / size of the swathes
    float4 _MistEye; // w: how deep under its top it gets as dense as it is
    #define MIST_FAR 9000.0
    #include "Pal4Fog.hlsl"

    #define ROUND 900.0 // radius of the earth (km): smaller than the real one, so that clouds sink towards the horizon
    float3 Way(float2 uv) { return _CloudRay0.xyz + _CloudRayX.xyz * uv.x + _CloudRayY.xyz * uv.y; }
    float Dither(float2 at) { return frac(52.9829189 * frac(dot(at + 5.588238 * fmod(_CloudMore.w, 64.0), float2(0.06711056, 0.00583715)))); }
    float Map(float v, float a, float b, float c, float d) { return c + (v - a) * (d - c) / (b - a); }
    bool Sky(float raw)
    {
        #if UNITY_REVERSED_Z
        return raw <= 1e-7;
        #else
        return raw >= 0.9999999;
        #endif
    }
    float Phase(float c, float g) { return (1.0 - g * g) / (12.566 * pow(abs(1.0 + g * g - 2.0 * g * c), 1.5)); }

    /// How dense the cloud is: p in km around the eye, h from the foot (0) to the top (1) of the layer.
    float Dense(float3 p, float h, bool fine, float lod)
    {
        if (h <= 0.0 || h >= 1.0) return 0; float size = _CloudMore.z; float3 q = float3(p.x + _CloudWind.x, p.y, p.z + _CloudWind.y) / size; q.xz += h * 0.35 * normalize(_CloudWind.xy + 1e-4);
        /* where there are any, and how high they grow there */ float2 far = q.xz / 21.0; float where = SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_CloudNoise, float3(far, 0.37), 0).a * 0.62 + SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_CloudNoise, float3(far.yx * 2.7 + 0.31, 0.71), 0).a * 0.38;
        float cover = saturate(Map(where, 0.78 - 0.62 * _CloudShape.x, 1.02 - 0.5 * _CloudShape.x, 0.0, 1.0)); if (cover <= 0.01) return 0; float tall = lerp(0.35, 1.0, cover);
        float body = smoothstep(0.0, 0.10, h) * (1.0 - smoothstep(tall * 0.35, tall, h)); if (body <= 0.0) return 0;
        float4 n = SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_CloudNoise, q / 4.0 + float3(0, _CloudWind.z * 0.02, 0), lod); float shape = saturate(Map(n.r, (n.g * 0.65 + n.b * 0.35) - 1.0, 1.0, 0.0, 1.0));
        float d = saturate(Map(shape * body, 1.0 - cover * 0.92, 1.0, 0.0, 1.0)) ; if (d <= 0.0 || !fine) return d * cover;
        /* wisps at the foot, billows above, and smaller ones on them */ float e = SAMPLE_TEXTURE3D_LOD(_CloudFine, sampler_CloudFine, q / 1.15 + float3(0.1, 0.05, 0) * _CloudWind.z, lod).r * 0.62 + SAMPLE_TEXTURE3D_LOD(_CloudFine, sampler_CloudFine, q / 0.37 + float3(0.31, 0.17, 0.6) - float3(0.1, 0.12, 0) * _CloudWind.z, lod).r * 0.38; e = lerp(1.0 - e, e, saturate(h * 6.0));
        d = saturate(Map(d, (1.0 - e) * 0.72 * (1.0 - d * 0.35), 1.0, 0.0, 1.0)); d = saturate(d * 3.2); return d * cover;
    }
    /// How high a point of a ray is above the ground, and how far one has to go to reach a height.
    float High(float3 o, float3 d, float s) { return length(float3(o.x, o.y + ROUND, o.z) + d * s) - ROUND; }
    float Reach(float eye, float up, float high) { float r = ROUND + eye, b = r * up; return -b + sqrt(max(0.0, b * b - r * r + (ROUND + high) * (ROUND + high))); }

    /// Bright parts keep their shape.
    float4 Tone(float4 s) { float3 c = s.rgb / s.a; c = c / (1.0 + 0.28 * max(0.0, max(c.r, max(c.g, c.b)) - 0.55)); return float4(sqrt(saturate(c)) * s.a, s.a); }
    float4 Walk(float2 uv, float2 at, const bool lean)
    {
        float3 d = normalize(Way(uv)); float seen = smoothstep(_CloudMore.x, _CloudMore.y, d.y); if (seen <= 0.0 || d.y < -0.04) return 0;
        float3 o = float3(0, _CloudEye.y, 0), here = float3(_CloudEye.x, 0, _CloudEye.z); float foot = _CloudShape.z, thick = _CloudShape.w, from = Reach(o.y, d.y, foot), to = Reach(o.y, d.y, foot + thick); to = min(to, from + thick * 7.0); const float LAST = 70.0; if (from > LAST) return 0; to = min(to, LAST);
        float3 sun = _CloudSun.xyz; float c = dot(d, sun), phase = lerp(Phase(c, -0.2), max(Phase(c, 0.55), 0.75 * Phase(c, 0.88)), 0.55) * 7.5;
        /* long steps through clear air, short ones in a cloud; both grow with the distance, as what one sees of it gets smaller */ float rough = _CloudEye.w < 70.0 ? 2.2 : 1.0, dice = Dither(at); const float THICK = 34.0; float through = 1.0, where = 0, weight = 0; float3 light = 0; bool inside = false; int none = 0; float fineStep = max(0.036, from * 0.0115) * rough, s = from + fineStep * 4.0 * dice;
        [loop] for (int k = 0; k < (int)_CloudEye.w && s < to; k++)
        {
            fineStep = max(0.036, s * 0.0115) * rough; float3 p = o + d * s; float h = (High(o, d, s) - foot) / thick, lod = saturate((s - 8.0) / 30.0) * 1.5;
            if (!inside) { if (Dense(p + here, h, false, lod) > 0.0) { inside = true; none = 0; s -= fineStep * 3.0; } else s += fineStep * 4.0; continue; }
            float n = Dense(p + here, h, true, lod); if (n > 0.003)
            {
                none = 0; /* how much cloud lies between this point and the sun */ float deep = 0, l = (lean ? 0.2 : 0.035) * thick; float3 q = p; [unroll] for (int j = 0; j < 5; j++) { /* the same way in two steps instead of five */ if (lean && j > 1) break; q += sun * l; deep += Dense(q + here, (length(float3(q.x, q.y + ROUND, q.z)) - ROUND - foot) / thick, lean ? false : j < 3, lod + 0.4) * l; l *= lean ? 3.6 : 1.9; } deep *= THICK * _CloudShape.y;
                /* light that has been thrown about inside comes further than what goes straight */ float bare = max(exp(-deep), 0.55 * exp(-deep * 0.22)), sugar = 1.0 - 0.6 * exp(-n * 9.0) * saturate(0.6 - 0.4 * c); float3 lit = _CloudLit.rgb * _CloudLit.w * bare * sugar * (0.55 + 0.45 * phase);
                float3 round1 = _CloudShade.rgb * (0.62 + 0.45 * saturate(h * 1.3)); float gone = n * THICK * _CloudShape.y * fineStep, part = 1.0 - exp(-gone); light += through * part * (lit + round1); where += through * part * s; weight += through * part; through *= 1.0 - part; if (through < (lean ? 0.03 : 0.012)) { through = 0; break; }
            }
            else if (++none > 5) { inside = false; s += fineStep * 4.0; continue; }
            s += fineStep;
        }
        float a = 1.0 - through; if (a <= 0.002) return 0; /* the air lies before what is far away */ float air = exp(-max(0.0, where / max(weight, 1e-4) - 5.0) / 34.0); float k1 = seen * air; return float4(light * k1, a * k1);
    }
    float4 March(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord, e = _CloudHalf.xy * 0.25; bool open = Sky(SampleSceneDepth(uv + e)) || Sky(SampleSceneDepth(uv - e)) || Sky(SampleSceneDepth(uv + float2(e.x, -e.y))) || Sky(SampleSceneDepth(uv + float2(-e.x, e.y))); if (!open) return float4(0, 0, 0, -1); return Walk(uv, i.positionCS.xy, false);
    }
    /// Telephones: without asking what stands before the sky, since reading that would tear the picture into two parts.
    float4 MarchAll(Varyings i) : SV_Target { return Walk(i.texcoord, i.positionCS.xy, true); }
    Varyings Far(Attributes i) { Varyings o = Vert(i); o.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * o.positionCS.w; return o; }
    float4 Lay(Varyings i) : SV_Target { float4 then = mul(_CloudThen, float4(normalize(Way(i.texcoord)), 0)); float4 s = SAMPLE_TEXTURE2D_X_LOD(_CloudDone, sampler_LinearClamp, then.xy / max(then.w, 1e-4) * 0.5 + 0.5, 0), o = 0; if (s.a > 0.001) o = Tone(s) * _PalFogColor.w; o.rgb += (Dither(i.positionCS.xy + 31.0) - 0.5) / 255.0 * o.a; return o; }

    float4 Now(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CloudNow, sampler_PointClamp, uv, 0); }
    /// Adds the new picture to those before it.
    float4 Settle(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float4 c = Now(uv); if (c.a < 0.0) return c; float share = _CloudWind.w; float4 lo = c, hi = c, sum = c, two = c * c; float n = 1;
        [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) { if (x == 0 && y == 0) continue; float4 q = Now(uv + float2(x, y) * _CloudHalf.xy); if (q.a < 0.0) continue; sum += q; two += q * q; n += 1; }
        float4 mean = sum / n, wide = sqrt(max(0.0, two / n - mean * mean)) * 1.6 + 0.004; if (share <= 0.0) return lerp(c, mean, 0.7);
        float4 w = mul(_CloudWas, float4(normalize(Way(uv)), 0)); if (w.w <= 0.0) return lerp(c, mean, 0.7); float2 was = w.xy / w.w * 0.5 + 0.5; if (any(was < 0.0) || any(was > 1.0)) return lerp(c, mean, 0.7); float4 past = SAMPLE_TEXTURE2D_X_LOD(_CloudPast, sampler_LinearClamp, was, 0); if (past.a < 0.0) return lerp(c, mean, 0.7);
        return lerp(c, clamp(past, mean - wide, mean + wide), share);
    }

    float4 Mist(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float raw = SampleSceneDepth(uv); float3 ray = Way(uv); float z = Sky(raw) ? MIST_FAR : LinearEyeDepth(raw, _ZBufferParams), own = z; float len = length(ray); float3 d = ray / len; float to = min(z * len, MIST_FAR), from = 0;
        /* only the part of the way inside the layer */ float hi = _MistBand.y - _MistEye.y, lo = _MistBand.x - _MistEye.y; if (abs(d.y) > 1e-4) { float a = hi / d.y, b = lo / d.y; from = max(from, min(a, b)); to = min(to, max(a, b)); } else if (hi < 0.0 || lo > 0.0) to = 0;
        if (to <= from) return float4(1, 0, own, 0); const int STEPS = 14; float s = 0, jitter = Dither(i.positionCS.xy), deep = 0, bright = 0, scale = _MistColor.w / 620.0; float tall = max(1.0, _MistEye.w);
        [loop] for (int k = 0; k < STEPS; k++)
        {
            /* smaller steps near by */ float a = (k + jitter) / STEPS; s = from + (to - from) * a * a; float step1 = (to - from) * 2.0 * a / STEPS; float3 p = _MistEye.xyz + d * s; float h = saturate((_MistBand.y - p.y) / tall);
            float3 q = p * scale; q.xz += _CloudWind.xy * 0.9; float3 q2 = p * scale * 2.9 + float3(0, _CloudWind.z * 0.10, 0); q2.xz += _CloudWind.xy * 1.7; float n = SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_CloudNoise, float3(q.x, q.y * 1.6, q.z), 0).a * 0.65 + SAMPLE_TEXTURE3D_LOD(_CloudNoise, sampler_CloudNoise, float3(q2.x, q2.y * 1.5, q2.z), 0).a * 0.35;
            float thick = smoothstep(0.30, 0.78, n) * h * h * (3.0 - 2.0 * h) * smoothstep(60.0, 420.0, s); float gone = thick * step1 * _MistBand.z; bright += exp(-deep) * (1.0 - exp(-gone)) * (0.72 + 0.4 * n); deep += gone;
        }
        float through = exp(-deep); return float4(through, bright / max(1e-3, 1.0 - through), own, 0);
    }

    /// Lies over the picture; what comes out is already multiplied with how much it hides.
    float4 Whole(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float raw = SampleSceneDepth(uv); bool sky = Sky(raw); float4 o = 0; float2 p = uv * _CloudHalf.zw - 0.5, f = frac(p), b = (floor(p) + 0.5) * _CloudHalf.xy; int k;
        const float2 to[4] = { float2(0, 0), float2(1, 0), float2(0, 1), float2(1, 1) }; float w4[4] = { (1 - f.x) * (1 - f.y), f.x * (1 - f.y), (1 - f.x) * f.y, f.x * f.y };
        #if defined(_PAL4_CLOUDS)
        if (sky) { float4 sum = 0; float all = 1e-5; [unroll] for (k = 0; k < 4; k++) { float4 c = SAMPLE_TEXTURE2D_X_LOD(_CloudDone, sampler_PointClamp, b + to[k] * _CloudHalf.xy, 0); if (c.a < 0.0) continue; float w = w4[k] + 1e-4; sum += c * w; all += w; } sum /= all; if (sum.a > 0.001) o = Tone(sum) * /* in the fog of the place they are as pale as the sky */ _PalFogColor.w; }
        #endif
        #if defined(_PAL4_MIST)
        float z = sky ? MIST_FAR : LinearEyeDepth(raw, _ZBufferParams); float3 sum = 0; float all = 1e-6; const float wide = 2.0; [unroll] for (int y = -1; y <= 2; y++) [unroll] for (int x = -1; x <= 2; x++) { float4 c = SAMPLE_TEXTURE2D_X_LOD(_CloudMist, sampler_PointClamp, b + float2(x, y) * _CloudHalf.xy, 0); float2 e = abs(float2(x, y) - f); float w = (wide - e.x) * (wide - e.y) / (0.02 + abs(c.b - z) / z); w = max(w, 0) + 1e-6; sum += float3(c.rg, 1) * w; all += w; } sum /= all;
        float a = (1.0 - sum.r) * _MistBand.w; float3 m = FogOver(_MistColor.rgb * sum.g, FogLeft(z * 0.6)); o = float4(m * a + o.rgb * (1.0 - a), a + o.a * (1.0 - a));
        #endif
        o.rgb += (Dither(i.positionCS.xy + 31.0) - 0.5) / 255.0 * o.a; return o;
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment March
            ENDHLSL
        }
        Pass
        {
            Name "Settle"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Settle
            ENDHLSL
        }
        Pass
        {
            Name "Mist"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Mist
            ENDHLSL
        }
        Pass
        {
            Name "Whole"
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Whole
            #pragma multi_compile_local_fragment _ _PAL4_CLOUDS
            #pragma multi_compile_local_fragment _ _PAL4_MIST
            ENDHLSL
        }
        Pass
        {
            Name "March everywhere"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment MarchAll
            ENDHLSL
        }
        Pass
        {
            Name "Lay behind"
            Blend One OneMinusSrcAlpha
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Far
            #pragma fragment Lay
            ENDHLSL
        }
    }
}
