// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        static string From(string name) => Path.Combine(Arg("-from"), name); static string Url(string f) => new Uri(Path.GetFullPath(f)).AbsoluteUri; string Shown() => string.Join(" ", _g.Ui.GetComponentsInChildren<Text>().Select(t => t.text));
        /// Everything comes from a folder: list.json, the signed list, the ZIP, key.txt, and the words for the programs that follow.
        static void Staging() { Updates.Cache = Arg("-cache"); Updates.Key = File.ReadAllText(From("key.txt")).Trim(); Updates.Address = (by, feed) => Url(From("list.json")); Updates.Route = u => Url(From(u.Substring(u.LastIndexOf('/') + 1))); if (File.Exists(From("words.txt"))) { Updates.Words = File.ReadAllText(From("words.txt")); Updates.More = File.ReadAllText(From("more.txt")); } }
        /// A real update of a copy of the program. -update whole: the player agrees. auto: without a question, the second start installs. done, undone: the program that is started at the end.
        static bool _staged; static bool Staged() { string how = Arg("-update"); if (how != "whole" && how != "auto" && how != "done" && how != "undone") return false; if (_staged) return true; _staged = true; Staging(); if (how != "done") Updates.Own = "1.0 Alpha"; if (how == "auto") Options.UpdateAuto = true; return true; }
        IEnumerator FetchTest()
        {
            IEnumerator Until(Func<bool> f, float s) { float end = Time.realtimeSinceStartup + s; while (!f() && Time.realtimeSinceStartup < end) yield return null; } IEnumerator Choose(int n) { _g.Ui.Highlight(n); _g.Ui.Confirm(); yield return Wait(4); } string how = Arg("-update");
            if (how == "whole") { yield return Until(() => Shown().Contains("立即更新"), 40); Expect(Shown().Contains("立即更新"), "offered"); yield return Choose(0); yield return new WaitForSecondsRealtime(90); Expect(false, "the program should have left: " + Updates.Work + " " + Updates.Problem); Finish(); yield break; }
            if (how == "auto") { yield return Until(() => Shown().Contains("下次启动游戏时自动安装"), 90); Expect(Updates.Lies && !_g.Ui.MenuOpen && Shown().Contains("下次启动游戏时自动安装"), "fetched without a question: " + Updates.Work + " " + Updates.Problem); Finish(); yield break; }
            if (how == "done" || how == "undone") { string want = how == "done" ? "已更新到 " + Release.Version : "更新没有装上"; yield return Until(() => Shown().Contains(want), 40); Expect(Shown().Contains(want), "the title says: " + want); yield return new WaitForSecondsRealtime(6); Expect(!Directory.Exists(Path.Combine(Arg("-cache"), "update")), "nothing is left in the cache"); Finish(); yield break; }
            yield return new WaitForSecondsRealtime(1); Keep(); yield return Wait(3); Func<string, bool, string> live = Updates.Address; Staging(); string part() => Directory.Exists(Arg("-cache") + "/update") ? Directory.GetFiles(Arg("-cache") + "/update", "*.part").FirstOrDefault() : null; long Size() { string p = part(); return p == null ? 0 : new FileInfo(p).Length; }
            if (how == "real")
            {
                /* the published file through the usual ways, begun, stopped and gone on with */ Updates.Own = "1.0 Alpha"; Updates.Address = live; Func<string, string> near = Updates.Route; Updates.Route = u => u.EndsWith(".txt", StringComparison.Ordinal) ? near(u) : u; yield return Updates.Look(); float t = Time.realtimeSinceStartup; StartCoroutine(Updates.Fetch()); yield return Until(() => !Updates.Loads || Size() > 5000000, 60); Updates.Stop(); yield return Until(() => !Updates.Loads, 10); long had = Size(); Expect(!Updates.Loads && had > 0 && Updates.Work == Updates.Step.None && Updates.Problem.Length == 0, $"stopped at {had} after {Time.realtimeSinceStartup - t:0.0} s");
                t = Time.realtimeSinceStartup; StartCoroutine(Updates.Fetch()); yield return null; float first = 0; while (Updates.Loads && Time.realtimeSinceStartup - t < 400) { if (first == 0 && Updates.Share > 0) first = Updates.Share; yield return null; } Expect(Updates.Lies, $"whole after {Time.realtimeSinceStartup - t:0.0} s, gone on at {first:P0}: {Updates.Work} {Updates.Problem}"); Finish(); yield break;
            }
            if (how == "slow")
            {
                /* a server on this computer that gives every way a speed of its own; -speeds a,b,c in KB: how quick, and -best the way that has to bring it */ Updates.Own = "1.1 Alpha"; Updates.Route = u => { if (u.EndsWith(".txt", StringComparison.Ordinal)) return Url(From(u.Substring(u.LastIndexOf('/') + 1))); int w = Array.FindIndex(Updates.Mirrors, m => u.StartsWith(m, StringComparison.Ordinal)); return $"http://localhost:{Arg("-port")}/{(w < 0 ? 2 : w)}"; }; Updates.Slow = 3000 * 1024; Updates.Span = 2; yield return Updates.Look(); string end = null; void Hear(string s, string t, LogType k) { if (s.StartsWith("[update] whole, by ", StringComparison.Ordinal)) end = s.Substring("[update] whole, by ".Length); } Application.logMessageReceived += Hear; float t0 = Time.realtimeSinceStartup, low = 0; bool back = false; StartCoroutine(Updates.Fetch()); yield return null; while (Updates.Loads && Time.realtimeSinceStartup - t0 < 60) { if (Updates.Work == Updates.Step.Loading) { back |= Updates.Share < low - 0.01f; low = Mathf.Max(low, Updates.Share); } yield return null; }
                Application.logMessageReceived -= Hear; Expect(Updates.Lies && end == Arg("-best"), $"whole by {end} after {Time.realtimeSinceStartup - t0:0.0} s: {Updates.Work} {Updates.Problem}"); Expect(!back, "nothing is fetched twice"); Finish(); yield break;
            }
            yield return FetchParts();
        }
    }
}
