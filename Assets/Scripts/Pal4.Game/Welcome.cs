// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The two pages before the game: who made it and for whom, then the advice on healthy playing. Pages, colours, sizes and keys follow StartupNotice of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity), GPL-3.0.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    public static class Welcome
    {
        const string Gold = "<color=#F1D49A>", End = "</color>";
        /// What stands between { and } stays on one line.
        static readonly string[] Project =
        {
            Gold + "用户须知：" + End,
            "本项目为非官方、非商业的开源复刻项目，仅供学习交流使用。游戏原版素材版权归原著作权人所有，本项目不包含任何原版游戏资源，请自行购买正版游戏并导入游戏数据。",
            "当前复刻版游戏还处于开发测试阶段，大部分内容和实现已经完成，但是还有大量的细节和体验需要打磨、修复、优化。复刻版实现是免费提供给大家学习使用的，如果你是花钱得到的请帮我问候一下卖给你的奸商的家人们，游戏最新的进度和通知请关注作者{" + Gold + "“v依然君v@B站”" + End + "}获取第一手信息。或者加入复刻版{QQ交流群：" + Gold + "164489909" + End + "}。",
            "项目完整源码已在 {GitHub} 开源，欢迎共建。",
            "{" + Gold + "https://github.com/lovepush/Pal4.Unity" + End + "}",
        };
        static readonly string[] Healthy = { "抵制不良游戏，拒绝盗版游戏。", "注意自我保护，谨防受骗上当。", "适度游戏益脑，沉迷游戏伤身。", "合理安排时间，享受健康生活。" };
        const string Go = "点击屏幕、按空格键或手柄任意键继续";

        /// 0 when no page is shown, otherwise its number.
        public static int Page { get; private set; }
        static string Arg(string k) { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        /// Tests start at once, but for the one that looks at these pages.
        public static bool Wanted => Arg("-autotest") == null || Arg("-notice") != null;
        static Font _font; static Font Face(Ui ui) { if (_font == null) _font = Resources.Load<Font>("Fonts/NoticeKai"); return _font != null ? _font : ui.Font; }

        /// Both pages, one after the other; each waits for a press of its own.
        public static IEnumerator Show(Ui ui)
        {
            RectTransform root = Sheet(ui, "welcome", new Color32(13, 29, 33, 255)); var lines = new List<Text>(); Text hint = Line(ui, root, new Color32(159, 196, 189, 255), TextAnchor.MiddleCenter); hint.text = Go;
            try
            {
                for (Page = 1; Page <= 2; Page++)
                {
                    bool first = Page == 1; foreach (Text t in lines) { t.gameObject.SetActive(false); UnityEngine.Object.Destroy(t.gameObject); } lines.Clear();
                    string[] words = first ? Project : Healthy; for (int i = 0; i < words.Length; i++) lines.Add(Line(ui, root, first ? new Color32(235, 239, 227, 255) : new Color32(241, 212, 154, 255), first && i > 0 ? TextAnchor.UpperLeft : TextAnchor.UpperCenter));
                    Rect was = default; Vector2 size = default;
                    do { Rect safe = Screen.safeArea; Vector2 now = root.rect.size; if (now.x > 0 && now.y > 0 && (safe != was || now != size)) { Lay(lines, words, hint, now, safe, first); was = safe; size = now; } /* a page is seen before the next press counts */ yield return null; } while (!Pressed());
                }
            }
            finally { Page = 0; if (root != null) { root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); } }
        }

        /// The grey page with one sentence, while the files are opened.
        public sealed class Wait
        {
            readonly RectTransform _root; readonly Text _t; public Wait(Ui ui, string text) { _root = Sheet(ui, "opening", new Color32(34, 34, 34, 255)); _t = Line(ui, _root, Color.white, TextAnchor.MiddleCenter); _t.rectTransform.sizeDelta = new Vector2(780, 60); Say(text); }
            public void Say(string text) { _t.text = text; float h = _root.rect.height; _t.fontSize = Mathf.RoundToInt((h > 0 ? h : 600) * 22 / 768); } public void Close() { if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); }
        }

        static RectTransform Sheet(Ui ui, string name, Color32 colour) { RectTransform r = ui.Layer(name, out RectTransform stage); UnityEngine.Object.Destroy(stage.gameObject); r.gameObject.AddComponent<Picture>().color = colour; return r; }
        static Text Line(Ui ui, RectTransform root, Color32 colour, TextAnchor a)
        {
            Text t = Ui.Box("line", root).gameObject.AddComponent<Text>(); RectTransform r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = Vector2.one * 0.5f; t.font = Face(ui); t.color = colour; t.alignment = a; t.supportRichText = true; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = 1.12f; return t;
        }

        /// The same shares of the screen as in Pal3.Unity: the text takes 78 % of the height at most and gets smaller when it needs more.
        static void Lay(List<Text> lines, string[] words, Text hint, Vector2 size, Rect safe, bool first)
        {
            var screen = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height)); if (safe.width <= 0 || safe.height <= 0) safe = new Rect(Vector2.zero, screen); Vector2 k = size / screen, middle = safe.center * k - size * 0.5f; float height = safe.height * k.y, width = Mathf.Min(safe.width * k.x * 0.86f, height * 1.55f), most = height * 0.78f;
            float columns = Mathf.Clamp(24 * width / height, 21, 36); int font = Mathf.Max(1, Mathf.FloorToInt(first ? width / columns : Mathf.Min(width / 16, height / 15))); float all, gap; var tall = new float[lines.Count];
            for (; ; font--)
            {
                all = 0; gap = font * (first ? 0.5f : 0.66f); for (int i = 0; i < lines.Count; i++) { Text t = lines[i]; t.fontSize = first && i == 0 ? Mathf.RoundToInt(font * 1.45f) : font; t.text = Wrap(words[i], t.font, width / t.fontSize); t.rectTransform.sizeDelta = new Vector2(width, 10); all += tall[i] = t.preferredHeight; } all += gap * (lines.Count - 1); if (all <= most || font <= 6) break;
            }
            float y = middle.y + height * 0.035f + all / 2; for (int i = 0; i < lines.Count; i++) { lines[i].rectTransform.sizeDelta = new Vector2(width, tall[i]); lines[i].rectTransform.anchoredPosition = new Vector2(middle.x, y - tall[i] / 2); y -= tall[i] + gap; }
            hint.fontSize = Mathf.Max(6, Mathf.FloorToInt(Mathf.Min(width / 25, height / 31))); hint.rectTransform.sizeDelta = new Vector2(width, height * 0.08f); hint.rectTransform.anchoredPosition = middle - Vector2.up * (height * 0.425f);
        }

        const string NotFirst = "，。、；：！？）”’》", NotLast = "（“‘《";
        /// Breaks the lines as Chinese is set: anywhere, but no line begins with a full stop or a comma.
        internal static string Wrap(string s, Font f, float ems)
        {
            const int Px = 32; f.RequestCharactersInTexture(s, Px); float Wide(char c) => f.GetCharacterInfo(c, out CharacterInfo i, Px) ? i.advance / (float)Px : 1; var pieces = new List<(string text, float wide)>(); var p = new StringBuilder(); float w = 0; bool together = false, tag = false; char last = ' ';
            void Cut() { if (p.Length > 0) pieces.Add((p.ToString(), w)); p.Clear(); w = 0; }
            foreach (char c in s)
            {
                if (tag) { p.Append(c); if (c == '>') tag = false; continue; } if (c == '<') { tag = true; p.Append(c); continue; }
                if (c == '{') { if (NotLast.IndexOf(last) < 0) Cut(); together = true; last = '{'; continue; } if (c == '}') { together = false; last = '}'; continue; }
                if (!together && last != '{' && NotFirst.IndexOf(c) < 0 && NotLast.IndexOf(last) < 0 && !(c < 128 && last < 128 && c != ' ' && last != ' ' && last != '}')) Cut(); p.Append(c); w += Wide(c); last = c;
            }
            Cut(); var o = new StringBuilder(); float x = 0; foreach ((string text, float wide) in pieces) { if (x > 0 && x + wide > ems + 0.01f) { o.Append('\n'); x = 0; } o.Append(x == 0 ? text.TrimStart(' ') : text); x += wide; } return o.ToString();
        }

        /// Space, a click, a touch or any button of a gamepad. Moving a stick is not a press, and half a pull of a trigger counts only once.
        static int _touch; static bool Pressed()
        {
            /* a telephone knows its screen only from the first touch on, which is then over before anybody could see it go down */ int touch = Touchscreen.current?.primaryTouch.touchId.ReadValue() ?? 0; if (touch != 0 && touch != _touch) { _touch = touch; return true; }
            Mouse m = Mouse.current; if (Keyboard.current?.spaceKey.wasPressedThisFrame == true || m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame)) return true;
            foreach (Gamepad pad in Gamepad.all) foreach (InputControl c in pad.allControls) { if (!(c is ButtonControl b) || b.parent is StickControl || pad is DualShockGamepad && (b.name == "leftTriggerButton" || b.name == "rightTriggerButton")) continue; if (b.wasPressedThisFrame) return true; } return false;
        }
    }

    public sealed partial class AutoTest
    {
        /// -notice 1: both pages in several shapes, what turns them and what does not, and the way to the title.
        public static bool BeginNotice(Main g) { string d = Arg("-autotest"); if (d == null || Arg("-notice") == null) return false; System.IO.Directory.CreateDirectory(d); var t = g.gameObject.AddComponent<AutoTest>(); t._g = g; t._dir = d; GameState.Folder = d; t.OffScreen(); Application.logMessageReceived += t.OnLog; g.StartCoroutine(t.NoticeTest()); return true; }
        IEnumerator NoticeTest()
        {
            Devices(out Action back); Keyboard k = InputSystem.AddDevice<Keyboard>(); Mouse m = InputSystem.AddDevice<Mouse>(); Gamepad p = InputSystem.AddDevice<Gamepad>(); k.MakeCurrent(); m.MakeCurrent(); yield return Wait(5);
            IEnumerator Views(string n) { foreach ((int w, int h) in new[] { (1280, 720), (2560, 1440), (2560, 1080), (960, 720), (720, 1280) }) { Reshape(w, h); yield return Wait(4); yield return Shot($"{n}_{w}x{h}"); Fits(n + " " + w + "x" + h); } Reshape(1280, 720); yield return Wait(3); }
            Expect(Welcome.Page == 1, "the first page"); var f = Resources.Load<Font>("Fonts/NoticeKai"); Expect(f != null, "the font"); yield return Views("project"); foreach (Text t in _g.Ui.GetComponentsInChildren<Text>()) foreach (char c in t.text) if (c > ' ' && !f.HasCharacter(c)) Debug.LogError("no letter " + c);
            InputSystem.QueueStateEvent(p, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = Vector2.right }); yield return Wait(4); Expect(Welcome.Page == 1, "a stick does not turn the page"); InputSystem.QueueStateEvent(p, new UnityEngine.InputSystem.LowLevel.GamepadState()); InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.A)); yield return Wait(4); Expect(Welcome.Page == 1, "another key does not turn the page");
            InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.Space)); yield return Wait(8); Expect(Welcome.Page == 2, "space held turns one page"); InputSystem.QueueStateEvent(k, new UnityEngine.InputSystem.LowLevel.KeyboardState()); yield return Views("healthy"); foreach (Text t in _g.Ui.GetComponentsInChildren<Text>()) foreach (char c in t.text) if (c > ' ' && !f.HasCharacter(c)) Debug.LogError("no letter " + c);
            if (Arg("-notice") == "pad") InputSystem.QueueStateEvent(p, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South)); else InputSystem.QueueStateEvent(m, new UnityEngine.InputSystem.LowLevel.MouseState { position = new Vector2(640, 300) }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            float t0 = Time.realtimeSinceStartup; bool seen = false; while (!_g.Ui.TitleOpen && Time.realtimeSinceStartup - t0 < 40) { if (!seen && Welcome.Page == 0) { seen = true; yield return Shot("opening"); } yield return null; } InputSystem.QueueStateEvent(m, new UnityEngine.InputSystem.LowLevel.MouseState()); InputSystem.QueueStateEvent(p, new UnityEngine.InputSystem.LowLevel.GamepadState());
            Expect(Welcome.Page == 0 && _g.Ui.TitleOpen, "the title after both pages"); yield return new WaitForSecondsRealtime(1.5f); Expect(!_g.InGame && _g.Windows.Count == 0, "the press chooses nothing on the title"); yield return Shot("title"); Note("built with " + RunInfo.Brief(0));
            if (Application.platform == RuntimePlatform.WindowsPlayer) { string at = System.IO.Path.GetFullPath(_dir); Expect(Pal4.Core.FolderDialog.Open("test", at, true) == at, "the folder dialog can be made"); Expect(Pal4.Core.Program.Start(System.IO.Path.Combine(Environment.SystemDirectory, "rundll32.exe"), at), "another program can be started"); }
            foreach (string n in new[] { "welcome", "opening" }) foreach (Transform t in _g.Ui.GetComponentsInChildren<Transform>(true)) if (t.name == n) Debug.LogError("left behind: " + n); InputSystem.RemoveDevice(k); InputSystem.RemoveDevice(m); InputSystem.RemoveDevice(p); back(); Finish();
        }
        void Fits(string where)
        {
            Rect all = ((RectTransform)_g.Ui.transform).rect; var texts = _g.Ui.GetComponentsInChildren<Text>().Where(t => t.transform.parent.name == "welcome").ToList(); float low = float.MaxValue; bool ok = texts.Count > 0; foreach (Text t in texts.OrderByDescending(t => t.rectTransform.anchoredPosition.y)) { RectTransform r = t.rectTransform; float top = r.anchoredPosition.y + r.sizeDelta.y / 2, bottom = top - r.sizeDelta.y; ok &= t.preferredWidth <= r.sizeDelta.x * 1.02f && t.preferredHeight <= r.sizeDelta.y * 1.02f && top <= all.height / 2 && bottom >= -all.height / 2 && top <= low + 0.5f; low = bottom; }
            Expect(ok, $"{where}: all lines inside, none over another; letters {string.Join("/", texts.Select(t => t.fontSize))} of {all.height:0}");
        }
    }
}
