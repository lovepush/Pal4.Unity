// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using UnityEngine;
using UnityEngine.UI;

namespace Pal4.Game
{
    /// A whole 4:3 picture of the original on a screen of any shape. On a wider one the middle keeps its shape and both sides are drawn wider, more and more towards the edge, so that nobody sees where it begins. On a higher one it lies in the middle.
    public sealed class Panorama : MaskableGraphic
    {
        const int Columns = 80; const float Bend = 0.35f; Sprite _s; float _from, _to; public override Texture mainTexture => _s == null ? s_WhiteTexture : _s.texture;
        /// From and to: the part of the width, 0 to 1, that keeps its shape.
        public static Panorama On(Transform on, Sprite s, float from, float to) { RectTransform r = Ui.Box("panorama", on); Ui.Fill(r); var p = r.gameObject.AddComponent<Panorama>(); p._s = s; p._from = from; p._to = to; p.raycastTarget = false; p.SetAllDirty(); return p; }
        /// How far the side has been drawn out at this part of its way.
        static float Way(float k) => (k < Bend ? k * k / (2 * Bend) : k - Bend / 2) / (1 - Bend / 2);
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (_s == null) return; Rect r = rectTransform.rect; float a = _s.rect.width / _s.rect.height, h = Mathf.Min(r.height, r.width / a), w = h * a, more = r.width - w, side = _from + 1 - _to, left = more * _from / side, right = more - left;
            for (int i = 0; i <= Columns; i++)
            {
                float u = (float)i / Columns, x = r.xMin + left + u * w; if (u < _from) x -= left * Way((_from - u) / _from); else if (u > _to) x += right * Way((u - _to) / (1 - _to));
                vh.AddVert(new Vector3(x, r.center.y - h / 2), color, new Vector2(u, 0)); vh.AddVert(new Vector3(x, r.center.y + h / 2), color, new Vector2(u, 1)); if (i > 0) { int n = i * 2; vh.AddTriangle(n - 2, n - 1, n + 1); vh.AddTriangle(n - 2, n + 1, n); }
            }
        }
    }
}
