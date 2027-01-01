// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// People and things throw a shadow in the sun and get darker where the ground is in the shade. The light of a place is painted on its ground: the sun comes from where those shadows say,
// and a new shadow is never darker than they are, so that none lies on top of another. A sun of its own for every place is the idea of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, GPL-3.0).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    /// Where the sun of a place shines to, and how bright its ground is in the shade and in the sun.
    public sealed class SunLook
    {
        public float Yaw, Pitch; public Color Shade, Lit; static Dictionary<string, SunLook> _all;
        public static IEnumerable<string> Places { get { Of(""); return _all.Keys; } }
        /// Resources/Sun.txt: place, direction, height, red green blue in the shade, red green blue in the sun. Measured with -suns.
        public static SunLook Of(string place)
        {
            if (_all == null)
            {
                _all = new Dictionary<string, SunLook>(StringComparer.OrdinalIgnoreCase); TextAsset t = Resources.Load<TextAsset>("Sun"); if (t != null) foreach (string line in t.text.Split('\n'))
                {
                    int note = line.IndexOf('#'); string[] p = (note < 0 ? line : line.Substring(0, note)).Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length == 0) continue; var n = new float[8]; bool ok = p.Length == 9; for (int i = 0; ok && i < 8; i++) ok = float.TryParse(p[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i]);
                    if (!ok) { Debug.LogWarning("[sun] cannot read: " + line.Trim()); continue; } /* a shadow has to be seen, but is no hole */ float Seen(float shade, float lit) => Mathf.Clamp(shade, lit * 0.4f, lit * 0.78f); _all[p[0]] = new SunLook { Yaw = n[0], Pitch = n[1], Shade = new Color(Seen(n[2], n[5]), Seen(n[3], n[6]), Seen(n[4], n[7])), Lit = new Color(n[5], n[6], n[7]) };
                }
            }
            return _all.TryGetValue(place, out SunLook s) ? s : null;
        }
    }

    /// The light that is painted on the ground, to be asked for at any place.
    public sealed class GroundLight
    {
        const float Cell = 96; sealed class Map { public Color32[] Pixels; public int Wide, High; public Vector4 Look; }
        readonly List<Vector3> _v = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(); readonly List<int> _of = new List<int>(); readonly Dictionary<long, List<int>> _grid = new Dictionary<long, List<int>>(); readonly List<Map> _maps = new List<Map>(); int _waiting; public int Triangles => _of.Count; public bool Ready => _waiting == 0 && _of.Count > 0;
        static long Key(int x, int z) => (long)x << 32 | (uint)z; static int F(float v) => Mathf.FloorToInt(v / Cell);
        public IEnumerator Read(SceneView s)
        {
            Transform world = s.transform.Find("world"); if (world == null) yield break; float slice = Time.realtimeSinceStartup; var known = new Dictionary<Texture, int>();
            foreach (MeshRenderer r in world.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material m = r.sharedMaterial; Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || mesh == null || !m.HasProperty("_Lit") || m.GetVector("_Lit").w < 0.5f) continue; Texture light = m.GetTexture("_LightTex"); if (light == null) continue;
                if (!known.TryGetValue(light, out int k)) { known[light] = k = _maps.Count; var map = new Map { Look = m.GetVector("_Saturation"), Wide = Mathf.Min(512, light.width), High = Mathf.Min(512, light.height) }; _maps.Add(map); Fetch(light, map); }
                Vector3[] v = mesh.vertices; Vector2[] uv = mesh.uv2; int[] t = mesh.triangles; if (uv.Length < v.Length) continue;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], n = Vector3.Cross(b - a, c - a); if (Mathf.Abs(n.y) < n.magnitude * 0.5f) continue; int id = _of.Count; _of.Add(k); _v.Add(a); _v.Add(b); _v.Add(c); _uv.Add(uv[t[i]]); _uv.Add(uv[t[i + 1]]); _uv.Add(uv[t[i + 2]]);
                    int x0 = F(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = F(Mathf.Max(a.x, Mathf.Max(b.x, c.x))), z0 = F(Mathf.Min(a.z, Mathf.Min(b.z, c.z))), z1 = F(Mathf.Max(a.z, Mathf.Max(b.z, c.z))); if ((long)(x1 - x0) * (z1 - z0) > 4096) continue;
                    for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { long g = Key(x, z); if (!_grid.TryGetValue(g, out List<int> l)) _grid[g] = l = new List<int>(); l.Add(id); }
                }
                if (Time.realtimeSinceStartup - slice > 0.02f) { yield return null; slice = Time.realtimeSinceStartup; }
            }
        }
        void Fetch(Texture light, Map map)
        {
            RenderTexture t = RenderTexture.GetTemporary(map.Wide, map.High, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); RenderTexture was = RenderTexture.active; Graphics.Blit(light, t); RenderTexture.active = was; _waiting++;
            if (SystemInfo.supportsAsyncGPUReadback) AsyncGPUReadback.Request(t, 0, TextureFormat.RGBA32, q => { if (!q.hasError) map.Pixels = q.GetData<Color32>().ToArray(); RenderTexture.ReleaseTemporary(t); _waiting--; });
            else { RenderTexture old = RenderTexture.active; RenderTexture.active = t; var c = new Texture2D(map.Wide, map.High, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, map.Wide, map.High), 0, 0); map.Pixels = c.GetPixels32(); UnityEngine.Object.Destroy(c); RenderTexture.active = old; RenderTexture.ReleaseTemporary(t); _waiting--; }
        }
        Color At(int id, Vector2 uv) { Map m = _maps[_of[id]]; if (m.Pixels == null) return Color.clear; Color c = m.Pixels[Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1) * m.High), 0, m.High - 1) * m.Wide + Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1) * m.Wide), 0, m.Wide - 1)]; float k = 1 + m.Look.w; return new Color(c.r * k * m.Look.x, c.g * k * m.Look.y, c.b * k * m.Look.z, 1); }
        /// The light on the highest ground between a little below and a little above a point.
        public bool At(Vector3 p, float above, float below, out Color light)
        {
            light = default; if (!_grid.TryGetValue(Key(F(p.x), F(p.z)), out List<int> l)) return false; float best = float.MinValue; int at = -1; Vector2 uv = default;
            foreach (int id in l)
            {
                Vector3 a = _v[id * 3], b = _v[id * 3 + 1], c = _v[id * 3 + 2]; float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-6f) continue; float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d, v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d, w = 1 - u - v; if (u < -0.002f || v < -0.002f || w < -0.002f) continue;
                float y = u * a.y + v * b.y + w * c.y; if (y > p.y + above || y < p.y - below || y <= best) continue; best = y; at = id; uv = u * _uv[id * 3] + v * _uv[id * 3 + 1] + w * _uv[id * 3 + 2];
            }
            if (at < 0) return false; light = At(at, uv); return light.a > 0;
        }
        /// The same, smoothed over the size of a pair of feet.
        public bool Under(Vector3 p, out float bright) { bright = 0; int n = 0; for (int i = 0; i < 5; i++) { Vector3 q = p; if (i > 0) { q.x += i == 1 ? 9 : i == 2 ? -9 : 0; q.z += i == 3 ? 9 : i == 4 ? -9 : 0; } if (At(q, 20, 40, out Color c)) { bright += Bright(c); n++; } } if (n == 0) return false; bright /= n; return true; }
        public static float Bright(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        /// A place on the ground picked by chance, large pieces more often.
        public bool Any(System.Random dice, float[] sums, out Vector3 p) { p = default; if (_of.Count == 0) return false; int i = Array.BinarySearch(sums, (float)(dice.NextDouble() * sums[sums.Length - 1])); if (i < 0) i = ~i; i = Mathf.Min(i, _of.Count - 1); float a = (float)dice.NextDouble(), b = (float)dice.NextDouble(); if (a + b > 1) { a = 1 - a; b = 1 - b; } p = _v[i * 3] + (_v[i * 3 + 1] - _v[i * 3]) * a + (_v[i * 3 + 2] - _v[i * 3]) * b; return true; }
        public float[] Sums() { var s = new float[_of.Count]; float t = 0; for (int i = 0; i < s.Length; i++) s[i] = t += Vector3.Cross(_v[i * 3 + 1] - _v[i * 3], _v[i * 3 + 2] - _v[i * 3]).magnitude; return s; }
    }

    /// The sun of one place.
    public sealed class SceneSun : MonoBehaviour
    {
        /* how far away shadows are drawn */ public const float Far = 1100; const float Depth = 0.6f; static readonly int ShadeId = Shader.PropertyToID("_SunShade"), DimId = Shader.PropertyToID("_SunDim");
        SceneView _scene; Light _light; int _turn; bool _things; public SunLook Look { get; private set; } public GroundLight Ground { get; private set; } public bool On { get; private set; } public float Took { get; private set; }
        public IEnumerator Begin(SceneView s, bool always = false)
        {
            _scene = s; Look = SunLook.Of(s.Place); if (Look == null && !always) yield break; float from = Time.realtimeSinceStartup; Ground = new GroundLight(); yield return Ground.Read(s); Took = Time.realtimeSinceStartup - from; if (Look != null) Debug.Log($"[sun] {s.World}/{s.Scene}: from {Look.Yaw:0} down {Look.Pitch:0}, {Ground.Triangles} pieces of ground, {Took * 1000:0} ms");
        }
        /// Every frame, before the shadows are drawn.
        public void Shine(bool on)
        {
            on &= Look != null && _scene.Done; if (on != On)
            {
                On = on; if (on && _light == null) { _light = new GameObject("sun").AddComponent<Light>(); _light.transform.SetParent(transform, false); _light.type = LightType.Directional; _light.intensity = 1; _light.shadows = LightShadows.Soft; _light.shadowStrength = 1; _light.shadowBias = 0.4f; _light.shadowNormalBias = 0; var d = _light.GetUniversalAdditionalLightData(); d.usePipelineSettings = false; d.softShadowQuality = SoftShadowQuality.High; }
                if (_light != null) { _light.enabled = on; _light.transform.rotation = Quaternion.Euler(Look.Pitch, Look.Yaw, 0); } _scene.Sunny = on; if (!on) Plain();
            } /* clouds before the sun: its shadows grow pale */ if (on) _light.shadowStrength = 1 - 0.9f * WeatherView.Dull;
            Shader.SetGlobalVector(ShadeId, on ? new Vector4(Look.Shade.r, Look.Shade.g, Look.Shade.b, 1) : Vector4.zero); if (!on) return; Shader.SetGlobalVector(DimId, new Vector4(Dim(Look.Shade.r, Look.Lit.r), Dim(Look.Shade.g, Look.Lit.g), Dim(Look.Shade.b, Look.Lit.b), 0)); if (!Ground.Ready) return;
            _turn++; Main g = Main.Instance; if (g != null) for (int i = 0; i < 4; i++) { Actor a = g.PlayerNow(i); if (a != null && a.Visible) Body(a, i); } int k = 4; foreach (SceneNpcView v in _scene.Npcs) if (v.Actor != null && v.Visible && !v.Far) Body(v.Actor, k++); foreach (SceneMonsterView v in _scene.Monsters) if (v.Actor != null && v.Visible && !v.Far) Body(v.Actor, k++);
            if (!_things) { _things = true; foreach (SceneObjectView v in _scene.Objects) if (v.Object != null && v.Data.Type != 8 && v.Data.Type != 6) Thing(v.Object); }
        }
        static float Dim(float shade, float lit) => Mathf.Clamp(shade / Mathf.Max(0.05f, lit), 0.2f, 1);
        /// 1 in the sun, 0 in the deepest usual shade.
        float Share(float bright) { float lo = GroundLight.Bright(Look.Shade), hi = GroundLight.Bright(Look.Lit); return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, Mathf.Lerp(lo, hi, 0.85f), bright)); }
        uint Paint(float share) { uint C(float shade, float lit) => (uint)Mathf.RoundToInt(Mathf.Lerp(Mathf.Lerp(1, Dim(shade, lit), Depth), 1, share) * 255); return C(Look.Shade.r, Look.Lit.r) | C(Look.Shade.g, Look.Lit.g) << 8 | C(Look.Shade.b, Look.Lit.b) << 16 | 0xff000000; }
        void Body(Actor a, int order)
        {
            bool first = a.Sun < 0; if (first || (_turn + order) % 6 == 0) { if (Ground.Under(a.transform.position, out float b)) a.SunTo = Share(b); else if (first) a.SunTo = 1; if (first) a.Sun = a.SunTo; }
            a.Sun = Mathf.MoveTowards(a.Sun, a.SunTo, Time.deltaTime * 2.5f); a.Tint(Paint(a.Sun));
        }
        /// Small things take the light of the ground they stand on; gates, boats and bridges stay as they are.
        void Thing(GameObject o) { Renderer[] l = o.GetComponentsInChildren<Renderer>(true); if (l.Length == 0) return; Bounds b = l[0].bounds; foreach (Renderer r in l) b.Encapsulate(r.bounds); if (Mathf.Max(b.size.x, b.size.z) > 140 || b.size.y > 160 || !Ground.Under(new Vector3(b.center.x, b.min.y, b.center.z), out float bright)) return; uint c = Paint(Share(bright)); foreach (Renderer r in l) Tint(r, c); }
        public static void Tint(Renderer r, uint c) { if (r is SkinnedMeshRenderer s) s.SetShaderUserValue(c); else if (r is MeshRenderer m) m.SetShaderUserValue(c); }
        void Plain()
        {
            _things = false; Main g = Main.Instance; if (g != null) for (int i = 0; i < 4; i++) g.PlayerNow(i)?.Tint(0); foreach (SceneNpcView v in _scene.Npcs) if (v.Actor != null) v.Actor.Tint(0); foreach (SceneMonsterView v in _scene.Monsters) if (v.Actor != null) v.Actor.Tint(0); foreach (SceneObjectView v in _scene.Objects) if (v.Object != null) foreach (Renderer r in v.Object.GetComponentsInChildren<Renderer>(true)) Tint(r, 0);
        }
        /// The party goes on to the next place and to its battles in plain light.
        void OnDisable() { if (On) Shine(false); Shader.SetGlobalVector(ShadeId, Vector4.zero); }
    }
}
