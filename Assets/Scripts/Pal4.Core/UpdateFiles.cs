// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// The exchange of the files of the program for those of a new version, with a way back.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace Pal4.Core
{
    public static class UpdateFiles
    {
        public const string Exe = "Pal4Unity.exe"; const string Fresh = ".pal4-new", Old = ".pal4-old"; /* what belongs to the player */ static readonly string[] Theirs = { "mods", "mods-removed", "PAL4", "data_path.txt" };
        static bool Kept(string rel) { string top = rel.Split('/', '\\')[0]; return top.StartsWith(".pal4-", StringComparison.OrdinalIgnoreCase) || Theirs.Contains(top, StringComparer.OrdinalIgnoreCase); }
        public static string Hash(string file) { using (SHA256 h = SHA256.Create()) using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }
        public static bool Writable(string folder) { try { string t = Path.Combine(folder, ".pal4-write-" + Guid.NewGuid().ToString("N")); File.WriteAllText(t, ""); File.Delete(t); return true; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; } }
        static void Clear(string folder) { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        static void Room(string folder, long need) { long free = DataPackage.Free(folder); if (free >= 0 && free < need + (50L << 20)) throw new PackageException($"空间不够：还需要 {DataPackage.Size(need + (50L << 20) - free)}"); }

        /// Unpacks a version of the program without the folder that its ZIP begins with.
        public static int Unpack(string zip, string folder, Action<float> told = null)
        {
            Clear(folder); Directory.CreateDirectory(folder); string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar; using (ZipArchive a = ZipFile.OpenRead(zip))
            {
                var all = a.Entries.Where(e => !e.FullName.EndsWith("/", StringComparison.Ordinal)).ToList(); ZipArchiveEntry exe = all.Find(e => e.Name == Exe); if (exe == null) throw new PackageException("更新包里没有程序"); string top = exe.FullName.Substring(0, exe.FullName.Length - Exe.Length); long sum = all.Sum(e => e.Length), done = 0; Room(folder, sum);
                foreach (ZipArchiveEntry e in all) { if (!e.FullName.StartsWith(top, StringComparison.Ordinal)) throw new PackageException("更新包的结构不对"); string to = Path.GetFullPath(Path.Combine(folder, e.FullName.Substring(top.Length))); if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new PackageException("更新包的结构不对"); Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to); done += e.Length; told?.Invoke(done / (float)Math.Max(1, sum)); } return all.Count;
            }
        }

        /// Another program may look into a file for a moment.
        static void Again(Action a, int tries) { for (int i = 1; ; i++) try { a(); return; } catch (Exception e) when (i < tries && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(250); } }
        static List<string> Of(string folder) { string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar; return Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(x => x.Substring(root.Length)).ToList(); }
        static void Tidy(params string[] folders) { foreach (string f in folders) try { Clear(f); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        /// Puts a new version in the place of the old one. All files are first brought beside the old ones; only then they change places, and everything goes back when one cannot. What the player has put there stays.
        public static int Put(string from, string to, Action<float> told = null, int tries = 40)
        {
            string fresh = Path.Combine(to, Fresh), old = Path.Combine(to, Old); void Folder(string f) => Directory.CreateDirectory(Path.GetDirectoryName(f)); List<string> files = Of(from).Where(f => !Kept(f)).ToList(); if (!files.Contains(Exe)) throw new PackageException("更新包里没有程序");
            /* the power failed in the middle of an earlier try */ if (Directory.Exists(old)) foreach (string f in Of(old)) if (!File.Exists(Path.Combine(to, f))) { Folder(Path.Combine(to, f)); File.Move(Path.Combine(old, f), Path.Combine(to, f)); } Clear(old); Clear(fresh);
            var moved = new List<(string file, bool had)>(); try
            {
                Room(to, files.Sum(f => new FileInfo(Path.Combine(from, f)).Length)); int n = 0; foreach (string f in files) { string t = Path.Combine(fresh, f); Folder(t); File.Copy(Path.Combine(from, f), t); told?.Invoke(++n / (float)files.Count); }
                foreach (string f in files) { string at = Path.Combine(to, f), was = Path.Combine(old, f); bool had = File.Exists(at); Folder(was); Folder(at); if (had) Again(() => File.Move(at, was), tries); moved.Add((f, had)); Again(() => File.Move(Path.Combine(fresh, f), at), tries); }
            }
            catch { for (int i = moved.Count - 1; i >= 0; i--) { string at = Path.Combine(to, moved[i].file), was = Path.Combine(old, moved[i].file); if (File.Exists(at)) Again(() => File.Delete(at), tries); if (moved[i].had) Again(() => File.Move(was, at), tries); } Tidy(fresh, old); throw; }
            Tidy(fresh, old); return files.Count;
        }
    }
}
