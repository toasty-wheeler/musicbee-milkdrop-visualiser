using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Outside the glass: submarines on patrol with their searchlights on, and the ships that were lost up above, on their way down.
  public sealed partial class CanyonRun
  {
    static Mesh[] submarines; const int Subs = 5, Sinkers = 5;
    // Along the tube, across, height over it, which way (1: with us), size
    static readonly float[][] subRun = { new[] { 150f, -72, 6, 1, 96 }, new[] { 330f, 58, 5, 1, 118 }, new[] { 520f, -68, -4, 1, 88 }, new[] { 690f, 78, 6, 1, 110 }, new[] { 850f, -88, 24, -1, 100 } };
    // Along, across, turn, how steeply it goes down, roll, part of the ship, size
    static readonly float[][] sinkRun = { new[] { 95f, 78, 0.25f, -0.55f, 0.5f, 0, 150 }, new[] { 270f, 0, 1.25f, 0.10f, 2.75f, 0, 112 }, new[] { 400f, -92, -0.3f, 0.75f, 0.4f, 1, 165 }, new[] { 590f, 88, 0.35f, -0.65f, -0.6f, -1, 165 }, new[] { 770f, -80, -0.2f, 0.45f, 1.2f, 0, 145 } };

    // Which of them swims where; see CanyonRunCreatures.cs. 1 is the Nautilus.
    static readonly int[] subKind = { 0, 1, 2, 3, 5 };
    static int SubKind(Zone z, int i) => i == 0 && (z.Seed & 2) != 0 ? 4 : subKind[i];
    static void BuildSubmarine()
    {
      if (submarines != null) return; const float Pi = (float)Math.PI; var made = new Mesh[6]; foreach (int k in new[] { 0, 2, 3, 4, 5 }) made[k] = Creature(k);
      {
        // after the boat in the old film: a riveted iron fish with a ram, a saw-toothed spine and two great glowing eyes
        var g = new Forge(); float[][] hull = { new[] { 0.40f, 0.006f, 0.006f, 0 }, new[] { 0.37f, 0.020f, 0.021f, 0 }, new[] { 0.31f, 0.034f, 0.040f, 0 }, new[] { 0.21f, 0.046f, 0.055f, 0 }, new[] { 0.06f, 0.052f, 0.062f, 0 }, new[] { -0.10f, 0.049f, 0.058f, 0 }, new[] { -0.25f, 0.036f, 0.044f, 0 }, new[] { -0.38f, 0.018f, 0.025f, 0.002f }, new[] { -0.46f, 0.008f, 0.010f, 0.003f } };
        g.Lathe(hull, 12, Pi / 12, (i, j) => (i * 5 + j * 3) % 7 < 2 ? DarkArmor : Armor); foreach (int i in new[] { 2, 3, 4, 5, 6 }) { var q = hull[i]; g.Lathe(new[] { new[] { q[0] + 0.005f, q[1] + 0.0022f, q[2] + 0.0022f, q[3] }, new[] { q[0] - 0.005f, q[1] + 0.0022f, q[2] + 0.0022f, q[3] } }, 12, Pi / 12, (a, j) => Trim); }
        for (int k = 0; k < 4; k++) { float an = k * Pi / 2, bn = an + Pi / 2; var p = new V3(Cos(an) * 0.007f, Sin(an) * 0.007f, 0.395f); var q = new V3(Cos(bn) * 0.007f, Sin(bn) * 0.007f, 0.395f); g.Tri(Trim, p, q, new V3(0, 0, 0.52f), p + q); }
        for (int k = 0; k < 5; k++) { float z = 0.415f + k * 0.017f, h = 0.017f - k * 0.0022f; foreach (int s in new[] { -1, 1 }) g.Tri(Trim, new V3(0.001f * s, s * 0.004f, z), new V3(0.001f * s, s * 0.004f, z + 0.014f), new V3(0, s * h, z - 0.003f), new V3(1, 0, 0)); }
        // the spine: teeth from the ram over the wheelhouse to the tail
        float Top(float z) { for (int i = 0; i + 1 < hull.Length; i++) if (z <= hull[i][0] && z >= hull[i + 1][0]) return Lerp(hull[i][2], hull[i + 1][2], (hull[i][0] - z) / (hull[i][0] - hull[i + 1][0])); return 0.006f; }
        for (int k = 0; k < 22; k++) { float z = 0.375f - k * 0.036f, y = Top(z), y2 = Top(z - 0.034f), h = k < 5 ? 0.014f + 0.004f * k : k > 5 && k < 9 ? 0.030f : 0.026f - 0.0007f * k; if (z < 0.235f && z > 0.115f) { y += 0.028f; y2 += 0.028f; h *= 0.7f; } foreach (int s in new[] { -1, 1 }) g.Tri(Trim, new V3(s * 0.003f, y - 0.004f, z), new V3(s * 0.003f, y2 - 0.004f, z - 0.034f), new V3(0, y2 + h, z - 0.030f), new V3(s, 0, 0)); }
        // the wheelhouse, with an eye on either side, and the round windows of the saloon
        g.Block(Armor, 0, 0.044f, 0.030f, 0.10f, 0.262f, 0.078f, 0.017f, 0.125f, 0.225f); foreach (int s in new[] { -1, 1 })
        {
          g.Eye(new V3(s * 0.0255f, 0.0635f, 0.215f), new V3(s * 0.88f, 0.28f, 0.40f), 0.0165f, 0.008f); g.Eye(new V3(s * 0.0515f, 0.004f, 0.045f), new V3(s, 0.02f, 0), 0.030f, 0.006f); g.Eye(new V3(s * 0.0465f, 0.006f, -0.125f), new V3(s, 0, -0.05f), 0.012f, 0.003f); g.Eye(new V3(s * 0.0480f, 0.006f, 0.165f), new V3(s, 0, 0.08f), 0.010f, 0.003f);
          // bilge keels, diving planes and the tail
          g.Quad(DarkArmor, new V3(s * 0.034f, -0.040f, 0.20f), new V3(s * 0.058f, -0.066f, 0.14f), new V3(s * 0.058f, -0.066f, -0.14f), new V3(s * 0.032f, -0.038f, -0.20f), new V3(s, -1, 0)); g.Quad(Armor, new V3(s * 0.034f, -0.004f, 0.315f), new V3(s * 0.088f, -0.010f, 0.262f), new V3(s * 0.088f, -0.010f, 0.236f), new V3(s * 0.042f, -0.004f, 0.240f), new V3(0, 1, 0)); g.Quad(Trim, new V3(s * 0.016f, 0.003f, -0.33f), new V3(s * 0.088f, 0.003f, -0.415f), new V3(s * 0.074f, 0.003f, -0.468f), new V3(s * 0.010f, 0.003f, -0.44f), new V3(0, 1, 0));
          g.Quad(Trim, new V3(0, s * 0.018f, -0.32f), new V3(0, s * 0.098f, -0.42f), new V3(0, s * 0.078f, -0.475f), new V3(0, s * 0.010f, -0.44f), new V3(1, 0, 0));
        }
        made[1] = g.Done(16); made[1].Col = new[] { new V3(1.45f, 0.60f, 0.34f), new V3(0.90f, 0.42f, 0.28f), new V3(1, 1, 1), new V3(1.9f, 0.86f, 0.34f) };
      }
      submarines = made;
    }

    V3 SubAt(Zone z, int i, out V3 f)
    {
      var q = subRun[i]; int sd = z.Seed % 2 * 2 - 1; double s = z.Glass0 + q[0]; s += (flown - s) * (SubKind(z, i) == 1 ? 0.56 : q[3] > 0 ? 0.42 : -0.12); s = Math.Max(z.Glass0 - 60, Math.Min(z.Glass1 + 60, s)); Pose(s, out var o, out float h); float bob = Sin(time * 0.35f + i * 2); f = (Fwd(h + 0.10f * Sin(time * 0.15f + i)) * q[3] + Up * (0.035f * bob)).Norm(); return o + Side(h) * (q[1] * sd) + Up * (q[2] + 1.5f * bob);
    }
    V3 SinkerAt(Zone z, int i, out V3 r, out V3 u, out V3 f)
    {
      var q = sinkRun[i]; int sd = z.Seed % 2 * 2 - 1; double s = z.Glass0 + q[0]; Pose(s, out var o, out float h); float down = Clamp((float)(flown - s + 560) / 700, 0, 1); var g = Fwd(h + q[2] * sd); var rr = V3.Cross(Up, g).Norm(); float pitch = q[3] + 0.10f * Sin(down * 5 + i), roll = q[4] * sd + 0.5f * (down - 0.6f); f = g * Cos(pitch) + Up * Sin(pitch); var uu = V3.Cross(f, rr).Norm(); r = rr * Cos(roll) + uu * Sin(roll); u = uu * Cos(roll) - rr * Sin(roll);
      o = o + Side(h) * (q[1] * sd); o.Y = q[1] == 0 ? Lerp(3, -5, down) : Lerp(-14, BedY + 26, down); return o;
    }

    V3 SubGlow(int kind) => kind == 0 ? new V3(0.45f, 1.40f, 1.25f) : kind == 1 ? new V3(1.45f, 1.15f, 0.42f) : kind == 2 ? new V3(1.05f, 1.50f, 0.55f) : kind == 4 ? new V3(1.50f, 0.85f, 0.50f) : new V3(1.40f, 1.12f, 0.60f);

    void DrawDeep(Zone z)
    {
      if (battleship == null) return; BuildSubmarine(); MakeGrime(); if (hulk == null) { hulk = Hulk(0); hulkFore = Hulk(1); hulkAft = Hulk(-1); } float night = look.Night ? 0.6f : 1; V3 Wet(V3 n) => new V3(0.42f, 0.80f, 0.88f) * ((0.42f + 0.62f * Math.Max(0, n.Y) + 0.12f * n.X) * night);
      bool Near(V3 p, float size) => (p - eye).Length() < InView + 60 && ras.Sees(p, size * 0.55f);
      for (int i = 0; i < Subs; i++) { var o = SubAt(z, i, out var f); float L = subRun[i][4]; if (!Near(o, L)) continue; var r = V3.Cross(Up, f).Norm(); int kind = SubKind(z, i); glowPaint = SubGlow(kind) * (0.55f + 0.9f * Band(i * 4 + 1)); SwimPose(kind, time + i * 3); DrawMesh(submarines[kind], o, r, V3.Cross(f, r), f, L, Wet, 0); if (kind != 1) continue; var hub = o - f * (L * 0.462f) + Up * (L * 0.003f); for (int b = 0; b < 5; b++) { float a = time * 5 + b * 1.257f; var d = r * Cos(a) + Up * Sin(a); var e = r * Cos(a + 0.5f) + Up * Sin(a + 0.5f); Flat(hub, hub + d * (L * 0.060f), hub + e * (L * 0.056f) - f * 1.8f, hub - f * 0.4f, null, new V3(0.62f, 0.52f, 0.26f) * night, SkyRaster.TwoSided); } }
      for (int i = 0; i < Sinkers; i++) { var q = sinkRun[i]; var o = SinkerAt(z, i, out var r, out var u, out var f); if (!Near(o, q[6])) continue; var m = q[5] == 0 ? hulk : q[5] > 0 ? hulkFore : hulkAft; DrawMesh(m, o - f * (q[5] * q[6] * 0.24f), r, u, f, q[6], Wet, 0); }
      // and one that has been lying here for a long time, in two pieces
      { int sd = z.Seed % 2 * 2 - 1; for (int k = 0; k < 2; k++) { double s = z.Glass0 + 470 + k * 95; if (s < camS - 90 || s > camS + InView) continue; Pose(s, out var o, out float h); o = o + Side(h) * (sd * (k == 0 ? 84 : 96)); o.Y = BedY + 7; var f = (Fwd(h + 0.4f - k * 0.7f) + Up * (k == 0 ? 0.14f : -0.12f)).Norm(); var r = (Side(h + 0.4f - k * 0.7f) + Up * (0.35f * sd * (1 - 2 * k))).Norm(); r = (r - f * V3.Dot(r, f)).Norm(); DrawMesh(k == 0 ? hulkFore : hulkAft, o, r, V3.Cross(f, r).Norm(), f, 150, n => Mul(Wet(n), new V3(0.7f, 0.95f, 0.8f)), 0); } }
    }

    // Searchlights, screws' wash, and the air going out of the sinking ones.
    void DrawDeepLight(Zone z)
    {
      if (z.Kind != Kind.Tunnel || battleship == null || camS > z.Glass1 + 20 || camS + InView < z.Glass0 - 60) return; float Hz(V3 p) => 1 - ras.Haze(Math.Max(1, (p - eye).Length()), false); DrawJellies(z);
      for (int i = 0; i < Subs; i++)
      {
        var o = SubAt(z, i, out var f); float L = subRun[i][4], hz = Hz(o); if (hz < 0.04f) continue; var r = V3.Cross(Up, f).Norm(); var lamp = o + f * (L * 0.49f) - Up * 1.2f; float sweep = 0.35f * Sin(time * 0.6f + i * 1.7f); var d = (f + r * sweep - Up * (0.22f + 0.12f * Sin(time * 0.43f + i))).Norm(); int kind = SubKind(z, i); var own = SubGlow(kind); var u = V3.Cross(f, r); var c = Mix(new V3(0.75f, 0.95f, 0.85f), own, 0.35f) * (0.8f + 0.5f * kick); { var q = swimLamp[kind]; if (kind != 1) q = Swim(kind, q, time + i * 3); lamp = o + r * (L * q.X) + u * (L * q.Y) + f * (L * q.Z); }
        for (int k = 0; k < 6; k++) { float a = k * 0.5236f; var w = (r * Cos(a) + Up * Sin(a)); w = (w - d * V3.Dot(w, d)).Norm() * 13; var far = lamp + d * 95; var v0 = ras.At(lamp - w * 0.05f, 0.3f, 0, c.X, c.Y, c.Z, 0.20f * hz); var v1 = ras.At(lamp + w * 0.05f, 0.7f, 0, c.X, c.Y, c.Z, 0.20f * hz); var v2 = ras.At(far + w, 1, 1, c.X, c.Y, c.Z, 0); var v3 = ras.At(far - w, 0, 1, c.X, c.Y, c.Z, 0); ras.Quad(ref v0, ref v1, ref v2, ref v3, beam, SkyRaster.Additive); }
        if (kind == 1) foreach (int s in new[] { -1, 1 }) { Bill(o + r * (s * L * 0.034f) + u * (L * 0.066f) + f * (L * 0.224f), 6.5f, 6.5f, glow, own, 0.75f * hz, true, 0, false); Bill(o + r * (s * L * 0.060f) + f * (L * 0.045f), 8, 8, glow, own, 0.45f * hz, true, 0, false); }
        Bill(lamp, 5.5f, 5.5f, glow, c, 0.9f * hz, true, 0, false); bool on = (time * 0.9f + i * 0.3f) % 1 < 0.2f; if (on && kind == 1) Bill(o + Up * (L * 0.11f) + f * (L * 0.12f), 3, 3, glow, new V3(1.6f, 0.3f, 0.25f), hz, true, 0, false);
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
