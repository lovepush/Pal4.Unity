// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System.Collections.Generic;
using UnityEngine;

namespace Pal4.Game
{
    /// Who walks out of the picture of a story and is not needed any more. The original picture is 4:3: there somebody waits unseen beside it until the story takes them away. A wider picture showed them standing at its edge, so they fade there and are back at once when a shot looks at them.
    [DefaultExecutionOrder(1000)]
    public sealed class Wings : MonoBehaviour
    {
        sealed class One { public Actor Who; public float Gone; public bool Out; }
        readonly List<One> _all = new List<One>(); public Main G; public int Hidden { get { int n = 0; foreach (One o in _all) if (o.Out) n++; return n; } }
        public void Watch(Actor a) { if (a == null) return; Back(a); _all.Add(new One { Who = a }); }
        /// Seen again, whatever was.
        public void Back(Actor a) { for (int i = _all.Count - 1; i >= 0; i--) if (_all[i].Who == a) { Show(_all[i]); _all.RemoveAt(i); } }
        static void Show(One o) { if (o.Out && o.Who != null) { o.Who.Unseen(false); o.Who.SetAlpha(1); } o.Out = false; o.Gone = 0; }
        /// Where somebody is in the original picture: -1 and 1 are its edges. Half is half of their own width there.
        public static float Across(Camera c, Actor a, out float half) { half = 0; Vector3 p = c.transform.InverseTransformPoint(a.transform.position + Vector3.up * a.Height * 0.5f); if (p.z < 5) return 99; float wide = p.z * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Min(4f / 3f, c.aspect); half = Mathf.Max(15, a.Radius) / wide; return p.x / wide; }
        void LateUpdate()
        {
            if (_all.Count == 0) return; bool over = G == null || !G.Scripts.Busy || G.Loading; Camera c = over ? null : G.Rig.Camera; for (int i = _all.Count - 1; i >= 0; i--)
            {
                One o = _all[i]; if (over || o.Who == null || !o.Who.Visible) { Show(o); _all.RemoveAt(i); continue; } if (o.Who.Moving) continue; float at = Across(c, o.Who, out float half); if (Mathf.Abs(at) - half < 1) { Show(o); continue; }
                o.Out = true; o.Gone = Mathf.Min(1, o.Gone + Time.deltaTime / 0.5f); if (o.Gone < 1) o.Who.SetAlpha(1 - o.Gone); else o.Who.Unseen(true);
            }
        }
    }
}
