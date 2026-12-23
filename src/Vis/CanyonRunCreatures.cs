using System;

namespace RetroVis
{
  // Submarines built after the animals of the deep: iron, brass and round windows, and they swim instead of being driven by a screw.
  // 0 a manta ray, 2 an anglerfish with a lit mouth and a lamp on a stalk, 3 a sperm whale, 4 a squid, 5 a string of diving bells with arms and legs. (1 is the Nautilus.)
  public sealed partial class CanyonRun
  {
    static readonly V3[][] swimRest = new V3[6][];
    static readonly V3[] swimLamp = { new V3(0, -0.01f, 0.33f), new V3(0, 0.06f, 0.30f), new V3(0, 0.232f, 0.455f), new V3(0, 0.02f, 0.47f), new V3(0, 0, 0.49f), new V3(0, 0, 0.47f) };

    static Mesh Creature(int kind)
    {
      const float Pi = (float)Math.PI; var g = new Forge(); V3[] col;
      void Rod(int m, V3 a, V3 b, float ra, float rb)
      {
        var d = (b - a).Norm(); var u = V3.Cross(Math.Abs(d.Y) > 0.8f ? new V3(1, 0, 0) : new V3(0, 1, 0), d).Norm(); var w = V3.Cross(d, u); V3 D(int i) => u * Cos(i * 1.2566f) + w * Sin(i * 1.2566f);
        for (int i = 0; i < 5; i++) g.Quad(m, a + D(i) * ra, a + D(i + 1) * ra, b + D(i + 1) * rb, b + D(i) * rb, D(i) + D(i + 1));
      }
      void Ball(int m, V3 at, float r, int belt = -1) { const int B = 8; var st = new float[B + 1][]; for (int i = 0; i <= B; i++) { float a = i * Pi / B; st[i] = new[] { at.Z + Cos(a) * r, Sin(a) * r + 0.0004f, Sin(a) * r + 0.0004f, at.Y }; } g.Lathe(st, 12, 0, (i, j) => belt >= 0 && (i == 3 || i == 4) && j % 3 == 1 ? belt : m, at.X); }
      void Band(float z, float w, float h, float y, float wide = 0.006f) => g.Lathe(new[] { new[] { z + wide, w, h, y }, new[] { z + wide * 0.6f, w + 0.004f, h + 0.004f, y }, new[] { z - wide * 0.6f, w + 0.004f, h + 0.004f, y }, new[] { z - wide, w, h, y } }, 16, 0, (i, j) => Trim);
      if (kind == 0)
      {
        const int A = 9, C = 6; foreach (int s in new[] { -1, 1 })
        {
          V3 W(int i, int c, int up) { float u = i / (float)A, q = c / (float)C, lead = 0.25f - 0.31f * (float)Math.Pow(u, 1.8), back = -0.22f + 0.30f * u - 0.165f * u * u, th = (0.066f * (float)Math.Pow(1 - u, 1.5) + 0.005f) * (float)Math.Pow(Math.Max(0, Sin(Pi * q)), 0.7); return new V3(s * 0.43f * u, up * th * (up > 0 ? 1 : 0.6f), Lerp(lead, back, q)); }
          for (int i = 0; i < A; i++) for (int c = 0; c < C; c++) { g.Quad(Armor, W(i, c, 1), W(i + 1, c, 1), W(i + 1, c + 1, 1), W(i, c + 1, 1), new V3(0, 1, 0)); g.Quad(DarkArmor, W(i, c, -1), W(i + 1, c, -1), W(i + 1, c + 1, -1), W(i, c + 1, -1), new V3(0, -1, 0)); }
          // bones of brass and rows of lights in the wings, seen from above and from below
          for (int i = 1; i < A; i++) for (int c = 0; c < C; c++) foreach (int up in new[] { -1, 1 }) { var o = new V3(0, up * 0.0022f, 0); var e = new V3(0.0022f, 0, 0); if (i % 2 == 0) g.Quad(Trim, W(i, c, up) + o - e, W(i, c, up) + o + e, W(i, c + 1, up) + o + e, W(i, c + 1, up) + o - e, o); else if (c > 0 && c < 4) { var p = W(i, c, up) + o * 1.5f; float r = 0.0075f - 0.0005f * i; g.Quad(Lit, p + new V3(r, 0, 0), p + new V3(0, 0, r), p - new V3(r, 0, 0), p - new V3(0, 0, r), o); } }
          Rod(Armor, new V3(s * 0.062f, 0.004f, 0.21f), new V3(s * 0.088f, -0.004f, 0.29f), 0.024f, 0.017f); Rod(Armor, new V3(s * 0.088f, -0.004f, 0.29f), new V3(s * 0.066f, -0.022f, 0.35f), 0.017f, 0.006f);
          g.Eye(new V3(s * 0.098f, 0.022f, 0.205f), new V3(s, 0.35f, 0.75f), 0.017f, 0.009f); for (int k = 0; k < 5; k++) { float z = 0.10f - k * 0.030f, x = 0.055f + 0.006f * k; g.Quad(Lit, new V3(s * x, -0.041f, z), new V3(s * (x + 0.045f), -0.036f, z - 0.010f), new V3(s * (x + 0.045f), -0.036f, z - 0.015f), new V3(s * x, -0.041f, z - 0.007f), new V3(0, -1, 0)); }
        }
        g.Eye(new V3(0, 0.050f, 0.150f), new V3(0, 0.75f, 0.66f), 0.028f, 0.014f); g.Lathe(new[] { new[] { -0.19f, 0.020f, 0.016f, 0 }, new[] { -0.28f, 0.010f, 0.009f, 0 }, new[] { -0.42f, 0.006f, 0.006f, 0 }, new[] { -0.62f, 0.002f, 0.002f, 0f } }, 6, 0, (i, j) => Armor); for (int k = 0; k < 3; k++) Band(-0.27f - k * 0.08f, 0.009f, 0.009f, 0, 0.005f);
        col = new[] { new V3(0.42f, 0.56f, 0.86f), new V3(1.35f, 1.30f, 1.20f), new V3(1, 1, 1), new V3(1.30f, 0.80f, 0.40f) };
      }
      else if (kind == 2)
      {
        var hull = new[] { new[] { 0.27f, 0.130f, 0.135f, 0f }, new[] { 0.18f, 0.158f, 0.175f, 0 }, new[] { 0.03f, 0.160f, 0.182f, 0.005f }, new[] { -0.12f, 0.118f, 0.135f, 0.010f }, new[] { -0.26f, 0.062f, 0.075f, 0.012f }, new[] { -0.39f, 0.024f, 0.034f, 0.012f } };
        g.Lathe(hull, 16, 0, (i, j) => (i * 7 + j * 5) % 11 < 3 ? DarkArmor : Armor); foreach (int i in new[] { 1, 2, 3, 4 }) Band(hull[i][0], hull[i][1], hull[i][2], hull[i][3]); g.Lathe(new[] { new[] { 0.27f, 0.130f, 0.135f, 0f }, new[] { 0.285f, 0.138f, 0.143f, 0 }, new[] { 0.285f, 0.118f, 0.123f, 0 }, new[] { 0.12f, 0.085f, 0.085f, 0 } }, 16, 0, (i, j) => i < 2 ? Trim : DarkArmor);
        g.Lathe(new[] { new[] { 0.12f, 0.085f, 0.085f, 0f }, new[] { 0.150f, 0.045f, 0.045f, 0 }, new[] { 0.160f, 0.001f, 0.001f, 0 } }, 12, 0, (i, j) => Lit);
        for (int j = 0; j < 18; j++) { float a = (j + 0.5f) * Pi / 9, w = 0.10f, lo = Sin(a) < 0 ? 1.35f : 1, len = (j % 3 == 0 ? 0.090f : 0.055f) * lo; V3 R(float b, float k, float z) => new V3(Cos(b) * 0.126f * k, Sin(b) * 0.131f * k, z); var tip = R(a, 0.80f, 0.283f + len); g.Tri(Trim, R(a - w, 1.02f, 0.283f), R(a + w, 1.02f, 0.283f), tip, R(a, 1, 0)); g.Tri(Trim, R(a - w, 0.90f, 0.283f), R(a + w, 0.90f, 0.283f), tip, R(a, -1, 0)); }
        var stalk = new[] { new V3(0, 0.170f, 0.06f), new V3(0, 0.265f, 0.12f), new V3(0, 0.315f, 0.22f), new V3(0, 0.318f, 0.33f), new V3(0, 0.285f, 0.42f), new V3(0, 0.250f, 0.452f) }; for (int i = 0; i + 1 < stalk.Length; i++) Rod(Trim, stalk[i], stalk[i + 1], 0.013f - 0.002f * i, 0.011f - 0.002f * i); Ball(Lit, new V3(0, 0.232f, 0.455f), 0.026f);
        for (int k = 0; k < 6; k++) { float z = 0.02f - k * 0.055f, y = Lerp(0.185f, 0.075f, k / 5f); g.Tri(Trim, new V3(0, y - 0.01f, z), new V3(0, y - 0.022f, z - 0.05f), new V3(0, y + 0.060f - 0.005f * k, z - 0.055f), new V3(1, 0, 0)); }
        foreach (int s in new[] { -1, 1 })
        {
          g.Eye(new V3(s * 0.118f, 0.108f, 0.185f), new V3(s, 0.55f, 0.55f), 0.034f, 0.020f); for (int k = 0; k < 3; k++) g.Eye(new V3(s * (0.160f - 0.010f * k * k), 0.004f, 0.07f - k * 0.085f), new V3(s, 0, -0.12f * k), 0.017f - 0.002f * k, 0.005f);
          for (int k = 0; k < 4; k++) { float a0 = 0.5f - k * 0.35f, a1 = a0 - 0.35f; var root = new V3(s * 0.145f, -0.05f, -0.03f); g.Tri(k % 2 == 0 ? Armor : Trim, root, root + new V3(s * 0.08f, Sin(a0) * 0.09f - 0.02f, -0.11f), root + new V3(s * 0.08f, Sin(a1) * 0.09f - 0.02f, -0.11f), new V3(s, 0, 0)); }
        }
        for (int k = 0; k < 6; k++) { float a0 = 0.9f - k * 0.3f, a1 = a0 - 0.3f; var root = new V3(0, 0.012f, -0.37f); g.Tri(k % 2 == 0 ? Armor : Trim, root, root + new V3(0, Sin(a0) * 0.15f, -Cos(a0) * 0.15f), root + new V3(0, Sin(a1) * 0.15f, -Cos(a1) * 0.15f), new V3(1, 0, 0)); }
        col = new[] { new V3(0.52f, 0.86f, 0.62f), new V3(0.95f, 0.58f, 0.36f), new V3(1, 1, 1), new V3(1.65f, 1.20f, 0.70f) };
      }
      else if (kind == 3)
      {
        var hull = new[] { new[] { 0.475f, 0.002f, 0.002f, 0.020f }, new[] { 0.470f, 0.045f, 0.065f, 0.020f }, new[] { 0.445f, 0.066f, 0.092f, 0.020f }, new[] { 0.30f, 0.080f, 0.105f, 0.016f }, new[] { 0.12f, 0.086f, 0.100f, 0.006f }, new[] { -0.06f, 0.074f, 0.080f, 0 }, new[] { -0.22f, 0.048f, 0.052f, 0 }, new[] { -0.36f, 0.022f, 0.026f, 0 }, new[] { -0.45f, 0.010f, 0.012f, 0 } };
        g.Lathe(hull, 16, 0, (i, j) => j >= 9 && j <= 14 ? DarkArmor : Armor); for (int i = 3; i < 8; i++) Band(hull[i][0], hull[i][1], hull[i][2], hull[i][3], 0.005f);
        g.Block(DarkArmor, 0, -0.112f, 0.012f, 0.17f, 0.405f, -0.088f, 0.020f, 0.15f, 0.41f); for (int k = 0; k < 8; k++) foreach (int s in new[] { -1, 1 }) g.Tri(Trim, new V3(s * 0.017f, -0.092f, 0.39f - k * 0.024f), new V3(s * 0.017f, -0.092f, 0.378f - k * 0.024f), new V3(s * 0.017f, -0.074f, 0.384f - k * 0.024f), new V3(s, 0, 0));
        g.Block(Armor, 0, 0.085f, 0.020f, -0.14f, -0.02f, 0.105f, 0.006f, -0.12f, -0.07f); for (int k = 0; k < 4; k++) g.Block(Armor, 0, 0.045f - 0.010f * k, 0.010f, -0.21f - 0.045f * k, -0.17f - 0.045f * k, 0.066f - 0.011f * k, 0.003f, -0.205f - 0.045f * k, -0.19f - 0.045f * k); g.Block(Trim, 0.018f, 0.105f, 0.010f, 0.36f, 0.40f, 0.130f, 0.007f, 0.365f, 0.392f);
        foreach (int s in new[] { -1, 1 })
        {
          g.Eye(new V3(s * 0.078f, -0.035f, 0.20f), new V3(s, -0.15f, 0.2f), 0.019f, 0.009f); for (int k = 0; k < 6; k++) g.Eye(new V3(s * (k < 4 ? 0.083f : 0.079f - 0.012f * (k - 4)), 0.030f, 0.37f - k * 0.072f), new V3(s, 0.25f, 0), 0.013f, 0.004f);
          g.Quad(Armor, new V3(s * 0.066f, -0.050f, 0.13f), new V3(s * 0.140f, -0.115f, 0.06f), new V3(s * 0.135f, -0.115f, 0.015f), new V3(s * 0.066f, -0.050f, 0.04f), new V3(0, 1, 0));
          g.Quad(Armor, new V3(0, 0.002f, -0.40f), new V3(s * 0.085f, 0.004f, -0.455f), new V3(s * 0.085f, 0.004f, -0.505f), new V3(0, 0.002f, -0.475f), new V3(0, 1, 0)); g.Tri(Trim, new V3(s * 0.085f, 0.004f, -0.455f), new V3(s * 0.165f, 0.006f, -0.545f), new V3(s * 0.085f, 0.004f, -0.505f), new V3(0, 1, 0));
        }
        col = new[] { new V3(0.72f, 0.78f, 0.86f), new V3(1.15f, 1.10f, 1.02f), new V3(1, 1, 1), new V3(1.40f, 0.86f, 0.42f) };
      }
      else if (kind == 4)
      {
        var hull = new[] { new[] { 0.49f, 0.004f, 0.004f, 0f }, new[] { 0.46f, 0.030f, 0.028f, 0 }, new[] { 0.38f, 0.056f, 0.052f, 0 }, new[] { 0.24f, 0.074f, 0.070f, 0 }, new[] { 0.08f, 0.072f, 0.068f, 0 }, new[] { 0.00f, 0.060f, 0.056f, 0 }, new[] { -0.01f, 0.042f, 0.040f, 0 }, new[] { -0.07f, 0.056f, 0.050f, 0 }, new[] { -0.13f, 0.048f, 0.044f, 0 }, new[] { -0.17f, 0.026f, 0.026f, 0 } };
        g.Lathe(hull, 14, 0, (i, j) => (i * 3 + j * 5) % 9 < 2 ? DarkArmor : Armor); foreach (int i in new[] { 2, 3, 4, 5 }) Band(hull[i][0], hull[i][1], hull[i][2], 0);
        foreach (int s in new[] { -1, 1 })
        {
          g.Eye(new V3(s * 0.050f, 0.008f, -0.075f), new V3(s, 0.10f, 0.10f), 0.031f, 0.018f); for (int k = 0; k < 4; k++) g.Eye(new V3(s * (k == 0 ? 0.060f : 0.071f), 0.006f, 0.34f - k * 0.075f), new V3(s, 0.05f, k == 0 ? 0.3f : 0), 0.013f, 0.004f);
          for (int k = 0; k < 7; k++) { float z0 = 0.455f - k * 0.035f, z1 = z0 - 0.035f, w0 = 0.075f * Sin(k * Pi / 7), w1 = 0.075f * Sin((k + 1) * Pi / 7), b0 = 0.030f + 0.006f * k, b1 = b0 + 0.006f; g.Quad(k % 2 == 0 ? DarkArmor : Trim, new V3(s * b0, 0, z0), new V3(s * (b0 + w0), 0, z0 - 0.02f), new V3(s * (b1 + w1), 0, z1 - 0.02f), new V3(s * b1, 0, z1), new V3(0, 1, 0)); }
        }
        for (int k = 0; k < 10; k++)
        {
          float a = (k + 0.5f) * Pi / 5; bool far = k == 0 || k == 4; int n = far ? 11 : 8; V3 P(int i) { float r = 0.022f + 0.075f * Sin(Math.Min(1.9f, i * 0.30f)); return new V3(Cos(a) * r, Sin(a) * r, -0.155f - i * 0.045f); }
          for (int i = 0; i < n; i++) { float r0 = 0.0135f * (1 - i / (n + 1f)), r1 = 0.0135f * (1 - (i + 1) / (n + 1f)); Rod(i % 3 == 2 ? Trim : Armor, P(i), P(i + 1), r0, r1); if (i % 2 == 1) Ball(Lit, P(i) - new V3(Cos(a), Sin(a), 0) * r0, 0.0045f); } if (far) Ball(DarkArmor, P(n), 0.013f);
        }
        col = new[] { new V3(1.45f, 0.46f, 0.38f), new V3(0.95f, 0.30f, 0.34f), new V3(1, 1, 1), new V3(1.60f, 0.92f, 0.44f) };
      }
      else
      {
        float[] zc = { 0.350f, 0.180f, 0.030f, -0.105f, -0.220f, -0.315f }, rc = { 0.096f, 0.084f, 0.074f, 0.062f, 0.050f, 0.038f };
        for (int k = 0; k < 6; k++)
        {
          float z = zc[k], r = rc[k]; Ball(k % 2 == 0 ? Armor : DarkArmor, new V3(0, 0, z), r, Trim); Band(z, r, r, 0, 0.008f); if (k < 5) { float m = (z - r + zc[k + 1] + rc[k + 1]) / 2, w = rc[k + 1] * 0.62f; for (int j = -1; j <= 1; j++) Band(m + j * 0.013f, w, w, 0, 0.006f); g.Lathe(new[] { new[] { m + 0.03f, w, w, 0f }, new[] { m - 0.03f, w, w, 0f } }, 12, 0, (i, j) => DarkArmor); }
          g.Block(Trim, 0, r * 0.96f, 0.014f, z - 0.014f, z + 0.014f, r + 0.016f, 0.010f, z - 0.010f, z + 0.010f);
          foreach (int s in new[] { -1, 1 }) { g.Eye(new V3(s * r * 0.95f, r * 0.24f, z), new V3(s, 0.25f, 0), r * 0.40f, r * 0.14f); if (k > 0) { var hip = new V3(s * r * 0.6f, -r * 0.75f, z); var knee = hip + new V3(s * 0.055f, -0.020f, 0.012f); Rod(Trim, hip, knee, 0.008f, 0.006f); Rod(Armor, knee, knee + new V3(s * 0.012f, -0.070f, -0.030f), 0.006f, 0.002f); } }
        }
        g.Eye(new V3(0, 0.004f, 0.434f), new V3(0, 0.02f, 1), 0.050f, 0.026f); foreach (int s in new[] { -1, 1 })
        {
          var sh = new V3(s * 0.070f, -0.055f, 0.375f); var el = new V3(s * 0.150f, -0.070f, 0.430f); var wr = new V3(s * 0.105f, -0.060f, 0.525f); Rod(Trim, sh, el, 0.013f, 0.011f); Ball(DarkArmor, el, 0.016f); Rod(Armor, el, wr, 0.011f, 0.009f); Ball(DarkArmor, wr, 0.014f); foreach (int q in new[] { -1, 1 }) { var mid = wr + new V3(q * 0.022f, 0, 0.026f); Rod(Trim, wr, mid, 0.008f, 0.007f); Rod(Trim, mid, wr + new V3(q * 0.004f, 0, 0.064f), 0.007f, 0.001f); }
          Rod(Trim, new V3(s * 0.030f, 0.085f, 0.39f), new V3(s * 0.090f, 0.150f, 0.46f), 0.004f, 0.003f); Rod(Trim, new V3(s * 0.090f, 0.150f, 0.46f), new V3(s * 0.150f, 0.140f, 0.56f), 0.003f, 0.002f); Ball(Lit, new V3(s * 0.150f, 0.140f, 0.56f), 0.010f);
        }
        for (int k = 0; k < 5; k++) { float a0 = -1.1f + k * 0.44f, a1 = a0 + 0.40f; var root = new V3(0, 0, -0.34f); g.Quad(k % 2 == 0 ? Armor : Trim, root, root + new V3(Sin(a0) * 0.11f, 0, -Cos(a0) * 0.11f), root + new V3(Sin((a0 + a1) / 2) * 0.13f, 0, -Cos((a0 + a1) / 2) * 0.13f), root + new V3(Sin(a1) * 0.11f, 0, -Cos(a1) * 0.11f), new V3(0, 1, 0)); }
        col = new[] { new V3(1.60f, 1.10f, 0.34f), new V3(1.25f, 0.78f, 0.28f), new V3(1, 1, 1), new V3(0.72f, 0.50f, 0.36f) };
      }
      var made = g.Done(14); made.Col = col; swimRest[kind] = (V3[])made.P.Clone(); return made;
    }

    // Where a point of the body is while it swims.
    static V3 Swim(int kind, V3 p, float t)
    {
      if (kind == 0) { float a = Math.Abs(p.X) / 0.43f, back = Math.Max(0, -0.20f - p.Z) / 0.4f; float w = t * 1.7f - a * 1.5f + p.Z * 1.5f; p.Y += 0.17f * (float)Math.Pow(a, 1.5) * Sin(w) - 0.012f * Sin(t * 1.7f); p.X *= 1 - 0.10f * a * Sin(w) * Sin(w); p.X += 0.05f * back * Sin(t * 1.5f + p.Z * 9); p.Y += 0.03f * back * Sin(t * 1.7f + p.Z * 6); }
      else if (kind == 2) { float b = Math.Max(0, 0.08f - p.Z) / 0.6f; p.X += 0.13f * b * b * Sin(t * 2.6f + p.Z * 5); if (p.Y > 0.2f) p.X += 0.18f * (p.Y - 0.2f) * Sin(t * 1.4f); }
      else if (kind == 3) { float b = Math.Max(0, 0.15f - p.Z) / 0.7f; p.Y += 0.13f * b * b * Sin(t * 1.4f + p.Z * 3); }
      else if (kind == 4) { float b = Math.Max(0, -0.15f - p.Z) / 0.45f; if (b > 0) { float a = (float)Math.Floor(Math.Atan2(p.Y, p.X) / 0.62832) * 1.9f; p.X += 0.055f * b * Sin(t * 2.1f + p.Z * 13 + a); p.Y += 0.055f * b * Cos(t * 1.8f + p.Z * 12 + a * 1.3f); } else { float e = Math.Max(0, Math.Abs(p.X) - 0.062f); if (p.Z > 0.18f) p.Y += 0.40f * e * Sin(t * 3 + p.Z * 22); } }
      else if (kind == 5) { float b = 0.4f + Math.Max(0, 0.35f - p.Z); p.Y += 0.034f * b * Sin(t * 1.5f + p.Z * 8); p.X += 0.050f * b * Sin(t * 1.1f + p.Z * 7); }
      return p;
    }
    static void SwimPose(int kind, float t)
    {
      var rest = swimRest[kind]; if (rest == null) return; var m = submarines[kind]; for (int i = 0; i < rest.Length; i += 3)
      {
        // a triangle's corners move by the same rule, so the skin stays closed
        var a = m.P[i] = Swim(kind, rest[i], t); var b = m.P[i + 1] = Swim(kind, rest[i + 1], t); var c = m.P[i + 2] = Swim(kind, rest[i + 2], t); m.N[i] = m.N[i + 1] = m.N[i + 2] = V3.Cross(b - a, c - a).Norm();
      }
    }
  }
}
