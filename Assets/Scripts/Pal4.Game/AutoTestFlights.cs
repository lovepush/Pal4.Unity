// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Unattended test: somebody of a story who flies.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        sealed class Flown { public string Name; public Actor Who; public Vector3 From, To, At; public float Began, Took = -1, Off, Sank, Slip; public int Call, Steps; public bool Over; public string Act; }
        readonly List<Flown> _trips = new List<Flown>();
        /// What the script asks for, read from the trace and not from the figure, so that it is measured against the data of the game.
        void FlightAsked(string m, string stack, LogType t)
        {
            const string call = "[call] giNPCFlyTo("; if (!m.StartsWith(call, StringComparison.Ordinal)) return; string[] q = m.Substring(call.Length).TrimEnd(")"[0]).Split(", "); Actor a = _g.Scene?.Npc(q[0])?.Actor; if (a == null) { Debug.LogError("nobody flies: " + q[0]); return; }
            float F(int i) => float.Parse(q[i], CultureInfo.CurrentCulture); foreach (Flown o in _trips) if (o.Who == a) o.Over = true; _trips.Add(new Flown { Name = q[0], Who = a, From = a.transform.position, To = Space.V(F(1), F(2), F(3)), Began = Time.time, Call = Time.frameCount });
        }
        IEnumerator FlightEye()
        {
            while (true)
            {
                foreach (Flown o in _trips)
                {
                    if (o.Over || o.Who == null || !o.Who.Visible) continue; Vector3 p = o.Who.transform.position;
                    if (o.Took < 0) { /* every whole frame goes as far as the pace says, however long the computer took for it */ if (Time.frameCount > o.Call && o.Who.Moving) { o.Steps++; o.Slip = Mathf.Max(o.Slip, Mathf.Abs((p - o.At).magnitude - 69 * Time.deltaTime)); } o.At = p; Vector3 way = o.To - o.From; float k = Mathf.Clamp01(Vector3.Dot(p - o.From, way) / Mathf.Max(0.01f, way.sqrMagnitude)); o.Off = Mathf.Max(o.Off, (o.From + way * k - p).magnitude); o.Act = o.Who.Action; if (!o.Who.Moving) o.Took = Time.time - o.Began; }
                    else if (new Vector2(p.x - o.To.x, p.z - o.To.z).magnitude > 1) o.Over = true; /* put elsewhere by the story */ else o.Sank = Mathf.Max(o.Sank, Mathf.Abs(p.y - o.To.y));
                }
                yield return null;
            }
        }
        /// -flights M09/3 -entry func3001 -progress 70500 [-shared 13:1] [-count 7] [-skip 1] [-seconds 90]: does everybody fly straight to the points of the script, at the pace of the original, and stay up there?
        IEnumerator FlightsTest()
        {
            yield return Ready(Arg("-flights"), int.Parse(Arg("-progress") ?? "70500")); foreach (string s in (Arg("-shared") ?? "").Split(",")) if (s.Contains(":")) { string[] q = s.Split(":"); _g.State.Shared[int.Parse(q[0])] = int.Parse(q[1]); }
            string entry = Arg("-entry") ?? "func3001"; bool skip = Arg("-skip") != null; float end = Time.realtimeSinceStartup + float.Parse(Arg("-seconds") ?? "90"); _g.Trace = true; Application.logMessageReceived += FlightAsked; Coroutine eye = _g.StartCoroutine(FlightEye()); if (!_g.Scripts.Push(_g.Scene.World, entry)) Debug.LogError("no script " + entry); yield return null; if (skip) _g.Story.Skip(); int idle = 0, seen = 0;
            while (Time.realtimeSinceStartup < end && idle < 5)
            {
                /* in the air at the real pace: more frames to look at */ if (!skip) Time.timeScale = _trips.Any(o => o.Took < 0 && !o.Over) ? 1 : 4; if (_trips.Count > seen && (_trips[seen].Took >= 0 || _trips[seen].Over)) { seen++; if (!skip) { Time.timeScale = 1; yield return new WaitForSeconds(0.3f); yield return Shot("flight" + seen); } }
                if (!_g.Movie.Finished) _g.Movie.Close(); else if (_g.Ui.DialogOpen && !skip) { _g.Ui.CompleteText(); _dialogs++; _g.Ui.CloseTalk(); _g.Sound.StopVoice(); } else if (_g.Ui.MenuOpen) _g.Ui.Confirm(); idle = _g.Loading || _g.Scripts.Busy ? 0 : idle + 1; yield return null;
            }
            Time.timeScale = 1; _g.Trace = false; Application.logMessageReceived -= FlightAsked; _g.StopCoroutine(eye); Expect(!_g.Scripts.Busy, "the story is over " + _g.Scripts.Where); int want = int.Parse(Arg("-count") ?? "1"); Expect(_trips.Count == want, $"{_trips.Count} flights, meant {want}");
            foreach (Flown o in _trips) { float far = (o.To - o.From).magnitude, meant = far / 69; string s = $"{o.Name}: height {o.From.y:0.0} -> {o.To.y:0.0}, way {far:0}, {o.Took:0.00} s, meant {meant:0.00}, {o.Steps} frames, off the pace {o.Slip:0.00}, {o.Act}, off the line {o.Off:0.00}, sank {o.Sank:0.00}"; bool ok = o.Took >= 0 && o.Off < 0.5f && o.Sank < 0.1f && o.Act == "C02"; ok &= o.Slip < 0.1f && (skip || o.Steps > 0); Expect(ok, s); }
            Finish();
        }
    }
}
