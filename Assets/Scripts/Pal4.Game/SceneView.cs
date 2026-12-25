// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// Everything that can change in a scene and must survive leaving it.
    [Serializable] public sealed class Flag { public string Key; public int Value; }

    public sealed class SceneNpcView { public SceneNpc Data; public Actor Actor; public bool Visible, Talk; /* 0 in sight, 1 too far away to be seen */ public float Away; public bool Far => Away >= 1; public float Range; public Vector3 Position; public float Yaw; public string Name; public bool Extra; }
    public sealed class SceneObjectView { public SceneObject Data; public GameObject Object; public EffectView Effect; public bool Visible, Research; /* a save point */ public bool Saver; /* how often it can be used, below 0 without end */ public int Uses = -1, Made = -1; public bool Store, /* only for somebody on the same floor */ High; public Machine Machine; public float Away; public bool Far => Away >= 1; public bool /* in somebody's hand */ Lent; internal Vector3? Middle; public float Range; public Vector3 Position => Object != null ? Object.transform.position : Space.V(Data.Position); }
    /// A monster walking about in the field; touching it starts a fight.
    public sealed class SceneMonsterView
    {
        public SceneMonster Data; public Actor Actor; public bool Visible, Chasing, Store; public float Away; public bool Far => Away >= 1; public Vector3 Home; public float Pause, Speed, Dazed; public string Script = "";
        static float Number(uint v) => BitConverter.ToSingle(BitConverter.GetBytes(v), 0); public float Lose => Number(Data.Fields[1]); public float Sight => Number(Data.Fields[2]); public float Group => Number(Data.Fields[3]);
        public int Seat(int i) => (int)Data.Cache.Float("AAB_MST_ESSBEH_combat_pos_" + i, i);
    }
    public sealed class SceneEventView { public SceneEvent Data; public Collision Shape = new Collision(); public bool Active = true, Inside; }

    /// One PAL4 scene ("arena"): BSP world, environment layers, NPCs, objects, floor, walls, events.
    public sealed class SceneView : MonoBehaviour
    {
        /* the folder of the place, and which version of it: other people, things and events on the same ground (N10 and N10b) */ public string World, Scene, Variant; public readonly List<SceneNpcView> Npcs = new List<SceneNpcView>(); public readonly List<SceneObjectView> Objects = new List<SceneObjectView>(); public readonly List<SceneEventView> Events = new List<SceneEventView>(); public readonly List<SceneMonsterView> Monsters = new List<SceneMonsterView>();
        public Collision Floor = new Collision(), Wall = new Collision(); public SceneLook Look = SceneLook.Default; Transform _npcRoot, _objectRoot; public Collision Solid = new Collision(128); public GameState State; public float Progress; public bool Done; public string Error;
        /// The place that is shown: the field, or the ground of a battle.
        public static SceneView Live { get; private set; } public readonly List<WaterFace> Waters = new List<WaterFace>(); public readonly List<Flame> Fires = new List<Flame>(); void OnEnable() => Live = this; void OnDisable() { if (Live == this) Live = null; }
        string WorldCpk => $"PALWorld/{World}.cpk"; string Dir => Scene + "\\";

        sealed class Parsed
        {
            public List<Batch> World = new List<Batch>(); public List<(string kind, List<Batch> batches)> Layers = new List<(string, List<Batch>)>(); public RwClump Floor, Wall; public List<SceneNpc> Npcs = new List<SceneNpc>(); public List<SceneObject> Objects = new List<SceneObject>(); public List<SceneEvent> Events = new List<SceneEvent>(); public List<SceneMonster> Monsters = new List<SceneMonster>();
            public Dictionary<string, (string cpk, string dir, List<Batch> batches)> Models = new Dictionary<string, (string, string, List<Batch>)>(); public byte[] Light; public Collision Solid = new Collision(128);
        }
        static T Part<T>(string what, byte[] b, Func<byte[], T> read, T fallback) { if (b == null) return fallback; try { return read(b); } catch (Exception e) { Debug.LogWarning($"{what}: {e.Message}"); return fallback; } }
        Parsed Parse(GameState state)
        {
            var r = new Parsed(); string cpk = WorldCpk, dir = Dir, sd = $"{World}\\{Scene}\\", own = $"{World}\\{Variant}\\"; byte[] bsp = GameData.Read(cpk, $"{dir}{Scene}.bsp"); if (bsp == null) throw new Exception($"{World}/{Scene}: no scene model"); r.World = Batch.World(RenderWare.ReadWorld(bsp)); var tex = new HashSet<(string, string, string)>(); Batch.Collect(r.World, cpk, dir, tex); foreach (Batch b in r.World) b.AddTo(r.Solid); r.Light = GameData.Read(cpk, $"{dir}{Scene}_ltMap.cfg");
            foreach (string k in new[] { "sky", "clip", "clipNA", "trans", "water" }) { RwClump c = Part($"{Scene}_{k}", GameData.Read(cpk, $"{dir}{Scene}_{k}.dff"), b => RenderWare.ReadClump(b), null); if (c == null) continue; List<Batch> l = Batch.Clump(c); Batch.Collect(l, cpk, dir, tex); r.Layers.Add((k, l)); }
            byte[] S(string n) => GameData.Read("scenedata.cpk", sd + n); byte[] V(string n) => GameData.Read("scenedata.cpk", own + n);
            r.Floor = Part("floor", S(Scene + "_floor.dff"), b => RenderWare.ReadClump(b), null); r.Wall = Part("wall", S(Scene + "_wall.dff"), b => RenderWare.ReadClump(b), null);
            r.Npcs = Part("npc", V("npcInfo.npc"), SceneData.Npcs, r.Npcs); r.Objects = Part("gob", V("GameObjs.gob"), SceneData.Objects, r.Objects); r.Events = Part("evf", V(Variant + ".evf"), SceneData.Events, r.Events); r.Monsters = Part("mst", V("mstInfo.mst"), SceneData.Monsters, r.Monsters);
            foreach (SceneObject o in r.Objects) { string fx = EffectOf(o); if (fx.Length > 0) EffectView.Collect(fx, tex); string key = ModelKey(o); if (r.Models.ContainsKey(key) || Marker(o)) continue; GameData.Split(o.Directory, out string ocpk, out string odir); RwClump c = Part("object " + key, GameData.Read(ocpk, odir + o.Model + ".dff"), b => RenderWare.ReadClump(b), null); List<Batch> l = c == null ? new List<Batch>() : Batch.Clump(c); Batch.Collect(l, ocpk, odir, tex); if (o.Variant.Length > 0) tex.Add((ocpk, odir, o.Variant)); r.Models[key] = (ocpk, odir, l); }
            var people = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase); foreach (SceneNpc n in r.Npcs) if (n.Flags[0] != 0) { if (!people.TryGetValue(n.Resource, out HashSet<string> a)) people[n.Resource] = a = new HashSet<string> { "C01" }; if (n.DefaultAction.Length > 0) a.Add(n.DefaultAction); }
            Parallel.Invoke(() => Textures.Prepare(tex), () => Parallel.ForEach(people, p => ActorModel.Prepare(p.Key, p.Value))); return r;
        }
        static string ModelKey(SceneObject o) => (o.Directory + o.Model).ToLowerInvariant();
        /// Sound sources and effect anchors use the editor's dummy model.
        static string EffectOf(SceneObject o) { if (o.Type != 8) return ""; XmlNode n = Find(o.Config, "PAL4_GameObject-effect"); return n == null ? "" : n.Text("PAL4_GameObject-effect-name"); }
        static bool IsSaver(SceneObject o) { if (o.Type != 8) return false; XmlNode n = Find(o.Config, "PAL4_GameObject-effect"); return n != null && n.Float("PAL4_GameObject-effect-saver") > 0; }
        internal static XmlNode Find(XmlNode n, string name) { if (n.Name == name) return n; foreach (XmlNode c in n.Children) { XmlNode r = Find(c, name); if (r != null) return r; } return null; }
        /// Things that give something away. Three of them (a chest of 太平村 among them) are not marked to be kept in the files, unlike the other six hundred, and would be full again at every visit.
        static bool Goods(SceneObject o) { if (o.Type == 7) return true; if (o.Type != 5) return false; XmlNode l = Find(o.Config, "PAL4_GameObject-machine-tasks"); if (l != null) foreach (XmlNode x in l.Children) { int k = (int)x.Float("PAL4_GOMTask_type", x.Float("CSTR_GOMTask_type", -1)); if (k >= 7 && k <= 9) return true; } return false; }
        static bool Marker(SceneObject o) => o.Type == 3 || o.Model.Equals("MC", StringComparison.OrdinalIgnoreCase) || o.Model.Equals("ZZA", StringComparison.OrdinalIgnoreCase);

        public IEnumerator Load(string world, string scene, string variant, GameState state)
        {
            World = world; Scene = scene; Variant = variant; State = state; name = world + "/" + variant; Task<Parsed> task = Task.Run(() => Parse(state)); while (!task.IsCompleted) { Progress = Mathf.Min(0.6f, Progress + Time.unscaledDeltaTime * 0.3f); yield return null; }
            if (task.IsFaulted) { Error = task.Exception.GetBaseException().Message; Done = true; yield break; } Parsed p = task.Result; Progress = 0.6f;
            if (p.Light != null && p.Light.Length >= 16) { var r = new ByteReader(p.Light); float a = r.F32(), b = r.F32(), c = r.F32(), d = r.F32(); Look = new SceneLook { Saturation = new Vector4(a, b, c, d) }; }
            Solid = p.Solid; Batch.Create(p.World, "world", transform, WorldCpk, Dir, Render.Kind.World, Look); yield return null;
            foreach (var l in p.Layers) { Batch.Create(l.batches, l.kind, transform, WorldCpk, Dir, l.kind == "sky" ? Render.Kind.Sky : l.kind == "water" ? Render.Kind.Water : Render.Kind.Layer, Look); yield return null; }
            Progress = 0.75f; yield return null;
            Floor.Add(p.Floor); Wall.Add(p.Wall); _objectRoot = Child("objects"); _npcRoot = Child("characters");
            foreach (SceneEvent e in p.Events) { var v = new SceneEventView { Data = e }; v.Shape.Add(e.Clump); Events.Add(v); }
            foreach (SceneObject o in p.Objects)
            {
                /* What the original keeps of a place that is left: things and monsters that are marked for it. People, areas and everything else are as in the files again, and the script of the place puts them right. The third flag says whether a thing can be used; the second is only for the walls. */
                bool store = o.Config.Float("PAL4-GameObject-object-store", 1) != 0 || Goods(o); var v = new SceneObjectView { Data = o, Visible = (store ? state.Get(Key("object", o.Name), (int)o.Flags[0]) : (int)o.Flags[0]) != 0, Research = o.Flags[2] != 0, High = o.Config.Float("PAL4_GameObject-object-height-limit", 1) != 0, Range = BitConverter.ToSingle(BitConverter.GetBytes(o.Flags[3]), 0), Saver = IsSaver(o), Made = (int)o.Config.Float("PAL4-GameObject-object-research-num", 1), Store = store }; v.Uses = v.Store ? state.Get(Key("uses", o.Name), v.Made) : v.Made; Objects.Add(v); if (v.Visible) ShowEffect(v); if (Marker(o)) continue; var m = p.Models[ModelKey(o)]; if (m.batches.Count == 0) continue;
                LoadedTexture other = o.Variant.Length > 0 ? Textures.Get(m.cpk, m.dir, o.Variant) : null; v.Object = Batch.Create(m.batches, o.Name, _objectRoot, m.cpk, m.dir, o.Type == 6 ? Render.Kind.Glow : Render.Kind.Object, Look, other); v.Object.transform.SetPositionAndRotation(Space.V(o.Position), Space.Euler(o.Rotation)); v.Object.transform.localScale = Vector3.one * o.Scale; if (o.Type == 6) Sign(v); if (o.Type == 8) foreach (Renderer x in v.Object.GetComponentsInChildren<Renderer>(true)) x.forceRenderingOff = true; /* an effect has a body only for the pointer to lie on; the game never draws it */ v.Object.SetActive(v.Visible);
            }
            foreach (SceneObjectView v in Objects) if (Machine.Has(v.Data)) v.Machine = new Machine(this, v);
            Progress = 0.85f; yield return null; float slice = Time.realtimeSinceStartup;
            foreach (SceneNpc n in p.Npcs)
            {
                var v = new SceneNpcView { Data = n, Name = n.Name, Visible = n.Flags[0] != 0, Talk = n.Flags[1] != 0, Range = BitConverter.ToSingle(BitConverter.GetBytes(n.Flags[2]), 0), Position = Space.V(n.Position), Yaw = n.Rotation.Y }; Npcs.Add(v); if (v.Visible) Show(v);
                if (Time.realtimeSinceStartup - slice > 0.03f) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            foreach (SceneMonster m in p.Monsters)
            {
                XmlNode q = m.Cache; bool store = q.Float("PAL4_MST_NEED_STORAGE") > 0; var v = new SceneMonsterView { Data = m, Store = store, Visible = (store ? state.Get(Key("monster", m.Name), (int)m.Fields[0]) : (int)m.Fields[0]) != 0, Home = Space.V(m.Position), Speed = q.Float("AAB_MST_ESSBEH_max_pursuit_speed", 200), Script = q.Text("AAB_MST_ESSBEH_script_func") }; Monsters.Add(v); if (v.Visible) Show(v); if (Time.realtimeSinceStartup - slice > 0.03f) { yield return null; slice = Time.realtimeSinceStartup; }
            }
            Waters.AddRange(GetComponentsInChildren<WaterFace>(true)); foreach (SceneObjectView v in Objects) { string fx = EffectOf(v.Data); if (fx.Length > 0 && Flame.Of(fx, out Color c)) Fires.Add(new Flame { Source = v, At = Space.V(v.Data.Position) + Vector3.up * 12, Color = c }); } Shadows(Visuals.Fire); Progress = 1; Done = true;
        }
        /// What hangs or stands around a place and is not part of the walls: banners, leaves, things.
        public Collision Hanging(Vector3 at, float reach)
        {
            var c = new Collision(32); var box = new Bounds(at, Vector3.one * reach * 2);
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>()) { Transform t = r.transform; string of = t.parent == null ? "" : t.parent.name; if (of == "world" || of == "sky" || of == "water" || !r.enabled || r.forceRenderingOff || !r.bounds.Intersects(box)) continue; MeshFilter f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue; Vector3[] v = f.sharedMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = t.TransformPoint(v[i]); int[] n = f.sharedMesh.triangles; for (int i = 0; i + 2 < n.Length; i += 3) { Vector3 a = v[n[i]], b = v[n[i + 1]], d = v[n[i + 2]]; if (box.Intersects(new Bounds { min = Vector3.Min(a, Vector3.Min(b, d)), max = Vector3.Max(a, Vector3.Max(b, d)) })) c.Add(a, b, d); } }
            return c;
        }
        // ---- fires throw shadows: the four nearest have a light
        readonly Light[] _lights = new Light[4]; readonly Flame[] _lit = new Flame[4]; readonly float[] _glow = new float[4]; float _again; public int Burning { get; private set; } const float Reach = 330;
        /// People and things stand in the way of the light; the ground and the walls have theirs painted on.
        public void Shadows(bool on) { var mode = on && Fires.Count > 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; foreach (Transform t in new[] { _objectRoot, _npcRoot }) if (t != null) foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "Pal4/Scene" && r.sharedMaterial.GetFloat("_ZWrite") > 0.5f) r.shadowCastingMode = mode; Main.Instance?.PlayerShadows(mode); }
        public void Burn(bool on, Vector3 near)
        {
            if (Fires.Count == 0) return; on &= Done; if (on && Time.unscaledTime > _again)
            {
                _again = Time.unscaledTime + 0.25f; var l = new List<Flame>(); foreach (Flame f in Fires) if (f.Source.Visible && (f.At - near).sqrMagnitude < 1100 * 1100) l.Add(f); l.Sort((a, b) => (a.At - near).sqrMagnitude.CompareTo((b.At - near).sqrMagnitude)); if (l.Count > 4) l.RemoveRange(4, l.Count - 4);
                for (int i = 0; i < 4; i++) if (_lit[i] != null && !l.Contains(_lit[i]) && _glow[i] <= 0) _lit[i] = null; foreach (Flame f in l) if (Array.IndexOf(_lit, f) < 0) { int k = Array.IndexOf(_lit, null); if (k >= 0) { _lit[k] = f; _glow[k] = 0; } } foreach (Flame f in Fires) f.Wanted = l.Contains(f);
            }
            Shader.SetGlobalVector("_FireReach", new Vector4(Reach, 0)); Burning = 0; for (int i = 0; i < 4; i++)
            {
                Flame f = _lit[i]; _glow[i] = Mathf.MoveTowards(_glow[i], on && f != null && f.Wanted && f.Source.Visible ? 1 : 0, Time.deltaTime * 2.5f); bool lit = f != null && _glow[i] > 0; if (!lit) { if (_lights[i] != null) _lights[i].enabled = false; continue; } Light o = _lights[i]; if (o == null) { o = _lights[i] = new GameObject("fire light").AddComponent<Light>(); o.transform.SetParent(transform, false); o.type = LightType.Point; o.range = Reach; o.shadows = LightShadows.Soft; o.shadowNearPlane = 4; o.shadowStrength = 1; o.renderMode = LightRenderMode.ForcePixel; }
                float t = Time.time * 7 + i * 13; o.enabled = true; o.transform.position = f.At + new Vector3(Mathf.PerlinNoise(t, 1) - 0.5f, Mathf.PerlinNoise(t, 5) - 0.5f, Mathf.PerlinNoise(t, 9) - 0.5f) * 5; o.color = f.Color; o.intensity = _glow[i] * (0.88f + 0.24f * Mathf.PerlinNoise(t, 3)); Burning++;
            }
        }
        /// "Scene distance" of the system page, with the two numbers of the original: people, things and effects further away than this are left out, and over the last fifty units they fade. It counts in scenes of the story too, unless the script lets everything be seen (until the next place is entered).
        public static float Sight => Options.Near ? 1200 : 1800; const float Band = 50; public bool Endless; void LateUpdate()
        {
            if (!Done || Main.Instance == null) return; float most = Sight; Vector3 eye = Main.Instance.Rig.Camera.transform.position; float Lost(Vector3 at) => Endless ? 0 : Mathf.Clamp01(((at - eye).magnitude - most + Band) / Band);
            foreach (SceneNpcView v in Npcs) if (v.Actor != null && v.Visible) Veil(v.Actor.gameObject, ref v.Away, Lost(v.Actor.transform.position + Vector3.up * v.Actor.Height * 0.5f)); foreach (SceneMonsterView v in Monsters) if (v.Actor != null && v.Visible) Veil(v.Actor.gameObject, ref v.Away, Lost(v.Actor.transform.position + Vector3.up * v.Actor.Height * 0.5f));
            foreach (SceneObjectView v in Objects) { if (v.Object != null && v.Visible && v.Data.Type != 8) Veil(v.Object, ref v.Away, Lost(Center(v))); if (v.Effect != null) { bool on = v.Visible && Lost(v.Effect.transform.position) < 1; if (v.Effect.gameObject.activeSelf != on) v.Effect.gameObject.SetActive(on); } }
        }
        static MaterialPropertyBlock _veil; static readonly int AwayId = Shader.PropertyToID("_Away"); static void Veil(GameObject o, ref float was, float now)
        {
            bool gone = now >= 1, clear = now <= 0; if (gone == was >= 1 && clear == was <= 0 && Mathf.Abs(now - was) < 0.02f) return; was = now; if (_veil == null) _veil = new MaterialPropertyBlock(); _veil.SetFloat(AwayId, now); foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = gone; r.SetPropertyBlock(gone || clear ? null : _veil); }
        }
        static Vector3 Center(SceneObjectView v) { if (v.Middle.HasValue) return v.Object.transform.TransformPoint(v.Middle.Value); Renderer r = v.Object.GetComponentInChildren<Renderer>(true); v.Middle = r == null ? Vector3.zero : v.Object.transform.InverseTransformPoint(r.bounds.center); return v.Object.transform.TransformPoint(v.Middle.Value); }
        void ShowEffect(SceneObjectView v)
        {
            if (v.Effect != null) { v.Effect.gameObject.SetActive(v.Visible); return; } string fx = EffectOf(v.Data); if (!v.Visible || fx.Length == 0) return; int times = (int)Find(v.Data.Config, "PAL4_GameObject-effect").Float("PAL4_GameObject-effect-times");
            v.Effect = EffectView.Create(fx, _objectRoot, Space.V(v.Data.Position), Space.Euler(v.Data.Rotation), v.Data.Scale, Mathf.Max(0, times));
        }
        /// giNpcCreate: a character that exists only while the scene is loaded.
        public SceneNpcView AddNpc(string n, string resource, Vector3 p) { SceneNpcView v = Npc(n); if (v != null) return v; v = new SceneNpcView { Data = new SceneNpc { Name = n, Resource = resource, Script = "", Behavior = new XmlNode(), Cache = new XmlNode() }, Name = n, Extra = true, Visible = true, Position = p }; Npcs.Add(v); Show(v); return v; }
        public void RemoveNpc(string n) { SceneNpcView v = Npc(n); if (v == null || !v.Extra) return; if (v.Actor != null) Destroy(v.Actor.gameObject); Npcs.Remove(v); }
        Transform Child(string n) { var o = new GameObject(n); o.transform.SetParent(transform, false); return o.transform; }
        public string Key(string kind, string n) => $"{World}/{Variant}/{kind}/{n}".ToLowerInvariant();
        /// Characters are built the first time they are shown.
        public void Show(SceneNpcView v)
        {
            if (v.Actor == null) { v.Actor = Actor.Create(v.Data.Resource, _npcRoot, v.Name); v.Actor.Place(v.Position, v.Yaw); string idle = v.Data.DefaultAction; if (idle.Length > 0 && v.Actor.Model?.Clip(idle) != null) { v.Actor.Idle = idle; v.Actor.Play(idle); } v.Actor.Ground = p => Ground(p); Aura(v.Actor); if (Done && Visuals.Fire) Shadows(true); }
            v.Actor.Visible = v.Visible;
        }
        /// Great spirits carry an effect with the name of their model at their feet, in the story as well as in a battle.
        static void Aura(Actor a) { string own = a.Model?.Id ?? ""; if (own.Length == 0 || EffectView.Document(own) == null) return; Transform t = a.Hook("hook_ef_bottom") ?? a.transform; EffectView e = EffectView.Create(own, t, t.position, t.rotation, 1); if (e != null) e.name = "aura"; }
        void Show(SceneMonsterView v)
        {
            if (v.Actor == null) { v.Actor = Actor.Create(v.Data.Resource, _npcRoot, v.Data.Name); v.Actor.Ground = p => Ground(p); Vector3 at = v.Home; float? g = Ground(at); if (g.HasValue) at.y = g.Value; v.Home = at; v.Actor.Place(at, v.Data.Rotation.Y); } v.Actor.Visible = v.Visible;
        }
        public SceneMonsterView Monster(string n) { foreach (SceneMonsterView v in Monsters) if (v.Data.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        /// Kept for the next visit only when the monster is marked for it; any other is there again when the scene is entered again.
        public void SetMonster(string n, bool on) { SceneMonsterView v = Monster(n); if (v == null) return; v.Visible = on; v.Chasing = false; if (v.Store) State.Set(Key("monster", n), on ? 1 : 0); if (on || v.Actor != null) Show(v); }
        /// Moves the monsters. Returns the one that has reached the player.
        public SceneMonsterView Hunt(Vector3 player, float dt)
        {
            SceneMonsterView hit = null; foreach (SceneMonsterView v in Monsters)
            {
                if (!v.Visible || v.Actor == null) continue; if (v.Dazed > 0) v.Dazed -= dt; if (v.Pause > 0) { v.Pause -= dt; continue; } Vector3 at = v.Actor.transform.position, d = player - at; bool level = Mathf.Abs(d.y) < 80; d.y = 0; float far = d.magnitude; Vector3 home = v.Home - at; home.y = 0; if (level && far < 32) { hit = v; continue; }
                if (v.Chasing ? !level || far > v.Lose || home.magnitude > v.Lose * 2.5f : false) { v.Chasing = false; v.Pause = 1; v.Actor.MoveTo(v.Home, false); continue; } if (!v.Chasing && level && far < v.Sight && far > 0 && !Wall.Blocks(at + Vector3.up * 25, player + Vector3.up * 25)) { v.Chasing = true; v.Actor.CancelMove(); }
                if (v.Chasing) { Vector3 step = d / Mathf.Max(0.01f, far) * Mathf.Min(far, v.Speed * dt); Vector3 to = Move(at, step, 12); v.Actor.transform.position = to; v.Actor.Face(Mathf.MoveTowardsAngle(v.Actor.Yaw, Space.YawOf(d), 540 * dt)); if (!v.Actor.Play("C03") && !v.Actor.Play("Z02")) v.Actor.Play("C02"); }
                else if (!v.Actor.Moving && UnityEngine.Random.value < dt * 0.25f) { Vector3 w = v.Home + new Vector3(UnityEngine.Random.Range(-90f, 90f), 0, UnityEngine.Random.Range(-90f, 90f)); if (Ground(w).HasValue && !Wall.Blocks(at + Vector3.up * 25, w + Vector3.up * 25)) v.Actor.MoveTo(w, false); }
            }
            return hit;
        }
        public SceneNpcView Npc(string n) { foreach (SceneNpcView v in Npcs) if (v.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        public SceneObjectView Object(string n) { foreach (SceneObjectView v in Objects) if (v.Data.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        public SceneEventView Event(string n) { foreach (SceneEventView v in Events) if (v.Data.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) return v; return null; }
        public void SetNpc(string n, bool on) { SceneNpcView v = Npc(n); if (v == null) return; v.Visible = on; if (on || v.Actor != null) Show(v); }
        public void SetObject(string n, bool on, bool keep = true) { SceneObjectView v = Object(n); if (v == null) return; bool was = v.Visible; v.Visible = on; if (keep && v.Store) State.Set(Key("object", n), on ? 1 : 0); if (v.Object != null) v.Object.SetActive(on && !v.Lent); ShowEffect(v); if (was != on && Done) v.Machine?.Shown(); }
        /// Machines that start by themselves. Called when the player is in the scene.
        public void Wake() { foreach (SceneObjectView v in Objects) if (v.Machine != null && v.Visible) v.Machine.Shown(); }
        /// Chests, doors, floats and traps go on with what they are doing.
        public void Work(float dt) { for (int i = 0; i < Objects.Count; i++) Objects[i].Machine?.Tick(dt); }
        void OnDestroy() { foreach (SceneObjectView v in Objects) v.Machine?.Halt(); }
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
            Skin(a, dir, v.Data.Variant); v.Away = 0; return a;
        }
        /// Puts another picture of its folder on a thing.
        internal static void Skin(Actor a, string dir, string picture) { LoadedTexture other = string.IsNullOrEmpty(picture) ? null : Textures.Get("palobject.cpk", dir + "\\", picture); if (other != null) foreach (Renderer r in a.GetComponentsInChildren<Renderer>(true)) { Material[] m = r.sharedMaterials; for (int i = 0; i < m.Length; i++) m[i] = new Material(m[i]) { mainTexture = other.Texture }; r.sharedMaterials = m; } }
        public void SetResearch(string n, bool on) { SceneObjectView v = Object(n); if (v == null) return; v.Research = on; }
        public void SetEvent(string n, bool on) { SceneEventView v = Event(n); if (v == null) return; v.Active = on; }
        public float? Ground(Vector3 p) => Footing(p, 30, 200, out float y) ? y : (float?)null;
        /// The highest ground between two heights: the floor of the scene, or a float or another moving thing.
        public bool Footing(Vector3 p, float above, float below, out float y) { bool any = Floor.Floor(p, above, below, out y); foreach (SceneObjectView v in Objects) if (v.Machine != null && v.Machine.Floor(p, above, below, out float h) && (!any || h > y)) { any = true; y = h; } return any; }

        /// Free movement on the floor mesh. Walls and blocking events push the player back.
        /// The nearest place around that has room to walk away from, first of all one that can be seen from here.
        public Vector3? Escape(Vector3 from, float radius)
        {
            for (int blind = 0; blind < 2; blind++) for (float r = 40; r <= 900; r += r < 200 ? 20 : 50) for (int a = 0; a < 24; a++)
            {
                Vector3 q = from + Quaternion.Euler(0, a * 15, 0) * Vector3.forward * r; if (!Floor.Floor(q, 60, 200, out float y)) continue; q.y = y; Vector3 up = Vector3.up * radius * 1.8f; if (blind == 0 && Wall.Blocks(from + up, q + up) || Wall.Near(q + up, radius * 1.5f, out _)) continue;
                int free = 0; for (int k = 0; k < 8; k++) { Vector3 d = Quaternion.Euler(0, k * 45, 0) * Vector3.forward, at = q; for (int n = 0; n < 4; n++) at = Move(at, d * 12, radius); at.y = q.y; if ((at - q).magnitude > 40) free++; } if (free >= 5) return q;
            }
            return null;
        }
        public Vector3 Move(Vector3 p, Vector3 step, float radius)
        {
            int parts = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / (radius * 0.5f))); step /= parts;
            for (int i = 0; i < parts; i++) { Vector3 n; if (Try(p, step, radius, out n) || Try(p, new Vector3(step.x, 0, 0), radius, out n) || Try(p, new Vector3(0, 0, step.z), radius, out n)) p = n; else break; }
            return p;
        }
        /// Areas in which the walls of the scene do not count: door openings and landing places of floats.
        public bool Open(Vector3 feet, float radius) { foreach (SceneEventView e in Events) if (e.Active && e.Data.Type == 3 && e.Shape.Holds(feet, radius)) return true; return false; }
        /// Members of the party that a script has made solid.
        public readonly HashSet<Actor> Bodies = new HashSet<Actor>();
        bool Try(Vector3 p, Vector3 step, float radius, out Vector3 n)
        {
            n = p + step; if (step.sqrMagnitude < 1e-8f) return false; foreach (Actor a in Bodies) if (a != null && a.Visible && a != Main.Instance.Player) { Vector3 b = a.transform.position, was = p - b, now = n - b; if (Mathf.Abs(now.y) > 90) continue; was.y = now.y = 0; if (now.magnitude < radius * 2 && now.sqrMagnitude < was.sqrMagnitude) return false; } Vector3 center = n + Vector3.up * (radius * 1.8f); if (!Open(p, radius)) center = Wall.PushOut(center, radius); Vector3 from = p + Vector3.up * (radius * 1.8f); foreach (SceneObjectView v in Objects) if (v.Machine != null) center = v.Machine.PushOut(from, center, radius); foreach (SceneEventView e in Events) if (e.Active && e.Data.Type == 0) center = e.Shape.PushOut(center, radius);
            n.x = center.x; n.z = center.z; if (Floor.Count == 0) return true; if (!Footing(n, 25, 60, out float y)) return false; n.y = y; return true;
        }
    }

    /// A torch, a stove, a candle. The names of the effects say nothing, their pictures do.
    public sealed class Flame
    {
        public SceneObjectView Source; public Vector3 At; public Color Color; public bool Wanted; static readonly System.Text.RegularExpressions.Regex Warm = new System.Text.RegularExpressions.Regex(@"fire|huoba|huolu|zhuhuo|huoguang|huokuai|huo222", System.Text.RegularExpressions.RegexOptions.IgnoreCase), Cold = new System.Text.RegularExpressions.Regex("guihuo|huoguang_blue", System.Text.RegularExpressions.RegexOptions.IgnoreCase); static readonly Dictionary<string, int> Known = new Dictionary<string, int>();
        public static bool Of(string effect, out Color c) { if (!Known.TryGetValue(effect, out int k)) { k = 0; var t = new HashSet<(string, string, string)>(); try { EffectView.Collect(effect, t); } catch (Exception e) { Debug.LogWarning($"effect {effect}: {e.Message}"); } foreach (var x in t) if (Cold.IsMatch(x.Item3)) { k = 2; break; } else if (Warm.IsMatch(x.Item3)) k = 1; Known[effect] = k; } c = k == 2 ? new Color(0.45f, 0.75f, 1) : new Color(1, 0.62f, 0.32f); return k > 0; }
    }

    /// The six original presets, scripted shots and the follow camera.
    public sealed class CameraRig : MonoBehaviour
    {
        /// A small picture of what the camera sees, without the interface.
        public Texture2D Snapshot(int w, int h) { RenderTexture old = Camera.targetTexture, active = RenderTexture.active, r = RenderTexture.GetTemporary(w, h, 24); int mask = Camera.cullingMask; Camera.cullingMask = mask & ~(1 << 5); Camera.targetTexture = r; Camera.Render(); RenderTexture.active = r; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); Camera.targetTexture = old; Camera.cullingMask = mask; RenderTexture.active = active; RenderTexture.ReleaseTemporary(r); return t; }
        static readonly float[,] Modes = { { 225, 26, 538 }, { 180, 18, 249.6f }, { 240, 18, 249.6f }, { 120, 18, 249.6f }, { 180, 18, 480 }, { 225, 7, 293 } };
        /// A battle shakes the picture and may draw its ground view nearer. Both count for the cameras of effects.
        public Vector3 Shake; public float Closer;
        public Camera Camera; public float Yaw = 225, Pitch = 30, Distance = 350; public int Mode; public bool Scripted, Collide = true; public Func<Vector3?> Target; public SceneView Scene; Vector3 _eye, _look, _fromEye, _fromLook, _toEye, _toLook; float _t, _duration; public bool Running => _t < _duration; public Vector3 Looked => _look; float _shown = 350; List<SceneCamera> _shots = new List<SceneCamera>(); /* the wheel changes Distance at once and the view follows it, nearer as smoothly as further away */ float _zoom = 350, _zoomSpeed; bool _held; public float Shown => _shown; public float Roll; float _fromRoll, _toRoll;
        void Awake()
        {
            Camera = gameObject.AddComponent<Camera>(); gameObject.AddComponent<AudioListener>(); Camera.nearClipPlane = 5; Camera.farClipPlane = 44700; Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = Color.black; Camera.fieldOfView = 2 * Mathf.Atan(0.375f) * Mathf.Rad2Deg; Camera.allowHDR = false;
        }
        public static Vector3 Offset(float yaw, float pitch, float distance) { float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad; return Space.V(-Mathf.Sin(y) * Mathf.Cos(p) * distance, Mathf.Sin(p) * distance, -Mathf.Cos(y) * Mathf.Cos(p) * distance); }
        /// Holds a fixed view until something else moves the camera.
        public void Fix(Vector3 eye, Vector3 look) { Scripted = true; _t = _duration = 0; Roll = 0; _eye = eye; _look = look; }
        public void SetMode(int i) { if (i < 0 || i > 5) return; Mode = i; Yaw = Modes[i, 0]; Pitch = Modes[i, 1]; Distance = Modes[i, 2]; _shown = _zoom = Distance; _zoomSpeed = 0; _held = false; _swing = float.NaN; Collide = i == 0 || i == 5; Follow(); Cut = Time.frameCount; }
        public void Follow() { if (Scripted) Cut = Time.frameCount; Scripted = false; _t = _duration = 0; Roll = 0; }
        /// The picture in which the view jumped last.
        public int Cut { get; private set; } = -1; float _swing = float.NaN;
        /// Looks where the leader looks: at once, or, when the view is in sight already, by turning there.
        public void Behind(float yaw, bool now) { _swing = float.NaN; if (now) { Yaw = Mathf.Repeat(yaw, 360); if (Pitch == _fitted) Pitch = _level; _fitted = float.NaN; _fit = true; } else if (Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw)) > 0.5f) _swing = Mathf.Repeat(yaw, 360); }
        bool _fit; float _level, _fitted = float.NaN; Vector3 _fitAt; /* nobody could be seen from behind here */ public bool Kept { get; private set; } public bool Fitted => !float.IsNaN(_fitted);
        /// Whoever comes out of a house has its wall and eaves in the back: the view goes up or down until the leader is in sight and nothing hangs before the camera.
        void Fit()
        {
            _fit = false; Kept = false; if (Scene == null) return; _hung = Scene.Hanging(_look, 170); bool open = !Collide; /* a room is open towards its own view only: from another side the camera has to stay within its walls */ if (open) { if (Clear(Pitch) >= 0.75f) { _hung = null; return; } Collide = true; } float best = Clear(Pitch) + 0.1f, at = Pitch; if (best < 1) foreach (float p in new[] { 18f, 10, 4, 34, 42, 50 }) { float c = Clear(p); if (c > best) { best = c; at = p; } }
            if (open && best < 0.75f) { Collide = false; Yaw = Modes[Mode, 0]; Kept = true; _hung = null; Debug.Log($"[camera] keeps the view of the room, {best:0.00}"); return; }
            if (at != Pitch) { Debug.Log($"[camera] behind at {Yaw:0}: {Pitch:0} -> {at:0}"); _level = Pitch; Pitch = _fitted = at; _fitAt = _look; } _hung = null;
        }
        Collision _hung; /* leaves far from the leader are seen through, the shader does that */ bool Hides(Vector3 a, Vector3 b, float far) => Scene.Solid.Blocks(a, b) || far <= 150 && _hung.Blocks(a, b);
        /// How much can be seen from behind at this height, 0 to 1: the body of the leader counts more than the picture around it.
        float Clear(float pitch)
        {
            Vector3 d = Offset(Yaw, pitch, 1); float hit = Collide ? Scene.Solid.Ray(_look, d, _zoom + 8) : float.MaxValue, far = hit < _zoom + 8 ? Mathf.Clamp(hit - 8, Mathf.Min(60, _zoom), _zoom) : _zoom; Vector3 eye = _look + d * far; Quaternion turn = Quaternion.LookRotation(-d, Vector3.up); Vector3 side = turn * Vector3.right * 14; int seen = 0, open = 0;
            foreach (Vector3 to in new[] { _look + Vector3.up * 10, _look + side, _look - side, _look - Vector3.up * 25, _look - Vector3.up * 50 }) if (!Hides(eye, Vector3.Lerp(eye, to, 0.95f), far)) seen++;
            for (int x = -2; x <= 2; x++) for (int y = -2; y <= 2; y++) { Vector3 way = turn * new Vector3(x * 0.32f, y * 0.18f, 1); if (!Hides(eye, eye + way * far * 0.7f, far)) open++; }
            return 0.6f * seen / 5 + 0.3f * open / 25 + 0.1f * Mathf.Min(1, far / 160);
        }
        public void Prepare(string file) { _shots = new List<SceneCamera>(); if (Scene == null) return; byte[] b = GameData.Read("scenedata.cpk", $"{Scene.World}\\{Scene.Scene}\\{file}.cam"); if (b != null) try { _shots = SceneData.Cameras(b); } catch (Exception e) { Debug.LogWarning($"camera {file}: {e.Message}"); } else Debug.LogWarning($"camera file missing: {file}"); }
        /// Returns true when the shot moves over time.
        public bool Run(string shot)
        {
            SceneCamera c = _shots.Find(s => s.Name.Equals(shot, StringComparison.OrdinalIgnoreCase)); if (c == null) { Debug.LogWarning("camera shot missing: " + shot); return false; }
            Vector3 look = Space.V(c.HasEye ? c.ExtendLookAt : c.LookAt), eye = c.HasEye ? Space.V(c.ExtendEye) : look + Offset(c.Yaw, c.Pitch, c.Distance); bool cut = c.Mode == 1 || !Scripted && c.Mode != 0; Scripted = true; _fromEye = _eye; _fromLook = _look; _fromRoll = Roll; _toEye = eye; _toLook = look; _toRoll = c.Roll; _t = 0; _duration = cut ? 0 : c.Duration; if (cut) { _eye = eye; _look = look; Roll = c.Roll; } return !cut;
        }
        /// All shots of the file, one after the other. Null without any; otherwise it tells when the last one has ended.
        public Func<bool> RunAll() { if (_shots.Count == 0) return null; List<SceneCamera> l = _shots; int i = 0; Run(l[0].Name); return () => { if (Running) return false; if (++i >= l.Count) return true; Run(l[i].Name); return false; }; }
        public void Orbit(float yaw, float pitch, float zoom) { if (yaw != 0) _swing = float.NaN; Yaw = Mathf.Repeat(Yaw + yaw, 360); Pitch = Mathf.Clamp(Pitch + pitch, -20, 80); Distance = Mathf.Clamp(Distance * zoom, 100, Furthest); }
        /// How far the wheel goes. The setting for the range of sight counts here as well, in the measure that it has for everything else: 900 or 600.
        public static float Furthest => SceneView.Sight / 2;
        /// The original picture is 4:3. A wider one shows more at its sides, a narrower one more above and below.
        static float Angle(float aspect) => 2 * Mathf.Atan(0.375f * Mathf.Max(1, 4f / 3f / Mathf.Max(0.1f, aspect))) * Mathf.Rad2Deg;
        void LateUpdate()
        {
            float angle = Angle(Camera.aspect); if (Mathf.Abs(Camera.fieldOfView - angle) > 0.01f) Camera.fieldOfView = angle; if (Scripted) { if (Running) { _t += Time.deltaTime; float k = Mathf.Clamp01(_t / _duration); _eye = Vector3.Lerp(_fromEye, _toEye, k); _look = Vector3.Lerp(_fromLook, _toLook, k); Roll = Mathf.Lerp(_fromRoll, _toRoll, k); } }
            else
            {
                Vector3? t = Target?.Invoke(); if (t.HasValue) _look = t.Value; if (Distance > Furthest) Distance = Furthest; if (_fit) Fit(); /* a few steps away from the wall it is as usual again, unless the player has turned the view */ if (Fitted) { if (Pitch != _fitted) _fitted = float.NaN; else if ((_look - _fitAt).sqrMagnitude > 150 * 150) { Pitch = _fitted = Mathf.MoveTowards(Pitch, _level, 30 * Time.deltaTime); if (Pitch == _level) _fitted = float.NaN; } } if (!float.IsNaN(_swing)) { Yaw = Mathf.MoveTowardsAngle(Yaw, _swing, 360 * Time.unscaledDeltaTime); if (Mathf.Abs(Mathf.DeltaAngle(Yaw, _swing)) < 0.01f) _swing = float.NaN; } Vector3 d = Offset(Yaw, Pitch, 1); _zoom = Mathf.Abs(_zoom - Distance) < 0.05f ? Distance : Mathf.SmoothDamp(_zoom, Distance, ref _zoomSpeed, 0.14f); float want = _zoom;
                if (Collide && Scene != null) { float hit = Scene.Solid.Ray(_look, d, _zoom + 8); if (hit < _zoom + 8) want = Mathf.Clamp(hit - 8, Mathf.Min(60, _zoom), _zoom); }
                /* a wall pulls the view in at once, and lets it go again step by step */ _held |= want < _zoom; _shown = !_held ? _zoom : want < _shown ? want : Mathf.MoveTowards(_shown, want, 600 * Time.deltaTime); if (_shown >= _zoom) _held = false; _eye = _look + d * _shown;
            }
            bool seen = EffectView.Seen(out Vector3 at, out Quaternion turn, Closer); if (seen) { Shader.SetGlobalVector("_See", new Vector4(0, Camera.aspect)); transform.SetPositionAndRotation(at + Shake, turn); return; }
            Shader.SetGlobalVector("_See", new Vector4(Scripted ? 0 : _shown, Camera.aspect)); Vector3 f = _look - _eye; if (f.sqrMagnitude > 1e-4f) transform.SetPositionAndRotation(_eye, Quaternion.LookRotation(f, Vector3.up) * Quaternion.AngleAxis(-Roll, Vector3.forward));
        }
    }
}
