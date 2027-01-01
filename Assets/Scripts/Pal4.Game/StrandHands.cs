// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Many hands grow the hair. What comes out must not depend on how many there are, or who is the first: each strand has dice of its own, and what is added together is added in order.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Random = System.Random;
using Rank = System.Threading.ThreadPriority;

namespace Pal4.Game
{
    public sealed partial class StrandGrowth
    {
        /// How many threads work on it (0: as many as the game can spare). Tests only.
        internal static int Hands;
        static int Many => Hands > 0 ? Hands : Mathf.Clamp(Environment.ProcessorCount - 3, 2, 14); /* where hair and fur grow at the same time each has a part of them: more threads than the machine has hold up a picture */ [ThreadStatic] static int _some;
        /// Shares work out among threads. They come after the game itself, whose pictures go on meanwhile.
        static void Share(int n, Action<int> one)
        {
            int many = _some > 0 ? _some : Many; if (many == 1 || n < 2) { for (int i = 0; i < n; i++) one(i); return; }
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = many }, () => { Thread t = Thread.CurrentThread; Rank was = t.Priority; t.Priority = Rank.BelowNormal; return was; }, (i, _, was) => { one(i); return was; }, was => Thread.CurrentThread.Priority = was);
        }
        sealed class Dice : Random
        {
            ulong _s; [ThreadStatic] static Dice _own;
            /// Those of one strand. The same for the same two numbers; good until the next call on this thread.
            public static Dice Of(int seed, int which) { Dice d = _own ??= new Dice(); d._s = (ulong)(uint)seed << 32 ^ (ulong)which * 0x9E3779B97F4A7C15; d.Roll(); return d; }
            ulong Roll() { ulong z = _s += 0x9E3779B97F4A7C15; z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9; z = (z ^ z >> 27) * 0x94D049BB133111EB; return z ^ z >> 31; }
            protected override double Sample() => (Roll() >> 11) * (1.0 / (1ul << 53)); public override double NextDouble() => Sample(); public override int Next(int most) => (int)(Sample() * most);
        }
        /// Tries until there are as many as wanted. Those that would be hidden all the way count, but are left out.
        static void Until(List<Strand> to, float want, int tries, int seed, Func<Random, Strand> one)
        {
            var got = new Strand[4096]; int had = 0; for (int tried = 0; tried < tries && had < want;) { int from = tried, n = Mathf.Min(tries - tried, tried == 0 ? 1024 : Mathf.Clamp((int)((want - had) * 1.1f * tried / Mathf.Max(1, had)), 64, got.Length)); Share(n, i => got[i] = one(Dice.Of(seed, from + i))); for (int i = 0; i < n && had < want; i++) { if (got[i] == null) continue; had++; if (got[i] != Hidden) to.Add(got[i]); } tried += n; }
        }
        /// How long each part took (tests).
        internal string Notes = ""; System.Diagnostics.Stopwatch _clock; double _then; void Lap(string what) { double now = _clock.Elapsed.TotalMilliseconds; lock (_clock) Notes += $" | {what} {now - _then:0}"; _then = now; }
    }
}
