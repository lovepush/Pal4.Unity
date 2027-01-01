// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended tests of the three rounds of questions: with the mouse, with keys and a gamepad, and what a new game gives for them.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -quiz mouse | keys | gifts: everything is pressed on devices, from the title to the title.
        IEnumerator QuizTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); string part = Arg("-quiz"); for (int i = 0; i < 3; i++) PlayerPrefs.DeleteKey(Options.Root + "quiz." + i); QuizWindow.Told = false;
            if (part == "gifts") { yield return Gifts(); Finish(); yield break; } var d = new Desk(); yield return Wait(2); if (part == "mouse") yield return ByMouse(d); else yield return ByKeys(d); d.Clear(); yield return null; Finish();
        }
        QuizWindow Asker => _g.Windows.OfType<QuizWindow>().FirstOrDefault(); IEnumerator On(Desk d, Transform t) { yield return d.Move(t == null ? new Vector2(3, 3) : Spot(t).center); yield return d.Click(); } IEnumerator On(Desk d, string control) => On(d, Asker?.View.At(control));
        Transform Box() => _g.Ui.MenuOpen ? _g.Ui.GetComponentsInChildren<RectTransform>().LastOrDefault(r => r.name == "menu") : null; bool Panel() => Asker != null && Asker.View.At("PanelQuestion").gameObject.activeInHierarchy;
        IEnumerator FromTitle(Desk d, bool mouse)
        {
            int to = _g.TitleButtons.IndexOf("BtnQuest"), many = _g.TitleButtons.Count; if (mouse) yield return On(d, _g.Ui.GetComponentsInChildren<TitleLook>()[to].transform); else { yield return d.Move(new Vector2(3, 3)); yield return d.Press(Key.DownArrow, (to - _g.Ui.TitleFocus + many) % many); yield return d.Press(Key.Enter); } yield return Wait(3); Expect(Asker != null, "the title opens the questions");
        }
        void Stands(string what, int round, int at, int chosen, bool asks = true) { QuizWindow q = Asker; Expect(q != null && q.Asks == asks && Panel() == asks && q.Now == round && (!asks || q.At == at && q.Chosen == chosen), $"{what}: round {q?.Now} of {round}, question {q?.At} of {at}, answer {q?.Chosen} of {chosen}, asks {q?.Asks}, seen {Panel()}"); }
        IEnumerator Take(Desk d, string by, int n)
        {
            QuizWindow q = Asker; int at = q.At; if (by == "mouse") yield return On(d, "StaticAnswer" + n); else if (by == "pad") yield return d.Press(n < q.Chosen ? GamepadButton.DpadUp : GamepadButton.DpadDown, Mathf.Abs(n - q.Chosen)); else yield return d.Press(n < q.Chosen ? Key.UpArrow : Key.DownArrow, Mathf.Abs(n - q.Chosen));
            if (q.At != at || q.Chosen != n) Debug.LogError($"wrong: to choose an answer ({by}): question {at} -> {q.At}, answer {q.Chosen} of {n}"); for (int i = 1; i < 4; i++) if (q.View.Marked("StaticAnswer" + i) != (i == n)) Debug.LogError($"wrong: the mark of answer {i}, {n} is chosen ({by})");
            if (by == "mouse") yield return On(d, "BtnOk"); else if (by == "pad") yield return d.Press(GamepadButton.South); else yield return d.Press(Key.Enter);
        }
        /// One round from its first question to the word at its end; one answer may be wrong.
        IEnumerator WholeRound(Desk d, string by, int round, int wrong = -1)
        {
            QuizWindow q = Asker; Stands($"round {round + 1} begins ({by})", round, 0, 1); if (q == null) yield break; List<string> told = _g.Sound.Told; told.Clear(); int many = q.Left; bool had = QuizWindow.Passed(round);
            for (int i = 0; i < many; i++) { yield return Take(d, by, i == wrong ? q.Solution % 3 + 1 : q.Solution); if (i + 1 < many && q.At != i + 1) Debug.LogError($"wrong: after question {i} comes {q.At} ({by})"); }
            bool heard = false; float end = Time.realtimeSinceStartup + 1.5f; while (wrong < 0 && !heard && Time.realtimeSinceStartup < end) { foreach (AudioSource a in _g.Sound.GetComponents<AudioSource>()) if (a.isPlaying && !a.loop && a.clip != null && a.clip.length > 0.8f && a.volume > 0) { var x = new float[a.clip.samples * a.clip.channels]; heard |= a.clip.GetData(x, 0) && x.Max() > 0.05f; } yield return null; }
            yield return Wait(3); string said = Box() == null ? "" : string.Join(" ", Box().GetComponentsInChildren<Text>().Select(t => t.text)).Replace("\n", " "), word = _g.Text("GameString", wrong < 0 ? 215 : 216), count = $"{(wrong < 0 ? many : many - 1)}/{many}"; int cheers = told.Count(s => s.Equals("WA23", StringComparison.OrdinalIgnoreCase)); yield return Shot($"{by}_{round}_{(wrong < 0 ? "all" : "one_wrong")}");
            Expect(many == 10 && said.Contains(word) && said.Contains(count), $"round {round + 1} ({by}): {said}"); Expect(cheers == (wrong < 0 ? 1 : 0) && heard == wrong < 0, $"the sound of a round without a mistake: {cheers} times, it plays {heard}"); Expect(!told.Any(s => s.ToLowerInvariant() is string l && (l == "wa24" || l == "wa26" || l == "wa27")), "no sound of the board games: " + string.Join(" ", told.Distinct())); Expect(QuizWindow.Passed(round) == (had || wrong < 0), $"round {round + 1} is remembered: {QuizWindow.Passed(round)}");
            if (by == "mouse") yield return On(d, Box()?.GetComponentInChildren<Button>()?.transform); else if (by == "pad") yield return d.Press(GamepadButton.East); else yield return d.Press(wrong < 0 ? Key.Enter : Key.Escape); yield return Wait(3); Expect(!_g.Ui.MenuOpen, "the word is put away"); Stands("then a round can be chosen", round, 0, 1, false);
        }

        IEnumerator ByMouse(Desk d)
        {
            yield return FromTitle(d, true); var page = Top as TutorialWindow; Expect(page != null && page.Words.Contains("仙剑问答"), "the first time the rounds are explained: " + page?.Words.Replace((char)10, (char)32)); yield return Shot("explained"); yield return On(d, page?.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "BtnOk")?.transform); yield return Wait(2); Expect(Top is QuizWindow, "the page is put away"); Stands("the first round is open", 0, 0, 1); yield return Shot("question");
            for (int i = 0; i < 3; i++) yield return On(d, "StaticAnswer1"); Stands("three presses on the answer that is chosen already", 0, 0, 1); yield return On(d, "StaticAnswer3"); yield return On(d, "StaticAnswer3"); Stands("two presses on the third", 0, 0, 3);
            for (int i = 0; i < 3; i++) yield return Take(d, "mouse", Asker.Solution); yield return On(d, "BtnHistory"); Stands("a press on the round that is open", 0, 3, 1); yield return On(d, "BtnWorld"); Stands("another round", 2, 0, 1); yield return On(d, "BtnHistory");
            yield return WholeRound(d, "mouse", 0, 4); Expect(!QuizWindow.Passed(0), "one mistake is one too many"); yield return Shot("choice"); foreach (string tab in new[] { "BtnHistory", "BtnStory", "BtnWorld" }) { yield return On(d, tab); yield return WholeRound(d, "mouse", Array.IndexOf(new[] { "BtnHistory", "BtnStory", "BtnWorld" }, tab)); }
            yield return On(d, "BtnClose"); yield return Wait(3); Expect(Asker == null && _g.Ui.TitleShown, "back at the title"); yield return FromTitle(d, true); Expect(Top is QuizWindow, "the second time nothing is explained"); yield return On(d, "BtnClose"); yield return Wait(2);
        }
        IEnumerator ByKeys(Desk d)
        {
            Options.Hints = false; yield return FromTitle(d, false); Expect(Top is QuizWindow && !QuizWindow.Told, "nothing is explained while the hints are off"); yield return d.Press(Key.UpArrow); Stands("up from the first answer", 0, 0, 1); yield return d.Press(Key.DownArrow, 4); Stands("down to the last answer", 0, 0, 3); yield return d.Press(Key.RightArrow); Stands("another round while nothing is answered", 1, 0, 1); yield return d.Press(Key.LeftArrow, 2); Stands("and round the corner", 2, 0, 1); yield return d.Press(Key.RightArrow);
            for (int i = 0; i < 2; i++) yield return Take(d, "keys", Asker.Solution); foreach (Key k in new[] { Key.LeftArrow, Key.RightArrow, Key.Tab, Key.PageUp }) { yield return d.Press(k); Stands(k + " in the middle of a round", 0, 2, 1); } yield return d.Press(GamepadButton.DpadRight); Stands("a gamepad in the middle of a round", 0, 2, 1);
            yield return d.Press(Key.Escape); Stands("Escape leads to the choice", 0, 0, 1, false); Expect(Asker?.View.Focus == "BtnHistory", "the round that was open is meant: " + Asker?.View.Focus); yield return d.Press(Key.Enter); yield return WholeRound(d, "keys", 0); yield return d.Press(Key.RightArrow); Stands("the next round is meant", 1, 0, 1, false); yield return Shot("choice"); yield return d.Press(Key.Enter); yield return WholeRound(d, "keys", 1); yield return d.Press(Key.Enter); yield return WholeRound(d, "keys", 1, 9); yield return d.Press(GamepadButton.DpadRight); yield return d.Press(GamepadButton.South); yield return WholeRound(d, "pad", 2);
            yield return d.Press(Key.Escape); yield return Wait(3); Expect(Asker == null && _g.Ui.TitleShown && _g.TitleButtons[_g.Ui.TitleFocus] == "BtnQuest", "Escape once more leads to the title"); Options.Hints = true; yield return d.Press(Key.Enter); yield return Wait(3); Expect(Top is TutorialWindow, "with the hints on again the rounds are explained"); yield return d.Press(Key.Enter); Stands("the key that puts the page away answers nothing", 0, 0, 1); yield return d.Press(Key.Escape, 2); yield return Wait(2); Expect(Asker == null, "left again");
        }
        /// What lies at the bow for every round: nothing, one of them, all.
        IEnumerator Gifts()
        {
            var things = new[] { new[] { 3030, 10, 3065, 3 }, new[] { 3006, 10, 3062, 5 }, new[] { 3004, 5, 3055, 5 } }; var worn = new[] { 3666, 3669, 0 }; Party p = _g.Party; int Has(int id) => id == 0 ? 0 : _g.State.Count(id) + Enumerable.Range(0, 6).Count(i => p.Worn(0, i) == id);
            foreach (int set in new[] { 0, 1, 2, 4, 7 })
            {
                for (int i = 0; i < 3; i++) PlayerPrefs.SetInt(Options.Root + "quiz." + i, set >> i & 1); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; yield return Fresh("Q01", "N01", 10201); _g.State.Team[0] = true; int[] all = things.SelectMany(t => new[] { t[0], t[2] }).Concat(worn).Append(3182).Distinct().ToArray(); Dictionary<int, int> had = all.ToDictionary(id => id, Has); if (!_g.Scripts.Push("Q01", "func2002")) { Debug.LogError("no such part"); yield break; }
                Time.timeScale = 8; float end = Time.realtimeSinceStartup + 45; while ((_g.Scripts.Busy || _g.Loading) && Time.realtimeSinceStartup < end) { if (_g.Ui.DialogOpen) { _g.Ui.CompleteText(); _g.Ui.CloseTalk(); _g.Sound.StopVoice(); _dialogs++; } yield return null; } Time.timeScale = 1; Expect(_g.State.Shared[0] == 10300, $"the story goes on: {_g.State.Shared[0]}"); string Got(int id) => $"{id} x{Has(id) - had[id]}";
                for (int i = 0; i < 3; i++) { bool yes = (set >> i & 1) != 0; int[] t = things[i]; Expect(Has(t[0]) - had[t[0]] == (yes ? t[1] : 0) && Has(t[2]) - had[t[2]] == (yes ? t[3] : 0) && (worn[i] == 0 || Has(worn[i]) - had[worn[i]] == (yes ? 1 : 0)), $"rounds {Convert.ToString(set, 2)}, the present for round {i + 1}: {Got(t[0])} {Got(t[2])}{(worn[i] == 0 ? "" : " " + Got(worn[i]))}"); } int cakes = Enumerable.Range(0, 3).Count(i => (set >> i & 1) != 0); Expect(Has(3182) - had[3182] == cakes, $"and one cake for each: {Got(3182)}");
            }
        }
    }
}

