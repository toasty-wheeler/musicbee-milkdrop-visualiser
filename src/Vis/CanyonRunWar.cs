using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The war over the canyon: old, filthy walkers on many legs up on the rim, no head on any of them, trading lasers and railgun fire
  // on the beat with an enemy that is always out of sight. It is all far above the plane's way; nothing here can touch it.
  public sealed partial class CanyonRun
  {
    sealed class Walker
    {
      public double S; public double Base; public readonly double[] FootS = new double[8]; public readonly float[] FootX = new float[8]; public int Side, Dir, Look, Lean, Blows, Wade; public float Down; public float Size, Walk, Recoil, Hurt; public readonly long[] Step = new long[8]; public bool Seen; public V3 At, F, R, Aim, Want; public readonly V3[] Guns = new V3[5];
    }
    sealed class Bolt { public double AX, AZ, BX, BZ; public float AY, BY, Age, Wide = 1; public bool Rail, Hit; public int Team, Look; }
    readonly List<Bolt> bolts = new List<Bolt>(); readonly List<Walker> able = new List<Walker>(); float war, quickFire; int volley; static int fired, taken; static float warLow = 999;
    V3 TeamGlow(int team) => team == 0 ? new V3(0.35f, 1.0f, 1.6f) : new V3(1.8f, 0.34f, 0.16f);        // the enemy's fire is blue, the walkers' red
    SkyTex grime;

    void MakeWalkers(Zone z)
    {
      bool Free(double s)
      {
        bool Off(double a, double b) => s < a - 110 || s > b + 110; Pose(s - 70, out _, out float h0); Pose(s + 70, out _, out float h1); if (Math.Abs(Turned(h1 - h0)) > 0.55f) return false;
        return (z.Wader == null || Math.Abs(s - z.Wader.Base) > 170) && (z.Dam == null || Math.Abs(s - z.Dam.S) > 110) && (z.Slot == null || Off(z.Slot.S0, z.Slot.S1)) && (z.Race == null || Off(z.Race.Portal, z.Race.End)) && (z.Falls == null || Off(z.Falls.S0 - 190, z.Falls.S1)) && (z.Slide == null || Off(z.Slide.S - 40, z.Slide.S + 40));
      }
      // set down just beyond where the haze ends, as we come along
      if (z.NextWalker == 0) { z.NextWalker = Math.Max(z.S0 + 480, camS + 60); z.WalkerSide = rnd.Next(2) * 2 - 1; }
      for (; z.NextWalker < Math.Min(camS + 1260, z.S1 - 420); z.NextWalker += 12)
      {
        double s = z.NextWalker; if (!Free(s)) continue; bool astride = ++z.WalkerNo % 4 == 3; z.Walkers.Add(new Walker { S = s, Side = astride ? 0 : z.WalkerSide, Dir = rnd.Next(3) == 0 ? -1 : 1, Size = astride ? 1.25f : Rnd(0.95f, 1.15f), Walk = Rnd(0, 60), Look = rnd.Next(900), Aim = new V3(0, 0.05f, 1), Want = new V3(0, 0.05f, 1) }); if (!astride) z.WalkerSide *= -1; z.NextWalker += Rnd(230, 330);
      }
    }
    // The ground on top of the cliffs, `back` metres in from the edge.
    V3 Plateau(double s, int k, float back)
    {
      long i = (long)Math.Floor(s / Step); float t = (float)(s / Step - i); V3 On(Node n) { if (n.P == null) return Base(n); var a = n.P[k * Rows + 11]; var b = n.P[k * Rows + 12]; var c = n.P[k * Rows + 13]; return Base(n) + (back < 33 ? a + (b - a) * (back / 33) : b + (c - b) * Math.Min(1, (back - 33) / 92)); }
      var p = On(At(i)); return p + (On(At(i + 1)) - p) * t;
    }

    void RunWar(float dt)
    {
      var z = ZoneAt(flown); float want = z.Kind == Kind.Canyon ? Math.Min(Step01(60, 420, (float)(flown - z.S0)), Step01(300, 800, (float)(z.S1 - flown))) : 0; war += (want - war) * Ease(dt, 1.6f); for (int i = bolts.Count - 1; i >= 0; i--) { bolts[i].Age += dt; if (bolts[i].Age > (bolts[i].Rail ? 1.1f : 0.30f)) bolts.RemoveAt(i); }
      able.Clear(); foreach (var q in zones) if (q.Kind == Kind.Canyon && camS > q.S0 - 700 && camS < q.S1) MakeWalkers(q);
      foreach (var q in zones) if (q.Kind == Kind.Canyon) foreach (var m in q.Walkers)
          {
            if (m.S < camS - 100 || m.S > camS + 1200) { m.Seen = false; continue; } if (m.Wade != 0) { m.S = m.Base + WadeRate * (m.Base - flown); m.Walk = 2000 + WadeRate * (float)(flown - m.Base); m.Want = Fwd(heading) * -1; } else if (m.Lean != 0) RunWreck(m, dt); else { m.Walk += dt * 5; m.S += m.Dir * dt * 5; } m.Recoil *= (float)Math.Exp(-dt * 3.2f); m.Hurt *= (float)Math.Exp(-dt * 6); m.Aim = (m.Aim + (m.Want - m.Aim) * Ease(dt, 2.2f)).Norm(); if (m.Seen && m.S - camS > 90 && m.S - camS < 850 && m.Down <= 0) { if (m.Wade == 0) able.Add(m); else if (ears.NewBeat && ears.Beats[0].Strength > 0.4f && playing > 0.3f) { Shoot(m, true); m.Want = Fwd(heading) * -1; } }
            if (m.Seen && rnd.NextDouble() < dt * 5) Emit(m.At + (m.F * -52 + Up * 40) * m.Size, new V3(Rnd(-2, 2), Rnd(7, 12), Rnd(-2, 2)), Rnd(1.8f, 2.8f), 5, 15, 0.5f, look.Sky * 0.16f);
          }
      if (war < 0.3f || playing < 0.3f || able.Count == 0) return;
      quickFire -= dt; if (ears.NewBeat)
      {
        float hard = ears.Beats[0].Strength; volley++; quickFire = 0.12f; int n = hard > 0.6f ? 3 : 2;
        if (volley % 2 == 0 || hard > 0.6f) Shoot(able[volley / 2 % able.Count], true); for (int i = 0; i < n; i++) Shoot(able[rnd.Next(able.Count)], false); for (int i = 0; i < n; i++) Take(able[rnd.Next(able.Count)], i == 0 && volley % 2 == 1);
      }
      else if (quickFire < 0 && ears.Level[15] > 0.42f) { quickFire = 0.12f; if (rnd.Next(3) == 0) Take(able[rnd.Next(able.Count)], false); else Shoot(able[rnd.Next(able.Count)], false); }       // small arms on the hats
    }
    // The one at the waterfall: shot out from under itself, it comes down across the river and leaves only the way behind the water.
    // It goes by how near we are, so it is always down in time. Lean: the side its legs still hold on to, which is our side.
    const float WreckX = -33;
    void MakeWreck(Zone z, double s, int side) { z.Walkers.Add(new Walker { S = s, Side = 0, Lean = side, Dir = 1, Size = 1.25f, Walk = 8, Look = rnd.Next(900), Aim = new V3(0, 0.05f, 1), Want = new V3(0, 0.05f, 1) }); z.Marks["wreck"] = s - 700; }
    void RunWreck(Walker m, float dt)
    {
      float was = m.Down; m.Down = Math.Max(was, Clamp((float)(flown - (m.S - 640)) / 400, 0, 1)); Pose(m.S, out var o, out float h); o.Y = 0; var r = Side(h) * m.Lean; if (m.Down <= 0) return; m.Want = (Fwd(h) - r * 0.35f - Up * 0.12f).Norm(); if (!m.Seen) return;
      int blows = (int)Math.Min(6, m.Down / 0.065f + 1); while (m.Blows < blows)                       // the salvo that does it, into the legs on the far side
      {
        var on = m.At + (r * -34 + m.F * Rnd(-45, 45) + Up * Rnd(-14, 22)) * m.Size; var from = on - r * 900 + Fwd(h) * Rnd(-300, 200) + Up * Rnd(60, 160); AddBolt(from, on, m.Blows % 2 == 0, 0, 1.9f, true); Blast(on, 26, 0); m.Hurt = 1; m.Blows++;
      }
      if (rnd.NextDouble() < dt * (m.Down < 1 ? 26 : 12)) { var at = m.At + (m.F * Rnd(-50, 50) + m.R * Rnd(-18, 18) + Up * Rnd(12, 36)) * m.Size; Emit(at, new V3(Rnd(-3, 3), Rnd(9, 16), Rnd(-3, 3)), Rnd(1.4f, 2.4f), 7, 13, 0.6f, look.Sky * 0.13f); Emit(at, new V3(0, 7, 0), 0.5f, 6, 6, 0.9f, new V3(1.4f, 0.55f, 0.14f), true); }
      if (was < 0.93f && m.Down >= 0.93f)                                                       // into the river: a wall of water either side
      {
        var white = look.Sky * 0.95f + look.Sun * 0.35f; for (int i = 0; i < 46; i++) { float d = (i / 45f - 0.5f) * 165, x = WreckX + (i % 3 == 0 ? 36 : i % 3 == 1 ? -40 : Rnd(-30, 30)); Emit(o + r * x + Fwd(h) * d + Up * 2, new V3(Rnd(-6, 6), Rnd(18, 44), Rnd(-6, 6)) + r * ((x > WreckX ? 1 : -1) * Rnd(2, 9)), Rnd(1.1f, 2.0f), Rnd(6, 10), 13, 0.75f, white); }
        for (int i = 0; i < 14; i++) Emit(o + r * (WreckX + Rnd(-60, 45)) + Fwd(h) * Rnd(-90, 90) + Up * 2, r * Rnd(-10, 10) + Up * 2, Rnd(1.8f, 2.8f), 12, 12, 0.5f, white * 0.9f);
      }
    }
    // How much room there is between it and something at x across (towards the cliff it leans on), y up.
    static float WreckGap(float x, float y) { float a = 0.32f, best = 99; for (int i = 0; i < 6; i++) { float lx = (i == 0 ? 14 : i == 1 ? 33 : i == 2 ? 36 : i == 3 ? 30 : i == 4 ? 20 : 12) * 1.25f, ly = (i == 0 ? -5 : i == 1 ? 3 : i == 2 ? 17 : i == 3 ? 20 : i == 4 ? 33 : 38) * 1.25f; float px = WreckX + lx * Cos(a) - ly * Sin(a), py = 13 + lx * Sin(a) + ly * Cos(a); if (py < y + 6 && py > y - 14 || i == 2) best = Math.Min(best, x - px); } return best; }

    // Somewhere the enemy might be: over the far rim, out of sight.
    V3 Foe(Walker m, float reach) { float sd = m.Side != 0 ? m.Side : rnd.Next(2) * 2 - 1; Pose(m.S, out _, out float h); return (Side(h) * -sd + Fwd(h) * Rnd(-0.75f, 0.45f)).Norm() * reach + Up * (reach * Rnd(0.0f, 0.10f)); }
    void AddBolt(V3 a, V3 b, bool rail, int team, float wide, bool hit) { warLow = Math.Min(warLow, Math.Min(a.Y, b.Y)); bolts.Add(new Bolt { AX = a.X + originX, AY = a.Y, AZ = a.Z + originZ, BX = b.X + originX, BY = b.Y, BZ = b.Z + originZ, Rail = rail, Team = team, Look = rnd.Next(900), Wide = wide, Hit = hit }); }
    void Shoot(Walker m, bool rail)
    {
      fired++; if (rail) { var g = m.Guns[0]; AddBolt(g, g + m.Aim * 1100, true, 1, 1.7f, false); m.Recoil = 1; Emit(g, new V3(), 0.14f, 22, 90, 1.5f, TeamGlow(1), true); for (int i = 0; i < 4; i++) Emit(g - m.Aim * (i * 6), m.Aim * 16 + new V3(Rnd(-7, 7), Rnd(-5, 7), Rnd(-7, 7)), Rnd(0.9f, 1.5f), 6, 15, 0.45f, look.Sky * 0.8f); m.Want = Foe(m, 1).Norm(); return; }
      var from = m.Guns[1 + rnd.Next(4)]; var to = from + Foe(m, 900); AddBolt(from, to, false, 1, 1.1f, false); Emit(from, new V3(), 0.12f, 8, 45, 1.3f, TeamGlow(1), true);
    }
    void Take(Walker m, bool rail)
    {
      taken++; var on = m.At + (m.F * Rnd(-44, 44) + Up * Rnd(6, 34) + m.R * (m.Side == 0 ? rnd.Next(2) * 48 - 24 : -m.Side * m.Dir * 22)) * m.Size; var from = on + Foe(m, 1000); bool hit = rnd.Next(4) != 0; if (!hit) on = on + Up * Rnd(38, 75); var d = (on - from).Norm(); if (!hit) on = on + d * 500; AddBolt(from, on, rail, 0, rail ? 1.5f : 1, hit); if (hit) { Blast(on, rail ? 18 : 8, 0); m.Hurt = rail ? 1 : 0.5f; }
    }
    void Blast(V3 p, float size, int team)
    {
      if ((p - eye).Length() < 70) return; Emit(p, new V3(), 0.14f, size * 1.2f, size * 5, 1.5f, new V3(1.2f, 0.95f, 0.7f), true); Emit(p, new V3(), 0.35f, size * 0.8f, size * 1.8f, 1.1f, new V3(1.3f, 0.5f, 0.15f), true); Emit(p, new V3(), 0.10f, size * 2, size * 8, 0.6f, TeamGlow(team), true);
      for (int i = 0; i < (size > 10 ? 4 : 2); i++) Emit(p + new V3(Rnd(-0.4f, 0.4f), Rnd(-0.3f, 0.4f), Rnd(-0.4f, 0.4f)) * size, new V3(Rnd(-6, 6), Rnd(1, 9), Rnd(-6, 6)), Rnd(1.0f, 2.0f), size * 0.45f, size * 0.45f, 0.65f, look.Sky * 0.30f + look.Sun * 0.06f);
    }

    // ---------------- the walkers ----------------
    void DrawWar(Zone z)
    {
      foreach (var m in z.Walkers) { m.Seen = false; if (m.S > camS - 90 && m.S < camS + 1200) March(m); }
    }

    // A tapered block from a to b, its cross-section w by d (half widths, along ax and ay) at either end.
    void Slab(V3 a, V3 b, V3 ax, V3 ay, float w0, float d0, float w1, float d1, SkyTex tex, V3 c, bool lit = true)
    {
      const float metres = 30; V3 P(V3 m, float x, float y) => m + ax * x + ay * y; V3 a0 = P(a, w0, d0), a1 = P(a, -w0, d0), a2 = P(a, -w0, -d0), a3 = P(a, w0, -d0), b0 = P(b, w1, d1), b1 = P(b, -w1, d1), b2 = P(b, -w1, -d1), b3 = P(b, w1, -d1); var mid = (a + b) * 0.5f; float len = (b - a).Length() / metres, shift = Hash((int)(w0 * 37), (int)(d1 * 53));
      void F(V3 p, V3 q, V3 s, V3 t, float wide, float tall) { var n = V3.Cross(q - p, t - p); if (n.Length() < 1e-4f) n = V3.Cross(s - q, t - q); n = n.Norm(); var m = (p + q + s + t) * 0.25f; if (V3.Dot(n, m - mid) < 0) n = n * -1; if (V3.Dot(n, m - eye) > 0) return; Flat(p, q, s, t, tex, lit ? Mul(c, Light(n)) : c, SkyRaster.TwoSided | (lit ? 0 : SkyRaster.Glowing), shift, 0, shift + wide, tall); }
      float u = 2 * Math.Max(w0, w1) / metres, v = 2 * Math.Max(d0, d1) / metres; F(a0, a1, b1, b0, u, len); F(a1, a2, b2, b1, v, len); F(a2, a3, b3, b2, u, len); F(a3, a0, b0, b3, v, len); F(a0, a1, a2, a3, u, v); F(b0, b1, b2, b3, u, v);
    }

    void MakeGrime()
    {
      if (grime == null) grime = new SkyTex(9, (x, y) =>
      {
        // sun-bleached paint gone to rust: plates, rivets, streaks running down from the seams, soot and mud
        float u = x / 512f, v = y / 512f, big = Many(u, v, 4, 4, 210), fine = Many(u, v, 40, 3, 214), run = Many(u, 0.37f, 48, 3, 217), rust = Clamp((Many(u, v, 7, 5, 221) - 0.50f) * 5, 0, 1); int px = (x + (y / 128 & 1) * 85) % 171, py = y % 128; bool seam = px < 3 || py < 3; bool rivet = !seam && (px % 14 < 3 && (py > 7 && py < 11 || py > 117 && py < 121));
        float drip = Clamp((run - 0.46f) * 4, 0, 1) * (py / 128f), soot = Clamp((big - 0.52f) * 3.5f, 0, 1), l = 0.62f + 0.10f * Hash(x / 171 + y / 128 * 5, 9) + 0.26f * (fine - 0.5f); if (seam) l *= 0.38f; if (rivet) l *= 1.25f;
        var c = Mix(new V3(0.86f, 0.84f, 0.74f) * l, new V3(0.44f, 0.24f, 0.12f) * (0.6f + 0.7f * fine), Math.Min(1, 0.75f * rust + 0.60f * drip)); c = c * (1 - 0.62f * soot) * (1 - 0.28f * drip); return SkyTex.Argb(1, c.X, c.Y, c.Z);
      });
    }

    // One of them: a slab-sided hull on six or eight legs, a railgun on its back and laser guns along its sides. m.At is the belly.
    void March(Walker m)
    {
      MakeGrime();
      float K = m.Size; bool astride = m.Side == 0; int k0 = m.Side > 0 ? 1 : 0; const float Tall = 56, Stride = 26;
      V3 Mid(double s) { if (m.Wade != 0) { Pose(s, out var mo, out _); mo.Y = -4; return mo; } if (!astride) return Plateau(s, k0, 27 * K); return (Plateau(s, 0, 14) + Plateau(s, 1, 14)) * 0.5f; }
      var c0 = Mid(m.S - 40); var c1 = Mid(m.S + 40); var f = c1 - c0; f = (f.Length() < 1 ? Fwd(heading) : f.Norm()) * m.Dir; var r = V3.Cross(Up, f).Norm(); var u = V3.Cross(f, r).Norm(); float sway = 0.8f * Sin(m.Walk / Stride * 6.2832f) - 1.6f * m.Recoil;
      m.At = (c0 + c1) * 0.5f + Up * ((Tall + sway) * K); float low = 0; if (m.Down > 0)
      {
        // buckles at the knees, hangs there, then goes over sideways, and settles as it lands
        float sag = Smooth(Clamp(m.Down / 0.40f, 0, 1)), q = Clamp((m.Down - 0.36f) / 0.57f, 0, 1); q *= q; low = Smooth(q) * 0.4f + q * 0.6f; float tilt = -m.Lean * (0.10f * sag + 0.22f * low) + 0.03f * Sin(m.Down * 40) * (1 - low) * sag; Pose(m.S, out var o, out float h); o.Y = 0; var side = Side(h);
        m.At = (m.At - Up * (16 * sag)) * (1 - low) + (o + side * (WreckX * m.Lean) + Up * 13) * low; f = (Fwd(h) + Up * (0.05f * low)).Norm(); r = (side * Cos(tilt) - Up * Sin(tilt)).Norm(); u = V3.Cross(f, r).Norm(); r = V3.Cross(u, f).Norm();
      }
      m.F = f; m.R = r; if (!ras.Sees(m.At, 95 * K)) return; m.Seen = true;
      var paint = new V3(1.18f, 1.14f, 1.06f) + new V3(1.0f, 0.6f, 0.3f) * (0.5f * m.Hurt); var dark = new V3(0.62f, 0.60f, 0.58f); var mud = new V3(0.88f, 0.68f, 0.50f); var at = m.At;
      V3 W(float x, float y, float d) => at + (r * x + u * y + f * d) * K;
      void B(float x0, float y0, float d0, float x1, float y1, float d1, float w0, float e0, float w1, float e1, V3 c) => Slab(W(x0, y0, d0), W(x1, y1, d1), r, f, w0 * K, e0 * K, w1 * K, e1 * K, grime, c);
      // hull: belly, sides that lean out and in again, a flat back; blunt at both ends
      float wide = astride && m.Wade == 0 ? 1.5f : 1; B(0, -5, 0, 0, 3, 0, 9 * wide, 44, 13 * wide, 52, dark); B(0, 3, 0, 0, 18, 0, 14 * wide, 54, 20 * wide, 60, paint); B(0, 18, 0, 0, 33, 0, 20 * wide, 60, 13 * wide, 50, paint); B(0, 33, -6, 0, 38, -6, 9 * wide, 34, 8 * wide, 31, dark); B(0, 6, 57, 0, 24, 59, 9 * wide, 6, 11 * wide, 5, dark); B(0, 8, -58, 0, 26, -58, 10 * wide, 7, 8 * wide, 6, dark);
      foreach (int s in new[] { -1, 1 }) { B(s * 5, 26, -50, s * 5, 50, -54, 2.6f, 2.6f, 2.2f, 2.2f, dark); for (int i = -1; i <= 1; i++) B(s * 17.5f * wide, 5, i * 34, s * 20.6f * wide, 17, i * 34, 2.0f, 11, 2.0f, 12, i == 0 ? mud : dark); }
      // legs
      int pairs = astride ? 4 : 3; for (int i = 0; i < pairs; i++) foreach (int s in new[] { -1, 1 })
        {
          int id = i * 2 + (s + 1) / 2; float along = (i - (pairs - 1) * 0.5f) * (m.Wade != 0 ? 35 : astride ? 30 : 38) * K, off = ((i + (s + 1) / 2) % 2) * 0.5f + i * 0.08f, p = m.Walk / (Stride * K) + off; long n = (long)Math.Floor(p); float g = p - n, sw = Smooth(Clamp((g - 0.72f) / 0.28f, 0, 1)), rel = (n + sw + 0.5f - p) * Stride * K, up = Sin(sw * 3.1416f) * 9 * K;
          double fs = m.S + m.Dir * (along + rel); int sideOnRoute = s * m.Dir; var foot = astride ? Plateau(fs, sideOnRoute > 0 ? 1 : 0, 14) : Plateau(fs, k0, 27 * K + sideOnRoute * m.Side * 19 * K); if (m.Wade != 0) { Pose(fs, out foot, out float wh); float wx = sideOnRoute * 31.5f + WadeShift(m, i); foot = foot + Side(wh) * wx; foot.Y = -4; m.FootS[id] = fs; m.FootX[id] = wx; } foot.Y += up; if (low > 0) { var nd = At((long)Math.Round(fs / Step)); float y = 58 + 9 * i, wall = nd.P == null ? 62 : WallAt(nd, sideOnRoute > 0 ? 1 : 0, y); Pose(fs, out var fo, out float fh); fo.Y = 0; bool holds = sideOnRoute == m.Lean; var end = fo + Side(fh) * (sideOnRoute * (holds ? wall - 6 : Math.Min(wall - 4, 74))) + Up * (holds ? y : 8 + 7 * i); foot = foot + (end - foot) * low; }
          if (m.Step[id] != n) { if (m.Step[id] != 0 && m.Wade != 0) for (int j = 0; j < 12; j++) { float sa = j * 0.524f; Emit(foot + new V3(Cos(sa) * 12, 5, Sin(sa) * 12), new V3(Cos(sa) * Rnd(5, 12), Rnd(12, 26), Sin(sa) * Rnd(5, 12)), Rnd(0.8f, 1.4f), 3, 9, 0.7f, look.Sky * 1.05f + look.Sun * 0.45f); } else if (m.Step[id] != 0) for (int j = 0; j < 4; j++) Emit(foot + new V3(Rnd(-9, 9), 2, Rnd(-9, 9)), new V3(Rnd(-9, 9), Rnd(3, 8), Rnd(-9, 9)), Rnd(1.2f, 2.0f), 7, 14, 0.45f, Mul(new V3(0.9f, 0.72f, 0.55f), look.Sky * 0.5f + look.Sun * 0.3f)); m.Step[id] = n; }
          var hip = W(s * 17 * wide, 6, along / K); var ankle = foot + Up * (9 * K); var d = ankle - hip; float len = d.Length(), bone = Math.Max(m.Wade != 0 ? 32 * K : astride ? 48 * K : 26.5f * K, len * 0.506f), bow = (float)Math.Sqrt(Math.Max(0, bone * bone - len * len * 0.25f)); d = d * (1 / Math.Max(1, len)); var outw = astride && m.Wade == 0 ? Up + r * (s * 0.8f) : f + r * (s * 0.25f); outw = (outw - d * V3.Dot(outw, d)).Norm(); var knee = hip + d * (len * 0.5f) + outw * bow; float th = astride ? 1.25f : 1;
          var a1 = (hip - knee).Norm(); var a2 = (knee - ankle).Norm(); var x1 = (r - a1 * V3.Dot(r, a1)).Norm(); var x2 = (r - a2 * V3.Dot(r, a2)).Norm(); if (Math.Abs(V3.Dot(r, a1)) > 0.93f) x1 = V3.Cross(f, a1).Norm(); var y1 = V3.Cross(a1, x1); var y2 = V3.Cross(a2, x2);
          Slab(hip - r * (s * 3 * K), hip + r * (s * 5 * K), f, u, 8.5f * K, 8.5f * K, 7 * K, 7 * K, grime, dark); Slab(knee, hip, x1, y1, 3.6f * th * K, 4.4f * th * K, 4.6f * th * K, 6 * th * K, grime, paint); Slab(ankle, knee, x2, y2, 3.4f * th * K, 4.2f * th * K, 4.2f * th * K, 5.2f * th * K, grime, paint * 0.9f); Slab(knee - x1 * (5.6f * th * K), knee + x1 * (5.6f * th * K), y1, a1, 6.2f * th * K, 6.2f * th * K, 6.2f * th * K, 6.2f * th * K, grime, dark);
          Slab(foot + Up * (4 * K), ankle + Up * (1.5f * K), r, f, 7 * K, 7.5f * K, 4 * K, 4.5f * K, grime, dark); Slab(foot - Up * (3 * K), foot + Up * (4.5f * K), r, f, 11 * K, 12 * K, 9 * K, 10 * K, grime, mud);
        }
      // the railgun on its back
      var aim = m.Aim; var gs = V3.Cross(Up, aim).Norm(); var gu = V3.Cross(aim, gs); var flat = V3.Cross(gs, Up); var piv = W(0, 46, 8); var back = aim * (-9 * m.Recoil * K); B(0, 33, 8, 0, 41, 8, 11, 13, 9, 11, dark); Slab(piv - Up * (6 * K), piv + Up * (6 * K), gs, flat, 10 * K, 15 * K, 7 * K, 11 * K, grime, paint);
      foreach (int s in new[] { -1, 1 }) Slab(piv + gs * (s * 2.7f * K) + aim * (8 * K) + back, piv + gs * (s * 2.7f * K) + aim * (68 * K) + back, gs, gu, 1.5f * K, 3.2f * K, 1.1f * K, 2.2f * K, grime, dark); Slab(piv + aim * (12 * K) + back, piv + aim * (62 * K) + back, gs, gu, 1.1f * K, 1.0f * K, 1.0f * K, 0.8f * K, null, TeamGlow(1) * (0.25f + 0.45f * kick * playing + 1.2f * m.Recoil), false); foreach (int j in new[] { 24, 42 }) Slab(piv + aim * (j * K) + back, piv + aim * ((j + 4) * K) + back, gs, gu, 5.2f * K, 4.4f * K, 5.2f * K, 4.4f * K, grime, paint); m.Guns[0] = piv + aim * (72 * K) + back;
      // two laser guns a side, plain barrels in plain mounts
      for (int i = 0; i < 4; i++) { int s = i % 2 * 2 - 1; if (m.Down > 0 && s == m.Lean) continue; float d = i < 2 ? 40 : -22; var from = W(s * 20 * wide, 20, d); var o2 = (r * s + f * (i < 2 ? 0.35f : 0.05f)).Norm(); var up2 = V3.Cross(o2, V3.Cross(u, o2).Norm()); var si = V3.Cross(u, o2).Norm(); Slab(from - o2 * (3 * K), from + o2 * (5 * K), si, up2, 5 * K, 5 * K, 3.6f * K, 3.6f * K, grime, dark); foreach (int j in new[] { -1, 1 }) Slab(from + o2 * (4 * K) + si * (j * 1.6f * K), from + o2 * (22 * K) + si * (j * 1.6f * K), si, up2, 0.9f * K, 0.9f * K, 0.7f * K, 0.7f * K, grime, dark); m.Guns[1 + i] = from + o2 * (23 * K); }
      // a slit of light at the front where the crew looks out
      { var a = W(-6 * wide, 27, 56.5f); var b = W(6 * wide, 27, 56.5f); Slab(a, b, u, f, 0.8f * K, 1.5f * K, 0.8f * K, 1.5f * K, null, new V3(1.5f, 0.75f, 0.25f) * (m.Down > 0 ? 0.35f + 0.65f * Hash((int)(time * 14), m.Look) * (1 - low) : 1), false); }
    }

    // Beams and slugs.
    void DrawWarfire(Zone z)
    {
      foreach (var q in bolts)
      {
        var a = new V3((float)(q.AX - originX), q.AY, (float)(q.AZ - originZ)); var b = new V3((float)(q.BX - originX), q.BY, (float)(q.BZ - originZ)); var c = TeamGlow(q.Team); float far = (a + b - eye * 2).Length() * 0.5f, hz = 1 - 0.6f * ras.Haze(far, false), least = far * 0.0011f, big = q.Wide;
        if (!q.Rail) { float t = q.Age / 0.30f, w = (1 - t * t) * (0.8f + 0.2f * Sin(q.Age * 160)); Line(a, b, Math.Max(least, 3.4f * big) * w, c, 0.30f * hz); Line(a, b, Math.Max(least, 1.5f * big) * w, c, 0.75f * hz); Line(a, b, Math.Max(least * 0.6f, 0.5f * big) * w, new V3(1, 1, 1), hz); if (q.Hit) Bill(b, 15 * w, 15 * w, glow, c, 0.9f, true); continue; }
        // a railgun: gone in a flash, and a corkscrew of hot air left hanging
        float age = q.Age / 1.1f; if (q.Age < 0.12f) { float w = 1 - q.Age / 0.12f; Line(a, b, Math.Max(least * 1.4f, 5 * big) * w, new V3(0.7f, 0.85f, 1.3f), 0.6f); Line(a, b, Math.Max(least, 1.6f * big), new V3(1.2f, 1.2f, 1.2f), 1); }
        Line(a, b, Math.Max(least, (0.7f + 1.6f * age) * big), Mix(new V3(0.8f, 0.9f, 1.2f), c, 0.4f), 0.55f * (1 - age) * (1 - age) * hz); var d = b - a; float len = d.Length(); d = d * (1 / Math.Max(1, len)); var s1 = V3.Cross(d, Up).Norm(); var s2 = V3.Cross(s1, d); int n = Math.Min(70, (int)(len / (5 * big))); var last = a; for (int i = 1; i <= n; i++) { float an = i * 0.9f, rad = (2 + 5 * age) * big; var p = a + d * (len * i / n) + (s1 * Cos(an) + s2 * Sin(an)) * rad; Streak(last, p, Math.Max(least * 0.7f, 0.35f * big), c, 0.5f * (1 - age) * hz, 0.5f * (1 - age) * hz); last = p; }
      }
      // the rest of the battle, far up the canyon: sparks of fire going both ways
      if (playing > 0.2f && war > 0.02f) for (int i = 0; i < 16; i++)
        {
          float rate = 0.9f + 0.5f * Hash(i, 3), cyc = time * rate + Hash(i, 1) * 9, t = cyc % 1; int id = (int)cyc; if (t > 0.35f || Hash(i, id) > 0.25f + 0.75f * energy) continue; float side = Hash(i + 7, id) > 0.5f ? 1 : -1, y = 130 + 110 * Hash(i, id + 5); double s = flown + 420 + 380 * Hash(i, id + 9); Pose(s, out var o, out float h); o.Y = 0; float k = t / 0.35f; var a = o + Side(h) * (side * (150 - 330 * k)) + Up * (y + 30 * k); var b = a - Side(h) * (side * 26) + Up * 2.4f; Streak(a, b, 0.9f, TeamGlow(side > 0 ? 0 : 1), 0.1f, 0.8f * war);
        }
      void Line(V3 a, V3 b, float w, V3 c, float al) { for (int i = 0; i < 4; i++) Streak(a + (b - a) * (i / 4f), a + (b - a) * ((i + 1) / 4f), w, c, al, al); }
    }
  }
}
