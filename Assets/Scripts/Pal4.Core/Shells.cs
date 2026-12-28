// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The list of the parts comes from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;

namespace Pal4.Core
{
    /// Some stones, roots, beams and columns of the original scenes were stored inside out: from outside one looks through them at the back of the other side. They are known by their place in the file, their texture and their size.
    public static class Shells
    {
        public enum Side { AsStored, Outside, Both }
        sealed class Rule { public string Texture; public int[] Sizes; public int[] Ranges; public bool Both; public bool Has(int atomic) { for (int i = 0; i < Ranges.Length; i += 2) if (atomic >= Ranges[i] && atomic <= Ranges[i + 1]) return true; return false; } }
        static Rule R(string texture, int[] sizes, int[] ranges, bool both = false) => new Rule { Texture = texture, Sizes = sizes, Ranges = ranges, Both = both };
        static int[] N(params int[] n) => n; static int[] One(params int[] n) { var r = new int[n.Length * 2]; for (int i = 0; i < n.Length; i++) r[i * 2] = r[i * 2 + 1] = n[i]; return r; }
        static readonly Rule[] Lake = { R("shui2", N(210, 218), One(9, 15, 21, 33, 39, 47, 63, 75, 79)), R("shui2", N(210, 218), One(5, 27, 43, 51, 55, 59, 69), true) }, Peak = { R("shui1", N(66), One(39, 41), true) }, Mansion = { R("st", N(16, 24, 52), N(3085, 3088, 3116, 3116)) };
        static readonly Rule[] Town = { R("xrz", N(10, 23, 43, 86), N(30, 30, 36, 38, 45, 45, 54, 54, 60, 61, 186, 186, 334, 334, 1387, 1403, 1405, 1447, 1450, 1452, 1454, 1460)), R("07", N(10), One(335)), R("xrz", N(23), One(44, 1404), true) };
        static readonly Dictionary<string, Rule[]> All = new Dictionary<string, Rule[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["M02/1"] = new[] { R("s01", N(48), One(1092)) }, ["M02/3"] = new[] { R("st", N(26), N(2263, 2264)) }, ["M03/1"] = Lake, ["M03/1Y"] = Lake, ["M04/1"] = Mansion, ["Q03/Q03X"] = Mansion, ["Q01/Q01"] = Peak, ["Q01/Q01Y"] = Peak, ["Q05/Q05"] = Town, ["Q05/Q05P"] = Town,
            ["M11/1"] = new[] { R("04", N(17, 76, 79, 108), N(276, 277, 324, 327, 330, 335)), R("minju", N(338), One(341)), R("04", N(17, 108, 507), N(328, 329, 336, 336), true), R("minju", N(338), N(337, 340, 342, 343), true) },
            ["M12/1"] = new[] { R("shan02", N(20, 24, 52), N(2032, 2082)), R("di14", N(16), N(2032, 2082)) }, ["Q02/Q02"] = new[] { R("fb", N(10), One(1061, 1066, 1071, 1076), true) },
            ["Q03/Q03S"] = new[] { R("07", N(16), N(57, 57, 154, 154, 239, 239, 266, 266, 293, 293, 320, 320, 347, 347, 430, 430, 483, 483, 510, 510, 635, 635, 704, 704, 731, 731, 758, 758, 813, 813, 840, 840, 867, 867, 894, 894, 921, 921, 948, 948, 975, 975, 1002, 1002, 1029, 1029, 1056, 1056, 1083, 1083, 1110, 1110, 1137, 1137, 1164, 1164, 1387, 1387, 1456, 1457, 1490, 1490, 1837, 1842)) },
        };
        /// Null for a scene without such parts; otherwise it tells for a part of the file how it has to be drawn. The later rule counts.
        public static Func<int, RwMaterial, int, Side> Of(string world, string scene)
        {
            if (!All.TryGetValue(world + "/" + scene, out Rule[] rules)) return null; return (atomic, material, triangles) => { Side s = Side.AsStored; foreach (Rule r in rules) if (material.Texture.Equals(r.Texture, StringComparison.OrdinalIgnoreCase) && Array.IndexOf(r.Sizes, triangles) >= 0 && r.Has(atomic)) s = r.Both ? Side.Both : Side.Outside; return s; };
        }
    }
}
