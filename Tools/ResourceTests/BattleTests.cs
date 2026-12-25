// Plays many battles by the rules alone and checks what must always hold. Usage: ResourceTests <gamedata> battle [battles]
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;

static class BattleTests
{
    sealed class Bag : IBattleBag { public readonly Dictionary<int, int> Items = new Dictionary<int, int>(); public int Count(int id) => Items.TryGetValue(id, out int n) ? n : 0; public void Add(int id, int n) { n += Count(id); if (n < 0) throw new Exception("negative item " + id); Items[id] = n; } int _m; public int Money { get => _m; set { if (value < 0) throw new Exception("negative money"); _m = value; } } }
    static readonly ConcurrentDictionary<string, int> Bad = new ConcurrentDictionary<string, int>(), Seen = new ConcurrentDictionary<string, int>();
    static void Fail(string s) => Bad.AddOrUpdate(s, 1, (_, n) => n + 1);
    static void Need(bool ok, string s) { if (!ok) Fail(s); }
    public static Fighter Player(CombatTables t, CombatGrowth g, int who, int level)
    {
        CombatTables.Row role = t.Find("Role", 1001 + who); var f = new Fighter { IsPlayer = true, Id = 1001 + who, Row = role, Name = "P" + who, Level = level, Base = g.Stats(who, level), Race = role.I("RACE"), AttacksAll = role.I("PHYSICAL_ATK_TARGET") == 1, Ranged = role.I("PHYSICAL_ATK_RANGE") != 0 };
        foreach (int s in g.StuntsAt(who, level)) f.Stunts.Add(s); f.Rebuild(); f.Hp = f.MaxHp; f.Mp = f.MaxMp; return f;
    }
    static CombatTables Load(string root) { using var a = new CpkArchive(Directory.GetFiles(root, "database.cpk", SearchOption.AllDirectories)[0]); return new CombatTables(new GameDatabase(a.Read(a.ListFiles().First(f => f.EndsWith("Pal4db.db", StringComparison.OrdinalIgnoreCase))))); }
    static void State(Battle b, string where)
    {
        foreach (Fighter f in b.All)
        {
            Need(f.Hp >= 0 && f.Hp <= f.MaxHp, "hp range after " + where); Need(f.Mp >= 0 && f.Mp <= f.MaxMp, "mp range after " + where); Need(f.Rage >= 0 && f.Rage <= BattleSkills.MaxRage, "rage range after " + where); Need(f.Gauge >= 0 && f.Gauge <= CombatFormulas.FullGauge, "gauge range after " + where);
            foreach (float v in f.Stats.Main) Need(!float.IsNaN(v) && !float.IsInfinity(v), "stat not a number after " + where);
        }
    }
    static void Drain(Battle b, BattleScore s) { while (b.Events.Count > 0) { BattleEvent e = b.Events.Dequeue(); if (e.Kind == BattleEventKind.JointOffer && b.Clock % 3 < 2) b.JointStrike(e.Actor, e.Target); s?.See(e); Seen.AddOrUpdate(e.Kind.ToString(), 1, (_, n) => n + 1); if (e.Value < 0 && e.Kind != BattleEventKind.Mana && e.Kind != BattleEventKind.Purse) Fail("negative event " + e.Kind); } }
    static void Choose(Battle b, Fighter f, Random r, int[] magic, int[] items)
    {
        if (StatusRules.ActsAlone(f)) { b.Decide(f); return; } var enemies = b.Enemies.Where(x => x.Active).ToList(); Fighter e = enemies[r.Next(enemies.Count)], ally = b.Party[r.Next(b.Party.Count)]; int k = r.Next(12);
        Fighter For(CombatTables.Row row) => row.I("TARGET") == 1 || row.I("TARGET") == 3 ? ally : e;
        if (k < 3) { CombatTables.Row m = b.Tables.Find("Magic", magic[r.Next(magic.Length)]); if (b.CanUseSkill(f, m, true)) { b.Cast(f, m, true, For(m)); return; } }
        else if (k < 6 && f.Stunts.Count > 0) { CombatTables.Row m = b.Tables.Find("Stunt", f.Stunts.ElementAt(r.Next(f.Stunts.Count))); if (b.CanUseSkill(f, m, false)) { b.Cast(f, m, false, For(m)); return; } }
        else if (k < 8 && b.CanUse(f, BattleCommand.Item)) { int id = items[r.Next(items.Length)]; if (b.Bag.Count(id) > 0) { b.UseItem(f, id, For(b.Tables.Find("Property", id))); return; } } else if (k == 8) { b.Defend(f); return; } else if (k == 9 && r.Next(12) == 0) { b.Flee(f); return; }
        b.Attack(f, e);
    }
    public static int Run(string root, int battles)
    {
        var sw = Stopwatch.StartNew(); int won = 0, lost = 0, fled = 0, endless = 0, turns = 0; var ranks = new int[5]; var unknown = new ConcurrentDictionary<int, int>(); CombatTables first = Load(root); int[] monsters = first.Index("Monster").Keys.OrderBy(i => i).ToArray();
        // Every table row that can be used must run without an error, on both sides.
        var one = new Random(5); foreach (string table in new[] { "Magic", "Stunt", "Property" }) foreach (CombatTables.Row row in first.Index(table).Values) for (int side = 0; side < 2; side++) for (int n = 0; n < 6; n++)
        {
            string id = table + " " + row.I("ID"); try
            {
                var g = new CombatGrowth(first); var b = new Battle(first, one.Next, new Bag { Money = 100000 }); for (int p = 0; p < 3; p++) b.Join(Player(first, g, p, 60)); for (int m = 0; m < 3; m++) b.Join(Fighter.Monster(first, monsters[one.Next(monsters.Length)])); b.Start(0); foreach (Fighter f in b.All) { f.Rage = 100; f.Hp = Math.Max(1, f.Hp / 2); }
                Fighter a = side == 0 ? b.Party[0] : b.Enemies[0]; b.BeginTurn(a); if (b.Over || !a.Active) continue; string chain = table == "Property" ? "PA_ATTACHED_SKILL" : "ATTACHED_SKILL"; if (b.ForDead(row, chain)) b.Side(a)[1].Hp = 0; Fighter t = row.I("TARGET") == 1 || row.I("TARGET") == 3 ? b.Side(a)[1] : b.Other(a)[0]; b.Skills.Run(row.I(chain), a, t); State(b, id); Drain(b, null); foreach (int u in b.Skills.Unknown) unknown.AddOrUpdate(u, 1, (_, c) => c + 1);
            }
            catch (Exception e) { Fail(id + " " + e.GetType().Name + ": " + e.Message); }
        }
        double rows = sw.Elapsed.TotalSeconds;
        Parallel.For(0, 3, part =>
        {
            CombatTables t = Load(root); var g = new CombatGrowth(t); int[] magic = t.Index("Magic").Keys.ToArray(), items = t.Index("Property").Values.Where(r => r.I("PA_ATTACHED_SKILL") != 0).Select(r => r.I("ID")).ToArray();
            for (int seed = part; seed < battles; seed += 3)
            {
                var r = new Random(seed); int id = monsters[seed % monsters.Length]; string at = "monster " + id; try
                {
                    var bag = new Bag { Money = 5000 }; foreach (int i in items) bag.Add(i, 2); foreach (CombatTables.Row s in t.Index("Property").Values) if (bag.Count(s.I("ID")) == 0) bag.Add(s.I("ID"), 1); var b = new Battle(t, r.Next, bag); var score = new BattleScore(t); int level = Math.Max(1, Math.Min(99, t.Find("Monster", id).I("CA_LEVEL") + r.Next(-2, 6)));
                    for (int p = 0, who = r.Next(4); p < 1 + r.Next(1, 3); p++) b.Join(Player(t, g, (who + p) % 4, level)); b.Join(Fighter.Monster(t, id)); for (int n = r.Next(3); n > 0; n--) b.Join(Fighter.Monster(t, id)); b.AsksForJoint = seed % 2 == 0; b.Blows = (f, row, m) => 1 + (f.Slot + (row == null ? 0 : row.I("ID"))) % 5; bool vip = seed % 5 == 0; if (vip) { b.Vip = id; b.VipTurns = 1 + r.Next(6); b.VipResult = r.Next(3); } b.Start(r.Next(3)); State(b, "start"); int count = 0, idle = 0;
                    while (!b.Over && count < 600) { Fighter f = b.Advance(20); if (f == null) { if (++idle > 100000) { Fail("time stands still, " + at); break; } continue; } idle = 0; count++; if (b.BeginTurn(f)) { if (vip && !f.IsPlayer && f.Id == id && f.TurnCount >= b.VipTurns) Fail("a monster went on after its last turn, " + at); if (f.IsPlayer) Choose(b, f, r, magic, items); else b.Decide(f); } Need(f.Gauge == 0, "gauge kept after a turn"); State(b, "turn"); Drain(b, score); Need(b.Enemies.Count(x => x.Active) <= Battle.MaxEnemies, "too many monsters"); }
                    bool ruled = vip && b.Enemies.Any(x => x.Active) && b.Party.Any(x => x.Active) && b.Enemies.Any(x => x.Id == id && x.TurnCount == b.VipTurns); if (ruled && b.Over) { Need(b.Won == (b.VipResult == 1) && b.Lost == (b.VipResult == 0) || b.Fled, "wrong end after the last turn, " + at); Seen.AddOrUpdate("LastTurn" + b.VipResult, 1, (_, c) => c + 1); } lock (Bad) { turns += count; if (!b.Over) endless++; else if (b.Fled) fled++; else if (b.Won) { won++; int rank = score.Finish(b); ranks[rank]++; int exp = b.ApplyRank(rank, b.CollectLoot()); Need(exp >= 0 && b.LootMoney >= 0, "negative reward, " + at); foreach (int i in b.Loot.Keys) if (t.Find("Property", i) == null && t.Find("Equip", i) == null && t.Find("Prescription", i) == null) Fail("unknown drop " + i + ", " + at); } else lost++; }
                    foreach (int u in b.Skills.Unknown) unknown.AddOrUpdate(u, 1, (_, c) => c + 1);
                }
                catch (Exception e) { Fail(at + " " + e.GetType().Name + ": " + e.Message + " " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
            }
        });
        Console.WriteLine($"{battles} battles, {turns} turns: {won} won, {lost} lost, {fled} fled, {endless} undecided after 600 turns; ranks {string.Join("/", ranks)}; rows {rows:0.0}s, all {sw.Elapsed.TotalSeconds:0.0}s"); Console.WriteLine("events " + string.Join(" ", Seen.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)));
        foreach (BattleEventKind k in Enum.GetValues(typeof(BattleEventKind))) if (!Seen.ContainsKey(k.ToString())) Console.WriteLine("never seen: " + k); Console.WriteLine("unknown ids " + string.Join(" ", unknown.OrderBy(k => k.Key).Select(k => k.Key + "x" + k.Value))); Console.WriteLine(Bad.Count + " kinds of error"); foreach (var k in Bad.OrderByDescending(k => k.Value).Take(25)) Console.WriteLine($"  {k.Value,6} {k.Key}"); return Bad.IsEmpty ? 0 : 1;
    }
}
