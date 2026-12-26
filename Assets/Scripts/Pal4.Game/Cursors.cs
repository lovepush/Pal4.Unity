// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The pointers of the original: cursor\default.cur, talk.ani and pickup.ani of the player's own data.

using System;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public enum Pointing { Arrow, Talk, Take }

    public sealed class Cursors : MonoBehaviour
    {
        sealed class Shape { public readonly List<Texture2D> Pictures = new List<Texture2D>(); public readonly List<float> Seconds = new List<float>(); public Vector2 Hot; }
        static readonly string[] Files = { "cursor/default.cur", "cursor/talk.ani", "cursor/pickup.ani" }; readonly Shape[] _shapes = new Shape[3]; int _double, _frame = -1; float _left; Pointing _now; public Pointing Now => _now; public int Frame => _frame; public int Frames => _shapes[(int)_now]?.Pictures.Count ?? 0; public bool Ready => _shapes[0] != null && _shapes[1] != null && _shapes[2] != null; public Texture2D Shown => _frame < 0 || Frames == 0 ? null : _shapes[(int)_now].Pictures[_frame];
        public static Cursors Create(Main g) { if (Application.isMobilePlatform) return null; var c = g.gameObject.AddComponent<Cursors>(); c.Load(1); return c; }
        void Load(int times)
        {
            _double = times; _frame = -1; for (int i = 0; i < 3; i++)
            {
                if (_shapes[i] != null) foreach (Texture2D t in _shapes[i].Pictures) Destroy(t); _shapes[i] = null; string f = GameData.Loose(Files[i]); if (f == null) { Debug.LogWarning("pointer missing: " + Files[i]); continue; }
                try { var s = new Shape(); foreach (CursorPicture p in CursorFile.Read(File.ReadAllBytes(f))) { int w = p.Width * times, h = p.Height * times; var c = new byte[w * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Buffer.BlockCopy(p.Rgba, (y / times * p.Width + x / times) * 4, c, (y * w + x) * 4, 4); var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = Files[i] }; t.SetPixelData(c, 0); t.Apply(false, false); s.Pictures.Add(t); s.Seconds.Add(p.Seconds); s.Hot = new Vector2(p.HotX, p.HotY) * times; } _shapes[i] = s; }
                catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning($"pointer {Files[i]}: {e.Message}"); }
            }
        }
        /// Asked for anew in every picture; without a wish the arrow is shown.
        public Pointing Wish;
        void LateUpdate()
        {
            int times = Screen.height >= 1440 ? 2 : 1; if (times != _double) Load(times); Pointing p = _shapes[(int)Wish] != null ? Wish : Pointing.Arrow; Wish = Pointing.Arrow; Shape s = _shapes[(int)p]; if (s == null) return;
            if (p != _now || _frame < 0) { _now = p; _frame = 0; } else { if (s.Pictures.Count < 2) return; _left -= Time.unscaledDeltaTime; if (_left > 0) return; _frame = (_frame + 1) % s.Pictures.Count; } _left = s.Seconds[_frame]; Cursor.SetCursor(s.Pictures[_frame], s.Hot, CursorMode.Auto);
        }
    }

    /// What lies under the pointer in the field.
    public sealed class Hover
    {
        public SceneNpcView Npc; public SceneObjectView Object; public SceneEventView Event; public bool Any => Npc != null || Object != null || Event != null; public Pointing Shape => Npc != null ? Pointing.Talk : Any ? Pointing.Take : Pointing.Arrow;
        static bool NearRay(Ray r, Vector3 center, float radius, float maxDist)
        {
            Vector3 to = center - r.origin; float proj = Vector3.Dot(to, r.direction);
            if (proj < -radius || proj > maxDist + radius) return false;
            return (to - r.direction * proj).sqrMagnitude <= radius * radius;
        }
        static bool Hit(GameObject o, ref Renderer[] cache, ref Material[][] baseMats, Ray r, float grow, ref float best)
        {
            if (cache == null) SceneView.CacheRenderers(o, out cache, out baseMats);
            bool hit = false; for (int i = 0; i < cache.Length; i++) { Renderer m = cache[i]; if (m == null || !m.enabled) continue; Bounds b = m.bounds; b.Expand(grow); if (b.IntersectRay(r, out float d) && d < best) { best = d; hit = true; } } return hit;
        }
        public static Hover Find(SceneView s, Ray r)
        {
            var h = new Hover(); float solid = s.Solid.Ray(r.origin, r.direction, 3000), best = Mathf.Min(3000, solid + 25);
            foreach (SceneNpcView v in s.Npcs) if (v.Visible && !v.Far && v.Talk && v.Actor != null && v.Data.Script.Length > 0 && NearRay(r, v.Actor.transform.position + Vector3.up * (v.Actor.Height * 0.5f), Mathf.Max(60f, v.Actor.Height), best) && Hit(v.Actor.gameObject, ref v.Renderers, ref v.BaseMats, r, 0, ref best)) h.Npc = v;
            if (h.Npc != null) return h;
            foreach (SceneObjectView v in s.Objects) if (v.Object != null && !v.Far && Main.Usable(v) && NearRay(r, v.Middle.HasValue ? v.Object.transform.TransformPoint(v.Middle.Value) : v.Position, Mathf.Max(80f, v.BoundRadius), best) && Hit(v.Object, ref v.Renderers, ref v.BaseMats, r, 4, ref best)) h.Object = v;
            if (h.Object != null) return h;
            foreach (SceneEventView e in s.Events) if (e.Active && e.Data.Type == 5 && e.Data.Script.Length > 0) { float d = e.Shape.Ray(r.origin, r.direction, best); if (d < best) { best = d; h.Event = e; } } return h;
        }
    }
}
