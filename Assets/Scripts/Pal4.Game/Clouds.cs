// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Clouds with a body in the sky, and mist on the ground. Which places have them is told by packs (scene/clouds). The clouds that are painted on the sky are taken out of its picture, its colours stay and
// give the new ones theirs: so they fit the noon of a village and the night of a town alike.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// Noise in three dimensions, made once.
    static class CloudNoise
    {
        const int N = 64, M = 32; static Task<(Color32[] big, Color32[] fine)> _job; public static Texture3D Big { get; private set; } public static Texture3D Fine { get; private set; } /* one layer of the first */ public static Texture2D Flat { get; private set; }
        /// True when it is there; begins to make it otherwise.
        public static bool Ready()
        {
            if (Big != null) return true; if (_job == null) _job = Task.Run(Make); if (!_job.IsCompleted) return false; if (_job.IsFaulted) { Debug.LogWarning("[clouds] " + _job.Exception.GetBaseException().Message); return false; }
            Texture3D T(string name, int n, Color32[] c) { var t = new Texture3D(n, n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear }; t.SetPixels32(c); t.Apply(true, true); return t; } Big = T("cloud noise", N, _job.Result.big); Fine = T("fine cloud noise", M, _job.Result.fine); { var one = new byte[N * N]; for (int i = 0; i < one.Length; i++) one[i] = _job.Result.big[(N / 2 * N * N) + i].a; Flat = new Texture2D(N, N, TextureFormat.R8, false, true) { name = "mist noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; Flat.SetPixelData(one, 0); Flat.Apply(false, true); } _job = null; return true;
        }
        static uint Hash(int x, int y, int z, int seed) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 974634777); h = (h ^ h >> 13) * 1103515245; h = (h ^ h >> 16) * 2246822519; return h ^ h >> 15; } }
        static int Wrap(int i, int n) { i %= n; return i < 0 ? i + n : i; }
        /// 1 in the middle of a cell, 0 far from all: round heads that repeat after n cells.
        static float Heads(float x, float y, float z, int n, int seed)
        {
            x *= n; y *= n; z *= n; int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y), c = Mathf.FloorToInt(z); float best = 9; for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) for (int k = -1; k < 2; k++) { uint h = Hash(Wrap(a + i, n), Wrap(b + j, n), Wrap(c + k, n), seed); float u = a + i + (h & 1023) / 1023f - x, v = b + j + (h >> 10 & 1023) / 1023f - y, w = c + k + (h >> 20 & 1023) / 1023f - z, d = u * u + v * v + w * w; if (d < best) best = d; } return Mathf.Clamp01(1 - Mathf.Sqrt(best));
        }
        static float Slope(uint h, float x, float y, float z) { switch (h % 12) { case 0: return x + y; case 1: return y - x; case 2: return x - y; case 3: return -x - y; case 4: return x + z; case 5: return z - x; case 6: return x - z; case 7: return -x - z; case 8: return y + z; case 9: return z - y; case 10: return y - z; default: return -y - z; } }
        static float Hills(float x, float y, float z, int n, int seed)
        {
            x *= n; y *= n; z *= n; int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y), c = Mathf.FloorToInt(z); x -= a; y -= b; z -= c; float S(float t) => t * t * t * (t * (t * 6 - 15) + 10); float u = S(x), v = S(y), w = S(z);
            float G(int i, int j, int k) => Slope(Hash(Wrap(a + i, n), Wrap(b + j, n), Wrap(c + k, n), seed), x - i, y - j, z - k); float L(float p, float q, float t) => p + (q - p) * t; return L(L(L(G(0, 0, 0), G(1, 0, 0), u), L(G(0, 1, 0), G(1, 1, 0), u), v), L(L(G(0, 0, 1), G(1, 0, 1), u), L(G(0, 1, 1), G(1, 1, 1), u), v), w);
        }
        static float Many(float x, float y, float z, int n, int octaves, int seed) { float s = 0, a = 0.5f, all = 0; for (int o = 0; o < octaves; o++) { s += Hills(x, y, z, n << o, seed + o) * a; all += a; a *= 0.5f; } return Mathf.Clamp01(0.5f + 0.72f * s / all); }
        static (Color32[], Color32[]) Make()
        {
            var big = new Color32[N * N * N]; var fine = new Color32[M * M * M]; byte B(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255);
            Parallel.For(0, N, z => { for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + 0.5f) / N, v = (y + 0.5f) / N, w = (z + 0.5f) / N; float h0 = Heads(u, v, w, 4, 1), h1 = Heads(u, v, w, 8, 2), h2 = Heads(u, v, w, 16, 3), hills = Many(u, v, w, 4, 4, 11), round = h0 * 0.625f + h1 * 0.25f + h2 * 0.125f; /* hills that have been given round heads */ float body = Mathf.Clamp01(round + hills * (1 - round) * 0.95f); big[(z * N + y) * N + x] = new Color32(B(body), B(h0 * 0.6f + h1 * 0.4f), B(h1 * 0.6f + h2 * 0.4f), B(Many(u, v, w, 3, 4, 31))); } });
            /* all of the range is used: only then the borders of a cloud get torn */ void Stretch(Color32[] c, Func<Color32, byte> get, Func<Color32, byte, Color32> set, float lo, float hi) { var l = new int[256]; foreach (Color32 p in c) l[get(p)]++; int At(float part) { int n = 0; for (int i = 0; i < 256; i++) if ((n += l[i]) >= c.Length * part) return i; return 255; } float a = At(lo), b = Mathf.Max(a + 1, At(hi)); for (int i = 0; i < c.Length; i++) c[i] = set(c[i], B((get(c[i]) - a) / (b - a))); }
            Parallel.For(0, M, z => { for (int y = 0; y < M; y++) for (int x = 0; x < M; x++) { float u = (x + 0.5f) / M, v = (y + 0.5f) / M, w = (z + 0.5f) / M, r = Heads(u, v, w, 3, 5) * 0.55f + Heads(u, v, w, 6, 6) * 0.3f + Heads(u, v, w, 11, 7) * 0.15f; fine[(z * M + y) * M + x] = new Color32(B(r), B(r), B(r), 255); } }); Stretch(fine, p => p.r, (p, v) => new Color32(v, v, v, 255), 0.01f, 0.99f); Stretch(big, p => p.g, (p, v) => { p.g = v; return p; }, 0.01f, 0.99f); Stretch(big, p => p.b, (p, v) => { p.b = v; return p; }, 0.01f, 0.99f); return (big, fine);
        }
    }

    /// The sky and the mist of one place.
    public sealed class SceneClouds : MonoBehaviour
    {
        static readonly Dictionary<string, CloudsFile> Files = new Dictionary<string, CloudsFile>(); static readonly System.Text.RegularExpressions.Regex Skies = new System.Text.RegularExpressions.Regex("^(yun|tiankong)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        SceneView _scene; string _key = ""; int _turn; readonly List<(Renderer r, Material was, Material now)> _domes = new List<(Renderer, Material, Material)>(); readonly List<GameObject> _lands = new List<GameObject>(); readonly List<Texture2D> _made = new List<Texture2D>(); public CloudsFile File { get; private set; } public bool On => File != null && isActiveAndEnabled; public bool Skyey => File != null && File.Cover > 0; public int Domes => _domes.Count; /* how far away the painted sky is; 0: there is none */ public float Far => _domes.Count == 0 ? 0 : _wide; public float Took { get; private set; }
        public Color Lit { get; private set; } public Color Shade { get; private set; } public Color Haze { get; private set; } public Vector3 Sun { get; private set; } public float Drift { get; private set; } /* how high the lower ground lies where one can walk */ public float Level { get; private set; }

        public IEnumerator Look(SceneView s)
        {
            _scene = s; string key = ""; CloudsFile f = SceneSurfaces.Ask(PackFiles.Clouds, s, Files, CloudsFile.Parse, ref key); if (key == _key) yield break; _key = key; int turn = ++_turn; Clear(); if (f == null || !SystemInfo.supports3DTextures) yield break; float from = Time.realtimeSinceStartup;
            while (!CloudNoise.Ready()) { if (Time.realtimeSinceStartup - from > 15) { Debug.LogWarning("[clouds] no noise"); yield break; } yield return null; }
            var skies = new List<MeshRenderer>(); foreach (string layer in new[] { "sky", "world", "clip", "clipNA" }) { Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true)) if (f.Named ? f.Sky.Has(r.name) : layer == "sky" && Skies.IsMatch(r.name)) skies.Add(r); }
            var pictures = new Dictionary<Texture, (Texture2D calm, float[] tones, Texture2D land)>(); var ready = new List<(MeshRenderer r, Material was, Texture2D calm, Texture2D land)>(); float[] own = null; if (f.Cover > 0) foreach (MeshRenderer r in skies)
            {
                Material was = r.sharedMaterial; Texture t = was == null ? null : was.GetTexture("_MainTex"); if (t == null) continue; if (!pictures.TryGetValue(t, out var c))
                {
                    var p = new SceneGround.Picture(); IEnumerator copy = SceneGround.Copy(t, 1024, p); bool more = copy.MoveNext(); if (more && !s.Done) UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests(); while (more && copy.MoveNext()) yield return null; if (turn != _turn) yield break; if (p.Px == null) continue; Task<(Color32[], float[], Color32[])> job = Task.Run(() => Calm(p.Px, p.W, p.H, f.Calm, f.Ground)); while (!job.IsCompleted) yield return null; if (turn != _turn) yield break; if (job.IsFaulted) { Debug.LogWarning("[clouds] " + job.Exception.GetBaseException().Message); continue; }
                    var calm = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true) { name = "calm sky", wrapMode = t.wrapMode, filterMode = FilterMode.Bilinear }; calm.SetPixels32(job.Result.Item1); calm.Apply(true, true); _made.Add(calm); Texture2D land = null; if (job.Result.Item3 != null) { land = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true) { name = "land in the sky", wrapMode = t.wrapMode, filterMode = FilterMode.Bilinear }; land.SetPixels32(job.Result.Item3); land.Apply(true, true); _made.Add(land); } pictures[t] = c = (calm, job.Result.Item2, land);
                }
                /* the largest dome gives the colours */ if (own == null || r.bounds.size.magnitude > _largest) { own = c.tones; _largest = r.bounds.size.magnitude; _wide = Mathf.Max(r.bounds.extents.x, r.bounds.extents.z); }
                ready.Add((r, was, c.calm, c.land));
            }
            /* all of them change in one picture */ foreach (var (r, was, calm, land) in ready)
            {
                /* a sky that is a part of the ground hides what is behind it: here it is behind everything */ var now = new Material(was) { renderQueue = was.renderQueue < 1100 ? was.renderQueue : 1000 }; now.SetTexture("_MainTex", calm); now.SetFloat("_ZWrite", 0); foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors" }) now.SetShaderPassEnabled(pass, false); r.sharedMaterial = now; _domes.Add((r, was, now)); if (land == null) continue;
                /* hills that are painted on the sky stand before the clouds */ var m = new Material(was) { renderQueue = 2001 }; m.SetTexture("_MainTex", land); m.SetFloat("_ZWrite", 1); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_PAL4_CLIP"); foreach (string pass in new[] { "DepthOnly", "DepthNormals", "MotionVectors" }) m.SetShaderPassEnabled(pass, true); m.SetShaderPassEnabled("ShadowCaster", false); var o = new GameObject("land in the sky") { layer = r.gameObject.layer }; o.transform.SetParent(r.transform, false); o.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; var q = o.AddComponent<MeshRenderer>(); q.sharedMaterial = m; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; q.receiveShadows = false; _lands.Add(o);
            }
            Color Of(float[] given, int at, Color usual) => given != null ? new Color(given[0], given[1], given[2]) : own != null ? new Color(own[at], own[at + 1], own[at + 2]) : usual; Lit = Of(f.Lit, 0, Color.white); Shade = Of(f.Shade, 3, new Color(0.62f, 0.7f, 0.82f)); Haze = Of(f.MistColor, 6, new Color(0.8f, 0.85f, 0.88f));
            if (f.Misty) Level = Lower(s); SunLook sun = SunLook.Of(s.Place); Sun = -(Quaternion.Euler(sun?.Pitch ?? f.SunPitch, sun?.Yaw ?? f.SunYaw, 0) * Vector3.forward); /* every place has its own piece of the sky, the same each time */ if (Drift == 0) { uint h = 2166136261; foreach (char c in s.Place) h = (h ^ c) * 16777619; Drift = 1 + h % 5000; } File = f; Took = Time.realtimeSinceStartup - from; Debug.Log($"[clouds] {s.Place}: {_domes.Count} skies, light {Lit}, shade {Shade}, haze {Haze}, {Took * 1000:0} ms");
        }
        float _largest, _wide;
        static float Lower(SceneView s) { var l = new List<(float y, float a)>(); float all = 0; foreach (var t in s.Floor.Pieces()) { float a = Vector3.Cross(t.b - t.a, t.c - t.a).magnitude; if (a < 1) continue; l.Add(((t.a.y + t.b.y + t.c.y) / 3, a)); all += a; } if (l.Count == 0) return 0; l.Sort((x, y) => x.y.CompareTo(y.y)); float n = 0; foreach (var (y, a) in l) if ((n += a) >= all * 0.25f) return y; return l[l.Count - 1].y; }
        /// Takes the painted clouds out: every row gets the colour of its clear parts. Also tells the colours of light, shade and haze.
        static (Color32[], float[], Color32[]) Calm(Color32[] c, int w, int h, float share, float ground)
        {
            /* where the painted land ends in each column: below that the picture stays as it is */ Color32[] land = null; if (ground > 0) { land = (Color32[])c.Clone(); var line = new int[w]; for (int x = 0; x < w; x++) { int y = Mathf.Min(h - 1, (int)(ground * h)), miss = 0; for (; y > 0 && miss < 4; y--) { Color32 p = c[y * w + x]; miss = p.b > p.r + 18 ? 0 : miss + 1; } line[x] = y + miss; } for (int x = 0; x < w; x++) { var near = new int[7]; for (int k = 0; k < 7; k++) near[k] = line[(x + k - 3 + w) % w]; Array.Sort(near); for (int y = 0; y < h; y++) { Color32 p = land[y * w + x]; p.a = (byte)(y <= near[3] ? 255 : 0); land[y * w + x] = p; } } }
            var o = new Color32[c.Length]; var row = new Vector3[h]; var l = new int[256]; int B(Color32 p) => (p.r * 77 + p.g * 150 + p.b * 29) >> 8; for (int y = 0; y < h; y++) { Array.Clear(l, 0, 256); for (int x = 0; x < w; x++) l[B(c[y * w + x])]++; int n = 0, most = 255; for (int i = 0; i < 256; i++) if ((n += l[i]) >= w * 0.32f) { most = i; break; } Vector3 s = default; int m = 0; for (int x = 0; x < w; x++) { Color32 p = c[y * w + x]; if (B(p) <= most) { s += new Vector3(p.r, p.g, p.b); m++; } } row[y] = s / Mathf.Max(1, m); }
            var soft = new Vector3[h]; int reach = Mathf.Max(2, h / 14); int low = Mathf.Min(h - 1, (int)(ground * h)); for (int y = 0; y < h; y++) { Vector3 s = default; float all = 0; for (int k = -reach; k <= reach; k++) { int q = Mathf.Clamp(y + k, low, h - 1); float e = 1 - Mathf.Abs(k) / (reach + 1f); s += row[q] * e; all += e; } soft[y] = s / all; }
            uint dice = 12345; for (int y = 0; y < h; y++) { float k = share * (ground <= 0 ? 1 : Mathf.SmoothStep(0, 1, ((float)y / h - ground) / 0.07f)); for (int x = 0; x < w; x++) { Color32 p = c[y * w + x]; dice = dice * 1664525 + 1013904223; float d = (dice >> 24) / 255f; byte M(byte a, float b) => (byte)Mathf.Clamp(Mathf.FloorToInt(a + (b - a) * k + d), 0, 255); o[y * w + x] = new Color32(M(p.r, soft[y].x), M(p.g, soft[y].y), M(p.b, soft[y].z), p.a); } }
            Array.Clear(l, 0, 256); int count = 0; for (int y = low; y < h; y++) for (int x = 0; x < w; x += 2) { l[B(c[y * w + x])]++; count++; } int At(float part) { int n = 0; for (int i = 0; i < 256; i++) if ((n += l[i]) >= count * part) return i; return 255; } int bright = At(0.965f), a0 = At(0.3f), a1 = At(0.65f); Vector3 lit = default, mid = default; int nl = 0, nm = 0; for (int y = low; y < h; y++) for (int x = 0; x < w; x += 2) { Color32 p = c[y * w + x]; int b = B(p); if (b >= bright) { lit += new Vector3(p.r, p.g, p.b); nl++; } if (b >= a0 && b <= a1) { mid += new Vector3(p.r, p.g, p.b); nm++; } }
            lit /= 255f * Mathf.Max(1, nl); mid /= 255f * Mathf.Max(1, nm); float top = Mathf.Max(lit.x, Mathf.Max(lit.y, lit.z)); float warm = Mathf.Clamp01((lit.x - lit.z) * 6 + (mid.x - mid.z) * 2.5f); lit = Vector3.Lerp(lit, Vector3.one * top, 0.35f * (1 - warm)); /* by day the sun on a cloud is white, whatever the painter had left */ float up = top > 0.6f ? 1 / top : 1.25f; lit *= up; float grey = (mid.x + mid.y + mid.z) / 3; Vector3 shade = Vector3.Lerp(Vector3.Lerp(mid, Vector3.one * grey, 0.4f * (1 - warm)), lit, 0.18f); Vector3 edge = soft[Mathf.Clamp(low + h / 8, 0, h - 1)] / 255f, haze = Vector3.Lerp(edge, lit, 0.25f); return (o, new[] { lit.x, lit.y, lit.z, shade.x, shade.y, shade.z, haze.x, haze.y, haze.z }, land);
        }
        void Clear() { File = null; _largest = 0; foreach (var (r, was, now) in _domes) { if (r != null && r.sharedMaterial == now) r.sharedMaterial = was; Destroy(now); } _domes.Clear(); foreach (GameObject o in _lands) if (o != null) { Destroy(o.GetComponent<MeshRenderer>().sharedMaterial); Destroy(o); } _lands.Clear(); foreach (Texture2D t in _made) Destroy(t); _made.Clear(); }
        /// The player has changed something.
        public void Again() { if (_scene != null && isActiveAndEnabled) StartCoroutine(Look(_scene)); }
        void Update() { if (File != null) Drift += Time.deltaTime * File.Speed; }
        void OnDestroy() => Clear();
    }
}
