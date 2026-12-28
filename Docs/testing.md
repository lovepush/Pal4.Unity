# 测试

[返回 README](../README.md)

- `Tools/ResourceTests`：不用 Unity，逐个解析数据里的全部资源和脚本；`ResourceTests <gamedata> package <临时文件夹> [数据包]` 测试导入（在 Linux 上用普通用户运行时，还会测试安卓那种“文件已打开、但自己无权再打开”的情况）；`ResourceTests none packs <临时文件夹> [高清界面 ZIP] [程序自带插件的文件夹]` 测试插件的清单、导入、更新、依赖和先后（不用游戏数据）；`ResourceTests <gamedata> patrol` 运行 NPC 巡逻单元测试与全游戏 121 个巡逻 NPC 120 秒仿真
- 无人值守试玩（截图和 result.txt 写到指定文件夹，不碰正式存档）：
  `-executeMethod Pal4Build.Play -data <gamedata> -autotest <文件夹>`，再加下面之一：
  不加 = 走开场剧情；`-scene Q01/Q01,Q02/Q02` = 场景巡览；`-systems Q02/Q02 -progress 20100` = 逐个交谈、逐个触发、存读档（加 `-shop shop031` 再试买卖）；
  `-battle 2500,2501 -level 40` = 一场战斗（`-quick 1` 快速战斗，`-first 1|2` 先攻/被偷袭，`-vip 回合,怪物,结果` 剧情结束条件，`-ground CA12 -opening CA6` 指定镜头，`-shows 5501,5513` 逐个演示特技，`-team 023` 指定上场的人）；`-windows Q02/Q02 -progress 80100` = 系统界面（加 `-shop shop031` 则是商店、大地图、小游戏等窗口）；
  `-settings Q02/Q02 [-pack <高清界面 ZIP>]` = 游戏设置逐项（先导入这个包），最后用临时插件测试插件管理页；`-wind Q01/Q01,Q02/Q02 [-scales 1] [-film 90]` = 草木摆动前后对比、耗时和开关，`-scales` 逐个试超分辨率，`-film` 把每一帧写成图片；`-windall Q04,M13`（或 `all`）= 插件写到的每张地图、每种植物各拍一张，会动的地方标红；`-sun Q02/Q02,Q01/Q01` = 日光影子：同一处开和关各一张、走进阴影时的渐变、耗时和开关；`-sunall M0,Q04`（或 `all`，时间较长，最好分成几份同时跑）= 每张地图无影子、有影子、站在阴影里各一格，四张地图拼一张图；`-suns Q02/Q02`（或 `all:M01,Q0`）= 从地面光照图里画好的影子量出太阳的方向和明暗，结果的 `SUN` 行填进 `Assets/Resources/Sun.txt`；`-lens Q02/Q02,Q13/Q13` = 景深：自由视角的平时、放平、仰视、俯视、拉近、拉远六个角度，自由视角下的对话，以及剧情镜头，各拍关/轻量/增强；检查人物和中间距离的景物没有变虚、远景变柔、转动镜头一圈不跳变、对话开始和结束时平稳过渡、耗时和开关，并确认战斗中不用（一张地图约 50 秒，建议一次一张）；`-life Q02/Q02,M03`（或 `all`）= 飞羽游鳞：插件写到的每张地图里，每一群先快进 60 秒，逐步检查有没有穿墙、蹭地、离开水，再各拍一张；`-plants Q02,M05`（或 `all`）`[-spots 2] [-views 0] [-stroll 1]` = 草丛和野花：每张地图种了多少、长在哪些贴图上、有没有长在水里或屋檐下，同一处没有和有各一张，第一张地图测耗时和开关，`-stroll` 边走边拍一张；`-ground Q02/Q02` = 地面用了哪些贴图、各占多少、绿不绿，拼成一张图，给新地图写 `scene/plants` 时用；第一张地图另外测耗时，以及停用插件、原版效果、下雨时的开关（`-views 0` 不拍照，30 张地图约 40 秒）；`-scenery Q02/Q02,M03 -of base-terrain,base-trees [-views 3] [-rich Trees] [-pace 1] [-probe 0.5,0.5]`（或 `all`）= 材质、山形、树木和散布物：同一处没有和有这些插件各一张、每样有多少、开关、耗时，`-rich` 到某样最多的地方去看，`-look` 指定机位，`-probe` 说出画面某点后面是哪张贴图；日志里 `[shape] … gaps` 是变形后多出来的缝；`-materials M12/1 [-trees 1]` = 每张贴图拼成一张图，给 `pictures.txt` 分类时用；`-lifeplan C:\...\wish.txt` = 按愿望单（每行 `Q02/Q02 koi*3 white*1 swallow*3`，`white*2~` 表示停在草上而不是花上）找出不穿墙、有人走过时看得见的路线，写成插件用的 `.json`；`-lensstory M01/1 -entry func2004` = 自动播放一段剧情，逐句记下对焦在谁身上、多远到多远是清楚的；`-visuals Q09/Q09 [-lamps M08/1]` = 水面、环境光遮蔽、超分辨率、火光和各项耗时；`-use Q02/Q02` = 鼠标指针、拾取、用药、丢弃；
  `-update 1` = 版本更新：用临时的假列表试标题提示、更新说明、镜像失效、限流、设置页的开关和线路，不打开浏览器；`-update net` = 真的经镜像站和直连各查一次；`-update start` = 走程序自己的启动检查。带 `-from <文件夹> -cache <文件夹>` 时测试下载和安装（文件夹里有 `list.json`、测试密钥签名的清单、ZIP、`key.txt`，换程序时还要 `words.txt`、`more.txt`）：`-update parts` = 假清单、坏文件、半个文件、取消、自动更新和设置页，不启动别的程序；`-update whole` / `auto` = 让程序的一份副本真的更新自己（手动 / 自动，后者要启动两次），`done` / `undone` = 更新后启动的程序检查结果；`-update real` = 从真的发布页下载，中途停下再续传。`ResourceTests none updates <临时文件夹> [签名清单]` 测试签名、解压、替换和回滚。`ResourceTests none releases [真实列表的 JSON 或 atom 文件]` 测试版本号比较和列表解析；
  `-signs Q01/Q01 -progress 10201` = 门口的箭头；`-saver M01/1` = 存档点与迷宫存档限制；`-options Q02/Q02` = 系统设定页逐个按钮；`-facets Q01/Q01,Q02/Q02` = 环境光遮蔽近景对比；
  `-field M14/1 -progress 100600` = 野外遇敌、天气、滤镜（加 `-leap 1` 则是跳跃、解毒、随从）
  `-tale M01/1 -entry func2004 -progress 10602 [-words 拼了]` = 放一段剧情并拍下说到这些字时的画面；`-chests M01/1,M01/2` = 逐个开宝箱、拾取，再存读档核对；
  `-chime Q02/Q02 -progress 80100` = 界面音效、滚轮、小地图开合、视距；`-shapes 1680x720,960x720 [-view title,menu,talk,fight]` = 开着窗口改变画面比例；场景写成 `Q02/N10:N10b` 指定同一地图的某个版本
  `-blows 1:BtnAttack:0:2,0:BtnStunt:5502:5 -monster 2597` = 每次出手打几下（谁:指令:编号:应有段数；默认的怪物血少，多段的招打不完）；`-scenes M01/1 -entry func2004` = 转身、立绘、分页、自动剧情、倍速、跳过；`-near M01/3` = 镜头距离、提示框、数字、跳过影片；
  `-fixes Q01/Q01 [-things 1,2] [-left MN002,MN003] [-parts things,fights,saves]` = 爬藤、遗留的人物、进战斗的画面、R 键、战后免疫、导出存档；
  `-returns Q02/Q02 -parts arrive [-doors func1001,func1002]` = 过门和读档后镜头在人物身后；`-parts chest [-from Q02/N02]` = 开箱、拾取、离开再回来；`-parts dark -entry func2002 [-pace 10]` = 跳过（或高倍速放完）剧情后战斗画面正常；`-parts map` = 黑幕下打开大地图；`-parts aim` = 逐个敌人出手时的朝向；
  `-mends M02/1 [-parts sky,theft,purse,revive,crit,click,end]` = 天空、偷窃、失去金钱、复活的血条、暴击特效、点空白处攻击、战后结算；`-parts stunts [-stunts 5501,5502] [-garb 1] [-team 123]` = 特技放完身上不留特效；`-mends Q02/Q02 -parts music,wheel,walk,notes` = 音乐切换、滚轮、自动行走、提示框；`-mends Q02/Q02 -parts aim` = 特效里飞出去的东西朝着自己的去向（上清破云剑、千方残光剑的剑尖和落下的冰块朝下，火晶朝上）；`-tale … -listen 1` = 剧情结束后接回场景曲
  `-repairs M02/1 -parts strength,flight [-spells 5002,5026]` = 先加血后起身（草药、复活、仙术）、逃跑跳出后不再出现在原位；`-parts blows [-stunts 5508] [-monsters 2597,2597] [-garb 1] [-team 123]` = 每招第一次出伤害相对动作的时间；`-repairs M03/1 -progress 10602 -parts story [-names m02-01-01] [-entry func2001]` = 剧情前后和读档后的怪物一致；`-repairs Q01/Q01 -parts fly`（蝴蝶用 M12/1）= 特效里会动的鸟和蝴蝶；`-parts drag` = 右键转视角（有位移、只有位置、位移乱跳的三种鼠标）；`-parts title` = 标题各页背景；`-parts map [-others Q02/Q02]` = 小地图不变白；
  `-patrol Q02/Q02,Q03/Q03S,Q05/Q05 [-progress 20100]` = NPC 自动巡逻（路径步行、随机漫步、原地 `C13` 动作、贴地、对话 `giNpcPauseBeh`/`giNpcResumeBeh` 暂停恢复与隐藏重显）
  `-stages M02A,M17A [-views usual,sky,back,side] [-packs base-clouds] [-lenses 1] [-move 1] [-cost 1] [-list BtnStunt]` = 逐个战斗场景：插件开关前后、景深、会动的部分、耗时、指令列表；
  `-lensshapes Q02/Q02 [-yaw 40]` = 四种焦外款式、旋焦、暗角；`-repairs M02/1 -parts joint [-mash] [-low] [-combo] [-long]` = 合击后各人的行动条和回合（`-mash` 连续按确定）；
  `-scenery … -of base-clouds -skies 1` = 找空旷处看天；`-scenery … -of base-clouds -flows 1` = 找瀑布和溪流，高级水面开关前后
  `-audit Q01/Q01 -touch [-parts sound,saves,resume,steps,monsters,orbs,pads,puzzle,glow,shake,night,broken]` = 换声音设备后音乐接着放、坏存档读副本、导入存档包、程序被系统结束后接着玩、脚步声、怪物放弃追赶、宝珠机关和反光、手柄、拼图拖动、武器拖尾和注灵光效（`-spells 8061,8077 -who 0123`）、镜头抖动（`-shakes H_082`）、日夜音乐、读不出的场景退回标题；全部跑要几分钟，可以按 `-parts` 分成几份同时跑；`broken` 里的一条 `no scene model` 是故意造成的，不计入错误
  `-notice 1`（或 `-notice pad`，用手柄按最后一下）= 启动时的两页说明：五种画面比例、翻页的按键、进入标题；其他测试都跳过这两页

- 原版存档：`-official <存档包.zip> [-every 8] [-play 0,3,40]` = 逐个读入、转成本作存档再转回去，列出不同之处；整包导入、导出、单个导入、坏文件；读几个进游戏拍照；限时剧情的剩余时间。`Tools/ResourceTests` 的 `saves <存档包.zip>` 只核对逐字节读写
- OpenPAL4 存档包：`-openpal <包.pal4save> -official <同一批存档.zip>` = 两边导入的结果必须相同；缺文件、改坏、重复、清单有错的包全部拒收且原有存档不变；编号带前导零、JPG 缩略图、整个游戏文件夹的 ZIP。包可以用 OpenPAL4 源码里的 `SavePackageWriter.java` 生成
- 剧情里的人物：`-cast Q03/Q03X:22100:func2005,…` = 从这个地点按这个进度放完剧情，逐帧核对：队伍里的人不能同时出现两个（本人和剧情用的替身），不能站到战斗场地上，放完以后领队要在、而且要看得见；`-castlist 文件 -every i/n` = 分份放一整张表（一行一段：`地点:进度:函数[:对白句数[:从第几条指令开始不理条件]]`）；`-lead 1` = 先让别人走在前面；`-snap 词,词` = 说到这些词时拍照，`-each 秒` = 每段最长时间；
- 进入地点的过渡：`-arrive M03/1:20600,Q01/Q01:10601` = 按这个进度到那里，逐帧核对：能看见以后 1.5 秒内不能又变黑或跳镜头；`-arrive M01/1:10600:func2003` = 先放这段剧情（或 `Q02/Q02:20300:func1002` 过门），看它换到的地方；`-pics 1` 拍照，`-bare` 是修正以前的样子；`-shapes 3200x1440,720x1280 -view lost` = 战斗失败的画面
- 多队怪物：`-crowd M07/3 [-pull 6]` = 几队一起追上来，进同一场战斗，轮流补位直到打完；`-crowd M07/1 -called 2521,2521` = 会召唤的怪物；`-crowd M01/1 -early <存档包.zip>` = 剧情开头还没开放的页面和指令
- 看某样东西：`-sights Q02/Q02 -names qizi` = 找出用这张贴图的东西，四面拍照；`-names ?` 列出全部贴图；`-rim 8` = 站在能走到的最外缘向外看（天空和云海的边界）；`-look x,y,z,x,y,z` = 从指定位置看
- 触屏：`-fingers Q02/Q02 -touch` = 用模拟的手指走动、转镜头、拉远、点人物、对话、菜单、战斗；`-touch` 让电脑按手机的方式显示，`-cutout 40,20` 模拟左右两边的摄像头开孔（界面单位）
- 触屏文字：`-fingers Q02/Q02 -touch -lessons 1` = 列出换过说法的教学和帮助，还提到键鼠就报错
- 手机负载：`-load Q02/Q02,M02/1 [-ground M02A] [-brief] -onscreen` = 标题、各地、战斗的帧耗时，逐项关掉插件、抗锯齿、分辨率；`-weigh [-of base-clouds,…]` = 同一画面每帧多画几遍，算出画一遍真正要多久（显卡闲时会降频，单看一帧不准），再逐项关掉；`-thrifty` = 电脑用手机的画法，`-blocks` = 电脑也直接用压缩块贴图；`-paces` = 各种帧率请求实际得到多少。编译前设环境变量 `PAL4_STATS=1` 才有 GPU 耗时
- 在手机上跑任何测试：`adb shell am start -n com.pal4unity.game/com.unity3d.player.UnityPlayerGameActivity -e unity '-autotest /sdcard/Android/data/com.pal4unity.game/files/test/a -onscreen -fingers Q02/Q02'`，再用 `adb pull` 取回
- 真实窗口：任何测试再加 `-onscreen`（去掉 `-batchmode`），画面走玩家看到的那条路（界面盖在窗口上、超分辨率、`-force-d3d12`），截图取自窗口；`-put scaling=7,sharpness=0,scale=1,lens=2,map=0` 指定这次用的设置
- 不提问直接导入数据包（Windows 上只剩这个命令行方式）：`-import <数据包>`；再加 `-installto <文件夹>` 则解到那里，只在这一次使用
