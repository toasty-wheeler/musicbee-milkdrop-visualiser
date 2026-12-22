using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The canyon: rock walls, river, bridges, monorails with trains, waterfalls, the cliff at the coast and the tunnel mouth.
  public sealed partial class CanyonRun
  {
    sealed class Bridge { public double S; public float Y; public int Kind; public bool Over => Kind == 5 || Kind == 6;      // 0-4 and 8 are flown under
       public float TrainAt, Skew; }
    sealed class Rail { public double S0, S1; public int Side; public float Y; public readonly List<Train> Trains = new List<Train>(); public readonly double[] Enter = new double[2]; }
    sealed class Train { public double S; public float V; public int Cars, Paint; }

    void MakeCanyon(Zone z)
    {
      double s = z.S0 + (zoneNo == 1 ? 260 : 380); int turns = 9, side = rnd.Next(2) * 2 - 1; var kept = new List<(double A, double B)>();
      for (int i = 0; i < turns; i++)
      {
        bool tight = i % 2 == 0;                                          // a hairpin, then a long sweep to breathe
        double e = tight ? AddTurn(z, s, Rnd(1.0f, 1.5f), Rnd(125, 150)) : AddTurn(z, s, Rnd(0.5f, 0.8f), Rnd(300, 380));
        double gap = Rnd(230, 360);
        // the straights with something special in them
        if (i == 1) { gap = 520; MakeSlot(z, e + 250); kept.Add((e + 210, e + 390)); }
        if (i == 5) { gap = 1130; MakeRace(z, e + 60); kept.Add((e + 20, e + 1060)); }
        if (i == 3) { gap = 640; MakeSlide(z, e + 400, side); kept.Add((e + 120, e + 520)); }
        if (i == 2) { gap = 640; MakeTrainFall(z, e + 360, side); kept.Add((e + 100, e + 520)); }
        if (i == 4) { gap = 700; MakeWader(z, e + 380); kept.Add((e + 80, e + 560)); }
        if (i == 6) { gap = 760; MakeDam(z, e + 420); kept.Add((e + 100, e + 660)); }
        if (i == 7) { gap = 880; MakeFalls(z, e + 380, side); kept.Add((e + 30, e + 820)); }
        for (double q = s + 40; q < e; q += Rnd(90, 170)) z.Spires.Add(new Spire { S = q, Side = rnd.Next(2) * 2 - 1, Look = rnd.Next(1000), Tall = Rnd(38, 88) });
        s = e + gap;
      }
      z.S1 = Math.Ceiling((s + 420) / Step) * Step;
      // The obstacle course: over a trestle, down under a bridge, up again; and twice through a great waterfall. The height of the route is what each one asks for.
      double fall = z.S0 + (z.S1 - z.S0) * Rnd(0.05f, 0.12f); int[] kinds = { 3, 4, 0, 4, 1, 3, 2, 4, 0 }; int no = rnd.Next(kinds.Length); bool over = true; double at = z.S0 + (zoneNo == 1 ? 430 : 300); z.Height.Add((z.S0, 8)); z.Height.Add((at - 170, 7));
      while (at < z.S1 - 580)
      {
        bool skip = false; foreach (var k in kept) if (at > k.A - 210 && at < k.B + 200) { at = k.B + 260; over = true; skip = true; } if (skip) continue;
        if (over)
        {
          bool window = rnd.Next(4) == 0; float top = window ? Rnd(28, 40) : Rnd(33, 52); z.Bridges.Add(new Bridge { S = at, Kind = window ? 6 : 5, Y = top, TrainAt = Rnd(0, 330) }); z.Height.Add((at, top + (window ? 11 : 13)));
        }
        else
        {
          int kind = kinds[no++ % kinds.Length]; if (at > fall) { kind = 8; fall = 1e12; z.Tracks.Add(new Track { S = new[] { at - 14, at + 26 }, X = new float[2], Y = new float[2] }); z.Marks["collapse"] = at - 380; } z.Bridges.Add(new Bridge { S = at, Kind = kind, Y = kind == 0 ? Rnd(25, 29) : kind == 1 || kind == 8 ? 41 : kind == 2 ? Rnd(25, 30) : kind == 3 ? Rnd(24.5f, 27) : Rnd(25, 33), TrainAt = Rnd(-300, 100), Skew = kind == 4 ? Rnd(-0.45f, 0.45f) : 0 }); z.Height.Add((at, Rnd(6.5f, 9.5f)));
        }
        bool next = !over || rnd.Next(6) == 0; at += over && next ? 250 : over ? Rnd(230, 290) : Rnd(260, 380); if (over && next) z.Height.Add((at - 125, Rnd(18, 26))); over = next;
      }
      z.Height.Add((z.S1 - 400, 9)); z.Height.Add((z.S1 - 60, 36));
      foreach (var k in kept) { bool race = k.B - k.A > 1000, slot = k.B - k.A < 200; z.Height.Add((k.A, slot ? 20 : 8)); z.Height.Add((k.B, slot ? 20 : race ? 10 : 9)); if (race) z.Height.Add((k.B - 340, 10)); }
      z.Height.Sort((p, q) => p.S.CompareTo(q.S)); z.Tracks.Sort((p, q) => p.S[0].CompareTo(q.S[0]));
      // monorails: two long stretches, on different sides
      z.Rails.Add(new Rail { S0 = z.S0 + 160, S1 = z.Slide.S - 230, Side = side, Y = 15.5f }); z.Rails.Add(new Rail { S0 = z.Dam.S + 170, S1 = z.S1 - 420, Side = -side, Y = 16 });
    }

    // ---------------- the walls ----------------
    const int Rows = 14; static readonly float[] rowUp = { 0, 0, 0, 0, 0.10f, 0.27f, 0.42f, 0.46f, 0.66f, 0.80f, 0.84f, 1, 1.03f, 1.05f }, rowOut = { 0, 0, 0, 0, 6, 8, 10, 23, 26, 28, 42, 45, 78, 170 }, rowHang = { 0, 0, 0, 0, 0, 0, 4, 13, 27, 31, 40, 33, 20, 0 }, rowBulge = { 0, 0, 0, 0, 0.3f, 0.6f, 0.75f, 0.6f, 1, 1.05f, 0.7f, 0.85f, 0.7f, 0.3f };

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
        float hang = Smooth((Noise(s / 74, side * 13 + 90) - 0.42f) * 3.2f);                // stretches where the upper cliff leans out over the river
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
            default: x = half + rowOut[j] + rowBulge[j] * ridge + 5 * jig * (j < 12 ? 1 : 4) - hang * rowHang[j]; y = 5 + (tall - 5) * rowUp[j] + (j < 11 ? 5 : 12) * jig; break;
          }
          x = Math.Min(x, inner);
          v += (float)Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py)); px = x; py = y;
          int i = k * Rows + j; n.P[i] = r * (x * side) + new V3(0, y - n.Y, 0); if (j > 3 && n.Zone.S0 > 0) n.P[i] += Fwd(n.H) * (0.97f * Math.Max(0, rowOut[j] * 0.9f - (float)(n.S - n.Zone.S0))); n.V[i] = v / 42;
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
      foreach (var sp in z.Spires) if (sp.S > camS - 20 && sp.S < camS + OutView * 0.85f) DrawSpire(sp);
      DrawTricks(z); DrawWar(z);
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
      Pose(b.S, out var o, out float h); var r = Side(h); var f = Fwd(h); o.Y = 0; var n = At((long)Math.Round(b.S / Step)); var z0 = n.Zone; if (n.P == null) return; float wl = -(WallAt(n, 0, b.Y) + 9), wr = WallAt(n, 1, b.Y) + 9;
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
            foreach (float x in new[] { -34f, 34f }) if (x > wl && x < wr) { Beam(P(x * 1.12f, -6, s * 6.5f), P(x, Y - 1, s * 4.5f), 2.4f, 2.4f, plate, steel); }
          }
          foreach (float x in new[] { -34f, 34f }) for (float y = 6; y < Y - 6; y += 13) { Beam(P(x * 1.09f, y, -6), P(x * 1.05f, y + 12, 6), 0.9f, 0.9f, plate, steel); Beam(P(x * 1.09f, y, 6), P(x * 1.05f, y + 12, -6), 0.9f, 0.9f, plate, steel); }
          Mouths(15, 11);
          { float at = (float)((b.TrainAt + time * 42) % 420) - 190; for (int c = 0; c < 6; c++) { float x0 = at - c * 21; if (x0 - 20 < wl - 20 || x0 > wr + 20) continue; Car(P(x0 - 20, Y + 1.4f), P(x0, Y + 1.4f), c == 5, c == 0, c, 1); } }
          break;
        case 1:                                                            // stone viaduct
          Mouths(16, 11); Beam(P(wl, Y), P(wr, Y), 13, 3, brick, stone, 11); Beam(P(wl, Y + 2.4f, 6), P(wr, Y + 2.4f, 6), 0.8f, 2, brick, stone, 11); Beam(P(wl, Y + 2.4f, -6), P(wr, Y + 2.4f, -6), 0.8f, 2, brick, stone, 11);
          Arch(-33, 33, 30); Arch(33, 63, 20); Arch(-63, -33, 20); Arch(63, 93, 20); Arch(-93, -63, 20);
          foreach (float x in new[] { -63f, -33f, 33f, 63f }) if (x > wl && x < wr) Beam(P(x, -6), P(x, Y - 1), 12, 6.4f, brick, stone, 11);
          break;
        case 2:                                                            // cable-stayed, lit to the music
          Mouths(18, 11); Beam(P(wl, Y), P(wr, Y), 14, 1.8f, panel, new V3(0.75f, 0.77f, 0.8f), 14);
          for (int s = -1; s <= 1; s += 2)
          {
            Flat(P(wl, Y + 0.7f, s * 7.05f), P(wr, Y + 0.7f, s * 7.05f), P(wr, Y - 0.5f, s * 7.05f), P(wl, Y - 0.5f, s * 7.05f), null, look.Lamp * (0.5f + 0.9f * kick), SkyRaster.TwoSided | SkyRaster.Glowing);
            float x = s * 35; Beam(P(x, -6, -9), P(x, Y + 62), 4, 4, panel, new V3(0.8f, 0.82f, 0.85f), 14); Beam(P(x, -6, 9), P(x, Y + 62), 4, 4, panel, new V3(0.8f, 0.82f, 0.85f), 14); Beam(P(x, Y + 58), P(x, Y + 74), 4.5f, 4.5f, panel, new V3(0.8f, 0.82f, 0.85f), 14);
            for (int c = 1; c <= 7; c++) { float l = 0.35f + 1.1f * Band(c * 2); var cc = Mix(new V3(0.7f, 0.72f, 0.75f), look.Lamp2, Math.Min(1, l * 0.7f)) * (0.6f + 0.6f * l); foreach (int q in new[] { -1, 1 }) { float to = x + q * c * 4.9f; Beam(P(x, Y + 30 + c * 4.2f), P(to, Y + 1), 0.45f, 0.45f, null, cc, 12, SkyRaster.Glowing, 1, false); } }
          }
          break;
        case 3:                                                            // road bridge, close overhead
          Mouths(16, 10); Beam(P(wl, Y), P(wr, Y), 12, 2.6f, panel, new V3(0.66f, 0.66f, 0.68f), 14); Beam(P(wl, Y + 2, 5.8f), P(wr, Y + 2, 5.8f), 0.4f, 1.4f, panel, new V3(0.6f, 0.6f, 0.62f), 14); Beam(P(wl, Y + 2, -5.8f), P(wr, Y + 2, -5.8f), 0.4f, 1.4f, panel, new V3(0.6f, 0.6f, 0.62f), 14);
          foreach (float x in new[] { -35f, 35f }) if (x > wl && x < wr) { Beam(P(x, -6), P(x, Y - 1), 8, 3, panel, new V3(0.6f, 0.6f, 0.62f), 14); Beam(P(x * 0.8f, Y - 2.2f), P(x * 1.15f, Y - 2.2f), 9, 2.4f, panel, new V3(0.58f, 0.58f, 0.6f), 14); }
          for (float x = -30; x <= 30; x += 12) { Beam(P(x - 1.6f, Y - 1.6f, -6.1f), P(x + 1.6f, Y - 1.6f, -6.1f), 0.5f, 0.6f, null, look.Lamp2 * (0.5f + 1.0f * Band((int)Math.Abs(x) / 3)), 12, SkyRaster.Glowing, 1, false); }
          for (int c = 0; c < 5; c++) { float q = ((time * (11 + c % 3 * 2) + c * 41) % 190) - 95, z1 = c % 2 == 0 ? 2.6f : -2.6f; if (c % 2 == 1) q = -q; if (q < wl || q > wr) continue; Beam(P(q - 2.2f, Y + 2.2f, z1), P(q + 2.2f, Y + 2.2f, z1), 2, 1.5f, null, c == 1 ? new V3(0.8f, 0.15f, 0.1f) : c == 2 ? new V3(0.9f, 0.9f, 0.92f) : new V3(0.2f, 0.3f, 0.5f)); }
          break;
        case 5: Trestle(z0, b, wl, wr, P); Mouths(8, 9); break;
        case 8: Mouths(16, 11); DrawCollapse(b, wl, wr, P); break;
        case 6: Trestle(z0, b, wl, wr, P); Mouths(8, 9); Y += WindowHigh; goto default;         // and a natural arch over it: through the window
        default:                                                           // a bridge of living rock, from cliff to cliff
          const int Q = 22; var c0 = ringA; var c1 = ringB; float x0r = -(WallAt(n, 0, Y) + 24), x1r = WallAt(n, 1, Y) + 24; int sd = (int)(b.S % 971);
          for (int i = 0; i <= Q; i++)
          {
            float u = i / (float)Q, x = Lerp(x0r, x1r, u), e = Math.Abs(u * 2 - 1), thick = 5.5f + 17 * e * e * e + 3 * Noise(i * 0.7f, sd), deep = 8 + 9 * e * e + 5 * Noise(i * 0.5f, sd + 7), top = Y + 5 + 3 * Noise(i * 0.45f, sd + 3) + 4 * e * e;
            for (int j = 0; j <= 10; j++)
            {
              float q = j % 10 * (float)Math.PI / 5, cs = Cos(q), sn = Sin(q), lump = 0.85f + 0.35f * Noise(i * 0.8f, j % 10 * 1.9f + sd); cs = Math.Sign(cs) * (float)Math.Sqrt(Math.Abs(cs)); float py = sn > 0 ? top + sn * 1.2f * lump : top + sn * thick * lump * 1.05f; if (sn < 0) py = Math.Max(py, e < 0.72f ? Y - 1.5f : -99);
              var nn = (Up * Sin(q) + f * Cos(q)).Norm(); var c = Mul(Mix(Mix(look.RockA, look.RockB, Noise(py / 9f, 61)), look.Sand, Clamp(sn, 0, 1) * 0.7f), Light(nn, 0.9f)) * 1.25f; c1[j] = ras.At(P(x, py, cs * deep + x * b.Skew), u * 4.2f, j * 0.22f, c.X, c.Y, c.Z);
            }
            if (i > 0) for (int j = 0; j < 10; j++) ras.Quad(ref c0[j], ref c0[j + 1], ref c1[j + 1], ref c1[j], rock, SkyRaster.TwoSided);
            var sw = c0; c0 = c1; c1 = sw;
          }
          break;
      }
      void Mouths(float w, float hi) { Mouth(P(wl + 6, Y), r * -1, w, hi, Kick(0.1f)); Mouth(P(wr - 6, Y), r, w, hi, Kick(0.1f)); }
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

    const float WindowHigh = 27;
    // An old timber railway trestle: bents of battered posts close together, braced every way. No getting under it, only over.
    void Trestle(Zone z, Bridge b, float wl, float wr, Func<float, float, float, V3> P)
    {
      const float Bay = 9; float Y = b.Y - 0.6f, far = (float)(b.S - camS); bool close = far < 420, near = far < 230; var timber = new V3(0.56f, 0.40f, 0.27f); var dark = timber * 0.8f; int floors = Math.Max(3, (int)Math.Round((Y + 4) / 11)); float tall = (Y + 5) / floors;
      var f = P(0, 0, 1) - P(0, 0, 0); var front = Mul(timber, Light(f * -1)) * 1.15f; float[] lines = new float[z.Rails.Count]; for (int i = 0; i < lines.Length; i++) { var q = z.Rails[i]; lines[i] = b.S > q.S0 && b.S < q.S1 ? RailX(q, b.S) : 999; }
      bool Clear(float x0, float x1, float y0, float y1) { foreach (float l in lines) if (x0 < l + 3.4f && x1 > l - 3.4f && y0 < 23 && y1 > 12) return false; return true; }      // the monorail runs through
      float Out(float y) => 2.4f + (Y - y) * 0.15f;
      void Plank(V3 p, V3 q, float w, V3 c) { var d = (q - p).Norm(); var s = V3.Cross(d, f).Norm() * (w / 2); Flat(p + s, p - s, q - s, q + s, wood, c, SkyRaster.TwoSided, 0, 0, w / 3, (q - p).Length() / 9); }
      float shift = 0; foreach (float l in lines) if (l < 900) shift = l - Bay / 2 - Bay * (float)Math.Round((l - Bay / 2) / Bay);      // so that it passes in the middle of one bay
      int n0 = (int)Math.Floor(wl / Bay), n1 = (int)Math.Ceiling(wr / Bay);
      for (int i = n0; i <= n1; i++)
      {
        float x = i * Bay + shift, xn = x + Bay;
        for (int k = 0; k < floors; k++)
        {
          float y1 = Y - k * tall, y0 = y1 - tall, o1 = Out(y1), o0 = Out(y0);
          if (Clear(x - 0.6f, x + 0.6f, y0, y1))
          {
            for (int s = -1; s <= 1; s += 2) { Beam(P(x, y0, s * o0), P(x, y1, s * o1), 0.85f, 0.85f, wood, timber, 5); if (close) Beam(P(x, y0, s * o0 * 0.36f), P(x, y1, s * o1 * 0.36f), 0.7f, 0.7f, wood, dark, 5); }
            Beam(P(x, y0, -o0 - 0.7f), P(x, y0, o0 + 0.7f), 0.6f, 0.8f, wood, timber, 5); if (near) { Beam(P(x + 0.5f, y0, -o0), P(x + 0.5f, y1, o1), 0.3f, 0.6f, wood, dark, 5); Beam(P(x - 0.5f, y0, o0), P(x - 0.5f, y1, -o1), 0.3f, 0.6f, wood, dark, 5); }
          }
          if (i == n1 || !Clear(x, xn, y0, y1)) continue;
          for (int s = -1; s <= 1; s += 2)
          {
            if (s > 0 && !close) continue; var c = s < 0 ? front : dark * 0.7f; float e = 0.5f * s; Plank(P(x, y0, s * o0 + e), P(xn, y0, s * o0 + e), 0.8f, c * 1.1f);
            if ((i + k & 1) == 0 || near) Plank(P(x, y0, s * o0 + e), P(xn, y1, s * o1 + e), 0.6f, c); if ((i + k & 1) != 0 || near) Plank(P(x, y1, s * o1 + e), P(xn, y0, s * o0 + e), 0.6f, c * 0.9f);
          }
        }
      }
      // the track: stringers, sleepers, rails, and lanterns that take up the beat
      Beam(P(-wl0(), Y, 0), P(wr, Y, 0), 4.6f, 1.2f, wood, timber, 5); if (near) for (float x = -wl0(); x < wr; x += 2.4f) Beam(P(x, Y + 0.75f, -3.3f), P(x, Y + 0.75f, 3.3f), 0.9f, 0.35f, wood, dark, 5);
      for (int s = -1; s <= 1; s += 2) Beam(P(-wl0(), Y + 1.05f, s * 0.9f), P(wr, Y + 1.05f, s * 0.9f), 0.16f, 0.25f, null, new V3(0.55f, 0.45f, 0.4f));
      for (int k = -3; k <= 3; k++) { float x = k * 9; Beam(P(x, Y, -3.4f), P(x, Y + 2.2f, -3.4f), 0.2f, 0.2f, null, dark); Beam(P(x, Y + 2.2f, -3.4f), P(x, Y + 3, -3.4f), 0.7f, 0.7f, null, look.Lamp2 * (0.4f + 1.3f * Kick(Math.Max(0, (float)(b.S - flown)) / 420)), 12, SkyRaster.Glowing, 1, false); }
      if (b.Kind == 5) SteamTrain(b, Y + 1.2f, P);
      float wl0() => -wl;
    }

    float SteamAt(Bridge b) => (float)((b.TrainAt + 400 + time * 15) % 330) - 130;
    void SteamTrain(Bridge b, float Y, Func<float, float, float, V3> P) { float at = SteamAt(b); if (at > -110 && at < 190) Steam(at, 5, Y, P); }
    // An old engine with its tender and wagons: its front is at `at` along the line P.
    void Steam(float at, int cars, float Y, Func<float, float, float, V3> P)
    {
      var black = new V3(0.13f, 0.13f, 0.15f); var red = new V3(0.62f, 0.14f, 0.10f); var brass = new V3(0.95f, 0.70f, 0.28f);
      void Box(float x0, float x1, float y0, float y1, float wide, V3 c, SkyTex t = null) => Beam(P(at + x0, Y + (y0 + y1) / 2, 0), P(at + x1, Y + (y0 + y1) / 2, 0), wide, y1 - y0, t, c, 5);
      for (int j = 0; j < 8; j++) { float a0 = j * 0.7854f, a1 = a0 + 0.7854f; var n = P(0, Sin((a0 + a1) / 2), Cos((a0 + a1) / 2)) - P(0, 0, 0); var c = Mul(black * 1.5f, Light(n)) + look.Sun * (0.10f * Math.Max(0, n.Y)); V3 Q(float x, float a) => P(at + x, Y + 2.5f + 1.15f * Sin(a), 1.15f * Cos(a)); Flat(Q(-9.5f, a0), Q(-9.5f, a1), Q(-1, a1), Q(-1, a0), null, c, SkyRaster.TwoSided); var hub = P(at - 1, Y + 2.5f, 0); Flat(hub, Q(-1, a0), Q(-1, a1), hub, null, black, SkyRaster.TwoSided); }
      Box(-13, -9.5f, 0.9f, 4.4f, 2.9f, red); Box(-13.4f, -9.1f, 4.4f, 4.7f, 3.3f, black); Box(-13, -0.4f, 0.8f, 1.2f, 2.6f, red); for (int k = 0; k < 5; k++) Box(-10.6f + k * 2.1f, -9.1f + k * 2.1f, 0, 1.5f, 2.3f, black);
      Beam(P(at - 2.1f, Y + 3.4f, 0), P(at - 2.1f, Y + 5, 0), 0.7f, 0.7f, null, black); Beam(P(at - 2.1f, Y + 4.6f, 0), P(at - 2.1f, Y + 5.3f, 0), 1.3f, 1.3f, null, black); Beam(P(at - 5, Y + 3.5f, 0), P(at - 5, Y + 4.2f, 0), 0.8f, 0.8f, null, brass); Beam(P(at - 7.4f, Y + 3.5f, 0), P(at - 7.4f, Y + 4.1f, 0), 0.7f, 0.7f, null, brass);
      Beam(P(at - 1.2f, Y + 4, 0), P(at - 0.5f, Y + 4, 0), 0.8f, 0.8f, null, new V3(1.4f, 1.15f, 0.7f) * (0.7f + 0.6f * kick), 12, SkyRaster.Glowing, 1, false); Flat(P(at - 0.4f, Y + 1.2f, -1.4f), P(at - 0.4f, Y + 1.2f, 1.4f), P(at + 1.3f, Y + 0.1f, 0.2f), P(at + 1.3f, Y + 0.1f, -0.2f), null, red, SkyRaster.TwoSided);
      Box(-20, -14, 0.8f, 3, 2.7f, black * 1.3f); for (int k = 0; k < cars; k++) { float x = -21 - k * 11.5f; Box(x - 10.5f, x, 0.9f, k == cars - 1 ? 3.8f : 4.2f, 2.9f, k == cars - 1 ? red : k % 2 == 0 ? new V3(0.48f, 0.25f, 0.17f) : new V3(0.42f, 0.38f, 0.30f), wood); Box(x - 10.8f, x + 0.3f, k == cars - 1 ? 3.8f : 4.2f, k == cars - 1 ? 4 : 4.4f, 3.1f, black * 1.5f); Box(x - 9.5f, x - 7.5f, 0, 0.9f, 2, black); Box(x - 3, x - 1, 0, 0.9f, 2, black); }
    }

    // What hangs in the air at the crossings: the engine's smoke, and the great waterfall.
    void DrawCrossings(Zone z)
    {
      if (z.Race != null && flown < z.Race.Portal + 100 && flown > z.Race.S0 - 500) { double nose = flown + Lead(z.Race); for (int e = 0; e < 14; e++) { float t = (time * 0.7f + e / 14f) % 1; double s = nose - 2.1 - t * 70; if (nose < z.Race.Portal && s > camS + 2) Bill(LineAt(z.Race, s, 9 + 11 * (float)Math.Sqrt(t), z.Race.Side * 5 * t), 1.4f + 5 * t, 1.4f + 5 * t, puff, (look.Sky + look.Sun * 0.4f) * 0.75f, 0.6f * (1 - t) * Math.Min(1, t * 12) * Clamp((float)(s - camS - 9) / 16, 0, 1), false, e * 2); } }
      if (z.Slide != null && z.Slide.S > camS - 30 && z.Slide.S < camS + 1000) SlideSpray(z.Slide);
      if (z.Falls != null && z.Falls.S1 > camS - 30 && z.Falls.S0 < camS + 900) DrawFallingWater(z, z.Falls);
      foreach (var b in z.Bridges)
      {
        float d = (float)(b.S - camS); if (d < -30 || d > 1000 || b.Kind != 5 && b.Kind != 8) continue; Pose(b.S, out var o, out float h); var r = Side(h); var f = Fwd(h); o.Y = 0;
        if (b.Kind == 5) { float at = SteamAt(b); if (at > -75 && at < 90) for (int e = 0; e < 11; e++) { float t = (time * 0.55f + e / 11f) % 1; Bill(o + r * (at - 2.1f - t * 30) + Up * (b.Y + 6 + 9 * (float)Math.Sqrt(t)) + f * (3 * t * (Hash(e, 3) - 0.5f)), 1.3f + 5 * t, 1.3f + 4.5f * t, puff, (look.Sky + look.Sun * 0.4f) * 0.75f, 0.6f * (1 - t) * Math.Min(1, t * 12), false, e * 2); } }
        else CollapseDust(b, o, r, f);
      }
    }

    // How far out the rock face is at a height (k: 0 left, 1 right).
    float WallAt(Node n, int k, float y)
    {
      var r = Side(n.H) * (k * 2 - 1); float best = 60;
      for (int j = 3; j + 1 < Rows; j++) { var a = n.P[k * Rows + j]; var b = n.P[k * Rows + j + 1]; float ya = a.Y + n.Y, yb = b.Y + n.Y; if (y >= Math.Min(ya, yb) && y <= Math.Max(ya, yb)) { float t = Math.Abs(yb - ya) < 0.01f ? 0 : (y - ya) / (yb - ya); best = V3.Dot(a + (b - a) * t, r); break; } }
      return best;
    }

    // A tunnel mouth in the rock where a road or a railway goes in: a concrete hood, darkness, and lamps leading away.
    void Mouth(V3 at, V3 into, float w, float hi, float beat)
    {
      if (!ras.Sees(at, 25)) return; var s = V3.Cross(Up, into).Norm(); var c = new V3(0.62f, 0.61f, 0.6f); float h2 = w / 2; var a = at - into * 7 - Up * 1.4f; var b = at + into * 26 - Up * 1.4f; var lit = Mul(c, Light(into * -1)) * 1.1f;
      // rounded top: jambs, then a polygon arch
      const int K = 8; float jamb = hi * 0.55f; V3 Rim(int i, float grow) { if (i == 0) return s * (h2 + grow); if (i == K + 2) return s * -(h2 + grow); float q = (i - 1) * (float)Math.PI / K; return s * (Cos(q) * (h2 + grow)) + Up * (jamb + Sin(q) * (hi - jamb + grow)); }
      for (int i = 0; i < K + 2; i++)
      {
        var p = Rim(i, 0); var q = Rim(i + 1, 0); var P2 = Rim(i, 2.2f); var Q2 = Rim(i + 1, 2.2f); var outw = (P2 + Q2 - p - q).Norm();
        Flat(a + p, a + q, a + Q2, a + P2, panel, lit, SkyRaster.TwoSided, 0, 0, 0.3f, 0.15f); Flat(a + P2, a + Q2, b + Q2, b + P2, panel, Mul(c, Light(outw)), SkyRaster.TwoSided, 0, 0, 0.3f, 2);
        // inside, fading into the dark
        var dim = c * 0.42f; var mid = a + into * 9; var x0 = ras.At(a + p, 0, 0, dim.X, dim.Y, dim.Z); var x1 = ras.At(a + q, 0.3f, 0, dim.X, dim.Y, dim.Z); var x2 = ras.At(mid + q, 0.3f, 0.6f, 0.03f, 0.03f, 0.04f); var x3 = ras.At(mid + p, 0, 0.6f, 0.03f, 0.03f, 0.04f); ras.Quad(ref x0, ref x1, ref x2, ref x3, panel, SkyRaster.TwoSided);
        var hub = ras.At(mid + Up * (hi * 0.4f), 0, 0, 0.02f, 0.02f, 0.03f); x2.U = x2.V = x3.U = x3.V = 0; ras.Tri(ref hub, ref x2, ref x3, null, SkyRaster.TwoSided);
        if (i > 0 && i <= K) Flat(a + p * 1.03f - into * 0.1f, a + q * 1.03f - into * 0.1f, a + q * 1.08f - into * 0.1f, a + p * 1.08f - into * 0.1f, null, look.Lamp2 * (0.45f + 0.9f * beat), SkyRaster.TwoSided | SkyRaster.Glowing);
      }
    }

    // ---------------- pillars of rock at the foot of the cliffs ----------------
    sealed class Spire { public double S; public int Side, Look; public float Tall; }
    void DrawSpire(Spire p)
    {
      var n = At((long)(p.S / Step)); if (n.P == null) return; int k = p.Side > 0 ? 1 : 0; var o = Base(n) + Side(n.H) * (p.Side * ((k == 0 ? n.HalfL : n.HalfR) - 3)); o.Y = -3; if (!ras.Sees(o + Up * (p.Tall / 2), p.Tall)) return;
      const int T = 9; var c0 = ringA; var c1 = ringB; float lean = (Hash(p.Look, 1) - 0.5f) * 0.10f;
      for (int i = 0; i <= T; i++)
      {
        float u = i / (float)T, y = p.Tall * u, rad = (11 - 6.5f * u) * (0.8f + 0.5f * Noise(i * 0.9f, p.Look)); if (i == T - 1) rad *= 1.35f; if (i == T) rad *= 0.7f;      // a hard cap keeps the softer rock below from washing away
        for (int j = 0; j <= 9; j++) { float a = j % 9 * 0.698f + p.Look, q = rad * (0.8f + 0.4f * Noise(j % 9 * 1.3f, i * 0.4f + p.Look)); var nn = new V3(Cos(a), 0.12f, Sin(a)).Norm(); var c = Mul(Mix(look.RockA, i >= T - 1 ? look.RockC : look.RockB, Smooth(Noise(y / 11f, 60 + n.Zone.Seed % 7) * 1.6f - 0.3f)), Light(nn, 0.75f)) * 1.3f; c1[j] = ras.At(o + new V3(Cos(a) * q + lean * y, y, Sin(a) * q), j / 9f * 1.4f, y / 42, c.X, c.Y, c.Z); }
        if (i > 0) for (int j = 0; j < 9; j++) ras.Quad(ref c0[j], ref c0[j + 1], ref c1[j + 1], ref c1[j], rock, SkyRaster.TwoSided); var sw = c0; c0 = c1; c1 = sw;
      }
      var top = c0[0]; for (int j = 1; j < 8; j++) ras.Tri(ref top, ref c0[j], ref c0[j + 1], sand, SkyRaster.TwoSided);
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
      for (int e = 0; e < 2; e++)
      {
        double at = r.Enter[e]; if (at == 0) { double s0 = e == 0 ? r.S0 + 125 : r.S1 - 125; if (s0 > camS + 1000 || s0 < camS) continue; for (int i = 0; i < 60 && at == 0; i++) { double q = e == 0 ? s0 - i * 2 : s0 + i * 2; var m = At((long)(q / Step)); if (m.P == null) break; if (Math.Abs(RailX(r, q)) > WallAt(m, r.Side > 0 ? 1 : 0, r.Y + 3) - 1) at = q; } if (at == 0) continue; r.Enter[e] = at; }
        if (at < camS - 20 || at > camS + 1000) continue; var here = RailAt(r, at); var on = RailAt(r, at + (e == 0 ? -4 : 4)) - here; on.Y = 0; Mouth(here + Up * 1.2f, on.Norm(), 9, 8.5f, Kick(0.1f));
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

  }
}
