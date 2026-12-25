// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The settings of the PAL3 version (https://github.com/0x7c13/Pal3.Unity, GPL-3.0) in the frames and with the buttons of PAL4.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    public sealed class SettingsWindow : GameWindow
    {
        /// One line: a name, a few words about it, and a value to go through, a handle to pull, or a button to press.
        sealed class Line { public string Title, Hint = ""; public Func<string> Value; public Action<int> Turn; public Action Press; public Func<float> Get; public Action<float> Set; public bool Off; public (string text, Action act)[] More; }
        public static readonly string[] Pages = { "画面", "声音", "操作", "按键", "游戏", "数据与存档", "插件管理" }; public const int Sounds = 1, Control = 2, Keyboard = 3, Play = 4, Data = 5, Mods = 6; static readonly string[] Views = { "显示与清晰度", "视觉效果" }; static readonly Color Pale = new Color(0.13f, 0.28f, 0.42f), Head = new Color(0.03f, 0.16f, 0.3f);
        public int Start; public int Page { get; private set; } = -1; public int View { get; private set; } int _row, _from; readonly Button[] _tabs = new Button[Pages.Length]; /* the deed that waits for its new key */ Deed? _ask; RectTransform _body; readonly List<Line> _lines = new List<Line>(); readonly List<(Button plate, Text value, Picture bar, Slide slide)> _shown = new List<(Button, Text, Picture, Slide)>(); Text _foot; float _next; public IEnumerable<string> Titles => _lines.Select(l => l.Title); protected override float Dim => 0.55f;
        const float Left = 234, Wide = 474, Top = 104, High = 47;
        protected override void Build()
        {
            Picture Art(string set, string image, float x, float y, float w, float h, Color plain) { Sprite s = Atlas.Get(set, image); var p = Ui.Picture(Stage, s, x, y, w, h); if (s == null) p.color = plain; return p; }
            var glass = new Color(0.62f, 0.82f, 0.93f, 0.97f); Art("kuang20", "kuang12", 80, 85, 640, 410, glass); Art("kuang0", "kuang11", 80, 50, 640, 38, glass); Art("kuang0", "kuang13", 80, 494, 640, 12, glass); Ui.Words(Stage, "游戏设置", 80, 52, 640, 34, 20, TextAnchor.MiddleCenter, Head); var line = Ui.Picture(Stage, null, 222, 96, 1.5f, 392); line.color = new Color(0.2f, 0.45f, 0.6f, 0.5f);
            for (int i = 0; i < _tabs.Length; i++) { int n = i; _tabs[i] = Ui.Plate(Stage, Pages[i], 88, 104 + i * 44, 126, 30, 16, () => Show(n)); } _foot = Ui.Words(Stage, "", Left, 466, Wide, 22, 12, TextAnchor.MiddleLeft, Pale);
            Art("jingquedianji0", "chaanniu", 336, 498, 129, 54, Color.clear); Sprite x3 = Atlas.Get("gy0", "youxiaanniu3"); var shut = Ui.Picture(Stage, x3, 382, 505, 40, 40); shut.raycastTarget = true; var b = shut.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; b.transition = Selectable.Transition.SpriteSwap; b.spriteState = new SpriteState { highlightedSprite = Atlas.Get("gy0", "youxiaanniu1"), pressedSprite = Atlas.Get("gy0", "youxiaanniu2") }; b.onClick.AddListener(() => { Ui.Heard(); Close(); }); if (x3 == null) { shut.color = new Color(0.3f, 0.6f, 0.75f); Ui.Words(shut.transform, "×", 0, 0, 40, 40, 22, TextAnchor.MiddleCenter); }
            Show(Start);
        }
        public override void Redraw() { int p = Page, v = View, r = _row, f = _from; Wipe(); _body = null; Page = -1; Start = p; Build(); View = v; _row = r; _from = f; Draw(); }
        public void Show(int page, int view = 0) { page = (page + _tabs.Length) % _tabs.Length; _ask = null; if (page != Page || view != View) { _row = 0; _from = 0; } Page = page; View = view; for (int i = 0; i < _tabs.Length; i++) Ui.Lit(_tabs[i], i == page); Draw(); }

        // ---- the lines of every page
        void Fill()
        {
            _lines.Clear(); void Go<T>(string title, string hint, IList<T> all, Func<T> get, Action<T> set, Func<T, string> name, bool off = false) => _lines.Add(new Line { Title = title, Hint = hint, Off = off, Value = () => name(get()), Turn = d => { int i = all.IndexOf(get()); set(all[((i < 0 ? 0 : i + d) + all.Count) % all.Count]); } }); void Switch(string title, string hint, Func<bool> get, Action<bool> set, bool off = false, string yes = "开", string no = "关") => Go(title, hint, new[] { true, false }, get, set, v => v ? yes : no, off);
            void Pull(string title, string hint, Func<float> get, Action<float> set, Func<string> value) => _lines.Add(new Line { Title = title, Hint = hint, Get = get, Set = set, Value = value }); void Do(string title, string hint, string button, Action act, bool off = false) => _lines.Add(new Line { Title = title, Hint = hint, Value = () => button, Press = act, Off = off }); Visuals see = Visuals.Instance;
            if (Page == 0 && View == 0)
            {
                Go("超分辨率", "仅列出当前设备支持的方案", see.Ready, () => Options.Method, m => { Options.Method = m; see.Rescale(); }, Visuals.Label); bool native = Options.Method == Scaling.Native; if (!native) Go("清晰度", "质量 67%，均衡 59%，性能 50%", (Sharpness[])Enum.GetValues(typeof(Sharpness)), () => Options.Sharp, q => { Options.Sharp = q; see.Rescale(); }, Visuals.Label);
                if (!native && Options.Sharp == Sharpness.Custom) Pull("渲染比例", "松开后生效", () => (Options.Scale - 0.5f) / 0.5f, v => { Options.Scale = 0.5f + v * 0.5f; see.Rescale(); }, () => Mathf.RoundToInt(Options.Scale * 100) + "%"); if (!Application.isMobilePlatform) Switch("垂直同步", "避免画面撕裂", () => Options.VSync, v => { Options.VSync = v; Visuals.Pace(); }); Go("帧率上限", Options.VSync && !Application.isMobilePlatform ? "垂直同步开启时跟随显示器" : "自动：跟随显示器刷新率", Visuals.Rates, () => Options.Rate, v => { Options.Rate = v; Visuals.Pace(); }, v => v == 0 ? "自动" : v + " 帧");
            }
            else if (Page == 0)
            {
                Switch("画面效果", Packs.All.Any(p => p.On) && Packs.Master ? "增强版使用插件中的高清界面图片" : "增强版：没有启用的画面插件，可在“插件管理”里导入", () => Options.Enhanced, v => { Options.Enhanced = v; see.Changed(true); }, false, "增强版", "原版"); if (!Options.Enhanced) return;
                Switch("环境光遮蔽", "加深墙角和物体接触处的阴影", () => Options.Occlusion, v => { Options.Occlusion = v; see.Changed(false); }); Switch("高级水面", "为水平水面启用波纹、折射和实时倒影", () => Options.Water, v => { Options.Water = v; see.Changed(false); }); Switch("火光投影", "动态阴影的运行开销较高", () => Options.Fire, v => { Options.Fire = v; see.Changed(false); });
            }
            else if (Page == Sounds) { string Loud(float v) => v < 0.005f ? "静音" : Mathf.RoundToInt(v * 100) + "%"; Pull("音乐音量", "", () => Options.Music, v => Options.Music = v, () => Loud(Options.Music)); Pull("音效音量", "", () => Options.Sound, v => { Options.Sound = v; G.Sound.Effect("wa01", 1); }, () => Loud(Options.Sound)); Switch("对话时降低音乐", "人物说话时背景音乐自动变小，说完恢复", () => Options.Duck, v => Options.Duck = v); }
            else if (Page == Control)
            {
                Pull("视角转动速度", "鼠标右键、手柄右摇杆和触屏拖动", () => (Options.TurnSpeed - 0.5f) / 1.5f, v => Options.TurnSpeed = Mathf.Round((0.5f + v * 1.5f) * 20) / 20, () => Options.TurnSpeed.ToString("0.00") + " 倍"); Go("按键提示", "提示里显示哪一种按键的名字", new[] { 0, 1, 2, 3 }, () => Options.Prompts, v => Options.Prompts = v, v => new[] { "自动", "键盘鼠标", "控制器", "触屏" }[v]); Switch("手柄震动", "命中、暴击和剧情震屏", () => Options.Rumble, v => { Options.Rumble = v; if (v) G.Rumble(0.4f, 0.6f, 0.25f); });
            }
            else if (Page == Keyboard)
            {
                foreach (Deed d in Keys.Deeds) { Deed own = d; _lines.Add(new Line { Title = Keys.Title(d), Value = () => _ask == own ? "请按键……" : Keys.Name(own), Press = () => { _ask = own; } }); } Do("全部恢复默认", "", "恢复", () => { _ask = null; Keys.Reset(); Say("按键已恢复默认"); }, !Keys.Changed);
            }
            else if (Page == Play)
            {
                Go("自动战斗", "野外遇敌时用小窗口快速战斗", new[] { 1, 2, 3 }, () => Options.Auto, v => Options.Auto = v, v => new[] { "", "开", "关", "询问" }[v]); Switch("自动剧情", "说完一句自动翻到下一句，选择仍由自己决定", () => Options.AutoStory, v => Options.AutoStory = v); Go("剧情倍速", "只在剧情里生效，语音同步加快", StoryPlay.Speeds, () => Options.StorySpeed, v => Options.StorySpeed = v, v => v.ToString("0.#") + " 倍"); Switch("长按跳过", "剧情和过场动画里按住画面 3 秒跳过", () => Options.HoldSkip, v => Options.HoldSkip = v); Go("运行信息显示", "帧率、分辨率和场景", new[] { 0, 1, 2 }, () => Options.Info, v => Options.Info = v, v => new[] { "关闭", "简洁", "详细" }[v]); Go("运行信息位置", "过场动画播放时自动隐藏", new[] { 0, 1, 2, 3, 4, 5 }, () => Options.InfoAt, v => Options.InfoAt = v, v => new[] { "顶部居中", "左上角", "右上角", "底部居中", "左下角", "右下角" }[v], Options.Info == 0); Do("脱困", G.InGame ? "卡住时移到附近能走动的地方" : "进入游戏后可用", "移动", Free, !G.CanEscape);
            }
            else if (Page == Data)
            {
                int saves = 0; for (int i = 0; i < 100; i++) if (GameState.At(i)) saves++; _lines.Add(new Line { Title = "游戏数据", Hint = Tail(GameData.Root, 44), Value = () => "打开目录", Press = () => Browse(GameData.Root) }); Do("导入数据", G.InGame ? "回到标题后可用" : "选择《仙剑奇侠传四》的游戏目录，直接使用", "选择目录", () => { Close(); G.StartCoroutine(G.Import.Again()); }, G.InGame); Do("存档", $"共有 {saves} 个", "打开目录", () => Browse(GameState.Home));
                Do("读取存档", "", "读取", () => Open<LoadWindow>(G), saves == 0 || G.Battle != null); Do("导入存档", "复制到空的存档位，不覆盖已有存档", "选择", () => G.StartCoroutine(Bring())); Do("导出存档", "选一个文件夹，把全部存档压成一个 ZIP", "选择文件夹", () => G.StartCoroutine(Export()), saves == 0);
            }
            else
            {
                Switch("使用插件", Options.Enhanced ? "全部插件的总开关" : "画面效果为“原版”时不使用插件", () => Packs.Master, v => { Packs.Master = v; see.Changed(true); }); List<Pack> all = Packs.All; const int per = 4; _from = Mathf.Clamp(_from, 0, Mathf.Max(0, (all.Count - 1) / per * per)); foreach (Pack p in all.Skip(_from).Take(per)) { Pack q = p; _lines.Add(new Line { Title = p.Title + (p.Version.Length > 0 ? "　" + p.Version : ""), Hint = Tail(p.About.Length > 0 ? p.About : p.Pictures + " 张图片", 30), Value = () => q.On ? "停用" : "启用", Press = () => { q.On = !q.On; see.Changed(true); }, More = new (string, Action)[] { ("卸载", () => Drop(q)) } }); }
                if (all.Count > per) Do($"第 {_from / per + 1} / {(all.Count - 1) / per + 1} 页", "", "下一页", () => _from = _from + per >= all.Count ? 0 : _from + per); Do("导入MOD插件", "选择插件的 ZIP 压缩包，和游戏数据无关", "选择", () => G.StartCoroutine(Add()));
            }
        }
        static string Tail(string s, int n) => s == null ? "" : s.Length <= n ? s : "…" + s.Substring(s.Length - n);
        static void Browse(string folder) { try { Application.OpenURL(new Uri(folder + Path.DirectorySeparatorChar).AbsoluteUri); } catch (Exception e) when (e is UriFormatException || e is ArgumentNullException) { Debug.LogWarning(e.Message); } }
        void Free() { G.CloseWindows(); G.Escape(); }
        void Drop(Pack p) => Ask($"确定要卸载“{p.Title}”吗？", () => { try { string to = Packs.Remove(p); Say("已卸载，文件留在 " + Path.GetFileName(Path.GetDirectoryName(to))); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("没有卸载：" + e.Message); } Visuals.Instance.Changed(true); });

        // ---- files from outside
        public string Answer; IEnumerator Pick(string title, string name, string mask, Action<string> got) { yield return null; if (Answer != null) { got(Answer); Answer = null; yield break; } if (Application.isMobilePlatform) { Say("请在电脑上使用这一项"); yield break; } string file = null; try { file = FileDialog.Open(title, "", "", $"{name} ({mask})", mask); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say(e.Message); } if (file != null) got(file); }
        public bool Working { get; private set; }
        IEnumerator Add()
        {
            if (Working) yield break; Working = true; string file = null; yield return Pick("选择画面插件", "ZIP", "*.zip", f => file = f); if (file == null) { Working = false; yield break; } Say("正在导入插件……"); string to = null, error = null, folder = Packs.Folder; Task t = Task.Run(() => { try { to = Packs.Install(file, folder); } catch (PackageException e) { error = e.Message; } catch (Exception e) when (!(e is OutOfMemoryException)) { error = e.Message; } }); while (!t.IsCompleted) yield return null;
            Working = false; Packs.Forget(); Ui.Toast(to != null ? "导入完成：" + Path.GetFileName(to) : "没有导入：" + error, 3); if (to != null) Visuals.Instance.Changed(true); else if (this != null) Draw();
        }
        IEnumerator Bring() { string file = null; yield return Pick("选择存档", "存档", "*.json", f => file = f); if (file == null) yield break; try { int slot = GameState.Import(file); Say(slot < 0 ? "存档位已满" : $"已导入到第 {slot + 1} 个存档位"); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say("不能导入：" + e.Message); } if (this != null) Draw(); }

        IEnumerator Export()
        {
            if (Working) yield break; Working = true; yield return null; string to = Answer; Answer = null; if (to == null) { if (Application.isMobilePlatform) Say("请在电脑上使用这一项"); else try { to = FolderDialog.Open("选择存放存档压缩包的文件夹", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say(e.Message); } } if (to == null) { Working = false; yield break; }
            try { Exported = GameState.Export(to, out int n); Ui.Toast($"已导出 {n} 个存档：{Exported}", 5); Debug.Log($"[saves] {n} in {Exported}"); } catch (Exception e) when (!(e is OutOfMemoryException)) { Exported = null; Say("没有导出：" + e.Message); Debug.LogWarning("[saves] " + e); } Working = false;
        }
        public string Exported { get; private set; }

        // ---- drawing
        void Draw()
        {
            if (_body != null) Destroy(_body.gameObject); _shown.Clear(); _body = Ui.Box("lines", Stage); Ui.Place(_body, 0, 0, 800, 600); Fill(); _row = Mathf.Clamp(_row, 0, Mathf.Max(0, _lines.Count - 1)); float y = Top; if (Page == 0) { for (int i = 0; i < 2; i++) { int n = i; Button b = Ui.Plate(_body, Views[i], Left + 100 + i * 140, y - 4, 130, 28, 14, () => Show(0, n)); Ui.Lit(b, n == View); } y += 34; }
            if (Page == Keyboard) { Grid(); Foot(); Mark(_row); return; }
            for (int i = 0; i < _lines.Count; i++)
            {
                int n = i; Line l = _lines[i]; Sprite light = Atlas.Get("gy0", "xuanzhekuang"); Picture area = Ui.Picture(_body, null, Left, y, Wide, High - 3); area.color = Color.clear; area.raycastTarget = true; area.gameObject.AddComponent<Over>().Enter = () => Mark(n); /* the bright line lies above the middle of its picture */ Picture bar = Ui.Picture(_body, light, Left, y + High - 16, Wide, 30); bar.color = new Color(1, 1, 1, 0); bool two = l.Hint.Length > 0; Ui.Words(_body, l.Title, Left + 12, y + (two ? 3 : 0), 270, two ? 22 : High - 4, 16, TextAnchor.MiddleLeft, l.Off ? new Color(0.3f, 0.38f, 0.45f) : Ui.Ink); if (two) Ui.Words(_body, l.Hint, Left + 12, y + 24, 300, 16, 11, TextAnchor.MiddleLeft, Pale);
                Button b = null; Text value; Slide s = null; if (l.Get != null) { value = Ui.Words(_body, l.Value(), Left + Wide - 66, y, 60, High - 4, 14, TextAnchor.MiddleRight); RectTransform at = Ui.Box("slide", _body); Ui.Place(at, Left + 238, y + 8, 164, 26); s = new Slide(Ui, at, l.Get(), v => { l.Set(v); After(false); }); }
                else { float w = l.More != null ? 72 : 138, x = Left + Wide - 8 - w; if (l.More != null) { x -= w + 6; int k = 1; foreach (var m in l.More) Ui.Plate(_body, m.text, x + (w + 6) * k++, y + 8, w, 28, 14, () => { m.act(); }); } b = Ui.Plate(_body, l.Value(), x, y + 8, w, 28, 14, () => { Mark(n); Use(l, 1); }); b.interactable = !l.Off; if (l.Off) b.targetGraphic.color = new Color(0.65f, 0.7f, 0.75f, 0.8f); value = b.GetComponentInChildren<Text>(); }
                _shown.Add((b, value, bar, s)); y += High;
            }
            Foot(); Mark(_row);
        }
        /// The keys stand in two columns: they are too many for lines of the usual height.
        const int Rows = 13; void Grid()
        {
            const float w = Wide / 2, h = 27; Sprite light = Atlas.Get("gy0", "xuanzhekuang"); for (int i = 0; i < _lines.Count; i++)
            {
                int n = i; Line l = _lines[i]; float x = Left + i / Rows * w, y = Top - 4 + i % Rows * h; Picture area = Ui.Picture(_body, null, x, y, w - 4, h); area.color = Color.clear; area.raycastTarget = true; area.gameObject.AddComponent<Over>().Enter = () => { if (_ask == null) Mark(n); }; Picture bar = Ui.Picture(_body, light, x, y + h - 12, w - 6, 20); bar.color = new Color(1, 1, 1, 0); Ui.Words(_body, l.Title, x + 6, y, 130, h, 13, TextAnchor.MiddleLeft, l.Off ? new Color(0.3f, 0.38f, 0.45f) : Ui.Ink);
                Button b = Ui.Plate(_body, l.Value(), x + w - 98, y + 2, 88, h - 4, 12, () => { Mark(n); Use(l, 1); }); b.interactable = !l.Off; if (l.Off) b.targetGraphic.color = new Color(0.65f, 0.7f, 0.75f, 0.8f); _shown.Add((b, b.GetComponentInChildren<Text>(), bar, null));
            }
        }
        /// Waits for the new key of a deed.
        void Listen() { UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current; Mouse m = Mouse.current; if (k != null && k.escapeKey.wasPressedThisFrame || m != null && m.rightButton.wasPressedThisFrame) { _ask = null; Draw(); return; } int key = Keys.Fresh(); if (key == 0) return; Deed d = _ask.Value; _ask = null; Deed? other = Keys.Bind(d, key); G.Sound.Effect("wa01", 1); if (other.HasValue) Say($"“{Keys.Title(other.Value)}”换成了 {Keys.Name(other.Value)}"); Draw(); }
        void Mark(int i) { _row = i; for (int k = 0; k < _shown.Count; k++) { _shown[k].bar.color = new Color(1, 1, 1, k == i ? 0.9f : 0); if (_shown[k].plate != null) Ui.Lit(_shown[k].plate, k == i && _shown[k].plate.interactable); } }
        void Use(Line l, int d) { if (l.Off) return; if (l.Press != null) l.Press(); else l.Turn?.Invoke(d); G.Sound.Effect("wa01", 1); After(true); }
        /// A choice may bring other lines with it, and other pictures. Whoever closes the window by a press is not drawn again.
        void After(bool all) { if (this == null || !G.Windows.Contains(this)) return; if (all) { Draw(); return; } for (int i = 0; i < _shown.Count; i++) _shown[i].value.text = _lines[i].Value(); }
        void Foot() { string s = Page == 0 && View == 0 ? "当前：" + Visuals.Instance.State : Page == Control ? Help() : Page == Keyboard ? _ask != null ? $"请按下“{Keys.Title(_ask.Value)}”的新按键，Esc 取消" : "点按键名后按下新的键；方向键、回车、Esc 始终可用；手柄按键不变" : Page == Mods ? "高清界面请导入 Pal4.Unity.HD.zip；卸载的插件会移到 mods-removed" : "即时生效"; if (_foot.text != s) _foot.text = s; }
        string Help() => G.Device == 2 ? "左摇杆移动 · 右摇杆视角 · A 确认 · B 取消 · Start 菜单" : G.Device == 3 ? "左下摇杆移动 · 拖动画面转视角 · 右下按钮确认" : $"{Keys.Walks} 移动 · 按住右键转视角 · {Keys.Name(Deed.Confirm)}确认 · {Keys.Name(Deed.March)}自动行走 · {Keys.Name(Deed.Menu)} 菜单";
        void Update() { if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.3f; Foot(); }
        public override void Tick(Controls c)
        {
            if (_ask != null) { Listen(); return; } if (c.Cancel || c.Menu) { Close(); return; } if (c.Next || c.Prev) { Show(Page + (c.Next ? 1 : -1)); return; } if (Page == 0 && c.Extra) { Show(0, 1 - View); return; } if (_lines.Count == 0) return; if (Page == Keyboard) { if (c.Left || c.Right) Mark(_row + (_row < Rows ? Rows : -Rows)); if (c.Up) Mark((_row + _lines.Count - 1) % _lines.Count); if (c.Down) Mark((_row + 1) % _lines.Count); if (c.Confirm) Use(_lines[_row], 1); return; } if (c.Up) Mark((_row + _lines.Count - 1) % _lines.Count); if (c.Down) Mark((_row + 1) % _lines.Count);
            Line l = _lines[_row]; if (l.Get != null) { if (c.Left || c.Right) { l.Set(Mathf.Clamp01(l.Get() + (c.Right ? 0.05f : -0.05f))); _shown[_row].slide.Show(l.Get()); After(false); } } else if (c.Left && l.Turn != null) Use(l, -1); else if (c.Confirm || c.Right && l.Turn != null) Use(l, 1);
        }
        /// Goes to a line by its name. For tests and for other windows.
        public bool Seek(string title) { int i = _lines.FindIndex(l => l.Title.StartsWith(title, StringComparison.Ordinal)); if (i < 0) return false; Mark(i); return true; } public string ValueOf(string title) => _lines.Find(l => l.Title.StartsWith(title, StringComparison.Ordinal))?.Value();
    }
    public sealed class Over : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler { public Action Enter; public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => Enter?.Invoke(); }

    /// Frames in a second and what the picture is made of, at the edge of the screen that was chosen.
    public sealed class RunInfo : MonoBehaviour
    {
        /// The short line: program, version, what it was built for and how, frames, size of the picture, group of the players.
        public static string Brief(float fps)
        {
#if ENABLE_IL2CPP
            const string made = "IL2CPP";
#else
            const string made = "Mono";
#endif
            string on = Application.platform.ToString().Replace("Player", "").Replace("Editor", ""); return $"PAL4.Unity {Application.version}（{on}.{System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}-{made}）· {fps:0} FPS · {Screen.width}×{Screen.height} · 作者：v依然君v · Q群讨论：164489909";
        }
        Main _g; Text _t; int _frames; float _since, _worst; public string Shown => _t.text; public static RunInfo Create(Main g) { var r = g.gameObject.AddComponent<RunInfo>(); r._g = g; RectTransform l = g.Ui.Layer("info", out _); r._t = g.Ui.Label(l, 8, 0, 780, 60, 12, TextAnchor.UpperCenter); r._t.color = new Color(0.8f, 1, 0.85f); r._t.text = ""; r.Put(); return r; }
        int _at = -1; /* above in the middle: a name of a place gives way to it */ public static bool OnTop => Options.Info > 0 && Options.InfoAt == 0;
        void Put() { int n = Options.InfoAt; if (n == _at) return; _at = n; float x = n % 3 == 0 ? 0.5f : n % 3 == 1 ? 0 : 1, y = n < 3 ? 1 : 0; RectTransform a = _t.rectTransform; a.anchorMin = a.anchorMax = a.pivot = new Vector2(x, y); a.anchoredPosition = new Vector2(x == 0.5f ? 0 : x == 0 ? 8 : -8, y == 0 ? 6 : -3); _t.alignment = (TextAnchor)((y == 0 ? 6 : 0) + (x == 0 ? 0 : x == 0.5f ? 1 : 2)); }
        void Update()
        {
            _frames++; _worst = Mathf.Max(_worst, Time.unscaledDeltaTime); float d = Time.unscaledTime - _since; int kind = Options.Info; Put(); if (kind == 0 || !_g.Movie.Finished || OnTop && (_g.Battle != null && _g.Battle.Ends || _g.Windows.Count > 0 && !(_g.Windows[_g.Windows.Count - 1] is SettingsWindow))) { /* nothing lies over a film, nor over the first line of the result of a fight or of a page of the menu */ if (_t.text.Length > 0) _t.text = ""; return; } if (d < 0.5f) return; float fps = _frames / d; string s = Brief(fps); if (kind == 2) { SceneView v = SceneView.Live; s += $"\n平均 {d * 1000 / _frames:0.0} 毫秒　最慢 {_worst * 1000:0.0} 毫秒\n{Visuals.Instance.State}\n{SystemInfo.graphicsDeviceName}　{(v == null ? "" : v.name)}{(v == null || _g.Player == null ? "" : "　" + Vector3Int.RoundToInt(_g.Player.transform.position))}"; }
            _t.text = s; _t.transform.parent.SetAsLastSibling(); _frames = 0; _worst = 0; _since = Time.unscaledTime;
        }
    }
}
