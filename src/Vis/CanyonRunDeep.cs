using System;

namespace RetroVis
{
  // Outside the glass: submarines on patrol with their searchlights on, and the ships that were lost up above, on their way down.
  public sealed partial class CanyonRun
  {
    static Mesh submarine; const int Subs = 5, Sinkers = 5;
    // Along the tube, across, height over it, which way (1: with us), size
    static readonly float[][] subRun = { new[] { 150f, -72, 6, 1, 96 }, new[] { 330f, 82, 20, -1, 104 }, new[] { 520f, -60, -12, 1, 84 }, new[] { 690f, 74, 2, 1, 110 }, new[] { 850f, -88, 24, -1, 100 } };
    // Along, across, turn, how steeply it goes down, roll, part of the ship, size
    static readonly float[][] sinkRun = { new[] { 95f, 78, 0.25f, -0.55f, 0.5f, 0, 150 }, new[] { 270f, 0, 1.25f, 0.10f, 2.75f, 0, 112 }, new[] { 400f, -92, -0.3f, 0.75f, 0.4f, 1, 165 }, new[] { 590f, 88, 0.35f, -0.65f, -0.6f, -1, 165 }, new[] { 770f, -80, -0.2f, 0.45f, 1.2f, 0, 145 } };

    static void BuildSubmarine()
    {
      if (submarine != null) return; var g = new Forge(); const int N = 14; float[] z = { 0.50f, 0.485f, 0.45f, 0.38f, 0.26f, 0.0f, -0.20f, -0.34f, -0.44f, -0.50f }, rad = { 0.004f, 0.022f, 0.038f, 0.050f, 0.055f, 0.055f, 0.052f, 0.038f, 0.020f, 0.008f };
      for (int i = 0; i + 1 < z.Length; i++) for (int j = 0; j < N; j++) { float a = j * 6.2832f / N, b = (j + 1) * 6.2832f / N; V3 P(int k, float q) => new V3(Cos(q) * rad[k], Sin(q) * rad[k], z[k]); g.Quad(j < N / 2 ? Armor : DarkArmor, P(i, a), P(i, b), P(i + 1, b), P(i + 1, a), new V3(Cos((a + b) / 2), Sin((a + b) / 2), 0)); }
      g.Block(Armor, 0, 0.045f, 0.013f, 0.06f, 0.20f, 0.105f, 0.009f, 0.075f, 0.185f); g.Block(Lit, 0, 0.088f, 0.0112f, 0.182f, 0.190f, 0.096f, 0.0105f, 0.180f, 0.188f); g.Block(DarkArmor, 0, 0.105f, 0.0025f, 0.10f, 0.108f, 0.145f, 0.002f, 0.10f, 0.106f); g.Block(DarkArmor, 0, 0.105f, 0.002f, 0.13f, 0.136f, 0.132f, 0.0016f, 0.13f, 0.135f);
      foreach (int s in new[] { -1, 1 })
      {
        g.Quad(Armor, new V3(s * 0.010f, 0.086f, 0.15f), new V3(s * 0.052f, 0.086f, 0.135f), new V3(s * 0.052f, 0.086f, 0.105f), new V3(s * 0.010f, 0.086f, 0.10f), new V3(0, 1, 0)); g.Quad(DarkArmor, new V3(s * 0.012f, 0, -0.38f), new V3(s * 0.075f, 0, -0.435f), new V3(s * 0.075f, 0, -0.475f), new V3(s * 0.012f, 0, -0.475f), new V3(0, 1, 0)); g.Quad(DarkArmor, new V3(0, s * 0.012f, -0.38f), new V3(0, s * 0.072f, -0.435f), new V3(0, s * 0.072f, -0.475f), new V3(0, s * 0.012f, -0.475f), new V3(1, 0, 0));
        for (int i = 0; i < 9; i++) { float q = 0.30f - i * 0.052f, w = q > 0.27f ? 0.0535f : 0.0556f; g.Quad(Lit, new V3(s * w, 0.004f, q), new V3(s * w, 0.012f, q), new V3(s * w, 0.012f, q - 0.014f), new V3(s * w, 0.004f, q - 0.014f), new V3(s, 0, 0)); }
      }
      submarine = g.Done(14); submarine.Col = new[] { new V3(0.60f, 0.66f, 0.70f), new V3(0.34f, 0.38f, 0.42f), new V3(1, 1, 1), new V3(0.2f, 0.2f, 0.2f) };
    }

    V3 SubAt(Zone z, int i, out V3 f)
    {
      var q = subRun[i]; int sd = z.Seed % 2 * 2 - 1; double s = z.Glass0 + q[0]; s += (flown - s) * (q[3] > 0 ? 0.42 : -0.12); s = Math.Max(z.Glass0 - 60, Math.Min(z.Glass1 + 60, s)); Pose(s, out var o, out float h); float bob = Sin(time * 0.35f + i * 2); f = (Fwd(h + 0.10f * Sin(time * 0.15f + i)) * q[3] + Up * (0.035f * bob)).Norm(); return o + Side(h) * (q[1] * sd) + Up * (q[2] + 1.5f * bob);
    }
    V3 SinkerAt(Zone z, int i, out V3 r, out V3 u, out V3 f)
    {
      var q = sinkRun[i]; int sd = z.Seed % 2 * 2 - 1; double s = z.Glass0 + q[0]; Pose(s, out var o, out float h); float down = Clamp((float)(flown - s + 560) / 700, 0, 1); var g = Fwd(h + q[2] * sd); var rr = V3.Cross(Up, g).Norm(); float pitch = q[3] + 0.10f * Sin(down * 5 + i), roll = q[4] * sd + 0.5f * (down - 0.6f); f = g * Cos(pitch) + Up * Sin(pitch); var uu = V3.Cross(f, rr).Norm(); r = rr * Cos(roll) + uu * Sin(roll); u = uu * Cos(roll) - rr * Sin(roll);
      o = o + Side(h) * (q[1] * sd); o.Y = q[1] == 0 ? Lerp(3, -5, down) : Lerp(-14, BedY + 26, down); return o;
    }

    void DrawDeep(Zone z)
    {
      if (battleship == null) return; BuildSubmarine(); MakeGrime(); if (hulk == null) { hulk = Hulk(0); hulkFore = Hulk(1); hulkAft = Hulk(-1); } float night = look.Night ? 0.6f : 1; V3 Wet(V3 n) => new V3(0.42f, 0.80f, 0.88f) * ((0.42f + 0.62f * Math.Max(0, n.Y) + 0.12f * n.X) * night);
      bool Near(V3 p, float size) => (p - eye).Length() < InView + 60 && ras.Sees(p, size * 0.55f);
      for (int i = 0; i < Subs; i++) { var o = SubAt(z, i, out var f); float L = subRun[i][4]; if (!Near(o, L)) continue; var r = V3.Cross(Up, f).Norm(); glowPaint = Mix(new V3(1.3f, 1.05f, 0.55f), look.Lamp2, 0.3f) * (0.45f + 0.9f * Band(i * 4 + 1)); DrawMesh(submarine, o, r, V3.Cross(f, r), f, L, Wet, 0); var hub = o - f * (L * 0.497f); for (int b = 0; b < 5; b++) { float a = time * 5 + b * 1.257f; var d = r * Cos(a) + Up * Sin(a); var e = r * Cos(a + 0.5f) + Up * Sin(a + 0.5f); Flat(hub, hub + d * (L * 0.036f), hub + e * (L * 0.034f) - f * 1.2f, hub - f * 0.4f, null, new V3(0.30f, 0.40f, 0.36f) * night, SkyRaster.TwoSided); } }
      for (int i = 0; i < Sinkers; i++) { var q = sinkRun[i]; var o = SinkerAt(z, i, out var r, out var u, out var f); if (!Near(o, q[6])) continue; var m = q[5] == 0 ? hulk : q[5] > 0 ? hulkFore : hulkAft; DrawMesh(m, o - f * (q[5] * q[6] * 0.24f), r, u, f, q[6], Wet, 0); }
      // and one that has been lying here for a long time, in two pieces
      { int sd = z.Seed % 2 * 2 - 1; for (int k = 0; k < 2; k++) { double s = z.Glass0 + 470 + k * 95; if (s < camS - 90 || s > camS + InView) continue; Pose(s, out var o, out float h); o = o + Side(h) * (sd * (k == 0 ? 84 : 96)); o.Y = BedY + 7; var f = (Fwd(h + 0.4f - k * 0.7f) + Up * (k == 0 ? 0.14f : -0.12f)).Norm(); var r = (Side(h + 0.4f - k * 0.7f) + Up * (0.35f * sd * (1 - 2 * k))).Norm(); r = (r - f * V3.Dot(r, f)).Norm(); DrawMesh(k == 0 ? hulkFore : hulkAft, o, r, V3.Cross(f, r).Norm(), f, 150, n => Mul(Wet(n), new V3(0.7f, 0.95f, 0.8f)), 0); } }
    }

    // Searchlights, screws' wash, and the air going out of the sinking ones.
    void DrawDeepLight(Zone z)
    {
      if (z.Kind != Kind.Tunnel || battleship == null || camS > z.Glass1 + 20 || camS + InView < z.Glass0 - 60) return; float Hz(V3 p) => 1 - ras.Haze(Math.Max(1, (p - eye).Length()), false);
      for (int i = 0; i < Subs; i++)
      {
        var o = SubAt(z, i, out var f); float L = subRun[i][4], hz = Hz(o); if (hz < 0.04f) continue; var r = V3.Cross(Up, f).Norm(); var lamp = o + f * (L * 0.49f) - Up * 1.2f; float sweep = 0.35f * Sin(time * 0.6f + i * 1.7f); var d = (f + r * sweep - Up * (0.22f + 0.12f * Sin(time * 0.43f + i))).Norm(); var c = new V3(0.75f, 0.95f, 0.85f) * (0.8f + 0.5f * kick);
        for (int k = 0; k < 6; k++) { float a = k * 0.5236f; var w = (r * Cos(a) + Up * Sin(a)); w = (w - d * V3.Dot(w, d)).Norm() * 13; var far = lamp + d * 95; var v0 = ras.At(lamp - w * 0.05f, 0.3f, 0, c.X, c.Y, c.Z, 0.20f * hz); var v1 = ras.At(lamp + w * 0.05f, 0.7f, 0, c.X, c.Y, c.Z, 0.20f * hz); var v2 = ras.At(far + w, 1, 1, c.X, c.Y, c.Z, 0); var v3 = ras.At(far - w, 0, 1, c.X, c.Y, c.Z, 0); ras.Quad(ref v0, ref v1, ref v2, ref v3, beam, SkyRaster.Additive); }
        Bill(lamp, 5.5f, 5.5f, glow, c, 0.9f * hz, true, 0, false); bool on = (time * 0.9f + i * 0.3f) % 1 < 0.2f; if (on) Bill(o + Up * (L * 0.11f) + f * (L * 0.12f), 3, 3, glow, new V3(1.6f, 0.3f, 0.25f), hz, true, 0, false);
        for (int k = 0; k < 14; k++) { float t = (time * 0.35f + k / 14f) % 1, a = k * 2.4f + time; Bill(o - f * (L * (0.5f + 0.5f * t)) + (r * Cos(a) + Up * Sin(a)) * (1 + 3.5f * t) + Up * (5 * t * t), 0.35f + 0.7f * t, 0.35f + 0.7f * t, ring, new V3(0.7f, 0.95f, 1), 0.55f * (1 - t) * hz, true, 0, false); }
      }
      for (int i = 0; i < Sinkers; i++)
      {
        var q = sinkRun[i]; var o = SinkerAt(z, i, out var r, out _, out var f); float hz = Hz(o), L = q[6]; if (hz < 0.04f) continue; int n = 34; for (int k = 0; k < n; k++) { float t = (time * (0.22f + 0.12f * Hash(k, i)) + Hash(k, i + 40)) % 1, at = Hash(k % 7, i + 9) - 0.5f; if (q[5] != 0) at *= 0.5f; var p = o + f * (at * L * 0.8f) + r * ((Hash(k % 7, i + 3) - 0.5f) * L * 0.08f); float top = Math.Min(-1, p.Y + 75 * t); p = p + r * (Sin(t * 9 + k) * 2); p.Y = top; float s = (0.5f + 1.1f * Hash(k, 77)) * (0.6f + t); Bill(p, s, s, ring, new V3(0.72f, 0.96f, 1), 0.75f * (1 - t * 0.7f) * hz, true, 0, false); }
        for (int k = 0; k < 7; k++) { float t = (time * 0.12f + k / 7f) % 1; var p = o + f * ((Hash(k, i) - 0.5f) * L * 0.4f) + Up * (4 + 45 * t); if (p.Y > -3) continue; Bill(p, 5 + 10 * t, 5 + 9 * t, puff, new V3(0.03f, 0.09f, 0.11f), 0.45f * (1 - t) * Math.Min(1, t * 6) * hz, false, k, false); }
        float ember = 0.5f + 0.3f * Noise(time * 6, i) + 0.5f * kick; Bill(o + Up * 2, 0.07f * L, 0.05f * L, glow, new V3(1.3f, 0.5f, 0.15f), 0.6f * ember * hz, true, 0, false);
      }
    }
  }
}
