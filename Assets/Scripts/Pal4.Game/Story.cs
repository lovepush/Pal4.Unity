// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System;
using Pal4.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pal4.Game
{
    /// How the story is played: by itself, faster, or left out by holding the screen for three seconds. The original has none of this.
    public sealed class StoryPlay
    {
        public const float Need = 3, Grace = 0.35f, Rush = 60; public static readonly float[] Speeds = { 1, 1.5f, 2, 3, 5, 10 };
        readonly Main _g; public StoryPlay(Main g) { _g = g; }
        float _held, _read, _end; bool _armed = true, _paced; float _most; string _line = "";
        /// Running through a scene that the player does not want to see.
        public bool Skipping { get; private set; } public float Held => _held; public int Skips { get; private set; } public int Films { get; private set; } public int Turned { get; private set; } /* for the tests */ public bool? Finger;
        public void CountSkipLine() => Turned++;
        bool Film => !_g.Movie.Finished && !_g.Ui.Frame;
        /// A scene of the story has the picture: no fight, no window, no question.
        public bool Scene => _g.InGame && _g.Battle == null && _g.Scripts.Busy && _g.Windows.Count == 0 && !_g.Ui.MenuOpen;
        /// A finger, the left button or the confirm key is down, wherever it is.
        bool Down(Controls c) { if (Finger.HasValue) return Finger.Value; Pointer p = Pointer.current; bool press = p is Mouse m ? m.leftButton.isPressed : p != null && p.press.isPressed; return press || c.Hold; }

        /// Once in every frame, before anything else is done with the input.
        public void Tick(Controls c)
        {
            float dt = Time.unscaledDeltaTime; bool down = Down(c), may = Options.HoldSkip && (Film || Scene); if (!down) { _held = 0; _armed = true; } else if (_armed && may && !Skipping) _held += dt; else _held = 0;
            if (_held >= Need + Grace) { _held = 0; _armed = false; Skip(); }
            _g.Ui.Hold(_held > Grace ? Mathf.Clamp01((_held - Grace) / Need) : 0, Film ? "过场动画" : "剧情"); if (Skipping) Hurry(); else Pace(); if (!Skipping) Auto(dt);
        }
        internal void Skip() { Skips++; Debug.Log("[story] skip"); if (Film && !_g.Scripts.Busy) { Films++; _g.Movie.Close(); return; } Skipping = true; _end = Time.realtimeSinceStartup + 90; _g.Sound.Hush = true; _g.Sound.StopVoice(); _g.Sound.StopEffects(); _g.Ui.CloseTalk(); _g.Ui.Cover(true); Hurry(); }
        /// The scripts run on as they always do, only much faster and behind a dark picture, so that everything they change is changed.
        void Hurry()
        {
            if (Film) { Films++; _g.Movie.Close(); } if (!Scene || Time.realtimeSinceStartup > _end) { Stop(); return; }
            Time.timeScale = Rush; if (_most == 0) _most = Time.maximumDeltaTime; Time.maximumDeltaTime = 1; _paced = true; _g.Ui.Cover(true); if (_g.Ui.DialogOpen) { Turned++; _g.Ui.CloseTalk(); _g.Sound.StopVoice(); }
        }
        public void Stop() { if (Skipping) Debug.Log("[story] skip ends"); Skipping = false; _g.Sound.Hush = false; _g.Ui.Cover(false); if (_paced) { Time.timeScale = Cheats.Speed; _paced = false; } if (_most > 0) { Time.maximumDeltaTime = _most; _most = 0; } }
        /// The chosen speed holds for scenes of the story only.
        void Pace() { float want = Scene && !Film ? Options.StorySpeed : 1; if (want != 1) { Time.timeScale = want; _paced = true; } else if (_paced) { Time.timeScale = Cheats.Speed; _paced = false; } /* a slow computer must not hold the high speeds back */ if (want > 3) { if (_most == 0) _most = Time.maximumDeltaTime; Time.maximumDeltaTime = 1; } else if (_most > 0) { Time.maximumDeltaTime = _most; _most = 0; } }
        /// Turns to the next line when this one has been spoken, or when there was time to read it.
        void Auto(float dt)
        {
            if (!Options.AutoStory || !_g.Ui.DialogOpen || !Scene) { _read = 0; _line = ""; return; } string s = _g.Ui.PagePlain; if (s != _line) { _line = s; _read = 0; } if (!_g.Ui.TextComplete || _g.Sound.VoiceBusy || _held > Grace) return;
            _read += dt; if (_read >= Rest(s)) { _read = 0; _line = ""; Turned++; _g.NextLine(); }
        }
        /// Seconds that a line stays once it is written out: short after a voice, otherwise by its length.
        public float Rest(string s) => (_g.Sound.Spoke ? 0.5f : 0.7f + 0.075f * s.Length) / Options.StorySpeed;
    }

    /// Speech that goes faster without going up: short pieces are laid over each other where they fit best.
    public static class Stretch
    {
        public static float[] Faster(float[] x, int channels, int rate, float speed)
        {
            int piece = Math.Max(64, rate / 33), half = piece / 2, seek = rate / 100, n = x.Length / channels; if (speed <= 1.01f || n < piece * 3) return x; int outs = (int)(n / speed); var y = new float[outs * channels]; int at = 0, prev = 0;
            for (int o = 0; o + half <= outs; o += half)
            {
                if (o == 0) at = 0; else
                {
                    int want = (int)(o * speed), follow = prev + half; if (want + seek + piece >= n || follow + half >= n) { outs = o; break; } float best = float.MinValue; at = want; for (int d = -seek; d <= seek; d += 4) { int p = want + d; if (p < 0) continue; float dot = 0, own = 1e-6f; for (int i = 0; i < half; i += 6) { float a = x[(follow + i) * channels], b = x[(p + i) * channels]; dot += a * b; own += b * b; } float fit = dot / (float)Math.Sqrt(own); if (fit > best) { best = fit; at = p; } }
                    for (int i = 0; i < half && o + i < outs; i++) { float k = (i + 0.5f) / half; for (int c = 0; c < channels; c++) y[(o + i) * channels + c] = x[(follow + i) * channels + c] * (1 - k) + x[(at + i) * channels + c] * k; } prev = at; continue;
                }
                Array.Copy(x, 0, y, 0, half * channels); prev = 0;
            }
            Array.Resize(ref y, outs * channels); return y;
        }
    }
}
