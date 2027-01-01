// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    /// Leaping over gaps: only inside marked areas. The key is held to gather strength and released to leap.
    public sealed class Leap
    {
        const float Gravity = 588, Deep = 600, Fill = 0.4f; readonly Main _g; public Leap(Main g) { _g = g; }
        float _power, _range, _high, _top; bool _charging, _landing, _lost, _walls, _suppress; Vector3 _from, _v; Actor _mark; LayoutView _bar; RectTransform _layer; Picture _dark, _arrow; readonly Sprite[] _hints = new Sprite[3]; public Vector3 Highest { get; private set; } public Vector3 Start => _from; /* the arrow where the leap will end, for the tests */ public Actor Mark => _mark;
        public bool Flying { get; private set; } public bool Charging => _charging; public bool Inside { get; private set; } /* a script allows it everywhere in this place, not only in the marked areas */ public bool Always;
        /// Weak, middle and strong leaps: how far and how high.
        static void Strength(float p, out float range, out float high) { if (p > 0.8f && p < 1) { range = 240; high = 20; } else if (p > 0.5f && p < 0.8f) { range = 160; high = 15; } else { range = 100; high = 15; } }
        public void Clear() { _charging = Flying = _landing = _lost = Inside = Always = false; _power = 0; if (_mark != null) UnityEngine.Object.Destroy(_mark.gameObject); _mark = null; Show(false); }
        void Show(bool bar)
        {
            if (_layer == null) { if (!bar && !Inside) return; _layer = _g.Ui.Layer("leap", out RectTransform s); _layer.SetSiblingIndex(1); _bar = LayoutView.Open(_g.Ui, s, "JumpHintWindow"); RectTransform d = _bar?.At("ImgProgess"); if (d != null) { _dark = d.GetComponent<Picture>(); if (_dark != null) { _dark.type = Picture.Type.Filled; _dark.fillMethod = Picture.FillMethod.Horizontal; _dark.fillOrigin = (int)Picture.OriginHorizontal.Right; } } for (int i = 0; i < 3; i++) _hints[i] = Atlas.Get("gy0", "tiaoyuetishi" + (i + 1)); bool own = _hints[0] == null; _arrow = _g.Ui.Picture(_layer, own ? Marker() : _hints[0], 0, 0, own ? 26 : 56, own ? 22 : 42); _arrow.rectTransform.anchorMin = _arrow.rectTransform.anchorMax = Vector2.zero; _arrow.rectTransform.pivot = new Vector2(0.5f, 0); if (own) _arrow.color = new Color(1, 0.85f, 0.2f); }
            if (_bar != null) _bar.gameObject.SetActive(bar); if (_dark != null) _dark.fillAmount = 1 - _power;
        }
        static Sprite _marker; static Sprite Marker() { if (_marker != null) return _marker; const int w = 32, h = 28; var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(y * 0.56f - Mathf.Abs(x - 15.5f) + 0.5f) * (y < h - 1 ? 1 : 0))); t.Apply(); return _marker = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0)); }
        void Arrow(bool on)
        {
            if (_arrow == null) { if (!on) return; Show(false); } if (_arrow == null) return; Actor p = _g.Player; Camera c = _g.Rig.Camera; Vector3 at = on && p != null ? c.WorldToViewportPoint(p.transform.position + Vector3.up * (p.Height + 14 + Mathf.Sin(Time.time * 5) * 4)) : Vector3.zero; on &= at.z > 0; if (_arrow.gameObject.activeSelf != on) _arrow.gameObject.SetActive(on); if (on && _hints[0] != null) { Sprite s = _hints[(int)(Time.time * 6) % 3]; if (s != null) _arrow.sprite = s; } if (on) _arrow.rectTransform.anchoredPosition = Vector2.Scale(at, _layer.rect.size);
        }
        /// Called when the controls are taken away.
        public void Rest() { if (_charging || Inside || _arrow != null && _arrow.gameObject.activeSelf) { _charging = Inside = false; _power = 0; if (_mark != null) _mark.Visible = false; Show(false); Arrow(false); } }
        /// True while the leader must not walk.
        public bool Tick(Actor p, Controls c, float radius, bool other)
        {
            float dt = Time.deltaTime; if (Flying) { Arrow(false); Fly(p, dt, radius); return true; } if (_landing) { if (p.Playing) return true; _landing = false; }
            bool marked = false; foreach (SceneEventView e in _g.Scene.Events) if (e.Active && e.Data.Type == 2 && e.Shape.Holds(p.transform.position, radius)) { marked = true; break; } Inside = marked || Always;
            if (!c.Hold) _suppress = false; if (!Inside || other) { if (c.Hold) _suppress = true; Rest(); return false; } Arrow(marked && !_charging);
            if (c.Hold && !_suppress)
            {
                if (!_charging) { _charging = true; _power = 0; p.CancelMove(); p.Play(p.Idle); } else { _power += dt * Fill; if (_power > 1) _power = 0; } Strength(_power, out _range, out _high); Show(true); Aim(p); return true;
            }
            if (!_charging) return false; _charging = false; Show(false); if (_mark != null) _mark.Visible = false; Go(p); return true;
        }
        Vector3 Ahead(Actor p) { Vector3 f = p.transform.forward; f.y = 0; return p.transform.position + f.normalized * _range; }
        void Aim(Actor p)
        {
            Vector3 t = Ahead(p); bool on = _g.Scene.Footing(t, 100, 100, out float y); if (_mark == null && GameData.Has("palobject.cpk", "JDumy\\JDumy.dff")) _mark = Actor.Create("@JDumy", _g.Scene.transform, "leap mark"); if (_mark == null) return; _mark.Visible = on; if (on) _mark.transform.position = new Vector3(t.x, y, t.z);
        }
        void Go(Actor p)
        {
            Strength(_power, out _range, out _high); _power = 0; _from = p.transform.position; Vector3 to = Ahead(p); float half = 2 * Mathf.Sqrt(2 * _high / Gravity); Vector3 way = (to - _from) / (2 * half); _v = new Vector3(way.x, half * Gravity, way.z);
            _walls = !_g.Scene.Footing(to, 100, 100, out float y) || y - _from.y > _high; _top = _from.y; Highest = _from; Flying = true; _lost = false; p.CancelMove(); p.Once("C06_1"); _g.Sound.Effect("WF027", 1); Debug.Log($"[leap] {_range} from {_from}");
        }
        void Fly(Actor p, float dt, float radius)
        {
            if (_lost) return; int parts = Mathf.Max(1, Mathf.CeilToInt(dt / 0.02f)); dt /= parts;
            for (int i = 0; i < parts && Flying && !_lost; i++)
            {
                Vector3 was = p.transform.position, n = was + _v * dt; _v.y -= Gravity * dt; Vector3 flat = n - _from; flat.y = 0; if (flat.magnitude > _range) _walls = true;
                Vector3 mid = n + Vector3.up * (radius * 1.8f); if (_walls && !_g.Scene.Open(n, radius)) mid = _g.Scene.Wall.PushOut(mid, radius); foreach (SceneEventView e in _g.Scene.Events) if (e.Active && e.Data.Type == 0) mid = e.Shape.PushOut(mid, radius); n.x = mid.x; n.z = mid.z;
                if (n.y > _top) { _top = n.y; Highest = n; } if (_v.y < 0 && _g.Scene.Footing(n, Mathf.Max(0.5f, was.y - n.y), 0.01f, out float y)) { n.y = y; p.transform.position = n; Flying = false; _landing = p.Play("C06_2", 1); Debug.Log($"[leap] landed at {n}, highest {_top - _from.y:0}"); return; }
                p.transform.position = n; if (_top - n.y > Deep) Fall(p);
            }
        }
        void Fall(Actor p) { _lost = true; Debug.Log("[leap] fell"); if (EffectView.Document("danger") != null) EffectView.Create("danger", p.transform, p.transform.position, p.transform.rotation, 1, 1); if (!_g.Scripts.Push(_g.Scene.World, "danger")) Back(); }
        /// Back to where the leap began.
        public void Back() { if (!Flying) return; Flying = _lost = _landing = false; Actor p = _g.Player; p.Stop(); _g.PlaceLeader(_from); }
    }

    /// What traps do to the leader outside of battle: loss of strength every two seconds, and heavy legs.
    public sealed class Ailments
    {
        readonly Main _g; public Ailments(Main g) { _g = g; } float _poison, _next, _slow; EffectView _shown; public bool Slow => _slow > 0; public bool Poisoned => _poison > 0;
        public void Clear() { _poison = _slow = _burn = 0; Effect(null); } /* another leader took over */ public void Moved() => Effect(_poison > 0 ? "H_212" : _slow > 0 ? "H_189" : null);
        void Effect(string n, int loops = 0) { if (_shown != null) UnityEngine.Object.Destroy(_shown.gameObject); _shown = null; Actor p = _g.Player; if (n != null && p != null && EffectView.Document(n) != null) _shown = EffectView.Create(n, p.transform, p.transform.position, p.transform.rotation, 1, loops); }
        public void Hurt(float percent) { int p = _g.State.Leader, n = Mathf.Max(1, (int)(_g.Party.MaxHp(p) * percent / 100)), was = _g.Party.Hp(p); _g.Party.SetHp(p, Mathf.Max(1, was - n)); _g.Hud.Number("-" + (was - _g.Party.Hp(p)), _g.Player, new Color(1, 0.35f, 0.25f)); }
        public void Poison() { if (_poison > 0) return; _poison = 30; _next = 2; Hurt(7); Effect("H_212"); } public void Cure() { _poison = 0; Effect(null); }
        /// A burn: strength is lost at once and then every so often.
        public void Burn(float seconds, float every, float percent) { if (_burn > 0) return; _burn = seconds; _again = _every = Mathf.Max(0.25f, every); _loss = percent; Hurt(percent); } float _burn, _again, _every, _loss; public void Drag(float seconds) { if (_slow > 0) return; _slow = Mathf.Max(0.1f, seconds); Effect("H_189"); }
        public void Weaken() { Hurt(25); Effect("H_188", 1); } public void Burden() { if (_slow > 0) return; _slow = 20; Effect("H_189"); }
        public void Tick(float dt) { if (_burn > 0) { _burn -= dt; if ((_again -= dt) <= 0) { _again += _every; if (_burn > 0) Hurt(_loss); } } if (_poison > 0) { _poison -= dt; _next -= dt; if (_next <= 0) { _next += 2; if (_poison > 0) Hurt(7); } if (_poison <= 0) Effect(null); } if (_slow > 0 && (_slow -= dt) <= 0) Effect(null); }
    }

    /// What the leader can do in the mazes for some rage: a snare, a nose for treasure, a scent that confuses, an eye for ore. And signposts.
    public sealed class FieldSkills
    {
        sealed class Thing { public int Kind; public Vector3 At; public float Left, Fade; public Actor Body; public EffectView Glow; }
        static readonly int[] Cost = { 15, 5, 20, 5 }; const float Lasts = 10, Held = 5; public const int Posts = 10; readonly Main _g; readonly List<Thing> _on = new List<Thing>(), _posts = new List<Thing>(); public FieldSkills(Main g) { _g = g; }
        public int Signposts => _posts.Count; public int Running => _on.Count; public bool Seeks(int kind) => _on.Exists(t => t.Kind == kind && t.Fade <= 0);
        static void Drop(Thing t) { if (t.Body != null) UnityEngine.Object.Destroy(t.Body.gameObject); if (t.Glow != null) UnityEngine.Object.Destroy(t.Glow.gameObject); t.Body = null; t.Glow = null; }
        public void Clear() { foreach (Thing t in _on) Drop(t); foreach (Thing t in _posts) Drop(t); _on.Clear(); _posts.Clear(); }
        /// A script takes the things out of its scene and may bring the signposts back.
        public void Hide() { foreach (Thing t in _on) Drop(t); _on.Clear(); foreach (Thing t in _posts) { if (t.Body != null) t.Body.Visible = false; if (t.Glow != null) UnityEngine.Object.Destroy(t.Glow.gameObject); t.Glow = null; } }
        public void Show() { foreach (Thing t in _posts) if (t.Body != null && !t.Body.Visible) { t.Body.Visible = true; t.Glow = Glow("Signpost", t.At); } }
        EffectView Glow(string n, Vector3 at) => EffectView.Document(n) == null ? null : EffectView.Create(n, _g.Scene.transform, at, Quaternion.identity, 1);
        Actor Body(string model) { Actor p = _g.Player; if (!GameData.Has("palobject.cpk", $"{model}\\{model}.dff")) { Debug.LogWarning("model missing: " + model); return null; } Actor a = Actor.Create("@" + model, _g.Scene.transform, model); a.Place(p.transform.position, p.Yaw); return a; }
        /// The scripts allow it, and this is a maze: in towns and rooms nobody does such things.
        public bool Allowed => _g.Scene != null && _g.Player != null && _g.Granted(26) && _g.Hud.Maze;
        /// Whether the leader has the strength for it.
        public bool Ready => _g.Party != null && _g.Party.Rage(_g.State.Leader) >= Cost[_g.State.Leader];
        public bool Use()
        {
            int who = _g.State.Leader; if (!Allowed) return false; int rage = _g.Party.Rage(who); if (rage < Cost[who]) { _g.Hud.Hint(_g.Text("GameString", 108) ?? "“气”不足", 0.5f, 0.15f, 2); return false; } _g.Party.SetRage(who, rage - Cost[who]);
            var t = new Thing { Kind = who, At = _g.Player.transform.position, Left = Lasts }; if (who == 0) { t.Body = Body("OM05"); t.Body?.Once("OM05"); } else if (who == 2) t.Glow = Glow("Enthrall", t.At); _on.Add(t); _g.Sound.Effect("WF03" + (2 + who), 1); _g.Hud.Look(); return true;
        }
        public bool Mark()
        {
            if (!Allowed) return false; if (_posts.Count >= Posts) { Drop(_posts[0]); _posts.RemoveAt(0); } var t = new Thing { Kind = 4, At = _g.Player.transform.position, Body = Body("M001") }; t.Glow = Glow("M_001", t.At); _posts.Add(t); return true;
        }
        public void Tick(float dt)
        {
            if (_on.Count == 0 || _g.Scene == null) return;
            for (int i = _on.Count - 1; i >= 0; i--)
            {
                Thing t = _on[i]; if (t.Fade > 0) { t.Fade -= dt; if (t.Body != null) t.Body.transform.localScale = Vector3.one * Mathf.Clamp01(t.Fade); if (t.Fade <= 0) { Drop(t); _on.RemoveAt(i); } continue; }
                if (t.Kind == 0 || t.Kind == 2) foreach (SceneMonsterView m in _g.Scene.Monsters)
                {
                    if (!m.Visible || m.Actor == null) continue; float d = Vector3.Distance(m.Actor.transform.position, t.At); if (t.Kind == 2) { if (d <= 150) m.Dazed = Lasts; continue; } if (d > 40) continue;
                    t.Left = 0; _g.Scene.Wild.Hold(m, Held); Debug.Log("[snare] holds " + m.Data.Name); break;
                }
                t.Left -= dt; if (t.Left <= 0) { if (t.Glow != null) UnityEngine.Object.Destroy(t.Glow.gameObject); t.Glow = null; if (t.Body == null) _on.RemoveAt(i); else t.Fade = 1; _g.Hud.Look(); }
            }
        }
    }

    /// The two small games of skill that decide about an ailment: hammer a key, or stop a pointer in the middle.
    public sealed class SkillWindow : GameWindow
    {
        public int Mode = 1; LayoutView _v; Picture _bar; RectTransform _pointer; float _t, _seen, _done; public float Place => 14 + 255 * _t; public bool? Won { get; private set; } protected override float Dim => 0; public override bool Quiet => true;
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, Mode == 1 ? "ClickGameWindow" : "RepeatGameWindow"); if (_v == null) { End(true); return; }
            if (Mode == 1) { _v.Image("ImgBar", Atlas.Get("youshang0", "nenliangtiao")); RectTransform r = _v.At("ImgBar"); _bar = r == null ? null : r.GetComponentInChildren<Picture>(); if (_bar != null) { _bar.type = Picture.Type.Filled; _bar.fillMethod = Picture.FillMethod.Horizontal; _bar.fillOrigin = (int)Picture.OriginHorizontal.Left; _bar.fillAmount = 0; } G.Ailments.Poison(); G.Sound.Effect("WA30", 1); }
            else { _pointer = _v.At("ImgPointer"); Move(); }
            G.Hud.Hint(G.Device == 3 ? Mode == 1 ? "快速连续点按屏幕，化解毒性" : "指针走到正中时点按屏幕" : G.Named(Mode == 1 ? "快速连按【确认】或连续点按屏幕，化解毒性" : "指针走到正中时按【确认】或点按屏幕"), 0.5f, 0.66f, Mode == 1 ? 4 : 1.5f);
        }
        void Move() { if (_pointer != null) _pointer.anchoredPosition = new Vector2(Place, _pointer.anchoredPosition.y); }
        public override void Tick(Controls c)
        {
            bool hit = c.Confirm || c.Click; _t += Time.deltaTime * (Mode == 1 ? 1 : 2 / 3f); if (Mode == 1) { if (hit) _done += 1 / 36f; if (_bar != null) _bar.fillAmount = _done; if (_done > 0.9999f) End(true); else if (_t >= 30) End(false); return; }
            _t = Mathf.Min(1, _t); if (hit) { _t = _seen; End(Place >= 133 && Place <= 153); return; } _seen = _t; Move(); if (_t >= 1) End(false); // what counts is the place that was seen when the key went down
        }
        void End(bool won)
        {
            if (Won.HasValue) return; Won = won; if (Mode == 1) { G.Ailments.Cure(); G.Sound.Effect("WA31", 1); } else if (won) G.Sound.Effect("WA32", 1); else if (Mode == 2) G.Ailments.Weaken(); else { G.Ailments.Burden(); G.Sound.Effect("WA29", 1); } Close();
        }
    }

    /// The small companion that floats after 云天河 when the story allows it.
    public sealed class Pet
    {
        readonly Main _g; Actor _a; public Pet(Main g) { _g = g; } public bool Shown => _a != null && _a.Visible;
        public void Clear() { if (_a != null) UnityEngine.Object.Destroy(_a.gameObject); _a = null; }
        public void Tick(float dt)
        {
            Actor p = _g.State.Leader == 0 ? _g.Player : null; bool on = _g.State.Get("pet", 0) != 0 && p != null && p.Visible && _g.Scene != null; if (!on) { if (_a != null) Clear(); return; }
            if (_a == null) { _a = Actor.Create("339", p.transform.parent, "pet"); _a.transform.position = p.transform.position - p.transform.forward * 60 + Vector3.up * p.Height; }
            Vector3 d = p.transform.position - _a.transform.position; float up = d.y + p.Height, near = 38; d.y = 0; float far = d.magnitude; if (far > 600) { _a.transform.position = p.transform.position - p.transform.forward * 60 + Vector3.up * p.Height; return; } if (far <= near) { _a.Play("C01"); return; } float s = Mathf.Clamp((far - near) * 20, 1, 249); d.y = up; _a.transform.position += d.normalized * s * dt; d.y = 0; _a.Face(Mathf.MoveTowardsAngle(_a.Yaw, Space.YawOf(d), 720 * dt)); _a.Play("C02");
        }
    }
}
