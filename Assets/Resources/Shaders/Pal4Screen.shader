// Whole-screen looks of story scenes: 1 old film, 2 negative, 3 soft focus, 0 plain (used for trails).
Shader "Pal4/Screen"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} _Mode ("Mode", Float) = 0 _Alpha ("Alpha", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize; float _Mode, _Alpha;
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(appdata_base i) { V o; o.p = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord.xy; return o; }
            float noise(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float4 frag(V i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                if (_Mode > 2.5) { float2 t = _MainTex_TexelSize.xy * 3; c = c * 0.2; for (int k = 0; k < 8; k++) { float a = k * 0.7854; c += tex2D(_MainTex, i.uv + float2(cos(a), sin(a)) * t).rgb * 0.1; } }
                else if (_Mode > 1.5) c = 1 - c;
                else if (_Mode > 0.5) { float g = dot(c, float3(0.3, 0.59, 0.11)); float f = floor(_Time.y * 18); g *= 0.92 + 0.08 * noise(float2(f, 1)); g += (noise(i.uv * 640 + f) - 0.5) * 0.09; float x = noise(float2(f * 0.13, 7)); if (abs(i.uv.x - x) < 0.0012) g += 0.18; c = g * float3(1.07, 0.98, 0.8); float2 d = i.uv - 0.5; c *= 1 - dot(d, d) * 0.9; }
                return float4(c, _Alpha);
            }
            ENDHLSL
        }
    }
}
