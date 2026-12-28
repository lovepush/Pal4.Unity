// The signed list and the exchange of the files of the program, on small folders of its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Pal4.Core;

static class UpdateTests
{
    static int _ok, _bad; static void Expect(bool ok, string what) { if (ok) _ok++; else { _bad++; Console.WriteLine("WRONG " + what); } }
    static bool Fails<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
    static string All(string d) => string.Join(" ", Directory.GetFiles(d, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Select(f => f.Substring(d.Length + 1).Replace('\\', '/') + "=" + File.ReadAllText(f)));
    static void Lay(string d, params string[] files) { foreach (string f in files) { string[] p = f.Split('='); string at = Path.Combine(d, p[0]); Directory.CreateDirectory(Path.GetDirectoryName(at)); File.WriteAllText(at, p[1]); } }
    /// ResourceTests none updates <empty folder> [a list signed by Tools/sign-update.ps1]
    public static int Run(string home, string real)
    {
        home = Path.Combine(Path.GetFullPath(home), "u" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(home); using RSA rsa = RSA.Create(3072); string key = Convert.ToBase64String(rsa.ExportParameters(false).Modulus), hash = new string('a', 64);
        string Sign(string s) => s + "sig " + Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(s), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) + "\n"; string good = Sign($"pal4-update 1\nv1.2-alpha\n{hash} 12 a b.zip\n{hash} 7 c.apk\n");
        UpdateList u = UpdateList.Read(good, key); Expect(u.Tag == "v1.2-alpha" && u.Files.Count == 2 && u.Files[0] == ("a b.zip", 12, hash) && u.Files[1].size == 7, "a signed list"); Expect(UpdateList.Read(good.Replace("\n", "\r\n"), key).Files.Count == 2, "other ends of lines");
        foreach (string s in new[] { good.Replace(" 12 ", " 13 "), good.Replace("v1.2", "v1.3"), good.Replace("aaaa", "aaab"), good.Replace("sig ", "sig A"), good.Substring(0, good.IndexOf("sig")), good.Substring(0, good.Length - 40) + "\n", "", null, "<html>", "pal4-update 1\nsig ", good.Replace("c.apk\n", "c.apk\n" + hash + " 1 x\n") }) Expect(Fails<FormatException>(() => UpdateList.Read(s, key)), "refused: " + (s ?? "null").Split('\n')[0]);
        Expect(Fails<FormatException>(() => UpdateList.Read(good)), "signed by somebody else"); Expect(Fails<FormatException>(() => UpdateList.Read(Sign("pal4-update 1\nv1\nxx 1 y\n"), key)), "a wrong line"); if (real != null) { u = UpdateList.Read(File.ReadAllText(real)); Expect(u.Files.Count > 0, "the list of the script"); Console.WriteLine(u.Tag + ": " + string.Join(", ", u.Files)); }

        string zip = Path.Combine(home, "a.zip"), made = Path.Combine(home, "made"), game = Path.Combine(home, "game"), n = Path.Combine(home, "new"); Lay(made, "P-1.2/Pal4Unity.exe=new", "P-1.2/Pal4Unity_Data/a.dll=new", "P-1.2/Pal4Unity_Data/more/b.txt=new", "P-1.2/说明.txt=new", "P-1.2/mods/own/x.txt=new"); ZipFile.CreateFromDirectory(made, zip); Expect(UpdateFiles.Unpack(zip, n) == 5 && File.ReadAllText(Path.Combine(n, "说明.txt")) == "new", "unpacked without its folder"); Expect(UpdateFiles.Hash(zip) == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zip))).ToLowerInvariant(), "the hash");
        string Bad(string name) { string z = Path.Combine(home, Guid.NewGuid() + ".zip"); using (ZipArchive a = ZipFile.Open(z, ZipArchiveMode.Create)) foreach (string e in new[] { "P/Pal4Unity.exe", name }) using (var w = new StreamWriter(a.CreateEntry(e).Open())) w.Write("x"); return z; } foreach (string e in new[] { "P/../../out.txt", "other.txt", "P/C:/x.txt" }) Expect(Fails<Exception>(() => UpdateFiles.Unpack(Bad(e), Path.Combine(home, "n2"))), "leads outside: " + e); Expect(!File.Exists(Path.Combine(home, "out.txt")), "nothing outside");

        void Old() { if (Directory.Exists(game)) Directory.Delete(game, true); Lay(game, "Pal4Unity.exe=old", "Pal4Unity_Data/a.dll=old", "mods/own/x.txt=mine", "mods/hd/y.txt=mine", "data_path.txt=D:/pal4", "PAL4/gamedata/z.cpk=data", "notes.txt=mine"); }
        const string mine = "data_path.txt=D:/pal4 mods/hd/y.txt=mine mods/own/x.txt=mine notes.txt=mine"; Old(); string before = All(game); Expect(UpdateFiles.Put(n, game) == 4 && All(game) == "PAL4/gamedata/z.cpk=data Pal4Unity.exe=new Pal4Unity_Data/a.dll=new Pal4Unity_Data/more/b.txt=new " + mine + " 说明.txt=new", "exchanged, and the things of the player stay: " + All(game)); Expect(Directory.GetDirectories(game).Length == 3, "nothing left behind");
        Old(); foreach (string held in new[] { "Pal4Unity_Data/a.dll", "Pal4Unity.exe" }) { using (new FileStream(Path.Combine(game, held), FileMode.Open, FileAccess.Read, FileShare.Read)) Expect(Fails<IOException>(() => UpdateFiles.Put(n, game, null, 2)), "a file in use stops it"); Expect(All(game) == before, "everything is as before: " + All(game)); }
        Old(); Lay(game, ".pal4-old/Pal4Unity.exe=old", ".pal4-old/Pal4Unity_Data/gone.dll=old"); File.Delete(Path.Combine(game, "Pal4Unity.exe")); UpdateFiles.Put(n, game); Expect(File.ReadAllText(Path.Combine(game, "Pal4Unity.exe")) == "new" && File.Exists(Path.Combine(game, "Pal4Unity_Data/gone.dll")), "after a failure of the power"); Expect(UpdateFiles.Writable(game) && !UpdateFiles.Writable(Path.Combine(game, "none")), "writable");
        Directory.Delete(home, true); Console.WriteLine($"updates: {_ok} ok, {_bad} wrong"); return _bad == 0 ? 0 : 1;
    }
}
