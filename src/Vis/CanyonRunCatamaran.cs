using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The great carrier: two knife-bowed hulls with a deck between them, high enough to fly under. It has been in the fight: holed, listing, on fire.
  public sealed partial class CanyonRun
  {
    const float CarrierA = 1470, CarrierB = 1880, CatIn = 36, CatUnder = 30, CatDeck = 47, CatBow = 75; static Mesh catamaran;
    const int Burnt = 4, Inner = 5; static readonly V3[] catFires = { new V3(-3, 44, -14), new V3(57, 44, -78), new V3(-52, 45, 96), new V3(17, 42, 104), new V3(-41, 20, 28) };
    static bool Holed(int col, int row) => row == 3 && (col == 2 || col == 3) || row == 2 && col == 2 || row == 6 && col == 4 || row == 7 && (col == 4 || col == 5) || row == 5 && col == 0;
    static bool Gash(int side, int k) => side < 0 && (k == 6 || k == 7) || side > 0 && k == 4;

    void BuildCatamaran()
    {
      if (catamaran != null) return; MakeGrime(); var g = new Forge(); var y1 = new V3(0, 1, 0);
      // the hulls: where, inner and outer side, top
      float[][] st = { new[] { -280f, 56, 57.5f, 17 }, new[] { -245f, 50.5f, 63, 24 }, new[] { -205f, 43, 70, 33 }, new[] { -165f, 38, 75, 43 }, new[] { -125f, CatIn, 77, CatDeck }, new[] { -85f, CatIn, 77, CatDeck }, new[] { -45f, CatIn, 77, CatDeck }, new[] { -5f, CatIn, 77, CatDeck }, new[] { 35f, CatIn, 77, CatDeck }, new[] { 75f, CatIn, 77, CatDeck }, new[] { 115f, CatIn, 77, CatDeck }, new[] { 160f, CatIn, 77, CatDeck }, new[] { 205f, CatIn + 3, 72, CatDeck - 5 } };
      foreach (int s in new[] { -1, 1 })
      {
        V3[] R(float[] q) { float w = q[2] - q[1], k = Math.Min(1, w / 30); return new[] { new V3(s * (q[1] + 0.22f * w), -9, q[0]), new V3(s * q[1], 10 * k + 1, q[0]), new V3(s * (q[1] + 0.10f * w), q[3], q[0]), new V3(s * (q[2] - 0.16f * w), q[3], q[0]), new V3(s * q[2], 17 * k + 1, q[0]), new V3(s * (q[2] - 0.26f * w), -9, q[0]) }; }
        for (int i = 0; i + 1 < st.Length; i++)
        {
          var a = R(st[i]); var b = R(st[i + 1]); var inn = new V3(-s, 0, -0.2f); var outw = new V3(s, 0.1f, -0.2f); g.Quad(Inner, a[0], a[1], b[1], b[0], inn); g.Quad(Armor, a[2], a[3], b[3], b[2], y1); g.Quad(Armor, a[3], a[4], b[4], b[3], outw); g.Quad(DarkArmor, a[4], a[5], b[5], b[4], outw);
          if (!Gash(s, i)) g.Quad(i < 4 ? Armor : Inner, a[1], a[2], b[2], b[1], inn);
          else
          {
            // torn open: burnt decks inside, plates bent out along the edges
            var o = new V3(s * 15, 0, 0); g.Quad(Burnt, a[1] + o, a[2] + o, b[2] + o, b[1] + o, inn); g.Quad(Burnt, a[1], a[1] + o, b[1] + o, b[1], y1); foreach (var e in new[] { a, b }) g.Quad(Burnt, e[1], e[2], e[2] + o, e[1] + o, new V3(0, 0, 1)); for (int k = 1; k < 3; k++) { var m0 = a[1] + (a[2] - a[1]) * (k / 3f); var m1 = b[1] + (b[2] - b[1]) * (k / 3f); g.Quad(Burnt, m0 + o * 0.25f, m0 + o, m1 + o, m1 + o * 0.35f, y1); }
            for (int k = 0; k < 7; k++) { float t0 = k / 7f, t1 = (k + 1) / 7f, len = 5 + 8 * Hash(i * 7 + k, s + 3); var p0 = a[2] + (b[2] - a[2]) * t0; var p1 = a[2] + (b[2] - a[2]) * t1; g.Tri(Inner, p0, p1, (p0 + p1) * 0.5f - Up * len + new V3(-s * 1.5f * Hash(k, i), 0, 0), inn); p0 = a[1] + (b[1] - a[1]) * t0; p1 = a[1] + (b[1] - a[1]) * t1; g.Tri(Inner, p0, p1, (p0 + p1) * 0.5f + Up * (len * 0.8f) + new V3(-s * 2.2f * Hash(k, i + 9), 0, 0), inn); }
          }
          if (i < 4) g.Quad(Trim, a[1] + inn * 0.25f, a[1] + inn * 0.25f + Up * 1.2f, b[1] + inn * 0.25f + Up * 1.2f, b[1] + inn * 0.25f, inn);
        }
        var tail = R(st[st.Length - 1]); g.Quad(DarkArmor, tail[0], tail[1], tail[4], tail[5], new V3(0, 0, 1)); g.Quad(Armor, tail[1], tail[2], tail[3], tail[4], new V3(0, 0, 1)); for (int k = 0; k < 2; k++) { float x = s * (48 + k * 14), y = 24; for (int j = 0; j < 12; j++) { V3 P(int q, float rr, float d) => new V3(x + Cos(q * 0.5236f) * rr, y + Sin(q * 0.5236f) * rr, 205 + d); g.Tri(Lit, new V3(x, y, 206), P(j, 4.6f, 1), P(j + 1, 4.6f, 1), new V3(0, 0, 1)); g.Quad(Trim, P(j, 4.6f, 5), P(j + 1, 4.6f, 5), P(j + 1, 6.4f, 0), P(j, 6.4f, 0), new V3(0, 0, 1)); } }
        // turrets with long rail guns on the shoulders; one of them has had it
        for (int k = 0; k < 2; k++)
        {
          float z0 = k == 0 ? -128 : 128, x = s * 58; bool dead = s < 0 && k == 0; g.Block(DarkArmor, x, 46, 11, z0 - 13, z0 + 15, 50, 10, z0 - 12, z0 + 14); g.Block(dead ? Burnt : Armor, x, 50, 9, z0 - 11, z0 + 13, 58, 5, z0 - 4, z0 + 9); foreach (int e in new[] { -1, 1 }) { float b0 = dead && e < 0 ? 22 : 46; g.Block(dead ? Burnt : DarkArmor, x + e * 3, 52.6f, 1.0f, z0 - b0, z0 - 6, 54.8f, 1.0f, z0 - b0, z0 - 6); if (!dead) g.Quad(Lit, new V3(x + e * 3 - 0.3f, 54.9f, z0 - b0), new V3(x + e * 3 + 0.3f, 54.9f, z0 - b0), new V3(x + e * 3 + 0.3f, 54.9f, z0 - 12), new V3(x + e * 3 - 0.3f, 54.9f, z0 - 12), y1); }
        }
      }
      // the deck between them: a shallow vault below, plates above, and holes right through
      const int C = 6, N = 8; float X(int c) => -38 + 76f * c / C; float Z(int r) => r == 0 ? -118 : -118 + 298f * r / N; float U(float x) => CatUnder + 4.5f * (1 - x * x / (38f * 38f));
      for (int r = 0; r < N; r++) for (int c = 0; c < C; c++)
        {
          float x0 = X(c), x1 = X(c + 1), z0 = Z(r), z1 = Z(r + 1); if (!Holed(c, r)) { g.Quad(Inner, new V3(x0, U(x0), z0), new V3(x1, U(x1), z0), new V3(x1, U(x1), z1), new V3(x0, U(x0), z1), new V3(0, -1, 0)); g.Quad(Armor, new V3(x0, CatDeck, z0), new V3(x1, CatDeck, z0), new V3(x1, CatDeck, z1), new V3(x0, CatDeck, z1), y1); continue; }
          void Side2(float ax, float az, float bx, float bz, V3 n) { g.Quad(Burnt, new V3(ax, U(ax), az), new V3(bx, U(bx), bz), new V3(bx, CatDeck, bz), new V3(ax, CatDeck, az), n); var mid = new V3((ax + bx) / 2, 0, (az + bz) / 2); for (int k = 0; k < 4; k++) { float t0 = k / 4f, t1 = (k + 1) / 4f, len = 2 + 6 * Hash(r * 9 + c * 5 + k, (int)(ax + az) & 31); V3 a = new V3(Lerp(ax, bx, t0), U(Lerp(ax, bx, t0)), Lerp(az, bz, t0)), b = new V3(Lerp(ax, bx, t1), U(Lerp(ax, bx, t1)), Lerp(az, bz, t1)); g.Tri(Inner, a, b, (a + b) * 0.5f + n * len - Up * (1.6f * Hash(k, r + c)), new V3(0, -1, 0)); a.Y = b.Y = CatDeck; g.Tri(Armor, a, b, (a + b) * 0.5f + n * (len * 0.8f) + Up * (2.5f * Hash(k, r)), y1); } }
          if (c == 0 || !Holed(c - 1, r)) Side2(x0, z0, x0, z1, new V3(1, 0, 0)); if (c == C - 1 || !Holed(c + 1, r)) Side2(x1, z0, x1, z1, new V3(-1, 0, 0)); if (r == 0 || !Holed(c, r - 1)) Side2(x0, z0, x1, z0, new V3(0, 0, 1)); if (r == N - 1 || !Holed(c, r + 1)) Side2(x0, z1, x1, z1, new V3(0, 0, -1));
          // girders left hanging across
          g.Block(Burnt, (x0 + x1) / 2 - 2, 38, 0.5f, z0, z1, 39.2f, 0.5f, z0, z1); if (r % 2 == 1) g.Block(Burnt, x0 + 3, 32.5f, 0.4f, z0 + 9, z0 + 10, 44, 0.4f, z0 + 12, z0 + 13);
        }
      g.Quad(Armor, new V3(-38, CatUnder, -118), new V3(38, CatUnder, -118), new V3(38, 39, -134), new V3(-38, 39, -134), new V3(0, -0.5f, -1)); for (int c = 0; c < C; c++) g.Tri(Inner, new V3(X(c), CatUnder, -118), new V3(X(c + 1), CatUnder, -118), new V3((X(c) + X(c + 1)) / 2, (U(X(c)) + U(X(c + 1))) / 2, -118), new V3(0, 0, -1)); g.Quad(Armor, new V3(-38, 39, -134), new V3(38, 39, -134), new V3(38, CatDeck, -118), new V3(-38, CatDeck, -118), new V3(0, 1, -1)); g.Quad(DarkArmor, new V3(-38, CatUnder, 180), new V3(38, CatUnder, 180), new V3(38, CatDeck, 180), new V3(-38, CatDeck, 180), new V3(0, 0, 1));
      for (int r = 1; r < N; r++) { float z = Z(r); for (int c = 0; c < C; c++) if (!Holed(c, r) && !Holed(c, r - 1)) { float x0 = X(c), x1 = X(c + 1); g.Quad(DarkArmor, new V3(x0, U(x0) - 1.8f, z - 1.2f), new V3(x1, U(x1) - 1.8f, z - 1.2f), new V3(x1, U(x1) - 1.8f, z + 1.2f), new V3(x0, U(x0) - 1.8f, z + 1.2f), new V3(0, -1, 0)); g.Quad(DarkArmor, new V3(x0, U(x0) - 1.8f, z - 1.2f), new V3(x1, U(x1) - 1.8f, z - 1.2f), new V3(x1, U(x1), z - 1.2f), new V3(x0, U(x0), z - 1.2f), new V3(0, 0, -1)); } }
      // a low, slanted bridge across the deck; no mast, no funnel
      g.Block(Armor, 0, CatDeck, 34, -104, -40, 56, 27, -88, -44); g.Block(DarkArmor, 0, 56, 25, -86, -46, 58.6f, 24, -83, -47); g.Block(Armor, 0, 58.6f, 24, -83, -47, 66, 13, -68, -50); g.Block(DarkArmor, 40, 66 - 19, 5, 40, 90, 56, 3, 46, 84); for (int k = 0; k < 9; k++) { float x = -22 + k * 5.5f; g.Quad(Lit, new V3(x - 2.1f, 56.6f, -86.2f), new V3(x + 2.1f, 56.6f, -86.2f), new V3(x + 2.1f, 58.1f, -84.2f), new V3(x - 2.1f, 58.1f, -84.2f), new V3(0, 0.3f, -1)); }
      catamaran = g.Done(1 / 17f); catamaran.Tex = new[] { plate, plate, null, null, grime, panel }; catamaran.Col = new[] { new V3(0.50f, 0.54f, 0.60f), new V3(0.27f, 0.29f, 0.34f), new V3(1, 1, 1), new V3(0.95f, 0.60f, 0.12f), new V3(0.17f, 0.13f, 0.11f), new V3(0.40f, 0.43f, 0.49f) };
    }

    // It leans to one side and is down by the stern.
    void CatFrame(Zone z, out V3 o, out V3 r, out V3 u, out V3 f)
    {
      Pose(z.Carrier + (CarrierB - CarrierA) / 2, out o, out float h); o.Y = 0.4f * Sin(time * 0.5f); var r0 = Side(h); var f0 = Fwd(h); float roll = 0.042f + 0.006f * Sin(time * 0.4f), pitch = -0.010f; f = (f0 + Up * pitch).Norm(); r = (r0 + Up * roll).Norm(); r = (r - f * V3.Dot(r, f)).Norm(); u = V3.Cross(f, r).Norm();
    }
    void DrawCarrier(Zone z)
    {
      double mid = z.Carrier + (CarrierB - CarrierA) / 2; if (mid + 215 < camS || mid - 290 > camS + OutView) return; BuildCatamaran(); CatFrame(z, out var o, out var r, out var u, out var f); if (!ras.Sees(o, 300)) return; V3 P(float x, float y, float d) => o + r * x + u * y + f * d; const int G = SkyRaster.TwoSided | SkyRaster.Glowing;
      glowPaint = new V3(0.45f, 1.05f, 1.45f) * (0.55f + 0.8f * kick); DrawMesh(catamaran, o, r, u, f, 1, n => Light(n), 0);
      // under the deck: the music along both hulls, and lamps overhead that no longer all work
      for (int i = 0; i < 26; i++)
      {
        float d = -118 + i * 12, ago = Math.Max(0, (float)(mid + d - flown)) / 480; if (mid + d < camS - 4 || mid + d > camS + 700) continue; float lv = Band(1 + i * 7 % 18), t = Kick(ago); foreach (int s in new[] { -1, 1 })
        {
          int seg = 4 + (int)((d + 125) / 40); bool dead = Gash(s, seg) || Hash(i, s + 40) < 0.16f; if (dead) continue; float shake = Hash(i, s + 9) < 0.2f && Noise(time * 11, i) < 0.5f ? 0.15f : 1, y0 = 12.5f, h = 1.2f + 13 * lv * lv, x = CatIn - 0.5f; Flat(P(s * (x + 0.2f), y0, d), P(s * (x + 0.2f), y0, d + 5), P(s * (x + 0.2f + 0.11f * h), y0 + h, d + 5), P(s * (x + 0.2f + 0.11f * h), y0 + h, d), null, Mix(look.Lamp2, look.Lamp, i % 6 / 5f) * ((0.30f + 0.9f * lv + 0.4f * t) * shake), G);
          int row = Math.Max(0, Math.Min(7, (int)((d + 118) / 37.25f))), col = s < 0 ? 1 : 4; if (i % 2 == 0 && !Holed(col, row)) Flat(P(s * 19, CatUnder + 2.6f, d), P(s * 22, CatUnder + 2.3f, d), P(s * 22, CatUnder + 2.3f, d + 7), P(s * 19, CatUnder + 2.6f, d + 7), null, new V3(1.2f, 1.2f, 1.1f) * ((0.35f + 0.9f * t) * shake), G);
        }
      }
      // embers in the torn places
      for (int k = 0; k < catFires.Length; k++) for (int i = 0; i < 5; i++) { var q = catFires[k]; float w = 1.5f + 2.5f * Hash(k, i), a = Hash(i, k + 5) * 6.3f; var p = P(q.X + 6 * Cos(a), Math.Min(q.Y, 41) + 3 * Hash(i, k + 7) - 3, q.Z + 9 * Sin(a)); float e = 0.4f + 0.7f * Noise(time * 5 + i * 3, k); Beam(p, p + f * w, w, 0.8f, null, new V3(1.6f, 0.50f, 0.10f) * e, 12, SkyRaster.Glowing, 1, false); }
      float to = (float)(mid - flown); for (int i = 0; i < 5; i++) { float d = 20 + i * 31; if (to + d < -40 || to + d > 420) continue; var face = (f + r * 0.6f).Norm(); face = (face - u * V3.Dot(face, u)).Norm(); bool wreck = i == 2; var up = wreck ? (u + r * 0.7f).Norm() : u; var side = V3.Cross(up, face).Norm(); DrawMesh(game, P(-27, CatDeck + 2.6f, d), side, V3.Cross(face, side), face, 18, n => Light(n) * (wreck ? 0.35f : 1), 0); }
    }
    void CarrierSmoke(Zone z)
    {
      double mid = z.Carrier + (CarrierB - CarrierA) / 2; if (z.Carrier <= 0 || mid + 200 < camS || mid - 290 > camS + OutView) return; CatFrame(z, out var o, out var r, out var u, out var f); var pale = look.Sky * 0.75f + look.Sun * 0.25f; var soot = pale * 0.16f;
      for (int k = 0; k < catFires.Length; k++)
      {
        var q = catFires[k]; var at = o + r * q.X + u * q.Y + f * q.Z; bool low = q.Y < 30; int n = low ? 9 : 20; float tall = low ? 9 : 150;
        for (int i = n - 1; i >= 0; i--)
        {
          float t = (time * (low ? 0.30f : 0.085f) + i / (float)n) % 1, a = Hash(i, k) * 6.3f, size = low ? 2.5f + 5 * t : 6 + 34 * t; var p = at + Up * (tall * (float)Math.Pow(t, 0.85)) + r * (Sin(a + time * 0.3f) * (2 + 9 * t) + (low ? 0 : 46 * t * t)) + f * (Cos(a) * (2 + 8 * t) + (low ? 0 : 26 * t * t)); if ((p - eye).Length() < size + 5) continue; Bill(p, size, size * 0.85f, puff, Mix(soot, pale * 0.55f, t), 0.80f * Math.Min(1, t * 9) * (1 - t) * (low ? 0.6f : 1), false, a + t);
        }
        for (int i = 0; i < 6; i++) { float t = (time * (1.1f + 0.3f * Hash(i, k)) + Hash(i, k + 3)) % 1, a = Hash(i, k + 1) * 6.3f; Bill(at + r * (6 * Cos(a)) + f * (8 * Sin(a)) + Up * (11 * t - 1), 4.2f * (1.1f - t), 6.5f * (1.1f - t), glow, new V3(1.7f, 0.62f, 0.14f), 0.75f * (1 - t) * (0.7f + 0.5f * kick), true); } Bill(at, 20, 15, glow, new V3(1.4f, 0.45f, 0.10f), 0.35f + 0.25f * Noise(time * 7, k), true);
      }
      // sparks raining through the holes
      foreach (var h in new[] { new V3(-4, 32, -14), new V3(20, 31, 130) }) for (int i = 0; i < 16; i++) { float t = (time * 0.75f + i / 16f + Hash(i, 2) * 0.05f) % 1, x = h.X + 20 * (Hash(i, 5) - 0.5f), d = h.Z + 26 * (Hash(i, 6) - 0.5f), y = h.Y - 32 * t * t; if (y < 1) continue; var p = o + r * x + u * y + f * d; if (V3.Dot(p - eye, f) < 6) continue; Streak(p, p + Up * (0.5f + 2.2f * t), 0.10f, new V3(1.8f, 1.0f, 0.35f), 0.9f * (1 - t * 0.6f), 0); }
    }
  }
}
