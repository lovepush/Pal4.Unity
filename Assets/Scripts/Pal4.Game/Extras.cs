// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Window behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
// Layouts, pictures, names and texts come from the player's own data at run time.

using System;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// A text that is longer than its frame: wheel, finger, or the up and down keys.
    public sealed class ScrollText : MonoBehaviour, IDragHandler, IScrollHandler
    {
        RectTransform _page; Text _text; float _top, _high, _view;
        public static ScrollText On(Ui ui, RectTransform frame, int size, Color color)
        {
            if (frame == null) return null; Vector2 s = frame.sizeDelta; RectTransform v = Ui.Box("scroll", frame); Ui.Place(v, 0, 0, s.x, s.y); v.gameObject.AddComponent<RectMask2D>(); var hit = v.gameObject.AddComponent<UnityEngine.UI.Image>(); hit.color = Color.clear;
            var t = v.gameObject.AddComponent<ScrollText>(); t._text = ui.Label(v, 4, 0, s.x - 8, 10, size, TextAnchor.UpperLeft); Destroy(t._text.GetComponent<Shadow>()); t._text.color = color; t._text.lineSpacing = 1.12f; t._page = t._text.rectTransform; t._view = s.y; return t;
        }
        public void Set(string text) { _text.text = Ui.Rich((text ?? "").Replace("\r", "").Trim('\n')); _high = _text.preferredHeight + 6; _page.sizeDelta = new Vector2(_page.sizeDelta.x, _high); _top = 0; Move(0); }
        public void Move(float d) { _top = Mathf.Clamp(_top + d, 0, Mathf.Max(0, _high - _view)); _page.anchoredPosition = new Vector2(4, _top); }
        public void OnDrag(PointerEventData e) => Move(e.delta.y * Ui.Unit); public void OnScroll(PointerEventData e) => Move(-e.scrollDelta.y * 40);
        public void Steer(Controls c) { if (Mathf.Abs(c.Move.y) > 0.2f) Move(-c.Move.y * 320 * Time.unscaledDeltaTime); }
    }

    // ==== shops

    /// What a shop has on offer and what it takes back, by shopdb.db and the story progress.
    public sealed class Stock
    {
        public sealed class Ware { public int Id, Kind, Page, Price; public string Name; public Row Row; }
        static GameDatabase _shops; readonly Main _g; readonly string _shop; public readonly bool[] Kinds = new bool[3]; public readonly bool Smith; public static readonly int[] Pages = { 7, 4, 3 };
        public Stock(Main g, string shop)
        {
            _g = g; _shop = shop; _shops ??= new GameDatabase(GameData.Read("database.cpk", "shopdb.db")); foreach (object[] r in Goods()) { int k = Num(r, "GOODS_TYPE"); if (k >= 0 && k < 3) Kinds[k] = true; }
            GameDatabase.Table t = _shops.Tables["ShopProperty"]; foreach (object[] r in t.Rows) if (t.Get(r, "ID") as string == shop) Smith = Convert.ToInt32(t.Get(r, "TYPE")) == 0;
        }
        static int Num(object[] r, string f) => Convert.ToInt32(_shops.Tables["Good"].Get(r, f)); IEnumerable<object[]> Goods() => _shops.Tables["Good"].Rows.Where(r => _shops.Tables["Good"].Get(r, "SHOP_ID") as string == _shop);
        Ware Of(int kind, int id) { Row r = kind == 0 ? _g.Party.Forge.RowOf(id) : _g.Party.Tables.Find(kind == 1 ? "Property" : "Prescription", id); if (r == null) return null; string p = kind == 0 ? "EA_" : kind == 1 ? "PA_" : "PRA_"; return new Ware { Id = id, Kind = kind, Page = r.I("TYPE"), Name = kind == 2 ? Ui.Rich(r.S("PRA_NAME")) : _g.ItemName(id), Price = r.I(p + "PRICE"), Row = r }; }
        public List<Ware> Buy(int kind)
        {
            var l = new List<Ware>(); foreach (object[] r in Goods()) { if (Num(r, "GOODS_TYPE") != kind) continue; int at = Num(r, "OPEN_CONDITION"); if (at < 0 || at > 37 || _g.State.Shared[at == 0 ? 0 : at + 10] < Num(r, "OPEN_NUM")) continue; Ware w = Of(kind, Num(r, "GOODS_ID")); if (w != null) l.Add(w); } return l;
        }
        /// Things of the story cannot be sold. A quarter of the price is paid.
        public List<Ware> Sell(int kind)
        {
            var l = new List<Ware>(); foreach (Flag f in _g.State.Items) { if (f.Value <= 0) continue; int id = int.Parse(f.Key); Row r = _g.Party.Tables.Find("Property", id); if (r != null != (kind == 1) || r != null && r.I("CANDROP") == 0) continue; Ware w = Of(kind, id); if (w == null) continue; w.Price /= 4; l.Add(w); } return l;
        }
    }

    /// The shopkeeper's menu.
    public sealed class ShopWindow : GameWindow
    {
        public string Id = "", Quest = ""; public Action<string> Errand; public Stock Stock { get; private set; } LayoutView _v; protected override float Dim => 0.15f;
        protected override void Build()
        {
            Stock = new Stock(G, Id); _v = LayoutView.Open(Ui, Stage, "TradeSelectWindow"); if (_v == null) { Close(); return; }
            Item("BtnBuyEquip", 147, Stock.Kinds[0], () => Trade(0, true)); Item("BtnSellEquip", 148, Stock.Kinds[0], () => Trade(0, false)); Item("BtnBuyProp", 145, Stock.Kinds[1], () => Trade(1, true)); Item("BtnSellProp", 146, Stock.Kinds[1], () => Trade(1, false)); Item("BtnBuyDescription", 149, Stock.Kinds[2], () => Trade(2, true));
            Item("BtnSmith", 258, Stock.Smith && G.Granted(15), () => { gameObject.SetActive(false); Open<SmithWindow>(G, null, Back); }); Item("BtnTask", 189, Quest.Length > 0, () => { string q = Quest; Action<string> e = Errand; Close(); e?.Invoke(q); }); Item("BtnExit", 30, true, Close); _v.Focus = _v.Buttons.First(b => b.Value.interactable).Key;
        }
        void Item(string button, int text, bool on, Action a) { _v.Write(button, Ui.Rich(G.Text("GameString", text) ?? ""), on ? new Color(0.03f, 0.1f, 0.2f) : new Color(1, 1, 1, 0.35f)); _v.Enable(button, on); _v.Click(button, a); }
        void Back() { if (this != null) gameObject.SetActive(true); }
        public TradeWindow Trade(int kind, bool buying) { G.Tune.Special("p37"); gameObject.SetActive(false); return Open<TradeWindow>(G, w => { w.Stock = Stock; w.Kind = kind; w.Buying = buying; }, Back); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) Close(); else _v.Steer(c); }
    }

    /// Buying and selling. Medicines and materials are counted into a basket, everything else goes piece by piece.
    public sealed class TradeWindow : GameWindow
    {
        static readonly string[][] Caption = { new[] { "jian", "shuangjian", "qing", "toubufanju", "shengtifangju", "zhubufangju", "peidaia" }, new[] { "huifu", "gongjiwupin", "fuzhuwuping", "cailiao" }, new[] { "rongzhutupu", "duanyetupu", "zhulingtupu" } }, Side = { new[] { "wuqi", "wuqi", "wuqi", "toubu", "shenti", "zhubu", "peidai" }, new[] { "zi", "zi1", "zi2", "zi3" }, new[] { "rongzhu", "duanye", "zhuling" } };
        static readonly int[] Panel = { 1, 2, 4, 3 }; public Stock Stock; public int Kind; public bool Buying = true; int _page; LayoutView _v; public ListView List { get; private set; } protected override bool Placed => true; List<Stock.Ware> _all; readonly Dictionary<int, int> _basket = new Dictionary<int, int>();
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, "TradeWindow"); if (_v == null || !_v.Lists.TryGetValue("List", out ListView l)) { Close(); return; } List = l; Edges.Of(_v).Keep(_v.At("ImgType"), "l"); _v.On("daoju", Kind != 0); _v.On("WindowRoleState", Kind == 0); _v.On("StaticSell", !Buying); _v.On("StaticBuy", Buying); _v.On("ImgGoodsType", false);
            _v.Click("BtnClose", Close); _v.Click("BtnCancel", Close); _v.Click("BtnOk", Deal); _v.Click("BtnLeftArrow", () => Turn(-1)); _v.Click("BtnRightArrow", () => Turn(1)); _v.Click("BtnHelp", () => Open<HelpWindow>(G, w => w.Topic = Kind == 2 ? 9 : 8));
             l.Change = i => Info(); l.Pick = i => { if (Kind != 1) Deal(); else if (Total() > 0 && Count(l.Current) > 0) Deal(); else Spin(1); };
            for (int p = 0; p < 4; p++) { bool on = G.State.Team[p]; _v.On("ImageRole" + Panel[p], on); if (on) _v.Image("ImageRole" + Panel[p], G.Look(p, BattleView.Heads[p] + "bb")); _v.On("Icon" + Panel[p], on); } _all = Buying ? Stock.Buy(Kind) : Stock.Sell(Kind); _page = Mathf.Max(0, Enumerable.Range(0, Stock.Pages[Kind]).FirstOrDefault(n => _all.Any(w => w.Page == n))); Fill(0);
        }
        void Turn(int d) { if (_all.Count == 0) return; int n = Stock.Pages[Kind]; for (int i = 0; i < n; i++) { _page = (_page + d + n) % n; if (_all.Any(w => w.Page == _page)) break; } _basket.Clear(); Fill(0); }
        int Count(ListView.Row r) => r != null && _basket.TryGetValue(((Stock.Ware)r.Tag).Id, out int n) ? n : 0;
        int Room(Stock.Ware w) => Buying ? w.Kind == 2 ? 1 - Mathf.Clamp(G.State.Get("recipe/" + w.Id, 0), 0, 1) : 99 - P.Count(w.Id) : P.Count(w.Id);
        public int Total() { if (Kind != 1) return List.Current == null ? 0 : ((Stock.Ware)List.Current.Tag).Price; int s = 0; foreach (Stock.Ware w in _all) if (_basket.TryGetValue(w.Id, out int n)) s += n * w.Price; return s; }
        string Need(Row r) { int best = 0; for (int p = 0; p < 4; p++) { int n = P.NeedLevel(p, r); if (n > 0 && (best == 0 || n < best)) best = n; } return best > 0 ? best.ToString() : "—"; }
        string Second(Stock.Ware w) { if (w.Kind == 0) return Need(w.Row); return (w.Page == 1 ? w.Row.I("PRA_NEED_POTENTIAL") : w.Row.I("PRA_NEED_MAGIC")).ToString(); }
        void Fill(int at)
        {
            const string name0 = "mingcheng|名称", price = "jiage|价格", level = "dengji|等级"; bool made = Kind == 2 && _page == 0; List.Widths = Kind == 1 ? new[] { 0.38f, 0.2f, 0.15f, 0.17f } : made ? new[] { 0.36f, 0.22f, 0.14f, 0.17f } : Kind == 2 ? new[] { 0.4f, 0.3f, 0.2f } : new[] { 0.45f, 0.25f, 0.2f }; List.Header = Kind == 1 ? new[] { name0, "shuliang|数量", "cunliang|存量", price } : made ? new[] { name0, "leibie|类别", level, price } : Kind == 2 ? new[] { name0, _page == 1 ? "xuyaoqianli|需要潜力" : "xuyaolingxu|需要灵蕴", price } : new[] { name0, level, price };
            _v.Image("StaticGoodsType", Atlas.Get("zi0", Caption[Kind][_page])); _v.Image("ImgType", Atlas.Get("zi0", Side[Kind][_page])); var l = new List<ListView.Row>(); foreach (Stock.Ware w in _all) { if (w.Page != _page || !Buying && P.Count(w.Id) <= 0) continue; bool can = Room(w) > 0 && (!Buying || G.State.Money >= w.Price); _basket.TryGetValue(w.Id, out int n); string name = w.Name + (Kind == 0 && !Buying && P.Count(w.Id) > 1 ? "×" + P.Count(w.Id) : ""); l.Add(new ListView.Row { Tag = w, Usable = can, Cells = Kind == 1 ? new[] { name, n.ToString(), P.Count(w.Id).ToString(), w.Price.ToString() } : made ? new[] { name, ForgePanel.Sort(P, w.Row), ForgePanel.Level(P, w.Row), w.Price.ToString() } : new[] { name, Second(w), w.Price.ToString() }, Spin = Kind == 1 ? d => Spin(d) : (Action<int>)null }); }
            List.Fill(l, at); if (l.Count == 0) Info();
        }
        /// Changes the number of the chosen row.
        public void Spin(int d) { if (Kind != 1 || List.Current == null) return; var w = (Stock.Ware)List.Current.Tag; _basket.TryGetValue(w.Id, out int n); int most = Room(w); if (Buying && w.Price > 0) most = Mathf.Min(most, (G.State.Money - Total()) / w.Price + n); _basket[w.Id] = Mathf.Clamp(n + d, 0, Mathf.Max(0, most)); Fill(List.Selected); }
        void Info()
        {
            Stock.Ware w = List.Current?.Tag as Stock.Ware; string about = "", more = ""; if (w == null) about = Buying ? "现在没有这一类货物。" : "行囊里没有能卖的东西。"; else if (w.Kind == 0) EquipText(w.Id, out about, out more); else { string k = w.Kind == 1 ? "PA_" : "PRA_"; about = Ui.Rich(w.Row.S(k + "DESCRIPTION")); more = Ui.Rich(w.Row.S(k + "PROPERTY")); if (w.Kind == 2) more = (w.Page == 0 ? Product(w.Row) + "\n" : more + "\n") + string.Join("　", Forge.Materials(w.Row).Select(m => $"{G.ItemName(m.Key)} {P.Forge.Have(m.Key)}/{m.Value}")); }
            Display(w?.Row); _v.Write("EditDescription", about); _v.Write("EditProp", more); _v.Write("StaticNeedMoney", Total().ToString(), Color.black); _v.Write("StaticMoney", G.State.Money.ToString(), Color.black); if (Kind != 0) return;
            for (int p = 0; p < 4; p++) { if (!G.State.Team[p]) continue; int n = Panel[p]; /* made for this one, even if only for a later level */ int need = w == null ? 0 : P.NeedLevel(p, w.Row); bool fits = need > 0, early = fits && P.Level(p) < need; float[] a = Ten(P.Stats(p)), b = fits ? Ten(P.StatsWith(p, P.Into(p, w.Row), w.Id)) : a; string[] keys = { "Wu", "Fang", "Su", "Yun", "Ling" }; for (int i = 0; i < 5; i++) { float d = b[i] - a[i]; _v.Write("StaticRole" + keys[i] + n, !fits ? "—" : d == 0 ? "=" : d.ToString("+0;-0"), d > 0 ? new Color(0, 0.45f, 0.1f) : d < 0 ? new Color(0.75f, 0.05f, 0) : Color.black); } _v.Write("StaticLevel" + n, P.Level(p) + "级", early ? new Color(0.75f, 0.05f, 0) : Color.black); _v.Fade("ImageRole" + n, !fits ? 0.45f : early ? 0.75f : 1); }
        }
        string Product(Row r) { Row e = P.Forge.RowOf(r.I("PRA_PRODUCT_ID")); return e == null ? "" : e.S("EA_NAME") + "：" + Describe(CombatStats.Read(e.Table, e.Cells)); }
        void Deal()
        {
            Stock.Ware w = List.Current?.Tag as Stock.Ware; if (w == null) return; if (Kind == 1 && Total() == 0 && _basket.Values.All(n => n == 0)) { Say(Buying ? 118 : 119, Buying ? "您没有购买任何东西" : "您没有出售任何东西"); return; } if (Kind != 1 && Room(w) <= 0) { if (Kind == 2) Say(203, "您已经有这张图谱了"); else Say(117, "您已经有太多%s了", w.Name); return; } if (Buying && G.State.Money < Total()) { Say(45, "金钱不足"); return; }
            Ask(G.Text("GameString", 44) ?? "成交？", () => { int sum = Total(), sign = Buying ? 1 : -1; if (Kind == 1) { foreach (var b in _basket) if (b.Value > 0) G.State.Give(b.Key, sign * b.Value); _basket.Clear(); } else if (Kind == 2) G.State.Set("recipe/" + w.Id, 1); else G.State.Give(w.Id, sign); G.State.Money -= sign * sum; G.Sound.Effect("wa01", 1); Fill(List.Selected); });
        }
        public override void Tick(Controls c)
        {
            if (List == null) return; if (c.Cancel || c.Menu) { Close(); return; } if (c.Prev) Turn(-1); else if (c.Next) Turn(1); else if (c.Left || c.Right) { if (Kind == 1) Spin(c.Right ? 1 : -1); else Turn(c.Right ? 1 : -1); } else if (c.Extra && Kind == 1) Spin(10); if (c.Up) List.Move(-1); if (c.Down) List.Move(1); if (c.Confirm) List.Confirm();
        }
    }

    // ==== the map of the whole country

    public sealed class WorldMapWindow : GameWindow
    {
        public static readonly string[] Codes = { "M05", "Q05", "M15", "M03", "Q13", "M17", "M13", "Q09", "Q08", "Q01", "Q06", "M14", "Q03", "Q02", "M09", "Q07", "M11", "M02", "Q04", "M19", "Q10" }; LayoutView _v; RectTransform _role; Vector2 _at, _to; int _target = -1; float _clock; public Action<string> Arrived; protected override float Dim => 1;
        int State(int i) => G.State.Get("map/" + Codes[i], G.State.Get("map/" + Codes[i].ToLowerInvariant(), 0));
        /// Every place is shut until the script has said again which ones are open now. It never names one that has gone: 琼华派, once it has risen.
        public static void Shut(GameState s) { foreach (string c in Codes) foreach (string k in new[] { "map/" + c, "map/" + c.ToLowerInvariant() }) if (s.Get(k, 0) != 0) s.Set(k, 0); }
        Vector2 Middle(int i) { RectTransform r = _v.At("Btn" + (i + 1)); return new Vector2(r.anchoredPosition.x + r.sizeDelta.x / 2, -r.anchoredPosition.y + r.sizeDelta.y / 2); }
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, "WorldMap"); if (_v == null) { Close(); return; } Ground(); int here = Array.FindIndex(Codes, c => G.Scene != null && c.Equals(G.Scene.World, StringComparison.OrdinalIgnoreCase)), first = -1;
            for (int i = 0; i < Codes.Length; i++) { int n = i, s = State(i); _v.On("Btn" + (i + 1), s != 0); _v.Click("Btn" + (i + 1), () => Choose(n)); if (s == 1 && (first < 0 || i == here)) first = i; }
            _v.Front("ImgRole"); _role = _v.At("ImgRole"); _at = here >= 0 ? Middle(here) : new Vector2(112, 92); Show("youshangfly1"); if (_role != null) _role.gameObject.SetActive(here >= 0); if (first >= 0) _v.Focus = "Btn" + (first + 1);
        }
        /// Beside the map lies the same picture again, larger and dark.
        void Ground()
        {
            UnityEngine.UI.Image map = _v.GetComponentsInChildren<UnityEngine.UI.Image>().FirstOrDefault(i => i.sprite != null && i.rectTransform.sizeDelta.x >= 790); if (map == null) return; var i2 = Ui.Picture(Stage, map.sprite, 0, 0, 800, 600); i2.color = new Color(0.3f, 0.3f, 0.3f); RectTransform r = i2.rectTransform; r.SetAsFirstSibling(); r.pivot = r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; Edges.Of(_v).Then(s => { float k = Mathf.Max((800 + 2 * s.x) / 800, (600 + 2 * s.y) / 600); r.sizeDelta = new Vector2(800, 600) * k; i2.enabled = k > 1.001f; });
        }
        void Show(string picture) { _v.Image("ImgRole", Atlas.Get("8000", picture)); Ui.Place(_role, _at.x - 32, _at.y - 40, 64, 64); }
        internal void Choose(int i) { if (_target >= 0) return; if (State(i) != 1) { Say(246, "现在不可进入该场景"); return; } Ask(G.Text("GameString", 287 + i) ?? "去这里？", () => { _target = i; _to = Middle(i); _role.gameObject.SetActive(true); }); }
        public override void Tick(Controls c) { if (_v == null || _target >= 0) return; if ((c.Cancel || c.Menu) && Enumerable.Range(0, Codes.Length).All(i => State(i) != 1)) { Close(); return; } _v.Steer(c); }
        void Update()
        {
            if (_target < 0 || _v == null) return; Vector2 d = _to - _at; _clock += Time.deltaTime; float step = 190 * Time.deltaTime; if (d.magnitude <= step) { string code = Codes[_target]; Action<string> a = Arrived; Closed = null; Close(); a?.Invoke(code); return; }
            _at += d.normalized * step; Show((d.x < 0 ? "zuo" : "you") + (d.y < 0 ? "shang" : "xia") + "fly" + ((int)(_clock / 0.18f) % 2 + 1));
        }
        public int Usable() => Enumerable.Range(0, Codes.Length).Count(i => State(i) == 1);
    }

    // ==== board games

    /// Sliding blocks (with a clock) and channel tiles (with a number of moves).
    public sealed class PuzzleWindow : GameWindow
    {
        public bool Channel; public int Level; public bool Won { get; private set; } public Puzzle Game { get; private set; } LayoutView _v; RectTransform _board; float _cw, _ch, _over = -1, _tick; int _chosen = -1; Vector2Int _cursor; readonly Dictionary<int, RectTransform> _pieces = new Dictionary<int, RectTransform>(); RectTransform _mark; protected override float Dim => 0.8f;
        string GameText(int id, string other) => G.Text("GameString", id) ?? other;
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, Channel ? "jigsawWindow" : "puzzleWindow"); _board = _v?.At("StaticBoard"); if (_board == null || Level < 0 || Level >= Puzzle.Count(Channel)) { Debug.LogWarning($"no board game {Channel} {Level}"); Won = true; Close(); return; } Game = new Puzzle(Channel, Level); _cw = Channel ? 100 : 67; _ch = Channel ? 100 : 68; _v.Click("BtnClose", () => End(false)); if (!Channel) _v.Write("StaticText", Ui.Rich(GameText(234 + Level, "")), new Color(1, 0.95f, 0.8f));
            var hit = _board.GetComponent<UnityEngine.UI.Image>() ?? _board.gameObject.AddComponent<UnityEngine.UI.Image>(); if (hit.sprite == null) hit.color = Color.clear; hit.raycastTarget = true; _board.gameObject.AddComponent<PressArea>().Down = e => { if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_board, e.position, e.pressEventCamera, out Vector2 p)) Hold(Mathf.FloorToInt(p.x / _cw), Mathf.FloorToInt(-p.y / _ch)); }; _board.GetComponent<PressArea>().Drag = e => { if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_board, e.position, e.pressEventCamera, out Vector2 p)) Drag(Mathf.FloorToInt(p.x / _cw), Mathf.FloorToInt(-p.y / _ch)); };
            if (Channel) for (int i = 0; i < 2; i++) { int x = Game.Ends[i * 4], y = Game.Ends[i * 4 + 1], side = Game.Ends[i * 4 + 2], shift = Game.Ends[i * 4 + 3]; float far = shift == 1 ? 60 : shift == 2 ? 30 : 0; Vector2 at = new Vector2((x + 0.5f) * _cw, (y + 0.5f) * _ch) + (side == 0 ? new Vector2(0, -_ch / 2 - 14) : side == 1 ? new Vector2(0, _ch / 2 + 14) : side == 2 ? new Vector2(-_cw / 2 - 14, 0) : new Vector2(_cw / 2 + 14, 0)); if (far > 0) at += side < 2 ? new Vector2(shift == 1 ? 25 : -25, 0) : new Vector2(0, shift == 1 ? 25 : -25); Ui.Picture(_board, Atlas.Get("youshang0", new[] { "shang", "xia", "zuo", "you" }[Mathf.Clamp(side, 0, 3)]), at.x - 19, at.y - 19, 38, 38); }
            foreach (PuzzlePiece p in Game.Pieces) { string art = Channel ? p.Image : Art(p); RectTransform r = Ui.Picture(_board, Atlas.Get("youshang0", art), 0, 0, p.W * _cw, p.H * _ch).rectTransform; _pieces[p.Id] = r; if (!Channel) { Text t = Ui.Label(r, 0, 0, p.W * _cw, p.H * _ch, p.W * p.H > 2 ? 60 : 36, TextAnchor.MiddleCenter); Destroy(t.GetComponent<Shadow>()); t.color = p.Id == 7 ? new Color(0.6f, 0.05f, 0.02f) : new Color(0.12f, 0.07f, 0.03f); t.text = ((char)p.Glyph).ToString(); } }
            if (Channel) _mark = Ui.Picture(_board, Atlas.Get("youshang0", "xuanzhekuang2"), 0, 0, 102, 102).rectTransform; Draw();
        }
        static string Art(PuzzlePiece p) => p.W == 2 ? p.H == 2 ? "fang" : "heng" : p.H == 2 ? "shu" : "fangxiao";
        void Draw()
        {
            foreach (PuzzlePiece p in Game.Pieces) { RectTransform r = _pieces[p.Id]; Ui.Place(r, p.X * _cw, p.Y * _ch, p.W * _cw, p.H * _ch); if (!Channel) r.GetComponent<UnityEngine.UI.Image>().sprite = Atlas.Get("youshang0", Art(p) + (p.Id == _chosen ? "2" : p.X <= _cursor.x && _cursor.x < p.X + p.W && p.Y <= _cursor.y && _cursor.y < p.Y + p.H ? "3" : "")); }
            if (_mark != null) { PuzzlePiece c = Game.Find(_chosen); int x = c?.X ?? _cursor.x, y = c?.Y ?? _cursor.y; Ui.Place(_mark, x * _cw - 1, y * _ch - 1, 102, 102); _mark.GetComponent<UnityEngine.UI.Image>().sprite = Atlas.Get("youshang0", c != null ? "xuanzhekuang3" : "xuanzhekuang2"); } Clock();
        }
        void Clock() { int left = Channel ? Game.Moves : Mathf.CeilToInt(Game.Seconds); _v.Write("StaticStep", GameText(Channel ? 245 : 233, "%d").Replace("%d", left.ToString()), !Channel && left <= 10 ? Color.red : Channel ? Color.black : new Color(1, 0.95f, 0.8f)); }
        public void Touch(int x, int y) { if (_over >= 0) return; _cursor = new Vector2Int(Mathf.Clamp(x, 0, 3), Mathf.Clamp(y, 0, Game.Height - 1)); PuzzlePiece p = Game.At(x, y); if (p != null) _chosen = p.Id == _chosen ? -1 : p.Id; else if (_chosen >= 0) Done(Game.Towards(Game.Find(_chosen), x, y)); Draw(); }
        /* the piece under the finger, the cell from which it is pulled, and the last one that was tried */ int _pulled = -1; Vector2Int _grip, _tried;
        /// A press chooses as ever; whoever goes on with the finger down pulls the piece along, one cell after the other.
        public void Hold(int x, int y) { PuzzlePiece p = Game.At(x, y); _pulled = p == null ? -1 : p.Id; _grip = _tried = new Vector2Int(x, y); Touch(x, y); }
        public void Drag(int x, int y)
        {
            var at = new Vector2Int(x, y); if (_pulled < 0 || _over >= 0 || at == _tried) return; _tried = at; for (int guard = 0; guard < 8 && _grip != at && _over < 0; guard++)
            {
                PuzzlePiece p = Game.Find(_pulled); if (p == null) return; int dx = x - _grip.x, dy = y - _grip.y, wasX = p.X, wasY = p.Y; if (Mathf.Abs(dx) >= Mathf.Abs(dy)) { dx = Math.Sign(dx); dy = 0; } else { dx = 0; dy = Math.Sign(dy); } Push(_pulled, dx, dy); if (p.X == wasX && p.Y == wasY) return; _grip += new Vector2Int(p.X - wasX, p.Y - wasY);
            }
        }
        /// Moves the chosen piece by one cell.
        public void Push(int id, int dx, int dy) { if (_over >= 0) return; _chosen = id; Done(Game.Move(Game.Find(id), dx, dy)); Draw(); }
        void Done(PuzzleMove m) { if (m == PuzzleMove.Nothing) return; G.Sound.Effect(m == PuzzleMove.Done ? "wa26" : "wa27", 1); PuzzlePiece p = Game.Find(_chosen); if (p != null) _cursor = new Vector2Int(p.X, p.Y); if (Game.Won) End(true); else if (Game.Lost) End(false); }
        void End(bool won) { if (_over >= 0) return; Won = won; _over = 0; G.Sound.Effect(won ? "wa23" : "wa24", 1); Ui.Toast(Ui.Rich(GameText(won ? 261 : 262, won ? "成功" : "失败")), 3); }
        void Update() { if (Game == null) return; if (_over >= 0) { _over += Time.unscaledDeltaTime; if (_over > 3) { _over = -1000; Close(); } return; } if (Channel || Ui.MenuOpen) return; int was = Mathf.CeilToInt(Game.Seconds); Game.Pass(Time.deltaTime); int now = Mathf.CeilToInt(Game.Seconds); if (was == now) return; if (now <= 10 && now > 0) G.Sound.Effect("wa25", 1); Clock(); if (Game.Lost) End(false); }
        public override void Tick(Controls c)
        {
            if (Game == null || _over >= 0) return; int dx = (c.Right ? 1 : 0) - (c.Left ? 1 : 0), dy = (c.Down ? 1 : 0) - (c.Up ? 1 : 0); if (c.Menu || c.Cancel) { if (_chosen >= 0) { _chosen = -1; Draw(); } else Ask("放弃这一局？", () => End(false)); return; }
            if (c.Confirm) { PuzzlePiece p = Game.At(_cursor.x, _cursor.y); _chosen = _chosen >= 0 || p == null ? -1 : p.Id; Draw(); } else if (dx != 0 || dy != 0) { if (_chosen >= 0) Push(_chosen, dx, dx != 0 ? 0 : dy); else { PuzzlePiece at = Game.At(_cursor.x, _cursor.y); int x = _cursor.x, y = _cursor.y; do { x += dx; y += dx != 0 ? 0 : dy; } while (at != null && Game.At(x, y) == at); if (x >= 0 && x < 4 && y >= 0 && y < Game.Height) _cursor = new Vector2Int(x, y); Draw(); } }
        }
    }

    // ==== the title's side rooms

    /// Three rounds of questions. A round without a mistake is remembered on this device, and a new game gives a present for it. While a round is open the keys belong to its answers; Escape leads back to the choice of the round, and from there out of the window.
    public sealed class QuizWindow : GameWindow
    {
        static readonly string[] Tab = { "BtnHistory", "BtnStory", "BtnWorld" }; LayoutView _v; int _round, _at, _answer = 1, _right; bool _asks; List<Row> _all = new List<Row>(); public static bool Passed(int round) => PlayerPrefs.GetInt(Options.Root + "quiz." + round, 0) != 0; public int Right => _right; public int Left => _all.Count - _at; /* for the tests */ public int Now => _round; public int At => _at; public int Chosen => _answer; public bool Asks => _asks; internal LayoutView View => _v;
        /// The page that explains the rounds comes once on each device.
        internal static bool Told { get => PlayerPrefs.GetInt(Options.Root + "quiz.told", 0) != 0; set { PlayerPrefs.SetInt(Options.Root + "quiz.told", value ? 1 : 0); PlayerPrefs.Save(); } }
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, "PalTestWindow"); if (_v == null) { Close(); return; } for (int i = 0; i < 3; i++) { int n = i; /* the round that is open does not begin again */ _v.Click(Tab[i], () => { if (!_asks || n != _round) Begin(n); }); /* a press only chooses; the first answer is chosen already, so that a second press must not mean yes */ _v.Click("StaticAnswer" + (i + 1), () => Mark(n + 1)); } _v.Click("BtnOk", Answer); _v.Click("BtnClose", Close); Begin(0);
            string t = Options.Hints && !Told ? G.Text("Tutorial", 11) : null; if (string.IsNullOrEmpty(t)) return; Told = true; GameWindow.Open<TutorialWindow>(G, w => w.Words = t);
        }
        void Begin(int n) { _v.Focus = ""; for (int i = 0; i < 3; i++) _v.Glow(Tab[i], i == n); _round = n; _at = _right = 0; _asks = true; _all = P.Tables.All("GameQuestion").Where(r => r.I("WINDOW") == n + 1).ToList(); _v.On("PanelQuestion", true); Show(); }
        /// The choice of the round.
        void Back() { _asks = false; _v.On("PanelQuestion", false); for (int i = 0; i < 3; i++) _v.Glow(Tab[i], false); _v.Focus = Tab[_round]; }
        void Show() { Row q = _at < _all.Count ? _all[_at] : null; _v.Write("EditQuestion", q == null ? "" : Ui.Rich(q.S("QUESTION")) + $"\n\n（{_at + 1}/{_all.Count}）", Color.black); Mark(1); }
        void Mark(int n) { _answer = n; Row q = _at < _all.Count ? _all[_at] : null; for (int i = 1; i <= 3; i++) { string a = "StaticAnswer" + i; _v.Glow(a, i == n); Text t = _v.Label(a); if (t == null) continue; t.text = q == null ? "" : Ui.Rich(q.S("ANSWER_" + i)); t.color = Color.black; } }
        /// Takes the chosen answer. Nothing tells whether it was right before the round is over, as in the original; then one without a mistake is heard.
        public void Answer()
        {
            if (!_asks || _at >= _all.Count) return; if (_answer == _all[_at].I("RIGHT_ANSWER")) _right++; if (++_at < _all.Count) { Show(); return; } bool all = _right == _all.Count; if (all) { PlayerPrefs.SetInt(Options.Root + "quiz." + _round, 1); PlayerPrefs.Save(); G.Sound.Effect("WA23", 1); }
            Back(); Ui.Choose((G.Text("GameString", all ? 215 : 216) ?? "") + $"\n{_right}/{_all.Count}", new[] { "好" }, 0); Ui.Escape = 0; G.MenuDone(i => { });
        }
        public void Pick(int n) => Mark(Mathf.Clamp(n, 1, 3)); public int Solution => _at < _all.Count ? _all[_at].I("RIGHT_ANSWER") : 0;
        public override void Tick(Controls c)
        {
            int side = (c.Right || c.Next ? 1 : 0) - (c.Left || c.Prev ? 1 : 0), to = (_round + side + 3) % 3;
            if (!_asks) { if (c.Cancel || c.Menu) { Close(); return; } if (to != _round) { _round = to; _v.Focus = Tab[to]; } if (c.Confirm) Begin(_round); return; }
            /* no answer is lost by a touch of the stick: another round only while nothing is answered */ if (c.Cancel || c.Menu) { Back(); return; } if (_at == 0 && to != _round) { Begin(to); return; } if (c.Up) Mark(Mathf.Max(1, _answer - 1)); if (c.Down) Mark(Mathf.Min(3, _answer + 1)); if (c.Confirm) Answer();
        }
    }

    /// Films that the story has already shown, or the ten pictures.
    public sealed class GalleryWindow : GameWindow
    {
        public bool Films; LayoutView _v; List<Row> _all; int _at; public static bool Seen(int film) => (PlayerPrefs.GetInt(Options.Root + "films", 5) >> film & 1) != 0; /* one bit for each */ internal static int All => PlayerPrefs.GetInt(Options.Root + "films", 5); /* a save of the original brings what was seen there */ internal static void See(int films, bool many) { if ((All | films) == All) return; PlayerPrefs.SetInt(Options.Root + "films", All | films); PlayerPrefs.Save(); } public static void See(int film) { if (film < 0 || film > 30 || Seen(film)) return; PlayerPrefs.SetInt(Options.Root + "films", PlayerPrefs.GetInt(Options.Root + "films", 5) | 1 << film); PlayerPrefs.Save(); }
        protected override void Build()
        {
            _v = LayoutView.Open(Ui, Stage, Films ? "moviePreviewWindow" : "picturePreviewWindow"); if (_v == null) { Close(); return; } _v.Click("BtnClose", Close); _v.On("ImgSelectMask", false); _all = P.Tables.All("PreviewInfo").Where(r => r.I("ID") < 100 == Films).OrderBy(r => r.I("ID")).ToList();
            for (int i = 0; i < _all.Count; i++) { int n = i; RectTransform r = _v.At("Img" + (i + 1)); if (r == null) continue; if (Films) _v.Image("Img" + (i + 1), Atlas.Get("biaoti30", Seen(_all[i].I("ID")) ? _all[i].S("PREVIEW") : "nomovie")); foreach (var g in r.GetComponentsInChildren<UnityEngine.UI.Image>()) { g.raycastTarget = true; g.gameObject.AddComponent<PressArea>().Down = e => { Ui.Heard(_at == n ? "wa01" : "wa02"); if (_at == n) Show(); else Mark(n); }; } } Mark(0);
        }
        void Mark(int n) { _at = n; for (int i = 0; i < _all.Count; i++) { RectTransform r = _v.At("Img" + (i + 1)); if (r == null) continue; foreach (var g in r.GetComponentsInChildren<UnityEngine.UI.Image>()) if (g.sprite != null) g.color = i == n ? Color.white : new Color(0.55f, 0.55f, 0.55f); } if (n < _all.Count) _v.Write("StaticInfo", Films && !Seen(_all[n].I("ID")) ? "剧情到了这里才能看。" : Ui.Rich(_all[n].S("DESC")), Films ? new Color(0.88f, 0.93f, 1) : Color.black); }
        void Show() { if (_at >= _all.Count) return; Row r = _all[_at]; if (!Films) { Open<PictureWindow>(G, w => { w.All = _all; w.At = _at; }); return; } if (!Seen(r.I("ID"))) { Say("剧情到了这里才能看"); return; } string music = G.Sound.Music; G.Sound.PauseMusic(true); if (!G.PlayMovie(r.S("FILE"))) Say("影片放不出来"); else Ui.Frame = true; G.WhenMovieEnds(() => G.Sound.PauseMusic(false)); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) { Close(); return; } int wide = Films ? 4 : 5, n = _at + (c.Right ? 1 : 0) - (c.Left ? 1 : 0) + (c.Down ? wide : 0) - (c.Up ? wide : 0); if (n != _at && n >= 0 && n < _all.Count) Mark(n); if (c.Confirm) Show(); }
    }
    public sealed class PictureWindow : GameWindow
    {
        public List<Row> All; public int At; LayoutView _v; GameWindow _under; /* the backdrop is seen around the picture as around the small ones, which go away meanwhile */ public override void Close() { if (_under != null) _under.gameObject.SetActive(true); base.Close(); } protected override void Build() { int own = G.Windows.IndexOf(this); if (own > 0 && G.Windows[own - 1] is GalleryWindow g) { _under = g; g.gameObject.SetActive(false); } _v = LayoutView.Open(Ui, Stage, "PictureViewWindow"); if (_v == null) { Close(); return; } _v.Click("BtnClose", Close); _v.Click("BtnLeft", () => Turn(-1)); _v.Click("BtnRight", () => Turn(1)); Turn(0); }
        void Turn(int d) { At = (At + d + All.Count) % All.Count; Sprite s = Atlas.File("picture\\" + All[At].S("FILE")); if (s == null) Debug.LogWarning("picture missing " + All[At].S("FILE")); _v.Image("Image", s); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) Close(); else if (c.Left || c.Prev) Turn(-1); else if (c.Right || c.Next || c.Confirm) Turn(1); }
    }

    /// History, stories, world and swords of the series; or the staff and the addresses.
    public sealed class IntroductionWindow : GameWindow
    {
        static readonly string[] Tab = { "BtnHistory", "BtnStory", "BtnWorldview", "BtnSword" }; static readonly int[][] Pages = { new[] { 1, 2 }, new[] { 8, 9, 10, 11 }, new[] { 3, 4, 5, 6, 7 }, new[] { 12, 13, 14, 15, 16 }, new[] { 17, 18 } }; public bool Staff; int _tab, _sub; LayoutView _v; ScrollText _text;
        static readonly string[] Side = { "BtnCast", "BtnWebsite" };
        protected override void Build() { _v = LayoutView.Open(Ui, Stage, Staff ? "CastWindow" : "IntroductionWindow"); if (_v == null) { Close(); return; } _v.Click("BtnClose", Close); for (int i = 0; i < 2; i++) { int n = i; _v.Click(Side[i], () => Show(4, n)); } for (int i = 0; i < 4; i++) { int n = i; _v.On(Tab[i], !Staff); _v.Click(Tab[i], () => Show(n, 0)); } for (int i = 0; i < 5; i++) { int n = i; _v.Click("BtnSub" + (i + 1), () => Show(_tab, n)); } _text = ScrollText.On(Ui, _v.At("EditInfo"), 14, new Color(0.12f, 0.08f, 0.05f)); Show(Staff ? 4 : 0, 0); }
        void Show(int tab, int sub) { _tab = tab; _sub = sub; int[] l = Pages[tab]; for (int i = 0; i < 4; i++) _v.Glow(Tab[i], i == tab); for (int i = 0; i < 2; i++) _v.Glow(Side[i], i == sub); for (int i = 0; i < 5; i++) { string b = "BtnSub" + (i + 1); _v.On(b, i < l.Length); if (i >= l.Length) continue; _v.Write(b, P.Tables.Find("Introduction", l[i])?.S("NAME") ?? "", Color.black); _v.Glow(b, i == sub); } _text.Set(P.Tables.Find("Introduction", l[sub])?.S("INTRODUCTION")); }
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) { Close(); return; } int n = Pages[_tab].Length; if (c.Left) Show(_tab, (_sub + n - 1) % n); else if (c.Right) Show(_tab, (_sub + 1) % n); else if (!Staff && c.Prev) Show((_tab + 3) % 4, 0); else if (!Staff && c.Next) Show((_tab + 1) % 4, 0); _text.Steer(c); }
    }

    /// The game's own handbook.
    public sealed class HelpWindow : GameWindow
    {
        static readonly string[] Heads = { "标题画面", "场景", "人物", "物品", "装备", "仙术与特技", "任务", "战斗", "商店", "铸造" }; public int Topic = 1; LayoutView _v; ListView _head, _list; ScrollText _text; bool _right;
        protected override void Build() { _v = LayoutView.Open(Ui, Stage, "HelpWindow"); if (_v == null || !_v.Lists.TryGetValue("List1", out _head) || !_v.Lists.TryGetValue("List2", out _list)) { Close(); return; } _head.Widths = _list.Widths = new[] { 1f }; _v.On("ImgDisusedMask", false); _v.Click("BtnClose", Close); _text = ScrollText.On(Ui, _v.At("EditInfo"), 14, new Color(0.12f, 0.08f, 0.05f)); _head.Change = i => Fill(i); _head.Pick = i => _right = true; _list.Change = i => Tell(); _head.Fill(Heads.Select(h => new ListView.Row { Cells = new[] { h } }), Mathf.Clamp(Topic, 0, 9)); }
        void Fill(int n) { Topic = n; _list.Fill(P.Tables.All("HelpTips").Where(r => r.I("WINDOW") == n).Select(r => new ListView.Row { Cells = new[] { Ui.Rich(r.S("CLASS")).Trim('　') }, Tag = r })); }
        void Tell() => _text.Set(TouchWords.Of((_list.Current?.Tag as Row)?.S("TIPS")));
        public override void Tick(Controls c) { if (c.Cancel || c.Menu) { if (_right) _right = false; else Close(); return; } if (c.Left) _right = false; if (c.Right) _right = true; ListView l = _right ? _list : _head; if (c.Up) l.Move(-1); if (c.Down) l.Move(1); if (c.Confirm) _right = true; if (c.Zoom != 0) _text.Move(-c.Zoom * 40); }
    }

    /// One page of teaching on the original scroll.
    public sealed class TutorialWindow : GameWindow
    {
        public string Words = ""; ScrollText _t; protected override float Dim => 0.35f; protected override void Build() { LayoutView v = LayoutView.Open(Ui, Stage, "TutorialWindow"); if (v == null) { Close(); return; } v.Click("BtnOk", Close); _t = ScrollText.On(Ui, v.At("EditInfo"), 17, new Color(0.12f, 0.08f, 0.05f)); _t.Set(TouchWords.Of(Words)); }
        public override void Tick(Controls c) { if (c.Confirm || c.Cancel || c.Menu) Close(); else _t?.Steer(c); }
    }
}
