// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Reading the data files of packs: every mistake is told in words for the player.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// Pictures by their names. A name may end with a star, which stands for any letters.
    public sealed class PictureList
    {
        readonly HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly List<string> _starts = new List<string>(); public int Count => _names.Count + _starts.Count;
        public void Add(string name) { if (name.EndsWith("*")) _starts.Add(name.Substring(0, name.Length - 1)); else _names.Add(name); }
        public bool Has(string picture) => _names.Contains(picture) || _starts.Any(s => picture.StartsWith(s, StringComparison.OrdinalIgnoreCase));
    }

    /// The outermost brackets of a data file.
    public sealed class PackWords
    {
        readonly Dictionary<string, object> _o; readonly string _where; public PackWords(Dictionary<string, object> o, string where) { _o = o; _where = where; }
        public static PackageException Wrong(string why) => new PackageException(why);
        public static PackWords Read(string text) { Dictionary<string, object> o; try { o = Json.Read(text) as Dictionary<string, object>; } catch (FormatException e) { throw Wrong(e.Message); } return new PackWords(o ?? throw Wrong("最外层要用花括号"), ""); }
        public bool Has(string key) => _o.ContainsKey(key);
        public float Number(string key, float usual, float least, float most) { if (!_o.TryGetValue(key, out object v)) return usual; if (!(v is decimal n) || n < (decimal)least || n > (decimal)most) throw Wrong($"{_where}“{key}”要写成 {least}～{most} 的数字"); return (float)n; }
        public string Text(string key) => !_o.TryGetValue(key, out object v) ? null : v is string s && s.Trim().Length > 0 ? s.Trim() : throw Wrong($"{_where}“{key}”要写成文字");
        public bool Flag(string key) => _o.TryGetValue(key, out object v) && (v is bool b ? b : throw Wrong($"{_where}“{key}”要写成 true 或 false"));
        public void Names(string key, PictureList to) { if (!_o.TryGetValue(key, out object v)) return; if (!(v is List<object> l) || l.Count == 0 || l.Count > 400 || l.Any(x => !(x is string s) || s.Trim('*', ' ').Length == 0)) throw Wrong($"{_where}“{key}”要写成有内容的方括号列表，每项是一个贴图名"); foreach (object x in l) to.Add(((string)x).Trim()); }
        public void List(string key, List<string> to, int most) { if (!_o.TryGetValue(key, out object v)) return; if (!(v is List<object> l) || l.Count == 0 || l.Count > most || l.Any(x => !(x is string s) || s.Trim().Length == 0)) throw Wrong($"{_where}“{key}”要写成有内容的方括号列表，每项是一个名字"); foreach (object x in l) to.Add(((string)x).Trim()); }
        public List<PackWords> Items(string key, int most) { if (!_o.TryGetValue(key, out object v)) return new List<PackWords>(); if (!(v is List<object> l) || l.Count == 0 || l.Count > most) throw Wrong($"“{key}”要写成有内容的方括号列表，最多 {most} 项"); return l.Select((x, i) => new PackWords(x as Dictionary<string, object> ?? throw Wrong($"“{key}”的每一项要用花括号"), $"“{key}”第 {i + 1} 项的")).ToList(); }
        /// Left, top, right, bottom of a picture in shares.
        public float[] Area(string key) { if (!_o.TryGetValue(key, out object v)) return new float[] { 0, 0, 1, 1 }; if (!(v is List<object> q) || q.Count != 4 || q.Any(n => !(n is decimal m) || m < 0 || m > 1)) throw Wrong($"{_where}“{key}”要写成四个 0～1 的数字：左、上、右、下"); float[] a = q.Select(n => (float)(decimal)n).ToArray(); if (a[2] <= a[0] || a[3] <= a[1]) throw Wrong($"{_where}“{key}”是空的"); return a; }
        public void Only(params string[] keys) { foreach (string key in _o.Keys) if (Array.IndexOf(keys, key) < 0) throw Wrong($"{_where}“{key}”不认识"); }
    }
}
