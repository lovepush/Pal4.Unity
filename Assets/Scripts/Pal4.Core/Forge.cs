// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Forging rules follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
using System;
using System.Collections.Generic;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Core
{
    /// <summary>The part of a save that forging reads and writes.</summary>
    public interface IForgeStore { int Get(string key, int fallback); void Set(string key, int value); int Count(int id); void Add(int id, int n); int Money { get; set; } }

    public enum ForgeState { Ready, NotLearned, NoMoney, NoMaterial, NoTarget, WrongKind, NoPotential, NoCapacity, SameSkill, Full }

    /// <summary>
    /// A piece of equipment that was strengthened or given a skill gets a number of its own from <see cref="First"/> on.
    /// The save only keeps the original id and the recipes used, so the stats are always worked out from the player's own tables.
    /// </summary>
    public sealed class Forge
    {
        public const int First = 1000000, Fee = 80;
        static readonly string[] Main = { "PRI_MAX_HP", "PRI_ADDED_RAGE", "PRI_MAX_MP", "PRI_WU", "PRI_DEFENCE", "PRI_SPEED", "PRI_LUCKY", "PRI_MAGIC_ATTACK" };
        static readonly string[] Rate = { "PSA_ADDED_CRITICAL", "PSA_FEND_OFF", "PSA_ADDED_HITTING", "PSA_PAY_FOR_SPARE" };
        static readonly string[] Element = { "WATER", "FIRE", "THUNDER", "AIR", "EARTH" }, Channel = { "PHYSICAL", "WATER", "FIRE", "THUNDER", "AIR", "EARTH" };
        static readonly string[] Kind = { "EET_SWORD", "EET_DSWORD", "EET_INSTRUMENT", "EET_HELMET", "EET_CORSELET", "EET_LEGHARNESS", "EET_ORNAMENT" };
        readonly CombatTables _t; readonly IForgeStore _s; readonly Func<int> _random;
        public Forge(CombatTables t, IForgeStore s, Func<int> random) { _t = t; _s = s; _random = random; }

        // ---- pieces
        static string Key(int id, string part) => "made/" + (id - First) + "/" + part;
        public int BaseOf(int id) => id < First ? id : _s.Get(Key(id, "base"), 0);
        public Row RowOf(int id) => _t.Find("Equip", BaseOf(id));
        public int Potential(int id) { Row r = RowOf(id); return r == null ? 0 : id < First ? r.I("EA_FORGE_POTENTIAL") : _s.Get(Key(id, "potential"), 0); }
        public int Capacity(int id) => RowOf(id)?.I("EA_LING_CAPACITY") ?? 0;
        /// <summary>The recipe whose skill was put on the piece, or null.</summary>
        public Row Enchantment(int id) => id < First ? null : _t.Find("Prescription", _s.Get(Key(id, "skill"), 0));
        public int Skill(int id) { Row e = Enchantment(id), r = RowOf(id); return e != null ? e.I("PRA_SKILL_ID") : r == null ? 0 : r.I("EA_SKILL_ID"); }
        public int Times(int id) => id < First ? 0 : _s.Get(Key(id, "times"), 0);
        /// <summary>A piece from a save of the original brings its own numbers, because that keeps only what came out and not the recipes. They stand under this name, numbered as there.</summary>
        public const string Own = "own"; int Kept(int id, int i) => _s.Get(Key(id, Own + "/" + i), 0); static float Of(int bits) => BitConverter.ToSingle(BitConverter.GetBytes(bits), 0); public bool Brought(int id) => id >= First && _s.Get(Key(id, Own), 0) != 0;
        /// <summary>The share of cost that a piece spares.</summary>
        public float Spare(int id) => Brought(id) ? Of(Kept(id, 12)) : RowOf(id)?.F("CA_PAY_FOR_SPARE") ?? 0;
        public CombatStats Stats(int id)
        {
            Row r = RowOf(id); if (r == null) return new CombatStats(); CombatStats s = CombatStats.Read(r.Table, r.Cells);
            if (Brought(id)) { for (int i = 0; i < 8; i++) s.Main[i] = Kept(id, 1 + i); for (int i = 0; i < 3; i++) s.Rate[i] = Of(Kept(id, 9 + i)); for (int i = 0; i < 6; i++) { s.Extra[i] = Kept(id, 13 + i); s.React[i] = Of(Kept(id, 19 + i)); s.Resist[i] = Of(Kept(id, 25 + i)); } for (int i = 0; i < 5; i++) s.Element[i] = Kept(id, 31 + i); }
            for (int i = 0; i < Times(id); i++) { Row p = _t.Find("Prescription", _s.Get(Key(id, "with/" + i), 0)); if (p != null) Improve(s, p); } return s;
        }
        public static void Improve(CombatStats s, Row p)
        {
            bool share = p.I("CALC_TYPE") != 0; float Whole(float v, string f) => v + (share ? (float)Math.Truncate(v * p.F(f) * 0.01) : p.F(f)); float Part(float v, string f) => share ? (float)(v + v * p.F(f) * 0.01) : v + p.F(f);
            for (int i = 0; i < 8; i++) s.Main[i] = Whole(s.Main[i], Main[i]); for (int i = 0; i < 5; i++) s.Element[i] = Whole(s.Element[i], "EFE_" + Element[i]); for (int i = 0; i < 3; i++) s.Rate[i] = Part(s.Rate[i], Rate[i]);
            for (int i = 0; i < 6; i++) { s.Extra[i] = Whole(s.Extra[i], "PAA_" + Channel[i] + "_ADD"); s.Resist[i] = Part(s.Resist[i], "PAA_" + Channel[i] + "_EXTRACT"); s.React[i] = Part(s.React[i], "PAA_" + Channel[i] + "_REACT"); }
        }
        // ---- where a piece is: in the bag, or on somebody of the party
        /// <summary>A piece in the bag (<see cref="Who"/> is -1) or on a member. The empty one is nowhere, although its numbers are those of the first place of the first member.</summary>
        public readonly struct Spot { public readonly int Id, Who, Slot; public Spot(int id, int who = -1, int slot = 0) { Id = id; Who = who; Slot = slot; } public bool Worn => Id != 0 && Who >= 0; }
        public const int Slots = 6; static string WornKey(int who, int slot) => "worn/" + who + "/" + slot;
        /// <summary>Who is with the party, and what is to be done when something worn has changed. Set by the game.</summary>
        public Func<IEnumerable<int>> Members = () => new int[0]; public Action<int> Changed = who => { };
        /// <summary>Everything that is worn now.</summary>
        public IEnumerable<Spot> WornPieces() { foreach (int who in Members()) for (int i = 0; i < Slots; i++) { int id = _s.Get(WornKey(who, i), 0); if (id != 0) yield return new Spot(id, who, i); } }
        /// <summary>The pieces that count as this one: plain ones, strengthened ones with a number of their own, worn ones.</summary>
        public List<Spot> Like(int id) { var l = new List<Spot>(); if (_s.Count(id) > 0) l.Add(new Spot(id)); int made = _s.Get("made/next", 0); for (int i = 0; i < made; i++) if (_s.Get(Key(First + i, "base"), 0) == id && _s.Count(First + i) > 0) l.Add(new Spot(First + i)); foreach (Spot w in WornPieces()) if (BaseOf(w.Id) == id) l.Add(w); return l; }
        /// <summary>How many of a material there are. Equipment also counts when it is worn or was strengthened, as in the original.</summary>
        public int Have(int id) { int n = _s.Count(id); if (_t.Find("Equip", id) == null) return n; foreach (Spot s in Like(id)) if (s.Worn || s.Id != id) n += s.Worn ? 1 : _s.Count(s.Id); return n; }
        /// <summary>The piece in the bag that the story takes for this one, or 0: a plain one, else the one that a smith has done least to. What is worn stays, as in the original.</summary>
        public int InBag(int id) { if (_s.Count(id) > 0) return id; int best = 0, least = int.MaxValue; foreach (Spot s in Like(id)) { int done = 2 * Times(s.Id) + (Brought(s.Id) ? 2 : 0) + (Enchantment(s.Id) != null ? 1 : 0); if (!s.Worn && done < least) { best = s.Id; least = done; } } return best; }
        /// <summary>How many of this kind there are at all: whatever was done to them, and worn by anybody, also by those who are away.</summary>
        public int Owned(int id) { int n = _s.Count(id), made = _s.Get("made/next", 0); for (int i = 0; i < made; i++) if (_s.Get(Key(First + i, "base"), 0) == id) n += _s.Count(First + i); for (int who = 0; who < 4; who++) for (int i = 0; i < Slots; i++) if (_s.Get(WornKey(who, i), 0) is int w && w != 0 && BaseOf(w) == id) n++; return n; }
        /// <summary>The piece of equipment that a recipe takes as a material, or 0.</summary>
        public int Consumes(Row p) { if (p.I("TYPE") == 0) foreach (KeyValuePair<int, int> m in Materials(p)) if (_t.Find("Equip", m.Key) != null) return m.Key; return 0; }
        bool There(Spot s) => s.Id != 0 && (s.Worn ? _s.Get(WornKey(s.Who, s.Slot), 0) == s.Id : _s.Count(s.Id) > 0);

        /// <summary>Turns one piece into a piece with its own number, in the bag or where it is worn.</summary>
        int Single(Spot at)
        {
            int id = at.Id; if (id >= First) return id; int n = _s.Get("made/next", 0); _s.Set("made/next", n + 1); int made = First + n; _s.Set(Key(made, "base"), id); _s.Set(Key(made, "potential"), Potential(id)); if (at.Worn) _s.Set(WornKey(at.Who, at.Slot), made); else { _s.Add(id, -1); _s.Add(made, 1); /* it is still the same piece */ _s.Set("new/" + made, _s.Get("new/" + id, 0)); } return made;
        }

        // ---- recipes: type 0 makes a new piece, 1 strengthens, 2 gives a skill
        public bool Learned(int recipe) => _s.Get("recipe/" + recipe, 0) > 0;
        public static IEnumerable<KeyValuePair<int, int>> Materials(Row p)
        {
            var seen = new HashSet<int>(); for (int i = 1; i <= 4; i++) { int n = p.I("P_MAT_" + i + "_NUMBER"), id = p.I("P_MAT_" + i); if (n > 0 && seen.Add(id)) yield return new KeyValuePair<int, int>(id, n); }
        }
        public static bool Suits(Row p, Row equip) { int t = equip.I("TYPE"); return t >= 0 && t < Kind.Length && p.I(Kind[t]) > 0; }
        public static int Chance(int left) => left >= 0 ? 100 : Math.Max(6, 11 + left);
        public ForgeState Check(Row p, int target, bool shop) => Check(p, new Spot(target), shop);
        /// <summary>The spot is the piece to work on, or for a new piece the equipment that goes into it (nothing: the first one there is).</summary>
        public ForgeState Check(Row p, Spot at, bool shop)
        {
            int target = at.Id;
            if (!Learned(p.I("ID"))) return ForgeState.NotLearned; if (shop && _s.Money < Fee) return ForgeState.NoMoney; int type = p.I("TYPE");
            if (type == 0) { if (Owned(p.I("PRA_PRODUCT_ID")) >= 99) return ForgeState.Full; if (target != 0 && (!There(at) || BaseOf(target) != Consumes(p))) return ForgeState.NoTarget; }
            else { Row r = RowOf(target); if (r == null || !There(at)) return ForgeState.NoTarget; if (!Suits(p, r)) return ForgeState.WrongKind; if (type == 1 && Potential(target) <= 0) return ForgeState.NoPotential; }
            foreach (KeyValuePair<int, int> m in Materials(p)) if (Have(m.Key) < m.Value) return ForgeState.NoMaterial;
            if (type == 2) { if (Capacity(target) < p.I("PRA_NEED_MAGIC")) return ForgeState.NoCapacity; int now = Skill(target); if (now != 0 && now == p.I("PRA_SKILL_ID")) return ForgeState.SameSkill; }
            return ForgeState.Ready;
        }
        /// <summary>Whether the new piece takes the place of the worn one that goes into it. The original does not ask for the level here.</summary>
        static bool Stays(Row p, Spot at) => p.I("TYPE") == 0 && at.Worn;
        public int Use(Row p, int target, bool shop, out int piece) => Use(p, new Spot(target), shop, out piece);
        /// <summary>Uses the recipe. Returns the piece, or 0 when strengthening failed; materials and potential are gone either way.</summary>
        public int Use(Row p, Spot at, bool shop, out int piece)
        {
            piece = 0; int type = p.I("TYPE"), eaten = Consumes(p); if (eaten != 0 && at.Id == 0) { List<Spot> l = Like(eaten); if (l.Count > 0) at = l[0]; } ForgeState s = Check(p, at, shop); if (s != ForgeState.Ready) throw new InvalidOperationException("forge: " + s); bool stays = Stays(p, at);
            foreach (KeyValuePair<int, int> m in Materials(p)) { int n = m.Value; if (m.Key == eaten) { if (at.Worn) _s.Set(WornKey(at.Who, at.Slot), 0); else _s.Add(at.Id, -1); n--; while (n > 0) { Spot more = Like(eaten)[0]; if (more.Worn) { _s.Set(WornKey(more.Who, more.Slot), 0); Changed(more.Who); } else _s.Add(more.Id, -1); n--; } } else _s.Add(m.Key, -n); } if (shop) _s.Money -= Fee;
            if (type == 0) { piece = p.I("PRA_PRODUCT_ID"); if (stays) _s.Set(WornKey(at.Who, at.Slot), piece); else _s.Add(piece, 1); if (at.Worn) Changed(at.Who); return piece; }
            piece = Single(at); int made = Work(p, piece, type); if (at.Worn) Changed(at.Who); return made;
        }
        int Work(Row p, int piece, int type)
        {
            if (type == 2) { _s.Set(Key(piece, "skill"), p.I("ID")); return piece; }
            int left = Potential(piece) - p.I("PRA_NEED_POTENTIAL"); _s.Set(Key(piece, "potential"), left); if (_random() % 100 >= Chance(left)) return 0; int n = Times(piece); _s.Set(Key(piece, "with/" + n), p.I("ID")); _s.Set(Key(piece, "times"), n + 1); return piece;
        }
    }

    /// <summary>Points for the five elements: a role has its level plus four, shared by all elements.</summary>
    public sealed class MagicTree
    {
        readonly IForgeStore _s; readonly List<Row>[] _rows = new List<Row>[5];
        public MagicTree(CombatTables t, IForgeStore s)
        {
            _s = s; for (int i = 0; i < 5; i++) _rows[i] = new List<Row>(); foreach (Row r in t.All("Magic")) { int e = r.I("FELEMENTS"); if (e >= 0 && e < 5 && r.I("NEED_POINT") > 0 && r.S("DESCRIPTION").Length > 0 && r.I("ID") < 6000) _rows[e].Add(r); }
            foreach (List<Row> l in _rows) { l.Sort((a, b) => a.I("ID").CompareTo(b.I("ID"))); if (l.Count > 6) l.RemoveRange(6, l.Count - 6); }
        }
        public IReadOnlyList<Row> Of(int element) => _rows[element];
        public int Total(int level) => level + 4;
        public int Spent(int player, int spell) => _s.Get("points/" + player + "/" + spell, 0);
        public int Invested(int player, int element) { int n = 0; foreach (Row r in _rows[element]) n += Spent(player, r.I("ID")); return n; }
        public int Left(int player, int level) { int n = Total(level); for (int e = 0; e < 5; e++) n -= Invested(player, e); return n; }
        public bool Knows(int player, Row spell) => Spent(player, spell.I("ID")) >= spell.I("NEED_POINT") || _s.Get("skill/" + player + "/" + spell.I("ID"), 0) > 0;
        /// <summary>Whether enough points went into the element already; the points that are left are a separate question.</summary>
        public bool Open(int player, Row spell) => Invested(player, spell.I("FELEMENTS")) >= spell.I("NEED_TOTAL_USED_POINT");
        public bool Learn(int player, int level, Row spell)
        {
            int id = spell.I("ID"), need = spell.I("NEED_POINT"); if (Knows(player, spell) || !Open(player, spell) || Left(player, level) < need) return false; _s.Set("points/" + player + "/" + id, need); _s.Set("skill/" + player + "/" + id, 1); return true;
        }
    }
}
