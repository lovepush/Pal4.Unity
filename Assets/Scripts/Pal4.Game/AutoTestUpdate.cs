// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -update start: the program itself looks at its start, as it does for a player, and takes itself for an older version.
        public static bool Early { get { if (Arg("-autotest") == null) return false; if (Arg("-update") != "start") return Staged(); Updates.Own = "1.0 Alpha"; return true; } }
        /// Every line of the page ends before its button begins, every name fits on its button, and all of it lies inside the frame.
        void Neat(string where)
        {
            Rect Of(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); Vector3 a = Board.transform.InverseTransformPoint(c[0]), b = Board.transform.InverseTransformPoint(c[2]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }
            Button[] all = Board.GetComponentsInChildren<Button>(); string bad = ""; int n = 0; foreach (Text t in Board.GetComponentsInChildren<Text>())
            {
                if (t.text.Length == 0) continue; n++; Rect r = Of(t.rectTransform); float k = r.width / Mathf.Max(1, t.rectTransform.rect.width), w = t.preferredWidth * k; if (t.GetComponentInParent<Button>() != null || t.alignment == TextAnchor.MiddleCenter) { if (w > r.width + 1) bad += $" [{t.text}: {w:0} of {r.width:0}]"; continue; } r.width = w; foreach (Button b in all) if (Of((RectTransform)b.transform).Overlaps(r)) bad += $" [{t.text} under {b.name}]";
            }
            RectTransform frame = (RectTransform)Board.transform; foreach (Button b in all) { Rect r = Of((RectTransform)b.transform); if (r.yMin < frame.rect.yMin || r.yMax > frame.rect.yMax) bad += $" [{b.name} outside]"; } Expect(n > 10 && bad.Length == 0, $"{where}: {n} texts in their places{bad}");
        }
        /// -update 1: the search for a new version with lists of its own and without a browser: at the start, in the settings, with ways that fail. -update net: the real list by the mirror and directly.
        IEnumerator UpdateTest()
        {
            if (Arg("-from") != null) { yield return FetchTest(); yield break; } yield return new WaitForSecondsRealtime(1); Keep(); if (Early) { float late = Time.realtimeSinceStartup + 30; while (!_g.Ui.MenuOpen && Time.realtimeSinceStartup < late) yield return null; Expect(_g.Ui.MenuOpen && Updates.Now == Updates.Stage.Newer && _g.Ui.TitleShown, $"offered by itself at the start: {Updates.Now} {Updates.Fresh?.Tag}"); yield return Shot("start"); Finish(); yield break; } yield return Wait(3); string opened = null; var asked = new List<string>(); Updates.Browser = u => opened = u; Updates.Own = "1.1 Alpha"; Func<string, bool, string> real = Updates.Address; const string home = "https://github.com/lovepush/Pal4.Unity/releases/download/v1.2-alpha/G-v1.2-alpha-Windows-x64.zip";
            IEnumerator Until(Func<bool> f, float s) { float end = Time.realtimeSinceStartup + s; while (!f() && Time.realtimeSinceStartup < end) yield return null; }
            if (Arg("-update") == "net")
            {
                Updates.Own = "1.0 Alpha"; foreach (bool m in new[] { true, false }) { Options.Mirror = m; Updates.Forget(); float t0 = Time.realtimeSinceStartup; yield return Updates.Look(); Expect(Updates.Now == Updates.Stage.Newer && Updates.Link.StartsWith(m ? Updates.Mirrors[0] + "https://github.com/" : "https://github.com/", StringComparison.Ordinal), $"{(m ? "mirror" : "direct")} {Time.realtimeSinceStartup - t0:0.0} s: {Updates.Fresh?.Tag} {Updates.Link} {Updates.Why}"); }
                Updates.Tell(_g); yield return Wait(3); _g.Ui.Highlight(1); _g.Ui.Confirm(); yield return Wait(4); yield return Shot("real_notes"); _g.Ui.CloseMenu(); Updates.Own = null; Updates.Forget(); yield return Updates.Look(); Note($"this version {Release.Version}: {Updates.Now} {Updates.Fresh?.Tag}"); Expect(Updates.Now != Updates.Stage.Failed, "the version of this program is understood"); Finish(); yield break;
            }
            void Put(string name, string tag) => File.WriteAllText(Path.Combine(_dir, name), ("[{~tag_name~:~" + tag + "~,~draft~:false,~body~:~## 新增\\n- **启动时检查更新**\\n- 设置里可以选择线路\\n\\n## 下载\\n| 平台 | 文件 |\\n| --- | --- |\\n| Windows | a.zip |~,~assets~:[{~name~:~G-" + tag + "-Windows-x64.zip~},{~name~:~G-" + tag + "-Android-arm64.apk~}]}]").Replace('~', '\"'));
            Put("new.json", "v1.2-alpha"); Put("same.json", "v1.1-alpha"); File.WriteAllText(Path.Combine(_dir, "odd.json"), "<html>blocked</html>");
            /* what every way answers: first mirror, second mirror, GitHub, its feed */ void Ways(params string[] files) { asked.Clear(); Updates.Forget(); opened = null; Updates.Address = (by, feed) => { asked.Add(by); int i = feed ? 3 : by.Length == 0 ? 2 : Array.IndexOf(Updates.Mirrors, by); if (i < files.Length && files[i] == "refused") return "https://127.0.0.1:9/"; return new Uri(Path.GetFullPath(Path.Combine(_dir, i < files.Length ? files[i] : "none.json"))).AbsoluteUri; }; }
            string Says() => string.Join(" ", _g.Ui.GetComponentsInChildren<Text>().Select(t => t.text)); bool Offered() => _g.Ui.MenuOpen && Says().Contains("发现新版本 1.2 Alpha"); IEnumerator Choose(int n) { _g.Ui.Highlight(n); _g.Ui.Confirm(); yield return Wait(4); } string M0 = Updates.Mirrors[0], M1 = Updates.Mirrors[1];

            Expect(Options.UpdateCheck && Options.Mirror, "both are on in the beginning"); Ways("new.json", "none.json", "none.json"); Updates.Begin(_g); yield return Until(Offered, 6); Expect(Offered() && Says().Contains("当前版本 1.1 Alpha") && asked.Count == 1 && asked[0] == M0, "the title tells of the new version: " + string.Join(",", asked)); yield return Shot("offer");
            yield return Choose(1); Expect(_g.Ui.Reading && Says().Contains("· 启动时检查更新"), "the notes"); yield return Shot("notes"); _g.AutoCancel = true; yield return Wait(4); Expect(Offered(), "back from the notes"); yield return Choose(0); Expect(opened == M0 + home && !_g.Ui.MenuOpen && _g.Ui.TitleShown, "the file by the mirror: " + opened); yield return Shot("after");
            Ways("new.json", "none.json", "none.json"); Updates.Begin(_g); yield return Until(Offered, 6); _g.AutoCancel = true; yield return Wait(4); Expect(!_g.Ui.MenuOpen && opened == null, "the way back means later"); yield return new WaitForSecondsRealtime(1.5f); Expect(!_g.Ui.MenuOpen, "said once");
            Ways("new.json", "none.json", "none.json"); GameWindow.Open<SettingsWindow>(_g); Updates.Begin(_g); yield return new WaitForSecondsRealtime(1.5f); Expect(Updates.Now == Updates.Stage.Newer && !_g.Ui.MenuOpen, "it waits while a window is open"); _g.CloseWindows(); yield return Until(Offered, 4); Expect(Offered(), "and comes afterwards"); yield return Choose(2);
            Ways("same.json", "none.json", "none.json"); Updates.Begin(_g); yield return new WaitForSecondsRealtime(1.5f); Expect(Updates.Now == Updates.Stage.Newest && !_g.Ui.MenuOpen, "no word about the same version");
            Ways("odd.json", "new.json", "none.json"); yield return Updates.Look(); Expect(Updates.Link == M1 + home && asked.Count == 2, "the second mirror: " + Updates.Link); Ways("none.json", "odd.json", "new.json"); yield return Updates.Look(); Expect(Updates.Link == home && asked.Count == 3, "GitHub itself when no mirror answers: " + Updates.Link);
            File.WriteAllText(Path.Combine(_dir, "feed.xml"), "<feed><entry><link href=\"https://github.com/lovepush/Pal4.Unity/releases/tag/v1.2-alpha\"/><content type=\"html\">&lt;ul&gt;&lt;li&gt;甲&lt;/li&gt;&lt;/ul&gt;</content></entry></feed>"); Ways("odd.json", "odd.json", "odd.json", "feed.xml"); yield return Updates.Look(); Expect(Updates.Link == "https://github.com/lovepush/Pal4.Unity/releases/tag/v1.2-alpha" && Updates.Fresh.Notes == "· 甲", "the feed when the list is refused: " + Updates.Link);
            Ways("refused", "none.json", "odd.json"); Updates.Begin(_g); yield return Until(() => Updates.Now == Updates.Stage.Failed, 14); yield return Wait(5); Expect(asked.Count == 8, "all are asked twice: " + asked.Count); Expect(Updates.Now == Updates.Stage.Failed && Updates.Why.Length > 0 && !_g.Ui.MenuOpen, "silent at the start when nothing answers: " + Updates.Why);

            GameWindow.Open<SettingsWindow>(_g, x => x.Start = SettingsWindow.News); yield return Wait(4); Neat("failed"); yield return Shot("page_failed"); string own = "当前版本"; Ways("new.json", "none.json", "new.json"); Expect(Board.Seek(own), "the page"); yield return Do(new Controls { Confirm = true }); yield return Until(Offered, 4); Expect(Offered(), "asked in the settings"); yield return Shot("page_offer"); yield return Choose(2); Expect(Board != null && Board.Seek("新版本 1.2 Alpha"), "a line for the new version"); Neat("newer"); yield return Shot("page_newer");
            Expect(Board.Seek("GitHub 线路") && Board.ValueOf("GitHub 线路") == "镜像站加速", "the mirror is the usual way"); yield return Do(new Controls { Right = true }); Expect(!Options.Mirror && Board.ValueOf("GitHub 线路") == "直连" && Updates.Link == home, "direct: " + Updates.Link); Neat("direct"); yield return Shot("page_direct"); asked.Clear(); yield return Updates.Look(); Expect(asked.Count == 1 && asked[0] == "", "no mirror is asked"); yield return Do(new Controls { Right = true }); Expect(Options.Mirror && Updates.Link == M0 + home, "the mirror again: " + Updates.Link);
            Expect(Board.Seek("启动时检查更新"), "the switch"); yield return Do(new Controls { Right = true }); Expect(!Options.UpdateCheck && Board.ValueOf("启动时检查更新") == "关", "off"); Ways("new.json", "none.json", "none.json"); _g.CloseWindows(); Updates.Begin(_g); yield return new WaitForSecondsRealtime(1.5f); Expect(asked.Count == 0 && Updates.Now == Updates.Stage.None && !_g.Ui.MenuOpen, "nothing is asked when it is off");
            GameWindow.Open<SettingsWindow>(_g, x => x.Start = SettingsWindow.News); yield return Wait(3); Ways("same.json", "none.json", "none.json"); Board.Seek(own); yield return Do(new Controls { Confirm = true }); yield return new WaitForSecondsRealtime(1); Expect(Updates.Now == Updates.Stage.Newest && !_g.Ui.MenuOpen, "the newest already"); yield return Shot("page_newest"); _g.CloseWindows(); Updates.Address = real; Updates.Own = null; Updates.Browser = Application.OpenURL; Finish();
        }
    }
}
