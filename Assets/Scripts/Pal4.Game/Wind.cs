// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The plants of the original move in the wind and give way to whoever walks through. Which ones do is told by packs (scene/wind); the models and pictures stay as they are.
// The breeze with slower gusts and the bending under feet follow the idea of the plants of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, GPL-3.0).

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// One mesh with plants: how far every corner of it moves, and the two materials.
    public sealed class PlantFace : MonoBehaviour
    {
        static Shader _shader; Renderer _r; Material _plain, _moved; internal Material Plain => _plain; internal Material Moved => _moved; Bounds _own; Mesh _mesh; public int Moving { get; private set; } public bool On { get; private set; } internal object Of;
        /// How large a thing of each kind sways, in shares of its size, with the least and the most; and how much it trembles.
        static readonly (float share, float least, float most, float tremble)[] Kinds = { (0.16f, 0.6f, 5.5f, 0.35f), (0.035f, 1.2f, 7f, 1.1f), (0.03f, 0.8f, 5f, 0.6f), (0.018f, 1.5f, 9f, 0.5f) }; const float Reach = 24, Blade = 16;

        /// Another mesh than the one that was measured.
        internal bool Other => _mesh != GetComponent<MeshFilter>().sharedMesh;
        /// What the measuring needs and what comes out of it; that part may run on any thread.
        internal sealed class Job { public PlantFace Face; public List<WindPlant> Plants; public Vector3[] V; public Vector2[] Uv; public int[] T; public int Moving; public List<Vector4> Ways; }
        /// Reads the mesh. Null when its corners have no pictures.
        internal Job Begin(List<WindPlant> plants, object of)
        {
            Of = of; Moving = 0; _r = GetComponent<Renderer>(); if (_plain == null) _plain = _r.sharedMaterial; if (Other) { _mesh = GetComponent<MeshFilter>().sharedMesh; _own = _mesh.bounds; } var j = new Job { Face = this, Plants = plants, V = _mesh.vertices, Uv = _mesh.uv, T = _mesh.triangles }; return j.Uv.Length < j.V.Length ? null : j;
        }
        /// Gives the mesh what was measured.
        internal void Take(Job j) { Moving = j.Moving; if (j.Ways != null) _mesh.SetUVs(2, j.Ways); }
        /// Measures the plants of the mesh.
        internal static void Measure(Job j)
        {
            Vector3[] v = j.V; Vector2[] uv = j.Uv; int[] t = j.T; List<WindPlant> plants = j.Plants; int moving = 0;
            // corners in the same place are one corner, and triangles that touch are one plant
            var place = new Dictionary<long, int>(v.Length, Mixed.One); var id = new int[v.Length]; for (int i = 0; i < v.Length; i++) { long k = Mixed.Of(Mathf.RoundToInt(v[i].x * 10), Mathf.RoundToInt(v[i].y * 10), Mathf.RoundToInt(v[i].z * 10)); if (!place.TryGetValue(k, out id[i])) place[k] = id[i] = place.Count; }
            int n = place.Count; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            var which = new sbyte[t.Length / 3]; var cell = new Vector2[which.Length]; for (int i = 0; i < which.Length; i++)
            {
                Vector2 c = (uv[t[i * 3]] + uv[t[i * 3 + 1]] + uv[t[i * 3 + 2]]) / 3; cell[i] = new Vector2(Mathf.Floor(c.x), Mathf.Floor(c.y)); float x = c.x - cell[i].x, y = 1 - (c.y - cell[i].y); which[i] = -1; for (int k = 0; k < plants.Count && k < 100; k++) if (plants[k].Has(x, y)) { which[i] = (sbyte)k; break; } if (which[i] < 0) continue; moving++;
                int a = Top(id[t[i * 3]]); up[Top(id[t[i * 3 + 1]])] = a; up[Top(id[t[i * 3 + 2]])] = Top(a);
            }
            j.Moving = moving; if (moving == 0) return; var low = new Vector3[n]; var high = new Vector3[n]; for (int i = 0; i < n; i++) { low[i] = Vector3.one * float.MaxValue; high[i] = -low[i]; }
            for (int i = 0; i < t.Length; i++) if (which[i / 3] >= 0) { int a = Top(id[t[i]]); low[a] = Vector3.Min(low[a], v[t[i]]); high[a] = Vector3.Max(high[a], v[t[i]]); }
            // a long row of grass that climbs a hill stands on the ground under each blade, not on the lowest point of the row
            var foot = new float[n]; var head = new float[n]; for (int i = 0; i < n; i++) { foot[i] = float.MaxValue; head[i] = float.MinValue; } var cells = new Dictionary<long, List<Vector3>>(Mixed.One); bool Row(int a) { Vector3 z = high[a] - low[a]; float w = Mathf.Max(z.x, z.z); return w > 90 && w > z.y * 1.2f; } var seen = new bool[n];
            for (int i = 0; i < t.Length; i++) { int q = id[t[i]]; if (which[i / 3] < 0 || seen[q] || plants[which[i / 3]].Kind != WindKind.Grass) continue; seen[q] = true; int a = Top(q); if (!Row(a)) continue; Vector3 c = v[t[i]]; long k = Mixed.Of(a, Mathf.FloorToInt(c.x / Blade), Mathf.FloorToInt(c.z / Blade)); if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<Vector3>(); l.Add(c); }
            Array.Clear(seen, 0, n); if (cells.Count > 0) for (int i = 0; i < t.Length; i++) { int q = id[t[i]]; if (which[i / 3] < 0 || seen[q] || plants[which[i / 3]].Kind != WindKind.Grass) continue; seen[q] = true; int a = Top(q); if (!Row(a)) continue; Vector3 c = v[t[i]]; int x = Mathf.FloorToInt(c.x / Blade), y = Mathf.FloorToInt(c.z / Blade); for (int dx = -1; dx < 2; dx++) for (int dy = -1; dy < 2; dy++) if (cells.TryGetValue(Mixed.Of(a, x + dx, y + dy), out var l)) foreach (Vector3 o in l) if ((o.x - c.x) * (o.x - c.x) + (o.z - c.z) * (o.z - c.z) <= Blade * Blade) { foot[q] = Mathf.Min(foot[q], o.y); head[q] = Mathf.Max(head[q], o.y); } }
            var sum = new Vector4[n]; var count = new int[n]; for (int i = 0; i < t.Length; i++)
            {
                int s = t[i], q = id[s]; count[q]++; if (which[i / 3] < 0) continue; WindPlant p = plants[which[i / 3]]; int a = Top(q); Vector3 size = high[a] - low[a]; if (p.Kind == WindKind.Grass && head[q] >= foot[q]) size = new Vector3(0, head[q] - foot[q], 0); float tall = Mathf.Max(size.y, 0.01f), h = v[s].y - (size.x == 0 && size.z == 0 && head[q] >= foot[q] ? foot[q] : low[a].y), away; Vector2 c = cell[i / 3];
                if (p.Root != WindRoot.None) away = p.Away(uv[s].x - c.x, 1 - (uv[s].y - c.y)); else away = p.Kind == WindKind.Leaf ? 1 : p.Kind == WindKind.Vine ? 1 - h / tall : h / tall;
                var (share, least, most, tremble) = Kinds[(int)p.Kind]; float far = Mathf.Clamp(Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * share, least, most) * p.Sway; away = p.Kind == WindKind.Leaf ? 0.15f + 0.85f * away : Mathf.Pow(away, 1.35f); sum[q] += new Vector4(far * away, tremble * away * p.Sway, p.Foot ? h : 0, Mathf.Repeat(low[a].x * 0.0137f + low[a].z * 0.0091f, 1));
            }
            var k4 = new List<Vector4>(v.Length); for (int i = 0; i < v.Length; i++) { int q = id[i]; k4.Add(count[q] == 0 ? Vector4.zero : sum[q] / count[q]); } j.Ways = k4;
        }
        public void Turn(bool on)
        {
            if (on && _moved == null) { if (_shader == null) _shader = Resources.Load<Shader>("Shaders/Pal4Wind"); if (_shader == null || !_shader.isSupported) on = false; else { _moved = new Material(_shader); _moved.CopyPropertiesFromMaterial(_plain); _moved.renderQueue = _plain.renderQueue; _moved.EnableKeyword("_PAL4_WIND"); foreach (string pass in new[] { "Pal4Soft", "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors" }) _moved.SetShaderPassEnabled(pass, _plain.GetShaderPassEnabled(pass)); } }
            On = on; _r.sharedMaterial = on ? _moved : _plain; Bounds b = _own; if (on) b.Expand(Reach * 2); if (_mesh != null) _mesh.bounds = b;
        }
        void OnDestroy() { if (_moved != null) Destroy(_moved); }
    }

    /// The wind of one place: finds its plants, and remembers where somebody has walked.
    public sealed class SceneWind : MonoBehaviour
    {
        const int Feet = 8; const float Apart = 20, Rise = 1.6f; static readonly int WayId = Shader.PropertyToID("_WindWay"), FeetId = Shader.PropertyToID("_WindFeet"), PastId = Shader.PropertyToID("_WindPast"), NearId = Shader.PropertyToID("_WindNear"); static readonly Dictionary<string, WindFile> Files = new Dictionary<string, WindFile>();
        readonly List<PlantFace> _faces = new List<PlantFace>(); readonly Vector4[] _feet = new Vector4[Feet]; string _key = ""; WindFile _file; float _clock; bool _breeze; /* the pack that moves plants is on: what other packs plant moves everywhere, also where the original has no plants of its own */ int _next; Vector3 _last; public bool Blows => _file != null; public int Faces { get; private set; } public int Moving { get; private set; } public float Took { get; private set; } SceneView _scene;

        /// Looks what the packs say about this place now. Large places are measured over several frames while they load.
        public IEnumerator Look(SceneView s)
        {
            _scene = s; _breeze = false; foreach (var _ in Packs.For(PackFiles.Wind)) { _breeze = true; break; } var files = new List<WindFile>(); string key = ""; foreach (var (pack, path) in Packs.For(PackFiles.Wind, s.Place)) try { DateTime at = File.GetLastWriteTimeUtc(path); string k = path + "|" + at.Ticks; if (!Files.TryGetValue(k, out WindFile f)) Files[k] = f = WindFile.Parse(File.ReadAllText(path)); files.Add(f); key += k + "\n"; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PackageException) { Debug.LogWarning($"[wind] {pack.Id}: {e.Message}"); }
            if (key.Length > 0) key += s.Grown; if (key == _key) yield break; _key = key; foreach (PlantFace f in _faces) if (f != null) f.Turn(false); _file = null; Faces = Moving = 0; Took = 0; if (files.Count == 0) yield break; float from = Time.realtimeSinceStartup, slice = from; var found = new List<PlantFace>(); var jobs = new List<PlantFace.Job>();
            foreach (string layer in new[] { "world", "clip", "clipNA", "trans" })
            {
                Transform l = s.transform.Find(layer); if (l == null) continue; UvAnimator flows = l.GetComponent<UvAnimator>(); foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.GetComponent<WaterFace>() != null || flows != null && flows.Drives(r.sharedMaterial)) continue; List<WindPlant> p = null; foreach (WindFile f in files) if (f.Plants.TryGetValue(r.name, out p)) break; if (p == null) continue;
                    PlantFace face = r.GetComponent<PlantFace>(); if (face == null) { face = r.gameObject.AddComponent<PlantFace>(); _faces.Add(face); } found.Add(face); if (face.Other || !ReferenceEquals(face.Of, p)) { PlantFace.Job j = face.Begin(p, p); if (j != null) jobs.Add(j); }
                    if (!s.Done && Time.realtimeSinceStartup - slice > 0.03f) { yield return null; slice = Time.realtimeSinceStartup; }
                }
            }
            if (jobs.Count > 0) { Task work = Task.Run(() => Parallel.ForEach(jobs, PlantFace.Measure)); if (s.Done) work.Wait(); else while (!work.IsCompleted) yield return null; if (work.IsFaulted) { Debug.LogException(work.Exception.GetBaseException()); yield break; } }
            slice = Time.realtimeSinceStartup; foreach (PlantFace.Job j in jobs) { if (j.Face == null) continue; j.Face.Take(j); if (!s.Done && Time.realtimeSinceStartup - slice > 0.03f) { yield return null; slice = Time.realtimeSinceStartup; } }
            foreach (PlantFace face in found) { if (face == null || face.Moving == 0) continue; face.Turn(true); if (!face.On) continue; Faces++; Moving += face.Moving; }
            _file = Moving > 0 ? files[0] : null; Took = Time.realtimeSinceStartup - from; Debug.Log($"[wind] {key.Trim()}: {Faces} meshes, {Moving} triangles, {Took * 1000:0} ms");
        }
        /// The same at once, when the player has changed something.
        public void Again() { if (_scene == null) return; IEnumerator e = Look(_scene); while (e.MoveNext()) { } }

        /// Whoever leads bends what is under the feet; it stands up again a little later.
        void LateUpdate()
        {
            bool more = _scene != null && (_scene.Plants != null && _scene.Plants.Grows || _scene.Scatter != null && _scene.Scatter.Of(ScatterKind.Understory) + _scene.Scatter.Of(ScatterKind.Borders) > 0); if (_file == null && !more || SceneView.Live != _scene) return; float a = (_file?.Direction ?? 35) * Mathf.Deg2Rad; Shader.SetGlobalFloat(PastId, _clock); _clock += Time.deltaTime * (_file?.Speed ?? 1) * Mathf.Lerp(1, WeatherView.Gust, 0.5f); Shader.SetGlobalVector(WayId, new Vector4(Mathf.Sin(a), Mathf.Cos(a), /* without the pack that moves plants nothing blows */ (_file?.Strength ?? (_breeze ? 1 : 0)) * WeatherView.Gust, _clock)); for (int i = 1; i < Feet; i++) _feet[i].w = Mathf.MoveTowards(_feet[i].w, 0, Time.deltaTime / Rise);
            Main g = Main.Instance; Actor p = g == null || g.Battle != null ? null : g.Player; if (p == null || !p.Visible) _feet[0].w = Mathf.MoveTowards(_feet[0].w, 0, Time.deltaTime / Rise); else { Vector3 at = p.transform.position; if ((at - _last).sqrMagnitude > Apart * Apart) { _next = _next % (Feet - 1) + 1; _feet[_next] = _feet[0]; if (_feet[0].w > 0) _feet[_next].w = 1; _last = at; } _feet[0] = new Vector4(at.x, at.y, at.z, Mathf.MoveTowards(_feet[0].w, 1, Time.deltaTime * 5)); }
            Shader.SetGlobalVectorArray(FeetId, _feet); /* one circle around all of them: whatever stands outside need not ask each */ Vector2 min = Vector2.one * float.MaxValue, max = -min; foreach (Vector4 f in _feet) if (f.w > 0) { var q = new Vector2(f.x, f.z); min = Vector2.Min(min, q); max = Vector2.Max(max, q); } Shader.SetGlobalVector(NearId, max.x < min.x ? Vector4.zero : new Vector4((min.x + max.x) / 2, (min.y + max.y) / 2, (max - min).magnitude / 2 + 37, 0));
        }
    }
}
