// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Packs: what a pack says about itself (manifest.json), which packs there are, which of them work, and how they come and go.
// The idea of a manifest with registered targets follows the scene packs of Pal3.Unity (https://github.com/0x7c13/Pal3.Unity, GPL-3.0); the formats are different.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Pal4.Core
{
    /// One thing a pack brings: for which part of the program, where it lies in the pack, and on which maps it is used (none named: on all).
    public sealed class PackEntry { public string Target, Source; public List<string> Maps = new List<string>(); public bool Fits(string map) => Maps.Count == 0 || map != null && Maps.Contains(map, StringComparer.OrdinalIgnoreCase); }

    public sealed class Pack
    {
        public string Id, Folder, Title, Version = "", About = "", /* the long introduction, with lines of its own */ Intro = ""; public int Pictures; public List<string> Requires = new List<string>(); public List<PackEntry> Entries = new List<PackEntry>();
        /// Whether the player wants it; why it does not work although it is wanted; whether that lies in the pack itself.
        public bool On, BuiltIn, Broken; public string Problem; public bool Works => On && Problem == null;
        public bool Is(string id) => Id.Equals(id, StringComparison.OrdinalIgnoreCase);
    }

    /// What an import did. Before: the version that was there; null when the pack is new. Aside: the folders of the old one.
    public sealed class PackImport { public Pack Pack; public string Folder, Before; public List<string> Aside = new List<string>(); }

    public static class PackFiles
    {
        public const string Manifest = "manifest.json", List = "sprites.txt", Sprites = "ui/sprites", Wind = "scene/wind", Wildlife = "scene/wildlife", Plants = "scene/plants", Surfaces = "scene/textures", Lights = "scene/surfaceart", Understory = "scene/understory", Litter = "scene/litter", Stones = "scene/stones", Borders = "scene/borders", Landform = "scene/landform", Outlines = "scene/geometry", Trees = "scene/trees", Clouds = "scene/clouds", Hair = "actor/hair", Attire = "actor/attire", Hero = "actor/hero", Skins = "actor/skins", Suffix = ".pal4pack", Game = "PAL4"; const string Early = "gamedatas/ui"; const int Format = 1, Longest = 1 << 20;
        /// The sharper interface is a pack of its own. Until 0.9.0 it was a part of the program and had another name.
        public const string Hd = "Pal4.Unity.HD", Older = "openpal4"; public static bool Sharp(string id) => Hd.Equals(id, StringComparison.OrdinalIgnoreCase);

        /// The parts of the program that take something from packs. A pack cannot add to them: it holds data, never code.
        sealed class Target { public string Name; public bool Folder, Ready; /* looks into the file; throws PackageException */ public Action<string> Check; }
        static readonly Dictionary<string, Target> Targets = new Dictionary<string, Target>(StringComparer.Ordinal)
        {
            { Sprites, new Target { Name = "界面图片", Folder = true, Ready = true } },
            { Wind, new Target { Name = "草木摆动", Ready = true, Check = t => WindFile.Parse(t) } },
            { Wildlife, new Target { Name = "飞鸟、蝴蝶和鱼", Ready = true, Check = t => WildlifeFile.Parse(t) } },
            { Plants, new Target { Name = "补草和野花", Ready = true, Check = t => PlantsFile.Parse(t) } },
            { Surfaces, new Target { Name = "地表与建筑材质", Ready = true, Check = t => SurfacesFile.Parse(t, false) } },
            { Lights, new Target { Name = "材质光影", Ready = true, Check = t => SurfacesFile.Parse(t, true) } },
            { Understory, new Target { Name = "树下草木", Ready = true, Check = t => ScatterFile.Parse(t, ScatterKind.Understory) } },
            { Litter, new Target { Name = "林间落叶", Ready = true, Check = t => ScatterFile.Parse(t, ScatterKind.Litter) } },
            { Stones, new Target { Name = "山野碎石", Ready = true, Check = t => ScatterFile.Parse(t, ScatterKind.Stones) } },
            { Borders, new Target { Name = "墙角植被", Ready = true, Check = t => ScatterFile.Parse(t, ScatterKind.Borders) } },
            { Landform, new Target { Name = "山川重塑", Ready = true, Check = t => ShapeFile.Parse(t, true) } },
            { Outlines, new Target { Name = "山崖与建筑轮廓", Ready = true, Check = t => ShapeFile.Parse(t, false) } },
            { Trees, new Target { Name = "树木重制", Ready = true, Check = t => TreesFile.Parse(t) } },
            { Clouds, new Target { Name = "体积云雾", Ready = true, Check = t => CloudsFile.Parse(t) } },
            { Hair, new Target { Name = "真实毛发", Ready = true, Check = t => HairFile.Parse(t) } },
            { Attire, new Target { Name = "服装与饰物质感", Ready = true, Check = t => AttireFile.Parse(t) } },
            { Hero, new Target { Name = "主角的皮肤、眼睛和动态", Ready = true, Check = t => HeroFile.Parse(t) } },
            { Skins, new Target { Name = "主角的高清贴图", Ready = true, Check = t => HeroPictures.Parse(t) } }
        };
        /// What a part of the program is called, for the player.
        public static string NameOf(string target) => Targets.TryGetValue(target, out Target t) ? t.Name : target;
        static readonly HashSet<string> Programs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".dll", ".com", ".scr", ".msi", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".jar", ".lnk", ".reg", ".so", ".dylib" };
        static readonly Regex Name = new Regex(@"\A[A-Za-z0-9](?:[A-Za-z0-9._-]{0,58}[A-Za-z0-9_-])?\z", RegexOptions.CultureInvariant), Number = new Regex(@"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z", RegexOptions.CultureInvariant), Map = new Regex(@"\A[A-Za-z0-9_]{1,16}/[A-Za-z0-9_]{1,16}\z", RegexOptions.CultureInvariant);

        // ---- what a pack says about itself
        static PackageException Wrong(string why) => new PackageException(Manifest + "：" + why);
        /// Reads the words of a manifest. Throws PackageException with words for the player.
        public static Pack Parse(string text)
        {
            if (text.IndexOf('\ufffd') >= 0) throw Wrong("请用 UTF-8 编码保存"); Dictionary<string, object> o; try { o = Json.Read(text) as Dictionary<string, object>; } catch (FormatException e) { throw Wrong(e.Message); } if (o == null) throw Wrong("最外层要用花括号");
            object At(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object v) ? v : null;
            string Words(Dictionary<string, object> d, string key, int most, bool must)
            {
                object v = At(d, key); if (v == null && !must) return ""; if (!(v is string s) || must && s.Trim().Length == 0) throw Wrong(v == null ? $"缺少“{key}”" : $"“{key}”要写成文字");
                s = s.Trim(); if (s.Length > most) throw Wrong($"“{key}”太长，最多 {most} 个字"); if (s.Any(c => char.IsControl(c) || c == '<' || c == '>' || c == '\u2028' || c == '\u2029')) throw Wrong($"“{key}”里有不允许的字符"); return s;
            }
            List<object> Items(Dictionary<string, object> d, string key, int most, bool must)
            {
                object v = At(d, key); if (v == null && !must) return new List<object>(); if (!(v is List<object> l)) throw Wrong(v == null ? $"缺少“{key}”" : $"“{key}”要写成方括号列表"); if (l.Count > most) throw Wrong($"“{key}”太多，最多 {most} 项"); return l;
            }
            string game = At(o, "game") as string; if (game == null && o.ContainsKey("games") || game != null && !game.Equals(Game, StringComparison.OrdinalIgnoreCase)) throw new PackageException("这不是《仙剑四》的插件。");
            object format = At(o, "formatVersion"); if (!(format is decimal n) || n < 1 || n != decimal.Truncate(n)) throw Wrong(format == null ? "缺少“formatVersion”" : "“formatVersion”要写成整数"); if (n > Format) throw new PackageException("这个插件要用更新版本的程序。"); if (game == null) throw Wrong("缺少“game”");
            var p = new Pack { Id = Words(o, "id", 60, true), Version = Words(o, "version", 20, true), Title = Words(o, "title", 40, true), About = Words(o, "description", 200, false) };
            if (At(o, "introduction") is object long_) { if (!(long_ is string s)) throw Wrong("“introduction”要写成文字"); s = s.Replace("\r", "").Trim(); if (s.Length > 2000) throw Wrong("“introduction”太长，最多 2000 个字"); if (s.Any(c => c != '\n' && char.IsControl(c) || c == '<' || c == '>')) throw Wrong("“introduction”里有不允许的字符"); p.Intro = s; }
            if (!Name.IsMatch(p.Id) || !Inside(p.Id)) throw Wrong("“id”只能用英文字母、数字、点、横线和下划线"); if (!Number.IsMatch(p.Version)) throw Wrong("“version”要写成 1.0.0 这样");
            foreach (object r in Items(o, "requires", 32, false)) { if (!(r is string s) || !Name.IsMatch(s)) throw Wrong("“requires”里要写插件的 id"); if (p.Is(s)) throw Wrong("“requires”里不能写自己"); if (!p.Requires.Contains(s, StringComparer.OrdinalIgnoreCase)) p.Requires.Add(s); }
            foreach (object x in Items(o, "entries", 256, true))
            {
                if (!(x is Dictionary<string, object> d)) throw Wrong("“entries”的每一项要用花括号"); var e = new PackEntry { Target = Words(d, "target", 60, true), Source = Words(d, "source", 180, true).Replace('\\', '/').TrimEnd('/') };
                if (!Targets.TryGetValue(e.Target, out Target t)) throw new PackageException($"这一版程序没有“{e.Target}”这个功能。"); if (!Inside(e.Source)) throw Wrong("“source”只能写插件里面的文件：" + e.Source); if (!t.Folder && !e.Source.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw Wrong($"“{e.Target}”的“source”要写 .json 文件");
                foreach (object m in Items(d, "maps", 1000, false)) { if (!(m is string s) || !Map.IsMatch(s)) throw Wrong("“maps”要写成 Q02/Q02 这样"); if (!e.Maps.Contains(s, StringComparer.OrdinalIgnoreCase)) e.Maps.Add(s); }
                if (d.ContainsKey("maps") && e.Maps.Count == 0) throw Wrong("“maps”是空的；要用在所有地图时请去掉这一项"); if (e.Target == Sprites && e.Maps.Count > 0) throw Wrong("界面图片不能分地图，请去掉“maps”"); if (e.Target == Sprites && p.Entries.Any(y => y.Target == Sprites)) throw Wrong("界面图片只能写一项"); p.Entries.Add(e);
            }
            if (p.Entries.Count == 0) throw Wrong("“entries”是空的"); return p;
        }

        /// Reads the pack in a folder; null when there is none. Throws PackageException with words for the player.
        public static Pack Read(string folder)
        {
            string file = Path.Combine(folder, Manifest); Pack p; if (File.Exists(file)) { if (new FileInfo(file).Length > Longest) throw Wrong("文件太大"); p = Parse(File.ReadAllText(file)); } else if (File.Exists(Path.Combine(folder, "gamedatas", "ui", List))) p = Before(folder); else return null; p.Folder = folder;
            foreach (PackEntry e in p.Entries) { string at = Place(p, e); if (Targets[e.Target].Folder ? !File.Exists(Path.Combine(at, List)) : !File.Exists(at)) throw new PackageException("插件里缺少文件：" + e.Source + (Targets[e.Target].Folder ? "/" + List : "")); if (Targets[e.Target].Check == null) continue; if (new FileInfo(at).Length > Longest) throw new PackageException(e.Source + "：文件太大"); try { Targets[e.Target].Check(File.ReadAllText(at)); } catch (PackageException x) { throw new PackageException(e.Source + "：" + x.Message); } }
            PackEntry ui = p.Entries.Find(e => e.Target == Sprites); if (ui != null) p.Pictures = File.ReadLines(Path.Combine(Place(p, ui), List)).Count(s => s.IndexOf('\t') > 0); return p;
        }
        public static string Place(Pack p, PackEntry e) => Path.Combine(p.Folder, e.Source.Replace('/', Path.DirectorySeparatorChar));

        /// Packs from before there was a manifest: they hold pictures of the interface, and pack.json or mod.json with a title.
        static Pack Before(string folder)
        {
            var p = new Pack { Id = Path.GetFileName(folder) }; p.Title = p.Id; p.Entries.Add(new PackEntry { Target = Sprites, Source = Early });
            foreach (string n in new[] { "pack.json", "mod.json" })
            {
                string f = Path.Combine(folder, n); if (!File.Exists(f) || new FileInfo(f).Length > 65536) continue; Dictionary<string, object> o; try { o = Json.Read(File.ReadAllText(f)) as Dictionary<string, object>; } catch (FormatException) { break; } if (o == null) break;
                string At(string key) => o.TryGetValue(key, out object v) && (v is string || v is decimal) ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : ""; string t = At("title").Length > 0 ? At("title") : At("name"); if (t.Length > 0) p.Title = t; p.Version = At("version"); p.About = At("description"); break;
            }
            if (Sharp(p.Id) || p.Is(Older)) { if (p.Title == p.Id) p.Title = "高清界面"; if (p.About.Length == 0) p.About = "标题、工具栏、人物面板等界面图片的高清版本。"; }
            /* they were first made for another program; here they are shown under the name of this one */ string Own(string s) => Regex.Replace(s, "open\\s*pal4", "Pal4.Unity", RegexOptions.IgnoreCase); p.Title = Own(p.Title); p.About = Own(p.About); return p;
        }

        // ---- which packs there are and which of them work
        /// All packs in the order in which they are asked: the first one that has something wins. Own packs come before those of the program, whatever the order says; one that it does not name comes after those it names.
        public static List<Pack> Look(string builtIn, IEnumerable<string> homes, IList<string> order, Func<Pack, bool> wanted)
        {
            var all = new List<Pack>(); var own = new List<Pack>(); if (builtIn != null) Gather(builtIn, own, new List<Pack>(), true);
            foreach (string home in homes) if (home != null) Gather(home, all, own, false);
            if (all.Any(p => Sharp(p.Id))) all.RemoveAll(p => p.Is(Older)); /* the same pack under its old name */ all.AddRange(own);
            int Rank(Pack p) { for (int i = 0; order != null && i < order.Count; i++) if (p.Is(order[i])) return i; return int.MaxValue; }
            all = all.OrderBy(p => p.BuiltIn).ThenBy(Rank).ToList(); foreach (Pack p in all) p.On = wanted(p); Judge(all); return all;
        }
        static void Gather(string home, List<Pack> into, List<Pack> reserved, bool builtIn)
        {
            string[] folders; try { if (!Directory.Exists(home)) return; folders = Directory.GetDirectories(home); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return; }
            int before = into.Count; foreach (string d in folders.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(d); if (name.StartsWith(".", StringComparison.Ordinal)) continue; Pack p; string why = null;
                try { p = Read(d); if (p == null) continue; } catch (PackageException e) { p = null; why = e.Message; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { p = null; why = "读不出来：" + e.Message; }
                if (p == null) p = new Pack { Id = name, Title = name }; p.Folder = d; p.BuiltIn = builtIn;
                if (why == null && reserved.Any(x => x.Is(p.Id))) why = "编号和内置插件相同：" + p.Id; int twin = why != null ? -1 : into.FindIndex(x => !x.Broken && x.Is(p.Id));
                /* an earlier place hides a later one; two in one place are an error */ if (twin >= 0) { if (twin < before) continue; why = $"编号和“{Path.GetFileName(into[twin].Folder)}”相同：{p.Id}"; } p.Broken = why != null; p.Problem = why; into.Add(p);
            }
        }
        /// A pack that needs another one works only together with it. The others are not touched by its trouble.
        static void Judge(List<Pack> all)
        {
            foreach (Pack p in all) if (!p.Broken) { List<string> not = p.Entries.Select(e => Targets[e.Target]).Where(t => !t.Ready).Select(t => t.Name).Distinct().ToList(); if (not.Count > 0 && p.Entries.All(e => !Targets[e.Target].Ready)) p.Problem = "这一版程序还不支持：" + string.Join("、", not); }
            for (bool more = true; more;)
            {
                more = false; foreach (Pack p in all) if (p.On && p.Problem == null) foreach (string need in p.Requires)
                        {
                            Pack q = all.Find(x => !x.Broken && x.Is(need)) ?? all.Find(x => x.Is(need)); if (q != null && q.Works) continue; p.Problem = q == null ? $"缺少需要的插件：{need}" : q.Problem != null ? $"需要的插件“{q.Title}”有问题" : q.BuiltIn ? $"需要先在画面设置里打开“{q.Title}”" : $"需要先启用“{q.Title}”"; more = true; break;
                        }
            }
        }
        /// What the working packs have for a part of the program on a map, the most important first.
        public static IEnumerable<(Pack pack, string path)> For(IEnumerable<Pack> all, string target, string map = null) { foreach (Pack p in all) if (p.Works) foreach (PackEntry e in p.Entries) if (e.Target == target && e.Fits(map)) yield return (p, Place(p, e)); }

        // ---- packs come and go
        /// A path that stays in the folder it is put to, with names that every system takes.
        public static bool Inside(string p) => p.Length > 0 && p.Length <= 180 && DataPackage.Safe(p.Replace('\\', '/'));

        /// Unpacks a ZIP into a folder of its own and gives it its name last. A pack with the same id gives way: its files go to the folder for removed packs.
        /// Throws PackageException with words for the player. May run on any thread.
        public static PackImport Install(string zip, string folder, IEnumerable<string> reserved = null)
        {
            const long most = 4L << 30; string stage = null; if (Path.GetExtension(zip).Equals(".pal3pack", StringComparison.OrdinalIgnoreCase)) throw new PackageException("这是《仙剑三》的插件，《仙剑四》不能用。"); Directory.CreateDirectory(folder);
            try
            {
                using (var a = new ZipArchive(new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read))
                {
                    string NameOf(ZipArchiveEntry e) => e.FullName.Replace('\\', '/'); int Deep(string n) => n.Count(c => c == '/'); List<string> Ends(string file) { var l = a.Entries.Select(NameOf).Where(n => n.Equals(file, StringComparison.OrdinalIgnoreCase) || n.EndsWith("/" + file, StringComparison.OrdinalIgnoreCase)).OrderBy(Deep).ThenBy(n => n.Length).ToList(); return l; }
                    string early = Early + "/" + List; List<string> manifests = Ends(Manifest), lists = Ends(early); if (manifests.Count == 0 && lists.Count == 0) throw new PackageException($"这不是仙剑四的插件：里面没有 {Manifest}，也没有 {early}。");
                    /* a file of that name deep in a pack of the early kind is its own matter */ string first = manifests.Count > 0 ? manifests[0] : null; if (first != null && lists.Count > 0 && Deep(first) > Deep(lists[0]) - 2) first = null; bool plain = first == null; if (!plain && manifests.Count > 1 && Deep(manifests[1]) == Deep(first)) throw new PackageException("压缩包里有几个插件，请分开导入。");
                    string root = plain ? lists[0].Substring(0, lists[0].Length - early.Length) : first.Substring(0, first.Length - Manifest.Length), id;
                    if (plain) { id = root.TrimEnd('/'); id = id.Substring(id.LastIndexOf('/') + 1); if (id.Length == 0) id = Path.GetFileNameWithoutExtension(zip); id = new string(id.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '-').ToArray()).Trim('-', '.'); if (id.Length == 0) id = "pack"; if (id.Length > 60) id = id.Substring(0, 60).TrimEnd('.'); }
                    else { ZipArchiveEntry e = a.Entries.First(x => NameOf(x) == first); if (e.Length > Longest) throw Wrong("文件太大"); using (var s = new StreamReader(e.Open(), Encoding.UTF8)) id = Parse(s.ReadToEnd()).Id; }
                    if (reserved != null && reserved.Contains(id, StringComparer.OrdinalIgnoreCase)) throw new PackageException("这个编号属于内置插件，不能导入：" + id);
                    long all = 0; var wanted = new List<ZipArchiveEntry>(); var had = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (ZipArchiveEntry e in a.Entries)
                    {
                        string n = NameOf(e); if (n.EndsWith("/", StringComparison.Ordinal) || !n.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; n = n.Substring(root.Length); if (!Inside(n)) throw new PackageException("插件里有不允许的文件名：" + n); if (Programs.Contains(Path.GetExtension(n))) throw new PackageException("插件里不能放程序：" + n); if (!had.Add(n)) throw new PackageException("插件里有重复的文件：" + n); all += e.Length; wanted.Add(e);
                    }
                    if (all > most || wanted.Count > 50000) throw new PackageException("插件太大了。");
                    stage = Path.Combine(folder, ".importing-" + Guid.NewGuid().ToString("N")); /* the name of an early pack is the name of its folder */ string made = Path.Combine(stage, id); Directory.CreateDirectory(made); foreach (ZipArchiveEntry e in wanted) { string to = Path.Combine(made, NameOf(e).Substring(root.Length)); Directory.CreateDirectory(Path.GetDirectoryName(to)); long n = 0; using (Stream s = e.Open()) using (var f = new FileStream(to, FileMode.CreateNew)) { var b = new byte[1 << 16]; for (int k; (k = s.Read(b, 0, b.Length)) > 0;) { n += k; if (n > e.Length) throw new PackageException("插件里的文件坏了：" + e.FullName); f.Write(b, 0, k); } } if (n != e.Length) throw new PackageException("插件里的文件坏了：" + e.FullName); }
                    var done = new PackImport { Pack = Read(made), Folder = Path.Combine(folder, id) }; Swap(made, done, folder); done.Pack.Folder = done.Folder; return done;
                }
            }
            catch (InvalidDataException) { throw new PackageException("这个文件不是完整的 ZIP。"); }
            finally { if (stage != null) try { Directory.Delete(stage, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        }
        /// The old folders go aside and the new one takes the place. When that fails, everything is put back.
        static void Swap(string made, PackImport done, string folder)
        {
            var old = new List<Pack>(); Gather(folder, old, new List<Pack>(), false); var from = new List<string>(); Pack was = old.Find(p => !p.Broken && p.Is(done.Pack.Id)); if (was != null) { done.Before = was.Version; from.Add(was.Folder); }
            /* whatever else has the name, such as a damaged copy, goes too */ if (Directory.Exists(done.Folder) && !from.Contains(done.Folder, StringComparer.OrdinalIgnoreCase)) { from.Add(done.Folder); done.Before = done.Before ?? ""; }
            int moved = 0; try { foreach (string d in from) { string to = Aside(d); Directory.Move(d, to); done.Aside.Add(to); moved++; } Directory.Move(made, done.Folder); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { while (moved-- > 0) Directory.Move(done.Aside[moved], from[moved]); throw new PackageException("旧版本换不下来，没有改动：" + e.Message); }
        }
        static string Aside(string d) { string home = Path.GetDirectoryName(d) + "-removed", to = Path.Combine(home, Path.GetFileName(d) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); Directory.CreateDirectory(home); string free = to; for (int i = 2; Directory.Exists(free); i++) free = to + "-" + i; return free; }
        /// Takes a pack out of use. The files are kept in a folder beside the packs.
        public static string Remove(Pack p) { if (p.BuiltIn) throw new PackageException("内置插件只能停用，不能卸载。"); string to = Aside(p.Folder); Directory.Move(p.Folder, to); return to; }
    }
}
