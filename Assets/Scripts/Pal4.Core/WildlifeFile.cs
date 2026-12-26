// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Which animals live in a place, and the ways they take: the data of the target scene/wildlife of a pack.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// In the order of the models.
    public enum AnimalKind { Swallow, Amber, Azure, Koi, Gold, Magpie, Gull, Crane, Kite, Crucian, Minnow, BlackCarp, White, Swallowtail, Ringlet, Sparrow, Dove, Egret, Sulphur, Emperor, Tiger, Bitterling, GrassCarp, Barbel }

    /// Some animals of one kind that keep together. The way is closed: birds and fish go round it, butterflies fly from one point to the next and rest there. Points are places of the original map.
    public sealed class AnimalGroup
    {
        public AnimalKind Kind; public int Count = 1; public float Size = 1, Speed = 1; public Vec3[] Path;
        public bool Fish => Swims(Kind); public bool Butterfly => Flutters(Kind); public bool Bird => !Fish && !Butterfly;
        public static bool Swims(AnimalKind k) => k == AnimalKind.Koi || k == AnimalKind.Gold || k >= AnimalKind.Crucian && k <= AnimalKind.BlackCarp || k >= AnimalKind.Bitterling;
        public static bool Flutters(AnimalKind k) => k == AnimalKind.Amber || k == AnimalKind.Azure || k >= AnimalKind.White && k <= AnimalKind.Ringlet || k >= AnimalKind.Sulphur && k <= AnimalKind.Tiger;
    }

    public sealed class WildlifeFile
    {
        /// As many as one place can have.
        public const int Most = 60; public readonly List<AnimalGroup> Groups = new List<AnimalGroup>(); public int Animals => Groups.Sum(g => g.Count);

        /// Throws PackageException with words for the player.
        public static WildlifeFile Parse(string text)
        {
            PackageException Wrong(string why) => new PackageException(why); Dictionary<string, object> o; try { o = Json.Read(text) as Dictionary<string, object>; } catch (FormatException e) { throw Wrong(e.Message); } if (o == null) throw Wrong("最外层要用花括号"); var f = new WildlifeFile();
            float Number(Dictionary<string, object> d, string key, float usual, float least, float most) { if (!d.TryGetValue(key, out object v)) return usual; if (!(v is decimal n) || n < (decimal)least || n > (decimal)most) throw Wrong($"“{key}”要写成 {least}～{most} 的数字"); return (float)n; }
            if (!o.TryGetValue("animals", out object p) || !(p is List<object> l) || l.Count == 0 || l.Count > Most) throw Wrong("“animals”要写成有内容的方括号列表"); string[] names = Enum.GetNames(typeof(AnimalKind));
            foreach (object x in l)
            {
                if (!(x is Dictionary<string, object> d)) throw Wrong("“animals”的每一项要用花括号"); if (!d.TryGetValue("kind", out object k) || !(k is string kind)) throw Wrong("缺少“kind”"); int i = Array.FindIndex(names, n => n.Equals(kind, StringComparison.OrdinalIgnoreCase)); if (i < 0) throw Wrong($"“kind”只能写 {string.Join("、", names.Select(n => n.ToLowerInvariant()))}");
                var g = new AnimalGroup { Kind = (AnimalKind)i, Size = Number(d, "size", 1, 0.3f, 3), Speed = Number(d, "speed", 1, 0.2f, 3) }; float count = Number(d, "count", 1, 1, 8); if (count != (int)count) throw Wrong("“count”要写成整数"); g.Count = (int)count;
                if (!d.TryGetValue("path", out object a) || !(a is List<object> q) || q.Count < 3 || q.Count > 32) throw Wrong($"{kind} 的“path”要写 3～32 个点"); g.Path = new Vec3[q.Count];
                for (int n = 0; n < q.Count; n++) { if (!(q[n] is List<object> c) || c.Count != 3 || c.Any(v => !(v is decimal m) || Math.Abs(m) > 100000)) throw Wrong($"{kind} 的“path”里每个点要写成 [x, y, z]"); g.Path[n] = new Vec3((float)(decimal)c[0], (float)(decimal)c[1], (float)(decimal)c[2]); }
                for (int n = 0; n < q.Count; n++) { Vec3 u = g.Path[n], w = g.Path[(n + 1) % q.Count]; if (g.Fish && u.Y != g.Path[0].Y) throw Wrong($"{kind} 的“path”里所有点要在同一个水面上（第二个数字相同）"); if (Math.Abs(u.X - w.X) + Math.Abs(u.Z - w.Z) < 0.5f) throw Wrong($"{kind} 的“path”里相邻两个点不能重合"); }
                f.Groups.Add(g);
            }
            if (f.Animals > Most) throw Wrong($"一张地图最多 {Most} 只动物，这里有 {f.Animals} 只"); return f;
        }
    }
}
