// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    /// Darkens corners and the places where things touch. Runs only for the camera of the game, and only when the player wants it.
    public sealed class OcclusionFeature : ScreenSpaceAmbientOcclusion
    {
        static ScreenSpaceAmbientOcclusionVolumeOverride _configured;
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) { Visuals v = Visuals.Instance; if (v == null || !v.Occlusion || v.Eye != data.cameraData.camera || !Measure()) return; base.AddRenderPasses(renderer, ref data); }
        /// This version of the pipeline reads its values from the volumes, which are made for a world in metres. A person is 70 units high here.
        static bool Measure()
        {
            var o = VolumeManager.instance.stack?.GetComponent<ScreenSpaceAmbientOcclusionVolumeOverride>(); if (o == null) return false; if (o == _configured && o.mode == ScreenSpaceAmbientOcclusionMode.SSAO && o.radius == 30 && o.downsample) return true; _configured = o;
            foreach (VolumeParameter p in o.parameters) if (p is ClampedFloatParameter c && c.max == 5) c.max = 200;
            o.quality = ScreenSpaceAmbientOcclusionQuality.Custom; o.mode = ScreenSpaceAmbientOcclusionMode.SSAO; o.intensity = 1.65f; o.radius = 30; o.falloffDistance = 3000; o.directLightingStrength = 0; o.sampleCount = ScreenSpaceAmbientOcclusionSampleCount.Medium; o.downsample = true; o.afterOpaque = false; o.blurQuality = ScreenSpaceAmbientOcclusionBlurQuality.High; o.method = ScreenSpaceAmbientOcclusionNoiseMethod.InterleavedGradient; o.depthSource = ScreenSpaceAmbientOcclusionDepthSource.Depth; /* the normals of many models point anywhere */ o.normalQuality = ScreenSpaceAmbientOcclusionNormalQuality.Medium; return true;
        }
    }
}
