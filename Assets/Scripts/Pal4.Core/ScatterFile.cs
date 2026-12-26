// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What lies and grows about on a map: the data of the targets scene/understory (ferns and shrubs under trees), scene/litter (fallen leaves), scene/stones and scene/borders (creepers at walls and cliffs) of a pack.
// The four packs of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0) name places; here the program finds the places itself, on the pictures that are named.

using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    public enum ScatterKind { Understory, Litter, Stones, Borders }

    public sealed class ScatterFile
    {
        /// Density and size: 1 is usual.
        public float Density = 1, Size = 1; readonly Dictionary<string, PictureList> _lists = new Dictionary<string, PictureList>();
        /// Which lists each of them has; at least one of the first group is needed.
        static readonly string[][] Must = { new[] { "ground" }, new[] { "ground" }, new[] { "moss", "earth", "shore", "slate" }, new[] { "ground" } }, More = { new[] { "trees" }, new[] { "trees", "needles" }, new[] { "cliffs" }, new[] { "walls", "cliffs" } };
        public bool Is(string list, string picture) => _lists.TryGetValue(list, out PictureList l) && l.Has(picture);
        public bool Any(string list) => _lists.ContainsKey(list);

        /// Throws PackageException with words for the player.
        public static ScatterFile Parse(string text, ScatterKind kind)
        {
            PackWords w = PackWords.Read(text); var f = new ScatterFile { Density = w.Number("density", 1, 0.1f, 4), Size = w.Number("size", 1, 0.4f, 2.5f) }; string[] must = Must[(int)kind], more = More[(int)kind]; w.Only(must.Concat(more).Concat(new[] { "density", "size" }).ToArray());
            foreach (string key in must.Concat(more)) if (w.Has(key)) { var l = new PictureList(); w.Names(key, l); f._lists[key] = l; } if (!must.Any(f._lists.ContainsKey)) throw PackWords.Wrong("缺少" + string.Join("、", must.Select(k => $"“{k}”")) + (must.Length > 1 ? "中的一项" : ""));
            if (kind != ScatterKind.Stones && !more.Any(f._lists.ContainsKey)) throw PackWords.Wrong("缺少" + string.Join("、", more.Select(k => $"“{k}”")) + (more.Length > 1 ? "中的一项" : "")); return f;
        }
    }
}
