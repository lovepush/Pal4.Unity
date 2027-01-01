// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Pal4.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Pal4.Game
{
    /// Original interface atlases: ui.cpk imagesets\*.imageset.
    public static class Atlas
    {
        sealed class Set { public Texture2D Texture; public Color32[] Pixels; public readonly Dictionary<string, Rect> Images = new Dictionary<string, Rect>(); }
        static readonly Dictionary<string, Set> Sets = new Dictionary<string, Set>(); static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>(); static Dictionary<string, string> _portraits;
        static readonly Regex ImageLine = new Regex("<Image Name=\"([^\"]+)\" XPos=\"(\\d+)\" YPos=\"(\\d+)\" Width=\"(\\d+)\" Height=\"(\\d+)\""), FileLine = new Regex("Imagefile=\"([^\"]+)\"");
        /// Pictures looked for before the data was there are looked for again.
        public static void Forget() { Sets.Clear(); Sprites.Clear(); Files.Clear(); Wides.Clear(); _portraits = null; }
        static string TextOf(string member) { byte[] b = GameData.Read("ui.cpk", member); return b == null ? null : Gbk.Decode(b); }
        static Set Load(string name)
        {
            if (Sets.TryGetValue(name, out Set s)) return s; string stem = name.EndsWith("0") ? name.Substring(0, name.Length - 1) + "_0" : name; string t = TextOf($"imagesets\\{stem}.imageset") ?? TextOf($"portrait\\{stem}.imageset") ?? TextOf($"fonts\\{stem}.imageset"); if (t == null) { Sets[name] = null; return null; }
            s = new Set(); foreach (Match m in ImageLine.Matches(t)) s.Images[m.Groups[1].Value] = new Rect(I(m, 2), I(m, 3), I(m, 4), I(m, 5)); Match f = FileLine.Match(t); string file = f.Groups[1].Value.Replace('/', '\\'); int cut = file.IndexOf("ui\\", StringComparison.OrdinalIgnoreCase); byte[] png = GameData.Read("ui.cpk", cut < 0 ? file : file.Substring(cut + 3));
            if (png != null) { Pal4.Core.Image d = Pal4.Core.Image.Decode(png); if (d != null) { s.Texture = new Texture2D(d.Width, d.Height, TextureFormat.RGBA32, false); s.Texture.SetPixelData(d.Rgba, 0); } else { s.Texture = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!s.Texture.LoadImage(png)) s.Texture = null; } } if (s.Texture != null) s.Pixels = s.Texture.GetPixels32(); Sets[name] = s; return s;
        }
        static int I(Match m, int g) => int.Parse(m.Groups[g].Value);
        public static Sprite Get(string set, string image)
        {
            string k = set + "/" + image; if (Sprites.TryGetValue(k, out Sprite p)) return p; Set s = Load(set); if (s != null && s.Images.TryGetValue(image, out Rect sharp) && Packs.Picture(set, image) is string file) p = Sharp(file, sharp.width); if (p == null && s != null && s.Texture != null && s.Images.TryGetValue(image, out Rect r)) { float w = Mathf.Min(r.width, s.Texture.width - r.x), h = Mathf.Min(r.height, s.Texture.height - r.y); if (w >= 1 && h >= 1) p = Cut(s, (int)r.x, s.Texture.height - (int)r.y - (int)h, (int)w, (int)h); } Sprites[k] = p; return p;
        }
        /// Every image gets a texture of its own, so scaling cannot pull in neighbours at the edges.
        static Sprite Cut(Set s, int x, int y, int w, int h)
        {
            if (y < 0) { h += y; y = 0; } var c = new byte[w * h * 4]; for (int i = 0, k = 0; i < h; i++) for (int j = 0, at = (y + i) * s.Texture.width + x; j < w; j++, k += 4) { Color32 p = s.Pixels[at + j]; c[k] = p.r; c[k + 1] = p.g; c[k + 2] = p.b; c[k + 3] = p.a; } Bleed(c, w, h); var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; t.SetPixelData(c, 0); t.Apply(false, true); return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }
        /// The bar of the small map upside down, as it hangs at the top. Its compass has the sign of the north painted over the ring, which would then stand on its head at the bottom: there the ring is
        /// drawn on from both sides, or it would end in a straight cut. The ring grows thinner from left to right, so the colours are taken at the same share of its width.
        public static Sprite Hanging()
        {
            const string key = "hanging:dikuang"; if (Sprites.TryGetValue(key, out Sprite p)) return p; Sprites[key] = null; const float W = 229, H = 59; int w, h; Color32[] c; string file = Packs.Picture("zhujiemian0", "dikuang"); Pal4.Core.Image d = null;
            if (file != null) try { d = Pal4.Core.Image.Decode(System.IO.File.ReadAllBytes(file)); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"{file}: {e.Message}"); }
            if (d != null && d.Width >= W * 1.2f) { w = d.Width; h = d.Height; c = new Color32[w * h]; for (int i = 0; i < c.Length; i++) c[i] = new Color32(d.Rgba[i * 4], d.Rgba[i * 4 + 1], d.Rgba[i * 4 + 2], d.Rgba[i * 4 + 3]); /* as it is kept there: the first row is the lowest */ }
            else { Set s = Load("zhujiemian0"); if (s == null || s.Pixels == null || !s.Images.TryGetValue("dikuang", out Rect r) || r.width != W || r.height != H) return null; w = (int)W; h = (int)H; c = new Color32[w * h]; int low = s.Texture.height - (int)r.y - h; for (int y = 0; y < h; y++) Array.Copy(s.Pixels, (low + y) * s.Texture.width + (int)r.x, c, y * w, w); }
            /* rows from the top of the turned picture: those of the source from below, which is how they lie here */ float k = w / W; const float X = 32.5f, Y = 29.3f, Inside = 20.5f, From = -36, To = 34; Color At(float x, float y)
            {
                x = x * k - 0.5f; y = y * k - 0.5f; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0; Color q = Color.clear; for (int i = 0; i < 4; i++) { Color v = c[Mathf.Clamp(y0 + i / 2, 0, h - 1) * w + Mathf.Clamp(x0 + i % 2, 0, w - 1)]; float g = (i % 2 == 0 ? 1 - fx : fx) * (i / 2 == 0 ? 1 - fy : fy) * v.a; q.r += v.r * g; q.g += v.g * g; q.b += v.b * g; q.a += g; } return q;
            }
            float Edge(float turn) { for (float r = 34; r > Inside; r -= 0.25f) if (At(X + Mathf.Sin(turn) * r, Y + Mathf.Cos(turn) * r).a > 0.4f) return r; return Inside + 1; } float a0 = From * Mathf.Deg2Rad, a1 = To * Mathf.Deg2Rad, r0 = Edge(a0), r1 = Edge(a1); var o = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                Color32 was = c[y * w + x]; float dx = (x + 0.5f) / k - X, dy = (y + 0.5f) / k - Y, turn = Mathf.Atan2(dx, dy), far = Mathf.Sqrt(dx * dx + dy * dy); if (dy > 8 && turn >= a0 && turn <= a1 && far >= Inside) { float u = (turn - a0) / (a1 - a0), t = (far - Inside) / (Mathf.Lerp(r0, r1, u) - Inside); float ra = Inside + t * (r0 - Inside), rb = Inside + t * (r1 - Inside); Color q = Color.Lerp(At(X + Mathf.Sin(a0) * ra, Y + Mathf.Cos(a0) * ra), At(X + Mathf.Sin(a1) * rb, Y + Mathf.Cos(a1) * rb), Mathf.SmoothStep(0, 1, u)); if (q.a > 0.001f) { q.r /= q.a; q.g /= q.a; q.b /= q.a; } was = q; }
                o[(h - 1 - y) * w + x] = was;
            }
            var made = new Texture2D(w, h, TextureFormat.RGBA32, k > 1) { wrapMode = TextureWrapMode.Clamp, filterMode = k > 1 ? FilterMode.Trilinear : FilterMode.Bilinear }; made.SetPixels32(o); made.Apply(k > 1, true); return Sprites[key] = Sprite.Create(made, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100 * k, 0, SpriteMeshType.FullRect);
        }
        /// A round button without letters: the jade ring of the original with glass of another colour in it. 0-2 blue at rest, under the pointer, pressed; 3-5 golden.
        public static Sprite Bead(int look)
        {
            string key = "bead:" + look; if (Sprites.TryGetValue(key, out Sprite p)) return p; Set s = Load("duihuakuang0"); if (s == null || s.Pixels == null || s.Texture.width < 60 || s.Texture.height < 60) return Sprites[key] = null; const int n = 60; var c = new Color32[n * n]; bool gold = look >= 3; int state = look % 3;
            Color deep = gold ? new Color(0.78f, 0.42f, 0.05f) : new Color(0.13f, 0.14f, 0.5f), middle = gold ? new Color(1, 0.84f, 0.3f) : new Color(0.4f, 0.47f, 0.88f), light = gold ? new Color(1, 1, 0.86f) : new Color(0.93f, 0.95f, 1);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                Color q = s.Pixels[(s.Texture.height - 1 - y) * s.Texture.width + x]; float r = new Vector2(x - 29.5f, y - 29.5f).magnitude, glass = Mathf.Clamp01(22.5f - r); q.a *= Mathf.Clamp01(30 - r); if (glass > 0) { float v = q.r * 0.35f + q.g * 0.45f + q.b * 0.2f; v = Mathf.Clamp01((v - 0.25f) / 0.6f); Color t = v < 0.5f ? Color.Lerp(deep, middle, v * 2) : Color.Lerp(middle, light, v * 2 - 1); t.a = q.a; q = Color.Lerp(q, t, glass); }
                float a = q.a; q = state == 1 ? Color.Lerp(q, Color.white, 0.16f) : state == 2 ? Color.Lerp(q, Color.black, 0.2f) : q; q.a = a; c[(n - 1 - y) * n + x] = q;
            }
            var made = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; made.SetPixels32(c); made.Apply(true); return Sprites[key] = Sprite.Create(made, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }
        /// A round button of the small map for fingers: cut out of the ornament it was painted into, so that its own ring is the edge, and made larger than the original draws it. Null when the picture is another one.
        public static Sprite Coin(string set, string image)
        {
            string key = $"coin:{set}/{image}"; if (Sprites.TryGetValue(key, out Sprite p)) return p; Sprites[key] = null; const float X = 21, Y = 21.3f, R = 20.6f, Inside = 17.2f; const int W = 42, H = 40, n = 168; Set s = Load(set); if (s == null || s.Pixels == null || !s.Images.TryGetValue(image, out Rect r) || r.width != W || r.height != H) return null; int w = W, h = H, low = s.Texture.height - (int)r.y - H; float k = 1; Color32[] c = null; string file = Packs.Picture(set, image);
            if (file != null) try { Pal4.Core.Image d = Pal4.Core.Image.Decode(System.IO.File.ReadAllBytes(file)); if (d != null && d.Width >= W * 1.2f) { w = d.Width; h = d.Height; k = (float)w / W; c = new Color32[w * h]; for (int i = 0; i < c.Length; i++) c[i] = new Color32(d.Rgba[i * 4], d.Rgba[i * 4 + 1], d.Rgba[i * 4 + 2], d.Rgba[i * 4 + 3]); } } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"{file}: {e.Message}"); }
            if (c == null) { if (low < 0) return null; c = new Color32[W * H]; for (int y = 0; y < H; y++) Array.Copy(s.Pixels, (low + y) * s.Texture.width + (int)r.x, c, y * W, W); }
            /* the first row is the lowest. What lies beside the ring, and what was cut off of it, takes the colour of the ring */ float mx = X * k, my = (H - Y) * k; int m = Mathf.CeilToInt(5 * k), gw = w + 2 * m, gh = h + 2 * m; var g = new Vector3[gw * gh];
            for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) { int a = x - m, b = y - m; var way = new Vector2(a + 0.5f - mx, b + 0.5f - my); float far = way.magnitude; if (far > 0) way /= far; while (far > 1 && (far > R * k || a < 0 || b < 0 || a >= w || b >= h || c[b * w + a].a < 128)) { far -= 0.5f; a = Mathf.FloorToInt(mx + way.x * far); b = Mathf.FloorToInt(my + way.y * far); } Color32 q = c[Mathf.Clamp(b, 0, h - 1) * w + Mathf.Clamp(a, 0, w - 1)]; g[y * gw + x] = new Vector3(q.r, q.g, q.b); }
            float Near(float d) { d = Mathf.Abs(d); return d < 1 ? (1.5f * d - 2.5f) * d * d + 1 : d < 2 ? ((2.5f - 0.5f * d) * d - 4) * d + 2 : 0; }
            Vector3 Smooth(float x, float y) { x += m - 0.5f; y += m - 0.5f; int x0 = (int)x, y0 = (int)y; Vector3 q = Vector3.zero; for (int j = -1; j < 3; j++) { float v = Near(j - y + y0); for (int i = -1; i < 3; i++) q += g[(y0 + j) * gw + x0 + i] * (v * Near(i - x + x0)); } return q; }
            Vector3 Plain(float x, float y) { x += m - 0.5f; y += m - 0.5f; int x0 = (int)x, y0 = (int)y; float fx = x - x0, fy = y - y0; int i = y0 * gw + x0; return Vector3.Lerp(Vector3.Lerp(g[i], g[i + 1], fx), Vector3.Lerp(g[i + gw], g[i + gw + 1], fx), fy); }
            var o = new Color32[n * n]; var turn = new Vector3[9]; for (int i = 0; i < 9; i++) { float a = (i - 4) * 2 * Mathf.Deg2Rad; turn[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), Mathf.Exp(-(i - 4) * (i - 4) / 8f) / 4.77f); }
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                var at = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f); float far = at.magnitude; at *= R * k / (n / 2f); float ring = Mathf.SmoothStep(0, 1, far * R / (n / 2f) - Inside + 0.5f); Vector3 q = ring < 1 ? Smooth(mx + at.x, my + at.y) : Vector3.zero;
                /* the ring is the same all around, so its steps are smoothed along it */ if (ring > 0) { Vector3 all = Vector3.zero; foreach (Vector3 t in turn) all += Plain(mx + at.x * t.x - at.y * t.y, my + at.x * t.y + at.y * t.x) * t.z; q = Vector3.Lerp(q, all, ring); }
                o[y * n + x] = new Color32((byte)Mathf.Clamp(q.x, 0, 255), (byte)Mathf.Clamp(q.y, 0, 255), (byte)Mathf.Clamp(q.z, 0, 255), (byte)(255 * Mathf.Clamp01(n / 2f - far)));
            }
            var made = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = image }; made.SetPixels32(o); made.Apply(true); return Sprites[key] = Sprite.Create(made, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }
        /// A picture of a pack that is larger than its place; null when it is not. It keeps the size of the original for whoever asks with Size.
        public static Sprite Sharp(string file, float width)
        {
            try { byte[] b = System.IO.File.ReadAllBytes(file); if (b.Length < 18 || (b[12] | b[13] << 8) < width * 1.2f) return null; Pal4.Core.Image d = Pal4.Core.Image.Decode(b); if (d == null) return null; Bleed(d.Rgba, d.Width, d.Height); var t = new Texture2D(d.Width, d.Height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = System.IO.Path.GetFileName(file), mipMapBias = -0.4f }; t.SetPixelData(d.Rgba, 0); t.Apply(true, true); return Sprite.Create(t, new Rect(0, 0, d.Width, d.Height), new Vector2(0.5f, 0.5f), 100 * d.Width / width, 0, SpriteMeshType.FullRect); }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"{file}: {e.Message}"); return null; }
        }
        /// Clear pixels are white in the files of the game. They take the colour of the nearest pixel that is seen, or a picture that is drawn larger or smaller gets a pale edge.
        static void Bleed(byte[] c, int w, int h)
        {
            var full = new bool[h]; void Copy(int to, int from) { c[to] = c[from]; c[to + 1] = c[from + 1]; c[to + 2] = c[from + 2]; } int Next(int y, int step) { for (int y1 = y + step; y1 >= 0 && y1 < h; y1 += step) if (full[y1]) return y1; return -1; }
             var gap = new int[w];
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4, last = -1; for (int x = 0; x < w; x++) { int i = row + x * 4; gap[x] = int.MaxValue; if (c[i + 3] > 0) last = x; else if (last >= 0) { gap[x] = x - last; Copy(i, row + last * 4); } } full[y] = last >= 0; if (last < 0) continue;
                last = -1; for (int x = w - 1; x >= 0; x--) { int i = row + x * 4; if (c[i + 3] > 0) last = x; else if (last >= 0 && last - x < gap[x]) { gap[x] = last - x; Copy(i, row + last * 4); } }
            }
            // a pixel above or below that is seen is nearer than one far away in the same row
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; if (c[i + 3] > 0) continue; if (y > 0 && c[i - w * 4 + 3] > 0) Copy(i, i - w * 4); else if (y + 1 < h && c[i + w * 4 + 3] > 0) Copy(i, i + w * 4); }
            for (int y = 0; y < h; y++) { if (full[y]) continue; int up = Next(y, -1), down = Next(y, 1), from = up < 0 ? down : down < 0 || y - up <= down - y ? up : down; if (from < 0) return; for (int x = 0; x < w; x++) Copy((y * w + x) * 4, (from * w + x) * 4); }
        }
        /// Width and height in the 800x600 frame, whatever the picture has.
        public static Vector2 Size(Sprite s) => s == null ? Vector2.zero : s.rect.size * (100 / s.pixelsPerUnit); public static bool Sharper(Sprite s) => s != null && s.pixelsPerUnit > 110;
        /// The same picture with ends that keep their width when it is drawn longer.
        public static Sprite Ends(string set, string image, float ends, float edge = 0) { string k = $"{set}/{image}|{ends}|{edge}"; if (Sprites.TryGetValue(k, out Sprite p)) return p; Sprite s = Get(set, image); if (s != null) { float f = s.pixelsPerUnit / 100; p = Sprite.Create(s.texture, s.rect, new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(ends, edge, ends, edge) * f); } return Sprites[k] = p; }
        /// Pictures of a pack that reach over the edge of their button. Place is given in shares of the button, y downwards.
        public sealed class Wide { public readonly Sprite[] Looks = new Sprite[4]; public Rect Place; }
        static readonly Dictionary<string, Wide> Wides = new Dictionary<string, Wide>(); static readonly Regex Tool = new Regex("^(zhuantai|wupin|zhuanbei|juqing|duanzao|renwu|duqu)1$");
        public static Wide Over(Window w)
        {
            if (!Packs.Used || !w.P.TryGetValue("olNormalImage", out string v) && !w.P.TryGetValue("NormalImage", out v)) return null; Match m = Ref.Match(v); if (!m.Success || m.Groups[1].Value != "zuoxia0") return null; Match t = Tool.Match(m.Groups[2].Value); if (!t.Success) return null; string n = t.Groups[1].Value; if (Wides.TryGetValue(n, out Wide o)) return o;
            bool low = n == "juqing" || n == "duqu"; o = new Wide { Place = new Rect(-0.165f, low ? -0.225f : -0.21f, n == "zhuantai" ? 1.323f : n == "duanzao" ? 1.302f : 1.33f, low ? 1.45f : 1.42f) }; for (int i = 0; i < 4 && o != null; i++) { string f = Packs.Whole($"toolbar/{n}-frame-{i + 1}.tga"); o.Looks[i] = f == null ? null : Sharp(f, 97 * o.Place.width); if (o.Looks[i] == null) o = null; } return Wides[n] = o;
        }
        static readonly Dictionary<string, Sprite> Files = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, GameFont> Fonts = new Dictionary<string, GameFont>(); public static GameFont PackFont(string file, int size) { string f = Packs.Whole("fonts/" + file); if (f == null) return null; if (!Fonts.TryGetValue(f, out GameFont g)) Fonts[f] = g = GameFont.From(file, size, f); return g; }
        /// A picture of a pack by the name of its file, for a place of this width.
        public static Sprite Extra(string inside, float width) { string k = "pack:" + inside; if (Files.TryGetValue(k, out Sprite s)) return s; string f = Packs.Whole(inside); return Files[k] = f == null ? null : Sharp(f, width); }
        /// A whole picture file of ui.cpk.
        public static Sprite File(string member)
        {
            if (Files.TryGetValue(member, out Sprite s)) return s; byte[] png = GameData.Read("ui.cpk", member); if (png != null) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; if (t.LoadImage(png)) s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)); else UnityEngine.Object.Destroy(t); } return Files[member] = s;
        }
        /// A row of digits in one of the picture fonts of the game (fonts\\*.imageset). The plus of the gains is drawn with the picture that is called "-".
        public static RectTransform Digits(Ui ui, Transform on, string font, string s)
        {
            RectTransform r = Ui.Box("digits", on); float x = 0, high = 0; foreach (char c in s) { Sprite p = Get(font, c == '+' ? "-" : c == '0' && font == "level_font0" ? "10" : c.ToString()); if (p == null) continue; Vector2 a = Size(p); ui.Picture(r, p, x, 0, a.x, a.y); x += a.x; high = Mathf.Max(high, a.y); } r.sizeDelta = new Vector2(x, high); return r;
        }
        /// A monster's or player's small head on the gauge bar.
        public static Sprite Head(string name) => Get("zhangdouxiaotouxiang0", name);
        public static Sprite Portrait(string name)
        {
            if (_portraits == null) { _portraits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); for (int i = 0; i < 256; i++) { string t = TextOf($"portrait\\portrait{i}_0.imageset"); if (t == null) break; foreach (Match m in ImageLine.Matches(t)) if (!_portraits.ContainsKey(m.Groups[1].Value)) _portraits[m.Groups[1].Value] = $"portrait{i}0/{m.Groups[1].Value}"; } }
            if (!_portraits.TryGetValue(name, out string at)) return null; int c = at.IndexOf('/'); return Get(at.Substring(0, c), at.Substring(c + 1));
        }
        static readonly Regex WindowTag = new Regex("<Window Type=\"([^\"]+)\" Name=\"([^\"]*)\"|</Window>|<Property Name=\"([^\"]+)\" Value=\"([^\"]*)\""), Number = new Regex("-?\\d+\\.\\d+"), Ref = new Regex("set:(\\S+) image:(\\S+)");
        public sealed class Window { public string Type, Name; public Dictionary<string, string> P = new Dictionary<string, string>(); public List<Window> Children = new List<Window>(); public Rect Area; }
        /// Reads an original window layout. Rectangles are pixels in the parent, in an 800x600 frame.
        public static Window Layout(string file)
        {
            string t = TextOf($"layouts\\{file}.xml"); if (t == null) return null; var stack = new Stack<Window>(); Window root = null;
            foreach (Match m in WindowTag.Matches(t))
            {
                if (m.Groups[1].Success) { var w = new Window { Type = m.Groups[1].Value, Name = m.Groups[2].Value }; if (stack.Count > 0) stack.Peek().Children.Add(w); else root = root ?? w; stack.Push(w); } else if (m.Groups[3].Success) { if (stack.Count > 0) stack.Peek().P[m.Groups[3].Value] = m.Groups[4].Value; }
                else if (stack.Count > 0) { Window w = stack.Pop(); if (w.P.TryGetValue("UnifiedAreaRect", out string a)) { MatchCollection n = Number.Matches(a); if (n.Count == 8) { float V(int i) => float.Parse(n[i].Value, CultureInfo.InvariantCulture); float x = V(1) + V(0) * 800, y = V(3) + V(2) * 600; w.Area = new Rect(x, y, V(5) + V(4) * 800 - x, V(7) + V(6) * 600 - y); } } }
            }
            return root;
        }
        public static Sprite Named(Window w, params string[] keys) { foreach (string k in keys) if (w.P.TryGetValue(k, out string v)) { Match m = Ref.Match(v); if (m.Success) { Sprite s = Get(m.Groups[1].Value, m.Groups[2].Value); if (s != null) return s; } } return null; }
    }

    /// A button that cannot be pressed now answers with a sound of its own.
    public sealed class Refusal : MonoBehaviour, IPointerClickHandler { public Button Of; public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left && Of != null && !Of.interactable) Ui.Heard("wa05"); } }

    public sealed class PressArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public Action<PointerEventData> Down, Up, Drag; public void OnPointerDown(PointerEventData e) => Down?.Invoke(e); public void OnPointerUp(PointerEventData e) => Up?.Invoke(e); public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
    }

    /// A button of the title: at rest, chosen or under the pointer, pressed. With a pack it is put together from a face, live letters and the leaves in front.
    public sealed class TitleLook : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler
    {
        public UnityEngine.UI.Image Face, Front; public Sprite[] Faces, Fronts; public Text Letters; public Action Over; bool _focus, _down; public bool Focus { get => _focus; set { _focus = value; Paint(); } }
        static readonly Dictionary<string, string> Words = new Dictionary<string, string> { { "BtnNewGame", "新的开始" }, { "BtnLoadGame", "旧的回忆" }, { "BtnExit", "离开游戏" }, { "BtnMovie", "前尘忆梦" }, { "BtnInfomation", "游戏讯息" }, { "BtnAboutPal", "仙剑探密" }, { "BtnQuest", "仙剑问答" }, { "BtnPicture", "丹青绘卷" } }; static readonly string[] Looks = { "normal", "hover", "pressed" };
        public void Sharpen(Ui ui, string name, Vector2 size)
        {
            GameFont f = Atlas.PackFont("pal4-libian.ttf", 26); if (f == null || !Words.TryGetValue(name, out string s)) return; var a = new Sprite[3]; var b = new Sprite[3]; for (int i = 0; i < 3; i++) { a[i] = Atlas.Extra("buttons/" + Looks[i] + ".tga", size.x); b[i] = Atlas.Extra($"skins/menu-foreground-{name}-{Looks[i]}.tga", size.x); if (a[i] == null || b[i] == null) return; }
            Faces = a; Fronts = b; Letters = ui.Print(f, transform, 0, 1, size.x, size.y, 26, TextAnchor.MiddleCenter); Letters.horizontalOverflow = HorizontalWrapMode.Overflow; Letters.text = s; for (int i = 0; i < 2; i++) { var o = Letters.gameObject.AddComponent<Outline>(); o.effectColor = new Color32(0xff, 0xf1, 0xb3, 255); o.effectDistance = i == 0 ? new Vector2(1.6f, 0) : new Vector2(0, 1.6f); } Front = ui.Picture(transform, b[0], 0, 0, size.x, size.y); Paint();
        }
        Arrival _a; public void OnPointerEnter(PointerEventData e) { if (_a.Counts(e, true)) Over?.Invoke(); } public void OnPointerMove(PointerEventData e) { if (_a.Counts(e, false)) Over?.Invoke(); } public void OnPointerDown(PointerEventData e) { _down = true; Paint(); } public void OnPointerUp(PointerEventData e) { _down = false; Paint(); } void OnDisable() { _down = false; }
        void Paint() { int k = _down ? 2 : _focus ? 1 : 0; Face.sprite = Faces[k] != null ? Faces[k] : Faces[0]; if (Front != null) Front.sprite = Fronts[k]; if (Letters != null) Letters.color = k == 2 ? new Color32(0x87, 0x12, 0x1c, 255) : new Color32(0x18, 0x36, 0x2c, 255); }
    }

    public sealed class Ui : MonoBehaviour
    {
        RectTransform _full, _stage; public Font Font; UnityEngine.UI.Image _fade, _portrait; RawImage _movie; UnityEngine.UI.Image _click; readonly Sprite[] _arrows = new Sprite[2]; LayoutView _ask; GameObject _dialog, _menu, _loading, _touch; UnityEngine.UI.Image _toastBack; Text _dialogText, _toast, _prompt, _place; RectTransform _bar; float _toastLeft, _placeLeft, _typed, _fadeFrom, _fadeTo, _fadeT = 1, _fadeLength = 1; Color _fadeColor = Color.black; readonly List<KeyValuePair<char, string>> _chars = new List<KeyValuePair<char, string>>(); int _shown = -1;
        public bool DialogOpen => _dialog.activeSelf; public bool TextComplete => _shown >= _end - _from; public bool MenuOpen => _menu != null; public bool Fading => _fadeT < _fadeLength; public string DialogPlain { get; private set; } = ""; public int MenuChoice = -1; readonly List<Button> _buttons = new List<Button>(); public int Focus; public float FadeAlpha => _fade.color.a; public Sprite PortraitShown => _portrait.sprite; public Vector2 PortraitSize => _portrait.rectTransform.rect.size;

        void Awake()
        {
            gameObject.layer = 5; var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(800, 600); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; /* the whole 800x600 stage is always in sight */ Current = this; gameObject.AddComponent<GraphicRaycaster>();
            var e = new GameObject("events"); e.AddComponent<EventSystem>().sendNavigationEvents = false; /* keys are read by the game itself */ if (Fingers.Phone) e.GetComponent<EventSystem>().pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi * 0.07f)); /* a tap of a finger is never quite still */ e.AddComponent<InputSystemUIInputModule>(); Font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "SimSun", "Noto Sans CJK SC", "Noto Sans SC", "Droid Sans Fallback", "Roboto" }, 24);
            _full = Box("full", transform); Stretch(_full); _movie = Box("movie", _full).gameObject.AddComponent<RawImage>(); Stretch(_movie.rectTransform); _movie.color = Color.black; _movie.gameObject.SetActive(false); _touch = Box("touch", _full).gameObject; Stretch((RectTransform)_touch.transform);
            _fade = Box("fade", _full).gameObject.AddComponent<UnityEngine.UI.Image>(); Stretch(_fade.rectTransform); _fade.color = Color.black; _fade.raycastTarget = false;
            _stage = Box("stage", _full); _stage.sizeDelta = new Vector2(800, 600); _toastBack = Picture(_stage, null, 250, 268, 300, 40); _toastBack.color = new Color(0.03f, 0.1f, 0.13f, 0.88f); _toast = Label(_stage, 100, 258, 600, 60, 18, TextAnchor.MiddleCenter); _place = Label(_stage, 200, 100, 400, 50, 30, TextAnchor.MiddleCenter); _prompt = Label(_stage, 250, 400, 300, 30, 18, TextAnchor.MiddleCenter); _prompt.text = "";
            _dialog = Box("dialog", _stage).gameObject; Place((RectTransform)_dialog.transform, 0, 0, 800, 600); var bg = Picture(_dialog.transform, null, 0, 474, 800, 126); bg.name = "frame"; bg.color = new Color(0, 0, 0, 0.7f); _portrait = Picture(_dialog.transform, null, 0, 374, 199, 226); _dialogText = Label(_dialog.transform, 38, Written, 695, 108, 20, TextAnchor.UpperLeft); _dialogText.color = new Color32(0xfb, 0xff, 0xd8, 255); _click = Picture(_dialog.transform, null, 741, 568, 27, 25); _click.enabled = false; Edges.Of(_dialog.transform).Keep(bg.rectTransform, "hb").Keep(_click.rectTransform, "rb").Then(Lay); _dialog.SetActive(false);
            _loading = Box("loading", _full).gameObject; Stretch((RectTransform)_loading.transform); _veil = _loading.AddComponent<CanvasGroup>(); var lb = _veilBack = _loading.AddComponent<UnityEngine.UI.Image>(); lb.color = Color.black; Text lt = Label(_loading.transform, 0, 0, 400, 40, 22, TextAnchor.MiddleCenter); Center(lt.rectTransform, 0, 0, 400, 40); lt.text = "载入中……"; _bar = Picture(_loading.transform, null, 0, 0, 0, 0).rectTransform; _bar.GetComponent<UnityEngine.UI.Image>().color = new Color(0.8f, 0.7f, 0.4f); _loading.SetActive(false);
        }
        /// Called once the data directory is open: replaces the plain frame with the original art.
        public void BindData()
        {
            Kai = GameFont.Open("Dialog_SIMSUN"); Song = GameFont.Open("system"); Bold = GameFont.Open("SystemBold"); if (Kai != null) { Text old = _dialogText; GameText t = Print(Kai, _dialog.transform, 38, Written, 695, 108, Kai.Size, TextAnchor.UpperLeft); t.Pitch = Kai.Size * 1.22f; t.color = old.color; t.transform.SetSiblingIndex(old.transform.GetSiblingIndex()); _dialogText = t; Destroy(old.gameObject); } Dress();
        }
        /// The fonts of the original: talk is set in one, lists and cards in the other. Null when the data has none.
        public GameFont Kai, Song, Bold; public Text DialogText => _dialogText;
        public GameText Print(GameFont f, Transform p, float x, float y, float w, float h, int size, TextAnchor a) { var t = Box("text", p).gameObject.AddComponent<GameText>(); Place(t.rectTransform, x, y, w, h); t.font = Font; t.Face = f; t.fontSize = size; t.alignment = a; t.supportRichText = true; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t; }
        void Dress() { _arrows[0] = Atlas.Get("zhujiemian0", "sanjiaodian"); _arrows[1] = Atlas.Get("zhujiemian0", "sanjiaodian2"); Sprite s = Atlas.Get("zhujiemian0", "duihuakuang"); if (s != null) { var i = _dialog.transform.Find("frame").GetComponent<UnityEngine.UI.Image>(); i.sprite = s; i.color = new Color32(0xdf, 0xdf, 0xdf, 255); } if (_waitBox != null) Destroy(_waitBox.gameObject); RectTransform r = _waitBox = Box("art", _loading.transform); r.sizeDelta = new Vector2(800, 600); _waitFade = r.gameObject.AddComponent<CanvasGroup>(); _wait = LayoutView.Open(this, r, "loading"); if (_wait == null) return; foreach (Transform t in _loading.transform) if (t != r) t.gameObject.SetActive(false); /* its ground is of one colour and goes on to the edges of a wide screen */ foreach (UnityEngine.UI.Image i in _wait.GetComponentsInChildren<UnityEngine.UI.Image>()) if (i.enabled && i.rectTransform.sizeDelta.x >= 790 && i.rectTransform.sizeDelta.y >= 590) { var g = Picture(r, i.sprite, 0, 0, 800, 600); g.color = i.color; g.transform.SetAsFirstSibling(); Edges.Of(_wait).Then(s => { if (g != null) Place(g.rectTransform, -s.x, -s.y, 800 + 2 * s.x, 600 + 2 * s.y); }); break; } }
        LayoutView _wait; RectTransform _waitBox; public void Redress() { if (Kai != null) Dress(); }
        static Ui Current;
        /// What the picture has on each side of the 800x600 stage, in units of the stage.
        public static Vector2 Spare { get { if (Current == null || Current._full == null) return Vector2.zero; Vector2 s = Current._full.rect.size; return new Vector2(Mathf.Max(0, (s.x - 800) / 2), Mathf.Max(0, (s.y - 600) / 2)); } }
        /// Units of the stage in one pixel.
        public static float Unit => (600 + 2 * Spare.y) / Mathf.Max(1, Screen.height);
        /// A place given in shares of the picture (y upwards) on the stage (y downwards), and the other way round.
        public static Vector2 OnStage(Vector2 share) { Vector2 s = Spare; return new Vector2(share.x * (800 + 2 * s.x) - s.x, (1 - share.y) * (600 + 2 * s.y) - s.y); }
        /// The sounds of buttons and lists.
        public static void Heard(string sound = "wa01") { Main g = Main.Instance; if (g != null && g.Sound != null) g.Sound.Soft(sound); }
        /// The same sounds for whoever uses keys or a gamepad.
        public static void Heard(Controls c) { if (c.Confirm && !c.Click || c.Cancel || c.Menu || c.Prev || c.Next || c.Extra || c.Page > 0) Heard(); else if (c.Up || c.Down || c.Left || c.Right) Heard("wa02"); }
        public static RectTransform Box(string n, Transform p) { var o = new GameObject(n, typeof(RectTransform)) { layer = 5 }; o.transform.SetParent(p, false); return (RectTransform)o.transform; }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        public static void Place(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }
        /// A new full-screen layer with a centred 800x600 stage, below the fade and the loading screen.
        public RectTransform Layer(string name, out RectTransform stage) { RectTransform r = Box(name, _full); Stretch(r); r.SetSiblingIndex(_fade.transform.GetSiblingIndex()); stage = Box("stage", r); stage.sizeDelta = new Vector2(800, 600); return r; }
        static void Center(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }
        public UnityEngine.UI.Image Picture(Transform p, Sprite s, float x, float y, float w, float h) { var i = Box("image", p).gameObject.AddComponent<UnityEngine.UI.Image>(); Place(i.rectTransform, x, y, w, h); i.sprite = s; i.raycastTarget = false; return i; }
        public Text Label(Transform p, float x, float y, float w, float h, int size, TextAnchor a) { var t = Box("text", p).gameObject.AddComponent<LevelText>(); Place(t.rectTransform, x, y, w, h); t.font = Font; t.fontSize = size; t.alignment = a; t.supportRichText = true; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; var o = t.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(0, 0, 0, 0.8f); return t; }

        // ---- text with the original colour tags
        static readonly Regex Tag = new Regex("<(/?)([a-zA-Z]+)(\\d*)([^>]*)>"), Attr = new Regex("(red|green|blue|alpha)=(\\d+)"); static readonly string[] Dc = { null, "ff6600ff", "66ccffff", "99ff66ff" };
        static void Parse(string s, List<KeyValuePair<char, string>> o)
        {
            o.Clear(); var colors = new Stack<string>(); string cur = null; int at = 0;
            void Text(string t) { foreach (char c in t) if (c != '\r') o.Add(new KeyValuePair<char, string>(c, cur)); }
            foreach (Match m in Tag.Matches(s))
            {
                Text(s.Substring(at, m.Index - at)); at = m.Index + m.Length; string n = m.Groups[2].Value.ToLowerInvariant(); if (n == "br") { o.Add(new KeyValuePair<char, string>('\n', cur)); continue; } if (n != "colour" && n != "color" && n != "dc") continue;
                if (m.Groups[1].Length > 0) { cur = colors.Count > 0 ? colors.Pop() : null; continue; } colors.Push(cur); if (n == "dc") { int.TryParse(m.Groups[3].Value, out int i); cur = i > 0 && i < Dc.Length ? Dc[i] : null; continue; } int r = 255, g = 255, b = 255, a = 255; foreach (Match v in Attr.Matches(m.Groups[4].Value)) { int x = Mathf.Clamp(int.Parse(v.Groups[2].Value), 0, 255); switch (v.Groups[1].Value) { case "red": r = x; break; case "green": g = x; break; case "blue": b = x; break; default: a = x; break; } } cur = $"{r:x2}{g:x2}{b:x2}{a:x2}";
            }
            Text(s.Substring(at));
        }
        static string Rich(List<KeyValuePair<char, string>> l, int n, int from = 0) { var b = new StringBuilder(); string cur = null; for (int i = from; i < n; i++) { if (l[i].Value != cur) { if (cur != null) b.Append("</color>"); cur = l[i].Value; if (cur != null) b.Append("<color=#").Append(cur).Append('>'); } b.Append(l[i].Key); } if (cur != null) b.Append("</color>"); return b.ToString(); }
        public static string Rich(string s) { var l = new List<KeyValuePair<char, string>>(); Parse(s, l); return Rich(l, l.Count); }
        static string Plain(List<KeyValuePair<char, string>> l) { var b = new StringBuilder(); foreach (var c in l) b.Append(c.Key); return b.ToString(); }

        /* where the first line begins, and the distance of the lines, are measured in pictures of the original: the edit box there adds an inner margin to the place that the layout names (483) */ const float Written = 489.5f;
        /* each portrait has a height of its own and stands on the lower edge of the picture */ void Lay(Vector2 s) { bool face = _portrait.sprite != null; if (face) { Vector2 own = Atlas.Size(_portrait.sprite); Place(_portrait.rectTransform, -s.x, 600 + s.y - own.y, own.x, own.y); } float x = (face ? 200 : 38) - s.x, more = 2 * s.x; /* larger letters: the frame grows upwards, so that a page keeps its four lines */ float k = Options.LetterScale, own2 = Kai != null ? Kai.Size : 20; int letters = Mathf.RoundToInt(own2 * k); float pitch = letters * 1.22f, high = Tall(letters); _dialogText.fontSize = letters; if (_dialogText is GameText g) g.Pitch = pitch; Place((RectTransform)_dialog.transform.Find("frame"), -s.x, 600 + s.y - high, 800 + more, high); Place(_dialogText.rectTransform, x, 600 + s.y - high + Written - 474, (face ? 545 : 695) + more, high - 18); if (_autoStory != null) { Vector2 b = StoryPlate(Fingers.Phone); float right = 800 + s.x - 12 - Ui.Inset.z, y = 600 + s.y - high - 5 - b.y; Place((RectTransform)_speedStory.transform, right - b.x, y, b.x, b.y); Place((RectTransform)_autoStory.transform, right - 2 * b.x - 8, y, b.x, b.y); foreach (Button p in new[] { _autoStory, _speedStory }) { var word = (Text)p.transform.Find("caption").GetComponent<Text>(); word.fontSize = Mathf.RoundToInt(b.y * 0.5f); Place(word.rectTransform, 0, 0, b.x, b.y); } } if (_chars.Count > 0) { _end = End(); if (_shown > _end - _from) _shown = -1; } }
        /// The height of the frame for letters of this size.
        float Tall(int letters) => 126 + Mathf.Max(0, letters - (Kai != null ? Kai.Size : 20)) * 1.22f * DialogLines;
        /// The buttons above the talk: a finger needs more room than a pointer.
        public static Vector2 StoryPlate(bool finger) => (finger ? new Vector2(112, 44) : new Vector2(84, 32)) * Options.ButtonScale;
        public void Talk(string text, Sprite portrait) { Parse(text, _chars); DialogPlain = Plain(_chars); _typed = 0; _shown = -1; _from = _end = 0; _portrait.sprite = portrait; _portrait.enabled = portrait != null; StoryButtons(); Lay(Spare); _dialog.SetActive(true); }
        /// More than fits into the box is shown page by page.
        int _from, _end; const int DialogLines = 4; public int Pages { get; private set; } = 1; public string PagePlain => _from == 0 && _end >= _chars.Count ? DialogPlain : DialogPlain.Substring(_from, _end - _from);
        int End()
        {
            string was = _dialogText.text; float most = _dialogText is GameText g && g.Pitch > 0 ? g.Pitch * DialogLines + 6 : 114; bool Fits(int n) { _dialogText.text = Rich(_chars, n, _from); return _dialogText.preferredHeight <= most; } int lo = _from + 1, hi = _chars.Count; if (Fits(hi)) lo = hi; else while (lo < hi) { int m = (lo + hi + 1) / 2; if (Fits(m)) lo = m; else hi = m - 1; } _dialogText.text = was; return lo;
        }
        public bool NextPage() { if (_end >= _chars.Count) return false; _from = _end; while (_from < _chars.Count - 1 && _chars[_from].Key == '\n') _from++; _end = End(); _typed = 0; _shown = -1; Pages++; return true; }
        public void CompleteText() => _typed = _end - _from;
        public void CloseTalk() { _dialog.SetActive(false); DialogPlain = ""; }
        // ---- the story by itself, faster, or left out
        Button _autoStory, _speedStory; Text _speedWord; void StoryButtons()
        {
            if (_autoStory == null)
            {
                _autoStory = Plate(_dialog.transform, "自动", 0, 0, 58, 22, 13, () => { Options.AutoStory = !Options.AutoStory; Marks(); }); _speedStory = Plate(_dialog.transform, "1 倍", 0, 0, 58, 22, 13, () => { int i = Array.IndexOf(StoryPlay.Speeds, Options.StorySpeed); Options.StorySpeed = StoryPlay.Speeds[(i + 1) % StoryPlay.Speeds.Length]; Marks(); }); _speedWord = _speedStory.transform.Find("caption").GetComponent<Text>();
            }
            Marks(); void Marks() { Lit(_autoStory, Options.AutoStory); Lit(_speedStory, Options.StorySpeed > 1); _speedWord.text = Options.StorySpeed.ToString("0.#") + " 倍"; }
        }
        public bool OnStoryButton(Vector2? at) { if (at == null || _autoStory == null || !_dialog.activeSelf) return false; foreach (Button b in new[] { _autoStory, _speedStory }) if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, at.Value)) return true; return false; }
        public Button AutoStoryButton => _autoStory; public Button SpeedStoryButton => _speedStory;
        /// How long the screen has been held, as a bar of the original with a count above it. It lies over films as well.
        RectTransform _over; LayoutView _holdNote, _holdBar; UnityEngine.UI.Image _holdDark; string _holdText = ""; GameObject _cover; public string HoldText => _over != null && _over.gameObject.activeSelf ? _holdText : ""; public bool Covered => _cover != null && _cover.activeSelf;
        public void Hold(float share, string what)
        {
            if (share <= 0) { if (_over != null && _over.gameObject.activeSelf) _over.gameObject.SetActive(false); return; } if (_over == null) { _over = Box("hold", _full); Stretch(_over); RectTransform s = Box("stage", _over); s.sizeDelta = new Vector2(800, 600); _holdBar = GameData.Root == null ? null : LayoutView.Open(this, s, "JumpHintWindow"); if (_holdBar != null) { Place((RectTransform)_holdBar.transform, 0, -262, 800, 600); _holdDark = _holdBar.At("ImgProgess")?.GetComponent<UnityEngine.UI.Image>(); if (_holdDark != null) { _holdDark.type = UnityEngine.UI.Image.Type.Filled; _holdDark.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal; _holdDark.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Right; } } }
            _over.gameObject.SetActive(true); _over.SetAsLastSibling(); if (_holdDark != null) _holdDark.fillAmount = 1 - share; string t = $"继续按住 {Mathf.Max(1, Mathf.CeilToInt(StoryPlay.Need * (1 - share)))} 秒跳过{what}"; if (t == _holdText && _holdNote != null) return; _holdText = t; if (_holdNote != null) DestroyImmediate(_holdNote.gameObject); _holdNote = Framed(t, 400, 258, 15, 170, out _); if (_holdNote != null) _holdNote.transform.SetParent(_over.GetChild(0), false);
        }
        /// Hides a scene that runs past at once, covering dialogs, portraits and hints so skipping feels seamless.
        public void Cover(bool on)
        {
            if (_cover == null) { if (!on) return; RectTransform r = Box("cover", _full); Stretch(r); r.SetSiblingIndex(_stage.GetSiblingIndex() + 1); var i = r.gameObject.AddComponent<UnityEngine.UI.Image>(); i.color = Color.black; i.raycastTarget = true; _cover = r.gameObject; Text t = Words(r, "正在跳过剧情……", 0, 0, 400, 40, 16, TextAnchor.MiddleCenter, Cream); Center(t.rectTransform, 0, 0, 400, 40); }
            if (on) { int si = _stage.GetSiblingIndex(), ci = _cover.transform.GetSiblingIndex(); _cover.transform.SetSiblingIndex(ci < si ? si : si + 1); }
            if (_cover.activeSelf != on) _cover.SetActive(on);
        }
        /// A new window should not stay covered by an old message.
        public void ToastAway() => _toastLeft = Mathf.Min(_toastLeft, 0.35f);
        LayoutView _note; public string ToastText { get; private set; } = ""; public bool ToastShown => _toastLeft > 0; public bool ToastFramed => _note != null;
        /// A message in the frame of the original (hintWindow). The place is the middle of the frame in shares of the picture, as the scripts give it.
        public void Toast(string s, float seconds = 2.5f, float x = 0.5f, float y = 0.15f)
        {
            if (_note != null) DestroyImmediate(_note.gameObject); _note = null; _toastLeft = seconds; ToastText = s = Rich((s ?? "").Replace("<br/>", "\n")).Trim('\n', ' '); Debug.Log("[toast] " + s); _toast.text = "";
            _note = GameData.Root == null ? null : LayoutView.Open(this, _stage, "hintWindow"); Text t = _note?.Label("EditMessage"); RectTransform f = _note?.At("ImgFrame");
            if (t == null || f == null) { _note?.Close(); _note = null; _toast.text = s; _toastBack.transform.SetAsLastSibling(); _toast.transform.SetAsLastSibling(); float w = Mathf.Clamp(_toast.preferredWidth + 40, 120, 640), h = Mathf.Max(40, _toast.preferredHeight + 16); Place(_toastBack.rectTransform, 400 - w / 2, 288 - h / 2, w, h); return; }
            t.alignment = TextAnchor.MiddleCenter; if (!(t is GameText)) t.fontSize = 14; t.color = new Color32(0xfb, 0xff, 0xd8, 255); _note.Fit("ImgFrame", "EditMessage", s, 520); Vector2 own = f.sizeDelta; Vector2 s2 = Spare, at = OnStage(new Vector2(x, 1 - y)); f.anchoredPosition = new Vector2(Mathf.Clamp(at.x - own.x / 2, -s2.x, 800 + s2.x - own.x), -Mathf.Clamp(at.y - own.y / 2, -s2.y, 600 + s2.y - own.y));
        }
        /// Text in the colours and the font that the original uses on its bright buttons and panels.
        public static readonly Color Ink = new Color(0.04f, 0.09f, 0.15f);
        public Text Words(Transform p, string s, float x, float y, float w, float h, int size, TextAnchor a, Color? c = null) { Text t; if (Kai != null) t = Print(Kai, p, x, y, w, h, size, a); else { t = Label(p, x, y, w, h, size, a); DestroyImmediate(t.GetComponent<Shadow>()); } t.color = c ?? Ink; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.text = s ?? ""; return t; }
        /// The empty button of the original at any length: blue at rest, yellow under the pointer, dark when pressed.
        public Button Plate(Transform p, string text, float x, float y, float w, float h, int size, Action a)
        {
            Sprite rest = Atlas.Ends("duihuakuang0", "wentikuanganniu1", 18); var i = Picture(p, rest, x, y, w, h); i.name = "plate"; i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (rest != null) { i.type = UnityEngine.UI.Image.Type.Sliced; b.transition = Selectable.Transition.SpriteSwap; b.spriteState = new SpriteState { highlightedSprite = Atlas.Ends("duihuakuang0", "wentikuanganniu2", 18), pressedSprite = Atlas.Ends("duihuakuang0", "wentikuanganniu3", 18) }; } else i.color = new Color(0.45f, 0.75f, 0.88f, 0.95f);
            Words(i.transform, text, 0, 0, w, h, size, TextAnchor.MiddleCenter).name = "caption"; if (a != null) b.onClick.AddListener(() => { Heard(); a(); }); i.gameObject.AddComponent<Refusal>().Of = b; return b;
        }
        public static void Lit(Button b, bool on) { if (b != null && b.targetGraphic is UnityEngine.UI.Image i) { /* the button itself swaps the picture over this one, so the mark has to be the picture at rest */ AtRest k = b.GetComponent<AtRest>(); if (k == null) { k = b.gameObject.AddComponent<AtRest>(); k.Picture = i.sprite; } i.sprite = on && b.spriteState.highlightedSprite != null ? b.spriteState.highlightedSprite : k.Picture; } }
        public sealed class AtRest : MonoBehaviour { public Sprite Picture; }
        /// The colours of a button, from its first picture on. A new button is white and fades from there by itself: one that is clear at rest would lie over the words under it for a moment, first white and then dark.
        public static void Tint(Button b, ColorBlock c) { float fade = c.fadeDuration; c.fadeDuration = 0; b.colors = c; c.fadeDuration = fade; b.colors = c; }
        /// A line in the frame that the original uses for its hints, with its middle at this place of the stage. Null without the data.
        LayoutView Framed(string s, float x, float y, int size, float room, out RectTransform frame)
        {
            frame = null; LayoutView v = GameData.Root == null || string.IsNullOrEmpty(s) ? null : LayoutView.Open(this, _stage, "hintWindow"); Text t = v?.Label("EditMessage"); RectTransform f = v?.At("ImgFrame"); if (t == null || f == null) { v?.Close(); return null; }
            t.alignment = TextAnchor.MiddleCenter; t.fontSize = size; t.color = Cream; v.Fit("ImgFrame", "EditMessage", s, 520, 0, room); Vector2 own = f.sizeDelta; Place(f, x - own.x / 2, y - own.y / 2, own.x, own.y); v.transform.SetSiblingIndex(_place.transform.GetSiblingIndex() + 1); frame = f; return v;
        }
        /// A short word about something that the player has just turned: the loudness, the walk. It leaves the messages of the game alone.
        LayoutView _wordBox; float _wordLeft; public string WordText { get; private set; } = ""; public void Notice(string s) { if (_wordBox != null) DestroyImmediate(_wordBox.gameObject); WordText = s ?? ""; _wordLeft = 1.4f; _wordBox = Framed(WordText, 400, 74 - Spare.y, 14, 90, out _); }
        static readonly Color Cream = new Color32(0xfb, 0xff, 0xd8, 255); /* a window or a fight has the picture */ public bool PlaceAside; LayoutView _placeBox, _promptBox; CanvasGroup _placeFade; string _promptText = ""; public string PromptText => _promptText; public bool PromptFramed => _promptBox != null; public bool PlaceFramed => _placeBox != null && _placeLeft > 0; public string PlaceText { get; private set; } = "";
        /// The name of a place, at the upper edge of the picture.
        public void ShowPlace(string s)
        {
            if (Main.Instance != null && Main.Instance.Story.Skipping) return;
            if (_placeBox != null) DestroyImmediate(_placeBox.gameObject); PlaceText = s ?? ""; _placeLeft = PlaceText.Length > 0 ? 3 : 0; _placeBox = Framed(PlaceText, 400, (RunInfo.OnTop ? 46 : 34) - Spare.y, 17, 120, out _); _place.text = _placeBox == null ? PlaceText : ""; if (_placeBox != null) { _placeFade = _placeBox.gameObject.AddComponent<CanvasGroup>(); _placeFade.alpha = 0; _placeFade.blocksRaycasts = false; }
        }
        /// What the confirm key would do now, at the feet of the leader. Empty: nothing.
        public void Prompt(string s) { if (_promptText == s) return; _promptText = s ?? ""; if (_promptBox != null) DestroyImmediate(_promptBox.gameObject); _promptBox = Framed(Rich(_promptText), 400, 415, 14, 0, out _); _prompt.text = _promptBox == null ? _promptText : ""; }
        public void Fade(Color c, bool outward, float seconds) { _fadeColor = c; _fadeFrom = outward ? 0 : 1; _fadeTo = outward ? 1 : 0; _fadeT = 0; _fadeLength = Mathf.Max(0.01f, seconds); /* nobody sees it go dark behind the loading picture */ if (outward && Veiled) _fadeT = _fadeLength; }
        /// The picture is dark, or on its way there, and stays so until somebody lets it in again.
        public bool Dims => _fadeTo > 0.5f; public void Lighten(float seconds) { if (Dims) Fade(_fadeColor, false, seconds); }
        /// A window that a script opens behind a dark picture lies before it, with all that are opened from there.
        public void Lift(RectTransform layer) { layer.SetAsLastSibling(); layer.SetSiblingIndex(_stage.GetSiblingIndex()); }
        public bool Lifted(Transform layer) => layer.GetSiblingIndex() > _fade.transform.GetSiblingIndex();
        RawImage _still; float _stillFor;
        /// The last picture of the field stays in sight while something else is made ready behind it.
        public void Still(Texture2D t) { Unstill(0); RectTransform r = Box("still", _full); Stretch(r); r.SetSiblingIndex(_fade.transform.GetSiblingIndex()); _still = r.gameObject.AddComponent<RawImage>(); _still.texture = t; _still.raycastTarget = false; }
        /// Takes it away, slowly or at once. False when there was none.
        public bool Unstill(float seconds) { if (_still == null) return false; if (seconds > 0) { _stillFor = seconds; return true; } Destroy(_still.texture); Destroy(_still.gameObject); _still = null; _stillFor = 0; return true; }
        public bool Standing => _still != null; public bool LoadingShown => _loading.activeSelf;
        public void ClearFade() { _fadeT = _fadeLength = 1; _fadeTo = 0; }
        CanvasGroup _veil, _waitFade; UnityEngine.UI.Image _veilBack; float _lift, _plain = -1, _art = 1;
        /// The loading picture hides everything; while it dissolves it does not count any more.
        public bool Veiled => _loading.activeSelf && _lift <= 0; /* for the tests: how much of it is there */ public float Veil => _loading.activeSelf ? _veil.alpha : 0;
        /// The colour that a story has left on the screen stays there while the next place is loaded, without the loading picture, which comes only when it takes long.
        public void Plainly() { _plain = 0; _plainColor = _fadeColor; } Color _plainColor;
        /// Lets the loading picture dissolve over what is behind it.
        public void Uncover(float seconds) { if (!_loading.activeSelf) return; if (seconds > 0) { if (_lift <= 0) _lift = seconds; _veil.blocksRaycasts = false; return; } _loading.SetActive(false); _lift = 0; _plain = -1; }
        /// Quiet: all is loaded, but the story takes its time behind the dark picture, so the bar goes away.
        public void Loading(bool on, float progress, bool quiet = false) { if (!on) { Uncover(0); return; } bool fresh = !_loading.activeSelf || _lift > 0; _loading.SetActive(true); if (quiet) _art = Mathf.Max(0, _art - Mathf.Min(0.05f, Time.unscaledDeltaTime) / 0.5f); if (fresh) { _lift = 0; _art = 1; _veil.alpha = 1; _veil.blocksRaycasts = true; } if (_plain >= 0) _plain += Time.unscaledDeltaTime; _veilBack.color = _plain >= 0 ? _plainColor : Color.black; _waitFade.alpha = _plain >= 0 ? Mathf.Clamp01((_plain - 3) * 2) * _art : _art; { _loading.transform.SetAsLastSibling(); Center(_bar, -150 + 150 * progress, -40, 300 * progress, 4); if (_wait != null) { RectTransform m = _wait.At("ImgMask"), p = _wait.At("ImgPoser"); float k = Mathf.Clamp01(progress); if (m != null) Place(m, 20 + 258 * k, 5, 258 * (1 - k), 12); if (p != null) { Place(p, 208 + 258 * k, 452, 85, 85); _wait.Image("ImgPoser", Atlas.Get("maimai0", "juaner" + ((int)(Time.unscaledTime * 8) % 4 + 1))); } } } }
/// A film chosen by the player has the original frame with its buttons around it.
        public bool Frame; LayoutView _film; RectTransform _filmBack;
        public void MovieFrame(Texture2D t)
        {
            bool on = t != null; if (_movie.gameObject.activeSelf != on) _movie.gameObject.SetActive(on); if (!on) { Unframe(); Frame = false; if (_filmBack != null) Destroy(_filmBack.gameObject); _filmBack = null; _film = null; return; } Movie m = Main.Instance.Movie; _movie.transform.SetAsLastSibling(); _movie.texture = t; _movie.color = Color.white; _movie.uvRect = new Rect(0, 1, 1, -1); float sa = Main.Instance.Rig.Camera.aspect, a = 4f / 3f; if (t.width > t.height * 1.5f) a = (float)t.width / t.height; RectTransform r = _movie.rectTransform;
            if (Frame && _film == null) { _filmBack = Box("film", _full); Stretch(_filmBack); var dark = _filmBack.gameObject.AddComponent<UnityEngine.UI.Image>(); dark.color = Color.black; dark.raycastTarget = true; RectTransform s = Box("stage", _filmBack); s.sizeDelta = new Vector2(800, 600); _film = LayoutView.Open(this, s, "MoviePlayWindow"); if (_film == null) Frame = false; else { foreach (UnityEngine.UI.Image i in _film.GetComponentsInChildren<UnityEngine.UI.Image>()) if (i.sprite == null) i.color = Color.clear; _film.Click("BtnPause", () => m.Paused = true); _film.Click("BtnPlay", () => m.Paused = false); _film.Click("BtnClose", m.Close); } }
            if (Frame && _film != null) { _film.Glow("BtnPause", m.Paused); _filmBack.SetAsLastSibling(); if (r.parent != _filmBack) { r.SetParent(_filmBack, false); r.SetAsFirstSibling(); } r.SetAsFirstSibling(); Vector2 more = Spare; float h = Mathf.Min(540 + 2 * more.y, (783 + 2 * more.x) / a); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(h * a, h); return; }
            float w = Mathf.Min(1, a / sa), k = Mathf.Min(1, sa / a); r.anchorMin = new Vector2((1 - w) / 2, (1 - k) / 2); r.anchorMax = new Vector2((1 + w) / 2, (1 + k) / 2); r.offsetMin = r.offsetMax = Vector2.zero;
        }
        /// The film picture goes back to its place before the frame is taken away.
        void Unframe() { if (_movie.transform.parent != _full) { _movie.transform.SetParent(_full, false); } }

        float _lastFade = -1, _lastPlaceAlpha = -1;
        void Update()
        {
            float dt = Time.unscaledDeltaTime; bool covered = Veiled; if (_lift > 0) { _veil.alpha -= Mathf.Min(dt, 0.05f) / _lift; if (_veil.alpha <= 0) Uncover(0); } /* what is let in begins when it can be seen */ if (_fadeT < _fadeLength && !(covered && _fadeTo < 0.5f)) _fadeT += Time.deltaTime; float k = _fadeT >= _fadeLength ? _fadeTo : Mathf.Lerp(_fadeFrom, _fadeTo, Mathf.Clamp01(_fadeT / _fadeLength));
            if (Mathf.Abs(k - _lastFade) > 0.0005f || _fade.color.r != _fadeColor.r || _fade.color.g != _fadeColor.g || _fade.color.b != _fadeColor.b) { _lastFade = k; _fade.color = new Color(_fadeColor.r, _fadeColor.g, _fadeColor.b, k); _fade.enabled = k > 0.002f; }
            if (_still != null && _stillFor > 0) { float a = _still.color.a - Mathf.Min(dt, 0.05f) / _stillFor; if (a <= 0) Unstill(0); else _still.color = new Color(1, 1, 1, a); }
            if (_dialog.activeSelf) { if (!covered) _typed += Time.deltaTime * 45; int n = Mathf.Min(_end - _from, (int)_typed); if (n != _shown) { _shown = n; _dialogText.text = Rich(_chars, _from + n, _from); } Sprite p = _arrows[(int)(Time.unscaledTime * 3) % 2]; bool showClick = p != null && TextComplete; if (_click.enabled != showClick) _click.enabled = showClick; if (showClick && _click.sprite != p) _click.sprite = p; }
            if (_wordBox != null && (_wordLeft -= Time.unscaledDeltaTime) <= 0) { _wordBox.Close(); _wordBox = null; WordText = ""; }
            if (_toastLeft > 0 && !covered) _toastLeft -= dt; bool plainToast = _toastLeft > 0 && _note == null; if (_toast.enabled != plainToast) _toast.enabled = _toastBack.enabled = plainToast; if (_note != null && _toastLeft <= 0) { _note.Close(); _note = null; }
            if (_placeLeft > 0) { if (!covered) _placeLeft -= dt; float pa = Mathf.Clamp01(_placeLeft); if (!_place.enabled) _place.enabled = true; if (Mathf.Abs(pa - _lastPlaceAlpha) > 0.002f) { _lastPlaceAlpha = pa; _place.color = new Color(1, 0.95f, 0.75f, pa); } if (_placeBox != null) { if (_placeLeft <= 0) { _placeBox.Close(); _placeBox = null; } else _placeFade.alpha = PlaceAside ? 0 : Mathf.Min(Mathf.Clamp01(_placeLeft * 2), Mathf.Clamp01((3 - _placeLeft) * 4)); } }
            else { if (_place.enabled) { _place.enabled = false; _lastPlaceAlpha = -1; } if (_placeBox != null) { _placeBox.Close(); _placeBox = null; } }
        }

        // ---- menus
        /// The menu of the title is not one of the questions that lie above everything: windows and questions open over it.
        GameObject _title; readonly List<Button> _titleButtons = new List<Button>(); public int TitleFocus { get; private set; } public int TitleChoice = -1; public bool TitleOpen => _title != null; public bool TitleShown => _title != null && _title.activeSelf; public Transform TitleLayer => _title == null ? null : _title.transform;
        public void CloseTitle() { if (_title != null) Destroy(_title); _title = null; _titleButtons.Clear(); TitleChoice = -1; }
        /// Shows the original menu of the title and, in the same manner, the buttons that the original does not have. Returns the button names in order.
        public List<string> OpenTitle(string file, bool black, params (string name, string text)[] more)
        {
            CloseTitle(); RectTransform layer = Layer("title", out RectTransform s); _title = layer.gameObject; if (black) { var bg = Picture(layer, null, 0, 0, 0, 0); Stretch(bg.rectTransform); bg.color = Color.black; bg.transform.SetAsFirstSibling(); } var names = new List<string>(); Atlas.Window w = Atlas.Layout(file); var made = new Dictionary<Atlas.Window, RectTransform>(); if (w != null) { Build(w, s, names, made); Edges.Title(s, w, made); }
            if (names.Count == 0) { Text t = Label(s, 200, 120, 400, 60, 34, TextAnchor.MiddleCenter); t.text = "仙剑奇侠传四"; string[] n = { "BtnNewGame", "BtnLoadGame", "BtnExit" }, c = { "新的开始", "旧的回忆", "离开游戏" }; for (int i = 0; i < 3; i++) { Pill(s, c[i], 351, 280 + i * 44); names.Add(n[i]); } }
            for (int i = 0; i < more.Length; i++) { Pill(s, more[i].text, 400 + (i - more.Length / 2f) * 112 + 7, 550); names.Add(more[i].name); } TitlePoint(0); return names;
        }
        void Pill(Transform s, string text, float x, float y) { Sprite rest = Atlas.Get("biaoti0", "xiaoanniu"); var i = Picture(s, rest, x, y, 98, 36); if (rest == null) i.color = new Color(0.62f, 0.72f, 0.95f, 0.9f); Text t = Words(i.transform, text, 0, 0, 98, 35, 16, TextAnchor.MiddleCenter, new Color(0.13f, 0.1f, 0.3f)); TitleButton(i, Atlas.Get("biaoti0", "xiaoanniu2"), Atlas.Get("biaoti0", "xiaoanniu3")); }
        void TitleButton(UnityEngine.UI.Image i, Sprite hot, Sprite down) { int n = _titleButtons.Count; i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None }; b.onClick.AddListener(() => { Heard(); TitleChoice = n; }); _titleButtons.Add(b); var l = i.gameObject.AddComponent<TitleLook>(); l.Face = i; l.Faces = new[] { i.sprite, hot, down }; l.Over = () => TitlePoint(n); }
        public void TitlePoint(int i) { if (_titleButtons.Count == 0) return; TitleFocus = (i + _titleButtons.Count) % _titleButtons.Count; for (int k = 0; k < _titleButtons.Count; k++) _titleButtons[k].GetComponent<TitleLook>().Focus = k == TitleFocus; }
        /// The frames of the windows are drawn in the same places as the branches of the title, so it steps aside for them.
        public void TitleVisible(bool on) { if (_title != null && _title.activeSelf != on) _title.SetActive(on); }
        public void TitlePress(int i) { if (i >= 0 && i < _titleButtons.Count) _titleButtons[i].onClick.Invoke(); }
        /* what the way back means in a list; below 0 it means nothing */ public int Escape = -1; public void CloseMenu() { if (_menu != null) Destroy(_menu); _menu = null; _ask = null; Escape = -1; _buttons.Clear(); }
        bool _barMenu; Transform NewMenu(bool dim) { CloseMenu(); _barMenu = false; MenuChoice = -1; Focus = 0; var r = Box("menu", _full); Stretch(r); _menu = r.gameObject; if (dim) { var i = _menu.AddComponent<UnityEngine.UI.Image>(); i.color = new Color(0, 0, 0, 0.45f); } var s = Box("stage", r); s.sizeDelta = new Vector2(800, 600); return s; }
        public void Choose(string title, IList<string> items, int focus)
        {
            Heard("wa03"); Transform s = NewMenu(true); Sprite head = Atlas.Get("kuang20", "questionhead"), body = Atlas.Get("kuang20", "questionbody"), foot = Atlas.Get("kuang20", "questionfoot"); bool art = head != null && body != null && foot != null; string ask = Rich(title ?? ""); Text probe = Label(s, 0, 0, 1000, 40, 17, TextAnchor.MiddleCenter); probe.horizontalOverflow = HorizontalWrapMode.Overflow; float wide = 0; probe.text = ask; wide = probe.preferredWidth; foreach (string i in items) { probe.text = Rich(i); wide = Mathf.Max(wide, probe.preferredWidth); } DestroyImmediate(probe.gameObject);
            float w = Mathf.Clamp(wide + 70, 278, 560), h = Mathf.Clamp(440f / Mathf.Max(1, items.Count), 24, 32); Text q = Label(s, 400 - w / 2 + 30, 0, w - 60, 25, 17, TextAnchor.MiddleCenter); q.text = ask; float text = Mathf.Max(24, q.preferredHeight), high = text + 34, all = high + items.Count * h + 26, top = Mathf.Max(8, 290 - all / 2), left = 400 - w / 2;
            if (art) { Picture(s, head, left, top, w, high); Picture(s, body, left, top + high, w, items.Count * h); Picture(s, foot, left, top + high + items.Count * h, w, 26); } else { var bg = Picture(s, null, left, top, w, all); bg.color = new Color(0.06f, 0.05f, 0.04f, 0.88f); }
            Place(q.rectTransform, left + 30, top + 14, w - 60, text); q.transform.SetAsLastSibling(); q.color = art ? new Color(0.05f, 0.1f, 0.16f) : Color.white; if (art) Destroy(q.GetComponent<Shadow>()); Sprite bar = Atlas.Get("gy0", "xuanzhekuang");
            for (int i = 0; i < items.Count; i++) { int n = i; var img = Picture(s, bar, left + 26, top + high + i * h, w - 52, h); img.color = bar != null ? Color.white : new Color(0.35f, 0.28f, 0.16f, 0.9f); Clickable(img, n); Text t = Label(img.transform, 0, 0, w - 52, h, 17, TextAnchor.MiddleCenter); t.text = Rich(items[i]); t.horizontalOverflow = HorizontalWrapMode.Overflow; if (art) { Destroy(t.GetComponent<Shadow>()); t.color = new Color(0.05f, 0.08f, 0.12f); } } _barMenu = bar != null; Highlight(Mathf.Clamp(focus, 0, Mathf.Max(0, items.Count - 1)));
        }
        /// A question with yes and no in the original box; longer texts take the list. The answer is 0 or 1.
        public void Ask(string text, int focus, float x = 263, float y = 236)
        {
            Heard("wa03"); Transform s = NewMenu(true); LayoutView v = LayoutView.Open(this, s, "CommonDialog"); Text t = v?.Label("Message"); if (t == null || !v.Buttons.ContainsKey("BtYes") || !v.Buttons.ContainsKey("BtNo")) { Choose(text, new[] { "确定", "取消" }, focus); return; }
            v.On("BtOk", false); t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.fontSize = 14; t.color = new Color(0.93f, 0.97f, 1); t.lineSpacing = 1.1f; t.text = Rich((text ?? "").TrimEnd('。')).Replace(' ', '\u00a0'); if (t.preferredHeight > 40) { Choose(text, new[] { "确定", "取消" }, focus); return; }
            Place((RectTransform)v.transform, x, y, 800, 600); _ask = v; for (int i = 0; i < 2; i++) { int n = i; Button b = v.Buttons[i == 0 ? "BtYes" : "BtNo"]; b.onClick.AddListener(() => { Heard(); MenuChoice = n; }); _buttons.Add(b); } Highlight(focus);
        }
        RectTransform _page; float _pageTop, _pageHeight; public bool Reading => _menu != null && _page != null;
        /// A long text on the original tutorial panel; scrolls with the wheel, the move keys or a finger.
        public void Read(string text)
        {
            Heard("wa04"); Transform s = NewMenu(true); var panel = Picture(s, null, 62, 80, 682, 420); panel.color = new Color(0.93f, 0.9f, 0.8f, 0.97f); foreach (var p in new[] { ("3kuangshang", 0f, 36f), ("5kuangxia", 382f, 38f) }) { Sprite q = Atlas.Get("biaoti0", p.Item1); if (q != null) Picture(panel.transform, q, 0, p.Item2, 682, p.Item3); }
            var view = Box("view", panel.transform); Place(view, 40, 42, 602, 334); view.gameObject.AddComponent<RectMask2D>(); Text t = Label(view, 0, 0, 602, 10, 18, TextAnchor.UpperLeft); t.color = new Color(0.12f, 0.08f, 0.05f); Destroy(t.GetComponent<Shadow>()); t.lineSpacing = 1.15f; t.text = Rich(text.Replace("\r", "").Trim('\n', ' ')); _page = t.rectTransform; _pageHeight = t.preferredHeight; _page.sizeDelta = new Vector2(602, _pageHeight); _pageTop = 0;
            var hit = Picture(view, null, 0, 0, 602, 334); hit.color = Color.clear; hit.raycastTarget = true; hit.gameObject.AddComponent<PressArea>().Drag = e => Scroll(e.delta.y); Button ok = Plate(s, "知道了", 335, 512, 130, 30, 16, () => MenuChoice = 0); _buttons.Add(ok); Highlight(0);
        }
        public void Scroll(float d) { if (!Reading || d == 0) return; _pageTop = Mathf.Clamp(_pageTop + d, 0, Mathf.Max(0, _pageHeight - 334)); _page.anchoredPosition = new Vector2(0, _pageTop); }
        void Clickable(UnityEngine.UI.Image i, int n) { i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => { Heard(); MenuChoice = n; }); _buttons.Add(b); }
        public void Highlight(int i) { if (_buttons.Count == 0) return; Focus = (i + _buttons.Count) % _buttons.Count; if (_ask != null) { _ask.Focus = Focus == 0 ? "BtYes" : "BtNo"; return; } for (int k = 0; k < _buttons.Count; k++) { if (_buttons[k].transition == Selectable.Transition.SpriteSwap) { Lit(_buttons[k], k == Focus); continue; } var c = _buttons[k].colors; if (_barMenu) { c.normalColor = k == Focus ? Color.white : Color.clear; c.pressedColor = c.highlightedColor = c.selectedColor = Color.white; c.fadeDuration = 0; _buttons[k].colors = c; continue; } c.normalColor = k == Focus ? Color.white : new Color(0.62f, 0.62f, 0.62f); c.highlightedColor = c.selectedColor = Color.white; _buttons[k].colors = c; } }
        public void Confirm() { if (_buttons.Count > 0) { Heard(); MenuChoice = Focus; } }
        /// Escape on a question with yes and no means no.
        public void Refuse() { if (_ask != null) { Heard(); MenuChoice = 1; } else if (_menu != null && Escape >= 0) { Heard(); MenuChoice = Escape; } }
        void Build(Atlas.Window w, Transform p, List<string> names, Dictionary<Atlas.Window, RectTransform> made)
        {
            var r = made[w] = Box(w.Name, p); Place(r, w.Area.x, w.Area.y, w.Area.width, w.Area.height); bool button = w.Type.EndsWith("Button", StringComparison.Ordinal); Sprite n = Atlas.Named(w, "olNormalImage", "Image", "NormalImage");
            if (n != null) { var i = r.gameObject.AddComponent<UnityEngine.UI.Image>(); i.sprite = n; i.raycastTarget = false; if (button) { TitleButton(i, Atlas.Named(w, "olHighlightImage", "HoverImage"), Atlas.Named(w, "olPushedImage", "PushedImage")); i.GetComponent<TitleLook>().Sharpen(this, w.Name, r.sizeDelta); names.Add(w.Name); } } foreach (Atlas.Window c in w.Children) Build(c, r, names, made);
        }

        // ---- touch controls
        public Fingers Fingers { get; private set; } public void EnableTouch(Main g) { Fingers = Fingers.Create(g, (RectTransform)_touch.transform); }
        static readonly Vector2 Cut = Notch(); static Vector2 Notch() { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-cutout"); if (i < 0 || i + 1 >= a.Length) return Vector2.zero; string[] p = a[i + 1].Split(','); return new Vector2(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[p.Length - 1], System.Globalization.CultureInfo.InvariantCulture)); }
        /// What a camera hole or round corners take from the picture: left, bottom, right and top, in units of the stage. A test asks for it with -cutout left,right.
        public static Vector4 Inset { get { Rect s = Screen.safeArea; float u = Unit; return new Vector4(Mathf.Max(0, s.xMin * u) + Cut.x, Mathf.Max(0, s.yMin * u), Mathf.Max(0, (Screen.width - s.xMax) * u) + Cut.y, Mathf.Max(0, (Screen.height - s.yMax) * u)); } }
        public static void Fill(RectTransform r) => Stretch(r);
    }
}
