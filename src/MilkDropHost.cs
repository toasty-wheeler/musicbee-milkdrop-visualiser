using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RetroVis
{
  // Runs MilkDrop 3 (github.com/milkdrop2077/MilkDrop3, BSD-3) as a separate process and
  // reparents its Direct3D window into this control. Being a separate process means a
  // crash or a stuck shader can't take MusicBee down; a watchdog kills it if it hangs.
  public sealed class MilkDropHost : Control
  {
    public const string ReleasesUrl = "https://github.com/milkdrop2077/MilkDrop3/releases";
    public const string ExeName = "MilkDrop 3.exe";

    // Path of an installed "MilkDrop 3.exe" (remembered in Settings, else auto-detected).
    public static string ExePath
    {
      get
      {
        if (!string.IsNullOrEmpty(Settings.MilkDropExe) && File.Exists(Settings.MilkDropExe)) return Settings.MilkDropExe;
        string found = Detect();
        if (found != null) { Settings.MilkDropExe = found; Settings.Save(); }
        return found;
      }
    }
    public static string InstallDir => Path.GetDirectoryName(ExePath ?? "");

    // The installer puts MilkDrop 3 in a "MilkDrop3" folder next to the plugin DLL.
    public static string BundledExe
    {
      get
      {
        try { return Path.Combine(Path.GetDirectoryName(typeof(MilkDropHost).Assembly.Location), "MilkDrop3", ExeName); }
        catch { return null; }
      }
    }

    static string Detect()
    {
      string bundled = BundledExe;
      if (bundled != null && File.Exists(bundled)) return bundled;
      string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
      var roots = new List<string>
      {
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Path.Combine(home, "Downloads"),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        home,
      };
      foreach (var root in roots)
      {
        try
        {
          if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
          string direct = Path.Combine(root, ExeName);
          if (File.Exists(direct)) return direct;
          foreach (var d in Directory.GetDirectories(root))
          {
            string c = Path.Combine(d, ExeName);
            if (File.Exists(c)) return c;
          }
        }
        catch { }
      }
      return null;
    }

    static readonly object procLock = new object();
    static MilkDropHost owner;            // only one host shows MilkDrop at a time
    static Process proc;
    static IntPtr mdWnd;

    readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 500 };
    string status = "";
    bool starting;
    Button action;
    volatile bool hungCheckBusy;
    int hungStrikes;

    public MilkDropHost()
    {
      SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
      BackColor = Color.Black; ForeColor = Color.Gainsboro;
      watch.Tick += (s, e) => Watch();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
      base.OnHandleCreated(e);
      watch.Start();
      BeginInvoke((Action)Begin);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
      watch.Stop();
      WatchForm(null);
      ReleaseOrStop();
      base.OnHandleDestroyed(e);
    }

    // The host MilkDrop was taken from (e.g. the tab, when a full-screen window took it).
    static MilkDropHost lender;

    // Going away: give MilkDrop back to the host it came from if that one is still around,
    // otherwise close it.
    void ReleaseOrStop()
    {
      var back = lender;
      if (owner == this && back != null && back != this && !back.IsDisposed && back.IsHandleCreated)
      {
        lender = null;
        Detach(stop: false);
        try { back.BeginInvoke((Action)back.Start); } catch { }
        return;
      }
      if (lender == this) lender = null;
      Detach(stop: true);
    }

    // When the window we sit in closes, Windows destroys MilkDrop's window along with ours while
    // MilkDrop is still rendering into it, and MilkDrop crashes. FormClosed comes before any
    // window is destroyed, so hand MilkDrop back and close it cleanly there.
    Form watchedForm;
    void WatchForm(Form f)
    {
      if (f == watchedForm) return;
      if (watchedForm != null) watchedForm.FormClosed -= OnFormClosed;
      watchedForm = f;
      if (f != null) f.FormClosed += OnFormClosed;
    }

    void OnFormClosed(object sender, FormClosedEventArgs e)
    {
      WatchForm(null);
      watch.Stop();
      ReleaseOrStop();
    }

    protected override void Dispose(bool disposing)
    {
      if (disposing) watch.Dispose();
      base.Dispose(disposing);
    }

    void Begin()
    {
      if (IsDisposed) return;
      if (ExePath == null) { AskForExe(); return; }
      Start();
    }

    void AskForExe()
    {
      ShowAction("MilkDrop 3 wasn't found.\nInstall it from the MilkDrop3 releases page (free, open source),\nthen point this tab at \"MilkDrop 3.exe\".",
        "Locate MilkDrop 3.exe…", Locate, "Open the download page", () => { try { Process.Start(ReleasesUrl); } catch { } });
    }

    void Locate()
    {
      using (var dlg = new OpenFileDialog { Title = "Locate MilkDrop 3.exe", Filter = "MilkDrop 3|MilkDrop 3.exe;MilkDrop3.exe|Programs (*.exe)|*.exe", CheckFileExists = true })
      {
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        Settings.MilkDropExe = dlg.FileName; Settings.Save();
      }
      Start();
    }

    // ---------- run & embed ----------
    void Start()
    {
      HideAction();
      lostToOther = false;
      if (starting) return;
      lock (procLock)
      {
        // Steal the running instance from another host (e.g. another tab) if there is one.
        if (owner != null && owner != this) { lender = owner; owner.Detach(stop: false); }
        owner = this;
        if (proc != null && !proc.HasExited && mdWnd != IntPtr.Zero) { Embed(); return; }
      }
      try
      {
        var r = RectangleToScreen(ClientRectangle);
        PrepareSettings(r);   // restored once the window is embedded (MilkDrop reads it at startup)
        SetStatus("Starting MilkDrop 3…");
        starting = true;
        string exe = ExePath;
        if (exe == null) { starting = false; AskForExe(); return; }
        var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false };
        var started = Process.Start(psi);
        lock (procLock) { proc = started; mdWnd = IntPtr.Zero; }
        var t = new Thread(() => FindWindowLoop(started)) { IsBackground = true, Name = "MilkDrop finder" };
        t.Start();
      }
      catch (Exception ex)
      {
        starting = false;
        ShowAction("Couldn't start MilkDrop 3:\n" + ex.Message, "Try again", Start);
      }
    }

    void FindWindowLoop(Process p)
    {
      var sw = Stopwatch.StartNew();
      while (sw.Elapsed.TotalSeconds < 30)
      {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
          var cls = new StringBuilder(64); GetClassName(h, cls, cls.Capacity);
          if (cls.ToString() != "Direct3DWindowClass") return true;
          GetWindowThreadProcessId(h, out uint pid);
          if (!SameTree(pid, p)) return true;
          found = h; return false;
        }, IntPtr.Zero);
        if (found != IntPtr.Zero)
        {
          lock (procLock)
          {
            if (proc != p) return;
            mdWnd = found;
            GetWindowThreadProcessId(found, out uint pid);
            if (pid != (uint)p.Id) try { proc = Process.GetProcessById((int)pid); } catch { }
          }
          try { BeginInvoke((Action)(() => { starting = false; if (owner == this) Embed(); })); } catch { }
          Thread.Sleep(3000);          // MilkDrop saves its settings shortly after starting
          RestoreSettings(keep: true);
          return;
        }
        Thread.Sleep(100);
      }
      RestoreSettings();
      try { BeginInvoke((Action)(() => { starting = false; ShowAction("MilkDrop 3 didn't open a window.", "Try again", Start); })); } catch { }
    }

    // The release exe may relaunch itself; accept a window from it or a child it started.
    static bool SameTree(uint pid, Process p)
    {
      if (pid == (uint)p.Id) return true;
      try { return Process.GetProcessById((int)pid).ProcessName.StartsWith("MilkDrop", StringComparison.OrdinalIgnoreCase); } catch { return false; }
    }

    void Embed()
    {
      IntPtr h; lock (procLock) h = mdWnd;
      if (h == IntPtr.Zero || !IsWindow(h)) return;
      WatchForm(FindForm());
      long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64() & 0xFFFFFFFFL;
      style &= ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
      style |= WS_CHILD | WS_VISIBLE;
      long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64() & 0xFFFFFFFFL;
      ex &= ~(WS_EX_TOPMOST | WS_EX_APPWINDOW);
      SetParent(h, Handle);
      SetWindowLongPtr(h, GWL_STYLE, new IntPtr(unchecked((int)(uint)style)));
      SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(unchecked((int)(uint)ex)));
      Fit();
      SetStatus("");
      InstallHook();
      MilkDropLink.Send("X1");   // ask MilkDrop to publish its current preset (MD3PANEL)
      // MilkDrop starts locked (PresetLockOnAtStartup, see PrepareSettings) so it never changes
      // presets by itself; only the plugin does. Song title: ours, from MusicBee.
      if (Settings.ShowTitles && (title == null || title.IsDisposed)) title = new TitleOverlay(this);
    }

    void Fit()
    {
      IntPtr h; lock (procLock) h = mdWnd;
      if (h == IntPtr.Zero) return;
      var area = VisArea;
      SetWindowPos(h, IntPtr.Zero, area.X, area.Y, Math.Max(1, area.Width), Math.Max(1, area.Height),
        SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); if (owner == this) Fit(); }

    // Part of this control MilkDrop draws into: everything left of the preset list, when it's open.
    Rectangle VisArea
    {
      get
      {
        var r = ClientRectangle;
        return r;
      }
    }

    // Click on the empty host while MilkDrop belongs to another tab: take it back.
    protected override void OnMouseDown(MouseEventArgs e)
    {
      base.OnMouseDown(e);
      if (action == null && !starting && owner != this && ExePath != null) Start();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
      base.OnVisibleChanged(e);
      // MusicBee hides inactive tabs; if another tab took MilkDrop meanwhile, take it back.
      if (Visible && IsHandleCreated && lostToOther && owner != this && !starting) BeginInvoke((Action)Start);
    }

    bool lostToOther;
    static readonly List<Thread> stopping = new List<Thread>();

    void Detach(bool stop)
    {
      IntPtr h; Process p;
      lock (procLock)
      {
        if (owner != this) return;
        RemoveHook();
        try { title?.Close(); title = null; } catch { }
        try { presetDrop?.Close(); } catch { }
        owner = null; h = mdWnd; p = proc;
        if (stop) { proc = null; mdWnd = IntPtr.Zero; }
      }
      if (h != IntPtr.Zero && IsWindow(h))
      {
        ShowWindow(h, 0);
        SetParent(h, IntPtr.Zero);
        if (stop) PostMessage(h, 0x0010 /*WM_CLOSE*/, IntPtr.Zero, IntPtr.Zero);
      }
      if (stop)
      {
        MilkDropLink.Send("X0");
        RestoreSettings(keep: true);   // now, and again once the process has exited
        if (p != null) StopLater(p);
      }
      else { lostToOther = true; SetStatus("MilkDrop 3 is showing in another tab.\nClick here to bring it to this one."); }
    }

    static void StopLater(Process p)
    {
      var t = new Thread(() => StopNow(p, 2500)) { IsBackground = true, Name = "MilkDrop stop" };
      lock (stopping) stopping.Add(t);
      t.Start();
    }

    // Stop only the MilkDrop we started (and any MilkPanel it opened), then put back the
    // user's settings.ini in case MilkDrop rewrote it on exit.
    static void StopNow(Process p, int graceMs)
    {
      var kids = ChildProcesses(p.Id);
      try { if (!p.WaitForExit(graceMs)) p.Kill(); p.WaitForExit(2000); } catch { }
      foreach (var k in kids) try { if (!k.HasExited) k.Kill(); } catch { }
      RestoreSettings();
    }

    static List<Process> ChildProcesses(int parent)
    {
      var list = new List<Process>();
      IntPtr snap = CreateToolhelp32Snapshot(2 /*PROCESS*/, 0);
      if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return list;
      try
      {
        var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
        for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e))
          if (e.th32ParentProcessID == (uint)parent) try { list.Add(Process.GetProcessById((int)e.th32ProcessID)); } catch { }
      }
      finally { CloseHandle(snap); }
      return list;
    }

    public static void StopAll()
    {
      Process p; IntPtr h;
      RemoveHook();
      lender = null;
      lock (procLock) { p = proc; h = mdWnd; proc = null; mdWnd = IntPtr.Zero; owner = null; }
      if (h != IntPtr.Zero && IsWindow(h)) { SetParent(h, IntPtr.Zero); PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }
      if (p != null) StopNow(p, 2000);
      Thread[] pending; lock (stopping) { pending = stopping.ToArray(); stopping.Clear(); }
      foreach (var t in pending) t.Join(6000);
    }

    int lastChange = Environment.TickCount;

    void Watch()
    {
      if (owner == this && Settings.MilkRandomise && !starting && mdWnd != IntPtr.Zero &&
          unchecked(Environment.TickCount - lastChange) >= Settings.MilkSeconds * 1000)
      {
        lastChange = Environment.TickCount;
        RandomPreset();
      }
      if (owner != this) return;
      Process p; IntPtr h;
      lock (procLock) { p = proc; h = mdWnd; }
      if (p == null || starting) return;
      bool dead; try { dead = p.HasExited; } catch { dead = true; }
      if (dead || (h != IntPtr.Zero && !IsWindow(h)))
      {
        RemoveHook();
        lock (procLock) { proc = null; mdWnd = IntPtr.Zero; owner = null; }
        RestoreSettings();
        ShowAction("MilkDrop 3 closed.", "Start it again", Start);
        return;
      }
      if (h == IntPtr.Zero) return;
      // Double-click/Alt+Enter make MilkDrop go full screen as a top-level window; let it,
      // and re-embed once it comes back to windowed size.
      if (!CoversMonitor(h) && Escaped(h)) Embed();

      if (!hungCheckBusy)
      {
        hungCheckBusy = true;
        ThreadPool.QueueUserWorkItem(_ =>
        {
          try
          {
            bool ok = SendMessageTimeout(h, 0 /*WM_NULL*/, IntPtr.Zero, IntPtr.Zero, 0x0002 /*ABORTIFHUNG*/, 3000, out IntPtr _) != IntPtr.Zero;
            hungStrikes = ok ? 0 : hungStrikes + 1;
            if (hungStrikes >= 2)
            {
              hungStrikes = 0;
              try { BeginInvoke((Action)(() => { Detach(stop: true); try { p.Kill(); } catch { } ShowAction("MilkDrop 3 stopped responding and was closed.", "Start it again", Start); })); } catch { }
            }
          }
          finally { hungCheckBusy = false; }
        });
      }
    }

    // MilkDrop changes its own window style/position (full screen, borderless, stretch); put it
    // back if it is no longer a correctly placed child of this control.
    bool Escaped(IntPtr h)
    {
      if (GetParent(h) != Handle) return true;
      long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64() & 0xFFFFFFFFL;
      if ((style & WS_CHILD) == 0 || (style & (WS_POPUP | WS_CAPTION | WS_THICKFRAME)) != 0) return true;
      GetWindowRect(h, out RECT r);
      var want = RectangleToScreen(VisArea);
      return Math.Abs(r.Left - want.Left) > 1 || Math.Abs(r.Top - want.Top) > 1 || Math.Abs((r.Right - r.Left) - want.Width) > 1 || Math.Abs((r.Bottom - r.Top) - want.Height) > 1;
    }

    static bool CoversMonitor(IntPtr h)
    {
      GetWindowRect(h, out RECT r);
      var scr = Screen.FromRectangle(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom)).Bounds;
      return r.Left <= scr.Left && r.Top <= scr.Top && r.Right >= scr.Right && r.Bottom >= scr.Bottom;
    }

    // Write the window/start options MilkDrop reads at startup, keeping everything else.
    static string savedIniPath, savedIniText;   // the user's settings.ini before we touched it

    // keep=true: put the user's file back now but keep the backup, because MilkDrop may
    // rewrite settings.ini while running or on exit; the final restore happens then.
    static void RestoreSettings(bool keep = false)
    {
      string path, text;
      lock (procLock) { path = savedIniPath; text = savedIniText; if (!keep) { savedIniPath = null; savedIniText = null; } }
      if (path == null) return;
      try { if (text == null) File.Delete(path); else File.WriteAllText(path, text); } catch { }
    }

    void PrepareSettings(Rectangle screenRect)
    {
      string ini = Path.Combine(InstallDir, "settings.ini");
      lock (procLock) { savedIniPath = ini; savedIniText = File.Exists(ini) ? File.ReadAllText(ini) : null; }
      var lines = File.Exists(ini) ? new List<string>(File.ReadAllLines(ini)) : new List<string> { "[settings]" };
      void Put(string key, string val)
      {
        int sec = lines.FindIndex(l => l.Trim().Equals("[settings]", StringComparison.OrdinalIgnoreCase));
        if (sec < 0) { lines.Insert(0, "[settings]"); sec = 0; }
        for (int i = sec + 1; i < lines.Count && !lines[i].TrimStart().StartsWith("["); i++)
          if (lines[i].StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) { lines[i] = key + "=" + val; return; }
        lines.Insert(sec + 1, key + "=" + val);
      }
      Put("WindowLeft", screenRect.Left.ToString()); Put("WindowTop", screenRect.Top.ToString());
      Put("WindowWidth", Math.Max(160, screenRect.Width).ToString()); Put("WindowHeight", Math.Max(120, screenRect.Height).ToString());
      Put("AlwaysOnTop", "0"); Put("start_fullscreen", "0"); Put("start_desktop", "0");
      // No preset changes by MilkDrop itself (timer, beat cuts); loads from the plugin still work.
      Put("PresetLockOnAtStartup", "1");
      // No text from MilkDrop over the picture: its song title comes from Windows' media controls
      // (often a browser), so the plugin shows MusicBee's song itself (TitleOverlay).
      Put("ShowSongTitle", "0"); Put("bSongTitleAnims", "0"); Put("ShowPresetName", "0"); Put("ShowPresetRating", "0");
      // Frame-rate cap = the fastest monitor; MilkDrop's vsync then runs it at the rate of
      // whichever monitor it's on, also after moving or going full screen.
      string cap = (Settings.Fps > 0 ? Settings.Fps : Display.MaxRefreshRate()).ToString();
      Put("MaxFPS", cap); Put("max_fps_w", cap); Put("max_fps_fs", cap); Put("max_fps_dm", cap);
      Put("startpanel", "0"); Put("demo", "0");
      File.WriteAllLines(ini, lines);
    }

    // ---------- right-click menu over MilkDrop ----------
    // MilkDrop's window belongs to another process, so its clicks never reach us. A low-level
    // mouse hook (installed only while MilkDrop is embedded) catches right-clicks on it and shows
    // our menu instead. Shift + right-click passes through to MilkDrop's own handling.
    public Action<int, int> RetroRequested;   // switch this tab to a Retro visualizer (vis, preset)

    static IntPtr mouseHook;
    public static bool HookActive => mouseHook != IntPtr.Zero;
    static LowLevelProc hookProc;            // kept alive while installed

    static void InstallHook()
    {
      if (mouseHook != IntPtr.Zero) return;
      hookProc = HookCallback;
      mouseHook = SetWindowsHookEx(14 /*WH_MOUSE_LL*/, hookProc, GetModuleHandle(null), 0);
      keyProc = KeyCallback;
      keyHook = SetWindowsHookEx(13 /*WH_KEYBOARD_LL*/, keyProc, GetModuleHandle(null), 0);
    }

    static void RemoveHook()
    {
      if (mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
      if (keyHook != IntPtr.Zero) { UnhookWindowsHookEx(keyHook); keyHook = IntPtr.Zero; }
    }

    static IntPtr keyHook;
    static LowLevelProc keyProc;

    // Arrow keys while MilkDrop has the keyboard: Right/Down = next preset, Left/Up = previous.
    // Swallowed so MilkDrop doesn't act on them too. Other keys go to MilkDrop as usual.
    static IntPtr KeyCallback(int code, IntPtr msg, IntPtr data)
    {
      if (code >= 0)
      {
        int m = msg.ToInt32();
        int vk = Marshal.ReadInt32(data);
        if ((vk == 0x25 || vk == 0x26 || vk == 0x27 || vk == 0x28) && (m == 0x0100 || m == 0x0101))
        {
          var host = owner; IntPtr h = mdWnd;
          bool mods = (GetKeyState(0x10) & 0x8000) != 0 || (GetKeyState(0x11) & 0x8000) != 0 || (GetKeyState(0x12) & 0x8000) != 0;
          if (host != null && h != IntPtr.Zero && !mods && MilkDropHasKeyboard(h))
          {
            if (m == 0x0100)
            {
              int dir = vk == 0x27 || vk == 0x28 ? 1 : -1;
              try { host.BeginInvoke((Action)(() => host.StepPreset(dir))); } catch { }
            }
            return new IntPtr(1);
          }
        }
      }
      return CallNextHookEx(IntPtr.Zero, code, msg, data);
    }

    static bool MilkDropHasKeyboard(IntPtr h)
    {
      var gi = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
      if (!GetGUIThreadInfo(0, ref gi)) return false;
      return gi.hwndFocus == h || (gi.hwndFocus != IntPtr.Zero && IsChild(h, gi.hwndFocus));
    }

    [StructLayout(LayoutKind.Sequential)]
    struct GUITHREADINFO { public int cbSize, flags; public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO gi);

    public Action FullscreenRequested;       // double-click on MilkDrop
    static uint lastLeftDown; static POINT lastLeftPt;

    // MilkDrop's window is a child of ours, so the two UI threads share input state and
    // SetFocus across the process boundary is allowed.
    void FocusMilkDrop()
    {
      IntPtr h; lock (procLock) h = mdWnd;
      if (h != IntPtr.Zero && IsWindow(h)) SetFocus(h);
    }

    static IntPtr HookCallback(int code, IntPtr msg, IntPtr data)
    {
      if (code >= 0)
      {
        int m = msg.ToInt32();
        if (m == 0x0201 || m == 0x0204 || m == 0x0207)   // any button down: close the presets popup if outside it
        {
          var hp = owner; var pop = hp?.presetDrop;
          if (pop != null && !pop.IsDisposed && pop.Visible)
          {
            var p0 = (POINT)Marshal.PtrToStructure(data, typeof(POINT));
            if (!pop.Bounds.Contains(p0.X, p0.Y))
            {
              popupClosedByClickAt = Environment.TickCount;
              try { hp.BeginInvoke((Action)(() => { if (!pop.IsDisposed) pop.Close(); })); } catch { }
            }
          }
        }
        bool right = m == 0x0204 /*WM_RBUTTONDOWN*/ || m == 0x0205 /*WM_RBUTTONUP*/;
        bool left = m == 0x0201 /*WM_LBUTTONDOWN*/ || m == 0x0202 /*WM_LBUTTONUP*/;
        if (right || left)
        {
          var host = owner; IntPtr h = mdWnd;
          if (host != null && h != IntPtr.Zero && (GetKeyState(0x10 /*VK_SHIFT*/) & 0x8000) == 0)
          {
            var pt = (POINT)Marshal.PtrToStructure(data, typeof(POINT));
            IntPtr under = WindowFromPoint(pt);
            if (under == h || IsChild(h, under))
            {
              try
              {
                if (m == 0x0204 || m == 0x0205) { /* right-click does nothing over MilkDrop */ }
                else if (m == 0x0201)
                {
                  // MilkDrop's own click handling (double-click = full screen, click-drag = move
                  // window) would pull its window out of MusicBee, so it never sees left clicks.
                  // A click focuses it for its keyboard shortcuts; a double-click goes full
                  // screen our way.
                  uint now = (uint)Environment.TickCount;
                  bool dbl = now - lastLeftDown <= GetDoubleClickTime() && Math.Abs(pt.X - lastLeftPt.X) < 6 && Math.Abs(pt.Y - lastLeftPt.Y) < 6;
                  lastLeftDown = dbl ? 0 : now; lastLeftPt = pt;
                  host.BeginInvoke((Action)(() => { if (dbl) host.FullscreenRequested?.Invoke(); else host.FocusMilkDrop(); }));
                }
              }
              catch { }
              return new IntPtr(1);   // swallow, so MilkDrop doesn't also react
            }
          }
        }
      }
      return CallNextHookEx(IntPtr.Zero, code, msg, data);
    }

    // MilkDrop keyboard shortcuts, posted to its window as real key presses (its message loop
    // turns them into WM_CHAR, same as typing).
    public void SendKey(int vk)
    {
      IntPtr h; lock (procLock) h = mdWnd;
      if (h == IntPtr.Zero) return;
      uint scan = MapVirtualKey((uint)vk, 0);
      PostMessage(h, 0x0100 /*WM_KEYDOWN*/, new IntPtr(vk), new IntPtr(1 | (int)(scan << 16)));
      PostMessage(h, 0x0101 /*WM_KEYUP*/, new IntPtr(vk), new IntPtr(unchecked((int)(1 | (scan << 16) | 0xC0000000))));
    }

    // ---------- presets, chosen in MusicBee ----------
    readonly List<string> history = new List<string>();   // presets we switched away from
    bool locked;
    PresetPicker picker;
    Form presetDrop;
    TitleOverlay title;
    static int popupClosedByClickAt = int.MinValue / 2;

    public static string PresetName(string path) => Path.GetFileNameWithoutExtension(path);

    string CurrentPresetFile() => ExePath == null ? null : MilkDropLink.CurrentPreset(InstallDir);

    string PresetDir()
    {
      string cur = CurrentPresetFile();
      string dir = cur != null ? Path.GetDirectoryName(cur) : Path.Combine(InstallDir, "Milkdrop3", "presets");
      return Directory.Exists(dir) ? dir : null;
    }

    public List<string> PresetFiles()
    {
      string dir = PresetDir();
      if (dir == null) return new List<string>();
      return MilkDropLink.ListEntries(dir).FindAll(e => !e.StartsWith("*")).ConvertAll(e => Path.Combine(dir, e));
    }

    public void StepPreset(int dir)
    {
      var files = PresetFiles(); if (files.Count == 0) return;
      string cur = CurrentPresetFile();
      int i = cur == null ? -1 : files.FindIndex(f => string.Equals(f, cur, StringComparison.OrdinalIgnoreCase));
      LoadPreset(files[((i < 0 ? (dir > 0 ? -1 : 0) : i) + dir + files.Count) % files.Count]);
    }

    static readonly Random rng = new Random();
    void RandomPreset()
    {
      var files = PresetFiles(); if (files.Count < 2) return;
      string cur = CurrentPresetFile(), pick;
      do pick = files[rng.Next(files.Count)]; while (string.Equals(pick, cur, StringComparison.OrdinalIgnoreCase));
      LoadPreset(pick);
    }

    void Back()
    {
      if (history.Count == 0) return;
      string p = history[history.Count - 1]; history.RemoveAt(history.Count - 1);
      LoadPreset(p, remember: false);
    }

    int loadSeq;

    // Load a specific preset through MilkDrop's own list (see MilkDropLink), then check what
    // MilkDrop reports and retry once if the list had changed under us.
    public void LoadPreset(string path, bool remember = true, int attempt = 0)
    {
      IntPtr h; lock (procLock) h = mdWnd;
      if (h == IntPtr.Zero || owner != this) return;
      string dir = Path.GetDirectoryName(path);
      var entries = MilkDropLink.ListEntries(dir);
      int idx = entries.FindIndex(e => string.Equals(e, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase));
      if (idx < 1) return;
      lastChange = Environment.TickCount;
      picker?.ShowCurrent(path);
      string before = CurrentPresetFile();
      if (remember && attempt == 0 && before != null && !string.Equals(before, path, StringComparison.OrdinalIgnoreCase))
      {
        history.Add(before); if (history.Count > 50) history.RemoveAt(0);
      }

      PostKey(h, 0x1B);                                                // Esc: close any MilkDrop menu
      PostMessage(h, 0x0102 /*WM_CHAR*/, new IntPtr('L'), new IntPtr(1)); // open the preset list
      PostKey(h, 0x24);                                                // Home
      for (int i = 0; i < idx; i++) PostKey(h, 0x28);                  // Down
      PostKey(h, 0x0D);                                                // Enter (loads; the list stays open)
      PostKey(h, 0x1B);                                                // Esc: close MilkDrop's list

      int seq = ++loadSeq;
      var check = new System.Windows.Forms.Timer { Interval = 1500 };
      check.Tick += (s, e) =>
      {
        check.Dispose();
        if (seq != loadSeq || IsDisposed) return;
        string now = CurrentPresetFile();
        if (now != null && !string.Equals(now, path, StringComparison.OrdinalIgnoreCase) && attempt == 0) LoadPreset(path, false, 1);
        else picker?.ShowCurrent(now);
      };
      check.Start();
    }

    static void PostKey(IntPtr h, int vk)
    {
      uint scan = MapVirtualKey((uint)vk, 0);
      PostMessage(h, 0x0100, new IntPtr(vk), new IntPtr(1 | (int)(scan << 16)));
      PostMessage(h, 0x0101, new IntPtr(vk), new IntPtr(unchecked((int)(1 | (scan << 16) | 0xC0000000))));
    }

    // Presets drop-down (from the hover bar): search box + list, plus next/random/back and a
    // switch to the Retro Visualizer. Closes when the user clicks elsewhere.
    public void ShowPresetPopup(Point screen)
    {
      if (presetDrop != null && presetDrop.Visible) { presetDrop.Close(); return; }
      // The click on the Presets button that just closed the popup shouldn't reopen it.
      if (unchecked(Environment.TickCount - popupClosedByClickAt) < 400) return;
      if (owner != this || ExePath == null) return;
      var waP = Screen.FromPoint(screen).WorkingArea;
      var panel = new Panel { Size = new Size(420, Math.Max(400, Math.Min(waP.Height - 40, (int)(waP.Height * 0.85)))), BackColor = Color.FromArgb(24, 24, 28) };
      picker = new PresetPicker(PresetFiles(), CurrentPresetFile(), p => LoadPreset(p)) { Dock = DockStyle.Fill, Font = Font };
      var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(4), BackColor = panel.BackColor };
      Button B(string text, Action a)
      {
        var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.Gainsboro, BackColor = Color.FromArgb(44, 44, 52) };
        b.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 80);
        b.Click += (s, e) => a();
        bar.Controls.Add(b);
        return b;
      }
      B("Previous", () => StepPreset(-1));
      B("Next", () => StepPreset(+1));
      B("Random", () => RandomPreset());
      if (history.Count > 0) B("Back", () => Back());
      if (RetroRequested != null) B("Retro Visualizer…", () => { presetDrop?.Close(); ShowRetroMenu(screen); });

      // Randomise every N seconds (keeps running when the popup is closed).
      var auto = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(6, 6, 4, 2), BackColor = panel.BackColor, WrapContents = false };
      var chk = new CheckBox { Text = "Randomise every", AutoSize = true, Checked = Settings.MilkRandomise, ForeColor = Color.Gainsboro, Margin = new Padding(0, 3, 4, 0) };
      var secs = new NumericUpDown { Minimum = 3, Maximum = 3600, Value = Settings.MilkSeconds, Width = 64, BackColor = Color.FromArgb(40, 40, 46), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 1, 4, 0) };
      var lbl = new Label { Text = "seconds", AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(0, 4, 0, 0) };
      chk.CheckedChanged += (s, e) => { Settings.MilkRandomise = chk.Checked; lastChange = Environment.TickCount; Settings.Save(); };
      secs.ValueChanged += (s, e) => { Settings.MilkSeconds = (int)secs.Value; Settings.Save(); };
      auto.Controls.Add(chk); auto.Controls.Add(secs); auto.Controls.Add(lbl);
      panel.Controls.Add(picker); panel.Controls.Add(bar); panel.Controls.Add(auto);
      // A real (borderless) window rather than a menu drop-down: it gets proper keyboard focus
      // and mouse-wheel scrolling, and closes as soon as the user clicks anywhere else.
      var host = FindForm();
      var drop = new PopupForm { ClientSize = panel.Size, TopMost = host != null && host.TopMost };
      panel.Dock = DockStyle.Fill;
      drop.Controls.Add(panel);
      var wa = Screen.FromPoint(screen).WorkingArea;
      drop.Location = new Point(Math.Max(wa.Left, Math.Min(screen.X - panel.Width, wa.Right - panel.Width)), Math.Max(wa.Top, Math.Min(screen.Y, wa.Bottom - panel.Height)));
      picker.CloseRequested += (s, e) => drop.Close();
      drop.FormClosed += (s, e) => { if (presetDrop == drop) { presetDrop = null; picker = null; } };
      presetDrop = drop;
      drop.Show(host);
      drop.Activate();
      picker.TakeFocus();
    }

    sealed class PopupForm : Form
    {
      public PopupForm()
      {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(70, 70, 80); Padding = new Padding(1); KeyPreview = true;
      }
      protected override void OnDeactivate(EventArgs e) 
      {
        base.OnDeactivate(e);
        // Loading a preset or the main window can take activation away while the user is still
        // pointing at the list; only close when the mouse is elsewhere (clicks outside close it too).
        if (!Rectangle.Inflate(Bounds, 20, 60).Contains(Cursor.Position)) BeginInvoke((Action)Close);
      }
      protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x00020000 /*CS_DROPSHADOW*/; return cp; } }
    }

    ContextMenuStrip retroMenu;
    public bool PopupOpen => presetDrop != null && !presetDrop.IsDisposed && presetDrop.Visible || retroMenu != null && !retroMenu.IsDisposed && retroMenu.Visible;

    void ShowRetroMenu(Point screen)
    {
      var m = retroMenu = new ContextMenuStrip();
      OverlayBar.KeepWhilePointing(m);
      m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
      var all = VisCatalog.Create();
      for (int vi = 0; vi < all.Length; vi++)
      {
        var item = new ToolStripMenuItem(all[vi].Name);
        int a = vi;
        for (int pi = 0; pi < all[vi].Presets.Length; pi++) { int b = pi; item.DropDownItems.Add(all[vi].Presets[pi], null, (s, e) => RetroRequested(a, b)); }
        m.Items.Add(item);
      }
      m.Show(new Point(screen.X - 200, screen.Y));
    }

    // ---------- status UI ----------
    void SetStatus(string s)
    {
      if (InvokeRequired) { try { BeginInvoke((Action)(() => SetStatus(s))); } catch { } return; }
      status = s; Invalidate();
    }

    Button action2;

    void ShowAction(string msg, string button, Action onClick, string button2 = null, Action onClick2 = null)
    {
      SetStatus(msg);
      HideAction();
      action = new Button { Text = button, AutoSize = true, FlatStyle = FlatStyle.System };
      action.Click += (s, e) => onClick();
      Controls.Add(action);
      if (button2 != null)
      {
        action2 = new Button { Text = button2, AutoSize = true, FlatStyle = FlatStyle.System };
        action2.Click += (s, e) => onClick2();
        Controls.Add(action2);
      }
      LayoutAction();
    }

    void HideAction()
    {
      if (action != null) { Controls.Remove(action); action.Dispose(); action = null; }
      if (action2 != null) { Controls.Remove(action2); action2.Dispose(); action2 = null; }
    }

    void LayoutAction()
    {
      if (action == null) return;
      int y = ClientSize.Height / 2 + Font.Height * 3, gap = Font.Height;
      int total = action.Width + (action2 != null ? gap + action2.Width : 0);
      int x = (ClientSize.Width - total) / 2;
      action.Location = new Point(x, y);
      if (action2 != null) action2.Location = new Point(x + action.Width + gap, y);
    }

    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); LayoutAction(); }

    protected override void OnPaint(PaintEventArgs e)
    {
      e.Graphics.Clear(Color.Black);
      if (string.IsNullOrEmpty(status)) return;
      var r = new Rectangle(0, ClientSize.Height / 2 - Font.Height * 3, ClientSize.Width, Font.Height * 5);
      TextRenderer.DrawText(e.Graphics, status, Font, r, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    // ---------- native ----------
    const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    const long WS_POPUP = 0x80000000L, WS_CHILD = 0x40000000L, WS_VISIBLE = 0x10000000L, WS_CAPTION = 0x00C00000L,
      WS_THICKFRAME = 0x00040000L, WS_SYSMENU = 0x00080000L, WS_MINIMIZEBOX = 0x00020000L, WS_MAXIMIZEBOX = 0x00010000L;
    const long WS_EX_TOPMOST = 0x8L, WS_EX_APPWINDOW = 0x40000L;
    const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20, SWP_SHOWWINDOW = 0x40, SWP_ASYNCWINDOWPOS = 0x4000;
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLong32(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] static extern IntPtr GetWindowLongPtr64(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetWindowLong32(IntPtr h, int i, int v);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetWindowLongPtr64(IntPtr h, int i, IntPtr v);
    static IntPtr GetWindowLongPtr(IntPtr h, int i) => IntPtr.Size == 8 ? GetWindowLongPtr64(h, i) : new IntPtr(GetWindowLong32(h, i));
    static void SetWindowLongPtr(IntPtr h, int i, IntPtr v) { if (IntPtr.Size == 8) SetWindowLongPtr64(h, i, v); else SetWindowLong32(h, i, unchecked((int)(uint)v.ToInt64())); }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PROCESSENTRY32
    {
      public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID; public int pcPriClassBase; public uint dwFlags;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    delegate IntPtr LowLevelProc(int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, LowLevelProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent, IntPtr child);
    [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  }
}
