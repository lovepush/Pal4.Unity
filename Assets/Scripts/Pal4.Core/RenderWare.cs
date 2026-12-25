// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    public sealed class RwMaterial { public string Texture = "", Mask = "", Lightmap = ""; public uint Color = 0xffffffff; }
    /// Indexed triangles that share a material. Normals, colors and UV layers may be null.
    public sealed class RwMesh
    {
        public Vec3[] Positions, Normals; public uint[] Colors; public Vec2[] Uv0, Uv1;
        public List<KeyValuePair<RwMaterial, List<int>>> Parts = new List<KeyValuePair<RwMaterial, List<int>>>();
        public byte[] BoneIndices; public float[] BoneWeights; public Mat[] InverseBind; // skin only
        public string Hook = ""; public bool Face, Leg; public string FaceTexture = "";
        public int TriangleCount { get { int n = 0; foreach (var p in Parts) n += p.Value.Count / 3; return n; } }
    }
    public sealed class RwFrame { public int Parent; public Mat Local; public uint HAnimId = uint.MaxValue; }
    public sealed class RwAtomic { public int Frame, Geometry; public uint Flags; public bool Visible => (Flags & 4) != 0; }
    public sealed class RwClump
    {
        public List<RwFrame> Frames = new List<RwFrame>(); public List<RwMesh> Geometries = new List<RwMesh>(); public List<RwAtomic> Atomics = new List<RwAtomic>();
        public int[] Hierarchy = Array.Empty<int>(); // animation track / bone index -> frame
        public Mat[] WorldFrames() { var w = new Mat[Frames.Count]; for (int i = 0; i < w.Length; i++) w[i] = Frames[i].Parent < 0 ? Frames[i].Local : w[Frames[i].Parent] * Frames[i].Local; return w; }
    }
    public struct AnimKey { public float Time, X, Y, Z, W; public Vec3 Pos; }
    public sealed class RwAnimation { public float Duration; public List<List<AnimKey>> Tracks = new List<List<AnimKey>>(); }

    public static class RenderWare
    {
        struct Chunk { public uint Id; public int Begin, End; }
        static Exception Bad(string m) => new InvalidDataException("RenderWare: " + m);
        static Chunk ReadChunk(byte[] b, int p, int limit)
        {
            if (limit - p < 12) throw Bad("truncated chunk"); uint size = ByteReader.U32At(b, p + 4);
            if (size > limit - p - 12) throw Bad($"chunk {ByteReader.U32At(b, p):x} at {p} outside parent"); return new Chunk { Id = ByteReader.U32At(b, p), Begin = p + 12, End = p + 12 + (int)size };
        }
        static List<Chunk> Children(byte[] b, Chunk c) { var r = new List<Chunk>(); for (int p = c.Begin; p < c.End;) { Chunk k = ReadChunk(b, p, c.End); r.Add(k); p = k.End; } return r; }
        static Chunk First(List<Chunk> l, uint id) { foreach (Chunk c in l) if (c.Id == id) return c; throw Bad($"chunk {id:x} missing"); }
        static ByteReader Struct(byte[] b, List<Chunk> l) { Chunk c = First(l, 1); return new ByteReader(b, c.Begin, c.End); }
        static string Str(byte[] b, Chunk c) { int e = c.Begin; while (e < c.End && b[e] != 0) e++; return Gbk.Decode(b, c.Begin, e - c.Begin); }

        /// Names may hold blanks and Chinese; the string is bounded by the chunk header before it and the zero after it.
        static bool NameChar(byte c) => c >= 0x20;
        static List<RwMaterial> Materials(byte[] b, Chunk list)
        {
            List<Chunk> kids = Children(b, list); ByteReader h = Struct(b, kids); int n = h.Count(65536), next = 0; var r = new List<RwMaterial>(n);
            for (int i = 0; i < n; i++)
            {
                int reference = h.I32(); if (reference >= 0) { r.Add(r[reference]); continue; }
                while (next < kids.Count && kids[next].Id != 7) next++; if (next >= kids.Count) throw Bad("material missing");
                List<Chunk> parts = Children(b, kids[next++]); ByteReader s = Struct(b, parts); s.U32(); var m = new RwMaterial { Color = s.U32() }; s.U32(); bool textured = s.U32() != 0;
                foreach (Chunk p in parts)
                {
                    if (p.Id == 6 && textured) { int k = 0; foreach (Chunk t in Children(b, p)) if (t.Id == 2) { if (k == 0) m.Texture = Str(b, t); else if (k == 1) m.Mask = Str(b, t); k++; } }
                    if (p.Id == 3) foreach (Chunk e in Children(b, p)) if (e.Id == 0x120)
                    {   // MatFX: the light map is found by name, as the original material setup does.
                        int at = IndexOf(b, e, "LightingMap"); if (at < 0) continue; int a = at, z = at + 11;
                        while (a > e.Begin && NameChar(b[a - 1])) a--; while (z < e.End && NameChar(b[z])) z++; m.Lightmap = Gbk.Decode(b, a, z - a);
                    }
                }
                r.Add(m);
            }
            return r;
        }
        static int IndexOf(byte[] b, Chunk c, string s) { for (int i = c.Begin; i + s.Length <= c.End; i++) { int k = 0; while (k < s.Length && b[i + k] == s[k]) k++; if (k == s.Length) return i; } return -1; }
        static void AddTriangle(RwMesh g, Dictionary<int, List<int>> groups, List<RwMaterial> mats, int m, int a, int b, int c)
        {
            if (m >= mats.Count) throw Bad("triangle material"); int n = g.Positions.Length; if (a >= n || b >= n || c >= n) throw Bad("triangle index");
            if (!groups.TryGetValue(m, out List<int> l)) { groups[m] = l = new List<int>(); g.Parts.Add(new KeyValuePair<RwMaterial, List<int>>(mats[m], l)); }
            l.Add(a); l.Add(b); l.Add(c);
        }

        public static RwClump ReadClump(byte[] b, int start = 0)
        {
            Chunk root = ReadChunk(b, start, b.Length); if (root.Id != 0x10) throw Bad("not a clump"); List<Chunk> kids = Children(b, root); var r = new RwClump();
            List<Chunk> fl = Children(b, First(kids, 0x0e)); ByteReader fs = Struct(b, fl); int frames = fs.Count(65536);
            for (int i = 0; i < frames; i++) { var m = new Mat { Right = fs.V3(), Up = fs.V3(), At = fs.V3(), Pos = fs.V3() }; int parent = fs.I32(); fs.U32(); if (parent < -1 || parent >= i) throw Bad("frame parent"); r.Frames.Add(new RwFrame { Parent = parent, Local = m }); }
            var byId = new Dictionary<uint, int>(); ByteReader tree = null;
            for (int f = 0; f < frames && f + 1 < fl.Count; f++) if (fl[f + 1].Id == 3) foreach (Chunk e in Children(b, fl[f + 1])) if (e.Id == 0x11e && e.End - e.Begin >= 8)
            {
                var a = new ByteReader(b, e.Begin, e.End); a.U32(); uint id = a.U32(); byId[id] = f; r.Frames[f].HAnimId = id;
                if (tree == null && a.Remaining >= 12 && ByteReader.U32At(b, a.Pos) != 0) tree = a;
            }
            if (tree != null) { int n = tree.Count(1024); tree.U32(); tree.U32(); r.Hierarchy = new int[n]; for (int i = 0; i < n; i++) { uint id = tree.U32(); tree.U32(); tree.U32(); if (!byId.TryGetValue(id, out r.Hierarchy[i])) throw Bad("bone id"); } }
            List<Chunk> gl = Children(b, First(kids, 0x1a)); foreach (Chunk g in gl) if (g.Id == 0x0f) r.Geometries.Add(Geometry(b, g, r.Hierarchy.Length));
            foreach (Chunk a in kids) if (a.Id == 0x14) { ByteReader s = Struct(b, Children(b, a)); var at = new RwAtomic { Frame = s.I32(), Geometry = s.I32(), Flags = s.U32() }; if ((uint)at.Frame >= frames || (uint)at.Geometry >= r.Geometries.Count) throw Bad("atomic"); r.Atomics.Add(at); }
            return r;
        }
        static RwMesh Geometry(byte[] b, Chunk gc, int bones)
        {
            List<Chunk> parts = Children(b, gc); ByteReader s = Struct(b, parts); uint flags = s.U32(); int nt = s.Count(), nv = s.Count(), nm = s.Count(1024); var g = new RwMesh();
            if ((flags & 0x01000000) != 0) throw Bad("native geometry");
            if ((flags & 8) != 0) { g.Colors = new uint[nv]; for (int i = 0; i < nv; i++) g.Colors[i] = s.U32(); }
            int uv = (int)(flags >> 16 & 255); if (uv == 0) uv = (flags & 0x80) != 0 ? 2 : (flags & 4) != 0 ? 1 : 0;
            for (int l = 0; l < uv; l++) { var u = new Vec2[nv]; for (int i = 0; i < nv; i++) u[i] = new Vec2(s.F32(), s.F32()); if (l == 0) g.Uv0 = u; else if (l == 1) g.Uv1 = u; }
            s.Need(checked(nt * 8)); int tri = s.Pos; s.Pos += nt * 8;
            for (int m = 0; m < nm; m++)
            {
                s.Need(24); s.Pos += 16; bool p = s.U32() != 0, n = s.U32() != 0;
                if (p) { if (m == 0) { g.Positions = new Vec3[nv]; for (int i = 0; i < nv; i++) g.Positions[i] = s.V3(); } else { s.Need(nv * 12); s.Pos += nv * 12; } }
                if (n) { if (m == 0) { g.Normals = new Vec3[nv]; for (int i = 0; i < nv; i++) g.Normals[i] = s.V3(); } else { s.Need(nv * 12); s.Pos += nv * 12; } }
            }
            if (g.Positions == null) g.Positions = new Vec3[nv];
            List<RwMaterial> mats = Materials(b, First(parts, 8)); var groups = new Dictionary<int, List<int>>();
            // Stream order is (v1, v0, material, v2). Event volumes carry no materials and use 0xffff.
            if (mats.Count == 0) mats.Add(new RwMaterial());
            for (int i = 0; i < nt; i++) { int q = tri + i * 8; int v1 = b[q] | b[q + 1] << 8, v0 = b[q + 2] | b[q + 3] << 8, m = b[q + 4] | b[q + 5] << 8, v2 = b[q + 6] | b[q + 7] << 8; AddTriangle(g, groups, mats, m == 0xffff ? 0 : m, v0, v1, v2); }
            foreach (Chunk p in parts) if (p.Id == 3) foreach (Chunk e in Children(b, p))
            {
                var x = new ByteReader(b, e.Begin, e.End);
                if (e.Id == 0x116 && bones > 0)
                {
                    int bc = x.U8(), used = x.U8(); x.U16(); if (bc > bones) throw Bad("skin bones"); x.Need(used); x.Pos += used; g.BoneIndices = x.Bytes(nv * 4); g.BoneWeights = new float[nv * 4]; for (int i = 0; i < nv * 4; i++) g.BoneWeights[i] = x.F32();
                    g.InverseBind = new Mat[bc]; for (int i = 0; i < bc; i++) { Vec3 R() { var v = x.V3(); x.U32(); return v; } g.InverseBind[i] = new Mat { Right = R(), Up = R(), At = R(), Pos = R() }; }
                }
                else if (e.Id == 0x11f)
                {
                    int n = x.Count(4096); for (int i = 0; i < n; i++) { x.Text(); uint type = x.U32(); int k = x.Count(65536); for (int j = 0; j < k; j++) { if (type == 3) { string t = x.Text(); if (t.StartsWith("hook_", StringComparison.OrdinalIgnoreCase) && t.Length > 5) g.Hook = t.EndsWith("Shape", StringComparison.Ordinal) ? t.Substring(0, t.Length - 5) : t; if (t.StartsWith("LEG", StringComparison.Ordinal) && t.Length > 3) g.Leg = true; if (t.StartsWith("FACE", StringComparison.Ordinal) && t.Length > 4) { g.Face = true; g.FaceTexture = mats[0].Texture; } } else x.U32(); } }
                }
            }
            return g;
        }

        public static List<RwMesh> ReadWorld(byte[] b)
        {
            Chunk root = ReadChunk(b, 0, b.Length); if (root.Id != 0x0b) throw Bad("not a world"); List<Chunk> kids = Children(b, root); ByteReader h = Struct(b, kids);
            h.Pos += 16; int triangles = h.Count(), vertices = h.Count(); h.Count(100000); int sectors = h.Count(100000); h.Pos += 4; uint flags = h.U32();
            List<RwMaterial> mats = Materials(b, First(kids, 8)); var result = new List<RwMesh>(); var stack = new Stack<Chunk>(); foreach (Chunk c in kids) if (c.Id == 9 || c.Id == 10) stack.Push(c);
            int tt = 0, tv = 0;
            while (stack.Count > 0)
            {
                Chunk c = stack.Pop(); List<Chunk> parts = Children(b, c); if (c.Id == 10) { foreach (Chunk p in parts) if (p.Id == 9 || p.Id == 10) stack.Push(p); continue; }
                ByteReader s = Struct(b, parts); int size = s.Remaining, baseMat = s.I32(), nt = s.Count(65535), nv = s.Count(65535); s.Need(32); s.Pos += 32; tt += nt; tv += nv;
                Layout(flags, nv, nt, size, out bool normal, out bool color, out int uv); var g = new RwMesh { Positions = new Vec3[nv] }; for (int i = 0; i < nv; i++) g.Positions[i] = s.V3();
                if (normal) { g.Normals = new Vec3[nv]; for (int i = 0; i < nv; i++) { g.Normals[i] = new Vec3((sbyte)s.U8() / 127f, (sbyte)s.U8() / 127f, (sbyte)s.U8() / 127f); s.U8(); } }
                if (color) { g.Colors = new uint[nv]; for (int i = 0; i < nv; i++) g.Colors[i] = s.U32(); }
                for (int l = 0; l < uv; l++) { var u = new Vec2[nv]; for (int i = 0; i < nv; i++) u[i] = new Vec2(s.F32(), s.F32()); if (l == 0) g.Uv0 = u; else if (l == 1) g.Uv1 = u; }
                var groups = new Dictionary<int, List<int>>(); for (int i = 0; i < nt; i++) { int v0 = s.U16(), v1 = s.U16(), v2 = s.U16(), m = s.U16(); AddTriangle(g, groups, mats, baseMat + m, v0, v1, v2); }
                if (s.Remaining != 0) throw Bad("sector size"); if (nt > 0) result.Add(g); sectors--;
            }
            if (tt != triangles || tv != vertices || sectors != 0) throw Bad("world totals"); return result;
        }
        static void Layout(uint flags, int nv, int nt, int size, out bool normal, out bool color, out int uv)
        {
            bool N = (flags & 0x10) != 0, C = (flags & 8) != 0; int U = (int)(flags >> 16 & 255); if (U == 0) U = (flags & 0x80) != 0 ? 2 : (flags & 4) != 0 ? 1 : 0;
            bool Fits(bool n, bool c, int u) => 44L + (long)nv * (12 + (n ? 4 : 0) + (c ? 4 : 0) + 8 * u) + nt * 8L == size;
            if (Fits(N, C, U)) { normal = N; color = C; uv = U; return; }
            foreach (bool n in new[] { true, false }) foreach (bool c in new[] { true, false }) for (int u = 2; u >= 0; u--) if (Fits(n, c, u)) { normal = n; color = c; uv = u; return; }
            throw Bad("sector layout");
        }

        public static RwAnimation ReadAnimation(byte[] b)
        {
            Chunk root = ReadChunk(b, 0, b.Length); if (root.Id != 0x1b) throw Bad("not an animation"); var s = new ByteReader(b, root.Begin, root.End);
            uint version = s.U32(), type = s.U32(); int n = s.Count(2000000); s.U32(); var r = new RwAnimation { Duration = s.F32() }; if (type != 1 && version != 256) throw Bad("animation type"); s.Need(checked(n * 36)); var track = new int[n];
            for (int i = 0; i < n; i++)
            {
                var k = new AnimKey { Time = s.F32(), X = s.F32(), Y = s.F32(), Z = s.F32(), W = s.F32(), Pos = s.V3() }; int prev = s.I32(), t = r.Tracks.Count;
                if (prev >= 0 && prev % 36 == 0 && prev / 36 < i) t = track[prev / 36]; if (t == r.Tracks.Count) r.Tracks.Add(new List<AnimKey>()); track[i] = t; r.Tracks[t].Add(k);
            }
            foreach (var t in r.Tracks) t.Sort((x, y) => x.Time.CompareTo(y.Time)); return r;
        }
    }
}
