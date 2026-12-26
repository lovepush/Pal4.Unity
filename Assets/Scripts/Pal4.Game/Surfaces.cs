// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Finer ground and walls, and light on the material: tells the pictures of a place what they show, as packs say (scene/textures, scene/surfaceart). The shader does the rest (Pal4Surface.hlsl).
// The relief pictures (Resources/Surfaces) come from Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, Copyright (c) 2021-2026 Jiaqi (0x7c13) Liu, GPL-3.0).

using System;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed class SceneSurfaces : MonoBehaviour
    {
        static readonly int DetailId = Shader.PropertyToID("_Detail"); static readonly Dictionary<string, SurfacesFile> Files = new Dictionary<string, SurfacesFile>(); static Texture2D _relief; static Texture2DArray _art;
        SceneView _scene; string _key = ""; readonly List<Material> _done = new List<Material>(); public int Finer { get; private set; } public int Lit { get; private set; }

        /// The first pack that knows a place counts. Null when none does.
        internal static T Ask<T>(string target, SceneView s, Dictionary<string, T> files, Func<string, T> parse, ref string key) where T : class
        {
            if (Visuals.Enhanced) foreach (var (pack, path) in Packs.For(target, s.Place)) try { string k = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; if (!files.TryGetValue(k, out T f)) files[k] = f = parse(File.ReadAllText(path)); key += k + "\n"; return f; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Debug.LogWarning($"[{target}] {pack.Id}: {e.Message}"); }
            return null;
        }
        static bool Pictures()
        {
            if (_relief != null && _art != null) return true; TextAsset a = Resources.Load<TextAsset>("Surfaces/Relief"), b = Resources.Load<TextAsset>("Surfaces/Atlas"); if (a == null || b == null || a.dataSize != 512 * 512 * 4 || b.dataSize != 12 * 256 * 256 * 4) { Debug.LogWarning("[surfaces] the relief pictures are missing"); return false; }
            _relief = new Texture2D(512, 512, TextureFormat.RGBA32, true, true) { name = "relief", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = Visuals.Thrifty ? 1 : 4 }; _relief.SetPixelData(a.bytes, 0); _relief.Apply(true, true);
            _art = new Texture2DArray(256, 256, 12, TextureFormat.RGBA32, true, true) { name = "surfaces", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = Visuals.Thrifty ? 1 : 4 }; byte[] all = b.bytes; for (int i = 0; i < 12; i++) _art.SetPixelData(all, 0, i, i * 256 * 256 * 4); _art.Apply(true, true); Resources.UnloadAsset(a); Resources.UnloadAsset(b);
            Shader.SetGlobalTexture("_GroundRelief", _relief); Shader.SetGlobalTexture("_ArtAtlas", _art); return true;
        }
        public void Look(SceneView s)
        {
            _scene = s; string key = ""; SurfacesFile finer = Ask(PackFiles.Surfaces, s, Files, t => SurfacesFile.Parse(t, false), ref key); key += "+"; SurfacesFile light = Ask(PackFiles.Lights, s, Files, t => SurfacesFile.Parse(t, true), ref key) ; if (key.Length > 1) key += s.Grown; if (key == _key) return; _key = key;
            foreach (Material m in _done) if (m != null) { m.SetVector(DetailId, new Vector4(-1, 0, -1, 0)); m.DisableKeyword("_PAL4_DETAIL"); } _done.Clear(); Finer = Lit = 0; if (finer == null && light == null || !Pictures()) return;
            foreach (string layer in new[] { "world", "clip", "clipNA" })
            {
                Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.GetComponent<WaterFace>() != null) continue; var d = new Vector4(-1, 0, -1, 0); if (light != null && light.Of(r.name, out SurfaceKind a)) { d.x = (int)a; d.y = Mathf.Min(1, light.Strength); } if (finer != null && finer.Of(r.name, out SurfaceKind b)) { d.z = (int)b; d.w = Mathf.Min(1, finer.Strength); } if (d.x < 0 && d.z < 0) continue; bool any = false;
                    foreach (Material m in Of(r)) { if (m == null || !m.HasProperty(DetailId) || m.GetFloat("_ZWrite") < 0.5f) continue; m.SetVector(DetailId, d); m.EnableKeyword("_PAL4_DETAIL"); _done.Add(m); any = true; } if (!any) continue; if (d.x >= 0) Lit++; if (d.z >= 0) Finer++;
                }
            }
            Debug.Log($"[surfaces] {s.World}/{s.Scene}: {Finer} finer, {Lit} with light on the material");
        }
        /// A mesh with plants has two materials: one that stands still and one that moves.
        static IEnumerable<Material> Of(Renderer r) { PlantFace p = r.GetComponent<PlantFace>(); if (p == null) yield return r.sharedMaterial; else { yield return p.Plain; yield return p.Moved; } }
        public void Again() { if (_scene != null) Look(_scene); }
    }
}
