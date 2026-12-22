using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace RetroVis
{
  // Owns one set of visualizers, the frame buffer, transitions, auto-cycling and text overlays.
  // Thread-safe: the UI thread calls the command methods while a render thread calls Render.
  public sealed class Engine : IDisposable
  {
    public readonly Vis[] All = VisCatalog.Create();
    public readonly Analyzer Analyzer = new Analyzer();
    public readonly AudioData Audio = new AudioData();
    readonly object gate = new object();
    readonly Random rng = new Random();

    Surface surf = new Surface(64, 64);
    int[] output = new int[1], fromFrame;
    int fromW, fromH; float fade = 1;
    int cur = -1;
    float sinceSwitch, pendingCycle;
    bool needStart = true;

    // Now-playing text shared by all engines.
    public static volatile string NowPlaying = "";
    public static int NowPlayingVersion;
    int seenTitle = -1;
    Sprite titleSprite, nameSprite; float titleAge = 99, nameAge = 99;
    string nameText;

    public Engine()
    {
      Analyzer.MusicBeeSpectrum = DefaultSpectrum;
      Analyzer.IsPlaying = DefaultIsPlaying;
      Select(Clamp(Settings.VisIndex, 0, All.Length - 1), -1, false);
    }

    public volatile bool SuppressTitle;   // the Now Playing card shows the title instead

    public static Func<float[], int> DefaultSpectrum;
    public static Func<bool> DefaultIsPlaying;

    public Vis Current => All[cur];
    public string Describe() { lock (gate) return All[cur].Name + ": " + All[cur].Presets[All[cur].Preset]; }

    // ---------- commands ----------
    public void Select(int vis, int preset, bool announce = true)
    {
      lock (gate)
      {
        var v = All[vis];
        if (preset < 0)
        {
          lock (Settings.PresetOf) preset = Settings.PresetOf.TryGetValue(v.Name, out int p) ? p : 0;
        }
        preset = Clamp(preset, 0, v.Presets.Length - 1);
        if (vis != cur) BeginFade();
        bool feedbackBlend = vis == cur && v is FeedbackVis; // feedback presets morph on their own
        if (vis == cur && !feedbackBlend) BeginFade();
        cur = vis; v.Preset = preset;
        needStart = true;
        sinceSwitch = 0; pendingCycle = 0;
        Settings.VisIndex = vis;
        lock (Settings.PresetOf) Settings.PresetOf[v.Name] = preset;
        if (announce) ShowName(v.Name + ": " + v.Presets[preset]);
      }
    }

    public void NextPreset(int dir)
    {
      lock (gate)
      {
        var v = All[cur]; int n = v.Presets.Length;
        Select(cur, ((v.Preset + dir) % n + n) % n);
      }
    }

    public void NextVis(int dir)
    {
      lock (gate) Select(((cur + dir) % All.Length + All.Length) % All.Length, -1);
    }

    public void Random()
    {
      lock (gate)
      {
        int total = 0; foreach (var v in All) total += v.Presets.Length;
        for (int tries = 0; tries < 10; tries++)
        {
          int k = rng.Next(total), vi = 0;
          while (k >= All[vi].Presets.Length) { k -= All[vi].Presets.Length; vi++; }
          if (vi == cur && k == All[cur].Preset) continue;
          Select(vi, k); return;
        }
      }
    }

    public void ShowTitleNow() { lock (gate) { seenTitle = -1; } }

    void ShowName(string s) { if (!Settings.ShowTitles) return; nameText = s; nameAge = 0; nameSprite = null; }

    void BeginFade()
    {
      if (cur < 0) return;
      fromFrame = (int[])output.Clone(); fromW = surf.W; fromH = surf.H; fade = 0;
    }

    // ---------- rendering ----------
    // Sharp visualizers start at full window resolution and step down only when they can't hold
    // about 60 frames a second (a sharp picture matters more than 144 of them). Called with the time each frame took to draw and show.
    float sharpness = 1f, frameMs; int settle;
    public void ReportFrame(double ms, int fps)
    {
      if (settle < 20) { settle++; frameMs = (float)ms; return; }              // let a new size warm up first
      frameMs += ((float)ms - frameMs) * 0.05f;
      settle++;
      float budget = 1000f / Math.Max(20, Math.Min(60, fps)) * (Settings.Quality == 0 ? 0.75f : 0.95f);
      float want = sharpness;
      if (frameMs > budget && settle > 40) want = Math.Max(Settings.Quality == 0 ? 0.25f : 0.45f, Math.Min(sharpness - 0.1f, sharpness * (float)Math.Sqrt(0.85f * budget / frameMs)));
      else if (sharpness < 1 && settle > 600 && frameMs < budget * 0.55f) want = Math.Min(1f, sharpness + 0.1f);
      if (want != sharpness) { sharpness = want; settle = 0; }
    }

    public int[] Render(int clientW, int clientH, float dt, out int w, out int h, out bool pixelated)
    {
      lock (gate)
      {
        var v = All[cur];
        Analyzer.SourceMode = Settings.SourceMode;
        Analyzer.Update(Audio, dt);

        // Auto-cycle: once the time is up, switch on the next beat (or 4 s later regardless).
        sinceSwitch += dt;
        if (Settings.AutoCycle && sinceSwitch > Settings.CycleSeconds)
        {
          pendingCycle += dt;
          if (Audio.Beat || pendingCycle > 4) { Random(); v = All[cur]; }
        }

        int rw, rh;
        float aspect = Math.Max(0.2f, Math.Min(5f, clientH / (float)Math.Max(1, clientW)));
        if (v.Pixelated && v.FixedLines > 0) { double f = Math.Max(1, Math.Round(clientH * 2.0 / v.FixedLines) / 2); rw = Math.Max(8, (int)(clientW / f)); rh = Math.Max(8, (int)(clientH / f)); }
        else if (v.Pixelated) { rw = v.FixedWidth; rh = Clamp((int)(rw * aspect), 24, 200); }
        else
        {
          int maxW = Settings.Quality == 0 ? 320 : Settings.Quality == 1 ? 480 : 720;
          rw = Math.Min(clientW, maxW);
          if (v.Sharp) rw = Math.Max(rw, (int)(clientW * (Settings.Quality == 0 ? Math.Min(0.5f, sharpness) : sharpness)));
          rh = rw == clientW ? Math.Max(8, clientH) : Math.Max(8, (int)(rw * aspect));
        }
        if (surf.Resize(rw, rh)) { output = new int[rw * rh]; if (!needStart) v.Resized(surf); }
        if (needStart) { v.Start(surf); needStart = false; }
        v.Render(surf, Audio, Math.Min(dt, 0.1f));

        // Compose: crossfade from the previous visualizer, then overlays.
        if (output.Length != surf.Px.Length) output = new int[surf.Px.Length];
        int cw = surf.W * 4; Raster3D.Rows(0, surf.H, (a, b) => Buffer.BlockCopy(surf.Px, a * cw, output, a * cw, (b - a) * cw));
        if (fade < 1)
        {
          fade = Math.Min(1, fade + dt / 1.2f);
          if (fromFrame != null && fromW == surf.W && fromH == surf.H)
          {
            int k = (int)(fade * 256);
            for (int i = 0; i < output.Length; i++) output[i] = Surface.Lerp(fromFrame[i], output[i], k);
          }
          else fade = 1;
        }
        Overlays(dt, v.Pixelated);

        w = surf.W; h = surf.H; pixelated = v.Pixelated;
        return output;
      }
    }

    readonly Surface overlay = new Surface(8, 8);

    void Overlays(float dt, bool pixel)
    {
      int ver = NowPlayingVersion;
      if (ver != seenTitle)
      {
        seenTitle = ver;
        if (Settings.ShowTitles && !string.IsNullOrEmpty(NowPlaying)) { titleAge = 0; titleSprite = null; }
      }
      titleAge += dt; nameAge += dt;
      overlay.W = surf.W; overlay.H = surf.H; overlay.Px = output;

      if (titleAge < 6f && !SuppressTitle)
      {
        if (titleSprite == null) titleSprite = Sprite.Make(NowPlaying, surf.W, surf.H, pixel, true);
        float a = titleAge < 0.6f ? titleAge / 0.6f : titleAge > 4.8f ? (6f - titleAge) / 1.2f : 1f;
        int m = Math.Max(2, surf.H / 30);
        overlay.BlendOver(titleSprite.Px, titleSprite.W, titleSprite.H, m, surf.H - titleSprite.H - m, a);
      }
      if (nameAge < 2.5f && nameText != null)
      {
        if (nameSprite == null) nameSprite = Sprite.Make(nameText, surf.W, surf.H, pixel, false);
        float a = nameAge > 1.8f ? (2.5f - nameAge) / 0.7f : 1f;
        int m = Math.Max(2, surf.H / 40);
        overlay.BlendOver(nameSprite.Px, nameSprite.W, nameSprite.H, m, m, a);
      }
    }

    static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

    public void Dispose() { }
  }

  // Text rendered once with GDI+ into an ARGB pixel array.
  public sealed class Sprite
  {
    public int W, H; public int[] Px;

    public static Sprite Make(string text, int surfW, int surfH, bool pixel, bool big)
    {
      if (string.IsNullOrEmpty(text)) text = " ";
      if (pixel && PixelFont.CanRender(text)) return PixelFont.Render(text, surfW - 4);
      float px = pixel ? (big ? 8 : 7) : Math.Max(9, surfH / (big ? 16f : 24f));
      int maxW = surfW - 8;
      using (var probe = new Bitmap(1, 1))
      using (var g0 = Graphics.FromImage(probe))
      {
        Font font = null; SizeF sz = SizeF.Empty;
        for (int tries = 0; tries < 8; tries++)
        {
          font?.Dispose();
          font = new Font(pixel ? "Tahoma" : "Segoe UI", px, big && !pixel ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
          sz = g0.MeasureString(text, font);
          if (sz.Width <= maxW || px <= 7) break;
          px *= 0.85f;
        }
        int w = Math.Max(1, Math.Min(maxW, (int)Math.Ceiling(sz.Width) + 2)), h = Math.Max(1, (int)Math.Ceiling(sz.Height) + 2);
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
          using (var g = Graphics.FromImage(bmp))
          {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = pixel ? TextRenderingHint.SingleBitPerPixelGridFit : TextRenderingHint.AntiAliasGridFit;
            using (var shadow = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
              g.DrawString(text, font, shadow, 1, 1);
            g.DrawString(text, font, pixel ? Brushes.White : Brushes.WhiteSmoke, 0, 0);
          }
          font.Dispose();
          var s = new Sprite { W = w, H = h, Px = new int[w * h] };
          var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
          for (int y = 0; y < h; y++)
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, s.Px, y * w, w);
          bmp.UnlockBits(data);
          return s;
        }
      }
    }
  }
}
