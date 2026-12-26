// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the pictures of a map show: the data of the targets scene/textures (finer ground and walls) and scene/surfaceart (light on the material) of a pack.
// The kinds and their order are those of the surface atlas of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0); the last three are only for scene/textures.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    public enum SurfaceKind { Turf, Soil, Sand, Stone, Cliff, Boulder, Roof, Wood, Brick, Metal, Foliage, Bamboo, Gravel, Snow, Building }

    public sealed class SurfacesFile
    {
        /// How much of it: 1 is usual.
        public float Strength = 1; readonly PictureList[] _of = new PictureList[Enum.GetValues(typeof(SurfaceKind)).Length]; public int Pictures => _of.Sum(l => l?.Count ?? 0);
        public bool Of(string picture, out SurfaceKind kind) { for (int i = 0; i < _of.Length; i++) if (_of[i] != null && _of[i].Has(picture)) { kind = (SurfaceKind)i; return true; } kind = default; return false; }

        /// Light: only the kinds that are in the atlas. Throws PackageException with words for the player.
        public static SurfacesFile Parse(string text, bool light)
        {
            PackWords w = PackWords.Read(text); var f = new SurfacesFile { Strength = w.Number("strength", 1, 0.1f, 2) }; string[] kinds = Enum.GetNames(typeof(SurfaceKind)).Select(k => k.ToLowerInvariant()).Take(light ? (int)SurfaceKind.Gravel : int.MaxValue).ToArray();
            for (int i = 0; i < kinds.Length; i++) if (w.Has(kinds[i])) w.Names(kinds[i], f._of[i] = new PictureList()); w.Only(kinds.Append("strength").ToArray()); if (f.Pictures == 0) throw PackWords.Wrong("没有写任何贴图；种类可以写 " + string.Join("、", kinds)); return f;
        }
    }
}
