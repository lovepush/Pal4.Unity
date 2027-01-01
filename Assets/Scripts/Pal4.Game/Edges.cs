// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The windows of the original are drawn for 800x600. This keeps their frames at the edges of a picture of any other shape.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    /// Parts of an 800x600 window that belong to an edge of the picture. They move at once when the shape of the picture changes; everything else stays in the middle.
    public sealed class Edges : MonoBehaviour
    {
        /// How: l, r, t, b go to that edge; h and v are drawn longer in that direction, and what lies on them is spread; a picture that fills them grows with them.
        sealed class Part { public RectTransform Rect; public Vector2 At, Size; public string How; public List<(RectTransform rect, Vector2 at, Vector2 own, bool wide, bool high)> On; }
        readonly List<Part> _parts = new List<Part>(); Vector2 _last; Vector4 _cut; Action<Vector2> _then;
        public static Edges Of(Component c) { Edges e = c.GetComponent<Edges>(); return e != null ? e : c.gameObject.AddComponent<Edges>(); }
        public Edges Keep(RectTransform r, string how)
        {
            if (r == null || how.Length == 0) return this; var p = new Part { Rect = r, At = r.anchoredPosition, Size = r.sizeDelta, How = how }; bool h = how.IndexOf('h') >= 0, v = how.IndexOf('v') >= 0; if (h || v) { p.On = new List<(RectTransform, Vector2, Vector2, bool, bool)>(); foreach (Transform t in r) if (t is RectTransform c) { bool drawn = c.childCount == 0 && c.GetComponent<UnityEngine.UI.Image>() != null; p.On.Add((c, c.anchoredPosition, c.sizeDelta, drawn && h && c.sizeDelta.x >= r.sizeDelta.x - 1, drawn && v && c.sizeDelta.y >= r.sizeDelta.y - 1)); } }
            _parts.Add(p); Again(); Put(p, _last); return this;
        }
        /// Something else to do now and after every change.
        public Edges Then(Action<Vector2> a) { Again(); _then += a; a(_last); return this; }
        /// What was placed before the picture had its shape is placed again.
        void Again() { Vector2 s = Ui.Spare; Vector4 cut = Ui.Inset; /* a telephone turned round has its hole on the other side */ if ((s - _last).sqrMagnitude < 0.01f && (cut - _cut).sqrMagnitude < 0.01f) return; _last = s; _cut = cut; foreach (Part p in _parts) Put(p, s); _then?.Invoke(s); }
        static void Put(Part p, Vector2 s)
        {
            if (p.Rect == null) return; Vector2 at = p.At, size = p.Size; foreach (char c in p.How) switch (c) { case 'l': at.x -= s.x; break; case 'r': at.x += s.x; break; case 't': at.y += s.y; break; case 'b': at.y -= s.y; break; case 'h': at.x -= s.x; size.x += 2 * s.x; break; case 'v': at.y += s.y; size.y += 2 * s.y; break; }
            p.Rect.anchoredPosition = at; if (size != p.Size || p.Rect.sizeDelta != size && (p.How.IndexOf('h') >= 0 || p.How.IndexOf('v') >= 0)) p.Rect.sizeDelta = size; if (p.On == null || p.Size.x <= 0) return; foreach (var (rect, on, own, wide, high) in p.On) if (rect != null) { if (wide || high) rect.sizeDelta = own + new Vector2(wide ? size.x - p.Size.x : 0, high ? size.y - p.Size.y : 0); float half = rect.sizeDelta.x / 2; bool whole = rect.sizeDelta.x >= p.Size.x - 1; if (!whole && p.How.IndexOf('h') >= 0) rect.anchoredPosition = new Vector2((on.x + half) * size.x / p.Size.x - half, on.y); }
        }
        void LateUpdate() => Again();
        /// The parts that are drawn longer, for the tests.
        public IEnumerable<RectTransform> Long { get { foreach (Part p in _parts) if (p.Rect != null && p.Rect.gameObject.activeInHierarchy && p.How.IndexOf('h') >= 0) yield return p.Rect; } }

        // ---- which parts of an original window belong where
        /// The windows with a frame around the whole picture. True: the frame goes up and down as well.
        static readonly Dictionary<string, bool> Framed = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase) { { "frameToolbar", false }, { "decorator", false }, { "sysToolBar", false }, { "gameInfo", false }, { "SystemSetting", false }, { "RoleStateWindow", false }, { "PropertyWindow", false }, { "EquipmentWindow", false }, { "magicWindow", false }, { "MissionWindow", false }, { "SmithWindow", false }, { "TradeWindow", false }, { "saveWindow", true }, { "loadWindow", true }, { "PictureViewWindow", true }, { "IntroductionWindow", true }, { "CastWindow", true }, { "MoviePlayWindow", true }, { "moviePreviewWindow", true }, { "picturePreviewWindow", true }, { "CombatEndingWindow", true }, { "PalTestWindow", true } };
        public static void Spread(Component on, string file, Atlas.Window w, Dictionary<Atlas.Window, RectTransform> made) { if (Framed.TryGetValue(file, out bool high)) foreach (Atlas.Window c in w.Children) Spread(Of(on), c, w.Area.position, high, made); if (Framed.ContainsKey(file) && w.Children.Count > 0 && w.Area.x >= 690) Of(on).Keep(made[w], "r"); }
        /// Pictures with letters or ornaments in them: only between these places, in points of the picture, may they be drawn longer.
        static readonly Dictionary<string, float[]> Plain = new Dictionary<string, float[]> { { "biaoti0/5shang", new[] { 340f, 400, 465, 550 } }, { "biaoti0/3shang", new[] { 320f, 385, 465, 550 } }, { "biaoti20/8shang", new[] { 340f, 400, 465, 550 } }, { "biaoti30/6shang", new[] { 40f, 760 } }, { "biaoti30/6xia", new[] { 40f, 760 } }, { "duihuakuang0/beijingtiao", new[] { 75f, 655 } }, { "gy0/ditiao", new[] { 30f, 693 } }, { "maimai0/xia", new[] { 70f, 690 } } };
        static readonly System.Text.RegularExpressions.Regex Ref = new System.Text.RegularExpressions.Regex("set:(\\S+)\\s+image:(\\S+)");
        /// Puts such a picture together from pieces that keep their shape and pieces that grow.
        static void Pieces(Edges e, Atlas.Window w, RectTransform r)
        {
            foreach (string key in new[] { "olNormalImage", "Image", "NormalImage", "olBackgroundImage", "BackgroundImage" })
            {
                if (!w.P.TryGetValue(key, out string v)) continue; var m = Ref.Match(v); if (!m.Success || !Plain.TryGetValue(m.Groups[1].Value + "/" + m.Groups[2].Value, out float[] cut)) continue; Sprite s = Atlas.Get(m.Groups[1].Value, m.Groups[2].Value); if (s == null) continue; float own = Atlas.Size(s).x, k = w.Area.width / own, high = w.Area.height; if (own < cut[cut.Length - 1] - 1) continue;
                foreach (UnityEngine.UI.Image i in r.GetComponentsInChildren<UnityEngine.UI.Image>(true)) if (i.sprite == s && (i.transform == r || i.transform.parent == r)) i.enabled = false; int n = cut.Length + 1; var at = new float[n + 1]; at[n] = own; for (int i = 0; i < cut.Length; i++) at[i + 1] = cut[i]; var piece = new RectTransform[n]; float soft = 0;
                for (int i = 0; i < n; i++) { float from = at[i], wide = at[i + 1] - from; if (i % 2 == 1) soft += wide; if (wide < 0.5f) continue; Rect q = s.rect; var part = Sprite.Create(s.texture, new Rect(q.x + from / own * q.width, q.y, wide / own * q.width, q.height), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect); piece[i] = Ui.Box("piece", r); piece[i].SetSiblingIndex(i); var p = piece[i].gameObject.AddComponent<UnityEngine.UI.Image>(); p.sprite = part; p.raycastTarget = false; }
                e.Then(_ => { if (r == null) return; float more = r.sizeDelta.x - own * k, x = 0; for (int i = 0; i < n; i++) { float wide = (at[i + 1] - at[i]) * k; if (i % 2 == 1) wide += more * (at[i + 1] - at[i]) / soft; if (piece[i] != null) Ui.Place(piece[i], x, 0, wide, high); x += wide; } }); return;
            }
        }
        static void Spread(Edges e, Atlas.Window w, Vector2 from, bool high, Dictionary<Atlas.Window, RectTransform> made)
        {
            if (!made.TryGetValue(w, out RectTransform r) || from.x >= 690) return; Rect a = w.Area; a.position += from; string how = Side(a, high, w.Children.Count > 0 && Atlas.Named(w, "olNormalImage", "Image", "NormalImage", "BackgroundImage") == null, false); if (how == null) foreach (Atlas.Window c in w.Children) Spread(e, c, a.position, high, made); else { e.Keep(r, how); if (how.IndexOf('h') >= 0) Pieces(e, w, r); }
        }
        /// Null for a mere holder of other windows.
        static string Side(Rect a, bool high, bool holder, bool title)
        {
            if (holder && a.width >= 700 && a.height >= 90) return null; bool l = a.x <= 3, r = a.xMax >= 797, t = a.y <= 3, b = a.yMax >= 597; string s; if (a.width >= 790 && a.height >= 500) return ""; if (l && r) s = "h"; else if (a.height <= 30 && a.width > 250 && (t || b) || l && a.width >= 600 && a.height <= 45) s = "h"; else if (a.x >= 690) s = "r"; else if (l && a.width < 260) s = "l"; else if (r && a.width <= 400) s = "r"; else s = title && Mathf.Abs(a.center.x - 400) > 40 ? a.center.x < 400 ? "l" : "r" : ""; /* the name of the game stays in the middle */ if (title && s.Length == 0) return "";
            if (!high) return s; if (t) s += "t"; else if (b) s += "b"; else if ((l || r) && a.height > 150) s += "v"; else if (s.Length > 0) s += a.center.y < 300 ? "t" : "b"; return s;
        }
        /// The branches of the title and the buttons that hang on them.
        public static void Title(Component on, Atlas.Window w, Dictionary<Atlas.Window, RectTransform> made) { Title(Of(on), w, Vector2.zero, made); }
        static void Title(Edges e, Atlas.Window w, Vector2 from, Dictionary<Atlas.Window, RectTransform> made) { Rect a = w.Area; a.position += from; string how = Side(a, true, w.Children.Count > 0 && a.width >= 790 && a.height >= 590, true); if (how == null || how.Length == 0) foreach (Atlas.Window c in w.Children) Title(e, c, a.position, made); else if (made.TryGetValue(w, out RectTransform r)) e.Keep(r, how); }
    }
}
