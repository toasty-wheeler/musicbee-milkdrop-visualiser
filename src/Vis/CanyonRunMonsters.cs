using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Round the glass: a swarm of jellyfish that beat with the music.
  // At sea: the Nautilus, leaping right across the plane's way.
  public sealed partial class CanyonRun
  {
    // ---------------- the jellyfish ----------------
    const int Jellies = 230; static readonly V3[] jellyPaint = { new V3(1.35f, 0.45f, 1.15f), new V3(0.35f, 1.15f, 1.45f), new V3(0.75f, 0.50f, 1.55f), new V3(1.45f, 0.75f, 0.40f), new V3(0.40f, 1.40f, 0.95f) };
    void DrawJellies(Zone z)
    {
      if (camS > z.Glass1 || camS + InView < z.Glass0) return; for (int i = Jellies - 1; i >= 0; i--)
      {
        // most of them in one great cloud, the rest scattered all along
        float a = Hash(i, z.Seed + 1), at = i % 4 != 0 ? 430 + 400 * (0.5f * a + 0.5f * Hash(i, z.Seed + 2)) : 30 + 1040 * a; double s = z.Glass0 + at + 6 * Sin(time * 0.2f + i); float d = (float)(s - camS); if (d < 3 || d > 430) continue; float hz = 1 - ras.Haze(d, false); if (hz < 0.05f) continue;
        float an = 6.2832f * Hash(i, z.Seed + 3), far = 38 + 74 * (float)Math.Pow(Hash(i, z.Seed + 4), 1.3), size = 2.2f + 5.5f * (float)Math.Pow(Hash(i, z.Seed + 5), 2.2), beat = Kick(0.25f * Hash(i, 7) + far / 400), wide = 1.05f - 0.32f * beat, tall = 0.80f + 0.35f * beat; Pose(s, out var o, out float h); var c = o + Side(h) * (Cos(an) * far) + Up * (Sin(an) * far * 0.75f + 4 * Sin(time * 0.35f + i * 1.3f) + 1.5f * beat); if (!ras.Sees(c, size * 5)) continue;
        var paint = Mix(jellyPaint[i % 5], TunnelTint(s), 0.2f) * (0.55f + 0.95f * beat); Bill(c, size * 2.6f, size * 2.4f, glow, paint, (0.22f + 0.35f * beat) * hz, true, 0, false); if (d > 230) continue;
        float lean = 0.35f * Sin(time * 0.3f + i), turn = i + time * 0.1f; var up = (Up + Side(h) * lean + Fwd(h) * (0.3f * Cos(time * 0.27f + i))).Norm(); var x = V3.Cross(up, Fwd(h)).Norm(); var y = V3.Cross(up, x); const int N = 9; float[] pr = jellyR, py = jellyY;
        for (int j = 0; j < 4; j++) for (int k = 0; k < N; k++)
          {
            V3 P(int jj, int kk) { float b = turn + kk * 6.2832f / N, rr = pr[jj] * size * (jj > 1 ? wide : 0.5f + 0.5f * wide) * (jj == 4 && kk % 2 == 0 ? 0.86f : 1); return c + (x * Cos(b) + y * Sin(b)) * rr + up * (py[jj] * size * tall); }
            float al = (0.13f + 0.09f * j) * (k % 3 == 0 ? 1.5f : 1) * hz; Flat(P(j, k), P(j, k + 1), P(j + 1, k + 1), P(j + 1, k), null, paint, SkyRaster.Additive | SkyRaster.TwoSided, 0, 0, 1, 1, al);
          }
        for (int k = 0; k < 6; k++) { float b = turn + k * 1.047f, rr = size * (k % 2 == 0 ? 0.75f : 0.28f) * wide, len = size * (k % 2 == 0 ? 3.6f : 2.2f) * (1.1f - 0.25f * beat); var last = c + (x * Cos(b) + y * Sin(b)) * rr; for (int j = 1; j <= 3; j++) { float t = j / 3f, w = size * 0.34f * t * Sin(time * 1.6f + i + k * 2 - t * 4); var p = c + (x * Cos(b) + y * Sin(b)) * (rr * (1 - 0.35f * t)) + x * w - up * (len * t); Streak(last, p, size * (k % 2 == 0 ? 0.035f : 0.09f), paint, 0.55f * (1.2f - t) * hz, 0.55f * (0.9f - t * 0.85f) * hz); last = p; } }
      }
    }
    static readonly float[] jellyR = { 0.02f, 0.52f, 0.86f, 1.0f, 0.93f }, jellyY = { 1.0f, 0.86f, 0.48f, 0.05f, -0.14f };

    // ---------------- the Nautilus leaps ----------------
    const float LeapLong = 112;
    void LeapAt(Zone z, out V3 o, out V3 r, out V3 u, out V3 f, out float t)
    {
      // over the plane's way just as it goes under: highest half a second before
      t = ToGo(z.Leap); int sd = z.Seed % 2 * 2 - 1; float a = t - 0.45f; Pose(z.Leap, out o, out float h); o = o + Side(h) * (sd * 27 * (t - 0.05f)) + Fwd(h) * (8 * (2 - t)); o.Y = 45 - 9.3f * a * a; float rise = Math.Max(-1.25f, Math.Min(1.25f, (float)Math.Atan2(18.6f * a, 28))); var on = (Side(h) * -sd + Fwd(h) * 0.30f).Norm(); f = on * Cos(rise) + Up * Sin(rise); var side = V3.Cross(Up, on).Norm(); var up = V3.Cross(f, side).Norm(); float roll = 0.30f * (t - 1.2f); r = side * Cos(roll) + up * Sin(roll); u = V3.Cross(f, r).Norm();
    }
    void DrawLeap(Zone z)
    {
      if (z.Leap <= 0 || z.Leap < camS - 60 || ToGo(z.Leap) > 4.2f) return; BuildSubmarine(); LeapAt(z, out var o, out var r, out var u, out var f, out _); if (o.Y < -75 || !ras.Sees(o, LeapLong * 0.7f)) return; glowPaint = SubGlow(1) * (0.8f + 0.9f * kick); DrawMesh(submarines[1], o, r, u, f, LeapLong, n => Mul(Light(n), new V3(0.74f, 1.02f, 1.20f)), 0);
      var hub = o - f * (LeapLong * 0.462f) + u * 0.3f; for (int b = 0; b < 5; b++) { float a = time * 16 + b * 1.257f; var d = r * Cos(a) + u * Sin(a); var e = r * Cos(a + 0.5f) + u * Sin(a + 0.5f); Flat(hub, hub + d * (LeapLong * 0.060f), hub + e * (LeapLong * 0.056f) - f * 1.8f, hub - f * 0.4f, null, Mul(new V3(0.95f, 0.70f, 0.26f), Light(f * -1)), SkyRaster.TwoSided); }
    }
    void LeapSpray(Zone z)
    {
      if (z.Leap <= 0 || z.Leap < camS - 20) return; LeapAt(z, out var o, out var r, out var u, out var f, out float t); if (t > 4.2f) return; var white = look.Sky * 1.08f + look.Sun * 0.5f; int sd = z.Seed % 2 * 2 - 1;
      foreach (int s in new[] { -1, 1 }) Bill(o + r * (s * LeapLong * 0.034f) + u * (LeapLong * 0.066f) + f * (LeapLong * 0.224f), 8, 8, glow, SubGlow(1), 0.7f, true);
      // where it broke the surface: a crown of water that goes up with it and falls back
      float since = 3.35f - t; Pose(z.Leap, out var c, out float h); c = c + Side(h) * (sd * 27 * 2.75f) - Fwd(h) * 5; c.Y = 0; if (since > 0) for (int i = 0; i < 46; i++)
        {
          float a = i * 2.4f, v = 17 + 30 * Hash(i, 3), q = since - 0.35f * Hash(i, 4) - (i % 3) * 0.25f, y = v * q - 12 * q * q; if (q < 0 || y < -4) continue; float al = 0.8f * Math.Min(1, q * 6) * Clamp((y + 4) / 8, 0, 1), size = 3.5f + 5.5f * q; Bill(c + (Side(h) * Cos(a) + Fwd(h) * Sin(a)) * (6 + (5 + 6 * Hash(i, 5)) * q) + Up * Math.Max(size * 1.15f, y), size, size * 1.25f, puff, white, al, false, i);
        }
      if (since > 0 && since < 3.2f) for (int i = 0; i < 12; i++) { float a = i * 0.5236f, rr = 8 + 20 * since; Bill(c + (Side(h) * Cos(a) + Fwd(h) * Sin(a)) * rr + Up * (2.6f + 1.5f * since), 6 + 5 * since, 2.6f + 1.5f * since, puff, white, 0.6f * (1 - since / 3.2f), false, i); }
      // and the sea pouring off it
      float wet = Clamp(since * 1.2f, 0, 1) * Clamp((t + 1.5f) / 1.2f, 0.4f, 1); for (int i = 0; i < 90; i++)
      {
        float q = (time * 0.95f + Hash(i, 11)) % 1, along = (Hash(i, 12) - 0.52f) * 0.86f, y; var p = o + f * (along * LeapLong) + r * ((Hash(i, 13) - 0.5f) * 0.09f * LeapLong) - u * (0.045f * LeapLong) - Up * (2 + 34 * q * q) + Side(h) * (sd * 14 * q); y = p.Y; if (y < 1 || (p - eye).Length() < 7) continue; float size = 1.3f + 3.2f * q; Bill(p, size, size * 1.9f, puff, white, 0.62f * wet * (1 - q) * Math.Min(1, q * 8), false, i * 0.7f);
      }
    }
    static int leaps; static float leapRoom = 99;
    void CheckLeap(Zone z, double was)
    {
      if (z.Leap <= 0) return; if (z.Leap > was && z.Leap <= flown) leaps++; if (Math.Abs(z.Leap - flown) > 70) return; LeapAt(z, out var o, out _, out _, out var f, out _); for (int i = -10; i <= 10; i++) { var p = o + f * (i * LeapLong * 0.05f); leapRoom = Math.Min(leapRoom, Math.Min((p - pos).Length() - 11 - 7.5f, (p - eye).Length() - 11)); }
    }
  }
}
