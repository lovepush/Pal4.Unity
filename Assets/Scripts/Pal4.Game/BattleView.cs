// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Stage, camera and timing follow OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Pal4.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Row = Pal4.Core.CombatTables.Row;

namespace Pal4.Game
{
    /// What a fight starts with.
    public sealed class BattleSetup { public List<int> Monsters = new List<int>(), Seats = new List<int>(); public int First, Vip, VipTurns, VipResult = 1, Groups = 1; public readonly HashSet<int> Dazed = new HashSet<int>(); /* places in the list of those who begin in disorder */ public bool CanFlee = true, CanLose, Scripted, Quick; /* camera effects of the whole fight and of its start; without a name one of the usual ones is taken */ public string Stage = "", Music = "", Ground = "", Opening = ""; }
    public enum BattleResult { Won, Lost, Fled }

    /// Tells a round button whether the pointer lies over it (1) or holds it down (2).
    public sealed class BeadLook : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Action<int> Changed; bool _over, _down; public int State => _down ? 2 : _over ? 1 : 0; void Tell() => Changed?.Invoke(State); public void OnPointerEnter(PointerEventData e) { _over = !Fingers.By(e); Tell(); } public void OnPointerExit(PointerEventData e) { _over = false; Tell(); } public void OnPointerDown(PointerEventData e) { _down = true; Tell(); } public void OnPointerUp(PointerEventData e) { _down = false; Tell(); }
    }

    /// Shows a battle: loads the stage, plays the events of the rules and asks for commands.
    public sealed class BattleView : MonoBehaviour
    {
        static readonly Vector3[] PlayerPlaces = { new Vector3(-58, 0, 172), new Vector3(8, 0, 156), new Vector3(70, 0, 170) }, EnemyPlaces = { new Vector3(-92, 0, -102), new Vector3(41, 0, -148), new Vector3(161, 0, -91), new Vector3(-159, 0, -230), new Vector3(-34, 0, -272), new Vector3(126, 0, -218) };
        static readonly string[] Heads = { "tou1", "tou2", "tou4", "tou3" }, Busts = { "zhandoutianhe", "zhandoulinsha", "zhandoumengli", "zhandouziying" };
        sealed class Body { public Fighter F; public Actor Actor; public Vector3 Home; public float Yaw; public int Hp, Mp, Rage; public UnityEngine.UI.Image Icon; public bool Gone; /* when the next number may rise from it */ public float Next; /* bound or asleep, as far as it has been shown; on the ground although the rules have it alive again; about to get up; gone from the fight by flight */ public bool Held, Lying, Rising, Fled; }
        Main _g; Party _party; BattleSetup _setup; SceneView _stage; readonly Dictionary<Fighter, Body> _bodies = new Dictionary<Fighter, Body>(); BattleScore _score; Transform _ui, _numbers; LayoutView _main, _state, _console, _pick, _end; Text _autoText; public Battle Rules { get; private set; } public bool Auto, Ready, Quick, Opening; public string Waiting = ""; float _shake; Vector3 _eye, _look, _eyeTo, _lookTo; readonly List<Fighter> _mine = new List<Fighter>(); readonly Dictionary<int, Fighter> _reserve = new Dictionary<int, Fighter>(); readonly Text[] _names = new Text[3]; int _swap = -1;
        public static BattleView Begin(Main g, BattleSetup s, Action<BattleResult> done) { var v = new GameObject("battle").AddComponent<BattleView>(); v._g = g; v._setup = s; v._party = g.Party; v.StartCoroutine(v.Run(done)); return v; }

        // ---- life of a battle
        IEnumerator Run(Action<BattleResult> done)
        {
            _g.Ui.Prompt(""); _g.Ui.CloseTalk(); Quick = _setup.Quick || !_setup.Scripted && Options.Auto == 1; if (!Quick && !_setup.Scripted && Options.Auto == 3) { _g.Ui.Ask(Words(110, "是否自动战斗？"), 1); while (_g.Ui.MenuChoice < 0) { Controls c = _g.Input; if (c.Up || c.Left) _g.Ui.Highlight(_g.Ui.Focus - 1); if (c.Down || c.Right) _g.Ui.Highlight(_g.Ui.Focus + 1); if (c.Confirm) _g.Ui.Confirm(); if (c.Cancel) _g.Ui.MenuChoice = 1; yield return null; } Quick = _g.Ui.MenuChoice == 0; _g.Ui.CloseMenu(); }
            if (Quick) { yield return Hurry(done); yield break; }
            /* The original has no picture with a bar here: the field stands still until the fight is there. */ float began = Time.realtimeSinceStartup; /* the story may have made the picture dark before; then it stays dark until the fight is there, and after it until the story goes on */ bool dims = _g.Ui.Dims; if (_g.Scene != null && !dims) _g.Ui.Still(_g.Rig.Snapshot(_g.Rig.Camera.pixelWidth, _g.Rig.Camera.pixelHeight)); else if (!dims) _g.Ui.Fade(Color.black, true, 0.01f); yield return null; if (_g.Scene != null) _g.Scene.gameObject.SetActive(false); /* a story may have shown more of the party than the one who walks ahead; none of them belongs onto the fighting ground */ var seen = new List<Actor>(); for (int i = 0; i < 4; i++) { Actor a = _g.PlayerNow(i); if (a != null && a.Visible) { seen.Add(a); a.Visible = false; } }
            string stage = _setup.Stage.Length > 0 ? _setup.Stage : StageFor(_g); _stage = new GameObject("stage").AddComponent<SceneView>(); StartCoroutine(_stage.Load("CombatWorld/" + stage, stage, stage, _g.State)); while (!_stage.Done) yield return null; if (_stage.Error != null) Debug.LogError($"[battle] stage {stage}: {_stage.Error}");
            int n = 0; Muster(); int[] places = _mine.Count == 1 ? new[] { 1 } : new[] { 0, 1, 2 }; foreach (Fighter f in _mine) { int seat = places[n++]; Add(f, _g.ModelOf(f.Id - 1001), PlayerPlaces[seat], seat == 2 ? 206f : 180f); if (_setup.First == 2) _bodies[f].Actor.Face(0); yield return null; }
            foreach ((Fighter f, int wish) in Foes()) if (Rules.Enter(f, wish)) { Seat(f); yield return null; }
            Rules.Start(_setup.First); Rules.Daze(); BuildUi(); Look(null, null); _eye = _eyeTo; _look = _lookTo; _g.Rig.Closer = Options.Near ? 0.16f : 0; EffectView ground = Watch(_setup.Ground, "CA9", "CA10", "CA11"), open = _setup.First == 1 ? Watch("CA1") : _setup.First == 2 ? Watch("CA2") : Watch(_setup.Opening, "CA3", "CA4", "CA5");
            if (_setup.Music.Length > 0) _g.Sound.PlayMusic(_setup.Music); else _g.CombatMusic(stage); _g.Sound.Effect("WA14", 1); if (!_g.Ui.Unstill(0.45f)) _g.Ui.Lighten(0.4f); Debug.Log($"[battle] begins after {Time.realtimeSinceStartup - began:0.00} s"); _ui.gameObject.SetActive(false); Ready = Opening = true; Debug.Log($"[battle] {stage}: {string.Join(",", _setup.Monsters)}, ground {ground?.name}, opening {open?.name}");
            float limit = Time.time + 9; yield return null; while (open != null && !open.Finished && Time.time < limit && !_g.Input.Confirm && !_g.Input.Cancel && !(_g.Touching && _g.Input.Click)) yield return null; if (open != null) { open.Cut(); Destroy(open.gameObject); } Opening = false; _ui.gameObject.SetActive(true); yield return null;
            if (_setup.Groups > 1) Hint(Words(256, "混战怪物%d队").Replace("%d", _setup.Groups.ToString()), 120, 4); else if (_setup.First != 0) Hint(_setup.First == 1 ? "我方先攻" : "遭到偷袭");
            float quiet = 0; while (!Rules.Over)
            {
                Fighter f = Rules.Advance(Mathf.Min(0.05f, Time.deltaTime) * 1000); Icons(); if (f == null && Rules.Events.Count > 0) { _liveLoop = true; yield return Play(); _liveLoop = false; quiet = 0; continue; } if (f == null) { quiet += Time.deltaTime; if (quiet > 60) { Debug.LogError("[battle] nobody can act"); break; } yield return null; continue; } quiet = 0;
                if (f.IsPlayer && _bodies.TryGetValue(f, out Body tb) && Mathf.Abs(Mathf.DeltaAngle(tb.Actor.Yaw, tb.Yaw)) > 1f) tb.Actor.Turn(tb.Yaw);
                bool able = Rules.BeginTurn(f); _liveLoop = true; yield return Play(); _liveLoop = false; if (!able || Rules.Over) continue; if (f.IsPlayer && !StatusRules.ActsAlone(f) && !Auto) yield return Command(f); else Rules.Decide(f); _liveLoop = true; yield return Play(); _liveLoop = false; Sync();
            }
            Unwatch(); Look(null, null); yield return new WaitForSeconds(0.3f); BattleResult r = Result; if (r == BattleResult.Won) Watch("CA47"); yield return Finish(r);
            if (r == BattleResult.Lost && !_setup.CanLose)
            {
                Destroy(_stage.gameObject);
                yield return GameOverScreen();
                if (_ui != null) Destroy(_ui.gameObject);
                Leave(); done(r); yield break;
            }
            _g.Ui.Fade(Color.black, true, 0.35f); while (_g.Ui.Fading) yield return null; Destroy(_stage.gameObject); if (_ui != null) Destroy(_ui.gameObject); if (_g.Scene != null) _g.Scene.gameObject.SetActive(true); foreach (Actor a in seen) if (a != null) a.Visible = true; Leave(); if (!dims) _g.Ui.Fade(Color.black, false, 0.35f); done(r);
        }
        void Leave() { _g.Rig.Closer = 0; _g.Rig.Shake = Vector3.zero; if (!Quick) _g.Rig.Follow(); Debug.Log($"[battle] {Result}, score {_score.Total}, turns {Rules.All.Sum(f => f.TurnCount)}"); Destroy(gameObject); }
        BattleResult Result => Rules.Fled ? BattleResult.Fled : Rules.Won ? BattleResult.Won : BattleResult.Lost;
        void Muster()
        {
            Rules = new Battle(_party.Tables, new System.Random().Next, _party) { CanFlee = _setup.CanFlee, Vip = _setup.Vip, VipTurns = _setup.VipTurns, VipResult = _setup.VipResult, AsksForJoint = true, Blows = BlowsOf, Favor = (a, b) => _g.State.Get($"favor/{a.Id - 1001}/{b.Id - 1001}", 0) }; _score = new BattleScore(_party.Tables);
            foreach (int p in _party.Order()) { Fighter f = _party.Fighter(p); if (_mine.Count == 3) { _reserve[p] = f; continue; } Rules.Join(f); _mine.Add(f); }
        }
        /// All monsters of the fight with the places they wish. Those whose place nobody else has taken come first, as in the original; the others get what is free or wait.
        List<(Fighter, int)> Foes()
        {
            var first = new List<(Fighter, int)>(); var rest = new List<(Fighter, int)>(); var taken = new HashSet<int>(); for (int i = 0; i < _setup.Monsters.Count; i++)
            {
                Fighter f; try { f = Pal4.Core.Fighter.Monster(_party.Tables, _setup.Monsters[i]); } catch (ArgumentException e) { Debug.LogError("[battle] " + e.Message); continue; } f.Dazed = _setup.Dazed.Contains(i);
                int wish = i < _setup.Seats.Count ? _setup.Seats[i] : _setup.Monsters.Count == 1 ? 1 : -1; if (wish >= 0 && wish < EnemyPlaces.Length && taken.Add(wish)) first.Add((f, wish)); else rest.Add((f, -1));
            }
            first.AddRange(rest); return first;
        }
        IEnumerator Finish(BattleResult r)
        {
            foreach (Fighter f in _mine.Concat(_reserve.Values)) _party.Store(f); _g.Sound.PlayMusic(r == BattleResult.Lost ? "wa16" : "wa15", 0.1f, true); if (r == BattleResult.Won) { yield return Ending(); yield break; }
            if (r == BattleResult.Lost)
            {
                _console?.gameObject.SetActive(false); _main?.gameObject.SetActive(false); _state?.gameObject.SetActive(false); if (_auto != null) _auto.gameObject.SetActive(false);
                Sprite lost = Atlas.Get("zi0", "zhangdoushibai");
                if (lost != null && _ui != null)
                {
                    Vector2 sz = Atlas.Size(lost);
                    UnityEngine.UI.Image img = _g.Ui.Picture(_ui.GetChild(0), lost, 400 - sz.x * 0.5f, 280 - sz.y * 0.5f, sz.x, sz.y);
                    img.name = "BattleLostBanner";
                    img.transform.SetAsLastSibling();
                    Waiting = "lost";
                    // Original combat_battle_end_dispatcher + ui_text_image_animation: opaque 0..3s, linear fade-out 3..4s, total 4.0s.
                    for (float t = 0; t < 4f && img != null; t += Time.deltaTime)
                    {
                        float a = t <= 3f ? 1f : Mathf.Clamp01(4f - t);
                        img.color = new Color(1, 1, 1, a);
                        yield return null;
                    }
                    Waiting = "";
                    if (img != null) Destroy(img.gameObject);
                }
                else { Hint("全员倒下"); yield return new WaitForSeconds(2.6f); }
                yield break;
            }
            Hint(Rules.VipTurns > 0 ? "战斗中止" : Words(270, "逃跑成功")); /* the place is empty when they have fled */ yield return new WaitForSeconds(_bodies.Values.Any(b => b.Fled) ? 0.6f : 1.6f);
        }
        /// Original PALIV_GAME_OVER state: full-screen black backdrop with ui.cpk\CombatOver.PNG fading smoothly to black over 5.0 seconds.
        IEnumerator GameOverScreen()
        {
            if (_ui == null) yield break;
            RectTransform full = (RectTransform)_ui;
            UnityEngine.UI.Image bg = _g.Ui.Picture(full, null, 0, 0, 0, 0);
            bg.name = "GameOverBackdrop";
            bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one; bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
            bg.color = Color.black; bg.raycastTarget = true; bg.transform.SetAsLastSibling();
            Sprite over = Atlas.File("CombatOver.PNG");
            Panorama pic = null;
            if (over != null)
            {
                /* the words and the blood between these two places keep their shape, the hills beside them become wider */
                pic = Panorama.On(bg.transform, over, 0.32f, 0.79f); pic.name = "GameOverImage";
            }
            Waiting = "gameover";
            const float total = 5f;
            for (float t = 0; t < total; t += Time.deltaTime)
            {
                if (pic != null) pic.color = new Color(1, 1, 1, Mathf.Clamp01(1f - t / total));
                yield return null;
            }
            if (pic != null) pic.color = new Color(1, 1, 1, 0);
            Waiting = "";
        }
        /// The quick fight: everybody acts alone behind a small window with a moving picture, the field stays in view. After very many turns both sides let go.
        IEnumerator Hurry(Action<BattleResult> done)
        {
            Muster(); /* nobody is there to answer an offer */ Rules.AsksForJoint = false; foreach ((Fighter f, int wish) in Foes()) Rules.Enter(f, wish); Rules.Start(_setup.First); Rules.Daze(); _ui = _g.Ui.Layer("battle", out RectTransform stage); LayoutView v = LayoutView.Open(_g.Ui, stage, "quickCombat"); _g.Sound.Effect("WA14", 1); Ready = true; Debug.Log("[battle] quick: " + string.Join(",", _setup.Monsters)); if (_setup.Groups > 1) Hint(Words(256, "混战怪物%d队").Replace("%d", _setup.Groups.ToString()), 120, 4);
            float shown = 0, step = 0; int turns = 0; while (!Rules.Over || shown < 1.6f)
            {
                shown += Time.deltaTime; v?.Image("tianhe1", Atlas.Get("gy0", (int)(shown * 6) % 2 == 0 ? "tianheb" : "tianhea")); for (step += Mathf.Min(0.2f, Time.deltaTime); step > 0.05f && !Rules.Over; step -= 0.05f)
                {
                    Fighter f = null; for (int i = 0; i < 5000 && f == null; i++) f = Rules.Advance(20); if (f == null || ++turns > 600) { Rules.Fled = true; Debug.LogWarning("[battle] quick fight without an end"); break; } if (Rules.BeginTurn(f)) Rules.Decide(f); while (Rules.Events.Count > 0) _score.See(Rules.Events.Dequeue());
                }
                yield return null;
            }
            v?.Close(); BattleResult r = Result; yield return Finish(r); if (r == BattleResult.Lost && !_setup.CanLose) yield return GameOverScreen(); Destroy(_ui.gameObject); Leave(); done(r);
        }
        /// The stage table names one fighting ground per world, some of them per floor.
        static string StageFor(Main g)
        {
            string world = g.Scene == null ? "" : g.Scene.World, best = "M01"; int floor = 0; string digits = g.Scene == null ? "" : new string(g.Scene.Scene.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray()); int.TryParse(digits, out floor); int top = -1; foreach (Row r in g.Party.Tables.All("CombatScene")) if (r.S("WORLD").Equals(world, StringComparison.OrdinalIgnoreCase) && r.I("FLOOR") <= floor && r.I("FLOOR") > top) { top = r.I("FLOOR"); best = r.S("COMBAT_SCENE"); } return best;
        }
        void Seat(Fighter f)
        {
            Add(f, f.Row.S("MA_MODEL"), EnemyPlaces[Mathf.Clamp(f.Place, 0, EnemyPlaces.Length - 1)], 0);
        }
        void Add(Fighter f, string model, Vector3 place, float yaw) { var b = new Body { F = f, Home = Space.V(place.x, 0, place.z), Yaw = yaw, Hp = f.Hp, Mp = f.Mp, Rage = f.Rage }; _bodies[f] = b; Dress(b, model); }
        void Dress(Body b, string model) { if (b.Actor != null) Destroy(b.Actor.gameObject); b.Actor = Actor.Create(model, _stage.transform, b.F.Name); b.Actor.Steps = false; b.Actor.Place(b.Home, b.Yaw); if (b.Actor.Model?.Clip("Z01") != null) { b.Actor.Idle = "Z01"; b.Actor.Play("Z01"); } if (b.F.IsPlayer) Arm(b.Actor, b.F.Id - 1001); Aura(b); }
        /// First and third hero hold the weapon left, the fourth right, the second one in each hand. Falls back to original default weapon when unarmed.
        void Arm(Actor a, int p) => Arm(_party, a, p);
        internal static void Arm(Party _party, Actor a, int p)
        {
            Row w = _party.WornRow(p, 0); int held = 0;
            if (w == null)
            {
                if (p == 1) { if (a.Hold(true, "WL01", "WL01", true)) held++; if (a.Hold(false, "WL01", "WL01", true)) held++; }
                else if (p == 2) { if (a.Hold(true, "WM01", "WM01", false)) held++; }
                else if (a.Hold(p != 3, "WTA", "WTA1", false)) held++;
                Debug.Log($"[battle] {a.name} holds {held} default weapon(s)"); return;
            }
            string model = w.S("EA_MODEL"), skin = w.S("EA_TEXTURE"); /* what a spell looks like on a sword, on a pair of blades and on an instrument */ string[] glows = { w.S("EA_EF1"), _party.Forge.Enchantment(_party.Worn(p, 0))?.S(p == 1 ? "PRA_EF3" : p == 2 ? "PRA_EF4" : "PRA_EF2") ?? "" }; string Or(string s) => s.Length > 0 ? s : model;
            if (p == 1) { if (a.Hold(true, Or(w.S("EA_LHAND")), skin, true, glows)) held++; if (a.Hold(false, Or(w.S("EA_RHAND")), skin, true, glows)) held++; }
            else if (a.Hold(p != 3, model, skin, false, glows)) held++;
            Debug.Log($"[battle] {a.name} holds {held} weapon(s): {w.S("EA_NAME")}");
        }
        /// Standalone stunt models (e.g. Tianhe archery 101T01..102T06) carry Wangshu (<120300) or Tianhe sword (>=120300) in the left hand, matching original combat_player_equipment.
        void ArmStunt(Actor stand, int p)
        {
            if (p == 0)
            {
                bool tianheSword = _g.State.Shared[0] >= 120300;
                stand.Hold(true, tianheSword ? "JQJA" : "JQ02A", tianheSword ? "JQJ1" : "JQ02", false);
                return;
            }
            Arm(stand, p);
        }
        static void Act(Actor a, int loops, params string[] clips) { foreach (string c in clips) if (c.Length > 0 && a.Play(c, loops)) return; }
        static bool Down(string idle) => idle == "Z10" || idle == "Z11";
        /// The strength comes first: the number rises and the strip fills, and only then the one who was weak, asleep or on the ground gets up.
        public const float GetsUp = 0.55f;
        IEnumerator GetUp(Body b)
        {
            if (b.Rising) yield break; b.Rising = true; _acting++; yield return new WaitForSeconds(GetsUp); b.Rising = false; _acting--; if (b.Actor == null || b.F.Dead) yield break;
            if (b.Lying) { b.Lying = false; b.Actor.Stop(); } RefreshIdle(b, true); Saw("up " + b.F.Name);
        }
        /// Is a number of healing for this one still to come in the action that is being shown?
        bool Healed(Body b) { foreach (BattleEvent x in Rules.Events) { if (!FollowsAction(x.Kind)) return false; if (x.Kind == BattleEventKind.Heal && x.Target == b.F) return true; } return false; }
        void RefreshIdle(Body b, bool up = false)
        {
            if (b == null || b.Actor == null) return;
            b.Actor.SetAlpha(b.F.Hidden ? 0.05f : 1f);
            if (!b.F.IsPlayer || !b.F.Active || b.Lying || b.Fled) return;
            /* what has been shown counts, not what the rules know already: they are a whole action ahead */
            string want = b.Held && b.Actor.Model?.Clip("Z10") != null ? "Z10"
                : b.Hp <= b.F.MaxHp * 0.2f && b.Actor.Model?.Clip("Z11") != null ? "Z11"
                : b.Actor.Model?.Clip("Z01") != null ? "Z01" : b.Actor.Idle;
            if (!up && Down(b.Actor.Idle) && !Down(want)) { if (!b.Rising && !Healed(b)) StartCoroutine(GetUp(b)); want = b.Actor.Idle; }
            b.Actor.Idle = want;
            if (!b.Actor.Playing && !_returning.ContainsKey(b) && !b.Actor.Moving && !string.Equals(b.Actor.Action, want, StringComparison.OrdinalIgnoreCase)) b.Actor.Play(want);
        }
        void Sync() { foreach (Body b in _bodies.Values) { b.Held = Bound(b.F); b.Hp = b.F.Hp; b.Mp = b.F.Mp; b.Rage = b.F.Rage; RefreshIdle(b); if (_acting == 0 && b.F.IsPlayer && b.Actor != null) b.Actor.Armed(true); } Panels(); }

        // ---- camera
        /* who acts and whom it is meant for, everybody in the picture: for the depth of field */ Body _doing, _meant; public Actor Doer => _doing?.Actor; public Actor MeantFor => _meant?.Actor; public IEnumerable<Actor> Standing { get { foreach (Body b in _bodies.Values) if (!b.Gone && b.Actor != null) yield return b.Actor; } }
        void Look(Body a, Body b)
        {
            _doing = a; _meant = b;
            float tall = 0; foreach (Body x in _bodies.Values) if (!x.F.IsPlayer && !x.Gone) tall = Mathf.Max(tall, x.Actor.Height); float far = (Options.Near ? 400 : 452) * Mathf.Clamp(1 + (tall - 130) / 420, 1, 1.45f); _lookTo = Space.V(13, 20 + Mathf.Clamp((tall - 130) * 0.16f, 0, 45), -2); _eyeTo = _lookTo + CameraRig.Offset(178, 14, far); if (a == null || tall > 260) return; Vector3 m = b == null || b == a ? a.Actor.transform.position : (a.Actor.transform.position + b.Actor.transform.position) / 2; m.y = 35; _lookTo = Vector3.Lerp(_lookTo, m, 0.55f); _eyeTo = _lookTo + CameraRig.Offset(178 + (a.F.IsPlayer ? -14 : 12), 13, b == null || b == a ? 330 : 390);
        }
        /// Starts a camera effect: the named one, or without it one of the others.
        EffectView Watch(string name, params string[] others)
        {
            name = name ?? ""; int dot = name.LastIndexOf('.'); if (dot > 0) name = name.Substring(0, dot); if ((name.Length == 0 || EffectView.Document(name) == null) && others.Length > 0) name = others[UnityEngine.Random.Range(0, others.Length)]; return EffectView.Document(name) == null ? null : EffectView.Create(name, _stage.transform, Space.V(0, 1, 1), Quaternion.identity, 1, 1);
        }
        /// While a member waits for an order the picture shows them from the front.
        EffectView _watch; void Watch(Body b)
        {
            if (_watch != null || b == null) return; string name = "CA" + (15 + b.F.Id - 1001); if (EffectView.Document(name) == null) return; Transform t = b.Actor.transform; _watch = EffectView.Create(name, _stage.transform, t.position, t.rotation * Quaternion.AngleAxis(180, Vector3.up), 1, 1); _watch?.Target("T1", () => t == null ? Vector3.zero : t.position);
        }
        void Unwatch() { if (_watch == null) return; _watch.Cut(); Destroy(_watch.gameObject); _watch = null; }
        /* a spell, an art or a joint attack is under way, of either side: the bars stand still until it is over */ bool _casting; public bool Casting => _casting && _liveLoop; bool _liveLoop;
        /// Original engine keeps advancing gauges during the animations of blows whenever no other actor is already ready at full gauge.
        void TickGauges()
        {
            if (!_liveLoop || !Ready || Quick || Opening || Rules == null || Rules.Over) return;
            if (Waiting.Length > 0) return; if (_casting) { Icons(); return; }
            foreach (Fighter f in Rules.All) if (f.Active && f.Gauge >= CombatFormulas.FullGauge) { Icons(); return; }
            Rules.Advance(Mathf.Min(0.05f, Time.deltaTime) * 1000f);
            Icons();
        }
        /* for the tests */ public int Swallowed { get; private set; } void LateUpdate() { if (Waiting != "command" && (_g.Input.Confirm || _g.Input.Click)) _struck = Time.unscaledTime; TickGauges(); TickHandy(); Blink(); if (_tip != null && (_tipLeft -= Time.deltaTime) <= 0) { _tip.Close(); _tip = null; } if (!Ready || Quick) return; float k = 1 - Mathf.Exp(-4 * Time.deltaTime); _eye = Vector3.Lerp(_eye, _eyeTo, k); _look = Vector3.Lerp(_look, _lookTo, k); _shake = Mathf.MoveTowards(_shake, 0, Time.deltaTime * 14); Vector3 s = UnityEngine.Random.insideUnitSphere * _shake; _g.Rig.Shake = s; if (Seen is (Vector3, Vector3) v) _g.Rig.Fix(v.Item1, v.Item2); else _g.Rig.Fix(_eye + s, _look + s); } /* for the tests: from where and to where the picture is taken */ public (Vector3 eye, Vector3 look)? Seen; public SceneView Ground => _stage;

        // ---- playing events
        readonly Dictionary<Body, Coroutine> _returning = new Dictionary<Body, Coroutine>();
        void StopReturn(Body b) { if (b != null && _returning.TryGetValue(b, out Coroutine c)) { if (c != null) StopCoroutine(c); _returning.Remove(b); } }
        void StartReturn(Body b)
        {
            if (b == null || b.Gone || b.Fled || b.Lying || !b.F.Active || b.Actor == null) return;
            if (_returning.ContainsKey(b)) return;
            Vector3 at = b.Actor.transform.position, d = b.Home - at; d.y = 0;
            if (d.sqrMagnitude <= 1f) { b.Actor.Turn(b.Yaw); return; }
            _returning[b] = StartCoroutine(RunBack(b));
        }
        IEnumerator RunBack(Body b)
        {
            Actor a = b.Actor; Vector3 from = a.transform.position, d = b.Home - from; d.y = 0;
            float time = RunTime(d.magnitude), yaw = Space.YawOf(d);
            a.CancelMove(); Act(a, 0, "Z02", "C03", "C02");
            for (float t = 0; ;)
            {
                yield return null;
                if (a == null || b.Gone || !b.F.Active) break;
                float turn = 1300 * Time.deltaTime, was = t; t += Time.deltaTime; bool there = t >= time;
                a.transform.position = there ? b.Home : Vector3.Lerp(from, b.Home, t / time);
                a.Face(Mathf.MoveTowardsAngle(a.Yaw, there ? b.Yaw : yaw, turn));
                if (there && was < time) a.Play(a.Idle);
                if (there && Mathf.Abs(Mathf.DeltaAngle(a.Yaw, b.Yaw)) < 0.5f) { a.Place(b.Home, b.Yaw); break; }
            }
            _returning.Remove(b); RefreshIdle(b);
        }
        static bool IsNews(BattleEventKind k) => k == BattleEventKind.StealItem || k == BattleEventKind.StealMoney || k == BattleEventKind.StealFailed || k == BattleEventKind.Purse;
        /// Has the action that is being shown still something else than news to tell?
        bool Counts() { foreach (BattleEvent x in Rules.Events) { if (!FollowsAction(x.Kind)) return false; if (!IsNews(x.Kind)) return true; } return false; }
        IEnumerator WaitReturn(Body b) { while (b != null && _returning.ContainsKey(b)) yield return null; }
        static bool FollowsAction(BattleEventKind k) => k == BattleEventKind.Damage || k == BattleEventKind.Heal || k == BattleEventKind.Mana || k == BattleEventKind.Miss || k == BattleEventKind.FendOff || k == BattleEventKind.Immune || k == BattleEventKind.StatusOn || k == BattleEventKind.StatusOff || k == BattleEventKind.Effect || k == BattleEventKind.Blow || k == BattleEventKind.Death || k == BattleEventKind.Revive || k == BattleEventKind.StealItem || k == BattleEventKind.StealMoney || k == BattleEventKind.StealFailed || k == BattleEventKind.Purse;
        IEnumerator Play()
        {
            Body mover = null, protector = null; _casting = false;
            IEnumerator ReleaseMover(bool waitAttackClip)
            {
                if (waitAttackClip && mover != null && mover.Actor != null && mover.Actor.Playing)
                {
                    float end = Time.time + 3f;
                    while (mover.Actor != null && mover.Actor.Playing && Time.time < end) yield return null;
                }
                if (mover != null) { StartReturn(mover); mover = null; }
                if (protector != null) { StartReturn(protector); protector = null; }
            }
            /* what was stolen or paid is told after the numbers of the blow: it takes its time, and the blow would only show when the action is over */
            var news = new Queue<BattleEvent>(); while (Rules.Events.Count > 0 || news.Count > 0)
            {
                BattleEvent e; if (news.Count > 0 && !Counts()) e = news.Dequeue(); else { e = Rules.Events.Dequeue(); _score.See(e); if (IsNews(e.Kind) && Counts()) { news.Enqueue(e); continue; } } if (e.Target != null && !_bodies.ContainsKey(e.Target)) { yield return Cleared(e.Target); Seat(e.Target); } Body a = e.Actor == null ? null : _bodies[e.Actor], t = e.Target == null ? null : _bodies[e.Target];
                if (e.Kind == BattleEventKind.Cast || e.Kind == BattleEventKind.Joint) _casting = true; switch (e.Kind)
                {
                    case BattleEventKind.Attack:
                        StopReturn(a);
                        if (e.Value == 0) yield return Approach(a, t);
                        else { Saw("again " + a.F.Name); float wait = Time.time + 2f; while (a.Actor != null && a.Actor.Playing && Time.time < wait) yield return null; Look(a, t); if (a.F.Ranged) yield return Front(a, t); }
                        mover = a; yield return Strike(a, t);
                        break;
                    case BattleEventKind.Joint:
                        Hint("合击"); StopReturn(a);
                        yield return Approach(a, t);
                        mover = a; yield return Strike(a, t);
                        break;
                    case BattleEventKind.Counter:
                        yield return ReleaseMover(true); yield return WaitReturn(t);
                        Told(a, "fangji"); StopReturn(a);
                        yield return Approach(a, t);
                        mover = a; yield return Strike(a, t);
                        break;
                    case BattleEventKind.JointOffer:
                        // Original engine starts returning the attacker to home while offering the joint attack prompt in parallel.
                        yield return ReleaseMover(true);
                        yield return Offer(e);
                        break;
                    case BattleEventKind.Protect:
                        Hint(Words(313, "援护")); StopReturn(a); protector = a;
                        {
                            Vector3 from = a.Actor.transform.position, to = t.Home + (t.F.IsPlayer ? Space.V(0, 0, -45) : Space.V(0, 0, 45)), d = to - from; d.y = 0;
                            if (d.sqrMagnitude > 4f)
                            {
                                float time = RunTime(d.magnitude); a.Actor.Face(Space.YawOf(d)); Act(a.Actor, 0, "Z02", "C03", "C02");
                                for (float k = 0; k < 1; k += Time.deltaTime / time) { a.Actor.transform.position = Vector3.Lerp(from, to, k); yield return null; }
                            }
                            a.Actor.Place(to, t.Yaw); a.Actor.Play(a.Actor.Idle);
                        }
                        break;
                    case BattleEventKind.Cast:
                        StopReturn(a);
                        if (e.Row.I("ACTTYPE") == 1 && t != null && t.F.IsPlayer != a.F.IsPlayer) mover = a;
                        yield return Cast(e, a, t);
                        break;
                    case BattleEventKind.Item: yield return Use(e, a, t); break;
                    case BattleEventKind.Damage: t.Hp = Mathf.Max(CombatAids.Least(t.F), t.Hp - e.Value); Number(t, t.F.IsPlayer ? "RoleHpDec" : "MonsterHpDec", "-" + e.Value); if (t.F.IsPlayer || e.Critical) _g.Rumble(e.Critical ? 0.6f : 0.25f, e.Critical ? 0.9f : 0.4f, e.Critical ? 0.35f : 0.18f); if (e.Critical) { _shake = 5; Hint("会心一击"); Fx("EFF3", t, turn: Quaternion.identity); /* the original gives this one a place only, no direction */ } if (t.Hp > 0 && e.Id == 0) { t.Lying = false; Act(t.Actor, 1, "Z04"); Voice(t, 1); } RefreshIdle(t); Panels(); yield return Rest(0.28f); break;
                    case BattleEventKind.Heal: t.Hp = Mathf.Min(t.F.MaxHp, t.Hp + e.Value); Number(t, "HpInc", "+" + e.Value); if (t.Lying) StartCoroutine(GetUp(t)); else RefreshIdle(t); Panels(); yield return Rest(0.25f); break;
                    case BattleEventKind.Blow: { Volley v = _volley; yield return Until(() => v == null || v.Struck > e.Value || v.Over(), 10); break; }
                    case BattleEventKind.Effect: Fx(e.Row.S("EF1"), t, e.Row.S("BIND1")); Told9132++; break;
                    case BattleEventKind.Mana: t.Mp = Mathf.Clamp(t.Mp + e.Value, 0, t.F.MaxMp); if (e.Value > 0) Number(t, "MpInc", "+" + e.Value); Panels(); yield return Rest(0.2f); break;
                    case BattleEventKind.Miss: Act(t.Actor, 1, "Z06"); Told(t, "luokong"); yield return Rest(0.3f); break; case BattleEventKind.FendOff: Act(t.Actor, 1, "Z05"); Fx("EFF4", t); yield return Rest(0.2f); break; case BattleEventKind.Immune: Told(t, "mianyi"); yield return Rest(0.2f); break;
                    case BattleEventKind.Death: t.Hp = 0; StopReturn(t); if (Rules.Events.Any(x => x.Kind == BattleEventKind.Blow)) StartCoroutine(Fall(t)); else yield return Fall(t); break;
                    case BattleEventKind.Revive: /* the healing that follows is told by its own event, and until then nobody stands; auto-revive restores full HP at once */
                    {
                        bool more = Healed(t); t.Hp = Mathf.Max(1, e.Value); t.Gone = false; t.Lying = true; t.Actor.Visible = true; if (e.Actor == e.Target) { Fx("TX3", t); Number(t, "HpInc", "+" + t.Hp); } if (more) break; Panels(); StartCoroutine(GetUp(t)); yield return new WaitForSeconds(0.4f); break;
                    }
                    case BattleEventKind.Flee: Hint(a.F.IsPlayer ? Words(270, "逃跑成功") : Words(259, "敌人逃跑")); if (a.F.IsPlayer) yield return Leap(); else { Fx("EFF6", a); a.Actor.Visible = false; a.Gone = true; yield return new WaitForSeconds(0.5f); } break;
                    case BattleEventKind.FleeFailed: Hint(a.F.IsPlayer ? Words(271, "逃跑失败") : Words(269, "敌人逃跑失败")); if (a.F.IsPlayer) Act(a.Actor, 1, "Z18"); yield return new WaitForSeconds(0.6f); break;
                    case BattleEventKind.Enter: case BattleEventKind.Summon: Saw((e.Kind == BattleEventKind.Enter ? "enter " : "summon ") + t.F.Name); BuildIcon(t); Icons(); Fx("EFF7", t); yield return new WaitForSeconds(0.5f); break; case BattleEventKind.Transform: Dress(t, t.F.Row.S("MA_MODEL")); BuildIcon(t); yield return new WaitForSeconds(0.6f); break;
                    case BattleEventKind.StealItem: News(251, "获得%s ×%d", _g.ItemName(e.Id), e.Value); yield return new WaitForSeconds(0.9f); break; case BattleEventKind.StealMoney: News(194, "获得金钱×%d", e.Value); yield return new WaitForSeconds(0.9f); break; case BattleEventKind.Purse: if (e.Value > 0) News(194, "获得金钱×%d", e.Value); else News(267, "失去金钱×%d", -e.Value); yield return new WaitForSeconds(0.9f); break; case BattleEventKind.StealFailed: Hint(Words(268, "偷窃失败")); yield return new WaitForSeconds(0.5f); break; case BattleEventKind.StatusOn: Settle(t, e.Row); t.Held |= Bound(t.F); RefreshIdle(t); Panels(); break; case BattleEventKind.StatusOff: Calm(t, e.Row); t.Held &= Bound(t.F); RefreshIdle(t); Panels(); break;
                }
                // After the last sub-event of a strike/stunt (unless an in-place combo follows), immediately start returning the attacker and protector home.
                if (mover != null)
                {
                    BattleEvent next = Rules.Events.Count > 0 ? Rules.Events.Peek() : null;
                    bool keepHere = news.Count > 0 || next != null && (FollowsAction(next.Kind) || next.Kind == BattleEventKind.Attack && next.Value > 0 && next.Actor == mover.F);
                    if (!keepHere) yield return ReleaseMover(true);
                }
            }
            yield return ReleaseMover(true);
            { float until = Time.time + 6; while ((_acting > 0 || _shots.Exists(v => v != null && !v.Finished)) && Time.time < until) yield return null; _shots.Clear(); until = Time.time + 2.5f; while (_films.Exists(v => v != null && v.Filming) && Time.time < until) yield return null; foreach (EffectView v in _films) if (v != null) v.Cut(); _films.Clear(); }
            Look(null, null); yield return Home();
        }
        static bool Bound(Fighter f) => f.Status[1] == StatusRules.Bound || f.Status[1] == StatusRules.Asleep;
        /// The party leaps back out of the fight. The leap ends far behind their places: they are gone with it and do not come back to stand there.
        IEnumerator Leap()
        {
            var on = new List<Body>(); float far = 0; foreach (Fighter f in _mine) if (f.Active && _bodies.TryGetValue(f, out Body b)) { StopReturn(b); b.Fled = true; if (!b.Actor.Once("Z17")) continue; on.Add(b); far = Mathf.Max(far, b.Actor.Model.Clip("Z17").Animation.Duration); }
            const float Fade = 0.3f; for (float t = 0; t < far; t += Time.deltaTime) { float left = Mathf.Clamp01((far - t) / Fade); if (left < 1) foreach (Body b in on) b.Actor.SetAlpha(left * (b.F.Hidden ? 0.05f : 1)); yield return null; } foreach (Body b in on) b.Actor.Visible = false; if (far < 1.2f) yield return new WaitForSeconds(1.2f - far);
        }
        /// Whoever fell where the next one comes in has to be gone first.
        IEnumerator Cleared(Fighter f) { float until = Time.time + 6; while (Time.time < until && _bodies.Values.Any(b => !b.F.IsPlayer && b.F.Place == f.Place && !b.Gone && b.Actor != null && b.Actor.Visible)) yield return null; }
        IEnumerator Fall(Body t)
        {
            _acting++; t.Lying = false; Calm(t, null); t.Actor.SetAlpha(1f);
            if (t.Actor.Action.Equals("Z05", StringComparison.OrdinalIgnoreCase) && t.Actor.Playing) { float wait = Time.time + 0.6f; while (t.Actor != null && t.Actor.Playing && Time.time < wait) yield return null; }
            if (t.Actor.Model?.Clip("Z12") != null) t.Actor.Once("Z12"); else if (t.F.IsPlayer) t.Actor.Once("Z04");
            Voice(t, 2); Panels(); string last = t.F.IsPlayer ? "" : t.F.Row.S("EFF_FINAL_HIT"); if (last.Length > 0) { EffectView v = EffectView.Create(last, _stage.transform, t.Actor.transform.position, Quaternion.identity, 1, 1); Transform body = t.Actor.transform; v?.Target("T1", () => body.position); float until = Time.time + 5; while (v != null && !v.Finished && Time.time < until) yield return null; } yield return new WaitForSeconds(0.7f); if (!t.F.IsPlayer) { Fx("EFF6", t, "", Mathf.Clamp(t.Actor.Height / 90, 0.6f, 4)); yield return new WaitForSeconds(0.25f); t.Actor.Visible = false; t.Gone = true; } _acting--;
        }
        /// What one blow does to several bodies shows at once: only the last of it takes time.
        object Rest(float seconds) { if (Rules.Events.Count > 0) switch (Rules.Events.Peek().Kind) { case BattleEventKind.Damage: case BattleEventKind.Heal: case BattleEventKind.Mana: case BattleEventKind.Miss: case BattleEventKind.FendOff: case BattleEventKind.Immune: case BattleEventKind.StatusOn: case BattleEventKind.StatusOff: case BattleEventKind.Effect: case BattleEventKind.Blow: return null; } return new WaitForSeconds(seconds); }
        /// The blows of one action, as they fall.
        sealed class Volley { public int Struck; public Func<bool> Over = () => false; } Volley _volley; /* for the tests */ public int Told9132 { get; private set; } public int Struck => _volley?.Struck ?? 0;
        /// How many blows the marks of an action make; with the effects it starts, whose own marks strike as well. Without such an action the next name counts.
        static int Marked(string model, bool effects, params string[] actions)
        {
            foreach (string s in actions)
            {
                if (s.Length == 0 || !GameData.Has("palactor.cpk", $"{model}\\{s}.anm")) continue; byte[] b = GameData.Read("palactor.cpk", $"{model}\\{s}.amf"), d = GameData.Read("palactor.cpk", $"{model}\\{s}.amd"); if (Touch.ContainsKey(model + "\\" + s)) return 1; int n = 0; if (b != null) { var c = new ActionClip { Name = s }.With(b, d); foreach (ActionEvent e in ActorModel.Strikes(model, s, c.Events, float.MaxValue)) if (e.Name.StartsWith("atk")) n++; else if (effects && e.Name.StartsWith("ef") && !e.Name.StartsWith("efs")) n += EffectView.Strikes(c.Detail(e.Name, "ef")); } return Mathf.Max(1, n);
            }
            return 1;
        }
        /// When the hand is on the enemy, for a grip whose own effect tells of the blow only when the hand is back again: 凌空摘星 in both clothes. The sound and the flash of it are here as well.
        static readonly Dictionary<string, float> Touch = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase) { ["103\\T02"] = 0.8f, ["104\\T02"] = 0.8f };
        static bool Stands(string model, string move) => move.Length > 0 && GameData.Has("palactor.cpk", $"{model}{move}\\{model}{move}.dff") && GameData.Has("palactor.cpk", $"{model}{move}\\{move}.anm");
        static readonly string[] Hits = { "Z03", "J01", "C01" }; readonly Dictionary<(string, int, int), int> _blows = new Dictionary<(string, int, int), int>();
        static string[] Moves(Fighter f, string move, bool magic) => magic && f.IsPlayer ? new[] { "Z07", move, "X01", "Z03" } : new[] { move, "Z07", "X01", "Z03" };
        int BlowsOf(Fighter f, Row r, bool magic) => Own(f, r, magic) * (r == null ? 1 : Mathf.Max(1, EffectView.Strikes(r.S("TARGET_EF"))));
        int Own(Fighter f, Row r, bool magic)
        {
            string model = f.IsPlayer ? _g.ModelOf(f.Id - 1001) : f.Row.S("MA_MODEL"); var key = (model, r == null ? 0 : r.I("ID"), magic ? 1 : 0); if (_blows.TryGetValue(key, out int n)) return n;
            if (r == null) n = Marked(model, false, Hits); else { string move = r.S("ANIMATION"); n = !magic && f.IsPlayer && Stands(model, move) ? Marked(model + move, true, move) : Marked(model, true, Moves(f, move, magic)); } return _blows[key] = n;
        }
        /// A run in the fighting ground, there and back, has the same speed.
        const float Pace = 460; static float RunTime(float way) => Mathf.Clamp(way / Pace, 0.08f, 0.95f);
        /// Ensures every living body has returned to its own place and finished facing forward.
        IEnumerator Home()
        {
            foreach (Body b in _bodies.Values) if (!b.Gone && b.F.Active) StartReturn(b);
            while (_returning.Count > 0) yield return null;
        }
        /// A companion could join in: shown while the previous attacker runs back. Confirming or a click triggers it immediately.
        IEnumerator Offer(BattleEvent e)
        {
            if (Auto) { Rules.JointStrike(e.Actor, e.Target); yield break; }
            if (_main == null || !e.Actor.Active || !e.Target.Active) { Rules.DeclineJoint(); yield break; }
            _main.On("ImgJointAttackHint", true); _main.Front("ImgJointAttackHint"); Waiting = "joint"; bool yes = false;
            for (float t = 0; t < 1.2f && !yes; t += Time.deltaTime)
            {
                _main.Image("ImgJointAttackHint", Atlas.Get("youshang0", (int)(t * 8) % 2 == 0 ? "combathit1" : "combathit2"));
                yield return null;
                if (_g.Input.Cancel) break;
                yes = _g.Input.Confirm || _g.Input.Click;
            }
            _main.On("ImgJointAttackHint", false); Waiting = "";
            if (yes) { _joiner = e.Actor; Rules.JointStrike(e.Actor, e.Target); }
            else Rules.DeclineJoint();
        }
        /// Turns to somebody and waits until it is done: the action, its effects and the separate body of a stunt all take the direction from there.
        IEnumerator FrontPoint(Body a, Vector3 at) { if (a == null) yield break; Vector3 d = at - a.Actor.transform.position; d.y = 0; if (d.sqrMagnitude < 1f) yield break; a.Actor.TurnTo(at); float until = Time.time + 0.6f; while (a.Actor.Turning && Time.time < until) yield return null; if (a.Actor.Turning) a.Actor.Face(Space.YawOf(d)); }
        IEnumerator Front(Body a, Body t) { if (a == null || t == null || a == t) yield break; yield return FrontPoint(a, t.Actor.transform.position); }
        /// For the tests: how far the last one who struck, cast or threw looked past the target, in degrees.
        public float Astray { get; private set; } void Mark(Actor who, Body a, Body t) { if (t == null || a == t || t.F.IsPlayer == a.F.IsPlayer) return; Vector3 d = t.Actor.transform.position - who.transform.position; d.y = 0; if (d.sqrMagnitude < 1) return; Astray = Mathf.Abs(Mathf.DeltaAngle(who.Yaw, Space.YawOf(d))); Aims.Add($"{a.F.Name}->{t.F.Name} {Astray:0.0}"); } public readonly List<string> Aims = new List<string>();
        /// Runs up to one body width before the target; archers and players of instruments stay.
        IEnumerator Approach(Body a, Body t)
        {
            Look(a, t); if (a.F.Ranged || a == t) { yield return Front(a, t); yield return new WaitForSeconds(0.1f); yield break; } Vector3 from = a.Actor.transform.position, d = t.Actor.transform.position - from; d.y = 0; float len = Mathf.Max(0, d.magnitude - 45); Vector3 to = from + d.normalized * len; a.Actor.Face(Space.YawOf(d)); Act(a.Actor, 0, "Z02", "C03", "C02"); float time = RunTime(len);
            for (float k = 0; k < 1; k += Time.deltaTime / time) { a.Actor.transform.position = Vector3.Lerp(from, to, k); yield return null; } a.Actor.transform.position = to;
        }
        int _acting; readonly List<EffectView> _shots = new List<EffectView>(), _films = new List<EffectView>();
        /// Starts an effect. "hook_area" is the middle of the side, "hook_ef_pos" the ground under the actor, any other name a marked point of the body.
        EffectView Fx(string name, Body b, string bind = "", float scale = 1, Actor on = null, int loops = 1, Quaternion? turn = null)
        { if (!string.IsNullOrEmpty(name)) Saw($"fx {name} on {b?.F.Name}");
            if (string.IsNullOrEmpty(name) || b == null || EffectView.Document(name) == null) return null; /* the game names some effects it does not have */ Actor a = on != null ? on : b.Actor; if (bind.Equals("hook_area", StringComparison.OrdinalIgnoreCase)) return EffectView.Create(name, _stage.transform, b.F.IsPlayer ? Space.V(8, 0, 156) : Space.V(41, 0, -148), Quaternion.identity, scale, loops)?.Target("T1", () => b.Home).Loose();
            Transform h = bind.Length == 0 || bind.Equals("hook_ef_pos", StringComparison.OrdinalIgnoreCase) ? null : a.Hook(bind); if (h != null) return EffectView.Create(name, h, h.position, h.rotation * Space.Euler(new Vec3(90, 0, 0)), scale, loops)?.Target("T1", () => a == null ? b.Home : a.transform.position).Loose();
            Vector3 p = a.transform.position; p.y = 2; return EffectView.Create(name, _stage.transform, p, turn ?? a.transform.rotation, scale, loops)?.Target("T1", () => a == null ? b.Home : a.transform.position).Loose();
        }
        /// Follows an action and does what its marks say. A blow falls at every ATK of the action and, for skills, of an effect it has started.
        IEnumerator Marks(Actor who, Body b, Action blow, bool effects = true, int want = 1)
        {
            ActionClip c = who.Model?.Clip(who.Action); int struck = 0; void Blow() { struck++; Saw("blow"); blow(); } who.Armed(true); Saw("does " + who.Action); float touch = c != null && Touch.TryGetValue(who.Model.Id + "\\" + c.Name, out float when) ? when : -1; if (touch >= 0) effects = false; if (c == null || !who.Playing) { yield return new WaitForSeconds(0.3f); Blow(); yield break; } _acting++; var on = new EffectView[5]; bool hidden = false; float t = 0, end = c.Animation.Duration; int next = 0; /* an action that hides the weapon does so only as long as it lasts: whoever stands or is struck meanwhile has it in the hand again, however long the effects still take */ bool Left() => who == b.Actor && (t >= end || !string.Equals(who.Action, c.Name, StringComparison.OrdinalIgnoreCase)); void Back() { if (!hidden || who == null || !Left()) return; hidden = false; who.Armed(true); }
            /* some marks lie at the very end of the action or behind it (the second clothes are quicker than the first): they count when it is over, else what they should end would stay for ever */
            for (bool over = false; !over && who != null;)
            {
                over = t >= end; if (touch >= 0 && (t >= touch || over)) { touch = -1; Blow(); } for (; next < c.Events.Count && (over || c.Events[next].Time <= t); next++)
                {
                    string n = c.Events[next].Name; if (n.StartsWith("atk")) Blow(); else if (n == "wphide" || n == "wpshow") { hidden = n == "wphide" && !Left(); who.Armed(!hidden); }
                    else if (n.StartsWith("efs") && int.TryParse(n.Substring(3), out int k) && k >= 0 && k < 5) { if (on[k] != null) Destroy(on[k].gameObject); on[k] = null; }
                    else if (n.StartsWith("ef") && int.TryParse(n.Substring(2), out k) && k >= 0 && k < 5) { if (on[k] != null) Destroy(on[k].gameObject); EffectView v = on[k] = Fx(c.Detail(n, "ef"), b, c.Detail(n, "bind"), 1, who); if (v != null) { v.Released = false; _films.Add(v); if (effects) v.Message = m => { if (m.Equals("ATK", StringComparison.OrdinalIgnoreCase)) Blow(); }; } }
                }
                Back(); if (!over) { yield return null; t += Time.deltaTime; }
            }
            Back(); float wait = 0; while (struck < want && wait < 8 && on.Any(v => v != null && !v.Finished && !v.Idle)) { yield return null; wait += Time.deltaTime; } foreach (EffectView v in on) if (v != null) v.Released = true; if (hidden && who != null) who.Armed(true); if (struck == 0) Blow(); Saw("done"); _acting--;
        }
        IEnumerator Until(Func<bool> done, float seconds) { float end = Time.time + seconds; while (!done() && Time.time < end) yield return null; }
        IEnumerator Strike(Body a, Body t)
        {
            Mark(a.Actor, a, t); Act(a.Actor, 1, Hits); var v = _volley = new Volley(); bool done = false; v.Over = () => done; IEnumerator Run() { yield return Marks(a.Actor, a, () => { v.Struck++; Landed++; Voice(a, 3); }, false); done = true; } StartCoroutine(Run()); yield return Until(() => v.Struck > 0, 8);
        }
        /// Spells and stunts: the caster's action, then the effect on everyone who is meant; its own ATK is the moment of the numbers.
        IEnumerator Cast(BattleEvent e, Body a, Body t)
        {
            int reach = e.Row.I("TARGET"); bool magic = e.Value == 1;
            Name(e.Row.S("NAME"));
            if (e.Row.I("ACTTYPE") == 1 && t != null && t.F.IsPlayer != a.F.IsPlayer) yield return Approach(a, t);
            else
            {
                Look(a, t);
                if (t != null && reach >= 3) yield return FrontPoint(a, t.F.IsPlayer ? Space.V(8, 0, 156) : Space.V(41, 0, -148));
                else if (t != null && t != a) yield return Front(a, t);
            }
            string move = e.Row.S("ANIMATION"), big = a.Actor.Model == null ? "" : a.Actor.Model.Id + move; Actor who = a.Actor, stand = null;
            if (!magic && move.Length > 0 && a.F.IsPlayer && GameData.Has("palactor.cpk", $"{big}\\{big}.dff")) { stand = Actor.Create(big, _stage.transform, big); if (stand.Model?.Clip(move) == null) { Destroy(stand.gameObject); stand = null; } else { stand.Place(a.Actor.transform.position, a.Actor.Yaw); ArmStunt(stand, a.F.Id - 1001); a.Actor.Visible = false; who = stand; } }
            Mark(who, a, t); Act(who, 1, stand != null ? new[] { move, "Z07" } : Moves(a.F, move, magic));
            string fx = e.Row.S("TARGET_EF"), bind = e.Row.S("TARGET_BIND"); int each = EffectView.Strikes(fx); bool dead = Rules.ForDead(e.Row, "ATTACHED_SKILL"); var v = _volley = new Volley(); bool done = false, endAct = false; var mine = new List<EffectView>(); v.Over = () => done && (endAct || mine.All(x => x == null || x.Finished));
            /* every blow of the caster starts the effect on those who are meant; the marks of the effect are the moments of the numbers */
            void Land()
            {
                if (fx.Length == 0 || t == null) { v.Struck++; Landed++; return; }
                var on = new List<Body>();
                if (reach >= 3 && !bind.Equals("hook_area", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (Body x in _bodies.Values) if (!x.Gone && x.F.IsPlayer == t.F.IsPlayer && (dead ? x.F.Dead : (x.F.Active || x.Hp > 0))) on.Add(x);
                    if (on.Count == 0) on.Add(t);
                }
                else on.Add(t);
                EffectView first = null;
                foreach (Body x in on)
                {
                    EffectView s = Fx(fx, x, bind); if (s == null) continue; mine.Add(s); _shots.Add(s); _films.Add(s);
                    if (first == null)
                    {
                        first = s;
                        s.Message = m =>
                        {
                            if (m.Equals("ATK", StringComparison.OrdinalIgnoreCase)) { if (each > 0) v.Struck++; Landed++; }
                            else if (m.Equals("ENDACT", StringComparison.OrdinalIgnoreCase)) endAct = true;
                        };
                    }
                }
                if (first == null || each == 0) { v.Struck++; Landed++; }
                if (first != null) Look(t, null);
            }
            IEnumerator Run() { yield return Marks(who, a, Land, true, Own(a.F, e.Row, magic)); done = true; if (stand != null) { Destroy(stand.gameObject); a.Actor.Visible = true; } } StartCoroutine(Run()); yield return Until(() => v.Struck > 0 || v.Over(), 14);
        }
        /// Medicine works at the mark of the action. What is meant for the enemy flies there first, or works after its delay; the light of the blow is for the enemy alone.
        IEnumerator Use(BattleEvent e, Body a, Body t)
        {
            Name(e.Row.S("PA_NAME")); Look(a, t); bool foe = t != null && t.F.IsPlayer != a.F.IsPlayer; if (foe) { yield return Front(a, t); Mark(a.Actor, a, t); } Act(a.Actor, 1, foe ? "Z09" : "Z08", "Z08", "Z07"); bool hit = false; StartCoroutine(Marks(a.Actor, a, () => hit = true)); yield return Until(() => hit, 6); if (!foe) yield break;
            if (e.Row.I("PA_ATK_TYPE") != 0) { Fx("EFF15", a); yield return new WaitForSeconds(Mathf.Clamp(e.Row.F("PA_ATK_DELAY"), 0, 5)); } else { Fx("EFF13", a); yield return Throw(e.Row, a, t); }
            bool all = e.Row.I("TARGET") >= 3; foreach (Body x in _bodies.Values.ToList()) if (x == t || all && !x.Gone && x.F.IsPlayer == t.F.IsPlayer && x.Hp > 0) { EffectView v = Fx("EFF14", x, "hook_ef_chest"); if (v != null) _shots.Add(v); }
        }
        /// The thing leaves the hand at three fifths of the height and flies level.
        public int Thrown { get; private set; } IEnumerator Throw(Row r, Body a, Body t)
        {
            string model = r.S("PA_MODEL"); if (!GameData.Has("palobject.cpk", $"{model}\\{model}.dff")) yield break; Actor o = Actor.Create("@" + model, _stage.transform, r.S("PA_NAME")); SceneView.Skin(o, model, r.S("PA_TEXTURE")); Vector3 from = a.Actor.transform.position, way = t.Actor.transform.position - from; from.y += a.Actor.Height * 0.6f; o.Place(from, a.Actor.Yaw); Thrown++;
            float time = way.magnitude / 600; for (float k = 0; k < time; k += Time.deltaTime) { o.transform.position = from + way * (k / time); yield return null; } Destroy(o.gameObject);
        }
        /// Effects of states: one when it takes hold, one that stays until it wears off.
        readonly Dictionary<(Body, int), EffectView> _states = new Dictionary<(Body, int), EffectView>();
        void Settle(Body b, Row s, bool again = false) { if (s == null || b == null) return; if (!again) Fx(s.S("EF1"), b, s.S("BIND1")); if (s.S("EF").Length == 0) return; Calm(b, s); EffectView v = Fx(s.S("EF"), b, s.S("BIND"), 1, null, 0); if (v != null) { if (v.transform.parent == _stage.transform) v.transform.SetParent(b.Actor.transform, true); _states[(b, s.I("ID"))] = v; } }
        /// Ends the lasting effect of one state, or of all.
        void Calm(Body b, Row s) { foreach (var k in _states.Keys.Where(k => k.Item1 == b && (s == null || k.Item2 == s.I("ID"))).ToList()) { if (_states[k] != null) Destroy(_states[k].gameObject); _states.Remove(k); } }
        /// 1 when hurt, 2 when falling, 3 when striking.
        void Voice(Body b, int which) { if (b?.F.Row == null) return; string s = b.F.Row.S("SOUND_WOUNDED" + which); int d = s.LastIndexOf('.'); if (s.Length > 0) _g.Sound.Effect(d > 0 ? s.Substring(0, d) : s, 1); }
        /// What the original engine keeps on a body: an effect of its own name on the ground, for a few bosses one in each hand.
        void Aura(Body b)
        {
            string own = b.Actor.Model?.Id ?? ""; if (own.Length > 0 && EffectView.Document(own) != null) Fx(own, b, "hook_ef_bottom", 1, null, 0); if (b.F.IsPlayer) return; int id = b.F.Id; if (id == 2598 || id == 2599) { Fx(id == 2598 ? "H_B20" : "H_B21", b, "hook_ef_bottom", 1, null, 0); return; }
            string hand = id == 2592 ? "EFF20" : id >= 2603 && id <= 2606 ? "EFF" + (21 + id - 2603) : ""; if (hand.Length > 0) foreach (string h in new[] { "hook_ef_lhand", "hook_ef_rhand" }) Fx(hand, b, h, 1, null, 0);
        }

        // ---- windows
        void BuildUi()
        {
            RectTransform full = _g.Ui.Layer("battle", out RectTransform stage); _ui = full; _numbers = Ui.Box("numbers", stage); Ui.Place((RectTransform)_numbers, 0, 0, 800, 600); _main = LayoutView.Open(_g.Ui, stage, "CombatMainWindow"); _state = LayoutView.Open(_g.Ui, stage, "CombatRoleState"); _console = LayoutView.Open(_g.Ui, stage, "CombatActionConsoleWindow"); foreach (string s in new[] { "PanelMonsterInfo", "ImgJointAttackHint" }) _main?.On(s, false); for (int i = 1; i <= 6; i++) { _main?.On("StaticMonster" + i, false); _main?.On("StaticRole" + i, false); }
            _console?.gameObject.SetActive(false); for (int i = 0; i < 3; i++) { bool on = i < _mine.Count; _state?.On("ImageFrame" + (i + 1), on); int n = i; if (on && _g.Cheats.Kind != CheatKind.None) Holds(i + 1); _state?.On("BtnSubstitution" + (i + 1), on && _reserve.Count > 0); _state?.Click("BtnSubstitution" + (i + 1), () => _swap = n); if (on) Portrait(i); }
            _auto = _g.Ui.Picture(stage, Atlas.Bead(0), 735, 394, 58, 58); if (_auto.sprite == null) _auto.color = new Color(0.25f, 0.35f, 0.7f, 0.9f); _auto.name = "auto"; _auto.raycastTarget = true; _auto.alphaHitTestMinimumThreshold = _auto.sprite == null ? 0 : 0.5f; var press = _auto.gameObject.AddComponent<Button>(); press.navigation = new Navigation { mode = Navigation.Mode.None }; press.transition = Selectable.Transition.None; press.onClick.AddListener(() => { Ui.Heard(); ToggleAuto(); }); var look = _auto.gameObject.AddComponent<BeadLook>(); look.Changed = PaintAuto; _autoText = _g.Ui.Words(_auto.transform, "自动", 0, 0, 58, 57, 19, TextAnchor.MiddleCenter); for (int i = 0; i < 2; i++) { _autoEdge[i] = _autoText.gameObject.AddComponent<Outline>(); _autoEdge[i].effectDistance = i == 0 ? new Vector2(1, 0.5f) : new Vector2(0.5f, -1); } PaintAuto(0);
            foreach (Body b in _bodies.Values) BuildIcon(b); Panels(); Icons(); Edges e = Edges.Of(stage); if (_main != null) e.Keep(_main.At("StaticActionSequence"), "rt").Keep(_main.At("guai"), "lt").Keep(_main.At("guaishuliang"), "lt").Keep(_main.At("X"), "lt"); if (_console != null) e.Keep(_console.At("StaticControlPanel"), "r"); e.Keep(_auto.rectTransform, "rb").Then(s => Icons()); if (Fingers.Phone) Handy(e, stage);
            RectTransform band = _state?.At("PanelRoleState"); if (band != null) { e.Keep(band, "b"); var line = band.Find("picture") as RectTransform; UnityEngine.UI.Image i = line == null ? null : line.GetComponent<UnityEngine.UI.Image>(); if (i != null && i.sprite != null) { i.sprite = Atlas.Ends("gy0", "zhangdouditiao", 60); i.type = UnityEngine.UI.Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1; e.Keep(line, "h"); } else Debug.Log("[battle] the band stays as it is"); }
        }
        /// For fingers: the orders are drawn larger, and there are buttons for what a key does otherwise.
        UnityEngine.UI.Image _again; Text _againText; void Handy(Edges e, Transform stage)
        {
            RectTransform orders = _console?.At("StaticControlPanel"); float More = Fingers.Phone ? 1.3f * (Options.Buttons == 0 ? 0.9f : Options.Buttons == 1 ? 1 : 1.12f) : 1; _again = _g.Ui.Picture(stage, Atlas.Bead(0), 664, 394, 58, 58); if (_again.sprite == null) _again.color = new Color(0.25f, 0.35f, 0.7f, 0.9f); _again.name = "again"; _again.raycastTarget = true; var press = _again.gameObject.AddComponent<Button>(); press.navigation = new Navigation { mode = Navigation.Mode.None }; press.transition = Selectable.Transition.None; press.onClick.AddListener(() => { if (Waiting == "command") _g.AutoAgain = true; else { Ui.Heard(); _g.AutoCancel = true; } }); var look = _again.gameObject.AddComponent<BeadLook>(); look.Changed = n => { Sprite s = Atlas.Bead(n); if (s != null) _again.sprite = s; };
            _againText = _g.Ui.Words(_again.transform, "", 0, 0, 58, 57, 19, TextAnchor.MiddleCenter, new Color32(0xff, 0xff, 0xb4, 255)); for (int i = 0; i < 2; i++) { var o = _againText.gameObject.AddComponent<Outline>(); o.effectDistance = i == 0 ? new Vector2(1, 0.5f) : new Vector2(0.5f, -1); o.effectColor = new Color(0, 0, 0.1f, 0.95f); } _again.gameObject.SetActive(false);
            Vector2 at = orders != null ? orders.anchoredPosition : Vector2.zero, size = orders != null ? orders.sizeDelta : Vector2.zero, was = Ui.Spare; if (orders != null) { at.x -= was.x; orders.localScale = Vector3.one * More; } e.Then(s => { float cut = Ui.Inset.z; if (_main != null) foreach (string n in new[] { "guai", "guaishuliang", "X" }) if (_main.At(n) is RectTransform left && left != null) left.anchoredPosition += new Vector2(Ui.Inset.x, 0); if (orders != null) orders.anchoredPosition = new Vector2(at.x + s.x - cut - size.x * (More - 1) * 0.8f, at.y + size.y * (More - 1) * 0.6f); float bead = 1.2f * Options.ButtonScale, wide = 58 * bead, y = -(458 - wide) - s.y; _auto.rectTransform.localScale = _again.rectTransform.localScale = Vector3.one * bead; _auto.rectTransform.anchoredPosition = new Vector2(792 - wide + s.x - cut, y); _again.rectTransform.anchoredPosition = new Vector2(782 - 2 * wide + s.x - cut, y); });
        }
        void TickHandy() { if (_again == null) return; string s = Waiting == "command" ? "重复" : Waiting == "target" || Waiting == "list" ? "返回" : ""; bool on = s.Length > 0 && _g.Touching && !Auto; if (_again.gameObject.activeSelf != on) _again.gameObject.SetActive(on); if (on && _againText.text != s) _againText.text = s; }
        /// A window with a list is drawn larger for fingers: it grows upwards from its lower edge.
        static void Larger(LayoutView v, float k) { if (!Fingers.Phone || v == null) return; var r = (RectTransform)v.transform; Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(r); /* the box is 800x600 with its corner at the upper left */ var p = new Vector2(b.center.x / 800, 1 + b.min.y / 600); r.pivot = p; r.anchoredPosition = new Vector2(p.x * 800, -(1 - p.y) * 600); r.localScale = Vector3.one * k; }
        /// A clear place over a picture of the party that opens the cheats when it is held.
        void Holds(int n) { RectTransform r = _state?.At("ImageRole" + n); if (r == null) return; UnityEngine.UI.Image i = _g.Ui.Picture(r, null, 0, 0, r.sizeDelta.x, r.sizeDelta.y); i.name = "hold" + n; i.color = Color.clear; i.raycastTarget = true; i.gameObject.AddComponent<HeadHold>(); }
        /* the board of orders or the fight itself can be stopped here */ public bool Pausable => Ready && !Quick && !Opening && !Ends && Rules != null && !Rules.Over && _state != null && _state.gameObject.activeInHierarchy;
        IEnumerable<Fighter> Everyone => _mine.Concat(_reserve.Values);
        /// More strength for the living, at once in the rules and on the screen.
        public void Gain(int hp, int mp, int rage) { foreach (Fighter f in Everyone) Gain(f, hp, mp, rage); Panels(); }
        void Gain(Fighter f, int hp, int mp, int rage)
        {
            if (f.Dead || f.Gone) return; int h = f.Hp, m = f.Mp, r = f.Rage; f.Hp = Mathf.Min(f.MaxHp, h + hp); f.Mp = Mathf.Min(f.MaxMp, m + mp); f.Rage = Mathf.Min(BattleSkills.MaxRage, r + rage); if (!_bodies.TryGetValue(f, out Body b)) return; b.Hp = Mathf.Min(f.MaxHp, b.Hp + f.Hp - h); b.Mp = Mathf.Min(f.MaxMp, b.Mp + f.Mp - m); b.Rage = Mathf.Min(BattleSkills.MaxRage, b.Rage + f.Rage - r); if (Waiting == "command") { b.Hp = f.Hp; b.Mp = f.Mp; b.Rage = f.Rage; } if (f.Hp != h) RefreshIdle(b);
        }
        public void Lift(int least) { if (Quick || _state == null) return; bool any = false; foreach (Fighter f in Everyone) { int want = Mathf.Min(least, f.MaxHp); if (f.Dead || f.Hp >= want) continue; Gain(f, want - f.Hp, 0, 0); any = true; } if (any) Panels(); }
        public void Raise() { foreach (Fighter f in Everyone) if (f.Dead && !f.Gone) { if (_mine.Contains(f)) Rules.Raise(f); else f.Hp = 1; } }
        /// Something was done to the fight from outside while an order was awaited.
        bool Meddled => Rules.Over || Rules.Meddled;
        static readonly string[] Called = { "tianhezi", "lingshazi", "menlizi", "murongzi" };
        void Portrait(int i)
        {
            Sprite s = Atlas.Get("gy0", Busts[_mine[i].Id - 1001]); if (_state == null) return; if (s != null) _state.Image("ImageRole" + (i + 1), s); Sprite own = Atlas.Get("zi0", Called[_mine[i].Id - 1001]); _state.Image("ImgName" + (i + 1), own); if (own != null) { if (_names[i] != null) _names[i].text = ""; return; } if (_names[i] == null) { _names[i] = _g.Ui.Label(_state.At("mingzikuang" + (i + 1)) ?? _state.transform, 1, 12, 19, 72, 14, TextAnchor.UpperCenter); _names[i].color = Pale; } _names[i].text = _mine[i].Name;
        }
        /// The one who waits outside; the dead cannot come in.
        Fighter Waiting4() => _reserve.Values.FirstOrDefault(f => !f.Dead);
        public bool CanSwap => Waiting == "command" && Waiting4() != null; public void Swap(int i) { if (CanSwap && i >= 0 && i < _mine.Count) _swap = i; }
        /// The member in this place leaves the field and the reserve comes in.
        IEnumerator Exchange(int i, Fighter giver)
        {
            Fighter old = _mine[i], fresh = Waiting4(); if (fresh == null) { Hint("没有人能换上来"); yield break; } Body was = _bodies[old]; int p = fresh.Id - 1001; Rules.Replace(old, fresh, giver); _reserve.Remove(p); _reserve[old.Id - 1001] = old; _mine[i] = fresh; if (was.Icon != null) Destroy(was.Icon.gameObject); Calm(was, null); was.Actor.Visible = false; yield return new WaitForSeconds(0.2f); Destroy(was.Actor.gameObject); _bodies.Remove(old);
            Add(fresh, _g.ModelOf(p), new Vector3(-was.Home.x, 0, was.Home.z), was.Yaw); _g.Sound.Effect("wa01", 1); Fx("EFF7", _bodies[fresh]); foreach (Fighter.Effect e in fresh.Effects.ToList()) Settle(_bodies[fresh], e.Skill, true); Portrait(i); Sync(); Icons(); Hint(fresh.Name + "上场"); Debug.Log($"[battle] {fresh.Name} takes the place of {old.Name}"); yield return new WaitForSeconds(0.5f);
        }
        public bool Order(string button) { if (Waiting != "command") return false; foreach (var o in Orders) if (o.button == button && _console.Buttons.TryGetValue(button, out Button b) && b.interactable) { _order = o.command; return true; } return false; }
        /// For the tests: shows one stunt or spell with its real length and nothing it would do.
        public IEnumerator Show(int id)
        {
            Row s = _party.Tables.Find("Stunt", id), r = s ?? _party.Tables.Find("Magic", id); Body a = r == null ? null : _bodies.Values.FirstOrDefault(b => s == null ? b.F.IsPlayer == id < 5700 : b.F.Id == 1001 + (id - 5501) / 6), foe = _bodies.Values.FirstOrDefault(b => b.F.IsPlayer != (a?.F.IsPlayer ?? true) && !b.Gone); if (a == null || foe == null) yield break;
            Unwatch(); _console?.gameObject.SetActive(false); int whom = r.I("TARGET"); Rules.Events.Enqueue(new BattleEvent { Kind = BattleEventKind.Cast, Actor = a.F, Target = whom == 2 || whom == 4 ? foe.F : a.F, Row = r, Value = s == null ? 1 : 0 }); yield return Play();
        }
        /// For the tests: plays what this does to the fight, while the one whose turn it is waits. Pictures may be taken in between.
        public IEnumerator Try(Action<Battle> what, Func<IEnumerator> between)
        {
            Unwatch(); _console?.gameObject.SetActive(false); what(Rules); bool over = false; IEnumerator Go() { yield return Play(); Sync(); over = true; } StartCoroutine(Go()); while (!over) { IEnumerator x = between?.Invoke(); if (x != null) yield return x; yield return null; } _console?.gameObject.SetActive(Waiting == "command");
        }
        public int ShownHp(Fighter f) => _bodies[f].Hp; public Actor BodyOf(Fighter f) => _bodies[f].Actor; /* the enemy that was meant last */ public Fighter Meant => _foe;
        /* the board with the result is open */ public bool Ends => Waiting == "ending" || Waiting == "prize";
        public void ToggleAuto() { Auto = !Auto; /* the board with the result has no such button */ if (_auto != null) PaintAuto(_auto.GetComponent<BeadLook>().State); }
        /// The switch looks like the buttons of the orders: blue with bright letters, golden with dark ones while the fight goes by itself.
        UnityEngine.UI.Image _auto; readonly Outline[] _autoEdge = new Outline[2]; void PaintAuto(int state)
        {
            if (_auto == null) return; Sprite s = Atlas.Bead((Auto ? 3 : 0) + state); if (s != null) _auto.sprite = s; _autoText.color = Auto ? new Color32(0x6b, 0x2c, 0x08, 255) : new Color32(0xff, 0xff, 0xb4, 255); foreach (Outline o in _autoEdge) if (o != null) o.effectColor = Auto ? new Color(1, 0.96f, 0.7f, 0.75f) : new Color(0, 0, 0.1f, 0.95f);
        }
        /// The pictures already hold the pin that points at the bar: down for the party, up for the enemies.
        void BuildIcon(Body b) { if (_main == null) return; if (b.Icon != null) Destroy(b.Icon.gameObject); Sprite s = Atlas.Head(b.F.IsPlayer ? Main.Models[b.F.Id - 1001] : b.F.Row.S("MA_ICON")); Vector2 own = s == null ? new Vector2(24, 24) : Atlas.Size(s); b.Icon = _g.Ui.Picture(_main.transform, s, 0, 0, own.x, own.y); if (s == null) b.Icon.color = new Color(0.7f, 0.2f, 0.15f, 0.9f); }
        const float BarLeft = 454, BarWide = 320;
        /// Heads run along the original bar as the gauges fill.
        void Icons() { int alive = 0; foreach (Body b in _bodies.Values) { if (!b.F.IsPlayer && b.F.Active) alive++; if (b.Icon == null) { if (_main == null) continue; BuildIcon(b); } b.Icon.enabled = b.F.Active && (Options.Bars & (b.F.IsPlayer ? 1 : 2)) != 0; Vector2 own = b.Icon.rectTransform.sizeDelta; Ui.Place(b.Icon.rectTransform, BarLeft + Ui.Spare.x - 10 + (BarWide - 45) * Mathf.Clamp01(b.F.Gauge / CombatFormulas.FullGauge) + 32 - own.x / 2, 43 - Ui.Spare.y - own.y / 2, own.x, own.y); } _main?.Write("guaishuliang", (alive + Rules.Waiting.Count).ToString(), Color.white); }
        static readonly Color Pale = new Color(1, 0.97f, 0.86f);
        static List<Sprite> StatusSprites(Fighter f)
        {
            var icons = new List<Sprite>(); if (f == null) return icons;
            var seen = new HashSet<string>();
            foreach (Fighter.Effect e in f.Effects)
            {
                if (icons.Count >= 10) break;
                int st = e.Skill.I("STATUS_ID"), id = e.Skill.I("ID");
                if (st <= 0 && e.Limit <= 0 && id != 7445) continue;
                string key = st > 0 ? "st:" + st : (id >= 7551 && id <= 7555 ? "tlkp" : "sk:" + id);
                if (!seen.Add(key)) continue;
                bool buff = e.Source != null ? e.Source.IsPlayer == f.IsPlayer : e.Skill.F("SKILL_PARAM_5") >= 0;
                Sprite s = StateSign(st) ?? Atlas.Get("gy0", buff ? "skillbuff" : "skillattack");
                if (s != null) icons.Add(s);
            }
            return icons;
        }
        void Panels()
        {
            if (_state == null) return; for (int i = 0; i < _mine.Count; i++) { Body b = _bodies[_mine[i]]; string n = (i + 1).ToString(); _state.Bar("ImageHp" + n, (float)b.Hp / b.F.MaxHp); _state.Bar("ImageRage" + n, b.Rage / (float)BattleSkills.MaxRage); _state.Bar("ImageMp" + n, b.F.MaxMp == 0 ? 0 : (float)b.Mp / b.F.MaxMp); Figure("StaticRoleHp" + n, b.Hp); Figure("StaticRoleRage" + n, b.Rage); Figure("StaticRoleMp" + n, b.Mp);
                List<Sprite> l = StatusSprites(b.F); for (int k = 0; k < 10; k++) _state.Image($"ImgStatus{n}{k}", k < l.Count ? l[k] : null); }
        }
        /// The signs of the states in the order of their numbers.
        static readonly string[] Signs = { "ding", "feng", "jing", "mian", "luan", "kuang", "shui", "huo", "lei", "fen", "tu", "jin", "bi", "jie", "ying", "ning", "bi2", "sheng", "wu1", "fang1", "su1", "yun1", "ling1", "wu2", "fang2", "su2", "yun2", "ling2" }; static Sprite StateSign(int id) => id > 0 && id <= Signs.Length ? Atlas.Get("kuang0", Signs[id - 1]) : null;
        /// What a member has left stands in the yellow digits of the game above each bar.
        readonly Dictionary<string, (int value, RectTransform row)> _figures = new Dictionary<string, (int, RectTransform)>(); void Figure(string at, int v)
        {
            RectTransform on = _state.At(at); if (on == null || _figures.TryGetValue(at, out var old) && old.value == v && old.row != null) return; if (old.row != null) Destroy(old.row.gameObject); RectTransform r = Atlas.Digits(_g.Ui, on, "Figures5", v.ToString()); if (r.childCount == 0) { Destroy(r.gameObject); _state.Write(at, v.ToString(), Pale); return; } Ui.Place(r, 0, (on.sizeDelta.y - r.sizeDelta.y) / 2 - 2, r.sizeDelta.x, r.sizeDelta.y); /* two higher than in the original, clear of the bar */ _figures[at] = (v, r);
        }
        public string FigureOf(string at) => _figures.TryGetValue(at, out var f) && f.row != null ? f.value.ToString() : null;
        string Words(int id, string other) { string s = _g.Text("GameString", id); return string.IsNullOrEmpty(s) ? other : s; }
        // ---- the original notes in the upper part of the picture: one frame for the names of skills, one for the rest
        LayoutView _tip; float _tipLeft; void Name(string s) => Tip("Combathint2Window", s, 90, 2); void Hint(string s, float y = 90, float seconds = 2) { Saw("hint " + s); Tip("hintWindow", s, y, seconds); }
        /// What the party has won or lost in the middle of a fight, in the words of the game.
        void News(int id, string other, params object[] a) { string s = _g.Say(id, other, a).Replace("<br/>", ""); Saw("news " + Ui.Rich(s)); Hint(s); _g.Sound.Effect(id == 267 ? "WA07" : "WA06", 1); }
        void Tip(string layout, string s, float y, float seconds)
        {
            if (_ui == null) return; s = Ui.Rich(s); Atlas.Window w = Atlas.Layout(layout), box = w == null || w.Children.Count == 0 ? null : w.Children[0]; if (box == null) return; Text probe = _g.Ui.Bold != null ? _g.Ui.Print(_g.Ui.Bold, _ui, 0, 0, 800, 40, 14, TextAnchor.MiddleCenter) : _g.Ui.Label(_ui, 0, 0, 800, 40, 14, TextAnchor.MiddleCenter); probe.horizontalOverflow = HorizontalWrapMode.Overflow; probe.text = s; float more = Mathf.Max(0, probe.preferredWidth + 8 - box.Area.width); DestroyImmediate(probe.gameObject); _tip?.Close();
            _tip = LayoutView.Open(_g.Ui, _ui.GetChild(0), layout, more); Text t = _tip?.Label(box.Name); if (t == null) return; t.fontSize = 14; t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.text = s; var line = (RectTransform)_tip.At(box.Name); line.anchoredPosition = new Vector2(0, -(w.Area.height - line.sizeDelta.y) / 2); line.sizeDelta = new Vector2(w.Area.width + more, line.sizeDelta.y); t.rectTransform.sizeDelta = line.sizeDelta; RectTransform r = _tip.At(w.Name); r.anchoredPosition = new Vector2(400 - (w.Area.width + more) / 2, -(y - w.Area.height / 2)); _tipLeft = seconds;
        }
        Vector2 OnStage(Vector3 world) { Camera c = _g.Rig.Camera; Vector3 v = c.WorldToViewportPoint(world); return Ui.OnStage(v); }
        /// Losses and gains rise from the body in the digits of the game: they jump to half as much again and back, climb, and fade.
        /* for the tests */ public readonly List<string> Said = new List<string>(); public readonly List<float> SaidAt = new List<float>(); void Saw(string what) { Said.Add(what); SaidAt.Add(Time.time); } public int Landed { get; private set; } void Number(Body t, string font, string s) { Saw($"number {t.F.Name} {s}"); if (_numbers == null || Quick) return; RectTransform r = Atlas.Digits(_g.Ui, _numbers, font, s); if (r.childCount == 0) { Text x = _g.Ui.Label(r, 0, 0, 80, 26, 22, TextAnchor.MiddleCenter); x.text = s; r.sizeDelta = new Vector2(80, 26); } Shown++; StartCoroutine(Fly(t, r, true)); }
        /// A word of the game in place of a number: missed, immune, struck back.
        void Told(Body t, string picture) { Saw($"told {t.F.Name} {picture}"); if (_numbers == null || Quick) return; Sprite s = Atlas.Get("zi0", picture); if (s == null) return; RectTransform r = Ui.Box(picture, _numbers); r.sizeDelta = Atlas.Size(s); _g.Ui.Picture(r, s, 0, 0, r.sizeDelta.x, r.sizeDelta.y); Shown++; StartCoroutine(Fly(t, r, false)); }
        public int Shown { get; private set; } /* for the tests */ public IEnumerable<(Fighter f, Vector3 at, Vector3 home)> Places() { foreach (Body b in _bodies.Values.ToList()) if (!b.Gone && b.F.Active && b.Actor != null) yield return (b.F, b.Actor.transform.position, b.Home); }
        IEnumerator Fly(Body t, RectTransform r, bool number)
        {
            CanvasGroup g = r.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0; g.blocksRaycasts = false; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); float from = Mathf.Max(Time.time, t.Next); t.Next = from + 0.2f; while (Time.time < from) yield return null;
            Vector3 at = t.Actor != null ? t.Actor.transform.position : t.Home; at += Vector3.up * 80; float end = number ? 1.5f : 2; for (float k = 0; k < end && r != null; k += Time.deltaTime)
            {
                Vector2 p = OnStage(at); r.anchoredPosition = new Vector2(p.x, -p.y + k * (number ? 80 : 1)); r.localScale = Vector3.one * (!number ? 1 : k < 0.1f ? 1 + 5 * k : k < 0.2f ? 2 - 5 * k : 1); g.alpha = number ? Mathf.Clamp01(1.5f - k) : Mathf.Clamp01(2 - k); yield return null;
            }
            if (r != null) Destroy(r.gameObject);
        }

        // ---- commands
        static readonly (string button, BattleCommand command)[] Orders = { ("BtnAttack", BattleCommand.Attack), ("BtnMagic", BattleCommand.Magic), ("BtnStunt", BattleCommand.Stunt), ("BtnArticle", BattleCommand.Item), ("BtnDefend", BattleCommand.Defend), ("BtnFlee", BattleCommand.Flee) };
        /// What each member has done last, for the key that does it again.
        readonly Dictionary<Fighter, (BattleCommand command, Row row, Fighter target)> _before = new Dictionary<Fighter, (BattleCommand, Row, Fighter)>(); public readonly List<string> Given = new List<string>(); public Fighter Turn { get; private set; } /* a test asks for a skill of the one whose turn it is */ public bool Wish; public string State => $"acting {_acting} shots {_shots.Count(v => v != null && !v.Finished)} films {_films.Count(v => v != null)} events {Rules.Events.Count} " + string.Join(", ", Rules.Party.Concat(Rules.Enemies).Select(x => $"{x.Name} {x.Hp}"));
        void Do(Fighter f, BattleCommand c, Row r, Fighter t)
        {
            Given.Add($"{c} {r?.S("NAME")} by {f.Name} at {t?.Name}");
            _before[f] = (c, r, t); if (t != null && !t.IsPlayer) _foe = t; switch (c) { case BattleCommand.Attack: Rules.Attack(f, t); break; case BattleCommand.Defend: Rules.Defend(f); break; case BattleCommand.Flee: Rules.Flee(f); break; case BattleCommand.Item: Rules.UseItem(f, r.I("ID"), t); break; default: Rules.Cast(f, r, c == BattleCommand.Magic, t); break; }
        }
        /// Repeats this member's last action (attack, defend, flee, item, magic, or stunt); falls back to normal attack when no prior action is recorded.
        string Repeat(Fighter f)
        {
            Fighter DefaultFoe() => _foe != null && _foe.Active && !_foe.Gone && !_foe.IsPlayer ? _foe : Rules.Enemies.FirstOrDefault(x => x.Active);
            Fighter ResolveTarget(Fighter prev, int category, bool dead)
            {
                if (category == 0 || category >= 3) return prev;
                List<Fighter> side = category == 1 ? Rules.Party : Rules.Enemies;
                if (prev != null && side.Contains(prev) && !prev.Gone && (dead ? prev.Dead : prev.Active)) return prev;
                return side.FirstOrDefault(x => !x.Gone && (dead ? x.Dead : x.Active));
            }
            if (!_before.TryGetValue(f, out var b))
            {
                Fighter at = DefaultFoe(); if (at == null || !Rules.CanUse(f, BattleCommand.Attack)) return Words(111, "目前无法使用");
                Do(f, BattleCommand.Attack, null, at); return null;
            }
            switch (b.command)
            {
                case BattleCommand.Attack:
                {
                    Fighter at = b.target != null && b.target.Active && !b.target.Gone && !b.target.IsPlayer ? b.target : DefaultFoe();
                    if (at == null || !Rules.CanUse(f, BattleCommand.Attack)) return Words(111, "目前无法使用");
                    Do(f, BattleCommand.Attack, null, at); return null;
                }
                case BattleCommand.Defend:
                case BattleCommand.Flee:
                    if (!Rules.CanUse(f, b.command)) return Words(111, "目前无法使用");
                    Do(f, b.command, null, null); return null;
                case BattleCommand.Item:
                {
                    if (b.row == null || !Rules.CanUse(f, BattleCommand.Item) || _party.Count(b.row.I("ID")) <= 0) return Words(111, "目前无法使用");
                    int cat = b.row.I("TARGET"); bool dead = Rules.ForDead(b.row, "PA_ATTACHED_SKILL");
                    Fighter t = ResolveTarget(b.target, cat, dead);
                    if ((cat == 1 || cat == 2) && t == null) return Words(111, "目前无法使用");
                    Do(f, BattleCommand.Item, b.row, t); return null;
                }
                default:
                {
                    bool magic = b.command == BattleCommand.Magic;
                    if (b.row == null || !Rules.CanUse(f, b.command) || !Rules.CanUseSkill(f, b.row, magic)) return Short(f, b.row, magic);
                    int cat = b.row.I("TARGET"); bool dead = Rules.ForDead(b.row, "ATTACHED_SKILL");
                    Fighter t = ResolveTarget(b.target, cat, dead);
                    if ((cat == 1 || cat == 2) && t == null) return Words(111, "目前无法使用");
                    Do(f, b.command, b.row, t); return null;
                }
            }
        }
        string Short(Fighter f, Row r, bool magic) => magic && f.Mp < r.I("CONSUMED_MP") ? Words(107, "“神”不足") : !magic && f.Rage < r.I("CONSUMED_RAGE") ? Words(108, "“气”不足") : Words(111, "目前无法使用");
        /// Whether a click hits nothing that belongs to the interface.
        static readonly List<RaycastResult> _hits = new List<RaycastResult>(); static bool Free(Controls c) { if (!c.Click || !c.Pointer.HasValue || EventSystem.current == null) return false; EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = c.Pointer.Value }, _hits); return _hits.Count == 0; }
        /// The one of these who stands at a place of the stage, or -1.
        int Under(List<Fighter> l, Vector2 at) { int under = -1; float near = 1; for (int k = 0; k < l.Count; k++) { Actor who = _bodies[l[k]].Actor; Vector2 foot = OnStage(who.transform.position), top = OnStage(who.transform.position + Vector3.up * who.Height); float high = Mathf.Max(40, foot.y - top.y), wide = Mathf.Max(34, high * 0.42f); var off = new Vector2((at.x - (foot.x + top.x) / 2) / wide, (at.y - (foot.y + top.y) / 2) / (high * 0.6f)); if (off.magnitude < near) { near = off.magnitude; under = k; } } return under; }
        /// The enemies from left to right as they are seen, and the one who is meant until another one is chosen: whoever was attacked last, else the one in the middle.
        List<Fighter> Lined(List<Fighter> side, bool dead) => side.Where(x => !x.Gone && (dead || x.Active)).OrderBy(x => OnStage(_bodies[x].Actor.transform.position).x).ToList(); Fighter _foe; int Usual(List<Fighter> l) { int i = l.IndexOf(_foe); return i >= 0 ? i : l.Count / 2; }
        /// A click besides the buttons is a normal attack without a detour: on the monster under the pointer, else on the one who is meant.
        bool Swift(Fighter f) { if (!Free(_g.Input) || !Rules.CanUse(f, BattleCommand.Attack)) return false; List<Fighter> l = Lined(Rules.Enemies, false); if (l.Count == 0) return false; int i = Under(l, PointerOnStage(_g.Input.Pointer.Value)); Ui.Heard(); Do(f, BattleCommand.Attack, null, l[i >= 0 ? i : Usual(l)]); return true; }
        BattleCommand? _order; Fighter _target; Row _chosen; bool _cancel;
        IEnumerator Command(Fighter f)
        {
            yield return Choice(f); Unwatch();
        }
        /// Who strikes the button or the space bar in time for a joint attack often strikes it once more. Such a blow is not an order: without this it took the turn of the one who had joined in, who then stood with an empty bar.
        float _struck = -9, _opened; bool _joined; Fighter _joiner; bool Hasty() { bool hits = _g.Input.Confirm || _g.Input.Click; float open = Time.unscaledTime - _opened; bool hasty = Time.unscaledTime - _struck < 0.45f && open < 1.5f || _joined && open < 0.6f; if (hits && hasty) _struck = Time.unscaledTime; return hits && hasty; }
        /// Whether there would be anything to choose in that window. What only works by itself, like 猎兽, is not an order.
        bool Offers(Fighter f, bool magic) => (magic ? f.Magic : f.Stunts).Any(i => _party.Tables.Find(magic ? "Magic" : "Stunt", i) is Row r && r.I("AI_CMD_TYPE") != 3 && r.I("AI_CMD_TYPE") != 6);
        IEnumerator Choice(Fighter f)
        {
            Body b = _bodies[f]; if (_console == null) { Rules.Decide(f); yield break; } while (true)
            {
                _order = null; Watch(b); _console.gameObject.SetActive(true); foreach (var o in Orders) { BattleCommand c = o.command; bool on = Rules.CanUse(f, c) && (c != BattleCommand.Magic && c != BattleCommand.Stunt || Offers(f, c == BattleCommand.Magic)); _console.Enable(o.button, on); _console.Click(o.button, () => _order = c); } _console.Focus = "BtnAttack"; Turn = f; Waiting = "command"; _opened = Time.unscaledTime; _joined = _joiner == f; _joiner = null;
                _swap = -1; int since = Time.frameCount; while (_order == null && !Auto && _swap < 0 && !Meddled) { if (Hasty()) { Swallowed++; yield return null; continue; } if (_g.Input.Extra && Waiting4() != null) _swap = _mine.IndexOf(f); if (_g.Input.Again) { string no = Repeat(f); if (no == null) { _console.gameObject.SetActive(false); Waiting = ""; yield break; } Hint(no); } if (Wish) { Wish = false; Row r = f.Magic.Select(i => _party.Tables.Find("Magic", i)).FirstOrDefault(x => x != null && x.I("AI_CMD_TYPE") == 0 && Rules.CanUseSkill(f, x, true)); bool magic = r != null; r ??= f.Stunts.Select(i => _party.Tables.Find("Stunt", i)).FirstOrDefault(x => x != null && x.I("AI_CMD_TYPE") == 0 && Rules.CanUseSkill(f, x, false)); if (r != null) { Do(f, magic ? BattleCommand.Magic : BattleCommand.Stunt, r, Rules.Enemies.First(x => x.Active)); _console.gameObject.SetActive(false); Waiting = ""; yield break; } } if (Time.frameCount > since && Swift(f)) { _console.gameObject.SetActive(false); Waiting = ""; yield break; } _console.Steer(_g.Input); Ui.Heard(_g.Input); yield return null; } _console.gameObject.SetActive(false); Waiting = ""; if (Meddled) { Unwatch(); Rules.Meddled = false; yield return Play(); Sync(); if (Rules.Over || !f.Active) yield break; continue; } if (_swap >= 0 && !Auto) { int at = _swap; _swap = -1; Unwatch(); if (Waiting4() == null) { Hint("没有人能换上来"); continue; } yield return Exchange(at, f); yield break; } if (Auto) { Rules.Decide(f); yield break; }
                switch (_order.Value)
                {
                    case BattleCommand.Attack: yield return Aim(Rules.Enemies, false, true); if (_target == null) continue; Do(f, BattleCommand.Attack, null, _target); yield break; case BattleCommand.Defend: case BattleCommand.Flee: Do(f, _order.Value, null, null); yield break;
                    default:
                        {
                            yield return Browse(f, _order.Value); if (_chosen == null) continue; Row r = _chosen; int kind = r.I("TARGET"); bool item = _order == BattleCommand.Item; _target = null; if (kind == 1) { yield return Aim(Rules.Party, Rules.ForDead(r, item ? "PA_ATTACHED_SKILL" : "ATTACHED_SKILL")); if (_target == null) continue; } else if (kind == 2) { yield return Aim(Rules.Enemies, false); if (_target == null) continue; }
                            Do(f, _order.Value, r, _target); yield break;
                        }
                }
            }
        }
        /// The one who is aimed at: its head on the bar blinks, a ring lies under it and a sign turns above it.
        Body _aimed; EffectView _ring, _sign; float _blink = 1, _way = -2.5f; void Choose(Body b)
        {
            if (b == _aimed) return; if (_aimed?.Icon != null) Fade(_aimed.Icon, 1); if (_ring != null) Destroy(_ring.gameObject); if (_sign != null) Destroy(_sign.gameObject); _ring = _sign = null; _aimed = b; _blink = 1; _way = -2.5f; if (b == null) return; Vector3 half = Vector3.zero; foreach (Renderer r in b.Actor.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "Pal4/Scene" && r.GetComponentInParent<EffectView>() == null) half = Vector3.Max(half, r.bounds.extents);
            _ring = Fx("pick", b, "hook_ef_pos", b.F.IsPlayer ? 1 : Mathf.Clamp(Mathf.Max(half.x, half.y, half.z) * 0.025f, 0.5f, 6), null, 0); if (EffectView.Document("OM03") != null) _sign = EffectView.Create("OM03", _stage.transform, b.Actor.transform.position + Vector3.up * (b.Actor.Height + 20), Quaternion.identity, 1, 0);
        }
        static void Fade(UnityEngine.UI.Image i, float a) { Color c = i.color; c.a = a; i.color = c; }
        void Blink() { if (_aimed?.Icon == null) return; _blink += _way * Time.deltaTime; if (_blink <= 0) { _blink = 0; _way = 2.5f; } else if (_blink >= 1) { _blink = 1; _way = -2.5f; } Fade(_aimed.Icon, _blink); }
        /// The original board: the game's own words about a monster and the signs of its states, below the pointer or beside the monster; what a member has left, above the head.
        Fighter _told; int _toldFor; readonly List<GameObject> _toldSigns = new List<GameObject>(); static readonly Color Board = new Color32(255, 248, 192, 255); Color? _words; public Rect ToldAt { get; private set; } void Tell(Fighter f, Vector2? pointer = null)
        {
            RectTransform r = _main?.At("PanelMonsterInfo"); if (r == null) return; List<Sprite> signs = f == null || f.IsPlayer ? new List<Sprite>() : StatusSprites(f); int now = f == null ? 0 : f.IsPlayer ? f.Hp : signs.Count == 0 ? 0 : signs.Aggregate(17, (n, x) => n * 31 + x.GetHashCode());
            if (f != _told || now != _toldFor)
            {
                _told = f; _toldFor = now; string s = f == null ? "" : f.IsPlayer ? f.Hp + "/" + f.MaxHp : Ui.Rich(f.Row.S("MA_DESC")).Trim(); foreach (GameObject o in _toldSigns) Destroy(o); _toldSigns.Clear(); _main.On("PanelMonsterInfo", s.Length > 0); if (s.Length > 0)
                {
                    Text t = _main.Label("EditMonsterInfo"); if (!_words.HasValue) _words = t.color; t.color = f.IsPlayer ? Board : _words.Value; const int row = 5; float more = signs.Count == 0 ? 0 : 24 * ((signs.Count + row - 1) / row); _main.Fit("PanelMonsterInfo", "EditMonsterInfo", s, 1e6f, more, Mathf.Min(row, signs.Count) * 22); RectTransform on = _main.At("EditMonsterInfo"); float y = on.sizeDelta.y - more; for (int i = 0; i < signs.Count; i++) _toldSigns.Add(_g.Ui.Picture(on, signs[i], i % row * 22, y + i / row * 24, 22, 22).gameObject); _main.Front("PanelMonsterInfo");
                }
            }
            if (f == null || !r.gameObject.activeSelf) return; Actor a = _bodies[f].Actor; Vector2 size = r.sizeDelta, body = OnStage(a.transform.position + Vector3.up * a.Height * (f.IsPlayer ? 1 : 0.6f)), p = f.IsPlayer ? new Vector2(body.x - size.x / 2, body.y - 30 - size.y / 2) : (pointer ?? body) + new Vector2(32, 32); Vector2 spare = Ui.Spare; p.x = Mathf.Clamp(p.x, 2 - spare.x, 798 + spare.x - size.x); p.y = Mathf.Clamp(p.y, 2 - spare.y, 598 + spare.y - size.y); r.anchoredPosition = new Vector2(p.x, -p.y); ToldAt = new Rect(p, size);
        }
        /// Where the pointer is on the 800x600 stage; it reaches over both sides of it on a wide screen.
        Vector2 PointerOnStage(Vector2 at) => Ui.OnStage(new Vector2(at.x / Mathf.Max(1, Screen.width), at.y / Mathf.Max(1, Screen.height)));
        public Fighter Aimed => _aimed?.F; public Vector2 Middle(Fighter f) => OnStage(_bodies[f].Actor.transform.position + Vector3.up * _bodies[f].Actor.Height * 0.5f);
        IEnumerator Aim(List<Fighter> side, bool dead, bool blow = false) { yield return Pointing(side, dead, blow); Tell(null); Choose(null); }
        IEnumerator Pointing(List<Fighter> side, bool dead, bool blow)
        {
            Unwatch(); yield return null; List<Fighter> l = Lined(side, dead); _target = null; if (l.Count == 0) yield break; int i = Usual(l); Waiting = "target"; yield return null; var lay = new Vector2(-9999, 0);
            while (true)
            {
                if (Meddled) { Waiting = ""; yield break; } Controls c = _g.Input; Ui.Heard(c); Vector2? at = c.Pointer.HasValue ? PointerOnStage(c.Pointer.Value) : (Vector2?)null; int under = at.HasValue ? Under(l, at.Value) : -1;
                /* a pointer that lies still does not take the choice back from the keys */ bool moved = at.HasValue && (at.Value - lay).sqrMagnitude > 1; if (moved) lay = at.Value; if (under >= 0 && (moved || c.Click)) { bool same = under == i; i = under; if (c.Click && (same || !_g.Touching)) { Ui.Heard(); break; } } else if (under < 0 && (blow || !_g.Touching) && Free(c)) { /* beside everyone: the chosen one is meant. A finger that misses gives only a plain blow away, no magic and no medicine */ Ui.Heard(); break; } Choose(_bodies[l[i]]); Tell(l[i], under == i ? at : null); if (c.Left || c.Up) i = (i + l.Count - 1) % l.Count; if (c.Right || c.Down) i = (i + 1) % l.Count; if (c.Cancel) { Waiting = ""; yield break; }
                if (c.Confirm) break; yield return null;
            }
            _target = l[i]; Waiting = "";
        }
        /// The original list windows for magic, stunts and items.
        IEnumerator Browse(Fighter f, BattleCommand c)
        {
            _chosen = null; _cancel = false; _pick = LayoutView.Open(_g.Ui, _ui.GetChild(0), c == BattleCommand.Magic ? "CombatMagicSelectWindow" : c == BattleCommand.Stunt ? "CombatStuntSelectWindow" : "CombatPropertySelectWindow"); if (_pick == null || !_pick.Lists.TryGetValue("List", out ListView list)) { _pick?.Close(); yield break; } Larger(_pick, 1.3f); int page = -1; string table = c == BattleCommand.Magic ? "Magic" : c == BattleCommand.Stunt ? "Stunt" : "Property";
            list.Widths = new[] { 0.6f, 0.3f }; list.Header = new[] { Words(0, "名称"), c == BattleCommand.Magic ? Words(308, "神") : c == BattleCommand.Stunt ? Words(42, "气") : Words(1, "数量") }; string[] tabs = c == BattleCommand.Magic ? new[] { "BtnWater", "BtnFire", "BtnThunder", "BtnAir", "BtnEarth" } : c == BattleCommand.Item ? new[] { "BtnCure", "BtnAuxiliary", "BtnAttackable" } : new string[0];
            int Group(Row r) => c == BattleCommand.Magic ? Mathf.Clamp(r.I("FELEMENTS"), 0, 4) : r.I("TYPE") == 0 ? 0 : r.I("TYPE") == 1 ? 2 : 1; /* the sign behind a name: hurts, heals, or something else */ Sprite Kind(Row r) => c == BattleCommand.Item ? null : Atlas.Get("gy0", r.I("AI_CMD_TYPE") == 0 ? "skillattack" : r.I("AI_CMD_TYPE") == 2 ? "skillcure" : "skillbuff");
            List<Row> all = c == BattleCommand.Magic ? f.Magic.Select(i => _party.Tables.Find(table, i)).ToList() : c == BattleCommand.Stunt ? f.Stunts.Select(i => _party.Tables.Find(table, i)).ToList() : _g.State.Items.Where(i => i.Value > 0).Select(i => _party.Tables.Find(table, int.Parse(i.Key))).Where(r => r != null && r.I("PA_ATTACHED_SKILL") != 0 && _party.Usable(f.Id - 1001, r)).ToList(); all.RemoveAll(r => r == null || (c == BattleCommand.Item ? r.I("AI_CMD_TYPE") >= 6 : r.I("AI_CMD_TYPE") == 3 || r.I("AI_CMD_TYPE") == 6));
            bool Can(Row r) => c == BattleCommand.Item ? Rules.CanUse(f, c) : Rules.CanUseSkill(f, r, c == BattleCommand.Magic); string Cost(Row r) => (c == BattleCommand.Magic ? r.I("CONSUMED_MP") : c == BattleCommand.Stunt ? r.I("CONSUMED_RAGE") : _party.Count(r.I("ID"))).ToString();
            void Page(int p) { page = p; for (int i = 0; i < tabs.Length; i++) { _pick.Glow(tabs[i], i == p); _pick.Enable(tabs[i], all.Any(r => Group(r) == i)); } list.Fill(all.Where(r => tabs.Length == 0 || Group(r) == p).Select(r => new ListView.Row { Cells = new[] { r.S(c == BattleCommand.Item ? "PA_NAME" : "NAME"), Cost(r) }, Usable = Can(r), Tag = r, Sign = Kind(r) })); }
            list.Change = i => _pick.Write("EditDescription", list.Current == null ? "" : ((Row)list.Current.Tag).S(c == BattleCommand.Item ? "PA_PROPERTY" : "PROP")); list.Pick = i => { if (list.Current != null && list.Current.Usable) _chosen = (Row)list.Current.Tag; else if (list.Current != null) Hint(c == BattleCommand.Item ? Words(111, "目前无法使用") : Short(f, (Row)list.Current.Tag, c == BattleCommand.Magic)); }; for (int i = 0; i < tabs.Length; i++) { int n = i; _pick.Click(tabs[i], () => Page(n)); } int first = 0; for (int i = tabs.Length - 1; i >= 0; i--) if (all.Any(r => Group(r) == i)) first = i; Page(first); Waiting = "list"; yield return null;
            while (_chosen == null && !_cancel && !Meddled) { Controls k = _g.Input; Ui.Heard(k); if (k.Cancel) _cancel = true; if (k.Up) list.Move(-1); if (k.Down) list.Move(1); if (tabs.Length > 0 && (k.Left || k.Right)) for (int n = page + (k.Left ? -1 : 1); n >= 0 && n < tabs.Length; n += k.Left ? -1 : 1) if (all.Any(r => Group(r) == n)) { Page(n); break; } if (k.Confirm) list.Confirm(); if (Free(k)) _cancel = true; if (_chosen == null) yield return null; } _pick.Close(); _pick = null; Waiting = "";
        }

        // ---- reward
        static readonly string[] Titles = { "yuntianheheng", "hanlingshaheng", "liumengliheng", "murongziyinheng" };
        /// Things in two columns; the frame is as high as they need.
        void List(string panel, string left, string right, Dictionary<int, int> things)
        {
            if (things.Count == 0) { _end.On(panel, false); return; } var s = new[] { "", "" }; int k = 0; foreach (var l in things.OrderBy(x => x.Key)) s[k++ % 2] += Words(255, "%s ×%d<br/>").Replace("%s", _g.ItemName(l.Key)).Replace("%d", l.Value.ToString()); _end.Write(left, Ui.Rich(s[0]).TrimEnd()); _end.Write(right, Ui.Rich(s[1]).TrimEnd()); _end.Grow(panel, left, right);
        }
        /// The money stands exactly above the things and in the middle of its own frame, which the layout misses by some points.
        void Align() { RectTransform m = _end.At("StaticMoney"), l = _end.At("EditPropLeft"), f = _end.At("zuo"), p = _end.At("PanelProp"), o = _end.At("PanelMoney"); if (m == null || l == null || f == null || p == null || o == null) return; m.anchoredPosition = new Vector2(p.anchoredPosition.x + l.anchoredPosition.x - o.anchoredPosition.x, f.anchoredPosition.y - (f.sizeDelta.y - m.sizeDelta.y) / 2); }
        IEnumerator Ending()
        {
            foreach (Fighter f in _mine) if (f.Active && !Quick) Act(_bodies[f].Actor, -1, UnityEngine.Random.value < 0.5f ? "Z14" : "Z15", "Z14"); int rank = _score.Finish(Rules), exp = Rules.ApplyRank(rank, Rules.CollectLoot()); _party.Money += Rules.LootMoney; foreach (KeyValuePair<int, int> l in Rules.Loot) _party.Add(l.Key, l.Value);
            Sprite won = !Quick ? Atlas.Get("zi0", "zhangdoushengli") : null;
            UnityEngine.UI.Image wonImg = null;
            if (won != null && _ui != null) { Vector2 sz = Atlas.Size(won); wonImg = _g.Ui.Picture(_ui.GetChild(0), won, 400 - sz.x * 0.5f, 280 - sz.y * 0.5f, sz.x, sz.y); wonImg.transform.SetAsLastSibling(); }
            yield return new WaitForSeconds(1.0f);
            if (wonImg != null) Destroy(wonImg.gameObject);
            _state?.gameObject.SetActive(false); _main?.gameObject.SetActive(false); _end = LayoutView.Open(_g.Ui, _ui.GetChild(0), "CombatEndingWindow"); if (_end == null) yield break; _end.Write("StaticScoreMark", Words(195 + rank, "战斗评价　" + _score.Total)); _end.Write("StaticMoney", Words(194, "获得金钱×%d").Replace("%d", Rules.LootMoney.ToString())); _end.On("PanelPrize", false); Align(); Sprite grade = Atlas.Get("zi0", new[] { "tedeng", "yideng", "erdeng", "sandeng", "sideng" }[rank]); _end.Image("ImgScoreLv", grade); RectTransform badge = _end.At("PanelScoreLv"); if (badge != null && grade == null) { Text g = _g.Ui.Label(badge, 20, 26, 47, 88, 40, TextAnchor.MiddleCenter); g.text = new[] { "特", "甲", "乙", "丙", "丁" }[rank]; g.color = new Color(0.75f, 0.12f, 0.08f); }
            var rose = new List<string>(); for (int p = 0; p < 4; p++)
            {
                if (!_g.State.Team[p]) { _end.On("PanelRole" + p, false); continue; } } int at = 0; foreach (int p in _party.Members())
            {
                Fighter f = _mine.FirstOrDefault(x => x.Id == 1001 + p); int own = _party.Level(p) >= CombatGrowth.MaxLevel ? 0 : Rules.Share(exp, f, Quick), up = _party.Gain(p, own); if (up > 0) rose.Add(Words(202, "%s升到%d级").Replace("%s", _party.Tables.Find("Role", 1001 + p).S("RA_NAME")).Replace("%d", _party.Level(p).ToString())); if (up > 0 && f != null && f.Active && !Quick) Fx("EFF17", _bodies[f]); if (up > 0 && f != null && f.Active && !Quick) Act(_bodies[f].Actor, -1, "Z16", "Z14"); string n = at++.ToString(); _end.On("PanelRole" + n, true); _end.Image("ImgRole" + n, Atlas.Get("gy0", Heads[p])); Sprite called = Atlas.Get("zi0", Titles[p]); _end.Image("ImgName" + n, called); if (called == null) { Text name = _g.Ui.Label(_end.At("PanelRole" + n), 24, 11, 80, 18, 13, TextAnchor.MiddleLeft); name.text = _party.Tables.Find("Role", 1001 + p).S("RA_NAME"); name.color = new Color(1, 0.97f, 0.85f); }
                foreach (string k in new[] { "StaticHp", "StaticRage", "StaticMp" }) { Text figures = _end.Label(k + n); if (figures == null) continue; figures.fontSize = 12; var at0 = (RectTransform)figures.transform; at0.anchoredPosition = new Vector2(at0.anchoredPosition.x, 3); } _end.Write("StaticName" + n, _party.Level(p).ToString(), up > 0 ? new Color(0.8f, 0.1f, 0.05f) : (Color?)null); _end.Write("StaticHp" + n, $"{_party.Hp(p)}/{_party.MaxHp(p)}"); _end.Write("StaticRage" + n, $"{_party.Rage(p)}/{BattleSkills.MaxRage}"); _end.Write("StaticMp" + n, $"{_party.Mp(p)}/{_party.MaxMp(p)}"); _end.Write("StaticExp" + n, own.ToString()); _end.Write("StaticNeedExp" + n, _party.ToNext(p).ToString()); _end.Bar("ImgHp" + n, (float)_party.Hp(p) / _party.MaxHp(p)); _end.Bar("ImgRage" + n, _party.Rage(p) / (float)BattleSkills.MaxRage); _end.Bar("ImgMp" + n, _party.MaxMp(p) == 0 ? 0 : (float)_party.Mp(p) / _party.MaxMp(p));
            }
            for (; at < 4; at++) _end.On("PanelRole" + at, false); Waiting = "ending"; int told = 0; bool Say() { if (told < rose.Count && _tip == null) Hint(rose[told++], 40, 3); return true; }
            IEnumerator Read() { float left = 60; yield return new WaitForSeconds(0.5f); while (Say() && !_g.Input.Confirm && !_g.Input.Cancel && !_g.Input.Click && (left -= Time.deltaTime) > 0) yield return null; }
            var prize = Rules.Rewards.ToDictionary(l => l.Key, l => l.Value); var spoils = new Dictionary<int, int>(); foreach (var l in Rules.Loot) { prize.TryGetValue(l.Key, out int given); if (l.Value > given) spoils[l.Key] = l.Value - given; } List("PanelProp", "EditPropLeft", "EditPropRight", spoils); yield return Read();
            if (prize.Count > 0) { _end.On("PanelMoney", false); _end.On("PanelProp", false); _end.On("PanelPrize", true); _end.Write("StaticPrizeTitle", Words(257, "评分所得")); List("PanelPrize", "EditPrizeLeft", "EditPrizeRight", prize); Waiting = "prize"; yield return null; yield return Read(); } Waiting = "";
        }
    }
}
