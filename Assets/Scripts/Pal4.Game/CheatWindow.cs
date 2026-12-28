// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// The box of the cheats. Players get one short page, developers ten with lists that can be searched.
    public sealed class CheatWindow : GameWindow
    {
        /// One line: a name, a few words, a value between two arrows or in a box to write in, and buttons.
        sealed class Line { public string Title, Hint = "", Value; public Action<int> Turn; public Action<string> Enter; public (string text, Action act)[] Do = new (string, Action)[0]; public bool? On; public bool Off; }
        public static readonly string[] Pages = { "常用", "队伍", "属性", "技能", "物品", "场景", "剧情", "战斗", "画面", "其他" }; public const int Common = 0, Team = 1, Stats = 2, Skills = 3, Things = 4, Places = 5, Story = 6, Fights = 7, Sight = 8, More = 9;
        static readonly Color Pale = new Color(0.13f, 0.28f, 0.42f), Head = new Color(0.03f, 0.16f, 0.3f); static readonly string[] Bars = { "精", "气", "神" };
        /* where somebody was when the box was shut */ static int _page, _who, _sky = -1, _look; static readonly int[] _kind = new int[10]; static readonly string[] _find = new string[10]; static Vector3 _mark; static string _markAt = "";
        Cheats X => G.Cheats; bool Dev => G.Cheats.Developer; bool Fighting => G.Battle != null; public int Page => _page; protected override float Dim => 0.35f;
        float _left, _wide, _top, _low; RectTransform _body; Button[] _tabs = new Button[0]; Text _foot; readonly List<Line> _fixed = new List<Line>(), _list = new List<Line>(); readonly List<InputField> _fields = new List<InputField>(); bool _lists; int _at, _sheets = 1, _row = -1, _soon; string _sure = ""; float _asked;
        float High => Dev ? 37 : 42;

        // ---- for the tests
        public IEnumerable<string> Titles => _fixed.Concat(_list).Select(l => l.Title); public bool Lists => _lists; public int Count => _list.Count; public int Sheets => _sheets;
        public bool Press(string title, string button) { Line l = _fixed.Concat(_list).FirstOrDefault(x => x.Title == title); if (l == null || l.Off) return false; foreach (var d in l.Do) if (d.text == button) { d.act(); After(); return true; } if (l.Turn != null && (button == "<" || button == ">")) { l.Turn(button == ">" ? 1 : -1); After(); return true; } return false; }
        public bool Write(string title, string s) { Line l = _fixed.Concat(_list).FirstOrDefault(x => x.Title == title); if (l?.Enter == null) return false; l.Enter(s); After(); return true; } public string Value(string title) => _fixed.Concat(_list).FirstOrDefault(x => x.Title == title)?.Value; public void Find(string s) { _find[_page] = s; _at = 0; Draw(); }

        protected override void Build()
        {
            if (!Dev) _page = Common; for (int i = 0; i < _find.Length; i++) _find[i] ??= ""; if (!G.State.Team[_who]) _who = G.State.Leader; float x = Dev ? 80 : 205, w = Dev ? 640 : 390, y = Dev ? 50 : 88, h = Dev ? 410 : 7 * High + 42; _left = Dev ? 188 : x + 16; _wide = x + w - 14 - _left; _top = y + 46; _low = y + 35 + h - 26;
            Picture Art(string set, string image, float ax, float ay, float aw, float ah, Color plain) { Sprite s = Atlas.Get(set, image); var p = Ui.Picture(Stage, s, ax, ay, aw, ah); if (s == null) p.color = plain; return p; }
            var glass = new Color(0.62f, 0.82f, 0.93f, 0.97f); Art("kuang20", "kuang12", x, y + 35, w, h, glass); Art("kuang0", "kuang11", x, y, w, 38, glass); Art("kuang0", "kuang13", x, y + 34 + h, w, 12, glass); Ui.Words(Stage, Dev ? "修改器 · 开发者版" : "修改器", x, y + 2, w, 34, 20, TextAnchor.MiddleCenter, Head);
            if (Dev) { var line = Ui.Picture(Stage, null, 180, 96, 1.5f, 392); line.color = new Color(0.2f, 0.45f, 0.6f, 0.5f); _tabs = new Button[Pages.Length]; for (int i = 0; i < Pages.Length; i++) { int n = i; _tabs[i] = Ui.Plate(Stage, Pages[i], 90, 100 + i * 39, 82, 30, 16, () => Show(n)); } }
            _foot = Ui.Words(Stage, "", _left + 4, _low + 2, _wide, 20, 11, TextAnchor.MiddleLeft, Pale);
            float cx = x + w / 2, by = y + 38 + h; Art("jingquedianji0", "chaanniu", cx - 64, by, 129, 54, Color.clear); Sprite x3 = Atlas.Get("gy0", "youxiaanniu3"); var shut = Ui.Picture(Stage, x3, cx - 18, by + 7, 40, 40); shut.name = "shut"; shut.raycastTarget = true; var b = shut.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; b.transition = Selectable.Transition.SpriteSwap; b.spriteState = new SpriteState { highlightedSprite = Atlas.Get("gy0", "youxiaanniu1"), pressedSprite = Atlas.Get("gy0", "youxiaanniu2") }; b.onClick.AddListener(() => { Ui.Heard(); Close(); }); if (x3 == null) { shut.color = new Color(0.3f, 0.6f, 0.75f); Ui.Words(shut.transform, "×", 0, 0, 40, 40, 22, TextAnchor.MiddleCenter); }
            Show(_page);
        }
        public override void Redraw() { Loose(); Wipe(); _body = null; Build(); }
        public override void Close() { Loose(); base.Close(); }
        public void Show(int page) { _page = (page + Pages.Length) % Pages.Length; _at = 0; _row = -1; _sure = ""; for (int i = 0; i < _tabs.Length; i++) Ui.Lit(_tabs[i], i == _page); Draw(); }

        // ---- how lines are made
        void Put(Line l) => (_lists ? _list : _fixed).Add(l);
        void Do(string title, string hint, params (string, Action)[] act) => Put(new Line { Title = title, Hint = hint, Do = act });
        void Tell(string title, string hint, string value) => Put(new Line { Title = title, Hint = hint, Value = value });
        void Switch(string title, string hint, Func<bool> get, Action<bool> set, bool off = false) { bool on = get(); Put(new Line { Title = title, Hint = hint, On = on, Off = off, Do = new (string, Action)[] { (on ? "开" : "关", () => set(!on)) } }); }
        void Pick(string title, string hint, string value, Action<int> turn, params (string, Action)[] act) => Put(new Line { Title = title, Hint = hint, Value = value, Turn = turn, Do = act });
        void Pick(string title, string hint, string[] all, int now, Action<int> set) => Pick(title, hint, all[Mathf.Clamp(now, 0, all.Length - 1)], d => set((now + d + all.Length) % all.Length));
        void Number(string title, string hint, int now, Action<int> set, params int[] steps) => Put(new Line { Title = title, Hint = hint, Value = now.ToString(), Enter = s => { if (int.TryParse(s.Trim(), out int v)) { if (v != now) set(v); } else Say("请输入整数"); }, Do = steps.Select(n => ((n > 0 ? "+" : "") + n, (Action)(() => set(now + n)))).ToArray() });
        /// What is hard to take back has to be pressed twice.
        (string, Action) Sure(string text, Action act) { bool ask = _sure == text && Time.unscaledTime - _asked < 4; return (ask ? "确定？" : text, () => { if (ask) { _sure = ""; act(); } else { _sure = text; _asked = Time.unscaledTime; } }); }
        void Kinds(params string[] all) { int p = _page; if (_kind[p] >= all.Length) _kind[p] = 0; _fixed.Add(new Line { Title = "列表", Value = all[_kind[p]], Turn = d => { _kind[p] = (_kind[p] + d + all.Length) % all.Length; _at = 0; _find[p] = ""; } }); _lists = true; }
        static string NameOf(Party p, int i) => p.Tables.Find("Role", 1001 + i).S("RA_NAME"); static string Flat(string s) => Ui.Rich(s ?? "").Replace("\n", " ").Trim();
        void Who() => Pick("队员", G.State.Team[_who] ? "在队伍中" : "不在队伍中", NameOf(P, _who), d => _who = (_who + d + 4) % 4);

        void Fill()
        {
            _fixed.Clear(); _list.Clear(); _lists = false; if (Fighting && _page != Common && _page != Things && _page != Fights) { Tell("战斗结束后可用", "战斗中可以使用“常用”“物品”“战斗”三页", ""); return; }
            if (_page == Common) FillCommon(); else if (_page == Team) FillTeam(); else if (_page == Stats) FillStats(); else if (_page == Skills) FillSkills(); else if (_page == Things) FillThings(); else if (_page == Places) FillPlaces(); else if (_page == Story) FillStory(); else if (_page == Fights) FillFights(); else if (_page == Sight) FillSight(); else FillMore();
        }
        void FillCommon()
        {
            string[] what = { "全体队员，不超过上限", "全体队员，上限 100", "全体队员，不超过上限" }; for (int i = 0; i < 3; i++) { var b = (Cheats.Bar)i; if (Dev) Do(Bars[i], what[i], ("+100", () => X.Gain(b, 100)), ("全满", () => X.Gain(b, Cheats.All))); else Do(Bars[i], what[i], ("+100", () => X.Gain(b, 100))); }
            if (Dev) Number("金钱", "上限 9999999", G.State.Money, v => G.State.Money = Mathf.Clamp(v, 0, 9999999), 1000, 100000); else Do("金钱", "现有 " + G.State.Money, ("+1000", () => G.Pay(1000, false)));
            if (Dev) Pick("锁血", "精不会低于这个数；必败的剧情战斗请先关闭", new[] { "关", "100", "上限" }, X.Floor == 0 ? 0 : X.Floor == 100 ? 1 : 2, v => X.Floor = v == 0 ? 0 : v == 1 ? 100 : Cheats.All); else Switch("锁血 100", "精不会低于 100；必败的剧情战斗请先关闭", () => X.Floor > 0, v => X.Floor = v ? 100 : 0);
            Switch("怪物不再追击", "野外的怪物不会追过来", () => X.Calm, v => X.Calm = v); Switch("一击毙命", "我方攻击命中后直接击倒敌人", () => X.OneHit, v => X.OneHit = v); if (!Dev) return;
            Switch("不再遇敌", "碰到怪物也不进入战斗，剧情战斗照常", () => X.Peace, v => X.Peace = v); float[] speeds = { 0.5f, 1, 2, 3, 5, 10 }; Pick("游戏速度", "剧情里按“剧情倍速”的设置", speeds.Select(v => v.ToString("0.#") + " 倍").ToArray(), Mathf.Max(0, Array.IndexOf(speeds, Cheats.Speed)), v => X.Pace(speeds[v]));
        }
        void FillTeam()
        {
            Who(); bool there = G.State.Team[_who], leads = G.State.Leader == _who; Put(new Line { Title = "在队伍中", Hint = leads ? "正在领队" : "", On = there, Do = new (string, Action)[] { (there ? "开" : "关", () => { if (there) { if (!X.Leave(_who)) Say("队伍里至少要有一个人"); } else G.Joined(_who, true, false); }), ("设为领队", () => { if (!there) G.Joined(_who, true, false); G.Lead(_who); }) } });
            Number("等级", "1 到 " + CombatGrowth.MaxLevel + "，特技随等级学会", P.Level(_who), v => P.SetLevel(_who, v), -10, -1, 1, 10); if (_who < 3) Switch("第二套服装", "", () => G.State.Get("garb/" + _who, 0) != 0, v => G.Garb(_who, v));
            Do("精气神", $"精 {P.Hp(_who)}/{P.MaxHp(_who)}　气 {P.Rage(_who)}　神 {P.Mp(_who)}/{P.MaxMp(_who)}", ("全满", () => { P.Restore(_who); P.SetRage(_who, 100); }), ("剩 1", () => { P.SetHp(_who, 1); P.SetMp(_who, 0); P.SetRage(_who, 0); }));
            for (int i = 0; i < 4; i++) if (i != _who) { int o = i; Number("对" + NameOf(P, o) + "的好感", "影响战斗中的援护", G.State.Get($"favor/{_who}/{o}", 0), v => G.State.Set($"favor/{_who}/{o}", v), -10, 10); }
        }
        static readonly (int stat, string name)[] Eight = { (0, "精上限"), (2, "神上限"), (3, "武"), (4, "防"), (5, "速"), (6, "运"), (7, "灵") };
        void FillStats()
        {
            Who(); CombatStats s = P.Stats(_who); foreach (var e in Eight) { int k = e.stat, more = X.Extra(_who, k); Number(e.name, $"现在 {s.Main[k]:0}，右边是额外增加的数", more, v => X.Extra(_who, k, v), -10, 10, 100); } Do("额外属性", "写入存档；战斗中从下一场起生效", ("全部清零", () => { foreach (var e in Eight) X.Extra(_who, e.stat, 0); }));
        }
        void FillSkills()
        {
            Who(); Do("全部学会", "这名队员能学的特技和仙术", ("学会", () => { X.TeachAll(_who); Say("已全部学会"); })); Kinds("特技", "水系仙术", "火系仙术", "雷系仙术", "风系仙术", "土系仙术");
            foreach (var l in X.Lessons(_who)) { int id = l.row.I("ID"); if (_kind[Skills] == 0 ? l.table != "Stunt" : l.table != "Magic" || l.row.I("FELEMENTS") != _kind[Skills] - 1) continue; bool knows = X.Knows(_who, l.table, id), given = G.State.Get($"skill/{_who}/{id}", 0) != 0; int need = l.table == "Stunt" ? P.NeedLevel(_who, l.row) : 0; Put(new Line { Title = Flat(l.row.S("NAME")), Hint = Flat(l.row.S("PROP")), Off = knows && !given, On = knows, Do = new (string, Action)[] { (knows ? given ? "收回" : need + " 级学会" : "学会", () => X.Teach(_who, id, !knows)) } }); }
        }
        static readonly string[] Sorts = { "药品", "攻击道具", "辅助道具", "材料", "剧情物品", "剑", "双剑", "琴", "头部", "身体", "足部", "佩饰", "锻造图谱" };
        void FillThings()
        {
            Kinds(Sorts); int k = _kind[Things]; if (k == 12) { foreach (Row r in P.Tables.All("Prescription")) { string key = "recipe/" + r.I("ID"); bool has = G.State.Get(key, 0) != 0; Put(new Line { Title = Flat(r.S("PRA_NAME")), Hint = Flat(r.S("PRA_PROPERTY")), On = has, Do = new (string, Action)[] { (has ? "收回" : "获得", () => G.State.Set(key, has ? 0 : 1)) } }); } _fixed.Add(new Line { Title = "整类", Hint = "这一类全部", Do = new (string, Action)[] { ("全部获得", () => { foreach (Row r in P.Tables.All("Prescription")) G.State.Set("recipe/" + r.I("ID"), 1); }) } }); return; }
            bool worn = k > 4; string table = worn ? "Equip" : "Property"; int type = worn ? k - 5 : k; var all = P.Tables.All(table).Where(r => r.I("TYPE") == type).ToList(); _fixed.Add(new Line { Title = "整类", Hint = k == 4 ? "剧情物品可能影响剧情，请用单独的存档" : "这一类每种，单种最多 99", Do = new (string, Action)[] { ("各 +1", () => { foreach (Row r in all) G.State.Give(r.I("ID"), 1); }), ("各 +10", () => { foreach (Row r in all) G.State.Give(r.I("ID"), 10); }) } });
            foreach (Row r in all) { int id = r.I("ID"); Put(new Line { Title = Flat(r.S(worn ? "EA_NAME" : "PA_NAME")), Hint = worn ? Describe(P.Forge.Stats(id)) : Flat(r.S("PA_PROPERTY")), Value = "×" + G.State.Count(id), Do = new (string, Action)[] { ("-1", () => G.State.Give(id, -1)), ("+1", () => G.State.Give(id, 1)), ("+10", () => G.State.Give(id, 10)) } }); }
        }
        string Here => $"{G.Scene.World}/{G.Scene.Variant}";
        void FillPlaces()
        {
            Vector3 at = G.Player.transform.position; Do(G.State.Place.Length > 0 ? G.State.Place : Here, $"{Here}　坐标 {at.x:0} {at.y:0} {at.z:0}", ("重新载入", X.Again), ("脱困", () => { Close(); G.Escape(); }));
            Do("记住位置", _markAt.Length > 0 ? $"{_markAt}　{_mark.x:0} {_mark.y:0} {_mark.z:0}" : "还没有记住", ("记住", () => { _mark = at; _markAt = Here; }), ("回去", () => { if (_markAt == Here) { Close(); G.PlaceLeader(_mark); } else Say(_markAt.Length > 0 ? "记住的位置在 " + _markAt : "还没有记住位置"); }));
            Kinds("全部场景", "大地图地点", "这里的人物", "这里的物件", "这里的怪物", "这里的触发区"); SceneView v = G.Scene; void To(string title, string hint, Vector3 p) => Do(title, hint, ("传送", () => { Close(); if (!X.Beside(p)) G.Ui.Toast("那里没有能站的地方"); }));
            switch (_kind[Places])
            {
                case 0: if (G.Database.Tables.TryGetValue("Scene", out GameDatabase.Table t)) foreach (object[] r in t.Rows) { string w = r[1] as string, s = r[2] as string; Do(r[3] as string, $"{w}/{s}　{new[] { "室外", "室内", "迷宫" }[Mathf.Clamp(t.Get(r, "TYPE") is int k ? k : 0, 0, 2)]}", ("前往", () => { if (!X.Go(w, s)) Say("找不到这个场景的模型"); })); } break;
                case 1: for (int i = 0; i < WorldMapWindow.Codes.Length; i++) { string code = WorldMapWindow.Codes[i]; string ask = Flat(G.Text("GameString", 287 + i)); Do(ask.Length > 0 ? ask : code, code + "　按大地图的方式进入，会执行剧情脚本", ("前往", () => { Close(); if (!G.Scripts.Push("worldMap", code) && !G.Scripts.Push("worldMap", code.ToLowerInvariant())) G.Ui.Toast("找不到去那里的脚本"); })); } break;
                case 2: foreach (SceneNpcView n in v.Npcs) To(n.Name, (n.Visible ? "可见" : "隐藏") + (n.Data.Script.Length > 0 ? "　脚本 " + n.Data.Script : ""), n.Actor != null ? n.Actor.transform.position : n.Position); break;
                case 3: foreach (SceneObjectView o in v.Objects) if (o.Data.Script.Length > 0 || o.Machine != null || o.Saver || o.Research) To(o.Data.Name, (o.Saver ? "存档点" : o.Machine != null && o.Machine.Chest ? "宝箱" : "类型 " + o.Data.Type) + (o.Visible ? "" : "　隐藏") + (o.Data.Script.Length > 0 ? "　脚本 " + o.Data.Script : ""), o.Position); break;
                case 4: foreach (SceneMonsterView m in v.Monsters) { SceneMonsterView own = m; Vector3 p = m.Actor != null ? m.Actor.transform.position : m.Home; Put(new Line { Title = m.Data.Name, Hint = string.Join("、", m.Data.Values.Select(i => Flat(P.Tables.Find("Monster", (int)i)?.S("MA_NAME") ?? i.ToString()))), On = m.Visible, Do = new (string, Action)[] { (m.Visible ? "清除" : "恢复", () => G.Scene.SetMonster(own.Data.Name, !own.Visible)), ("传送", () => { Close(); X.Beside(p); }) } }); } break;
                default: foreach (SceneEventView e in v.Events) if (e.Data.Script.Length > 0) To(e.Data.Name, (e.Active ? "" : "已关闭　") + "脚本 " + e.Data.Script, Cheats.Middle(e)); break;
            }
        }
        static readonly (int entry, string name)[] Rights = { (8, "菜单：人物"), (9, "菜单：道具"), (10, "菜单：装备"), (11, "菜单：仙术"), (12, "菜单：锻造"), (13, "菜单：任务"), (14, "菜单：系统"), (15, "铁铺"), (16, "铁铺：熔铸"), (17, "铁铺：锻冶"), (18, "铁铺：注灵"), (26, "迷宫技能") };
        void FillStory()
        {
            int[] v = G.State.Shared; string now = ""; foreach (Row m in Quests()) if (m.I("QUEST_ID") <= v[0]) now = Flat(m.S("NAME")); Number("主线进度", now.Length > 0 ? "到了“" + now + "”，改后重新载入场景" : "改后重新载入场景", v[0], n => v[0] = n, -1, 1); Do("当前场景", "按现在的进度重新布置人物和事件", ("重新载入", X.Again)); Number("通关次数", "", G.State.Get("rounds", 0), n => G.State.Set("rounds", Mathf.Max(0, n)), -1, 1);
            Kinds("主线任务", "剧情变量", "场景脚本", "菜单与功能"); switch (_kind[Story])
            {
                case 0: foreach (Row m in Quests()) { int q = m.I("QUEST_ID"); Put(new Line { Title = Flat(m.S("NAME")), Hint = q + "　" + Flat(m.S("DESCRIPTION")), On = v[0] == q, Do = new (string, Action)[] { ("设为此进度", () => v[0] = q) } }); } break;
                case 1: for (int i = 1; i < v.Length; i++) { int n = i; Number(Cheats.Named(i), "第 " + i + " 号，所有脚本共用", v[i], x => v[n] = x, -1, 1); } _fixed.Add(new Line { Title = "全部变量", Hint = "连同主线进度一起归零", Do = new[] { Sure("全部清零", () => Array.Clear(v, 0, v.Length)) } }); break;
                case 2: ModuleState s = null; try { s = G.Scripts.Module(G.Scene.World); } catch (Exception e) { Debug.LogWarning("[cheats] " + e.Message); } if (s != null) foreach (CsbFunction f in s.Module.Functions) if (f.ParameterCount == 0) { string name = f.Name; Do(name, G.Scene.World + ".csb", ("执行", () => { Close(); if (!G.Scripts.Push(G.Scene.World, name)) G.Ui.Toast("脚本没有运行"); })); } break;
                default: foreach (var r in Rights) { int n = r.entry; Switch(r.name, "剧情会在相应时候开放", () => G.Granted(n), on => G.Grant(n, on)); } break;
            }
        }
        IEnumerable<Row> Quests() => P.Tables.All("Mission").Where(m => m.I("TRUNK") == 0 && m.I("QUEST_ID") > 0);
        /* six stand on the ground, the others wait for a place */ const int MostFoes = 30;
        void FillFights()
        {
            Switch("特技仙术不耗气神", "气和神不够也能使用", () => X.Free, v => X.Free = v); Do("全队恢复", "精气神全满，阵亡的队员复活", ("恢复", X.Heal));
            if (Fighting)
            {
                BattleView b = G.Battle; Do("战斗结果", b.Rules.CanFlee ? "" : "这场战斗不能逃跑", ("立即获胜", () => { b.Rules.Defeat(); Close(); }), Sure("立即战败", () => { b.Rules.Concede(); Close(); }), ("脱离", () => { if (!b.Rules.CanFlee) { Say("这场战斗不能逃跑"); return; } b.Rules.Fled = true; Close(); })); Switch("自动战斗", "", () => b.Auto, v => b.ToggleAuto()); _lists = true;
                int n = 0; foreach (Fighter f in b.Rules.Enemies) if (f.Active) { Fighter own = f; Do($"敌人 {++n}：{f.Name}", $"精 {f.Hp}/{f.MaxHp}　神 {f.Mp}/{f.MaxMp}　{f.Level} 级", ("剩 1", () => b.Rules.Hurt(own, 1)), ("击倒", () => b.Rules.Hurt(own, 0))); } return;
            }
            Do("野外怪物", $"这里共 {G.Scene.Monsters.Count} 组，出现 {G.Scene.Monsters.Count(m => m.Visible)} 组", ("全部清除", () => X.Monsters(false)), ("全部恢复", () => X.Monsters(true)));
            Do($"测试战斗 {X.Foes.Count}/{MostFoes}", X.Foes.Count == 0 ? "从下面的列表加入敌人" : string.Join("、", X.Foes.Select(i => Flat(P.Tables.Find("Monster", i).S("MA_NAME")))), ("清空", () => X.Foes.Clear()), ("开战", () => { if (X.Foes.Count == 0) Say("请先加入敌人"); else X.Fight(); }));
            Kinds("全部怪物", "首领"); foreach (Row r in P.Tables.All("Monster")) { if (_kind[Fights] == 1 && r.I("IS_BOSS") == 0) continue; int id = r.I("MONSTER_ID"); Do(Flat(r.S("MA_NAME")), $"{id}　{r.I("CA_LEVEL")} 级　精 {r.I("CA_MAX_HP")}　武 {r.I("CA_PHYSICAL")}　防 {r.I("CA_TOUGHNESS")}", ("加入", () => { if (X.Foes.Count < MostFoes) X.Foes.Add(id); else Say("最多 " + MostFoes + " 个敌人"); })); }
        }
        static readonly string[] Skies = { "无", "小雨", "大雨", "小雪", "薄雾", "中雾", "大雾", "沙尘暴", "暴风雪", "花雨" }; static readonly int[] Looks = { -1, 1, 5, 9, 11 };
        void FillSight()
        {
            Pick("天气", "换场景后恢复", Skies, _sky + 1, v => { _sky = v - 1; G.Hud.Weather(_sky); }); Pick("镜头", "原版的六种视角", Enumerable.Range(1, 6).Select(i => "视角 " + i).ToArray(), G.Rig.Mode, v => { G.Rig.SetMode(v); G.State.CameraMode = v; }); Pick("画面效果", "回忆和梦境用的滤镜", new[] { "无", "一", "二", "三", "四" }, _look, v => { _look = v; G.Hud.Look(Looks[v]); });
            Pick("运行信息", "帧率、分辨率和场景", new[] { "关闭", "简洁", "详细" }, Options.Info, v => Options.Info = v);
        }
        void FillMore()
        {
            Do("界面", "不必走到存档点和铁铺", ("存档", () => Open<SaveWindow>(G)), ("锻造铺", () => Open<SmithWindow>(G)));
            Do("修改器", "关掉所有开关，回标题重新激活才能再用", Sure("关闭修改器", () => { X.Sleep(); Close(); G.Ui.Toast("修改器已关闭"); })); Kinds("影片", "小游戏");
            if (_kind[More] == 0) { var films = P.Tables.All("PreviewInfo").Where(r => r.I("ID") < 100).ToList(); foreach (Row r in films) { string file = r.S("FILE"); Do(file, Flat(r.S("DESC")), ("播放", () => { string music = G.Sound.Music; G.Sound.PauseMusic(true); if (!G.PlayMovie(file)) Say("影片放不出来"); G.WhenMovieEnds(() => G.Sound.PauseMusic(false)); })); } _fixed.Add(new Line { Title = "前尘忆梦", Hint = "标题界面里的全部影片", Do = new (string, Action)[] { ("全部解锁", () => { foreach (Row r in films) GalleryWindow.See(r.I("ID")); Say("已解锁全部影片"); }) } }); }
            else for (int c = 0; c < 2; c++) for (int i = 0; i < Puzzle.Count(c == 1); i++) { bool tiles = c == 1; int n = i; Do((tiles ? "水渠拼图 " : "华容道 ") + (i + 1), "只是试玩，不影响剧情", ("开始", () => Open<PuzzleWindow>(G, w => { w.Channel = tiles; w.Level = n; }))); }
        }

        // ---- drawing
        void Loose() { foreach (InputField f in _fields) if (f != null) f.onEndEdit.RemoveAllListeners(); _fields.Clear(); }
        void Draw()
        {
            _soon = 0; Loose(); if (_body != null) { _body.gameObject.SetActive(false); Destroy(_body.gameObject); } _body = Ui.Box("lines", Stage); Ui.Place(_body, 0, 0, 800, 600); Fill(); float y = _top; foreach (Line l in _fixed) { Put(l, y); y += High; } _foot.text = Foot(); if (!_lists) return;
            var rule = Ui.Picture(_body, null, _left, y, _wide, 1); rule.color = new Color(0.2f, 0.45f, 0.6f, 0.45f); y += 3; string find = _find[_page]; List<Line> all = find.Length == 0 ? _list : _list.Where(l => l.Title.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0 || l.Hint.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            int room = Mathf.Max(1, Mathf.FloorToInt((_low - 30 - y) / High)); _sheets = Mathf.Max(1, (all.Count + room - 1) / room); _at = Mathf.Clamp(_at, 0, _sheets - 1); foreach (Line l in all.Skip(_at * room).Take(room)) { Put(l, y); y += High; } if (all.Count == 0) Ui.Words(_body, find.Length > 0 ? "没有找到“" + find + "”" : "这里没有", _left, y, _wide, High, 14, TextAnchor.MiddleCenter, Pale);
            float b = _low - 28; Ui.Words(_body, "查找", _left + 6, b, 34, 26, 13, TextAnchor.MiddleLeft, Pale); Field(find, "名称或编号", _left + 42, b, 136, s => { if (s != _find[_page]) { _find[_page] = s; _at = 0; Soon(); } }).name = "find"; if (find.Length > 0) Ui.Plate(_body, "清除", _left + 184, b, 50, 26, 13, () => Find("")); float r = _left + _wide; Ui.Plate(_body, "上一页", r - 226, b, 64, 26, 13, () => Flip(-1)); Ui.Words(_body, $"{_at + 1} / {_sheets}", r - 160, b, 90, 26, 13, TextAnchor.MiddleCenter, Pale); Ui.Plate(_body, "下一页", r - 68, b, 64, 26, 13, () => Flip(1));
        }
        void Put(Line l, float y)
        {
            float x = _left + _wide - 4; const float h = 27; float cy = y + (High - h) / 2; for (int i = l.Do.Length - 1; i >= 0; i--) { var d = l.Do[i]; float w = Mathf.Max(48, 20 + d.text.Sum(c => c > 255 ? 14 : 8)); x -= w; Button b = Ui.Plate(_body, d.text, x, cy, w, h, 14, () => { d.act(); After(); }); b.name = "do " + l.Title + " " + d.text; b.interactable = !l.Off; if (l.Off) b.targetGraphic.color = new Color(0.65f, 0.7f, 0.75f, 0.8f); else if (l.On.HasValue && i == 0) Ui.Lit(b, l.On.Value); x -= 5; }
            if (l.Enter != null) { x -= 78; Field(l.Value, "", x, cy, 78, s => { string was = l.Value; if (s == was) return; l.Enter(s); Soon(); }).name = "field " + l.Title; x -= 5; }
            else if (l.Turn != null) { x -= 28; Ui.Plate(_body, ">", x, cy, 28, h, 14, () => { l.Turn(1); After(); }).name = "next " + l.Title; x -= 114; Ui.Words(_body, l.Value, x, cy, 114, h, 14, TextAnchor.MiddleCenter); x -= 28; Ui.Plate(_body, "<", x, cy, 28, h, 14, () => { l.Turn(-1); After(); }).name = "prev " + l.Title; x -= 5; }
            else if (l.Value != null) { x -= 46; Ui.Words(_body, l.Value, x, cy, 42, h, 14, TextAnchor.MiddleRight); }
            float wide = x - _left - 10; bool two = l.Hint.Length > 0; Ui.Words(_body, Cut(l.Title, wide, 15), _left + 6, y + (two ? 2 : 0), wide, two ? 21 : High - 2, 15, TextAnchor.MiddleLeft); if (two) Ui.Words(_body, Cut(l.Hint, wide, 11), _left + 6, y + 22, wide, 14, 11, TextAnchor.MiddleLeft, Pale);
        }
        /// As much of a text as goes into a width.
        static string Cut(string s, float wide, int size) { float w = 0; for (int i = 0; i < s.Length; i++) { w += s[i] > 255 ? size : size * 0.56f; if (w > wide) return s.Substring(0, Mathf.Max(1, i - 1)) + "…"; } return s; }
        InputField Field(string s, string ghost, float x, float y, float w, Action<string> done)
        {
            Picture back = Ui.Picture(_body, null, x, y, w, 26); back.color = new Color(1, 1, 1, 0.75f); back.raycastTarget = true; Text Line(string t, Color c) { Text l = Ui.Label(back.transform, 5, 2, w - 10, 22, 14, TextAnchor.MiddleLeft); DestroyImmediate(l.GetComponent<Shadow>()); l.supportRichText = false; l.color = c; l.text = t; return l; }
            var f = back.gameObject.AddComponent<WriteField>(); f.navigation = new Navigation { mode = Navigation.Mode.None }; f.placeholder = Line(ghost, new Color(0.3f, 0.4f, 0.5f, 0.7f)); f.textComponent = Line("", Ui.Ink); f.customCaretColor = true; f.caretColor = Ui.Ink; f.selectionColor = new Color(0.4f, 0.7f, 0.95f, 0.6f); f.text = s; f.onEndEdit.AddListener(t => done(t)); _fields.Add(f); return f;
        }
        /// Drawn again after the press that ended the writing, so that this press still finds its button.
        void Soon() => _soon = 3; void After() { if (this != null && G.Windows.Contains(this)) Draw(); }
        public void Flip(int d) { _at = (_at + d + _sheets) % _sheets; Draw(); }
        string Foot() => !Dev ? "数值会随存档保存；开关不会，退出程序后失效" : Fighting ? "战斗已暂停，关闭窗口后继续" : $"主线 {G.State.Shared[0]}　{Here}　数值会随存档保存，测试请用单独的存档";
        bool Typing { get { foreach (InputField f in _fields) if (f != null && f.isFocused) return true; return false; } } bool _typed; /* letters are not orders here */ public override bool Quiet => _typed;
        public override void Tick(Controls c)
        {
            bool was = _typed; _typed = Typing; if (_soon > 0) { Pointer p = Pointer.current; if ((p == null || !p.press.isPressed) && --_soon == 0) Draw(); } if (_typed || was) return; if (c.Cancel || c.Menu) { Close(); return; } if (_sure.Length > 0 && Time.unscaledTime - _asked > 4) { _sure = ""; Draw(); }
            if (Dev && (c.Prev || c.Next)) { Show(_page + (c.Next ? 1 : -1)); return; } if (_lists && (c.Left || c.Right || c.Zoom != 0)) Flip(c.Right || c.Zoom < 0 ? 1 : -1);
        }
    }

    /// A field that is written into through the input system the game uses. The one of Unity listens to the old events, which need not come any more; on a telephone it brings up the keyboard of the system and stays as it is.
    public sealed class WriteField : InputField
    {
        readonly Queue<char> _letters = new Queue<char>(); readonly Event _old = new Event(); /* for the tests */ public static int Old; static bool _new; readonly List<Keyboard> _from = new List<Keyboard>(); Key _held; float _next;
        void Listen(bool on)
        {
            foreach (Keyboard k in _from) { k.onTextInput -= Hear; if (k.added) k.SetIMEEnabled(false); } _from.Clear(); _letters.Clear(); _held = Key.None;
            if (!on || Application.isMobilePlatform) return; foreach (InputDevice d in InputSystem.devices) if (d is Keyboard k) { _from.Add(k); k.onTextInput += Hear; k.SetIMEEnabled(true); }
        }
        void Hear(char c) { if (c >= ' ' && c != 127) _letters.Enqueue(c); }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); Listen(true); }
        public override void OnDeselect(BaseEventData e) { Listen(false); base.OnDeselect(e); }
        protected override void OnDisable() { Listen(false); base.OnDisable(); }
        static readonly (Key key, KeyCode code)[] Keys = { (Key.Backspace, KeyCode.Backspace), (Key.Delete, KeyCode.Delete), (Key.LeftArrow, KeyCode.LeftArrow), (Key.RightArrow, KeyCode.RightArrow), (Key.Home, KeyCode.Home), (Key.End, KeyCode.End), (Key.A, KeyCode.A), (Key.C, KeyCode.C), (Key.V, KeyCode.V), (Key.X, KeyCode.X) };
        public override void OnUpdateSelected(BaseEventData e)
        {
            if (Application.isMobilePlatform) { base.OnUpdateSelected(e); return; } bool fresh = _letters.Count > 0; while (Event.PopEvent(_old)) { Old++; if (_old.rawType == EventType.KeyDown && _old.character != 0 && !fresh && !_new) Hear(_old.character); } if (fresh) _new = true; /* some systems tell a letter twice, the old way and the new one: only one of them counts */ if (!isFocused) { _letters.Clear(); return; } Keyboard board = Keyboard.current; if (board == null) return; if (!_from.Contains(board)) Listen(true); e?.Use();
            bool ctrl = board.ctrlKey.isPressed || board.leftMetaKey.isPressed; if (ctrl) _letters.Clear(); while (_letters.Count > 0) ProcessEvent(new Event { type = EventType.KeyDown, character = _letters.Dequeue() });
            foreach ((Key key, KeyCode code) in Keys)
            {
                if (code >= KeyCode.A && code <= KeyCode.Z && !ctrl) continue; bool now = board[key].wasPressedThisFrame; if (now) { _held = key; _next = Time.unscaledTime + 0.4f; } else if (_held == key && board[key].isPressed && Time.unscaledTime >= _next && code != KeyCode.V) { now = true; _next = Time.unscaledTime + 0.04f; }
                if (now) ProcessEvent(new Event { type = EventType.KeyDown, keyCode = code, modifiers = (ctrl ? EventModifiers.Control : 0) | (board.shiftKey.isPressed ? EventModifiers.Shift : 0) });
            }
            ForceLabelUpdate(); if (board.enterKey.wasPressedThisFrame || board.numpadEnterKey.wasPressedThisFrame) DeactivateInputField(); else if (board.escapeKey.wasPressedThisFrame) { text = _before; DeactivateInputField(); }
        }
        string _before = ""; protected override void Start() { base.Start(); _before = text; }
    }
}
