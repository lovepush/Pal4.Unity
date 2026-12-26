// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Many small things that are drawn at once: grass, flowers, ferns, leaves, stones. They are sorted by cells, and only the cells in the picture are handed over.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pal4.Game
{
    sealed class Crowd : IDisposable
    {
        /// One thing, as the shader reads it. Ground: the colour below it and its rank; light: half the painted light and a tone of its own; up: how the ground leans.
        [StructLayout(LayoutKind.Sequential)] public struct Thing { public Vector3 At; public float Size, Yaw; public uint Ground, Light, Up; public const int Bytes = 32; }
        const float Cell = 320; static readonly int ThingsId = Shader.PropertyToID("_Plants"), EyeId = Shader.PropertyToID("_PlantEye"), RuleId = Shader.PropertyToID("_PlantRule");
        sealed class Kind { public Mesh Mesh; public Thing[] All; /* from where on the things of each cell lie */ public int[] Starts; public GraphicsBuffer Buffer; public MaterialPropertyBlock Block; public int Shown; public Thing[] Seen; }
        /// What Sort makes ready on another thread.
        public sealed class Order { internal Kind_[] Kinds; internal Bounds[] Cells; public int Count; } internal sealed class Kind_ { public Thing[] All; public int[] Starts; }
        readonly Kind[] _kinds; readonly Bounds[] _cells; Bounds _all; readonly Material _paint; readonly float _sight; readonly Vector4 _rule; Vector3 _eye; Quaternion _turn; float _lens; bool _fresh = true; readonly Plane[] _sides = new Plane[6]; public int Drawn { get; private set; }

        public static uint Pack(float r, float g, float b, float a) { uint C(float v) => (uint)(Mathf.Clamp01(v) * 255 + 0.5f); return C(r) | C(g) << 8 | C(b) << 16 | C(a) << 24; }
        public static uint Lean(Vector3 up) => (uint)Mathf.RoundToInt((up.x * 0.5f + 0.5f) * 65535) | (uint)Mathf.RoundToInt((up.z * 0.5f + 0.5f) * 65535) << 16;
        /// Sorts them by cells. Null when there are none.
        public static Order Sort(List<Thing>[] found, float reach = 60)
        {
            var id = new Dictionary<(int, int), int>(); var bounds = new List<Bounds>(); var kinds = new Kind_[found.Length]; (int, int) K(Vector3 p) => (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)); int total = 0;
            foreach (List<Thing> l in found) if (l != null) foreach (Thing p in l) { if (!id.TryGetValue(K(p.At), out int c)) { id[K(p.At)] = bounds.Count; bounds.Add(new Bounds(p.At, Vector3.one * reach)); } else { Bounds b = bounds[c]; b.Encapsulate(new Bounds(p.At, Vector3.one * reach)); bounds[c] = b; } total++; } if (total == 0) return null;
            for (int k = 0; k < found.Length; k++)
            {
                List<Thing> l = found[k]; if (l == null || l.Count == 0) continue; var kind = kinds[k] = new Kind_ { All = new Thing[l.Count], Starts = new int[bounds.Count + 1] };
                /* in each cell those that are seen from the farthest away come first */ var ranks = new int[257]; foreach (Thing p in l) ranks[(p.Ground >> 24) + 1]++; for (int c = 0; c < 256; c++) ranks[c + 1] += ranks[c]; var row = new Thing[l.Count]; foreach (Thing p in l) row[ranks[p.Ground >> 24]++] = p;
                foreach (Thing p in row) kind.Starts[id[K(p.At)] + 1]++; for (int c = 0; c < bounds.Count; c++) kind.Starts[c + 1] += kind.Starts[c]; var next = (int[])kind.Starts.Clone(); foreach (Thing p in row) kind.All[next[id[K(p.At)]]++] = p;
            }
            return new Order { Kinds = kinds, Cells = bounds.ToArray(), Count = total };
        }
        /// Gives them to the graphics card. Sight: how far any of them are seen; least: the share of it for the first to go, 0 for the rule of grass; stone: the relief of stones.
        public Crowd(Order o, Mesh[] shapes, Material paint, float sight, float least = 0, bool near = true)
        {
            _paint = paint; _sight = sight; _rule = new Vector4(least, near ? 1 : 0, 0, 0); _cells = o.Cells; _kinds = new Kind[o.Kinds.Length]; for (int k = 0; k < _kinds.Length; k++) { Kind_ s = o.Kinds[k]; if (s == null) continue; var kind = _kinds[k] = new Kind { Mesh = shapes[k], All = s.All, Starts = s.Starts, Seen = new Thing[s.All.Length], Block = new MaterialPropertyBlock(), Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, s.All.Length, Thing.Bytes) }; kind.Block.SetBuffer(ThingsId, kind.Buffer); }
            _all = _cells[0]; foreach (Bounds b in _cells) _all.Encapsulate(b); for (int i = 0; i < 256; i++) { float rank = i / 255f; _ends[i] = sight * (least > 0 ? Mathf.Lerp(1, least, rank) : rank < 0.3f ? 1 - 0.8f * rank : Mathf.Lerp(0.72f, 0.36f, (rank - 0.3f) / 0.7f)); }
        }
        /// How far a thing of each rank is seen, as the shader has it; and how many of a cell are seen from so far away.
        readonly float[] _ends = new float[256]; static int Seen(Thing[] all, int from, int to, int rank) { int a = from, b = to; while (a < b) { int m = (a + b) / 2; if (all[m].Ground >> 24 <= rank) a = m + 1; else b = m; } return a - from; }
        public void Dispose() { foreach (Kind k in _kinds) k?.Buffer?.Dispose(); }
        public int Of(int kind) => _kinds[kind]?.All.Length ?? 0;
        public IEnumerable<(int kind, Vector3 at)> Every() { for (int k = 0; k < _kinds.Length; k++) if (_kinds[k] != null) foreach (Thing p in _kinds[k].All) yield return (k, p.At); }
        /// Places with much around them, far from each other.
        public List<Vector3> Rich(int most) { var l = new List<Vector3>(); var n = new int[_cells.Length]; foreach (Kind k in _kinds) if (k != null) for (int i = 0; i < n.Length; i++) n[i] += k.Starts[i + 1] - k.Starts[i]; var order = new int[n.Length]; for (int i = 0; i < order.Length; i++) order[i] = i; Array.Sort(order, (a, b) => n[b].CompareTo(n[a])); foreach (int i in order) { if (l.Count >= most) break; Vector3 at = _cells[i].center; if (l.TrueForAll(p => (p - at).magnitude > 900)) l.Add(at); } return l; }

        /// What lies a little outside of the picture is kept ready, so that not every turn needs new lists.
        public void Draw(Camera c)
        {
            Transform t = c.transform; Vector3 eye = t.position; var at = new Vector4(eye.x, eye.y, eye.z, _sight);
            if (_fresh || (eye - _eye).sqrMagnitude > 40 * 40 || Quaternion.Angle(t.rotation, _turn) > 4 || Mathf.Abs(c.fieldOfView - _lens) > 1)
            {
                _fresh = false; _eye = eye; _turn = t.rotation; _lens = c.fieldOfView; GeometryUtility.CalculateFrustumPlanes(c, _sides); for (int i = 0; i < 6; i++) _sides[i].distance += 45; /* turning opens a wedge that is wider far away */ foreach (Kind k in _kinds) if (k != null) k.Shown = 0; Drawn = 0;
                for (int i = 0; i < _cells.Length; i++)
                {
                    float far = Mathf.Sqrt(_cells[i].SqrDistance(eye)); if (far > _sight) continue; Bounds b = _cells[i]; b.Expand(far * 0.16f); if (!GeometryUtility.TestPlanesAABB(_sides, b)) continue; int rank = 255; /* until the next look the eye may come 40 nearer */ while (rank >= 0 && _ends[rank] < far - 41) rank--; if (rank < 0) continue; foreach (Kind k in _kinds) { if (k == null) continue; int from = k.Starts[i], n = rank == 255 ? k.Starts[i + 1] - from : Seen(k.All, from, k.Starts[i + 1], rank); if (n == 0) continue; Array.Copy(k.All, from, k.Seen, k.Shown, n); k.Shown += n; }
                }
                foreach (Kind k in _kinds) if (k != null && k.Shown > 0) { k.Buffer.SetData(k.Seen, 0, 0, k.Shown); Drawn += k.Shown; }
            }
            foreach (Kind k in _kinds) if (k != null && k.Shown > 0) { k.Block.SetVector(EyeId, at); k.Block.SetVector(RuleId, _rule); Graphics.RenderMeshPrimitives(new RenderParams(_paint) { camera = c, matProps = k.Block, worldBounds = _all, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Object, lightProbeUsage = LightProbeUsage.Off }, k.Mesh, 0, k.Shown); }
        }
    }
}
