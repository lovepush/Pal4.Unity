// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Pal4.Game
{
    /// Whether the thing under the pointer is chosen. Lines are drawn anew after a choice and move together with their list, and for the interface that is the same as if the pointer had come to them. Whoever goes on with keys or a gamepad must not lose the place to a mouse that only lies there: it has to be moved or pressed first.
    public struct Arrival
    {
        const float Still = 3; static int _turn; static Vector2 _at; int _told;
        /// Whether keys or a gamepad were used last. Then the line that is meant has to be marked; the pointer shows by itself where it is.
        public static bool ByKeys { get; private set; }
        static bool Moved(Vector2 to) => (to - _at).sqrMagnitude > Still * Still;
        /// Once in every frame: keys let the mouse lie where it is, and it is back as soon as it is moved.
        internal static void Look(bool keyed) { Pointer p = Mouse.current != null ? Mouse.current : Pointer.current; Vector2 now = p != null ? p.position.ReadValue() : default; if (keyed) { ByKeys = true; _turn++; _at = now; } else if (Moved(now)) ByKeys = false; }
        /// The mouse is pressed, or its wheel is turned.
        internal static void Pressed() => ByKeys = false;
        /// Asked when the pointer comes to a thing and whenever it moves on it: it counts when it comes, and once more when it takes over from the keys.
        public bool Counts(PointerEventData e, bool comes)
        {
            if (Fingers.By(e) || Moved(e.position)) ByKeys = false; if (ByKeys || !comes && _told == _turn) return false; _told = _turn; return true;
        }
    }
}
