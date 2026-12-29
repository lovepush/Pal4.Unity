// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The view follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later: vulkan_system_background.cpp, system_background_camera.h.
// The place comes from the player's own data at run time.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace Pal4.Game
{
    /// What lies behind the system pages, the smith and the trade: a place of its own (ui.cpk uiWorld\\bj) with water and drifting clouds, seen from where the title is seen. It stands far away from every scene and is drawn into a picture that fills the window.
    public sealed class Backdrop : MonoBehaviour
    {
        static readonly Vector3 Away = new Vector3(100000, -100000, 0); static Transform _room; static Camera _eye; static RenderTexture _film; static bool _none; static int _drawn = -1; static readonly List<Backdrop> _on = new List<Backdrop>(); RawImage _picture;
        /* for the tests */ public static int Shown => _on.Count; public static RenderTexture Film => _film; public static Transform Room => _room; public static float Took { get; private set; }
        /// Lays it under everything in the layer of a window; false when the data has no such place.
        public static bool Behind(RectTransform layer)
        {
            if (_room == null && !Furnish()) return false; RectTransform r = Ui.Box("backdrop", layer); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.SetAsFirstSibling(); var p = r.gameObject.AddComponent<RawImage>(); p.raycastTarget = false; p.color = Color.black; r.gameObject.AddComponent<Backdrop>()._picture = p; return true;
        }
        /// The pictures have changed: it is put together again when it is needed next.
        public static void Forget() { _none = false; if (_room == null) return; foreach (MeshFilter f in _room.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh); foreach (Renderer r in _room.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) Destroy(m); _room.gameObject.SetActive(false); Destroy(_room.gameObject); _room = null; _eye = null; }
        static bool Furnish()
        {
            if (_none) return false; const string cpk = "ui.cpk", dir = "uiWorld\\bj\\"; var clock = Stopwatch.StartNew(); Transform room = null;
            try
            {
                byte[] b = GameData.Read(cpk, dir + "BJ.bsp"); if (b == null) { _none = true; return false; } room = new GameObject("backdrop room").transform; room.position = Away; Batch.Create(Batch.World(RenderWare.ReadWorld(b)), "world", room, cpk, dir, Render.Kind.World, SceneLook.Default);
                foreach (string k in new[] { "water", "trans" }) { byte[] d = GameData.Read(cpk, $"{dir}BJ_{k}.dff"); if (d == null) continue; byte[] u = GameData.Read(cpk, $"{dir}BJ_{k}.uva"); Batch.Create(Batch.Clump(RenderWare.ReadClump(d)), k, room, cpk, dir, k == "water" ? Render.Kind.Water : Render.Kind.Layer, SceneLook.Default, null, u == null ? null : RenderWare.ReadUvAnimDict(u)); }
                /* nothing gives way to a player here */ foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) if (m.HasProperty("_Fade")) m.SetFloat("_Fade", 0);
                Vector3 look = Space.V(10.133f, 420, -515.763f), from = CameraRig.Offset(181, 353.5f, 1126); _eye = new GameObject("eye").AddComponent<Camera>(); _eye.enabled = false; _eye.transform.SetParent(room, false); _eye.transform.localPosition = look + from; _eye.transform.localRotation = Quaternion.LookRotation(-from); _eye.cullingMask = ~(1 << 5); _eye.clearFlags = CameraClearFlags.SolidColor; _eye.backgroundColor = Color.black; _eye.allowHDR = false; _eye.nearClipPlane = 5; _eye.farClipPlane = 45000;
                var a = _eye.GetUniversalAdditionalCameraData(); a.renderShadows = false; a.renderPostProcessing = false; a.antialiasing = AntialiasingMode.None; a.requiresColorOption = a.requiresDepthOption = CameraOverrideOption.Off; a.volumeLayerMask = 0;
                _room = room; _room.gameObject.SetActive(_on.Count > 0); Took = (float)clock.Elapsed.TotalMilliseconds; Debug.Log($"[backdrop] built in {Took:0} ms"); return true;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning("backdrop: " + e.Message); _none = true; if (room != null) Destroy(room.gameObject); return false; }
        }
        void OnEnable() { _on.Add(this); if (_room != null) _room.gameObject.SetActive(true); }
        void OnDisable() { _on.Remove(this); if (_on.Count > 0) return; if (_room != null) _room.gameObject.SetActive(false); Empty(); }
        static void Empty() { if (_film == null) return; if (_eye != null) _eye.targetTexture = null; _film.Release(); Destroy(_film); _film = null; }
        void LateUpdate()
        {
            if (_room == null && !Furnish()) { _picture.texture = null; _picture.color = Color.black; return; } if (_drawn != Time.frameCount)
            {
                _drawn = Time.frameCount; Canvas c = _picture.canvas; if (c == null) return; Rect at = _picture.rectTransform.rect; if (at.width < 1 || at.height < 1) return; int high = Mathf.Clamp(Mathf.RoundToInt(at.height * c.scaleFactor * transform.lossyScale.y / c.transform.lossyScale.y), 240, Visuals.Thrifty ? 720 : 2160), wide = Mathf.Max(16, Mathf.RoundToInt(high * at.width / at.height));
                if (_film == null || _film.height != high || _film.width != wide || !_film.IsCreated()) { Empty(); _film = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32) { name = "backdrop", antiAliasing = Visuals.Thrifty ? 2 : 4, wrapMode = TextureWrapMode.Clamp }; _film.Create(); }
                _eye.targetTexture = _film; _eye.aspect = (float)wide / high; _eye.fieldOfView = CameraRig.Angle(_eye.aspect); /* the scene may be drawn smaller than the window; this is not */ var a = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; float scale = a == null ? 1 : a.renderScale; try { if (a != null) a.renderScale = 1; _eye.Render(); } finally { if (a != null) a.renderScale = scale; }
            }
            _picture.texture = _film; _picture.color = Color.white;
        }
    }
}
