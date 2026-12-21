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
    if (args.Length > 0 && args[0] == "--shots") return Shots(args);
    if (args.Length > 0 && args[0] == "--npshots") return NowPlayingShots(args);
    if (args.Length > 1 && args[0] == "--milkhost") return MilkHostTest(args[1], args.Length > 2 ? args[2] : null);
    if (args.Length > 1 && args[0] == "--milkprobe") return MilkProbe.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkpresets") return MilkPresetTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkpanel") return MilkPanelTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--barshot") return BarShot.Run(args[1]);
    if (args.Length > 1 && args[0] == "--listtest") return ListTest.Run(args[1]);
    if (args.Length > 1 && args[0] == "--milkauto") return MilkAutoTest.Run(args[1]);
    if (args.Length > 0 && args[0] == "--rates") { foreach (var sc in Screen.AllScreens) { var f = new Form { StartPosition = FormStartPosition.Manual, Location = sc.Bounds.Location, Size = new Size(1, 1) }; Console.WriteLine(sc.DeviceName + " " + Display.RefreshRate(f.Handle) + " Hz"); f.Dispose(); } Console.WriteLine("max " + Display.MaxRefreshRate() + " Hz"); return 0; }
    if (args.Length > 3 && args[0] == "--milkshots") return MilkShots.Run(args[1], args[2], args[3].Split('|'));
    if (args.Length > 2 && args[0] == "--milkidle") return MilkIdleTest.Run(args[1], int.Parse(args[2]), args.Length > 3 && args[3] == "lock");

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
      l[i] = (float)(s + hat * 0.8); r[i] = (float)(s * 0.9 + hat + pad * 0.3);
    }
    return true;
  }
}
