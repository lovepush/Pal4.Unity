// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test of how hair and fur are made: the same strands whatever number of threads work on them, how long it takes, and whether the game stands still meanwhile.

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// Grows the strands of a body again: with one thread, with two, and twice with as many as the game takes.
        IEnumerator Growing(Actor a)
        {
            string id = a.Model.Id; ulong first = 0; float calm = 0; for (int i = 0; i < 60; i++) { yield return null; calm = Mathf.Max(calm, Time.unscaledDeltaTime); } foreach (int hands in (Arg("-hands") ?? "1,2,0,0").Split((char)44).Select(int.Parse))
            {
                StrandGrowth.Hands = hands; Task<StrandGrowth> job = a.Strands.Model.Again(a.Model); var frames = new List<float>(); while (!job.IsCompleted) { yield return null; frames.Add(Time.unscaledDeltaTime * 1000); } StrandGrowth g = job.Result; ulong mark = g.Mark(); frames.Sort(); if (first == 0) first = mark;
                Note($"grow {id} by {(hands == 0 ? "all" : hands.ToString())}: {g.Took:0} ms, {g.Hairs} hair, {g.Furs} fur, {g.Led} led, sparse {100 * g.Bare:0.0}% {100 * g.Gaps:0.0}% {100 * g.FurBare:0.0}%, light {g.Clear:0.000} {g.FurClear:0.000}, mark {mark:x16}; pictures {frames[frames.Count / 2]:0.0} ms, longest {frames[frames.Count - 1]:0.0} ms, before {calm * 1000:0.0} ms{g.Notes}"); Expect(mark == first, $"{id} the same strands by {hands}");
            }
            StrandGrowth.Hands = 0;
        }
        /// All of them at once, as when a party comes into a place.
        IEnumerator GrowingAll(string[] ids)
        {
            var all = new List<Actor>(); foreach (string id in ids) { Actor a = Actor.Create(id, _g.transform, "body" + id); if (a.Strands != null) all.Add(a); } foreach (Actor a in all) while (!a.Strands.Drawn) yield return null; yield return Wait(30);
            float from = Time.realtimeSinceStartup, longest = 0; var jobs = all.Select(a => a.Strands.Model.Again(a.Model)).ToList(); while (jobs.Any(j => !j.IsCompleted)) { yield return null; longest = Mathf.Max(longest, Time.unscaledDeltaTime); } Note($"grow {jobs.Count} at once: {(Time.realtimeSinceStartup - from) * 1000:0} ms, longest picture {longest * 1000:0.0} ms"); Expect(jobs.All(j => j.Result != null), "all have strands"); foreach (Actor a in all) Destroy(a.gameObject); yield return null;
        }
    }
}
