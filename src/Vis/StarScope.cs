using System;

namespace RetroVis
{
  // Demo-scene style effects: starfield, wireframe tunnel, spiral scope and a scrolling 3D spectrum.
  public sealed class StarScope : Vis
  {
    public override string Name => "Star Scope";
    public override string[] Presets => new[] { "Starfield", "Tunnel", "Spiral scope", "Spectrum landscape" };

    const int Stars = 900;
    readonly float[] sx = new float[Stars], sy = new float[Stars], sz = new float[Stars];
    readonly float[] bands = new float[32];
    const int Rows = 40, Cols = 48;
    readonly float[,] hist = new float[Rows, Cols];
    float speedKick, travel, hue, histAcc;

    public override void Start(Surface s)
    {
      s.Clear();
      for (int i = 0; i < Stars; i++) NewStar(i, (float)Rng.NextDouble() * 4f + 0.1f);
      Array.Clear(hist, 0, hist.Length);
    }

    void NewStar(int i, float z)
    {
      sx[i] = (float)(Rng.NextDouble() * 2 - 1) * 1.6f;
      sy[i] = (float)(Rng.NextDouble() * 2 - 1);
      sz[i] = z;
    }

    public override void Render(Surface s, AudioData a, float dt)
    {
      a.Bands(bands, 40, 14000);
      if (a.Beat) speedKick = 1;
      speedKick = Math.Max(0, speedKick - dt * 2);
      hue += dt * 0.03f;
      switch (Preset)
      {
        case 0: Starfield(s, a, dt); break;
        case 1: Tunnel(s, a, dt); break;
        case 2: Spiral(s, a, dt); break;
        default: Landscape(s, a, dt); break;
      }
    }

    void Starfield(Surface s, AudioData a, float dt)
    {
      s.Fade(110);
      float speed = (0.35f + 0.9f * a.BassAtt * a.BassAtt + 2.5f * speedKick) * dt;
      float f = Math.Min(s.W, s.H) * 0.7f, cx = s.W / 2f, cy = s.H / 2f;
      for (int i = 0; i < Stars; i++)
      {
        float z0 = sz[i], z1 = z0 - speed;
        if (z1 <= 0.05f) { NewStar(i, 4f); continue; }
        sz[i] = z1;
        float x0 = cx + sx[i] / z0 * f, y0 = cy + sy[i] / z0 * f, x1 = cx + sx[i] / z1 * f, y1 = cy + sy[i] / z1 * f;
        if (x1 < -5 || x1 > s.W + 5 || y1 < -5 || y1 > s.H + 5) { NewStar(i, 4f); continue; }
        float near = Clamp((4.2f - z1) / 4f, 0.1f, 1f);
        int b = (int)(255 * Math.Sqrt(near));
        int c = Surface.Rgb(b * 4 / 5 + (int)(speedKick * 60), b * 4 / 5, b);
        s.ThickLine(x0, y0, x1, y1, c, z1 < 1.2f ? 2f : 1f);
        if (z1 < 0.8f) s.Glow(x1, y1, Math.Min(6f, 2.5f / z1), Surface.Scale(c, 90));
      }
    }

    void Tunnel(Surface s, AudioData a, float dt)
    {
      s.Fade(90);
      travel += dt * (0.6f + 0.8f * a.BassAtt + 2f * speedKick);
      const int rings = 22, pts = 28;
      float f = Math.Min(s.W, s.H) * 0.55f, cx = s.W / 2f, cy = s.H / 2f;
      float frac = travel - (float)Math.Floor(travel);
      float[] px = new float[pts], py = new float[pts], qx = new float[pts], qy = new float[pts];
      bool have = false;
      for (int r = rings - 1; r >= 0; r--)
      {
        float z = (r + 1 - frac) * 0.35f;
        int ringId = r + (int)Math.Floor(travel);
        float twist = ringId * 0.12f + a.Time * 0.3f;
        float bx = Sin(ringId * 0.3f + a.Time * 0.7f) * 0.25f, by = Cos(ringId * 0.23f + a.Time * 0.5f) * 0.2f;
        for (int k = 0; k < pts; k++)
        {
          float ang = k * 6.2832f / pts + twist;
          float rad = 0.6f + 0.25f * bands[(k * 3 + ringId) % bands.Length];
          float X = (Cos(ang) * rad + bx) / z, Y = (Sin(ang) * rad + by) / z;
          qx[k] = cx + X * f; qy[k] = cy + Y * f;
        }
        float fade = Clamp(1f - z / (rings * 0.35f), 0, 1);
        int c = Surface.Hsv(hue + ringId * 0.03f, 0.7f, fade);
        for (int k = 0; k < pts; k++)
        {
          int k2 = (k + 1) % pts;
          s.Line(qx[k], qy[k], qx[k2], qy[k2], c);
          if (have) s.Line(qx[k], qy[k], px[k], py[k], Surface.Scale(c, 120));
        }
        var tx = px; px = qx; qx = tx; var ty = py; py = qy; qy = ty;
        have = true;
      }
    }

    void Spiral(Surface s, AudioData a, float dt)
    {
      float t = a.Time;
      s.Swap();
      s.Warp((float x, float y, out float wx, out float wy) =>
      {
        float u = x - 0.5f, v = y - 0.5f;
        wx = u * 0.97f + 0.5f; wy = v * 0.97f + 0.5f;
      }, 0.88f, false);
      int n = AudioData.WaveLen;
      float m = Math.Min(s.W, s.H), cx = s.W / 2f, cy = s.H / 2f, px = 0, py = 0;
      for (int i = 0; i < n; i += 2)
      {
        float k = i / (float)n;
        float r = (0.1f + k * 0.35f + a.Wave[i] * 0.12f) * m;
        float ang = k * 6.2832f * 3 + t * 0.9f;
        float x = cx + Cos(ang) * r, y = cy + Sin(ang) * r;
        if (i > 0) s.ThickLine(px, py, x, y, Surface.Hsv(hue + k * 0.5f, 0.8f, 1f), 1.6f);
        px = x; py = y;
      }
    }

    void Landscape(Surface s, AudioData a, float dt)
    {
      histAcc += dt;
      if (histAcc > 1 / 30f)
      {
        histAcc = 0;
        for (int r = Rows - 1; r > 0; r--) for (int c = 0; c < Cols; c++) hist[r, c] = hist[r - 1, c];
        var b = new float[Cols]; a.Bands(b, 40, 14000);
        for (int c = 0; c < Cols; c++) hist[0, c] = b[c] * (0.4f + 0.6f * b[c]);
      }
      s.Clear(0x000008);
      float f = s.H * 0.9f, cx = s.W / 2f, horizon = s.H * 0.28f;
      for (int r = Rows - 1; r >= 0; r--)
      {
        float z = 0.6f + r * 0.12f;
        float pX = 0, pY = 0;
        int col = Surface.Hsv(hue + r * 0.012f, 0.75f, Clamp(1.1f - r / (float)Rows, 0.15f, 1));
        for (int c = 0; c < Cols; c++)
        {
          float wx = (c / (float)(Cols - 1) - 0.5f) * 3.2f;
          float hgt = hist[r, c] * 0.9f;
          float X = cx + wx / z * f * 0.5f, Y = horizon + (0.6f - hgt) / z * f * 0.5f;
          if (c > 0) s.Line(pX, pY, X, Y, col);
          pX = X; pY = Y;
        }
      }
    }
  }
}
