// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
// A folder with the original game that is used where it lies, and the dialog to choose one.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Pal4.Core
{
    public static class GameFolder
    {
        /// The gamedata folder that belongs to what the player has chosen: the folder of the game, gamedata itself, something in it, or a folder with the game in it. Throws PackageException with words for the player.
        public static string Find(string chosen)
        {
            if (string.IsNullOrEmpty(chosen) || !Directory.Exists(chosen)) throw new PackageException("所选目录不存在或无法访问，请重新选择。");
            chosen = Path.GetFullPath(chosen); string found = In(chosen); if (found == null && Path.GetDirectoryName(chosen) is string up && File.Exists(Path.Combine(up, "script.cpk"))) found = up;
            if (found == null) foreach (string d in Below(chosen)) if ((found = In(d)) != null) break;
            if (found == null) throw new PackageException(Directory.Exists(Path.Combine(chosen, "basedata")) ? "这是《仙剑奇侠传三》或《外传》的游戏目录，\n请选择《仙剑奇侠传四》的游戏目录。" : "所选目录里没有找到游戏数据（gamedata 文件夹），\n请选择《仙剑奇侠传四》的游戏目录。");
            List<string> gone = DataPackage.Missing(found); if (gone.Count > 0) throw new PackageException("这个目录里的游戏数据不完整，缺少：\n" + string.Join("、", gone)); return found;
        }
        static string In(string d) => File.Exists(Path.Combine(d, "script.cpk")) ? d : File.Exists(Path.Combine(d, "gamedata", "script.cpk")) ? Path.Combine(d, "gamedata") : null;
        static string[] Below(string d) { try { return Directory.GetDirectories(d); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new string[0]; } }
        /// Folders with the game near a place: in it, beside it, and up to so many folders above.
        public static List<string> Around(string place, int up)
        {
            var l = new List<string>(); for (string d = place; d != null && up >= 0; d = Path.GetDirectoryName(d), up--) { if (Path.GetDirectoryName(d) == null) break; foreach (string at in new[] { d }) Add(at); foreach (string at in Below(d)) Add(at); } return l;
            void Add(string at) { string g = In(at); if (g != null && !l.Contains(g) && DataPackage.Missing(g).Count == 0) l.Add(g); }
        }
    }

    /// The folder dialog of Windows (IFileOpenDialog). Called through its table, because classes of COM are not made by every kind of build.
    public static class FolderDialog
    {
        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, uint kind); [DllImport("ole32.dll")] static extern void CoUninitialize(); [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p); [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid kind, IntPtr outer, uint where, ref Guid face, out IntPtr made);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid face, out IntPtr item); [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Self(IntPtr o); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Take(IntPtr o, IntPtr a); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Number(IntPtr o, uint n); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Give(IntPtr o, out IntPtr a); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Text(IntPtr o, uint kind, out IntPtr text);
        static T Entry<T>(IntPtr o, int n) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), n * IntPtr.Size));
        static void Good(int r) { if (r < 0) throw new IOException($"文件夹窗口打不开（{r:X}）"); }
        /// Returns null when the player closes it without a choice. With look the dialog is made ready but not shown; a test uses that.
        public static string Open(string title, string start, bool look = false)
        {
            const uint folders = 0x20, onlyFiles = 0x40, stay = 0x8, exists = 0x800, asPath = 0x80058000; const int cancelled = unchecked((int)0x800704C7); var kind = new Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7"); var face = new Guid("D57C7288-D4AD-4768-BE02-9D969532D960"); var item = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            IntPtr dialog = IntPtr.Zero, near = IntPtr.Zero, got = IntPtr.Zero, text = IntPtr.Zero, words = IntPtr.Zero; bool begun = CoInitializeEx(IntPtr.Zero, 2) >= 0;
            try
            {
                Good(CoCreateInstance(ref kind, IntPtr.Zero, 1, ref face, out dialog)); Good(Entry<Number>(dialog, 9)(dialog, folders | onlyFiles | stay | exists)); words = Marshal.StringToHGlobalUni(title); Good(Entry<Take>(dialog, 17)(dialog, words));
                if (!string.IsNullOrEmpty(start) && Directory.Exists(start) && SHCreateItemFromParsingName(start, IntPtr.Zero, ref item, out near) >= 0) Good(Entry<Take>(dialog, 12)(dialog, near)); if (look) return start;
                int r = Entry<Take>(dialog, 3)(dialog, GetActiveWindow()); if (r == cancelled) return null; Good(r); Good(Entry<Give>(dialog, 20)(dialog, out got)); Good(Entry<Text>(got, 5)(got, asPath, out text)); return Marshal.PtrToStringUni(text);
            }
            finally { if (text != IntPtr.Zero) CoTaskMemFree(text); if (words != IntPtr.Zero) Marshal.FreeHGlobal(words); foreach (IntPtr o in new[] { got, near, dialog }) if (o != IntPtr.Zero) Entry<Self>(o, 2)(o); if (begun) CoUninitialize(); }
        }
    }
}
