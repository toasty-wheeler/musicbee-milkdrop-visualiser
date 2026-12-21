using System;

namespace RetroVis
{
  // Smooth full-resolution bars and scopes in the style of early-2000s desktop players.
  public sealed class BarsAndWaves : Vis
  {
    public override string Name => "Bars & Waves";
    public override string[] Presets => new[] { "Rainbow bars", "Ocean mist", "Fire storm", "Phosphor scope", "Circle wave" };

    readonly float[] bands = new float[40], level = new float[40], peak = new float[40], peakVel = new float[40];
    float[] heat = new float[1];
    static readonly int[] FirePal = BuildFire();

    static int[] BuildFire()
    {
      var p = new int[256];
      for (int i = 0; i < 256; i++)
      {
        float t = i / 255f;
        p[i] = Surface.Rgbf(Clamp(t * 3f, 0, 1), Clamp(t * 3f - 1f, 0, 1), Clamp(t * 3f - 2f, 0, 1));
      }
      return p;
    }

    public override void Start(Surface s)
    {
      s.Clear();
      if (heat.Length != s.W * s.H) heat = new float[s.W * s.H];
      else Array.Clear(heat, 0, heat.Length);
    }

    public override void Render(Surface s, AudioData a, float dt)
    {
      a.Bands(bands, 45, 15000);
      for (int i = 0; i < bands.Length; i++)
      {
        float v = bands[i]; v = v * v * 1.1f;
        if (v > level[i]) level[i] += (v - level[i]) * Math.Min(1, dt * 30); else level[i] = Math.Max(v, level[i] - dt * 1.3f);
        if (level[i] >= peak[i]) { peak[i] = level[i]; peakVel[i] = -0.3f; }
        else { peakVel[i] += dt * 1.8f; if (peakVel[i] > 0) peak[i] = Math.Max(level[i], peak[i] - peakVel[i] * dt); }
      }
      switch (Preset)
      {
        case 0: Rainbow(s, a); break;
        case 1: Ocean(s, a, dt); break;
        case 2: Fire(s, a); break;
        case 3: Phosphor(s, a); break;
        default: CircleWave(s, a); break;
      }
    }

    void Rainbow(Surface s, AudioData a)
    {
      int W = s.W, H = s.H;
      int baseY = (int)(H * 0.74f);
      for (int y = 0; y < H; y++)
      {
        int c = y < baseY ? Surface.Rgb(0, 0, 8 + 30 * y / baseY) : Surface.Rgb(0, 0, 20);
        for (int x = 0; x < W; x++) s.Px[y * W + x] = c;
      }
      int n = bands.Length;
      float slot = W / (float)n; int bw = Math.Max(1, (int)(slot * 0.72f));
      for (int i = 0; i < n; i++)
      {
        int x0 = (int)(i * slot + (slot - bw) / 2);
        int h = (int)(Clamp(level[i], 0, 1) * baseY * 0.95f);
        float hue = i / (float)n * 0.83f + a.Time * 0.02f;
        for (int k = 0; k < h; k++)
        {
          float bright = 0.45f + 0.55f * k / Math.Max(1f, baseY * 0.95f);
          int c = Surface.Hsv(hue, 0.85f, bright);
          s.FillRect(x0, baseY - 1 - k, bw, 1, c);
          int ry = baseY + 1 + k;
          if (ry < H) s.AddRect(x0, ry, bw, 1, Surface.Scale(c, Math.Max(0, 90 - k * 200 / (H - baseY + 1))));
        }
        int py = baseY - 2 - (int)(Clamp(peak[i], 0, 1) * baseY * 0.95f);
        if (peak[i] > 0.02f) s.FillRect(x0, py - 1, bw, Math.Max(2, H / 120), 0xF0F0FF);
      }
    }

    void Ocean(Surface s, AudioData a, float dt)
    {
      s.Swap();
      float drift = 0.006f, t = a.Time;
      s.Warp((float x, float y, out float sx, out float sy) =>
      {
        sx = x + 0.003f * Sin(y * 9 + t * 1.3f);
        sy = y + drift;
      }, 0.93f, false);
      int W = s.W, H = s.H, n = bands.Length;
      float slot = W / (float)n;
      for (int i = 0; i < n; i++)
      {
        float v = Clamp(level[i], 0, 1);
        float cx = (i + 0.5f) * slot;
        int dots = (int)(v * 7);
        for (int d = 0; d < dots; d++)
        {
          float y = H - 4 - d * (H * 0.09f) - Sin(t * 2 + i) * 3;
          int c = Surface.Hsv(0.5f + 0.08f * Sin(i * 0.3f + t * 0.5f), 0.7f, 0.35f + 0.08f * d);
          s.Glow(cx, y, slot * 0.6f, c);
        }
      }
      // Gentle wave across the surface.
      float py = 0;
      for (int x = 0; x < W; x += 2)
      {
        float y = H * 0.55f + a.Wave[x * AudioData.WaveLen / W] * H * 0.22f;
        if (x > 0) s.Line(x - 2, py, x, y, 0x2050A0);
        py = y;
      }
    }

    void Fire(Surface s, AudioData a)
    {
      int W = s.W, H = s.H;
      if (heat.Length != W * H) heat = new float[W * H];
      int n = bands.Length;
      // Seed the bottom two rows from the spectrum (mirrored so bass sits in the middle).
      for (int x = 0; x < W; x++)
      {
        float fx = Math.Abs(x / (float)W * 2 - 1);
        float v = level[Math.Min(n - 1, (int)(fx * n))];
        float h = v * (0.7f + 0.6f * (float)Rng.NextDouble());
        if (a.Beat) h += 0.3f;
        heat[(H - 1) * W + x] = h * 1.6f;
        heat[(H - 2) * W + x] = h * 1.4f;
      }
      float cool = 1f - 2.6f / H;
      for (int y = 0; y < H - 2; y++)
      {
        int row = y * W;
        for (int x = 0; x < W; x++)
        {
          int xl = x > 0 ? x - 1 : x, xr = x < W - 1 ? x + 1 : x;
          float v = (heat[row + W + xl] + heat[row + W + x] + heat[row + W + xr] + heat[row + 2 * W + x]) * 0.25f;
          heat[row + x] = v * cool;
        }
      }
      for (int i = 0; i < W * H; i++)
      {
        int k = (int)(heat[i] * 255); if (k > 255) k = 255; if (k < 0) k = 0;
        s.Px[i] = FirePal[k];
      }
    }

    void Phosphor(Surface s, AudioData a)
    {
      int W = s.W, H = s.H;
      s.Fade(150);
      for (int i = 1; i < 10; i++)
      {
        int gx = i * W / 10; for (int y = 0; y < H; y += 2) s.Add(gx, y, 0x001800);
      }
      for (int i = 1; i < 8; i++)
      {
        int gy = i * H / 8; for (int x = 0; x < W; x += 2) s.Add(x, gy, 0x001800);
      }
      float px = 0, py = H / 2f;
      float th = Math.Max(1.5f, H / 160f);
      for (int i = 0; i < AudioData.WaveLen; i++)
      {
        float x = i * (W - 1f) / (AudioData.WaveLen - 1);
        float y = H / 2f - Clamp(a.Wave[i] * 1.5f, -1, 1) * H * 0.42f;
        if (i > 0) { s.ThickLine(px, py, x, y, 0x30FF60, th); s.ThickLine(px, py, x, y, 0x082810, th * 3); }
        px = x; py = y;
      }
    }

    void CircleWave(Surface s, AudioData a)
    {
      int W = s.W, H = s.H;
      s.Fade(200); s.Blur();
      float cx = W / 2f, cy = H / 2f, R = Math.Min(W, H) * 0.27f * (0.9f + 0.15f * a.BassAtt);
      float hue = a.Time * 0.05f;
      int n = AudioData.WaveLen;
      float pxx = 0, pyy = 0;
      for (int i = 0; i <= n; i++)
      {
        float ang = i / (float)n * 6.2832f;
        float r = R + a.Wave[i % n] * R * 0.7f;
        float x = cx + Cos(ang) * r, y = cy + Sin(ang) * r;
        if (i > 0) s.ThickLine(pxx, pyy, x, y, Surface.Hsv(hue + i / (float)n, 0.8f, 1f), 2f);
        pxx = x; pyy = y;
      }
      for (int i = 0; i < bands.Length; i++)
      {
        float ang = i / (float)bands.Length * 6.2832f + a.Time * 0.3f;
        float r0 = R * 0.35f, r1 = r0 + level[i] * R * 0.6f;
        s.Line(cx + Cos(ang) * r0, cy + Sin(ang) * r0, cx + Cos(ang) * r1, cy + Sin(ang) * r1, Surface.Hsv(hue + 0.5f, 0.6f, 0.8f));
      }
      if (a.Beat) s.Ring(cx, cy, R * 1.5f, 0x606060);
    }
  }
}
