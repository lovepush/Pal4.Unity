// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// What the players' box changes follows the debug panel of OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    public enum CheatKind { None, Player, Developer }

    /// A head that opens the box after three seconds. A short press stays what it was.
    public sealed class HeadHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float _since = -1; public bool Done { get; private set; }
        static Cheats C => Main.Instance == null ? null : Main.Instance.Cheats;
        public void OnPointerDown(PointerEventData e) { Done = false; _since = e.button == PointerEventData.InputButton.Left && C != null && C.May ? Time.unscaledTime : -1; }
        public void OnPointerUp(PointerEventData e) => _since = -1; public void OnPointerExit(PointerEventData e) => _since = -1; void OnDisable() => _since = -1;
        void Update() { if (_since < 0) return; if (!C.May) { _since = -1; return; } if (Time.unscaledTime - _since < Cheats.Head) return; _since = -1; Done = true; C.Open(); }
    }

    /// Changes to the running game: a small box for players, a large one for developers. The title says nothing about it before one of the two ways has been gone to its end.
    /// The box is there until the program ends; what is switched on is never saved.
    public sealed class Cheats
    {
        public const int Clicks = 13; public const float Hold = 20, Head = 3, Rest = 1.5f, Short = 0.6f;
        readonly Main _g; public Cheats(Main g) { _g = g; }
        public CheatKind Kind { get; private set; } public bool Developer => Kind == CheatKind.Developer;

        // ---- the two ways on the title
        int _clicks; float _since = -1, _last = -99, _until; bool _spent;
        /// Once in every frame. True while the end of the long hold must not count as a press on a button under it.
        public bool Watch(bool title)
        {
            Mouse m = Mouse.current; Touchscreen t = Touchscreen.current; bool finger = _g.Touching && t != null; float now = Time.unscaledTime;
            bool down = finger ? t.primaryTouch.press.wasPressedThisFrame : m != null && m.leftButton.wasPressedThisFrame, held = finger ? t.primaryTouch.press.isPressed : m != null && m.leftButton.isPressed;
            if (!held && _spent) { _spent = false; _until = now + 0.2f; } if (!title) { _clicks = 0; _since = -1; return false; }
            if (down) _since = now; if (_since >= 0)
            {
                if (held) { if (!_spent && now - _since >= Hold) { _spent = true; _clicks = 0; Wake(CheatKind.Developer); } }
                else { if (now - _since >= Short) _clicks = 0; else { if (now - _last > Rest) _clicks = 0; _last = now; if (++_clicks >= Clicks) { _clicks = 0; Wake(CheatKind.Player); } } _since = -1; }
            }
            return _spent || now < _until;
        }
        public void Wake(CheatKind k)
        {
            if (k > Kind) Kind = k; Debug.Log("[cheats] " + Kind); _g.Sound.Effect("wa08", 1); _g.Ui.Toast((Developer ? "开发者版修改器已激活" : "修改器已激活") + "<br/>进入游戏后按住主角头像 3 秒打开", 4);
        }
        /// Everything as if it had never been there.
        public void Sleep() { Kind = CheatKind.None; Floor = 0; OneHit = Free = Calm = Peace = false; Pace(1); }

        // ---- the box
        public bool May => Kind != CheatKind.None && _g.InGame && !_g.Loading && !_g.Ui.Veiled && _g.Party != null && _g.Windows.Count == 0 && !_g.Ui.MenuOpen && !_g.Ui.DialogOpen && (_g.Battle != null ? _g.Battle.Pausable : _g.Scene != null && _g.Player != null && !_g.Locked && !_g.Scripts.Busy && !_g.Leap.Flying);
        public void Open() { if (!May) return; if (_g.Battle == null) { _g.Player.CancelMove(); _g.Player.Play(_g.Player.Idle); } Ui.Heard(); GameWindow.Open<CheatWindow>(_g); }
        bool _frozen; float _kept = 1; public static float Speed { get; private set; } = 1;
        /// How fast everything goes. Scenes of the story have a speed of their own, chosen in the settings.
        public void Pace(float v) { if (_frozen) _kept = _kept / Speed * v; else Time.timeScale = Time.timeScale / Speed * v; Speed = v; }
        /// A fight stands still behind the box, and the switches do their work.
        public void Tick()
        {
            bool still = _g.Battle != null && _g.Windows.Exists(w => w is CheatWindow); if (still && !_frozen) { _kept = Time.timeScale; _frozen = true; } if (still) Time.timeScale = 0; else if (_frozen) { _frozen = false; Time.timeScale = _kept; }
            if (Floor <= 0 || !_g.InGame || _g.Party == null) return; if (_g.Battle != null) { _g.Battle.Lift(Floor); return; }
            foreach (int p in _g.Party.Members()) { int hp = _g.Party.Hp(p), least = Mathf.Min(Floor, _g.Party.MaxHp(p)); if (hp > 0 && hp < least) _g.Party.SetHp(p, least); }
        }

        // ---- switches
        /// Nobody of the party falls below this health: 0 off.
        public int Floor { get => CombatAids.Floor; set => CombatAids.Floor = value; } public bool OneHit { get => CombatAids.OneHit; set => CombatAids.OneHit = value; } /* spells and stunts take neither mana nor rage */ public bool Free { get => CombatAids.Free; set => CombatAids.Free = value; }
        /* monsters stay where they are; and nobody starts a fight by touching */ public bool Calm, Peace;

        // ---- the party
        public enum Bar { Hp, Rage, Mp }
        /// For everybody, up to what they can have; during a fight for those who stand in it.
        public void Gain(Bar b, int n)
        {
            if (_g.Battle != null) { _g.Battle.Gain(b == Bar.Hp ? n : 0, b == Bar.Mp ? n : 0, b == Bar.Rage ? n : 0); return; }
            Party p = _g.Party; foreach (int i in p.Members()) if (b == Bar.Hp) p.SetHp(i, Mathf.Min(p.MaxHp(i), p.Hp(i) + n)); else if (b == Bar.Mp) p.SetMp(i, Mathf.Min(p.MaxMp(i), p.Mp(i) + n)); else p.SetRage(i, Mathf.Min(BattleSkills.MaxRage, p.Rage(i) + n));
        }
        public const int All = 1000000; public void Heal() { _g.Battle?.Raise(); foreach (Bar b in new[] { Bar.Hp, Bar.Rage, Bar.Mp }) Gain(b, All); if (_g.Battle == null) _g.Ailments.Clear(); }
        public bool Leave(int p) { if (_g.Party.Members().Count() < 2) return false; _g.Joined(p, false, false); return true; }
        /// Everything a member can learn at all.
        public IEnumerable<(string table, Row row)> Lessons(int p) { foreach (Row r in _g.Party.Tables.All("Stunt")) if (_g.Party.NeedLevel(p, r) > 0) yield return ("Stunt", r); for (int e = 0; e < 5; e++) foreach (Row r in _g.Party.Tree.Of(e)) yield return ("Magic", r); }
        public bool Knows(int p, string table, int id) => (table == "Stunt" ? _g.Party.Stunts(p) : _g.Party.Magic(p)).Contains(id) && !_g.Party.Forbidden(p, id);
        /// What a level has taught stays; only what was given beside it can be taken away.
        public void Teach(int p, int id, bool on) => _g.State.Set($"skill/{p}/{id}", on ? 1 : 0);
        public void TeachAll(int p) { foreach (var l in Lessons(p).ToList()) if (!Knows(p, l.table, l.row.I("ID"))) Teach(p, l.row.I("ID"), true); }
        /// What a member has beside level and equipment. It is kept in the save.
        public int Extra(int p, int stat) => _g.State.Get(Party.Extra(p, stat), 0); public void Extra(int p, int stat, int v) { int hp = _g.Party.Hp(p), mp = _g.Party.Mp(p); _g.State.Set(Party.Extra(p, stat), Mathf.Clamp(v, -99999, 99999)); _g.Party.SetHp(p, Mathf.Max(1, hp)); _g.Party.SetMp(p, mp); }

        // ---- places
        /// The folder of a version of a place: its own, the one without the mark of the night, or the longest beginning of its name.
        public static string Folder(string world, string variant)
        {
            bool There(string s) => s.Length > 0 && GameData.Has($"PALWorld/{world}.cpk", $"{s}\\{s}.bsp"); if (There(variant)) return variant; string day = variant.Replace("Y", ""); if (There(day)) return day; for (int n = variant.Length - 1; n > 0; n--) if (There(variant.Substring(0, n))) return variant.Substring(0, n); return null;
        }
        /// Goes to a place without the way there. The script of the place comes after it and may put the leader somewhere else.
        public bool Go(string world, string variant) { string s = Folder(world, variant); if (s == null || _g.Loading || _g.Battle != null) return false; _g.CloseWindows(); _g.LoadScene(world, s, Land, variant); return true; }
        /// The same place once more, with everything the story now wants to have in it.
        public void Again() { SceneView v = _g.Scene; Vector3 at = _g.Player.transform.position; float yaw = _g.Player.Yaw; _g.CloseWindows(); _g.LoadScene(v.World, v.Scene, () => { _g.PlaceLeader(at); _g.Player.Face(yaw); }, v.Variant, keep: true); }
        /// Somebody or something that has ground beside it.
        void Land()
        {
            SceneView v = _g.Scene; var at = new List<Vector3>(); at.AddRange(v.Objects.Where(o => o.Saver).Select(o => o.Position)); at.AddRange(v.Npcs.Where(n => n.Visible && n.Talk).Select(n => n.Position)); at.AddRange(v.Npcs.Select(n => n.Position)); at.AddRange(v.Objects.Where(o => o.Visible).Select(o => o.Position)); at.AddRange(v.Monsters.Select(m => m.Home)); at.AddRange(v.Events.Select(Middle)); foreach (Vector3 p in at) if (Beside(p)) return; if (!v.Ground(_g.Player.transform.position).HasValue && !Somewhere(v)) Debug.LogWarning("[cheats] no ground to stand on in " + v.name);
        }
        /// Nothing stands in some rooms: the ground nearest to their middle then.
        bool Somewhere(SceneView v)
        {
            var at = new List<Vector3>(); Vector3 sum = Vector3.zero; foreach ((Vector3 a, Vector3 b, Vector3 c) in v.Floor.Pieces()) { Vector3 p = (a + b + c) / 3; if (Vector3.Cross(b - a, c - a).y == 0 || !v.Ground(p).HasValue) continue; at.Add(p); sum += p; }
            Vector3? best = null; float near = float.MaxValue; foreach (Vector3 p in at) { float far = (p - sum / at.Count).sqrMagnitude; if (far < near) { near = far; best = p; } }
            if (!best.HasValue) return false; _g.PlaceLeader(best.Value); return true;
        }
        public static Vector3 Middle(SceneEventView e) { if (e.Data.Points.Count == 0) return e.Data.Clump != null && e.Data.Clump.Frames.Count > 0 ? Space.V(e.Data.Clump.Frames[0].Local.Pos) : Vector3.zero; Vector3 s = Vector3.zero; foreach (Vec3 p in e.Data.Points) s += Space.V(p); return s / e.Data.Points.Count; }
        /// Puts the leader close to a point, where there is room to walk.
        public bool Beside(Vector3 p)
        {
            SceneView v = _g.Scene; float? g = v.Ground(p); if (!g.HasValue) { Vector3? near = v.Escape(p, 14); if (!near.HasValue) return false; _g.PlaceLeader(near.Value); return true; }
            p.y = g.Value; Vector3 best = p; for (int a = 0; a < 12; a++) { Vector3 q = v.Move(p, Quaternion.Euler(0, a * 30, 0) * Vector3.forward * 55, 14); if ((q - p).magnitude > (best - p).magnitude + 1) best = q; } if (best == p) { Vector3? near = v.Escape(p, 14); if (near.HasValue) best = near.Value; } _g.PlaceLeader(best); if (!_g.Rig.Scripted) _g.Rig.Follow(); return true;
        }
        public void Monsters(bool on) { foreach (SceneMonsterView m in _g.Scene.Monsters) _g.Scene.SetMonster(m.Data.Name, on); }

        // ---- fights
        public readonly List<int> Foes = new List<int>();
        public bool Fight() { if (Foes.Count == 0 || _g.Battle != null) return false; var s = new BattleSetup { CanLose = true }; s.Monsters.AddRange(Foes); _g.CloseWindows(); return _g.Fight(s, r => _g.Ui.Toast(r == BattleResult.Won ? "测试战斗：胜利" : r == BattleResult.Lost ? "测试战斗：失败" : "测试战斗：脱离")); }

        // ---- the variables that all scripts share: the first one is the progress of the main story
        public static readonly string[] Shared = ("主线进度 maze_var1 maze_var2 maze_var3 maze_var4 maze_var5 maze_var6 maze_var7 maze_var8 maze_var9 maze_var10 var_shu var_xia var_wu var_feng var_zi var_mo var_ming var_yan var_cha var_star npc_a npc_b npc_c npc_d npc_e npc_f npc_g var_zhu " +
            "var_shop031 var_shop010 var_shop032 var_shop021 var_shop012 var_shop034 var_shop037 var_shop004 var_shop024 var_shop025 var_shop005 var_shop035 var_shop026 var_shop006 var_shop027 var_shop007 var_shop029 var_shop009 var_shop030").Split(' ');
        public static string Named(int i) => i < Shared.Length ? Shared[i] : "变量 " + i;
    }
}
