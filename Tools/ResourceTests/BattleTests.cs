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
        foreach (int s in g.StuntsAt(who, level)) { f.Stunts.Add(s); var sr = t.Find("Stunt", s); if (sr != null && sr.I("AI_CMD_TYPE") == 3 && sr.I("ATTACHED_SKILL") != 0) f.Passive.Add(sr.I("ATTACHED_SKILL")); } f.Rebuild(); f.Hp = f.MaxHp; f.Mp = f.MaxMp; return f;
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
    static void Drain(Battle b, BattleScore s, Dictionary<Fighter, (int rage, int mp)> bars = null) { void Told(Fighter f, int rage, int mp) { if (bars != null && f != null && bars.TryGetValue(f, out var had)) bars[f] = (had.rage + rage, had.mp + mp); } while (b.Events.Count > 0) { BattleEvent e = b.Events.Dequeue(); if (e.Also != null) foreach (var (who, rage, mp) in e.Also) Told(who, rage, mp); if (e.Kind == BattleEventKind.Rage) Told(e.Target, e.Value, 0); if (e.Kind == BattleEventKind.Mana) Told(e.Target, 0, e.Value); if (e.Kind == BattleEventKind.JointOffer && b.Clock % 3 < 2) b.JointStrike(e.Actor, e.Target); s?.See(e); Seen.AddOrUpdate(e.Kind.ToString(), 1, (_, n) => n + 1); if (e.Value < 0 && e.Kind != BattleEventKind.Mana && e.Kind != BattleEventKind.Rage && e.Kind != BattleEventKind.Purse) Fail("negative event " + e.Kind); } }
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
        VerifyFixes(first); VerifyAudit(first); VerifyCrowds(first);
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
                    while (!b.Over && count < 600) { /* whoever plays the events knows the rage and the magic of the party without looking */ var bars = b.Party.ToDictionary(x => x, x => (x.Rage, x.Mp)); Fighter f = b.Advance(20); if (f == null) { if (++idle > 100000) { Fail("time stands still, " + at); break; } continue; } idle = 0; count++; if (b.BeginTurn(f)) { if (vip && !f.IsPlayer && f.Id == id && f.TurnCount >= b.VipTurns) Fail("a monster went on after its last turn, " + at); if (f.IsPlayer) Choose(b, f, r, magic, items); else b.Decide(f); } Need(f.Gauge == 0 || f.Defending && Math.Abs(f.Gauge - CombatFormulas.FullGauge * 0.5f) < 0.01f, "gauge kept after a turn"); State(b, "turn"); Drain(b, score, bars); foreach (var x in bars) { Need(x.Value.Rage == x.Key.Rage, $"rage told {(x.Value.Rage > x.Key.Rage ? "too high" : "too low")}"); Need(x.Value.Mp == x.Key.Mp, $"magic told {(x.Value.Mp > x.Key.Mp ? "too high" : "too low")}"); } Need(b.Enemies.Count(x => x.Active) <= Battle.MaxEnemies, "too many monsters"); }
                    bool ruled = vip && b.Enemies.Any(x => x.Active) && b.Party.Any(x => x.Active) && b.Enemies.Any(x => x.Id == id && x.TurnCount == b.VipTurns); if (ruled && b.Over) { Need(b.Won == (b.VipResult == 1) && b.Lost == (b.VipResult == 0) || b.Fled, "wrong end after the last turn, " + at); Seen.AddOrUpdate("LastTurn" + b.VipResult, 1, (_, c) => c + 1); } lock (Bad) { turns += count; if (!b.Over) endless++; else if (b.Fled) fled++; else if (b.Won) { won++; int rank = score.Finish(b); ranks[rank]++; int exp = b.ApplyRank(rank, b.CollectLoot()); Need(exp >= 0 && b.LootMoney >= 0, "negative reward, " + at); foreach (int i in b.Loot.Keys) if (t.Find("Property", i) == null && t.Find("Equip", i) == null && t.Find("Prescription", i) == null) Fail("unknown drop " + i + ", " + at); } else lost++; }
                    foreach (int u in b.Skills.Unknown) unknown.AddOrUpdate(u, 1, (_, c) => c + 1);
                }
                catch (Exception e) { Fail(at + " " + e.GetType().Name + ": " + e.Message + " " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
            }
        });
        Console.WriteLine($"{battles} battles, {turns} turns: {won} won, {lost} lost, {fled} fled, {endless} undecided after 600 turns; ranks {string.Join("/", ranks)}; rows {rows:0.0}s, all {sw.Elapsed.TotalSeconds:0.0}s"); Console.WriteLine("events " + string.Join(" ", Seen.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)));
        foreach (BattleEventKind k in Enum.GetValues(typeof(BattleEventKind))) if (!Seen.ContainsKey(k.ToString())) Console.WriteLine("never seen: " + k); Console.WriteLine("unknown ids " + string.Join(" ", unknown.OrderBy(k => k.Key).Select(k => k.Key + "x" + k.Value))); Console.WriteLine(Bad.Count + " kinds of error"); foreach (var k in Bad.OrderByDescending(k => k.Value).Take(25)) Console.WriteLine($"  {k.Value,6} {k.Key}"); return Bad.IsEmpty ? 0 : 1;
    }

    /// More enemies than there are places, and those who call for help: who waits comes in when a place is free, a call that is made is heard, and the fight is won when nobody is left at all.
    static void VerifyCrowds(CombatTables t)
    {
        var g = new CombatGrowth(t); var told = new System.Text.StringBuilder(); foreach (int id in new[] { 2521, 2701 }) foreach (int size in new[] { 1, 2, 3, 6, 7, 12, 30 })
        {
            int calls = 0, came = 0, fights = 40, with = 0, entered = 0; for (int seed = 0; seed < fights; seed++)
            {
                var r = new Random(seed * 77 + size); var b = new Battle(t, r.Next, new Bag { Money = 1000 }); for (int p = 0; p < 4; p++) { Fighter f = Player(t, g, p, 20); b.Join(f); } for (int i = 0; i < size; i++) b.Enter(Fighter.Monster(t, id)); b.Start(0); int turns = 0, own = 0, summoned = 0, dead = 0, most = 0; string at = $"{size} x {id}: ";
                while (!b.Over && turns < 900)
                {
                    Fighter f = b.Advance(20); foreach (BattleEvent e in b.Events) { if (e.Kind == BattleEventKind.Enter) entered++; } b.Events.Clear(); if (f == null) continue; turns++; int before = b.Foes; most = Math.Max(most, b.Enemies.Count(x => x.Active)); if (b.BeginTurn(f))
                    {
                        if (!f.IsPlayer) b.Decide(f); else { foreach (Fighter q in b.Party) q.Hp = q.MaxHp; if (r.Next(3) == 0) b.Defend(f); else { var e = b.Enemies.Where(x => x.Active).ToList(); if (e.Count > 0) b.Attack(f, e[r.Next(e.Count)]); } }
                    }
                    bool called = false; int heard = 0; foreach (BattleEvent e in b.Events) { if (e.Kind == BattleEventKind.Cast && e.Id is 15023 or 5840 or 5842 && e.Kind == BattleEventKind.Cast) called = true; if (e.Kind == BattleEventKind.Summon) heard++; if (e.Kind == BattleEventKind.Enter) entered++; if (e.Kind == BattleEventKind.Death && !e.Target.IsPlayer) dead++; } b.Events.Clear(); if (called) { calls++; own++; Need(heard > 0, at + "a call was not heard"); Need(id != 2521 || before <= 2, at + "called with too many left"); } summoned += heard; most = Math.Max(most, b.Enemies.Count(x => x.Active)); Need(b.Enemies.Where(x => x.Active).Select(x => x.Place).Distinct().Count() == b.Enemies.Count(x => x.Active), at + "two at one place"); Need(b.Enemies.Where(x => x.Active).All(x => x.Place >= 0 && x.Place < Battle.MaxEnemies), at + "no place");
                }
                Need(b.Over, at + "no end"); Need(most <= Battle.MaxEnemies && most >= Math.Min(size, Battle.MaxEnemies), at + "wrong number at once"); if (b.Won) { Need(b.Foes == 0, at + "won with some left"); Need(b.Enemies.Count(x => !x.Active) >= size + summoned, at + $"some never came"); } came += summoned; if (own > 0) with++;
            }
            told.Append($"  {size}x{id}: {calls} calls in {with}/{fights} fights, {came} came, {entered} moved up;"); if (size <= 3) Need(with > fights / 3, $"{size} x {id} hardly ever call");
        }
        Console.WriteLine("crowds" + told);
    }

    /// What the change lists of OpenPAL4 told about fights: bosses, shapes, sleepers, immunity, the dead, the reserve, and who gets how much.
    static void VerifyAudit(CombatTables t)
    {
        var g = new CombatGrowth(t); Battle Make(Func<int> roll, params int[] monsters) { var b = new Battle(t, roll, new Bag { Money = 100000 }); for (int p = 0; p < 3; p++) b.Join(Player(t, g, p, 60)); foreach (int m in monsters) b.Join(Fighter.Monster(t, m)); foreach (Fighter f in b.All) f.Rage = 100; return b; }
        int boss = t.All("Monster").First(r => r.I("IS_BOSS") > 0).I("MONSTER_ID"), plain = t.All("Monster").First(r => r.I("IS_BOSS") == 0 && r.I("CA_LEVEL") > 0).I("MONSTER_ID");
        for (int roll = 0; roll < 100; roll += 9) { int own = roll; Battle b = Make(() => own, boss); b.BeginTurn(b.Party[0]); b.Flee(b.Party[0]); Need(!b.Fled && !b.Over, "fled from a boss"); }
        { Battle b = Make(() => 0, plain); b.BeginTurn(b.Party[0]); b.Flee(b.Party[0]); Need(b.Fled, "a plain monster lets nobody go"); }
        { Fighter f = Fighter.Monster(t, 2589); Need(f.Boss && f.Passive.Count > 0, "2589 does not know its other shape"); foreach (int id in new[] { 2592, 2603, 2604, 2605, 2606 }) if (t.Find("Monster", id) != null) Need(Fighter.Monster(t, id).Passive.Count > 0, "no shapes: " + id); }
        {
            var r = new Random(3); Battle b = Make(() => r.Next(100), 2589); Fighter f = b.Enemies[0]; int changed = 0; for (int n = 0; n < 40 && f.Id == 2589; n++) { foreach (Fighter p in b.Party) p.Hp = p.MaxHp; if (n == 20) { Need(f.Id == 2589, "2589 changed too early"); f.Hp = (int)(f.MaxHp * 0.35f); } if (b.BeginTurn(f)) b.Decide(f); while (b.Events.Count > 0) if (b.Events.Dequeue().Kind == BattleEventKind.Transform) changed++; } Need(f.Id != 2589 && changed == 1, $"2589 ends as {f.Id} after {changed} changes");
        }
        {
            Battle b = Make(() => 50, plain); Fighter a = b.Party[0], z = b.Party[1]; float[] was = z.Stats.Main.ToArray(); int kept = z.Effects.Count; Fighter d = Player(t, g, 3, 60); b.Replace(z, d, null); b.Replace(d, z, null); Need(z.Effects.Count == kept && z.Stats.Main.SequenceEqual(was), $"the one who came back has {z.Effects.Count} effects instead of {kept}");
            CombatTables.Row bad = t.All("Skill").FirstOrDefault(s => s.I("ID") >= 17006 && s.I("ID") <= 17010 && s.I("EXIST_TIME") != 0); if (bad != null) { b.Skills.Apply(z, bad.I("ID"), b.Enemies[0]); int with = z.Effects.Count; b.Events.Clear(); b.Skills.Apply(z, bad.I("ID"), b.Enemies[0]); Need(z.Effects.Count == with && b.Events.Any(e => e.Kind == BattleEventKind.StatusOff), "a state that is renewed does not end the old one"); }
            z.Hp = 1; b.BeginTurn(b.Enemies[0]); for (int n = 0; n < 200 && z.Hp > 0; n++) { z.Hp = 1; b.Attack(b.Enemies[0], z); if (z.Hp > 0) b.BeginTurn(b.Enemies[0]); } Need(z.Hp > 0 || z.Effects.Count == kept, $"the dead keep {z.Effects.Count} effects instead of {kept}");
        }
        {
            Battle b = Make(() => 50, plain); Fighter a = b.Party[0], down = b.Party[1]; down.Hp = 0; int one = b.Share(1000, a, false); Need(b.Share(1000, down, false) == 0, "the dead learn"); Need(b.Share(1000, null, false) == (int)(1000.0 * t.Formula(30)) && b.Share(1000, a, true) == (int)(1000.0 * t.Formula(31)), "shares of the reserve and of a quick fight"); b.LastBlow = a; Need(b.Share(1000, a, false) > one, "nothing for the last blow");
        }
    }
    static void VerifyFixes(CombatTables t)
    {
        var g = new CombatGrowth(t);
        Battle Make(int roll = 0, int level = 40)
        {
            var bag = new Bag { Money = 100000 };
            bag.Add(3062, 5); // 烟月神镜
            bag.Add(3040, 5); // 毒龙胆
            bag.Add(3035, 5); // 火焰草
            var b = new Battle(t, () => roll, bag);
            b.Join(Player(t, g, 0, level)); // 云天河
            b.Join(Player(t, g, 3, level)); // 慕容紫英
            b.Join(Fighter.Monster(t, 2505)); // 猿猴
            b.Party[0].Rage = 100; b.Party[1].Rage = 100;
            return b;
        }
        // 0. What a spell or a stunt sets off on those it is meant for: its element for everybody, also for the own side; being struck by whom it is meant for, not by its kind. And they never miss.
        {
            Fighter.Effect With(int id, Fighter f) => new Fighter.Effect { Skill = t.Find("Skill", id), Source = f };
            int Told(int row, bool own, int skill) { var b = Make(roll: 100); foreach (Fighter f in b.All) { f.Base[Stat.MaxHp] = 50000; f.Rebuild(); f.Hp = f.MaxHp; f.Mp = f.MaxMp; } Fighter a = b.Party[0], on = own ? b.Party[1] : b.Enemies[0]; a.Magic.Add(row); if (skill != 0) on.Effects.Add(With(skill, on)); b.Events.Clear(); b.Cast(a, t.Find("Magic", row), true, on); /* whoever has fallen to it does nothing more */ return on.Dead ? -1 : b.Events.Count; }
            Need(Told(5001, true, 7696) > Told(5001, true, 0), "water from a friend sets off what waits for water");
            foreach (var r in t.Index("Magic").Values.Where(r => r.I("TARGET") == 2 && r.I("ID") < 5700)) Need(Told(r.I("ID"), false, 0) < 0 || Told(r.I("ID"), false, 7039) > Told(r.I("ID"), false, 0), $"spell {r.I("ID")} of kind {r.I("AI_CMD_TYPE")} counts as being struck"); Need(Told(5001, true, 7039) == Told(5001, true, 0), "a healing spell does not count as being struck");
            int casts = 0; foreach (string table in new[] { "Magic", "Stunt" }) foreach (var r in t.Index(table).Values.Where(r => (r.I("TARGET") == 2 || r.I("TARGET") == 4) && r.I("AI_CMD_TYPE") != 3)) { var b = Make(roll: 999); Fighter a = b.Party[0]; a.Mp = a.MaxMp; b.Bag.Money = 1000000; for (int i = 1; i <= 5; i++) if (r.Has("SCP_ID_" + i) && r.I("SCP_ID_" + i) != 0) b.Bag.Add(r.I("SCP_ID_" + i), 99); if (r.Has("NEED_PROP_ID") && r.I("NEED_PROP_ID") != 0) b.Bag.Add(r.I("NEED_PROP_ID"), 1); b.Events.Clear(); b.Cast(a, r, table == "Magic", b.Enemies[0]); if (b.Events.Any(e => e.Kind == BattleEventKind.Cast)) casts++; Need(!b.Events.Any(e => e.Kind == BattleEventKind.Miss), $"{table} {r.I("ID")} misses"); } Need(casts > 40, "casts tried: " + casts); Console.WriteLine($"  {casts} spells and stunts never miss");
        }
        // 1. 烟月神镜 (Prop 3062 -> S7318, Status[2] == 1): reflects physical attacks back onto attacker, target takes 0 damage
        {
            var b = Make(roll: 500);
            Fighter p = b.Party[0], m = b.Enemies[0];
            p.Base[Stat.Toughness] = 0; m.Base[Stat.MaxHp] = 5000; m.Base[Stat.Physical] = 300; m.Base[Stat.Speed] = 500; m.Base[Stat.Luck] = 500; p.Base.Rate[1] = 0; p.Rebuild(); m.Rebuild(); m.Hp = m.MaxHp;
            b.UseItem(p, 3062, p);
            Need(p.Status[2] == StatusRules.Mirror, "mirror status applied by 3062");
            int pHp = p.Hp, mHp = m.Hp;
            b.Attack(m, p);
            Need(p.Hp == pHp && m.Hp < mHp, $"mirror reflects normal attack: p={pHp}->{p.Hp}, m={mHp}->{m.Hp}");
            int mHp2 = m.Hp;
            b.Skills.Run(7401, m, p); // physical stunt 9117
            Need(p.Hp == pHp && m.Hp < mHp2, $"mirror reflects physical stunt 9117: p={pHp}->{p.Hp}, m={mHp2}->{m.Hp}");
        }
        // 2. 火暖魄 (Magic 5007 -> S7507 -> S7563): adds Extra[2]=35 and boosts normal attack damage
        {
            var b = Make(roll: 500);
            Fighter p = b.Party[0], m = b.Enemies[0];
            float dmgBase = b.Formulas.Normal(p, m, false, false).Main;
            b.Cast(p, t.Find("Magic", 5007), true, p);
            Need(p.Stats.Extra[2] >= 35, "huonuanpo adds fire extra: " + p.Stats.Extra[2]);
            float dmgBuff = b.Formulas.Normal(p, m, false, false).Main;
            Need(dmgBuff > dmgBase + 50, $"huonuanpo increases normal damage: {dmgBase:0} -> {dmgBuff:0}");
        }
        // 3. 9133 trigger enchantment + 9110 extra combo attack (P8070 连击 S7019) & P8088 水之守护 (S7039) & P8160 烛龙之护 (S7066)
        {
            var b = Make(roll: 100); // roll 0.1 < 0.3 triggers 9133
            Fighter p = b.Party[0], m = b.Enemies[0];
            m.Base[Stat.MaxHp] = 50000; m.Rebuild(); m.Hp = 50000;
            p.Passive.Add(7019); p.Passive.Add(7066); p.Effects.Add(new Fighter.Effect { Skill = t.Find("Skill", 7019), Source = p }); p.Effects.Add(new Fighter.Effect { Skill = t.Find("Skill", 7066), Source = p }); p.Rebuild();
            for (int e = 1; e <= 5; e++) Need(p.Stats.Resist[e] >= 0.19f, $"zhulong armor resist[{e}]={p.Stats.Resist[e]}");
            b.Events.Clear(); b.Attack(p, m);
            int attacks = b.Events.Count(ev => ev.Kind == BattleEventKind.Attack && ev.Actor == p);
            Need(attacks >= 2, "combo enchantment 9133->9110 triggers extra attack: count=" + attacks);
        }
        // 4. 猎兽 (Stunt 5500 -> S7400) & 四方肃敛 (Stunt 5520 -> S17023)
        {
            var b = Make(roll: 500);
            Fighter tianhe = b.Party[0], ziying = b.Party[1];
            Need(tianhe.AgainstRace(6) >= 1.49f, "lieshou passive race damage against beast: " + tianhe.AgainstRace(6));
            float fendBefore = ziying.Stats.FendOff;
            b.Cast(ziying, t.Find("Stunt", 5520), false, ziying);
            Need(ziying.Stats.FendOff > fendBefore + 0.01f, $"sifangsulian boosts fendoff: {fendBefore} -> {ziying.Stats.FendOff}");
        }
        // 5. 苏合通窍 (Stunt 5516 -> S7432, Status[5]==1): lethal hit triggers instant full-HP auto-revive
        {
            var b = Make(roll: 500);
            Fighter p = b.Party[0], m = b.Enemies[0];
            b.Skills.Apply(p, 7432, p);
            Need(p.Status[5] == 1, "auto-revive status applied");
            b.ChangeHp(m, p, -999999, false, true);
            Need(!p.Dead && p.Hp == p.MaxHp && p.Status[5] == 0, $"auto-revive full HP: dead={p.Dead} hp={p.Hp}/{p.MaxHp} st5={p.Status[5]}");
        }
        // 6. 五毒统一 + 毒龙胆 (Prop 3040 -> S7242 fn=9134) + 雷毒 (TRIGER 14) + 狂暴 (Physical x2)
        {
            var b = Make(roll: 500);
            Fighter p = b.Party[0], m = b.Enemies[0];
            b.Skills.Apply(p, 17008, m); // 雷毒 (S17008)
            Need(p.Status[0] == 3, "thunder poison syncs Status[0]=3");
            int beforeAtk = p.Hp; b.Attack(p, m);
            Need(p.Hp < beforeAtk, $"thunder poison hurts on attack: {beforeAtk} -> {p.Hp}");
            b.UseItem(p, 3040, p); // 毒龙胆解毒
            Need(p.Status[0] == 0 && !p.Dead, "dulongdan cures S17008 poison without killing");
            b.Skills.Apply(p, 7322, m); // 水毒 (S7322, via P4=39)
            Need(p.Status[0] == 1 && p.Param[2] == 0, "S7322 water poison blocks healing");
            b.UseItem(p, 3035, p); // 火焰草 (9131 17006)
            Need(p.Status[0] == 0, "huoyancao also cures S7322 water poison");
            float physBefore = p.Stats[Stat.Physical];
            b.Skills.Apply(p, 7316, m); // 狂暴
            Need(Math.Abs(p.Stats[Stat.Physical] - physBefore * 2f) < 1f, $"mad doubles physical: {physBefore} -> {p.Stats[Stat.Physical]}");
        }
        // 7. 防御返还50%行动条 + 合击抑制反击
        {
            var b = Make(roll: 10); // low roll: triggers joint & counter
            b.AsksForJoint = true;
            Fighter p0 = b.Party[0], p1 = b.Party[1], m = b.Enemies[0];
            m.Base.Rate[3] = 1f; m.Base[Stat.MaxHp] = 50000; m.Rebuild(); m.Hp = 50000;
            p1.Gauge = CombatFormulas.FullGauge;
            b.Defend(p0);
            Need(Math.Abs(p0.Gauge - CombatFormulas.FullGauge * 0.5f) < 0.01f, "defend refunds 50% gauge: " + p0.Gauge);
            b.Events.Clear(); b.Attack(p0, m);
            BattleEvent offer = b.Events.FirstOrDefault(ev => ev.Kind == BattleEventKind.JointOffer);
            Need(offer != null, "joint offer emitted");
            if (offer != null)
            {
                b.Events.Clear(); b.JointStrike(offer.Actor, offer.Target);
                Need(!b.Events.Any(ev => ev.Kind == BattleEventKind.Counter), "accepted joint suppresses counter");
            }
            // Declining joint allows counter to roll
            b.Events.Clear(); b.Attack(p0, m);
            if (b.Events.Any(ev => ev.Kind == BattleEventKind.JointOffer))
            {
                b.Events.Clear(); b.DeclineJoint();
                Need(b.Events.Any(ev => ev.Kind == BattleEventKind.Counter), "declined joint allows counter");
            }
        }
        // 8. A blow a monster is immune to gives the party no rage, neither by itself nor by what a sword gives for a hit (7017). One that wounds gives both, also when only its element gets through.
        {
            int vain = 0, real = 0; foreach (CombatTables.Row kind in t.All("Monster")) foreach (bool element in new[] { false, true })
            {
                int id = kind.I("MONSTER_ID"); var b = Make(roll: 200); Fighter p = b.Party[0], m = Fighter.Monster(t, id); b.Join(m); m.AddedRage = 0; m.Base[Stat.MaxHp] = 500000; m.Rebuild(); m.Hp = m.MaxHp; p.Effects.Add(new Fighter.Effect { Skill = t.Find("Skill", 7017), Source = p }); if (element) p.Base.Extra[2] = 60; p.Rebuild(); p.Rage = 10; int gain = (int)p.Stats[Stat.RageGain]; b.Events.Clear(); b.Attack(p, m);
                bool hurt = b.Events.Any(e => e.Kind == BattleEventKind.Damage && e.Target == m && e.Id == 0), immune = b.Events.Any(e => e.Kind == BattleEventKind.Immune && e.Target == m); if (immune && !hurt) { vain++; Need(p.Rage == 10, $"{id} is immune and the rage goes 10 -> {p.Rage}"); } else if (hurt && !immune) { real++; Need(p.Rage == 10 + gain + 10, $"{id} is wounded and the rage goes 10 -> {p.Rage}, not by {gain} and 10"); }
            }
            Need(vain >= 11 && real > 100, $"immune {vain}, wounded {real}"); Console.WriteLine($"rage: {vain} blows at the immune, {real} that wound");
        }
        // 9. The fox of the den leaves the root of the errand when it has changed its shape on its own turn, and also when it is felled before that turn comes. The five others vanish with the change.
        foreach (string way in new[] { "changed", "felled at once" })
        {
            var b = Make(roll: 500); b.Enemies.Clear(); Fighter fox = Fighter.Monster(t, 2589); b.Join(fox); for (int i = 0; i < 5; i++) b.Join(Fighter.Monster(t, 2600));
            if (way == "changed") { fox.Hp = fox.MaxHp * 3 / 10; if (b.BeginTurn(fox)) b.EndTurn(fox); Need(fox.Id == 2601 && b.Enemies.Count(f => f.Active) == 1, $"the fox changes: {fox.Id}, {b.Enemies.Count(f => f.Active)} left"); }
            b.Defeat(); int exp = b.CollectLoot(); b.Loot.TryGetValue(3254, out int roots); Need(b.Won && roots == 1 && exp >= 10000, $"the fox {way}: {roots} of 3254, experience {exp}"); Console.WriteLine($"fox {way}: {roots} root, experience {exp}, money {b.LootMoney}");
        }
        Console.WriteLine("VerifyFixes completed");
    }
}
