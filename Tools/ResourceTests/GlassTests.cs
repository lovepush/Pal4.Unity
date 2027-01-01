// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// How much of every surface of the game can be seen through, and that solid ones are known as solid.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pal4.Core;

static class GlassTests
{
    /// What has been looked at by eye, or counted: place|picture|how it is drawn.
    static readonly string[] Known = { "m19/2.bsp|zjsi1-4|Solid", "m19/2.bsp|zjtai4-4|Solid", "m19/2.bsp|zjsi3|Solid", "m19/2.bsp|shibei|Solid", "fight-m19a/m19a.bsp|qiang_06|Solid", "fight-m19b/m19b.bsp|zjtai4-3|Solid", "q04/q04c.bsp|hehua|Solid", "q10/n05.bsp|ground 03|Solid", "q06/qn02.bsp|sui01|Solid", "q06/qn21_clipna.dff|bu lian 02|Edges", "q10/q10_clip.dff|jbptga22|Edges", "q14/bn05.bsp|crystal 03|Edges", "q06/qn22.bsp|mm01|Veil", "q10/n03.bsp|shi tou 03|Veil", "q04/q04c_clipna.dff|hehua|Thin", "m09/1_clipna.dff|pb01|Thin" };
    static readonly string[] Ends = { ".dds", ".tga", ".png", ".bmp", "" };
    public static int Run(string root, string file)
    {
        var all = new ConcurrentBag<string>(); var covers = new ConcurrentDictionary<string, Cover>(); int strange = 0, parts = 0; Parallel.ForEach(Directory.GetFiles(Path.Combine(root, "PALWorld"), "*.cpk", SearchOption.AllDirectories).Concat(new[] { "palobject.cpk", "palweapon.cpk" }.Select(x => Path.Combine(root, x))), new ParallelOptions { MaxDegreeOfParallelism = 8 }, p =>
        {
            using var a = new CpkArchive(p); string cpk = (p.IndexOf("CombatWorld", StringComparison.OrdinalIgnoreCase) >= 0 ? "fight-" : "") + Path.GetFileNameWithoutExtension(p).ToLowerInvariant(); var pictures = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase); foreach (string f in a.ListFiles().Where(x => x.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".dff", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                string dir = f.Substring(0, f.LastIndexOfAny(new[] { (char)92, (char)47 }) + 1); IEnumerable<RwMesh> l; try { byte[] b = a.Read(f); l = f.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase) ? RenderWare.ReadWorld(b) : RenderWare.ReadClump(b).Geometries; } catch { continue; }
                foreach (var g in l.Where(g => g.Uv0 != null && g.Hook.Length == 0).SelectMany(g => g.Parts.Select(q => (g, q))).Where(x => x.q.Key.Texture.Length > 0).GroupBy(x => x.q.Key.Texture.ToLowerInvariant() + "|" + (x.q.Key.Color >> 24)))
                {
                    string name = g.First().q.Key.Texture; if (!pictures.TryGetValue(dir + name, out Image im)) { foreach (string e in Ends) if (a.Exists(dir + name + e)) { try { im = Image.Decode(a.Read(dir + name + e)); } catch { } break; } pictures[dir + name] = im; if (im == null) System.Threading.Interlocked.Increment(ref strange); } if (im == null) continue; int kind = Image.AlphaKind(im.Rgba); var map = new AlphaMap(im.Rgba, im.Width, im.Height); var sums = new float[4]; uint own = g.First().q.Key.Color >> 24; bool corner = false; double area = 0; var used = new double[10]; int many = 0;
                    foreach (var (m, q) in g) for (int i = 0; i + 2 < q.Value.Count; i += 3)
                    {
                        int x = q.Value[i], y = q.Value[i + 1], z = q.Value[i + 2]; Vec3 A = m.Positions[x], B = m.Positions[y], C = m.Positions[z]; double ux = B.X - A.X, uy = B.Y - A.Y, uz = B.Z - A.Z, vx = C.X - A.X, vy = C.Y - A.Y, vz = C.Z - A.Z, cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx, big = Math.Sqrt(cx * cx + cy * cy + cz * cz) / 2; many++; area += big; if (m.Colors != null) corner |= (m.Colors[x] >> 24) < 255 || (m.Colors[y] >> 24) < 255 || (m.Colors[z] >> 24) < 255; if (kind == 0) continue; map.Add(sums, (float)big, m.Uv0[x].X, 1 - m.Uv0[x].Y, m.Uv0[y].X, 1 - m.Uv0[y].Y, m.Uv0[z].X, 1 - m.Uv0[z].Y);
                        for (int s = 0; s < 12; s++) for (int r = 0; r + s < 12; r++) { double k = (s + 0.33) / 12, h = (r + 0.33) / 12, o = 1 - k - h, U = m.Uv0[x].X * o + m.Uv0[y].X * k + m.Uv0[z].X * h, V = 1 - (m.Uv0[x].Y * o + m.Uv0[y].Y * k + m.Uv0[z].Y * h); int px = (int)((U - Math.Floor(U)) * im.Width), py = (int)((V - Math.Floor(V)) * im.Height); byte al = im.Rgba[(Math.Min(py, im.Height - 1) * im.Width + Math.Min(px, im.Width - 1)) * 4 + 3]; used[al < 8 ? 0 : al < 64 ? 1 : al < 90 ? 2 : al < 128 ? 3 : al < 179 ? 4 : al < 204 ? 5 : al < 217 ? 6 : al < 230 ? 7 : al < 250 ? 8 : 9] += big / 78; }
                    }
                    System.Threading.Interlocked.Increment(ref parts); if (kind == 0 && own == 255 && !corner) continue; if (kind == 2) covers[$"{cpk}/{Path.GetFileName(f.Replace((char)92, (char)47))}|{name}".ToLowerInvariant()] = AlphaMap.Of(sums); double sum = Math.Max(1e-9, used.Sum()); all.Add(FormattableString.Invariant($"{kind}|{cpk}|{f}|{name}|{own}|{(corner ? 1 : 0)}|{many}|{area:0}|{(g.First().q.Key.UvAnims.Length > 0 ? 1 : 0)}|{string.Join((char)44, used.Select(v => (v / sum * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)))}|{im.Width}x{im.Height}|{AlphaMap.Of(sums)}"));
                }
            }
        }); File.WriteAllLines(file, all.OrderBy(x => x)); Console.WriteLine($"{parts} parts, {all.Count} with something to see through, {strange} pictures of another kind; soft pictures: " + string.Join(", ", covers.Values.GroupBy(c => c).OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Count()}"))); int wrong = 0;
        foreach (string k in Known) { int cut = k.LastIndexOf((char)124); string key = k.Substring(0, cut), want = k.Substring(cut + 1); string got = covers.TryGetValue(key, out Cover c) ? c.ToString() : "not there"; if (got != want) { wrong++; Console.WriteLine($"wrong: {key} is {got}, not {want}"); } }
        Console.WriteLine($"{Known.Length - wrong} of {Known.Length} known surfaces are right"); return wrong == 0 ? 0 : 1;
    }
}
