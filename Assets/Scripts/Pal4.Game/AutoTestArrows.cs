// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test: how bright the arrows are that point the way, against full light as in the original.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -arrows M02/1,Q02/Q02 [-progress 25600] [-foes 2500]: the arrow where a leap ends, the arrows that the place itself has (where one can climb), the one above an enemy that is chosen, and the signs at the doors: as they are drawn, left out, and in full light as the original draws them.
        IEnumerator ArrowsTest()
        {
            int leaps = 0; foreach (string place in Arg("-arrows").Split(','))
            {
                yield return Ready(place, int.Parse(Arg("-progress") ?? "25600")); _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.ClearFade(); Options.Info = 0; Hidden(true); yield return Wait(5); SceneView s = _g.Scene; string tag = place.Replace("/", ""); { float to = Time.realtimeSinceStartup + 12; while (s.Working && Time.realtimeSinceStartup < to) yield return null; }
                Actor me = _g.Player; _g.Rig.SetMode(0); _g.Locked = false; _g.Leap.Always = true; _g.AutoHold = true; float yaw = me.Yaw; bool found = false;
                /* where the leader stands, then the areas that are made for leaps */ var spots = new List<Vector3> { me.transform.position }; foreach (SceneEventView e in s.Events) { if (e.Data.Type != 2 || e.Data.Points.Count == 0) continue; Vector3 mid = Vector3.zero; foreach (Pal4.Core.Vec3 q in e.Data.Points) mid += Space.V(q); mid /= e.Data.Points.Count; if (s.Floor.Floor(mid, 200, 200, out float y)) { mid.y = y; spots.Add(mid); } } foreach (Vector3 spot in spots.Take(6)) for (int a = 0; a < 12 && !found; a++) { if (a == 0) { /* a key that was held before it meant anything has to be let go first */ _g.AutoHold = false; _g.PlaceLeader(spot); yield return Wait(4); me = _g.Player; _g.Leap.Always = true; _g.AutoHold = true; yield return Wait(3); } me.Face(yaw + a * 30); yield return Wait(6); Actor m = _g.Leap.Mark; found = m != null && m.Visible; }
                if (!found) Note(place + ": no room for a leap here"); else { leaps++; yield return Lit(tag + "_leap", _g.Leap.Mark.GetComponentsInChildren<Renderer>(), true); } _g.AutoHold = false; _g.Leap.Rest(); _g.Leap.Always = false; yield return null;
                foreach (SceneObjectView v in s.Objects.Where(x => x.Data.Type == 6 && Render.IsMark(x.Data.Model) && !x.Visible).Take(2)) s.SetObject(v.Data.Name, true); yield return Wait(3); foreach (SceneObjectView v in s.Objects.Where(x => x.Object != null && x.Visible && x.Data.Type != 8 && Render.IsMark(x.Data.Model)).GroupBy(x => x.Data.Model).SelectMany(x => x.Take(2))) yield return Lit(tag + "_" + v.Data.Name, v.Object.GetComponentsInChildren<Renderer>(), true);
                foreach (SceneObjectView v in s.Objects.Where(x => x.Object != null && x.Visible && x.Data.Type == 6 && x.Data.Model.StartsWith("OT0", StringComparison.OrdinalIgnoreCase)).GroupBy(x => x.Data.Model).Select(x => x.First())) yield return Lit(tag + "_" + v.Data.Name + "_" + v.Data.Model, v.Object.GetComponentsInChildren<Renderer>(), false);
            }
            Expect(leaps > 0, "the arrow of a leap was seen in " + leaps + " places");
            if (Arg("-foes") is string foe)
            {
                for (int i = 0; i < 4; i++) { _g.State.Team[i] = i < 3; _g.Party.SetLevel(i, 40); } var set = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1, CanLose = true }; set.Monsters.Add(int.Parse(foe)); _g.Fight(set, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) Debug.LogError("no fight"); else { float till = Time.time + 40; while (b.Waiting != "command" && Time.time < till) yield return null; Actor sign = b.Point(b.Rules.Enemies.First()); yield return new WaitForSeconds(1); Note($"the enemy stands at {b.BodyOf(b.Rules.Enemies.First()).transform.position:0}, the fight waits for {b.Waiting}"); if (sign == null) Debug.LogError("no arrow above the enemy"); else yield return Lit("enemy_" + foe, sign.GetComponentsInChildren<Renderer>(), true, (e, l) => { b.Seen = (e, l); EffectView.Blind = true; /* an effect may hold the camera */ }); b.Point(null); b.Seen = null; EffectView.Blind = false; }
            }
            Hidden(false); Finish();
        }
        /// One arrow from near by, while the time stands still. A mark has to be as bright as in full light, a sign of light never darker.
        IEnumerator Lit(string name, Renderer[] all, bool mark, Action<Vector3, Vector3> from = null)
        {
            all = all.Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray(); if (all.Length == 0) { Note(name + ": nothing of it is drawn"); yield break; } Bounds b = all[0].bounds; foreach (Renderer r in all) b.Encapsulate(r.bounds); float far = from != null ? 380 /* as far as in a fight */ : Mathf.Max(70, b.extents.magnitude * 4); Vector3 eye = b.center; for (int a = 0; a < 8; a++) { eye = b.center + Quaternion.Euler(0, a * 45 + 20, 0) * Vector3.forward * far + Vector3.up * far * (mark ? 0.4f : 0.9f); if (from != null || !_g.Scene.Wall.Blocks(b.center + Vector3.up * 12, eye)) break; }
            float pace = Time.timeScale; /* the camera of a fight moves only while the time goes on */ if (from != null) { from(eye, b.center); yield return Wait(12); } else _g.Rig.Fix(eye, b.center); Time.timeScale = 0; float shine = all[0].sharedMaterial.GetFloat("_Env"); int calm = Visuals.Temporal(Options.Method) ? 60 : 4; Material[][] kept = all.Select(r => r.sharedMaterials).ToArray(); var made = new List<Material>(); void Wear(Action<Material> how) { for (int i = 0; i < all.Length; i++) all[i].sharedMaterials = kept[i].Select(m => { var c = new Material(m); how(c); made.Add(c); return c; }).ToArray(); }
            yield return Wait(calm + 4); yield return Shot(name + "_now"); Color32[] now = _lastShot.GetPixels32(), shaded = now; foreach (Renderer r in all) r.forceRenderingOff = true; yield return Wait(calm); yield return Shot(name + "_none"); Color32[] none = _lastShot.GetPixels32(); foreach (Renderer r in all) r.forceRenderingOff = false;
            if (mark) { Wear(m => { m.SetFloat("_Plain", 0); m.SetFloat("_Env", 0); m.SetShaderPassEnabled("Pal4Touch", true); m.SetShaderPassEnabled("ShadowCaster", true); }); yield return Wait(calm); yield return Shot(name + "_shaded"); shaded = _lastShot.GetPixels32(); }
            /* the picture alone, with the blending of the original; what writes no depth takes no shade here */ foreach (Renderer r in all) SceneSun.Tint(r, 0); Wear(m => { m.SetFloat("_Plain", 0); m.SetVector("_Lit", new Vector4(1, 0, 1, 0)); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0); if (mark) m.SetFloat("_Cull", 2); m.renderQueue = 3000; foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster", "MotionVectors", "Pal4Touch" }) m.SetShaderPassEnabled(pass, false); }); yield return Wait(calm); yield return Shot(name + "_original"); Color32[] full = _lastShot.GetPixels32();
            for (int i = 0; i < all.Length; i++) all[i].sharedMaterials = kept[i]; foreach (Material m in made) Destroy(m); Time.timeScale = pace; int n = 0; Vector3 a0 = default, a1 = default, a2 = default; Vector3 C(Color32 c) => new Vector3(c.r, c.g, c.b); for (int i = 0; i < full.Length; i++) { if ((C(full[i]) - C(none[i])).magnitude < 40) continue; n++; a0 += C(shaded[i]); a1 += C(now[i]); a2 += C(full[i]); } if (n < 150) { Note($"{name}: too little of it is seen ({n}); {all.Length} pieces, middle {b.center:0}, size {b.size:0}, eye {eye:0}, camera {_g.Rig.Camera.transform.position:0}, there {all[0] != null && all[0].enabled && all[0].gameObject.activeInHierarchy}"); yield break; }
            float L(Vector3 c) => c.x * 0.3f + c.y * 0.59f + c.z * 0.11f; a0 /= n; a1 /= n; a2 /= n; string told = $"{name}: {n} points, {(mark ? $"as before, in the shade of the place and without shine, {a0:0} = {L(a0) / L(a2):0.00}, " : "")}now {a1:0} = {L(a1) / L(a2):0.00} of the original {a2:0}, shine {shine:0.00}"; Expect(mark ? Mathf.Abs(L(a1) / L(a2) - 1) < 0.04f : L(a1) / L(a2) > 0.97f, told);
        }
    }
}
