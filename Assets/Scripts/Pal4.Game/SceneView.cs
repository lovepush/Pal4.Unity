// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    /// Everything that can change in a scene and must survive leaving it.
    [Serializable] public sealed class Flag { public string Key; public int Value; }

    public sealed class SceneNpcView { public SceneNpc Data; public Actor Actor; public bool Visible, Talk; /* 0 in sight, 1 too far away to be seen */ public float Away; public bool Far => Away >= 1; public float Range; public Vector3 Position; public float Yaw; public string Name; public bool Extra; public NpcPatrolAgent Patrol; internal Renderer[] Renderers; internal Material[][] BaseMats; internal bool CastsShadow; }
    public sealed class SceneObjectView { public SceneObject Data; public GameObject Object; public EffectView Effect; public bool Visible, Research; /* a save point */ public bool Saver; /* how often it can be used, below 0 without end */ public int Uses = -1, Made = -1; public bool Store, /* only for somebody on the same floor */ High; public Machine Machine; public float Away; public bool Far => Away >= 1; public bool /* in somebody's hand */ Lent; internal Vector3? Middle; public float Range; /* what an effect hangs on. The scripts move, turn and stretch such a thing like any other, and its light has to go with it, although nothing else of it is ever seen */ public Transform Seat; public Transform Place => Seat != null ? Seat : Object != null ? Object.transform : null; public Vector3 Position => Place != null ? Place.position : Space.V(Data.Position); internal Renderer[] Renderers; internal Material[][] BaseMats; internal bool CastsShadow; internal float BoundRadius;
        /* how the scene file wants it: it keeps the camera out, it is drawn however far away it is, it shows itself only to somebody who comes close, it keeps people out */ public bool Barrier, Always, Hidden, Solid; /* 1 not to be seen yet, 0 all there */ internal float Coming; /* the same while a story lets it appear or go, and how much of that in a second */ internal float Gone, Going;
        /* what of it can be stood on: no light and no mist */ Collision _firm; internal bool Top(Vector3 p, float above, float below, out float y)
        {
            y = 0; if (!Close(p, above + below)) return false; float s = T.localScale.x; if (s < 0.01f) return false; Collision c = _firm; if (c == null) { c = new Collision(32); for (int i = 0; i < T.childCount; i++) { MeshFilter f = T.GetChild(i).GetComponent<MeshFilter>(); Material m = f == null ? null : f.GetComponent<MeshRenderer>()?.sharedMaterial; if (m == null || f.sharedMesh == null || !f.sharedMesh.isReadable || !m.HasProperty("_ZWrite") || !Render.Solid(m)) continue; Vector3[] v = f.sharedMesh.vertices; int[] t = f.sharedMesh.triangles; for (int k = 0; k + 2 < t.Length; k += 3) c.Add(v[t[k]], v[t[k + 1]], v[t[k + 2]]); } /* half seen it has other materials */ if (Away <= 0 && Coming <= 0 && Gone <= 0) _firm = c; }
            if (c.Count == 0) return false; float far = (above + below) / s, d = c.Ray(T.InverseTransformPoint(p + Vector3.up * above), Quaternion.Inverse(T.rotation) * Vector3.down, far + 0.01f); if (d > far) return false; y = p.y + above - d * s; return true;
        }
        // ---- its body in its own measures, made when somebody first comes near
        Collision _body; internal Vector3 BodyMiddle; internal float BodySize; Transform T => Object == null ? null : Object.transform;
        internal Collision Shape()
        {
            if (_body != null) return _body; _body = new Collision(32); Vector3 lo = Vector3.one * float.MaxValue, hi = -lo; if (T != null) for (int i = 0; i < T.childCount; i++) { MeshFilter f = T.GetChild(i).GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue; Vector3[] v = f.sharedMesh.vertices; int[] t = f.sharedMesh.triangles; for (int k = 0; k + 2 < t.Length; k += 3) _body.Add(v[t[k]], v[t[k + 1]], v[t[k + 2]]); foreach (Vector3 x in v) { lo = Vector3.Min(lo, x); hi = Vector3.Max(hi, x); } }
            BodyMiddle = (lo + hi) / 2; BodySize = (hi - lo).magnitude / 2; return _body;
        }
        /* where in it the leader was, and in which picture */ internal Vector3 Met; internal int MetIn = -9;
        internal bool Close(Vector3 p, float more) { if (!Visible || Lent || T == null || Shape().Count == 0) return false; float s = T.localScale.x; return (T.TransformPoint(BodyMiddle) - p).sqrMagnitude <= (BodySize * s + more) * (BodySize * s + more); }
        internal bool Near(Vector3 c, float r, out Vector3 q) { q = default; if (!Close(c, r)) return false; float s = T.localScale.x; if (s < 0.01f || !_body.Near(T.InverseTransformPoint(c), r / s, out Vector3 l)) return false; q = T.TransformPoint(l); return true; }
        /// How far a ray gets before it meets the thing; more than the limit when it does not.
        internal float Ray(Vector3 o, Vector3 d, float far, bool front = false)
        {
            if (!Visible || Lent || T == null || Shape().Count == 0) return float.MaxValue; float s = T.localScale.x; if (s < 0.01f) return float.MaxValue; Vector3 m = T.TransformPoint(BodyMiddle) - o; float along = Vector3.Dot(m, d), round = BodySize * s; if (along < -round || along > far + round || m.sqrMagnitude - along * along > round * round) return float.MaxValue;
            float most = far / s + 0.01f, hit = _body.Ray(T.InverseTransformPoint(o), Quaternion.Inverse(T.rotation) * d, most, front); return hit < most ? hit * s : float.MaxValue;
        }
        /// Whether one of its faces lies between two places.
        internal bool Cuts(Vector3 a, Vector3 b) { Vector3 d = b - a; float m = d.magnitude; return m > 1e-4f && Ray(a, d / m, m) <= m; }
        /* so much nearer than his own width somebody may come where a thing has corners and nooks */ const float Slack = 3;
        /// Whether somebody there is shut in: all around are faces, seen from behind or too near to each other for anybody to stand between them. The first look goes where a way out is most likely.
        internal bool Holds(Vector3 c, float r, Vector3 first)
        {
            if (!Close(c, 0)) return false; float far = BodySize * 2 * T.localScale.x + 1; first.y = 0; first = first.sqrMagnitude < 1e-6f ? Vector3.forward : first.normalized; Span<float> l = stackalloc float[8]; bool behind = true; for (int k = 0; k < 8; k++) { Vector3 d = Quaternion.Euler(0, k * 45, 0) * first; l[k] = Ray(c, d, far); if (l[k] > far) return false; behind = behind && Ray(c, d, far, true) > l[k] + 0.05f; }
            if (behind) return true; for (int k = 0; k < 4; k++) if (l[k] + l[k + 4] < (r - Slack) * 2) return true; return false;
        }
        /// Whether that way is barred after all: another thing has pushed him against this one.
        internal bool Bars(Vector3 from, Vector3 c, float r)
        {
            if (!Solid || !Close(c, r)) return false; bool cut = Cuts(from, c); float least = r - Slack; if (!Near(c, least, out Vector3 q) && !cut) return false; if (Near(from, r, out Vector3 at)) least = Mathf.Min(least, (from - at).magnitude - 0.3f); return (cut || least > 0 && Near(c, least, out _)) && !Holds(from, r, from - (cut ? c : q));
        }
        /// Keeps a figure out of it. The way of its middle never goes through a face; whoever is too near already is led away bit by bit, and whoever is shut in may leave.
        internal Vector3 PushOut(Vector3 from, Vector3 c, float r)
        {
            if (!Solid || !Close(c, r)) return c; bool cut = Cuts(from, c); if (!Near(c, r, out Vector3 at) && !cut || Holds(from, r, from - (cut ? c : at))) return c; float least = r - Slack; if (Near(from, r, out at)) { float had = (from - at).magnitude; least = Mathf.Min(least, had - 0.3f); r = Mathf.Min(r, had + 2); } if (cut) c = from; for (int i = 0; i < 6; i++) { if (!Near(c, r, out Vector3 q)) break; Vector3 d = c - q; float up = d.y; d.y = 0; float m = d.magnitude; if (m < 1e-4f) break; float need = Mathf.Sqrt(Mathf.Max(0, r * r - up * up)) - m; if (need <= 1e-3f) break; c += d / m * need; } /* nor does he squeeze into a gap until he comes out on the other side */ return Cuts(from, c) || least > 0 && Near(c, least, out _) ? from : c;
        }
    }
    public sealed class SceneEventView { public SceneEvent Data; public Collision Shape = new Collision(); public bool Active = true, Inside; }

    /// One PAL4 scene ("arena"): BSP world, environment layers, NPCs, objects, floor, walls, events.
    public sealed class SceneView : MonoBehaviour
    {
        /* the folder of the place, and which version of it: other people, things and events on the same ground (N10 and N10b) */ public string World, Scene, Variant; public readonly List<SceneNpcView> Npcs = new List<SceneNpcView>(); public readonly List<SceneObjectView> Objects = new List<SceneObjectView>(); public readonly List<SceneEventView> Events = new List<SceneEventView>(); public readonly List<SceneMonsterView> Monsters = new List<SceneMonsterView>();
        public NpcPatrolWorld PatrolWorld; readonly List<SceneNpcView> _patrolOrder = new List<SceneNpcView>();
        public Collision Floor = new Collision(), Wall = new Collision(); public SceneLook Look = SceneLook.Default; Transform _npcRoot, _objectRoot; public Collision Solid = new Collision(128); public GameState State; public float Progress; public bool Done; public string Error; /* what everything else needs has failed */ public bool Broken { get; private set; } /* what is not there because it failed */ internal readonly List<string> Missing = new List<string>();
        /// The place that is shown: the field, or the ground of a battle.
        /* of the original; nothing: the air is clear */ public SceneFog Fog { get; private set; }
        public static SceneView Live { get; private set; } public readonly List<WaterFace> Waters = new List<WaterFace>(); public readonly List<FlowFace> Flows = new List<FlowFace>(); public readonly List<Flame> Fires = new List<Flame>(); /* signs of light on the ground */ public bool Shines { get; private set; } public SceneWind Wind { get; private set; } public SceneSun Sun { get; private set; } public SceneLife Life { get; private set; } public ScenePlants Plants { get; private set; } public SceneSurfaces Surfaces { get; private set; } public SceneClouds Clouds { get; private set; } public SceneScatter Scatter { get; private set; } public ScenePrints Prints { get; private set; } public SceneFluid Fluid { get; private set; } /* changes when the ground gets another shape */ internal string Shape = ""; internal SceneShape Shaped; /* changes when the trees get another shape */ internal string Grown = ""; internal SceneTrees Trees; internal void Reshape(Collision solid) => Solid = solid; /* packs that are still at work on other threads */ internal int Jobs; public bool Working => Jobs > 0; internal string Told() => $"{Shaped.Meshes} meshes reshaped, {Shaped.Added} triangles more, {Surfaces.Finer} finer, {Surfaces.Lit} lit, {Scatter.Of(Pal4.Core.ScatterKind.Understory)} under trees, {Scatter.Of(Pal4.Core.ScatterKind.Litter)} leaves, {Scatter.Of(Pal4.Core.ScatterKind.Stones)} stones, {Scatter.Of(Pal4.Core.ScatterKind.Borders)} at walls, {Trees.Count} twigs, {Trees.Added} triangles in trees, {(Clouds.On ? 1 : 0)} clouds in {Clouds.Domes} skies"; /* people and things throw shadows in the sun */ public bool Sunny; bool _wasSunny; float _sunAgain; void OnEnable() => Live = this; void OnDisable() { if (Live == this) Live = null; }
        /* the name packs know the place by: Q01/Q01, and CombatWorld/M02A for the ground of a battle */ public string Place => Fight ? World : World + "/" + Scene; public bool Fight => World != null && World.StartsWith("CombatWorld/", StringComparison.OrdinalIgnoreCase); string WorldCpk => $"PALWorld/{World}.cpk"; string Dir => Scene + "\\";

        sealed class SeqInfo { public string Clump, Texture, Dir; public float Fps; public int Count; }
        sealed class Parsed
        {
            public List<Batch> World = new List<Batch>(); public Dictionary<string, RwUvAnim> WorldUv;
            public List<(string kind, string clump, List<Batch> batches, Dictionary<string, RwUvAnim> uv)> Layers = new List<(string, string, List<Batch>, Dictionary<string, RwUvAnim>)>();
            public List<SeqInfo> Sequences = new List<SeqInfo>();
            public RwClump Floor, Wall; public List<SceneNpc> Npcs = new List<SceneNpc>(); public List<SceneObject> Objects = new List<SceneObject>(); public List<SceneEvent> Events = new List<SceneEvent>(); public List<SceneMonster> Monsters = new List<SceneMonster>(); public List<ScenePath> Paths = new List<ScenePath>();
            public Dictionary<string, (string cpk, string dir, List<Batch> batches, Dictionary<string, RwUvAnim> uv)> Models = new Dictionary<string, (string, string, List<Batch>, Dictionary<string, RwUvAnim>)>(); public byte[] Light; public SceneFog Fog; public Collision Solid = new Collision(128);
        }
        static T Part<T>(string what, byte[] b, Func<byte[], T> read, T fallback) { if (b == null) return fallback; try { return read(b); } catch (Exception e) { Debug.LogWarning($"{what}: {e.Message}"); return fallback; } }
        static List<SeqInfo> ParseSequenceXml(byte[] b)
        {
            var list = new List<SeqInfo>(); if (b == null || b.Length == 0) return list;
            string text = Gbk.Decode(b, 0, b.Length);
            var rxBlock = new System.Text.RegularExpressions.Regex(@"<Xnd_Node\s+Name\s*=\s*""sequence""[^>]*>(.*?)</Xnd_Node>\s*</Xnd_Node>", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var rxAttr = new System.Text.RegularExpressions.Regex(@"Name\s*=\s*""([^""]+)""[^>]*Value\s*=\s*""([^""]*)""", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            foreach (System.Text.RegularExpressions.Match bm in rxBlock.Matches(text))
            {
                var info = new SeqInfo { Fps = 20f, Count = 0, Clump = "", Texture = "", Dir = "" };
                foreach (System.Text.RegularExpressions.Match am in rxAttr.Matches(bm.Groups[1].Value))
                {
                    string k = am.Groups[1].Value.Trim().ToLowerInvariant(), v = am.Groups[2].Value.Trim();
                    if (k == "fps") float.TryParse(v.TrimEnd('f', 'F'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out info.Fps);
                    else if (k == "count") int.TryParse(v, out info.Count);
                    else if (k == "clump") info.Clump = v;
                    else if (k == "texture") info.Texture = v;
                    else if (k == "dir") info.Dir = v;
                }
                if (info.Clump.Length > 0 && info.Texture.Length > 0 && info.Count > 1 && info.Fps > 0) list.Add(info);
            }
            return list;
        }
        static List<string> SequenceNames(string cpk, string dir, SeqInfo seq)
        {
            var names = new List<string>();
            string sub = string.IsNullOrEmpty(seq.Dir) ? dir : dir + seq.Dir.Trim('\\', '/') + "\\";
            string[] exts = { ".dds", ".tga", ".bmp", ".png" };
            bool Exists(string baseName) { foreach (string ext in exts) if (GameData.Has(cpk, sub + baseName + ext)) return true; return false; }
            int start = Exists(seq.Texture + "00") ? 0 : Exists(seq.Texture + "01") ? 1 : Exists(seq.Texture + "000") ? 0 : Exists(seq.Texture + "001") ? 1 : -1;
            if (start < 0) return names;
            int width = Exists(seq.Texture + (start == 0 ? "000" : "001")) ? 3 : 2;
            string fmt = width == 3 ? "000" : "00";
            for (int i = 0; i < seq.Count; i++)
            {
                string nm = seq.Texture + (start + i).ToString(fmt);
                if (Exists(nm)) names.Add(nm);
            }
            return names;
        }
        Parsed Parse(GameState state)
        {
            var r = new Parsed(); string cpk = WorldCpk, dir = Dir, sd = $"{World}\\{Scene}\\", own = $"{World}\\{Variant}\\"; byte[] bsp = GameData.Read(cpk, $"{dir}{Scene}.bsp"); if (bsp == null) throw new Exception($"{World}/{Scene}: no scene model"); r.World = Batch.World(RenderWare.ReadWorld(bsp)); r.WorldUv = Part($"{Scene}.uva", GameData.Read(cpk, $"{dir}{Scene}.uva"), RenderWare.ReadUvAnimDict, null); var tex = new HashSet<(string, string, string)>(); Batch.Collect(r.World, cpk, dir, tex); foreach (Batch b in r.World) b.AddTo(r.Solid); r.Light = GameData.Read(cpk, $"{dir}{Scene}_ltMap.cfg"); r.Fog = Part($"{Scene}_fog", GameData.Read(cpk, $"{dir}{Scene}_fog"), SceneFog.Read, null);
            var loadedClumps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string k in new[] { "sky", "clip", "clipNA", "trans", "water" })
            {
                string clumpName = $"{Scene}_{k}"; RwClump c = Part(clumpName, GameData.Read(cpk, $"{dir}{clumpName}.dff"), b => RenderWare.ReadClump(b), null); if (c == null) continue;
                Dictionary<string, RwUvAnim> uv = Part(clumpName + ".uva", GameData.Read(cpk, $"{dir}{clumpName}.uva"), RenderWare.ReadUvAnimDict, null);
                List<Batch> l = Batch.Clump(c, side: k == "clip" ? Shells.Of(World, Scene) : null); Batch.Collect(l, cpk, dir, tex); r.Layers.Add((k, clumpName, l, uv)); loadedClumps.Add(clumpName);
            }
            r.Sequences = ParseSequenceXml(GameData.Read(cpk, $"{dir}sequence.xml"));
            foreach (SeqInfo seq in r.Sequences)
            {
                if (!loadedClumps.Contains(seq.Clump))
                {
                    RwClump c = Part(seq.Clump, GameData.Read(cpk, $"{dir}{seq.Clump}.dff"), b => RenderWare.ReadClump(b), null);
                    if (c != null)
                    {
                        Dictionary<string, RwUvAnim> uv = Part(seq.Clump + ".uva", GameData.Read(cpk, $"{dir}{seq.Clump}.uva"), RenderWare.ReadUvAnimDict, null);
                        List<Batch> l = Batch.Clump(c); Batch.Collect(l, cpk, dir, tex); r.Layers.Add(("water", seq.Clump, l, uv)); loadedClumps.Add(seq.Clump);
                    }
                }
                string sub = string.IsNullOrEmpty(seq.Dir) ? dir : dir + seq.Dir.Trim('\\', '/') + "\\";
                foreach (string fn in SequenceNames(cpk, dir, seq)) tex.Add((cpk, sub, fn));
            }
            byte[] S(string n) => GameData.Read("scenedata.cpk", sd + n); byte[] V(string n) => GameData.Read("scenedata.cpk", own + n);
            r.Floor = Part("floor", S(Scene + "_floor.dff"), b => RenderWare.ReadClump(b), null); r.Wall = Part("wall", S(Scene + "_wall.dff"), b => RenderWare.ReadClump(b), null);
            r.Npcs = Part("npc", V("npcInfo.npc"), SceneData.Npcs, r.Npcs); r.Objects = Part("gob", V("GameObjs.gob"), SceneData.Objects, r.Objects); r.Events = Part("evf", V(Variant + ".evf"), SceneData.Events, r.Events); r.Monsters = Part("mst", V("mstInfo.mst"), SceneData.Monsters, r.Monsters); r.Paths = Part("pwy", V("pathway.pwy"), SceneData.Paths, r.Paths);
            foreach (SceneObject o in r.Objects) { string fx = EffectOf(o); if (fx.Length > 0) EffectView.Collect(fx, tex); string key = ModelKey(o); if (r.Models.ContainsKey(key) || Marker(o)) continue; GameData.Split(o.Directory, out string ocpk, out string odir); RwClump c = Part("object " + key, GameData.Read(ocpk, odir + o.Model + ".dff"), b => RenderWare.ReadClump(b), null); Dictionary<string, RwUvAnim> uv = c == null ? null : Part("object uva " + key, GameData.Read(ocpk, odir + o.Model + ".uva"), RenderWare.ReadUvAnimDict, null); List<Batch> l = c == null ? new List<Batch>() : Batch.Clump(c, true); if ((o.Type == 0 || o.Type == 5) && o.Config.Float("PAL4-GameObject-object-camera-collide") != 0) Batch.Backs(l); Batch.Collect(l, ocpk, odir, tex); if (o.Variant.Length > 0) tex.Add((ocpk, odir, o.Variant)); Gloss.Collect(ocpk, odir, o.Model, o.Variant, tex); r.Models[key] = (ocpk, odir, l, uv); }
            var people = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase); foreach (SceneNpc n in r.Npcs) if (n.Flags[0] != 0) { if (!people.TryGetValue(n.Resource, out HashSet<string> a)) people[n.Resource] = a = new HashSet<string> { "C01" }; if (n.DefaultAction.Length > 0) a.Add(n.DefaultAction); if (NpcBehaviorGroup.Parse(n.Behavior) != null) { a.Add("C02"); a.Add("C03"); a.Add("C13"); a.Add("Z01"); a.Add("Z02"); } }
            Parallel.Invoke(() => Textures.Prepare(tex), () => Parallel.ForEach(people, p => ActorModel.Prepare(p.Key, p.Value))); return r;
        }
        static string ModelKey(SceneObject o) => (o.Directory + o.Model).ToLowerInvariant();
        /// Sound sources and effect anchors use the editor's dummy model.
        internal static string EffectOf(SceneObject o) { if (o.Type != 8) return ""; XmlNode n = Find(o.Config, "PAL4_GameObject-effect"); return n == null ? "" : n.Text("PAL4_GameObject-effect-name"); }
        static bool IsSaver(SceneObject o) { if (o.Type != 8) return false; XmlNode n = Find(o.Config, "PAL4_GameObject-effect"); return n != null && n.Float("PAL4_GameObject-effect-saver") > 0; }
        internal static XmlNode Find(XmlNode n, string name) { if (n.Name == name) return n; foreach (XmlNode c in n.Children) { XmlNode r = Find(c, name); if (r != null) return r; } return null; }
        /// Things that give something away. Three of them (a chest of 太平村 among them) are not marked to be kept in the files, unlike the other six hundred, and would be full again at every visit.
        /// Things that take something from the bag. The game marks them as not to be kept, but whoever has paid must not have to pay again.
        static bool Pays(SceneObject o) { XmlNode m = o.Type == 5 ? Find(o.Config, "PAL4_GameObject-machine") : null; if (m != null) foreach (XmlNode x in m.Children) if (x.Name == "PAL4_GameObject-machine-condition" && x.Float("PAL4_GameObject-machine-propid", -1) > 0) return true; return false; }
        /// In a save from before this was kept, the things that it makes appear tell that it has been used.
        bool Paid(SceneObject o, GameState state) { XmlNode l = Find(o.Config, "PAL4_GameObject-machine-tasks"); int shows = 0; if (l != null) foreach (XmlNode x in l.Children) { if ((int)x.Float("PAL4_GOMTask_type", -1) != 15 || x.Float("PAL4_GOMTask_active_object_ctrl") == 0) continue; if (state.Get(Key("object", x.Text("PAL4_GOMTask_active_object_name")), 0) == 0) return false; shows++; } return shows > 0; }
        static bool Goods(SceneObject o) { if (o.Type == 7) return true; if (o.Type != 5) return false; XmlNode l = Find(o.Config, "PAL4_GameObject-machine-tasks"); if (l != null) foreach (XmlNode x in l.Children) { int k = (int)x.Float("PAL4_GOMTask_type", x.Float("CSTR_GOMTask_type", -1)); if (k >= 7 && k <= 9) return true; } return false; }
        /// Nothing is drawn of a sound, nor of the mark of a shop (9): that one is only an icon on the small map.
        static bool Marker(SceneObject o) => o.Type == 3 || o.Type == 9 || o.Model.Equals("MC", StringComparison.OrdinalIgnoreCase) || o.Model.Equals("ZZA", StringComparison.OrdinalIgnoreCase);

        /// How long a step of loading may hold one picture: behind the loading screen nobody sees it wait.
        public float Slice => Done ? 0.012f : 0.045f; Task<Parsed> _parse; float _began; readonly System.Text.StringBuilder _laps = new System.Text.StringBuilder(); /* what took how long, for the log */ public string Laps => _laps.ToString();
        internal void Lap(string what) { float now = Time.realtimeSinceStartup; _laps.Append(what).Append(' ').Append(Mathf.RoundToInt((now - _began) * 1000)).Append("  "); }
        /// Starts to read; what needs the main thread comes with Load.
        public void Begin(string world, string scene, string variant, GameState state) { World = world; Scene = scene; Variant = variant; State = state; name = world + "/" + variant; _began = Time.realtimeSinceStartup; _parse = Task.Run(() => Parse(state)); }
        /// Comes to its end whatever happens: somebody waits behind the loading screen.
        public IEnumerator Load(string world, string scene, string variant, GameState state) => Careful.Run("place", Build(world, scene, variant, state), x => { Debug.LogException(x); Error = x.Message; Broken = true; Done = true; });
        /// A single thing or person, and whatever only belongs to the looks, is left out when it fails.
        void Try(string what, Action a) { try { Careful.Trip(what); a(); } catch (Exception x) { LeaveOut(what, x); } }
        void LeaveOut(string what, Exception x) { Missing.Add(what); Debug.LogError($"[scene] {World}/{Scene}: {what} is left out: {x}"); }
        IEnumerator Guard(string what, IEnumerator e, Action back = null) => Careful.Run(what, e, x => { LeaveOut(what, x); if (back != null) Try(what + ", the way back", back); });
        IEnumerator Build(string world, string scene, string variant, GameState state)
        {
            if (_parse == null) Begin(world, scene, variant, state); Task<Parsed> task = _parse; while (!task.IsCompleted) { Progress = Mathf.Min(0.6f, Progress + Time.unscaledDeltaTime * 0.3f); yield return null; }
            if (task.IsFaulted) { Error = task.Exception.GetBaseException().Message; Done = true; yield break; } Parsed p = task.Result; Progress = 0.6f; Lap("read");
            Fog = p.Fog; if (p.Light != null && p.Light.Length >= 16) { var r = new ByteReader(p.Light); float a = r.F32(), b = r.F32(), c = r.F32(), d = r.F32(); Look = new SceneLook { Saturation = new Vector4(a, b, c, d) }; }
            Solid = p.Solid; Batch.Create(p.World, "world", transform, WorldCpk, Dir, Render.Kind.World, Look, null, p.WorldUv); Lap("world"); yield return null;
            var layerObjects = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in p.Layers)
            {
                GameObject lo = Batch.Create(l.batches, l.kind, transform, WorldCpk, Dir, l.kind == "sky" ? Render.Kind.Sky : l.kind == "water" ? Render.Kind.Water : Render.Kind.Layer, Look, null, l.uv);
                /* curtains and open walls that are one sheet are seen from both sides */ if (l.kind == "clipNA") foreach (Renderer sheet in lo.GetComponentsInChildren<Renderer>(true)) if (sheet.sharedMaterial.HasProperty("_Cull")) sheet.sharedMaterial.SetFloat("_Cull", 0);
                layerObjects[l.clump] = lo; yield return null;
            }
            if (p.Sequences.Count > 0) Try("pictures", () =>
            {
                SequenceAnimator seqAnim = null;
                foreach (SeqInfo seq in p.Sequences)
                {
                    if (!layerObjects.TryGetValue(seq.Clump, out GameObject lo) || lo == null) continue;
                    string sub = string.IsNullOrEmpty(seq.Dir) ? Dir : Dir + seq.Dir.Trim('\\', '/') + "\\";
                    List<string> frameNames = SequenceNames(WorldCpk, Dir, seq);
                    var frames = new List<Texture2D>();
                    foreach (string fn in frameNames) { LoadedTexture lt = Textures.Get(WorldCpk, sub, fn); if (lt != null && lt.Texture != null) frames.Add(lt.Texture); }
                    if (frames.Count < 2) continue;
                    var mats = new List<Material>(); var wfs = new List<WaterFace>();
                    foreach (Renderer mr in lo.GetComponentsInChildren<Renderer>(true))
                    {
                        WaterFace wf = mr.GetComponent<WaterFace>(); Material m = wf != null ? wf.Plain : mr.sharedMaterial;
                        if (wf != null && !wfs.Contains(wf)) wfs.Add(wf);
                        if (m != null && !mats.Contains(m)) mats.Add(m);
                    }
                    if (mats.Count == 0 && wfs.Count == 0) continue;
                    if (seqAnim == null) seqAnim = gameObject.AddComponent<SequenceAnimator>();
                    seqAnim.Add(mats, frames, seq.Fps, wfs);
                }
            });
            Progress = 0.75f; Lap("layers"); yield return null;
            Floor.Add(p.Floor); Wall.Add(p.Wall); _objectRoot = Child("objects"); _npcRoot = Child("characters");
            foreach (SceneEvent e in p.Events) { var v = new SceneEventView { Data = e }; v.Shape.Add(e.Clump); Events.Add(v); }
            var builtModels = new Dictionary<string, List<Batch.Piece>>();
            foreach (SceneObject o in p.Objects) try
            {
                Careful.Trip("thing");
                /* What the original keeps of a place that is left: things and monsters that are marked for it. People, areas and everything else are as in the files again, and the script of the place puts them right. The third flag says whether a thing can be used; the second is only for the walls. */
                bool store = o.Config.Float("PAL4-GameObject-object-store", 1) != 0 || Goods(o) || Pays(o); var v = new SceneObjectView { Data = o, Visible = (store ? state.Get(Key("object", o.Name), (int)o.Flags[0]) : (int)o.Flags[0]) != 0, Research = o.Flags[2] != 0, High = o.Config.Float("PAL4_GameObject-object-height-limit", 1) != 0, Range = BitConverter.ToSingle(BitConverter.GetBytes(o.Flags[3]), 0), /* some candles have the mark of a save point too, but nobody can touch them */ Saver = IsSaver(o) && o.Flags[2] != 0, Made = (int)o.Config.Float("PAL4-GameObject-object-research-num", 1), Store = store }; /* the second flag: doors, barriers, traps and tables stand in the way, whatever kind of thing they are; a cage that somebody has to walk into does not. Only effects never do */ v.Solid = o.Type != 8 && o.Flags[1] != 0; v.Barrier = o.Config.Float("PAL4-GameObject-object-camera-collide") != 0; v.Always = o.Config.Float("PAL4-GameObject-object-clip", 1) == 0; v.Hidden = o.Config.Float("PAL4-GameObject-object-hide") != 0; if (v.Barrier) _barriers.Add(v); v.Uses = v.Store ? state.Get(Key("uses", o.Name), v.Made) : v.Made; if (v.Uses > 0 && Pays(o) && Paid(o, state)) v.Uses = 0; Objects.Add(v); if (o.Type == 8) { v.Seat = new GameObject(o.Name + " place").transform; v.Seat.SetParent(_objectRoot, false); v.Seat.SetPositionAndRotation(Space.V(o.Position), Space.Euler(o.Rotation)); v.Seat.localScale = Vector3.one * o.Scale; } if (v.Visible) ShowEffect(v); if (Marker(o)) continue; string mk = ModelKey(o); var m = p.Models[mk]; if (m.batches.Count == 0) continue;
                /* only the signs of light on the ground shine; flags, curtains and boats move as well and are solid things */ Render.Kind kind = o.Type == 6 && o.Model.StartsWith("OT0", StringComparison.OrdinalIgnoreCase) ? Render.Kind.Glow : Render.Kind.Object; string ck = mk + "|" + o.Variant.ToLowerInvariant() + "|" + (int)kind;
                if (!builtModels.TryGetValue(ck, out List<Batch.Piece> pieces)) { LoadedTexture other = o.Variant.Length > 0 ? Textures.Get(m.cpk, m.dir, o.Variant) : null; pieces = Batch.Prepare(m.batches, m.cpk, m.dir, kind, Look, other); if (kind == Render.Kind.Object) Gloss.On(pieces, m.cpk, m.dir, o.Model, o.Variant); if (Render.IsMark(o.Model)) foreach (Batch.Piece q in pieces) Render.Plain(q.Material); builtModels[ck] = pieces; }
                v.Object = Batch.Instantiate(pieces, o.Name, v.Seat != null ? v.Seat : _objectRoot, m.uv); v.Object.transform.SetPositionAndRotation(Space.V(o.Position), Space.Euler(o.Rotation)); v.Object.transform.localScale = Vector3.one * (v.Seat != null ? 1 : o.Scale); if (kind == Render.Kind.Glow) { Shines = true; foreach (Renderer x in v.Object.GetComponentsInChildren<Renderer>(true)) GlareFeature.Join(x); } if (o.Type == 6) Sign(v); if (o.Type == 8) foreach (Renderer x in v.Object.GetComponentsInChildren<Renderer>(true)) x.forceRenderingOff = true; /* an effect has a body only for the pointer to lie on; the game never draws it */ v.Object.SetActive(v.Visible);
            }
            catch (Exception x) { LeaveOut("the thing " + o.Name, x); }
            foreach (SceneObjectView v in Objects) Try("machine", () => { if (Machine.Has(v.Data)) v.Machine = new Machine(this, v); });
            Progress = 0.85f; Lap("things"); yield return null; float slice = Time.realtimeSinceStartup;
            foreach (SceneNpc n in p.Npcs)
            {
                try { Careful.Trip("person"); var v = new SceneNpcView { Data = n, Name = n.Name, Visible = n.Flags[0] != 0, Talk = n.Flags[1] != 0, Range = BitConverter.ToSingle(BitConverter.GetBytes(n.Flags[2]), 0), Position = Space.V(n.Position), Yaw = n.Rotation.Y }; Npcs.Add(v); if (v.Visible) Show(v); } catch (Exception x) { LeaveOut("the person " + n.Name, x); }
                if (Time.realtimeSinceStartup - slice > Slice) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            Try("patrols", () => BindNpcPatrols(p.Paths));
            foreach (SceneMonster m in p.Monsters)
            {
                try { Careful.Trip("monster"); XmlNode q = m.Cache; bool store = q.Float("PAL4_MST_NEED_STORAGE") > 0; var v = new SceneMonsterView { Data = m, Store = store, Visible = (store ? state.Get(Key("monster", m.Name), (int)m.Fields[0]) : (int)m.Fields[0]) != 0, Home = Space.V(m.Position), Speed = q.Float("AAB_MST_ESSBEH_max_pursuit_speed", 50), Script = q.Text("AAB_MST_ESSBEH_script_func") }; Monsters.Add(v); if (v.Visible) Show(v); } catch (Exception x) { LeaveOut("the monster " + m.Name, x); } if (Time.realtimeSinceStartup - slice > Slice) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            Wild = new Hunting(this); Try("hunting", () => Wild.Bind(p.Paths));
            Lap("people"); Waters.AddRange(GetComponentsInChildren<WaterFace>(true)); foreach (FlowFace f in GetComponentsInChildren<FlowFace>(true)) if (f.Speed > 0.02f && f.Size.x > 0) Flows.Add(f); Try("fires", () => { foreach (SceneObjectView v in Objects) { string fx = EffectOf(v.Data); if (fx.Length > 0 && Flame.Of(fx, out Color c)) Fires.Add(new Flame { Source = v, Color = c }); } Shadows(Visuals.Fire); });
            /* What the packs add. The trees need only the meshes as they were read, so they start as soon as the ground has been copied; everything that lies on the ground waits for its new shape. */
            Shaped = gameObject.AddComponent<SceneShape>(); Trees = gameObject.AddComponent<SceneTrees>(); Wind = gameObject.AddComponent<SceneWind>(); Surfaces = gameObject.AddComponent<SceneSurfaces>(); Sun = gameObject.AddComponent<SceneSun>(); Life = gameObject.AddComponent<SceneLife>(); Plants = gameObject.AddComponent<ScenePlants>(); Scatter = gameObject.AddComponent<SceneScatter>(); Clouds = gameObject.AddComponent<SceneClouds>(); Prints = gameObject.AddComponent<ScenePrints>(); Fluid = gameObject.AddComponent<SceneFluid>();
            Beside("green", Green()); yield return Guard("shape", Shaped.Run(this, _ => { }), Shaped.Back); _shaped = true; Lap("shape"); Progress = 0.92f; Beside("sun", Sun.Begin(this)); Try("scatter", () => Scatter.Look(this)); Beside("plants", Plants.Look(this)); Beside("fluid", Fluid.Look(this));
            /* one can play without them */ float waited = 0; while (Jobs > 0 && waited < Patience) { waited += Mathf.Min(0.1f, Time.unscaledDeltaTime); yield return null; } if (Jobs > 0) { Missing.Add("late"); Debug.LogWarning($"[scene] {World}/{Scene}: {Jobs} packs are not ready after {waited:0} s, it begins without them"); }
            Try("life", () => Life.Look(this)); Lap("packs"); Progress = 1; Done = true; Try("prints", () => Prints.Begin(this));
        }
        /* how long the looks of a place may keep the player waiting */ internal static float Patience = 60; bool _shaped; internal void Beside(string what, IEnumerator e) { Jobs++; StartCoroutine(Counted(Guard(what, e))); } IEnumerator Counted(IEnumerator e) { yield return e; Jobs--; }
        /// The trees, what moves in the wind, how the surfaces look, the sky: one after the other, for each looks at what the one before has done.
        IEnumerator Green()
        {
            while (!Shaped.Copied && !_shaped) yield return null; yield return Guard("trees", Trees.Run(this, _ => { }), Trees.Back); Lap("trees"); /* no plant that moves is part of a rock that gets another shape */ yield return Guard("wind", Wind.Look(this)); Lap("wind"); while (!_shaped) yield return null; Try("surfaces", () => Surfaces.Look(this)); yield return Guard("clouds", Clouds.Look(this)); Lap("clouds");
        }
        /// What hangs or stands around a place and is not part of the walls: banners, leaves, things.
        public Collision Hanging(Vector3 at, float reach)
        {
            var c = new Collision(32); var box = new Bounds(at, Vector3.one * reach * 2);
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>()) { Transform t = r.transform; string of = t.parent == null ? "" : t.parent.name; if (of == "world" || of == "sky" || of == "water" || !r.enabled || r.forceRenderingOff || !r.bounds.Intersects(box)) continue; MeshFilter f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue; Vector3[] v = f.sharedMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = t.TransformPoint(v[i]); int[] n = f.sharedMesh.triangles; for (int i = 0; i + 2 < n.Length; i += 3) { Vector3 a = v[n[i]], b = v[n[i + 1]], d = v[n[i + 2]]; if (box.Intersects(new Bounds { min = Vector3.Min(a, Vector3.Min(b, d)), max = Vector3.Max(a, Vector3.Max(b, d)) })) c.Add(a, b, d); } }
            return c;
        }
        // ---- fires throw shadows: the four nearest have a light
        readonly Light[] _lights = new Light[4]; readonly Flame[] _lit = new Flame[4]; readonly float[] _glow = new float[4]; readonly List<Flame> _nearFires = new List<Flame>(); float _again; bool _shadowsDirty = true; public int Burning { get; private set; } const float Reach = 330; static readonly int FireReachId = Shader.PropertyToID("_FireReach");
        /// For the tests: the time of the flames, and which of them have a light now.
        internal static float? FlameTime; internal const float FireReach = Reach; internal IEnumerable<(Flame flame, Light light, float glow)> Lit() { for (int i = 0; i < 4; i++) if (_lit[i] != null && _glow[i] > 0 && _lights[i] != null && _lights[i].enabled) yield return (_lit[i], _lights[i], _glow[i]); }
        /// People and things stand in the way of the light; the ground and the walls have theirs painted on.
        public void Shadows(bool on)
        {
            _shadowsDirty = true;
            if ((!on || Fires.Count == 0) && !Sunny)
            {
                foreach (SceneNpcView v in Npcs) if (v.CastsShadow) SetCaster(v.Actor?.gameObject, ref v.Renderers, ref v.BaseMats, ref v.CastsShadow, false);
                foreach (SceneMonsterView v in Monsters) if (v.CastsShadow) SetCaster(v.Actor?.gameObject, ref v.Renderers, ref v.BaseMats, ref v.CastsShadow, false);
                foreach (SceneObjectView v in Objects) if (v.CastsShadow) SetCaster(v.Object, ref v.Renderers, ref v.BaseMats, ref v.CastsShadow, false);
                Main.Instance?.PlayerShadows(UnityEngine.Rendering.ShadowCastingMode.Off);
            }
        }
        static void SetCaster(GameObject o, ref Renderer[] cache, ref Material[][] baseMats, ref bool was, bool on)
        {
            if (was == on) return; was = on; if (o == null) return;
            if (cache == null) CacheRenderers(o, out cache, out baseMats);
            var mode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < cache.Length; i++) { Renderer r = cache[i]; if (r == null) continue; Material m = r.sharedMaterial; if (m != null && m.shader.name == "Pal4/Scene" && Render.Solid(m)) r.shadowCastingMode = mode; }
        }
        bool NearActiveFire(Vector3 p, float rangeSq)
        {
            for (int i = 0; i < 4; i++) { Flame f = _lit[i]; if (f != null && _glow[i] > 0 && (f.At - p).sqrMagnitude <= rangeSq) return true; }
            return false;
        }
        /// Whatever a light is in, or as good as in, would throw a shadow of enormous size that swings about with the smallest movement: a sword that burns gets none from its own light, and while somebody stands in a flame it throws none.
        readonly HashSet<SceneObjectView> _burning = new HashSet<SceneObjectView>(); void FindBurning()
        {
            _burning.Clear(); foreach (Flame f in _lit) if (f != null) { f.Inside = false; Vector3 at = f.At; foreach (SceneObjectView v in Objects) if (v.Visible && v.Data.Type != 8 && v.Object != null && v.Near(at, 10, out _)) { if (v.Renderers == null) CacheRenderers(v.Object, out v.Renderers, out v.BaseMats); float top = float.MinValue; foreach (Renderer r in v.Renderers) if (r != null) top = Mathf.Max(top, r.bounds.max.y); /* what only carries the flame stands below it */ if (at.y < top - 4) { f.Inside = true; _burning.Add(v); } } }
        }
        float Casting(Flame f)
        {
            /* the sun needs the shadow of that thing, so the flame has to do without all of them; elsewhere only the thing is left out */ if (f.Inside && Sunny) return 0; Vector3 at = f.At; float near = 1000000; void Body(Actor a) { if (a == null || !a.Visible || !a.isActiveAndEnabled) return; Vector3 d = at - a.transform.position; if (d.y > 0) d.y = Mathf.Max(0, d.y - a.Height); near = Mathf.Min(near, d.sqrMagnitude); }
            foreach (SceneNpcView v in Npcs) if (v.Visible) Body(v.Actor); foreach (SceneMonsterView v in Monsters) if (v.Visible) Body(v.Actor); for (int i = 0; i < 4; i++) Body(Main.Instance?.PlayerNow(i)); return Mathf.SmoothStep(0, 1, (Mathf.Sqrt(near) - 14) / 18);
        }
        void UpdateFireCasters(bool on)
        {
            const float pad = Reach + 140, padSq = pad * pad;
            foreach (SceneNpcView v in Npcs) { bool want = v.Visible && !v.Far && v.Actor != null && (Sunny || on && NearActiveFire(v.Actor.transform.position, padSq)); SetCaster(v.Actor?.gameObject, ref v.Renderers, ref v.BaseMats, ref v.CastsShadow, want); }
            foreach (SceneMonsterView v in Monsters) { bool want = v.Visible && !v.Far && v.Actor != null && (Sunny || on && NearActiveFire(v.Actor.transform.position, padSq)); SetCaster(v.Actor?.gameObject, ref v.Renderers, ref v.BaseMats, ref v.CastsShadow, want); }
            foreach (SceneObjectView v in Objects) { bool want = v.Visible && !v.Far && v.Object != null && v.Data.Type != 8 && (Sunny || on && !_burning.Contains(v) && NearActiveFire(Center(v), padSq)); SetCaster(v.Object, ref v.Renderers, ref v.BaseMats, ref v.CastsShadow, want); }
            Main.Instance?.PlayerShadows(on || Sunny ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off);
        }
        public void Burn(bool on, Vector3 near)
        {
            bool sun = Done && (Sunny != _wasSunny || Sunny && (_shadowsDirty || Time.unscaledTime > _sunAgain)); if (sun) { _wasSunny = Sunny; _sunAgain = Time.unscaledTime + 0.25f; } if (Fires.Count == 0) { Burning = 0; if (sun) { _shadowsDirty = false; UpdateFireCasters(false); } return; } on &= Done; bool refreshed = false;
            if (on && (Time.unscaledTime > _again || _shadowsDirty))
            {
                _again = Time.unscaledTime + 0.25f; refreshed = true; _nearFires.Clear();
                foreach (Flame f in Fires) if (f.Source.Visible && (f.At - near).sqrMagnitude < 1100 * 1100) _nearFires.Add(f);
                _nearFires.Sort((a, b) => (a.At - near).sqrMagnitude.CompareTo((b.At - near).sqrMagnitude)); if (_nearFires.Count > 4) _nearFires.RemoveRange(4, _nearFires.Count - 4);
                for (int i = 0; i < 4; i++) if (_lit[i] != null && !_nearFires.Contains(_lit[i]) && _glow[i] <= 0) _lit[i] = null;
                foreach (Flame f in _nearFires) if (Array.IndexOf(_lit, f) < 0) { int k = Array.IndexOf(_lit, null); if (k >= 0) { _lit[k] = f; _glow[k] = 0; } }
                foreach (Flame f in Fires) f.Wanted = _nearFires.Contains(f); FindBurning();
            }
            Shader.SetGlobalVector(FireReachId, new Vector4(Reach, 0)); int prevBurning = Burning; Burning = 0;
            for (int i = 0; i < 4; i++)
            {
                Flame f = _lit[i]; _glow[i] = Mathf.MoveTowards(_glow[i], on && f != null && f.Wanted && f.Source.Visible ? 1 : 0, Time.deltaTime * 2.5f); bool lit = f != null && _glow[i] > 0; if (!lit) { if (_lights[i] != null) _lights[i].enabled = false; continue; } Light o = _lights[i]; if (o == null) { o = _lights[i] = new GameObject("fire light").AddComponent<Light>(); o.transform.SetParent(transform, false); o.type = LightType.Point; o.range = Reach; o.shadows = LightShadows.Soft; o.shadowNearPlane = 4; o.shadowStrength = 1; o.renderMode = LightRenderMode.ForcePixel; o.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow; }
                float t = (FlameTime ?? Time.time) * 7 + i * 13; o.enabled = true; /* the light stands still, only its strength flickers: each little step of it would throw the shadow of what is close far about */ o.transform.position = f.At; float casts = Casting(f); f.Casts = f.Casts < 0 || _glow[i] < 0.1f ? casts : Mathf.MoveTowards(f.Casts, casts, Time.deltaTime * 4); o.shadowStrength = f.Casts; o.shadows = f.Casts > 0.01f ? LightShadows.Soft : LightShadows.None; o.color = f.Color; o.intensity = _glow[i] * (0.88f + 0.24f * Mathf.PerlinNoise(t, 3)); Burning++;
            }
            if (sun || refreshed || _shadowsDirty || (prevBurning > 0) != (Burning > 0)) { _shadowsDirty = false; UpdateFireCasters(on && Burning > 0); }
        }
        /// "Scene distance" of the system page, with the two numbers of the original: people, things and effects further away than this are left out, and over the last fifty units they fade. It counts in scenes of the story too, unless the script lets everything be seen (until the next place is entered).
        public static float Sight => Options.Near ? 1200 : 1800; const float Band = 50; public bool Endless; void LateUpdate()
        {
            if (!Done || Main.Instance == null) return; Wild?.Wait(); float most = Sight, inner = most - Band, innerSq = inner * inner, outerSq = most * most; Vector3 eye = Main.Instance.Rig.Camera.transform.position;
            float Lost(Vector3 at) { if (Endless) return 0; float dSq = (at - eye).sqrMagnitude; if (dSq <= innerSq) return 0; if (dSq >= outerSq) return 1; return (Mathf.Sqrt(dSq) - inner) * (1f / Band); }
            foreach (SceneNpcView v in Npcs) if (v.Actor != null && v.Visible) { Veil(v.Actor.gameObject, ref v.Renderers, ref v.BaseMats, ref v.Away, Lost(v.Actor.transform.position + Vector3.up * v.Actor.Height * 0.5f)); v.Actor.Culled = v.Far; }
            foreach (SceneMonsterView v in Monsters) if (v.Actor != null && v.Visible) { Veil(v.Actor.gameObject, ref v.Renderers, ref v.BaseMats, ref v.Away, Lost(v.Actor.transform.position + Vector3.up * v.Actor.Height * 0.5f)); v.Actor.Culled = v.Far; }
            foreach (SceneObjectView v in Objects) { if (v.Going != 0) { v.Gone = Mathf.Clamp01(Main.Instance.Story.Skipping ? v.Going > 0 ? 1 : 0 : v.Gone + v.Going * Time.deltaTime); if (v.Going > 0 && v.Gone >= 1) SetObject(v.Data.Name, false); else if (v.Going < 0 && v.Gone <= 0) v.Going = 0; } if (v.Coming > 0) v.Coming = Mathf.Max(0, v.Coming - Time.deltaTime / 1.5f); if (v.Object != null && v.Visible && v.Data.Type != 8) Veil(v.Object, ref v.Renderers, ref v.BaseMats, ref v.Away, Mathf.Max(v.Coming, Mathf.Max(v.Gone, v.Always ? 0 : Lost(Center(v))))); if (v.Effect != null) { bool on = v.Visible && (v.Always ? 0 : Lost(v.Effect.transform.position)) < 1; if (v.Effect.gameObject.activeSelf != on) v.Effect.gameObject.SetActive(on); } }
        }
        static MaterialPropertyBlock _veil; static readonly int AwayId = Shader.PropertyToID("_Away");
        internal static void CacheRenderers(GameObject o, out Renderer[] list, out Material[][] mats) { list = o.GetComponentsInChildren<Renderer>(true); mats = new Material[list.Length][]; for (int i = 0; i < list.Length; i++) mats[i] = list[i].sharedMaterials; }
        static void Veil(GameObject o, ref Renderer[] cache, ref Material[][] baseMats, ref float was, float now)
        {
            bool gone = now >= 1, clear = now <= 0; if (gone == was >= 1 && clear == was <= 0 && Mathf.Abs(now - was) < 0.02f) return;
            bool wasFading = was > 0 && was < 1, fading = !gone && !clear; was = now;
            if (cache == null) CacheRenderers(o, out cache, out baseMats);
            if (_veil == null) _veil = new MaterialPropertyBlock(); if (fading) _veil.SetFloat(AwayId, now);
            for (int i = 0; i < cache.Length; i++)
            {
                Renderer r = cache[i]; if (r == null) continue;
                r.forceRenderingOff = gone;
                if (fading != wasFading && baseMats != null && i < baseMats.Length && baseMats[i] != null)
                {
                    Material[] orig = baseMats[i];
                    bool valid = true; for (int k = 0; k < orig.Length; k++) if (orig[k] == null) { valid = false; break; }
                    if (valid)
                    {
                        if (fading) { var swapped = new Material[orig.Length]; for (int k = 0; k < orig.Length; k++) swapped[k] = Render.FadeOf(orig[k]); r.sharedMaterials = swapped; }
                        else r.sharedMaterials = orig;
                    }
                }
                r.SetPropertyBlock(fading ? _veil : null);
            }
        }
        static Vector3 Center(SceneObjectView v)
        {
            if (v.Middle.HasValue) return v.Object.transform.TransformPoint(v.Middle.Value);
            if (v.Renderers == null) CacheRenderers(v.Object, out v.Renderers, out v.BaseMats);
            Renderer r = v.Renderers.Length > 0 ? v.Renderers[0] : null;
            if (r == null) { v.Middle = Vector3.zero; v.BoundRadius = 30; }
            else { Bounds b = r.bounds; for (int i = 1; i < v.Renderers.Length; i++) if (v.Renderers[i] != null) b.Encapsulate(v.Renderers[i].bounds); v.Middle = v.Object.transform.InverseTransformPoint(b.center); v.BoundRadius = b.extents.magnitude + 10; }
            return v.Object.transform.TransformPoint(v.Middle.Value);
        }
        void ShowEffect(SceneObjectView v)
        {
            /* each time it is shown it begins anew, as in the original; one that is over only waits to be taken away */ if (v.Effect != null) { GameObject old = v.Effect.gameObject; if (!v.Visible || !v.Effect.Finished) { old.SetActive(false); old.SetActive(v.Visible); return; } Destroy(old); v.Effect = null; } string fx = EffectOf(v.Data); if (!v.Visible || fx.Length == 0) return; int times = (int)Find(v.Data.Config, "PAL4_GameObject-effect").Float("PAL4_GameObject-effect-times");
            v.Effect = EffectView.Create(fx, v.Seat, v.Seat.position, v.Seat.rotation, 1, Mathf.Max(0, times));
        }
        /// giNpcCreate: a character that exists only while the scene is loaded.
        public SceneNpcView AddNpc(string n, string resource, Vector3 p) { SceneNpcView v = Npc(n); if (v != null) return v; v = new SceneNpcView { Data = new SceneNpc { Name = n, Resource = resource, Script = "", Behavior = new XmlNode(), Cache = new XmlNode() }, Name = n, Extra = true, Visible = true, Position = p }; Npcs.Add(v); Show(v); return v; }
        public void RemoveNpc(string n) { SceneNpcView v = Npc(n); if (v == null || !v.Extra) return; if (v.Actor != null) Destroy(v.Actor.gameObject); Npcs.Remove(v); }
        Transform Child(string n) { var o = new GameObject(n); o.transform.SetParent(transform, false); return o.transform; }
        public string Key(string kind, string n) => $"{World}/{Variant}/{kind}/{n}".ToLowerInvariant();
        /// Characters are built the first time they are shown.
        public void Show(SceneNpcView v)
        {
            if (v.Actor == null) { v.Actor = Actor.Create(v.Data.Resource, _npcRoot, v.Name); v.Actor.MaterialsChanged += () => { v.Renderers = null; v.BaseMats = null; v.Away = 0; }; v.Actor.Place(v.Position, v.Yaw); string idle = v.Data.DefaultAction; if (idle.Length > 0) v.Actor.Begin(idle); v.Actor.Ground = p => Ground(p); v.Actor.Stage = () => this; v.Actor.Stance.Anew(); Actor who = v.Actor; who.Foot = left => Prints?.Step(who, left); Aura(v.Actor); if (Done && Visuals.Fire) Shadows(true); }
            v.Actor.Visible = v.Visible;
        }
        /// Great spirits carry an effect with the name of their model at their feet, in the story as well as in a battle.
        static void Aura(Actor a) { string own = a.Model?.Id ?? ""; if (own.Length == 0 || EffectView.Document(own) == null) return; Transform t = a.Hook("hook_ef_bottom") ?? a.transform; EffectView e = EffectView.Create(own, t, t.position, t.rotation, 1); if (e != null) e.name = "aura"; }
        void Show(SceneMonsterView v)
        {
            if (v.Actor == null) { v.Actor = Actor.Create(v.Data.Resource, _npcRoot, v.Data.Name); v.Actor.Ground = p => Ground(p); v.Actor.Stage = () => this; Vector3 at = v.Home; float? g = Ground(at); if (g.HasValue) at.y = g.Value; v.Home = at; v.Actor.Place(at, v.Data.Rotation.Y); } v.Actor.Visible = v.Visible;
        }
        public SceneMonsterView Monster(string n) { foreach (SceneMonsterView v in Monsters) if (v.Data.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        /// Kept for the next visit only when the monster is marked for it; any other is there again when the scene is entered again.
        public void SetMonster(string n, bool on) { SceneMonsterView v = Monster(n); if (v == null) return; v.Visible = on; if (!on) { v.Patrol?.Suspend(); if (v.Mode != Chase.None || v.Held > 0) Wild.Reset(v); } if (v.Store) State.Set(Key("monster", n), on ? 1 : 0); if (on || v.Actor != null) Show(v); }
        /// What the monsters of the field do by themselves and to the leader.
        public Hunting Wild { get; private set; }
        public SceneNpcView Npc(string n) { foreach (SceneNpcView v in Npcs) if (v.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        public SceneObjectView Object(string n) { foreach (SceneObjectView v in Objects) if (v.Data.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        public SceneEventView Event(string n) { foreach (SceneEventView v in Events) if (v.Data.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        public void SetNpc(string n, bool on) { SceneNpcView v = Npc(n); if (v == null) return; v.Visible = on; if (!on) v.Patrol?.Suspend(); if (on || v.Actor != null) Show(v); }
        public void PauseNpcBehavior(string n) => Npc(n)?.Patrol?.Pause();
        public void ResumeNpcBehavior(string n) => Npc(n)?.Patrol?.Resume();
        /// Lets the walking rules of the core move a figure of this scene, a person or a monster.
        internal sealed class PatrolBridge : INpcPatrolActor
        {
            readonly SceneView _scene; readonly Func<Actor> _who; readonly Func<bool> _shown; readonly Action<Vector3> _moved; Actor A => _who();
            public PatrolBridge(SceneView scene, string name, Func<Actor> who, Func<bool> shown, Action<Vector3> moved) { _scene = scene; Name = name; _who = who; _shown = shown; _moved = moved; }
            public string Name { get; }
            public float Radius => A != null ? A.Radius : 15f;
            public bool Visible => _shown() && A != null && A.Visible;
            public bool ScriptBusy => A == null || A.Moving || A.Turning || A.Playing;
            public void GetTransform(out Vec3 right, out Vec3 up, out Vec3 forward, out Vec3 position)
            {
                double rad = A.Yaw * (Math.PI / 180.0);
                float sx = (float)Math.Sin(rad), cz = (float)Math.Cos(rad);
                forward = new Vec3(sx, 0, cz); up = new Vec3(0, 1, 0); right = new Vec3(cz, 0, -sx);
                position = Space.Back(A.transform.position);
            }
            public bool AdjustFloor(ref Vec3 position, float above, float below)
            {
                if (!_scene.Floor.Floor(Space.V(position), above, below, out float y)) return false;
                position.Y = y; return true;
            }
            public void ApplyOrientation(float yawDegrees, Vec3 position) { Vector3 u = Space.V(position); _moved?.Invoke(u); A.transform.position = u; A.Face(yawDegrees); }
            public bool SelectAction(string action, float blendSeconds = 0.2f) { if (A == null || !A.Play(action, 0, blendSeconds)) return false; A.ClearActionCompleted(); return true; }
            public float ActionTime => A == null ? 0f : A.ActionTime;
            public void SeekActionTime(float time) => A?.SeekAction(time);
            public bool ActionCompleted => A != null && A.ActionDone > 0;
        }
        void BindNpcPatrols(List<ScenePath> paths)
        {
            _patrolOrder.Clear();
            PatrolWorld = new NpcPatrolWorld(paths);
            foreach (SceneNpcView v in Npcs)
            {
                NpcBehaviorGroup group = NpcBehaviorGroup.Parse(v.Data.Behavior);
                if (group == null) continue;
                v.Patrol = new NpcPatrolAgent(PatrolWorld, group, new PatrolBridge(this, v.Name, () => v.Actor, () => v.Visible, u => v.Position = u));
                _patrolOrder.Add(v);
            }
            _patrolOrder.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        }
        /// giOBJBlendIn, giOBJBlendOut: a thing appears or goes within so many seconds; it counts as there until it is gone. Tells when that is over.
        public Func<bool> FadeObject(string n, bool into, float seconds)
        {
            SceneObjectView v = Object(n); if (v == null) return null; bool was = v.Visible; if (seconds <= 0.02f || Main.Instance.Story.Skipping || !Done || !into && !was) { SetObject(n, into); return null; }
            if (into) SetObject(n, true); else if (v.Store) State.Set(Key("object", n), 0); v.Gone = into ? 1 : 0; v.Going = (into ? -1 : 1) / seconds; return () => v.Going == 0;
        }
        public void SetObject(string n, bool on, bool keep = true) { SceneObjectView v = Object(n); if (v == null) return; bool was = v.Visible; v.Visible = on; v.Gone = v.Going = 0; if (keep && v.Store) State.Set(Key("object", n), on ? 1 : 0); if (v.Object != null) v.Object.SetActive(on && !v.Lent); ShowEffect(v); if (was != on && Done) v.Machine?.Shown(); }
        /// Machines that start by themselves. Called when the player is in the scene.
        public void Wake() { foreach (SceneObjectView v in Objects) if (v.Machine != null && v.Visible) v.Machine.Shown(); }
        /// Chests, doors, floats, traps and autonomous NPC patrols go on with what they are doing.
        public void Work(float dt)
        {
            for (int i = 0; i < Objects.Count; i++) Objects[i].Machine?.Tick(dt); Wild?.Work(dt);
            if (_patrolOrder.Count == 0 || PatrolWorld == null || dt <= 0) return;
            /* Bound steering step under high story speeds or hitches so OpenSteer never overshoots corners. */
            float left = Mathf.Min(dt, 0.25f);
            while (left > 0)
            {
                float step = Mathf.Min(left, 0.05f); left -= step;
                PatrolWorld.Advance(step);
                for (int i = 0; i < _patrolOrder.Count; i++) _patrolOrder[i].Patrol.Advance(step);
            }
        }
        void OnDestroy() { Wild?.Clear(); foreach (SceneObjectView v in Objects) v.Machine?.Halt(); foreach (SceneNpcView v in _patrolOrder) v.Patrol?.Suspend(); }
        /// A thing that a script moves gets a body with joints in place of the still one.
        public Actor Moving(string n)
        {
            SceneObjectView v = Object(n); return v == null || v.Object == null ? null : Body(v);
        }
        /// Signs at a door, at a way out and at a save point stay as they are turned in the scene file and play the movement that has the name of their model.
        void Sign(SceneObjectView v)
        {
            Renderer[] still = v.Object.GetComponentsInChildren<Renderer>(true); Actor a = Body(v); if (a == null) return; string clip = a.Model.Id.Substring(1); a.Idle = clip; if (!a.Play(clip)) Debug.LogWarning("sign without movement: " + clip); var l = new List<Material>(); foreach (Renderer r in still) l.Add(r.sharedMaterial); if (l.Count == 0) return; int k = 0;
            foreach (Renderer r in a.GetComponentsInChildren<Renderer>(true)) { Material[] m = r.sharedMaterials; for (int i = 0; i < m.Length; i++, k++) m[i] = l[Mathf.Min(k, l.Count - 1)]; r.sharedMaterials = m; }
        }
        internal Actor Body(SceneObjectView v)
        {
            Actor a = v.Object.GetComponentInChildren<Actor>(true); if (a != null) return a; string dir = v.Data.Model ?? ""; dir = dir.Substring(dir.LastIndexOf('\\') + 1); int dot = dir.LastIndexOf('.'); if (dot > 0) dir = dir.Substring(0, dot); if (dir.Length == 0 || !GameData.Has("palobject.cpk", $"{dir}\\{dir}.dff")) return null;
            a = Actor.Create("@" + dir, v.Object.transform, "moving"); if (a.Model == null) { Destroy(a.gameObject); return null; } foreach (Renderer r in v.Object.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(a.transform) && r.GetComponentInParent<EffectView>() == null) r.enabled = false;
            Skin(a, dir, v.Data.Variant); v.Away = 0; v.Renderers = null; v.BaseMats = null; return a;
        }
        /// Puts another picture of its folder on a thing.
        internal static void Skin(Actor a, string dir, string picture) { LoadedTexture other = string.IsNullOrEmpty(picture) ? null : Textures.Get("palobject.cpk", dir + "\\", picture); if (other != null) foreach (Renderer r in a.GetComponentsInChildren<Renderer>(true)) { Material[] m = r.sharedMaterials; for (int i = 0; i < m.Length; i++) m[i] = new Material(m[i]) { mainTexture = other.Texture }; r.sharedMaterials = m; } if (other != null) Gloss.On(a, dir, picture); }
        public void SetResearch(string n, bool on) { SceneObjectView v = Object(n); if (v == null) return; v.Research = on; }
        public void SetEvent(string n, bool on) { SceneEventView v = Event(n); if (v == null) return; v.Active = on; }
        public float? Ground(Vector3 p) => Footing(p, 30, 200, out float y) ? y : (float?)null;
        /// The highest ground between two heights: the floor of the scene, or a float or another moving thing.
        // ---- what the ground sounds like: its corners are painted, and every colour stands for a kind of ground
        static readonly Dictionary<uint, string> Grounds = new Dictionary<uint, string> { [0x99ccff] = "WF011", [0x003399] = "WF013", [0x0099ff] = "WF015", [0x969696] = "WF017", [0xcccc33] = "WF019", [0xffffff] = "WF021", [0x99ffff] = "WF023", [0x008080] = "WF037", [0xffcc99] = "WF039", [0xccffcc] = "WF041", [0xcc99ff] = "WF053", [0xff99cc] = "WF021", [0xff6633] = "WF039", [0xff00ff] = "WF021", [0x0000ff] = "WF017" };
        uint _tone; /// The sound of a step here, or null. A piece whose corners differ sounds like the one before.
        public string Step(Vector3 p) { uint t = Floor.Tone(p, 30, 200); if (t != 0) _tone = t & 0xffffff; return Grounds.TryGetValue(_tone, out string s) ? s : null; }
        /// What a step raises from the ground, told by its sound; most kinds of ground raise nothing else than a little dust.
        public static string Dust(string sound) { switch (sound) { case "WF011": case "WF013": case "WF015": case "WF017": case "WF023": return "foot_2"; case "WF037": case "WF041": return "foot_1"; case "WF021": case "WF039": return "foot_0"; default: return ""; } }
        // ---- what the eye of the camera cannot pass: the walls that are drawn, doors and lifts, and areas made for it
        readonly List<SceneObjectView> _barriers = new List<SceneObjectView>();
        /// How far a look gets, at most the limit. What stops it may be a thing: that has a back, and nobody should see it from there.
        public float Sees(Vector3 o, Vector3 d, float far, out bool thing)
        {
            float best = Solid.Ray(o, d, far); thing = false; foreach (SceneObjectView v in _barriers) { float k = v.Ray(o, d, best); if (k < best) { best = k; thing = true; } } foreach (SceneEventView e in Events) if (e.Active && e.Data.Type == 4) { float k = e.Shape.Ray(o, d, best); if (k < best) { best = k; thing = false; } } return best;
        }
        public bool Hides(Vector3 a, Vector3 b) { if (Solid.Blocks(a, b)) return true; Vector3 d = b - a; float m = d.magnitude; if (m > 0.01f) foreach (SceneObjectView v in _barriers) if (v.Ray(a, d / m, m) < m - 0.01f) return true; return false; }

        /// Something that is hidden shows itself when the leader comes near: three times as far as the figure is round, on the same floor. It is there from then on.
        public SceneObjectView Reveal(Vector3 at, float round)
        {
            foreach (SceneObjectView v in Objects)
            {
                if (!v.Hidden || v.Visible || !v.Research || v.Uses == 0) continue; Vector3 d = v.Position - at; float up = Mathf.Abs(d.y); d.y = 0; if (d.magnitude >= round * 3 || v.High && up >= round * 2) continue; SetObject(v.Data.Name, true); v.Coming = 1; Debug.Log($"[hidden] {v.Data.Name} shows itself"); return v;
            }
            return null;
        }
        public bool Footing(Vector3 p, float above, float below, out float y) { bool any = Floor.Floor(p, above, below, out y); foreach (SceneObjectView v in Objects) if (v.Machine != null && v.Machine.Floor(p, above, below, out float h) && (!any || h > y)) { any = true; y = h; } return any; }

        /// Free movement on the floor mesh. Walls and blocking events push the player back.
        /// The nearest place around that has room to walk away from, first of all one that can be seen from here.
        public Vector3? Escape(Vector3 from, float radius)
        {
            for (int blind = 0; blind < 2; blind++) for (float r = 40; r <= 900; r += r < 200 ? 20 : 50) for (int a = 0; a < 24; a++)
            {
                Vector3 q = from + Quaternion.Euler(0, a * 15, 0) * Vector3.forward * r; if (!Floor.Floor(q, 60, 200, out float y)) continue; q.y = y; Vector3 up = Vector3.up * radius * 1.8f; if (blind == 0 && Wall.Blocks(from + up, q + up) || Wall.Near(q + up, radius * 1.5f, out _)) continue;
                if (Roomy(q, radius)) return q;
            }
            return null;
        }
        // ---- ground that is closed all round
        static (int, int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / 30), Mathf.RoundToInt(p.y / 60), Mathf.RoundToInt(p.z / 30));
        /// Something that leads on from here: a way out, somebody to talk to, a thing to work. Chests, things to pick up and places to save lead nowhere.
        bool Leads(Vector3 p, float radius)
        {
            Vector3 c = p + Vector3.up * radius * 1.8f; foreach (SceneEventView e in Events) if (e.Active && (e.Data.Type == 1 || e.Data.Type == 5) && e.Data.Script.Length > 0 && (e.Shape.Near(c, radius * 1.4f, out _) || e.Shape.Holds(p, radius))) return true;
            foreach (SceneNpcView n in Npcs) if (n.Visible && n.Data.Script.Length > 0 && ((n.Actor != null ? n.Actor.transform.position : n.Position) - p).magnitude < 90) return true;
            foreach (SceneObjectView v in Objects) if (Main.Usable(v) && !v.Saver && v.Data.Type != 7 && !(v.Machine != null && v.Machine.Chest)) { Vector3 d = v.Position - p; float up = Mathf.Abs(d.y); d.y = 0; if (up < 90 && d.magnitude < v.Range + 10) return true; } return false;
        }
        /// Goes over the ground from there until something leads on, or until it has seen more than the limit.
        HashSet<(int, int, int)> Around(Vector3 from, float radius, int most, out bool leads)
        {
            leads = false; var seen = new HashSet<(int, int, int)>(); if (!Footing(from, 60, 200, out float y)) return seen; from.y = y; seen.Add(Cell(from)); var todo = new Queue<Vector3>(); todo.Enqueue(from);
            while (todo.Count > 0 && seen.Count <= most) { Vector3 p = todo.Dequeue(); if (Leads(p, radius)) { leads = true; break; } for (int a = 0; a < 8; a++) { Vector3 q = Move(p, Quaternion.Euler(0, a * 45, 0) * Vector3.forward * (a % 2 == 0 ? 30 : 42.4f), radius); if (seen.Add(Cell(q))) todo.Enqueue(q); } } return seen;
        }
        /// All that can be reached from there, if it is a small piece of ground with nothing on it that leads on; otherwise null.
        public HashSet<(int, int, int)> Pocket(Vector3 from, float radius) { HashSet<(int, int, int)> l = Around(from, radius, 1200, out bool leads); return leads || l.Count > 1200 ? null : l; }
        /// Whether somebody there would stand in a barrier.
        bool Barred(Vector3 q, float radius) { Vector3 c = q + Vector3.up * radius * 1.8f; foreach (SceneEventView e in Events) if (e.Active && e.Data.Type == 0 && (e.Shape.PushOut(c, radius) != c || e.Shape.Holds(q, radius))) return true; foreach (SceneObjectView v in Objects) if (v.Solid && v.Visible && (v.Near(c, radius * 1.5f, out _) || v.Holds(c, radius, Vector3.forward) || v.Holds(c, radius, Vector3.right))) return true; return false; }
        /// The nearest ground outside of it from which something leads on.
        public Vector3? Beyond(Vector3 from, float radius, HashSet<(int, int, int)> pocket)
        {
            var l = new List<(float far, Vector3 at)>(); foreach (SceneObjectView v in Objects) if (v.Data.Type == 6 || v.Saver) l.Add(((v.Position - from).sqrMagnitude, v.Position)); foreach (var (a, b, c) in Floor.Pieces()) if (Vector3.Cross(b - a, c - a).magnitude > radius * radius * 4) { Vector3 m = (a + b + c) / 3; l.Add(((m - from).sqrMagnitude, m)); } l.Sort((a, b) => a.far.CompareTo(b.far));
            var been = new HashSet<(int, int, int)>(pocket); float end = Time.realtimeSinceStartup + 2; foreach (var x in l) { if (Time.realtimeSinceStartup > end) break; if (been.Contains(Cell(x.at))) continue; Vector3? q = !Wall.Near(x.at + Vector3.up * radius * 1.8f, radius * 1.5f, out _) && Footing(x.at, 30, 60, out _) && Roomy(x.at, radius) ? x.at : Escape(x.at, radius); if (!q.HasValue || been.Contains(Cell(q.Value)) || Barred(q.Value, radius)) continue; HashSet<(int, int, int)> all = Around(q.Value, radius, 4000, out bool leads); if (leads) return q; been.UnionWith(all); } return null;
        }
        bool Roomy(Vector3 q, float radius) { int free = 0; for (int k = 0; k < 8; k++) { Vector3 d = Quaternion.Euler(0, k * 45, 0) * Vector3.forward, at = q; for (int n = 0; n < 4; n++) at = Move(at, d * 12, radius); at.y = q.y; if ((at - q).magnitude > 40) free++; } return free >= 5; }
        /// For somebody who has got under the place or beside it: the nearest way out or way in, else the nearest large piece of its floor.
        public Vector3? Back(Vector3 from, float radius)
        {
            var l = new List<(float far, Vector3 at)>(); foreach (SceneObjectView v in Objects) if (v.Data.Type == 6 || v.Saver) l.Add(((v.Position - from).sqrMagnitude, v.Position)); l.Sort((a, b) => a.far.CompareTo(b.far)); foreach (var x in l) { Vector3? q = Escape(x.at, radius); if (q.HasValue) return q; }
            l.Clear(); foreach (var (a, b, c) in Floor.Pieces()) if (Vector3.Cross(b - a, c - a).magnitude > radius * radius * 4) { Vector3 m = (a + b + c) / 3; l.Add(((m - from).sqrMagnitude, m)); } l.Sort((a, b) => a.far.CompareTo(b.far)); for (int i = 0; i < l.Count && i < 300; i++) if (!Wall.Near(l[i].at + Vector3.up * radius * 1.8f, radius * 1.5f, out _) && Roomy(l[i].at, radius)) return l[i].at; return null;
        }
        public Vector3 Move(Vector3 p, Vector3 step, float radius)
        {
            int parts = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / (radius * 0.5f))); step /= parts;
            for (int i = 0; i < parts; i++) { Vector3 n; if (Try(p, step, radius, out n) || Try(p, new Vector3(step.x, 0, 0), radius, out n) || Try(p, new Vector3(0, 0, step.z), radius, out n)) p = n; else break; }
            return p;
        }
        /// Areas in which the walls of the scene do not count: door openings and landing places of floats. They lie flat on the ground, and who stands before the wall at their edge has to be let in: it is enough that the body reaches over them.
        public bool Open(Vector3 feet, float radius) { foreach (SceneEventView e in Events) if (e.Active && e.Data.Type == 3 && (e.Shape.Holds(feet, radius) || e.Shape.Near(feet, radius, out _))) return true; return false; }
        /// Members of the party that a script has made solid.
        public readonly HashSet<Actor> Bodies = new HashSet<Actor>();
        /// A door or a ring that moves comes against somebody and pushes him aside; whoever it closes around gets out on the nearest side. With a wall behind him it goes through him, as in the original, and lets him go again.
        public bool Pressed(Vector3 p, float radius, float dt, out Vector3 to)
        {
            to = p; bool any = false; Vector3 up = Vector3.up * (radius * 1.8f); foreach (SceneObjectView v in Objects)
            {
                if (!v.Solid || v.Machine == null || v.Machine.Type != 5 || !v.Machine.Running) continue; Vector3 c = to + up; if (!v.Close(c, radius)) continue; /* in one long picture it may have gone past him: he is where it would have taken him */ if (v.MetIn == Time.frameCount - 1) { Vector3 was = v.Object.transform.TransformPoint(v.Met); if (Mathf.Abs(was.y - c.y) < 1 && v.Cuts(was, c) && Clear(v, c, was, radius, up)) { c = was; to = c - up; any = true; } } bool near = v.Near(c, radius * 0.98f, out Vector3 q), held = v.Holds(c, radius, near ? c - q : Vector3.forward); v.Met = v.Object.transform.InverseTransformPoint(c); /* whoever is inside of it is not taken along */ v.MetIn = held ? -9 : Time.frameCount; if (!near && !held) continue; Vector3 n = c;
                if (held) { bool found = false; float most = v.BodySize * v.Object.transform.localScale.x + radius * 2; for (float far = 4; far <= most && !found; far += 4) for (int k = 0; k < 16 && !found; k++) { n = c + Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward * far; found = !v.Near(n, radius, out _) && !v.Holds(n, radius, n - c) && Clear(v, c, n, radius, up); } if (!found) continue; n = Vector3.MoveTowards(c, n, dt * 300); }
                else { Vector3 d = c - q; float high = d.y; d.y = 0; float m = d.magnitude, need = Mathf.Sqrt(Mathf.Max(0, radius * radius - high * high)) - m; if (m < 1e-3f || need <= 1e-3f) continue; n = c + d / m * need; if (!Clear(v, c, n, radius, up)) continue; }
                v.Met = v.Object.transform.InverseTransformPoint(n); n -= up; if (Footing(n, 25, 60, out float y)) n.y = y; to = n; any = true;
            }
            return any;
        }
        /// Whether somebody can be moved from one place to another next to it: ground, no wall and no other thing between.
        bool Clear(SceneObjectView but, Vector3 c, Vector3 n, float radius, Vector3 up) { if (!Footing(n - up, 25, 60, out _) || !Open(c - up, radius) && Wall.Blocks(c, n)) return false; foreach (SceneObjectView x in Objects) if (x != but && x.Solid && x.Cuts(c, n)) return false; return true; }
        bool Try(Vector3 p, Vector3 step, float radius, out Vector3 n)
        {
            n = p + step; if (step.sqrMagnitude < 1e-8f) return false; foreach (Actor a in Bodies) if (a != null && a.Visible && a != Main.Instance.Player) { Vector3 b = a.transform.position, was = p - b, now = n - b; if (Mathf.Abs(now.y) > 90) continue; was.y = now.y = 0; if (now.magnitude < radius * 2 && now.sqrMagnitude < was.sqrMagnitude) return false; } Vector3 center = n + Vector3.up * (radius * 1.8f); bool open = Open(p, radius); if (!open) center = Wall.PushOut(center, radius); Vector3 from = p + Vector3.up * (radius * 1.8f), own = center; int pushed = 0; foreach (SceneObjectView v in Objects) if (v.Solid) { Vector3 before = center; center = v.PushOut(from, center, radius); if (center != before) pushed++; } if (pushed > 1) foreach (SceneObjectView v in Objects) if (v.Bars(from, center, radius)) return false; /* no thing pushes anybody through a wall */ if (center != own && (center.x == from.x && center.z == from.z || !open && Wall.Blocks(from, center))) return false; foreach (SceneEventView e in Events) if (e.Active && e.Data.Type == 0) center = e.Shape.PushOut(center, radius);
            n.x = center.x; n.z = center.z; if (Floor.Count == 0) return true; if (!Footing(n, 25, 60, out float y)) return false; n.y = y; /* uphill a slanted face comes nearer as well */ if (Mathf.Abs(y - p.y) > 0.3f) { Vector3 to = n + Vector3.up * (radius * 1.8f); foreach (SceneObjectView v in Objects) if (v.Solid && v.Cuts(from, to) && !v.Holds(from, radius, from - to)) return false; }
            return true;
        }
    }

    /// A torch, a stove, a candle. The names of the effects say nothing, their pictures do.
    public sealed class Flame
    {
        public SceneObjectView Source; /* the scripts move such a thing about, and its light goes with it */ public Vector3 At => Source.Position + Vector3.up * 12; public Color Color; public bool Wanted; /* it sits inside of the thing that burns; how much of a shadow it throws now */ internal bool Inside; internal float Casts = -1; static readonly System.Text.RegularExpressions.Regex Warm = new System.Text.RegularExpressions.Regex(@"fire|huoba|huolu|zhuhuo|huoguang|huokuai|huo222", System.Text.RegularExpressions.RegexOptions.IgnoreCase), Cold = new System.Text.RegularExpressions.Regex("guihuo|huoguang_blue", System.Text.RegularExpressions.RegexOptions.IgnoreCase); static readonly Dictionary<string, int> Known = new Dictionary<string, int>();
        public static bool Of(string effect, out Color c) { if (!Known.TryGetValue(effect, out int k)) { k = 0; var t = new HashSet<(string, string, string)>(); try { EffectView.Collect(effect, t); } catch (Exception e) { Debug.LogWarning($"effect {effect}: {e.Message}"); } foreach (var x in t) if (Cold.IsMatch(x.Item3)) { k = 2; break; } else if (Warm.IsMatch(x.Item3)) k = 1; Known[effect] = k; } c = k == 2 ? new Color(0.45f, 0.75f, 1) : new Color(1, 0.62f, 0.32f); return k > 0; }
    }

    /// The six original presets, scripted shots and the follow camera.
    public sealed class CameraRig : MonoBehaviour
    {
        /// A small picture of what the camera sees, without the interface.
        public Texture2D Snapshot(int w, int h) { RenderTexture old = Camera.targetTexture, active = RenderTexture.active, r = RenderTexture.GetTemporary(w, h, 24); int mask = Camera.cullingMask; Camera.cullingMask = mask & ~(1 << 5); Camera.targetTexture = r; Camera.Render(); RenderTexture.active = r; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); Camera.targetTexture = old; Camera.cullingMask = mask; RenderTexture.active = active; RenderTexture.ReleaseTemporary(r); return t; }
        /* the views that do not turn with the leader look from here */ public static float? Fixed(int mode) => mode > 0 && mode < 5 ? Modes[mode, 0] : (float?)null; public static float PitchOf(int mode) => Modes[Mathf.Clamp(mode, 0, 5), 1]; static readonly float[,] Modes = { { 225, 26, 538 }, { 180, 18, 249.6f }, { 240, 18, 249.6f }, { 120, 18, 249.6f }, { 180, 18, 480 }, { 225, 7, 293 } };
        /// A battle shakes the picture and may draw its ground view nearer. Both count for the cameras of effects.
        public Vector3 Shake; public float Closer;
        public Camera Camera; public float Yaw = 225, Pitch = 30, Distance = 350; public int Mode; public bool Scripted, Collide = true; public Func<Vector3?> Target; public SceneView Scene; Vector3 _eye, _look, _fromEye, _fromLook, _toEye, _toLook; float _t, _duration; public bool Running => Following != null || Moves; bool Moves => _t < _duration; public Vector3 Looked => _look; float _shown = 350; List<SceneCamera> _shots = new List<SceneCamera>(); /* the wheel changes Distance at once and the view follows it, nearer as smoothly as further away */ float _zoom = 350, _zoomSpeed; bool _held; public float Shown => _shown; public float Roll; float _fromRoll, _toRoll;
        void Awake()
        {
            Camera = gameObject.AddComponent<Camera>(); gameObject.AddComponent<AudioListener>(); Camera.nearClipPlane = 5; Camera.farClipPlane = 44700; Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = Color.black; Camera.fieldOfView = 2 * Mathf.Atan(0.375f) * Mathf.Rad2Deg; Camera.allowHDR = false;
        }
        public static Vector3 Offset(float yaw, float pitch, float distance) { float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad; return Space.V(-Mathf.Sin(y) * Mathf.Cos(p) * distance, Mathf.Sin(p) * distance, -Mathf.Cos(y) * Mathf.Cos(p) * distance); }
        /// Holds a fixed view until something else moves the camera.
        public void Fix(Vector3 eye, Vector3 look) { Following = null; Scripted = true; _t = _duration = 0; Roll = 0; _eye = eye; _look = look; }
        public void SetMode(int i) { if (i < 0 || i > 5) return; Mode = i; Yaw = Modes[i, 0]; Pitch = Modes[i, 1]; Distance = Modes[i, 2]; _shown = _zoom = Distance; _zoomSpeed = 0; _held = false; _swing = float.NaN; _drift = 0; Collide = i == 0 || i == 5; Follow(); Cut = Time.frameCount; }
        public void Follow() { if (Scripted) Cut = Time.frameCount; Scripted = false; Following = null; _t = _duration = 0; Roll = 0; }
        /// The picture in which the view jumped last.
        public int Cut { get; private set; } = -1; float _swing = float.NaN;
        /// Looks where the leader looks: at once, or, when the view is in sight already, by turning there.
        public void Behind(float yaw, bool now) { _swing = float.NaN; if (now) { _drift = 0; Yaw = Mathf.Repeat(yaw, 360); if (Pitch == _fitted) Pitch = _level; _fitted = float.NaN; _fit = true; } else if (Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw)) > 0.5f) _swing = Mathf.Repeat(yaw, 360); }
        bool _fit; float _level, _fitted = float.NaN; Vector3 _fitAt; /* nobody could be seen from behind here */ public bool Kept { get; private set; } public bool Fitted => !float.IsNaN(_fitted);
        /// Whoever comes out of a house has its wall and eaves in the back: the view goes up or down until the leader is in sight and nothing hangs before the camera.
        void Fit()
        {
            _fit = false; Kept = false; if (Scene == null) return; _hung = Scene.Hanging(_look, 170); bool open = !Collide; /* a room is open towards its own view only: from another side the camera has to stay within its walls */ if (open) { if (Clear(Pitch) >= 0.75f) { _hung = null; return; } Collide = true; } float best = Clear(Pitch) + 0.1f, at = Pitch; if (best < 1) foreach (float p in new[] { 18f, 10, 4, 34, 42, 50 }) { float c = Clear(p); if (c > best) { best = c; at = p; } }
            if (open && best < 0.75f) { Collide = false; Yaw = Modes[Mode, 0]; Kept = true; _hung = null; Debug.Log($"[camera] keeps the view of the room, {best:0.00}"); return; }
            if (at != Pitch) { Debug.Log($"[camera] behind at {Yaw:0}: {Pitch:0} -> {at:0}"); _level = Pitch; Pitch = _fitted = at; _fitAt = _look; } _hung = null;
        }
        Collision _hung; /* leaves far from the leader are seen through, the shader does that */ bool Hides(Vector3 a, Vector3 b, float far) => Scene.Hides(a, b) || far <= 150 && _hung.Blocks(a, b);
        /// How far away the camera may be in this direction. Most walls have no back and are looked through when the leader stands right before them; a door has one, and so have some gates that belong to the walls: the camera stays on this side of those.
        float Room(Vector3 d)
        {
            float hit = Scene.Sees(_look, d, _zoom + 8, out bool thing); if (hit >= _zoom + 8) return _zoom; float near = Mathf.Min(60, _zoom); if (hit - 8 >= near) return Mathf.Min(hit - 8, _zoom);
            if (!thing) { Vector3 eye = _look + d * near; thing = Scene.Solid.Covers(eye, _look) || Scene.Solid.Covers(eye, _look - Vector3.up * 40); } return thing ? Mathf.Clamp(hit - 8, Mathf.Min(12, _zoom), near) : near;
        }
        /// How much can be seen from behind at this height, 0 to 1: the body of the leader counts more than the picture around it.
        float Clear(float pitch)
        {
            Vector3 d = Offset(Yaw, pitch, 1); float far = Collide ? Room(d) : _zoom; Vector3 eye = _look + d * far; Quaternion turn = Quaternion.LookRotation(-d, Vector3.up); Vector3 side = turn * Vector3.right * 14; int seen = 0, open = 0;
            foreach (Vector3 to in new[] { _look + Vector3.up * 10, _look + side, _look - side, _look - Vector3.up * 25, _look - Vector3.up * 50 }) if (!Hides(eye, Vector3.Lerp(eye, to, 0.95f), far)) seen++;
            for (int x = -2; x <= 2; x++) for (int y = -2; y <= 2; y++) { Vector3 way = turn * new Vector3(x * 0.32f, y * 0.18f, 1); if (!Hides(eye, eye + way * far * 0.7f, far)) open++; }
            return 0.6f * seen / 5 + 0.3f * open / 25 + 0.1f * Mathf.Min(1, far / 160);
        }
        public void Prepare(string file) { _shots = new List<SceneCamera>(); if (Scene == null) return; byte[] b = GameData.Read("scenedata.cpk", $"{Scene.World}\\{Scene.Scene}\\{file}.cam"); if (b != null) try { _shots = SceneData.Cameras(b); } catch (Exception e) { Debug.LogWarning($"camera {file}: {e.Message}"); } else Debug.LogWarning($"camera file missing: {file}"); }
        /// Returns true when the shot moves over time.
        /* what comes after the shot that runs */ public Func<bool> Following; public bool Run(string shot)
        {
            SceneCamera c = _shots.Find(s => s.Name.Equals(shot, StringComparison.OrdinalIgnoreCase)); if (c == null) { Debug.LogWarning($"camera shot missing: {shot}, there are {string.Join(" ", _shots.ConvertAll(s => s.Name))}"); return false; }
            Vector3 look = Space.V(c.HasEye ? c.ExtendLookAt : c.LookAt), eye = c.HasEye ? Space.V(c.ExtendEye) : look + Offset(c.Yaw, c.Pitch, c.Distance); bool cut = c.Mode == 1 || !Scripted && c.Mode != 0; Scripted = true; _fromEye = _eye; _fromLook = _look; _fromRoll = Roll; _toEye = eye; _toLook = look; _toRoll = c.Roll; _t = 0; _duration = cut ? 0 : c.Duration; if (cut) { _eye = eye; _look = look; Roll = c.Roll; } return !cut;
        }
        /// All shots of the file, one after the other. Null without any; otherwise it tells when the last one has ended.
        public Func<bool> RunAll() { if (_shots.Count == 0) return null; List<SceneCamera> l = _shots; int i = 0; Run(l[0].Name); return () => { if (Moves) return false; if (++i >= l.Count) return true; Run(l[i].Name); return false; }; }
        /// For this picture: the view turns behind the leader, so many degrees in a second. It begins and ends softly, stops for a hand at once, and the views that do not turn with the leader stay as they are.
        public void Trail(float speed) => _asked = speed; float _asked, _drift; public bool Trails => !Scripted && !Kept && Fixed(Mode) == null;
        /// How much of the full speed is due when the way goes so many degrees to the side of the view: nothing straight on and straight towards the camera, all of it across.
        public static float Side(float off) { float s = Mathf.Sin(off * Mathf.Deg2Rad); return Mathf.Sign(s) * Mathf.InverseLerp(0.2f, 1, Mathf.Abs(s)); }
        void Trail() { _drift = Trails && float.IsNaN(_swing) ? Mathf.MoveTowards(_drift, _asked, 240 * Time.deltaTime) : 0; _asked = 0; if (_drift != 0) Yaw = Mathf.Repeat(Yaw + _drift * Time.deltaTime, 360); }
        public void Orbit(float yaw, float pitch, float zoom) { if (yaw != 0) { _swing = float.NaN; _drift = 0; } Yaw = Mathf.Repeat(Yaw + yaw, 360); Pitch = Mathf.Clamp(Pitch + pitch, -20, 80); Distance = Mathf.Clamp(Distance * zoom, 100, Furthest); }
        /// How far the wheel goes. The setting for the range of sight counts here as well, in the measure that it has for everything else: 900 or 600.
        public static float Furthest => SceneView.Sight / 2;
        /// The original picture is 4:3. A wider one shows more at its sides, a narrower one more above and below.
        internal static float Angle(float aspect) => 2 * Mathf.Atan(0.375f * Mathf.Max(1, 4f / 3f / Mathf.Max(0.1f, aspect))) * Mathf.Rad2Deg;
        static readonly int SeeId = Shader.PropertyToID("_See"); Actor _who;
        void LateUpdate()
        {
            if (Following != null && (!Scripted || Following())) Following = null; if (Scripted) _asked = _drift = 0; float angle = Angle(Camera.aspect); if (Mathf.Abs(Camera.fieldOfView - angle) > 0.01f) Camera.fieldOfView = angle; if (Scripted) { if (Moves) { _t += Time.deltaTime; float k = Mathf.Clamp01(_t / _duration); _eye = Vector3.Lerp(_fromEye, _toEye, k); _look = Vector3.Lerp(_fromLook, _toLook, k); Roll = Mathf.Lerp(_fromRoll, _toRoll, k); } }
            else
            {
                Vector3? t = Target?.Invoke(); if (t.HasValue) _look = t.Value; if (Distance > Furthest) Distance = Furthest; if (_fit) Fit(); /* a few steps away from the wall it is as usual again, unless the player has turned the view */ if (Fitted) { if (Pitch != _fitted) _fitted = float.NaN; else if ((_look - _fitAt).sqrMagnitude > 150 * 150) { Pitch = _fitted = Mathf.MoveTowards(Pitch, _level, 30 * Time.deltaTime); if (Pitch == _level) _fitted = float.NaN; } } if (!float.IsNaN(_swing)) { Yaw = Mathf.MoveTowardsAngle(Yaw, _swing, 360 * Time.unscaledDeltaTime); if (Mathf.Abs(Mathf.DeltaAngle(Yaw, _swing)) < 0.01f) _swing = float.NaN; } Trail(); Vector3 d = Offset(Yaw, Pitch, 1); _zoom = Mathf.Abs(_zoom - Distance) < 0.05f ? Distance : Mathf.SmoothDamp(_zoom, Distance, ref _zoomSpeed, 0.14f); float want = _zoom;
                if (Collide && Scene != null) want = Room(d);
                /* a wall pulls the view in at once, and lets it go again step by step */ _held |= want < _zoom; _shown = !_held ? _zoom : want < _shown ? want : Mathf.MoveTowards(_shown, want, 600 * Time.deltaTime); if (_shown >= _zoom) _held = false; _eye = _look + d * _shown;
            }
            Actor who = Main.Instance == null ? null : Main.Instance.Player; if (_who != who && _who != null) _who.Close = false; _who = who; if (who != null) who.Close = !Scripted && _shown < (who.Close ? 48 : 40);
            bool seen = EffectView.Seen(out Vector3 at, out Quaternion turn, Closer); if (seen) { Shader.SetGlobalVector(SeeId, new Vector4(0, Camera.aspect)); transform.SetPositionAndRotation(at + Shake, turn); return; }
            Shader.SetGlobalVector(SeeId, new Vector4(Scripted ? 0 : _shown, Camera.aspect)); Vector3 f = _look - _eye; if (f.sqrMagnitude > 1e-4f) transform.SetPositionAndRotation(_eye, Quaternion.LookRotation(f, Vector3.up) * Quaternion.AngleAxis(-Roll, Vector3.forward));
        }
    }
}
