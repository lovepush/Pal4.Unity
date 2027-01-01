// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Growth and equipment rules follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// Levels, health, equipment and skills of the party. Everything lives in the flags of the save, so older saves stay readable.
    public sealed class Party : IBattleBag, IForgeStore
    {
        public const int Slots = 6; readonly Main _g; readonly Func<GameState> _of; public readonly CombatTables Tables; public readonly CombatGrowth Growth; public readonly Forge Forge; public readonly MagicTree Tree; GameState S => _of != null ? _of() : _g.State;
        /* with the second part it works on a save that is not the one being played */ public Party(Main g, Func<GameState> of = null) { _g = g; _of = of; Tables = new CombatTables(g.Database); Growth = new CombatGrowth(Tables); Forge = new Forge(Tables, this, () => UnityEngine.Random.Range(0, 32768)); Tree = new MagicTree(Tables, this); Forge.Members = Members; Forge.Changed = Trim; }
        public int Get(string key, int fallback) => S.Get(key, fallback); public void Set(string key, int value) => S.Set(key, value);
        // ---- bag
        public int Count(int id) => S.Count(id); public void Add(int id, int n) => S.Give(id, n); public int Money { get => S.Money; set => S.Money = Mathf.Max(0, value); }
        // ---- levels
        public int Level(int p) => Mathf.Clamp(S.Get("level/" + p, 1), 1, CombatGrowth.MaxLevel);
        public int Experience(int p) => S.Get("exp/" + p, Level(p) > 1 ? Growth.Needed(p, Level(p) - 1) : 0);
        public void SetLevel(int p, int level) { S.Set("level/" + p, Mathf.Clamp(level, 1, CombatGrowth.MaxLevel)); S.Set("exp/" + p, Level(p) > 1 ? Growth.Needed(p, Level(p) - 1) : 0); Restore(p); }
        /// Returns the number of levels gained.
        public int Gain(int p, int exp) { int old = Level(p), total = Experience(p) + Mathf.Max(0, exp), now = Growth.LevelFor(p, total, old); S.Set("exp/" + p, total); S.Set("level/" + p, now); if (now > old) Restore(p); return now - old; }
        public int ToNext(int p) => Level(p) >= CombatGrowth.MaxLevel ? 0 : Mathf.Max(0, Growth.Needed(p, Level(p)) - Experience(p));
        // ---- equipment: 0 weapon, 1 head, 2 body, 3 feet, 4 and 5 ornaments
        public static int Slot(Row equip) { int t = equip.I("TYPE"); return t <= 2 ? 0 : Mathf.Min(4, t - 2); }
        static readonly string[] Who = { "ePT_TIANHE", "ePT_LINSHA", "ePT_MENGLI", "ePT_ZIYING" };
        public bool Fits(int p, Row equip) { int need = equip.I(Who[p] + "_LV_LMT"); return need > 0 && Level(p) >= need; }
        public int NeedLevel(int p, Row equip) => equip.I(Who[p] + "_LV_LMT");
        public bool Usable(int p, Row item) => item.I(Who[p] + "_CAN_USE") != 0;
        public int Worn(int p, int slot) => S.Get($"worn/{p}/{slot}", 0); public Row WornRow(int p, int slot) { int id = Worn(p, slot); return id == 0 ? null : Forge.RowOf(id); }
        /// Puts an item from the bag on, or takes the worn one off with id 0. The old piece goes back into the bag.
        public void Wear(int p, int slot, int id, bool fromBag) { int old = Worn(p, slot); if (id != 0 && fromBag) { if (S.Count(id) <= 0) return; S.Give(id, -1); S.Set("new/" + id, 0); } if (old != 0) S.Return(old); S.Set($"worn/{p}/{slot}", id); Trim(p); }
        /// Nobody keeps more health than the new equipment allows.
        void Trim(int p) { int hp = Hp(p), mp = Mp(p); CombatStats s = Stats(p); S.Set("hp/" + p, Mathf.Clamp(hp, 1, (int)s[Stat.MaxHp])); S.Set("mp/" + p, Mathf.Clamp(mp, 0, (int)s[Stat.MaxMp])); }
        /// The slot a piece goes to: a second ornament into the free one of the two places.
        public int Into(int p, Row equip) { int s = Slot(equip); return s == 4 && Worn(p, 4) != 0 && Worn(p, 5) == 0 ? 5 : s; }
        public void WearGiven(int p, int id) { Row r = Forge.RowOf(id); if (r == null || p < 0 || p > 3) return; Wear(p, Into(p, r), id, false); }
        /// Saves of the first version only noted which pieces a script had handed out.
        /// The fox of the den left nothing in earlier versions when it was felled before it had changed its shape, and the errand of the shop in Jimo could not be finished. Whoever has beaten it, has not handed the root over and has none gets it when the save is read. Returns what was given, 0 for nothing.
        public const int Root = 3254, RootErrand = 39, FoxBeaten = 90800; public int Owed() { if (S.Shared[0] < FoxBeaten || S.Shared[RootErrand] > 1 || Count(Root) > 0) return 0; Add(Root, 1); return Root; }
        public void Upgrade() { foreach (Flag f in S.Flags.ToArray()) { if (f.Value != 1 || !f.Key.StartsWith("equip/")) continue; string[] a = f.Key.Split('/'); if (a.Length == 3 && int.TryParse(a[1], out int p) && int.TryParse(a[2], out int id)) WearGiven(p, id); f.Value = 2; } }
        // ---- numbers
        readonly CombatStats[] _cachedStats = new CombatStats[4]; readonly int[] _cachedRev = { -1, -1, -1, -1 }; GameState _cachedState;
        CombatStats CachedStats(int p)
        {
            if (p < 0 || p > 3) return BuildStats(p);
            if (_cachedState != S) { _cachedState = S; for (int i = 0; i < 4; i++) _cachedRev[i] = -1; }
            if (_cachedRev[p] != S.Revision || _cachedStats[p] == null) { _cachedStats[p] = BuildStats(p); _cachedRev[p] = S.Revision; }
            return _cachedStats[p];
        }
        /// What somebody has beside level and equipment, for tests.
        public static string Extra(int p, int stat) => $"cheat/{p}/{stat}"; CombatStats Added(int p, CombatStats s) { for (int i = 0; i < 8; i++) { int n = S.Get(Extra(p, i), 0); if (n != 0) s.Main[i] = Mathf.Max(i == 0 ? 1 : 0, s.Main[i] + n); } return s; }
        CombatStats BuildStats(int p) { CombatStats s = Growth.Stats(p, Level(p)); for (int i = 0; i < Slots; i++) if (Worn(p, i) != 0) s.Add(Forge.Stats(Worn(p, i))); for (int e = 0; e < 5; e++) s.Element[e] += Tree.Invested(p, e); return Added(p, s); }
        public CombatStats Stats(int p) => CachedStats(p).Copy();
        /// The stats with one slot changed, to compare before putting something on.
        public CombatStats StatsWith(int p, int slot, int id) { CombatStats s = Growth.Stats(p, Level(p)); for (int i = 0; i < Slots; i++) { int w = i == slot ? id : Worn(p, i); if (w != 0) s.Add(Forge.Stats(w)); } for (int e = 0; e < 5; e++) s.Element[e] += Tree.Invested(p, e); return Added(p, s); }
        public int MaxHp(int p) => Mathf.Max(1, (int)CachedStats(p)[Stat.MaxHp]); public int MaxMp(int p) => (int)CachedStats(p)[Stat.MaxMp]; public int Hp(int p) => Mathf.Clamp(S.Get("hp/" + p, int.MaxValue), 0, MaxHp(p)); public int Mp(int p) => Mathf.Clamp(S.Get("mp/" + p, int.MaxValue), 0, MaxMp(p)); public int Rage(int p) => S.Get("rage/" + p, 0);
        public void SetHp(int p, int v) => S.Set("hp/" + p, Mathf.Clamp(v, 0, MaxHp(p))); public void SetMp(int p, int v) => S.Set("mp/" + p, Mathf.Clamp(v, 0, MaxMp(p))); public void SetRage(int p, int v) => S.Set("rage/" + p, Mathf.Clamp(v, 0, BattleSkills.MaxRage)); public void Restore(int p) { SetHp(p, int.MaxValue); SetMp(p, int.MaxValue); }
        /// The party from left to right as the player arranged it. The first one leads.
        public List<int> Order()
        {
            var l = new List<int>(); for (int k = 0; k < 4; k++) { int p = S.Get("seat/" + k, k + 1) - 1; if (p >= 0 && p < 4 && !l.Contains(p)) l.Add(p); } for (int p = 0; p < 4; p++) if (!l.Contains(p)) l.Add(p); l.RemoveAll(p => !S.Team[p]);
            int at = l.IndexOf(S.Leader); if (at > 0) { l[at] = l[0]; l[0] = S.Leader; } return l;
        }
        /// Two of them change places. Returns who leads now.
        public int Exchange(int a, int b)
        {
            List<int> l = Order(); if (a < 0 || b < 0 || a >= l.Count || b >= l.Count) return S.Leader; (l[a], l[b]) = (l[b], l[a]); int first = l[0]; for (int p = 0; p < 4; p++) if (!l.Contains(p)) l.Add(p); for (int k = 0; k < 4; k++) S.Set("seat/" + k, l[k] + 1); return first;
        }
        public IEnumerable<int> Members() { for (int i = 0; i < 4; i++) if (S.Team[i]) yield return i; }
        // ---- skills
        /// Knowing a skill and being kept from it are two things: 1 known, -2 known and forbidden, -3 forbidden only. Older saves have -1 for both kinds and get the skill back.
        public static int Forbid(int was, bool on) => on ? was > 0 || was == -2 ? -2 : was == -1 ? -1 : -3 : was == -3 ? 0 : was < 0 ? 1 : was;
        public bool Forbidden(int p, int id) => S.Get($"skill/{p}/{id}", 0) < 0;
        public IEnumerable<int> Stunts(int p) => Growth.StuntsAt(p, Level(p)).Concat(Granted(p, "Stunt")).Distinct().OrderBy(i => i); public IEnumerable<int> Magic(int p) => Granted(p, "Magic").OrderBy(i => i);
        IEnumerable<int> Granted(int p, string table) { string k = $"skill/{p}/"; foreach (Flag f in S.Flags) if ((f.Value > 0 || f.Value == -2) && f.Key.StartsWith(k) && int.TryParse(f.Key.Substring(k.Length), out int id) && Tables.Find(table, id) != null) yield return id; }
        public Fighter Fighter(int p)
        {
            Row role = Tables.Find("Role", 1001 + p); var f = new Fighter { IsPlayer = true, Id = 1001 + p, Row = role, Name = role.S("RA_NAME"), Level = Level(p), Base = Stats(p), Race = role.I("RACE"), AttacksAll = role.I("PHYSICAL_ATK_TARGET") == 1, Ranged = role.I("PHYSICAL_ATK_RANGE") != 0 };
            foreach (int i in Stunts(p)) f.Stunts.Add(i); foreach (int i in Magic(p)) f.Magic.Add(i); foreach (Flag x in S.Flags) { string k = $"skill/{p}/"; if (x.Value < 0 && x.Key.StartsWith(k) && int.TryParse(x.Key.Substring(k.Length), out int id)) f.Forbidden.Add(id); }
            foreach (int i in f.Stunts) { if (f.Forbidden.Contains(i)) continue; Row st = Tables.Find("Stunt", i); int sk = st != null && st.I("AI_CMD_TYPE") == 3 ? st.I("ATTACHED_SKILL") : 0; if (sk != 0 && !f.Passive.Contains(sk)) f.Passive.Add(sk); }
            for (int i = 0; i < Slots; i++) { int s = Worn(p, i) == 0 ? 0 : Forge.Skill(Worn(p, i)); if (s != 0) f.Passive.Add(s); }
            f.Rebuild(); f.Hp = Mathf.Max(1, Hp(p)); f.Mp = Mp(p); f.Rage = Rage(p); return f;
        }
        /// Whether an item or a spell does something outside of battle.
        public bool Mends(Row r, string chain, bool item) => r.I(chain) != 0 && (item ? r.I("CANUSE_IN_SYSUI") != 0 : r.I("TARGET") == 1 || r.I("TARGET") == 3);
        /// Uses an item or a spell on a member outside of battle. Returns false when nothing would change.
        public bool Mend(int user, int target, Row r, string chain)
        {
            var b = new Battle(Tables, () => UnityEngine.Random.Range(0, 32768), this); Fighter a = null, t = null; var all = new List<Fighter>(); foreach (int p in Members()) { Fighter f = Fighter(p); if (Hp(p) <= 0) f.Hp = 0; all.Add(f); if (p == user) a = f; if (p == target) t = f; } if (a == null || t == null) return false; foreach (Fighter f in all) b.Join(f);
            bool every = r.I("TARGET") == 3, dead = b.ForDead(r, chain); if (!every && dead != t.Hp <= 0) return false; string was = string.Join(",", all.Select(f => f.Hp + "/" + f.Mp + "/" + f.Rage)); /* what is for all reaches all, as in a fight */ foreach (Fighter f in every ? all : new List<Fighter> { t }) if (dead || !f.Dead) b.Skills.Run(r.I(chain), a, f); if (string.Join(",", all.Select(f => f.Hp + "/" + f.Mp + "/" + f.Rage)) == was) return false; foreach (Fighter f in all) Store(f); return true;
        }
        public void Store(Fighter f) { int p = f.Id - 1001; SetHp(p, Mathf.Max(1, f.Hp)); SetMp(p, f.Mp); SetRage(p, f.Rage); }
    }
}
