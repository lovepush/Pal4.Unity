// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The party with the look of a newer game. Which members, and what of them moves, is told by packs (actor/hero); sharper pictures of their skin and clothes come from packs of the player (actor/skins). Their rounder bodies are worked out in HeroShape.cs, their light in HeroLamp.cs, and what moves by itself in HeroLife.cs. Each of the four has a switch, and without it everything is as it was.

using System;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using Unity.Collections;
using UnityEngine;

namespace Pal4.Game
{
    public static class Heroes
    {
        static readonly int LeftId = Shader.PropertyToID("_EyeA"), RightId = Shader.PropertyToID("_EyeB"), EarId = Shader.PropertyToID("_Ears"), LidId = Shader.PropertyToID("_LidTex"), GazeId = Shader.PropertyToID("_Gaze"); static readonly Dictionary<string, HeroFile> Files = new Dictionary<string, HeroFile>(); static readonly Dictionary<string, HeroRule> Known = new Dictionary<string, HeroRule>(StringComparer.OrdinalIgnoreCase); static readonly Dictionary<string, HeroPictures> Lists = new Dictionary<string, HeroPictures>();
        /// What is known about a model, or null: then it stays as it is. Asked often, so the answers are kept until the packs change.
        public static HeroRule Of(string model)
        {
            if (string.IsNullOrEmpty(model) || !Visuals.Enhanced) return null; if (Known.TryGetValue(model, out HeroRule r)) return r; foreach (var (pack, path) in Packs.For(PackFiles.Hero)) try { string k = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!Files.TryGetValue(k, out HeroFile f)) Files[k] = f = HeroFile.Parse(File.ReadAllText(path)); r = f.For(model); if (r != null) break; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Debug.LogWarning($"[{PackFiles.Hero}] {pack.Id}: {e.Message}"); } return Known[model] = r;
        }
        /// The packs have changed.
        public static void Forget() { Known.Clear(); Found.Clear(); }

        // ---- sharper pictures
        sealed class Fine { public string Color, Relief; public Texture2D ColorMap, ReliefMap; public bool Read; } static readonly Dictionary<string, Fine> Found = new Dictionary<string, Fine>(StringComparer.OrdinalIgnoreCase); static readonly Dictionary<string, Texture2D> Loaded = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase); /* for the tests */ public static int Shown => Loaded.Count; internal static double Longest;
        static Fine Look(string model, string picture)
        {
            if (!Visuals.HeroSkin || string.IsNullOrEmpty(picture) || !SystemInfo.SupportsTextureFormat(TextureFormat.BC7)) return null; string key = model + "|" + picture; if (Found.TryGetValue(key, out Fine f)) return f; foreach (var (pack, path) in Packs.For(PackFiles.Skins)) try { string k = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!Lists.TryGetValue(k, out HeroPictures l)) Lists[k] = l = HeroPictures.Parse(File.ReadAllText(path)); HeroPicture p = l.For(model, picture); if (p == null) continue; string home = Path.GetDirectoryName(path); f = new Fine { Color = Path.Combine(home, p.File), Relief = p.Relief == null ? null : Path.Combine(home, p.Relief) }; break; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Debug.LogWarning($"[{PackFiles.Skins}] {pack.Id}: {e.Message}"); } return Found[key] = f;
        }
        static Fine Get(string model, string picture) { Fine f = Look(model, picture); if (f == null) return null; if (!f.Read) { f.Read = true; f.ColorMap = Load(f.Color, false); f.ReliefMap = f.Relief == null ? null : Load(f.Relief, true); } return f; }
        /// The finer picture, or null.
        public static Texture2D Color(string model, string picture) => Get(model, picture)?.ColorMap; public static Texture2D Relief(string model, string picture) => Get(model, picture)?.ReliefMap;
        /// Blocks as the graphics card takes them, with all smaller sizes. The rows run upwards, as Unity keeps them.
        static Texture2D Load(string path, bool plain)
        {
            if (Loaded.TryGetValue(path, out Texture2D t) && t != null) return t; var clock = System.Diagnostics.Stopwatch.StartNew(); try
            {
                byte[] b = File.ReadAllBytes(path); const int Head = 148; if (b.Length < Head || b[0] != 68 || b[1] != 68 || b[2] != 83 || BitConverter.ToInt32(b, 128) != 98) throw new IOException("not a picture in BC7"); int h = BitConverter.ToInt32(b, 12), w = BitConverter.ToInt32(b, 16), sizes = BitConverter.ToInt32(b, 28); if (w < 4 || h < 4 || w > 8192 || h > 8192 || sizes < 1 || sizes > 14) throw new IOException("odd size");
                t = new Texture2D(w, h, TextureFormat.BC7, sizes, plain) { name = Path.GetFileNameWithoutExtension(path), wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = Mathf.Max(4, Options.Slant) }; using (var raw = new NativeArray<byte>(b.Length - Head, Allocator.Temp, NativeArrayOptions.UninitializedMemory)) { NativeArray<byte>.Copy(b, Head, raw, 0, raw.Length); t.LoadRawTextureData(raw); } t.Apply(false, true); Longest = Math.Max(Longest, clock.Elapsed.TotalMilliseconds); return Loaded[path] = t;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is UnityException) { Debug.LogWarning($"[{PackFiles.Skins}] {Path.GetFileName(path)}: {e.Message}"); if (t != null) UnityEngine.Object.Destroy(t); return null; }
        }
        /// Shows the finer picture on a material, or the one of the original again.
        public static void Paint(Material m, string cpk, string dir, string model, string picture) { if (m == null) return; Texture t = Of(model) == null ? null : Color(model, picture); if (t == null) t = Textures.Get(cpk, dir, picture)?.Texture; if (t != null && m.mainTexture != t) m.mainTexture = t; }

        // ---- eyes
        static Vector4 V(BodyArea a) => new Vector4(a.Left, a.Top, a.Right, a.Bottom);
        /// Tells the material of a face where its eyes and ears are.
        public static void Eyes(Material m, string model, string picture)
        {
            if (m == null || !m.HasProperty(LeftId)) return; HeroRule r = Visuals.HeroLight ? Of(model) : null; if (r == null || !r.Face.Equals(picture, StringComparison.OrdinalIgnoreCase)) { m.SetVector(LeftId, Vector4.zero); m.SetVector(RightId, Vector4.zero); m.SetVector(EarId, Vector4.zero); return; }
            m.SetVector(LeftId, V(r.Left)); m.SetVector(RightId, V(r.Right)); m.SetVector(EarId, V(r.Ears)); if (r.Lids != null) { Texture lids = Color(model, r.Lids); if (lids == null) lids = Textures.Get("palactor.cpk", model + "\\", r.Lids)?.Texture; if (lids != null) m.SetTexture(LidId, lids); }
        }
        /// Another face or a faded copy has the same eyes.
        public static void SameEyes(Material m, Material from) { m.SetVector(LeftId, from.GetVector(LeftId)); m.SetVector(RightId, from.GetVector(RightId)); m.SetVector(EarId, from.GetVector(EarId)); m.SetTexture(LidId, from.GetTexture(LidId)); }
        /// xy: where the eyes look to, -1 to 1; shut: how far the lids are down; awake: there is an eye to be seen in this face at all.
        public static void Gaze(Material m, Vector2 to, float shut, bool awake) { if (m != null && m.HasProperty(GazeId)) m.SetVector(GazeId, new Vector4(to.x, to.y, shut, awake ? 1 : 0)); }
    }
}
