// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tells the pictures of people what they show (actor/attire of the packs), so that cloth, silk, leather, metal, jade and skin take the light in their own way (Pal4Attire.hlsl). Whoever no pack knows is dressed in plain cloth. Pictures that a pack lists as fabrics get a relief, threads and a shine of their own (Fabrics.cs, Pal4Fabric.hlsl).

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public static class AttireLook
    {
        static readonly int LookId = Shader.PropertyToID("_Attire"), TexId = Shader.PropertyToID("_AttireTex"), UnderA = Shader.PropertyToID("_UnderA"), UnderB = Shader.PropertyToID("_UnderB"), UnderC = Shader.PropertyToID("_UnderC"), UnderD = Shader.PropertyToID("_UnderD"), WhatId = Shader.PropertyToID("_UnderWhat"), ScalpId = Shader.PropertyToID("_Scalp"), FabricId = Shader.PropertyToID("_Fabric"), MoreId = Shader.PropertyToID("_FabricMore"), ReliefId = Shader.PropertyToID("_FabricTex"), HeroId = Shader.PropertyToID("_Hero"); const string Key = "_PAL4_ATTIRE", Fine = "_PAL4_FABRIC", Party = "_PAL4_HERO"; static readonly Dictionary<string, AttireFile> Files = new Dictionary<string, AttireFile>();
        sealed class Mask { public string Model, Name; public Task<(Image what, Image relief, byte[][] sizes)> Work; public FabricRule Fabric; public Texture2D Picture, Relief; public readonly List<Material> Waiting = new List<Material>(); public float Strength; }
        static readonly Dictionary<string, Mask> Masks = new Dictionary<string, Mask>(StringComparer.OrdinalIgnoreCase); static readonly List<Mask> Running = new List<Mask>(); public static int Made { get; private set; } public static bool Busy => Running.Count > 0;
        internal static Image Picture(string model, string picture) { byte[] b = GameData.Read("palactor.cpk", model + "\\" + picture + ".dds") ?? GameData.Read("palactor.cpk", model + "\\" + picture + ".png") ?? GameData.Read("palactor.cpk", model + "\\" + picture + ".tga"); return b == null ? null : StrandModel.Decode(b); }
        /// What the packs say about the cloth of a picture (tests).
        internal static FabricRule Rule(string picture) { foreach (var (_, path) in Packs.For(PackFiles.Attire)) return AttireFile.Parse(File.ReadAllText(path)).Fabric(picture); return null; }
        /// Dresses one material. Main thread.
        public static void On(Material m, string model, string picture, RwClump body = null)
        {
            if (m == null || !m.HasProperty(LookId)) return; float strength = 0; Mask mask = null; HeroRule hero = Visuals.HeroLight ? Heroes.Of(model) : null;
            if (Visuals.Attire && m.GetFloat("_ZWrite") > 0.5f) foreach (var (pack, path) in Packs.For(PackFiles.Attire)) try
            {
                string k = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!Files.TryGetValue(k, out AttireFile f)) Files[k] = f = AttireFile.Parse(File.ReadAllText(path)); strength = f.Strength; List<AttireRule> rules = f.For(picture); FabricRule fabric = f.Fabric(picture); if (rules.Count == 0 && fabric == null) { /* nobody has looked at it: a little of everything that cloth has */ strength *= 0.6f; break; } k += "|" + model + "|" + picture;
                if (!Masks.TryGetValue(k, out mask)) { Masks[k] = mask = new Mask { Fabric = fabric, Model = model, Name = picture }; bool fine = !Visuals.Thrifty; mask.Work = Task.Run(() => { if (hero != null) Fabrics.Prepare(); Image p = Picture(model, picture); if (p == null) return default; Image relief = fabric == null ? null : Woven(p, picture, body, fine); return (Paint(p, rules), relief, relief == null ? null : Fabrics.Sizes(relief)); }); Running.Add(mask); } break;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Debug.LogWarning($"[{PackFiles.Attire}] {pack.Id}: {e.Message}"); }
            m.SetVector(LookId, new Vector4(strength, 0)); m.SetVector(FabricId, Vector4.zero); /* one of the party: in its own light, the face apart from the rest; where nothing is known about a picture there is nothing to wait for */ m.SetVector(HeroId, new Vector4(hero == null || strength <= 0 ? 0 : 1, 0, hero != null && hero.Face.Equals(picture, StringComparison.OrdinalIgnoreCase) ? 1 : 0, mask == null ? 1 : 0)); m.SetTexture(ReliefId, null); Own(m, model, picture); if (mask != null) { mask.Strength = strength; if (mask.Picture != null) Give(m, mask); else mask.Waiting.Add(m); } Switch(m);
        }
        static readonly System.Threading.SemaphoreSlim Looms = new System.Threading.SemaphoreSlim(Mathf.Clamp(Environment.ProcessorCount / 2, 1, 6)); /// The relief of a picture. Another thread, a few at a time and after the game itself.
        static Image Woven(Image p, string picture, RwClump body, bool fine) { Looms.Wait(); System.Threading.Thread t = System.Threading.Thread.CurrentThread; System.Threading.ThreadPriority was = t.Priority; try { t.Priority = System.Threading.ThreadPriority.BelowNormal; Fabrics.Prepare(); return Fabrics.Relief(p, Fabrics.Corners(body, picture), fine); } finally { t.Priority = was; Looms.Release(); } }
        static void Give(Material m, Mask k) { if (m == null || k.Picture == null) return; m.SetTexture(TexId, k.Picture); m.SetVector(LookId, new Vector4(k.Strength, 1)); Vector4 hero = m.GetVector(HeroId); if (hero.x > 0) { Fabrics.Prepare(); Fabrics.Show(); } if (k.Relief == null) return; FabricRule f = k.Fabric; Fabrics.Show(); if (hero.y < 0.5f) m.SetTexture(ReliefId, k.Relief); m.SetVector(FabricId, new Vector4((int)f.Weave + 1, f.Relief, f.Thread, f.Shine)); m.SetVector(MoreId, new Vector4(f.Size, f.Rough)); }
        /// The relief that belongs to a sharper picture takes the place of the one that is worked out here.
        internal static void Own(Material m, string model, string picture) { if (m == null || !m.HasProperty(HeroId)) return; Texture2D t = Heroes.Of(model) == null ? null : Heroes.Relief(model, picture); Vector4 h = m.GetVector(HeroId); h.y = t == null ? 0 : 1; m.SetVector(HeroId, h); if (t != null) m.SetTexture(ReliefId, t); }
        static void Switch(Material m) { Vector4 k = m.GetVector(LookId), h = m.GetVector(HeroId); bool look = k.x > 0, hero = look && h.x > 0 && (k.y > 0.5f || h.w > 0.5f), fine = !hero && look && m.GetVector(FabricId).x > 0; Set(Party, hero); Set(Fine, fine); Set(Key, !hero && !fine && (look || m.GetVector(UnderA).z > 0)); void Set(string key, bool on) { if (on) m.EnableKeyword(key); else m.DisableKeyword(key); } }
        /// Where the painted hair and fur is (four parts of a picture at most), or none. Loose hair is gone; the head keeps its skin, a pelt its hide and a fringe the beginning of it. Root: the colour of the skin or the hide.
        public static void Under(Material m, List<StrandRule> l, Vector3 root) { if (m == null || !m.HasProperty(UnderA)) return; Vector4 what = Vector4.zero; Vector4 V(int i) { if (l == null || i >= l.Count) return Vector4.zero; what[i] = l[i].Fur ? l[i].Scalp ? 2 : 3 : l[i].Scalp ? 1 : 0; BodyArea a = l[i].Area; return new Vector4(a.Left, a.Top, a.Right, a.Bottom); } m.SetVector(UnderA, V(0)); m.SetVector(UnderB, V(1)); m.SetVector(UnderC, V(2)); m.SetVector(UnderD, V(3)); m.SetVector(WhatId, what); m.SetVector(ScalpId, root); Switch(m); }
        /// Another face or leg of the same body.
        public static void Follow(Material m, Material from, bool picture = false) { if (m == null || from == null || !m.HasProperty(LookId)) return; if (picture && m.mainTexture != from.mainTexture) m.mainTexture = from.mainTexture; m.SetVector(HeroId, from.GetVector(HeroId)); Heroes.SameEyes(m, from); m.SetVector(LookId, from.GetVector(LookId)); m.SetTexture(TexId, from.GetTexture(TexId)); m.SetTexture(ReliefId, from.GetTexture(ReliefId)); m.SetVector(FabricId, from.GetVector(FabricId)); m.SetVector(MoreId, from.GetVector(MoreId)); m.SetVector(UnderA, from.GetVector(UnderA)); m.SetVector(UnderB, from.GetVector(UnderB)); m.SetVector(UnderC, from.GetVector(UnderC)); m.SetVector(UnderD, from.GetVector(UnderD)); m.SetVector(WhatId, from.GetVector(WhatId)); m.SetVector(ScalpId, from.GetVector(ScalpId)); Switch(m); }
        /// How long the longest of these took, in ms (tests).
        internal static double Longest;
        /// Takes over what the other threads have finished, one picture at a time: they are large. True when something has come.
        public static bool Take()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); bool any = false; for (int i = Running.Count - 1; i >= 0 && !any; i--)
            {
                Mask k = Running[i]; if (!k.Work.IsCompleted) continue; Running.RemoveAt(i); any = true; if (k.Work.IsFaulted) Debug.LogWarning("[attire] " + k.Work.Exception.GetBaseException().Message); else if (k.Work.Result.what != null) { Texture2D New(Image o, string name, int smooth, byte[][] sizes = null) { var t = new Texture2D(o.Width, o.Height, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = smooth }; if (sizes == null) t.SetPixelData(o.Rgba, 0); else for (int l = 0; l < sizes.Length; l++) t.SetPixelData(sizes[l], l); t.Apply(sizes == null, true); return t; } k.Picture = New(k.Work.Result.what, "attire", 1); if (k.Work.Result.relief != null) k.Relief = New(k.Work.Result.relief, "relief", 4, k.Work.Result.sizes); Made++; foreach (Material m in k.Waiting) if (m != null && m.GetVector(LookId).x > 0) { Give(m, k); Switch(m); } } k.Waiting.Clear(); k.Work = null;
            }
            if (any) Longest = Math.Max(Longest, clock.Elapsed.TotalMilliseconds); return any;
        }
        /// Half as large as the picture, so that the parts run softly into each other. A later rule counts more than an earlier one.
        public static Image Paint(Image p, List<AttireRule> rules)
        {
            if (p == null) return null; int w = Mathf.Max(1, p.Width / 2), h = Mathf.Max(1, p.Height / 2); var sum = new int[w * h * 4];
            for (int y = 0; y < h * 2 && y < p.Height; y++) for (int x = 0; x < w * 2 && x < p.Width; x++)
            {
                int i = (y * p.Width + x) * 4; float u = (x + 0.5f) / p.Width, v = 1 - (y + 0.5f) / p.Height; byte r = p.Rgba[i], g = p.Rgba[i + 1], b = p.Rgba[i + 2]; AttireRule on = null; for (int k = rules.Count - 1; k >= 0; k--) if (rules[k].Area.Has(u, v) && AttireFile.Matches(rules[k].Pick, r, g, b)) { on = rules[k]; break; }
                if (on == null || on.Kind == AttireKind.Cloth) continue; int s = Mathf.Clamp(Mathf.RoundToInt(on.Strength * 255), 0, 255), d = (y / 2 * w + x / 2) * 4; if (on.Kind == AttireKind.Metal || on.Kind == AttireKind.Jewel) sum[d] += on.Kind == AttireKind.Jewel ? s / 2 : s; if (on.Kind == AttireKind.Silk) sum[d + 1] += s; if (on.Kind == AttireKind.Leather) sum[d + 2] += s; if (on.Kind == AttireKind.Skin || on.Kind == AttireKind.Jewel) sum[d + 3] += on.Kind == AttireKind.Jewel ? s / 2 : s;
            }
            var o = new Image { Width = w, Height = h, Rgba = new byte[sum.Length] }; for (int i = 0; i < sum.Length; i++) o.Rgba[i] = (byte)(sum[i] / 4); return o;
        }
    }
}
