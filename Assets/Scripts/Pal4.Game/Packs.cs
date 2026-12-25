// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Picture packs: folders of mods/ beside the program (gamedatas/ui/sprites.txt and the pictures it names). None comes with the program.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed class Pack
    {
        public string Id, Folder, Title, Version = "", About = ""; public int Pictures; public string Ui => Path.Combine(Folder, "gamedatas", "ui");
        public bool On { get => PlayerPrefs.GetInt(Options.Root + "pack." + Id, /* it was switched under its old name */ Packs.Sharp(Id) ? PlayerPrefs.GetInt(Options.Root + "pack." + Packs.Older, 1) : 1) != 0; set { PlayerPrefs.SetInt(Options.Root + "pack." + Id, value ? 1 : 0); PlayerPrefs.Save(); Packs.Forget(); } }
    }

    public static class Packs
    {
        [Serializable] sealed class Words { public string title = "", name = "", version = "", description = ""; }
        static List<Pack> _all; static Dictionary<string, string> _pictures; const string List = "sprites.txt";
        /// Sharper versions of pictures that the list does not name.
        static readonly string[,] More = { { "biaoti30/LOGO", "skins/main-menu-logo-hd.tga" }, { "kuang0/tianhe1", "skins/role-status-panel-0-hd.tga" }, { "kuang0/hanlinsha1", "skins/role-status-panel-1-hd.tga" }, { "kuang0/liumenli1", "skins/role-status-panel-2-hd.tga" }, { "kuang0/ziying1", "skins/role-status-panel-3-hd.tga" }, { "jingquedianji0/xinzeng1", "skins/new-badge-0.tga" }, { "jingquedianji0/xinzeng2a", "skins/new-badge-1.tga" }, { "jingquedianji0/xinzeng2b", "skins/new-badge-hover-b.tga" }, { "jingquedianji0/xinzeng3", "skins/new-badge-2.tga" }, { "jingquedianji0/xinzeng4", "skins/new-badge-3.tga" } };
        /// The sharper interface is a pack of its own. Until 0.9.0 it was a part of the program and had another name.
        public const string Hd = "Pal4.Unity.HD", Older = "openpal4"; public static bool Sharp(string id) => id.Equals(Hd, StringComparison.OrdinalIgnoreCase);
        /// Where packs of the player go: beside the program, or into the folder of this user when that place is closed. The folder of the original game is left as it is.
        public static string Folder { get { if (_folder == null) { _folder = Path.Combine(Application.persistentDataPath, "mods"); if (Test != null) _folder = Test; else if (Application.platform == RuntimePlatform.WindowsPlayer) try { string here = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath) ?? "."), t = Path.Combine(here, ".pal4-write-" + Guid.NewGuid().ToString("N")); File.WriteAllText(t, ""); File.Delete(t); _folder = Path.Combine(here, "mods"); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } } return _folder; } }
        static string _folder; /* a test keeps its packs apart */ public static string Test { get => _test; set { _test = value; _folder = null; Forget(); } } static string _test;
        /// Earlier versions kept packs beside the data.
        static string Beside => GameData.Root == null || _test != null ? null : Path.Combine(Path.GetDirectoryName(GameData.Root) ?? "", "mods");
        public static bool Master { get => PlayerPrefs.GetInt(Options.Root + "packs", 1) != 0; set { PlayerPrefs.SetInt(Options.Root + "packs", value ? 1 : 0); PlayerPrefs.Save(); Forget(); } }
        public static List<Pack> All { get { if (_all == null) _all = Find(); return _all; } }
        /// Whether pictures of packs are drawn at all: that is a part of the enhanced look.
        public static bool Used => Master && Visuals.Enhanced;
        /// Everything is looked for anew, also the pictures that are already drawn somewhere.
        public static void Forget() { _all = null; _pictures = null; Atlas.Forget(); }
        static List<Pack> Find()
        {
            var l = new List<Pack>(); foreach (string home in new[] { Folder, Beside })
                try { if (home == null || !Directory.Exists(home)) continue; foreach (string d in Directory.GetDirectories(home).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) { var p = new Pack { Id = Path.GetFileName(d), Folder = d }; if (p.Id.StartsWith(".", StringComparison.Ordinal) || l.Any(x => x.Id.Equals(p.Id, StringComparison.OrdinalIgnoreCase)) || !File.Exists(Path.Combine(p.Ui, List))) continue; Describe(p); l.Add(p); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("packs: " + e.Message); }
            if (l.Any(p => Sharp(p.Id))) l.RemoveAll(p => p.Id.Equals(Older, StringComparison.OrdinalIgnoreCase)); /* the same pack under its old name */ return l;
        }
        /// Packs were first made for another program; here they are shown under the name of this one.
        static string Own(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "open\\s*pal4", "Pal4.Unity", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static void Describe(Pack p)
        {
            p.Title = p.Id; foreach (string n in new[] { "pack.json", "mod.json" }) { string f = Path.Combine(p.Folder, n); if (!File.Exists(f) || new FileInfo(f).Length > 65536) continue; try { Words w = JsonUtility.FromJson<Words>(File.ReadAllText(f)); if (w == null) continue; string t = w.title.Length > 0 ? w.title : w.name; if (t.Length > 0) p.Title = t; p.Version = w.version; p.About = w.description; } catch (ArgumentException e) { Debug.LogWarning(f + ": " + e.Message); } break; }
            if (Sharp(p.Id) || p.Id.Equals(Older, StringComparison.OrdinalIgnoreCase)) { if (p.Title == p.Id) p.Title = "高清界面"; if (p.About.Length == 0) p.About = "标题、工具栏、人物面板等界面图片的高清版本。"; } p.Title = Own(p.Title); p.About = Own(p.About); try { p.Pictures = File.ReadLines(Path.Combine(p.Ui, List)).Count(s => s.IndexOf('\t') > 0); } catch (IOException) { }
        }
        /// A file of the first pack that is switched on and has it. Null when no pack is used.
        public static string Whole(string inside) { if (!Used) return null; foreach (Pack p in All) { if (!p.On) continue; string f = Path.Combine(p.Ui, inside); if (File.Exists(f)) return f; } return null; }
        /// The file with the picture of an atlas, or null.
        public static string Picture(string set, string image)
        {
            if (!Used) return null; if (_pictures == null)
            {
                _pictures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); for (int i = 0; i < More.GetLength(0); i++) { string f = Whole(More[i, 1]); if (f != null) _pictures[More[i, 0]] = f; }
                foreach (Pack p in All) { if (!p.On) continue; try { foreach (string s in File.ReadLines(Path.Combine(p.Ui, List), Encoding.UTF8)) { int t = s.IndexOf('\t'), at = s.IndexOf("set:", StringComparison.Ordinal), m = s.IndexOf(" image:", StringComparison.Ordinal); if (at < 0 || m < at || t < m) continue; string k = s.Substring(at + 4, m - at - 4) + "/" + s.Substring(m + 7, t - m - 7).Trim(), to = s.Substring(t + 1).Trim(); if (_pictures.ContainsKey(k) || !Inside(to)) continue; _pictures[k] = Path.Combine(p.Ui, to); } } catch (IOException e) { Debug.LogWarning($"pack {p.Id}: {e.Message}"); } }
            }
            return _pictures.TryGetValue(set + "/" + image, out string r) ? r : null;
        }
        static bool Inside(string p) { if (p.Length == 0 || p.Length > 180 || Path.IsPathRooted(p)) return false; foreach (string s in p.Split('/', '\\')) { if (s.Length == 0 || s == "." || s == ".." || s.EndsWith(".", StringComparison.Ordinal) || s.EndsWith(" ", StringComparison.Ordinal)) return false; foreach (char c in s) if (c < 32 || "<>:\"|?*".IndexOf(c) >= 0) return false; } return true; }

        /// Unpacks a ZIP into a folder of its own and gives it its name last. Returns the pack; throws PackageException with words for the player. May run on any thread; call Forget afterwards.
        public static string Install(string zip, string folder)
        {
            const long most = 4L << 30; const string need = "gamedatas/ui/" + List; string stage = null; Directory.CreateDirectory(folder);
            try
            {
                using (var a = new ZipArchive(new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read))
                {
                    string Name(ZipArchiveEntry e) => e.FullName.Replace('\\', '/'); ZipArchiveEntry key = a.Entries.Where(e => Name(e).Equals(need, StringComparison.OrdinalIgnoreCase) || Name(e).EndsWith("/" + need, StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.FullName.Length).FirstOrDefault(); if (key == null) throw new PackageException("这不是仙剑四的画面插件：里面没有 " + need + "。");
                    string root = Name(key).Substring(0, Name(key).Length - need.Length), id = root.TrimEnd('/'); id = id.Substring(id.LastIndexOf('/') + 1); if (id.Length == 0) id = Path.GetFileNameWithoutExtension(zip); id = new string(id.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '-').ToArray()).Trim('-', '.'); if (id.Length == 0) id = "pack"; if (id.Length > 60) id = id.Substring(0, 60).TrimEnd('.');
                    long all = 0; var wanted = new List<ZipArchiveEntry>(); foreach (ZipArchiveEntry e in a.Entries) { string n = Name(e); if (n.EndsWith("/", StringComparison.Ordinal) || !n.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; if (!Inside(n.Substring(root.Length))) throw new PackageException("插件里有不允许的文件名：" + n); all += e.Length; wanted.Add(e); } if (all > most || wanted.Count > 50000) throw new PackageException("插件太大了。");
                    stage = Path.Combine(folder, ".importing-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage); foreach (ZipArchiveEntry e in wanted) { string to = Path.Combine(stage, Name(e).Substring(root.Length)); Directory.CreateDirectory(Path.GetDirectoryName(to)); long n = 0; using (Stream s = e.Open()) using (var f = new FileStream(to, FileMode.CreateNew)) { var b = new byte[1 << 16]; for (int k; (k = s.Read(b, 0, b.Length)) > 0;) { n += k; if (n > e.Length) throw new PackageException("插件里的文件坏了：" + e.FullName); f.Write(b, 0, k); } } if (n != e.Length) throw new PackageException("插件里的文件坏了：" + e.FullName); }
                    string end = Path.Combine(folder, id); for (int i = 2; Directory.Exists(end); i++) end = Path.Combine(folder, id + "-" + i); Directory.Move(stage, end); stage = null; return end;
                }
            }
            catch (InvalidDataException) { throw new PackageException("这个文件不是完整的 ZIP。"); }
            finally { if (stage != null) try { Directory.Delete(stage, true); } catch (IOException) { } }
        }
        /// Takes a pack out of use. The files are kept in a folder beside mods.
        public static string Remove(Pack p) { string aside = Path.GetDirectoryName(p.Folder) + "-removed"; Directory.CreateDirectory(aside); string to = Path.Combine(aside, p.Id + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); for (int i = 2; Directory.Exists(to); i++) to += "-" + i; Directory.Move(p.Folder, to); PlayerPrefs.DeleteKey(Options.Root + "pack." + p.Id); Forget(); return to; }
    }
}
