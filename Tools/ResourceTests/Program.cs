// Validates every reader against the player's original data. Usage: ResourceTests <gamedata> [shard i n [.ext]]
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Pal4.Core;

static class Program
{
    static readonly ConcurrentDictionary<string, int> Ok = new ConcurrentDictionary<string, int>(); static readonly ConcurrentQueue<string> Errors = new ConcurrentQueue<string>(), Lost = new ConcurrentQueue<string>();
    static void Check(string kind, string name, Action a) { try { a(); Ok.AddOrUpdate(kind, 1, (_, n) => n + 1); } catch (Exception e) { Errors.Enqueue($"{kind}\t{name}\t{e.GetType().Name}: {e.Message}"); } }
    static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; string root = args[0]; var sw = Stopwatch.StartNew(); var opt = new ParallelOptions { MaxDegreeOfParallelism = 3 };
        // "shard i n" checks every n-th archive (by size) so that independent processes can cover the set together.
        int shard = 0, shards = 1; if (args.Length > 3 && args[1] == "shard") { shard = int.Parse(args[2]); shards = int.Parse(args[3]); } int index = 0;
        if (args.Length > 1 && args[1] == "dump") return Dump(root, args);
        if (args.Length > 2 && args[1] == "package") return PackageTests.Run(args.Length > 3 ? args[3] : null, args[2], Path.GetDirectoryName(Path.GetFullPath(root)));
        if (args.Length > 2 && args[1] == "dialog") return PackageTests.Dialog(args[2]);
        if (args.Length > 2 && args[1] == "packs") return PackTests.Run(args[2], args.Length > 3 ? args[3] : null, args.Length > 4 ? args[4] : null);
        if (args.Length > 1 && args[1] == "font") return FontTests.Run(root, args.Length > 2 ? args[2] : null);
        if (args.Length > 2 && args[1] == "saves") return SaveTests.Run(args[2]);
        if (args.Length > 2 && args[1] == "updates") return UpdateTests.Run(args[2], args.Length > 3 ? args[3] : null);
        if (args.Length > 1 && args[1] == "releases") return ReleaseTests.Run(args.Length > 2 ? args[2] : null);
        if (args.Length > 1 && args[1] == "puzzle") return PuzzleTests.Run();
        if (args.Length > 1 && args[1] == "forge") return ForgeTests.Run(root);
        if (args.Length > 1 && args[1] == "battle") return BattleTests.Run(root, args.Length > 2 ? int.Parse(args[2]) : 1500);
        if (args.Length > 2 && args[1] == "glass") return GlassTests.Run(root, args[2]);
        if (args.Length > 1 && args[1] == "patrol") return PatrolTests.Run(root);
        if (args.Length > 1 && args[1] == "effects") return EffectTests.Run(root);
        if (args.Length > 1 && args[1] == "uv") return UvTests(root);
        if (args.Length > 1 && args[1] == "list") { using var l = new CpkArchive(Path.Combine(root, args[2])); foreach (string f in l.ListFiles().Where(f => args.Length < 4 || f.Contains(args[3], StringComparison.OrdinalIgnoreCase))) Console.WriteLine(f); return 0; }
        foreach (string cpk in Directory.GetFiles(root, "*.cpk", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length))
        {
            if (index++ % shards != shard) continue;
            string shortName = Path.GetFileNameWithoutExtension(cpk).ToLowerInvariant(); if (shortName.StartsWith("video")) { using var v = new CpkArchive(cpk); Ok.AddOrUpdate("archive", 1, (_, n) => n + 1); continue; }
            using var a = new CpkArchive(cpk); Ok.AddOrUpdate("archive", 1, (_, n) => n + 1); var hier = new ConcurrentDictionary<string, int>();
            List<string> files = a.ListFiles().ToList(); int entries = a.Entries.Count(e => !e.IsDir && (e.Flags & 1) != 0 && (e.Flags & 16) == 0); if (files.Count != entries) Errors.Enqueue($"names\t{shortName}\t{files.Count}/{entries}");
            foreach (string f in files) if (!a.Exists(f)) Errors.Enqueue($"path\t{shortName}\t{f}");
            Parallel.ForEach(files, opt, f =>
            {
                string id = shortName + ":" + f, ext = Path.GetExtension(f).ToLowerInvariant(); if (args.Length > 4 && ext != args[4]) return; byte[] b = null; Check("member", id, () => b = a.Read(f)); if (b == null || b.Length == 0) return;
                switch (ext)
                {
                    case ".dff": Check("dff", id, () => { RwClump c = RenderWare.ReadClump(b); if (c.Hierarchy.Length > 0 && !f.Contains("_shadow")) hier[Path.GetDirectoryName(f.Replace('\\', '/')) ?? ""] = c.Hierarchy.Length; }); break;
                    case ".bsp": Check("bsp", id, () => { var w = RenderWare.ReadWorld(b); string dir = f.Substring(0, f.LastIndexOfAny(new[] { '\\', '/' }) + 1); foreach (string t in w.SelectMany(g => g.Parts).Select(p => p.Key.Lightmap).Where(t => t.Length > 0).Distinct()) if (a.Exists(dir + t + ".dds") || a.Exists(dir + t + ".png") || a.Exists(dir + t)) Ok.AddOrUpdate("light map", 1, (_, n) => n + 1); else Lost.Enqueue(id + " -> " + t); foreach (string t in w.SelectMany(g => g.Parts).Select(p => p.Key.Texture).Where(t => t.Length > 0).Distinct()) if (a.Exists(dir + t + ".dds") || a.Exists(dir + t + ".png") || a.Exists(dir + t + ".tga") || a.Exists(dir + t)) Ok.AddOrUpdate("texture", 1, (_, n) => n + 1); else Lost.Enqueue(id + " -> " + t); }); break;
                    case ".anm": Check("anm", id, () => { RwAnimation c = RenderWare.ReadAnimation(b); if (c.Tracks.Count == 0 || c.Duration <= 0) throw new Exception("empty"); foreach (var t in c.Tracks) if (t[0].Time != 0) throw new Exception("track start"); }); break;
                    case ".uva": Check("uva", id, () => { var d = RenderWare.ReadUvAnimDict(b); if (d.Count == 0) throw new Exception("empty uva"); foreach (var kv in d) { RwUvAnim.EvaluateUnity(new[] { kv.Value }, kv.Value.Duration * 0.5f, out float r0x, out float r0y, out float r0z, out float r1x, out float r1y, out float r1z); if (float.IsNaN(r0x) || float.IsNaN(r0y) || float.IsNaN(r0z) || float.IsNaN(r1x) || float.IsNaN(r1y) || float.IsNaN(r1z)) throw new Exception("NaN uv"); } }); break;
                    case ".gob": Check("gob", id, () => SceneData.Objects(b)); break;
                    case ".npc": Check("npc", id, () => SceneData.Npcs(b)); break;
                    case ".mst": Check("mst", id, () => SceneData.Monsters(b)); break;
                    case ".pwy": Check("pwy", id, () => SceneData.Paths(b)); break;
                    case ".evf": Check("evf", id, () => SceneData.Events(b)); break;
                    case ".cam": Check("cam", id, () => SceneData.Cameras(b)); break;
                    case ".csb": Check("csb", id, () => { var m = new CsbModule(b); foreach (CsbFunction fn in m.Functions) foreach (CsbInstruction i in fn.Code) if (i.Op == 97 && !GameFunctions.All.ContainsKey(-(int)(uint)i.Operand) && !Builtin(-(int)(uint)i.Operand)) throw new Exception("unknown service " + -(int)(uint)i.Operand); }); break;
                    case ".db" when !f.EndsWith("Thumbs.db", StringComparison.OrdinalIgnoreCase): Check("db", id, () => new GameDatabase(b)); break;
                }
            });
        }
        // The opening must run from NewGame through the first scene initializer with services that never block.
        if (shard == 0 && args.Length < 5) using (var s = new CpkArchive(Path.Combine(root, "script.cpk"))) Check("vm", "all entries", () => RunScripts(s, opt));
        foreach (var k in Ok.OrderBy(k => k.Key)) Console.WriteLine($"{k.Key,-10}{k.Value,8} ok"); Console.WriteLine($"{Errors.Count} errors, {sw.Elapsed.TotalSeconds:0.0}s");
        Console.WriteLine($"{Lost.Count} pictures named by a scene but not in its folder"); foreach (string e in Lost.Take(12)) Console.WriteLine("  " + e);
        foreach (var g in Errors.GroupBy(e => e.Split('\t')[0])) { Console.WriteLine($"-- {g.Key}: {g.Count()}"); foreach (string e in g.Take(8)) Console.WriteLine("  " + e); }
        return Errors.IsEmpty ? 0 : 1;
    }
    static int UvTests(string root)
    {
        int uvaFiles = 0, anims = 0, matchedMats = 0, errors = 0;
        foreach (string cpk in Directory.GetFiles(root, "*.cpk", SearchOption.AllDirectories))
        {
            if (Path.GetFileNameWithoutExtension(cpk).StartsWith("video", StringComparison.OrdinalIgnoreCase)) continue;
            using var a = new CpkArchive(cpk);
            foreach (string f in a.ListFiles().Where(x => x.EndsWith(".uva", StringComparison.OrdinalIgnoreCase)))
            {
                uvaFiles++;
                try
                {
                    var dict = RenderWare.ReadUvAnimDict(a.Read(f));
                    if (dict.Count == 0) throw new Exception("empty dict");
                    anims += dict.Count;
                    foreach (var anim in dict.Values)
                        foreach (float frac in new[] { 0f, 0.25f, 0.5f, 1f, 1.75f })
                        {
                            RwUvAnim.EvaluateUnity(new[] { anim }, anim.Duration * frac, out float r0x, out float r0y, out float r0z, out float r1x, out float r1y, out float r1z);
                            if (float.IsNaN(r0x) || float.IsNaN(r0y) || float.IsNaN(r0z) || float.IsNaN(r1x) || float.IsNaN(r1y) || float.IsNaN(r1z)) throw new Exception("NaN");
                        }
                    string dff = Path.ChangeExtension(f, ".dff"), bsp = Path.ChangeExtension(f, ".bsp");
                    if (a.Exists(dff))
                    {
                        RwClump c = RenderWare.ReadClump(a.Read(dff));
                        foreach (var m in c.Geometries.SelectMany(g => g.Parts).Select(p => p.Key).Distinct())
                            foreach (string an in m.UvAnims) if (dict.ContainsKey(an)) matchedMats++;
                    }
                    else if (a.Exists(bsp))
                    {
                        var w = RenderWare.ReadWorld(a.Read(bsp));
                        foreach (var m in w.SelectMany(g => g.Parts).Select(p => p.Key).Distinct())
                            foreach (string an in m.UvAnims) if (dict.ContainsKey(an)) matchedMats++;
                    }
                }
                catch (Exception e) { errors++; Console.WriteLine($"ERR {Path.GetFileName(cpk)}:{f} -> {e.Message}"); }
            }
        }
        Console.WriteLine($"UV tests: {uvaFiles} uva files, {anims} anims, {matchedMats} matched materials, {errors} errors");
        return errors == 0 && uvaFiles >= 70 && matchedMats > 0 ? 0 : 1;
    }
    static bool Builtin(int id) => id == 14 || id >= 17 && id <= 19 || id == 26 || id >= 34 && id <= 37 || id == 48;
    sealed class NullHost : IScriptHost { public int Calls; public Action<ScriptArgs> Log; public object Invoke(ScriptArgs c, out Func<bool> wait) { wait = null; Calls++; Log?.Invoke(c); GameFunction g = GameFunctions.All[c.Id]; return g.Result == 'i' ? 1 : g.Result == 'b' ? true : g.Result == 'f' ? 0f : g.Result == 's' ? "" : (object)null; } }
    static void RunScripts(CpkArchive s, ParallelOptions opt)
    {
        int done = 0, calls = 0, endless = 0;
        Parallel.ForEach(s.ListFiles().Where(f => f.EndsWith(".csb", StringComparison.OrdinalIgnoreCase)), opt, f =>
        {
            var m = new CsbModule(s.Read(f)); foreach (CsbFunction fn in m.Functions.Where(x => x.ParameterCount == 0)) try { var h = new NullHost(); var c = new ScriptContext(new ModuleState(m), fn.Name, new int[64], h); int n = 0; while (!c.Finished && n++ < 5) c.Run(20000); if (c.Finished) Interlocked.Increment(ref done); else Interlocked.Increment(ref endless); Interlocked.Add(ref calls, h.Calls); } catch (Exception e) { Errors.Enqueue($"run\t{f}!{fn.Name}\t{e.Message}"); }
        });
        Console.WriteLine($"script entries finished {done}, still looping {endless}, service calls {calls}");
    }
    static XmlNode Find(XmlNode n, string name) { if (n.Name == name) return n; foreach (XmlNode c in n.Children) { XmlNode r = Find(c, name); if (r != null) return r; } return null; }
    static void Show(XmlNode n, int d) { Console.WriteLine(new string(' ', d * 2) + n.Name + " " + string.Join(" ", n.Attributes.Select(k => k.Key.Replace("Attr_", "") + "=" + (k.Value is byte[] b ? "bytes" + b.Length : k.Value)))); foreach (XmlNode c in n.Children) Show(c, d + 1); }
    static int Dump(string root, string[] a)
    {
        using var c = new CpkArchive(Path.Combine(root, a[2]));
        if (a[3] == "run") { var m = new CsbModule(c.Read(a[4])); var h = new NullHost { Log = x => Console.WriteLine($"{x.Id} {GameFunctions.All[x.Id].Name}({string.Join(", ", x.Values)})") }; var g = new int[64]; if (a.Length > 6) g[0] = int.Parse(a[6]); var ctx = new ScriptContext(new ModuleState(m), a[5], g, h); ctx.Run(); Console.WriteLine($"finished={ctx.Finished} progress={g[0]}"); }
        else if (a[3] == "db") { var d = new GameDatabase(c.Read(a[4])); foreach (var t in d.Tables.Values) if (a.Length < 6) Console.WriteLine($"{t.Name} {t.Rows.Count}: {string.Join(",", t.Fields.Take(14))}"); else if (t.Name == a[5]) { int[] at = a.Length > 6 ? a[6].Split((char)44).Select(n => t.Fields.ToList().FindIndex(f => f.Equals(n, StringComparison.OrdinalIgnoreCase))).Where(n => n >= 0).ToArray() : null; if (at == null) Console.WriteLine(string.Join(" | ", t.Fields)); foreach (var r in t.Rows) Console.WriteLine(string.Join(" | ", at == null ? r : at.Select(n => r[n]))); } }
        else if (a[3] == "services") { var n = new SortedDictionary<int, int>(); foreach (string f in c.ListFiles().Where(f => f.EndsWith(".csb"))) foreach (var fn in new CsbModule(c.Read(f)).Functions) foreach (var i in fn.Code) if (i.Op == 97) { int id = -(int)(uint)i.Operand; n[id] = n.TryGetValue(id, out int k) ? k + 1 : 1; } foreach (var k in n.OrderByDescending(k => k.Value)) if (GameFunctions.All.TryGetValue(k.Key, out var g)) Console.WriteLine($"{k.Value} {g.Id} {g.Name} {g.Result} {string.Concat(g.Args.Select(x => "ibfds"[(int)x]))}"); }
        else if (a[3] == "calls") { var n = new SortedDictionary<string, int>(); foreach (string f in c.ListFiles().Where(f => f.EndsWith(".csb"))) { var m = new CsbModule(c.Read(f)); foreach (CsbFunction fn in m.Functions.Where(x => x.ParameterCount == 0)) foreach (int answer in new[] { 0, 1 }) try { var last = new List<string>(); var h = new NullHost { Log = x => { string k = GameFunctions.All[x.Id].Name; if (System.Text.RegularExpressions.Regex.IsMatch(k, a[4])) { string t = $"{f}!{fn.Name} {k}({string.Join(", ", x.Values)})"; n[t] = n.TryGetValue(t, out int q) ? q + 1 : 1; } } }; var ctx = new ScriptContext(new ModuleState(m), fn.Name, new int[64], h); for (int i = 0; i < 3 && !ctx.Finished; i++) ctx.Run(20000); } catch (Exception) { } } foreach (string k in n.Keys) Console.WriteLine(k); }
        else if (a[3] == "mst") foreach (var n in SceneData.Monsters(c.Read(a[4]))) { Console.WriteLine($"{n.Name} res={n.Resource} pos={n.Position} rot={n.Rotation} fields={string.Join(",", n.Fields)} floats={string.Join(",", n.Fields.Select(v => BitConverter.ToSingle(BitConverter.GetBytes(v), 0)))} ids={string.Join(",", n.Values)}"); if (a.Length > 5) { Show(n.Behavior, 1); Show(n.Cache, 1); } }
        else if (a[3] == "usable") { foreach (string f in c.ListFiles().Where(f => f.EndsWith(".gob", StringComparison.OrdinalIgnoreCase))) foreach (var n in SceneData.Objects(c.Read(f))) if (n.Type != 3 && n.Type != 6) { XmlNode e = n.Config; string T(string k) => e.Attributes.ContainsKey(k) ? e.Float(k).ToString() : "-"; Console.WriteLine($"{Path.GetDirectoryName(f.Replace('\\', '/'))} {n.Type} {n.Name} {n.Model} flags={string.Join(",", n.Flags.Take(3))} range={BitConverter.ToSingle(BitConverter.GetBytes(n.Flags[3]), 0):0} num={T("PAL4-GameObject-object-research-num")} store={T("PAL4-GameObject-object-store")} away={T("PAL4-GameObject-object-auto-disappear")} high={T("PAL4_GameObject-object-height-limit")} hint={T("PAL4-GameObject-object-hint")} script={n.Script}"); } }
        else if (a[3] == "npc") foreach (var n in SceneData.Npcs(c.Read(a[4]))) Console.WriteLine($"{n.Name} res={n.Resource} script={n.Script} pos={n.Position} rot={n.Rotation} flags={string.Join(",", n.Flags)} act={n.DefaultAction}");
        else if (a[3] == "gob") foreach (var n in SceneData.Objects(c.Read(a[4]))) Console.WriteLine($"{n.Type} {n.Name} dir={n.Directory} model={n.Model} var={n.Variant} script={n.Script} pos={n.Position} rot={n.Rotation} flags={string.Join(",", n.Flags)}");
        else if (a[3] == "flat") foreach (string f in c.ListFiles().Where(f => f.EndsWith(".evf", StringComparison.OrdinalIgnoreCase))) foreach (var n in SceneData.Events(c.Read(f))) { if (n.Clump == null) { Console.WriteLine($"none type{n.Type} {f} {n.Name}"); continue; } var w = n.Clump.WorldFrames(); var ys = n.Clump.Atomics.SelectMany(t => n.Clump.Geometries[t.Geometry].Positions.Select(q => w[t.Frame].Point(q).Y)).DefaultIfEmpty(0).ToList(); float h = ys.Max() - ys.Min(); Console.WriteLine($"{(h < 25 ? "flat" : "tall")} type{n.Type} shape{n.Shape} {f} {n.Name} {h:0} script={n.Script}"); }
        else if (a[3] == "pictures") foreach (string f in c.ListFiles().Where(f => f.EndsWith(".eft", StringComparison.OrdinalIgnoreCase))) try { var l = new SortedSet<string>(); void Go(XmlNode n) { foreach (var x in n.Attributes) if (x.Value is string t && t.Length > 0 && x.Key.EndsWith("_Texture")) l.Add(t); foreach (XmlNode q in n.Children) Go(q); } Go(XmlNode.Document(new ByteReader(c.Read(f)))); Console.WriteLine($"{Path.GetFileNameWithoutExtension(f.Replace('\\', '/'))}: {string.Join(" ", l)}"); } catch (Exception e) { Console.WriteLine(f + " " + e.Message); }
        else if (a[3] == "anchors") { var n = new SortedDictionary<string, SortedSet<string>>(); foreach (string f in c.ListFiles().Where(f => f.EndsWith(".gob", StringComparison.OrdinalIgnoreCase))) try { foreach (var o in SceneData.Objects(c.Read(f))) if (o.Type == 8) { XmlNode e = Find(o.Config, "PAL4_GameObject-effect"); string k = e == null ? "" : e.Text("PAL4_GameObject-effect-name"); if (!n.TryGetValue(k, out var l)) n[k] = l = new SortedSet<string>(); l.Add(Path.GetDirectoryName(f.Replace('\\', '/')) ?? f); } } catch (Exception) { } foreach (var k in n) Console.WriteLine($"{k.Key} {k.Value.Count}: {string.Join(" ", k.Value)}"); }
        else if (a[3] == "water") foreach (string f in c.ListFiles().Where(f => f.EndsWith("_water.dff", StringComparison.OrdinalIgnoreCase))) { var m = RenderWare.ReadClump(c.Read(f)); var w = m.WorldFrames(); double flat = 0, all = 0, up = 0; var ys = new List<float>(); foreach (var t in m.Atomics) { var g = m.Geometries[t.Geometry]; foreach (var q in g.Parts) for (int i = 0; i + 2 < q.Value.Count; i += 3) { Vec3 A = w[t.Frame].Point(g.Positions[q.Value[i]]), B = w[t.Frame].Point(g.Positions[q.Value[i + 1]]), C = w[t.Frame].Point(g.Positions[q.Value[i + 2]]); double x1 = B.X - A.X, y1 = B.Y - A.Y, z1 = B.Z - A.Z, x2 = C.X - A.X, y2 = C.Y - A.Y, z2 = C.Z - A.Z, nx = y1 * z2 - z1 * y2, ny = z1 * x2 - x1 * z2, nz = x1 * y2 - y1 * x2, l = Math.Sqrt(nx * nx + ny * ny + nz * nz); all += l; if (Math.Abs(ny) > 0.97 * l) { flat += l; ys.Add(A.Y); } if (ny > 0) up += l; } } Console.WriteLine($"{f} area={all / 2:0} flat={flat / Math.Max(1, all):0.00} up={up / Math.Max(1, all):0.00} y={(ys.Count == 0 ? 0 : ys.Min()):0}..{(ys.Count == 0 ? 0 : ys.Max()):0} tex={string.Join(",", m.Geometries.SelectMany(g => g.Parts).Select(q => q.Key.Texture + (q.Key.Lightmap.Length > 0 ? "+L" : "") + "/" + q.Key.Color.ToString("x8")).Distinct().Take(6))} sky={c.Exists(f.Replace("_water", "_sky"))}"); }
        else if (a[3] == "evf") foreach (var n in SceneData.Events(c.Read(a[4]))) Console.WriteLine($"type{n.Type} shape{n.Shape} {n.Name} fx={n.Effect} -> {n.World}/{n.Scene} script={n.Script} pts={n.Points.Count} clump={(n.Clump == null ? 0 : n.Clump.Geometries.Sum(g => g.TriangleCount))}");
        else if (a[3] == "cam") foreach (var n in SceneData.Cameras(c.Read(a[4]))) Console.WriteLine($"{n.Name} look={n.LookAt} p={n.Pitch} y={n.Yaw} r={n.Roll} d={n.Distance} t={n.Duration} turn={n.Turn} eyeAnch={n.EyeAnchored} mode={n.Mode} eye={(n.HasEye ? n.ExtendEye + " " + n.ExtendLookAt : "-")}");
        else if (a[3] == "xml") Show(XmlNode.Document(new ByteReader(c.Read(a[4]))), 0);
        else if (a[3] == "effects") { var n = new Dictionary<string, int>(); int bad = 0; foreach (string f in c.ListFiles().Where(f => f.EndsWith(".eft"))) try { XmlNode x = XmlNode.Document(new ByteReader(c.Read(f))); foreach (string part in new[] { "TaskParamList", "OxnList" }) { XmlNode p = Find(x, part); if (p != null) foreach (XmlNode o in p.Children) { string k = part + "/" + o.Name; n[k] = n.TryGetValue(k, out int v) ? v + 1 : 1; } } } catch (Exception) { bad++; } foreach (var k in n.OrderByDescending(k => k.Value)) Console.WriteLine($"{k.Value} {k.Key}"); Console.WriteLine("bad " + bad); }
        else if (a[3] == "savers") foreach (string f in c.ListFiles().Where(f => f.EndsWith(".gob", StringComparison.OrdinalIgnoreCase))) try { foreach (var o in SceneData.Objects(c.Read(f))) if (o.Type == 8) { XmlNode e = Find(o.Config, "PAL4_GameObject-effect"); if (e == null || (int)e.Float("PAL4_GameObject-effect-saver") == 0) continue; Console.WriteLine($"{Path.GetDirectoryName(f.Replace('\\', '/'))} {o.Name} fx={e.Text("PAL4_GameObject-effect-name")} script={o.Script} dir={o.Directory} model={o.Model} pos={o.Position} flags={string.Join(",", o.Flags)}"); } } catch (Exception e) { Console.WriteLine(f + " " + e.Message); }
        else if (a[3] == "marks") foreach (string f in c.ListFiles().Where(f => f.EndsWith(".amf", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f)) try { var l = ActionEvents.Read(c.Read(f)); string d = Path.ChangeExtension(f, ".amd"), k = Path.ChangeExtension(f, ".anm"); var x = c.Exists(d) ? ActionEvents.Details(c.Read(d)) : null; float end = c.Exists(k) ? RenderWare.ReadAnimation(c.Read(k)).Duration : -1; Console.WriteLine($"{f} {end:0.00}: {string.Join(" ", l.Select(e => e.Name + "@" + e.Time.ToString("0.00")))}" + (x == null ? "" : " | " + string.Join("; ", x.Select(q => q.Key + "{" + string.Join(",", q.Value.Select(v => v.Key + "=" + v.Value)) + "}")))); } catch (Exception e) { Console.WriteLine(f + " BAD " + e.Message); }
        else if (a[3] == "messages") foreach (string f in c.ListFiles().Where(f => f.EndsWith(".eft", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f)) try { var l = new List<string>(); void Go(XmlNode n, int d) { if (n.Name == "OxnList") d++; if (n.Name == "MessageTask") l.Add(n.Text("Attr_Task_Message_What") + "@" + n.Float("Attr_Task_Wait_Time").ToString("0.00") + (d > 0 ? "^" + d : "")); foreach (XmlNode q in n.Children) Go(q, d); } Go(XmlNode.Document(new ByteReader(c.Read(f))), 0); if (l.Count > 0) Console.WriteLine($"{Path.GetFileNameWithoutExtension(f.Replace('\\', '/'))}: {string.Join(" ", l)}"); } catch (Exception e) { Console.WriteLine(f + " BAD " + e.Message); }
        else if (a[3] == "anm") { RwAnimation m = RenderWare.ReadAnimation(c.Read(a[4])); Console.WriteLine($"{m.Tracks.Count} bones, {m.Duration:0.00} s"); for (int i = 0; i < m.Tracks.Count; i++) { var t = m.Tracks[i]; string R(Func<AnimKey, float> f) => $"{t.Min(f):0.0}..{t.Max(f):0.0}"; if (a.Length > 5 || t.Max(k => k.Pos.Y) - t.Min(k => k.Pos.Y) > 1 || t.Max(k => k.Pos.Z) - t.Min(k => k.Pos.Z) > 1 || t.Max(k => k.Pos.X) - t.Min(k => k.Pos.X) > 1) Console.WriteLine($"{i}: {t.Count} keys, x {R(k => k.Pos.X)}, y {R(k => k.Pos.Y)}, z {R(k => k.Pos.Z)}"); } }
        else if (a[3] == "raw") File.WriteAllBytes(a[5], c.Read(a[4]));
        else if (a[3] == "hex") { byte[] b = c.Read(a[4]); Console.WriteLine(b.Length + " " + BitConverter.ToString(b, 0, Math.Min(b.Length, 400))); }
        return 0;
    }
}
