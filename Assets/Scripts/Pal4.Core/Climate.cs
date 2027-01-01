// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Weather that changes by itself. The original has weather only where a story asks for it; what fits which place is chosen here.

using System;

namespace Pal4.Core
{
    public enum Sky { Clear, Rain, Downpour, Snow, Blizzard, Fog, Sand, Petals }

    /// Which weather a place can have, as shares of its bad days in the order of the list above. Null: under water, in the realm of the dead, in a tower or a room there is none.
    public static class Climate
    {
        static readonly int[] Mild = { 0, 40, 18, 0, 0, 24, 0, 18 }, Coast = { 0, 45, 28, 0, 0, 27, 0, 0 }, Hills = { 0, 34, 16, 0, 0, 38, 0, 12 }, Cold = { 0, 0, 0, 54, 18, 28, 0, 0 }, Dry = { 0, 12, 0, 0, 0, 0, 88, 0 }, Cave = { 0, 0, 0, 0, 0, 1, 0, 0 };
        public static int[] Of(string world, string scene)
        {
            string w = (world ?? "").ToUpperInvariant(), s = (scene ?? "").ToUpperInvariant(); /* rooms: N01, SN03, CN05Ya */ for (int i = 0; i + 1 < s.Length; i++) if (s[i] == 'N' && char.IsDigit(s[i + 1])) return null; bool Floor(params string[] of) => Array.IndexOf(of, s.TrimEnd('Y')) >= 0;
            switch (w)
            {
                case "Q02": case "Q03": case "Q04": case "Q08": case "M03": case "M04": case "M12": case "M13": return Mild; case "Q09": return Coast; case "Q01": case "M02": case "M05": return Hills; case "Q05": case "Q07": case "M11": return Dry; case "M15": case "M19": return Cold;
                /* the forbidden ground lies in a cave */ case "Q06": return Floor("Q06H") ? Cave : Cold; /* only its last way is snowed in */ case "M09": return Floor("3") ? Cold : Hills; /* the way out of the tomb */ case "M07": return Floor("9") ? Hills : Cave; /* before the palaces */ case "M17": return Floor("1", "2") ? Hills : null; /* two of its caves burn */ case "M14": return Floor("2") ? Cave : null;
                case "M01": case "M06": case "M10": case "M18": case "M20": case "Q13": return Cave; default: return null;
            }
        }
        /// Nothing falls from the ceiling of a cave: there is only mist over the ground.
        public static bool Covered(int[] climate) => climate == Cave;
        /// Grounds of battles without a sky.
        public static bool Roofed(string stage) => Array.IndexOf(Inside, (stage ?? "").ToUpperInvariant()) >= 0; /* it is night there */ public static bool Dark(string stage) => Array.IndexOf(Night, (stage ?? "").ToUpperInvariant()) >= 0; static readonly string[] Night = { "M03B", "M04", "M15A" }, Inside = { "M01", "M06", "M07A", "M07B", "M07C", "M08", "M10A", "M10C", "M13B", "M14", "M16", "M17B", "M17C", "M17D", "M20A", "M20B" };
    }

    /// Good and bad weather in turns. It has dice of its own, so that nothing in the rules of the game changes with it.
    public sealed class WeatherClock
    {
        readonly Random _dice; int[] _place; bool _grew, _begun; public WeatherClock(int seed) { _dice = new Random(seed); } public Sky Now { get; private set; } /* seconds until it changes */ public double Left { get; private set; }
        /// Goes on in the next place if it fits there; otherwise that place has weather of its own. In a room it waits outside.
        public void Enter(int[] climate) { _place = climate; if (climate == null || _begun && Fits(Now)) return; _begun = true; Set(_dice.NextDouble() < 0.5 ? Sky.Clear : Pick()); Left *= 0.3 + 0.7 * _dice.NextDouble(); }
        public bool Fits(Sky s) => _place != null && (s == Sky.Clear || _place[(int)s] > 0);
        public void Tick(double seconds) { if (_place == null) return; Left -= seconds; if (Left > 0) return; Sky next = Sky.Clear; if (Now == Sky.Clear) next = Pick(); else if (!_grew && _dice.NextDouble() < 0.35 && Fits(Kin(Now)) && Kin(Now) != Now) { next = Kin(Now); Set(next); _grew = true; return; } Set(next); }
        /// Rain may grow into a downpour or calm down, snow into a storm.
        static Sky Kin(Sky s) => s == Sky.Rain ? Sky.Downpour : s == Sky.Downpour ? Sky.Rain : s == Sky.Snow ? Sky.Blizzard : s == Sky.Blizzard ? Sky.Snow : s;
        public void Set(Sky s) { _grew = false; Now = s; double few = s == Sky.Clear ? 150 : 100, many = s == Sky.Clear ? 360 : s == Sky.Downpour || s == Sky.Blizzard || s == Sky.Sand ? 180 : 270; Left = few + (many - few) * _dice.NextDouble(); }
        /// Bad weather at once, for somebody who has just asked for it.
        public void Stir() { if (_place != null) Set(Pick()); }
        Sky Pick() { int all = 0; foreach (int n in _place) all += n; int at = _dice.Next(all); for (int i = 0; i < _place.Length; i++) if ((at -= _place[i]) < 0) return (Sky)i; return Sky.Clear; }
    }
}
