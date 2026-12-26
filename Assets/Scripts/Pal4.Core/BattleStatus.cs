// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Combat rules follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    /// <summary>What the ailments of group B and the guards of group C allow.</summary>
    public static class StatusRules
    {
        public const int Bound = 1, Sealed = 2, Forbidden = 3, Asleep = 4, Mad = 5, Disordered = 6;
        public const int Mirror = 1, Wall = 2, Barrier = 3, Hidden = 4, Absorb = 5;
        public static bool CanAct(Fighter f) => f.Active && f.Status[1] != Bound && f.Status[1] != Asleep;
        /// <summary>A maddened or disordered fighter acts on its own.</summary>
        public static bool ActsAlone(Fighter f) => f.Status[1] == Mad || f.Status[1] == Disordered;
        public static bool Allows(Fighter f, BattleCommand c)
        {
            if (!CanAct(f)) return false; int b = f.Status[1];
            if (b == Sealed) return c != BattleCommand.Magic && c != BattleCommand.Item; if (b == Forbidden) return c != BattleCommand.Stunt && c != BattleCommand.Item; return true;
        }
        public static bool CanBeHit(Fighter f) => f.Active && !f.Hidden;
        /// <summary>Mirror (1) reflects physical attacks back onto the attacker without harming the target.</summary>
        public static bool ReflectsPhysical(Fighter t) => t.Status[2] == Mirror;
        /// <summary>A wall (2) stops normal attacks and a barrier (3) stops magic for as long as they last.</summary>
        public static bool Blocks(Fighter t, bool magic) => t.Status[2] == (magic ? Barrier : Wall);
        /// <summary>A transformed fighter is healed by elemental damage.</summary>
        internal static int Convert(Fighter t, int delta, bool elemental) => t.Status[2] == Absorb && elemental ? -delta : delta;
    }

    /// <summary>Counts what the party did and turns it into the rank of the ending window.</summary>
    public sealed class BattleScore
    {
        static readonly string[] Names = { "PROTECT", "JOINT_ATK", "CRITICAL", "MISSED", "FEND_OFF", "REACT_ATK", "CAST_MAGIC", "STUNT", "USE_PROPERTY", "REVIVE", "FLEE_FAIL", "ROLE_DEAD", "UNATTACKED", "HP_IN_MAX", "HP_IN_DANGER", "TAKE_ACTION", "MONSTER_DIDNT_ACT", "MONSTER_FLEE", "MONSTER_DEAD", "LEVEL_UPPER", "LEVEL_LOWER", "PHYSICAL_ATK", "KNOCK_OUT", "WIN_AT_THE_FIRST_BOUT", "KO_BY_ONE_ROLE", "ALL_SURVIVE" };
        readonly CombatTables.Row _points, _limits; readonly int[] _score = new int[Names.Length]; readonly HashSet<Fighter> _hit = new HashSet<Fighter>(); int _monsterTurns;
        public BattleScore(CombatTables t) { List<CombatTables.Row> r = t.All("CombatPrize").ToList(); if (r.Count < 2) throw new System.IO.InvalidDataException("battle prize table is incomplete"); _points = r[0]; _limits = r[1]; }
        void Add(string what, int times = 1)
        {
            int i = Array.IndexOf(Names, what); if (times <= 0) return; int limit = _limits.I("EST_" + what), s = _score[i] + times * _points.I("EST_" + what); _score[i] = s > 0 ? Math.Min(s, limit) : Math.Max(s, limit);
        }
        public void See(BattleEvent e)
        {
            bool own = e.Actor != null && e.Actor.IsPlayer, on = e.Target != null && e.Target.IsPlayer;
            switch (e.Kind)
            {
                case BattleEventKind.Protect: Add("PROTECT"); break; case BattleEventKind.Joint: Add("JOINT_ATK"); break; case BattleEventKind.Counter: if (own) Add("REACT_ATK"); break; case BattleEventKind.Revive: if (own) Add("REVIVE"); break;
                case BattleEventKind.Miss: if (on) Add("MISSED"); break; case BattleEventKind.FendOff: if (on) Add("FEND_OFF"); break; case BattleEventKind.Attack: if (own) Add("PHYSICAL_ATK"); break; case BattleEventKind.Item: if (own) Add("USE_PROPERTY"); break;
                case BattleEventKind.Cast: if (own) Add(e.Value == 1 ? "CAST_MAGIC" : "STUNT"); break; case BattleEventKind.FleeFailed: if (own) Add("FLEE_FAIL"); break; case BattleEventKind.Flee: if (!own) Add("MONSTER_FLEE"); break;
                case BattleEventKind.Death: Add(on ? "ROLE_DEAD" : "MONSTER_DEAD"); break; case BattleEventKind.Turn: if (!own) _monsterTurns++; else Add("TAKE_ACTION"); break;
                case BattleEventKind.Damage: if (on && e.Actor != null && !own) _hit.Add(e.Target); if (own && e.Critical) Add("CRITICAL"); break;
            }
        }
        /// <summary>Adds the end-of-battle points and returns the rank: 0 is the best, 4 earns nothing.</summary>
        public int Finish(Battle b)
        {
            Add("UNATTACKED", b.Party.Count(f => !_hit.Contains(f))); Add("HP_IN_MAX", b.Party.Count(f => f.Hp == f.MaxHp)); Add("HP_IN_DANGER", b.Party.Count(f => f.Active && f.Hp <= f.MaxHp * 0.25f)); if (_monsterTurns == 0) Add("MONSTER_DIDNT_ACT");
            int own = (int)b.Party.Average(f => f.Level), other = (int)b.Enemies.Average(f => f.Level); Add("LEVEL_UPPER", own - other); Add("LEVEL_LOWER", other - own); Total = _score.Sum() + _points.I("BASE");
            return Total > _points.I("PRIZE_S") ? 0 : Total > _points.I("PRIZE_1") ? 1 : Total > _points.I("PRIZE_2") ? 2 : Total > _points.I("PRIZE_3") ? 3 : 4;
        }
        public int Total { get; private set; }
    }
}
