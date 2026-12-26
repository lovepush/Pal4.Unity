// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Birds, butterflies and fish. Which ones live in a place, and their ways, is told by packs (scene/wildlife); the original has none.
// The models (Resources/Wildlife.bytes) and the way the animals move - fish that cruise and pause, butterflies that visit flowers, birds that beat and glide and rest out of sight - come from
// Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2026 Jiaqi (0x7c13) Liu, GPL-3.0). Sizes, speeds, light and the free camera are those of this game: a person is 70 units high.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    /// The shapes of all kinds, and how large and how fast each is here.
    static class AnimalShapes
    {
        /// Size: the length of a fish, the span of a bird or a butterfly, in units of the game; small ones are a little larger than life, or nobody would see them. Speed: units a second. Beat: of the wings or the tail, radians a second.
        public static readonly (float size, float speed, float beat)[] Of =
        {
            (20, 230, 25), (6.5f, 38, 32), (5.5f, 36, 32), (24, 11, 6.6f), (21, 10, 6.6f), (27, 130, 30), (46, 150, 15), (84, 140, 10), (62, 110, 12), (14, 9, 7.8f), (9, 12, 10.4f), (34, 13, 5.1f),
            (5.5f, 40, 35), (8, 48, 24), (5, 34, 28), (15, 150, 34), (27, 170, 22), (56, 120, 12), (5, 42, 37), (7, 44, 27), (8, 46, 23), (8, 9, 11.8f), (30, 12, 5.6f), (22, 11, 8.8f)
        };
        static readonly Mesh[] Shapes = new Mesh[24]; static readonly float[] Spans = new float[24]; static Mesh _ring;
        /// The mesh of a kind, and how large one unit of it is when the animal has its usual size.
        public static Mesh Shape(AnimalKind k, out float unit) { if (Shapes[(int)k] == null) Read(); unit = Of[(int)k].size / Mathf.Max(0.01f, Spans[(int)k]); return Shapes[(int)k]; }
        /// A square whose corners are 1 away from the middle: a ring is drawn on it.
        public static Mesh Ring { get { if (_ring == null) { _ring = new Mesh { name = "ring", vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) }, colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; _ring.UploadMeshData(true); } return _ring; } }
        /// VLF2: for every kind the number of corners and indices; corners with place, colour (alpha: a wing) and, for birds, the way they face; then the indices.
        static void Read()
        {
            TextAsset t = Resources.Load<TextAsset>("Wildlife"); if (t == null) throw new InvalidDataException("the models of the animals are missing"); using (var r = new BinaryReader(new MemoryStream(t.bytes, false)))
            {
                if (r.ReadUInt32() != 0x32464C56) throw new InvalidDataException("the models of the animals cannot be read");
                for (int k = 0; k < Shapes.Length; k++)
                {
                    var kind = (AnimalKind)k; bool fish = AnimalGroup.Swims(kind), bird = !fish && !AnimalGroup.Flutters(kind), small = bird || kind >= AnimalKind.White; int n = r.ReadUInt16(), count = r.ReadUInt16(); var v = new Vector3[n]; var c = new Color32[n]; var f = new Vector3[n]; var i = new int[count];
                    for (int a = 0; a < n; a++) { v[a] = small ? new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 8192f : new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); c[a] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); c[a].a = (byte)(c[a].a == 0 || fish ? 0 : 255); f[a] = bird ? new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f : Vector3.up; }
                    for (int a = 0; a < count; a++) i[a] = r.ReadUInt16(); var m = new Mesh { name = kind.ToString().ToLowerInvariant(), vertices = v, colors32 = c, normals = f, triangles = i }; m.RecalculateBounds(); Vector3 s = m.bounds.size; Spans[k] = fish ? s.z : s.x; float far = Mathf.Max(s.x, s.z) * 0.8f; m.bounds = new Bounds(Vector3.zero, Vector3.one * far * 2); m.UploadMeshData(true); Shapes[k] = m;
                }
            }
        }
    }

    /// A closed way through some points, walked by length.
    public sealed class Loop
    {
        const int Fine = 14; readonly Vector3[] _p; readonly float[] _at; public float Length { get; }
        public Loop(Vector3[] points)
        {
            int n = points.Length; _p = new Vector3[n * Fine + 1]; _at = new float[_p.Length]; for (int i = 0; i < _p.Length; i++) { int s = i / Fine % n; float u = i % Fine / (float)Fine; Vector3 a = points[(s + n - 1) % n], b = points[s], c = points[(s + 1) % n], d = points[(s + 2) % n]; _p[i] = b + 0.5f * u * (c - a + u * (2 * a - 5 * b + 4 * c - d + u * (3 * (b - c) + d - a))); if (i > 0) _at[i] = _at[i - 1] + Vector3.Distance(_p[i - 1], _p[i]); }
            Length = Mathf.Max(0.01f, _at[_p.Length - 1]);
        }
        public Vector3 At(double way) { float w = (float)(way - Math.Floor(way / Length) * Length); int lo = 0, hi = _p.Length - 1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (_at[m] <= w) lo = m; else hi = m; } float s = _at[hi] - _at[lo]; return Vector3.Lerp(_p[lo], _p[hi], s > 0 ? (w - _at[lo]) / s : 0); }
    }

    /// What the animals have to know of the picture.
    struct Glance { public Vector3 Eye; public Matrix4x4 Clip; public float Wide, Air, Sight; public GroundLight Ground; public Color Usual; public float Time, Step;
        /// 1 at the edge of the picture, less inside.
        public float Edge(Vector3 p) { Vector4 c = Clip * new Vector4(p.x, p.y, p.z, 1); return c.w > 0 ? Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.y)) / c.w : float.PositiveInfinity; } }

    /// One animal as it is drawn.
    sealed class AnimalBody
    {
        static readonly int LifeId = Shader.PropertyToID("_Life"), TintId = Shader.PropertyToID("_Tint"); readonly MeshRenderer _r; readonly MaterialPropertyBlock _b = new MaterialPropertyBlock(); readonly float _kind; public readonly Transform T; Vector2 _was; bool _on; Color _light = Color.white, _to = Color.white; float _look; public bool Shown => _on; public readonly float Seed;
        public AnimalBody(string name, Transform under, Mesh m, Material paint, bool wet, bool bird, float seed)
        {
            var o = new GameObject(name); o.transform.SetParent(under, false); T = o.transform; if (wet) o.layer = 4; /* the mirror leaves out the water and what is in it */ o.AddComponent<MeshFilter>().sharedMesh = m; _r = o.AddComponent<MeshRenderer>(); _r.sharedMaterial = paint; _r.shadowCastingMode = wet ? ShadowCastingMode.Off : ShadowCastingMode.On; _r.lightProbeUsage = LightProbeUsage.Off; _r.reflectionProbeUsage = ReflectionProbeUsage.Off; _r.motionVectorGenerationMode = wet ? MotionVectorGenerationMode.Camera : MotionVectorGenerationMode.Object; _r.enabled = false; _kind = bird ? 1 : 0; Seed = seed; _look = seed % 0.5f;
        }
        public void Hide() { if (!_on) return; _on = false; _r.enabled = false; }
        /// Wings: angle and fold. Fish: beat of the tail and height of the water, how much is seen, age of a ring.
        public void Show(in Glance g, Vector3 at, Quaternion turn, float size, Vector2 life, Vector2 more, bool wet)
        {
            if ((_look -= g.Step) < 0 || !_on) { _look = 0.4f; _to = g.Ground != null && g.Ground.Ready && g.Ground.At(at, 12, 260, out Color c) ? Color.Lerp(c, g.Usual, _kind * 0.7f) : g.Usual; _to = new Color(Mathf.Min(1, _to.r * 0.8f), Mathf.Min(1, _to.g * 0.8f), Mathf.Min(1, _to.b * 0.8f), 1); if (!_on) _light = _to; }
            _light = Color.Lerp(_light, _to, Mathf.Min(1, g.Step * 4)); T.SetPositionAndRotation(at, turn); T.localScale = Vector3.one * size; if (!_on) _was = life; _b.SetVector(LifeId, wet ? new Vector4(life.x, life.y, more.x, more.y) : new Vector4(life.x, life.y, _was.x, _was.y)); _b.SetVector(TintId, new Vector4(_light.r, _light.g, _light.b, _kind)); _r.SetPropertyBlock(_b); _was = life; if (!_on) { _on = true; _r.enabled = true; }
        }
    }

    abstract class Herd
    {
        protected static readonly System.Random Dice = new System.Random(); protected static float Any(float from, float to) => from + (to - from) * (float)Dice.NextDouble();
        public readonly AnimalGroup Group; public readonly List<AnimalBody> Bodies = new List<AnimalBody>(); public readonly Loop Way; protected readonly Vector3[] Points; protected readonly float Unit, Size, Speed, Beat; protected readonly Bounds Area;
        protected Herd(AnimalGroup g, Transform under, Material paint)
        {
            Group = g; Points = Array.ConvertAll(g.Path, Space.V); Way = new Loop(Points); var (size, speed, beat) = AnimalShapes.Of[(int)g.Kind]; Mesh m = AnimalShapes.Shape(g.Kind, out float unit); Unit = unit * g.Size; Size = size * g.Size; Speed = speed * g.Speed; Beat = beat; Area = new Bounds(Points[0], Vector3.zero); foreach (Vector3 p in Points) Area.Encapsulate(p); Area.Expand(Size * 4 + 20);
            for (int i = 0; i < g.Count; i++) Bodies.Add(new AnimalBody(m.name + i, under, m, paint, g.Fish, g.Bird, i * 2.73f + Any(0, 17)));
        }
        public abstract void Step(in Glance g);
        protected void Hide() { foreach (AnimalBody b in Bodies) b.Hide(); }
        /// How much is left of something small at this distance: it does not vanish at once.
        protected static float Near(Vector3 eye, in Bounds area, float far) { float d = Mathf.Sqrt(area.SqrDistance(eye)); return Mathf.Clamp01((far - d) / (far * 0.2f)); }
        protected static Quaternion Turn(Vector3 way, float bank) => way.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.LookRotation(way) * Quaternion.AngleAxis(bank, Vector3.forward);
    }

    /// Fish swim round together, now faster, now slower, and stand still for a moment.
    sealed class Shoal : Herd
    {
        const float RingLife = 1.57f; double _way; float _left, _to = 1, _pace = 1, _lane, _drift, _next, _age = -1; int _cruises; readonly float _water; readonly AnimalBody _ring; public Vector3 Middle => Way.At(_way);
        public Shoal(AnimalGroup g, Transform under, Material paint) : base(g, under, paint) { _way = Any(0, Way.Length); _water = Points[0].y; _next = Any(1, 6); _ring = new AnimalBody("ring", under, AnimalShapes.Ring, paint, true, false, 0); }
        void Cruise(float dt)
        {
            while (dt > 0)
            {
                if (_left <= 0) { if (_cruises > 0 && (_cruises >= 3 || Dice.Next(2) == 0)) { _to = 0; _left = _pace * 0.8f + Any(0.7f, 2.2f); _cruises = 0; } else { _lane = Any(-1, 1); _to = Any(0.72f, 1.36f); _left = Any(2.8f, 5.4f); _cruises++; } }
                float s = Mathf.Min(dt, _left), was = _pace; _pace = Mathf.MoveTowards(_pace, _to, s * 1.25f); float gone = (was + _pace) * 0.5f * s; _way += gone * Speed; _drift = Mathf.MoveTowards(_drift, _lane, gone * 0.5f); _left -= s; dt -= s;
            }
        }
        public override void Step(in Glance g)
        {
            Cruise(g.Step); float seen = g.Eye.y > _water + 2 ? Near(g.Eye, Area, 1500) : 0; if (seen <= 0) { Hide(); _ring.Hide(); _age = -1; return; }
            float wide = Mathf.Min(14, Size * (0.25f + 0.16f * Bodies.Count)); Vector3 head = default; for (int i = 0; i < Bodies.Count; i++)
            {
                AnimalBody b = Bodies[i]; float seed = b.Seed, slow = Mathf.Sin(g.Time * 0.86f + seed); double w = _way - i * Size * 0.62f - Size * 0.35f * (1 + Mathf.Sin(seed * 1.9f)) + Size * 0.12f * Mathf.Sin((float)(_way / Speed) * 0.86f + seed); Vector3 at = Way.At(w), way = Way.At(w + Size * 0.4f) - Way.At(w - Size * 0.4f); way.y = 0;
                float side = (Bodies.Count > 1 ? wide * Mathf.Sin(i * 2.4f + 0.6f) : 0) + Size * (0.05f * slow + 0.12f * _drift); at += Vector3.Cross(Vector3.up, way).normalized * side; at.y = _water - Mathf.Clamp(Size * 0.2f, 2, 5.5f) - Size * 0.05f * (1 + Mathf.Sin(seed) + 0.5f * slow);
                float tail = Mathf.Repeat((float)((0.79 * _way / Speed + 0.21 * g.Time) * Beat % (2 * Math.PI)) + 0.62f * slow + seed, 2 * Mathf.PI); b.Show(g, at, Turn(way, 0), Unit, new Vector2(tail, _water), new Vector2(0.92f * seen, 0), true); if (i == 0) head = at + way.normalized * Size * 0.4f;
            }
            if (_age >= 0) { _age += g.Step; if (_age >= RingLife) { _age = -1; _ring.Hide(); } } else if ((_next -= g.Step) < 0) { _next = Any(2.5f, 6); if (_pace > 0.1f) { _age = 0; _from = new Vector3(head.x, _water + 0.3f, head.z); } }
            if (_age >= 0) { float t = _age / RingLife; _ring.Show(g, _from, Quaternion.identity, Mathf.Clamp(Size * 0.45f, 5, 12) * (0.18f + t), Vector2.zero, new Vector2(seen, t), true); }
        }
        Vector3 _from;
    }

    /// Butterflies fly from flower to flower, each in its own time, and rest there with slow wings.
    sealed class Visits : Herd
    {
        sealed class Visit { public int At, Way = 1, Then = 1; public float Time, Fly, Rest, Odd; public bool Back; }
        readonly Visit[] _v;
        public Visits(AnimalGroup g, Transform under, Material paint) : base(g, under, paint) { _v = new Visit[g.Count]; for (int i = 0; i < _v.Length; i++) { _v[i] = new Visit { At = (i * Mathf.Max(1, Points.Length / Mathf.Max(1, g.Count)) + Dice.Next(Points.Length)) % Points.Length }; Begin(_v[i]); _v[i].Time = Any(0, _v[i].Fly + _v[i].Rest); } }
        int Next(int i, int way) => (i + way + Points.Length) % Points.Length;
        void Begin(Visit v) { float far = Vector3.Distance(Points[v.At], Points[Next(v.At, v.Way)]); v.Fly = 0.5f + far / Speed * Any(0.9f, 1.3f); v.Rest = Any(0.7f, 2.6f) + (Dice.Next(5) == 0 ? 2.2f : 0); v.Odd = Any(-1, 1); /* sometimes one turns round and goes back the way it came */ v.Back = !v.Back && Dice.Next(4) == 0; v.Then = v.Back ? -v.Way : v.Way; }
        public override void Step(in Glance g)
        {
            float seen = Near(g.Eye, Area, 1300) * g.Air; for (int i = 0; i < _v.Length; i++)
            {
                Visit v = _v[i]; v.Time += g.Step; if (v.Time >= v.Fly + v.Rest) { v.Time -= v.Fly + v.Rest; v.At = Next(v.At, v.Way); v.Way = v.Then; Begin(v); if (v.Time > v.Fly) v.Time = 0; } AnimalBody b = Bodies[i]; if (seen <= 0) { b.Hide(); continue; }
                float seed = b.Seed, fly = Mathf.Clamp01(v.Time / v.Fly), lift = Mathf.Sin(Mathf.PI * fly); Vector3 from = Points[v.At], to = Points[Next(v.At, v.Way)], over = to - from; float far = over.magnitude; Vector3 side = Vector3.Cross(Vector3.up, over).normalized, at = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, fly));
                at += lift * (Vector3.up * (Mathf.Clamp(far * 0.16f, 4, 22) * (1 + 0.25f * v.Odd) + 1.6f * Mathf.Sin(fly * v.Fly * 9 + seed)) + side * (Mathf.Min(far * 0.07f, 7) * Mathf.Sin(8 * fly + seed) + 2 * v.Odd)); at += side * (i % 2 * 2.5f) + Vector3.up * Size * 0.08f; Vector3 way = Vector3.Cross(side, Vector3.up);
                float turn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(v.Fly + Mathf.Max(0, v.Rest - 0.5f), v.Fly + v.Rest, v.Time)); if (turn > 0) { int n = Next(v.At, v.Way); Vector3 next = Points[Next(n, v.Then)] - to; next.y = 0; way = Quaternion.AngleAxis(Vector3.SignedAngle(way, next, Vector3.up) * turn, Vector3.up) * way; }
                way.y = 0.24f * lift * Mathf.Cos(fly * Mathf.PI); float beat = 0.46f + 0.81f * Mathf.Sin(g.Time * (Beat + i * 0.57f) + seed), wing = Mathf.Lerp(0.94f + 0.24f * Mathf.Sin(g.Time * 3 + seed), beat, Mathf.Clamp01(lift * 4)); b.Show(g, at, Turn(way, 18 * lift * Mathf.Sin(fly * 9 + seed)), Unit * seen, new Vector2(wing, 0), Vector2.zero, false);
            }
        }
    }

    /// Birds go round in loose order, beat and glide. Once they have left the picture they stay away for a while; they never appear or vanish within it.
    sealed class Flock : Herd
    {
        double _way; bool _hidden, _seen; float _clear, _rest; readonly bool _soars, _slow; public bool Hidden => _hidden;
        public Flock(AnimalGroup g, Transform under, Material paint) : base(g, under, paint) { _way = Any(0, Way.Length); _slow = g.Kind == AnimalKind.Crane || g.Kind == AnimalKind.Egret; _soars = _slow || g.Kind == AnimalKind.Kite || g.Kind == AnimalKind.Gull; }
        /// Where one of them is: behind the first and to one side.
        Vector3 Place(int i, float time, out Vector3 way) { float seed = Bodies[i].Seed, apart = Size * (_soars ? 1.35f : 1.7f); double w = _way - i * apart * (0.8f + 0.25f * Mathf.Sin(seed)); Vector3 at = Way.At(w); way = Way.At(w + Speed * 0.12f) - Way.At(w - Speed * 0.12f); if (i > 0) at += Vector3.Cross(Vector3.up, way).normalized * ((i % 2 == 0 ? 1 : -1) * (i + 1) / 2 * apart * 0.7f + Size * 0.35f * Mathf.Sin(time * 0.47f + seed)); at.y += Size * (0.12f * Mathf.Sin(time * 0.86f + seed) + (i > 0 ? 0.3f * Mathf.Sin(seed * 3) : 0)); return at; }
        public override void Step(in Glance g)
        {
            if (_rest > 0) { _rest -= g.Step; Hide(); return; } _way += Speed * g.Step; float edge = float.PositiveInfinity, sight = Mathf.Min(Near(g.Eye, Area, g.Sight), g.Air); if (g.Air <= 0) { _hidden = true; _seen = false; Hide(); return; }
            for (int i = 0; i < Bodies.Count; i++)
            {
                Vector3 at = Place(i, g.Time, out Vector3 way); edge = Mathf.Min(edge, g.Edge(at)); AnimalBody b = Bodies[i]; if (_hidden || sight <= 0) { b.Hide(); continue; }
                /* nothing flies into the face of the player */ float far = Vector3.Distance(g.Eye, at), near = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(60 + Size, 170 + Size * 1.6f, far)), size = Mathf.Min(1, 0.12f * g.Wide * far / Size) * near * sight; if (size < 0.02f) { b.Hide(); continue; }
                Vector3 before = Way.At(_way - Speed * 0.3f), here = Way.At(_way), after = Way.At(_way + Speed * 0.3f); float bend = Vector3.SignedAngle(new Vector3(here.x - before.x, 0, here.z - before.z), new Vector3(after.x - here.x, 0, after.z - here.z), Vector3.up) / 0.3f, most = _soars ? 32 : 48;
                float seed = b.Seed, angle = Mathf.Repeat(g.Time * Beat + seed, 2 * Mathf.PI), beat = Mathf.Sin(angle), fold = Mathf.Max(0, Mathf.Cos(angle)), wing;
                if (_slow) wing = 0.11f + 0.55f * beat; else { float duty = Group.Kind == AnimalKind.Kite ? -0.93f : _soars ? -0.36f : 0.56f, flap = Mathf.SmoothStep(0, 1, Mathf.Clamp01(duty + 1.6f * Mathf.Sin(g.Time * (_soars ? 1.18f : 2.4f) + seed))); fold *= flap; wing = 0.085f + flap * (0.14f + (_soars ? 0.47f : 0.64f) * beat); }
                b.Show(g, at, Turn(way, Mathf.Clamp(-bend * 0.9f, -most, most)), Unit * size, new Vector2(wing, fold), Vector2.zero, false);
            }
            if (_hidden) { if (edge > 1.25f) _hidden = false; return; } _seen |= edge <= 1; if (!_seen || edge <= 1.25f) { _clear = 0; return; } if ((_clear += g.Step) < 0.65f) return; _clear = 0; _seen = false; _hidden = true; _rest = _soars ? Any(9, 23) : Any(5, 14);
        }
        internal void Await() { _hidden = false; _rest = 0; }
        internal void Put(double way) { _way = way; Await(); }
    }

    /// The animals of one place.
    [DefaultExecutionOrder(850)] public sealed class SceneLife : MonoBehaviour
    {
        static readonly int SunId = Shader.PropertyToID("_LifeSun"); static readonly Dictionary<string, WildlifeFile> Files = new Dictionary<string, WildlifeFile>(); static Material _wings, _water;
        SceneView _scene; string _key = ""; GameObject _all; float _air = 1, _time; Vector3 _sun = new Vector3(0.45f, 0.8f, -0.35f).normalized; Color _usual = new Color(0.95f, 0.95f, 0.95f); internal readonly List<Herd> Herds = new List<Herd>(); public int Animals { get; private set; } public bool Lives => Herds.Count > 0;

        /// Looks what the packs say about this place now. The first pack that knows it counts.
        public void Look(SceneView s)
        {
            _scene = s; WildlifeFile file = null; string key = ""; foreach (var (pack, path) in Packs.For(PackFiles.Wildlife, s.Place)) try { key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!Files.TryGetValue(key, out file)) Files[key] = file = WildlifeFile.Parse(File.ReadAllText(path)); break; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { key = ""; Debug.LogWarning($"[life] {pack.Id}: {e.Message}"); }
            if (key == _key) return; _key = key; Herds.Clear(); Animals = 0; if (_all != null) { _all.SetActive(false); Destroy(_all); _all = null; } if (file == null) return; if (_wings == null) _wings = Paint("Pal4Wings"); if (_water == null) _water = Paint("Pal4Fish"); if (_wings == null || _water == null) return;
            SunLook sun = SunLook.Of(s.Place); if (sun != null) { _sun = -(Quaternion.Euler(sun.Pitch, sun.Yaw, 0) * Vector3.forward); _usual = Color.Lerp(sun.Shade, sun.Lit, 0.8f); } _all = new GameObject("life"); _all.transform.SetParent(s.transform, false);
            try { foreach (AnimalGroup g in file.Groups) { Herds.Add(g.Fish ? new Shoal(g, _all.transform, _water) : g.Butterfly ? new Visits(g, _all.transform, _wings) : (Herd)new Flock(g, _all.transform, _wings)); Animals += g.Count; } } catch (InvalidDataException e) { Debug.LogWarning("[life] " + e.Message); Herds.Clear(); Animals = 0; } Debug.Log($"[life] {key}: {Animals} animals");
        }
        static Material Paint(string name) { var s = Resources.Load<Shader>("Shaders/" + name); if (s == null || !s.isSupported) { Debug.LogWarning("[life] no shader " + name); return null; } return new Material(s) { name = name }; }
        public void Again() { if (_scene != null) Look(_scene); }

        /// Nothing flies in rain, snow and sand, nor before the camera of a story.
        bool Fine { get { Main g = Main.Instance; return g == null || (g.Hud == null || !g.Hud.Storm) && !(g.Rig.Scripted && g.Story.Scene); } }
        /// After the camera has found its place.
        void LateUpdate() => Turn();
        internal void Turn()
        {
            if (Herds.Count == 0 || SceneView.Live != _scene || !_scene.Done) return; Camera c = Main.Instance?.Rig.Camera; if (c == null) return; float dt = Mathf.Min(0.1f, Time.deltaTime); _time += dt; _air = Mathf.MoveTowards(_air, Fine ? 1 : 0, dt * 2);
            Shader.SetGlobalVector(SunId, _sun); GroundLight ground = _scene.Sun != null ? _scene.Sun.Ground : null; Matrix4x4 lens = c.projectionMatrix; var g = new Glance { Eye = c.transform.position, Clip = lens * c.worldToCameraMatrix, Wide = 2 / Mathf.Abs(lens.m00), Air = _air, Sight = SceneView.Sight * 1.8f, Ground = ground, Usual = _usual, Time = _time, Step = dt }; foreach (Herd h in Herds) h.Step(g);
        }
    }
}
