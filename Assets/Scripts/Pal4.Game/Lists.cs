// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    /// Rows of text in the ruled table of the original: captions, lines, a bar at the right side; works with keys, mouse and finger.
    public sealed class ListView : MonoBehaviour, IScrollHandler, IDragHandler
    {
        public sealed class Row { public string[] Cells; public bool Usable = true; public Color? Color; public object Tag; /* a number with a smaller and a larger button in the second column */ public Action<int> Spin; /* a sign of the original behind the name */ public Sprite Sign; }
        const float Left = 2, Bar = 32, Sign = 104;
        /// Captions: "zi0 image|text when it is missing", or only a text.
        public string[] Header; public float[] Widths = { 0.6f, 0.3f }; public float RowHeight = 27; public bool Plain; public Color Ink = new Color(0.05f, 0.03f, 0.02f), Dim = new Color(0.5f, 0.5f, 0.5f);
        public readonly List<Row> Rows = new List<Row>(); public int Selected, Top; public Action<int> Pick, Change, Long; int _over = -1; /* the row under the pointer, or -1 */ public int Over { get => _over < Rows.Count ? _over : -1; internal set => _over = value; }
        Ui _ui; Atlas.Window _look; float _w, _h, _drag, _grip, _up, _track, _length; RectTransform _page, _thumb; readonly List<GameObject> _shown = new List<GameObject>(); readonly Picture[] _knob = new Picture[3];
        bool Ruled => Header != null; float Above => Header != null ? 28 : 6; float Room => _h + 2 - Above; float Inside => _w - Bar - Left;
        public int Visible => Mathf.Max(1, (int)((Room + 1) / RowHeight)); int Most => Mathf.Max(0, Rows.Count - Visible);
        /// Where a column begins and how wide it is, in the list.
        (float x, float w) Column(int n) { float x = Left; for (int i = 0; i < n; i++) x += Mathf.Floor(_w * Widths[i] + 0.5f); return (x, Mathf.Min(Mathf.Floor(_w * Widths[n] + 0.5f), Left + Inside - x)); }
        internal void Begin(Ui ui, Atlas.Window look, float w, float h) { _ui = ui; _look = look; _w = w; _h = h; Picture i = gameObject.GetComponent<Picture>(); if (i == null) i = gameObject.AddComponent<Picture>(); i.color = Color.clear; i.raycastTarget = true; }
        public void Fill(IEnumerable<Row> rows, int select = 0) { Rows.Clear(); Rows.AddRange(rows); Selected = Mathf.Clamp(select, 0, Mathf.Max(0, Rows.Count - 1)); Reveal(); Draw(); Change?.Invoke(Selected); }
        public Row Current => Selected >= 0 && Selected < Rows.Count ? Rows[Selected] : null;
        void Reveal() { Top = Mathf.Clamp(Top, Mathf.Max(0, Selected - Visible + 1), Mathf.Max(0, Selected)); Top = Mathf.Clamp(Top, 0, Most); }
        public void Move(int d) { if (Rows.Count == 0) return; Select((Selected + d + Rows.Count) % Rows.Count); }
        public void Select(int i) { if (i < 0 || i >= Rows.Count || i == Selected) return; Selected = i; Reveal(); Draw(); Change?.Invoke(i); }
        public void Confirm() { if (Current != null) Pick?.Invoke(Selected); }
        public void OnScroll(PointerEventData e) => Shift(e.scrollDelta.y > 0 ? -1 : 1);
        internal void Hold(PointerEventData e) => _drag = 0; public void OnDrag(PointerEventData e) { ListRow.Moved(); _drag += e.delta.y * Ui.Unit * Root / transform.lossyScale.y; while (Mathf.Abs(_drag) >= RowHeight) { int d = _drag > 0 ? 1 : -1; _drag -= d * RowHeight; Shift(d); } }
        /* a window that is drawn larger moves with the finger all the same */ float Root { get { if (_root == null) _root = GetComponentInParent<Canvas>().rootCanvas.transform; return _root.lossyScale.y; } } Transform _root;
        public void Shift(int d) => To(Top + d);
        public void To(int top) { top = Mathf.Clamp(top, 0, Most); if (top == Top) return; Top = top; Draw(); }
        Sprite Skin(string key, string image) { Sprite s = _look == null ? null : Atlas.Named(_look, key); return s != null ? s : Atlas.Get("MultiList0", image); }

        // ---- the bar of the original: body, two buttons, a handle of three pieces
        void Rail()
        {
            if (_thumb != null) return; float x = _w - Bar; Sprite up = Skin("olxVertScrollbarxUpButtonNormalImage", "fangjiao"), down = Skin("olxVertScrollbarxDownButtonNormalImage", "fangjiaob"), body = Skin("olxVertScrollbarBodyImage", "tiao"), knob = Skin("olxVertScrollbarxThumbNormalImage", "hk");
            _up = up == null ? 24 : Atlas.Size(up).y; float low = down == null ? 23 : Atlas.Size(down).y; _track = _h - 2 - _up - low; _length = Mathf.Min(_track, knob == null ? 17 : Bar * knob.rect.height / knob.rect.width); float half = Mathf.Floor(_up / 2 + 0.5f);
            Picture b = _ui.Picture(transform, body, x, half, Bar, _h - 2 - half - low / 2); if (body == null) b.color = new Color(0.4f, 0.6f, 0.7f, 0.5f); b.raycastTarget = true; b.gameObject.name = "rail"; var press = b.gameObject.AddComponent<PressArea>();
            float At(PointerEventData e) => RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out Vector2 v) ? -v.y : 0;
            press.Down = e => { float y = At(e), k = Knob; _grip = y >= k && y <= k + _length ? y - k : _length / 2; Pull(y - _grip); }; press.Drag = e => Pull(At(e) - _grip);
            Arrow(up, "Up", "fangjiao", x, 0, _up, -1); Arrow(down, "Down", "fangjiaob", x, _h - 2 - low, low, 1); _thumb = Ui.Box("thumb", transform); Ui.Place(_thumb, x, _up, Bar, _length); float cap = Mathf.Min(2, _length / 2);
            _knob[0] = _ui.Picture(_thumb, Skin("olxVertScrollbarxThumbNormalTopImage", "hk1"), 0, 0, Bar, cap); _knob[1] = _ui.Picture(_thumb, Skin("olxVertScrollbarxThumbNormalMiddleImage", "hk2"), 0, cap, Bar, _length - 2 * cap); _knob[2] = _ui.Picture(_thumb, Skin("olxVertScrollbarxThumbNormalBottomImage", "hk3"), 0, _length - cap, Bar, cap); foreach (Picture p in _knob) if (p.sprite == null) p.color = new Color(0.1f, 0.35f, 0.45f);
        }
        void Arrow(Sprite s, string key, string image, float x, float y, float h, int way)
        {
            Picture p = _ui.Picture(transform, s, x, y, Bar, h); if (s == null) p.color = Color.clear; p.raycastTarget = true; var b = p.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { highlightedSprite = Skin($"olxVertScrollbarx{key}ButtonHighlightImage", image + "1"), pressedSprite = Skin($"olxVertScrollbarx{key}ButtonPushedImage", image + "2") }; b.onClick.AddListener(() => { Ui.Heard(); Shift(way); });
        }
        float Knob => _up + (Most > 0 ? (_track - _length) * Top / Most : 0); void Pull(float y) => To(Mathf.RoundToInt((y - _up) / Mathf.Max(1, _track - _length) * Most));

        Text Cell(Transform parent, string s, float x, float y, float w, float h, TextAnchor a, Color c) { Text t = _ui.Label(parent, x, y, w, h, 13, a); Destroy(t.GetComponent<Shadow>()); t.horizontalOverflow = HorizontalWrapMode.Overflow; t.color = c; t.text = s; if (a == TextAnchor.MiddleLeft) Squeeze(t, w + 5); return t; }
        /// A text that is longer than its place is drawn narrower, so that it never runs into the next column.
        internal static void Squeeze(Text t, float room) { float need = t.preferredWidth; RectTransform r = t.rectTransform; if (need <= room + 0.5f) { r.localScale = Vector3.one; return; } r.sizeDelta = new Vector2(need, r.sizeDelta.y); r.localScale = new Vector3(Mathf.Max(0.6f, room / need), 1, 1); }
        void Captions(Transform to)
        {
            for (int c = 0; c < Header.Length && c < Widths.Length; c++)
            {
                (float x, float w) = Column(c); string[] k = Header[c].Split('|'); Sprite s = k.Length > 1 ? Atlas.Get("zi0", k[0]) : null; Vector2 size = Atlas.Size(s);
                if (s != null) _ui.Picture(to, s, x + Mathf.Floor((w - size.x) / 2), 2 + Mathf.Floor((22 - size.y) / 2), size.x, size.y); else Cell(to, k[k.Length - 1], x, 2, w, 22, TextAnchor.MiddleCenter, Ink);
                Sprite split = Skin("olxListHeaderxSegmentSplitterNormalImage", "xian2"); if (split != null) _ui.Picture(to, split, x + w - 2, 2, 2, 22);
            }
        }
        void Draw()
        {
            foreach (GameObject o in _shown) Destroy(o); _shown.Clear(); Rail(); Ui.Place(_thumb, _w - Bar, Knob, Bar, _length); _page = Ui.Box("page", transform); Ui.Place(_page, 0, 0, _w, _h + 2); _page.SetAsFirstSibling(); _shown.Add(_page.gameObject);
            bool marks = !Plain; Sprite line = marks ? Skin("olRowSegImage", "xian") : null, wall = Ruled ? Skin("olColumnSegImage", "xian2") : null; if (Ruled) Captions(_page);
            for (int c = 0; wall != null && c < Widths.Length; c++) { (float x, float w) = Column(c); _ui.Picture(_page, wall, x + w - 2, Above, 2, Room - 4); }
            for (int i = Top; i < Rows.Count && i < Top + Visible; i++)
            {
                int n = i; Row r = Rows[i]; float y = Above + (i - Top) * RowHeight; Sprite bar = i == Selected && marks ? Skin("olHoverRowImage", "xuanzhekuang") ?? Atlas.Get("gy0", "xuanzhekuang") : null; Picture p = _ui.Picture(_page, null, Left, y, Inside, RowHeight); p.color = Color.clear; p.raycastTarget = true;
                if (bar != null) _ui.Picture(p.transform, bar, 0, -2, Inside, RowHeight); else if (i == Selected && marks) p.color = new Color(0.6f, 0.45f, 0.2f, 0.4f); if (line != null) _ui.Picture(p.transform, line, 0, RowHeight - 4, Inside, 4);
                var touch = p.gameObject.AddComponent<ListRow>(); touch.List = this; touch.Index = n; touch.Use = (enter, only) => { if (n >= Rows.Count) return; if (enter) { _over = n; if (!only) Select(n); } else if (Selected != n) { Ui.Heard("wa02"); Select(n); } else { if (Pick != null) Ui.Heard(); Pick?.Invoke(n); } }; touch.Leave = () => { if (_over == n) _over = -1; };
                /* in the middle between two lines */ float top = 0, high = RowHeight - (Plain ? 0 : 4); Color ink = r.Color ?? (r.Usable ? Ink : Dim); for (int c = 0; c < r.Cells.Length && c < Widths.Length; c++) { (float x, float w) = Column(c); if (c == 1 && r.Spin != null) Number(p.transform, r, n, x - Left, w, ink); else Cell(p.transform, r.Cells[c], x - Left + 7, top, w - 14, high, TextAnchor.MiddleLeft, ink); }
                if (r.Sign != null) { Vector2 s = Atlas.Size(r.Sign); _ui.Picture(p.transform, r.Sign, Sign, (RowHeight - 4 - s.y) / 2, s.x, s.y); }
            }
        }
        int _spinning, _spun, _spins, _free; float _spinAt; void Turned(int n, int d) { if (n >= Rows.Count) return; Ui.Heard(); if (Selected != n) Select(n); Rows[n].Spin?.Invoke(d); }
        /// Held down a number runs: first after 0.4 seconds, then ten times a second. The rows are drawn anew meanwhile, so the pointer is asked itself.
        void Update() { if (_spinning == 0) return; Pointer q = Pointer.current; if (q == null || !q.press.isPressed) { /* the release itself is told by the interface */ if (++_free > 2) _spinning = 0; return; } if (Time.unscaledTime < _spinAt) return; _spinAt = Time.unscaledTime + 0.1f; _spins++; Turned(_spun, _spinning); } void OnDisable() => _spinning = 0;
        void Number(Transform row, Row r, int n, float x, float w, Color ink)
        {
            float gap = 24, wide = 14, at = x + Mathf.Max(0, (w - gap - 2 * wide) / 2); Cell(row, r.Cells[1], at + wide, 0, gap, RowHeight - 4, TextAnchor.MiddleCenter, ink);
            for (int s = 0; s < 2; s++) { int d = s == 0 ? -1 : 1; string image = s == 0 ? "arrowleft" : "arrowright"; Picture k = _ui.Picture(row, Atlas.Get("maimai0", image), at + s * (gap + wide), (RowHeight - 4 - 15) / 2, wide, 15); if (k.sprite == null) k.color = new Color(0.5f, 0.3f, 0.1f, 0.8f); /* the picture is small for a finger: the whole height of the row and what is beside it count */ Picture wideArea = _ui.Picture(row, null, at + s * (gap + wide) - (s == 0 ? 14 : 10), 0, wide + 24, RowHeight); wideArea.color = Color.clear; wideArea.raycastTarget = true; var turn = wideArea.gameObject.AddComponent<SpinArea>(); turn.List = this; turn.Down = () => { _spinning = d; _spun = n; _spinAt = Time.unscaledTime + 0.4f; _spins = _free = 0; }; turn.Up = moved => { bool held = _spinning != 0 && _spins > 0; _spinning = 0; if (!held && !moved) Turned(n, d); }; }
        }
    }
    /// The smaller and the larger button of a number. A finger that moves on it moves the list.
    public sealed class SpinArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IScrollHandler
    {
        public ListView List; public Action Down; public Action<bool> Up; public void OnPointerDown(PointerEventData e) => Down?.Invoke(); public void OnPointerUp(PointerEventData e) => Up?.Invoke(e.dragging); public void OnInitializePotentialDrag(PointerEventData e) { List.Hold(e); e.pointerDrag = List.gameObject; } public void OnScroll(PointerEventData e) => List.OnScroll(e);
    }
    public sealed class ListRow : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, IPointerClickHandler, IScrollHandler, IDragHandler, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        /// A finger that stays on a row does what the right button of a mouse does.
        const float Long = 0.55f; float _since = -1; bool _done; public int Index; public void OnPointerDown(PointerEventData e) { _done = false; _since = Fingers.By(e) && List.Long != null ? Time.unscaledTime : -1; } public void OnPointerUp(PointerEventData e) => _since = -1; void Update() { if (_since < 0 || Time.unscaledTime - _since < Long) return; _since = -1; if (Index >= List.Rows.Count) return; _done = true; Ui.Heard(); List.Long(Index); }
        /* the row is drawn anew while it is dragged; the list stays */ public void OnInitializePotentialDrag(PointerEventData e) { _pressed = this; List.Hold(e); e.pointerDrag = List.gameObject; } static ListRow _pressed; /* a finger that moves means the list */ internal static void Moved() { if (_pressed != null) _pressed._since = -1; }
        /* the pointer comes, or it presses; and whether it only is there and chooses nothing by that: a finger, or a mouse that only lies there */ public Action<bool, bool> Use; public ListView List; public Action Leave; Arrival _a; public void OnPointerEnter(PointerEventData e) => Use(true, !_a.Counts(e, true) || Fingers.By(e)); public void OnPointerMove(PointerEventData e) { if (_a.Counts(e, false)) Use(true, Fingers.By(e)); } public void OnPointerExit(PointerEventData e) => Leave?.Invoke();
        public void OnPointerClick(PointerEventData e) { if (!_done && !e.dragging && e.button == PointerEventData.InputButton.Left) Use(false, Fingers.By(e)); } public void OnScroll(PointerEventData e) => List.OnScroll(e); public void OnDrag(PointerEventData e) => List.OnDrag(e);
    }
}
