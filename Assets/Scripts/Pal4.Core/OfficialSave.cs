// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The order of the sections follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.IO;

namespace Pal4.Core
{
    /// <summary>
    /// A save file of the original game (save\N.dat). It is read whole and written byte for byte as the original does it.
    /// What the parts mean for this program is not decided here.
    /// </summary>
    public sealed class OfficialSave
    {
        public const string Folder = "save"; public const int Slots = 7, Bags = 5, Members = 4, Elements = 5, Stats = 36, Texts = 13, Words = 10;
        public sealed class Piece { public int Sequence, Id, Type; public string[] Text = new string[Texts]; public int[] Word = new int[Words], Stat = new int[Stats]; }
        public sealed class Bag { public readonly List<(int sequence, int count, int id)> Items = new List<(int, int, int)>(); public int Chosen; }
        public sealed class Member { public XmlNode Basic, Player; public readonly List<int>[] Spells = new List<int>[Elements]; public readonly List<(int spell, int points)>[] Points = new List<(int, int)>[Elements]; public List<int> Stunts = new List<int>(); public Member() { for (int i = 0; i < Elements; i++) { Spells[i] = new List<int>(); Points[i] = new List<(int, int)>(); } } }
        /// <summary>What a place that was visited keeps: its things, its monsters, and for each floor of its map the points where the player stood.</summary>
        public sealed class Visit { public string World = "", Variant = ""; public readonly List<(int kind, XmlNode data)>[] Groups = { new List<(int, XmlNode)>(), new List<(int, XmlNode)>() }; public uint Map; public readonly List<uint[]> Floors = new List<uint[]>(); }

        public string Place = ""; public int[] Head = new int[13]; public List<int> Unused = new List<int>(), RecentPieces = new List<int>(), PieceTree = new List<int>(), RecentItems = new List<int>(), ItemTree = new List<int>();
        public XmlNode Game, Money, Party, Arena, Camera, Controller; public readonly List<int>[] Recipes = { new List<int>(), new List<int>(), new List<int>() }; public int NextPiece = 1, NextItem = 1;
        public readonly List<Piece>[] Pieces = new List<Piece>[Slots]; public readonly Bag[] Items = new Bag[Bags]; public readonly Member[] Players = new Member[Members]; public readonly List<Visit> Visits = new List<Visit>();
        public OfficialSave() { for (int i = 0; i < Slots; i++) Pieces[i] = new List<Piece>(); for (int i = 0; i < Bags; i++) Items[i] = new Bag(); for (int i = 0; i < Members; i++) Players[i] = new Member(); }

        // ---- the marks between the sections
        const string GameMark = "GA_SERIALIZE_FLAG", BagMark = "IY_SERIALIZE_FLAG", PieceMark = "EC_SERIALIZE_FLAG", PartyMark = "P_MGR_SERIALIZE_FLAG", PlayerMark = "PR_SERIALIZE_FLAG", MagicMark = "MGC_HOST_SER_FLAG", ArenaMark = "ARENA_SERIALIZE_FLAG";

        // ---- reading
        /// <summary>Whether this looks like such a file: a short name of a place, thirteen numbers and the first mark.</summary>
        public static bool Is(byte[] b) { try { var r = new ByteReader(b); if (r.Count(256) is int n && n >= 0) r.Bytes(n); r.Bytes(52); return Name(r) == GameMark; } catch (InvalidDataException) { return false; } }
        static string Name(ByteReader r) { int n = r.Count(4096); byte[] b = r.Bytes(n); return Gbk.Decode(b); }
        static void Mark(ByteReader r, string want) { int at = r.Pos; string s = Name(r); if (s != want) throw new InvalidDataException($"不是官方存档：{at} 处应为 {want}"); }
        static List<int> List(ByteReader r) { int n = r.Count(1000000); r.Need(checked(n * 4)); var l = new List<int>(n); for (int i = 0; i < n; i++) l.Add(r.I32()); return l; }
        public static OfficialSave Read(byte[] b)
        {
            if (!Is(b)) throw new InvalidDataException("不是官方存档"); var r = new ByteReader(b); var s = new OfficialSave { Place = Name(r) }; for (int i = 0; i < 13; i++) s.Head[i] = r.I32();
            Mark(r, GameMark); s.Unused = List(r); s.Game = XmlNode.Document(r);
            Mark(r, BagMark); s.Money = XmlNode.Document(r); for (int i = 0; i < 3; i++) s.Recipes[i].AddRange(List(r)); s.NextPiece = r.I32();
            for (int k = 0; k < Slots; k++)
            {
                Mark(r, PieceMark); for (int n = r.Count(100000); n > 0; n--) { var p = new Piece { Sequence = r.I32(), Id = r.I32(), Type = r.I32() }; for (int i = 0; i < Texts; i++) p.Text[i] = Name(r); for (int i = 0; i < Words; i++) p.Word[i] = r.I32(); for (int i = 0; i < Stats; i++) p.Stat[i] = r.I32(); s.Pieces[k].Add(p); }
            }
            s.RecentPieces = List(r); s.PieceTree = List(r); s.NextItem = r.I32(); foreach (Bag g in s.Items) { for (int n = r.Count(100000); n > 0; n--) { int q = r.I32(), c = r.I32(); g.Items.Add((q, c, r.I32())); } g.Chosen = r.I32(); } s.RecentItems = List(r); s.ItemTree = List(r);
            Mark(r, PartyMark); foreach (Member m in s.Players)
            {
                Mark(r, PlayerMark); m.Basic = XmlNode.Document(r); m.Player = XmlNode.Document(r); Mark(r, MagicMark); for (int e = 0; e < Elements; e++) { m.Spells[e].AddRange(List(r)); for (int n = r.Count(10000); n > 0; n--) { int k = r.I32(); m.Points[e].Add((k, r.I32())); } } m.Stunts = List(r);
            }
            s.Party = XmlNode.Document(r); for (int n = r.Count(10000); n > 0; n--)
            {
                var v = new Visit { World = Name(r), Variant = Name(r) }; foreach (var g in v.Groups) for (int c = r.Count(100000); c > 0; c--) { int kind = r.I32(); g.Add((kind, kind < 0 ? null : XmlNode.Document(r))); }
                v.Map = r.U32(); for (int c = (int)(v.Map & 0xffff); c > 0; c--) { int w = r.Count(4000000); r.Need(checked(w * 4)); var f = new uint[w]; for (int i = 0; i < w; i++) f[i] = r.U32(); v.Floors.Add(f); } s.Visits.Add(v);
            }
            Mark(r, ArenaMark); s.Arena = XmlNode.Document(r); s.Camera = XmlNode.Document(r); s.Controller = XmlNode.Document(r); if (r.Remaining != 0) throw new InvalidDataException($"官方存档末尾多出 {r.Remaining} 字节"); return s;
        }

        // ---- writing
        sealed class Out
        {
            readonly MemoryStream _m = new MemoryStream(); readonly byte[] _b = new byte[4]; public byte[] All => _m.ToArray();
            public void I(int v) { _b[0] = (byte)v; _b[1] = (byte)(v >> 8); _b[2] = (byte)(v >> 16); _b[3] = (byte)(v >> 24); _m.Write(_b, 0, 4); }
            public void S(string s) { byte[] b = Gbk.Encode(s ?? ""); I(b.Length); _m.Write(b, 0, b.Length); } public void L(List<int> l) { I(l.Count); foreach (int v in l) I(v); }
            public void Doc(XmlNode n) { I(1); I(1); Node(n); }
            void Node(XmlNode n)
            {
                S(n.Name); I(n.Attributes.Count); foreach (KeyValuePair<string, object> a in n.Attributes) switch (a.Value)
                {
                    case sbyte c: I(0); S(a.Key); _m.WriteByte((byte)c); break; case int i: I(1); S(a.Key); I(i); break; case float f: I(2); S(a.Key); byte[] q = BitConverter.GetBytes(f); _m.Write(q, 0, 4); break;
                    case string s: I(3); S(a.Key); S(s); break; case byte[] b: I(4); S(a.Key); I(b.Length); _m.Write(b, 0, b.Length); break; default: throw new InvalidDataException("no such kind of value: " + a.Key);
                }
                I(n.Children.Count); foreach (XmlNode c in n.Children) Node(c);
            }
        }
        public byte[] Write()
        {
            var o = new Out(); o.S(Place); foreach (int h in Head) o.I(h); o.S(GameMark); o.L(Unused); o.Doc(Game); o.S(BagMark); o.Doc(Money); foreach (List<int> l in Recipes) o.L(l); o.I(NextPiece);
            foreach (List<Piece> g in Pieces) { o.S(PieceMark); o.I(g.Count); foreach (Piece p in g) { o.I(p.Sequence); o.I(p.Id); o.I(p.Type); foreach (string t in p.Text) o.S(t); foreach (int w in p.Word) o.I(w); foreach (int w in p.Stat) o.I(w); } }
            o.L(RecentPieces); o.L(PieceTree); o.I(NextItem); foreach (Bag g in Items) { o.I(g.Items.Count); foreach (var (sequence, count, id) in g.Items) { o.I(sequence); o.I(count); o.I(id); } o.I(g.Chosen); } o.L(RecentItems); o.L(ItemTree); o.S(PartyMark);
            foreach (Member m in Players) { o.S(PlayerMark); o.Doc(m.Basic); o.Doc(m.Player); o.S(MagicMark); for (int e = 0; e < Elements; e++) { o.L(m.Spells[e]); o.I(m.Points[e].Count); foreach (var (spell, points) in m.Points[e]) { o.I(spell); o.I(points); } } o.L(m.Stunts); }
            o.Doc(Party); o.I(Visits.Count); foreach (Visit v in Visits) { o.S(v.World); o.S(v.Variant); foreach (var g in v.Groups) { o.I(g.Count); foreach (var (kind, data) in g) { o.I(kind); if (kind >= 0) o.Doc(data); } } if ((v.Map & 0xffff) != v.Floors.Count) throw new InvalidDataException("floors of " + v.World + "/" + v.Variant); o.I((int)v.Map); foreach (uint[] f in v.Floors) { o.I(f.Length); foreach (uint w in f) o.I((int)w); } }
            o.S(ArenaMark); o.Doc(Arena); o.Doc(Camera); o.Doc(Controller); return o.All;
        }
        /// <summary>A new block of values; the original keeps them in the order of their names.</summary>
        public static XmlNode Block(string name, IDictionary<string, object> values) { var n = new XmlNode { Name = name }; var keys = new List<string>(values.Keys); keys.Sort(string.CompareOrdinal); foreach (string k in keys) n.Attributes[k] = values[k]; return n; }
        public static int Bits(float f) => BitConverter.ToInt32(BitConverter.GetBytes(f), 0); public static float Float(int i) => BitConverter.ToSingle(BitConverter.GetBytes(i), 0);
    }
}
