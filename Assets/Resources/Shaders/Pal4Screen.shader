// Whole-screen looks of story scenes, as the original reckons them (OldTV.fx, Invert.fx, Blur.fx): 1 old film, 2 negative, 3 blur, 0 plain (used for trails).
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
            static const float2 Around[12] = { float2(-0.326212, -0.405805), float2(-0.840144, -0.073580), float2(-0.695914, 0.457137), float2(-0.203345, 0.620716), float2(0.962340, -0.194983), float2(0.473434, -0.480026), float2(0.519456, 0.767022), float2(0.185461, -0.893124), float2(0.507431, 0.064425), float2(0.896420, 0.412458), float2(-0.321940, -0.932615), float2(-0.791559, -0.597705) };
            float4 frag(V i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                if (_Mode > 2.5) { for (int k = 0; k < 12; k++) c += tex2D(_MainTex, i.uv + 0.0125 * Around[k]).rgb; c /= 13; }
                else if (_Mode > 1.5) c = 1 - c;
                else if (_Mode > 0.5) c = dot(c, float3(0.45, 0.65, 0.25)) * float3(1, 0.75, 0.375);
                return float4(c, _Alpha);
            }
            ENDHLSL
        }
    }
}
