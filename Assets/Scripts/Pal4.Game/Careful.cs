// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    /// Unity ends a coroutine that throws without a word to whoever waits for it, and a loading screen would stay for ever. This one takes the steps itself, also those of the enumerators inside, and tells.
    internal static class Careful
    {
        /* for the tests: what throws, once, after how many times that it went well; and what never comes to its end */ internal static string Fault, Stuck; internal static int After;
        internal static void Trip(string what) { if (Fault != what || After-- > 0) return; Fault = null; throw new InvalidOperationException("made for the test: " + what); }
        public static IEnumerator Run(string what, IEnumerator e, Action<Exception> failed)
        {
            var deep = new Stack<IEnumerator>(); deep.Push(e);
            while (deep.Count > 0)
            {
                object now = null; Exception wrong = null; bool more = false; try { Trip(what); more = deep.Peek().MoveNext(); if (more) now = deep.Peek().Current; } catch (Exception x) { wrong = x; }
                if (wrong != null) { while (deep.Count > 0) try { (deep.Pop() as IDisposable)?.Dispose(); } catch (Exception x) { Debug.LogException(x); } failed(wrong); yield break; }
                if (!more) { deep.Pop(); continue; } if (now is IEnumerator inner && !(now is CustomYieldInstruction)) { deep.Push(inner); continue; } yield return now;
            }
            while (Stuck == what) yield return null;
        }
    }
}
