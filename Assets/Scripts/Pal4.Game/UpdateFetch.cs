// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Fetches a new version into the cache: the signed list first, then the file, by the way that is chosen, and only what agrees with the list is kept.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Pal4.Game
{
    public static partial class Updates
    {
        public enum Step { None, Loading, Checking, Ready }
        public static Step Work { get; private set; } public static float Share { get; private set; } public static string Problem { get; private set; } = ""; public static string Line { get; private set; } = ""; /* the tag of what lies ready */ static string _ready; static bool _stop; const float Stall = 20; /* a way that brings less in a second, for so many seconds, is left while there may be a better one */ internal static float Slow = 300 * 1024, Span = 12;
        /* a test has a cache, a key and ways of its own */ internal static string Cache, Key; internal static Func<string, string> Route = u => u;
        static string Home => Path.Combine(Cache ?? Application.temporaryCachePath, "update"); static string Files => Path.Combine(Home, "files"); static string Package => Path.Combine(Home, "new.apk"); static string Mark => Path.Combine(Home, "ready.txt"); static string Here => Path.GetFullPath(Path.GetDirectoryName(Application.dataPath) ?? ".");
        /// Older versions were published without a list: the browser fetches them.
        public static bool Installs => Word != null && !Application.isEditor; public static bool CanInstall => Fresh != null && Installs && (Fresh.Files.Count == 0 || Fresh.Files.Contains(UpdateList.NameFor(Fresh.Tag)));
        public static bool Lies => Work == Step.Ready && Fresh != null && _ready == Fresh.Tag && File.Exists(Mark); public static bool Loads => Work == Step.Loading || Work == Step.Checking; public static void Stop() => _stop = true;
        static List<string> Ways() { var l = new List<string>(); if (Options.Mirror) l.AddRange(Mirrors); l.Add(""); return l; }
        static long Size(string f) => File.Exists(f) ? new FileInfo(f).Length : 0;
        static bool Try(Action a) { try { a(); return true; } catch (Exception e) when (!(e is OutOfMemoryException)) { Problem = Told(e); Debug.LogWarning("[update] " + e.Message); return false; } }
        /* the system speaks the language of its own */ static string Told(Exception e) => e is PackageException ? e.Message : e is UnauthorizedAccessException ? "没有权限写入文件" : e is IOException && (e.HResult & 0xffff) == 32 ? "有文件正被别的程序占用" : e is IOException && ((e.HResult & 0xffff) == 112 || (e.HResult & 0xffff) == 39) ? "磁盘空间不够" : "读写文件出错（" + e.GetType().Name + "）";
        static void Fail(string why) { Work = Step.None; Problem = _stop ? "" : why; Debug.Log("[update] not fetched: " + (_stop ? "stopped" : why)); }

        public static IEnumerator Fetch()
        {
            if (Loads || Fresh == null || Lies) yield break; Published p = Fresh; Work = Step.Loading; Share = 0; Line = Problem = ""; _ready = null; _stop = false; while (_clean != null && !_clean.IsCompleted) yield return null; if (!Android && !UpdateFiles.Writable(Here)) { Fail("程序所在的文件夹不能写入，请用浏览器下载"); yield break; }
            string why = ""; (string name, long size, string hash) want = default; foreach (string by in Ways())
            {
                if (_stop) break; string text = null; using (UnityWebRequest q = UnityWebRequest.Get(Route(by + p.Link(UpdateList.NameFor(p.Tag))))) { q.timeout = Patience * 2; q.SendWebRequest(); while (!q.isDone) { if (_stop || q.downloadedBytes > Most) q.Abort(); yield return null; } if (q.result == UnityWebRequest.Result.Success) text = q.downloadHandler.text; else why = Reason(q); } if (text == null) continue;
                try { UpdateList l = UpdateList.Read(text, Key); if (l.Tag != p.Tag) throw new FormatException("更新清单不是这个版本的"); want = l.Files.Find(f => f.name.EndsWith(Ending, StringComparison.OrdinalIgnoreCase) && f.name.IndexOf(Word, StringComparison.OrdinalIgnoreCase) >= 0); if (want.name == null) throw new FormatException("更新清单里没有这个系统的文件"); break; } catch (FormatException e) { why = e.Message; Debug.Log($"[update] {by}: {why}"); }
            }
            if (want.name == null || _stop) { Fail(why); yield break; } string part = Path.Combine(Home, want.hash.Substring(0, 16) + ".part"); if (!Try(() => { if (Directory.Exists(Files)) Directory.Delete(Files, true); Directory.CreateDirectory(Home); foreach (string f in Directory.GetFiles(Home)) if (f != part) File.Delete(f); })) { Work = Step.None; yield break; }
            bool whole = false; List<string> ways = Ways(); int count = ways.Count; var speed = ways.ToDictionary(w => w, w => 0f); int round = 0, idle = 0; long before = Size(part); for (int i = 0; ; i++)
            {
                /* it goes on as long as something comes, and ends when all ways have brought nothing twice */ if (i == count) { long now = Size(part); idle = now > before ? 0 : idle + 1; if (idle == 2 || _stop) break; if (idle > 0) yield return new WaitForSecondsRealtime(3); before = now; round++; i = 0; ways = ways.OrderByDescending(w => speed[w]).ToList(); }
                /* later the quickest comes first, and is left only when the next has been much better: whoever has a slow line gets the file too */ string by = ways[i]; float least = count == 1 ? 0 : round == 0 ? Slow : i + 1 < count ? speed[ways[i + 1]] / 2 : 0;
                if (_stop) break; if (Size(part) > want.size && !Try(() => File.Delete(part))) { Work = Step.None; yield break; } long had = Size(part); if (had < want.size) yield return Load(Route(by + p.Link(want.name)), part, want.size, s => why = s, least, v => speed[by] = v); /* a way that cannot go on begins anew */ if (had > 0 && Size(part) == 0 && !_stop) yield return Load(Route(by + p.Link(want.name)), part, want.size, s => why = s, least, v => speed[by] = v); if (_stop) break; if (Size(part) != want.size) { Debug.Log($"[update] {(by.Length > 0 ? by : "direct")}: {why}, {Size(part)} of {want.size}"); continue; }
                Work = Step.Checking; Line = "正在校验"; string hash = null; Task check = Task.Run(() => hash = UpdateFiles.Hash(part)); while (!check.IsCompleted) yield return null; if (hash == want.hash) { whole = true; Debug.Log($"[update] whole, by {(by.Length > 0 ? by : "direct")}"); break; } speed[by] = 0; why = "下载的文件和发布的不一样"; Debug.Log($"[update] {by}: another hash"); Try(() => File.Delete(part)); Work = Step.Loading;
            }
            if (!whole || _stop) { Fail(why); yield break; } string error = null, files = Files, package = Package, mark = Mark; bool phone = Android; /* the threads must not ask Unity */ Line = "正在解开"; Task work = Task.Run(() => { try { if (phone) File.Move(part, package); else { UpdateFiles.Unpack(part, files, s => Share = s); File.Delete(part); } File.WriteAllText(mark, p.Tag); } catch (Exception e) { error = Told(e); Debug.LogWarning("[update] " + e.Message); } }); while (!work.IsCompleted) yield return null; if (error != null) { Fail(error); yield break; } _ready = p.Tag; Work = Step.Ready; Line = ""; Debug.Log("[update] ready: " + p.Tag);
        }
        /// Goes on where an earlier try ended, by whatever way that was.
        static IEnumerator Load(string url, string part, long size, Action<string> bad, float least, Action<float> told)
        {
            long have = Size(part), code; bool other = false, still = false, slow = false; DownloadHandlerFile h; try { h = new DownloadHandlerFile(part, have > 0) { removeFileOnAbort = false }; } catch (Exception e) when (!(e is OutOfMemoryException)) { bad("不能写入文件：" + e.Message); yield break; }
            using (var q = new UnityWebRequest(url, "GET", h, null))
            {
                if (have > 0) q.SetRequestHeader("Range", $"bytes={have}-"); q.SendWebRequest(); float last = Time.realtimeSinceStartup, since = last; ulong got = 0, then = 0; while (!q.isDone)
                {
                    ulong n = q.downloadedBytes; if (n != got) { got = n; last = Time.realtimeSinceStartup; } long all = have + (long)n; Share = Mathf.Clamp01(all / (float)size); Line = $"{DataPackage.Size(all)} / {DataPackage.Size(size)}";
                    /* the whole file instead of the rest */ if (have > 0 && q.responseCode == 200 || all > size) { other = true; q.Abort(); } else if (_stop) q.Abort(); else if (Time.realtimeSinceStartup - last > Stall) { still = true; q.Abort(); }
                    float now = Time.realtimeSinceStartup; if (now - since >= Span) { float v = (n - then) / (now - since); since = now; then = n; told(v); /* the little that is left may come as it does */ if (v < least && size - all > v * Span * 2) { slow = true; q.Abort(); } } yield return null;
                }
                code = q.responseCode; if (other) bad("服务器不支持续传"); else if (still) bad("下载中断"); else if (slow) bad("下载速度太慢"); else if (q.result != UnityWebRequest.Result.Success) bad(Reason(q)); if (have > 0 && code == 200) other = true;
            }
            /* the words of a refusal are not a part of the file */ try { if (other) File.Delete(part); else if (code >= 300 && Size(part) > have) using (var f = new FileStream(part, FileMode.Open)) f.SetLength(have); } catch (IOException e) { bad(e.Message); }
        }
    }
}
