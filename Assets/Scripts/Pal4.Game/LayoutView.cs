// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Builds the windows that the player's own ui.cpk describes; no picture or text is stored here.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    /// One window layout as live objects that can be found by their original names.
    public sealed class LayoutView : MonoBehaviour
    {
        readonly Dictionary<string, RectTransform> _at = new Dictionary<string, RectTransform>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, Text> _texts = new Dictionary<string, Text>(StringComparer.OrdinalIgnoreCase); public readonly Dictionary<string, Button> Buttons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase); public readonly Dictionary<string, ListView> Lists = new Dictionary<string, ListView>(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, float> _full = new Dictionary<string, float>(); readonly Dictionary<string, (RectTransform box, string h, string v, Vector2 size)> _aligned = new Dictionary<string, (RectTransform, string, string, Vector2)>(StringComparer.OrdinalIgnoreCase); Ui _ui;
        public static LayoutView Open(Ui ui, Transform stage, string file) => Open(ui, stage, file, 0);
        /// The same window with its frame and its text drawn wider or narrower, or higher.
        public static LayoutView Open(Ui ui, Transform stage, string file, float wider, float higher = 0)
        {
            Atlas.Window w = Atlas.Layout(file); if (w == null) { Debug.LogWarning("layout missing: " + file); return null; } if (wider != 0 || higher != 0) { /* the layout is read anew each time, so this is only for the window that is built here */ Rect a = w.Area; w.Area = new Rect(a.x - wider / 2, a.y, a.width + wider, a.height + higher); if (w.Children.Count > 0) { Atlas.Window c = w.Children[0]; Rect b = c.Area; c.Area = new Rect(b.x, b.y, b.width + wider, b.height + higher); } } RectTransform r = Ui.Box("window " + file, stage); Ui.Place(r, 0, 0, 800, 600); var v = r.gameObject.AddComponent<LayoutView>(); v._ui = ui; v.Build(w, r); v.Settle(file); Edges.Spread(v, file, w, v._made); v._made.Clear(); return v;
        }
        static bool Off(Atlas.Window w, string k) => w.P.TryGetValue(k, out string v) && v.Equals("False", StringComparison.OrdinalIgnoreCase);
        static bool Top(Atlas.Window w) => w.P.TryGetValue("AlwaysOnTop", out string v) && v.Equals("True", StringComparison.OrdinalIgnoreCase);
        static readonly Regex Hex = new Regex("[0-9A-Fa-f]{8}");
        static Color Tint(Atlas.Window w, string k, Color d) { if (!w.P.TryGetValue(k, out string v)) return d; Match m = Hex.Match(v); if (!m.Success) return d; uint c = uint.Parse(m.Value, NumberStyles.HexNumber); return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24)); }
        /// The boxes of the layouts were made for the letters of the original font. Ours stand a little higher or lower in them, so the texts below are moved into the middle of what is drawn behind them: between two lines, on a band, in a ring. In points of the layout, measured on the pages.
        static readonly (string file, Regex names, float x, float y)[] Nudges =
        {
            ("gameInfo", new Regex("^staticTimeInfo$"), 0, 1.8f), ("gameInfo", new Regex("^staticGameTimeInfo$"), 0, 0.8f), ("gameInfo", new Regex("^staticMoney$"), 0, 0.6f), ("RoleStateWindow", new Regex("^(jing|qi|shen)[1-4]$"), 0, -2), ("RoleStateWindow", new Regex("^RoleInfo[1-4]_[1-4]$"), 0, -2.7f),
            ("PropertyWindow", new Regex("^PropertyDescription$"), 0, 1.9f), ("PropertyWindow", new Regex("^PropertyProp$"), 0, 1.2f), ("magicWindow", new Regex("^EditInfo$"), 0, 1.5f), ("magicWindow", new Regex("^EditProp$"), 0, 1.1f), ("magicWindow", new Regex("^StaticMagicName[0-5]$"), 0, -1.4f), ("SmithWindow", new Regex("^Edit(Equipment|Prescription)Info$"), 0, 1.4f), ("SmithWindow", new Regex("^Edit(Equipment|Prescription)Attr$"), 0, 1.9f),
            ("MissionWindow", new Regex("^EditDescription$"), 0, 2.1f), ("TradeWindow", new Regex("^EditDescription$"), 0, 2.1f), ("TradeWindow", new Regex("^EditProp$"), 0, 1.9f), ("SystemSetting", new Regex("^StaticInfo[0-9]+$"), 0, -2.3f),
            ("EquipmentWindow", new Regex("^StaticDescription$"), 0, 0.4f), ("EquipmentWindow", new Regex("^StaticProperty$"), 0, 2.2f), ("EquipmentWindow", new Regex("^StaticAttr([1-8])$"), 0, 2.7f), ("EquipmentWindow", new Regex("^StaticAttr(9|10)$"), 0, 1.4f)
        };
        void Settle(string file) { foreach (var n in Nudges) if (n.file.Equals(file, StringComparison.OrdinalIgnoreCase)) foreach (var t in _texts) if (n.names.IsMatch(t.Key)) Shift(t.Value, n.x, n.y); }
        static void Shift(Text t, float x, float y) { Ruled r = t.GetComponent<Ruled>(); if (r != null) r.Top += y; else y = -y; t.rectTransform.anchoredPosition += new Vector2(x, r != null ? 0 : y); }
        /// Puts a text into the middle of a place in the box around its control.
        public void Centre(string n, float x, float y) { Text t = Label(n); RectTransform a = At(n); if (t == null || a == null) return; t.alignment = TextAnchor.MiddleCenter; RectTransform r = t.rectTransform; r.anchoredPosition = new Vector2(x - a.anchoredPosition.x - r.sizeDelta.x / 2, r.sizeDelta.y / 2 - y - a.anchoredPosition.y); }
        readonly Dictionary<Atlas.Window, RectTransform> _made = new Dictionary<Atlas.Window, RectTransform>();
        void Build(Atlas.Window w, Transform parent)
        {
            RectTransform r = Ui.Box(w.Name, parent); Ui.Place(r, w.Area.x, w.Area.y, w.Area.width, w.Area.height); _made[w] = r; if (!_at.ContainsKey(w.Name)) _at[w.Name] = r; string type = w.Type.Substring(w.Type.LastIndexOf('/') + 1); float alpha = w.P.TryGetValue("Alpha", out string a) && float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 1; if (alpha < 1) r.gameObject.AddComponent<CanvasGroup>().alpha = alpha;
            if (type == "StaticImage" || type == "StaticSequence" || type == "FrameWindow") { bool edged = Frame(w, r, w.Area.width, w.Area.height); Sprite s = edged ? null : Atlas.Named(w, "olNormalImage", "Image", "NormalImage"); w.P.TryGetValue("HorzFormatting", out string hf); w.P.TryGetValue("VertFormatting", out string vf); if (hf != null || vf != null && vf != "VertTiled") { var inner = Ui.Box("picture", r); inner.gameObject.AddComponent<Picture>().raycastTarget = false; _aligned[w.Name] = (inner, hf ?? "", vf ?? "", w.Area.size); if (s != null) Image(w.Name, s); else inner.GetComponent<Picture>().color = Color.clear; } else if (s != null) Show(r, s); if (s != null && w.Area.width >= 800 && w.Area.height >= 600 && w.P.Values.Any(x => x.EndsWith("image:dise", StringComparison.Ordinal))) { foreach (Picture p in r.GetComponentsInChildren<Picture>()) p.enabled = false; _ui.Picture(r, s, -600, -5, 2000, 610).transform.SetAsFirstSibling(); } }
            else if (type.EndsWith("Button", StringComparison.Ordinal))
            {
                Picture i = Show(r, Atlas.Named(w, "olNormalImage", "NormalImage", "Image")); i.raycastTarget = true; var b = r.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.SpriteSwap; b.navigation = new Navigation { mode = Navigation.Mode.None };
                Sprite hot = Atlas.Named(w, "olHighlightImage", "HoverImage"), down = Atlas.Named(w, "olPushedImage", "PushedImage"); b.spriteState = new SpriteState { highlightedSprite = hot, pressedSprite = down, selectedSprite = null, disabledSprite = Atlas.Named(w, "olDisabledImage", "DisabledImage") }; if (b.spriteState.disabledSprite == hot || b.spriteState.disabledSprite == down || b.spriteState.disabledSprite == i.sprite) { SpriteState q = b.spriteState; q.disabledSprite = null; b.spriteState = q; } r.gameObject.AddComponent<Refusal>().Of = b; if (!Buttons.ContainsKey(w.Name)) Buttons[w.Name] = b; if (Atlas.Over(w) is Atlas.Wide o) { i.color = Color.clear; Rect at = o.Place; Picture big = _ui.Picture(r, o.Looks[0], at.x * w.Area.width, at.y * w.Area.height, at.width * w.Area.width, at.height * w.Area.height); b.targetGraphic = big; b.spriteState = new SpriteState { highlightedSprite = o.Looks[1], pressedSprite = o.Looks[2], disabledSprite = o.Looks[3] }; } else if (Atlas.Sharper(i.sprite) && i.sprite.texture.name.StartsWith("new-badge", StringComparison.Ordinal)) Note(w.Name, "新", 23, 32, 25, 22, 20, new Color(0.145f, 0.094f, 0)); if (!_looks.ContainsKey(w.Name)) { Sprite chosen = Atlas.Over(w) != null ? null : Atlas.Named(w, "olSelectedImage"); _looks[w.Name] = new Look { Rest = Face(b).sprite, Hot = b.spriteState.highlightedSprite, Down = b.spriteState.pressedSprite, Chosen = chosen }; } string label = w.P.TryGetValue("Text", out string t) ? t : ""; bool number = label.Length > 0 && char.IsDigit(label[0]); Write(w, r, TextAnchor.MiddleCenter).text = number ? label : "";
            }
            else if (type == "MultiColumnList") { var l = r.gameObject.AddComponent<ListView>(); l.Begin(_ui, w, w.Area.width, w.Area.height); if (!Lists.ContainsKey(w.Name)) Lists[w.Name] = l; }
            else if (type == "StaticText") { w.P.TryGetValue("HorzFormatting", out string h); Write(w, r, h == "HorzCentred" ? TextAnchor.MiddleCenter : h == "RightAligned" ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft); }
            else if (type.EndsWith("Editbox", StringComparison.Ordinal)) { Text t = Write(w, r, TextAnchor.UpperLeft); if (w.P.TryGetValue("LineSpaceExtent", out string e) && float.TryParse(e, NumberStyles.Float, CultureInfo.InvariantCulture, out float more) && more > 0) Ruled.On(t, 15 + more); }
            foreach (Atlas.Window c in w.Children) if (!Top(c)) Build(c, r);
            foreach (Atlas.Window c in w.Children) if (Top(c)) Build(c, r);
            if (Off(w, "Visible")) r.gameObject.SetActive(false);
        }
        Text Write(Atlas.Window w, RectTransform r, TextAnchor a)
        {
            w.P.TryGetValue("Font", out string font); if (font == "RoleHpDec") _faces[w.Name] = font; Text t; if (font == "systemBold" && _ui.Bold != null) t = _ui.Print(_ui.Bold, r, 0, 0, w.Area.width, w.Area.height, _ui.Bold.Size, a); else { t = _ui.Label(r, 0, 0, w.Area.width, w.Area.height, 13, a); Destroy(t.GetComponent<Shadow>()); } t.color = Tint(w, "TextColours", Tint(w, "NormalTextColour", Color.black)); if (w.Area.width < 26 && w.Area.height > 40) { t.horizontalOverflow = HorizontalWrapMode.Wrap; t.alignment = TextAnchor.UpperCenter; } else if (a != TextAnchor.UpperLeft) t.horizontalOverflow = HorizontalWrapMode.Overflow; if (!_texts.ContainsKey(w.Name)) _texts[w.Name] = t; return t;
        }
        static Picture Show(RectTransform r, Sprite s) { Picture i = r.GetComponent<Picture>(); if (i == null) i = r.gameObject.AddComponent<Picture>(); i.sprite = s; i.color = s == null ? Color.clear : Color.white; i.raycastTarget = false; return i; }
        /// Eight border pictures around a stretched middle.
        bool Frame(Atlas.Window w, RectTransform r, float W, float H)
        {
            var made = new List<GameObject>(); _frames[w.Name] = (w, made); Sprite P(string n) => Atlas.Named(w, "ol" + n, n); Sprite back = P("BackgroundImage"); bool frame = !Off(w, "FrameEnabled"); Sprite tl = frame ? P("TopLeftFrameImage") : null, t = frame ? P("TopFrameImage") : null, tr = frame ? P("TopRightFrameImage") : null, l = frame ? P("LeftFrameImage") : null, rt = frame ? P("RightFrameImage") : null, bl = frame ? P("BottomLeftFrameImage") : null, b = frame ? P("BottomFrameImage") : null, br = frame ? P("BottomRightFrameImage") : null;
            float Wide(Sprite s) => Atlas.Size(s).x; float High(Sprite s) => Atlas.Size(s).y; float x0 = Mathf.Max(Wide(tl), Wide(l)), x1 = Mathf.Max(Wide(tr), Wide(rt)), y0 = Mathf.Max(High(tl), High(t)), y1 = Mathf.Max(High(bl), High(b)); bool edged = x0 + x1 + y0 + y1 > 0; Sprite middle = edged ? Atlas.Named(w, "olNormalImage", "Image", "NormalImage") : null; if (back != null && !Off(w, "BackgroundEnabled")) made.Add(_ui.Picture(r, back, x0, y0, W - x0 - x1, H - y0 - y1).gameObject);
            void Put(Sprite s, float x, float y, float pw, float ph) { if (s != null && pw > 0 && ph > 0) made.Add(_ui.Picture(r, s, x, y, pw, ph).gameObject); } Put(middle, x0, y0, W - x0 - x1, H - y0 - y1); Put(t, x0, 0, W - x0 - x1, High(t)); Put(b, x0, H - High(b), W - x0 - x1, High(b)); Put(l, 0, y0, Wide(l), H - y0 - y1); Put(rt, W - Wide(rt), y0, Wide(rt), H - y0 - y1); Put(tl, 0, 0, Wide(tl), High(tl)); Put(tr, W - Wide(tr), 0, Wide(tr), High(tr)); Put(bl, 0, H - High(bl), Wide(bl), High(bl)); Put(br, W - Wide(br), H - High(br), Wide(br), High(br)); return edged;
        }
        readonly Dictionary<string, (Atlas.Window w, List<GameObject> made)> _frames = new Dictionary<string, (Atlas.Window, List<GameObject>)>(StringComparer.OrdinalIgnoreCase);
        /// Puts a text into its box without wrapping and draws box and frame as large as the text needs.
        public void Fit(string frame, string text, string s, float most = 1e6f, float below = 0, float least = 0)
        {
            RectTransform r = At(frame); Text t = Label(text); if (r == null || t == null || !_frames.TryGetValue(frame, out var f) || f.w.Children.Count == 0) return; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.text = s; Rect box = f.w.Children[0].Area; var own = (RectTransform)t.transform; RectTransform holder = At(text); float w = Mathf.Max(least, t.preferredWidth + 5); if (w > most) { w = most; t.horizontalOverflow = HorizontalWrapMode.Wrap; own.sizeDelta = new Vector2(w, 10); } float h = t.preferredHeight + 5 + below; float W = w + f.w.Area.width - box.width, H = h + f.w.Area.height - box.height;
            holder.sizeDelta = own.sizeDelta = new Vector2(w, h); r.sizeDelta = new Vector2(W, H); /* the layout leaves unequal margins, because its own text begins at the left; a text in the middle belongs into the middle of the frame */ if (t.alignment == TextAnchor.MiddleCenter) holder.anchoredPosition = new Vector2((W - w) / 2, -(H - h) / 2); foreach (GameObject o in f.made) Destroy(o); Frame(f.w, r, W, H); List<GameObject> l = _frames[frame].made; for (int i = l.Count - 1; i >= 0; i--) l[i].transform.SetAsFirstSibling();
        }
        /// Makes a frame as high as the texts in it, with the distance to its edges that the layout has.
        public void Grow(string frame, params string[] texts)
        {
            RectTransform r = At(frame); if (r == null || !_frames.TryGetValue(frame, out var f)) return; float h = 0, was = 0; foreach (string n in texts) { Text t = Label(n); if (t == null) continue; h = Mathf.Max(h, t.preferredHeight); Atlas.Window c = f.w.Children.Find(x => x.Name == n); if (c != null) was = c.Area.height; } if (h <= 0 || was <= 0) return;
            foreach (string n in texts) { Text t = Label(n); if (t == null) continue; RectTransform a = At(n), b = t.rectTransform; a.sizeDelta = new Vector2(a.sizeDelta.x, h); b.sizeDelta = new Vector2(b.sizeDelta.x, h); } float W = f.w.Area.width, H = f.w.Area.height - was + h; r.sizeDelta = new Vector2(W, H); foreach (GameObject o in f.made) Destroy(o); Frame(f.w, r, W, H); List<GameObject> l = _frames[frame].made; for (int i = l.Count - 1; i >= 0; i--) l[i].transform.SetAsFirstSibling();
        }
        // ---- access by original name; unknown names are ignored so that a changed layout cannot stop the game
        public RectTransform At(string n) => _at.TryGetValue(n, out RectTransform r) ? r : null;
        public void On(string n, bool on) { RectTransform r = At(n); if (r != null && r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }
        public Text Label(string n) => _texts.TryGetValue(n, out Text t) ? t : null;
        /// Sets a text in a font of the game from now on.
        public Text Recast(string n, GameFont f) { Text t = Label(n); if (t == null || f == null || t is GameText) return t; GameText g = _ui.Print(f, t.transform.parent, 0, 0, 1, 1, f.Size, t.alignment); RectTransform a = g.rectTransform, b = t.rectTransform; a.anchoredPosition = b.anchoredPosition; a.sizeDelta = b.sizeDelta; g.color = t.color; g.horizontalOverflow = t.horizontalOverflow; g.text = t.text; Destroy(t.gameObject); return _texts[n] = g; }
        /// Characters that are pictures: the digits of numbers and the Chinese numerals of the levels. Several lines stand one below the other.
        readonly Dictionary<string, (string text, RectTransform box)> _figures = new Dictionary<string, (string, RectTransform)>(); readonly Dictionary<string, string> _faces = new Dictionary<string, string>();
        public string Figures(string n) => _figures.TryGetValue(n, out var f) && f.box != null ? f.text : null;
        public bool Figures(string n, string s, string font, bool centred)
        {
            RectTransform r = At(n); Sprite one = Atlas.Get(font, "1"); if (r == null || one == null) return false; if (_figures.TryGetValue(n, out var old) && old.box != null) { if (old.text == s) return true; Destroy(old.box.gameObject); } Text t = Label(n); if (t != null) t.text = ""; string[] lines = s.Split('\n'); float high = Atlas.Size(one).y, y = (r.sizeDelta.y - high * lines.Length) / 2; RectTransform box = Ui.Box("figures", r); Ui.Place(box, 0, 0, r.sizeDelta.x, r.sizeDelta.y); _figures[n] = (s, box);
            foreach (string l in lines) { RectTransform d = Atlas.Digits(_ui, box, font, l); Ui.Place(d, centred ? (r.sizeDelta.x - d.sizeDelta.x) / 2 : 0, y, d.sizeDelta.x, d.sizeDelta.y); y += high; } return true;
        }
        /// A level from top to bottom as the original writes it: tens, the sign for ten, ones, and room for the word below.
        public void Level(string n, int level, Color c)
        {
            if (level < 1 || level > 99) level = 0; int a = level / 10, b = level % 10; string s = a == 0 ? b + "\n \n" : b == 0 ? a + "\n\n0\n \n " : a + "\n0\n" + b + "\n \n "; if (Figures(n, s, "level_font0", true)) return; Write(n, string.Join("\n", level.ToString().ToCharArray()), c);
        }
        public void Write(string n, string s, Color? c = null) { if (_faces.TryGetValue(n, out string face) && Figures(n, s, face, false)) return; Text t = Label(n); if (t == null) return; if (t.text != s) t.text = s; if (c.HasValue) t.color = c.Value; }
        public void Image(string n, Sprite s)
        {
            RectTransform r = At(n); if (r == null) return; if (!_aligned.TryGetValue(n, out var a) || s == null) { Show(_aligned.ContainsKey(n) ? a.box : r, s); return; } Show(a.box, s); Vector2 own = Atlas.Size(s); float w = a.h.Length == 0 ? a.size.x : own.x, h = a.v.Length == 0 || a.v == "VertTiled" ? a.size.y : own.y;
            Ui.Place(a.box, a.h == "HorzCentred" ? (a.size.x - w) / 2 : a.h == "RightAligned" ? a.size.x - w : 0, a.v == "VertCentred" ? (a.size.y - h) / 2 : a.v == "BottomAligned" ? a.size.y - h : 0, w, h);
        }
        static Picture Face(Button b) => b.targetGraphic as Picture ?? b.GetComponent<Picture>();
        /// Other pictures for a button: at rest, under the pointer, pressed.
        public void Art(string n, Sprite rest, Sprite hot, Sprite down) { if (!Buttons.TryGetValue(n, out Button b) || rest == null) return; SpriteState q = b.spriteState; q.disabledSprite = null; b.spriteState = q; Look l = _looks[n]; l.Rest = rest; l.Hot = hot; l.Down = down != null ? down : hot; l.Chosen = null; Show(b, l); }
        /// Brings a control in front of its neighbours.
        public void Front(string n) { RectTransform r = At(n); if (r != null) r.SetAsLastSibling(); }
        public void Fade(string n, float alpha) { RectTransform r = At(n); if (r == null) return; CanvasGroup g = r.GetComponent<CanvasGroup>(); if (g == null) g = r.gameObject.AddComponent<CanvasGroup>(); g.alpha = alpha; }
        /// Colours a picture without changing its outline.
        public void Tint(string n, Color c) { Picture p = Drawn(n); if (p != null && p.sprite != null && p.color != c) p.color = c; } public Color? TintOf(string n) => Drawn(n)?.color; Picture Drawn(string n) { RectTransform r = _aligned.TryGetValue(n, out var a) ? a.box : At(n); return r == null ? null : r.GetComponent<Picture>(); }
        /// Extra text inside a control that has none in the layout; a second call replaces it.
        public void Note(string n, string s, float x, float y, float w, float h, int size, Color c) { RectTransform r = At(n); if (r == null) return; Transform old = r.Find("note"); Text t = old != null ? old.GetComponent<Text>() : null; if (t == null) { t = _ui.Label(r, x, y, w, h, size, TextAnchor.MiddleCenter); t.gameObject.name = "note"; Destroy(t.GetComponent<Shadow>()); t.horizontalOverflow = HorizontalWrapMode.Overflow; } t.transform.SetAsLastSibling(); t.color = c; t.text = s; }
        /// Shortens a bar to a share of its original width.
        public void Bar(string n, float share) { RectTransform r = At(n); if (r == null) return; if (!_full.TryGetValue(n, out float w)) _full[n] = w = r.sizeDelta.x; r.sizeDelta = new Vector2(w * Mathf.Clamp01(share), r.sizeDelta.y); }
        public void Click(string n, Action a) { if (!Buttons.TryGetValue(n, out Button b)) return; b.onClick.RemoveAllListeners(); b.onClick.AddListener(() => { Ui.Heard(); a(); }); }
        public void Enable(string n, bool on) { if (!Buttons.TryGetValue(n, out Button b)) return; b.interactable = on; if (_looks.TryGetValue(n, out Look l)) Show(b, l); Picture p = Face(b); if (p.sprite != null && b.spriteState.disabledSprite == null) p.color = on ? Color.white : new Color(0.55f, 0.58f, 0.62f, 0.9f); }
        sealed class Look { public Sprite Rest, Hot, Down, Chosen; public bool On, Lit; }
        readonly Dictionary<string, Look> _looks = new Dictionary<string, Look>(StringComparer.OrdinalIgnoreCase);
        /// The picture of a button at rest says whether it is chosen. The pictures for the pointer are swapped by the button itself, so a chosen one keeps its mark under the pointer too.
        static void Show(Button b, Look l) { Sprite chosen = l.Chosen != null ? l.Chosen : l.Hot != null ? l.Hot : l.Rest; bool on = l.On && b.interactable; Face(b).sprite = on ? chosen : l.Lit && b.interactable && l.Hot != null ? l.Hot : l.Rest; SpriteState q = b.spriteState; q.highlightedSprite = on ? chosen : l.Hot; q.pressedSprite = on && l.Chosen != null ? chosen : l.Down; b.spriteState = q; b.transform.localScale = Vector3.one * (l.Lit && on && l.Chosen != null ? 1.05f : 1); }
        /// Marks what is chosen: a page, a group, a setting.
        public void Glow(string n, bool on) { if (Buttons.TryGetValue(n, out Button b) && _looks.TryGetValue(n, out Look l)) { l.On = on; Show(b, l); } }
        /// The control that the keys would press.
        void Light(string n, bool on) { if (Buttons.TryGetValue(n, out Button b) && _looks.TryGetValue(n, out Look l)) { l.Lit = on; Show(b, l); } }
        /// Whether a button is seen as chosen now, whatever the pointer does.
        public bool Marked(string n) => Buttons.TryGetValue(n, out Button b) && _looks.TryGetValue(n, out Look l) && l.On && Face(b).sprite == (l.Chosen != null ? l.Chosen : l.Hot) && (Face(b).overrideSprite == null || Face(b).overrideSprite == Face(b).sprite);
        public void Close() { if (this != null) Destroy(gameObject); }

        // ---- keys and gamepad: the focus jumps to the nearest button in the pressed direction
        string _focus = ""; public string Focus { get => _focus; set { if (_focus.Length > 0) Light(_focus, false); _focus = value ?? ""; if (_focus.Length > 0) Light(_focus, true); } }
        static bool Live(Button b) => b != null && b.interactable && b.gameObject.activeInHierarchy;
        public void Steer(Controls c)
        {
            var d = new Vector2((c.Right ? 1 : 0) - (c.Left ? 1 : 0), (c.Up ? 1 : 0) - (c.Down ? 1 : 0)); bool has = Buttons.TryGetValue(_focus, out Button at) && Live(at);
            if (!has) { foreach (var b in Buttons) if (Live(b.Value)) { Focus = b.Key; at = b.Value; has = true; break; } if (!has) return; }
            if (d != Vector2.zero) { string best = null; float near = float.MaxValue; Vector2 from = transform.InverseTransformPoint(Middle(at)); foreach (var b in Buttons) { if (b.Value == at || !Live(b.Value)) continue; Vector2 v = (Vector2)transform.InverseTransformPoint(Middle(b.Value)) - from; float along = Vector2.Dot(v, d.normalized), side = (v - d.normalized * along).magnitude; if (along < 4) continue; float cost = along + side * 2; if (cost < near) { near = cost; best = b.Key; } } if (best != null) Focus = best; }
            if (c.Confirm && Buttons.TryGetValue(_focus, out Button f) && Live(f)) f.onClick.Invoke();
        }
        static Vector3 Middle(Button b) { var r = (RectTransform)b.transform; return r.TransformPoint(r.rect.center); }
    }

    /// Lines of a text at the distance that the layout asks for (its font is 15 high, plus the extra space), each in the middle of its line, so that they stand between the lines of the background.
    public sealed class Ruled : MonoBehaviour
    {
        public float Pitch, Top, High; Text _t; float _scale = -1; Font _font; int _size; string _text; readonly TextGenerator _g = new TextGenerator(256); public float Used { get; private set; }
        public static Ruled On(Text t, float pitch) { var r = t.gameObject.AddComponent<Ruled>(); r._t = t; r.Pitch = pitch; r.Top = -t.rectTransform.anchoredPosition.y; r.High = t.rectTransform.sizeDelta.y; return r; }
        void LateUpdate() => Fit();
        public void Fit()
        {
            Canvas c = _t.canvas; if (c == null || _t.font == null) return; if (_scale == c.scaleFactor && _font == _t.font && _size == _t.fontSize && _text == _t.text) return; _scale = c.scaleFactor; _font = _t.font; _size = _t.fontSize; _text = _t.text;
            /* more lines than there is room for move closer together */ int lines = Mathf.Max(1, Count(_text)); float natural = Measure(1, out _); if (natural <= 0) return; float want = lines * Pitch > High + 4 ? Mathf.Max(natural, (High + 4) / lines) : Pitch, k = want / natural, got = Measure(k, out _); if (got > 0) k *= want / got; Used = Measure(k, out float middle); _t.lineSpacing = k; RectTransform r = _t.rectTransform; r.anchoredPosition = new Vector2(r.anchoredPosition.x, -(Top + want / 2 - middle));
        }
        TextGenerationSettings Settings(float spacing, Vector2 size) { TextGenerationSettings s = _t.GetGenerationSettings(size); s.lineSpacing = spacing; s.textAnchor = TextAnchor.UpperLeft; s.pivot = new Vector2(0, 1); s.updateBounds = false; return s; }
        int Count(string s) { if (string.IsNullOrEmpty(s)) return 1; _g.Invalidate(); _g.Populate(s, Settings(1, new Vector2(_t.rectTransform.sizeDelta.x, 4000))); return _g.lineCount; }
        /// Distance of two lines, and how far the middle of the first one lies below the top.
        float Measure(float spacing, out float middle) { middle = 0; _g.Invalidate(); _g.Populate("国\n国", Settings(spacing, new Vector2(400, 4000))); if (_g.lineCount < 2 || _g.vertexCount < 4) return 0; float u = 1 / _t.pixelsPerUnit; IList<UIVertex> v = _g.verts; middle = -(v[0].position.y + v[2].position.y) / 2 * u; return (_g.lines[0].topY - _g.lines[1].topY) * u; }
    }
}
