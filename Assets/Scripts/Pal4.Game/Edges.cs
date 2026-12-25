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
        /// How: l, r, t, b go to that edge; h and v are drawn longer in that direction, and what lies on them is spread.
        sealed class Part { public RectTransform Rect; public Vector2 At, Size; public string How; public List<(RectTransform rect, Vector2 at)> On; }
        readonly List<Part> _parts = new List<Part>(); Vector2 _last; Action<Vector2> _then;
        public static Edges Of(Component c) { Edges e = c.GetComponent<Edges>(); return e != null ? e : c.gameObject.AddComponent<Edges>(); }
        public Edges Keep(RectTransform r, string how)
        {
            if (r == null || how.Length == 0) return this; var p = new Part { Rect = r, At = r.anchoredPosition, Size = r.sizeDelta, How = how }; if (how.IndexOf('h') >= 0) { p.On = new List<(RectTransform, Vector2)>(); foreach (Transform t in r) if (t is RectTransform c) p.On.Add((c, c.anchoredPosition)); }
            _parts.Add(p); Again(); Put(p, _last); return this;
        }
        /// Something else to do now and after every change.
        public Edges Then(Action<Vector2> a) { Again(); _then += a; a(_last); return this; }
        /// What was placed before the picture had its shape is placed again.
        void Again() { Vector2 s = Ui.Spare; if ((s - _last).sqrMagnitude < 0.01f) return; _last = s; foreach (Part p in _parts) Put(p, s); _then?.Invoke(s); }
        static void Put(Part p, Vector2 s)
        {
            if (p.Rect == null) return; Vector2 at = p.At, size = p.Size; foreach (char c in p.How) switch (c) { case 'l': at.x -= s.x; break; case 'r': at.x += s.x; break; case 't': at.y += s.y; break; case 'b': at.y -= s.y; break; case 'h': at.x -= s.x; size.x += 2 * s.x; break; case 'v': at.y += s.y; size.y += 2 * s.y; break; }
            p.Rect.anchoredPosition = at; if (size != p.Size || p.Rect.sizeDelta != size && (p.How.IndexOf('h') >= 0 || p.How.IndexOf('v') >= 0)) p.Rect.sizeDelta = size; if (p.On == null || p.Size.x <= 0) return; foreach (var (rect, on) in p.On) if (rect != null) { float half = rect.sizeDelta.x / 2; bool whole = rect.sizeDelta.x >= p.Size.x - 1; if (!whole) rect.anchoredPosition = new Vector2((on.x + half) * size.x / p.Size.x - half, on.y); }
        }
        void LateUpdate() => Again();

        // ---- which parts of an original window belong where
        /// The windows with a frame around the whole picture. True: the frame goes up and down as well.
        static readonly Dictionary<string, bool> Framed = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase) { { "frameToolbar", false }, { "sysToolBar", false }, { "gameInfo", false }, { "SystemSetting", false }, { "RoleStateWindow", false }, { "PropertyWindow", false }, { "EquipmentWindow", false }, { "magicWindow", false }, { "MissionWindow", false }, { "SmithWindow", false }, { "TradeWindow", false }, { "saveWindow", true }, { "loadWindow", true }, { "PictureViewWindow", true }, { "IntroductionWindow", true }, { "CastWindow", true }, { "MoviePlayWindow", true }, { "moviePreviewWindow", true }, { "picturePreviewWindow", true }, { "CombatEndingWindow", true }, { "PalTestWindow", true } };
        public static void Spread(Component on, string file, Atlas.Window w, Dictionary<Atlas.Window, RectTransform> made) { if (Framed.TryGetValue(file, out bool high)) foreach (Atlas.Window c in w.Children) Spread(Of(on), c, w.Area.position, high, made); if (Framed.ContainsKey(file) && w.Children.Count > 0 && w.Area.x >= 690) Of(on).Keep(made[w], "r"); }
        static void Spread(Edges e, Atlas.Window w, Vector2 from, bool high, Dictionary<Atlas.Window, RectTransform> made)
        {
            if (!made.TryGetValue(w, out RectTransform r) || from.x >= 690) return; Rect a = w.Area; a.position += from; string how = Side(a, high, w.Children.Count > 0 && Atlas.Named(w, "olNormalImage", "Image", "NormalImage", "BackgroundImage") == null, false); if (how == null) foreach (Atlas.Window c in w.Children) Spread(e, c, a.position, high, made); else e.Keep(r, how);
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
