// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The surface of the waters of a bed (FluidBed.cs): every water is one whole sheet, also where other water lies above or below it, and no two sheets lie in each other.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Pal4.Game
{
    sealed partial class RiverBed
    {
        const int Tiles = 96;
        /* the uppermost water, carried on a few points beyond its banks; how many points it is to it */ float[] _fill, _near;
        /* see Still */ float[] _still; int _step;
        static readonly (int x, int z)[] Lines = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1) }, Ring = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) };
        /// The waters at a point, 0 is the uppermost one.
        float Height(int i, int layer) => layer == 0 ? _fill[i] : _under == null ? None : _under[layer - 1][i];
        /// Which of the waters at a point lies at this height; -1: none.
        int Layer(int i, float y, float apart)
        {
            int found = -1; if (_level[i] > None && Mathf.Abs(_level[i] - y) < apart) { found = 0; apart = Mathf.Abs(_level[i] - y); }
            for (int l = 0; _under != null && l < _under.Length; l++) if (_under[l][i] > None && Mathf.Abs(_under[l][i] - y) < apart) { found = l + 1; apart = Mathf.Abs(_under[l][i] - y); }
            return found;
        }
        /// p: points, k: how much inside of the banks (below 0 outside), how near to the edge it falls over, how little one knows of how it moves (1: nothing, 2: nothing, and it lies below other water); t: triangles. A point for every second one of the grid or fewer, in tiles.
        public List<(Vector3[] p, Vector3[] k, int[] t)> Surface()
        {
            Shore(); Still(); int wide = (Wide + _step * Tiles - 1) / (_step * Tiles), deep = (Long + _step * Tiles - 1) / (_step * Tiles);
            var made = new (Vector3[] p, Vector3[] k, int[] t)[wide * deep]; Parallel.For(0, made.Length, i => made[i] = new Sheet(this, i % wide * Tiles, i / wide * Tiles).Make());
            var all = new List<(Vector3[], Vector3[], int[])>(); foreach (var tile in made) if (tile.t.Length > 0) all.Add(tile); _fill = _near = _still = null; return all;
        }
        /// What little of a fall there is under the water it falls into, and the like, is no water of its own.
        void Scraps()
        {
            int n = Wide * Long; /* 1: looked at, 2: known to belong to more */ var done = new byte[n * 3]; var l = new List<int>(); for (int s = 0; s < n * 3; s++)
            {
                if (done[s] > 0 || _under[s / n][s % n] <= None) continue; l.Clear(); l.Add(s); done[s] = 1; bool more = false;
                for (int k = 0; k < l.Count && !more; k++) { int i = l[k] % n, x = i % Wide, z = i / Wide; float y = _under[l[k] / n][i]; foreach (var (dx, dz) in Ring) { int a = x + dx, b = z + dz; if (a < 0 || b < 0 || a >= Wide || b >= Long) continue; int j = b * Wide + a, m = Layer(j, y, 15 + Cell * 1.5f); int q = (m - 1) * n + j; if (m == 0 || m > 0 && done[q] == 2) { more = true; break; } if (m > 0 && done[q] == 0) { done[q] = 1; l.Add(q); } } if (l.Count >= 200) more = true; }
                foreach (int q in l) if (more) done[q] = 2; else _under[q / n][q % n] = None;
            }
        }
        void Shore()
        {
            int n = Wide * Long; _near = new float[n]; _fill = (float[])_level.Clone(); if (Plan.Home) { for (int i = 0; i < n; i++) _near[i] = _inside[i] > 0 ? 0 : 99; _step = 2; return; }
            for (int i = 0; i < n; i++) _near[i] = Bed[i].x > 0 ? 0 : 1e6f; Spread(_near);
            for (int turn = 0; turn < 5; turn++)
            {
                var add = new List<(int, float)>();
                for (int i = 0; i < n; i++)
                {
                    if (_fill[i] > None || _near[i] > 6) continue; int x = i % Wide, z = i / Wide, many = 0; float s = 0, most = None, least = -None;
                    foreach (var (dx, dz) in Round) { int a = x + dx, b = z + dz; if (a < 0 || b < 0 || a >= Wide || b >= Long || _fill[b * Wide + a] <= None) continue; float y = _fill[b * Wide + a]; s += y; most = Mathf.Max(most, y); least = Mathf.Min(least, y); many++; }
                    /* between two waters it is the one or the other, nothing halfway */ if (many > 0) add.Add((i, most - least > 20 ? most : s / many));
                }
                foreach (var (i, y) in add) _fill[i] = y;
            }
            int much = 0; for (int i = 0; i < n; i++) if (_near[i] <= 3) much++; _step = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(much / 130000f)), 2, 6);
        }
        /// Only the uppermost water is worked out. Below other water nobody knows how it moves: there it only drifts, and a few points before that what is known fades away.
        void Still()
        {
            _still = null; if (_under == null) return; float Far = Mathf.Max(10, 2 + _step * 6); int n = Wide * Long, many = 0; var far = new float[n]; for (int i = 0; i < n; i++) far[i] = Far;
            /* where it comes out from under the other water */ foreach (float[] under in _under) for (int i = 0; i < n; i++)
            {
                float y = under[i]; if (y <= None) continue; int x = i % Wide, z = i / Wide; bool border = false; foreach (var (dx, dz) in Round) { int a = x + dx, b = z + dz; if (a >= 0 && b >= 0 && a < Wide && b < Long && Layer(b * Wide + a, y, 15) < 1) { border = true; break; } } if (!border) continue;
                for (int b = Mathf.Max(0, z - 3); b <= Mathf.Min(Long - 1, z + 3); b++) for (int a = Mathf.Max(0, x - 3); a <= Mathf.Min(Wide - 1, x + 3); a++) if (_on[b * Wide + a] && Mathf.Abs(_level[b * Wide + a] - y) < 15) { far[b * Wide + a] = 0; many++; }
            }
            if (many == 0) return;
            for (int turn = 0; turn < 4; turn++) for (int q = 0; q < n; q++)
            {
                int s = (turn & 1) == 0 ? -1 : 1, i = s < 0 ? q : n - 1 - q, x = i % Wide, z = i / Wide; if (_fill[i] <= None) continue; float d = far[i];
                void Try(int dx, int dz, float add) { int a = x + dx, b = z + dz; if (a < 0 || b < 0 || a >= Wide || b >= Long) return; int j = b * Wide + a; if (far[j] + add < d && Mathf.Abs(_fill[j] - _fill[i]) < 15) d = far[j] + add; } Try(s, 0, 1); Try(0, s, 1); Try(s, s, 1.414f); Try(-s, s, 1.414f); far[i] = d;
            }
            for (int i = 0; i < n; i++) far[i] = 1 - Mathf.SmoothStep(0, 1, (far[i] - 2) / (Far - 2)); _still = far;
        }
        public static Mesh Tile((Vector3[] p, Vector3[] k, int[] t) of) { var m = new Mesh { name = "brook" }; m.SetVertices(of.p); m.SetUVs(0, of.k); m.SetTriangles(of.t, 0); m.RecalculateBounds(); Bounds b = m.bounds; b.Expand(new Vector3(0, 120, 0)); m.bounds = b; return m; }
        /// One tile of it.
        sealed class Sheet
        {
            readonly RiverBed _bed; readonly int _x, _z, _step; readonly float _apart; readonly List<Vector3> _p = new List<Vector3>(); readonly List<Vector3> _k = new List<Vector3>(); readonly List<int> _t = new List<int>(); readonly Dictionary<(int, int), int> _own = new Dictionary<(int, int), int>(), _rim = new Dictionary<(int, int), int>();
            /* the waters at the four corners of a square: height, corner, which one, which belong together */ readonly float[] _y = new float[16]; readonly int[] _c = new int[16], _l = new int[16], _part = new int[16], _at = new int[4]; int _many;
            public Sheet(RiverBed bed, int x, int z) { _bed = bed; _x = x; _z = z; _step = bed._step; /* what is further apart than this is joined by a fall, if at all */ _apart = Mathf.Max(40, 10 + _step * bed.Cell * 0.9f); }
            int At(int x, int z) => Mathf.Clamp((_z + z) * _step, 0, _bed.Long - 1) * _bed.Wide + Mathf.Clamp((_x + x) * _step, 0, _bed.Wide - 1); /* a point of the grid stands for its middle */ Vector3 Place(int x, int z, float y) { float mid = _bed.Plan.Home ? 0 : 0.5f; return new Vector3(_bed.X + ((_x + x) * _step + mid) * _bed.Cell, y, _bed.Z + ((_z + z) * _step + mid) * _bed.Cell); }
            public (Vector3[] p, Vector3[] k, int[] t) Make() { for (int z = 0; z < Tiles && (_z + z) * _step < _bed.Long; z++) for (int x = 0; x < Tiles && (_x + x) * _step < _bed.Wide; x++) Square(x, z); return (_p.ToArray(), _k.ToArray(), _t.ToArray()); }
            /// A piece of every water there is at one corner or more.
            void Square(int x, int z)
            {
                float close = 99, most = None, least = -None; bool below = false; _many = 0; for (int c = 0; c < 4; c++) { int i = At(x + (c & 1), z + (c >> 1)); close = Mathf.Min(close, _bed._near[i]); for (int l = 0; l < 4; l++) { float y = _bed.Height(i, l); if (y <= None) continue; _y[_many] = y; _c[_many] = c; _l[_many] = l; _part[_many] = _many; _many++; below |= l > 0; most = Mathf.Max(most, y); least = Mathf.Min(least, y); } }
                if (_many == 0 || close > 3 && !below) return; if (_bed.Plan.Home || _many == 4 && !below && most - least <= _apart) { for (int c = 0; c < 4; c++) _at[c] = Own(x + (c & 1), z + (c >> 1), 0); if (Wet(x, z, _y[0])) Lay(); return; }
                /* the nearest in height belong together, but never two at the same corner */ while (true) { float best = _apart; int p = -1, q = -1; for (int i = 1; i < _many; i++) for (int j = 0; j < i; j++) { float d = Mathf.Abs(_y[i] - _y[j]); if (d >= best || _part[i] == _part[j] || Meet(_part[i], _part[j])) continue; best = d; p = _part[i]; q = _part[j]; } if (p < 0) break; for (int i = 0; i < _many; i++) if (_part[i] == p) _part[i] = q; }
                for (int part = 0; part < _many; part++)
                {
                    float s = 0; int n = 0; below = false; for (int c = 0; c < 4; c++) _at[c] = -1; for (int i = 0; i < _many; i++) if (_part[i] == part) { s += _y[i]; n++; below |= _l[i] > 0; } if (n == 0 || close > 3 && !below || !Wet(x, z, s / n)) continue;
                    for (int i = 0; i < _many; i++) if (_part[i] == part) _at[_c[i]] = Own(x + (_c[i] & 1), z + (_c[i] >> 1), _l[i]); for (int c = 0; c < 4; c++) if (_at[c] < 0) _at[c] = Beyond(x + (c & 1), z + (c >> 1), s / n); Lay();
                }
            }
            bool Meet(int p, int q) { for (int i = 0; i < _many; i++) if (_part[i] == p) for (int j = 0; j < _many; j++) if (_part[j] == q && _c[i] == _c[j]) return true; return false; }
            /// What has none of this water in it or right beside it lies in a wall or beyond it, and would only stick out there.
            bool Wet(int x, int z, float y)
            {
                if (_bed.Plan.Home) return true; int a = At(x, z), b = a / _bed.Wide; a %= _bed.Wide; for (int v = Mathf.Max(0, b - 1); v <= Mathf.Min(_bed.Long - 1, b + _step + 1); v++) for (int u = Mathf.Max(0, a - 1); u <= Mathf.Min(_bed.Wide - 1, a + _step + 1); u++) { int j = v * _bed.Wide + u; if (_bed._curtain != null && _bed._curtain[j] || _bed.Layer(j, y, _apart) >= 0) return true; } return false;
            }
            void Lay() { if (!_bed.Plan.Home && _k[_at[0]].x <= 0 && _k[_at[1]].x <= 0 && _k[_at[2]].x <= 0 && _k[_at[3]].x <= 0) return; foreach (int c in new[] { 0, 2, 1, 1, 2, 3 }) _t.Add(_at[c]); }
            /// A corner with this water.
            int Own(int x, int z, int layer)
            {
                var key = (z * (Tiles + 1) + x, layer); if (_own.TryGetValue(key, out int o)) return o; _own[key] = o = _p.Count; int i = At(x, z); float y = _bed.Height(i, layer); Vector3 p = Place(x, z, y); _p.Add(p); if (_bed.Plan.Home) { _k.Add(new Vector3(Mathf.Clamp01(_bed._inside[i] * 2), Mathf.Clamp01((p.z - 1318) / 50))); return o; }
                _k.Add(new Vector3(layer > 0 || _bed.Banked(i, y) ? 1 : _bed._level[i] <= None ? Edge(x, z, i, y) : Mathf.Clamp01(_bed._inside[i] * 2 - 0.4f * Mathf.InverseLerp(6, 15, _bed.Cell)), 0, layer > 0 ? 2 : _bed._still == null ? 0 : _bed._still[i])); return o;
            }
            /// A corner this water does not reach: its height is the one of the water beside.
            int Beyond(int x, int z, float h)
            {
                float s = 0, still = 0; int n = 0; bool low = false; foreach (var (dx, dz) in Ring) { int j = At(x + dx, z + dz), best = -1; float near = _apart; for (int l = 0; l < 4; l++) { float y_ = _bed.Height(j, l); if (y_ > None && Mathf.Abs(y_ - h) < near) { near = Mathf.Abs(y_ - h); best = l; } } if (best < 0) continue; s += _bed.Height(j, best); n++; low |= best > 0; still += best > 0 ? 2 : _bed._still == null ? 0 : _bed._still[j]; }
                float y = n > 0 ? s / n : h; var key = (z * (Tiles + 1) + x, Mathf.RoundToInt(y * 2)); if (_rim.TryGetValue(key, out int o)) return o; _rim[key] = o = _p.Count; int i = At(x, z); _p.Add(Place(x, z, y)); _k.Add(new Vector3(low || _bed.Banked(i, y) ? 1 : Edge(x, z, i, y), 0, n > 0 ? still / n : 0)); return o;
            }
            /// Behind a curtain the lower water goes on; else it fades out half a point behind its edge, and not where the next point of the mesh happens to be; behind a wall it may be seen nowhere.
            float Edge(int x, int z, int i, float y)
            {
                if (_bed._curtain != null) { bool falls = _bed._curtain[i], above = _bed._fill[i] > y + _apart; foreach (var (dx, dz) in Ring) { int j = At(x + dx, z + dz); falls |= _bed._curtain[j]; above |= _bed._fill[j] > y + _apart; } if (falls && above) return 1; }
                float wet = 99, dry = 0; bool open = false; int a = i % _bed.Wide, b = i / _bed.Wide; for (int v = -_step - 1; v <= _step + 1; v++) for (int u = -_step - 1; u <= _step + 1; u++) if (a + u >= 0 && b + v >= 0 && a + u < _bed.Wide && b + v < _bed.Long) { int j = (b + v) * _bed.Wide + a + u; if (_bed.Layer(j, y, 40) >= 0) wet = Mathf.Min(wet, Mathf.Sqrt(u * u + v * v)); }
                /* how far it is to the wall on every line of the mesh that leads from here into the water or the wall */ foreach (var (dx, dz) in Lines) { int q = At(x + dx, z + dz); if (_bed.Layer(q, y, 40) < 0 && !_bed.Banked(q, y)) continue; for (int s = 1; s <= _step; s++) { int j = Mathf.Clamp(b + dz * s, 0, _bed.Long - 1) * _bed.Wide + Mathf.Clamp(a + dx * s, 0, _bed.Wide - 1); if (_bed.Layer(j, y, 40) >= 0) { open = true; break; } if (!_bed.Banked(j, y)) continue; dry = Mathf.Max(dry, s); break; } }
                return Mathf.Max(wet > 90 ? -3 : !open && dry > 0 ? -24 : Mathf.Max(-4, 1 - 0.75f * _step / Mathf.Max(0.3f, _step - wet + 0.5f)), dry == 0 ? -3 : Mathf.Max(-24, 1 - _step / Mathf.Max(0.1f, _step - dry)));
            }
        }
    }
}
