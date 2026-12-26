// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Clouds in the sky of a place and mist on its ground: the data of the target scene/clouds of a pack.

using System;
using System.Globalization;

namespace Pal4.Core
{
    public sealed class CloudsFile
    {
        /// Pictures of the sky that belong to the ground of the map; the layer "sky" is always one.
        public readonly PictureList Sky = new PictureList(); public bool Named { get; private set; }
        /// Cover 0: a clear sky, so there is only mist. Height and size: 1 is a fair-weather cloud. Direction: where they drift to.
        public float Cover, Density = 1, Height = 1, Size = 1, Speed = 1, Direction = 35;
        /// Clouds end between these heights above the horizon, in degrees: below are the painted mountains. Calm: how much of the painted clouds is taken out of the picture of the sky. Ground: the part of the picture, from below, that shows land.
        public float Low = 1, Full = 7, Calm = 0.85f, Ground;
        /// Where the light comes from, when nothing is known about the place; and its colours, else they are taken from the picture of the sky. -1: not given.
        public float SunYaw = 135, SunPitch = 45; public float[] Lit, Shade;
        /// Mist between two heights, counted from the lower ground where one can walk: how much of it hides what is 1000 units away, how much it may hide at most, how large its swathes are.
        public bool Misty; public float MistFrom, MistTo, Mist, MistMost = 0.5f, MistSize = 1; public float[] MistColor;

        static float[] Color(PackWords w, string key) { string s = w.Text(key); if (s == null) return null; if (s.Length != 7 || s[0] != '#' || !int.TryParse(s.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int c)) throw PackWords.Wrong($"“{key}”要写成 #RRGGBB 这样的颜色"); return new[] { (c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f }; }
        /// Throws PackageException with words for the player.
        public static CloudsFile Parse(string text)
        {
            PackWords w = PackWords.Read(text); var f = new CloudsFile { Cover = w.Number("cover", 0, 0, 1), Density = w.Number("density", 1, 0.1f, 4), Height = w.Number("height", 1, 0.2f, 4), Size = w.Number("size", 1, 0.3f, 4), Speed = w.Number("speed", 1, 0, 10), Direction = w.Number("direction", 35, -360, 360), Low = w.Number("low", 1, -10, 60), Full = w.Number("full", 7, -9, 80), Calm = w.Number("calm", 0.85f, 0, 1), Ground = w.Number("ground", 0, 0, 0.95f), SunYaw = w.Number("sunyaw", 135, -360, 360), SunPitch = w.Number("sunpitch", 45, 5, 90), Lit = Color(w, "lit"), Shade = Color(w, "shade") };
            if (f.Named = w.Has("sky")) w.Names("sky", f.Sky); if (f.Full <= f.Low) throw PackWords.Wrong("“full”要比“low”大");
            if (w.Has("mist")) { f.Misty = true; f.Mist = w.Number("mist", 0.3f, 0.01f, 1); f.MistFrom = w.Number("mistfrom", -100000, -100000, 100000); f.MistTo = w.Number("mistto", 100, -100000, 100000); f.MistMost = w.Number("mistmost", 0.5f, 0.05f, 0.95f); f.MistSize = w.Number("mistsize", 1, 0.2f, 8); f.MistColor = Color(w, "mistcolor"); if (f.MistTo <= f.MistFrom) throw PackWords.Wrong("“mistto”要比“mistfrom”大"); }
            w.Only("sky", "cover", "density", "height", "size", "speed", "direction", "low", "full", "calm", "ground", "sunyaw", "sunpitch", "lit", "shade", "mist", "mistfrom", "mistto", "mistmost", "mistsize", "mistcolor"); if (f.Cover <= 0 && !f.Misty) throw PackWords.Wrong("“cover”和“mist”至少要写一项"); return f;
        }
    }
}
