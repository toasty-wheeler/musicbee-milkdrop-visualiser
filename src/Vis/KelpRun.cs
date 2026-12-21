using System;

namespace RetroVis
{
  // Over-the-shoulder view of a fish weaving forwards through a seaweed forest. Weeds grow up from the
  // sea bed and bend out towards the sides of the picture: light and colourful up close, dark
  // shapes further back, so dense that nothing shows behind them. The forest is the equaliser: bass kelp
  // stands on the left, treble on the right, and each one fills with light from the root up to its level.
  //
  // World: x right, y up (sea bed = 0), z forwards measured from the fish, so numbers stay small however
  // long it swims. Everything is drawn front to back with antialiased edges; pixels already
  // covered are skipped, which is what makes a forest this thick affordable.
  public sealed class KelpRun : Vis
  {
    public override string Name => "Kelp Run";
    public override string[] Presets => new[] { "Kelp Forest", "Midnight Glow", "Golden Hour", "Coral Garden" };
    public override bool Sharp => true;
    public override void Resized(Surface s) { }     // the world carries on at the new size

    struct Col
    {
      public float R, G, B;
      public Col(int rgb) { R = (rgb >> 16) & 255; G = (rgb >> 8) & 255; B = rgb & 255; }
      public static Col Mix(Col a, Col b, float t) { a.R += (b.R - a.R) * t; a.G += (b.G - a.G) * t; a.B += (b.B - a.B) * t; return a; }
    }

    sealed class Look
    {
      public Col Top, Mid, Deep, Floor, Sun, NearLit, NearDark, AltLit, AltDark, TuftLit, TuftDark, FarLit, FarDark, Glow, School;
      public float GlowGain = 1;
    }

    static readonly Look[] looks =
    {
      new Look { Top = new Col(0x5FC9C4), Mid = new Col(0x1E7C8C), Deep = new Col(0x0D4358), Floor = new Col(0x4E7F74), Sun = new Col(0xD8FFE0),
        NearLit = new Col(0xB9E05A), NearDark = new Col(0x2C6B2E), AltLit = new Col(0x7FD67A), AltDark = new Col(0x1B5C40), TuftLit = new Col(0xE0708A), TuftDark = new Col(0x5E2440),
        FarLit = new Col(0x072328), FarDark = new Col(0x021219), Glow = new Col(0xF6FFB0), School = new Col(0xDDEFF0) },
      new Look { Top = new Col(0x1B3A86), Mid = new Col(0x0E1D55), Deep = new Col(0x070D30), Floor = new Col(0x18265E), Sun = new Col(0x7FA6FF),
        NearLit = new Col(0x2FA8A8), NearDark = new Col(0x0C2C52), AltLit = new Col(0x5B6BD8), AltDark = new Col(0x1A1C58), TuftLit = new Col(0xB04CD8), TuftDark = new Col(0x2C1450),
        FarLit = new Col(0x04071B), FarDark = new Col(0x010208), Glow = new Col(0x7DFFF0), School = new Col(0x8FF5FF), GlowGain = 1.25f },
      new Look { Top = new Col(0xFFC978), Mid = new Col(0xC2703F), Deep = new Col(0x5E2C38), Floor = new Col(0xA9683F), Sun = new Col(0xFFF0B8),
        NearLit = new Col(0xF0B838), NearDark = new Col(0x7C4214), AltLit = new Col(0xC9C24A), AltDark = new Col(0x5A4A18), TuftLit = new Col(0xE8604A), TuftDark = new Col(0x641C28),
        FarLit = new Col(0x2D1518), FarDark = new Col(0x170810), Glow = new Col(0xFFF6C8), School = new Col(0xFFE9C0) },
      new Look { Top = new Col(0x7FD4FF), Mid = new Col(0x3A78CE), Deep = new Col(0x2A3A86), Floor = new Col(0xB08CB0), Sun = new Col(0xFFFFFF),
        NearLit = new Col(0xFF9CC4), NearDark = new Col(0x99386E), AltLit = new Col(0xB8A0FF), AltDark = new Col(0x51388E), TuftLit = new Col(0x7FF0C0), TuftDark = new Col(0x1E6E70),
        FarLit = new Col(0x16173C), FarDark = new Col(0x0C0D26), Glow = new Col(0xFFF0F8), School = new Col(0xFFE36A) },
    };
    Look look = looks[0];

    // ---------- state ----------
    readonly MusicSense sense = new MusicSense();
    double swum;                      // distance the fish has covered
    float time, speed = 2f, tail, vigour = 1, stroke = 1, camX, camYaw, fishRoll, pulse;
    bool placed;
    const int Bands = MusicSense.Bands, Hist = 64;
    readonly float[,] hist = new float[Hist, Bands];   // one row per 1/60 s, newest at histPos
    int histPos; float histClock;

    struct Bubble { public float X, Y, R, Wob; public double Z; }
    readonly Bubble[] bubbles = new Bubble[170]; int nextBubble;

    public override void Start(Surface s)
    {
      look = looks[Preset % looks.Length];
      BakeFish(Preset % looks.Length);
    }

    // The winding route the fish takes.
    float Path(double z) => Middle(z) + ForkSide(z) * Split(z);
    // The other way round at a fork (the same as Path everywhere else).
    float OtherPath(double z) => Middle(z) - ForkSide(z) * Split(z);
    float Middle(double z) => (float)(2.2 * Math.Sin(z * 0.42) + 0.9 * Math.Sin(z * 0.17 + 1)) * (1 - 0.72f * Near(z));

    // ---------- special places along the route ----------
    // Now and then the way splits around an island of kelp, or a wall of kelp stands across it with a round hole to dive through.
    enum Spot { None, Fork, Hole }
    const double Stretch = 62; const float HoleY = 2.25f;
    // Just big enough for the fish; the kelp gives way and stretches open behind it, which lets the camera follow.
    static float HoleSize(float past) => 0.5f + 0.8f * Smooth((past + 0.4f) / 2.2f);
    readonly int seed = Environment.TickCount & 0xFFFFF;
    Spot SpotAt(double z, out float d)          // d = how far z is past the middle of it
    {
      int n = (int)Math.Floor(z / Stretch); d = (float)(z - (n + 0.55) * Stretch);
      if (n < 0) return Spot.None;
      if (n < 2) return n == 0 ? Spot.Hole : Spot.Fork;       // one of each early on, then by chance
      float h = Hash(n, seed, 91);
      return h < 0.42f ? Spot.Fork : h < 0.86f ? Spot.Hole : Spot.None;
    }
    float Near(double z) => SpotAt(z, out float d) == Spot.None ? 0 : Smooth((21 - Math.Abs(d)) / 9);     // the route straightens out there
    float Split(double z) => SpotAt(z, out float d) == Spot.Fork ? 3.3f * Smooth((13 - Math.Abs(d)) / 8) : 0;
    // The kelp opens into a clearing before the ways part, so the island is seen standing in the middle first.
    float Opening(double z) => SpotAt(z, out float d) == Spot.Fork ? 3.3f * Smooth((18 - Math.Abs(d)) / 6) : 0;
    const float IslandEnd = 7.6f;
    float ForkSide(double z) => Hash((int)Math.Floor(z / Stretch), seed, 92) < 0.5f ? -1 : 1;

    static float Hash(int a, int b, int c)
    {
      uint h = (uint)a * 374761393u + (uint)b * 668265263u + (uint)c * 2246822519u;
      h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; h *= 2654435769u; h ^= h >> 15;
      return (h & 0xFFFFFF) / 16777216f;
    }
    static float Smooth(float t) { t = Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    // ---------- camera ----------
    V3 cam, cr, cu, cf; float F, Cx, Cy;

    bool Project(float x, float y, float z, out float sx, out float sy, out float d)
    {
      float dx = x - cam.X, dy = y - cam.Y, dz = z - cam.Z;
      d = dx * cf.X + dy * cf.Y + dz * cf.Z;
      if (d < 0.25f) { sx = sy = 0; return false; }
      float k = F / d;
      sx = Cx + (dx * cr.X + dy * cr.Y + dz * cr.Z) * k;
      sy = Cy - (dx * cu.X + dy * cu.Y + dz * cu.Z) * k;
      return true;
    }

    // ---------- draw list ----------
    enum Kind : byte { Strip, Fish, Glow, Bubble }
    struct Item
    {
      public Kind Kind; public Grower From; public int Start, Count, Left, Right, Top, Bottom;
      public float Alpha, X, Y, Rad; public Col Dark, Lit, Glow;
    }
    Item[] items = new Item[2048]; float[] keys = new float[2048]; int[] order = new int[2048]; int nItems;

    ref Item Add(Kind k, float depth)
    {
      if (nItems == items.Length) { Array.Resize(ref items, nItems * 2); Array.Resize(ref keys, nItems * 2); Array.Resize(ref order, nItems * 2); }
      keys[nItems] = -depth; order[nItems] = nItems;
      items[nItems] = default; items[nItems].Kind = k; items[nItems].Alpha = 1;
      return ref items[nItems++];
    }

    // Builds stems and leaves; several work side by side, each on its own share of the forest.
    sealed class Grower
    {
    readonly KelpRun o; public Grower(KelpRun owner) { o = owner; }
    public Item[] Items = new Item[512]; public float[] Depth = new float[512]; public int Count; int nPts;
    public float[] plx = new float[8192], ply = new float[8192], prx = new float[8192], pry = new float[8192], pli = new float[8192];
    public float Fade = 1;  // see-through while a plant is still appearing
    public float Ruffle;    // wavy leaf edges, only up close
    public bool Near;       // the plant being built is close enough to need extra smooth curves
    public void Clear() { Count = 0; nPts = 0; }
    // One leaf or stem being built: centre line in world space with a half width and a light level.
    readonly float[] bx = new float[40], by = new float[40], bw = new float[40], bl = new float[40]; int bn; bool bad;
    float bDepth, bNear;    // depth of the root, and of the nearest part in view
    public void Point(float x, float y, float z, float half, float light)
    {
      if (bad || !o.Project(x, y, z, out float sx, out float sy, out float d)) { bad = true; return; }     // the rest is beside or above the lens, out of view
      if (bn == 0) { bDepth = d; bNear = 1e9f; }
      if (sy > -0.15f * o.H && sy < 1.15f * o.H && d < bNear) bNear = d;
      bx[bn] = sx; by[bn] = sy; bw[bn] = half * o.F / d; bl[bn] = light; bn++;
    }

    public void Finish(Col lit, Col dark, float depthBias, float darken = 1)
    {
      int n = bn; bn = 0; bad = false;
      if (n < 2) return;
      float alpha = Smooth((bNear - 0.5f) / 0.8f) * Smooth((FarEnd - bDepth) / 3f) * Fade;
      if (alpha <= 0.01f) return;
      float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
      if (nPts + n > plx.Length)
      {
        int m = plx.Length * 2;
        Array.Resize(ref plx, m); Array.Resize(ref ply, m); Array.Resize(ref prx, m); Array.Resize(ref pry, m); Array.Resize(ref pli, m);
      }
      for (int i = 0; i < n; i++)
      {
        int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1);
        float dx = bx[b] - bx[a], dy = by[b] - by[a], l = (float)Math.Sqrt(dx * dx + dy * dy);
        if (l < 1e-3f) { dx = 0; dy = 1; l = 1; }
        float nx = dy / l * bw[i], ny = -dx / l * bw[i];
        int p = nPts + i;
        plx[p] = bx[i] - nx; ply[p] = by[i] - ny; prx[p] = bx[i] + nx; pry[p] = by[i] + ny; pli[p] = bl[i];
        x0 = Math.Min(x0, Math.Min(plx[p], prx[p])); x1 = Math.Max(x1, Math.Max(plx[p], prx[p]));
        y0 = Math.Min(y0, Math.Min(ply[p], pry[p])); y1 = Math.Max(y1, Math.Max(ply[p], pry[p]));
      }
      if (x1 < 0 || y1 < 0 || x0 >= o.W || y0 >= o.H) return;
      if (Count == Items.Length) { Array.Resize(ref Items, Count * 2); Array.Resize(ref Depth, Count * 2); }
      Depth[Count] = bDepth + depthBias; ref var it = ref Items[Count++]; it = default; it.From = this;
      it.Start = nPts; it.Count = n; nPts += n;
      it.Left = (int)Math.Max(0, x0); it.Right = (int)Math.Min(o.W - 1, x1); it.Top = (int)Math.Max(0, y0); it.Bottom = (int)Math.Min(o.H - 1, y1);
      // light in front, dark at the back
      float far = (float)Math.Sqrt(Clamp((bDepth - 2.4f) / 9.5f, 0, 1)) * darken;
      it.Lit = Col.Mix(lit, o.look.FarLit, far); it.Dark = Col.Mix(dark, o.look.FarDark, far); it.Glow = Col.Mix(o.look.Glow, o.look.FarLit, far * 0.88f);
      it.Alpha = alpha;
    }

    }
    const int Growers = 8; Grower[] growers;

    int W, H;
    const float FarEnd = 23;

    // ---------- frame ----------
    public override void Render(Surface s, AudioData a, float dt)
    {
      W = s.W; H = s.H; nItems = 0;
      Move(a, dt);
      Background();
      Weeds();
      Fish();
      Bubbles(a, dt);
      Specks(a);
      Array.Sort(keys, order, 0, nItems);
      if (open.Length != W * H) { open = new byte[W * H]; tiles = (W + 31) / 32; openIn = new int[tiles * H]; }
      var surf = s;
      Raster3D.Rows(0, H, (y0, y1) => Paint(surf, y0, y1));
    }

    void Move(AudioData a, float dt)
    {
      time += dt;
      sense.Update(a, dt);
      histClock += dt * 60;
      for (int guard = 0; histClock >= 1 && guard < 8; guard++, histClock--)
      {
        histPos = (histPos + 1) % Hist;
        for (int b = 0; b < Bands; b++) hist[histPos, b] = sense.Level[b];
      }
      if (histClock > 1) histClock = 0;

      if (sense.NewBeat) flash = 0;
      flash += dt; pulse = sense.Beats[0].Strength * Smooth(flash / 0.05f) * (float)Math.Exp(-flash * 4);

      // Quiet parts cruise, full parts race. On top of that it surges with each tail stroke, and the strokes fall on the beat.
      float beatRate = sense.Conf > 0.25f ? sense.Bpm / 60 : 1.6f, inBeat = (float)(sense.BeatPos - Math.Floor(sense.BeatPos));
      steady += ((sense.Conf > 0.25f ? 1 : 0) - steady) * Math.Min(1, dt * 1.5f);
      cruise += (1.7f + 1.8f * sense.Energy - cruise) * Math.Min(1, dt * 0.45f);
      // Fish and camera glide along together at an even pace. Through a hole they gather speed, from the middle of the roll
      // until the fish is out, and lose it again just as gradually.
      Spot here = SpotAt(swum, out float past);
      push = here == Spot.Hole ? Smooth((past + 3.6f) / 4.2f) * Smooth((7 - past) / 5.5f) : 0;
      float sway = here == Spot.Hole ? 1 - Smooth((9 - Math.Abs(past)) / 2.5f) : 1;       // no surging with the beat during the big move
      float back = 1.95f + (cruise - 2.5f) * 0.12f + 0.12f * push + 0.045f * steady * sway * Sin((inBeat - 0.2f) * 6.2832f);
      track += cruise * (1 + 0.36f * push) * dt;
      double was = swum; swum = track + back; speed = dt > 0 ? (float)(swum - was) / dt : cruise;
      here = SpotAt(swum, out past);
      vigour += (0.75f + 0.55f * sense.Energy - vigour) * Math.Min(1, dt * 1.5f);
      if (beatRate > 1.75f) stroke = 1; else if (beatRate < 1.45f) stroke = 2;            // one sweep per beat; there and back on slow songs
      float off = (float)(sense.BeatPos * stroke * 0.5 - tail / 6.283185307); off = (off - (float)Math.Floor(off * 2 + 0.5f) * 0.5f) * 6.2832f;
      tail += dt * 3.14159f * stroke * beatRate * (1 + steady * (1 - push) * Clamp(off * 0.8f, -0.35f, 0.35f)) + dt * 15 * push;   // hard strokes while pushing

      float slope = (Path(swum + 0.3) - Path(swum - 0.3)) / 0.6f;
      fishX = Path(swum); fishY = 1.95f + 0.28f * Sin(time * 0.53f) + 0.12f * Sin(time * 1.31f);
      fishPitch = 0.28f * 0.53f * Cos(time * 0.53f) * 0.6f;
      float tuck = 0;
      float baseX = fishX, turnX = 0, turnY = 0; barrel = 0;
      if (here == Spot.Hole)
      {
        fishY += (HoleY - fishY) * Smooth((10 - Math.Abs(past)) / 3);                    // line up with the hole
        tuck = Smooth(past < 0 ? (past + 6.5f) / 6 : (10.5f - past) / 6);              // the camera drifts in behind the fish, and out again after
        // One move from start to finish: twice around the inside of an unseen funnel that tightens into the hole, nose along the
        // curve, then still spinning through the hole and winding down on the other side. Starts on a beat if one comes in time.
        const float Beyond = 2.8f;
        float need = Clamp(cruise * 1.25f, 2.6f, 5), left = -past;
        if (left < -Beyond || left > need * 1.25f) rollFrom = 0;
        else if (rollFrom == 0 && left > 1 && (sense.NewBeat || left < need)) rollFrom = left;
        if (rollFrom > 0)
        {
          float side = ForkSide(swum), whole = rollFrom + Beyond, p = 1 - (left + Beyond) / whole, hole = rollFrom / whole, len = whole * 0.01f;
          Corkscrew(p, hole, out float a1, out turnX, out turnY); Corkscrew(p + 0.01f, hole, out _, out float nx, out float ny);
          barrel = a1 * side; slope += Clamp(0.75f * (nx - turnX) / len, -1.1f, 1.1f) * side; turnX *= side;
          fishPitch += (float)Math.Atan(Clamp(0.75f * (ny - turnY) / len, -1.1f, 1.1f));
        }
      }
      else rollFrom = 0;
      float levelY = fishY; fishX += turnX; fishY += turnY; lineX = baseX;
      fishYaw = (float)Math.Atan(slope);
      float bend = (float)(Path(swum + 1) - 2 * Path(swum) + Path(swum - 1));
      fishRoll += (Clamp(-bend * 1.3f, -0.7f, 0.7f) - fishRoll) * Math.Min(1, dt * 5);

      // Shoulder camera: follows a little way behind on the same route, up and to the right.
      float wantX = Path(swum - back * 0.8) * 0.8f + baseX * 0.2f + 0.95f - 0.88f * tuck;
      float wantYaw = (float)Math.Atan2(Path(swum + 3.4) * 0.75f + baseX * 0.25f - wantX + 0.02f, back + 3.4f);
      if (!placed) { camX = wantX; camYaw = wantYaw; placed = true; }
      float k = Math.Min(1, dt * 7);
      camX += (wantX - camX) * k; camYaw += (wantYaw - camYaw) * k;
      camY += (levelY + 0.8f - 0.5f * tuck - camY) * (camY == 0 ? 1 : Math.Min(1, dt * 9));
      cam = new V3(camX, camY, -back);
      float pitch = -0.19f + 0.08f * tuck;
      cf = new V3(Sin(camYaw) * Cos(pitch), Sin(pitch), Cos(camYaw) * Cos(pitch));
      var r0 = V3.Cross(new V3(0, 1, 0), cf).Norm(); var u0 = V3.Cross(cf, r0);
      float roll = fishRoll * 0.16f * (1 - tuck);
      cr = r0 * Cos(roll) + u0 * Sin(roll); cu = u0 * Cos(roll) - r0 * Sin(roll);
      F = Math.Max(H * 0.85f, W * 0.42f); Cx = W * 0.5f; Cy = H * 0.5f;
    }
    double track; float push;
    float rollFrom, barrel, camY, lineX;      // lineX: where the fish would be without the roll
    float flash = 9, steady, cruise = 2;
    float fishX, fishY, fishYaw, fishPitch;

    // p runs over the whole move, hole is where on it the hole comes.
    static void Corkscrew(float p, float hole, out float turn, out float x, out float y)
    {
      p = Clamp(p, 0, 1); turn = 18.8496f * Smooth(p);
      float r = 0.8f * Smooth(p / (0.4f * hole)) * (1 - Smooth((p - 0.3f * hole) / (0.7f * hole)));
      x = r * Sin(turn); y = r * (0.12f - 0.88f * Cos(turn));
    }

    // ---------- seaweed ----------
    float Music(int band, float t)         // t = 0 root .. 1 tip
    {
      float ago = 4 + t * 40 + histClock; int i = (int)ago; float f = ago - i;      // between the stored steps, so it glides at any frame rate
      float level = sense.Level[band], echo = Lerp(hist[(histPos - i + Hist * 2) % Hist, band], hist[(histPos - i - 1 + Hist * 2) % Hist, band], f);
      float bar = Smooth((level - t) * 9 + 0.5f) * (0.16f + 0.42f * level);            // lit up to the level, like an equaliser bar
      float c = (t - level) * 11, crest = level * 1.25f * (float)Math.Exp(-c * c);     // with a bright crest
      return (bar + crest + echo * echo * 0.16f) * look.GlowGain;                      // and the last moments climbing on up
    }

    // Bass on the left, treble on the right of the route.
    int BandAt(float off, float jitter) => (int)Clamp((off / 22f + 0.5f) * Bands + (jitter - 0.5f) * 3, 0, Bands - 1);

    // Nothing may stand between the camera and the fish.
    float KeepClear(float x, float z, float side)
    {
      if (z > 2.6f) return x;
      float line = cam.X + (lineX - cam.X) * Clamp((z - cam.Z) / -cam.Z, 0, 1);
      float clear = side > 0 ? Math.Max(x, line + 0.95f) : Math.Min(x, line - 0.95f);
      return Lerp(x, clear, Smooth((2.6f - z) / 2));           // eases aside in good time
    }

    // One tall kelp of the forest. h, q and e are its own random numbers.
    void Stalk(Grower g, float x, float z, float d, float side, float part, float h, float q, float e, int band)
    {
      int segs = d < 4.5f ? 34 : d < 9 ? 20 : 10;
      float height = 9.5f + 4 * e, lean = side * (0.4f + 1.5f * h) * (0.3f + 0.7f * part), ph = q * 6.28f, wide = 0.17f + 0.13f * h + 0.11f * Smooth((d - 6) / 7);
      Col lit = Col.Mix(look.NearLit, look.AltLit, e), dark = Col.Mix(look.NearDark, look.AltDark, e);
      float level = sense.Level[band], swell = 0.85f + 0.35f * level;
      float seen = Math.Min(height, cam.Y + d * 0.62f);              // the bar spans the part in view
      for (int p = 0; p <= segs; p++)
      {
        float t = p / (float)segs; t = t * (0.55f + 0.45f * t);       // more detail low down, where the eye is
        Stem(x, z, height, lean, ph, t, out float px, out float py, out float pz);
        float twist = 0.66f + 0.34f * Cos(py * (1.1f + h) + time * 0.5f + ph) + 0.09f * Smooth((8.5f - d) / 3) * Sin(py * 9 + ph * 3), m = Music(band, Math.Min(1, py / seen));
        px += 0.13f * Sin(py * 1.5f + ph * 2 + time * 0.7f);
        g.Point(px, py, pz, wide * swell * twist * (float)Math.Sqrt(Math.Max(0, 1 - t * t * t * t)), 0.02f + 0.2f * Clamp(py / 7, 0, 1) + 0.14f * twist * twist + m);
      }
      g.Finish(lit, dark, 0.05f);
    }

    // How far a row at this distance ahead has to reach left and right to fill the view, however far the camera is turned.
    void Span(float ahead, float route, float step, float extra, float most, out int i0, out int i1)
    {
      float half = (float)Math.Atan(W * 0.5f / F), z = Math.Max(0, ahead);
      float a = (float)Math.Tan(Clamp(camYaw - half - 0.06f, -1.5f, 1.5f)) * z, b = (float)Math.Tan(Clamp(camYaw + half + 0.06f, -1.5f, 1.5f)) * z;
      i0 = (int)Math.Floor((cam.X - route + Math.Max(-most, a) - extra) / step); i1 = (int)Math.Ceiling((cam.X - route + Math.Min(most, b) + extra) / step);
    }

    // Row behind row of tall kelp filling the whole view. It stands closed in the distance and parts as the fish comes.
    void Curtain(Grower g, int share)
    {
      const double RowGap = 1.05; const float Step = 0.6f;
      double camAt = swum + cam.Z;
      int k0 = (int)Math.Floor((camAt - 1.5) / RowGap), k1 = (int)Math.Floor((camAt + FarEnd) / RowGap);
      for (int k = k0 + share; k <= k1; k += Growers)
      {
        double at = k * RowGap; float route = Middle(at), split = Opening(at), z0 = (float)(at - swum);
        Span(z0 - cam.Z, route, Step, 3, FarEnd, out int i0, out int i1);
        for (int i = i0; i <= i1; i++)
        {
          float h = Hash(k, i, 41), q = Hash(k, i, 42), e = Hash(k, i, 43);
          float off = (i + h) * Step, side = off < 0 ? -1 : 1, z = z0 + (q - 0.5f) * 0.9f, ahead = z - cam.Z;
          float part = Smooth((15.5f - ahead) / 7f);
          int band = BandAt(off, e);
          float fade = 1;
          if (split < 0.05f) off += side * 1.75f * part * (float)Math.Exp(-Math.Abs(off) * 0.55f);
          else
          {
            float u = Math.Abs(off) - split;                                             // from the middle of this branch
            if (u >= 0) off += side * 1.75f * part * (float)Math.Exp(-u * 0.55f);
            else { fade = Smooth((ahead - 14.5f) / 4); if (fade <= 0) continue; }        // clears before anyone gets there
          }
          g.Fade = fade;
          float x = KeepClear(route + off, z, side);
          float d = (x - cam.X) * cf.X + ahead * cf.Z, lat = (x - cam.X) * cr.X + ahead * cr.Z;
          if (d < 0.45f || d > FarEnd || Math.Abs(lat) > d * W * 0.5f / F + 2.2f) continue;
          Stalk(g, x, z, d, side, part, h, q, e, band);
        }
      }
    }

    // The thicket the way splits around: pointed at both ends, grown and lit exactly like the rest of the forest.
    void Island(Grower g, int share)
    {
      int seg = (int)Math.Floor((swum - 3) / Stretch);
      for (int n = seg; n <= seg + 1; n++)
      {
        double mid = (n + 0.55) * Stretch;
        if (SpotAt(mid, out _) != Spot.Fork || mid - IslandEnd - swum - cam.Z > FarEnd) continue;
        const float RowGap = 0.5f, Step = 0.42f; int rows = (int)(IslandEnd / RowGap);
        for (int row = -rows; row <= rows; row++)
        {
          double at = mid + row * RowGap; float z0 = (float)(at - swum), ahead = z0 - cam.Z;
          if (ahead < -0.5f || ahead > FarEnd) continue;
          float half = 0.1f + 1.4f * Smooth((IslandEnd - Math.Abs(row * RowGap)) / 4.5f), centre = Middle(at), away = -ForkSide(at);
          int across = (int)Math.Ceiling(half / Step);
          for (int i = -across; i <= across; i++)
          {
            if ((((row * 7 + i) % Growers) + Growers) % Growers != share) continue;
            float h = Hash(n * 100 + row, i, 71), q = Hash(n * 100 + row, i, 72), e = Hash(n * 100 + row, i, 73), off = Clamp((i + h - 0.5f) * Step, -half, half);
            float z = z0 + (q - 0.5f) * 0.5f, x = KeepClear(centre + off, z, away), d = (x - cam.X) * cf.X + (z - cam.Z) * cf.Z;
            if (d < 0.45f || d > FarEnd) continue;
            g.Fade = 1;
            Stalk(g, x, z, d, off < 0 ? -1 : 1, 0.25f, h, q, e, BandAt(off, e));
          }
          // leafy kelp and tufts along both edges, as everywhere along the route
          if ((row & 1) == 0 && ((row + 64) / 2) % Growers == share)
            for (int sd = -1; sd <= 1; sd += 2)
            {
              float h = Hash(n * 100 + row, sd, 74), z = z0 + (h - 0.5f) * 0.6f;
              g.Fade = Smooth((14 - z) / 3); if (g.Fade <= 0) continue;
              Plant(g, 5000000 + (n * 100 + row) * 16 + sd, centre + sd * half * 0.9f, z, -sd, h < 0.2f ? 2 : h < 0.85f ? 0 : 1);
            }
        }
      }
      g.Fade = 1;
    }

    // A wall of kelp across the route. The stalks bow out around a round hole, edged with a wreath that glows with the music.
    void Wall(Grower g, int share)
    {
      int seg = (int)Math.Floor((swum - 3) / Stretch);
      for (int n = seg; n <= seg + 1; n++)
      {
        double at = (n + 0.55) * Stretch; float z0 = (float)(at - swum), ahead = z0 - cam.Z;
        if (SpotAt(at, out _) != Spot.Hole || ahead < -0.5f || ahead > FarEnd) continue;
        float mx = Path(at), size = HoleSize(-z0);
        const float Step = 0.3f;
        for (int row = 0; row < 4; row++)
        {
          float zr = z0 + (row - 1.5f) * 0.32f;
          Span(zr - cam.Z, mx, Step, 3, 14, out int i0, out int i1);
          for (int i = i0 + share; i <= i1; i += Growers)
          {
            float h = Hash(n * 4 + row, i, 61), q = Hash(n * 4 + row, i, 62), e = Hash(n * 4 + row, i, 63), off = (i + h) * Step, sd = off < 0 ? -1 : 1, ph = q * 6.28f;
            int band = BandAt(off * 2.2f, e);
            Col lit = Col.Mix(look.NearLit, look.AltLit, e), dark = Col.Mix(look.NearDark, look.AltDark, e);
            for (int p = 0; p <= 36; p++)
            {
              float y = p <= 7 ? p * 0.2f : p <= 28 ? 1.4f + (p - 7) * 0.09f : 3.29f + (p - 28) * 1.1f, dy = (y - HoleY) / (size + 0.08f);
              float ax = Math.Abs(off + (0.12f * Sin(time * 0.8f + ph - y * 0.5f) + 0.1f * Sin(y * 1.6f + ph * 2)) * Math.Min(1, y));
              float edge = Math.Abs(dy) < 1 ? (size + 0.08f) * (float)Math.Sqrt(1 - dy * dy) : 0;
              if (ax < 3.2f) ax = edge + ax * (3.2f - edge) / 3.2f;                       // squeezed aside by the hole
              float twist = 0.72f + 0.28f * Cos(y * (1 + h) + ph + time * 0.4f);
              g.Point(mx + sd * ax, y, zr + (q - 0.5f) * 0.2f, (0.15f + 0.09f * h) * twist, 0.02f + 0.2f * Clamp(y / 7, 0, 1) + 0.12f * twist * twist + Music(band, Math.Min(1, y / 5)));
            }
            g.Finish(lit, dark, 0);
          }
        }
        if (share != 0) continue;
        float shine = 0.42f + 0.45f * pulse + 0.5f * Smooth(1 - Math.Abs(z0) / 2.5f);
        for (int k = 0; k < 5; k++)          // strands twisted around the rim
        {
          float ph = k * 6.2832f / 5;
          for (int p = 0; p <= 38; p++)
          {
            float a = p * 6.2832f / 38, w = a * 4 + ph + time * 0.25f, rad = size + 0.05f + 0.07f * Cos(w);
            g.Point(mx + rad * Sin(a), HoleY - rad * Cos(a), z0 - 0.72f + 0.07f * Sin(w), 0.05f, shine + 0.55f * sense.Level[RimBand(a)] + 0.1f * Cos(w));
          }
          g.Finish((k & 1) == 0 ? look.NearLit : look.TuftLit, (k & 1) == 0 ? look.NearDark : look.TuftDark, 0);
        }
        for (int k = 0; k < 24; k++)         // leaves pointing away from it
        {
          float a = (k + 0.6f * Hash(n, k, 64)) * 6.2832f / 24, level = sense.Level[RimBand(a)], len = 0.32f + 0.22f * Hash(n, k, 65) + 0.2f * level, turn = 0.5f * Sin(time * 1.1f + k) + 0.4f;
          float x = mx + (size + 0.08f) * Sin(a), y = HoleY - (size + 0.08f) * Cos(a);
          for (int p = 0; p <= 8; p++)
          {
            float u = p / 8f, dir = a + turn * u;
            g.Point(x, y, z0 - 0.66f - 0.12f * u, 0.08f * (float)Math.Sqrt(Math.Max(0, Math.Sin(3.1416 * Math.Pow(Math.Min(1, u + 0.02), 0.8)))), shine * 0.75f + 0.5f * level * u);
            x += Sin(dir) * len / 8; y -= Cos(dir) * len / 8;
          }
          g.Finish((k % 3) == 0 ? look.TuftLit : look.NearLit, (k % 3) == 0 ? look.TuftDark : look.NearDark, 0);
        }
      }
    }
    static int RimBand(float a) { float f = a / 6.2832f; f = f < 0.5f ? f * 2 : 2 - f * 2; return (int)Clamp(f * Bands, 0, Bands - 1); }   // bass at the bottom, treble on top

    // Every beat sends a wave out from the fish through the low kelp, as strong as the beat was hit.
    float Ripple(float dist)
    {
      float most = 0;
      for (int i = 0; i < sense.Beats.Length; i++)
      {
        float t = sense.Beats[i].Age - dist * 0.075f; if (t <= 0 || t > 1.2f) continue;
        most = Math.Max(most, sense.Beats[i].Strength * (t < 0.11f ? Smooth(t / 0.11f) : (float)Math.Exp((0.11f - t) * 4.5f)));
      }
      return most * Clamp(1.15f - dist * 0.06f, 0, 1);
    }

    // Low kelp covering the sea bed.
    void Carpet(Grower g, int share)
    {
      g.Fade = 1;
      const float Step = 0.5f; double camAt = swum + cam.Z;
      int k0 = (int)Math.Floor((camAt - 1) / Step), k1 = (int)Math.Floor((camAt + 12) / Step);
      for (int k = k0 + share; k <= k1; k += Growers)
      {
        float route = Path(k * (double)Step), z0 = (float)(k * (double)Step - swum), ahead = z0 - cam.Z;
        Span(ahead, route, Step, 1.6f, 11, out int i0, out int i1);
        for (int i = i0; i <= i1; i++)
        {
                    float mx = route + (i + 0.5f) * Step - cam.X, deep = mx * cf.X + ahead * cf.Z, lat = mx * cr.X + ahead * cr.Z;
          if (deep < 0.6f || Math.Abs(lat) > deep * W * 0.5f / F + 0.9f || deep * (0.5f * H / F + 0.25f) < cam.Y - 1.6f) continue;     // out of view
          bool tuft = Hash(k, i, 50) < 0.1f; Col lit = tuft ? look.TuftLit : Col.Mix(look.NearLit, look.AltLit, Hash(k, i, 51)), dark = tuft ? look.TuftDark : Col.Mix(look.NearDark, look.AltDark, Hash(k, i, 51));
          float wx = mx + cam.X - fishX, wave = Ripple((float)Math.Sqrt(wx * wx + z0 * z0)), push = wx / (1 + Math.Abs(wx)) * wave;
          float full = Smooth((7.5f - ahead) / 2.5f), rise = Smooth((12 - ahead) / 2.5f);       // thins out and shrinks away gradually
          int n = full > 0 ? 7 : 4, segs = ahead < 4 ? 7 : 4;
          for (int j = 0; j < n; j++)
          {
            float a = Hash(k, i * 8 + j, 52), b = Hash(k, i * 8 + j, 53), c = Hash(k, i * 8 + j, 54);
            float height = (0.45f + 0.5f * a) * (0.9f + 0.4f * wave) * rise * (j < 4 ? 1 : full), x = route + (i + b) * Step, z = z0 + (c - 0.5f) * Step;
            for (int p = 0; p <= segs; p++)
            {
              float t = p / (float)segs;
              Stem(x, z, height, (b - 0.5f) * 0.9f + push * 0.55f, a * 6.28f, t, out float px, out float py, out float pz);
              g.Point(px, py, pz, (0.15f - 0.035f * full) * (j < 4 ? 1 : full) * (0.75f + 0.5f * t) * (float)Math.Sqrt(Math.Max(0, 1 - t * t * t)), 0.06f + 0.3f * t + wave * 0.75f * t);
            }
            g.Finish(lit, dark, 0);
          }
        }
      }
    }

    const float Slot = 0.75f;
    void Weeds()
    {
      if (growers == null) { growers = new Grower[Growers]; for (int i = 0; i < Growers; i++) growers[i] = new Grower(this); }
      System.Threading.Tasks.Parallel.For(0, Growers, i => { var g = growers[i]; g.Clear(); Curtain(g, i); Wall(g, i); Island(g, i); Carpet(g, i); Plants(g, i); if (i == 0) School(g); });
      foreach (var g in growers)
        for (int i = 0; i < g.Count; i++) Add(Kind.Strip, g.Depth[i]) = g.Items[i];
    }

    void Plants(Grower g, int share)
    {
      double camAt = swum + cam.Z;
      int k0 = (int)Math.Floor((camAt + 0.3) / Slot), k1 = (int)Math.Floor((camAt + FarEnd) / Slot);
      for (int k = k0 + share; k <= k1; k += Growers)
        for (int j = 0; j < 5; j++)
        {
          double at = (k + Hash(k, j, 1)) * Slot; float z = (float)(at - swum);
          float end = j < 2 ? 14 : 9; g.Fade = Smooth((end - z) / 3); if (g.Fade <= 0) continue;                    // the curtain hides the rest
          float h = Hash(k, j, 2), side = Hash(k, j, 3) < 0.5f ? -1 : 1, off;
          if (j == 0) off = 1.45f + h * 1.6f;                      // lining the route
          else if (j == 1) off = 2.2f + h * 6f;
          else off = 1.7f + h * 8;          // the forest further out
          float split = Opening(at), x0 = Path(at) + side * off;
          if (split > 0.05f)
          {
            x0 = Middle(at) + side * (split + off);
            side = x0 < Path(at) ? -1 : 1;
          }
          if (SpotAt(at, out float hd) == Spot.Hole && Math.Abs(hd) < 1.8f && off < 4.5f) continue;
          Plant(g, k * 8 + j, x0, z, side, j == 0 && Hash(k, j, 4) < 0.35f ? 2 : Hash(k, j, 5) < 0.8f ? 0 : 1);
        }
      g.Fade = 1;
      if (share != 0) return;
      // Tall kelp on the inside of every bend: what the fish weaves around.
      const double half = Math.PI / 0.42;
      int g0 = (int)Math.Floor(camAt / half) - 1, g1 = (int)Math.Ceiling((camAt + FarEnd) / half);
      for (int n = g0; n <= g1; n++)
      {
        double at = (n + 0.5) * half; if (Near(at) > 0.2f) continue; float side = (n & 1) == 0 ? -1 : 1;
        Plant(g, 1000003 + n * 8, Path(at) + side * 1.25f, (float)(at - swum), side, 0);
        Plant(g, 1000004 + n * 8, Path(at + 0.7) + side * 1.7f, (float)(at + 0.7 - swum), side, 1);
      }
    }

    void Plant(Grower g, int id, float x, float z, float side, int type)
    {
      int band = BandAt(x - Middle(swum + z), Hash(id, 1, 7));
      x = KeepClear(x, z, x < Path(swum + z) ? -1 : 1);
      float d = (x - cam.X) * cf.X + (z - cam.Z) * cf.Z;
      if (d < 0.45f || d > FarEnd) return;
      float lat = (x - cam.X) * cr.X + (z - cam.Z) * cr.Z;
      if (Math.Abs(lat) > d * W * 0.5f / F + 3.2f) return;
      float ph = Hash(id, 2, 7) * 6.28f, alt = Hash(id, 3, 7);
      Col lit = Col.Mix(look.NearLit, look.AltLit, alt), dark = Col.Mix(look.NearDark, look.AltDark, alt);
      int lod = d < 9 ? 0 : d < 16 ? 1 : 2; g.Near = d < 4.5f; g.Ruffle = Smooth((8.5f - d) / 3);

      if (type == 0)          // giant kelp: a stem with leaves on both sides
      {
        float height = 5.5f + 4.5f * Hash(id, 4, 7), lean = side * height * (0.06f + 0.2f * Hash(id, 5, 7));
        int segs = g.Near ? 26 : lod == 0 ? 16 : 8;
        for (int i = 0; i <= segs; i++)
        {
          float t = i / (float)segs;
          Stem(x, z, height, lean, ph, t, out float px, out float py, out float pz);
          g.Point(px, py, pz, 0.045f * (1.15f - 0.75f * t), Light(py, band, t) * 0.85f);
        }
        g.Finish(lit, dark, 0.02f);
        int leaves = (int)(height * 2.8f);
        for (int i = 1; i <= leaves; i++)
        {
          float t = 0.07f + 0.93f * i / leaves, sd = (i & 1) == 0 ? 1 : -1, r = Hash(id, i, 9);
          Stem(x, z, height, lean, ph, t, out float px, out float py, out float pz);
          float len = (0.75f + 0.55f * r) * (1.1f - 0.45f * t), wid = 0.13f * (0.8f + 0.5f * Hash(id, i, 10));
          float m = sense.Level[band];
          float ang = 0.35f + 0.35f * r + 0.16f * Sin(time * 1.3f + ph + t * 5 + sd) + m * 0.22f;   // lifts with its note
          Leaf(g, px, py, pz, sd, ang, len, wid, ph + i * 1.7f, band, t, lod, r - 0.5f);
          g.Finish(lit, dark, (r - 0.5f) * 0.12f);
        }
      }
      else if (type == 1)     // ribbons fanning out from one root
      {
        int n = 7, segs = g.Near ? 24 : lod == 0 ? 14 : 7;
        for (int i = 0; i < n; i++)
        {
          float r = Hash(id, i, 11), q = Hash(id, i, 12), height = 2.1f + 3.4f * r, fan = (i / (n - 1f) - 0.5f) * 2;
          float lean = side * height * 0.3f + fan * height * 0.34f, wid = 0.075f + 0.075f * q; int bnd = (band + i) % Bands;
          for (int p = 0; p <= segs; p++)
          {
            float t = p / (float)segs;
            Stem(x + fan * 0.14f, z + (q - 0.5f) * 0.4f, height, lean, ph + i * 0.8f, t, out float px, out float py, out float pz);
            float twist = 0.45f + 0.55f * Math.Abs(Cos(t * 4.2f + time * 0.6f + i * 1.3f + ph));
            g.Point(px, py, pz, wid * twist * (float)Math.Sqrt(Math.Max(0, 1 - t * t * t)) * (0.55f + Math.Min(1, t * 4) * 0.45f), Light(py, bnd, t) * (0.72f + 0.4f * twist));
          }
          g.Finish(lit, dark, 0);
        }
      }
      else                    // low tuft in the accent colour
      {
        int n = 9;
        for (int i = 0; i < n; i++)
        {
          float r = Hash(id, i, 13), fan = (i / (n - 1f) - 0.5f) * 2, height = (0.65f + 0.75f * r) * (1.15f - 0.45f * Math.Abs(fan));
          int segs = g.Near ? 14 : 6;
          for (int p = 0; p <= segs; p++)
          {
            float t = p / (float)segs;
            Stem(x + fan * 0.1f, z + (r - 0.5f) * 0.25f, height, fan * height * 0.85f, ph + i, t, out float px, out float py, out float pz);
            g.Point(px, py, pz, 0.055f * (0.35f + 1.6f * t) * (float)Math.Sqrt(Math.Max(0, 1 - t * t * t * t)), 0.25f + 0.6f * t + Music((band + i) % Bands, t * 0.4f) * 0.9f);
          }
          g.Finish(look.TuftLit, look.TuftDark, 0);
        }
      }
    }

    // Brighter towards the surface, plus the note climbing up.
    float Light(float y, int band, float t) => 0.1f + 0.3f * Clamp(y / 4.6f, 0, 1) + Music(band, Math.Min(1, y / 5));

    // Point on a stem: leans outwards, sways with the current and gives way to the passing fish.
    void Stem(float x, float z, float height, float lean, float ph, float t, out float px, out float py, out float pz)
    {
      float sway = 0.42f * Sin(time * 0.8f + ph - t * 2.6f) + 0.16f * Sin(time * 1.7f + ph * 2 - t * 5);
      px = x + lean * t * t + sway * t * Math.Min(1, height * 0.25f);
      py = height * t * (1 - 0.07f * t * t);
      pz = z + 0.25f * t * Sin(time * 0.6f + ph * 1.7f - t * 2);
      float dx = px - fishX, dy = py - fishY, dz = pz + 0.2f, d2 = dx * dx + dy * dy * 0.5f + dz * dz;
      if (d2 < 3) px += dx / (float)Math.Sqrt(dx * dx + 0.12f) * 0.5f * (float)Math.Exp(-d2 * 1.6f) * Math.Min(1, t * 5);
    }

    void Leaf(Grower g, float x, float y, float z, float side, float ang, float len, float wid, float ph, int band, float t, int lod, float zdir)
    {
      int n = g.Near ? 13 : lod == 0 ? 8 : lod == 1 ? 5 : 3; float step = len / n;
      float light = Light(y, band, t);
      g.Point(x, y, z, wid * 0.1f, light * 0.8f);
      for (int i = 1; i <= n; i++)
      {
        float u = i / (float)n;
        float a = ang - u * 0.75f + 0.38f * u * Sin(time * 2.1f + ph - u * 3.4f);    // rises, then droops and ripples
        x += side * Cos(a) * step; y += Sin(a) * step; z += zdir * step * 0.8f;
        float shape = u < 0.4f ? 0.12f + 0.88f * Smooth(0.12f + u / 0.45f) : (float)Math.Sqrt(Math.Max(0, 1 - (u - 0.4f) * (u - 0.4f) / 0.36f));
        shape *= 1 + 0.1f * g.Ruffle * Sin(u * 21 + ph);                         // ruffled edge
        g.Point(x, y, z, wid * shape, light * (0.85f + 0.3f * u));
      }
    }

    // ---------- little fish ahead ----------
    void School(Grower g)
    {
      for (int i = 0; i < 16; i++)
      {
        float a = Hash(i, 1, 21), b = Hash(i, 2, 21), c = Hash(i, 3, 21);
        float z = 6.2f + 5 * a + 1.3f * Sin(time * 0.31f + i) + 1.2f * Ripple(6);
        float spread = 1 + 0.6f * Ripple(6);
        float x = ((i & 1) == 0 ? Path(swum + z) : OtherPath(swum + z)) + ((b - 0.5f) * 3.4f + 0.5f * Sin(time * 0.7f + i * 2.1f)) * spread, y = fishY + 0.6f + ((c - 0.4f) * 1.9f + 0.25f * Sin(time * 0.9f + i * 1.3f)) * spread;
        float head = 0.75f * Sin(time * 0.45f + a * 2) + Sin(i * 7f) * 0.35f + 0.8f, sx = Sin(head), sz = Cos(head), wag = Sin(time * 11 + i * 2) * 0.05f;
        const float L = 0.34f;
        for (int p = 0; p <= 7; p++)          // nose to tail fork
        {
          float u = p / 7f, half = u < 0.75f ? 0.062f * (float)Math.Sqrt(Math.Max(0, Math.Sin((u / 0.75f) * 2.9f + 0.05f))) + 0.006f : 0.008f + (u - 0.75f) * 0.26f;
          g.Point(x - sx * u * L + sz * wag * u * u, y, z - sz * u * L - sx * wag * u * u, half, 0.95f - 0.35f * u + pulse * 0.6f);
        }
        g.Finish(look.School, look.NearDark, 0, 0.35f);
      }
    }

    // ---------- bubbles and drifting specks ----------
    float trail;
    void Bubbles(AudioData a, float dt)
    {
      bool puff = sense.NewBeat && sense.Beats[0].Strength > 0.35f; int make = puff ? 6 : 0;
      if (Rng.NextDouble() < dt * (0.6f + 2 * sense.Energy)) make++;
      for (int i = 0; i < make; i++)
      {
        ref var b = ref bubbles[nextBubble]; nextBubble = (nextBubble + 1) % bubbles.Length;
        b.R = 0.012f + 0.035f * (float)(Rng.NextDouble() * Rng.NextDouble()); b.Wob = (float)Rng.NextDouble() * 6.28f;
        if (puff && i < 4) { b.X = fishX + Sin(fishYaw) * 0.55f + ((float)Rng.NextDouble() - 0.5f) * 0.12f; b.Y = fishY + 0.05f; b.Z = swum + 0.55 + Rng.NextDouble() * 0.2; }
        else { b.Z = swum + 2 + Rng.NextDouble() * 11; b.X = Path(b.Z) + ((float)Rng.NextDouble() - 0.5f) * 7; b.Y = 0.05f; }
      }
      if (rollFrom > 0) for (trail += dt * 60; trail >= 1; trail--)
      {
        ref var b = ref bubbles[nextBubble]; nextBubble = (nextBubble + 1) % bubbles.Length;
        float tip = (nextBubble & 1) == 0 ? 0.24f : -0.24f, roll = fishRoll + barrel;
        b.R = 0.01f + 0.014f * (float)Rng.NextDouble(); b.Wob = nextBubble; b.X = fishX + tip * Cos(roll); b.Y = fishY + tip * Sin(roll); b.Z = swum - 0.1 - Rng.NextDouble() * 0.1;
      }
      for (int i = 0; i < bubbles.Length; i++)
      {
        ref var b = ref bubbles[i];
        if (b.R <= 0) continue;
        b.Y += dt * (0.75f + b.R * 14); b.R *= 1 + dt * 0.08f;
        if (b.Y > 9 || b.Z < swum - 3) { b.R = 0; continue; }
        if (!Project(b.X + 0.06f * Sin(time * 5 + b.Wob), b.Y, (float)(b.Z - swum), out float x, out float y, out float d) || d < 0.6f) continue;
        Dot(Kind.Bubble, x, y, Math.Max(1.2f, b.R * F / d), d, look.Sun, 0.75f * Clamp(1.3f - d / 16f, 0.15f, 1));
      }
    }

    void Specks(AudioData a)
    {
      double camAt = swum + cam.Z; float shine = 0.3f + 0.4f * sense.Energy;
      int k0 = (int)Math.Floor(camAt * 9), k1 = k0 + 110;
      for (int k = k0; k < k1; k++)
      {
        double at = k / 9.0; float z = (float)(at - swum), sp = Hash(k, 3, 31) * 6.28f;
        float x = Path(at) + (Hash(k, 1, 31) - 0.5f) * 9 + 0.3f * Sin(time * 0.4f + sp), y = 0.3f + Hash(k, 2, 31) * 4.6f + 0.25f * Sin(time * 0.5f + sp * 2);
        if (!Project(x, y, z, out float sx, out float sy, out float d) || d < 0.7f) continue;
        Dot(Kind.Glow, sx, sy, Math.Max(1.3f, 0.018f * F / d), d, look.Glow, shine * Clamp(1.2f - d / 12f, 0, 1) * (0.6f + 0.4f * Sin(time * 2 + sp)));
      }
    }

    void Dot(Kind kind, float x, float y, float r, float depth, Col c, float alpha)
    {
      if (alpha <= 0.01f || x + r < 0 || y + r < 0 || x - r >= W || y - r >= H) return;
      ref var it = ref Add(kind, depth);
      it.X = x; it.Y = y; it.Rad = r; it.Lit = c; it.Alpha = alpha;
      it.Left = (int)Math.Max(0, x - r - 1); it.Right = (int)Math.Min(W - 1, x + r + 1); it.Top = (int)Math.Max(0, y - r - 1); it.Bottom = (int)Math.Min(H - 1, y + r + 1);
    }

    // ---------- water, light and sea bed ----------
    int gw, gh; int[] gr = new int[0], gg = new int[0], gb = new int[0], shaft = new int[0];
    int Cell = 6;       // worked out once per this many pixels and smoothed in between

    static float Wave(float x) => 0.5f + 0.5f * Sin(x);

    // The murk behind the kelp (it only shows in the odd pinhole) and the shafts of light falling through the forest.
    void Background()
    {
      Cell = Math.Max(6, H / 100);
      gw = W / Cell + 2; gh = H / Cell + 2;
      if (gr.Length < gw * gh) { gr = new int[gw * gh]; gg = new int[gw * gh]; gb = new int[gw * gh]; shaft = new int[gw * gh]; }
      const float sunEl = 0.95f; float strength = 0.11f + pulse * 0.08f;
      Raster3D.Rows(0, gh * 8, (a, b) =>       // (times 8: small jobs aren't shared out between threads)
      {
        for (int j = (a + 7) / 8; j < (b + 7) / 8; j++)
          for (int i = 0; i < gw; i++)
          {
            float px = (i * Cell - Cx) / F, py = (Cy - j * Cell) / F;
            float dx = cf.X + cr.X * px + cu.X * py, dy = cf.Y + cr.Y * px + cu.Y * py, dz = cf.Z + cr.Z * px + cu.Z * py;
            float inv = 1 / (float)Math.Sqrt(dx * dx + dz * dz), el = dy * inv, az = dx * inv;
            Col c = Col.Mix(look.FarDark, look.FarLit, Smooth((el + 0.1f) * 1.4f));
            if (el < 0) c = Col.Mix(c, look.NearDark, 0.5f * Smooth(-el * 1.6f));
            float fan = az * 1.1f / (0.35f + Math.Max(0, sunEl - el));
            float ray = Wave(fan * 17 + time * 0.23f) * Wave(fan * 29 - time * 0.31f + 2) * Wave(fan * 7 + time * 0.11f + 1);
            ray = (ray * 1.5f + 0.12f) * (float)Math.Exp(-fan * fan * 0.7f) * Smooth((el + 0.3f) / 0.9f) * strength;
            int o = j * gw + i;
            gr[o] = (int)(c.R * 65536); gg[o] = (int)(c.G * 65536); gb[o] = (int)(c.B * 65536); shaft[o] = (int)(Math.Min(0.6f, ray) * 256 * 65536);
          }
      });
    }

    // Fills what the kelp left open and adds the light shafts.
    unsafe void Compose(int[] pixels, int from, int to)
    {
      int cell = Cell, inv = 65536 / cell, sr = (int)look.Sun.R, sg = (int)look.Sun.G, sb = (int)look.Sun.B;
      fixed (int* px = pixels, R = gr, G = gg, B = gb, S = shaft, dith = bayer) fixed (byte* op = open)
        for (int y = from; y < to; y++)
        {
          int j = y / cell, r0 = j * gw, r1 = r0 + gw, ty = (y - j * cell) * 256 / cell; int* row = px + y * W, dr4 = dith + (y & 3) * 4; byte* left = op + y * W;
          for (int i = 0; i * cell < W; i++)
          {
            int bg = -1, l = Mid(S[r0 + i], S[r1 + i], ty), dl = ((Mid(S[r0 + i + 1], S[r1 + i + 1], ty) - l) >> 8) * inv >> 8;
            int x0 = i * cell, x1 = Math.Min(W, x0 + cell);
            for (int x = x0; x < x1; x++, l += dl)
            {
              int p = row[x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255, o = left[x];
              if (o > 0)
              {
                if (bg < 0) bg = ((Mid(R[r0 + i], R[r1 + i], ty) >> 16) << 16) | ((Mid(G[r0 + i], G[r1 + i], ty) >> 16) << 8) | (Mid(B[r0 + i], B[r1 + i], ty) >> 16);
                r = Math.Min(255, r + ((bg >> 16) & 255) * o / 255); g = Math.Min(255, g + ((bg >> 8) & 255) * o / 255); b = Math.Min(255, b + (bg & 255) * o / 255);
              }
              int k = l >> 8, d = dr4[x & 3];                       // dithered, so soft light doesn't band
              if (k > 0) { r += (int)(((long)(sr - r) * k + d) >> 16); g += (int)(((long)(sg - g) * k + d) >> 16); b += (int)(((long)(sb - b) * k + d) >> 16); }
              row[x] = ((r > 255 ? 255 : r) << 16) | ((g > 255 ? 255 : g) << 8) | (b > 255 ? 255 : b);
            }
          }
        }
    }
    static int Mid(int a, int b, int t) => a + ((b - a) >> 8) * t;
    static readonly int[] bayer = MakeBayer();
    static int[] MakeBayer()
    {
      int[] m = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
      for (int i = 0; i < 16; i++) m[i] = m[i] * 4096 + 2048;
      return m;
    }

    // ---------- painting (one band of rows, called on several threads) ----------
    [ThreadStatic] static float[] tCov, tLight;

    byte[] open = new byte[0];                // how much of each pixel is still uncovered, 255 = all
    int[] openIn = new int[0]; int tiles;     // uncovered pixels left in each run of 32

    void Paint(Surface s, int y0, int y1)
    {
      if (tCov == null || tCov.Length < W + 2) { tCov = new float[W + 2]; tLight = new float[W + 2]; }
      Array.Clear(s.Px, y0 * W, (y1 - y0) * W);
      for (int i = y0 * W; i < y1 * W; i++) open[i] = 255;
      for (int y = y0; y < y1; y++) for (int t = 0; t < tiles; t++) openIn[y * tiles + t] = Math.Min(32, W - t * 32);
      for (int n = nItems - 1; n >= 0; n--)
      {
        ref var it = ref items[order[n]];
        int a = Math.Max(y0, it.Top), b = Math.Min(y1 - 1, it.Bottom);
        if (a > b) continue;
        switch (it.Kind)
        {
          case Kind.Strip: PaintStrip(s.Px, ref it, a, b, tCov, tLight); break;
          case Kind.Fish: PaintFish(s.Px, ref it, a, b); break;
          default: PaintDot(s.Px, ref it, a, b); break;
        }
      }
      Compose(s.Px, y0, y1);
    }

    bool Hidden(int y, int x0, int x1)
    {
      for (int t = y * tiles + (x0 >> 5), e = y * tiles + (x1 >> 5); t <= e; t++) if (openIn[t] > 0) return false;
      return true;
    }

    // Slips a colour in underneath what is already there.
    void Under(int[] px, int x, int y, float r, float g, float b, float a)
    {
      int i = y * W + x, o = open[i]; if (o == 0) return;
      float k = o * (1 / 255f) * a; int p = px[i];
      px[i] = (Math.Min(255, ((p >> 16) & 255) + (int)(r * k + 0.5f)) << 16) | (Math.Min(255, ((p >> 8) & 255) + (int)(g * k + 0.5f)) << 8) | Math.Min(255, (p & 255) + (int)(b * k + 0.5f));
      int left = (int)(o * (1 - a) + 0.5f); if (left < 3) { left = 0; openIn[y * tiles + (x >> 5)]--; }
      open[i] = (byte)left;
    }

    unsafe void PaintStrip(int[] pixels, ref Item it, int y0, int y1, float[] covA, float[] lightA)
    {
      int end = it.Start + it.Count - 1;
      int Sub = H >= 800 ? 2 : 3; float part = 1f / Sub;    // sub-rows for smooth edges
      float* sa = stackalloc float[3], sb = stackalloc float[3], su = stackalloc float[3], sl = stackalloc float[3], sdu = stackalloc float[3], sdl = stackalloc float[3];
      float dr = it.Dark.R, dg = it.Dark.G, db = it.Dark.B, lr = it.Lit.R - dr, lg = it.Lit.G - dg, lb0 = it.Lit.B - db;
      float hr = it.Glow.R - it.Lit.R, hg = it.Glow.G - it.Lit.G, hb = it.Glow.B - it.Lit.B, alpha = it.Alpha;
      fixed (float* cov = covA, light = lightA, lx = it.From.plx, ly = it.From.ply, rx = it.From.prx, ry = it.From.pry, li = it.From.pli) fixed (int* px = pixels) fixed (byte* opp = open)
      for (int y = y0; y <= y1; y++)
      {
        if (Hidden(y, it.Left, it.Right)) continue;
        int lo = int.MaxValue, hi = -1;
        for (int i = it.Start; i < end; i++)
        {
          float ya = ly[i], yb = ry[i], yc = ly[i + 1], yd = ry[i + 1];
          float mn = ya < yb ? ya : yb, mx = ya < yb ? yb : ya;
          if (yc < mn) mn = yc; if (yd < mn) mn = yd; if (yc > mx) mx = yc; if (yd > mx) mx = yd;
          if (mx <= y || mn >= y + 1) continue;
          int got = 0; float inA = -1e9f, inB = 1e9f;
          for (int k = 0; k < Sub; k++)
          {
            float sy = y + (k + 0.5f) * part;
            sb[k] = -1;  sa[k] = 0;
            if (sy < mn || sy >= mx) continue;
            float xa = 1e9f, xb = -1e9f, ua = 0, ub = 0, la = 0, lb = 0;
            Cross(lx[i], ya, lx[i + 1], yc, 0, 0, li[i], li[i + 1], sy, ref xa, ref xb, ref ua, ref ub, ref la, ref lb);
            Cross(rx[i], yb, rx[i + 1], yd, 1, 1, li[i], li[i + 1], sy, ref xa, ref xb, ref ua, ref ub, ref la, ref lb);
            Cross(lx[i], ya, rx[i], yb, 0, 1, li[i], li[i], sy, ref xa, ref xb, ref ua, ref ub, ref la, ref lb);
            Cross(lx[i + 1], yc, rx[i + 1], yd, 0, 1, li[i + 1], li[i + 1], sy, ref xa, ref xb, ref ua, ref ub, ref la, ref lb);
            if (xb <= xa || xb <= 0 || xa >= W) continue;
            float inv = 1 / (xb - xa);
            sdu[k] = (ub - ua) * inv; sdl[k] = (lb - la) * inv; su[k] = ua - sdu[k] * xa; sl[k] = la - sdl[k] * xa;   // values at x = 0
            sa[k] = xa < 0 ? 0 : xa; sb[k] = xb > W ? W : xb;
            if (sa[k] > inA) inA = sa[k]; if (sb[k] < inB) inB = sb[k]; got++;
          }
          if (got == 0) continue;
          int c0 = int.MaxValue, c1 = -1;                   // whole pixels inside all sub-rows
          if (got == Sub && inB - inA > 2) { c0 = (int)inA + 1; c1 = (int)inB - 1; if (c1 >= c0) Fill(cov, light, c0, c1, 1, su[1], sdu[1], sl[1], sdl[1]); else c1 = -1; }
          for (int k = 0; k < Sub; k++)
          {
            float x0 = sa[k], x1 = sb[k]; if (x1 <= x0) continue;
            int i0 = (int)x0, i1 = (int)x1; if (i1 >= W) i1 = W - 1;
            if (i0 < lo) lo = i0; if (i1 > hi) hi = i1;
            if (i0 == i1) { Fill(cov, light, i0, i0, (x1 - x0) * part, su[k], sdu[k], sl[k], sdl[k]); continue; }
            Fill(cov, light, i0, i0, (i0 + 1 - x0) * part, su[k], sdu[k], sl[k], sdl[k]);
            if (c1 >= 0) { Fill(cov, light, i0 + 1, c0 - 1, part, su[k], sdu[k], sl[k], sdl[k]); Fill(cov, light, Math.Max(i0, c1) + 1, i1 - 1, part, su[k], sdu[k], sl[k], sdl[k]); }
            else Fill(cov, light, i0 + 1, i1 - 1, part, su[k], sdu[k], sl[k], sdl[k]);
            float last = x1 - i1; if (last > 1) last = 1;
            if (last > 0 && i1 > c1) Fill(cov, light, i1, i1, last * part, su[k], sdu[k], sl[k], sdl[k]);
          }
        }
        int* row = px + y * W; byte* op = opp + y * W;
        for (int x = lo; x <= hi; x++)
        {
          float c = cov[x]; if (c <= 0) continue;
          float l = light[x] / c; cov[x] = 0; light[x] = 0;
          if (op[x] == 0) continue;
          if (c > 1) c = 1;
          c *= alpha;
          float r, g, b;
          if (l < 1) { r = dr + lr * l; g = dg + lg * l; b = db + lb0 * l; }
          else { l -= 1; if (l > 1) l = 1; r = it.Lit.R + hr * l; g = it.Lit.G + hg * l; b = it.Lit.B + hb * l; }
          if (c > 0.995f && op[x] == 255) { row[x] = ((int)r << 16) | ((int)g << 8) | (int)b; op[x] = 0; openIn[y * tiles + (x >> 5)]--; }
          else Under(pixels, x, y, r, g, b, c);
        }
      }
    }

    static unsafe void Fill(float* cov, float* light, int x0, int x1, float w, float u, float du, float l, float dl)
    {
      u += du * (x0 + 0.5f); l += dl * (x0 + 0.5f);
      for (int x = x0; x <= x1; x++, u += du, l += dl)
      {
        // darker towards the edges, a bright rib down the middle
        float e = u < 0.5f ? 1 - 2 * u : 2 * u - 1; if (e > 1) e = 1;
        cov[x] += w; light[x] += w * l * (e < 0.14f ? 1.18f - e * 0.7f : 1.09f - 0.38f * e * e);
      }
    }

    static void Cross(float x0, float y0, float x1, float y1, float u0, float u1, float l0, float l1, float y, ref float xa, ref float xb, ref float ua, ref float ub, ref float la, ref float lb)
    {
      if ((y0 <= y) == (y1 <= y)) return;
      float t = (y - y0) / (y1 - y0), x = x0 + (x1 - x0) * t;
      if (x < xa) { xa = x; ua = u0 + (u1 - u0) * t; la = l0 + (l1 - l0) * t; }
      if (x > xb) { xb = x; ub = u0 + (u1 - u0) * t; lb = l0 + (l1 - l0) * t; }
    }

    void PaintDot(int[] px, ref Item it, int y0, int y1)
    {
      bool bubble = it.Kind == Kind.Bubble; float r = it.Rad, ir = 1 / r;
      for (int y = y0; y <= y1; y++)
        for (int x = it.Left; x <= it.Right; x++)
        {
          float dx = x + 0.5f - it.X, dy = y + 0.5f - it.Y, d = (float)Math.Sqrt(dx * dx + dy * dy), a;
          if (bubble)
          {
            float edge = Clamp(r - d + 0.5f, 0, 1), q = Math.Min(1, d * ir);
            a = edge * (0.08f + 0.75f * q * q * q * q);                             // thin bright rim
            float hx = dx * ir + 0.35f, hy = dy * ir + 0.38f; a += edge * Clamp(1 - (hx * hx + hy * hy) * 14, 0, 1);
            if (a > 1) a = 1;
          }
          else { a = 1 - d * ir; if (a <= 0) continue; a *= a; }
          a *= it.Alpha;
          if (a > 0.004f) Under(px, x, y, it.Lit.R, it.Lit.G, it.Lit.B, a);
        }
    }

    // ---------- the fish ----------
    // Drawn as a real 3D mesh into its own double-size picture, then placed among the weeds.
    const int TW = 256, TH = 128, Rings = 26, Sides = 18, SS = 2;
    readonly int[] skin = new int[TW * TH], fin = new int[64 * 64];
    int[] fpx = new int[0]; float[] fz = new float[0]; int fw, fh, fox, foy;
    struct Vert { public float X, Y, Z, U, V, L; }
    readonly Vert[] body = new Vert[(Rings + 1) * (Sides + 1)];
    readonly V3[] local = new V3[(Rings + 1) * (Sides + 1)];
    float cyaw, syaw, cpit, spit, crol, srol;

    // Body outline along its length (0 nose .. 1 tail root).
    static float Tall(float s) => 0.205f * (float)Math.Pow(Math.Max(0, Math.Sin(Math.PI * Math.Pow(s, 0.72))), 0.72) + 0.048f * Smooth(s * 5) ;
    static float Wide(float s) => 0.122f * (float)Math.Pow(Math.Max(0, Math.Sin(Math.PI * Math.Pow(s, 0.6))), 0.8) + 0.016f * Smooth(s * 5);
    const float BodyLen = 0.95f;

    float Bend(float s) => (0.018f + 0.13f * s * s) * (vigour + 0.4f * push) * Sin(tail - s * 3.3f);

    V3 ToWorld(V3 p)
    {
      float x = p.X * crol - p.Y * srol, y = p.X * srol + p.Y * crol, z = p.Z;
      float y2 = y * cpit + z * spit, z2 = z * cpit - y * spit;
      return new V3(x * cyaw + z2 * syaw + fishX, y2 + fishY, z2 * cyaw - x * syaw);
    }

    Vert Shade(V3 p, V3 n, float u, float v, bool flat)
    {
      var w = ToWorld(p); var o = new V3(fishX, fishY, 0); var nw = (ToWorld(n) - o).Norm();
      Project(w.X, w.Y, w.Z, out float sx, out float sy, out float d);
      var view = (cam - w).Norm(); float facing = Math.Abs(V3.Dot(nw, view));
      float l = flat ? 0.95f + 0.15f * nw.Y : 0.66f + 0.42f * nw.Y + 0.16f * facing + 0.5f * (float)Math.Pow(1 - facing, 3);
      return new Vert { X = sx, Y = sy, Z = d, U = u, V = v, L = Math.Max(0.25f, l) + pulse * 0.12f };
    }

    void Fish()
    {
      cyaw = Cos(fishYaw); syaw = Sin(fishYaw); cpit = Cos(fishPitch); spit = Sin(fishPitch); crol = Cos(fishRoll + barrel); srol = Sin(fishRoll + barrel);
      int stride = Sides + 1;
      for (int i = 0; i <= Rings; i++)
      {
        float s = i / (float)Rings, t = Tall(s), w = Wide(s), x = Bend(s), z = (0.5f - s) * BodyLen;
        for (int j = 0; j <= Sides; j++)
        {
          float a = j * 6.2832f / Sides;
          local[i * stride + j] = new V3(x + Sin(a) * w, Cos(a) * t, z);
        }
      }
      for (int i = 0; i <= Rings; i++)
        for (int j = 0; j <= Sides; j++)
        {
          int k = i * stride + j;
          var du = local[Math.Min(Rings, i + 1) * stride + j] - local[Math.Max(0, i - 1) * stride + j];
          var dv = local[i * stride + (j + 1) % Sides] - local[i * stride + (j + Sides - 1) % Sides];
          var n = V3.Cross(du, dv).Norm();
          float a = j * 6.2832f / Sides;
          if (n.X * Sin(a) + n.Y * Cos(a) < 0) n = n * -1;
          if (i == 0) n = new V3(0, 0, 1);
          body[k] = Shade(local[k], n, i / (float)Rings, j / (float)Sides, false);
        }
      nFaces = 0;

      for (int i = 0; i < Rings; i++)
        for (int j = 0; j < Sides; j++)
        {
          int k = i * stride + j;
          Tri(body[k], body[k + 1], body[k + stride], skin, TW, TH); Tri(body[k + 1], body[k + stride + 1], body[k + stride], skin, TW, TH);
        }

      // tail fin: a fork that whips a little behind the body
      Fin(7, 10, (u, v) =>
      {
        float s = 0.97f + u * 0.3f * (0.62f + 0.38f * (float)Math.Pow(Math.Abs(v * 2 - 1), 1.4)), h = (v - 0.5f) * 2;
        return new V3(Bend(s) + 0.02f * u * Sin(tail - 4.6f - Math.Abs(h) * 0.7f), h * (0.045f + 0.215f * (float)Math.Pow(u, 0.75)), (0.5f - s) * BodyLen);
      });
      // back and belly fins
      Fin(10, 4, (u, v) =>
      {
        float s = 0.24f + u * 0.62f + v * 0.07f, h = 0.13f * (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1, 0.1 + u * 0.88)), 0.6) * (1 + 0.08f * Sin(u * 40));
        return new V3(Bend(s) + v * 0.02f * Sin(tail * 0.7f - u * 5), Tall(Math.Min(1, s)) * 0.96f + v * h, (0.5f - s) * BodyLen);
      });
      Fin(7, 4, (u, v) =>
      {
        float s = 0.56f + u * 0.32f + v * 0.09f, h = 0.12f * (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1, 0.14 + u * 0.84)), 0.6);
        return new V3(Bend(s), -Tall(Math.Min(1, s)) * 0.96f - v * h, (0.5f - s) * BodyLen);
      });
      // side fins, rowing; spread wide in turns
      for (int side = -1; side <= 1; side += 2)
      {
        float sd = side, flap = 0.55f + 0.4f * Sin(tail * 0.55f + (side > 0 ? 0 : 0.9f)) + Clamp(fishRoll * sd, -0.3f, 0.3f);
        Fin(6, 6, (u, v) =>
        {
          float reach = u * 0.25f * (0.7f + 0.3f * Sin(3.1416f * v)), s = 0.33f + v * 0.05f + u * (0.07f + v * 0.13f);
          return new V3(sd * (Wide(0.33f) * 0.9f + reach * Cos(flap * 0.8f)) + Bend(0.33f), -0.05f - reach * Sin(flap * 0.8f) * 0.9f - v * 0.02f, (0.5f - s) * BodyLen);
        });
      }
      float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
      for (int i = 0; i < nFaces; i++)
      {
        ref var f = ref faces[i];
        x0 = Math.Min(x0, Math.Min(f.A.X, Math.Min(f.B.X, f.C.X))); x1 = Math.Max(x1, Math.Max(f.A.X, Math.Max(f.B.X, f.C.X)));
        y0 = Math.Min(y0, Math.Min(f.A.Y, Math.Min(f.B.Y, f.C.Y))); y1 = Math.Max(y1, Math.Max(f.A.Y, Math.Max(f.B.Y, f.C.Y)));
      }
      fox = (int)Math.Max(0, x0 - 1); foy = (int)Math.Max(0, y0 - 1);
      fw = ((int)Math.Min(W, x1 + 2) - fox) * SS; fh = ((int)Math.Min(H, y1 + 2) - foy) * SS;
      if (fw <= 0 || fh <= 0) return;
      if (fpx.Length < fw * fh) { fpx = new int[fw * fh]; fz = new float[fw * fh]; }
      Raster3D.Rows(0, fh, PaintFaces);
      if (pulse > 0.03f && Project(fishX, fishY, 0, out float gx, out float gy, out float gd))
        Dot(Kind.Glow, gx, gy, 0.95f * F / gd, gd + 0.5f, look.Glow, pulse * 0.2f * look.GlowGain);
      ref var it = ref Add(Kind.Fish, -cam.Z);
      it.Left = fox; it.Top = foy; it.Right = fox + fw / SS - 1; it.Bottom = foy + fh / SS - 1;
    }

    readonly Vert[] grid = new Vert[16 * 16];
    void Fin(int nu, int nv, Func<float, float, V3> at)
    {
      for (int i = 0; i <= nu; i++)
        for (int j = 0; j <= nv; j++)
        {
          float u = i / (float)nu, v = j / (float)nv;
          var p = at(u, v); var n = V3.Cross(at(u + 0.02f, v) - p, at(u, v + 0.02f) - p).Norm();
          // rays run away from the body: along u for tail and side fins, along v for the long ones
          bool upright = nv == 4;
          grid[i * 16 + j] = Shade(p, n, upright ? v : u, upright ? u : v, true);
        }
      for (int i = 0; i < nu; i++)
        for (int j = 0; j < nv; j++)
        {
          int k = i * 16 + j;
          Tri(grid[k], grid[k + 1], grid[k + 16], fin, 64, 64); Tri(grid[k + 1], grid[k + 17], grid[k + 16], fin, 64, 64);
        }
    }

    struct Face { public Vert A, B, C; public int[] Tex; public int Tw, Th; }
    Face[] faces = new Face[2048]; int nFaces;
    void Tri(Vert a, Vert b, Vert c, int[] tex, int tw, int th)
    {
      if (nFaces == faces.Length) Array.Resize(ref faces, nFaces * 2);
      ref var f = ref faces[nFaces++];
      f.A = a; f.B = b; f.C = c; f.Tex = tex; f.Tw = tw; f.Th = th;
    }

    void PaintFaces(int from, int to)
    {
      Array.Clear(fpx, from * fw, (to - from) * fw); Array.Clear(fz, from * fw, (to - from) * fw);
      for (int i = 0; i < nFaces; i++) PaintFace(ref faces[i], from, to);
    }

    unsafe void PaintFace(ref Face f, int from, int to)
    {
      float ax = (f.A.X - fox) * SS, ay = (f.A.Y - foy) * SS, bx = (f.B.X - fox) * SS, by = (f.B.Y - foy) * SS, cx = (f.C.X - fox) * SS, cy = (f.C.Y - foy) * SS;
      int y0 = (int)Math.Max(from, Math.Min(ay, Math.Min(by, cy))), y1 = (int)Math.Min(to - 1, Math.Max(ay, Math.Max(by, cy)));
      if (y0 > y1) return;
      float area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
      if (Math.Abs(area) < 1e-4f) return;
      float inv = 1 / area;
      int x0 = (int)Math.Max(0, Math.Min(ax, Math.Min(bx, cx))), x1 = (int)Math.Min(fw - 1, Math.Max(ax, Math.Max(bx, cx)));
      int tw = f.Tw, th = f.Th; float dwb = (cy - ay) * inv, dwc = -(by - ay) * inv;
      fixed (int* px = fpx, tex = f.Tex) fixed (float* fzp = fz)
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f - ay, qx = x0 + 0.5f - ax;
        float wb = (qx * (cy - ay) - (cx - ax) * py) * inv, wc = ((bx - ax) * py - qx * (by - ay)) * inv;
        for (int x = x0; x <= x1; x++, wb += dwb, wc += dwc)
        {
          float wa = 1 - wb - wc;
          if (wa < 0 || wb < 0 || wc < 0) continue;
          float z = 1 / (f.A.Z * wa + f.B.Z * wb + f.C.Z * wc); int o = y * fw + x;
          if (z < fzp[o]) continue;
          int tu = (int)((f.A.U * wa + f.B.U * wb + f.C.U * wc) * (tw - 1)), tv = (int)((f.A.V * wa + f.B.V * wb + f.C.V * wc) * (th - 1));
          if (tu < 0) tu = 0; else if (tu >= tw) tu = tw - 1; if (tv < 0) tv = 0; else if (tv >= th) tv = th - 1;
          int t = tex[tv * tw + tu], al = (int)((uint)t >> 24);
          float l = f.A.L * wa + f.B.L * wb + f.C.L * wc, hot = l > 1 ? (l - 1) * 90 : 0;
          int r = Math.Min(255, (int)(((t >> 16) & 255) * l + hot)), g = Math.Min(255, (int)(((t >> 8) & 255) * l + hot)), bl = Math.Min(255, (int)((t & 255) * l + hot));
          if (al < 250)      // see-through fin over whatever is there already
          {
            int old = px[o], oa = (int)((uint)old >> 24), k = 255 - al;
            r = (r * al + ((old >> 16) & 255) * k) / 255; g = (g * al + ((old >> 8) & 255) * k) / 255; bl = (bl * al + (old & 255) * k) / 255; al += oa * k / 255;
          }
          else al = 255;
          px[o] = (al << 24) | (r << 16) | (g << 8) | bl; fzp[o] = z;               // colours are premultiplied
        }
      }
    }

    void PaintFish(int[] px, ref Item it, int y0, int y1)
    {
      for (int y = y0; y <= y1; y++)
        for (int x = it.Left; x <= it.Right; x++)
        {
          int o = (y - foy) * SS * fw + (x - fox) * SS, a = 0, r = 0, g = 0, b = 0;
          for (int k = 0; k < 4; k++)
          {
            int c = fpx[o + (k & 1) + (k >> 1) * fw];
            a += (int)((uint)c >> 24); r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255;
          }
          if (a == 0) continue;
          float un = 255f / a; Under(px, x, y, r * un, g * un, b * un, a / 1020f);      // back from premultiplied
        }
    }

    // Skin and fin pictures. Skin: u = nose to tail, v = once around the body starting at the back.
    void BakeFish(int kind)
    {
      Col back, side, belly, mark, finA, finB, black = new Col(0x0A0A12), white = new Col(0xFFFFFF);
      switch (kind)
      {
        case 1: back = new Col(0x101A4A); side = new Col(0x26409C); belly = new Col(0x5B7FE0); mark = new Col(0x6CFFF2); finA = new Col(0x2B4FC0); finB = new Col(0x7DFFF0); break;   // lantern fish
        case 2: back = new Col(0x1238B0); side = new Col(0x2468F0); belly = new Col(0x6FA8FF); mark = new Col(0x081040); finA = new Col(0xFFD21E); finB = new Col(0xFFF08A); break;   // blue tang
        case 3: back = new Col(0xF06010); side = new Col(0xFF7A1C); belly = new Col(0xFFB060); mark = new Col(0xFFFFFF); finA = new Col(0xFF7A1C); finB = new Col(0x201018); break;   // clownfish
        default: back = new Col(0xE84A08); side = new Col(0xFF7412); belly = new Col(0xFFB04A); mark = new Col(0x4FC8FF); finA = new Col(0xFF6A10); finB = new Col(0xFFC060); break;  // garibaldi
      }
      for (int y = 0; y < TH; y++)
        for (int x = 0; x < TW; x++)
        {
          float s = x / (TW - 1f), v = y / (TH - 1f), h = v < 0.5f ? v * 2 : 2 - v * 2;   // h: 0 back .. 1 belly
          Col c = h < 0.5f ? Col.Mix(back, side, Smooth(h * 2.2f)) : Col.Mix(side, belly, Smooth((h - 0.5f) * 2));
          // rows of scales
          float row = h * 15, col = s * 34 + ((int)row & 1) * 0.5f, fx = col - (float)Math.Floor(col) - 0.5f, fy = row - (float)Math.Floor(row);
          float scale = Smooth(((float)Math.Sqrt(fx * fx + (fy - 0.1f) * (fy - 0.1f) * 0.9f) - 0.35f) * 4);
          float k = s > 0.2f ? 1.05f - 0.2f * scale : 1; c.R *= k; c.G *= k; c.B *= k;
          if (kind == 3)       // three white bands with black edges
            for (int b = 0; b < 3; b++)
            {
              float at = b == 0 ? 0.25f : b == 1 ? 0.55f : 0.9f, wid = b == 0 ? 0.05f : b == 1 ? 0.065f : 0.035f;
              float d = Math.Abs(s - at - (b == 1 ? 0.03f * Sin(h * 5) : 0.012f * Sin(h * 4))) - wid;
              if (d < 0.02f) c = Col.Mix(d < 0 ? white : black, c, d < 0 ? 0 : Smooth(d / 0.02f));
            }
          else if (kind == 2)  // dark sweep along the back, yellow towards the tail
          {
            float d = Math.Abs(h - 0.3f - 0.1f * Sin(s * 7)) - 0.13f * Smooth((s - 0.12f) * 5);
            c = Col.Mix(mark, c, Smooth(d * 14 + 0.5f)); c = Col.Mix(c, finA, Smooth((s - 0.86f) * 12));
          }
          else if (kind == 1)  // glowing dots in lines along the side
          {
            for (int b = 0; b < 3; b++)
            {
              float n = s * (16 + b * 5), dx = (n - (float)Math.Floor(n) - 0.5f) / (16 + b * 5) * 3.4f, dy = (h - (0.28f + b * 0.2f + 0.04f * Sin(s * 6))) * 1.2f;
              if (s > 0.2f) c = Col.Mix(mark, c, Smooth(((float)Math.Sqrt(dx * dx + dy * dy) - 0.018f) / 0.035f));
            }
          }
          else                 // a few blue flecks behind the head
          {
            float n1 = Hash((int)(s * 40), (int)(h * 12), 77);
            if (s > 0.15f && s < 0.75f && h < 0.45f && n1 < 0.1f) c = Col.Mix(c, mark, 0.75f * (1 - Smooth((float)Math.Sqrt(Math.Pow(s * 40 % 1 - 0.5, 2) + Math.Pow(h * 12 % 1 - 0.5, 2)) * 2.4f)));
          }
          float gill = Math.Abs(s - 0.235f - 0.03f * Sin(h * 3.1f)); if (h > 0.25f && h < 0.85f && kind != 3) { float g = 0.7f + 0.3f * Smooth(gill * 70); c.R *= g; c.G *= g; c.B *= g; }
          float ex = (s - 0.115f) * 1.0f, ey = (h - 0.4f) * 0.32f, ed = (float)Math.Sqrt(ex * ex + ey * ey);
          if (ed < 0.034f) c = ed < 0.021f ? (ex + ey * 0.5f > 0.004f || ey > -0.004f ? black : white) : Col.Mix(white, mark, 0.35f);
          skin[y * TW + x] = Pack(c, 255);
        }
      for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
          float u = x / 63f, v = y / 63f, ray = 0.5f + 0.5f * Sin(v * 82);
          Col c = Col.Mix(finA, finB, Smooth(u * 1.25f - 0.35f)); float k = 0.74f + 0.3f * ray; c.R *= k; c.G *= k; c.B *= k;
          fin[y * 64 + x] = Pack(c, (int)(245 - 95 * u * (1 - 0.5f * ray)));
        }
    }
    static int Pack(Col c, int a) => (a << 24) | Surface.Rgb((int)c.R, (int)c.G, (int)c.B);
  }
}
