// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended tests of what is chosen and marked with keys, a gamepad and the mouse. Everything is pressed on devices, so that it goes the whole way through the program.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Fighter = Pal4.Core.Fighter;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// A keyboard, a mouse and a gamepad that only the test has.
        sealed class Desk
        {
            readonly UnityEngine.InputSystem.Keyboard _k = InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>(); readonly Mouse _m = InputSystem.AddDevice<Mouse>(); Gamepad _g; readonly bool _back = Application.runInBackground; public Vector2 At { get; private set; }
            public Desk()
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Application.runInBackground = true;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            }
            public void Clear() { InputSystem.RemoveDevice(_k); InputSystem.RemoveDevice(_m); if (_g != null) InputSystem.RemoveDevice(_g); Application.runInBackground = _back; } static IEnumerator Frames(int n) { while (n-- > 0) yield return null; }
            void Hand(bool down, float wheel = 0) { var s = new MouseState { position = At, scroll = new Vector2(0, wheel) }; if (down) s = s.WithButton(MouseButton.Left); _m.MakeCurrent(); InputSystem.QueueStateEvent(_m, s); }
            public IEnumerator Move(Vector2 to) { At = to; Hand(false); yield return Frames(4); }
            public IEnumerator Wheel(float d) { Hand(false, d); yield return null; Hand(false); yield return Frames(4); }
            public IEnumerator Click() { Hand(true); yield return Frames(3); Hand(false); yield return Frames(4); }
            public void Down(Key key) { _k.MakeCurrent(); InputSystem.QueueStateEvent(_k, new KeyboardState(key)); } public void Up() => InputSystem.QueueStateEvent(_k, new KeyboardState());
            public IEnumerator Press(Key key, int times = 1) { for (; times > 0; times--) { _k.MakeCurrent(); InputSystem.QueueStateEvent(_k, new KeyboardState(key)); yield return Frames(2); InputSystem.QueueStateEvent(_k, new KeyboardState()); yield return Frames(3); } }
            public IEnumerator Press(GamepadButton b, int times = 1) { if (_g == null) { _g = InputSystem.AddDevice<Gamepad>(); yield return Frames(2); } for (; times > 0; times--) { _g.MakeCurrent(); InputSystem.QueueStateEvent(_g, new GamepadState(b)); yield return Frames(2); InputSystem.QueueStateEvent(_g, new GamepadState()); yield return Frames(3); } }
        }
        /// The lines of the settings as the player sees them.
        List<UnityEngine.UI.Image> Lines() => Board == null ? new List<UnityEngine.UI.Image>() : Board.GetComponentsInChildren<Over>().Where(o => !o.name.StartsWith("about_", StringComparison.Ordinal)).Select(o => o.GetComponent<UnityEngine.UI.Image>()).ToList();
        int Shining() => Lines().FindIndex(i => i.color.a > 0.1f); int Chosen() => Board == null ? -9 : Board.At;
        void Means(string what, int n) { int lit = Shining(), at = Chosen(); Expect(at == n && lit == n, $"{what}: line {n} is meant, {at} is chosen, {lit} is marked"); }
        void Hovers(string what, int n) { int lit = Shining(), at = Chosen(); Expect(at == n && lit < 0, $"{what}: line {n} is under the mouse, {at} is chosen, {lit} is marked"); }
        /// A free place on a line, between its name and its arrows.
        Vector2 Upon(int n) { List<UnityEngine.UI.Image> l = Lines(); if (n < 0 || n >= l.Count) return new Vector2(3, 3); Rect s = Spot(l[n].transform); return new Vector2(Mathf.Lerp(s.xMin, s.xMax, 0.54f), s.center.y); }
        /// How bright a line is in the picture.
        IEnumerator Bright(int n, Action<float> got) { List<UnityEngine.UI.Image> l = Lines(); if (n >= l.Count) yield break; Rect was = _pane, s = Spot(l[n].transform); _pane = new Rect(Mathf.Ceil(s.x) + 2, Mathf.Ceil(s.y) + 2, Mathf.Floor(s.width) - 6, Mathf.Floor(s.height) - 6); var seen = new List<Color32[]>(); yield return Film(seen); _pane = was; got((float)seen[0].Average(v => v.r * 0.3 + v.g * 0.59 + v.b * 0.11)); }
        void Again(int page, int view = 0) { if (Board == null) GameWindow.Open<SettingsWindow>(_g); Board.Show(page, view); }
        /// The title: whoever comes back from a window stands at the button that has opened it.
        IEnumerator MarkedTitle(Desk d)
        {
            _g.CloseWindows(); yield return d.Move(new Vector2(3, 3)); int to = _g.TitleButtons.IndexOf("BtnSettings"), many = _g.TitleButtons.Count; yield return d.Move(Spot(_g.Ui.GetComponentsInChildren<TitleLook>()[0].transform).center); int under = _g.Ui.TitleFocus; Expect(under != to, $"the mouse lies on button {under}, {to} opens the settings");
            yield return d.Press(Key.DownArrow, (to - under + many) % many); Expect(_g.Ui.TitleFocus == to, $"the keys go to the settings: {_g.Ui.TitleFocus}"); yield return d.Press(Key.Enter); Expect(Board != null, "the settings open"); Means("opened with a key", 0); yield return d.Press(Key.Escape); yield return Wait(3); Expect(_g.Windows.Count == 0 && _g.Ui.TitleShown && _g.Ui.TitleFocus == to, $"back at the title the same button is meant: {_g.Ui.TitleFocus} of {to}, the mouse lies on {under}");
            yield return d.Move(d.At + new Vector2(9, 0)); Expect(_g.Ui.TitleFocus == under, $"a mouse that is moved on its button takes it: {_g.Ui.TitleFocus}");
        }
        /// The settings: the line is seen after every choice and on every page, and it stays the same one although a mouse lies on another.
        IEnumerator MarkedLines(Desk d)
        {
            string[] Values() => Board == null ? new string[0] : Board.Titles.Select(t => Board.ValueOf(t)).ToArray(); string Name(int n) => Board?.Titles.ElementAtOrDefault(n) ?? ""; var away = new Vector2(3, 3);
            foreach (bool rests in new[] { false, true })
            {
                string with = rests ? ", a mouse lies on another line" : ""; Again(0, 1); yield return d.Move(away); if (rests) { yield return d.Move(Upon(4)); Hovers("a mouse that comes", 4); } yield return d.Press(rests ? Key.UpArrow : Key.DownArrow, 2); Means("two steps" + with, 2); string title = Name(2);
                foreach (Key key in new[] { Key.RightArrow, Key.LeftArrow, Key.Enter, Key.Space }) { string[] had = Values(); yield return d.Press(key); string[] now = Values(); Means($"{key} on {title}{with}", 2); List<int> other = Enumerable.Range(0, Mathf.Min(had.Length, now.Length)).Where(i => had[i] != now[i]).ToList(); Expect(other.Count == 1 && other[0] == 2, $"{key} changes {title} and nothing else{with}: {string.Join(" ", other.Select(Name))}"); }
                float lit = 0, plain = 0; yield return Bright(2, v => lit = v); yield return Bright(3, v => plain = v); Expect(lit > plain + 8, $"the mark is seen in the picture{with}: {lit:0} beside {plain:0}");
                // a long list, where the lines move under the mouse
                Again(0, SettingsWindow.Scenes); yield return d.Move(away); int last = Board.Titles.Count() - 1; if (rests) yield return d.Move(Upon(3)); yield return d.Press(Key.DownArrow, last - Board.At); Means("to the end of a long list" + with, last); yield return d.Press(Key.DownArrow); Means("and on to the first" + with, 0);
                // the next page, a handle, and the page before
                if (rests) yield return d.Move(Upon(1)); yield return d.Press(Key.Tab); Expect(Board != null && Board.Page == SettingsWindow.Sounds, "the next page opens"); Means("the next page" + with, 0); float loud = Options.Music; Key less = loud > 0.5f ? Key.LeftArrow : Key.RightArrow, more = loud > 0.5f ? Key.RightArrow : Key.LeftArrow; yield return d.Press(less); Means("a handle" + with, 0); Expect(Options.Music != loud, $"the handle moves{with}: {loud} {Options.Music}"); yield return d.Press(more); yield return d.Press(Key.PageUp); Means("the page before" + with, 0);
                // a page behind a button, and back
                Again(0, 1); yield return d.Move(away); int door = Board.Titles.ToList().IndexOf("人物增强"); Board.Seek(Name(door - 2)); yield return Wait(2); if (rests) yield return d.Move(Upon(door - 2)); yield return d.Press(Key.DownArrow, 2); Means("the button of a page" + with, door); yield return d.Press(Key.Enter); Expect(Board != null && Board.View == SettingsWindow.People, "the page behind it opens" + with); Means("the page behind it" + with, 0);
                yield return d.Press(Key.DownArrow); bool fur = Options.Hair; yield return d.Press(Key.Enter); Means("真实毛发" + with, 1); Expect(Options.Hair != fur, "真实毛发 is switched" + with); yield return d.Press(Key.Enter); /* and the marked line does not flash meanwhile */ if (_pane.width > 0) for (int i = 0; i < 2; i++) { bool was = Options.Hair; yield return Steady($"真实毛发, {(was ? "on" : "off")}, with a key{with}", () => d.Down(Key.Enter)); d.Up(); yield return Wait(3); Means("still marked" + with, 1); Expect(Options.Hair != was, "the key counts" + with); } yield return d.Press(Key.Escape); Expect(Board != null && Board.View == 1, "back from it" + with); Means("back from it" + with, door);
                // the keys stand in two columns
                Again(SettingsWindow.Keyboard); yield return d.Move(away); if (rests) yield return d.Move(Upon(5)); int from = Chosen(); yield return d.Press(Key.DownArrow); Means("the keys, one down" + with, from + 1); yield return d.Press(Key.RightArrow); Means("to the other column" + with, from + 14); yield return Bright(from + 14, v => lit = v); yield return Bright(from + 15, v => plain = v); Expect(lit > plain + 8, $"the mark is seen in the picture there too{with}: {lit:0} beside {plain:0}");
                yield return d.Press(Key.LeftArrow); Means("and back" + with, from + 1); yield return d.Press(Key.Enter); Means("waits for a key" + with, from + 1); Expect(Values().ElementAtOrDefault(from + 1) == "请按键……", "the right one waits" + with); yield return d.Press(Key.Escape); Means("no new key" + with, from + 1);
                // a gamepad
                Again(0, 1); yield return d.Move(away); if (rests) yield return d.Move(Upon(4)); yield return d.Press(rests ? GamepadButton.DpadUp : GamepadButton.DpadDown, 2); Means("a gamepad, two steps" + with, 2); foreach (GamepadButton b in new[] { GamepadButton.DpadRight, GamepadButton.South }) { string had = Values().ElementAtOrDefault(2); yield return d.Press(b); Means($"a gamepad, {b} on {title}{with}", 2); Expect(Values().ElementAtOrDefault(2) != had, $"{b} counts{with}"); }
                yield return d.Press(GamepadButton.RightShoulder); Expect(Board != null && Board.Page == SettingsWindow.Sounds, "a gamepad opens the next page" + with); Means("a gamepad, the next page" + with, 0); if (!rests) continue;
                // the mouse takes over when it is moved or pressed
                Again(0, 1); yield return d.Move(away); yield return d.Move(Upon(4)); yield return d.Press(Key.UpArrow, 2); yield return d.Move(d.At + Vector2.one); Means("a mouse that only trembles", 2); yield return d.Move(d.At + new Vector2(9, 0)); Hovers("a mouse that is moved on its line", 4); yield return d.Press(Key.UpArrow); yield return d.Move(Upon(5)); Hovers("a mouse that goes to another line", 5);
                string lamp = Name(4), burns = Values().ElementAtOrDefault(4); Transform arrow = Board.Roll.Page.GetComponentsInChildren<Transform>().First(t => t.name == "arrow_next_4"); yield return d.Move(Spot(arrow).center); int to = Chosen() - 2; yield return d.Press(Key.UpArrow, 2); Means("two steps, the mouse lies on an arrow", to); yield return d.Click(); Hovers("a press of the mouse where it lies", 4); Expect(Values().ElementAtOrDefault(4) != burns, $"the press switches {lamp}"); yield return d.Click(); Hovers("and once more", 4); Expect(Values().ElementAtOrDefault(4) == burns, $"and back: {lamp}");
                // the other look makes the whole window anew
                Again(0, 1); yield return d.Move(away); yield return d.Move(Upon(4)); yield return d.Press(Key.UpArrow, 4); Means("the look", 0); yield return d.Press(Key.Enter); yield return Wait(3); Expect(!Options.Enhanced, "the look of the original"); Means("the look of the original", 0); yield return d.Press(Key.Enter); yield return Wait(3); Expect(Options.Enhanced, "the better look again"); Means("the better look again", 0);
                // a new key for the mouse: the key itself is no way through the lines
                Again(SettingsWindow.Keyboard); yield return d.Move(away); yield return d.Move(Upon(5)); Rect line = Spot(Lines()[5].transform); yield return d.Move(new Vector2(Mathf.Lerp(line.xMin, line.xMax, 0.8f), line.center.y)); yield return d.Click(); Hovers("the mouse asks for a new key", 5); Expect(Values().ElementAtOrDefault(5) == "请按键……", "the line waits"); yield return d.Press(Key.W); Hovers("the new key is there", 5); Expect(Values().ElementAtOrDefault(5) == "W", "and it is W: " + Values().ElementAtOrDefault(5)); Keys.Reset(); yield return d.Press(Key.UpArrow); Means("a key again", 4);
            }
        }
        /// The lists of the menu and of a shop, the cards of the saves, and the members.
        IEnumerator MarkedRows(Desk d)
        {
            foreach (Row r in _g.Party.Tables.All("Property")) { int id = r.I("ID"); _g.State.Give(id, -_g.State.Count(id)); } foreach (Row r in _g.Party.Tables.All("Property").Where(r => r.I("TYPE") == 0 && r.I("TARGET") != 3 && _g.Party.Mends(r, "PA_ATTACHED_SKILL", true)).Take(16)) _g.State.Give(r.I("ID"), 3); SystemWindow w = GameWindow.Open<SystemWindow>(_g, x => x.Start = 1); yield return Wait(3); ListView l = w.View.Lists["PropertyList"]; int end = l.Rows.Count - 1; Vector2 Of(int i) { ListRow q = l.GetComponentsInChildren<ListRow>().FirstOrDefault(x => x.Index == i); return q == null ? new Vector2(3, 3) : Spot(q.transform).center; }
            Expect(end > l.Visible, $"{end + 1} things in the bag, {l.Visible} in sight"); yield return d.Move(Of(3)); Expect(l.Selected == 3, $"a mouse that comes takes its row: {l.Selected}"); yield return d.Press(Key.DownArrow, 2); Expect(l.Selected == 5, $"two rows down, the mouse lies on the fourth: {l.Selected}"); yield return d.Press(GamepadButton.DpadUp); Expect(l.Selected == 4, $"one up with a gamepad: {l.Selected}"); int at = l.Selected; yield return d.Press(Key.DownArrow, end - at); Expect(l.Selected == end, $"to the end of the list, where the rows move under the mouse: {l.Selected} of {end}"); Expect(l.Over == l.Top + 3, $"the right button still means the row under the mouse: {l.Over}, first {l.Top}");
            yield return d.Move(d.At + Vector2.one); Expect(l.Selected == end, $"a mouse that only trembles leaves the row alone: {l.Selected}"); yield return d.Wheel(120); Expect(l.Top == end - l.Visible && l.Selected == l.Top + 3, $"the wheel takes the row under the mouse: {l.Selected}, first {l.Top}"); yield return d.Press(Key.DownArrow); Expect(l.Selected == l.Top + 4, $"and the keys go on from there: {l.Selected}, first {l.Top}"); yield return d.Move(d.At + new Vector2(9, 0)); Expect(l.Selected == l.Top + 3, $"a mouse that is moved takes its row: {l.Selected}"); yield return d.Click(); yield return Wait(2); Expect(Top is RoleWindow, "a press on the chosen row uses the thing");
            // the selector of the members begins with the leader
            int lead = _g.State.Leader, other = _g.Party.Members().ToList().FindIndex(q => q != lead); if (Top is RoleWindow o) { Vector2 seat = Spot(o.GetComponentsInChildren<Over>()[other].transform).center; o.Close(); yield return Wait(2); yield return d.Move(seat); yield return d.Press(Key.DownArrow); yield return d.Press(Key.Enter); o = Top as RoleWindow; Expect(o != null && o.At == lead, $"the selector begins with the leader: {(o == null ? -1 : o.At)} of {lead}, the mouse lies on another one"); yield return d.Press(Key.RightArrow); int next = o == null ? -1 : o.At; Expect(next >= 0 && next != lead, $"and the keys go on from there: {next}"); }
            _g.CloseWindows(); yield return Wait(2);
            // the cards of the saves
            SaveWindow s = GameWindow.Open<SaveWindow>(_g); yield return Wait(3); Vector2 Card(int i) => Spot(s.GetComponentsInChildren<CardArea>().First(q => q.name == "card" + i).transform).center; int page = s.Saves.Page; yield return d.Move(Card(1)); Expect(s.Saves.Selected == 1, $"a mouse that comes takes its card: {s.Saves.Selected}"); yield return d.Press(Key.DownArrow, 6); Expect(s.Saves.Selected == 7, $"six cards down, where they move under the mouse: {s.Saves.Selected}"); yield return d.Press(Key.RightArrow); Expect(s.Saves.Page == page + 1 && s.Saves.Selected == 0, $"the next ten begin with the first: {s.Saves.Page}, {s.Saves.Selected}"); yield return d.Move(d.At + new Vector2(9, 0)); Expect(s.Saves.Selected == 1, $"a mouse that is moved takes its card: {s.Saves.Selected}"); _g.CloseWindows(); yield return Wait(2);
            // goods are counted into the basket, and the list is drawn anew each time
            for (int i = 11; i < 48 && i < _g.State.Shared.Length; i++) _g.State.Shared[i] = 999999; _g.State.Money = 900000; string best = Enumerable.Range(1, 39).Select(i => $"shop{i:000}").OrderByDescending(x => new Pal4.Game.Stock(_g, x).Buy(1).Count(q => q.Page == 0)).First(); ShopWindow shop = GameWindow.Open<ShopWindow>(_g, x => x.Id = best); yield return Wait(2); TradeWindow t = shop.Trade(1, true); yield return Wait(3); l = t.List; Note($"{best}: {l.Rows.Count} goods"); if (l.Rows.Count > 5)
            {
                string Basket() => string.Join(" ", l.Rows.Select(r => r.Cells[1])); string Only(int n, int many) => string.Join(" ", l.Rows.Select((r, i) => i == n ? many.ToString() : "0")); yield return d.Move(Of(3)); yield return d.Press(Key.DownArrow, 2); yield return d.Press(Key.RightArrow, 3); Expect(l.Selected == 5 && Basket() == Only(5, 3), $"three of the row that the keys have chosen: row {l.Selected}, basket {Basket()}"); yield return d.Press(Key.LeftArrow, 3); Expect(l.Selected == 5 && Basket() == Only(5, 0), $"and none again: row {l.Selected}, basket {Basket()}");
            }
            _g.CloseWindows(); yield return Wait(2);
        }
        /// A fight: who is aimed at first, and the list of the things.
        IEnumerator MarkedFight(Desk d)
        {
            var set = new BattleSetup { CanLose = true }; set.Monsters.AddRange(new[] { 2500, 2501, 2500 }); yield return d.Move(new Vector2(3, 3)); _g.Fight(set, r => { }); BattleView b = null; IEnumerator Until(string what) { float end = Time.realtimeSinceStartup + 40; while ((b == null || b.Waiting != what) && Time.realtimeSinceStartup < end) { b = _g.Battle; yield return null; } if (b == null || b.Waiting != what) Debug.LogError("the fight does not wait for " + what); yield return new WaitForSecondsRealtime(1.7f); }
            Vector2 Place(Fighter f) { Vector2 m = b.Middle(f), more = Ui.Spare; return new Vector2((m.x + more.x) / Ui.Unit, Screen.height - (m.y + more.y) / Ui.Unit); } yield return Until("command"); if (b == null) yield break; yield return d.Press(Key.Enter); yield return Until("target"); Fighter meant = b.Aimed, other = b.Rules.Enemies.FirstOrDefault(f => f.Active && f != meant); if (meant == null || other == null) { Debug.LogError("nobody to aim at"); yield break; } Vector2 spot = Place(other); /* the camera is another one while an order is chosen */
            yield return d.Press(Key.Escape); yield return Until("command"); yield return d.Move(spot); yield return d.Press(Key.Enter); yield return Until("target"); Expect(b.Aimed == meant, $"the one who is meant is aimed at first: {b.Aimed?.Id} of {meant.Id}, the mouse lies on {other.Id}"); yield return d.Move(d.At + new Vector2(4, 0)); Expect(b.Aimed == other, $"a mouse that is moved aims at its own: {b.Aimed?.Id}, at {d.At} for {Place(other)}"); yield return d.Press(Key.Escape); yield return Until("command");
            RectTransform hit = _g.Ui.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "BtnArticle" && r.gameObject.activeInHierarchy); if (hit == null || !hit.GetComponent<UnityEngine.UI.Button>().interactable) { Debug.LogError("nothing to use in a fight"); yield break; } yield return d.Move(Spot(hit).center); yield return d.Click(); yield return Until("list"); ListView l = _g.Ui.GetComponentsInChildren<ListView>().First(); Vector2 Of(int i) { ListRow q = l.GetComponentsInChildren<ListRow>().FirstOrDefault(x => x.Index == i); return q == null ? new Vector2(3, 3) : Spot(q.transform).center; }
            yield return d.Move(Of(1)); int at = l.Selected; yield return d.Press(Key.DownArrow, 3); Expect(at == 1 && l.Selected == 4 && l.Over < 4, $"three things down in a fight: {at} -> {l.Selected} of {l.Rows.Count}, the mouse lies on {l.Over}"); yield return d.Move(d.At + new Vector2(9, 0)); Expect(l.Selected == l.Over && l.Over >= 1, $"a mouse that is moved takes its row there too: {l.Selected}"); yield return d.Press(Key.Escape);
        }
        /// -settings Q02/Q02 -parts marks: whoever goes on with keys or a gamepad sees what is meant, and what comes to lie under a resting mouse is not chosen. In the usual run only the settings.
        IEnumerator Marked(bool all)
        {
            var d = new Desk(); yield return Wait(2); if (all)
            {
                yield return MarkedTitle(d); string[] p = Arg("-settings").Split((char)47); _g.CloseWindows(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; yield return Fresh(p[0], p[1], int.Parse(Arg("-progress") ?? "80100")); for (int i = 0; i < 4; i++) { _g.State.Team[i] = true; _g.Party.SetLevel(i, 30); } _g.Safe = 1000; yield return Wait(5);
            }
            yield return MarkedLines(d); if (all) { _g.CloseWindows(); yield return Wait(2); yield return MarkedRows(d); yield return MarkedFight(d); } d.Clear(); yield return null;
        }
    }
}
