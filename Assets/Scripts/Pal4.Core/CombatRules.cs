// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Combat formulas follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
// All numbers, names and texts come from the player's own database at run time.
using System;
using System.Collections.Generic;

namespace Pal4.Core
{
    /// <summary>Order of the eight whole-number stats in every stat table.</summary>
    public enum Stat { MaxHp, RageGain, MaxMp, Physical, Toughness, Speed, Luck, Will }

    /// <summary>A stat block: a level row, a monster row, or the sum of a level row and equipment.</summary>
    public sealed class CombatStats
    {
        static readonly string[] Core = { "CA_MAX_HP", "CA_ADDITIONAL_RAGE", "CA_MAX_MP", "CA_PHYSICAL", "CA_TOUGHNESS", "CA_SPEED", "CA_LUCKY", "CA_WILL" };
        static readonly string[] Rates = { "CA_ADDITIONAL_CRITICAL", "CA_FEND_OFF", "CA_ADDITIONAL_HITTING", "CA_COUNTERPUNCH_RATE" };
        static readonly string[] Channels = { "PHYSICAL", "WATER", "FIRE", "THUNDER", "AIR", "EARTH" };
        public readonly float[] Main = new float[8], Rate = new float[4], Extra = new float[6], React = new float[6], Resist = new float[6], Element = new float[5];
        public float Critical => Rate[0]; public float FendOff => Rate[1]; public float Hitting => Rate[2]; public float Counter => Rate[3];
        public float this[Stat s] { get => Main[(int)s]; set => Main[(int)s] = value; }

        public static CombatStats Read(GameDatabase.Table t, object[] row)
        {
            var s = new CombatStats();
            for (int i = 0; i < 8; i++) s.Main[i] = CombatTables.Num(t, row, Core[i]);
            foreach (string f in Core) if (t.Col(f) < 0) throw new System.IO.InvalidDataException(t.Name + " has no column " + f);
            for (int i = 0; i < 4; i++) { if (i < 3 && t.Col(Rates[i]) < 0) throw new System.IO.InvalidDataException(t.Name + " has no column " + Rates[i]); s.Rate[i] = CombatTables.Num(t, row, Rates[i]); }
            for (int i = 0; i < 6; i++)
            {
                s.Extra[i] = CombatTables.Num(t, row, "CA_ATTACK_" + Channels[i] + "_ADDITIONAL");
                s.React[i] = CombatTables.Num(t, row, "CA_ATTACK_" + Channels[i] + "_REACT");
                s.Resist[i] = CombatTables.Num(t, row, "CA_ATTACK_" + Channels[i] + "_EXTRACT");
                if (i > 0) s.Element[i - 1] = CombatTables.Num(t, row, "EFE_" + Channels[i]);
            }
            return s;
        }
        public CombatStats Copy() { var s = new CombatStats(); s.Add(this); return s; }
        public void Add(CombatStats o)
        {
            void Sum(float[] a, float[] b) { for (int i = 0; i < a.Length; i++) a[i] += b[i]; }
            Sum(Main, o.Main); Sum(Rate, o.Rate); Sum(Extra, o.Extra); Sum(React, o.React); Sum(Resist, o.Resist); Sum(Element, o.Element);
        }
    }

    /// <summary>Rows of the combat tables by id.</summary>
    public sealed class CombatTables
    {
        public sealed class Row
        {
            public readonly GameDatabase.Table Table; public readonly object[] Cells;
            public Row(GameDatabase.Table t, object[] c) { Table = t; Cells = c; }
            public bool Has(string f) => Table.Col(f) >= 0;
            public float F(string f) => Num(Table, Cells, f); public int I(string f) => (int)Num(Table, Cells, f); public string S(string f) => Table.Get(Cells, f) as string ?? "";
        }
        readonly GameDatabase _db; readonly Dictionary<string, Dictionary<int, Row>> _index = new Dictionary<string, Dictionary<int, Row>>(); readonly float[] _formula;
        public CombatTables(GameDatabase db)
        {
            _db = db; Dictionary<int, Row> f = Index("CombatFormulaConfig"); int last = 0; foreach (int k in f.Keys) last = Math.Max(last, k); _formula = new float[last];
            foreach (KeyValuePair<int, Row> r in f) if (r.Key > 0) _formula[r.Key - 1] = Convert.ToSingle(r.Value.Cells[1]);
            if (_formula.Length < 32) throw new System.IO.InvalidDataException("combat formula table is incomplete");
        }
        internal static float Num(GameDatabase.Table t, object[] row, string field) { object v = t.Get(row, field); return v is int i ? i : v is float f ? f : 0; }
        /// <summary>Formula constant; index is the table id minus one.</summary>
        public float Formula(int index) => _formula[index];
        public Dictionary<int, Row> Index(string table)
        {
            if (_index.TryGetValue(table, out Dictionary<int, Row> d)) return d; if (!_db.Tables.TryGetValue(table, out GameDatabase.Table t)) throw new System.IO.InvalidDataException("table missing: " + table);
            d = new Dictionary<int, Row>(); foreach (object[] r in t.Rows) if (r[0] is int id) d[id] = new Row(t, r); return _index[table] = d;
        }
        public Row Find(string table, int id) => Index(table).TryGetValue(id, out Row r) ? r : null;
        public IEnumerable<Row> All(string table) { GameDatabase.Table t = _db.Tables[table]; foreach (object[] r in t.Rows) yield return new Row(t, r); }
    }

    /// <summary>Damage to the target and the share thrown back at the attacker (both positive).</summary>
    public struct CombatDamage { public float Main, Reflected; }

    /// <summary>The numbers of one combatant that the formulas read.</summary>
    public interface ICombatant { CombatStats Stats { get; } int Level { get; } bool Defending { get; } float DealtFactor(int kind); float AgainstRace(int race); int Race { get; } }

    public sealed class CombatFormulas
    {
        public const float FullGauge = 64; readonly CombatTables _t; readonly Func<int> _random;
        /// <param name="random">Returns a non-negative number; the rules use it modulo 1000.</param>
        public CombatFormulas(CombatTables t, Func<int> random) { _t = t; _random = random; }
        public float Roll() => _random() % 1000 * 0.001f;
        public float Range(float a, float b) => Math.Min(a, b) + Math.Abs(b - a) * Roll();
        public int Pick(int count) => _random() % count;
        static float Unit(float v) => Math.Max(0, Math.Min(1, v));

        /// <summary>Gauge points gained per millisecond; an actor may act at 64.</summary>
        public float GaugeRate(ICombatant a) { float ms = _t.Formula(10) - _t.Formula(11) * a.Stats[Stat.Speed]; return FullGauge / (ms <= 0 ? 0.01f : ms); }
        public float CriticalRate(ICombatant a, ICombatant d) => Unit(_t.Formula(22) + _t.Formula(4) * (a.Stats[Stat.Luck] - d.Stats[Stat.Luck]) + a.Stats.Critical);
        public float FendOffRate(ICombatant d) => d.Stats.FendOff + 0.01f;
        public float HitRate(ICombatant a, ICombatant d) => Unit(_t.Formula(19) + _t.Formula(20) * (a.Level - d.Level) + _t.Formula(21) * (a.Stats[Stat.Speed] - d.Stats[Stat.Speed]) + a.Stats.Hitting);
        public float FleeRate(float ownLuck, float enemyAverageLuck) => enemyAverageLuck <= 0 ? 1 : Math.Min(1, _t.Formula(9) * ownLuck / enemyAverageLuck);

        /// <summary>Element that weakens this one: water, fire, thunder, air, earth in a ring.</summary>
        static int Next(int e) => (e + 1) % 5;
        float ElementScale(ICombatant a, ICombatant d, int e) => (d.Stats.Element[Next(e)] + a.Stats.Element[e]) * 0.01f + 1;

        public CombatDamage Normal(ICombatant a, ICombatant d, bool critical, bool ignoreGuard)
        {
            float v = Math.Max(0, _t.Formula(0) * a.Stats[Stat.Physical] - d.Stats[Stat.Toughness]) * (critical ? _t.Formula(3) : Range(_t.Formula(1), _t.Formula(2))) * a.DealtFactor(1) * a.AgainstRace(d.Race);
            var r = new CombatDamage { Reflected = v * d.Stats.React[0], Main = v * (1 - d.Stats.Resist[0]) };
            if (d.Defending && !ignoreGuard) r.Main *= 0.5f; r.Main += a.Stats.Extra[0];
            for (int e = 0; e < 5; e++) if (a.Stats.Extra[e + 1] != 0) r.Main += a.DealtFactor(0) * ElementScale(a, d, e) * _t.Formula(5) * a.Stats.Extra[e + 1] * 0.01f * a.Stats[Stat.Will] * Range(_t.Formula(6), _t.Formula(7));
            return r;
        }
        public CombatDamage Elemental(ICombatant a, ICombatant d, int element, float multiplier)
        {
            if (element < 0 || element > 4) throw new ArgumentOutOfRangeException(nameof(element));
            float v = Math.Max(0, a.Stats[Stat.Will] * multiplier * _t.Formula(5) * ElementScale(a, d, element) * Range(_t.Formula(6), _t.Formula(7))) * a.DealtFactor(0);
            var r = new CombatDamage { Main = v * (1 - d.Stats.Resist[element + 1]), Reflected = v * d.Stats.React[element + 1] }; if (d.Defending) r.Main *= 0.5f; return r;
        }
        public CombatDamage Physical(ICombatant a, ICombatant d, float multiplier)
        {
            float v = Math.Max(0, _t.Formula(0) * a.Stats[Stat.Physical] - d.Stats[Stat.Toughness]) * multiplier * a.DealtFactor(1) * a.AgainstRace(d.Race);
            var r = new CombatDamage { Main = v * (1 - d.Stats.Resist[0]), Reflected = v * d.Stats.React[0] }; if (d.Defending) r.Main *= 0.5f; r.Main += d.Stats.Extra[0]; return r;
        }

        /// <summary>Starting gauges: faster actors start further along; <paramref name="first"/> starts full.</summary>
        public float[] StartGauges(IList<ICombatant> all, Func<ICombatant, bool> first)
        {
            var order = new List<int>(); float total = 0; for (int i = 0; i < all.Count; i++) { total += GaugeRate(all[i]); int at = 0; while (at < order.Count && GaugeRate(all[order[at]]) >= GaugeRate(all[i])) at++; order.Insert(at, i); }
            var g = new float[all.Count]; float start = Range(_t.Formula(24), _t.Formula(25)), now = start;
            foreach (int i in order) { now = Range(now - GaugeRate(all[i]) / total * start, now); g[i] = now * FullGauge; }
            for (int i = 0; i < all.Count; i++) if (first != null && first(all[i])) g[i] = FullGauge; return g;
        }
    }

    /// <summary>Levels, experience and learned stunts of the playable roles.</summary>
    public sealed class CombatGrowth
    {
        public const int MaxLevel = 99; static readonly string[] Limit = { "ePT_TIANHE_LV_LMT", "ePT_LINSHA_LV_LMT", "ePT_MENGLI_LV_LMT", "ePT_ZIYING_LV_LMT" };
        readonly CombatTables _t; readonly SortedDictionary<int, CombatTables.Row>[] _levels = new SortedDictionary<int, CombatTables.Row>[4];
        public CombatGrowth(CombatTables t) { _t = t; for (int i = 0; i < 4; i++) _levels[i] = new SortedDictionary<int, CombatTables.Row>(); foreach (CombatTables.Row r in t.All("UpgradeData")) { int p = r.I("ROLE_ID") - 1001; if (p >= 0 && p < 4) _levels[p][r.I("CA_LEVEL")] = r; } }
        public CombatTables.Row LevelRow(int player, int level) { CombatTables.Row best = null; foreach (KeyValuePair<int, CombatTables.Row> r in _levels[player]) { if (r.Key > level && best != null) break; best = r.Value; } return best; }
        public CombatStats Stats(int player, int level) { CombatTables.Row r = LevelRow(player, level); return CombatStats.Read(r.Table, r.Cells); }
        /// <summary>Experience at which the given level is complete.</summary>
        public int Needed(int player, int level) => LevelRow(player, level).I("CA_EXPERIENCE");
        public int LevelFor(int player, int experience, int current) { int level = current; while (level < MaxLevel && _levels[player].ContainsKey(level) && experience >= Needed(player, level)) level++; return level; }
        public IEnumerable<int> StuntsAt(int player, int level) { foreach (KeyValuePair<int, CombatTables.Row> s in _t.Index("Stunt")) { int need = s.Value.I(Limit[player]); if (need > 0 && need <= level) yield return s.Key; } }
    }
}
