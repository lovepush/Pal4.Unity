// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended look at the grounds of the battles.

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
        /// -stages M01,M02A [-views usual,sky,far] [-packs base-wind,base-clouds]: every ground of a battle with a fight on it: pictures with and without the packs, what moves, what it costs.
        IEnumerator StagesTest()
        {
            yield return Ready(Arg("-at") ?? "M02/1", 80100); Visuals see = Visuals.Instance; string[] packs = (Arg("-packs") ?? "").Split(',').Where(x => x.Length > 0).ToArray(), views = (Arg("-views") ?? "usual,sky").Split(',');
            Color32[] Look() { RenderTexture old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); var c = t.GetPixels32(); Destroy(t); RenderTexture.active = old; return c; } float Apart(Color32[] a, Color32[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (Far(a[i], b[i])) n++; return 100f * n / a.Length; }
            void Turn(bool on) { foreach (string id in packs) { Pack p = Packs.All.Find(x => x.Is(id)); if (p != null) Packs.Turn(p, on); } see.Changed(false); }
            foreach (string stage in Arg("-stages").Split(','))
            {
                var s = new BattleSetup { Stage = stage, First = 1, CanLose = true }; s.Monsters.Add(2500); _g.Fight(s, r => { }); float lim = Time.realtimeSinceStartup + 20; while (_g.Battle != null && !_g.Battle.Ready && Time.realtimeSinceStartup < lim) yield return null; BattleView b = _g.Battle; if (b == null || b.Ground == null) { Debug.LogError("no fight on " + stage); continue; } while (b.Waiting != "command" && Time.realtimeSinceStartup < lim) { _g.AutoConfirm = b.Waiting.Length == 0; yield return null; } _g.AutoConfirm = false; /* the first shot of a fight lasts longer than the first order */ while (EffectView.Cameras > 1 && Time.realtimeSinceStartup < lim) yield return null; yield return Wait(10);
                SceneView g = b.Ground; if (Arg("-tell") != null) foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true)) if (r.transform.parent != null && r.transform.parent.parent == g.transform && r.bounds.size.magnitude > 900) Note($"  {stage} {r.transform.parent.name}/{r.name} {r.bounds.min:0} {r.bounds.max:0} queue {r.sharedMaterial?.renderQueue}"); Vector3 foe = b.BodyOf(b.Rules.Enemies[0]).transform.position, us = b.BodyOf(b.Rules.Party[0]).transform.position, mid = (foe + us) / 2, way = (foe - us); way.y = 0; way.Normalize();
                foreach (string view in views)
                {
                    b.Seen = view == "sky" ? (us - way * 260 + Vector3.up * 70, foe + Vector3.up * 260) : view == "back" ? (foe + way * 200 + Vector3.up * 90, us + Vector3.up * 150) : view == "side" ? (mid + new Vector3(way.z, 0, -way.x) * 520 + Vector3.up * 120, mid + Vector3.up * 140) : ((Vector3, Vector3)?)null; EffectView.Blind = b.Seen != null; Hidden(true); yield return Wait(4); if (packs.Length > 0) { Turn(false); yield return Wait(6); yield return Shot($"{stage}_{view}_off"); } Turn(true); yield return Wait(12); for (float t = 0; t < 2 && g.Clouds != null && !g.Clouds.On && packs.Contains("base-clouds"); t += Time.unscaledDeltaTime) yield return null; yield return Wait(14); if (Arg("-lenses") != null) { Options.Lens = Blur.Full; yield return new WaitForSecondsRealtime(1); yield return Shot($"{stage}_{view}_lens"); Options.Lens = Blur.Off; yield return Wait(4); } yield return Shot($"{stage}_{view}"); if (Arg("-tell") != null) foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)) if (r.bounds.size.magnitude > 3500) Note($"  then {stage} {r.transform.parent?.parent?.name}/{r.transform.parent?.name}/{r.name} {r.bounds.size:0} on {r.enabled && r.gameObject.activeInHierarchy} layer {r.gameObject.layer} {r.sharedMaterial?.name} {r.sharedMaterial?.shader.name} {r.sharedMaterial?.GetTexture("_MainTex")?.name} queue {r.sharedMaterial?.renderQueue} z {r.sharedMaterial?.GetFloat("_ZWrite")}"); if (Arg("-move") == null) continue; Color32[] a = Look(); yield return new WaitForSecondsRealtime(0.8f); Note($"{stage} {view}: {Apart(a, Look()):0.00}% moves"); yield return Shot($"{stage}_{view}_later");
                }
                if (g.Wind != null) Note($"{stage}: wind {g.Wind.Blows}, {g.Wind.Moving} triangles");
                /* -list BtnStunt: the list of an order */ if (Arg("-list") is string order) { b.Seen = null; Hidden(false); foreach (Fighter f in b.Rules.Party) f.Rage = 1000; float to = Time.realtimeSinceStartup + 5; while (!b.Order(order) && Time.realtimeSinceStartup < to) yield return null; yield return Wait(20); yield return Shot($"{stage}_{order}"); }
                if (Arg("-cost") != null) { b.Seen = null; Application.targetFrameRate = 1000; QualitySettings.vSyncCount = 0; _still = true; var cost = new float[2]; for (int turn = 0; turn < 6; turn++) { int k = turn % 2; Turn(k == 1); yield return new WaitForSecondsRealtime(0.3f); int frames = Time.frameCount; float from = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(0.8f); cost[k] += (Time.realtimeSinceStartup - from) * 1000 / 3 / Mathf.Max(1, Time.frameCount - frames); } _still = false; Visuals.Pace(); Note($"pace {stage}: without {cost[0]:0.00} ms, with {cost[1]:0.00} ms"); Turn(true); }
                Hidden(false); EffectView.Blind = false; b.Seen = null; foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; if (!b.Auto) b.ToggleAuto(); Time.timeScale = 8; lim = Time.realtimeSinceStartup + 15; while (_g.Battle != null && Time.realtimeSinceStartup < lim) { if (b.Waiting.Length > 0 && b.Waiting != "command") _g.AutoConfirm = true; yield return null; } Time.timeScale = 1; _g.AutoConfirm = false; yield return Wait(5);
            }
            Finish();
        }
    }
}
