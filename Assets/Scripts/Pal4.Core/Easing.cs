// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;

namespace Pal4.Core
{
    /// Telephones: draws the scene a little less finely while the wished pace is not reached, and finely again when there is room. Where that does not help (something else is slow) it leaves the picture alone.
    public sealed class Easing
    {
        public const double Least = 0.6, Step = 0.1; const int Rest = 60, First = 12, Longest = 240;
        /// The share of the full height and width.
        public double Share { get; private set; } = 1; double _from = 1, _before; int _slow, _good, _rest, _wait = First, _vain, _since = 1000; bool _look;
        public void Clear() { Share = 1; _from = 1; _slow = _good = _rest = _vain = 0; _wait = First; _since = 1000; _look = false; }
        /// The pictures of the last second. True: the share is another one now.
        public bool Take(double got, double wish)
        {
            if (_since < 1000) _since++; bool slow = got < wish * 0.93; if (_look) { _look = false; if (slow && got < _before * 1.05) _vain++; else _vain = 0; if (_vain >= 3 || _vain > 0 && Share <= Least) { _vain = 0; _rest = Rest; bool other = Share != _from; Share = _from; return other; } }
            if (_rest > 0) { _rest--; return false; }
            if (slow)
            {
                _good = 0; if (_since < 8) { /* finer was too much: the next try comes later */ _wait = Math.Min(_wait * 2, Longest); _since = 1000; } if (Share <= Least) { _slow = 0; return false; } if (++_slow < 2) return false; _slow = 0; if (_vain == 0) _from = Share; _before = got; _look = true;
                Share = Math.Max(Least, Math.Round((Share - Math.Max(Step, Math.Min(2 * Step, Share * (1 - Math.Sqrt(got / wish))))) * 20) / 20); return true;
            }
            _slow = 0; if (Share >= 1) { _good = 0; return false; } if (++_good < _wait) return false; _good = 0; _since = 0; Share = Math.Min(1, Math.Round((Share + Step) * 20) / 20); return true;
        }
    }
}
