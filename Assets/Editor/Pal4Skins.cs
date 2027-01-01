// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Packs repainted pictures of the party (actor/skins) for the graphics card: -executeMethod Pal4Skins.Make -mix <folder with PNG files> -to <folder of the pack> -model 101,102 -data <gamedata>. What the list of the pack says about other models stays, and a model whose picture is the same as one of theirs shares it. Such a pack is made from the pictures of the game and belongs to the player: it never goes into the source or the releases.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Pal4.Core;
using Pal4.Game;
using UnityEditor;
using UnityEngine;

public static class Pal4Skins
{
    static string Arg(string name) { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i < 0 || i + 1 >= a.Length ? throw new Exception(name + " is missing") : a[i + 1]; }
    static Texture2D Read(string path, bool plain) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, plain); if (!t.LoadImage(File.ReadAllBytes(path))) throw new Exception(path); return t; }
    static void Write(string path, Color32[] p, int w, int h, bool plain)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, plain); t.SetPixels32(p); t.Apply(true); EditorUtility.CompressTexture(t, TextureFormat.BC7, UnityEditor.TextureCompressionQuality.Normal); byte[] raw = t.GetRawTextureData(); var o = new byte[148 + raw.Length]; void Put(int at, uint v) => BitConverter.GetBytes(v).CopyTo(o, at);
        Encoding.ASCII.GetBytes("DDS ").CopyTo(o, 0); Put(4, 124); Put(8, 0xA1007); Put(12, (uint)h); Put(16, (uint)w); Put(20, (uint)(w * h)); Put(28, (uint)t.mipmapCount); Put(76, 32); Put(80, 4); Encoding.ASCII.GetBytes("DX10").CopyTo(o, 84); Put(108, 0x401008); Put(128, 98); Put(132, 3); Put(140, 1); raw.CopyTo(o, 148); File.WriteAllBytes(path, o); UnityEngine.Object.DestroyImmediate(t); Debug.Log($"[skins] {path} {w}x{h}, {o.Length / 1048576f:0.0} MB");
    }
    static void Soft(Pal4.Core.Image p, float wide)
    {
        int w = p.Width, h = p.Height, r = (int)Math.Ceiling(wide * 2.6f); var k = new float[2 * r + 1]; float all = 0; for (int i = -r; i <= r; i++) all += k[i + r] = Mathf.Exp(-0.5f * i * i / (wide * wide)); for (int turn = 0; turn < 2; turn++) { var o = (byte[])p.Rgba.Clone(); System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) { float s = 0; for (int i = -r; i <= r; i++) { int u = turn == 0 ? Math.Clamp(x + i, 0, w - 1) : x, v = turn == 0 ? y : Math.Clamp(y + i, 0, h - 1); s += k[i + r] * p.Rgba[(v * w + u) * 4 + c]; } o[(y * w + x) * 4 + c] = (byte)(s / all + 0.5f); } }); p.Rgba = o; }
    }
    public static void Make()
    {
        try
        {
            string mix = Arg("-mix"), to = Arg("-to"), list = Path.Combine(to, "skins.json"); string[] models = Arg("-model").Split((char)44); using var cpk = new CpkArchive(Path.Combine(Arg("-data"), "palactor.cpk")); AttireFile attire = AttireFile.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "packs/base-attire/attire.json"))); var all = File.Exists(list) ? HeroPictures.Parse(File.ReadAllText(list)).All : new List<HeroPicture>(); all.RemoveAll(p => Array.IndexOf(models, p.Model) >= 0);
            foreach (string model in models) foreach (string f in Directory.GetFiles(mix, model + "_*.png"))
            {
                Directory.CreateDirectory(Path.Combine(to, model));
                string name = Path.GetFileNameWithoutExtension(f); if (name.EndsWith("_relief")) continue; Texture2D t = Read(f, false); Color32[] p = t.GetPixels32(); int w = t.width, h = t.height; Write(Path.Combine(to, model, name + ".dds"), p, w, h, false); UnityEngine.Object.DestroyImmediate(t); string relief = Path.Combine(mix, name + "_relief.png"); bool any = false;
                if (File.Exists(relief)) { Texture2D r = Read(relief, true); Write(Path.Combine(to, model, name + "_relief.dds"), r.GetPixels32(), r.width, r.height, true); UnityEngine.Object.DestroyImmediate(r); any = true; }
                else if (attire.Fabric(name) != null)
                {
                    int w2 = w / 2, h2 = h / 2; var half = new Pal4.Core.Image { Width = w2, Height = h2, Rgba = new byte[w2 * h2 * 4] }; for (int y = 0; y < h2; y++) for (int x = 0; x < w2; x++) { Color32 a = p[2 * y * w + 2 * x], b = p[2 * y * w + 2 * x + 1], c = p[(2 * y + 1) * w + 2 * x], d = p[(2 * y + 1) * w + 2 * x + 1]; for (int k = 0; k < 4; k++) half.Rgba[(y * w2 + x) * 4 + k] = (byte)((a[k] + b[k] + c[k] + d[k] + 2) / 4); }
                    /* folds and seams stand out; the threads that are painted do not: those of the cloth lie on the body as it is */ Soft(half, 1.9f); Pal4.Core.Image q = Fabrics.Relief(half, Fabrics.Corners(RenderWare.ReadClump(cpk.Read(model + "\\" + model + ".dff")), name), true); var s = new Color32[q.Width * q.Height]; for (int i = 0; i < s.Length; i++) s[i] = new Color32(q.Rgba[i * 4], q.Rgba[i * 4 + 1], q.Rgba[i * 4 + 2], q.Rgba[i * 4 + 3]); Write(Path.Combine(to, model, name + "_relief.dds"), s, q.Width, q.Height, true); any = true;
                }
                all.Add(new HeroPicture { Model = model, Texture = name, File = $"{model}/{name}.dds", Relief = any ? $"{model}/{name}_relief.dds" : null });
            }
            /* one face for two suits of clothes */ foreach (string model in models) foreach (string f in cpk.ListFiles()) { if (!f.StartsWith(model + "\\", StringComparison.OrdinalIgnoreCase) || !f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue; string name = Path.GetFileNameWithoutExtension(f); if (!name.StartsWith(model) || attire.Fabric(name) != null || all.Exists(p => p.Model == model && p.Texture == name)) continue; byte[] own = cpk.Read(f); HeroPicture same = all.Find(p => p.Model != model && p.Texture == p.Model + name.Substring(model.Length) && own.AsSpan().SequenceEqual(cpk.Read(p.Model + "\\" + p.Texture + ".png"))); if (same != null) { all.Add(new HeroPicture { Model = model, Texture = name, File = same.File, Relief = same.Relief }); Debug.Log($"[skins] {name} is {same.Texture}"); } }
            all.Sort((a, b) => a.Model == b.Model ? string.CompareOrdinal(a.Texture, b.Texture) : string.CompareOrdinal(a.Model, b.Model)); var lines = all.ConvertAll(p => $"    {{ \"model\": \"{p.Model}\", \"texture\": \"{p.Texture}\", \"file\": \"{p.File}\"{(p.Relief == null ? "" : $", \"relief\": \"{p.Relief}\"")} }}");
            File.WriteAllText(list, "{\n  \"pictures\": [\n" + string.Join(",\n", lines) + "\n  ]\n}\n"); Debug.Log("[skins] done, " + lines.Count);
        }
        catch (Exception e) { Debug.LogError("[skins] " + e); EditorApplication.Exit(1); }
    }
}
