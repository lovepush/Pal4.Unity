// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    /// Reports the size in which a camera really draws. Adds no work of its own.
    public sealed class MetricsFeature : ScriptableRendererFeature
    {
        internal static event Action<Camera, int, int, bool> Drawn; public override void Create() { }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) { UniversalCameraDataOf(ref data, out Camera c, out int w, out int h, out bool post); Drawn?.Invoke(c, w, h, post); }
        static void UniversalCameraDataOf(ref RenderingData data, out Camera c, out int w, out int h, out bool post) { var d = data.cameraData; c = d.camera; w = d.cameraTargetDescriptor.width; h = d.cameraTargetDescriptor.height; post = d.postProcessEnabled; }
    }
}
