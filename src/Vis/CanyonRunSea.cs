using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The open water between the tunnel and the next canyon: warships firing to the beat, spray, low clouds overhead.
  public sealed partial class CanyonRun
  {
    sealed class Ship { public double S; public float X, Turn, Size, Knots, Roll; public bool Big; public float Wait; public int Wreck; }
    sealed class Puff { public double S; public float X, Y, Size; public int Look; }
    sealed class Smoke { public double X, Z; public float Y, VX, VY, VZ, Age, Life, Size, Grow, Alpha; public V3 Color; public bool Add; }
    sealed class Shell { public double X, Z; public float Y, VX, VY, VZ, Age; }
    readonly List<Smoke> smoke = new List<Smoke>(); readonly List<Shell> shells = new List<Shell>();

    void MakeSea(Zone z)
    {
      z.S1 = z.S0 + Math.Round(2560 / Step) * Step; z.Height.Add((z.S0, 36)); z.Height.Add((z.S0 + 420, 5.6f)); foreach (var (d, y) in new[] { (1400, 5.6f), (1490, 8f), (1900, 8f), (2010, 5.6f) }) z.Height.Add((z.S0 + d, y)); MakeSeaHazards(z); z.Leap = z.S0 + 2300; z.Marks["leap"] = z.S0 + 1790; z.Height.Add((z.S1, 8));
      AddTurn(z, z.S0 + 420, Rnd(0.35f, 0.45f), 1000);
      z.Turns.RemoveAll(t => t.S + t.Len > z.S1 - 500);
      int sd = rnd.Next(2) * 2 - 1; MakeWrecks(z, sd); float[] at = { 300, 430, 570, 720, 860, 1010, 1160, 1310 }, x = { 105, 92, 190, 96, 270, 98, 100, 170 };
      for (int i = 0; i < at.Length; i++) { z.Ships.Add(new Ship { S = z.S0 + at[i] + Rnd(-15, 15), X = sd * x[i], Turn = Rnd(-0.35f, 0.35f) + (rnd.Next(3) == 0 ? (float)Math.PI : 0), Big = i % 2 == 1, Size = i % 2 == 1 ? 175 : 140, Knots = Rnd(6, 12), Roll = Rnd(0, 6), Wait = Rnd(0, 1) }); sd = -sd; }
      for (int i = 0; i < 28; i++) z.Puffs.Add(new Puff { S = z.S0 + 150 + i * 88 + Rnd(-40, 40), X = Rnd(-260, 260), Y = Rnd(88, 190), Size = Rnd(34, 78), Look = rnd.Next(1000) });
    }

    V3 ShipAt(Ship p, out V3 f, out V3 r, out V3 u)
    {
      Pose(p.S, out var o, out float h); o = o + Side(h) * p.X; float a = h + p.Turn, sway = 0.025f * Sin(time * 0.8f + p.Roll); o += Fwd(a) * (p.Knots * (float)(flown - p.S) / 120); f = (Fwd(a) + Up * (0.012f * Sin(time * 0.6f + p.Roll * 2))).Norm(); r = (Side(a) + Up * sway).Norm(); u = V3.Cross(f, r); o.Y = 0; return o;
    }

    void DrawShips()
    {
      foreach (var z in zones)
      {
        if (z.Kind != Kind.Sea || z.S0 > camS + OutView || z.S1 < camS) continue;
        DrawMines(z); DrawCarrier(z); DrawLeap(z);
        foreach (var p in z.Ships)
        {
          if (p.S < camS - 220 || p.S > camS + OutView) continue; var o = ShipAt(p, out var f, out var r, out var u); if (!ras.Sees(o, p.Size * 0.7f)) continue;
          if (p.Wreck > 0) DrawWreck(p, o, r, f); else DrawShip(p, o, r, u, f);
        }
      }
    }

    static Smoke Puffed(V3 p, double ox, double oz, V3 v, float life, float size, float grow, float alpha, V3 c, bool add = false) => new Smoke { X = p.X + ox, Y = p.Y, Z = p.Z + oz, VX = v.X, VY = v.Y, VZ = v.Z, Life = life, Size = size, Grow = grow, Alpha = alpha, Color = c, Add = add };
    void Emit(V3 p, V3 v, float life, float size, float grow, float alpha, V3 c, bool add = false) { if (smoke.Count < 420) smoke.Add(Puffed(p, originX, originZ, v, life, size, grow, alpha, c, add)); }

    void RunSea(float dt)
    {
      foreach (var z in zones) if (z.Kind == Kind.Sea && flown > z.S0 - 400 && flown < z.S1)
          foreach (var p in z.Ships)
          {
            double d = p.S - flown; if (p.Wreck > 0) { if (d > 120 && d < 800 && ears.NewBeat && playing > 0.5f && rnd.Next(5) == 0) Blast(ShipAt(p, out var wf, out _, out _) + wf * (p.Size * Rnd(-0.2f, 0.25f)) + Up * Rnd(8, 24), Rnd(9, 17), 1); continue; } p.Wait += dt; if (d < 60 || d > 950 || !ears.NewBeat || p.Wait < 0.7f || playing < 0.5f || rnd.NextDouble() > 0.25f + 0.55f * energy) continue;
            p.Wait = 0; var o = ShipAt(p, out var f, out var r, out var u); float sd = p.X > 0 ? -1 : 1; bool fore = rnd.Next(2) == 0;      // broadside over our heads
            for (int b = 0; b < (p.Big ? 3 : 1); b++)
            {
              var g = o + f * (p.Size * (fore ? 0.24f : -0.27f) + b * 1.6f) + u * (p.Size * 0.065f) + r * (sd * p.Size * 0.07f * Math.Sign(V3.Dot(r, Side(heading)) + 1e-6f)); var dir = (r * (sd * Math.Sign(V3.Dot(r, Side(heading)) + 1e-6f)) + Up * Rnd(0.55f, 0.75f) + f * Rnd(-0.25f, 0.25f)).Norm();
              Emit(g + dir * 4, dir * 12, 0.16f, 13, 60, 1.6f, new V3(0.7f, 0.95f, 1.3f), true); Emit(g + dir * 3, dir * 5, 0.10f, 26, 80, 0.8f, new V3(0.2f, 0.7f, 1.3f), true); for (int i = 0; i < 2; i++) Emit(g + dir * (3 + i * 3), dir * Rnd(8, 24) + new V3(3, 2, 0), Rnd(1.6f, 2.8f), 3 + i, 7, 0.55f, (look.Sky + look.Sun * 0.5f) * 0.62f);
              if (shells.Count < 40) shells.Add(new Shell { X = g.X + originX, Y = g.Y, Z = g.Z + originZ, VX = dir.X * 260, VY = dir.Y * 200, VZ = dir.Z * 260 });
            }
          }
      for (int i = shells.Count - 1; i >= 0; i--)
      {
        var s = shells[i]; s.Age += dt; s.VY -= 62 * dt; s.X += s.VX * dt; s.Y += s.VY * dt; s.Z += s.VZ * dt; if (s.Y > 0 && s.Age < 8) continue;
        shells.RemoveAt(i); if (ZoneAt(flown).Kind != Kind.Sea) continue; var at = new V3((float)(s.X - originX), 0, (float)(s.Z - originZ)); var white = look.Sky * 1.1f + look.Sun * 0.55f;
        for (int k = 0; k < 7; k++) Emit(at + Up * (k * 1.5f), new V3(Rnd(-3, 3), 14 + k * 5.5f, Rnd(-3, 3)), Rnd(1.2f, 1.9f), 3, 5, 0.75f, white);
      }
      // spray thrown up when the plane is low over water
      float low = OverWater(ZoneAt(flown)); if (low > 0.02f)
      {
        var white = look.Sky * 1.1f + look.Sun * 0.5f; if (!OverRails(flown)) sprayT += dt * (70 + 110 * low); var side = Side(heading); var on = Fwd(heading);
        while (sprayT > 1) { sprayT -= 1; float sd = rnd.Next(2) * 2 - 1, back = Rnd(2, 16); Emit(new V3(pos.X, 0.6f, pos.Z) - on * back + side * (sd * (1.5f + 0.2f * back)), side * (sd * Rnd(4, 11)) + Up * (Rnd(6, 13) * low * (0.7f + 0.6f * kick)) + on * (speed * 0.5f), Rnd(0.35f, 0.8f), 0.7f, 7.5f, 0.42f * low, white); }
      }
      for (int i = smoke.Count - 1; i >= 0; i--)
      {
        var p = smoke[i]; p.Age += dt; if (p.Age >= p.Life) { smoke.RemoveAt(i); continue; }
        if (!p.Add) { p.VX *= 1 - 0.9f * dt; p.VZ *= 1 - 0.9f * dt; p.VY -= (p.Life < 2 ? 22 : -1) * dt; } p.X += p.VX * dt; p.Y += p.VY * dt; p.Z += p.VZ * dt; p.Size += p.Grow * dt;
      }
    }
    float sprayT;

    void DrawSeeThrough(Zone here, float dt)
    {
      RunSea(dt); RunFlak(dt); RunTrains(dt);
      DrawDeepLight(here); DrawLeakWater(here); DrawGlass(here); if (deep) return;
      foreach (var z in zones)
      {
        if (z.S0 > camS + OutView || z.S1 < camS) continue;
        if (z.TrainFall != null && z.TrainFall.S > camS + 6 && z.TrainFall.S < camS + 900) TrainFallSpray(z.TrainFall); if (z.Dam != null && z.Dam.S > camS - 130 && z.Dam.S < camS + 900) DamSpray(z.Dam); if (z.Mines.Count > 0) DrawMineSpray(z); if (z.Kind == Kind.Sea) { CarrierSmoke(z); LeapSpray(z); } HeadGlow(z);
        if (z.Kind == Kind.Canyon) { DrawCrossings(z); if (z == ZoneAt(flown)) DrawWarfire(z); }
        if (z.Kind == Kind.Sea)
          for (int i = z.Puffs.Count - 1; i >= 0; i--)
          {
            var p = z.Puffs[i]; float d = (float)(p.S - camS); if (d < 10 || d > OutView) continue; Pose(p.S, out var o, out float h); o += Side(h) * p.X; o.Y = p.Y + 26; if (!ras.Sees(o, p.Size * 2)) continue; float a = 0.42f * Clamp(d / 160, 0, 1);
            for (int k = 0; k < 5; k++) { float q = Hash(p.Look, k) - 0.5f, w = Hash(p.Look, k + 9) - 0.5f; var lit = Mix(look.CloudDark, look.CloudLit, 0.45f + 0.5f * k / 5f); Bill(o + new V3(q * p.Size * 2.1f, w * p.Size * 0.35f + k * 2.5f, (Hash(p.Look, k + 20) - 0.5f) * p.Size), p.Size * (0.75f + 0.4f * w), p.Size * (0.38f + 0.12f * q), puff, lit, a, false, q * 0.5f); }
          }
        // wash along the ships' sides
        foreach (var p in z.Ships) if (p.Wreck > 0) { if (p.S > camS - 60) DrawWreckFire(p); } else if (p.S > camS && p.S < camS + 900) { var o = ShipAt(p, out var f, out var r, out _); var c = look.Sky * 1.1f + look.Sun * 0.5f; float hz = 0.7f * (1 - ras.Haze((float)(p.S - camS), false)), L = p.Size, w = L * 0.075f; f.Y = 0; r.Y = 0; foreach (int k in new[] { -1, 1 }) Flat(o + f * (L * 0.49f) + Up * 0.4f, o + f * (L * 0.40f) + r * (k * w * 1.6f) + Up * 0.4f, o - f * (L * 0.8f) + r * (k * w * 2.6f) + Up * 0.4f, o - f * (L * 0.5f) + r * (k * w * 0.7f) + Up * 0.4f, foam, c, SkyRaster.Blend, 0, time * 0.4f % 1, 1, 3 + time * 0.4f % 1, hz); }
      }
      DrawWake();
      foreach (var s in smoke) Bill(new V3((float)(s.X - originX), s.Y, (float)(s.Z - originZ)), s.Size, s.Size, s.Add ? glow : puff, s.Color, s.Alpha * (1 - s.Age / s.Life) * Math.Min(1, s.Age * 14 + (s.Add ? 1 : 0.15f)), s.Add, s.Life * 7);
      foreach (var s in shells) { var p = new V3((float)(s.X - originX), s.Y, (float)(s.Z - originZ)); var b = p - new V3(s.VX, s.VY, s.VZ) * 0.11f; Streak(b, p, 1.3f, new V3(0.25f, 0.75f, 1.4f), 0, 0.5f); Streak(b, p, 0.4f, new V3(0.9f, 1.1f, 1.4f), 0, 1); }
      foreach (var t in tracers) { var p = new V3((float)(t.X - originX), t.Y, (float)(t.Z - originZ)); float w = Math.Max(0.09f, 0.0011f * (p - eye).Length()); Streak(p - new V3(t.VX, t.VY, t.VZ) * 0.03f, p, w, new V3(1.5f, 0.30f, 0.35f), 0, 1); Streak(p - new V3(t.VX, t.VY, t.VZ) * 0.012f, p, w * 0.5f, new V3(1, 1, 0.85f), 0.2f, 1); }
      // the sun flares when it is in view
      var sun = eye + sunDir * 4000; if (here.Kind != Kind.Tunnel && ras.Project(sun, out float sx, out float sy, out _)) { float size = look.Night ? 210 : 260; if (look.Night) Bill(sun, 90, 90, disc, new V3(0.92f, 0.94f, 1), 1, false, 0, false); Bill(sun, size * 3.2f, size * 3.2f, glow, look.Glow, (look.Night ? 0.5f : 0.85f) * (0.9f + 0.12f * kick), true, 0, false); }
    }

    // The destroyers' small guns: streams of tracer that chase the jet and always pass it by, with flak bursting around it.
    readonly List<Shell> tracers = new List<Shell>(); float flakT; double wasX, wasY, wasZ; static float nearest = 99; static int shots;
    void RunFlak(float dt)
    {
      for (int i = tracers.Count - 1; i >= 0; i--)
      {
        var t = tracers[i];
        { // the jet doesn't always do what the gunner expected: a round that would come too close is eased aside
          var at = new V3((float)(t.X - originX), t.Y, (float)(t.Z - originZ)) - pos; var rv = new V3(t.VX, t.VY, t.VZ) - Fwd(heading) * speed - Side(heading) * vx - Up * vy; float when = -V3.Dot(at, rv) / V3.Dot(rv, rv); if (when > 0.01f && when < 0.8f) { var c = at + rv * when; float miss = c.Length(); if (miss < 30 && when > 0.12f && when < 0.6f && dodgeWait <= 0) Dodge(V3.Dot(c, Side(heading)), c.Y); if (miss < 13) { var push = (miss > 0.1f ? c * (1 / miss) : Up) * ((13 - miss) / when); t.VX += push.X; t.VY += push.Y; t.VZ += push.Z; } } }
        t.Age += dt; t.X += t.VX * dt; t.Y += t.VY * dt; t.Z += t.VZ * dt; var p = new V3((float)(t.X - originX), t.Y, (float)(t.Z - originZ)); { var r1 = p - pos; var r0 = r1 - new V3(t.VX, t.VY, t.VZ) * dt + new V3((float)(pos.X + originX - wasX), (float)(pos.Y - wasY), (float)(pos.Z + originZ - wasZ)); var d = r1 - r0; float q = Clamp(-V3.Dot(r0, d) / Math.Max(1e-6f, V3.Dot(d, d)), 0, 1); nearest = Math.Min(nearest, (r0 + d * q).Length()); } if (t.Y > 0 && t.Age < 2.4f) continue;
        tracers.RemoveAt(i); if (t.Y <= 0 && (p - pos).Length() < 260) { p.Y = 0.3f; var white = look.Sky * 1.1f + look.Sun * 0.5f; Emit(p, new V3(0, 9, 0), 0.5f, 0.6f, 3, 0.8f, white); Emit(p, new V3(0, 16, 0), 0.6f, 0.4f, 2.4f, 0.7f, white); }
      }
      wasX = pos.X + originX; wasY = pos.Y; wasZ = pos.Z + originZ;
      var z = ZoneAt(flown); if (z.Kind != Kind.Sea || flown < z.S0 + 60) { if (z.Kind == Kind.Tunnel) tracers.Clear(); return; }
      var ahead = On(flown + 5, ox, oy) - On(flown, ox, oy); var going = ahead.Norm() * speed; bool any = false;
      foreach (var s in z.Ships)
      {
        double d = s.S - flown; if (s.Big || s.Wreck > 0 || d < -90 || d > 650) continue; any = true; var o = ShipAt(s, out var f, out var r, out var u);
        for (int g = 0; g < 2; g++)
        {
          float id = s.Roll * 3 + g * 1.7f, cycle = (time * 0.62f + id) % 1; if (cycle > 0.62f) continue;                       // bursts, with a pause to swing round
          float rate = 9 + 7 * playing; int n = (int)Math.Floor((time + id) * rate) - (int)Math.Floor((time - dt + id) * rate); if (n <= 0 || tracers.Count > 220) continue;
          var gun = o + f * (s.Size * (g == 0 ? 0.2f : -0.24f)) + u * (s.Size * 0.075f); const float V = 400; float t = (pos - gun).Length() / V; for (int k = 0; k < 3; k++) t = (On(flown + speed * t, ox, oy) - gun).Length() / V; var at = On(flown + speed * t, ox, oy);
          // aim beside it: square to the way the round comes at the jet, so it can't get any closer than that
          var v = (at - gun).Norm() * V; var rel = (v - going).Norm(); float a = time * 1.9f + id * 5, wide = 17 + 11 * Noise(time * 0.8f, id); var off = Side(heading) * Cos(a) + Up * (0.25f + 0.75f * Sin(a)); off = off - rel * V3.Dot(off, rel); if (off.Length() < 0.05f) continue; v = (at + off.Norm() * wide - gun).Norm() * V;
          tracers.Add(new Shell { X = gun.X + originX, Y = gun.Y, Z = gun.Z + originZ, VX = v.X, VY = v.Y, VZ = v.Z }); shots++; if (shots % 2 == 0) Emit(gun + v * 0.006f, new V3(), 0.07f, 2.6f, 14, 0.9f, new V3(1.3f, 0.35f, 0.35f), true);
        }
      }
      flakT -= dt; if (!any || flakT > 0) return; flakT = Rnd(0.16f, 0.42f);
      { float side = rnd.Next(2) * 2 - 1; var b = On(flown + speed * Rnd(0.35f, 1.1f), ox + side * Rnd(15, 42), oy + Rnd(5, 30)); Emit(b, new V3(), 0.10f, 4, 40, 1.3f, new V3(1, 0.7f, 0.35f), true); for (int i = 0; i < 3; i++) Emit(b + new V3(Rnd(-1.5f, 1.5f), Rnd(-1, 1), Rnd(-1.5f, 1.5f)), new V3(Rnd(-2, 2), 0.5f, Rnd(-2, 2)), Rnd(2.1f, 2.9f), 1.8f, 2.2f, 0.75f, look.Sky * 0.28f); }
    }

    // Breaks away from the round that is about to pass closest: to the other side, and over it or down under it.
    float dodgeX, dodgeY, dodging, dodgeWait; static int dodges;
    void Dodge(float side, float above)
    {
      float way = Math.Abs(side) < 1 ? rnd.Next(2) * 2 - 1 : -Math.Sign(side); if (Math.Abs(ox + way * 16) > 27) way = -way; dodgeX = Clamp(ox + way * Rnd(18, 34), -25, 25); dodgeY = above > 0 ? Rnd(-1, 1.5f) : Rnd(7, 19); dodging = Rnd(0.75f, 1.15f); dodgeWait = dodging + Rnd(0.05f, 0.5f); dodges++;
      if (rollT < 0 && sinceRoll > 4 && rnd.Next(4) == 0) { rollT = 0; rolls = 1; rollDir = way; sinceRoll = 0; }
    }

    // How hard the jet ploughs the water: 0 when it is high or not over water at all.
    float OverWater(Zone z)
    {
      if (z.Kind == Kind.Tunnel || z.Kind == Kind.Sea && flown < z.S0 + 120) return 0;
      return Clamp((19 - pos.Y) / 10, 0, 1) * Clamp((speed - 25) / 95, 0.2f, 1);
    }

    // The trail on the water: a churned white lane, a furrow spreading on each side, and two walls of spray that leap with the beat.
    void DrawWake()
    {
      float k = OverWater(ZoneAt(flown)); if (k <= 0.02f) return; var wc = look.Sky * 1.1f + look.Sun * 0.5f; double top = flown + 2; const float L = 2; const int N = 27;
      double tile = Math.Floor(top / 1408) * 1408; var last = ringA; var next = ringB; int M = wakeX.Length;
      for (int i = N; i >= 0; i--)
      {
        double at = i == 0 ? top : Math.Floor((top - i * L) / L) * L; float d = (float)(top - at), wide = 1.4f + d * 0.36f, high = 5.5f * k * Step01(0, 14, d) * (1 - 0.4f * Step01(22, 52, d)) * (0.5f + 0.8f * Kick(d / Math.Max(40, speed))), old = Math.Min(1, d / 5) * (OverRails(at) ? 0 : 1 - 0.35f * d / (N * L));
        Passed(at, out float px, out _); Pose(at, out var o, out float h); var r = Side(h);
        for (int j = 0; j < M; j++)
        {
          float x = wakeX[j] * wide; var q = o + r * (px + x); q.Y = 0.35f + wakeY[j] * high * (0.35f + 1.1f * Noise((float)(at - tile) / 3.5f, j < M / 2 ? 3 : 8)); var v = ras.At(q, (px + x) / 13, (float)((at - tile) / 22), wc.X, wc.Y, wc.Z, 0); v.A = wakeA[j] * k * old * Clamp((v.Z - 3) / 9, 0, 1); next[j] = v;
        }
        if (i < N) for (int j = 0; j + 1 < M; j++) ras.Quad(ref next[j], ref next[j + 1], ref last[j + 1], ref last[j], spume, SkyRaster.Blend);
        var sw = last; last = next; next = sw;
      }
    }
    // Across the wake: where, how high the water is thrown, how white.
    static readonly float[] wakeX = { -1, -0.84f, -0.70f, -0.52f, -0.32f, -0.14f, 0.14f, 0.32f, 0.52f, 0.70f, 0.84f, 1 }, wakeY = { 0.25f, 1, 0.75f, 0.12f, 0, 0, 0, 0, 0.12f, 0.75f, 1, 0.25f }, wakeA = { 0, 0.42f, 0.95f, 0.8f, 0.45f, 1.15f, 1.15f, 0.45f, 0.8f, 0.95f, 0.42f, 0 };

    // A thin glowing line that faces the camera.
    void Streak(V3 a, V3 b, float w, V3 c, float a0, float a1)
    {
      var d = b - a; var s = V3.Cross(d, a - eye).Norm() * w; var p = ras.At(a - s, 0, 1, c.X, c.Y, c.Z, a0); var q = ras.At(a + s, 1, 1, c.X, c.Y, c.Z, a0); var r = ras.At(b + s, 1, 0, c.X, c.Y, c.Z, a1); var t = ras.At(b - s, 0, 0, c.X, c.Y, c.Z, a1); ras.Quad(ref p, ref q, ref r, ref t, null, SkyRaster.Additive);
    }
  }
}
