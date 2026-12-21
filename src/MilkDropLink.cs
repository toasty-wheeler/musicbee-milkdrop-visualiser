using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace RetroVis
{
  // MilkDrop 3.37's MilkPanel channel (reverse-engineered, see docs/milkdrop3-ipc.md) and its
  // preset-list order. MilkDrop has no "load this file" command, so a preset is loaded by
  // driving its own preset list: Esc, L, Home, Down x position, Enter.
  public static class MilkDropLink
  {
    // Text command into XMD3X (+ XMD3X_MTX, XMD3X_EVT). Returns false if MilkDrop isn't listening.
    public static bool Send(string cmd)
    {
      IntPtr map = OpenFileMapping(2 /*FILE_MAP_WRITE*/, false, "XMD3X");
      if (map == IntPtr.Zero) return false;
      try
      {
        IntPtr view = MapViewOfFile(map, 2, 0, 0, UIntPtr.Zero);
        if (view == IntPtr.Zero) return false;
        IntPtr mtx = OpenMutex(0x00100000 /*SYNCHRONIZE*/, false, "XMD3X_MTX");
        if (mtx != IntPtr.Zero) WaitForSingleObject(mtx, 1000);
        var bytes = new byte[1024];
        var enc = Encoding.UTF8.GetBytes(cmd);
        Array.Copy(enc, bytes, Math.Min(enc.Length, bytes.Length - 1));
        Marshal.Copy(bytes, 0, view, bytes.Length);
        if (mtx != IntPtr.Zero) { ReleaseMutex(mtx); CloseHandle(mtx); }
        UnmapViewOfFile(view);
      }
      finally { CloseHandle(map); }
      IntPtr ev = OpenEvent(2 /*EVENT_MODIFY_STATE*/, false, "XMD3X_EVT");
      if (ev == IntPtr.Zero) return false;
      SetEvent(ev); CloseHandle(ev);
      return true;
    }

    // Path of the preset MilkDrop is showing (published after "X1"), resolved against its folder.
    public static string CurrentPreset(string installDir)
    {
      IntPtr map = OpenFileMapping(4 /*FILE_MAP_READ*/, false, "MD3PANEL");
      if (map == IntPtr.Zero) return null;
      try
      {
        IntPtr view = MapViewOfFile(map, 4, 0, 0, UIntPtr.Zero);
        if (view == IntPtr.Zero) return null;
        var b = new byte[1024]; Marshal.Copy(view, b, 0, b.Length); UnmapViewOfFile(view);
        int n = Array.IndexOf(b, (byte)0); if (n <= 0) return null;
        string s = Encoding.UTF8.GetString(b, 0, n).Trim();
        if (s.Length == 0) return null;
        try { return Path.IsPathRooted(s) ? s : Path.GetFullPath(Path.Combine(installDir, s)); } catch { return null; }
      }
      finally { CloseHandle(map); }
    }

    // ---------- MilkDrop's preset list ----------
    // Order: "*.." and subfolders ("*name") first, then .milk/.milk2 files; names compared with
    // MilkDrop's LC2UC table: case-insensitive by character code, except that a space sorts
    // after every other character. Verified against 3.37.
    public static List<string> ListEntries(string dir)
    {
      var specials = new List<string> { "*.." };
      var files = new List<string>();
      foreach (var d in Directory.GetDirectories(dir))
      {
        var a = new DirectoryInfo(d).Attributes;
        if ((a & (FileAttributes.Hidden | FileAttributes.System)) == 0) specials.Add("*" + Path.GetFileName(d));
      }
      foreach (var f in Directory.GetFiles(dir))
      {
        string n = Path.GetFileName(f);
        if (n.EndsWith(".milk", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".milk2", StringComparison.OrdinalIgnoreCase)) files.Add(n);
      }
      specials.Sort(Compare); files.Sort(Compare);
      specials.AddRange(files);
      return specials;
    }

    static int Key(char c) => c == ' ' ? 255 : (c >= 'A' && c <= 'Z') ? c + 32 : c;

    public static int Compare(string a, string b)
    {
      int i = 0;
      while (i < a.Length && i < b.Length && Key(a[i]) == Key(b[i])) i++;
      if (i == a.Length && i == b.Length) return 0;
      if (i == a.Length) return -1;
      if (i == b.Length) return 1;
      return Key(a[i]) < Key(b[i]) ? -1 : 1;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr MapViewOfFile(IntPtr map, uint access, uint hi, uint lo, UIntPtr size);
    [DllImport("kernel32.dll")] static extern bool UnmapViewOfFile(IntPtr view);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr OpenEvent(uint access, bool inherit, string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr OpenMutex(uint access, bool inherit, string name);
    [DllImport("kernel32.dll")] static extern bool SetEvent(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool ReleaseMutex(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
  }
}
