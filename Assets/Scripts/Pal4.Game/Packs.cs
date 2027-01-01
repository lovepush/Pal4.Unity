// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The packs of this player: where they lie, which are wanted and in which order, and the pictures of the interface that they bring. What a pack is stands in PackFiles.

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
    public static class Packs
    {
        static List<Pack> _all; static Dictionary<string, string> _pictures;
        /// Sharper versions of pictures that the list does not name.
        static readonly string[,] More = { { "biaoti30/LOGO", "skins/main-menu-logo-hd.tga" }, { "kuang0/tianhe1", "skins/role-status-panel-0-hd.tga" }, { "kuang0/hanlinsha1", "skins/role-status-panel-1-hd.tga" }, { "kuang0/liumenli1", "skins/role-status-panel-2-hd.tga" }, { "kuang0/ziying1", "skins/role-status-panel-3-hd.tga" }, { "jingquedianji0/xinzeng1", "skins/new-badge-0.tga" }, { "jingquedianji0/xinzeng2a", "skins/new-badge-1.tga" }, { "jingquedianji0/xinzeng2b", "skins/new-badge-hover-b.tga" }, { "jingquedianji0/xinzeng3", "skins/new-badge-2.tga" }, { "jingquedianji0/xinzeng4", "skins/new-badge-3.tga" } };
        /// Where packs of the player go: beside the program, or into the folder of this user when that place is closed. The folder of the original game is left as it is.
        public static string Folder { get { if (_folder == null) { _folder = Path.Combine(Application.persistentDataPath, "mods"); if (Test != null) _folder = Test; else if (Application.platform == RuntimePlatform.WindowsPlayer) try { string here = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath) ?? "."), t = Path.Combine(here, ".pal4-write-" + Guid.NewGuid().ToString("N")); File.WriteAllText(t, ""); File.Delete(t); _folder = Path.Combine(here, "mods"); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } } return _folder; } }
        static string _folder; /* a test keeps its packs apart */ public static string Test { get => _test; set { _test = value; _folder = null; Forget(); } } static string _test;
        /// Earlier versions kept packs beside the data.
        static string Beside => GameData.Root == null || _test != null ? null : Path.Combine(Path.GetDirectoryName(GameData.Root) ?? "", "mods");
        /// Packs that come with the program. On Android they lie inside the APK and are taken out of it once for every version.
        static string BuiltIn => _test != null ? _test + "-builtin" : Packed ? Path.Combine(Application.persistentDataPath, "packs-builtin") : Path.Combine(Application.streamingAssetsPath, "packs");
        static bool Packed => Application.platform == RuntimePlatform.Android;
        /// Before the first look at the packs. A folder that is not whole has no stamp and is made anew.
        public static void Unpack()
        {
            Settle(); if (!Packed) return; string to = BuiltIn, stamp = Path.Combine(to, ".stamp"), apk = Application.dataPath; try
            {
                var f = new FileInfo(apk); string now = $"{Application.version} {f.Length} {f.LastWriteTimeUtc.Ticks}"; if (File.Exists(stamp) && File.ReadAllText(stamp) == now) return; int n = Unpack(apk, to); File.WriteAllText(stamp, now); Debug.Log($"[pack] {n} files taken out of the program");
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogError("[pack] the packs of the program: " + e); }
        }
        public static int Unpack(string apk, string to)
        {
            const string inside = "assets/packs/"; int n = 0; if (Directory.Exists(to)) Directory.Delete(to, true); using ZipArchive z = ZipFile.OpenRead(apk); foreach (ZipArchiveEntry e in z.Entries)
            {
                if (!e.FullName.StartsWith(inside, StringComparison.Ordinal) || e.FullName.EndsWith("/", StringComparison.Ordinal)) continue; string name = e.FullName.Substring(inside.Length); if (!PackFiles.Inside(name)) continue; string path = Path.Combine(to, name); Directory.CreateDirectory(Path.GetDirectoryName(path)); using Stream from = e.Open(); using FileStream file = File.Create(path); from.CopyTo(file); n++;
            }
            return n;
        }
        /// The main switch of what the program adds to the scenes. The packs of the program stand among the settings of the picture, not in the list of packs.
        public static bool Scenery { get => PlayerPrefs.GetInt(Options.Root + "scenery", 1) != 0; set { PlayerPrefs.SetInt(Options.Root + "scenery", value ? 1 : 0); PlayerPrefs.Save(); Forget(); } }
        /// Three packs of the program are for people, not for scenes; their switches are Options.Hair, Options.Attire and those of the party (Options.HeroSkin and the ones beside it).
        const string HairId = "base-hair", AttireId = "base-attire", HeroId = "base-hero"; static bool Apart(Pack p) => p.BuiltIn && (p.Is(HairId) || p.Is(AttireId) || p.Is(HeroId));
        static readonly string[] Rows = { "base-wind", "base-meadow", "base-trees", "base-understory", "base-borders", "base-litter", "base-landform", "base-cliffs", "base-stones", "base-terrain", "base-surfaceart", "base-clouds", "base-wildlife" };
        /// What the program adds to the scenes, in the order of the settings; one that the rows do not name comes last.
        public static List<Pack> Scenes => All.Where(p => p.BuiltIn && !Apart(p)).OrderBy(p => { int i = Array.FindIndex(Rows, p.Is); return i < 0 ? Rows.Length : i; }).ToList();
        /// The packs that the player brought, the most important first; and a pack of the program by its id.
        public static List<Pack> Brought => All.Where(p => !p.BuiltIn).ToList(); public static Pack Find(string id) => All.Find(p => p.BuiltIn && p.Is(id));
        /// Until 1.1.3 the packs of the program were switched in the list of packs: what was off there stays off. Done once for every player.
        public static void Settle()
        {
            string done = Options.Root + "packsettled"; if (PlayerPrefs.GetInt(done, 0) != 0) return; bool all = Master; if (!all) PlayerPrefs.SetInt(Options.Root + "scenery", 0);
            foreach (var (id, key) in new[] { (HairId, "hair"), (AttireId, "attire") }) { if (!all || !Chosen(id)) PlayerPrefs.SetInt(Options.Root + key, 0); PlayerPrefs.DeleteKey(Key(id)); }
            PlayerPrefs.SetInt(done, 1); PlayerPrefs.Save(); Options.ClearCache(); Forget();
        }
        /// The main switch of the packs that the player brought.
        public static bool Master { get => PlayerPrefs.GetInt(Options.Root + "packs", 1) != 0; set { PlayerPrefs.SetInt(Options.Root + "packs", value ? 1 : 0); PlayerPrefs.Save(); Forget(); } }
        /// All packs, the most important first.
        public static List<Pack> All { get { if (_all == null) { _all = PackFiles.Look(BuiltIn, new[] { Folder, Beside }, Order, Wanted); foreach (Pack p in _all) if (p.Problem != null && p.On) Debug.LogWarning($"[pack] {p.Id}: {p.Problem}"); } return _all; } }
        static string Key(string id) => Options.Root + "pack." + id;
        static bool Wanted(Pack p) => !p.BuiltIn ? Chosen(p.Id) : Apart(p) || Scenery && Chosen(p.Id);
        /// The own switch of a pack, whatever the main switches say.
        public static bool Wants(Pack p) => !Apart(p) ? Chosen(p.Id) : p.Is(HairId) ? Options.Hair : p.Is(HeroId) ? Options.HeroAny : Options.Attire;
        static bool Chosen(string id) => PlayerPrefs.GetInt(Key(id), /* it was switched under its old name */ PackFiles.Sharp(id) ? PlayerPrefs.GetInt(Key(PackFiles.Older), 1) : 1) != 0;
        public static void Turn(Pack p, bool on) { if (Apart(p)) { if (p.Is(HairId)) Options.Hair = on; else if (p.Is(HeroId)) Options.HeroAny = on; else Options.Attire = on; return; } PlayerPrefs.SetInt(Key(p.Id), on ? 1 : 0); PlayerPrefs.Save(); Forget(); }
        /// The ids in the order the player gave them; a name of a folder cannot have the sign between them.
        static string[] Order { get => PlayerPrefs.GetString(Options.Root + "packorder", "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); set { PlayerPrefs.SetString(Options.Root + "packorder", string.Join("|", value)); PlayerPrefs.Save(); Forget(); } }
        /// Changes places with a neighbour in the list of the packs that were brought. False at the end of the list.
        public static bool Move(Pack p, int by) { List<Pack> l = Brought; int i = l.IndexOf(p), to = i + by; if (i < 0 || to < 0 || to >= l.Count) return false; l.RemoveAt(i); l.Insert(to, p); Order = l.Select(x => x.Id).ToArray(); return true; }
        /// What the working packs have for a part of the program on a map, the most important first. Nothing with the original look.
        public static IEnumerable<(Pack pack, string path)> For(string target, string map = null) => Visuals.Enhanced ? PackFiles.For(Master ? All : All.Where(p => p.BuiltIn), target, map) : Enumerable.Empty<(Pack, string)>();
        /// Whether pictures of packs are drawn at all: that is a part of the enhanced look, and only the player brings such packs.
        public static bool Used => Master && Visuals.Enhanced;
        /// Everything is looked for anew, also the pictures that are already drawn somewhere.
        public static void Forget() { _all = null; _pictures = null; Heroes.Forget(); Atlas.Forget(); }
        /// A file of the first pack that is switched on and has it. Null when no pack is used.
        public static string Whole(string inside) { foreach (var (_, ui) in For(PackFiles.Sprites)) { string f = Path.Combine(ui, inside); if (File.Exists(f)) return f; } return null; }
        /// The file with the picture of an atlas, or null.
        public static string Picture(string set, string image)
        {
            if (!Used) return null; if (_pictures == null)
            {
                _pictures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var (p, ui) in For(PackFiles.Sprites))
                {
                    for (int i = 0; i < More.GetLength(0); i++) { string f = Path.Combine(ui, More[i, 1]); if (!_pictures.ContainsKey(More[i, 0]) && File.Exists(f)) _pictures[More[i, 0]] = f; }
                    try { foreach (string s in File.ReadLines(Path.Combine(ui, PackFiles.List), Encoding.UTF8)) { int t = s.IndexOf('\t'), at = s.IndexOf("set:", StringComparison.Ordinal), m = s.IndexOf(" image:", StringComparison.Ordinal); if (at < 0 || m < at || t < m) continue; string k = s.Substring(at + 4, m - at - 4) + "/" + s.Substring(m + 7, t - m - 7).Trim(), to = s.Substring(t + 1).Trim(); if (_pictures.ContainsKey(k) || !PackFiles.Inside(to)) continue; _pictures[k] = Path.Combine(ui, to); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning($"[pack] {p.Id}: {e.Message}"); }
                }
            }
            return _pictures.TryGetValue(set + "/" + image, out string r) ? r : null;
        }

        /// The ids that an imported pack may not have. Asked before the import, which runs on another thread.
        public static string[] Reserved => All.Where(p => p.BuiltIn).Select(p => p.Id).ToArray();
        /// After an import: a new pack goes to the top, so that what was just chosen is seen; one that was there keeps its place and its switch. Returns the pack as it is now.
        public static Pack Came(PackImport i)
        {
            Forget(); if (i.Before == null && All.Count > 1) { string id = i.Pack.Id; Order = new[] { id }.Concat(All.Where(p => !p.Is(id)).Select(p => p.Id)).ToArray(); } return All.Find(p => !p.Broken && p.Is(i.Pack.Id));
        }
        /// Takes a pack out of use. The files are kept in a folder beside mods.
        public static string Remove(Pack p)
        {
            string to = PackFiles.Remove(p); if (!All.Any(x => x != p && x.Is(p.Id))) { PlayerPrefs.DeleteKey(Key(p.Id)); string[] left = Order.Where(x => !p.Is(x)).ToArray(); if (left.Length != Order.Length) Order = left; } Forget(); return to;
        }
    }
}
