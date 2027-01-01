// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Window behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
// Layouts, pictures, names and descriptions come from the player's own data at run time.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pal4.Core;
using UnityEngine;
using UnityEngine.UI;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// A window that takes over the controls while it is open. Only the topmost one listens.
    public abstract class GameWindow : MonoBehaviour
    {
        protected Main G; protected Ui Ui; protected RectTransform Stage; protected Party P => G.Party; public Action Closed;
        public static T Open<T>(Main g, Action<T> setup = null, Action closed = null) where T : GameWindow
        {
            RectTransform layer = g.Ui.Layer(typeof(T).Name, out RectTransform stage); var back = layer.gameObject.AddComponent<UnityEngine.UI.Image>(); back.raycastTarget = true; T w = layer.gameObject.AddComponent<T>(); w.G = g; w.Ui = g.Ui; w.Stage = stage; w.Closed = closed; back.color = new Color(0, 0, 0, w.Dim); if (g.Ui.Dims || g.Windows.Exists(x => g.Ui.Lifted(x.transform))) g.Ui.Lift(layer); g.Windows.Add(w); g.Ui.ToastAway(); setup?.Invoke(w); if (w.Placed && Backdrop.Behind(layer)) back.color = Color.black; w.Build(); return w;
        }
        protected virtual float Dim => 0.45f; /* has the place of the system pages behind it instead of the darkened scene */ protected virtual bool Placed => false; protected abstract void Build(); public abstract void Tick(Controls c); /* the keys mean a game here, not a choice */ public virtual bool Quiet => false;
        public virtual void Close() { if (!G.Windows.Remove(this)) return; Destroy(gameObject); Closed?.Invoke(); }
        protected void Say(string s) => Ui.Toast(s, 2); protected void Say(int id, string fallback, params object[] a) { /* what cannot be done: 目前无法使用, “神”不足 */ if (id == 111 || id == 107) Ui.Heard("wa05"); Ui.Toast(G.Say(id, fallback, a), 1.5f); }
        /// Builds the window again after the pictures have changed.
        public virtual void Redraw() { } Showpiece _piece; public Showpiece Piece => _piece;
        /// The model of a chosen thing turns at the left, as in the original; none for null. A recipe is a scroll.
        internal void Display(Row r) { if (r == null) Display(false, null, null); else if (r.Has("EA_MODEL")) Display(Party.Slot(r) == 0, r.S("EA_MODEL"), r.S("EA_TEXTURE")); else if (r.Has("PA_MODEL")) Display(false, r.S("PA_MODEL"), r.S("PA_TEXTURE")); else Scroll(r.I("TYPE")); }
        internal void Scroll(int kind) => Display(false, "zza", "ZZA" + (kind + 1));
        void Display(bool weapon, string model, string texture) { if (_piece == null) { if (string.IsNullOrEmpty(model)) return; _piece = Showpiece.Create(Stage); } _piece.Show(weapon, model, texture); }
        protected void Wipe() { _piece = null; for (int i = Stage.childCount - 1; i >= 0; i--) { Stage.GetChild(i).gameObject.SetActive(false); Destroy(Stage.GetChild(i).gameObject); } }
        // ---- texts shared by the windows
        static readonly string[] Names = { "精", "气", "神", "武", "防", "速", "运", "灵" }, Elements = { "水", "火", "雷", "风", "土" }, Rates = { "暴击", "格挡", "命中", "反击" }; protected static readonly string[] Attack = { "物理", "水系", "火系", "雷系", "风系", "土系" };
        public static string Describe(CombatStats s)
        {
            var b = new StringBuilder(); void Put(string n, float v, bool percent) { if (Mathf.Abs(v) < (percent ? 0.0005f : 0.5f)) return; if (b.Length > 0) b.Append("  "); b.Append(n).Append(v > 0 ? "+" : "").Append(percent ? (v * 100).ToString("0.#") + "%" : v.ToString("0")); }
            for (int i = 0; i < 8; i++) Put(Names[i], s.Main[i], false); for (int i = 0; i < 5; i++) Put(Elements[i], s.Element[i], false); for (int i = 0; i < 4; i++) Put(Rates[i], s.Rate[i], true); for (int i = 0; i < 6; i++) { Put(Attack[i] + "附加", s.Extra[i], false); Put(Attack[i] + "抗性", s.Resist[i], true); Put(Attack[i] + "反弹", s.React[i], true); } return b.ToString();
        }
        /// The five main numbers in the order the panels show them, then the five elements.
        public static float[] Ten(CombatStats s) => new[] { s[Stat.Physical], s[Stat.Toughness], s[Stat.Speed], s[Stat.Luck], s[Stat.Will], s.Element[0], s.Element[1], s.Element[2], s.Element[3], s.Element[4] };
        protected void EquipText(int id, out string about, out string numbers)
        {
            Row r = P.Forge.RowOf(id); about = r == null ? "" : Ui.Rich(r.S("EA_DESCRIPTION")); if (r == null) { numbers = ""; return; } var b = new StringBuilder(Describe(P.Forge.Stats(id))); b.Append("\n潜力 ").Append(P.Forge.Potential(id)).Append("  灵蕴 ").Append(P.Forge.Capacity(id)); Row e = P.Forge.Enchantment(id); if (e != null) b.Append("\n注灵 ").Append(Ui.Rich(e.S("PRA_NAME"))).Append("：").Append(Ui.Rich(e.S("PRA_PROPERTY")));
            numbers = b.ToString();
        }
        protected string RoleName(int p) => P.Tables.Find("Role", 1001 + p).S("RA_NAME");
        protected static string Count(int n) => n > 1 ? "×" + n : "";
        /// Shows the members with their gauges. What is done answers true when the selector is to close.
        protected void PickMember(Func<int, bool> done, bool all = false) => Open<RoleWindow>(G, w => { w.Done = done; w.All = all; });
        protected void Ask(string text, Action yes) { Ui.Ask(text, 0); G.MenuDone(i => { if (i == 0) yes(); }); }
    }

    /// The original selector: the pictures of the members with their gauges. It stays open, so that a thing can be used several times.
    public sealed class RoleWindow : GameWindow
    {
        /* something for everyone at once */ public bool All; public Func<int, bool> Done; LayoutView _v; List<int> _l; int _at; protected override float Dim => 0.55f; public int At => _at;
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, "RoleSelectorWindow"); if (_v == null) { Close(); return; } _l = P.Members().ToList(); _v.Click("BtnClose", Close);
            for (int p = 0; p < 4; p++)
            {
                int n = p, k = _l.IndexOf(p); foreach (string s in new[] { "PanelRole", "BtnRole" }) { _v.On(s + p, k >= 0); RectTransform r = _v.At(s + p); if (k >= 0 && r != null) r.anchoredPosition += new Vector2((k + (_l.Count < 3 ? 1 : 0) - p) * 166, 0); } if (k < 0) continue;
                _v.Click("BtnRole" + p, () => { Mark(n); Take(); }); if (_v.Buttons.TryGetValue("BtnRole" + p, out Button b)) b.gameObject.AddComponent<Over>().Enter = () => Mark(n);
            }
            Fill(); Mark(_l.Contains(G.State.Leader) ? G.State.Leader : _l[0]);
        }
        void Fill() { foreach (int p in _l) { int hp = P.Hp(p), max = P.MaxHp(p), mp = P.Mp(p), most = P.MaxMp(p), rage = P.Rage(p); _v.Write("StaticHp" + p, hp + "/" + max); _v.Write("StaticRage" + p, rage + "/" + BattleSkills.MaxRage); _v.Write("StaticMp" + p, mp + "/" + most); _v.Bar("ImgHp" + p, (float)hp / max); _v.Bar("ImgRage" + p, rage / (float)BattleSkills.MaxRage); _v.Bar("ImgMp" + p, most > 0 ? (float)mp / most : 0); } }
        void Mark(int p) { _at = p; foreach (int q in _l) _v.Glow("BtnRole" + q, All || q == p); }
        void Take() { bool over = Done == null || Done(_at); if (this == null || !G.Windows.Contains(this)) return; if (over) Close(); else Fill(); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) { Close(); return; } int d = (c.Right ? 1 : 0) - (c.Left ? 1 : 0); if (d != 0) Mark(_l[(_l.IndexOf(_at) + d + _l.Count) % _l.Count]); if (c.Confirm) Take(); }
    }

    /// The board at the upper right of the system pages and of the smith: money, the time of all games together and the time since this one was started or loaded, and the way to the help.
    public sealed class GameInfo
    {
        readonly LayoutView _v; readonly Main G; float _next; public Transform Root => _v != null ? _v.transform : null; static string Clock(int s) => $"{s / 3600}: {s % 3600 / 60:00}: {s % 60:00}";
        public GameInfo(GameWindow w, Main g, Transform stage, Func<int> topic) { G = g; _v = LayoutView.Open(g.Ui, stage, "gameInfo"); /* both times stand below the middle of their captions */ foreach (string n in new[] { "staticTimeInfo", "staticGameTimeInfo" }) { Text t = _v?.Label(n); if (t == null) continue; t.alignment = TextAnchor.MiddleCenter; t.rectTransform.anchoredPosition += new Vector2(-3, 0); } _v?.Click("btnHelp", () => GameWindow.Open<HelpWindow>(g, h => h.Topic = topic())); Tick(); }
        public void Tick() { if (_v == null || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.25f; _v.Write("staticMoney", G.State.Money.ToString()); _v.Write("staticTimeInfo", Clock((int)G.State.Seconds)); _v.Write("staticGameTimeInfo", Clock((int)(G.State.Seconds - G.Began))); }
    }

    /// The seven system pages with the original tool bar.
    public sealed class SystemWindow : GameWindow
    {
        public const int Data = 6; public static readonly string[] Tabs = { "Role", "Property", "Equipment", "Magic", "Forging", "Task", "System" }; public int Start; public int Page { get; private set; } = -1; LayoutView _bar, _frame; SystemPage _page; GameInfo _info; public LayoutView View => _page?.V; internal int Tab; /* a thing has been used that lets the player save in a maze too */ internal bool Anywhere; bool _again; protected override bool Placed => true; public override void Redraw() { int p = Page; Wipe(); _bar = _frame = null; _info = null; _page = null; Page = -1; Start = p; _again = true; Build(); _again = false; }
        protected override void Build()
        {
            _frame = LayoutView.Open(Ui, Stage, "frameToolbar"); _frame?.Click("btnClose", Close); LayoutView.Open(Ui, Stage, "decorator"); _bar = LayoutView.Open(Ui, Stage, "sysToolBar"); for (int i = 0; i < Tabs.Length; i++) { int n = i; _bar?.Click(Tabs[i], () => Show(n)); _bar?.Enable(Tabs[i], G.Opens(i)); } _info = new GameInfo(this, G, Stage, () => Topics[Mathf.Max(0, Page)]); Show(Start);
        }
        static readonly int[] Topics = { 2, 3, 4, 5, 9, 6, 1 };
        void Update() => _info?.Tick();
        public void Show(int n)
        {
            int way = n < Page ? -1 : 1; n = (n + Tabs.Length) % Tabs.Length; for (int i = 0; i < Tabs.Length && !G.Opens(n); i++) n = (n + way + Tabs.Length) % Tabs.Length; if (n == Page) return; if (!_again) Tab = 0; _page?.V?.Close(); Display(null); if (Page >= 0) _bar?.Glow(Tabs[Page], false); if (n != Data) Anywhere = false; Page = n; _bar?.Glow(Tabs[n], true); SystemPage[] all = { new RolePage(), new ItemPage(), new EquipmentPage(), new MagicPage(), new ForgePage(), new TaskPage(), new DataPage() }; _page = all[n]; _page.Open(this, G); _info?.Root?.SetAsLastSibling(); if (_bar != null) _bar.transform.SetAsLastSibling();
        }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) { if (!_page.Back()) Close(); return; } if (c.Page > 0) { if (G.Opens(c.Page - 1)) Show(c.Page - 1); } else if (c.Prev) Show(Page - 1); else if (c.Next) Show(Page + 1); else _page.Tick(c); }
        internal abstract class SystemPage
        {
            protected SystemWindow W; protected Main G; protected Ui Ui => G.Ui; protected Party P => G.Party; public LayoutView V; protected abstract string File { get; } protected abstract void Fill(); public virtual void Tick(Controls c) { } public virtual bool Back() => false;
            public void Open(SystemWindow w, Main g) { W = w; G = g; V = LayoutView.Open(Ui, w.Stage, File); if (V != null) Fill(); }
            protected static void Steer(ListView l, Controls c) { if (l == null) return; if (c.Up) l.Move(-1); if (c.Down) l.Move(1); if (c.Confirm) l.Confirm(); }
            protected void Say(int id, string fallback, params object[] a) => W.Say(id, fallback, a); /* the right button on a row of a list */ protected static bool Aside(ListView l) => l != null && l.Over >= 0 && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame;
            /// Throws all of a thing away after a question.
            protected void Drop(int id, bool may, Action then, bool one = false) { if (!may) { Say(111, "目前无法使用"); return; } Ui.Ask(one ? G.Say(106, "确定要丢弃%s吗？", G.ItemName(id)) : G.Say(104, "确定要丢弃所有%s吗？", G.ItemName(id)), 1, 240, 180); G.MenuDone(i => { if (i != 0) return; G.State.Give(id, one ? -1 : -G.State.Count(id)); G.Sound.Effect("WA07", 1); then(); }); }
            protected static int Turn(List<int> l, int now, int d) { int i = l.IndexOf(now); return l[((i < 0 ? 0 : i + d) + l.Count) % l.Count]; }
        }

        sealed class RolePage : SystemPage
        {
            static readonly int[] Panel = { 1, 3, 4, 2 }, Column = { 37, 198, 359, 520 }; static readonly string[][] Plate = { new[] { "renwuanniu1", "renwuanniub", "renwuanniuc", "renwuanniud" }, new[] { "renwuanniu2", "renwuanniu2b2", "renwuanniu2c2", "renwuanniu2d2" }, new[] { "renwuanniu3", "renwuanniu3b3", "renwuanniu3c3", "renwuanniu3d3" } }; int _at, _picked = -1; protected override string File => "RoleStateWindow";
            /// The panels stand in the order of the party; the one on the left leads.
            void Arrange()
            {
                List<int> l = P.Order(); _at = Mathf.Clamp(_at, 0, l.Count - 1); for (int i = 0; i < l.Count; i++) { int p = l[i], n = Panel[p], look = i == _picked ? 1 : i == _at ? 2 : 0; foreach (string s in new[] { "ImgCurtain", "RolePanel", "xiakuang" }) { RectTransform r = V.At(s + n); if (r != null) r.anchoredPosition = new Vector2(Column[i], r.anchoredPosition.y); } V.Image("RoleName" + n, Atlas.Get("kuang0", Plate[look][p])); V.Image("baise" + n, look == 0 ? null : Atlas.Get("kuang0", look == 2 ? "huose" : "huangse")); }
            }
            /// The first choice marks a person, the second one changes the places of both.
            void Pick(int i) { List<int> l = P.Order(); if (i < 0 || i >= l.Count) return; _at = i; if (_picked < 0) _picked = i; else { int a = _picked; _picked = -1; if (a != i) { G.Lead(P.Exchange(a, i)); G.Sound.Effect("wa12", 1); } } Arrange(); }
            public override bool Back() { if (_picked < 0) return false; _picked = -1; Arrange(); return true; }
            public override void Tick(Controls c) { int n = P.Order().Count; if (c.Left || c.Right) { _at = (_at + (c.Right ? 1 : n - 1)) % n; Arrange(); } if (c.Confirm) Pick(_at); }
            static readonly string[] Art = { "tianhe1", "hanlinsha1", "liumenli1", "ziying1" };
            protected override void Fill()
            {
                /* the sharper pictures come without their letters */ for (int p = 0; p < 4; p++) { RectTransform r = V.At("RolePanel" + Panel[p]); if (r == null || !Atlas.Sharper(Atlas.Get("kuang0", Art[p]))) continue; for (int i = 0; i < 3; i++) Ui.Words(r, "精气神".Substring(i, 1), 18.5f, 231.3f + 25 * i, 20, 20, 16, TextAnchor.MiddleCenter); Ui.Words(r, "级", 119, 75, 22, 22, 20, TextAnchor.MiddleCenter, Color.white); }
                for (int p = 0; p < 4; p++) { int who = p; foreach (string s in new[] { "RolePanel", "xiakuang" }) { RectTransform r = V.At(s + Panel[p]); if (r == null) continue; var hit = Ui.Picture(r, null, 0, 0, r.sizeDelta.x, r.sizeDelta.y); hit.color = Color.clear; hit.raycastTarget = true; hit.gameObject.AddComponent<PressArea>().Down = e => { Ui.Heard(); Pick(P.Order().IndexOf(who)); }; } } Arrange();
                /* the five numbers stand on the signs of the ring, with a bright edge so that they can be read there */ (string name, float x, float y)[] ring = { ("Water", 79, 18.5f), ("Fire", 117.3f, 44.5f), ("Thunder", 103, 88), ("Wind", 57, 88), ("Dust", 45, 42.5f) }; for (int n = 1; n <= 4; n++) foreach (var e in ring) { V.Centre("Role" + e.name + n, e.x, e.y); Text t = V.Label("Role" + e.name + n); if (t == null || t.GetComponent<Outline>() != null) continue; var edge = t.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(1, 0.98f, 0.88f, 0.95f); edge.effectDistance = new Vector2(1.2f, -1.2f); }
                for (int p = 0; p < 4; p++)
                {
                    int n = Panel[p]; bool on = G.State.Team[p]; V.On("RolePanel" + n, on); V.On("xiakuang" + n, on); V.On("ImgCurtain" + n, on); if (!on) continue; CombatStats s = P.Stats(p); V.Level("RoleLevel" + n, P.Level(p), new Color(1, 0.95f, 0.8f)); int hp = P.Hp(p), mp = P.Mp(p), max = P.MaxHp(p), most = P.MaxMp(p), rage = P.Rage(p);
                    V.Write("jing" + n, hp + "/" + max); V.Write("qi" + n, rage + "/" + BattleSkills.MaxRage); V.Write("shen" + n, mp + "/" + most); V.Bar("ImgHp" + n, (float)hp / max); V.Bar("ImgRage" + n, rage / (float)BattleSkills.MaxRage); V.Bar("ImgMp" + n, most > 0 ? (float)mp / most : 0);
                    string[] e = { "Water", "Fire", "Thunder", "Wind", "Dust" }; for (int i = 0; i < 5; i++) V.Write("Role" + e[i] + n, s.Element[i].ToString("0")); V.Write($"RoleInfo{n}_1", $"武 {s[Stat.Physical]:0}　防 {s[Stat.Toughness]:0}"); V.Write($"RoleInfo{n}_2", $"速 {s[Stat.Speed]:0}　运 {s[Stat.Luck]:0}"); V.Write($"RoleInfo{n}_3", $"灵 {s[Stat.Will]:0}"); int left = P.ToNext(p); V.Write($"RoleInfo{n}_4", left > 0 ? "升级还需 " + left : "已到最高等级");
                }
            }
        }

        sealed class ItemPage : SystemPage
        {
            static readonly string[] Class = { "PropCure", "Attack", "Auxiliary", "PropMaterial", "PropScenario", "NewProp" }, Caption = { "huifu", "gongjiwupin", "fuzhuwuping", "cailiao", "juqing", "xinzenga" }, Side = { "zi", "zi1", "zi2", "zi3", "zi4", "xinzeng" }; int _class; List<Flag> _new; ListView _list; protected override string File => "PropertyWindow";
            protected override void Fill()
            {
                for (int i = 0; i < 6; i++) { int n = i; V.Click(Class[i], () => Turn(n)); } V.Click("PropertyLeftArrowButton", () => Turn(_class - 1)); V.Click("PropertyRightArrowButton", () => Turn(_class + 1)); V.Lists.TryGetValue("PropertyList", out _list); if (_list == null) return; _list.Long = n => { _list.Select(n); Drop(_list.Rows[n].Tag as Row); }; _list.Header = new[] { "mingcheng|名称", "shuliang|数量" }; _list.Widths = new[] { 0.5f, 0.4f };
                _list.Change = i => { Row r = _list.Current?.Tag as Row; V.Write("PropertyDescription", r == null ? "" : Ui.Rich(r.S("PA_DESCRIPTION"))); V.Write("PropertyProp", r == null ? "" : Ui.Rich(r.S("PA_PROPERTY"))); W.Display(r); }; _list.Pick = i => Use(_list.Current?.Tag as Row); Turn(0);
            }
            /* what is new stays in the list as long as it is looked at, and is not new any more after that */ void Turn(int n) { V.Glow(Class[_class], false); n = (n + 6) % 6; if (n == 5 && _class != 5) { _new = G.State.Recent(false, id => P.Tables.Find("Property", id) != null); G.State.Look(false); } _class = n; V.Glow(Class[_class], true); V.Image("PropertyText", Atlas.Get("zi0", Caption[_class])); V.Image("PropertyClassImage", Atlas.Get("zi0", Side[_class])); List(0); }
            void List(int at)
            {
                var l = new List<ListView.Row>(); foreach (Flag f in _class == 5 ? _new : G.State.Items) { if (f.Value <= 0) continue; Row r = P.Tables.Find("Property", int.Parse(f.Key)); if (r == null || _class != 5 && r.I("TYPE") != _class) continue; l.Add(new ListView.Row { Cells = new[] { Ui.Rich(r.S("PA_NAME")), f.Value.ToString() }, Tag = r, Usable = r.I("ID") == EarthBall || P.Mends(r, "PA_ATTACHED_SKILL", true) }); } if (_class != 5) l.Sort((a, b) => ((Row)a.Tag).I("ID").CompareTo(((Row)b.Tag).I("ID"))); _list.Fill(l, at); if (l.Count == 0) { V.Write("PropertyDescription", _class == 5 ? "没有新得到的物品。" : "这一类还没有东西。"); V.Write("PropertyProp", ""); }
            }
            /* leads back to the entrance of a maze; allows to save anywhere */ const int EarthBall = 3067, StarrySky = 3182;
            void Use(Row r)
            {
                if (r == null) return; int id = r.I("ID"); string name = Ui.Rich(r.S("PA_NAME")); if (id == EarthBall) { if (G.Scene == null || G.Scripts.Busy || !G.Scripts.Push(G.Scene.World, "EarthBall")) { Say(111, "目前无法使用"); return; } G.Sound.Effect("WA43", 1); W.Close(); return; } if (id == StarrySky) { G.State.Give(id, -1); W.Anywhere = true; W.Show(Data); return; }
                if (!P.Mends(r, "PA_ATTACHED_SKILL", true)) { Say(111, "目前无法使用"); return; } bool On(int p)
                {
                    if (G.State.Count(id) <= 0) return true; if (r.I("TARGET") != 3 && !P.Usable(p, r) && Limited(r) || !P.Mend(p, p, r, "PA_ATTACHED_SKILL")) { Say(111, "目前无法使用"); return false; }
                    G.State.Give(id, -1); G.Sound.Effect("WD001", 1); List(_list.Selected); if (G.State.Count(id) > 0) return false; Say(105, "%s已用完", name); return true;
                }
                W.PickMember(On, r.I("TARGET") == 3);
            }
            bool Limited(Row r) { for (int p = 0; p < 4; p++) if (P.Usable(p, r)) return true; return false; }
            void Drop(Row r) { if (r != null) Drop(r.I("ID"), r.I("CANDROP") != 0, () => List(_list.Selected)); } public override bool Back() { if (!Aside(_list)) return false; Drop(_list.Rows[_list.Over].Tag as Row); return true; }
            public override void Tick(Controls c) { if (c.Left) Turn(_class - 1); else if (c.Right) Turn(_class + 1); else if (c.Extra) Drop(_list?.Current?.Tag as Row); else Steer(_list, c); }
        }

        sealed class EquipmentPage : SystemPage
        {
            static readonly int[] Order = { 0, 2, 3, 1, 4, 5 }; static readonly string[] Side = { "wuqi", "toubu", "shenti", "zhubu", "peidai", "xinzeng" }, Heading = { "yuntianheheng", "hanlingshaheng", "liumengliheng", "murongziyinheng" }; int _class, _p, _seen = -1; List<Flag> _new; ListView _list; protected override string File => "EquipmentWindow";
            protected override void Fill()
            {
                _p = G.State.Leader; for (int i = 0; i < 6; i++) { int n = i; V.Click("BtnEquipmentClass" + i, () => Class(n)); int slot = Order[i]; V.Click("ImageRoleEquip" + (i + 1), () => { if (P.Worn(_p, slot) != 0) { P.Wear(_p, slot, 0, true); G.Sound.Effect("wa13", 1); Class(_class); } }); }
                V.Click("BtnLeftArrow", () => Who(-1)); V.Click("BtnRightArrow", () => Who(1)); V.Lists.TryGetValue("List", out _list); if (_list == null) return; _list.Long = n => { _list.Select(n); if (_list.Rows[n].Tag is int id) Drop(id, true, () => Class(_class), true); }; _list.Header = new[] { "mingcheng|名称", "dengji|等级" }; _list.Widths = new[] { 0.5f, 0.4f }; _list.Change = i => Preview(); _list.Pick = i => Wear(); Who(0);
            }
            void Who(int d) { List<int> l = P.Members().ToList(); if (l.Count == 0) return; _p = Turn(l, _p, d); for (int i = 0; i < 4; i++) V.On("ImgRole" + i, i == _p); V.Image("ImgRole" + _p, G.Look(_p, BattleView.Heads[_p])); V.Image("StaticRoleName", Atlas.Get("zi0", Heading[_p])); V.Note("StaticRoleName", P.Level(_p).ToString(), 48, 1.3f, 30, 18, 14, Color.black); V.Level("StaticLevel", P.Level(_p), Color.black); Class(_class); }
            void Class(int n)
            {
                /* after something was put on, taken off or thrown away the place in the list stays */ V.Glow("BtnEquipmentClass" + _class, false); n = (n + 6) % 6; if (n == 5 && _class != 5) { _new = G.State.Recent(true, x => P.Forge.RowOf(x) != null); G.State.Look(true); } _class = n; int here = _seen == _class * 4 + _p ? _list.Selected : 0; _seen = _class * 4 + _p; V.Glow("BtnEquipmentClass" + _class, true); V.Image("PropertyClassImage", Atlas.Get("zi0", Side[_class])); var l = new List<ListView.Row>(); foreach (Flag f in _class == 5 ? _new : G.State.Items)
                { if (f.Value <= 0) continue; int id = int.Parse(f.Key); Row r = P.Forge.RowOf(id); if (r == null || _class != 5 && Party.Slot(r) != _class) continue; l.Add(new ListView.Row { Cells = new[] { G.ItemName(id) + Count(f.Value), Need(r) }, Tag = id, Usable = P.Fits(_p, r) }); }
                for (int i = 0; i < 6; i++) { int w = P.Worn(_p, Order[i]); V.Write("ImageRoleEquip" + (i + 1), w == 0 ? "" : G.ItemName(w), Color.black); } _list.Fill(l, here); Preview();
            }
            string Need(Row r) { int n = P.NeedLevel(_p, r); return n > 0 ? n.ToString() : "—"; }
            int Into(Row r) => P.Into(_p, r);
            void Preview()
            {
                float[] now = Ten(P.Stats(_p)), then = now; int id = _list.Current?.Tag is int i ? i : 0; W.EquipText(id, out string about, out string numbers); V.Write("StaticDescription", about.Length > 0 ? about : _class == 5 && id == 0 ? "没有新得到的装备。" : "这一类没有装备。"); V.Write("StaticProperty", numbers); Row r = id == 0 ? null : P.Forge.RowOf(id); W.Display(r); /* also what the level does not allow yet */ if (r != null && P.NeedLevel(_p, r) > 0) then = Ten(P.StatsWith(_p, Into(r), id));
                for (int k = 0; k < 10; k++) V.Write("StaticAttr" + (k + 1), then[k] == now[k] ? now[k].ToString("0") : $"{now[k]:0}→{then[k]:0}", then[k] > now[k] ? new Color(0, 0.45f, 0.1f) : then[k] < now[k] ? new Color(0.75f, 0.05f, 0) : Color.black);
            }
            void Wear() { if (!(_list.Current?.Tag is int id)) return; Row r = P.Forge.RowOf(id); if (!P.Fits(_p, r)) { Say(111, "目前无法使用"); return; } P.Wear(_p, Into(r), id, true); G.Sound.Effect("wa13", 1); Class(_class); }
            public override bool Back() { if (!Aside(_list) || !(_list.Rows[_list.Over].Tag is int id)) return false; Drop(id, true, () => Class(_class), true); return true; }
            public override void Tick(Controls c) { if (c.Left) Who(-1); else if (c.Right) Who(1); else if (c.Extra) Class(_class + 1); else Steer(_list, c); }
        }

        sealed class MagicPage : SystemPage
        {
            static readonly string[] Tab = { "BtnStunt", "BtnMagicWater", "BtnMagicFire", "BtnMagicThunder", "BtnMagicAir", "BtnMagicEarth" }, Pic = { "PicWater", "PicFire", "PicThurder", "PicWind", "PicEarth" }, Art = { "5water", "5fire", "5thurder", "5wind", "5earth" }, Heading = { "yuntianheheng", "hanlingshaheng", "liumengliheng", "murongziyinheng" }; int _tab = 1, _p, _row; List<Row> _rows = new List<Row>(); protected override string File => "magicWindow";
            protected override void Fill()
            {
                _p = G.State.Leader; for (int i = 0; i < 6; i++) { int n = i; V.Click(Tab[i], () => Page(n)); V.Enable(Tab[i], May(i)); V.Click("StaticMagicName" + i, () => { if (_row == n) Use(); else Select(n); }); V.Click("BtnMagicPoint" + i, () => { Select(n); if (Heals(n)) Use(); else Learn(); }); } for (int i = 0; i < 7; i++) { int n = i; V.Click("BtnStunt" + i, () => Select(n)); }
                V.Click("BtnLeft", () => Who(-1)); V.Click("BtnRight", () => Who(1)); Who(0);
            }
            void Who(int d) { List<int> l = P.Members().ToList(); if (l.Count == 0) return; _p = Turn(l, _p, d); V.Image("StaticRoleName", Atlas.Get("zi0", Heading[_p])); V.Note("StaticRoleName", P.Level(_p).ToString(), 48, 1.3f, 30, 18, 14, Color.black); Page(_tab); }
            /// The story opens the stunts and the spells one after the other.
            bool May(int tab) => G.Granted(tab == 0 ? 19 : 20);
            /// A spell that does something here: its button uses it, once it is known.
            bool Heals(int i) => i < _rows.Count && P.Tree.Knows(_p, _rows[i]) && _rows[i].I("AI_CMD_TYPE") == 2 && P.Mends(_rows[i], "ATTACHED_SKILL", false);
            static string Icon(Row r) { int t = r.I("TARGET"); return t == 1 || t == 3 ? r.I("AI_CMD_TYPE") == 2 ? "skillcure" : "skillbuff" : "skillattack"; }
            void Page(int n)
            {
                V.Glow(Tab[_tab], false); int way = n < _tab ? 5 : 1; n = (n + 6) % 6; for (int i = 0; i < 5 && !May(n); i++) n = (n + way) % 6; _tab = n; V.Glow(Tab[_tab], true); bool magic = _tab > 0; V.On("PanelMagic", magic); V.On("PanelStunt", !magic); V.Image("zuozi", Atlas.Get("zi0", magic ? "xianshu" : "teji")); for (int e = 0; e < 5; e++) V.Image(Pic[e], Atlas.Get("maimai0", Art[e] + (_tab == e + 1 ? "_l" : "_s"))); int level = P.Level(_p);
                if (magic)
                {
                    _rows = P.Tree.Of(_tab - 1).ToList(); int left = P.Tree.Left(_p, level); V.Write("zia", P.Tree.Total(level).ToString()); V.Write("zib", left.ToString()); V.Write("zi1", P.Tree.Invested(_p, _tab - 1).ToString());
                    for (int i = 0; i < 6; i++) { bool on = i < _rows.Count; foreach (string k in new[] { "StaticMagicName", "BtnMagicPoint", "Magicpic" }) V.On(k + i, on); if (!on) continue; Row r = _rows[i]; bool knows = P.Tree.Knows(_p, r), open = P.Tree.Open(_p, r) && left >= r.I("NEED_POINT"); V.Write("StaticMagicName" + i, Ui.Rich(r.S("NAME")), knows ? Color.black : new Color(0, 0, 0, 0.5f)); V.Image("Magicpic" + i, Atlas.Get("gy0", Icon(r))); bool heals = Heals(i); V.Enable("BtnMagicPoint" + i, open && !knows || heals); V.Write("BtnMagicPoint" + i, heals ? "使用" : knows ? "已学会" : "需要 " + r.I("NEED_POINT") + " 点", knows || open ? Color.black : new Color(0, 0, 0, 0.5f)); }
                }
                else { _rows = P.Stunts(_p).Select(i => P.Tables.Find("Stunt", i)).Where(r => r != null && r.S("DESCRIPTION").Length > 0).Take(7).ToList(); for (int i = 0; i < 7; i++) { bool on = i < _rows.Count; V.On("BtnStunt" + i, on); if (on) { V.Write("BtnStunt" + i, Ui.Rich(_rows[i].S("NAME")), Color.black); V.Image("Stuntpic" + i, Atlas.Get("gy0", Icon(_rows[i]))); } } }
                Select(Mathf.Clamp(_row, 0, Mathf.Max(0, _rows.Count - 1)));
            }
            string Button(int i) => (_tab > 0 ? "StaticMagicName" : "BtnStunt") + i;
            void Select(int i)
            {
                for (int k = 0; k < 7; k++) { foreach (string n in new[] { "StaticMagicName", "BtnStunt" }) { Text t = V.Label(n + k); if (t != null) t.fontStyle = k == i ? FontStyle.Bold : FontStyle.Normal; } } _row = i; Row r = i < _rows.Count ? _rows[i] : null; if (r == null) { V.Write("EditInfo", _tab > 0 ? "" : "还没有学会特技。"); V.Write("EditProp", ""); return; } V.Write("EditInfo", Ui.Rich(r.S("DESCRIPTION")));
                string s = Ui.Rich(r.S("PROP")); if (_tab > 0 && !P.Tree.Knows(_p, r) && !P.Tree.Open(_p, r)) s += $"\n这一系累计投入 {r.I("NEED_TOTAL_USED_POINT")} 点后才能学。"; V.Write("EditProp", s);
            }
            void Learn()
            {
                if (_tab == 0 || !May(_tab) || _row >= _rows.Count) return; Row r = _rows[_row]; if (P.Tree.Knows(_p, r)) return; int need = r.I("NEED_POINT"); string name = Ui.Rich(r.S("NAME")); if (!P.Tree.Open(_p, r)) { Row first = _rows.Take(_row).FirstOrDefault(x => !P.Tree.Knows(_p, x)); if (first != null) Say(5, "必须先学会仙术%s", Ui.Rich(first.S("NAME"))); else Say(6, "仙灵不足"); return; } if (P.Tree.Left(_p, P.Level(_p)) < need) { Say(6, "仙灵不足"); return; }
                W.Ask(G.Say(7, "使用仙灵%d点学习仙术%s", need, name), () => { if (P.Tree.Learn(_p, P.Level(_p), r)) { G.Sound.Effect("wa08", 1); Say(9, "学会仙术%s", name); } Page(_tab); });
            }
            void Use()
            {
                if (_tab == 0 || _row >= _rows.Count) return; Row r = _rows[_row]; if (!P.Tree.Knows(_p, r)) { Learn(); return; } int cost = r.I("CONSUMED_MP"), who = _p; if (r.I("AI_CMD_TYPE") != 2 || !P.Mends(r, "ATTACHED_SKILL", false)) { Say(111, "目前无法使用"); return; } if (P.Mp(who) < cost) { Say(107, "“神”不足"); return; }
                bool On(int t) { if (P.Mp(who) < cost) { Say(107, "“神”不足"); return true; } if (!P.Mend(who, t, r, "ATTACHED_SKILL")) { Say(111, "目前无法使用"); return false; } P.SetMp(who, P.Mp(who) - cost); G.Sound.Effect("WD001", 1); return P.Mp(who) < cost; } W.PickMember(On, r.I("TARGET") == 3);
            }
            public override void Tick(Controls c) { if (c.Left) Who(-1); else if (c.Right) Who(1); else if (c.Extra) Page(_tab + 1); else if (_rows.Count > 0 && c.Up) Select((_row + _rows.Count - 1) % _rows.Count); else if (_rows.Count > 0 && c.Down) Select((_row + 1) % _rows.Count); else if (c.Confirm) Use(); }
        }

        sealed class ForgePage : SystemPage { ForgePanel _f; protected override string File => "SmithWindow"; protected override void Fill() { _f = new ForgePanel(W, G, V, false); } public override void Tick(Controls c) => _f?.Tick(c); public override bool Back() => _f != null && _f.Back(); }

        sealed class TaskPage : SystemPage
        {
            bool _story; ListView _list, _tale; protected override string File => "MissionWindow";
            protected override void Fill() { V.On("ImgDisusedMask", false); V.Click("BtnMission", () => Page(false)); V.Click("BtnScenario", () => Page(true)); V.Lists.TryGetValue("List", out _list); V.Lists.TryGetValue("ListStory", out _tale); if (_list == null) return; _list.Widths = new[] { 0.78f, 0.12f }; _list.Change = i => Details(); Page(false); }
            void Page(bool story)
            {
                _story = story; V.Glow("BtnMission", !story); V.Glow("BtnScenario", story); V.On("PanelScenario", story); V.On("PanelPicture", !story); V.On("PanelDesc", !story); V.Image("ImageLabel", Atlas.Get("zi0", story ? "juqingzhangjie" : "renwutishi")); V.Image("zj", Atlas.Get("zi0", story ? "juqinggaishu" : "renwutishia")); int[] s = G.State.Shared; var l = new List<ListView.Row>();
                if (story) { foreach (Row r in P.Tables.All("Story").OrderBy(r => r.I("ID"))) if (r.I("ID") < s[0]) l.Add(new ListView.Row { Cells = new[] { Ui.Rich(r.S("NAME")) }, Tag = r }); }
                else foreach (IGrouping<int, Row> g in P.Tables.All("Mission").GroupBy(r => r.I("TRUNK")).OrderBy(g => g.Key)) { if (g.Key < 0 || g.Key > 37) continue; int level = s[g.Key == 0 ? 0 : g.Key + 10]; Row r = g.Where(x => x.I("QUEST_ID") <= level).OrderBy(x => x.I("QUEST_ID")).LastOrDefault(); if (r != null && level > 0 && r.S("NAME").Length > 0) l.Add(new ListView.Row { Cells = new[] { Ui.Rich(r.S("NAME")), r.I("STORY_SHOW") != 0 ? "完" : "" }, Tag = r, Color = r.I("STORY_SHOW") != 0 ? new Color(0.1f, 0.06f, 0.03f, 0.5f) : (Color?)null }); }
                _list.Fill(l, story ? l.Count - 1 : 0); if (l.Count == 0) { V.Write("EditDescription", "还没有记录。"); V.Image("ImgMission", null); _tale?.Fill(new ListView.Row[0]); }
            }
            void Details()
            {
                if (!(_list.Current?.Tag is Row r)) return; if (!_story) { V.Write("EditDescription", Ui.Rich(r.S("DESCRIPTION"))); V.Image("ImgMission", Atlas.File("quest\\" + r.S("PICTURE") + ".png")); return; }
                if (_tale == null) return; _tale.Widths = new[] { 1f }; _tale.RowHeight = 20; _tale.Plain = true; _tale.Fill(Wrap(Ui.Rich(r.S("MEMO")), 21).Select(t => new ListView.Row { Cells = new[] { t } })); _tale.Top = 0;
            }
            static IEnumerable<string> Wrap(string s, int n) { foreach (string line in s.Replace("\r", "").Split('\n')) for (int i = 0, k; i < line.Length; i += k) { k = Mathf.Min(n, line.Length - i); /* no line begins with the end of a sentence */ if (i + k < line.Length && "，。、；：？！”’）》」』…".IndexOf(line[i + k]) >= 0) k--; yield return line.Substring(i, k); } }
            public override void Tick(Controls c) { if (c.Left || c.Right || c.Extra) Page(!_story); else if (_story && c.Confirm) { _tale?.Shift(5); } else Steer(_list, new Controls { Up = c.Up, Down = c.Down }); }
        }

        sealed class DataPage : SystemPage
        {
            const float HelpLeft = 69, HelpRight = 345, HelpStep = 82; int _mode = -1; SaveList _saves; protected override string File => "SystemSetting"; static readonly string[] Tab = { "BtnSaveData", "BtnLoadData", "BtnSystemSetting", "BtnExit" }; Slide _music, _sound; float _sfxPreviewAt = -10, _sfxPreviewVal = -1;
            protected override void Fill()
            {
                V.Click("BtnSaveData", () => Page(0)); V.Click("BtnLoadData", () => Page(1)); V.Click("BtnSystemSetting", () => Page(2)); V.Click("BtnExit", Leave); V.Lists.TryGetValue("List", out ListView l); _saves = new SaveList(V, l, "BtnData", "ImgDataMask", "StaticDataMask");
                _music = new Slide(Ui, V.At("ScroolAudio1"), Options.Music, (v, final) => Options.SetMusic(v, final));
                _sound = new Slide(Ui, V.At("ScroolAudio2"), Options.Sound, (v, final) => { Options.SetSound(v, final); float now = Time.unscaledTime; bool moved = Mathf.Abs(v - _sfxPreviewVal) > 0.01f; if ((final && now - _sfxPreviewAt >= 0.08f) || (!final && moved && now - _sfxPreviewAt >= 0.15f)) { _sfxPreviewAt = now; _sfxPreviewVal = v; G.Sound.Effect("wa01", 1); } });
                for (int i = 1; i <= 3; i++) { int n = i; V.Click("BtnSeq" + i, () => { Options.Bars = n; Marks(); }); V.Click("BtnAuto" + i, () => { Options.Auto = n; Marks(); }); if (i > 2) continue; V.Click("BtnClip" + i, () => { Options.Near = n == 2; Marks(); }); V.Click("BtnIntro" + i, () => { Options.Hints = n == 1; Marks(); }); }
                string K(Deed d) => Keys.Name(d); (string, string)[] help = { ("移动", $"{Keys.Walks} / 方向键 / 按住左键"), ("走跑切换", $"{K(Deed.Again)}；按住{K(Deed.Walk)}慢走"), ("确认交谈", $"{K(Deed.Confirm)} / 回车 / {K(Deed.Use)}"), ("跳跃", $"按住{K(Deed.Confirm)}蓄力，松开起跳"), ("菜单返回", $"{K(Deed.Menu)} / 右键；各页 {K(Deed.Page1)}–{K(Deed.Page7)}"), ("转动镜头", $"按住右键 / {K(Deed.TurnLeft)}、{K(Deed.TurnRight)}；滚轮远近"), ("自动行走", $"{K(Deed.March)}；小地图 {K(Deed.Map)}"), ("换领队", $"{K(Deed.Next)} / 手柄 LB、RB；菜单里换页"), ("菜单换类", $"左右方向；换列表 {K(Deed.Extra)}"), ("丢弃物品", $"在物品上按右键 / {K(Deed.Extra)}"), ("场景技能", $"{K(Deed.Skill)}；放路标 {K(Deed.Mark)}（迷宫中）"), ("战斗", $"方向选指令；换人 {K(Deed.Extra)}；重复上次 {K(Deed.Again)}"), ("剧情", Options.HoldSkip ? $"按住{K(Deed.Confirm)}或左键约 3 秒跳过" : $"{K(Deed.Confirm)}或左键看下一句"), ("手柄", "A 确认、B 返回、X 技能、Start 菜单") };
                if (G.Touching) help = new[] { ("移动", "在画面左半边按住并推动"), ("快慢", "点头像下的按钮；轻推慢走"), ("转动镜头", Options.Trail > 0 ? "右半边拖动，走动时自动跟随" : "在画面右半边拖动"), ("拉近拉远", "两指张开或合拢"), ("交谈调查", "点对象，或走近后点画面"), ("跳跃", "按住右下“跳跃”，松开起跳"), ("菜单", "点右上头像，或用返回键"), ("取消", "返回键，或点 ×"), ("右下按钮", "换领队、场景技能、放路标"), ("使用物品", "点一下选中，再点一下使用"), ("丢弃物品", "按住物品不放"), ("战斗", "点怪物或空白攻击，双指重复"), ("小地图", "点左上角的指北针"), ("剧情", "点画面看下一句，按住 3 秒跳过") };
                /* two tables, each with what is done and, under one another too, how: both begin where the captions above them do */ for (int i = 0; i < help.Length; i++)
                {
                    string line = "StaticInfo" + (i + 1); V.Write(line, help[i].Item1, Color.black); V.Front(line); Text t = V.Label(line); RectTransform box = V.At(line); if (t == null || box == null) continue; bool left = i < 7; box.anchoredPosition = new Vector2(left ? HelpLeft : HelpRight, box.anchoredPosition.y); Text how = UnityEngine.Object.Instantiate(t, t.transform.parent); how.name = "how"; how.text = help[i].Item2; how.rectTransform.anchoredPosition += new Vector2(HelpStep, 0); /* a key may have a long name */ ListView.Squeeze(t, HelpStep - 4); ListView.Squeeze(how, left ? 180 : 190);
                } V.Enable("BtnSaveData", May); if (!May && W.Tab == 0) W.Tab = 1; RectTransform top = V.At("SettingWindow0"); if (top != null) { top.SetAsLastSibling(); /* the band at the top is drawn after it */ Ui.Plate(top, "更多设置", 540, 8, 92, 27, 14, More); } Page(W.Tab);
            }
            /// In a maze the page saves only after the thing for it has been used.
            bool May => G.MaySaveHere || W.Anywhere;
            /// The settings that the original does not have.
            void More() => Open<SettingsWindow>(G, null, () => { if (V == null) return; _music.Show(Options.Music); _sound.Show(Options.Sound); Marks(); });
            void Marks() { for (int i = 1; i <= 3; i++) { V.Glow("BtnSeq" + i, Options.Bars == i); V.Glow("BtnAuto" + i, Options.Auto == i); } V.Glow("BtnClip1", !Options.Near); V.Glow("BtnClip2", Options.Near); V.Glow("BtnIntro1", Options.Hints); V.Glow("BtnIntro2", !Options.Hints); }
            void Page(int n) { if (n == 0 && !May) return; W.Tab = _mode = n; for (int i = 0; i < 4; i++) V.Glow(Tab[i], i == n); V.On("SaveWindow0", n < 2); for (int i = 0; i < 3; i++) V.On("SettingWindow" + i, n == 2); V.On("Savewindowblanknew", n == 2); V.Image("cucunyouxi", Atlas.Get("zi0", n == 0 ? "chucunyouxi" : n == 1 ? "duquyouxi" : "xitongsheding")); if (n < 2) { V.Focus = ""; V.Glow(Tab[n], true); _saves.Show(n == 0); } else { V.Focus = "BtnSystemSetting"; Marks(); } }
            void Leave() { Ui.Choose("离开现在的游戏？没有存档的进度会丢失。", new[] { "继续游戏", "回到标题", "退出游戏" }, 0); G.MenuDone(i => { if (i == 0) return; W.Close(); if (i == 1) G.ToTitle(); else { /* as it was said */ G.Recovery.Forget(); Application.Quit(); } }); }
            public override void Tick(Controls c) { if (c.Extra) Page(_mode == 2 && !May ? 1 : (_mode + 1) % 3); else if (_mode < 2) _saves.Tick(c); else V.Steer(c); }
        }
    }

    /// Recipes: 0 makes, 1 strengthens, 2 gives a skill. The smith takes a fee, the own tools do not.
    public sealed class ForgePanel
    {
        static readonly string[] Tab = { "ButtonFound", "ButtonSmithery", "ButtonAddMagic" }, Caption = { "rongzhutupu", "duanyetupu", "zhulingtupu" }, Side = { "rongzhu", "duanye", "zhuling" }; readonly GameWindow _w; readonly Main G; readonly LayoutView V; readonly bool _shop; readonly ListView _piece, _recipe; int _type; bool _right = true; Forge.Spot _worked; Party P => G.Party; Ui Ui => G.Ui;
        public ForgePanel(GameWindow w, Main g, LayoutView v, bool shop)
        {
            _w = w; G = g; V = v; _shop = shop; /* the pages of the menu bring their own bar along the lower edge, at the smith this one is it */ v.On("StaticImageSystemBar", shop); v.On("ImgDisusedMask", false); v.Lists.TryGetValue("ListEquipment", out _piece); v.Lists.TryGetValue("ListPrescription", out _recipe); if (_piece == null || _recipe == null) return; for (int i = 0; i < 3; i++) { int n = i; v.Click(Tab[i], () => Page(n)); v.Enable(Tab[i], g.Granted(16 + i)); } v.Click("ButtonLeft", () => Page(_type - 1)); v.Click("ButtonRight", () => Page(_type + 1));
            _recipe.Change = i => { Pieces(); Texts(); }; _recipe.Pick = i => { _right = true; if (!Left) Work(); else { _right = false; Texts(); } }; _piece.Change = i => Texts(); _piece.Pick = i => Work(); Page(0);
        }
        Row Recipe => _recipe.Current?.Tag as Row; Forge.Spot Piece => _piece.Current?.Tag is Forge.Spot s ? s : default; /* a new piece that is made out of another one asks for that one too */ bool Left => _type > 0 || Recipe != null && P.Forge.Consumes(Recipe) != 0; static readonly string[] Names = { "天河", "菱纱", "梦璃", "紫英" }; string Called(Forge.Spot s) => G.ItemName(s.Id) + (s.Worn ? "（" + Names[s.Who] + "）" : "");
        void Page(int n) { V.Glow(Tab[_type], false); int way = n < _type ? 2 : 1; n = (n + 3) % 3; for (int i = 0; i < 3 && !G.Granted(16 + n); i++) n = (n + way) % 3; _type = n; V.Glow(Tab[_type], true); V.Image("StaticPrescriptionCaption", Atlas.Get("zi0", Caption[_type])); V.Image("StaticEquipmentCaption", Atlas.Get("zi0", Caption[_type])); V.Image("zuozi", Atlas.Get("zi0", Side[_type])); _right = true; Recipes(0); }
        /* the piece that is worked on lies where the scroll would be */ void Beside() { bool on = Left; if (on) _w.Display(null); else _w.Scroll(_type); foreach (string w in new[] { "WindowEquipment", "WindowEquipmentInfo", "WindowEquipmentAttr" }) V.On(w, on); if (!on) _right = true; }
        static readonly string[] Sorts = { "剑", "双剑", "琴", "头部防具", "身体防具", "足部防具", "佩戴" };
        /// Kind and level of the piece that a recipe makes, as the table shows them.
        public static string Sort(Party p, Row r) { Row e = p.Forge.RowOf(r.I("PRA_PRODUCT_ID")); int t = e == null ? -1 : e.I("TYPE"); return t >= 0 && t < Sorts.Length ? Sorts[t] : ""; }
        public static string Level(Party p, Row r) { return Lowest(p, p.Forge.RowOf(r.I("PRA_PRODUCT_ID"))); }
        static string Lowest(Party p, Row e) { int best = 0; for (int i = 0; e != null && i < 4; i++) { int n = p.NeedLevel(i, e); if (n > 0 && (best == 0 || n < best)) best = n; } return best > 0 ? best.ToString() : "—"; }
        void Recipes(int at) { _recipe.Widths = _type == 0 ? new[] { 0.5f, 0.23f, 0.17f } : new[] { 0.58f, 0.31f }; _recipe.Header = _type == 0 ? new[] { "mingcheng|名称", "leibie|类别", "dengji|等级" } : new[] { "mingcheng|名称", _type == 1 ? "xuyaoqianli|需要潜力" : "xuyaolingxu|需要灵蕴" }; _piece.Widths = new[] { 0.5f, 0.39f }; _piece.Header = new[] { "mingcheng|名称", "dengji|等级" }; var l = new List<ListView.Row>(); foreach (Row r in P.Tables.All("Prescription")) if (r.I("TYPE") == _type && P.Forge.Learned(r.I("ID"))) l.Add(new ListView.Row { Cells = _type == 0 ? new[] { Ui.Rich(r.S("PRA_NAME")), Sort(P, r), Level(P, r) } : new[] { Ui.Rich(r.S("PRA_NAME")), r.I(_type == 1 ? "PRA_NEED_POTENTIAL" : "PRA_NEED_MAGIC").ToString() }, Tag = r, Usable = Forge.Materials(r).All(m => P.Forge.Have(m.Key) >= m.Value) }); _recipe.Fill(l, at); if (l.Count == 0) { Pieces(); Texts(); } }
        /// What the recipe can work on: pieces in the bag first, then what the party wears.
        void Pieces()
        {
            Beside(); int keep = _piece.Selected; var l = new List<ListView.Row>(); Row p = Recipe; if (p != null && Left) { int eaten = _type == 0 ? P.Forge.Consumes(p) : 0; IEnumerable<Forge.Spot> all = eaten != 0 ? P.Forge.Like(eaten) : G.State.Items.Where(f => f.Value > 0).Select(f => new Forge.Spot(int.Parse(f.Key))).Concat(P.Forge.WornPieces()); foreach (Forge.Spot s in all) { Row r = P.Forge.RowOf(s.Id); if (r == null || eaten == 0 && !Forge.Suits(p, r)) continue; int n = s.Worn ? 1 : P.Count(s.Id); l.Add(new ListView.Row { Cells = new[] { Called(s) + (n > 1 ? "×" + n : ""), Lowest(P, r) }, Tag = s, Usable = P.Forge.Check(p, s, _shop) == ForgeState.Ready }); } }
            /* the list stays at the same piece: one that was just worked on has a number of its own now and may stand in another line */ Forge.Spot last = _worked.Id != 0 ? _worked : Piece; _worked = default; int same = l.FindIndex(x => x.Tag is Forge.Spot y && y.Id == last.Id && y.Who == last.Who && y.Slot == last.Slot); _piece.Fill(l, same >= 0 ? same : keep);
        }
        void Texts()
        {
            Row p = Recipe; if (p == null) { V.Write("EditPrescriptionInfo", "还没有这一类图谱。商店和剧情里可以得到。"); V.Write("EditPrescriptionAttr", ""); V.Write("EditEquipmentInfo", ""); V.Write("EditEquipmentAttr", ""); return; } V.Write("EditPrescriptionInfo", Ui.Rich(p.S("PRA_DESCRIPTION"))); var b = new StringBuilder(); if (_type == 0) { Row e = P.Forge.RowOf(p.I("PRA_PRODUCT_ID")); if (e != null) b.Append(GameWindow.Describe(CombatStats.Read(e.Table, e.Cells))).Append('\n'); } else b.Append(Ui.Rich(p.S("PRA_PROPERTY"))).Append('\n');
            foreach (KeyValuePair<int, int> m in Forge.Materials(p)) { int have = P.Forge.Have(m.Key); b.Append(have < m.Value ? "<color=#b01000>" : "").Append(G.ItemName(m.Key)).Append(' ').Append(have).Append('/').Append(m.Value).Append(have < m.Value ? "</color>" : "").Append("　"); } if (_type == 1) b.Append("\n需要潜力 ").Append(p.I("PRA_NEED_POTENTIAL")); if (_type == 2) b.Append("\n需要灵蕴 ").Append(p.I("PRA_NEED_MAGIC")); if (_shop) b.Append("\n工钱 ").Append(Forge.Fee).Append(" 文，现有 ").Append(G.State.Money); V.Write("EditPrescriptionAttr", b.ToString());
            if (!Left) return; int id = Piece.Id; if (id == 0) { V.Write("EditEquipmentInfo", _type == 0 ? "没有这张图谱要用的装备。" : "没有适合的装备。"); V.Write("EditEquipmentAttr", ""); return; } Row r = P.Forge.RowOf(id); V.Write("EditEquipmentInfo", Ui.Rich(r.S("EA_DESCRIPTION"))); CombatStats now = P.Forge.Stats(id); string s = GameWindow.Describe(now); if (_type == 0) { V.Write("EditEquipmentAttr", s + (Piece.Worn ? $"\n{Names[Piece.Who]}正穿着它，熔铸后换上新的" : "") + "\n这件会作为材料用掉"); return; }
            if (_type == 1) { CombatStats then = now.Copy(); Forge.Improve(then, p); s = $"现在：{s}\n之后：{GameWindow.Describe(then)}\n潜力 {P.Forge.Potential(id)}，成功机会 {Forge.Chance(P.Forge.Potential(id) - p.I("PRA_NEED_POTENTIAL"))}%"; } else { Row was = P.Forge.Enchantment(id); s += "\n现有注灵：" + (was == null ? "无" : Ui.Rich(was.S("PRA_NAME"))); } V.Write("EditEquipmentAttr", s);
        }
        string Why(ForgeState s, Row p, int id) { switch (s) { case ForgeState.NoMoney: return G.Say(45, "金钱不足"); case ForgeState.NoMaterial: return G.Say(59, "材料不足"); case ForgeState.NoTarget: return "请先选择装备"; case ForgeState.NoPotential: return G.Say(190, "潜力小于1，无法再进行锻冶"); case ForgeState.NoCapacity: return G.Say(61, "%s的灵蕴不足", G.ItemName(id)); case ForgeState.SameSkill: return G.Say(204, "%s已经有此注灵效果了", G.ItemName(id)); case ForgeState.Full: return G.Say(117, "您已经有太多%s了", G.ItemName(id != 0 ? id : p.I("PRA_PRODUCT_ID"))); default: return G.Say(111, "目前无法使用"); } }
        /// The questions of the original; the smith names the price, the own tools do not.
        string Question(Row p, int id)
        {
            string piece = id == 0 ? "" : G.ItemName(id); if (_type == 0) return _shop ? G.Say(91, "确定花费80文钱进行熔铸？") : G.Say(50, "是否要熔铸%s？", G.ItemName(p.I("PRA_PRODUCT_ID")));
            if (_type == 1) { bool risky = Forge.Chance(P.Forge.Potential(id) - p.I("PRA_NEED_POTENTIAL")) < 100; return risky ? _shop ? G.Say(93, "锻冶需80文钱，%s潜力不足，锻冶可能损毁装备", piece) : G.Say(55, "确定要锻冶吗？%s潜力不足，锻冶可能失败", piece) : _shop ? G.Say(92, "确定花费80文钱进行锻冶？") : G.Say(54, "是否要对%s锻冶？", piece); }
            Row was = P.Forge.Skill(id) == 0 ? null : P.Forge.Enchantment(id); return was != null ? _shop ? G.Say(95, "注灵需80文钱，%s的%s将被替代", piece, Ui.Rich(was.S("PRA_NAME"))) : G.Say(62, "确定要替换掉%s原有的注灵效果吗？", piece) : _shop ? G.Say(94, "确定花费80文钱进行注灵？") : G.Say(60, "是否要对%s注灵？", piece);
        }
        void Work()
        {
            Row p = Recipe; if (p == null) return; Forge.Spot at = Left ? Piece : default; int id = _type == 0 ? 0 : at.Id; ForgeState s = P.Forge.Check(p, at, _shop); if (s != ForgeState.Ready) { Ui.Heard("wa05"); Ui.Toast(Why(s, p, id), 1.5f); return; }
            Ui.Ask(Question(p, id), 0); G.MenuDone(i => { if (i != 0) return; int made = P.Forge.Use(p, at, _shop, out int piece); if (_type != 0) _worked = new Forge.Spot(piece, at.Who, at.Slot); G.Sound.Effect(made == 0 ? "wa09a" : "wa09", 1); Ui.Toast(made == 0 ? G.Say(56, "锻冶失败") : _type == 0 ? G.Say(51, "熔铸%s成功！", G.ItemName(made)) : _type == 1 ? G.Say(57, "对%s锻冶成功！", G.ItemName(piece)) : G.Say(63, "对%s注灵成功！", G.ItemName(piece)), 2); Recipes(_recipe.Selected); });
        }
        public bool Back() { if (_right) return false; _right = true; return true; }
        public void Tick(Controls c) { if (_recipe == null) return; if (c.Extra) { Page(_type + 1); return; } if (Left && (c.Left || c.Right)) { _right = c.Right; return; } ListView l = _right ? _recipe : _piece; if (c.Up) l.Move(-1); if (c.Down) l.Move(1); if (c.Confirm) l.Confirm(); }
    }

    /// The smith in a town: same panel, but it costs a fee.
    public sealed class SmithWindow : GameWindow
    {
        /* the original puts the bar on the right, the leaves on the left and the board with the money and the time around it, as around its system pages */ ForgePanel _f; GameInfo _info; protected override bool Placed => true; protected override void Build() { LayoutView f = LayoutView.Open(Ui, Stage, "frameToolbar"); f?.Click("btnClose", Close); LayoutView.Open(Ui, Stage, "decorator"); LayoutView v = LayoutView.Open(Ui, Stage, "SmithWindow"); if (v == null) { Close(); return; } _info = new GameInfo(this, G, Stage, () => 9); _f = new ForgePanel(this, G, v, true); } void Update() => _info?.Tick(); public override void Tick(Controls c) { if (c.Cancel || c.Menu) { if (_f == null || !_f.Back()) Close(); } else _f?.Tick(c); }
    }

    /// A handle on a bar; the layouts name the place, the drawing is done here.
    public sealed class Slide
    {
        readonly RectTransform _knob; readonly float _w; readonly Action<float, bool> _set; float _value;
        public Slide(Ui ui, RectTransform at, float value, Action<float> set) : this(ui, at, value, (v, final) => { if (final) set(v); }) { }
        public Slide(Ui ui, RectTransform at, float value, Action<float, bool> set)
        {
            _set = set; _value = Mathf.Clamp01(value); if (at == null) return; _w = at.sizeDelta.x; Sprite bar = Atlas.Get("gy0", "tuodongtiao"), knob = Atlas.Get("gy0", "huakuai"); var b = ui.Picture(at, bar, 0, 0, _w, at.sizeDelta.y); if (bar == null) b.color = new Color(0.4f, 0.3f, 0.2f, 0.6f); b.raycastTarget = true; _knob = ui.Picture(at, knob, 0, 0, 25, at.sizeDelta.y).rectTransform; Show(_value);
            var p = b.gameObject.AddComponent<PressArea>();
            void To(UnityEngine.EventSystems.PointerEventData e, bool final)
            {
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(at, e.position, e.pressEventCamera, out Vector2 v)) return;
                float k = Mathf.Clamp01((v.x - 12) / (_w - 25)); bool changed = Mathf.Abs(k - _value) > 0.0005f; Show(k);
                if (final || changed) _set(k, final);
            }
            p.Down = e => { if (RectTransformUtility.ScreenPointToLocalPointInRectangle(at, e.position, e.pressEventCamera, out Vector2 v)) { float k = Mathf.Clamp01((v.x - 12) / (_w - 25)); Show(k); _value = k; _set(k, false); } };
            p.Drag = e => To(e, false); p.Up = e => To(e, true);
        }
        public void Show(float k) { _value = Mathf.Clamp01(k); if (_knob != null) _knob.anchoredPosition = new Vector2(_value * (_w - 25), 0); }
    }

    /// Settings of this device, not of a save.
    public static class Options
    {
        /* a test run keeps its own */ public static readonly string Root = Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") is int i && i >= 0 && i + 1 < Environment.GetCommandLineArgs().Length ? "pal4test-" + System.IO.Path.GetFileName(Environment.GetCommandLineArgs()[i + 1]) + "." : "pal4.";
        static readonly Dictionary<string, int> _ints = new Dictionary<string, int>(); static readonly Dictionary<string, float> _floats = new Dictionary<string, float>();
        public static void ClearCache() { _ints.Clear(); _floats.Clear(); }
        static int I(string k, int d) { if (!_ints.TryGetValue(k, out int v)) _ints[k] = v = PlayerPrefs.GetInt(Root + k, d); return v; }
        static void I(string k, int v, bool _) { _ints[k] = v; PlayerPrefs.SetInt(Root + k, v); PlayerPrefs.Save(); }
        static float F(string k, float d) { if (!_floats.TryGetValue(k, out float v)) _floats[k] = v = PlayerPrefs.GetFloat(Root + k, d); return v; }
        static void F(string k, float v, bool save) { _floats[k] = v; if (!save) return; PlayerPrefs.SetFloat(Root + k, v); PlayerPrefs.Save(); }
        public static float Music { get => F("music", 0.7f); set => F("music", value, true); } public static float Sound { get => F("sound", 1); set => F("sound", value, true); }
        public static void SetMusic(float value, bool save) => F("music", Mathf.Clamp01(value), save);
        public static void SetSound(float value, bool save) => F("sound", Mathf.Clamp01(value), save);
        public static void SetTurnSpeed(float value, bool save) => F("turn", Mathf.Clamp(value, 0.5f, 2), save);
        /// Whose health bars are drawn over their heads in battle: 1 the party, 2 the enemies, 3 everyone.
        public static int Bars { get => I("bars", 3); set => I("bars", value, true); }
        /// The quick fight in a small window, for monsters met in the field: 1 always, 2 never, 3 ask. Fights of the story are always played out.
        public static int Auto { get => I("auto", 2); set => I("auto", value, true); }
        static bool B(string k, bool d) => I(k, d ? 1 : 0) != 0; static void B(string k, bool v, bool _) => I(k, v ? 1 : 0, true);
        // ---- picture
        public static Scaling Method { get => (Scaling)I("scaling", 1); set => I("scaling", (int)value, true); } public static Sharpness Sharp { get => (Sharpness)I("sharpness", 1); set => I("sharpness", (int)value, true); } public static float Scale { get => F("scale", 0.75f); set => F("scale", value, true); }
        public static bool VSync { get => B("vsync", true); set => B("vsync", value, true); } /* 0: as the screen */ public static int Rate { get => I("rate", 0); set => I("rate", value, true); }
        /* telephones: a little less fine while the pace is not reached */ public static bool Eased { get => B("eased", true); set => B("eased", value, true); }
        public static bool Enhanced { get => B("enhanced", true); set => B("enhanced", value, true); } public static bool Occlusion { get => B("occlusion", !Application.isMobilePlatform); set => B("occlusion", value, true); } public static bool Contact { get => B("contact", !Application.isMobilePlatform); set => B("contact", value, true); } public static bool Water { get => B("water", !Application.isMobilePlatform); set => B("water", value, true); } /* falls, brooks and rivers worked out as a fluid */ public static bool Fluid { get => B("fluid", !Application.isMobilePlatform); set => B("fluid", value, true); } public static bool Fire { get => B("fire", !Application.isMobilePlatform); set => B("fire", value, true); } /* off until somebody wants it */ public static Blur Lens { get => (Blur)Mathf.Clamp(I("lens", 0), 0, 2); set => I("lens", (int)value, true); } /* what lights out of focus look like, whether they turn around the middle, dark corners, and the same in fights */ public static Opening LensShape { get => (Opening)Mathf.Clamp(I("lensshape", 0), 0, 3); set => I("lensshape", (int)value, true); } public static bool Swirl { get => B("lensswirl", false); set => B("lensswirl", value, true); } public static bool Vignette { get => B("lensdark", false); set => B("lensdark", value, true); } public static bool LensFight { get => B("lensfight", true); set => B("lensfight", value, true); } public static bool Sun { get => B("sun", !Application.isMobilePlatform); set => B("sun", value, true); } /* what the light of spells and weapons does in the lens */ public static bool Glare { get => B("glare", !Application.isMobilePlatform); set => B("glare", value, true); } public static bool Prints { get => B("prints", !Application.isMobilePlatform); set => B("prints", value, true); }
        /* people: hair of single strands, and what their clothes are made of */ public static bool Hair { get => B("hair", !Application.isMobilePlatform); set => B("hair", value, true); } public static bool Attire { get => B("attire", !Application.isMobilePlatform); set => B("attire", value, true); }
        /* the party: sharper pictures, rounder bodies, skin and eyes in a light of their own, and what moves by itself */ public static bool HeroSkin { get => B("heroskin", !Application.isMobilePlatform); set => B("heroskin", value, true); } public static bool HeroShape { get => B("heroshape", !Application.isMobilePlatform); set => B("heroshape", value, true); } public static bool HeroLight { get => B("herolight", !Application.isMobilePlatform); set => B("herolight", value, true); } public static bool HeroLife { get => B("herolife", !Application.isMobilePlatform); set => B("herolife", value, true); } public static bool HeroAny { get => HeroSkin || HeroShape || HeroLight || HeroLife; set => HeroSkin = HeroShape = HeroLight = HeroLife = value; }
        /* rain, snow, mist and sand that come and go by themselves */ public static bool Weather { get => B("weather", true); set => B("weather", value, true); }
        /* how sharp slanted surfaces stay in the distance: 1 off, else 2 to 16 */ public static int Slant { get => Mathf.Clamp(I("slant", Visuals.Thrifty ? 2 : 4), 1, 16); set => I("slant", value, true); }
        // ---- controls
        public static float TurnSpeed { get => Mathf.Clamp(F("turn", 1), 0.5f, 2); set => F("turn", value, true); } /* 0 by the device in use, 1 keys and mouse, 2 gamepad, 3 touch */ public static int Prompts { get => Mathf.Clamp(I("prompts", 0), 0, 3); set => I("prompts", value, true); } public static bool Rumble { get => B("rumble", true); set => B("rumble", value, true); } /* 0 nothing, 1 the frames, 2 more */ public static int Info { get => Mathf.Clamp(I("info", 1), 0, 2); set => I("info", value, true); }
        /* the buttons on the picture stay while a pad is in use */ public static bool TouchAlways { get => B("touchalways", false); set => B("touchalways", value, true); }
        /* the view turns behind whoever walks with the left thumb: 0 never, 1 slowly, 2, 3 fast */ public static int Trail { get => Mathf.Clamp(I("trail", 2), 0, 3); set => I("trail", value, true); }
        /* the ring under the left thumb: whoever walks with it needs not see it */ public static bool Stick { get => B("stick", false); set => B("stick", value, true); }
        // ---- sizes: 0 small, 1 middle, 2 large
        public static readonly string[] Sizes = { "小", "中", "大" }; public static int Buttons { get => Mathf.Clamp(I("buttons", 1), 0, 2); set => I("buttons", value, true); } public static float ButtonScale => Buttons == 0 ? 0.8f : Buttons == 1 ? 1 : 1.25f;
        /* small is the size of the original */ public static int Letters { get => Mathf.Clamp(I("letters", Application.isMobilePlatform ? 1 : 0), 0, 2); set => I("letters", value, true); } public static float LetterScale => Letters == 0 ? 1 : Letters == 1 ? 1.2f : 1.4f;
        // ---- story
        public static bool AutoStory { get => B("autostory", false); set => B("autostory", value, true); } public static bool HoldSkip { get => B("holdskip", true); set => B("holdskip", value, true); } public static float StorySpeed { get => Mathf.Clamp(F("storyspeed", 1), 1, 10); set => F("storyspeed", value, true); }
        /* the music gives way to the voices */ public static bool Duck { get => B("duck", true); set => B("duck", value, true); } /* 0 above in the middle, 1 above left, 2 above right, 3 below in the middle, 4 below left, 5 below right */ public static int InfoAt { get => Mathf.Clamp(I("infoat", 0), 0, 5); set => I("infoat", value, true); }
        // ---- new versions: whether the start looks for one, and whether a mirror of GitHub is asked
        public static bool UpdateCheck { get => B("updatecheck", true); set => B("updatecheck", value, true); } /* fetch it without asking */ public static bool UpdateAuto { get => B("updateauto", false); set => B("updateauto", value, true); } public static bool Mirror { get => B("updatemirror", true); set => B("updatemirror", value, true); }
        public static bool Near { get => I("near", 0) != 0; set => I("near", value ? 1 : 0, true); } public static bool Hints { get => I("hints", 1) != 0; set => I("hints", value ? 1 : 0, true); }
    }
}
