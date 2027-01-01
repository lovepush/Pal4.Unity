// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of the small map: how much of it is in sight in windows of every size, that the screen really shows that part, and that it follows the leader without a jump.

using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// Dots of the map from side to side: those of the original in its window of 800x600.
        const float Dotted = 173; RectTransform Chart() => _g.Ui.GetComponentsInChildren<RawImage>().Select(r => r.rectTransform).FirstOrDefault(r => r.name == "map" && r.parent.name == "clip");
        /// Where something lies on the picture, in its dots and with y upwards.
        Rect Lies(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); var root = (RectTransform)_g.Ui.transform; Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]); Rect o = root.rect; float k = _g.Ui.GetComponent<Canvas>().scaleFactor; return Rect.MinMaxRect((a.x - o.xMin) * k, (a.y - o.yMin) * k, (b.x - o.xMin) * k, (b.y - o.yMin) * k); }
        /// -minimap Q02/Q02,M03/1 [-progress 80100]
        IEnumerator MinimapTest()
        {
            /* a real window keeps its size */ void Size(int a, int b) { if (!OnScreen) Reshape(a, b); } string[] places = Arg("-minimap").Split((char)44); int progress = int.Parse(Arg("-progress") ?? "80100");
            for (int n = 0; n < places.Length; n++)
            {
                string place = places[n], name = place.Replace((char)47, (char)95); string[] at = place.Split((char)47); if (n == 0) yield return Ready(place, progress); else yield return Fresh(at[0], at[1], progress); yield return Till(() => _g.Hud.MapShown && _g.Hud.Opened >= 1, 12); Expect(_g.Hud.MapShown, place + ": the map is open"); if (!_g.Hud.MapShown) continue;
                foreach (var (w, h) in OnScreen ? new[] { (Screen.width, Screen.height) } : new[] { (2560, 1440), (3840, 2160), (1680, 720), (1280, 720), (1280, 960), (960, 720), (800, 600), (720, 960) })
                {
                    Size(w, h); yield return Wait(4); RectTransform map = Chart(), clip = (RectTransform)map.parent; var t = (Texture2D)map.GetComponent<RawImage>().texture; Rect f = Lies(clip), m = Lies(map); float across = t.width * f.width / m.width, down = t.height * f.height / m.height, once = Dotted * _g.Ui.GetComponent<Canvas>().scaleFactor; Vector2 off = Lies((RectTransform)map.GetChild(map.childCount - 1)).center - f.center; int icons = 0, astray = 0; foreach (Transform i in map.Find("icons")) if (i.gameObject.activeSelf && i.GetComponent<UnityEngine.UI.Image>().color.a > 0.01f) { icons++; Rect r = Lies((RectTransform)i); if (r.xMin < f.xMin - 1.5f || r.yMin < f.yMin - 1.5f || r.xMax > f.xMax + 1.5f || r.yMax > f.yMax + 1.5f) astray++; }
                    Expect(Mathf.Abs(across - Dotted) < 0.5f && Mathf.Abs(down - Dotted) < 0.5f && off.magnitude < 1.6f && astray == 0, $"{place} {w}x{h}: {across:0.0} x {down:0.0} dots in sight, the arrow {off.magnitude:0.0} from the middle, {icons} icons, {astray} outside");
                    Color32[] seen = null, file = t.GetPixels32(); int wide = w; int tw = t.width, th = t.height; Vector2 mid = new Vector2((f.center.x - m.xMin) / m.width * tw, (m.yMax - f.center.y) / m.height * th); float astride = (mid - _g.Hud.MapAt).magnitude * m.width / tw; /* as the screen does it: between four dots, and with light added up as light */ Color Dot(float x, float y) { if (x < 0 || y < 0 || x > tw || y > th) return Color.clear; float sx = x - 0.5f, sy = th - y - 0.5f; int x0 = Mathf.FloorToInt(sx), y0 = Mathf.FloorToInt(sy); Color Of(int i, int j) => ((Color)file[Mathf.Clamp(j, 0, th - 1) * tw + Mathf.Clamp(i, 0, tw - 1)]).linear; Color c = Color.Lerp(Color.Lerp(Of(x0, y0), Of(x0 + 1, y0), sx - x0), Color.Lerp(Of(x0, y0 + 1), Of(x0 + 1, y0 + 1), sx - x0), sy - y0); return new Color(c.r * c.a, c.g * c.a, c.b * c.a, 1).gamma; }
                    /* the picture against the file, once for the dots there should be and once for one dot of the map on one of the screen */ (float apart, float black, float dark) Held(float range)
                    {
                        double sum = 0; int many = 0, none = 0, blank = 0; for (int y = 0; y < 60; y++) for (int x = 0; x < 60; x++) { int ix = (int)(f.xMin + (x + 0.5f) / 60 * f.width), iy = (int)(f.yMin + (y + 0.5f) / 60 * f.height); float px = (ix + 0.5f - f.xMin) / f.width, py = (iy + 0.5f - f.yMin) / f.height, dx = (px - 0.5f) * range, dy = (0.5f - py) * range; if (Mathf.Abs(px - 0.5f) < 0.08f && Mathf.Abs(py - 0.5f) < 0.08f || Mathf.Max(Mathf.Abs(px - 0.5f), Mathf.Abs(py - 0.5f)) > 0.455f) continue; /* the arrow and the frame lie on it */ Color32 s = seen[iy * wide + ix]; Color c = Dot(mid.x + dx, mid.y + dy); many++; sum += (Mathf.Abs(c.r - s.r / 255f) + Mathf.Abs(c.g - s.g / 255f) + Mathf.Abs(c.b - s.b / 255f)) / 3; if (Mathf.Max(s.r, Mathf.Max(s.g, s.b)) < 12) none++; if (c.maxColorComponent < 12 / 255f) blank++; } return ((float)sum / many, 100f * none / many, 100f * blank / many);
                    }
                    (float apart, float black, float dark) good = default; for (int go = 0; go < 8; go++) { yield return Shot($"{name}_{w}x{h}"); if (_lastShot.width != w || _lastShot.height != h) { Debug.LogError($"wrong: the picture is {_lastShot.width}x{_lastShot.height}"); break; } seen = _lastShot.GetPixels32(); good = Held(Dotted); if (good.apart < 0.03f) break; Note($"  {place} {w}x{h}: {good.apart:0.000}, something flies between the eye and the map; only in tests is the map within the scene"); yield return new WaitForSeconds(0.4f); } if (seen == null) continue; var old = Held(once); bool other = Mathf.Abs(once - Dotted) > 60; Expect(good.apart < 0.03f && astride < 2.2f && (!other || good.dark > 98 || good.apart < old.apart), $"{place} {w}x{h}: the leader is {astride:0.0} from the middle, the screen is {good.apart:0.000} from that part of the map, {old.apart:0.000} from {once:0} dots; black {good.black:0} of a hundred, with {once:0} dots {old.dark:0}");
                }
                Size(2560, 1440); yield return Wait(4); float k = _g.Ui.GetComponent<Canvas>().scaleFactor, worst = 0, aside = 0, went = 0; int frames = 0, kinds = 0; Vector2 was = Vector2.zero; bool had = false;
                Vector3? from = new[] { _g.Player.transform.position }.Concat(_g.Scene.Npcs.Select(v => v.Position)).Concat(_g.Scene.Objects.Select(v => v.Position)).Where(p => _g.Scene.Ground(p).HasValue).Select(p => Room(p, 60)).FirstOrDefault(q => q != null); if (from != null) { _g.PlaceLeader(from.Value); yield return Wait(4); } else Note("nowhere room to walk");
                foreach (Vector2 d in new[] { new Vector2(0, 1), new Vector2(1, 0), new Vector2(0, -1), new Vector2(-1, 0) })
                {
                    _g.AutoMove = d; float end = Time.time + 0.9f; while (Time.time < end && _g.Hud.MapShown && _g.Battle == null && !_g.Scripts.Busy && !_g.Loading) { yield return null; RectTransform map = Chart(); if (map == null || !_g.Hud.MapShown) break; Rect f = Lies((RectTransform)map.parent), m = Lies(map); Vector2 lies = new Vector2(m.xMin - f.xMin, f.yMax - m.yMax), due = (Vector2.one * Dotted / 2 - _g.Hud.MapAt) * k; frames++; worst = Mathf.Max(worst, (lies - due).magnitude); aside = Mathf.Max(aside, (Lies((RectTransform)map.GetChild(map.childCount - 1)).center - f.center).magnitude); if (had && (lies - was).sqrMagnitude > 0.1f) { kinds++; went += (lies - was).magnitude; } was = lies; had = true; } _g.AutoMove = null; if (!_g.Hud.MapShown) break;
                }
                Expect(frames > 30 && went > 20 && worst < 2.2f && aside < 1.6f, $"{place}: over {frames} frames the map went {went:0} dots of the screen in {kinds} steps, at most {worst:0.0} from its place, the arrow {aside:0.0} from the middle"); yield return Shot(name + "_walked"); yield return Till(() => !_g.Loading && !_g.Scripts.Busy, 5); Size(1280, 720); yield return Wait(3);
            }
            Finish();
        }
    }
}
