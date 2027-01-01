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
    /// The version as the player knows it. iOS takes nothing but numbers for one, so the word is added here.
    static class Release { const string Stage = " Alpha"; public static string Version => Application.platform == RuntimePlatform.IPhonePlayer ? Application.version + Stage : Application.version; }

    public sealed class SettingsWindow : GameWindow
    {
        /// One line: a name, a few words about it, and a value to go through, a handle to pull, or a button to press.
        sealed class Line { public string Title, Hint = ""; public Func<string> Value; public Action<int> Turn; public Action Press; public Func<float> Get; public Action<float, bool> Set; public bool Off; public (string text, Action act)[] More; /* what the foot says about the line; a hint in the colour of a warning; to another place in the list, and whether there is one */ public string Note; public bool Bad; public Action<int> Move; public bool Up, Down; /* a press on the name, and whether the name goes without a line under it */ public Action Tell; public bool Bare; }
        public static readonly string[] Pages = { "画面", "声音", "操作", "按键", "游戏", "界面尺寸", "数据与存档", "插件管理", "版本更新" }; public const int Sounds = 1, Control = 2, Keyboard = 3, Play = 4, Size = 5, Data = 6, Mods = 7, News = 8; static readonly string[] Views = { "显示与清晰度", "视觉效果" }; /* pages of their own behind buttons of the effects */ public const int Lens = 2, Scenes = 3, People = 4; static readonly string[] Inner = { "镜头设置", "场景增强", "人物增强" }; static readonly Color Pale = new Color(0.13f, 0.28f, 0.42f), Head = new Color(0.03f, 0.16f, 0.3f), Alarm = new Color(0.66f, 0.1f, 0.06f);
        public int Start; public int Page { get; private set; } = -1; public int View { get; private set; } /* the line that the keys would change */ public int At => _row; public Scroller Roll => _roll; int _row; float _at; Scroller _roll; readonly List<Picture> _areas = new List<Picture>(); readonly Button[] _tabs = new Button[Pages.Length]; /* the deed that waits for its new key, and whether a key has asked for it */ Deed? _ask; bool _asked; RectTransform _body; readonly List<Line> _lines = new List<Line>(); readonly List<(Button plate, Text value, Slide slide)> _shown = new List<(Button, Text, Slide)>(); Text _foot; float _next, _sfxPreviewAt = -10, _sfxPreviewVal = -1, _scalePreview = -1; public IEnumerable<string> Titles => _lines.Select(l => l.Title); protected override float Dim => 0.55f;
        const float Left = 234, Wide = 474, Top = 104, Usual = 47, Low = 463; float High = Usual;
        protected override void Build()
        {
            Picture Art(string set, string image, float x, float y, float w, float h, Color plain) { Sprite s = Atlas.Get(set, image); var p = Ui.Picture(Stage, s, x, y, w, h); if (s == null) p.color = plain; return p; }
            var glass = new Color(0.62f, 0.82f, 0.93f, 0.97f); Art("kuang20", "kuang12", 80, 85, 640, 410, glass); Art("kuang0", "kuang11", 80, 50, 640, 38, glass); Art("kuang0", "kuang13", 80, 494, 640, 12, glass); Ui.Words(Stage, "游戏设置", 80, 52, 640, 34, 20, TextAnchor.MiddleCenter, Head); var line = Ui.Picture(Stage, null, 222, 96, 1.5f, 392); line.color = new Color(0.2f, 0.45f, 0.6f, 0.5f);
            for (int i = 0; i < _tabs.Length; i++) { int n = i; _tabs[i] = Ui.Plate(Stage, Pages[i], 88, 102 + i * 43, 126, 30, 16, () => Show(n)); } _foot = Ui.Words(Stage, "", Left, 466, Wide, 22, 12, TextAnchor.MiddleLeft, Pale);
            Art("jingquedianji0", "chaanniu", 336, 498, 129, 54, Color.clear); Sprite x3 = Atlas.Get("gy0", "youxiaanniu3"); var shut = Ui.Picture(Stage, x3, 382, 505, 40, 40); shut.raycastTarget = true; var b = shut.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None }; b.transition = Selectable.Transition.SpriteSwap; b.spriteState = new SpriteState { highlightedSprite = Atlas.Get("gy0", "youxiaanniu1"), pressedSprite = Atlas.Get("gy0", "youxiaanniu2") }; b.onClick.AddListener(() => { Ui.Heard(); Close(); }); if (x3 == null) { shut.color = new Color(0.3f, 0.6f, 0.75f); Ui.Words(shut.transform, "×", 0, 0, 40, 40, 22, TextAnchor.MiddleCenter); }
            Show(Start);
        }
        public override void Redraw() { int p = Page, v = View, r = _row; float at = _at; Pack told = _told; Wipe(); _body = null; _card = null; Page = -1; Start = p; Build(); View = v; _row = r; _at = at; Draw(); if (told != null) Tell(Packs.All.Find(x => x.Id == told.Id)); }
        public void Show(int page, int view = 0) { page = (page + _tabs.Length) % _tabs.Length; _ask = null; Untell(); if (page != Page || view != View) { _row = 0; _at = 0; } Page = page; View = view; for (int i = 0; i < _tabs.Length; i++) Ui.Lit(_tabs[i], i == page); Draw(); }

        /// A few words about what the program adds to the scenes; everything else stands in the introduction of the pack.
        static readonly Dictionary<string, string> Few = new Dictionary<string, string>
        {
            { "base-wind", "花草树木随风摆动，走过草丛时草会弯下去" }, { "base-meadow", "草地上长出立体的草丛和七种野花" }, { "base-trees", "枝叶有前后层次和明暗，树干变圆并带树皮纹理" }, { "base-understory", "树脚和林间补上蕨草、矮灌木和小蘑菇" }, { "base-borders", "墙根、崖脚和崖边长出藤草，盖住生硬的接缝" }, { "base-litter", "树荫下的地面撒上落叶和细枝" }, { "base-landform", "山坡、土丘和岩壁变得圆润，能走的地方不变" },
            { "base-cliffs", "岩石边缘不再笔直，房屋和台阶有磨损的棱角" }, { "base-stones", "野地、山脚和水边散布碎石，不会挡路" }, { "base-terrain", "地面、山岩和墙面近看也有细节，贴图不变" }, { "base-surfaceart", "光照出地面和墙面的起伏，湿滑处有反光" }, { "base-clouds", "天空是有厚度、会飘动的云，运行开销较高" }, { "base-wildlife", "城镇和野外有飞鸟、蝴蝶和游鱼" }
        };
        /// The name of the last line opens the introduction of a pack of the program; when something is wrong with the pack, the line says so.
        void Known(Pack p, bool bare = false) { if (p == null) return; Line l = _lines[_lines.Count - 1]; l.Tell = () => Tell(p); l.Bare = bare; if (p.Problem == null) return; l.Bad = true; l.Note = p.Title + "：" + p.Problem; l.Hint = Short(p.Problem, 23); }

        // ---- the lines of every page
        void Fill()
        {
            _lines.Clear(); _scalePreview = -1; void Go<T>(string title, string hint, IList<T> all, Func<T> get, Action<T> set, Func<T, string> name, bool off = false) => _lines.Add(new Line { Title = title, Hint = hint, Off = off, Value = () => name(get()), Turn = d => { int i = all.IndexOf(get()); set(all[((i < 0 ? 0 : i + d) + all.Count) % all.Count]); } }); void Switch(string title, string hint, Func<bool> get, Action<bool> set, bool off = false, string yes = "开", string no = "关") => Go(title, hint, new[] { true, false }, get, set, v => v ? yes : no, off);
            void Pull(string title, string hint, Func<float> get, Action<float, bool> set, Func<string> value) => _lines.Add(new Line { Title = title, Hint = hint, Get = get, Set = set, Value = value }); void Do(string title, string hint, string button, Action act, bool off = false) => _lines.Add(new Line { Title = title, Hint = hint, Value = () => button, Press = act, Off = off }); Visuals see = Visuals.Instance;
            if (Page == 0 && View == 0)
            {
                Go("超分辨率", "仅列出当前设备支持的方案", see.Ready, () => Options.Method, m => { Options.Method = m; see.Rescale(); }, Visuals.Label); bool native = Options.Method == Scaling.Native; if (!native) Go("清晰度", "质量 67%，均衡 59%，性能 50%", (Sharpness[])Enum.GetValues(typeof(Sharpness)), () => Options.Sharp, q => { Options.Sharp = q; see.Rescale(); }, Visuals.Label);
                if (!native && Options.Sharp == Sharpness.Custom) Pull("渲染比例", "松开后生效", () => (Options.Scale - 0.5f) / 0.5f, (v, final) => { float s = 0.5f + v * 0.5f; _scalePreview = final ? -1 : s; if (final) { Options.Scale = s; see.Rescale(); } }, () => Mathf.RoundToInt((_scalePreview > 0 ? _scalePreview : Options.Scale) * 100) + "%"); if (!Application.isMobilePlatform) Switch("垂直同步", "避免画面撕裂", () => Options.VSync, v => { Options.VSync = v; Visuals.Pace(); }); Go("帧率上限", Options.VSync && !Application.isMobilePlatform ? "垂直同步开启时跟随显示器" : Application.isMobilePlatform ? "自动：60 帧，省电不发热；无限制：跟随屏幕刷新率" : "自动：跟随显示器刷新率；无限制：不限制帧率", Visuals.Rates.Where(r => !Application.isMobilePlatform || r <= Screen.currentResolution.refreshRateRatio.value + 1 || r == Options.Rate).ToArray(), () => Options.Rate, v => { Options.Rate = v; Visuals.Pace(); }, v => v == 0 ? "自动" : v < 0 ? "无限制" : v + " 帧"); if (native && Fingers.Phone) Switch("流畅优先", "跟不上帧率时场景略微降低清晰度，文字和按钮不变", () => Options.Eased, v => { Options.Eased = v; Visuals.Unease(); }); Go("各向异性过滤", "地面和墙面斜着看时远处的清晰程度", new[] { 1, 2, 4, 8, 16 }, () => Options.Slant, v => { Options.Slant = v; Textures.Slanted(); }, v => v == 1 ? "关" : v + " 倍");
            }
            else if (Page == 0 && View == Lens)
            {
                Go("景深", "平时只柔化很远的景物，对话和剧情时突出人物", new[] { Blur.Off, Blur.Light, Blur.Full }, () => Options.Lens, v => Options.Lens = v, Named); bool flat = Options.Lens == Blur.Off;
                Switch("战斗景深", "战斗时背景虚化，人和招式清晰，光效柔和", () => Options.LensFight, v => Options.LensFight = v, flat); Go("焦外款式", "光点虚化后的形状，由镜头的光圈决定", new[] { Opening.Cinema, Opening.Hexagon, Opening.Heart, Opening.Star }, () => Options.LensShape, v => Options.LensShape = v, v => v == Opening.Cinema ? "电影镜头" : v == Opening.Hexagon ? "六边形" : v == Opening.Heart ? "心形" : "五角星", flat); Switch("旋焦", "虚化的背景围绕画面中心旋转", () => Options.Swirl, v => Options.Swirl = v, flat); Switch("镜头暗角", "画面四角变暗，像大光圈镜头拍出来的", () => Options.Vignette, v => Options.Vignette = v, flat);
            }
            else if (Page == 0 && View == Scenes)
            {
                bool every = Packs.Scenery; Switch("全部场景增强", "总开关，关掉后下面各项都不生效", () => Packs.Scenery, v => { Packs.Scenery = v; see.Changed(true); });
                foreach (Pack p in Packs.Scenes) { Switch(p.Title, Few.TryGetValue(p.Id, out string few) ? few : Short(p.About, 23), () => Packs.Wants(p), v => { Packs.Turn(p, v); see.Changed(true); }, !every || p.Broken); Known(p); }
            }
            else if (Page == 0 && View == People)
            {
                Switch("人物脚印", "在雪地、沙地、泥土和草地上留下足迹", () => Options.Prints, v => { Options.Prints = v; see.Changed(false); }); Switch("真实毛发", "主角头发和云天河皮草根根分明，随动作和风飘动", () => Options.Hair, v => { Options.Hair = v; see.Changed(false); }); Known(Packs.Find("base-hair"), true); Switch("服装与饰物", "衣服有布纹、褶皱和反光，丝绸、皮革、金属各有质感", () => Options.Attire, v => { Options.Attire = v; see.Changed(false); }); Known(Packs.Find("base-attire"), true);
                Switch("主角高清贴图", PackFiles.For(Packs.All, PackFiles.Skins).Any() ? "使用插件里重绘的高清衣服和脸" : "没有启用的贴图插件，可在“插件管理”里导入", () => Options.HeroSkin, v => { Options.HeroSkin = v; see.Changed(false); }); Known(PackFiles.For(Packs.All, PackFiles.Skins).Select(x => x.pack).FirstOrDefault(), true); Switch("主角圆滑轮廓", "身体、脸和衣服的棱角变圆滑", () => Options.HeroShape, v => { Options.HeroShape = v; see.Changed(false); }); Known(Packs.Find("base-hero"), true); Switch("主角皮肤与打光", "皮肤通透、眼睛有神，光影更细，需开启服装与饰物", () => Options.HeroLight, v => { Options.HeroLight = v; see.Changed(false); }, !Options.Attire); Known(Packs.Find("base-hero"), true); Switch("主角自然动态", "呼吸、眨眼、看向说话的人，衣摆挂饰会摆动", () => Options.HeroLife, v => { Options.HeroLife = v; see.Changed(false); }); Known(Packs.Find("base-hero"), true);
            }
            else if (Page == 0)
            {
                Switch("画面效果", Packs.Master && PackFiles.For(Packs.All, PackFiles.Sprites).Any() ? "增强版使用插件中的高清界面图片" : "增强版：没有启用的画面插件，可在“插件管理”里导入", () => Options.Enhanced, v => { Options.Enhanced = v; see.Changed(true); }, false, "增强版", "原版"); if (!Options.Enhanced) return;
                Switch("环境光遮蔽", "加深墙角和物体接触处的阴影", () => Options.Occlusion, v => { Options.Occlusion = v; see.Changed(false); }); Switch("接触阴影", "脚下、桌椅等紧挨着的地方有细小的实时阴影", () => Options.Contact, v => { Options.Contact = v; see.Changed(false); }); Switch("高级水面", "湖面有波纹和倒影，瀑布溪流有水丝和水雾", () => Options.Water, v => { Options.Water = v; see.Changed(false); }); Switch("真实水流", "瀑布、溪流和河水按流体实时计算，需开启高级水面", () => Options.Fluid, v => { Options.Fluid = v; see.Changed(false); }, !Options.Water); Switch("火光投影", "动态阴影的运行开销较高", () => Options.Fire, v => { Options.Fire = v; see.Changed(false); }); Switch("日光影子", "室外的人物投下影子，走进阴影时变暗", () => Options.Sun, v => { Options.Sun = v; see.Changed(false); }); Switch("镜头炫光", "技能、武器和场景的光效在镜头上泛起光晕和光条", () => Options.Glare, v => Options.Glare = v); Switch("随机天气", "城镇、迷宫和战斗中随机出现雨雪、雾和风沙", () => Options.Weather, v => { Options.Weather = v; if (v) G.Weather.Stir(); }); Do("人物增强", $"脚印、毛发、服装和主角的画质，7 项中已开 {new[] { Options.Prints, Options.Hair, Options.Attire, Options.HeroSkin, Options.HeroShape, Options.HeroLight, Options.HeroLife }.Count(x => x)} 项", "进入", () => Show(0, People)); List<Pack> added = Packs.Scenes; Do("场景增强", Packs.Scenery ? $"草木、山石、云雾和动物，{added.Count} 项中已开 {added.Count(x => !x.Broken && Packs.Wants(x))} 项" : "草木、山石、云雾和动物，已全部关闭", "进入", () => Show(0, Scenes)); Do("镜头设置", $"景深（{Named(Options.Lens)}）、焦外款式、旋焦和暗角", "进入", () => Show(0, Lens));
            }
            else if (Page == Sounds) { string Loud(float v) => v < 0.005f ? "静音" : Mathf.RoundToInt(v * 100) + "%"; Pull("音乐音量", "", () => Options.Music, (v, final) => Options.SetMusic(v, final), () => Loud(Options.Music)); Pull("音效音量", "", () => Options.Sound, (v, final) => { Options.SetSound(v, final); float now = Time.unscaledTime; bool moved = Mathf.Abs(v - _sfxPreviewVal) > 0.01f; if ((final && now - _sfxPreviewAt >= 0.08f) || (!final && moved && now - _sfxPreviewAt >= 0.15f)) { _sfxPreviewAt = now; _sfxPreviewVal = v; G.Sound.Effect("wa01", 1); } }, () => Loud(Options.Sound)); Switch("对话时降低音乐", "人物说话时背景音乐自动变小，说完恢复", () => Options.Duck, v => Options.Duck = v); }
            else if (Page == Control)
            {
                Pull("视角转动速度", "鼠标右键、手柄右摇杆和触屏拖动", () => (Options.TurnSpeed - 0.5f) / 1.5f, (v, final) => Options.SetTurnSpeed(Mathf.Round((0.5f + v * 1.5f) * 20) / 20, final), () => Options.TurnSpeed.ToString("0.00") + " 倍"); Go("按键提示", "提示里显示哪一种按键的名字", new[] { 0, 1, 2, 3 }, () => Options.Prompts, v => Options.Prompts = v, v => new[] { "自动", "键盘鼠标", "控制器", "触屏" }[v]); if (Fingers.Phone || G.Touching || Fingers.Always) { Go("镜头自动跟随", "走动时镜头慢慢转到身后，手指拖动画面时停下", new[] { 0, 1, 2, 3 }, () => Options.Trail, v => Options.Trail = v, v => new[] { "关闭", "慢", "中", "快" }[v]); Switch("显示摇杆", "隐藏后仍然是在左半边画面按住推动来移动", () => Options.Stick, v => Options.Stick = v); Switch("始终显示触屏按钮", "关闭时，用手柄或键盘的时候触屏按钮自动隐藏", () => Options.TouchAlways, v => Options.TouchAlways = v); } Switch("手柄震动", "命中、暴击和剧情震屏", () => Options.Rumble, v => { Options.Rumble = v; if (v) G.Rumble(0.4f, 0.6f, 0.25f); });
            }
            else if (Page == Keyboard)
            {
                foreach (Deed d in Keys.Deeds) { Deed own = d; _lines.Add(new Line { Title = Keys.Title(d), Value = () => _ask == own ? "请按键……" : Keys.Name(own), Press = () => { _ask = own; _asked = Arrival.ByKeys; } }); } Do("全部恢复默认", "", "恢复", () => { _ask = null; Keys.Reset(); Say("按键已恢复默认"); }, !Keys.Changed);
            }
            else if (Page == Play)
            {
                Go("自动战斗", "野外遇敌时用小窗口快速战斗", new[] { 1, 2, 3 }, () => Options.Auto, v => Options.Auto = v, v => new[] { "", "开", "关", "询问" }[v]); Switch("自动剧情", "说完一句自动翻到下一句，选择仍由自己决定", () => Options.AutoStory, v => Options.AutoStory = v); Go("剧情倍速", "只在剧情里生效，语音同步加快", StoryPlay.Speeds, () => Options.StorySpeed, v => Options.StorySpeed = v, v => v.ToString("0.#") + " 倍"); Switch("长按跳过", "剧情和过场动画里按住画面 3 秒跳过", () => Options.HoldSkip, v => Options.HoldSkip = v); Go("运行信息显示", "帧率、分辨率和场景", new[] { 0, 1, 2 }, () => Options.Info, v => Options.Info = v, v => new[] { "关闭", "简洁", "详细" }[v]); Go("运行信息位置", "过场动画播放时自动隐藏", new[] { 0, 1, 2, 3, 4, 5 }, () => Options.InfoAt, v => Options.InfoAt = v, v => new[] { "顶部居中", "左上角", "右上角", "底部居中", "左下角", "右下角" }[v], Options.Info == 0); Do("脱困", G.InGame ? "卡住时移到附近能走动的地方" : "进入游戏后可用", "移动", Free, !G.CanEscape);
            }
            else if (Page == Size)
            {
                Go("按钮尺寸", Fingers.Phone ? "剧情、场景和战斗里的按钮" : "剧情对话上方的“自动”和倍速按钮", new[] { 0, 1, 2 }, () => Options.Buttons, v => Options.Buttons = v, v => Options.Sizes[v]); Go("对话文字尺寸", "剧情对话的文字，“小”是原版的大小", new[] { 0, 1, 2 }, () => Options.Letters, v => Options.Letters = v, v => Options.Sizes[v]);
            }
            else if (Page == News)
            {
                Updates.Stage at = _news = Updates.Now; _work = Updates.Work; bool phone = Application.isMobilePlatform; bool looking = at == Updates.Stage.Looking; Do("当前版本 " + Release.Version, at == Updates.Stage.None ? "启动后还没有检查过" : looking ? "正在检查……" : at == Updates.Stage.Newest ? "已经是最新版本" : at == Updates.Stage.Newer ? "有新版本可以下载" : "没有检查成功：" + Updates.Why, looking ? "正在检查" : "检查更新", () => G.StartCoroutine(Look()), looking); _lines[0].Bad = at == Updates.Stage.Failed;
                if (at == Updates.Stage.Newer) Do("新版本 " + Updates.Fresh.Version, Updates.Lies ? G.InGame ? "已下载并校验，回到标题画面后可以安装" : "已下载并校验，可以安装" : Updates.Loads ? "正在后台下载" : !Updates.CanInstall ? "查看更新说明，或用浏览器下载" : Updates.Problem.Length > 0 ? Short("没有下载成功：" + Updates.Problem, 24) : "查看更新说明，下载并安装", Updates.Lies ? "安装" : Updates.Loads ? "进度" : "查看", () => Updates.Tell(G)); Switch("启动时检查更新", "有新版本时在标题画面提示", () => Options.UpdateCheck, v => Options.UpdateCheck = v);
                if (Updates.Installs) Go("更新方式", !Options.UpdateCheck ? "打开“启动时检查更新”后可以选择" : !Options.UpdateAuto ? "先询问，由自己决定何时下载安装" : phone ? "连着 Wi-Fi 时自动下载，安装前由系统请你确认" : "自动下载，下次启动游戏时自动安装", new[] { false, true }, () => Options.UpdateAuto, v => Options.UpdateAuto = v, v => v ? "自动更新" : "手动更新", !Options.UpdateCheck); Go("GitHub 线路", Options.Mirror ? "经第三方镜像站检查和下载，连不上时改用直连" : "直接连接 GitHub，有的网络可能打不开", new[] { true, false }, () => Options.Mirror, v => Options.Mirror = v, v => v ? "镜像站加速" : "直连");
            }
            else if (Page == Data)
            {
                bool phone = Application.isMobilePlatform; int saves = 0; for (int i = 0; i < 100; i++) if (GameState.At(i)) saves++; _lines.Add(new Line { Title = "游戏数据", Hint = Tail(GameData.Root, 44), Value = () => phone ? "" : "打开目录", Press = () => Browse(GameData.Root), Off = phone }); Do("导入数据", G.InGame ? "回到标题后可用" : phone ? "选择数据包（.pal4data 或 ZIP）" : "选择《仙剑奇侠传四》的游戏目录，直接使用", phone ? "选择" : "选择目录", () => { Close(); G.StartCoroutine(G.Import.Again()); }, G.InGame); Do("存档", $"共有 {saves} 个", phone ? "" : "打开目录", () => Browse(GameState.Home), phone);
                Do("导入存档", "本作、原版或 OpenPAL4 的单个存档，放到空的存档位", "选择", () => G.StartCoroutine(Bring())); Do("导入存档包", "本作、原版或 OpenPAL4 的存档包，现有存档移到备份文件夹", "选择", () => G.StartCoroutine(BringArchive())); Do("导出存档包", phone ? "全部存档压成一个 ZIP，存到选定的位置" : "选一个文件夹，把全部存档压成一个 ZIP", phone ? "选择位置" : "选择文件夹", () => G.StartCoroutine(Export()), saves == 0); Do("导出原版存档包", "转成原版格式，解压到原版的 save 文件夹（先备份）", phone ? "选择位置" : "选择文件夹", () => G.StartCoroutine(Export(true)), saves == 0);
            }
            else
            {
                List<Pack> all = Packs.Brought; Switch("使用插件", all.Count == 0 ? "还没有导入插件；内置效果在“画面”页里开关" : Options.Enhanced ? "导入插件的总开关；内置效果在“画面”页里开关" : "画面效果为“原版”时不使用插件", () => Packs.Master, v => { Packs.Master = v; see.Changed(true); }); Do("导入MOD插件", "选择 .pal4pack 或 ZIP，和游戏数据无关", "选择", () => G.StartCoroutine(Add())); int head = _lines.Count;
                for (int i = 0; i < all.Count; i++)
                {
                    Pack p = all[i]; int at = i; string about = p.Problem ?? (p.About.Length > 0 ? p.About : p.Pictures + " 张图片"); var l = new Line { Title = Short(p.Title, 9) + (p.Version.Length > 0 ? "　" + Short(p.Version, 8) : ""), Hint = Short(about, 18), Note = p.Title + "：" + about, Bad = p.Problem != null, Off = p.Broken, Value = () => p.Broken ? "不能用" : p.On ? "停用" : "启用", Press = () => { Packs.Turn(p, !p.On); see.Changed(true); }, Tell = () => Tell(p) };
                    l.More = new (string, Action)[] { ("卸载", () => Drop(p)) }; if (all.Count > 1) { l.Up = i > 0; l.Down = i < all.Count - 1; l.Move = d => { if (!Packs.Move(p, d)) return; _row = head + at + d; _reveal = true; see.Changed(true); }; } _lines.Add(l);
                }
            }
        }
        Updates.Stage _news; Updates.Step _work; /* whoever has asked sees the answer at once, unless they have gone on */ IEnumerator Look() { yield return Updates.Look(); if (this == null || !G.Windows.Contains(this) || Page != News || Ui.MenuOpen) yield break; if (Updates.Now == Updates.Stage.Newer) Updates.Tell(G); else if (Updates.Now == Updates.Stage.Newest) Say("已经是最新版本"); }
        static string Named(Blur b) => b == Blur.Off ? "关" : b == Blur.Light ? "小光圈" : "大光圈";
        static string Tail(string s, int n) => s == null ? "" : s.Length <= n ? s : "…" + s.Substring(s.Length - n);
        /// The beginning of a text, as much as fits into the width of so many Chinese signs; a letter takes half of one.
        static string Short(string s, int n) { if (s == null) return ""; int w = 0, fits = 0; for (int i = 0; i < s.Length; i++) { w += s[i] < 0x100 ? 1 : 2; if (w <= n * 2 - 2) fits = i + 1; } return w <= n * 2 ? s : s.Substring(0, fits) + "…"; }
        static void Browse(string folder) { try { Application.OpenURL(new Uri(folder + Path.DirectorySeparatorChar).AbsoluteUri); } catch (Exception e) when (e is UriFormatException || e is ArgumentNullException) { Debug.LogWarning(e.Message); } }
        void Free() { G.CloseWindows(); G.Escape(); }
        void Drop(Pack p) => Ask($"确定要卸载“{p.Title}”吗？", () => { try { string to = Packs.Remove(p); Say("已卸载，文件留在 " + Path.GetFileName(Path.GetDirectoryName(to))); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Say("没有卸载：" + e.Message); } Visuals.Instance.Changed(true); });

        // ---- files from outside
        public string Answer; IEnumerator Pick(string title, string name, string mask, Action<string> got) { yield return null; if (Answer != null) { got(Answer); Answer = null; yield break; } if (Application.platform == RuntimePlatform.Android) { yield return Chosen(got); yield break; } if (Application.isMobilePlatform) { Say("请在电脑上使用这一项"); yield break; } string file = null; try { file = FileDialog.Open(title, "", "", $"{name} ({mask})", mask); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say(e.Message); } if (file != null) got(file); }
        /// The file chooser of a telephone. The file is a copy, which is thrown away at the next choice.
        IEnumerator Chosen(Action<string> got) { DataImport.AndroidDocument d; try { d = new DataImport.AndroidDocument(true); } catch (Exception e) { Say("文件选择打不开：" + e.Message); yield break; } while (!d.Ready) yield return null; if (d.Error.Length > 0) Say(d.Error); else if (d.Copied != null) got(d.Copied); }
        /// All saves in one ZIP, for this game or for the original.
        static string Pack(string to, bool old, out int n, out string note) { note = ""; if (!old) return GameState.Export(to, out n); string f = GameState.ExportOfficial(to, out n, out List<string> left); if (left.Count > 0) note = $"\n{left.Count} 个没有导出，" + left[0]; return f; }
        IEnumerator Put(bool old)
        {
            string made = null, note = ""; try { made = Pack(Path.Combine(Application.temporaryCachePath, "out"), old, out int n, out note); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say("没有导出：" + e.Message); } if (made == null) yield break; DataImport.AndroidDocument d = null; try { d = new DataImport.AndroidDocument(made, Path.GetFileName(made)); } catch (Exception e) { Say("文件选择打不开：" + e.Message); }
            if (d != null) { while (!d.Ready) yield return null; if (d.Error.Length > 0) Say("没有导出：" + d.Error); else if (d.Saved) { Exported = made; Ui.Toast("存档包已导出：" + Path.GetFileName(made) + note, 5); } } try { File.Delete(made); } catch (IOException) { }
        }
        public bool Working { get; private set; }
        IEnumerator Add()
        {
            if (Working) yield break; Working = true; string file = null; yield return Pick("选择插件", "仙剑四插件", "*" + PackFiles.Suffix + ";*.zip", f => file = f); if (file == null) { Working = false; yield break; } Say("正在导入插件……"); PackImport got = null; string error = null, folder = Packs.Folder; string[] reserved = Packs.Reserved; Task t = Task.Run(() => { try { got = PackFiles.Install(file, folder, reserved); } catch (Exception e) when (!(e is OutOfMemoryException)) { error = e.Message; } }); while (!t.IsCompleted) yield return null;
            Working = false; string say = got != null ? Came(got) : "没有导入：" + error; Ui.Toast(say, say.IndexOf('\n') >= 0 || got == null ? 5 : 3); if (got != null) Visuals.Instance.Changed(true); else if (this != null) Draw();
        }
        /// What has come, what it took the place of, and why it is not seen yet.
        static string Came(PackImport i)
        {
            Pack p = Packs.Came(i); string s = i.Before == null ? $"导入完成：{i.Pack.Title}" : $"已更新：{i.Pack.Title}" + (i.Before.Length > 0 && i.Before != i.Pack.Version ? $"（{i.Before} → {i.Pack.Version}）" : "") + "\n旧版移到 mods-removed"; if (p == null) return s; return p.Problem != null ? s + "\n还不能用：" + p.Problem : !p.On ? s + "\n目前是停用状态" : s;
        }
        IEnumerator Bring() { string file = null; yield return Pick("选择存档", "存档", "*.json;*.dat", f => file = f); if (file == null) yield break; try { int slot = GameState.Import(file); Say(slot < 0 ? "存档位已满" : $"已导入到第 {slot + 1} 个存档位"); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say("不能导入：" + e.Message); } if (this != null) Draw(); }
        IEnumerator BringArchive()
        {
            string file = null; yield return Pick("选择存档包", "存档包", "*.zip;*" + SavePackage.Suffix, f => file = f); if (file == null) yield break;
            Ask("导入存档包会用包里的存档替换所有现有存档，现有存档移到备份文件夹，确定继续吗？", () =>
            {
                try { int count = GameState.ImportArchive(file); Say($"已导入 {count} 个存档" + (GameState.Beyond > 0 ? $"，{GameState.Beyond} 个编号超过 99，没有导入" : "") + (GameState.Aside != null ? "，原有存档移到 " + GameState.Aside : "")); }
                catch (Exception e) when (!(e is OutOfMemoryException)) { Say("不能导入存档包：" + e.Message); }
                if (this != null) Draw();
            });
        }

        IEnumerator Export(bool old = false)
        {
            if (Working) yield break; Working = true; yield return null; string to = Answer; Answer = null; if (to == null && Application.platform == RuntimePlatform.Android) { yield return Put(old); Working = false; yield break; } if (to == null) { if (Application.isMobilePlatform) Say("请在电脑上使用这一项"); else try { to = FolderDialog.Open("选择存放存档压缩包的文件夹", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); } catch (Exception e) when (!(e is OutOfMemoryException)) { Say(e.Message); } } if (to == null) { Working = false; yield break; }
            try { Exported = Pack(to, old, out int n, out string note); Ui.Toast($"已导出 {n} 个存档：{Exported}{note}", 5); Debug.Log($"[saves] {n} in {Exported}"); } catch (Exception e) when (!(e is OutOfMemoryException)) { Exported = null; Say("没有导出：" + e.Message); Debug.LogWarning("[saves] " + e); } Working = false;
        }
        public string Exported { get; private set; }

        Button ArrowButton(Transform parent, string name, bool left, float x, float y, float w, float h, bool off, Action click, bool upright = false)
        {
            Sprite s = Atlas.Get("maimai0", left ? "arrowleft" : "arrowright");
            Picture bg = Ui.Picture(parent, null, x, y, w, h); bg.name = name; bg.color = new Color(0.74f, 0.88f, 0.96f, off ? 0.35f : 0.72f); bg.raycastTarget = true;
            var btn = bg.gameObject.AddComponent<Button>(); btn.navigation = new Navigation { mode = Navigation.Mode.None }; btn.targetGraphic = bg; btn.interactable = !off;
            Ui.Tint(btn, new ColorBlock { normalColor = Color.white, highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1), pressedColor = new Color(0.8f, 0.88f, 0.95f, 1), selectedColor = Color.white, disabledColor = new Color(0.75f, 0.78f, 0.82f, 0.65f), colorMultiplier = 1, fadeDuration = 0.08f });
            btn.onClick.AddListener(() => click());
            if (s != null) { Picture icon = Ui.Picture(bg.transform, s, (w - 13) / 2, (h - 15) / 2, 13, 15); if (off) icon.color = new Color(0.6f, 0.65f, 0.7f, 0.7f); if (upright) { RectTransform r = icon.rectTransform; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(w / 2, -h / 2); r.localRotation = Quaternion.Euler(0, 0, -90); } }
            else Ui.Words(bg.transform, upright ? left ? "↑" : "↓" : left ? "<" : ">", 0, 0, w, h, 14, TextAnchor.MiddleCenter, off ? new Color(0.35f, 0.42f, 0.48f) : Head);
            return btn;
        }
        // ---- everything about a pack
        RectTransform _card; Scroller _words; Pack _told; public string Told { get; private set; }
        void Untell() { if (_card != null) Destroy(_card.gameObject); _card = null; _words = null; _told = null; Told = null; }
        void Tell(Pack p)
        {
            Untell(); if (p == null) return; _told = p; _card = Ui.Box("about", Stage); Ui.Place(_card, 0, 0, 800, 600); Picture dim = Ui.Picture(_card, null, 80, 50, 640, 456); dim.color = new Color(0, 0.05f, 0.1f, 0.5f); dim.raycastTarget = true; dim.gameObject.AddComponent<PressArea>().Down = e => Untell(); var glass = new Color(0.62f, 0.82f, 0.93f, 0.99f);
            Picture Art(string set, string image, float x, float y, float w, float h) { Sprite s = Atlas.Get(set, image); var i = Ui.Picture(_card, s, x, y, w, h); if (s == null) i.color = glass; i.raycastTarget = true; return i; }
            const float x0 = 140, w0 = 520, y0 = 86; Picture under = Ui.Picture(_card, null, x0 + 4, y0 + 4, w0 - 8, 382); under.color = new Color(0.8f, 0.92f, 0.97f, 1); Art("kuang20", "kuang12", x0, y0 + 34, w0, 344); Art("kuang0", "kuang11", x0, y0, w0, 36); Art("kuang0", "kuang13", x0, y0 + 377, w0, 12); Ui.Words(_card, p.Title, x0, y0 + 2, w0, 32, 19, TextAnchor.MiddleCenter, Head);
            string state = p.Broken ? "不能用" : !Packs.Wants(p) ? p.BuiltIn ? "已关闭" : "已停用" : p.Problem != null ? "暂时不能用" : p.BuiltIn ? p.On ? "正在使用" : "没有使用（“全部场景增强”已关）" : Packs.Used ? "正在使用" : "没有使用（插件总开关或画面增强版已关）"; Ui.Words(_card, (p.Version.Length > 0 ? "版本 " + p.Version + "　" : "") + (p.BuiltIn ? "内置插件" : "导入的插件") + "　" + state, x0 + 22, y0 + 42, w0 - 44, 20, 13, TextAnchor.MiddleLeft, p.Problem != null ? Alarm : Pale); var rule = Ui.Picture(_card, null, x0 + 20, y0 + 66, w0 - 40, 1); rule.color = new Color(0.2f, 0.45f, 0.6f, 0.5f);
            Told = About(p); const float view = 252, size = 14; float room = w0 - 44; Text t = Ui.Words(_card, Told, 0, 0, room, 10, (int)size, TextAnchor.UpperLeft); t.horizontalOverflow = HorizontalWrapMode.Wrap; if (t is GameText g) g.Pitch = size * 1.45f; else t.lineSpacing = 1.2f; float high = t.preferredHeight + 8; if (high > view) { room = Scroller.Room(room, view, high); t.rectTransform.sizeDelta = new Vector2(room, 10); high = t.preferredHeight + 8; }
            _words = Scroller.Open(Ui, _card, x0 + 22, y0 + 74, w0 - 44, view, high); t.transform.SetParent(_words.Page, false); Ui.Place(t.rectTransform, 0, 0, room, high); Ui.Plate(_card, "关闭", 340, y0 + 338, 120, 30, 16, Untell).name = "about_close";
        }
        /// The introduction, what the pack is for, and where it works.
        string About(Pack p)
        {
            var b = new System.Text.StringBuilder(); if (p.Problem != null) b.Append("现在的问题：").Append(p.Problem).Append("\n\n"); b.Append(p.Intro.Length > 0 ? p.Intro : p.About.Length > 0 ? p.About : "作者没有写介绍。"); if (p.Pictures > 0) b.Append($"\n\n包含 {p.Pictures} 张界面图片。");
            var maps = p.Entries.SelectMany(e => e.Maps).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); var fights = maps.Where(m => m.StartsWith("CombatWorld/", StringComparison.OrdinalIgnoreCase)).ToList(); var names = new List<string>(); foreach (string m in maps.Except(fights)) { string[] at = m.Split('/'); string n = G.PlaceName(at[0], at[1]); if (!string.IsNullOrEmpty(n) && !names.Contains(n)) names.Add(n); }
            string[] parts = p.Entries.Select(e => PackFiles.NameOf(e.Target)).Distinct().ToArray(); if (parts.Length > 0) b.Append("\n\n功能：").Append(string.Join("、", parts)); if (maps.Count > 0) { b.Append("\n范围："); if (maps.Count > fights.Count) b.Append(maps.Count - fights.Count).Append(" 张地图"); if (fights.Count > 0) b.Append(maps.Count > fights.Count ? "，" : "").Append(fights.Count).Append(" 个战斗场景"); } if (names.Count > 0) b.Append("\n地图：").Append(string.Join("、", names));
            if (p.Requires.Count > 0) b.Append("\n需要先启用：").Append(string.Join("、", p.Requires.Select(r => Packs.All.Find(x => x.Is(r))?.Title ?? r))); b.Append("\n编号：").Append(p.Id); return b.ToString();
        }

        // ---- drawing
        bool _reveal; void Draw()
        {
            if (_body != null) Destroy(_body.gameObject); _shown.Clear(); _areas.Clear(); _roll = null; _body = Ui.Box("lines", Stage); Ui.Place(_body, 0, 0, 800, 600); if (_card != null) _card.SetAsLastSibling(); Fill(); _row = Mathf.Clamp(_row, 0, Mathf.Max(0, _lines.Count - 1)); float top = Top;
            if (Page == 0 && View >= Lens) { Ui.Plate(_body, "返回", Left + 8, top - 4, 76, 28, 14, () => Leave()); Ui.Words(_body, Inner[View - Lens], Left, top - 4, Wide, 28, 16, TextAnchor.MiddleCenter, Head); top += 34; } else if (Page == 0) { for (int i = 0; i < 2; i++) { int n = i; Button b = Ui.Plate(_body, Views[i], Left + 100 + i * 140, top - 4, 130, 28, 14, () => Show(0, n)); Ui.Lit(b, n == View); } top += 34; }
            if (Page == Keyboard) { Grid(); Foot(); Mark(_row); return; }
            /* lines that miss their place by a hair stand a little closer, and nothing has to be rolled */ High = Usual; float view = Low - top, over = _lines.Count * Usual - view; if (over > 0 && over < 12) High = (view - 0.5f) / _lines.Count;
            float wide = Scroller.Room(Wide, view, _lines.Count * High), y = 0; _roll = Scroller.Open(Ui, _body, Left, top, Wide, view, _lines.Count * High, _at); _at = _roll.Top; _roll.Moved = v => _at = v; RectTransform page = _roll.Page;
            for (int i = 0; i < _lines.Count; i++)
            {
                int n = i; Line l = _lines[i]; Picture area = Ui.Picture(page, null, 0, y, wide, High - 3); area.color = Color.clear; area.raycastTarget = true; area.gameObject.AddComponent<Over>().Enter = () => Mark(n); _areas.Add(area); bool two = l.Hint.Length > 0; Text title = Ui.Words(page, l.Title, 12, y + (two ? 3 : 0), 270, two ? 22 : High - 4, 16, TextAnchor.MiddleLeft, l.Off ? new Color(0.3f, 0.38f, 0.45f) : Ui.Ink); if (two) Ui.Words(page, l.Hint, 12, y + 24, 300, 16, 11, TextAnchor.MiddleLeft, l.Bad ? Alarm : Pale);
                if (l.Tell != null)
                {
                    /* the name looks like something to press: a line under it, and lighter under the pointer */ if (!l.Bare) { Picture rule = Ui.Picture(page, null, 12, y + 24, Mathf.Min(200, title.preferredWidth), 1); rule.name = "under_" + n; rule.color = new Color(0.1f, 0.35f, 0.5f, 0.55f); } Picture hit = Ui.Picture(page, null, 4, y + 1, 216, High - 5); hit.name = "about_" + n; hit.raycastTarget = true; var press = hit.gameObject.AddComponent<Button>(); press.navigation = new Navigation { mode = Navigation.Mode.None }; /* clear, but white: on the way to and from black it would be grey */ var none = new Color(1, 1, 1, 0); Ui.Tint(press, new ColorBlock { normalColor = none, highlightedColor = new Color(1, 1, 1, 0.25f), pressedColor = new Color(0.5f, 0.8f, 0.95f, 0.35f), selectedColor = none, disabledColor = none, colorMultiplier = 1, fadeDuration = 0.08f }); hit.gameObject.AddComponent<Over>().Enter = () => Mark(n); press.onClick.AddListener(() => { Ui.Heard(); Mark(n); l.Tell(); });
                }
                Button b = null; Text value; Slide s = null; if (l.Get != null) { value = Ui.Words(page, l.Value(), wide - 66, y, 60, High - 4, 14, TextAnchor.MiddleRight); RectTransform at = Ui.Box("slide", page); Ui.Place(at, wide - 236, y + 8, 164, 26); s = new Slide(Ui, at, l.Get(), (v, final) => { l.Set(v, final); After(false); }); }
                else if (l.Turn != null)
                {
                    // Unified left/right arrow selector for all cyclic/toggle options (upscaling, sharpness, vsync, fps cap, etc.).
                    const float arrowW = 26, gap = 2, boxW = 112, totalW = arrowW * 2 + boxW + gap * 2, h = 28;
                    float x = wide - 8 - totalW, cy = y + 8;
                    ArrowButton(page, "arrow_prev_" + n, true, x, cy, arrowW, h, l.Off, () => { Mark(n); Use(l, -1); });
                    Picture box = Ui.Picture(page, Atlas.Get("gy0", "anniu1") ?? Atlas.Get("kuang20", "kuang12"), x + arrowW + gap, cy, boxW, h);
                    if (box.sprite == null) box.color = new Color(0.84f, 0.93f, 0.98f, l.Off ? 0.45f : 0.88f); else if (l.Off) box.color = new Color(0.65f, 0.7f, 0.75f, 0.8f);
                    value = Ui.Words(box.transform, l.Value(), 2, 0, boxW - 4, h, 14, TextAnchor.MiddleCenter, l.Off ? new Color(0.35f, 0.42f, 0.48f) : Ui.Ink);
                    ArrowButton(page, "arrow_next_" + n, false, x + arrowW + gap + boxW + gap, cy, arrowW, h, l.Off, () => { Mark(n); Use(l, 1); });
                }
                else { float w = l.More != null ? 72 : 138, x = wide - 8 - w; if (l.More != null) { x -= w + 6; if (l.Move != null) { ArrowButton(page, "move_up_" + n, true, x - 60, y + 8, 26, 28, !l.Up, () => Shift(n, l, -1), true); ArrowButton(page, "move_down_" + n, false, x - 32, y + 8, 26, 28, !l.Down, () => Shift(n, l, 1), true); } int k = 1; foreach (var m in l.More) Ui.Plate(page, m.text, x + (w + 6) * k++, y + 8, w, 28, 14, () => { m.act(); }); } b = Ui.Plate(page, l.Value(), x, y + 8, w, 28, 14, () => { Mark(n); Use(l, 1); }); b.interactable = !l.Off; if (l.Off) b.targetGraphic.color = new Color(0.65f, 0.7f, 0.75f, 0.8f); value = b.GetComponentInChildren<Text>(); /* only tells something */ if (l.Value().Length == 0) b.gameObject.SetActive(false); }
                _shown.Add((b, value, s)); y += High;
            }
            if (Page == Size) Sample(page, y + 14, wide); if (_reveal) { _reveal = false; Reveal(); }
            Foot(); Mark(_row);
        }
        /// How the chosen sizes look, before anybody speaks.
        void Sample(RectTransform page, float y, float wide)
        {
            Ui.Words(page, "预览", 12, y, 100, 18, 13, TextAnchor.MiddleLeft, Pale); Vector2 b = Ui.StoryPlate(Fingers.Phone); y += 6; float right = wide - 10; Button go = Ui.Plate(page, "自动", right - 2 * b.x - 8, y, b.x, b.y, Mathf.RoundToInt(b.y * 0.5f), null), fast = Ui.Plate(page, "2 倍", right - b.x, y, b.x, b.y, Mathf.RoundToInt(b.y * 0.5f), null); go.name = "sample_auto"; fast.name = "sample_fast"; Ui.Lit(go, true); y += b.y + 5;
            int letters = Mathf.RoundToInt((Ui.Kai != null ? Ui.Kai.Size : 20) * Options.LetterScale); float high = 2 * letters * 1.22f + 26; Sprite s = Atlas.Get("zhujiemian0", "duihuakuang"); Picture frame = Ui.Picture(page, s, 6, y, wide - 12, high); frame.color = s != null ? new Color32(0xdf, 0xdf, 0xdf, 255) : new Color(0, 0, 0, 0.7f); Text t = Ui.Words(frame.transform, "云天河：\n对话里的文字就是这么大。", 16, 12, wide - 44, high - 18, letters, TextAnchor.UpperLeft, new Color32(0xfb, 0xff, 0xd8, 255)); t.name = "sample_words"; if (t is GameText g) g.Pitch = letters * 1.22f;
        }
        /// The keys stand in two columns: they are too many for lines of the usual height.
        const int Rows = 13; void Grid()
        {
            const float w = Wide / 2, h = 27; for (int i = 0; i < _lines.Count; i++)
            {
                int n = i; Line l = _lines[i]; float x = Left + i / Rows * w, y = Top - 4 + i % Rows * h; Picture area = Ui.Picture(_body, null, x, y, w - 4, h); area.color = Color.clear; area.raycastTarget = true; area.gameObject.AddComponent<Over>().Enter = () => { if (_ask == null) Mark(n); }; _areas.Add(area); Ui.Words(_body, l.Title, x + 6, y, 130, h, 13, TextAnchor.MiddleLeft, l.Off ? new Color(0.3f, 0.38f, 0.45f) : Ui.Ink);
                Button b = Ui.Plate(_body, l.Value(), x + w - 98, y + 2, 88, h - 4, 12, () => { Mark(n); Use(l, 1); }); b.interactable = !l.Off; if (l.Off) b.targetGraphic.color = new Color(0.65f, 0.7f, 0.75f, 0.8f); _shown.Add((b, b.GetComponentInChildren<Text>(), null));
            }
        }
        /// Waits for the new key of a deed.
        void Listen() { /* the key that is asked for is no way through the lines */ if (!_asked) Arrival.Pressed(); UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current; Mouse m = Mouse.current; if (k != null && k.escapeKey.wasPressedThisFrame || m != null && m.rightButton.wasPressedThisFrame) { _ask = null; Draw(); return; } int key = Keys.Fresh(); if (key == 0) return; Deed d = _ask.Value; _ask = null; Deed? other = Keys.Bind(d, key); G.Sound.Effect("wa01", 1); if (other.HasValue) Say($"“{Keys.Title(other.Value)}”换成了 {Keys.Name(other.Value)}"); Draw(); }
        void Mark(int i) { _row = i; Glow(); if (Page == Mods || Page == 0) Foot(); }
        void Reveal() => _roll?.Reveal(_row * High, (_row + 1) * High);
        /// Whoever goes through the lines with keys sees the line, on every page and after every choice too; the pointer needs no mark.
        void Glow() { for (int k = 0; k < _areas.Count; k++) if (_areas[k] != null) _areas[k].color = k == _row && Arrival.ByKeys ? new Color(1, 1, 1, 0.3f) : Color.clear; }
        void Step(int d) { Mark((_row + _lines.Count + d) % _lines.Count); Reveal(); }
        /// From a page behind a button back to the page with the button.
        bool Leave() { if (Page != 0 || View < Lens) return false; string from = Inner[View - Lens]; Show(0, 1); Seek(from); return true; }
        void Use(Line l, int d) { if (l.Off) return; if (l.Press != null) l.Press(); else l.Turn?.Invoke(d); G.Sound.Effect("wa01", 1); After(true); }
        void Shift(int n, Line l, int d) { Mark(n); l.Move(d); G.Sound.Effect("wa01", 1); After(true); }
        /// A choice may bring other lines with it, and other pictures. Whoever closes the window by a press is not drawn again.
        void After(bool all) { if (this == null || !G.Windows.Contains(this)) return; if (all) { Draw(); return; } for (int i = 0; i < _shown.Count; i++) _shown[i].value.text = _lines[i].Value(); }
        void Foot() { string s = Page == 0 && View == 0 ? "当前：" + Visuals.Instance.State : Page == 0 && _row < _lines.Count && _lines[_row].Bad ? Short(_lines[_row].Note, 39) : Page == 0 && View == Scenes ? "点名称看完整介绍和适用的地图；即时生效" : Page == 0 && View == People ? "点名称看介绍（人物脚印没有）；即时生效" : Page == Control ? Help() : Page == Keyboard ? _ask != null ? $"请按下“{Keys.Title(_ask.Value)}”的新按键，Esc 取消" : "点按键名后按下新的键；方向键、回车、Esc 始终可用；手柄按键不变" : Page == Mods ? _row < _lines.Count && _lines[_row].Bad ? Short(_lines[_row].Note, 39) : Packs.Brought.Count > 1 ? "点插件名看完整介绍；排在上面的插件优先，点箭头调整先后" : "高清界面请导入 Pal4.Unity.HD.zip；卸载的插件会移到 mods-removed" : Page == News ? "只查询和下载新版本，不会上传存档或个人信息" : "即时生效"; if (_foot.text != s) _foot.text = s; }
        string Help() => G.Device == 2 ? "左摇杆移动 · 右摇杆视角 · A 确认 · B 取消 · Start 菜单" : G.Device == 3 ? "左半边推动移动 · 右半边拖动转视角 · 点对象交谈、调查" : $"{Keys.Walks} 移动 · 按住右键转视角 · {Keys.Name(Deed.Confirm)}确认 · {Keys.Name(Deed.March)}自动行走 · {Keys.Name(Deed.Menu)} 菜单";
        void Update() { if (Page == News && (_news != Updates.Now || _work != Updates.Work)) Draw(); if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.3f; Foot(); }
        public override void Tick(Controls c)
        {
            if (_card != null) { if (c.Cancel || c.Menu || c.Confirm || c.Extra) Untell(); else if (_words != null) { _words.Steer(c); if (c.Up || c.Down) _words.To(_words.Top + (c.Down ? High : -High)); } return; } if (_ask != null) { Listen(); return; } if (c.Cancel || c.Menu) { if (!Leave()) Close(); return; } if (c.Next || c.Prev) { Show(Page + (c.Next ? 1 : -1)); return; } if (Page == 0 && c.Extra && View < Lens) { Show(0, 1 - View); return; } if (_lines.Count == 0) return; if (Page == Keyboard) { if (c.Left || c.Right) Mark(_row + (_row < Rows ? Rows : -Rows)); if (c.Up) Mark((_row + _lines.Count - 1) % _lines.Count); if (c.Down) Mark((_row + 1) % _lines.Count); if (c.Confirm) Use(_lines[_row], 1); return; } if (c.Up) Step(-1); if (c.Down) Step(1); if (c.Extra && _lines[_row].Tell != null) { _lines[_row].Tell(); return; }
            Line l = _lines[_row]; if (l.Get != null) { if (c.Left || c.Right) { l.Set(Mathf.Clamp01(l.Get() + (c.Right ? 0.05f : -0.05f)), true); _shown[_row].slide.Show(l.Get()); After(false); } } else if (l.Move != null && (c.Left || c.Right)) Shift(_row, l, c.Left ? -1 : 1); else if (c.Left && l.Turn != null) Use(l, -1); else if (c.Confirm || c.Right && l.Turn != null) Use(l, 1);
        }
        /// Goes to a line by its name. For tests and for other windows.
        public bool Seek(string title) { int i = _lines.FindIndex(l => l.Title.StartsWith(title, StringComparison.Ordinal)); if (i < 0) return false; Mark(i); Reveal(); return true; } public string ValueOf(string title) => _lines.Find(l => l.Title.StartsWith(title, StringComparison.Ordinal))?.Value();
    }
    public sealed class Over : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerMoveHandler { public Action Enter; Arrival _a; public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { if (_a.Counts(e, true)) Enter?.Invoke(); } public void OnPointerMove(UnityEngine.EventSystems.PointerEventData e) { if (_a.Counts(e, false)) Enter?.Invoke(); } }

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
            string on = Application.platform.ToString().Replace("Player", "").Replace("Editor", ""); return $"PAL4.Unity {Application.version}（{on}.{System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}-{made}）· {fps:0} FPS · {Screen.width}×{Screen.height} · 作者：v依然君v@B站 · Q群讨论：164489909";
        }
        Main _g; Text _t; int _frames; float _since, _worst; public string Shown => _t.text; public static RunInfo Create(Main g) { var r = g.gameObject.AddComponent<RunInfo>(); r._g = g; RectTransform l = g.Ui.Layer("info", out _); l.gameObject.AddComponent<Canvas>(); r._t = g.Ui.Label(l, 8, 0, 780, 60, 12, TextAnchor.UpperCenter); r._t.color = new Color(0.8f, 1, 0.85f); r._t.text = ""; r.Put(); return r; }
        int _at = -1; /* above in the middle: a name of a place gives way to it */ public static bool OnTop => Options.Info > 0 && Options.InfoAt == 0;
        void Put() { int n = Options.InfoAt; if (n == _at) return; _at = n; float x = n % 3 == 0 ? 0.5f : n % 3 == 1 ? 0 : 1, y = n < 3 ? 1 : 0; RectTransform a = _t.rectTransform; a.anchorMin = a.anchorMax = a.pivot = new Vector2(x, y); a.anchoredPosition = new Vector2(x == 0.5f ? 0 : x == 0 ? 8 : -8, y == 0 ? 6 : -3); _t.alignment = (TextAnchor)((y == 0 ? 6 : 0) + (x == 0 ? 0 : x == 0.5f ? 1 : 2)); }
        void Update()
        {
            _frames++; _worst = Mathf.Max(_worst, Time.unscaledDeltaTime); float d = Time.unscaledTime - _since; int kind = Options.Info; Put(); if (kind == 0 || !_g.Movie.Finished || OnTop && (_g.Battle != null && _g.Battle.Ends || _g.Windows.Count > 0 && !(_g.Windows[_g.Windows.Count - 1] is SettingsWindow))) { /* nothing lies over a film, nor over the first line of the result of a fight or of a page of the menu */ if (_t.text.Length > 0) _t.text = ""; return; } if (d < 0.5f) return; float fps = _frames / d; string s = Brief(fps); if (kind == 2) { SceneView v = SceneView.Live; s += $"\n平均 {d * 1000 / _frames:0.0} 毫秒　最慢 {_worst * 1000:0.0} 毫秒\n{Visuals.Instance.State}\n{SystemInfo.graphicsDeviceName}　{(v == null ? "" : v.name)}{(v == null || _g.Player == null ? "" : "　" + Vector3Int.RoundToInt(_g.Player.transform.position))}"; }
            _t.text = s; Transform layer = _t.transform.parent; if (layer != null && layer.parent != null && layer.GetSiblingIndex() != layer.parent.childCount - 1) layer.SetAsLastSibling(); _frames = 0; _worst = 0; _since = Time.unscaledTime;
        }
    }
}
