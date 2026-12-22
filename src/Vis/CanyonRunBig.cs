using System;

namespace RetroVis
{
  // The canyon's two set pieces. A river pours over a great overhang and the plane flies along behind it, then out through the water.
  // And a tower of rock topples onto a natural arch: both come down, and the plane is under them just in time.
  public sealed partial class CanyonRun
  {
    // ---------------- behind the falls ----------------
    // Side: the cliff the overhang grows out of. Across, everything is measured from the middle of the way through, towards the cliff.
    sealed class Falls { public double S0, S1; public int Side, Look; public double Burst => S1 + 2; }
    const float FallsMid = 20;
    static readonly float[] hangX = { 7, 12, 14.5f, 15, 12, 5, -4, -11, -13, -14, -15, -15.5f, -10, 15, 50 }, hangY = { -3, 2, 9, 17, 23.5f, 27, 28, 26, 32, 45, 62, 79, 83, 86, 90 };

    void MakeFalls(Zone z, double a, int side)
    {
      var q = z.Falls = new Falls { S0 = a, S1 = a + 290, Side = side, Look = rnd.Next(900) }; float x = side * FallsMid;
      z.Tracks.Add(new Track { S = new[] { a - 345, a - 175, q.S1 + 15, q.S1 + 150 }, X = new float[] { 0, x, x, 0 }, Y = new float[4] }); z.Height.Add((a - 190, 13)); z.Height.Add((a - 30, 12)); MakeWreck(z, a - 78, side); z.Height.Add((q.S1, 12)); z.Marks["water"] = a - 380; z.Marks["behind"] = a - 60;
    }
    // Where the edge of the overhang is: it swings out from the cliff at the start, and back across the way at the end.
    float LipAt(Falls q, double s)
    {
      float i = Clamp((float)(s - q.S0) / 50, 0, 1), u = Clamp((float)(s - q.S1 + 32) / 34, 0, 1); return -12 + 44 * (1 - Smooth(i)) + 44 * (1 - (float)Math.Sqrt(1 - u * u));
    }
    // How far in behind the water: 0 outside, 1 inside.
    float Behind(double s) { var q = ZoneAt(s)?.Falls; return q == null ? 0 : Math.Min(Step01(10, 60, (float)(s - q.S0)), Step01(5, 30, (float)(q.Burst - s))); }

    void DrawFalls(Zone z, Falls q)
    {
      const int R = 15, C = 42; double Along(int i) => i < 7 ? q.S0 + i * 8.5 : i < 31 ? q.S0 + 51 + (i - 6) * (q.S1 - 32 - q.S0 - 51) / 25 : q.S1 - 32 + 34 * Math.Sin((i - 30) * Math.PI / 2 / 11);
      for (int i = 0; i < C; i++)
      {
        double s = Along(i); Pose(s, out var o, out float h); o.Y = 0; var r = Side(h) * q.Side; float lip = LipAt(q, s);
        for (int j = 0; j < R; j++) { float rough = Noise((float)((s - q.S0) / 13), j * 1.3f + q.Look) - 0.5f, x = j >= 7 && j <= 11 ? hangX[j] + 12 + lip : hangX[j]; x = Math.Max(x + rough * (j < 6 ? 2.6f : 4), lip + (j > 11 ? 3 : 0) + rough); pts[i * R + j] = o + r * (FallsMid + x) + Up * (hangY[j] + rough * (j > 7 ? 6 : 2.4f)); }
      }
      // wet and dark inside, with the light of the water playing over it
      var glow = look.Sky * 0.5f + look.Sun * 0.16f; Sheet(pts, C, R, z.Seed % 7, default(V3), (i, j, p, c) =>
      {
        if (j > 7) return c * 0.95f; float s = (float)(Along(i) - q.S0), ripple = Noise(s / 9 + time * 1.3f, j * 0.8f - time * 0.7f), deepIn = Math.Min(Step01(0, 45, s), Step01(-8, 30, (float)(q.S1 - q.S0) - s)); return Mix(c, Mul(c, glow * 0.6f) + glow * (0.10f + 0.24f * ripple * ripple + 0.10f * Kick(Math.Abs((float)(Along(i) - flown)) / 300)), deepIn);
      });
      for (int i = 0; i < 26; i++)                                          // boulders along the foot of the wall
      {
        double s = q.S0 + 35 + i * 10; if (s < camS + 1 || s > q.S1) continue; Pose(s, out var o, out float h); o.Y = 0; float a = Hash(i, q.Look); Lump(o + Side(h) * (q.Side * (FallsMid + 9 + 3 * a)) + Up * (0.2f + a), 1.4f + 1.8f * a, q.Look + i * 13, a * 6);
      }
    }

    void DrawFallingWater(Zone z, Falls q)
    {
      const int N = 40, M = 5; float[] ys = { 81, 62, 34, 15, 0 }, outw = { 4.5f, 6.5f, 8.2f, 8.8f, 9.2f }, vs = { 0, 0.42f, 1.0f, 1.36f, 1.62f }; var white = look.Sky * 1.0f + look.Sun * 0.40f; float inside = Behind(camS); double w0 = q.S0 + 46;
      double Along(int i) => i <= 26 ? w0 + i * (q.S1 - 32 - w0) / 26 : q.S1 - 32 + 34 * Math.Sin((i - 26) * Math.PI / 2 / (N - 26));
      for (int layer = 1; layer >= 0; layer--)
      {
        var p = ringA; var e = ringB; float run = time * (layer == 0 ? 1.55f : 1.1f) % 1, u = 0; V3 last = default(V3);
        for (int i = 0; i <= N; i++)
        {
          double s = Along(i); Pose(s, out var o, out float h); o.Y = 0; var r = Side(h) * q.Side; float lip = LipAt(q, s), turn = Clamp((float)(s - q.S1 + 32) / 34, 0, 1), lv = Band((int)Math.Abs(i * 3 % 36 - 18)); if (i >= N - 1) lip = i == N ? 60 : 38;
          var foot = o + r * (lip + 12); if (i > 0) u += (foot - last).Length() / (layer == 0 ? 15 : 10); last = foot; float d = (float)(s - camS), al = (layer == 0 ? 0.74f : 0.66f) * (1 - ras.Haze(Math.Max(1, Math.Abs(d)), false)) * (i == 0 ? 0 : 1), day = Lerp(1, 1.12f, inside);
          for (int j = 0; j < M; j++) { float off = outw[j] + layer * 1.4f; var c = white * ((0.84f + 0.30f * lv + 0.10f * kick) * day); e[j] = ras.At(o + r * (FallsMid + lip - off * (1 - turn)) + Fwd(h) * (off * turn) + Up * ys[j], u, vs[j] * (layer == 0 ? 1 : 0.8f) + 3 - run, c.X, c.Y, c.Z, al * (j == 0 ? 0.6f : 1)); }
          if (i > 0) for (int j = 0; j + 1 < M; j++) ras.Quad(ref p[j], ref e[j], ref e[j + 1], ref p[j + 1], layer == 0 ? spume : foam, SkyRaster.Blend); var sw = p; p = e; e = sw;
        }
      }
      // where it lands: churned water all along, and mist
      {
        var p = ringA; var e = ringB; float[] xs = { -15, -7, 0, 9 }, pa = { 0, 0.9f, 0.8f, 0 }; for (int i = 0; i <= N; i++)
        {
          double s = Along(i); Pose(s, out var o, out float h); o.Y = 0; var r = Side(h) * q.Side; float lip = LipAt(q, s), turn = Clamp((float)(s - q.S1 + 32) / 34, 0, 1), d = (float)(s - camS), al = 1 - ras.Haze(Math.Max(1, Math.Abs(d)), false);
          for (int j = 0; j < 4; j++) { float x = xs[j] - 9; e[j] = ras.At(o + r * (FallsMid + lip + x * (1 - turn)) - Fwd(h) * (x * turn) + Up * 0.45f, xs[j] / 13, (float)(s - q.S0) / 13 + time * 0.15f % 1, white.X, white.Y, white.Z, pa[j] * al); }
          if (i > 0) for (int j = 0; j < 3; j++) ras.Quad(ref p[j], ref p[j + 1], ref e[j + 1], ref e[j], spume, SkyRaster.Blend); var sw = p; p = e; e = sw;
        }
      }
      for (int i = 0; i < 26; i++)
      {
        double s = q.S0 + 50 + i * 9.5; float d = (float)(s - camS); if (d < 9 || d > 700) continue; float t = (time * 0.4f + Hash(i, 5)) % 1, lip = LipAt(q, s); Pose(s, out var o, out float h); o.Y = 0;
        Bill(o + Side(h) * (q.Side * (FallsMid + lip - 11 - 5 * Hash(i, 8))) + Up * (2 + 11 * t), 6 + 8 * t, 5 + 7 * t, puff, white * 0.95f, 0.36f * (1 - t) * Math.Min(1, t * 6) * Clamp((d - 9) / 25, 0, 1), false, i);
      }
      for (int i = 0; i < 40; i++)                                          // drips off the roof
      {
        double s = q.S0 + 55 + i * 5.6; float d = (float)(s - camS); if (d < 2 || d > 140) continue; float t = (time * 0.9f + Hash(i, 3)) % 1, x = -9 + 19 * Hash(i, 4), y = 26 * (1 - t * t); Pose(s, out var o, out float h); o.Y = 0; var at = o + Side(h) * (q.Side * (FallsMid + x)) + Up * y; Streak(at, at + Up * (0.5f + 2 * t), 0.05f, white, 0.7f, 0.1f);
      }
    }

    // ---------------- the tower and the arch ----------------
    // Times run back from when the plane is under the arch. The tower hits it at Hit, the arch's flanks go at once, and what is over the plane last of all.
    sealed class Slide { public double S; public int Side, Look; }
    const int ArchBits = 11, TowerBits = 8; const float Hit = 1.5f, Topple = 3.2f, TowerTall = 104, Heavy = 45;
    void MakeSlide(Zone z, double a, int side)
    {
      z.Slide = new Slide { S = a, Side = side, Look = rnd.Next(900) }; z.Tracks.Add(new Track { S = new[] { a - 200, a + 30 }, X = new float[] { -9 * side, -9 * side }, Y = new float[2] }); z.Marks["slide"] = a - 620;
    }
    float SlideTime(Slide q) => (float)(q.S - flown) / Math.Max(165, speed);
    static V3 ArchJoint(int i) { float x = -72 + 144f * i / ArchBits, k = x / 72; return new V3(x, 40 + 19 * (1 - k * k), 0); }
    // One piece: its middle, half its length, and its two radii, as (right, up, along) from the middle of the river under the arch.
    // Since: seconds since it let go. Landed: seconds since it hit the river.
    void PieceAt(Slide q, int k, out V3 c, out V3 half, out V3 ax, out V3 ay, out float size, out float since, out float landed)
    {
      float tg = SlideTime(q), jet = -9 * q.Side, a = Hash(q.Look, k), go, spin; float low;
      if (k < ArchBits)
      {
        var p = ArchJoint(k); var e = ArchJoint(k + 1); c = (p + e) * 0.5f; half = (e - p) * 0.5f; var n = half.Norm(); float far = Math.Abs(c.X) / 72; size = 7.5f + 5 * far * far; ay = new V3(-n.Y, n.X, 0) * size; ax = new V3(0, 0, size * 1.15f);
        go = Math.Abs(c.X) > 40 ? -99 : Math.Abs(c.X - jet) < 18 ? 0.62f : Hit - 0.05f - 0.35f * a; spin = (a - 0.5f) * 1.6f;
      }
      else
      {
        int i = k - ArchBits; float u = Clamp((Topple - tg) / (Topple - Hit), 0, 1), lean = 1.047f * (float)Math.Pow(u, 2.3), f = (i + 0.5f) / TowerBits; var way = new V3(-40f * q.Side / 85, 0, 75f / 85); var d = Up * Cos(lean) + way * Sin(lean);
        c = new V3(34 * q.Side, -2, -75) + d * (TowerTall * f); half = d * (TowerTall / TowerBits / 2); size = 9.5f - 2.5f * f; ax = (way * Cos(lean) - Up * Sin(lean)) * size; ay = new V3(way.Z, 0, -way.X) * size;
        float x = 34 * q.Side - 40 * q.Side * 1.06f * f; go = i < 2 ? -99 : Math.Abs(x - jet) < 19 ? 0.34f : Hit - 0.1f - 0.3f * a; spin = (a - 0.5f) * 1.4f;
      }
      since = go - tg; landed = -1; if (go < -50) { since = -9; return; }
      low = size * 0.2f; if (since <= 0) { if (tg < Hit) c.Y += 0.35f * Sin(time * 55 + k * 2) - 1.2f * (Hit - tg); return; }
      c.Y -= 1.2f * (Hit - go); float drop = Heavy * since * since, all = c.Y - low; if (drop > all) { landed = since - (float)Math.Sqrt(all / Heavy); drop = all; since -= landed; }
      c.Y -= drop; float w = spin * since, cs = Cos(w), sn = Sin(w); V3 Turn(V3 v) => new V3(v.X * cs - v.Y * sn, v.X * sn + v.Y * cs, v.Z); half = Turn(half); ax = Turn(ax); ay = Turn(ay);
    }

    // A rough drum of rock between two broken ends. Neighbours share the shape of the break, so whole they look like one.
    void Chunk(V3 a, V3 b, V3 x, V3 y, int ja, int jb, float strata, float seed)
    {
      const int G = 9; var p = ringA; var q = ringB; var on = (b - a).Norm(); float len = (b - a).Length();
      for (int j = 0; j <= G; j++)
      {
        float an = j % G * (float)Math.PI * 2 / G, ka = 0.78f + 0.42f * Hash(ja, j % G), kb = 0.78f + 0.42f * Hash(jb, j % G); var d = x * Cos(an) + y * Sin(an); var n = d.Norm(); var c = RockColor(strata, n, seed, 0.95f); var c2 = RockColor(strata + 6, n, seed, 0.95f);
        p[j] = ras.At(a + d * ka + on * ((Hash(ja + 50, j % G) - 0.5f) * 4), j * 0.32f, strata / 42, c.X, c.Y, c.Z); q[j] = ras.At(b + d * kb + on * ((Hash(jb + 50, j % G) - 0.5f) * 4), j * 0.32f, (strata + len) / 42, c2.X, c2.Y, c2.Z);
      }
      for (int j = 0; j < G; j++) ras.Quad(ref p[j], ref p[j + 1], ref q[j + 1], ref q[j], rock, SkyRaster.TwoSided);
      for (int e = 0; e < 2; e++) { var n = e == 0 ? on * -1 : on; var c = Mul(Mix(look.RockA, look.Sand, 0.45f), Light(n, 0.9f)) * 1.25f; var hub = ras.At(e == 0 ? a : b, 0.5f, 0.5f, c.X, c.Y, c.Z); var g = e == 0 ? p : q; for (int j = 0; j < G; j++) { var v0 = g[j]; var v1 = g[j + 1]; v0.R = v1.R = c.X * 0.8f; v0.G = v1.G = c.Y * 0.8f; v0.B = v1.B = c.Z * 0.8f; v0.U = 0.5f + 0.4f * Cos(j * 0.7f); v0.V = 0.5f + 0.4f * Sin(j * 0.7f); v1.U = 0.5f + 0.4f * Cos((j + 1) * 0.7f); v1.V = 0.5f + 0.4f * Sin((j + 1) * 0.7f); ras.Tri(ref hub, ref v0, ref v1, rock, SkyRaster.TwoSided); } }
    }

    void DrawSlide(Zone z, Slide q)
    {
      Pose(q.S, out var o, out float h); o.Y = 0; var r = Side(h); var f = Fwd(h); V3 W(V3 v) => r * v.X + Up * v.Y + f * v.Z;
      for (int k = 0; k < ArchBits + TowerBits; k++)
      {
        PieceAt(q, k, out var c, out var half, out var ax, out var ay, out float size, out _, out _); var at = o + W(c); if (!ras.Sees(at, size * 2 + 8)) continue; bool tower = k >= ArchBits; int i = tower ? k - ArchBits : k;
        Chunk(at - W(half), at + W(half), W(ax), W(ay), q.Look + (tower ? 40 : 0) + i, q.Look + (tower ? 41 : 1) + i, tower ? i * 13 : 40 + i * 5, z.Seed % 7);
      }
      float t = Hit - SlideTime(q); if (t > 0 && t < 2.4f) for (int i = 0; i < 16; i++)       // splinters thrown out where it hits
        {
          float a = Hash(i, q.Look), b = Hash(i + 30, q.Look), y = 52 + 22 * b * t - Heavy * 0.7f * t * t; if (y > -2) Lump(o + W(new V3(-6 * q.Side + (a - 0.5f) * 70 * t * (Math.Abs(a - 0.5f) < 0.2f ? 2 : 1), y, (b - 0.4f) * 34 * t)), 0.8f + 1.6f * Hash(i, 9), i * 11, t * 7);
        }
    }

    void SlideSpray(Slide q)
    {
      Pose(q.S, out var o, out float h); o.Y = 0; var r = Side(h); var f = Fwd(h); var white = look.Sky * 1.05f + look.Sun * 0.45f; var dust = Mul(Mix(look.RockC, look.Sand, 0.5f), look.Sky + look.Sun * 0.4f); float tg = SlideTime(q), t = Hit - tg;
      V3 W(float x, float y, float z) => o + r * x + Up * y + f * z; float Near(float z) => Clamp((float)(q.S + z - camS - 6) / 30, 0, 1);
      if (tg < Topple + 0.6f && t < 0.6f) for (int i = 0; i < 7; i++) { float k = (time * 0.8f + i / 7f) % 1; Bill(W(34 * q.Side + (i - 3) * 5, 3 + 16 * k, -78), 6 + 9 * k, 5 + 8 * k, puff, dust, 0.5f * (1 - k) * Math.Min(1, (Topple + 0.6f - tg) * 2) * Near(-78), false, i); }      // it breaks at the foot
      if (t > 0 && t < 1.5f) for (int i = 0; i < 16; i++) { float a = i * 0.3927f, k = 1 - (float)Math.Exp(-3.2f * t), g = 0.6f + 0.6f * Hash(i, 6); Bill(W(-6 * q.Side + Cos(a) * 30 * k * g, 54 + Sin(a) * 17 * k * g - 7 * t * t, -6), 7 + 15 * k, 6 + 13 * k, puff, dust, 0.75f * (1 - t / 1.5f) * Math.Min(1, t * 14) * Near(-6), false, i); }      // the blow
      for (int k = 0; k < ArchBits + TowerBits; k++)
      {
        PieceAt(q, k, out var c, out _, out _, out _, out float size, out float since, out float landed); float near = Near(c.Z); if (near <= 0 || since <= 0) continue;
        if (landed < 0) { for (int i = 0; i < 2; i++) Bill(W(c.X + (i - 0.5f) * size, c.Y + size * (1 + i), c.Z), size * 1.4f, size * 1.5f, puff, dust, 0.36f * near * Math.Min(1, since * 5), false, i + k); continue; }
        if (landed < 1.7f) for (int i = 0; i < 7; i++) { float w = landed / 1.7f, up = 34 * (0.5f + 0.5f * Hash(i, k)) * 4 * w * (1 - w); Bill(W(c.X + (i - 3) * size * (0.35f + 0.5f * w), up * 0.55f, c.Z - 2), size * (0.5f + 0.8f * w), 3 + up * 0.62f, puff, white, 0.85f * (1 - w) * near, false, i * 2 + k); }
      }
    }

    // ---------------- for the tests ----------------
    void CheckBig(Zone z, double was, float wx, float b)
    {
      if (z.Slide != null && Math.Abs(flown - z.Slide.S) < 160)
      {
        var q = z.Slide; if (q.S > was && q.S <= flown) rolled++; Pose(camS, out var o, out float ch); float ex = V3.Dot(eye - o, Side(ch));
        for (int k = 0; k < ArchBits + TowerBits; k++) { PieceAt(q, k, out var c, out _, out _, out _, out float size, out _, out _); double s = q.S + c.Z; if (Math.Abs(flown - s) < size + 10) rockRoom = Math.Min(rockRoom, Math.Max(Math.Abs(c.X - ox) - size * 1.15f - wx, Math.Abs(c.Y - pos.Y) - size * 1.15f - 1.5f - 7.3f * Math.Abs(Sin(b)))); if (Math.Abs(camS - s) < size + 2) rockCam = Math.Min(rockCam, Math.Max(Math.Abs(c.X - ex), Math.Abs(c.Y - eye.Y)) - size * 1.15f); }
      }
      if (z.Falls != null)
      {
        foreach (var m in z.Walkers) if (m.Lean != 0) { if (Math.Abs(flown - m.S) < 80) { wreckRoom = Math.Min(wreckRoom, WreckGap(ox * m.Lean, pos.Y) - wx); if (m.S > was && m.S <= flown) wrecks++; } if (Math.Abs(camS - m.S) < 80) { Pose(camS, out var o, out float ch); wreckCam = Math.Min(wreckCam, WreckGap(V3.Dot(eye - o, Side(ch)) * m.Lean, eye.Y)); } }
        var q = z.Falls; if (q.Burst > was && q.Burst <= flown) behinds++; float side = q.Side; if (flown > q.S0 + 45 && flown < q.S1 - 34) behindRoom = Math.Min(behindRoom, Math.Min(13 - (ox * side - FallsMid) - wx, Math.Min(ox * side - FallsMid + 15 - wx, 25 - pos.Y - 1.5f)));
        if (camS > q.S0 + 45 && camS < q.S1 - 34) { Pose(camS, out var o, out float ch); float x = V3.Dot(eye - o, Side(ch)) * side - FallsMid; behindCam = Math.Min(behindCam, Math.Min(Math.Min(12 - x, x + 15), 25 - eye.Y)); }
      }
    }
    static int wrecks; static float wreckRoom = 99, wreckCam = 99; static int behinds; static float behindRoom = 99, behindCam = 99, rockCam = 99;
  }
}
