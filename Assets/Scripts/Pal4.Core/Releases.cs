// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What has been published: the list of releases as GitHub gives it, which of them is newer, and which file belongs to which kind of machine.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Pal4.Core
{
    /// A version such as "1.1 Alpha" or "v1.2-beta2": the numbers first, then the stage. The finished version comes after its own alpha and beta.
    public readonly struct GameVersion : IComparable<GameVersion>
    {
        static readonly Regex Form = new Regex(@"^\s*v?(\d{1,6}(?:\.\d{1,6}){0,3})(?:[\s\-_.]*(alpha|beta|rc)[\s\-_.]*(\d{0,6}))?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); static readonly string[] Stages = { "Alpha", "Beta", "RC" };
        readonly int[] _n; /* 3 is the finished one */ readonly int _stage, _turn; GameVersion(int[] n, int stage, int turn) { _n = n; _stage = stage; _turn = turn; }
        public static bool TryParse(string s, out GameVersion v)
        {
            v = default; Match m = Form.Match(s ?? ""); if (!m.Success) return false; string stage = m.Groups[2].Value, turn = m.Groups[3].Value;
            v = new GameVersion(m.Groups[1].Value.Split('.').Select(int.Parse).ToArray(), stage.Length == 0 ? 3 : Array.FindIndex(Stages, x => x.Equals(stage, StringComparison.OrdinalIgnoreCase)), turn.Length == 0 ? 0 : int.Parse(turn)); return true;
        }
        public int CompareTo(GameVersion o)
        {
            int At(int[] n, int i) => n == null || i >= n.Length ? 0 : n[i]; for (int i = 0; i < 4; i++) { int c = At(_n, i).CompareTo(At(o._n, i)); if (c != 0) return c; } return _stage != o._stage ? _stage.CompareTo(o._stage) : _turn.CompareTo(o._turn);
        }
        public override string ToString() => string.Join(".", _n ?? new[] { 0 }) + (_stage < 3 ? " " + Stages[_stage] + (_turn > 0 ? " " + _turn : "") : "");
    }

    public sealed class Published
    {
        public const string Page = "https://github.com/lovepush/Pal4.Unity/releases", List = "https://api.github.com/repos/lovepush/Pal4.Unity/releases?per_page=20", /* GitHub answers only 60 questions an hour for the list, but any number for the feed, which names no files */ Feed = Page + ".atom";
        public string Tag, Notes = ""; public GameVersion Version; public readonly List<string> Files = new List<string>();
        /// Names go into an address that a browser opens, and a mirror may have written them: nothing but plain letters is taken.
        static readonly Regex Plain = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._+\-]{0,150}\z", RegexOptions.CultureInvariant);
        /// The address is put together here and never taken from the list, so that it always leads to the files of this project.
        public string Link(string file) => file == null ? Page + "/tag/" + Tag : $"{Page}/download/{Tag}/{file}";
        /// The file for a machine: by a word in the name and by its ending.
        public string FileFor(string word, string ending) => Files.Find(f => f.EndsWith(ending, StringComparison.OrdinalIgnoreCase) && f.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        /// Drafts and names that are no version are left out. Throws FormatException when it is no list of releases.
        public static List<Published> Read(string json)
        {
            if (!(Json.Read(json) is List<object> all)) throw new FormatException("不是版本列表"); var l = new List<Published>();
            foreach (object o in all)
            {
                if (!(o is Dictionary<string, object> d)) throw new FormatException("不是版本列表"); object Get(Dictionary<string, object> x, string k) => x.TryGetValue(k, out object v) ? v : null;
                if (Get(d, "draft") is true || !(Get(d, "tag_name") is string tag) || !Plain.IsMatch(tag) || !GameVersion.TryParse(tag, out GameVersion version)) continue; var p = new Published { Tag = tag, Version = version, Notes = Words(Get(d, "body") as string) };
                if (Get(d, "assets") is List<object> files) foreach (object f in files) if (f is Dictionary<string, object> a && Get(a, "name") is string n && Plain.IsMatch(n)) p.Files.Add(n); l.Add(p);
            }
            return l;
        }
        /// The same from the feed of the page. Without the names of the files.
        public static List<Published> ReadFeed(string xml)
        {
            if (xml == null || xml.IndexOf("<feed", StringComparison.Ordinal) < 0) throw new FormatException("不是版本列表"); var l = new List<Published>();
            foreach (string e in xml.Split(new[] { "<entry>" }, StringSplitOptions.None).Skip(1))
            {
                Match m = Regex.Match(e, "/releases/tag/([^\"<>]+)\""); string tag = m.Groups[1].Value; if (!m.Success || !Plain.IsMatch(tag) || !GameVersion.TryParse(tag, out GameVersion version)) continue; string s = System.Net.WebUtility.HtmlDecode(Regex.Match(e, @"<content[^>]*>(.*?)</content>", RegexOptions.Singleline).Groups[1].Value);
                s = Regex.Replace(s, @"<h\d[^>]*>", "\n## "); s = Regex.Replace(s, @"\s*<li[^>]*>\s*", "\n- "); s = Regex.Replace(s, @"</t[hd]>\s*(?=<t[hd])", "　"); s = Regex.Replace(s, @"</(h\d|p|tr)>|<br\s*/?>", "\n"); l.Add(new Published { Tag = tag, Version = version, Notes = Words(System.Net.WebUtility.HtmlDecode(Regex.Replace(s, "<[^<>]*>", ""))) });
            }
            return l;
        }
        /// The newest version above the one in use that has a file for this machine; without a word for the file every version counts. Null when there is none.
        public static Published Newer(List<Published> all, GameVersion now, string word, string ending)
        {
            Published best = null; foreach (Published p in all) if (p.Version.CompareTo(now) > 0 && (word == null || p.FileFor(word, ending) != null) && (best == null || p.Version.CompareTo(best.Version) > 0)) best = p; return best;
        }

        const int Longest = 3000;
        /// The notes without the signs of Markdown, for a page of plain text.
        public static string Words(string s)
        {
            if (string.IsNullOrEmpty(s)) return ""; if (s.Length > 40000) s = s.Substring(0, 40000); var b = new StringBuilder(); int empty = 1;
            foreach (string raw in s.Replace("\r", "").Split('\n'))
            {
                string x = raw.Trim(); if (x.StartsWith("|", StringComparison.Ordinal)) { if (x.Trim('|', '-', ':', ' ').Length == 0) continue; x = string.Join("　", x.Trim('|').Split('|').Select(c => c.Trim())); }
                x = Regex.Replace(x, @"<[^<>]*>", ""); x = Regex.Replace(x, @"!\[[^\]]*\]\([^)]*\)", ""); x = Regex.Replace(x, @"\[([^\]]*)\]\([^)]*\)", "$1"); x = Regex.Replace(x, @"^#+\s*(.*)$", "【$1】"); x = Regex.Replace(x, @"^[-*+]\s+", "· "); x = x.Replace("**", "").Replace("`", "").Replace('<', '＜').Replace('>', '＞').Trim();
                if (x == "【】" || Regex.IsMatch(x, @"^-{3,}$")) x = ""; if (x.Length == 0) { if (empty++ == 0) b.Append('\n'); continue; } empty = 0; b.Append(x).Append('\n'); if (b.Length > Longest) { b.Length = Longest; b.Append("……"); break; }
            }
            return b.ToString().Trim();
        }
    }
}
