// Lays a finished picture whose colours are multiplied with what they cover already over the window (Showpiece.cs): light stays light.
Shader "Pal4/Showpiece"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = UnityObjectToClipPos(i.p); o.c = i.c; o.uv = i.uv; return o; }
            float4 frag(V i) : SV_Target { return tex2D(_MainTex, i.uv) * i.c.a; }
            ENDHLSL
        }
    }
}
