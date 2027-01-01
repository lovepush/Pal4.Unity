<p align="center">
  <img width="128" align="center" src="Assets/Settings/AppIcons/game-icon-PAL4.png">
</p>
<h1 align="center">
  Pal4.Unity
</h1>
<p align="center">
  <<仙剑奇侠传四>>C#/Unity实现
</p>
<p align="center">
  简体中文 | <a href="README.en-US.md">English</a>
</p>
<p align="center">
  <a style="text-decoration:none">
    <img src="https://img.shields.io/badge/unity-6-blue?style=flat-square" alt="Unity Version" />
  </a>
  <a style="text-decoration:none" href="https://github.com/lovepush/Pal4.Unity/releases">
    <img src="https://img.shields.io/github/v/release/lovepush/Pal4.Unity.svg?label=alpha&style=flat-square&color=yellow" alt="Releases" />
  </a>
  <a style="text-decoration:none">
    <img src="https://img.shields.io/badge/platform-Win%20%7C%20Android-orange?style=flat-square" alt="Platform" />
  </a>
  <a style="text-decoration:none" href="LICENSE">
    <img src="https://img.shields.io/badge/license-GPL--3.0-green?style=flat-square" alt="License" />
  </a>
  <a style="text-decoration:none">
    <img src="https://img.shields.io/github/repo-size/lovepush/Pal4.Unity?style=flat-square" alt="Size" />
  </a>
</p>

# 简介
这是一个使用C#/Unity重新实现的仙剑奇侠传四的开源项目（注意：不是移植，是重写）。实现方式为重写游戏逻辑，读取玩家自备的原版游戏资源，并按照原版游戏的运行方式和效果重新实现，具体实现方法请阅读源代码。工程做法沿用 [Pal3.Unity](https://github.com/0x7c13/Pal3.Unity)，文件格式和部分规则参照 [OpenPAL4](https://github.com/betesla/OpenPAL4)。

注意：本项目是爱好者作品，和仙剑奇侠传四的权利人没有关系；游戏的名称、剧情、图片、音乐等归原权利人所有。本项目不包含任何仙剑奇侠传四的游戏本体数据，请使用自己购买的正版游戏。本项目遵循GPL-3.0协议，但仅限于此项目的代码，任何与仙剑奇侠传四有关的图片、音视频、游戏数据均不在此范围，未经版权方许可使用这些数据进行商业行为都是违法的。

## Release Status

点击版本号下载。Windows：解压 ZIP 后运行 `Pal4Unity.exe`，第一次启动时选择自己的仙剑四游戏目录即可；安卓：安装 APK 后打开「仙剑四·复刻版」，导入游戏数据，方法见[如何在终端设备上运行游戏](#如何在终端设备上运行游戏)。[发布记录](https://github.com/lovepush/Pal4.Unity/releases)

想自己编译的话，方法见[如何编译](#如何编译)。

| 游戏版本 | Windows x64 | Android |
| --- | :---: | :---: |
| 仙剑奇侠传四 | [v2.0.0 Alpha 下载](https://github.com/lovepush/Pal4.Unity/releases/download/v2.0.0-alpha/Pal4.Unity-v2.0.0-alpha-Windows-x64.zip) | [v2.0.0 Alpha 下载](https://github.com/lovepush/Pal4.Unity/releases/download/v2.0.0-alpha/Pal4.Unity-v2.0.0-alpha-Android-arm64.apk)（64 位，安卓 8.0 以上） |

## 如何运行项目
使用 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 指定的 Unity 版本（6000.7.1f1）打开项目。项目使用 Unity 6.7 / URP 17.7。

因为项目本身不含有仙剑奇侠传四的游戏数据，所以你需要持有一份仙剑四的游戏原始文件。
  - 第一次打开 Unity 项目之后，先点菜单 `PAL4 → Prepare project`，再双击选择 `Assets/Main` 作为当前场景，然后点播放键即可。
  - 没有找到游戏数据时会自动进入导入画面。点“导入数据”→“选择目录”，选择仙剑四的游戏目录（里面有 `gamedata` 的那一层；选上一层或 `gamedata` 本身也认）。
  - 程序直接读取那里的文件，不复制、不改动，所以以后不要移动或删除那个目录。选错目录（例如仙剑三）或缺文件时会说明缺什么，不会改动现在的设置。
  - 以后要换目录，用“更多设置 → 数据与存档”里的“导入数据”，重新启动以后生效。

### 如何编译
在 Unity 里打开过一次项目之后，也可以用命令行编译：

```sh
Unity.exe -batchmode -quit -projectPath . -buildTarget Win64   -executeMethod Pal4Build.Windows -out <exe>
Unity.exe -batchmode -quit -projectPath . -buildTarget Win64   -executeMethod Pal4Build.WindowsIl2Cpp -out <exe>
Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod Pal4Build.Android -out <apk>
```
IL2CPP 版还需要 Unity 的 “Windows Build Support (IL2CPP)” 模块和 Visual Studio 的 C++ 工具。

### 高清界面插件包
高清界面是单独的插件包 `Pal4.Unity.HD`，不在程序和本仓库里：里面的图片出自原版游戏，字体是商业字体，不能随源码发布。没有它时，增强版显示原版界面图片，不影响游戏。
  - 有这个包的话，在“游戏设置 → 插件管理 → 导入MOD插件”里选它的 ZIP 就能用。导入的插件放在程序旁边的 `mods`；再次导入同一个插件会换掉旧的，旧文件移到 `mods-removed`。
  - 自己制作插件的格式见 [Docs/packs.md](Docs/packs.md)。

## 画面设置

打开“游戏设置”（标题画面下方，或菜单 → 系统 → 系统设定 → “更多设置”）→“画面”：

- **超分辨率**：原生、普通缩放、STP、DLSS、FSR 1/2/3/4，只列出当前设备支持的，清晰度可调。FSR 4 需要 AMD 新显卡，没有试过。
- **垂直同步和帧率上限**。
- **画面效果**：原版或增强版，切换后立即生效；环境光遮蔽、接触阴影、高级水面、火光投影、日光影子、镜头炫光、随机天气可以单独开关；人物脚印、真实毛发、服装与饰物在“视觉效果 → 人物增强”里逐项开关；草木、山石、地表、云雾和飞鸟游鱼等十三项在“视觉效果 → 场景增强”里逐项开关。

界面随窗口大小实时适配，从 4:3 到 21:9：对话框、战斗信息、小地图靠边，原版整页窗口居中并补满两侧。

运行信息默认在屏幕最上面中间显示简洁版（版本号、帧率、分辨率、作者、Q群），在“游戏设置 → 游戏”里可以改成详细或关闭，也可以换位置。

## 版本更新

启动时会查询 GitHub 发布页有没有新版本，有的话在标题画面提示，点“立即更新”就在游戏里下载、校验并安装，也可以改用浏览器下载。在“游戏设置 → 版本更新”里可以：

- 手动检查更新；
- 关掉“启动时检查更新”；
- 选择“更新方式”：**手动更新**（默认，先询问再下载安装）或**自动更新**（在后台下载；电脑版下次启动时自动安装，安卓版只在 Wi-Fi 下自动下载）；
- 选择“GitHub 线路”：**镜像站加速**（默认，经第三方镜像站 `gh-proxy.com`、`gh-proxy.org`，连不上时改用直连；下载太慢也会自动换线路，接着已下载的部分继续）或**直连**。

- **电脑版**：安装时游戏会自动重新启动，只替换程序文件；存档、游戏数据、`mods` 都不动，装不上会退回原来的版本。程序所在的文件夹不能写入时请用浏览器下载。
- **安卓版**：每次安装都要由系统请你确认，第一次还要允许本游戏“安装未知应用”。直接覆盖安装，不要先卸载。游戏内安装还没有在手机上验证。
- **校验**：每个版本都附一份有签名的清单（`…-update.txt`），签名、大小和 SHA-256 都对才会安装，经镜像站下载也一样。
- v1.1.1 及更早的版本里没有这个功能，要先用浏览器更新一次。

只查询和下载公开发布的版本，不会上传存档或个人信息。镜像站不是本项目的，不放心可以改用直连。

## 如何在终端设备上运行游戏
  - 程序启动时依次在这些地方找 `gamedata` 文件夹（里面有 `script.cpk`、`PALWorld`、`Music` 等）：
    1. 启动参数 `-data <gamedata 路径>`
    2. 存档目录（[Application.persistentDataPath](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Application-persistentDataPath.html)）里的 `data_path.txt`（一行，写路径；导入时自动写），然后是存档目录里的 `PAL4/gamedata`
    3. exe 同目录里的 `data_path.txt`，然后是 exe 同目录里的 `PAL4/gamedata`
  - Windows 上都没有找到时自动进入导入画面，选择原版游戏的目录即可。
  - 安卓不能直接选择游戏目录，需要导入数据包（`PAL4.pal4data`，或把游戏文件夹打成的 ZIP），解开时逐个文件核对；也可以把数据放到 `Android/data/com.pal4unity.game/files/PAL4/gamedata/`。安卓版在 vivo V2425A 上试过（数据是用后一种方法放的）；用系统文件选择器导入数据包还没有在手机上验证。卸载程序会连游戏数据和存档一起删掉，更新时请直接覆盖安装。

## 按键以及操作
  - 鼠标键盘：WASD 或方向键走动，也可以按住鼠标左键往前走；R 切换走、跑、快跑，按住 Shift 慢走；空格、回车或 E 确认，左键直接点人或物也能交谈、拾取；按一下鼠标中键自动往前走；按住鼠标右键或 Z、X 转镜头，滚轮缩放（剧情中是调整背景音乐大小）；Tab 换领队，C 使用领队的场景技能，V 放路标，M 收放小地图，Esc 菜单，F1–F7 直接打开菜单各页。
  - 手柄：左摇杆走动，按下左摇杆切换走、跑、快跑，右摇杆转镜头，下方键（Xbox A）确认，右侧键（Xbox B）返回，RB 换领队，X 使用场景技能，Y 放路标。
  - 菜单：Tab、PageUp、PageDown 换页，F 切换页内分类（在物品页是丢弃）。
  - 战斗：点怪物就打那一只，点空白处直接普通攻击当前选中的怪物；出现合击提示图时按确认或点击就会合击；R（手柄 Y）重复这个人上次放的仙术或特技。
  - 跳跃：有黄色箭头时按住确认键蓄力，松开起跳，方向键调方向。
  - 剧情：对话框右上方的“自动”和“N 倍”可以自动播放和加速（1 / 1.5 / 2 / 3 / 5 / 10 倍）；按住画面任意位置或确认键 3 秒跳过。
  - 触屏：左半屏按住推动走路，右半屏拖动转镜头，两指开合缩放，走动时镜头自动转到身后（可以在“游戏设置 → 操作”里关掉或调快慢）；直接点人或物交谈、拾取；右下角圆形按钮是换人、技能、路标，能跳的地方会多出“跳跃”（按住蓄力）；点右上角头像开菜单，点头像下面的小按钮切换走跑；战斗里两指同时点空白处，重复这个人上一次的行动。
  - 以上是默认键位，键盘和鼠标的 25 项按键可以在“游戏设置 → 按键”里逐项修改。

## 项目进度以及路线图
剧情、场景、战斗和系统界面都已经接入。主线由自动测试从头走到了结局；支线和各处的不同选择没有全部走过，也没有和原版逐帧比对。完整的功能说明见[功能清单](Docs/features.md)。

已经实现的主要部分：
  - **原版数据**：CPK 资源包、RenderWare 场景/模型/动作、DDS/PNG/TGA 贴图、CSB 脚本、SQLite 数据库、SMP 音乐、Bink 影片。
  - **剧情与场景**：开场影片、对话与头像、镜头、天气、场景雾、回忆滤镜、特效、小地图与迷雾；NPC 自动巡逻（路径巡逻、随机漫步、原地待机动作、避让与对话暂停恢复）；宝箱、石门、升降石块、浮板、陷阱等机关；迷宫里的跳跃、坠落重来；四人的场景技能和路标。
  - **战斗**：行动条、普通攻击、仙术、特技、物品、防御、逃跑、换人、合击、掩护、反击、召唤、偷窃、自动战斗和快速战斗、战后评分与升级、原版战斗镜头。
  - **系统界面**：人物、物品、装备、仙术、锻造（制造/熔铸/注灵）、任务、设置，10 页 100 档存读档，全部用原版界面布局。
  - **其他**：商店与铁匠、大地图、机关小游戏、仙剑问答、前尘忆梦、仙剑探密、帮助、教程、诗词。

还没做的或有出入的：
  - 选目标时回到全景镜头，方便点选；怪物提前结束战斗的提示语是自己写的。
  - 游戏设置里没有简体/繁体切换（原版数据只有简体）；第一次启动、还没有任何数据时的导入画面是朴素样式，因为那时没有原版图片可用。

## 代码结构
  - `Assets/Scripts/Pal4.Core`：文件格式、脚本虚拟机（纯 C#，不依赖 Unity）
  - `Assets/Scripts/Pal4.Game`：场景、角色、特效、界面、声音、脚本服务
  - `Assets/Scripts/Pal3.Bink`：影片解码，来自 Pal3.Unity
  - `Assets/Editor`：项目设置和编译入口
  - `Tools/ResourceTests`：不用 Unity 的资源和脚本测试

## 如何贡献？
如果您有想法、建议或发现了 Bug，欢迎提交 Issue 或加入交流群讨论。修改代码后请运行相关测试：资源解析测试和无人值守试玩的用法见[测试说明](Docs/testing.md)，两者都需要自备游戏数据，不会改动正式存档。

## 社区
  - 作者：v依然君v@B站
  - Q群讨论：164489909

## 项目依赖
  - [Pal3.Unity](https://github.com/0x7c13/Pal3.Unity)（GPL-3.0）：影片解码 `Pal3.Bink`，作者 Jiaqi (0x7c13) Liu；启动页面、超分辨率等做法也参照它
  - [OpenPAL4](https://github.com/betesla/OpenPAL4)（C++，GPL-3.0-or-later）：文件格式和部分规则的参照，各源文件开头写明了出处
  - [霞鹜文楷](https://github.com/lxgw/LxgwWenKai)（OFL 1.1）：启动页面的字体，只保留常用字并另起了名字，授权书在 `Assets/Resources/Fonts/NoticeKai-OFL.txt`
  - Unity 官方包：[URP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@latest)、[Input System](https://docs.unity3d.com/Packages/com.unity.inputsystem@latest)、[uGUI](https://docs.unity3d.com/Packages/com.unity.ugui@latest)

## 许可证
本项目的代码遵循 GPL-3.0，见 [LICENSE](LICENSE)。
