using System;
using System.Collections.Generic;

namespace RetroVis
{
  // More trouble on the way. In the canyon: a train pouring off a broken bridge, a walker wading up the river, a dam that bursts.
  // At sea: a minefield, and a carrier with its hangar open at both ends. All of it runs by how far off the plane still is.
  public sealed partial class CanyonRun
  {
    // ---------------- the train that comes down ----------------
    sealed class Wreckage { public double S; public int Way; public bool Shot; }
    const float SpanY = 46, SpanA = -20, SpanB = 27, CarEvery = 1.32f; const int FallCars = 8;
    void MakeTrainFall(Zone z, double s, int railSide)
    {
      z.TrainFall = new Wreckage { S = s, Way = -railSide }; z.Tracks.Add(new Track { S = new[] { s - 60, s + 45 }, X = new float[2], Y = new float[2] }); foreach (int e in new[] { -70, 60 }) z.Height.Add((s + e, 19)); z.Marks["trainfall"] = s - 640;
    }
    // Car k as a rod: its middle (across, up), how steeply it points down, and how long it has been off the edge.
    void CarAt(Wreckage q, int k, out float x, out float y, out float tip, out float t)
    {
      t = 1.88f + (float)(flown - q.S) / 130 - (k - 1) * CarEvery; x = SpanA - 10 + 22 * t; y = SpanY + 3; tip = 0; if (t > 0) { y -= 16 * t * t; tip = Math.Min(1.3f, 1.1f * t); } x *= q.Way;
    }
    void DrawTrainFall(Zone z, Wreckage q)
    {
      Pose(q.S, out var o, out float h); o.Y = 0; var r = Side(h) * q.Way; var f = Fwd(h); var n = At((long)Math.Round(q.S / Step)); if (n.P == null || !ras.Sees(o + Up * 35, 140)) return; int left = q.Way > 0 ? 0 : 1; float a = -(WallAt(n, left, SpanY) + 9), b = WallAt(n, 1 - left, SpanY) + 9, down = (float)(flown - q.S + 470) / 130; var steel = new V3(0.50f, 0.36f, 0.28f);
      V3 P(float x, float y, float d = 0) => o + r * x + Up * y + f * d;
      void Span(float x0, float x1, float y0, float y1)
      {
        Beam(P(x0, y0), P(x1, y1), 11, 2.2f, panel, new V3(0.5f, 0.48f, 0.46f), 14); var c = Mul(steel, Light(f * -1)) * 1.25f; int m = Math.Max(1, (int)Math.Round((x1 - x0) / 13)); for (int i = 0; i < m; i++) { float u = i / (float)m, v = (i + 1) / (float)m, xa = Lerp(x0, x1, u), xb = Lerp(x0, x1, v), ya = Lerp(y0, y1, u), yb = Lerp(y0, y1, v); foreach (int s in new[] { -1, 1 }) Flat(P(xa, ya + 11, s * 5.5f), P(xb, yb + 11, s * 5.5f), P(xb, yb + 1, s * 5.5f), P(xa, ya + 1, s * 5.5f), lattice, c, SkyRaster.TwoSided | SkyRaster.Cut); }
        foreach (int s in new[] { -1, 1 }) Beam(P(x0, y0 + 11, s * 5.5f), P(x1, y1 + 11, s * 5.5f), 1, 1, plate, steel);
      }
      float sag = down > 0 ? 2.5f * Math.Min(1, down) : 0; Span(a, SpanA, SpanY, SpanY - sag * 0.4f); Span(SpanB, b, SpanY - sag, SpanY); if (down <= 0) Span(SpanA, SpanB, SpanY, SpanY); else { float y = SpanY - 16 * down * down, tilt = 9 * down; if (y > -14) Span(SpanA, SpanB, y + tilt, y - tilt); foreach (int s in new[] { -1, 1 }) { Beam(P(SpanA, SpanY - 1, s * 4), P(SpanA + 5, SpanY - 11, s * 5), 0.9f, 0.9f, plate, steel); Beam(P(SpanB, SpanY - 3, s * 5), P(SpanB - 6, SpanY - 10, s * 3), 0.9f, 0.9f, plate, steel); } }
      foreach (float x in new[] { SpanA - 8, SpanB + 8 }) foreach (int s in new[] { -1, 1 }) Beam(P(x * 1.1f, -6, s * 6.5f), P(x, SpanY - 2, s * 4.5f), 2.6f, 2.6f, plate, steel); Mouth(P(a + 6, SpanY), r * -1, 15, 11, Kick(0.1f)); Mouth(P(b - 6, SpanY), r, 15, 11, Kick(0.1f));
      for (int k = 0; k < FallCars; k++) { CarAt(q, k, out float x, out float y, out float tip, out _); x *= q.Way; if (y < -11 || x < a - 12) continue; var d = r * (Cos(tip) * 10) - Up * (Sin(tip) * 10); var c = P(x, y - 1.6f); Car(c - d, c + d, k == FallCars - 1, k == 0, k, 1); }
    }
    void TrainFallSpray(Wreckage q)
    {
      Pose(q.S, out var o, out float h); o.Y = 0; var r = Side(h); var white = look.Sky * 1.05f + look.Sun * 0.45f; for (int k = 0; k < FallCars; k++)
      {
        CarAt(q, k, out float x, out _, out _, out float t); float hit = t - 1.6f; if (hit <= 0 || hit > 1.7f) continue; float al = 0.8f * (1 - hit / 1.7f); for (int i = 0; i < 7; i++) { float up = (15 + 9 * (i % 4)) * hit * (1.7f - 1.05f * hit); Bill(o + r * (x + (i - 3) * (2 + 2 * hit)) + Up * Math.Max(0, up), 3.5f + 6 * hit, 5 + 8 * hit, puff, white, al, false, i); }
      }
    }

    // ---------------- the dam ----------------
    sealed class Dam { public double S; public bool Shot, Gone; public int Look; }
    const float DamTop = 88, HoleY = 27, HoleR = 18.5f;
    void MakeDam(Zone z, double s)
    {
      z.Dam = new Dam { S = s, Look = rnd.Next(900) }; z.Tracks.Add(new Track { S = new[] { s - 90, s + 60 }, X = new float[2], Y = new float[2] }); foreach (var (e, y) in new[] { (-190, 11f), (-40, 28f), (30, 28f), (210, 11f) }) z.Height.Add((s + e, y)); z.Marks["dam"] = s - 720;
    }
    float Broken(Dam q) => Clamp((float)(flown - q.S + 350) / 55, 0, 1);
    float SinceBurst(Dam q) => (float)(flown - q.S + 350) / 130;
    float HoleAt(Dam q, float a, float open) { float i = (a / 6.2832f + 1) % 1 * 14, u = i - (float)Math.Floor(i); int i0 = (int)i % 14; return open * (HoleR + 7 * Lerp(Hash(i0, q.Look), Hash((i0 + 1) % 14, q.Look), u)); }
    void DrawDam(Zone z, Dam q)
    {
      Pose(q.S, out var o, out float h); o.Y = 0; var r = Side(h); var f = Fwd(h); if (!ras.Sees(o + Up * 40, 160)) return; const int N = 56; float open = Smooth(Broken(q)), crack = Clamp((float)(flown - q.S + 560) / 200, 0, 1); var paint = new V3(0.70f, 0.69f, 0.65f); var l = Mul(paint, Light(f * -1)) * 1.1f;
      V3 P(float x, float y, float d = 0) => o + r * x + Up * y + f * d; float Lean(float y) => -13 * (1 - Clamp(y / DamTop, 0, 1)); var a0 = ringA; var a1 = ringB; V3 inner0 = default(V3), outer0 = default(V3);
      for (int i = 0; i <= N; i++)
      {
        float a = i % N * 6.2832f / N, c = Cos(a), s = Sin(a), far = Math.Min(118 / Math.Max(1e-3f, Math.Abs(c)), (s > 0 ? DamTop - HoleY : HoleY + 8) / Math.Max(1e-3f, Math.Abs(s))), rim = HoleAt(q, a, open); for (int j = 0; j < 4; j++) { float d = Lerp(rim, far, j / 3f), x = c * d, y = HoleY + s * d, wet = 1 - 0.45f * open * (y < HoleY ? 1 : 0) * Clamp(1 - Math.Abs(x) / 40, 0, 1); a1[j] = ras.At(P(x, y, Lean(y)), x / 26, y / 26, l.X * wet, l.Y * wet, l.Z * wet); }
        var inA = P(c * rim, HoleY + s * rim, Lean(HoleY + s * rim)); var inB = P(c * rim * 0.93f, HoleY + s * rim * 0.93f, 9);
        if (i > 0) { for (int j = 0; j < 3; j++) ras.Quad(ref a0[j], ref a0[j + 1], ref a1[j + 1], ref a1[j], panel, SkyRaster.TwoSided); if (open > 0.02f) Flat(inner0, inA, inB, outer0, grime ?? rock, Mul(paint * 0.55f, Light((o + Up * HoleY - inA).Norm())), SkyRaster.TwoSided, i * 0.2f, 0, i * 0.2f + 0.2f, 0.5f); }
        inner0 = inA; outer0 = inB; var sw = a0; a0 = a1; a1 = sw;
      }
      Beam(P(-120, DamTop + 1, 2), P(120, DamTop + 1, 2), 14, 3.4f, panel, paint, 26); for (int i = -5; i <= 5; i++) { float x = i * 21; if (Math.Abs(i) > 1) Beam(P(x, -8, -17), P(x, DamTop, -2), 5, 7, panel, paint * 0.92f, 26); Beam(P(x - 3, DamTop - 5, -6), P(x + 3, DamTop - 5, -6), 1, 1.2f, null, look.Lamp2 * (0.4f + 1.1f * Kick(Math.Abs(i) * 0.08f)), 12, SkyRaster.Glowing, 1, false); }
      foreach (int s in new[] { -1, 1 }) { Beam(P(s * 34, DamTop - 8, -2), P(s * 34, DamTop + 17, -2), 12, 13, panel, paint, 26); Beam(P(s * 34, DamTop + 17, -2), P(s * 34, DamTop + 20, -2), 15, 16, plate, paint * 0.6f, 26); }
      // cracks running out from where the shot went in
      if (crack > 0) for (int i = 0; i < 11; i++)
        {
          float a = i * 0.571f + Hash(i, q.Look) * 0.4f; var last = new V3(0, HoleY, 0); float len = crack * (26 + 26 * Hash(i, 3)); for (int k = 1; k <= 7; k++) { float d = len * k / 7, b = a + 0.5f * (Hash(i * 9 + k, q.Look) - 0.5f); var p = new V3(Cos(b) * d, HoleY + Sin(b) * d, 0); if (p.Y > 2 && p.Y < DamTop - 2 && d > HoleAt(q, (b + 6.2832f) % 6.2832f, open) * 0.95f) { var e = p - last; var s = new V3(-e.Y, e.X, 0).Norm() * (0.75f * (1.15f - k / 7f)); V3 T(V3 v) => P(v.X, v.Y, Lean(v.Y) - 0.35f); Flat(T(last + s), T(last - s), T(p - s), T(p + s), null, look.Sky * 0.05f, SkyRaster.TwoSided); } last = p; }
        }
      if (open <= 0) return;
      // the lake coming through: solid water under the foam, down to the river on this side and falling away on the other
      var deep2 = Mul(look.Water, look.Sky + look.Sun * 0.4f) * 1.3f + look.Sky * 0.06f; for (int i = 0; i < 20; i++) { Torrent(q, i, out float d0, out float y0, out float w0); Torrent(q, i + 1, out float d1, out float y1, out float w1); if (y0 < 0.05f && y1 < 0.05f) continue; Flat(P(-w0, y0, d0), P(w0, y0, d0), P(w1, y1, d1), P(-w1, y1, d1), null, deep2, SkyRaster.TwoSided); foreach (int s in new[] { -1, 1 }) Flat(P(s * w0, y0, d0), P(s * w1, y1, d1), P(s * w1 * 1.1f, -2, d1), P(s * w0 * 1.1f, -2, d0), null, deep2 * 0.8f, SkyRaster.TwoSided); }
      float t = SinceBurst(q); for (int i = 0; i < 30; i++) { DamBit(q, i, t, out var c, out float size); if (c.Y < -4) continue; float sp = t * (2 + 3 * Hash(i, 5)); var ax = (r * Cos(sp) + Up * Sin(sp)).Norm(); var at = P(c.X, c.Y, c.Z); if ((at - eye).Length() < 4) continue; Slab(at - f * (size * 0.5f), at + f * (size * 0.5f), ax, V3.Cross(f, ax), size, size * 0.8f, size * 0.8f, size * 0.6f, panel, paint); }
    }
    // The water's surface: along (towards us is less), how high, how wide.
    void Torrent(Dam q, int i, out float d, out float y, out float w)
    {
      float t = SinceBurst(q), u = i / 20f; d = i < 7 ? -74 + 74 * i / 7f : 240 * Sq2((i - 7) / 13f); float reach = Clamp((t * 62 + d) / 14, 0, 1); if (d < 0) { float k = -d / 74; y = 15.5f * (1 - k * k) * reach; w = 11 + 20 * k; } else { float k = d / 240; y = 15.5f * (1 - k) * (1 - k) * (1 - k); w = 11 + 28 * Smooth(Math.Min(1, k * 3)); } y *= Smooth(Broken(q));
    }
    static float Sq2(float v) => v * v;
    void DamBit(Dam q, int i, float t, out V3 at, out float size)
    {
      float a = Hash(i, q.Look + 1) * 6.28f, side = i % 2 * 2 - 1; size = 1.6f + 3.4f * Hash(i, 11); float x = side * (6 + 12 * Hash(i, 12)) + side * (9 + 16 * Hash(i, 13)) * t; at = new V3(x, HoleY + 14 * Sin(a) + (6 + 12 * Hash(i, 14)) * t - 16 * t * t, -(18 + 38 * Hash(i, 15)) * t);
    }
    void DamSpray(Dam q)
    {
      Pose(q.S, out var o, out float h); o.Y = 0; var r = Side(h); var f = Fwd(h); var white = look.Sky * 1.0f + look.Sun * 0.42f; float open = Broken(q), crack = Clamp((float)(flown - q.S + 560) / 200, 0, 1), t = SinceBurst(q); V3 P(float x, float y, float d) => o + r * x + Up * y + f * d;
      if (crack > 0 && open < 1) for (int i = 0; i < 9; i++) { float a = i * 0.72f + Hash(i, q.Look), d = 7 + 22 * Hash(i, 21), y = HoleY + Sin(a) * d, x = Cos(a) * d; if (d > 30 * crack || y < 4) continue; var last = P(x, y, -10); for (int k = 1; k <= 6; k++) { float s = k * 0.16f; var p = P(x, y - 16 * s * s, -10 - 34 * s * crack); if (p.Y < 0) break; Streak(last, p, 0.5f + 0.25f * k, white, 0.6f - 0.08f * k, 0.52f - 0.08f * k); last = p; } }
      if (open <= 0) return;
      for (int i = 0; i < 20; i++) { Torrent(q, i, out float d0, out float y0, out float w0); Torrent(q, i + 1, out float d1, out float y1, out float w1); if (y0 < 0.05f && y1 < 0.05f) continue; float run = time * 1.6f % 1, al = 0.95f * (d0 < 20 ? 1 : Clamp((225 - d0) / 180, 0, 1)); foreach (int s in new[] { 0, 1 }) Flat(P(-w0, y0 + 0.3f + s * 0.25f, d0), P(w0, y0 + 0.3f + s * 0.25f, d0), P(w1, y1 + 0.3f + s * 0.25f, d1), P(-w1, y1 + 0.3f + s * 0.25f, d1), s == 0 ? spume : foam, white, SkyRaster.Blend, 0, i * 0.55f + run * (s + 1), 1.5f, (i + 1) * 0.55f + run * (s + 1), al); }
      for (int i = 0; i < 26; i++) { float u = (time * 0.7f + Hash(i, 31)) % 1, x = (Hash(i, 32) - 0.5f) * 58, d = -66 - 26 * Hash(i, 33); if ((float)(q.S + d - camS) < 14 || t * 62 < -d) continue; Bill(P(x, 2 + 15 * u, d - 8 * u), 5 + 9 * u, 4 + 8 * u, puff, white, 0.5f * (1 - u) * Math.Min(1, u * 6), false, i); }
      if (t < 1.8f) for (int i = 0; i < 12; i++) { float a = i * 0.52f; Bill(P(Cos(a) * (8 + 16 * t), HoleY + Sin(a) * (8 + 12 * t), -14 - 20 * t), 7 + 12 * t, 7 + 11 * t, puff, Mix(white, look.Sand * 0.8f, 0.45f), 0.6f * (1 - t / 1.8f), false, i); }
    }

    // ---------------- the wader ----------------
    const float WadeRate = 0.12f; static float WadeShift(Walker m, int row) => (row >= 2 ? 7 : -7) * m.Wade;
    void MakeWader(Zone z, double s)
    {
      int w = rnd.Next(2) * 2 - 1; var m = new Walker { S = s, Base = s, Side = 0, Dir = -1, Size = 1.25f, Wade = w, Look = rnd.Next(900), Aim = new V3(0, 0, 1), Want = new V3(0, 0, 1) }; z.Walkers.Add(m); z.Wader = m;
      z.Tracks.Add(new Track { S = new[] { s - 150, s - 64, s + 64, s + 150 }, X = new float[] { 8 * w, 8 * w, -8 * w, 0 }, Y = new float[4] }); z.Height.Add((s - 170, 12)); z.Height.Add((s - 90, 14)); z.Height.Add((s + 90, 14)); z.Marks["wade"] = s - 700;
    }

    // Shots that set things off, once each.
    void RunHazards(float dt)
    {
      foreach (var z in zones)
      {
        if (z.TrainFall != null && !z.TrainFall.Shot && flown > z.TrainFall.S - 490 && flown < z.TrainFall.S) { z.TrainFall.Shot = true; ShotAt(z.TrainFall.S, SpanY, 30); }
        if (z.Dam != null && !z.Dam.Shot && flown > z.Dam.S - 565 && flown < z.Dam.S) { z.Dam.Shot = true; ShotAt(z.Dam.S - 12, HoleY, 32); }
        if (z.Dam != null && !z.Dam.Gone && flown > z.Dam.S - 350 && flown < z.Dam.S) { z.Dam.Gone = true; Pose(z.Dam.S - 14, out var o, out _); o.Y = HoleY; Blast(o, 34, 0); }
        if (z.Mines.Count > 0) RunMines(z, dt);
      }
    }
    void ShotAt(double s, float y, float size)
    {
      Pose(s, out var to, out _); to.Y = y; Pose(flown - 120, out var from, out float h); from.Y = 165; from = from + Side(h) * Rnd(-30, 30); bolts.Add(new Bolt { AX = from.X + originX, AY = from.Y, AZ = from.Z + originZ, BX = to.X + originX, BY = to.Y, BZ = to.Z + originZ, Rail = true, Team = 0, Look = rnd.Next(900), Wide = 1.8f, Hit = true }); Blast(to, size, 0);
    }

    // ---------------- mines ----------------
    sealed class Mine { public double S; public float X, Age = -1, Look; }
    static readonly double[] seaS = { 560, 690, 850, 1010, 1150, 1875 }; static readonly float[] seaX = { 0, 10, -10, 8, 0, 0 };
    const float CarrierA = 1450, CarrierB = 1860, HangarHalf = 27, HangarFloor = 7.5f, HangarTop = 35;
    void MakeSeaHazards(Zone z)
    {
      var s = new double[seaS.Length]; for (int i = 0; i < s.Length; i++) s[i] = z.S0 + seaS[i]; z.Tracks.Add(new Track { S = s, X = (float[])seaX.Clone(), Y = new float[s.Length] }); z.Carrier = z.S0 + CarrierA; z.Marks["mines"] = z.S0 + 420; z.Marks["carrier"] = z.S0 + 1100;
      float Way(float d) { int i = 0; while (i + 2 < seaS.Length && d >= seaS[i + 1]) i++; return Lerp(seaX[i], seaX[i + 1], Smooth(Clamp((float)((d - seaS[i]) / (seaS[i + 1] - seaS[i])), 0, 1))); }
      for (int i = 0; i < 30; i++) { float d = 620 + i * 15.5f + Rnd(-5, 5), sd = i % 2 * 2 - 1, off = i % 4 < 2 ? Rnd(21, 27) : Rnd(30, 52); z.Mines.Add(new Mine { S = z.S0 + d, X = Way(d) + sd * off, Look = Rnd(0, 9) }); }
    }
    V3 MineAt(Mine m) { var p = On(m.S, m.X, 0); p.Y = 0.7f + 0.5f * Sin(time * 1.3f + m.Look); return p; }
    void RunMines(Zone z, float dt)
    {
      foreach (var m in z.Mines) if (m.Age >= 0) m.Age += dt; if (!ears.NewBeat || playing < 0.4f) return; int n = 2 + (int)(3 * ears.Beats[0].Strength);
      foreach (var m in z.Mines) { double d = m.S - flown; if (m.Age >= 0 || d < 25 || d > 420 || n-- <= 0) continue; m.Age = 0; var p = MineAt(m); Emit(p + Up * 3, new V3(), 0.16f, 14, 70, 1.6f, new V3(1.5f, 0.85f, 0.4f), true); blown++; }
    }
    static int blown;
    void DrawMines(Zone z)
    {
      foreach (var m in z.Mines)
      {
        if (m.Age >= 0 || m.S < camS || m.S > camS + 700) continue; var p = MineAt(m); if (!ras.Sees(p, 5)) continue; var c = new V3(0.42f, 0.36f, 0.33f); float a = m.Look + 0.2f * Sin(time + m.Look); var x = Side(a); var y = Fwd(a);
        MakeGrime(); Slab(p - Up * 2.3f, p, x, y, 1.0f, 1.0f, 2.4f, 2.4f, grime, c); Slab(p, p + Up * 2.3f, x, y, 2.4f, 2.4f, 1.0f, 1.0f, grime, c); for (int i = 0; i < 6; i++) { float b = i * 1.047f; var d = (x * Cos(b) + y * Sin(b) + Up * (i % 2 == 0 ? 0.7f : 0.1f)).Norm(); Slab(p + d * 1.9f, p + d * 3.5f, V3.Cross(d, Up).Norm(), V3.Cross(d, V3.Cross(d, Up).Norm()), 0.22f, 0.22f, 0.32f, 0.32f, null, c * 0.6f); }
        Slab(p + Up * 2.3f, p + Up * 3.1f, x, y, 0.45f, 0.45f, 0.3f, 0.3f, null, new V3(1.9f, 0.25f, 0.12f) * ((time * 1.5f + m.Look) % 1 < 0.3f ? 1.2f : 0.3f), false);
      }
    }
    void DrawMineSpray(Zone z)
    {
      var white = look.Sky * 1.05f + look.Sun * 0.5f; foreach (var m in z.Mines)
      {
        if (m.Age < 0 || m.Age > 2.4f) continue; double d = m.S - camS; if (d < 8 || d > 800) continue; var p = On(m.S, m.X, 0); p.Y = 0; float t = m.Age, near = Clamp((float)(d - 8) / 20, 0, 1), al = 0.85f * near * Clamp((2.4f - t) / 1.1f, 0, 1);
        for (int i = 0; i < 9; i++) { float v = 14 + 6.5f * i, y = v * t - 17 * t * t; if (y < -2) continue; y = Math.Max(y, 3.6f + 3.4f * t); Bill(p + Up * y + Side(heading) * ((Hash(i, (int)(m.Look * 50)) - 0.5f) * 5 * t), 2.6f + 2.6f * t, 4.5f + 4 * t, puff, white, al, false, i + m.Look); }
        for (int i = 0; i < 5; i++) Bill(p + Side(heading) * ((i - 2) * (2 + 3.5f * t)) + Up * (2.1f + 1.6f * t), 3 + 4 * t, 2.0f + 1.5f * t, puff, white, al * 0.8f, false, i); if (t < 0.5f) Bill(p + Up * 2, 8 + 34 * t, 3 + 10 * t, ring, new V3(1.4f, 0.9f, 0.5f), 0.8f * (1 - t * 2) * near, true);
      }
    }

    // ---------------- the carrier ----------------
    void DrawCarrier(Zone z)
    {
      double s0 = z.Carrier, s1 = s0 + (CarrierB - CarrierA); if (s1 < camS - 60 || s0 > camS + OutView) return; Pose((s0 + s1) / 2, out var o, out float h); o.Y = 0; var r = Side(h); var f = Fwd(h); if (!ras.Sees(o, 260)) return; const float L = (CarrierB - CarrierA) / 2, H = HangarHalf, F0 = HangarFloor, T = HangarTop; const int M = SkyRaster.TwoSided;
      V3 P(float x, float y, float d) => o + r * x + Up * y + f * d; var hull = new V3(0.42f, 0.46f, 0.53f); var dark = new V3(0.24f, 0.26f, 0.31f);
      void Q(V3 a, V3 b, V3 c, V3 d, V3 n, V3 col, SkyTex t, float m) => Flat(a, b, c, d, t, Mul(col, Light(n)), M, 0, 0, (b - a).Length() / m, (d - a).Length() / m);
      const int Seg = 10; for (int i = 0; i < Seg; i++)
      {
        float a = Lerp(-L, L, i / (float)Seg), b = Lerp(-L, L, (i + 1) / (float)Seg), mid = (a + b) / 2, t = Kick(Math.Max(0, (float)((s0 + s1) / 2 + mid - flown)) / 500); if ((float)((s0 + s1) / 2 + b - camS) < -10) continue;
        float wa = Out(a), wb = Out(b); foreach (int s in new[] { -1, 1 })
        {
          // outside: flared sides up to the overhanging deck; inside: walls with a port to the sea in every other bay
          Q(P(s * wa * 0.86f, -3, a), P(s * wb * 0.86f, -3, b), P(s * wb, 20, b), P(s * wa, 20, a), r * s, hull, plate, 26); Q(P(s * wa, 20, a), P(s * wb, 20, b), P(s * (wb + 9), 37, b), P(s * (wa + 9), 37, a), (r * s - Up * 0.6f).Norm(), dark, plate, 26); Flat(P(s * (wa + 0.3f), 20.6f, a), P(s * (wb + 0.3f), 20.6f, b), P(s * (wb + 0.3f), 19.6f, b), P(s * (wa + 0.3f), 19.6f, a), null, new V3(0.35f, 0.95f, 1.35f) * (0.4f + 0.8f * t), M | SkyRaster.Glowing);
          var wall = (look.Sky * 0.30f + look.Lamp * 0.10f) * (0.8f + 0.5f * t); Flat(P(s * H, F0, a), P(s * H, F0, b), P(s * H, T, b), P(s * H, T, a), panel, wall, M, 0, 0, (b - a) / 20, 1.4f); Beam(P(s * (H - 0.8f), F0, a), P(s * (H - 0.8f), T, a), 1.6f, 1.6f, plate, dark, 10); Flat(P(s * (H - 0.3f), F0 + 9, a + 3), P(s * (H - 0.3f), F0 + 9, b - 3), P(s * (H - 0.3f), F0 + 10.2f, b - 3), P(s * (H - 0.3f), F0 + 10.2f, a + 3), null, look.Lamp2 * (0.25f + 1.2f * t), M | SkyRaster.Glowing);
          Flat(P(s * 11, T - 0.3f, a + 3), P(s * 11, T - 0.3f, b - 3), P(s * 13, T - 0.3f, b - 3), P(s * 13, T - 0.3f, a + 3), null, new V3(1.2f, 1.2f, 1.1f) * (0.5f + 0.9f * t), M | SkyRaster.Glowing); Flat(P(s * 12, F0 + 0.1f, a), P(s * 12, F0 + 0.1f, b), P(s * 12.7f, F0 + 0.1f, b), P(s * 12.7f, F0 + 0.1f, a), null, new V3(1.0f, 0.75f, 0.15f) * (0.35f + 0.6f * t), M | SkyRaster.Glowing);
        }
        var floor = (look.Sky * 0.36f + look.Lamp2 * 0.05f) * (0.8f + 0.3f * t); Flat(P(-H, F0, a), P(H, F0, a), P(H, F0, b), P(-H, F0, b), panel, floor, M, 0, 0, 2.4f, (b - a) / 22); Flat(P(-H, T, a), P(H, T, a), P(H, T, b), P(-H, T, b), panel, floor * 0.7f, M, 0, 0, 2.4f, (b - a) / 22); Q(P(-wa - 9, 41, a), P(wa + 9, 41, a), P(wb + 9, 41, b), P(-wb - 9, 41, b), Up, dark, plate, 30); foreach (int s in new[] { -1, 1 }) Q(P(s * (wa + 9), 37, a), P(s * (wb + 9), 37, b), P(s * (wb + 9), 41, b), P(s * (wa + 9), 41, a), r * s, hull, plate, 26); Beam(P(-H, T - 1, a), P(H, T - 1, a), 1.6f, 2, plate, dark, 10);
        if (i % 2 == 0) Flat(P(-0.6f, 41.2f, a + 6), P(0.6f, 41.2f, a + 6), P(0.6f, 41.2f, b - 6), P(-0.6f, 41.2f, b - 6), null, new V3(1.1f, 1.1f, 1.0f) * (0.3f + 0.7f * t), M | SkyRaster.Glowing);
      }
      foreach (int e in new[] { -1, 1 })
      {
        // the ends: a frame round the opening, striped lamps on it
        float d = e * L, w = Out(d); var n = f * e; foreach (int s in new[] { -1, 1 }) { Q(P(s * H, -3, d), P(s * w * 0.86f, -3, d), P(s * w, 20, d), P(s * H, 20, d), n, hull, plate, 26); Q(P(s * H, 20, d), P(s * w, 20, d), P(s * (w + 9), 37, d), P(s * H, 37, d), n, hull, plate, 26); Beam(P(s * (H + 1), F0, d + e), P(s * (H + 1), T, d + e), 2.2f, 2.2f, plate, new V3(0.9f, 0.62f, 0.12f), 6); }
        Q(P(-H, -3, d), P(H, -3, d), P(H, F0, d), P(-H, F0, d), n, hull, plate, 26); Q(P(-w - 9, T, d), P(w + 9, T, d), P(w + 9, 41, d), P(-w - 9, 41, d), n, hull, plate, 26); for (int i = 0; i < 12; i++) { float x = Lerp(-H, H, (i + 0.5f) / 12); bool on = ((i - beatNo) % 4 + 4) % 4 == 0; Beam(P(x - 1.3f, T + 2.6f, d + e * 0.6f), P(x + 1.3f, T + 2.6f, d + e * 0.6f), 0.6f, 1.1f, null, (e < 0 ? new V3(0.3f, 1.4f, 0.5f) : look.Lamp) * (on ? 1.2f : 0.3f), 12, SkyRaster.Glowing, 1, false); }
      }
      // the island on deck, and what is parked above and below
      Beam(P(33, 41, 30), P(33, 62, 26), 14, 44, plate, hull, 26); Beam(P(33, 62, 24), P(33, 72, 22), 10, 26, plate, dark, 26); Beam(P(33, 64, 23), P(33, 66.5f, 22.5f), 10.6f, 27, null, new V3(0.5f, 1.0f, 1.3f) * (0.4f + 0.7f * kick), 12, SkyRaster.Glowing, 1, false); Beam(P(33, 72, 22), P(33, 98, 18), 2.5f, 5, plate, dark, 26);
      float to = (float)((s0 + s1) / 2 - flown); for (int i = 0; i < 12; i++) { bool up = i >= 8; float d = up ? -150 + (i - 8) * 34 : -150 + i / 2 * 88, s = i % 2 * 2 - 1; if (to + d < -40 || to + d > (up ? 420 : 330)) continue; var face = up ? (f + r * 0.7f).Norm() : (r * -s + f * 0.9f).Norm(); var at = up ? P(-26, 43.6f, d) : P(s * 19.5f, F0 + 2.6f, d); float dim = up ? 1 : 0.5f; DrawMesh(game, at, V3.Cross(Up, face).Norm(), Up, face, up ? 19 : 14, nn => up ? Light(nn) : (look.Sky * 0.35f + look.Lamp2 * 0.12f) * (0.8f + 0.4f * nn.Y), 0); }
      float Out(float d) => H + 5 - 3.5f * Step01(L * 0.55f, L, d);
    }
    bool InCarrier(double s) { foreach (var z in zones) if (z.Kind == Kind.Sea && z.Carrier > 0 && s > z.Carrier - 6 && s < z.Carrier + CarrierB - CarrierA + 6) return true; return false; }

    // ---------------- checks for the tests ----------------
    static int trainsDown, waded, dams, carriers; static float carRoom = 99, wadeRoom = 99, wadeCam = 99, damRoom = 99, damCam = 99, hangRoom = 99, hangCam = 99, mineRoom = 99;
    public static string HazardLog() => $"train {trainsDown}: {carRoom:0.0} m, wader {waded}: {wadeRoom:0.0} camera {wadeCam:0.0}, dam {dams}: {damRoom:0.0} camera {damCam:0.0}, carrier {carriers}: {hangRoom:0.0} camera {hangCam:0.0}, mines {blown}: {mineRoom:0.0}";
    void CheckHazards(Zone z, double was, float wx, float b)
    {
      bool Hit(double s) => s > was && s <= flown; float wy = 7.3f * Math.Abs(Sin(b)) + 1.5f; Pose(camS, out var co, out float ch); float ex = V3.Dot(eye - co, Side(ch));
      if (z.TrainFall != null)
      {
        var q = z.TrainFall; if (Hit(q.S)) trainsDown++; for (int k = 0; k < FallCars; k++) { CarAt(q, k, out float x, out float y, out float tip, out _); if (y < -12) continue; for (int i = -2; i <= 2; i++) { float px = x + q.Way * Cos(tip) * i * 5, py = y - Sin(tip) * i * 5; if (Math.Abs(flown - q.S) < 10) carRoom = Math.Min(carRoom, (float)Math.Sqrt(Sq(Math.Max(0, Math.Abs(px - ox) - wx)) + Sq(Math.Max(0, Math.Abs(py - pos.Y) - wy))) - 2.2f); if (Math.Abs(camS - q.S) < 3) carRoom = Math.Min(carRoom, (float)Math.Sqrt(Sq(px - ex) + Sq(py - eye.Y)) - 2.6f); } }
      }
      if (z.Dam != null) { var q = z.Dam; if (Hit(q.S)) dams++; if (Math.Abs(flown - q.S) < 14) damRoom = Math.Min(damRoom, HoleR * Broken(q) - (float)Math.Sqrt(Sq(Math.Abs(ox) + wx) + Sq(Math.Abs(pos.Y - HoleY)))); if (Math.Abs(camS - q.S) < 14) damCam = Math.Min(damCam, HoleR - (float)Math.Sqrt(ex * ex + Sq(eye.Y - HoleY))); for (int i = 0; i < 30; i++) { DamBit(q, i, SinceBurst(q), out var c, out float size); if (c.Y > -3 && Math.Abs(q.S + c.Z - flown) < 12) damRoom = Math.Min(damRoom, Math.Max(Math.Abs(c.X - ox) - wx, Math.Abs(c.Y - pos.Y) - wy) - size); } }
      if (z.Wader != null && Math.Abs(flown - z.Wader.Base) < 140)
      {
        var m = z.Wader; if (Hit(m.Base)) waded++; for (int i = 0; i < 8; i++) { if (m.FootS[i] == 0) continue; if (Math.Abs(m.FootS[i] - flown) < 16) wadeRoom = Math.Min(wadeRoom, Math.Abs(m.FootX[i] - ox) - 13.8f - wx); if (Math.Abs(m.FootS[i] - camS) < 16) wadeCam = Math.Min(wadeCam, Math.Abs(m.FootX[i] - ex) - 13.8f); }
      }
      if (z.Carrier > 0) { if (Hit(z.Carrier + 200)) carriers++; if (InCarrier(flown)) hangRoom = Math.Min(hangRoom, Math.Min(12 - Math.Abs(ox) - wx + 3, Math.Min(HangarTop - 2 - pos.Y, pos.Y - HangarFloor) - wy)); if (InCarrier(camS)) hangCam = Math.Min(hangCam, Math.Min(HangarHalf - Math.Abs(ex), Math.Min(HangarTop - 2 - eye.Y, eye.Y - HangarFloor))); foreach (var m in z.Mines) if (Math.Abs(m.S - flown) < 9) mineRoom = Math.Min(mineRoom, Math.Abs(m.X - ox) - wx - 7.5f); }
      float Sq(float v) => v * v;
    }
  }
}
