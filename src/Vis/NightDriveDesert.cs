using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Night Drive's vaporwave stage: a neon wireframe desert with buried relics, glass pyramids,
  // roadside neon, a sandworm and dune buggies.
  public sealed partial class NightDrive
  {
    // ================= ground =================
    // The last few seconds of bass, so the landscape can play it back as waves travelling away from the car.
    const float PulseSpeed = 130;                                                  // metres per second
    readonly float[] pulse = new float[240];                                       // 60 a second
    readonly float[,] vGlow = new float[VN, VN];
    readonly float[] bandSlow = new float[24], bandHop = new float[24];             // how far each band stands above its own recent level
    int pulseAt; float pulseTime, pulseLow;

    void UpdatePulse(float dt)
    {
      for (int k = 0; k < bandSlow.Length; k++)
      {
        bandSlow[k] += (smooth[k] - bandSlow[k]) * Math.Min(1, dt * 0.9f);
        float want = Clamp((smooth[k] - bandSlow[k]) * 4.5f, -0.6f, 1.3f); bandHop[k] += (want - bandHop[k]) * Math.Min(1, dt * (want > bandHop[k] ? 22 : 7));
      }
      float bass = (smooth[0] + smooth[1] + smooth[2] + smooth[3]) * 0.25f;
      pulseLow += (bass - pulseLow) * Math.Min(1, dt * 1.2f);                       // only what stands out above the recent level makes a wave
      float now = Clamp((bass - pulseLow) * 2.6f + 0.55f * kick * Math.Min(1, energy * 1.6f), 0, 1.1f);
      for (pulseTime += dt; pulseTime >= 1 / 60f; pulseTime -= 1 / 60f) { pulseAt = (pulseAt + 1) % pulse.Length; pulse[pulseAt] = now; }
    }
    float PulseAt(float dist)
    {
      float back = dist / PulseSpeed * 60; int k = Math.Min(pulse.Length - 2, (int)back); float t = Math.Min(1, back - k);
      float a = pulse[(pulseAt - k + pulse.Length) % pulse.Length], b = pulse[(pulseAt - k - 1 + pulse.Length) % pulse.Length];
      return (a + (b - a) * t) * Clamp(1.15f - dist / 420, 0.4f, 1);
    }

    int SandColor(float light)
    {
      if (Preset == 1) return 0;
      light = Clamp(light, 0, 1);
      return Preset == 2 ? Surface.Lerp(Surface.Rgb(84, 34, 66), Surface.Rgb(226, 138, 98), (int)(256 * light)) : Surface.Lerp(Surface.Rgb(15, 5, 36), Surface.Rgb(150, 66, 118), (int)(256 * light));
    }

    // Height of the drawn sand at a spot (local coordinates); false when it is off the drawn piece.
    bool SandAt(float x, float z, out float y)
    {
      y = 0;
      float fx = (x - vPos[0, 0].X) / VCell, fz = (z - vPos[0, 0].Z) / VCell; int gx = (int)Math.Floor(fx), gz = (int)Math.Floor(fz);
      if (!vAny || gx < 0 || gz < 0 || gx + 1 >= VN || gz + 1 >= VN || !vOn[gx, gz]) return false;
      fx -= gx; fz -= gz;
      float a = vPos[gx, gz].Y, b = vPos[gx + 1, gz].Y, c = vPos[gx + 1, gz + 1].Y, d = vPos[gx, gz + 1].Y;
      y = fx >= fz ? a + (b - a) * fx + (c - b) * fz : a + (d - a) * fz + (c - d) * fx;
      return true;
    }
    bool vAny;

    // ================= shapes =================
    // Box in any orientation, from corner offsets along r, u and f.
    void Slab(V3 c, V3 r, V3 u, V3 f, float x0, float x1, float y0, float y1, float z0, float z1, int col, int o, bool lit = true)
    {
      V3 P(float x, float y, float z) => c + r * x + u * y + f * z;
      V3 a = P(x0, y0, z0), b = P(x1, y0, z0), d = P(x1, y0, z1), e = P(x0, y0, z1), a2 = P(x0, y1, z0), b2 = P(x1, y1, z0), d2 = P(x1, y1, z1), e2 = P(x0, y1, z1);
      Quad(a, b, b2, a2, col, o, lit); Quad(b, d, d2, b2, col, o, lit); Quad(d, e, e2, d2, col, o, lit); Quad(e, a, a2, e2, col, o, lit); Quad(a2, b2, d2, e2, col, o, lit); Quad(a, b, d, e, col, o, lit);
    }

    void Tube(V3 a, V3 b, float r0, float r1, int n, int col, int ring, int edge)
    {
      var t = (b - a).Norm(); var s = V3.Cross(t, Math.Abs(t.Y) > 0.9f ? new V3(1, 0, 0) : Up).Norm(); var w = V3.Cross(s, t);
      for (int k = 0; k < n; k++)
      {
        double p = k * Math.PI * 2 / n, q2 = (k + 1) * Math.PI * 2 / n;
        V3 d0 = s * (float)Math.Cos(p) + w * (float)Math.Sin(p), d1 = s * (float)Math.Cos(q2) + w * (float)Math.Sin(q2);
        Quad(a + d0 * r0, a + d1 * r0, b + d1 * r1, b + d0 * r1, col, 0);
        if (ring != 0) r3.Line(b + d0 * r1, b + d1 * r1, ring);
        if (edge != 0) r3.Line(a + d0 * r0, b + d0 * r1, edge);
        q[0] = b; q[1] = b + d0 * r1; q[2] = b + d1 * r1; r3.Poly(q, 3, col, 0, true, false);
      }
    }

    // ================= things by the road =================
    static int DesertSlot(long i)                                                  // 0 nothing, 1 relic, 2 gas station, 3 motel
    {
      long j = LocalSeg(i); uint z = ZoneHash(Zone(i));
      if (j == 238) return (z & 64) != 0 ? 2 : 3;
      if (j == 505) return (z & 64) != 0 ? 3 : 2;
      return j > 60 && j < 590 && j % 52 == 14 && Math.Abs(j - 238) > 24 && Math.Abs(j - 505) > 24 ? 1 : 0;
    }

    void DesertRoadside(long i, V3 pa, V3 ra, V3 f)
    {
      int slot = DesertSlot(i); if (slot == 0) return;
      uint h = Hash((uint)i * 4099u + 9u); int sd = (h & 1) == 0 ? -1 : 1;
      float lat = slot == 1 ? 17 + (h >> 4) % 7 : 21;
      var c = pa + ra * (sd * lat) - Up * 0.6f;
      if (NearDeck(c.X + originX, c.Z + originZ, 9)) return;
      // turned a little towards the road, so you see its front as you come up to it
      var face = (f * -1 - ra * (sd * 0.55f)).Norm(); var right = V3.Cross(Up, face).Norm();
      if (slot == 2) GasStation(c, ra * -sd, f, h);
      else if (slot == 3) Motel(c, ra * -sd, f, h);
      else switch ((h >> 8) % 4)
      {
        case 0: Columns(c, right, face, h); break;
        case 1: Cassette(c, right, face); break;
        case 2: OldComputer(c, right, face); break;
        default: StatueHand(c, right, face); break;
      }
    }

    int Marble => Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(236, 205, 196) : Surface.Rgb(196, 176, 214);

    void Columns(V3 c, V3 r, V3 f, uint h)
    {
      int m = Marble, o = Neon(0.5f, 0.7f), dim = Surface.Scale(o, 110);
      void Standing(V3 at, V3 lean, float hgt, bool cap)
      {
        var up = (Up + lean).Norm();
        Tube(at - up * 2, at + up * hgt, 1.15f, 0.95f, 8, m, o, dim);
        if (!cap) return;
        Tube(at + up * hgt, at + up * (hgt + 0.7f), 0.95f, 1.5f, 8, m, o, 0);
        var s = V3.Cross(up, f).Norm(); Slab(at + up * (hgt + 0.7f), s, up, V3.Cross(s, up), -1.7f, 1.7f, 0, 0.6f, -1.7f, 1.7f, m, o);
      }
      Standing(c - r * 4.5f, r * 0.05f, 9.5f, true);
      Standing(c, r * -0.13f + f * 0.06f, 5.2f + (h >> 12) % 3, false);
      Standing(c + r * 5f + f * -3f, r * 0.22f, 8f, true);
      // one toppled over, sinking into the sand
      var a = c + f * 5f - r * 3f; Tube(a - Up * 0.2f, a + r * 7f + Up * 0.7f, 1.1f, 1.0f, 8, m, o, dim);
    }

    void Cassette(V3 c, V3 r, V3 f)
    {
      // leaning back with its lower third in the sand
      var u = (Up * 0.93f - f * 0.3f + r * 0.16f).Norm(); var rr = V3.Cross(u, f).Norm() * -1; if (V3.Dot(rr, r) < 0) rr = rr * -1; var ff = V3.Cross(rr, u).Norm(); if (V3.Dot(ff, f) < 0) ff = ff * -1;
      int o = Neon(0.85f), shell = Preset == 1 ? 0 : Surface.Rgb(52, 44, 84), dark = Preset == 1 ? 0 : Surface.Rgb(14, 10, 26);
      Slab(c, rr, u, ff, -5.4f, 5.4f, -2.2f, 5.0f, -0.65f, 0.65f, shell, o);
      V3 P(float x, float y, float z = 0.68f) => c + rr * x + u * y + ff * z;
      void Plate(float x0, float x1, float y0, float y1, float z, int col) => Quad(P(x0, y0, z), P(x1, y0, z), P(x1, y1, z), P(x0, y1, z), col, 0, false, true);
      Plate(-4.7f, 4.7f, 0.1f, 4.5f, 0.68f, Preset == 1 ? 0 : Surface.Rgb(226, 214, 232));
      Plate(-4.7f, 4.7f, 3.5f, 3.75f, 0.70f, Neon(0.9f)); Plate(-4.7f, 4.7f, 3.15f, 3.4f, 0.70f, Neon(0.98f)); Plate(-4.7f, 4.7f, 2.8f, 3.05f, 0.70f, Neon(0.06f));
      Plate(-3.3f, 3.3f, 0.6f, 2.5f, 0.70f, dark == 0 ? Surface.Rgb(6, 4, 10) : dark);
      foreach (float x in new[] { -2.1f, 2.1f })                                  // reels turn with the music
        for (int k = 0; k < 6; k++)
        {
          double a = k * Math.PI / 3 - cityTime * 2.2, b = a + Math.PI / 3; float cs = (float)Math.Cos(a), sn = (float)Math.Sin(a);
          r3.Line(P(x + 0.85f * cs, 1.55f + 0.85f * sn, 0.75f), P(x + 0.85f * (float)Math.Cos(b), 1.55f + 0.85f * (float)Math.Sin(b), 0.75f), Surface.Rgb(230, 230, 240));
          r3.Line(P(x + 0.85f * cs, 1.55f + 0.85f * sn, 0.75f), P(x + 0.4f * cs, 1.55f + 0.4f * sn, 0.75f), Surface.Rgb(230, 230, 240));
        }
    }

    void OldComputer(V3 c, V3 r, V3 f)
    {
      var u = (Up + r * 0.2f - f * 0.12f).Norm(); var rr = V3.Cross(f, u).Norm(); if (V3.Dot(rr, r) < 0) rr = rr * -1; var ff = V3.Cross(rr, u).Norm(); if (V3.Dot(ff, f) < 0) ff = ff * -1;
      int o = Neon(0.45f, 0.6f), beige = Preset == 1 ? 0 : Surface.Rgb(196, 184, 172), shade = Preset == 1 ? 0 : Surface.Rgb(150, 138, 132);
      Slab(c, rr, u, ff, -4.2f, 4.2f, -2.5f, 0.9f, -3.6f, 2.6f, shade, o);         // the case, mostly under the sand
      Slab(c, rr, u, ff, -3.4f, 3.4f, 1.1f, 6.6f, -2.4f, 2.2f, beige, o);          // the screen
      Slab(c, rr, u, ff, -2.4f, 2.4f, 1.8f, 5.8f, -4.0f, -2.4f, shade, o);
      V3 P(float x, float y, float z) => c + rr * x + u * y + ff * z;
      void Plate(float x0, float x1, float y0, float y1, float z, int col) => Quad(P(x0, y0, z), P(x1, y0, z), P(x1, y1, z), P(x0, y1, z), col, 0, false, true);
      Plate(-2.8f, 2.8f, 1.9f, 6.1f, 2.23f, Surface.Rgb(8, 20, 34));
      for (int k = 0; k < 9; k++)                                                  // still running, showing the spectrum
      {
        float v = 0.25f + 3.4f * Clamp(smooth[k * bands.Length / 9], 0, 1); Plate(-2.55f + k * 0.58f, -2.13f + k * 0.58f, 2.1f, 2.1f + v, 2.27f, Neon(0.4f + 0.03f * k));
      }
      Plate(1.2f, 3.6f, 0.25f, 0.5f, 2.64f, Surface.Rgb(24, 20, 28)); Plate(-3.6f, -3.2f, 0.3f, 0.6f, 2.64f, Surface.Rgb(90, 255, 120));
      var k0 = c + f * 6.4f + r * 1.2f; Slab(k0, (r + f * 0.3f).Norm(), (Up + f * 0.25f).Norm(), (f - r * 0.3f - Up * 0.25f).Norm(), -3.2f, 3.2f, -0.6f, 0.55f, -1.2f, 1.2f, beige, o);
    }

    void StatueHand(V3 c, V3 r, V3 f)
    {
      int m = Marble, o = Neon(0.5f, 0.45f);
      var u = (Up + r * 0.16f - f * 0.1f).Norm(); var rr = V3.Cross(f, u).Norm(); if (V3.Dot(rr, r) < 0) rr = rr * -1; var ff = V3.Cross(rr, u).Norm(); if (V3.Dot(ff, f) < 0) ff = ff * -1;
      V3 P(float x, float y, float z) => c + rr * x + u * y + ff * z;
      Tube(P(0, -2, 0), P(0, 1.4f, 0), 1.7f, 1.45f, 8, m, o, 0);                   // wrist
      Slab(c, rr, u, ff, -2.1f, 2.1f, 1.2f, 5.2f, -0.75f, 0.75f, m, o);
      float[] len = { 3.0f, 3.9f, 4.2f, 3.6f }, curl = { 1.5f, 0.7f, 0.35f, 0.5f };
      for (int k = 0; k < 4; k++)                                                  // fingers, reaching for the sky
      {
        float x = 1.65f - 1.1f * k, spread = (1.5f - k) * 0.16f;
        V3 a = P(x, 5.0f, 0), b = P(x + spread * 1.5f, 5.0f + len[k] * 0.45f, 0.25f * curl[k]), d = P(x + spread * 2.4f, 5.0f + len[k] * 0.78f, 0.9f * curl[k]), e = P(x + spread * 3f, 5.0f + len[k], 1.8f * curl[k]);
        Tube(a, b, 0.52f, 0.5f, 6, m, 0, o); Tube(b, d, 0.5f, 0.44f, 6, m, o, 0); Tube(d, e, 0.44f, 0.3f, 6, m, o, 0);
      }
      V3 t0 = P(-1.9f, 2.2f, 0.2f), t1 = P(-3.3f, 3.7f, 0.7f), t2 = P(-3.7f, 5.3f, 1.1f);
      Tube(t0, t1, 0.75f, 0.6f, 6, m, 0, o); Tube(t1, t2, 0.6f, 0.36f, 6, m, o, 0);
    }

    // ---- neon lettering made of strokes; each letter sits in a 1 x 1.6 box ----
    static readonly Dictionary<char, float[]> Strokes = new Dictionary<char, float[]>
    {
      ['G'] = new[] { 1f, 1.4f, .7f, 1.6f, .7f, 1.6f, 0, 1.6f, 0, 1.6f, 0, 0, 0, 0, 1, 0, 1, 0, 1, .8f, 1, .8f, .5f, .8f },
      ['A'] = new[] { 0f, 0, .5f, 1.6f, .5f, 1.6f, 1, 0, .2f, .6f, .8f, .6f },
      ['S'] = new[] { 1f, 1.6f, 0, 1.6f, 0, 1.6f, 0, .85f, 0, .85f, 1, .75f, 1, .75f, 1, 0, 1, 0, 0, 0 },
      ['M'] = new[] { 0f, 0, 0, 1.6f, 0, 1.6f, .5f, .8f, .5f, .8f, 1, 1.6f, 1, 1.6f, 1, 0 },
      ['O'] = new[] { 0f, 0, 0, 1.6f, 0, 1.6f, 1, 1.6f, 1, 1.6f, 1, 0, 1, 0, 0, 0 },
      ['T'] = new[] { 0f, 1.6f, 1, 1.6f, .5f, 1.6f, .5f, 0 },
      ['E'] = new[] { 1f, 1.6f, 0, 1.6f, 0, 1.6f, 0, 0, 0, 0, 1, 0, 0, .8f, .75f, .8f },
      ['L'] = new[] { 0f, 1.6f, 0, 0, 0, 0, 1, 0 },
      ['2'] = new[] { 0f, 1.6f, 1, 1.6f, 1, 1.6f, 1, .85f, 1, .85f, 0, .75f, 0, .75f, 0, 0, 0, 0, 1, 0 },
      ['4'] = new[] { 0f, 1.6f, 0, .7f, 0, .7f, 1, .7f, .8f, 1.6f, .8f, 0 },
      ['H'] = new[] { 0f, 0, 0, 1.6f, 1, 0, 1, 1.6f, 0, .8f, 1, .8f },
    };

    // One letter is loose and flickers.
    void NeonText(string s, V3 bottomLeft, V3 r, float size, int col, uint seed)
    {
      int bad = (int)(seed % (uint)s.Length); uint tick = Hash(seed + (uint)(cityTime * 14));
      for (int k = 0; k < s.Length; k++)
      {
        if (!Strokes.TryGetValue(s[k], out var st)) continue;
        int c = k == bad && tick % 3 == 0 ? Surface.Scale(col, 50) : col; var o = bottomLeft + r * (k * size * 1.45f); float t = size * 0.07f;
        for (int e = 0; e + 3 < st.Length; e += 4)
        {
          V3 a = o + r * (st[e] * size) + Up * (st[e + 1] * size), b = o + r * (st[e + 2] * size) + Up * (st[e + 3] * size);
          var n = V3.Cross((b - a).Norm(), V3.Cross(r, Up)).Norm() * t; var ext = (b - a).Norm() * t;
          Quad(a - n - ext, a + n - ext, b + n + ext, b - n + ext, c, 0, false, true);
        }
      }
    }

    // "road" points from the building to the road, f along it.
    void GasStation(V3 c, V3 road, V3 f, uint h)
    {
      int o = Neon(0.9f), wall = Preset == 1 ? 0 : Surface.Rgb(84, 74, 120), white = Preset == 1 ? 0 : Surface.Rgb(206, 200, 224), glow = Preset == 1 ? Neon(0.12f, 0.8f) : Surface.Rgb(255, 214, 150);
      // shop at the back
      var s = c - road * 4.5f; Slab(s, f, Up, road, -5f, 5f, -1, 3.4f, -2.6f, 2.6f, wall, o);
      Quad(s + road * 2.64f + f * -4.2f + Up * 0.7f, s + road * 2.64f + f * 1.8f + Up * 0.7f, s + road * 2.64f + f * 1.8f + Up * 2.6f, s + road * 2.64f + f * -4.2f + Up * 2.6f, glow, 0, false, true);
      Quad(s - f * 5.04f + road * -1.6f + Up * 0.9f, s - f * 5.04f + road * 1.6f + Up * 0.9f, s - f * 5.04f + road * 1.6f + Up * 2.5f, s - f * 5.04f + road * -1.6f + Up * 2.5f, glow, 0, false, true);
      // canopy with lights underneath, two pumps
      var p = c + road * 3.6f;
      foreach (int e in new[] { -1, 1 })
      {
        Slab(p + f * (e * 4f), f, Up, road, -0.25f, 0.25f, -1, 4.8f, -0.25f, 0.25f, white, 0);
        Slab(p + f * (e * 2f), f, Up, road, -0.55f, 0.55f, -0.5f, 1.9f, -0.35f, 0.35f, Preset == 1 ? 0 : Surface.Rgb(200, 50, 80), Neon(0.95f, 0.8f));
        Quad(p + f * (e * 2f - 0.4f) + road * 0.37f + Up * 1.1f, p + f * (e * 2f + 0.4f) + road * 0.37f + Up * 1.1f, p + f * (e * 2f + 0.4f) + road * 0.37f + Up * 1.7f, p + f * (e * 2f - 0.4f) + road * 0.37f + Up * 1.7f, glow, 0, false, true);
      }
      Slab(p, f, Up, road, -6.5f, 6.5f, 4.8f, 5.6f, -3.4f, 3.4f, white, o);
      Quad(p - f * 5.5f - road * 2.4f + Up * 4.77f, p + f * 5.5f - road * 2.4f + Up * 4.77f, p + f * 5.5f + road * 2.4f + Up * 4.77f, p - f * 5.5f + road * 2.4f + Up * 4.77f, Surface.Scale(glow, 215), 0, false, true);
      r3.LightFan(p + Up * 0.12f, f, road, 8.5f, 5.5f, Surface.Rgb(110, 84, 60), 14);
      // tall sign facing the traffic
      var post = c - f * 9f + road * 4.5f; Slab(post, road, Up, f, -0.2f, 0.2f, -1, 9.5f, -0.2f, 0.2f, white, 0);
      var rt = V3.Cross(Up, f).Norm(); Slab(post + Up * 9.5f, rt, Up, f, -3.1f, 3.1f, 0, 4f, -0.25f, 0.25f, Preset == 1 ? 0 : Surface.Rgb(24, 14, 44), o);
      NeonText("GAS", post + Up * 10.4f - rt * 2.55f - f * 0.32f, rt, 1.35f, Neon(0.95f), h);
    }

    void Motel(V3 c, V3 road, V3 f, uint h)
    {
      int o = Neon(0.55f), wall = Preset == 1 ? 0 : Surface.Rgb(96, 66, 112), roof = Preset == 1 ? 0 : Surface.Rgb(60, 40, 90), door = Preset == 1 ? 0 : Surface.Rgb(40, 150, 160), glow = Preset == 1 ? Neon(0.12f, 0.8f) : Surface.Rgb(255, 206, 140);
      var s = c - road * 2f + f * 3f;
      Slab(s, f, Up, road, -12f, 12f, -1, 3.3f, -3f, 2.2f, wall, 0); Slab(s, f, Up, road, -12.5f, 12.5f, 3.3f, 3.8f, -3.3f, 4f, roof, o);
      for (int k = 0; k < 6; k++)
      {
        float x = -10.4f + k * 4f; var w = s + road * 2.25f;
        Quad(w + f * x, w + f * (x + 1.1f), w + f * (x + 1.1f) + Up * 2.4f, w + f * x + Up * 2.4f, door, Preset == 1 ? o : 0);
        if ((h >> (k + 10) & 3) != 0) Quad(w + f * (x + 1.6f) + Up * 0.9f, w + f * (x + 3.1f) + Up * 0.9f, w + f * (x + 3.1f) + Up * 2.2f, w + f * (x + 1.6f) + Up * 2.2f, glow, 0, false, true);
        r3.Line(w + road * 1.6f + f * (x - 0.8f), w + road * 1.6f + f * (x - 0.8f) + Up * 3.3f, Surface.Scale(o, 150));
      }
      r3.LightFan(s + road * 4f + Up * 0.12f, f, road, 12f, 3.5f, Surface.Rgb(80, 60, 50), 14);
      StreetCar(s + road * 5.4f + f * 5f + Up * 0.1f, road * -1, h);
      var post = c - f * 13f + road * 6f; var rt = V3.Cross(Up, f).Norm();
      foreach (int e in new[] { -1, 1 }) Slab(post + rt * (e * 1.6f), rt, Up, f, -0.15f, 0.15f, -1, 6f, -0.15f, 0.15f, roof, 0);
      Slab(post + Up * 6f, rt, Up, f, -4.4f, 4.4f, 0, 5.6f, -0.25f, 0.25f, Preset == 1 ? 0 : Surface.Rgb(20, 12, 40), o);
      NeonText("MOTEL", post + Up * 8.5f - rt * 3.75f - f * 0.32f, rt, 1.1f, Neon(0.9f), h); NeonText("24H", post + Up * 6.7f - rt * 1.4f - f * 0.32f, rt, 0.7f, Neon(0.5f), h + 7);
    }

    // ================= glass pyramids =================
    sealed class Pyramid { public long I; public double X, Z; public float Y, Half, H, Turn; }
    readonly List<Pyramid> pyramids = new List<Pyramid>();
    long pyramidNext;
    float pyramidBeam;

    void UpdatePyramids(float dt, bool drop)
    {
      pyramidBeam = drop ? 1 : Math.Max(0, pyramidBeam - dt * 0.45f);
      long car = (long)(carS / Step), last = (long)((carS + ViewDist * 1.9f) / Step);
      pyramids.RemoveAll(p => p.I < car - 90);
      if (pyramidNext < car - 60) pyramidNext = car - 60;
      for (; pyramidNext <= last; pyramidNext++)
      {
        long i = pyramidNext;
        if (SceneryBiome(i) != Vapor) { if (Biome(i) == Vapor) break; continue; }   // wait until the car is in the tunnel leading there
        if (i % 60 != 30 || LocalSeg(i) < 60 || LocalSeg(i) > 600) continue;
        uint h = Hash((uint)i * 271u + 1u); var s = At(i);
        for (int side = -1; side <= 1; side += 2)
        {
          float half = 20 + (h >> 6) % 14, lat = side * (half + 62 + (h >> 11) % 35); var r = Right(s.Heading);
          double x = s.X + r.X * lat, z = s.Z + r.Z * lat; bool ok = !NearDeck(x, z, half + 6);
          for (long k = firstIndex; k <= i + 310 && ok; k += 2)    // the road curls back on itself: check all of it that can be seen while this one stands
          { var p = At(k); double dx = p.X - x, dz = p.Z - z, need = half * 1.42 + 24; if (dx * dx + dz * dz < need * need) ok = false; }
          foreach (var p in pyramids) if (Math.Abs(p.X - x) < p.Half + half + 20 && Math.Abs(p.Z - z) < p.Half + half + 20) ok = false;
          if (!ok) continue;
          pyramids.Add(new Pyramid { I = i, X = x, Z = z, Y = s.Y - 3, Half = half, H = half * 1.35f, Turn = (h >> 17) % 100 / 64f }); break;
        }
      }
    }

    void DrawPyramids()
    {
      float fs = r3.FogStart, fe = r3.FogEnd; r3.FogStart = ViewDist * 0.6f; r3.FogEnd = ViewDist * 2.1f;
      foreach (var p in pyramids)
      {
        var c = new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ)); V3 r = Right(p.Turn), f = Fwd(p.Turn), tip = c + Up * p.H;
        float far = (float)Math.Sqrt((c.X - camPosW.X) * (c.X - camPosW.X) + (c.Z - camPosW.Z) * (c.Z - camPosW.Z)), haze = 1 - Clamp((far - r3.FogStart) / (r3.FogEnd - r3.FogStart), 0, 1);
        int edge = Neon(0.5f, (0.45f + 0.55f * kick) * (0.25f + 0.75f * haze)), inner = Surface.Scale(edge, 80);
        V3 K(int k, float t) { var b = k % 4 == 0 ? r * -1 - f : k % 4 == 1 ? r - f : k % 4 == 2 ? r + f : f - r; return c + b * (p.Half * (1 - t)) + Up * (p.H * t); }
        for (int k = 0; k < 4; k++)
        {
          for (int e = 0; e < 5; e++)                                             // glass: lighter and more violet towards the tip
          {
            int g = Preset == 1 ? 0 : Surface.Lerp(Surface.Rgb(20, 14, 58), k % 2 == 0 ? Surface.Rgb(70, 110, 190) : Surface.Rgb(120, 60, 170), (int)(256 * (0.12f + 0.16f * e)));
            Quad(K(k, e / 5f), K(k + 1, e / 5f), K(k + 1, (e + 1) / 5f), K(k, (e + 1) / 5f), g, 0, true);
            if (e > 0) r3.Line(K(k, e / 5f), K(k + 1, e / 5f), inner);
          }
          r3.Line(K(k, 0), tip, edge); r3.Line(K(k, 0), K(k + 1, 0), inner); r3.Line((K(k, 0) + K(k + 1, 0)) * 0.5f, tip, inner);
        }
        if (pyramidBeam > 0.02f)                                                  // a drop in the music fires the beam
        {
          int bc = Surface.Scale(Neon(0.5f), (int)(200 * pyramidBeam * (0.3f + 0.7f * haze)));
          for (int k = -3; k <= 3; k++) r3.Line(tip + r * (k * 0.22f), tip + r * (k * 0.5f) + Up * 170, Surface.Scale(bc, 256 / (1 + Math.Abs(k))));
          if (r3.ProjectVisible(tip + Up * 0.5f, out float x, out float y)) r3Surface.Glow(x, y, Dot * (8 + 10 * pyramidBeam), bc);
        }
      }
      r3.FogStart = fs; r3.FogEnd = fe;
    }

    // ================= sandworm =================
    const float WormEvery = 150f;                                                 // seconds between worms: this up to twice this
    static readonly bool manyWorms = Environment.GetEnvironmentVariable("ND_WORM") == "1";   // test hook
    const float WormTime = 5.2f, WormBody = 0.95f;
    const int WormRings = 26, WormSides = 8;
    sealed class Worm { public double X, Z; public float Y, Span, High, T; public V3 Dir; public bool Out, In; }
    sealed class Dust { public double X, Z; public float Y, Age, Big; public uint Seed; }
    Worm worm; float wormCool = manyWorms ? 3f : 60f;
    readonly List<Dust> dusts = new List<Dust>();
    readonly V3[,] wormRing = new V3[WormRings, WormSides];

    void UpdateWorm(float dt, AudioData a)
    {
      wormCool -= dt;
      for (int k = dusts.Count - 1; k >= 0; k--) { dusts[k].Age += dt; if (dusts[k].Age > 2.4f) dusts.RemoveAt(k); }
      if (worm == null && wormCool <= 0 && a.Beat && Biome((long)(carS / Step)) == Vapor)
      {
        double at = carS + 72 + speedNow * WormTime * 0.5;                        // at the top of its leap about 70 m ahead; the car drives under the tail
        long i = (long)(at / Step); bool ok = true;
        for (long k = i - 9; k <= i + 9 && ok; k++) if (SceneryBiome(k) != Vapor || NearTunnel(k) || decks.ContainsKey(k)) ok = false;
        if (ok)
        {
          Pose(at, out V3 p, out float hd); int sd = rnd.Next(2) == 0 ? -1 : 1; var r = Right(hd); V3 mid, dir; float span, high;
          if (rnd.Next(5) < 3) { mid = p; dir = (r * sd + Fwd(hd) * 0.25f).Norm(); span = 42; high = 33; }                       // right over the road
          else { mid = p + r * (sd * 48f); dir = (Fwd(hd) * -1 + r * (sd * 0.35f)).Norm(); span = 38; high = 30; }             // along the dunes beside it
          // only where the driver will be looking when it is at the top of its leap
          Pose(carS + speedNow * WormTime * 0.5, out V3 eye, out float eh); var see = mid - eye; see.Y = 0;
          if (V3.Dot(see.Norm(), Fwd(eh)) < 0.86f) { wormCool = 0.3f; return; }
          worm = new Worm { X = mid.X + originX, Z = mid.Z + originZ, Y = p.Y, Dir = dir, Span = span, High = high }; wormCool = manyWorms ? 7f : WormEvery * (1 + (float)rnd.NextDouble());
        }
        else wormCool = 0.4f;
      }
      if (worm != null)
      {
        worm.T += dt; float head = WormHead(worm);
        if (!worm.Out && head > -0.12f) { worm.Out = true; AddDust(worm.X - worm.Dir.X * worm.Span, worm.Z - worm.Dir.Z * worm.Span, worm.Y, 1.2f); }
        if (!worm.In && head > 1f) { worm.In = true; AddDust(worm.X + worm.Dir.X * worm.Span, worm.Z + worm.Dir.Z * worm.Span, worm.Y, 1.6f); }
        if (worm.T > WormTime) worm = null;
      }
    }

    static float WormHead(Worm w) => -0.2f + (1.3f + WormBody) * (w.T / WormTime);
    void AddDust(double x, double z, float y, float big) => dusts.Add(new Dust { X = x, Z = z, Y = y, Big = big, Seed = (uint)rnd.Next() });

    V3 WormAt(Worm w, V3 mid, float q)                                             // q 0..1 is the part above the sand
    {
      float wave = 1.6f * (float)Math.Sin(q * 9 - cityTime * 3); var side = new V3(-w.Dir.Z, 0, w.Dir.X);
      return mid + w.Dir * ((q * 2 - 1) * w.Span) + side * wave + Up * (w.High * 4 * q * (1 - q));
    }

    void DrawWorm()
    {
      foreach (var d in dusts) DrawDust(d);
      if (worm == null) return;
      var w = worm; var mid = new V3((float)(w.X - originX), w.Y - 1, (float)(w.Z - originZ)); float head = WormHead(w);
      bool wire = Preset == 1; int rim = Neon(0.42f, 0.75f + 0.25f * kick);
      int back = wire ? 0 : Preset == 2 ? Surface.Rgb(150, 74, 84) : Surface.Rgb(92, 48, 128), belly = wire ? 0 : Preset == 2 ? Surface.Rgb(238, 182, 150) : Surface.Rgb(196, 128, 190);
      V3 headAt = default(V3), headDir = default(V3), hs = default(V3), hw = default(V3);
      for (int k = 0; k < WormRings; k++)
      {
        float t = k / (float)(WormRings - 1), q0 = head - WormBody * t; var p = WormAt(w, mid, q0); var tan = (WormAt(w, mid, q0 + 0.01f) - WormAt(w, mid, q0 - 0.01f)).Norm();
        var s = V3.Cross(tan, Up).Norm(); var u = V3.Cross(s, tan).Norm();
        float rad = 4.8f * (t < 0.06f ? 0.88f : 1) * (float)Math.Sqrt(Math.Max(0.02f, 1 - t * t * 0.96f)) * (1 + 0.05f * (float)Math.Sin(k * 1.9 - cityTime * 7));
        if (k == 0) { headAt = p; headDir = tan; hs = s; hw = u; }
        for (int e = 0; e < WormSides; e++) { double an = (e + 0.5) * Math.PI * 2 / WormSides; wormRing[k, e] = p + s * (rad * (float)Math.Cos(an)) + u * (rad * (float)Math.Sin(an)); }
      }
      for (int k = 0; k + 1 < WormRings; k++)
        for (int e = 0; e < WormSides; e++)
        {
          int e2 = (e + 1) % WormSides; int col = e >= WormSides / 2 ? belly : back;
          if (!wire && k % 2 == 1) col = Surface.Scale(col, 205);                   // armour plates
          Quad(wormRing[k, e], wormRing[k, e2], wormRing[k + 1, e2], wormRing[k + 1, e], col, 0);
          if (k % 2 == 0) r3.Line(wormRing[k, e], wormRing[k, e2], rim);
          if (k % 2 == 0 && e == 1 && k > 1 && k < WormRings - 6)                   // spines down the back
          {
            q[0] = wormRing[k, 1]; q[1] = wormRing[k, 2]; q[2] = (wormRing[k, 1] + wormRing[k, 2]) * 0.5f + ((wormRing[k, 1] + wormRing[k, 2]) * 0.5f - (wormRing[k, 5] + wormRing[k, 6]) * 0.5f).Norm() * 2f - headDir * 0; r3.Poly(q, 3, back, rim, true, false);
          }
        }
      // the mouth: a glowing throat, a ring of teeth, three jaws that open at the top of the arc
      float open = 0.35f + 0.65f * Clamp(1 - Math.Abs(head - 0.55f) * 1.6f, 0, 1);
      var throat = headAt + headDir * 0.2f;
      for (int e = 0; e < WormSides; e++)
      {
        int e2 = (e + 1) % WormSides; V3 a = wormRing[0, e], b = wormRing[0, e2], c = (a + b) * 0.5f;
        q[0] = throat; q[1] = a; q[2] = b; r3.Poly(q, 3, Surface.Scale(Neon(0.95f), 120), 0, false, true);
        q[0] = a + (throat - a) * 0.05f; q[1] = b + (throat - b) * 0.05f; q[2] = c + (throat - c) * 0.5f + headDir * 1.1f; r3.Poly(q, 3, Surface.Rgb(250, 240, 225), 0, false, true);
      }
      for (int j = 0; j < 3; j++)
      {
        double an = Math.PI / 2 + j * Math.PI * 2 / 3; V3 D(double x) => hs * (float)Math.Cos(x) + hw * (float)Math.Sin(x);
        V3 m0 = headAt + D(an - 0.85) * 4.3f, m1 = headAt + D(an + 0.85) * 4.3f, tipJ = headAt + D(an) * (1.5f + 5.6f * open) + headDir * (7.2f - 3f * open), kn = headAt + D(an) * (4.5f + 1.7f * open) + headDir * 2.9f;
        q[0] = m0; q[1] = kn; q[2] = tipJ; r3.Poly(q, 3, back, rim, true, false); q[0] = kn; q[1] = m1; q[2] = tipJ; r3.Poly(q, 3, back, rim, true, false);
        q[0] = m0; q[1] = m1; q[2] = kn; r3.Poly(q, 3, back, 0, true, false);
      }
      if (r3.ProjectVisible(throat + headDir * 1.6f, out float gx, out float gy) && r3.Project(throat, out _, out _, out float gz)) r3Surface.Glow(gx, gy, Dot * Clamp(900f / gz, 4, 40), Surface.Scale(Neon(0.95f), 120));
    }

    // Sand thrown up where the worm breaks through: a spreading crown and falling clods.
    void DrawDust(Dust d)
    {
      var c = new V3((float)(d.X - originX), d.Y - 0.8f, (float)(d.Z - originZ)); if (SandAt(c.X, c.Z, out float gy)) c.Y = gy - 0.2f;
      float u = d.Age / 2.4f, grow = 1 - (1 - u) * (1 - u); int o = Preset == 1 ? Neon(0.1f, 1 - u) : 0;
      const int N = 13;
      for (int k = 0; k < N; k++)
      {
        uint h = Hash(d.Seed + (uint)k * 17u); double a = (k + Hash01(h)) * Math.PI * 2 / N; var dir = new V3((float)Math.Cos(a), 0, (float)Math.Sin(a)); var side = new V3(-dir.Z, 0, dir.X);
        float up = d.Big * (6f + 7f * Hash01(h + 1)) * (float)Math.Sin(Math.PI * Math.Min(1, Math.Sqrt(u) * 1.02)), rad = d.Big * (3f + 7f * grow);
        V3 b = c + dir * rad; float wd = d.Big * 2.2f;
        q[0] = b - side * wd; q[1] = b + side * wd; q[2] = b + dir * (2.5f + 3 * grow) + Up * up; r3.Poly(q, 3, SandColor(0.75f - 0.3f * (k % 3) / 2f), o, false, false);
        // clods on their own arcs
        float v = d.Big * (9 + 9 * Hash01(h + 2)), y = v * d.Age - 11f * d.Age * d.Age; if (y < 0) continue;
        V3 p = c + dir * (d.Age * (5 + 7 * Hash01(h + 3))) + Up * y; float s = 0.45f * d.Big;
        q[0] = p - side * s; q[1] = p + Up * s; q[2] = p + side * s; q[3] = p - Up * s; r3.Poly(q, 4, SandColor(0.9f), o, false, false);
      }
    }

    // ================= dune buggies =================
    sealed class Buggy { public double S; public float Lat, LatV, Y, Vy, Off, T, Pitch, Heading, PufT, Weave; public int Side, Hue; public bool Set, Leave; public double PX, PZ; }
    struct Puff2 { public double X, Z; public float Y, Age, Size; }
    readonly List<Buggy> buggies = new List<Buggy>();
    readonly List<Puff2> sandPuffs = new List<Puff2>();
    float buggyTimer = 5f;

    void UpdateBuggies(float dt)
    {
      buggyTimer -= dt;
      long car = (long)(carS / Step);
      if (buggies.Count == 0 && buggyTimer <= 0 && Biome(car) == Vapor)
      {
        bool ok = true; for (long k = car; k < car + 220 && ok; k += 6) if (SceneryBiome(k) != Vapor || NearTunnel(k)) ok = false;
        if (ok)
        {
          int sd = rnd.Next(2) == 0 ? -1 : 1, n = 2 + rnd.Next(2);
          for (int k = 0; k < n; k++) buggies.Add(new Buggy { S = carS + 190 + 14 * k, Off = 24 + 12 * k, Side = sd, Lat = 33 + 7 * (k % 2) + 3 * k, Hue = k, Weave = 6 * (float)rnd.NextDouble(), T = -0.8f * k });
          buggyTimer = 18 + 10 * (float)rnd.NextDouble();
        }
        else buggyTimer = 1;
      }
      for (int k = buggies.Count - 1; k >= 0; k--)
      {
        var b = buggies[k]; b.T += dt;
        long seg = (long)(b.S / Step);
        if (b.T > 11 || SceneryBiome(seg + 35) != Vapor || NearTunnel(seg + 35)) b.Leave = true;
        float gap = (float)(b.S - carS) - b.Off;                                    // let the car catch up, then race it
        b.S += (speedNow - Clamp(gap * 0.55f, -14, 24)) * dt * (b.Leave ? 1.05f : 1);
        b.LatV += ((b.Leave ? 15f : 2.6f * (float)Math.Sin(b.T * 0.9 + b.Weave)) - b.LatV) * Math.Min(1, dt * 1.5f); b.Lat += b.LatV * dt;
        Pose(Math.Max(b.S, carS - 60), out V3 rp, out float hd); var p = rp + Right(hd) * (b.Side * b.Lat);
        if (b.Lat > 125 || !SandAt(p.X, p.Z, out float g)) { if (b.Set || b.T > 3) buggies.RemoveAt(k); continue; }
        double wx = p.X + originX, wz = p.Z + originZ;
        if (!b.Set) { b.Set = true; b.Y = g; b.Heading = hd; b.PX = wx; b.PZ = wz; }
        // follow the sand; when it falls away faster than gravity can pull, it flies
        float was = b.Y; b.Vy -= 15 * dt; b.Y += b.Vy * dt; bool ground = b.Y <= g;
        if (ground) { b.Vy = Clamp((g - was) / Math.Max(dt, 0.001f), -9, 9); b.Y = g; }
        float dx = (float)(wx - b.PX), dz = (float)(wz - b.PZ), d2 = (float)Math.Sqrt(dx * dx + dz * dz);
        if (d2 > 0.02f) { b.Heading += WrapAngle((float)Math.Atan2(dx, dz) - b.Heading) * Math.Min(1, dt * 8); b.Pitch += (Clamp(b.Vy / (d2 / Math.Max(dt, 0.001f)), -0.6f, 0.6f) - b.Pitch) * Math.Min(1, dt * 7); }
        b.PX = wx; b.PZ = wz; b.PufT -= dt;
        if (ground && b.PufT <= 0) { b.PufT = 0.07f; var tail = p - Fwd(b.Heading) * 2.4f; sandPuffs.Add(new Puff2 { X = tail.X + originX, Z = tail.Z + originZ, Y = b.Y + 0.4f, Size = 0.5f + 0.5f * (float)rnd.NextDouble() }); }
      }
      for (int k = sandPuffs.Count - 1; k >= 0; k--) { var p = sandPuffs[k]; p.Age += dt; p.Y += dt * 0.9f; sandPuffs[k] = p; if (p.Age > 1f) sandPuffs.RemoveAt(k); }
    }

    void DrawBuggies()
    {
      foreach (var p in sandPuffs)
      {
        var c = new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ)); float s = p.Size * (0.7f + 2.6f * p.Age) * (p.Age > 0.6f ? (1 - p.Age) / 0.4f : 1); var side = V3.Cross((c - camPosW).Norm(), Up).Norm() * s;
        q[0] = c - side; q[1] = c + Up * s; q[2] = c + side; q[3] = c - Up * (s * 0.5f); r3.Poly(q, 4, SandColor(0.8f), Preset == 1 ? Neon(0.1f, 0.5f) : 0, false, false);
      }
      foreach (var b in buggies)
      {
        if (!b.Set) continue;
        const float sc = 1.35f; var c = new V3((float)(b.PX - originX), b.Y, (float)(b.PZ - originZ)); bool wire = Preset == 1;
        var f = (Fwd(b.Heading) + Up * b.Pitch).Norm(); var r = Right(b.Heading); var u = V3.Cross(f, r).Norm(); if (u.Y < 0) u = u * -1;
        V3 P(float x, float y, float z) => c + r * (x * sc) + u * (y * sc) + f * (z * sc);
        int neon = Neon(0.33f * b.Hue + 0.1f), body = wire ? 0 : Surface.Hsv(0.33f * b.Hue + 0.92f, 0.7f, 0.85f), dark = wire ? 0 : Surface.Rgb(26, 22, 36), o = wire ? neon : 0;
        V3 rs = r * sc, us = u * sc, fz = f * sc;
        Slab(c, rs, us, fz, -0.5f, 0.5f, 0.55f, 0.95f, -1.5f, 1.2f, body, o); Slab(c, rs, us, fz, -0.35f, 0.35f, 0.55f, 0.8f, 1.2f, 1.9f, body, o); Slab(c, rs, us, fz, -0.4f, 0.4f, 0.95f, 1.35f, -1.7f, -0.9f, dark, o);
        Slab(c, rs, us, fz, -0.28f, 0.28f, 0.95f, 1.5f, -0.5f, -0.1f, dark, o); Slab(c, rs, us, fz, -0.18f, 0.18f, 1.5f, 1.85f, -0.48f, -0.12f, wire ? 0 : Surface.Rgb(240, 240, 245), o);   // driver and helmet
        foreach (int s in new[] { -1, 1 })                                         // roll cage
        {
          V3 a = P(s * 0.5f, 0.95f, 0.75f), t0 = P(s * 0.42f, 2.05f, 0.1f), t1 = P(s * 0.42f, 2.05f, -0.75f), e = P(s * 0.5f, 0.95f, -1.4f);
          r3.Line(a, t0, neon); r3.Line(t0, t1, neon); r3.Line(t1, e, neon); if (s < 0) { r3.Line(t0, P(0.42f, 2.05f, 0.1f), neon); r3.Line(t1, P(0.42f, 2.05f, -0.75f), neon); }
          foreach (float wz in new[] { -1.1f, 1.35f })
          {
            float wr = wz < 0 ? 0.62f : 0.5f, wx = s * (wz < 0 ? 0.95f : 0.88f);
            for (int side = 0; side < 2; side++)
            {
              for (int k = 0; k < 6; k++) { double an = k * Math.PI / 3 - b.S * 1.3; hex[k] = P(wx + s * (side == 0 ? 0.2f : -0.2f), wr + wr * (float)Math.Sin(an), wz + wr * (float)Math.Cos(an)); }
              r3.Poly(hex, 6, side == 0 ? (wire ? 0 : Surface.Rgb(70, 64, 84)) : dark, wire ? neon : 0, true, false);
            }
            for (int k = 0; k < 6; k++) { double an = k * Math.PI / 3 - b.S * 1.3, a2 = an + Math.PI / 3; V3 W(double q1, float x) => P(x, wr + wr * (float)Math.Sin(q1), wz + wr * (float)Math.Cos(q1)); Quad(W(an, wx - 0.2f), W(a2, wx - 0.2f), W(a2, wx + 0.2f), W(an, wx + 0.2f), dark, 0); }
            r3.Line(P(s * 0.4f, 0.65f, wz * 0.8f), P(wx, wr, wz), neon);
          }
          Quad(P(s * 0.3f - 0.1f, 1.0f, -1.72f), P(s * 0.3f + 0.1f, 1.0f, -1.72f), P(s * 0.3f + 0.1f, 1.2f, -1.72f), P(s * 0.3f - 0.1f, 1.2f, -1.72f), Surface.Rgb(255, 40, 50), 0, false, true);
          if (r3.ProjectVisible(P(s * 0.3f, 1.1f, -1.8f), out float x2, out float y2) && r3.Project(P(s * 0.3f, 1.1f, -1.8f), out _, out _, out float z2)) r3Surface.Glow(x2, y2, Dot * Clamp(110f / z2, 1.5f, 9), Surface.Rgb(170, 24, 36));
        }
        V3 m0 = P(-0.4f, 1.0f, -1.4f), m1 = P(-0.4f, 3.6f, -1.8f); r3.Line(m0, m1, neon);                       // whip flag
        q[0] = m1; q[1] = m1 - u * 0.7f; q[2] = m1 - u * 0.35f - f * 1.2f + r * (0.25f * (float)Math.Sin(cityTime * 13 + b.Hue)); r3.Poly(q, 3, neon, 0, false, true);
      }
    }

    void DrawDesert(AudioData a, float dt)
    {
      bool drop = a.Beat && energy > 0.5f && energy - energySlow > 0.14f;
      UpdatePyramids(dt, drop); UpdateWorm(dt, a); UpdateBuggies(dt);
      if (pyramids.Count > 0) DrawPyramids();
      float fs = r3.FogStart, fe = r3.FogEnd; r3.FogStart = ViewDist * 0.6f; r3.FogEnd = ViewDist * 1.7f;
      DrawWorm(); DrawBuggies();
      r3.FogStart = fs; r3.FogEnd = fe;
    }

    void ClearDesert() { worm = null; wormCool = manyWorms ? 3f : 60f; dusts.Clear(); buggies.Clear(); sandPuffs.Clear(); buggyTimer = 5; pyramids.Clear(); pyramidNext = 0; vAny = false; }
  }
}
