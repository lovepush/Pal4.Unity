// Runs every recipe and every spell of the point tree by the rules alone. Usage: ResourceTests <gamedata> forge
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pal4.Core;
using Row = Pal4.Core.CombatTables.Row;

static class ForgeTests
{
    sealed class Store : IForgeStore
    {
        public readonly Dictionary<string, int> Flags = new Dictionary<string, int>(); public readonly Dictionary<int, int> Bag = new Dictionary<int, int>(); int _m;
        public int Get(string k, int d) => Flags.TryGetValue(k, out int v) ? v : d; public void Set(string k, int v) => Flags[k] = v; public int Count(int id) => Bag.TryGetValue(id, out int n) ? n : 0;
        public void Add(int id, int n) { n += Count(id); if (n < 0 || n > 99) throw new Exception($"item {id} count {n}"); Bag[id] = n; } public int Money { get => _m; set { if (value < 0) throw new Exception("negative money"); _m = value; } }
    }
    static int _bad, _checks; static void Need(bool ok, string s) { _checks++; if (!ok && ++_bad <= 20) Console.WriteLine("BAD " + s); }
    static float[] All(CombatStats s) => s.Main.Concat(s.Rate).Concat(s.Extra).Concat(s.React).Concat(s.Resist).Concat(s.Element).ToArray();
    public static int Run(string root)
    {
        using var a = new CpkArchive(Directory.GetFiles(root, "database.cpk", SearchOption.AllDirectories)[0]); var t = new CombatTables(new GameDatabase(a.Read(a.ListFiles().First(f => f.EndsWith("Pal4db.db", StringComparison.OrdinalIgnoreCase))))); int[] kinds = new int[3], used = new int[3]; int failed = 0;
        foreach (Row p in t.All("Prescription"))
        {
            int id = p.I("ID"), type = p.I("TYPE"); if (type < 0 || type > 2) { Need(false, "type of " + id); continue; } kinds[type]++; var mats = Forge.Materials(p).ToList(); foreach (var m in mats) Need(t.Find("Property", m.Key) != null || t.Find("Equip", m.Key) != null, $"recipe {id} material {m.Key} unknown");
            Row[] targets = type == 0 ? new Row[] { null } : t.All("Equip").Where(e => Forge.Suits(p, e)).ToArray(); Need(targets.Length > 0, $"recipe {id} fits nothing"); if (type == 0) Need(t.Find("Equip", p.I("PRA_PRODUCT_ID")) != null, $"recipe {id} product unknown"); bool once = false;
            foreach (Row e in targets) for (int roll = 0; roll < 100; roll += 99)
            {
                var s = new Store { Money = 200 }; var f = new Forge(t, s, () => roll); int target = e == null ? 0 : e.I("ID"); Need(f.Check(p, target, true) == ForgeState.NotLearned, "unlearned " + id); s.Set("recipe/" + id, 1); if (e != null) { Need(f.Check(p, target, true) == ForgeState.NoTarget, "absent target " + id); s.Add(target, 2); }
                foreach (var m in mats) s.Add(m.Key, m.Value - 1); ForgeState st = f.Check(p, target, true); Need(st == ForgeState.NoMaterial || type == 1 && st == ForgeState.NoPotential, $"short of material {id}: {st}"); foreach (var m in mats) s.Add(m.Key, 1); st = f.Check(p, target, true); if (st != ForgeState.Ready) { Need(st == ForgeState.NoPotential || st == ForgeState.NoCapacity || st == ForgeState.SameSkill, $"recipe {id} on {target}: {st}"); continue; }
                once = true; int left = f.Potential(target) - p.I("PRA_NEED_POTENTIAL"), result = f.Use(p, target, true, out int piece); Need(s.Money == 200 - Forge.Fee, "fee " + id); foreach (var m in mats) if (m.Key != target && m.Key != piece) Need(s.Count(m.Key) == 0, "materials gone " + id); used[type]++;
                if (type == 0) { Need(result == p.I("PRA_PRODUCT_ID") && s.Count(result) >= 1, "product " + id); continue; } Need(piece >= Forge.First && s.Count(piece) == 1 && s.Count(target) == 1 && f.BaseOf(piece) == target, $"piece of {id}"); float[] was = All(f.Stats(target)), now = All(f.Stats(piece)); Need(now.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), "stats of " + id);
                if (type == 2) { Need(f.Skill(piece) == p.I("PRA_SKILL_ID") && f.Skill(target) == e.I("EA_SKILL_ID"), "skill " + id); Need(was.SequenceEqual(now), "enchanting changed stats " + id); Need(f.Check(p, piece, false) != ForgeState.Ready, "same skill twice " + id); continue; }
                Need(f.Potential(piece) == left && f.Potential(target) == e.I("EA_FORGE_POTENTIAL"), "potential " + id); if (roll >= Forge.Chance(left)) { failed++; Need(result == 0 && was.SequenceEqual(now), "failure changed stats " + id); } else { Need(result == piece, "success " + id); if (p.I("CALC_TYPE") == 0) Need(!was.SequenceEqual(now), "no effect " + id); }
            }
            Need(once, $"recipe {id} can never be used");
        }
        // Pieces that are worn or were strengthened before are material as well.
        foreach (Row p in t.All("Prescription")) if (p.I("TYPE") == 0) foreach (var gear in Forge.Materials(p).Where(m => t.Find("Equip", m.Key) != null))
        {
            for (int mode = 0; mode < 3; mode++)
            {
                var s = new Store { Money = 200 }; var f = new Forge(t, s, () => 0) { Members = () => new[] { 0 } }; int told = 0; f.Changed = who => told++; bool fits = mode != 2; f.Fits = (who, r) => fits; s.Set("recipe/" + p.I("ID"), 1); foreach (var m in Forge.Materials(p)) s.Add(m.Key, m.Value - (m.Key == gear.Key ? 1 : 0));
                string worn = null; foreach (string k in new[] { "wear/0/0", "equip/0/0", "worn/0/0" }) { s.Set(k, gear.Key); if (f.WornPieces().Any()) { worn = k; break; } s.Flags.Remove(k); } if (worn == null) { Need(false, "the key of worn pieces"); return 1; }
                Forge.Spot at = f.WornPieces().First(); Need(f.Have(gear.Key) == gear.Value, $"{p.I("ID")}: counts {f.Have(gear.Key)}"); if (f.Check(p, at, true) != ForgeState.Ready) { Need(false, $"{p.I("ID")} worn: {f.Check(p, at, true)}"); continue; } int made = f.Use(p, at, true, out int piece); Need(made == p.I("PRA_PRODUCT_ID") && told > 0, "product " + p.I("ID")); Need(fits ? s.Get(worn, 0) == made && s.Count(made) == 0 : s.Get(worn, 0) == 0 && s.Count(made) == 1, $"{p.I("ID")}: the product lies wrong, worn {s.Get(worn, 0)}, bag {s.Count(made)}");
            }
        }
        int spells = 0; for (int level = 1; level <= 99; level += 7) for (int seed = 0; seed < 20; seed++)
        {
            var s = new Store(); var m = new MagicTree(t, s); var r = new Random(seed); if (level == 1 && seed == 0) for (int e = 0; e < 5; e++) { Need(m.Of(e).Count == 6, $"element {e} has {m.Of(e).Count} spells"); spells += m.Of(e).Count; }
            for (int n = 0; n < 1500; n++) { Row x = m.Of(r.Next(5))[r.Next(6)]; int before = m.Left(0, level); bool open = m.Open(0, x), knew = m.Knows(0, x), ok = m.Learn(0, level, x); Need(ok == (open && !knew && before >= x.I("NEED_POINT")), "learn rule"); Need(m.Left(0, level) == before - (ok ? x.I("NEED_POINT") : 0) && m.Left(0, level) >= 0, "points"); } Need(m.Left(1, level) == level + 4, "other role's points"); int able = 0; for (int e = 0; e < 5; e++) foreach (Row x in m.Of(e)) if (!m.Knows(0, x) && m.Open(0, x) && m.Left(0, level) >= x.I("NEED_POINT")) able++; Need(able == 0, "could still learn");
        }
        Console.WriteLine($"forge: recipes {kinds[0]}/{kinds[1]}/{kinds[2]} uses {used[0]}/{used[1]}/{used[2]} failed strengthening {failed}, spells {spells}, checks {_checks}, bad {_bad}"); return _bad == 0 ? 0 : 1;
    }
}
