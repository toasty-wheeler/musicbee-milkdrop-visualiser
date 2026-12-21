using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The canyon: rock walls, river, bridges, monorails with trains, waterfalls, the cliff at the coast and the tunnel mouth.
  public sealed partial class CanyonRun
  {
    sealed class Bridge { public double S; public float Y; public int Kind; public bool Low => Kind == 3; public float TrainAt; }
    sealed class Rail { public double S0, S1; public int Side; public float Y; public readonly List<Train> Trains = new List<Train>(); }
    sealed class Train { public double S; public float V; public int Cars, Paint; }
    sealed class Fall { public double S; public int Side; }

    void MakeCanyon(Zone z)
    {
      double s = z.S0 + (zoneNo == 1 ? 260 : 380); int turns = 9;
      for (int i = 0; i < turns; i++)
      {
        bool tight = i % 3 != 2;                                          // two hairpins, then a long sweep to breathe
        double e = tight ? AddTurn(z, s, Rnd(1.0f, 1.5f), Rnd(125, 150)) : AddTurn(z, s, Rnd(0.5f, 0.8f), Rnd(300, 380));
        double gap = Rnd(130, 260);
        // what stands in the straight after the bend, and halfway through the sweeps
        int what = rnd.Next(5); z.Bridges.Add(new Bridge { S = e + gap * 0.55, Kind = what, Y = what == 3 ? 10 : what == 0 ? 50 : what == 1 ? 46 : what == 2 ? 52 : 62, TrainAt = Rnd(-300, 100) });
        if (!tight) { int w2 = rnd.Next(3); z.Bridges.Add(new Bridge { S = (s + e) / 2, Kind = w2, Y = 54, TrainAt = Rnd(-300, 100) }); }
        if (rnd.Next(5) < 3) z.Falls.Add(new Fall { S = s + (e - s) * 0.62, Side = z.Turns[z.Turns.Count - 1].Angle > 0 ? -1 : 1 });      // on the outside of the bend, where you look
        s = e + gap;
      }
      z.S1 = Math.Ceiling((s + 420) / Step) * Step;
      z.Height.Add((z.S0, 17)); z.Height.Add((z.S0 + 900, 24)); z.Height.Add((z.S0 + 2000, 18)); z.Height.Add((z.S1 - 700, 24)); z.Height.Add((z.S1 - 60, 36));
      // monorails: two long stretches, on different sides
      int side = rnd.Next(2) * 2 - 1; double len = z.S1 - z.S0;
      z.Rails.Add(new Rail { S0 = z.S0 + 160, S1 = z.S0 + len * 0.47, Side = side, Y = 19 }); z.Rails.Add(new Rail { S0 = z.S0 + len * 0.52, S1 = z.S1 - 420, Side = -side, Y = 22 });
    }

    // ---------------- the walls ----------------
    const int Rows = 14; static readonly float[] rowUp = { 0, 0, 0, 0, 0.10f, 0.27f, 0.42f, 0.46f, 0.66f, 0.80f, 0.84f, 1, 1.03f, 1.05f }, rowOut = { 0, 0, 0, 0, 6, 8, 10, 23, 26, 28, 42, 45, 78, 170 }, rowBulge = { 0, 0, 0, 0, 0.3f, 0.6f, 0.75f, 0.6f, 1, 1.05f, 0.7f, 0.85f, 0.7f, 0.3f };

    float Half(double s, int side) => 41 + 11 * Noise((float)(s / 170), side * 7 + 40);
    float Tall(double s, int side) => 105 + 75 * Noise((float)(s / 310), side * 3 + 50);

    void Shape(Node n)
    {
      if (n.P != null) return;
      n.P = new V3[Rows * 2]; n.V = new float[Rows * 2]; var r = Side(n.H); float s = (float)(n.S % 100000);
      for (int k = 0; k < 2; k++)
      {
        int side = k * 2 - 1; float half = Half(n.S, side), tall = Tall(n.S, side), v = 0, px = 0, py = 0;
        if (k == 0) n.HalfL = half; else n.HalfR = half;
        float ridge = 1 - Math.Abs(Noise(s / 47, side * 11 + 20) * 2 - 1); ridge = ridge * ridge * 17 + 7 * Noise(s / 19, side * 5 + 70);
        float inner = n.K * side > 0 ? 0.9f / Math.Abs(n.K) : 9999;          // on the inside of a tight bend the land can't reach past the bend's centre
        for (int j = 0; j < Rows; j++)
        {
          float x, y, jig = Noise(s / 23, j * 3.7f + side * 31) - 0.5f;
          switch (j)
          {
            case 0: x = half * 0.34f; y = -5; break;
            case 1: x = half * (0.6f + 0.2f * jig); y = -1.4f; break;
            case 2: x = half * (0.8f + 0.1f * jig); y = 1.4f + 3 * (jig + 0.5f); break;
            case 3: x = half; y = 5 + 4 * jig; break;
            default: x = half + rowOut[j] + rowBulge[j] * ridge + 5 * jig * (j < 12 ? 1 : 4); y = 5 + (tall - 5) * rowUp[j] + (j < 11 ? 5 : 12) * jig; break;
          }
          x = Math.Min(x, inner);
          v += (float)Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)); px = x; py = y;
          int i = k * Rows + j; n.P[i] = r * (x * side) + new V3(0, y - n.Y, 0); n.V[i] = v / 42;
        }
      }
    }

    // Colour and light for each corner, worked out once: strata by height, the sun, and the shadow the far wall throws.
    void Shine(Node n, Node a, Node b)
    {
      if (n.Lit) return; n.Lit = true; if (n.L == null) n.L = new V3[Rows * 2];
      if (a.P == null || a.Zone != n.Zone) a = n; if (b.P == null || b.Zone != n.Zone) b = n;
      var ab = new V3((float)(b.X - a.X), b.Y - a.Y, (float)(b.Z - a.Z)); var r = Side(n.H); float across = V3.Dot(sunDir, r);
      for (int k = 0; k < 2; k++) for (int j = 0; j < Rows; j++)
        {
          int i = k * Rows + j, i0 = k * Rows + Math.Max(0, j - 1), i1 = k * Rows + Math.Min(Rows - 1, j + 1); int side = k * 2 - 1;
          var along = b.P[i] + ab - a.P[i]; var up = n.P[i1] - n.P[i0]; var nrm = V3.Cross(along, up).Norm() * -side; if (nrm.Y < 0 && j > 9) nrm = nrm * -1;
          var p = n.P[i]; float y = p.Y + n.Y, x = p.X * r.X + p.Z * r.Z;
          float lit = 1; if (Math.Abs(across) > 0.03f)
          {
            float sg = Math.Sign(across), wall = Tall(n.S, (int)sg), rim = sg * (Half(n.S, (int)sg) + 48), hit = y + (rim - x) * sg / Math.Abs(across) * sunDir.Y;
            if ((rim - x) * sg > 4) lit = Step01(wall - 10, wall + 14, hit);
          }
          float band = Noise(y / 13f + 1.2f * Noise((float)(n.S % 100000) / 160, 5), 60 + z0(n)), band2 = Noise(y / 5f, 90);
          var c = Mix(look.RockA, look.RockB, Smooth(band * 1.6f - 0.3f)); c = Mix(c, look.RockC, Smooth(band2 * 2.2f - 1.2f) * 0.6f);
          float flat = Clamp(nrm.Y * 2 - 0.6f, 0, 1); c = Mix(c, Mix(look.Sand, look.RockC, 0.4f), flat * 0.8f); if (j < 3) c = look.Sand * (j == 0 ? 0.6f : j == 1 ? 0.75f : 0.95f);
          float shade = j < 4 ? 0.8f : 0.80f + 0.25f * Math.Min(1, y / 90);        // darker down in the canyon
          n.L[i] = Mul(c, Light(nrm, lit)) * (1.45f * shade);
        }
      float z0(Node q) => q.Zone.Seed % 7;
    }

    readonly SkyVert[] ringA = new SkyVert[64], ringB = new SkyVert[64];
    void CanyonStrip(Node n, SkyVert[] to, Node a, Node b)
    {
      Shine(n, a, b); var o = Base(n); float u = (float)(n.S % 4200 / 42);
      for (int i = 0; i < Rows * 2; i++) { var l = n.L[i]; to[i] = ras.At(o + n.P[i], u, n.V[i], l.X, l.Y, l.Z); }
    }

    void DrawCanyon(Zone z, long from, long to)
    {
      long a = Math.Max(from, (long)(z.S0 / Step)), b = Math.Min(to, (long)(z.S1 / Step)); if (a >= b) return;
      for (long i = a - 1; i <= b + 1; i++) { var n = At(Math.Max(i, first)); if (n.Zone == z || n.S == z.S1) Shape(n); }
      Node Cl(long i) => At(Math.Max(first, Math.Max(a, Math.Min(b, i))));
      CanyonStrip(Cl(a), ringA, Cl(a - 1), Cl(a + 1)); var p = ringA; var q = ringB;
      for (long i = a; i < b; i++)
      {
        var n = Cl(i + 1); CanyonStrip(n, q, Cl(i), Cl(i + 2)); float back = i - a > 0 && n.S % 4200 < Step ? 100 : 0;     // the picture's place starts over
        if (back > 0) for (int j = 0; j < Rows * 2; j++) q[j].U += back;
        if (ras.Sees(Base(n), 230))
        {
          for (int j = 0; j + 1 < Rows; j++)
          {
            var t = j < 3 ? sand : rock;
            ras.Quad(ref p[Rows + j], ref p[Rows + j + 1], ref q[Rows + j + 1], ref q[Rows + j], t, SkyRaster.TwoSided); ras.Quad(ref p[j], ref p[j + 1], ref q[j + 1], ref q[j], t, SkyRaster.TwoSided);
          }
          ras.Quad(ref p[0], ref p[Rows], ref q[Rows], ref q[0], sand, SkyRaster.TwoSided);
        }
        if (back > 0) for (int j = 0; j < Rows * 2; j++) q[j].U -= back;
        var sw = p; p = q; q = sw;
      }
      if (from * Step < z.S0 + 10 && z.S0 > 0) Coast(z);
      if (to * Step >= z.S1) Facade(z);
      Beacons(z, a, b);
      foreach (var r in z.Rails) if (r.S1 > camS && r.S0 < camS + OutView) DrawRail(r);
      foreach (var g in z.Bridges) if (g.S > camS - 30 && g.S < camS + OutView) DrawBridge(g);
    }

    // Channel markers along both banks: the beat runs away down them.
    void Beacons(Zone z, long a, long b)
    {
      for (long i = (a / 5 + 1) * 5; i < b; i += 5)
      {
        var n = At(i); if (n.P == null) continue; var o = Base(n); float l = 0.30f + 1.5f * Kick((float)(n.S - flown) / 420) + (look.Night ? 0.4f : 0);
        for (int k = 0; k < 2; k++) { var p = o + n.P[k * Rows + 2]; Beam(p - Up, p + Up * 3.2f, 0.35f, 0.35f, null, new V3(0.16f, 0.17f, 0.2f)); Beam(p + Up * 3.2f, p + Up * 4.6f, 0.8f, 0.8f, null, (k == 0 ? look.Lamp2 : look.Lamp) * l, 12, SkyRaster.Glowing, 1, false); }
      }
    }

    // The cliffs on both sides of the canyon's mouth, seen from the sea.
    void Coast(Zone z)
    {
      var n = At((long)(z.S0 / Step)); if (n.P == null) Shape(n); Shine(n, n, At((long)(z.S0 / Step) + 1)); var r = Side(n.H); var f = Fwd(n.H); var o = Base(n);
      const int Cols = 26;
      for (int k = 0; k < 2; k++)
      {
        int side = k * 2 - 1; V3 Pt(int c, int j)
        {
          int i = k * Rows + j; if (c == 0) return n.P[i];
          float d = c * 24 + c * c * 3.2f, jig = Noise(c * 0.9f, j * 2.1f + side * 13 + z.Seed), ridge = Noise(c * 0.55f, side * 9 + z.Seed);
          float dep = j < 3 ? -26 + j * 9 : rowOut[j] * 0.9f; float tall = Lerp(Tall(z.S0, side) * (1 + 0.04f * Math.Min(c, 4)), 70 + 120 * Noise(c * 0.31f + 3, side * 17 + z.Seed), Step01(5, 13, c)), y = j < 4 ? -6 + j * 3.5f : 5 + (tall - 5) * rowUp[j] + 6 * jig;
          return r * (V3.Dot(n.P[i], r) + d * side) + f * (dep + 30 * ridge * rowBulge[j] + 14 * jig + c * 3f) + Up * (y - n.Y);
        }
        for (int c = 0; c < Cols; c++)
        {
          var v0 = ringA; var v1 = ringB;
          for (int j = 0; j < Rows; j++) for (int e = 0; e < 2; e++)
            {
              var p = Pt(c + e, j); var nrm = V3.Cross(Pt(c + e + 1, j) - p, Pt(c + e, Math.Min(Rows - 1, j + 1)) - (j == Rows - 1 ? Pt(c + e, j - 1) : p)).Norm(); if (V3.Dot(nrm, f) > 0) nrm = nrm * -1; if (nrm.Y < 0) nrm.Y *= -0.5f;
              float y = p.Y + n.Y; var col = Mix(look.RockA, look.RockB, Smooth(Noise(y / 8.5f, 60 + z.Seed % 7) * 1.6f - 0.3f)); col = Mix(col, look.Sand, Clamp(nrm.Y * 2 - 0.6f, 0, 1) * 0.8f);
              var l = Mul(col, Light(nrm)) * 1.2f; (e == 0 ? v0 : v1)[j] = ras.At(o + p, (c + e) * 0.9f, y / 42 + rowOut[j] / 60, l.X, l.Y, l.Z);
            }
          for (int j = 0; j + 1 < Rows; j++) ras.Quad(ref v0[j], ref v0[j + 1], ref v1[j + 1], ref v1[j], rock, SkyRaster.TwoSided);
        }
      }
    }

    // The canyon ends in a great dam with the tunnel's mouth in it.
    void Facade(Zone z)
    {
      Pose(z.S1, out var o, out float h); var r = Side(h); var f = Fwd(h); float R = Bore + 1.5f; const int N = 40;
      SkyVert[] rim = ringA, mid = ringB; var paint = new V3(0.62f, 0.64f, 0.66f); var l = Mul(paint, Light(f * -1));
      for (int i = 0; i <= N; i++)
      {
        float a = i * (float)Math.PI * 2 / N, c = Cos(a), s = Sin(a), t = Math.Min(230 / Math.Max(1e-3f, Math.Abs(c)), (s > 0 ? 175 : 60) / Math.Max(1e-3f, Math.Abs(s)));
        V3 P(float d) => o + r * (c * d) + Up * (s * d) - f * 1.5f;
        rim[i] = ras.At(P(R), c * R / 30, s * R / 30, l.X, l.Y, l.Z); float m = Math.Min(t, 60); mid[i] = ras.At(P(m), c * m / 30, s * m / 30, l.X, l.Y, l.Z);
        var far = ras.At(P(t), c * t / 30, s * t / 30, l.X * 0.8f, l.Y * 0.8f, l.Z * 0.8f);
        if (i > 0) { ras.Quad(ref rim[i - 1], ref mid[i - 1], ref mid[i], ref rim[i], panel, SkyRaster.TwoSided); ras.Quad(ref mid[i - 1], ref lastFar, ref far, ref mid[i], panel, SkyRaster.TwoSided); }
        lastFar = far;
      }
      // collar and running lights around the mouth
      for (int i = 0; i < N; i++)
      {
        float a0 = i * (float)Math.PI * 2 / N, a1 = (i + 1) * (float)Math.PI * 2 / N; V3 D(float a) => r * Cos(a) + Up * Sin(a);
        var m0 = D(a0); var m1 = D(a1); var cl = Mul(new V3(0.35f, 0.37f, 0.4f), Light(m0 * -1 - f));
        Flat(o + m0 * (R + 5) - f * 7, o + m1 * (R + 5) - f * 7, o + m1 * (R - 1) - f * 7, o + m0 * (R - 1) - f * 7, plate, cl, SkyRaster.TwoSided); Flat(o + m0 * (R + 5) - f * 7, o + m1 * (R + 5) - f * 7, o + m1 * (R + 5), o + m0 * (R + 5), plate, cl, SkyRaster.TwoSided); Flat(o + m0 * (R - 1) - f * 7, o + m1 * (R - 1) - f * 7, o + m1 * (R - 1), o + m0 * (R - 1), plate, cl * 0.5f, SkyRaster.TwoSided);
        bool on = ((i / 2 - beatNo) % 5 + 5) % 5 == 0; var lamp = (i % 2 == 0) ? look.Lamp2 * (on ? 1.3f : 0.35f) : look.Lamp * (0.35f + kick);
        Flat(o + m0 * (R + 3.2f) - f * 7.2f, o + m1 * (R + 3.2f) - f * 7.2f, o + m1 * (R + 1.4f) - f * 7.2f, o + m0 * (R + 1.4f) - f * 7.2f, null, lamp, SkyRaster.TwoSided | SkyRaster.Glowing);
      }
      // buttresses
      for (int i = -4; i <= 4; i++) if (Math.Abs(i) > 0) { float x = i * 44 + Math.Sign(i) * 8; Beam(o + r * x - Up * 60 - f * 14, o + r * x + Up * 165 - f * 3, 9, 12, panel, paint, 30); }
      Beam(o - r * 230 + Up * 172 - f * 6, o + r * 230 + Up * 172 - f * 6, 16, 9, panel, paint, 30);
    }
    SkyVert lastFar;

    // ---------------- bridges ----------------
    void DrawBridge(Bridge b)
    {
      Pose(b.S, out var o, out float h); var r = Side(h); var f = Fwd(h); o.Y = 0; var n = At((long)(b.S / Step)); float wl = -(n.HalfL + 62), wr = n.HalfR + 62;
      if (!ras.Sees(o + Up * 40, 150)) return;
      V3 P(float x, float y, float d = 0) => o + r * x + Up * y + f * d; float Y = b.Y; var steel = b.S % 3 < 1.5 ? new V3(0.72f, 0.26f, 0.16f) : new V3(0.45f, 0.52f, 0.56f); var stone = Mix(look.RockC, new V3(0.7f, 0.68f, 0.64f), 0.5f);
      switch (b.Kind)
      {
        case 0:                                                            // steel truss with trains crossing
          Beam(P(wl, Y), P(wr, Y), 11, 2.2f, panel, new V3(0.5f, 0.5f, 0.52f), 14);
          for (int s = -1; s <= 1; s += 2)
          {
            var c = Mul(steel, Light(f * -1)) * 1.25f; for (float x = wl; x < wr; x += 13) Flat(P(x, Y + 11, s * 5.5f), P(x + 13, Y + 11, s * 5.5f), P(x + 13, Y + 1, s * 5.5f), P(x, Y + 1, s * 5.5f), lattice, c, SkyRaster.TwoSided | SkyRaster.Cut);
            Beam(P(wl, Y + 11, s * 5.5f), P(wr, Y + 11, s * 5.5f), 1, 1, plate, steel);
            foreach (float x in new[] { -34f, 34f }) { Beam(P(x * 1.12f, -6, s * 6.5f), P(x, Y - 1, s * 4.5f), 2.4f, 2.4f, plate, steel); }
          }
          foreach (float x in new[] { -34f, 34f }) for (float y = 6; y < Y - 6; y += 13) { Beam(P(x * 1.09f, y, -6), P(x * 1.05f, y + 12, 6), 0.9f, 0.9f, plate, steel); Beam(P(x * 1.09f, y, 6), P(x * 1.05f, y + 12, -6), 0.9f, 0.9f, plate, steel); }
          { float at = (float)((b.TrainAt + time * 42) % 420) - 190; for (int c = 0; c < 6; c++) { float x0 = at - c * 21; if (x0 - 20 < wl - 20 || x0 > wr + 20) continue; Car(P(x0 - 20, Y + 1.4f), P(x0, Y + 1.4f), c == 5, c == 0, c, 1); } }
          break;
        case 1:                                                            // stone viaduct
          Beam(P(wl, Y), P(wr, Y), 13, 3, brick, stone, 11); Beam(P(wl, Y + 2.4f, 6), P(wr, Y + 2.4f, 6), 0.8f, 2, brick, stone, 11); Beam(P(wl, Y + 2.4f, -6), P(wr, Y + 2.4f, -6), 0.8f, 2, brick, stone, 11);
          Arch(-33, 33, 30); Arch(33, 63, 20); Arch(-63, -33, 20); Arch(63, 93, 20); Arch(-93, -63, 20);
          foreach (float x in new[] { -63f, -33f, 33f, 63f }) if (x > wl && x < wr) Beam(P(x, -6), P(x, Y - 1), 12, 6.4f, brick, stone, 11);
          break;
        case 2:                                                            // cable-stayed, lit to the music
          Beam(P(wl, Y), P(wr, Y), 14, 1.8f, panel, new V3(0.75f, 0.77f, 0.8f), 14);
          for (int s = -1; s <= 1; s += 2)
          {
            Flat(P(wl, Y + 0.7f, s * 7.05f), P(wr, Y + 0.7f, s * 7.05f), P(wr, Y - 0.5f, s * 7.05f), P(wl, Y - 0.5f, s * 7.05f), null, look.Lamp * (0.5f + 0.9f * kick), SkyRaster.TwoSided | SkyRaster.Glowing);
            float x = s * 35; Beam(P(x, -6, -9), P(x, Y + 62), 4, 4, panel, new V3(0.8f, 0.82f, 0.85f), 14); Beam(P(x, -6, 9), P(x, Y + 62), 4, 4, panel, new V3(0.8f, 0.82f, 0.85f), 14); Beam(P(x, Y + 58), P(x, Y + 74), 4.5f, 4.5f, panel, new V3(0.8f, 0.82f, 0.85f), 14);
            for (int c = 1; c <= 7; c++) { float l = 0.35f + 1.1f * Band(c * 2); var cc = Mix(new V3(0.7f, 0.72f, 0.75f), look.Lamp2, Math.Min(1, l * 0.7f)) * (0.6f + 0.6f * l); foreach (int q in new[] { -1, 1 }) { float to = x + q * c * 4.9f; Beam(P(x, Y + 30 + c * 4.2f), P(to, Y + 1), 0.45f, 0.45f, null, cc, 12, SkyRaster.Glowing, 1, false); } }
          }
          break;
        case 3:                                                            // low road bridge: hop over it
          Beam(P(wl, Y), P(wr, Y), 12, 2, panel, new V3(0.6f, 0.6f, 0.62f), 14); for (float x = -40; x <= 40; x += 16) Beam(P(x, -6), P(x, Y), 9, 2.4f, panel, new V3(0.55f, 0.55f, 0.57f), 14);
          for (float x = -48; x <= 48; x += 12) { Beam(P(x, Y, 5.5f), P(x, Y + 6, 5.5f), 0.3f, 0.3f, null, new V3(0.25f, 0.27f, 0.3f)); Beam(P(x - 0.8f, Y + 6, 5), P(x + 0.8f, Y + 6, 5), 0.8f, 0.5f, null, look.Lamp2 * (0.7f + 0.8f * kick), 12, SkyRaster.Glowing, 1, false); }
          break;
        default:                                                           // a natural arch of rock
          const int Q = 20; var c0 = ringA; var c1 = ringB;
          for (int i = 0; i <= Q; i++)
          {
            float a = (float)Math.PI * i / Q, x = Cos(a) * (n.HalfR + 22), y = Sin(a) * (Y + 8) + 4, fat = 9 + 11 * (float)Math.Pow(Math.Abs(Cos(a)), 2) + 4 * Noise(i * 0.8f, (float)(b.S % 91)); var outw = r * Cos(a) + Up * Sin(a);
            for (int j = 0; j <= 8; j++) { float q = j * (float)Math.PI / 4; var nn = outw * Cos(q) + f * Sin(q); var c = Mul(Mix(look.RockA, look.RockB, Noise(y / 8.5f, 61)), Light(nn, 0.8f)) * 1.2f; var p = P(x, y) + nn * (fat * (0.85f + 0.3f * Noise(i * 0.9f, j % 8 * 1.7f))); c1[j] = ras.At(p, i * 0.35f, j * 0.3f, c.X, c.Y, c.Z); }
            if (i > 0) for (int j = 0; j < 8; j++) ras.Quad(ref c0[j], ref c0[j + 1], ref c1[j + 1], ref c1[j], rock, SkyRaster.TwoSided);
            var sw = c0; c0 = c1; c1 = sw;
          }
          break;
      }
      void Arch(float x0, float x1, float rise)
      {
        if (x1 < wl || x0 > wr) return; const int K = 10; var lf = Mul(stone, Light(f * -1)) * 1.1f; var lu = Mul(stone, Light(Up * -1)); float half = (x1 - x0) / 2 - 3, cx = (x0 + x1) / 2;
        for (int i = 0; i < K; i++)
        {
          float a0 = (float)Math.PI * i / K, a1 = (float)Math.PI * (i + 1) / K, xa = cx - Cos(a0) * half, xb = cx - Cos(a1) * half, ya = Y - 3 - rise + Sin(a0) * rise, yb = Y - 3 - rise + Sin(a1) * rise;
          for (int s = -1; s <= 1; s += 2) Flat(P(xa, Y, s * 6), P(xb, Y, s * 6), P(xb, yb, s * 6), P(xa, ya, s * 6), brick, lf, SkyRaster.TwoSided, xa / 16, 0, xb / 16, (Y - ya) / 16);
          Flat(P(xa, ya, -6), P(xb, yb, -6), P(xb, yb, 6), P(xa, ya, 6), brick, lu, SkyRaster.TwoSided, 0, 0, 0.3f, 0.75f);
        }
      }
    }

    // ---------------- monorail ----------------
    // The line leaves the rock at one end and goes back into it at the other.
    float RailX(Rail r, double s) { float e = Math.Max(1 - (float)((s - r.S0) / 130), 1 - (float)((r.S1 - s) / 130)); return r.Side * (25 + 62 * Smooth(e)); }
    V3 RailAt(Rail r, double s) { Pose(s, out var p, out float h); var q = p + Side(h) * RailX(r, s); q.Y = r.Y; return q; }

    void DrawRail(Rail r)
    {
      double a = Math.Max(r.S0, Math.Floor((camS - 30) / 20) * 20), b = Math.Min(r.S1, camS + 950); var paint = new V3(0.68f, 0.7f, 0.72f); if (a >= b) return;
      var p = RailAt(r, a);
      for (double s = a; s < b; s += 20)
      {
        var q = RailAt(r, s + 20); Beam(p, q, 2.6f, 2.4f, panel, paint, 14);
        var up = Up * 0.05f; Beam(p + up * 26, q + up * 26, 0.5f, 0.3f, null, look.Lamp * (0.25f + 1.1f * Kick((float)(s - flown) / 700)), 12, SkyRaster.Glowing, 1, false);
        if ((long)(s / 20) % 2 == 0 && Math.Abs(RailX(r, s)) < 50) { Beam(new V3(p.X, -6, p.Z), p, 3, 3, panel, paint * 0.9f, 14); Beam(p - Up * 2.2f, p - Up * 1, 5, 5, panel, paint * 0.9f, 14); }
        p = q;
      }
      foreach (var t in r.Trains) for (int c = 0; c < t.Cars; c++)
        {
          double s1 = t.S - c * 25.5, s0 = s1 - 24.5; if (s0 < r.S0 + 5 || s1 > r.S1 - 5 || s1 < camS - 10 || s0 > camS + 950) continue;
          bool lead = t.V > 0 ? c == 0 : c == t.Cars - 1, tail = t.V > 0 ? c == t.Cars - 1 : c == 0; Car(RailAt(r, s0) + Up * 1.2f, RailAt(r, s1) + Up * 1.2f, tail, lead, c, t.Paint);
        }
    }
    void RunTrains(float dt)
    {
      foreach (var z in zones) foreach (var r in z.Rails)
        {
          if (flown > r.S1 || flown < r.S0 - 900) { r.Trains.Clear(); continue; }
          foreach (var t in r.Trains) t.S += t.V * dt;
          r.Trains.RemoveAll(t => t.V > 0 ? t.S - t.Cars * 26 > r.S1 || t.S < camS - 60 : t.S < camS - 60 || t.S < r.S0);
          if (r.Trains.Count == 0)
          {
            bool same = rnd.Next(3) > 0; int cars = rnd.Next(6, 11);
            double s = same ? Math.Max(r.S0 + 30, flown + Rnd(150, 420)) + cars * 26 : Math.Min(r.S1 - 20, flown + 1000);
            if (s < r.S1 - 150 || !same) r.Trains.Add(new Train { S = s, Cars = cars, V = same ? speed * Rnd(0.62f, 0.75f) : -65, Paint = rnd.Next(3) });
          }
        }
    }

    static readonly float[] carX = { 1.5f, 1.75f, 1.75f, 1.15f, -1.15f, -1.75f, -1.75f, -1.5f }, carY = { 0, 0.9f, 2.6f, 3.7f, 3.7f, 2.6f, 0.9f, 0 };
    // One coach from a (back) to b (front); the ends of the train are drawn out into noses. Its windows are part of the equaliser.
    void Car(V3 a, V3 b, bool tail, bool nose, int no, int paint)
    {
      var d = b - a; float len = d.Length(); if (len < 1) return; d = d * (1 / len); if (!ras.Sees((a + b) * 0.5f, len)) return; var r = V3.Cross(Up, d).Norm(); var u = V3.Cross(d, r);
      var body = paint == 0 ? new V3(0.92f, 0.93f, 0.95f) : paint == 1 ? new V3(0.75f, 0.2f, 0.16f) : new V3(0.2f, 0.42f, 0.62f); float win = 0.45f + 1.0f * Band(2 + no * 2 % 16);
      int cuts = 7; for (int i = 0; i < cuts; i++)
      {
        float t0 = i / (float)cuts, t1 = (i + 1) / (float)cuts, k0 = Fat(t0), k1 = Fat(t1);
        for (int j = 0; j < 8; j++)
        {
          int j1 = (j + 1) & 7; var n = (r * (carY[j1] - carY[j]) - u * (carX[j1] - carX[j])).Norm(); if (V3.Dot(n, a - eye + d * (len * t0)) > 6) continue;
          bool glass = (j == 1 || j == 5) && k0 > 0.7f && k1 > 0.7f; var c = glass ? Mix(new V3(1, 0.86f, 0.6f), look.Lamp, 0.35f) * win : Mul(j == 0 || j == 6 ? look.Lamp2 * 0.6f : body, Light(n));
          Flat(Q(t0, j, k0), Q(t1, j, k1), Q(t1, j1, k1), Q(t0, j1, k0), glass ? windows : null, c, SkyRaster.TwoSided | (glass ? SkyRaster.Glowing : 0), 0, 0, 1, 1);
        }
      }
      float Fat(float t) { float e = 1; if (nose) e = Math.Min(e, (1 - t) * 2.6f); if (tail) e = Math.Min(e, t * 2.6f); return e >= 1 ? 1 : 0.16f + 0.84f * (float)Math.Sqrt(Math.Max(0, 1 - (1 - e) * (1 - e))); }
      V3 Q(float t, int j, float k) => a + d * (len * t) + r * (carX[j] * (0.35f + 0.65f * k)) + u * (carY[j] * k);
    }

    // ---------------- waterfalls ----------------
    void DrawFalls(Zone z)
    {
      foreach (var w in z.Falls)
      {
        if (w.S < camS || w.S > camS + 1000) continue; long i = (long)(w.S / Step); int k = w.Side > 0 ? 1 : 0;
        for (int e = 0; e < 2; e++)
        {
          var a = At(i + e); var b = At(i + e + 1); if (a.P == null || b.P == null) continue; var oa = Base(a); var ob = Base(b); var ra = Side(a.H) * -(w.Side * 2.2f); var rb = Side(b.H) * -(w.Side * 2.2f); float fall = time * 1.3f % 1; float gray = (look.Sky.Y + look.Sun.Y * 0.4f) * 1.15f; var li = new V3(gray * 0.97f, gray, gray * 1.04f);
          for (int j = 3; j < 11; j++)
          {
            int q = k * Rows + j; float f0 = 0.85f * (1 - ras.Haze(ras.At(oa).Z, false)), v0 = a.V[q] * 1.6f + fall, v1 = a.V[q + 1] * 1.6f + fall;
            var p0 = ras.At(oa + a.P[q] + ra, e * 0.5f, v0, li.X, li.Y, li.Z, f0); var p1 = ras.At(ob + b.P[q] + rb, e * 0.5f + 0.5f, v0, li.X, li.Y, li.Z, f0); var p2 = ras.At(ob + b.P[q + 1] + rb, e * 0.5f + 0.5f, v1, li.X, li.Y, li.Z, f0); var p3 = ras.At(oa + a.P[q + 1] + ra, e * 0.5f, v1, li.X, li.Y, li.Z, f0);
            ras.Quad(ref p0, ref p1, ref p2, ref p3, foam, SkyRaster.Blend);
          }
        }
        var m = At(i + 1); if (m.P == null) continue; var at = Base(m) + m.P[k * Rows + 3]; at.Y = 3;
        for (int e = 0; e < 5; e++) { float t = (time * 0.35f + e * 0.2f) % 1; Bill(at + new V3((Hash(e, 1) - 0.5f) * 22, t * 16, (Hash(e, 2) - 0.5f) * 22), 9 + 14 * t, 8 + 10 * t, puff, look.Sky + look.Sun * 0.3f, 0.4f * (1 - t) * Math.Min(1, t * 6), false, e); }
      }
    }
  }
}
