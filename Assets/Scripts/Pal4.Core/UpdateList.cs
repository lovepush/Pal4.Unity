// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The signed list of the files of a version. The files may come through sites of others, so nothing is used that is not signed.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Pal4.Core
{
    /// Published beside the files: "pal4-update 1", the tag, a line with SHA-256, size and name for every file, and the signature of all of it.
    public sealed class UpdateList
    {
        /// The public half of the key (RSA, exponent 65537). The other half never leaves the computer where versions are made (Tools/sign-update.ps1).
        public const string Key = "rNBdue3KQnVJ6k+bSoJOe/91Y1TK3vAPCcsiFkR7DNVOFjYLyj4DY8H0WNrunet6p8p4MSInsGvYKunnKe0+7esp41fsrTR+VFfgyv0jAV13KLdeqr/keX4mlXBiJdkaJLdgQO1rSaC4/72Pxgb4mKmXXIxwaneU6+MjKOUFbw6LcwnDCci4M+Tftb1K7khH5EyYVK00OC5bPG1C8eOOkXj6NvyUjsKGrYm8QzhnqPame6me6Ll+IwCbLaRNAq2G9YOT5Icel4aAuu2glLDZLBwMVEZWVBkATbhh7QVdoMzEebT7nFfi52JSoQ3LCFwxQyHqGgXGBMf9kqNz0N02nMny9VLRq3ppy0wUDhCULm8s6ldAodZtIw6RVNAxb8T0hO22NQaVAfkq6kPuFMiUHZd+sQFoZgLXike2gTLQopxJRhOo+UOyYkCPooAByUUIAwauKExiVgfvk0cjrROO6UZRVTMPNGAxWVjRANIExx2OroochG90vnwsMkodfKS5";
        const string Head = "pal4-update 1\n"; public static string NameFor(string tag) => $"Pal4.Unity-{tag}-update.txt";
        public string Tag; public readonly List<(string name, long size, string hash)> Files = new List<(string, long, string)>();
        /// Throws FormatException when it is no such list or not signed by the key.
        public static UpdateList Read(string text, string key = null)
        {
            text = (text ?? "").Replace("\r", ""); int i = text.IndexOf("\nsig ", StringComparison.Ordinal); if (i < Head.Length || !text.StartsWith(Head, StringComparison.Ordinal)) throw new FormatException("不是更新清单"); if (!Signed(Encoding.UTF8.GetBytes(text.Substring(0, i + 1)), Convert.FromBase64String(text.Substring(i + 5).Trim()), Convert.FromBase64String(key ?? Key))) throw new FormatException("更新清单的签名不对");
            string[] l = text.Substring(Head.Length, i - Head.Length).Split('\n'); var u = new UpdateList { Tag = l[0] }; foreach (string s in l.Skip(1)) { string[] w = s.Split(new[] { ' ' }, 3); if (w.Length != 3 || w[0].Length != 64 || !long.TryParse(w[1], out long size) || size <= 0) throw new FormatException("更新清单写错了"); u.Files.Add((w[2], size, w[0].ToLowerInvariant())); } return u;
        }
        static readonly byte[] Sha256 = { 0x30, 0x31, 0x30, 0x0d, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05, 0x00, 0x04, 0x20 };
        /// RSASSA-PKCS1-v1_5 with SHA-256: the whole block is built and compared, not taken apart. Written out because the classes of the system differ between Mono and IL2CPP.
        static bool Signed(byte[] text, byte[] sig, byte[] modulus)
        {
            BigInteger Big(IEnumerable<byte> b) => new BigInteger(b.Reverse().Concat(new byte[] { 0 }).ToArray()); if (modulus.Length < 256 || sig.Length != modulus.Length) return false; BigInteger n = Big(modulus), s = Big(sig); if (s >= n) return false; byte[] hash; using (SHA256 h = SHA256.Create()) hash = h.ComputeHash(text);
            IEnumerable<byte> block = new byte[] { 0, 1 }.Concat(Enumerable.Repeat((byte)0xff, modulus.Length - 3 - Sha256.Length - hash.Length)).Concat(new byte[] { 0 }).Concat(Sha256).Concat(hash); return BigInteger.ModPow(s, 65537, n) == Big(block);
        }
    }
}
