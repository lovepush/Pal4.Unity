# 插件格式

插件只放数据，不放程序。能改哪些东西由程序里登记的“功能地址”决定。

## 文件

一个文件夹，或把它压成 ZIP（后缀 `.pal4pack` 或 `.zip`）。最外层放 `manifest.json`，用 UTF-8 保存：

```json
{
  "formatVersion": 1,
  "id": "my-pictures",
  "version": "1.0.0",
  "game": "PAL4",
  "title": "我的界面",
  "description": "换掉几张界面图片。",
  "requires": [],
  "entries": [
    { "target": "ui/sprites", "source": "ui" }
  ]
}
```

| 字段 | 写法 |
|---|---|
| `formatVersion` | 目前是 1 |
| `id` | 插件编号，英文字母、数字、点、横线、下划线，最多 60 个字符，不分大小写 |
| `version` | 三段数字，如 `1.0.0` |
| `game` | `PAL4` |
| `title` / `description` | 单行文字，最多 40 / 200 个字；说明可以不写 |
| `introduction` | 完整介绍，在插件管理里点插件名时显示；最多 2000 个字，可以用 `\n` 换行，可以不写 |
| `requires` | 需要的其他插件的编号，可以不写 |
| `entries` | 每项一个 `target`（功能地址）和 `source`（插件里的位置），场景类的还可以写 `maps` |

`maps` 写成 `["Q02/Q02", "Q08/Q08"]`，不写就是所有地图。

## 功能地址

| `target` | 内容 | `source` | 状态 |
|---|---|---|---|
| `ui/sprites` | 界面图片 | 里面有 `sprites.txt` 的文件夹；不能写 `maps`，只能有一项 | 可用 |
| `scene/wind` | 草木摆动 | `.json` 文件，写法见下面“草木摆动” | 可用 |
| `scene/wildlife` | 飞鸟、蝴蝶和鱼 | `.json` 文件，写法见下面“飞羽游鳞” | 可用 |
| `scene/plants` | 补草和野花 | `.json` 文件，写法见下面“芳草野花” | 可用 |
| `scene/textures` | 地表与建筑的细节 | `.json` 文件，写法见下面“地表、建筑和材质光影” | 可用 |
| `scene/surfaceart` | 光照在材质上的起伏和反光 | `.json` 文件，写法见下面“地表、建筑和材质光影” | 可用 |
| `scene/understory` | 树下的蕨和灌木 | `.json` 文件，写法见下面“散布在地上的东西” | 可用 |
| `scene/litter` | 落叶 | `.json` 文件，写法见下面“散布在地上的东西” | 可用 |
| `scene/stones` | 碎石 | `.json` 文件，写法见下面“散布在地上的东西” | 可用 |
| `scene/borders` | 墙根和崖边的藤草 | `.json` 文件，写法见下面“散布在地上的东西” | 可用 |
| `scene/landform` | 圆润的山坡和岩壁 | `.json` 文件，写法见下面“山形和轮廓” | 可用 |
| `scene/geometry` | 岩石的碎边、建筑的磨边 | `.json` 文件，写法见下面“山形和轮廓” | 可用 |
| `scene/trees` | 更丰满的树 | `.json` 文件，写法见下面“树木重制” | 可用 |
| `scene/clouds` | 天上的云和地上的雾 | `.json` 文件，写法见下面“体积云雾” | 可用 |

`sprites.txt` 每行一张图，`set:图集名 image:图片名`，一个制表符，再写文件（相对这个文件夹）：

```
set:gy0 image:gou	sprites/gou.tga
```

## 草木摆动

告诉程序地图里哪些贴图是会动的植物。模型和图片不用改。例子（`StreamingAssets/packs/base-wind/q08.json`）：

```json
{
  "strength": 0.9,
  "direction": 20,
  "plants": [
    { "texture": "hua2", "kind": "vine", "root": "top", "area": [0, 0, 1, 0.56] },
    { "texture": "t01", "kind": "leaf", "root": "bottom", "area": [0.42, 0, 1, 1] },
    { "texture": "xiaohua", "kind": "grass" }
  ]
}
```

| 字段 | 写法 |
|---|---|
| `strength` | 风力 0～3，不写是 1（微风） |
| `speed` | 快慢 0.1～3，不写是 1 |
| `direction` | 吹向哪边，角度，不写是 35 |
| `plants` | 每项一种植物，同一张贴图可以按不同区域写几项 |
| `texture` | 贴图名，不带后缀，不分大小写 |
| `kind` | `grass` 长在地上的草和花，越高摆得越多；`leaf` 树枝和叶片，树干不动；`vine` 垂下来的藤，越低摆得越多；`tree` 整棵树画在一张图上 |
| `root` | 这一枝在图片的哪一边固定住：`top`、`bottom`、`left`、`right`；不写就按模型的高低算 |
| `area` | 图片里会动的那一块：左、上、右、下，0～1，从左上角算起。树皮和树叶画在同一张图上时用它留下树皮 |
| `sway` | 摆动幅度 0～3，不写是 1 |
| `foot` | 有人走过时会不会弯下去；`grass` 不写就是会，其他不写就是不会 |

同一张地图有几个插件都写了同一张贴图时，用排在上面的那个。

## 飞羽游鳞

告诉程序一张地图里有哪些动物、沿哪条路线活动。模型和颜色在程序里，不用图片。例子（`StreamingAssets/packs/base-wildlife/q08.json`）：

```json
{
  "animals": [
    { "kind": "koi", "count": 4, "path": [[913.7, -353.1, 204.6], [820.7, -353.1, 224.3], [821.4, -353.1, 318.8]] },
    { "kind": "white", "count": 2, "size": 1.2, "path": [[-332.3, 82.7, -345.6], [-308, 102.5, -327.3], [-365, 81.9, -350.5]] }
  ]
}
```

| 字段 | 写法 |
|---|---|
| `kind` | 鱼：`koi` 锦鲤、`gold` 金色锦鲤、`crucian` 鲫鱼、`minnow` 小鱼、`blackcarp` 青鱼、`bitterling` 鳑鲏、`grasscarp` 草鱼、`barbel` 鲃鱼；鸟：`swallow` 燕子、`sparrow` 麻雀、`magpie` 喜鹊、`dove` 鸽子、`gull` 海鸥、`egret` 白鹭、`crane` 鹤、`kite` 鹰；蝴蝶：`white` 白、`sulphur` 黄、`amber` 橙、`azure` 蓝、`swallowtail` 凤蝶、`ringlet` 褐、`emperor` 紫、`tiger` 青斑 |
| `count` | 这一群有几只，1～8，不写是 1；一张地图合计最多 60 只 |
| `size` | 大小 0.3～3，不写是 1 |
| `speed` | 快慢 0.2～3，不写是 1 |
| `path` | 3～32 个点，首尾相接。坐标是原版地图的坐标，第二个数字是高度。鱼和鸟沿着它绕圈，蝴蝶从一个点飞到下一个点，停一会儿再走；鱼的所有点要在同一个水面上 |

程序不检查路线会不会穿墙，写的人要自己看。同一张地图有几个插件时，只用排在最上面的那个。鸟和蝴蝶在雨、雪、风沙里和剧情镜头前不出现，鱼一直在；鸟飞出画面后会隔一阵才回来。

## 芳草野花

给一张地图画在地面上的草地添上立体的草丛和野花。位置不用写：程序在人能走到的地方附近，看地面贴图哪里是绿的就种在哪里，颜色和明暗也取自那里的地面；屋檐和桥下、水里、摆着东西的地方不种。例子（`StreamingAssets/packs/base-meadow/q09.json`）：

```json
{
  "grass": 0.6,
  "flowers": 0.5,
  "skip": ["s02", "lt*", "wall*"]
}
```

| 字段 | 写法 |
|---|---|
| `grass` | 草的疏密 0～2，不写是 1，0 是不种 |
| `flowers` | 花的多少 0～4，不写是 1，0 是不种；和 `grass` 不能都是 0 |
| `height` | 草和花的高矮 0.4～2，不写是 1 |
| `green` | 地面的绿要比红多多少倍才种，0.8～2，不写是 1.04 |
| `blue` | 地面的绿要比蓝多多少倍才种，0.8～3，不写是 1.08。草长到灰绿色的石头上时调高它，如 1.45 |
| `only` | 只在这些贴图上种；不写就是所有贴图。贴图名不分大小写，末尾可以用 `*` |
| `skip` | 这些贴图上不种，写法同上。菜地、台阶、墙、石像这类绿色的东西写在这里 |
| `kinds` | 用哪几种花：`white`、`yellow`、`pink`、`violet`、`blue`、`coral`、`snow`；不写就是都用 |

一个空的 `{}` 就能用。一张地图最多 26 万株，超过时均匀地减少。同一张地图有几个插件时，只用排在最上面的那个。草随“草木摆动”的风摆，那张地图没有写风时不动，人走过时照样会弯。

## 地表、建筑和材质光影

`scene/textures` 让近看的地面和墙有细节，`scene/surfaceart` 让光照出表面的起伏和反光。两者写法相同：告诉程序每张贴图画的是什么。贴图本身不变，例子（`StreamingAssets/packs/base-surfaceart/m12-1.json`）：

```json
{
  "turf": ["dong04", "dong05", "dong08"],
  "boulder": ["dong01", "dong02", "dong03", "shan01"]
}
```

| 字段 | 写法 |
|---|---|
| `strength` | 强弱 0.1～2，不写是 1 |
| `turf` `soil` `sand` `stone` `cliff` `boulder` `roof` `wood` `brick` `metal` `foliage` `bamboo` | 草地、泥土、沙地、石板、有层理的山崖、没有层理的石头、瓦、木、砖墙、金属、枝叶、竹，至少写一种；后面是贴图名的列表，不分大小写，末尾可以用 `*` |
| `gravel` `snow` `building` | 碎石地、雪地、其他建筑表面；只有 `scene/textures` 有这三种 |

草地贴图里混着的小路和石边不用另写，程序按颜色分开。

## 散布在地上的东西

四个功能写法相近，位置由程序自己找，颜色和明暗取自所在的地面：

| `target` | 必须写 | 还可以写 |
|---|---|---|
| `scene/understory` | `ground` 长在哪些地面上、`trees` 哪些贴图是树叶（只长在树冠下面） | |
| `scene/litter` | `ground`、`trees`；落叶的颜色取自上面的树叶 | `needles` 哪些是针叶树 |
| `scene/stones` | `moss` 草地、`earth` 泥地、`shore` 沙地、`slate` 碎石地，至少一种；不同地面的石头颜色不同 | `cliffs` 哪些是山崖，崖脚石头多而大 |
| `scene/borders` | `ground`，以及 `walls`、`cliffs` 至少一种；长在它们与地面相接的地方和崖边 | |

都可以写 `density`（疏密 0.1～4）和 `size`（大小 0.4～2.5），不写是 1。人能走到的地方只放踩得过去的小石子。

## 山形和轮廓

`scene/landform` 写 `rock`（岩石）、`slope`（草坡、土坡、沙丘、雪坡），至少一种；`scene/geometry` 写 `rock`、`building`（房屋、台阶、石板、木构），至少一种。都可以写 `strength`（0.1～2）。

形状在进地图时算出来。人能走的地面、与别的东西相接的边、门和房屋四周保持原样，所以走路、跳跃和碰撞与原版相同。

## 树木重制

```json
{
  "twigs": [ { "texture": "t01", "area": [0.42, 0, 1, 1] } ],
  "whole": ["pianshu*"]
}
```

| 字段 | 写法 |
|---|---|
| `twigs` | 用一片片枝叶搭成的树：`texture` 贴图名，`area` 图片里画着枝叶的那一块（左、上、右、下，0～1），其余算树皮。枝叶变弯、变密，树干变圆 |
| `whole` | 整棵树画在一张图上的贴图，在外面补一圈枝叶 |
| `strength` | 强弱 0.1～2，不写是 1 |

`twigs` 和 `whole` 至少写一种。同一张地图有几个插件写了同一个功能时，只用排在最上面的那个。

## 体积云雾

例子（`StreamingAssets/packs/base-clouds/battle-m02a.json` 的写法）：

```json
{ "cover": 0.55, "sky": ["yun"], "low": 5, "full": 12, "height": 1.2, "mist": 0.54, "mistto": 90, "mistmost": 0.4 }
```

- 战斗场景也能写进 `maps`：`CombatWorld/M02A`。`scene/wind` 同样可以。
- `cover`：云量，0 到 1；不写就没有云。`cover` 和 `mist` 至少写一项。
- `density`、`height`、`size`、`speed`：浓淡、厚度、大小、飘动快慢，都是 1 为正常。`direction`：往哪边飘（度）。
- `sky`：天空的贴图名。名字以 `yun`、`tiankong` 开头的天空层自动认出；战斗场景的天空画在场地四周的板子上，要在这里写明。
- `low`、`full`：云从地平线以上多少度开始出现、多少度以上完整；下面留给画上去的远山和树梢。
- `calm`：把原来画上去的云抹掉多少，默认 0.85；天空图里还画着楼阁或山时写 0。`ground`：天空图下面多大一部分画的是地面，那一部分保持原样，挡在云前面。
- `lit`、`shade`：云的亮部和暗部颜色（`#RRGGBB`），不写就从天空图里取。`sunyaw`、`sunpitch`：光从哪里来，地图有日光时用日光的方向。
- `mist`：雾，1000 个单位外的东西被挡住多少。`mistfrom`、`mistto`：雾的下边和上边，从能走的较低地面算起；`mistmost`：最多挡住多少；`mistsize`：雾团大小；`mistcolor`：颜色。

内置插件的这些文件由 `Tools/ScenePacks/clouds.py` 生成，改数值改那里再运行一次。

## 规则

- 导入的插件放在程序旁边的 `mods`；那里写不了时放在用户目录的 `mods`。也可以直接把文件夹放进去。
- 编号相同就是同一个插件：导入会换掉旧的，旧文件移到 `mods-removed`，启用状态和先后不变。
- 新导入的排在最上面。几个插件改同一样东西时，排在上面的优先。
- 有问题的插件单独停下，插件管理页写出原因，不影响其他插件和游戏。
- 内置插件放在 `Pal4Unity_Data/StreamingAssets/packs`（安卓版在安装包里，每个版本第一次启动时取出到应用自己的目录），只能停用，编号不能被导入的插件占用。目前有十三个：`base-wind`（风动草木），覆盖全部有草木的 46 张室外和迷宫地图和 15 个战斗场景；室内、墙上的爬藤和远景的背景树不动。`base-wildlife`（飞羽游鳞），30 张城镇、野外地图，夜间的地图只有鱼；山洞、鬼界、水下和琼华派陷落后的地方没有。`base-meadow`（芳草野花），28 张有草地的城镇和野外地图。`base-clouds`（体积云雾），45 张地图和全部 40 个战斗场景。下面九个只用于室外和迷宫，不动室内：`base-terrain`（地表与建筑材质）80 张、`base-surfaceart`（材质光影）73 张、`base-cliffs`（山崖与建筑轮廓）78 张、`base-landform`（山川重塑）56 张、`base-stones`（山野碎石）50 张、`base-borders`（墙角植被）43 张、`base-trees`（树木重制）36 张、`base-litter`（林间落叶）36 张、`base-understory`（树下草木）30 张；它们的数据由 `Tools/ScenePacks/make.py` 按 `pictures.txt` 里每张贴图的分类生成，改分类后重新运行即可。安卓版还读不到这个位置。
- 画面效果选“原版”时，所有插件都不生效。
- 不收 `.pal3pack`，也不收带程序文件（`.exe`、`.dll`、`.bat` 等）的包。

## 旧格式

没有 `manifest.json`、但有 `gamedatas/ui/sprites.txt` 的包（如 `Pal4.Unity.HD`）当作界面图片插件，编号是文件夹名，名字和版本取自 `pack.json` 或 `mod.json`。不用改文件。
