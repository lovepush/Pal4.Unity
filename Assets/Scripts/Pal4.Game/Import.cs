// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Connects the game with the player's own data: at the first start without data, and from the title. On Windows that is the folder of the original game, used where it lies; on Android a package that is unpacked.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;
using UnityEngine.UI;
using Picture = UnityEngine.UI.Image;

namespace Pal4.Game
{
    public sealed class DataImport : MonoBehaviour
    {
        static string Arg(string k) { string[] a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        /// -import <package> brings a package in without questions; with -installto <folder> it goes there and is used for this run only.
        public string Asked => Arg("-import"); /* a test answers the file dialog with this */ public string Answer; public float Share { get; private set; } public bool Leave, Busy; public string Error = "", Installed = ""; Ui Ui => Main.Instance.Ui;
        static bool Windows => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
        static string Here => Path.GetFullPath(Path.GetDirectoryName(Application.dataPath) ?? "."); static string Pointer => Path.Combine(Application.persistentDataPath, "data_path.txt");
        const string Pack = "选择数据包……", Dir = "选择游戏目录……", Stop = "退出"; static string Pick => Windows ? Dir : Pack;

        /// Before the title: stays until there is data to play with, or the player leaves.
        public IEnumerator First(bool have)
        {
            if (Asked != null) { yield return Bring(Asked, false); if (Installed.Length > 0 && GameData.Open()) { Atlas.Forget(); yield break; } if (have && Installed.Length == 0) { yield return Tell("没有导入：" + Error, "继续"); yield break; } }
            for (; ; )
            {
                List<string> found = Found(); int k = -1; var l = found.Select(f => (Windows ? "使用 " : "导入 ") + Short(f)).ToList(); l.Add(Pick); l.Add(Stop);
                yield return Choose((Error.Length > 0 ? "没有导入：" + Error + "\n\n" : "还没有《仙剑奇侠传四》的游戏数据。\n") + (Windows ? "请选择原版游戏的安装目录（里面有 gamedata 文件夹），\n游戏会直接读取，不复制也不修改其中的文件。" : "请导入数据包（PAL4.pal4data 或普通 ZIP）。"), l, i => k = i); Error = ""; string file = null;
                if (k == l.Count - 1) { Leave = true; yield break; } if (k < found.Count) file = found[k]; else yield return Ask(f => file = f); if (file == null) continue; yield return Bring(file, false); if (Installed.Length == 0) continue; if (GameData.Open()) { Ui.CloseMenu(); Atlas.Forget(); yield break; } Error = "导入以后还是打不开数据：" + Installed;
            }
        }
        /// From the title: the running game keeps its files, the new ones are used after the next start.
        public IEnumerator Again()
        {
            if (Busy) yield break; Busy = true; List<string> found = Found(); int k = -1; var l = found.Select(f => (Windows ? "使用 " : "导入 ") + Short(f)).ToList(); l.Add(Pick); l.Add("取消"); yield return Choose(Windows ? $"导入数据\n现在使用：{Tail(GameData.Root)}\n请选择《仙剑奇侠传四》的游戏目录，其中的文件只读取、不修改。" : $"导入数据包\n现在使用：{GameData.Root}\n导入时原来的数据不会被删除。", l, i => k = i, l.Count - 1); if (k == l.Count - 1) { Busy = false; yield break; }
            string file = null; if (k < found.Count) file = found[k]; else yield return Ask(f => file = f); if (file == null) { if (Error.Length > 0) yield return Tell("没有导入：" + Error, "好"); Busy = false; yield break; } yield return Bring(file, true); if (Installed.Length == 0) { yield return Tell("没有导入：" + Error, "好"); Busy = false; yield break; }
            if (Application.platform != RuntimePlatform.WindowsPlayer) { yield return Tell("导入完成。\n下次启动游戏时使用新的数据。", "好"); Busy = false; yield break; } yield return Choose($"导入完成：{Tail(Installed)}\n重新启动以后使用新的数据。", new[] { "现在重新启动", "以后再说" }, i => k = i); Busy = false; if (k != 0) yield break;
            try { if (!Program.Start(Environment.GetCommandLineArgs()[0], Here)) throw new IOException("not started"); Application.Quit(); } catch (Exception e) { Debug.LogWarning("restart: " + e.Message); Ui.Toast("请自己关闭游戏再打开一次。", 5); }
        }
        static string Tail(string s) => s == null || s.Length <= 40 ? s : "…" + s.Substring(s.Length - 40);
        static string Short(string f) { if (Directory.Exists(f)) { string up = Path.GetFileName(f).Equals("gamedata", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(f) : f; return up.Length <= 26 ? up : "…" + up.Substring(up.Length - 26); } try { return $"{Path.GetFileName(f)}（{DataPackage.Size(new FileInfo(f).Length)}）"; } catch (IOException) { return Path.GetFileName(f); } }
        static List<string> Found() { if (Windows) return GameFolder.Around(Here, 2).Where(d => GameData.Root == null || !Path.GetFullPath(d).Equals(GameData.Root, StringComparison.OrdinalIgnoreCase)).Take(3).ToList(); return DataPackage.Around(Application.persistentDataPath, 0).Take(4).ToList(); }
        /// The file dialog of the system. Nothing is chosen when the player closes it.
        IEnumerator Ask(Action<string> got)
        {
            yield return null; if (Answer != null) { got(Answer); Answer = null; yield break; } if (Windows) { try { got(FolderDialog.Open("请选择《仙剑奇侠传四》原始游戏文件夹根目录", GameData.Root != null ? Path.GetDirectoryName(GameData.Root) : Here)); } catch (Exception e) when (!(e is OutOfMemoryException)) { Error = e.Message; } yield break; }
            if (Application.platform == RuntimePlatform.Android) { AndroidDocument d = null; try { d = new AndroidDocument(); } catch (Exception e) { Error = "文件选择打不开：" + e.Message; yield break; } while (!d.Ready) yield return null; if (d.Error.Length > 0) Error = d.Error; got(d.File); yield break; } Error = "这个系统上请把数据放到：" + Application.persistentDataPath;
        }
        /// Where the unpacked data goes: beside the program, or into the folder of this user when that place is closed.
        static string Place()
        {
            string to = Arg("-installto"); if (to != null) return to; if (Windows && Application.platform == RuntimePlatform.WindowsPlayer) try { string t = Path.Combine(Here, ".pal4-write-" + Guid.NewGuid().ToString("N")); File.WriteAllText(t, ""); File.Delete(t); return Here; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } return Application.persistentDataPath;
        }
        /// Unpacks a package on other threads, checks every file, and writes down where the data is. A folder that is already unpacked is used where it lies.
        IEnumerator Bring(string file, bool running)
        {
            Installed = Error = ""; bool was = Busy; Busy = true; Debug.Log("[import] " + file); if (Directory.Exists(file)) { try { string d = GameFolder.Find(file); if (GameData.Root != null && d.Equals(GameData.Root, StringComparison.OrdinalIgnoreCase)) Error = "现在用的就是这个目录。"; else Remember(d); } catch (PackageException e) { Error = e.Message; } Busy = was; yield break; }
            DataPackage p = null; string to = null, error = null, place = Place(); bool stop = false; int workers = Mathf.Clamp(SystemInfo.processorCount - 2, 1, 4); float began = Time.realtimeSinceStartup; var panel = new Panel(Ui, () => { stop = true; if (p != null) p.Cancel = true; }); panel.Show("正在检查数据包……", Path.GetFileName(file), 0);
            Task work = Task.Run(() => { try { var q = DataPackage.File(file); p = q; if (stop) q.Cancel = true; to = q.Install(place, "PAL4", workers); } catch (OperationCanceledException) { error = "已经取消。"; } catch (PackageException e) { error = e.Message; } catch (UnauthorizedAccessException e) { error = "没有权限读写文件：" + e.Message; } catch (IOException e) { error = "读写文件出错：" + e.Message; } catch (Exception e) { error = e.GetType().Name + "：" + e.Message; } });
            while (!work.IsCompleted)
            {
                if (Main.Instance.Input.Cancel) { stop = true; if (p != null) p.Cancel = true; } DataPackage q = p; if (q != null && q.Total > 0) { long d = q.Done; float s = Time.realtimeSinceStartup - began, k = (float)(d / (double)q.Total); string left = s > 3 && k > 0.02f ? $"，大约还要 {Mathf.CeilToInt(s / k * (1 - k))} 秒" : ""; Share = k; panel.Show(stop ? "正在取消……" : "正在导入并校验游戏数据", $"{DataPackage.Size(d)} / {DataPackage.Size(q.Total)}{left}\n{q.Name}", k); } yield return null;
            }
            panel.Close(); Share = 0; if (to != null) { Debug.Log($"[import] {p.Wanted.Count} files, {p.Total} bytes, listed={p.Listed}, {Time.realtimeSinceStartup - began:0.0} s -> {to}"); Remember(to); } else { Error = error ?? "原因不明"; Debug.LogWarning("[import] " + Error); } Busy = was;
        }
        /* a test must not change where the real game looks */ void Remember(string folder) { if (Arg("-installto") != null || Arg("-autotest") != null) { GameData.First = folder; Installed = folder; return; } try { Directory.CreateDirectory(Application.persistentDataPath); File.WriteAllText(Pointer + ".tmp", folder); if (File.Exists(Pointer)) File.Delete(Pointer); File.Move(Pointer + ".tmp", Pointer); Installed = folder; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Error = "数据已经在 " + folder + "，但是记不下它的位置：" + e.Message; } }
        IEnumerator Choose(string text, IList<string> items, Action<int> done, int focus = 0) { bool ok = false; Ui.Choose(text, items, focus); Main.Instance.MenuDone(i => { done(i); ok = true; }); while (!ok) yield return null; }
        IEnumerator Tell(string text, string button) => Choose(text, new[] { button }, i => { });

        /// A bar with the state of the import, or of an update, and a way to stop it.
        internal sealed class Panel
        {
            readonly GameObject _o; readonly Text _head, _line; readonly RectTransform _bar; const float W = 420;
            public Panel(Ui ui, Action stop)
            {
                RectTransform layer = ui.Layer("import", out RectTransform s); _o = layer.gameObject; var back = _o.AddComponent<Picture>(); back.color = new Color(0, 0, 0, 0.6f); Sprite head = Atlas.Get("kuang20", "questionhead"), body = Atlas.Get("kuang20", "questionbody"), foot = Atlas.Get("kuang20", "questionfoot"); bool art = head != null && body != null && foot != null;
                if (art) { ui.Picture(s, head, 160, 196, 480, 60); ui.Picture(s, body, 160, 256, 480, 120); ui.Picture(s, foot, 160, 376, 480, 26); } else ui.Picture(s, null, 170, 200, 460, 190).color = new Color(0.03f, 0.13f, 0.17f, 0.96f); Color ink = art ? Ui.Ink : Color.white; _head = ui.Words(s, "", 190, 212, W, 30, 18, TextAnchor.MiddleCenter, ink); _line = ui.Words(s, "", 190, 288, W, 44, 13, TextAnchor.UpperCenter, ink);
                ui.Picture(s, null, 190, 260, W, 12).color = new Color(0, 0, 0, 0.6f); Picture b = ui.Picture(s, null, 190, 260, 0, 12); b.color = new Color(0.45f, 0.85f, 0.85f); _bar = b.rectTransform; ui.Plate(s, "取消", 340, 342, 120, 30, 16, stop);
            }
            public void Show(string head, string line, float share) { _head.text = head; if (_line.text != line) _line.text = line; _bar.sizeDelta = new Vector2(W * Mathf.Clamp01(share), 12); } public void Close() { if (_o != null) Destroy(_o); }
        }
        /// The file chooser of Android, by the small class in Plugins/Android. The large data package is read through its open file; smaller things are copied to the cache first and keep their names.
        internal sealed class AndroidDocument
        {
            public AndroidDocument(bool copy) : this(copy ? "copy" : "open", null, null) { } /* writes a file of the game to a place that the player chooses */ public AndroidDocument(string file, string name) : this("save", file, name) { }
            AndroidDocument(string way, string file, string name) { using (var u = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = u.GetStatic<AndroidJavaObject>("currentActivity")) { if (way == "save") _c.CallStatic("save", a, file, name); else if (way == "copy") _c.CallStatic("copy", a); else _c.CallStatic("open", a); } } public string Copied { get { string s = _c.CallStatic<string>("path"); return string.IsNullOrEmpty(s) ? null : s; } } public bool Saved => _c.CallStatic<int>("saved") != 0;
            readonly AndroidJavaClass _c = new AndroidJavaClass("com.pal4unity.game.DataPicker"); public AndroidDocument() : this(false) { }
            public bool Ready => _c.CallStatic<int>("state") != 0; public string Error => _c.CallStatic<string>("error") ?? ""; public string File { get { int fd = _c.CallStatic<int>("descriptor"); return fd < 0 ? null : "/proc/self/fd/" + fd; } }
        }
    }
}
