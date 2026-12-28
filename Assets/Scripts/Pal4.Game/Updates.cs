// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Looks whether a newer version has been published. Only the list of versions is read and nothing about the player is sent; the file itself is fetched by the browser.

using System;
using System.Collections;
using System.Collections.Generic;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Pal4.Game
{
    public static class Updates
    {
        public enum Stage { None, Looking, Newest, Newer, Failed }
        /// Sites that pass on what GitHub has: one stands before the whole address. When one does not answer the next is asked, and at last GitHub itself.
        public static readonly string[] Mirrors = { "https://gh-proxy.com/", "https://gh-proxy.org/" };
        const int Patience = 8; const ulong Most = 4 * 1024 * 1024; const float Calm = 0.6f;
        public static Stage Now { get; private set; } public static Published Fresh { get; private set; } public static string Why { get; private set; } = ""; /* the way that answered, what was chosen then, and whether the player has seen the news */ static string _by = ""; static bool _mirror, _told;
        /* a test has its own version, its own lists and no browser */ internal static string Own; internal static Func<string, bool, string> Address = (by, feed) => by + (feed ? Published.Feed : Published.List); internal static Action<string> Browser = Application.OpenURL; internal static void Forget() { Now = Stage.None; Fresh = null; Why = _by = ""; _told = false; }
        static bool Android => Application.platform == RuntimePlatform.Android; /* there is no file for iOS: the page of the version is shown */ static string Word => Android ? "android" : Application.platform == RuntimePlatform.IPhonePlayer ? null : "windows"; static string Ending => Android ? ".apk" : ".zip";
        /// Where the browser goes: to the file, by the way that is chosen now. A page of GitHub does not come through a mirror.
        public static string Link { get { if (Fresh == null) return null; string f = Word == null ? null : Fresh.FileFor(Word, Ending); return f == null ? Fresh.Link(null) : (Options.Mirror == _mirror ? _by : Options.Mirror ? Mirrors[0] : "") + Fresh.Link(f); } }

        public static IEnumerator Look()
        {
            if (Now == Stage.Looking) yield break; Now = Stage.Looking; Fresh = null; Why = ""; bool mirror = Options.Mirror; var ways = new List<(string by, bool feed)>(); if (mirror) foreach (string m in Mirrors) ways.Add((m, false)); ways.Add(("", false)); ways.Add(("", true)); string why = ""; bool cut = false; float began = Time.realtimeSinceStartup; int count = ways.Count; ways.AddRange(ways.ToArray()); int at = 0;
            /* right after the start Windows may not yet be able to check a certificate: when nothing was reached at once, all are asked again */
            foreach ((string by, bool feed) in ways)
            {
                if (at++ == count) { if (!cut || Time.realtimeSinceStartup - began > 10) break; yield return new WaitForSecondsRealtime(2); } string text = null; using (UnityWebRequest q = UnityWebRequest.Get(Address(by, feed))) { q.timeout = Patience; q.SendWebRequest(); while (!q.isDone) { if (q.downloadedBytes > Most) q.Abort(); yield return null; } if (q.result == UnityWebRequest.Result.Success) text = q.downloadHandler.text; else { why = Reason(q); cut |= q.responseCode == 0; } } if (text == null) { Debug.Log($"[update] {(by.Length > 0 ? by : "direct")}: {why}"); continue; }
                Published p; try { if (!GameVersion.TryParse(Own ?? Release.Version, out GameVersion own)) throw new FormatException("认不出当前版本号"); p = Published.Newer(feed ? Published.ReadFeed(text) : Published.Read(text), own, feed ? null : Word, Ending); } catch (FormatException e) { why = "返回的内容不对"; Debug.Log($"[update] {(by.Length > 0 ? by : "direct")}: {e.Message}"); continue; }
                _by = by; _mirror = mirror; Fresh = p; Now = p == null ? Stage.Newest : Stage.Newer; Debug.Log($"[update] {(by.Length > 0 ? by : "direct")}: {(p == null ? "nothing newer" : p.Tag)}{(feed ? " by the feed" : "")}"); yield break;
            }
            Why = why; Now = Stage.Failed;
        }
        static string Reason(UnityWebRequest q) => q.responseCode == 403 || q.responseCode == 429 ? "访问次数过多，请稍后再试" : q.responseCode >= 400 ? "服务器返回 " + q.responseCode : (q.error ?? "").IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0 ? "连接超时" : "连接不上";

        /// At the start of the program. It holds nothing up, says nothing when it fails, and waits for the quiet title.
        public static void Begin(Main g) { if (Options.UpdateCheck) g.StartCoroutine(Greet(g)); }
        static IEnumerator Greet(Main g)
        {
            yield return Look(); for (float calm = 0; calm < Calm; calm = Free(g) ? calm + Mathf.Min(0.1f, Time.unscaledDeltaTime) : 0) { if (_told || Now != Stage.Newer) yield break; yield return null; } if (!_told && Now == Stage.Newer) Tell(g);
        }
        static bool Free(Main g) => Welcome.Page == 0 && g.Ui.TitleShown && !g.Ui.MenuOpen && !g.Ui.Fading && !g.InGame && !g.Loading && g.Windows.Count == 0 && g.Import != null && !g.Import.Busy && g.Movie.Finished;

        public static void Tell(Main g)
        {
            if (Fresh == null) return; _told = true; Published p = Fresh; g.Ui.Choose($"发现新版本 {p.Version}<br/>当前版本 {Own ?? Release.Version}", new[] { "下载新版本", "更新说明", "以后再说" }, 0); g.Ui.Escape = 2;
            g.MenuDone(i => { if (i == 0) Get(g); else if (i == 1) { g.Ui.Read($"Pal4.Unity {p.Version}\n\n" + (p.Notes.Length > 0 ? p.Notes : "这个版本没有写说明。")); g.Ui.Escape = 0; g.MenuDone(_ => Tell(g)); } });
        }
        static void Get(Main g) { string to = Link; if (to == null) return; Debug.Log("[update] " + to); Browser(to); g.Ui.Toast(Android ? "已在浏览器中打开下载\n下载后直接覆盖安装，不要先卸载" : Word == null ? "已在浏览器中打开发布页" : "已在浏览器中打开下载\n下载后解压到新的文件夹，再运行新版本", 5); }
    }
}
