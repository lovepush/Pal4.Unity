// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Tests of things that players have found: portraits in the other clothes, the page of the smith, poses that a story ends, steps backwards, walls that are stored twice.

using System;
using System.Collections;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -orders 1 [-parts walls,poses,smith,garb]
        IEnumerator OrdersTest()
        {
            string[] parts = (Arg("-parts") ?? "walls,poses,smith,garb").Split((char)44); bool Has(string p) => parts.Contains(p); Sprite Of(string n) { foreach (UnityEngine.UI.Image i in FindObjectsByType<UnityEngine.UI.Image>(FindObjectsSortMode.None)) if (i.name == n && i.isActiveAndEnabled && i.sprite != null) return i.sprite; return null; }
            int was = Batch.Bared; yield return Ready(Has("walls") ? "M20/1Y" : "M14/2", 71500); _g.Locked = true; if (Has("walls")) Expect(Batch.Bared - was == 25, $"walls that lie under their own copy with light are left out: {Batch.Bared - was}");
            if (Has("poses"))
            {
                /* she kneels until the story wants something of her */ if (Has("walls")) yield return Ready("M14/2", 100600); _g.Locked = true; _g.Scene.SetNpc("MN001", true); yield return Wait(5); Actor a = _g.Scene.Npc("MN001").Actor; /* the scripts of the place may have given her an order already */ a.Stop(); a.Begin("J01"); yield return Wait(5); Expect(a.Action == "J01" && a.Idle.Equals("J01", StringComparison.OrdinalIgnoreCase), $"kneels at first: {a.Action} {a.Idle}"); string act = new[] { "C09", "C08", "C11", "C10", "C04" }.FirstOrDefault(n => a.Model.Clip(n) != null); IEnumerator Over(Func<bool> done, float most) { float end = Time.time + most; while (!done() && Time.time < end) yield return null; yield return Wait(2); }
                a.Rise(); Expect(a.Action == "J01", "an order alone does not move her"); if (act != null) { a.Play(act, 1, 0.2f, true); yield return Over(() => !a.Playing, 20); Expect(a.Action == "C01", $"stands after {act}: {a.Action}"); }
                a.Begin("J01"); yield return Wait(5); a.Rise(); bool ended = false; yield return Over(() => ended = a.End(), 20); Expect(ended && a.Action == "C01", $"stands when the pose is ended: {ended} {a.Action}"); a.Begin("J01"); a.Rise(); a.Turn(a.Yaw + 5); a.Straighten(); yield return Wait(2); Expect(a.Action == "C01", $"stands after a small turn: {a.Action}");
                a.Begin("J01"); a.Turn(a.Yaw + 90); yield return Over(() => !a.Turning, 5); Expect(a.Action == "J01", $"without a story the pose stays: {a.Action}"); a.Rise(); a.MoveTo(a.transform.position + Vector3.right * 40, false); yield return Over(() => !a.Moving, 5); Expect(a.Action == "C01", $"stands after a walk: {a.Action}");
                Actor p = _g.Player; p.Face(90); yield return Wait(2); Vector3 goal = p.transform.position - Space.Yaw(90) * Vector3.forward * 60; float turned = 0, began = Time.time; p.MoveTo(goal, false, true); while (p.Moving && Time.time - began < 6) { turned = Mathf.Max(turned, Mathf.Abs(Mathf.DeltaAngle(p.Yaw, 90))); yield return null; } float took = Time.time - began; goal.y = p.transform.position.y; Expect(turned < 1 && Vector3.Distance(goal, p.transform.position) < 1 && Mathf.Abs(took - 60 / Actor.BackSpeed) < 0.2f, $"steps back in {took:0.00} s and turns by {turned:0.0}");
            }
            if (Has("smith"))
            {
                _g.Grant(12, false); _g.State.Team[3] = false; Expect(!_g.Opens(4), "no smith, no page"); _g.State.Team[3] = true; Expect(_g.Opens(4), "the smith is here and his page opens"); SystemWindow w = GameWindow.Open<SystemWindow>(_g, x => x.Start = 4); yield return Wait(4); Expect(w.Page == 4, $"page {w.Page}"); yield return Shot("smith"); _g.CloseWindows(); yield return Wait(2);
                w = GameWindow.Open<SystemWindow>(_g, x => x.Start = 0); yield return Wait(2); w.Show(4); yield return Wait(2); Expect(w.Page == 4, "and from another page"); _g.CloseWindows(); yield return Wait(2);
            }
            if (Has("garb")) foreach (bool second in new[] { true, false })
            {
                string tag = second ? "second" : "first"; string Name(int i, string n, string end) => n + (second && i < 3 ? end : ""); string[] heads = { "tou1", "tou2", "tou4", "tou3" }, busts = { "zhandoutianhe", "zhandoulinsha", "zhandoumengli", "zhandouziying" }; for (int i = 0; i < 4; i++) { _g.State.Team[i] = true; if (i < 3) _g.Garb(i, second); } yield return Wait(3);
                void Same(string image, string name, string what) { /* other windows have pictures of the same name */ Sprite t = Atlas.Get("gy0", name); bool shown = false; foreach (UnityEngine.UI.Image i in FindObjectsByType<UnityEngine.UI.Image>(FindObjectsSortMode.None)) shown |= (i.name == image || i.transform.parent != null && i.transform.parent.name == image) && i.isActiveAndEnabled && i.sprite == t; Expect(t != null && shown, $"{what} {tag}: {image} shows {name}"); }
                SystemWindow w = GameWindow.Open<SystemWindow>(_g, x => x.Start = 2); yield return Wait(3); for (int k = 0; k < 4; k++) { int i = Enumerable.Range(0, 4).First(n => Of("ImgRole" + n) != null); Same("ImgRole" + i, Name(i, heads[i], "_2"), "equipment"); if (k == 0) yield return Shot("equipment_" + tag); w.View.Buttons["BtnRightArrow"].onClick.Invoke(); yield return Wait(2); } _g.CloseWindows(); yield return Wait(2);
                ShopWindow shop = GameWindow.Open<ShopWindow>(_g, x => x.Id = "shop031"); yield return null; shop.Trade(0, true); yield return Wait(3); int[] panel = { 1, 2, 4, 3 }; for (int i = 0; i < 4; i++) Same("ImageRole" + panel[i], Name(i, heads[i] + "bb", "_2"), "shop"); yield return Shot("shop_" + tag); _g.CloseWindows(); yield return Wait(2);
                var s = new BattleSetup { Stage = "M02A", First = 1, CanFlee = false }; s.Monsters.Add(2500); bool over = false; _g.Safe = 0; _g.Fight(s, r => over = true); while (_g.Battle != null && !_g.Battle.Ready) yield return null; BattleView b = _g.Battle; if (b == null) { Expect(false, "a fight"); continue; } float ready = Time.realtimeSinceStartup + 25; while (b.Waiting != "command" && Time.realtimeSinceStartup < ready) yield return null; yield return Wait(5); for (int i = 0; i < b.Rules.Party.Count(); i++) { int h = b.Rules.Party.ElementAt(i).Id - 1001; Same("ImageRole" + (i + 1), Name(h, busts[h], "2"), "fight"); } yield return Shot("fight_" + tag);
                foreach (Fighter f in b.Rules.Enemies) f.Hp = 1; if (!b.Auto) b.ToggleAuto(); Time.timeScale = 4; float until = Time.realtimeSinceStartup + 40; while (Of("ImgRole0") == null && !over && Time.realtimeSinceStartup < until) yield return null; Time.timeScale = 1; for (int i = 0; i < 4; i++) Same("ImgRole" + i, Name(i, heads[i], "_2"), "ending"); yield return Shot("ending_" + tag); until = Time.realtimeSinceStartup + 20; while (!over && Time.realtimeSinceStartup < until) { _g.AutoConfirm = true; yield return Wait(3); } Expect(over, "the fight is over"); yield return Wait(5);
            }
            Finish();
        }
    }
}
