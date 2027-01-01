// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Which pieces of the painted hair lie near a place. A strand asks for that some twenty times while it grows, and looking through the whole head each time took a good part of the time.

using System;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class StrandGrowth
    {
        sealed partial class Sheet
        {
            /* the same as the lists, but quicker to read */ Vector3[] _p, _n; Vector2[] _uv; int[] _r; StrandRule[] _rule; Image[] _image; Brush[] _brush;
            /// How far Hit and Leap look at most.
            public float Reach = 1.5f;
            /* a ball around each triangle; for each small box of space the triangles whose ball comes nearer to it than Reach, in their order */ Vector4[] _ball; int[] _first, _near, _whole; Vector3 _lo; float _cell; int _gx, _gy, _gz;
            (int b0, int b1, int b2, int b3, Vector4 w)[] _w; /* the bones of a corner */ public (int b0, int b1, int b2, int b3, Vector4 w) Hold(int corner) => _w[corner];
            void Copy() { _w = W.ToArray(); _p = P.ToArray(); _n = N.ToArray(); _uv = Uv.ToArray(); _r = R.ToArray(); _rule = new StrandRule[_r.Length]; _image = new Image[_r.Length]; _brush = new Brush[_r.Length]; for (int t = 0; t < _r.Length; t++) { _rule[t] = Rules[_r[t]]; _image[t] = Images[_r[t]]; _brush[t] = Brushes[_r[t]]; } }
            /// Once it is settled which triangles are in use (Down).
            void Map()
            {
                int n = Triangles; _ball = new Vector4[n]; var used = new List<int>(n); Vector3 lo = Vector3.one * 1e9f, hi = -lo; for (int k = 0; k < n; k++)
                {
                    Vector3 c = (_p[k * 3] + _p[k * 3 + 1] + _p[k * 3 + 2]) / 3; float r = Mathf.Sqrt(Mathf.Max((_p[k * 3] - c).sqrMagnitude, Mathf.Max((_p[k * 3 + 1] - c).sqrMagnitude, (_p[k * 3 + 2] - c).sqrMagnitude))); _ball[k] = new Vector4(c.x, c.y, c.z, r); if (Down[k] == Vector3.zero) continue; used.Add(k); Vector3 all = Vector3.one * (r + Reach); lo = Vector3.Min(lo, c - all); hi = Vector3.Max(hi, c + all);
                }
                _whole = used.ToArray(); if (used.Count == 0) { _lo = Vector3.zero; _cell = 1; _gx = _gy = _gz = 0; _first = new int[1]; _near = new int[0]; return; }
                Vector3 size = hi - lo; _lo = lo; _cell = Reach * 0.5f; while ((size.x / _cell + 1) * (size.y / _cell + 1) * (size.z / _cell + 1) > 120000) _cell *= 1.15f; _gx = (int)(size.x / _cell) + 1; _gy = (int)(size.y / _cell) + 1; _gz = (int)(size.z / _cell) + 1; _first = new int[_gx * _gy * _gz + 1];
                /* first how many each box gets, then which ones */ int[] at = null; for (int turn = 0; turn < 2; turn++)
                {
                    foreach (int k in _whole)
                    {
                        Vector4 c = _ball[k]; float r = c.w + Reach + _cell * 0.01f; int x0 = Box(c.x - r - _lo.x, _gx), x1 = Box(c.x + r - _lo.x, _gx), y0 = Box(c.y - r - _lo.y, _gy), y1 = Box(c.y + r - _lo.y, _gy), z0 = Box(c.z - r - _lo.z, _gz), z1 = Box(c.z + r - _lo.z, _gz);
                        for (int z = z0; z <= z1; z++) for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float dx = Off(c.x - _lo.x, x), dy = Off(c.y - _lo.y, y), dz = Off(c.z - _lo.z, z); if (dx * dx + dy * dy + dz * dz > r * r) continue; int i = (z * _gy + y) * _gx + x; if (turn == 0) _first[i + 1]++; else _near[at[i]++] = k; }
                    }
                    if (turn > 0) break; for (int i = 1; i < _first.Length; i++) _first[i] += _first[i - 1]; _near = new int[_first[_first.Length - 1]]; at = (int[])_first.Clone();
                }
            }
            int Box(float x, int n) => Mathf.Clamp((int)(x / _cell), 0, n - 1);
            float Off(float c, int box) { float lo = box * _cell, hi = lo + _cell; return c < lo ? lo - c : c > hi ? c - hi : 0; }
            /// All triangles that may be nearer to a place than that: those from first to before last of the list.
            int[] Near(float x, float y, float z, float reach, out int first, out int last)
            {
                if (reach > Reach) { first = 0; last = _whole.Length; return _whole; } x = (x - _lo.x) / _cell; y = (y - _lo.y) / _cell; z = (z - _lo.z) / _cell; first = last = 0; if (!(x >= 0 && y >= 0 && z >= 0 && x < _gx && y < _gy && z < _gz)) return _near; int i = ((int)z * _gy + (int)y) * _gx + (int)x; first = _first[i]; last = _first[i + 1]; return _near;
            }
        }
    }
}
