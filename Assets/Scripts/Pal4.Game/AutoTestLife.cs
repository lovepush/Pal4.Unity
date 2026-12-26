// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Finds ways for birds, butterflies and fish in the maps of the game, and the unattended test of them.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// Everything about a place that a way has to fit to. Made on the main thread, used on others.
        sealed class Ground4Life
        {
            public Collision Solid; public readonly List<Vector3> Stands = new List<Vector3>(), Flowers = new List<Vector3>(), Grass = new List<Vector3>(); public readonly List<(Vector3 a, Vector3 b, Vector3 c)> Water = new List<(Vector3, Vector3, Vector3)>(); readonly HashSet<(int, int, int)> _leaves = new HashSet<(int, int, int)>(); public readonly StringBuilder Told = new StringBuilder(); Dictionary<(int, int), List<Vector3>> _near;
            static (int, int, int) Cell(Vector3 p) => (Mathf.FloorToInt(p.x / 40), Mathf.FloorToInt(p.y / 40), Mathf.FloorToInt(p.z / 40)); public void Leaf(Vector3 p) => _leaves.Add(Cell(p));
            public bool Leafy(Vector3 p) { var (x, y, z) = Cell(p); for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) for (int k = -1; k < 2; k++) if (_leaves.Contains((x + i, y + j, z + k))) return true; return false; }
            public void Sort() { _near = Stands.GroupBy(p => (Mathf.FloorToInt(p.x / 200), Mathf.FloorToInt(p.z / 200))).ToDictionary(g => g.Key, g => g.ToList()); }
            /// Some of the places near by where somebody can stand.
            public List<Vector3> Around(Vector3 p, float far, int most) { var l = new List<Vector3>(); int r = Mathf.CeilToInt(far / 200), x = Mathf.FloorToInt(p.x / 200), z = Mathf.FloorToInt(p.z / 200); for (int i = -r; i <= r; i++) for (int j = -r; j <= r; j++) if (_near.TryGetValue((x + i, z + j), out var c)) foreach (Vector3 q in c) if ((q - p).sqrMagnitude < far * far) l.Add(q); if (l.Count <= most) return l; var few = new List<Vector3>(most); for (int i = 0; i < most; i++) few.Add(l[(int)((long)i * l.Count / most)]); return few; }
        }
        IEnumerator Study(SceneView s, Ground4Life g)
        {
            g.Solid = s.Solid; var todo = new Queue<Vector3>(); var seen = new HashSet<(int, int, int)>(); (int, int, int) K(Vector3 p) => (Mathf.RoundToInt(p.x / 40), Mathf.RoundToInt(p.y / 60), Mathf.RoundToInt(p.z / 40)); void Seed(Vector3 p) { if (s.Floor.Floor(p, 40, 200, out float y)) { p.y = y; if (seen.Add(K(p))) todo.Enqueue(p); } }
            Seed(_g.Player.transform.position); foreach (SceneNpcView v in s.Npcs) Seed(v.Position); foreach (SceneObjectView v in s.Objects) Seed(v.Position); while (todo.Count > 0 && g.Stands.Count < 40000) { Vector3 p = todo.Dequeue(); g.Stands.Add(p); for (int i = 0; i < 4; i++) { Vector3 q = p + new Vector3(i == 0 ? 40 : i == 1 ? -40 : 0, 0, i == 2 ? 40 : i == 3 ? -40 : 0); if (!s.Floor.Floor(q, 32, 60, out float y)) continue; q.y = y; if (seen.Contains(K(q)) || s.Wall.Blocks(p + Vector3.up * 25, q + Vector3.up * 25)) continue; seen.Add(K(q)); todo.Enqueue(q); } if (g.Stands.Count % 2000 == 0) yield return null; } g.Sort();
            foreach (WaterFace w in s.Waters) { if (!w.Flat) continue; Mesh m = w.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; int[] t = m.triangles; Matrix4x4 to = w.transform.localToWorldMatrix; for (int i = 0; i + 2 < t.Length; i += 3) g.Water.Add((to.MultiplyPoint3x4(v[t[i]]), to.MultiplyPoint3x4(v[t[i + 1]]), to.MultiplyPoint3x4(v[t[i + 2]]))); }
            foreach (string layer in new[] { "clip", "clipNA", "trans" }) { Transform l = s.transform.Find(layer); if (l == null) continue; foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>(true)) { if (r.GetComponent<WaterFace>() != null) continue; foreach (Vector3 p in r.GetComponent<MeshFilter>().sharedMesh.vertices) g.Leaf(p); } }
            yield return null; var dice = new System.Random(5); foreach (PlantFace f in s.GetComponentsInChildren<PlantFace>(true))
            {
                Texture2D pic = Small(f.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_MainTex")); if (pic == null) continue; Color32[] px = pic.GetPixels32(); int W = pic.width, H = pic.height; Destroy(pic); Mesh m = f.GetComponent<MeshFilter>().sharedMesh; Vector3[] v = m.vertices; Vector2[] uv = m.uv; int[] t = m.triangles; var k = new List<Vector4>(); m.GetUVs(2, k); if (k.Count < v.Length) continue; var hits = new Dictionary<(int, int, int), (Vector3 sum, int n)>(); int all = 0;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; if (k[a].x + k[b].x + k[c].x <= 0) continue; if (k[a].z > 8 && dice.Next(3) == 0) g.Grass.Add(v[a]); int n = Mathf.Clamp((int)(Vector3.Cross(v[b] - v[a], v[c] - v[a]).magnitude / 24), 2, 60);
                    for (int j = 0; j < n; j++) { float x = (float)dice.NextDouble(), y = (float)dice.NextDouble(); if (x + y > 1) { x = 1 - x; y = 1 - y; } Vector2 q = uv[a] + (uv[b] - uv[a]) * x + (uv[c] - uv[a]) * y; Color32 p = px[Mathf.Clamp((int)(Mathf.Repeat(q.y, 1) * H), 0, H - 1) * W + Mathf.Clamp((int)(Mathf.Repeat(q.x, 1) * W), 0, W - 1)]; if (!Petal(p)) continue; all++; Vector3 at = v[a] + (v[b] - v[a]) * x + (v[c] - v[a]) * y; var o = (Mathf.FloorToInt(at.x / 12), Mathf.FloorToInt(at.y / 12), Mathf.FloorToInt(at.z / 12)); hits.TryGetValue(o, out var h); hits[o] = (h.sum + at, h.n + 1); }
                }
                int heads = 0; foreach (var h in hits.Values) if (h.n >= 3) { Vector3 p = h.sum / h.n; if (s.Floor.Floor(p, 5, 130, out _)) { g.Flowers.Add(p); heads++; } } if (heads > 0) g.Told.Append($" {f.name}:{heads}/{all}"); yield return null;
            }
        }
        static Texture2D Small(Texture t) { if (t == null) return null; int w = Mathf.Min(256, t.width), h = Mathf.Min(256, t.height); RenderTexture r = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear), was = RenderTexture.active; Graphics.Blit(t, r); RenderTexture.active = r; var c = new Texture2D(w, h, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(r); return c; }
        /// The colours of flowers, as far as leaves, straw and bark do not have them.
        static bool Petal(Color32 c) { if (c.a < 128) return false; Color.RGBToHSV(c, out float h, out float s, out float v); h *= 360; return s > 0.4f && v > 0.5f && (h < 14 || h > 280) || s > 0.65f && v > 0.72f && h >= 14 && h < 60 || s > 0.32f && v > 0.5f && h > 205 && h <= 280 || s < 0.14f && v > 0.84f; }

        /// -lifeplan C:\...\wish.txt: every line is a place and what shall live there, such as "Q02/Q02 koi*3 white*1 swallow*3". Writes one file for a pack for every place. A way is only taken where it is free and can be seen by somebody who walks there.
        IEnumerator LifePlan()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; int turn = int.Parse(Arg("-seed") ?? "1");
            foreach (string line in System.IO.File.ReadAllLines(Arg("-lifeplan")))
            {
                string[] w = line.Split('#')[0].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length < 2) continue; string[] p = w[0].Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(w[0] + " did not load"); continue; }
                float from = Time.realtimeSinceStartup; var g = new Ground4Life(); yield return Study(s, g); Note($"{w[0]}: {g.Stands.Count} places to stand, water in {g.Water.Count} pieces, {g.Flowers.Count} flowers,{g.Told}, {g.Grass.Count} blades"); var want = new List<AnimalGroup>(); /* white*2~ looks for grass at once */ var low = new HashSet<AnimalGroup>(); foreach (string x in w.Skip(1)) { string[] q = x.TrimEnd('~').Split('*'); want.Add(new AnimalGroup { Kind = (AnimalKind)Enum.Parse(typeof(AnimalKind), q[0], true), Count = q.Length > 1 ? int.Parse(q[1]) : 1 }); if (x.EndsWith("~")) low.Add(want[want.Count - 1]); }
                var done = new List<(AnimalGroup g, string told)>(); Task job = Task.Run(() => { var dice = new System.Random(turn * 977 + w[0].GetHashCode() % 1000); FishWays(g, want.Where(x => x.Fish).ToList(), dice, done); FlowerWays(g, want.Where(x => x.Butterfly).ToList(), low, dice, done); BirdWays(g, want.Where(x => x.Bird).ToList(), dice, done); }); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Debug.LogException(job.Exception.InnerException); continue; }
                foreach (var (a, told) in done) Note($"  {a.Kind}*{a.Count} {told}"); foreach (AnimalGroup a in want) if (a.Path == null) Note($"  {a.Kind}*{a.Count} NO PLACE"); string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture); var text = new StringBuilder("{\n  \"animals\": [\n"); var l = want.Where(a => a.Path != null).ToList(); for (int i = 0; i < l.Count; i++) text.Append($"    {{ \"kind\": \"{l[i].Kind.ToString().ToLowerInvariant()}\"{(l[i].Count > 1 ? $", \"count\": {l[i].Count}" : "")}, \"path\": [{string.Join(", ", l[i].Path.Select(q => $"[{N(q.X)}, {N(q.Y)}, {N(q.Z)}]"))}] }}{(i < l.Count - 1 ? "," : "")}\n"); text.Append("  ]\n}\n");
                if (l.Count > 0) { WildlifeFile.Parse(text.ToString()); System.IO.File.WriteAllText(System.IO.Path.Combine(_dir, $"{(p[0] == "" ? "" : p[1].StartsWith(p[0], StringComparison.OrdinalIgnoreCase) ? p[1] : p[0] + "-" + p[1]).ToLowerInvariant()}.json"), text.ToString()); } Note($"  {Time.realtimeSinceStartup - from:0.0} s");
            }
            Finish();
        }
        /// -life Q02/Q02,Q08/Q08 (or all, or a part of the names): what the pack has put there. Lets every herd live for a minute and looks whether it stays in the open air or in the water, takes its picture, and measures what it costs. -views 0 leaves the pictures out.
        IEnumerator LifeTest()
        {
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; Options.Info = 0; Visuals see = Visuals.Instance; Pack own = Packs.All.Find(p => p.Is("base-wildlife")); Expect(own != null && own.BuiltIn && own.Works, "the pack of the program works: " + own?.Problem); if (own == null) { Finish(); yield break; } void Turn(bool on) { Packs.Turn(Packs.All.Find(p => p.Is("base-wildlife")), on); see.Changed(false); }
            string[] all = own.Entries.Where(e => e.Target == PackFiles.Wildlife).SelectMany(e => e.Maps).ToArray(), ask = Arg("-life").Split(','); bool first = true; foreach (string place in all.Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a, StringComparison.OrdinalIgnoreCase))))
            {
                string[] p = place.Split('/'); _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); SceneView s = SceneView.Live; if (s == null) { Debug.LogError(place + " did not load"); continue; } _g.Ui.CloseTalk(); _g.Ui.ClearFade(); s.Monsters.Clear(); s.Events.Clear(); _g.Safe = 0; yield return Wait(5); SceneLife life = s.Life; Expect(life != null && life.Lives, $"{place}: {life?.Animals} animals in {life?.Herds.Count} groups"); if (life == null || !life.Lives) continue;
                // a minute of their life, seen from everywhere
                int herd = 0; foreach (Herd h in life.Herds)
                {
                    var was = new Vector3?[h.Bodies.Count]; int shown = 0, through = 0, low = 0, dry = 0; string where = ""; var g = new Glance { Clip = Matrix4x4.zero, Wide = 1, Air = 1, Sight = 3000, Usual = Color.white, Step = 0.1f }; g.Clip.m33 = 1;
                    for (int i = 0; i < 600; i++)
                    {
                        g.Time = i * 0.1f; g.Eye = h.Way.At(0) + Vector3.up * 700; h.Step(g); for (int b = 0; b < h.Bodies.Count; b++) { AnimalBody x = h.Bodies[b]; if (!x.Shown) { was[b] = null; continue; } shown++; Vector3 at = x.T.position; if (was[b] is Vector3 o && s.Solid.Blocks(o, at)) { through++; if (where.Length == 0) where = $" at {at}"; } if (h.Group.Fish) { if (s.Solid.Ray(at, Vector3.down, 400) < 1.5f || s.Solid.Ray(at, Vector3.up, 60) < 40) dry++; } else if (h.Group.Bird && s.Solid.Near(at, h.Group.Count > 1 ? 14 : 20, out _)) low++; was[b] = at; }
                    }
                    Expect(shown > 0 && through == 0 && dry == 0 && low == 0, $"  {h.Group.Kind}*{h.Group.Count}: seen {shown / 6 / h.Bodies.Count} of 100, through walls {through}{where}, against the ground {low + dry}"); foreach (AnimalBody x in h.Bodies) x.Hide(); (h as Flock)?.Await();
                }
                if (Arg("-views") != "0") foreach (Herd h in life.Herds.ToArray())
                {
                    float size = AnimalShapes.Of[(int)h.Group.Kind].size * h.Group.Size, back = h.Group.Bird ? Mathf.Max(230, size * 5) + size * h.Group.Count * 0.6f : h.Group.Fish ? 110 + size * 2 : 95; if (h is Flock f) f.Put(h.Way.Length * 0.3f); yield return Wait(2); Vector3 mid = Vector3.zero, ahead = Vector3.forward; bool got = false;
                    Vector3 Middle() { Vector3 m = Vector3.zero; foreach (AnimalBody b in h.Bodies) m += b.T.position; return m / h.Bodies.Count; }
                    /* before it is drawn a bird only has its way */ mid = h is Flock ? h.Way.At(h.Way.Length * 0.3f) : h.Bodies[0].T.position; if (h is Shoal o) mid = o.Middle; if (h is Visits) { _g.Rig.Fix(h.Way.At(0) + Vector3.up * 200, h.Way.At(0)); yield return Wait(3); mid = h.Bodies[0].T.position; } float best = 0; Vector3 eye = mid + Vector3.up * back; for (int k = 0; k < 24; k++) { float a = k * 15 * Mathf.Deg2Rad, tip = (h.Group.Fish ? 42 : h.Group.Bird ? 12 : 22) * Mathf.Deg2Rad; Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Cos(tip), Mathf.Sin(tip), Mathf.Sin(a) * Mathf.Cos(tip)); float clear = Mathf.Min(back, s.Solid.Ray(mid + Vector3.up * 2, d, back + 20) - 12); if (clear > best) { best = clear; eye = mid + d * clear; got = true; } }
                    _g.Rig.Fix(eye, mid); if (h is Flock again) again.Put(h.Way.Length * 0.3f); yield return Wait(3); for (int i = 0; i < 10 && h.Bodies.All(b => !b.Shown); i++) yield return null; bool seen = h.Bodies.Any(b => b.Shown); if (seen && !(h is Visits)) { Vector3 to = Middle(); _g.Rig.Fix(eye + (to - mid) * 0.5f, to); yield return null; } Expect(got && seen, $"  picture of {h.Group.Kind}, from {best:0}"); yield return Shot($"{p[0]}{p[1]}_{++herd}_{h.Group.Kind}");
                }
                // as somebody sees it who walks there
                _g.Rig.Follow(); yield return new WaitForSecondsRealtime(0.3f); if (!first) continue; first = false;
                // what it costs, in turns, because other programs use the same card; and the switches
                Herd near = life.Herds[0]; Vector3 c = near.Way.At(0); _g.Rig.Fix(c + new Vector3(180, 160, 180), c); Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; _still = true; var cost = new float[2]; for (int turn = 0; turn < 6; turn++) { int k = turn % 2; Turn(k == 1); yield return new WaitForSecondsRealtime(0.3f); int frames = Time.frameCount; float from = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(0.8f); cost[k] += (Time.realtimeSinceStartup - from) * 1000 / 3 / Mathf.Max(1, Time.frameCount - frames); } _still = false; Visuals.Pace(); Note($"pace {place}: without {cost[0]:0.00} ms, with animals {cost[1]:0.00} ms"); { var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 300; i++) life.Turn(); Note($"  moving them takes {clock.Elapsed.TotalMilliseconds / 300:0.000} ms"); }
                Turn(false); Expect(!life.Lives && s.transform.Find("life") == null || !life.Lives, "switched off, nothing lives there"); Turn(true); Expect(life.Lives, "and there they are again"); Options.Enhanced = false; see.Changed(false); Expect(!life.Lives, "the original look has none"); Options.Enhanced = true; see.Changed(false); Expect(life.Lives, "the enhanced one has"); _g.Hud.Weather(0); yield return new WaitForSecondsRealtime(1.2f); Expect(life.Herds.Where(h => !h.Group.Fish).All(h => h.Bodies.All(b => !b.Shown)), "nothing flies in the rain"); _g.Hud.Weather(-1); _g.Rig.Follow();
            }
            Finish();
        }
        static float SizeOf(AnimalKind k) => AnimalShapes.Of[(int)k].size;
        static float R(System.Random d, float a, float b) => a + (b - a) * (float)d.NextDouble();

        /// Round ways in open water, deep enough and away from the shore.
        static void FishWays(Ground4Life g, List<AnimalGroup> want, System.Random dice, List<(AnimalGroup, string)> done)
        {
            if (want.Count == 0 || g.Water.Count == 0) return; const float C = 12; var cells = new Dictionary<(int, int), float>(); var close = new HashSet<(int, int)>(); foreach (Vector3 p in g.Stands) for (int i = -6; i <= 6; i++) for (int j = -6; j <= 6; j++) close.Add((Mathf.FloorToInt(p.x / 100) + i, Mathf.FloorToInt(p.z / 100) + j));
            foreach (var (a, b, c) in g.Water)
            {
                if (Mathf.Abs(a.y - b.y) + Mathf.Abs(a.y - c.y) > 2) continue; int x0 = Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / C), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / C), z0 = Mathf.CeilToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / C), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / C); float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-4f) continue;
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { float X = x * C, Z = z * C; if (!close.Contains((Mathf.FloorToInt(X / 100), Mathf.FloorToInt(Z / 100)))) continue; float u = ((b.z - c.z) * (X - c.x) + (c.x - b.x) * (Z - c.z)) / d, v = ((c.z - a.z) * (X - c.x) + (a.x - c.x) * (Z - c.z)) / d; if (u < 0 || v < 0 || u + v > 1) continue; if (!cells.TryGetValue((x, z), out float y) || a.y > y) cells[(x, z)] = a.y; }
            }
            var keys = cells.Keys.ToArray(); var good = new bool[keys.Length]; Parallel.For(0, keys.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => { var (x, z) = keys[i]; var q = new Vector3(x * C, cells[keys[i]], z * C); good[i] = g.Solid.Ray(q - Vector3.up * 0.8f, Vector3.down, 400) >= 9 && g.Solid.Ray(q + Vector3.up * 0.8f, Vector3.up, 40) >= 40; });
            /* how far it is to the shore, in steps */ var far = new Dictionary<(int, int), int>(); var wave = new Queue<(int, int)>(); var open = new HashSet<(int, int)>(); for (int i = 0; i < keys.Length; i++) if (good[i]) open.Add(keys[i]); (int, int)[] side = { (1, 0), (-1, 0), (0, 1), (0, -1) }; foreach (var k in open) foreach (var (i, j) in side) if (!open.Contains((k.Item1 + i, k.Item2 + j)) || Mathf.Abs(cells[(k.Item1 + i, k.Item2 + j)] - cells[k]) > 1) { far[k] = 1; wave.Enqueue(k); break; }
            while (wave.Count > 0) { var k = wave.Dequeue(); int f = far[k]; if (f > 40) continue; foreach (var (i, j) in side) { var n = (k.Item1 + i, k.Item2 + j); if (open.Contains(n) && !far.ContainsKey(n)) { far[n] = f + 1; wave.Enqueue(n); } } } float Shore(float x, float z) { var k = (Mathf.RoundToInt(x / C), Mathf.RoundToInt(z / C)); return !open.Contains(k) ? 0 : far.TryGetValue(k, out int f) ? f * C * 0.8f : 40 * C; }
            var spots = open.Where(k => (k.Item1 & 3) == 0 && (k.Item2 & 3) == 0 && Shore(k.Item1 * C, k.Item2 * C) >= 20).Select(k => new Vector3(k.Item1 * C, cells[k], k.Item2 * C)).ToArray(); var seen = new float[spots.Length]; Parallel.For(0, spots.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => { foreach (Vector3 q in g.Around(spots[i], 620, 40)) { float d = Vector3.Distance(q, spots[i]); if (q.y > spots[i].y - 20 && !g.Solid.Blocks(q + Vector3.up * 110, spots[i] + Vector3.up * 3)) seen[i] += 1 / (1 + d / 220); } });
            var taken = new List<Vector3>(); foreach (AnimalGroup a in want)
            {
                float size = SizeOf(a.Kind), wide = Mathf.Min(14, size * (0.25f + 0.16f * a.Count)) + size * 0.4f + 4, reach = Mathf.Clamp(size * 7, 60, 190); var order = Enumerable.Range(0, spots.Length).Where(i => seen[i] > 0.5f && Shore(spots[i].x, spots[i].z) > wide + 8).Select(i => { float s = seen[i] * Mathf.Min(1, Shore(spots[i].x, spots[i].z) / (reach * 0.6f)); foreach (Vector3 t in taken) s *= Mathf.Clamp01((t - spots[i]).sqrMagnitude / (420 * 420)); return (i, s: s * R(dice, 0.8f, 1)); }).Where(x => x.s > 0).OrderByDescending(x => x.s).Take(60).ToList();
                foreach (var (i, score) in order)
                {
                    Vector3 mid = spots[i]; const int N = 9; var r = new float[N]; float lean = R(dice, 0, 7); for (int k = 0; k < N; k++) { float t = (k + lean) * 2 * Mathf.PI / N, d = 0; while (d < reach && Shore(mid.x + Mathf.Cos(t) * (d + 6), mid.z + Mathf.Sin(t) * (d + 6)) > wide) d += 6; r[k] = d * R(dice, 0.72f, 0.95f); }
                    for (int again = 0; again < 14; again++)
                    {
                        var l = new Vector3[N]; for (int k = 0; k < N; k++) { float t = (k + lean) * 2 * Mathf.PI / N, d = Mathf.Min(r[k], (r[(k + N - 1) % N] + r[(k + 1) % N]) * 0.5f * 1.5f); l[k] = new Vector3(mid.x + Mathf.Cos(t) * d, mid.y, mid.z + Mathf.Sin(t) * d); } if (r.Min() < 10) { break; } var way = new Loop(l); if (way.Length < size * (a.Count + 4) * 1.1f) break; bool free = true; for (float d = 0; d < way.Length && free; d += 6) { Vector3 q = way.At(d); free = Shore(q.x, q.z) > wide - 6; } if (free) free = Wet(g, way, wide, Mathf.Clamp(size * 0.2f, 2, 5.5f) + size * 0.13f + 2);
                        if (free) { a.Path = l.Select(Space.Back).ToArray(); break; } for (int k = 0; k < N; k++) r[k] *= 0.9f;
                    }
                    if (a.Path == null) continue; taken.Add(mid); lock (done) done.Add((a, $"at {Space.Back(mid).X:0} {mid.y:0} {mid.z:0}, seen {score:0.0}, shore {Shore(mid.x, mid.z):0}, way {new Loop(a.Path.Select(Space.V).ToArray()).Length:0}")); break;
                }
            }
        }
        /// The whole lane of a shoal, from side to side: water enough below, nothing above, no wall within.
        static bool Wet(Ground4Life g, Loop way, float wide, float deep)
        {
            Vector3 Out(float d, float side) { Vector3 at = way.At(d), to = way.At(d + 6) - way.At(d - 6); to.y = 0; return at + Vector3.Cross(Vector3.up, to).normalized * side; } int across = Mathf.CeilToInt(wide / 4); for (float d = 0; d < way.Length; d += 5) for (int i = -across; i <= across; i++) { float side = wide * i / across; Vector3 q = Out(d, side), n = Out(d + 5, side), low = Vector3.down * deep; if (g.Solid.Ray(q + Vector3.down * 0.8f, Vector3.down, 400) < deep + 3 || g.Solid.Ray(q + Vector3.up * 0.8f, Vector3.up, 60) < 45 || g.Solid.Blocks(q + low, n + low)) return false; } return true;
        }
        /// From flower to flower, where people pass by.
        static void FlowerWays(Ground4Life g, List<AnimalGroup> want, HashSet<AnimalGroup> low, System.Random dice, List<(AnimalGroup, string)> done)
        {
            /* where flowers are too few or stand too close to a wall, grass is good enough */ if (g.Flowers.Count >= 8) Fluttering(g, want.Where(a => !low.Contains(a)).ToList(), dice, done, false); Fluttering(g, want.Where(a => a.Path == null).ToList(), dice, done, true);
        }
        static void Fluttering(Ground4Life g, List<AnimalGroup> want, System.Random dice, List<(AnimalGroup, string)> done, bool grass)
        {
            if (want.Count == 0) return; List<Vector3> all = (grass ? g.Grass.Concat(g.Flowers) : g.Flowers).Where(p => !g.Solid.Blocks(p + Vector3.up * 3, p + Vector3.up * 26)).ToList(); if (all.Count < 5) return; var cell = all.GroupBy(p => (Mathf.FloorToInt(p.x / 120), Mathf.FloorToInt(p.z / 120))).ToDictionary(c => c.Key, c => c.ToList()); List<Vector3> By(Vector3 p) { var l = new List<Vector3>(); int x = Mathf.FloorToInt(p.x / 120), z = Mathf.FloorToInt(p.z / 120); for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) if (cell.TryGetValue((x + i, z + j), out var c)) l.AddRange(c); return l; }
            float Seen(Vector3 p) { float s = 0; foreach (Vector3 q in g.Around(p, 420, 24)) if (!g.Solid.Blocks(q + Vector3.up * 90, p + Vector3.up * 5)) s += 1 / (1 + Vector3.Distance(p, q) / 150); return s; } /* every flight is a little higher, lower or more to one side than the last */ bool Free(Vector3 a, Vector3 b) { float far = Vector3.Distance(a, b), up = Mathf.Clamp(far * 0.16f, 4, 22), off = Mathf.Min(far * 0.07f, 7) + 5; Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized; for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) { Vector3 was = a + side * (i * 3) + Vector3.up * 2; for (int k = 1; k <= 6; k++) { float f = k / 6f, lift = Mathf.Sin(Mathf.PI * f); Vector3 q = Vector3.Lerp(a, b, f) + side * (i * (3 + (off - 3) * lift)) + Vector3.up * (2 + lift * (up * (1 + 0.27f * j) + 1.7f * j)); if (g.Solid.Blocks(was, q)) return false; was = q; } } return true; }
            var taken = new List<Vector3>(); foreach (AnimalGroup a in want)
            {
                Vector3[] best = null; float top = 0; var gate = new object(); int seed = dice.Next(); Parallel.For(0, 700, new ParallelOptions { MaxDegreeOfParallelism = 6 }, round =>
                {
                    var d = new System.Random(seed + round * 31); Vector3 first = all[d.Next(all.Count)]; var l = new List<Vector3> { first }; int n = d.Next(5, 8); List<Vector3> by = By(first); for (int i = 0; i < 60 && l.Count < n; i++) { Vector3 q = by[d.Next(by.Count)], o = l[l.Count - 1]; float f = Vector3.Distance(q, o); if (f < 26 || f > 105 || Mathf.Abs(q.y - o.y) > f * 0.6f || l.Any(x => (x - q).sqrMagnitude < 24 * 24) || !Free(o, q)) continue; l.Add(q); } if (l.Count < 4) return; float end = Vector3.Distance(l[0], l[l.Count - 1]); if (end < 26 || end > 130 || !Free(l[l.Count - 1], l[0])) return;
                    float s = Seen(l[0]) + Seen(l[l.Count / 2]); s *= Mathf.Min(1, by.Count / 25f) * 0.5f + 0.5f; Vector3 mid = l.Aggregate(Vector3.zero, (x, y) => x + y) / l.Count; foreach (Vector3 t in taken) s *= Mathf.Clamp01((t - mid).sqrMagnitude / (380 * 380)); lock (gate) if (s > top) { top = s; best = l.ToArray(); }
                });
                if (best == null || top < 0.6f) continue; a.Path = best.Select(p => Space.Back(p + Vector3.up)).ToArray(); Vector3 c = best.Aggregate(Vector3.zero, (x, y) => x + y) / best.Length; taken.Add(c); lock (done) done.Add((a, $"at {Space.Back(c).X:0} {c.y:0} {c.z:0}, seen {top:0.0}, {best.Length} {(grass ? "blades of grass" : "flowers")}"));
            }
        }
        /// How far round, and how high above the ground, each kind of bird flies.
        static (float near, float far, float low, float high) Air(AnimalKind k) { switch (k) { case AnimalKind.Sparrow: return (170, 300, 85, 150); case AnimalKind.Swallow: return (260, 480, 80, 160); case AnimalKind.Magpie: return (240, 420, 100, 180); case AnimalKind.Dove: return (320, 560, 130, 240); case AnimalKind.Gull: return (450, 850, 120, 280); case AnimalKind.Egret: return (450, 800, 110, 240); case AnimalKind.Crane: return (600, 1100, 150, 360); default: return (420, 760, 220, 420); } }
        /// Round ways in the open air, low enough to be seen by a camera that looks down a little.
        static void BirdWays(Ground4Life g, List<AnimalGroup> want, System.Random dice, List<(AnimalGroup, string)> done)
        {
            var taken = new List<Vector3>(); foreach (AnimalGroup a in want)
            {
                float size = SizeOf(a.Kind), keep = 26 + size * (0.6f + 0.35f * (a.Count - 1)); var (near, far, low, high) = Air(a.Kind); Vector3[] best = null; float top = 0; var gate = new object(); int seed = dice.Next(); Parallel.For(0, 900, new ParallelOptions { MaxDegreeOfParallelism = 6 }, round =>
                {
                    var d = new System.Random(seed + round * 17); Vector3 at = g.Stands[d.Next(g.Stands.Count)]; float small = round > 600 ? 0.6f : 1, r = R(d, near, far) * small, h = R(d, low, high), lean = R(d, 0, 7), flat = R(d, 0.6f, 1), turn = R(d, 0, 7); Vector3 mid = at + new Vector3(R(d, -1, 1) * r, h, R(d, -1, 1) * r); const int N = 8; var l = new Vector3[N]; for (int k = 0; k < N; k++) { float t = (k + lean) * 2 * Mathf.PI / N, q = r * R(d, 0.82f, 1.12f), x = Mathf.Cos(t) * q, z = Mathf.Sin(t) * q * flat; l[k] = mid + new Vector3(x * Mathf.Cos(turn) - z * Mathf.Sin(turn), h * R(d, -0.16f, 0.16f), x * Mathf.Sin(turn) + z * Mathf.Cos(turn)); }
                    var way = new Loop(l); int n = Mathf.CeilToInt(way.Length / 45); Vector3 was = way.At(0); for (int i = 1; i <= n; i++) { Vector3 q = way.At(way.Length * i / n); if (g.Solid.Blocks(was, q)) return; was = q; } for (int i = 0; i < n; i++) { Vector3 q = way.At(way.Length * i / n); if (g.Leafy(q) || g.Solid.Near(q, keep, out _)) return; } /* not below the ground of a mountain, where everything is free as well */ if (g.Solid.Blocks(at + Vector3.up * 60, l[0]) && g.Solid.Blocks(at + Vector3.up * 60, l[N / 2])) return;
                    float s = 0; var eyes = g.Around(mid, 1700, 26); foreach (Vector3 e in eyes) { Vector3 eye = e + Vector3.up * R(d, 90, 190); for (int i = 0; i < 12; i++) { Vector3 q = way.At(way.Length * i / 12) - eye; float f = q.magnitude, up = Mathf.Asin(q.y / f) * Mathf.Rad2Deg; if (f < 260 || up > 2 || up < -32) continue; if (!g.Solid.Blocks(eye, eye + q)) s += Mathf.Min(1, size / f / 0.02f); } } s /= Mathf.Max(12, eyes.Count) * 0.12f; /* rather above the land and the lakes than beyond the edge of the world */ { int over = 0; for (int i = 0; i < n; i++) if (g.Solid.Ray(way.At(way.Length * i / n), Vector3.down, 1500) < 1500) over++; float f = over / (float)n; s *= 0.2f + 0.8f * f * f; } foreach (Vector3 t in taken) s *= Mathf.Clamp01((t - mid).sqrMagnitude / (700 * 700)) * 0.8f + 0.2f; lock (gate) if (s > top) { top = s; best = l; }
                });
                if (best == null || top < 0.25f) { if (best != null) lock (done) done.Add((a, $"hardly seen, {top:0.00}")); continue; } a.Path = best.Select(Space.Back).ToArray(); Vector3 c = best.Aggregate(Vector3.zero, (x, y) => x + y) / best.Length; taken.Add(c); lock (done) done.Add((a, $"at {Space.Back(c).X:0} {c.y:0} {c.z:0}, seen {top:0.0}, way {new Loop(best).Length:0}"));
            }
        }
    }
}
