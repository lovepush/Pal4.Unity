// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Text in the fonts of the player's own game data.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Pal4.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Pal4.Game
{
    /// A font of ui.cpk with the pictures of the characters used so far on one sheet.
    public sealed class GameFont
    {
        public struct Cell { public bool Has; public float Advance; public int Left, Top, Width, Height; public Rect Uv; }
        const int Side = 2048; readonly TrueType _face; readonly Dictionary<long, Cell> _cells = new Dictionary<long, Cell>(); Texture2D _sheet; int _x, _y, _row; public readonly string Name; public readonly int Size; /* grows when the sheet was emptied, so everything has to be drawn again */ public int Round { get; private set; } bool _changed; public event Action Cleared;
        public Texture2D Sheet { get { if (_sheet == null) { _sheet = new Texture2D(Side, Side, TextureFormat.Alpha8, false) { name = Name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; Empty(); } return _sheet; } }
        public float Ascent => _face.Ascent / (float)_face.Units; public float Descent => _face.Descent / (float)_face.Units; public float Line => Ascent + Descent;
        GameFont(string name, int size, byte[] file) { Name = name; Size = size; _face = new TrueType(file); }
        /// A font file of a pack. Null when it cannot be read.
        public static GameFont From(string name, int size, string file) { try { return new GameFont(name, size, File.ReadAllBytes(file)); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"font {name}: {e.Message}"); return null; } }
        /// Reads fonts\<name>.font and the file it names. Null when the data has none; then the font of the system is used.
        public static GameFont Open(string name)
        {
            try { byte[] d = GameData.Read("ui.cpk", "fonts\\" + name + ".font"); if (d == null) return null; string t = Gbk.Decode(d); Match m = Regex.Match(t, "Filename=\"([^\"]+)\""), s = Regex.Match(t, "Size=\"(\\d+)\""); if (!m.Success) return null; string file = m.Groups[1].Value.Replace('/', '\\'); file = file.Substring(file.LastIndexOf('\\') + 1); byte[] b = GameData.Read("ui.cpk", "fonts\\" + file); if (b == null) { Debug.LogWarning("font missing: " + file); return null; } var f = new GameFont(name, s.Success ? int.Parse(s.Groups[1].Value) : 13, b); Debug.Log($"[font] {name} {file} size {f.Size} line {f.Line * f.Size:0.0}"); return f; }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"font {name}: {e.Message}"); return null; }
        }
        void Empty() { _cells.Clear(); _x = _y = _row = 0; _sheet.SetPixelData(new byte[Side * Side], 0); _changed = true; Round++; Cleared?.Invoke(); }
        public Cell Get(char c, int pixels)
        {
            long key = (long)pixels << 16 | c; if (_cells.TryGetValue(key, out Cell r)) return r; Texture2D t = Sheet; int g = _face.Glyph(c); r = new Cell { Has = g != 0 || c == ' ', Advance = _face.Advance(g) * pixels }; if (c == '\u00a0' || c == '\u3000') { r.Has = true; if (g == 0) r.Advance = c == '\u3000' ? pixels : pixels / 2f; } TrueType.Shape s = g == 0 ? default : _face.Draw(g, pixels);
            if (s.Cover != null && s.Width + 1 < Side && s.Height + 1 < Side)
            {
                if (_x + s.Width + 1 > Side) { _x = 0; _y += _row; _row = 0; } if (_y + s.Height + 1 > Side) Empty(); var to = t.GetPixelData<byte>(0); for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) to[(_y + s.Height - 1 - y) * Side + _x + x] = s.Cover[y * s.Width + x];
                r.Left = s.Left; r.Top = s.Top; r.Width = s.Width; r.Height = s.Height; r.Uv = new Rect(_x / (float)Side, _y / (float)Side, s.Width / (float)Side, s.Height / (float)Side); _x += s.Width + 1; _row = Mathf.Max(_row, s.Height + 1); _changed = true;
            }
            _cells[key] = r; return r;
        }
        /// How far the middle of the characters lies above the middle of their line: the fonts leave more room below than above.
        public float Rise(int pixels) { Cell c = Get('国', pixels); return c.Height == 0 ? 0 : c.Top - c.Height / 2f - (Ascent - Descent) / 2 * pixels; }
        public void Flush() { if (_changed && _sheet != null) _sheet.Apply(false, false); _changed = false; }
    }

    /// Text in a font of the system that stands in the middle of its place when it is meant to: such fonts keep more room above the characters than below, so everything stood a little low beside the pictures of its line.
    public sealed class LevelText : Text
    {
        static readonly Dictionary<(string, int, int), int> Low = new Dictionary<(string, int, int), int>(); static readonly TextGenerator Measure = new TextGenerator(8);
        /// How many dots a character stands above the middle of its line, negative when it stands below.
        int Lift()
        {
            float k = pixelsPerUnit; var key = (font.name, fontSize, Mathf.RoundToInt(k * 1000)); if (Low.TryGetValue(key, out int v)) return v; TextGenerationSettings s = GetGenerationSettings(new Vector2(400, 200)); s.textAnchor = TextAnchor.MiddleCenter; s.pivot = new Vector2(0.5f, 0.5f); s.richText = false; s.lineSpacing = 1; Measure.Invalidate(); if (!Measure.PopulateWithErrors("国", s, gameObject)) return 0;
            IList<UIVertex> q = Measure.verts; if (q.Count < 4) return 0; float low = float.MaxValue, high = float.MinValue; for (int i = 0; i < 4; i++) { low = Mathf.Min(low, q[i].position.y); high = Mathf.Max(high, q[i].position.y); } if (high - low < 1) return 0; return Low[key] = Mathf.RoundToInt((low + high) / 2);
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            base.OnPopulateMesh(v); if (font == null || !font.dynamic || (int)alignment / 3 != 1 || v.currentVertCount == 0) return; int lift = Lift(); if (lift == 0) return; float d = -lift / pixelsPerUnit; UIVertex p = default; for (int i = 0; i < v.currentVertCount; i++) { v.PopulateUIVertex(ref p, i); p.position.y += d; v.SetUIVertex(p, i); }
        }
    }
    /// Behaves like the usual text, but takes the characters from a font of the game. Knows colours and sizes in the text.
    public sealed class GameText : Text
    {
        GameFont _face; public GameFont Face { get => _face; set { if (_face == value) return; if (isActiveAndEnabled && _face != null) _face.Cleared -= OnFontCleared; _face = value; if (isActiveAndEnabled && _face != null) _face.Cleared += OnFontCleared; SetAllDirty(); } } float _pitch; /* distance of the lines; 0 is the height of the font */ public float Pitch { get => _pitch; set { _pitch = value; SetVerticesDirty(); } } float _drawn; int _round; public int Lines { get; private set; }
        protected override void OnEnable() { base.OnEnable(); if (_face != null) _face.Cleared += OnFontCleared; }
        protected override void OnDisable() { if (_face != null) _face.Cleared -= OnFontCleared; base.OnDisable(); }
        void OnFontCleared() { if (this != null && isActiveAndEnabled && !CanvasUpdateRegistry.IsRebuildingGraphics()) SetVerticesDirty(); }
        public override Texture mainTexture => _face != null ? _face.Sheet : base.mainTexture; float Scale => canvas == null ? 1 : Mathf.Max(0.1f, pixelsPerUnit);
        struct Item { public char C; public Color32 Color; public int Size; public float X; } static readonly Regex Tag = new Regex("<(/?)(color|size|b|i)(?:=#?([0-9a-zA-Z]+))?>");
        List<Item> Read(string s, Color32 plain, float scale)
        {
            var l = new List<Item>(); var colours = new Stack<Color32>(); var sizes = new Stack<int>(); Color32 c = plain; int z = Mathf.Max(1, Mathf.RoundToInt(fontSize * scale)), at = 0; void Put(int end) { for (; at < end; at++) if (s[at] != '\r') l.Add(new Item { C = s[at], Color = c, Size = z }); }
            if (supportRichText) foreach (Match m in Tag.Matches(s)) { Put(m.Index); at = m.Index + m.Length; string v = m.Groups[3].Value; bool ends = m.Groups[1].Length > 0; if (m.Groups[2].Value == "color") { if (ends) { if (colours.Count > 0) c = colours.Pop(); } else { colours.Push(c); if ((v.Length == 6 || v.Length == 8) && uint.TryParse(v, NumberStyles.HexNumber, null, out uint h)) { if (v.Length == 6) h = h << 8 | 255; c = new Color32((byte)(h >> 24), (byte)(h >> 16), (byte)(h >> 8), (byte)((h & 255) * plain.a / 255)); } } } else if (m.Groups[2].Value == "size") { if (ends) { if (sizes.Count > 0) z = sizes.Pop(); } else { sizes.Push(z); if (int.TryParse(v, out int n)) z = Mathf.Max(1, Mathf.RoundToInt(n * scale)); } } } Put(s.Length); return l;
        }
        static bool Word(char c) => c < 128 && c > ' '; static bool Stays(char c) => "，。、；：？！”’）》」』…,.;:?!)".IndexOf(c) >= 0;
        /// Breaks the text into lines and gives each character its place. Returns first and last index of each line and its width, in pixels.
        List<(int from, int to, float width)> Break(List<Item> l, float room)
        {
            var o = new List<(int, int, float)>(); int from = 0; float x = 0; for (int i = 0; i < l.Count; i++)
            {
                Item t = l[i]; if (t.C == '\n') { o.Add((from, i, x)); from = i + 1; x = 0; continue; } float a = _face.Get(t.C, t.Size).Advance;
                if (x + a > room + 0.5f && i > from && t.C != ' ') { int cut = i; if (Word(t.C)) { int k = i; while (k > from && Word(l[k - 1].C)) k--; if (k > from) cut = k; } else if (Stays(t.C) && i - 1 > from && !Word(l[i - 1].C)) cut = i - 1; float w = cut < l.Count && cut < i ? l[cut].X : x; o.Add((from, cut, w)); from = cut; x = 0; for (int k = cut; k < i; k++) { Item q = l[k]; q.X = x; l[k] = q; x += _face.Get(q.C, q.Size).Advance; } } t.X = x; l[i] = t; x += a;
            }
            o.Add((from, l.Count, x)); return o;
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            if (_face == null) { base.OnPopulateMesh(v); return; } v.Clear(); float k = Scale; _drawn = k; Rect r = rectTransform.rect; string s = text ?? ""; float size = Mathf.Max(1, Mathf.RoundToInt(fontSize * k)); float rise = 0; List<Item> l = null; List<(int from, int to, float width)> lines = null; for (int tries = 0; tries < 2; tries++) { int round = _face.Round; rise = _face.Rise((int)size); l = Read(s, color, k); lines = Break(l, horizontalOverflow == HorizontalWrapMode.Wrap ? r.width * k : float.MaxValue); if (round == _face.Round) break; } _round = _face.Round; Lines = lines.Count;
            float high = _face.Line * size, pitch = _pitch > 0 ? _pitch * k : Mathf.Round(high * lineSpacing), all = high + pitch * (lines.Count - 1); int column = (int)alignment % 3, row = (int)alignment / 3; float top = r.yMax * k - (row == 0 ? 0 : row == 1 ? (r.height * k - all) / 2 + rise : r.height * k - all); Vector2 snap = Snap(k); int n = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i]; float x = r.xMin * k + (column == 0 ? 0 : column == 1 ? (r.width * k - line.width) / 2 : r.width * k - line.width), y = Mathf.Round(top - i * pitch - _face.Ascent * size + snap.y) - snap.y; x = Mathf.Round(x + snap.x) - snap.x;
                for (int j = line.from; j < line.to && n < 60000; j++) { Item t = l[j]; GameFont.Cell c = _face.Get(t.C, t.Size); if (c.Width == 0) continue; float a = (x + Mathf.Round(t.X) + c.Left) / k, b = (y + c.Top) / k, e = a + c.Width / k, d = b - c.Height / k; v.AddVert(new Vector3(a, b), t.Color, new Vector4(c.Uv.xMin, c.Uv.yMax)); v.AddVert(new Vector3(e, b), t.Color, new Vector4(c.Uv.xMax, c.Uv.yMax)); v.AddVert(new Vector3(e, d), t.Color, new Vector4(c.Uv.xMax, c.Uv.yMin)); v.AddVert(new Vector3(a, d), t.Color, new Vector4(c.Uv.xMin, c.Uv.yMin)); v.AddTriangle(n, n + 1, n + 2); v.AddTriangle(n + 2, n + 3, n); n += 4; }
            }
            _face.Flush();
        }
        /// How far the own corner is from a whole pixel of the screen.
        Vector2 Snap(float k) { Canvas c = canvas; if (c == null) return Vector2.zero; var root = (RectTransform)c.rootCanvas.transform; Vector3 p = root.InverseTransformPoint(transform.position); return new Vector2(Mathf.Repeat((p.x - root.rect.xMin) * k, 1), Mathf.Repeat((p.y - root.rect.yMin) * k, 1)); }
        /// Another scale of the window or an emptied sheet: draw again.
        void LateUpdate() { if (_face != null && _drawn > 0 && (Mathf.Abs(_drawn - Scale) > 0.001f || _round != _face.Round)) SetVerticesDirty(); }
        float Measure(float room, bool wide) { float k = Scale; List<(int from, int to, float width)> l = Break(Read(text ?? "", color, k), room * k); if (wide) { float w = 0; foreach (var x in l) w = Mathf.Max(w, x.width); return Mathf.Ceil(w) / k; } float high = _face.Line * fontSize; return high + (_pitch > 0 ? _pitch : high * lineSpacing) * (l.Count - 1); }
        public override float preferredWidth => _face == null ? base.preferredWidth : Measure(1e6f, true); public override float preferredHeight => _face == null ? base.preferredHeight : Measure(rectTransform.rect.width, false);
    }
}
