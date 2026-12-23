using System;
using System.Collections.Generic;

namespace RetroVis
{
  // Canyon Run: a futuristic jet races through a canyon (bridges, monorails, tight drifting turns), dives into a
  // tunnel (revolver doors that turn to the beat, forks whose doors slam shut, a glass stretch under the sea),
  // comes out low over open water between battleships, and heads into the next canyon.
  // This file: the route, the flying, the camera and the frame. The scenery is in the CanyonRun*.cs files next to it.
  public sealed partial class CanyonRun : Vis
  {
    public override string Name => "Canyon Run";
    public override string[] Presets => new[] { "Golden hour", "Clear morning", "Midnight", "Scarlet dusk", "Teal haze (XFA-36A)" };
    public override bool Sharp => true;

    sealed class Look
    {
      public float SunAz, SunEl, Fog; public V3 Sun, Sky, Bounce, RockA, RockB, RockC, Sand, Top, Mid, Horizon, Glow, Water, CloudLit, CloudDark, Lamp, Lamp2; public bool Night;
    }
    static V3 C(int rgb) => new V3((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    static readonly Look[] looks =
    {
      new Look { SunAz = 0.75f, SunEl = 0.60f, Fog = 0.00092f, Sun = new V3(1.55f, 1.08f, 0.66f), Sky = new V3(0.50f, 0.50f, 0.66f), Bounce = new V3(0.42f, 0.25f, 0.14f),
        RockA = C(0xDB9A62), RockB = C(0xBC6F45), RockC = C(0xF2D3A6), Sand = C(0xD9B27C), Top = C(0x2F5C9E), Mid = C(0x88A6C4), Horizon = C(0xF6CFA0), Glow = new V3(0.9f, 0.55f, 0.22f), Water = C(0x14505A),
        CloudLit = C(0xFFE9CF), CloudDark = C(0xA08FA6), Lamp = C(0x46E0FF), Lamp2 = C(0xFF7A2E) },
      new Look { SunAz = -0.6f, SunEl = 0.75f, Fog = 0.0008f, Sun = new V3(1.35f, 1.28f, 1.12f), Sky = new V3(0.62f, 0.70f, 0.78f), Bounce = new V3(0.42f, 0.40f, 0.34f),
        RockA = C(0xC6C0AC), RockB = C(0x9FA090), RockC = C(0xEAE4D2), Sand = C(0xC9C4AE), Top = C(0x1F66B4), Mid = C(0x6FB0DC), Horizon = C(0xDCEEF2), Glow = new V3(0.45f, 0.45f, 0.4f), Water = C(0x0E5E78),
        CloudLit = C(0xFFFFFF), CloudDark = C(0xA9BCD0), Lamp = C(0x5BFFD0), Lamp2 = C(0xFFB02E) },
      new Look { SunAz = 0.4f, SunEl = 0.62f, Fog = 0.0010f, Sun = new V3(0.62f, 0.74f, 1.10f), Sky = new V3(0.27f, 0.31f, 0.54f), Bounce = new V3(0.14f, 0.12f, 0.24f),
        RockA = C(0x8A7C92), RockB = C(0x5C5474), RockC = C(0xA99CB4), Sand = C(0x8D88A2), Top = C(0x050818), Mid = C(0x101A3C), Horizon = C(0x35407A), Glow = new V3(0.22f, 0.26f, 0.42f), Water = C(0x07182E),
        CloudLit = C(0x8D9CC8), CloudDark = C(0x232A4C), Lamp = C(0xFF3FA8), Lamp2 = C(0x35D6FF), Night = true },
      new Look { SunAz = -0.45f, SunEl = 0.34f, Fog = 0.00105f, Sun = new V3(1.45f, 0.62f, 0.5f), Sky = new V3(0.52f, 0.40f, 0.66f), Bounce = new V3(0.34f, 0.15f, 0.18f),
        RockA = C(0xB0607A), RockB = C(0x6E3A5C), RockC = C(0xE0A08E), Sand = C(0xC49A9A), Top = C(0x2A1C58), Mid = C(0x8C4C8C), Horizon = C(0xFF9A78), Glow = new V3(1.0f, 0.42f, 0.25f), Water = C(0x2A2350),
        CloudLit = C(0xFFB49A), CloudDark = C(0x6A4478), Lamp = C(0xFFC23F), Lamp2 = C(0x7A5BFF) },
      new Look { SunAz = 0.5f, SunEl = 0.66f, Fog = 0.0011f, Sun = new V3(1.22f, 1.20f, 1.05f), Sky = new V3(0.54f, 0.64f, 0.66f), Bounce = new V3(0.30f, 0.34f, 0.30f),
        RockA = C(0x9AA295), RockB = C(0x66746E), RockC = C(0xD2D2BE), Sand = C(0xB4B29C), Top = C(0x20404C), Mid = C(0x55807F), Horizon = C(0xC9D6C6), Glow = new V3(0.55f, 0.55f, 0.42f), Water = C(0x0F4A4C),
        CloudLit = C(0xE6EEE4), CloudDark = C(0x6F8C8E), Lamp = C(0x39C6FF), Lamp2 = C(0xFF8A3C) },
    };
    Look look = looks[0]; V3 sunDir;

    // ---------------- small helpers ----------------
    static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ h >> 13) * 1274126177u; return ((h ^ h >> 16) & 0xFFFFFF) / 16777216f; }
    static float Smooth(float t) { t = Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    static float Step01(float a, float b, float x) => Smooth((x - a) / (b - a));
    static float Noise(float x, float y)                                  // 0..1
    {
      float fx = (float)Math.Floor(x), fy = (float)Math.Floor(y); int ix = (int)fx, iy = (int)fy; fx = Smooth(x - fx); fy = Smooth(y - fy);
      return Lerp(Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
    }
    static V3 Mul(V3 a, V3 b) => new V3(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
    static V3 Mix(V3 a, V3 b, float t) => a + (b - a) * t;
    static V3 Fwd(float h) => new V3(Sin(h), 0, Cos(h));
    static V3 Side(float h) => new V3(Cos(h), 0, -Sin(h));
    static readonly V3 Up = new V3(0, 1, 0);
    static float Ease(float dt, float rate) => 1 - (float)Math.Exp(-dt * rate);
    float Rnd(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
    static void Spring(ref float x, ref float v, float to, float stiff, float damp, float dt)
    {
      int n = Math.Max(1, (int)Math.Ceiling(dt / 0.008f)); float h = dt / n;
      for (int i = 0; i < n; i++) { v += (stiff * (to - x) - damp * v) * h; x += v * h; }
    }

    // ---------------- the route ----------------
    const double Step = 8;
    enum Kind { Canyon, Tunnel, Sea }
    sealed class Zone
    {
      public Kind Kind; public double S0, S1; public int Seed;
      public readonly List<(double S, float Len, float Angle)> Turns = new List<(double, float, float)>();
      public readonly List<(double S, float Y)> Height = new List<(double, float)>();
      public readonly List<Bridge> Bridges = new List<Bridge>(); public readonly List<Rail> Rails = new List<Rail>(); public readonly List<Spire> Spires = new List<Spire>();
      public readonly List<Track> Tracks = new List<Track>(); public readonly Dictionary<string, double> Marks = new Dictionary<string, double>(); public Slot Slot; public readonly List<Walker> Walkers = new List<Walker>(); public double NextWalker; public int WalkerSide, WalkerNo; public Slide Slide; public Falls Falls; public Wreckage TrainFall; public Dam Dam; public Walker Wader; public double Carrier; public readonly List<Mine> Mines = new List<Mine>(); public Race Race; public Heads Heads; public double Leap;
      public readonly List<Gate> Gates = new List<Gate>(); public double Glass0, Glass1; public readonly List<Ship> Ships = new List<Ship>(); public readonly List<Puff> Puffs = new List<Puff>();
      public float K(double s) { float k = 0; foreach (var t in Turns) if (s > t.S && s < t.S + t.Len) { float q = Sin((float)((s - t.S) / t.Len * Math.PI)); k += 2 * t.Angle / t.Len * q * q; } return k; }
      public float Y(double s)
      {
        if (s <= Height[0].S) return Height[0].Y;
        for (int i = 1; i < Height.Count; i++) if (s < Height[i].S) return Lerp(Height[i - 1].Y, Height[i].Y, Smooth((float)((s - Height[i - 1].S) / (Height[i].S - Height[i - 1].S))));
        return Height[Height.Count - 1].Y;
      }
    }
    sealed class Node
    {
      public double X, Z, S; public float Y, H, K, Ox, Oy; public Zone Zone;      // Ox, Oy: where the plane passed
      public V3[] P, L; public float[] V; public bool Lit; public float HalfL, HalfR; // canyon cross-section
      public V3[] Bed, BedL;                                                      // sea floor beside the glass tunnel
    }
    readonly List<Node> nodes = new List<Node>(); long first; readonly List<Zone> zones = new List<Zone>();
    readonly Random rnd = new Random(); int zoneNo; float routeHeading;
    static readonly string startAt = Environment.GetEnvironmentVariable("CR_START");      // tests: "tunnel", "sea", "glass", "split"

    static readonly float[] lookAt = Environment.GetEnvironmentVariable("CR_CAM") is string cam ? Array.ConvertAll(cam.Split(','), v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)) : null;      // tests: walk round the jet (angle, height, metres, turning)

    Zone ZoneAt(double s) { foreach (var z in zones) if (s < z.S1) return z; return null; }
    Node At(long i)
    {
      while (first + nodes.Count <= i) Grow();
      return nodes[(int)Math.Max(0, i - first)];
    }
    void Grow()
    {
      long i = first + nodes.Count; double s = i * Step;
      var z = ZoneAt(s); if (z == null) { AddZone(); z = ZoneAt(s); }
      var n = new Node { S = s, Zone = z, K = z.K(s), Y = z.Y(s) };
      if (nodes.Count > 0) { var p = nodes[nodes.Count - 1]; n.H = p.H + p.K * (float)Step; float m = (p.H + n.H) / 2; n.X = p.X + Math.Sin(m) * Step; n.Z = p.Z + Math.Cos(m) * Step; }
      nodes.Add(n);
    }
    void AddZone()
    {
      double s0 = zones.Count == 0 ? 0 : zones[zones.Count - 1].S1; int k = zoneNo++ % 3;
      var z = new Zone { Kind = (Kind)k, S0 = s0, Seed = rnd.Next(1000) };
      if (z.Kind == Kind.Canyon) MakeCanyon(z); else if (z.Kind == Kind.Tunnel) MakeTunnel(z); else MakeSea(z);
      zones.Add(z);
    }
    float TurnSign() => Math.Abs(routeHeading) > 0.55f ? -Math.Sign(routeHeading) : rnd.Next(2) * 2 - 1;      // keep heading roughly one way
    double AddTurn(Zone z, double s, float angle, float radius)
    {
      float a = angle * TurnSign(); routeHeading += a; float len = 2 * angle * radius; z.Turns.Add((s, len, a)); return s + len;
    }

    double originX, originZ;                                             // the world is drawn relative to here
    V3 Base(Node n) => new V3((float)(n.X - originX), n.Y, (float)(n.Z - originZ));
    void Pose(double s, out V3 p, out float h)
    {
      double q = s / Step; long i = (long)Math.Floor(q); float t = (float)(q - i); var a = At(i); var b = At(i + 1);
      // a bend, not a corner, between the nodes
      float bow = a.K * (float)(Step * Step) * 0.5f * t * (1 - t); h = a.H + (b.H - a.H) * t; var r = Side(h);
      p = new V3((float)(a.X + (b.X - a.X) * t - originX) - r.X * bow, a.Y + (b.Y - a.Y) * t, (float)(a.Z + (b.Z - a.Z) * t - originZ) - r.Z * bow);
    }
    void Passed(double s, out float x, out float y) { double q = s / Step; long i = (long)Math.Floor(q); float t = (float)(q - i); var a = At(i); var b = At(i + 1); x = Lerp(a.Ox, b.Ox, t); y = Lerp(a.Oy, b.Oy, t); }
    V3 On(double s, float x, float y) { Pose(s, out var p, out float h); return p + Side(h) * x + Up * y; }

    // ---------------- state ----------------
    readonly SkyRaster ras = new SkyRaster(); readonly MusicSense ears = new MusicSense(); Surface surf;
    double flown; float speed = 60, surge, surgeV, lift, barrel,  ox, oy, vx, vy, bank, bankV, drift, driftV, pitch, roll, rollT = -1, rollDir = 1, sinceRoll, rolls = 1, energy, kick, playing, silent, glare, time, camUp = 4, lookUp, camDist = 25, camRoll, camSide;
    bool ready, wasInside, wasEntering; int madeLook = -1, beatNo;
    readonly float[] kicks = new float[256], notes = new float[256]; int histAt; float histT;      // the last few seconds of the music, for light that runs away down the tunnel

    public override void Start(Surface s)
    {
      look = looks[Math.Max(0, Math.Min(looks.Length - 1, Preset))];
      sunDir = new V3(Sin(look.SunAz) * Cos(look.SunEl), Sin(look.SunEl), Cos(look.SunAz) * Cos(look.SunEl));
      if (!ready)
      {
        ready = true; MakePictures(); LoadModels(); At(200); flown = 160;
        if (startAt == "tunnel") flown = zones[0].S1 - 260;
        else if (startAt != null) { while (zones.Count < 4) AddZone(); var t = zones[1]; double mark = -1; foreach (var q in zones) if (mark < 0 && q.Marks.TryGetValue(startAt, out double m)) mark = m; flown = mark >= 0 ? Math.Max(160, mark) : startAt == "sea" ? zones[2].S0 - 150 : startAt == "glass" ? t.Glass0 - 200 : startAt == "far" ? zones[2].S1 - 1420 : startAt == "coast" ? zones[2].S1 - 1000 : startAt == "door" ? t.Gates.Find(g => g.Slam).S - 560 : startAt == "walls" ? t.Gates.Find(g => g.Walls != null).S - 420 : startAt == "split" ? t.Gates.Find(g => g.Split).S - 520 : startAt == "canyon2" ? zones[3].S0 + 200 : double.Parse(startAt, System.Globalization.CultureInfo.InvariantCulture); }
        At((long)(flown / Step) + 4);
      }
      if (madeLook != Preset) { madeLook = Preset; foreach (var n in nodes) { n.Lit = false; n.BedL = null; } }
    }
    public override void Resized(Surface s) { }

    public override void Render(Surface s, AudioData a, float dt)
    {
      surf = s; time += dt; Listen(a, dt);
      Lap(-1); Fly(dt);
      var here = ZoneAt(camS); bool tunnel = here.Kind == Kind.Tunnel;
      Aim(dt, here);
      // what is outside: the sky, or deep water around the tunnel (switched where the outside can't be seen)
      deep = tunnel && camS > here.S0 + 120 && camS < here.S1 - InView - 30;
      RunWar(dt); RunHazards(dt); SetAir(here); WatchWater(dt);
      DrawRoute(here);
      WorkFlaps(dt); DrawPlane();
      if (here.Kind != Kind.Tunnel || !deep) DrawShips();
      Lap(0); Tris = ras.Count; ras.Flush(); Lap(1); ras.Air(); Lap(2);
      DrawSeeThrough(here, dt);
      DrawTrails(dt); DrawFlames(); Lap(3);
      ras.Flush(); Lap(4);
      ras.Finish(); WetLens(s);
      if (glare > 0.01f) { int g = Surface.Scale(ToInt(Mix(look.Horizon, new V3(1, 1, 1), 0.4f)), (int)(glare * 200)); SkyRasterRows(s.H, y => { int r = y * s.W; for (int x = 0; x < s.W; x++) s.Px[r + x] = Surface.AddSat(s.Px[r + x], g); }); }
    }
    // Where the time goes, for the harness: queueing, solid things, air and water, queueing see-through things, drawing them.
    public static readonly double[] Cost = new double[5]; public static int Tris; readonly System.Diagnostics.Stopwatch lap = new System.Diagnostics.Stopwatch();
    void Lap(int k) { if (k >= 0) Cost[k] += lap.Elapsed.TotalMilliseconds; lap.Restart(); }
    static void SkyRasterRows(int h, Action<int> row) => System.Threading.Tasks.Parallel.For(0, h, row);
    static int ToInt(V3 c) => Surface.Rgbf(c.X, c.Y, c.Z);

    void Listen(AudioData a, float dt)
    {
      ears.Update(a, dt);
      silent = a.Volume > 0.004f ? 0 : silent + dt; playing += ((silent < 0.4f ? 1 : 0) - playing) * Ease(dt, 1.5f);
      energy += (ears.Energy * playing - energy) * Ease(dt, 1.2f);
      kick *= (float)Math.Exp(-dt * 5); if (ears.NewBeat) { kick = Math.Max(kick, 0.45f + 0.55f * ears.Beats[0].Strength); beatNo++; }
      histT += dt; while (histT > 1 / 60f) { histT -= 1 / 60f; histAt = (histAt + 1) & 255; kicks[histAt] = kick; notes[histAt] = Math.Max(ears.Level[9], ears.Level[13]); }
    }
    // The beat as it was `ago` seconds back.
    float Kick(float ago) => kicks[histAt - Math.Max(0, Math.Min(250, (int)(ago * 60))) & 255];
    float Band(int b) => ears.Level[Math.Max(0, Math.Min(MusicSense.Bands - 1, b))];

    // ---------------- flying ----------------
    double camS;
    void Fly(float dt)
    {
      var zone = ZoneAt(flown); float want = Lerp(52, 128 + 62 * energy + (zone.Kind == Kind.Sea ? 26 : 0), playing);      // no music: it idles along
      if (Racing(zone)) want = Lerp(52, 150, playing);       // one steady pace beside the trains
      speed += (want - speed) * Ease(dt, 0.8f);
      double was = flown; flown += speed * dt;
      At((long)((flown + 1500) / Step));
      long now = (long)(flown / Step);
      { var o = At(now); originX = o.X; originZ = o.Z; }
      while (first < now - 60) { nodes.RemoveAt(0); first++; }
      while (zones.Count > 1 && zones[0].S1 < first * Step - 50) zones.RemoveAt(0);
      zone = ZoneAt(flown); float k = At(now + 3).K, kNow = At(now).K;

      RunGates(dt);
      // Where to be, and when. Gates are met exactly; elsewhere the plane takes the racing line.
      float tx, ty, T; Gate g = NextGate(flown);
      float slide = Clamp(-kNow * 1500, -13, 13);                       // tight turns throw it wide
      if (zone.Kind == Kind.Canyon)
      {
        tx = slide + 6 * (Noise((float)(flown / 260), 3) * 2 - 1); ty = 1.5f * (Noise((float)(flown / 330), 9) * 2 - 1); T = 1.15f;
        foreach (var r in zone.Rails) if (flown > r.S0 - 100 && flown < r.S1) tx = r.Side > 0 ? Math.Min(tx, 9) : Math.Max(tx, -9);
        foreach (var b in zone.Bridges) if (b.S > flown - 25 && b.S < flown + speed * 1.7f) { Pose(b.S, out var bp, out _); if (!b.Over) ty = Math.Min(ty, b.Y - 13 - bp.Y); tx = Clamp(tx, -12, 12); T = Math.Max(0.35f, (float)(b.S - flown) / speed); break; }
        if (flown > zone.S1 - 330) { tx = ty = 0; T = Math.Max(0.3f, (float)(zone.S1 - 40 - flown) / speed); }
      }
      else if (zone.Kind == Kind.Sea)
      {
        tx = 26 * (Noise((float)(flown / 420), 5) * 2 - 1); ty = 1.4f * (Noise((float)(flown / 300), 7) * 2 - 1); T = 1.5f;
        dodging -= dt; dodgeWait -= dt; if (dodging > 0) { tx = dodgeX; ty = dodgeY; T = 0.85f; }
        foreach (var q in zone.Ships) if (q.S > flown - 110 && q.S < flown + 190) { float keep = Math.Abs(q.X) - (q.Size * (0.5f * Math.Abs(Sin(q.Turn)) + (q.Big ? 0.13f : 0.06f)) + 12); tx = q.X > 0 ? Math.Min(tx, keep) : Math.Max(tx, -keep); }
        if (flown > zone.S1 - 420) { tx = ty = 0; T = Math.Max(0.5f, (float)(zone.S1 - 60 - flown) / speed); }
      }
      else { tx = slide * 0.6f + 5 * (Noise((float)(flown / 560), 1) * 2 - 1); ty = 4 * (Noise((float)(flown / 470), 2) * 2 - 1); T = 1.5f; if (flown > zone.S1 - 200 || flown < zone.S0 + 60) { tx = ty = 0; T = 1.1f; } }
      if (g != null) g.Steer(this, ref tx, ref ty, ref T);
      bool orbit = false; float lean2 = 0; orbit = Swoop(g, dt, out lean2);
      var track = NextTrack(zone, g); int led = 0; if (track != null) { led = track.Follow(this, dt, out float l3); if (led == 2) { orbit = true; lean2 = l3; } }
      T = Math.Max(T, 0.05f);
      float ax = Clamp(6 * (tx - ox) / (T * T) - 4 * vx / T, -420, 420), ay = Clamp(6 * (ty - oy) / (T * T) - 4 * vy / T, -420, 420);
      if (T > 0.8f) { float hard = zone.Kind == Kind.Sea && dodging > 0 ? 2.1f : 1; ax = Clamp(ax, -70 * hard, 70 * hard); ay = Clamp(ay, -45 * hard, 45 * hard); }
      if (zone.Kind == Kind.Tunnel && !orbit && T > 0.8f) { float w = Ease(dt, 6), b = speed * speed; ax = bendX * b + (ax - bendX * b) * w; ay = bendY * b + (ay - bendY * b) * w; }      // the stick is moved, not thrown
      if (!orbit) { bendX = ax / (speed * speed); bendY = ay / (speed * speed); }
      int sub = Math.Max(1, (int)(dt / 0.004f)); float h = dt / sub;
      if (led == 1) ax = trackPull; else if (orbit) ax = 0; else if (T <= 0.8f) for (int i = 0; i < sub; i++) { float q = Math.Max(0.03f, T - i * h); vx += Clamp(6 * (tx - ox) / (q * q) - 4 * vx / q, -420, 420) * h; vy += Clamp(6 * (ty - oy) / (q * q) - 4 * vy / q, -420, 420) * h; ox += vx * h; oy += vy * h; }
      else { vx += ax * dt; vy += ay * dt; ox += vx * dt; oy += vy * dt; }
      for (long i = (long)(was / Step) + 1; i <= now + 3; i++) { var n = At(i); n.Ox = ox; n.Oy = oy; }
      CheckTricks(was);

      // Attitude: leans into bends and side-steps; in tight turns the nose swings in and the tail slides out.
      float tight = Clamp(Math.Abs(k) * 135, 0, 1), lean = Clamp(k * 175 + ax * 0.0085f, -1.45f, 1.45f), pace = Clamp(speed / 125, 0.4f, 1); lean *= pace;
      if (g != null && g.Slam) lean = Lerp(lean, g.Dir * 1.5708f, Step01(1.9f, 0.8f, (float)(g.S - flown) / speed));      // on its side through the last gap
      if (orbit) lean = lean2; else { float turns = (float)Math.Round((bank - lean) / (Math.PI * 2)) * (float)(Math.PI * 2); bank -= turns; }
      Spring(ref bank, ref bankV, lean, orbit ? 80 : 52, orbit ? 15 : 10.5f, dt); Feel(zone, dt);
      float slip = (orbit ? 0.3f : 1) * Clamp(k * 78, -0.8f, 0.8f) * (0.45f + 0.55f * tight) * (0.8f + 0.45f * energy + 0.12f * kick) * pace;
      Spring(ref drift, ref driftV, slip, 26, 7f, dt);
      Pose(flown + 6, out var pa, out _); Pose(flown - 6, out var pb, out _);
      pitch += (Clamp((pa.Y - pb.Y) / 12 + Clamp(vy / speed * 1.3f, -0.3f, 0.3f) + 0.10f * tight, -0.75f, 0.75f) - pitch) * Ease(dt, 7);
      // a roll only where the flying calls for one: tipping over a ridge into the dive, or snapping over into a hairpin
      sinceRoll += dt; bool entering = zone.Kind == Kind.Canyon && Math.Abs(kNow) < 0.002f && Math.Abs(At(now + 7).K) > 0.003f, tips = false;
      if (zone.Kind == Kind.Canyon) foreach (var b in zone.Bridges) if (b.Over && b.S + 6 > was && b.S + 6 <= flown) tips = true;
      if (rollT < 0 && sinceRoll > 3.5f && led == 0 && (track == null || track.S[0] - flown > speed * 2.2f) && playing > 0.3f && (tips || entering && !wasEntering) && rnd.Next(3) == 0) { rollT = 0; rolls = 1; rollDir = entering ? Math.Sign(At(now + 7).K) : rnd.Next(2) * 2 - 1; sinceRoll = 0; }
      wasEntering = entering;
      if (rollT >= 0) { if (rollT == 0) RollCount++; rollT += dt / (0.45f + 0.42f * rolls); roll = rollDir * Smooth(rollT) * rolls * (float)(Math.PI * 2); if (rollT >= 1) { rollT = -1; roll = 0; } }

      Pose(flown, out pos, out heading); pos = pos + Side(heading) * ox + Up * oy;
      // a barrel roll goes round as well as over; and a wing never dips into the water
      bool open = zone.Kind != Kind.Tunnel; barrel += ((open ? 3.6f : 0) - barrel) * Ease(dt, 3); pos = pos + Up * (barrel * (1 - Cos(roll))) - Side(heading) * (barrel * Sin(roll));
      bool overRails = OverRails(flown); float dip = open ? Math.Max(0, 7.6f * Math.Abs(Sin(bank + roll)) + 1.4f + (overRails ? 3.3f : 0) - pos.Y) : 0; lift += (dip - lift) * Ease(dt, dip > lift ? 14 : 3); pos.Y += Math.Max(lift, dip);
      if (open) low = Math.Min(low, pos.Y - 7.1f * Math.Abs(Sin(bank + roll)));
      float yaw = heading + drift + Clamp(vx / speed, -0.35f, 0.35f) * 0.6f, b2 = bank + roll;
      pf = (Fwd(yaw) * Cos(pitch) + Up * Sin(pitch)).Norm(); var r0 = Side(yaw); var u0 = V3.Cross(pf, r0);
      pr = r0 * Cos(b2) - u0 * Sin(b2); pu = u0 * Cos(b2) + r0 * Sin(b2);
      bool inside = zone.Kind == Kind.Tunnel; if (wasInside && !inside) glare = 1; wasInside = inside; glare *= (float)Math.Exp(-dt * 2.2f);
      if (jet != null) CheckDoors(was);
      g_ = Clamp(Math.Abs(k) * 135 + Math.Abs(ax) * 0.004f, 0, 1.3f);
    }
    V3 pos, pf, pr, pu, eye; float heading, g_;                            // g_: how hard it is turning

    // ---------------- camera: behind, following the very line the plane flew, so it fits through the same holes ----------------
    void Aim(float dt, Zone ignored)
    {
      var zone = ZoneAt(flown); bool tun = zone.Kind == Kind.Tunnel; var g = NextGate(flown - 40);
      bool tightSpot = g != null && g.S < flown + 120;
      camDist += ((tun ? 20 : zone.Kind == Kind.Sea ? 27 : 24) + 3 * energy - camDist) * Ease(dt, 1.4f);
      camUp += ((tun ? (tightSpot ? 1.9f : 3f) : zone.Kind == Kind.Sea ? 6 : 5) - camUp) * Ease(dt, 2.5f);
      Spring(ref surge, ref surgeV, (tun ? 1.8f : 4.5f) * kick * playing, 90, 15, dt);     // the beat kicks it away from us
      camS = flown - camDist - surge; Pose(camS, out var cp, out float ch); Passed(camS, out float hx, out float hy);
      camSide += ((tun ? 0 : -drift * 10) - camSide) * Ease(dt, 1.8f);       // swings out so the slide shows
      eye = cp + Side(ch) * (hx * (tun ? 1 : 0.8f) + camSide) + Up * (hy + camUp);
      if (!tun && eye.Y < 3) eye.Y = 3;
      Pose(flown + 55, out var ah, out _);
      var aim = pos + Up * (camUp * 0.55f) + (ah + Up * (oy + camUp * 0.55f) - pos - Up * (camUp * 0.55f)) * 0.34f;
      lookUp += ((zone.Kind == Kind.Canyon ? 5.2f * war : 0) - lookUp) * Ease(dt, 1.1f); aim = aim + Up * lookUp;      // leaves room for what goes on up there
      camRoll += (-0.40f * Sin(Clamp(Turned(bank), -2.2f, 2.2f)) - camRoll) * Ease(dt, 3.2f);
      if (lookAt != null) { var q = lookAt; float a = q[0] + q[3] * time; eye = pos + ((pf * Cos(a) + pr * Sin(a)) * Cos(q[1]) + pu * Sin(q[1])) * q[2]; aim = pos; }
      ras.Begin(surf, eye, aim, 0.72f - 0.0009f * (speed - 130), camRoll);
    }

    // ---------------- light and air ----------------
    bool deep; const float OutView = 1250, InView = 620;
    V3 Light(V3 n, float sun = 1)
    {
      float d = V3.Dot(n, sunDir) * sun; float up = 0.62f + 0.38f * n.Y;
      var c = look.Sky * up + look.Bounce * (0.6f - 0.4f * n.Y); return d > 0 ? c + look.Sun * d : c;
    }
    V3 SkyColor(V3 d)
    {
      float e = Math.Max(0, d.Y), t = Math.Min(1, e * 2.6f); var c = t < 0.45f ? Mix(look.Horizon, look.Mid, Smooth(t / 0.45f)) : Mix(look.Mid, look.Top, Smooth((t - 0.45f) / 0.55f));
      float sd = V3.Dot(d, sunDir); if (sd > 0) { float g = sd * sd; g *= g; float g2 = g * g; g2 *= g2; c += look.Glow * (0.38f * g + 0.75f * g2 * g2); }
      return c;
    }
    static readonly V3 deepTop = C(0x3FB6CC), deepMid = C(0x0E5C80), deepLow = C(0x052338);
    V3 SeaColor(V3 d)
    {
      float t = d.Y * 0.5f + 0.5f; var c = t < 0.5f ? Mix(deepLow, deepMid, t * 2) : Mix(deepMid, deepTop, Smooth((t - 0.5f) * 1.7f));
      return c * (look.Night ? 0.55f : 1f) * (0.92f + 0.12f * energy);
    }
    void SetAir(Zone z)
    {
      ras.Backdrop = deep ? (Func<V3, V3>)SeaColor : SkyColor;
      ras.OutDensity = deep ? 0.0032f : look.Fog; ras.InDensity = 0.0024f;
      ras.InsideFog = Mix(new V3(0.018f, 0.03f, 0.045f), TunnelTint(camS + 300), 0.10f + 0.08f * kick);
      ras.Water = !deep; ras.Waves = waves; ras.WaveX = originX; ras.WaveZ = originZ; ras.WaveTime = time % 10000; ras.WaveRough = z.Kind == Kind.Sea ? 0.24f : 0.13f;
      ras.WaterDeep = look.Water; ras.SunDir = sunDir; ras.SunColor = look.Sun * (look.Night ? 1f : 0.8f); ras.FoamLight = look.Night ? 0.35f : 1;
      ras.Clouds = deep ? null : clouds; ras.CloudX = originX + time * 9; ras.CloudZ = originZ + time * 4; ras.CloudLit = look.CloudLit; ras.CloudDark = look.CloudDark;
    }

    // ---------------- drawing helpers ----------------
    void Bill(V3 p, float w, float h, SkyTex t, V3 c, float a, bool add, float turn = 0, bool haze = true)
    {
      var m = ras.At(p); if (m.Z < 1) return; if (haze) a *= 1 - ras.Haze(m.Z, false); if (a <= 0.004f) return;
      float cs = Cos(turn), sn = Sin(turn); SkyVert a0 = m, a1 = m, a2 = m, a3 = m;
      a0.X += -w * cs - h * sn; a0.Y += -w * sn + h * cs; a1.X += w * cs - h * sn; a1.Y += w * sn + h * cs; a2.X += w * cs + h * sn; a2.Y += w * sn - h * cs; a3.X += -w * cs + h * sn; a3.Y += -w * sn - h * cs;
      a0.U = 0.004f; a0.V = 0.004f; a1.U = 0.996f; a1.V = 0.004f; a2.U = 0.996f; a2.V = 0.996f; a3.U = 0.004f; a3.V = 0.996f;
      a0.R = a1.R = a2.R = a3.R = c.X; a0.G = a1.G = a2.G = a3.G = c.Y; a0.B = a1.B = a2.B = a3.B = c.Z; a0.A = a1.A = a2.A = a3.A = a;
      ras.Quad(ref a0, ref a1, ref a2, ref a3, t, add ? SkyRaster.Additive : SkyRaster.Blend);
    }
    void Flat(V3 a, V3 b, V3 c, V3 d, SkyTex t, V3 col, int mode, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1, float alpha = 1)
    {
      var p = ras.At(a, u0, v0, col.X, col.Y, col.Z, alpha); var q = ras.At(b, u1, v0, col.X, col.Y, col.Z, alpha); var r = ras.At(c, u1, v1, col.X, col.Y, col.Z, alpha); var s = ras.At(d, u0, v1, col.X, col.Y, col.Z, alpha);
      ras.Quad(ref p, ref q, ref r, ref s, t, mode);
    }
    // A box from a to b, `w` wide and `h` high (centred), textured by the metre.
    void Beam(V3 a, V3 b, float w, float h, SkyTex t, V3 paint, float metres = 12, int mode = 0, float sun = 1, bool lit = true)
    {
      var d = b - a; float len = d.Length(); if (len < 1e-3f) return; d = d * (1 / len);
      if (!ras.Sees((a + b) * 0.5f, len * 0.5f + w + h)) return;
      var r = Math.Abs(d.Y) > 0.95f ? new V3(1, 0, 0) : V3.Cross(Up, d).Norm(); var u = V3.Cross(d, r); r = r * (w / 2); u = u * (h / 2);
      Face(a + r + u, a - r + u, b - r + u, b + r + u, u, w, len); Face(a + r - u, a - r - u, b - r - u, b + r - u, u * -1, w, len);
      Face(a + r + u, a + r - u, b + r - u, b + r + u, r, h, len); Face(a - r + u, a - r - u, b - r - u, b - r + u, r * -1, h, len);
      Face(a + r + u, a - r + u, a - r - u, a + r - u, d * -1, w, h); Face(b + r + u, b - r + u, b - r - u, b + r - u, d, w, h);
      void Face(V3 p, V3 q, V3 s, V3 o, V3 n, float across, float along)
      {
        if (V3.Dot(n, p - eye) >= 0) return; n = n.Norm(); var c = lit ? Mul(paint, Light(n, sun)) : paint;
        Flat(p, q, s, o, t, c, mode | SkyRaster.TwoSided, 0, 0, across / metres, along / metres);
      }
    }
  }
}
