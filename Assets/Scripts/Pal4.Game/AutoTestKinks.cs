// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.UI;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -kinks Q02/Q02 [-parts pages,shop,sword,bars,corner]: where every text of the pages really is and what it runs into, what a shop tells about pieces for a later level, whether each sword is seen in a fight, and whether the bars stand still during a spell.
        IEnumerator KinksTest()
        {
            string parts = Arg("-parts") ?? "pages,shop,sword,bars,corner"; int progress = int.Parse(Arg("-progress") ?? "80100"), level = int.Parse(Arg("-level") ?? "13"); yield return Ready(Arg("-kinks"), progress, level); GameState s = _g.State; Party p = _g.Party; for (int i = 0; i < 4; i++) s.Team[i] = true; s.Money = 1234567;
            foreach (string t in new[] { "Property", "Equip" }) foreach (Row r in p.Tables.All(t)) s.Give(r.I("ID"), 2); foreach (Row r in p.Tables.All("Prescription")) s.Set("recipe/" + r.I("ID"), 1); s.Shared[11] = 1; s.Shared[13] = 1;
            if (parts.Contains("pages")) yield return KinkPages(); if (parts.Contains("shop")) yield return KinkShop(); if (parts.Contains("words")) yield return KinkWords(); if (parts.Contains("help")) yield return KinkHelp(); if (parts.Contains("pieces")) yield return KinkPieces(); if (parts.Contains("fresh")) yield return KinkFresh(); if (parts.Contains("smith")) { yield return KinkSmith(); yield return KinkBench(); } if (parts.Contains("place")) yield return KinkPlace(); if (parts.Contains("savers")) yield return KinkSavers(); if (parts.Contains("corner")) yield return KinkCorner(); if (parts.Contains("shows")) yield return KinkShows(); if (parts.Contains("hand")) yield return KinkHand(); if (parts.Contains("sword") || parts.Contains("bars")) yield return KinkFight(parts); Finish();
        }
        static Rect DrawnAt(Graphic g, RectTransform to)
        {
            RectTransform r = g.rectTransform; Rect a = r.rect; if (g is Text t) { bool wraps = t.horizontalOverflow == HorizontalWrapMode.Wrap; float w = wraps ? Mathf.Min(a.width, t.preferredWidth) : t.preferredWidth, h = t.preferredHeight; int c = (int)t.alignment % 3, row = (int)t.alignment / 3; a = new Rect(c == 0 ? a.xMin : c == 1 ? a.center.x - w / 2 : a.xMax - w, row == 0 ? a.yMax - h : row == 1 ? a.center.y - h / 2 : a.yMin, w, h); }
            Vector3 p = to.InverseTransformPoint(r.TransformPoint(a.min)), q = to.InverseTransformPoint(r.TransformPoint(a.max)); return new Rect(p.x, -q.y, q.x - p.x, q.y - p.y);
        }
        /// The lines along the upper and the lower edge of a window: none stops before its end, and on the pages with a frame each of the two edges has one from the left to the ornaments on the right.
        void Unbroken(string name)
        {
            GameWindow top = _g.Windows.Count > 0 ? _g.Windows[_g.Windows.Count - 1] : null; if (top == null) return; var root = (RectTransform)_g.Ui.transform; float k = Mathf.Max(600 / root.rect.height, 800 / root.rect.width), side = root.rect.width * k / 2, high = -side, low = -side; int n = 0;
            Rect At(RectTransform t) { var c = new Vector3[4]; t.GetWorldCorners(c); Vector3 a = root.InverseTransformPoint(c[0]) * k, b = root.InverseTransformPoint(c[2]) * k; return new Rect(a.x, a.y, b.x - a.x, b.y - a.y); }
            foreach (Edges e in top.GetComponentsInChildren<Edges>(false)) foreach (RectTransform r in e.Long)
            {
                Rect at = At(r); float to = at.xMin; foreach (Rect p in r.GetComponentsInChildren<UnityEngine.UI.Image>(false).Where(i => i.enabled && i.sprite != null && i.color.a > 0.01f).Select(i => At(i.rectTransform)).OrderBy(q => q.xMin)) if (p.xMin < to + 1) to = Mathf.Max(to, p.xMax);
                n++; if (to < at.xMax - 1) Debug.LogError($"{name}: the line {r.name} from {at.xMin:0} to {at.xMax:0} is only drawn up to {to:0}"); /* the leaves on the left cover its first 80 points */ if (at.yMax > 297 && at.xMin < 80 - side) high = Mathf.Max(high, to); if (at.yMin < -297 && at.xMin < 80 - side) low = Mathf.Max(low, to);
            }
            if (top is SystemWindow || top is SmithWindow || top is TradeWindow) Expect(high > side - 150 && low > side - 150, $"{name}: lines along the edges reach {high:0} above and {low:0} below, the picture ends at {side:0}"); else Note($"{name}: {n} long parts");
        }
        /// Writes down where every text and picture of the windows is and complains about texts that run into each other or out of their column. Two pictures: with the texts and without.
        IEnumerator Laid(string name)
        {
            yield return Wait(4); Canvas.ForceUpdateCanvases(); var root = (RectTransform)_g.Ui.transform; float k = 600 / root.rect.height; var lines = new List<string>(); var texts = new List<(string who, string what, Rect at)>(); Transform low = _g.Windows.Count > 0 ? _g.Windows[0].transform.parent : root;
            foreach (Graphic g in low.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || g.color.a < 0.01f || g.GetComponentsInParent<CanvasGroup>().Any(c => c.alpha < 0.01f)) continue; string who = g.name; Transform up = g.transform.parent; for (int i = 0; i < 3 && up != null; i++) { who = up.name + "/" + who; up = up.parent; } Rect a = DrawnAt(g, root); a = new Rect(a.x * k, a.y * k, a.width * k, a.height * k);
                if (g is Text t) { if (string.IsNullOrWhiteSpace(t.text)) continue; string s = t.text.Replace((char)10, (char)47); lines.Add($"T {a.x:0.0} {a.y:0.0} {a.width:0.0} {a.height:0.0} {t.fontSize} {t.alignment} {who} = {s}"); texts.Add((who, s, a)); } else if (g is UnityEngine.UI.Image i && i.sprite != null) lines.Add($"I {a.x:0.0} {a.y:0.0} {a.width:0.0} {a.height:0.0} {i.sprite.name} {who}");
            }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(_dir, "laid_" + name + ".txt"), lines); Unbroken(name); int bad = 0; for (int i = 0; i < texts.Count; i++) for (int j = i + 1; j < texts.Count; j++) { Rect a = texts[i].at, b = texts[j].at; float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin); if (x > 1.5f && y > 4 && /* the picture of the page that is open lies over its button and says the same */ !(texts[i].what == texts[j].what && texts[j].who.Contains("ImgDataMask")) && bad++ < 6) Debug.LogError($"{name}: texts meet by {x:0}x{y:0}: {texts[i].who} [{texts[i].what}] and {texts[j].who} [{texts[j].what}]"); }
            Note($"{name}: {texts.Count} texts, {bad} meet"); yield return Shot(name); List<Text> all = low.GetComponentsInChildren<Text>(false).Where(t => t.enabled).ToList(); foreach (Text t in all) t.enabled = false; yield return Shot(name + "_bare"); foreach (Text t in all) if (t != null) t.enabled = true;
        }
        IEnumerator KinkPages()
        {
            SystemWindow w = GameWindow.Open<SystemWindow>(_g); for (int i = 0; i < SystemWindow.Tabs.Length; i++)
            {
                w.Show(i); string tab = SystemWindow.Tabs[i]; yield return Laid(tab); if (tab == "Magic") { w.Tick(new Controls { Extra = true }); yield return Laid("Magic_next"); } else if (tab == "Task") { w.Tick(new Controls { Right = true }); yield return Laid("Task_story"); } else if (tab == "System") { w.Tick(new Controls { Extra = true }); yield return Wait(2); w.Tick(new Controls { Extra = true }); yield return Laid("System_settings"); }
                else if (tab == "Equipment")
                {
                    ListView l = w.View.Lists["List"]; int later = l.Rows.FindIndex(r => r.Tag is int id && _g.Party.NeedLevel(_g.State.Leader, _g.Party.Forge.RowOf(id)) > _g.Party.Level(_g.State.Leader)); if (later < 0) { Debug.LogError("no piece for a later level"); continue; } l.Select(later); yield return null; string told = string.Join(" ", Enumerable.Range(1, 10).Select(n => w.View.Label("StaticAttr" + n)?.text)); Note($"later piece {l.Current.Cells[0]} needs {l.Current.Cells[1]}: {told}"); Expect(told.Contains(((char)0x2192).ToString()), "the page compares a piece for a later level"); yield return Laid("Equipment_later");
                    int worn = _g.Party.Worn(_g.State.Leader, 0); l.Confirm(); yield return null; Expect(_g.Party.Worn(_g.State.Leader, 0) == worn, "but it cannot be put on yet");
                }
            }
            _g.CloseWindows(); yield return null;
        }
        /// Fights with one sword after the other in the clothes of both kinds, watches the hand in every picture and looks once at each action whether the blade is really drawn.
        IEnumerator KinkHand()
        {
            foreach (string way in (Arg("-ways") ?? "3507:0,3505:0,3501:0,3507:1").Split((char)44))
            {
                string[] at = way.Split((char)58); int id = int.Parse(at[0]); _g.Garb(0, at[1] == "1"); for (int i = 0; i < 4; i++) { _g.State.Team[i] = i < 3; _g.Party.SetLevel(i, 25); _g.Party.SetRage(i, 100); } _g.State.Give(id, 1); _g.Party.Wear(0, 0, id, true); Expect(_g.Party.Worn(0, 0) == id, "the sword is on: " + way); yield return null; var s = new BattleSetup { Stage = Arg("-stage") ?? "", First = 1, CanLose = true }; s.Monsters.Add(2505); s.Monsters.Add(2505); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; }
                Fighter f = b.Rules.Party.First(x => x.Id == 1001); var looked = new HashSet<string>(); var told = new List<string>(); var gone = new Dictionary<string, int>(); var crowd = new SortedDictionary<string, int>(); string[] orders = { "BtnAttack", "BtnStunt", "BtnMagic", "BtnDefend", "BtnAttack", "BtnStunt" }; int turn = 0; float bare = 0, worst = 0, until = Time.realtimeSinceStartup + float.Parse(Arg("-each") ?? "45"); Time.timeScale = 2; string worstAt = "";
                while (_g.Battle == b && Time.realtimeSinceStartup < until)
                {
                    foreach (Fighter x in b.Rules.All) { x.Hp = x == f && turn % 9 == 8 ? 1 : x.MaxHp; x.Rage = 100; x.Mp = x.MaxMp; } if (b.Waiting == "command") { if (!b.Order(orders[turn % orders.Length])) b.Order("BtnAttack"); turn++; } else if (b.Waiting.Length > 0) _g.AutoConfirm = true; yield return null; if (_g.Battle != b) break;
                    foreach (Actor o in UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None)) { if (o.Model == null || !o.Model.Id.StartsWith("1") || o.Model.Id.Length > 6) continue; bool has = o.GetComponentsInChildren<Transform>(false).Any(t => t.name == "weapon" && t.GetComponentsInChildren<MeshRenderer>().Length > 0); string key = o.Model.Id + "/" + o.Action + (has ? " armed" : " EMPTY"); if (!crowd.ContainsKey(key)) { ActionClip ac = o.Model.Clip(o.Action); Note($"marks {key} {ac?.Animation.Duration:0.00}s: " + string.Join(" ", (ac?.Events ?? new List<ActionEvent>()).Select(e => $"{e.Name}@{e.Time:0.00}")) + " held: " + string.Join(",", o.GetComponentsInChildren<MeshRenderer>(true).Where(q => q.transform.parent.name == "weapon" || q.name == "weapon").Select(q => q.sharedMaterial?.mainTexture?.name))); } crowd[key] = crowd.TryGetValue(key, out int c1) ? c1 + 1 : 1; }
                    Actor a = b.BodyOf(f); if (a == null || !a.Visible) continue; string act = a.Action ?? "-", when = act + (b.Waiting == "command" ? "_cmd" + Mathf.Min(turn, 3) : ""); Transform w = null; foreach (string h in new[] { "hook_LHWeapon", "hook_RHWeapon" }) w = a.Hook(h)?.Find("weapon") ?? w; MeshRenderer[] l = w == null ? new MeshRenderer[0] : w.GetComponentsInChildren<MeshRenderer>(true); bool there = w != null && w.gameObject.activeInHierarchy && l.Length > 0 && l.All(q => q.enabled && !q.forceRenderingOff && q.sharedMaterial != null);
                    if (!there) { gone[act] = gone.TryGetValue(act, out int c) ? c + 1 : 1; bool rests = act.StartsWith("Z0") || act.StartsWith("Z1"); bare = rests ? bare + Time.deltaTime : 0; if (bare > worst) { worst = bare; worstAt = act; } continue; } bare = 0; if (!looked.Add(when)) continue; if (when != act) { yield return new WaitForSeconds(0.8f); if (_g.Battle != b || b.BodyOf(f) != a || l.Any(q => q == null)) continue; }
                    float pace = Time.timeScale; Time.timeScale = 0; yield return Wait(2); yield return Shot($"hand_{id}_{at[1]}_{when}_seen"); int dots = 0; Color32[] p0 = _lastShot.GetPixels32(); foreach (Renderer q in l) q.enabled = false; yield return Wait(2); yield return Shot($"hand_{id}_{at[1]}_{when}_none"); Color32[] p1 = _lastShot.GetPixels32(); foreach (Renderer q in l) q.enabled = true; for (int i = 0; i < p0.Length; i++) if (Mathf.Abs(p0[i].r - p1[i].r) + Mathf.Abs(p0[i].g - p1[i].g) + Mathf.Abs(p0[i].b - p1[i].b) > 40) dots++; Time.timeScale = pace; Camera c0 = Camera.allCameras.OrderByDescending(q => q.cullingMask).FirstOrDefault(q => q.targetTexture == null) ?? Camera.allCameras.FirstOrDefault(); Vector3 v0 = c0 == null ? Vector3.zero : c0.WorldToViewportPoint(l[0].bounds.center); bool inside = v0.z > 0 && v0.x > 0.05f && v0.x < 0.95f && v0.y > 0.05f && v0.y < 0.95f; told.Add($"{when} {dots} at {v0.x:0.00},{v0.y:0.00},{v0.z:0}{(inside && dots < 30 ? " NOT SEEN" : "")}");
                }
                Time.timeScale = 1; Note("hands: " + string.Join(", ", crowd.Select(g => g.Key + " " + g.Value))); Note($"{way}: {turn} orders; dots of the blade in the picture of the fight: {string.Join(", ", told)}; pictures without it: {string.Join(", ", gone.Select(g => g.Key + " " + g.Value))}; longest at rest {worst:0.00}s in {worstAt}"); Expect(worst < 0.3f, way + ": the hand is never empty at rest"); Expect(told.Count > 2, way + ": actions were seen");
            }
        }
        /// Every stunt and spell of the party with its real length: nobody stands there with empty hands, neither during it nor afterwards.
        IEnumerator KinkShows()
        {
            string crew = Arg("-crew") ?? "012"; for (int i = 0; i < 4; i++) { _g.Garb(i, Arg("-garb") == "1"); _g.State.Team[i] = crew.Contains(i.ToString()); _g.Party.SetLevel(i, 60); Arm(i); } _g.State.Give(3507, 1); _g.Party.Wear(0, 0, 3507, true); yield return null; var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; s.Monsters.Add(2505); s.Monsters.Add(2505); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; } float limit = Time.time + 40; while (b.Waiting != "command" && Time.time < limit) yield return null;
            bool Empty(Fighter f) { Actor a = b.BodyOf(f); return a != null && a.Visible && !a.GetComponentsInChildren<Transform>(false).Any(t => t.name == "weapon"); } List<Fighter> party = b.Rules.Party.Where(f => !f.Dead).ToList(); int shown = 0, bad = 0; string table = Arg("-shows") ?? "Stunt"; var hid = new SortedSet<string>(); int part = int.Parse(Arg("-part") ?? "0"), of = int.Parse(Arg("-of") ?? "1"), n = 0;
            foreach (Row r in _g.Party.Tables.All(table))
            {
                int id = r.I("ID"); if (table == "Stunt" ? id < 5501 || id > 5524 || !party.Any(x => x.Id == 1001 + (id - 5501) / 6) : id >= 5700) continue; if (n++ % of != part) continue; bool over = false; float t0 = Time.time, worst = 0; string who = ""; var bare = new Dictionary<Fighter, float>(); Time.timeScale = 3; IEnumerator Go() { yield return b.Show(id); over = true; } StartCoroutine(Go());
                while (!over && Time.time - t0 < 40) { yield return null; foreach (Fighter f in party) { Actor a = b.BodyOf(f); bool none = Empty(f); if (none) hid.Add(a.Model.Id + "/" + a.Action + " " + id); bare.TryGetValue(f, out float t); bare[f] = t = none && a.Action == a.Idle ? t + Time.deltaTime : 0; if (t > worst) { worst = t; who = a.Model.Id + "/" + a.Action; } } }
                yield return null; string left = string.Join(",", party.Where(Empty).Select(f => f.Name)); shown++; if (over && worst < 0.15f && left.Length == 0) continue; bad++; Debug.LogError($"{id} {r.S("NAME")}: over {over}, empty at rest {worst:0.00}s {who}, empty afterwards [{left}]");
            }
            Time.timeScale = 1; Note($"{shown} of {table} by {crew}, {bad} leave a hand empty; hidden in: {string.Join(", ", hid)}"); Expect(shown > 0, "something was shown");
        }
        IEnumerator KinkShop()
        {
            for (int i = 11; i < 48 && i < _g.State.Shared.Length; i++) _g.State.Shared[i] = 999999; string Most(int k) => Enumerable.Range(1, 39).Select(i => $"shop{i:000}").Where(x => new Stock(_g, x).Buy(k).Count > 0).OrderByDescending(x => { var g = new Stock(_g, x).Buy(k); return g.Count + g.Select(q => q.Page).Distinct().Count() * 100 + (k == 2 ? g.Count(q => q.Page == 0 && ForgePanel.Sort(_g.Party, q.Row).StartsWith("足部")) * 1000 : 0); }).FirstOrDefault(); string[] best = { Most(0), Most(1), Most(2) }; Note("shops: " + string.Join(", ", best));
            int feet = 0; foreach (bool buying in new[] { false, true }) for (int kind = 0; kind < 3; kind++)
            {
                ShopWindow shop = GameWindow.Open<ShopWindow>(_g, x => x.Id = Arg("-shop") ?? (buying ? best[kind] : null) ?? "shop031"); yield return null; if (shop == null || shop.Stock == null) { Debug.LogError("no shop"); yield break; } if (!buying && kind == 2) { _g.CloseWindows(); yield return null; continue; } TradeWindow w = shop.Trade(kind, buying); yield return null; var seen = new HashSet<string>(); bool compared = false; string side = buying ? "buy" : "sell";
                for (int page = 0; page < Stock.Pages[kind]; page++)
                {
                    if (w.List == null || w.List.Rows.Count == 0) break; string first = ((Stock.Ware)w.List.Rows[0].Tag).Id.ToString(); if (!seen.Add(first)) break; int page0 = ((Stock.Ware)w.List.Rows[0].Tag).Page; if (kind == 2) feet += w.GetComponentsInChildren<Text>(false).Count(t => t.text == "足部防具"); yield return Laid($"{side}_{kind}_{page0}");
                    if (kind == 0) for (int i = 0; i < w.List.Rows.Count && !compared; i++) { var ware = (Stock.Ware)w.List.Rows[i].Tag; int who = Enumerable.Range(0, 4).FirstOrDefault(q => _g.Party.NeedLevel(q, ware.Row) > _g.Party.Level(q)); if (_g.Party.NeedLevel(who, ware.Row) <= _g.Party.Level(who)) continue; w.List.Select(i); yield return null; string told = string.Join(" ", w.GetComponentsInChildren<Text>().Where(t => t.transform.parent.name.StartsWith("StaticRole")).Select(t => t.transform.parent.name.Substring(10) + t.text)); Note($"{side} {ware.Name}, for {who} from {_g.Party.NeedLevel(who, ware.Row)}: {told}"); int panel = new[] { 1, 2, 4, 3 }[who]; Text wu = w.GetComponentsInChildren<Text>().FirstOrDefault(t => t.transform.parent.name == "StaticRoleWu" + panel); Expect(wu != null && !wu.text.Contains(((char)0x2014).ToString()), side + ": the shop compares a piece for a later level"); compared = true; yield return Laid($"{side}_later"); }
                    w.Tick(new Controls { Next = true }); yield return null;
                }
                _g.CloseWindows(); yield return null;
            }
            Expect(feet > 0, $"recipes for the feet were on show: {feet}");
        }
        /// The blocks with words on them: each shows one Chinese character.
        IEnumerator KinkWords()
        {
            for (int level = 0; level < 6; level++) { int n = level; PuzzleWindow w = GameWindow.Open<PuzzleWindow>(_g, x => { x.Channel = false; x.Level = n; }); yield return Wait(4); List<string> l = w.GetComponentsInChildren<Text>(false).Where(t => t.text.Trim().Length == 1).Select(t => t.text.Trim()).ToList(); Expect(l.Count > 0 && l.All(x => x[0] >= 0x4e00 && x[0] < 0xa000), $"puzzle {level}: {string.Concat(l)}"); yield return Laid("puzzle_" + level); _g.CloseWindows(); yield return null; }
        }
        IEnumerator KinkCorner()
        {
            string[] at = (Arg("-maze") ?? "M07/6").Split((char)47); yield return Fresh(at[0], at[1], int.Parse(Arg("-mazeprogress") ?? "41602")); _g.CloseWindows(); for (int i = 0; i < 4; i++) _g.Party.SetRage(i, 100); _g.Safe = 1000; float end = Time.realtimeSinceStartup + 20; while ((_g.Locked || _g.Scripts.Busy) && Time.realtimeSinceStartup < end) { _g.AutoConfirm = true; yield return null; } yield return new WaitForSecondsRealtime(1);
            LayoutView v = UnityEngine.Object.FindObjectsByType<LayoutView>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.At("BtnMarker") != null); RectTransform plate = v?.At("dituanniudi1"); Expect(plate != null && plate.gameObject.activeInHierarchy, $"the skill and the signs have their buttons in a maze (allowed {_g.Skills.Allowed})"); yield return Shot("corner"); if (plate == null || !plate.gameObject.activeInHierarchy) yield break;
            foreach (string n in new[] { "zuoxia1", "dituanniudi1", "BtnSkill", "BtnMarker", "BtnMinimap", "StaticScene" }) { RectTransform r = v.At(n); var c = new Vector3[4]; r.GetWorldCorners(c); var root = (RectTransform)_g.Ui.transform; Vector3 a = root.InverseTransformPoint(c[1]), b = root.InverseTransformPoint(c[3]); Note($"{n}: {a.x - root.rect.xMin:0.0},{root.rect.yMax - a.y:0.0} to {b.x - root.rect.xMin:0.0},{root.rect.yMax - b.y:0.0}"); }
            int posts = _g.Skills.Signposts, on = _g.Skills.Running; v.Buttons["BtnMarker"].onClick.Invoke(); yield return null; Expect(_g.Skills.Signposts == posts + 1, "the button puts up a sign"); v.Buttons["BtnSkill"].onClick.Invoke(); yield return null; Expect(_g.Skills.Running == on + 1, "the button uses the skill"); yield return new WaitForSecondsRealtime(0.5f); yield return Shot("corner_used");
            foreach (int who in new[] { 1, 2, 3 }) { _g.Lead(who); yield return new WaitForSecondsRealtime(0.3f); yield return Shot("corner_" + who); } _g.Lead(0); yield return Fresh("Q02", "Q02", 80100); yield return new WaitForSecondsRealtime(1); v = UnityEngine.Object.FindObjectsByType<LayoutView>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.At("BtnMarker") != null); Expect(!v.At("dituanniudi1").gameObject.activeInHierarchy, "a town has none");
        }
        IEnumerator KinkFight(string parts)
        {
            for (int i = 0; i < 4; i++) { _g.State.Team[i] = i < 3; _g.Party.SetLevel(i, 60); _g.Party.SetRage(i, 100); Arm(i); } var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; s.Monsters.Add(2505); s.Monsters.Add(2505); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); yield break; } float end = Time.time + 40; while (b.Waiting != "command" && Time.time < end) yield return null; yield return new WaitForSeconds(1);
            var blades = _g.Party.Tables.All("Equip").Where(x => Party.Slot(x) == 0 && _g.Party.NeedLevel(0, x) > 0).Select(x => (x.I("ID"), "")).ToList(); if (parts.Contains("sword")) { foreach (Row x in _g.Party.Tables.All("Property")) _g.State.Give(x.I("ID"), 60); foreach (Row p in _g.Party.Tables.All("Prescription").Where(x => x.I("TYPE") > 0 && Forge.Suits(x, _g.Party.Forge.RowOf(3507)))) { _g.State.Give(3507, 1); var spot = new Forge.Spot(3507); ForgeState can = _g.Party.Forge.Check(p, spot, false); if (can != ForgeState.Ready) { Note($"3507 with {p.S("PRA_NAME")}: {can}"); continue; } int made = _g.Party.Forge.Use(p, spot, false, out int piece); if (made != 0) blades.Add((made, " with " + p.S("PRA_NAME") + " " + p.S("PRA_EF2"))); } Note(blades.Count + " blades"); }
            if (parts.Contains("sword")) foreach (var (blade, with0) in blades)
            {
                Row r = _g.Party.Forge.RowOf(blade);
                Fighter f = b.Rules.Party.First(x => x.Id == 1001); Actor a = b.BodyOf(f); _g.Party.WearGiven(0, blade); BattleView.Arm(_g.Party, a, 0); yield return null; Transform w = a.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "weapon"); if (w == null) { Debug.LogError(r.S("EA_NAME") + ": nothing in the hand"); continue; } Renderer[] l = w.GetComponentsInChildren<Renderer>(true); float pace = Time.timeScale; Time.timeScale = 0; Bounds box = l[0].bounds; foreach (Renderer q in l) if (q is MeshRenderer) box.Encapsulate(q.bounds); Vector3 eye = box.center + (Quaternion.Euler(0, a.Yaw + 90, 0) * Vector3.forward) * 70 + Vector3.up * 5; b.Seen = (eye, box.center); yield return Wait(4); yield return Shot("sword_" + blade); Color32[] with = _lastShot.GetPixels32(); foreach (Renderer q in l) q.enabled = false; yield return Wait(3); yield return Shot("bare_" + blade); Color32[] without = _lastShot.GetPixels32(); int apart = 0; for (int i = 0; i < with.Length; i++) if (Mathf.Abs(with[i].r - without[i].r) + Mathf.Abs(with[i].g - without[i].g) + Mathf.Abs(with[i].b - without[i].b) > 40) apart++; foreach (Renderer q in l) q.enabled = true; Time.timeScale = pace; b.Seen = null;
                Material m = l.First(q => q is MeshRenderer).sharedMaterial; string look = $"{r.S("EA_NAME")}{with0} {r.S("EA_MODEL")}/{r.S("EA_TEXTURE")}: {apart} dots, box {box.size}, {l.Length} parts, {m.shader.name}, picture {m.mainTexture?.name}, active {w.gameObject.activeInHierarchy}, scale {w.lossyScale.x:0.00}"; Note(look); Expect(apart > 1500, look);
            }
            if (parts.Contains("bars"))
            {
                foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; } int casts = 0, blows = 0, turn = 0, frames = 0; float grew = 0, blew = 0; bool was = false; var old = new Dictionary<Fighter, float>(); string[] orders = { "BtnStunt", "BtnAttack", "BtnMagic", "BtnAttack" }; float until = Time.realtimeSinceStartup + 50; Time.timeScale = 2; bool blow = false;
                while (_g.Battle == b && Time.realtimeSinceStartup < until && (casts < 5 || blows < 5))
                {
                    foreach (Fighter f in b.Rules.All) { f.Hp = f.MaxHp; f.Rage = 100; f.Mp = f.MaxMp; } if (b.Waiting == "command") { string o = orders[turn++ % orders.Length]; if (!b.Order(o)) b.Order("BtnAttack"); else if (o == "BtnAttack") blows++; blow = o == "BtnAttack"; } else if (b.Waiting.Length > 0) _g.AutoConfirm = true; yield return null;
                    bool now = b.Casting; if (now && !was) { casts++; if (casts < 3) StartCoroutine(Late("cast")); } foreach (Fighter f in b.Rules.All) { float g = f.Gauge; if (old.TryGetValue(f, out float o) && g > o) { if (now && was) grew += g - o; else if (blow && b.Waiting.Length == 0) blew += g - o; } old[f] = g; } if (now) frames++; was = now;
                }
                Time.timeScale = 1; Note($"{casts} spells in {frames} frames, the bars grew {grew:0.00} in them and {blew:0.00} besides"); Expect(casts >= 3, "there were spells"); Expect(grew < 0.01f, "the bars stand still during a spell"); Expect(blew > 1, "and go on otherwise");
            }
        }
        IEnumerator Late(string n) { yield return new WaitForSeconds(1); yield return Shot(n); }
    }
}
