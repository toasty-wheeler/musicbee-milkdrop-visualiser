// RetroVisPreview: runs the visualizers outside MusicBee.
//   RetroVisPreview.exe                 Now Playing window (fake track), visualizing the PC's audio  (--plain: no card)
//   RetroVisPreview.exe --npshots DIR   render the Now Playing card over visualizers at several sizes
//   RetroVisPreview.exe --synth         window, built-in test beat
//   RetroVisPreview.exe --shots DIR [W H]  render every preset off-screen to PNGs + timing
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using RetroVis;

static class Program
{
  [STAThread]
  static int Main(string[] args)
  {
    Settings.IniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RetroVisualizer.ini");
    FakeTrack();
    if (args.Length > 2 && args[0] == "--carview") return CarView.Run(args[1], args[2]);
    if (args.Length > 0 && args[0] == "--shots") return Shots(args);
    if (args.Length > 0 && args[0] == "--npshots") return NowPlayingShots(args);
    if (args.Length > 1 && args[0] == "--milkhost") return MilkHostTest(args[1], args.Length > 2 ? args[2] : null);
    if (args.Length > 1 && args[0] == "--milkprobe") return MilkProbe.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkpresets") return MilkPresetTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkpanel") return MilkPanelTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--barshot") return BarShot.Run(args[1]);
    if (args.Length > 1 && args[0] == "--listtest") return ListTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkauto") return MilkAutoTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--titleshot") { var p = new Panel { Size = new Size(960, 540) }; Engine.NowPlaying = "The Placeholder Band \u2013 Neon Skyline (Extended Night Drive Mix)"; var o = new TitleOverlay(p); typeof(TitleOverlay).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(o, null); var img = (Bitmap)typeof(TitleOverlay).GetField("image", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(o); using (var bg = new Bitmap(960, 200)) { using (var g = Graphics.FromImage(bg)) { using (var lg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 960, 200), Color.FromArgb(30, 60, 140), Color.FromArgb(200, 120, 220), 0f)) g.FillRectangle(lg, 0, 0, 960, 200); g.DrawImage(img, 18, 200 - img.Height - 18); } bg.Save(args[1]); } Console.WriteLine("title " + img.Size); return 0; }

    if (args.Length > 3 && args[0] == "--strip")
    {
      // --strip OUT.png VIS PRESET: 8 frames, one every 0.75 s, after a 3 s warm-up
      if (Environment.GetEnvironmentVariable("STRIP_HQ") == "1") Settings.Quality = 2;
      var e = new Engine(); var feed = new SynthFeed(); e.Analyzer.Feed = feed; e.Select(int.Parse(args[2]), int.Parse(args[3]), false);
      using (var sheet = new Bitmap(4 * 480, 2 * 270))
      using (var g = Graphics.FromImage(sheet))
      {
        int shot = 0;
        int warm = args.Length > 4 ? (int)(float.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) * 60) : 180;
        int every = args.Length > 5 ? (int)(float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture) * 60) : 45;
        for (int f = 0; f < warm + 8 * every && shot < 8; f++)
        {
          feed.T += 1 / 60.0;
          var px = e.Render(960, 540, 1 / 60f, out int sw, out int sh, out bool pix);
          if (f >= warm && (f - warm) % every == 0)
          {
            using (var bmp = new Bitmap(sw, sh, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
              var d = bmp.LockBits(new Rectangle(0, 0, sw, sh), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
              for (int y = 0; y < sh; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * sw, d.Scan0 + y * d.Stride, sw);
              bmp.UnlockBits(d);
              g.DrawImage(bmp, (shot % 4) * 480, (shot / 4) * 270, 480, 270);
              string fd = Environment.GetEnvironmentVariable("STRIP_DIR");
              if (!string.IsNullOrEmpty(fd)) using (var big = new Bitmap(bmp, 960, 540)) big.Save(Path.Combine(fd, "frame" + shot + ".png"));
            }
            shot++;
          }
        }
        sheet.Save(args[1]);
      }
      return 0;
    }
    if (args.Length > 0 && args[0] == "--planes")
    {
      var e = new Engine(); e.Analyzer.Feed = new SynthFeed(); e.Select(7, 0, false);
      var nd = (NightDrive)e.All[7];
      var fl = typeof(NightDrive).GetField("planes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
      for (int f = 0; f < 600; f++)
      {
        e.Render(960, 540, 1 / 60f, out _, out _, out _);
        if (f % 60 == 0) { var list = (System.Collections.IList)fl.GetValue(nd); Console.WriteLine($"t={f / 60}s planes={list.Count}"); }
      }
      return 0;
    }
    if (args.Length > 1 && args[0] == "--model")
    {
      var m = Model3D.Load(args[1]);
      Console.WriteLine($"triangles {m.Tris.Count}, materials {m.Materials.Count}");
      for (int i = 0; i < m.Materials.Count; i++) Console.WriteLine($"  mat {i}: tex {(m.Materials[i].Tex == null ? "none" : m.Materials[i].Tex.W + "x" + m.Materials[i].Tex.H)} color {m.Materials[i].Color:X6} tris {m.Tris.FindAll(t => t.Mat == i).Count}");
      Console.WriteLine($"bounds X {m.Min.X:F2}..{m.Max.X:F2}  Y {m.Min.Y:F2}..{m.Max.Y:F2}  Z {m.Min.Z:F2}..{m.Max.Z:F2}");
      m.Normalize(4.3f, false);
      Console.WriteLine($"normalized: X {m.Min.X:F2}..{m.Max.X:F2}  Y {m.Min.Y:F2}..{m.Max.Y:F2}  Z {m.Min.Z:F2}..{m.Max.Z:F2}");
      for (int mi = 0; mi < m.Materials.Count; mi++)
        foreach (var qx in new[] { -1, 1 }) foreach (var qz in new[] { -1, 1 })
          {
            var ts = m.Tris.FindAll(t => t.Mat == mi && Math.Sign((t.A.X + t.B.X + t.C.X) / 3 + 1e-6f) == qx && Math.Sign((t.A.Z + t.B.Z + t.C.Z) / 3 + 1e-6f) == qz);
            if (ts.Count == 0) continue;
            float x0 = 99, x1 = -99, y0 = 99, y1 = -99, z0 = 99, z1 = -99;
            foreach (var t in ts) foreach (var p in new[] { t.A, t.B, t.C }) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
            Console.WriteLine($"  mat {mi} quadrant x{qx:+0;-0} z{qz:+0;-0}: {ts.Count} tris  X {x0:F2}..{x1:F2} Y {y0:F2}..{y1:F2} Z {z0:F2}..{z1:F2}");
          }
      { var e = new Engine(); e.Analyzer.Feed = new SynthFeed(); e.Select(7, 0, false); e.Render(480, 270, 1 / 60f, out _, out _, out _); Console.WriteLine("rim triangles attached to wheels: " + NightDrive.RimTris + ", wheels straightened: " + NightDrive.Straightened + ", made round: " + NightDrive.Rounded + ", sidewalls: " + NightDrive.Sidewalls); Console.Write(NightDrive.WheelInfo()); Console.WriteLine(NightDrive.LightInfo()); }
      // body (material 0) triangles that sit inside a wheel's box: rims/hubcaps on the body texture?
      var wl = new[] { (-0.76f, -0.53f, -1.37f, -0.80f), (0.51f, 0.74f, -1.37f, -0.80f), (-0.84f, -0.50f, 1.11f, 1.67f), (0.46f, 0.84f, 1.13f, 1.68f) };
      foreach (var b in wl)
      {
        int n = m.Tris.FindAll(t => { if (t.Mat != 0) return false; var c = (t.A + t.B + t.C) * (1f / 3); return c.X >= b.Item1 - 0.05f && c.X <= b.Item2 + 0.05f && c.Z >= b.Item3 - 0.05f && c.Z <= b.Item4 + 0.05f && c.Y < 0.62f; }).Count;
        Console.WriteLine($"  body tris inside wheel box {b}: {n}");
      }
      return 0;
    }
    if (args.Length > 0 && args[0] == "--rates") { foreach (var sc in Screen.AllScreens) { var f = new Form { StartPosition = FormStartPosition.Manual, Location = sc.Bounds.Location, Size = new Size(1, 1) }; Console.WriteLine(sc.DeviceName + " " + Display.RefreshRate(f.Handle) + " Hz"); f.Dispose(); } Console.WriteLine("max " + Display.MaxRefreshRate() + " Hz"); return 0; }
    if (args.Length > 3 && args[0] == "--milkshots") return MilkShots.Run(args[1], args[2], args[3].Split('|'));
    if (args.Length > 2 && args[0] == "--milkidle") return MilkIdleTest.Run(args[1], int.Parse(args[2]), args.Length > 3 && args[3] == "lock");

    // Never fall through to the on-screen window for an option this build doesn't know.
    if (args.Length > 0 && args[0].StartsWith("--") && args[0] != "--synth" && args[0] != "--plain") { Console.WriteLine("unknown option " + args[0]); return 2; }
    Settings.Load();
    Application.EnableVisualStyles();
    var w = new VisWindow(nowPlaying: Array.IndexOf(args, "--plain") < 0);
    if (Array.IndexOf(args, "--synth") >= 0) w.Tab.UseFeed(new SynthFeed { RealTime = true });
    Engine.NowPlaying = "Preview – Retro Visualizer"; Engine.NowPlayingVersion++;
    Application.Run(w);
    return 0;
  }

  static int Shots(string[] args)
  {
    string dir = args.Length > 1 ? args[1] : "shots";
    int W = args.Length > 3 ? int.Parse(args[2]) : 960, H = args.Length > 3 ? int.Parse(args[3]) : 540;
    Directory.CreateDirectory(dir);
    Settings.AutoCycle = false; Settings.Quality = 1;
    var feed = new SynthFeed();
    var log = new System.Text.StringBuilder();
    var probe = new Engine();
    for (int vi = 0; vi < probe.All.Length; vi++)
      for (int pi = 0; pi < probe.All[vi].Presets.Length; pi++)
      {
        var e = new Engine();
        e.Analyzer.Feed = feed;
        e.Select(vi, pi, false);
        feed.T = 0;
        if (vi == 0 && pi == 0) { Engine.NowPlaying = "Test Artist – Test Song"; Engine.NowPlayingVersion++; }
        int[] px = null; int w = 0, h = 0; bool pixel = false;
        var sw = new Stopwatch(); int frames = 300;
        for (int f = 0; f < frames; f++)
        {
          feed.T += 1 / 60.0;
          if (f == 60) sw.Start();
          px = e.Render(W, H, 1 / 60f, out w, out h, out pixel);
        }
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds / (frames - 60);
        string name = $"{vi}_{pi}_{Safe(e.All[vi].Name)}_{Safe(e.All[vi].Presets[pi])}";
        Save(Path.Combine(dir, name + ".png"), px, w, h, pixel, W, H);
        string line = $"{e.All[vi].Name,-18} {e.All[vi].Presets[pi],-20} {w}x{h} {ms,6:F2} ms/frame  src={e.Audio.Source} bass={e.Audio.BassAtt:F2}";
        Console.WriteLine(line); log.AppendLine(line);
      }
    File.WriteAllText(Path.Combine(dir, "timing.txt"), log.ToString());
    return 0;
  }

  static readonly Stopwatch fakeClock = Stopwatch.StartNew();

  static void FakeTrack()
  {
    TrackInfo.Set("Neon Skyline (Extended Night Drive Mix)", "The Placeholder Band", "Synthetic Signals");
    var art = new Bitmap(500, 500);
    using (var g = Graphics.FromImage(art))
    {
      g.SmoothingMode = SmoothingMode.AntiAlias;
      using (var lg = new LinearGradientBrush(new Rectangle(0, 0, 500, 500), Color.FromArgb(255, 255, 90, 120), Color.FromArgb(255, 40, 20, 110), 60f))
        g.FillRectangle(lg, 0, 0, 500, 500);
      using (var sun = new SolidBrush(Color.FromArgb(255, 255, 200, 80))) g.FillEllipse(sun, 150, 110, 200, 200);
      for (int i = 0; i < 8; i++) g.FillRectangle(new SolidBrush(Color.FromArgb(255, 40, 20, 110)), 140, 220 + i * 14, 220, 4 + i);
      using (var p = new Pen(Color.FromArgb(200, 0, 255, 230), 3))
        for (int i = 0; i < 10; i++) g.DrawLine(p, 250, 330, -400 + i * 130, 500);
    }
    TrackInfo.SetArt(art);
    TrackInfo.DurationMs = () => 263000;
    TrackInfo.PositionMs = () => (int)(fakeClock.ElapsedMilliseconds % 263000) + 71000;
  }

  // Composite the card over a few visualizers at several window sizes, like the real window does.
  static int NowPlayingShots(string[] args)
  {
    string dir = args.Length > 1 ? args[1] : "shots";
    Directory.CreateDirectory(dir);
    Settings.AutoCycle = false;
    var feed = new SynthFeed();
    var sizes = new[] { new Size(960, 540), new Size(1600, 900), new Size(640, 640), new Size(420, 240) };
    var picks = new[] { (2, 0), (3, 0), (0, 0), (6, 0) };
    for (int k = 0; k < sizes.Length; k++)
    {
      var e = new Engine { SuppressTitle = true };
      e.Analyzer.Feed = feed; e.Select(picks[k].Item1, picks[k].Item2, false);
      int[] px = null; int w = 0, h = 0; bool pixel = false;
      for (int f = 0; f < 200; f++) { feed.T += 1 / 60.0; px = e.Render(sizes[k].Width, sizes[k].Height, 1 / 60f, out w, out h, out pixel); }
      var card = new NowPlayingCard();
      var sw = Stopwatch.StartNew(); card.Update(sizes[k].Width, sizes[k].Height); sw.Stop();
      System.Threading.Thread.Sleep(1100); var sw2 = Stopwatch.StartNew(); card.Update(sizes[k].Width, sizes[k].Height); sw2.Stop();
      string path = Path.Combine(dir, $"np_{k}_{sizes[k].Width}x{sizes[k].Height}.png");
      Save(path, px, w, h, pixel, sizes[k].Width, sizes[k].Height, card);
      Console.WriteLine($"{path}  card build {sw.Elapsed.TotalMilliseconds:F1} ms, progress tick {sw2.Elapsed.TotalMilliseconds:F1} ms");
    }
    return 0;
  }

  // Embeds MilkDrop 3 in an off-screen window (so nothing appears on the user's screen),
  // reports what happened, saves a PrintWindow capture, then closes it.
  static int MilkHostTest(string installDir, string shot)
  {
    Settings.MilkDropExe = Path.Combine(installDir, MilkDropHost.ExeName);
    var form = new OffscreenForm { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ClientSize = new Size(800, 450), ShowInTaskbar = false, Text = "milkhost test" };
    var host = new MilkDropHost { Dock = DockStyle.Fill };
    form.Controls.Add(host);
    int exit = 1;
    var t = new System.Windows.Forms.Timer { Interval = 1000 }; int ticks = 0; bool done = false;
    t.Tick += (s, e) =>
    {
      if (done) return;
      ticks++;
      IntPtr child = Native.FindWindowEx(host.Handle, IntPtr.Zero, "Direct3DWindowClass", null);
      if (child != IntPtr.Zero && ticks >= 8)
      {
        done = true; t.Stop();
        Native.GetWindowRect(child, out var r);
        long style = Native.GetWindowLong(child, -16) & 0xFFFFFFFFL;
        Native.GetWindowThreadProcessId(child, out uint pid);
        Console.WriteLine($"embedded: child={child} pid={pid} child-style={(style & 0x40000000) != 0} size={r.Right - r.Left}x{r.Bottom - r.Top} parent-ok={Native.GetParent(child) == host.Handle}");
        bool alive = Native.SendMessageTimeout(child, 0, IntPtr.Zero, IntPtr.Zero, 2, 3000, out IntPtr _) != IntPtr.Zero;
        Console.WriteLine("responding: " + alive + ", right-click hook active: " + MilkDropHost.HookActive);
        // resize test
        form.ClientSize = new Size(640, 360);
        Application.DoEvents(); System.Threading.Thread.Sleep(1500); Application.DoEvents();
        Native.GetWindowRect(child, out r);
        Console.WriteLine($"after resize: {r.Right - r.Left}x{r.Bottom - r.Top}");
        // Knock MilkDrop's window out the way its borderless/full-screen code does
        // (popup style, moved), still off-screen, and check the watchdog puts it back.
        Native.SetWindowLong(child, -16, unchecked((int)0x90000000) /*WS_POPUP|WS_VISIBLE*/);
        Native.SetWindowPos(child, IntPtr.Zero, -4500, -4500, 300, 200, 0x0020 | 0x0004 | 0x0010);
        for (int i = 0; i < 30; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
        Native.GetWindowRect(child, out r);
        long st2 = Native.GetWindowLong(child, -16) & 0xFFFFFFFFL;
        var want = host.RectangleToScreen(host.ClientRectangle);
        bool back = (st2 & 0x40000000) != 0 && (st2 & 0x80000000) == 0 && r.Left == want.Left && r.Top == want.Top && r.Right - r.Left == want.Width;
        Console.WriteLine($"after escape: re-embedded={back} child-style={(st2 & 0x40000000) != 0} rect={r.Left},{r.Top} {r.Right - r.Left}x{r.Bottom - r.Top} want={want}");
        if (!back) alive = false;
        if (shot != null)
        {
          using (var bmp = new Bitmap(r.Right - r.Left, r.Bottom - r.Top))
          {
            using (var g = Graphics.FromImage(bmp)) { IntPtr dc = g.GetHdc(); Native.PrintWindow(child, dc, 2); g.ReleaseHdc(dc); }
            bmp.Save(shot, ImageFormat.Png);
          }
        }
        exit = alive && Native.GetParent(child) == host.Handle ? 0 : 2;
        t.Stop(); form.Close();
      }
      else if (ticks > 40) { done = true; Console.WriteLine("timeout: no embedded MilkDrop window"); t.Stop(); form.Close(); }
    };
    form.Shown += (s, e) => t.Start();
    Application.Run(form);
    MilkDropHost.StopAll();
    Console.WriteLine("hook removed after stop: " + !MilkDropHost.HookActive);
    Console.WriteLine("settings.ini after stop:" + Environment.NewLine + File.ReadAllText(Path.Combine(installDir, "settings.ini")));
    var left = Array.FindAll(Process.GetProcessesByName("MilkDrop 3"), x => { try { return x.MainModule.FileName.StartsWith(installDir, StringComparison.OrdinalIgnoreCase); } catch { return false; } });
    Console.WriteLine("test MilkDrop processes left after close: " + left.Length);
    return exit;
  }

  sealed class OffscreenForm : Form { protected override bool ShowWithoutActivation => true; }

  static class Native
  {
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, int flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
  }

  static string Safe(string s) { foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s.Replace(' ', '-'); }

  static void Save(string path, int[] px, int w, int h, bool pixel, int W, int H, NowPlayingCard card = null)
  {
    using (var src = new Bitmap(w, h, PixelFormat.Format32bppRgb))
    {
      var d = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
      for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * w, d.Scan0 + y * d.Stride, w);
      src.UnlockBits(d);
      using (var dst = new Bitmap(W, H))
      using (var g = Graphics.FromImage(dst))
      {
        g.InterpolationMode = pixel ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(src, new Rectangle(0, 0, W, H));
        if (card?.Image != null) { g.CompositingMode = CompositingMode.SourceOver; g.DrawImage(card.Image, card.X, card.Y); }
        dst.Save(path, ImageFormat.Png);
      }
    }
  }
}

// A little synthetic track: kick drum, bassline, chord pad, hi-hats.
sealed class SynthFeed : IAudioFeed
{
  public double T; public bool RealTime;
  public double MuteAfter = double.TryParse(Environment.GetEnvironmentVariable("STRIP_MUTE_AT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mv) ? mv : 0;
  readonly Stopwatch clock = Stopwatch.StartNew();
  readonly Random rng = new Random(1);
  const float SR = 48000;

  public bool ReadWave(float[] l, float[] r, out float sr)
  {
    sr = SR;
    double end = RealTime ? clock.Elapsed.TotalSeconds : T;
    int n = l.Length;
    for (int i = 0; i < n; i++)
    {
      double t = end - (n - i) / SR;
      double beat = t * 2.0; // 120 bpm
      double kt = (beat - Math.Floor(beat)) / 2.0;
      double kick = Math.Sin(2 * Math.PI * (50 + 80 * Math.Exp(-kt * 40)) * kt) * Math.Exp(-kt * 9);
      double bar = Math.Floor(t / 2) % 4;
      double root = new[] { 55, 65.4, 49, 73.4 }[(int)bar];
      double bass = 0.35 * Math.Sin(2 * Math.PI * root * t) * (0.6 + 0.4 * Math.Exp(-((t * 4) % 1) * 3));
      double pad = 0.12 * (Math.Sin(2 * Math.PI * root * 4 * t) + Math.Sin(2 * Math.PI * root * 5 * t) + Math.Sin(2 * Math.PI * root * 6 * t + Math.Sin(t)));
      double ht = (t * 8) % 1;
      double hat = (rng.NextDouble() * 2 - 1) * 0.15 * Math.Exp(-ht * 30);
      double lead = 0.1 * Math.Sin(2 * Math.PI * root * 8 * t * (1 + 0.003 * Math.Sin(t * 30))) * (0.5 + 0.5 * Math.Sin(t * 0.7));
      double s = kick * 0.7 + bass + pad + lead;
      if (MuteAfter > 0 && t > MuteAfter) { s = 0; hat = 0; pad = 0; }   // simulate pressing pause
      l[i] = (float)(s + hat * 0.8); r[i] = (float)(s * 0.9 + hat + pad * 0.3);
    }
    return true;
  }
}
