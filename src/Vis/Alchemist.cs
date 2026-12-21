using System;

namespace RetroVis
{
  // Rotating 3D line figures that morph into each other, pulsing with the spectrum.
  public sealed class Alchemist : Vis
  {
    public override string Name => "Alchemist";
    public override string[] Presets => new[] { "Morph", "Knot", "Spiral sphere", "Lissajous", "Rose", "Helix ring", "Butterfly" };

    const int M = 480, Shapes = 6;
    readonly float[] bands = new float[48];
    float ax, ay, az, morphT, hue;
    int shapeA, shapeB = 1;

    public override void Start(Surface s)
    {
      s.Clear();
      if (Preset > 0) { shapeA = shapeB = Preset - 1; morphT = 0; }
      else { shapeA = Rng.Next(Shapes); shapeB = (shapeA + 1) % Shapes; morphT = 0; }
    }

    static void Shape(int k, float t, out float x, out float y, out float z)
    {
      float a = t * 6.2832f;
      switch (k)
      {
        case 0: // torus knot 2,3
          {
            float r = 0.6f + 0.3f * (float)Math.Cos(3 * a);
            x = r * (float)Math.Cos(2 * a); y = r * (float)Math.Sin(2 * a); z = 0.3f * (float)Math.Sin(3 * a); break;
          }
        case 1: // spiral over a sphere
          {
            float th = t * 3.14159f, ph = a * 12;
            x = 0.8f * (float)(Math.Sin(th) * Math.Cos(ph)); y = 0.8f * (float)Math.Cos(th); z = 0.8f * (float)(Math.Sin(th) * Math.Sin(ph)); break;
          }
        case 2: // 3D lissajous
          x = 0.8f * (float)Math.Sin(3 * a + 0.5f); y = 0.8f * (float)Math.Sin(4 * a); z = 0.8f * (float)Math.Sin(5 * a + 1.1f); break;
        case 3: // rose with a wave in depth
          {
            float r = 0.85f * (float)Math.Cos(5 * a);
            x = r * (float)Math.Cos(a); y = r * (float)Math.Sin(a); z = 0.25f * (float)Math.Sin(10 * a); break;
          }
        case 4: // helix bent into a ring
          {
            float R = 0.6f, r = 0.22f, w = a * 14;
            x = (R + r * (float)Math.Cos(w)) * (float)Math.Cos(a); y = (R + r * (float)Math.Cos(w)) * (float)Math.Sin(a); z = r * (float)Math.Sin(w); break;
          }
        default: // butterfly curve
          {
            float u = a * 2;
            float e = (float)(Math.Exp(Math.Cos(u)) - 2 * Math.Cos(4 * u) - Math.Pow(Math.Sin(u / 12), 5));
            x = 0.22f * (float)Math.Sin(u) * e; y = -0.22f * (float)Math.Cos(u) * e + 0.15f; z = 0.2f * (float)Math.Sin(u * 3); break;
          }
      }
    }

    public override void Render(Surface s, AudioData a, float dt)
    {
      s.Fade(170);
      a.Bands(bands, 40, 14000);
      ax += dt * (0.21f + 0.15f * a.MidAtt); ay += dt * (0.33f + 0.1f * a.TrebAtt); az += dt * 0.11f;
      hue += dt * 0.04f + (a.Beat ? 0.1f : 0);
      if (Preset == 0)
      {
        morphT += dt / 7f;
        if (morphT >= 1) { morphT = 0; shapeA = shapeB; shapeB = (shapeB + 1 + Rng.Next(Shapes - 1)) % Shapes; }
      }
      float mt = Preset == 0 ? Smooth(Clamp((morphT - 0.55f) / 0.45f, 0, 1)) : 0;

      float cx = (float)Math.Cos(ax), sx = (float)Math.Sin(ax), cy = (float)Math.Cos(ay), sy = (float)Math.Sin(ay), cz = (float)Math.Cos(az), sz = (float)Math.Sin(az);
      float scale = Math.Min(s.W, s.H) * 0.46f * (0.94f + 0.08f * a.BassAtt);
      float px = 0, py = 0; float th = Math.Max(1.2f, Math.Min(s.W, s.H) / 260f);
      for (int i = 0; i <= M; i++)
      {
        float t = (i % M) / (float)M;
        Shape(shapeA, t, out float x1, out float y1, out float z1);
        Shape(shapeB, t, out float x2, out float y2, out float z2);
        float x = Lerp(x1, x2, mt), y = Lerp(y1, y2, mt), z = Lerp(z1, z2, mt);
        float bi = (0.5f + 0.5f * Sin(t * 12.566f)) * (bands.Length - 1);
        int b0 = (int)bi; float b = Lerp(bands[b0], bands[Math.Min(bands.Length - 1, b0 + 1)], bi - b0);
        float puff = 1f + 0.18f * b * b;
        x *= puff; y *= puff; z *= puff;
        // rotate
        float y_ = y * cx - z * sx, z_ = y * sx + z * cx; y = y_; z = z_;
        float x_ = x * cy + z * sy; z = -x * sy + z * cy; x = x_;
        x_ = x * cz - y * sz; y = x * sz + y * cz; x = x_;
        float persp = 2.6f / (2.6f + z);
        float X = s.W / 2f + x * scale * persp, Y = s.H / 2f + y * scale * persp;
        if (i > 0)
        {
          float depth = Clamp(0.55f + 0.45f * (1 - z), 0.2f, 1f);
          s.ThickLine(px, py, X, Y, Surface.Hsv(hue + t * 0.6f, 0.75f, depth), th);
        }
        px = X; py = Y;
      }
    }

    static float Smooth(float t) => t * t * (3 - 2 * t);
  }
}
