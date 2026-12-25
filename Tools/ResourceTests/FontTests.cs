// Draws characters of the game's fonts and compares their cover with a second, slower way of measuring it.
using System;
using System.IO;
using System.Linq;
using Pal4.Core;
static class FontTests
{
    public static int Run(string root, string file)
    {
        int bad = 0; using var a = new CpkArchive(Path.Combine(root, "ui.cpk")); string words = "云天河：爹以前嘱咐过的，早晚三柱香……你不知道他发起脾气来多可怕！《》“”、—（）ABCxyz0123456789~"; var gbk = new System.Text.StringBuilder(); for (int h = 0xb0; h < 0xf8; h++) for (int l = 0xa1; l < 0xff; l++) gbk.Append(Gbk.Decode(new[] { (byte)h, (byte)l })); string all = gbk.ToString();
        foreach (string n in new[] { "kai.ttf", "simsun.ttc", "systembold.ttf" })
        {
            var f = new TrueType(a.Read("fonts\\" + n)); int none = all.Count(c => c != '?' && f.Glyph(c) == 0), empty = 0, odd = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); int drawn = 0; foreach (char c in all) { int g = f.Glyph(c); if (g == 0) continue; var s = f.Draw(g, 27); drawn++; if (s.Cover == null || s.Cover.All(x => x == 0)) { empty++; continue; } for (int y = 0; y < s.Height; y++) if (s.Cover[y * s.Width + s.Width - 1] > 20) { odd++; break; } }
            double ms = sw.Elapsed.TotalMilliseconds / drawn, worst = 0; foreach (char c in words.Distinct()) { int g = f.Glyph(c); if (g == 0) { Console.WriteLine($"{n}: no '{c}'"); continue; } var s = f.Draw(g, 24); var big = f.Draw(g, 24 * 8); double x = s.Cover == null ? 0 : s.Cover.Sum(v => v / 255.0), y = big.Cover == null ? 0 : big.Cover.Sum(v => v / 255.0) / 64; worst = Math.Max(worst, Math.Abs(x - y) / Math.Max(4, y)); }
            Console.WriteLine($"{n}: units {f.Units} ascent {f.Ascent} descent {f.Descent}, {drawn} drawn, {none} missing, {empty} empty, {odd} leaking, {ms:0.000} ms each, cover differs {worst:P1}"); if (none > 20 || empty > 0 || odd > 0 || worst > 0.06) bad++;
            if (file != null) { const int W = 900, H = 160; var p = new byte[W * H]; int px = 6, row = 0; foreach (char c in words) { int g = f.Glyph(c); int size = 27; float adv = f.Advance(g) * size; if (px + adv > W) { px = 6; row++; } var s = f.Draw(g, size); for (int y = 0; s.Cover != null && y < s.Height; y++) for (int x = 0; x < s.Width; x++) { int X = px + s.Left + x, Y = 30 + row * 34 - s.Top + y; if (X >= 0 && X < W && Y >= 0 && Y < H) p[Y * W + X] = Math.Max(p[Y * W + X], s.Cover[y * s.Width + x]); } px += (int)Math.Round(adv); } using var o = File.Create(file + "." + n + ".pgm"); o.Write(System.Text.Encoding.ASCII.GetBytes($"P5 {W} {H} 255\n")); o.Write(p); }
        }
        return bad;
    }
}
