using System;
using Pal4.Core;

/// Every level of both board games must be winnable within its own number of moves.
static class PuzzleTests
{
    public static int Run()
    {
        int bad = 0; foreach (bool tiles in new[] { false, true }) for (int i = 0; i < Puzzle.Count(tiles); i++)
            {
                var p = new Puzzle(tiles, i); int left = p.Moves; string key = p.Key(); var way = p.Solve(); bool same = p.Key() == key && p.Moves == left; if (way != null) foreach (var (id, dx, dy) in way) if (p.Move(p.Find(id), dx, dy) != PuzzleMove.Done) { Console.WriteLine("  replay failed"); bad++; break; } bool ok = way != null && p.Won && !p.Lost && same; if (!ok) bad++;
                Console.WriteLine($"{(tiles ? "channel" : "blocks")} {i}: pieces {p.Pieces.Count}, {(tiles ? "moves " + left : "seconds " + p.Seconds)}, shortest {(way == null ? "none" : way.Count.ToString())} {(ok ? "" : "BAD")}");
            }
        Console.WriteLine($"puzzles bad {bad}"); return bad == 0 ? 0 : 1;
    }
}
