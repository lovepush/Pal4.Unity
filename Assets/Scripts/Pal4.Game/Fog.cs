// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The fog of the places as the original has it: which place has one, its colour and how it grows come from the data of the original (SceneFog). The ground, the sky, the water, things and people stand in it;
// effects do not, as in OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later. It belongs to the original picture and is there with and without the enhanced look.
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    public static class FogView
    {
        static readonly int FogId = Shader.PropertyToID("_PalFog"), ColorId = Shader.PropertyToID("_PalFogColor"), FreeId = Shader.PropertyToID("_NoFog");
        /* for the tests */ public static bool Off; public static SceneFog Other; public static SceneFog Now { get; private set; } public static float Clouds { get; private set; } = 1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Begin() { Off = false; Other = null; RenderPipelineManager.beginCameraRendering -= Set; RenderPipelineManager.beginCameraRendering += Set; }
        /// Only the eye of the player and the mirrors that belong to it see the fog; the pictures in the menus have cameras of their own.
        static void Set(ScriptableRenderContext x, Camera c)
        {
            Visuals v = Visuals.Instance; SceneView s = SceneView.Live; SceneFog f = Off || v == null || s == null || c != v.Eye && !v.IsMirror(c) ? null : Other ?? s.Fog; if (c == v?.Eye) Now = f; if (f == null) { Shader.SetGlobalVector(FogId, Vector4.zero); Shader.SetGlobalVector(ColorId, new Vector4(0, 0, 0, 1)); return; }
            /* the finer clouds take the place of those on the painted sky and are as pale as that is */ float far = s.Clouds != null ? s.Clouds.Far : 0, left = far > 0 ? f.Left(far) : 1; if (c == v.Eye) Clouds = left; Shader.SetGlobalVector(FogId, new Vector4(f.Kind, f.Start, 1 / Mathf.Max(f.End - f.Start, 0.01f), f.Density)); Shader.SetGlobalVector(ColorId, new Vector4(f.R / 255f, f.G / 255f, f.B / 255f, left));
        }
        /// This one is drawn as if there were no fog.
        public static void Free(Material m) => m.SetFloat(FreeId, 1);
    }
}
