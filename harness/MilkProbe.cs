// --milkprobe DIR: embeds MilkDrop 3 from DIR off-screen, dumps the MilkPanel shared-memory
// blocks (MD3PANEL / MD3PNCMD), sends preset keys, and dumps again, to learn whether key
// presses change presets and what MilkDrop publishes. Diagnostic only.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Windows.Forms;
using RetroVis;

static class MilkProbe
{
  public static int Run(string installDir)
  {
    Settings.MilkDropExe = Path.Combine(installDir, MilkDropHost.ExeName);
    var form = new ProbeForm { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(800, 450), ShowInTaskbar = false };
    var host = new MilkDropHost { Dock = DockStyle.Fill };
    form.Controls.Add(host);
    var t = new Timer { Interval = 1000 }; int ticks = 0; int step = 0;
    t.Tick += (s, e) =>
    {
      ticks++;
      IntPtr child = FindWindowEx(host.Handle, IntPtr.Zero, "Direct3DWindowClass", null);
      if (child == IntPtr.Zero) { if (ticks > 40) { Console.WriteLine("no window"); t.Stop(); form.Close(); } return; }
      if (ticks < 8) return;
      var presets = Directory.GetFiles(Path.Combine(installDir, "Milkdrop3", "presets"), "*.milk");
      string rel(int i) => "Milkdrop3\\presets\\" + Path.GetFileName(presets[i]);
      string st() => Path.GetFileName(Status());
      void Ch(char c) => PostMessage(child, 0x0102, (IntPtr)c, (IntPtr)1);
      void Key(int vk) { PostMessage(child, 0x0100, (IntPtr)vk, (IntPtr)1); PostMessage(child, 0x0101, (IntPtr)vk, unchecked((IntPtr)(int)0xC0000001)); }
      void Type(string x) { foreach (char c in x) Ch(c); }
      var all = Directory.GetFiles(Path.Combine(installDir, "Milkdrop3", "presets")).Where(f => f.EndsWith(".milk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".milk2", StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName).ToList();
      all.Sort(StringComparer.OrdinalIgnoreCase);
      int[] picks = { 1, 2, 3, 100, 200, 250, 280, 300, 320, 400, 500, 537, 538 };
      if (step == 0) { Send("X1"); step = 1; return; }
      if (step < 4) { step++; return; }
      int k = (step - 4) / 4, ph = (step - 4) % 4; step++;
      if (k >= picks.Length) { Send("X0"); t.Stop(); form.Close(); return; }
      int n = picks[k];
      switch (ph)
      {
        case 0: Ch('L'); break;
        case 1: Key(0x24 /*Home*/); for (int i = 0; i < n; i++) Key(0x28 /*Down*/); break;
        case 2: Key(0x0D); break;
        case 3: { string got = st(); int idx = all.FindIndex(x => x == got); Console.WriteLine($"down {n,3} -> {got}   (my index {idx}, diff {idx - n})"); break; }
      }
    };
    form.Shown += (s, e) => t.Start();
    Application.Run(form);
    MilkDropHost.StopAll();
    return 0;
  }

  static string Status(string name = "MD3PANEL")
  {
    IntPtr map = OpenFileMapping(4, false, name);
    if (map == IntPtr.Zero) return "(no " + name + ")";
    IntPtr view = MapViewOfFile(map, 4, 0, 0, UIntPtr.Zero);
    var b = new byte[4096]; Marshal.Copy(view, b, 0, b.Length);
    UnmapViewOfFile(view); CloseHandle(map);
    int n = Array.IndexOf(b, (byte)0); if (n < 0) n = b.Length;
    return Encoding.UTF8.GetString(b, 0, n);
  }

  // Hypothesis: MilkPanel writes a zero-terminated preset path into MD3PNCMD (under the
  // MD3PNCMD_MTX mutex, if it exists) and signals MD3PNCMD_EVT.
  static void Command(string text)
  {
    IntPtr map = OpenFileMapping(2 /*FILE_MAP_WRITE*/, false, "MD3PNCMD");
    if (map == IntPtr.Zero) { Console.WriteLine("  can't open MD3PNCMD for writing: " + Marshal.GetLastWin32Error()); return; }
    IntPtr view = MapViewOfFile(map, 2, 0, 0, UIntPtr.Zero);
    IntPtr mtx = OpenMutex(0x00100000 /*SYNCHRONIZE*/, false, "MD3PNCMD_MTX");
    Console.WriteLine("  mutex MD3PNCMD_MTX: " + (mtx != IntPtr.Zero ? "exists" : "none"));
    if (mtx != IntPtr.Zero) WaitForSingleObject(mtx, 1000);
    var bytes = new byte[4096];
    var enc = Encoding.Default.GetBytes(text);
    Array.Copy(enc, bytes, Math.Min(enc.Length, 4095));
    Marshal.Copy(bytes, 0, view, bytes.Length);
    if (mtx != IntPtr.Zero) { ReleaseMutex(mtx); CloseHandle(mtx); }
    UnmapViewOfFile(view); CloseHandle(map);
    IntPtr ev = OpenEvent(0x0002 /*EVENT_MODIFY_STATE*/, false, "MD3PNCMD_EVT");
    Console.WriteLine("  event MD3PNCMD_EVT: " + (ev != IntPtr.Zero ? "signalled" : "not found (" + Marshal.GetLastWin32Error() + ")"));
    if (ev != IntPtr.Zero) { SetEvent(ev); CloseHandle(ev); }
  }

  [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr OpenEvent(uint access, bool inherit, string name);
  [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr OpenMutex(uint access, bool inherit, string name);
  [DllImport("kernel32.dll")] static extern bool SetEvent(IntPtr h);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
  [DllImport("kernel32.dll")] static extern bool ReleaseMutex(IntPtr h);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);

  // XMD3X (1 KB) + XMD3X_MTX + XMD3X_EVT: MilkPanel -> MilkDrop command channel (reverse-engineered).
  static void Send(string cmd)
  {
    IntPtr map = OpenFileMapping(2, false, "XMD3X");
    if (map == IntPtr.Zero) { Console.WriteLine("  XMD3X not open: " + Marshal.GetLastWin32Error()); return; }
    IntPtr view = MapViewOfFile(map, 2, 0, 0, UIntPtr.Zero);
    IntPtr mtx = OpenMutex(0x00100000, false, "XMD3X_MTX");
    if (mtx != IntPtr.Zero) WaitForSingleObject(mtx, 1000);
    var bytes = new byte[1024]; var enc = Encoding.UTF8.GetBytes(cmd);
    Array.Copy(enc, bytes, Math.Min(enc.Length, 1023));
    Marshal.Copy(bytes, 0, view, bytes.Length);
    if (mtx != IntPtr.Zero) { ReleaseMutex(mtx); CloseHandle(mtx); }
    UnmapViewOfFile(view); CloseHandle(map);
    IntPtr ev = OpenEvent(2, false, "XMD3X_EVT");
    Console.WriteLine("  XMD3X_EVT: " + (ev != IntPtr.Zero ? "set" : "missing " + Marshal.GetLastWin32Error()));
    if (ev != IntPtr.Zero) { SetEvent(ev); CloseHandle(ev); }
  }

  // Ground truth: CPlugin (RVA 0x14d990) + 0x8e54c = current preset file (wchar[]), MilkDrop 3.37 x64.
  static string Current(IntPtr wnd)
  {
    GetWindowThreadProcessId(wnd, out uint pid);
    var p = System.Diagnostics.Process.GetProcessById((int)pid);
    IntPtr addr = p.MainModule.BaseAddress + 0x14d990 + 0x8e54c;
    IntPtr h = OpenProcess(0x0010 /*VM_READ*/, false, pid);
    var buf = new byte[520];
    ReadProcessMemory(h, addr, buf, buf.Length, out IntPtr _); CloseHandle(h);
    string str = Encoding.Unicode.GetString(buf); int z = str.IndexOf('\0');
    return Path.GetFileName(z >= 0 ? str.Substring(0, z) : str);
  }
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
  [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out IntPtr read);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

  static void Dump(string label)
  {
    Console.WriteLine("=== " + label);
    foreach (var name in new[] { "MD3PANEL", "MD3PNCMD", "Local\\MD3PANEL", "Local\\MD3PNCMD" })
    {
      IntPtr map = OpenFileMapping(4 /*FILE_MAP_READ*/, false, name);
      if (map == IntPtr.Zero) { Console.WriteLine($"  {name}: not open (error {Marshal.GetLastWin32Error()})"); continue; }
      IntPtr view = MapViewOfFile(map, 4, 0, 0, UIntPtr.Zero);
      if (view == IntPtr.Zero) { CloseHandle(map); continue; }
      VirtualQuery(view, out var mbi, (UIntPtr)Marshal.SizeOf(typeof(MEMORY_BASIC_INFORMATION)));
      int size = (int)Math.Min(65536, (long)mbi.RegionSize);
      var bytes = new byte[size]; Marshal.Copy(view, bytes, 0, size);
      Console.WriteLine($"  {name}: {size} bytes, first 64: {BitConverter.ToString(bytes, 0, 64)}");
      foreach (Match m in Regex.Matches(Encoding.ASCII.GetString(bytes), @"[\x20-\x7e]{4,}")) Console.WriteLine($"    A@{m.Index}: {m.Value.Substring(0, Math.Min(160, m.Value.Length))}");
      foreach (Match m in Regex.Matches(Encoding.Unicode.GetString(bytes), @"[\x20-\x7e]{4,}")) Console.WriteLine($"    W@{m.Index * 2}: {m.Value.Substring(0, Math.Min(160, m.Value.Length))}");
      UnmapViewOfFile(view); CloseHandle(map);
    }
  }

  sealed class ProbeForm : Form { protected override bool ShowWithoutActivation => true; }

  [StructLayout(LayoutKind.Sequential)]
  struct MEMORY_BASIC_INFORMATION { public IntPtr BaseAddress, AllocationBase; public uint AllocationProtect; public UIntPtr RegionSize; public uint State, Protect, Type; }
  [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);
  [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr MapViewOfFile(IntPtr map, uint access, uint hi, uint lo, UIntPtr size);
  [DllImport("kernel32.dll")] static extern bool UnmapViewOfFile(IntPtr view);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll")] static extern UIntPtr VirtualQuery(IntPtr addr, out MEMORY_BASIC_INFORMATION mbi, UIntPtr len);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
}

// --milkpresets DIR: loads specific presets through MilkDropHost.LoadPreset and checks the result.
static class MilkPresetTest
{
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  public static int Run(string installDir)
  {
    RetroVis.Settings.MilkDropExe = System.IO.Path.Combine(installDir, RetroVis.MilkDropHost.ExeName);
    var form = new System.Windows.Forms.Form { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(800, 450), ShowInTaskbar = false };
    var host = new RetroVis.MilkDropHost { Dock = System.Windows.Forms.DockStyle.Fill };
    form.Controls.Add(host);
    var t = new System.Windows.Forms.Timer { Interval = 1000 }; int ticks = 0, step = 0, ok = 0, total = 0, closedOk = 0;
    System.Collections.Generic.List<string> files = null; string want = null;
    int[] picks = null;
    t.Tick += (s, e) =>
    {
      ticks++;
      if (ticks < 10) return;
      if (files == null)
      {
        files = host.PresetFiles();
        Console.WriteLine($"list: {files.Count} presets, current: {RetroVis.MilkDropLink.CurrentPreset(installDir)}");
        int n = files.Count;
        picks = new[] { 1, n / 3, 2 * n / 3, n - 1 };
        return;
      }
      int k = step / 6, ph = step % 6; step++;
      if (k >= picks.Length) { Console.WriteLine($"RESULT {ok}/{total} loaded correctly, MilkDrop list closed afterwards {closedOk}/{total}"); t.Stop(); form.Close(); return; }
      if (ph == 0) { want = files[picks[k]]; host.LoadPreset(want); }
      if (ph == 4) { IntPtr md = FindWindowEx(host.Handle, IntPtr.Zero, "Direct3DWindowClass", null); PostMessage(md, 0x0102, (IntPtr)'h', (IntPtr)1); }
      if (ph == 5)
      {
        string after = RetroVis.MilkDropLink.CurrentPreset(installDir);
        bool closed = !string.Equals(after, want, StringComparison.OrdinalIgnoreCase);
        if (closed) closedOk++;
        Console.WriteLine($"     'h' afterwards {(closed ? "loaded a random preset -> list was closed" : "did nothing -> list still OPEN")}");
      }
      if (ph == 3)
      {
        string got = RetroVis.MilkDropLink.CurrentPreset(installDir);
        bool good = string.Equals(got, want, StringComparison.OrdinalIgnoreCase);
        total++; if (good) ok++;
        Console.WriteLine($"{(good ? "OK  " : "FAIL")} #{picks[k]} {System.IO.Path.GetFileName(want)}{(good ? "" : "  got " + System.IO.Path.GetFileName(got))}");
      }
    };
    form.Shown += (s, e) => t.Start();
    System.Windows.Forms.Application.Run(form);
    RetroVis.MilkDropHost.StopAll();
    return 0;
  }
}

// --milkpanel DIR: a second host (like the full-screen window) takes MilkDrop, then closes;
// MilkDrop must return to the first host, same process, still responding.
static class MilkPanelTest
{
  [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int f, int t, out IntPtr r);
  static System.Windows.Forms.Form Off(int x) => new System.Windows.Forms.Form { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(x, -5000), ClientSize = new System.Drawing.Size(640, 360), ShowInTaskbar = false };
  public static int Run(string installDir)
  {
    RetroVis.Settings.MilkDropExe = System.IO.Path.Combine(installDir, RetroVis.MilkDropHost.ExeName);
    var formA = Off(-5000); var hostA = new RetroVis.MilkDropHost { Dock = System.Windows.Forms.DockStyle.Fill }; formA.Controls.Add(hostA);
    System.Windows.Forms.Form formB = null; RetroVis.MilkDropHost hostB = null;
    uint pid0 = 0; int ticks = 0;
    string Where() { IntPtr a = FindWindowEx(hostA.Handle, IntPtr.Zero, "Direct3DWindowClass", null); IntPtr b = hostB != null && !hostB.IsDisposed ? FindWindowEx(hostB.Handle, IntPtr.Zero, "Direct3DWindowClass", null) : IntPtr.Zero; IntPtr w = a != IntPtr.Zero ? a : b; uint pid = 0; if (w != IntPtr.Zero) GetWindowThreadProcessId(w, out pid); bool alive = w != IntPtr.Zero && SendMessageTimeout(w, 0, IntPtr.Zero, IntPtr.Zero, 2, 3000, out IntPtr _) != IntPtr.Zero; return (a != IntPtr.Zero ? "in A" : b != IntPtr.Zero ? "in B" : "nowhere") + $" pid={pid} responding={alive}"; }
    var t = new System.Windows.Forms.Timer { Interval = 1000 };
    t.Tick += (s, e) =>
    {
      ticks++;
      if (ticks == 9) { Console.WriteLine("start:        " + Where()); IntPtr w = FindWindowEx(hostA.Handle, IntPtr.Zero, "Direct3DWindowClass", null); GetWindowThreadProcessId(w, out pid0); formB = Off(-4200); hostB = new RetroVis.MilkDropHost { Dock = System.Windows.Forms.DockStyle.Fill }; formB.Controls.Add(hostB); formB.Show(); }
      if (ticks == 12) { Console.WriteLine("second open:  " + Where()); formB.Close(); }
      if (ticks == 15) { string w = Where(); Console.WriteLine("second closed: " + w); Console.WriteLine(w.StartsWith("in A") && w.Contains("pid=" + pid0) && w.EndsWith("True") ? "RESULT OK: returned to the first host without restarting" : "RESULT FAIL"); t.Stop(); formA.Close(); }
    };
    formA.Shown += (s, e) => t.Start();
    System.Windows.Forms.Application.Run(formA);
    RetroVis.MilkDropHost.StopAll();
    System.Threading.Thread.Sleep(500);
    Console.WriteLine("MilkDrop processes from the test copy left: " + System.Diagnostics.Process.GetProcessesByName("MilkDrop 3").Count(p => { try { return p.MainModule.FileName.StartsWith(installDir, StringComparison.OrdinalIgnoreCase); } catch { return false; } }));
    return 0;
  }
}

static class BarShot
{
  public static int Run(string path)
  {
    var anchor = new System.Windows.Forms.Panel();
    var bar = new RetroVis.OverlayBar(anchor);
    bar.CreateControl(); bar.PerformLayout();
    var sz = bar.Size;
    using (var bmp = new System.Drawing.Bitmap(sz.Width, sz.Height)) { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(bar.BackColor);
      foreach (System.Windows.Forms.Control c in bar.Controls) { using (var cb = new System.Drawing.Bitmap(c.Width, c.Height)) { c.DrawToBitmap(cb, new System.Drawing.Rectangle(0, 0, c.Width, c.Height)); using (var g = System.Drawing.Graphics.FromImage(bmp)) g.DrawImage(cb, c.Left, c.Top); } }
      bmp.Save(path); }
    Console.WriteLine("bar size " + sz);
    return 0;
  }
}

// --listtest PNG: smooth-wheel handling of the preset list, off-screen, no activation.
static class ListTest
{
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  sealed class NoActivate : System.Windows.Forms.Form { protected override bool ShowWithoutActivation => true; }
  public static int Run(string png)
  {
    var files = new System.Collections.Generic.List<string>();
    for (int i = 0; i < 300; i++) files.Add($@"C:\x\Preset number {i:000} - some long author name.milk");
    var form = new NoActivate { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(360, 460), ShowInTaskbar = false };
    var picker = new RetroVis.PresetPicker(files, files[5], p => Console.WriteLine("load " + p)) { Dock = System.Windows.Forms.DockStyle.Fill };
    form.Controls.Add(picker);
    form.Shown += (s, e) =>
    {
      var list = picker.Controls.OfType<RetroVis.SmoothList>().First();
      var fld = typeof(RetroVis.SmoothList).GetField("target", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
      float before = (float)fld.GetValue(list);
      for (int i = 0; i < 24; i++) SendMessage(list.Handle, 0x020A, new IntPtr(unchecked((-30) << 16)), IntPtr.Zero);   // 24 quarter-notches down
      float after = (float)fld.GetValue(list);
      int lines = System.Windows.Forms.SystemInformation.MouseWheelScrollLines;
      Console.WriteLine($"scroll target {before:F0} -> {after:F0} px  (expected about {6 * lines * (list.Font.Height + 8)} px for 6 notches)");
      var t = new System.Windows.Forms.Timer { Interval = 600 };
      t.Tick += (s2, e2) =>
      {
        t.Stop();
        using (var bmp = new System.Drawing.Bitmap(form.ClientSize.Width, form.ClientSize.Height)) { form.DrawToBitmap(bmp, new System.Drawing.Rectangle(System.Drawing.Point.Empty, form.ClientSize)); bmp.Save(png); }
        form.Close();
      };
      t.Start();
    };
    System.Windows.Forms.Application.Run(form);
    return 0;
  }
}

// --milkauto DIR: Next (StepPreset) loads the following preset; Randomise switches on its own.
static class MilkAutoTest
{
  public static int Run(string installDir)
  {
    RetroVis.Settings.MilkDropExe = System.IO.Path.Combine(installDir, RetroVis.MilkDropHost.ExeName);
    RetroVis.Settings.MilkRandomise = false; RetroVis.Settings.MilkSeconds = 3;
    var form = new System.Windows.Forms.Form { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(640, 360), ShowInTaskbar = false };
    var host = new RetroVis.MilkDropHost { Dock = System.Windows.Forms.DockStyle.Fill }; form.Controls.Add(host);
    var t = new System.Windows.Forms.Timer { Interval = 1000 }; int ticks = 0; string a = null; var seen = new System.Collections.Generic.HashSet<string>();
    string Cur() => System.IO.Path.GetFileName(RetroVis.MilkDropLink.CurrentPreset(installDir));
    t.Tick += (s, e) =>
    {
      ticks++;
      if (ticks == 9) { a = Cur(); host.StepPreset(+1); }
      if (ticks == 12)
      {
        var files = host.PresetFiles().ConvertAll(System.IO.Path.GetFileName);
        string want = files[files.IndexOf(a) + 1], got = Cur();
        Console.WriteLine($"Next: {a} -> {got}  {(got == want ? "OK" : "WRONG, wanted " + want)}");
        RetroVis.Settings.MilkRandomise = true;
      }
      if (ticks > 12) seen.Add(Cur());
      if (ticks == 24)
      {
        Console.WriteLine($"Randomise every 3 s for 12 s: {seen.Count} different presets seen ({(seen.Count >= 3 ? "OK" : "WRONG")})");
        RetroVis.Settings.MilkRandomise = false; t.Stop(); form.Close();
      }
    };
    form.Shown += (s, e) => t.Start();
    System.Windows.Forms.Application.Run(form);
    RetroVis.MilkDropHost.StopAll();
    return 0;
  }
}

// --milkidle DIR SECONDS [lock]: count MilkDrop's own preset changes; with "lock", sends L1 first
// and then checks that a LoadPreset still works.
static class MilkIdleTest
{
  public static int Run(string installDir, int seconds, bool doLock)
  {
    RetroVis.Settings.MilkDropExe = System.IO.Path.Combine(installDir, RetroVis.MilkDropHost.ExeName);
    RetroVis.Settings.MilkRandomise = false;
    var form = new System.Windows.Forms.Form { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), ClientSize = new System.Drawing.Size(640, 360), ShowInTaskbar = false };
    var host = new RetroVis.MilkDropHost { Dock = System.Windows.Forms.DockStyle.Fill }; form.Controls.Add(host);
    var t = new System.Windows.Forms.Timer { Interval = 1000 }; int ticks = 0, changes = 0; string last = null; string want = null;
    string Cur() => System.IO.Path.GetFileName(RetroVis.MilkDropLink.CurrentPreset(installDir));
    t.Tick += (s, e) =>
    {
      ticks++;
      if (ticks < 9) return;
      if (ticks == 9) { if (doLock) RetroVis.MilkDropLink.Send("L1"); last = Cur(); return; }
      if (ticks < 9 + seconds) { string c = Cur(); if (c != last) { changes++; Console.WriteLine($"  t={ticks - 9,3}s changed to {c}"); last = c; } return; }
      if (ticks == 9 + seconds) { Console.WriteLine($"{(doLock ? "locked" : "unlocked")}: {changes} automatic changes in {seconds} s"); if (!doLock) { t.Stop(); form.Close(); return; } var files = host.PresetFiles(); want = System.IO.Path.GetFileName(files[files.Count / 2]); host.LoadPreset(files[files.Count / 2]); return; }
      if (ticks == 13 + seconds) { Console.WriteLine($"LoadPreset while locked: {(Cur() == want ? "OK" : "FAILED (" + Cur() + ")")}"); t.Stop(); form.Close(); }
    };
    form.Shown += (s, e) => t.Start();
    System.Windows.Forms.Application.Run(form);
    RetroVis.MilkDropHost.StopAll();
    return 0;
  }
}

// --milkshots DIR OUTDIR name1|name2|...: load each preset, capture the off-screen window.
static class MilkShots
{
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, int flags);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
  [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  sealed class ShotForm : System.Windows.Forms.Form
  {
    protected override bool ShowWithoutActivation => true;
    protected override System.Windows.Forms.CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80; return cp; } }
  }
  public static int Run(string installDir, string outDir, string[] wanted)
  {
    RetroVis.Settings.MilkDropExe = System.IO.Path.Combine(installDir, RetroVis.MilkDropHost.ExeName);
    RetroVis.Settings.MilkRandomise = false;
    System.IO.Directory.CreateDirectory(outDir);
    // One pixel column on the leftmost screen edge, behind every other window: DirectX keeps
    // presenting (it pauses only when a window is entirely off-screen) and DWM can capture it.
    var vs = System.Windows.Forms.SystemInformation.VirtualScreen;
    // Visible on the primary screen (user agreed), topmost but never activated.
    var ps = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
    var form = new ShotForm { StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(ps.Left, ps.Top), ClientSize = new System.Drawing.Size(960, 540), ShowInTaskbar = false, FormBorderStyle = System.Windows.Forms.FormBorderStyle.None, TopMost = true };
    var host = new RetroVis.MilkDropHost { Dock = System.Windows.Forms.DockStyle.Fill }; form.Controls.Add(host);
    var t = new System.Windows.Forms.Timer { Interval = 1000 }; int ticks = 0, k = 0;
    System.Collections.Generic.List<string> files = null;
    t.Tick += (s, e) =>
    {
      ticks++;
      if (ticks < 9) return;
      if (files == null) { files = host.PresetFiles(); }
      int phase = (ticks - 9) % 9;
      if (k >= wanted.Length) { t.Stop(); form.Close(); return; }
      if (phase == 0)
      {
        string f = files.Find(x => System.IO.Path.GetFileNameWithoutExtension(x).Equals(wanted[k], StringComparison.OrdinalIgnoreCase));
        if (f == null) { Console.WriteLine("missing " + wanted[k]); k++; return; }
        host.LoadPreset(f);
      }
      if (phase == 8)
      {
        using (var bmp = new System.Drawing.Bitmap(form.Width, form.Height))
        {
          using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(form.Location, System.Drawing.Point.Empty, form.Size);
          string path = System.IO.Path.Combine(outDir, $"milk{k}.png");
          bmp.Save(path);
          var c = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2); var c2 = bmp.GetPixel(bmp.Width / 3, bmp.Height / 3);
          Console.WriteLine($"{path}  {wanted[k]}  sample {c} {c2}  current={System.IO.Path.GetFileNameWithoutExtension(RetroVis.MilkDropLink.CurrentPreset(installDir))}");
        }
        k++;
      }
    };
    form.Shown += (s, e) => t.Start();
    System.Windows.Forms.Application.Run(form);
    RetroVis.MilkDropHost.StopAll();
    return 0;
  }
}

// --carview GLB OUT.png: orthographic rear / side / top views of a car model, painter-sorted,
// coloured from its textures; marks tail-light (red) and exhaust guesses.
static class CarView
{
  public static int Run(string glb, string outPng)
  {
    var m = RetroVis.Model3D.LoadGlbBytes(File.ReadAllBytes(glb));
    m.Normalize(4.3f, false);
    Console.WriteLine($"tris {m.Tris.Count} mats {m.Materials.Count} bounds X {m.Min.X:F2}..{m.Max.X:F2} Y {m.Min.Y:F2}..{m.Max.Y:F2} Z {m.Min.Z:F2}..{m.Max.Z:F2}");
    for (int i = 0; i < m.Materials.Count; i++) { var mm = m.Materials[i]; Console.WriteLine($"mat {i}: tex {(mm.Tex == null ? "-" : mm.Tex.W + "x" + mm.Tex.H)} tris {m.Tris.FindAll(t => t.Mat == i).Count}"); }
    const int S = 420;
    using (var bmp = new System.Drawing.Bitmap(S * 3, S))
    using (var g = System.Drawing.Graphics.FromImage(bmp))
    {
      g.Clear(System.Drawing.Color.FromArgb(40, 40, 60));
      // view 0: from behind (looking +Z), 1: from the left side (looking +X), 2: from above
      for (int view = 0; view < 3; view++)
      {
        var list = new System.Collections.Generic.List<(float d, System.Drawing.PointF[] p, int c)>();
        foreach (var t in m.Tris)
        {
          var mat = m.Materials[t.Mat]; int col = mat.Color;
          if (mat.Tex != null)
          {
            float u = (t.Au + t.Bu + t.Cu) / 3, v = (t.Av + t.Bv + t.Cv) / 3;
            int x = (int)((u - Math.Floor(u)) * mat.Tex.W) % mat.Tex.W, y = (int)((v - Math.Floor(v)) * mat.Tex.H) % mat.Tex.H;
            col = mat.Tex.Px[y * mat.Tex.W + x];
          }
          System.Drawing.PointF P(RetroVis.V3 q)
          {
            float sc = S / 5.0f;
            float zm = float.Parse(Environment.GetEnvironmentVariable("CARVIEW_ZOOM") ?? "1.6", System.Globalization.CultureInfo.InvariantCulture);
            if (view == 0) return new System.Drawing.PointF(view * S + S / 2 + q.X * sc * zm, S - 10 - q.Y * sc * zm);
            if (view == 1) return new System.Drawing.PointF(view * S + S / 2 + q.Z * sc, S - 40 - q.Y * sc);
            return new System.Drawing.PointF(view * S + S / 2 + q.Z * sc, S / 2 + q.X * sc);
          }
          float D(RetroVis.V3 q) => view == 0 ? q.Z : view == 1 ? q.X : -q.Y;
          float d = (D(t.A) + D(t.B) + D(t.C)) / 3;
          list.Add((d, new[] { P(t.A), P(t.B), P(t.C) }, col));
        }
        list.Sort((a, b) => b.d.CompareTo(a.d));
        foreach (var it in list)
          using (var br = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb((it.c >> 16) & 255, (it.c >> 8) & 255, it.c & 255)))
            g.FillPolygon(br, it.p);
      }
      bmp.Save(outPng);
    }
    return 0;
  }
}
