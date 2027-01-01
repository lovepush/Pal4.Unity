// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Test of the depth of field while somebody casts.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -spells M02/1 [-team 013] [-kinds Stunt,Magic] [-only 5505] [-monsters 2505,2505] [-part 0 -of 3] [-fast 3] [-light 1] [-shots 2]: every stunt and spell of both sides with the depth of field on, as they look and without what they do. In every picture all that can be seen of the one who acts has to be sharp: also of the body that stands in for them in a stunt, after the first blow, far from their place and close before the camera. -shots stops so often in each of them and compares the picture with the same one without the lens.
        IEnumerator SpellsTest()
        {
            yield return Ready(Arg("-spells"), int.Parse(Arg("-progress") ?? "10602"), 60); Blur lens = Arg("-light") != null ? Blur.Light : Blur.Full; Options.Lens = lens; Options.LensFight = true; Options.Info = 0; CombatTables t = _g.Party.Tables; var s = new BattleSetup { Stage = Arg("-stage") ?? "M02A", First = 1 }; foreach (string m in (Arg("-monsters") ?? "2505,2505").Split(',')) s.Monsters.Add(int.Parse(m)); _g.Fight(s, r => { }); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight"); Finish(); yield break; }
            float most = Time.time + 40; while (b.Waiting != "command" && Time.time < most) yield return null; yield return null; Focus f = Visuals.Instance.Focus; Camera eye = _g.Rig.Camera; int[] only = Arg("-only")?.Split(',').Select(int.Parse).ToArray(); var all = new List<(string kind, Row row)>(); foreach (string k in (Arg("-kinds") ?? "Stunt,Magic").Split(',')) foreach (Row r in t.All(k)) if (only == null || only.Contains(r.I("ID"))) all.Add((k, r));
            int part = int.Parse(Arg("-part") ?? "0"), of = int.Parse(Arg("-of") ?? "1"), each = int.Parse(Arg("-shots") ?? "0"), shown = 0, bad = 0, stood = 0; float pace = float.Parse(Arg("-fast") ?? "1"), poorest = 9; Note($"{all.Count} rows");
            /* how wide a point is spread, in points of a picture 1080 high; the shader counts in one of half the size */ float Spread(float z) { Vector4 far = f.Behind(540), near = f.Before(540); float i = 1 / z; return 2 * Mathf.Max(Mathf.Clamp((far.x - i) * far.y, 0, far.z), Mathf.Clamp((i - near.x) * near.y, 0, near.z)); }
            Actor plain = null, who = null; string big = "", why = ""; float t0 = 0, worst = 0, at = 0, sum = 0; int pictures = 0, soft = 0, seen = 0, lost = 0, other = 0; bool still = false; var spots = new List<Vector2>();
            void Measure(ScriptableRenderContext x, Camera c)
            {
                if (c != eye || plain == null || still) return; pictures++; who = plain.Visible ? plain : b.Ground.GetComponentsInChildren<Actor>().FirstOrDefault(a => a.name == big); spots.Clear(); if (who == null) { lost++; return; } if (who != plain) other++; float wide = 0, z1 = 0;
                for (int i = 0; i < who.Model.Clump.Hierarchy.Length; i++) { Vector3 v = eye.WorldToViewportPoint(who.Bone(i).position); if (v.z < eye.nearClipPlane || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) continue; spots.Add(v); float w = f.On ? Spread(v.z) : 0; if (w >= wide) { wide = w; z1 = v.z; } }
                if (spots.Count == 0) return; seen++; sum += wide; if (wide > 1) soft++; if (wide > worst) { worst = wide; at = Time.time - t0; why = $"{(who == plain ? "the body" : "the stand-in")} at {z1:0}, sharp {f.SharpFrom:0} to {f.SharpTo:0}, on {(f.Subject == null ? "nobody" : f.Subject.name)}, cameras {EffectView.Cameras}"; }
            }
            Color32[] Look() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var p = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); p.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); Color32[] c = p.GetPixels32(); Destroy(p); RenderTexture.active = old; return c; }
            /* the outline of the body in the picture, whatever stands before it */ bool[] Shape(Actor a)
            {
                int w = _rt.width, h = _rt.height; RenderTexture r = RenderTexture.GetTemporary(w, h, 0), old = RenderTexture.active; var m = new Material(Shader.Find("Hidden/Internal-Colored")); m.SetColor("_Color", Color.white); m.SetInt("_Cull", 0); m.SetInt("_ZWrite", 0); m.SetInt("_ZTest", 8); m.SetInt("_SrcBlend", 1); m.SetInt("_DstBlend", 0); var c = new CommandBuffer(); c.SetRenderTarget(r); c.ClearRenderTarget(false, true, Color.clear); c.SetViewProjectionMatrices(eye.worldToCameraMatrix, eye.projectionMatrix); foreach (SkinnedMeshRenderer k in a.GetComponentsInChildren<SkinnedMeshRenderer>()) for (int i = 0; i < k.sharedMesh.subMeshCount; i++) c.DrawRenderer(k, m, i, 0); Graphics.ExecuteCommandBuffer(c); c.Release(); Destroy(m);
                RenderTexture.active = r; var p = new Texture2D(w, h, TextureFormat.RGB24, false); p.ReadPixels(new Rect(0, 0, w, h), 0, 0); Color32[] q = p.GetPixels32(); Destroy(p); RenderTexture.active = old; RenderTexture.ReleaseTemporary(r); bool[] Take(bool turned) { var o = new bool[q.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) o[y * w + x] = q[(turned ? h - 1 - y : y) * w + x].g > 100; return o; } bool[] one = Take(false), two = Take(true); int Hits(bool[] o) => spots.Count(v => o[Mathf.Min(h - 1, (int)(v.y * h)) * w + Mathf.Min(w - 1, (int)(v.x * w))]); return Hits(one) >= Hits(two) ? one : two;
            }
            /* only what belongs to the body and is not covered counts, well inside its outline. How much neighbours differ there is high where the picture is sharp; against its brightness, as the corners may be dark */ List<int> Inside(bool[] shape, Color32[] a, Color32[] c) { int w = _rt.width, h = _rt.height; var own = new bool[a.Length]; for (int i = 0; i < own.Length; i++) own[i] = shape[i] && Mathf.Abs(a[i].r - c[i].r) + Mathf.Abs(a[i].g - c[i].g) + Mathf.Abs(a[i].b - c[i].b) > 9; var l = new List<int>(); for (int y = 4; y < h - 4; y++) for (int x = 4; x < w - 4; x++) { bool all4 = true; for (int v = -4; v <= 4 && all4; v += 2) for (int u = -4; u <= 4; u += 2) if (!own[(y + v) * w + x + u]) { all4 = false; break; } if (all4) l.Add(y * w + x); } return l; }
            float Crisp(Color32[] c, List<int> l) { float d = 0, light = 1; foreach (int i in l) { d += Mathf.Abs(c[i].g - c[i + 1].g) + Mathf.Abs(c[i].g - c[i + _rt.width].g); light += c[i].g; } return d / light; }
            IEnumerator Compare(string name)
            {
                if (who == null || spots.Count < 8) yield break; Actor a = who; still = true; float was = Time.timeScale; Time.timeScale = 0; yield return Shot(name + "_lens"); /* the light of a spell in front of the body may be soft, only the body itself is measured */ List<Renderer> over = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => LensFeature.Stands(r) && !r.forceRenderingOff && !r.transform.IsChildOf(a.transform)).ToList(); void Bare(bool on) { foreach (Renderer r in over) if (r != null) r.forceRenderingOff = on; } Bare(true); yield return Wait(3); Color32[] with = Look(); Bare(false); Options.Lens = Blur.Off; yield return Shot(name + "_plain"); Bare(true); yield return Wait(3); Color32[] without = Look(); bool[] shape = Shape(a); a.Unseen(true); yield return Wait(3); List<int> l = Inside(shape, without, Look()); a.Unseen(false); Bare(false); Options.Lens = lens; yield return null; Time.timeScale = was; still = false;
                float one = Crisp(without, l), two = Crisp(with, l); if (l.Count < 300 || one < 0.01f) { Note($"{name}: too little of the body to be measured, {l.Count} points"); yield break; } poorest = Mathf.Min(poorest, two / one); Expect(two > one * 0.9f, $"{name} {(a == plain ? "the body" : "the stand-in")} is as sharp as without the lens: {two / one:0.00}, {l.Count} points");
            }
            Time.timeScale = pace; RenderPipelineManager.beginCameraRendering += Measure;
            for (int n = part; n < all.Count; n += of)
            {
                (string kind, Row r) = all[n]; int id = r.I("ID"), reach = r.I("TARGET"); bool magic = kind == "Magic", foe = magic ? id >= 5700 : id < 5501 || id > 5524; List<Fighter> ours = foe ? b.Rules.Enemies : b.Rules.Party, theirs = foe ? b.Rules.Party : b.Rules.Enemies; Fighter me = foe || magic ? ours[n % ours.Count] : ours.FirstOrDefault(x => x.Id == 1001 + (id - 5501) / 6); if (me == null) continue;
                Fighter on = reach == 2 || reach == 4 ? theirs[0] : reach == 1 ? ours.FirstOrDefault(x => x != me) ?? me : me; bool over = false; int taken = 0; t0 = Time.time; worst = at = sum = 0; pictures = soft = seen = lost = other = 0; why = ""; plain = b.BodyOf(me); big = plain.Model.Id + r.S("ANIMATION");
                IEnumerator Go() { yield return b.Try(q => q.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Cast, Actor = me, Target = on, Row = r, Value = magic ? 1 : 0 }), null); over = true; }
                StartCoroutine(Go()); while (!over && Time.time - t0 < 40) if (taken < each && Time.time - t0 > 1.1f * (taken + 1)) yield return Compare($"{id}_{++taken}"); else yield return null; plain = null;
                if (!over) Debug.LogError($"{kind} {id} does not end"); shown++; if (soft > 0) bad++; if (other > 0) stood++; Expect(soft == 0, $"{kind} {id} {r.S("NAME")} by {me.Name}: seen in {seen} of {pictures} pictures ({other} of the stand-in, {lost} of nobody), soft in {soft} ({100f * soft / Mathf.Max(1, seen):0}%), {sum / Mathf.Max(1, seen):0.0} points wide on average, {worst:0.0} at most after {at:0.0} s ({why})");
            }
            RenderPipelineManager.beginCameraRendering -= Measure; Time.timeScale = 1; Note($"{shown} shown, {stood} with a stand-in, {bad} with somebody soft{(poorest < 9 ? $", at worst {poorest:0.00} as sharp as without the lens" : "")}"); Expect(shown > 0, "something was shown"); Finish();
        }
    }
}
