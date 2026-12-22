using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RetroVis
{
  // A control that shows an Engine. Frames are rendered and blitted on a background thread so
  // the host's UI thread (MusicBee's) is never busy drawing.
  public sealed class Canvas : Control
  {
    public readonly Engine Engine = new Engine();
    public event EventHandler FullscreenToggle, PopOut;
    public event EventHandler MilkDropRequested;   // set when hosted in a tab that can switch to MilkDrop
    public bool IsFullscreenHost;          // this canvas lives in the fullscreen window
    public static int FullscreenCount;     // docked canvases idle while a fullscreen one runs

    Thread thread; volatile bool running;
    IntPtr hwnd;
    readonly object blitLock = new object();
    bool loopbackHeld;

    public Canvas()
    {
      SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.Selectable, true);
      BackColor = Color.Black;
      TabStop = true;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
      base.OnHandleCreated(e);
      hwnd = Handle;
      if (Engine.Analyzer.Feed == null) { Engine.Analyzer.Feed = Loopback.Acquire(); loopbackHeld = true; }
      running = true;
      thread = new Thread(Loop) { IsBackground = true, Name = "RetroVis render" };
      thread.Start();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
      running = false;
      thread?.Join(500);
      if (loopbackHeld) { Loopback.Release(); loopbackHeld = false; Engine.Analyzer.Feed = null; }
      base.OnHandleDestroyed(e);
    }

    // Lets the harness supply its own audio instead of system loopback.
    public void UseFeed(IAudioFeed feed) { Engine.Analyzer.Feed = feed; }

    void Loop()
    {
      timeBeginPeriod(1);
      try
      {
        var sw = Stopwatch.StartNew();
        double last = 0, next = 0, rateCheckedAt = -10; int fps = 60;
        while (running)
        {
          double now = sw.Elapsed.TotalSeconds;
          float dt = (float)Math.Min(0.1, now - last); last = now;
          bool idle = !IsWindowVisible(hwnd) || IsIconic(GetAncestor(hwnd, 2)) || (!IsFullscreenHost && FullscreenCount > 0);
          GetClientRect(hwnd, out RECT rc);
          int cw = rc.Right - rc.Left, ch = rc.Bottom - rc.Top;
          if (idle || cw < 4 || ch < 4) { Thread.Sleep(60); next = sw.Elapsed.TotalSeconds; continue; }
          try
          {
            double t0 = sw.Elapsed.TotalMilliseconds;
            var px = Engine.Render(cw, ch, dt, out int w, out int h, out bool pixel);
            Blit(px, w, h, pixel, cw, ch);
            Engine.ReportFrame(sw.Elapsed.TotalMilliseconds - t0, fps);
          }
          catch (Exception ex) { Debug.WriteLine(ex); Thread.Sleep(100); }

          if (Settings.Fps > 0) fps = Settings.Fps;
          else if (now - rateCheckedAt > 1.0) { rateCheckedAt = now; fps = Display.RefreshRate(hwnd); }   // follows the monitor live
          next += 1.0 / Math.Max(20, fps);
          double wait = next - sw.Elapsed.TotalSeconds;
          if (wait < -0.1) next = sw.Elapsed.TotalSeconds;
          while (running && next - sw.Elapsed.TotalSeconds > 0.0015) Thread.Sleep(1);
        }
      }
      finally
      {
        timeEndPeriod(1);
        lock (blitLock) { FreeMem(); FreeCard(); card.Dispose(); }
      }
    }

    int[] lastPx; int lastW, lastH; bool lastPixel;

    // Now Playing mode: album art + track text drawn over the visualizer at full window resolution.
    volatile bool nowPlaying;
    public bool NowPlayingMode
    {
      get => nowPlaying;
      set { nowPlaying = value; Engine.SuppressTitle = value; }
    }
    readonly NowPlayingCard card = new NowPlayingCard();
    IntPtr memDC, memBmp, memOld; int memW, memH;
    IntPtr cardDC, cardBmp, cardOld; int cardW, cardH;

    void Blit(int[] px, int w, int h, bool pixel, int cw, int ch)
    {
      lock (blitLock)
      {
        lastPx = px; lastW = w; lastH = h; lastPixel = pixel;
        IntPtr dc = GetDC(hwnd);
        if (dc == IntPtr.Zero) return;
        try
        {
          if (!nowPlaying) { Stretch(dc, px, w, h, pixel, cw, ch); return; }
          // Compose off-screen so the card never flickers.
          if (memDC == IntPtr.Zero || memW != cw || memH != ch)
          {
            FreeMem();
            memDC = CreateCompatibleDC(dc); memBmp = CreateCompatibleBitmap(dc, cw, ch); memOld = SelectObject(memDC, memBmp);
            memW = cw; memH = ch;
          }
          Stretch(memDC, px, w, h, pixel, cw, ch);
          if (card.Update(cw, ch)) UploadCard(dc);
          if (card.Image != null && cardDC != IntPtr.Zero)
            AlphaBlend(memDC, card.X, card.Y, cardW, cardH, cardDC, 0, 0, cardW, cardH, 0x01FF0000);
          BitBlt(dc, 0, 0, cw, ch, memDC, 0, 0, 0x00CC0020);
        }
        finally { ReleaseDC(hwnd, dc); }
      }
    }

    // Copy the card's premultiplied ARGB pixels into a GDI DIB section for AlphaBlend.
    void UploadCard(IntPtr dc)
    {
      FreeCard();
      var img = card.Image;
      if (img == null) return;
      cardW = img.Width; cardH = img.Height;
      var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = cardW, biHeight = -cardH, biPlanes = 1, biBitCount = 32 };
      cardBmp = CreateDIBSection(dc, ref bi, 0, out IntPtr bits, IntPtr.Zero, 0);
      if (cardBmp == IntPtr.Zero) return;
      var data = img.LockBits(new Rectangle(0, 0, cardW, cardH), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
      try
      {
        var row = new byte[cardW * 4];
        for (int y = 0; y < cardH; y++)
        {
          Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
          Marshal.Copy(row, 0, bits + y * cardW * 4, row.Length);
        }
      }
      finally { img.UnlockBits(data); }
      cardDC = CreateCompatibleDC(dc); cardOld = SelectObject(cardDC, cardBmp);
    }

    void FreeMem()
    {
      if (memDC != IntPtr.Zero) { SelectObject(memDC, memOld); DeleteDC(memDC); memDC = IntPtr.Zero; }
      if (memBmp != IntPtr.Zero) { DeleteObject(memBmp); memBmp = IntPtr.Zero; }
    }

    void FreeCard()
    {
      if (cardDC != IntPtr.Zero) { SelectObject(cardDC, cardOld); DeleteDC(cardDC); cardDC = IntPtr.Zero; }
      if (cardBmp != IntPtr.Zero) { DeleteObject(cardBmp); cardBmp = IntPtr.Zero; }
    }

    readonly Upscale upscale = new Upscale();
    void Stretch(IntPtr dc, int[] px, int w, int h, bool pixel, int cw, int ch)
    {
      if (!pixel && cw >= w && ch >= h && (cw > w || ch > h) && cw > 0 && ch > 0) { px = upscale.Run(px, w, h, cw, ch); w = cw; h = ch; }
      var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
      if (w == cw && h == ch) pixel = true;                              // same size: a plain copy
      SetStretchBltMode(dc, pixel ? 3 /*COLORONCOLOR*/ : 4 /*HALFTONE*/);
      if (!pixel) SetBrushOrgEx(dc, 0, 0, IntPtr.Zero);
      StretchDIBits(dc, 0, 0, cw, ch, 0, 0, w, h, px, ref bi, 0, 0x00CC0020);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
      lock (blitLock)
      {
        if (lastPx == null) { e.Graphics.Clear(Color.Black); return; }
        IntPtr dc = e.Graphics.GetHdc();
        try
        {
          if (nowPlaying && memDC != IntPtr.Zero) BitBlt(dc, 0, 0, memW, memH, memDC, 0, 0, 0x00CC0020);
          else Stretch(dc, lastPx, lastW, lastH, lastPixel, ClientSize.Width, ClientSize.Height);
        }
        finally { e.Graphics.ReleaseHdc(dc); }
      }
    }

    public bool RememberCard = true;   // false for the docked panel
    void ToggleCard()
    {
      NowPlayingMode = !NowPlayingMode;
      if (RememberCard) { Settings.ShowCard = NowPlayingMode; Settings.Save(); }
    }

    // ---------- input ----------
    protected override void OnMouseDown(MouseEventArgs e)
    {
      base.OnMouseDown(e);
      Focus();
      if (e.Button == MouseButtons.Right) BuildMenu().Show(this, e.Location);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
      base.OnMouseDoubleClick(e);
      if (e.Button == MouseButtons.Left) FullscreenToggle?.Invoke(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys k) =>
      k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);

    protected override void OnKeyDown(KeyEventArgs e)
    {
      base.OnKeyDown(e);
      switch (e.KeyCode)
      {
        case Keys.Right: Engine.NextPreset(1); break;
        case Keys.Left: Engine.NextPreset(-1); break;
        case Keys.Down: Engine.NextVis(1); break;
        case Keys.Up: Engine.NextVis(-1); break;
        case Keys.Space: case Keys.R: Engine.Random(); break;
        case Keys.T: Engine.ShowTitleNow(); break;
        case Keys.N: ToggleCard(); break;
        case Keys.F: case Keys.Enter: FullscreenToggle?.Invoke(this, EventArgs.Empty); break;
        case Keys.Escape: if (IsFullscreenHost) FullscreenToggle?.Invoke(this, EventArgs.Empty); break;
        case Keys.A: Settings.AutoCycle = !Settings.AutoCycle; Settings.Save(); break;
        default: return;
      }
      e.Handled = true;
    }

    public void ShowMenuAt(Point screen) => BuildMenu().Show(screen);

    ContextMenuStrip menu;
    public bool MenuOpen => menu != null && !menu.IsDisposed && menu.Visible;

    ContextMenuStrip BuildMenu()
    {
      var m = menu = new ContextMenuStrip();
      OverlayBar.KeepWhilePointing(m);
      m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
      var cur = Engine.Current;
      for (int vi = 0; vi < Engine.All.Length; vi++)
      {
        var v = Engine.All[vi];
        var item = new ToolStripMenuItem(v.Name) { Checked = v == cur };
        for (int pi = 0; pi < v.Presets.Length; pi++)
        {
          int a = vi, b = pi;
          item.DropDownItems.Add(new ToolStripMenuItem(v.Presets[pi], null, (s, e) => Engine.Select(a, b)) { Checked = v == cur && v.Preset == pi });
        }
        m.Items.Add(item);
      }
      if (MilkDropRequested != null)
        m.Items.Add(new ToolStripMenuItem("MilkDrop 3", null, (s, e) => MilkDropRequested(this, EventArgs.Empty)) { ToolTipText = "Switch this tab to MilkDrop 3" });
      m.Items.Add(new ToolStripSeparator());
      m.Items.Add("Next preset\t→", null, (s, e) => Engine.NextPreset(1));
      m.Items.Add("Random\tSpace", null, (s, e) => Engine.Random());
      m.Items.Add(new ToolStripSeparator());

      var auto = new ToolStripMenuItem("Auto-cycle\tA") { Checked = Settings.AutoCycle };
      auto.Click += (s, e) => { Settings.AutoCycle = !Settings.AutoCycle; Settings.Save(); };
      m.Items.Add(auto);
      var every = new ToolStripMenuItem("Cycle every");
      foreach (int sec in new[] { 15, 30, 60, 120, 300 })
      {
        int v = sec;
        every.DropDownItems.Add(new ToolStripMenuItem(sec < 60 ? sec + " seconds" : sec / 60 + " minute" + (sec > 60 ? "s" : ""), null,
          (s, e) => { Settings.CycleSeconds = v; Settings.AutoCycle = true; Settings.Save(); }) { Checked = Settings.CycleSeconds == sec });
      }
      m.Items.Add(every);
      var titles = new ToolStripMenuItem("Show song titles") { Checked = Settings.ShowTitles };
      titles.Click += (s, e) => { Settings.ShowTitles = !Settings.ShowTitles; Settings.Save(); };
      m.Items.Add(titles);

      var pix = new ToolStripMenuItem("Pixelated look (Night Drive)") { Checked = Settings.Pixels > 0 };
      foreach (var (name, lines) in new[] { ("Off", 0), ("Fine", 540), ("Medium", 360), ("Medium chunky (default)", 315), ("Chunky", 270) })
        pix.DropDownItems.Add(new ToolStripMenuItem(name, null, (s, e) => { Settings.Pixels = lines; Settings.Save(); }) { Checked = Settings.Pixels == lines });
      m.Items.Add(pix);

      var q = new ToolStripMenuItem("Quality");
      string[] qn = { "Low (fast)", "Medium", "High" };
      for (int i = 0; i < 3; i++) { int v = i; q.DropDownItems.Add(new ToolStripMenuItem(qn[i], null, (s, e) => { Settings.Quality = v; Settings.Save(); }) { Checked = Settings.Quality == i }); }
      m.Items.Add(q);
      var src = new ToolStripMenuItem("Audio source");
      string[] sn = { "Automatic", "System audio (loopback)", "MusicBee spectrum only" };
      for (int i = 0; i < 3; i++) { int v = i; src.DropDownItems.Add(new ToolStripMenuItem(sn[i], null, (s, e) => { Settings.SourceMode = v; Settings.Save(); }) { Checked = Settings.SourceMode == i }); }
      src.DropDownItems.Add(new ToolStripSeparator());
      src.DropDownItems.Add(new ToolStripMenuItem("Now using: " + Engine.Audio.Source) { Enabled = false });
      m.Items.Add(src);

      m.Items.Add(new ToolStripSeparator());
      var np = new ToolStripMenuItem("Show album art && track info\tN") { Checked = NowPlayingMode };
      np.Click += (s, e) => ToggleCard();
      m.Items.Add(np);
      if (PopOut != null) m.Items.Add("Open Now Playing window", null, (s, e) => PopOut(this, EventArgs.Empty));
      m.Items.Add(IsFullscreenHost ? "Exit full screen\tEsc" : "Full screen\tF", null, (s, e) => FullscreenToggle?.Invoke(this, EventArgs.Empty));
      return m;
    }

    // ---------- native ----------
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
      public int biSize, biWidth, biHeight; public short biPlanes, biBitCount;
      public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr old);
    [DllImport("gdi32.dll")]
    static extern int StretchDIBits(IntPtr dc, int xd, int yd, int wd, int hd, int xs, int ys, int ws, int hs, int[] bits, ref BITMAPINFOHEADER bi, uint usage, uint rop);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int xs, int ys, uint rop);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("msimg32.dll")] static extern bool AlphaBlend(IntPtr dst, int x, int y, int w, int h, IntPtr src, int xs, int ys, int ws, int hs, int blend);
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);
  }

  // Pop-out / full-screen window.
  public sealed class VisWindow : Form
  {
    public readonly VisTab Tab;
    Rectangle restoreBounds; FormBorderStyle restoreBorder; bool full;
    readonly System.Windows.Forms.Timer cursorTimer = new System.Windows.Forms.Timer { Interval = 500 };
    Point lastMouse; DateTime lastMove = DateTime.UtcNow; bool cursorHidden;

    public VisWindow(bool nowPlaying = true, bool milkDrop = false)
    {
      Text = milkDrop ? "MilkDrop 3" : nowPlaying ? "Now Playing" : "Retro Visualizer";
      BackColor = Color.Black;
      StartPosition = FormStartPosition.CenterScreen;
      ClientSize = new Size(960, 540);
      Tab = new VisTab(milkDrop: milkDrop, showCard: nowPlaying) { Dock = DockStyle.Fill };
      // Reopen where it was last time, if that spot is still on a screen.
      var b = Settings.WindowBounds;
      if (b.Width >= 200 && b.Height >= 120 && Screen.AllScreens is var screens && Array.Exists(screens, sc => sc.WorkingArea.IntersectsWith(b)))
      {
        StartPosition = FormStartPosition.Manual;
        Bounds = b;
      }
      KeyPreview = false;
      Display.FullScreensChanged += MonitorsChanged;
      Tab.FullscreenToggle += (s, e) => SetFullscreen(!full);
      Controls.Add(Tab);
      Tab.ContentMouseMove += (s, e) => { if (e.Location != lastMouse) { lastMouse = e.Location; lastMove = DateTime.UtcNow; ShowCursorNow(); } };
      cursorTimer.Tick += (s, e) => { if (full && cursorHidden && Tab.PointerOnBar) ShowCursorNow(); else if (full && !cursorHidden && !Tab.PointerOnBar && (DateTime.UtcNow - lastMove).TotalSeconds > 2) { Cursor.Hide(); cursorHidden = true; } };
      cursorTimer.Start();
    }

    void ShowCursorNow() { if (cursorHidden) { Cursor.Show(); cursorHidden = false; } }

    public bool CloseOnExitFullscreen;

    // One picture across the chosen monitors; a monitor in between that isn't chosen is left uncovered.
    void CoverMonitors()
    {
      var on = Display.FullScreens();
      var b = on[0].Bounds; foreach (var s in on) b = Rectangle.Union(b, s.Bounds);
      Bounds = b;
      var reg = new Region(Rectangle.Empty);
      foreach (var s in on) { var r = s.Bounds; r.Offset(-b.X, -b.Y); reg.Union(r); }
      var old = Region; Region = reg; old?.Dispose();
    }
    void MonitorsChanged() { if (full) CoverMonitors(); }

    public void SetFullscreen(bool on)
    {
      if (on == full) return;
      if (on)
      {
        restoreBounds = Bounds; restoreBorder = FormBorderStyle;
        FormBorderStyle = FormBorderStyle.None;
        CoverMonitors();
        TopMost = true;
        full = true; Tab.IsFullscreenHost = true;
        Interlocked.Increment(ref Canvas.FullscreenCount);
      }
      else
      {
        full = false; Tab.IsFullscreenHost = false;
        Interlocked.Decrement(ref Canvas.FullscreenCount);
        ShowCursorNow();
        if (CloseOnExitFullscreen) { Close(); return; }
        TopMost = false; Region = null;
        FormBorderStyle = restoreBorder;
        Bounds = restoreBounds;
      }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
      if (full) { full = false; Interlocked.Decrement(ref Canvas.FullscreenCount); Settings.WindowBounds = restoreBounds; }
      else if (WindowState == FormWindowState.Normal) Settings.WindowBounds = Bounds;
      else Settings.WindowBounds = RestoreBounds;
      Display.FullScreensChanged -= MonitorsChanged;
      ShowCursorNow();
      cursorTimer.Dispose();
      Settings.Save();
      base.OnFormClosed(e);
    }
  }
}
