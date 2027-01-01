// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// A leader without ground below, as after going to a place without an entry, is put onto the nearest ground or into the middle of all of it.
        void Grounded(bool middle)
        {
            if (_g.Player == null || _g.Scene.Ground(_g.Player.transform.position).HasValue) return; Vector3 from = _g.Player.transform.position; var flat = _g.Scene.Floor.Pieces().Where(t => Mathf.Abs(Vector3.Cross(t.b - t.a, t.c - t.a).normalized.y) > 0.7f).Select(t => (t.a + t.b + t.c) / 3).ToList(); if (flat.Count == 0) return; if (middle) from = flat.Aggregate(Vector3.zero, (q, r) => q + r) / flat.Count; _g.PlaceLeader(flat.OrderBy(q => (q - from).sqrMagnitude).First());
        }
        /// How far away the thing is that one sees at each point of a picture of this size, and how exact that is. White and black fog of a known length differ by just that, whatever the colour of the thing. The look has to be the plain one.
        (float[] far, float[] grain) Seen(int w, int h)
        {
            Color32[] Snap(byte v, float len) { FogView.Other = new SceneFog { Kind = 3, R = v, G = v, B = v, Start = 0, End = len, Density = 1 }; Texture2D t = _g.Rig.Snapshot(w, h); Color32[] c = t.GetPixels32(); Destroy(t); return c; }
            float[] far = new float[w * h], grain = new float[w * h]; foreach (float len in new[] { 64000f, 8000f, 1000f }) { Color32[] white = Snap(255, len), black = Snap(0, len); for (int i = 0; i < far.Length; i++) { int step = white[i].g - black[i].g; if (len > 60000 || step < 250) { far[i] = step / 255f * len; grain[i] = len / 255; } } } FogView.Other = null; return (far, grain);
        }
        /// -fades M06/1: things and monsters that a story lets appear or go do so within the time it gives, and it can wait for that.
        IEnumerator FadesTest()
        {
            yield return Ready(Arg("-fades"), int.Parse(Arg("-progress") ?? "60100")); _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); SceneView s = _g.Scene; { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; } s.Endless = true;
            SceneObjectView o = s.Objects.FirstOrDefault(x => x.Object != null && x.Data.Type != 8 && x.Object.GetComponentsInChildren<Renderer>(true).Length > 0); if (o != null) s.SetObject(o.Data.Name, true); if (o == null) Debug.LogError("wrong: no thing here"); else
            {
                string n = o.Data.Name; Renderer r = o.Object.GetComponentInChildren<Renderer>(); Material own = r.sharedMaterial; var block = new MaterialPropertyBlock(); float Away() { r.GetPropertyBlock(block); return block.isEmpty ? 0 : block.GetFloat("_Away"); } Bounds b = r.bounds; _g.Rig.Fix(b.center + new Vector3(1, 0.5f, 1).normalized * Mathf.Clamp(b.extents.magnitude * 3, 120, 900), b.center); yield return Wait(5); yield return Shot("thing_there");
                foreach (bool into in new[] { false, true })
                {
                    Func<bool> over = s.FadeObject(n, into, 1); Expect(over != null && !over(), $"{n} {(into ? "comes" : "goes")}: the story can wait for it"); float from = Time.time; while (Time.time < from + 0.5f) yield return null; float half = Away(); Expect(o.Visible && half > 0.3f && half < 0.7f && !over(), $"{n}: {half:0.00} gone after half of the time"); yield return Shot(into ? "thing_comes" : "thing_goes"); while (!over() && Time.time < from + 3) yield return null; Expect(Time.time - from > 0.9f && Time.time - from < 1.5f, $"{n}: over after {Time.time - from:0.00} s"); yield return Wait(3); Expect(o.Visible == into && o.Object.activeInHierarchy == into && (!into || Away() == 0 && r.sharedMaterial == own), $"{n}: {(into ? "all there again" : "gone")}");
                }
                s.FadeObject(n, false, 5); yield return Wait(3); s.SetObject(n, true); yield return Wait(3); Expect(o.Visible && Away() == 0, "whoever shows it ends the fading"); Expect(s.FadeObject(n, false, 0) == null && !o.Visible, "no time: at once"); s.SetObject(n, true);
            }
            SceneMonsterView m = s.Monsters.FirstOrDefault(x => x.Visible && x.Actor != null); if (m == null) Note("no monster here"); else { Func<bool> gone = _g.Melt(m.Actor, false, 1, on => s.SetMonster(m.Data.Name, on)); yield return new WaitForSeconds(0.5f); Expect(m.Visible && !gone(), "a monster takes its time"); yield return new WaitForSeconds(0.8f); Expect(gone() && !m.Visible, "and is gone then"); }
            Finish();
        }

        /// -fog M12/1,Q06 or all [-part 0/4] [-look x,y,z,x,y,z;...]: the fog of the original. Every place has the record that lies in its archive or none; with it on and off the same moment is photographed, and at many points of the picture the colour has to be the one the record gives for the depth there.
        IEnumerator FogTest()
        {
            Expect(SceneFog.Read(null) == null && SceneFog.Read(new byte[28]) == null, "no record or one that is switched off: no fog"); { bool threw = false; try { SceneFog.Read(new byte[20]); } catch (System.IO.InvalidDataException) { threw = true; } Expect(threw, "a record that is cut off is refused"); }
            { SceneFog e = new SceneFog { Kind = 1, Density = 0.001f }, q = new SceneFog { Kind = 2, Density = 0.001f }, l = new SceneFog { Kind = 3, Start = 100, End = 300 }; Expect(Mathf.Abs(e.Left(1000) - 0.3679f) < 1e-3f && Mathf.Abs(q.Left(2000) - 0.0183f) < 1e-3f && l.Left(50) == 1 && Mathf.Abs(l.Left(250) - 0.25f) < 1e-3f && l.Left(400) == 0, "the three kinds grow as they should"); }
            yield return new WaitForSecondsRealtime(1); Keep(); _g.LeaveTitle(); _g.Ui.CloseMenu(); _g.NewState(); _g.InGame = true; string[] ask = Arg("-fog").Split((char)44), part = (Arg("-part") ?? "0/1").Split((char)47); int mine = int.Parse(part[0]), of = int.Parse(part[1]), n = 0, foggy = 0, clear = 0;
            foreach (string place in Places().Where(m => ask.Contains("all") || ask.Any(a => m.Equals(a, StringComparison.OrdinalIgnoreCase) || !a.Contains("/") && m.StartsWith(a + "/", StringComparison.OrdinalIgnoreCase))))
            {
                string[] p = place.Split((char)47); string scene = p[1].Split((char)58)[0]; byte[] b = GameData.Read($"PALWorld/{p[0]}.cpk", $"{scene}{(char)92}{scene}_fog"); SceneFog want = SceneFog.Read(b); /* of the places without one a few are enough */ if (want == null && b == null && ask.Contains("all") && (clear++ % 12 != 0)) continue; if (n++ % of != mine) continue;
                _g.Scripts.Reset(); _g.Locked = false; _g.State.Shared[0] = 80100; Go(p[0], p[1]); while (_g.Loading) yield return null; _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); SceneView s = SceneView.Live; if (s == null || s.Error != null) { Debug.LogError("wrong: " + place + " did not load"); continue; } _g.Safe = 1000; { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; }
                Expect((s.Fog == null) == (want == null) && (want == null || s.Fog.ToString() == want.ToString()), $"{place}: {(want == null ? "clear air" : want.ToString())}"); yield return Wait(4); Expect((FogView.Now == null) == (want == null), $"{place}: that is what the eye sees"); if (want == null) continue; foggy++; Hidden(true); string tag = place.Replace((char)47, (char)95).Replace((char)58, (char)45);
                Grounded(true); Vector3 stand = _g.Player != null ? _g.Player.transform.position : Vector3.zero, eye = stand + Vector3.up * 150; var views = new List<(string, Vector3, Vector3)>(); if (Arg("-look") is string own) { int k = 0; foreach (string v in own.Split((char)59)) { float[] f = v.Split((char)44).Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); views.Add(("look" + k++, new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5]))); } }
                else { float best = -1; Vector3 way = Vector3.forward; for (int k = 0; k < 24; k++) { Vector3 d = Quaternion.Euler(3, k * 15, 0) * Vector3.forward; float free = Mathf.Min(s.Solid.Ray(eye, d, 9000, true), 9000); if (free > best) { best = free; way = d; } } views.Add(("near", Vector3.zero, Vector3.zero)); views.Add(("far", eye, eye + way * 500)); }
                int sure = 0; foreach (var (name, from, look) in views)
                {
                    if (from == look) _g.Rig.Follow(); else _g.Rig.Fix(from, look); yield return Wait(20); Time.timeScale = 0; yield return Wait(2); yield return Shot($"{tag}_{name}_fog"); FogView.Off = true; yield return Shot($"{tag}_{name}_bare");
                    /* the plain picture of the original, so that nothing else is laid over it */ bool was = Options.Enhanced; Options.Enhanced = false; Visuals.Instance.Changed(false); yield return Wait(8); const int W = 320, H = 180; Color32[] Snap() { Texture2D t = _g.Rig.Snapshot(W, H); Color32[] c = t.GetPixels32(); Destroy(t); return c; } Color32[] bare = Snap(); FogView.Off = false; yield return Wait(2); Color32[] with = Snap();
                    (float[] deepness, float[] grain) = Seen(W, H); yield return Wait(1); Camera cam = _g.Rig.Camera; Vector3 at = cam.transform.position, ahead = cam.transform.forward; var off = new List<float>(); float most = 0; int hit = 0, veiled = 0;
                    for (int y = 4; y < H; y += 8) for (int x = 4; x < W; x += 8) { Vector3 d = cam.ViewportPointToRay(new Vector3((x + 0.5f) / W, (y + 0.5f) / H, 0)).direction; /* the shape of the place has walls nobody sees and none of the leaves: only where it and the picture agree the distance is certain */ float t = s.Solid.Ray(at, d, 40000), t2 = s.Solid.Ray(at, d, 40000, true), z = deepness[y * W + x], slack = z * 0.03f + 2 * grain[y * W + x]; bool Same(float q) => q < 39999 && Mathf.Abs(q * Vector3.Dot(d, ahead) - z) <= slack; if (!Same(t) && !Same(t2)) { if (t < 39999) veiled++; continue; } hit++; Color32 c = bare[y * W + x], a = with[y * W + x]; float Off(float deep) { float left = want.Left(deep * Vector3.Dot(d, ahead)); most = Mathf.Max(most, 1 - left); float One(byte plain, byte fog, byte now) => Mathf.Abs(Mathf.Lerp(fog, plain, left) - now); return Mathf.Max(One(c.r, want.R, a.r), Mathf.Max(One(c.g, want.G, a.g), One(c.b, want.B, a.b))); } off.Add(Off(Same(t) ? t : t2)); }
                    Options.Enhanced = was; Visuals.Instance.Changed(false); Time.timeScale = 1; if (hit < 60) { Note($"  {name}: too little ground to measure ({hit}, something else before {veiled})"); continue; } sure++; off.Sort(); float half = off[off.Count / 2]; int near = off.Count(q => q <= 12); string how = $"{place} {name}: {hit} points, up to {most:P0} fog, off by {half:0.0}, {(float)near / hit:P0} within 12, something else before {veiled}"; Expect(half <= 3 && near >= hit * 0.9f, how);
                }
                Expect(sure > 0, $"{place}: the distances could be measured");
                Hidden(false); _g.Rig.Follow();
            }
            if (foggy > 0)
            {
                /* the grounds for fights have no fog of their own */ yield return Fresh("M12", "1", 80100); Expect(FogView.Now != null, "fog before a fight"); var fight = new BattleSetup { Stage = "M02A", First = 1, CanFlee = false }; fight.Monsters.Add(2500); bool over = false; _g.Safe = 0; _g.Fight(fight, r => over = true); float lim = Time.realtimeSinceStartup + 40; while ((_g.Battle == null || _g.Battle.Waiting != "command") && Time.realtimeSinceStartup < lim) yield return null; yield return Wait(5); Expect(_g.Battle != null && FogView.Now == null, "no fog in a fight"); yield return Shot("fight");
                if (_g.Battle != null) { foreach (Fighter f in _g.Battle.Rules.Enemies) f.Hp = 1; if (!_g.Battle.Auto) _g.Battle.ToggleAuto(); } Time.timeScale = 4; lim = Time.realtimeSinceStartup + 40; while (!over && Time.realtimeSinceStartup < lim) { _g.AutoConfirm = true; yield return Wait(3); } Time.timeScale = 1; yield return Wait(10); Expect(over && FogView.Now != null, "the fog is there again after it");
            }
            Note($"{n} places looked at, {foggy} with fog"); Expect(n > 0, "something was looked at"); Finish();
        }
    }
}
