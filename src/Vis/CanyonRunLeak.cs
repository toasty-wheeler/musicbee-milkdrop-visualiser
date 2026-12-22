using System;

namespace RetroVis
{
  // The end of the underwater tube: the glass is cracking and leaks more and more, and in one place the roof has given way
  // and the sea pours down right across the tunnel. The plane goes straight through it.
  public sealed partial class CanyonRun
  {
    double LeakAt(Zone z) => z.Glass1 - 56;
    const float PoolY = -20.5f, Glass = 25.3f;

    V3 InTube(double s, float x, float y) { Pose(s, out var o, out float h); return o + Side(h) * x + Up * y; }

    void DrawLeakDamage(Zone z)
    {
      double at = LeakAt(z); if (at < camS - 130 || at - 300 > camS + InView) return;
      // the roof torn open: ribs bent down into the tunnel round the hole, and teeth of glass along its edge
      MakeGrime(); var steel = new V3(0.42f, 0.55f, 0.60f); if (at > camS - 14) for (int i = 0; i < 9; i++) { float an = 0.75f + i * 0.205f, dip = 2.5f + 4.5f * Hash(i, z.Seed); foreach (int e in new[] { -1, 1 }) { double s0 = at + e * (9 + 2.5 * Hash(i, 3 + e)), s1 = at + e * (4.5 + 2 * Hash(i, 9 + e)); if (s1 < camS + 2 || s0 > camS + InView) continue; var a0 = InTube(s0, Cos(an) * 25.6f, Sin(an) * 25.6f); var a1 = InTube(s1, Cos(an) * (25.4f - dip), Sin(an) * (25.4f - dip)); if (i % 2 == 0) Beam(a0, a1, 0.9f, 0.7f, grime, steel, 9, SkyRaster.Inside, 1, false); else { var w = InTube(s0, Cos(an + 0.10f) * 25.6f, Sin(an + 0.10f) * 25.6f); var v = InTube(s0, Cos(an - 0.10f) * 25.6f, Sin(an - 0.10f) * 25.6f); Flat(w, a1, a1, v, null, new V3(0.62f, 0.92f, 1.0f), SkyRaster.TwoSided | SkyRaster.Inside); } } }
      // what has collected along the bottom of the tube
      var pool = deepTop * 0.35f + look.Sky * 0.05f; for (int i = 0; i < 16; i++) { double s0 = at - 110 + i * 16, s1 = s0 + 16; if (s1 < camS || s0 > camS + InView) continue; float W(double s) => 16 * Clamp((float)(130 - Math.Abs(s - at)) / 40, 0, 1); float w0 = W(s0), w1 = W(s1); Flat(InTube(s0, -w0, PoolY), InTube(s0, w0, PoolY), InTube(s1, w1, PoolY), InTube(s1, -w1, PoolY), null, pool, SkyRaster.TwoSided | SkyRaster.Inside); }
    }

    const int Leaks = 11;
    void LeakSpot(Zone z, double at, int i, out double s, out float an) { s = at - 330 + i * 29 + 9 * Hash(i, z.Seed); an = (i % 2 == 0 ? 0.55f : 2.59f) + 0.9f * (Hash(i, z.Seed + 5) - 0.5f) + (i % 3 == 0 ? (i % 2 == 0 ? 0.6f : -0.6f) : 0); }
    // A star of cracks in the glass, white where the light catches it.
    void Cracks(double s, float an, float size, int seed, float al)
    {
      V3 On2(float u, float v) { float a = an + v / Glass; return InTube(s + u, Cos(a) * Glass, Sin(a) * Glass); } var c = new V3(0.75f, 0.98f, 1.05f); float fine = Math.Max(0.07f, 0.0012f * (float)(s - camS)); float pu = 0, pv = 0; bool had = false; const int Rays = 9;
      for (int i = 0; i <= Rays; i++)
      {
        int q = i % Rays; float a = q * 6.2832f / Rays + 0.5f * (Hash(q, seed) - 0.5f), len = size * (0.55f + 0.6f * Hash(q, seed + 1)), lu = 0, lv = 0; for (int k = 1; k <= 4; k++) { float r = len * k / 4, b = a + 0.35f * (Hash(q * 5 + k, seed) - 0.5f), u = Cos(b) * r, v = Sin(b) * r; if (i < Rays) Streak(On2(lu, lv), On2(u, v), fine * (1.5f - 0.28f * k), c, 0.75f * al, (0.75f - 0.13f * k) * al); lu = u; lv = v; if (k == 2) { if (had) Streak(On2(pu, pv), On2(u, v), fine * 0.6f, c, 0.4f * al, 0.4f * al); pu = u; pv = v; had = true; } }
      }
    }

    void DrawLeakWater(Zone z)
    {
      if (z.Kind != Kind.Tunnel) return; double at = LeakAt(z); if (at < camS - 60 || at - 300 > camS + InView) return; var white = new V3(0.80f, 0.98f, 1.05f) * (0.80f + 0.25f * kick) + TunnelTint(at) * 0.12f; float Hz(double s) => 1 - ras.Haze((float)Math.Max(1, s - camS), true);
      // the pool's foam, running away from where the water lands
      for (int i = 0; i < 16; i++) { double s0 = at - 110 + i * 16, s1 = s0 + 16; if (s1 < camS + 1 || s0 > camS + InView) continue; float W(double s) => 15.5f * Clamp((float)(130 - Math.Abs(s - at)) / 40, 0, 1); float w0 = W(s0), w1 = W(s1), run = time * 0.9f % 1 * (s0 < at ? 1 : -1), al = 0.75f * Hz(s0) * Clamp((float)(125 - Math.Abs(s0 - at)) / 90, 0.1f, 1); if (w0 + w1 > 0) Flat(InTube(s0, -w0, PoolY + 0.2f), InTube(s0, w0, PoolY + 0.2f), InTube(s1, w1, PoolY + 0.2f), InTube(s1, -w1, PoolY + 0.2f), spume, white * 0.9f, SkyRaster.Blend, 0, i * 0.8f + run, 1.6f, (i + 1) * 0.8f + run, al); }
      // cracks in the glass on the way there, each spraying a little harder
      for (int i = Leaks - 1; i >= 0; i--)
      {
        LeakSpot(z, at, i, out double s, out float an); float d = (float)(s - camS); if (d < 4 || d > 430) continue; float big = 0.35f + i * 0.11f, hz = Hz(s); Cracks(s, an, 3.5f + 0.8f * i, i * 31 + z.Seed, hz);
        float x = Cos(an) * Glass, y = Sin(an) * Glass, vx = -Cos(an) * (7 + i), vy = -Math.Max(0, Sin(an)) * 5; V3 p0 = InTube(s, x, y); float w0 = big * 0.35f, v0 = 0; float run = time * 2.6f % 1; V3 hit = p0; for (int j = 1; j <= 10; j++)
        {
          float t = j * 0.17f, xx = x + vx * t, yy = y + vy * t - 14 * t * t, bottom = -(float)Math.Sqrt(Math.Max(0, Glass * Glass - xx * xx)); bool end = yy <= bottom; var p1 = InTube(s - 1.2 * t, xx, Math.Max(yy, bottom)); float w1 = big * (0.35f + 0.17f * j), v1 = v0 + (p1 - p0).Length() / 9; var ax = V3.Cross(p1 - p0, p0 - eye).Norm(); foreach (float m in new[] { 1.0f, 0.55f }) Flat(p0 - ax * (w0 * m), p0 + ax * (w0 * m), p1 + ax * (w1 * m), p1 - ax * (w1 * m), foam, white, SkyRaster.Blend, i * 0.3f + m, v0 + 4 - run * (1.6f - m), i * 0.3f + m + 0.35f, v1 + 4 - run * (1.6f - m), 0.80f * hz); p0 = p1; w0 = w1; v0 = v1; hit = p1; if (end) break;
        }
        for (int j = 0; j < 4; j++) { float t = (time * 1.3f + j / 4f + i * 0.2f) % 1; Bill(hit + Up * (0.8f + 3 * t), big * (2.5f + 5 * t), big * (2.0f + 4 * t), puff, white, 0.45f * (1 - t) * Math.Min(1, t * 6) * hz, false, j, false); Bill(InTube(s, x * (0.97f - 0.08f * t), y * (0.97f - 0.08f * t) - t), big * (0.8f + 1.8f * t), big * (0.8f + 1.8f * t), puff, white, 0.5f * (1 - t) * hz, false, j, false); }
      }
      for (int i = 0; i < 7; i++) { float an = 0.35f + i * 0.41f; double s = at + (i % 2 == 0 ? -13 : 12); if (s > camS + 4) Cracks(s, an, 9, i * 17 + z.Seed, Hz(s)); }
      // and the fall itself, three sheets deep
      double[] ds = { 3.5, 0, -3.5 }; const int N = 26; for (int l = 0; l < 3; l++)
      {
        double s = at + ds[l]; float d = (float)(s - camS); if (d < 1.5f) continue; float hz = Hz(s), run = time * (1.7f + 0.35f * l); run -= (float)Math.Floor(run); var p = ringA; var q = ringB; for (int i = 0; i <= N; i++)
        {
          float x = Lerp(-24.6f, 24.6f, i / (float)N), top = (float)Math.Sqrt(Math.Max(0, 25.4f * 25.4f - x * x)), foot = Math.Max(PoolY, -top); float lv = Band(Math.Abs(i - N / 2) * 2), al = (l == 1 ? 0.80f : 0.58f) * hz * Clamp(d / 6, 0, 1); var c = white * (0.80f + 0.35f * lv);
          for (int j = 0; j < 4; j++) { float u = j / 3f, y = Lerp(top, foot, u); q[j] = ras.At(InTube(s - 2.5 * u * u, x * (1 + 0.02f * u), y), x / (l == 1 ? 15 : 10) + l * 0.37f + 3, (float)Math.Sqrt(Math.Max(0, Math.Max(0, 25.4f - y) / 46)) * 1.7f + 3 - run, c.X, c.Y, c.Z, al * (j == 0 ? 0.85f : 1)); }
          if (i > 0) for (int j = 0; j < 3; j++) ras.Quad(ref p[j], ref q[j], ref q[j + 1], ref p[j + 1], l == 1 ? spume : foam, SkyRaster.Blend); var sw = p; p = q; q = sw;
        }
      }
      for (int i = 0; i < 16; i++) { float t = (time * 0.8f + Hash(i, 3)) % 1, x = (Hash(i, 4) - 0.5f) * 32; double s = at - 5 - 8 * Hash(i, 5) - 7 * t; if (s < camS + 8) continue; Bill(InTube(s, x, PoolY + 2.5f + 8 * t), 4 + 5 * t, 3 + 5 * t, puff, white, 0.45f * (1 - t) * Math.Min(1, t * 6) * Hz(s), false, i, false); }
      float gone = (float)(flown - at); if (gone > -6 && gone < 26) for (int i = 0; i < 10; i++) { float a = i * 0.63f, t = Clamp((gone + 6) / 32, 0, 1), rr = 3 + 9 * t; Bill(pos + (Side(heading) * Cos(a) + Up * Sin(a)) * rr, 2 + 3.5f * t, 2 + 3.5f * t, puff, white, 0.7f * (1 - t), false, i, false); }      // the jet bursts through
    }
  }
}
