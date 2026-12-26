// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Where grass and flowers are added to a map: the data of the target scene/plants of a pack.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// In the order of the models.
    public enum FlowerKind { White, Yellow, Pink, Violet, Blue, Coral, Snow }

    /// Grass grows where the picture on the ground is green; the program looks at every place itself. Pictures may end with a star, which stands for any letters.
    public sealed class PlantsFile
    {
        /// Density and height: 1 is usual, a density of 0 leaves the part out. Green and blue: how many times its red and its blue the green of the ground has to be; rocks with moss are nearly as blue as green.
        public float Grass = 1, Height = 1, Flowers = 1, Green = 1.04f, Blue = 1.08f; public readonly List<string> Only = new List<string>(), Skip = new List<string>(); public readonly List<FlowerKind> Kinds = new List<FlowerKind>();
        static bool Is(string pattern, string name) => pattern.EndsWith("*") ? name.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.OrdinalIgnoreCase) : name.Equals(pattern, StringComparison.OrdinalIgnoreCase);
        public bool On(string picture) => (Only.Count == 0 || Only.Any(p => Is(p, picture))) && !Skip.Any(p => Is(p, picture));

        /// Throws PackageException with words for the player.
        public static PlantsFile Parse(string text)
        {
            PackageException Wrong(string why) => new PackageException(why); Dictionary<string, object> o; try { o = Json.Read(text) as Dictionary<string, object>; } catch (FormatException e) { throw Wrong(e.Message); } if (o == null) throw Wrong("最外层要用花括号"); var f = new PlantsFile();
            float Number(string key, float usual, float least, float most) { if (!o.TryGetValue(key, out object v)) return usual; if (!(v is decimal n) || n < (decimal)least || n > (decimal)most) throw Wrong($"“{key}”要写成 {least}～{most} 的数字"); return (float)n; }
            void Names(string key, List<string> to) { if (!o.TryGetValue(key, out object v)) return; if (!(v is List<object> l) || l.Count == 0 || l.Count > 200 || l.Any(x => !(x is string s) || s.Trim('*', ' ').Length == 0)) throw Wrong($"“{key}”要写成有内容的方括号列表，每项是一个贴图名"); to.AddRange(l.Select(x => ((string)x).Trim())); }
            f.Grass = Number("grass", 1, 0, 2); f.Height = Number("height", 1, 0.4f, 2); f.Flowers = Number("flowers", 1, 0, 4); f.Green = Number("green", 1.04f, 0.8f, 2); f.Blue = Number("blue", 1.08f, 0.8f, 3); Names("only", f.Only); Names("skip", f.Skip); if (f.Grass == 0 && f.Flowers == 0) throw Wrong("“grass”和“flowers”不能都是 0");
            if (o.TryGetValue("kinds", out object k)) { string[] all = Enum.GetNames(typeof(FlowerKind)); if (!(k is List<object> l) || l.Count == 0) throw Wrong("“kinds”要写成有内容的方括号列表"); foreach (object x in l) { int i = Array.FindIndex(all, n => n.Equals(x as string, StringComparison.OrdinalIgnoreCase)); if (i < 0) throw Wrong($"“kinds”只能写 {string.Join("、", all.Select(n => n.ToLowerInvariant()))}"); if (!f.Kinds.Contains((FlowerKind)i)) f.Kinds.Add((FlowerKind)i); } }
            else f.Kinds.AddRange((FlowerKind[])Enum.GetValues(typeof(FlowerKind))); foreach (string key in o.Keys) if (Array.IndexOf(new[] { "grass", "height", "flowers", "green", "blue", "only", "skip", "kinds" }, key) < 0) throw Wrong($"不认识“{key}”"); return f;
        }
    }
}
