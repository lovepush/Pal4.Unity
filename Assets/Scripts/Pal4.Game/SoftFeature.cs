// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    /// Draws the thin parts of people (veils, wings, halos) over everything solid, after it.
    public sealed class SoftFeature : RenderObjects
    {
        public override void Create()
        {
            settings.Event = RenderPassEvent.AfterRenderingSkybox; settings.filterSettings.RenderQueueType = RenderQueueType.Opaque; settings.filterSettings.LayerMask = ~0; settings.filterSettings.PassNames = new[] { "Pal4Soft" }; settings.overrideMode = RenderObjectsSettings.OverrideMaterialMode.None; base.Create();
        }
    }
}
