// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Falls and brooks: the part of the better water that runs. The original slides a picture along the surface; here threads of water run over it, and spray stands where a fall lands.

using System.Collections.Generic;
using System.Text.RegularExpressions;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    /// One mesh of running water: the plain picture of the original, or water with threads, foam and spray.
    public sealed class FlowFace : MonoBehaviour
    {
        static readonly Regex Names = new Regex("^pb\\d{2}$", RegexOptions.IgnoreCase); public static bool Is(string texture) => Names.IsMatch(System.IO.Path.GetFileNameWithoutExtension(texture ?? "")); static Shader _shader;
        Renderer _r; Material _plain, _wet, _mist, _pale; Texture2D _paleSkin; Mesh _mesh; GameObject _spray, _twin; Vector2 _run; float _speed; Vector3 _size; public int Puffs { get; private set; } public bool On { get; private set; } public Bounds Bounds => _r.bounds; public float Speed => _speed; public Vector3 Size => _size; /* a fluid runs in its place (Fluid.cs) */ public bool Covered { get; private set; } internal void Cover(bool on) { if (Covered == on) return; Covered = on; Apply(); }

        /// Only what really runs: the same pictures also lie still on some pools.
        internal bool Begin(List<RwUvAnim> anims)
        {
            _r = GetComponent<Renderer>(); _plain = _r.sharedMaterial; Mesh m = GetComponent<MeshFilter>().sharedMesh; RwUvAnim.EvaluateUnity(anims, 0, out float _, out float _, out float x0, out float _, out float _, out float y0); const float dt = 0.02f; RwUvAnim.EvaluateUnity(anims, dt, out float _, out float _, out float x1, out float _, out float _, out float y1);
            /* what lies at a place of the picture runs against the way the picture is moved */ Vector2 v = -new Vector2(x1 - x0, y1 - y0) / dt; _speed = v.magnitude; if (_speed < 0.02f || _speed > 20 || m == null || m.uv.Length == 0) return false; _run = v / _speed; Measure(m); return true;
        }
        /// How large the picture is on the surface, across the water and along it.
        void Measure(Mesh m)
        {
            Vector3[] v = m.vertices; Vector2[] uv = m.uv; int[] t = m.triangles; Vector2 side = new Vector2(-_run.y, _run.x); float all = 0, along = 0, across = 0;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = v[t[i + 1]] - v[t[i]], b = v[t[i + 2]] - v[t[i]]; Vector2 p = uv[t[i + 1]] - uv[t[i]], q = uv[t[i + 2]] - uv[t[i]]; float det = p.x * q.y - p.y * q.x; if (Mathf.Abs(det) < 1e-9f) continue; Vector3 du = (a * q.y - b * p.y) / det, dv = (b * p.x - a * q.x) / det; float w = Vector3.Cross(a, b).magnitude;
                all += w; along += w * Mathf.Log(Mathf.Max(1, (du * _run.x + dv * _run.y).magnitude)); across += w * Mathf.Log(Mathf.Max(1, (du * side.x + dv * side.y).magnitude));
            }
            if (all <= 0) { _size = new Vector3(300, 300, 1); return; } float x = Mathf.Exp(across / all), y = Mathf.Exp(along / all); /* the threads of a high fall that is seen from far away are larger */ _size = new Vector3(x, y, Mathf.Clamp(Mathf.Sqrt(x * y) / 420, 0.6f, 4));
        }
        public void Apply()
        {
            bool on = Visuals.Water; if (on && _wet == null) { if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Flow"); if (_shader == null || !_shader.isSupported) on = false; else { _wet = new Material(_shader); _wet.SetTexture("_MainTex", _plain.GetTexture("_MainTex")); _wet.SetTexture("_LightTex", _plain.GetTexture("_LightTex")); foreach (string n in new[] { "_Color", "_Saturation" }) _wet.SetVector(n, _plain.GetVector(n)); _wet.SetVector("_Run", new Vector4(_run.x, _run.y, _speed)); _wet.SetVector("_Size", _size); _wet.SetShaderPassEnabled("SRPDefaultUnlit", false); _wet.renderQueue = 2910; Mesh plain = GetComponent<MeshFilter>().sharedMesh; _mesh = Along(plain); GetComponent<MeshFilter>().sharedMesh = _mesh; } }
            On = on; _r.forceRenderingOff = Covered; _r.sharedMaterial = on ? _wet : _plain; /* it looks at the picture behind it, which the mirrors do not have */ gameObject.layer = on ? 4 : 0; if (on && _twin == null) { _twin = new GameObject("in the mirror") { layer = 3 }; _twin.transform.SetParent(transform, false); _twin.AddComponent<MeshFilter>().sharedMesh = _mesh; var r = _twin.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.sharedMaterial = _plain; } if (_twin != null) { _twin.SetActive(on); _twin.GetComponent<MeshRenderer>().sharedMaterial = on && Covered ? Pale() : _plain; } if (on && _spray == null && !Covered) Spray(); if (_spray != null) _spray.SetActive(on && !Covered);
        }
        /// The mirrors show the picture of the original also where a fluid runs; as white as that one.
        Material Pale()
        {
            if (_pale != null) return _pale; Texture t = _plain.GetTexture("_MainTex"); if (t == null) return _plain; int w = Mathf.Min(256, t.width), h = Mathf.Min(256, t.height); RenderTexture r = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32), was = RenderTexture.active; Graphics.Blit(t, r); RenderTexture.active = r; _paleSkin = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = t.name + " pale", wrapMode = t.wrapMode }; _paleSkin.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r);
            Color32[] p = _paleSkin.GetPixels32(); float most = 1; foreach (Color32 c in p) most = Mathf.Max(most, c.r + c.g + c.b); for (int i = 0; i < p.Length; i++) { float l = Mathf.Lerp(0.5f, 1, (p[i].r + p[i].g + p[i].b) / most) * 255; p[i] = new Color32((byte)(l * 0.86f), (byte)(l * 0.95f), (byte)l, p[i].a); } _paleSkin.SetPixels32(p); _paleSkin.Apply(true, true); _pale = new Material(_plain); _pale.SetTexture("_MainTex", _paleSkin); return _pale;
        }
        /// The pictures begin anew at many borders of the surface. The threads must not: so every corner is told how far across and along the water it lies, counted on from its neighbours, and how level the water is around it.
        Mesh Along(Mesh of)
        {
            Vector3[] v = of.vertices; Vector2[] uv = of.uv; int[] t = of.triangles; int corners = t.Length / 3 * 3; Matrix4x4 to = transform.localToWorldMatrix; var same = new Dictionary<Vector3Int, int>(); var id = new int[v.Length]; for (int i = 0; i < v.Length; i++) { Vector3Int k = Vector3Int.RoundToInt(v[i] * 2); if (!same.TryGetValue(k, out id[i])) same[k] = id[i] = same.Count; }
            int n = same.Count; var level = new Vector2[n]; var next = new List<(int to, float d)>[n]; for (int i = 0; i < n; i++) next[i] = new List<(int, float)>(); Vector2 side = new Vector2(-_run.y, _run.x); Vector2 In(int i) => new Vector2(Vector2.Dot(uv[i], side) * _size.x, Vector2.Dot(uv[i], _run) * _size.y); var own = new Vector2[corners]; var edges = new Dictionary<(int, int), int>(); var joints = new List<(float cost, int a, int b, float shift)>();
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 e = to.MultiplyVector(v[t[i + 1]] - v[t[i]]), g = to.MultiplyVector(v[t[i + 2]] - v[t[i]]), c = Vector3.Cross(e, g); float a = c.magnitude; if (a < 1e-3f) continue; Vector3 up = c / a; if (up.y < -0.3f) up = -up; Vector2 x = In(t[i + 1]) - In(t[i]), y = In(t[i + 2]) - In(t[i]);
                /* on a slope water runs down, however the picture was laid on it; where it is level only the picture tells the way */ if (Mathf.Abs(up.y) < 0.85f) { Vector3 down = (up * up.y - Vector3.up).normalized, over = Vector3.Cross(up, down); x = new Vector2(Vector3.Dot(e, over), Vector3.Dot(e, down)); y = new Vector2(Vector3.Dot(g, over), Vector3.Dot(g, down)); }
                else { float det = x.x * y.y - x.y * y.x; if (Mathf.Abs(det) > 1e-6f && Vector3.Dot(Vector3.Cross(up, (g * x.x - e * y.x) / det), (e * y.y - g * x.y) / det) < 0) { x.x = -x.x; y.x = -y.x; } }
                own[i + 1] = x; own[i + 2] = y; for (int k = 0; k < 3; k++)
                {
                    int p = i + k, q = i + (k + 1) % 3, P = id[t[p]], Q = id[t[q]]; if (P == Q) continue; Vector2 d = own[q] - own[p]; next[P].Add((Q, d.y)); next[Q].Add((P, -d.y)); level[P] += new Vector2(Mathf.Abs(c.y), a); level[Q] += new Vector2(Mathf.Abs(c.y), a);
                    var key = P < Q ? (P, Q) : (Q, P); if (!edges.TryGetValue(key, out int o)) { edges[key] = p; continue; } int o2 = o / 3 * 3 + (o % 3 + 1) % 3; joints.Add((Mathf.Abs(d.y) / Mathf.Max(0.01f, d.magnitude), o / 3, i / 3, (own[o].x + own[o2].x - own[p].x - own[q].x) / 2));
                }
            }
            /* Across: first what follows each other in the run is joined, then what lies side by side. Where water goes all round something one border stays open, and that one runs with the threads. */
            var root = new int[corners / 3]; var off = new float[root.Length]; for (int i = 0; i < root.Length; i++) root[i] = i; (int, float) Find(int i) { float o = 0; while (root[i] != i) { o += off[i]; i = root[i]; } return (i, o); }
            joints.Sort((a, b) => a.cost.CompareTo(b.cost)); foreach (var (_, a, b, shift) in joints) { var (ra, oa) = Find(a); var (rb, ob) = Find(b); if (ra == rb) continue; root[rb] = ra; off[rb] = oa + shift - ob; }
            var across = new float[corners]; var around = new List<int>[n]; for (int i = 0; i < corners; i++) { across[i] = own[i].x + Find(i / 3).Item2; (around[id[t[i]]] ??= new List<int>()).Add(i); }
            /* small gaps between neighbours are closed */ foreach (List<int> l in around) { if (l == null) continue; l.Sort((a, b) => across[a].CompareTo(across[b])); for (int i = 0; i < l.Count;) { int e = i + 1; float sum = across[l[i]]; while (e < l.Count && across[l[e]] - across[l[e - 1]] < 14 * _size.z) sum += across[l[e++]]; for (int k = i; k < e; k++) across[l[k]] = sum / (e - i); i = e; } }
            /* Along: where two ways round do not agree the difference is spread. One piece of water begins at 0 and tells its length. */
            var at = new float[n]; var part = new int[n]; for (int p = 0; p < n; p++) part[p] = -1; var ends = new List<Vector2>(); var wait = new Queue<int>(); for (int i = 0; i < n; i++) { if (part[i] >= 0) continue; int me = ends.Count; ends.Add(new Vector2(1e9f, -1e9f)); part[i] = me; wait.Enqueue(i); while (wait.Count > 0) { int p = wait.Dequeue(); foreach (var (q, d) in next[p]) if (part[q] < 0) { part[q] = me; at[q] = at[p] + d; wait.Enqueue(q); } } }
            int turns = Mathf.Clamp(600000 / Mathf.Max(1, t.Length), 10, 150); for (int k = 0; k < turns; k++) for (int p = 0; p < n; p++) { if (next[p].Count == 0) continue; float s = 0; foreach (var (q, d) in next[p]) s += at[q] - d; at[p] = s / next[p].Count; } for (int p = 0; p < n; p++) { Vector2 e = ends[part[p]]; ends[part[p]] = new Vector2(Mathf.Min(e.x, at[p]), Mathf.Max(e.y, at[p])); }
            var flat = new float[n]; for (int p = 0; p < n; p++) flat[p] = level[p].y > 0 ? level[p].x / level[p].y : 1; var soft = new float[n]; for (int p = 0; p < n; p++) { float s = flat[p] * 2, w = 2; foreach (var (q, _) in next[p]) { s += flat[q] * 0.5f; w += 0.5f; } soft[p] = s / w; }
            T[] Each<T>(T[] all) { if (all == null || all.Length != v.Length) return null; var r = new T[corners]; for (int i = 0; i < corners; i++) r[i] = all[t[i]]; return r; } var told = new Vector4[corners]; var order = new int[corners]; for (int i = 0; i < corners; i++) { int p = id[t[i]]; Vector2 e = ends[part[p]]; order[i] = i; told[i] = new Vector4(across[i], at[p] - e.x, soft[p], e.y - e.x); }
            var m = new Mesh { name = of.name, indexFormat = corners > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(Each(v)); if (Each(of.normals) is Vector3[] normals) m.SetNormals(normals); if (Each(of.colors32) is Color32[] colors) m.SetColors(colors); m.SetUVs(0, Each(uv)); if (Each(of.uv2) is Vector2[] light) m.SetUVs(1, light); m.SetUVs(2, told); m.SetTriangles(order, 0); m.bounds = of.bounds; return m;
        }
        /// Finds the places where falling water ends, and puts slowly rising puffs there.
        void Spray()
        {
            Mesh m = GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 to = transform.localToWorldMatrix; float cell = 55 * _size.z; var low = new Dictionary<(int, int), Vector3>(); var high = new Dictionary<(int, int), float>(); var slope = new Dictionary<(int, int), Vector3>(); (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = to.MultiplyPoint3x4(v[t[i]]), b = to.MultiplyPoint3x4(v[t[i + 1]]), c = to.MultiplyPoint3x4(v[t[i + 2]]), n = Vector3.Cross(b - a, c - a); if (n.magnitude < 1 || Mathf.Abs(n.normalized.y) > 0.6f) continue;
                /* the edges of large triangles pass through several cells */ void Edge(Vector3 p, Vector3 q) { int k = Mathf.Clamp(Mathf.CeilToInt((q - p).magnitude / (cell * 0.7f)), 1, 40); for (int j = 0; j <= k; j++) { Vector3 e = Vector3.Lerp(p, q, (float)j / k); var g = Key(e); if (!low.TryGetValue(g, out Vector3 l) || e.y < l.y) low[g] = e; if (!high.TryGetValue(g, out float h) || e.y > h) high[g] = e.y; } } Edge(a, b); Edge(b, c); Edge(c, a);
            }
            var foot = new List<(Vector3 at, float fall)>(); foreach (var g in low) { float top = high[g.Key], under = g.Value.y; bool lowest = true; for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) { var k = (g.Key.Item1 + x, g.Key.Item2 + z); if (!low.TryGetValue(k, out Vector3 o)) continue; if (Mathf.Abs(x) < 2 && Mathf.Abs(z) < 2) top = Mathf.Max(top, high[k]); if (o.y < under - cell * 0.8f) lowest = false; } if (lowest && top - under > 70) foot.Add((g.Value, top - under)); }
            foot.Sort((a, b) => a.at.x != b.at.x ? a.at.x.CompareTo(b.at.x) : a.at.z.CompareTo(b.at.z)); const int Most = 90, Each = 4; int step = Mathf.Max(1, Mathf.CeilToInt((float)foot.Count / Most)); var p3 = new List<Vector3>(); var k4 = new List<Vector4>(); var c4 = new List<Color32>(); var tri = new List<int>(); int seed = 1;
            for (int i = 0; i < foot.Count; i += step) for (int j = 0; j < Each; j++) { float own = Mathf.Repeat(seed++ * 0.61803f, 1), size = Mathf.Clamp(foot[i].fall * 0.16f, 22, 260) * (0.7f + 0.6f * Mathf.Repeat(own * 5.3f, 1)); int f = p3.Count; for (int c = 0; c < 4; c++) { p3.Add(foot[i].at + Vector3.up * size * 0.12f); k4.Add(new Vector4(c % 3 == 0 ? -1 : 1, c < 2 ? -1 : 1, size, own)); c4.Add(new Color32(255, 255, 255, (byte)(foot[i].fall > 200 ? 92 : 66))); } tri.AddRange(new[] { f, f + 1, f + 2, f, f + 2, f + 3 }); }
            Puffs = p3.Count / 4; if (Puffs == 0) return; var mesh = new Mesh { name = "spray", indexFormat = p3.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertices(p3); mesh.SetUVs(0, k4); mesh.SetColors(c4); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); Bounds box = mesh.bounds; box.Expand(700); mesh.bounds = box;
            _spray = new GameObject("spray") { layer = 4 }; _spray.transform.SetParent(transform, false); _spray.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); _spray.AddComponent<MeshFilter>().sharedMesh = mesh; var r = _spray.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            _mist = new Material(_shader) { renderQueue = 2990 }; _mist.SetShaderPassEnabled("UniversalForward", false); _mist.SetColor("_Color", Tone()); r.sharedMaterial = _mist;
        }
        /// White by day, and as dim as its water at night.
        internal Color Tone()
        {
            Texture t = _plain.GetTexture("_MainTex"); if (t == null) return Color.white; RenderTexture small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, small); RenderTexture.active = small; var c = new Texture2D(8, 8, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(small); Color sum = Color.black; foreach (Color x in c.GetPixels()) sum += x / 64; Destroy(c);
            float top = Mathf.Max(sum.r, Mathf.Max(sum.g, sum.b)); if (top < 0.02f) return new Color(0.2f, 0.22f, 0.26f, 1); Color own = Color.Lerp(sum / top, Color.white, 0.65f) * Mathf.Min(1, top * 1.12f + 0.04f); own.a = 1; return own;
        }
        void OnDestroy() { if (_wet != null) Destroy(_wet); if (_mist != null) Destroy(_mist); if (_pale != null) Destroy(_pale); if (_paleSkin != null) Destroy(_paleSkin); if (_mesh != null) Destroy(_mesh); if (_spray != null) Destroy(_spray.GetComponent<MeshFilter>().sharedMesh); }
    }
}
