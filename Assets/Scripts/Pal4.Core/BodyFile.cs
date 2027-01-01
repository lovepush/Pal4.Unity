// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the pictures of people show: hair and fur that grow as strands (actor/hair), and cloth, leather, metal and jewels that take the light in their own way (actor/attire).

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// Part of a picture of a body: left, top, right, bottom in shares. The pictures repeat, so whole numbers do not count.
    public readonly struct BodyArea
    {
        public readonly float Left, Top, Right, Bottom; public BodyArea(float[] a) { Left = a[0]; Top = a[1]; Right = a[2]; Bottom = a[3]; }
        public bool Has(float u, float v) { u -= (float)Math.Floor(u); v -= (float)Math.Floor(v); return u >= Left && u <= Right && v >= Top && v <= Bottom; }
    }

    /// Where strands grow. Painted hair runs down the picture: the roots are above, the tips below. Turn: how much it leans away from that, in degrees. Scalp: this picture is painted on the head itself; it stays as the skin at the roots, while loose sheets of hair are not drawn once strands grow there. A pelt lies on the body and stays as the bare hide below its fur, unless this is false: then it is a loose fringe.
    public sealed class StrandRule { public string Texture; public BodyArea Area; public bool Fur, Scalp; public float Density = 1, Width = 1, Length = 1, Lift = 1, Stiff = 1, Dark = 1, Turn; public readonly List<string> Models = new List<string>(); }

    public sealed class HairFile
    {
        public float Strength = 1; public readonly List<StrandRule> Rules = new List<StrandRule>();
        public List<StrandRule> For(string model) => Rules.FindAll(r => r.Models.Contains(model, StringComparer.OrdinalIgnoreCase));
        /// Throws PackageException with words for the player.
        public static HairFile Parse(string text)
        {
            PackWords w = PackWords.Read(text); w.Only("strength", "hair", "fur"); var f = new HairFile { Strength = w.Number("strength", 1, 0.1f, 2) };
            foreach (string kind in new[] { "hair", "fur" }) foreach (PackWords t in w.Items(kind, 200))
            {
                t.Only("models", "texture", "area", "density", "width", "length", "lift", "stiff", "dark", "turn", "scalp"); var r = new StrandRule { Fur = kind == "fur", Texture = t.Text("texture") ?? throw PackWords.Wrong($"“{kind}”里有一项缺少“texture”"), Area = new BodyArea(t.Area("area")) };
                r.Density = t.Number("density", 1, 0.1f, 4); r.Width = t.Number("width", 1, 0.3f, 4); r.Length = t.Number("length", 1, 0.2f, 4); r.Lift = t.Number("lift", 1, 0, 4); r.Stiff = t.Number("stiff", 1, 0.1f, 10); r.Dark = t.Number("dark", 1, 0.05f, 1); r.Turn = t.Number("turn", 0, -180, 180); r.Scalp = t.Has("scalp") ? t.Flag("scalp") : r.Fur;
                t.List("models", r.Models, 40); if (r.Models.Count == 0) throw PackWords.Wrong($"“{kind}”里有一项缺少“models”"); /* the shader asks no more of each picture (AttireLook.Under) */ foreach (string m in r.Models) if (f.For(m).FindAll(q => q.Texture.Equals(r.Texture, StringComparison.OrdinalIgnoreCase)).Count >= 4) throw PackWords.Wrong($"人物 {m} 的贴图“{r.Texture}”写了四块以上"); f.Rules.Add(r);
            }
            if (f.Rules.Count == 0) throw PackWords.Wrong("缺少“hair”或“fur”"); return f;
        }
    }

    public enum AttireKind { Cloth, Silk, Leather, Metal, Jewel, Skin }
    /// Pick: only the points of the area with this colour count (gold, silver, bright, skin, red); nothing: all.
    public sealed class AttireRule { public string Texture, Pick; public BodyArea Area; public AttireKind Kind; public float Strength = 1; }

    public enum FabricWeave { Linen, Cotton, Twill, Satin }
    /// A picture whose cloth is made with care: which threads it has, how strong the relief of the painting, the threads and the shine are, how thick the threads and how uneven the cloth. Pictures without one keep the plain look.
    public sealed class FabricRule { public string Texture; public FabricWeave Weave; public float Relief = 1, Thread = 1, Shine = 1, Size = 1, Rough = 1; }

    public sealed class AttireFile
    {
        public float Strength = 1; public readonly List<AttireRule> Rules = new List<AttireRule>(); public readonly List<FabricRule> Fabrics = new List<FabricRule>(); static readonly string[] Weaves = Enum.GetNames(typeof(FabricWeave)).Select(k => k.ToLowerInvariant()).ToArray(); static readonly string[] Kinds = Enum.GetNames(typeof(AttireKind)).Select(k => k.ToLowerInvariant()).ToArray(); public static readonly string[] Picks = { "gold", "silver", "bright", "skin", "red" };
        public List<AttireRule> For(string texture) => Rules.FindAll(r => r.Texture.Equals(texture, StringComparison.OrdinalIgnoreCase)); public FabricRule Fabric(string texture) => Fabrics.FindLast(r => r.Texture.Equals(texture, StringComparison.OrdinalIgnoreCase));
        /// Throws PackageException with words for the player.
        public static AttireFile Parse(string text)
        {
            PackWords w = PackWords.Read(text); w.Only("strength", "areas", "fabrics"); var f = new AttireFile { Strength = w.Number("strength", 1, 0.1f, 2) };
            foreach (PackWords t in w.Items("areas", 600))
            {
                t.Only("texture", "area", "kind", "pick", "strength"); int kind = Array.IndexOf(Kinds, t.Text("kind")); if (kind < 0) throw PackWords.Wrong("“areas”里有一项的“kind”不认识；可以写 " + string.Join("、", Kinds)); string pick = t.Text("pick"); if (pick != null && Array.IndexOf(Picks, pick) < 0) throw PackWords.Wrong("“areas”里有一项的“pick”不认识；可以写 " + string.Join("、", Picks));
                f.Rules.Add(new AttireRule { Texture = t.Text("texture") ?? throw PackWords.Wrong("“areas”里有一项缺少“texture”"), Area = new BodyArea(t.Area("area")), Kind = (AttireKind)kind, Pick = pick, Strength = t.Number("strength", 1, 0, 2) });
            }
            foreach (PackWords t in w.Items("fabrics", 200))
            {
                t.Only("texture", "weave", "relief", "thread", "shine", "size", "rough"); int weave = Array.IndexOf(Weaves, t.Text("weave") ?? "cotton"); if (weave < 0) throw PackWords.Wrong("“fabrics”里有一项的“weave”不认识；可以写 " + string.Join("、", Weaves));
                f.Fabrics.Add(new FabricRule { Texture = t.Text("texture") ?? throw PackWords.Wrong("“fabrics”里有一项缺少“texture”"), Weave = (FabricWeave)weave, Relief = t.Number("relief", 1, 0, 3), Thread = t.Number("thread", 1, 0, 3), Shine = t.Number("shine", 1, 0, 3), Size = t.Number("size", 1, 0.3f, 4), Rough = t.Number("rough", 1, 0, 3) });
            }
            if (f.Rules.Count == 0 && f.Fabrics.Count == 0) throw PackWords.Wrong("缺少“areas”"); return f;
        }
        /// Whether a point of a picture has the colour that is asked for.
        public static bool Matches(string pick, byte r, byte g, byte b)
        {
            if (pick == null) return true; int most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b)); float full = most == 0 ? 0 : (most - least) / (float)most;
            switch (pick) { case "gold": return r > 62 && r >= g && g > b && full > 0.24f && g > r * 0.52f; case "silver": return most > 92 && full < 0.24f; case "bright": return most > 118; case "red": return r > 80 && r > g * 1.35f && r > b * 1.2f; default: return r > 84 && r > g && g >= b * 0.92f && full > 0.08f && full < 0.62f; }
        }
    }
}
