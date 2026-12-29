// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// Rules and layouts are ported from OpenPAL4 (https://github.com/betesla/OpenPAL4), GPL-3.0-or-later.

using System.Collections.Generic;
using System.Linq;

namespace Pal4.Core
{
    public sealed class PuzzlePiece { public int Id, X, Y, W, H, Glyph; public string Image = ""; }
    public enum PuzzleMove { Done, Blocked, Nothing }

    /// The two board games of the story. Sliding blocks: bring the marked block (number 7) down to the gate
    /// within a number of seconds. Channel tiles: lay the pictures of the channel in place within a number of moves.
    public sealed class Puzzle
    {
        const int Wall = -2, Gate = -1; const int Hero = 7;
        // number, x, y, width, height, character
        static readonly string[] Blocks = // the original writes sleep (30496) as 97, a private place in its fontPuzzle
        {
            "1,0,0,1,1,24515;2,0,1,1,1,24576;3,0,3,2,1,21696;4,0,2,2,1,24863;5,2,2,1,1,30171;6,3,2,1,1,31070;7,1,0,2,2,24754",
            "1,2,0,1,1,27849;2,0,1,1,2,28246;3,1,1,2,1,27827;4,3,1,1,1,28330;5,2,2,2,1,27743;6,1,2,1,2,27901;7,0,0,2,1,28023",
            "1,0,0,1,2,29983;2,3,0,1,2,20859;3,1,1,1,2,21463;4,2,1,1,2,23492;5,0,3,2,1,33268;6,2,3,2,1,38477;7,1,0,2,1,20239",
            "1,1,0,2,1,30561;2,0,1,2,1,26197;3,2,1,2,1,20498;4,0,2,1,1,30196;5,1,2,2,1,27785;6,3,2,1,1,26790;8,0,3,2,1,30496;9,2,3,2,1,26127;7,0,0,1,1,37257",
            "1,2,0,1,2,29275;2,0,2,2,2,32650;3,2,2,2,1,20820;4,2,3,1,1,34382;5,3,3,1,1,29482;7,0,0,2,2,39532",
            "1,1,0,1,1,33457;2,1,1,1,1,40060;3,1,2,2,1,33609;4,3,2,1,1,34411;5,0,3,2,2,40857;6,2,3,1,1,27700;8,3,3,1,1,21494;9,2,4,1,1,20113;7,2,0,2,2,34430"
        };
        static readonly int[] BlockSeconds = { 60, 70, 70, 80, 90, 70 };
        // x, y, picture; the number of a tile is its place in the list
        static readonly string[] Tiles =
        {
            "0,0,d;1,1,b;1,2,h;1,3,a;3,2,g",
            "3,0,b;1,1,d;2,1,a;3,1,e;1,2,b;2,2,g;3,3,h",
            "1,0,h;2,1,b;2,2,d;3,2,h;2,3,f;3,3,b",
            "0,0,g;0,1,b;1,1,d;3,1,c;0,2,f;2,2,h;3,2,h;1,3,b;2,3,a",
            "3,0,a;1,1,c;2,1,e;3,1,g;1,2,f;2,2,b;3,2,g;2,3,e",
            "0,0,d;2,0,b;3,0,e;0,1,f;0,2,c;1,2,h;3,2,g;1,3,d;2,3,a",
            "1,0,e;2,0,e;0,1,a;1,1,f;0,2,h;1,2,b;3,2,a;1,3,b;2,3,g",
            "0,0,e;1,0,h;2,0,g;3,0,g;0,1,a;3,1,f;1,2,h;0,3,f;1,3,f;2,3,f;3,3,h",
            "0,0,g;1,0,d;3,0,b;0,1,c;1,1,e;3,1,c;0,2,e;1,2,a;2,2,e;3,2,b;0,3,f;1,3,g;2,3,e;3,3,h",
            "2,0,j1;3,0,i1;0,1,b1;1,1,d1;2,1,i1;3,1,f1;0,2,d1;1,2,g1;0,3,c1;1,3,j1;3,3,i1",
            "0,0,b1;1,0,i1;3,0,h1;0,1,d1;2,1,e1;3,1,h1;0,2,c1;1,2,j1;3,2,a1;2,3,f1;3,3,a1",
            "0,0,d1;1,0,b1;2,0,j1;3,0,j1;2,1,e1;3,1,c1;0,2,i1;1,2,d1;2,2,b1;0,3,a1;1,3,j1;2,3,i1;3,3,g1"
        };
        // number of the tile whose picture belongs at x, y
        static readonly string[] Goals =
        {
            "1,1,0;4,2,3;5,2,2",
            "3,2,0;4,2,1;7,2,3",
            "3,1,1;5,2,2",
            "3,1,0;6,1,2;7,3,3",
            "3,2,0;2,2,1;6,3,2;7,3,3",
            "2,1,0;6,1,1;5,1,2;7,2,2",
            "3,0,0;5,0,1;6,0,2;4,1,2",
            "1,1,0;2,1,1;10,2,2;11,2,3",
            "1,1,0;2,2,0;9,2,1;8,2,2",
            "6,2,2;11,2,3",
            "2,1,1;3,2,0;10,2,2;11,2,3",
            "2,1,1;8,0,1;10,1,3;11,1,2"
        };
        // moves, then x, y, side, shift of the entrance and of the exit
        static readonly string[] Frames =
        {
            "3,1,0,0,0,2,3,0,0",
            "3,3,0,3,1,2,3,0,0",
            "3,1,0,0,0,3,3,0,1",
            "3,0,0,0,1,3,3,0,0",
            "4,3,0,0,1,3,3,0,0",
            "4,0,0,0,0,2,3,0,0",
            "4,1,0,0,0,2,3,0,0",
            "4,3,0,3,1,2,3,0,0",
            "4,1,0,0,0,3,3,0,1",
            "3,3,0,0,2,1,3,0,2",
            "4,2,0,0,2,2,3,0,2",
            "5,3,1,3,2,1,3,0,2"
        };
        public static int Count(bool tiles) => tiles ? Tiles.Length : Blocks.Length;

        public readonly bool Channel; public readonly int Level, Width = 4, Height; public int Moves { get; private set; } = int.MaxValue; public float Seconds { get; private set; } public readonly List<PuzzlePiece> Pieces = new List<PuzzlePiece>(); public readonly List<(int id, int x, int y)> Goal = new List<(int, int, int)>(); public readonly int[] Ends = new int[8]; readonly int[,] _at;
        public Puzzle(bool channel, int level)
        {
            Channel = channel; Level = level; Height = channel ? 4 : 6; _at = new int[Width, Height]; if (!channel) { _at[0, 5] = _at[3, 5] = Wall; _at[1, 5] = _at[2, 5] = Gate; Seconds = BlockSeconds[level]; }
            int n = 0; foreach (string s in (channel ? Tiles : Blocks)[level].Split(';')) { string[] v = s.Split(','); PuzzlePiece p = channel ? new PuzzlePiece { Id = ++n, X = int.Parse(v[0]), Y = int.Parse(v[1]), W = 1, H = 1, Image = v[2] } : new PuzzlePiece { Id = int.Parse(v[0]), X = int.Parse(v[1]), Y = int.Parse(v[2]), W = int.Parse(v[3]), H = int.Parse(v[4]), Glyph = int.Parse(v[5]) }; if (Fits(p, p.X, p.Y)) { Paint(p, p.Id); Pieces.Add(p); } }
            if (!channel) return; foreach (string s in Goals[level].Split(';')) { string[] v = s.Split(','); Goal.Add((int.Parse(v[0]), int.Parse(v[1]), int.Parse(v[2]))); } string[] f = Frames[level].Split(','); Moves = int.Parse(f[0]); for (int i = 0; i < 8; i++) Ends[i] = int.Parse(f[i + 1]);
        }
        void Paint(PuzzlePiece p, int v) { for (int x = p.X; x < p.X + p.W; x++) for (int y = p.Y; y < p.Y + p.H; y++) _at[x, y] = v; }
        bool Fits(PuzzlePiece p, int x, int y)
        {
            if (System.Math.Abs(x - p.X) + System.Math.Abs(y - p.Y) > 1 || x < 0 || y < 0 || x + p.W > Width || y + p.H > Height) return false;
            for (int i = x; i < x + p.W; i++) for (int j = y; j < y + p.H; j++) { int v = _at[i, j]; if (v != 0 && v != p.Id && !(v == Gate && p.Id == Hero && !Channel)) return false; } return true;
        }
        public PuzzlePiece Find(int id) => Pieces.FirstOrDefault(p => p.Id == id);
        public PuzzlePiece At(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height || _at[x, y] <= 0 ? null : Find(_at[x, y]);
        public bool Can(PuzzlePiece p, int dx, int dy) => p != null && Moves > 0 && Fits(p, p.X + dx, p.Y + dy);
        public PuzzleMove Move(PuzzlePiece p, int dx, int dy)
        {
            if (p == null || Won || Lost) return PuzzleMove.Nothing; if (!Can(p, dx, dy)) return PuzzleMove.Blocked; Paint(p, 0); p.X += dx; p.Y += dy; Paint(p, p.Id); if (Channel) Moves--; return PuzzleMove.Done;
        }
        /// A touched empty cell pulls the chosen piece one step towards it.
        public PuzzleMove Towards(PuzzlePiece p, int x, int y)
        {
            if (p == null) return PuzzleMove.Nothing; int tx = x > p.X ? x - p.W + 1 : x, ty = y > p.Y ? y - p.H + 1 : y; return System.Math.Abs(tx - p.X) + System.Math.Abs(ty - p.Y) != 1 ? PuzzleMove.Blocked : Move(p, tx - p.X, ty - p.Y);
        }
        public bool Won => Channel ? Goal.All(g => { PuzzlePiece want = Find(g.id), have = At(g.x, g.y); return want != null && have != null && want.Image == have.Image; }) : _at[1, 5] == Hero || _at[2, 5] == Hero;
        public bool Lost => (Channel ? Moves <= 0 : Seconds <= 0) && !Won; public void Pass(float seconds) { if (!Channel && !Won) Seconds = System.Math.Max(0, Seconds - seconds); }
        public string Key() { var c = new char[Width * Height]; foreach (PuzzlePiece p in Pieces) for (int x = p.X; x < p.X + p.W; x++) for (int y = p.Y; y < p.Y + p.H; y++) c[y * Width + x] = (char)(p.Id + 1); return new string(c); }
        /// The shortest way to win from here as (piece, dx, dy), or null when there is none within the moves left.
        public List<(int id, int dx, int dy)> Solve()
        {
            // pieces that look and move alike may be swapped without making a new position
            int n = Pieces.Count; var kind = new char[n]; var images = new List<string>(); for (int i = 0; i < n; i++) { PuzzlePiece p = Pieces[i]; if (Channel) { if (!images.Contains(p.Image)) images.Add(p.Image); kind[i] = (char)(images.IndexOf(p.Image) + 1); } else kind[i] = p.Id == Hero ? (char)9 : (char)(p.W * 3 + p.H - 3); }
            var c = new char[Width * Height]; string Look() { for (int i = 0; i < c.Length; i++) c[i] = '0'; /* no zero characters: some runtimes stop hashing a text there */ for (int i = 0; i < n; i++) { PuzzlePiece p = Pieces[i]; for (int x = p.X; x < p.X + p.W; x++) for (int y = p.Y; y < p.Y + p.H; y++) c[y * Width + x] = (char)('0' + kind[i]); } return new string(c); }
            byte[] Save() { var s = new byte[n * 2]; for (int i = 0; i < n; i++) { s[i * 2] = (byte)Pieces[i].X; s[i * 2 + 1] = (byte)Pieces[i].Y; } return s; }
            void Load(byte[] s, int left) { foreach (PuzzlePiece p in Pieces) Paint(p, 0); for (int i = 0; i < n; i++) { Pieces[i].X = s[i * 2]; Pieces[i].Y = s[i * 2 + 1]; } if (!Channel) _at[1, 5] = _at[2, 5] = Gate; foreach (PuzzlePiece p in Pieces) Paint(p, p.Id); Moves = left; }
            byte[] start = Save(); int moves = Moves; var seen = new HashSet<string> { Look() }; var line = new List<(byte[] at, int from, int depth, int id, int dx, int dy)> { (start, -1, 0, 0, 0, 0) }; int found = -1; int[] sx = { 1, -1, 0, 0 }, sy = { 0, 0, 1, -1 };
            for (int k = 0; k < line.Count && found < 0; k++)
            {
                var (at, _, depth, _, _, _) = line[k]; if (Channel && depth >= moves) break; Load(at, Channel ? moves - depth : moves);
                for (int i = 0; i < n && found < 0; i++) for (int d = 0; d < 4; d++) { PuzzlePiece p = Pieces[i]; if (Move(p, sx[d], sy[d]) != PuzzleMove.Done) continue; bool won = Won; if (seen.Add(Look())) { line.Add((Save(), k, depth + 1, p.Id, sx[d], sy[d])); if (won) { found = line.Count - 1; break; } } Load(at, Channel ? moves - depth : moves); }
            }
            Load(start, moves); if (found < 0) return null; var way = new List<(int, int, int)>(); for (int k = found; line[k].from >= 0; k = line[k].from) way.Add((line[k].id, line[k].dx, line[k].dy)); way.Reverse(); return way;
        }
    }
}
