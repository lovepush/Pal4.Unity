// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The way of playing with fingers follows the PAL3 version (https://github.com/0x7c13/Pal3.Unity), GPL-3.0: a stick that appears under the left thumb, the camera under the right one, a short tap to do something.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    /// The controls for the field that lie on the picture. They are there while fingers are in use, and go when a key, a mouse or a gamepad is.
    public sealed class Fingers : MonoBehaviour
    {
        static readonly bool Asked = Array.IndexOf(Environment.GetCommandLineArgs(), "-touch") >= 0;
        /// A telephone or a tablet, or a computer that is asked to behave like one.
        public static bool Phone => Application.isMobilePlatform || Asked;
        /// Whether an event of the interface comes from a finger and not from a mouse.
        public static bool By(PointerEventData e) => e is ExtendedPointerEventData x && x.pointerType == UIPointerType.Touch;

        /// How far the thumb goes for a full step, how long and how far a tap may be, in units of the stage.
        public const float Range = 60, Short = 0.35f, Still = 14; const float Turn = 0.3f;
        sealed class Finger { public int Id; public bool Walks, Moved; public Vector2 From, Now; public float Since; }
        readonly List<Finger> _down = new List<Finger>(); Main _g; RectTransform _all, _ring, _knob, _corner; CanvasGroup _group; Picture _ringLook, _knobLook; Round3 _jump, _next, _skill, _mark; float _seen, _scale; int _which = -1; bool _on;
        Vector2 _look, _stick; float _pinch = 1; Vector2? _poke; bool _held, _wantNext, _wantSkill, _wantMark; Vector4 _inset = new Vector4(-1, 0, 0, 0);
        public bool Shown => _on; public Vector2 Stick => _stick; /* for the tests: the places of the buttons on the picture */ public Vector3 Middle(string n) { foreach (Round3 b in All) if (b.Name == n) return b.Rect.TransformPoint(b.Rect.rect.center); return Vector3.zero; } public bool Has(string n) { foreach (Round3 b in All) if (b.Name == n) return b.Rect.gameObject.activeSelf; return false; }

        sealed class Round3 { public string Name; public RectTransform Rect; public Picture Look; public Text Text; public Color Ink; bool _dim; int _look; /* a picture that is all of the button, without letters */ public Sprite Art { get; private set; } public void Dress(Sprite s) { if (Art == s) return; Art = s; Text.gameObject.SetActive(s == null); Paint(_look); } public void Dim(bool on) { if (_dim == on) return; _dim = on; Color c = Look.color; c.a = on ? 0.4f : Solid; Look.color = c; Color t = Ink; t.a = on ? 0.5f : 1; Text.color = t; } public void Rest() { Paint(0); } public void Paint(int look) { _look = look; Sprite p = Art != null ? Art : Atlas.Bead(look); if (p != null) Look.sprite = p; if (Art != null) { float v = look == 2 ? 0.8f : 1; Look.color = new Color(v, v, v, Look.color.a); } Look.rectTransform.localScale = Vector3.one * (look == 2 ? 0.93f : 1); } public const float Solid = 0.9f; }
        /// Takes every finger that no button takes.
        sealed class Ground : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler { public Fingers Of; public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false; public void OnPointerDown(PointerEventData e) => Of.Down(e); public void OnPointerUp(PointerEventData e) => Of.Up(e); public void OnDrag(PointerEventData e) => Of.Drag(e); }

        public static Fingers Create(Main g, RectTransform layer)
        {
            var f = layer.gameObject.AddComponent<Fingers>(); f._g = g; f._all = layer; f.Build(); return f;
        }
        void Build()
        {
            var ground = Ui.Box("ground", _all).gameObject.AddComponent<Picture>(); ground.color = Color.clear; Ui.Fill(ground.rectTransform); ground.gameObject.AddComponent<Ground>().Of = this; _group = _all.gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0; _group.blocksRaycasts = false;
            _ringLook = Round("ring", _all, 2 * Range + 22, Circle(true)); _ring = _ringLook.rectTransform; _knobLook = Round("knob", _ring, 66, Circle(false)); _knob = _knobLook.rectTransform; _knob.anchorMin = _knob.anchorMax = new Vector2(0.5f, 0.5f); _corner = Ui.Box("buttons", _all); _corner.anchorMin = _corner.anchorMax = _corner.pivot = new Vector2(1, 0); _corner.sizeDelta = Vector2.zero;
            _skill = Make("技能", () => _wantSkill = true); _mark = Make("路标", () => _wantMark = true); _next = Make("换人", () => _wantNext = true); _jump = Make("跳跃", () => _held = true, () => _held = false); foreach (Round3 b in All) b.Rect.gameObject.SetActive(false); Rest();
        }
        Round3[] All => new[] { _skill, _mark, _next, _jump };
        /* around the corner, from its middle: the first is the largest */ static readonly Vector3[] Seats = { new Vector3(-74, 72, 92), new Vector3(-172, 58, 78), new Vector3(-60, 170, 78) }; static readonly Vector3 Above = new Vector3(-166, 158, 96);
        /// The buttons lie in an arc around the lower right corner. Only those that are of use take a seat; the one for a leap has a place of its own and is there where one can leap.
        void Arrange(bool skill, bool mark, bool next, bool jump)
        {
            float k = Options.ButtonScale; int which = (skill ? 1 : 0) | (mark ? 2 : 0) | (next ? 4 : 0) | (jump ? 8 : 0); if (which == _which && k == _scale) return; bool leapt = _which >= 0 && (_which & 8) != 0; _which = which; _scale = k; int seat = 0;
            void Sit(Round3 b, bool on, Vector3 at) { if (b.Rect.gameObject.activeSelf != on) { b.Rest(); b.Rect.gameObject.SetActive(on); } if (!on) return; float size = at.z * k; b.Rect.anchoredPosition = new Vector2(at.x, at.y) * k; b.Rect.sizeDelta = new Vector2(size + 8, size + 8); b.Look.rectTransform.sizeDelta = new Vector2(size, size); b.Text.fontSize = Mathf.RoundToInt(size * 0.29f); b.Text.rectTransform.sizeDelta = new Vector2(size, size); }
            foreach (var (b, on) in new[] { (_skill, skill), (_mark, mark), (_next, next) }) Sit(b, on, Seats[on ? seat++ : 0]); Sit(_jump, jump, Above); /* a button that goes away under the finger never hears that it was let go */ if (leapt && !jump) _held = false;
        }
        static Picture Round(string n, Transform p, float size, Sprite s) { var i = Ui.Box(n, p).gameObject.AddComponent<Picture>(); i.rectTransform.anchorMin = i.rectTransform.anchorMax = Vector2.zero; i.rectTransform.sizeDelta = new Vector2(size, size); i.sprite = s; i.raycastTarget = false; return i; }
        Round3 Make(string text, Action down, Action up = null)
        {
            RectTransform r = Ui.Box(text, _corner); r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0.5f); var hit = r.gameObject.AddComponent<Hoop>(); hit.color = Color.clear;
            Sprite art = Atlas.Bead(0); var i = Ui.Box("face", r).gameObject.AddComponent<Picture>(); i.raycastTarget = false; i.sprite = art != null ? art : Circle(false); i.color = art != null ? new Color(1, 1, 1, Round3.Solid) : new Color(0.3f, 0.4f, 0.75f, 0.6f);
            Text t = _g.Ui.Words(i.transform, text, 0, 0, 80, 80, 20, TextAnchor.MiddleCenter, new Color32(0xff, 0xff, 0xb4, 255)); t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 0.5f); t.rectTransform.anchoredPosition = Vector2.zero; t.raycastTarget = false; for (int n = 0; n < 2; n++) { var o = t.gameObject.AddComponent<Outline>(); o.effectDistance = n == 0 ? new Vector2(1, 0.5f) : new Vector2(0.5f, -1); o.effectColor = new Color(0, 0, 0.1f, 0.95f); }
            var b = new Round3 { Name = text, Rect = r, Look = i, Text = t, Ink = t.color }; var press = r.gameObject.AddComponent<PressArea>(); press.Down = e => { b.Paint(2); down(); }; press.Up = e => { b.Rest(); up?.Invoke(); }; return b;
        }
        /// Only the circle takes the finger: between the buttons the camera is turned.
        sealed class Hoop : Picture { public override bool IsRaycastLocationValid(Vector2 at, Camera c) => RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, at, c, out Vector2 p) && (p - rectTransform.rect.center).magnitude <= rectTransform.rect.width / 2; }

        // ---- fingers on the ground
        Vector2 At(PointerEventData e) => RectTransformUtility.ScreenPointToLocalPointInRectangle(_all, e.position, e.pressEventCamera, out Vector2 v) ? v - _all.rect.min : Vector2.zero;
        void Down(PointerEventData e)
        {
            if (!_on || e.button != PointerEventData.InputButton.Left) return; Vector2 at = At(e); bool left = at.x < _all.rect.width / 2; if (left && _down.Exists(f => f.Walks)) return; _down.RemoveAll(f => f.Id == e.pointerId); _down.Add(new Finger { Id = e.pointerId, Walks = left, From = at, Now = at, Since = Time.unscaledTime }); if (left) { _ring.anchoredPosition = at; Paint(0.42f, 0.75f); }
        }
        void Drag(PointerEventData e)
        {
            Finger f = _down.Find(x => x.Id == e.pointerId); if (f == null) return; Vector2 at = At(e), by = at - f.Now; if ((at - f.From).magnitude > Still) f.Moved = true;
            if (f.Walks) { f.Now = at; _stick = Vector2.ClampMagnitude((at - f.From) / Range, 1); _knob.anchoredPosition = _stick * Range; return; }
            Finger other = _down.Find(x => x != f && !x.Walks); if (other == null) _look += by; else { float was = Vector2.Distance(f.Now, other.Now), now = Vector2.Distance(at, other.Now); f.Moved = other.Moved = true; if (was > 20 && now > 20) _pinch *= was / now; } f.Now = at;
        }
        void Up(PointerEventData e)
        {
            Finger f = _down.Find(x => x.Id == e.pointerId); if (f == null) return; _down.Remove(f); if (f.Walks) Rest(); else if (f.Moved) _turned = Time.unscaledTime; if (!f.Moved && Time.unscaledTime - f.Since <= Short) _poke = e.position;
        }
        /// The stick goes back to its corner, where it only shows that it is there.
        void Rest() { _stick = Vector2.zero; _knob.anchoredPosition = Vector2.zero; Vector4 i = Ui.Inset; _ring.anchoredPosition = new Vector2(116 + i.x, 112 + i.y); Paint(0.2f, 0.3f); }
        /// Whoever does not want to see the stick walks just the same.
        void Paint(float ring, float knob) { bool seen = Options.Stick; if (_ringLook.enabled != seen) _ringLook.enabled = _knobLook.enabled = seen; _ringLook.color = new Color(0.85f, 0.97f, 1, ring); _knobLook.color = new Color(0.9f, 0.98f, 1, knob); }
        /// Lets go of everything: the controls are taken away, or the program is.
        public void Drop() { _down.Clear(); Rest(); _held = _wantNext = _wantSkill = _wantMark = false; _look = Vector2.zero; _pinch = 1; _poke = null; foreach (Round3 b in All) b.Rest(); }
        void OnApplicationFocus(bool on) { if (!on && _ring != null) Drop(); } void OnApplicationPause(bool on) { if (on && _ring != null) Drop(); }

        /// How long the view stays where the right thumb has left it before it follows again, and how fast it does.
        public const float Patience = 1.5f; public static readonly float[] Paces = { 0, 35, 60, 100 }; float _turned = -Patience;
        /// How fast the view may turn behind the leader now, in degrees in a second: while the left thumb walks, unless another finger has the view.
        public float Trail => !_on || _stick == Vector2.zero || Time.unscaledTime - _turned < Patience || _down.Exists(f => !f.Walks) ? 0 : Paces[Options.Trail];
        /// What the fingers did since the last frame.
        internal void Give(ref Controls c, float turn)
        {
            if (!_on) return; c.Move += _stick; c.Look += _look * Turn * turn; if (_pinch != 1) c.Pinch = _pinch; c.Hold |= _held; c.Next |= _wantNext; c.Skill |= _wantSkill; c.Mark |= _wantMark; if (_poke.HasValue) c.Poke = _poke; _wantNext = _wantSkill = _wantMark = false; _look = Vector2.zero; _pinch = 1; _poke = null;
        }
        /// Once in every frame, with what there is to do here.
        /// On a screen that can be touched the buttons may stay, whatever else is used.
        public static bool Always => Options.TouchAlways && (Phone || UnityEngine.InputSystem.Touchscreen.current != null);
        public void Show(bool on, string label)
        {
            if (_on != on) { _on = on; _group.blocksRaycasts = on; Drop(); } _seen = Mathf.MoveTowards(_seen, on ? 1 : 0, Time.unscaledDeltaTime * 7); if (_group.alpha != _seen) _group.alpha = _seen; if (!on) return;
            Vector4 inset = Ui.Inset; if (inset != _inset) { _inset = inset; _corner.anchoredPosition = new Vector2(-inset.z, inset.y); if (!_down.Exists(f => f.Walks)) Rest(); }
            bool maze = _g.Skills.Allowed; if (maze) { _skill.Dim(!_g.Skills.Ready); Sign(_g.State.Leader); } Arrange(maze, maze, _g.Party != null && _g.Party.Members().Count() > 1, label == Main.Jump || _held && _g.Leap.Charging); if (_ringLook.enabled != Options.Stick) _ringLook.enabled = _knobLook.enabled = Options.Stick;
        }

        /// The button shows what the leader can do here.
        void Sign(int who) { if (who == _who && _skill.Art != null) return; _who = who; _skill.Dress(Hud.SkillSign(who)); }
        int _who = -1; /* for the tests */ public Sprite SkillSign => _skill.Art; public Picture Face(string n) => All.First(b => b.Name == n).Look; public bool Lettered(string n) => All.First(b => b.Name == n).Text.isActiveAndEnabled;

        static Sprite _full, _hoop; static Sprite Circle(bool hoop)
        {
            Sprite s = hoop ? _hoop : _full; if (s != null) return s; const int n = 128; const float c = (n - 1) / 2f; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var p = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x - c, y - c).magnitude, a = Mathf.Clamp01(c - d); if (hoop) a *= Mathf.Max(0.35f, Mathf.Clamp01(1 - Mathf.Abs(d - c + 3.5f) / 3f)); else a *= Mathf.Lerp(0.75f, 1, d / c); p[y * n + x] = new Color(1, 1, 1, a); }
            t.SetPixels32(p); t.Apply(true, true); s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f)); if (hoop) _hoop = s; else _full = s; return s;
        }
    }
}
