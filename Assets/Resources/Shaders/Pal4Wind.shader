// Pal4/Scene for plants that move. It is a shader of its own only for its tag: the upscalers must be told of the movement in every frame, although the object stands still.
Shader "Pal4/Wind"
{
    Properties
    {
        _MainTex ("Diffuse", 2D) = "white" {}
        _LightTex ("Light map", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Saturation ("Saturation (rgb), brightness (a)", Vector) = (1,1,1,0)
        _Lit ("Ambient, diffuse, lit", Vector) = (1,0,0,0)
        _Scroll ("UV scroll", Vector) = (0,0,0,0)
        _UvRow0 ("UV Row 0", Vector) = (1,0,0,0)
        _UvRow1 ("UV Row 1", Vector) = (0,1,0,0)
        _Cutoff ("Alpha cutoff", Float) = 0
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        _Cull ("Cull", Float) = 2
        _Fade ("Thin out in front of the player", Float) = 0
        _Away ("Lost in the distance", Range(0, 1)) = 0
        _Detail ("Light on the material, finer surface", Vector) = (-1,0,-1,0)
        _Worn ("Has worn edges", Float) = 0
        _Crisp ("Trees: smooth edges of the leaves", Float) = 0
        _Twig ("Part of the picture with the twig", Vector) = (0,0,1,1)
        _BarkRun ("Size of the bark", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "AlwaysRenderMotionVectors" = "true" }
        UsePass "Pal4/Scene/FORWARD"
        UsePass "Pal4/Scene/SOFT"
        UsePass "Pal4/Scene/DEPTHONLY"
        UsePass "Pal4/Scene/DEPTHNORMALS"
        UsePass "Pal4/Scene/SHADOWCASTER"
        UsePass "Pal4/Scene/MOTIONVECTORS"
    }
}
