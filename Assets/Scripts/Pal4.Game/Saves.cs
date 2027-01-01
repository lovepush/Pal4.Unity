// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The save cards follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later. Pictures come from the player's own data.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// Ten pages with ten cards each, four in sight; slot 0 is the file that the first version of this program wrote.
    public sealed class SaveList
    {
        public const int Size = 10; const float Left = 2, Top = 24, Wide = 602, Bar = 32; readonly float _high, _pitch, _w, _h; readonly LayoutView _v; readonly ListView _l; readonly string _button, _mask, _label; readonly Main _g = Main.Instance; readonly RectTransform _page, _thumb; readonly Picture[] _marks = new Picture[Size]; readonly Texture2D[] _shots = new Texture2D[Size]; readonly bool[] _used = new bool[Size]; readonly float _up, _track, _length; readonly Picture[] _knob = new Picture[3];
        int _at = -1; bool _save; float _scroll, _grip; public Action Loaded; /* what has to happen before a save is written */ public Action Saving; public int Page { get; private set; } public int Selected => _at; public float Scroll => _scroll; float Most => Mathf.Max(0, Size * _pitch - _high);
        public SaveList(LayoutView v, ListView l, string button, string mask, string label)
        {
            _v = v; _l = l; _button = button; _mask = mask; _label = label; for (int i = 0; i < 10; i++) v.Recast(button + i, _g.Ui.Song); Text on = v.Recast(label, _g.Ui.Song); if (on != null) on.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < 10; i++) { int n = i; v.Click(button + i, () => Turn(n)); } if (l == null) return; Vector2 s = ((RectTransform)l.transform).sizeDelta; _w = s.x; _h = s.y; _high = _h - 2 - Top; _pitch = _high / 4;
            RectTransform view = Ui.Box("cards", l.transform); Ui.Place(view, Left, Top, Wide, _high); view.gameObject.AddComponent<RectMask2D>(); Area(view.gameObject, null, null); _page = Ui.Box("page", view); Ui.Place(_page, 0, 0, Wide, Size * _pitch);
            // the bar: body, two buttons, a handle of three pieces
            float x = _w - Bar; Sprite up = Atlas.Get("MultiList0", "fangjiao"), down = Atlas.Get("MultiList0", "fangjiaob"), body = Atlas.Get("MultiList0", "tiao"), knob = Atlas.Get("MultiList0", "hk"); _up = up == null ? 24 : Atlas.Size(up).y; float low = down == null ? 23 : Atlas.Size(down).y; _track = _h - 2 - _up - low; _length = Mathf.Min(_track, knob == null ? 17 : Bar * knob.rect.height / knob.rect.width);
            Picture b = _g.Ui.Picture(l.transform, body, x, 0, Bar, _h - 2); if (body == null) b.color = new Color(0.4f, 0.6f, 0.7f, 0.5f); Area(b.gameObject, null, null); var press = b.gameObject.AddComponent<PressArea>(); press.Down = e => { float y = At(b, e); _grip = y >= Knob && y <= Knob + _length ? y - Knob : _length / 2; Pull(y - _grip); }; press.Drag = e => Pull(At(b, e) - _grip);
            Arrow(up, "fangjiao", x, 0, _up, -1); Arrow(down, "fangjiaob", x, _h - 2 - low, low, 1); _thumb = Ui.Box("thumb", l.transform); Ui.Place(_thumb, x, _up, Bar, _length); float cap = Mathf.Min(2, _length / 2); _knob[0] = _g.Ui.Picture(_thumb, null, 0, 0, Bar, cap); _knob[1] = _g.Ui.Picture(_thumb, null, 0, cap, Bar, _length - 2 * cap); _knob[2] = _g.Ui.Picture(_thumb, null, 0, _length - cap, Bar, cap); Paint();
        }
        void Paint() { for (int i = 0; i < 3; i++) { _knob[i].sprite = Atlas.Get("MultiList0", "hk" + (i + 1)); if (_knob[i].sprite == null) _knob[i].color = new Color(0.1f, 0.35f, 0.45f); } }
        void Arrow(Sprite s, string name, float x, float y, float h, int way) { Picture p = _g.Ui.Picture(_l.transform, s, x, y, Bar, h); if (s == null) p.color = Color.clear; p.raycastTarget = true; var b = p.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; b.transition = Selectable.Transition.SpriteSwap; b.spriteState = new SpriteState { highlightedSprite = Atlas.Get("MultiList0", name + "1"), pressedSprite = Atlas.Get("MultiList0", name + "2") }; b.onClick.AddListener(() => { Ui.Heard(); To(_scroll + way * _pitch); }); }
        CardArea Area(GameObject o, Action<bool> enter, Action click) { Picture i = o.GetComponent<Picture>(); if (i == null) { i = o.AddComponent<Picture>(); i.color = Color.clear; } i.raycastTarget = true; var a = o.AddComponent<CardArea>(); a.Enter = enter; a.Click = click; a.Wheel = d => To(_scroll - Mathf.Sign(d) * _pitch); if (o.name != "image") a.Pull = d => To(_scroll + d * Ui.Unit); return a; }
        static float At(Picture b, PointerEventData e) => RectTransformUtility.ScreenPointToLocalPointInRectangle(b.rectTransform, e.position, e.pressEventCamera, out Vector2 v) ? -v.y : 0;
        float Knob => _up + (Most > 0 ? (_track - _length) * _scroll / Most : 0); void Pull(float y) => To((y - _up) / Mathf.Max(1, _track - _length) * Most);
        public void To(float y) { _scroll = Mathf.Clamp(y, 0, Most); _page.anchoredPosition = new Vector2(0, _scroll); Ui.Place(_thumb, _w - Bar, Knob, Bar, _length); }
        void Reveal(int i) { if (i * _pitch < _scroll) To(i * _pitch); else if ((i + 1) * _pitch > _scroll + _high) To((i + 1) * _pitch - _high); }

        public void Show(bool save) { _save = save; int n = GameState.Newest; Turn(n / Size, n % Size); }
        public void Turn(int n, int row = 0)
        {
            if (_l == null || n < 0 || n > 9) return; Page = n; RectTransform b = _v.At(_button + n), m = _v.At(_mask); if (b != null && m != null) { _v.On(_mask, true); _v.Front(_mask); m.anchoredPosition = b.anchoredPosition + new Vector2(-30, 25); Text t = _v.Label(_button + n); _v.Write(_label, t != null && t.text.Length > 0 ? t.text : $"{n * Size + 1}~{(n + 1) * Size}"); }
            for (int i = _page.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_page.GetChild(i).gameObject); foreach (Texture2D t in _shots) if (t != null) UnityEngine.Object.Destroy(t); for (int i = 0; i < Size; i++) Card(i); _at = -1; To(0); Select(row);
        }
        /// One card, drawn from back to front: picture, frame, number, heads with levels, chapter, time, place, and the light of the chosen one.
        void Card(int i)
        {
            int slot = Page * Size + i; GameState s = GameState.Peek(slot); _used[i] = s != null; _shots[i] = null; RectTransform r = Ui.Box("card" + i, _page); Ui.Place(r, 0, i * _pitch + 1, Wide, _pitch); if (s != null) { Sprite shot = GameState.Thumbnail(slot); if (shot != null) { _shots[i] = shot.texture; _g.Ui.Picture(r, shot, 495, 7, 98, 75); } }
            Sprite frame = s != null ? Atlas.Get("kuang20", "kuang20") : Atlas.Get("kuang0", "kuang21"); Picture f = _g.Ui.Picture(r, frame, 0, 0, 601, 91); if (frame == null) f.color = new Color(0.5f, 0.75f, 0.85f, 0.35f); Words(r, (slot + 1).ToString(), 0, 35, 28, 17, TextAnchor.MiddleCenter);
            if (s != null)
            {
                float x = 27; string second = s.Get("garb/0", 0) != 0 ? "_2" : ""; string[] heads = { "tou1b", "tou2b", "tou4b", "tou3b" }; string level = _g.Text("GameString", 201) ?? "%d级";
                for (int p = 0; p < 4; p++) { if (!s.Team[p]) continue; _g.Ui.Picture(r, Atlas.Get("gy0", heads[p] + second) ?? Atlas.Get("gy0", heads[p]), x, 3, 53, 71); Words(r, level.Replace("%d", s.Get("level/" + p, 1).ToString()), x, 67, 53, 17, TextAnchor.MiddleCenter); x += 53; }
                Row story = null; foreach (Row q in _g.Party.Tables.All("StoryDesc")) if (q.I("ID") <= s.Shared[0]) story = q; if (story != null) { Words(r, Ui.Rich(story.S("CHAPTER")), 259, 37, 62, 17); Words(r, Ui.Rich(story.S("MEMO")), 259, 62, 226, 17); }
                var t = TimeSpan.FromSeconds(s.Seconds); Words(r, $"{(int)t.TotalHours}: {t.Minutes:00}: {t.Seconds:00}", 325, 37, 100, 17); Words(r, s.Place, 259, 11, 226, 17);
            }
            Sprite light = Atlas.Get("gy0", "xuanzhekuang2"); _marks[i] = _g.Ui.Picture(r, light, 0, 0, 601, 91); if (light == null) _marks[i].color = new Color(1, 0.9f, 0.4f, 0.25f); _marks[i].enabled = false; int n = i; Area(r.gameObject, on => { if (!_g.Touching && !_g.Ui.MenuOpen) Mark(n); }, () => { Ui.Heard(); Mark(n); Pick(); });
        }
        void Words(RectTransform r, string s, float x, float y, float w, float h, TextAnchor a = TextAnchor.MiddleLeft) { Text t; if (_g.Ui.Song != null) t = _g.Ui.Print(_g.Ui.Song, r, x, y, w, h, _g.Ui.Song.Size, a); else { t = _g.Ui.Label(r, x, y, w, h, 13, a); UnityEngine.Object.Destroy(t.GetComponent<Shadow>()); } t.horizontalOverflow = HorizontalWrapMode.Overflow; t.color = Color.black; t.text = s ?? ""; }
        void Mark(int i) { if (_at >= 0) _marks[_at].enabled = false; _at = i; _marks[i].enabled = true; } public void Select(int i) { i = Mathf.Clamp(i, 0, Size - 1); Mark(i); Reveal(i); }
        public void Pick()
        {
            if (_at < 0) return; int slot = Page * Size + _at; bool used = GameState.At(slot); if (!_save && !used) { _g.Ui.Toast(_g.Say(111, "目前无法使用"), 2); return; } string q = _save ? used ? _g.Text("GameString", 109) ?? "确定要覆盖这个进度吗？" : _g.Text("GameString", 231) ?? "确定要储存进度吗？" : _g.Text("GameString", 229) ?? "确定要读取这个进度吗？";
            _g.Ui.Ask(q, 0); _g.MenuDone(k => { if (k != 0) return; if (_save) { Saving?.Invoke(); if (_g.SaveGame(slot)) { float y = _scroll; Turn(Page, _at); To(y); } } else if (_g.LoadGame(slot)) Loaded?.Invoke(); });
        }
        public void Tick(Controls c) { if (_l == null) return; if (c.Left) Turn(Page - 1, 0); else if (c.Right) Turn(Page + 1, 0); if (c.Up && _at > 0) Select(_at - 1); if (c.Down && _at < Size - 1) Select(_at + 1); if (c.Confirm) Pick(); }
    }
    /// Takes the pointer for a card or for the ground of the list.
    public sealed class CardArea : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerClickHandler, IScrollHandler, IBeginDragHandler, IDragHandler
    {
        public Action<bool> Enter; public Action Click; public Action<float> Wheel, Pull; Arrival _a; public void OnPointerEnter(PointerEventData e) { if (_a.Counts(e, true)) Enter?.Invoke(true); } public void OnPointerMove(PointerEventData e) { if (_a.Counts(e, false)) Enter?.Invoke(true); } public void OnPointerClick(PointerEventData e) { if (!e.dragging && e.button == PointerEventData.InputButton.Left) Click?.Invoke(); } public void OnScroll(PointerEventData e) { if (e.scrollDelta.y != 0) Wheel?.Invoke(e.scrollDelta.y); } public void OnBeginDrag(PointerEventData e) { } public void OnDrag(PointerEventData e) => Pull?.Invoke(e.delta.y);
    }

    /// Saving at a save point.
    public sealed class SaveWindow : GameWindow
    {
        SaveList _s; public SaveList Saves => _s; protected override float Dim => 0.6f;
        public Action Saving; protected override void Build() { LayoutView v = LayoutView.Open(Ui, Stage, "saveWindow"); if (v == null) { Close(); return; } v.Click("BtnClose", Close); v.Lists.TryGetValue("List", out ListView l); if (l != null) { l.transform.parent.SetAsLastSibling(); l.transform.SetAsLastSibling(); } _s = new SaveList(v, l, "BtnLoad", "ImgSelectMask", "StaticMask") { Saving = Saving }; _s.Show(true); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) Close(); else _s?.Tick(c); }
    }
    /// Loading from the title.
    public sealed class LoadWindow : GameWindow
    {
        SaveList _s; public SaveList Saves => _s; protected override float Dim => 0.6f;
        protected override void Build() { LayoutView v = LayoutView.Open(Ui, Stage, "loadWindow"); if (v == null) { Close(); return; } v.Click("BtnClose", Close); v.Lists.TryGetValue("List", out ListView l); if (l != null) { l.transform.parent.SetAsLastSibling(); l.transform.SetAsLastSibling(); } _s = new SaveList(v, l, "BtnLoad", "ImgSelectMask", "StaticMask") { Loaded = Close }; _s.Show(false); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) Close(); else _s?.Tick(c); }
    }
}
