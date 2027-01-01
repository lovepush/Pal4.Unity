// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Places, sizes and the view follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later: equipment_model_preview.cpp, item_preview_pose.h.
// The models come from the player's own data at run time.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pal4.Game
{
    /// The thing that is chosen in a window, at the left of it: its model turns in a beam of light above a flower. It stands far away from every scene and is drawn into a picture of its own.
    public sealed class Showpiece : MonoBehaviour
    {
        /* the part of the 800x600 picture that is drawn; there is room beside it on wide screens */ static readonly Rect Part = new Rect(-140, 0, 540, 600); const float Near = 20, Far = 4000, Speed = 50; static readonly Vector3 Away = new Vector3(0, -100000, 0); static readonly int Own = Shader.PropertyToID("_Own");
        RawImage _picture; Transform _room; GameObject _thing; Camera _eye; RenderTexture _film; EffectView _light;
        /* for the tests */ public string What { get; private set; } = ""; public float Angle { get; private set; } public GameObject Thing => _thing; public bool Shown => _picture.enabled; public RenderTexture Film => _film; public static int Alive { get; private set; } static readonly System.Collections.Generic.HashSet<Camera> Eyes = new System.Collections.Generic.HashSet<Camera>(); /* what is shown has soft borders too */ public static bool Is(Camera c) => Eyes.Contains(c);
        public static Showpiece Create(Transform stage)
        {
            RectTransform r = Ui.Box("showpiece", stage); Ui.Place(r, Part.x, Part.y, Part.width, Part.height); r.SetAsFirstSibling(); var s = r.gameObject.AddComponent<Showpiece>(); s._picture = r.gameObject.AddComponent<RawImage>(); s._picture.raycastTarget = false; s._picture.enabled = false; var sh = Resources.Load<Shader>("Shaders/Pal4Showpiece"); if (sh != null) s._picture.material = new Material(sh); s.Furnish(); return s;
        }
        void Awake() => Alive++;
        void Furnish()
        {
            _room = new GameObject("showpiece room").transform; _room.position = Away; _room.gameObject.SetActive(false); Vector3 look = Space.V(10.133f, 420, -515.763f), from = look + CameraRig.Offset(181, 353.5f, 1126);
            _eye = new GameObject("eye").AddComponent<Camera>(); _eye.transform.SetParent(_room, false); _eye.transform.localPosition = from; _eye.transform.localRotation = Quaternion.LookRotation(look - from); _eye.enabled = false; Eyes.Add(_eye); _eye.cullingMask = ~(1 << 5); _eye.clearFlags = CameraClearFlags.SolidColor; _eye.backgroundColor = Color.clear; _eye.allowHDR = false; _eye.nearClipPlane = Near; _eye.farClipPlane = Far;
            float X(float x) => (x - 400) / 400 * 0.5f * Near; float Y(float y) => (300 - y) / 300 * 0.375f * Near; _eye.projectionMatrix = Matrix4x4.Frustum(X(Part.xMin), X(Part.xMax), Y(Part.yMax), Y(Part.yMin), Near, Far);
            var d = _eye.GetUniversalAdditionalCameraData(); d.renderShadows = false; d.renderPostProcessing = false; d.antialiasing = AntialiasingMode.None; d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off; d.volumeLayerMask = 0;
            GameObject f = Make("ui.cpk", "model\\_ui_flower\\", "_ui_flower", null); if (f != null) { f.transform.localPosition = Space.V(-59.67f, 309.86f, 298.26f); f.transform.localScale = Vector3.one * 3.5f; }
            _light = EffectView.Create("LH", _room, Away + Space.V(-59.67f, 200.86f, 298.26f), Quaternion.identity, 2.2f); if (_light != null) { _light.Lens = _eye; var l = new List<Renderer>(); _light.Drawn(l); Mark(l); }
        }
        /// Shows a model; the same one again goes on turning. Nothing is shown without a name.
        public void Show(bool weapon, string model, string texture)
        {
            string cpk = weapon ? "palweapon.cpk" : "palobject.cpk", dir = model + "\\", what = string.IsNullOrEmpty(model) ? "" : $"{cpk}|{model}|{texture}"; if (what == What) return; What = what; Angle = 0; Drop(_thing); _thing = null; _room.gameObject.SetActive(what.Length > 0); if (what.Length == 0) { _picture.enabled = false; return; }
            _thing = Make(cpk, dir, model, texture); if (_thing == null) return; _thing.transform.localPosition = Space.V(-59.67f, 349.86f, 298.26f); Turn(); byte[] b = weapon ? GameData.Read(cpk, dir + "extSize.scl") : null; if (b == null || b.Length < 12) return; var s = new Vector3(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8)); if (s.x > 0 && s.y > 0 && s.z > 0 && s.x < 100 && s.y < 100 && s.z < 100) _thing.transform.localScale = s;
        }
        GameObject Make(string cpk, string dir, string model, string texture)
        {
            try
            {
                byte[] b = GameData.Read(cpk, dir + model + ".dff"); if (b == null) { Debug.LogWarning("nothing to show: " + model); return null; } RwClump c = RenderWare.ReadClump(b); if (c.Frames.Count > 0) c.Frames[0].Local = Mat.Identity; LoadedTexture skin = string.IsNullOrEmpty(texture) ? null : Textures.Get(cpk, dir, texture); byte[] u = GameData.Has(cpk, dir + model + ".uva") ? GameData.Read(cpk, dir + model + ".uva") : null;
                List<Batch.Piece> l = Batch.Prepare(Batch.Clump(c), cpk, dir, Render.Kind.Object, SceneLook.Default, skin); Gloss.On(l, cpk, dir, model, string.IsNullOrEmpty(texture) && l.Count > 0 ? System.IO.Path.GetFileNameWithoutExtension(l[0].Name) : texture); GameObject o = Batch.Instantiate(l, model, _room, u == null ? null : RenderWare.ReadUvAnimDict(u)); Mark(o.GetComponentsInChildren<Renderer>(true)); return o;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"showing {model}: {e.Message}"); return null; }
        }
        /// They leave in the picture how much they cover; light is multiplied beforehand and covers nothing.
        static void Mark(IEnumerable<Renderer> l) { foreach (Renderer r in l) foreach (Material m in r.sharedMaterials) if (m != null) { m.SetFloat(Own, 1); if (m.GetFloat("_DstBlend") == 1) m.SetFloat("_SrcBlend", 1); } }
        static void Drop(GameObject o) { if (o == null) return; foreach (MeshFilter f in o.GetComponentsInChildren<MeshFilter>(true)) Object.Destroy(f.sharedMesh); foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) Object.Destroy(m); o.SetActive(false); Object.Destroy(o); }
        void Turn() => _thing.transform.localRotation = Space.Euler(new Vec3(30, 10, 0)) * Space.Yaw(Angle);
        void LateUpdate()
        {
            if (What.Length == 0) return; Angle = Mathf.Repeat(Angle + Speed * Mathf.Min(0.1f, Time.unscaledDeltaTime), 360); if (_thing != null) Turn(); Canvas c = _picture.canvas; if (c == null) return; int high = Mathf.Clamp(Mathf.RoundToInt(Part.height * c.scaleFactor * transform.lossyScale.y / c.transform.lossyScale.y), 240, Visuals.Thrifty ? 720 : 1440), wide = Mathf.RoundToInt(high * Part.width / Part.height);
            if (_film == null || _film.height != high || !_film.IsCreated()) { Empty(); _film = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32) { name = "showpiece", antiAliasing = 4, wrapMode = TextureWrapMode.Clamp }; _film.Create(); _eye.targetTexture = _film; _picture.texture = _film; }
            /* the scene may be drawn smaller than the window; this is not */ var a = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; float scale = a == null ? 1 : a.renderScale; try { if (a != null) a.renderScale = 1; _eye.Render(); } finally { if (a != null) a.renderScale = scale; } _picture.enabled = true;
        }
        void OnEnable() { if (_room != null) _room.gameObject.SetActive(What.Length > 0); }
        void OnDisable() { if (_room != null) _room.gameObject.SetActive(false); }
        void Empty() { if (_film == null) return; if (_eye != null) _eye.targetTexture = null; if (_picture != null) _picture.texture = null; _film.Release(); Destroy(_film); _film = null; }
        void OnDestroy() { Alive--; Eyes.Remove(_eye); Empty(); if (_picture != null && _picture.material != _picture.defaultMaterial) Destroy(_picture.material); if (_room == null) return; foreach (Transform t in _room) if (t != _eye.transform && (_light == null || t != _light.transform)) Drop(t.gameObject); Destroy(_room.gameObject); }
    }
}
