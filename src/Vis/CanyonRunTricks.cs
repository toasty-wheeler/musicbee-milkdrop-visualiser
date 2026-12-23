using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The hard parts. In the canyon: a crack to fly through sideways, a collapsing viaduct, a race with a train to its tunnel.
  // In the tunnel: a giant fan.
  // Everything that could hit the plane moves by how far away the plane still is, so it always just misses.
  public sealed partial class CanyonRun
  {
    // A line the plane has to follow: where to be, and how far to lean, at each place. Without Tilt it leans as it steers.
    sealed class Track
    {
      public double[] S; public float[] X, Y, Tilt; double start = -1; float x0, y0, vx0, vy0, b0;
      public double Last => S[S.Length - 1];
      public int Follow(CanyonRun v, float dt, out float lean)               // 0: not yet, 1: steering, 2: leaning too
      {
        lean = 0; if (v.flown > Last + 15) return 0; if (start < 0) { if (v.flown < S[0] - v.speed * 1.15f) return 0; start = v.flown; x0 = v.ox; y0 = v.oy; vx0 = v.vx; vy0 = v.vy; b0 = v.bank; if (Tilt != null) { float turns = (float)Math.Round((b0 - Tilt[0]) / Math.PI) * (float)Math.PI; for (int j = 0; j < Tilt.Length; j++) Tilt[j] += turns; } }
        float x, y, ax = 0, rate = 0; if (v.flown < S[0])
        {
          float L = (float)(S[0] - start), q = Clamp((float)(v.flown - start) / Math.Max(1, L), 0, 1), w = Smooth(q), c = Math.Min(0.7f, (float)(v.flown - start) / v.speed); x = Lerp(x0 + vx0 * c, X[0], w); y = Lerp(y0 + vy0 * c, Y[0], w); ax = (X[0] - x0) * (6 - 12 * q) / (L * L) * v.speed * v.speed; if (Tilt != null) { lean = Lerp(b0, Tilt[0], w); rate = (Tilt[0] - b0) * 6 * q * (1 - q) / L; }
        }
        else
        {
          int i = 0; while (i + 2 < S.Length && v.flown >= S[i + 1]) i++; float L = (float)(S[i + 1] - S[i]), q = Clamp((float)(v.flown - S[i]) / L, 0, 1), w = Smooth(q); x = Lerp(X[i], X[i + 1], w); y = Lerp(Y[i], Y[i + 1], w); ax = (X[i + 1] - X[i]) * (6 - 12 * q) / (L * L) * v.speed * v.speed; if (Tilt != null) { lean = Lerp(Tilt[i], Tilt[i + 1], w); rate = (Tilt[i + 1] - Tilt[i]) * 6 * q * (1 - q) / L; }
        }
        if (dt > 1e-5f) { v.vx = (x - v.ox) / dt; v.vy = (y - v.oy) / dt; } v.ox = x; v.oy = y; v.trackPull = ax; lean += rate * v.speed * 14 / 90; return Tilt != null ? 2 : 1;
      }
    }
    float trackPull;
    Track NextTrack(Zone z, Gate g) { foreach (var t in z.Tracks) if (t.Last + 15 > flown) return t; return null; }

    sealed class Slot { public double S0, S1; public int Look; }
    // Portal, End: the railway tunnel. Out: where the line leaves the canyon again. Pass: where the plane draws level with the engine it chases. Meet: where the other train comes the other way.
    sealed class Race { public double S0, Portal, End, Out, Pass, Meet; public int Side; }
    const float SlotHalf = 3.4f, BoreWide = 19, BoreHigh = 15, RockMid = 2, Rails2 = 6.5f, BigTrain = 1.4f, TrainPace = 0.6f;
    float ToGo(double s) => (float)(s - flown) / Math.Max(30, speed);         // seconds until the plane is there

    void MakeSlot(Zone z, double a) { z.Slot = new Slot { S0 = a, S1 = a + 64, Look = rnd.Next(900) }; float t = (rnd.Next(2) * 2 - 1) * 1.5708f; z.Tracks.Add(new Track { S = new[] { a - 16, a + 78 }, X = new float[2], Y = new float[2], Tilt = new[] { t, t } }); z.Marks["slot"] = a - 380; }
    void MakeRace(Zone z, double a)
    {
      int sd = rnd.Next(2) * 2 - 1; double p = a + 640; var r = z.Race = new Race { S0 = a, Portal = p, End = p + 330, Out = p + 480, Pass = p - 60, Meet = p + 142, Side = sd };
      // low over the empty track, past the train on the other one; into the tunnel; and across in front of its engine when the headlight comes
      z.Tracks.Add(new Track { S = new[] { a + 120, p - 230, p, p + 8, p + 150, p + 285, p + 400 }, X = new[] { 3.5f * sd, 3.5f * sd, -5.2f * sd, -5.2f * sd, 5.2f * sd, 5.2f * sd, 0 }, Y = new float[] { -2.6f, -2.6f, -2.6f, -2.6f, -2.6f, -2.6f, 0 } }); z.Marks["race"] = a - 640; z.Marks["meet"] = p - 330;
    }

    // ---------------- rock, by the sheet and by the lump ----------------
    V3 RockColor(float y, V3 n, float seed, float shade) => Mul(Mix(Mix(look.RockA, look.RockB, Smooth(Noise(y / 11f, 60 + seed) * 1.6f - 0.3f)), look.Sand, Clamp(n.Y * 2 - 0.9f, 0, 1) * 0.6f), Light(n, 0.85f)) * (1.3f * shade);
    readonly SkyVert[] sheet = new SkyVert[2048]; readonly float[] sheetU = new float[64];
    void Sheet(V3[] p, int cols, int rows, float seed, V3 across = default(V3), Func<int, int, V3, V3, V3> paint = null)
    {
      for (int j = 0; j < rows; j++) sheetU[j] = 0;
      for (int i = 0; i < cols; i++)
      {
        float v = 0; for (int j = 0; j < rows; j++)
        {
          var q = p[i * rows + j]; if (i > 0) sheetU[j] += (q - p[(i - 1) * rows + j]).Length() / 42; if (j > 0) v += (q - p[i * rows + j - 1]).Length() / 42;
          var n = V3.Cross(p[Math.Min(cols - 1, i + 1) * rows + j] - p[Math.Max(0, i - 1) * rows + j], p[i * rows + Math.Min(rows - 1, j + 1)] - p[i * rows + Math.Max(0, j - 1)]); float l = n.Length(); n = l < 1e-6f ? Up : n * (1 / l); if (V3.Dot(n, eye - q) < 0) n = n * -1;
          bool flat = across.X != 0 || across.Z != 0; var c = RockColor(q.Y, n, seed, (0.65f + 0.35f * Clamp(q.Y / 50, 0, 1)) * (flat ? 0.62f : 1)); if (paint != null) c = paint(i, j, q, c); sheet[i * rows + j] = ras.At(q, flat ? V3.Dot(q - p[0], across) / 110 : sheetU[j], flat ? q.Y / 48 + 0.12f * Sin(V3.Dot(q - p[0], across) / 19) : v, c.X, c.Y, c.Z);
        }
      }
      for (int i = 0; i + 1 < cols; i++) for (int j = 0; j + 1 < rows; j++) ras.Quad(ref sheet[i * rows + j], ref sheet[i * rows + j + 1], ref sheet[(i + 1) * rows + j + 1], ref sheet[(i + 1) * rows + j], rock, SkyRaster.TwoSided);
    }
    void Lump(V3 at, float r, int seed, float spin)
    {
      if (!ras.Sees(at, r * 1.4f)) return; const int A = 7, B = 5; float cs = Cos(spin), sn = Sin(spin); var c0 = ringA; var c1 = ringB;
      for (int i = 0; i <= B; i++)
      {
        float la = i * (float)Math.PI / B; for (int j = 0; j <= A; j++)
        {
          float lo = j % A * (float)Math.PI * 2 / A, k = i == 0 || i == B ? 0.85f : 0.78f + 0.45f * Hash(seed + j % A, i); var n = new V3(Sin(la) * Cos(lo), Cos(la), Sin(la) * Sin(lo)); n = new V3(n.X, n.Y * cs - n.Z * sn, n.Y * sn + n.Z * cs); n = new V3(n.X * cs - n.Y * sn, n.X * sn + n.Y * cs, n.Z);
          var c = RockColor(i * 7 + seed % 40, n, seed % 7, 1); c1[j] = ras.At(at + n * (k * r), j * 0.35f, i * 0.3f, c.X, c.Y, c.Z);
        }
        if (i > 0) for (int j = 0; j < A; j++) ras.Quad(ref c0[j], ref c0[j + 1], ref c1[j + 1], ref c1[j], rock, SkyRaster.TwoSided); var sw = c0; c0 = c1; c1 = sw;
      }
    }

    void DrawTricks(Zone z)
    {
      if (z.Slot != null && z.Slot.S1 > camS - 5 && z.Slot.S0 < camS + 1000) DrawSlot(z, z.Slot);
      if (z.Slide != null && z.Slide.S > camS - 30 && z.Slide.S < camS + 1000) DrawSlide(z, z.Slide);
      if (z.Falls != null && z.Falls.S1 > camS - 10 && z.Falls.S0 < camS + 1000) DrawFalls(z, z.Falls);
      if (z.Race != null && z.Race.Out > camS - 5 && z.Race.S0 < camS + 1100) DrawRace(z, z.Race);
      if (z.TrainFall != null && z.TrainFall.S > camS - 10 && z.TrainFall.S < camS + 1100) DrawTrainFall(z, z.TrainFall);
      if (z.Dam != null && z.Dam.S > camS - 160 && z.Dam.S < camS + 1200) DrawDam(z, z.Dam);
      DrawHeads(z);
    }

    // Two great fins of rock with a crack between them, too narrow for the wings.
    readonly V3[] pts = new V3[2048];
    void DrawSlot(Zone z, Slot q)
    {
      const int F = 7, M = 8, C = F + M + F, R = 9; float seed = z.Seed % 7;
      foreach (int sd in new[] { -1, 1 })
      {
        for (int i = 0; i < C; i++)
        {
          // in from the cliff, through the crack, and out to the cliff again
          float t = i < F ? i / (float)(F - 1) : i >= F + M ? (C - 1 - i) / (float)(F - 1) : 1, wide = 85 * (1 - t) * (1 - t); double s = i < F ? q.S0 - wide * 0.22 : i >= F + M ? q.S1 + wide * 0.22 : q.S0 + (q.S1 - q.S0) * (i - F + 1) / (M + 1); Pose(s, out var o, out float h); var r = Side(h) * sd; var f = Fwd(h); o.Y = 0;
          for (int j = 0; j < R; j++) { float y = -6 + j * 14 + (j == R - 1 ? 14 * Noise(i * 0.7f, q.Look + sd) : 0), rough = Noise(i * 0.8f + q.Look, j * 0.9f + sd * 5); pts[i * R + j] = o + r * (SlotHalf + wide + 1.6f * rough + 0.055f * Math.Max(0, y - 30) * (1 + rough)) + Up * y + f * ((i < F ? -5 : i >= F + M ? 5 : 0) * rough); }
        }
        Sheet(pts, C, R, seed);
      }
      for (int i = 0; i < 6; i++) { Pose(q.S0 - 3, out var o, out float h); o.Y = 0; var r = Side(h); float y = 4 + i * 6; foreach (int sd in new[] { -1, 1 }) Beam(o + r * (sd * (SlotHalf + 2.6f)) + Up * y, o + r * (sd * (SlotHalf + 2.6f)) + Up * (y + 1.6f), 0.7f, 0.7f, null, look.Lamp2 * (((beatNo + i) % 3 == 0 ? 1.3f : 0.35f)), 12, SkyRaster.Glowing, 1, false); }
      foreach (var r in z.Rails) if (q.S0 > r.S0 + 110 && q.S1 < r.S1 - 110) { double s = q.S0 - 9; var at = RailAt(r, s); var on = RailAt(r, s + 5) - at; on.Y = 0; Mouth(at + Up * 1.2f, on.Norm(), 9, 8.5f, Kick(0.1f)); }
    }

    // ---------------- the race ----------------
    // Both trains keep one speed all the way, a fixed part of the plane's, which holds its own pace here (see Racing).
    // How far the engine we chase is ahead of the plane: overtaken just before the tunnel.
    float Lead(Race q) => (float)((1 - TrainPace) * (q.Pass - flown));
    // Where the front of the oncoming train is.
    double Oncoming(Race q) => q.Meet + TrainPace * (q.Meet - flown);
    bool OverRails(double s) { var q = ZoneAt(s)?.Race; return q != null && s > q.S0 + 100 && s < q.End + 60; }
    bool Racing(Zone z) => z.Race != null && flown > z.Race.S0 - 450 && flown < z.Race.End + 40;
    // The middle of the double track: out of the cliff, along the river, straight through the tunnel and back into the cliff.
    float LineX(Race q, double s) => q.Side * (10 * Smooth((float)((q.Portal - s) / 230)) + 62 * Smooth(1 - (float)((s - q.S0) / 150)) + 74 * Smooth((float)((s - q.End - 5) / 140)));
    // The tunnel's section: a low half oval standing on the ground. How far the wall is that way from the middle of its floor.
    static float BoreAt(float c, float s) { float x = c / BoreWide, y = Math.Max(0, s) / BoreHigh, r = 1 / (float)Math.Sqrt(x * x + y * y + 1e-6f); return s < -1e-3f ? Math.Min(r, -0.8f / s) : r; }
    static float BoreRoom(float x, float y) { float best = 99, d = (float)Math.Sqrt(x * x + y * y); bool outside = y > 0 && d > BoreAt(x / d, y / d); for (int i = 0; i <= 60; i++) { float a = i * 0.05236f, r = BoreAt(Cos(a), Sin(a)), dx = Cos(a) * r - x, dy = Sin(a) * r - y, q = (float)Math.Sqrt(dx * dx + dy * dy); best = Math.Min(best, q); } return outside ? -best : best; }
    V3 LineAt(Race q, double s, float y, float side) { Pose(s, out var o, out float h); o.Y = 0; float x = LineX(q, s), slope = (LineX(q, s + 1) - x); var r = Side(h); return o + r * (x + side) - Fwd(h) * (side * slope) + Up * y; }
    // How deep in the railway tunnel: 0 outside, 1 in the dark.
    float InRock(double s) { var z = ZoneAt(s); var q = z?.Race; return q == null ? 0 : Math.Min(Step01(0, 45, (float)(s - q.Portal)), Step01(0, 45, (float)(q.End - s))); }

    void DrawRace(Zone z, Race q)
    {
      const float Bed = 2.6f; var stone = Mix(look.RockC, new V3(0.6f, 0.58f, 0.55f), 0.6f); double a = Math.Max(q.S0 - 20, Math.Floor((camS - 30) / 15) * 15), b = Math.Min(q.Out, camS + 900);
      // the double track, on a stone causeway along the river
      for (double s = a; s < b; s += 15)
      {
        bool dark = s >= q.Portal && s < q.End; float dim = dark ? 0.35f : 1; int m = dark ? SkyRaster.Inside : 0; var p0 = LineAt(q, s, 0, 0); var p1 = LineAt(q, s + 15, 0, 0); Beam(p0 + Up * (Bed - 4.5f), p1 + Up * (Bed - 4.5f), s > q.Portal - 31 && s < q.End ? 37 : 23, 9, brick, stone * dim, 11, m);
        foreach (float t in new[] { -Rails2, Rails2 }) { foreach (int k in new[] { -1, 1 }) Beam(LineAt(q, s, Bed + 0.35f, t + k * 1.35f), LineAt(q, s + 15, Bed + 0.35f, t + k * 1.35f), 0.18f, 0.25f, null, new V3(0.6f, 0.5f, 0.45f) * dim, 12, m); if (s < camS + 260) for (int k = 0; k < 6; k++) Beam(LineAt(q, s + k * 2.5, Bed + 0.12f, t - 2.3f), LineAt(q, s + k * 2.5, Bed + 0.12f, t + 2.3f), 0.8f, 0.3f, wood, new V3(0.45f, 0.33f, 0.24f) * dim, 5, m); }
        if ((long)(s / 15) % 3 == 0 && !dark) { var l = LineAt(q, s, Bed, q.Side * 10.8f); Beam(l, l + Up * 3, 0.25f, 0.25f, null, new V3(0.2f, 0.2f, 0.2f)); Beam(l + Up * 3, l + Up * 3.9f, 0.7f, 0.7f, null, look.Lamp2 * (0.3f + 1.4f * Kick((float)Math.Max(0, s - flown) / 420)), 12, SkyRaster.Glowing, 1, false); }
      }
      double nose = flown + Lead(q), met = Oncoming(q); int side = q.Side;
      if (nose > camS - 5) Steam(z.Seed & 1, 0, 6, Bed + 0.5f, nose, (x, y, d) => LineAt(q, nose + x, y, side * Rails2 + d), x => 1 - 0.68f * InRock(nose + x), BigTrain);
      if (met + 125 > camS && met < Math.Min(q.Out + 40, camS + 900)) Steam(1 - (z.Seed & 1), 0, 6, Bed + 0.5f, -met, (x, y, d) => LineAt(q, met - x, y, -side * Rails2 - d), x => 1 - 0.68f * InRock(met - x), BigTrain);

      // the mountain, the way in, and the bore
      if (camS < q.Portal)
      {
        Pose(q.Portal, out var o, out float h); o.Y = 0; var r = Side(h); var f = Fwd(h); const int N = 36, K = 7; float[] out2 = { 0, 0.05f, 0.14f, 0.28f, 0.48f, 0.72f, 1 };
        for (int i = 0; i <= N; i++)
        {
          float an = i % N * (float)Math.PI * 2 / N - 1.5708f, c = Cos(an), s = Sin(an), far = Math.Min(98 / Math.Max(1e-3f, Math.Abs(c)), (s > 0 ? 112 : 18) / Math.Max(1e-3f, Math.Abs(s))); float edge = BoreAt(c, s); if (far < edge + 4) far = edge + 4;
          for (int j = 0; j < K; j++) { float d = Lerp(edge + 1.5f, far, out2[j]), rough = Noise(i % N * 0.9f + 40, j * 1.3f + z.Seed); var p = o + r * (c * d) + Up * (RockMid + s * d + (j == K - 1 && s > 0.3f ? 16 * (rough - 0.5f) : 0)) - f * (j == 0 ? 2 : 9 * rough * (1 - out2[j] * 0.5f)); if (j == 0) p.Y = Math.Max(p.Y, Bed - 0.6f); pts[i * K + j] = p; }
        }
        Sheet(pts, N + 1, K, z.Seed % 7, r); Beam(o - r * (BoreWide + 2) + Up * (Bed - 3.4f) - f * 1.5f, o + r * (BoreWide + 2) + Up * (Bed - 3.4f) - f * 1.5f, 6, 6.6f, brick, stone * 0.8f, 11);
        // the front: a wall of pale panels around a low arch, falling away on both sides, with earth and a fence on top
        const float Out = 12, Top = 21.5f, Flat0 = 27, Foot = 47; var pale = new V3(0.70f, 0.77f, 0.83f); var lit = Mul(pale, Light(f * -1)) * 1.15f; var front = o - f * Out; const int A = 24; float High(float x) => Math.Abs(x) < Flat0 ? Top : Lerp(Top, 3, (Math.Abs(x) - Flat0) / (Foot - Flat0));
        V3 F(float x, float y, float d = 0) => front + r * x + Up * y - f * d; V3 Arch(float an, float more, float d) { float R = BoreAt(Cos(an), Sin(an)) + more; return F(Cos(an) * R, RockMid + Sin(an) * R, d); }
        void Wall(float x0, float y0, float x1, float y1) { float t0 = High(x0), t1 = High(x1); if (t0 < y0 + 0.1f && t1 < y1 + 0.1f) return; var v0 = ras.At(F(x0, t0), x0 / 14, -t0 / 14, lit.X, lit.Y, lit.Z); var v1 = ras.At(F(x1, t1), x1 / 14, -t1 / 14, lit.X, lit.Y, lit.Z); var v2 = ras.At(F(x1, y1), x1 / 14, -y1 / 14, lit.X, lit.Y, lit.Z); var v3 = ras.At(F(x0, y0), x0 / 14, -y0 / 14, lit.X, lit.Y, lit.Z); ras.Quad(ref v0, ref v1, ref v2, ref v3, plate, SkyRaster.TwoSided); }
        for (int i = 0; i < A; i++)
        {
          float a0 = i * 3.14159f / A, a1 = (i + 1) * 3.14159f / A, R0 = BoreAt(Cos(a0), Sin(a0)), R1 = BoreAt(Cos(a1), Sin(a1)); Wall(Cos(a0) * R0, RockMid + Sin(a0) * R0, Cos(a1) * R1, RockMid + Sin(a1) * R1);
          float under = 0.42f + 0.20f * Math.Abs(Cos((a0 + a1) / 2)); Flat(Arch(a0, 0, 0.9f), Arch(a1, 0, 0.9f), Arch(a1, 1.9f, 0.9f), Arch(a0, 1.9f, 0.9f), null, lit * 1.12f, SkyRaster.TwoSided); Flat(Arch(a0, 1.9f, 0.9f), Arch(a1, 1.9f, 0.9f), Arch(a1, 1.9f, 0), Arch(a0, 1.9f, 0), null, lit * 0.8f, SkyRaster.TwoSided); Flat(Arch(a0, 0, 0.9f), Arch(a1, 0, 0.9f), Arch(a1, 0, -Out), Arch(a0, 0, -Out), plate, lit * under, SkyRaster.TwoSided, 0, 0, 0.2f, 1);
          if (i % 2 == 0) Flat(Arch(a0, 0.7f, 1), Arch(a1, 0.7f, 1), Arch(a1, 1.2f, 1), Arch(a0, 1.2f, 1), null, look.Lamp2 * (0.35f + 1.2f * kick), SkyRaster.TwoSided | SkyRaster.Glowing);
        }
        foreach (int sd in new[] { -1, 1 })
        {
          float e = sd * BoreWide; Wall(e, -2, sd * 22.5f, -2); Wall(sd * 22.5f, -2, sd * Flat0, -2); Wall(sd * Flat0, -2, sd * 37, -2); Wall(sd * 37, -2, sd * Foot, -2); foreach (float x in new[] { 22.5f, Flat0 }) Beam(F(sd * x, -2, 0.3f), F(sd * x, Top, 0.3f), 1.6f, 1.2f, null, pale * 1.1f);
          Beam(F(sd * Flat0, Top, 0.2f), F(sd * Foot, 3, 0.2f), 1.8f, 1.3f, null, pale * 1.15f); var soil = Mix(look.Sand, look.RockB, 0.45f); var ground = Mul(soil, Light(Up)); Flat(F(sd * Flat0, Top), F(sd * Foot, 3), F(sd * (Foot + 8), 14, -Out - 4), F(sd * Flat0, Top + 5, -Out - 4), rock, ground, SkyRaster.TwoSided, 0, 0, 1, 0.6f);
          for (int k = 0; k < 5; k++) { float x = sd * (6 + k * 5.2f), y = Top + 0.4f; Beam(F(x, y - 0.6f, -1.5f), F(x, y + 3, -1.5f), 0.3f, 0.3f, wood, new V3(0.62f, 0.50f, 0.34f), 5); if (k < 4) foreach (float u in new[] { 1.5f, 2.8f }) Beam(F(x, y + u, -1.5f), F(x + sd * 5.2f, y + u, -1.5f), 0.22f, 0.22f, wood, new V3(0.62f, 0.50f, 0.34f), 5); }
        }
        { var ground = Mul(Mix(look.Sand, look.RockB, 0.45f), Light(Up)); Flat(F(-Flat0, Top), F(Flat0, Top), F(Flat0, Top + 5, -Out - 4), F(-Flat0, Top + 5, -Out - 4), rock, ground, SkyRaster.TwoSided, 0, 0, 1.6f, 0.6f); } Beam(F(-Flat0 - 0.8f, Top, 0.2f), F(Flat0 + 0.8f, Top, 0.2f), 1.8f, 1.3f, null, pale * 1.15f);
      }
      if (camS > q.Portal - 700)
      {
        // lined and lit like the great tunnel: ribs that play the music, and lamps along the walls
        const int G = 24, I = SkyRaster.TwoSided | SkyRaster.Inside; double s0 = Math.Max(q.Portal, Math.Floor((camS - 12 - q.Portal) / 10) * 10 + q.Portal); var p = ringA; var e = ringB; V3 lastO = new V3(), lastR = new V3();
        for (double s = s0; s <= q.End; s += 10)
        {
          Pose(s, out var o, out float h); o.Y = 0; var r = Side(h); int no = (int)Math.Round((s - q.Portal) / 10); float far = (float)(s - flown), wave = Kick(Math.Max(0, far) / 380), rib = no % 3 == 0 ? 1 : 0.5f, day = Math.Max(Step01(55, 0, (float)(s - q.Portal)), Step01(55, 0, (float)(q.End - s))); var tint = TunnelTint(s); float beam = (float)(met - s);
          var l = new V3(0.08f, 0.09f, 0.115f) + tint * ((0.12f + 0.10f * energy + 0.62f * wave) * rib) + new V3(0.22f, 0.235f, 0.26f) * (rib * rib) + (look.Sky + look.Sun * 0.3f) * (0.6f * day) + new V3(1.1f, 0.85f, 0.5f) * (0.5f * Smooth(beam > 0 ? 1 - beam / 110 : 1 + beam / 45));      // the oncoming headlight on the walls
          V3 W(V3 at, V3 side, float an, float more) { float w = BoreAt(Cos(an), Sin(an)) + more; return at + side * (Cos(an) * w) + Up * Math.Max(Bed - 0.5f, RockMid + Sin(an) * w); }
          for (int j = 0; j <= G; j++) { float an = j * 3.14159f / G; var c = l * (1.1f - 0.25f * Sin(an)); e[j] = ras.At(W(o, r, an, s <= q.Portal ? 0 : 0.7f), no / 3f, j * 3f / G, c.X, c.Y, c.Z); }
          if (s > s0)
          {
            for (int j = 0; j < G; j++) ras.Quad(ref p[j], ref p[j + 1], ref e[j + 1], ref e[j], plate, I); if (no % 2 == 0) foreach (float an in new[] { 0.42f, 1.12f, 2.02f, 2.72f }) Flat(W(lastO, lastR, an, 0.45f), W(o, r, an, 0.45f), W(o, r, an + 0.045f, 0.45f), W(lastO, lastR, an + 0.045f, 0.45f), null, tint * (0.5f + 1.3f * wave) + new V3(0.12f, 0.12f, 0.12f), I | SkyRaster.Glowing);
          }
          if (no % 3 == 0 && no > 0 && s > camS - 2)
          {
            var ff = Fwd(h) * 0.9f; var body = new V3(0.09f, 0.10f, 0.13f) + tint * (0.10f + 0.22f * wave); for (int j = 0; j < G; j++)
            {
              float a0 = j * 3.14159f / G, a1 = (j + 1) * 3.14159f / G; int up = Math.Min(j, G - 1 - j); Flat(W(o, r, a0, 1) - ff, W(o, r, a1, 1) - ff, W(o, r, a1, -0.5f) - ff, W(o, r, a0, -0.5f) - ff, null, body, I); Flat(W(o, r, a0, -0.5f) - ff, W(o, r, a1, -0.5f) - ff, W(o, r, a1, -0.5f) + ff, W(o, r, a0, -0.5f) + ff, null, body * 1.4f, I);
              float lv = Band(1 + up * 3 / 2); lv = (0.08f + 1.35f * lv * lv) * (0.55f + 0.45f * wave + 0.25f * energy); var c = Mix(tint, new V3(1, 1, 1), Clamp(lv - 0.8f, 0, 0.6f)) * (0.12f + lv); float b0 = Lerp(a0, a1, 0.06f), b1 = Lerp(a0, a1, 0.94f); var fg = ff * 1.08f; Flat(W(o, r, b0, 0.75f) - fg, W(o, r, b1, 0.75f) - fg, W(o, r, b1, -0.2f) - fg, W(o, r, b0, -0.2f) - fg, null, c, I | SkyRaster.Glowing);
            }
          }
          lastO = o; lastR = r; var sw = p; p = e; e = sw;
        }
      }
    }

    // ---------------- the viaduct that comes down ----------------
    const int Chunks = 9;
    // Each piece of the deck: when it lets go, and where it is by now. The ones over the plane hold out longest.
    void ChunkAt(Bridge b, int i, out float x, out float y, out float turn, out float since)
    {
      float x0 = (i - Chunks / 2) * 7f, h = Hash((int)(b.S % 971), i); since = (Math.Abs(x0) < 8 ? 0.58f + 0.05f * h : 0.36f + Math.Abs(x0) * 0.045f + 0.12f * h) - ToGo(b.S); float t = Math.Max(0, since); x = x0 + Math.Sign(x0) * t * 1.5f; y = b.Y - 31 * t * t; turn = (h - 0.5f) * 2.2f * t;
    }
    void DrawCollapse(Bridge b, float wl, float wr, Func<float, float, float, V3> P)
    {
      var stone = Mix(look.RockC, new V3(0.7f, 0.68f, 0.64f), 0.5f); float Y = b.Y; foreach (int s in new[] { -1, 1 })
      {
        float end = s < 0 ? wl : wr; Beam(P(s * 31.5f, Y, 0), P(end, Y, 0), 12, 5, brick, stone, 11); if (Math.Abs(end) > 36) Beam(P(s * 37, -6, 0), P(s * 37, Y - 1, 0), 11, 7, brick, stone, 11); if (Math.Abs(end) > 63) Beam(P(s * 63, -6, 0), P(s * 63, Y - 1, 0), 11, 7, brick, stone, 11);
      }
      for (int i = 0; i < Chunks; i++)
      {
        ChunkAt(b, i, out float x, out float y, out float turn, out float since); if (y < -8) continue; float high = 4 + 0.10f * Math.Abs(i - Chunks / 2) * Math.Abs(i - Chunks / 2) * 3, c = 3.4f * Cos(turn), n = 3.4f * Sin(turn), shake = since > -0.35f && since < 0 ? 0.15f * Sin(time * 70 + i) : 0; Beam(P(x - c, y - n + shake - (high - 5) / 2, since > 0 ? turn : 0), P(x + c, y + n + shake - (high - 5) / 2, since > 0 ? -turn : 0), 12, high, brick, stone * (0.92f + 0.12f * Hash(i, 4)), 11);
        if (since > 0) for (int k = 0; k < 3; k++) { float hx = Hash(i, k + 30) - 0.5f; Lump(P(x + hx * 9 + hx * 6 * since, y + 6 * hx + 8 * since * Hash(k, i), (Hash(i * 3, k) - 0.5f) * 16), 0.6f + Hash(k, i + 7), i * 9 + k, since * 7); }
      }
    }
    void CollapseDust(Bridge b, V3 o, V3 r, V3 f)
    {
      var white = look.Sky * 1.05f + look.Sun * 0.45f; var dust = Mix(look.RockC, look.Sand, 0.5f); dust = Mul(dust, look.Sky + look.Sun * 0.4f);
      for (int i = 0; i < Chunks; i++)
      {
        ChunkAt(b, i, out float x, out float y, out _, out float t); if (t > 0 && t < 1.6f) for (int k = 0; k < 3; k++) Bill(o + r * (x + (k - 1) * 3) + Up * (b.Y - 14 * t + k * 2), 4 + 9 * t, 3 + 7 * t, puff, dust, 0.5f * (1 - t / 1.6f) * Math.Min(1, t * 8), false, i + k);
        float hit = t - (float)Math.Sqrt(b.Y / 31); if (hit > 0 && hit < 1.2f) for (int k = 0; k < 4; k++) Bill(o + r * (x + (k - 1.5f) * 2) + Up * ((10 + 7 * k) * hit * (1.9f - 1.5f * hit)), 2.5f + 5 * hit, 4 + 6 * hit, puff, white, 0.8f * (1 - hit / 1.2f), false, k);
      }
    }

    // ---------------- in the tunnel ----------------
    void MakeFan(Zone z, double at) { turnWay = -turnWay; z.Gates.Add(new Gate { S = at, Fan = true, N = 3, Dist = 14, Hole = 8, Ang = Rnd(0, 6), Dir = turnWay }); if (!z.Marks.ContainsKey("fan")) z.Marks["fan"] = at - 270; }
    void DrawFan(Gate g)
    {
      const int I = SkyRaster.TwoSided | SkyRaster.Inside, K = 6; Pose(g.S, out var o, out float h); var r = Side(h); var f = Fwd(h); if (!ras.Sees(o, Bore)) return; var tint = TunnelTint(g.S); var steel = new V3(0.50f, 0.52f, 0.56f) + tint * (0.08f + 0.2f * kick);
      V3 D(float a) => r * Cos(a) + Up * Sin(a);
      Washer(o - f * 5, r, Bore - 2.2f, Bore + 0.4f, plate, steel * 0.8f, 0, 30); Washer(o - f * 5.2f, r, Bore - 1.5f, Bore - 0.8f, null, look.Lamp2 * (0.5f + 0.9f * kick), SkyRaster.Glowing, 30);
      for (int b = 0; b < g.N; b++)
      {
        float mid = g.AngleOf(b) + (float)Math.PI / g.N * g.Dir; for (int k = 0; k < K; k++)
        {
          // each blade twists towards its tip and sweeps back
          float u0 = k / (float)K, u1 = (k + 1) / (float)K, r0 = Lerp(3.5f, Bore - 2.4f, u0), r1 = Lerp(3.5f, Bore - 2.4f, u1), h0 = 0.44f - 0.10f * u0, h1 = 0.44f - 0.10f * u1, p0 = Lerp(4.2f, 2.2f, u0), p1 = Lerp(4.2f, 2.2f, u1); var paint = k == K - 1 ? new V3(0.95f, 0.68f, 0.12f) : steel; float sh = 0.75f + 0.3f * D(mid).Y;
          V3 Q(float rr, float a, float d) => o + D(mid + a * g.Dir) * rr + f * d; Flat(Q(r0, h0, -p0), Q(r1, h1, -p1), Q(r1, 0, -0.4f), Q(r0, 0, -0.4f), plate, paint * (sh * 1.15f), I, u0, 0, u1, 0.5f); Flat(Q(r0, 0, -0.4f), Q(r1, 0, -0.4f), Q(r1, -h1, p1), Q(r0, -h0, p0), plate, paint * (sh * 0.75f), I, u0, 0.5f, u1, 1); Flat(Q(r0, h0, -p0), Q(r1, h1, -p1), Q(r1, h1, -p1 + 1), Q(r0, h0, -p0 + 1), null, look.Lamp * (0.3f + 1.1f * kick), I | SkyRaster.Glowing);
        }
      }
      for (int k = 0; k < 4; k++) Washer(o - f * (4 + k * 1.1f), r, 3.9f - k * 1.15f - 1.15f < 0 ? 0 : 3.9f - k * 1.15f - 1.15f, 3.9f - k * 1.0f, plate, steel * (0.8f + 0.1f * k), 0, 14, g.AngleOf(0)); Washer(o - f * 8.1f, r, 0, 0.8f, null, look.Lamp2 * (0.6f + kick), SkyRaster.Glowing, 10);
    }

    // ---------------- checks for the tests ----------------
    static int slots, rolled, races, falls; static float slotRoom = 99, rockRoom = 99, boreRoom = 99, fallRoom = 99, trainRoom = 99, trainCam = 99, bedRoom = 99, paceLo = 999, paceHi; double raceV; float raceT;
    public static string TrickLog() => $"slot {slots}: {slotRoom:0.0} m, slide {rolled}: {rockRoom:0.0} camera {rockCam:0.0}, falls {behinds}: {behindRoom:0.0} camera {behindCam:0.0}, wreck {wrecks}: {wreckRoom:0.0} camera {wreckCam:0.0}, race {races}: bore {boreRoom:0.0} track {bedRoom:0.0} trains {trainRoom:0.0} camera {trainCam:0.0}, train speed {paceLo:0}-{paceHi:0} m/s, collapse {falls}: {fallRoom:0.0}, " + HazardLog();
    void CheckTricks(double was)
    {
      const float Wing = 7.3f, Fat = 1.5f; float b = bank + roll, wx = Math.Abs(Cos(b)) * Wing + Math.Abs(Sin(b)) * Fat; bool At2(double s) => s > was && s <= flown; bool Near2(double s) => flown > s - 9 && flown < s + 11;
      foreach (var z in zones)
      {
        if (z.Slot != null) { if (At2(z.Slot.S0)) slots++; if (flown > z.Slot.S0 - 9 && flown < z.Slot.S1 + 9) slotRoom = Math.Min(slotRoom, SlotHalf - Math.Abs(ox) - wx - 8 * Math.Abs(Sin(drift))); if (camS > z.Slot.S0 && camS < z.Slot.S1) { Passed(camS, out float hx, out _); slotRoom = Math.Min(slotRoom, SlotHalf - Math.Abs(hx * 0.8f + camSide) - 0.6f); } }
        CheckBig(z, was, wx, b); CheckHazards(z, was, wx, b); CheckHeads(z, was); CheckLeap(z, was);
        if (z.Race != null) { var q = z.Race; if (At2(q.Portal)) races++; if (flown > q.Portal - 5 && flown < q.End) { float wy = Math.Abs(Sin(b)) * Wing + Math.Abs(Cos(b)) * Fat, tilt = Math.Sign(Sin(b) * Cos(b)); foreach (int k in new[] { -1, 1 }) boreRoom = Math.Min(boreRoom, BoreRoom(ox + k * wx, pos.Y - RockMid - k * tilt * wy)); bedRoom = Math.Min(bedRoom, pos.Y - wy - 3.1f); } if (camS > q.Portal && camS < q.End) { Pose(camS, out var o, out float ch); var e = eye - o; float x = V3.Dot(e, Side(ch)), y = eye.Y - RockMid; boreRoom = Math.Min(boreRoom, BoreRoom(x, y)); }
          double nose = flown + Lead(q), met = Oncoming(q); void Pass(double a, double c, int k) { if (a < flown + 9 && c > flown - 9) trainRoom = Math.Min(trainRoom, Math.Abs(LineX(q, flown) + k * q.Side * Rails2 - ox) - 2.2f - wx); if (a < camS + 1 && c > camS - 1) { Pose(camS, out var o, out float ch); trainCam = Math.Min(trainCam, Math.Max(Math.Abs(V3.Dot(eye - o, Side(ch)) - LineX(q, camS) - k * q.Side * Rails2) - 2.2f, eye.Y - 10.3f)); } }
          if (flown > q.S0 && flown < q.End) { Pass(nose - 125, nose, 1); Pass(met, met + 125, -1); if (raceV > 0 && time > raceT) { float v = (float)((nose - raceV) / (time - raceT)); paceLo = Math.Min(paceLo, v); paceHi = Math.Max(paceHi, v); } raceV = nose; raceT = time; } }
        foreach (var g in z.Bridges) if (g.Kind == 8) { if (At2(g.S)) falls++; if (Near2(g.S)) for (int i = 0; i < Chunks; i++) { ChunkAt(g, i, out float x, out float y, out _, out _); fallRoom = Math.Min(fallRoom, Math.Max(Math.Abs(x - ox) - 3.6f - wx, Math.Abs(y - pos.Y) - 5 - Math.Abs(Sin(b)) * Wing - Fat)); } }
      }
    }
  }
}
