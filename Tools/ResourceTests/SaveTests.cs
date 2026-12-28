// Saves of the original game are read and written byte for byte. Usage: ResourceTests <gamedata> saves <folder or ZIP>
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Pal4.Core;

static class SaveTests
{
    public static int Run(string from)
    {
        var all = new List<(string name, byte[] data)>(); if (Directory.Exists(from)) foreach (string f in Directory.GetFiles(from, "*.dat")) all.Add((Path.GetFileName(f), File.ReadAllBytes(f)));
        else using (ZipArchive z = ZipFile.OpenRead(from)) foreach (var e in z.Entries.Where(e => e.Name.EndsWith(".dat"))) { using var m = new MemoryStream(); using (Stream s = e.Open()) s.CopyTo(m); all.Add((e.Name, m.ToArray())); }
        int good = 0, bad = 0, refused = 0; foreach (var (name, data) in all)
        {
            try { byte[] b = OfficialSave.Read(data).Write(); if (b.AsSpan().SequenceEqual(data)) good++; else { bad++; int at = 0; while (at < b.Length && at < data.Length && b[at] == data[at]) at++; Console.WriteLine($"{name}: differs at {at}, {data.Length} -> {b.Length}"); } } catch (Exception e) { bad++; Console.WriteLine($"{name}: {e.GetType().Name} {e.Message}"); }
            /* a file that was cut off must be refused, never read halfway */ foreach (double part in new[] { 0, 0.001, 0.3, 0.7, 0.999 }) { try { OfficialSave.Read(data.Take((int)(data.Length * part)).ToArray()); bad++; Console.WriteLine($"{name}: cut to {part} was taken"); } catch (InvalidDataException) { refused++; } }
        }
        Console.WriteLine($"saves: {good} of {all.Count} byte for byte, {refused} broken ones refused, {bad} errors"); return bad == 0 && good > 0 ? 0 : 1;
    }
}
