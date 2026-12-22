using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Battleships that lost: broken in two, rolled over, or going down by the stern, burnt out and still on fire among the ones that fight on.
  public sealed partial class CanyonRun
  {
    static Mesh hulk, hulkFore, hulkAft; static float hulkCut = 0.02f;

    void MakeWrecks(Zone z, int sd)
    {
      float[] at = { 300, 570, 720, 1010, 1160, 1310, 1650, 1960 }, x = { -175, -185, 112, 185, -190, 190, -185, 150 }; int kind = rnd.Next(3);
      for (int i = 0; i < at.Length; i++) z.Ships.Add(new Ship { S = z.S0 + at[i] + Rnd(-12, 12), X = sd * x[i], Turn = Rnd(-0.45f, 0.45f), Big = true, Size = Rnd(160, 185), Roll = Rnd(0, 6), Wreck = 1 + (kind + i) % 3 }); z.Marks["fleet"] = z.S0 + 180;
    }

    // One side of the cut through a burnt-out battleship: triangles are clipped, so the torn end stands open and shows the inside.
    Mesh Hulk(int part)
    {
      var m = battleship; var P = new List<V3>(); var N = new List<V3>(); var U = new List<float>(); var V = new List<float>(); var mat = new List<int>();
      float Off(V3 p) => part == 0 ? 1 : (p.Z - hulkCut - 0.022f * (Hash((int)((p.X + 1) * 90), (int)((p.Y + 1) * 60)) - 0.5f)) * part;
      for (int i = 0; i < m.Mat.Length; i++)
      {
        var p = new List<V3>(); var n = m.N[m.I[i * 3]]; for (int k = 0; k < 3; k++) { var a = m.P[m.I[i * 3 + k]]; var b = m.P[m.I[i * 3 + (k + 1) % 3]]; float da = Off(a), db = Off(b); if (da >= 0) p.Add(a); if (da >= 0 != db >= 0) p.Add(a + (b - a) * (da / (da - db))); }
        for (int k = 1; k + 1 < p.Count; k++) { foreach (var q in new[] { p[0], p[k], p[k + 1] }) { P.Add(q); N.Add(n); U.Add(q.Z * 6 + 8); V.Add((Math.Abs(n.Y) > 0.8f ? q.X : q.Y) * 6 + 8); } mat.Add(m.Mat[i] == Lit ? Trim : m.Mat[i]); }
      }
      var o = new Mesh { P = P.ToArray(), N = N.ToArray(), U = U.ToArray(), V = V.ToArray(), I = new int[P.Count], Mat = mat.ToArray(), Out = new SkyVert[P.Count], Glow = Lit }; for (int i = 0; i < o.I.Length; i++) o.I[i] = i;
      o.Tex = new[] { grime, grime, null, null }; o.Col = new[] { new V3(0.62f, 0.58f, 0.55f), new V3(0.40f, 0.37f, 0.35f), new V3(1, 1, 1), new V3(0.05f, 0.045f, 0.04f) }; return o;
    }

    void DrawWreck(Ship p, V3 o, V3 r, V3 f)
    {
      MakeGrime(); if (hulk == null) { hulk = Hulk(0); hulkFore = Hulk(1); hulkAft = Hulk(-1); }
      float L = p.Size, slow = 0.012f * Sin(time * 0.5f + p.Roll), way = p.Roll > 3 ? 1 : -1; f.Y = 0; f = f.Norm(); r = V3.Cross(Up, f).Norm();
      // turned nose up by `pitch` and over by `roll`, with the point `at` along its length held at height y
      void Put(Mesh m, float pitch, float roll, float at, float y, float aside, float turn)
      {
        var g = f * Cos(turn) + r * Sin(turn); var rr = V3.Cross(Up, g).Norm(); var ff = g * Cos(pitch) + Up * Sin(pitch); var uu = V3.Cross(ff, rr).Norm(); var r2 = rr * Cos(roll) + uu * Sin(roll); var u2 = V3.Cross(ff, r2).Norm(); if (V3.Dot(u2, uu) < 0) u2 = u2 * -1;
        DrawMesh(m, o + f * (at * L) + r * (aside * L) + Up * (y * L) - ff * (at * L), r2, u2, ff, L, n => Light(n), 0);
      }
      if (p.Wreck == 1) { Put(hulkFore, 0.42f + slow, 0.16f * way, hulkCut, -0.045f, 0, 0.10f * way); Put(hulkAft, -0.27f - slow, -0.24f * way, hulkCut, -0.050f, 0.05f * way, -0.16f * way); }
      else if (p.Wreck == 2) Put(hulk, 0.05f + slow, 0.80f * way, 0, -0.028f, 0, 0);
      else Put(hulk, 0.72f + slow, 0.22f * way, 0, -0.03f, 0, 0);
      // bits of it afloat round about
      for (int i = 0; i < 9; i++) { float a = Hash(i, (int)(p.Roll * 99)) * 6.28f, d = L * (0.12f + 0.26f * Hash(i, 7)); var q = o + r * (Cos(a) * d * 0.6f) + f * (Sin(a) * d * 1.3f) + Up * (0.2f + 0.35f * Sin(time * 1.1f + i)); if ((q - eye).Length() > 500) continue; float s = 1.2f + 2.6f * Hash(i, 9); var x = (r * Cos(a * 3) + f * Sin(a * 3)).Norm(); Slab(q - Up * 0.5f, q + Up * (0.3f + 0.3f * s), x, V3.Cross(Up, x), s, s * 0.5f, s * 0.8f, s * 0.4f, grime, new V3(0.6f, 0.55f, 0.5f)); }
    }
    // Where it burns, as parts of its length: forward, up.
    static readonly V3[][] fires = { new[] { new V3(0, 0.02f, 0.03f), new V3(0.03f, 0.05f, -0.16f), new V3(0, 0.09f, 0.15f) }, new[] { new V3(0, 0.05f, 0.02f), new V3(0, 0.045f, -0.24f), new V3(0, 0.04f, 0.26f) }, new[] { new V3(0, 0.03f, 0.03f), new V3(0, 0.12f, 0.14f), new V3(0.02f, 0.02f, -0.05f) } };

    void DrawWreckFire(Ship p)
    {
      var o = ShipAt(p, out var f, out var r, out _); float d = (o - eye).Length(); if (d > OutView || !ras.Sees(o + Up * 60, p.Size)) return; float hz = 1 - ras.Haze(d, false), L = p.Size, near = Clamp((d - 25) / 60, 0, 1); f.Y = 0; r.Y = 0; int id = (int)(p.Roll * 100);
      // oil on the water, with a sheen of fire
      Flat(o - r * (L * 0.42f) - f * (L * 0.75f) + Up * 0.25f, o + r * (L * 0.42f) - f * (L * 0.75f) + Up * 0.25f, o + r * (L * 0.42f) + f * (L * 0.75f) + Up * 0.25f, o - r * (L * 0.42f) + f * (L * 0.75f) + Up * 0.25f, puff, new V3(0.03f, 0.03f, 0.04f), SkyRaster.Blend, 0, 0, 1, 1, 0.75f * hz);
      var at = fires[p.Wreck - 1]; for (int k = 0; k < at.Length; k++)
      {
        var q = o + r * (at[k].X * L) + Up * (at[k].Y * L) + f * (at[k].Z * L); float flick = 0.75f + 0.25f * Noise(time * 7, id + k) + 0.35f * kick;
        for (int i = 0; i < (k == 0 ? 9 : 4); i++) { float n = k == 0 ? 9 : 4, t = (time * (k == 0 ? 0.10f : 0.16f) + i / n + k * 0.13f) % 1, high = (k == 0 ? 0.95f : 0.4f) * L; Bill(q + Up * (4 + high * t) + new V3(28, 0, 14) * (t * t * (k == 0 ? 2.2f : 0.7f)) + r * (Sin(i * 2.4f + t * 3) * 3), (0.045f + 0.17f * t) * L, (0.045f + 0.15f * t) * L, puff, look.Sky * (0.07f + 0.16f * t) + new V3(0.5f, 0.17f, 0.03f) * Math.Max(0, 1 - t * 6), 0.80f * (1 - t) * Math.Min(1, t * 9) * near, false, i * 1.7f + id); }
        for (int i = 0; i < 5; i++) { float t = (time * 1.1f + i * 0.2f + k * 0.37f) % 1; Bill(q + Up * (0.075f * L * t) + r * ((Hash(i, id + k) - 0.5f) * 0.05f * L), 0.034f * L * (1.15f - t) * flick, 0.048f * L * (1.15f - t) * flick, puff, new V3(1.7f, 0.75f - 0.35f * t, 0.16f), 0.85f * (1 - t) * near, true, i + time * 0.4f); }
        Bill(q + Up * (0.03f * L), 0.17f * L * flick, 0.13f * L * flick, glow, new V3(1.3f, 0.5f, 0.12f), 0.55f * near, true);
      }
    }
  }
}
