// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The party with the look of a newer game: which bones breathe, look at somebody and swing (actor/hero), and sharper pictures of the same bodies (actor/skins).

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// Something that hangs: the bone it begins with, how softly it hangs (1 as cloth does), and how far each piece may turn away from where the action wants it, in degrees.
    public sealed class HeroSway { public uint Bone; public float Soft = 1, Most = 30; }
    /// One member of the party. Bones by the numbers that the model gives them. The eyes and the ears are parts of the picture of the face. Lids: the same face with closed eyes. Closed: all faces that have them closed.
    public sealed class HeroRule
    {
        public string Model, Face, Lids; public BodyArea Left, Right, Ears; public readonly List<string> Closed = new List<string>(); public uint Chest, Neck, Head, LeftCollar, RightCollar; public readonly List<HeroSway> Sway = new List<HeroSway>();
        /// Pieces of the body that stay as flat as they are when it is made rounder, because something close beneath them would come through in one of the actions: their numbers, with all pieces in the order of their three corners. They count only for a body of so many pieces.
        public int Pieces; public readonly HashSet<int> Straight = new HashSet<int>(); /// Pieces of cloth whose edges stay straight where they run from one bone to the next, or the cloth gets creases when it bends.
        public readonly HashSet<int> Taut = new HashSet<int>();
        public bool Shut(string picture) => picture != null && Closed.Contains(picture, StringComparer.OrdinalIgnoreCase);
    }
    public sealed class HeroFile
    {
        public readonly List<HeroRule> Rules = new List<HeroRule>(); public HeroRule For(string model) => Rules.Find(r => r.Model.Equals(model, StringComparison.OrdinalIgnoreCase));
        static BodyArea Part(PackWords t, string key) => t.Has(key) ? new BodyArea(t.Area(key)) : default;
        /// Throws PackageException with words for the player.
        public static HeroFile Parse(string text)
        {
            PackWords w = PackWords.Read(text); w.Only("heroes"); var f = new HeroFile(); foreach (PackWords t in w.Items("heroes", 40))
            {
                t.Only("model", "face", "left", "right", "ears", "lids", "closed", "chest", "neck", "head", "leftcollar", "rightcollar", "sway", "pieces", "straight", "taut"); uint Bone(string key) => (uint)t.Number(key, 0, 0, 1000000);
                var r = new HeroRule { Model = t.Text("model") ?? throw PackWords.Wrong("“heroes”里有一项缺少“model”"), Face = t.Text("face") ?? throw PackWords.Wrong("“heroes”里有一项缺少“face”"), Lids = t.Text("lids"), Left = Part(t, "left"), Right = Part(t, "right"), Ears = Part(t, "ears"), Chest = Bone("chest"), Neck = Bone("neck"), Head = Bone("head"), LeftCollar = Bone("leftcollar"), RightCollar = Bone("rightcollar") };
                t.List("closed", r.Closed, 40); foreach (PackWords s in t.Items("sway", 60)) { s.Only("bone", "soft", "most"); r.Sway.Add(new HeroSway { Bone = (uint)s.Number("bone", 0, 1, 1000000), Soft = s.Number("soft", 1, 0.05f, 4), Most = s.Number("most", 30, 1, 80) }); }
                r.Pieces = (int)t.Number("pieces", 0, 0, 1000000); void Numbers(string key, HashSet<int> to) { foreach (string s in (t.Text(key) ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { string[] ends = s.Split('-'); if (ends.Length > 2 || !int.TryParse(ends[0], out int from) || !int.TryParse(ends[ends.Length - 1], out int last) || from < 0 || last < from || last >= r.Pieces) throw PackWords.Wrong($"“{key}”里的“{s}”要写成编号或“起-止”，并且小于“pieces”"); for (int i = from; i <= last; i++) to.Add(i); } } Numbers("straight", r.Straight); Numbers("taut", r.Taut);
                if (f.For(r.Model) != null) throw PackWords.Wrong($"人物 {r.Model} 写了两次"); f.Rules.Add(r);
            }
            if (f.Rules.Count == 0) throw PackWords.Wrong("缺少“heroes”"); return f;
        }
    }

    /// A picture of a model in a finer version, and the relief that belongs to it. Both lie beside the list.
    public sealed class HeroPicture { public string Model, Texture, File, Relief; }
    public sealed class HeroPictures
    {
        public readonly List<HeroPicture> All = new List<HeroPicture>(); public HeroPicture For(string model, string texture) => All.Find(p => p.Texture.Equals(texture, StringComparison.OrdinalIgnoreCase) && p.Model.Equals(model, StringComparison.OrdinalIgnoreCase));
        public static HeroPictures Parse(string text)
        {
            PackWords w = PackWords.Read(text); w.Only("pictures"); var f = new HeroPictures(); foreach (PackWords t in w.Items("pictures", 1000))
            {
                t.Only("model", "texture", "file", "relief"); string Lies(string key, bool must) { string s = t.Text(key); if (s == null) return must ? throw PackWords.Wrong($"“pictures”里有一项缺少“{key}”") : (string)null; if (!PackFiles.Inside(s) || !s.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)) throw PackWords.Wrong($"“{key}”要写插件里面的 .dds 文件：{s}"); return s; }
                f.All.Add(new HeroPicture { Model = t.Text("model") ?? throw PackWords.Wrong("“pictures”里有一项缺少“model”"), Texture = t.Text("texture") ?? throw PackWords.Wrong("“pictures”里有一项缺少“texture”"), File = Lies("file", true), Relief = Lies("relief", false) });
            }
            if (f.All.Count == 0) throw PackWords.Wrong("缺少“pictures”"); return f;
        }
    }
}
