// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended look at what a picture costs: for the telephones above all.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -load Q02/Q02,M02/1 [-ground M02A] [-brief] [-weigh] -onscreen: the time of a frame at the title, in every place and in a fight, with the settings in use and with each part off.
        IEnumerator LoadTest()
        {
            var asset = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; Visuals see = Visuals.Instance; var times = new FrameTiming[1]; bool brief = Array.IndexOf(Environment.GetCommandLineArgs(), "-brief") >= 0;
            Note($"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}, {Screen.currentResolution.refreshRateRatio.value:0} Hz, scale {asset.renderScale:0.00}, msaa {asset.msaaSampleCount}, {see.State}");
            IEnumerator Take(string what)
            {
                Application.targetFrameRate = 1000; QualitySettings.vSyncCount = 0; yield return new WaitForSecondsRealtime(0.7f); double cpu = 0, gpu = 0, main = 0; int n = 0, c0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; long made = 0;
                while (Time.realtimeSinceStartup - t0 < 1.2f) { FrameTimingManager.CaptureFrameTimings(); yield return null; if (FrameTimingManager.GetLatestTimings(1, times) > 0) { cpu += times[0].cpuFrameTime; gpu += times[0].gpuFrameTime; main += times[0].cpuMainThreadFrameTime + times[0].cpuRenderThreadFrameTime * 0; made += (long)(times[0].cpuRenderThreadFrameTime * 1000); n++; } }
                float ms = (Time.realtimeSinceStartup - t0) * 1000 / Mathf.Max(1, Time.frameCount - c0); if (n == 0) n = 1; Note($"load {what}: frame {ms:0.0} ms, gpu {gpu / n:0.0}, main {main / n:0.0}, render {made / 1000.0 / n:0.0}");
            }
            /* a graphics chip slows down when it has little to do, so that the time of one frame tells nothing: the scene is drawn several times more, and what one of these costs is counted */
            /* neither packs of the player nor those of the program */ bool hairs = Options.Hair, clothes = Options.Attire; void Bare(bool bare) { Packs.Master = !bare; Packs.Scenery = !bare; Options.Hair = hairs && !bare; Options.Attire = clothes && !bare; }
            IEnumerator Weigh(string what)
            {
                Application.targetFrameRate = 1000; QualitySettings.vSyncCount = 0; int few = 2; for (; few < 64; few *= 2) { for (int i = 0; i < 6; i++) { for (int j = 0; j < few; j++) see.Eye.Render(); yield return null; } float t = Time.realtimeSinceStartup; for (int i = 0; i < 5; i++) { for (int j = 0; j < few; j++) see.Eye.Render(); yield return null; } if (Time.realtimeSinceStartup - t > 5 * 0.019f) break; } var cost = new double[2]; var chip = new double[2]; for (int k = 0; k < 2; k++)
                {
                    int more = few * (k + 1), n = 0; for (int i = 0; i < 8; i++) { for (int j = 0; j < more; j++) see.Eye.Render(); yield return null; }
                    int c0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 0.9f) { for (int j = 0; j < more; j++) see.Eye.Render(); FrameTimingManager.CaptureFrameTimings(); yield return null; if (FrameTimingManager.GetLatestTimings(1, times) > 0) { chip[k] += times[0].gpuFrameTime; n++; } } cost[k] = (Time.realtimeSinceStartup - t0) * 1000 / Mathf.Max(1, Time.frameCount - c0); chip[k] /= Mathf.Max(1, n);
                }
                Note($"weigh {what}: {(cost[1] - cost[0]) / few:0.00} ms, chip {(chip[1] - chip[0]) / few:0.00} ms, {few} times");
            }
            IEnumerator Weights(string where)
            {
                int msaa = asset.msaaSampleCount; float scale = asset.renderScale; yield return Weigh(where + " as it is"); bool thrift = Visuals.Thrifty; Visuals.Thrift(!thrift); yield return Weigh(where + (thrift ? " with everything fine" : " thrifty")); Visuals.Thrift(thrift); foreach (int m in new[] { 1, 4 }) { asset.msaaSampleCount = m; yield return Weigh($"{where} msaa {m}"); } asset.msaaSampleCount = msaa; asset.renderScale = 0.7f; yield return Weigh(where + " scale 0.7"); asset.renderScale = scale;
                Bare(true); see.Changed(false); yield return new WaitForSecondsRealtime(0.3f); yield return Weigh(where + " no packs"); Bare(false); see.Changed(false); yield return new WaitForSecondsRealtime(0.5f);
                foreach (string id in Packs.All.Where(p => p.On && Packs.Wants(p)).Select(p => p.Id).ToArray()) { if (!id.StartsWith("base-") || Arg("-of") != null && !Arg("-of").Split(',').Contains(id)) continue; Packs.Turn(Packs.All.Find(p => p.Is(id)), false); see.Changed(false); yield return new WaitForSecondsRealtime(0.3f); yield return Weigh($"{where} without {id}"); Packs.Turn(Packs.All.Find(p => p.Is(id)), true); } see.Changed(false); yield return new WaitForSecondsRealtime(0.5f); yield return Weigh(where + " as it is again");
            }
            IEnumerator Parts(string where)
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-weigh") >= 0) { yield return Weights(where); yield break; }
                yield return Take(where + " as it is"); yield return Shot("load_" + where.Replace('/', '_')); Visuals.Pace(); yield return new WaitForSecondsRealtime(1.5f); int c = Time.frameCount; float t = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(1); Note($"load {where} as played: {(Time.frameCount - c) / (Time.realtimeSinceStartup - t):0} frames a second"); if (brief) yield break;
                int msaa = asset.msaaSampleCount; float scale = asset.renderScale; foreach (int m in new[] { 1, 2 }) { asset.msaaSampleCount = m; yield return Take($"{where} msaa {m}"); } asset.msaaSampleCount = msaa;
                foreach (float s in new[] { 0.8f, 0.65f, 0.5f }) { asset.renderScale = s; yield return Take($"{where} scale {s:0.00}"); } asset.renderScale = scale;
                Options.Enhanced = false; see.Changed(false); yield return Take(where + " original look"); Options.Enhanced = true; see.Changed(false);
                Bare(true); see.Changed(false); yield return Take(where + " no packs"); Bare(false); see.Changed(false); yield return new WaitForSecondsRealtime(0.5f);
                foreach (string id in Packs.All.Where(p => p.On && Packs.Wants(p)).Select(p => p.Id).ToArray()) { Packs.Turn(Packs.All.Find(p => p.Is(id)), false); see.Changed(false); yield return Take($"{where} without {id}"); Packs.Turn(Packs.All.Find(p => p.Is(id)), true); } see.Changed(false); yield return Take(where + " as it is again");
            }
            /* -paces: which wish for a pace gives which */
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-paces") >= 0)
            {
                yield return new WaitForSecondsRealtime(2); IEnumerator Pace(string what) { yield return new WaitForSecondsRealtime(1.5f); int c = Time.frameCount; float t = Time.realtimeSinceStartup, longest = 0; while (Time.realtimeSinceStartup - t < 1.5f) { yield return null; longest = Mathf.Max(longest, Time.unscaledDeltaTime); } Note($"pace {what}: {(Time.frameCount - c) / (Time.realtimeSinceStartup - t):0.0} a second, longest {longest * 1000:0} ms, screen {Screen.currentResolution.refreshRateRatio.value:0}"); }
                foreach (var (sync, rate) in new[] { (0, 60), (0, 61), (0, 72), (0, 90), (0, 120), (0, -1), (1, -1), (2, -1), (1, 60), (0, 45), (0, 30) }) { QualitySettings.vSyncCount = sync; Application.targetFrameRate = rate; yield return Pace($"sync {sync} rate {rate}"); }
                Screen.SetResolution(Screen.width, Screen.height, FullScreenMode.FullScreenWindow, new RefreshRate { numerator = 60, denominator = 1 }); QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; yield return Pace("screen 60, rate 60"); QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; yield return Pace("screen 60, sync 1"); Finish(); yield break;
            }
            yield return new WaitForSecondsRealtime(2); if (_g.Ui.TitleOpen && Array.IndexOf(Environment.GetCommandLineArgs(), "-weigh") < 0) yield return Parts("title"); bool first = true;
            foreach (string place in Arg("-load").Split(',')) { if (first) yield return Ready(place, int.Parse(Arg("-progress") ?? "80100")); else { string[] at = place.Split('/'); yield return Fresh(at[0], at[1], int.Parse(Arg("-progress") ?? "80100")); } first = false; yield return new WaitForSecondsRealtime(3); yield return Parts(place); }
            foreach (string stage in (Arg("-ground") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var s = new BattleSetup { Stage = stage, First = 1, CanLose = true }; s.Monsters.Add(2500); s.Monsters.Add(2501); _g.Fight(s, r => { }); float lim = Time.realtimeSinceStartup + 25; while (_g.Battle != null && !_g.Battle.Ready && Time.realtimeSinceStartup < lim) yield return null; BattleView b = _g.Battle; if (b == null) { Debug.LogError("no fight on " + stage); continue; }
                while (b.Waiting != "command" && Time.realtimeSinceStartup < lim) { _g.AutoConfirm = b.Waiting.Length == 0; yield return null; } _g.AutoConfirm = false; yield return new WaitForSecondsRealtime(3); yield return Parts("fight " + stage); break;
            }
            Visuals.Pace(); Finish();
        }
    }
}
