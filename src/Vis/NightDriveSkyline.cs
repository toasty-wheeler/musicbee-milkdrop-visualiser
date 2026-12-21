using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Night Drive's city, part two: long bridge decks and crossroads.
  public sealed partial class NightDrive
  {
    // ================= bridge decks that run on until the haze swallows them =================
    const float DeckReach = 260f, DeckPiece = 20f;
    sealed class DeckArm { public float Len; public bool Ramp; public bool[] Pier, Wet; public float[] Foot; public float End; }   // Foot: what each pier stands on
    sealed class Deck
    {
      public long I; public double X, Z; public float Y, Top, Hw, H, Mid; public V3 R, F; public int Kind;   // Kind: 0 road, 1 railway, 2 expressway end
      public DeckArm A, B;                                                         // along +R and -R, starting Mid metres out
    }
    readonly Dictionary<long, List<Deck>> decks = new Dictionary<long, List<Deck>>();
    readonly List<long> deckOld = new List<long>();

    void ClearCity() { decks.Clear(); }

    // Works out every deck once, when it is still far beyond the view, so nothing changes on screen later.
    void PrepareDecks(long from, long to)
    {
      for (long i = Math.Max(firstIndex, from); i <= to; i++)
      {
        long j = LocalSeg(i);
        bool city = Biome(i) == City, cross = CitySlot(i) == Overhead, skyA = city && j == 425, skyB = city && j == 530;
        if (!cross && !skyA && !skyB || decks.ContainsKey(i)) continue;
        // the stage after a city still has a few of its bridges crossing over
        if (!city && (BiomeOfZone(Zone(i) - 1) != City || Hash((uint)i * 77u + 5u) % 2 == 0 || InGallery(i - 5) || InGallery(i) || InGallery(i + 5))) continue;
        var list = new List<Deck>(); decks[i] = list;
        var s = At(i); V3 r = Right(s.Heading), f = Fwd(s.Heading);
        if (cross)
        {
          uint h = Hash((uint)i * 7351u + 5u); uint kind = h % 4;
          if (kind == 2)
          {
            var rail = MakeDeck(i, s, r, f, 7.4f, 2.6f, 1f, 30, 1);
            if (!rail.A.Ramp && !rail.B.Ramp) { list.Add(rail); continue; }        // trains need a level run on both sides
            kind = 0;
          }
          if (kind == 1) { Skewed(r, f, 0.45f, out V3 r2, out V3 f2); list.Add(MakeDeck(i, s, r2, f2, 7.2f, 3.2f, 1.3f, 30, 0)); }
          else list.Add(MakeDeck(i, s, r, f, 7.2f, 3.2f, 1.3f, 30, 0));
          if (kind == 3) { Skewed(r, f, (h & 16) != 0 ? 0.5f : -0.5f, out V3 r3a, out V3 f3a); list.Add(MakeDeck(i, s, r3a, f3a, 13.2f, 2.8f, 1.2f, 30, 0)); }
        }
        else if (HasSkyway(Zone(i)))
        {
          // carry the expressway on in the direction it was heading
          var n = At(i + 1); float la = SkywayLat(i), lb = SkywayLat(i + 1);
          double ax = s.X + r.X * la, az = s.Z + r.Z * la; var rn = Right(n.Heading);
          double bx = n.X + rn.X * lb, bz = n.Z + rn.Z * lb;
          var dir = new V3((float)(bx - ax), 0, (float)(bz - az)).Norm(); if (skyA) dir = dir * -1;
          var st = skyA ? new Sample { X = ax, Z = az, Y = s.Y } : new Sample { X = bx, Z = bz, Y = n.Y };
          list.Add(MakeDeck(i, st, dir, new V3(-dir.Z, 0, dir.X), 8.4f, 5.2f, 1.1f, 0, 2));
        }
      }
      deckOld.Clear();
      foreach (var k in decks.Keys) if (k < firstIndex) deckOld.Add(k);
      foreach (var k in deckOld) decks.Remove(k);
    }

    Deck MakeDeck(long i, Sample at, V3 r, V3 f, float top, float hw, float h, float mid, int kind)
    {
      var d = new Deck { I = i, X = at.X, Z = at.Z, Y = at.Y, Top = top, Hw = hw, H = h, Mid = mid, R = r, F = f, Kind = kind };
      d.A = MakeArm(d, 1); if (kind != 2) d.B = MakeArm(d, -1);
      return d;
    }

    DeckArm MakeArm(Deck d, float sgn)
    {
      var arm = new DeckArm { Len = DeckReach, Pier = new bool[(int)(DeckReach / DeckPiece) + 2] };
      for (int k = 0; k < arm.Pier.Length; k++) arm.Pier[k] = true;
      long a = Math.Max(firstIndex, d.I - 125), b = d.I + 175;
      for (long k = a; k <= b; k++)
      {
        var p = At(k);
        double dx = p.X - d.X, dz = p.Z - d.Z;
        float along = (float)(dx * d.R.X + dz * d.R.Z) * sgn - d.Mid, across = Math.Abs((float)(dx * d.F.X + dz * d.F.Z));
        if (along < -5 || across > d.Hw + 16) continue;
        if (Math.Abs(k - d.I) < 12) continue;                                       // the bit of road it starts over
        int pk = (int)Math.Round(along / DeckPiece);
        if (across < d.Hw + 13 && Math.Abs(along - pk * DeckPiece) < 13 && pk >= 0 && pk < arm.Pier.Length) arm.Pier[pk] = false;   // no pier in another stretch of road
        float under = d.Y + d.Top, over = under + d.H;
        bool clear = !NearTunnel(k) && !(Biome(k) == City && InSkyway(k)) && (p.Y + 5f < under || p.Y - 1.8f > over);
        if (!clear && along - 26 < arm.Len) { arm.Len = Math.Max(0, along - 26); arm.Ramp = true; }
      }
      // what is under each pier: the sea on the coast, otherwise the ground beside the nearest road
      arm.Foot = new float[arm.Pier.Length]; arm.Wet = new bool[arm.Pier.Length];
      float FootAt(float x, out bool wet)
      {
        double wx = d.X + d.R.X * sgn * (d.Mid + x), wz = d.Z + d.R.Z * sgn * (d.Mid + x), best = double.MaxValue; long at = d.I;
        for (long k = a; k <= b; k++) { var p = At(k); double dx = p.X - wx, dz = p.Z - wz, dd = dx * dx + dz * dz; if (dd < best) { best = dd; at = k; } }
        var n = At(at); wet = Biome(at) == Coast;
        return wet ? SeaY : n.Y - n.Lift;
      }
      for (int k = 0; k < arm.Foot.Length; k++) arm.Foot[k] = FootAt(k * DeckPiece, out arm.Wet[k]);
      arm.End = FootAt(arm.Len, out _);
      return arm;
    }

    // Is this spot (world coordinates) under or beside a deck?
    bool NearDeck(double x, double z, float margin)
    {
      foreach (var list in decks.Values)
        foreach (var d in list)
        {
          float dx = (float)(x - d.X), dz = (float)(z - d.Z);
          if (Math.Abs(dx * d.F.X + dz * d.F.Z) > d.Hw + margin) continue;
          float al = dx * d.R.X + dz * d.R.Z;
          if (al > -margin && al < d.Mid + d.A.Len + margin || d.B != null && al <= 0 && -al < d.Mid + d.B.Len + margin) return true;
        }
      return false;
    }

    void DrawDecks(long to)
    {
      foreach (var list in decks.Values)
        foreach (var d in list)
        {
          if (d.I >= to || SceneryBiome(d.I) != Biome(d.I)) continue;               // the next stage stays hidden until the car is in the tunnel
          var c = new V3((float)(d.X - originX), d.Y, (float)(d.Z - originZ));
          int o = d.Kind == 1 ? Neon(0.55f) : d.Kind == 2 ? Neon(0.85f, 0.9f) : Neon(0.75f);
          if (d.Mid > 0)
          {
            Box6(c + Up * d.Top, d.R, d.F, d.Mid, d.Hw, d.H, Concrete, o);
            if (d.Kind == 0 && d.Top < 10)                                          // light strip where it passes over the car
            {
              float w = RoadHalf + 1, y = d.Top - 0.02f; var g = c + Up * y;
              Quad(g - d.R * w - d.F * 0.3f, g + d.R * w - d.F * 0.3f, g + d.R * w + d.F * 0.3f, g - d.R * w + d.F * 0.3f, Neon(0.1f, 0.5f + 0.5f * Clamp(smooth[2] * 1.4f, 0, 1)), 0, false, true);
            }
            float drop = Biome(d.I) == Coast ? d.Y - SeaY + 1.5f : 0.6f;            // on the coast the road runs along a drop
            float px = (RoadHalf + Rumble + 2.2f) / Math.Max(0.7f, d.Kind == 0 && list.Count == 1 ? 1 : 0.88f);
            if (d.Top < 10) foreach (float s in new[] { -1f, 1f }) Box6(c + d.R * (s * px) - Up * drop, d.R, d.F, 0.7f, 1.2f, d.Top + drop, Concrete, Surface.Scale(o, 170));
            for (int s = -1; s <= 1; s += 2) r3.Line(c - d.R * d.Mid + Up * (d.Top + d.H + 0.9f) + d.F * (s * d.Hw), c + d.R * d.Mid + Up * (d.Top + d.H + 0.9f) + d.F * (s * d.Hw), o);
          }
          DrawArm(d, d.A, c, d.R, o); if (d.B != null) DrawArm(d, d.B, c, d.R * -1, o);
          if (d.Kind == 1) DrawTrain(d, c);
        }
    }

    void DrawArm(Deck d, DeckArm arm, V3 c, V3 r, int o)
    {
      int dim = Surface.Scale(o, 150), side = Concrete, under = Surface.Scale(Concrete, 190);
      float rampLen = Math.Min(70, arm.Len);
      float Y(float x) => !arm.Ramp ? d.Top : d.Top + (arm.End - d.Y - d.H - d.Top) * Smooth01((x - (arm.Len - rampLen)) / Math.Max(1, rampLen));   // comes down to the ground before it meets another road
      int n = (int)Math.Ceiling(arm.Len / DeckPiece);
      for (int k = 0; k < n; k++)
      {
        float x0 = k * DeckPiece, x1 = Math.Min(arm.Len, x0 + DeckPiece), y0 = Y(x0), y1 = Y(x1);
        V3 a = c + r * (d.Mid + x0), b = c + r * (d.Mid + x1), w = d.F * d.Hw, rail = Up * 0.9f;
        V3 at = a + Up * (y0 + d.H), bt = b + Up * (y1 + d.H), al = a + Up * y0, bl = b + Up * y1;
        Quad(al - w, al + w, bl + w, bl - w, under, 0); Quad(at - w, at + w, bt + w, bt - w, side, 0);
        for (int s = -1; s <= 1; s += 2)
        {
          var e = w * s;
          Quad(al + e, bl + e, bt + e + rail, at + e + rail, side, 0);
          r3.Line(at + e + rail, bt + e + rail, o); r3.Line(al + e, bl + e, dim);
        }
        if (k > 0 && d.Y + y0 - arm.Foot[k] > 2 && k < arm.Pier.Length && arm.Pier[k])
        {
          float foot = arm.Foot[k] - 1.5f;
          Box6(new V3(a.X, foot, a.Z), r, d.F, 0.8f, 1.3f, d.Y + y0 - foot, Concrete, Surface.Scale(o, 130));
          if (arm.Wet[k])                                                          // a footing in the water with a ring of foam
          {
            var sea = new V3(a.X, SeaY, a.Z); int foam = Neon(0.5f, 0.55f);
            Box6(sea - Up, r, d.F, 1.7f, 2.4f, 1.9f, Concrete, Surface.Scale(o, 110));
            for (int e = 0; e < 8; e++)
            {
              double a0 = e * Math.PI / 4, a1 = (e + 1) * Math.PI / 4; float rr = 3.4f + 0.3f * (float)Math.Sin(cityTime * 1.7 + k);
              r3.Line(sea + r * (rr * (float)Math.Cos(a0)) + d.F * (1.25f * rr * (float)Math.Sin(a0)) + Up * 0.1f, sea + r * (rr * (float)Math.Cos(a1)) + d.F * (1.25f * rr * (float)Math.Sin(a1)) + Up * 0.1f, foam);
            }
          }
          if (d.Kind == 1)                                                         // haunches make the openings read as arches
            for (int s = -1; s <= 1; s += 2)
              Quad(a + r * (s * 0.8f) + Up * (y0 - 2.8f) - d.F * 2f, a + r * (s * 0.8f) + Up * (y0 - 2.8f) + d.F * 2f, a + r * (s * 5f) + Up * y0 + d.F * 2f, a + r * (s * 5f) + Up * y0 - d.F * 2f, Concrete, dim);
        }
      }
    }

    // A lit commuter train that crosses now and then.
    void DrawTrain(Deck d, V3 c)
    {
      uint h = Hash((uint)d.I * 7351u + 5u);
      float y = d.Top + d.H, span = DeckReach + d.Mid, dirn = (h & 64) != 0 ? 1 : -1, pos = (cityTime * 24 + h % 300) % (2 * span + 120) - span;
      r3.Line(c - d.R * d.Mid * 3 + Up * (y + 5.4f), c + d.R * d.Mid * 3 + Up * (y + 5.4f), Surface.Scale(Neon(0.55f), 90));      // overhead wire
      int shell = Preset == 1 ? 0 : Surface.Rgb(150, 155, 175), band = Neon(0.3f), lit = Preset == 1 ? Neon(0.12f, 0.8f) : Surface.Rgb(255, 238, 190);
      for (int car = 0; car < 5; car++)
      {
        float x = dirn * (pos - car * 17f);
        if (Math.Abs(x) > span - 9) continue;
        var t = c + d.R * x + Up * (y + 0.3f);
        Box6(t, d.R, d.F, 8f, 1.4f, 3.1f, shell, Preset == 1 ? band : 0);
        for (int s = -1; s <= 1; s += 2)
        {
          var face = t + d.F * (s * 1.43f);
          Quad(face - d.R * 8 + Up * 0.8f, face + d.R * 8 + Up * 0.8f, face + d.R * 8 + Up * 1.05f, face - d.R * 8 + Up * 1.05f, band, 0, false, true);
          for (int w = 0; w < 7; w++)
          {
            float wx = -7.1f + w * 2.1f;
            Quad(face + d.R * wx + Up * 1.4f, face + d.R * (wx + 1.5f) + Up * 1.4f, face + d.R * (wx + 1.5f) + Up * 2.5f, face + d.R * wx + Up * 2.5f, lit, 0, false, true);
          }
        }
      }
    }

    // ================= crossroads =================
    const int CrossHalf = 3;                                                       // half the junction, in road segments
    bool InJunction(long i) { for (long k = i - CrossHalf + 1; k <= i + CrossHalf; k++) if (CitySlot(k) == Crossroad) return true; return false; }

    // Pedestrian stripes and the stop line for the road the car is on.
    void JunctionPaint(long i, V3 pa, V3 pb, V3 ra, V3 rb)
    {
      if (Zone(i) < 0) return;
      bool zebra = CitySlot(i + CrossHalf + 2) == Crossroad || CitySlot(i - CrossHalf - 1) == Crossroad;
      bool stop = CitySlot(i + CrossHalf + 4) == Crossroad || CitySlot(i - CrossHalf - 3) == Crossroad;
      if (!zebra && !stop) return;
      int white = Preset == 1 ? Neon(0.1f, 0.9f) : Surface.Rgb(214, 212, 228); var u = Up * 0.03f;
      if (zebra)
        for (float x = -RoadHalf + 0.35f; x < RoadHalf - 0.3f; x += 1.15f) Quad(pa + ra * x + u, pa + ra * (x + 0.6f) + u, pb + rb * (x + 0.6f) + u, pb + rb * x + u, white, 0, false, true);
      else
      {
        bool before = CitySlot(i + CrossHalf + 4) == Crossroad; float x0 = before ? -RoadHalf : 0.3f, x1 = before ? -0.3f : RoadHalf;   // traffic keeps left
        V3 m0 = pa + (pb - pa) * 0.4f, m1 = pa + (pb - pa) * 0.65f;
        Quad(m0 + ra * x0 + u, m0 + ra * x1 + u, m1 + ra * x1 + u, m1 + ra * x0 + u, white, 0, false, true);
      }
    }

    void DrawCrossroad(long i, V3 c, V3 r, V3 f)
    {
      const float hw = 5.2f; float k1 = RoadHalf + Rumble;
      int road = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(60, 50, 64) : Surface.Rgb(26, 20, 42), edge = Neon(0f), dash = Preset == 2 ? Surface.Rgb(240, 220, 160) : Neon(0.5f, 0.8f), white = Preset == 1 ? Neon(0.1f, 0.9f) : Surface.Rgb(214, 212, 228);
      var back = W3(At(i - CrossHalf)); var front = W3(At(i + CrossHalf));
      float slope = (front.Y - back.Y) / (4 * CrossHalf);
      uint h = Hash((uint)i * 911u + 3u);
      V3 P(float x, float z) => c + r * x + f * z + Up * (z * slope + 0.02f + 0.4f * Clamp((Math.Abs(x) - k1 - 4) / 30f, 0, 1));
      for (int s = -1; s <= 1; s += 2)
      {
        // the side street, straight out into the haze
        for (float x = 0; x < 250;)
        {
          float n = x < 60 ? x + 10 : x + 38, xa = Math.Max(x, RoadHalf - 0.5f) * s, xb = n * s;
          Quad(P(xa, -hw), P(xb, -hw), P(xb, hw), P(xa, hw), road, 0, false);
          float ea = Math.Max(x, k1) * s;
          r3.Line(P(ea, -hw), P(xb, -hw), edge); r3.Line(P(ea, hw), P(xb, hw), edge);
          if (x >= 10 && x < 140) { float m = (x + n) / 2; Quad(P(m * s - 1.6f, -0.15f), P(m * s + 1.6f, -0.15f), P(m * s + 1.6f, 0.15f), P(m * s - 1.6f, 0.15f), dash, 0, false, true); }
          x = n;
        }
        for (float z = -hw + 0.4f; z < hw - 0.4f; z += 1.15f) Quad(P(s * (k1 + 1), z) + Up * 0.02f, P(s * (k1 + 3.4f), z) + Up * 0.02f, P(s * (k1 + 3.4f), z + 0.6f) + Up * 0.02f, P(s * (k1 + 1), z + 0.6f) + Up * 0.02f, white, 0, false, true);

        // traffic waiting at the red light, facing the junction and keeping left
        var toward = r * -s; float lane = s * 2.5f;                                // left of someone driving towards the road
        Quad(P(s * (k1 + 4.3f), 0.2f * s), P(s * (k1 + 4.8f), 0.2f * s), P(s * (k1 + 4.8f), hw * s), P(s * (k1 + 4.3f), hw * s), white, 0, false, true);
        int waiting = 1 + (int)((h >> (s + 5)) % 3);
        for (int k = 0; k < waiting; k++)
        {
          float x = k1 + 7.5f + k * 6.5f; uint ch = Hash(h + (uint)(k * 7 + s + 1));
          if (ch % 3 == 0) DrawKeiTruck(new KeiTruck { Dir = -1, Colour = (int)(ch >> 8) % 5, Load = (int)(ch >> 12) % 4 }, P(s * x, lane), new V3(toward.Z, 0, -toward.X), toward, 999);
          else StreetCar(P(s * x, lane), toward, ch);
        }
        // and cars driving off the other way
        for (int k = 0; k < 2; k++)
        {
          uint ch = Hash(h + 90u + (uint)(k * 5 + s)); float x = k1 + 14 + (cityTime * 11 + ch % 200 + k * 100) % 200;
          StreetCar(P(s * x, -lane), r * s, ch);
        }

        // signals on the far side, arm out over the lanes: green for the car, red for the side streets
        int pole = Preset == 1 ? Neon(0.3f, 0.7f) : Surface.Rgb(120, 122, 140);
        V3 foot = P(-s * (k1 + 1.6f), s * (hw + 1.8f)), top = foot + Up * 6.2f, tip = top + r * (s * 4.6f);
        Box6(foot, r, f, 0.13f, 0.13f, 6.2f, Preset == 1 ? 0 : Surface.Rgb(90, 92, 108), pole);
        Box6(tip * 0.5f + top * 0.5f, r, f, 2.3f, 0.09f, 0.16f, Preset == 1 ? 0 : Surface.Rgb(90, 92, 108), pole);
        Signal(tip, r, f * -1, 0); Signal(tip, r * -1, f, 0);
        Signal(foot + Up * 4.4f, f, r * -s, 2); Signal(foot + Up * 4.4f, f, r * s, 2);
      }
    }

    // Three lamps side by side, the way Japanese signals hang. lit: 0 green, 2 red.
    void Signal(V3 c, V3 across, V3 facing, int lit)
    {
      var p = c + facing * 0.25f;
      V3 Q(float x, float y, float z) => p + across * x + Up * y + facing * z;
      Quad(Q(-0.95f, -0.32f, 0), Q(0.95f, -0.32f, 0), Q(0.95f, 0.32f, 0), Q(-0.95f, 0.32f, 0), Preset == 1 ? 0 : Surface.Rgb(20, 22, 30), Neon(0.3f, 0.5f), false);
      for (int k = 0; k < 3; k++)
      {
        int full = k == 0 ? Surface.Rgb(60, 255, 190) : k == 1 ? Surface.Rgb(255, 200, 50) : Surface.Rgb(255, 50, 50);
        float x = (k - 1) * 0.6f;
        Quad(Q(x - 0.2f, -0.2f, 0.03f), Q(x + 0.2f, -0.2f, 0.03f), Q(x + 0.2f, 0.2f, 0.03f), Q(x - 0.2f, 0.2f, 0.03f), k == lit ? full : Surface.Scale(full, 40), 0, false, true);
      }
    }

    // A small car seen from a distance: c is the middle, on the ground.
    void StreetCar(V3 c, V3 f, uint h)
    {
      var r = new V3(f.Z, 0, -f.X); bool wire = Preset == 1; int o = wire ? Neon(0.1f, 0.9f) : 0;
      Box6(c + Up * 0.3f, r, f, 0.85f, 2.1f, 0.7f, wire ? 0 : Surface.Hsv((h >> 8) % 100 / 100f, 0.45f, 0.6f), o);
      Box6(c + Up * 1f - f * 0.2f, r, f, 0.75f, 1.15f, 0.55f, wire ? 0 : Surface.Rgb(20, 22, 36), o);
      for (int s = -1; s <= 1; s += 2)
      {
        V3 hl = c + f * 2.13f + r * (s * 0.55f) + Up * 0.62f, tl = c - f * 2.13f + r * (s * 0.55f) + Up * 0.66f;
        Quad(hl - r * 0.2f, hl + r * 0.2f, hl + r * 0.2f + Up * 0.25f, hl - r * 0.2f + Up * 0.25f, Surface.Rgb(255, 250, 215), 0, false, true);
        Quad(tl - r * 0.2f, tl + r * 0.2f, tl + r * 0.2f + Up * 0.2f, tl - r * 0.2f + Up * 0.2f, Surface.Rgb(255, 30, 40), 0, false, true);
        foreach (int w in new[] { -1, 1 }) Box6(c + r * (s * 0.8f) + f * (w * 1.3f), r, f, 0.1f, 0.33f, 0.62f, wire ? 0 : Surface.Rgb(12, 12, 18), 0);
      }
      r3.LightFan(c + f * 5f + Up * 0.05f, f, r, 4f, 1.6f, Surface.Rgb(90, 85, 60), 10);
    }
  }
}
