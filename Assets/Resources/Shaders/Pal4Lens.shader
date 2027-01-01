// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Near and far things out of focus as a real lens draws them: every point of light becomes a picture of the opening of the lens, as large as
// the point is far from the plane in focus (by one over the distance), light adds up as light and not as numbers of a picture, what is blurred
// before the sharp part lies over it, and nothing sharp runs into what is blurred behind it. LensFeature.cs hands over the shape of the opening.
// The order of the steps follows Pal3.Unity (https://github.com/0x7c13/Pal3.Unity), GPL-3.0, Copyright (c) 2026, Jiaqi (0x7c13) Liu.
Shader "Pal4/Lens"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

    TEXTURE2D_X(_PalLensHalf);
    TEXTURE2D_X(_PalLensSmall);
    TEXTURE2D_X(_PalLensTile);
    TEXTURE2D_X(_PalLensBack);
    TEXTURE2D_X(_PalLensNear);
    float4 _PalLensHalf_TexelSize;
    // behind: 1 / where it begins, radius for each unit of 1 / distance, largest radius; all radii in points of the picture of half the size
    float4 _PalLens;
    // before: the same
    float4 _PalLensFront;
    // how much the picture turns around its middle, how dark its corners get, how many points of the opening, width / height
    float4 _PalLensLook;
    // the opening: x, y, how far out as a part of the way to the rim, the area the point stands for
    float4 _PalLensShape[128];
    float _PalLensSum;
    // the effects, drawn by themselves: what is sharp of them, and the light that is spread behind the sharp part and before it, for a smaller and a wider circle each
    TEXTURE2D_X(_PalLensOwn);
    TEXTURE2D_X(_PalHazeA);
    TEXTURE2D_X(_PalHazeB);
    TEXTURE2D_X(_PalHazeC);
    TEXTURE2D_X(_PalHazeD);
    TEXTURE2D_X(_PalHazeTell);
    TEXTURE2D_X(_PalHazeFar);
    TEXTURE2D_X(_PalHazeNear);
    // one point of what is read, and how many there are; how wide the four circles are, in such points
    float4 _PalHazeSize;
    float4 _PalHazeReach;
    float _PalLensApart;
    // where light behind the sharp part begins, as in _PalLens
    float4 _PalHazeFrom;

    #define BRIGHT .88

    // Light instead of numbers; what is nearly white in the picture was far brighter in front of the lens.
    float3 Light(float3 c) { c = saturate(c); c *= c; return c / (1.0 - BRIGHT * max(c.r, max(c.g, c.b))); }
    float3 Paint(float3 c) { c = max(c, 0); return sqrt(c / (1.0 + BRIGHT * max(c.r, max(c.g, c.b)))); }

    // Negative before the sharp part, positive behind it.
    float Radius(float2 uv)
    {
        float inverse = _ZBufferParams.z * SampleSceneDepth(uv) + _ZBufferParams.w;
        return clamp((_PalLens.x - inverse) * _PalLens.y, 0, _PalLens.z) - clamp((inverse - _PalLensFront.x) * _PalLensFront.y, 0, _PalLensFront.z);
    }

    // The far edge of the picture sees the opening of the lens from the side: narrower towards the middle, so that everything seems to turn around it.
    float2x2 Turn(float2 uv)
    {
        float2 p = (uv - .5) * float2(_PalLensLook.w, 1); float far = length(p), out1 = saturate(far / (.5 * length(float2(_PalLensLook.w, 1))));
        float2 d = far > 1e-4 ? p / far : float2(1, 0); float s = _PalLensLook.x * smoothstep(.12, 1.0, out1), along = 1.0 - .68 * s, across = 1.0 + .22 * s;
        return float2x2(d.x * d.x * along + d.y * d.y * across, d.x * d.y * (along - across), d.x * d.y * (along - across), d.y * d.y * along + d.x * d.x * across);
    }

    float4 Half(Varyings i) : SV_Target
    {
        float2 d = _BlitTexture_TexelSize.xy * .5; float2 at[4] = { i.texcoord + d, i.texcoord - d, i.texcoord + float2(d.x, -d.y), i.texcoord + float2(-d.x, d.y) };
        float r[4], least = 1e6, most = -1e6; int k;
        [unroll] for (k = 0; k < 4; k++) { r[k] = Radius(at[k]); least = min(least, r[k]); most = max(most, r[k]); }
        float own = -least > most ? least : most, total = 1e-4; float3 sum = 0;
        [unroll] for (k = 0; k < 4; k++) { float w = saturate(1.25 - abs(r[k] - own)) + .001; sum += Light(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, at[k]).rgb) * w; total += w; }
        return float4(sum / total, own);
    }

    float4 Small(Varyings i) : SV_Target
    {
        float2 d = _BlitTexture_TexelSize.xy * .5; float2 at[4] = { i.texcoord + d, i.texcoord - d, i.texcoord + float2(d.x, -d.y), i.texcoord + float2(-d.x, d.y) };
        float4 c[4]; float least = 1e6, most = -1e6; int k;
        [unroll] for (k = 0; k < 4; k++) { c[k] = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, at[k]); least = min(least, c[k].a); most = max(most, c[k].a); }
        float own = -least > most ? least : most, total = 1e-4; float3 sum = 0;
        [unroll] for (k = 0; k < 4; k++) { float w = saturate(2.0 - abs(c[k].a - own)) + .001; sum += c[k].rgb * w; total += w; }
        return float4(sum / total, own);
    }

    // How far something before the sharp part reaches, for every square of the picture and then for its neighbours.
    float4 Tile(Varyings i) : SV_Target
    {
        float most = 0;
        [unroll] for (int y = 0; y < 4; y++) [unroll] for (int x = 0; x < 4; x++) most = max(most, -SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord + (float2(x, y) - 1.5) * _BlitTexture_TexelSize.xy).a);
        return most;
    }

    float4 Widen(Varyings i) : SV_Target
    {
        float most = 0;
        [unroll] for (int y = -3; y <= 3; y++) [unroll] for (int x = -3; x <= 3; x++)
        {
            float r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord + float2(x, y) * _BlitTexture_TexelSize.xy).r;
            // only what reaches as far as here, a square being eight points wide
            most = max(most, r * step((max(abs(x), abs(y)) - 1) * 8.0, r * 1.5));
        }
        return most;
    }

    float4 Tap(float2 uv, bool rough) { if (rough) return SAMPLE_TEXTURE2D_X_LOD(_PalLensSmall, sampler_LinearClamp, uv, 0); return SAMPLE_TEXTURE2D_X_LOD(_PalLensHalf, sampler_LinearClamp, uv, 0); }

    float4 Back(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float4 c = SAMPLE_TEXTURE2D_X_LOD(_PalLensHalf, sampler_PointClamp, uv, 0); float r = c.a; if (r < .2) return 0;
        float2x2 turn = Turn(uv); bool rough = r > 9.0; float3 sum = c.rgb; float total = 1; int n = (int)_PalLensLook.z;
        [loop] for (int j = 0; j < n; j++)
        {
            float4 k = _PalLensShape[j]; float4 t = Tap(uv + mul(turn, k.xy) * r * _PalLensHalf_TexelSize.xy, rough);
            // the light of that point reaches this one if its own circle is wide enough
            float w = saturate(t.a - k.z * r + 1.0) * saturate(t.a * 2.0) * k.w * min(1.0, (r * r) / max(t.a * t.a, .01)); sum += t.rgb * w; total += w;
        }
        float a = smoothstep(.2, .8, r); return float4(sum / total * a, a);
    }

    float4 Front(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float r = SAMPLE_TEXTURE2D_X_LOD(_PalLensTile, sampler_LinearClamp, uv, 0).r; if (r < .5) return 0;
        float2x2 turn = Turn(uv); bool rough = r > 9.0; int n = (int)_PalLensLook.z; float4 c = SAMPLE_TEXTURE2D_X_LOD(_PalLensHalf, sampler_PointClamp, uv, 0);
        float s = -c.a, w = saturate(s) / max(s * s, 1.0), cover = w; float3 sum = c.rgb * w;
        [loop] for (int j = 0; j < n; j++)
        {
            float4 k = _PalLensShape[j]; float4 t = Tap(uv + mul(turn, k.xy) * r * _PalLensHalf_TexelSize.xy, rough); s = -t.a;
            w = saturate(s - k.z * r + 1.0) * saturate(s) * k.w / max(s * s, 1.0); sum += t.rgb * w; cover += w;
        }
        float a = saturate(cover * r * r / _PalLensSum * 1.08); return float4(sum / max(cover, 1e-5) * a, a);
    }

    // Closes the gaps between the points of the opening.
    float4 Close(Varyings i) : SV_Target
    {
        float2 d = _BlitTexture_TexelSize.xy; float4 c = 0;
        c += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord + d * float2(.75, .75)); c += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord + d * float2(-.75, .75));
        c += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord + d * float2(.75, -.75)); c += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord + d * float2(-.75, -.75));
        return c * .25;
    }

    // ---- the light of effects: every circle has one width all over the picture, so a point of light becomes a clean picture of the opening
    struct Four { float4 a : SV_Target0; float4 b : SV_Target1; float4 c : SV_Target2; float4 d : SV_Target3; };
    struct Two { float4 far : SV_Target0; float4 near : SV_Target1; };
    // Effects are full of white: taken for as bright as the sky they would cover the picture with white discs.
    #define SPELL .4
    float4 Lit(float4 c) { c = saturate(c); float3 d = c.rgb * c.rgb; return float4(d / (1.0 - SPELL * max(d.r, max(d.g, d.b))), c.a); }
    Four Shrink(Varyings i)
    {
        Four o; o.a = o.b = o.c = o.d = 0; float2 d = _PalHazeSize.xy * .75;
        [unroll] for (int k = 0; k < 4; k++)
        {
            float2 u = i.texcoord + d * float2(k & 1 ? 1 : -1, k & 2 ? 1 : -1);
            o.a += Lit(SAMPLE_TEXTURE2D_X_LOD(_PalHazeA, sampler_LinearClamp, u, 0)) * .25; o.b += Lit(SAMPLE_TEXTURE2D_X_LOD(_PalHazeB, sampler_LinearClamp, u, 0)) * .25;
            o.c += Lit(SAMPLE_TEXTURE2D_X_LOD(_PalHazeC, sampler_LinearClamp, u, 0)) * .25; o.d += Lit(SAMPLE_TEXTURE2D_X_LOD(_PalHazeD, sampler_LinearClamp, u, 0)) * .25;
        }
        return o;
    }
    // Most of the picture has no such light within reach: whether there is any of the four in a square of eight points.
    float4 Tell(Varyings i) : SV_Target
    {
        float4 any = 0; [unroll] for (int y = 0; y < 4; y++) [unroll] for (int x = 0; x < 4; x++)
        {
            float2 u = i.texcoord + (float2(x, y) - 1.5) * 2.0 * _PalHazeSize.xy; any += float4(dot(SAMPLE_TEXTURE2D_X_LOD(_PalHazeA, sampler_LinearClamp, u, 0), 1.0), dot(SAMPLE_TEXTURE2D_X_LOD(_PalHazeB, sampler_LinearClamp, u, 0), 1.0), dot(SAMPLE_TEXTURE2D_X_LOD(_PalHazeC, sampler_LinearClamp, u, 0), 1.0), dot(SAMPLE_TEXTURE2D_X_LOD(_PalHazeD, sampler_LinearClamp, u, 0), 1.0));
        }
        return step(1e-4, any);
    }
    float4 Disc(TEXTURE2D_X_PARAM(from, how), float2 uv, float r, float2x2 turn, float any)
    {
        if (any < .5) return 0; float4 sum = SAMPLE_TEXTURE2D_X_LOD(from, how, uv, 0); int n = (int)_PalLensLook.z;
        [loop] for (int j = 0; j < n; j++) { float4 k = _PalLensShape[j]; sum += SAMPLE_TEXTURE2D_X_LOD(from, how, uv + mul(turn, k.xy) * r * _PalHazeSize.xy, 0) * k.w; }
        return sum / _PalLensSum;
    }
    Two Discs(Varyings i)
    {
        Two o; float2 uv = i.texcoord; float2x2 turn = Turn(uv); float4 any = 0; [unroll] for (int y = -2; y <= 2; y++) [unroll] for (int x = -2; x <= 2; x++) any = max(any, SAMPLE_TEXTURE2D_X_LOD(_PalHazeTell, sampler_PointClamp, uv + float2(x, y) * 8.0 * _PalHazeSize.xy, 0));
        o.far = Disc(TEXTURE2D_X_ARGS(_PalHazeA, sampler_LinearClamp), uv, _PalHazeReach.x, turn, any.x) + Disc(TEXTURE2D_X_ARGS(_PalHazeB, sampler_LinearClamp), uv, _PalHazeReach.y, turn, any.y);
        o.near = Disc(TEXTURE2D_X_ARGS(_PalHazeC, sampler_LinearClamp), uv, _PalHazeReach.z, turn, any.z) + Disc(TEXTURE2D_X_ARGS(_PalHazeD, sampler_LinearClamp), uv, _PalHazeReach.w, turn, any.w); return o;
    }
    float3 Over(float3 c, float4 light) { float3 d = max(light.rgb, 0); return c * (1.0 - saturate(light.a)) + sqrt(d / (1.0 + SPELL * max(d.r, max(d.g, d.b)))); }

    float4 Whole(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float4 picture = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv); float r = Radius(uv);
        float4 back = SAMPLE_TEXTURE2D_X(_PalLensBack, sampler_LinearClamp, uv), front = SAMPLE_TEXTURE2D_X(_PalLensNear, sampler_LinearClamp, uv); float k = smoothstep(.15, .9, r) * saturate(back.a * 6.0);
        if (k > 0 || front.a > .002)
        {
            float3 c = Light(picture.rgb); c = lerp(c, back.rgb / max(back.a, 1e-4), k); c = c * (1.0 - front.a) + front.rgb; picture.rgb = Paint(c);
        }
        UNITY_BRANCH if (_PalLensApart > .5)
        {
            // what is spread behind the sharp part never runs over somebody who stands before it
            float open = saturate((_PalHazeFrom.x - (_ZBufferParams.z * SampleSceneDepth(uv) + _ZBufferParams.w)) * _PalHazeFrom.y * 2.0); picture.rgb = lerp(picture.rgb, Over(picture.rgb, SAMPLE_TEXTURE2D_X_LOD(_PalHazeFar, sampler_LinearClamp, uv, 0)), open);
            float4 own = SAMPLE_TEXTURE2D_X_LOD(_PalLensOwn, sampler_PointClamp, uv, 0); picture.rgb = picture.rgb * (1.0 - own.a) + own.rgb; picture.rgb = Over(picture.rgb, SAMPLE_TEXTURE2D_X_LOD(_PalHazeNear, sampler_LinearClamp, uv, 0));
        }
        if (_PalLensLook.y > 0) { float2 p = (uv - .5) * float2(_PalLensLook.w, 1); float e = dot(p, p) / (.25 * (1.0 + _PalLensLook.w * _PalLensLook.w)); picture.rgb /= 1.0 + _PalLensLook.y * e * (.45 + .55 * e); }
        return picture;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Half
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Small
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Tile
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Widen
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Back
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Front
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Close
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Whole
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Shrink
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Tell
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Discs
            ENDHLSL
        }
    }
}
