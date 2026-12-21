using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The open water between the tunnel and the next canyon: warships firing to the beat, spray, low clouds overhead.
  public sealed partial class CanyonRun
  {
    sealed class Ship { public double S; public float X, Turn, Size, Knots, Roll; public bool Big; public float Wait; }
    sealed class Puff { public double S; public float X, Y, Size; public int Look; }
    sealed class Smoke { public double X, Z; public float Y, VX, VY, VZ, Age, Life, Size, Grow, Alpha; public V3 Color; public bool Add; }
    sealed class Shell { public double X, Z; public float Y, VX, VY, VZ, Age; }
    readonly List<Smoke> smoke = new List<Smoke>(); readonly List<Shell> shells = new List<Shell>();

    void MakeSea(Zone z)
    {
      z.S1 = z.S0 + Math.Round(3000 / Step) * Step; z.Height.Add((z.S0, 36)); z.Height.Add((z.S0 + 420, 13)); z.Height.Add((z.S1 - 700, 12)); z.Height.Add((z.S1, 17));
      double e = AddTurn(z, z.S0 + 500, Rnd(0.35f, 0.5f), 1000); AddTurn(z, Math.Min(e + 80, z.S1 - 1300), Rnd(0.2f, 0.35f), 1000);
      z.Turns.RemoveAll(t => t.S + t.Len > z.S1 - 500);
      int sd = rnd.Next(2) * 2 - 1; float[] at = { 330, 520, 700, 930, 1130, 1340, 1560, 1800, 2030, 2240 }, x = { 105, 72, 190, 66, 240, 84, 70, 170, 78, 260 };
      for (int i = 0; i < at.Length; i++) { z.Ships.Add(new Ship { S = z.S0 + at[i] + Rnd(-40, 40), X = sd * x[i], Turn = Rnd(-0.35f, 0.35f) + (rnd.Next(3) == 0 ? (float)Math.PI : 0), Big = i % 2 == 1, Size = i % 2 == 1 ? 175 : 140, Knots = Rnd(6, 12), Roll = Rnd(0, 6), Wait = Rnd(0, 1) }); sd = -sd; }
      for (int i = 0; i < 34; i++) z.Puffs.Add(new Puff { S = z.S0 + 150 + i * 88 + Rnd(-40, 40), X = Rnd(-260, 260), Y = Rnd(88, 190), Size = Rnd(34, 78), Look = rnd.Next(1000) });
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
        foreach (var p in z.Ships)
        {
          if (p.S < camS - 220 || p.S > camS + OutView) continue; var o = ShipAt(p, out var f, out var r, out var u); if (!ras.Sees(o, p.Size * 0.7f)) continue;
          var m = p.Big ? battleship : destroyer; DrawMesh(m, o - u * (m.Draft * p.Size), r, u, f, p.Size, n => Light(n) * 1.05f, 0);
          // deck lights
          for (int i = 0; i < 5; i++) { var q = o + f * ((i - 2) * p.Size * 0.17f) + u * (p.Size * (p.Big ? 0.045f : 0.05f)); Beam(q - r * 0.5f, q + r * 0.5f, 0.7f, 0.7f, null, (i % 2 == 0 ? look.Lamp2 : look.Lamp) * (0.4f + 1.2f * Band(i * 4)), 12, SkyRaster.Glowing, 1, false); }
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
            double d = p.S - flown; p.Wait += dt; if (d < 60 || d > 950 || !ears.NewBeat || p.Wait < 0.7f || playing < 0.5f || rnd.NextDouble() > 0.25f + 0.55f * energy) continue;
            p.Wait = 0; var o = ShipAt(p, out var f, out var r, out var u); float sd = p.X > 0 ? -1 : 1; bool fore = rnd.Next(2) == 0;      // broadside over our heads
            for (int b = 0; b < (p.Big ? 3 : 1); b++)
            {
              var g = o + f * (p.Size * (fore ? 0.24f : -0.27f) + b * 1.6f) + u * (p.Size * 0.065f) + r * (sd * p.Size * 0.07f * Math.Sign(V3.Dot(r, Side(heading)) + 1e-6f)); var dir = (r * (sd * Math.Sign(V3.Dot(r, Side(heading)) + 1e-6f)) + Up * Rnd(0.55f, 0.75f) + f * Rnd(-0.25f, 0.25f)).Norm();
              Emit(g + dir * 4, dir * 12, 0.16f, 13, 60, 1.6f, new V3(1, 0.75f, 0.4f), true); Emit(g + dir * 3, dir * 5, 0.10f, 26, 80, 0.8f, new V3(1, 0.5f, 0.2f), true); for (int i = 0; i < 4; i++) Emit(g + dir * (3 + i * 3), dir * Rnd(8, 24) + new V3(3, 2, 0), Rnd(1.6f, 2.8f), 3 + i, 7, 0.55f, (look.Sky + look.Sun * 0.5f) * 0.62f);
              if (shells.Count < 40) shells.Add(new Shell { X = g.X + originX, Y = g.Y, Z = g.Z + originZ, VX = dir.X * 190, VY = dir.Y * 190, VZ = dir.Z * 190 });
            }
          }
      for (int i = shells.Count - 1; i >= 0; i--)
      {
        var s = shells[i]; s.Age += dt; s.VY -= 62 * dt; s.X += s.VX * dt; s.Y += s.VY * dt; s.Z += s.VZ * dt; if (s.Y > 0 && s.Age < 8) continue;
        shells.RemoveAt(i); if (ZoneAt(flown).Kind != Kind.Sea) continue; var at = new V3((float)(s.X - originX), 0, (float)(s.Z - originZ)); var white = look.Sky * 1.1f + look.Sun * 0.55f;
        for (int k = 0; k < 7; k++) Emit(at + Up * (k * 1.5f), new V3(Rnd(-3, 3), 14 + k * 5.5f, Rnd(-3, 3)), Rnd(1.2f, 1.9f), 3, 5, 0.75f, white);
      }
      // spray thrown up when the plane is low over water
      var zone = ZoneAt(flown); if (zone.Kind == Kind.Sea && pos.Y < 24 && flown > zone.S0 + 250) { var white = look.Sky * 1.1f + look.Sun * 0.5f; float k = Clamp((26 - pos.Y) / 14, 0, 1); sprayT += dt * 150; while (sprayT > 1) { sprayT -= 1; float sd = rnd.Next(2) * 2 - 1; Emit(new V3(pos.X, 0.6f, pos.Z) - Fwd(heading) * Rnd(0, 9) + Side(heading) * (sd * Rnd(1.5f, 4)), Side(heading) * (sd * Rnd(5, 12)) + Up * (Rnd(5, 13) * k) + Fwd(heading) * (speed * 0.55f), Rnd(0.35f, 0.75f), 0.7f, 6.5f, 0.17f * k, white); } }
      for (int i = smoke.Count - 1; i >= 0; i--)
      {
        var p = smoke[i]; p.Age += dt; if (p.Age >= p.Life) { smoke.RemoveAt(i); continue; }
        if (!p.Add) { p.VX *= 1 - 0.9f * dt; p.VZ *= 1 - 0.9f * dt; p.VY -= (p.Life < 2 ? 22 : -1) * dt; } p.X += p.VX * dt; p.Y += p.VY * dt; p.Z += p.VZ * dt; p.Size += p.Grow * dt;
      }
    }
    float sprayT;

    void DrawSeeThrough(Zone here, float dt)
    {
      RunSea(dt); RunTrains(dt);
      DrawGlass(here); if (deep) return;
      foreach (var z in zones)
      {
        if (z.S0 > camS + OutView || z.S1 < camS) continue;
        if (z.Kind == Kind.Canyon) DrawFalls(z);
        if (z.Kind == Kind.Sea)
          for (int i = z.Puffs.Count - 1; i >= 0; i--)
          {
            var p = z.Puffs[i]; float d = (float)(p.S - camS); if (d < 10 || d > OutView) continue; Pose(p.S, out var o, out float h); o += Side(h) * p.X; o.Y = p.Y + 26; if (!ras.Sees(o, p.Size * 2)) continue; float a = 0.42f * Clamp(d / 160, 0, 1);
            for (int k = 0; k < 5; k++) { float q = Hash(p.Look, k) - 0.5f, w = Hash(p.Look, k + 9) - 0.5f; var lit = Mix(look.CloudDark, look.CloudLit, 0.45f + 0.5f * k / 5f); Bill(o + new V3(q * p.Size * 2.1f, w * p.Size * 0.35f + k * 2.5f, (Hash(p.Look, k + 20) - 0.5f) * p.Size), p.Size * (0.75f + 0.4f * w), p.Size * (0.38f + 0.12f * q), puff, lit, a, false, q * 0.5f); }
          }
        // wash along the ships' sides
        foreach (var p in z.Ships) if (p.S > camS && p.S < camS + 900) { var o = ShipAt(p, out var f, out var r, out _); var c = look.Sky * 1.1f + look.Sun * 0.5f; float hz = 0.7f * (1 - ras.Haze((float)(p.S - camS), false)), L = p.Size, w = L * 0.075f; f.Y = 0; r.Y = 0; foreach (int k in new[] { -1, 1 }) Flat(o + f * (L * 0.49f) + Up * 0.4f, o + f * (L * 0.40f) + r * (k * w * 1.6f) + Up * 0.4f, o - f * (L * 0.8f) + r * (k * w * 2.6f) + Up * 0.4f, o - f * (L * 0.5f) + r * (k * w * 0.7f) + Up * 0.4f, foam, c, SkyRaster.Blend, 0, time * 0.4f % 1, 1, 3 + time * 0.4f % 1, hz); }
      }
      // the wake: the jet blast ploughs two white furrows into the water
      if (here.Kind == Kind.Sea && flown > here.S0 + 300)
      {
        var wc = look.Sky * 1.1f + look.Sun * 0.5f; float k = Clamp((27 - pos.Y) / 13, 0, 1); double top = flown + 4;
        for (int sd = -1; sd <= 1; sd += 2) for (int i = 0; i < 9; i++)
          {
            float d0 = i * 5.5f, d1 = d0 + 5.5f; V3 W(float d, float x) { double ws = top - d; Passed(ws, out float px, out _); var q = On(ws, px + sd * x, 0); q.Y = 0.35f; return q; }
            float al = 0.55f * k * Math.Min(1, i * 0.4f + 0.2f); Flat(W(d0, 1 + d0 * 0.10f), W(d0, 2.2f + d0 * 0.26f), W(d1, 2.2f + d1 * 0.26f), W(d1, 1 + d1 * 0.10f), foam, wc, SkyRaster.Blend, 0, (float)((top - d0) / 26 % 1), 1, (float)((top - d0) / 26 % 1) - 5.5f / 26, al);
          }
      }
      foreach (var s in smoke) Bill(new V3((float)(s.X - originX), s.Y, (float)(s.Z - originZ)), s.Size, s.Size, s.Add ? glow : puff, s.Color, s.Alpha * (1 - s.Age / s.Life) * Math.Min(1, s.Age * 14 + (s.Add ? 1 : 0.15f)), s.Add, s.Life * 7);
      foreach (var s in shells) { var p = new V3((float)(s.X - originX), s.Y, (float)(s.Z - originZ)); var b = p - new V3(s.VX, s.VY, s.VZ) * 0.06f; Streak(b, p, 0.35f, new V3(1, 0.75f, 0.35f), 0, 1); }
      // the sun flares when it is in view
      var sun = eye + sunDir * 4000; if (here.Kind != Kind.Tunnel && ras.Project(sun, out float sx, out float sy, out _)) { float size = look.Night ? 210 : 260; if (look.Night) Bill(sun, 90, 90, disc, new V3(0.92f, 0.94f, 1), 1, false, 0, false); Bill(sun, size * 3.2f, size * 3.2f, glow, look.Glow, (look.Night ? 0.5f : 0.85f) * (0.9f + 0.12f * kick), true, 0, false); }
    }

    // A thin glowing line that faces the camera.
    void Streak(V3 a, V3 b, float w, V3 c, float a0, float a1)
    {
      var d = b - a; var s = V3.Cross(d, a - eye).Norm() * w; var p = ras.At(a - s, 0, 1, c.X, c.Y, c.Z, a0); var q = ras.At(a + s, 1, 1, c.X, c.Y, c.Z, a0); var r = ras.At(b + s, 1, 0, c.X, c.Y, c.Z, a1); var t = ras.At(b - s, 0, 0, c.X, c.Y, c.Z, a1); ras.Quad(ref p, ref q, ref r, ref t, null, SkyRaster.Additive);
    }
  }
}
