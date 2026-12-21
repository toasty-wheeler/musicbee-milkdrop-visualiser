using System;
using System.Collections.Generic;

namespace RetroVis
{
  // A car drifting endlessly along a winding, hilly road, rendered in real 3D (software rasterizer
  // with a depth buffer, flat shading and fog). Low, wide, tilted chase camera; the drift angle
  // follows the bends and the music; spring-based weight transfer (body roll, inner rear wheel
  // lifting on direction changes); tyre marks and tail-light trails. Roadside buildings and a 360°
  // skyline follow the spectrum, the sun pulses with the bass, outlines cycle colour on beats.
  public sealed class NightDrive : Vis
  {
    public override string Name => "Night Drive";
    public override string[] Presets => new[] { "Synthwave night", "Outlines only", "Sunset drive" };

    readonly float[] bands = new float[24], smooth = new float[24];
    readonly Raster3D r3 = new Raster3D();
    readonly Random rnd = new Random(7);
    float hue, kick, energy;
    double carS;
    bool started;

    // car dynamics (springs)
    float drift, driftVel, roll, rollVel, twist, twistVel, lat;
    // camera
    float camYaw, camY, camSide, camRoll;

    // ---------- track: integrated from a curvature function, sampled every Step units ----------
    const double Step = 2.0;
    const float RoadHalf = 6f, Rumble = 0.9f, ViewDist = 220f;
    struct Sample { public double X, Z; public float Y, Heading; }
    readonly List<Sample> track = new List<Sample>();
    long firstIndex;

    static float Curvature(double s) => (float)(0.9 * Math.Sin(s * 0.0105) + 0.55 * Math.Sin(s * 0.0043 + 1.3) + 0.3 * Math.Sin(s * 0.021 + 0.4));
    static float Height(double s) => (float)(2.2 * Math.Sin(s * 0.012) + 1.2 * Math.Sin(s * 0.029 + 2.0));

    Sample At(long i)
    {
      if (track.Count == 0) { track.Add(new Sample { Y = Height(0) }); firstIndex = 0; }
      while (firstIndex + track.Count <= i)
      {
        var p = track[track.Count - 1];
        double s = (firstIndex + track.Count) * Step;
        float h = p.Heading + Curvature(s) * 0.0125f * (float)Step;
        track.Add(new Sample { Heading = h, X = p.X + Math.Sin(h) * Step, Z = p.Z + Math.Cos(h) * Step, Y = Height(s) });
      }
      return track[(int)(i - firstIndex)];
    }

    // World coordinates are relative to an origin near the car, so floats stay precise.
    double originX, originZ;

    void Pose(double s, out V3 pos, out float heading)
    {
      long i = (long)Math.Floor(s / Step); float t = (float)(s / Step - i);
      var a = At(i); var b = At(i + 1);
      pos = new V3((float)(a.X + (b.X - a.X) * t - originX), a.Y + (b.Y - a.Y) * t, (float)(a.Z + (b.Z - a.Z) * t - originZ));
      heading = a.Heading + (b.Heading - a.Heading) * t;
    }

    public override void Start(Surface s)
    {
      if (!started) { started = true; carS = 50; }
      foreach (var l in marks) l.Clear(); foreach (var l in streaks) l.Clear(); foreach (var l in heads) l.Clear(); foreach (var l in smokeTr) l.Clear(); planes.Clear();
    }

    int Neon(float k, float v = 1f) => Surface.Hsv(hue + k, Preset == 2 ? 0.55f : 0.85f, Math.Max(0, Math.Min(1, v)));

    static float WrapAngle(float a) { while (a > Math.PI) a -= (float)(2 * Math.PI); while (a < -Math.PI) a += (float)(2 * Math.PI); return a; }
    static V3 Right(float h) => new V3((float)Math.Cos(h), 0, -(float)Math.Sin(h));
    static V3 Fwd(float h) => new V3((float)Math.Sin(h), 0, (float)Math.Cos(h));
    static void Spring(ref float x, ref float v, float target, float stiff, float damp, float dt)
    {
      // a few sub-steps keep stiff springs stable at low frame rates
      int n = Math.Max(1, (int)Math.Ceiling(dt / 0.008f)); float h = dt / n;
      for (int i = 0; i < n; i++) { v += (stiff * (target - x) - damp * v) * h; x += v * h; }
    }

    Surface r3Surface;
    public override void Render(Surface s, AudioData a, float dt)
    {
      r3Surface = s;
      int W = s.W, H = s.H;
      a.Bands(bands, 45, 12000);
      for (int i = 0; i < bands.Length; i++) smooth[i] += (bands[i] - smooth[i]) * Math.Min(1f, dt * (bands[i] > smooth[i] ? 18f : 4f));
      if (a.Beat) { kick = 1; hue += 0.13f; }
      kick = Math.Max(0, kick - dt * 3f);
      hue += dt * 0.07f;
      // how hard the music is pushing right now (drives speed and drift angle)
      float e = Clamp(0.5f * (a.BassAtt - 0.6f) + 1.4f * a.Volume, 0, 1);
      energy += (e - energy) * Math.Min(1f, dt * 2f);

      // ---- move along the road ----
      float speed = 28f + 30f * energy + 18f * kick;
      speedNow = speed;
      carS += speed * dt;
      At((long)((carS + ViewDist) / Step) + 2);
      while (track.Count > 2 && firstIndex < (long)(carS / Step) - 20) { track.RemoveAt(0); firstIndex++; }
      { var o = At((long)(carS / Step)); originX = o.X; originZ = o.Z; }
      Pose(carS, out V3 roadPos, out float heading);

      // ---- drift: angle follows the bend ahead and the music; springs give weight transfer ----
      float k = Curvature(carS + 16);
      float gain = 0.34f + 0.55f * energy + 0.25f * kick;
      float target = Clamp(k * gain, -0.62f, 0.62f);
      Spring(ref drift, ref driftVel, target, 55f, 8.5f, dt);                      // slight overshoot on flicks
      // body roll towards the outside; underdamped so it sways when the car flicks over
      float rollTarget = Clamp(drift * 0.16f + driftVel * 0.05f, -0.12f, 0.12f);   // body leans out of the bend
      Spring(ref roll, ref rollVel, rollTarget, 95f, 6.5f, dt);
      // extra rear lift while the car is changing direction (the "flick")
      float twistTarget = Math.Abs(driftVel) > 0.35f ? Clamp(driftVel * 0.12f, -0.17f, 0.17f) : 0;   // only while changing sides
      Spring(ref twist, ref twistVel, twistTarget, 70f, 7f, dt);
      // squat on the beat
      // slide to the outside of the bend
      float wantLat = Clamp(-k * 2.4f * (0.6f + 0.7f * energy), -4f, 4f);
      lat += (wantLat - lat) * Math.Min(1f, dt * 1.6f);

      var carPos = roadPos + Right(heading) * lat;
      float carYaw = heading + drift;
      // wheels roll with the road speed; front wheels counter-steer against the drift
      // true rolling speed strobes a 5-spoke rim (wagon-wheel effect), so show a capped rate
      if (!DebugNoSpin) wheelSpin += Math.Min(speed / 0.28f, 13f) * dt;
      if (wheelSpin > 1000) wheelSpin -= (float)(Math.PI * 2 * 100);
      steer += (Clamp(-drift * 0.9f, -0.55f, 0.55f) - steer) * Math.Min(1f, dt * 8f);
      lastBass = a.BassAtt;

      // ---- camera: low, wide, behind and to the outside of the bend, tilted into it ----
      camYaw += WrapAngle(heading - camYaw) * Math.Min(1f, dt * 3.5f);
      camY += (carPos.Y - camY) * Math.Min(1f, dt * 4f);
      // sit off to one side (rear three-quarter view), swinging to the outside of each bend
      float wantSide = Math.Abs(k) > 0.15f ? -Math.Sign(k) * (1.3f + Math.Min(0.7f, Math.Abs(k) * 0.5f)) : (camSide >= 0 ? 1.3f : -1.3f);
      camSide += (wantSide - camSide) * Math.Min(1f, dt * 0.9f);
      camRoll += (Clamp(-k * 0.11f - roll * 0.25f, -0.24f, 0.24f) - camRoll) * Math.Min(1f, dt * 2.5f);
      var cf = Fwd(camYaw); var cr = Right(camYaw);
      var basePos = new V3(carPos.X, camY, carPos.Z);
      var cam = basePos - cf * 4.3f + cr * camSide + new V3(0, 1.25f, 0);
      var look = basePos + cf * 5.5f - cr * (camSide * 0.15f) + new V3(0, 0.7f, 0);
      r3.Begin(s, cam, look, 0.68f, camRoll);

      DrawBackground(s, a);
      DrawWorld();
      UpdateTrails(dt);
      DrawTrails();
      DrawSmokeRibbons(a);
      UpdatePlanes(dt, carPos, heading);
      DrawPlanes();
      DrawCar(s, a, carPos, carYaw);
    }

    // ---------------- sky (supports the tilted camera) ----------------
    readonly float[] starAz = new float[120], starEl = new float[120], starB = new float[120];
    bool starsMade;
    float hx1, hy1, hSlope;                               // horizon line on screen
    float HorizonAt(float x) => hy1 + (x - hx1) * hSlope;

    void DrawBackground(Surface s, AudioData a)
    {
      int W = s.W, H = s.H;
      int skyTop, skyBottom, fog;
      switch (Preset)
      {
        case 1: skyTop = 0; skyBottom = 0; fog = 0; break;
        case 2: skyTop = Surface.Rgb(40, 20, 70); skyBottom = Surface.Rgb(250, 120, 60); fog = Surface.Rgb(150, 70, 70); break;
        default: skyTop = Surface.Rgb(6, 4, 22); skyBottom = Surface.Rgb(70, 20, 90); fog = Surface.Rgb(30, 10, 50); break;
      }
      r3.Fog = fog; r3.FogStart = ViewDist * 0.3f; r3.FogEnd = ViewDist;

      // horizon line from two directions at eye level
      r3.SkyPoint(r3.Yaw - 0.4f, 0, out hx1, out hy1, force: true);
      r3.SkyPoint(r3.Yaw + 0.4f, 0, out float hx2, out float hy2, force: true);
      hSlope = Math.Abs(hx2 - hx1) > 1e-3f ? (hy2 - hy1) / (hx2 - hx1) : 0;
      float span = H * 0.75f;
      for (int x = 0; x < W; x++)
      {
        float hy = HorizonAt(x);
        for (int y = 0; y < H; y++)
        {
          int c;
          if (y < hy) { float t = 1 - Math.Min(1, (hy - y) / span); c = Surface.Lerp(skyTop, skyBottom, (int)(t * t * 256)); }
          else c = fog;
          s.Px[y * W + x] = c;
        }
      }

      // stars twinkle with the treble
      if (Preset != 2)
      {
        if (!starsMade) { starsMade = true; for (int i = 0; i < starAz.Length; i++) { starAz[i] = (float)(rnd.NextDouble() * Math.PI * 2); starEl[i] = 0.05f + 0.5f * (float)rnd.NextDouble(); starB[i] = 0.3f + 0.7f * (float)rnd.NextDouble(); } }
        for (int i = 0; i < starAz.Length; i++)
        {
          if (!r3.SkyPoint(starAz[i], starEl[i], out float x, out float y) || y >= HorizonAt(x)) continue;
          float tw = starB[i] * (0.6f + 0.4f * (float)Math.Sin(a.Time * 3 + i)) * (0.7f + 0.3f * Clamp(a.TrebAtt, 0, 2));
          int b = (int)(Clamp(tw, 0, 1) * 210);
          s.Add((int)x, (int)y, Surface.Rgb(b, b, b));
        }
      }

      DrawSun(s, a);
      DrawSkyline(s);
    }

    void DrawSun(Surface s, AudioData a)
    {
      const float sunAz = 0.4f;
      if (!r3.SkyPoint(sunAz, 0f, out float cx, out float cy)) return;
      float R = s.H * (0.22f + 0.035f * Clamp(a.BassAtt - 1, -0.5f, 1.5f) + 0.03f * kick);
      int top = Preset == 2 ? Surface.Rgb(255, 240, 150) : Surface.Rgb(255, 220, 90);
      int bot = Preset == 2 ? Surface.Rgb(255, 80, 60) : Surface.Rgb(255, 40, 140);
      s.Glow(cx, cy - R * 0.4f, R * 1.6f, Surface.Scale(bot, 45));
      int x0 = Math.Max(0, (int)(cx - R)), x1 = Math.Min(s.W - 1, (int)(cx + R)), y0 = Math.Max(0, (int)(cy - R)), y1 = Math.Min(s.H - 1, (int)(cy + R));
      for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
          float dx = x - cx, dy = y - cy;
          if (dx * dx + dy * dy > R * R || y >= HorizonAt(x)) continue;
          float t = 1 - (HorizonAt(x) - y) / R;            // 0 top .. 1 at the horizon
          float band = (float)Math.Sin(((1 - t) * 9 + a.Time * 0.8f) * Math.PI);
          if (t > 0.55f && band > 1.6f - t * 1.4f) continue;
          s.Px[y * s.W + x] = Preset == 1 ? 0 : Surface.Lerp(top, bot, (int)(Clamp(t, 0, 1) * 256));
        }
      if (Preset == 1) s.Ring(cx, cy, R, Neon(0.5f), 64);
    }

    // Distant city all around the horizon: 96 buildings, each following a spectrum band.
    void DrawSkyline(Surface s)
    {
      const int N = 96;
      int fill = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(60, 25, 60) : Surface.Rgb(14, 8, 34);
      for (int i = 0; i < N; i++)
      {
        float az0 = i * (float)(Math.PI * 2 / N), az1 = (i + 0.8f) * (float)(Math.PI * 2 / N);
        int bi = (i * 7) % bands.Length;
        float v = Clamp(smooth[bi], 0, 1);
        float el = (0.012f + 0.11f * v * v) * (0.6f + 0.4f * (float)Math.Abs(Math.Sin(i * 1.7)));
        if (!r3.SkyPoint(az0, 0, out float ax, out float ay) || !r3.SkyPoint(az1, 0, out float bx, out float by) ||
            !r3.SkyPoint(az1, el, out float cx, out float cy) || !r3.SkyPoint(az0, el, out float dx, out float dy)) continue;
        s.FillPoly(fill, ax, ay, bx, by, cx, cy, dx, dy);
        int oc = Neon(i / (float)N * 0.5f, 0.85f);
        s.Line(dx, dy, cx, cy, oc);
        s.Line(ax, ay, dx, dy, Surface.Scale(oc, 120));
        s.Line(bx, by, cx, cy, Surface.Scale(oc, 120));
      }
      s.Line(0, HorizonAt(0), s.W, HorizonAt(s.W), Neon(0.15f));
    }

    // ---------------- road, ground, buildings ----------------
    readonly V3[] q = new V3[4];

    void DrawWorld()
    {
      long i0 = Math.Max(firstIndex, (long)(carS / Step) - 6), i1 = (long)((carS + ViewDist) / Step);
      var down = new V3(0, -0.05f, 0);
      for (long i = i0; i < i1; i++)
      {
        var a = At(i); var b = At(i + 1);
        V3 pa = W3(a), pb = W3(b);
        V3 ra = Right(a.Heading), rb = Right(b.Heading);
        bool stripe = (i / 3 & 1) == 0;
        int shade = stripe ? 256 : 230;

        int road, grass, rumble;
        switch (Preset)
        {
          case 1: road = 0; grass = 0; rumble = 0; break;
          case 2: road = Surface.Scale(Surface.Rgb(60, 50, 64), shade); grass = Surface.Scale(Surface.Rgb(80, 45, 55), shade); rumble = stripe ? Surface.Rgb(230, 230, 230) : Surface.Rgb(200, 40, 40); break;
          default: road = Surface.Scale(Surface.Rgb(26, 20, 42), shade); grass = Surface.Scale(Surface.Rgb(14, 6, 32), shade); rumble = Neon(0f, stripe ? 0.9f : 0.45f); break;
        }
        RoadColor = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(60, 50, 64) : Surface.Rgb(26, 20, 42);
        float k0 = RoadHalf, k1 = RoadHalf + Rumble;
        Quad(pa - ra * k0, pa + ra * k0, pb + rb * k0, pb - rb * k0, road, 0, false);
        Quad(pa - ra * k1, pa - ra * k0, pb - rb * k0, pb - rb * k1, rumble, 0, false);
        Quad(pa + ra * k0, pa + ra * k1, pb + rb * k1, pb + rb * k0, rumble, 0, false);
        Quad(pa - ra * 90 + down, pa - ra * k1 + down, pb - rb * k1 + down, pb - rb * 90 + down, grass, 0, false);
        Quad(pa + ra * k1 + down, pa + ra * 90 + down, pb + rb * 90 + down, pb + rb * k1 + down, grass, 0, false);

        int edge = Neon(0f);
        r3.Line(pa - ra * k1, pb - rb * k1, edge);
        r3.Line(pa + ra * k1, pb + rb * k1, edge);
        if ((i & 3) < 2) r3.Line(pa + new V3(0, 0.02f, 0), pb + new V3(0, 0.02f, 0), Preset == 2 ? Surface.Rgb(240, 220, 160) : Neon(0.5f, 0.8f));
        if (i % 6 == 0)
        {
          int gc = Neon(0.66f, Preset == 2 ? 0.35f : 0.55f);
          r3.Line(pa - ra * 90 + down, pa - ra * k1 + down, gc);
          r3.Line(pa + ra * k1 + down, pa + ra * 90 + down, gc);
        }
        for (int g = 1; g <= 5; g++)
        {
          float off = k1 + g * 14;
          int gc = Neon(0.66f + g * 0.02f, Preset == 2 ? 0.3f : 0.45f);
          r3.Line(pa - ra * off + down, pb - rb * off + down, gc);
          r3.Line(pa + ra * off + down, pb + rb * off + down, gc);
        }

        // set pieces: tunnels, overpasses, sign gantries, roadside signs
        bool tunnel = InTunnel(i);
        if (tunnel) TunnelSegment(i, pa, pb, ra, rb);
        else if (i % OverpassEvery == 90 && !NearTunnel(i)) Overpass(pa, ra, Fwd(a.Heading));
        else if (i % 140 == 40 && !NearTunnel(i)) Gantry(pa, ra, Fwd(a.Heading));
        else if (i % 70 == 20 && !NearTunnel(i)) RoadSign(pa, ra, Fwd(a.Heading));

        // roadside buildings, heights from the spectrum
        if (i % 4 == 0 && !NearTunnel(i))
          for (int sd = -1; sd <= 1; sd += 2)
          {
            uint hsh = Hash((uint)i * 2u + (uint)(sd + 1));
            if ((hsh & 3) == 0) continue;
            float dist = RoadHalf + 4 + (hsh >> 8) % 9;
            float w = 4 + (hsh >> 12) % 5, d = 4 + (hsh >> 16) % 6;
            int bi = (int)((hsh >> 20) % (uint)bands.Length);
            float v = Clamp(smooth[bi], 0, 1);
            float h = 3 + ((hsh >> 4) % 6) + 22 * v * v;
            var c = pa + ra * (sd * (dist + w * 0.5f));
            Box(c, ra, Fwd(a.Heading), w * 0.5f, d * 0.5f, h, Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(70, 35, 70) : Surface.Rgb(22, 12, 48), Neon(bi / (float)bands.Length * 0.4f, 0.95f));
          }
      }
    }

    int RoadColor;
    static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16; return x; }
    V3 W3(Sample p) => new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ));

    void Quad(V3 a, V3 b, V3 c, V3 d, int color, int outline, bool lit = true, bool emissive = false)
    {
      q[0] = a; q[1] = b; q[2] = c; q[3] = d;
      r3.Poly(q, 4, color, outline, lit, emissive);
    }

    void Box(V3 c, V3 r, V3 f, float hw, float hd, float h, int color, int outline)
    {
      var up = new V3(0, h, 0);
      V3 p0 = c - r * hw - f * hd, p1 = c + r * hw - f * hd, p2 = c + r * hw + f * hd, p3 = c - r * hw + f * hd;
      Quad(p0, p1, p1 + up, p0 + up, color, outline);
      Quad(p1, p2, p2 + up, p1 + up, color, outline);
      Quad(p2, p3, p3 + up, p2 + up, color, outline);
      Quad(p3, p0, p0 + up, p3 + up, color, outline);
      Quad(p0 + up, p1 + up, p2 + up, p3 + up, color, outline);
    }

    // ---------------- car ----------------
    V3 carP, carR, carF;
    const float HalfTrack = 0.95f;

    // Car-local point -> world.
    //  * roll  = steady lean of the body towards the outside; the wheels stay on the road.
    //  * twist = only while the car flicks from one side to the other: the whole car pivots on its
    //    outer wheels, so the inner (mostly rear) wheel lifts off, then settles back down.
    bool leanBody = true;
    V3 L(float x, float y, float z)
    {
      // body lean about the car's centre line, above the axles only
      if (leanBody && !DebugNoLean)
      {
        // lean grows smoothly with height (none at the sills, full by the waistline), the same for
        // every vertex, so neighbouring triangles never pull apart
        float k = Clamp((y - 0.15f) / 0.35f, 0, 1);
        float lean = roll * k * k * (3 - 2 * k);
        float cl = (float)Math.Cos(lean), sl = (float)Math.Sin(lean), yy = y - 0.15f;
        float lx = x * cl - yy * sl, ly = x * sl + yy * cl;
        x = lx; y = ly + 0.15f;
      }
      float ang = twist * (0.25f + 0.75f * Clamp(-z / 2f, 0, 1));
      if (Math.Abs(ang) > 1e-4f)
      {
        float sgn = ang >= 0 ? 1 : -1, x0 = -sgn * HalfTrack;  // pivot: outer wheels' contact line
        float u = sgn * (x - x0);
        float ca = (float)Math.Cos(Math.Abs(ang)), sa = (float)Math.Sin(Math.Abs(ang));
        float nu = u * ca - y * sa, ny = u * sa + y * ca;
        x = x0 + sgn * nu; y = ny;
      }
      return carP + carR * x + new V3(0, y, 0) + carF * z;
    }

    // ---------------- the car model (1969 Charger R/T, GT2/PSX style, by SMLiberato, CC-BY 4.0) ----------------
    static Model3D carModel; static bool carTried;
    public static bool FlipCar;                       // which end is the nose (set once the model is checked)
    float carHalfW = 0.8f, carRearZ = -2.1f, carRearAxle = -1.3f;

    static Model3D CarModel()
    {
      if (carTried) return carModel;
      carTried = true;
      try
      {
        using (var st = typeof(NightDrive).Assembly.GetManifestResourceStream("RetroVis.charger.glb"))
        using (var ms = new System.IO.MemoryStream())
        {
          if (st == null) return null;
          st.CopyTo(ms);
          var m = Model3D.LoadGlbBytes(ms.ToArray());
          m.Normalize(4.3f, FlipCar);
          carModel = m;
          AnalyzeCar(m);
        }
      }
      catch { carModel = null; }
      return carModel;
    }

    static readonly V3 ModelLight = new V3(0.35f, 0.8f, -0.45f).Norm();

    // Wheels: the triangles of the small (wheel) texture, grouped by corner. Each wheel spins about
    // its own axle; the front pair steers. Rear-facing body triangles carry the tail lights.
    static int[] wheelOf;                     // per triangle: wheel 0..3, or -1 for body
    static V3[] wheelCenter = new V3[4];
    static float[] wheelRadius = new float[4];
    static bool[] wheelFront = new bool[4], rearFace;

    static void AnalyzeCar(Model3D m)
    {
      int wheelMat = -1, fewest = int.MaxValue;
      for (int i = 0; i < m.Materials.Count; i++)
      {
        int n = m.Tris.FindAll(t => t.Mat == i).Count;
        var tex = m.Materials[i].Tex;
        if (m.Materials.Count > 1 && n > 0 && n < fewest && tex != null && tex.W <= 128) { fewest = n; wheelMat = i; }
      }
      WheelMat = wheelMat;
      wheelOf = new int[m.Tris.Count]; rearFace = new bool[m.Tris.Count];
      var lo = new V3[4]; var hi = new V3[4];
      for (int w = 0; w < 4; w++) { lo[w] = new V3(99, 99, 99); hi[w] = new V3(-99, -99, -99); }
      for (int i = 0; i < m.Tris.Count; i++)
      {
        var t = m.Tris[i];
        var c = (t.A + t.B + t.C) * (1f / 3);
        wheelOf[i] = -1;
        if (t.Mat == wheelMat && c.Y < m.Max.Y * 0.6f)
        {
          int w = (c.X < 0 ? 0 : 1) + (c.Z < 0 ? 0 : 2);         // 0,1 rear  2,3 front
          wheelOf[i] = w;
          foreach (var p in new[] { t.A, t.B, t.C })
          {
            lo[w] = new V3(Math.Min(lo[w].X, p.X), Math.Min(lo[w].Y, p.Y), Math.Min(lo[w].Z, p.Z));
            hi[w] = new V3(Math.Max(hi[w].X, p.X), Math.Max(hi[w].Y, p.Y), Math.Max(hi[w].Z, p.Z));
          }
        }
        else
        {
          var n = V3.Cross(t.B - t.A, t.C - t.A).Norm();
          rearFace[i] = n.Z < -0.6f && c.Z < m.Min.Z * 0.8f;
        }
      }
      // Rims first (they belong to whichever wheel they sit in), using the box-based estimate.
      AttachRims(m, lo, hi);
      // Some models ship with the front wheels already turned (this Charger: ~20°). Straighten every
      // wheel so its axle points along X, otherwise spinning it about X makes it wobble.
      for (int pass = 0; pass < 2; pass++) for (int w = 0; w < 4; w++) StraightenWheel(m, w);
      for (int w = 0; w < 4; w++) { lo[w] = new V3(99, 99, 99); hi[w] = new V3(-99, -99, -99); }
      for (int i = 0; i < m.Tris.Count; i++)
        if (wheelOf[i] >= 0)
          foreach (var p in new[] { m.Tris[i].A, m.Tris[i].B, m.Tris[i].C })
          {
            int w = wheelOf[i];
            lo[w] = new V3(Math.Min(lo[w].X, p.X), Math.Min(lo[w].Y, p.Y), Math.Min(lo[w].Z, p.Z));
            hi[w] = new V3(Math.Max(hi[w].X, p.X), Math.Max(hi[w].Y, p.Y), Math.Max(hi[w].Z, p.Z));
          }
      for (int w = 0; w < 4; w++)
      {
        // axle = least-squares circle through the tyre's vertices in the side view (Y-Z); the
        // bounding box centre is slightly off on these low-poly tyres and makes them wobble.
        var pts = new List<V3>();
        for (int i = 0; i < m.Tris.Count; i++) if (wheelOf[i] == w) { var t = m.Tris[i]; pts.Add(t.A); pts.Add(t.B); pts.Add(t.C); }
        float cx = (lo[w].X + hi[w].X) * 0.5f;
        if (FitCircle(pts, out float cy, out float cz, out float rad))
        { wheelCenter[w] = new V3(cx, cy, cz); wheelRadius[w] = rad; }
        else
        { wheelCenter[w] = (lo[w] + hi[w]) * 0.5f; wheelRadius[w] = Math.Max(0.1f, (hi[w].Y - lo[w].Y) * 0.5f); }
        wheelFront[w] = w >= 2;
      }
    }

    static void AttachRims(Model3D m, V3[] lo, V3[] hi)
    {
      // Rims/hubcaps painted on the body texture: side-facing body triangles lying well inside a
      // wheel's circle (side view) and within its width belong to that wheel too. (Not the body's
      // side stripe or arches, which only touch the circle's edge.)
      for (int i = 0; i < m.Tris.Count; i++)
      {
        if (wheelOf[i] >= 0) continue;
        var t = m.Tris[i];
        var nrm = V3.Cross(t.B - t.A, t.C - t.A).Norm();
        if (Math.Abs(nrm.X) < 0.75f) continue;
        for (int w = 0; w < 4 && wheelOf[i] < 0; w++)
        {
          var c = (lo[w] + hi[w]) * 0.5f; float r = (hi[w].Y - lo[w].Y) * 0.5f * 0.9f;
          bool inside = true;
          foreach (var p in new[] { t.A, t.B, t.C })
          {
            float dy = p.Y - c.Y, dz = p.Z - c.Z;
            if (dy * dy + dz * dz > r * r || p.X < lo[w].X - 0.04f || p.X > hi[w].X + 0.04f) { inside = false; break; }
          }
          if (inside) { wheelOf[i] = w; rearFace[i] = false; RimTris++; }
        }
      }
    }

    // Rotate a wheel's triangles about the vertical axis through their centre so the wheel's own
    // axle (normal of the best-fit plane through its vertices) lines up with X.
    static void StraightenWheel(Model3D m, int w)
    {
      var pts = new List<V3>();
      for (int i = 0; i < m.Tris.Count; i++) if (wheelOf[i] == w && m.Tris[i].Mat == WheelMat) { var t = m.Tris[i]; pts.Add(t.A); pts.Add(t.B); pts.Add(t.C); }
      if (pts.Count < 9) return;
      V3 mean = new V3(0, 0, 0); foreach (var p in pts) mean = mean + p; mean = mean * (1f / pts.Count);
      double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
      foreach (var p in pts) { var d = p - mean; xx += d.X * d.X; xy += d.X * d.Y; xz += d.X * d.Z; yy += d.Y * d.Y; yz += d.Y * d.Z; zz += d.Z * d.Z; }
      double tr = xx + yy + zz; double[] v = { 1, 0.05, 0.05 };
      for (int it = 0; it < 300; it++)        // smallest eigenvector of the covariance
      {
        double a = (tr - xx) * v[0] - xy * v[1] - xz * v[2], b = -xy * v[0] + (tr - yy) * v[1] - yz * v[2], c = -xz * v[0] - yz * v[1] + (tr - zz) * v[2];
        double l = Math.Sqrt(a * a + b * b + c * c); v[0] = a / l; v[1] = b / l; v[2] = c / l;
      }
      if (v[0] < 0) { v[0] = -v[0]; v[2] = -v[2]; }
      float phi = (float)Math.Atan2(v[2], v[0]);             // turn of the axle away from X
      if (Math.Abs(phi) < 0.02f) return;
      float cs = (float)Math.Cos(phi), sn = (float)Math.Sin(phi);
      V3 R(V3 p) { float x = p.X - mean.X, z = p.Z - mean.Z; return new V3(mean.X + x * cs + z * sn, p.Y, mean.Z - x * sn + z * cs); }
      for (int i = 0; i < m.Tris.Count; i++)
        if (wheelOf[i] == w) { var t = m.Tris[i]; t.A = R(t.A); t.B = R(t.B); t.C = R(t.C); m.Tris[i] = t; }
      Straightened++;
    }
    public static int Straightened;
    static int WheelMat = -1;
    public static int RimTris;
    public static bool DebugNoLean = Environment.GetEnvironmentVariable("ND_NOLEAN") == "1", DebugNoSpin = Environment.GetEnvironmentVariable("ND_NOSPIN") == "1";

    static bool FitCircle(List<V3> pts, out float cy, out float cz, out float r)
    {
      // Kasa fit: y² + z² + D y + E z + F = 0
      double syy = 0, szz = 0, syz = 0, sy = 0, sz = 0, n = pts.Count, sb = 0, sby = 0, sbz = 0;
      foreach (var p in pts)
      {
        double y = p.Y, z = p.Z, b = -(y * y + z * z);
        syy += y * y; szz += z * z; syz += y * z; sy += y; sz += z;
        sb += b; sby += b * y; sbz += b * z;
      }
      // normal equations for [D E F]
      double[,] A = { { syy, syz, sy }, { syz, szz, sz }, { sy, sz, n } };
      double[] B = { sby, sbz, sb };
      cy = cz = r = 0;
      if (n < 6 || !Solve3(A, B, out var x)) return false;
      double ccy = -x[0] / 2, ccz = -x[1] / 2, rr = Math.Sqrt(Math.Max(0, ccy * ccy + ccz * ccz - x[2]));
      if (rr < 0.05 || rr > 1.5) return false;
      cy = (float)ccy; cz = (float)ccz; r = (float)rr;
      return true;
    }

    static bool Solve3(double[,] a, double[] b, out double[] x)
    {
      x = new double[3];
      double det(double[,] m) => m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0]) + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
      double d = det(a);
      if (Math.Abs(d) < 1e-12) return false;
      for (int c = 0; c < 3; c++)
      {
        var m = (double[,])a.Clone();
        for (int rr = 0; rr < 3; rr++) m[rr, c] = b[rr];
        x[c] = det(m) / d;
      }
      return true;
    }
    public static string WheelInfo()
    {
      var sb = new System.Text.StringBuilder();
      var m = carModel;
      if (m != null)
        for (int w = 0; w < 4; w++)
        {
          // axle direction = normal of the best plane through the tyre (smallest-variance axis)
          var pts = new List<V3>();
          for (int i = 0; i < m.Tris.Count; i++) if (wheelOf[i] == w) { var t = m.Tris[i]; pts.Add(t.A); pts.Add(t.B); pts.Add(t.C); }
          V3 mean = new V3(0, 0, 0); foreach (var p in pts) mean = mean + p; mean = mean * (1f / pts.Count);
          double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
          foreach (var p in pts) { var d = p - mean; xx += d.X * d.X; xy += d.X * d.Y; xz += d.X * d.Z; yy += d.Y * d.Y; yz += d.Y * d.Z; zz += d.Z * d.Z; }
          // power iteration on the inverse-ish: use (trace*I - C) to get the smallest eigenvector of C
          double tr = xx + yy + zz; double[] v = { 1, 0.1, 0.1 };
          for (int it = 0; it < 200; it++)
          {
            double a = (tr - xx) * v[0] - xy * v[1] - xz * v[2], b = -xy * v[0] + (tr - yy) * v[1] - yz * v[2], c = -xz * v[0] - yz * v[1] + (tr - zz) * v[2];
            double l = Math.Sqrt(a * a + b * b + c * c); v[0] = a / l; v[1] = b / l; v[2] = c / l;
          }
          float rmin = 99, rmax = 0;
          foreach (var p in pts) { float dy = p.Y - wheelCenter[w].Y, dz = p.Z - wheelCenter[w].Z; float r = (float)Math.Sqrt(dy * dy + dz * dz); if (r > 0.05f) { rmin = Math.Min(rmin, r); rmax = Math.Max(rmax, r); } }
          sb.Append($"wheel {w}: axle dir ({v[0]:F3},{v[1]:F3},{v[2]:F3})  radius {rmin:F3}..{rmax:F3}  verts {pts.Count}\n");
        }
      for (int w = 0; w < 4; w++) sb.Append($"wheel {w}: centre ({wheelCenter[w].X:F3},{wheelCenter[w].Y:F3},{wheelCenter[w].Z:F3}) r {wheelRadius[w]:F3}\n");
      return sb.ToString();
    }

    float wheelSpin, steer, lastBass = 1;

    // Wheel vertex: spin about the axle (X), then steer (front wheels) about the vertical.
    V3 WheelPoint(V3 p, int w)
    {
      var c = wheelCenter[w];
      float y = p.Y - c.Y, z = p.Z - c.Z, x = p.X - c.X;
      float cs = (float)Math.Cos(wheelSpin), sn = (float)Math.Sin(wheelSpin);
      float y2 = y * cs - z * sn, z2 = y * sn + z * cs;
      if (wheelFront[w])
      {
        float cst = (float)Math.Cos(steer), sst = (float)Math.Sin(steer);
        float x3 = x * cst + z2 * sst, z3 = -x * sst + z2 * cst;
        x = x3; z2 = z3;
      }
      return new V3(c.X + x, c.Y + y2, c.Z + z2);
    }

    void DrawModelCar(Model3D m)
    {
      carHalfW = m.Max.X * 0.78f; carRearZ = m.Min.Z; carRearAxle = m.Min.Z * 0.62f;
      int edge = Neon(0.33f, 0.55f);
      int glowRed = (int)(256 * Math.Min(1.6f, 0.9f + 0.5f * Clamp(lastBass - 0.6f, 0, 1.4f)));
      for (int ti = 0; ti < m.Tris.Count; ti++)
      {
        var t = m.Tris[ti];
        int w = wheelOf != null ? wheelOf[ti] : -1;
        V3 pa = t.A, pb = t.B, pc = t.C;
        if (w >= 0) { pa = WheelPoint(pa, w); pb = WheelPoint(pb, w); pc = WheelPoint(pc, w); }
        leanBody = w < 0;                                           // body leans (smoothly by height); wheels stay planted
        V3 a = L(pa.X, pa.Y, pa.Z), b = L(pb.X, pb.Y, pb.Z), c = L(pc.X, pc.Y, pc.Z);
        bool tail = rearFace != null && rearFace[ti];
        var mat = m.Materials[t.Mat];
        if (Preset == 1)
        {
          r3.ModelTri(a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, 0, 256, false);
          r3.Line(a, b, edge); r3.Line(b, c, edge); r3.Line(c, a, edge);
          continue;
        }
        var n = V3.Cross(b - a, c - a).Norm();
        int shade = (int)(256 * (0.55f + 0.45f * Math.Abs(V3.Dot(n, ModelLight))));
        if (mat.Tex != null) r3.ModelTri(a, b, c, t.Au, t.Av, t.Bu, t.Bv, t.Cu, t.Cv, mat.Tex.Px, mat.Tex.W, mat.Tex.H, 0, shade, false, tail ? glowRed : 0);
        else r3.ModelTri(a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, mat.Color, shade, false);
      }
      leanBody = true;
      // halos around the tail lights (hidden when something is in front of them)
      if (Preset != 1)
        foreach (float side in new[] { -1f, 1f })
          if (r3.ProjectVisible(L(side * m.Max.X * 0.62f, m.Max.Y * 0.55f, m.Min.Z - 0.08f), out float hx, out float hy))
            r3Surface.Glow(hx, hy, 7 + 5 * (glowRed - 230) / 180f, Surface.Rgb(150, 12, 28));
    }

    void DrawCar(Surface s, AudioData a, V3 pos, float yaw)
    {
      carP = pos; carR = Right(yaw); carF = Fwd(yaw);
      var model = CarModel();
      if (model != null) { DrawModelCar(model); return; }
      int body = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(30, 140, 190) : Surface.Rgb(200, 30, 90);
      int dark = Preset == 1 ? 0 : Surface.Scale(body, 120);
      int glass = Preset == 1 ? 0 : Surface.Rgb(25, 30, 60);
      int o = Neon(0.33f);

      // wheels (inside the body width), body, cabin, spoiler
      leanBody = false;
      foreach (float wx in new[] { -0.8f, 0.8f })
        foreach (float wz in new[] { -1.3f, 1.35f })
          CarBox(wx, 0.0f, wz, 0.13f, 0.5f, 0.32f, Preset == 1 ? 0 : 0x1a1a20, Surface.Scale(o, 110));
      leanBody = true;
      CarBox(0, 0.22f, 0, 0.95f, 0.5f, 2.1f, body, o);
      float cy0 = 0.72f, cy1 = 1.15f;
      V3 b0 = L(-0.8f, cy0, -1.1f), b1 = L(0.8f, cy0, -1.1f), b2 = L(0.8f, cy0, 0.9f), b3 = L(-0.8f, cy0, 0.9f);
      V3 t0 = L(-0.62f, cy1, -0.72f), t1 = L(0.62f, cy1, -0.72f), t2 = L(0.62f, cy1, 0.42f), t3 = L(-0.62f, cy1, 0.42f);
      Quad(b0, b1, t1, t0, glass, o);
      Quad(b1, b2, t2, t1, dark, o);
      Quad(b2, b3, t3, t2, glass, o);
      Quad(b3, b0, t0, t3, dark, o);
      Quad(t0, t1, t2, t3, body, o);
      CarBox(0, 0.72f, -2.0f, 0.85f, 0.06f, 0.18f, dark, o);
      CarBox(-0.7f, 0.72f, -1.95f, 0.04f, 0.2f, 0.05f, dark, o);
      CarBox(0.7f, 0.72f, -1.95f, 0.04f, 0.2f, 0.05f, dark, o);

    }

    void CarBox(float x, float y, float z, float hw, float h, float hl, int color, int outline)
    {
      V3 p0 = L(x - hw, y, z - hl), p1 = L(x + hw, y, z - hl), p2 = L(x + hw, y, z + hl), p3 = L(x - hw, y, z + hl);
      V3 u0 = L(x - hw, y + h, z - hl), u1 = L(x + hw, y + h, z - hl), u2 = L(x + hw, y + h, z + hl), u3 = L(x - hw, y + h, z + hl);
      Quad(p0, p1, u1, u0, color, outline);
      Quad(p1, p2, u2, u1, color, outline);
      Quad(p2, p3, u3, u2, color, outline);
      Quad(p3, p0, u0, u3, color, outline);
      Quad(u0, u1, u2, u3, color, outline);
    }

    // ---------------- set pieces ----------------
    const int TunnelEvery = 650, TunnelStart = 320, TunnelLen = 80, OverpassEvery = 230;
    static bool InTunnel(long i) { long m = i % TunnelEvery; return m >= TunnelStart && m < TunnelStart + TunnelLen; }
    static bool NearTunnel(long i) { long m = i % TunnelEvery; return m >= TunnelStart - 12 && m < TunnelStart + TunnelLen + 12; }
    static readonly V3 Up = new V3(0, 1, 0);

    // Box with all six faces (we drive under overpasses, so the underside matters).
    void Box6(V3 c, V3 r, V3 f, float hw, float hd, float h, int color, int outline)
    {
      var up = Up * h;
      V3 p0 = c - r * hw - f * hd, p1 = c + r * hw - f * hd, p2 = c + r * hw + f * hd, p3 = c - r * hw + f * hd;
      Quad(p0, p1, p1 + up, p0 + up, color, outline);
      Quad(p1, p2, p2 + up, p1 + up, color, outline);
      Quad(p2, p3, p3 + up, p2 + up, color, outline);
      Quad(p3, p0, p0 + up, p3 + up, color, outline);
      Quad(p0 + up, p1 + up, p2 + up, p3 + up, color, outline);
      Quad(p0, p1, p2, p3, color, outline);
    }

    int Concrete => Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(95, 70, 85) : Surface.Rgb(40, 30, 64);

    void Overpass(V3 pa, V3 r, V3 f)
    {
      const float y = 7.2f;
      int o = Neon(0.75f);
      Box6(pa + Up * y, r, f, 80, 3.2f, 1.3f, Concrete, o);                       // deck across the road
      foreach (float side in new[] { -1f, 1f })
        Box6(pa + r * (side * (RoadHalf + Rumble + 2.2f)), r, f, 0.7f, 1.2f, y, Concrete, Surface.Scale(o, 170));
      // railings and a light strip under the deck
      r3.Line(pa - r * 80 + Up * (y + 2.2f) - f * 3.2f, pa + r * 80 + Up * (y + 2.2f) - f * 3.2f, Neon(0.8f, 0.8f));
      r3.Line(pa - r * 80 + Up * (y + 2.2f) + f * 3.2f, pa + r * 80 + Up * (y + 2.2f) + f * 3.2f, Neon(0.8f, 0.8f));
      float pulse = 0.5f + 0.5f * Clamp(smooth[2] * 1.4f, 0, 1);
      Quad(pa - r * (RoadHalf + 1) + Up * (y - 0.02f) - f * 0.3f, pa + r * (RoadHalf + 1) + Up * (y - 0.02f) - f * 0.3f,
           pa + r * (RoadHalf + 1) + Up * (y - 0.02f) + f * 0.3f, pa - r * (RoadHalf + 1) + Up * (y - 0.02f) + f * 0.3f,
           Neon(0.1f, pulse), 0, false, true);
    }

    void TunnelSegment(long i, V3 pa, V3 pb, V3 ra, V3 rb)
    {
      float wx = RoadHalf + Rumble + 0.6f, h = 6.8f, arch = 1.8f, wallTop = h - 1.3f;
      int wall = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(70, 55, 70) : Surface.Rgb(24, 18, 40);
      int ceil = Surface.Scale(wall, 200);
      foreach (float sd in new[] { -1f, 1f })
      {
        V3 a0 = pa + ra * (sd * wx), b0 = pb + rb * (sd * wx);
        V3 a1 = a0 + Up * wallTop, b1 = b0 + Up * wallTop;
        V3 a2 = pa + ra * (sd * (wx - arch)) + Up * h, b2 = pb + rb * (sd * (wx - arch)) + Up * h;
        Quad(a0, b0, b1, a1, wall, 0);
        Quad(a1, b1, b2, a2, ceil, 0);
        // equalizer panels on the walls: each segment is a spectrum band
        if ((i & 1) == 0)
        {
          int bi = (int)((i / 2) % bands.Length);
          float v = Clamp(smooth[bi], 0, 1);
          float top = 0.5f + (wallTop - 1.0f) * v * v;
          V3 ia = pa + ra * (sd * (wx - 0.05f)), ib = pb + rb * (sd * (wx - 0.05f));
          V3 gap = ib + (ia - ib) * 0.25f;                                 // leave a gap between panels
          Quad(ia + Up * 0.5f, gap + Up * 0.5f, gap + Up * top, ia + Up * top, Neon(bi / (float)bands.Length * 0.6f, 0.35f + 0.65f * v), 0, false, true);
        }
        // neon strips along the walls
        r3.Line(a0 + Up * 0.45f, b0 + Up * 0.45f, Neon(0.5f));
        r3.Line(a1, b1, Neon(0.6f, 0.7f));
      }
      V3 ca = pa + ra * (wx - arch) + Up * h, cb = pb + rb * (wx - arch) + Up * h, cc = pb - rb * (wx - arch) + Up * h, cd = pa - ra * (wx - arch) + Up * h;
      Quad(cd, ca, cb, cc, ceil, 0);
      // ceiling lights pulse with the mids
      if (i % 3 == 0)
      {
        float v = 0.4f + 0.6f * Clamp(smooth[8] * 1.3f, 0, 1);
        V3 m0 = pa + Up * (h - 0.03f), m1 = pa + (pb - pa) * 0.5f + Up * (h - 0.03f);
        Quad(m0 - ra * 1.6f, m0 + ra * 1.6f, m1 + ra * 1.6f, m1 - ra * 1.6f, Preset == 2 ? Surface.Scale(Surface.Rgb(255, 230, 180), (int)(256 * v)) : Neon(0.1f, v), 0, false, true);
      }
      // rings around the tunnel profile flash on the beat
      long m = i % TunnelEvery;
      if (i % 6 == 0 || m == TunnelStart || m == TunnelStart + TunnelLen - 1)
      {
        bool portal = m == TunnelStart || m == TunnelStart + TunnelLen - 1;
        int rc = Neon(0.33f + (i % 12) * 0.02f, portal ? 1f : 0.35f + 0.65f * kick);
        V3 l0 = pa - ra * wx, l1 = l0 + Up * wallTop, t0 = pa - ra * (wx - arch) + Up * h, t1 = pa + ra * (wx - arch) + Up * h, r1 = pa + ra * wx + Up * wallTop, r0 = pa + ra * wx;
        r3.Line(l0, l1, rc); r3.Line(l1, t0, rc); r3.Line(t0, t1, rc); r3.Line(t1, r1, rc); r3.Line(r1, r0, rc);
        if (portal)
        {
          // portal face: concrete frame around the opening
          var f = (pb - pa).Norm() * (m == TunnelStart ? -0.4f : 0.4f);
          V3 o0 = pa - ra * (wx + 4) + f, o1 = pa + ra * (wx + 4) + f;
          Quad(o0, pa - ra * wx + f, pa - ra * wx + Up * (h + 3) + f, o0 + Up * (h + 3), Concrete, rc);
          Quad(pa + ra * wx + f, o1, o1 + Up * (h + 3), pa + ra * wx + Up * (h + 3) + f, Concrete, rc);
          Quad(pa - ra * wx + Up * h + f, pa + ra * wx + Up * h + f, pa + ra * wx + Up * (h + 3) + f, pa - ra * wx + Up * (h + 3) + f, Concrete, rc);
        }
      }
    }

    // Green highway sign gantry over the road: "↓ ARTIST" and "↓ SONG".
    void Gantry(V3 pa, V3 r, V3 f)
    {
      EnsureSigns();
      int metal = Preset == 1 ? 0 : Surface.Rgb(70, 72, 80), o = Neon(0.15f, 0.8f);
      float px = RoadHalf + Rumble + 1.4f;
      foreach (float sd in new[] { -1f, 1f }) Box6(pa + r * (sd * px), r, f, 0.18f, 0.18f, 7.4f, metal, o);
      Box6(pa + Up * 6.8f, r, f, px + 0.3f, 0.2f, 0.45f, metal, o);
      SignBoard(pa - r * 3.0f + Up * 5.4f - f * 0.25f, r, 2.85f, 1.15f, artistSign);
      SignBoard(pa + r * 3.0f + Up * 5.4f - f * 0.25f, r, 2.85f, 1.15f, songSign);
    }

    void RoadSign(V3 pa, V3 r, V3 f)
    {
      EnsureSigns();
      float x = RoadHalf + Rumble + 2.6f;
      int metal = Preset == 1 ? 0 : Surface.Rgb(70, 72, 80);
      Box6(pa + r * x, r, f, 0.1f, 0.1f, 3.2f, metal, Neon(0.15f, 0.6f));
      SignBoard(pa + r * x + Up * 3.7f, r, 1.9f, 0.85f, albumSign);
    }

    void SignBoard(V3 c, V3 r, float hw, float hh, Sign sg)
    {
      if (sg == null) return;
      V3 tl = c - r * hw + Up * hh, tr = c + r * hw + Up * hh, br = c + r * hw - Up * hh, bl = c - r * hw - Up * hh;
      if (Preset == 1) { Quad(tl, tr, br, bl, 0, Neon(0.33f)); r3.TexQuad(tl, tr, br, bl, sg.Px, sg.W, sg.H, outlineOnly: true); return; }
      r3.TexQuad(tl, tr, br, bl, sg.Px, sg.W, sg.H, outlineOnly: false);
      r3.Line(tl, tr, Neon(0.15f, 0.6f)); r3.Line(tr, br, Neon(0.15f, 0.6f)); r3.Line(br, bl, Neon(0.15f, 0.6f)); r3.Line(bl, tl, Neon(0.15f, 0.6f));
    }

    sealed class Sign { public int[] Px; public int W, H; }
    Sign artistSign, songSign, albumSign;
    int signVersion = -1;

    void EnsureSigns()
    {
      int v; string artist, title, album;
      lock (TrackInfo.Lock) { v = TrackInfo.Version; artist = TrackInfo.Artist; title = TrackInfo.Title; album = TrackInfo.Album; }
      if (v == signVersion && artistSign != null) return;
      signVersion = v;
      if (string.IsNullOrWhiteSpace(artist)) artist = "Night Drive";
      if (string.IsNullOrWhiteSpace(title)) title = "Milkdrop Visualiser";
      artistSign = MakeSign("\u2193", artist, 320, 128);
      songSign = MakeSign("\u2193", title, 320, 128);
      albumSign = MakeSign("EXIT 37", string.IsNullOrWhiteSpace(album) ? "Next exit" : album, 256, 116);
    }

    // A normal-looking green highway sign (white border, white lettering) rendered with GDI+.
    static Sign MakeSign(string small, string text, int w, int h)
    {
      using (var bmp = new System.Drawing.Bitmap(w, h))
      using (var g = System.Drawing.Graphics.FromImage(bmp))
      {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(System.Drawing.Color.FromArgb(255, 0, 112, 60));
        using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 4)) g.DrawRectangle(pen, 6, 6, w - 13, h - 13);
        string t = text.ToUpperInvariant();
        string[] lines = { t };
        float size = h * 0.34f;
        System.Drawing.Font font = new System.Drawing.Font("Arial", size, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
        System.Drawing.SizeF sz = g.MeasureString(t, font);
        if (sz.Width > w - 30)
        {
          // two lines, split at the space nearest the middle
          int mid = t.Length / 2, cut = -1;
          for (int k = 0; k < t.Length / 2 && cut < 0; k++) { if (mid + k < t.Length && t[mid + k] == ' ') cut = mid + k; else if (mid - k > 0 && t[mid - k] == ' ') cut = mid - k; }
          if (cut > 0) lines = new[] { t.Substring(0, cut).Trim(), t.Substring(cut + 1).Trim() };
          size = h * (lines.Length > 1 ? 0.24f : 0.34f);
        }
        float widest;
        do
        {
          font.Dispose();
          font = new System.Drawing.Font("Arial", size, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
          widest = 0; foreach (var l in lines) widest = Math.Max(widest, g.MeasureString(l, font).Width);
          size *= 0.93f;
        } while (widest > w - 30 && size > 9);
        using (var small_ = new System.Drawing.Font("Arial", h * 0.2f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
        {
          g.DrawString(small, small_, System.Drawing.Brushes.White, 16, 12);
          float lh = font.GetHeight(g), y0 = lines.Length > 1 ? h * 0.3f : h * 0.38f;
          for (int li = 0; li < lines.Length; li++)
          {
            float lw = g.MeasureString(lines[li], font).Width;
            g.DrawString(lines[li], font, System.Drawing.Brushes.White, (w - lw) / 2, y0 + li * lh * 0.95f);
          }
        }
        font.Dispose();
        var s = new Sign { W = w, H = h, Px = new int[w * h] };
        var d = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, s.Px, y * w, w);
        bmp.UnlockBits(d);
        return s;
      }
    }

    // ---------------- stylised tyre smoke: continuous halftone ribbons ----------------
    struct SmokePt { public double X, Z; public float Y, Age, OX, OZ; public bool On; }
    readonly List<SmokePt>[] smokeTr = { new List<SmokePt>(), new List<SmokePt>() };
    const float SmokeLife = 1.5f;

    void AddSmoke(int w, V3 p, bool on)
    {
      var list = smokeTr[w];
      double X = p.X + originX, Z = p.Z + originZ;
      if (list.Count > 0)
      {
        var last = list[list.Count - 1];
        double dx = X - last.X, dz = Z - last.Z;
        if (dx * dx + dz * dz < 0.16) return;
        if (!on && !last.On) return;
      }
      var outDir = carR * (-Math.Sign(drift == 0 ? 1 : drift));     // blows to the outside of the drift
      list.Add(new SmokePt { X = X, Z = Z, Y = p.Y + 0.15f, OX = outDir.X, OZ = outDir.Z, On = on });
      if (list.Count > 400) list.RemoveAt(0);
    }

    void UpdateSmoke(float dt)
    {
      foreach (var list in smokeTr)
      {
        for (int i = 0; i < list.Count; i++) { var p = list[i]; p.Age += dt; p.Y += dt * (0.5f + p.Age * 0.8f); list[i] = p; }
        int drop = 0; while (drop < list.Count && list[drop].Age > SmokeLife) drop++;
        if (drop > 0) list.RemoveRange(0, drop);
      }
    }

    readonly float[] rx = new float[4], ry = new float[4];

    void DrawSmokeRibbons(AudioData a)
    {
      int edge, core;
      switch (Preset)
      {
        case 1: edge = Neon(0.33f, 0.55f); core = Neon(0.33f, 1f); break;
        case 2: edge = Surface.Rgb(200, 165, 175); core = Surface.Rgb(255, 245, 240); break;
        default: edge = Surface.Rgb(130, 105, 190); core = Surface.Rgb(232, 222, 255); break;
      }
      foreach (var list in smokeTr)
      {
        for (int i = list.Count - 1; i > 0; i--)
        {
          var p0 = list[i - 1]; var p1 = list[i];
          if (!p0.On || !p1.On) continue;
          float s0 = 0.6f * p0.Age * p0.Age, s1 = 0.6f * p1.Age * p1.Age;      // drift outward over time
          V3 w0 = new V3((float)(p0.X - originX + p0.OX * s0), p0.Y, (float)(p0.Z - originZ + p0.OZ * s0));
          V3 w1 = new V3((float)(p1.X - originX + p1.OX * s1), p1.Y, (float)(p1.Z - originZ + p1.OZ * s1));
          if (!r3.Project(w0, out float x0, out float y0, out float z0) || !r3.Project(w1, out float x1, out float y1, out float z1)) continue;
          float wd0 = (0.22f + p0.Age * 1.1f) * r3.F / z0, wd1 = (0.22f + p1.Age * 1.1f) * r3.F / z1;
          float dx = x1 - x0, dy = y1 - y0, len = (float)Math.Sqrt(dx * dx + dy * dy);
          if (len < 0.01f) continue;
          float nx = -dy / len, ny = dx / len;
          float life = 1 - p1.Age / SmokeLife;
          // scrolling bands make it read as a moving, textured strip
          float band = 0.75f + 0.25f * (float)Math.Sin(i * 0.9f - a.Time * 9f);
          float iz = 0.5f * (1 / z0 + 1 / z1);
          for (int layer = 0; layer < 2; layer++)
          {
            float k = layer == 0 ? 1f : 0.5f;
            rx[0] = x0 - nx * wd0 * k; ry[0] = y0 - ny * wd0 * k;
            rx[1] = x0 + nx * wd0 * k; ry[1] = y0 + ny * wd0 * k;
            rx[2] = x1 + nx * wd1 * k; ry[2] = y1 + ny * wd1 * k;
            rx[3] = x1 - nx * wd1 * k; ry[3] = y1 - ny * wd1 * k;
            float alpha = (layer == 0 ? 0.55f : 0.85f) * life * band;
            r3.DitherQuad(rx, ry, iz, layer == 0 ? edge : core, alpha);
          }
        }
      }
    }

    // ---------------- planes ----------------
    sealed class Plane { public double X, Z; public float Y, Heading, Speed, Age, Blink, Bank, SplitAt, Turn, Climb; public readonly List<TrailPt> Trail = new List<TrailPt>(); }
    readonly List<Plane> planes = new List<Plane>();
    float planeTimer = 1f, speedNow = 40f;

    void UpdatePlanes(float dt, V3 carPos, float heading)
    {
      planeTimer -= dt;
      // A pack in V formation flies straight over the car from behind, then breaks: the leader
      // pulls up, the wingmen bank away left and right one after another.
      if (planeTimer <= 0 && planes.Count == 0)
      {
        planeTimer = 7f + (float)rnd.NextDouble() * 6f;
        int n = 3 + rnd.Next(3);
        // aim down the stretch of road ahead (chord to a point ~140 units on), not the current heading
        Pose(carS + 140, out V3 ahead, out _);
        var dir = new V3(ahead.X - carPos.X, 0, ahead.Z - carPos.Z).Norm();
        float aim = (float)Math.Atan2(dir.X, dir.Z);
        var f = Fwd(aim); var r = Right(aim);
        float alt = 12 + (float)rnd.NextDouble() * 5, speed = speedNow + 26 + (float)rnd.NextDouble() * 12;
        float split = 2.6f + (float)rnd.NextDouble() * 0.6f;
        for (int k = 0; k < n; k++)
        {
          int rank = (k + 1) / 2, side = k == 0 ? 0 : (k % 2 == 1 ? -1 : 1);
          var start = carPos - f * (32 + rank * 7) + r * (side * rank * 6.5f);
          planes.Add(new Plane
          {
            X = start.X + originX, Z = start.Z + originZ, Y = carPos.Y + alt + rank * 0.6f,
            Heading = aim, Speed = speed, Blink = (float)rnd.NextDouble(),
            SplitAt = split + rank * 0.35f,                                   // outer jets break later
            Turn = side == 0 ? 0 : side * (0.55f + 0.2f * rank),              // rad/s
            Climb = side == 0 ? 9f : 4f + rank * 1.5f,
          });
        }
      }
      for (int i = planes.Count - 1; i >= 0; i--)
      {
        var p = planes[i];
        p.Age += dt; p.Blink += dt;
        float wantBank = 0;
        if (p.Age > p.SplitAt)
        {
          float t = Math.Min(1f, (p.Age - p.SplitAt) * 1.5f);
          p.Heading += p.Turn * t * dt;
          p.Y += p.Climb * t * dt;
          wantBank = Math.Sign(p.Turn) * 0.85f * t;
        }
        p.Bank += (wantBank - p.Bank) * Math.Min(1f, dt * 4f);
        p.X += Math.Sin(p.Heading) * p.Speed * dt; p.Z += Math.Cos(p.Heading) * p.Speed * dt;
        Age(p.Trail, dt, 1.8f);
        var tail = new TrailPt { X = p.X - Math.Sin(p.Heading) * 3.5, Z = p.Z - Math.Cos(p.Heading) * 3.5, Y = p.Y };
        if (p.Trail.Count == 0 || Math.Abs(p.Trail[p.Trail.Count - 1].X - tail.X) + Math.Abs(p.Trail[p.Trail.Count - 1].Z - tail.Z) > 1.5) p.Trail.Add(tail);
        if (p.Age > 8) planes.RemoveAt(i);
      }
    }

    void DrawPlanes()
    {
      int body = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(90, 80, 100) : Surface.Rgb(46, 44, 70);
      foreach (var p in planes)
      {
        var c = new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ));
        var f = Fwd(p.Heading); var r0 = Right(p.Heading);
        float bank = p.Bank;
        var r = r0 * (float)Math.Cos(bank) + Up * (float)Math.Sin(bank);
        var upP = Up * (float)Math.Cos(bank) - r0 * (float)Math.Sin(bank);
        int o = Neon(0.9f, 1f);
        const float sc = 1.0f;
        V3 P(float x, float y, float z) => c + r * (x * sc) + upP * (y * sc) + f * (z * sc);
        // small fighter: slim fuselage, delta wings, twin canted fins (not fogged, so they read against the sky)
        int pb = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(120, 110, 130) : Surface.Rgb(78, 74, 110);
        int pw = Preset == 1 ? 0 : Surface.Scale(pb, 200);
        var fr = r * (0.32f * sc); var fu = upP * (0.5f * sc); var ff = f * (6f * sc);
        V3 b0 = P(-0.32f, -0.25f, -3f);
        Quad(b0, b0 + fr * 2, b0 + fr * 2 + fu, b0 + fu, pb, o, false, true);
        Quad(b0 + fr * 2, b0 + fr * 2 + ff, b0 + fr * 2 + ff + fu, b0 + fr * 2 + fu, pb, o, false, true);
        Quad(b0, b0 + ff, b0 + ff + fu, b0 + fu, pb, o, false, true);
        Quad(b0 + fu, b0 + fr * 2 + fu, b0 + fr * 2 + fu + ff, b0 + fu + ff, pb, o, false, true);
        Quad(b0, b0 + fr * 2, b0 + fr * 2 + ff, b0 + ff, pw, o, false, true);
        Quad(P(-0.3f, 0.2f, 3f), P(0.3f, 0.2f, 3f), P(0, 0, 4.2f), P(0, 0, 4.2f), pb, o, false, true);          // nose
        Quad(P(-0.32f, 0, 1.6f), P(-3.4f, 0, -2.2f), P(-3.4f, 0, -2.8f), P(-0.32f, 0, -2.8f), pw, o, false, true); // delta wings
        Quad(P(0.32f, 0, 1.6f), P(3.4f, 0, -2.2f), P(3.4f, 0, -2.8f), P(0.32f, 0, -2.8f), pw, o, false, true);
        Quad(P(-0.25f, 0.25f, -1.6f), P(-0.9f, 1.7f, -2.9f), P(-0.9f, 1.7f, -3.2f), P(-0.25f, 0.25f, -3f), pb, o, false, true); // twin fins
        Quad(P(0.25f, 0.25f, -1.6f), P(0.9f, 1.7f, -2.9f), P(0.9f, 1.7f, -3.2f), P(0.25f, 0.25f, -3f), pb, o, false, true);
        if (r3.ProjectVisible(P(0, 0, -3.3f), out float ax, out float ay))
          r3Surface.Glow(ax, ay, 5, Surface.Rgb(255, 150, 60));                            // afterburner
        // blinking navigation lights
        bool on = (p.Blink % 1.0f) < 0.5f;
        if (on)
        {
          if (r3.ProjectVisible(P(-3.4f, 0, -2.5f), out float lx, out float ly)) r3Surface.Glow(lx, ly, 3, Surface.Rgb(255, 40, 40));
          if (r3.ProjectVisible(P(3.4f, 0, -2.5f), out float gx, out float gy)) r3Surface.Glow(gx, gy, 3, Surface.Rgb(40, 255, 80));
        }
        // contrail
        for (int i = 1; i < p.Trail.Count; i++)
        {
          float fade = 1 - Clamp(p.Trail[i].Age / 1.8f, 0, 1);
          r3.Line(T(p.Trail[i - 1], 0), T(p.Trail[i], 0), Surface.Scale(Preset == 1 ? Neon(0.9f) : Surface.Rgb(220, 220, 240), (int)(150 * fade)));
        }
      }
    }

    // ---------------- trails: tyre marks + tail-light streaks ----------------
    struct TrailPt { public double X, Z; public float Y, Age; public bool On; }
    readonly List<TrailPt>[] marks = { new List<TrailPt>(), new List<TrailPt>() };
    readonly List<TrailPt>[] streaks = { new List<TrailPt>(), new List<TrailPt>() };
    readonly List<TrailPt>[] heads = { new List<TrailPt>(), new List<TrailPt>() };
    const float MarkLife = 7f, StreakLife = 1.3f, HeadLife = 0.9f;

    void UpdateTrails(float dt)
    {
      foreach (var list in marks) Age(list, dt, MarkLife);
      foreach (var list in streaks) Age(list, dt, StreakLife);
      foreach (var list in heads) Age(list, dt, HeadLife);
      UpdateSmoke(dt);
      if (carF.X == 0 && carF.Z == 0) return;
      for (int w = 0; w < 2; w++)
      {
        float side = w == 0 ? -carHalfW : carHalfW;
        var wp = L(side, 0, carRearAxle);
        bool onGround = wp.Y - carP.Y < 0.08f && Math.Abs(drift) > 0.08f;
        Push(marks[w], wp, onGround, 0.35f);
        Push(streaks[w], L(side * 0.85f, 0.55f, carRearZ - 0.05f), true, 0.25f);
        AddSmoke(w, wp, onGround && Math.Abs(drift) > 0.1f);
      }
    }

    static void Age(List<TrailPt> list, float dt, float life)
    {
      for (int i = 0; i < list.Count; i++) { var p = list[i]; p.Age += dt; list[i] = p; }
      int drop = 0; while (drop < list.Count && list[drop].Age > life) drop++;
      if (drop > 0) list.RemoveRange(0, drop);
    }

    void Push(List<TrailPt> list, V3 p, bool on, float minGap)
    {
      double X = p.X + originX, Z = p.Z + originZ;
      if (list.Count > 0)
      {
        var last = list[list.Count - 1];
        double dx = X - last.X, dz = Z - last.Z;
        if (dx * dx + dz * dz < minGap * minGap) { last.On &= on; list[list.Count - 1] = last; return; }
      }
      list.Add(new TrailPt { X = X, Z = Z, Y = p.Y, On = on });
      if (list.Count > 900) list.RemoveAt(0);
    }

    V3 T(TrailPt p, float dy) => new V3((float)(p.X - originX), p.Y + dy, (float)(p.Z - originZ));

    void DrawTrails()
    {
      int markBase = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(28, 22, 30) : Surface.Rgb(6, 4, 12);
      foreach (var list in marks)
        for (int i = 1; i < list.Count; i++)
        {
          var a = list[i - 1]; var b = list[i];
          if (!a.On || !b.On) continue;
          V3 pa = T(a, 0.03f), pb = T(b, 0.03f);
          var dir = (pb - pa); var side = V3.Cross(dir, new V3(0, 1, 0)).Norm() * 0.13f;
          float fade = Clamp(b.Age / MarkLife, 0, 1);
          if (Preset == 1) { r3.Line(pa, pb, Surface.Scale(Neon(0.1f), (int)(140 * (1 - fade)))); continue; }
          Quad(pa - side, pa + side, pb + side, pb - side, Surface.Lerp(markBase, RoadColor, (int)(fade * fade * 256)), 0, false, true);
        }
      foreach (var list in streaks)
        for (int i = 1; i < list.Count; i++)
        {
          var a = list[i - 1]; var b = list[i];
          float f = 1 - Clamp(b.Age / StreakLife, 0, 1);
          if (f <= 0) continue;
          // red core with a neon tint, three stacked lines for a bolder ribbon
          int c = Surface.Scale(Surface.AddSat(Surface.Rgb(255, 25, 55), Surface.Scale(Neon(0f), 35)), (int)(240 * f * f));
          // a glowing ribbon (filled, emissive) with a bright core line
          float hh = 0.025f + 0.035f * f;
          Quad(T(a, -hh), T(b, -hh), T(b, hh), T(a, hh), Surface.Scale(c, 170), 0, false, true);
          r3.Line(T(a, 0), T(b, 0), Surface.AddSat(c, Surface.Scale(Surface.Rgb(255, 200, 210), (int)(120 * f))));
        }
    }
  }

  // ---------------- small 3D helpers ----------------
  public struct V3
  {
    public float X, Y, Z;
    public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
    public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator *(V3 a, float k) => new V3(a.X * k, a.Y * k, a.Z * k);
    public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public V3 Norm() { float l = (float)Math.Sqrt(X * X + Y * Y + Z * Z); return l > 1e-6f ? this * (1 / l) : this; }
  }

  // Software rasterizer: camera (with roll), near-plane clipping, depth-buffered flat-shaded
  // polygons with fog, and depth-tested additive lines for outlines.
  public sealed class Raster3D
  {
    Surface s;
    float[] depth = new float[1];                // 1/z, larger = nearer
    V3 cam, R, U, Fw;
    public float F, Cx, Cy, Yaw;
    public int Fog; public float FogStart = 100, FogEnd = 240;
    const float Near = 0.2f;
    static readonly V3 Light = new V3(0.35f, 0.8f, -0.45f).Norm();

    public void Begin(Surface surf, V3 camPos, V3 target, float fovScale, float rollAngle)
    {
      s = surf;
      if (depth.Length != s.W * s.H) depth = new float[s.W * s.H]; else Array.Clear(depth, 0, depth.Length);
      cam = camPos;
      Fw = (target - camPos).Norm();
      var r0 = V3.Cross(new V3(0, 1, 0), Fw).Norm();
      var u0 = V3.Cross(Fw, r0);
      float c = (float)Math.Cos(rollAngle), sn = (float)Math.Sin(rollAngle);
      R = r0 * c + u0 * sn;
      U = u0 * c - r0 * sn;
      F = s.H * fovScale; Cx = s.W * 0.5f; Cy = s.H * 0.5f;
      Yaw = (float)Math.Atan2(Fw.X, Fw.Z);
    }

    V3 ToCam(V3 p) { var d = p - cam; return new V3(V3.Dot(d, R), V3.Dot(d, U), V3.Dot(d, Fw)); }

    public bool Project(V3 world, out float x, out float y, out float z)
    {
      var c = ToCam(world); z = c.Z;
      if (c.Z < Near) { x = y = 0; return false; }
      x = Cx + c.X / c.Z * F; y = Cy - c.Y / c.Z * F;
      return true;
    }

    // Projects a point and tells whether it is in front of everything drawn so far.
    public bool ProjectVisible(V3 world, out float x, out float y)
    {
      if (!Project(world, out x, out y, out float z)) return false;
      int ix = (int)x, iy = (int)y;
      if ((uint)ix >= (uint)s.W || (uint)iy >= (uint)s.H) return false;
      return 1f / z >= depth[iy * s.W + ix] * 0.98f;
    }

    // Direction in the sky (azimuth from world +Z, elevation in radians) -> screen.
    public bool SkyPoint(float az, float el, out float x, out float y, bool force = false)
    {
      var d = new V3((float)(Math.Sin(az) * Math.Cos(el)), (float)Math.Sin(el), (float)(Math.Cos(az) * Math.Cos(el)));
      var c = new V3(V3.Dot(d, R), V3.Dot(d, U), V3.Dot(d, Fw));
      if (c.Z < 0.05f && !force) { x = y = 0; return false; }
      float z = Math.Max(0.05f, c.Z);
      x = Cx + c.X / z * F; y = Cy - c.Y / z * F;
      return force || (x > -s.W && x < s.W * 2);
    }

    readonly V3[] cin = new V3[8], cout = new V3[8];
    readonly float[] sx = new float[8], sy = new float[8], sz = new float[8];

    public void Poly(V3[] world, int n, int color, int outline, bool lit, bool emissive)
    {
      for (int i = 0; i < n; i++) cin[i] = ToCam(world[i]);
      int m = 0;   // near-plane clip (Sutherland-Hodgman)
      for (int i = 0; i < n; i++)
      {
        V3 a = cin[i], b = cin[(i + 1) % n];
        bool ia = a.Z >= Near, ib = b.Z >= Near;
        if (ia) cout[m++] = a;
        if (ia != ib) { float t = (Near - a.Z) / (b.Z - a.Z); cout[m++] = a + (b - a) * t; }
      }
      if (m >= 3)
      {
        int c = color; float zsum = 0;
        for (int i = 0; i < m; i++) { sz[i] = 1f / cout[i].Z; sx[i] = Cx + cout[i].X * sz[i] * F; sy[i] = Cy - cout[i].Y * sz[i] * F; zsum += cout[i].Z; }
        if (!emissive)
        {
          if (lit)
          {
            var nrm = V3.Cross(world[1] - world[0], world[2] - world[0]).Norm();
            float sh = 0.5f + 0.5f * Math.Abs(V3.Dot(nrm, Light));
            c = Surface.Scale(c, (int)(sh * 256));
          }
          float fz = Math.Max(0, Math.Min(1, (zsum / m - FogStart) / (FogEnd - FogStart)));
          c = Surface.Lerp(c, Fog, (int)(fz * 256));
        }
        for (int i = 1; i + 1 < m; i++) Tri(0, i, i + 1, c);
      }
      if (outline != 0)
        for (int i = 0; i < n; i++) Line(world[i], world[(i + 1) % n], outline);
    }

    void Tri(int a, int b, int c, int color)
    {
      float area = (sx[b] - sx[a]) * (sy[c] - sy[a]) - (sx[c] - sx[a]) * (sy[b] - sy[a]);
      if (Math.Abs(area) < 1e-3f) return;
      int x0 = Math.Max(0, (int)Math.Floor(Math.Min(sx[a], Math.Min(sx[b], sx[c])))), x1 = Math.Min(s.W - 1, (int)Math.Ceiling(Math.Max(sx[a], Math.Max(sx[b], sx[c]))));
      int y0 = Math.Max(0, (int)Math.Floor(Math.Min(sy[a], Math.Min(sy[b], sy[c])))), y1 = Math.Min(s.H - 1, (int)Math.Ceiling(Math.Max(sy[a], Math.Max(sy[b], sy[c]))));
      if (x0 > x1 || y0 > y1) return;
      float inv = 1f / area;
      float e0x = (sy[b] - sy[c]) * inv, e1x = (sy[c] - sy[a]) * inv;
      var px = s.Px; int W = s.W;
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f, pxs = x0 + 0.5f;
        float w0 = ((sx[b] - pxs) * (sy[c] - py) - (sx[c] - pxs) * (sy[b] - py)) * inv;
        float w1 = ((sx[c] - pxs) * (sy[a] - py) - (sx[a] - pxs) * (sy[c] - py)) * inv;
        int row = y * W;
        for (int x = x0; x <= x1; x++, w0 += e0x, w1 += e1x)
        {
          float w2 = 1 - w0 - w1;
          if (w0 < 0 || w1 < 0 || w2 < 0) continue;
          float iz = w0 * sz[a] + w1 * sz[b] + w2 * sz[c];
          int i = row + x;
          if (iz <= depth[i]) continue;
          depth[i] = iz; px[i] = color;
        }
      }
    }

    // Textured quad, corners clockwise from top-left (uv 0,0 / 1,0 / 1,1 / 0,1), perspective-correct.
    // outlineOnly: draws only the texture's bright pixels (lettering/border) as neon on black.
    readonly float[] tx = new float[4], ty = new float[4], tz = new float[4], tu = new float[4], tv = new float[4];
    public void TexQuad(V3 a, V3 b, V3 c, V3 d, int[] tex, int tw, int th, bool outlineOnly)
    {
      V3[] w = { a, b, c, d };
      float[] u = { 0, 1, 1, 0 }, v = { 0, 0, 1, 1 };
      float zsum = 0;
      for (int i = 0; i < 4; i++)
      {
        var cp = ToCam(w[i]);
        if (cp.Z < Near) return;                      // signs are never this close; skip rather than clip
        tz[i] = 1f / cp.Z; tx[i] = Cx + cp.X * tz[i] * F; ty[i] = Cy - cp.Y * tz[i] * F;
        tu[i] = u[i] * tz[i]; tv[i] = v[i] * tz[i]; zsum += cp.Z;
      }
      float fz = Math.Max(0, Math.Min(1, (zsum / 4 - FogStart) / (FogEnd - FogStart)));
      TexTri(0, 1, 2, tex, tw, th, fz, outlineOnly);
      TexTri(0, 2, 3, tex, tw, th, fz, outlineOnly);
    }

    // Textured (or flat) model triangle with per-vertex UVs; shade 0..256 multiplies the texel.
    public void ModelTri(V3 wa, V3 wb, V3 wc, float au, float av, float bu, float bv, float cu, float cv, int[] tex, int tw, int th, int flat, int shade, bool outlineOnly, int glowRed = 0)
    {
      var ca = ToCam(wa); var cb = ToCam(wb); var cc = ToCam(wc);
      if (ca.Z < Near || cb.Z < Near || cc.Z < Near) return;
      V3[] c3 = { ca, cb, cc }; float[] u = { au, bu, cu }, v = { av, bv, cv };
      for (int i = 0; i < 3; i++)
      {
        tz[i] = 1f / c3[i].Z; tx[i] = Cx + c3[i].X * tz[i] * F; ty[i] = Cy - c3[i].Y * tz[i] * F;
        tu[i] = u[i] * tz[i]; tv[i] = v[i] * tz[i];
      }
      float fz = Math.Max(0, Math.Min(1, ((ca.Z + cb.Z + cc.Z) / 3 - FogStart) / (FogEnd - FogStart)));
      modelShade = shade; modelFlat = flat; modelGlow = glowRed;
      TexTri(0, 1, 2, tex, tw, th, fz, outlineOnly);
      modelShade = 256; modelFlat = -1; modelGlow = 0;
    }
    int modelShade = 256, modelFlat = -1, modelGlow;

    void TexTri(int a, int b, int c, int[] tex, int tw, int th, float fog, bool outlineOnly)
    {
      float area = (tx[b] - tx[a]) * (ty[c] - ty[a]) - (tx[c] - tx[a]) * (ty[b] - ty[a]);
      if (Math.Abs(area) < 1e-3f) return;
      int x0 = Math.Max(0, (int)Math.Floor(Math.Min(tx[a], Math.Min(tx[b], tx[c])))), x1 = Math.Min(s.W - 1, (int)Math.Ceiling(Math.Max(tx[a], Math.Max(tx[b], tx[c]))));
      int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ty[a], Math.Min(ty[b], ty[c])))), y1 = Math.Min(s.H - 1, (int)Math.Ceiling(Math.Max(ty[a], Math.Max(ty[b], ty[c]))));
      if (x0 > x1 || y0 > y1) return;
      float inv = 1f / area; int fk = (int)(fog * 256);
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f;
        for (int x = x0; x <= x1; x++)
        {
          float pxs = x + 0.5f;
          float w0 = ((tx[b] - pxs) * (ty[c] - py) - (tx[c] - pxs) * (ty[b] - py)) * inv;
          float w1 = ((tx[c] - pxs) * (ty[a] - py) - (tx[a] - pxs) * (ty[c] - py)) * inv;
          float w2 = 1 - w0 - w1;
          if (w0 < 0 || w1 < 0 || w2 < 0) continue;
          float iz = w0 * tz[a] + w1 * tz[b] + w2 * tz[c];
          int i = y * s.W + x;
          if (iz <= depth[i]) continue;
          int t;
          if (tex == null && modelFlat == -2) { depth[i] = iz; continue; }   // depth only (hidden-line wireframe)
          if (tex == null) t = modelFlat;
          else
          {
            float uu = (w0 * tu[a] + w1 * tu[b] + w2 * tu[c]) / iz, vv = (w0 * tv[a] + w1 * tv[b] + w2 * tv[c]) / iz;
            int px = (int)Math.Floor(uu * tw) % tw, pyy = (int)Math.Floor(vv * th) % th;   // wrap (repeat)
            if (px < 0) px += tw; if (pyy < 0) pyy += th;
            int texel = tex[pyy * tw + px];
            if (((uint)texel >> 24) < 100) continue;                                      // alpha-cut
            t = texel & 0xFFFFFF;
          }
          // lit tail lights: red-dominant texels become emissive (no shading, no fog)
          if (modelGlow > 0)
          {
            int r = (t >> 16) & 255, g = (t >> 8) & 255, bl = t & 255;
            if (r > 70 && r > g * 2.6f && r > bl * 2.2f)
            {
              depth[y * s.W + x] = iz;
              s.Px[y * s.W + x] = Surface.Rgb(Math.Min(255, r * modelGlow / 160 + 40), Math.Min(255, g * modelGlow / 256 + 10), Math.Min(255, bl * modelGlow / 256 + 20));
              continue;
            }
          }
          if (modelShade != 256) t = Surface.Scale(t, modelShade);
          if (outlineOnly)
          {
            int bright = ((t >> 16) & 255) + ((t >> 8) & 255) + (t & 255);
            depth[i] = iz;
            s.Px[i] = bright > 500 ? Surface.Hsv(0.33f, 0.2f, 1f) : 0;
            continue;
          }
          depth[i] = iz;
          s.Px[i] = Surface.Lerp(t, Fog, fk);
        }
      }
    }

    // Screen-space quad filled with an ordered-dither (halftone) pattern: alpha = dot density.
    // Depth-tested against the scene, does not write depth.
    static readonly byte[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    public void DitherQuad(float[] qx, float[] qy, float iz, int color, float alpha)
    {
      if (alpha <= 0.02f) return;
      DitherTri(qx[0], qy[0], qx[1], qy[1], qx[2], qy[2], iz, color, alpha);
      DitherTri(qx[0], qy[0], qx[2], qy[2], qx[3], qy[3], iz, color, alpha);
    }

    void DitherTri(float ax, float ay, float bx, float by, float cx, float cy, float iz, int color, float alpha)
    {
      float area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
      if (Math.Abs(area) < 1e-3f) return;
      int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(s.W - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
      int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(s.H - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
      if (x0 > x1 || y0 > y1) return;
      float inv = 1f / area;
      int thr = (int)(alpha * 16);
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f;
        for (int x = x0; x <= x1; x++)
        {
          if (Bayer[(y & 3) * 4 + (x & 3)] >= thr) continue;
          float pxs = x + 0.5f;
          float w0 = ((bx - pxs) * (cy - py) - (cx - pxs) * (by - py)) * inv;
          float w1 = ((cx - pxs) * (ay - py) - (ax - pxs) * (cy - py)) * inv;
          if (w0 < 0 || w1 < 0 || 1 - w0 - w1 < 0) continue;
          int i = y * s.W + x;
          if (iz * 1.02f < depth[i]) continue;
          s.Px[i] = color;
        }
      }
    }

    // Depth-tested additive line (slightly in front, so edges show on their own faces).
    public void Line(V3 wa, V3 wb, int color)
    {
      V3 a = ToCam(wa), b = ToCam(wb);
      if (a.Z < Near && b.Z < Near) return;
      if (a.Z < Near) a = b + (a - b) * ((b.Z - Near) / (b.Z - a.Z));
      else if (b.Z < Near) b = a + (b - a) * ((a.Z - Near) / (a.Z - b.Z));
      float iza = 1 / a.Z, izb = 1 / b.Z;
      float xa = Cx + a.X * iza * F, ya = Cy - a.Y * iza * F, xb = Cx + b.X * izb * F, yb = Cy - b.Y * izb * F;
      float dx = xb - xa, dy = yb - ya;
      int steps = (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)));
      if (steps > 4000) return;
      if (steps < 1) steps = 1;
      for (int k = 0; k <= steps; k++)
      {
        float t = k / (float)steps;
        int x = (int)(xa + dx * t), y = (int)(ya + dy * t);
        if ((uint)x >= (uint)s.W || (uint)y >= (uint)s.H) continue;
        float iz = iza + (izb - iza) * t;
        int i = y * s.W + x;
        if (iz * 1.03f + 0.002f < depth[i]) continue;
        s.Px[i] = Surface.AddSat(s.Px[i], color);
      }
    }
  }
}
