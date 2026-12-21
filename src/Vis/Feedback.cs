using System;

namespace RetroVis
{
  // Parameters for the feedback engine: each frame the previous image is zoomed, rotated,
  // warped and faded, then fresh shapes driven by the music are drawn on top.
  public sealed class FP
  {
    public string Name;
    public float Zoom = 1.02f, ZoomExp = 1f, Rot = 0f, Swirl = 0f, Warp = 0.4f, WarpSpeed = 1f, WarpScale = 1f;
    public float Dx, Dy, Decay = 0.96f, BeatZoom = 0f;
    public float HueSpeed = 0.05f, Sat = 0.8f, Bright = 1f, WaveScale = 1f, Thick = 1.5f;
    public int Wave;          // see FeedbackVis.DrawWave
    public int Kaleido;       // mirror segments applied to the finished frame (0 = none)
    public int Orbs = 5;
    public bool Blur, BeatRing, Wrap;

    public FP Clone() => (FP)MemberwiseClone();

    public static FP Mix(FP a, FP b, float t)
    {
      var r = (t < 0.5f ? a : b).Clone();
      float L(float x, float y) => x + (y - x) * t;
      r.Zoom = L(a.Zoom, b.Zoom); r.ZoomExp = L(a.ZoomExp, b.ZoomExp); r.Rot = L(a.Rot, b.Rot); r.Swirl = L(a.Swirl, b.Swirl);
      r.Warp = L(a.Warp, b.Warp); r.WarpSpeed = L(a.WarpSpeed, b.WarpSpeed); r.WarpScale = L(a.WarpScale, b.WarpScale);
      r.Dx = L(a.Dx, b.Dx); r.Dy = L(a.Dy, b.Dy); r.Decay = L(a.Decay, b.Decay); r.BeatZoom = L(a.BeatZoom, b.BeatZoom);
      r.HueSpeed = L(a.HueSpeed, b.HueSpeed); r.Sat = L(a.Sat, b.Sat); r.Bright = L(a.Bright, b.Bright);
      r.WaveScale = L(a.WaveScale, b.WaveScale); r.Thick = L(a.Thick, b.Thick);
      return r;
    }
  }

  public abstract class FeedbackVis : Vis
  {
    protected abstract FP[] Defs { get; }
    string[] names;
    public override string[] Presets => names ?? (names = Array.ConvertAll(Defs, d => d.Name));

    FP from, to; float blend = 1f; int shownPreset = -1;
    float hue, kick, time;
    readonly float[] bands = new float[32];

    public override void Start(Surface s)
    {
      if (shownPreset < 0) { s.Clear(); from = to = Defs[Preset].Clone(); blend = 1; }
      else if (shownPreset != Preset) { from = Cur(); to = Defs[Preset].Clone(); blend = 0; }
      shownPreset = Preset;
      hue = (float)Rng.NextDouble();
    }

    FP Cur() => blend >= 1 ? to : FP.Mix(from, to, Smooth(blend));
    static float Smooth(float t) => t * t * (3 - 2 * t);

    public override void Render(Surface s, AudioData a, float dt)
    {
      if (shownPreset != Preset) Start(s);
      if (blend < 1) blend = Math.Min(1, blend + dt / 2.5f);
      var p = Cur();
      time += dt;
      hue += p.HueSpeed * dt * (0.6f + 0.4f * a.MidAtt);
      if (a.Beat) { kick = 1; hue += 0.08f; }
      kick = Math.Max(0, kick - dt * 3.5f);
      a.Bands(bands, 40, 14000);

      float aspect = s.W / (float)s.H, t = time * p.WarpSpeed;
      float zoom = p.Zoom + p.BeatZoom * kick + (p.Zoom - 1f) * 0.25f * (a.BassAtt - 1f);
      float rot = p.Rot * (1f + 0.3f * (a.MidAtt - 1f));
      float warp = p.Warp * (0.7f + 0.3f * a.TrebAtt);
      float dx = p.Dx, dy = p.Dy, swirl = p.Swirl, zexp = p.ZoomExp, ws = p.WarpScale;

      s.Swap();
      s.Warp((float x, float y, out float sx, out float sy) =>
      {
        float u = (x - 0.5f) * 2f * aspect, v = (y - 0.5f) * 2f;
        float rad = (float)Math.Sqrt(u * u + v * v) / (float)Math.Sqrt(1 + aspect * aspect);
        float z = (float)Math.Pow(zoom, Math.Pow(rad + 0.0001f, zexp - 1f) * 0.5f + 0.5f);
        if (zexp == 1f) z = zoom;
        u /= z; v /= z;
        float r = rot + swirl * (1f - rad);
        float cr = (float)Math.Cos(r), sr = (float)Math.Sin(r);
        float nu = u * cr - v * sr, nv = u * sr + v * cr;
        nu += warp * 0.035f * (float)Math.Sin(t * 1.13f + nv * ws * 3.1f + 0.3f);
        nv += warp * 0.035f * (float)Math.Cos(t * 0.91f + nu * ws * 2.7f + 1.2f);
        sx = nu / (2f * aspect) + 0.5f + dx;
        sy = nv / 2f + 0.5f + dy;
      }, p.Decay, p.Wrap);
      if (p.Blur) s.Blur();

      DrawWave(s, a, p, dt);
      if (p.BeatRing && kick > 0.6f) s.Ring(s.W / 2f, s.H / 2f, Math.Min(s.W, s.H) * (0.6f - kick * 0.25f), Surface.Hsv(hue + 0.5f, 0.5f, 0.6f));

      if (p.Kaleido > 1) Fold(s, p.Kaleido, aspect);
    }

    int Col(FP p, float h, float bright) => Surface.Hsv(hue + h, p.Sat, Clamp(p.Bright * bright, 0, 1));

    void DrawWave(Surface s, AudioData a, FP p, float dt)
    {
      int W = s.W, H = s.H; float cx = W / 2f, cy = H / 2f, m = Math.Min(W, H);
      float vol = 0.55f + 0.45f * Clamp(a.Volume * 1.5f, 0, 1);
      int n = AudioData.WaveLen;
      float th = p.Thick * Math.Max(1f, m / 300f);
      switch (p.Wave)
      {
        case 0: // ring
          {
            float R = m * 0.22f * p.WaveScale * (0.9f + 0.15f * a.BassAtt);
            float px = 0, py = 0;
            for (int i = 0; i <= n; i += 2)
            {
              float ang = i / (float)n * 6.2832f;
              float r = R + a.Wave[i % n] * R * 0.6f;
              float x = cx + Cos(ang) * r, y = cy + Sin(ang) * r;
              if (i > 0) s.ThickLine(px, py, x, y, Col(p, 0, vol), th);
              px = x; py = y;
            }
            break;
          }
        case 1: // rotating line scope
          {
            float ang = time * 0.15f, ca = Cos(ang), sa = Sin(ang);
            float len = (float)Math.Sqrt(W * W + H * H) * 0.45f * p.WaveScale, px = 0, py = 0;
            for (int i = 0; i < n; i += 2)
            {
              float along = (i / (float)(n - 1) - 0.5f) * 2f * len, off = a.Wave[i] * m * 0.25f * p.WaveScale;
              float x = cx + ca * along - sa * off, y = cy + sa * along + ca * off;
              if (i > 0) s.ThickLine(px, py, x, y, Col(p, i / (float)n * 0.2f, vol), th);
              px = x; py = y;
            }
            break;
          }
        case 2: // spectrum burst
          {
            int k = bands.Length;
            for (int j = 0; j < k * 2; j++)
            {
              float v = bands[j % k]; v *= v;
              float ang = j / (float)(k * 2) * 6.2832f + time * 0.2f;
              float r0 = m * 0.05f, r1 = r0 + v * m * 0.42f * p.WaveScale;
              s.ThickLine(cx + Cos(ang) * r0, cy + Sin(ang) * r0, cx + Cos(ang) * r1, cy + Sin(ang) * r1, Col(p, j / (float)k * 0.25f, vol), th);
            }
            break;
          }
        case 3: // stereo lissajous dots
          for (int i = 0; i < n; i += 3)
          {
            float x = cx + (a.WaveL[i] + a.WaveR[i]) * m * 0.32f * p.WaveScale;
            float y = cy + (a.WaveL[i] - a.WaveR[i]) * m * 0.32f * p.WaveScale + a.Wave[(i + 37) % n] * m * 0.15f;
            s.Glow(x, y, th * 1.3f, Col(p, i / (float)n * 0.3f, vol));
          }
          break;
        case 4: // mirrored double scope
          {
            float px = 0, py1 = 0, py2 = 0;
            for (int i = 0; i < n; i += 2)
            {
              float x = i * (W - 1f) / (n - 1), o = a.Wave[i] * H * 0.2f * p.WaveScale;
              float y1 = H * 0.32f + o, y2 = H * 0.68f - o;
              if (i > 0) { s.ThickLine(px, py1, x, y1, Col(p, 0, vol), th); s.ThickLine(px, py2, x, y2, Col(p, 0.5f, vol), th); }
              px = x; py1 = y1; py2 = y2;
            }
            break;
          }
        case 5: // orbiting glow orbs
          for (int j = 0; j < p.Orbs; j++)
          {
            float ph = j * 6.2832f / p.Orbs;
            float b = bands[(j * 5 + 2) % bands.Length];
            float x, y;
            if (p.Kaleido > 1)
            {
              // Keep orbs inside the wedge that Fold mirrors, or they'd vanish.
              float seg = 6.2832f / p.Kaleido;
              float ang = -3.14159f + seg * 0.5f * (0.5f + 0.45f * Sin(time * (0.5f + j * 0.13f) + ph));
              float r = m * (0.08f + 0.36f * (0.5f + 0.5f * Sin(time * (0.31f + j * 0.07f) + ph * 2)));
              x = cx + Cos(ang) * r; y = cy + Sin(ang) * r;
            }
            else
            {
              x = cx + Cos(time * (0.37f + j * 0.07f) + ph) * W * 0.3f * p.WaveScale * Cos(time * 0.13f + j);
              y = cy + Sin(time * (0.29f + j * 0.05f) + ph * 1.3f) * H * 0.3f * p.WaveScale;
            }
            s.Glow(x, y, m * (0.03f + 0.07f * b * b) , Col(p, j / (float)p.Orbs, 0.5f + 0.5f * b));
          }
          break;
        case 6: // spectrum spiral
          {
            int k = bands.Length;
            for (int j = 0; j < k * 3; j++)
            {
              float v = bands[j % k];
              float ang = j * 0.55f + time * 0.5f, r = (j + 2) / (float)(k * 3) * m * 0.48f * p.WaveScale;
              s.Glow(cx + Cos(ang) * r, cy + Sin(ang) * r, 1.5f + v * v * m * 0.035f, Col(p, j / (float)(k * 3) * 0.4f, 0.4f + 0.6f * v));
            }
            break;
          }
        default: // 7: horizontal waveform at the bottom, rising smoke source
          {
            float px = 0, py = 0;
            for (int i = 0; i < n; i += 2)
            {
              float x = i * (W - 1f) / (n - 1), y = H * 0.85f + a.Wave[i] * H * 0.12f * p.WaveScale;
              if (i > 0) s.ThickLine(px, py, x, y, Col(p, x / W * 0.3f, vol), th);
              px = x; py = y;
            }
            break;
          }
      }
    }

    // Mirror the finished frame into k wedges around the centre (kaleidoscope).
    static void Fold(Surface s, int k, float aspect)
    {
      s.CopyBack();
      float seg = 6.2832f / k;
      s.Warp((float x, float y, out float sx, out float sy) =>
      {
        float u = (x - 0.5f) * aspect, v = y - 0.5f;
        float r = (float)Math.Sqrt(u * u + v * v), ang = (float)Math.Atan2(v, u) + 3.14159f;
        ang %= seg; if (ang > seg / 2) ang = seg - ang;
        ang -= 3.14159f;
        sx = (float)Math.Cos(ang) * r / aspect + 0.5f;
        sy = (float)Math.Sin(ang) * r + 0.5f;
      }, 1f, false);
    }
  }

  // MilkDrop-flavoured feedback presets.
  public sealed class PlasmaDrop : FeedbackVis
  {
    public override string Name => "Plasma Drop";
    protected override FP[] Defs => defs;
    static readonly FP[] defs =
    {
      new FP { Name = "Nebula drift", Zoom = 1.015f, Rot = 0.004f, Warp = 0.9f, Decay = 0.975f, Wave = 0, HueSpeed = 0.05f },
      new FP { Name = "Vortex", Zoom = 1.035f, Swirl = 0.05f, Rot = 0.01f, Decay = 0.955f, Wave = 1, Warp = 0.3f, HueSpeed = 0.08f },
      new FP { Name = "Tunnel of light", Zoom = 1.06f, ZoomExp = 2.2f, Decay = 0.94f, Wave = 2, BeatZoom = 0.06f, Warp = 0.2f },
      new FP { Name = "Liquid mirror", Zoom = 0.99f, Warp = 1.6f, WarpScale = 2f, Decay = 0.97f, Wave = 4, Kaleido = 2 },
      new FP { Name = "Starburst", Zoom = 1.08f, Decay = 0.9f, Wave = 3, BeatRing = true, Warp = 0.4f, Thick = 2f },
      new FP { Name = "Spiral galaxy", Zoom = 1.01f, Swirl = 0.07f, Rot = 0.02f, Wave = 6, Decay = 0.965f },
      new FP { Name = "Rain curtain", Dy = -0.007f, Zoom = 1f, Warp = 0.35f, Wave = 1, Decay = 0.95f, HueSpeed = 0.1f },
      new FP { Name = "Ripple pond", Zoom = 1.0f, Warp = 2.6f, WarpScale = 3f, WarpSpeed = 1.4f, Decay = 0.97f, Wave = 0, WaveScale = 0.7f },
      new FP { Name = "Hyperspace", Zoom = 1.1f, ZoomExp = 1.6f, Rot = -0.006f, Decay = 0.92f, Wave = 2, BeatZoom = 0.08f, Sat = 0.5f },
      new FP { Name = "Wrapped plasma", Zoom = 1.02f, Dx = 0.003f, Warp = 1.2f, Decay = 0.98f, Wave = 3, Wrap = true, HueSpeed = 0.12f },
    };
  }

  // Soft glowing smoke and orbs, the "ambient" look of the WMP era.
  public sealed class AmbientSwirl : FeedbackVis
  {
    public override string Name => "Ambient Swirl";
    protected override FP[] Defs => defs;
    static readonly FP[] defs =
    {
      new FP { Name = "Swirl", Zoom = 1.006f, Swirl = 0.05f, Decay = 0.975f, Wave = 5, Orbs = 5, Blur = true, HueSpeed = 0.03f, Warp = 0.5f },
      new FP { Name = "Bubble", Zoom = 0.975f, Decay = 0.965f, Wave = 5, Orbs = 7, Blur = true, Sat = 0.6f, Warp = 0.6f },
      new FP { Name = "Smoke", Dy = 0.009f, Zoom = 1.0f, Warp = 1.3f, WarpScale = 1.5f, Decay = 0.965f, Wave = 7, Blur = true, Thick = 3f, Sat = 0.5f },
      new FP { Name = "Water colour", Swirl = 0.02f, Warp = 2.2f, Decay = 0.985f, Wave = 5, Orbs = 8, Blur = true, Bright = 0.6f, HueSpeed = 0.02f },
      new FP { Name = "Aurora", Dy = -0.004f, Warp = 1.0f, WarpScale = 0.6f, Decay = 0.97f, Wave = 4, Blur = true, Thick = 3f, HueSpeed = 0.04f, Sat = 0.7f },
    };
  }

  // Symmetric kaleidoscope patterns, the "battery" look.
  public sealed class KaleidoCell : FeedbackVis
  {
    public override string Name => "Kaleido Cell";
    protected override FP[] Defs => defs;
    static readonly FP[] defs =
    {
      new FP { Name = "Crystal", Kaleido = 6, Zoom = 1.03f, Rot = 0.012f, Wave = 2, Decay = 0.95f },
      new FP { Name = "Spinner", Kaleido = 8, Zoom = 0.99f, Rot = 0.035f, Wave = 1, Decay = 0.96f },
      new FP { Name = "Petals", Kaleido = 12, Swirl = 0.03f, Zoom = 1.02f, Wave = 5, Orbs = 3, Decay = 0.92f, Bright = 0.45f },
      new FP { Name = "Mandala", Kaleido = 6, Zoom = 1.0f, Warp = 0.7f, Wave = 3, Decay = 0.965f, Thick = 2f },
      new FP { Name = "Snowflake", Kaleido = 6, Zoom = 1.045f, Wave = 0, Decay = 0.93f, Sat = 0.35f, BeatZoom = 0.05f },
      new FP { Name = "Stained glass", Kaleido = 10, Zoom = 1.01f, Warp = 1.4f, Wave = 6, Decay = 0.975f, HueSpeed = 0.1f },
    };
  }
}
