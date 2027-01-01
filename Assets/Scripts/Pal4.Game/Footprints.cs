// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Whoever walks leaves prints where the ground takes them: deep ones in snow and sand, dark ones in earth, trodden grass. Wet or dirty soles leave a few more on stone and wood.
// What the ground is made of is told by its picture (Resources/Footprints.txt).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    public enum Tread { Hard, Grass, Soil, Sand, Gravel, Snow }

    /// The pictures of the ground that feet sink into, for every place. Whatever is not named is hard.
    static class TreadList
    {
        /// Set beside the kind of a picture that shows stone as well: it counts only where the floor does not sound like stone.
        public const Tread Maybe = (Tread)16; static Dictionary<string, Dictionary<string, Tread>> _all;
        public static IEnumerable<string> Places { get { Of(""); return _all.Keys; } }
        public static Dictionary<string, Tread> Of(string place)
        {
            if (_all == null)
            {
                _all = new Dictionary<string, Dictionary<string, Tread>>(StringComparer.OrdinalIgnoreCase); TextAsset t = Resources.Load<TextAsset>("Footprints"); if (t != null) foreach (string line in t.text.Split('\n'))
                {
                    string s = line.TrimEnd('\r'); if (s.Length == 0 || s[0] == '#') continue; string[] p = s.Split('\t'); string what = p.Length == 3 ? p[1].TrimEnd((char)63) : ""; Tread kind = what == "turf" ? Tread.Grass : what == "soil" ? Tread.Soil : what == "sand" ? Tread.Sand : what == "gravel" ? Tread.Gravel : what == "snow" ? Tread.Snow : Tread.Hard; if (kind == Tread.Hard && what != "hard") { Debug.LogWarning("[prints] cannot read: " + s); continue; } if (p[1] != what) kind |= Maybe;
                    if (!_all.TryGetValue(p[0], out var d)) _all[p[0]] = d = new Dictionary<string, Tread>(StringComparer.OrdinalIgnoreCase); foreach (string n in p[2].Split('|')) d[n] = kind;
                }
            }
            return _all.TryGetValue(place, out var r) ? r : null;
        }
    }

    /// The ground as it is drawn, sorted so that what lies under a foot is found at once.
    sealed class TreadGround
    {
        const float Cell = 48, Step = 100; sealed class Sheet { public string Name; public Tread Kind; /* rugs, planks and glass: somebody can stand on them, but they keep no prints */ public bool Only; public Vector3[] V; public int[] T; }
        readonly List<Sheet> _sheets = new List<Sheet>(); readonly List<(int sheet, int at)> _all = new List<(int, int)>(); readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>(Mixed.One); readonly Collision _water = new Collision(200); public int Count => _all.Count;
        public string Name(int id) => _sheets[_all[id].sheet].Name; Collision _floor; public Tread Kind(int id, Vector3 at) { Tread k = _sheets[_all[id].sheet].Kind; if ((k & TreadList.Maybe) == 0) return k; uint tone = _floor.Tone(at, 6, 6) & 0xffffff; return tone == 0x969696 || tone == 0x959595 ? Tread.Hard : k & ~TreadList.Maybe; }

        /// Copies the meshes, a little in every frame.
        public IEnumerator Read(SceneView s, Dictionary<string, Tread> kinds)
        {
            float slice = Time.realtimeSinceStartup; foreach (string layer in new[] { "world", "clip", "clipNA", "trans" })
            {
                Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null || r.GetComponent<WaterFace>() != null || r.GetComponent<CrownFace>() != null) continue; Material m = r.sharedMaterial; Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || mesh == null || !mesh.isReadable || !m.HasProperty("_ZWrite")) continue; bool only = !Render.Solid(m);
                    Tread kind = Tread.Hard; bool known = kinds != null && kinds.TryGetValue(r.name, out kind); only |= layer == "trans" || layer != "world" && !known; _sheets.Add(new Sheet { Name = r.name, Kind = kind, Only = only, V = mesh.vertices, T = mesh.triangles }); if (Time.realtimeSinceStartup - slice > 0.003f) { yield return null; slice = Time.realtimeSinceStartup; }
                }
            }
            foreach (WaterFace w in s.Waters) { if (w == null) continue; Mesh m = w.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 to = w.transform.localToWorldMatrix; for (int i = 0; i + 2 < t.Length; i += 3) _water.Add(to.MultiplyPoint3x4(v[t[i]]), to.MultiplyPoint3x4(v[t[i + 1]]), to.MultiplyPoint3x4(v[t[i + 2]])); }
        }
        /// Sorts what has been read, on another thread. Only what lies where somebody can walk is kept.
        public void Sort(Collision floor)
        {
            _floor = floor; var walk = new HashSet<long>(Mixed.One); bool all = false; int F(float v, float cell) => Mathf.FloorToInt(v / cell);
            foreach (var (a, b, c) in floor.Pieces()) { Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)); if ((hi.x - lo.x) * (hi.z - lo.z) > 4e8f) { all = true; break; } for (int x = F(lo.x, Step) - 1; x <= F(hi.x, Step) + 1; x++) for (int z = F(lo.z, Step) - 1; z <= F(hi.z, Step) + 1; z++) walk.Add(Mixed.Of(x, z)); }
            for (int k = 0; k < _sheets.Count; k++)
            {
                Sheet s = _sheets[k]; int had = _all.Count; for (int i = 0; i + 2 < s.T.Length; i += 3)
                {
                    Vector3 a = s.V[s.T[i]], b = s.V[s.T[i + 1]], c = s.V[s.T[i + 2]], n = Vector3.Cross(b - a, c - a); if (n.y < 0.5f * n.magnitude || n.y < 0.01f) continue; Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)); int x0 = F(lo.x, Cell), x1 = F(hi.x, Cell), z0 = F(lo.z, Cell), z1 = F(hi.z, Cell); if ((long)(x1 - x0) * (z1 - z0) > 1000000) continue; int id = -1;
                    for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!all && !walk.Contains(Mixed.Of(F((x + 0.5f) * Cell, Step), F((z + 0.5f) * Cell, Step)))) continue; if (id < 0) { id = _all.Count; _all.Add((k, i)); } long g = Mixed.Of(x, z); if (!_grid.TryGetValue(g, out List<int> l)) _grid[g] = l = new List<int>(); l.Add(id); }
                }
                if (_all.Count == had) { s.V = null; s.T = null; }
            }
        }
        bool Height(int id, float x, float z, out float y, out Vector3 up)
        {
            Sheet s = _sheets[_all[id].sheet]; int i = _all[id].at; Vector3 a = s.V[s.T[i]], b = s.V[s.T[i + 1]] - a, c = s.V[s.T[i + 2]] - a; float d = b.x * c.z - c.x * b.z; y = 0; up = Vector3.up; if (Mathf.Abs(d) < 1e-4f) return false; float px = x - a.x, pz = z - a.z, u = (px * c.z - c.x * pz) / d, v = (b.x * pz - px * b.z) / d; if (u < -0.002f || v < -0.002f || u + v > 1.002f) return false; y = a.y + b.y * u + c.y * v; up = Vector3.Cross(b, c).normalized; return true;
        }
        /// The highest ground near a height; below 0 when there is none.
        public int Under(Vector3 p, float above, float below, out Vector3 at, out Vector3 up)
        {
            int best = -1; float top = float.MinValue; at = p; up = Vector3.up; if (!_grid.TryGetValue(Mixed.Of(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out List<int> l)) return best;
            foreach (int id in l) if (!_sheets[_all[id].sheet].Only && Height(id, p.x, p.z, out float y, out Vector3 n) && y <= p.y + above && y >= p.y - below && y > top) { top = y; best = id; up = n; } if (best >= 0) at.y = top; return best;
        }
        /// The highest thing that is drawn there and can be stood on, water too. What lies higher than he stands has to be the ground itself.
        public bool Top(Vector3 p, float above, float below, out float y)
        {
            y = float.MinValue; if (_grid.TryGetValue(Mixed.Of(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out List<int> l)) foreach (int id in l) if (Height(id, p.x, p.z, out float h, out _) && h <= p.y + (_sheets[_all[id].sheet].Only ? 0.3f : above) && h >= p.y - below && h > y) y = h; if (_water.Count > 0 && _water.Floor(p, 0.3f, below, out float w) && w > y) y = w; return y > float.MinValue;
        }
        /// How deep somebody stands in the water, 0 on dry ground.
        public float Deep(Vector3 p) { if (_water.Count == 0) return 0; float d = _water.Ray(p, Vector3.up, 60); return d < 60 ? d : 0; }

        readonly HashSet<int> _seen = new HashSet<int>(); readonly List<int> _near = new List<int>(); Vector3[] _a = new Vector3[16], _b = new Vector3[16]; int _n;
        /// Cuts off what lies beyond a line: axis 0 across, 1 along.
        void Trim(int axis, float sign, float most) { int m = 0; for (int i = 0; i < _n; i++) { Vector3 p = _a[i], q = _a[(i + 1) % _n]; float d = most - sign * p[axis], e = most - sign * q[axis]; if (d >= 0) _b[m++] = p; if (d >= 0 != e >= 0) _b[m++] = Vector3.Lerp(p, q, d / (d - e)); } (_a, _b) = (_b, _a); _n = m; }
        /// The pieces of the ground in a box that is turned like a foot, twice as long as it is wide: the corners, and where in the box they are.
        public void Cut(Vector3 at, Vector3 up, Vector2 way, float half, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            _seen.Clear(); _near.Clear(); float r = half * 1.12f; for (int x = Mathf.FloorToInt((at.x - r) / Cell); x <= Mathf.FloorToInt((at.x + r) / Cell); x++) for (int z = Mathf.FloorToInt((at.z - r) / Cell); z <= Mathf.FloorToInt((at.z + r) / Cell); z++) if (_grid.TryGetValue(Mixed.Of(x, z), out List<int> l)) foreach (int id in l) if (_seen.Add(id)) _near.Add(id);
            foreach (int id in _near)
            {
                Sheet s = _sheets[_all[id].sheet]; int i = _all[id].at; _n = 3; for (int k = 0; k < 3; k++) { Vector3 q = s.V[s.T[i + k]] - at; _a[k] = new Vector3((q.x * way.y - q.z * way.x) / half, (q.x * way.x + q.z * way.y) / half, q.y); }
                Trim(0, 1, 0.5f); if (_n > 2) Trim(0, -1, 0.5f); if (_n > 2) Trim(1, 1, 1); if (_n > 2) Trim(1, -1, 1); if (_n < 3) continue; Vector3 mid = Vector3.zero; for (int k = 0; k < _n; k++) mid += _a[k]; mid /= _n; Vector3 W(Vector3 p) => at + new Vector3((p.x * way.y + p.y * way.x) * half, p.z, (p.y * way.y - p.x * way.x) * half); Vector3 c = W(mid), e = c - at;
                /* another step of the stairs, or what lies below a bridge */ if (Mathf.Abs(e.y + (up.x * e.x + up.z * e.z) / Mathf.Max(0.3f, up.y)) > 3) continue;
                /* of two sheets on top of each other only the upper one is seen */ bool under = false; foreach (int o in _near) if (o != id && Height(o, c.x, c.z, out float y, out _) && (y > c.y + 0.02f && y < c.y + 3 || Mathf.Abs(y - c.y) <= 0.02f && o < id && _all[o].sheet != _all[id].sheet)) { under = true; break; } if (under) continue;
                int first = v.Count; Vector3 lift = up * 0.12f; for (int k = 0; k < _n; k++) { v.Add(W(_a[k]) + lift); uv.Add(new Vector2(_a[k].x, _a[k].y)); } for (int k = 2; k < _n; k++) { t.Add(first); t.Add(first + k - 1); t.Add(first + k); }
            }
        }
    }

    /// The prints of one place.
    [DefaultExecutionOrder(-50)] public sealed class ScenePrints : MonoBehaviour
    {
        /// What a foot leaves: how dark it is, how deep, how ragged its edge, how strong, how long it lasts, how large it gets, how high the ground rises around it, and how lumpy.
        struct Mark { public Color Tint; public float Deep, Rough, Strong, Life, Size, Rim, Lump; public Mark(float r, float g, float b, float deep, float rough, float strong, float life, float size = 1, float rim = 0, float lump = 0) { Rim = rim; Lump = lump; Tint = new Color(r, g, b); Deep = deep; Rough = rough; Strong = strong; Life = life; Size = size; } }
        static readonly Mark[] Soft = { default, new Mark(0.52f, 0.47f, 0.34f, 0.5f, 0.45f, 1, 20, 1.1f, 0.5f, 0.35f), new Mark(0.64f, 0.58f, 0.52f, 0.9f, 0.35f, 1, 45, 1, 1, 0.55f), new Mark(0.80f, 0.73f, 0.64f, 0.95f, 0.25f, 1, 60, 1.05f, 1.05f, 0.25f), new Mark(0.64f, 0.63f, 0.62f, 0.75f, 0.45f, 1, 25, 1.05f, 0.7f, 0.8f), new Mark(0.80f, 0.86f, 0.94f, 1, 0.2f, 1, 110, 1.08f, 1.2f, 0.25f) };
        static readonly Mark Wet = new Mark(0.50f, 0.53f, 0.60f, 0, 0.3f, 0.9f, 10); /* what comes off the soles on hard ground: earth, sand, snow */ static readonly Mark[] Off = { default, default, new Mark(0.62f, 0.56f, 0.48f, 0, 0.8f, 0.8f, 18), new Mark(1.42f, 1.32f, 1.12f, 0, 0.8f, 0.75f, 18), default, new Mark(1.35f, 1.40f, 1.48f, 0, 0.8f, 0.7f, 14) };
        sealed class Print { public Vector3 At; public Actor Who; public bool Left; public float Born, Life, Strong, Rough; public Color32 Tint; public Vector2 Way; public Vector3 Up; public Vector4 Form; public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<int> T = new List<int>(); }
        /// What clings to the soles of somebody.
        sealed class Soles { public float Wet, Dirt; public Tread From; }
        /* the piece of ground around the sole that takes part, as in the shader */ const float Room = 1.5f; const float Sight = 900; static int Most => Visuals.Thrifty ? 96 : 320; static Material _paint; static readonly int ClockId = Shader.PropertyToID("_Clock");
        SceneView _scene; TreadGround _ground; bool _ready, _dirty; string _key; int _turn; float _clock, _look; Mesh _mesh; GameObject _body; readonly List<Print> _all = new List<Print>(); readonly Dictionary<Actor, Soles> _soles = new Dictionary<Actor, Soles>();
        readonly List<Vector3> _v = new List<Vector3>(); readonly List<Color32> _c = new List<Color32>(); readonly List<Vector4> _at = new List<Vector4>(), _own = new List<Vector4>(), _form = new List<Vector4>(); readonly List<Vector3> _up = new List<Vector3>(); readonly List<int> _t = new List<int>();
        /// For the tests.
        public bool Ready => _ready; public int Count => _all.Count; public int Made { get; private set; } public string Last { get; private set; } = ""; public float Took { get; private set; } internal float Laid { get; private set; } internal float Half { get; private set; } internal Vector3 Spot { get; private set; } internal float Whole { get; private set; } internal TreadGround Ground => _ground;

        public void Begin(SceneView s) { _scene = s; Again(); }
        /// Reads the ground once somebody wants prints, and anew when it has got another shape.
        public void Again()
        {
            if (_scene == null || _scene.Fight) return; if (!Visuals.Prints) Clear(); /* whether or not somebody leaves prints, everybody stands on the ground */ if (_key == _scene.Shape || !isActiveAndEnabled) return; _key = _scene.Shape; Clear(); StartCoroutine(Read(++_turn));
        }
        void Clear() { _all.Clear(); _soles.Clear(); _dirty = false; if (_body != null) _body.SetActive(false); }
        IEnumerator Read(int turn)
        {
            _ready = false; while (!_scene.Done) yield return null; float from = Time.realtimeSinceStartup; var g = new TreadGround(); yield return g.Read(_scene, TreadList.Of(_scene.Place)); Pal4.Game.Collision floor = _scene.Floor; Task job = Task.Run(() => g.Sort(floor)); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogException(job.Exception.GetBaseException()); yield break; }
            if (turn != _turn) yield break; _ground = g; _ready = true; Took = Time.realtimeSinceStartup - from; Debug.Log($"[prints] {_scene.Place}: {g.Count} pieces of ground, {Took * 1000:0} ms");
        }
        /* changing the settings while a battle hides the place */ void OnEnable() { if (_scene != null) { if (!_ready) _key = null; Again(); } }

        /// A foot of somebody comes down.
        public void Step(Actor a, bool left)
        {
            if (!_ready || !Visuals.Prints || a == null || a.Model == null || !a.Visible || a.Alpha < 0.5f || a.Height < 30) return; Main g = Main.Instance; if (g == null || g.Loading || g.Battle != null || (a.transform.position - g.Rig.transform.position).sqrMagnitude > Sight * Sight) return;
            if (!a.Sole(left, out Vector3 at, out Vector2 way, out float half)) return; if (!_soles.TryGetValue(a, out Soles s)) _soles[a] = s = new Soles(); if (_ground.Deep(at + Vector3.up) > 0) { s.Wet = 1; s.Dirt = 0; Last = "water"; return; }
            /* in the air, on a lift or on a float nothing of the ground is under the foot */ int id = _ground.Under(at + Vector3.up * 2, 6, 14, out Vector3 on, out Vector3 up); if (id < 0 || Mathf.Abs(on.y - at.y) > 9) return; Tread kind = _ground.Kind(id, on); Mark m; float strong = 1;
            if (kind != Tread.Hard) { m = Soft[(int)kind]; s.From = kind; s.Dirt = kind == Tread.Snow || kind == Tread.Soil || kind == Tread.Sand ? 1 : 0; s.Wet = Mathf.Max(0, s.Wet - 0.2f); }
            else if (s.Wet > 0.05f) { m = Wet; strong = s.Wet; s.Wet -= 0.09f; } else if (s.Dirt > 0.05f) { m = Off[(int)s.From]; strong = s.Dirt; s.Dirt -= 0.14f; } else { Last = "none"; return; }
            Last = kind != Tread.Hard ? kind.ToString() : m.Life == Wet.Life ? "wet" : "dirt"; m.Strong *= strong; Press(a, left, on, up, way, half * m.Size, m);
        }
        void Press(Actor who, bool left, Vector3 at, Vector3 up, Vector2 way, float half, in Mark m)
        {
            /* whoever turns or waits on the spot treads into the same print again */ for (int i = _all.Count - 1; i >= 0 && i >= _all.Count - 12; i--) { Print o = _all[i]; if (o.Who == who && o.Left == left && (o.At - at).sqrMagnitude < 9 && Vector2.Dot(o.Way, way) > 0.8f) { o.Born = _clock; o.Strong = Mathf.Max(o.Strong, m.Strong); Spot = o.At; _dirty = true; return; } }
            var p = new Print { At = at, Who = who, Left = left, Way = way, Born = _clock, Life = m.Life, Strong = m.Strong, Rough = m.Rough, Tint = new Color(m.Tint.r / 2, m.Tint.g / 2, m.Tint.b / 2, m.Deep), Up = up, Form = new Vector4(half, m.Rim, m.Lump, Mathf.Repeat(_clock * 7.3f + (left ? 40 : 0), 200)) }; _ground.Cut(at, up, way, half * Room, p.V, p.Uv, p.T); if (p.V.Count == 0) return; Half = half; Spot = at; Whole = 0; for (int i = 0; i + 2 < p.T.Count; i += 3) { Vector2 q = p.Uv[p.T[i]], r = p.Uv[p.T[i + 1]] - q, u = p.Uv[p.T[i + 2]] - q; Whole += Mathf.Abs(r.x * u.y - r.y * u.x) / 4; } if (left) for (int i = 0; i < p.Uv.Count; i++) p.Uv[i] = new Vector2(-p.Uv[i].x, p.Uv[i].y); if (_all.Count >= Most) _all.RemoveAt(0); _all.Add(p); Made++; _dirty = true;
        }
        /// Rain, snow and sand cover them sooner.
        static float Haste() { Hud h = Main.Instance?.Hud; int sky = h == null ? -1 : h.SkySeen; return sky == 0 ? 1.6f : sky == 1 ? 2.5f : sky == 2 ? 1.6f : sky == 6 || sky == 7 ? 4 : 1; }
        void LateUpdate()
        {
            if (_scene == null || !_scene.Done) return; if (Visuals.Prints && _key != _scene.Shape) Again(); if (_all.Count == 0) { if (_body != null && _body.activeSelf) _body.SetActive(false); return; } _clock += Time.deltaTime * Haste(); if (_clock > _look) { _look = _clock + 1; if (_all.RemoveAll(p => _clock - p.Born > p.Life) > 0) _dirty = true; } if (_dirty) Lay(); if (_paint != null) _paint.SetFloat(ClockId, _clock);
        }
        /// Puts all of them into one mesh. That happens only when one has come or gone.
        void Lay()
        {
            _dirty = false; float from = Time.realtimeSinceStartup; if (_body == null)
            {
                if (_paint == null) { Shader sh = Resources.Load<Shader>("Shaders/Pal4Footprints"); if (sh == null || !sh.isSupported) { Debug.LogWarning("[prints] no shader"); return; } _paint = new Material(sh) { name = "Pal4Footprints" }; } _paint.SetVector("_Steps", Visuals.Thrifty ? new Vector4(7, 2) : new Vector4(26, 6));
                _body = new GameObject("prints"); _body.transform.SetParent(transform, false); _mesh = new Mesh { name = "prints" }; _mesh.MarkDynamic(); _body.AddComponent<MeshFilter>().sharedMesh = _mesh; var r = _body.AddComponent<MeshRenderer>(); r.sharedMaterial = _paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            _v.Clear(); _c.Clear(); _at.Clear(); _own.Clear(); _form.Clear(); _up.Clear(); _t.Clear(); foreach (Print p in _all) { int first = _v.Count; var own = new Vector4(p.Born, p.Life, p.Strong, p.Rough); /* a left foot is a right one in the mirror */ float side = p.Left ? -1 : 1; for (int i = 0; i < p.V.Count; i++) { _v.Add(p.V[i]); _up.Add(p.Up); _form.Add(p.Form); _c.Add(p.Tint); _at.Add(new Vector4(p.Uv[i].x, p.Uv[i].y, p.Way.x, p.Way.y)); _own.Add(new Vector4(own.x, own.y, own.z * side, own.w)); } foreach (int i in p.T) _t.Add(first + i); }
            _mesh.Clear(); _mesh.SetVertices(_v); _mesh.SetColors(_c); _mesh.SetUVs(0, _at); _mesh.SetUVs(1, _own); _mesh.SetUVs(2, _form); _mesh.SetNormals(_up); _mesh.SetTriangles(_t, 0); _mesh.RecalculateBounds(); _body.SetActive(_all.Count > 0); Laid = Time.realtimeSinceStartup - from;
        }
        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
