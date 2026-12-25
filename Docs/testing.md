# 测试

[返回 README](../README.md)

- `Tools/ResourceTests`：不用 Unity，逐个解析数据里的全部资源和脚本；`ResourceTests <gamedata> package <临时文件夹> [数据包]` 测试导入
- 无人值守试玩（截图和 result.txt 写到指定文件夹，不碰正式存档）：
  `-executeMethod Pal4Build.Play -data <gamedata> -autotest <文件夹>`，再加下面之一：
  不加 = 走开场剧情；`-scene Q01/Q01,Q02/Q02` = 场景巡览；`-systems Q02/Q02 -progress 20100` = 逐个交谈、逐个触发、存读档（加 `-shop shop031` 再试买卖）；
  `-battle 2500,2501 -level 40` = 一场战斗（`-quick 1` 快速战斗，`-first 1|2` 先攻/被偷袭，`-vip 回合,怪物,结果` 剧情结束条件，`-ground CA12 -opening CA6` 指定镜头，`-shows 5501,5513` 逐个演示特技，`-team 023` 指定上场的人）；`-windows Q02/Q02 -progress 80100` = 系统界面（加 `-shop shop031` 则是商店、大地图、小游戏等窗口）；
  `-settings Q02/Q02 [-pack <高清界面 ZIP>]` = 游戏设置逐项（先导入这个包）；`-visuals Q09/Q09 [-lamps M08/1]` = 水面、环境光遮蔽、超分辨率、火光和各项耗时；`-use Q02/Q02` = 鼠标指针、拾取、用药、丢弃；
  `-signs Q01/Q01 -progress 10201` = 门口的箭头；`-saver M01/1` = 存档点与迷宫存档限制；`-options Q02/Q02` = 系统设定页逐个按钮；`-facets Q01/Q01,Q02/Q02` = 环境光遮蔽近景对比；
  `-field M14/1 -progress 100600` = 野外遇敌、天气、滤镜（加 `-leap 1` 则是跳跃、解毒、随从）
  `-tale M01/1 -entry func2004 -progress 10602 [-words 拼了]` = 放一段剧情并拍下说到这些字时的画面；`-chests M01/1,M01/2` = 逐个开宝箱、拾取，再存读档核对；
  `-chime Q02/Q02 -progress 80100` = 界面音效、滚轮、小地图开合、视距；`-shapes 1680x720,960x720 [-view title,menu,talk,fight]` = 开着窗口改变画面比例；场景写成 `Q02/N10:N10b` 指定同一地图的某个版本
  `-blows 1:BtnAttack:0:2,0:BtnStunt:5502:5 [-monster 2597]` = 每次出手打几下（谁:指令:编号:应有段数）；`-scenes M01/1 -entry func2004` = 转身、立绘、分页、自动剧情、倍速、跳过；`-near M01/3` = 镜头距离、提示框、数字、跳过影片；
  `-fixes Q01/Q01 [-things 1,2] [-left MN002,MN003] [-parts things,fights,saves]` = 爬藤、遗留的人物、进战斗的画面、R 键、战后免疫、导出存档；
  `-returns Q02/Q02 -parts arrive [-doors func1001,func1002]` = 过门和读档后镜头在人物身后；`-parts chest [-from Q02/N02]` = 开箱、拾取、离开再回来；`-parts dark -entry func2002 [-pace 10]` = 跳过（或高倍速放完）剧情后战斗画面正常；`-parts map` = 黑幕下打开大地图；`-parts aim` = 逐个敌人出手时的朝向；
  `-mends M02/1 [-parts sky,theft,purse,revive,crit,click,end]` = 天空、偷窃、失去金钱、复活的血条、暴击特效、点空白处攻击、战后结算；`-parts stunts [-stunts 5501,5502] [-garb 1] [-team 123]` = 特技放完身上不留特效；`-mends Q02/Q02 -parts music,wheel,walk,notes` = 音乐切换、滚轮、自动行走、提示框；`-tale … -listen 1` = 剧情结束后接回场景曲
  `-notice 1`（或 `-notice pad`，用手柄按最后一下）= 启动时的两页说明：五种画面比例、翻页的按键、进入标题；其他测试都跳过这两页

- 不提问直接导入数据包（Windows 上只剩这个命令行方式）：`-import <数据包>`；再加 `-installto <文件夹>` 则解到那里，只在这一次使用
