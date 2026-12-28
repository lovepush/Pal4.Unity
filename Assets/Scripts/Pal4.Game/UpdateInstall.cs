// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Puts a fetched version in the place of this one. On Windows the new program does it itself: it is started from the cache, waits until the old one is gone, exchanges the files and starts the game again. On Android the system asks the player and does it.

using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public static partial class Updates
    {
        static string Arg(string k) { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        /* what the player hears on the title after an update */ public static string News { get; private set; } = ""; /* a version that could not be put in place is not tried again by itself */ static string Refused { get => PlayerPrefs.GetString(Options.Root + "updaterefused", ""); set { PlayerPrefs.SetString(Options.Root + "updaterefused", value); PlayerPrefs.Save(); } }
        /* a test starts what follows with words of its own */ internal static string Words, More = ""; internal static Func<string, string, string, bool> Starter = Program.Start; internal static Action Leave = Application.Quit;

        /// The first thing at a start: what became of an update, and whether one waits. True when the program leaves to put it in place.
        public static bool Resume()
        {
            if (Word == null || Application.isEditor) return false; try
            {
                if (!File.Exists(Mark)) return false; string tag = File.ReadAllText(Mark).Trim(), result = Path.Combine(Home, "result.txt"); bool newer = GameVersion.TryParse(tag, out GameVersion v) && GameVersion.TryParse(Own ?? Release.Version, out GameVersion own) && v.CompareTo(own) > 0;
                if (File.Exists(result) || !newer) { string said = File.Exists(result) ? File.ReadAllText(result) : "ok"; if (newer) Refused = tag; News = !newer ? "已更新到 " + (Own ?? Release.Version) : "更新没有装上，仍是原来的版本" + (said.Length > 3 ? "\n" + said : ""); Debug.Log($"[update] {tag}: {said}"); File.Delete(Mark); Clean(Home); return false; }
                if (!(Android ? File.Exists(Package) : File.Exists(Path.Combine(Files, UpdateFiles.Exe)))) return false; _ready = tag; Work = Step.Ready; return !Android && Options.UpdateCheck && Options.UpdateAuto && Refused != tag && Apply();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[update] " + e.Message); return false; }
        }
        /// The program in the cache needs a moment to end.
        static Task _clean; static void Clean(string folder) => _clean = Task.Run(() => { for (int i = 0; i < 20; i++) try { if (Directory.Exists(folder)) Directory.Delete(folder, true); return; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(1000); } });
        static string Quoted(string s) => s.Length > 0 && s.IndexOfAny(new[] { ' ', '\t', '\"' }) < 0 ? s : "\"" + s.Replace("\"", "\\\"") + (s.EndsWith("\\", StringComparison.Ordinal) ? "\\" : "") + "\"";

        /// Windows: hands over to the new program and ends.
        static bool Apply()
        {
            string result = Path.Combine(Home, "result.txt"); if (!Try(() => { File.WriteAllText(Path.Combine(Home, "into.txt"), Here); File.WriteAllText(Path.Combine(Home, "words.txt"), Words ?? string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Select(Quoted))); if (!UpdateFiles.Writable(Here)) throw new PackageException("程序所在的文件夹不能写入"); /* stands until the new program knows better: one that breaks off is not started again and again */ File.WriteAllText(result, "安装程序中途退出了"); if (!Starter(Path.Combine(Files, UpdateFiles.Exe), Files, $"-update-put {Program.Me} {More}")) throw new PackageException("安装程序没有启动"); })) { string why = Problem; Try(() => File.Delete(result)); Problem = why; return false; } Debug.Log("[update] hands over"); Leave(); return true;
        }
        public static bool Putting => Arg("-update-put") != null;
        /// The new program, in the cache.
        public static IEnumerator Put(Ui ui)
        {
            var page = new Welcome.Wait(ui, "正在安装更新，请稍候……"); ui.ClearFade(); yield return null; yield return null; string home = Path.GetDirectoryName(Here), from = Here, to = null, words = "", error = null; float share = 0; int.TryParse(Arg("-update-put"), out int old);
            Task t = Task.Run(() => { try { to = File.ReadAllText(Path.Combine(home, "into.txt")).Trim(); words = File.ReadAllText(Path.Combine(home, "words.txt")); if (!Program.Gone(old, 60000)) throw new PackageException("原来的程序没有退出"); UpdateFiles.Put(from, to, s => share = s); } catch (Exception e) { error = Told(e); Debug.LogWarning("[update] " + e.Message); } }); while (!t.IsCompleted) { page.Say(share > 0 ? $"正在安装更新 {Mathf.RoundToInt(share * 100)}%" : "正在安装更新，请稍候……"); yield return null; }
            Debug.Log("[update] put into " + to + ": " + (error ?? "ok")); try { File.WriteAllText(Path.Combine(home, "result.txt"), error ?? "ok"); } catch (IOException) { } if (to == null || !Program.Start(Path.Combine(to, UpdateFiles.Exe), to, words)) { page.Say(error == null ? "更新已装好，请重新打开游戏。" : "更新没有装上：" + error + "\n请重新打开原来的游戏。"); yield return new WaitForSecondsRealtime(8); } Application.Quit();
        }

        /// Now, because the player wants it.
        static void Install(Main g) { if (g.InGame) { g.Ui.Toast("新版本已经下载好\n请先存档，回到标题画面再安装", 4); return; } /* the cache was emptied meanwhile */ if (!Lies) { g.StartCoroutine(Progress(g)); return; } if (Android) g.StartCoroutine(Hand(g)); else if (Apply()) new Welcome.Wait(g.Ui, "正在重新启动，安装更新……"); else Sorry(g, "没有安装：" + Problem, () => Install(g)); }
        static void Sorry(Main g, string text, Action again) { g.Ui.Choose(text, new[] { "重试", "用浏览器下载", "以后再说" }, 0); g.Ui.Escape = 2; g.MenuDone(i => { if (i == 0) again(); else if (i == 1) Get(g); }); }
        /// The bar while a version is fetched, and what follows. Whoever stops it goes on from there the next time.
        static IEnumerator Progress(Main g)
        {
            if (g.Import == null || g.Import.Busy) yield break; if (!Loads) g.StartCoroutine(Fetch()); g.Import.Busy = true; string name = Fresh?.Version.ToString(); var panel = new DataImport.Panel(g.Ui, Stop); while (Loads) { if (g.Input.Cancel) Stop(); panel.Show(_stop ? "正在取消……" : Work == Step.Checking ? Line + "……" : "正在下载新版本 " + name, Work == Step.Checking || Line.Length == 0 ? "" : Line + "\n取消后已经下载的部分会保留", Share); yield return null; }
            panel.Close(); g.Import.Busy = false; if (Lies && !_stop) Install(g); else if (Problem.Length > 0) Sorry(g, "没有下载成功：" + Problem, () => g.StartCoroutine(Progress(g)));
        }
        static IEnumerator Hand(Main g)
        {
            string error = null; AndroidJavaClass c = null; try { c = new AndroidJavaClass("com.pal4unity.game.Installer"); using (var u = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = u.GetStatic<AndroidJavaObject>("currentActivity")) c.CallStatic("install", a, Package); } catch (Exception e) { error = e.Message; } if (error == null) { while (c.CallStatic<int>("state") == 0) yield return null; error = c.CallStatic<string>("error"); if (string.IsNullOrEmpty(error)) { g.Ui.Toast("还没有安装\n可以在“设置 · 版本更新”里继续", 4); yield break; } } Debug.LogWarning("[update] " + error); if (g.Ui.TitleShown && !g.Ui.MenuOpen) Sorry(g, "没有安装：" + error, () => Install(g)); else g.Ui.Toast("没有安装：" + error, 5);
        }
    }
}
