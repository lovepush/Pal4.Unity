#!/usr/bin/env python3
"""Puts the long introductions below into the manifests of the packs of the program. make.py and clouds.py call it at the end."""
import json, os

PACKS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'StreamingAssets', 'packs')
INTRO = {
 'base-wind': """原版的花草树木是静止的。这个插件按每张地图的植物分别设定，让花草、树叶和藤蔓随风摆动，树干、石头和建筑保持不动。
风有大有小，会一阵一阵地吹过；主角走过草丛时草会弯下去，过一会儿再立起来。
“芳草野花”长出的草和花，以及“树下草木”“墙角植被”的植物，都会跟着一起动。停用这个插件后，它们仍然显示，只是不再摆动。
室内、墙上贴着的爬藤和远景里的背景树不动。""",
 'base-wildlife': """给城镇和野外添上会活动的动物：天上有成群的飞鸟，花草边有蝴蝶，池塘和溪流里有游鱼。
每张地图出现哪些动物按环境挑选，夜里的地图只有鱼；山洞、鬼界、水下和琼华派陷落后的地方没有。
它们只是景物，不能互动，也不会引发战斗。""",
 'base-meadow': """原版的草地是画在地面上的一张图。这个插件在草地上长出立体的草丛和七种野花，花按种类成片生长。
颜色和明暗取自脚下的地面，会接收日光影子；只长在人能走到的地方附近，桥下、屋檐下和水里不长。
进入地图后在后台种植，较大的地图要等一秒左右才全部出现。""",
 'base-clouds': """把室外天空里画上去的云换成有厚度的立体云：会缓慢飘动，迎光面亮、背光面暗，颜色跟着原来的天空，白天、晚霞和夜里各不相同。
战斗场景和部分地图贴着地面有薄雾流动；看得见天空的战斗场景也有云，室内战斗场景只有薄雾。
天空图里画着的楼阁和远山保持原样。它是比较耗显卡的插件，觉得卡时可以先停用它。""",
 'base-terrain': """原版的地面和墙面贴图近看比较模糊。这个插件按草地、泥土、沙石、山岩、砖墙、木板等分类叠加细节，近看更清楚。
原来的贴图和颜色不变，远看和原版一样。""",
 'base-surfaceart': """让光线照出草地、泥土、岩石、石板、瓦片和木头表面的高低起伏，湿润和光滑的地方有柔和的反光。
适合和“地表与建筑材质”一起使用。""",
 'base-understory': """在树脚和林间补上蕨草、矮灌木和小蘑菇，让树不再像直接插在平地上。
这些植物不挡路；启用“风动草木”时会随风摆动。""",
 'base-litter': """在树荫下的地面撒上落叶和细枝。落叶的颜色跟着树上的叶子，松树下面落的是松针。""",
 'base-stones': """在野地、山脚和水边散布大小不一的碎石，让空旷的地面有变化。
碎石只是装饰，大块的也不会挡路。""",
 'base-borders': """在墙根、崖脚和崖边长出藤草，盖住墙面和地面之间生硬的接缝。
启用“风动草木”时会随风摆动。""",
 'base-landform': """把棱角分明的山坡、土丘和岩壁变得圆润自然。
只改看得见的外形，能走的地方和碰撞与原版完全一致；门、机关和建筑旁边的山体保持原样。""",
 'base-cliffs': """岩石的边缘不再是一条直线，房屋和台阶的棱角有磨损的窄边。
只改看得见的外形，不影响行走。""",
 'base-trees': """原版的树叶是几张平面图片。这个插件让枝叶弯曲交错，有前后层次和明暗，树干变圆并带有树皮纹理。
树的位置、大小、外形和颜色都和原版一致。""",
}

def put(folder=PACKS):
    for id, text in INTRO.items():
        f = os.path.join(folder, id, 'manifest.json'); lines = [l for l in open(f, encoding='utf-8').read().split('\n') if not l.startswith('  "introduction"')]
        at = next(i for i, l in enumerate(lines) if l.startswith('  "description"')); lines.insert(at + 1, '  "introduction": ' + json.dumps(text, ensure_ascii=False) + ','); s = '\n'.join(lines); json.loads(s)
        with open(f, 'w', encoding='utf-8', newline='\n') as o: o.write(s)

if __name__ == '__main__': put(); print(len(INTRO), 'introductions')
