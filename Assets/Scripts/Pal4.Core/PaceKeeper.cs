// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
using System;

namespace Pal4.Core
{
    /// Some telephones tell of a screen with 120 pictures a second and give a program only 60 of them: a wish for 60 then becomes "every second picture", which is 30. Whoever gets half of the wish asks for twice as much once, and takes it back when that was not the reason.
    public sealed class PaceKeeper
    {
        public double Wish { get; private set; } = 60; public double Screen { get; private set; } = 60; int _times = 1, _low, _rest; bool _trying; int _over; double _before;
        /// What has to be asked for to get the wish.
        public double Ask => Math.Min(Wish * _times, Math.Max(Wish, Screen));
        /// True: something else has to be asked for.
        public bool Set(double wish, double screen)
        {
            double was = Ask; if (Math.Abs(screen - Screen) > 1) { _times = 1; _over = 0; } if (Math.Abs(wish - Wish) > 0.5) { _low = _rest = 0; _trying = false; } Wish = Math.Max(1, wish); Screen = screen; if (!Room) { _times = 1; _trying = false; } return Math.Abs(Ask - was) > 0.1;
        }
        bool Room => Screen >= Wish * 1.9;
        /// The pictures of the last second, counted while nothing was loaded. True: something else has to be asked for.
        public bool Take(double got)
        {
            if (_times > 1)
            {
                if (got > Wish * 1.2) { /* this screen keeps its word; but should only half of the wish come out again afterwards, too many are better than too few */ _trying = false; if (_over++ > 0) return false; _times = 1; _low = 0; return true; }
                if (_trying && got < _before * 1.3) { /* the program is what is slow */ _times = 1; _trying = false; _rest = 30; return true; }
                _trying = false; return false;
            }
            if (_rest > 0) { _rest--; return false; } if (!Room || got > Wish * 0.6 || got < Wish * 0.4) { _low = 0; return false; }
            if (++_low < 2) return false; _low = 0; _before = got; _times = 2; _trying = true; return true;
        }
    }
}
