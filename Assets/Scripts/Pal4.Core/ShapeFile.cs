// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Which parts of a map get a rounder shape: the data of the targets scene/landform (hills and mountains) and scene/geometry (broken edges of rocks, worn edges of buildings) of a pack.

using System.Linq;

namespace Pal4.Core
{
    public sealed class ShapeFile
    {
        /// How much of it: 1 is usual. Rock and slope are rounded by scene/landform; rock and building get their edges from scene/geometry.
        public float Strength = 1; public readonly PictureList Rock = new PictureList(), Slope = new PictureList(), Building = new PictureList();

        /// Throws PackageException with words for the player.
        public static ShapeFile Parse(string text, bool landform)
        {
            PackWords w = PackWords.Read(text); string other = landform ? "slope" : "building"; w.Only("strength", "rock", other); var f = new ShapeFile { Strength = w.Number("strength", 1, 0.1f, 2) }; w.Names("rock", f.Rock); w.Names(other, landform ? f.Slope : f.Building);
            if (f.Rock.Count + f.Slope.Count + f.Building.Count == 0) throw PackWords.Wrong($"缺少“rock”或“{other}”"); return f;
        }
    }
}
