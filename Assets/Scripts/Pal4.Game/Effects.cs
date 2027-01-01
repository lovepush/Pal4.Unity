// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// Plays effect.cpk script\*.eft: particles, billboards, cylinders, strips, models and sounds driven by a task list.
    /// Its cameras take over the picture while they run; the newest one shows, and when it stops the one before goes on.
    public sealed class EffectView : MonoBehaviour
    {
        const string Cpk = "effect.cpk"; static readonly ConcurrentDictionary<string, XmlNode> Docs = new ConcurrentDictionary<string, XmlNode>(StringComparer.OrdinalIgnoreCase);
        static float F(XmlNode n, string k, float d = 0) => n.Float("Attr_" + k, d);
        static bool On(XmlNode n, string k, int d = 0) => F(n, k, d) > 0;
        static Vector3 V3(XmlNode n, string k, float d = 0) => new Vector3(F(n, k + "_x", d), F(n, k + "_y", d), F(n, k + "_z", d));
        static Color C(XmlNode n, string k, float d = 255) => new Color(F(n, k + "_Red", d), F(n, k + "_Green", d), F(n, k + "_Blue", d), F(n, k + "_Alpha", d)) / 255f;
        static Vector3 Mirror(Vector3 v) { v.x = -v.x; return v; }
        /// May run on any thread. Null when the package has no such effect.
        public static XmlNode Document(string name)
        {
            return Docs.GetOrAdd(name, n => { byte[] b = GameData.Read(Cpk, $"script\\{n}.eft"); if (b == null) return null; try { return XmlNode.Document(new ByteReader(b)); } catch (Exception e) { Debug.LogWarning($"effect {n}: {e.Message}"); return null; } });
        }
        public static void Collect(string name, HashSet<(string, string, string)> to) { XmlNode d = Document(name); if (d != null) Collect(d, to); }
        static void Collect(XmlNode n, HashSet<(string, string, string)> to)
        {
            foreach (var a in n.Attributes) if (a.Value is string s && s.Length > 0 && a.Key.EndsWith("_Texture") && s.IndexOf('.') > 0) to.Add((Cpk, "tex\\", s)); foreach (XmlNode c in n.Children) Collect(c, to);
        }
        public static EffectView Create(string name, Transform parent, Vector3 position, Quaternion rotation, float scale, int loops = 0)
        {
            XmlNode d = Document(name); if (d == null) { Debug.LogWarning("effect missing: " + name); return null; } var o = new GameObject("effect " + name); o.transform.SetParent(parent, false); o.transform.SetPositionAndRotation(position, rotation); o.transform.localScale = Vector3.one * scale;
            var v = o.AddComponent<EffectView>(); v._loops = loops; v.Build(d); if (loops > 0) v.Soften(); v.Rank(); v.Restart(); return v;
        }
        /// What is played once, a spell or a blow, is there to be looked at: swords, figures, ice and lightning stay sharp wherever they are, and only light, smoke and sparks get soft before and behind the sharp part (LensFeature.cs). What burns all the time is a part of the place or of somebody, and as soft as they are.
        void Soften() { foreach (Item i in _items) i?.Soften(); }
        /// A picture that is nothing but a spot of light or a cloud has no lines that could be lost; the more there is to be seen in it, the sharper it stays.
        static float Soft(LoadedTexture t, bool light) => t == null ? 1 : 1 - Mathf.SmoothStep(0, 1, ((light ? t.Lines.x : Mathf.Max(t.Lines.x, t.Lines.y)) - 0.13f) / 0.13f);
        /// Of a spot of light a little stays where it is, and what stays sharp has a faint halo out of focus.
        static void Dream(Renderer r, float soft) => LensFeature.Apart(r, 0.9f * soft, 0.16f * (1 - soft), true);
        /// What lies in the same place is not drawn by distance, but as the original does it, in the order of the file: first the swarms and pictures that belong behind, then the tubes, each also of the effects inside; then of every effect its models, trails and flashes, its swarms, what comes last, and at the end the effects inside it. Otherwise a red cloud that should cover a blue one becomes pink.
        void Rank()
        {
            int n = 0; var l = new List<Renderer>(); void Put(Item i, bool same) { l.Clear(); if (i is Particles p) p.Drawn(l); else if (i is Ribbon b) b.Drawn(l); else i.T.GetComponentsInChildren(true, l); if (!same) n = Mathf.Min(n + 1, 32000); foreach (Renderer r in l) r.sortingOrder = n; }
            void Within(EffectView v, Action<EffectView> what) { foreach (Item i in v._items) if (i is Nested e && e.View != null) what(e.View); }
            void Early(EffectView v, int layer) { foreach (Item i in v._items) if (i != null && !(i is Nested) && i.Layer == layer) Put(i, false); Within(v, x => Early(x, layer)); }
            void Late(EffectView v) { for (int k = 2; k < 5; k++) { /* models side by side go by distance */ bool model = false; foreach (Item i in v._items) if (i != null && !(i is Nested) && i.Layer == k) { Put(i, model && i is Model); model = i is Model; } } Within(v, Late); }
            Early(this, 0); Early(this, 1); Late(this);
        }

        // ---- things that can be drawn
        abstract class Item
        {
            /* when it is drawn: 0 behind all, 1 tubes, 2 models, trails and flashes, 3 swarms, 4 last */ public int Layer = 2; public Transform T; /* what turns apart from the place and the size of the thing: a strip that is turned before it is stretched, and what rolls while it faces the camera */ public Transform Inner; protected bool Within; public Transform R => Within ? Inner : T; protected GameObject Nest() { Inner = new GameObject("face").transform; Inner.SetParent(T, false); return Inner.gameObject; }
            /// Turns its plane to where the camera is, not along with it: towards the rim of the picture they differ. Upright ones turn about the vertical only.
            protected void Face(Camera cam, bool axis, float roll)
            {
                Vector3 d = T.position - cam.transform.position; if (axis) d.y = 0; if (d.sqrMagnitude < 1e-6f) { d = cam.transform.forward; if (axis) d.y = 0; } if (d.sqrMagnitude > 1e-6f) T.rotation = Quaternion.LookRotation(d, axis ? Vector3.up : cam.transform.up); Inner.localRotation = Quaternion.AngleAxis(roll, Vector3.forward);
            }
            public Color Tint = Color.white; /* a task gives it a colour; "all": what is there already takes it too */ public virtual void Paint(Color c) => Tint = c; public virtual void Whole(bool all) { } protected Color Start0; Vector3 _p, _s; Quaternion _r; public bool Shown; public float Fade = 1, FadeSpeed; public virtual void Show(bool on) { Shown = on; T.gameObject.SetActive(on); } public abstract void Tick(float dt, Camera cam);
            /// Told when it belongs to something that is played once.
            public virtual void Soften() { }
            /// Turning adds up in degrees per axis.
            public Vector3 Degrees; Vector3 _d; public void Turn(Vector3 degrees) { Degrees = degrees; R.localRotation = Space.Euler(new Vec3(degrees.x, degrees.y, degrees.z)); }
            protected void Hold(Quaternion q) => Turn(Space.Degrees(q));
            /// Whether a movement may turn the thing to where it goes; what always looks at the camera, and the cameras, have a direction of their own.
            public virtual bool Aims => true; public void Aim(Quaternion q) => Hold(q);
            /// Goes round a point and comes nearer to it, or with less than nothing leaves it. The original takes over the place only: the thing keeps the direction it has.
            public void Revolve(Quaternion q, Vector3 center, Vector3 nearer) { Vector3 p = center + q * (T.localPosition - center); for (int k = 0; k < 3; k++) if (p[k] > center[k]) p[k] = Mathf.Max(center[k], p[k] - nearer[k]); else if (p[k] < center[k]) p[k] = Mathf.Min(center[k], p[k] + nearer[k]); T.localPosition = p; }
            protected void Pose(Vector3 position, Vector3 degrees, Vector3 scale, Color c) { T.localPosition = _p = Mirror(position); _d = Degrees = degrees; R.localRotation = _r = Space.Euler(new Vec3(degrees.x, degrees.y, degrees.z)); T.localScale = _s = scale; Tint = Start0 = c; }
            public virtual void Reset() { T.localPosition = _p; R.localRotation = _r; Degrees = _d; T.localScale = _s; Tint = Start0; Fade = 1; FadeSpeed = 0; Show(false); }
            public virtual void Decrease(float seconds, bool increase = false) { FadeSpeed = seconds > 0 ? (increase ? -1 : 1) / seconds : 1000; }
            public virtual void Play(int loops) { Show(true); } public virtual void Stop() { Show(false); }
            /// A gentle stop: what is there fades, a swarm and a trail get nothing new and live out. Tells how long that takes.
            public virtual float Ebb() { if (Shown) FadeSpeed = Mathf.Max(0.001f, Fade) / 0.8f; return 0.8f; }
        }
        static readonly int ColorId = Shader.PropertyToID("_Color");
        /// The original changes a picture at most once in every one of its own, sixty in a second, and forgets what is over.
        static float Turns(float fps) => fps > 0 ? Mathf.Max(1, Mathf.Ceil(60 / fps - 0.01f)) / 60 : 0;
        /// The pictures of effects have no smaller copies, as in the original: a wall of light that is seen from the side would else take the mean colour of its picture and tint the whole screen, and thin things would pale.
        static LoadedTexture Picture(string name) => Textures.Get(Cpk, "tex\\", name, false);
        static Material Blend(LoadedTexture t, bool additive)
        {
            Material m = Render.Material(t, null, 0xffffffff, Render.Kind.Glow, SceneLook.Default); m.SetFloat("_DstBlend", additive ? 1 : 10); m.SetFloat("_Cutoff", 0); m.renderQueue = 3100; /* fog lies on places and people, not on effects */ FogView.Free(m); return m;
        }
        static MeshRenderer Shape(GameObject o, Mesh m, Material mat) { o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; GlareFeature.Join(r); LensFeature.Apart(r, 1); return r; }
        /// A picture that faces the camera: its left is on the left of the screen.
        static Mesh Quad(float w, float h, bool centered) { float t = centered ? h / 2 : h, b = centered ? -h / 2 : 0; return Make(new[] { new Vector3(-w / 2, t), new Vector3(-w / 2, b), new Vector3(w / 2, t), new Vector3(w / 2, b) }, new[] { new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 1), new Vector2(1, 0) }, new[] { 0, 2, 1, 1, 2, 3 }); }
        /// A picture that stands in the world. Its left lies where X is small in the original, that is where it is large here. "Flip" lays the picture down: its upper edge runs along the left side.
        static Mesh Strip(float w, float h, bool centered, bool flip) { float t = centered ? h / 2 : h, b = centered ? -h / 2 : 0; return Make(new[] { new Vector3(w / 2, t), new Vector3(w / 2, b), new Vector3(-w / 2, t), new Vector3(-w / 2, b) }, flip ? new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) } : new[] { new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 1), new Vector2(1, 0) }, new[] { 0, 2, 1, 1, 2, 3 }); }
        /// A picture bent to a tube. As in the original it begins half a point of the picture further on, and in its height it ends half a point before the rim, so that the other rim never shows there; only a rolled strip lies on it exactly. "Flip" lays the picture down: it runs from the upper rim to the lower one.
        static Mesh Tube(string picture, bool rolled, int sides, float degrees, float bottom, float top, float h, bool centered, bool flip)
        {
            Texture x = Picture(picture)?.Texture; float hu = x != null ? 0.5f / x.width : 0, hv = x != null ? 0.5f / x.height : 0, half = flip ? hu : hv, from = rolled ? 0 : half, turn = rolled ? 0 : flip ? hv : hu; var rows = new[] { 0, half - from, 1 - half - from, 1 };
            sides = Mathf.Clamp(sides, 3, 128); var v = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>(); float y0 = centered ? -h / 2 : 0;
            for (int i = 0; i <= sides; i++) { float a = degrees * Mathf.Deg2Rad * i / sides, s = Mathf.Sin(a), c = Mathf.Cos(a), u = (float)i / sides + turn; for (int r = 0; r < 4; r++) { float w = Mathf.Lerp(top, bottom, rows[r]), at = Mathf.Clamp(from + rows[r], half, 1 - half); v.Add(new Vector3(-c * w, y0 + h * (1 - rows[r]), s * w)); uv.Add(flip ? new Vector2(at, 1 - u) : new Vector2(u, 1 - at)); if (i < sides && r < 3) { int k = i * 4 + r; idx.AddRange(new[] { k, k + 4, k + 1, k + 1, k + 4, k + 5 }); } } }
            return Make(v.ToArray(), uv.ToArray(), idx.ToArray());
        }
        static Mesh Make(Vector3[] v, Vector2[] uv, int[] idx) { var c = new Color32[v.Length]; for (int i = 0; i < c.Length; i++) c[i] = new Color32(255, 255, 255, 255); var m = new Mesh { vertices = v, uv = uv, colors32 = c, triangles = idx }; m.RecalculateBounds(); return m; }

        sealed class Card : Item
        {
            readonly Material _m; readonly Mesh _mesh; readonly MeshRenderer _r; readonly bool _face, _axis; readonly float _roll; /* which side is seen: 0 both, 1 the one with the picture the wrong way round, 2 the one with it as painted */ readonly int _side; int _sided; /* a strip whose picture is cut into frames, from the lowest row upwards */ readonly int _columns = 1, _rows = 1; readonly float _every; int _column, _row; float _wait; Color _last = new Color(-1, -1, -1, -1); public override bool Aims => !_face; readonly float _soft; public override void Soften() => Dream(_r, _soft);
            public Card(XmlNode n, Transform t)
            {
                T = t; string tex; bool add = On(n, "Auto_AlphaBlend", 1), center = On(n, "Center", 1); Layer = n.Name == "CylinderObject" ? 1 : On(n, "Render_Last", 1) ? 4 : 0;
                if (n.Name == "BillBordObject") { tex = n.Text("Attr_BillBord_Texture"); _mesh = Quad(F(n, "BillBord_Width", 16), F(n, "BillBord_Height", 16), center); _face = true; Nest(); _axis = On(n, "BillBord_AxisBillbord"); _roll = F(n, "BillBord_Rotate_x"); Pose(V3(n, "BillBord_Position"), Vector3.zero, new Vector3(F(n, "BillBord_Scale_Width", 1), F(n, "BillBord_Scale_Height", 1), 1), C(n, "BillBord_Color")); }
                else if (n.Name == "CylinderObject") { tex = n.Text("Attr_Cylinder_Texture"); _mesh = Tube(tex, false, (int)F(n, "Cylinder_BorderNumb", 12), F(n, "Cylinder_Angel", 360), F(n, "Cylinder_Bottom_Raidus", 10), F(n, "Cylinder_Top_Raidus", 10), F(n, "Cylinder_Height", 10), On(n, "Cylinder_Center", 1), On(n, "Cylinder_FlipUV")); Pose(V3(n, "Cylinder_Position"), V3(n, "Cylinder_Rotate"), V3(n, "Cylinder_Scale", 1), C(n, "Cylinder_Vertex_Col")); }
                else { tex = n.Text("Attr_Strip_Texture"); bool ring = On(n, "Strip_Cylinder_Creator"); float h = F(n, "Strip_Height", 10); _side = Mathf.Clamp((int)F(n, "Strip_Cullmode"), 0, 2); if (On(n, "Strip_RS")) { Within = true; Nest(); } _mesh = ring ? Tube(tex, true, (int)F(n, "Strip_Cylinder_Border_Numb", 12), 360, F(n, "Strip_Cylinder_BRadius", 10), F(n, "Strip_Cylinder_TRadius", 10), h, center, On(n, "Strip_FlipUV")) : Strip(F(n, "Strip_Wdith", 10), h, center, On(n, "Strip_FlipUV")); Pose(V3(n, "Strip_Position"), V3(n, "Strip_Rotate"), V3(n, "Strip_Scale", 1), C(n, "Strip_Vertex_Col")); }
                LoadedTexture x = Picture(tex); /* a band or a tube has a form of its own, whatever is painted on it */ _soft = Soft(x, add) * (_face ? 1 : 0.6f); _m = Blend(x, add); _r = Shape((Inner != null ? Inner : t).gameObject, _mesh, _m); if (n.Name != "StripObject" || !On(n, "Strip_Straight_Sequence") || x?.Texture == null) return; float w = F(n, "Strip_Straight_Seq_Width", 16), high = F(n, "Strip_Straight_Seq_Height", 16), fps = F(n, "Strip_Straight_Seq_Fps", 30); if (w <= 0 || high <= 0 || fps <= 0) return; _columns = Mathf.Max(1, (int)(x.Texture.width / w)); _rows = Mathf.Max(1, (int)(x.Texture.height / high)); _every = Turns(fps); _row = _rows - 1; Frame();
            }
            void Frame() { float u = (float)_column / _columns, v = 1 - (float)_row / _rows, du = 1f / _columns, dv = 1f / _rows; _mesh.uv = new[] { new Vector2(u, v), new Vector2(u, v - dv), new Vector2(u + du, v), new Vector2(u + du, v - dv) }; }
            public override void Reset() { base.Reset(); if (_every > 0) { _column = 0; _row = _rows - 1; _wait = 0; Frame(); } }
            public override void Tick(float dt, Camera cam)
            {
                Color c = Tint; c.a *= Fade; if (c != _last) { _last = c; _m.SetColor(ColorId, c); } if (_face) { Face(cam, _axis, _roll + Degrees.x); /* one whose size has gone below nothing shows its back, and that is not drawn */ _r.enabled = T.localScale.x * T.localScale.y >= 0; return; }
                if (_every > 0) { _wait += dt; bool step = false; while (_wait >= _every - 1e-4f) { _wait -= _every; step = true; if (++_column >= _columns) { _column = 0; if (--_row < 0) _row = _rows - 1; } } if (step) Frame(); }
                if (_side > 0) { /* here a mirrored thing keeps its front, in the original it does not */ int side = _r.transform.localToWorldMatrix.determinant < 0 ? 3 - _side : _side; if (side != _sided) { _sided = side; _m.SetFloat("_Cull", side); } }
            }
        }
        sealed class Model : Item
        {
            bool _sharp; public override void Soften() { _sharp = true; _last = new Color(-1, -1, -1, -1); } readonly List<(Material m, Color c, bool solid, Renderer r)> _m = new List<(Material, Color, bool, Renderer)>(); Color _last = new Color(-1, -1, -1, -1); readonly Actor _alive; public Actor Alive => _alive;
            public Model(XmlNode n, Transform t)
            {
                T = t; Pose(V3(n, "Clump_Position"), V3(n, "Clump_Rotate"), V3(n, "Clump_Scale", 1), C(n, "Clump_Color")); string f = "clump\\" + n.Text("Attr_Clump_FileName"); int cut = f.LastIndexOf('\\'); byte[] b = GameData.Read(Cpk, f + ".dff"); if (b == null) return;
                /* cranes, butterflies: a creature with bones and a movement of its own */ if (GameData.Has(Cpk, f + ".anm")) { _alive = Actor.Create("#" + f, t, "model"); if (_alive.Model != null && _alive.Model.Clip(f.Substring(cut + 1)) != null) { _alive.Play(_alive.Idle = f.Substring(cut + 1)); return; } Destroy(_alive.gameObject); _alive = null; }
                try
                {
                    string dir = f.Substring(0, cut + 1); RwClump cl = RenderWare.ReadClump(b); if (cl.Frames.Count > 0) cl.Frames[0].Local = Mat.Identity;
                    GameObject o = Batch.Create(Batch.Clump(cl), "model", t, Cpk, dir, Render.Kind.Object, SceneLook.Default, asIs: true);
                    foreach (MeshRenderer r in o.GetComponentsInChildren<MeshRenderer>()) { GlareFeature.Join(r); Material mat = r.sharedMaterial; FogView.Free(mat); bool solid = mat.renderQueue == 2000; /* a shell of ice or light: seen from outside only, and it hides what is behind it, its own far side too, as in the original; what is not there at all hides nothing */ mat.SetFloat("_Cull", 2); mat.SetFloat("_ZWrite", 1); mat.SetFloat("_Cutoff", 0.002f); _m.Add((mat, mat.GetColor(ColorId), solid, r)); }
                }
                catch (Exception e) { Debug.LogWarning($"effect model {f}: {e.Message}"); }
            }
            public override void Tick(float dt, Camera cam)
            {
                Color tint = Tint; tint.a *= Fade; if (tint == _last) return; _last = tint; bool blend = tint.a < 0.99f; if (_alive != null) { _alive.SetAlpha(tint.a); return; }
                foreach (var p in _m)
                {
                    Color c = p.c * tint; p.m.SetColor(ColorId, c);
                    bool thin = blend || !p.solid; p.m.SetFloat("_SrcBlend", thin ? 5 : 1); p.m.SetFloat("_DstBlend", thin ? 10 : 0); p.m.renderQueue = thin ? 3100 : 2000; if (thin) p.m.EnableKeyword("_PAL4_CLIP"); else p.m.DisableKeyword("_PAL4_CLIP"); /* a solid thing that belongs to the place is in the picture of the depths */ if (_sharp || thin) LensFeature.Apart(p.r, _sharp ? 0 : 1); else LensFeature.Among(p.r);
                }
            }
        }
        sealed class Noise : Item
        {
            readonly string _file; public Noise(XmlNode n, Transform t) { T = t; Pose(Vector3.zero, Vector3.zero, Vector3.one, Color.white); string s = n.Text("Attr_Sound3D_SoundFile"); int d = s.LastIndexOf('.'); _file = d > 0 ? s.Substring(0, d) : s; }
            /* as in the original it is as loud from everywhere; begun again it stops the one before, and what goes round ends with the effect */ int _cue; bool _round; void Cut() { if (_cue != 0 && Main.Instance != null) Main.Instance.Sound.Cut(_cue); _cue = 0; } public void Quiet() { if (_round) Cut(); }
            public override void Tick(float dt, Camera cam) { } public override void Reset() { Cut(); base.Reset(); } public override void Show(bool on) { if (!on) Quiet(); base.Show(on); } public override void Play(int loops) { base.Play(loops); Cut(); _round = loops <= 0; if (_file.Length > 0) _cue = Main.Instance.Sound.Effect(_file, _round ? 0 : 1); }
        }
        sealed class Nested : Item
        {
            readonly EffectView _v; public Nested(XmlNode n, Transform t, EffectView up) { T = t; Pose(V3(n, "EffectObject_Position"), V3(n, "EffectObject_Rotate"), V3(n, "EffectObject_Scale", 1), Color.white); XmlNode e = n.Child("Effect"); if (e != null) { _v = t.gameObject.AddComponent<EffectView>(); _v._child = true; _v._above = up; _v.Message = up.Say; _v.Build(e); } }
            public override void Soften() => _v?.Soften(); public EffectView View => _v; public void Drawn(List<Renderer> l) { if (_v != null) _v.Drawn(l); } public bool Paused; public override void Reset() { base.Reset(); Paused = false; } public bool Filming => _v != null && _v.Filming; public void Cut() { if (_v != null) _v.Cut(); } public void Quiet() { if (_v != null) _v.Quiet(); } public override float Ebb() => _v != null && Shown && !_v.Finished ? _v.Ebb() : 0;
            public override void Tick(float dt, Camera cam) { if (Shown && !Paused && _v != null) _v.Step(dt, cam); } public override void Play(int loops) { base.Play(loops); Paused = false; if (_v != null) { _v._loops = loops; _v.Restart(); } } public override void Show(bool on) { base.Show(on); if (!on && _v != null) _v.Hide(); } public override void Decrease(float s, bool increase = false) { if (_v != null) foreach (Item i in _v._items) i?.Decrease(s, increase); }
        }

        // ---- cameras
        static readonly List<Eye> Running = new List<Eye>(); static float _slow = 1; static EffectView _slowBy;
        /// The view of the newest running camera, or false. "Closer" draws the lowest one, the ground view of a battle, nearer to what it looks at.
        /* an effect holds the camera */ public static bool Watched { get { foreach (var e in Running) if (e.T != null) return true; return false; } } /* for the tests: nobody looks through them */ public static bool Blind; public static bool Seen(out Vector3 eye, out Quaternion turn, float closer = 0) { Running.RemoveAll(e => e.T == null); eye = default; turn = default; if (Running.Count == 0 || Blind) return false; Look(Running.Count - 1, out eye, out turn, closer); return true; }
        /// A camera that shakes moves the picture of the one below it, which goes on with its own way.
        static void Look(int i, out Vector3 eye, out Quaternion turn, float closer) { Eye e = Running[i]; if (e.Adds && i > 0) { Look(i - 1, out eye, out turn, closer); eye += e.Shift; } else e.View(out eye, out turn, i == 0 ? closer : 0); }
        public static int Cameras => Running.Count;
        static void Slow(float to, EffectView by) { if (to <= 0) to = 1; Time.timeScale = Time.timeScale / _slow * to; _slow = to; _slowBy = to == 1 ? null : by; }
        /// Whether one of its cameras is running.
        public bool Filming { get { foreach (Item i in _items) if (i is Eye e && Running.Contains(e) || i is Nested n && n.Filming) return true; return false; } }
        /* for the tests: how its cameras hold the picture, and whether they look at a point */ public IEnumerable<(bool locked, Quaternion turn)> Views { get { foreach (Item i in _items) if (i is Eye e) { if (e.Adds) continue; e.View(out _, out Quaternion q, 0); yield return (e.Lock, q); } else if (i is Nested n && n.View != null) foreach (var x in n.View.Views) yield return x; } }
        /// Stops the cameras of this effect and brings time back to its usual pace.
        public void Cut() { foreach (Item i in _items) { if (i is Eye e) Running.Remove(e); (i as Nested)?.Cut(); } if (_slowBy == this) Slow(1, this); }
        readonly Dictionary<string, Func<Vector3>> _live = new Dictionary<string, Func<Vector3>>(); readonly Dictionary<string, Vector3> _was = new Dictionary<string, Vector3>();
        /// Tells the effect where one of its named targets is now.
        public EffectView Target(string name, Func<Vector3> at) { _live[name] = at; return this; } /* played once and forgotten */ public EffectView Loose() { Released = _loops > 0; return this; }
        /// How far a named target has moved from where the author of the effect had it, in the space of the effect.
        Vector3 Moved(string name) { for (EffectView v = this; v != null; v = v._above) if (v._live.TryGetValue(name, out Func<Vector3> at)) return transform.InverseTransformPoint(at()) - (_was.TryGetValue(name, out Vector3 w) ? w : Vector3.zero); return Vector3.zero; }
        sealed class Eye : Item
        {
            public override bool Aims => false; readonly EffectView _v; readonly bool _add, _locked; public bool Lock; public readonly Vector3 Look; readonly string _target; Vector3 _eye; Quaternion _turn = Quaternion.identity;
            public Eye(XmlNode n, Transform t, EffectView v)
            {
                T = t; _v = v; _add = On(n, "Camera_Inherit_Current"); _locked = Lock = !_add && On(n, "Camera_Lock_LookAt"); Look = V3(n, "Camera_LookAt"); _target = F(n, "Camera_Target_Mode") == 1 ? n.Text("Attr_Camera_Target_Name") : "";
                Pose(_add ? Vector3.zero : new Vector3(F(n, "Camera_Position_X"), F(n, "Camera_Position_Y"), F(n, "Camera_Position_Z")), _add || Lock ? Vector3.zero : new Vector3(F(n, "Camera_Pitch"), F(n, "Camera_Yaw"), F(n, "Camera_Roll")), Vector3.one, Color.white);
            }
            public override void Reset() { base.Reset(); Lock = _locked; Running.Remove(this); } public override void Show(bool on) { base.Show(on); if (!on) Running.Remove(this); } public override void Tick(float dt, Camera cam) { }
            public override void Play(int loops) { base.Show(true); EffectView top = _v; while (top._above != null) top = top._above; Running.Remove(this); if (!top._films && top.Lens == null) return; Transform c = top.Lens != null ? top.Lens.transform : Main.Instance.Rig.transform; _eye = c.position; _turn = c.rotation; Running.Add(this); } public override void Stop() => Running.Remove(this); public override float Ebb() => 0;
            /// A camera that is turned no longer follows its point, but starts from the direction it has.
            /* the height of the shaking in this picture. In a picture without any the original has a step of one unit up and forward */ float _sway; int _swayed = -9; public bool Adds => _add; public void Sway(float y) { _sway = y; _swayed = Time.frameCount; } public Vector3 Shift => Time.frameCount - _swayed <= 1 ? new Vector3(0, _sway, 0) : new Vector3(0, 1, 1);
            public void Release() { if (!Lock) return; View(out _, out Quaternion q, 0); Lock = false; Hold(Quaternion.Inverse(T.parent.rotation) * q); }
            /// One that looks at a point stands upright. The original forgets the three angles of such a camera when it reads them; in CA12 to CA14 they are those of the editor, half a turn over the top and half a turn back, and the last one alone would put the fight on its head.
            public void View(out Vector3 eye, out Quaternion turn, float closer)
            {
                if (_add) { eye = _eye + Shift; turn = _turn; return; } eye = T.position; turn = T.rotation; if (!Lock) return; Vector3 at = Mirror(Look); if (_target.Length > 0) at += _v.Moved(_target); at = _v.transform.TransformPoint(at); eye = Vector3.Lerp(eye, at, closer); Vector3 d = at - eye; if (d.sqrMagnitude > 1e-4f) turn = Quaternion.LookRotation(d, Vector3.up);
            }
        }
        /// Copies of a moving thing that stay behind it and fade.
        sealed class Ghosts
        {
            readonly List<(GameObject o, Material[] m, Color[] c)> _g = new List<(GameObject, Material[], Color[])>(); readonly List<float> _age = new List<float>(); readonly float _life, _every; float _wait; readonly Item _of;
            public Ghosts(Item of, float life, float fps, int count)
            {
                _of = of; _life = Mathf.Max(0.01f, life); /* a new one only in the picture after the time between two is over */ _wait = _every = (Mathf.Floor(60 / Mathf.Max(1, fps) + 0.01f) + 1) / 60; for (int i = 0; i < Mathf.Clamp(count, 1, 64); i++)
                {
                    GameObject o = Instantiate(of.T.gameObject); o.name = "ghost"; o.SetActive(false); var l = new List<Material>(); foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = new Material(r.sharedMaterial); l.Add(r.sharedMaterial); } _g.Add((o, l.ToArray(), l.ConvertAll(m => m.GetColor("_Color")).ToArray())); _age.Add(_life);
                }
            }
            public void Step(float dt)
            {
                for (int i = 0; i < _age.Count; i++) _age[i] += dt; /* the first comes when the time between two is over, not at once */ if ((_wait -= dt) <= 1e-4f) { _wait = Mathf.Max(0, _wait + _every); int last = _g.Count - 1; var g = _g[last]; _g.RemoveAt(last); _age.RemoveAt(last); if (g.o == null) return; g.o.transform.SetPositionAndRotation(_of.T.position, _of.T.rotation); g.o.transform.localScale = _of.T.lossyScale; if (_of.Inner != null) g.o.transform.Find("face").localRotation = _of.Inner.localRotation; int k = 0; Renderer[] own = g.o.GetComponentsInChildren<Renderer>(true); foreach (Renderer r in _of.T.GetComponentsInChildren<Renderer>(true)) if (k < g.c.Length) { own[k].enabled = r.enabled; if (r.sharedMaterial.HasProperty("_Cull")) g.m[k].SetFloat("_Cull", r.sharedMaterial.GetFloat("_Cull")); g.c[k++] = r.sharedMaterial.GetColor("_Color"); } _g.Insert(0, g); _age.Insert(0, dt); }
                for (int i = 0; i < _g.Count; i++) { var g = _g[i]; if (g.o == null) continue; bool on = _of.Shown && _age[i] < _life; if (g.o.activeSelf != on) g.o.SetActive(on); if (on) for (int k = 0; k < g.m.Length; k++) { Color c = g.c[k]; c.a *= (1 - (float)i / _g.Count) * (1 - _age[i] / _life); g.m[k].SetColor("_Color", c); } }
            }
            public void Free() { foreach (var g in _g) { foreach (Material m in g.m) Destroy(m); if (g.o != null) { g.o.SetActive(false); Destroy(g.o); } } _g.Clear(); _age.Clear(); }
        }
        /// A way through given points: a closed smooth curve, or straight from one to the next.
        static List<Vector3> Track(XmlNode n)
        {
            var p = new List<Vector3>(); foreach (XmlNode c in n.Children) if (c.Name.IndexOf("Track_Position", StringComparison.Ordinal) >= 0) p.Add(Mirror(V3(c, "Task_Track_Position"))); int k = p.Count; if (k < 4 || (int)F(n, "Task_Track_Type") != 2) return p; var c0 = new Vector3[k]; int[] w = { 2, -7, 26, -97, 362, -97, 26, -7, 2, -1 };
            if (k >= w.Length) for (int i = 0; i < k; i++) { for (int j = 0; j < w.Length; j++) c0[i] += p[(i + k - 4 + j) % k] * (w[j] / 209f); } else { for (int i = 0; i < k; i++) c0[i] = p[i]; for (int turn = 0; turn < 60; turn++) for (int i = 0; i < k; i++) c0[i] = (6 * p[i] - c0[(i + k - 1) % k] - c0[(i + 1) % k]) / 4; }
            int all = k * (On(n, "Task_Track_Sample", 1) ? Mathf.Clamp((int)F(n, "Task_Track_Sample_Coeff", 4), 0, 32) + 1 : 1); var l = new List<Vector3>(); for (int s = 0; s <= all; s++) { float at = (float)s / all * k; int i = (int)at; float u = at - i, v = 1 - u; l.Add((v * v * v * c0[(i + k - 1) % k] + (3 * u * u * u - 6 * u * u + 4) * c0[i % k] + (-3 * u * u * u + 3 * u * u + 3 * u + 1) * c0[(i + 1) % k] + u * u * u * c0[(i + 2) % k]) / 6); }
            return l;
        }

        /// A ribbon in the world that is written anew every frame.
        abstract class Ribbon : Item
        {
            protected readonly List<Vector3> V = new List<Vector3>(); protected readonly List<Color32> Cs = new List<Color32>(); protected readonly List<Vector2> Uv = new List<Vector2>(); readonly List<int> _i = new List<int>(); readonly Mesh _mesh = new Mesh(); GameObject _o; /* half a pixel: the picture repeats and would show its other end at the rim */ Vector2 _rim;
            protected void Begin(string texture, bool add) { _mesh.MarkDynamic(); _o = new GameObject("ribbon"); LoadedTexture x = Picture(texture); if (x?.Texture != null) _rim = new Vector2(0.5f / x.Texture.width, 0.5f / x.Texture.height); Shape(_o, _mesh, Blend(x, add)); _o.SetActive(false); }
            /// Two edges make one piece; the picture runs along it.
            protected void Piece(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, float u0, float u1, Color c0, Color c1, Color? last = null) { u0 = Mathf.Clamp(u0, _rim.x, 1 - _rim.x); u1 = Mathf.Clamp(u1, _rim.x, 1 - _rim.x); float top = 1 - _rim.y, low = _rim.y; int n = V.Count; V.Add(a0); V.Add(a1); V.Add(b0); V.Add(b1); Uv.Add(new Vector2(u0, top)); Uv.Add(new Vector2(u0, low)); Uv.Add(new Vector2(u1, top)); Uv.Add(new Vector2(u1, low)); Cs.Add(c0); Cs.Add(c0); Cs.Add(c1); Cs.Add(last ?? c1); _i.Add(n); _i.Add(n + 2); _i.Add(n + 1); _i.Add(n + 1); _i.Add(n + 2); _i.Add(n + 3); }
            public void Drawn(List<Renderer> l) { if (_o != null) l.Add(_o.GetComponent<Renderer>()); } public override void Soften() => Dream(_o.GetComponent<Renderer>(), 0);
            protected void Write() { _mesh.Clear(); if (V.Count > 0) { _mesh.SetVertices(V); _mesh.SetColors(Cs); _mesh.SetUVs(0, Uv); _mesh.SetTriangles(_i, 0); } V.Clear(); Cs.Clear(); Uv.Clear(); _i.Clear(); }
            public override void Show(bool on) { base.Show(on); if (_o != null) _o.SetActive(on); }
            public void Free() { if (_o != null) { Destroy(_o.GetComponent<MeshRenderer>().sharedMaterial); Destroy(_o); } Destroy(_mesh); }
        }
        /// The trail of a moving edge; that of a weapon runs between two points of its blade.
        sealed class Trail : Ribbon
        {
            struct Edge { public Vector3 A, B; public float Left; } readonly List<Edge> _e = new List<Edge>(); readonly float _life, _half, _every; readonly bool _ends; readonly Transform _a, _b; bool _begun, _shut; Vector3 _wasA, _wasB; float _wait;
            public Trail(XmlNode n, Transform t, Transform a = null, Transform b = null) { T = t; _a = a; _b = b; Pose(V3(n, "StripSystem_Position"), V3(n, "StripSystem_Rotate"), V3(n, "StripSystem_Scale", 1), C(n, "StripSystem_Color")); _life = F(n, "StripSystem_Life"); _half = F(n, "StripSystem_Width") / 2; float fps = F(n, "StripSystem_Fps"); _every = fps > 0 ? 1 / fps : 0; _ends = On(n, "StripSystem_Sample"); Begin(n.Text("Attr_StripSystem_Texture"), On(n, "StripSystem_AlphaBlend")); }
            public int Edges => _e.Count; public override float Ebb() { _shut = true; return _life; } public override void Reset() { base.Reset(); _e.Clear(); _begun = _shut = false; _wait = 0; } public override void Show(bool on) { base.Show(on); if (!on) { _e.Clear(); _begun = false; } }
            public override void Tick(float dt, Camera cam)
            {
                if (_life <= 0 || _half <= 0 && _a == null) return; for (int i = _e.Count - 1; i >= 0; i--) { Edge e = _e[i]; e.Left -= dt; if (e.Left <= 0) _e.RemoveAt(i); else _e[i] = e; }
                /* what stands still leaves nothing */ _wait += dt; if (!_shut && (_wait >= _every || !_begun)) { _wait = 0; var e = new Edge { A = _a != null ? _a.position : T.TransformPoint(new Vector3(_half, 0, 0)), B = _b != null ? _b.position : T.TransformPoint(new Vector3(-_half, 0, 0)), Left = _life }; if (!_begun || (e.A - _wasA).sqrMagnitude > 1e-8f || (e.B - _wasB).sqrMagnitude > 1e-8f) { _e.Insert(0, e); _begun = true; _wasA = e.A; _wasB = e.B; } }
                int last = _e.Count - 1; Color Shade(Edge e) { Color c = Tint; c.a *= Fade * e.Left / _life; return c; } if (last > 0 && _ends) Piece(_e[0].A, _e[0].B, _e[last].A, _e[last].B, 0, 1, Shade(_e[0]), Shade(_e[last]), Shade(_e[0])); else for (int i = 0; i < last; i++) Piece(_e[i].A, _e[i].B, _e[i + 1].A, _e[i + 1].B, (float)i / last, (i + 1f) / last, Shade(_e[i]), Shade(_e[i + 1]), /* as the original has it: the fourth corner takes the shade of the front */ Shade(_e[i])); Write();
            }
        }
        /// Lightning: a crooked band between two points that takes a new shape a few times per second.
        sealed class Bolt : Ribbon
        {
            readonly Vector3 _to; readonly float _every; readonly Vector2 _range, _wide, _step; readonly bool _narrow, _widen, _hold; readonly int _smooth; float _wait; readonly List<(Vector3 a, Vector3 b)> _p = new List<(Vector3, Vector3)>();
            public Bolt(XmlNode n, Transform t)
            {
                T = t; Pose(V3(n, "Thunder_Position"), V3(n, "Thunder_Rotate"), V3(n, "Thunder_Scale", 1), C(n, "Thunder_Color")); _to = V3(n, "Thunder_Target"); float fps = F(n, "Thunder_Fps"); _every = fps > 0 ? 1 / fps : 0; _range = new Vector2(F(n, "Thunder_MinRange"), F(n, "Thunder_MaxRange")); _wide = new Vector2(F(n, "Thunder_Section_Min_Width"), F(n, "Thunder_Section_Max_Width")); _step = new Vector2(F(n, "Thunder_Section_Min_Height"), F(n, "Thunder_Section_Max_Height"));
                _hold = On(n, "Thunder_Lock_Target"); _narrow = On(n, "Thunder_Size_Gradual"); _widen = On(n, "Thunder_Range_Gradual"); _smooth = On(n, "Thunder_Sample") ? Mathf.Clamp((int)F(n, "Thunder_Sample_Coeff", 4), 0, 16) : 0; Begin(n.Text("Attr_Thunder_Texture"), On(n, "Thunder_AlphaBlend"));
            }
            static float R(Vector2 r) => Mathf.Lerp(r.x, r.y, UnityEngine.Random.value);
            /// All measures are shares of the length. Along Y, from the start to the end.
            void Grow()
            {
                _p.Clear(); float y = 0; for (int guard = 0; guard < 200; guard++)
                {
                    float w = (_narrow ? _wide.y : R(_wide)) / 2, r = _widen ? _range.x : R(_range); if (guard == 0) { _p.Add((new Vector3(-w, 0, 0), new Vector3(w, 0, 0))); continue; } float left = 1 - y; if (left <= 1e-4f) break; float s = left >= _step.y ? R(_step) : left; if (s <= 1e-4f) break; y += s; Vector3 c = _hold && y > 1 - 1e-4f ? new Vector3(0, 1, 0) : new Vector3(R(new Vector2(-r, r)), y, R(new Vector2(-r, r))); _p.Add((c - new Vector3(w, 0, 0), c + new Vector3(w, 0, 0)));
                }
                int n = _p.Count; if (n < 2) return; float thin = (_wide.y - _wide.x) / (n - 1) / 2, more = (_range.y - _range.x) / (n - 1); for (int i = 0; i < n; i++) { var p = _p[i]; if (_narrow) { p.a.x += i * thin; p.b.x -= i * thin; } if (_widen && i > 0 && !(_hold && i == n - 1)) { var d = new Vector3(UnityEngine.Random.Range(-more, more) * i, 0, UnityEngine.Random.Range(-more, more) * i); p.a += d; p.b += d; } _p[i] = p; }
                if (_smooth < 2 || n < 4) return; var raw = new List<(Vector3 a, Vector3 b)>(_p); _p.Clear(); int all = Mathf.Min(400, _smooth * n); Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) => 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                for (int i = 0; i < all; i++) { float at = (float)i / (all - 1) * (n - 1); int k = Mathf.Min(n - 2, (int)at); float t = at - k; var q0 = raw[Mathf.Max(0, k - 1)]; var q1 = raw[k]; var q2 = raw[k + 1]; var q3 = raw[Mathf.Min(n - 1, k + 2)]; _p.Add((Bend(q0.a, q1.a, q2.a, q3.a, t), Bend(q0.b, q1.b, q2.b, q3.b, t))); }
            }
            public override void Reset() { base.Reset(); _wait = 0; _p.Clear(); }
            public override void Tick(float dt, Camera cam)
            {
                _wait -= dt; if (_wait <= 0 || _p.Count == 0) { _wait = _every; Grow(); } Vector3 from = T.position, to = T.TransformPoint(Mirror(_to)), d = to - from; float len = d.magnitude; if (len < 0.01f || _p.Count < 2) { Write(); return; } Vector3 up = d / len, see = (cam.transform.position - from).normalized, right = Vector3.Cross(up, see); if (right.sqrMagnitude < 1e-6f) right = Vector3.right; right.Normalize(); see = Vector3.Cross(right, up);
                Vector3 W(Vector3 p) => from + (right * p.x + up * p.y + see * p.z) * len; Color c = Tint; c.a *= Fade; for (int i = 0; i + 1 < _p.Count; i++) Piece(W(_p[i].a), W(_p[i].b), W(_p[i + 1].a), W(_p[i + 1].b), 0, 1, c, c); Write();
            }
        }
        /// A picture cut into frames that run from the upper left corner.
        sealed class Flipbook : Item
        {
            readonly Material _m; readonly Mesh _mesh; readonly MeshRenderer _r; readonly bool _axis; readonly float _roll, _every, _u = 1, _v = 1; readonly int _columns = 1, _rows = 1; int _at; float _wait; readonly Vector2[] _uv = new Vector2[4]; Color _last = new Color(-1, -1, -1, -1);
            public Flipbook(XmlNode n, Transform t)
            {
                T = t; float w = F(n, "SequenceAnim_SubTexWidth", 16), h = F(n, "SequenceAnim_SubTexHeight", 16); Pose(new Vector3(F(n, "SequenceAnim_Position_X"), F(n, "SequenceAnim_Position_Y"), F(n, "SequenceAnim_Position_Z")), Vector3.zero, new Vector3(F(n, "SequenceAnim_Scale_SubTexWidth", 1), F(n, "SequenceAnim_Scale_SubTexHeight", 1), 1), C(n, "SequenceAnim_Color")); _axis = On(n, "SequenceAnim_AxisBillbord"); _roll = F(n, "SequenceAnim_Rotate_x"); _every = Turns(F(n, "SequenceAnim_FPS", 60));
                LoadedTexture x = Picture(n.Text("Attr_SequenceAnim_Texture")); if (x != null && x.Texture != null && w > 0 && h > 0) { _columns = Mathf.Max(1, (int)(x.Texture.width / w)); _rows = Mathf.Max(1, (int)(x.Texture.height / h)); _u = Mathf.Min(1, w / x.Texture.width); _v = Mathf.Min(1, h / x.Texture.height); } _mesh = Quad(w, h, On(n, "Center", 1)); _m = Blend(x, On(n, "Auto_AlphaBlend", 1)); _r = Shape(Nest(), _mesh, _m); Turn();
            }
            public override void Soften() => Dream(_r, 0);
            /* it begins in the lowest row of the picture and goes upwards, row by row */ void Turn() { int c = _at % _columns, r = _at / _columns % _rows; float u = c * _u, v = r * _v; _uv[0] = new Vector2(u, v + _v); _uv[1] = new Vector2(u, v); _uv[2] = new Vector2(u + _u, v + _v); _uv[3] = new Vector2(u + _u, v); _mesh.uv = _uv; }
            public override void Reset() { base.Reset(); _at = 0; _wait = 0; Turn(); }
            public override void Tick(float dt, Camera cam)
            {
                if (_every > 0) { _wait += dt; bool step = false; while (_wait >= _every - 1e-4f) { _wait -= _every; _at = (_at + 1) % (_columns * _rows); step = true; } if (step) Turn(); } Color c = Tint; c.a *= Fade; if (c != _last) { _last = c; _m.SetColor(ColorId, c); } Face(cam, _axis, _roll + Degrees.x); _r.enabled = T.localScale.x * T.localScale.y >= 0;
            }
        }

        /// The original emitter: birth in a box, tube or ball, straight flight with a pull along Y, linear colour and size.
        sealed class Particles : Item
        {
            struct P { public float Age, Life, Spin, Angle, Ph; public Vector3 At, V; public Color C0, C1; public Vector2 S0, S1; }
            readonly List<P> _p = new List<P>(); readonly XmlNode _n; readonly Mesh _mesh = new Mesh(); readonly GameObject _o; readonly int _max, _emit, _emitBias, _shape; readonly float _gap, _gapBias, _fall, _pull, _life, _lifeBias, _speed, _speedBias, _angle; readonly bool _born, _fadeOut, _sizes, _spins, _local, _flat, _once, _billboard, _axis, _facePoint, _isPoint; bool _shut; readonly Vector3 _pullTo, _dir, _dirBias, _size;
            /* sparks change their colour as they age until a task gives the swarm a colour: then those in the air keep the one they have, unless it is for all of them, and who is born has that of the swarm */ bool _curve, _whole; /* how bright weather is */ public Color Shade = Color.white; readonly Color _c0, _c0b, _c1, _c1b; readonly Vector2 _flatSize; readonly Vector4 _sz, _szb; readonly float _r0, _r0b, _r1, _r1b, _early; float _wait, _limit, _due; int _loss, _slots; const float Beat = 1 / 60f; readonly List<Vector3> _v = new List<Vector3>(); readonly List<Color32> _c = new List<Color32>(); readonly List<Vector2> _uv = new List<Vector2>(); readonly List<int> _i = new List<int>(); /* sparks of a weapon are born at the corners of its surface, a little beside them */ readonly Vector3[] _from; readonly Vector3 _beside; public int Alive => _p.Count; /* weather that comes and goes: how much of it there is, and what lies open to the sky at a place */ public float Share = 1; public Func<Vector3, float> Lands;
            public Particles(XmlNode n, Transform t, Vector3[] from = null)
            {
                T = t; _n = n; _from = from; _beside = V3(n, "Prt_Pos_Bias"); Pose(V3(n, "Prt_Atomic_Position"), V3(n, "Prt_Atomic_Rotate"), V3(n, "Prt_Atomic_Scale", 1), C(n, "Prt_Color")); _max = Mathf.Clamp((int)F(n, "Prt_MaxPrt", 100), 0, 2000); _emit = (int)F(n, "Prt_PrtEmit"); _emitBias = Mathf.Abs((int)F(n, "Prt_PrtEmit_Bias")); _gap = F(n, "Prt_EmitGap"); _gapBias = F(n, "Prt_EmitGap_Bias"); _fadeOut = On(n, "Prt_Alpha_AutoGradual", 1);
                _angle = F(n, "Prt_2DRotate"); _life = F(n, "Prt_PrtLife"); _lifeBias = F(n, "Prt_PrtLife_Bias"); _speed = F(n, "Prt_InitVel"); _speedBias = F(n, "Prt_initVel_Bias"); _dir = V3(n, "Prt_InitDir"); _dirBias = V3(n, "Prt_InitDir_Bias"); _fall = F(n, "Prt_Force_x"); _pull = F(n, "Prt_Gravitate"); _pullTo = V3(n, "Prt_Gravitate_Pos");
                _curve = On(n, "Prt_ColorGradual", 1); _c0 = C(n, "Prt_StartCol", 0); _c0b = C(n, "Prt_StartColBias", 0); _c1 = C(n, "Prt_EndCol", 0); _c1b = C(n, "Prt_EndColBias", 0); _flatSize = new Vector2(F(n, "PrtSize_x", 4), F(n, "PrtSize_y", 4)); _sizes = On(n, "Prt_SizeGradual", 1);
                _sz = new Vector4(F(n, "Prt_StartSize_x"), F(n, "Prt_StartSize_y"), F(n, "Prt_EndSize_x"), F(n, "Prt_EndSize_y")); _szb = new Vector4(F(n, "Prt_StartSizeBias_x"), F(n, "Prt_StartSizeBias_y"), F(n, "Prt_EndSizeBias_x"), F(n, "Prt_EndSizeBias_y")); _spins = On(n, "Prt_2DRotateGradual"); _r0 = F(n, "Prt_Start2DRotate"); _r0b = F(n, "Prt_Start2DRotateBias"); _r1 = F(n, "Prt_End2DRotate"); _r1b = F(n, "Prt_End2DRotateBias");
                string e = n.Text("Attr_Prt_EmitterType"); _shape = e == "圆柱体" ? 1 : e == "圆球体" ? 2 : 0; /* both begin alike */ _size = V3(n, "Prt_Size"); _billboard = On(n, "Prt_Is_Billboard"); /* single planes that lie in the plane of the emitter; the way they go may be turned with it once more */ _flat = _billboard && On(n, "Prt_Strip"); _once = _flat && !On(n, "Prt_Strip_Twice", 1); _local = _flat || On(n, "prt_Inherit_Frame"); _born = _flat && !On(n, "prt_Inherit_Frame"); _axis = On(n, "Prt_Axis_XZ"); _facePoint = On(n, "Prt_Axis_FacePoint"); _isPoint = On(n, "Prt_Is_Point"); _early = F(n, "PreRender_Time");
                Layer = On(n, "Render_BeforeClump") ? 0 : 3;
                _mesh.MarkDynamic(); _o = new GameObject("particles"); _o.transform.SetParent(null); Shape(_o, _mesh, Blend(Picture(n.Text("Attr_Prt_Texture")), !On(n, "Prt_AlphaBlend_off"))); _limit = _max;
            }
            public void Drawn(List<Renderer> l) { if (_o != null) l.Add(_o.GetComponent<Renderer>()); }
            /// Small sparks are light too, whatever their picture is.
            public override void Soften() { float size = _sizes ? Mathf.Max(Mathf.Max(_sz.x, _sz.y), Mathf.Max(_sz.z, _sz.w)) : Mathf.Max(_flatSize.x, _flatSize.y); Dream(_o.GetComponent<Renderer>(), Mathf.Max(Soft(Picture(_n.Text("Attr_Prt_Texture")), !On(_n, "Prt_AlphaBlend_off")), 0.6f * (1 - Mathf.SmoothStep(0, 1, (size - 6) / 8)))); }
            public override void Whole(bool all) => _whole = all;
            public override void Paint(Color c) { base.Paint(c); if (!_curve) return; _curve = false; for (int i = 0; i < _p.Count; i++) { P p = _p[i]; p.C0 = p.C1 = Color.LerpUnclamped(p.C0, p.C1, p.Age / Mathf.Max(1e-4f, p.Life)); _p[i] = p; } }
            static float R(float c, float b) => c + UnityEngine.Random.Range(-1f, 1f) * b; static Color R(Color c, Color b) => new Color(R(c.r, b.r), R(c.g, b.g), R(c.b, b.b), R(c.a, b.a));
            /// The original keeps a colour in bytes, and what is more than one of them holds begins again at nothing.
            static Color32 Bytes(Color c) { byte B(float v) => (byte)((int)(v * 255 + 0.5f) & 255); return new Color32(B(c.r), B(c.g), B(c.b), B(c.a)); }
            P Birth()
            {
                var p = new P { Life = R(_life, _lifeBias), Angle = _angle }; p.V = Mirror(new Vector3(R(_dir.x, _dirBias.x), R(_dir.y, _dirBias.y), R(_dir.z, _dirBias.z)).normalized * R(_speed, _speedBias));
                if (_from != null) p.At = _from[UnityEngine.Random.Range(0, _from.Length)]; else if (_shape == 0) p.At = new Vector3(R(0, _size.x / 2), R(0, _size.z / 2), R(0, _size.y / 2)); else if (_shape == 1) { /* each way has a radius of its own */ float a = UnityEngine.Random.value * Mathf.PI * 2; float Out() => Mathf.Lerp(_size.x, _size.y, UnityEngine.Random.value) / 2; p.At = new Vector3(Mathf.Sin(a) * Out(), R(0, _size.z / 2), Mathf.Cos(a) * Out()); } else p.At = UnityEngine.Random.insideUnitSphere * _size.x / 2;
                if (!_local) p.At = T.TransformPoint(p.At); else if (_once && _born) p.At = Own.MultiplyPoint3x4(p.At); if (_from != null) p.At += new Vector3(R(0, _beside.x), R(0, _beside.y), R(0, _beside.z)); if (_curve && !_whole) { p.C0 = R(_c0, _c0b); p.C1 = R(_c1, _c1b); } else p.C0 = p.C1 = Tint; if (_sizes) { p.S0 = new Vector2(R(_sz.x, _szb.x), R(_sz.y, _szb.y)); p.S1 = new Vector2(R(_sz.z, _szb.z), R(_sz.w, _szb.w)); } else p.S0 = p.S1 = _flatSize; if (_spins) { p.Angle = R(_r0, _r0b); p.Spin = R(_r1, _r1b) - p.Angle; } return p;
            }
            public override void Decrease(float seconds, bool increase = false)
            {
                /* growing is a task that does nothing here, and one without a time stops the births at once */ if (increase) { _loss = 0; _limit = _max; } else if (seconds > 0) { _loss = (int)(_max / seconds); _limit = _max; _due = 0; } else _shut = true;
            }
            Matrix4x4 Own => Matrix4x4.TRS(T.localPosition, T.localRotation, T.localScale);
            /// The births of one picture with the counts of the original: one always takes a place that has become free, however few are wanted; and a swarm that gives out loses whole sparks with every birth.
            void Emit(float dt)
            {
                _due += dt; _wait -= dt; if (_shut || _wait > 0 || (_emit <= 0 && _emitBias <= 0)) return; _wait = Mathf.Max(0, R(_gap, _gapBias)); int top = (int)(_limit * Share);
                if (_loss > 0) { int beats = _gap > Beat ? 1 : (int)(_due / Beat + 0.01f); _due = _gap > Beat ? 0 : Mathf.Max(0, _due - beats * Beat); for (; beats > 0; beats--) _limit = Mathf.Max(0, (int)(_limit - _loss * Beat)); }
                if (_p.Count >= top) return; int n = Mathf.Min(_emit + (_emitBias > 0 ? UnityEngine.Random.Range(-_emitBias, _emitBias + 1) : 0), top - _p.Count); if (n < 1 && _slots > _p.Count) n = 1; for (; n > 0; n--) _p.Add(Birth()); _slots = Mathf.Max(_slots, _p.Count);
            }
            /// Some equal steps of one spark: it goes on, falls, and is drawn to a point.
            void Move(ref P p, float dt, int n, bool turned, in Matrix4x4 m, Vector3 to)
            {
                p.Angle += p.Spin * dt * n; if (Mathf.Abs(_pull) <= 1e-4f) { Vector3 d = p.V * (dt * n); d.y -= _fall * dt * dt * (n * (n - 1) / 2); p.At += turned ? m.MultiplyVector(d) : d; p.V.y -= _fall * dt * n; return; }
                for (; n > 0; n--) { p.At += turned ? m.MultiplyVector(p.V * dt) : p.V * dt; p.V.y -= _fall * dt; p.At += (to - p.At).normalized * _pull * dt; }
            }
            /// As if it had been there for a while: the original goes 500 steps at once.
            void Warm()
            {
                float dt = _early / 500; Grid(out bool turned, out Matrix4x4 m, out Vector3 to); for (int s = 0; s < 500; s++) { Emit(dt); for (int i = _p.Count - 1; i >= 0; i--) { P p = _p[i]; p.Age += dt; if (p.Age >= p.Life) { _p[i] = _p[_p.Count - 1]; _p.RemoveAt(_p.Count - 1); } else _p[i] = p; } }
                for (int i = 0; i < _p.Count; i++) { P p = _p[i]; Move(ref p, dt, Mathf.RoundToInt(p.Age / dt), turned, m, to); _p[i] = p; }
            }
            /// The space in which a spark goes, and the point that draws it.
            void Grid(out bool turned, out Matrix4x4 m, out Vector3 to) { turned = _once || !_local; m = _once ? Own : T.localToWorldMatrix; to = Mirror(_pullTo); if (turned) to = m.MultiplyPoint3x4(to); }
            void Simulate(float dt)
            {
                /* who is born goes at once, as in the original */ Emit(dt); Grid(out bool turned, out Matrix4x4 m, out Vector3 to); for (int i = _p.Count - 1; i >= 0; i--)
                {
                    P p = _p[i]; p.Age += dt; if (p.Age >= p.Life) { _p[i] = _p[_p.Count - 1]; _p.RemoveAt(_p.Count - 1); continue; } Move(ref p, dt, 1, turned, m, to); if (_whole) p.C0 = p.C1 = Tint; if (Lands != null) { Vector3 q = _local ? T.TransformPoint(p.At) : p.At; if (q.y < Lands(q)) { _p[i] = _p[_p.Count - 1]; _p.RemoveAt(_p.Count - 1); continue; } } _p[i] = p;
                }
            }
            public override float Ebb() { _shut = true; return _life + _lifeBias; } public override void Reset() { base.Reset(); _p.Clear(); _wait = 0; _limit = _max; _loss = 0; _shut = false; }
            public override void Show(bool on) { bool was = Shown; base.Show(on); if (!on) { _p.Clear(); if (_o != null) _o.SetActive(false); } else if (!was) { _limit = _max; _loss = 0; _shut = false; if (_o != null) _o.SetActive(true); if (_early > 0) Warm(); } }
            bool _hadMesh;
            public override void Tick(float dt, Camera cam)
            {
                Simulate(dt); if (_p.Count == 0) { if (_hadMesh) { _mesh.Clear(); _hadMesh = false; } return; }
                _v.Clear(); _c.Clear(); _uv.Clear(); _i.Clear();
                Vector3 camPos = cam.transform.position, camR = cam.transform.right, camU = cam.transform.up, camF = cam.transform.forward; camF.y = 0; if (camF.sqrMagnitude < 1e-6f) camF = Vector3.forward; else camF.Normalize();
                Vector3 origin = T.position, flatR = -T.TransformVector(Vector3.right), flatU = T.TransformVector(Vector3.up); Color tint = new Color(Mathf.Clamp01(Shade.r), Mathf.Clamp01(Shade.g), Mathf.Clamp01(Shade.b), Mathf.Clamp01(Shade.a));
                foreach (P p in _p)
                {
                    float k = p.Age / Mathf.Max(1e-4f, p.Life); Color32 q = Bytes(Color.LerpUnclamped(p.C0, p.C1, k)); q = new Color32((byte)(q.r * tint.r), (byte)(q.g * tint.g), (byte)(q.b * tint.b), (byte)(q.a * tint.a * (_fadeOut ? 1 - k : 1))); Vector2 s = Vector2.LerpUnclamped(p.S0, p.S1, k) / 2;
                    Vector3 at = _local ? T.TransformPoint(p.At) : p.At;
                    Vector3 pr, pu; /* single planes turn against the clock and count in degrees; those in the plane of the emitter and those before the camera are turned first and then stretched */ bool late = false, back = false;
                    if (_flat) { pr = flatR; pu = flatU; late = true; }
                    else if (_billboard)
                    {
                        if (_isPoint)
                        {
                            Vector3 d = at - origin; if (d.sqrMagnitude < 1e-6f) d = camF; else d.Normalize();
                            pr = Vector3.Cross(Vector3.up, d); if (pr.sqrMagnitude < 1e-6f) pr = Vector3.right; else pr.Normalize();
                            if (_facePoint) pu = d; else { pu = Vector3.Cross(d, pr); back = true; }
                        }
                        else if (_axis)
                        {
                            Vector3 f = at - camPos; f.y = 0; if (f.sqrMagnitude < 1e-6f) f = camF; else f.Normalize();
                            pr = Vector3.Cross(Vector3.up, f); pu = Vector3.up; late = true;
                        }
                        else { pr = camR; pu = camU; late = true; }
                    }
                    else { pr = camR; pu = camU; }
                    float rad = _billboard ? p.Angle * Mathf.Deg2Rad : -p.Angle /* a swarm turns with the clock and counts in radians */, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad); Vector3 r = late ? pr * (cs * s.x) + pu * (sn * s.y) : (pr * cs + pu * sn) * s.x, u = late ? pu * (cs * s.y) - pr * (sn * s.x) : (pu * cs - pr * sn) * s.y; /* a plane seen from behind */ if (back && Vector3.Dot(Vector3.Cross(r, u), at - camPos) <= 0) continue; int b = _v.Count;
                    _v.Add(at - r + u); _v.Add(at - r - u); _v.Add(at + r + u); _v.Add(at + r - u); for (int i = 0; i < 4; i++) _c.Add(q); _uv.Add(new Vector2(0, 1)); _uv.Add(new Vector2(0, 0)); _uv.Add(new Vector2(1, 1)); _uv.Add(new Vector2(1, 0)); _i.Add(b); _i.Add(b + 2); _i.Add(b + 1); _i.Add(b + 1); _i.Add(b + 2); _i.Add(b + 3);
                }
                _mesh.Clear(); _mesh.SetVertices(_v); _mesh.SetColors(_c); _mesh.SetUVs(0, _uv); _mesh.SetTriangles(_i, 0); _hadMesh = true;
            }
            public void Free() { if (_o != null) { Destroy(_o.GetComponent<MeshRenderer>().sharedMaterial); Destroy(_o); } Destroy(_mesh); }
        }

        // ---- the task list
        sealed class Job
        {
            public XmlNode N; public EffectView Owner; public Item Target; public int Mode; public float Wait, Length, Ran, Finished = -1; public bool Running, Stuck; public bool Endless => (Length < 0 || _back) && !_ebb; Vector3 _rate, _rate1, _to, _from; bool _result, _grow, _back, _aims, _ebb; float _bias; Vector3 _aim; public bool Aims => _aims; Color _c0, _c1; Ghosts _ghosts; /* a track is walked from point to point; what goes past a point in one picture is lost, so the more points it has the longer it takes */ List<Vector3> _way; int _next; Vector3 _here; float _clock, _part; float _leg, _rest, _speed, _pull, _wobblePrev; int _side;
            public void Reset() { Running = Stuck = false; Ran = 0; Finished = -1; _wobblePrev = 0; Free(); } public void Free() { _ghosts?.Free(); _ghosts = null; }
            public void Begin()
            {
                Running = true; Ran = 0; _side = 0; _rest = 0; _wobblePrev = 0; _leg = Length > 0 ? Length : 1; _grow = _back = _result = _ebb = false; if (N.Name == "MessageTask") Owner.Say(N.Text("Attr_Task_Message_What")); Item i = Target; if (i == null) return;
                switch (N.Name)
                {
                    case "ShowobjTask": i.Show(true); break; case "HideobjTask": i.Show(false); break; case "PlayEffectTask": i.Play(On(N, "Task_PlayEffect_Loop") ? 0 : 1); break; case "StopEffectTask": /* a gentle one lets what is in the air come to its end */ if (On(N, "Task_StopEffect_Smooth")) { _ebb = true; _rest = i.Ebb(); } else i.Stop(); break; case "PauseEffectTask": if (i is Nested p) p.Paused = true; break; case "PlaySound3DTask": i.Play(On(N, "Task_PlaySound3D_Loop") ? 0 : 1); break; case "DecressTask": { bool inc = On(N, "Task_Decress_Incress"); i.Decrease(inc || On(N, "Task_Decress_Decress") ? F(N, "Task_Decress_Time", 1) : 0, inc); break; }
                    case "StartCameraTask": if (i is Eye) i.Play(1); break; case "StopCameraTask": if (i is Eye) i.Stop(); break; case "SlowMotionTask": Slow(F(N, "Task_SlowMotion_ScaleTime"), Owner); break;
                    case "ScaleTask": Rate("Task_Scale", i.T.localScale); break; case "PositionTask": Rate("Task_Position", Mirror(i.T.localPosition)); _aims = i.Aims && On(N, "Task_Position_Face_Target"); if (_aims) { _aim = V3(N, "Task_Position_Rot_Fixed") + Any(V3(N, "Task_Position_Rot_Bias")); Aim(i); } break; case "RotateTask": (i as Eye)?.Release(); Rate("Task_Rotate", i.Degrees); break;
                    case "RevoluteTask": _rate = V3(N, "Task_Revolute_Angle"); Growth(); _to = i is Eye c && c.Lock && On(N, "Task_Revolute_Camera_Target") ? c.Look : V3(N, "Task_Revolute_OriginPos"); _from = V3(N, "Task_Revolute_Center_Vel"); break;
                    case "RumpShahdowTask": if (i is Card || i is Model || i is Flipbook) _ghosts = new Ghosts(i, F(N, "Task_RumpShadow_Life", 0.5f), F(N, "Task_RumpShadow_Fps", 24), (int)F(N, "Task_RumpShadow_MaxCount", 5)); break;
                    case "TrackTask": _way = Track(N); if (_way.Count < 2) { _way = null; break; } { float all = 0, least = F(N, "Task_Track_Min_Time"); for (int k = 1; k < _way.Count; k++) all += Vector3.Distance(_way[k - 1], _way[k]); _speed = all / Mathf.Max(0.01f, F(N, "Task_Track_Time", 5)); _pull = least <= 0 ? 0 : On(N, "Task_Track_Result") ? (all / least - _speed) / (all / ((all / least + _speed) / 2)) : 2 * (all - _speed * least) / (least * least); } _next = 1; _here = _way[0]; _clock = _part = 0; Go(i); break;
                    case "ChangeColorTask":
                    {
                        /* it starts from the colour the thing has; the "start" in the files is what the editor kept, the game does not read it */
                        i.Whole(On(N, "Task_ChangeColor_Total")); _back = On(N, "Task_ChangeColor_Rollback"); _c0 = i.Tint; _c1 = C(N, "Task_ChangeColor_End", 0); if (On(N, "Task_ChangeColor_Alpha")) _c1 = new Color(_c0.r, _c0.g, _c0.b, _c1.a); _bias = F(N, "Task_ChangeColor_Time_Bias"); if (_back) Stride(); break;
                    }
                }
            }
            void Walk(float dt)
            {
                if (_next >= _way.Count) return; float t0 = _clock; _clock += dt; Vector3 on = (_way[_next] - _way[_next - 1]).normalized; _here += on * ((_speed + _pull * _clock / 2) * _clock - (_speed + _pull * t0 / 2) * t0); if (Vector3.Dot(_way[_next] - _here, on) > 1e-4f) return;
                if (++_next < _way.Count) _here = _way[_next - 1]; else if (On(N, "Task_Track_Loop")) { _next = 1; _here = _way[0]; _clock = 0; }
            }
            /// Between two sixtieths of a second it is already a part of the way further.
            void Go(Item i)
            {
                bool more = _next < _way.Count; i.T.localPosition = more ? Vector3.MoveTowards(_here, _way[_next], (_speed + _pull * _clock) * Mathf.Max(0, _part)) : _here; if (more && On(N, "Task_Track_Autoface") && (_way[_next] - _way[_next - 1]).sqrMagnitude > 1e-4f) i.R.localRotation = Quaternion.LookRotation(_way[_next] - _way[_next - 1]);
            }
            static Vector3 Any(Vector3 b) => new Vector3(b.x * UnityEngine.Random.Range(-1f, 1f), b.y * UnityEngine.Random.Range(-1f, 1f), b.z * UnityEngine.Random.Range(-1f, 1f));
            /// The speed may change evenly to a second one until the end of the task.
            void Growth() { _grow = On(N, "Add_Vel"); _rate1 = _grow ? V3(N, "Add_Vel") : _rate; }
            /// Without "result" the value is a speed per second, with it the value to arrive at. "Rollback" goes to and fro without end.
            void Rate(string k, Vector3 now)
            {
                _from = now; _to = V3(N, k); _result = On(N, k + "_Result"); _back = On(N, k + "_Rollback"); if (_result && k == "Task_Position") _to += Any(V3(N, "Task_Position_Pos_Bias")); _bias = F(N, k + "_Time_Bias"); if (_back) Stride(); _rate = _result ? (_to - now) / _leg : _to; if (_result) _rate1 = _rate; else Growth();
            }
            /// Every way there and back takes a little longer or shorter than the one before.
            void Stride() { _leg = Mathf.Max(0.01f, (Length > 0 ? Length : 1) + UnityEngine.Random.Range(-1f, 1f) * _bias); if (_result) _rate = _rate1 = (_to - _from) / _leg; }
            Vector3 Change(float t0, float dt) { float k = Mathf.Clamp01((t0 + dt / 2) / _leg); return (_grow ? Vector3.LerpUnclamped(_rate, _rate1, k) : _rate) * dt; }
            void Paint(Item i, float k) => i.Paint(Color.Lerp(_c0, _c1, k));
            void Put(Item i, Vector3 v) { if (N.Name == "ScaleTask") i.T.localScale = v; else if (N.Name == "RotateTask") i.Turn(v); else i.T.localPosition = Mirror(v); }
            /// Points the front (+Z) of a moving thing at the place it goes to and then turns it by the fixed angles, about its own axes one after the other: swords fall with the point first. This replaces the turn it had. A movement that is only a speed aims a hundred seconds ahead.
            void Aim(Item i)
            {
                Vector3 d = Mirror((_result ? _to : Change(Ran, 0.001f) * 1e5f) - Now(i)); if (d.sqrMagnitude < 1e-6f) return;
                i.Aim(Quaternion.LookRotation(d) * Quaternion.AngleAxis(_aim.x, Vector3.right) * Quaternion.AngleAxis(-_aim.y, Vector3.up) * Quaternion.AngleAxis(-_aim.z, Vector3.forward));
            }
            Vector3 Now(Item i) => N.Name == "ScaleTask" ? i.T.localScale : N.Name == "RotateTask" ? i.Degrees : Mirror(i.T.localPosition);
            public void Step(float dt)
            {
                float t0 = Ran; Ran += dt; Item i = Target; bool end = Length >= 0 && Ran >= Mathf.Max(Length, Beat); float part = Length >= 0 ? Mathf.Clamp(Length - t0, 0, dt) : dt; if (i != null) switch (N.Name)
                {
                    case "ScaleTask": case "PositionTask": case "RotateTask":
                        if (_back) { end = false; if (_rest > 0) { _rest -= dt; Ran = 0; break; } Vector3 d = Change(_side == 0 ? t0 : Mathf.Max(0, _leg - Ran), dt); Put(i, Now(i) + (_side == 0 ? d : -d)); if (Ran >= _leg) { if (_side == 1) { Put(i, _from); Stride(); } else if (_result) Put(i, _to); _rest = F(N, _side == 0 ? "Time_Interval" : "Time_Interval2"); _side = 1 - _side; Ran = 0; } break; }
                        Put(i, end && _result ? _to : Now(i) + Change(t0, part)); if (_aims && !_result && N.Name == "PositionTask") Aim(i); if (end && N.Name == "RotateTask" && i is Eye e && On(N, "Task_Rotate_LockedLookAt")) e.Lock = true; break;
                    case "RevoluteTask": { Vector3 a = Change(t0, part), o = Mirror(_to); i.Revolve(Space.Euler(new Vec3(a.x, a.y, a.z)), o, _from * part); break; }
                    case "WobbleTask": { float fps = F(N, "Task_Wobble_Fps"), cur = end ? 0 : Mathf.Sin(Ran * (fps <= 0 ? 10 : fps)) * F(N, "Task_Wobble_Range"); if (i is Eye y && y.Adds) { y.Sway(cur); break; } i.T.localPosition += Vector3.up * (cur - _wobblePrev); _wobblePrev = cur; break; }
                    case "RumpShahdowTask": _ghosts?.Step(dt); if (end) Free(); break;
                    case "TrackTask": if (_way == null) break; for (_part += dt; _part >= 1 / 60f - 1e-4f; _part -= 1 / 60f) Walk(1 / 60f); Go(i); break;
                    case "StopEffectTask": if (_ebb && (end = Ran >= _rest)) i.Stop(); break;
                    case "ChangeColorTask":
                        if (_back) { end = false; if (_rest > 0) { _rest -= dt; Ran = 0; break; } float u = Mathf.Clamp01(Ran / _leg); Paint(i, _side == 0 ? u : 1 - u); if (Ran >= _leg) { if (_side == 1) Stride(); _rest = F(N, _side == 0 ? "Time_Interval" : "Time_Interval2"); _side = 1 - _side; Ran = 0; } }
                        else Paint(i, Length > 0 ? Mathf.Clamp01(Ran / Length) : 1f);
                        break;
                }
                if (end) Running = false;
            }
        }
        /* for the tests: how many of its models are to be seen now, and whether it lies inside another one */ public int Bodies { get { int n = 0; if (!Finished) foreach (Item i in _items) if (i is Model m) { if (m.Shown && m.T.gameObject.activeInHierarchy && m.Tint.a * m.Fade > 0.02f) n++; } else if (i is Nested e && e.Shown && e.View != null) n += e.View.Bodies; return n; } } public bool Inside => _child;
        /// Everything it can draw, also what does not hang below it.
        public void Drawn(List<Renderer> l) { l.AddRange(GetComponentsInChildren<Renderer>(true)); foreach (Item i in _items) if (i is Particles p) p.Drawn(l); else if (i is Ribbon r) r.Drawn(l); else if (i is Nested n) n.Drawn(l); }
        readonly List<Item> _items = new List<Item>(); readonly List<Job> _jobs = new List<Job>(); float _time; int _loops, _played; bool _child, _clip, _ebbs; public bool Finished { get; private set; } /* only tasks without an end are left */ public bool Idle { get; private set; } /* nobody holds this effect any more: it goes as soon as it is idle */ public bool Released; float _born = -1; public float Age => _born < 0 ? 0 : Time.time - _born; public bool Ends => _loops > 0; /* what has been turned along its way (for the tests) */ public IEnumerable<Transform> Aimed { get { foreach (Job j in _jobs) if (j.Aims && j.Target != null) yield return j.Target.R; } }
        /// For weather: how much of it there is (1: as much as the original has), how bright it is, and how high the ground or a roof lies under the open sky.
        public void Dense(float share, float bright, Func<Vector3, float> lands) { foreach (Item i in _items) if (i is Particles p) { p.Share = share; p.Shade = new Color(bright, bright, bright, 1); p.Lands = lands; } } public int Drops { get { int n = 0; foreach (Item i in _items) if (i is Particles p) n += p.Alive; return n; } }
        /// Rain, snow and mist are no lights: they give no glare, and they lie over everything like the air.
        bool _matte; public EffectView Matte() { _matte = true; var l = new List<Renderer>(); Drawn(l); foreach (Renderer r in l) { GlareFeature.Leave(r); LensFeature.Among(r); } return this; }
        /// Called with the text of every message task; "ATK" is the moment of the blow.
        /* what an effect inside another one says stays there */ public Action<string> Message; EffectView _above; void Say(string what) => Message?.Invoke(what);
        /// How often an effect strikes by its own task list.
        public static int Strikes(string name) { XmlNode l = string.IsNullOrEmpty(name) ? null : Document(name)?.Child("TaskParamList"); int n = 0; if (l != null) foreach (XmlNode t in l.Children) if (t.Name == "MessageTask" && t.Text("Attr_Task_Message_What").Equals("ATK", StringComparison.OrdinalIgnoreCase)) n++; return n; }
        /* some of the great stunts show their own camera only every other time: the original draws lots when the effect begins, for all that is in it */ bool _films = true;
        void Build(XmlNode d)
        {
            _clip = d.Float("DistanceClip", 1) > 0; float films = d.Float("CameraStart", 1); _films = films == 1 || UnityEngine.Random.value <= films; var templates = new Dictionary<string, XmlNode>(); XmlNode l = d.Child("OxnList"), objects = d.Child("ObjectList"), ids = d.Child("TaskList"), pars = d.Child("TaskParamList"); if (l != null) foreach (XmlNode n in l.Children) templates[n.Text("Attr_Label")] = n; if (objects == null || ids == null || pars == null) return;
            foreach (XmlNode o in objects.Children)
            {
                if (!templates.TryGetValue(o.Text("ObjectId"), out XmlNode n)) { _items.Add(null); continue; } var g = new GameObject(n.Name); g.transform.SetParent(transform, false); Item i = null;
                switch (n.Name) { case "RtkPrtStdAtomicObject": i = new Particles(n, g.transform); break; case "BillBordObject": case "CylinderObject": case "StripObject": i = new Card(n, g.transform); break; case "DynamicStripObject": i = new Trail(n, g.transform); break; case "ThunderObject": i = new Bolt(n, g.transform); break; case "SequnceAnimObject": case "SequenceAnimObject": i = new Flipbook(n, g.transform); break; case "ClumpObject": if (!On(n, "Dumy")) i = new Model(n, g.transform); break; case "Sound3DObject": i = new Noise(n, g.transform); break; case "EffectObject": i = new Nested(n, g.transform, this); break; case "CameraObject": i = new Eye(n, g.transform, this); break; } _items.Add(i);
            }
            XmlNode marks = d.Child("TargetList"); if (marks != null) foreach (XmlNode m in marks.Children) { string name = m.Text("TargetName"); if (name.Length > 0) _was[name] = Mirror(new Vector3(m.Float("TargetPosX"), m.Float("TargetPosY"), m.Float("TargetPosZ"))); }
            for (int k = 0; k < ids.Children.Count && k < pars.Children.Count; k++) { int t = (int)ids.Children[k].Float("TaskId"); XmlNode n = pars.Children[k]; _jobs.Add(new Job { N = n, Owner = this, Target = t >= 0 && t < _items.Count ? _items[t] : null, Mode = (int)F(n, "Task_Wait_Mode", 2), Wait = F(n, "Task_Wait_Time"), Length = F(n, "Task_Expect_Time") }); }
        }
        /// No task goes on; everything comes to its own end. Tells how long the last of it takes.
        float Ebb() { _ebbs = true; float most = 0; foreach (Job j in _jobs) j.Free(); foreach (Item i in _items) if (i != null) most = Mathf.Max(most, i.Ebb()); return most; }
        /* one picture in which everything is over lies between two rounds */ bool _over; float _gap;
        void Restart() { _ebbs = _over = false; if (_born < 0) _born = Time.time; _time = 0; Finished = Idle = false; _played = 0; Again(); }
        void Again() { _time = 0; foreach (Item i in _items) i?.Reset(); foreach (Job j in _jobs) j.Reset(); }
        /// Takes an effect away whose tasks would never end; a sound may still ring out.
        public void End() { if (Finished) return; Finished = true; Quiet(); Destroy(gameObject, 3); }
        void Quiet() { Cut(); foreach (Job j in _jobs) j.Free(); foreach (Item i in _items) if (i is Nested n) n.Quiet(); else if (i is Noise z) z.Quiet(); else i?.Show(false); }
        void Hide() { Cut(); foreach (Item i in _items) i?.Show(false); foreach (Job j in _jobs) j.Free(); }
        /* The original looks at every task once in a picture: one picture lets it begin, a later one moves it or ends it, and what waits for the end begins in the picture after that. A picture took it a 60th of a second; a little less is asked for, so that one that comes early counts. */ const float Beat = 0.8f / 60;
        void Step(float dt, Camera cam)
        {
            /* while time stands still nothing begins or ends */ bool runs = dt > 0; if (_over && !Finished && !_ebbs) { if ((_gap += dt) >= Beat) { _over = false; Again(); } return; }
            if (runs && !Finished && !_ebbs)
            {
                _time += dt; bool all = true, live = false;
                for (int k = 0; k < _jobs.Count; k++)
                {
                    Job j = _jobs[k]; if (j.Finished >= 0) continue; if (!j.Running) { bool go = j.Mode == 1 && k > 0 ? _jobs[k - 1].Finished >= 0 && _time - _jobs[k - 1].Finished >= Mathf.Max(j.Wait, Beat) : j.Mode == 3 || _time >= j.Wait; if (!go) { all = false; j.Stuck = j.Mode == 1 && k > 0 && _jobs[k - 1].Stuck; live |= !j.Stuck; continue; } j.Begin(); all = false; j.Stuck = j.Endless; live |= !j.Stuck; continue; }
                    j.Step(dt); all = false; if (!j.Running) { j.Finished = _time; live = true; } else { j.Stuck = j.Endless; live |= !j.Stuck; }
                }
                if (all) { _played++; if (_loops > 0 && _played >= _loops || _time < 0.02f) { Finished = true; Quiet(); if (!_child) { Destroy(gameObject, 3); } } else { Quiet(); _over = true; _gap = 0; } }
                Idle = !all && !live; if (Released && Idle && !_child && _loops > 0) End();
            }
            if (!Finished) foreach (Item i in _items) if (i != null && i.Shown) { if (!_matte && !(i is Eye || i is Noise || i is Nested)) GlareFeature.Shine(); if (i.FadeSpeed > 0 && !(i is Particles)) i.Fade = Mathf.Max(0, i.Fade - i.FadeSpeed * dt); i.Tick(dt, cam); }
        }
        void OnEnable() { if (!_child && _jobs.Count > 0) Restart(); }
        void OnDisable() { if (!_child) Hide(); }
        /* for the tests: it goes on only when it is told to */ public bool Held; public void Advance(float dt, Camera cam) => Step(dt, cam);
        /* who looks at it, if it is not the player */ public Camera Lens; void LateUpdate() { if (_child || Held) return; Camera c = Lens != null ? Lens : Main.Instance.Rig.Camera; if (_clip && Lens == null && (c.transform.position - transform.position).sqrMagnitude > 4000f * 4000f) return; Step(Mathf.Min(0.1f, Time.deltaTime), c); }
        void OnDestroy() { Cut(); foreach (Job j in _jobs) j.Free(); foreach (Item i in _items) { (i as Particles)?.Free(); (i as Ribbon)?.Free(); (i as Noise)?.Quiet(); } }

        /// What a weapon leaves in the air while it is in the hand: the trail of a famous blade (hook 1) and the sparks of a spell that has been put into it (hook 0), from script\*.hef.
        public sealed class Glow : MonoBehaviour
        {
            readonly List<Item> _items = new List<Item>(); public int Trails { get; private set; } public int Swarms { get; private set; } /* for the tests: pieces of the trails and sparks that are alive */ public int Edges { get { int n = 0; foreach (Item i in _items) if (i is Trail t) n += t.Edges; return n; } } public int Sparks { get { int n = 0; foreach (Item i in _items) if (i is Particles p) n += p.Alive; return n; } }
            static XmlNode Tagged(XmlNode n) { if (n.Attributes.ContainsKey("Hook_Tag") || n.Attributes.ContainsKey("Attr_Prt_Texture")) return n; foreach (XmlNode c in n.Children) { XmlNode x = Tagged(c); if (x != null) return x; } return null; }
            static readonly Dictionary<string, XmlNode> Read = new Dictionary<string, XmlNode>(StringComparer.OrdinalIgnoreCase);
            /// The settings of one of them, or null.
            public static XmlNode Of(string name)
            {
                if (string.IsNullOrEmpty(name)) return null; if (Read.TryGetValue(name, out XmlNode n)) return n; byte[] b = GameData.Read(Cpk, $"script\\{name}.hef"); if (b != null) try { n = Tagged(XmlNode.Document(new ByteReader(b))); } catch (Exception e) { Debug.LogWarning($"weapon effect {name}: {e.Message}"); } if (n == null) Debug.LogWarning("weapon effect missing: " + name); return Read[name] = n;
            }
            /// "Model" is what the weapon was made of, with its first joint at rest.
            public static Glow On(GameObject weapon, RwClump model, params string[] names)
            {
                Glow g = null; Mat[] frames = null; Transform At(string hook) { Transform old = weapon.transform.Find(hook); if (old != null) return old; foreach (RwAtomic x in model.Atomics) if (model.Geometries[x.Geometry].Hook.Equals(hook, StringComparison.OrdinalIgnoreCase)) { Matrix4x4 m = Space.M((frames ??= model.WorldFrames())[x.Frame]); Transform t = new GameObject(hook).transform; t.SetParent(weapon.transform, false); t.localPosition = m.GetColumn(3); t.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)); return t; } return null; }
                foreach (string name in names)
                {
                    XmlNode n = Of(name); if (n == null) continue; if (g == null) g = weapon.AddComponent<Glow>(); Transform Place(Transform under) { Transform t = new GameObject("glow " + name).transform; t.SetParent(under, false); return t; }
                    if (n.Float("Hook_Tag") == 1) { foreach (string pair in new[] { "ab", "cd" }) { Transform a = At("hook_blade_" + pair[0]), b = At("hook_blade_" + pair[1]); if (a == null || b == null) continue; g._items.Add(new Trail(n, Place(weapon.transform), a, b)); g.Trails++; } continue; }
                    RwAtomic body = model.Atomics.Find(x => model.Geometries[x.Geometry].Hook.Equals("hook_effect", StringComparison.OrdinalIgnoreCase)); Transform tip = At("hook_effect"); if (body == null || tip == null || model.Geometries[body.Geometry].Positions.Length == 0) continue; g._items.Add(new Particles(n, Place(tip), Array.ConvertAll(model.Geometries[body.Geometry].Positions, v => Space.V(v)))); g.Swarms++;
                }
                if (g != null && g.isActiveAndEnabled) g.OnEnable(); return g;
            }
            void OnEnable() { foreach (Item i in _items) { i.Reset(); i.Show(true); } }
            void OnDisable() { foreach (Item i in _items) i.Show(false); }
            void LateUpdate() { Camera c = Main.Instance.Rig.Camera; float dt = Mathf.Min(0.1f, Time.deltaTime); foreach (Item i in _items) i.Tick(dt, c); if (_items.Count > 0) GlareFeature.Shine(); }
            void OnDestroy() { foreach (Item i in _items) { (i as Particles)?.Free(); (i as Ribbon)?.Free(); } }
        }
    }

    /// The backdrop of the title window: ui.cpk uiWorld\zjm with its effect.
    public sealed class TitleView : MonoBehaviour
    {
        public static TitleView Create()
        {
            const string cpk = "ui.cpk", dir = "uiWorld\\zjm\\"; byte[] b = GameData.Read(cpk, dir + "ZJM.bsp"); if (b == null) return null; var v = new GameObject("title").AddComponent<TitleView>();
            try
            {
                Batch.Create(Batch.World(RenderWare.ReadWorld(b)), "world", v.transform, cpk, dir, Render.Kind.World, SceneLook.Default); foreach (string k in new[] { "water", "trans" }) { byte[] d = GameData.Read(cpk, $"{dir}ZJM_{k}.dff"); if (d != null) { byte[] u = GameData.Read(cpk, $"{dir}ZJM_{k}.uva"); Dictionary<string, RwUvAnim> uv = u != null ? RenderWare.ReadUvAnimDict(u) : null; Batch.Create(Batch.Clump(RenderWare.ReadClump(d)), k, v.transform, cpk, dir, k == "water" ? Render.Kind.Water : Render.Kind.Layer, SceneLook.Default, null, uv, 1.5f); } }
                EffectView.Create("ZJM", v.transform, Space.V(16, 209, -70), Quaternion.identity, 1.2f); Vector3 look = Space.V(10.133f, 420, -515.763f); Main.Instance.Rig.Fix(look + CameraRig.Offset(181, 353.5f, 1126), look); return v;
            }
            catch (Exception e) { Debug.LogWarning("title scene: " + e.Message); Destroy(v.gameObject); return null; }
        }
    }
}
