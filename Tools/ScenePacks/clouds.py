#!/usr/bin/env python3
# Writes the pack base-clouds: python3 Tools/ScenePacks/clouds.py (from the folder of the project)
import json, os
OUT = "Assets/StreamingAssets/packs/base-clouds"
def day(cover, **k): return dict(cover=cover, **k)
def mist(m, to, color=None, most=0.45, thick=3, **k):
    d = dict(mist=round(1 - (1 - m) ** thick, 3), mistto=to, mistmost=round(min(0.8, most * 1.35), 2), **k)
    if color: d["mistcolor"] = color
    return d
P = {}
def put(name, maps, *parts):
    d = {}
    for p in parts: d.update(p)
    P[name] = (d, maps)
# --- maps with a sky
put("m02-1", ["M02/1"], day(.55, low=2, full=9), mist(.10, 160, most=.35))
put("m02-3", ["M02/3"], day(.5))
put("m03-1", ["M03/1"], day(.5), mist(.22, 150, "#CFE0D2", .4))
put("m03-1y", ["M03/1Y"], day(.42), mist(.25, 150, "#1E3A52", .5))
put("m03-3", ["M03/3"], day(.55), mist(.10, 160, most=.3))
put("m04-1", ["M04/1"], day(.42))
put("m05-1", ["M05/1"], day(.55), mist(.14, 170, "#D5E4C8", .35))
put("m07-9", ["M07/9"], day(.5))
put("m09-1", ["M09/1"], day(.45, ground=.5))
put("m09-2", ["M09/2"], day(.5))
put("m09-3", ["M09/3"], day(.6), mist(.16, 200, "#E6EEF4", .4))
put("m11-1", ["M11/1"], day(.35), mist(.12, 160, "#E6D3A2", .35))
put("m12-1", ["M12/1"], day(.5), mist(.14, 150, "#F2CFD6", .35))
put("m13-1", ["M13/1"], mist(.16, 160, "#D2E2C2", .35))
put("m16-1", ["M16/1"], mist(.25, 180, "#2C3A4C", .5))
put("m17-1", ["M17/1"], day(.6), mist(.18, 220, "#DCEBEA", .4))
put("m18-1", ["M18/1", "Q14/Q14W"], day(.4))
put("m19-1", ["M19/1"], day(.6), mist(.14, 220, "#E2ECF4", .4))
put("m19-2", ["M19/2"], day(.6), mist(.14, 220, most=.4))
put("m20-1", ["M20/1", "M20/1Y"], day(.5))
put("q01", ["Q01/Q01"], day(.5), mist(.08, 140, most=.3))
put("q01y", ["Q01/Q01Y"], day(.4), mist(.12, 140, most=.4))
put("q02", ["Q02/Q02"], day(.45))
put("q03", ["Q03/Q03S", "Q03/Q03X"], day(.5))
put("q04", ["Q04/Q04C", "Q04/Q04CY", "Q04/Q04H", "Q04/Q04HY"], day(.5))
put("q05", ["Q05/Q05", "Q05/Q05P"], day(.4))
put("q06j", ["Q06/Q06J", "Q06/Q06JH", "Q06/Q06S", "Q06/Q06SY"], day(.6), mist(.10, 200, most=.35))
put("q06q", ["Q06/Q06Q", "Q06/Q06QY"], day(.6), mist(.08, 260, most=.35))
put("q07", ["Q07/Q07"], day(.4))
put("q08", ["Q08/Q08"], day(.5), mist(.14, 120, most=.35))
put("q09", ["Q09/Q09", "Q09/Q09Y"], day(.55))
put("q11w", ["Q11/Q11W"], day(.6), mist(.2, 150, most=.45))
put("q13", ["Q13/Q13"], day(.65), mist(.3, 170, most=.5))
# --- grounds of battles: with a sky of their own ...
low = dict(low=1, full=5, height=1.2)
put("battle-m02a", ["CombatWorld/M02A"], day(.55, sky=["yun"], **dict(low, low=5, full=12)), mist(.12, 90, most=.3, thick=6))
put("battle-m12", ["CombatWorld/M12"], day(.5, sky=["tiankong"], **low), mist(.2, 110, "#F3D2D8", .35, 6))
put("battle-m17a", ["CombatWorld/M17A"], day(.6, sky=["yun", "yun2", "yun3"], **dict(low, low=17, full=32, calm=0)), mist(.22, 110, "#E4EEF0", .4, 6))
put("battle-m19a", ["CombatWorld/M19A"], day(.6, sky=["yun", "yun1", "yun2"], **low), mist(.2, 110, most=.4, thick=6))
put("battle-m19b", ["CombatWorld/M19B", "CombatWorld/M19C"], day(.6, **low), mist(.2, 100, most=.4, thick=6))
# --- ... with a sky that is painted on a ring of boards around them: the picture stays, the clouds come above its trees and hills ...
RING = ["tk", "yj_01", "yj_03", "yj_05", "yj_07", "yj_09"]
def ring(cover, lit, shade, low=19, full=33, sky=RING, **k): return dict(cover=cover, sky=sky, calm=0, low=low, full=full, lit=lit, shade=shade, height=1.2, **k)
SKY = {
    "M02C": ring(.55, "#FFFFFF", "#8FA6C8"), "M03A": ring(.6, "#D8E2CC", "#6E8A80", sky=["bg_1"]), "M03B": ring(.5, "#3A4270", "#161C48", sky=["bg_1"]), "M03C": ring(.55, "#C8D2EC", "#6478A8", 4, 14, ["bg"]), "M04": ring(.5, "#2C2C54", "#12122E", sky=["bg1"]),
    "M05": ring(.55, "#C2DCE2", "#5E8A9C"), "M07D": ring(.55, "#F2F8FF", "#86A2C4"), "M09A": ring(.45, "#FFFFFF", "#7FA2C8", sky=["bg"]), "M09B": ring(.5, "#FFF6DC", "#7C94A4", 22, 34, ["bg", "bg2"]), "M09C": ring(.6, "#F4F8FF", "#94ABC8", 16, 30, ["bg_1", "bg_2"]),
    "M11": ring(.4, "#FFEFC4", "#B08C50", 14, 28), "M13A": ring(.5, "#F4F6FF", "#7888B0", sky=["tk", "bg_1", "bg_2"]), "M15A": ring(.5, "#4A5684", "#1C2250", 15, 30), "M18": ring(.45, "#A050C0", "#4A1878", 12, 26), "Q02": ring(.5, "#F6FAFF", "#7E98B0", 24, 38, ["bg", "bg_1"]),
}
SKY["M07D_floor"] = SKY["M07D"]; SKY["M15B"] = SKY["M15C"] = SKY["M15A"]
# --- ... and the others, halls and caves: only mist. All of them have it in the colour of the place
for names, m, to, color, most in [
    ("M01", .3, 100, "#4B463B", .4), ("M02C", .2, 100, "#DCE8CE", .35), ("M03A", .28, 110, "#BFD6C0", .4), ("M03B", .3, 110, "#24385A", .5), ("M03C", .25, 110, "#8C9A78", .4), ("M04", .25, 90, "#262D44", .45), ("M05", .25, 120, "#CFE2C0", .4),
    ("M06", .32, 110, "#472A33", .5), ("M07A M07B", .11, 80, "#5E9090", .3), ("M07C", .28, 100, "#434B3B", .45), ("M07D M07D_floor", .22, 110, "#D2DEBC", .35), ("M08", .1, 70, "#C99C60", .22), ("M09A", .25, 110, "#CDE6D6", .4), ("M09B", .22, 110, "#EBD39A", .35),
    ("M09C", .3, 130, "#E4EDF5", .45), ("M10A", .22, 90, "#2F6C6C", .4), ("M10C", .08, 80, "#E9CD94", .25), ("M11", .25, 120, "#E6D2A0", .4), ("M13A", .22, 110, "#D3E4C0", .35), ("M13B", .3, 110, "#2D6C74", .45), ("M14", .3, 130, "#5E2214", .5),
    ("M15A M15B M15C", .28, 110, "#3B5590", .45), ("M16", .3, 110, "#39464F", .5), ("M17B M17C M17D", .08, 90, "#A9B4B2", .3), ("M18", .25, 100, "#5C4A78", .4), ("M20A M20B", .25, 110, "#8D93A8", .4), ("Q02", .2, 100, "#DAE6D0", .35)]:
    l = names.split(); put("battle-" + l[0].lower(), ["CombatWorld/" + n for n in l], SKY.get(l[0], {}), mist(m, to * 1.35, color, most, 7))
os.makedirs(OUT, exist_ok=True)
for n, (d, maps) in P.items():
    with open(f"{OUT}/{n}.json", "w", encoding="utf-8", newline="\n") as f: f.write(json.dumps(d, ensure_ascii=False, indent=2) + "\n")
for f in os.listdir(OUT):
    if f.endswith(".json") and f != "manifest.json" and f[:-5] not in P: print("no longer used:", f)
e = ",\n".join('    { "target": "scene/clouds", "source": "%s.json", "maps": %s }' % (n, json.dumps(m)) for n, (d, m) in P.items())
with open(f"{OUT}/manifest.json", "w", encoding="utf-8", newline="\n") as f: f.write('{\n  "formatVersion": 1,\n  "id": "base-clouds",\n  "version": "1.0.0",\n  "game": "PAL4",\n  "title": "体积云雾",\n  "description": "室外的天空换成有厚度、会飘动、受光照的立体云，颜色跟着原来的天空；战斗场景和部分地图贴着地面有薄雾流动。",\n  "requires": [],\n  "entries": [\n' + e + "\n  ]\n}\n")
import intro; intro.put()
print(len(P), "files,", sum(len(m) for _, m in P.values()), "places")
