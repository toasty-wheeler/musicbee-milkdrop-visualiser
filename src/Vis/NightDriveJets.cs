using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Night Drive's jets: a pack of swing-wing Tomcats that overtakes the car with wings swept, then
  // scatters with wings spread. One of them shows off first: it dives at the road ahead, scorches
  // it with its afterburners, barrel-rolls up and peels away to one side.
  public sealed partial class NightDrive
  {
    sealed class Plane
    {
      public double X, Z, S;
      public float Y, Heading, Speed, Age, Blink, Bank, BankV, RollRamp, Turned, Pitch, SplitAt, SplitBase, Turn, Climb, Wings, Burn;      // Wings: 0 swept .. 1 spread
      public V3 V; public bool Diver, Planned; public int Slot, Phase; public float PhaseT, D0, D1, Lat0, Alt0, RollSide, Dust;    // Slot: place in the pack, left to right; Phase: 0 normal, 1 dive, 2 showing off
      public readonly List<TrailPt> Trail = new List<TrailPt>(), TipL = new List<TrailPt>(), TipR = new List<TrailPt>();
    }
    readonly List<Plane> planes = new List<Plane>();
    const float PlaneFadeAt = 10f, PlaneFadeLen = 6f;                       // fade into a light, then the light fades
    const float DiveTime = 1.7f, LowTime = 0.5f, LowAlt = 4.2f;
    float planeTimer = 1f, speedNow = 40f;
    static readonly bool manyDives = Environment.GetEnvironmentVariable("ND_DIVE") == "1";   // test hook

    struct Puff { public double X, Z; public float Y, Age, Life, Size, VX, VZ; public uint Seed; }
    readonly List<Puff> puffs = new List<Puff>();

    static float Smooth01(float t) { t = Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    static float Hermite(float a, float va, float b, float vb, float t, float len)
    {
      float u = Clamp(t / len, 0, 1), u2 = u * u, u3 = u2 * u;
      return a * (2 * u3 - 3 * u2 + 1) + va * len * (u3 - 2 * u2 + u) + b * (-2 * u3 + 3 * u2) + vb * len * (u3 - u2);
    }

    // Room for the stunt: no tunnel or rock gallery ahead, and nothing across the road where the jet is low.
    bool DiveClear(float d1)
    {
      double low = carS + speedNow * DiveTime + d1;
      long i0 = (long)((carS + 20) / Step), i1 = (long)((low + 190) / Step);
      long l0 = (long)((low - 35) / Step), l1 = (long)((low + LowTime * (speedNow + 20) + 30) / Step);
      for (long i = i0; i <= i1; i++)
      {
        int bio = SceneryBiome(i);
        if (NearTunnel(i) || (bio == Coast && InGallery(i))) return false;
        if (i < l0 || i > l1) continue;
        if (decks.ContainsKey(i) || (bio == City ? CityBlocks(i) : bio == Vapor && i % 140 == 40)) return false;
      }
      return true;
    }

    void UpdatePlanes(float dt, V3 carPos, float heading)
    {
      planeTimer -= dt;
      // A pack in V formation flies straight over the car from behind, then breaks: the leader
      // pulls up, the wingmen bank away left and right one after another.
      if (planeTimer <= 0 && planes.Count == 0)
      {
        planeTimer = 7f + (float)rnd.NextDouble() * 6f;
        int n = 3 + rnd.Next(3), diver = 1 + rnd.Next(2);
        // aim down the stretch of road ahead (chord to a point ~140 units on), not the current heading
        Pose(carS + 140, out V3 ahead, out _);
        var dir = new V3(ahead.X - carPos.X, 0, ahead.Z - carPos.Z).Norm();
        float aim = (float)Math.Atan2(dir.X, dir.Z);
        var f = Fwd(aim); var r = Right(aim);
        float alt = 36 + (float)rnd.NextDouble() * 6, speed = speedNow + 26 + (float)rnd.NextDouble() * 12;
        float split = 2.6f + (float)rnd.NextDouble() * 0.6f;
        for (int k = 0; k < n; k++)
        {
          int rank = (k + 1) / 2, side = k == 0 ? 0 : (k % 2 == 1 ? -1 : 1);
          var start = carPos - f * (32 + rank * 9) + r * (side * rank * 8.5f);
          planes.Add(new Plane
          {
            X = start.X + originX, Z = start.Z + originZ, Y = carPos.Y + alt + rank * 0.6f,
            Heading = aim, Speed = speed, Blink = (float)rnd.NextDouble(), Diver = k == diver,
            SplitBase = split, Slot = side * rank, SplitAt = split + rank * 0.35f,                                   // outer jets break later
            Turn = side == 0 ? 0 : side * (0.55f + 0.2f * rank),              // rad/s
            Climb = side == 0 ? 9f : 4f + rank * 1.5f,
          });
        }
      }
      for (int i = planes.Count - 1; i >= 0; i--)
      {
        var p = planes[i];
        p.Age += dt; p.Blink += dt;
        float y0 = p.Y;
        long here = (long)(carS / Step); if (Biome(here) != Coast) here = (long)((carS + 300) / Step);   // or about to come out onto the coast
        bool coast = Biome(here) == Coast; int sea = coast ? -CliffSide(here) : 0;
        if (!p.Planned && p.Age > p.SplitBase - 0.1f)
        {
          p.Planned = true;
          if (coast)                                                              // everyone breaks out to sea, one after another, the nearest to it first
          {
            int order = p.Slot * sea;                                            // 2 seaward .. -2 next to the cliff
            p.Turn = sea * (0.62f + 0.08f * order); p.SplitAt = p.SplitBase + (2 - order) * 0.24f; p.Climb = 5f + 1.6f * (2 - order);
          }
        }
        // the diver peels off first, once the pack is just ahead of the car and the road is clear;
        // if the chance passes it simply breaks away with the others
        if (p.Diver && p.Phase == 0)
        {
          var rel = new V3((float)(p.X - originX), 0, (float)(p.Z - originZ)) - new V3(carPos.X, 0, carPos.Z);
          float d0 = V3.Dot(rel, Fwd(heading)), d1 = 44;
          if (d0 > 80 || p.Age > p.SplitAt + 0.5f) p.Diver = false;
          else if (d0 > 30 && DiveClear(d1))
          {
            // find the nearest spot on the road, so the path starts exactly where the jet is
            double best = carS + d0; float bd = float.MaxValue;
            for (double s = Math.Max(carS - 36, carS + d0 - 40); s <= carS + d0 + 40; s += 2)
            {
              Pose(s, out V3 rp, out _);
              float ex = (float)(p.X - originX) - rp.X, ez = (float)(p.Z - originZ) - rp.Z, dd = ex * ex + ez * ez;
              if (dd < bd) { bd = dd; best = s; }
            }
            Pose(best, out V3 at, out float ah);
            p.Phase = 1; p.PhaseT = 0; p.S = best; p.D0 = (float)(best - carS); p.D1 = d1;
            p.Lat0 = V3.Dot(new V3((float)(p.X - originX) - at.X, 0, (float)(p.Z - originZ) - at.Z), Right(ah));
            p.Alt0 = p.Y - at.Y;
            p.RollSide = coast ? sea : p.Turn < 0 ? -1 : 1;              // out to sea, never into the cliff
          }
        }

        float wantBank = 0, wantWings = 0, wantBurn = 0.25f;
        if (p.Phase == 1) FlyDive(p, dt, ref wantBurn);
        else if (p.Phase == 2) FlyShowOff(p, dt, ref wantWings, ref wantBurn);
        else
        {
          if (p.Age > p.SplitAt)
          {
            float t = Math.Min(1f, (p.Age - p.SplitAt) * 1.5f);
            wantBank = Math.Sign(p.Turn) * 1.05f;
            p.Heading += Math.Abs(p.Turn) * (float)Math.Sin(p.Bank) / 0.87f * dt;       // it only turns as far as it has rolled
            p.Y += p.Climb * t * dt;
            wantWings = 1;
          }
          RollTo(p, wantBank, 1.9f, dt);
          p.X += Math.Sin(p.Heading) * p.Speed * dt; p.Z += Math.Cos(p.Heading) * p.Speed * dt;
        }
        p.Wings += Clamp(wantWings - p.Wings, -dt * 1.1f, dt * 1.1f);          // the wings take about a second to swing
        p.Burn += (wantBurn - p.Burn) * Math.Min(1f, dt * 7f);
        float vy = dt > 1e-4f ? (p.Y - y0) / dt : 0;
        float wantPitch = Clamp((float)Math.Atan2(vy, Math.Max(20f, p.Speed)), -0.9f, 0.9f);
        if (p.Phase == 1 && p.PhaseT > DiveTime) wantPitch += 0.16f;           // nose up, burners on the tarmac
        p.Pitch += (wantPitch - p.Pitch) * Math.Min(1f, dt * 7f);

        Age(p.Trail, dt, 1.8f); Age(p.TipL, dt, 1.5f); Age(p.TipR, dt, 1.5f);
        double back = 3.5 * Math.Cos(p.Pitch);
        var tail = new TrailPt { X = p.X - Math.Sin(p.Heading) * back, Z = p.Z - Math.Cos(p.Heading) * back, Y = p.Y - 3.5f * (float)Math.Sin(p.Pitch) };
        bool fading = p.Age > PlaneFadeAt + PlaneFadeLen * 0.5f;            // the contrail stops halfway through the fade
        if (!fading && (p.Trail.Count == 0 || Math.Abs(p.Trail[p.Trail.Count - 1].X - tail.X) + Math.Abs(p.Trail[p.Trail.Count - 1].Z - tail.Z) > 1.5)) p.Trail.Add(tail);
        if (p.Age > PlaneFadeAt + PlaneFadeLen && p.Trail.Count == 0) planes.RemoveAt(i);
      }
      if (manyDives && planes.Count > 0 && planes[0].Age > 9) { planes.Clear(); planeTimer = 0; }
      UpdatePuffs(dt);
    }

    // Down onto the road ahead of the car, then a short low pass along it with the burners lit.
    void FlyDive(Plane p, float dt, ref float wantBurn)
    {
      p.PhaseT += dt;
      float t = p.PhaseT;
      p.Speed += (speedNow + 20 - p.Speed) * Math.Min(1f, dt * 1.5f);          // smooth: ignores the car's kick on each beat
      float d = t < DiveTime ? Hermite(p.D0, 25, p.D1, 14, t, DiveTime) : p.D1 + 14 * (t - DiveTime);
      p.S += Math.Max(15f, p.Speed + Clamp((float)(carS + d - p.S) * 2.5f, -30, 40)) * dt;
      float u = Smooth01(t / DiveTime);
      p.S = Math.Max(p.S, carS - 30);                                        // the road further back is gone
      Pose(p.S, out V3 road, out float hd);
      var pos = road + Right(hd) * (p.Lat0 * (1 - u));
      p.X = pos.X + originX; p.Z = pos.Z + originZ;
      p.Y = road.Y + p.Alt0 + (LowAlt - p.Alt0) * u;
      float turn = WrapAngle(hd - p.Heading);
      p.Heading += turn * Math.Min(1f, dt * 5f);
      float bank = -Math.Sign(p.Lat0) * 0.9f * (float)Math.Sin(Math.PI * Clamp(t / (DiveTime * 0.8f), 0, 1)) + Clamp(turn * 2.5f, -0.5f, 0.5f);
      RollTo(p, bank, 2.6f, dt);
      if (t > DiveTime - 0.35f)
      {
        wantBurn = 1;
        if (t > DiveTime - 0.1f) ScorchRoad(p, hd, road);
      }
      if (t > DiveTime + LowTime) { p.Phase = 2; p.PhaseT = 0; }
    }

    // Rolls towards a bank angle the way a heavy aircraft does: the roll rate itself has to build up and die away.
    static void RollTo(Plane p, float target, float maxRate, float dt)
    {
      float want = Clamp((target - p.Bank) * 1.5f, -maxRate, maxRate);
      p.BankV += (want - p.BankV) * Math.Min(1f, dt * 2.6f);
      p.Bank += p.BankV * dt;
    }

    // Pulls up off the road and rolls right round while peeling away. Flown rather than scripted: the wings
    // pull the jet towards its own "up", so the path corkscrews with the roll and carries on into the turn.
    void FlyShowOff(Plane p, float dt, ref float wantWings, ref float wantBurn)
    {
      if (p.PhaseT == 0) p.V = Fwd(p.Heading) * p.Speed;
      p.PhaseT += dt;
      float t = p.PhaseT;
      wantWings = 1; wantBurn = t < 3f ? 1f : 0.35f;
      if (t < 0.15f) { Pose(p.S = Math.Max(carS - 30, p.S + p.Speed * dt), out V3 road, out float hd); ScorchRoad(p, hd, road); }
      p.Speed += (speedNow + 34 - p.Speed) * Math.Min(1f, dt * 0.8f);

      // one full turn, ending banked over for the peel-off; levels out again once it is well away
      // A little dip the wrong way winds it up, then the roll starts slowly, whips round, and eases into a steep bank.
      float end = (float)Math.PI * 2 + (p.Turned < 1.5f ? 1.3f : 0.25f);
      float target = t < 0.22f ? -0.35f : end;
      float want = Clamp((p.RollSide * target - p.Bank) * 1.9f, -3.5f, 3.5f);
      p.RollRamp = t < 0.22f ? 4f : 2.2f + 9f * Smooth01((t - 0.22f) / 1f);     // rad/s2: how hard the ailerons bite
      p.BankV += Clamp(want - p.BankV, -p.RollRamp * dt, p.RollRamp * dt);
      p.Bank += p.BankV * dt;

      var f = p.V.Norm();
      var r0 = Right((float)Math.Atan2(f.X, f.Z));
      var u0 = V3.Cross(f, r0).Norm(); if (u0.Y < 0) u0 = u0 * -1;
      var lift = u0 * (float)Math.Cos(p.Bank) + r0 * (float)Math.Sin(p.Bank);
      float peel = Smooth01((Math.Abs(p.Bank) - 5.2f) / 1.6f) * (p.Turned < 1.5f ? 1 : 0);   // out of the roll: haul it round
      float pull = t < 0.7f ? 55 * Smooth01(t / 0.3f) : 28f + 24f * peel;
      // pulls hard while banked towards its exit and eases off on the far side of the roll, so it turns away as it rolls
      if (t > 0.5f) pull *= 1 + 0.75f * (float)Math.Sin(p.Bank * p.RollSide);
      var acc = lift * pull - Up * 7f;
      acc = acc + Up * (2f * Math.Max(0, 14 - p.V.Y) * Smooth01((t - 0.8f) / 0.4f));      // keeps climbing even while on its back
      if (t > 2f) acc = acc - Up * (2f * Math.Max(0, p.V.Y - 16));
      p.V = p.V + acc * dt;
      p.V = p.V.Norm() * p.Speed;
      p.X += p.V.X * dt; p.Z += p.V.Z * dt; p.Y += p.V.Y * dt;
      float dh = WrapAngle((float)Math.Atan2(p.V.X, p.V.Z) - p.Heading);
      p.Heading += dh; p.Turned += dh * p.RollSide;
    }

    void ScorchRoad(Plane p, float hd, V3 road)
    {
      p.Dust += p.Speed * 0.016f;
      while (p.Dust > 2.2f && puffs.Count < 60)
      {
        p.Dust -= 2.2f;
        float side = (float)(rnd.NextDouble() - 0.5) * 2;
        var at = road - Fwd(hd) * (4f + 2f * (float)rnd.NextDouble()) + Right(hd) * (side * 2.2f);
        var v = Right(hd) * (side * (4f + 3 * (float)rnd.NextDouble()));      // blown out to both sides
        puffs.Add(new Puff { X = at.X + originX, Z = at.Z + originZ, Y = road.Y + 0.2f, VX = v.X, VZ = v.Z, Life = 0.9f + 0.6f * (float)rnd.NextDouble(), Size = 0.45f + 0.45f * (float)rnd.NextDouble(), Seed = (uint)rnd.Next() });
      }
    }

    void UpdatePuffs(float dt)
    {
      for (int i = puffs.Count - 1; i >= 0; i--)
      {
        var p = puffs[i]; p.Age += dt;
        if (p.Age > p.Life) { puffs.RemoveAt(i); continue; }
        float slow = (float)Math.Exp(-1.6f * p.Age);
        p.X += p.VX * slow * dt; p.Z += p.VZ * slow * dt; p.Y += 0.7f * dt;
        puffs[i] = p;
      }
    }

    // Flat cartoon puffs in the tyre-smoke colour, glowing orange for a moment while the burners are on them.
    void DrawJetSmoke()
    {
      int core = Preset == 1 ? Neon(0.33f, 0.45f) : Preset == 2 ? Surface.Rgb(250, 228, 222) : Surface.Rgb(225, 216, 255);
      int hot = Preset == 1 ? Neon(0.05f) : Surface.Rgb(255, 160, 70);
      foreach (var p in puffs)
      {
        float t = p.Age / p.Life, size = p.Size * (0.35f + 1.5f * (float)Math.Sqrt(t));
        var c = new V3((float)(p.X - originX), p.Y + size * 0.45f, (float)(p.Z - originZ));
        if (!r3.Project(c, out float cx, out float cy, out float z) || z < 1.2f) continue;
        if (!r3.Project(c + Up * size, out float ux, out float uy, out _)) continue;
        float rad = (float)Math.Sqrt((ux - cx) * (ux - cx) + (uy - cy) * (uy - cy));
        float alpha = 1.1f * (1 - Smooth01((t - 0.35f) / 0.65f)) * Clamp((z - 1.2f) / 3f, 0, 1);   // thins out as the car drives through
        if (alpha <= 0.03f || rad < 0.5f) continue;
        int col = Surface.Lerp(hot, core, (int)(256 * Clamp(p.Age / 0.35f, 0, 1)));
        const int N = 9;
        float px = 0, py = 0;
        for (int k = 0; k <= N; k++)
        {
          double a = k * Math.PI * 2 / N;
          float rr = rad * (0.78f + 0.4f * Hash01(p.Seed + (uint)(k % N) * 7919u));
          float x = cx + (float)Math.Cos(a) * rr, y = cy + (float)Math.Sin(a) * rr * 0.8f;
          if (k > 0) r3.DitherTriangle(cx, cy, px, py, x, y, 1f / z, col, alpha);
          px = x; py = y;
        }
      }
    }

    void DrawPlanes()
    {
      int sky = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(70, 35, 85) : Surface.Rgb(22, 10, 48);
      foreach (var p in planes)
      {
        float ft = Clamp((p.Age - PlaneFadeAt) / PlaneFadeLen, 0, 1);
        float vis = Smooth01(1 - Clamp(ft / 0.55f, 0, 1));                         // the jet itself is gone a little past halfway
        float glow = Smooth01(ft < 0.4f ? ft / 0.4f : 1 - (ft - 0.4f) / 0.6f);     // a light swells as it goes, then dims away
        var c = new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ));
        if (vis > 0.01f) DrawTomcat(p, c, vis, sky);
        if (glow > 0.01f && Preset != 1 && r3.ProjectVisible(c, out float gx2, out float gy2))
        {
          int lc = Preset == 2 ? Surface.Rgb(255, 220, 180) : Surface.Rgb(230, 225, 255);
          r3Surface.Glow(gx2, gy2, Dot * (3 + 9 * glow), Surface.Scale(lc, (int)(120 * glow)));
          r3Surface.Glow(gx2, gy2, Dot * (1.5f + 2.5f * glow), Surface.Scale(lc, (int)(255 * glow)));
        }
        else if (glow > 0.01f && Preset == 1 && r3.ProjectVisible(c, out float gx3, out float gy3))
          r3Surface.Glow(gx3, gy3, Dot * (2 + 4 * glow), Surface.Scale(Neon(0.9f), (int)(255 * glow)));
        // vapour off the wingtips while the show-off pulls hard
        foreach (var tip in new[] { p.TipL, p.TipR })
          for (int i = 1; i < tip.Count; i++)
          {
            float fade = 1 - Clamp(tip[i].Age / 1.5f, 0, 1);
            r3.Line(T(tip[i - 1], 0), T(tip[i], 0), Surface.Scale(Preset == 1 ? Neon(0.5f) : Surface.Rgb(235, 240, 255), (int)(230 * fade)));
          }
        // contrail
        for (int i = 1; i < p.Trail.Count; i++)
        {
          float fade = 1 - Clamp(p.Trail[i].Age / 1.8f, 0, 1);
          r3.Line(T(p.Trail[i - 1], 0), T(p.Trail[i], 0), Surface.Scale(Preset == 1 ? Neon(0.9f) : Surface.Rgb(220, 220, 240), (int)(150 * fade)));
        }
      }
    }

    // F-14: long nose and canopy, flat body between two engine boxes, swing wings, twin fins and tailplanes.
    void DrawTomcat(Plane p, V3 c, float vis, int sky)
    {
      const float sc = 1.1f;
      var r0 = Right(p.Heading);
      float cp = (float)Math.Cos(p.Pitch), sp = (float)Math.Sin(p.Pitch), cb = (float)Math.Cos(p.Bank), sb = (float)Math.Sin(p.Bank);
      var f = Fwd(p.Heading) * cp + Up * sp;
      var u0 = Up * cp - Fwd(p.Heading) * sp;
      // positive bank = turning right = right wing down
      var r = r0 * cb - u0 * sb;
      var up = u0 * cb + r0 * sb;
      V3 P(float x, float y, float z) => c + r * (x * sc) + up * (y * sc) + f * (z * sc);
      int Fd(int col) => Preset == 1 ? 0 : Surface.Lerp(sky, col, (int)(vis * 256));
      int o = Surface.Lerp(sky, Neon(0.9f, 1f), (int)(vis * 256));
      int baseC = Preset == 2 ? Surface.Rgb(132, 120, 138) : Surface.Rgb(92, 90, 128);
      int top = Fd(baseC), side = Fd(Surface.Scale(baseC, 185)), under = Fd(Surface.Scale(baseC, 130)), wing = Fd(Surface.Scale(baseC, 225)), glass = Fd(Surface.Rgb(24, 22, 40));
      void Hull(float x, float hw0, float yb0, float yt0, float z0, float hw1, float yb1, float yt1, float z1, bool cap)
      {
        V3 a0 = P(x - hw0, yb0, z0), a1 = P(x + hw0, yb0, z0), a2 = P(x + hw0, yt0, z0), a3 = P(x - hw0, yt0, z0);
        V3 b0 = P(x - hw1, yb1, z1), b1 = P(x + hw1, yb1, z1), b2 = P(x + hw1, yt1, z1), b3 = P(x - hw1, yt1, z1);
        Quad(a3, a2, b2, b3, top, o, false, true); Quad(a0, a1, b1, b0, under, o, false, true);
        Quad(a0, a3, b3, b0, side, o, false, true); Quad(a1, a2, b2, b1, side, o, false, true);
        if (cap) Quad(a0, a1, a2, a3, under, o, false, true);
      }
      Hull(0, 0.42f, -0.2f, 0.42f, 0.4f, 0.32f, -0.2f, 0.36f, 3.0f, false);       // forward fuselage
      Hull(0, 0.32f, -0.2f, 0.36f, 3.0f, 0.02f, 0.0f, 0.06f, 4.9f, false);        // nose
      Hull(0, 0.95f, -0.08f, 0.2f, -3.0f, 0.95f, -0.08f, 0.3f, 0.9f, true);       // flat back
      foreach (int s in new[] { -1, 1 })
      {
        Hull(s * 0.78f, 0.27f, -0.38f, 0.18f, -3.5f, 0.34f, -0.5f, 0.24f, 1.3f, true);                     // engine
        Quad(P(s * 0.35f, 0.22f, 2.3f), P(s * 1.5f, 0.2f, 0.2f), P(s * 1.5f, 0.2f, -1.5f), P(s * 0.35f, 0.22f, -1.5f), wing, o, false, true);   // glove
        // swing wing: 68 degrees back when swept, 18 when spread
        float sw = (68 - 50 * Smooth01(p.Wings)) * (float)Math.PI / 180, dx = (float)Math.Cos(sw), dz = (float)Math.Sin(sw);
        const float L = 4.1f;
        float lx = 1.25f, lz = 0.45f, tx = lx + dx * L, tz = lz - dz * L;
        Quad(P(s * lx, 0.17f, lz), P(s * tx, 0.17f, tz), P(s * (tx - 0.55f * dz * 0.6f), 0.17f, tz - 0.6f), P(s * (lx - 0.35f), 0.17f, lz - 1.75f), wing, o, false, true);
        Quad(P(s * 0.8f, 0.15f, -1.7f), P(s * 1.05f, 1.75f, -3.0f), P(s * 1.05f, 1.75f, -3.7f), P(s * 0.8f, 0.15f, -3.3f), side, o, false, true);        // fin
        Quad(P(s * 1.0f, -0.1f, -2.4f), P(s * 2.5f, -0.1f, -3.7f), P(s * 2.5f, -0.1f, -4.1f), P(s * 1.0f, -0.1f, -3.6f), side, o, false, true);          // tailplane
        // afterburner
        if (r3.ProjectVisible(P(s * 0.78f, -0.1f, -3.6f), out float ax, out float ay) && r3.Project(P(s * 0.78f, -0.1f, -3.6f), out _, out _, out float az))
          r3Surface.Glow(ax, ay, Dot * (1.5f + p.Burn * Math.Min(18f, 200f / Math.Max(4f, az))), Surface.Scale(Surface.Rgb(255, 150, 60), (int)(vis * (110 + 145 * p.Burn))));
        if (p.Burn > 0.3f)
        {
          float len = (1.5f + 3.2f * p.Burn) * (0.85f + 0.3f * (float)rnd.NextDouble()) * vis;
          for (int k = 0; k < 2; k++)
          {
            float w = k == 0 ? 0.26f : 0.13f, l = k == 0 ? len : len * 0.55f;
            int fc = Preset == 1 ? Neon(0.05f, k == 0 ? 0.7f : 1f) : k == 0 ? Surface.Rgb(255, 130, 50) : Surface.Rgb(255, 235, 190);
            q[0] = P(s * 0.78f - w, -0.1f, -3.52f - k * 0.02f); q[1] = P(s * 0.78f + w, -0.1f, -3.52f - k * 0.02f); q[2] = P(s * 0.78f, -0.1f, -3.52f - l); r3.Poly(q, 3, fc, 0, false, true);
            q[0] = P(s * 0.78f, -0.1f - w, -3.52f - k * 0.02f); q[1] = P(s * 0.78f, -0.1f + w, -3.52f - k * 0.02f); q[2] = P(s * 0.78f, -0.1f, -3.52f - l); r3.Poly(q, 3, fc, 0, false, true);
          }
        }
        if (p.Phase == 2 && p.PhaseT > 0.2f && p.PhaseT < 6f)
        {
          var tipAt = P(s * tx, 0.17f, tz - 0.4f);
          (s < 0 ? p.TipL : p.TipR).Add(new TrailPt { X = tipAt.X + originX, Z = tipAt.Z + originZ, Y = tipAt.Y });
        }
        // blinking navigation light on the wingtip
        if ((p.Blink % 1.0f) < 0.5f && r3.ProjectVisible(P(s * tx, 0.17f, tz - 0.3f), out float nx, out float ny))
          r3Surface.Glow(nx, ny, Dot * 1.6f, Surface.Scale(s < 0 ? Surface.Rgb(255, 40, 40) : Surface.Rgb(40, 255, 80), (int)(vis * 256)));
      }
      // canopy
      V3 k0 = P(0, 0.38f, 3.1f), k1 = P(0, 0.8f, 2.3f), k2 = P(0, 0.72f, 1.3f), k3 = P(0, 0.42f, 0.5f);
      foreach (int s in new[] { -1, 1 })
      {
        Quad(k0, k1, P(s * 0.3f, 0.38f, 2.2f), P(s * 0.3f, 0.38f, 2.2f), glass, o, false, true);
        Quad(k1, k2, P(s * 0.34f, 0.4f, 1.3f), P(s * 0.3f, 0.38f, 2.2f), glass, o, false, true);
        Quad(k2, k3, P(s * 0.34f, 0.4f, 1.3f), P(s * 0.34f, 0.4f, 1.3f), glass, o, false, true);
      }
    }
  }
}
