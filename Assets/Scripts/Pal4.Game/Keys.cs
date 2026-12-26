// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The keys of the keyboard (and the middle and side buttons of the mouse), which the player may change.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Pal4.Game
{
    public enum Deed { Forward, Back, Left, Right, Walk, March, Confirm, Use, Menu, Next, Prev, Extra, Again, Skill, Mark, Map, TurnLeft, TurnRight, Page1, Page2, Page3, Page4, Page5, Page6, Page7 }

    /// One key belongs to one deed. Some deeds have a second key that always works, unless the player gives it to another deed: nobody can lock himself out of the menus.
    public static class Keys
    {
        /// Buttons of the mouse stand behind the keys of the keyboard. The left and the right one keep their work.
        public const int Middle = 1001, Rear = 1002, Front = 1003;
        static readonly (Deed deed, string title, int key, Key also)[] All =
        {
            (Deed.Forward, "向前走", (int)Key.W, Key.UpArrow), (Deed.Back, "向后走", (int)Key.S, Key.DownArrow), (Deed.Left, "向左走", (int)Key.A, Key.LeftArrow), (Deed.Right, "向右走", (int)Key.D, Key.RightArrow), (Deed.Walk, "按住慢走", (int)Key.LeftShift, Key.None), (Deed.March, "自动行走", Middle, Key.None),
            (Deed.Confirm, "确认、交谈、跳跃", (int)Key.Space, Key.Enter), (Deed.Use, "确认（第二键）", (int)Key.E, Key.None), (Deed.Menu, "菜单、返回", (int)Key.Escape, Key.Escape), (Deed.Next, "换领队、下一页", (int)Key.Tab, Key.PageDown), (Deed.Prev, "上一页", (int)Key.PageUp, Key.None), (Deed.Extra, "换分类、换人上场", (int)Key.F, Key.None), (Deed.Again, "走跑切换、重复行动", (int)Key.R, Key.None),
            (Deed.Skill, "场景技能", (int)Key.C, Key.None), (Deed.Mark, "放路标", (int)Key.V, Key.None), (Deed.Map, "小地图", (int)Key.M, Key.None), (Deed.TurnLeft, "镜头左转", (int)Key.Z, Key.None), (Deed.TurnRight, "镜头右转", (int)Key.X, Key.None),
            (Deed.Page1, "菜单：状态", (int)Key.F1, Key.None), (Deed.Page2, "菜单：物品", (int)Key.F2, Key.None), (Deed.Page3, "菜单：装备", (int)Key.F3, Key.None), (Deed.Page4, "菜单：仙术", (int)Key.F4, Key.None), (Deed.Page5, "菜单：锻造", (int)Key.F5, Key.None), (Deed.Page6, "菜单：任务", (int)Key.F6, Key.None), (Deed.Page7, "菜单：系统", (int)Key.F7, Key.None)
        };
        public static IEnumerable<Deed> Deeds => All.Select(x => x.deed); public static string Title(Deed d) => All[(int)d].title;
        static int[] _keys; static bool[] _alsoBlocked; static string Save(Deed d) => Options.Root + "key." + d;
        static int[] Now { get { if (_keys == null) { _keys = new int[All.Length]; for (int i = 0; i < _keys.Length; i++) { int v = PlayerPrefs.GetInt(Save((Deed)i), All[i].key); _keys[i] = Known(v) ? v : All[i].key; } RebuildAlso(); } return _keys; } }
        static void RebuildAlso() { _alsoBlocked = new bool[All.Length]; for (int i = 0; i < All.Length; i++) { int a = (int)All[i].also; _alsoBlocked[i] = a == 0 || Array.IndexOf(_keys, a) >= 0; } }
        static bool Known(int v) => v >= Middle && v <= Front || v > 0 && v < 1000 && Enum.IsDefined(typeof(Key), (Key)v);
        public static int Of(Deed d) => Now[(int)d]; public static bool Changed => All.Any(x => Of(x.deed) != x.key);
        /// Gives a key to a deed. Another deed that had it gets the old key of this one, so that none is left without; that one is returned.
        public static Deed? Bind(Deed d, int key)
        {
            int was = Of(d); if (!Known(key) || was == key) return null; Deed? other = null; foreach (Deed x in Deeds) if (x != d && Of(x) == key) { other = x; Put(x, was); } Put(d, key); RebuildAlso(); PlayerPrefs.Save(); return other;
        }
        static void Put(Deed d, int key) { Now[(int)d] = key; if (key == All[(int)d].key) PlayerPrefs.DeleteKey(Save(d)); else PlayerPrefs.SetInt(Save(d), key); }
        public static void Reset() { foreach (Deed d in Deeds) Put(d, All[(int)d].key); RebuildAlso(); PlayerPrefs.Save(); }

        static ButtonControl Button(int key)
        {
            if (key >= Middle) { Mouse m = Mouse.current; return m == null ? null : key == Middle ? m.middleButton : key == Rear ? m.backButton : m.forwardButton; } Keyboard k = Keyboard.current; return k == null || key <= 0 ? null : k[(Key)key];
        }
        /* The way back of a telephone comes from a keyboard that is only known from its first key on, and that key is over before anybody can ask for it: it is taken from the event itself. */
        static int _back = -1; static bool _heard;
        static void Hear() { if (_heard) return; _heard = true; InputSystem.onEvent += (e, d) => { if (d is Keyboard k && (e.type == StateEvent.Type || e.type == DeltaStateEvent.Type) && k.escapeKey.ReadValueFromEvent(e, out float v) && v > 0.5f && !k.escapeKey.isPressed) _back = Time.frameCount; }; }
        /// Once at the start of a telephone's game.
        public static void Phone() { if (Application.isMobilePlatform) Hear(); }
        static bool Any(Deed d, bool down)
        {
            if (d == Deed.Menu && down && _back == Time.frameCount) return true;
            int idx = (int)d; int[] now = Now; ButtonControl b = Button(now[idx]); if (b != null && (down ? b.wasPressedThisFrame : b.isPressed)) return true;
            if (_alsoBlocked[idx]) return false; b = Button((int)All[idx].also); return b != null && (down ? b.wasPressedThisFrame : b.isPressed);
        }
        public static bool Held(Deed d) => Any(d, false); public static bool Down(Deed d) => Any(d, true); public static bool ByMouse(Deed d) => Of(d) >= Middle;
        /// The key or button that has just gone down, for the page where the keys are chosen; 0 for none.
        public static int Fresh() { Keyboard k = Keyboard.current; if (k != null) foreach (KeyControl c in k.allKeys) if (c != null && c.wasPressedThisFrame && c.keyCode != Key.Escape && c.keyCode != Key.LeftMeta && c.keyCode != Key.RightMeta && c.keyCode != Key.PrintScreen && Known((int)c.keyCode)) return (int)c.keyCode; for (int i = Middle; i <= Front; i++) { ButtonControl b = Button(i); if (b != null && b.wasPressedThisFrame) return i; } return 0; }

        static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            [Middle] = "鼠标中键", [Rear] = "鼠标后退键", [Front] = "鼠标前进键", [(int)Key.Space] = "空格", [(int)Key.Enter] = "回车", [(int)Key.Escape] = "Esc", [(int)Key.Tab] = "Tab", [(int)Key.Backspace] = "退格", [(int)Key.Delete] = "Delete", [(int)Key.Insert] = "Insert", [(int)Key.Home] = "Home", [(int)Key.End] = "End", [(int)Key.CapsLock] = "大写锁定", [(int)Key.PageUp] = "PageUp", [(int)Key.PageDown] = "PageDown",
            [(int)Key.LeftShift] = "左Shift", [(int)Key.RightShift] = "右Shift", [(int)Key.LeftCtrl] = "左Ctrl", [(int)Key.RightCtrl] = "右Ctrl", [(int)Key.LeftAlt] = "左Alt", [(int)Key.RightAlt] = "右Alt", [(int)Key.UpArrow] = "方向上", [(int)Key.DownArrow] = "方向下", [(int)Key.LeftArrow] = "方向左", [(int)Key.RightArrow] = "方向右", [(int)Key.NumpadEnter] = "小键盘回车", [(int)Key.NumpadPlus] = "小键盘+", [(int)Key.NumpadMinus] = "小键盘-", [(int)Key.NumpadMultiply] = "小键盘*", [(int)Key.NumpadDivide] = "小键盘/", [(int)Key.NumpadPeriod] = "小键盘.",
            [(int)Key.Comma] = ",", [(int)Key.Period] = ".", [(int)Key.Slash] = "/", [(int)Key.Backslash] = "\\", [(int)Key.Semicolon] = ";", [(int)Key.Quote] = "'", [(int)Key.LeftBracket] = "[", [(int)Key.RightBracket] = "]", [(int)Key.Minus] = "-", [(int)Key.Equals] = "=", [(int)Key.Backquote] = "`"
        };
        public static string NameOf(int key) { if (Names.TryGetValue(key, out string s)) return s; s = ((Key)key).ToString(); return s.StartsWith("Digit", StringComparison.Ordinal) ? s.Substring(5) : s.StartsWith("Numpad", StringComparison.Ordinal) ? "小键盘" + s.Substring(6) : s; }
        public static string Name(Deed d) => NameOf(Of(d));
        /// The four keys to walk with: WASD, or with signs between them when a name is longer.
        public static string Walks { get { var l = new[] { Deed.Forward, Deed.Left, Deed.Back, Deed.Right }.Select(Name).ToList(); return string.Join(l.All(x => x.Length == 1) ? "" : "、", l); } }
    }
}
