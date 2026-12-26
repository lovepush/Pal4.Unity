// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Which pictures of a map are trees, for a fuller shape: the data of the target scene/trees of a pack.

using System;
using System.Collections.Generic;

namespace Pal4.Core
{
    public sealed class TreesFile
    {
        /// The part of a picture that shows a twig: left, top, right, bottom in shares. The rest of the picture is bark.
        public readonly struct Twig { public readonly float Left, Top, Right, Bottom; public Twig(float[] a) { Left = a[0]; Top = a[1]; Right = a[2]; Bottom = a[3]; } public bool Has(float u, float v) => u >= Left - 0.01f && u <= Right + 0.01f && v >= Top - 0.01f && v <= Bottom + 0.01f; public bool All => Left <= 0.01f && Top <= 0.01f && Right >= 0.99f && Bottom >= 0.99f; }
        /// How much of it: 1 is usual. Twigs: trees that are built of twigs and a trunk. Whole: pictures of whole trees.
        public float Strength = 1; public readonly Dictionary<string, Twig> Twigs = new Dictionary<string, Twig>(StringComparer.OrdinalIgnoreCase); public readonly PictureList Whole = new PictureList();

        /// Throws PackageException with words for the player.
        public static TreesFile Parse(string text)
        {
            PackWords w = PackWords.Read(text); w.Only("strength", "twigs", "whole"); var f = new TreesFile { Strength = w.Number("strength", 1, 0.1f, 2) }; w.Names("whole", f.Whole);
            foreach (PackWords t in w.Items("twigs", 100)) { t.Only("texture", "area"); string name = t.Text("texture") ?? throw PackWords.Wrong("“twigs”里有一项缺少“texture”"); if (f.Twigs.ContainsKey(name)) throw PackWords.Wrong($"“twigs”里“{name}”写了两次"); f.Twigs[name] = new Twig(t.Area("area")); }
            if (f.Twigs.Count + f.Whole.Count == 0) throw PackWords.Wrong("缺少“twigs”或“whole”"); return f;
        }
    }
}
