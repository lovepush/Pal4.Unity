// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Pal4.Game
{
    /// Everything that is drawn over the scene while one walks about: map, clock, hints, poems, weather, film looks.
    [DefaultExecutionOrder(500)] public sealed class Hud : MonoBehaviour
    {
        sealed class Sheet { public int Scale; public Vec3 Max, Min; public Texture2D Picture; public Color32[] Full, Shown; public string Key; }
        Main _g; RectTransform _layer, _corner, _map, _icons, _actor; LayoutView _v; readonly List<Sheet> _sheets = new List<Sheet>(); int _level, _now = -1; bool _fog; Vector2 _seen = new Vector2(-999, -999); float _next; string _seconds = ""; RectTransform _right; LayoutView _p; int _face = -1, _gait = -1, _skill = -1, _hpRing = -1, _rageRing = -1; int _lastCx = int.MinValue, _lastCy = int.MinValue; float _lastDots = -1, _lastYaw = float.NaN, _lastOpen = -1; public bool Head => _p != null; public int Pinned { get; private set; } public int Sheets => _sheets.Count; public bool MapShown => _v != null && _corner.gameObject.activeSelf && _now >= 0 && Wanted;
        /// Whether this place is a maze with a map. Only there the original shows the buttons for what a character can do and for the signposts; towns and rooms have none.
        public bool Maze => _fog && Mapped;
        bool Mapped { get { foreach (Sheet s in _sheets) if (s.Picture != null) return true; return false; } } static int _wanted = -1; public static void ClearCache() => _wanted = -1; static bool Wanted { get { if (_wanted < 0) _wanted = PlayerPrefs.GetInt(Options.Root + "map", 1) != 0 ? 1 : 0; return _wanted != 0; } set { _wanted = value ? 1 : 0; PlayerPrefs.SetInt(Options.Root + "map", _wanted); PlayerPrefs.Save(); } }
        public void Look() => _next = 0; // the map is drawn anew
        public static Hud Create(Main g) { var h = g.gameObject.AddComponent<Hud>(); h._g = g; h._layer = g.Ui.Layer("hud", out _); h._layer.SetSiblingIndex(2); h._corner = Ui.Box("corner", h._layer); Ui.Place(h._corner, 0, 0, 800, 600); h._corner.gameObject.AddComponent<Canvas>(); h._corner.gameObject.AddComponent<GraphicRaycaster>(); h._right = Ui.Box("right", h._layer); h._right.anchorMin = h._right.anchorMax = h._right.pivot = Vector2.one; h._right.anchoredPosition = Vector2.zero; h._right.sizeDelta = new Vector2(800, 600); if (Fingers.Phone) h._right.localScale = Vector3.one * 1.25f; h._right.gameObject.AddComponent<Canvas>(); h._right.gameObject.AddComponent<GraphicRaycaster>(); h.Portrait();  return h; }

        // ---- map: MiniMap.df gives for every floor a scale and the space it covers
        readonly Dictionary<SceneObjectView, int> _pinKinds = new Dictionary<SceneObjectView, int>();
        public void Clear() { foreach (Sheet s in _sheets) if (s.Picture != null) Destroy(s.Picture); _sheets.Clear(); _pinKinds.Clear(); _now = -1; _level = -1; _lastCx = int.MinValue; _lastYaw = float.NaN; _lastOpen = -1; if (_map != null) _map.gameObject.SetActive(false); Weather(-1); }
        public void Enter(string world, string scene, string variant)
        {
            Clear(); _fog = false; _level = _g.State.Get($"floor/{world}/{variant}".ToLowerInvariant(), -1); _open = Wanted ? 1 : 0; if (_v == null) Build(); if (_v == null) return; int type = 0; foreach (CombatTables.Row r in _g.Party.Tables.All("Scene")) if (r.S("SCENE").Equals(world, StringComparison.OrdinalIgnoreCase) && r.S("SECTION").Equals(variant, StringComparison.OrdinalIgnoreCase)) type = r.I("TYPE"); _fog = type != 0 && type != 1; _v.Write("StaticScene", _g.State.Place, new Color(1, 0.96f, 0.82f)); if (type == 1) return;
            byte[] b = GameData.Read("scenedata.cpk", $"{world}\\{scene}\\MiniMap.df"); if (b == null || b.Length < 4) return; var q = new ByteReader(b); int n = q.I32(); if (n < 0 || n > 32 || b.Length < 4 + n * 28) { Debug.LogWarning($"minimap {world}/{scene}: {n} floors in {b.Length} bytes"); return; }
            for (int i = 0; i < n; i++)
            {
                var s = new Sheet { Scale = q.I32(), Max = q.V3(), Min = q.V3(), Key = $"fog/{world}/{variant}/{i}/".ToLowerInvariant() }; byte[] png = GameData.Read("scenedata.cpk", $"{world}\\{scene}\\MiniMap_{i}.png"); if (png == null || s.Scale <= 0) { _sheets.Add(s); continue; } var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; if (!t.LoadImage(png)) { Destroy(t); _sheets.Add(s); continue; } Solid(t);
                if (_fog) { s.Full = t.GetPixels32(); s.Shown = new Color32[s.Full.Length]; for (int k = 0; k < s.Full.Length; k++) { Color32 c = s.Full[k]; c.a = 0; s.Shown[k] = c; } var w = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; Destroy(t); t = w; s.Picture = t; Remember(s); t.SetPixels32(s.Shown); t.Apply(false); } else s.Picture = t; _sheets.Add(s);
            }
            _seen = new Vector2(-999, -999);
        }
        /// The original pictures carry no usable alpha: black is outside, everything else is ground.
        static void Solid(Texture2D t) { Color32[] c = t.GetPixels32(); foreach (Color32 x in c) if (x.a != 0) return; for (int i = 0; i < c.Length; i++) c[i].a = (byte)(c[i].r + c[i].g + c[i].b == 0 ? 0 : 255); t.SetPixels32(c); t.Apply(false); }
        public void Level(int i) { _level = i; _seen = new Vector2(-999, -999); }
        /// The leader's head with the rings of strength and rage, help and the way of walking.
        void Portrait() { _p = LayoutView.Open(_g.Ui, _right, "portrait"); if (_p == null) return; _p.On("ImgJumpHint", false); _p.On("StaticTimer", false); HeadHold hold = _p.Buttons.TryGetValue("BtnSystem", out Button head) ? head.gameObject.AddComponent<HeadHold>() : null; _p.Click("BtnSystem", () => { if (hold == null || !hold.Done) _g.PauseMenu(); }); _p.Click("BtnHelp", () => _g.Help(1)); _p.Click("BtnRun", _g.NextGait); if (Fingers.Phone) foreach (string n in new[] { "BtnRun", "BtnHelp" }) if (_p.Buttons.TryGetValue(n, out Button b)) b.GetComponent<UnityEngine.UI.Image>().raycastPadding = Vector4.one * -9; }
        static readonly string[] Heads = { "touxianganniu1", "touxianganniua1", "touxianganniuc1", "touxianganniud1" }, Hot = { "touxianganniu2", "touxianganniub2", "touxianganniuc2", "touxianganniud2" }, Down = { "touxianganniu3", "touxianganniub3", "touxianganniuc3", "touxianganniud3" }, Gaits = { "zou", "pao", "kuaipao" };
        static Sprite Own(string n) => Atlas.Get("zhujiemian0", n);
        void Face()
        {
            int who = _g.State.Leader; if (_p != null)
            {
                bool second = who < 3 && _g.State.Get("garb/" + who, 0) != 0; int k = who * 2 + (second ? 1 : 0); if (k != _face) { _face = k; Sprite S(string n) { Sprite q = second ? Own(n + "_2") : null; return q != null ? q : Own(n); } _p.Art("BtnSystem", S(Heads[who]), S(Hot[who]), S(Down[who])); }
                if (_gait != _g.Gait) { _gait = _g.Gait; string n = Gaits[_gait]; _p.Art("BtnRun", Own(n), Own(n + "2"), Own(n + "3")); }
                int hpRing = Mathf.Clamp((int)(10f * _g.Party.Hp(who) / _g.Party.MaxHp(who)), 0, 9); if (hpRing != _hpRing) { _hpRing = hpRing; _p.Image("ImgHpMask", Own("hp" + hpRing)); }
                int rageRing = Mathf.Clamp(_g.Party.Rage(who) / 10, 0, 9); if (rageRing != _rageRing) { _rageRing = rageRing; _p.Image("ImgRageMask", Own("mp" + rageRing)); }
            }
            if (_v != null && _skill != who) { _skill = who; string n = SignOf(who); _v.Art("BtnSkill", Own(n), Own(n + "_2"), Own(n)); }
        }
        static readonly int[] Skills = { 1, 2, 4, 3 }; static string SignOf(int who) => "dituanniuxiangzi" + Skills[Mathf.Clamp(who, 0, 3)];
        /// The picture for what this character can do in a maze, as a round button for fingers.
        public static Sprite SkillSign(int who) => Atlas.Coin("zhujiemian0", SignOf(who));
        void Build()
        {
            _v = LayoutView.Open(_g.Ui, _corner, "minimap"); if (_v == null) return; RectTransform frame = _v.At("ImgMinimap"); if (frame == null) return; Turn(); _sheet = Ui.Box("sheet", frame.parent); Ui.Place(_sheet, 0, MapTop, 178, 178); _sheet.SetAsFirstSibling(); _sheet.gameObject.AddComponent<RectMask2D>(); frame.SetParent(_sheet, false); Ui.Place(frame, 0, 0, 176, 176); RectTransform clip = Ui.Box("clip", frame); Ui.Place(clip, 2, 2, Side, Side); clip.SetAsFirstSibling(); /* the frame lies on top of it */ clip.gameObject.AddComponent<RectMask2D>(); UnityEngine.UI.Image dark = _g.Ui.Picture(clip, null, 0, 0, Side, Side); dark.color = Color.black; _map = Ui.Box("map", clip); _map.gameObject.AddComponent<RawImage>().raycastTarget = false; _icons = Ui.Box("icons", _map); Ui.Place(_icons, 0, 0, 10, 10); _pins.Clear();
            Sprite head = Atlas.File("minimapIcon\\actor.png"); Vector2 size = head != null ? Atlas.Size(head) : new Vector2(16, 16); _actor = _g.Ui.Picture(_map, head, 0, 0, size.x, size.y).rectTransform; _actor.pivot = new Vector2(0.5f, 0.5f); _v.Click("BtnMinimap", Toggle); _v.Click("BtnMarker", () => _g.Skills.Mark()); _v.Click("BtnSkill", () => _g.Skills.Use()); _v.On("dituanniudi1", false); /* Follow shows it in mazes; fingers have larger buttons */ if (Fingers.Phone && _v.Buttons.TryGetValue("BtnMinimap", out Button map)) map.GetComponent<UnityEngine.UI.Image>().raycastPadding = Vector4.one * -14;
        }
        /// The original has the bar under the map in the lower corner of its own window; here it hangs at the top as in OpenPAL4, and the map comes down from under it. The ornament is turned over, the compass and the letters are not.
        const float MapTop = 27;
        /// The inside of the frame, and as many dots of the map are in sight from side to side. The original makes one dot of the map one dot of the screen: 173 in a window of 800x600, the size all its pictures are made for, and 277 in its largest of 1280x960. On a screen of today that would be 415 and more, all tiny and with black around it. So the map grows with its frame, as every other picture does here.
        const float Side = 173; readonly List<(UnityEngine.UI.Image image, int x, int y)> _pins = new List<(UnityEngine.UI.Image, int, int)>(); Canvas _canvas; float Dots { get { if (_canvas == null) _canvas = _g.Ui.GetComponent<Canvas>(); return Mathf.Max(0.1f, _canvas.scaleFactor); } }
        /// Sign of a place near the edge of the map: whole inside, fainter over its own width, gone when it does not fit.
        static float Faint(float left, float top, int w, int h)
        {
            if (left < 0 || top < 0 || left + w > Side || top + h > Side) return 0; float x = left < w ? (w - left) / w : left + 2 * w > Side ? (left + 2 * w - Side) / w : 0, y = top < h ? (h - top) / h : top + 2 * h > Side ? (top + 2 * h - Side) / h : 0; return Mathf.Clamp01(1 - Mathf.Max(x, y));
        }
        RectTransform _sheet; float _open = 1; public float Opened => _open; void Turn()
        {
            void To(string n, float y) { RectTransform r = _v.At(n); if (r != null) r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y); } To("zhuoxia1", 0); To("StaticScene", 6); To("dituanniudi1", 0); To("BtnSkill", 0); To("BtnMarker", 2);
            void Over(string holder, Sprite s, float x, float y, float w, float h, Rect part)
            {
                RectTransform r = _v.At(holder); if (r == null || s == null) return; Rect q = s.rect; var cut = Sprite.Create(s.texture, new Rect(q.x + part.x * q.width, q.y + part.y * q.height, part.width * q.width, part.height * q.height), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect); UnityEngine.UI.Image i = _g.Ui.Picture(r, cut, x, y, w, h); i.name = "turned"; RectTransform t = i.rectTransform; t.pivot = new Vector2(0.5f, 0.5f); t.anchoredPosition = new Vector2(x + w / 2, -y - h / 2); t.localScale = new Vector3(1, -1, 1); t.SetAsFirstSibling();
            }
            foreach (string n in new[] { "zuoxia1", "dituanniudi1" }) { RectTransform r = _v.At(n); if (r != null) foreach (Transform t in r) if (t.name == "image") t.gameObject.SetActive(false); }
            Sprite plate = Atlas.Hanging(); RectTransform bar = _v.At("zuoxia1"); if (plate != null && bar != null) { UnityEngine.UI.Image i = _g.Ui.Picture(bar, plate, 0, 0, 229, 59); i.name = "turned"; i.transform.SetAsFirstSibling(); } else Over("zuoxia1", Own("dikuang"), 0, 0, 229, 50, new Rect(0, 0, 1, 50 / 59f)); Over("dituanniudi1", Own("zuoxiaxinanniu"), 0, 0, 114, 40, new Rect(0, 0, 1, 1));
        }
        internal void Toggle() { Wanted = !Wanted; _g.Sound.Effect("WA22", 1); }
        /// Puts map and head up again with other pictures.
        public void Redress() { if (_v != null) { Destroy(_v.gameObject); Build(); _now = -1; if (_v != null) { _v.Write("StaticScene", _g.State.Place, new Color(1, 0.96f, 0.82f)); if (_map != null) _map.gameObject.SetActive(false); } } if (_p != null) { Destroy(_p.gameObject); Portrait(); } _face = _gait = _skill = _hpRing = _rageRing = -1; _lastCx = int.MinValue; _lastYaw = float.NaN; _lastOpen = -1; _next = 0; _seconds = ""; }
        int Floor(Vec3 p) { if (_level >= 0 && _level < _sheets.Count) return _level; int best = -1; float near = float.MaxValue; for (int i = 0; i < _sheets.Count; i++) { Sheet s = _sheets[i]; if (s.Picture == null) continue; float lo = Mathf.Min(s.Min.Y, s.Max.Y), hi = Mathf.Max(s.Min.Y, s.Max.Y), d = p.Y < lo ? lo - p.Y : p.Y > hi ? p.Y - hi : 0; if (d < near) { near = d; best = i; } } return best; }
        static Vector2 Grid(Sheet s, Vec3 p) => new Vector2((p.X - s.Min.X) / s.Scale, (p.Z - s.Min.Z) / s.Scale);
        /// How much of the map lies on walkable ground: 1 when scale and origin are read correctly.
        public float Fit(SceneView v) { int all = 0, on = 0; if (_sheets.Count == 0 || _sheets[0].Picture == null) return -1; Sheet s = _sheets[0]; Color32[] c = s.Full ?? s.Picture.GetPixels32(); int w = s.Picture.width, h = s.Picture.height; foreach (SceneNpcView n in v.Npcs) { if (!n.Visible) continue; Vector2 g = Grid(s, Space.Back(n.Position)); int x = (int)g.x, y = (int)g.y; if (x < 0 || y < 0 || x >= w || y >= h) { all++; continue; } all++; if (c[(h - 1 - y) * w + x].a > 20) on++; } return all == 0 ? -1 : (float)on / all; }

        // ---- the explored part is kept in the save, eight pixels to a cell
        internal const int Cell = 8; void Remember(Sheet s) { int w = s.Picture.width, h = s.Picture.height; for (int y = 0; y * Cell < h; y++) for (int k = 0; k * 32 * Cell < w; k++) { int bits = _g.State.Get(s.Key + y + "/" + k, 0); for (int i = 0; bits != 0 && i < 32; i++) if ((bits >> i & 1) != 0) Uncover(s, new Vector2((k * 32 + i + 0.5f) * Cell, (y + 0.5f) * Cell)); } }
        static void Uncover(Sheet s, Vector2 at)
        {
            int w = s.Picture.width, h = s.Picture.height, x0 = Mathf.Max(0, (int)at.x - 30), x1 = Mathf.Min(w - 1, (int)at.x + 30), y0 = Mathf.Max(0, (int)at.y - 30), y1 = Mathf.Min(h - 1, (int)at.y + 30); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float d = new Vector2(x - at.x, y - at.y).magnitude; if (d > 30) continue; int i = (h - 1 - y) * w + x; byte a = (byte)(s.Full[i].a * (d <= 20 ? 1 : (30 - d) / 10)); if (a > s.Shown[i].a) s.Shown[i].a = a; }
        }
        /* treasure and ore are only shown to whoever looks for them with a skill */ static readonly string[] Pins = { null, "Ore.png", "Grocer.PNG", "Entry.PNG", "Treasure.png", "Drugstore.PNG", "Forger.PNG", "Inn.PNG", "Remind.png", "Restaurant.png", "SaveSpot.png" };
        static int Pin(XmlNode n) { foreach (var a in n.Attributes) if (a.Key.EndsWith("object-marker", StringComparison.OrdinalIgnoreCase)) { int v = (int)n.Float(a.Key); if (v != 0) return v; } foreach (XmlNode c in n.Children) { int v = Pin(c); if (v != 0) return v; } return 0; }
        /// For tests: the place on the small map and where the tip of the arrow points, both with y downwards.
        public Vector2 MapAt; /* and how many icons lie on it */ public int Icons => _pins.FindAll(i => i.image != null && i.image.gameObject.activeSelf).Count; public Vector2 Points { get { Vector3 v = _actor.localRotation * Vector3.down; return new Vector2(v.x, -v.y); } }
        Vector4 _inset; void LateUpdate() { Vector4 i = Ui.Inset; if (i != _inset) { _inset = i; _corner.anchoredPosition = new Vector2(i.x, -i.w); _right.anchoredPosition = new Vector2(-i.z, -i.w); } Follow(); Film(); }
        void Follow()
        {
            _g.Ui.PlaceAside = _g.Windows.Count > 0 || _g.Battle != null; bool free = _g.InGame && !_g.Loading && _g.Battle == null && _g.Windows.Count == 0 && _g.Scene != null && _g.Player != null && !_g.Locked && !_g.Scripts.Busy && _g.Movie.Finished; bool here = free && Mapped; /* rooms have no map, and then nothing is in the corner */ if (_corner.gameObject.activeSelf != here) _corner.gameObject.SetActive(here); bool right = free || _seconds.Length > 0 && _g.Battle == null; if (_right.gameObject.activeSelf != right) _right.gameObject.SetActive(right); if (_p != null && _p.gameObject.activeSelf != free) _p.gameObject.SetActive(free); if (free) Face(); if (_v != null && _v.gameObject.activeSelf != here) _v.gameObject.SetActive(here); Count(); Sky(); if (!here || _map == null) return; _v.On("dituanniudi1", _g.Skills.Allowed && !Fingers.Phone); /* the skill of the leader and the signs, where they can be used */ if (_g.Input.Map) Toggle();
            Vec3 p = Space.Back(_g.Player.transform.position); int n = Floor(p); bool on = n >= 0 && _sheets[n].Picture != null; _open = !on ? 0 : Mathf.MoveTowards(_open, Wanted ? 1 : 0, Time.unscaledDeltaTime / 0.25f); on &= _open > 0; _v.On("ImgMinimap", on);
            if (_open != _lastOpen) { _lastOpen = _open; float down = 1 - (1 - _open) * (1 - _open); RectTransform sheet = _v.At("ImgMinimap"); if (sheet != null) sheet.anchoredPosition = new Vector2(0, (1 - down) * 176); }
            /* closed: the picture is put up again when it opens. Without that a map that was closed on entering a place came down without one, all white */ if (!on) { _now = -1; return; } Sheet s = _sheets[n]; Vector2 at = Grid(s, p); bool floorChanged = n != _now; if (floorChanged) { _now = n; _map.gameObject.SetActive(true); _map.GetComponent<RawImage>().texture = s.Picture; _next = 0; _seen = new Vector2(-999, -999); _lastCx = int.MinValue; }
            /* counted in dots of the screen: it glides over them instead of going on by whole dots of the map */ float dots = Dots; int side = Mathf.RoundToInt(Side * dots), cx = (int)(at.x * dots), cy = (int)(at.y * dots); float left = (cx - side / 2) / dots, top = (cy - side / 2) / dots; MapAt = at;
            if (floorChanged || cx != _lastCx || cy != _lastCy || !Mathf.Approximately(dots, _lastDots))
            {
                _lastCx = cx; _lastCy = cy; _lastDots = dots; Vector2 corner = new Vector2(2, MapTop + 2) * dots, whole = new Vector2(Mathf.Round(corner.x), Mathf.Round(corner.y)) - corner; /* on whole dots of the screen */ Ui.Place(_map, whole.x / dots - left, whole.y / dots - top, s.Picture.width, s.Picture.height); _actor.anchoredPosition = new Vector2(cx, -cy) / dots;
                foreach (var i in _pins) if (i.image != null && i.image.gameObject.activeSelf) { Vector2 z = i.image.rectTransform.sizeDelta; float a = Faint(i.x - left, i.y - top, (int)z.x, (int)z.y); if (Mathf.Abs(i.image.color.a - a) > 0.005f) i.image.color = new Color(1, 1, 1, a); }
            }
            Vector3 f = _g.Player.transform.forward; float yaw = Mathf.Atan2(f.x, -f.z) * Mathf.Rad2Deg + 180;
            if (float.IsNaN(_lastYaw) || Mathf.Abs(Mathf.DeltaAngle(_lastYaw, yaw)) > 0.25f) { _lastYaw = yaw; _actor.localRotation = Quaternion.Euler(0, 0, yaw); } /* the picture of the arrow points down */
            if (_fog && (at - _seen).sqrMagnitude > 16) { _seen = at; Uncover(s, at); s.Picture.SetPixels32(s.Shown); s.Picture.Apply(false); int x = (int)at.x / Cell, y = (int)at.y / Cell; if (x >= 0 && y >= 0) { string k = s.Key + y + "/" + x / 32; int bits = _g.State.Get(k, 0) | 1 << x % 32; _g.State.Set(k, bits); } }
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.7f; int used = 0; Pinned = 0;
            foreach (SceneObjectView o in _g.Scene.Objects)
            {
                if (!o.Visible || o.Uses == 0) continue; if (!_pinKinds.TryGetValue(o, out int pin)) _pinKinds[o] = pin = Pin(o.Data.Config);
                if (pin < 1 || pin >= Pins.Length) continue; bool sought = pin == 1 || pin == 4; if (sought && (!o.Research || !_g.Skills.Seeks(pin == 1 ? 3 : 1))) continue;
                Vec3 q = Space.Back(o.Position); if (_sheets.Count > 1 && Floor(q) != n) continue; Vector2 g = Grid(s, q); if (sought) Pinned++;
                Sprite icon = Atlas.File("minimapIcon\\" + Pins[pin]); if (icon == null) continue; Vector2 z = Atlas.Size(icon); int w = (int)z.x, h = (int)z.y, x = (int)g.x - w / 2, y = (int)g.y - h / 2; float a = Faint(x - left, y - top, w, h);
                if (used < _pins.Count && _pins[used].image != null)
                {
                    var old = _pins[used]; UnityEngine.UI.Image img = old.image; if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
                    if (img.sprite != icon) img.sprite = icon; if (old.x != x || old.y != y || img.rectTransform.sizeDelta.x != w || img.rectTransform.sizeDelta.y != h) Ui.Place(img.rectTransform, x, y, w, h);
                    if (Mathf.Abs(img.color.a - a) > 0.005f) img.color = new Color(1, 1, 1, a); _pins[used] = (img, x, y);
                }
                else { UnityEngine.UI.Image made = _g.Ui.Picture(_icons, icon, x, y, w, h); made.color = new Color(1, 1, 1, a); if (used < _pins.Count) _pins[used] = (made, x, y); else _pins.Add((made, x, y)); }
                used++;
            }
            for (int i = used; i < _pins.Count; i++) if (_pins[i].image != null && _pins[i].image.gameObject.activeSelf) _pins[i].image.gameObject.SetActive(false);
        }

        // ---- a clock that starts a script when it runs out
        float _left; string _then = ""; bool _runs; public int ClockLeft => _then.Length > 0 ? Mathf.CeilToInt(_left) : 0;
        public void StartClock(int seconds, string script) { _left = seconds; _then = script; _runs = true; } public void PauseClock(bool on) => _runs = !on; public void StopClock() { _then = ""; _runs = false; }
        void Count() { if (_then.Length == 0) { if (_seconds.Length > 0) { _seconds = ""; _p?.On("StaticTimer", false); } return; } if (_runs && !_g.Loading && _g.Battle == null) _left -= Time.deltaTime; int n = Mathf.Max(0, Mathf.CeilToInt(_left)); /* the original counts plain seconds, in its yellow digits beside the head */ string t = n.ToString(); if (_seconds != t) { _seconds = t; _p?.On("StaticTimer", true); _p?.Write("StaticTimer", t); } if (_left > 0 || _g.Scripts.Busy) return; string f = _then; StopClock(); if (_g.Scene != null && !_g.Scripts.Push(_g.Scene.World, f)) Debug.LogWarning($"clock script {f} not found"); }

        // ---- a line of text at a place given as shares of the screen
        public void Hint(string text, float x, float y, float seconds) => _g.Ui.Toast(text, seconds, x, y);

        /// A number that rises from someone's head.
        public void Number(string text, Actor who, Color c) { if (who != null) StartCoroutine(Rise(text, who.transform.position + Vector3.up * who.Height, c)); }
        public string Rose { get; private set; }
        IEnumerator Rise(string text, Vector3 at, Color c)
        {
            /* the digits of the game, as in a battle */ RectTransform r = Atlas.Digits(_g.Ui, _layer, text.StartsWith("+") ? "HpInc" : "RoleHpDec", text); if (r.childCount == 0) { Text t = _g.Ui.Label(r, 0, 0, 160, 30, 22, TextAnchor.MiddleCenter); t.color = c; t.text = text; r.sizeDelta = new Vector2(160, 30); } var g = r.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0); Camera cam = _g.Rig.Camera; Rose = text;
            for (float k = 0; k < 1.2f && r != null; k += Time.deltaTime) { Vector3 v = cam.WorldToViewportPoint(at + Vector3.up * k * 25); g.alpha = v.z > 0 ? Mathf.Clamp01((1.2f - k) * 2.5f) : 0; r.anchoredPosition = Vector2.Scale(v, _layer.rect.size); yield return null; } if (r != null) Destroy(r.gameObject);
        }

        // ---- poems: twenty-eight characters appear one after the other, then the page fades
        public IEnumerator Poem(int which, Action done)
        {
            if (_g.Story.Skipping) { done(); yield break; }
            RectTransform layer = _g.Ui.Layer("poem", out RectTransform s); LayoutView v = LayoutView.Open(_g.Ui, s, "PoetryWindow" + which); if (v != null)
            {
                var l = new List<CanvasGroup>(); for (int i = 1; i <= 28; i++) { RectTransform r = v.At($"No{i:00}"); if (r == null) continue; var c = r.gameObject.AddComponent<CanvasGroup>(); c.alpha = 0; l.Add(c); } var a = new float[l.Count]; int next = 1;
                while (l.Count > 0 && a[l.Count - 1] < 1 && !_g.Story.Skipping)
                {
                    for (int i = 0; i < next && i < l.Count; i++) { a[i] = Mathf.Min(1, a[i] + Time.deltaTime); l[i].alpha = a[i]; }
                    if (next < l.Count && a[next - 1] >= (next % 7 == 0 ? 1 : 0.618f)) { if (next % 7 == 0) for (float t = 0; t < 1.5f && !_g.Story.Skipping; t += Time.deltaTime) yield return null; next++; }
                    yield return null;
                }
                for (float t = 0; t < 2f && !_g.Story.Skipping; t += Time.deltaTime) yield return null;
                var all = v.gameObject.AddComponent<CanvasGroup>();
                for (float k = 1; k > 0 && !_g.Story.Skipping; k -= Time.deltaTime * 0.3f) { all.alpha = k; yield return null; }
            }
            Destroy(layer.gameObject); done();
        }

        // ---- weather hangs around the place the camera looks at
        internal static readonly string[] Skies = { "w_rain_S", "w_rain_L", "w_snow_S", "w_fog_S", "w_fog_M", "w_fog_L", "w_sandStorm", "w_snowStorm", "w_flower_rain", "w_fog_l3" }; EffectView _sky; int _skyNow = -1; /* what a story or a cheat has asked for, and what is seen: that, or the weather that has come by itself */ public int SkyNow => _skyNow; public int SkySeen => _skyNow >= 0 || _g.Weather == null || _g.Weather.Power < 0.3f ? _skyNow : Array.IndexOf(Skies, _g.Weather.Shown); /* rain, snow and sand: birds and butterflies hide */ public bool Storm => _skyNow >= 0 && _skyNow <= 2 || _skyNow == 6 || _skyNow == 7 || _g.Weather != null && _g.Weather.Rough;
        public void Weather(int i) { if (_sky != null) Destroy(_sky.gameObject); _sky = null; _skyNow = -1; if (i < 0 || i >= Skies.Length || _g.Scene == null) return; _sky = EffectView.Create(Skies[i], _g.Scene.transform, _g.Rig.Looked, Quaternion.identity, 1)?.Matte(); _skyNow = i; Sky(); }
        void Sky() { if (_sky == null) return; Transform c = _g.Rig.transform; Vector3 f = c.forward; f.y = 0; _sky.transform.position = _g.Rig.Looked; if (f.sqrMagnitude > 0.01f) _sky.transform.rotation = Quaternion.LookRotation(f); }

        // ---- looks of flashbacks and dreams: a second, smaller picture of the scene is changed and laid over it
        RawImage _over; RenderTexture _small, _trail; Material _paint, _blend; int _look = -1; public int LookNow => _look;
        public void Look(int kind)
        {
            _look = kind == 11 || kind == 1 || kind == 9 || kind == 5 ? kind : -1; if (_look < 0) { if (_over != null) _over.gameObject.SetActive(false); if (kind >= 0) Debug.Log("[look] unknown " + kind); return; } if (_paint == null) { var sh = Resources.Load<Shader>("Shaders/Pal4Screen"); if (sh == null) { _look = -1; return; } _paint = new Material(sh); _blend = new Material(sh); }
            if (_over == null) { RectTransform r = Ui.Box("look", _layer.parent); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.SetSiblingIndex(0); _over = r.gameObject.AddComponent<RawImage>(); _over.raycastTarget = false; } _over.gameObject.SetActive(true); int h = Mathf.Clamp(Screen.height, 360, 720), w = Mathf.RoundToInt(h * _g.Rig.Camera.aspect); if (_look == 9) { w /= 2; h /= 2; } if (_small != null) _small.Release(); if (_trail != null) _trail.Release(); _small = new RenderTexture(w, h, 24) { wrapMode = TextureWrapMode.Clamp }; _trail = new RenderTexture(w, h, 0); _paint.SetFloat("_Mode", _look == 11 ? 1 : _look == 1 ? 2 : _look == 9 ? 3 : 0); _paint.SetFloat("_Alpha", _look == 5 ? 0.6f : 1); _blend.SetFloat("_Mode", 0); _over.material = _paint; _over.texture = _look == 5 ? _trail : _small; _first = true;
        }
        bool _first;
        /// Runs after the camera has moved; the picture drawn here is shown in the same frame.
        void Film()
        {
            if (_look < 0 || _over == null) return; if (_g.Loading || _g.Battle != null || !_g.Movie.Finished) { _over.enabled = false; return; } Camera c = _g.Rig.Camera; /* the window has another shape now */ if (Mathf.Abs((float)_small.width / _small.height - c.aspect) > 0.03f) Look(_look); RenderTexture old = c.targetTexture; int mask = c.cullingMask; c.cullingMask = mask & ~(1 << 5); c.targetTexture = _small; c.Render(); c.targetTexture = old; c.cullingMask = mask; if (_look == 5) { _blend.SetFloat("_Alpha", _first ? 1 : 0.12f); RenderTexture was = RenderTexture.active; Graphics.Blit(_small, _trail, _blend); RenderTexture.active = was; } _first = false; _over.enabled = true;
        }
    }
}
