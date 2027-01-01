// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Behaviour follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// The saved part of a game.
    [Serializable] public sealed class GameState
    {
        public int Version = 1; public int[] Shared = new int[64]; public string World = "", Scene = "", Variant = "", Place = ""; public Vector3 Position; public float Yaw; public int Leader, CameraMode, Money; public bool[] Team = { true, false, false, false }; public List<Flag> Flags = new List<Flag>(), Items = new List<Flag>(); public double Seconds; public string Saved = "", Legs = "";
        [NonSerialized] Dictionary<string, Flag> _f, _i; [NonSerialized] public int Revision; /* read from the copy before the last one, because the file is broken */ [NonSerialized] public bool Restored;
        static Dictionary<string, Flag> Index(List<Flag> l) { var d = new Dictionary<string, Flag>(); foreach (Flag f in l) d[f.Key] = f; return d; }
        static void Put(List<Flag> l, Dictionary<string, Flag> d, string k, int v) { if (d.TryGetValue(k, out Flag f)) f.Value = v; else { f = new Flag { Key = k, Value = v }; l.Add(f); d[k] = f; } }
        public int Get(string k, int fallback) => (_f ??= Index(Flags)).TryGetValue(k, out Flag f) ? f.Value : fallback; public void Set(string k, int v) { Put(Flags, _f ??= Index(Flags), k, v); Revision++; }
        public int Count(int id) => (_i ??= Index(Items)).TryGetValue(id.ToString(), out Flag f) ? f.Value : 0; public void Give(int id, int n) => GiveMany(id, n);
        void GiveMany(int id, int n) { if (n > 0) { int k = Get("new/next", 0) + 1; Set("new/next", k); Set("new/" + id, k); } Put(Items, _i ??= Index(Items), id.ToString(), Mathf.Clamp(Count(id) + n, 0, 99)); Revision++; }
        /// Puts back what was only taken out of the bag for a while: it is nothing new.
        public void Return(int id) { Put(Items, _i ??= Index(Items), id.ToString(), Mathf.Clamp(Count(id) + 1, 0, 99)); Revision++; }
        /* things and pieces of equipment are looked at in pages of their own */ static string Seen(bool gear) => gear ? "new/seen/gear" : "new/seen/things"; public bool Fresh(int id, bool gear) => Get("new/" + id, 0) > Get(Seen(gear), 0);
        /// What came into the bag and has not been looked at yet, newest first. The original keeps the last six of each kind.
        public List<Flag> Recent(bool gear, Func<int, bool> of) { var l = new List<Flag>(); foreach (Flag f in Items) if (f.Value > 0 && int.TryParse(f.Key, out int id) && Fresh(id, gear) && of(id)) l.Add(f); l.Sort((a, b) => Get("new/" + b.Key, 0).CompareTo(Get("new/" + a.Key, 0))); if (l.Count > 6) l.RemoveRange(6, l.Count - 6); return l; }
        /// From now on only what comes later is new.
        public void Look(bool gear) => Set(Seen(gear), Get("new/next", 0));
        /// Tests point this elsewhere so that they never touch a real save.
        public static string Folder; static string Root => Folder ?? Application.persistentDataPath; static string PathOf(int slot) => Path.Combine(Root, slot == 0 ? "save.json" : $"save{slot}.json"); static string PictureOf(int slot) => Path.ChangeExtension(PathOf(slot), ".jpg");
        public static bool At(int slot) => File.Exists(PathOf(slot)); public static int Newest { get { int best = 0; DateTime t = DateTime.MinValue; for (int i = 0; i < 100; i++) if (At(i) && File.GetLastWriteTimeUtc(PathOf(i)) is DateTime d && d > t) { t = d; best = i; } return best; } }
        /// When the newest of them was written.
        public static DateTime? Latest => At(Newest) ? File.GetLastWriteTime(PathOf(Newest)) : (DateTime?)null;
        public void Save(int slot = 0) { string f = PathOf(slot); Saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm"); Put(f, JsonUtility.ToJson(this), Readable(f)); }
        /// Writes a file so that the old one stays whole until the new one lies on the disk. A broken old one does not take the place of its good copy.
        internal static void Put(string f, string text, bool copy) { using (var s = new FileStream(f + ".tmp", FileMode.Create, FileAccess.Write)) { byte[] b = new System.Text.UTF8Encoding(false).GetBytes(text); s.Write(b, 0, b.Length); s.Flush(true); } if (!File.Exists(f)) File.Move(f + ".tmp", f); else File.Replace(f + ".tmp", f, copy ? f + ".bak" : null); }
        static bool Readable(string f) { if (!File.Exists(f)) return false; try { Parse(f); return true; } catch (Exception e) when (!(e is OutOfMemoryException)) { return false; } }
        public static string Home => Root;
        /// Copies a save from elsewhere to the first free place. Returns the place, or -1 when all are taken.
        /// Every save with its picture in one new ZIP in that folder. The ZIP is read again before it gets its name; the saves are only read.
        public static string Export(string folder, out int count)
        {
            count = 0; Directory.CreateDirectory(folder); string stem = Path.Combine(folder, "PAL4.Unity存档_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")), end = stem + ".zip"; for (int i = 2; File.Exists(end); i++) end = $"{stem}_{i}.zip"; string stage = end + ".tmp"; var sizes = new Dictionary<string, long>();
            try
            {
                using (var z = new System.IO.Compression.ZipArchive(new FileStream(stage, FileMode.CreateNew), System.IO.Compression.ZipArchiveMode.Create))
                    for (int i = 0; i < 100; i++) foreach (string f in new[] { PathOf(i), PictureOf(i) })
                    {
                        if (!File.Exists(PathOf(i)) || !File.Exists(f)) continue; string n = Path.GetFileName(f); var e = z.CreateEntry(n, System.IO.Compression.CompressionLevel.Optimal); e.LastWriteTime = File.GetLastWriteTime(f); using (Stream to = e.Open()) using (var from = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { from.CopyTo(to); sizes[n] = from.Length; } if (f == PathOf(i)) count++;
                    }
                if (count == 0) throw new IOException("还没有存档"); using (var z = System.IO.Compression.ZipFile.OpenRead(stage)) { if (z.Entries.Count != sizes.Count) throw new IOException("压缩包不完整"); var b = new byte[1 << 16]; foreach (var e in z.Entries) { long n = 0; using (Stream s = e.Open()) for (int k; (k = s.Read(b, 0, b.Length)) > 0;) n += k; if (!sizes.TryGetValue(e.FullName, out long want) || n != want) throw new IOException("压缩包不完整：" + e.FullName); } }
                File.Move(stage, end); return end;
            }
            finally { if (File.Exists(stage)) File.Delete(stage); }
        }
        // ---- saves of the original game: N.dat with N.png beside it
        static byte[] Json(GameState s) => new System.Text.UTF8Encoding(false).GetBytes(JsonUtility.ToJson(s));
        static byte[] Redraw(byte[] picture, int w, int h, bool png)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); Texture2D to = null; RenderTexture r = null, was = RenderTexture.active; try
            {
                if (picture == null || !t.LoadImage(picture)) return null; if (w == 0) { w = t.width; h = t.height; } r = RenderTexture.GetTemporary(w, h, 0); Graphics.Blit(t, r); RenderTexture.active = r; to = new Texture2D(w, h, TextureFormat.RGB24, false); to.ReadPixels(new Rect(0, 0, w, h), 0, 0); if (!png) return to.EncodeToJPG(90);
                Color32[] c = to.GetPixels32(); var full = new Texture2D(w, h, TextureFormat.RGBA32, false); for (int i = 0; i < c.Length; i++) c[i].a = 255; full.SetPixels32(c); byte[] b = full.EncodeToPNG(); UnityEngine.Object.Destroy(full); return b;
            }
            finally { RenderTexture.active = was; if (r != null) RenderTexture.ReleaseTemporary(r); UnityEngine.Object.Destroy(t); if (to != null) UnityEngine.Object.Destroy(to); }
        }
        /// The size of the pictures in the list of the original.
        const int OldWidth = 98, OldHeight = 75;
        /// Every save as one of the original, with its picture, in one new ZIP in that folder. What could not be turned is told in <paramref name="left"/>.
        public static string ExportOfficial(string folder, out int count, out List<string> left)
        {
            count = 0; left = new List<string>(); Directory.CreateDirectory(folder); string stem = Path.Combine(folder, "仙剑四官方存档_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")), end = stem + ".zip"; for (int i = 2; File.Exists(end); i++) end = $"{stem}_{i}.zip"; string stage = end + ".tmp"; var turn = new OfficialSaves(Main.Instance);
            try
            {
                using (var z = new System.IO.Compression.ZipArchive(new FileStream(stage, FileMode.CreateNew), System.IO.Compression.ZipArchiveMode.Create)) for (int i = 0; i < 100; i++)
                {
                    if (!At(i)) continue; byte[] b; try { b = turn.Give(Load(i)).Write(); if (!OfficialSave.Read(b).Write().AsSpan().SequenceEqual(b)) throw new InvalidDataException("写出的内容不完整"); } catch (Exception e) when (!(e is OutOfMemoryException)) { left.Add($"第 {i + 1} 个存档：{e.Message}"); Debug.LogWarning($"[saves] official {i}: {e}"); continue; }
                    DateTime when = File.GetLastWriteTime(PathOf(i)); void Add(string n, byte[] d) { var e = z.CreateEntry(n, System.IO.Compression.CompressionLevel.Optimal); e.LastWriteTime = when; using (Stream to = e.Open()) to.Write(d, 0, d.Length); } Add(i + ".dat", b); byte[] p = null; try { if (File.Exists(PictureOf(i))) p = Redraw(File.ReadAllBytes(PictureOf(i)), OldWidth, OldHeight, true); } catch (IOException) { } if (p != null) Add(i + ".png", p); count++;
                }
                if (count == 0) throw new IOException(left.Count > 0 ? left[0] : "还没有存档"); using (var z = System.IO.Compression.ZipFile.OpenRead(stage)) foreach (var e in z.Entries) using (Stream s = e.Open()) { var b = new byte[1 << 16]; long n = 0; for (int k; (k = s.Read(b, 0, b.Length)) > 0;) n += k; if (n != e.Length) throw new IOException("压缩包不完整：" + e.FullName); }
                File.Move(stage, end); return end;
            }
            finally { if (File.Exists(stage)) File.Delete(stage); }
        }
        static int ImportOfficial(string file, byte[] b) { GameState s = new OfficialSaves(Main.Instance).Take(OfficialSave.Read(b), File.GetLastWriteTime(file)); for (int i = 0; i < 100; i++) { if (At(i)) continue; Directory.CreateDirectory(Root); string p = Path.ChangeExtension(file, ".png"); byte[] pic = File.Exists(p) && !File.Exists(PictureOf(i)) ? Redraw(File.ReadAllBytes(p), 0, 0, false) : null; Put(PathOf(i), JsonUtility.ToJson(s), false); if (pic != null) File.WriteAllBytes(PictureOf(i), pic); return i; } return -1; }
        public static int Import(string file) { var top = new byte[4]; using (var q = File.OpenRead(file)) q.Read(top, 0, 4); if (Zipped(top)) throw new InvalidDataException("这是存档包，请用“导入存档包”"); if (new FileInfo(file).Length > 32 << 20) throw new InvalidDataException("不是存档"); byte[] raw = File.ReadAllBytes(file); if (OfficialSave.Is(raw)) return ImportOfficial(file, raw); GameState s; try { s = JsonUtility.FromJson<GameState>(File.ReadAllText(file)); } catch (ArgumentException) { throw new InvalidDataException("不是存档"); } if (s == null || s.Shared == null || s.Shared.Length != 64 || s.Version != 1 || string.IsNullOrEmpty(s.World)) throw new InvalidDataException("存档格式不符"); for (int i = 0; i < 100; i++) { if (At(i)) continue; Directory.CreateDirectory(Root); File.Copy(file, PathOf(i), false); string p = Path.ChangeExtension(file, ".jpg"); if (File.Exists(p) && !File.Exists(PictureOf(i))) File.Copy(p, PictureOf(i), false); return i; } return -1; }
        static bool Zipped(byte[] b) => b.Length > 3 && b[0] == 'P' && b[1] == 'K' && b[2] < 9; /* saves of the last archive whose number is higher than there are places */ public static int Beyond { get; private set; }
        /// Validates a ZIP save archive (ours, one with the saves of the original, or a .pal4save of OpenPAL4, which holds the same), clears all existing save slots on success, and adopts the archive contents in full.
        public static int ImportArchive(string zipFile)
        {
            if (string.IsNullOrEmpty(zipFile) || !File.Exists(zipFile)) throw new InvalidDataException("找不到存档包");
            /* OpenPAL4 does not press its packages: a hundred saves are more than 100 MB */ if (new FileInfo(zipFile).Length > 512L << 20) throw new InvalidDataException("存档包过大"); Beyond = 0; using (var q = File.OpenRead(zipFile)) { var top = new byte[4096]; int got = q.Read(top, 0, top.Length); if (got < 4 || !Zipped(top)) { if (OfficialSave.Is(top)) throw new InvalidDataException("这是单个存档，请用“导入存档”"); throw new InvalidDataException("不是有效的 ZIP 存档包"); } }
            var jsons = new Dictionary<int, (byte[] data, DateTime time)>();
            var pics = new Dictionary<int, (byte[] data, DateTime time)>();
            static bool TryParseSlot(string fileName, string ext, out int slot)
            {
                slot = -1;
                if (!fileName.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return false;
                string stem = fileName.Substring(0, fileName.Length - ext.Length);
                if (stem.Equals("save", StringComparison.OrdinalIgnoreCase)) { slot = 0; return true; }
                if (stem.StartsWith("save", StringComparison.OrdinalIgnoreCase) && int.TryParse(stem.Substring(4), out int n) && n >= 1 && n < 100 && stem.Equals("save" + n, StringComparison.OrdinalIgnoreCase)) { slot = n; return true; }
                return false;
            }
            static byte[] ReadBounded(Stream src, long limit)
            {
                using var ms = new MemoryStream(); var buf = new byte[1 << 16]; long total = 0;
                for (int k; (k = src.Read(buf, 0, buf.Length)) > 0;) { total += k; if (total > limit) throw new InvalidDataException("存档包内文件过大"); ms.Write(buf, 0, k); }
                return ms.ToArray();
            }
            try
            {
                using var z = System.IO.Compression.ZipFile.OpenRead(zipFile);
                var files = new List<(System.IO.Compression.ZipArchiveEntry entry, string rel)>();
                foreach (var e in z.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue; // directory entry
                    string norm = e.FullName.Replace('\\', '/').TrimStart('/');
                    if (norm.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase) || e.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) || e.Name.Equals(".DS_Store", StringComparison.OrdinalIgnoreCase)) continue;
                    if (norm.Contains("..") || norm.Contains(':')) throw new InvalidDataException("存档包包含非法路径");
                    files.Add((e, norm));
                }
                if (files.Count == 0) throw new InvalidDataException("存档包为空");
                // Allow either flat ZIP (save.json at root) or single top-level folder (folder/save.json).
                string commonDir = null; bool allUnderSameDir = true;
                foreach (var (_, rel) in files)
                {
                    int slash = rel.IndexOf('/');
                    if (slash <= 0 || rel.IndexOf('/', slash + 1) >= 0) { allUnderSameDir = false; break; }
                    string d = rel.Substring(0, slash + 1);
                    if (commonDir == null) commonDir = d; else if (!commonDir.Equals(d, StringComparison.OrdinalIgnoreCase)) { allUnderSameDir = false; break; }
                }
                /* an archive of the original's own saves: whatever else lies in that folder is left alone */ static bool Hidden(string rel) => rel[0] == '.' || rel.Contains("/.");
                var old = files.FindAll(f => !Hidden(f.rel) && SavePackage.Numbered(f.entry.Name, ".dat", out _)); if (old.Count == 0) old = files.FindAll(f => SavePackage.Numbered(f.entry.Name, ".dat", out _)); if (old.Count > 0)
                {
                    string Dir(string rel) => rel.Substring(0, rel.LastIndexOf('/') + 1); string dir = Dir(old[0].rel); bool Apart(string d) => old.Exists(f => !Dir(f.rel).Equals(d, StringComparison.OrdinalIgnoreCase)); /* the whole folder of a game: its saves lie in "save" */ if (Apart(dir)) { var main = old.FindAll(f => ("/" + Dir(f.rel)).EndsWith("/save/", StringComparison.OrdinalIgnoreCase)); if (main.Count > 0) { old = main; dir = Dir(old[0].rel); } } if (Apart(dir)) throw new InvalidDataException("存档包里有几个存档文件夹"); if (files.Exists(f => TryParseSlot(f.entry.Name, ".json", out _))) throw new InvalidDataException("存档包同时有两种存档"); var turn = new OfficialSaves(Main.Instance); SavePackage list = null; foreach (var (e, rel) in files) if (rel.Equals(SavePackage.List, StringComparison.OrdinalIgnoreCase)) using (Stream s = e.Open()) list = SavePackage.Read(ReadBounded(s, 8 << 20));
                    foreach (var (e, rel) in files)
                    {
                        if (!Dir(rel).Equals(dir, StringComparison.OrdinalIgnoreCase)) continue; bool data = SavePackage.Numbered(e.Name, ".dat", out int slot), png = !data && SavePackage.Numbered(e.Name, ".png", out slot); if (!data && !png && !SavePackage.Numbered(e.Name, ".jpg", out slot) && !SavePackage.Numbered(e.Name, ".jpeg", out slot)) continue; if (data && jsons.ContainsKey(slot)) throw new InvalidDataException("存档包包含重复存档位：" + e.Name); if (!data && !png && pics.ContainsKey(slot)) continue; byte[] b; using (Stream s = e.Open()) b = ReadBounded(s, data ? 32 << 20 : 8 << 20); list?.Check(rel, b); if (slot > 99) { if (data) Beyond++; continue; } DateTime when = e.LastWriteTime.LocalDateTime;
                        if (data) try { b = Json(turn.Take(OfficialSave.Read(b), when)); } catch (InvalidDataException x) { throw new InvalidDataException($"{e.Name}：{x.Message}"); } else b = Redraw(b, 0, 0, false); if (b != null) (data ? jsons : pics)[slot] = (b, when);
                    }
                    list?.Whole(); if (jsons.Count == 0 && Beyond > 0) throw new InvalidDataException("存档的编号都超过了 99"); foreach (string n in turn.Notes) Debug.LogWarning("[saves] " + n); files.Clear();
                }
                foreach (var (e, rel) in files)
                {
                    string name = allUnderSameDir ? rel.Substring(commonDir.Length) : rel;
                    if (name.Contains('/')) throw new InvalidDataException("存档包目录层级不符：" + rel);
                    if (TryParseSlot(name, ".json", out int jSlot))
                    {
                        if (jsons.ContainsKey(jSlot)) throw new InvalidDataException("存档包包含重复存档位：" + name);
                        byte[] bytes; using (Stream s = e.Open()) bytes = ReadBounded(s, 32 << 20);
                        GameState parsed;
                        try { parsed = JsonUtility.FromJson<GameState>(System.Text.Encoding.UTF8.GetString(bytes)); }
                        catch (ArgumentException) { throw new InvalidDataException("存档格式不符：" + name); }
                        if (parsed == null || parsed.Shared == null || parsed.Shared.Length != 64 || parsed.Version != 1 || string.IsNullOrEmpty(parsed.World))
                            throw new InvalidDataException("存档格式不符：" + name);
                        jsons[jSlot] = (bytes, e.LastWriteTime.LocalDateTime);
                    }
                    else if (TryParseSlot(name, ".jpg", out int pSlot))
                    {
                        if (pics.ContainsKey(pSlot)) continue;
                        byte[] bytes; using (Stream s = e.Open()) bytes = ReadBounded(s, 8 << 20);
                        pics[pSlot] = (bytes, e.LastWriteTime.LocalDateTime);
                    }
                    else throw new InvalidDataException("存档包包含无关文件：" + name);
                }
            }
            catch (InvalidDataException) { throw; }
            catch (Exception e) when (!(e is OutOfMemoryException)) { throw new InvalidDataException("不是有效的 ZIP 存档包：" + e.Message); }
            if (jsons.Count == 0) throw new InvalidDataException("存档包中没有有效存档");
            Directory.CreateDirectory(Root); Aside = null; string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss"), stage = Path.Combine(Root, "import_" + stamp), aside = Path.Combine(Root, "存档备份_" + stamp); for (int i = 2; Directory.Exists(stage) || Directory.Exists(aside); i++) { stage = Path.Combine(Root, $"import_{stamp}_{i}"); aside = Path.Combine(Root, $"存档备份_{stamp}_{i}"); }
            /* everything new lies complete on the disk before the first old file is touched; the old ones are moved, never deleted; and when anything goes wrong it is all put back */
            void Lay(string name, byte[] data, DateTime time) { string f = Path.Combine(stage, name); using (var s = new FileStream(f, FileMode.CreateNew, FileAccess.Write)) { s.Write(data, 0, data.Length); s.Flush(true); } if (new FileInfo(f).Length != data.Length) throw new IOException("没有写完整：" + name); if (time.Year >= 1980) try { File.SetLastWriteTime(f, time); } catch (IOException) { } }
            var away = new List<(string from, string to)>(); var here = new List<string>();
            try
            {
                Directory.CreateDirectory(stage); foreach (var kv in jsons) { Lay(Path.GetFileName(PathOf(kv.Key)), kv.Value.data, kv.Value.time); if (pics.TryGetValue(kv.Key, out var pic)) Lay(Path.GetFileName(PictureOf(kv.Key)), pic.data, pic.time); }
                for (int i = 0; i < 100; i++) foreach (string f in new[] { PathOf(i), PictureOf(i), PathOf(i) + ".bak", PathOf(i) + ".tmp" }) if (File.Exists(f)) { Directory.CreateDirectory(aside); string to = Path.Combine(aside, Path.GetFileName(f)); File.Move(f, to); away.Add((f, to)); }
                foreach (string f in Directory.GetFiles(stage)) { string to = Path.Combine(Root, Path.GetFileName(f)); File.Move(f, to); here.Add(to); }
            }
            catch (Exception)
            {
                foreach (string f in here) try { File.Delete(f); } catch (IOException) { } foreach (var (from, to) in away) try { if (!File.Exists(from)) File.Move(to, from); } catch (IOException e) { Debug.LogError($"[saves] {to}: {e.Message}"); }
                try { if (Directory.Exists(aside) && Directory.GetFileSystemEntries(aside).Length == 0) Directory.Delete(aside); } catch (IOException) { } throw;
            }
            finally { try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch (IOException) { } }
            if (away.Count > 0) Aside = Path.GetFileName(aside); return jsons.Count;
        }
        /* the folder with the saves that the last archive took the place of */ public static string Aside { get; private set; }
        internal static GameState Parse(string file) { GameState s; try { s = JsonUtility.FromJson<GameState>(File.ReadAllText(file)); } catch (ArgumentException) { throw new InvalidDataException("存档格式不符"); } if (s == null || s.Shared == null || s.Shared.Length != 64 || s.Version != 1 || string.IsNullOrEmpty(s.World)) throw new InvalidDataException("存档格式不符"); return s; }
        /// A file that was cut off while it was written is taken from the copy that the last saving has left.
        public static GameState Load(int slot = 0) { string f = PathOf(slot); try { return Parse(f); } catch (InvalidDataException) when (File.Exists(f + ".bak")) { GameState s = Parse(f + ".bak"); s.Restored = true; return s; } }
        /// For lists: a file that cannot be read counts as not there, but it is never touched.
        public static GameState Peek(int slot) { if (!At(slot)) return null; try { return Load(slot); } catch (Exception e) { Debug.LogWarning($"save {slot}: {e.Message}"); return null; } }
        public static void Picture(int slot, Texture2D t) { File.WriteAllBytes(PictureOf(slot), t.EncodeToJPG(80)); UnityEngine.Object.Destroy(t); }
        public static Sprite Thumbnail(int slot) { string f = PictureOf(slot); if (!File.Exists(f)) return null; var t = new Texture2D(2, 2); return t.LoadImage(File.ReadAllBytes(f)) ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)) : null; }
    }

    /// Strict stack like the original: only the newest entry runs, older ones wait below it.
    public sealed class Scripts : IScriptHost
    {
        readonly Main _g; readonly Dictionary<string, ModuleState> _modules = new Dictionary<string, ModuleState>(StringComparer.OrdinalIgnoreCase); readonly List<ScriptContext> _stack = new List<ScriptContext>(); readonly List<(float due, string module, string entry)> _timers = new List<(float, string, string)>(); public readonly Dictionary<string, int> Unsupported = new Dictionary<string, int>(); public int Calls; public string LastError = "";
        readonly List<string> _items = new List<string>(), _rand = new List<string>(); int _default, _last, _dialogResult, _puzzle; string _portrait = ""; BattleSetup _fight = new BattleSetup(); public bool Busy => _stack.Count > 0; /* something is going to happen by itself */ public bool Timed => _timers.Count > 0; public string Doing => _stack.Count == 0 ? "" : _stack[_stack.Count - 1].Service; public string Where => _stack.Count == 0 ? "" : _stack[_stack.Count - 1].Module + "." + _stack[_stack.Count - 1].Entry;
        public Scripts(Main g) { _g = g; }
        public ModuleState Module(string name) { if (_modules.TryGetValue(name, out ModuleState m)) return m; byte[] b = GameData.Read("script.cpk", name + ".csb"); return _modules[name] = b == null ? null : new ModuleState(new CsbModule(b)); }
        /// Scripts that a machine of the scene starts by itself and that only move and show things: doors that open every half minute, treasures that fall. In the original the player walks about meanwhile, so they do not count as busy.
        readonly List<ScriptContext> _aside = new List<ScriptContext>(); static readonly HashSet<string> Quiet = new HashSet<string> { "giIMMBegin", "giIMMEnd", "giWait", "gi2DSoundPlay", "gi2DSoundStop", "gi2DSoundStopID", "giGOBReset", "giGOBSetPosition", "giGOBMovment", "giGOBScale", "giGOMTouch", "giOBJBlendIn", "giOBJBlendOut", "giObjectDoAction", "giSetObjectVisible", "giGetVisibleObject", "giEventVolumeVisible", "giGetVisibleMonster", "giMSTBlendIn", "giMSTBlendOut", "giMonsterSetHide" };
        static bool Still(CsbModule m, CsbFunction f, HashSet<string> seen) { if (!seen.Add(f.Name)) return true; foreach (CsbInstruction i in f.Code) { int v = (int)(uint)i.Operand; if (i.Op == 97 && GameFunctions.All.TryGetValue(-v, out GameFunction g) && !Quiet.Contains(g.Name)) return false; if (i.Op == 12 && !Still(m, m.Functions[v & 65535], seen)) return false; } return true; }
        /// Runs it beside everything else, if it is one of those.
        public bool Beside(string module, string entry)
        {
            try { ModuleState m = Module(module); CsbFunction f = m?.Module.Find(entry); if (f == null || !Still(m.Module, f, new HashSet<string>())) return false; if (!Goes(entry)) { _aside.Add(new ScriptContext(m, entry, _g.State.Shared, this) { Module = module }); Debug.Log($"[script] {module}.{entry} beside"); } return true; } catch (Exception e) { Fail(module + "." + entry, e); return false; }
        }
        public bool Goes(string entry) { foreach (ScriptContext c in _aside) if (c.Entry == entry) return true; return false; }
        public void Asides() { for (int i = 0; i < _aside.Count; i++) { ScriptContext c = _aside[i]; try { c.Run(); } catch (ScriptException e) { Fail(c.Module + "." + c.Entry, e); _aside.Remove(c); i--; continue; } if (i < _aside.Count && _aside[i] == c && c.Finished) _aside.RemoveAt(i--); } }
        /// The place they belong to is left.
        public void Leave() => _aside.Clear();
        public void Reset() { if (_g.Hud != null) { _g.Hud.Look(-1); _g.Hud.StopClock(); } _stack.Clear(); _aside.Clear(); _modules.Clear(); _timers.Clear(); _items.Clear(); _rand.Clear(); _portrait = ""; _fight = new BattleSetup(); }
        public bool Push(string module, string entry, int from = 0)
        {
            foreach (ScriptContext c in _stack) if (c.Module.Equals(module, StringComparison.OrdinalIgnoreCase) && c.Entry == entry) return false;
            try { ModuleState m = Module(module); if (m == null || m.Module.Find(entry) == null) return false; _stack.Add(new ScriptContext(m, entry, _g.State.Shared, this) { Module = module, From = from }); Debug.Log($"[script] {module}.{entry} progress={_g.State.Shared[0]}"); return true; } catch (Exception e) { Fail(module + "." + entry, e); return false; }
        }
        /// A thing of the scene goes into a hand and is not at its place meanwhile. Without a name it comes back.
        readonly Dictionary<Actor, SceneObjectView> _lent = new Dictionary<Actor, SceneObjectView>();
        void Lend(Actor who, string thing, string effect, bool left)
        {
            if (who == null) return; if (_lent.TryGetValue(who, out SceneObjectView old)) { _lent.Remove(who); old.Lent = false; if (old.Object != null) old.Object.SetActive(old.Visible); }
            SceneObjectView v = thing == null ? null : _g.Scene?.Object(thing); who.Carry(left, v?.Data, effect, "carried"); if (v == null) return; _lent[who] = v; v.Lent = true; if (v.Object != null) v.Object.SetActive(false);
        }
        void Fail(string where, Exception e) { LastError = where + ": " + e.Message; Debug.LogError("[script] " + LastError); _g.Ui.Toast("脚本出错：" + where, 5); }
        public void Tick(float dt)
        {
            for (int i = _timers.Count - 1; i >= 0; i--) { var t = _timers[i]; t.due -= dt; _timers[i] = t; if (t.due <= 0 && !Busy && _g.Battle == null /* a fight is not disturbed by what the place does by itself */) { _timers.RemoveAt(i); Push(t.module, t.entry); } }
            for (int guard = 0; guard < 64 && _stack.Count > 0; guard++)
            {
                ScriptContext c = _stack[_stack.Count - 1]; int depth = _stack.Count; try { c.Run(); } catch (ScriptException e) { Fail(c.Module + "." + c.Entry, e); _stack.Remove(c); _g.Locked = false; continue; }
                if (c.Finished) { _stack.Remove(c); if (_stack.Count == 0) _g.ScriptsIdle(); continue; } if (_stack.Count == depth && c.Waiting) break; if (_stack.Count == depth) break;
            }
        }
        /// Somebody goes and has nothing more to do in this story.
        void Exit(Actor a, string npc, int player) { if (_stack.Count > 0 && _stack[_stack.Count - 1].Next(npc, player, out bool leaves).Length > 0 && leaves) _g.Wings.Watch(a); else _g.Wings.Back(a); }
        static Func<bool> Until(Func<bool> f) => f; Func<bool> Seconds(double s) { float end = Time.time + (float)s; return () => _g.Story.Skipping || Time.time >= end; }
        static Func<bool> Moved(Actor a) => () => a == null || !a.Visible || !a.Moving; static Func<bool> Turned(Actor a) => () => a == null || !a.Visible || !a.Turning;

        /* what a story does with one of the party */ static readonly HashSet<string> Moves = new HashSet<string> { "giPlayerSetPos", "giPlayerSetPosRot", "giPlayerSetAng", "giPlayerSetDir", "giPlayerBlendIn", "giPlayerDoAction", "giPlayerDoActionRepeat", "giPlayerWalkTo", "giPlayerRunTo", "giPlayerBackTo", "giPlayerFaceToPlayer", "giPlayerFaceToCurrentPlayer", "giPlayerFaceToNpc" };
        public object Invoke(ScriptArgs c, out Func<bool> wait)
        {
            wait = null; Calls++; if (_g.Story.Skipping) _g.Glides.Land(); string n = GameFunctions.All[c.Id].Name; SceneView s = _g.Scene; GameState st = _g.State; Ui ui = _g.Ui; CameraRig cam = _g.Rig; if (_g.Trace) Debug.Log($"[call] {n}({string.Join(", ", c.Values)})"); Actor a;
            if (st.Leader != 0) { if (Moves.Contains(n)) _g.Heed(c.I(0)); else if ((n == "giPlayerSetVisible") && c.B(1)) _g.Heed(c.I(0)); else if (n == "giNpcFaceToPlayer" || n == "giPlayerFaceToPlayer") _g.Heed(c.I(1)); }
            switch (n)
            {
                case "giIMMBegin": case "giIMMEnd": case "giFlushTailYAngle": case "giEnableShadow": case "giScriptClearCTXButCurrent": return null; case "giAlwaysJump": _g.Leap.Always = c.B(0); return null;
                case "giNpcPauseBeh": s?.PauseNpcBehavior(c.S(0)); return null; case "giNpcResumeBeh": s?.ResumeNpcBehavior(c.S(0)); return null;
                case "giCameraSetDistOptEnable": if (s != null) s.Endless = !c.B(0); return null;
                // ---- battles
                case "giMonsterStopPursuit": s?.Wild?.StopAll(); return null; case "giConfigCombatParam": _fight.CanFlee = c.B(0); _fight.VipTurns = c.I(1); _fight.Vip = c.I(2); _fight.VipResult = c.I(3) >= 0 && c.I(3) <= 2 ? c.I(3) : 1; return null; case "giConfigCombatCamera": _fight.Opening = c.S(0); return null; case "giConfigCombatGroundCamera": _fight.Ground = c.S(0); return null; case "giConfigCombatBgm": _fight.Music = c.S(0); return null; case "giConfigCombatVipMonster": _fight.Vip = c.I(0); return null; case "giAddCombatMonster": _fight.Monsters.Add(c.I(0)); _fight.Seats.Add(c.I(1)); return null;
                case "giStartCombat": { BattleSetup f = _fight; _fight = new BattleSetup(); f.Scripted = true; f.Stage = c.S(0); if (f.Monsters.Count == 0) return null; bool done = false; if (_g.Fight(f, r => done = true)) wait = () => done; return null; }
                case "giSetFullHP": case "giSetFullMP": case "giSetFullRage": case "giPlayerTakeARest": for (int i = 0; i < 4; i++) { if (n != "giSetFullMP" && n != "giSetFullRage") _g.Party.SetHp(i, int.MaxValue); if (n == "giSetFullMP" || n == "giPlayerTakeARest") _g.Party.SetMp(i, int.MaxValue); if (n == "giSetFullRage") _g.Party.SetRage(i, 100); } return null; case "giAddPlayerFavor": { string k = "favor/" + c.I(0) + "/" + c.I(1); st.Set(k, st.Get(k, 0) + c.I(2)); return null; } case "giAddPrescription": _g.Learn(c.I(0), c.B(1)); return null; case "giPlayerForbidenSkill": case "giPlayerAddSkill": { string k = "skill/" + c.I(0) + "/" + c.I(1); int v = st.Get(k, 0); st.Set(k, n == "giPlayerAddSkill" ? v < 0 ? -2 : 1 : Party.Forbid(v, c.B(2))); return null; } case "giSetPlayerLevel": _g.Party.SetLevel(c.I(0), c.I(1)); return null;
                case "giLINGSHALegsInjured": st.Legs = c.S(0); _g.PlayerAt(1)?.Legs(st.Legs); return null; case "giLINGSHALegsHealing": st.Legs = ""; _g.PlayerAt(1)?.Legs(""); return null;
                case "giPlayerAttachCollision": s?.Bodies.Add(_g.PlayerAt(c.I(0))); return null; case "giPlayerDetachCollision": s?.Bodies.Remove(_g.PlayerAt(c.I(0))); return null;
                case "giNewGame": _g.NewState(); return null; // the script has already set the story progress
                case "giArenaLoad": _g.LoadScene(c.S(0), c.S(1), null, c.S(2), !c.B(3)); wait = () => !_g.Loading; return null;
                case "giArenaReady": case "giArenaReadyRestore": _g.ArenaReady(n != "giArenaReady"); return null;
                // ---- time, fades, movies
                case "giWait": wait = Seconds(c.D(0)); return null; case "giTimeScript": _timers.Add((c.F(0), s?.World ?? "script", c.S(1))); return null; case "giTimeScriptTerminate": _timers.Clear(); return null;
                case "giFlashOutBlack": ui.Fade(Color.black, true, c.F(0)); if (c.B(1)) wait = () => !ui.Fading; return null; case "giFlashInBlack": ui.Fade(Color.black, false, c.F(0)); if (c.B(1)) wait = () => !ui.Fading; return null;
                case "giFlashOutWhite": ui.Fade(Color.white, true, c.F(0)); if (c.B(1)) wait = () => !ui.Fading; return null; case "giFlashInWhite": ui.Fade(Color.white, false, c.F(0)); if (c.B(1)) wait = () => !ui.Fading; return null;
                case "giFlashOutRed": ui.Fade(new Color(0.7f, 0, 0), true, c.F(0)); if (c.B(1)) wait = () => !ui.Fading; return null; case "giFlashInRed": ui.Fade(new Color(0.7f, 0, 0), false, c.F(0)); if (c.B(1)) wait = () => !ui.Fading; return null;
                case "giPlayMovie": case "giPlayMovieFinal": if (_g.PlayMovie(c.S(0))) wait = () => _g.Movie.Finished; return null; case "giGotoLogo": _g.ToTitle(); return null;
                // ---- talk
                case "giSetPortrait": _portrait = c.S(0); return null;
                case "giTalk": if (_g.Story.Skipping) { _portrait = ""; _g.Story.CountSkipLine(); return null; } _g.Talk(c.S(0), c.S(1), _portrait); _portrait = ""; wait = () => !ui.DialogOpen; return null;
                case "giRandTalkPush": _rand.Add(c.S(0)); return null; case "giRandTalkRelease": _rand.Clear(); return null; case "giRandTalk": if (_rand.Count > 0) { if (_g.Story.Skipping) { _portrait = ""; _g.Story.CountSkipLine(); return null; } _g.Talk(_rand[UnityEngine.Random.Range(0, _rand.Count)], "", _portrait); _portrait = ""; wait = () => !ui.DialogOpen; } return null;
                case "giShowHint": if (!_g.Story.Skipping) _g.Hud.Hint(c.S(0), c.F(1), c.F(2), 2.5f); return null; case "giShowPoetry": { if (_g.Story.Skipping) return null; bool done = false; _g.StartCoroutine(_g.Hud.Poem(c.I(0), () => done = true)); if (c.B(1)) wait = () => done; return null; }
                case "giShowQuestDialog": ui.Choose(c.S(0), new[] { "接受", "拒绝" }, 0); wait = _g.MenuDone(i => _dialogResult = i == 0 ? 1 : 0); return null;
                case "giShowTutorial": { st.Set("hint/" + c.I(0), 1); string t = _g.Text("Tutorial", c.I(0)); if (t != null && Options.Hints) { bool done = false; GameWindow.Open<TutorialWindow>(_g, w => w.Words = t, () => done = true); wait = () => done; } return null; }
                case "giSelectDialogAddItem": _items.Add(c.S(0)); return null; case "giSelectDialogSetDefaultSelect": _default = c.I(0); return null; case "giSelectDialogGetLastSelect": return _last;
                case "giShowSelectDialog": ui.Choose(c.S(0), _items.ToArray(), _default); _items.Clear(); _default = 0; wait = _g.MenuDone(i => _last = i); return null;
                case "giShowCommonDialog": ui.Choose(c.S(0), new[] { "确定" }, 0); wait = _g.MenuDone(i => { }); return null; case "giShowCommonDialogInSelectMode": ui.Choose(c.S(0), new[] { "确定", "取消" }, 0); wait = _g.MenuDone(i => _dialogResult = i == 0 ? 1 : 0); return null; case "giCommonDialogGetLastSelect": case "giGetQuestDialogResult": return _dialogResult;
                case "giShowInnDialog": ui.Choose("住店休息？", new[] { "休息", "离开" }, 0); wait = _g.MenuDone(i => _dialogResult = i == 0 ? 1 : 0); return null; case "giGetInnDialogResult": return _dialogResult;
                // ---- sound
                case "giScriptMusicPlay": _g.Tune.Play(c.S(0), c.I(1), c.F(2), c.F(3)); return null; case "giScriptMusicStop": _g.Tune.Stop(c.I(0), c.F(1)); return null; case "giScriptMusicPause": _g.Sound.PauseMusic(true); return null; case "giScriptMusicResume": _g.Sound.PauseMusic(false); return null; case "gi2DSoundPlay": _g.Sound.Effect(c.S(0), c.I(1)); return 1; case "gi2DSoundStop": case "gi2DSoundStopID": _g.Sound.StopEffects(); return null;
                /* the name of the very room, CN05Ya, not that of its walls, CN05Y */ case "giBGMConfigIsInArea": return s != null && s.Variant.Equals(c.S(0), StringComparison.OrdinalIgnoreCase); case "giBGMConfigSetMusic": _g.AreaMusic = c.S(0); return null;
                // ---- camera
                case "giCameraSetMode": cam.SetMode(c.I(0)); st.CameraMode = c.I(0); _g.ViewSet(); return null; case "giCameraSeekToPlayer": cam.Follow(); return null; case "giCameraAutoSeek": _g.AutoSeek = c.B(0); if (c.B(0)) cam.Follow(); return null; case "giCameraSetCollide": cam.Collide = c.B(0); return null; case "giCameraPrepare": cam.Prepare(c.S(0)); return 1;
                case "giCameraRunSingle": _g.Storied(); cam.Following = null; if (cam.Run(c.S(0)) && c.B(1)) wait = () => !cam.Running; return 1; case "giCameraRunCircle": { _g.Storied(); Func<bool> all = cam.RunAll(); if (all == null) return 0; cam.Following = all; if (c.B(0)) wait = () => !cam.Running; return 1; } case "giCameraWait": wait = () => !cam.Running; return null; case "giCameraGetPitch": return cam.Pitch; case "giCameraCtrlYPR": cam.Orbit(c.F(0), c.F(1), 1); return null; case "giCameraCtrlDist": cam.Distance += c.F(0); return null;
                // ---- players
                case "giPlayerLock": _g.Locked = true; _g.Player?.CancelMove(); return null; case "giPlayerUnLock": _g.Locked = false; if (_g.AutoSeek) cam.Follow(); return null; case "giPlayerGetLeader": return st.Leader; case "giPlayerSetLeader": _g.Name(c.I(0)); return null;
                case "giPlayerInTeam": _g.Joined(c.I(0), true, c.B(1)); return null; case "giPlayerOutTeam": _g.Joined(c.I(0), false, c.B(1)); return null;
                case "giPlayerCurrentSetPos": _g.MoveLeader(Space.V(c.F(0), c.F(1), c.F(2))); return null; case "giPlayerCurrentSetAng": _g.Player?.Face(c.F(0)); return null; case "giPlayerCurrentSetVisible": if (_g.Player != null) { _g.Unmelt(_g.Player); _g.Player.Visible = c.B(0); } return null;
                case "giPlayerCurrentGetPosX": return _g.Player == null ? 0f : -_g.Player.transform.position.x; case "giPlayerCurrentGetPosY": return _g.Player == null ? 0f : _g.Player.transform.position.y; case "giPlayerCurrentGetPosZ": return _g.Player == null ? 0f : _g.Player.transform.position.z;
                case "giPlayerSetPos": a = _g.PlayerAt(c.I(0)); if (a != null) { _g.Glides.Stay(a.transform); a.CancelMove(); a.Stop(); Vector3 p = Space.V(c.F(1), c.F(2), c.F(3)); /* as in the original the leader is put on the floor, everybody else exactly where the story says */ if (a == _g.Player) p.y = _g.Scene?.Ground(p) ?? p.y; a.Put(p); } return null; case "giPlayerSetPosRot": a = _g.PlayerAt(c.I(0)); if (a != null) _g.Glides.Stay(a.transform); if (a != null) a.Place(Space.V(c.F(1), c.F(2), c.F(3)), c.F(4)); return null; case "giPlayerSetAng": _g.PlayerAt(c.I(0))?.Face(c.F(1)); return null;
                case "giPlayerSetDir": a = _g.PlayerAt(c.I(0)); a?.Turn(c.F(1)); if (c.B(2)) wait = Turned(a); return null; case "giPlayerSetVisible": a = _g.PlayerAt(c.I(0)); if (a != null) { _g.Unmelt(a); a.Visible = c.B(1); } return null; case "giPlayerBlendIn": case "giPlayerBlendOut": { Actor o = _g.PlayerAt(c.I(0)); if (o == null) return null; Func<bool> over = _g.Melt(o, n == "giPlayerBlendIn", c.F(1), on => o.Visible = on); if (c.B(2)) wait = over; return null; }
                case "giPlayerDoAction": a = _g.PlayerAt(c.I(0)); return Do(a, c.S(1), c.I(2), c.B(3), out wait); case "giPlayerCurrentDoAction": return Do(_g.Player, c.S(0), c.I(1), c.B(2), out wait); case "giPlayerEndAction": return EndAction(_g.PlayerAt(c.I(0)), out wait); case "giPlayerCurrentEndAction": return EndAction(_g.Player, out wait); case "giPlayerDoActionRepeat": return Do(_g.PlayerAt(c.I(0)), c.S(1), 0, false, out wait); case "giPlayerEndActionRepeat": return EndAction(_g.PlayerAt(c.I(0)), out wait); case "giPlayerUnHoldAct": _g.PlayerAt(c.I(0))?.Release(); return null;
                case "giPlayerWalkTo": case "giPlayerRunTo": case "giPlayerBackTo": a = _g.PlayerAt(c.I(0)); if (a != null) { a.MoveTo(Space.V(c.F(1), c.F(2), c.F(3)), n == "giPlayerRunTo", n == "giPlayerBackTo"); Exit(a, null, c.I(0)); if (c.B(4)) wait = Moved(a); } return null; case "giPlayerCurrentWalkTo": a = _g.Player; if (a != null) { a.MoveTo(Space.V(c.F(0), c.F(1), c.F(2)), false); if (c.B(3)) wait = Moved(a); } return null; case "giPlayerEndMove": wait = Moved(_g.PlayerAt(c.I(0))); return null; case "giCurrentPlayerEndMove": wait = Moved(_g.Player); return null;
                case "giPlayerFaceToPlayer": { a = _g.PlayerAt(c.I(0)); Actor o = _g.PlayerAt(c.I(1)); if (a != null && o != null) { a.TurnTo(o.transform.position); if (c.B(2)) wait = Turned(a); } return null; } case "giPlayerFaceToCurrentPlayer": { a = _g.PlayerAt(c.I(0)); Actor o = _g.Player; if (a != null && o != null) { a.TurnTo(o.transform.position); if (c.B(1)) wait = Turned(a); } return null; } case "giPlayerFaceToNpc": return FaceNpc(_g.PlayerAt(c.I(0)), c.S(1), c.B(2), out wait); case "giCurrentPlayerFaceToNpc": return FaceNpc(_g.Player, c.S(0), c.B(1), out wait);
                case "giPlayerCurrentFaceToGOB": { SceneObjectView o = s?.Object(c.S(0)); if (o != null && _g.Player != null) { _g.Player.TurnTo(o.Position); if (c.B(1)) wait = Turned(_g.Player); } return null; }
                // ---- NPC
                case "giSetNpcVisible": _g.Unmelt(s?.Npc(c.S(0))?.Actor); s?.SetNpc(c.S(0), c.B(1)); return null; case "giNpcBlendIn": case "giNpcBlendOut": { string who = c.S(0); if (s == null) return null; bool come = n == "giNpcBlendIn"; if (come && Npc(who) == null) s.SetNpc(who, true); Func<bool> over = _g.Melt(Npc(who), come, c.F(1), on => { if (s != null) s.SetNpc(who, on); }); if (c.B(2)) wait = over; return null; } case "giNpcSetPos": { SceneNpcView v = s?.Npc(c.S(0)); if (v != null) { v.Position = Space.V(c.F(1), c.F(2), c.F(3)); if (v.Actor != null) { v.Actor.Place(v.Position, v.Actor.Yaw); v.Actor.Rest(); } v.Patrol?.Teleport(Space.Back(v.Position)); } return null; }
                case "giNpcSetAng": { SceneNpcView v = s?.Npc(c.S(0)); if (v != null) { v.Yaw = c.F(1); v.Actor?.Face(v.Yaw); } return null; } case "giNpcSetDir": a = Npc(c.S(0)); Turn(a, c.F(1)); if (c.B(2)) wait = Turned(a); return null; case "giNpcResetDir": { SceneNpcView v = s?.Npc(c.S(0)); if (v?.Actor != null) { Turn(v.Actor, v.Yaw); wait = Turned(v.Actor); } return null; }
                case "giNpcDoAction": return Do(Npc(c.S(0)), c.S(1), c.I(2), c.B(3), out wait); case "giNpcEndAction": { EndAction(Npc(c.S(0)), out wait); if (!c.B(1)) wait = null; return null; } case "giNpcDoActionRepeat": return Do(Npc(c.S(0)), c.S(1), 0, false, out wait); case "giNpcEndActionRepeat": return EndAction(Npc(c.S(0)), out wait); case "giNpcUnHoldAct": Npc(c.S(0))?.Release(); return null;
                case "giNpcWalkTo": case "giNpcRunTo": case "giNpcBackTo": case "giNPCFlyTo": a = Npc(c.S(0)); if (a != null) { a.Rise(); if (n == "giNPCFlyTo") a.FlyTo(Space.V(c.F(1), c.F(2), c.F(3))); else a.MoveTo(Space.V(c.F(1), c.F(2), c.F(3)), n == "giNpcRunTo", n == "giNpcBackTo"); Exit(a, c.S(0), -1); if (c.B(4)) wait = Moved(a); } return null; case "giNpcEndMove": wait = Moved(Npc(c.S(0))); return null;
                case "giNpcFaceToCurrentPlayer": a = Npc(c.S(0)); if (a != null && _g.Player != null) { TurnTo(a, _g.Player.transform.position); if (c.B(1)) wait = Turned(a); } return null; case "giNpcFaceToPlayer": { a = Npc(c.S(0)); Actor o = _g.PlayerAt(c.I(1)); if (a != null && o != null) { TurnTo(a, o.transform.position); if (c.B(2)) wait = Turned(a); } return null; } case "giNpcFaceToNpc": return FaceNpc(Npc(c.S(0)), c.S(1), c.B(2), out wait);
                case "giNpcCreate": s?.AddNpc(c.S(0), c.S(1), Space.V(c.F(2), c.F(3), c.F(4))); return null; case "giNpcDelete": s?.RemoveNpc(c.S(0)); return null;
                // ---- effects
                case "giEffectPlay": Effect(c.S(0), c.I(1), Space.V(c.F(2), c.F(3), c.F(4))); return null; case "giEffectPlayWithPlayer": a = _g.PlayerAt(c.I(2)); if (a != null) Effect(c.S(0), c.I(1), a.transform.position); return null; case "giEffectPlayWithCurrentPlayer": if (_g.Player != null) Effect(c.S(0), c.I(1), _g.Player.transform.position); return null; case "giEffectPlayWithNPC": a = Npc(c.S(2)); if (a != null) Effect(c.S(0), c.I(1), a.transform.position); return null;
                // ---- objects, events
                case "giSetObjectVisible": s?.SetObject(c.S(0), c.B(1)); return null; case "giOBJBlendIn": case "giOBJBlendOut": { Func<bool> over = s?.FadeObject(c.S(0), n == "giOBJBlendIn", c.F(1)); if (c.B(2)) wait = over; return null; } case "giGetVisibleObject": return s?.Object(c.S(0))?.Visible ?? false; case "giGameObjectSetResearch": s?.SetResearch(c.S(0), c.B(1)); return null; case "giEventVolumeVisible": s?.SetEvent(c.S(0), c.B(1)); return null;
                case "giGOBSetPosition": { SceneObjectView o = s?.Object(c.S(0)); Transform t = o?.Place; if (t != null) { _g.Glides.Stay(t); t.position = Space.V(c.F(1), c.F(2), c.F(3)); o.Machine?.Moved(t.position); } return null; } case "giGOBMovment": { SceneObjectView o = s?.Object(c.S(0)); Transform t = o?.Place; if (t != null) { bool done = false; /* the seconds come first */ Vector3 to = Space.V(c.F(2), c.F(3), c.F(4)); o.Machine?.Moved(to); _g.StartCoroutine(_g.Slide(t, to, c.F(1), () => done = true)); if (c.B(5)) wait = () => done; } return null; }
                case "giGetVisibleMonster": return s?.Monster(c.S(0))?.Visible ?? false; /* the name of the first one misleads: 0 takes the monster away and 1 brings it back, in all of the 360 calls of the game, side by side with giSetObjectVisible */ case "giMonsterSetHide": case "giMonsterSetVisible": s?.SetMonster(c.S(0), c.B(1)); return null;
                // ---- belongings
                case "giGetMoney": return st.Money; case "giAddMoney": _g.Pay(c.I(0), c.B(1)); return null; case "giPayMoney": _g.Pay(-c.I(0), c.B(1)); return null; case "giCheckPackProperty": return st.Count(c.I(0)) >= Mathf.Max(1, c.I(1)); case "giGetPropertyNumb": return st.Count(c.I(0)); case "giCheckEquipInInventory": return _g.Party.Forge.InBag(c.I(0)) != 0;
                case "giAddProperty": _g.Give(c.I(0), c.I(1), c.B(2)); return null; case "giDelProperty": _g.Give(c.I(0), -c.I(1), c.B(2)); return null; case "giAddEquipment": _g.Give(c.I(0), 1, c.B(1)); return null; case "giRemoveEquipment": { int piece = _g.Party.Forge.InBag(c.I(0)); if (piece != 0) _g.Give(piece, -1, c.B(1)); return null; } case "giAddPlayerEquip": _g.Party.WearGiven(c.I(0), c.I(1)); return null;
                case "giGetRandnum": return Draw(c.I(0), c.I(1), w => UnityEngine.Random.Range(0, w)); case "giIsNightTime": return s != null && s.Variant.EndsWith("y", StringComparison.OrdinalIgnoreCase); case "giWorldMapSetState": st.Set("map/" + c.S(0), c.I(1)); return null;
                // ---- parts of the game that are not rebuilt yet
                case "giStartTradeSystem": { bool done = false; string world = s?.World ?? "script"; _g.Trading = true; _g.Shop(c.S(0), c.S(1), q => { if (!Push(world, q)) Debug.LogWarning($"shop errand {world}.{q} not found"); }, () => { done = true; _g.Trading = false; }); wait = () => done; return null; }
                case "giStartPuzzleGame": case "giStartJigsawGame": { bool done = false; PuzzleWindow w = null; w = GameWindow.Open<PuzzleWindow>(_g, x => { x.Channel = n == "giStartJigsawGame"; x.Level = c.I(0); }, () => { _puzzle = w == null || w.Won ? 1 : 0; done = true; }); if (!done) wait = () => done; return null; }
                case "giGetPuzzleGameResult": return _puzzle; case "giGetPalTestResult": return QuizWindow.Passed(c.I(0)) ? 1 : 0; case "giOpenMovieFlag": GalleryWindow.See(c.I(0)); return null;
                case "giShowWorldMap": { bool done = false; _g.WorldMap(() => done = true); wait = () => done; return null; } case "giSetMinimapLevel": _g.Hud.Level(c.I(0)); if (s != null) st.Set($"floor/{s.World}/{s.Variant}".ToLowerInvariant(), c.I(0)); return null;
                case "giGrantSystemUi": if (c.I(0) >= 0 && c.I(0) < 8) _g.Grant(8 + c.I(0), c.B(1)); return null; case "giGrantSmithSystem": for (int i = 0; i < 4; i++) _g.Grant(15 + i, c.B(i)); return null; case "giGrantMagicSystem": _g.Grant(20, c.B(0)); _g.Grant(19, c.B(1)); return null; case "giCheckMagicMastered": { bool any = false; foreach (int p in _g.Party.Members()) foreach (int _ in _g.Party.Magic(p)) any = true; return any; }
                case "giOpenSystemUi": { int page = c.I(0); if (page < 0 || page > 6) return null; bool done = false; GameWindow.Open<SystemWindow>(_g, w => w.Start = page, () => done = true); wait = () => done; return null; }
                case "giStartUiTimer": _g.Hud.StartClock(c.I(0), c.S(1)); return null; case "giClearUiTimer": _g.Hud.StopClock(); return null; case "giPauseUiTimer": _g.Hud.PauseClock(true); return null; case "giResumeUiTimer": _g.Hud.PauseClock(false); return null; case "giUiTimerGetSaveData": return _g.Hud.ClockLeft > 0 ? _g.Hud.ClockLeft : st.Get("clock", 0); case "giAddRoundTimes": st.Set("rounds", st.Get("rounds", 0) + 1); return null;
                // ---- looks
                case "giOpenWeather": _g.Hud.Weather(c.I(0)); return null; case "giCloseWeather": _g.Hud.Weather(-1); return null; case "giCGEffPlay": _g.Hud.Look(c.I(0)); return null; case "giCGEffStop": _g.Hud.Look(-1); return null;
                case "giPlayerSetEmotion": _g.PlayerAt(c.I(0))?.Emotion(c.S(1)); return null; case "giPlayerResetEmotion": _g.PlayerAt(c.I(0))?.Emotion(null); return null; case "giPlayerCurrentSetEmotion": _g.Player?.Emotion(c.S(0)); return null; case "giPlayerCurrentResetEmotion": _g.Player?.Emotion(null); return null; case "giNpcSetEmotion": Npc(c.S(0))?.Emotion(c.S(1)); return null; case "giNpcResetEmotion": Npc(c.S(0))?.Emotion(null); return null;
                case "giEffectAttachToPlayer": _g.PlayerAt(c.I(0))?.Carry(c.B(2), null, c.S(1), "carried effect"); return null; case "giEffectAttachToCurrentPlayer": _g.Player?.Carry(c.B(1), null, c.S(0), "carried effect"); return null; case "giEffectDetachFromPlayer": _g.PlayerAt(c.I(0))?.Carry(false, null, null, "carried effect"); return null; case "giEffectDetachFromCurrentPlayer": _g.Player?.Carry(false, null, null, "carried effect"); return null; case "giEffectAttachToNpc": Npc(c.S(0))?.Carry(c.B(2), null, c.S(1), "carried effect"); return null; case "giEffectDetachFromNpc": Npc(c.S(0))?.Carry(false, null, null, "carried effect"); return null;
                case "giGOBAttachToPlayer": Lend(_g.PlayerAt(c.I(2)), c.S(0), c.S(1), c.B(3)); return null; case "giGOBAttachToCurrentPlayer": Lend(_g.Player, c.S(0), c.S(1), c.B(2)); return null; case "giGOBDetachFromPlayer": Lend(_g.PlayerAt(c.I(0)), null, null, false); return null; case "giGOBDetachFromCurrentPlayer": Lend(_g.Player, null, null, false); return null; case "giGOBAttachToNpc": Lend(Npc(c.S(2)), c.S(0), c.S(1), c.B(3)); return null; case "giGOBDetachFromNPC": Lend(Npc(c.S(0)), null, null, false); return null;
                case "giMSTBlendIn": case "giMSTBlendOut": { string who = c.S(0); SceneMonsterView m = s?.Monster(who); if (m == null) return null; bool come = n == "giMSTBlendIn"; if (come && m.Actor == null) s.SetMonster(who, true); Func<bool> over = _g.Melt(m.Actor, come, c.F(1), on => { if (s != null) s.SetMonster(who, on); }); if (c.B(2)) wait = over; return null; } case "giGOMTouch": { SceneObjectView o = s?.Object(c.S(0)); if (o != null) _g.Touched(o); return null; }
                case "giGOBReset": { SceneObjectView o = s?.Object(c.S(0)); Transform t = o?.Place; if (t != null) { _g.Glides.Stay(t); _g.Glides.Stay(t, true); } if (o?.Machine != null) o.Machine.Reset(); else if (t != null) { t.SetPositionAndRotation(Space.V(o.Data.Position), Space.Euler(o.Data.Rotation)); t.localScale = Vector3.one * o.Data.Scale; } return null; } case "giGOBScale": { Transform t = s?.Object(c.S(0))?.Place; if (t != null) { bool done = false; _g.StartCoroutine(_g.Grow(t, c.F(1), c.F(2), () => done = true)); if (c.B(3)) wait = () => done; } return null; }
                case "giPlayerCurrentMovment": if (_g.Player != null) { bool done = false; _g.Player.CancelMove(); _g.StartCoroutine(_g.Slide(_g.Player.transform, Space.V(c.F(1), c.F(2), c.F(3)), c.F(0), () => done = true)); if (c.B(4)) wait = () => done; } return null;
                case "giPlayerSetAttr": for (int p = 0; p < 4; p++) { if (c.I(0) >= 0 && c.I(0) != p) continue; if (c.I(1) <= 0) _g.Party.SetHp(p, (int)(_g.Party.MaxHp(p) * c.I(2) * 0.01f)); if (c.I(1) == -1 || c.I(1) == 1) _g.Party.SetMp(p, (int)(_g.Party.MaxMp(p) * c.I(2) * 0.01f)); } return null;
                // ---- leaps, ailments, companion, clothes, moving things
                case "giResetPlayerToJumpStart": _g.Leap.Back(); return null; case "giEnableSTS": { int mode = c.I(0); if (mode >= 1 && mode <= 3 && _g.Player != null) { _g.Player.CancelMove(); _g.Player.Play(_g.Player.Idle); GameWindow.Open<SkillWindow>(_g, w => w.Mode = mode); } return null; } case "giPetShow": st.Set("pet", c.B(0) ? 1 : 0); return null;
                case "giPlayerGarb1": _g.Garb(c.I(0), false); return null; case "giPlayerGarb2": _g.Garb(c.I(0), true); return null; case "giAllPlayerGarb1": case "giAllPlayerGarb2": for (int i = 0; i < 4; i++) _g.Garb(i, n == "giAllPlayerGarb2"); return null;
                case "giPlayerCurrentRandomPosition": Wander(_g.Player, c.F(0), c.F(1)); return null; case "giPlayerRandomPosition": Wander(_g.PlayerAt(c.I(0)), c.F(1), c.F(2)); return null;
                case "giObjectDoAction": { Actor o = s?.Moving(c.S(0)); if (o == null) return null; int loops = c.I(2); if (!(loops < 0 ? o.Once(c.S(1)) : o.Play(c.S(1), loops, 0.2f, true))) { Debug.LogWarning($"object {c.S(0)} has no action {c.S(1)}"); return null; } if (c.B(3) && loops != 0) wait = () => o == null || !o.Visible || o.Held || !o.Playing; return null; }
                case "giShowSignpost": _g.Skills.Show(); return null; case "giHideGASkillObject": _g.Skills.Hide(); return null; case "giArenaSkillEnable": _g.Grant(26, c.B(0)); return null;
                default: Missing(n); char r = GameFunctions.All[c.Id].Result; return r == 'i' ? 0 : r == 'b' ? false : r == 'f' ? 0f : r == 's' ? "" : (object)null;
            }
        }
        /// Somewhere on open ground between two distances.
        /// A number as the original draws it: from the first one on, and the last one never comes. The mist of M13 has a fifth place and a fourth skull that the original never shows. Below: gives a number from 0 to below the given one.
        public static int Draw(int from, int to, Func<int, int> below) => to == from ? from : from + below(Math.Abs(to - from));
        void Wander(Actor a, float least, float most) { if (a == null || _g.Scene == null) return; for (int i = 0; i < 100; i++) { Vector2 d = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(least, most); Vector3 p = a.transform.position + new Vector3(d.x, 0, d.y); if (!_g.Scene.Floor.Floor(p, 100, 100, out float y)) continue; p.y = y; Vector3 mid = p + Vector3.up * 25; if ((_g.Scene.Wall.PushOut(mid, 14) - mid).sqrMagnitude > 0.01f) continue; a.CancelMove(); a.transform.position = p; return; } }
        void Effect(string name, int times, Vector3 at) { if (_g.Scene != null) EffectView.Create(name, _g.Scene.transform, at, Quaternion.identity, 1, Mathf.Max(0, times)); }
        void Missing(string n) { Unsupported.TryGetValue(n, out int k); Unsupported[n] = k + 1; if (k == 0) Debug.Log("[unsupported] " + n); }
        Actor Npc(string n) { SceneNpcView v = _g.Scene?.Npc(n); if (v == null) return null; if (v.Actor == null) _g.Scene.Show(v); return v.Actor; }
        /* in these the original shows somebody of the party with the weapon that is worn; every other action has empty hands */ static readonly HashSet<string> Armed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Z01", "Z03", "Z05", "J31" };
        void Weapon(Actor a, string action) { for (int i = 0; i < 4; i++) if (_g.PlayerNow(i) == a) { if (Armed.Contains(action)) a.Draw(x => BattleView.Arm(_g.Party, x, i)); else a.Sheathe(); return; } }
        object Do(Actor a, string action, int loops, bool block, out Func<bool> wait) { wait = null; a?.Rise(); if (a == null || !a.Play(action, loops, 0.2f, true)) return null; Weapon(a, action); if (block && a.Visible && (loops > 0 || loops < 0 && a.HasHold)) /* somebody who went with the old place is not waited for */ wait = () => a == null || !a.Visible || a.ReachedHoldOrEnd && (loops < 0 || !a.Playing); return null; }
        /* who already looks there keeps his pose */ static void Turn(Actor a, float yaw) { if (a == null) return; if (Mathf.Abs(Mathf.DeltaAngle(a.Yaw, yaw)) >= 0.5f) a.Rise(); a.Turn(yaw); a.Straighten(); } static void TurnTo(Actor a, Vector3 p) { Vector3 d = p - a.transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) Turn(a, Space.YawOf(d)); }
        object EndAction(Actor a, out Func<bool> wait) { wait = null; a?.Rise(); if (a == null || !a.Visible) { a?.Stop(); return null; } if (!a.End()) wait = () => a == null || !a.Visible || a.End(); return null; }
        object FaceNpc(Actor a, string npc, bool block, out Func<bool> wait) { wait = null; SceneNpcView v = _g.Scene?.Npc(npc); if (a == null || v == null) return null; TurnTo(a, v.Actor != null ? v.Actor.transform.position : v.Position); if (block) wait = Turned(a); return null; }
    }
}
