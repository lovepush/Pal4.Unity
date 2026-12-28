// The versions, the list of releases and the notes, without a network.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Core;

static class ReleaseTests
{
    static int _ok, _bad; static void Expect(bool ok, string what) { if (ok) _ok++; else { _bad++; Console.WriteLine("WRONG " + what); } }
    static GameVersion V(string s) { if (!GameVersion.TryParse(s, out GameVersion v)) throw new Exception("no version: " + s); return v; }
    static string Release(string tag, bool draft, params string[] files) => $"{{\"tag_name\":\"{tag}\",\"draft\":{(draft ? "true" : "false")},\"prerelease\":true,\"body\":\"x\",\"assets\":[{string.Join(",", files.Select(f => "{\"name\":\"" + f + "\",\"browser_download_url\":\"https://evil.example/x\"}"))}]}}";
    /// ResourceTests none releases [file with the real list]
    public static int Run(string real)
    {
        string[] order = { "v0.9.0", "v0.9.1", "1.0 Alpha", "v1.0-alpha2", "1.0-beta", "1.0-RC1", "1.0", "1.0.1 alpha", "v1.1-alpha", "1.1", "1.2 Alpha", "1.10-alpha", "2" };
        for (int i = 0; i < order.Length; i++) for (int k = 0; k < order.Length; k++) Expect(Math.Sign(V(order[i]).CompareTo(V(order[k]))) == Math.Sign(i.CompareTo(k)), order[i] + " against " + order[k]);
        Expect(V("v1.1-alpha").CompareTo(V("1.1 Alpha")) == 0, "the tag and the name of the program"); Expect(V("1.0").CompareTo(V("1.0.0")) == 0, "a zero more"); Expect(V("v1.2-alpha").ToString() == "1.2 Alpha" && V("1.2-beta3").ToString() == "1.2 Beta 3" && V("2.0").ToString() == "2.0", "how a version is written");
        foreach (string s in new[] { null, "", "latest", "v", "1.1 gamma", "1.2.3.4.5", "99999999999", "1.1-alpha/../x" }) Expect(!GameVersion.TryParse(s, out _), "no version: " + s);

        const string win = "Pal4.Unity-v1.2-alpha-Windows-x64.zip", apk = "Pal4.Unity-v1.2-alpha-Android-arm64.apk"; Published Find(string json, string now, bool phone) => Published.Newer(Published.Read(json), V(now), phone ? "android" : "windows", phone ? ".apk" : ".zip");
        string all = "[" + Release("v1.1-alpha", false, win.Replace("1.2", "1.1")) + "," + Release("v1.3-alpha", true, win) + "," + Release("v1.2-alpha", false, win, apk) + "," + Release("nightly", false, win) + "]";
        Published p = Find(all, "1.1 Alpha", false); Expect(p != null && p.Tag == "v1.2-alpha", "the newest that is no draft, whatever the order"); Expect(p?.Link(p.FileFor("windows", ".zip")) == "https://github.com/lovepush/Pal4.Unity/releases/download/v1.2-alpha/" + win, "the address is made here"); Expect(p?.Link(p.FileFor("android", ".apk"))?.EndsWith(apk) == true, "the file of a telephone"); Expect(Find(all, "1.2 Alpha", false) == null && Find(all, "1.2", true) == null && Find(all, "2.0", false) == null, "nothing newer");
        string only = "[" + Release("v1.3-alpha", false, win) + "," + Release("v1.2-alpha", false, win, apk) + "]"; Expect(Find(only, "1.1 Alpha", true)?.Tag == "v1.2-alpha" && Find(only, "1.1 Alpha", false)?.Tag == "v1.3-alpha", "a version without a file for the telephone is not offered there");
        p = Published.Read("[" + Release("v1.2-alpha", false, "a/../windows.zip", "windows.zip?x=1", "win dows windows.zip", "windows.zip\\n", win) + "]")[0]; Expect(p.Files.Count == 1 && p.Files[0] == win, "odd names are left out"); Expect(Published.Read("[]").Count == 0, "an empty list");
        foreach (string s in new[] { "", "<html>blocked</html>", "{\"message\":\"API rate limit exceeded\"}", "[1]", "[{\"tag_name\":" }) { bool thrown = false; try { Published.Read(s); } catch (FormatException) { thrown = true; } Expect(thrown, "no list: " + s); }

        string w = Published.Words("## 修复\r\n\r\n\r\n- **甲**：`a.zip` 见[说明](https://x.y)\r\n| 平台 | 文件 |\r\n| --- | --- |\r\n| 安卓 | b |\r\n![p](q)<img src=1>\r\n3 < 4\r\n---\r\n完"); Expect(w == "【修复】\n\n· 甲：a.zip 见说明\n平台　文件\n安卓　b\n\n3 ＜ 4\n\n完", "plain words: " + w.Replace("\n", "|")); Expect(Published.Words(new string('字', 9000)).Length < 3100 && Published.Words(null) == "", "long and missing notes");
        p = Published.ReadFeed("<feed><title>x</title><entry><link rel=\"alternate\" href=\"https://github.com/a/b/releases/tag/v1.2-alpha\"/><content type=\"html\">&lt;h2&gt;修复&lt;/h2&gt;\n&lt;ul&gt;\n&lt;li&gt;&lt;strong&gt;甲&lt;/strong&gt; 3 &amp;lt; 4&lt;/li&gt;\n&lt;li&gt;乙&lt;/li&gt;&lt;/ul&gt;</content></entry><entry><link href=\"https://github.com/a/b/releases/tag/nightly\"/></entry></feed>").Single(); Expect(p.Tag == "v1.2-alpha" && p.Notes == "【修复】\n\n· 甲 3 ＜ 4\n· 乙", "the feed: " + p.Notes.Replace("\n", "|")); Expect(p.Link(p.FileFor("windows", ".zip")) == Published.Page + "/tag/v1.2-alpha", "the page when the files are not known"); foreach (string s in new[] { null, "", "<html>" }) { bool thrown = false; try { Published.ReadFeed(s); } catch (FormatException) { thrown = true; } Expect(thrown, "no feed"); }
        if (real != null && real.EndsWith(".atom")) { foreach (Published x in Published.ReadFeed(File.ReadAllText(real))) Console.WriteLine($"{x.Version} | {x.Tag} | {x.Notes.Length} | {x.Notes.Substring(0, 160)}"); }
        else if (real != null) { List<Published> l = Published.Read(File.ReadAllText(real)); Expect(l.Count >= 4 && l.All(x => x.FileFor("windows", ".zip") != null), "the real list"); foreach (Published x in l) Console.WriteLine($"{x.Version} | {x.Tag} | {string.Join(", ", x.Files)} | {x.Notes.Length}"); Console.WriteLine(l[0].Notes.Substring(0, 420)); }
        Console.WriteLine($"releases: {_ok} ok, {_bad} wrong"); return _bad == 0 ? 0 : 1;
    }
}
