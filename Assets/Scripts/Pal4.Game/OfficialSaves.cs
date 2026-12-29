// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the parts of an original save mean follows OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// Turns saves of the original game into saves of this one and back. Only the tables and the scene files of the player's own game are read for it.
    public sealed class OfficialSaves
    {
        const int Touched = 5, Float = 2, Item = 7, Action = 6, Effect = 8, Plain = 0;
        static readonly string[] Kinds = { "soGOBNormal", null, "soGOBLocalFloat", "soGOBSound", null, "soGOBMachine", "soGOBAction", "soGOBGetItem", "soGOBEffect", "soGOBMarker", "soGOBObstacle" };
        static readonly string[] Who = { "TIANHE", "LINSHA", "MENGLI", "ZIYING" }, Places = { "ERES_WEAPON", "ERES_HELMENT", "ERES_CORSELET", "ERES_LEGHARNESS", "ERES_ORNAMENT1", "ERES_ORNAMENT2" };
        static readonly string[] Main8 = { "CA_MAX_HP", "CA_ADDITIONAL_RAGE", "CA_MAX_MP", "CA_PHYSICAL", "CA_TOUGHNESS", "CA_SPEED", "CA_LUCKY", "CA_WILL" }, Element = { "WATER", "FIRE", "THUNDER", "AIR", "EARTH" }, Channel = { "PHYSICAL", "WATER", "FIRE", "THUNDER", "AIR", "EARTH" };
        static readonly string[] Races = { "HUMAN", "DEMON", "FAIRY", "GHOST", "IMMORTAL", "SPIRIT", "BEAST" }, States = { "NONE", "BONDAGE", "SEAL", "FORBIDEN", "SLEEP", "MAD", "DISORDER" }, Axis = { "x", "y", "z", "a", "b", "c" }, Pose = { "valPosX", "valPosY", "valPosZ", "valRotX", "valRotY", "valRotZ" };
        /* what lies unused in every record of the original */ const int Rest1 = 1244032, Rest2 = 4;
        readonly Main _g; readonly CombatTables _t; GameState _now; readonly Party _p; readonly Dictionary<string, Things> _things = new Dictionary<string, Things>(); public readonly List<string> Notes = new List<string>();
        public OfficialSaves(Main g) { _g = g; _p = new Party(g, () => _now); _t = _p.Tables; }

        // ---- what the scene files say about a place
        sealed class Thing { public SceneObject Data; public bool Store, Shown, Endless; public int Uses, Act = -1; public string Move = ""; public readonly List<string> Moves = new List<string>(); }
        sealed class Things { public string World, Variant; public int Id, Type; public readonly Dictionary<string, Thing> All = new Dictionary<string, Thing>(StringComparer.OrdinalIgnoreCase); public readonly Dictionary<string, SceneMonster> Monsters = new Dictionary<string, SceneMonster>(StringComparer.OrdinalIgnoreCase); public readonly List<(int w, int h)> Maps = new List<(int, int)>(); }
        static bool Keeps(SceneMonster m) => m.Cache.Float("PAL4_MST_NEED_STORAGE") > 0;
        Things Of(string world, string variant)
        {
            string key = (world + "/" + variant).ToLowerInvariant(); if (_things.TryGetValue(key, out Things t)) return t; t = new Things { World = world, Variant = variant };
            foreach (Row r in _t.All("Scene")) if (r.S("SCENE").Equals(world, StringComparison.OrdinalIgnoreCase) && r.S("SECTION").Equals(variant, StringComparison.OrdinalIgnoreCase)) { t.Id = r.I("ID"); t.Type = r.I("TYPE"); t.World = r.S("SCENE"); t.Variant = r.S("SECTION"); break; }
            string at = $"{world}\\{variant}\\"; byte[] b = GameData.Read("scenedata.cpk", at + "GameObjs.gob"), m = GameData.Read("scenedata.cpk", at + "mstInfo.mst");
            try { if (b != null) foreach (SceneObject o in SceneData.Objects(b)) t.All[o.Name] = Read(o); if (m != null) foreach (SceneMonster x in SceneData.Monsters(m)) t.Monsters[x.Name] = x; } catch (System.IO.InvalidDataException e) { Notes.Add($"{key}: {e.Message}"); }
            if (t.Type == 2) foreach (string area in new[] { variant, variant.Substring(0, Math.Max(1, variant.Length - 1)) })
            {
                byte[] d = GameData.Read("scenedata.cpk", $"{world}\\{area}\\MiniMap.df"); if (d == null || d.Length < 4) continue; int n = BitConverter.ToInt32(d, 0); if (n < 1 || n > 32) continue;
                for (int i = 0; i < n; i++) t.Maps.Add(Size(GameData.Read("scenedata.cpk", $"{world}\\{area}\\MiniMap_{i}.png"))); break;
            }
            return _things[key] = t;
        }
        static (int, int) Size(byte[] png) => png == null || png.Length < 24 || png[1] != 'P' || png[2] != 'N' ? (0, 0) : (png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23]);
        static Thing Read(SceneObject o)
        {
            var t = new Thing { Data = o, Store = o.Config.Float("PAL4-GameObject-object-store", 1) != 0, Shown = o.Flags[0] != 0, Uses = (int)o.Config.Float("PAL4-GameObject-object-research-num", 1) }; if (o.Type == Float) { XmlNode own = SceneView.Find(o.Config, "PAL4_GAMEOBJECT_float"); if (own == null || own.Float("PAL4_GAMEOBJECT_float_touch_type", 1) == 1) { t.Endless = true; t.Uses = -1; } }
            if (o.Type != Touched) return t; XmlNode l = SceneView.Find(o.Config, "PAL4_GameObject-machine-tasks"); if (l != null) foreach (XmlNode x in l.Children) { bool a = x.Attributes.ContainsKey("PAL4_GOMTask_type"); if (!a && !x.Attributes.ContainsKey("CSTR_GOMTask_type")) continue; int kind = (int)x.Float(a ? "PAL4_GOMTask_type" : "CSTR_GOMTask_type"); string n = kind != 3 ? null : x.Text("PAL4_GOMTask_action_name"); if (n != null && n.Length == 0) n = x.Text("CSTR_GOMTask_action_name"); t.Moves.Add(n); if (n != null) { t.Act = t.Moves.Count - 1; t.Move = n; } } return t;
        }

        // ---- from the original
        static int I(XmlNode n, string k, int d = 0) => n.Attributes.TryGetValue(k, out object v) ? v is int i ? i : v is sbyte c ? c : v is float f ? (int)f : d : d;
        static float F(XmlNode n, string k) => n.Float(k);
        public GameState Take(OfficialSave o, DateTime when)
        {
            var s = new GameState { World = o.Arena.Text("world"), Scene = o.Arena.Text("area"), Variant = o.Arena.Text("diff"), Place = o.Place, Money = I(o.Money, "money"), Seconds = I(o.Game, "ElapsedTime"), Leader = Mathf.Clamp(I(o.Party, "Leading"), 0, 3), CameraMode = Mathf.Clamp(I(o.Camera, "current-camera-mode"), 0, 5), Position = Space.V(F(o.Party, "LeaderPos_X"), F(o.Party, "LeaderPos_Y"), F(o.Party, "LeaderPos_Z")), Yaw = F(o.Party, "LeaderRot_Y"), Saved = when.ToString("yyyy-MM-dd HH:mm") };
            Things here = s.World.Length == 0 ? null : Of(s.World, s.Variant); if (here == null || here.Id == 0) throw new System.IO.InvalidDataException($"官方存档的地点不存在：{s.World}/{s.Variant}"); s.World = here.World; s.Variant = here.Variant; _now = s;
            s.Shared[0] = I(o.Game, "MVar"); for (int i = 1; i < 6; i++) s.Shared[i] = I(o.Game, "dataInt" + (20 + i)); for (int i = 6; i < 48; i++) s.Shared[i] = I(o.Game, "dataInt" + (21 + i)); for (int i = 0; i < 21; i++) s.Set("grant/" + i, I(o.Game, "dataInt" + i)); s.Set("grant/26", I(o.Game, "dataInt26")); if (I(o.Game, "dataInt69") != 0) s.Set("pet", 1); if (I(o.Game, "dataInt70") > 0) s.Set("clock", I(o.Game, "dataInt70"));
            s.Set("films", I(o.Game, "MovieFlag")); string hints = o.Game.Text("TUTORIAL"); for (int i = 0; i < hints.Length; i++) if (hints[hints.Length - 1 - i] == '1') s.Set("hint/" + i, 1);
            for (int k = 0; k < 3; k++) foreach (int id in o.Recipes[k]) s.Set("recipe/" + id, 1);
            for (int p = 0; p < 4; p++) s.Team[p] = I(o.Players[p].Player, "InTeam") != 0; if (!s.Team[s.Leader]) { int first = Array.IndexOf(s.Team, true); if (first < 0) s.Team[s.Leader] = true; else s.Leader = first; }
            Seats(o, s); var worn = new Dictionary<int, (int p, int slot)>(); for (int p = 0; p < 4; p++) Person(o.Players[p], p, s, worn); Bag(o, s, worn); foreach (OfficialSave.Visit v in o.Visits) Place(v, s); _now = null; return s;
        }
        static void Seats(OfficialSave o, GameState s) { int k = 0; foreach (int p in Enumerable.Range(0, 4).OrderBy(p => s.Team[p] ? 0 : 1).ThenBy(p => I(o.Players[p].Player, "CombatPosition"))) s.Set("seat/" + k++, p + 1); }
        void Person(OfficialSave.Member m, int p, GameState s, Dictionary<int, (int, int)> worn)
        {
            XmlNode n = m.Player; int level = Mathf.Clamp(I(n, "CA_LEVEL", 1), 1, CombatGrowth.MaxLevel); s.Set("level/" + p, level); s.Set("exp/" + p, I(n, "CA_EXPERIENCE")); s.Set("hp/" + p, I(n, "CA_HP")); s.Set("mp/" + p, I(n, "CA_MP")); s.Set("rage/" + p, I(n, "CA_RAGE")); if (p < 3 && n.Text("RA_MODEL") == Main.Dressed(p)) s.Set("garb/" + p, 1);
            for (int q = 0; q < 4; q++) { int f = I(n, $"ePT_{Who[q]}_FAVOR"); if (f != 0) s.Set($"favor/{p}/{q}", f); }
            for (int e = 0; e < 5; e++) { foreach (var (spell, points) in m.Points[e]) s.Set($"points/{p}/{spell}", points); foreach (int spell in m.Spells[e]) s.Set($"skill/{p}/{spell}", 1); } var own = new HashSet<int>(_p.Growth.StuntsAt(p, level)); foreach (int i in m.Stunts) if (!own.Contains(i)) s.Set($"skill/{p}/{i}", 1);
            XmlNode no = n.Child("ForbidenSkill"); if (no != null) foreach (XmlNode c in no.Children) if (int.TryParse(c.Name, out int id)) s.Set($"skill/{p}/{id}", Party.Forbid(s.Get($"skill/{p}/{id}", 0), true));
            for (int i = 0; i < 6; i++) { string t = n.Text(Places[i]); int end = t.IndexOf(' '); if (int.TryParse(end < 0 ? t : t.Substring(0, end), out int seq)) worn[seq] = (p, i); }
        }
        /* rates are fractions, and another program may round the last digit otherwise */ static bool Alike(int[] a, int[] b) { for (int i = 1; i < OfficialSave.Stats; i++) if (a[i] != b[i] && !((i > 8 && i < 13 || i > 18 && i < 31) && Math.Abs(OfficialSave.Float(a[i]) - OfficialSave.Float(b[i])) < 1e-5f)) return false; return true; }
        void Bag(OfficialSave o, GameState s, Dictionary<int, (int p, int slot)> worn)
        {
            var ids = new Dictionary<int, int>(); foreach (OfficialSave.Piece e in o.Pieces.SelectMany(g => g).OrderBy(e => e.Sequence))
            {
                Row r = _t.Find("Equip", e.Id); if (r == null) { Notes.Add("没有这种装备：" + e.Id); continue; } int id = e.Id, skill = e.Word[6]; bool same = Alike(Record(e.Id, 0).Stat, e.Stat), gift = skill != r.I("EA_SKILL_ID"); if (!same || gift || e.Word[7] != r.I("EA_FORGE_POTENTIAL"))
                {
                    int n = s.Get("made/next", 0); s.Set("made/next", n + 1); id = Forge.First + n; string k = $"made/{n}/"; s.Set(k + "base", e.Id); s.Set(k + "potential", e.Word[7]); if (gift && skill != 0) { Row from = _t.All("Prescription").FirstOrDefault(x => x.I("TYPE") == 2 && x.I("PRA_SKILL_ID") == skill); if (from != null) s.Set(k + "skill", from.I("ID")); else Notes.Add($"装备 {e.Id} 的灵力 {skill} 没有对应的图谱"); }
                    if (!same) { s.Set(k + Forge.Own, 1); for (int i = 1; i < OfficialSave.Stats; i++) if (e.Stat[i] != 0) s.Set(k + Forge.Own + "/" + i, e.Stat[i]); }
                }
                ids[e.Sequence] = id; if (worn.TryGetValue(e.Sequence, out var at)) s.Set($"worn/{at.p}/{at.slot}", id); else s.Give(id, 1);
            }
            var things = new Dictionary<int, int>(); foreach (var (seq, count, id) in o.Items.SelectMany(g => g.Items).OrderBy(x => x.sequence)) { if (_t.Find("Property", id) == null) { Notes.Add("没有这种物品：" + id); continue; } if (count <= 0) continue; s.Give(id, count); things[seq] = id; }
            void Last(List<int> l, Dictionary<int, int> d) { foreach (int seq in l) if (d.TryGetValue(seq, out int id)) { int k = s.Get("new/next", 0) + 1; s.Set("new/next", k); s.Set("new/" + id, k); } } /* only what the original calls new */ s.Look(true); s.Look(false); Last(o.RecentPieces, ids); Last(o.RecentItems, things);
        }
        void Place(OfficialSave.Visit v, GameState s)
        {
            Things at = Of(v.World, v.Variant); string Key(string kind, string n) => $"{v.World}/{v.Variant}/{kind}/{n}".ToLowerInvariant();
            foreach (var (kind, d) in v.Groups[0])
            {
                if (d == null || kind == 3 || kind > 8) continue; string n = d.Text("valName"); if (!at.All.TryGetValue(n, out Thing t)) continue; bool on = I(d, "valVisible") != 0; int uses = I(d, "researchNum", t.Uses); if (on != t.Shown) s.Set(Key("object", n), on ? 1 : 0); if ((kind == Item || kind == Touched || kind == Float && !t.Endless) && uses != t.Uses) s.Set(Key("uses", n), uses);
                if (kind != Touched && kind != Float) continue; Vec3 p = t.Data.Position, r = t.Data.Rotation; float[] was = { p.X, p.Y, p.Z, r.X, r.Y, r.Z }, now = Pose.Select(k => F(d, k)).ToArray(); bool touched = I(d, "valHasTouched") != 0, moved = false; for (int i = 0; i < 6; i++) moved |= Math.Abs(was[i] - now[i]) > 0.01f; if (!touched && !moved) continue;
                int act = I(d, "valNeedSetAction") == 0 ? -1 : t.Moves.FindLastIndex(m => m != null && m.Equals(d.Text("valActionName"), StringComparison.OrdinalIgnoreCase)); for (int i = 0; i < 6; i++) s.Set(Key("machine-" + Axis[i], n), OfficialSave.Bits(now[i])); s.Set(Key("machine", n), act + 2);
            }
            foreach (var (_, d) in v.Groups[1]) { if (d == null) continue; string n = d.Text("valName"); if (at.Monsters.TryGetValue(n, out SceneMonster m) && I(d, "valVisible") != 0 != (m.Fields[0] != 0)) s.Set(Key("monster", n), I(d, "valVisible")); }
            if (v.Map >> 16 is uint level && level > 0 && level < 32) s.Set($"floor/{v.World}/{v.Variant}".ToLowerInvariant(), (int)level);
            for (int f = 0; f < v.Floors.Count && f < at.Maps.Count; f++)
            {
                var (w, h) = at.Maps[f]; int line = (w + 31) / 32; if (w == 0 || v.Floors[f].Length != line * h) continue; var cells = new Dictionary<(int y, int k), int>();
                for (int i = 0; i < v.Floors[f].Length; i++) { uint bits = v.Floors[f][i]; if (bits == 0) continue; int y = i / line / Hud.Cell; for (int b = 0; b < 32; b++) if ((bits >> b & 1) != 0) { int x = (i % line * 32 + b) / Hud.Cell; if (i % line * 32 + b >= w) break; cells.TryGetValue((y, x / 32), out int c); cells[(y, x / 32)] = c | 1 << x % 32; } }
                foreach (var c in cells) s.Set($"fog/{v.World}/{v.Variant}/{f}/{c.Key.y}/{c.Key.k}".ToLowerInvariant(), c.Value);
            }
        }

        // ---- to the original
        public OfficialSave Give(GameState s)
        {
            _now = s; try
            {
                Things here = Of(s.World, s.Variant); if (here.Id == 0) throw new System.IO.InvalidDataException($"原版没有这个地点：{s.World}/{s.Variant}"); var o = new OfficialSave { Place = s.Place }; int seconds = (int)Math.Min(s.Seconds, int.MaxValue);
                o.Head = new[] { s.Get("garb/0", 0) != 0 ? 1 : 0, s.Team[0] ? 1 : 0, s.Team[1] ? 1 : 0, s.Team[2] ? 1 : 0, s.Team[3] ? 1 : 0, _p.Level(0), _p.Level(1), _p.Level(2), _p.Level(3), s.Shared[0], seconds, here.Id, 1 };
                var g = new Dictionary<string, object> { ["ElapsedTime"] = seconds, ["MVar"] = s.Shared[0], ["MovieFlag"] = s.Get("films", 0) | GalleryWindow.All }; var hints = new char[128]; for (int i = 0; i < 128; i++) hints[127 - i] = s.Get("hint/" + i, 0) != 0 ? '1' : '0'; g["TUTORIAL"] = new string(hints);
                for (int i = 0; i < 71; i++) g["dataInt" + i] = 0; for (int i = 0; i < 21; i++) g["dataInt" + i] = s.Get("grant/" + i, i < 8 ? 0 : 1) != 0 ? 1 : 0; g["dataInt26"] = s.Get("grant/26", 1) != 0 ? 1 : 0; for (int i = 1; i < 6; i++) g["dataInt" + (20 + i)] = s.Shared[i]; for (int i = 6; i < 48; i++) g["dataInt" + (21 + i)] = s.Shared[i]; g["dataInt69"] = s.Get("pet", 0) != 0 ? 1 : 0; g["dataInt70"] = s.Get("clock", 0); o.Game = OfficialSave.Block("gameData", g);
                o.Money = OfficialSave.Block("INVENTORY", new Dictionary<string, object> { ["money"] = s.Money }); foreach (Row r in _t.All("Prescription")) if (s.Get("recipe/" + r.I("ID"), 0) > 0 && r.I("TYPE") is int kind && kind >= 0 && kind < 3) o.Recipes[kind].Add(r.I("ID"));
                string[,] worn = Pieces(s, o); Goods(s, o); List<int> order = _p.Order(); for (int p = 0; p < 4; p++) if (!order.Contains(p)) order.Add(p); for (int p = 0; p < 4; p++) Person(s, o.Players[p], p, order.IndexOf(p), worn);
                Vec3 at = Space.Back(s.Position); float yaw = Mathf.Repeat(s.Yaw, 360); var m = new Dictionary<string, object> { ["CameraAutoSeek"] = 1, ["LeaderPos_X"] = at.X, ["LeaderPos_Y"] = at.Y, ["LeaderPos_Z"] = at.Z, ["LeaderRot_X"] = 0f, ["LeaderRot_Y"] = yaw, ["LeaderRot_Z"] = 0f, ["Leading"] = s.Leader }; for (int i = 0; i < 4; i++) m["Valid" + i] = 0; o.Party = OfficialSave.Block("P_MGR", m);
                foreach (Things t in Seen(s, here)) o.Visits.Add(Place(s, t)); o.Arena = OfficialSave.Block("ARENA", new Dictionary<string, object> { ["area"] = s.Scene, ["diff"] = s.Variant, ["world"] = s.World }); o.Camera = OfficialSave.Block("CAM_MGR", new Dictionary<string, object> { ["current-camera-PIT"] = CameraRig.PitchOf(s.CameraMode), ["current-camera-YAW"] = CameraRig.Fixed(s.CameraMode) ?? yaw, ["current-camera-mode"] = s.CameraMode }); o.Controller = OfficialSave.Block("Actor-Controller", new Dictionary<string, object> { ["m_isNeedBlendTailAngle"] = 1 }); return o;
            }
            finally { _now = null; }
        }
        /// One piece as the original writes it, worked out from the tables and what was done to it.
        OfficialSave.Piece Record(int id, int sequence)
        {
            Row r = _p.Forge.RowOf(id), e = _p.Forge.Enchantment(id); CombatStats c = _p.Forge.Stats(id); var x = new OfficialSave.Piece { Sequence = sequence, Id = r.I("ID"), Type = r.I("TYPE") }; bool gift = e != null;
            x.Text = new[] { r.S("EA_NAME"), r.S("EA_DESCRIPTION"), gift ? e.S("PRA_PROPERTY") : r.S("EA_LING_INFO"), r.S("EA_EF1"), r.S("EA_MODEL"), r.S("EA_TEXTURE"), gift ? e.S(r.I("TYPE") == 1 ? "PRA_EF3" : r.I("TYPE") == 2 ? "PRA_EF4" : "PRA_EF2") : r.S("EA_EF2"), gift ? e.S("PRA_NAME") : r.S("EA_LING_NAME"), r.S("EA_LHAND"), r.S("EA_RHAND"), r.S("EA_EF3"), "", "" };
            x.Word = new[] { r.I("ePT_TIANHE_LV_LMT"), r.I("ePT_LINSHA_LV_LMT"), r.I("ePT_MENGLI_LV_LMT"), r.I("ePT_ZIYING_LV_LMT"), r.I("EA_PRICE"), r.I("EA_LING_CAPACITY"), _p.Forge.Skill(id), _p.Forge.Potential(id), Rest1, Rest2 }; int[] w = x.Stat; w[0] = 7; int B(float f) => OfficialSave.Bits(f);
            for (int i = 0; i < 8; i++) w[1 + i] = (int)c.Main[i]; for (int i = 0; i < 3; i++) w[9 + i] = B(c.Rate[i]); w[12] = B(_p.Forge.Spare(id)); for (int i = 0; i < 6; i++) { w[13 + i] = (int)c.Extra[i]; w[19 + i] = B(c.React[i]); w[25 + i] = B(c.Resist[i]); } for (int i = 0; i < 5; i++) w[31 + i] = (int)c.Element[i]; return x;
        }
        string[,] Pieces(GameState s, OfficialSave o)
        {
            var worn = new string[4, 6]; var all = new List<(int id, int p, int slot)>(); foreach (Flag f in s.Items) if (f.Value > 0 && int.TryParse(f.Key, out int id) && _p.Forge.RowOf(id) != null) for (int i = 0; i < f.Value; i++) all.Add((id, -1, 0)); for (int p = 0; p < 4; p++) for (int i = 0; i < 6; i++) if (_p.Worn(p, i) is int id && id != 0 && _p.Forge.RowOf(id) != null) all.Add((id, p, i));
            int seq = 0; foreach (var (id, p, slot) in all.OrderBy(a => s.Get("new/" + a.id, 0)).ThenBy(a => a.p)) { OfficialSave.Piece x = Record(id, ++seq); if (x.Type < 0 || x.Type >= OfficialSave.Slots) { seq--; continue; } o.Pieces[x.Type].Add(x); if (p >= 0) worn[p, slot] = seq + " " + x.Text[0]; else if (s.Fresh(id, true)) { o.RecentPieces.Add(seq); if (o.RecentPieces.Count > 6) o.RecentPieces.RemoveAt(0); } }
            o.NextPiece = seq + 1; return worn;
        }
        void Goods(GameState s, OfficialSave o)
        {
            int seq = 0; foreach (Flag f in s.Items.Where(f => f.Value > 0).OrderBy(f => s.Get("new/" + f.Key, 0))) { if (!int.TryParse(f.Key, out int id) || id >= Forge.First) continue; Row r = _t.Find("Property", id); if (r == null || r.I("TYPE") < 0 || r.I("TYPE") >= OfficialSave.Bags) continue; o.Items[r.I("TYPE")].Items.Add((++seq, f.Value, id)); if (s.Fresh(id, false)) o.RecentItems.Add(seq); if (o.RecentItems.Count > 6) o.RecentItems.RemoveAt(0); } o.NextItem = seq + 1;
        }
        void Person(GameState s, OfficialSave.Member m, int p, int seat, string[,] worn)
        {
            Row role = _t.Find("Role", 1001 + p); int level = _p.Level(p); CombatStats own = _p.Growth.Stats(p, level); for (int e = 0; e < 5; e++) own.Element[e] += _p.Tree.Invested(p, e); var bare = new Fighter { IsPlayer = true, Id = 1001 + p, Row = role, Base = own }; bare.Rebuild(); Fighter f = _p.Fighter(p); new Battle(_t, () => 0, _p).Join(f);
            Dictionary<string, object> Common(Fighter x, bool whole)
            {
                CombatStats c = x.Stats; var d = new Dictionary<string, object> { ["AI_TYPE"] = 0, ["CA_EXPERIENCE"] = _p.Experience(p), ["CA_LEVEL"] = level, ["CA_HP"] = whole ? _p.Hp(p) : 0, ["CA_MP"] = whole ? _p.Mp(p) : 0, ["CA_RAGE"] = whole ? _p.Rage(p) : 0, ["RACE"] = role.I("RACE"), ["CA_ADDITIONAL_CRITICAL"] = c.Rate[0], ["CA_FEND_OFF"] = c.Rate[1], ["CA_ADDITIONAL_HITTING"] = c.Rate[2], ["CA_COUNTERPUNCH_RATE"] = x.Param[4], ["CA_PAY_FOR_SPARE"] = 0f, ["CA_PHYSICAL_ATTACK_PARAM"] = x.Param[1], ["CA_MAGIC_ATTACK_PARAM"] = x.Param[0], ["CA_HP_REGAIN_PARAM"] = x.Param[2], ["CA_MP_REGAIN_PARAM"] = x.Param[3], ["ESI_SIPHON"] = x.ImmuneSpecial[0], ["ESI_MORTAL"] = x.ImmuneSpecial[1] };
                foreach (string z in new[] { "CA_LOSABLE_MONEY", "CA_LOSABLE_PROPERTY", "CA_MAGIC_POINT", "CA_MULTI_HIT", "CA_THE_LOSABLE_NUMBER" }) d[z] = 0; for (int i = 0; i < 8; i++) d[Main8[i]] = (int)c.Main[i]; for (int i = 0; i < 6; i++) { d[$"CA_ATTACK_{Channel[i]}_ADDITIONAL"] = (int)c.Extra[i]; d[$"CA_ATTACK_{Channel[i]}_REACT"] = c.React[i]; d[$"CA_ATTACK_{Channel[i]}_EXTRACT"] = c.Resist[i]; }
                for (int i = 0; i < 5; i++) d["EFE_" + Element[i]] = (int)c.Element[i]; for (int i = 0; i < 6; i++) d[$"EASA_{(i == 0 ? "NONE" : Element[i - 1])}_IMMUNITY"] = x.ImmuneA[i]; for (int i = 0; i < 7; i++) { d[$"EASB_{States[i]}_IMMUNITY"] = x.ImmuneB[i]; d[$"ERR_{Races[i]}_RACE_ATK"] = x.RaceParam[i]; } for (int i = 0; i < 9; i++) d["EAST_" + (char)('A' + i)] = x.Status[i]; return d;
            }
            Dictionary<string, object> b = Common(bare, false), n = Common(f, true); n.Remove("RACE"); b["COMBAT_POSITION"] = seat; m.Basic = OfficialSave.Block("BASIC", b); n["CombatPosition"] = seat; n["InTeam"] = s.Team[p] ? 1 : 0; n["PLAYER_TYPE"] = p; n["ROLE_RACE"] = role.I("RACE"); n["PHYSICAL_ATK_RANGE"] = role.I("PHYSICAL_ATK_RANGE"); n["PHYSICAL_ATK_TARGET"] = role.I("PHYSICAL_ATK_TARGET");
            foreach (string z in new[] { "EMS_DIG_MINE", "EMS_EXPLORE_CASE", "EMS_EXPLORE_MINE", "EMS_PROBE_TREASURE", "EMS_SCATTER_POISON", "EMS_TRAP", "EMS_UNLOCK_CASE" }) n[z] = 0; for (int i = 0; i < 6; i++) n[Places[i]] = worn[p, i] ?? "0..."; n["RA_ICON"] = role.S("RA_ICON"); n["RA_NAME"] = role.S("RA_NAME"); n["RA_TEXTURE"] = role.S("RA_TEXTURE"); n["RA_MODEL"] = s.Get("garb/" + p, 0) != 0 ? Main.Dressed(p) : role.S("RA_MODEL");
            for (int i = 1; i < 6; i++) n["SOUND_WOUNDED" + i] = role.S("SOUND_WOUNDED" + i); for (int q = 0; q < 4; q++) n[$"ePT_{Who[q]}_FAVOR"] = s.Get($"favor/{p}/{q}", 0); m.Player = OfficialSave.Block("Player", n); var no = new XmlNode { Name = "ForbidenSkill" }; foreach (int i in f.Forbidden) no.Children.Add(new XmlNode { Name = i.ToString() }); m.Player.Children.Add(no);
            foreach (int id in _p.Magic(p)) { Row r = _t.Find("Magic", id); int e = r.I("FELEMENTS"); if (e >= 0 && e < 5) m.Spells[e].Add(id); } for (int e = 0; e < 5; e++) foreach (Row r in _p.Tree.Of(e)) { int id = r.I("ID"), have = _p.Tree.Spent(p, id); if (have > 0) m.Points[e].Add((id, have)); } m.Stunts = _p.Stunts(p).ToList();
        }
        /// For tests: what this save says about one place.
        internal OfficialSave.Visit Look(GameState s, string world, string variant) { _now = s; try { return Place(s, Of(world, variant)); } finally { _now = null; } }
        /// Every place of which something is kept, and the one where the player is.
        List<Things> Seen(GameState s, Things here)
        {
            var l = new List<Things>(); var known = new HashSet<string>(); foreach (Row r in _t.All("Scene")) known.Add((r.S("SCENE") + "/" + r.S("SECTION")).ToLowerInvariant()); var done = new HashSet<string>();
            foreach (Flag f in s.Flags) { string[] k = f.Key.Split('/'); int at = k[0] == "fog" || k[0] == "floor" ? 1 : 0; if (k.Length < at + (k[0] == "floor" ? 2 : 4)) continue; string id = k[at] + "/" + k[at + 1]; if (known.Contains(id) && done.Add(id)) l.Add(Of(k[at], k[at + 1])); } if (!l.Contains(here)) l.Add(here); return l;
        }
        OfficialSave.Visit Place(GameState s, Things t)
        {
            var v = new OfficialSave.Visit { World = t.World, Variant = t.Variant }; string Key(string kind, string n) => $"{t.World}/{t.Variant}/{kind}/{n}".ToLowerInvariant();
            foreach (Thing x in t.All.Values.Where(x => x.Store && x.Data.Type < Kinds.Length && Kinds[x.Data.Type] != null).OrderBy(x => x.Data.Name, StringComparer.Ordinal))
            {
                int kind = (int)x.Data.Type; string n = x.Data.Name; var d = new Dictionary<string, object> { ["valName"] = n }; int on = s.Get(Key("object", n), x.Shown ? 1 : 0) != 0 ? 1 : 0, uses = x.Endless ? -1 : s.Get(Key("uses", n), x.Uses), state = s.Get(Key("machine", n), 0); if (kind == Item && uses == 0 && x.Data.Config.Float("PAL4-GameObject-object-auto-disappear") != 0) on = 0;
                if (kind == Plain || kind == Effect || kind == Action || kind == Item || kind == Float || kind == Touched) d["valVisible"] = on; if (kind == Item || kind == Float || kind == Touched) d["researchNum"] = uses; if (kind == Action) { XmlNode a = SceneView.Find(x.Data.Config, "PAL4_GameObject-action"); /* what moves a few times has done so by now */ d["playTimes"] = a == null ? 0 : Math.Min(0, (int)a.Float("PAL4_GameObject-action-play-times", 0)); }
                if (kind == Float || kind == Touched) { Vec3 p = x.Data.Position, r = x.Data.Rotation; float[] now = { p.X, p.Y, p.Z, r.X, r.Y, r.Z }; for (int i = 0; i < 6; i++) d[Pose[i]] = state == 0 ? now[i] : OfficialSave.Float(s.Get(Key("machine-" + Axis[i], n), OfficialSave.Bits(now[i]))); }
                if (kind == Touched) { int touched = state != 0 || uses != x.Uses ? 1 : 0, act = x.Move.Length > 0 ? 1 : 0; d["valHasTouched"] = touched; d["valHasDoAction"] = act; d["valNeedSetAction"] = touched & act; d["valActionName"] = x.Move; } v.Groups[0].Add((kind, OfficialSave.Block(Kinds[kind], d)));
            }
            foreach (SceneMonster m in t.Monsters.Values.Where(Keeps).OrderBy(m => m.Name, StringComparer.Ordinal)) v.Groups[1].Add((11, OfficialSave.Block("soMonster", new Dictionary<string, object> { ["valName"] = m.Name, ["valVisible"] = s.Get(Key("monster", m.Name), m.Fields[0] != 0 ? 1 : 0) })));
            v.Map = t.Type == 1 ? 0xffff0000 : (uint)s.Get($"floor/{t.World}/{t.Variant}".ToLowerInvariant(), 0) << 16 | (uint)t.Maps.Count; for (int f = 0; f < t.Maps.Count; f++)
            {
                var (w, h) = t.Maps[f]; int line = (w + 31) / 32; var bits = new uint[line * h]; for (int y = 0; y * Hud.Cell < h; y++) for (int k = 0; k * 32 * Hud.Cell < w; k++) { int c = s.Get($"fog/{t.World}/{t.Variant}/{f}/{y}/{k}".ToLowerInvariant(), 0); for (int i = 0; c != 0 && i < 32; i++) if ((c >> i & 1) != 0) { int px = Math.Min((k * 32 + i) * Hud.Cell + Hud.Cell / 2, w - 1), py = Math.Min(y * Hud.Cell + Hud.Cell / 2, h - 1); bits[py * line + px / 32] |= 1u << px % 32; } } v.Floors.Add(bits);
            }
            return v;
        }
    }
}
