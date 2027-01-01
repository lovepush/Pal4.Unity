// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    public sealed class XmlNode
    {
        public string Name = ""; public Dictionary<string, object> Attributes = new Dictionary<string, object>(); public List<XmlNode> Children = new List<XmlNode>();
        public XmlNode Child(string n) { foreach (XmlNode c in Children) if (c.Name == n) return c; return null; }
        public string Text(string k, string d = "") => Attributes.TryGetValue(k, out object v) && v is string s ? s : d;
        public float Float(string k, float d = 0) { if (!Attributes.TryGetValue(k, out object v)) return d; if (v is float f) return f; if (v is int i) return i; if (v is sbyte c) return c; return v is string s && float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : d; }
        public static XmlNode Read(ByteReader r, int depth = 0)
        {
            if (depth > 64) throw new InvalidDataException("XML depth"); var n = new XmlNode { Name = Raw(r) };
            for (int c = r.Count(); c > 0; c--)
            {
                uint type = r.U32(); string k = Raw(r); object v = null;
                switch (type) { case 0: v = (sbyte)r.U8(); break; case 1: v = r.I32(); break; case 2: v = r.F32(); break; case 3: v = Raw(r); break; case 4: v = r.Bytes(r.Count()); break; default: throw new InvalidDataException("XML attribute type " + type); }
                n.Attributes[k] = v;
            }
            for (int c = r.Count(); c > 0; c--) n.Children.Add(Read(r, depth + 1)); return n;
        }
        public static XmlNode Document(ByteReader r) { uint major = r.U32(), minor = r.U32(); if (major > 1 || major == 1 && minor > 1) throw new InvalidDataException($"XML version {major}.{minor} at {r.Pos - 8}"); return Read(r); }
        static string Raw(ByteReader r) => r.Text();
    }
    public sealed class SceneObject { public uint Type; public string Name, Directory, Model, Variant, Script; public Vec3 Position, Rotation; public uint[] Flags = new uint[4]; public XmlNode Config; public float Scale => Config.Float("PAL4-GameObject-object-scale", 1); }
    public sealed class SceneNpc
    {
        public string Name, Resource, Script; public Vec3 Position, Rotation; public uint[] Flags = new uint[3]; public XmlNode Behavior, Cache;
        public string DefaultAction { get { XmlNode c = Cache.Child("NPCINFO_BufferCache_Attr"); return c == null ? "" : c.Text("NPCINFO_BufferCache_Attr_defaultAct", "C01"); } }
    }
    public sealed class SceneMonster { public string Name, Resource; public Vec3 Position, Rotation; public uint[] Fields = new uint[5], Values; public XmlNode Behavior, Cache; }
    /// Type 0 blocks movement, 1 is a walk-in trigger, 4 blocks the camera, 5 is a confirm-key machine.
    public sealed class SceneEvent { public string Name, Effect, World, Scene, Script; public uint Shape, Type; public uint[] EffectFields = new uint[2]; public List<Vec3> Points = new List<Vec3>(); public RwClump Clump; }
    public sealed class ScenePath { public string Name = ""; public uint GridMarker; public float Radius; public byte Loop; public List<Vec3> Points = new List<Vec3>(); }
    public sealed class SceneCamera
    {
        public string Name; public Vec3 LookAt; public float Pitch, Yaw, Roll, Distance, Duration; public uint Turn, EyeAnchored, Mode; public XmlNode Config;
        public bool HasEye => Config.Child("SCLD_Extend") != null; Vec3 V(string k) { XmlNode c = Config.Child("SCLD_Extend"); return new Vec3(c.Float(k + "_x"), c.Float(k + "_y"), c.Float(k + "_z")); }
        public Vec3 ExtendEye => V("SCLD_Extend_eye"); public Vec3 ExtendLookAt => V("SCLD_Extend_lookat");
    }

    /// The fog of a place, 21 bytes: whether there is any, its colour, how it grows, where it begins and ends, how dense it is.
    public sealed class SceneFog
    {
        /* 1 with e, 2 with e and the square of the depth, 3 evenly from the start to the end */ public int Kind; public byte R, G, B; public float Start, End, Density;
        /// How much of a thing is left at this depth.
        public float Left(float z) { double l = Kind == 3 ? 1 - (z - (double)Start) / Math.Max(End - Start, 0.01) : Math.Exp(-(Kind == 2 ? (double)Density * z * (Density * z) : (double)Density * z)); return (float)Math.Min(1, Math.Max(0, l)); }
        /// Nothing where the original has no fog: there is no record, or it is switched off.
        public static SceneFog Read(byte[] b)
        {
            if (b == null) return null; if (b.Length < 21) throw new InvalidDataException($"fog: {b.Length} bytes"); if (b[0] == 0) return null; var r = new ByteReader(b) { Pos = 5 }; uint kind = r.U32(); var f = new SceneFog { Kind = (int)kind, B = b[1], G = b[2], R = b[3], Start = r.F32(), End = r.F32(), Density = r.F32() };
            if (kind < 1 || kind > 3 || float.IsNaN(f.Start + f.End + f.Density) || float.IsInfinity(f.Start + f.End + f.Density)) throw new InvalidDataException($"fog of kind {kind}, {f.Start} to {f.End}, {f.Density}"); return f;
        }
        public override string ToString() => FormattableString.Invariant($"fog of kind {Kind}, colour {R},{G},{B}, from {Start:0} to {End:0}, {Density:0.######}");
    }

    public static class SceneData
    {
        static void End(ByteReader r, string what) { if (r.Remaining != 0) throw new InvalidDataException($"{what}: {r.Remaining} trailing bytes"); }
        public static List<SceneObject> Objects(byte[] b)
        {
            var r = new ByteReader(b); int n = r.Count(10000); var types = new uint[n]; for (int i = 0; i < n; i++) types[i] = r.U32(); var l = new List<SceneObject>();
            foreach (uint t in types) { var o = new SceneObject { Type = t, Name = r.Text(), Directory = r.Text(), Model = r.Text(), Variant = r.Text(), Position = r.V3(), Rotation = r.V3(), Script = r.Text() }; for (int i = 0; i < 4; i++) o.Flags[i] = r.U32(); o.Config = XmlNode.Document(r); l.Add(o); }
            End(r, "gob"); return l;
        }
        public static List<SceneNpc> Npcs(byte[] b)
        {
            var r = new ByteReader(b); var l = new List<SceneNpc>();
            for (int n = r.Count(10000); n > 0; n--) { var o = new SceneNpc { Name = r.Text(), Resource = r.Text(), Script = r.Text(), Position = r.V3(), Rotation = r.V3() }; for (int i = 0; i < 3; i++) o.Flags[i] = r.U32(); o.Behavior = XmlNode.Document(r); o.Cache = XmlNode.Document(r); l.Add(o); }
            End(r, "npc"); return l;
        }
        public static List<SceneMonster> Monsters(byte[] b)
        {
            var r = new ByteReader(b); var l = new List<SceneMonster>();
            for (int n = r.Count(10000); n > 0; n--) { var o = new SceneMonster { Name = r.Text(), Resource = r.Text(), Position = r.V3(), Rotation = r.V3() }; for (int i = 0; i < 5; i++) o.Fields[i] = r.U32(); o.Values = new uint[o.Fields[4]]; for (int i = 0; i < o.Values.Length; i++) o.Values[i] = r.U32(); o.Behavior = XmlNode.Document(r); o.Cache = XmlNode.Document(r); l.Add(o); }
            End(r, "mst"); return l;
        }
        public static List<ScenePath> Paths(byte[] b)
        {
            var r = new ByteReader(b); var l = new List<ScenePath>();
            for (int n = r.Count(10000); n > 0; n--)
            {
                var p = new ScenePath { Name = r.Text(), GridMarker = r.U32() };
                if (p.GridMarker != 0)
                {
                    p.Radius = r.F32(); p.Loop = r.U8();
                    int c = r.Count(100000); for (int i = 0; i < c; i++) p.Points.Add(r.V3());
                }
                l.Add(p);
            }
            End(r, "pwy"); return l;
        }
        public static List<SceneCamera> Cameras(byte[] b) { try { return Cameras(b, false); } catch (InvalidDataException) { return Cameras(b, true); } }
        // Two files of the original data keep an older record without the anchor fields and the XML part.
        static List<SceneCamera> Cameras(byte[] b, bool old)
        {
            var r = new ByteReader(b); var l = new List<SceneCamera>();
            for (int n = r.Count(10000); n > 0; n--)
            {
                var c = new SceneCamera { Name = r.Text(), LookAt = r.V3(), Pitch = r.F32(), Yaw = r.F32(), Roll = r.F32(), Turn = r.U32() };
                if (old) { c.Distance = r.F32(); c.Duration = r.F32(); c.Mode = r.U32(); r.U32(); c.Config = new XmlNode(); }
                else { r.U32(); c.Distance = r.F32(); c.EyeAnchored = r.U32(); c.Duration = r.F32(); c.Mode = r.U32(); r.U32(); c.Config = XmlNode.Document(r); }
                l.Add(c);
            }
            End(r, "cam"); return l;
        }
        public static List<SceneEvent> Events(byte[] b)
        {
            var r = new ByteReader(b); var l = new List<SceneEvent>();
            for (int n = r.Count(10000); n > 0; n--)
            {
                var e = new SceneEvent { Name = r.Text(), Shape = r.U32(), Type = r.U32(), Effect = r.Text() }; e.EffectFields[0] = r.U32(); e.EffectFields[1] = r.U32(); e.World = r.Text(); e.Scene = r.Text(); e.Script = r.Text();
                int props = r.Count(100000); for (int i = 0; i < props; i++) { e.Points.Add(r.V3()); r.Need(68); r.Pos += 68; } r.U32(); r.U32();
                if (r.Remaining >= 12 && ByteReader.U32At(b, r.Pos) == 0x10) e.Clump = EventClump(r); l.Add(e);
            }
            End(r, "evf"); return l;
        }
        // Event atomics keep the declared length of plugins whose payload was never written.
        // Recognise the known bare header sequences and rebuild a well-formed clump.
        static RwClump EventClump(ByteReader r)
        {
            byte[] b = r.Data; int p = r.Pos; uint ver = ByteReader.U32At(b, p + 8); p += 12; var tmp = new MemoryStream();
            void Copy(int from, int len) => tmp.Write(b, from, len); void W(uint v) => tmp.Write(BitConverter.GetBytes(v), 0, 4); int Len(int at) => checked((int)ByteReader.U32At(b, at + 4));
            uint atomics = ByteReader.U32At(b, p + 12); for (int i = 0; i < 3; i++) { int n = 12 + Len(p); if (p + n > r.End) throw new InvalidDataException("event clump"); Copy(p, n); p += n; } // struct, frames, geometries
            for (uint i = 0; i < atomics; i++)
            {
                if (ByteReader.U32At(b, p) != 0x14) throw new InvalidDataException("event atomic"); int st = p + 12, sl = 12 + Len(st); W(0x14); W((uint)(sl + 12)); W(ver); Copy(st, sl); W(3); W(0); W(ver);
                int ext = st + sl; if (ByteReader.U32At(b, ext) != 3) throw new InvalidDataException("event extension"); int el = Len(ext), bare = 0; foreach (int[] lengths in BarePlugins) if (IsBare(b, ext + 12, r.End, ver, lengths)) { bare = lengths.Length; break; }
                int q = ext + 12 + (bare > 0 ? bare * 12 : el); if (q > r.End) throw new InvalidDataException("event extension size");
                p = q;
            }
            if (p + 12 <= r.End && ByteReader.U32At(b, p) == 3 && ByteReader.U32At(b, p + 8) == ver) p += 12 + Len(p);
            r.Pos = p; byte[] inner = tmp.ToArray(); var all = new MemoryStream(); all.Write(BitConverter.GetBytes(0x10u), 0, 4); all.Write(BitConverter.GetBytes((uint)inner.Length), 0, 4); all.Write(BitConverter.GetBytes(ver), 0, 4); all.Write(inner, 0, inner.Length);
            return RenderWare.ReadClump(all.ToArray());
        }
        static readonly int[][] BarePlugins = { new[] { 12, 12, 8, 12 }, new[] { 12, 8, 4 }, new[] { 12, 12, 4 }, new[] { 8, 8 } };
        static bool IsBare(byte[] b, int at, int end, uint ver, int[] lengths)
        {
            if (at + lengths.Length * 12 > end) return false;
            foreach (int n in lengths) { if (ByteReader.U32At(b, at + 4) != n || ByteReader.U32At(b, at + 8) != ver) return false; at += 12; }
            return true;
        }
    }
}
