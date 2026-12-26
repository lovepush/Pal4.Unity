// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// A small strict reader of JSON for files that players and authors of packs write by hand. What is wrong is told with its line.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Pal4.Core
{
    public static class Json
    {
        const int Deepest = 32;

        /// An object is a Dictionary, a list is a List, the rest are string, decimal, bool and null. Throws FormatException with words for the player.
        public static object Read(string text)
        {
            var r = new Reader { S = text ?? "" }; if (r.S.Length > 0 && r.S[0] == '\ufeff') r.I = 1;
            object v = r.Value(0); r.Skip(); if (r.I < r.S.Length) throw r.Wrong("后面有多余的内容"); return v;
        }

        sealed class Reader
        {
            public string S; public int I;
            public FormatException Wrong(string why) { int line = 1; for (int i = 0; i < I && i < S.Length; i++) if (S[i] == '\n') line++; return new FormatException($"第 {line} 行{why}"); }
            public void Skip() { while (I < S.Length && (S[I] == ' ' || S[I] == '\t' || S[I] == '\r' || S[I] == '\n')) I++; }
            char Next() { Skip(); if (I >= S.Length) throw Wrong("没有写完"); return S[I]; }

            public object Value(int depth)
            {
                if (depth > Deepest) throw Wrong("套得太深"); char c = Next();
                if (c == '{') return Map(depth); if (c == '[') return Items(depth); if (c == '"') return Text();
                if (Word("true")) return true; if (Word("false")) return false; if (Word("null")) return null;
                return Number();
            }

            bool Word(string w) { if (string.CompareOrdinal(S, I, w, 0, w.Length) != 0) return false; I += w.Length; return true; }

            Dictionary<string, object> Map(int depth)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal); I++; if (Next() == '}') { I++; return d; }
                while (true)
                {
                    if (Next() != '"') throw Wrong(S[I] == '}' ? "多了一个逗号" : "的名字要放在英文双引号里"); string key = Text(); if (d.ContainsKey(key)) throw Wrong($"重复写了“{key}”");
                    if (Next() != ':') throw Wrong($"“{key}”后面缺少英文冒号"); I++; d[key] = Value(depth + 1);
                    char c = Next(); if (c == '}') { I++; return d; } if (c != ',') throw Wrong("缺少英文逗号"); I++;
                }
            }

            List<object> Items(int depth)
            {
                var l = new List<object>(); I++; if (Next() == ']') { I++; return l; }
                while (true)
                {
                    if (Next() == ']') throw Wrong("多了一个逗号"); l.Add(Value(depth + 1));
                    char c = Next(); if (c == ']') { I++; return l; } if (c != ',') throw Wrong("缺少英文逗号"); I++;
                }
            }

            string Text()
            {
                var b = new StringBuilder(); I++;
                while (true)
                {
                    if (I >= S.Length || S[I] == '\n') throw Wrong("的文字缺少结尾的双引号"); char c = S[I++]; if (c == '"') return b.ToString(); if (c < 32) throw Wrong("的文字里有不允许的字符"); if (c != '\\') { b.Append(c); continue; }
                    if (I >= S.Length) throw Wrong("没有写完"); c = S[I++];
                    switch (c)
                    {
                        case '"': case '\\': case '/': b.Append(c); break;
                        case 'b': b.Append('\b'); break;
                        case 'f': b.Append('\f'); break;
                        case 'n': b.Append('\n'); break;
                        case 'r': b.Append('\r'); break;
                        case 't': b.Append('\t'); break;
                        case 'u': if (I + 4 > S.Length || !ushort.TryParse(S.Substring(I, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort u)) throw Wrong("的 \\u 写错了"); b.Append((char)u); I += 4; break;
                        default: throw Wrong("的反斜杠写错了，路径请用 /");
                    }
                }
            }

            object Number()
            {
                int from = I; bool Digits() { int a = I; while (I < S.Length && S[I] >= '0' && S[I] <= '9') I++; return I > a; }
                if (S[I] == '-') I++; int whole = I; bool ok = Digits() && (S[whole] != '0' || I == whole + 1);
                if (ok && I < S.Length && S[I] == '.') { I++; ok = Digits(); }
                if (ok && I < S.Length && (S[I] == 'e' || S[I] == 'E')) { I++; if (I < S.Length && (S[I] == '+' || S[I] == '-')) I++; ok = Digits(); }
                if (ok && decimal.TryParse(S.Substring(from, I - from), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal d)) return d; I = from; throw Wrong("看不懂");
            }
        }
    }
}
