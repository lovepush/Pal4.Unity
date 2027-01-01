// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The light of effects on the glass of a lens: glow, streak and mirror images. GlareFeature.cs draws that light by itself and hands it over.
Shader "Pal4/Glare"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    TEXTURE2D_X(_PalGlareOne);
    TEXTURE2D_X(_PalGlareTwo);
    TEXTURE2D_X(_PalGlareThree);
    // one point of what is read, and how many there are
    float4 _PalGlareSize;
    // how far the points of the streak lie apart, or whether there are mirror images; width / height
    float4 _PalGlareLook;

    float Most(float3 c) { return max(c.r, max(c.g, c.b)); }
    float3 From(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

    // Weak light stays out softly, and where many sparks lie over each other there is an end to it.
    float3 Strong(float3 c) { c = max(c, 0); float m = Most(c), k = clamp(m - .03, 0, .34); k = k * k / .68; return c * (max(k, m - .2) / max(m, 1e-4)) / (1.0 + .35 * m); }

    // A single spark must not flicker while it moves from point to point: bright points weigh less.
    float4 Bright(Varyings i) : SV_Target
    {
        float3 sum = 0; float all = 0;
        [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) { float3 c = Strong(From(i.texcoord + float2(x, y) * 1.3 * _PalGlareSize.xy)); float w = (2 - abs(x)) * (2 - abs(y)) / (1.0 + Most(c)); sum += c * w; all += w; }
        return float4(sum / all, 1);
    }

    float4 Down(Varyings i) : SV_Target
    {
        float2 u = i.texcoord, d = _PalGlareSize.xy; float3 c = From(u) * .125;
        c += (From(u + d * float2(-1, -1)) + From(u + d * float2(1, -1)) + From(u + d * float2(-1, 1)) + From(u + d * float2(1, 1))) * .125;
        c += (From(u + d * float2(-2, 0)) + From(u + d * float2(2, 0)) + From(u + d * float2(0, -2)) + From(u + d * float2(0, 2))) * .0625;
        c += (From(u + d * float2(-2, -2)) + From(u + d * float2(2, -2)) + From(u + d * float2(-2, 2)) + From(u + d * float2(2, 2))) * .03125; return float4(c, 1);
    }

    float4 Up(Varyings i) : SV_Target
    {
        float2 u = i.texcoord, d = _PalGlareSize.xy; float3 c = From(u) * 4.0;
        c += (From(u + float2(d.x, 0)) + From(u - float2(d.x, 0)) + From(u + float2(0, d.y)) + From(u - float2(0, d.y))) * 2.0; c += From(u + d) + From(u - d) + From(u + float2(d.x, -d.y)) + From(u + float2(-d.x, d.y));
        return float4(c / 16.0 + SAMPLE_TEXTURE2D_X_LOD(_PalGlareOne, sampler_LinearClamp, u, 0).rgb, 1);
    }

    // Three times, each wider than the last: a line that fades towards its ends.
    float4 Streak(Varyings i) : SV_Target
    {
        float3 sum = 0; float all = 0; float run = _PalGlareLook.x; [unroll] for (int x = -3; x <= 3; x++) { float w = exp(-abs(x) * run / 11.0); sum += From(i.texcoord + float2(x * run * _PalGlareSize.x, 0)) * w; all += w; } return float4(sum / all, 1);
    }

    float3 Image(float2 uv, float size, float3 tint) { float2 q = .5 + (.5 - uv) * size; float2 far = (q - .5) * 2.0; return SAMPLE_TEXTURE2D_X_LOD(_PalGlareThree, sampler_LinearClamp, q, 0).rgb * tint * smoothstep(1.0, .35, length(far)); }

    float4 Whole(Varyings i) : SV_Target
    {
        float2 uv = i.texcoord; float4 picture = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0); float3 glow = SAMPLE_TEXTURE2D_X_LOD(_PalGlareOne, sampler_LinearClamp, uv, 0).rgb * .34;
        float3 streak = SAMPLE_TEXTURE2D_X_LOD(_PalGlareTwo, sampler_LinearClamp, uv, 0).rgb; streak = lerp(streak, Most(streak) * float3(.72, .86, 1.0), .35) * 1.5; float3 g = glow + streak;
        UNITY_BRANCH if (_PalGlareLook.x > .5)
        {
            float3 images = Image(uv, 1.7, float3(1.0, .72, .5)) + Image(uv, .85, float3(.5, .9, 1.0)) + Image(uv, -.55, float3(.7, 1.0, .75)) + Image(uv, 2.6, float3(.8, .6, 1.0));
            // the ring that lies around the middle, opposite the light, a little apart for every colour
            float2 to = (.5 - uv) * float2(_PalGlareLook.y, 1), at = normalize(to + 1e-5) / float2(_PalGlareLook.y, 1); float edge = smoothstep(.75, .3, abs(length(to) - .42) * 4.0 + .25);
            float3 ring = float3(SAMPLE_TEXTURE2D_X_LOD(_PalGlareThree, sampler_LinearClamp, uv + at * .40, 0).r, SAMPLE_TEXTURE2D_X_LOD(_PalGlareThree, sampler_LinearClamp, uv + at * .42, 0).g, SAMPLE_TEXTURE2D_X_LOD(_PalGlareThree, sampler_LinearClamp, uv + at * .44, 0).b) * edge; g += images * .16 + ring * .14;
        }
        // a flash over the whole picture is bright enough by itself, and what is white already stays as it is
        g /= 1.0 + .6 * Most(g); picture.rgb += g * (1.0 - .6 * saturate(picture.rgb)); return picture;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Bright
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Down
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Up
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Streak
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Whole
            ENDHLSL }
    }
}
