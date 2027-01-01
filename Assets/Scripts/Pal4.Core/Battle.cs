// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Combat rules follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
using System;
using System.Collections.Generic;
using System.Linq;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Core
{
    public enum BattleCommand { Attack, Defend, Stunt, Magic, Item, Flee }
    public enum BattleEventKind { Turn, Attack, Cast, Item, Damage, Heal, Mana, Miss, FendOff, Immune, StatusOn, StatusOff, Defend, Flee, FleeFailed, Death, Revive, Protect, /* the next blow of the same action */ Blow, /* a skill shows the effect of its row on the target */ Effect, Joint, JointOffer, Counter, StealItem, StealMoney, StealFailed, /* the purse of the party became fuller or emptier; the value has the sign */ Purse, Summon, /* one of the monsters that waited comes in for one that is gone */ Enter, Transform, Pass, /* a skill or a thing filled or emptied it */ Rage }
    /// <summary>One visible step of a battle; the view plays them in order.</summary>
    public sealed class BattleEvent { public BattleEventKind Kind; public Fighter Actor, Target; public int Value, Id; public bool Critical; public Row Row; /* what the same moment gives or takes besides: a blow fills the rage of both, a skill has its price */ public List<(Fighter who, int rage, int mp)> Also; public void Adds(Fighter who, int rage, int mp) { if (rage != 0 || mp != 0) (Also ??= new List<(Fighter, int, int)>()).Add((who, rage, mp)); } }
    /// <summary>What a battle needs from the party's bag.</summary>
    public interface IBattleBag { int Count(int id); void Add(int id, int count); int Money { get; set; } }

    /// <summary>One combatant. Status groups A to I use the numbering of the original database.</summary>
    public sealed class Fighter : ICombatant
    {
        public sealed class Effect { public Row Skill; public Fighter Source; public int Turns; public int Limit => Skill.I("EXIST_TIME"); }
        public string Name = ""; public int Id, Slot; /* where a monster stands, 0 to 5 */ public int Place = -1; /* begins its fight in disorder */ public bool Dazed; public bool IsPlayer, Gone, AttacksAll, Ranged; /* has what it is born with or wears */ internal bool Settled; public bool Boss => !IsPlayer && Row != null && Row.I("IS_BOSS") > 0; public Row Row; public CombatStats Base; public CombatStats Stats { get; private set; }
        public int Hp, Mp, Rage, TurnCount, AddedRage, Pending, ExtraAttacks; public float Gauge;
        internal CombatTables Tables;
        public int Level { get; set; } public int Race { get; set; } public bool Defending => Status[7] == 1;
        public readonly int[] Status = new int[9]; public readonly float[] Param = new float[5], RaceParam = new float[7], ImmuneA = new float[6], ImmuneB = new float[7], ImmuneSpecial = new float[2];
        public readonly List<Effect> Effects = new List<Effect>(); public readonly SortedSet<int> Magic = new SortedSet<int>(), Stunts = new SortedSet<int>(), Forbidden = new SortedSet<int>(); public readonly List<int> Passive = new List<int>();
        public int MaxHp => Math.Max(1, (int)Stats[Stat.MaxHp]); public int MaxMp => Math.Max(0, (int)Stats[Stat.MaxMp]);
        public bool Dead => Hp <= 0; public bool Active => !Dead && !Gone; public bool Hidden => Status[2] == 4;
        public float DealtFactor(int kind) => Param[kind]; public float AgainstRace(int race) => race >= 0 && race < RaceParam.Length ? RaceParam[race] : 1;

        public static Fighter Monster(CombatTables t, int id) { var f = new Fighter { Tables = t }; f.Become(t, id); f.Rage = f.Row.I("CA_RAGE"); f.Rebuild(); f.Hp = f.MaxHp; f.Mp = f.MaxMp; return f; }
        /// <summary>Takes over the kind of another monster; health, mana, rage and place stay.</summary>
        public void Become(CombatTables t, int id)
        {
            Row r = t.Find("Monster", id) ?? throw new ArgumentException("monster missing: " + id); Id = id; Name = r.S("MA_NAME"); Row = r; Base = CombatStats.Read(r.Table, r.Cells); Level = r.I("CA_LEVEL"); Race = r.I("RACE"); AttacksAll = r.I("PHYSICAL_ATK_TARGETT") == 1; Ranged = r.I("PHYSICAL_ATK_RANGE") != 0; AddedRage = r.I("MA_ATK_ADDED_RAGE");
            Magic.Clear(); Stunts.Clear(); Passive.Clear(); for (int i = 1; i <= 5; i++) { int m = r.I("MONSTER_MAGIC_" + i); if (m == 0) continue; if (t.Find("Magic", m) != null) Magic.Add(m); else if (t.Find("Stunt", m) != null) Stunts.Add(m); }
            /* as in the original: what a monster knows and what lasts for ever is on it from the start, such as the shape a boss changes into */ for (int i = 1; i <= 5; i++) { int m = r.I("MONSTER_MAGIC_" + i); Row known = m == 0 ? null : t.Find("Stunt", m) ?? t.Find("Magic", m), s = known == null ? null : t.Find("Skill", known.I("ATTACHED_SKILL")); if (s != null && s.I("EXIST_TIME") == -1 && !Passive.Contains(s.I("ID"))) Passive.Add(s.I("ID")); }
            int passive = r.I("MONSTER_MAGIC_6"); if (passive != 0 && t.Find("Skill", passive) != null && !Passive.Contains(passive)) Passive.Add(passive);
        }
        /// <summary>Recomputes stats from the base block and the lasting effects.</summary>
        public void Rebuild()
        {
            Stats = Base.Copy(); Array.Clear(Status, 0, 5); Status[5] = Status[8] = 0; for (int i = 0; i < 4; i++) Param[i] = 1; Param[4] = Base.Counter; for (int i = 0; i < 7; i++) RaceParam[i] = 1; Array.Clear(ImmuneA, 0, 6); Array.Clear(ImmuneB, 0, 7); Array.Clear(ImmuneSpecial, 0, 2);
            if (!IsPlayer && Row != null)
            {
                string[] a = { "WATER", "FIRE", "THUNDER", "AIR", "EARTH" }, b = { "BONDAGE", "SEAL", "FORBIDEN", "SLEEP", "MAD", "DISORDER" };
                for (int i = 0; i < 5; i++) ImmuneA[i + 1] = Row.F("EASA_" + a[i] + "_IMMUNITY"); for (int i = 0; i < 6; i++) ImmuneB[i + 1] = Row.F("EASB_" + b[i] + "_IMMUNITY"); ImmuneSpecial[0] = Row.F("ESI_SIPHON"); ImmuneSpecial[1] = Row.F("ESI_MORTAL");
            }
            foreach (Effect e in Effects)
            {
                int tr = e.Skill.I("TRIGER"), fn = e.Skill.I("FUNCTION"), id = e.Skill.I("ID");
                if (tr == 1 || tr == 2 && e.Limit > 0 && fn == 9100) BattleSkills.Install(this, e.Skill, Tables);
                if (id >= 17006 && id <= 17010) Status[0] = id - 17005;
            }
            if (Status[0] == 1) Param[2] = 0; else if (Status[0] == 5) Param[3] = 0;
            if (Status[1] == StatusRules.Mad) Stats[Stat.Physical] *= 2;
            Hp = Math.Min(Hp, MaxHp); Mp = Math.Min(Mp, MaxMp);
        }
        /// <summary>Base value of a numbered property before lasting modifiers.</summary>
        public float BaseProperty(int id)
        {
            if (id == 48 || id == 49) return 1; if (id >= 50 && id <= 56) return 1;
            float[] a = Cell(Base, id, out int i); return a == null ? Property(id) : a[i];
        }
        /// <summary>Value of a numbered property, as the effect table names them.</summary>
        public float Property(int id)
        {
            if (id >= 39 && id <= 47) return Status[id - 39]; if (id == 2) return Hp; if (id == 3) return Rage; if (id == 6) return Mp; if (id == 48) return Param[1]; if (id == 49) return Param[0]; if (id >= 50 && id <= 56) return RaceParam[id - 50];
            if (id >= 58 && id <= 62) return ImmuneA[id - 57]; if (id >= 63 && id <= 68) return ImmuneB[id - 62]; if (id >= 69 && id <= 76) return ImmuneSpecial[0]; if (id == 77) return ImmuneSpecial[1]; float[] a = Cell(Stats, id, out int i); return a == null ? 0 : a[i];
        }
        public void SetProperty(int id, float v)
        {
            if (id >= 39 && id <= 47) Status[id - 39] = (int)v; else if (id == 2) Hp = Math.Max(0, Math.Min(MaxHp, (int)v)); else if (id == 3) Rage = Math.Max(0, Math.Min(BattleSkills.MaxRage, (int)v)); else if (id == 6) Mp = Math.Max(0, Math.Min(MaxMp, (int)v)); else if (id == 48) Param[1] = v; else if (id == 49) Param[0] = v; else if (id >= 50 && id <= 56) RaceParam[id - 50] = v;
            else if (id >= 58 && id <= 62) ImmuneA[id - 57] = v; else if (id >= 63 && id <= 68) ImmuneB[id - 62] = v; else if (id >= 69 && id <= 76) ImmuneSpecial[0] = v; else if (id == 77) ImmuneSpecial[1] = v; else { float[] a = Cell(Stats, id, out int i); if (a != null) a[i] = v; }
        }
        static float[] Cell(CombatStats s, int id, out int i)
        {
            i = 0; if (s == null) return null; if (id == 1) return s.Main; if (id == 4) { i = 1; return s.Main; } if (id == 5) { i = 2; return s.Main; } if (id >= 7 && id <= 11) { i = id - 4; return s.Main; } if (id >= 12 && id <= 16) { i = id - 12; return s.Element; } if (id >= 17 && id <= 19) { i = id - 17; return s.Rate; }
            if (id == 20) return s.Resist; if (id == 21) return s.Extra; if (id == 22) return s.React; if (id >= 23 && id <= 27) { i = id - 22; return s.Extra; } if (id >= 28 && id <= 32) { i = id - 27; return s.Resist; } if (id >= 33 && id <= 37) { i = id - 32; return s.React; } return null;
        }
    }

    /// <summary>The effect functions of the skill table.</summary>
    public sealed class BattleSkills
    {
        public const int MaxRage = 100; readonly Battle _b; int _depth; public readonly HashSet<int> Unknown = new HashSet<int>(); public BattleSkills(Battle b) { _b = b; }
        static float P(Row s, int i) => s.F("SKILL_PARAM_" + i); static int N(Row s, int i) => (int)P(s, i);
        static float Amount(Fighter f, int id, float scale, int mode) => mode == 1 ? f.Property(id) * scale : mode == 3 ? f.BaseProperty(id) * scale : mode == 4 ? (id == 2 ? f.MaxHp : id == 6 ? f.MaxMp : 0) * scale : scale;
        /// <summary>Applies the part of a lasting effect that changes stats, following its ATTACHED_SKILL chain.</summary>
        internal static void Install(Fighter f, Row s, CombatTables tables = null, int depth = 0)
        {
            if (s == null || depth > 16) return;
            switch (s.I("FUNCTION"))
            {
                case 9100: case 9111: case 9118: for (int k = 4; k <= 7; k += 3) { int id = N(s, k), mode = N(s, k + 2); if (id == 0 || id == 2 || id == 3 || id == 6) continue; float v = Amount(f, id, P(s, k + 1), mode); f.SetProperty(id, mode == 2 ? v : f.Property(id) + v); } break;
                case 9105: { int kind = N(s, 2); if (kind == 1 || kind == 3) f.Param[kind == 1 ? 2 : 3] = P(s, 1); break; }
                case 9109: f.Param[4] = P(s, 1); break; case 9112: f.Param[0] = P(s, 1); break; case 9113: f.Param[1] = P(s, 1); break;
                case 9114: { int id = N(s, 1); if (id >= 50 && id <= 56) f.RaceParam[id - 50] += P(s, 2); break; }
            }
            int next = s.I("ATTACHED_SKILL"); if (next != 0 && tables != null) Install(f, tables.Find("Skill", next), tables, depth + 1);
        }
        public void Run(int skill, Fighter source, Fighter target)
        {
            if (skill == 0 || _depth > 24) return; _depth++; try
            {
                for (int guard = 0; skill != 0 && guard < 32; guard++) { Row s = _b.Tables.Find("Skill", skill); if (s == null) { Unknown.Add(skill); return; } Call(s, source, target); skill = s.I("ATTACHED_SKILL"); }
            }
            finally { _depth--; }
        }
        /// <summary>Gives a target one effect: lasting ones are stored, immediate ones run at once.</summary>
        public void Apply(Fighter target, int skill, Fighter source)
        {
            Row s = _b.Tables.Find("Skill", skill); if (s == null) { Unknown.Add(skill); return; } if (s.I("EXIST_TIME") == 0) { Run(skill, source, target); return; } if (!target.Active) return;
            if (target.Hidden && target != source) { _b.Emit(BattleEventKind.Immune, source, target); return; }
            if (s.I("FUNCTION") == 9100) for (int k = 4; k <= 7; k += 3) { int id = N(s, k), v = N(s, k + 1); float[] immune = id == 39 ? target.ImmuneA : id == 40 ? target.ImmuneB : null; if (immune != null && v > 0 && v < immune.Length && _b.Formulas.Roll() < immune[v]) { _b.Emit(BattleEventKind.Immune, source, target); return; } }
            if (skill >= 17006 && skill <= 17010 && _b.Formulas.Roll() < target.ImmuneA[skill - 17005]) { _b.Emit(BattleEventKind.Immune, source, target); return; }
            /* one of a kind: the old one goes, and that is told, or its picture would stay for ever. What somebody wears or is born with only steps back. */ int mutex = s.I("MUTEX_ID"); foreach (Fighter.Effect e in target.Effects.FindAll(e => e.Skill.I("ID") == skill || mutex != 0 && e.Skill.I("MUTEX_ID") == mutex && !target.Passive.Contains(e.Skill.I("ID")))) { target.Effects.Remove(e); _b.Emit(BattleEventKind.StatusOff, target, target, 0, e.Skill.I("ID"), e.Skill); } target.Effects.Add(new Fighter.Effect { Skill = s, Source = source }); target.Rebuild(); _b.Emit(BattleEventKind.StatusOn, source, target, 0, skill, s);
        }
        public void Remove(Fighter f, Predicate<Fighter.Effect> which) { foreach (Fighter.Effect e in f.Effects.FindAll(which)) { f.Effects.Remove(e); _b.Emit(BattleEventKind.StatusOff, f, f, 0, e.Skill.I("ID"), e.Skill); } f.Rebuild(); }
        /// <summary>Whether a skill fills the rage, by itself or by one it leads to.</summary>
        bool Fills(int skill, int depth = 0)
        {
            Row s = skill == 0 || depth > 8 ? null : _b.Tables.Find("Skill", skill); if (s == null) return false; int f = s.I("FUNCTION"); if (f == 9100 || f == 9111 || f == 9118) for (int k = 4; k <= 7; k += 3) if (N(s, k) == 3 && P(s, k + 1) > 0) return true;
            if (f == 9000 || f == 9119 || f == 9133) for (int i = 2; i <= 9; i++) if (Fills(N(s, i), depth + 1)) return true; return Fills(s.I("ATTACHED_SKILL"), depth + 1);
        }
        /// <param name="vain">The blow has done nothing: what would fill the rage stays away.</param>
        public void Trigger(Fighter owner, int trigger, Fighter target, bool vain = false) { foreach (Fighter.Effect e in owner.Effects.ToArray()) if (e.Skill.I("TRIGER") == trigger && owner.Effects.Contains(e) && !(vain && Fills(e.Skill.I("ID")))) Run(e.Skill.I("ID"), owner, target); }
        static bool Sets(Row s, int group, int value) { if (s.I("FUNCTION") != 9100) return false; for (int k = 4; k <= 7; k += 3) if (N(s, k) == group && (value == 0 || N(s, k + 1) == value)) return true; return false; }
        internal void Cure(Fighter f, int group, int value = 0) => Remove(f, e => Sets(e.Skill, group, value) || group == 39 && (value == 0 ? e.Skill.I("MUTEX_ID") == 39 : e.Skill.I("ID") == 17005 + value));
        void Outcome(Fighter t, int id, float scale, int mode, Fighter source)
        {
            if (id == 0) return; float v = Amount(t, id, scale, mode); if (id == 2) { if (v > 0) v *= t.Param[2]; if (mode == 2) v -= t.Hp; _b.ChangeHp(source, t, (int)v, false, false); } else if (id == 6) { if (v > 0) v *= t.Param[3]; _b.ChangeMp(source, t, (int)v); } else if (id == 3) { int had = t.Rage; t.SetProperty(id, mode == 2 ? v : had + v); if (t.Rage != had) _b.Emit(BattleEventKind.Rage, source, t, t.Rage - had); }
            else if (id == 43 && mode == 2 && (int)scale != 3) _b.Revive(source, t); else t.SetProperty(id, mode == 2 ? v : t.Property(id) + v);
        }
        bool Passes(Row s) => _b.Formulas.Roll() <= P(s, 1);
        int PickId(Row s, int from, int to) { var ids = new List<int>(); for (int i = from; i <= to; i++) if (N(s, i) != 0) ids.Add(N(s, i)); return ids.Count == 0 ? 0 : ids[_b.Formulas.Pick(ids.Count)]; }
        void Call(Row s, Fighter a, Fighter t)
        {
            int function = s.I("FUNCTION");
            switch (function)
            {
                case 9000: if (Passes(s)) for (int i = 2; i <= 9; i++) if (N(s, i) != 0) Apply(t, N(s, i), a); break;
                case 9001: if (Passes(s) && N(s, 2) >= 39 && N(s, 2) <= 47 && t.Status[N(s, 2) - 39] == N(s, 3)) Apply(t, N(s, 4), a); break;
                case 9100: case 9111:
                    if (!Passes(s)) break;
                    if (t.Hidden && t != a && N(s, 4) != 43 && N(s, 7) != 43) { _b.Emit(BattleEventKind.Immune, a, t); break; }
                    Outcome(t, N(s, 4), P(s, 5), N(s, 6), a); Outcome(t, N(s, 7), P(s, 8), N(s, 9), a);
                    if (P(s, 2) > 0 && Math.Abs(P(s, 3)) > 1e-6f && _b.Formulas.Roll() < P(s, 2))
                        foreach (Fighter f in _b.Side(t).ToArray()) if (f != t && f.Active && !f.Hidden) { Outcome(f, N(s, 4), P(s, 5) * P(s, 3), N(s, 6), a); Outcome(f, N(s, 7), P(s, 8) * P(s, 3), N(s, 9), a); }
                    break;
                case 9118: if (t.Hidden || !Passes(s) || t.Dead) break; Outcome(t, N(s, 4), P(s, 5), N(s, 6), a); Outcome(t, N(s, 7), P(s, 8), N(s, 9), a); break;
                case 9106: { if (t.Hidden || !Passes(s)) break; if (_b.Formulas.Roll() < t.ImmuneSpecial[0]) { _b.Emit(BattleEventKind.Immune, a, t); break; } int hp = (int)(t.MaxHp * P(s, 2)), mp = (int)(t.MaxMp * P(s, 3)); _b.ChangeHp(a, t, -hp, false, true); _b.ChangeHp(a, a, hp, false, false); _b.ChangeMp(a, t, -mp); _b.ChangeMp(a, a, mp); break; }
                case 9107: _b.StealItem(a, t, Passes(s)); break; case 9108: _b.StealMoney(a, t, Passes(s)); break;
                case 9115: { if (!_b.Calls(s, t)) break; for (int i = 2; i <= 8; i += 2) for (int n = N(s, i + 1); n > 0 && N(s, i) != 0; n--) _b.Summon(a, N(s, i)); break; }
                case 9116: case 9117: Damage(s, a, t, function == 9116); break;
                case 9119: if (Passes(s)) Apply(t, PickId(s, 2, 9), a); break;
                case 9133: if (Passes(s)) Run(PickId(s, 2, 9), a, t); break;
                case 9123: { int had = _b.Bag.Money; _b.Bag.Money = Math.Max(0, had + (a.IsPlayer ? N(s, 1) : -N(s, 1))); int change = _b.Bag.Money - had; _b.Emit(change != 0 ? BattleEventKind.Purse : BattleEventKind.StealFailed, a, t, change); break; }
                case 9124: for (int i = 1; i <= 9; i++) if (N(s, i) != 0) Cure(t, N(s, i)); break;
                case 9125: case 9126: { int mode = N(s, 1); bool go = mode == 0 ? (float)a.Hp / a.MaxHp <= P(s, 2) : mode == 1 ? a.TurnCount == N(s, 2) : true; if (!go) break; if (function == 9125) { if (!t.IsPlayer) t.Pending = PickId(s, 3, 9); } else for (int i = 3; i <= 9; i++) if (N(s, i) != 0) foreach (Fighter f in _b.Side(a).ToArray()) if (f.Active && f != a && f.Id == N(s, i)) _b.ChangeHp(a, f, -f.Hp, false, true); break; }
                case 9127: if (t.Hidden || !Passes(s)) break; if (_b.Formulas.Roll() < t.ImmuneSpecial[1]) _b.Emit(BattleEventKind.Immune, a, t); else _b.ChangeHp(a, t, -t.Hp, false, true); break;
                case 9130: if (Passes(s)) _b.Escape(a); break;
                case 9131: case 9135:
                {
                    var ids = new HashSet<int>(); var poisons = new HashSet<int>();
                    for (int i = 1; i <= 9; i++) { int id = N(s, i); if (id == 0) continue; ids.Add(id); if (id >= 17006 && id <= 17010) poisons.Add(id - 17005); }
                    Remove(function == 9131 ? t : a, e => ids.Contains(e.Skill.I("ID")) || poisons.Any(p => Sets(e.Skill, 39, p)));
                    break;
                }
                case 9134: { int g = N(s, 1); bool has = g >= 39 && g <= 47 && t.Status[g - 39] != 0 || t.Effects.Any(e => e.Skill.I("MUTEX_ID") == g); Apply(t, N(s, has ? 2 : 3), a); break; }
                case 9136: { bool same = Math.Abs(Math.Abs(t.Property(N(s, 1))) - Math.Abs(P(s, 2))) < 1e-4f; int next = N(s, same ? 3 : 4); if (next != 0) Apply(t, next, a); else if (same) _b.Emit(BattleEventKind.Immune, a, t); break; }
                case 9110: t.ExtraAttacks += Math.Max(0, N(s, 1)); break;
                case 9132: if (s.S("EF1").Length > 0) _b.Emit(BattleEventKind.Effect, a, t, 0, s.I("ID"), s); break;
                case 9105: case 9109: case 9112: case 9113: case 9114: case 9120: case 9121: break;
                default: Unknown.Add(function); break;
            }
        }
        void Damage(Row s, Fighter a, Fighter t, bool elemental)
        {
            if (!Passes(s) || !t.Active) return;
            if (t.Hidden || StatusRules.Blocks(t, elemental)) { _b.Emit(BattleEventKind.Immune, a, t); return; }
            int element = Math.Max(0, Math.Min(4, N(s, 5))); CombatDamage d = elemental ? _b.Formulas.Elemental(a, t, element, P(s, 4)) : _b.Formulas.Physical(a, t, P(s, 4));
            bool mirrored = !elemental && StatusRules.ReflectsPhysical(t);
            _b.ChangeHp(a, t, -(int)d.Main, false, true, elemental); float back = mirrored ? 0 : d.Reflected;
            if (_b.Formulas.Roll() < P(s, 2)) foreach (Fighter f in _b.Side(t).ToArray())
            {
                if (f == t || !f.Active || f.Hidden) continue;
                if (StatusRules.Blocks(f, elemental)) { _b.Emit(BattleEventKind.Immune, a, f); continue; }
                if (elemental) { CombatDamage e = _b.Formulas.Elemental(a, f, element, P(s, 3) * P(s, 4)); _b.ChangeHp(a, f, -(int)e.Main, false, true, true); back += e.Reflected; }
                else { bool m = StatusRules.ReflectsPhysical(f); _b.ChangeHp(a, f, -(int)(d.Main * P(s, 3)), false, true); if (!m) back += d.Reflected * P(s, 3); }
            }
            if ((int)back > 0 && a != t && t.Active) _b.ChangeHp(t, a, -(int)back, false, false, elemental);
        }
    }

    /// <summary>What a tester or a player has switched on for all fights: the least health of the party (0 for none), blows that fell a monster, and skills without a price.</summary>
    public static class CombatAids { public static int Floor; public static bool OneHit, Free; public static int Least(Fighter f) => f.IsPlayer ? Math.Min(Floor, f.MaxHp) : 0; }

    public sealed class Battle
    {
        public readonly CombatTables Tables; public readonly CombatFormulas Formulas; public readonly BattleSkills Skills; public readonly IBattleBag Bag; public readonly List<Fighter> Party = new List<Fighter>(), Enemies = new List<Fighter>(); public readonly Queue<BattleEvent> Events = new Queue<BattleEvent>();
        public readonly SortedDictionary<int, int> Loot = new SortedDictionary<int, int>(); public int LootMoney; /* who felled the last of them */ public Fighter LastBlow; public bool CanFlee = true, Fled; /// <summary>A scripted fight ends when this monster comes to its n-th turn: 0 lost, 1 won, 2 broken off. No turns, no such end.</summary>
        public int Vip, VipTurns, VipResult = 1; int? _ruled; public float Clock; public IReadOnlyList<Row> AiConfigs => _config;
        readonly List<Row> _config = new List<Row>(), _property = new List<Row>(); readonly HashSet<Fighter> _robbed = new HashSet<Fighter>(); int _slot;
        public Battle(CombatTables t, Func<int> random, IBattleBag bag) { Tables = t; Formulas = new CombatFormulas(t, random); Bag = bag; Skills = new BattleSkills(this); _config.AddRange(t.All("AiConfig")); _property.AddRange(t.All("AiProperty")); }
        public IEnumerable<Fighter> All => Party.Concat(Enemies); public List<Fighter> Side(Fighter f) => f.IsPlayer ? Party : Enemies; public List<Fighter> Other(Fighter f) => f.IsPlayer ? Enemies : Party;
        public bool Won => _ruled == 1 || _ruled == null && _waiting.Count == 0 && !Enemies.Any(f => f.Active); public bool Lost => _ruled == 0 || _ruled == null && !Party.Any(f => f.Active) && !Fled; public bool Over => Won || Fled || Lost;
        /* the first one since it was emptied */ BattleEvent _first; internal BattleEvent Emit(BattleEventKind k, Fighter a, Fighter t, int value = 0, int id = 0, Row row = null, bool critical = false) { var e = new BattleEvent { Kind = k, Actor = a, Target = t, Value = value, Id = id, Row = row, Critical = critical }; Events.Enqueue(e); _first ??= e; return e; }
        public void Join(Fighter f) { f.Tables = Tables; f.Slot = _slot++; if (!f.IsPlayer && f.Place < 0) f.Place = Room(-1); Side(f).Add(f); bool full = f.Hp >= f.MaxHp; Settle(f); if (full && !f.IsPlayer) f.Hp = f.MaxHp; }
        /// <summary>As many monsters stand on the ground at once. All others of a fight wait and come in one by one, in their order, for those who have fallen or fled.</summary>
        public const int MaxEnemies = 6; readonly List<Fighter> _waiting = new List<Fighter>(); public IReadOnlyList<Fighter> Waiting => _waiting; /* the living, also those who still wait */ public int Foes => Enemies.Count(f => f.Active) + _waiting.Count;
        int Room(int wish) { bool Free(int i, bool fallen) => !Enemies.Any(e => e.Place == i && (e.Active || !fallen && !e.Gone)); for (int n = 0; n < 2; n++) { if (wish >= 0 && wish < MaxEnemies && Free(wish, n > 0)) return wish; for (int i = 0; i < MaxEnemies; i++) if (Free(i, n > 0)) return i; } return -1; }
        /// <summary>A monster takes the place it wishes, or a free one, or waits for one. Whoever lay there is gone for good. True if it stands on the ground now.</summary>
        public bool Enter(Fighter f, int wish = -1) { int p = Room(wish); if (p < 0) { f.Tables = Tables; _waiting.Add(f); return false; } foreach (Fighter e in Enemies) if (e.Place == p) e.Gone = true; f.Place = p; Join(f); return true; }
        void Fill() { while (_waiting.Count > 0 && !Over && Room(-1) >= 0) { Fighter f = _waiting[0]; _waiting.RemoveAt(0); Enter(f); f.Gauge = 0; Emit(BattleEventKind.Enter, f, f); Daze(); } }
        /// <summary>Whoever breathed the scent in the field starts in disorder: three turns, as after the powder of the same kind.</summary>
        const int Disorder = 7317; public void Daze() { foreach (Fighter f in Enemies.ToArray()) if (f.Dazed) { f.Dazed = false; if (f.Active && Party.Count > 0) Skills.Apply(f, Disorder, Party[0]); } }
        /// Someone from the reserve takes the place of a member. Both the newcomer and the one who gave the order wait a full gauge.
        public void Replace(Fighter old, Fighter fresh, Fighter giver)
        {
            int i = Party.IndexOf(old); if (i < 0 || fresh == null || fresh.Dead || Party.Contains(fresh)) throw new ArgumentException("replacement"); old.Status[7] = 0; fresh.Tables = Tables; Party[i] = fresh; fresh.Slot = old.Slot; /* whoever comes back has kept everything */ if (fresh.Settled) fresh.Rebuild(); else Settle(fresh); fresh.Gauge = 0; if (giver != null) giver.Gauge = 0;
        }
        /// <param name="first">0 nobody, 1 the party, 2 the monsters act first.</param>
        public void Start(int first) { var all = All.Where(f => f.Active).ToList<ICombatant>(); float[] g = Formulas.StartGauges(all, f => first != 0 && ((Fighter)f).IsPlayer == (first == 1)); for (int i = 0; i < g.Length; i++) ((Fighter)all[i]).Gauge = g[i]; }

        /// <summary>Lets time pass. Returns the fighter whose turn it is, or null.</summary>
        public Fighter Advance(float milliseconds)
        {
            Fill(); if (Over) return null; Clock += milliseconds; Fighter next = null; foreach (Fighter f in All) { if (!f.Active) continue; f.Gauge = Math.Min(CombatFormulas.FullGauge, f.Gauge + Formulas.GaugeRate(f) * milliseconds); if (f.Gauge >= CombatFormulas.FullGauge && (next == null || Formulas.GaugeRate(f) > Formulas.GaugeRate(next))) next = f; } return next;
        }
        /// <summary>Starts a turn: ends guarding, runs turn effects, ages lasting effects. False if the fighter cannot act.</summary>
        public bool BeginTurn(Fighter f)
        {
            _took = false; _empty = null; _pendingCounter = default; _jointChain = 0; f.TurnCount++; f.Status[7] = 0; f.Status[6] = 0; Emit(BattleEventKind.Turn, f, f); Skills.Trigger(f, 6, f);
            if (f.Active && f.Status[0] == 2 && !f.Effects.Any(e => e.Skill.I("ID") == 17007)) ChangeHp(f, f, -Math.Max(1, (int)(f.MaxHp * 0.15f)), false, false);
            if (f.Active && f.Status[0] == 4 && !f.Effects.Any(e => e.Skill.I("ID") == 17009)) ChangeMp(f, f, -Math.Max(1, (int)(f.MaxMp * 0.15f)));
            foreach (Fighter.Effect e in f.Effects) if (e.Limit > 0) e.Turns++; if (f.Effects.Any(e => e.Limit > 0 && e.Turns >= e.Limit)) Skills.Remove(f, e => e.Limit > 0 && e.Turns >= e.Limit);
            if (!f.Active || Over || !StatusRules.CanAct(f)) { Emit(BattleEventKind.Pass, f, f); EndTurn(f); return false; }
            if (VipTurns > 0 && !f.IsPlayer && f.Id == Vip && f.TurnCount >= VipTurns) { _ruled = VipResult; if (VipResult == 2) Fled = true; EndTurn(f); return false; } return true;
        }
        public void EndTurn(Fighter f, float nextGauge = 0) { Close(f, nextGauge); Fill(); }
        void Close(Fighter f, float nextGauge)
        {
            if (_empty != null && !_took) Emit(BattleEventKind.StealFailed, f, _empty); _took = false; _empty = null; f.Gauge = f.Active ? nextGauge : 0; int id = f.Pending; f.Pending = 0; if (id == 0 || !f.Active || Tables.Find("Monster", id) == null) return;
            f.Become(Tables, id); f.Effects.Clear(); Settle(f); Emit(BattleEventKind.Transform, f, f, 0, id);
        }
        void Settle(Fighter f) { f.Settled = true; foreach (int p in f.Passive) { Row s = Tables.Find("Skill", p); if (s != null) f.Effects.Add(new Fighter.Effect { Skill = s, Source = f }); } f.Rebuild(); }

        public bool CanUse(Fighter f, BattleCommand c) => StatusRules.Allows(f, c) && (c != BattleCommand.Flee || CanFlee);
        public bool CanUseSkill(Fighter f, Row r, bool magic)
        {
            if (!CanUse(f, magic ? BattleCommand.Magic : BattleCommand.Stunt) || f.Forbidden.Contains(r.I("ID"))) return false; bool free = CombatAids.Free && f.IsPlayer; if (magic) return free || r.I("CONSUMED_MP") <= f.Mp; if (!free && r.I("CONSUMED_RAGE") > f.Rage) return false; if (!f.IsPlayer) return true;
            if (r.I("AI_CMD_TYPE") == 3 || r.I("CONSUMED_MONEY") > Bag.Money) return false; int need = r.I("NEED_PROP_ID"), depend = r.I("SKILL_DEPENDED"); if (need != 0 && Bag.Count(need) == 0 || depend != 0 && !f.Effects.Any(e => e.Skill.I("ID") == depend)) return false;
            for (int i = 1; i <= 5; i++) { int id = r.I("SCP_ID_" + i); if (id != 0 && Bag.Count(id) < r.I("SCP_ID_" + i + "_NUMBER")) return false; } return true;
        }
        /// <summary>Targets a category reaches: 0 self, 1 one ally, 2 one enemy, 3 all allies, 4 all enemies.</summary>
        List<Fighter> Reach(Fighter f, int category, Fighter chosen, bool dead) { if (category == 0) return new List<Fighter> { f }; if (category >= 3) return (category == 3 ? Side(f) : Other(f)).Where(x => !x.Gone && (dead || x.Active)).ToList(); return chosen == null ? new List<Fighter>() : new List<Fighter> { chosen }; }
        static bool Revives(CombatTables t, int skill) { for (int i = 0; i < 16 && skill != 0; i++) { Row s = t.Find("Skill", skill); if (s == null) return false; if (s.I("FUNCTION") == 9100 && s.I("SKILL_PARAM_4") == 43) return true; skill = s.I("ATTACHED_SKILL"); } return false; }
        public bool ForDead(Row r, string skill) => Revives(Tables, r.I(skill));

        (Fighter defender, Fighter attacker) _pendingCounter;
        public void Attack(Fighter a, Fighter t)
        {
            if (!t.Active) t = Other(a).FirstOrDefault(x => x.Active); if (t == null) { EndTurn(a); return; } Fighter raw = t; t = Protect(a, t); bool protectedByAlly = t != raw;
            Emit(BattleEventKind.Attack, a, t, 0); Strikes(a, t, false); Again(a, t, false);
            if (a.Active)
            {
                Skills.Trigger(a, 14, a);
                if (a.Active && a.Status[0] == 3 && !a.Effects.Any(e => e.Skill.I("ID") == 17008)) ChangeHp(a, a, -Math.Max(1, (int)(a.MaxHp * 0.15f)), false, false);
            }
            bool mayCounter = !protectedByAlly && !a.AttacksAll && !a.Ranged && t.Active && a.Active && t.IsPlayer != a.IsPlayer && StatusRules.CanAct(t);
            _pendingCounter = mayCounter ? (t, a) : default;
            bool jointed = Joint(a, t);
            if (!jointed) TryCounter();
            EndTurn(a);
        }
        /// <summary>The blows a weapon or a stunt has given on top. They are kept until they are used: by the next attack, by joining in or by striking back, never lost with the turn.</summary>
        void Again(Fighter a, Fighter t, bool sure) { for (int n = 0; a.ExtraAttacks > 0 && n < 8 && a.Active && t.Active && !Over; n++) { a.ExtraAttacks--; Emit(BattleEventKind.Attack, a, t, 1); Strikes(a, t, sure); } }
        void TryCounter()
        {
            var (t, a) = _pendingCounter; _pendingCounter = default;
            if (t == null || a == null || Over || !t.Active || !a.Active || !StatusRules.CanAct(t)) return;
            if (Formulas.Roll() < t.Param[4]) { Emit(BattleEventKind.Counter, t, a); Strikes(t, a, false); Again(t, a, false); }
        }
        /// <summary>Called by the view when a joint attack prompt expires without being accepted, allowing any pending counterattack to roll.</summary>
        public void DeclineJoint() => TryCounter();
        /// <summary>How often an action strikes: the marks "atk" in the action of the body, for skills together with those of the effects. The row is null for the normal attack. Set by the game.</summary>
        public Func<Fighter, Row, bool, int> Blows = (f, r, magic) => 1; public const int MaxBlows = 24;
        int BlowsOf(Fighter f, Row r, bool magic) => Math.Max(1, Math.Min(MaxBlows, Blows(f, r, magic)));
        /// <summary>Every mark of the action is a whole blow with its own luck.</summary>
        void Strikes(Fighter a, Fighter t, bool sure)
        {
            int n = BlowsOf(a, null, false); bool all = a.AttacksAll && t.IsPlayer != a.IsPlayer; for (int i = 0; i < n && a.Active && !Over; i++) { Fighter[] on = (all ? Side(t).Where(x => x.Active).ToArray() : t.Active ? new[] { t } : new Fighter[0]); if (on.Length == 0) return; if (i > 0) Emit(BattleEventKind.Blow, a, t, i); foreach (Fighter x in on) if (x.Active) Strike(a, x, all ? Tables.Formula(26) : 1, sure); }
        }
        void Strike(Fighter a, Fighter t, float rage, bool sure)
        {
            if (!StatusRules.CanBeHit(t) || StatusRules.Blocks(t, false)) { Emit(BattleEventKind.Immune, a, t); return; } bool critical = Formulas.Roll() < Formulas.CriticalRate(a, t), asleep = t.Status[1] == 4;
            if (!critical) { if (!asleep && Formulas.Roll() < Formulas.FendOffRate(t)) { Emit(BattleEventKind.FendOff, a, t); ChangeHp(a, t, -1, false, true, false, false); return; } if (!sure && !asleep && Formulas.Roll() >= Formulas.HitRate(a, t)) { Emit(BattleEventKind.Miss, a, t); return; } }
            CombatDamage d = Formulas.Normal(a, t, critical, sure); bool mirrored = StatusRules.ReflectsPhysical(t);
            _first = null; ChangeHp(a, t, -(int)d.Main, critical, true); BattleEvent blow = _first; if (!mirrored && t.Active && !a.Ranged && (int)d.Reflected > 0) ChangeHp(t, a, -(int)d.Reflected, false, false);
            /* wished by the user, the original gives it all the same: no rage for the party from a blow a monster is immune to, also none from what a weapon gives for a hit */ bool vain = a.IsPlayer && !t.IsPlayer && blow != null && blow.Kind == BattleEventKind.Immune;
            if (a.IsPlayer != t.IsPlayer) { /* told together with the blow, as in the original */ if (!vain) AddRage(a, (int)(a.Stats[Stat.RageGain] * rage), blow); AddRage(t, (int)(a.AddedRage * rage), blow); } if (!mirrored && asleep && t.Active) Skills.Cure(t, 40, 4); Skills.Trigger(a, 4, t); Skills.Trigger(a, 13, a, vain); if (!mirrored && t.Active) { Skills.Trigger(t, 3, t); Skills.Trigger(t, 12, a); }
        }
        void AddRage(Fighter f, int n, BattleEvent with) { if (!f.Active) return; int had = f.Rage; f.Rage = Math.Max(0, Math.Min(BattleSkills.MaxRage, had + n)); if (with != null) with.Adds(f, f.Rage - had, 0); else if (f.Rage != had) Emit(BattleEventKind.Rage, f, f, f.Rage - had); }
        /// <summary>A companion may take the blow for a badly hurt party member.</summary>
        Fighter Protect(Fighter a, Fighter t)
        {
            if (!t.IsPlayer || a.IsPlayer) return t; float hp = (float)t.Hp / t.MaxHp; int state = hp <= 0.25f ? 2 : hp <= 0.5f ? 1 : 0; if (state == 0) return t; var l = new List<Fighter>();
            foreach (Fighter f in Party) if (f != t && f.Active && f.Status[1] != 1 && f.Status[1] < 4 && Formulas.Roll() < Tables.Formula(14) + Tables.Formula(13) * (Favor(t, f) / Tables.Formula(12)) + (state == 1 ? 0.05f : 0.1f)) l.Add(f); if (l.Count == 0) return t; Fighter p = l[Formulas.Pick(l.Count)]; Emit(BattleEventKind.Protect, p, t); return p;
        }
        /// <summary>Affection between two party members, set by the game.</summary>
        public Func<Fighter, Fighter, float> Favor = (a, b) => 0;
        int _jointChain;
        bool Joint(Fighter a, Fighter t)
        {
            if (_jointChain >= 6 || !a.IsPlayer || t.IsPlayer || !t.Active || Formulas.Roll() > Tables.Formula(15)) return false; var l = Party.Where(f => f != a && f.Active && (f.Status[1] == 0 || f.Status[1] == 2 || f.Status[1] == 3) && f.Gauge / CombatFormulas.FullGauge > Tables.Formula(16)).ToList(); if (l.Count == 0) return false; Fighter j = l[Formulas.Pick(l.Count)]; _jointChain++; if (AsksForJoint) Emit(BattleEventKind.JointOffer, j, t); else JointStrike(j, t); return true;
        }
        /// <summary>The joint attack is only offered; whoever plays the events answers with <see cref="JointStrike"/> or lets it pass.</summary>
        public bool AsksForJoint;
        public void JointStrike(Fighter j, Fighter t) { _pendingCounter = default; if (Over || !j.Active || !t.Active) return; Emit(BattleEventKind.Joint, j, t); Strikes(j, t, true); Again(j, t, true); Joint(j, t); }
        public void Cast(Fighter a, Row r, bool magic, Fighter chosen)
        {
            if (!CanUseSkill(a, r, magic)) { EndTurn(a); return; } bool dead = ForDead(r, "ATTACHED_SKILL"); List<Fighter> targets = Reach(a, r.I("TARGET"), chosen, dead);
            bool free = CombatAids.Free && a.IsPlayer; int mp = a.Mp, rage = a.Rage; if (magic) { if (!free) a.Mp -= r.I("CONSUMED_MP"); } else { if (!free) a.Rage -= r.I("CONSUMED_RAGE"); if (a.IsPlayer) { Bag.Money -= r.I("CONSUMED_MONEY"); for (int i = 1; i <= 5; i++) { int id = r.I("SCP_ID_" + i); if (id != 0) Bag.Add(id, -r.I("SCP_ID_" + i + "_NUMBER")); } } }
            Emit(BattleEventKind.Cast, a, targets.FirstOrDefault(), magic ? 1 : 0, r.I("ID"), r).Adds(a, a.Rage - rage, a.Mp - mp); int n = BlowsOf(a, r, magic), elem = magic ? r.I("FELEMENTS") : -1;
            for (int i = 0; i < n && a.Active; i++)
            {
                if (i > 0) { if (Over || !dead && !targets.Any(x => x.Active)) break; Emit(BattleEventKind.Blow, a, targets.FirstOrDefault(), i); }
                foreach (Fighter t in targets)
                {
                    if (!a.Active) break; if (!t.Active && !dead) continue;
                    if (!dead && t.Hidden && t != a) { Emit(BattleEventKind.Immune, a, t); continue; }
                    if (magic && t.IsPlayer != a.IsPlayer && StatusRules.Blocks(t, true)) { Emit(BattleEventKind.Immune, a, t); continue; }
                    if (t.IsPlayer != a.IsPlayer && Formulas.Roll() >= Formulas.HitRate(a, t) + r.F("HIT_EXTRA")) { Emit(BattleEventKind.Miss, a, t); continue; }
                    Wake(a, t); Skills.Run(r.I("ATTACHED_SKILL"), a, t);
                    if (t.Active && magic && elem >= 0 && elem < 5) Skills.Trigger(t, 7 + elem, t); if (t.Active && (r.I("TARGET") == 2 || r.I("TARGET") == 4)) Skills.Trigger(t, 12, a);
                }
            }
            EndTurn(a);
        }
        /// <summary>Whatever comes from the other side and hits wakes a sleeper, before it does its work: a second sleep takes hold again.</summary>
        void Wake(Fighter a, Fighter t) { if (t.Active && t.IsPlayer != a.IsPlayer && t.Status[1] == 4) Skills.Cure(t, 40, 4); }
        public void UseItem(Fighter a, int id, Fighter chosen)
        {
            Row r = Tables.Find("Property", id); if (r == null || Bag.Count(id) <= 0 || !CanUse(a, BattleCommand.Item)) { EndTurn(a); return; } Bag.Add(id, -1); bool dead = ForDead(r, "PA_ATTACHED_SKILL"); List<Fighter> targets = Reach(a, r.I("TARGET"), chosen, dead); Emit(BattleEventKind.Item, a, targets.FirstOrDefault(), 0, id, r);
            foreach (Fighter t in targets) { if (!dead && !t.Active) continue; if (!dead && t.Hidden && t != a) { Emit(BattleEventKind.Immune, a, t); continue; } Wake(a, t); Skills.Run(r.I("PA_ATTACHED_SKILL"), a, t); }
            EndTurn(a);
        }
        public void Defend(Fighter a) { a.Status[7] = 1; Emit(BattleEventKind.Defend, a, a); Skills.Trigger(a, 14, a); EndTurn(a, CombatFormulas.FullGauge * 0.5f); }
        public void Flee(Fighter a)
        {
            var o = Other(a).Where(f => f.Active).ToList(); float luck = o.Count == 0 ? 0 : o.Sum(f => f.Stats[Stat.Luck]) / o.Count; bool ok = CanFlee && !(a.IsPlayer && o.Any(f => f.Boss)) && Formulas.Roll() < Formulas.FleeRate(a.Stats[Stat.Luck], luck); if (!ok) { a.Status[7] = 2; Emit(BattleEventKind.FleeFailed, a, a); } else if (a.IsPlayer) Escape(a); else { a.Gone = true; Emit(BattleEventKind.Flee, a, a); } EndTurn(a);
        }
        public void Escape(Fighter a) { /* nobody runs from a boss */ if (!CanFlee || a.IsPlayer && Enemies.Any(f => f.Boss)) { Emit(BattleEventKind.FleeFailed, a, a); return; } if (a.IsPlayer) Fled = true; else a.Gone = true; Emit(BattleEventKind.Flee, a, a); }

        internal void ChangeHp(Fighter a, Fighter t, int delta, bool critical, bool attack, bool elemental = false, bool wounded = true)
        {
            if (!t.Active) return;
            if (attack && !elemental && delta < 0 && StatusRules.ReflectsPhysical(t))
            {
                if (a != null && a != t && a.Active) ChangeHp(t, a, delta, critical, false, false, false);
                else Emit(BattleEventKind.Immune, a, t);
                return;
            }
            if (attack && delta < 0) delta = StatusRules.Convert(t, delta, elemental); if (delta == 0) { if (attack) Emit(BattleEventKind.Immune, a, t); return; }
            /* what has got through to a monster fells it; a miss, a block and a shield stay what they are */ if (CombatAids.OneHit && delta < 0 && attack && wounded && a != null && a.IsPlayer && !t.IsPlayer) delta = Math.Min(delta, -t.Hp);
            int before = t.Hp; t.Hp = Math.Max(delta < 0 ? CombatAids.Least(t) : 0, Math.Min(t.MaxHp, t.Hp + delta)); /* a gain is told as it has really been, a loss as it was dealt; Id=1 marks non-wounding damage (fend-off -1, poison, reflect) */ if (delta < 0) Emit(BattleEventKind.Damage, a, t, -delta, attack && wounded ? 0 : 1, null, critical); else if (t.Hp > before) Emit(BattleEventKind.Heal, a, t, t.Hp - before);
            if (before > 0 && t.Hp == 0)
            {
                if (t.Status[5] != 1 && a != null && a.IsPlayer && !t.IsPlayer) LastBlow = a;
                if (t.Status[5] == 1)
                {
                    Skills.Cure(t, 44); t.Status[5] = 0; t.Hp = t.MaxHp; Emit(BattleEventKind.Revive, t, t, t.Hp); return;
                }
                /* the dead keep nothing but what they wear or are born with: whoever is raised is not poisoned any more */ t.Effects.Clear(); Settle(t); t.Rage = t.IsPlayer ? t.Rage : 0; t.Gauge = 0; Emit(BattleEventKind.Death, a, t);
            }
        }
        // ---- for testers: what happens is told like everything else
        /// <summary>Leaves an enemy this much health; 0 fells it, also one that would get up again.</summary>
        /* set when something was done to the fight from outside, taken back by the view once it has shown it */ public bool Meddled; public void Hurt(Fighter t, int left) { if (t.IsPlayer) return; Meddled = true; Fighter a = Party.FirstOrDefault(f => f.Active) ?? Party.FirstOrDefault(); for (int i = 0; i < 2 && t.Active && t.Hp > left; i++) ChangeHp(a, t, left - t.Hp, false, false); Fill(); }
        /* those who wait are beaten with the others and count like them */ public void Defeat() { foreach (Fighter f in _waiting) { f.Slot = _slot++; f.Hp = 0; f.Gone = true; Enemies.Add(f); } _waiting.Clear(); foreach (Fighter f in Enemies.ToArray()) Hurt(f, 0); }
        public void Concede() { Meddled = true; _ruled = 0; }
        public void Raise(Fighter f) { Meddled = true; Revive(f, f); }
        internal void ChangeMp(Fighter a, Fighter t, int delta) { if (!t.Active || delta == 0) return; int before = t.Mp; t.Mp = Math.Max(0, Math.Min(t.MaxMp, t.Mp + delta)); if (t.Mp != before) Emit(BattleEventKind.Mana, a, t, t.Mp - before); }
        internal void Revive(Fighter a, Fighter t) { if (!t.Dead || t.Gone) return; t.Hp = 1; t.Gauge = 0; Emit(BattleEventKind.Revive, a, t, t.Hp); }
        /// <summary>One theft may try for an item and for money, one after the other. As in the original it has failed only when the whole turn brought nothing, and only the party hears of it: the failure waits for the end of the turn.</summary>
        bool _took; Fighter _empty; void Nothing(Fighter a, Fighter t) { if (a.IsPlayer) _empty = t; }
        internal void StealItem(Fighter a, Fighter t, bool lucky) { int id = t.Row != null && !t.IsPlayer ? t.Row.I("CA_LOSABLE_PROPERTY") : 0, n = id == 0 ? 0 : Math.Max(1, t.Row.I("CA_THE_LOSABLE_NUMBER")); if (!lucky || id == 0 || !_robbed.Add(t)) { Nothing(a, t); return; } _took = true; Bag.Add(id, n); Emit(BattleEventKind.StealItem, a, t, n, id); }
        readonly HashSet<Fighter> _pickedMoney = new HashSet<Fighter>(); /* for the tests: everybody has something again */ public void Forget() { _robbed.Clear(); _pickedMoney.Clear(); } internal void StealMoney(Fighter a, Fighter t, bool lucky) { int n = t.Row != null && !t.IsPlayer ? t.Row.I("CA_LOSABLE_MONEY") : 0; if (!lucky || n <= 0 || !_pickedMoney.Add(t)) { Nothing(a, t); return; } _took = true; Bag.Money += n; Emit(BattleEventKind.StealMoney, a, t, n); }
        internal void Summon(Fighter a, int id) { if (a.IsPlayer || Tables.Find("Monster", id) == null) return; Fighter f = Fighter.Monster(Tables, id); if (Enter(f)) Emit(BattleEventKind.Summon, a, f, 0, id); }
        /// <summary>Help comes only while no more than so many of the side are left, those who wait included.</summary>
        internal bool Calls(Row skill, Fighter t) => (t.IsPlayer ? Party.Count(f => f.Active) : Foes) <= skill.F("SKILL_PARAM_1");
        /* a call that nobody would hear is not made: the original wastes the turn with it */ bool Heard(Fighter f, Row r) { int id = r.I("ATTACHED_SKILL"); for (int i = 0; i < 16 && id != 0; i++) { Row s = Tables.Find("Skill", id); if (s == null) break; if (s.I("FUNCTION") == 9115) return Calls(s, f) && (f.IsPlayer || _waiting.Count == 0 && Enemies.Count(x => x.Active) < MaxEnemies); id = s.I("ATTACHED_SKILL"); } return true; }

        /// <summary>Lets the rules choose and carry out a turn; used by monsters and by maddened players.</summary>
        public void Decide(Fighter f)
        {
            if (f.Status[1] == StatusRules.Mad || f.Status[1] == StatusRules.Disordered) { var any = All.Where(x => x.Active && !x.Hidden && x != f).ToList(); if (any.Count == 0 || !CanUse(f, BattleCommand.Attack)) { Defend(f); return; } Attack(f, any[Formulas.Pick(any.Count)]); return; }
            Row c = null, p = null; int type = f.Row?.I("AI_TYPE") ?? 0; foreach (Row r in _config) if (r.I("AI_TYPE") == type) { c = r; break; } if (c != null) { int team = Team(f, c), enemy = Enemy(f, c); foreach (Row r in _property) if (r.I("AI_TYPE") == type && r.I("TEAM_STATE") == team && r.I("ENEMY_STATE") == enemy) { p = r; break; } }
            if (p != null)
            {
                float roll = Formulas.Roll(), sum = 0; if (roll <= (sum += p.F("APA_CURE_RATE"))) { if (Skill(f, 2, p)) return; } else if (roll <= (sum += p.F("APA_SPECIAL_ATK_RATE"))) { if (Skill(f, 0, p)) return; } else if (roll <= (sum += p.F("APA_OTHER_RATE"))) { if (Skill(f, 1, p)) return; } else if (roll <= (sum += p.F("APA_NORMAL_ATK_RATE"))) { } else if (roll <= (sum += p.F("APA_FLEE_RATE"))) { if (CanFlee) { Flee(f); return; } } else if (roll <= (sum += p.F("APA_SKILL_RATE"))) { if (Named(f, (int)p.F("APA_ASSIGN_SKILL"), p)) return; } else if (roll <= (sum += p.F("APA_SUMMON_RATE"))) { if (Skill(f, 4, p)) return; } else if (roll <= sum + p.F("APA_REVIVE_RATE")) { if (Skill(f, 5, p)) return; }
            }
            Fighter t = Weigh(Other(f).Where(x => x.Active && !x.Hidden).ToList(), p, 0) ?? Other(f).FirstOrDefault(x => x.Active); if (t == null || !CanUse(f, BattleCommand.Attack)) Defend(f); else Attack(f, t);
        }
        static float Rate(Fighter f) => (float)f.Hp / f.MaxHp;
        int Team(Fighter f, Row c)
        {
            int times = (int)c.F("ACA_BOUT_TIMES"); if (f.TurnCount == (int)c.F("ACA_BOUT_COUNT")) return 6; if (times > 0 && f.TurnCount % times == 0) return 7; if (Rate(f) <= c.F("ACA_SELF_IN_DANGER")) return 0; if (Rate(f) >= c.F("ACA_MIN_SELF_HP") && Rate(f) <= c.F("ACA_MAX_SELF_HP")) return 1;
            List<Fighter> s = Side(f).Where(x => !x.Gone).ToList(); if (!f.IsPlayer) s.AddRange(_waiting); if ((float)s.Count(x => x.Dead) / s.Count >= c.F("ACA_MATE_DEAD")) return 2; if (s.Any(x => Rate(x) <= c.F("ACA_MATE_IN_DANGER"))) return 3; return s.Any(x => Rate(x) <= c.F("ACA_MAX_MATE_HP") && Rate(x) >= c.F("ACA_MIN_MATE_HP")) ? 4 : 5;
        }
        int Enemy(Fighter f, Row c) { List<Fighter> s = Other(f).Where(x => !x.Gone).ToList(); if (s.Count == 0 || (float)s.Count(x => x.Dead) / s.Count >= c.F("ACA_ENEMY_DEAD")) return 0; if (s.Any(x => Rate(x) <= c.F("ACA_ENEMY_IN_DANGER"))) return 1; return s.Any(x => Rate(x) >= c.F("ACA_MIN_ENEMY_HP") && Rate(x) <= c.F("ACA_MAX_ENEMY_HP")) ? 2 : 3; }
        bool Skill(Fighter f, int kind, Row p)
        {
            var options = new List<KeyValuePair<Row, bool>>(); for (int magic = 0; magic < 2; magic++) { var l = (magic == 1 ? f.Magic : f.Stunts).Select(i => Tables.Find(magic == 1 ? "Magic" : "Stunt", i)).Where(r => r != null && r.I("AI_CMD_TYPE") == kind && CanUseSkill(f, r, magic == 1) && Heard(f, r)).ToList(); if (l.Count > 0) options.Add(new KeyValuePair<Row, bool>(l[Formulas.Pick(l.Count)], magic == 1)); }
            while (options.Count > 0) { int i = Formulas.Pick(options.Count); if (Use(f, options[i].Key, options[i].Value, kind, p)) return true; options.RemoveAt(i); } return false;
        }
        bool Named(Fighter f, int id, Row p) { Row m = Tables.Find("Magic", id), s = Tables.Find("Stunt", id); return m != null && CanUseSkill(f, m, true) && Heard(f, m) && Use(f, m, true, m.I("AI_CMD_TYPE"), p) || s != null && CanUseSkill(f, s, false) && Heard(f, s) && Use(f, s, false, s.I("AI_CMD_TYPE"), p); }
        bool Use(Fighter f, Row r, bool magic, int kind, Row p)
        {
            int category = r.I("TARGET"); Fighter t = f; if (kind == 5) t = Weigh(Side(f).Where(x => x.Dead && !x.Gone).ToList(), p, 5); else if (category != 0) t = Weigh((category == 1 || category == 3 ? Side(f) : Other(f)).Where(x => x.Active && !x.Hidden).ToList(), p, kind); if (t == null) return false; Cast(f, r, magic, t); return true;
        }
        Fighter Weigh(List<Fighter> l, Row p, int kind)
        {
            if (kind == 2) l = l.Where(x => x.Hp < x.MaxHp).ToList(); if (l.Count == 0) return null; if (p == null) return l[Formulas.Pick(l.Count)]; float roll = Formulas.Roll(), sum = p.F("APA_FOR_ASSIGN_TARGET"); if (roll < sum) { int id = (int)p.F("APA_ASSIGN_TARGET"); Fighter named = l.FirstOrDefault(x => x.Id == id); if (named != null) return named; } else if (roll < sum + p.F("APA_FOR_THE_DANGEROUS")) return l.OrderBy(x => x.Hp).First(); return l[Formulas.Pick(l.Count)];
        }

        /// <summary>What a beaten monster leaves is written in its row. A boss that changes its shape when it is badly hurt does so only when its turn comes; whoever fells it before that gets what the last shape would have left. The original gives nothing then, and the quest that needs it could never be finished.</summary>
        Row Leaves(Fighter m)
        {
            foreach (int p in m.Passive) { Row s = Tables.Find("Skill", p); for (int i = 0; s != null && i < 16; i++) { if (s.I("FUNCTION") == 9125 && s.F("SKILL_PARAM_1") == 0) { Row last = Tables.Find("Monster", s.I("SKILL_PARAM_3")); if (last != null) return last; } int next = s.I("ATTACHED_SKILL"); s = next == 0 ? null : Tables.Find("Skill", next); } } return m.Row;
        }
        /// <summary>Rolls drops and money of the beaten monsters; returns their experience.</summary>
        public int CollectLoot()
        {
            int exp = 0; foreach (Fighter m in Enemies) { if (!m.Dead || m.Row == null) continue; Row r = Leaves(m); exp += r.I("CA_EXPERIENCE"); LootMoney += (int)Formulas.Range(r.I("MA_MIN_DROP_MONEY"), r.I("MA_MAX_DROP_MONEY")); for (int i = 1; i <= 4; i++) { int id = r.I("MDT_" + i + "_ID"); if (id != 0 && Formulas.Roll() <= r.F("MDT_" + i + "_RATE")) AddLoot(id); } } return exp;
        }
        /// <summary>The share of one member: the reserve and a quick fight bring a little less, the last blow a little more, the dead nothing.</summary>
        public int Share(int exp, Fighter f, bool quick) { if (f != null && f.Dead) return 0; double e = exp; if (f == null) e *= Tables.Formula(30); if (quick) e *= Tables.Formula(31); if (f != null && f == LastBlow) e *= 1.0 + Tables.Formula(29); return (int)e; }
        /// <summary>The part of the loot that was given for the rank.</summary>
        public readonly Dictionary<int, int> Rewards = new Dictionary<int, int>();
        void AddLoot(int id) { Loot.TryGetValue(id, out int n); Loot[id] = n + 1; }
        static readonly int[][] Prizes = { new[] { 4, 3, 2, 1, 5, 6 }, new[] { 3, 2, 1, 6 }, new[] { 2, 1, 6 }, new[] { 1 } }; static readonly float[] Bonus = { 1.9f, 1.6f, 1.3f };
        /// <summary>Extra items, and more experience and money, for a well fought battle. Rank 0 is the best.</summary>
        public int ApplyRank(int rank, int exp) { if (rank < 0 || rank > 3) return exp; foreach (int level in Prizes[rank]) { var pool = Tables.Index("Property").Values.Where(r => r.I("PRIZE_LEVEL") == level).ToList(); if (pool.Count == 0) continue; int id = pool[(int)(Formulas.Roll() * (pool.Count - 1))].I("ID"); AddLoot(id); Rewards.TryGetValue(id, out int had); Rewards[id] = had + 1; } if (rank > 2) return exp; LootMoney = (int)(LootMoney * Bonus[rank]); return (int)(exp * Bonus[rank]); }
    }
}
