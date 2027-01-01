#!/usr/bin/env python3
"""Writes the packs that tell the program what the pictures of the maps show.
pictures.txt says it for every outdoor map ([map], then picture and kind); this program turns it into one file per map and pack.
Usage: python3 Tools/ScenePacks/make.py    (in the folder of the project)"""
import collections, json, os
HERE = os.path.dirname(os.path.abspath(__file__)); PACKS = os.path.join(HERE, '..', '..', 'Assets', 'StreamingAssets', 'packs')

def table():
    maps, now = collections.OrderedDict(), None
    for line in open(os.path.join(HERE, 'pictures.txt'), encoding='utf-8'):
        line = line.rstrip('\n')
        if line.startswith('['): now = maps[line[1:-1]] = {}
        elif line: name, kind = line.split('\t'); now[name] = kind
    return maps

def kinds(pictures, of):
    """of: kind in the table -> key in the file"""
    d = collections.OrderedDict()
    for key in dict.fromkeys(of.values()):
        l = sorted((p for p, k in pictures.items() if of.get(k) == key), key=str.lower)
        if l: d[key] = l
    return d

def text(d):
    lines = []
    for k, v in d.items():
        if isinstance(v, list) and v and isinstance(v[0], dict): lines.append(f'  {json.dumps(k)}: [\n' + ',\n'.join('    ' + json.dumps(x, ensure_ascii=False) for x in v) + '\n  ]')
        else: lines.append(f'  {json.dumps(k)}: {json.dumps(v, ensure_ascii=False)}')
    return '{\n' + ',\n'.join(lines) + '\n}\n'

def trees():
    """Which pictures are leaves and whole trees: the pack base-wind knows. map -> names"""
    folder = os.path.join(PACKS, 'base-wind'); d = {}
    for e in json.load(open(os.path.join(folder, 'manifest.json'), encoding='utf-8'))['entries']:
        l = sorted({p['texture'] for p in json.load(open(os.path.join(folder, e['source']), encoding='utf-8'))['plants'] if p['kind'] in ('leaf', 'tree') or p['kind'] == 'vine' and p['texture'].startswith('yangliu')}, key=str.lower)
        for m in e['maps']: d[m] = l
    return d

def scatter(lists, need, density=None, needles=()):
    """Lists that are empty are left out; without the needed ones the map has nothing."""
    d = collections.OrderedDict()
    if density: d['density'] = density
    for k, l in lists.items():
        if l: d[k] = l
    return d if all(any(k in d for k in n.split('|')) for n in need) else None

def forest():
    """The same with the parts of the pictures: twigs, and pictures of one whole tree. Rows of trees on one picture have no single trunk, and what clings to walls has no other side."""
    folder = os.path.join(PACKS, 'base-wind'); d = {}
    for e in json.load(open(os.path.join(folder, 'manifest.json'), encoding='utf-8'))['entries']:
        plants = json.load(open(os.path.join(folder, e['source']), encoding='utf-8'))['plants']; low = lambda p: p['texture'].lower(); rows = ('qunshu', 'pianshu2', 'pianshu3', 'pianshu4', 'treecross')
        twigs = [{'texture': p['texture'], 'area': p.get('area', [0, 0, 1, 1])} for p in plants if (p['kind'] == 'leaf' and low(p) not in ('pengzai', 'xrz_2')) or p['kind'] == 'vine' and low(p).startswith('yangliu')]
        whole = sorted({p['texture'] for p in plants if p['kind'] == 'tree' and low(p) not in rows}, key=str.lower)
        for m in e['maps']:
            w = [n for n in whole if not (n == 'pianshu' and m == 'M09/2')]; o = collections.OrderedDict()
            if twigs: o['twigs'] = twigs
            if w: o['whole'] = w
            d[m] = o or None
    return d

def pack(id, title, about, target, files):
    """files: map -> data. Maps with the same data share a file."""
    folder = os.path.join(PACKS, id); os.makedirs(folder, exist_ok=True); same = collections.OrderedDict()
    for m, d in files.items():
        if d: same.setdefault(text(d), []).append(m)
    entries, names = [], {'manifest.json'}
    for body, maps in same.items():
        w, s = maps[0].lower().split('/'); name = (s if s.startswith(w) else w + '-' + s) + '.json'; names.add(name)
        with open(os.path.join(folder, name), 'w', encoding='utf-8', newline='\n') as f: f.write(body)
        entries.append(f'    {{ "target": "{target}", "source": "{name}", "maps": {json.dumps(maps)} }}')
    with open(os.path.join(folder, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('{\n  "formatVersion": 1,\n' + ''.join(f'  "{k}": {json.dumps(v, ensure_ascii=False)},\n' for k, v in [('id', id), ('version', '1.0.0'), ('game', 'PAL4'), ('title', title), ('description', about), ('requires', [])]) + '  "entries": [\n' + ',\n'.join(entries) + '\n  ]\n}\n')
    for n in os.listdir(folder):
        if n.endswith('.json') and n not in names: os.remove(os.path.join(folder, n))
    print(id, len(entries), 'files for', sum(len(m) for m in same.values()), 'maps')

def prints(maps):
    """What takes the prints of feet, for the program itself: first what pictures.txt says, then the lines of treads.txt, which count more."""
    first = '# The pictures of the ground that feet sink into: place, kind, pictures. Written by Tools/ScenePacks/make.py from pictures.txt and treads.txt; the last line that names a picture counts.\n'; soft = {k: k for k in ('turf', 'soil', 'sand', 'gravel', 'snow')}
    lines = [f'{m}\t{k}\t' + '|'.join(l) + '\n' for m, p in maps.items() for k, l in kinds(p, soft).items()]; more = [l for l in open(os.path.join(HERE, 'treads.txt'), encoding='utf-8') if l.strip() and not l.startswith('#')]
    with open(os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Footprints.txt'), 'w', encoding='utf-8', newline='\n') as f: f.write(first + ''.join(lines + more))
    print('Footprints.txt', len(lines), 'and', len(more), 'lines')

# walls of earth and roots: no layers of stone in them
EARTHEN = {'M12/1'}

if __name__ == '__main__':
    maps = table()
    pack('base-terrain', '地表与建筑材质', '让草地、泥土、沙石、山岩和砖墙木板近看也有细节，贴图本身不变。', 'scene/textures', {m: kinds(p, dict(turf='turf', soil='soil', sand='sand', gravel='gravel', snow='snow', rock='cliff', paving='stone', masonry='brick', roof='roof', wood='wood', build='building')) for m, p in maps.items()})
    pack('base-surfaceart', '材质光影', '让光照出草地、泥土、岩石、石板、瓦片和木头表面的起伏，湿润和光滑的地方有柔和的反光。', 'scene/surfaceart', {m: kinds(p, dict(turf='turf', soil='soil', gravel='soil', sand='sand', rock='boulder' if m in EARTHEN else 'cliff', paving='stone', masonry='brick', roof='roof', wood='wood')) for m, p in maps.items()})
    leaves = trees(); of = lambda p, *k: sorted((n for n, x in p.items() if x in k), key=str.lower); town = lambda m: m.startswith('Q')
    pine = lambda l: [n for n in l if 'song' in n.lower()]
    pack('base-understory', '树下草木', '在树脚和林间补上蕨草、矮灌木和小蘑菇。', 'scene/understory', {m: scatter(dict(ground=of(p, 'turf', 'soil'), trees=leaves.get(m)), ['ground', 'trees']) for m, p in maps.items()})
    pack('base-litter', '林间落叶', '在树荫下的地面撒上落叶和细枝，颜色随树上的叶子。', 'scene/litter', {m: scatter(dict(ground=of(p, 'turf', 'soil', 'gravel', 'sand', 'paving'), trees=[n for n in leaves.get(m, []) if n not in pine(leaves.get(m, []))], needles=pine(leaves.get(m, []))), ['ground', 'trees|needles']) for m, p in maps.items()})
    pack('base-stones', '山野碎石', '在野地、山脚和水边散布碎石，大块的不会挡路。', 'scene/stones', {m: scatter(dict(moss=of(p, 'turf'), earth=of(p, 'soil'), shore=of(p, 'sand'), slate=of(p, 'gravel'), cliffs=of(p, 'rock')), ['moss|earth|shore|slate'], 0.45 if town(m) else None) for m, p in maps.items()})
    pack('base-borders', '墙角植被', '在墙根、崖脚和崖边长出藤草，盖住生硬的接缝。', 'scene/borders', {m: scatter(dict(ground=of(p, 'turf', 'soil'), walls=of(p, 'build', 'masonry'), cliffs=of(p, 'rock')), ['ground', 'walls|cliffs']) for m, p in maps.items()})
    pack('base-landform', '山川重塑', '把棱角分明的山坡、土丘和岩壁变得圆润自然；能走的地方保持原样。', 'scene/landform', {m: scatter(dict(rock=of(p, 'rock'), slope=of(p, 'turf', 'soil', 'sand', 'snow')), ['rock|slope']) for m, p in maps.items()})
    pack('base-cliffs', '山崖与建筑轮廓', '岩石的边缘不再是一条直线，房屋和台阶的棱角有磨损的窄边。', 'scene/geometry', {m: scatter(dict(rock=of(p, 'rock'), building=of(p, 'build', 'masonry', 'paving', 'wood')), ['rock|building']) for m, p in maps.items()})
    pack('base-trees', '树木重制', '枝叶弯曲交错、有前后层次和明暗，树干变圆并带有树皮纹理；树形和颜色不变。', 'scene/trees', forest())
    prints(maps)
    import intro; intro.put()
