// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System.Text.RegularExpressions;

namespace Pal4.Game
{
    /// The teaching pages of the original speak of a mouse and of keys. On a telephone these sentences tell what the fingers do; everything else stays as it was written.
    public static class TouchWords
    {
        static readonly (Regex was, string now)[] Said =
        {
            (new Regex("只要一直按住鼠标左键就可以控制人物[\\s\\S]*?也能实现同样的功能。"), "在画面左半边按住并推动，就可以控制人物移动，推得轻走得慢；在画面右半边拖动可以转动镜头，两指张开或合拢可以拉近、拉远。点一下人物或物件，就能交谈、调查。"),
            (new Regex("，或者使用键盘上的“R”键"), ""),
            (new Regex("鼠标左键点击头像"), "点击头像"),
            (new Regex("[ \\t　]*另外，使用键盘上的“F1”～“F7”键[^\\r\\n]*[\\r\\n]*"), ""),
            (new Regex("在城镇的户外、或是在迷宫中，可以按键盘上的[\\s\\S]*?上下调整视角"), "在城镇的户外、或是在迷宫中，用一根手指在画面右半边左右、上下拖动，就可以转动视角"),
            (new Regex("点击画面左下角的(<image set=maimai0 name=ma_lubiao/>)"), "点击画面右下角的“路标”$1"),
            (new Regex("点击画面左下角的(</dc0>)?(<image set=maimai0 name=ma_ji1/>)"), "点击画面右下角的“技能”$1$2"),
            (new Regex("也可以直接按下键盘上的“TAB”键来切换"), "也可以直接点画面右下角的“换人”来切换"),
            (new Regex("只要按下键盘上的空格键，就会出现跳跃聚气条，聚气越多，跳得越远"), "只要按住画面右下角的“跳跃”按钮，就会出现跳跃聚气条，聚气越多，跳得越远，松开手指就会起跳"),
            (new Regex("迅速按下键盘上的“SPACE”键"), "迅速点一下画面"),
            (new Regex("不停按键盘的“SPACE”键"), "不停点击画面"),
            /* and the help of the game */
            (new Regex("鼠标左键单击，"), "点一下，"),
            (new Regex("另外，按一下键盘上的“F”键，人物会自动向前奔跑[\\s\\S]*?则会取消自动前进。"), ""),
            (new Regex("[ \\t　]*使用键盘上的“F1”～“F7”键[^\\r\\n]*[\\r\\n]*"), ""),
            (new Regex("另外，如果把鼠标移动到小地图上标志出的特殊位置，会在鼠标位置显示更详细的信息。"), ""),
            (new Regex("也可以使用左下方的<image set=maimai0 name=ma_ditu/><dc0>，或是键盘上的“M”键，来关闭"), "也可以点小地图左上角的指北针<dc0>，来关闭"),
            (new Regex("此时按下“SPACE”键就能进行跳跃"), "此时按住画面右下角的“跳跃”按钮，松开手指就能跳跃"),
            (new Regex("记得按鼠标左键或“SPACE”键哦"), "记得点一下画面哦"),
            (new Regex("如果把鼠标移到场景内NPC的身上，会出现可爱的笑脸图案，这个时候不用矜持什么，把鼠标左键按下去，就可以和对方攀谈。"), "看到场景内的NPC，不用矜持什么，用手指点一下对方，就可以和对方攀谈。"),
            (new Regex("使用键盘的\\s*“SPACE”键，他也一样"), "走近之后点一下画面，他也一样"),
            (new Regex("只需要把鼠标移上去，然后点击左键，或是靠近之后按“SPACE”键"), "只需要用手指点一下，或是靠近之后点一下画面"),
            (new Regex("也可以直接使用键盘上的“Tab”键进行切换"), "也可以直接点画面右下角的“换人”进行切换"),
            (new Regex("小地图的一旁，会显示(<image set=maimai0 name=ma_ji1/>)<dc0>，用鼠标左键轻轻一点，或是按键盘“C”键都可以使用。"), "画面右下角有“技能”按钮$1<dc0>，轻轻一点就可以使用。"),
            (new Regex("只要在键盘上按 F8 ，当前的游戏画面就会自动放到[\\s\\S]*$"), "在手机上，用系统自带的截屏方式（例如同时按电源键和音量减键）就可以了，图片会放进手机相册。"),
            (new Regex("使用键盘上的“Tab”键也能切换领队人物"), "点右下角的“换人”也能切换领队人物"),
            (new Regex("按下鼠标左键或“SPACE”键"), "点一下画面"),
        };
        public static string Of(string text)
        {
            if (text == null || !Fingers.Phone) return text; foreach (var (was, now) in Said) text = was.Replace(text, now); return text;
        }
    }
}
