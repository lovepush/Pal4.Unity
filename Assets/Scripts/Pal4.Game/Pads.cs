// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Pal4.Game
{
    /// All gamepads together. A telephone knows several that nobody holds, and a worn stick never comes to rest: only what moves counts as being used.
    public static class Pads
    {
        const float Rest = 0.2f, Pushed = 0.5f, Way = 0.25f;
        sealed class Stick
        {
            bool _alive, _seen; Vector2 _first, _told;
            /// A stick counts from the moment it has been in the middle once or has really moved. Says whether somebody moves it now.
            public bool Ask(Vector2 now, out Vector2 value)
            {
                if (!_seen) { _seen = true; _first = _told = now; } if (!_alive && (now.magnitude < Rest || (now - _first).magnitude > Pushed)) { _alive = true; _told = Vector2.zero; } value = _alive ? now : Vector2.zero; if (!_alive) return false;
                if (now.magnitude < Rest) { _told = Vector2.zero; return false; } bool moved = (now - _told).magnitude > (_told == Vector2.zero ? Pushed : Way); if (moved) _told = now; return moved;
            }
        }
        sealed class Pad { public readonly Stick Left = new Stick(), Right = new Stick(); }
        static readonly Dictionary<int, Pad> All = new Dictionary<int, Pad>(); static int _frame = -1;
        public static Vector2 Left { get; private set; } public static Vector2 Right { get; private set; } /* somebody has pressed or moved something in this frame */ public static bool Stirred { get; private set; } /* the one that was used last */ public static Gamepad Latest { get; private set; }
        /// Once in every frame, before anything is asked.
        public static void Look()
        {
            if (_frame == Time.frameCount) return; _frame = Time.frameCount; Left = Right = Vector2.zero; Stirred = false; if (Latest != null && !Latest.added) Latest = null;
            foreach (Gamepad g in Gamepad.all)
            {
                if (!All.TryGetValue(g.deviceId, out Pad p)) All[g.deviceId] = p = new Pad(); bool on = p.Left.Ask(g.leftStick.ReadValue(), out Vector2 l) | p.Right.Ask(g.rightStick.ReadValue(), out Vector2 r); if (l.sqrMagnitude > Left.sqrMagnitude) Left = l; if (r.sqrMagnitude > Right.sqrMagnitude) Right = r;
                foreach (ButtonControl b in Buttons(g)) on |= b.wasPressedThisFrame; if (on) { Stirred = true; Latest = g; }
            }
        }
        static IEnumerable<ButtonControl> Buttons(Gamepad g) { yield return g.buttonSouth; yield return g.buttonEast; yield return g.buttonWest; yield return g.buttonNorth; yield return g.startButton; yield return g.selectButton; yield return g.dpad.up; yield return g.dpad.down; yield return g.dpad.left; yield return g.dpad.right; yield return g.leftShoulder; yield return g.rightShoulder; yield return g.leftStickButton; yield return g.rightStickButton; }
        /// What the pads do is added to what the keys do.
        internal static void Give(ref Controls c, float turn)
        {
            c.Move += Left; c.Look += Right * 130 * turn * Time.deltaTime;
            foreach (Gamepad g in Gamepad.all) { c.Confirm |= g.buttonSouth.wasPressedThisFrame; c.Hold |= g.buttonSouth.isPressed; c.Cancel |= g.buttonEast.wasPressedThisFrame; c.Menu |= g.startButton.wasPressedThisFrame; c.Prev |= g.leftShoulder.wasPressedThisFrame; c.Next |= g.rightShoulder.wasPressedThisFrame; c.Extra |= g.buttonWest.wasPressedThisFrame; c.Again |= g.buttonNorth.wasPressedThisFrame; c.Skill |= g.buttonWest.wasPressedThisFrame; c.Mark |= g.buttonNorth.wasPressedThisFrame; c.Gait |= g.leftStickButton.wasPressedThisFrame; c.Map |= g.selectButton.wasPressedThisFrame; c.Up |= g.dpad.up.wasPressedThisFrame; c.Down |= g.dpad.down.wasPressedThisFrame; c.Left |= g.dpad.left.wasPressedThisFrame; c.Right |= g.dpad.right.wasPressedThisFrame; }
        }
    }
}
