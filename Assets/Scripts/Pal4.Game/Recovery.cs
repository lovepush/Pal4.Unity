// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using System.IO;
using System.Threading.Tasks;
using Pal4.Core;
using UnityEngine;

namespace Pal4.Game
{
    /// A telephone ends a program in the background whenever it needs the room. What was played since the last save is kept in a file of its own, which is no save: it is offered once the program starts again, and it is gone when the player has gone back to the title or has lost.
    public sealed class Recovery
    {
        const float Every = 15; readonly Main _g; float _next; SceneView _where; Task _writing; bool _keep; public Recovery(Main g) { _g = g; }
        public static readonly bool Wanted = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-touch") >= 0; static string Place => Path.Combine(GameState.Home, "resume.json");
        /* for the tests */ public int Points { get; private set; } public bool Kept { get { Wait(); return File.Exists(Place); } } public bool Asks { get; private set; }

        /// Every few seconds while the player walks, and as soon as they may walk in a new place; never at the edge of a story, which would not begin again from there.
        public void Tick() { if (!Wanted || _g.Scene == _where && Time.unscaledTime < _next || !_g.CanEscape || _g.Before(2)) return; _where = _g.Scene; _next = Time.unscaledTime + Every; Point(); }
        public void Point() { if (!Wanted || !_g.CanEscape || _writing != null && !_writing.IsCompleted) return; _g.Stamp(); string f = Place, text = JsonUtility.ToJson(_g.State); Points++; _writing = Task.Run(() => Write(f, text)); }
        /// The program goes into the background or ends: perhaps there is no other moment.
        public void Leave() { if (!Wanted) return; Wait(); if (!_g.CanEscape || _g.Before(2)) return; _g.Stamp(); Write(Place, JsonUtility.ToJson(_g.State)); Points++; }
        void Wait() { try { _writing?.Wait(2000); } catch (AggregateException) { } }
        static void Write(string f, string text) { try { GameState.Put(f, text, false); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning("[resume] " + e.Message); } }
        /// The next way to the title is not the player's own.
        public void Keep() => _keep = true;
        public void Forget() { if (_keep) { _keep = false; return; } if (!Wanted) return; Wait(); try { File.Delete(Place); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[resume] " + e.Message); } }
        /// On the title: asks whether to go on, when something newer than every save was left.
        public void Offer()
        {
            Asks = false; if (!Wanted || !File.Exists(Place)) return; DateTime at = File.GetLastWriteTime(Place); if (GameState.Latest is DateTime t && t >= at) return; GameState s; try { s = GameState.Parse(Place); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning("[resume] " + e.Message); return; }
            Asks = true; _g.Ui.Ask($"上次离开时没有存档，要从那里继续吗？<br/>{(s.Place.Length > 0 ? s.Place : s.World)}　{at:MM-dd HH:mm}", 0); _g.MenuDone(k => { Asks = false; if (k == 0) _g.Enter(s); });
        }
    }
}
