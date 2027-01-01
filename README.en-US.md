<p align="center">
  <img width="128" align="center" src="Assets/Settings/AppIcons/game-icon-PAL4.png">
</p>
<h1 align="center">
  Pal4.Unity
</h1>
<p align="center">
  The Legend of Sword and Fairy 4 re-implementation using C#/Unity
</p>
<p align="center">
  <a href="README.md">简体中文</a> | English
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

# Intro
This is an open-source project that re-implements The Legend of Sword and Fairy 4 (Chinese Paladin 4) using C#/Unity. It is a rewrite, not a port: the game logic is written from scratch, the original assets are loaded from the player's own copy of the game, and the original behavior and effects are recreated. Please refer to the source code to see how it is made. The project follows the approach of [Pal3.Unity](https://github.com/0x7c13/Pal3.Unity); file formats and some of the rules follow [OpenPAL4](https://github.com/betesla/OpenPAL4).

Note: This is a fan project and is not affiliated with the rights holders of The Legend of Sword and Fairy 4. The name, story, artwork, music and everything else in the game belong to their respective owners. This project does not contain any data from the original game; please use a copy you have bought. The project is under the GPL-3.0 license, which covers the code of this project only. Any textures, audio, video or game data related to The Legend of Sword and Fairy 4 are not covered by this license.

## Release Status

On Windows, unpack the ZIP, run `Pal4Unity.exe` and select your game folder. On Android, install the APK and open **仙剑四·复刻版** to import your game data. [Release history](https://github.com/lovepush/Pal4.Unity/releases)

To build the game yourself, see [How to build](#how-to-build).

| Game | Windows x64 | Android |
| --- | :---: | :---: |
| Sword and Fairy 4 | [Download v2.0.0 Alpha](https://github.com/lovepush/Pal4.Unity/releases/download/v2.0.0-alpha/Pal4.Unity-v2.0.0-alpha-Windows-x64.zip) | [Download v2.0.0 Alpha](https://github.com/lovepush/Pal4.Unity/releases/download/v2.0.0-alpha/Pal4.Unity-v2.0.0-alpha-Android-arm64.apk) (64-bit, Android 8.0 or later) |

## How to run the project
Open the project with the Unity version specified in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) (6000.7.1f1). The project uses Unity 6.7 / URP 17.7.

Since the project itself does not contain any game data, you will need a copy of the original game files of The Legend of Sword and Fairy 4.
  - The first time you open the project, choose `PAL4 → Prepare project` from the menu, then open the scene `Assets/Main` and press Play.
  - If no game data is found, the import screen opens. Choose “导入数据” (Import data) → “选择目录” (Choose folder) and select the game folder, the one that contains `gamedata`. Its parent folder or `gamedata` itself is accepted too.
  - The files are read where they are; nothing is copied or changed, so do not move or delete that folder afterwards. If the folder is wrong or files are missing, the game says what is missing and keeps the current setting.
  - To change the folder later, use “导入数据” (Import data) on the page “数据与存档” (Data and saves) of the settings. It takes effect after a restart.

### How to build
Once the project has been opened in Unity, it can also be built from the command line:

```sh
Unity.exe -batchmode -quit -projectPath . -buildTarget Win64   -executeMethod Pal4Build.Windows -out <exe>
Unity.exe -batchmode -quit -projectPath . -buildTarget Win64   -executeMethod Pal4Build.WindowsIl2Cpp -out <exe>
Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod Pal4Build.Android -out <apk>
```
The IL2CPP build also needs the Unity module "Windows Build Support (IL2CPP)" and the C++ tools of Visual Studio.

### HD interface pack
The HD interface is a separate mod pack, `Pal4.Unity.HD`. It is not part of the program or of this repository, because its pictures come from the original game and its fonts are commercial. Without it, the enhanced mode shows the original interface pictures and the game works as usual.
  - If you have the pack, import its ZIP in “游戏设置 → 插件管理 → 导入MOD插件” (Game settings → Plugins → Import mod). Imported packs are kept in `mods` next to the program. Importing the same pack again replaces the old one, whose files go to `mods-removed`.
  - The format for your own packs is described in [Docs/packs.md](Docs/packs.md) (Chinese).

## Display settings

Open “游戏设置” (Game settings) at the bottom of the title screen, or from the system page of the menu, then “画面” (Graphics):

- **Upscaling**: native, plain scaling, STP, DLSS and FSR 1/2/3/4, with adjustable quality. Only the ones supported by the device are listed. FSR 4 needs a recent AMD card and has not been tried.
- **V-sync and frame-rate cap**.
- **Graphics mode**: original or enhanced, applied at once. Ambient occlusion, contact shadows, advanced water, fire shadows and changing weather can be turned off individually. Footprints, strand hair and clothing materials have switches on a page of their own, “人物增强” (Characters). The thirteen additions to the scenes (plants in the wind, grass and flowers, trees, rocks, ground, clouds, animals and so on) have switches on a page of their own, “场景增强” (Scene additions).

The interface adapts to the window size, from 4:3 to 21:9.

A short status line (version, frame rate, resolution, author, QQ group) is shown at the top of the screen by default. It can be moved, extended or turned off in the game settings.

## Updates

At startup the game asks GitHub whether a newer version has been published and tells about it on the title screen. “立即更新” (Update now) downloads, checks and installs it inside the game; the browser can be used instead. The page “版本更新” (Updates) of the game settings has a manual check, the switch “启动时检查更新” (Check at startup), the choice “更新方式” (Way of updating): “手动更新” (ask first, the default) or “自动更新” (download in the background; Windows installs at the next start, Android downloads only on Wi-Fi), and the choice “GitHub 线路” (Route): “镜像站加速” (third-party mirrors `gh-proxy.com` and `gh-proxy.org`, the default, with GitHub itself as the last resort; a route that is too slow is left for the next one, and the download goes on where it was) or “直连” (GitHub directly). Only what has been published is read; no saves or personal data are sent.

On Windows the game restarts and only the files of the program are exchanged: saves, game data and `mods` stay, and the old version comes back when something fails. On Android the system asks for your consent every time; installing from inside the game has not been verified on a phone. Every version comes with a signed list (`…-update.txt`); a file is installed only when signature, size and SHA-256 agree, whichever route it took. v1.1.1 and older cannot do this yet and have to be updated once through the browser.

## How to run the game
  - On start, the program looks for the `gamedata` folder (with `script.cpk`, `PALWorld`, `Music` and so on) in this order:
    1. The command-line argument `-data <path of gamedata>`
    2. `data_path.txt` in [Application.persistentDataPath](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Application-persistentDataPath.html) (one line with the path, written by the import), then `PAL4/gamedata` in the same folder
    3. `data_path.txt` next to the exe, then `PAL4/gamedata` next to the exe
  - On Windows the import screen opens if nothing is found. Select the folder of the original game.
  - Android cannot use a game folder directly. It imports a data package (`PAL4.pal4data`, or a ZIP of the game folder) and checks every file while unpacking. You can also copy the data to `Android/data/com.pal4unity.game/files/PAL4/gamedata/`. The Android version has been tried on a vivo V2425A with the data copied that way; importing a package through the file picker of the system has not been verified on a phone. Uninstalling the game also deletes its data and saves, so install updates over the old version.

## Controls
  - Mouse and keyboard: WASD or the arrow keys to move, or hold the left mouse button to walk forward; R switches between walking, running and fast running, hold Shift to walk slowly; Space, Enter or E to confirm, or click a person or an object directly; click the middle mouse button to keep walking forward; hold the right mouse button or press Z/X to turn the camera, scroll to zoom (during story scenes the wheel changes the music volume); Tab changes the leader, C uses the leader's field skill, V places a signpost, M opens or closes the minimap, Esc opens the menu, F1–F7 open its pages directly.
  - Gamepad: left stick to move, press it to switch the pace, right stick to turn the camera, bottom button (Xbox A) to confirm, right button (Xbox B) to go back, RB to change the leader, X for the field skill, Y to place a signpost.
  - Menu: Tab, PageUp and PageDown change the page, F switches the category (on the item page it discards an item).
  - Battle: click an enemy to attack it, or click an empty spot to attack the selected one; confirm or click when the joint-attack picture appears; R (gamepad Y) repeats the character's last spell or stunt.
  - Jumping: at a yellow arrow, hold confirm to charge and release to jump; the direction keys aim.
  - Story: use the buttons at the top right of the dialogue box for auto play and for speeds of 1 / 1.5 / 2 / 3 / 5 / 10; hold anywhere on the screen, or hold confirm, for 3 seconds to skip.
  - Touchscreen: push on the left half of the screen to move, drag on the right half to turn the camera, pinch to zoom, and the camera turns behind you while you walk (speed and off switch in “游戏设置 → 操作”, Game settings → Controls); tap people and things to talk or pick up; the round buttons at the bottom right change the leader, use the skill and place a mark, and a jump button (hold to charge) appears where you can jump; tap the portrait at the top right for the menu and the small button below it for the pace; in battle, tap beside everyone with two fingers at once to repeat what this member did last.
  - These are the defaults. All 25 keyboard and mouse actions can be changed in “游戏设置 → 按键” (Game settings → Keys).

## Project State and Roadmap
Story, scenes, battles and the system screens are all in place. An automatic test has played the main story from the start to the ending; side quests and alternative choices have not all been played, and the result has not been compared with the original frame by frame. A full description is in the [feature list](Docs/features.md) (in Chinese).

Main parts that are implemented:
  - **Original data**: CPK archives, RenderWare scenes/models/animations, DDS/PNG/TGA textures, CSB scripts, SQLite databases, SMP music and Bink movies.
  - **Story and scenes**: opening movie, dialogue and portraits, camera work, weather, scene fog, flashback filters, effects, minimap; autonomous NPC patrol (pathway walking, random wander, idle actions, avoidance, and pause/resume during dialogue); chests, stone doors, lifts, floating boards and traps; jumping in mazes; field skills and signposts.
  - **Battle**: action bar, attacks, spells, stunts, items, defending, escaping, changing members, joint attacks, covering, counterattacks, summons, stealing, automatic and quick battles, rating and level-ups, original battle cameras.
  - **System screens**: status, items, equipment, spells, forging, quests, settings and 100 save slots on 10 pages, all in the original layout.
  - **Others**: shops and smiths, world map, puzzle mini-games, quiz, recollections, tips, help, tutorials and poems.

Not done yet, or different from the original:
  - The camera returns to the full view while choosing a target, and the message shown when enemies end a battle early is our own.
  - There is no Simplified/Traditional Chinese switch (the original data is Simplified only). The very first import screen has a plain look, as no original pictures are available at that point.

## Code
  - `Assets/Scripts/Pal4.Core`: file formats and the script virtual machine (plain C#, no Unity)
  - `Assets/Scripts/Pal4.Game`: scenes, characters, effects, interface, sound and script services
  - `Assets/Scripts/Pal3.Bink`: movie decoder from Pal3.Unity
  - `Assets/Editor`: project settings and build entry points
  - `Tools/ResourceTests`: tests of the resources and scripts that run without Unity

## How to Contribute?
If you have ideas or suggestions, or have found a bug, please submit an issue. After changing code, run the relevant tests; the [test guide](Docs/testing.md) (in Chinese) describes the resource tests and the unattended play tests. Both need your own copy of the game data and do not touch your saves.

## Community
  - Author: v依然君v@B站
  - QQ group: 164489909

## Dependencies
  - [Pal3.Unity](https://github.com/0x7c13/Pal3.Unity) (GPL-3.0): the movie decoder `Pal3.Bink` by Jiaqi (0x7c13) Liu; the startup pages and the set-up of the upscalers also follow it
  - [OpenPAL4](https://github.com/betesla/OpenPAL4) (C++, GPL-3.0-or-later): reference for file formats and some of the rules; the source files name their origin
  - [LXGW WenKai](https://github.com/lxgw/LxgwWenKai) (OFL 1.1): the font of the startup pages, cut down to the common characters and renamed; its license is `Assets/Resources/Fonts/NoticeKai-OFL.txt`
  - Unity packages: [URP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@latest), [Input System](https://docs.unity3d.com/Packages/com.unity.inputsystem@latest), [uGUI](https://docs.unity3d.com/Packages/com.unity.ugui@latest)

## License
The code of this project is under GPL-3.0, see [LICENSE](LICENSE).
