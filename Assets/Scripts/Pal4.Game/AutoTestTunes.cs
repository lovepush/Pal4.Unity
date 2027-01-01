// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The tunes that neither a place nor a script brings: the big map, the goods of a shop, the title. How a tune gives way to the next. Which room a script asks for.

using System;
using System.Collections;
using System.Linq;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    public sealed partial class AutoTest
    {
        /// -mends Q02/Q02 -parts tunes -progress 100100 [-only map,shop,fly,ends,rooms,title] [-shop shop031] [-door Q02:func1023:1] [-to Q03]
        IEnumerator TunesMend()
        {
            string only = Arg("-only") ?? "map,shop,fly,ends,rooms,title"; Jukebox j = _g.Tune; float Now() => Time.realtimeSinceStartup; string Home() => _g.AreaMusic.Replace(".mp3", ""); bool Is(string t) => t.Length > 0 && _g.Sound.Music.Equals(t, StringComparison.OrdinalIgnoreCase); bool Plays(string t) => Is(t) && _g.Sound.Playing && _g.Sound.Left < float.MaxValue;
            IEnumerator Hear(string want, string what) { float end = Now() + 8; while (Now() < end && !Plays(want)) yield return null; yield return new WaitForSecondsRealtime(0.6f); Note($"{what}: {_g.Sound.Music} at {_g.Sound.MusicAt:0.0}, {j.State}"); Expect(Plays(want) && _g.Sound.Endless, $"{what}: {_g.Sound.Music} instead of {want}, {j.State}"); }
            IEnumerator Real(float s) { yield return new WaitForSecondsRealtime(s); } string home = Home(); yield return Hear(home, "the place");
            if (only.Contains("map"))
            {
                bool shut = false; WorldMapWindow m = _g.WorldMap(() => shut = true); yield return Hear("P01-1", "the big map"); m.Close(); yield return null; Expect(shut && Is(home), "it is shut and the script goes on: " + _g.Sound.Music); yield return Hear(home, "the map is shut");
                j.Play("P23", 0, 0, 1); yield return Hear("P23", "a tune of the story"); m = _g.WorldMap(null); yield return Hear("P01-1", "the big map over it"); _g.CloseWindows(); yield return Hear(home, "its window has gone in another way");
            }
            if (only.Contains("shop"))
            {
                _g.Shop(Arg("-shop") ?? "shop031", "", null, null); yield return null; if (!(Top is ShopWindow w)) { Expect(false, "a shop"); yield break; } yield return Hear(home, "the choice in a shop"); int kind = Array.FindIndex(w.Stock.Kinds, k => k); TradeWindow t = w.Trade(kind, true); yield return Hear("p37", "the goods"); t.Close(); yield return Real(2.5f); yield return Hear("p37", "the choice once more"); float at = _g.Sound.MusicAt; t = w.Trade(kind, kind == 2); yield return Hear("p37", "other goods"); Expect(_g.Sound.MusicAt < at, $"it begins again: {_g.Sound.MusicAt:0.0} after {at:0.0}"); t.Close(); w.Close(); yield return null; Expect(Is(home), "the shop is left: " + _g.Sound.Music); yield return Hear(home, "the shop is left");
            }
            if (only.Contains("ends"))
            {
                j.Play("P24", 0, 0, 1); _g.Sound.PauseMusic(true); yield return Real(2.5f); Expect(Is("P24") && !_g.Sound.Playing, "held before its file was there"); _g.Sound.PauseMusic(false); yield return Hear("P24", "and let go"); yield return Real(2); float at = _g.Sound.MusicAt; j.Play("P24", 0, 0, 1); yield return Hear("P24", "the same tune for the next scene"); Expect(_g.Sound.MusicAt < at, $"it begins again: {_g.Sound.MusicAt:0.0} after {at:0.0}");
                j.Stop(1, 2.5f); yield return null; _g.Sound.Hasten(5); float t0 = Now(); while (!Is(home) && Now() - t0 < 8) yield return null; float took = Now() - t0; Note($"5 seconds before its end; the next begins after {took:0.0}"); Expect(took > 1.5f && took < 3.6f, $"the end of one lies over the beginning of the next: {took:0.0} s"); yield return Hear(home, "after a tune that may end");
            }
            if (only.Contains("fly")) yield return Flight(Hear, Is, Home);
            if (only.Contains("rooms")) yield return Areas();
            if (only.Contains("title")) { _g.ToTitle(); yield return Hear("P01-1", "the title"); }
        }
        /// The whole way: the script at the edge of a town asks, the big map opens, a place is chosen, one arrives there.
        IEnumerator Flight(Func<string, string, IEnumerator> hear, Func<string, bool> plays, Func<string> home)
        {
            string[] door = (Arg("-door") ?? "Q02:func1023:1").Split((char)58); string to = Arg("-to") ?? "Q03"; float end; _g.Safe = 1000; if (!_g.Scripts.Push(door[0], door[1])) { Expect(false, "no script " + door[1]); yield break; } for (end = Time.realtimeSinceStartup + 8; !_g.Ui.MenuOpen && Time.realtimeSinceStartup < end;) yield return null; Expect(_g.Ui.MenuOpen, "the question at the edge of the place"); yield return Wait(5); yield return Shot("edge"); _g.Ui.Highlight(int.Parse(door[2])); _g.Ui.Confirm();
            for (end = Time.realtimeSinceStartup + 8; !(Top is WorldMapWindow) && Time.realtimeSinceStartup < end;) yield return null; if (!(Top is WorldMapWindow m)) { Expect(false, "no big map, the script is at " + _g.Scripts.Where); yield break; } yield return hear("P01-1", "御剑飞行"); yield return Shot("flight"); _g.State.Set("map/" + to, 1); m.Choose(Array.IndexOf(WorldMapWindow.Codes, to)); yield return Wait(3); _g.Ui.Confirm(); bool all = true; for (end = Time.realtimeSinceStartup + 12; Top is WorldMapWindow && Time.realtimeSinceStartup < end;) { all &= plays("P01-1"); yield return null; } Expect(all, "梦游仙 as long as one flies");
            for (end = Time.realtimeSinceStartup + 60; (_g.Loading || _g.Scene == null || _g.Scene.World != to) && Time.realtimeSinceStartup < end;) yield return null; Expect(_g.Scene != null && _g.Scene.World == to, "arrived in " + _g.Scene?.name); yield return Settle(10, b => { }); Expect(_g.Tune.State.StartsWith("Scene", StringComparison.Ordinal) || _g.Tune.State.StartsWith("Script", StringComparison.Ordinal), "the place or its story has the word again: " + _g.Tune.State); if (_g.Tune.State.StartsWith("Scene", StringComparison.Ordinal)) yield return hear(home(), "arrived in " + _g.Scene.name);
        }
        /// Rooms that share their walls with others have a name of their own, and the scripts ask for that one.
        IEnumerator Areas()
        {
            IEnumerator To(string w, string room) { _g.Scripts.Reset(); _g.Ui.CloseTalk(); _g.Ui.CloseMenu(); _g.Locked = false; Expect(_g.Cheats.Go(w, room), $"to {w}/{room}"); yield return null; while (_g.Loading) yield return null; yield return Settle(8, b => { }); _g.Scripts.Reset(); _g.Locked = false; yield return new WaitForSecondsRealtime(2); Note($"{_g.Scene.name}, walls {_g.Scene.Scene}: {(_g.AreaMusic.Length > 0 ? _g.AreaMusic : "silence")}, hears {_g.Sound.Music}"); }
            foreach (string room in new[] { "CN05a", "CN05Ya", "CN05Yb", "CN05Yc" }) { yield return To("Q04", room); bool night = room.Contains("Y"); Expect(_g.Scene.Variant == room && _g.AreaMusic.Length > 0 != night && (night ? _g.Sound.Music.Length == 0 && !_g.Sound.Playing : _g.Sound.Playing), $"{(night ? "night, nothing plays" : "day")} in {room}: {_g.AreaMusic}/{_g.Sound.Music}"); }
            foreach (string f in new[] { "func1013", "func1012" })
            {
                yield return To("Q02", "N08a"); Vector3 was = _g.Player.transform.position; _g.Scripts.Push("Q02", f); yield return null; for (float end = Time.realtimeSinceStartup + 20; (_g.Scripts.Busy || _g.Loading) && Time.realtimeSinceStartup < end;) { if (_g.Ui.DialogOpen) break; yield return null; } Vector3 p = _g.Player.transform.position; Note($"{f} in N08a leads to {_g.Scene.name} {p}, talk {_g.Ui.DialogOpen}"); yield return Shot(f);
                Expect(_g.Scene.Variant == (f == "func1013" ? "N06" : "Q02") && !_g.Ui.DialogOpen, $"the door {f} of N08a: {_g.Scene.name}"); if (f == "func1012") { float x = BitConverter.ToSingle(BitConverter.GetBytes(1151228192), 0), z = BitConverter.ToSingle(BitConverter.GetBytes(-1006568583), 0); Expect(Mathf.Abs(Mathf.Abs(p.x) - Mathf.Abs(x)) < 30 && Mathf.Abs(Mathf.Abs(p.z) - Mathf.Abs(z)) < 30, $"before its own door: {p} for {x:0}/{z:0}"); }
            }
        }
    }
}
