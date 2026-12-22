using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Night Drive's city: flyover ramps, overpasses, an expressway over the road, and kei trucks in the other lane.
  public sealed partial class NightDrive
  {
    // ================= layout along one city stretch (tunnel to tunnel) =================
    static long LocalSeg(long i) => (i + TunnelEvery - TunnelStart - TunnelLen / 2) % TunnelEvery;    // 0..649 from the middle of the last tunnel
    static uint ZoneHash(long z) => Hash((uint)z * 2246822519u + 991u);
    static readonly bool alwaysRaised = Environment.GetEnvironmentVariable("ND_RAISED") == "1", manyTrucks = Environment.GetEnvironmentVariable("ND_TRUCKS") == "1";   // test hooks

    // Most city stretches lift the road onto a flyover for a while, with streets passing underneath.
    const float LiftHeight = 11f;
    // Some crossings are at road level instead: only on the straighter bits, where you can see them coming.
    static int CrossOr(long i) => i > 40 && Math.Abs(Curvature(i * Step)) < 0.75f && (manyCrossings || Hash((uint)i * 5381u + 17u) % 5 < 2) ? Crossroad : Overhead;
    bool Raised(long z) => z > 0 && BiomeOfZone(z) == City && (alwaysRaised || ZoneHash(z) % 10 < 7);
    float LiftAt(long i)
    {
      long j = LocalSeg(i);
      if (j <= 190 || j >= 390 || !Raised(Zone(i))) return 0;
      return LiftHeight * (j < 250 ? Smooth01((j - 190) / 55f) : j > 330 ? Smooth01((390 - j) / 55f) : 1);
    }

    const int Overhead = 1, SignGantry = 2, UnderStreet = 3, Crossroad = 4;
    static readonly bool manyCrossings = Environment.GetEnvironmentVariable("ND_CROSS") == "1";
    int CitySlot(long i)
    {
      switch (LocalSeg(i))
      {
        case 412: return Overhead;
        case 82: case 150: case 566: return CrossOr(i);
        case 114: case 540: return SignGantry;
        case 218: case 293: case 362: return Raised(Zone(i)) ? 0 : CrossOr(i);
        case 257: case 329: return Raised(Zone(i)) ? 0 : SignGantry;
        case 254: case 270: case 290: case 308: case 324: return Raised(Zone(i)) ? UnderStreet : 0;
        default: return 0;
      }
    }
    bool HasSkyway(long z) => ZoneHash(z) / 16 % 10 < 8;
    bool InSkyway(long i) { long j = LocalSeg(i); return j >= 425 && j < 531 && HasSkyway(Zone(i)); }

    // Anything the jets mustn't fly through at low level.
    bool CityBlocks(long i) { int s = CitySlot(i); return s == Overhead || s == SignGantry || s == Crossroad || InSkyway(i); }
    // Buildings keep clear of the decks and streets that cross here.
    bool CityClear(long i, int side)
    {
      for (long k = i - 7; k <= i + 7; k++) { int s = CitySlot(k); if (s == Crossroad || (s == Overhead || s == UnderStreet) && Math.Abs(k - i) < 5) return false; }
      if (InSkyway(i) && Math.Abs(SkywayLat(i)) > 2) return Math.Sign(SkywayLat(i)) != side;
      return true;
    }

    static void Skewed(V3 r, V3 f, float a, out V3 r2, out V3 f2)
    {
      float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
      r2 = r * c + f * s; f2 = f * c - r * s;
    }

    // ================= an expressway that swings in from one side and runs above the road =================
    float SkywayLat(long i)
    {
      long j = LocalSeg(i); uint h = ZoneHash(Zone(i));
      float inn = 1 - Smooth01((j - 425) / 28f), outt = Smooth01((j - 503) / 28f);
      return 62 * (inn * ((h & 256) != 0 ? 1 : -1) + outt * ((h & 512) != 0 ? 1 : -1));
    }

    void SkywaySegment(long i, V3 pa, V3 pb, V3 ra, V3 rb)
    {
      const float y = 8.4f, t = 1.1f, hw = 5.2f;
      float la = SkywayLat(i), lb = SkywayLat(i + 1);
      int o = Neon(0.85f, 0.9f), under = Surface.Scale(Concrete, 190);
      V3 a0 = pa + ra * (la - hw) + Up * y, a1 = pa + ra * (la + hw) + Up * y, b0 = pb + rb * (lb - hw) + Up * y, b1 = pb + rb * (lb + hw) + Up * y;
      Quad(a0, a1, b1, b0, under, 0);                                             // underside
      var wall = Up * (t + 0.9f);
      Quad(a0, b0, b0 + wall, a0 + wall, Concrete, 0); Quad(a1, b1, b1 + wall, a1 + wall, Concrete, 0);
      Quad(a0 + Up * t, a1 + Up * t, b1 + Up * t, b0 + Up * t, Concrete, 0);
      r3.Line(a0 + wall, b0 + wall, o); r3.Line(a1 + wall, b1 + wall, o); r3.Line(a0, b0, Surface.Scale(o, 130)); r3.Line(a1, b1, Surface.Scale(o, 130));
      long j = LocalSeg(i); var f = (pb - pa).Norm();
      if (j % 4 == 0 && Math.Abs(la) < 3)                                         // light strips underneath, on the beat of the music
      {
        var c = pa + ra * la + Up * (y - 0.03f); float v = 0.35f + 0.65f * Clamp(smooth[(int)(j % 16)] * 1.3f, 0, 1);
        Quad(c - ra * 1.6f - f * 0.25f, c + ra * 1.6f - f * 0.25f, c + ra * 1.6f + f * 0.25f, c - ra * 1.6f + f * 0.25f, Neon(0.1f, v), 0, false, true);
      }
      if (j % 9 == 3)
      {
        int dim = Surface.Scale(o, 140);
        if (Math.Abs(la) < 4)
        {
          // portal frame straddling the road
          float px = RoadHalf + Rumble + 1.5f;
          Box6(pa + Up * (y - 1.1f), ra, f, px + 0.7f, 0.7f, 1.1f, Concrete, dim);
          foreach (float s in new[] { -1f, 1f }) Box6(pa + ra * (s * px), ra, f, 0.65f, 0.7f, y - 1.1f, Concrete, dim);
        }
        else if (Math.Abs(la) > RoadHalf + Rumble + 2.5f) Box6(pa + ra * la - Up * 0.5f, ra, f, 1f, 1f, y + 0.5f, Concrete, dim);
      }
    }

    // ================= the road itself up on a flyover =================
    void FlyoverSegment(long i, V3 pa, V3 pb, V3 ra, V3 rb, float la, float lb, int ground)
    {
      float k1 = RoadHalf + Rumble; int o = Neon(0.75f, 0.9f), dim = Surface.Scale(o, 140);
      V3 ga = pa - Up * (la + 0.05f), gb = pb - Up * (lb + 0.05f);
      Quad(ga - ra * k1, ga + ra * k1, gb + rb * k1, gb - rb * k1, ground, 0, false);
      bool open = la > 4.2f;                                                      // low ramps are solid, higher up it stands on piers
      foreach (int s in new[] { -1, 1 })
      {
        V3 ea = pa + ra * (s * k1), eb = pb + rb * (s * k1);
        float da = open ? 1.3f : la + 0.05f, db = open ? 1.3f : lb + 0.05f;
        Quad(ea - Up * da, eb - Up * db, eb, ea, Concrete, 0);
        if (la > 0.8f)
        {
          float w0 = 0.6f * Clamp((la - 0.8f) / 1.5f, 0, 1), w1 = 0.6f * Clamp((lb - 0.8f) / 1.5f, 0, 1);   // parapet
          Quad(ea, eb, eb + Up * w1, ea + Up * w0, Preset == 1 ? 0 : Surface.Scale(Surface.Rgb(120, 112, 150), 200), 0);
          r3.Line(ea + Up * w0, eb + Up * w1, o);
          if (i % 4 == 0) r3.Line(ea, ea + Up * w0, dim);
          if (la > 2 && i % 12 == (s > 0 ? 0 : 6))                                // lamp posts, arms out over the lanes
          {
            V3 top = ea + Up * 6.2f, tip = top - ra * (s * 2f) + Up * 0.4f; int pole = Surface.Scale(o, 170);
            r3.Line(ea + Up * w0, top, pole); r3.Line(top, tip, pole);
            Quad(tip - ra * 0.5f - Fwd(0) * 0.2f, tip + ra * 0.5f - Fwd(0) * 0.2f, tip + ra * 0.5f + Fwd(0) * 0.2f, tip - ra * 0.5f + Fwd(0) * 0.2f, Surface.Rgb(255, 225, 160), 0, false, true);
            r3.LightFan(ea - ra * (s * 2.6f) + Up * 0.03f, ra, (pb - pa).Norm(), 2.6f, 4f, Surface.Rgb(80, 66, 44), 10);
          }
        }
        r3.Line(ea - Up * da, eb - Up * db, dim);
      }
      if (open)
      {
        Quad(pa - ra * k1 - Up * 1.3f, pa + ra * k1 - Up * 1.3f, pb + rb * k1 - Up * 1.3f, pb - rb * k1 - Up * 1.3f, Surface.Scale(Concrete, 190), 0);
        if (i % 9 == 0 && CitySlot(i - 1) != UnderStreet && CitySlot(i) != UnderStreet && CitySlot(i + 1) != UnderStreet)
        {
          var f = (pb - pa).Norm(); f.Y = 0;
          foreach (int s in new[] { -1, 1 }) Box6(ga + ra * (s * 4.2f), ra, f, 0.8f, 0.9f, la - 1.25f, Concrete, dim);
        }
      }
    }

    // A lit street crossing underneath, with traffic.
    void StreetBelow(long i, V3 pa, V3 r, V3 f, float lift)
    {
      var g = pa - Up * (lift - 0.06f);
      int road = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(74, 62, 78) : Surface.Rgb(38, 30, 60), edge = Neon(0.1f, 0.9f);
      const float hw = 5f;
      Quad(g - r * 90 - f * hw, g + r * 90 - f * hw, g + r * 90 + f * hw, g - r * 90 + f * hw, road, 0, false);
      r3.Line(g - r * 90 - f * hw, g + r * 90 - f * hw, edge); r3.Line(g - r * 90 + f * hw, g + r * 90 + f * hw, edge);
      for (int k = -11; k <= 11; k++) { var c = g + r * (k * 8f) + Up * 0.04f; Quad(c - r * 1.5f - f * 0.15f, c + r * 1.5f - f * 0.15f, c + r * 1.5f + f * 0.15f, c - r * 1.5f + f * 0.15f, Surface.Rgb(230, 220, 160), 0, false, true); }
      for (int k = 0; k < 8; k++)
      {
        uint h = Hash((uint)i * 31u + (uint)k * 977u); float dir = (k & 1) == 0 ? 1 : -1;
        float x = dir * ((cityTime * (9 + h % 6) + h % 180) % 180 - 90);
        var c = g + r * x + f * (dir * 2.4f);
        int body = Preset == 1 ? 0 : Surface.Hsv((h >> 8) % 100 / 100f, 0.4f, 0.55f);
        Box6(c + Up * 0.3f, r, f, 2.1f, 0.85f, 0.7f, body, Preset == 1 ? edge : 0); Box6(c + Up * 1f, r, f, 1.1f, 0.75f, 0.5f, Preset == 1 ? 0 : Surface.Rgb(20, 22, 36), Preset == 1 ? edge : 0);
        foreach (int s in new[] { -1, 1 })
        {
          var hl = c + r * (dir * 2.13f) + f * (s * 0.55f) + Up * 0.7f; var tl = c - r * (dir * 2.13f) + f * (s * 0.55f) + Up * 0.7f;
          Quad(hl - f * 0.2f, hl + f * 0.2f, hl + f * 0.2f + Up * 0.25f, hl - f * 0.2f + Up * 0.25f, Surface.Rgb(255, 250, 215), 0, false, true);
          Quad(tl - f * 0.2f, tl + f * 0.2f, tl + f * 0.2f + Up * 0.2f, tl - f * 0.2f + Up * 0.2f, Surface.Rgb(255, 30, 40), 0, false, true);
        }
        r3.LightFan(c + r * (dir * 5f) + Up * 0.03f, r, f, 4f, 1.6f, Surface.Rgb(90, 85, 60), 10);
      }
    }

    // ================= kei trucks in the other lane =================
    sealed class KeiTruck { public double S; public float Lane, Speed, Age, FlashT, Bob; public int Dir, Colour, Load; }   // Dir: 1 same way as the car, -1 oncoming
    readonly List<KeiTruck> trucks = new List<KeiTruck>();
    float truckTimer = 2f, cityTime, carPitch;
    const float TruckLane = 3.5f;

    // The car drifts to the outside of a bend, so the other lane is the inside one.
    // Traffic keeps left, so trucks in the right lane always come towards the car and trucks in the left lane always go its way.
    static float InsideLane(double s) => TruckLane * Math.Sign(Curvature(s + 8));

    void UpdateTrucks(float dt)
    {
      cityTime += dt; truckTimer -= dt;
      if (truckTimer <= 0 && trucks.Count < 2 && racers.Count == 0)
      {
        int dir = rnd.Next(5) < 3 ? -1 : 1;
        float v = dir < 0 ? -9f : 17f;
        double at = carS + ViewDist - 4, meet = at + v * (ViewDist / Math.Max(15f, speedNow - v));
        bool ok = Math.Abs(Curvature(meet + 8)) > 0.45f && Math.Sign(InsideLane(meet)) == -dir;                          // they meet the car in a bend
        for (long i = (long)(Math.Min(at, meet) / Step) - 10; i <= (long)(Math.Max(at, meet) / Step) + 10 && ok; i += 5)
          if (SceneryBiome(i) != City || NearTunnel(i)) ok = false;
        if (ok)
        {
          trucks.Add(new KeiTruck { S = at, Dir = dir, Speed = v, Lane = InsideLane(meet), Colour = rnd.Next(5), Load = rnd.Next(4), Bob = 6 * (float)rnd.NextDouble() });
          truckTimer = manyTrucks ? 1.5f : 5f + 6f * (float)rnd.NextDouble();
        }
        else truckTimer = 0.25f;
      }
      for (int i = trucks.Count - 1; i >= 0; i--)
      {
        var t = trucks[i]; t.Age += dt; t.S += t.Speed * dt;
        float ahead = (float)(t.S - carS);
        if (ahead < 135) t.FlashT += dt;
        if (ahead < -25 || ahead > ViewDist + 30) trucks.RemoveAt(i);
      }
    }

    // Where the car wants to be, moved over in good time when a truck is coming up in the other lane.
    float AvoidTrucks(float wantLat)
    {
      foreach (var t in trucks)
      {
        float ahead = (float)(t.S - carS), closing = Math.Max(10f, speedNow - t.Speed);
        if (ahead < -7 || ahead > closing * 2f) continue;
        float s = -Math.Sign(t.Lane);
        if (wantLat * s < 2.7f) wantLat = s * 2.7f;
      }
      return wantLat;
    }

    void DrawTrucks()
    {
      foreach (var t in trucks)
      {
        Pose(Math.Max(t.S, carS - 60), out V3 p, out float hd);
        Pose(Math.Max(t.S, carS - 60) + 2, out V3 p2, out _);
        float d = t.Dir; var f = (Fwd(hd) + Up * ((p2.Y - p.Y) / 2f)) * d; var r = Right(hd) * d;
        DrawKeiTruck(t, p + Right(hd) * t.Lane + Up * (0.02f * (float)Math.Sin(t.Age * 17 + t.Bob)), r, f, (float)(t.S - carS));
      }
    }

    readonly V3[] hex = new V3[6];
    static readonly int[] KeiColours = { 0xF2F2EC, 0xF2F2EC, 0xA9D4E8, 0xBFE3C4, 0xE9D9A8 };

    void DrawKeiTruck(KeiTruck t, V3 c, V3 r, V3 f, float ahead)
    {
      const float sc = 1.25f;
      bool outline = Preset == 1; int o = outline ? Neon(0.45f) : 0;
      int body = outline ? 0 : KeiColours[t.Colour], glass = outline ? 0 : Surface.Rgb(30, 36, 60), black = outline ? 0 : Surface.Rgb(16, 16, 22), grey = outline ? 0 : Surface.Rgb(120, 122, 132);
      V3 P(float x, float y, float z) => c + r * (x * sc) + Up * (y * sc) + f * (z * sc);
      void B(float x0, float x1, float y0, float y1, float z0, float z1, int col)
      {
        V3 a = P(x0, y0, z0), b = P(x1, y0, z0), e = P(x1, y0, z1), g = P(x0, y0, z1), h = Up * ((y1 - y0) * sc);
        Quad(a, b, b + h, a + h, col, o); Quad(b, e, e + h, b + h, col, o); Quad(e, g, g + h, e + h, col, o); Quad(g, a, a + h, g + h, col, o); Quad(a + h, b + h, e + h, g + h, col, o);
      }
      // chassis, wheels
      B(-0.62f, 0.62f, 0.28f, 0.5f, -1.65f, 1.55f, black);
      foreach (float wz in new[] { -1.05f, 1.0f })
        foreach (int s in new[] { -1, 1 })
          for (int side = 0; side < 2; side++)
          {
            for (int k = 0; k < 6; k++) { double a = k * Math.PI / 3 + t.S * 1.5; hex[k] = P(s * (side == 0 ? 0.74f : 0.56f), 0.28f + 0.28f * (float)Math.Sin(a), wz + 0.28f * (float)Math.Cos(a)); }
            r3.Poly(hex, 6, side == 0 ? grey : black, outline ? o : black, true, false);
          }
      // cab: flat nose, raked windscreen, side windows
      const float cb = 0.4f, cf = 1.68f;
      B(-0.72f, 0.72f, 0.45f, 1.05f, cb, cf, body);
      V3 f0 = P(-0.72f, 1.05f, cf), f1 = P(0.72f, 1.05f, cf), u0 = P(-0.66f, 1.8f, cf - 0.38f), u1 = P(0.66f, 1.8f, cf - 0.38f), k0 = P(-0.72f, 1.05f, cb), k1 = P(0.72f, 1.05f, cb), v0 = P(-0.66f, 1.8f, cb + 0.03f), v1 = P(0.66f, 1.8f, cb + 0.03f);
      Quad(f0, f1, u1, u0, body, o); Quad(k0, k1, v1, v0, body, o); Quad(f0, u0, v0, k0, body, o); Quad(f1, u1, v1, k1, body, o); Quad(u0, u1, v1, v0, body, o);
      V3 Mix(V3 a, V3 b, V3 cc, V3 dd, float x, float y, V3 n) => (a + (b - a) * x) * (1 - y) + (dd + (cc - dd) * x) * y + n * 0.02f;
      var fn = f; Quad(Mix(f0, f1, u1, u0, 0.07f, 0.1f, fn), Mix(f0, f1, u1, u0, 0.93f, 0.1f, fn), Mix(f0, f1, u1, u0, 0.93f, 0.9f, fn), Mix(f0, f1, u1, u0, 0.07f, 0.9f, fn), glass, o);
      Quad(Mix(k0, k1, v1, v0, 0.12f, 0.25f, f * -1), Mix(k0, k1, v1, v0, 0.88f, 0.25f, f * -1), Mix(k0, k1, v1, v0, 0.88f, 0.85f, f * -1), Mix(k0, k1, v1, v0, 0.12f, 0.85f, f * -1), glass, o);
      Quad(Mix(k0, f0, u0, v0, 0.18f, 0.12f, r * -1), Mix(k0, f0, u0, v0, 0.84f, 0.12f, r * -1), Mix(k0, f0, u0, v0, 0.84f, 0.86f, r * -1), Mix(k0, f0, u0, v0, 0.18f, 0.86f, r * -1), glass, o);
      Quad(Mix(k1, f1, u1, v1, 0.18f, 0.12f, r), Mix(k1, f1, u1, v1, 0.84f, 0.12f, r), Mix(k1, f1, u1, v1, 0.84f, 0.86f, r), Mix(k1, f1, u1, v1, 0.18f, 0.86f, r), glass, o);
      B(-0.7f, 0.7f, 0.36f, 0.52f, cf, cf + 0.07f, black);                        // bumper
      Quad(P(-0.2f, 0.56f, cf + 0.03f), P(0.2f, 0.56f, cf + 0.03f), P(0.2f, 0.7f, cf + 0.03f), P(-0.2f, 0.7f, cf + 0.03f), outline ? 0 : Surface.Rgb(250, 215, 60), o);   // yellow kei plate
      // drop-side bed, and something on it
      B(-0.72f, 0.72f, 0.5f, 0.62f, -1.75f, 0.34f, body);
      B(-0.72f, -0.67f, 0.62f, 0.9f, -1.75f, 0.34f, body); B(0.67f, 0.72f, 0.62f, 0.9f, -1.75f, 0.34f, body); B(-0.72f, 0.72f, 0.62f, 0.9f, -1.75f, -1.7f, body);
      if (t.Load == 1) { B(-0.55f, 0.05f, 0.62f, 1.15f, -0.6f, 0.2f, outline ? 0 : Surface.Rgb(170, 120, 70)); B(-0.4f, 0.5f, 0.62f, 1.0f, -1.55f, -0.75f, outline ? 0 : Surface.Rgb(190, 140, 85)); }
      else if (t.Load == 2) B(-0.68f, 0.68f, 0.9f, 1.75f, -1.7f, 0.3f, outline ? 0 : Surface.Rgb(60, 110, 90));                              // canvas top
      else if (t.Load == 3) for (int k = 0; k < 3; k++) B(-0.5f + k * 0.36f, -0.22f + k * 0.36f, 0.62f, 1.3f + 0.1f * k, -1.2f, -0.2f, outline ? 0 : Surface.Hsv(0.3f + 0.05f * k, 0.6f, 0.45f));   // potted trees

      // lights. Oncoming trucks high-beam the car: two quick flashes, a breath, again.
      float beam = 0.35f;
      if (t.Dir < 0 && ahead < 135) { float ph = t.FlashT % 0.95f; beam = ph < 0.13f || ph > 0.24f && ph < 0.37f || ph > 0.48f && ph < 0.66f ? 1f : 0.25f; }
      int lampC = Surface.Lerp(Surface.Rgb(190, 180, 140), Surface.Rgb(255, 255, 245), (int)(256 * beam));
      bool brake = t.Dir > 0 && ahead < 45;
      foreach (int s in new[] { -1, 1 })
      {
        var hl = P(s * 0.52f, 0.82f, cf + 0.03f);
        Quad(P(s * 0.52f - 0.13f, 0.7f, cf + 0.03f), P(s * 0.52f + 0.13f, 0.7f, cf + 0.03f), P(s * 0.52f + 0.13f, 0.94f, cf + 0.03f), P(s * 0.52f - 0.13f, 0.94f, cf + 0.03f), lampC, 0, false, true);
        Quad(P(s * 0.58f - 0.1f, 0.5f, -1.77f), P(s * 0.58f + 0.1f, 0.5f, -1.77f), P(s * 0.58f + 0.1f, 0.62f, -1.77f), P(s * 0.58f - 0.1f, 0.62f, -1.77f), Surface.Rgb(brake ? 255 : 190, 20, 30), 0, false, true);
      }
      var ahead2 = P(0, 0.04f, cf + 6f);
      r3.LightFan(ahead2, f, r, 6.5f, 2.6f, Surface.Scale(Surface.Rgb(255, 245, 200), (int)(60 + 150 * beam * beam)), 12);
      foreach (int s in new[] { -1, 1 })
      {
        if (t.Dir < 0)
        {
          if (!r3.ProjectVisible(P(s * 0.52f, 0.82f, cf + 0.12f), out float x, out float y) || !r3.Project(P(s * 0.52f, 0.82f, cf + 0.12f), out _, out _, out float z)) continue;
          var sf = r3Surface;
          float size = Dot * Clamp(260f / z, 3f, 34f), on = beam * beam;
          sf.Glow(x, y, size * (0.6f + 1.3f * on), Surface.Scale(Surface.Rgb(255, 240, 200), (int)(70 + 110 * on)));
          sf.Glow(x, y, size * (0.25f + 0.4f * on), Surface.Rgb(255, 255, 250));
          if (on > 0.5f)                                                          // lens streaks while the high beams are on
          {
            int sc1 = Surface.Rgb(170, 175, 200);
            sf.ThickLine(x - size * 3.4f, y, x + size * 3.4f, y, sc1, Math.Max(1f, size * 0.07f));
            sf.ThickLine(x - size * 0.9f, y - size * 0.9f, x + size * 0.9f, y + size * 0.9f, Surface.Scale(sc1, 120), 1);
            sf.ThickLine(x - size * 0.9f, y + size * 0.9f, x + size * 0.9f, y - size * 0.9f, Surface.Scale(sc1, 120), 1);
          }
        }
        else if (r3.ProjectVisible(P(s * 0.58f, 0.56f, -1.85f), out float x2, out float y2) && r3.Project(P(s * 0.58f, 0.56f, -1.85f), out _, out _, out float z2))
          r3Surface.Glow(x2, y2, Dot * Clamp(110f / z2, 1.5f, 14f) * (brake ? 1.5f : 0.8f), Surface.Rgb(brake ? 255 : 150, 24, 36));
      }
    }
  }
}
