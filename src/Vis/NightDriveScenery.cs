using System;
using System.Collections.Generic;
using System.Text;

namespace RetroVis
{
  // Night Drive set dressing for the coast and vaporwave stages: lighthouses, surf, ships on the
  // horizon, gulls, a breaching whale, sea stacks and arches, cliff galleries, lightning; and for
  // vaporwave a giant marble bust, a sliced sun and katakana billboards.
  public sealed partial class NightDrive
  {
    static readonly bool manyWhales = Environment.GetEnvironmentVariable("ND_WHALE") == "1";   // test hooks
    static readonly bool stormTest = Environment.GetEnvironmentVariable("ND_STORM") == "1";

    bool CoastHere(long i) => SceneryBiome(i) == Coast && !InTunnel(i);

    // Called once a frame before drawing.
    void UpdateScenery(float dt, AudioData a)
    {
      lighthouseAngle += dt * (0.25f + 5.5f * kick + 1.2f * energy);        // the beam swings faster on the beat, slower in quiet parts
      litHouses.Clear();

      UpdateGulls(dt);
      UpdateWhale(dt, a);
      UpdateStorm(dt, a);
      UpdateBoats(dt);
    }

    // ================= coast extras, per road segment =================

    // Cliff galleries: short stretches where the road runs under a rock roof, open to the sea through pillars.
    bool InGallery(long i)
    {
      long m = i % TunnelEvery;
      long z = Zone(i);
      uint h = Hash((uint)z * 2654435761u + 77u);
      if ((h & 1) != 0 && m >= 120 && m < 150) return true;
      if ((h & 2) != 0 && m >= 520 && m < 548) return true;
      return false;
    }

    void CoastExtras(long i, V3 pa, V3 pb, V3 ra, V3 rb, V3 f, float k1)
    {
      int ss = -CliffSide(i);
      bool gal = InGallery(i);
      if (gal) GallerySegment(i, pa, pb, ra, rb, k1);
      Surf(i, pa, pb, ra, rb, ss, k1);
      CoastLandmarks(i, pa, ra, f, k1);
    }

    // Lighthouses, arches and sea stacks: big, so they show through the haze from twice as far.
    void CoastLandmarks(long i, V3 pa, V3 ra, V3 f, float k1)
    {
      if (InGallery(i) || NearTunnel(i)) return;
      bool lh = i % 260 == 130, arch = i % 300 == 210, stack = i % 23 == 11 && Hash((uint)i * 977u) % 3 == 0;
      if (!lh && !arch && !stack) return;
      int ss = -CliffSide(i);
      float fs = r3.FogStart, fe = r3.FogEnd; r3.FogStart = ViewDist * 0.6f; r3.FogEnd = ViewDist * 2.2f;
      try
      {
        if (lh) Lighthouse(i, pa, ra, f, ss, k1);
        else if (arch) SeaArch(i, pa, ra, f, ss);
        else SeaStack(i, pa, ra, ss);
      }
      finally { r3.FogStart = fs; r3.FogEnd = fe; }
    }

    int RockColor(int k = 220) => Preset == 1 ? 0 : Surface.Scale(Preset == 2 ? Surface.Rgb(130, 85, 95) : Surface.Rgb(78, 58, 104), k);

    void GallerySegment(long i, V3 pa, V3 pb, V3 ra, V3 rb, float k1)
    {
      int cs = CliffSide(i), ss = -cs;
      const float H = 6.4f, T = 1.2f;
      int rock = RockColor(190), edge = Preset == 1 ? Neon(0.75f) : Neon(0.75f, 0.35f);
      // the roof: from inside the cliff across to the sea-side edge
      V3 a0 = pa + ra * (cs * (k1 + 3f)) + Up * H, a1 = pa + ra * (ss * (k1 + 0.8f)) + Up * H;
      V3 b0 = pb + rb * (cs * (k1 + 3f)) + Up * H, b1 = pb + rb * (ss * (k1 + 0.8f)) + Up * H;
      Quad(a0, a1, b1, b0, Surface.Scale(rock, 150), 0, true);                       // underside
      Quad(a0 + Up * T, a1 + Up * T, b1 + Up * T, b0 + Up * T, rock, 0, true);       // top
      Quad(a1, a1 + Up * T, b1 + Up * T, b1, rock, 0, true);                        // sea-side lintel face
      r3.Line(a1, b1, edge);
      // inner wall on the cliff side
      V3 w0 = pa + ra * (cs * (k1 + 0.6f)), w1 = pb + rb * (cs * (k1 + 0.6f));
      Quad(w0, w0 + Up * H, w1 + Up * H, w1, Surface.Scale(rock, 170), 0, true);
      // pillars between the window openings to the sea
      if (i % 3 == 0)
      {
        var f = (pb - pa).Norm();
        Box6(pa + ra * (ss * (k1 + 0.6f)), ra, f, 0.35f, 0.5f, H, rock, edge);
      }
    }

    // Foam where the sea meets the foot of the drop, bursting up in spray on the bass.
    // How high the swell stands at a spot on the shore, 0..1: crests roll along the coast all the time, music or not.
    float Swell(long i)
    {
      double s = i * Step; float w = 0.5f + 0.5f * (float)Math.Sin(s * 2 * Math.PI / 44 - cityTime * 2.6 + 0.8 * Math.Sin(s / 97));
      return (0.14f + 0.86f * w * w) * (0.8f + 0.2f * (float)Math.Sin(s / 31 + cityTime * 0.5));
    }

    void Surf(long i, V3 pa, V3 pb, V3 ra, V3 rb, int ss, float k1)
    {
      V3 da = pa + ra * (ss * (k1 + 4)), db = pb + rb * (ss * (k1 + 4));
      da = new V3(da.X, SeaY + 0.06f, da.Z); db = new V3(db.X, SeaY + 0.06f, db.Z);
      uint h = Hash((uint)i * 131u + 7u);
      float swell = Swell(i), wob = 1f + 0.5f * Hash01(h) + 2.4f * swell;
      int foam = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(255, 230, 215) : Surface.Rgb(200, 215, 255);
      int fe = Preset == 1 ? Neon(0.5f) : 0;
      Quad(da, da + ra * (ss * wob), db + rb * (ss * wob), db, Surface.Scale(foam, 170), fe, false, true);
      // Spray where the swell breaks: it rises and falls as each crest rolls past, and the bass throws it higher.
      // Every spot keeps its own size, number of pieces and direction.
      float bass = Clamp(kick * 0.9f + 0.5f * smooth[0] + 0.3f * smooth[1], 0, 1.6f);
      float lift = swell * (0.55f + 0.95f * bass) + 0.12f * bass;
      if ((i & 1) != 0 || lift < 0.05f) return;
      var f = (pb - pa).Norm();
      float size = 0.7f + 0.4f * Hash01(h ^ 0xABCDu);
      float hgt = (pa.Y - SeaY + 3.5f) * Math.Min(1.3f, lift) * size;    // enough bass clears the road edge
      float close = (da - camPosW).Length(); hgt *= Clamp((close - 9) / 22, 0.2f, 1);   // never a wall of water right in front of the camera
      int pieces = 2 + (int)(Hash01(h ^ 0x5A5Au) * 3.99f);                       // 2..5
      float dir = (Hash01(h ^ 0x1234u) - 0.5f) * 0.9f;                           // leans up or down the road
      float toRoad = 0.15f + 0.35f * Hash01(h ^ 0x9E37u);
      var root = da + ra * (ss * (0.5f + wob * 0.5f));
      V3 shore = ra * -ss;
      int bright = Surface.Scale(foam, (int)(150 + 80 * Math.Min(1f, lift))), dim = Surface.Scale(foam, 140);
      for (int k = 0; k < pieces; k++)
      {
        float len = hgt * (k == 0 ? 1f : 0.4f + 0.4f * Hash01(h ^ (uint)(k * 7919)));
        float u = k == 0 ? 0 : ((k & 1) == 0 ? 1 : -1) * ((k + 1) / 2);          // tallest in the middle, others either side
        float an = dir + u * 0.22f;
        Spike(root + f * (u * 0.5f), f, (k == 0 ? 0.9f : 0.5f) + 0.1f * len,
              Up * (len * (float)Math.Cos(an)) + f * (len * (float)Math.Sin(an)) + shore * (toRoad * len), k == 0 ? bright : dim, fe);
      }
    }

    void Spike(V3 root, V3 f, float halfW, V3 rise, int color, int edge)
    {
      q[0] = root - f * halfW; q[1] = root + rise; q[2] = root + f * halfW;
      r3.Poly(q, 3, color, edge, false, true);
    }

    // Droplets thrown off the top; they fly on and fall as the beat dies away.
    // ---- lighthouse on a rock just off the road, its beam sweeping across road and sea ----
    float lighthouseAngle;
    readonly List<V3> litHouses = new List<V3>();

    void Lighthouse(long i, V3 pa, V3 ra, V3 f, int ss, float k1)
    {
      bool outline = Preset == 1;
      var basePos = pa + ra * (ss * (k1 + 15));
      var foot = new V3(basePos.X, SeaY, basePos.Z);
      // rock it stands on
      Box6(foot, ra, f, 6f, 6f, pa.Y - SeaY + 1.2f, RockColor(200), outline ? Neon(0.75f) : 0);
      var b = new V3(basePos.X, pa.Y + 1.2f, basePos.Z);
      const int N = 8; const float Ht = 19f;
      int white = outline ? 0 : Preset == 2 ? Surface.Rgb(240, 225, 220) : Surface.Rgb(220, 220, 235);
      int red = outline ? 0 : Surface.Rgb(200, 40, 60);
      int edge = outline ? Neon(0.0f) : 0;
      for (int band = 0; band < 5; band++)
      {
        float y0 = Ht * band / 5f, y1 = Ht * (band + 1) / 5f;
        float r0 = 2.4f - 1.0f * band / 5f, r1 = 2.4f - 1.0f * (band + 1) / 5f;
        for (int k = 0; k < N; k++)
        {
          double a0 = k * Math.PI * 2 / N, a1 = (k + 1) * Math.PI * 2 / N;
          V3 d0 = new V3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)), d1 = new V3((float)Math.Cos(a1), 0, (float)Math.Sin(a1));
          Quad(b + d0 * r0 + Up * y0, b + d1 * r0 + Up * y0, b + d1 * r1 + Up * y1, b + d0 * r1 + Up * y1, (band & 1) == 0 ? white : red, edge, true);
        }
      }
      // gallery, lantern room and cap
      var top = b + Up * Ht;
      Box6(top, ra, f, 1.9f, 1.9f, 0.3f, outline ? 0 : Surface.Rgb(40, 40, 50), edge);
      var lantern = top + Up * 1.4f;
      int glow = Preset == 2 ? Surface.Rgb(255, 230, 170) : Surface.Rgb(255, 245, 200);
      Box6(top + Up * 0.3f, ra, f, 1.1f, 1.1f, 2.0f, outline ? 0 : glow, outline ? Neon(0.15f) : 0);
      var capB = top + Up * 2.3f;
      for (int k = 0; k < N; k++)
      {
        double a0 = k * Math.PI * 2 / N, a1 = (k + 1) * Math.PI * 2 / N;
        V3 d0 = new V3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)), d1 = new V3((float)Math.Cos(a1), 0, (float)Math.Sin(a1));
        q[0] = capB + d0 * 1.5f; q[1] = capB + d1 * 1.5f; q[2] = capB + Up * 1.6f;
        r3.Poly(q, 3, outline ? 0 : red, edge, true, false);
      }
      litHouses.Add(lantern);
      // two opposite beams
      for (int k = 0; k < 2; k++)
      {
        float az = lighthouseAngle + k * (float)Math.PI;
        var dir = new V3((float)Math.Sin(az), -0.035f, (float)Math.Cos(az));
        var side = new V3((float)Math.Cos(az), 0, -(float)Math.Sin(az));
        // the beam dims away as it swings towards the car, so it never washes over the picture
        var toCam = camPosW - lantern; toCam.Y = 0;
        float shy = 1 - Smooth01((V3.Dot(toCam.Norm(), new V3(dir.X, 0, dir.Z)) - 0.55f) / 0.35f);
        if (shy < 0.02f) continue;
        const float Len = 150f;
        V3 end = lantern + dir * Len, e1 = end + side * 14f, e2 = end - side * 14f;
        int bc = Preset == 1 ? Neon(0.15f, 0.8f) : Surface.Scale(glow, 120);
        bc = Surface.Scale(bc, (int)(256 * shy));
        if (Preset != 1)
        {
          const int Pieces = 16;
          for (int pi = 0; pi < Pieces; pi++)
          {
            float t0 = pi / (float)Pieces, t1 = (pi + 1) / (float)Pieces;
            V3 c0 = lantern + (end - lantern) * t0, c1 = lantern + (end - lantern) * t1;
            V3 l0 = c0 + side * (14f * t0), r0 = c0 - side * (14f * t0), l1 = c1 + side * (14f * t1), r1 = c1 - side * (14f * t1);
            if (!r3.Project(l0, out float ax, out float ay, out float az0) || !r3.Project(r0, out float bx, out float by, out float bz) ||
                !r3.Project(l1, out float cx, out float cy, out float cz) || !r3.Project(r1, out float dx, out float dy, out float dz)) continue;
            if (Math.Min(Math.Min(az0, bz), Math.Min(cz, dz)) < 1f) continue;
            float iz = 4f / (az0 + bz + cz + dz);
            float near = ((c0 + c1) * 0.5f - camPosW).Length();
            float al = 0.3f * (1 - 0.6f * t1) * shy * Clamp((near - 28) / 40f, 0, 1);   // and nothing close overhead
            if (al < 0.01f) continue;
            r3.DitherTriangle(ax, ay, cx, cy, dx, dy, iz, glow, al);
            r3.DitherTriangle(ax, ay, dx, dy, bx, by, iz, glow, al);
          }
        }
        for (int l = -2; l <= 2; l++)
          r3.Line(lantern, end + side * (l * 5f), Surface.Scale(bc, 255 - Math.Abs(l) * 70));
      }
      if (r3.ProjectVisible(lantern, out float hx, out float hy)) r3Surface.Glow(hx, hy, Dot * (12 + 10 * kick), Surface.Scale(glow, 150));
    }

    // ---- sea stacks and a rock arch standing out in the water ----
    void SeaStack(long i, V3 pa, V3 ra, int ss)
    {
      uint h = Hash((uint)i * 31337u);
      float dist = 40 + 80 * Hash01(h), rad = 3 + 4 * Hash01(h ^ 0x55u), hgt = 8 + 18 * Hash01(h ^ 0x99u);
      var c = pa + ra * (ss * dist); c = new V3(c.X, SeaY - 0.5f, c.Z);
      Column(c, rad, hgt, 5, h);
    }

    void SeaArch(long i, V3 pa, V3 ra, V3 f, int ss)
    {
      uint h = Hash((uint)i * 7919u);
      var c = pa + ra * (ss * (70 + 30 * Hash01(h))); c = new V3(c.X, SeaY - 0.5f, c.Z);
      const float Gap = 14f, Hgt = 24f;
      Column(c - f * Gap, 5.5f, Hgt, 6, h);
      Column(c + f * Gap, 5.5f, Hgt, 6, h ^ 0xF00Du);
      // the span over the top, thicker at the ends
      int rock = RockColor(215), edge = Preset == 1 ? Neon(0.75f) : Neon(0.75f, 0.3f);
      Box6(c + Up * (Hgt - 5f), ra, f, 4.5f, Gap + 4.5f, 6.5f, rock, edge);
      Box6(c + Up * (Hgt + 1.5f), ra, f, 3.5f, Gap - 3f, 2.5f, RockColor(230), 0);
    }

    // A rough rock column: an irregular prism, narrowing towards the top.
    void Column(V3 c, float rad, float hgt, int sides, uint h)
    {
      int rock = RockColor(215), edge = Preset == 1 ? Neon(0.75f) : Neon(0.75f, 0.3f);
      const int Tiers = 3;
      for (int t = 0; t < Tiers; t++)
      {
        float y0 = hgt * t / Tiers, y1 = hgt * (t + 1) / Tiers;
        float r0 = rad * (1 - 0.35f * t / Tiers), r1 = rad * (1 - 0.35f * (t + 1) / Tiers);
        for (int k = 0; k < sides; k++)
        {
          double a0 = k * Math.PI * 2 / sides + Hash01(h + (uint)k) * 0.5, a1 = (k + 1) * Math.PI * 2 / sides + Hash01(h + (uint)(k + 1) % (uint)sides) * 0.5;
          float j0 = 0.8f + 0.4f * Hash01(h * 3u + (uint)(k * 7 + t)), j1 = 0.8f + 0.4f * Hash01(h * 3u + (uint)(((k + 1) % sides) * 7 + t));
          float j0b = 0.8f + 0.4f * Hash01(h * 3u + (uint)(k * 7 + t + 1)), j1b = 0.8f + 0.4f * Hash01(h * 3u + (uint)(((k + 1) % sides) * 7 + t + 1));
          V3 d0 = new V3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)), d1 = new V3((float)Math.Cos(a1), 0, (float)Math.Sin(a1));
          Quad(c + d0 * (r0 * j0) + Up * y0, c + d1 * (r0 * j1) + Up * y0, c + d1 * (r1 * j1b) + Up * y1, c + d0 * (r1 * j0b) + Up * y1, rock, t == 0 ? 0 : edge, true);
        }
      }
      // flat-ish top
      var topC = c + Up * hgt;
      for (int k = 0; k < sides; k++)
      {
        double a0 = k * Math.PI * 2 / sides + Hash01(h + (uint)k) * 0.5, a1 = (k + 1) * Math.PI * 2 / sides + Hash01(h + (uint)(k + 1) % (uint)sides) * 0.5;
        float r1 = rad * 0.65f;
        float j0b = 0.8f + 0.4f * Hash01(h * 3u + (uint)(k * 7 + Tiers)), j1b = 0.8f + 0.4f * Hash01(h * 3u + (uint)(((k + 1) % sides) * 7 + Tiers));
        q[0] = topC + new V3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)) * (r1 * j0b); q[1] = topC + new V3((float)Math.Cos(a1), 0, (float)Math.Sin(a1)) * (r1 * j1b); q[2] = topC + Up * 0.8f;
        r3.Poly(q, 3, RockColor(240), 0, true, false);
      }
    }

    // ================= gulls flying along the road ahead, scattering as the car catches them up =================
    sealed class Gull { public V3 P, V; public float Flap, Age, Size, Bob, Side, Alt, Speed, Shy; public double S; public bool Scattered; }
    readonly List<Gull> gulls = new List<Gull>();
    float gullTimer = 3f;
    static readonly bool manyGulls = Environment.GetEnvironmentVariable("ND_GULLS") == "1";   // test hook

    void UpdateGulls(float dt)
    {
      gullTimer -= dt;
      if (gullTimer <= 0)
      {
        gullTimer = manyGulls ? 1.5f : 6f + 6f * (float)rnd.NextDouble();
        double at = carS + 90 + rnd.NextDouble() * 50;
        long si = (long)(at / Step);
        if (CoastHere(si) && !InGallery(si) && gulls.Count < 24)
        {
          int n = 4 + rnd.Next(5);
          float speed = 13f + 4f * (float)rnd.NextDouble();                     // well under the car's pace
          int sea = -CliffSide(si);                                             // in the open air beside the road, never over it
          for (int k = 0; k < n; k++)
            gulls.Add(new Gull
            {
              S = at + (rnd.NextDouble() - 0.5) * 14, Speed = speed, Side = sea * (RoadHalf + Rumble + 1.8f + 4.5f * (float)rnd.NextDouble()), Alt = 2.2f + 2.4f * (float)rnd.NextDouble(),
              Shy = 42 + 22 * (float)rnd.NextDouble(),                            // each bird bolts at its own distance
              Flap = (float)rnd.NextDouble() * 6, Size = 1.05f + 0.45f * (float)rnd.NextDouble(), Bob = (float)rnd.NextDouble() * 6
            });
        }
      }
      for (int i = gulls.Count - 1; i >= 0; i--)
      {
        var g = gulls[i]; g.Age += dt;
        float ahead;
        if (!g.Scattered)
        {
          // skim low along the road, following every bend
          g.S += g.Speed * dt;
          ahead = (float)(g.S - carS);
          if (ahead < -20) { gulls.RemoveAt(i); continue; }
          Pose(g.S, out V3 p, out float hd);
          float side = g.Side + 0.8f * (float)Math.Sin(g.Age * 0.9f + g.Bob);
          var lp = p + Right(hd) * side + Up * (g.Alt + 0.25f * (float)Math.Sin(g.Age * 2.1f + g.Bob));
          g.P = new V3(lp.X + (float)originX, lp.Y, lp.Z + (float)originZ);
          g.V = Fwd(hd) * g.Speed;
          g.Flap += dt * 9;
          if (ahead < g.Shy || NearTunnel((long)(g.S / Step) + 6))
          {
            // the car is on them: burst up and apart, every bird its own way
            g.Scattered = true; g.Age = 0;
            float dir = side >= 0 ? 1 : -1;
            if (rnd.Next(4) != 0) dir = -dir;                                     // most cut across the road in front of the camera, a few go out to sea
            g.V = Fwd(hd) * (speedNow * (0.45f + 0.3f * (float)rnd.NextDouble())) + Right(hd) * (dir * (7 + 11 * (float)rnd.NextDouble())) + Up * (3 + 7 * (float)rnd.NextDouble());
          }
        }
        else
        {
          g.V = g.V + Up * (dt * 1.2f);
          g.Flap += dt * 17;
          g.P = g.P + g.V * dt;
          ahead = V3.Dot(new V3(g.P.X - (float)originX, g.P.Y, g.P.Z - (float)originZ) - carP, carF);
        }
        if (ahead < -30 || g.Age > 30) gulls.RemoveAt(i);
      }
    }

    void DrawGulls()
    {
      int white = Preset == 1 ? 0 : Surface.Rgb(235, 235, 240), grey = Preset == 1 ? 0 : Surface.Rgb(150, 150, 165);
      int edge = Preset == 1 ? Neon(0.5f) : 0, beak = Preset == 1 ? 0 : Surface.Rgb(240, 170, 40);
      foreach (var g in gulls)
      {
        var c = new V3(g.P.X - (float)originX, g.P.Y, g.P.Z - (float)originZ);
        float s = g.Size;
        V3 f = new V3(g.V.X, 0, g.V.Z).Norm();
        if (f.X == 0 && f.Z == 0) f = carF;
        var r = new V3(f.Z, 0, -f.X);
        float flap = (float)Math.Sin(g.Flap);
        V3 nose = c + f * (0.3f * s), back = c - f * (0.3f * s);
        V3 wl = c - r * (0.55f * s) + Up * (0.35f * s * flap), wr = c + r * (0.55f * s) + Up * (0.35f * s * flap);
        V3 tl = c - r * (1.0f * s) + Up * (0.6f * s * flap) - f * (0.12f * s), tr = c + r * (1.0f * s) + Up * (0.6f * s * flap) - f * (0.12f * s);
        q[0] = nose; q[1] = wl; q[2] = back; r3.Poly(q, 3, white, edge, false, false);
        q[0] = nose; q[1] = back; q[2] = wr; r3.Poly(q, 3, white, edge, false, false);
        q[0] = wl; q[1] = tl; q[2] = c - r * (0.45f * s) - f * (0.15f * s); r3.Poly(q, 3, grey, edge, false, false);
        q[0] = wr; q[1] = c + r * (0.45f * s) - f * (0.15f * s); q[2] = tr; r3.Poly(q, 3, grey, edge, false, false);
      }
    }

    // ================= a whale breaching far out, timed to a drop in the music =================
    sealed class Whale { public V3 P; public double S; public float Lat, Speed, Heading, T; public bool SplashA, SplashB; }   // P: world position on the water
    Whale whale;
    float whaleCool = manyWhales ? 1f : 10f, whaleWish;
    const float WhaleTime = 4.2f;

    void UpdateWhale(float dt, AudioData a)
    {
      whaleCool -= dt;
      whaleWish = a.Beat && energy > 0.5f && energy - energySlow > 0.18f ? 3f : whaleWish - dt;   // a drop in the music
      if (whale == null && whaleCool <= 0 && (whaleWish > 0 || manyWhales) && Biome((long)(carS / Step)) == Coast)
      {
        float sp = speedNow * 0.66f, lat = 42 + 12 * (float)rnd.NextDouble();
        double at = carS + 105, mid = at + sp * WhaleTime * 0.5;
        long i0 = (long)(carS / Step), i1 = (long)((at + sp * WhaleTime) / Step);
        bool ok = true;
        for (long i = i0; i <= i1 && ok; i += 4) if (!CoastHere(i) || InGallery(i) || NearTunnel(i)) ok = false;   // nothing to hide it
        int ss = -CliffSide((long)(mid / Step));
        if (ok)
        {
          // is the view from the car to the top of the leap clear of the cliffs?
          Pose(carS + speedNow * WhaleTime * 0.5, out V3 from, out _); Pose(mid, out V3 mp, out float mh);
          var to = mp + Right(mh) * (ss * lat);
          for (int k = 1; k < 8 && ok; k++)
          {
            var pt = from + (to - from) * (k / 8f);
            float best = float.MaxValue, side = 0;
            for (double s = carS; s < at + 200; s += 8)
            {
              Pose(s, out V3 rp, out float rh); var d = pt - rp; d.Y = 0; float dd = V3.Dot(d, d);
              if (dd < best) { best = dd; side = V3.Dot(d, Right(rh)); }
            }
            if (side * ss < -RoadHalf) ok = false;
          }
        }
        if (ok) { whale = new Whale { S = at, Lat = ss * lat, Speed = sp }; whaleCool = manyWhales ? 6f : 30f; whaleWish = 0; }
      }
      if (whale != null)
      {
        whale.T += dt; whale.S += whale.Speed * dt;
        Pose(Math.Max(whale.S, carS - 60), out V3 p, out whale.Heading);
        var wp = p + Right(whale.Heading) * whale.Lat; whale.P = World(new V3(wp.X, SeaY, wp.Z));
        float u = whale.T / WhaleTime; var f = Fwd(whale.Heading);
        if (!whale.SplashA && u > 0.08f) { whale.SplashA = true; splashes.Add(new Splash { P = whale.P, Big = 6f }); }
        if (!whale.SplashB && u > 0.82f) { whale.SplashB = true; splashes.Add(new Splash { P = whale.P + f * 4f, Big = 10f }); }
        if (whale.T > WhaleTime + 0.5f) whale = null;
      }
    }

    void DrawWhale()
    {
      if (whale == null) return;
      float u = Math.Min(1f, whale.T / WhaleTime);
      var c0 = new V3(whale.P.X - (float)originX, 0, whale.P.Z - (float)originZ);
      // shoots up nose-first, hangs, rolls onto its side and falls back
      float y = SeaY - 17f + 41f * (float)Math.Sin(Math.PI * Math.Min(1f, u * 1.05f));
      float pitch = 1.25f - 2.7f * u, roll = 1.5f * Clamp((u - 0.35f) / 0.5f, 0, 1);
      float side = whale.Heading + Math.Sign(whale.Lat) * 1.15f;                // leaps side-on to the road, so you see all of it
      var hf = Fwd(side); var hr = Right(side);
      var f = hf * (float)Math.Cos(pitch) + Up * (float)Math.Sin(pitch);
      var up0 = V3.Cross(f, hr).Norm(); if (up0.Y < 0 && Math.Abs(pitch) < 1.4f) up0 = up0 * -1;
      var r = hr * (float)Math.Cos(roll) + up0 * (float)Math.Sin(roll);
      var up = up0 * (float)Math.Cos(roll) - hr * (float)Math.Sin(roll);
      bool outline = Preset == 1;
      int body = outline ? 0 : Preset == 2 ? Surface.Rgb(120, 100, 140) : Surface.Rgb(84, 104, 168);
      int belly = outline ? 0 : Preset == 2 ? Surface.Rgb(245, 225, 230) : Surface.Rgb(215, 225, 250);
      DrawCetacean(new V3(c0.X, y, c0.Z), f, r, up, 9.5f, body, belly, Neon(0.55f, outline ? 1f : 0.45f), 2.2f);
    }

    // Shared dolphin/whale body: rings along its length, snout, flukes, dorsal fin and flippers.
    void DrawCetacean(V3 c, V3 f, V3 r, V3 up, float sc, int body, int belly, int edge, float flipLen)
    {
      for (int k = 0; k < 7; k++)
        for (int j = 0; j < 6; j++)
        {
          double an = j * Math.PI / 3;
          float rr = DolR[k] * sc;
          dolRing[k, j] = c + f * (DolT[k] * sc) + r * ((float)Math.Cos(an) * rr * 0.85f) + up * ((float)Math.Sin(an) * rr);
        }
      for (int k = 0; k < 6; k++)
        for (int j = 0; j < 6; j++)
        {
          int j2 = (j + 1) % 6;
          Quad(dolRing[k, j], dolRing[k + 1, j], dolRing[k + 1, j2], dolRing[k, j2], j >= 3 ? belly : body, edge, true);
        }
      var nose = c + f * (1.45f * sc);
      for (int j = 0; j < 6; j++) { q[0] = dolRing[6, j]; q[1] = nose; q[2] = dolRing[6, (j + 1) % 6]; r3.Poly(q, 3, body, edge, true, false); }
      var tailP = c + f * (-1.4f * sc);
      q[0] = tailP; q[1] = tailP - f * (0.35f * sc) + r * (0.5f * sc); q[2] = tailP - f * (0.2f * sc); r3.Poly(q, 3, body, edge, true, false);
      q[0] = tailP; q[1] = tailP - f * (0.2f * sc); q[2] = tailP - f * (0.35f * sc) - r * (0.5f * sc); r3.Poly(q, 3, body, edge, true, false);
      var finBase = c + f * (-0.1f * sc) + up * (0.3f * sc);
      float finH = flipLen > 1.5f ? 0.15f : 0.42f;                                // whales: a small hump of a fin
      q[0] = finBase + f * (0.3f * sc); q[1] = finBase - f * (0.35f * sc) + up * (finH * sc); q[2] = finBase - f * (0.25f * sc); r3.Poly(q, 3, body, edge, true, false);
      var flip = c + f * (0.45f * sc) - up * (0.15f * sc);
      float fl = 0.55f * flipLen;
      q[0] = flip + r * (0.25f * sc); q[1] = flip + r * (fl * sc) - f * (0.3f * flipLen * sc) - up * (0.1f * sc); q[2] = flip + r * (0.2f * sc) - f * (0.2f * sc); r3.Poly(q, 3, belly, edge, true, false);
      q[0] = flip - r * (0.25f * sc); q[1] = flip - r * (0.2f * sc) - f * (0.2f * sc); q[2] = flip - r * (fl * sc) - f * (0.3f * flipLen * sc) - up * (0.1f * sc); r3.Poly(q, 3, belly, edge, true, false);
    }

    // ================= sailboats out on the water =================
    sealed class Boat { public double X, Z, S; public float Heading, Size, Phase, Tack; }
    readonly List<Boat> boats = new List<Boat>();
    float boatTimer;

    void UpdateBoats(float dt)
    {
      boatTimer -= dt;
      if (boatTimer <= 0 && boats.Count < 7)
      {
        boatTimer = 0.5f;
        // well ahead, where the haze still hides them; the first few fill in nearer
        double at = carS + (boats.Count < 3 ? 330 : 520) + rnd.NextDouble() * 80;
        long si = (long)(at / Step);
        if (CoastHere(si))
        {
          Pose(at, out V3 p, out float hd);
          int ss = -CliffSide(si);
          var bp = p + Right(hd) * (ss * (170 + 130 * (float)rnd.NextDouble()));
          bool clear = true;                                                    // the road mustn't bend round onto it
          for (double t = at - 200; t < at + 160 && clear; t += 8)
          {
            Pose(Math.Max(t, carS), out V3 rp, out _);
            float dx = rp.X - bp.X, dz = rp.Z - bp.Z; if (dx * dx + dz * dz < 130 * 130) clear = false;
          }
          foreach (var o in boats) { double dx = o.X - bp.X - originX, dz = o.Z - bp.Z - originZ; if (dx * dx + dz * dz < 45 * 45) clear = false; }
          if (clear)
            boats.Add(new Boat { X = bp.X + originX, Z = bp.Z + originZ, S = at, Heading = hd + (rnd.Next(2) == 0 ? 0 : (float)Math.PI) + (float)(rnd.NextDouble() - 0.5) * 1.2f, Size = 1.5f + 0.7f * (float)rnd.NextDouble(), Phase = 6 * (float)rnd.NextDouble(), Tack = rnd.Next(2) == 0 ? -1 : 1 });
        }
      }
      for (int i = boats.Count - 1; i >= 0; i--)
      {
        var b = boats[i]; b.Phase += dt;
        b.X += Math.Sin(b.Heading) * 2.5 * dt; b.Z += Math.Cos(b.Heading) * 2.5 * dt;
        if (b.S < carS - 70) boats.RemoveAt(i);
      }
    }

    // A little yacht: pointed hull with a deck and cabin, mast, boom, and two sails bellied out by the wind.
    void DrawBoats()
    {
      bool outline = Preset == 1;
      int hull = outline ? 0 : Preset == 2 ? Surface.Rgb(235, 225, 225) : Surface.Rgb(205, 205, 230), stripe = outline ? 0 : Surface.Rgb(200, 40, 90);
      int deck = outline ? 0 : Preset == 2 ? Surface.Rgb(170, 120, 90) : Surface.Rgb(120, 90, 110), wood = outline ? 0 : Surface.Rgb(150, 140, 170);
      int sail = outline ? 0 : Preset == 2 ? Surface.Rgb(255, 235, 215) : Surface.Rgb(230, 225, 255), jib = outline ? 0 : Surface.Hsv(hue + 0.4f, 0.45f, 0.95f);
      int edge = outline ? Neon(0.55f, 0.9f) : 0;
      foreach (var b in boats)
      {
        float roll = b.Tack * 0.16f + 0.06f * (float)Math.Sin(b.Phase * 1.1f), pitch = 0.05f * (float)Math.Sin(b.Phase * 1.5f + 1);
        var f0 = Fwd(b.Heading); var r0 = Right(b.Heading);
        var f = f0 * (float)Math.Cos(pitch) + Up * (float)Math.Sin(pitch); var u0 = Up * (float)Math.Cos(pitch) - f0 * (float)Math.Sin(pitch);
        var r = r0 * (float)Math.Cos(roll) - u0 * (float)Math.Sin(roll); var u = u0 * (float)Math.Cos(roll) + r0 * (float)Math.Sin(roll);
        var c = new V3((float)(b.X - originX), SeaY + 0.15f * (float)Math.Sin(b.Phase * 1.3f), (float)(b.Z - originZ));
        float sc = b.Size;
        V3 P(float x, float y, float z) => c + r * (x * sc) + u * (y * sc) + f * (z * sc);
        // hull: sections from stern to bow, each with a waterline and a rail
        float[] hz = { -4f, -1.5f, 1.2f, 3.2f, 4.8f }, hw = { 1.0f, 1.45f, 1.35f, 0.75f, 0.03f }, hy = { 0.95f, 0.9f, 1.0f, 1.2f, 1.4f };
        for (int k = 0; k < 4; k++)
        {
          foreach (int s in new[] { -1, 1 })
          {
            V3 w0 = P(s * hw[k] * 0.7f, -0.3f, hz[k]), w1 = P(s * hw[k + 1] * 0.7f, -0.3f, hz[k + 1] - (k == 3 ? 0.7f : 0));
            V3 m0 = P(s * hw[k] * 0.95f, hy[k] * 0.7f, hz[k]), m1 = P(s * hw[k + 1] * 0.95f, hy[k + 1] * 0.7f, hz[k + 1] - (k == 3 ? 0.2f : 0));
            V3 t0 = P(s * hw[k], hy[k], hz[k]), t1 = P(s * hw[k + 1], hy[k + 1], hz[k + 1]);
            Quad(w0, m0, m1, w1, hull, edge); Quad(m0, t0, t1, m1, stripe, edge);
          }
          Quad(P(-hw[k], hy[k], hz[k]), P(hw[k], hy[k], hz[k]), P(hw[k + 1], hy[k + 1], hz[k + 1]), P(-hw[k + 1], hy[k + 1], hz[k + 1]), deck, edge);
        }
        Quad(P(-0.7f, -0.3f, -4f), P(0.7f, -0.3f, -4f), P(1f, 0.95f, -4f), P(-1f, 0.95f, -4f), hull, edge);
        Box6(P(0, 0.95f, -0.4f), r, f, 0.75f * sc, 1.3f * sc, 0.6f * sc, hull, edge);
        // mast and boom
        float bx = -b.Tack * 1.1f;                                              // the boom swings out to leeward
        Box6(P(0, 0.9f, 0.9f), r, f, 0.07f * sc, 0.07f * sc, 10.2f * sc, wood, edge);
        r3.Line(P(0, 2.1f, 0.8f), P(bx, 2.1f, -3.9f), outline ? edge : wood);
        // sails: strips up the mast, bellied out to leeward
        const int N = 5;
        for (int k = 0; k < N; k++)
        {
          float a0 = k / (float)N, a1 = (k + 1) / (float)N;
          V3 Main(float a, float t) => P((bx * t - b.Tack * 0.75f * (float)Math.Sin(Math.PI * t)) * (1 - a), 2.2f + 8.6f * a, 0.75f - 4.5f * t * (1 - a));
          V3 Jib(float a, float t)
          {
            // from the forestay (bow to masthead) back to a corner beside the mast
            float x = -b.Tack * (0.9f * t + 0.6f * (float)Math.Sin(Math.PI * t)) * (1 - a);
            return P(x, 1.6f + 7.6f * a, 4.6f - 3.6f * a + (-3.9f * t) * (1 - a));
          }
          for (int h = 0; h < 2; h++)
          {
            float t0 = h * 0.5f, t1 = t0 + 0.5f;
            Quad(Main(a0, t0), Main(a0, t1), Main(a1, t1), Main(a1, t0), Surface.Scale(sail, h == 0 ? 256 : 225), edge);
            Quad(Jib(a0, t0), Jib(a0, t1), Jib(a1, t1), Jib(a1, t0), Surface.Scale(jib, h == 0 ? 256 : 225), edge);
          }
        }
      }
    }

    // ================= lightning out at sea on intense passages =================
    float boltAge = 9, boltAz, stormCool;
    uint boltSeed;

    void UpdateStorm(float dt, AudioData a)
    {
      stormCool -= dt; boltAge += dt;
      long car = (long)(carS / Step);
      if (Biome(car) != Coast || InTunnel(car)) return;
      bool intense = energy > 0.62f || stormTest;
      if (a.Beat && intense && stormCool <= 0 && rnd.NextDouble() < (stormTest ? 0.9 : 0.5))
      {
        var s = At(car); int ss = -CliffSide(car);
        boltAz = s.Heading + ss * (float)(Math.PI / 2) + (float)((rnd.NextDouble() - 0.5) * 1.8);
        boltAge = 0; boltSeed = (uint)rnd.Next();
        stormCool = 1.2f + 2.5f * (float)rnd.NextDouble();
      }
    }

    void DrawBolt(Surface s)
    {
      if (boltAge > 0.35f) return;
      if (!r3.SkyPoint(boltAz, 0.42f, out float x0, out float y0) || !r3.SkyPoint(boltAz, 0, out float xe, out float ye)) return;
      float fade = 1 - boltAge / 0.35f;
      int core = Surface.Scale(Preset == 2 ? Surface.Rgb(255, 240, 220) : Surface.Rgb(225, 215, 255), (int)(256 * fade));
      int halo = Surface.Scale(Neon(0.7f, 1f), (int)(160 * fade));
      s.Glow(x0, y0, s.H * 0.18f, Surface.Scale(Surface.Rgb(120, 100, 200), (int)(110 * fade)));
      Bolt(s, x0, y0, xe, ye, boltSeed, core, halo, 0);
    }

    void Bolt(Surface s, float x0, float y0, float x1, float y1, uint seed, int core, int halo, int depth)
    {
      const int Steps = 9;
      float px = x0, py = y0;
      for (int k = 1; k <= Steps; k++)
      {
        float t = k / (float)Steps;
        float nx = x0 + (x1 - x0) * t + (k < Steps ? (Hash01(seed + (uint)k * 97u) - 0.5f) * s.H * 0.06f : 0);
        float ny = y0 + (y1 - y0) * t;
        s.Line(px - 1, py, nx - 1, ny, halo); s.Line(px + 1, py, nx + 1, ny, halo);
        s.Line(px, py, nx, ny, core);
        if (depth < 2 && Hash(seed + (uint)k * 31u) % 4 == 0)
          Bolt(s, nx, ny, nx + (Hash01(seed * 7u + (uint)k) - 0.5f) * s.H * 0.25f, ny + (y1 - y0) * 0.35f, seed * 13u + (uint)k, Surface.Scale(core, 180), Surface.Scale(halo, 150), depth + 1);
        px = nx; py = ny;
      }
    }

    // ================= vaporwave: katakana billboards with the song title =================
    Sign kanaSign;
    int kanaVersion = -1;

    void KanaBillboard(long i, V3 pa, V3 ra, V3 f, float k1)
    {
      EnsureKana();
      if (kanaSign == null) return;
      int sd = (i / 90) % 2 == 0 ? 1 : -1;
      var c = pa + ra * (sd * (k1 + 6f));
      int metal = Preset == 1 ? 0 : Surface.Rgb(40, 30, 60), o = Neon(0.85f, 0.8f);
      Box6(c - f * 1.0f, ra, f, 0.15f, 0.15f, 4f, metal, o);
      Box6(c + f * 1.0f, ra, f, 0.15f, 0.15f, 4f, metal, o);
      // tall board turned to face oncoming traffic (and so the camera)
      var side = (ra + f * (0.35f * sd)).Norm();
      V3 face = V3.Cross(side, Up).Norm() * -1;
      float hw = 2.6f, top = 4f + 13f, bot = 4f;
      c = c + ra * (sd * hw);
      V3 tl = c - side * hw + Up * top, tr = c + side * hw + Up * top, br = c + side * hw + Up * bot, bl = c - side * hw + Up * bot;
      r3.TexQuad(tl, tr, br, bl, kanaSign.Px, kanaSign.W, kanaSign.H, outlineOnly: Preset == 1);
      int frame = Neon(0.85f + 0.1f * kick, 1f);
      V3 off = face * 0.05f;
      r3.Line(tl + off, tr + off, frame); r3.Line(tr + off, br + off, frame); r3.Line(br + off, bl + off, frame); r3.Line(bl + off, tl + off, frame);
    }

    void EnsureKana()
    {
      int v; string title;
      lock (TrackInfo.Lock) { v = TrackInfo.Version; title = TrackInfo.Title; }
      if (v == kanaVersion && kanaSign != null) return;
      kanaVersion = v;
      if (string.IsNullOrWhiteSpace(title)) title = "Night Drive";
      kanaSign = MakeKanaSign(ToKatakana(title), ToFullWidth(title));
    }

    static string ToFullWidth(string s)
    {
      var sb = new StringBuilder();
      foreach (char ch in s) sb.Append(ch >= '!' && ch <= '~' ? (char)(ch - '!' + '\uFF01') : ch == ' ' ? '\u3000' : ch);
      return sb.ToString();
    }

    // Rough romaji-style transliteration of a Latin title into katakana (for the look, not accuracy).
    static readonly Dictionary<string, string> Kana = new Dictionary<string, string>
    {
      {"a","ア"},{"i","イ"},{"u","ウ"},{"e","エ"},{"o","オ"},
      {"ka","カ"},{"ki","キ"},{"ku","ク"},{"ke","ケ"},{"ko","コ"},
      {"sa","サ"},{"si","シ"},{"su","ス"},{"se","セ"},{"so","ソ"},
      {"ta","タ"},{"ti","ティ"},{"tu","トゥ"},{"te","テ"},{"to","ト"},
      {"na","ナ"},{"ni","ニ"},{"nu","ヌ"},{"ne","ネ"},{"no","ノ"},
      {"ha","ハ"},{"hi","ヒ"},{"hu","フ"},{"he","ヘ"},{"ho","ホ"},
      {"ma","マ"},{"mi","ミ"},{"mu","ム"},{"me","メ"},{"mo","モ"},
      {"ya","ヤ"},{"yi","イ"},{"yu","ユ"},{"ye","イェ"},{"yo","ヨ"},
      {"ra","ラ"},{"ri","リ"},{"ru","ル"},{"re","レ"},{"ro","ロ"},
      {"la","ラ"},{"li","リ"},{"lu","ル"},{"le","レ"},{"lo","ロ"},
      {"wa","ワ"},{"wi","ウィ"},{"wu","ウ"},{"we","ウェ"},{"wo","ウォ"},
      {"ga","ガ"},{"gi","ギ"},{"gu","グ"},{"ge","ゲ"},{"go","ゴ"},
      {"za","ザ"},{"zi","ジ"},{"zu","ズ"},{"ze","ゼ"},{"zo","ゾ"},
      {"da","ダ"},{"di","ディ"},{"du","ドゥ"},{"de","デ"},{"do","ド"},
      {"ba","バ"},{"bi","ビ"},{"bu","ブ"},{"be","ベ"},{"bo","ボ"},
      {"pa","パ"},{"pi","ピ"},{"pu","プ"},{"pe","ペ"},{"po","ポ"},
      {"fa","ファ"},{"fi","フィ"},{"fu","フ"},{"fe","フェ"},{"fo","フォ"},
      {"va","ヴァ"},{"vi","ヴィ"},{"vu","ヴ"},{"ve","ヴェ"},{"vo","ヴォ"},
      {"ja","ジャ"},{"ji","ジ"},{"ju","ジュ"},{"je","ジェ"},{"jo","ジョ"},
      {"ca","カ"},{"ci","シ"},{"cu","ク"},{"ce","セ"},{"co","コ"},
      {"qa","クア"},{"qi","キ"},{"qu","ク"},{"qe","ケ"},{"qo","コ"},
      {"xa","クサ"},{"xi","クシ"},{"xu","クス"},{"xe","クセ"},{"xo","クソ"},
      {"cha","チャ"},{"chi","チ"},{"chu","チュ"},{"che","チェ"},{"cho","チョ"},
      {"sha","シャ"},{"shi","シ"},{"shu","シュ"},{"she","シェ"},{"sho","ショ"},
      {"tha","サ"},{"thi","シ"},{"thu","ス"},{"the","ザ"},{"tho","ソ"},
      {"b","ブ"},{"c","ク"},{"d","ド"},{"f","フ"},{"g","グ"},{"h","フ"},{"j","ジ"},{"k","ク"},{"l","ル"},{"m","ム"},
      {"p","プ"},{"q","ク"},{"r","ル"},{"s","ス"},{"t","ト"},{"v","ヴ"},{"w","ウ"},{"x","クス"},{"y","イ"},{"z","ズ"},
      {"ch","チ"},{"sh","シュ"},{"th","ス"},
    };

    static bool IsVowel(char c) => c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u';

    static string ToKatakana(string title)
    {
      var sb = new StringBuilder();
      string s = title.ToLowerInvariant();
      int i = 0;
      while (i < s.Length && sb.Length < 8)
      {
        char c = s[i];
        if (c == ' ' || c == '-' || c == '_') { if (sb.Length > 0 && sb[sb.Length - 1] != '・') sb.Append('・'); i++; continue; }
        if (c >= '0' && c <= '9') { sb.Append((char)(c - '0' + '\uFF10')); i++; continue; }
        if (c < 'a' || c > 'z') { i++; continue; }
        if (IsVowel(c)) { sb.Append(Kana[c.ToString()]); i++; continue; }
        // a doubled consonant becomes a small tsu
        if (i + 1 < s.Length && s[i + 1] == c && c != 'n') { sb.Append('ッ'); i++; continue; }
        if (c == 'n' && (i + 1 >= s.Length || !IsVowel(s[i + 1]) && s[i + 1] != 'y')) { sb.Append('ン'); i++; continue; }
        string two = i + 1 < s.Length ? s.Substring(i, 2) : null;
        if (two == "ch" || two == "sh" || two == "th")
        {
          if (i + 2 < s.Length && IsVowel(s[i + 2])) { sb.Append(Kana[two + s[i + 2]]); i += 3; }
          else { sb.Append(Kana[two]); i += 2; }
          continue;
        }
        if (i + 1 < s.Length && IsVowel(s[i + 1]) && Kana.TryGetValue(two, out string syl)) { sb.Append(syl); i += 2; continue; }
        sb.Append(Kana.TryGetValue(c.ToString(), out string lone) ? lone : "");
        i++;
      }
      while (sb.Length > 0 && sb[sb.Length - 1] == '・') sb.Length--;
      return sb.Length > 0 ? sb.ToString() : "ナイト・ドライブ";
    }

    // Tall neon billboard: the katakana stacked vertically, the full-width title running up the side.
    static Sign MakeKanaSign(string kana, string full)
    {
      const int w = 160, h = 448;
      using (var bmp = new System.Drawing.Bitmap(w, h))
      using (var g = System.Drawing.Graphics.FromImage(bmp))
      {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(System.Drawing.Color.FromArgb(255, 18, 6, 40));
        using (var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 255, 70, 200), 4)) g.DrawRectangle(pen, 4, 4, w - 9, h - 9);
        using (var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 60, 230, 255), 2)) g.DrawRectangle(pen, 10, 10, w - 21, h - 21);
        int n = Math.Max(1, kana.Length);
        float cell = Math.Min(96f, (h - 36f) / n);
        using (var font = new System.Drawing.Font("Yu Gothic", cell * 0.9f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
        using (var glow = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(110, 255, 60, 190)))
        using (var ink = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 255, 235, 250)))
        {
          float y = (h - cell * n) / 2;
          var fmt = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center };
          foreach (char ch in kana)
          {
            string t = ch == 'ー' ? "|" : ch.ToString();
            var rect = new System.Drawing.RectangleF(8, y - cell * 0.08f, w - 36, cell * 1.1f);
            for (int k = 0; k < 4; k++) g.DrawString(t, font, glow, new System.Drawing.RectangleF(rect.X + (k % 2 * 2 - 1) * 3, rect.Y + (k / 2 * 2 - 1) * 3, rect.Width, rect.Height), fmt);
            g.DrawString(t, font, ink, rect, fmt);
            y += cell;
          }
        }
        // the full-width Latin title, rotated, up the right-hand edge
        string side = full.Length > 22 ? full.Substring(0, 22) : full;
        using (var font = new System.Drawing.Font("Yu Gothic", 16f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
        using (var cyan = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 80, 235, 255)))
        {
          g.TranslateTransform(w - 26, h - 18); g.RotateTransform(-90);
          g.DrawString(side, font, cyan, 0, 0);
          g.ResetTransform();
        }
        var sg = new Sign { W = w, H = h, Px = new int[w * h] };
        var d = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, sg.Px, y * w, w);
        bmp.UnlockBits(d);
        return sg;
      }
    }
  }
}
