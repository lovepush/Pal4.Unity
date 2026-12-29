// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    /// Movements that a script starts and that go on by themselves: a lift with somebody on it, a door, a thing that grows.
    /// Only the last word counts. Without that, a movement whose story was skipped put the leader back into the air after the story had set them down.
    public sealed class Glides
    {
        sealed class Glide { public Transform T; public Vector3 To; public bool Size, Over; public void End() { if (Over) return; Over = true; if (T == null) return; if (Size) T.localScale = To; else T.position = To; } }
        readonly List<Glide> _on = new List<Glide>(); readonly Func<bool> _skips; public Glides(Func<bool> skips) { _skips = skips; } public int Count => _on.Count;
        /// Everything is at its end at once: whoever skips a story goes on from there.
        public void Land() { if (_on.Count == 0) return; foreach (Glide g in _on) g.End(); _on.Clear(); }
        /// Something else says now where it is.
        public void Stay(Transform t, bool size = false) { for (int i = _on.Count - 1; i >= 0; i--) if (_on[i].Size == size && _on[i].T == t) { _on[i].Over = true; _on.RemoveAt(i); } }
        /// The place they belong to is left.
        public void Drop() { foreach (Glide g in _on) g.Over = true; _on.Clear(); }
        public IEnumerator Go(Transform t, Vector3 to, bool size, float seconds, Action done)
        {
            Stay(t, size); var g = new Glide { T = t, To = to, Size = size }; _on.Add(g); Vector3 from = size ? t.localScale : t.position;
            for (float k = 0; !g.Over && t != null && k < 1 && !_skips(); k += Time.deltaTime / Mathf.Max(0.01f, seconds)) { Vector3 at = Vector3.Lerp(from, to, k); if (size) t.localScale = at; else t.position = at; yield return null; }
            if (!g.Over) { g.End(); _on.Remove(g); } done();
        }
    }
}
