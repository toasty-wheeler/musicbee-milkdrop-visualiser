using System;

namespace RetroVis
{
  // Chunky 90s media-player spectrum analyzer and oscilloscope, drawn at a tiny
  // resolution and scaled up with hard pixels.
  public sealed class ClassicAnalyzer : Vis
  {
    public override string Name => "Classic Analyzer";
    public override string[] Presets => new[] { "Bars", "Fire bars", "Line bars", "Thin bands", "Scope dots", "Scope lines", "Scope solid" };
    public override bool Pixelated => true;
    public override int FixedWidth => 152;

    float[] bands = new float[1], level = new float[1], peak = new float[1], peakVel = new float[1];

    static readonly (float t, int c)[] Stops =
    {
      (0f, 0x009600), (0.45f, 0x78DC00), (0.7f, 0xF0DC00), (0.86f, 0xF07800), (1f, 0xE6140A)
    };

    static int Pal(float t)
    {
      t = Clamp(t, 0, 1);
      for (int i = 1; i < Stops.Length; i++)
        if (t <= Stops[i].t)
        {
          float k = (t - Stops[i - 1].t) / (Stops[i].t - Stops[i - 1].t);
          return Surface.Lerp(Stops[i - 1].c, Stops[i].c, (int)(k * 256));
        }
      return Stops[Stops.Length - 1].c;
    }

    public override void Start(Surface s)
    {
      int n = Preset == 3 ? s.W / 2 : s.W / 4;
      if (bands.Length != n) { bands = new float[n]; level = new float[n]; peak = new float[n]; peakVel = new float[n]; }
    }

    public override void Render(Surface s, AudioData a, float dt)
    {
      Start(s);
      int W = s.W, H = s.H;
      // Dotted backdrop like an old LCD skin.
      for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
          s.Px[y * W + x] = ((x & 1) == 0 && (y & 1) == 0) ? 0x161616 : 0;

      if (Preset >= 4) { Scope(s, a); return; }

      a.Bands(bands, 50, 15000);
      int n = bands.Length, step = Preset == 3 ? 2 : 4, bw = Preset == 3 ? 1 : 3;
      for (int i = 0; i < n; i++)
      {
        float v = bands[i];
        v = v * v * 1.15f;
        if (v > level[i]) level[i] = v; else level[i] = Math.Max(v, level[i] - dt * 1.6f);
        if (level[i] >= peak[i]) { peak[i] = level[i]; peakVel[i] = -0.35f; }
        else { peakVel[i] += dt * 2.2f; if (peakVel[i] > 0) peak[i] = Math.Max(level[i], peak[i] - peakVel[i] * dt); }

        int h = (int)(Clamp(level[i], 0, 1) * (H - 1));
        int x0 = i * step + (W - n * step) / 2;
        int top = H - h;
        for (int y = top; y < H; y++)
        {
          int c;
          switch (Preset)
          {
            case 1: c = Pal(1f - (y - top) / (H * 0.7f)); break;
            case 2: c = Pal(h / (float)H); break;
            default: c = Pal((H - y) / (float)H); break;
          }
          for (int x = x0; x < x0 + bw; x++) s.Set(x, y, c);
        }
        int py = H - 1 - (int)(Clamp(peak[i], 0, 1) * (H - 1));
        if (peak[i] > 0.02f) for (int x = x0; x < x0 + bw; x++) s.Set(x, py, 0xBEBEBE);
      }
    }

    void Scope(Surface s, AudioData a)
    {
      int W = s.W, H = s.H, mid = H / 2;
      int prevY = mid;
      for (int x = 0; x < W; x++)
      {
        int i = x * AudioData.WaveLen / W;
        float v = Clamp(a.Wave[i] * 1.6f, -1, 1);
        int y = mid - (int)(v * (H / 2 - 1));
        int c = Pal(0.25f + Math.Abs(v) * 0.75f);
        switch (Preset)
        {
          case 4: s.Set(x, y, c); break;
          case 5: s.PixLine(Math.Max(0, x - 1), prevY, x, y, c); break;
          default:
            int y0 = Math.Min(y, mid), y1 = Math.Max(y, mid);
            for (int yy = y0; yy <= y1; yy++) s.Set(x, yy, Pal(0.25f + Math.Abs(yy - mid) / (float)(H / 2) * 0.75f));
            break;
        }
        prevY = y;
      }
    }
  }
}
