// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Which plants of a map move in the wind, and how: the data of the target scene/wind of a pack.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// Grass stands on the ground and gives way to feet; leaves are twigs on a trunk that stands still; vines hang; trees are whole trees on one picture.
    public enum WindKind { Grass, Leaf, Vine, Tree }
    public enum WindRoot { None, Top, Bottom, Left, Right }

    /// The pictures of the game often have the bark and the leaves side by side. Area is the part of the picture that moves, from its upper left corner: left, top, right, bottom in shares.
    public sealed class WindPlant
    {
        public string Texture; public WindKind Kind; public WindRoot Root; public float Left, Top, Right = 1, Bottom = 1, Sway = 1; public bool Foot;
        public bool Has(float u, float v) => u >= Left && u <= Right && v >= Top && v <= Bottom;
        /// How far a point of the picture is from where the twig is held: 0 there, 1 at the other end.
        public float Away(float u, float v) { float x = (u - Left) / (Right - Left), y = (v - Top) / (Bottom - Top), d = Root == WindRoot.Top ? y : Root == WindRoot.Bottom ? 1 - y : Root == WindRoot.Left ? x : Root == WindRoot.Right ? 1 - x : 1; return d < 0 ? 0 : d > 1 ? 1 : d; }
    }

    public sealed class WindFile
    {
        /// Direction: where it blows to, in degrees on the map. Speed and strength: 1 is a light breeze.
        public float Strength = 1, Speed = 1, Direction = 35; public readonly Dictionary<string, List<WindPlant>> Plants = new Dictionary<string, List<WindPlant>>(StringComparer.OrdinalIgnoreCase);

        /// Throws PackageException with words for the player.
        public static WindFile Parse(string text)
        {
            PackageException Wrong(string why) => new PackageException(why); Dictionary<string, object> o; try { o = Json.Read(text) as Dictionary<string, object>; } catch (FormatException e) { throw Wrong(e.Message); } if (o == null) throw Wrong("最外层要用花括号"); var f = new WindFile();
            float Number(Dictionary<string, object> d, string key, float usual, float least, float most) { if (!d.TryGetValue(key, out object v)) return usual; if (!(v is decimal n) || n < (decimal)least || n > (decimal)most) throw Wrong($"“{key}”要写成 {least}～{most} 的数字"); return (float)n; }
            f.Strength = Number(o, "strength", 1, 0, 3); f.Speed = Number(o, "speed", 1, 0.1f, 3); f.Direction = Number(o, "direction", 35, -360, 360); if (!o.TryGetValue("plants", out object p) || !(p is List<object> l) || l.Count == 0 || l.Count > 500) throw Wrong("“plants”要写成有内容的方括号列表");
            foreach (object x in l)
            {
                if (!(x is Dictionary<string, object> d)) throw Wrong("“plants”的每一项要用花括号"); string Text(string key) => d.TryGetValue(key, out object v) ? v as string ?? throw Wrong($"“{key}”要写成文字") : null; var w = new WindPlant { Texture = Text("texture") }; if (string.IsNullOrWhiteSpace(w.Texture)) throw Wrong("缺少“texture”");
                T One<T>(string key, string word, T none) where T : struct { if (word == null) return none; string[] all = Enum.GetNames(typeof(T)); int i = Array.FindIndex(all, n => n.Equals(word, StringComparison.OrdinalIgnoreCase)); if (i < 0) throw Wrong($"{w.Texture} 的“{key}”只能写 {string.Join("、", all.Select(n => n.ToLowerInvariant()))}"); return (T)Enum.Parse(typeof(T), all[i]); }
                string kind = Text("kind"); if (kind == null) throw Wrong(w.Texture + " 缺少“kind”"); w.Kind = One("kind", kind, WindKind.Leaf); w.Root = One("root", Text("root"), WindRoot.None); w.Sway = Number(d, "sway", 1, 0, 3); w.Foot = w.Kind == WindKind.Grass; if (d.TryGetValue("foot", out object b)) w.Foot = b is bool t ? t : throw Wrong("“foot”要写成 true 或 false");
                if (d.TryGetValue("area", out object a)) { if (!(a is List<object> q) || q.Count != 4 || q.Any(n => !(n is decimal m) || m < 0 || m > 1)) throw Wrong($"{w.Texture} 的“area”要写成四个 0～1 的数字：左、上、右、下"); w.Left = (float)(decimal)q[0]; w.Top = (float)(decimal)q[1]; w.Right = (float)(decimal)q[2]; w.Bottom = (float)(decimal)q[3]; if (w.Right <= w.Left || w.Bottom <= w.Top) throw Wrong($"{w.Texture} 的“area”是空的"); }
                if (!f.Plants.TryGetValue(w.Texture, out List<WindPlant> same)) f.Plants[w.Texture] = same = new List<WindPlant>(); same.Add(w);
            }
            return f;
        }
    }
}
