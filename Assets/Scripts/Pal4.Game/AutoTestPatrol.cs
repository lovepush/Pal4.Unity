// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// End-to-end test of original NPC autonomous patrol (path walking, random wander,
// idle animations, floor snapping, and dialogue giNpcPauseBeh / giNpcResumeBeh).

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
        /// -patrol Q02/Q02,Q03/Q03S,Q05/Q05 [-progress 20100]
        IEnumerator PatrolTest()
        {
            string list = Arg("-patrol");
            if (string.IsNullOrEmpty(list) || list == "1") list = "Q02/Q02,Q03/Q03S,Q05/Q05";
            int progress = int.Parse(Arg("-progress") ?? "20100");
            bool first = true;
            foreach (string entry in list.Split(','))
            {
                string sceneSpec = entry.Trim(); if (sceneSpec.Length == 0) continue;
                if (first) { yield return Ready(sceneSpec, progress); first = false; }
                else { string[] p = sceneSpec.Split('/'); yield return Fresh(p[0], p[1], progress); }
                _g.Safe = 1000;
                SceneView s = _g.Scene;
                var patrols = s.Npcs.Where(v => v.Patrol != null && v.Visible && v.Actor != null).ToList();
                Note($"patrol scene {sceneSpec}: totalNpcs={s.Npcs.Count}, patrolNpcs={patrols.Count}");
                Expect(s.PatrolWorld != null && patrols.Count > 0, $"{sceneSpec} has active patrol NPCs");
                if (patrols.Count == 0) continue;

                var startPos = patrols.ToDictionary(v => v.Name, v => v.Actor.transform.position);
                var sawWalk = new HashSet<string>();
                var sawIdleAct = new HashSet<string>();
                // Frame a representative patrolling NPC (prefer one with walk/path)
                SceneNpcView focus = patrols.FirstOrDefault(v => v.Name == "4084" || v.Name == "4037" || v.Name == "4006") ?? patrols[0];
                Vector3 focusHome = focus.Actor.transform.position;
                Vector3 eye = focusHome + new Vector3(140, 110, -180);
                _g.Rig.Fix(eye, focusHome + Vector3.up * 35);
                yield return Wait(4);
                string tag = sceneSpec.Replace('/', '_');
                yield return Shot($"{tag}_t0_{focus.Name}");

                // Advance ~35 seconds of game time at 3x scale so waitTime<=20s patrols all trigger and walk
                Time.timeScale = 3f;
                float elapsed = 0;
                bool shotMid = false;
                while (elapsed < 35f)
                {
                    elapsed += Time.deltaTime;
                    foreach (SceneNpcView v in patrols)
                    {
                        string act = v.Actor.Action;
                        if (act == "C02" || act == "C03" || act == "Z02") sawWalk.Add(v.Name);
                        if (act == "C13") sawIdleAct.Add(v.Name);
                    }
                    if (!shotMid && elapsed >= 15f)
                    {
                        shotMid = true;
                        _g.Rig.Fix(eye, focus.Actor.transform.position + Vector3.up * 35);
                        yield return Shot($"{tag}_t15_{focus.Name}");
                    }
                    yield return null;
                }
                Time.timeScale = 1f;
                _g.Rig.Fix(eye, focus.Actor.transform.position + Vector3.up * 35);
                yield return Wait(2);
                yield return Shot($"{tag}_t35_{focus.Name}");

                int moved = 0, animOnly = 0;
                foreach (SceneNpcView v in patrols)
                {
                    NpcBehaviorGroup g = NpcBehaviorGroup.Parse(v.Data.Behavior);
                    bool onlyAnim = g != null && g.Choices.All(c => c.ClassId == 2);
                    Vector3 now = v.Actor.transform.position;
                    float dist = Vector3.Distance(startPos[v.Name], now);
                    if (onlyAnim)
                    {
                        animOnly++;
                        Note($"  {v.Name} (anim): started={v.Patrol.Started} saved={v.Patrol.Saved} act={v.Actor.Action} c13={sawIdleAct.Contains(v.Name)}");
                    }
                    else
                    {
                        if (dist > 5f) moved++;
                        Note($"  {v.Name}: dist={dist:0.0} started={v.Patrol.Started} saved={v.Patrol.Saved} walkAct={sawWalk.Contains(v.Name)} act={v.Actor.Action}");
                    }
                    Expect(!float.IsNaN(now.x) && !float.IsNaN(now.y) && !float.IsNaN(now.z), $"{sceneSpec}:{v.Name} finite position");
                }
                int expectedMovers = patrols.Count - animOnly;
                Expect(moved >= Mathf.Max(1, expectedMovers / 2), $"{sceneSpec} patrolling NPCs moved: {moved}/{expectedMovers}");
                if (animOnly > 0)
                {
                    Expect(patrols.Any(v => v.Patrol.Started > 0 && sawIdleAct.Contains(v.Name)), $"{sceneSpec} anim-only NPCs played C13");
                    SceneNpcView animNpc = patrols.FirstOrDefault(v => sawIdleAct.Contains(v.Name));
                    if (animNpc != null)
                    {
                        Vector3 ap = animNpc.Actor.transform.position;
                        _g.Rig.Fix(ap + new Vector3(140, 95, -160), ap + Vector3.up * 35);
                        yield return Wait(2);
                        yield return Shot($"{tag}_anim_{animNpc.Name}");
                    }
                }

                // Dialogue giNpcPauseBeh / giNpcResumeBeh + Hide/Show test in Q02/Q02
                if (sceneSpec.Equals("Q02/Q02", StringComparison.OrdinalIgnoreCase))
                {
                    SceneNpcView talker = s.Npc("4084") ?? patrols.FirstOrDefault(v => v.Talk && v.Data.Script.Length > 0);
                    Expect(talker != null && talker.Patrol != null, "Q02 talkable patrol NPC exists");
                    Vector3 tp = talker.Actor.transform.position;
                    _g.PlaceLeader(tp + new Vector3(45, 0, 0));
                    _g.Rig.Fix(tp + new Vector3(110, 85, -130), tp + Vector3.up * 35);
                    Expect(_g.Scripts.Push(s.World, talker.Data.Script), "push talk script " + talker.Data.Script);
                    float until = Time.realtimeSinceStartup + 15f;
                    while (!_g.Ui.DialogOpen && _g.Scripts.Busy && Time.realtimeSinceStartup < until) yield return null;
                    Expect(_g.Ui.DialogOpen, "dialogue opened with patrolling NPC " + talker.Name);
                    Expect(!talker.Patrol.Enabled && talker.Patrol.ActiveKind < 0, $"giNpcPauseBeh paused {talker.Name}: enabled={talker.Patrol.Enabled}, kind={talker.Patrol.ActiveKind}");
                    Vector3 pausedAt = talker.Actor.transform.position;
                    yield return Shot("Q02_talk_paused_" + talker.Name);
                    yield return new WaitForSecondsRealtime(0.4f);
                    Expect(Vector3.Distance(pausedAt, talker.Actor.transform.position) < 0.5f, "paused NPC stayed still during talk");
                    // Advance through all dialogue lines until script finishes
                    until = Time.realtimeSinceStartup + 20f;
                    while (_g.Scripts.Busy && Time.realtimeSinceStartup < until)
                    {
                        if (_g.Ui.DialogOpen) { if (!_g.Ui.TextComplete) _g.Ui.CompleteText(); else _g.NextLine(); }
                        yield return Wait(3);
                    }
                    Expect(!_g.Scripts.Busy, "dialogue script finished");
                    Expect(talker.Patrol.Enabled, $"giNpcResumeBeh resumed {talker.Name}");
                    int startedAfterTalk = talker.Patrol.Started;
                    Time.timeScale = 3f;
                    float waitResume = 0;
                    while (waitResume < 15f && talker.Patrol.Started == startedAfterTalk) { waitResume += Time.deltaTime; yield return null; }
                    Time.timeScale = 1f;
                    Expect(talker.Patrol.Started > startedAfterTalk, $"resumed NPC {talker.Name} started patrolling again");
                    yield return Shot("Q02_talk_resumed_" + talker.Name);

                    // Hide and re-show NPC: patrol must suspend while hidden and resume automatically when shown again
                    s.SetNpc(talker.Name, false);
                    Expect(talker.Patrol.ActiveKind < 0 && talker.Patrol.Enabled, "hidden NPC suspended active helper");
                    s.SetNpc(talker.Name, true);
                    int startedAfterShow = talker.Patrol.Started;
                    Time.timeScale = 3f;
                    float waitShow = 0;
                    while (waitShow < 15f && talker.Patrol.Started == startedAfterShow) { waitShow += Time.deltaTime; yield return null; }
                    Time.timeScale = 1f;
                    Expect(talker.Patrol.Started > startedAfterShow, $"re-shown NPC {talker.Name} resumed patrolling");
                }
            }
            Finish();
        }
    }
}
