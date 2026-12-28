// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The form of the package follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Pal4.Core
{
    /// <summary>
    /// The list in a package of saves of OpenPAL4 (*.pal4save): a ZIP with manifest.tsv, which names the length and the SHA-256 of every file, and save/N.dat with its picture.
    /// The saves themselves are those of the original game, see <see cref="OfficialSave"/>.
    /// </summary>
    public sealed class SavePackage
    {
        public const string Suffix = ".pal4save", List = "manifest.tsv", Head = "OPENPAL4-SAVE-1";
        readonly Dictionary<string, (long size, string hash)> _files = new Dictionary<string, (long, string)>(StringComparer.OrdinalIgnoreCase); readonly HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public int Count => _files.Count;
        /// <summary>Null when this is the list of something else.</summary>
        public static SavePackage Read(byte[] list)
        {
            string[] lines = Encoding.UTF8.GetString(list).Replace("\r", "").Split('\n'); if (lines[0] != Head) return null; var p = new SavePackage();
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue; string[] c = lines[i].Split('\t'); if (c.Length != 3 || !long.TryParse(c[0], System.Globalization.NumberStyles.None, null, out long size) || c[1].Length != 64 || c[2].Length == 0 || p._files.ContainsKey(c[2])) throw new InvalidDataException("存档包的清单有错误：第 " + (i + 1) + " 行"); p._files[c[2]] = (size, c[1]);
            }
            if (p._files.Count == 0) throw new InvalidDataException("存档包的清单是空的"); return p;
        }
        /// <summary>What is not in the list, or not as it says, is damaged.</summary>
        public void Check(string path, byte[] data)
        {
            if (!_files.TryGetValue(path, out var f)) throw new InvalidDataException("存档包的清单里没有这个文件：" + path); using (SHA256 h = SHA256.Create()) if (data.Length != f.size || !BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").Equals(f.hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("存档包已损坏：" + path); _seen.Add(path);
        }
        /// <summary>After everything has been read: a save that the list names has to be there.</summary>
        public void Whole() { foreach (string f in _files.Keys) if (f.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) && !_seen.Contains(f)) throw new InvalidDataException("存档包不完整，缺少 " + f); }
        /// <summary>N.dat, N.png …, also with leading zeros. A number of up to four digits; the saves of a game go from 0 to 99.</summary>
        public static bool Numbered(string name, string ext, out int slot) { slot = -1; int l = name.Length - ext.Length; return l > 0 && l < 5 && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && int.TryParse(name.Substring(0, l), System.Globalization.NumberStyles.None, null, out slot); }
    }
}
