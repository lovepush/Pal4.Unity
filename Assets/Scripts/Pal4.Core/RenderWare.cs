// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Ported to C# from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    public sealed class RwMaterial
    {
        public string Texture = "", Mask = "", Lightmap = "";
        public uint Color = 0xffffffff; /* how much of the light from everywhere it takes */ public float Ambient = 1;
        public string[] UvAnims = Array.Empty<string>();
        public string UvAnimKey => UvAnims == null || UvAnims.Length == 0 ? "" : string.Join(",", UvAnims);
    }
    /// Indexed triangles that share a material. Normals, colors and UV layers may be null.
    public sealed class RwMesh
    {
        public Vec3[] Positions, Normals; public uint[] Colors; public Vec2[] Uv0, Uv1;
        public List<KeyValuePair<RwMaterial, List<int>>> Parts = new List<KeyValuePair<RwMaterial, List<int>>>();
        /* the marks of the file: 8 has colours, 16 has directions, 32 takes light, 64 is tinted */ public uint Format; public byte[] BoneIndices; public float[] BoneWeights; public Mat[] InverseBind; // skin only
        public string Hook = ""; public bool Face, Leg; public string FaceTexture = "";
        public Vec3 SphereCenter; public float SphereRadius;
        /// The colour of a corner under the light that the original has everywhere (full, from all sides). What takes light gets it on top of what is painted on it, so one that was never painted is not black. How much it covers stays as painted.
        public uint Lit(int i, RwMaterial m)
        {
            uint c = Colors != null ? Colors[i] : 0xffffffff; if ((Format & 0x20) == 0) return c; uint more = (uint)(Math.Max(0, Math.Min(1, m.Ambient)) * 255 + 0.5f); uint Up(int s) => Math.Min(255, (c >> s & 255) + more) << s; return c & 0xff000000 | Up(0) | Up(8) | Up(16);
        }
        public int TriangleCount { get { int n = 0; foreach (var p in Parts) n += p.Value.Count / 3; return n; } }
    }
    public sealed class RwFrame { public int Parent; public Mat Local; public uint HAnimId = uint.MaxValue; }
    public sealed class RwAtomic { public int Frame, Geometry; public uint Flags; public bool Visible => (Flags & 4) != 0; }
    public sealed class RwClump
    {
        public List<RwFrame> Frames = new List<RwFrame>(); public List<RwMesh> Geometries = new List<RwMesh>(); public List<RwAtomic> Atomics = new List<RwAtomic>();
        public int[] Hierarchy = Array.Empty<int>(); // animation track / bone index -> frame
        public Mat[] WorldFrames(bool rootIdentity = false)
        {
            var w = new Mat[Frames.Count];
            for (int i = 0; i < w.Length; i++)
            {
                Mat local = i == 0 && rootIdentity ? Mat.Identity : Frames[i].Local;
                w[i] = Frames[i].Parent < 0 ? local : w[Frames[i].Parent] * local;
            }
            return w;
        }
        /// Combined RenderWare atomic bounding sphere radius (matches ActorBindSphere / AtomicPositionUpdater).
        public float BindSphereRadius()
        {
            if (Atomics.Count == 0 || Frames.Count == 0) return 0;
            Mat[] world = WorldFrames(); bool first = true; Vec3 c = default; float cr = 0;
            foreach (RwAtomic a in Atomics)
            {
                RwMesh g = Geometries[a.Geometry]; if (g.Hook.Length > 0 || g.SphereRadius <= 0 && g.TriangleCount == 0) continue;
                Vec3 s = world[a.Frame].Point(g.SphereCenter); float sr = Math.Max(0, g.SphereRadius);
                if (first) { c = s; cr = sr; first = false; continue; }
                Vec3 d = s - c; float dist = (float)Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
                if (sr + dist < cr) continue;
                if (cr + dist <= sr || dist <= 1e-6f) { c = s; cr = Math.Max(cr, sr); continue; }
                float rd = sr - cr, inv = 1f / dist;
                c = new Vec3((s.X + c.X + rd * d.X * inv) * 0.5f, (s.Y + c.Y + rd * d.Y * inv) * 0.5f, (s.Z + c.Z + rd * d.Z * inv) * 0.5f);
                cr = (dist + cr + sr) * 0.5f;
            }
            return cr;
        }
    }
    public struct AnimKey { public float Time, X, Y, Z, W; public Vec3 Pos; }
    public sealed class RwAnimation { public float Duration; public List<List<AnimKey>> Tracks = new List<List<AnimKey>>(); }
    public struct RwUvKey { public float Time, U0, U1, U2, U3, U4, U5; }
    /// RenderWare RpUVAnim animation (0x1c0 linear or 0x1c1 param), supporting multi-node evaluation and Unity V-flip mapping.
    public sealed class RwUvAnim
    {
        public string Name = "";
        public uint TypeId;
        public float Duration;
        public int[] NodeToUvChannel = Array.Empty<int>();
        public List<List<RwUvKey>> Tracks = new List<List<RwUvKey>>();

        static void Mul(float a00, float a01, float a10, float a11, float a20, float a21,
                        float b00, float b01, float b10, float b11, float b20, float b21,
                        out float c00, out float c01, out float c10, out float c11, out float c20, out float c21)
        {
            c00 = a00 * b00 + a01 * b10; c01 = a00 * b01 + a01 * b11;
            c10 = a10 * b00 + a11 * b10; c11 = a10 * b01 + a11 * b11;
            c20 = a20 * b00 + a21 * b10 + b20; c21 = a20 * b01 + a21 * b11 + b21;
        }
        /// Evaluates channel 0 (or requested channel) in RenderWare UV space: u' = m00*u + m10*v + m20, v' = m01*u + m11*v + m21.
        public void EvaluateRw(float time, int channel, out float m00, out float m01, out float m10, out float m11, out float m20, out float m21)
        {
            m00 = 1; m01 = 0; m10 = 0; m11 = 1; m20 = 0; m21 = 0;
            if (Duration <= 0 || Tracks.Count == 0) return;
            float t = time;
            if (t < 0) t = t % Duration + Duration;
            if (t > Duration) { t %= Duration; if (t == 0) t = Duration; }
            for (int n = 0; n < Tracks.Count; n++)
            {
                int ch = n < NodeToUvChannel.Length ? NodeToUvChannel[n] : 0;
                if (ch != channel) continue;
                List<RwUvKey> tr = Tracks[n]; if (tr.Count == 0) continue;
                int lo = 0;
                for (int i = 0; i + 1 < tr.Count; i++) { if (tr[i + 1].Time >= t) { lo = i; break; } lo = i; }
                RwUvKey k0 = tr[lo], k1 = lo + 1 < tr.Count ? tr[lo + 1] : k0;
                float dt = k1.Time - k0.Time, f = dt > 1e-6f ? Math.Max(0f, Math.Min(1f, (t - k0.Time) / dt)) : 0f;
                float n00, n01, n10, n11, n20, n21;
                if (TypeId == 0x1c1)
                {
                    float a = k1.U0 - k0.U0;
                    const float Pi = (float)Math.PI, TwoPi = Pi * 2f;
                    while (a < -Pi) a += TwoPi; while (a > Pi) a -= TwoPi;
                    float theta = k0.U0 + a * f;
                    float s0 = k0.U1 + (k1.U1 - k0.U1) * f;
                    float s1 = k0.U2 + (k1.U2 - k0.U2) * f;
                    float skew = k0.U3 + (k1.U3 - k0.U3) * f;
                    float tx = k0.U4 + (k1.U4 - k0.U4) * f;
                    float ty = k0.U5 + (k1.U5 - k0.U5) * f;
                    n00 = s0; n01 = skew; n10 = 0; n11 = s1; n20 = tx; n21 = ty;
                    if (Math.Abs(theta) > 1e-6f)
                    {
                        // Match librw uvAnimParamApplyCB: M * T(-0.5,-0.5) * Rz(theta) * T(0.5,0.5)
                        float cs = (float)Math.Cos(theta), sn = (float)Math.Sin(theta);
                        Mul(n00, n01, n10, n11, n20, n21, 1, 0, 0, 1, -0.5f, -0.5f, out n00, out n01, out n10, out n11, out n20, out n21);
                        Mul(n00, n01, n10, n11, n20, n21, cs, sn, -sn, cs, 0, 0, out n00, out n01, out n10, out n11, out n20, out n21);
                        Mul(n00, n01, n10, n11, n20, n21, 1, 0, 0, 1, 0.5f, 0.5f, out n00, out n01, out n10, out n11, out n20, out n21);
                    }
                }
                else
                {
                    n00 = k0.U0 + (k1.U0 - k0.U0) * f; n01 = k0.U1 + (k1.U1 - k0.U1) * f;
                    n10 = k0.U2 + (k1.U2 - k0.U2) * f; n11 = k0.U3 + (k1.U3 - k0.U3) * f;
                    n20 = k0.U4 + (k1.U4 - k0.U4) * f; n21 = k0.U5 + (k1.U5 - k0.U5) * f;
                }
                // Pre-concatenate node matrix into channel transform (COMBINEPRECONCAT).
                Mul(n00, n01, n10, n11, n20, n21, m00, m01, m10, m11, m20, m21, out m00, out m01, out m10, out m11, out m20, out m21);
            }
        }
        /// Evaluates a list of material animation slots and converts RW UV transform into Unity UV space (v_unity = 1 - v_rw).
        public static void EvaluateUnity(IList<RwUvAnim> anims, float time, out float r0x, out float r0y, out float r0z, out float r1x, out float r1y, out float r1z)
        {
            float m00 = 1, m01 = 0, m10 = 0, m11 = 1, m20 = 0, m21 = 0;
            for (int i = 0; i < anims.Count; i++)
            {
                if (anims[i] == null) continue;
                anims[i].EvaluateRw(time, 0, out float n00, out float n01, out float n10, out float n11, out float n20, out float n21);
                Mul(n00, n01, n10, n11, n20, n21, m00, m01, m10, m11, m20, m21, out m00, out m01, out m10, out m11, out m20, out m21);
            }
            // Conjugation by V -> 1 - V:
            // u' = m00 * u + (-m10) * v + (m10 + m20)
            // v' = (-m01) * u + m11 * v + (1 - m11 - m21)
            r0x = m00; r0y = -m10; r0z = m10 + m20;
            r1x = -m01; r1y = m11; r1z = 1f - m11 - m21;
        }
    }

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
                List<Chunk> parts = Children(b, kids[next++]); ByteReader s = Struct(b, parts); s.U32(); var m = new RwMaterial { Color = s.U32() }; s.U32(); bool textured = s.U32() != 0; if (s.Remaining >= 12) m.Ambient = s.F32();
                foreach (Chunk p in parts)
                {
                    if (p.Id == 6 && textured) { int k = 0; foreach (Chunk t in Children(b, p)) if (t.Id == 2) { if (k == 0) m.Texture = Str(b, t); else if (k == 1) m.Mask = Str(b, t); k++; } }
                    if (p.Id == 3) foreach (Chunk e in Children(b, p))
                    {
                        if (e.Id == 0x120)
                        {   // MatFX: the light map is found by name, as the original material setup does.
                            int at = IndexOf(b, e, "LightingMap"); if (at < 0) continue; int a = at, z = at + 11;
                            while (a > e.Begin && NameChar(b[a - 1])) a--; while (z < e.End && NameChar(b[z])) z++; m.Lightmap = Gbk.Decode(b, a, z - a);
                        }
                        else if (e.Id == 0x135)
                        {   // RpUVAnim material plugin: Struct(0x01) holds uint32 mask + 32-byte name per set bit in bits 0..7.
                            foreach (Chunk sub in Children(b, e)) if (sub.Id == 1 && sub.End - sub.Begin >= 4)
                            {
                                var u = new ByteReader(b, sub.Begin, sub.End); uint mask = u.U32(); var names = new List<string>();
                                for (int slot = 0; slot < 8 && u.Remaining >= 32; slot++)
                                {
                                    if ((mask & (1u << slot)) == 0) continue;
                                    byte[] raw = u.Bytes(32); int len = Array.IndexOf<byte>(raw, 0); if (len < 0) len = 32;
                                    string nm = Gbk.Decode(raw, 0, len); if (nm.Length > 0) names.Add(nm);
                                }
                                if (names.Count > 0) m.UvAnims = names.ToArray();
                                break;
                            }
                        }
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
            List<Chunk> parts = Children(b, gc); ByteReader s = Struct(b, parts); uint flags = s.U32(); int nt = s.Count(), nv = s.Count(), nm = s.Count(1024); var g = new RwMesh { Format = flags };
            if ((flags & 0x01000000) != 0) throw Bad("native geometry");
            if ((flags & 8) != 0) { g.Colors = new uint[nv]; for (int i = 0; i < nv; i++) g.Colors[i] = s.U32(); }
            int uv = (int)(flags >> 16 & 255); if (uv == 0) uv = (flags & 0x80) != 0 ? 2 : (flags & 4) != 0 ? 1 : 0;
            for (int l = 0; l < uv; l++) { var u = new Vec2[nv]; for (int i = 0; i < nv; i++) u[i] = new Vec2(s.F32(), s.F32()); if (l == 0) g.Uv0 = u; else if (l == 1) g.Uv1 = u; }
            s.Need(checked(nt * 8)); int tri = s.Pos; s.Pos += nt * 8;
            for (int m = 0; m < nm; m++)
            {
                s.Need(24); if (m == 0) { g.SphereCenter = s.V3(); g.SphereRadius = s.F32(); } else s.Pos += 16; bool p = s.U32() != 0, n = s.U32() != 0;
                if (p) { if (m == 0) { g.Positions = new Vec3[nv]; for (int i = 0; i < nv; i++) g.Positions[i] = s.V3(); } else { s.Need(nv * 12); s.Pos += nv * 12; } }
                if (n) { if (m == 0) { g.Normals = new Vec3[nv]; for (int i = 0; i < nv; i++) g.Normals[i] = s.V3(); } else { s.Need(nv * 12); s.Pos += nv * 12; } }
            }
            if (g.Positions == null) g.Positions = new Vec3[nv];
            List<RwMaterial> mats = Materials(b, First(parts, 8)); var groups = new Dictionary<int, List<int>>();
            // Stream order is (v1, v0, material, v2). Event volumes carry no materials and use 0xffff.
            if (mats.Count == 0) mats.Add(new RwMaterial());
            for (int i = 0; i < nt; i++) { int q = tri + i * 8; int v1 = b[q] | b[q + 1] << 8, v0 = b[q + 2] | b[q + 3] << 8, m = b[q + 4] | b[q + 5] << 8, v2 = b[q + 6] | b[q + 7] << 8; AddTriangle(g, groups, mats, m == 0xffff ? 0 : m, v0, v1, v2); }
            Mend(g);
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

        /// The butterflies of the game have two parts whose points are no numbers at all. Such parts were never seen; left in, they spoil the bounds of the whole model, and it is not drawn.
        static void Mend(RwMesh g)
        {
            bool Real(Vec3 p) => !float.IsNaN(p.X + p.Y + p.Z) && !float.IsInfinity(p.X + p.Y + p.Z); bool bad = false; foreach (Vec3 p in g.Positions) if (!Real(p)) { bad = true; break; } if (!bad) return;
            foreach (var part in g.Parts) { List<int> l = part.Value, good = new List<int>(l.Count); for (int i = 0; i + 2 < l.Count; i += 3) if (Real(g.Positions[l[i]]) && Real(g.Positions[l[i + 1]]) && Real(g.Positions[l[i + 2]])) { good.Add(l[i]); good.Add(l[i + 1]); good.Add(l[i + 2]); } l.Clear(); l.AddRange(good); }
            for (int i = 0; i < g.Positions.Length; i++) if (!Real(g.Positions[i])) { g.Positions[i] = new Vec3(0, 0, 0); if (g.Normals != null) g.Normals[i] = new Vec3(0, 1, 0); } if (!Real(g.SphereCenter) || float.IsNaN(g.SphereRadius)) { g.SphereCenter = new Vec3(0, 0, 0); g.SphereRadius = 0; }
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
                if (g.Parts.Count > 1) foreach (Chunk p in parts) if (p.Id == 3) foreach (Chunk e in Children(b, p)) if (e.Id == 0x50e) Sort(g, new ByteReader(b, e.Begin, e.End));
                if (s.Remaining != 0) throw Bad("sector size"); if (nt > 0) result.Add(g); sectors--;
            }
            if (tt != triangles || tv != vertices || sectors != 0) throw Bad("world totals"); return result;
        }
        /// Puts the parts into the order in which the original draws them. The file keeps it beside the triangles: for each part the corners it draws.
        static void Sort(RwMesh g, ByteReader r)
        {
            if (r.Remaining < 12) return; bool strip = (r.U32() & 1) != 0; int n = r.Count(65536); r.U32(); var rank = new int[g.Parts.Count]; for (int i = 0; i < rank.Length; i++) rank[i] = int.MaxValue;
            for (int k = 0; k < n && r.Remaining >= 8; k++)
            {
                int many = r.Count(), at; r.U32(); if (r.Remaining < many * 4L) return; var c = new int[many]; for (int i = 0; i < many; i++) c[i] = r.I32();
                for (at = 0; at + 2 < many; at += strip ? 1 : 3) if (c[at] != c[at + 1] && c[at + 1] != c[at + 2] && c[at] != c[at + 2]) break; if (at + 2 >= many) continue;
                for (int p = 0; p < rank.Length; p++) { if (rank[p] != int.MaxValue) continue; List<int> t = g.Parts[p].Value; for (int i = 0; i < t.Count; i += 3) { bool Has(int v) => t[i] == v || t[i + 1] == v || t[i + 2] == v; if (Has(c[at]) && Has(c[at + 1]) && Has(c[at + 2])) { rank[p] = k; break; } } if (rank[p] == k) break; }
            }
            var order = new List<int>(); for (int i = 0; i < rank.Length; i++) order.Add(i); order.Sort((x, y) => rank[x] != rank[y] ? rank[x].CompareTo(rank[y]) : x.CompareTo(y)); var parts = new List<KeyValuePair<RwMaterial, List<int>>>(); foreach (int i in order) parts.Add(g.Parts[i]); g.Parts = parts;
        }
        /// Some walls are stored twice at one spot, once with their light and once without. The original draws one after the other, so only the later one is seen. Gives the triangles that lie under one of a later part: their part, where they begin in it, and the part above.
        public static List<(int part, int at, int above)> Covered(RwMesh g)
        {
            var found = new List<(int, int, int)>(); if (g.Parts.Count < 2) return found; var top = new Dictionary<(int, int, int), int>(); var spots = new Dictionary<(float, float, float), int>(); var spot = new int[g.Positions.Length];
            for (int i = 0; i < spot.Length; i++) { Vec3 p = g.Positions[i]; if (!spots.TryGetValue((p.X, p.Y, p.Z), out spot[i])) spots[(p.X, p.Y, p.Z)] = spot[i] = i; }
            /* the same corners the same way round, wherever it begins */ (int, int, int) Key(List<int> t, int i) { int a = spot[t[i]], b = spot[t[i + 1]], c = spot[t[i + 2]]; return b < a && b <= c ? (b, c, a) : c < a && c < b ? (c, a, b) : (a, b, c); }
            for (int p = g.Parts.Count - 1; p >= 0; p--) { List<int> t = g.Parts[p].Value; for (int i = 0; i + 2 < t.Count; i += 3) if (top.TryGetValue(Key(t, i), out int above) && above > p) found.Add((p, i, above)); for (int i = 0; i + 2 < t.Count; i += 3) { var k = Key(t, i); if (!top.ContainsKey(k)) top[k] = p; } }
            return found;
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

        /// Reads a RenderWare RpUVAnimDictionary (.uva, chunk 0x2b) containing 0x1b animation entries.
        public static Dictionary<string, RwUvAnim> ReadUvAnimDict(byte[] b)
        {
            var dict = new Dictionary<string, RwUvAnim>(StringComparer.OrdinalIgnoreCase);
            if (b == null || b.Length < 12) return dict;
            Chunk root = ReadChunk(b, 0, b.Length); if (root.Id != 0x2b) throw Bad("not a UV anim dictionary");
            List<Chunk> parts = Children(b, root);
            foreach (Chunk c in parts)
            {
                if (c.Id != 0x1b) continue;
                if (c.End - c.Begin < 88) throw Bad("truncated UV animation");
                var s = new ByteReader(b, c.Begin, c.End);
                uint version = s.U32(), typeId = s.U32(); int frames = s.Count(65536); uint flags = s.U32();
                float duration = s.F32(); s.U32(); // reserved
                if (version != 0x100 || typeId != 0x1c0 && typeId != 0x1c1 || frames < 2 || duration <= 0) throw Bad("unsupported UV animation header");
                byte[] nb = s.Bytes(32); int nlen = Array.IndexOf<byte>(nb, 0); if (nlen < 0) nlen = 32;
                string name = Gbk.Decode(nb, 0, nlen);
                var channels = new int[8]; for (int i = 0; i < 8; i++) channels[i] = s.I32();
                s.Need(checked(frames * 32));
                var keys = new RwUvKey[frames]; var prevs = new int[frames];
                for (int i = 0; i < frames; i++)
                {
                    keys[i] = new RwUvKey { Time = s.F32(), U0 = s.F32(), U1 = s.F32(), U2 = s.F32(), U3 = s.F32(), U4 = s.F32(), U5 = s.F32() };
                    prevs[i] = s.I32();
                }
                // Original PAL4 .uva files store uninitialized random values in the initial frame prev pointers;
                // discover node count by finding the first frame whose prev == 0.
                int nodes = 0;
                for (int i = 1; i < frames; i++) if (prevs[i] == 0) { nodes = i; break; }
                if (nodes <= 0 || nodes > 8 || frames < nodes * 2) throw Bad("invalid UV frame topology");
                var anim = new RwUvAnim { Name = name, TypeId = typeId, Duration = duration, NodeToUvChannel = new int[nodes] };
                for (int i = 0; i < nodes; i++) { anim.NodeToUvChannel[i] = channels[i] >= 0 && channels[i] < 2 ? channels[i] : 0; anim.Tracks.Add(new List<RwUvKey> { keys[i] }); }
                var frameNode = new int[frames]; for (int i = 0; i < nodes; i++) frameNode[i] = i;
                for (int i = nodes; i < frames; i++)
                {
                    int p = prevs[i]; if (p < 0 || p >= i) throw Bad("invalid UV frame link");
                    int node = frameNode[p]; frameNode[i] = node; anim.Tracks[node].Add(keys[i]);
                }
                if (name.Length > 0) dict[name] = anim;
            }
            return dict;
        }
    }
}
