// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    /// A window on something higher than itself, with the bar of the original beside it: wheel, finger, handle, the two buttons. Without need for it there is no bar.
    public sealed class Scroller : MonoBehaviour, IScrollHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const float Bar = 26; const float Up = 22, Step = 47, Least = 30;
        Ui _ui; RectTransform _page, _thumb; float _view, _high, _x, _grip, _speed, _told; bool _held; readonly Picture[] _knob = new Picture[3]; public Action<float> Moved;
        public RectTransform Page => _page; public float Top { get; private set; } public float Most => Mathf.Max(0, _high - _view); float Track => _view - 2 * Up; float Length => Mathf.Clamp(Track * _view / Mathf.Max(1, _high), Least, Track);
        /// What is left of a width for the things inside when they are so high.
        public static float Room(float width, float view, float high) => high > view + 0.5f ? width - Bar - 4 : width;

        public static Scroller Open(Ui ui, Transform parent, float x, float y, float w, float view, float high, float top = 0)
        {
            RectTransform r = Ui.Box("scroller", parent); Ui.Place(r, x, y, w, view); var hit = r.gameObject.AddComponent<Picture>(); hit.color = Color.clear; var s = r.gameObject.AddComponent<Scroller>(); s._ui = ui; s._view = view; s._high = high;
            float room = Room(w, view, high); RectTransform pane = Ui.Box("pane", r); Ui.Place(pane, 0, 0, room, view); pane.gameObject.AddComponent<RectMask2D>(); s._page = Ui.Box("page", pane); Ui.Place(s._page, 0, 0, room, Mathf.Max(view, high)); if (s.Most > 0) s.Rail(w - Bar); s.To(top); return s;
        }
        void Rail(float x)
        {
            _x = x; Sprite up = Atlas.Get("MultiList0", "fangjiao"), down = Atlas.Get("MultiList0", "fangjiaob"), body = Atlas.Get("MultiList0", "tiao"); Picture b = _ui.Picture(transform, body, x, Up / 2, Bar, _view - Up); if (body == null) b.color = new Color(0.4f, 0.6f, 0.7f, 0.5f); b.raycastTarget = true; b.name = "rail"; var press = b.gameObject.AddComponent<PressArea>();
            float At(PointerEventData e) => RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out Vector2 v) ? -v.y : 0; float Knob() => -_thumb.anchoredPosition.y; void Pull(float y) => To((y - Up) / Mathf.Max(1, Track - Length) * Most);
            press.Down = e => { _speed = 0; float y = At(e), k = Knob(); _grip = y >= k && y <= k + Length ? y - k : Length / 2; Pull(y - _grip); }; press.Drag = e => Pull(At(e) - _grip);
            Arrow(up, "fangjiao", 0, -1); Arrow(down, "fangjiaob", _view - Up, 1); _thumb = Ui.Box("thumb", transform); Ui.Place(_thumb, x, Up, Bar, Length); float cap = Mathf.Min(2, Length / 2);
            _knob[0] = _ui.Picture(_thumb, Atlas.Get("MultiList0", "hk1"), 0, 0, Bar, cap); _knob[1] = _ui.Picture(_thumb, Atlas.Get("MultiList0", "hk2"), 0, cap, Bar, Length - 2 * cap); _knob[2] = _ui.Picture(_thumb, Atlas.Get("MultiList0", "hk3"), 0, Length - cap, Bar, cap); foreach (Picture p in _knob) if (p.sprite == null) p.color = new Color(0.1f, 0.35f, 0.45f);
        }
        void Arrow(Sprite s, string image, float y, int way)
        {
            Picture p = _ui.Picture(transform, s, _x, y, Bar, Up); p.name = way < 0 ? "scroll_up" : "scroll_down"; if (s == null) p.color = new Color(0.3f, 0.6f, 0.75f); p.raycastTarget = true; var b = p.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; if (s != null) { b.transition = Selectable.Transition.SpriteSwap; b.spriteState = new SpriteState { highlightedSprite = Atlas.Get("MultiList0", image + "1"), pressedSprite = Atlas.Get("MultiList0", image + "2") }; } b.onClick.AddListener(() => { Ui.Heard(); _speed = 0; To(Top + way * Step); });
        }
        /// The same place of things that have become higher or lower.
        public void To(float top) { Top = Mathf.Clamp(top, 0, Most); _page.anchoredPosition = new Vector2(0, Top); if (_thumb != null) _thumb.anchoredPosition = new Vector2(_x, -Up - (Most > 0 ? (Track - Length) * Top / Most : 0)); if (Top != _told) { _told = Top; Moved?.Invoke(Top); } }
        /// Moves no more than needed to have this part in sight.
        public void Reveal(float from, float to) { _speed = 0; if (from < Top) To(from); else if (to > Top + _view) To(to - _view); }
        public void Steer(Controls c) { if (Mathf.Abs(c.Move.y) > 0.2f) To(Top - c.Move.y * 320 * Time.unscaledDeltaTime); }

        public void OnScroll(PointerEventData e) { _speed = 0; To(Top - Mathf.Sign(e.scrollDelta.y) * Step); }
        public void OnInitializePotentialDrag(PointerEventData e) => _speed = 0;
        public void OnBeginDrag(PointerEventData e) { _held = true; _speed = 0; }
        public void OnDrag(PointerEventData e) { if (Most <= 0) return; float d = e.delta.y * Ui.Unit; To(Top + d); _speed = Mathf.Lerp(_speed, d / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.4f); }
        public void OnEndDrag(PointerEventData e) { _held = false; if (Mathf.Abs(_speed) < 60) _speed = 0; }
        /// A quick finger lets the list run on for a while.
        void Update() { if (_held) { if (Time.unscaledDeltaTime > 0) _speed *= Mathf.Exp(-6 * Time.unscaledDeltaTime); return; } if (_speed == 0) return; To(Top + _speed * Time.unscaledDeltaTime); _speed *= Mathf.Exp(-4.5f * Time.unscaledDeltaTime); if (Mathf.Abs(_speed) < 15 || Top <= 0 || Top >= Most) _speed = 0; }
    }
}
