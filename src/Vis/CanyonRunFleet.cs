using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The warships, modelled here: a three-hulled battlecruiser and a slim destroyer, faceted, lit along their edges, with twin railguns that swing round to the plane.
  // Sizes are in ship lengths: x to the right, y up from the waterline, z towards the bow.
  public sealed partial class CanyonRun
  {
    const int Armor = 0, DarkArmor = 1, Lit = 2, Trim = 3; static Mesh railTurret;

    sealed class Forge
    {
      readonly List<V3> pos = new List<V3>(); readonly List<int> mat = new List<int>();
      public void Tri(int m, V3 a, V3 b, V3 c, V3 outward) { var n = V3.Cross(b - a, c - a); if (n.Length() < 1e-10f) return; if (V3.Dot(n, outward) < 0) { var q = b; b = c; c = q; } pos.Add(a); pos.Add(b); pos.Add(c); mat.Add(m); }
      public void Quad(int m, V3 a, V3 b, V3 c, V3 d, V3 outward) { Tri(m, a, b, c, outward); Tri(m, a, c, d, outward); }
      // A block with a slanted top: a rectangle (x0..x1, z0..z1) at y0, another at y1.
      public void Block(int m, float x, float y0, float w0, float za0, float zb0, float y1, float w1, float za1, float zb1, float x1 = float.NaN)
      {
        float q = float.IsNaN(x1) ? x : x1; var mid = new V3((x + q) / 2, (y0 + y1) / 2, (za0 + zb0 + za1 + zb1) / 4); var b = new[] { new V3(x - w0, y0, za0), new V3(x + w0, y0, za0), new V3(x + w0, y0, zb0), new V3(x - w0, y0, zb0) }; var t = new[] { new V3(q - w1, y1, za1), new V3(q + w1, y1, za1), new V3(q + w1, y1, zb1), new V3(q - w1, y1, zb1) };
        for (int i = 0; i < 4; i++) { int j = (i + 1) & 3; Quad(m, b[i], b[j], t[j], t[i], (b[i] + b[j] + t[i] + t[j]) * 0.25f - mid); } Quad(m, t[0], t[1], t[2], t[3], new V3(0, y1 - y0, 0)); Quad(m, b[0], b[1], b[2], b[3], new V3(0, y0 - y1, 0));
      }
      // A hull: for each station z, half widths at the deck, the knuckle and the keel line, and the heights of deck and knuckle.
      public void Hull(float x, float[][] st, bool trim)
      {
        for (int i = 0; i + 1 < st.Length; i++) foreach (int s in new[] { -1, 1 })
          {
            V3[] R(float[] q) => new[] { new V3(x, q[4], q[0]), new V3(x + s * q[1], q[4], q[0]), new V3(x + s * q[2], q[5], q[0]), new V3(x + s * q[3], -0.035f, q[0]) }; var a = R(st[i]); var b = R(st[i + 1]); var o = new V3(s, 0.2f, 0);
            Quad(DarkArmor, a[0], a[1], b[1], b[0], new V3(0, 1, 0)); Quad(Armor, a[1], a[2], b[2], b[1], o); Quad(DarkArmor, a[2], a[3], b[3], b[2], new V3(s, -0.3f, 0)); if (trim) { var e = new V3(s * 0.0012f, 0, 0); var h = new V3(0, 0.0022f, 0); Quad(Lit, a[2] + e - h, a[2] + e + h, b[2] + e + h, b[2] + e - h, o); }
          }
        var z = st[st.Length - 1]; Quad(DarkArmor, new V3(x - z[1], z[4], z[0]), new V3(x + z[1], z[4], z[0]), new V3(x + z[2], z[5], z[0]), new V3(x - z[2], z[5], z[0]), new V3(0, 0, -1)); Quad(DarkArmor, new V3(x - z[2], z[5], z[0]), new V3(x + z[2], z[5], z[0]), new V3(x + z[3], -0.035f, z[0]), new V3(x - z[3], -0.035f, z[0]), new V3(0, 0, -1));
      }
      // A round body: for each station z, half width, half height and the height of its middle.
      public void Lathe(float[][] st, int n, float turn, Func<int, int, int> m, float x = 0)
      {
        V3 P(int i, int j) { float a = turn + j % n * 6.2832f / n; return new V3(x + Cos(a) * st[i][1], st[i][3] + Sin(a) * st[i][2], st[i][0]); }
        for (int i = 0; i + 1 < st.Length; i++) for (int j = 0; j < n; j++) { float a = turn + (j + 0.5f) * 6.2832f / n; Quad(m(i, j), P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j), new V3(Cos(a), Sin(a), 0)); }
      }
      // A round window that bulges out, in a brass rim with a cross of brass over it.
      public void Eye(V3 at, V3 to, float r, float bulge)
      {
        to = to.Norm(); var a = V3.Cross(new V3(0, 1, 0), to).Norm(); var b = V3.Cross(to, a); const int N = 10; V3 D(int i) => a * Cos(i * 0.62832f) + b * Sin(i * 0.62832f); for (int i = 0; i < N; i++) { var p = D(i); var q = D(i + 1); Quad(Lit, at + p * r, at + q * r, at + q * (r * 0.55f) + to * bulge, at + p * (r * 0.55f) + to * bulge, to); Tri(Lit, at + p * (r * 0.55f) + to * bulge, at + q * (r * 0.55f) + to * bulge, at + to * (bulge * 1.2f), to); var lip = to * (bulge * 0.75f); Quad(Trim, at + p * (r * 0.96f) + lip, at + q * (r * 0.96f) + lip, at + q * (r * 1.22f) + lip, at + p * (r * 1.22f) + lip, to); Quad(Trim, at + p * (r * 1.22f) + lip, at + q * (r * 1.22f) + lip, at + q * (r * 1.34f) - lip, at + p * (r * 1.34f) - lip, p); }
        foreach (var d in new[] { a, b }) { var w = V3.Cross(to, d) * (r * 0.08f); var o = to * (bulge * 1.4f); var e = to * (bulge * 0.8f); foreach (int s in new[] { -1, 1 }) { Quad(Trim, at + d * (s * r) - w + e, at + d * (s * r) + w + e, at + d * (s * 0.55f * r) + w + o, at + d * (s * 0.55f * r) - w + o, to); Quad(Trim, at + d * (s * 0.55f * r) - w + o, at + d * (s * 0.55f * r) + w + o, at + w + o, at - w + o, to); } }
      }
      public Mesh Done(float tile)
      {
        int n = pos.Count; var m = new Mesh { P = pos.ToArray(), N = new V3[n], U = new float[n], V = new float[n], I = new int[n], Mat = mat.ToArray(), Out = new SkyVert[n], Glow = Lit };
        for (int i = 0; i < n; i += 3) { var fn = V3.Cross(m.P[i + 1] - m.P[i], m.P[i + 2] - m.P[i]).Norm(); for (int k = i; k < i + 3; k++) { m.N[k] = fn; m.I[k] = k; var p = m.P[k]; bool deck = Math.Abs(fn.Y) > 0.8f; m.U[k] = p.Z * tile + 8; m.V[k] = (deck ? p.X : p.Y) * tile + 8; m.Min = new V3(Math.Min(m.Min.X, p.X), Math.Min(m.Min.Y, p.Y), Math.Min(m.Min.Z, p.Z)); m.Max = new V3(Math.Max(m.Max.X, p.X), Math.Max(m.Max.Y, p.Y), Math.Max(m.Max.Z, p.Z)); } }
        m.Tex = new[] { plate, panel, null, null }; m.Col = new[] { new V3(0.46f, 0.52f, 0.62f), new V3(0.24f, 0.27f, 0.33f), new V3(1, 1, 1), new V3(0.10f, 0.12f, 0.16f) }; return m;
      }
    }

    static void BuildFleet()
    {
      if (battleship != null) return;
      {
        var g = new Forge(); g.Hull(0, new[] { new[] { 0.50f, 0.001f, 0.003f, 0.002f, 0.030f, 0.012f }, new[] { 0.40f, 0.018f, 0.030f, 0.020f, 0.036f, 0.016f }, new[] { 0.24f, 0.036f, 0.050f, 0.036f, 0.037f, 0.017f }, new[] { 0f, 0.046f, 0.062f, 0.046f, 0.035f, 0.017f }, new[] { -0.30f, 0.046f, 0.062f, 0.046f, 0.034f, 0.017f }, new[] { -0.45f, 0.038f, 0.054f, 0.042f, 0.032f, 0.016f }, new[] { -0.50f, 0.034f, 0.046f, 0.038f, 0.028f, 0.015f } }, true);
        foreach (int s in new[] { -1, 1 })
        {
          g.Hull(s * 0.112f, new[] { new[] { 0.13f, 0.001f, 0.002f, 0.001f, 0.022f, 0.012f }, new[] { 0.05f, 0.007f, 0.011f, 0.008f, 0.028f, 0.014f }, new[] { -0.20f, 0.010f, 0.015f, 0.011f, 0.030f, 0.014f }, new[] { -0.38f, 0.006f, 0.010f, 0.008f, 0.026f, 0.013f } }, true);
          foreach (float z in new[] { 0.0f, -0.24f }) { var a = new V3(s * 0.045f, 0.026f, z); g.Quad(Armor, a, a + new V3(0, 0, -0.09f), new V3(s * 0.112f, 0.029f, z - 0.085f), new V3(s * 0.112f, 0.029f, z - 0.02f), new V3(0, 1, 0)); var d = new V3(0, -0.006f, 0); g.Quad(DarkArmor, a + d, a + new V3(0, -0.006f, -0.09f), new V3(s * 0.112f, 0.023f, z - 0.085f), new V3(s * 0.112f, 0.023f, z - 0.02f), new V3(0, -1, 0)); g.Quad(Lit, a, a + d, new V3(s * 0.112f, 0.023f, z - 0.02f), new V3(s * 0.112f, 0.029f, z - 0.02f), new V3(0, 0, 1)); }
          g.Block(Armor, s * 0.112f, 0.029f, 0.006f, -0.36f, -0.16f, 0.072f, 0.002f, -0.37f, -0.27f, s * 0.126f);      // fins on the outer hulls
          g.Block(DarkArmor, s * 0.024f, 0.034f, 0.010f, -0.17f, -0.03f, 0.060f, 0.006f, -0.16f, -0.05f); g.Block(Lit, s * 0.0335f, 0.041f, 0.0012f, -0.155f, -0.045f, 0.045f, 0.0012f, -0.155f, -0.045f);
        }
        // the citadel: stacked wedges, a band of windows, and a blade of a mast
        g.Block(Armor, 0, 0.034f, 0.037f, -0.13f, 0.155f, 0.066f, 0.024f, -0.10f, 0.085f); g.Block(Lit, 0, 0.066f, 0.0235f, -0.097f, 0.082f, 0.071f, 0.0215f, -0.092f, 0.072f); g.Block(Armor, 0, 0.071f, 0.026f, -0.095f, 0.080f, 0.098f, 0.013f, -0.07f, 0.030f); g.Block(DarkArmor, 0, 0.098f, 0.010f, -0.065f, 0.020f, 0.128f, 0.005f, -0.062f, -0.012f); g.Block(Armor, 0, 0.128f, 0.0035f, -0.066f, -0.014f, 0.178f, 0.001f, -0.078f, -0.058f);
        g.Block(Lit, 0, 0.134f, 0.0040f, -0.048f, -0.040f, 0.150f, 0.0030f, -0.054f, -0.048f); foreach (int s in new[] { -1, 1 }) g.Block(DarkArmor, s * 0.012f, 0.112f, 0.012f, -0.050f, -0.028f, 0.115f, 0.010f, -0.050f, -0.034f);
        for (int i = 0; i < 4; i++) g.Block(i % 2 == 0 ? Lit : DarkArmor, 0, 0.034f + i * 0.007f, 0.021f - i * 0.002f, -0.225f, -0.16f, 0.041f + i * 0.007f, 0.020f - i * 0.002f, -0.224f, -0.161f);      // the reactor
        battleship = g.Done(30); battleship.Draft = 0;
      }
      {
        var g = new Forge(); g.Hull(0, new[] { new[] { 0.50f, 0.001f, 0.002f, 0.003f, 0.018f, 0.004f }, new[] { 0.36f, 0.014f, 0.026f, 0.020f, 0.036f, 0.014f }, new[] { 0.12f, 0.026f, 0.044f, 0.034f, 0.038f, 0.016f }, new[] { -0.25f, 0.028f, 0.048f, 0.038f, 0.036f, 0.016f }, new[] { -0.50f, 0.024f, 0.042f, 0.034f, 0.030f, 0.014f } }, true);
        g.Block(Armor, 0, 0.036f, 0.027f, -0.17f, 0.14f, 0.074f, 0.014f, -0.13f, 0.055f); g.Block(Lit, 0, 0.074f, 0.0138f, -0.125f, 0.052f, 0.078f, 0.0124f, -0.121f, 0.045f); g.Block(Armor, 0, 0.078f, 0.016f, -0.120f, 0.050f, 0.110f, 0.005f, -0.098f, -0.005f); g.Block(DarkArmor, 0, 0.110f, 0.003f, -0.092f, -0.040f, 0.160f, 0.001f, -0.110f, -0.090f);
        foreach (int s in new[] { -1, 1 }) { g.Block(Armor, s * 0.034f, 0.030f, 0.004f, -0.44f, -0.26f, 0.082f, 0.001f, -0.45f, -0.37f, s * 0.052f); g.Block(Lit, s * 0.016f, 0.0365f, 0.0015f, 0.17f, 0.34f, 0.039f, 0.001f, 0.17f, 0.33f, s * 0.011f); }
        destroyer = g.Done(24); destroyer.Draft = 0;
      }
      {
        // a turret, its rails along z; one unit is its length over all
        var g = new Forge(); g.Block(DarkArmor, 0, -0.06f, 0.21f, -0.32f, 0.16f, 0, 0.21f, -0.32f, 0.16f); g.Block(Armor, 0, 0, 0.20f, -0.33f, 0.22f, 0.17f, 0.10f, -0.26f, 0.02f); g.Block(Lit, 0, 0.06f, 0.182f, -0.29f, -0.08f, 0.085f, 0.170f, -0.285f, -0.09f);
        foreach (int s in new[] { -1, 1 }) { foreach (int k in new[] { -1, 1 }) g.Block(Trim, s * 0.075f, 0.085f + k * 0.026f - 0.012f, 0.020f, 0.05f, 0.67f, 0.085f + k * 0.026f + 0.012f, 0.014f, 0.05f, 0.67f); g.Block(Lit, s * 0.075f, 0.075f, 0.008f, 0.06f, 0.64f, 0.095f, 0.008f, 0.06f, 0.64f); for (int i = 0; i < 3; i++) g.Block(Armor, s * 0.075f, 0.035f, 0.032f, 0.20f + i * 0.15f, 0.24f + i * 0.15f, 0.135f, 0.026f, 0.205f + i * 0.15f, 0.235f + i * 0.15f); }
        railTurret = g.Done(3);
      }
    }

    static readonly float[] bigGuns = { 0.33f, 0.235f, -0.30f }, bigDeck = { 0.036f, 0.037f, 0.034f }, smallGuns = { 0.20f, -0.24f }, smallDeck = { 0.037f, 0.036f };
    void DrawShip(Ship p, V3 o, V3 r, V3 u, V3 f)
    {
      var m = p.Big ? battleship : destroyer; float charge = p.Big ? Math.Min(1, p.Wait * 0.9f) : 0.6f + 0.4f * kick; var trim = Mix(p.Big ? new V3(0.35f, 0.95f, 1.35f) : new V3(1.35f, 0.42f, 0.30f), look.Lamp2, 0.25f) * (0.45f + 0.75f * kick + 0.35f * Band((int)(p.Roll * 5) % 20)); glowPaint = trim; DrawMesh(m, o, r, u, f, p.Size, n => Light(n) * 1.05f, 0);
      var at = p.Big ? bigGuns : smallGuns; for (int i = 0; i < at.Length; i++)
      {
        var q = o + f * (at[i] * p.Size) + u * ((p.Big ? bigDeck[i] + 0.004f : smallDeck[i] + 0.002f) * p.Size); if (!ras.Sees(q, 25)) continue; var to = pos + Up * 25 + Fwd(heading) * 40 - q; to.Y = Clamp(to.Y / Math.Max(1, to.Length()), 0.05f, 0.45f) * to.Length(); to = to - u * Math.Min(0, V3.Dot(to, u)); var gf = to.Norm(); var gr = V3.Cross(u, gf).Norm(); var gu = V3.Cross(gf, gr); float recoil = p.Big && p.Wait < 0.35f ? (0.35f - p.Wait) * 0.10f * p.Size * 0.12f : 0;
        glowPaint = trim * (0.5f + charge); DrawMesh(railTurret, q - gf * recoil, gr, gu, gf, p.Size * (p.Big ? 0.125f : 0.085f), n => Light(n) * 1.05f, 0);
      }
    }
    V3 glowPaint;
  }
}
