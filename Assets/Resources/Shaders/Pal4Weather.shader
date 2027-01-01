// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The light under an overcast sky: the finished picture of the place is made a little darker and takes on another colour, before rain, snow and magic are drawn over it. Lightning makes it brighter for a moment.
Shader "Pal4/Weather"
{
    Properties { _Tone ("What is left of the light (rgb), how much lightning adds (a)", Vector) = (1,1,1,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+70" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest Always Blend DstColor SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tone;
            CBUFFER_END
            /* the corners are given as places on the screen */ float4 vert(float4 p : POSITION) : SV_POSITION { return float4(p.xy, 0.5, 1); }
            half4 frag() : SV_Target { return _Tone; }
            ENDHLSL
        }
    }
}
