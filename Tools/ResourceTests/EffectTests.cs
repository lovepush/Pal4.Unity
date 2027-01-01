using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Core;

/// What once made things black or effects incomplete: the light on models that were never painted, and everything that an effect names.
static class EffectTests
{
    static readonly HashSet<string> Things = Names("BillBordObject CameraObject ClumpObject CylinderObject DynamicStripObject EffectObject RtkPrtStdAtomicObject SequnceAnimObject Sound3DObject StripObject ThunderObject"), Deeds = Names("ChangeColorTask DecressTask HideobjTask MessageTask PauseEffectTask PlayEffectTask PlaySound3DTask PositionTask RevoluteTask RotateTask RumpShahdowTask ScaleTask ShowobjTask SlowMotionTask StartCameraTask StopCameraTask StopEffectTask TrackTask WobbleTask"), Shapes = Names("圆球体 圆柱体 长方体");
    /* one picture and thirty models (people and creatures the makers stood there to measure by) are named and in no archive; the original leaves them out as well */ const int NoPictures = 1, NoModels = 30;
    static HashSet<string> Names(string s) => new HashSet<string>(s.Split((char)32));
    public static int Run(string root)
    {
        int bad = 0, parts = 0, files = 0, pictures = 0, models = 0, dummies = 0; var gone = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase); void Say(string s) { if (++bad <= 20) Console.WriteLine("  " + s); }
        foreach (string cpk in Directory.GetFiles(root, "*.cpk", SearchOption.AllDirectories).OrderBy(x => x))
        {
            string s = Path.GetFileNameWithoutExtension(cpk).ToLowerInvariant(); if (s.StartsWith("video")) continue; using var a = new CpkArchive(cpk);
            foreach (string f in a.ListFiles().Where(x => x.EndsWith(".dff", StringComparison.OrdinalIgnoreCase)))
            {
                RwClump c; try { c = RenderWare.ReadClump(a.Read(f)); } catch { continue; /* the general test names these */ }
                foreach (RwMesh g in c.Geometries.Where(g => (g.Format & 32) != 0 && g.Colors != null)) foreach (var p in g.Parts)
                    {
                        if (p.Value.Count == 0 || p.Key.Ambient < 0.05f || p.Value.Any(i => (g.Colors[i] & 0xffffff) != 0)) continue; parts++; if (p.Value.Any(i => (g.Lit(i, p.Key) & 0xffffff) == 0)) Say($"{s}:{f}: {p.Key.Texture} takes light and stays black");
                    }
            }
        }
        if (parts == 0) Say("no part that takes light and was never painted: the marks of the models are not read");
        using var e = new CpkArchive(Path.Combine(root, "effect.cpk")); char cut = (char)92;
        bool Picture(string t) { int dot = t.LastIndexOf((char)46); string stem = dot > 0 ? t.Substring(0, dot) : t; return new[] { ".dds", ".png", ".tga" }.Any(x => e.Exists("tex" + cut + stem + x)); }
        void Walk(XmlNode n, string f)
        {
            if (n.Name.EndsWith("Object") && n.Name != "Object" && !Things.Contains(n.Name)) Say($"{f}: unknown thing {n.Name}"); if (n.Name.EndsWith("Task") && !Deeds.Contains(n.Name)) Say($"{f}: unknown deed {n.Name}");
            if (n.Name == "ClumpObject") { string m = n.Text("Attr_Clump_FileName"); if (n.Float("Attr_Dumy") > 0) dummies++; else { models++; if (!e.Exists("clump" + cut + m + ".dff")) gone["model " + m] = f; } }
            else foreach (var p in n.Attributes) if (p.Value is string v && v.Length > 0) { if (p.Key.EndsWith("_Texture")) { pictures++; if (!Picture(v)) gone["picture " + v] = f; } else if (p.Key.EndsWith("EmitterType") && !Shapes.Contains(v)) Say($"{f}: sparks from an unknown shape {v}"); }
            foreach (XmlNode c in n.Children) Walk(c, f);
        }
        foreach (string f in e.ListFiles().Where(x => x.EndsWith(".eft", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".hef", StringComparison.OrdinalIgnoreCase))) { files++; try { Walk(XmlNode.Document(new ByteReader(e.Read(f))), Path.GetFileName(f.Replace(cut, (char)47))); } catch (Exception x) { Say($"{f}: {x.Message}"); } }
        int lostP = gone.Keys.Count(x => x.StartsWith("picture")), lostM = gone.Count - lostP; if (lostP > NoPictures || lostM > NoModels) foreach (var g in gone) Say($"{g.Key} is missing ({g.Value})");
        Console.WriteLine($"{parts} parts that take light and were never painted; {files} effects with {pictures} pictures ({lostP} in no archive), {models} models ({lostM} in no archive) and {dummies} stand-ins; bad {bad}"); return bad == 0 ? 0 : 1;
    }
}
