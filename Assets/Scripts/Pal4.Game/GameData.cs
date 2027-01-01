// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// Read-only access to the player's own PAL4 data directory (the one that holds script.cpk).
    public static class GameData
    {
        public static string Root { get; private set; }
        static Dictionary<string, string> _files; static readonly ConcurrentDictionary<string, CpkArchive> Archives = new ConcurrentDictionary<string, CpkArchive>();
        public static string First;
        public static List<string> Candidates()
        {
            var l = new List<string>(); if (First != null) l.Add(First); if (Array.IndexOf(Environment.GetCommandLineArgs(), "-firststart") >= 0) return l; /* a test of the first start sees no data but the imported one */ string[] a = Environment.GetCommandLineArgs(); for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-data") l.Add(a[i + 1]);
            foreach (string d in new[] { Application.persistentDataPath, Path.GetDirectoryName(Application.dataPath) ?? "." }) { try { string t = Path.Combine(d, "data_path.txt"); if (File.Exists(t)) l.Add(File.ReadAllText(t).Trim()); } catch (Exception) { } l.Add(Path.Combine(d, "PAL4")); l.Add(d); }
            return l;
        }
        public static bool Open()
        {
            foreach (string c in Candidates()) foreach (string d in new[] { c, Path.Combine(c, "gamedata") })
            {
                try { if (!Directory.Exists(d) || !File.Exists(Path.Combine(d, "script.cpk"))) continue; } catch (Exception) { continue; }
                Root = Path.GetFullPath(d); _files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string f in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)) _files[f.Substring(Root.Length + 1).Replace('\\', '/')] = f;
                return true;
            }
            return false;
        }
        /// Absolute path of a loose file, or null.
        public static string Loose(string relative) => /* questions are asked before there is any data */ _files != null && _files.TryGetValue(relative.Replace('\\', '/'), out string f) ? f : null;
        public static CpkArchive Archive(string relative)
        {
            relative = relative.Replace('\\', '/').ToLowerInvariant(); if (Archives.TryGetValue(relative, out CpkArchive a)) return a; string f = Loose(relative); if (f == null) return null;
            lock (Archives) return Archives.GetOrAdd(relative, _ => new CpkArchive(f));
        }
        public static bool Has(string cpk, string member) { CpkArchive a = Archive(cpk); return a != null && a.Exists(member); }
        public static byte[] Read(string cpk, string member) { CpkArchive a = Archive(cpk); return a?.TryRead(member); /* the archive guards its own file; unpacking goes on side by side */ }
        /// "gamedata\PALObject\OJ29\" -> palobject.cpk + "OJ29\"; "gamedata\PALWorld\Q01\Q01\" -> PALWorld/Q01.cpk + "Q01\".
        public static void Split(string directory, out string cpk, out string inside)
        {
            string[] p = directory.Replace('/', '\\').Trim('\\').Split('\\'); int i = p.Length > 0 && p[0].Equals("gamedata", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            if (i < p.Length && p[i].Equals("PALWorld", StringComparison.OrdinalIgnoreCase) && i + 1 < p.Length) { cpk = "PALWorld/" + p[i + 1] + ".cpk"; i += 2; } else { cpk = (i < p.Length ? p[i] : "") + ".cpk"; i++; }
            inside = i < p.Length ? string.Join("\\", p, i, p.Length - i) + "\\" : "";
        }
    }

    public sealed class LoadedTexture
    {
        public Texture2D Texture; public int Alpha; /* only for pictures with soft places */ public AlphaMap Map; bool _asked; /* only for pictures of effects: how much of it is lines and edges and not a soft spot; as a light, and by what it covers */ public Vector2 Lines;
        /// Whoever shows a picture just once must not see its other end come in at the border (a white line where a bank of clouds should fade away); as soon as somebody repeats it, it repeats for all.
        public void Once(bool across, bool up)
        {
            if (Texture == null) return; if (!_asked) { _asked = true; if (across) Texture.wrapModeU = TextureWrapMode.Clamp; if (up) Texture.wrapModeV = TextureWrapMode.Clamp; return; }
            if (!across) Texture.wrapModeU = TextureWrapMode.Repeat; if (!up) Texture.wrapModeV = TextureWrapMode.Repeat;
        }
    }
    /// Decodes on worker threads, uploads on the main thread, keeps what the current scene uses.
    public static class Textures
    {
        sealed class Pending { public Image Image; public Blocks Blocks; public byte[] Encoded; public int Alpha; public AlphaMap Map; public Vector2 Lines; }
        static bool Effect(string key) => key.IndexOf(@"|tex\", StringComparison.Ordinal) > 0;
        /// What is left of a picture when its own blur is taken away, as a part of the whole. A spot of light keeps about a tenth, a sword or a rune much more.
        static Vector2 Strokes(byte[] c, int w, int h)
        {
            const int N = 64, R = 4; var v = new float[N * N]; var up = new float[(N + 1) * (N + 1)]; Vector2 r = default; if (w < 1 || h < 1 || c.Length < w * h * 4) return r;
            for (int way = 0; way < 2; way++)
            {
                float sum = 0, off = 0; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { int x0 = x * w / N, x1 = Math.Max(x0 + 1, (x + 1) * w / N), y0 = y * h / N, y1 = Math.Max(y0 + 1, (y + 1) * h / N); long all = 0; for (int b = y0; b < y1; b++) for (int a = x0; a < x1; a++) { int i = (b * w + a) * 4; all += way == 1 ? c[i + 3] * 255 : Math.Max(c[i], Math.Max(c[i + 1], c[i + 2])) * c[i + 3]; } sum += v[y * N + x] = all / (65025f * (x1 - x0) * (y1 - y0)); }
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) up[(y + 1) * (N + 1) + x + 1] = v[y * N + x] + up[y * (N + 1) + x + 1] + up[(y + 1) * (N + 1) + x] - up[y * (N + 1) + x];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { int x0 = Math.Max(0, x - R), x1 = Math.Min(N, x + R + 1), y0 = Math.Max(0, y - R), y1 = Math.Min(N, y + R + 1); off += Math.Abs(v[y * N + x] - (up[y1 * (N + 1) + x1] - up[y0 * (N + 1) + x1] - up[y1 * (N + 1) + x0] + up[y0 * (N + 1) + x0]) / ((2 * R + 1) * (2 * R + 1))); }
                r[way] = sum < 0.5f ? 0 : off / sum;
            }
            return r;
        }
        static readonly Dictionary<string, LoadedTexture> Cache = new Dictionary<string, LoadedTexture>(); static readonly ConcurrentDictionary<string, Pending> Ready = new ConcurrentDictionary<string, Pending>();
        public static readonly HashSet<string> Missing = new HashSet<string>();
        static string Key(string cpk, string dir, string name) => (cpk + "|" + dir + name).ToLowerInvariant();
        /// Telephones that take the blocks of the original as they are: nothing has to be packed again while a place is loaded.
        static bool _blocks; [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Ask() => _blocks = (Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-blocks") >= 0) && SystemInfo.SupportsTextureFormat(TextureFormat.DXT1) && SystemInfo.SupportsTextureFormat(TextureFormat.DXT5);
        static readonly string[] Known = { ".dds", ".png", ".tga", ".bmp", ".jpg" };
        static byte[] Find(string cpk, string dir, string name)
        {
            string stem = name; foreach (string x in Known) if (name.EndsWith(x, StringComparison.OrdinalIgnoreCase)) { stem = name.Substring(0, name.Length - x.Length); break; }
            return GameData.Read(cpk, dir + stem + ".dds") ?? GameData.Read(cpk, dir + stem + ".png") ?? GameData.Read(cpk, dir + stem + ".tga") ?? GameData.Read(cpk, dir + name);
        }
        /// Reads one file at a time per package, decodes on all cores.
        public static void Prepare(ICollection<(string cpk, string dir, string name)> all) => System.Threading.Tasks.Parallel.ForEach(all, t => Prepare(t.cpk, t.dir, t.name));
        /// May run on any thread.
        public static void Prepare(string cpk, string dir, string name)
        {
            if (string.IsNullOrEmpty(name)) return; string k = Key(cpk, dir, name); lock (Cache) if (Cache.ContainsKey(k)) return; if (Ready.ContainsKey(k)) return;
            byte[] b = Find(cpk, dir, name); if (b == null) return; var p = new Pending(); try { p.Image = Image.Decode(b); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"texture {k}: {e.Message}"); return; }
            if (p.Image == null) p.Encoded = b; else { p.Alpha = Image.AlphaKind(p.Image.Rgba); if (p.Alpha == 2) p.Map = new AlphaMap(p.Image.Rgba, p.Image.Width, p.Image.Height); if (Effect(k)) p.Lines = Strokes(p.Image.Rgba, p.Image.Width, p.Image.Height); if (_blocks) p.Blocks = Blocks.From(b, p.Image); } Ready[k] = p;
        }
        public static LoadedTexture Get(string cpk, string dir, string name, bool mips = true)
        {
            if (string.IsNullOrEmpty(name)) return null; string k = Key(cpk, dir, name); lock (Cache) if (Cache.TryGetValue(k, out LoadedTexture t)) return t;
            Prepare(cpk, dir, name); LoadedTexture r = null; if (Ready.TryRemove(k, out Pending p)) r = Upload(p, k, mips); else Missing.Add(k); lock (Cache) Cache[k] = r; return r;
        }
        /// The setting has changed: everything that is loaded follows.
        public static void Slanted() { lock (Cache) foreach (LoadedTexture t in Cache.Values) if (t?.Texture != null) t.Texture.anisoLevel = Options.Slant; }
        static LoadedTexture Upload(Pending p, string name, bool mips)
        {
            Texture2D t; int alpha = p.Alpha; AlphaMap map = p.Map; Vector2 lines = p.Lines; bool effect = Effect(name); if (p.Blocks != null && (mips || effect)) { Blocks b = p.Blocks; t = new Texture2D(b.Width, b.Height, b.Alpha ? TextureFormat.DXT5 : TextureFormat.DXT1, mips ? b.Levels : 1, false) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = Options.Slant }; t.LoadRawTextureData(b.Data); t.Apply(false, true); return new LoadedTexture { Texture = t, Alpha = alpha, Map = map, Lines = lines }; }
            if (p.Image != null) { t = new Texture2D(p.Image.Width, p.Image.Height, TextureFormat.RGBA32, mips); t.SetPixelData(p.Image.Rgba, 0); }
            else { t = new Texture2D(2, 2, TextureFormat.RGBA32, mips); if (!t.LoadImage(p.Encoded)) { UnityEngine.Object.Destroy(t); return null; } if (effect) lines = Strokes(ToBytes(t.GetPixels32(0)), t.width, t.height); if (t.format == TextureFormat.RGB24) alpha = 0; else { byte[] b = ToBytes(t.GetPixels32(0)); alpha = Image.AlphaKind(b); if (alpha == 2) map = new AlphaMap(b, t.width, t.height); } }
            t.name = name; t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = Options.Slant; t.Apply(mips, false);
            // Phones have far less memory for uncompressed scene textures than a PC.
            if (Application.isMobilePlatform && mips && t.width % 4 == 0 && t.height % 4 == 0) t.Compress(false); t.Apply(false, true); return new LoadedTexture { Texture = t, Alpha = alpha, Map = map, Lines = lines };
        }
        static byte[] ToBytes(Color32[] c) { var b = new byte[c.Length * 4]; for (int i = 0; i < c.Length; i++) { b[i * 4] = c[i].r; b[i * 4 + 1] = c[i].g; b[i * 4 + 2] = c[i].b; b[i * 4 + 3] = c[i].a; } return b; }
        /// Forgets scene textures; keep decides by cache key. Nothing is destroyed here: what stands outside the scene (the place behind the menu, a thing in a hand) still shows some of them. Resources.UnloadUnusedAssets, which every change of place runs next, takes those that nobody shows.
        public static void Release(Func<string, bool> keep)
        {
            lock (Cache) { var dead = new List<string>(); foreach (string k in Cache.Keys) if (!keep(k)) dead.Add(k); foreach (string d in dead) Cache.Remove(d); } Ready.Clear();
        }
    }
}
