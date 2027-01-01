// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Plans the way through the story: runs the scripts of a place without the game, to see which of them leads on.

using System;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// What somebody can do in a place: step into an area, talk, use a thing, run into a monster. Picks are the answers to the questions that come up.
    public sealed class Deal { public char Kind; public string Name = "", Script = "", Place = ""; public List<int> Picks = new List<int>(); public Vec3 At; public override string ToString() => $"{Place} {Kind}:{Name}={Script}{(Picks.Count > 0 ? " [" + string.Join(",", Picks) + "]" : "")}"; }

    /// The files of a place, without its models.
    public sealed class PlaceFiles
    {
        public List<SceneNpc> Npcs = new List<SceneNpc>(); public List<SceneObject> Objects = new List<SceneObject>(); public List<SceneEvent> Events = new List<SceneEvent>(); public List<SceneMonster> Monsters = new List<SceneMonster>(); static readonly Dictionary<string, PlaceFiles> Known = new Dictionary<string, PlaceFiles>(StringComparer.OrdinalIgnoreCase);
        public static PlaceFiles Of(string world, string variant)
        {
            string k = world + "/" + variant; if (Known.TryGetValue(k, out PlaceFiles f)) return f; f = Known[k] = new PlaceFiles(); byte[] Get(string n) => GameData.Read("scenedata.cpk", $"{world}\\{variant}\\{n}"); byte[] b;
            if ((b = Get("npcInfo.npc")) != null) f.Npcs = SceneData.Npcs(b); if ((b = Get("GameObjs.gob")) != null) f.Objects = SceneData.Objects(b); if ((b = Get(variant + ".evf")) != null) f.Events = SceneData.Events(b); if ((b = Get("mstInfo.mst")) != null) f.Monsters = SceneData.Monsters(b); return f;
        }
        public static IEnumerable<XmlNode> All(XmlNode n) { yield return n; foreach (XmlNode c in n.Children) foreach (XmlNode x in All(c)) yield return x; }
    }

    /// One state of the story as the planner sees it.
    public sealed class Outlook
    {
        public int[] Shared = new int[64]; public string World = "", Scene = "", Variant = "", Arrival = ""; /* where the leader was put down last, if that is known */ public Vec3? Lands; public bool Put; public Dictionary<string, bool> Seen = new Dictionary<string, bool>(), Kept = new Dictionary<string, bool>(); public Dictionary<int, int> Bag = new Dictionary<int, int>(); public int Money; public Vec3? To; public Outlook From; public Deal By; public int Depth; public bool Over; public string Place => World + "/" + Variant;
        public Outlook Copy() => new Outlook { Shared = (int[])Shared.Clone(), World = World, Scene = Scene, Variant = Variant, Arrival = Arrival, Lands = Lands, Seen = new Dictionary<string, bool>(Seen), Kept = new Dictionary<string, bool>(Kept), Bag = new Dictionary<int, int>(Bag), Money = Money };
        public string Key() => Place + "|" + Arrival + "|" + string.Join(",", Shared.Where((v, i) => i > 0)) + "|" + Shared[0] + "|" + string.Join(",", Seen.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + (x.Value ? 1 : 0))) + "|" + string.Join(",", Bag.Where(x => x.Value != 0).OrderBy(x => x.Key).Select(x => x.Key + "x" + x.Value));
        public List<Deal> Way() { var l = new List<Deal>(); for (Outlook o = this; o.By != null; o = o.From) l.Insert(0, o.By); return l; }
        public List<Outlook> States() { var l = new List<Outlook>(); for (Outlook o = this; o != null; o = o.From) l.Insert(0, o); return l; }
    }

    /// Stands in for the game while a script is tried out. Questions are answered from a list; what was asked is kept, so that every answer can be tried.
    public sealed class DryHost : IScriptHost
    {
        readonly Main _g; public readonly Outlook O; readonly List<int> _answers; public readonly List<(int count, bool shown)> Asked = new List<(int, bool)>(); public readonly List<int> Given = new List<int>(), Took = new List<int>(); int _items, _last, _result, _nest; readonly List<string> _timers = new List<string>(); readonly HashSet<string> _touched = new HashSet<string>(); /* he is where he was put down last, not where he stands in the game now */ public static bool Stands; public bool Moves, Loads; public Vec3 To; public Vec3? Lands; public string Error;
        public DryHost(Main g, Outlook o, List<int> answers) { _g = g; O = o; _answers = answers; }
        int Ask(int count, bool shown, int fallback = 0) { if (count <= 1) { if (shown) Given.Add(0); if (shown) return 0; return 0; } int k = Asked.Count, v = k < _answers.Count ? _answers[k] : k >= 7 ? count - 1 : fallback; if (k >= 60) throw new ScriptException("asks again and again"); Asked.Add((k >= 7 ? 1 : count, shown)); Took.Add(v); if (shown) Given.Add(v); return v; }
        public void Run(string world, string entry)
        {
            if (string.IsNullOrEmpty(entry) || _nest > 12) return; ModuleState real = _g.Scripts.Module(world); if (real == null || real.Module.Find(entry) == null) return; _nest++;
            try { var m = new ModuleState(real.Module); if (real.Ready) { m.Ready = true; Array.Copy(real.Globals, m.Globals, m.Globals.Length); } var c = new ScriptContext(m, entry, O.Shared, this); for (int i = 0; i < 40 && !c.Finished && !O.Over; i++) c.Run(20000); if (!c.Finished && !O.Over) Error = entry + " does not end"; } catch (ScriptException e) { Error = entry + ": " + e.Message; } _nest--;
        }
        /// A thing is touched: its script, and the scripts, switches and other things that its steps name.
        public void Touch(string name)
        {
            if (!_touched.Add(name + O.Place)) return; SceneObject o = PlaceFiles.Of(O.World, O.Variant).Objects.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); if (o == null) return; string world = O.World; Run(world, o.Script); if (o.World(O, world)) return;
            foreach (XmlNode x in PlaceFiles.All(o.Config)) { string S(string k) { string s = x.Text("PAL4_GOMTask_" + k); return s.Length > 0 ? s : x.Text("CSTR_GOMTask_" + k); } float F(string k) => x.Attributes.ContainsKey("PAL4_GOMTask_" + k) ? x.Float("PAL4_GOMTask_" + k) : x.Float("CSTR_GOMTask_" + k); if (!x.Attributes.ContainsKey("PAL4_GOMTask_type") && !x.Attributes.ContainsKey("CSTR_GOMTask_type")) continue; switch ((int)F("type")) { case 2: Run(world, S("script_func")); break; case 15: Show("object", S("active_object_name"), F("active_object_ctrl") != 0); break; case 17: Touch(S("touch_other_name")); break; case 7: case 8: { int id = (int)F("getitem_id"); if (id > 0) Bag(id, Math.Max(1, (int)F("getitem_num"))); break; } } if (O.World != world) return; }
        }
        public void Bag(int id, int n) { O.Bag.TryGetValue(id, out int k); O.Bag[id] = k + n; } int Has(int id) { O.Bag.TryGetValue(id, out int k); return _g.State.Count(id) + k; }
        void Show(string kind, string n, bool on) { string k = (kind + "/" + n).ToLowerInvariant(); O.Seen[k] = on; if (kind == "object" || kind == "monster") O.Kept[(O.Place + "/" + k).ToLowerInvariant()] = on; }
        public void Arrive(string world, string scene, string variant) { Lands = null; O.World = world; O.Scene = scene; O.Variant = string.IsNullOrEmpty(variant) ? scene : variant; O.Seen.Clear(); O.Arrival = "?"; string p = (O.Place + "/").ToLowerInvariant(); foreach (var x in O.Kept) if (x.Key.StartsWith(p)) O.Seen[x.Key.Substring(p.Length)] = x.Value; Loads = true; Run(world, $"{world}_{O.Variant}_init"); }
        public void Timers() { for (int i = 0; i < _timers.Count && i < 6 && !O.Over; i++) Run(O.World, _timers[i]); _timers.Clear(); }
        public static string Around(Vec3 p) => $"{Math.Round(p.X / 120)},{Math.Round(p.Z / 120)}";

        public object Invoke(ScriptArgs c, out Func<bool> wait)
        {
            wait = null; if (O.Over) return null; string n = GameFunctions.All[c.Id].Name; switch (n)
            {
                case "giArenaLoad": Arrive(c.S(0), c.S(1), c.S(2)); return null; case "giGotoLogo": case "giPlayMovieFinal": O.Over = true; return null;
                case "giPlayerCurrentSetPos": case "giPlayerCurrentWalkTo": Lands = To = new Vec3(c.F(0), c.F(1), c.F(2)); Moves = true; O.Arrival = Around(To); return null; case "giPlayerCurrentMovment": Lands = To = new Vec3(c.F(1), c.F(2), c.F(3)); Moves = true; O.Arrival = Around(To); return null;
                case "giSetNpcVisible": Show("npc", c.S(0), c.B(1)); return null; case "giNpcBlendIn": Show("npc", c.S(0), true); return null; case "giNpcBlendOut": Show("npc", c.S(0), false); return null; case "giSetObjectVisible": Show("object", c.S(0), c.B(1)); return null; case "giOBJBlendIn": Show("object", c.S(0), true); return null; case "giOBJBlendOut": Show("object", c.S(0), false); return null; case "giGameObjectSetResearch": Show("research", c.S(0), c.B(1)); return null; case "giEventVolumeVisible": Show("event", c.S(0), c.B(1)); return null; case "giMonsterSetHide": case "giMonsterSetVisible": Show("monster", c.S(0), c.B(1)); return null; case "giMSTBlendIn": Show("monster", c.S(0), true); return null; case "giMSTBlendOut": Show("monster", c.S(0), false); return null;
                case "giGetVisibleObject": return Visible(O, "object", c.S(0)); case "giGetVisibleMonster": return Visible(O, "monster", c.S(0)); case "giGOMTouch": Touch(c.S(0)); return null;
                case "giTimeScript": _timers.Add(c.S(1)); return null; case "giTimeScriptTerminate": _timers.Clear(); return null;
                case "giSelectDialogAddItem": _items++; return null; case "giShowSelectDialog": _last = Ask(_items, true); _items = 0; return null; case "giSelectDialogGetLastSelect": return _last; case "giShowQuestDialog": case "giShowInnDialog": case "giShowCommonDialogInSelectMode": _result = Ask(2, true) == 0 ? 1 : 0; return null; case "giShowCommonDialog": Ask(1, true); return null; case "giCommonDialogGetLastSelect": case "giGetQuestDialogResult": case "giGetInnDialogResult": return _result;
                case "giGetRandnum": return Scripts.Draw(c.I(0), c.I(1), w => Ask(Math.Min(4, w), false)); case "giCheckMagicMastered": return Ask(2, false) == 0;
                case "giGetMoney": return O.Money; case "giAddMoney": O.Money += c.I(0); return null; case "giPayMoney": O.Money -= c.I(0); return null; case "giCheckPackProperty": return Has(c.I(0)) >= Math.Max(1, c.I(1)); case "giGetPropertyNumb": return Has(c.I(0)); case "giCheckEquipInInventory": return Has(c.I(0)) > 0; case "giAddProperty": Bag(c.I(0), c.I(1)); return null; case "giDelProperty": Bag(c.I(0), -c.I(1)); return null; case "giAddEquipment": Bag(c.I(0), 1); return null; case "giRemoveEquipment": Bag(c.I(0), -1); return null;
                case "giGetPuzzleGameResult": return 1; case "giGetPalTestResult": return QuizWindow.Passed(c.I(0)) ? 1 : 0; case "giIsNightTime": return O.Variant.EndsWith("y", StringComparison.OrdinalIgnoreCase); case "giPlayerGetLeader": return _g.State.Leader; case "giUiTimerGetSaveData": return 100; case "giCameraGetPitch": return 30f; case "giPlayerCurrentGetPosX": if (Stands && O.Lands.HasValue) return O.Lands.Value.X; return _g.Player == null ? 0f : -_g.Player.transform.position.x; case "giPlayerCurrentGetPosY": if (Stands && O.Lands.HasValue) return O.Lands.Value.Y; return _g.Player == null ? 0f : _g.Player.transform.position.y; case "giPlayerCurrentGetPosZ": if (Stands && O.Lands.HasValue) return O.Lands.Value.Z; return _g.Player == null ? 0f : _g.Player.transform.position.z;
                case "giWorldMapSetState": _map[c.S(0).ToUpperInvariant()] = c.I(1); return null; case "giShowWorldMap": { _map.Clear(); Run("worldMap", "init"); var open = WorldMapWindow.Codes.Where(k => _map.TryGetValue(k, out int v) && v == 1).ToList(); if (open.Count == 0) return null; int at = Ask(open.Count, false); Given.Add(1000 + Array.IndexOf(WorldMapWindow.Codes, open[at])); Run("worldMap", open[at]); return null; }
            }
            char r = GameFunctions.All[c.Id].Result; return r == (char)105 ? 0 : r == (char)98 ? false : r == (char)102 ? 0f : r == (char)115 ? "" : (object)null;
        }
        readonly Dictionary<string, int> _map = new Dictionary<string, int>(); public bool Opens(string code) => _map.TryGetValue(code, out int v) && v == 1;
        /// Whether something is there, by the files of the place and what the scripts have changed.
        public static bool Visible(Outlook o, string kind, string n)
        {
            if (o.Seen.TryGetValue((kind + "/" + n).ToLowerInvariant(), out bool on)) return on; PlaceFiles f = PlaceFiles.Of(o.World, o.Variant); bool Same(string a) => a.Equals(n, StringComparison.OrdinalIgnoreCase); switch (kind) { case "npc": return f.Npcs.Find(x => Same(x.Name))?.Flags[0] > 0; case "object": return f.Objects.Find(x => Same(x.Name))?.Flags[0] > 0; case "research": return f.Objects.Find(x => Same(x.Name))?.Flags[2] > 0; case "monster": return f.Monsters.Find(x => Same(x.Name))?.Fields[0] > 0; default: return f.Events.Exists(x => Same(x.Name)); }
        }
    }
    static class DryWorld { public static bool World(this SceneObject o, Outlook now, string before) => now.World != before || now.Over; }

    /// Finds what leads on: tries every deal of the place, and of the places that can be reached from there, until one of them moves the story.
    public sealed class Planner
    {
        sealed class Sum { public readonly HashSet<int> Reads = new HashSet<int>(), Writes = new HashSet<int>(), Asks = new HashSet<int>(), Gives = new HashSet<int>(); public readonly HashSet<string> Calls = new HashSet<string>(); }
        readonly Main _g; public readonly HashSet<string> Banned = new HashSet<string>(); readonly Dictionary<string, Sum> _sums = new Dictionary<string, Sum>(StringComparer.OrdinalIgnoreCase); public readonly HashSet<int> Shared = new HashSet<int> { 0 }, Items = new HashSet<int>(); public int Tried, Nodes; public bool Wide;
        static readonly HashSet<string> Weighs = new HashSet<string> { "giArenaLoad", "giShowWorldMap", "giGotoLogo", "giPlayMovieFinal", "giSetNpcVisible", "giNpcBlendIn", "giNpcBlendOut", "giSetObjectVisible", "giOBJBlendIn", "giOBJBlendOut", "giGameObjectSetResearch", "giEventVolumeVisible", "giMonsterSetHide", "giMonsterSetVisible", "giMSTBlendIn", "giMSTBlendOut", "giGOMTouch", "giTimeScript" };
        public Planner(Main g, IEnumerable<string> modules)
        {
            _g = g; var own = new Dictionary<string, (CsbModule m, CsbFunction f)>(); foreach (string n in modules) { CsbModule m = g.Scripts.Module(n)?.Module; if (m != null) foreach (CsbFunction f in m.Functions) _sums[n + "." + f.Name] = Of(m, f, new HashSet<string>()); }
            for (bool more = true; more;) { more = false; foreach (var s in _sums.Values) if (s.Writes.Overlaps(Shared) || s.Gives.Overlaps(Items)) { foreach (int i in s.Reads) more |= Shared.Add(i); foreach (int i in s.Asks) more |= Items.Add(i); } }
        }
        static Sum Of(CsbModule m, CsbFunction f, HashSet<string> seen)
        {
            var s = new Sum(); if (!seen.Add(f.Name)) return s; CsbInstruction[] c = f.Code; for (int i = 0; i < c.Length; i++)
            {
                int v = (int)(uint)c[i].Operand, before = i == 0 ? 0 : c[i - 1].Op == 2 ? (int)(uint)c[i - 1].Operand : 0; switch (c[i].Op)
                {
                    case 99: if (v < 0) s.Reads.Add(-v - 1); break; case 100: if (v < 0) s.Writes.Add(-v - 1); break; case 65: if (v < 0) { s.Reads.Add(-v - 1); s.Writes.Add(-v - 1); } break;
                    case 97: if (!GameFunctions.All.TryGetValue(-v, out GameFunction g)) break; s.Calls.Add(g.Name); if (g.Name == "giCheckPackProperty" || g.Name == "giGetPropertyNumb" || g.Name == "giCheckEquipInInventory") s.Asks.Add(before); if (g.Name == "giAddProperty" || g.Name == "giAddEquipment") s.Gives.Add(before); break;
                    case 12: { Sum t = Of(m, m.Functions[v & 65535], seen); s.Reads.UnionWith(t.Reads); s.Writes.UnionWith(t.Writes); s.Asks.UnionWith(t.Asks); s.Gives.UnionWith(t.Gives); s.Calls.UnionWith(t.Calls); break; }
                }
            }
            return s;
        }
        public bool Calls(string world, string script, params string[] any) => _sums.TryGetValue(world + "." + script, out Sum s) && any.Any(s.Calls.Contains);
        /// Whether it moves the story on.
        public bool Tells(string world, string script) => _sums.TryGetValue(world + "." + script, out Sum s) && s.Writes.Contains(0);
        /// A thing to be picked up or a chest with something that a script of that world asks for.
        public bool Key(string world, SceneObject x) => (x.Type == 5 || x.Type == 7) && PlaceFiles.All(x.Config).Any(n => n.Attributes.Any(a => (a.Key.EndsWith("getitem_id") || a.Key == "PAL4_GameObject-getItem-PropID") && (int)n.Float(a.Key) is int id && id > 0 && _sums.Any(s => s.Key.StartsWith(world + ".", StringComparison.OrdinalIgnoreCase) && s.Value.Asks.Contains(id))));
        readonly Dictionary<string, Dictionary<int, int>> _needs = new Dictionary<string, Dictionary<int, int>>(); /// What has to be put into the machines of a world.
        public Dictionary<int, int> Needs(string world) { if (_needs.TryGetValue(world, out var l)) return l; l = _needs[world] = new Dictionary<int, int>(); for (int i = 1; i < 20; i++) foreach (SceneObject o in PlaceFiles.Of(world, i.ToString()).Objects) if (o.Type == 5) foreach (XmlNode x in PlaceFiles.All(o.Config)) if (x.Name == "PAL4_GameObject-machine-condition" && (int)x.Float("PAL4_GameObject-machine-propid", -1) is int id && id > 0) { l.TryGetValue(id, out int k); l[id] = k + Math.Max(1, (int)x.Float("PAL4_GameObject-machine-propnum", 1)); } return l; }
        /// A plate that sets something else going, and a stone that goes somewhere itself.
        public bool Works(SceneObject x, string world = "") => PlaceFiles.All(x.Config).Any(n => n.Attributes.Any(a => world.Length > 0 && a.Key.EndsWith("_script_func") && a.Value is string f && f.Length > 0 && Calls(world, f, "giSetObjectVisible") || (a.Key.EndsWith("_active_object_name") || a.Key.EndsWith("_touch_other_name")) && a.Value is string s && s.Length > 0)); public bool Lifts(SceneObject x) => PlaceFiles.All(x.Config).Any(n => n.Attributes.Any(a => a.Key.EndsWith("GOMTask_type") && ((int)n.Float(a.Key) == 0 || (int)n.Float(a.Key) == 10)));
        /// A tile that throws the leader out, by a script that has just run.
        public bool Throws(string world, SceneObject x, string script) => PlaceFiles.All(x.Config).Any(n => n.Attributes.Any(a => a.Key.EndsWith("_script_func") && a.Value is string s && s == script)) && Calls(world, script, "giPlayerCurrentSetPos");
        public IEnumerable<int> AsksOf(string world, string script) => _sums.TryGetValue(world + "." + script, out Sum s) ? s.Asks : Enumerable.Empty<int>();
        public bool Weighty(string world, string script) => _sums.TryGetValue(world + "." + script, out Sum s) && (s.Calls.Overlaps(Weighs) || s.Writes.Overlaps(Shared) || s.Gives.Overlaps(Items));
        string Key(Outlook o) { PlaceFiles.Of(o.World, o.Variant); return o.Place + "|" + o.Arrival + "|" + string.Join(",", Shared.OrderBy(i => i).Select(i => o.Shared[i])) + "|" + string.Join(",", o.Seen.Where(x => x.Value != Base(o, x.Key)).Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal)) + "|" + string.Join(",", Items.Where(i => o.Bag.TryGetValue(i, out int n) && n != 0).Select(i => i + "x" + o.Bag[i])); }
        static bool Base(Outlook o, string key) { int i = key.IndexOf((char)47); return DryHost.Visible(new Outlook { World = o.World, Variant = o.Variant }, key.Substring(0, i), key.Substring(i + 1)); }
        public static string Mark(Outlook o, Deal d) => $"{o.Place}@{o.Arrival} {d.Kind}:{d.Name}";
        /// All that can be done there now.
        public List<Deal> Deals(Outlook o, bool all = false)
        {
            var l = new List<Deal>(); PlaceFiles f = PlaceFiles.Of(o.World, o.Variant); void Add(char kind, string name, string script, Vec3 at, bool may = true) { if (may && (all || Weighty(o.World, script))) l.Add(new Deal { Kind = kind, Name = name, Script = script, Place = o.Place, At = at }); }
            foreach (SceneEvent e in f.Events) if ((e.Type == 1 || e.Type == 5) && e.Script.Length > 0 && DryHost.Visible(o, "event", e.Name)) Add(e.Type == 1 ? (char)116 : (char)99, e.Name, e.Script, e.Points.Count > 0 ? e.Points[0] : default); foreach (SceneNpc n in f.Npcs) if (n.Script.Length > 0 && n.Flags[1] != 0 && DryHost.Visible(o, "npc", n.Name)) Add((char)110, n.Name, n.Script, n.Position);
            foreach (SceneObject x in f.Objects) if (DryHost.Visible(o, "object", x.Name) && DryHost.Visible(o, "research", x.Name)) { bool steps = false; if (x.Type == 10) continue; if (x.Type == 2 || x.Type == 5) foreach (XmlNode n in PlaceFiles.All(x.Config)) foreach (var a in n.Attributes) steps |= a.Key.EndsWith("_script_func") && a.Value is string s && s.Length > 0 && Weighty(o.World, s) || a.Key.EndsWith("_active_object_name") && a.Value is string q && q.Length > 0; if (steps) l.Add(new Deal { Kind = (char)111, Name = x.Name, Script = x.Script, Place = o.Place, At = x.Position }); else if (x.Script.Length > 0) Add((char)111, x.Name, x.Script, x.Position); }
            ModuleState own = _g.Scripts.Module(o.World); if (own?.Module.Find("EarthBall") != null) Add((char)101, "earth pearl", "EarthBall", default, _g.State.Count(3067) > 0);
            foreach (SceneObject x in f.Objects) if (x.Type == 10 && x.Script.Length > 0 && x.Flags[0] == 0 && !DryHost.Visible(o, "object", x.Name) && _sums.TryGetValue(o.World + "." + x.Script, out Sum gem) && gem.Gives.Overlaps(Items)) l.Add(new Deal { Kind = (char)102, Name = x.Name, Script = x.Script, Place = o.Place, At = x.Position });
            foreach (SceneObject x in f.Objects) if ((x.Type == 5 || x.Type == 7) && DryHost.Visible(o, "object", x.Name) && PlaceFiles.All(x.Config).Any(n => n.Attributes.Any(a => a.Key.EndsWith("getitem_id") && Items.Contains((int)n.Float(a.Key)) || a.Key == "PAL4_GameObject-getItem-PropID" && Items.Contains((int)n.Float(a.Key))))) l.Add(new Deal { Kind = (char)111, Name = x.Name, Script = x.Script, Place = o.Place, At = x.Position });
            var once = new HashSet<string>(); foreach (SceneObject x in f.Objects) if (x.Type == 10 && x.Script.Length > 0 && Weighty(o.World, x.Script) && DryHost.Visible(o, "object", x.Name)) { var d = new Deal { Kind = (char)106, Name = x.Name, Script = x.Script, Place = o.Place, At = x.Position }; if (!Banned.Contains(Mark(o, d)) && once.Add(x.Script)) l.Add(d); }
            foreach (SceneMonster m in f.Monsters) { string s = m.Cache.Text("AAB_MST_ESSBEH_script_func"); if (s.Length > 0 && DryHost.Visible(o, "monster", m.Name)) Add((char)109, m.Name, s, m.Position); } return l;
        }

        /// What comes of it, once for every way to answer.
        public List<Outlook> Try(Outlook o, Deal d)
        {
            var l = new List<Outlook>(); var answers = new List<int>(); for (int round = 0; round < 48; round++)
            {
                Outlook n = o.Copy(); n.From = o; n.Depth = o.Depth + 1; var h = new DryHost(_g, n, answers); Tried++; if (d.Kind == (char)111) h.Touch(d.Name); else if (d.Kind == (char)106 || d.Kind == (char)102) { h.Touch(d.Name); n.Seen[("object/" + d.Name).ToLowerInvariant()] = false; } else h.Run(o.World, d.Script); h.Timers(); if (!h.Loads) { n.Arrival = o.Arrival; if (h.Moves) n.To = h.To; } n.Lands = h.Lands ?? (h.Loads ? null : o.Lands); n.Put = h.Lands.HasValue;
                n.By = new Deal { Kind = d.Kind, Name = d.Name, Script = d.Script, Place = d.Place, At = d.At, Picks = h.Given }; if (h.Error != null) n.By.Name += "!" + h.Error; else l.Add(n);
                int i = h.Asked.Count - 1; for (; i >= 0; i--) if ((i < answers.Count ? answers[i] : h.Took[i]) + 1 < h.Asked[i].count) break; if (i < 0) break; var next = new List<int>(); for (int k = 0; k < i; k++) next.Add(h.Took[k]); next.Add(h.Took[i] + 1); answers = next;
            }
            return l;
        }
        /// The shortest way to more progress, or null. Gives the game some air on the way.
        public IEnumerable<object> Search(Outlook root, float seconds, Action<Outlook> done)
        {
            float end = Time.realtimeSinceStartup + seconds, slice = Time.realtimeSinceStartup; Tried = Nodes = 0; var seen = new HashSet<string> { Key(root) }; var todo = new Queue<Outlook>(); todo.Enqueue(root); int from = root.Shared[0]; Outlook back = null, part = null; bool More(Outlook n) => Items.Any(i => { root.Bag.TryGetValue(i, out int a); n.Bag.TryGetValue(i, out int b); return b > a; });
            while (todo.Count > 0 && Time.realtimeSinceStartup < end)
            {
                Outlook o = todo.Dequeue(); Nodes++; foreach (Deal d in Deals(o))
                {
                    if (Banned.Contains(Mark(o, d))) continue; foreach (Outlook n in Try(o, d)) { if (n.Over || n.Shared[0] > from) { done(n); yield break; } if (n.Shared[0] != from) { back ??= n; continue; } if (More(n)) { if (part == null) { part = n; end = Mathf.Min(end, Time.realtimeSinceStartup + 2); } continue; } if (seen.Add(Key(n))) todo.Enqueue(n); }
                    if (Time.realtimeSinceStartup - slice > 0.1f) { yield return null; slice = Time.realtimeSinceStartup; }
                }
            }
            done(part ?? back);
        }
    }
}
