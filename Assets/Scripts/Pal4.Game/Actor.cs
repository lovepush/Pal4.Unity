// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed class ActorModel
    {
        /* a name that begins with @ is a thing, not a person */ static string Cpk(string id) => id[0] == '@' ? "palobject.cpk" : "palactor.cpk"; static string Dir(string id) => id[0] == '@' ? id.Substring(1) : id; static readonly Dictionary<string, ActorModel> Cache = new Dictionary<string, ActorModel>(StringComparer.OrdinalIgnoreCase);
        public string Id; public RwClump Clump; readonly Dictionary<string, ActionClip> _clips = new Dictionary<string, ActionClip>(StringComparer.OrdinalIgnoreCase); readonly List<(int frame, Mesh mesh, Material[] materials, bool skin)> _parts = new List<(int, Mesh, Material[], bool)>(); public float Height = 60; public int Face { get; private set; } = -1; public int FacePart { get; private set; } public int Leg { get; private set; } = -1;
        public static ActorModel Load(string id) { if (Cache.TryGetValue(id, out ActorModel m)) return m; try { m = new ActorModel(id); } catch (Exception e) { Debug.LogWarning($"actor {id}: {e.Message}"); m = null; } Cache[id] = m; return m; }
        // ---- worker thread half: parsing only
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, RwClump> ReadyModels = new System.Collections.Concurrent.ConcurrentDictionary<string, RwClump>(); static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ActionClip> ReadyClips = new System.Collections.Concurrent.ConcurrentDictionary<string, ActionClip>();
        static RwClump ReadModel(string id) { byte[] b = GameData.Read(Cpk(id), $"{Dir(id)}\\{Dir(id)}.dff"); if (b == null) throw new Exception("model missing"); return RenderWare.ReadClump(b); }
        static ActionClip ReadClip(string id, string action) { byte[] b = GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.anm"); return b == null ? null : new ActionClip { Name = action, Animation = RenderWare.ReadAnimation(b), Hold = -1 }.With(GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.amf"), GameData.Read(Cpk(id), $"{Dir(id)}\\{action}.amd")); }
        /// Reads a model, its textures and some actions ahead of time. Problems surface later on the main thread.
        public static void Prepare(string id, IEnumerable<string> actions)
        {
            try { string k = id.ToLowerInvariant(); RwClump c = ReadModel(id); foreach (RwMesh g in c.Geometries) foreach (var p in g.Parts) Textures.Prepare(Cpk(id), Dir(id) + "\\", p.Key.Texture); ReadyModels[k] = c; foreach (string a in actions) { ActionClip clip = ReadClip(id, a); if (clip != null) ReadyClips[k + "|" + a.ToLowerInvariant()] = clip; } } catch (Exception e) when (!(e is OutOfMemoryException)) { }
        }
        /// Forgets everyone except the given models; called between scenes.
        public static void Release(ICollection<string> keep) { var dead = new List<string>(); foreach (string k in Cache.Keys) if (!keep.Contains(k)) dead.Add(k); foreach (string k in dead) Cache.Remove(k); ReadyModels.Clear(); ReadyClips.Clear(); Textures.Release(k => { foreach (string p in keep) if (k.StartsWith("palactor.cpk|" + p + "\\")) return true; return false; }); }
        ActorModel(string id)
        {
            Id = id; Clump = ReadyModels.TryRemove(id.ToLowerInvariant(), out RwClump ready) ? ready : ReadModel(id); float top = 0; Mat[] world = Clump.WorldFrames();
            foreach (RwAtomic a in Clump.Atomics)
            {
                RwMesh g = Clump.Geometries[a.Geometry]; if (!a.Visible || g.Hook.Length > 0 || g.TriangleCount == 0) continue; int n = g.Positions.Length; var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n]; bool skin = g.BoneIndices != null && Clump.Hierarchy.Length > 0;
                for (int i = 0; i < n; i++) { v[i] = Space.V(g.Positions[i]); if (g.Normals != null) nm[i] = Space.V(g.Normals[i]); if (g.Uv0 != null) uv[i] = new Vector2(g.Uv0[i].X, 1 - g.Uv0[i].Y); top = Mathf.Max(top, world[a.Frame].Point(g.Positions[i]).Y); }
                var m = new Mesh { name = id, indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, vertices = v, uv = uv, subMeshCount = g.Parts.Count }; var white = new Color32[n]; for (int i = 0; i < n; i++) white[i] = new Color32(255, 255, 255, 255); m.colors32 = white; if (g.Normals != null) m.normals = nm;
                if (skin)
                {
                    var w = new BoneWeight[n]; for (int i = 0; i < n; i++) w[i] = new BoneWeight { boneIndex0 = g.BoneIndices[i * 4], boneIndex1 = g.BoneIndices[i * 4 + 1], boneIndex2 = g.BoneIndices[i * 4 + 2], boneIndex3 = g.BoneIndices[i * 4 + 3], weight0 = g.BoneWeights[i * 4], weight1 = g.BoneWeights[i * 4 + 1], weight2 = g.BoneWeights[i * 4 + 2], weight3 = g.BoneWeights[i * 4 + 3] };
                    m.boneWeights = w; var bind = new Matrix4x4[Clump.Hierarchy.Length]; for (int i = 0; i < bind.Length; i++) bind[i] = i < g.InverseBind.Length ? Space.M(g.InverseBind[i]) : Matrix4x4.identity; m.bindposes = bind;
                }
                var mats = new Material[g.Parts.Count]; for (int p = 0; p < mats.Length; p++) { List<int> src = g.Parts[p].Value; var idx = new int[src.Count]; for (int i = 0; i < idx.Length; i += 3) { idx[i] = src[i]; idx[i + 1] = src[i + 2]; idx[i + 2] = src[i + 1]; } m.SetTriangles(idx, p); mats[p] = Render.Material(Textures.Get(Cpk(id), Dir(id) + "\\", g.Parts[p].Key.Texture), null, g.Parts[p].Key.Color, Render.Kind.Actor, SceneLook.Default); }
                if (g.Normals == null) m.RecalculateNormals(); for (int p = 0; p < mats.Length; p++) if (Render.TwoLayers(v, g.Parts[p].Value)) mats[p].SetFloat("_Cull", 2); m.RecalculateBounds(); if (g.Leg) Leg = _parts.Count; if (g.Face) { Face = _parts.Count; FacePart = Mathf.Max(0, g.Parts.FindIndex(q => q.Key.Texture == g.FaceTexture)); } _parts.Add((a.Frame, m, mats, skin));
            }
            if (_parts.Count == 0) throw new Exception("no visible geometry"); if (top > 1) Height = top;
        }
        public Transform[] Instantiate(Transform root, List<Renderer> renderers)
        {
            var f = new Transform[Clump.Frames.Count];
            for (int i = 0; i < f.Length; i++)
            {
                RwFrame s = Clump.Frames[i]; var t = new GameObject("f" + i).transform; f[i] = t; t.SetParent(s.Parent < 0 ? root : f[s.Parent], false); Matrix4x4 m = Space.M(s.Local); t.localPosition = m.GetColumn(3); Vector3 y = m.GetColumn(1), z = m.GetColumn(2), x = m.GetColumn(0);
                if (y.sqrMagnitude > 1e-8f && z.sqrMagnitude > 1e-8f) t.localRotation = Quaternion.LookRotation(z, y); t.localScale = new Vector3(x.magnitude * Mathf.Sign(Vector3.Dot(Vector3.Cross(y, z), x)), y.magnitude, z.magnitude);
            }
            var bones = new Transform[Clump.Hierarchy.Length]; for (int i = 0; i < bones.Length; i++) bones[i] = f[Clump.Hierarchy[i]];
            foreach (var p in _parts)
            {
                var o = new GameObject("mesh"); o.transform.SetParent(p.skin ? root : f[p.frame], false); Renderer r;
                if (p.skin) { var k = o.AddComponent<SkinnedMeshRenderer>(); k.sharedMesh = p.mesh; k.bones = bones; k.quality = SkinQuality.Bone4; k.updateWhenOffscreen = true; r = k; } else { o.AddComponent<MeshFilter>().sharedMesh = p.mesh; r = o.AddComponent<MeshRenderer>(); }
                r.sharedMaterials = p.materials; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; renderers.Add(r);
            }
            return f;
        }
        public ActionClip Clip(string action)
        {
            if (string.IsNullOrEmpty(action)) return null; if (_clips.TryGetValue(action, out ActionClip c)) return c;
            if (!ReadyClips.TryRemove((Id + "|" + action).ToLowerInvariant(), out c)) try { c = ReadClip(Id, action); } catch (Exception e) { Debug.LogWarning($"action {Id}/{action}: {e.Message}"); }
            _clips[action] = c; return c;
        }
    }
    public sealed class ActionClip
    {
        public string Name; public RwAnimation Animation; public float Hold = -1; public List<ActionEvent> Events = new List<ActionEvent>(); public Dictionary<string, Dictionary<string, string>> Details;
        public ActionClip With(byte[] events, byte[] details) { try { Events = ActionEvents.Read(events); Hold = ActionEvents.HoldTime(events); if (details != null) Details = ActionEvents.Details(details); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"events of {Name}: {e.Message}"); } return this; }
        public string Detail(string name, string key) => Details != null && Details.TryGetValue(name, out var d) && d.TryGetValue(key, out string v) ? v : "";
    }

    /// A player, NPC or monster: animation, turning, walking to a point.
    public sealed class Actor : MonoBehaviour
    {
        public const float RunSpeed = 169.9f, WalkSpeed = RunSpeed * 0.4f; public ActorModel Model; public string Idle = "C01"; Transform[] _frames; readonly List<Renderer> _renderers = new List<Renderer>();
        ActionClip _clip; float _time, _blend; int _loops, _done; bool _released, _ending, _stay; Quaternion[] _fromQ; Vector3[] _fromP; public string Action => _clip == null ? "" : _clip.Name; public bool Held { get; private set; }
        /// How fast the actions run; running hard is one and a half times as fast with quicker steps.
        public float Tempo = 1; public float Yaw; float _turnTo = float.NaN; Vector3? _target; float _speed; string _moveAction; public bool Moving => _target.HasValue; public bool Turning => !float.IsNaN(_turnTo); public bool Playing => _loops != 0; public Func<Vector3, float?> Ground;
        public static Actor Create(string id, Transform parent, string name)
        {
            ActorModel m = ActorModel.Load(id); var o = new GameObject(name); o.transform.SetParent(parent, false); var a = o.AddComponent<Actor>(); a.Model = m; if (m != null) { a._frames = m.Instantiate(o.transform, a._renderers); int n = m.Clump.Hierarchy.Length; a._fromQ = new Quaternion[n]; a._fromP = new Vector3[n]; if (m.Clip("C01") == null) a.Idle = m.Clip("Z01") != null ? "Z01" : ""; a.Play(a.Idle); } return a;
        }
        /// The marked point of the model with this name (hands, chest, ground), or null.
        public Transform Hook(string name) { if (Model == null || _frames == null) return null; foreach (RwAtomic x in Model.Clump.Atomics) if (Model.Clump.Geometries[x.Geometry].Hook.Equals(name, StringComparison.OrdinalIgnoreCase)) return _frames[x.Frame]; return null; }
        /// Another face for a scene: a texture of the same model folder. Null brings the usual one back.
        public void Emotion(string texture)
        {
            if (Model == null || Model.Face < 0 || Model.Face >= _renderers.Count) return; Renderer r = _renderers[Model.Face]; if (_plain == null) _plain = r.sharedMaterials; if (string.IsNullOrEmpty(texture)) { r.sharedMaterials = _plain; return; } LoadedTexture t = Textures.Get("palactor.cpk", Model.Id + "\\", texture); if (t == null) return; var l = (Material[])_plain.Clone(); int k = Mathf.Clamp(Model.FacePart, 0, l.Length - 1); l[k] = new Material(l[k]) { mainTexture = t.Texture }; r.sharedMaterials = l;
        }
        Material[] _plain, _bare;
        /// A wounded leg: another texture from the folder of the model. Nothing brings the usual one back.
        public void Legs(string texture)
        {
            if (Model == null || Model.Leg < 0 || Model.Leg >= _renderers.Count) return; Renderer r = _renderers[Model.Leg]; if (_bare == null) _bare = r.sharedMaterials; if (string.IsNullOrEmpty(texture)) { r.sharedMaterials = _bare; return; } LoadedTexture t = Textures.Get("palactor.cpk", Model.Id + "\\", texture); if (t == null) return; var l = (Material[])_bare.Clone(); l[0] = new Material(l[0]) { mainTexture = t.Texture }; r.sharedMaterials = l;
        }
        /// Things given into a hand by a script; the same call with null takes them away.
        public void Carry(bool left, SceneObject thing, string effect, string kind)
        {
            foreach (string h in new[] { "hook_LHWeapon", "hook_RHWeapon" }) { Transform t = Hook(h) ?? transform; for (int i = t.childCount - 1; i >= 0; i--) if (t.GetChild(i).name == kind) Destroy(t.GetChild(i).gameObject); } Transform hand = Hook(left ? "hook_LHWeapon" : "hook_RHWeapon") ?? transform, tip = hand;
            if (thing != null) try
            {
                GameData.Split(thing.Directory, out string cpk, out string dir); byte[] b = GameData.Read(cpk, dir + thing.Model + ".dff"); if (b == null) Debug.LogWarning("nothing to carry: " + thing.Model); else { GameObject o = Grasp(left, RenderWare.ReadClump(b), kind, hand, cpk, dir, Render.Kind.Object, thing.Variant, false, thing.Scale); tip = o.transform.Find("tip") ?? o.transform; }
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"carrying {thing.Name}: {e.Message}"); }
            if (!string.IsNullOrEmpty(effect)) { EffectView e = EffectView.Create(effect, tip, tip.position, tip.rotation, 1); if (e != null) e.name = tip == hand ? kind : "glow"; }
        }
        /// A thing in a hand: its own "hook_hand" point meets the hand, turned as in the original engine. Its "hook_effect" point becomes the child "tip".
        static GameObject Grasp(bool left, RwClump c, string name, Transform hand, string cpk, string dir, Render.Kind kind, string texture, bool mirrored, float scale)
        {
            Matrix4x4 grip = Matrix4x4.identity; int end = -1; foreach (RwAtomic x in c.Atomics) { string h = c.Geometries[x.Geometry].Hook; if (h.Equals("hook_hand", StringComparison.OrdinalIgnoreCase)) grip = Space.M(c.Frames[x.Frame].Local).inverse; else if (h.Equals("hook_effect", StringComparison.OrdinalIgnoreCase)) end = x.Frame; }
            c.Frames[0].Local = Mat.Identity; GameObject o = Batch.Create(Batch.Clump(c), name, hand, cpk, dir, kind, SceneLook.Default, string.IsNullOrEmpty(texture) ? null : Textures.Get(cpk, dir, texture)); Quaternion turn = Quaternion.AngleAxis(mirrored && left ? -90 : 90, Vector3.right); if (!left) turn = Quaternion.AngleAxis(180, Vector3.forward) * turn;
            Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, turn, Vector3.one * scale) * grip; o.transform.localPosition = m.GetColumn(3); o.transform.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); o.transform.localScale = Vector3.one * scale;
            if (end >= 0) { Matrix4x4 t = Space.M(c.WorldFrames()[end]); var tip = new GameObject("tip").transform; tip.SetParent(o.transform, false); tip.localPosition = t.GetColumn(3); tip.localRotation = Quaternion.LookRotation(t.GetColumn(2), t.GetColumn(1)); } return o;
        }
        /// Puts a weapon into a hand.
        public bool Hold(bool left, string weapon, string texture, bool mirrored)
        {
            Transform hand = Hook(left ? "hook_LHWeapon" : "hook_RHWeapon"); if (hand == null || string.IsNullOrEmpty(weapon)) return false; Transform old = hand.Find("weapon"); if (old != null) { old.name = "old"; Destroy(old.gameObject); }
            try
            {
                const string cpk = "palweapon.cpk"; string dir = weapon + "\\"; byte[] b = GameData.Read(cpk, $"{dir}{weapon}.dff"); if (b == null) { Debug.LogWarning("weapon missing: " + weapon); return false; } _renderers.AddRange(Grasp(left, RenderWare.ReadClump(b), "weapon", hand, cpk, dir, Render.Kind.Actor, texture, mirrored, 1).GetComponentsInChildren<Renderer>()); return true;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"weapon {weapon}: {e.Message}"); return false; }
        }
        /// Shows or hides what is held in the hands.
        public void Armed(bool on) { foreach (string h in new[] { "hook_LHWeapon", "hook_RHWeapon" }) { Transform t = Hook(h), w = t == null ? null : t.Find("weapon"); if (w != null) w.gameObject.SetActive(on); } }
        public bool Visible { get => gameObject.activeSelf; set => gameObject.SetActive(value); }
        public float Height => Model == null ? 60 : Model.Height;
        public void Place(Vector3 p, float yaw) { transform.position = p; Face(yaw); _target = null; }
        public void Face(float yaw) { Yaw = Mathf.Repeat(yaw, 360); _turnTo = float.NaN; Stand(); transform.rotation = Space.Yaw(Yaw); }
        /// Turns on the spot with steps, as the original does: it plays the walk while it turns and stands still afterwards. In a battle the turn belongs to the blow and has none.
        public bool Steps = true; string _step; float _turnFrom, _turnBy, _turnTime, _turnLength, _stepPace = 1; public int Stepped { get; private set; } public bool Stepping => _step != null;
        public void Turn(float yaw)
        {
            yaw = Mathf.Repeat(yaw, 360); float by = Mathf.DeltaAngle(Yaw, yaw), far = Mathf.Abs(by); if (Turning && Mathf.Abs(Mathf.DeltaAngle(_turnTo, yaw)) < 0.5f) return; if (far < 0.5f) { Face(yaw); return; } _turnTo = yaw; _turnFrom = Yaw; _turnBy = by; _turnTime = 0; _turnLength = !Steps ? far / 480 : 0.15f + far / 300; if (!Steps || Moving || far < 8) return;
            string s = Model?.Clip("C02") != null ? "C02" : Model?.Clip("Z02") != null ? "Z02" : null; if (s == null || !Play(s)) return; _step = s; Stepped++; /* one step for every quarter */ _stepPace = Mathf.Clamp(Mathf.Max(1, Mathf.Round(far / 90)) * _clip.Animation.Duration / 2 / _turnLength, 0.6f, 2);
        }
        void Stand() { if (_step == null) return; bool own = _loops == 0 && _clip != null && _clip.Name.Equals(_step, StringComparison.OrdinalIgnoreCase) && !Moving; _step = null; if (own) Play(Idle); }
        public void TurnTo(Vector3 p) { Vector3 d = p - transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) Turn(Space.YawOf(d)); }
        /// loops 0: repeat quietly (idle, walk); -1: repeat or hold until ended; n: play n times, then idle.
        public bool Play(string action, int loops = 0)
        {
            ActionClip c = Model?.Clip(action); if (c == null) return false; if (loops == 0 && c == _clip && _loops == 0) return true;
            if (_clip != null) { int[] h = Model.Clump.Hierarchy; for (int i = 0; i < h.Length; i++) { _fromQ[i] = _frames[h[i]].localRotation; _fromP[i] = _frames[h[i]].localPosition; } _blend = 0.2f; }
            _clip = c; _time = 0; _loops = loops; _done = 0; _released = _ending = Held = _stay = false; return true;
        }
        /// Plays an action once and keeps its last picture.
        public bool Once(string action) { if (!Play(action, 1)) return false; _stay = true; return true; }
        /// Stands in the last picture of an action, as if it had been played before.
        public void Last(string action) { if (!Once(action)) return; _time = Mathf.Max(0.01f, _clip.Animation.Duration) - 0.0001f; _blend = 0; _done = 1; Held = true; }
        public bool HasHold => _clip != null && _clip.Hold >= 0;
        public bool ReachedHoldOrEnd => _loops == 0 || Held || _done > 0;
        public void Release() { _released = true; Held = false; }
        /// Ends a scripted action at the end of its current pass. True when the actor is idle again.
        public bool End() { if (_loops == 0) return true; _ending = true; if (Held) Release(); if (_done > 0 || _clip == null) { Stop(); return true; } return false; }
        public void Stop() { _loops = 0; Play(Idle); }
        public void MoveTo(Vector3 p, bool run) { _target = p; _speed = run ? RunSpeed : WalkSpeed; _moveAction = run ? "C03" : "C02"; _turnTo = float.NaN; if (!Play(_moveAction)) Play("C02"); }
        public void FinishMove() { if (_target.HasValue) { transform.position = _target.Value; _target = null; Play(Idle); } }
        public void CancelMove() => _target = null;

        void Update()
        {
            float dt = Time.deltaTime;
            if (_target.HasValue)
            {
                Vector3 p = transform.position, d = _target.Value - p; d.y = 0; float m = d.magnitude, s = _speed * dt; if (m > 0.01f) { Yaw = Mathf.MoveTowardsAngle(Yaw, Space.YawOf(d), 900 * dt); transform.rotation = Space.Yaw(Yaw); }
                if (m <= s) { Vector3 e = _target.Value; float? g = Ground?.Invoke(e); if (g.HasValue) e.y = g.Value; transform.position = e; _target = null; Play(Idle); } else { p += d / m * s; float? g = Ground?.Invoke(p); p.y = g ?? Mathf.MoveTowards(p.y, _target.Value.y, s * 0.5f); transform.position = p; }
            }
            else if (Turning) { _turnTime += dt; Yaw = Mathf.Repeat(_turnFrom + _turnBy * Mathf.Clamp01(_turnTime / _turnLength), 360); if (_turnTime >= _turnLength) { Yaw = _turnTo; _turnTo = float.NaN; Stand(); } transform.rotation = Space.Yaw(Yaw); }
            if (_clip == null) return; float len = Mathf.Max(0.01f, _clip.Animation.Duration);
            if (!Held)
            {
                _time += dt * (_step != null && _loops == 0 ? _stepPace : Tempo); if (_loops == -1 && !_released && _clip.Hold >= 0 && _time >= _clip.Hold) { _time = _clip.Hold; Held = true; }
                else if (_time >= len && _stay) { _time = len - 0.0001f; _done = 1; Held = true; } else if (_time >= len) { _done++; if (_loops > 0 && _done >= _loops || _loops != 0 && _ending || _loops == -1 && _released) Stop(); else _time %= len; }
            }
            Pose(dt);
        }
        void Pose(float dt)
        {
            int[] h = Model.Clump.Hierarchy; List<List<AnimKey>> tracks = _clip.Animation.Tracks; float k = 1; if (_blend > 0) { _blend = Mathf.Max(0, _blend - dt); k = 1 - _blend / 0.2f; }
            for (int i = 0; i < h.Length && i < tracks.Count; i++)
            {
                Sample(tracks[i], _time, out Quaternion q, out Vector3 p); if (k < 1) { q = Quaternion.Slerp(_fromQ[i], q, k); p = Vector3.Lerp(_fromP[i], p, k); } Transform t = _frames[h[i]]; t.localRotation = q; t.localPosition = p;
            }
        }
        static void Sample(List<AnimKey> l, float time, out Quaternion q, out Vector3 p)
        {
            int lo = 0, hi = l.Count - 1; while (lo < hi) { int m = (lo + hi + 1) / 2; if (l[m].Time <= time) lo = m; else hi = m - 1; } AnimKey a = l[lo]; q = Space.Q(a.X, a.Y, a.Z, a.W); p = Space.V(a.Pos);
            if (lo + 1 < l.Count) { AnimKey b = l[lo + 1]; float s = b.Time - a.Time; if (s > 1e-6f) { float k = Mathf.Clamp01((time - a.Time) / s); q = Quaternion.Slerp(q, Space.Q(b.X, b.Y, b.Z, b.W), k); p = Vector3.Lerp(p, Space.V(b.Pos), k); } }
        }
    }
}
