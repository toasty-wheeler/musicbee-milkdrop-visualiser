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
    V3 camPosW;
    // turbo: fires when the music kicks in (energy jumps above its recent level), holds while it stays up
    float energySlow, turbo, turboHold, turboCool, pop;
    float playing, silentFor;                                  // 0 while the music is paused/silent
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
      sparks.Clear(); embers.Clear(); meteors.Clear(); blimps.Clear(); blimpTimer = 1f; ropeInit = false; turbo = turboHold = turboCool = pop = 0; energySlow = 0;
      foreach (var l in marks) l.Clear(); foreach (var l in streaks) l.Clear(); foreach (var l in heads) l.Clear(); foreach (var l in smokeTr) l.Clear(); planes.Clear();
    }

    int Neon(float k, float v = 1f) => Surface.Hsv(hue + k, Preset == 2 ? 0.55f : 0.85f, Math.Max(0, Math.Min(1, v)));

    static float WrapAngle(float a) { while (a > Math.PI) a -= (float)(2 * Math.PI); while (a < -Math.PI) a += (float)(2 * Math.PI); return a; }
    static V3 Right(float h) => new V3((float)Math.Cos(h), 0, -(float)Math.Sin(h));
    static float Wrap(float a) { while (a > Math.PI) a -= (float)(Math.PI * 2); while (a < -Math.PI) a += (float)(Math.PI * 2); return a; }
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

      // ---- is anything playing? (paused = silence) ----
      silentFor = a.Volume > 0.004f ? 0 : silentFor + dt;
      playing += ((silentFor < 0.4f ? 1f : 0f) - playing) * Math.Min(1f, dt * 1.5f);

      // ---- turbo when the music kicks in ----
      energySlow += (energy - energySlow) * Math.Min(1f, dt * 0.35f);
      turboCool = Math.Max(0, turboCool - dt);
      if (a.Beat && turboCool <= 0 && energy > 0.45f && energy - energySlow > 0.12f) { turboHold = 2.6f; turboCool = 8f; pop = 1; }
      if (turboHold > 0 && a.Beat && energy - energySlow > 0.05f) { turboHold = Math.Max(turboHold, 1.2f); pop = 1; }
      if (DebugTurbo) turboHold = 1;
      turboHold = Math.Max(0, turboHold - dt);
      turbo += ((turboHold > 0 ? 1f : 0f) - turbo) * Math.Min(1f, dt * (turboHold > 0 ? 6f : 1.5f));
      pop = Math.Max(0, pop - dt * 5f);

      // ---- move along the road ----
      float speed = 28f + 30f * energy + 18f * kick + 26f * turbo;
      speedNow = speed;
      carS += speed * dt;
      At((long)((carS + ViewDist) / Step) + 2);
      while (track.Count > 2 && firstIndex < (long)(carS / Step) - 20) { track.RemoveAt(0); firstIndex++; }
      { var o = At((long)(carS / Step)); originX = o.X; originZ = o.Z; }
      Pose(carS, out V3 roadPos, out float heading);

      // ---- drift: angle follows the bend ahead and the music; springs give weight transfer ----
      float k = Curvature(carS + 16);
      float gain = 0.34f + 0.55f * energy + 0.25f * kick;
      float target = Clamp(k * gain, -0.62f, 0.62f) * playing;          // paused: grip, no drift
      Spring(ref drift, ref driftVel, target, 55f, 8.5f, dt);                      // slight overshoot on flicks
      // body roll towards the outside; underdamped so it sways when the car flicks over
      float rollTarget = Clamp(drift * 0.3f + driftVel * 0.07f, -0.22f, 0.22f);   // body leans out of the bend
      Spring(ref roll, ref rollVel, rollTarget, 95f, 6.5f, dt);
      // extra rear lift while the car is changing direction (the "flick")
      float twistTarget = Math.Abs(driftVel) > 0.35f ? Clamp(driftVel * 0.12f, -0.17f, 0.17f) : 0;   // only while changing sides
      Spring(ref twist, ref twistVel, twistTarget, 70f, 7f, dt);
      // squat on the beat
      // slide to the outside of the bend
      float wantLat = Clamp(-k * 2.4f * (0.6f + 0.7f * energy), -4f, 4f) * playing;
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
      var cam = basePos - cf * (4.3f + 0.6f * turbo) + cr * camSide + new V3(0, 1.25f, 0);
      var look = basePos + cf * 5.5f - cr * (camSide * 0.15f) + new V3(0, 0.7f, 0);
      camPosW = cam;
      r3.Begin(s, cam, look, 0.68f - 0.07f * turbo, camRoll);               // turbo: wider view, camera drops back

      DrawBackground(s, a);
      UpdateShootingStars(s, dt);
      DrawShootingStars(s);
      DrawWorld();
      DrawLampPools();
      DrawSunReflection(s, a);
      UpdateTrails(dt);
      DrawTrails();
      DrawSmokeRibbons(a);
      UpdatePlanes(dt, carPos, heading);
      DrawPlanes();
      UpdateBlimps(dt);
      DrawBlimps();
      DrawCar(s, a, carPos, carYaw);
      UpdateSparks(dt);
      DrawTurbo(s, a, dt);
      UpdateEmbers(dt);
      DrawEmbers(s);
      UpdateRope(dt, a);
      DrawRope();
      DrawCd(s, dt);
    }

    // ---------------- shooting stars across the sky (more when the music is intense) ----------------
    struct Meteor { public float X, Y, VX, VY, Age, Life, Len; }
    readonly List<Meteor> meteors = new List<Meteor>();

    void UpdateShootingStars(Surface s, float dt)
    {
      // about one every 20 s when quiet, up to one every ~3 s at full intensity
      float rate = 0.05f + 0.28f * energy * energy * playing;
      if (meteors.Count < 3 && rnd.NextDouble() < rate * dt)
      {
        float dir = rnd.Next(2) == 0 ? -1 : 1;
        float ang = 0.45f + (float)rnd.NextDouble() * 0.45f;                // radians below horizontal
        float sp = s.W * (0.12f + (float)rnd.NextDouble() * 0.1f);   // drifts slowly across
        meteors.Add(new Meteor
        {
          X = (float)rnd.NextDouble() * s.W, Y = (float)rnd.NextDouble() * s.H * 0.3f,
          VX = dir * sp * (float)Math.Cos(ang), VY = sp * (float)Math.Sin(ang),
          Life = 1.8f + (float)rnd.NextDouble() * 1.4f, Len = 0.04f + (float)rnd.NextDouble() * 0.03f + 0.02f * energy,
        });
      }
      for (int i = meteors.Count - 1; i >= 0; i--)
      {
        var m = meteors[i]; m.Age += dt; m.X += m.VX * dt; m.Y += m.VY * dt;
        // gone once the whole streak has dropped below the horizon (behind the world) or off the screen
        float sp = (float)Math.Sqrt(m.VX * m.VX + m.VY * m.VY);
        float tailX = m.X - m.VX / sp * m.Len * s.W, tailY = m.Y - m.VY / sp * m.Len * s.W;
        bool below = tailY > HorizonAt(tailX) + 2 || tailY > s.H;
        bool off = tailX < -s.W * 0.2f || tailX > s.W * 1.2f;
        if (below || off || m.Age > 30) meteors.RemoveAt(i); else meteors[i] = m;
      }
    }

    void DrawShootingStars(Surface s)
    {
      foreach (var m in meteors)
      {
        float bright = 0.45f * Math.Min(1f, m.Age / 0.4f);                     // fades in, then stays lit as it falls; kept dim
        float sp = (float)Math.Sqrt(m.VX * m.VX + m.VY * m.VY);
        float tx = -m.VX / sp * m.Len * s.W, ty = -m.VY / sp * m.Len * s.W;
        int head = Preset == 1 ? Neon(0.55f) : Preset == 2 ? Surface.Rgb(255, 230, 190) : Surface.Rgb(210, 225, 255);
        const int N = 10;
        for (int k = 0; k < N; k++)
        {
          float a0 = k / (float)N, a1 = (k + 1) / (float)N;
          int c = Surface.Scale(head, (int)(255 * bright * (1 - a0) * (1 - a0)));
          s.ThickLine(m.X + tx * a0, m.Y + ty * a0, m.X + tx * a1, m.Y + ty * a1, c, Math.Max(1f, s.H / 900f) * (1.4f - a0));
        }
        s.Glow(m.X, m.Y, Math.Max(1.5f, s.H / 480f), Surface.Scale(head, (int)(200 * bright)));
      }
    }

    // ---------------- PS1-style spinning CD, bottom left: album art on the label side ----------------
    const int CdTex = 128;
    int[] cdArt; int cdArtVersion = -1; float cdAngle;

    void RefreshCdArt()
    {
      int v; lock (TrackInfo.Lock) v = TrackInfo.Version;
      if (v == cdArtVersion) return;
      cdArtVersion = v; cdArt = null;
      lock (TrackInfo.Lock)
      {
        if (TrackInfo.Art == null) return;
        try
        {
          using (var bmp = new System.Drawing.Bitmap(CdTex, CdTex, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
          {
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
              g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
              var src = TrackInfo.Art; int side = Math.Min(src.Width, src.Height);   // centre square crop
              g.DrawImage(src, new System.Drawing.Rectangle(0, 0, CdTex, CdTex),
                new System.Drawing.Rectangle((src.Width - side) / 2, (src.Height - side) / 2, side, side), System.Drawing.GraphicsUnit.Pixel);
            }
            var d = bmp.LockBits(new System.Drawing.Rectangle(0, 0, CdTex, CdTex), System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
            var px = new int[CdTex * CdTex];
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
            bmp.UnlockBits(d);
            for (int i = 0; i < px.Length; i++) px[i] &= 0xFFFFFF;
            cdArt = px;
          }
        }
        catch { cdArt = null; }
      }
    }

    void DrawCd(Surface s, float dt)
    {
      RefreshCdArt();
      cdAngle += dt * (float)(Math.PI * 2 / 1.8);                 // one turn every 1.8 s, like the old loading discs
      if (cdAngle > Math.PI * 2) cdAngle -= (float)(Math.PI * 2);
      float cs = (float)Math.Cos(cdAngle);
      int R = Math.Max(10, (int)(s.H * 0.075f));
      int cx = (int)(s.H * 0.04f) + R, cy = s.H - (int)(s.H * 0.04f) - R;
      float halfW = R * Math.Abs(cs);
      bool front = cs > 0;
      float shade = 0.55f + 0.45f * Math.Abs(cs);
      // a sweep of light across the face as it turns
      float sheenX = (float)Math.Sin(cdAngle * 2) * 0.9f;
      bool outline = Preset == 1;

      if (halfW < 1.2f)
      {
        // edge-on: a thin bright sliver
        for (int y = -R; y <= R; y++) s.Set(cx, cy + y, Surface.Rgb(200, 200, 215));
        return;
      }
      int x0 = (int)Math.Floor(-halfW), x1 = (int)Math.Ceiling(halfW);
      for (int y = -R; y <= R; y++)
      {
        int py = cy + y; if (py < 0 || py >= s.H) continue;
        float v = y / (float)R;
        for (int x = x0; x <= x1; x++)
        {
          int pxx = cx + x; if (pxx < 0 || pxx >= s.W) continue;
          float u = x / halfW;                          // back onto the flat disc
          float r2 = u * u + v * v;
          if (r2 > 1f) continue;
          float r = (float)Math.Sqrt(r2);
          if (r < 0.13f) continue;                      // the hole
          int col;
          bool edge = r > 0.955f;
          if (outline)
          {
            if (!(edge || (r > 0.13f && r < 0.17f) || (r > 0.31f && r < 0.335f))) continue;
            col = Neon(0.5f + 0.5f * r);
          }
          else if (r < 0.33f)
          {
            // clear plastic hub with a stacking ring
            int k = r > 0.26f && r < 0.29f ? 150 : 105;
            col = Surface.Rgb(k, k, k + 18);
          }
          else if (front)
          {
            float uu = (cs > 0 ? u : -u);
            if (cdArt != null)
            {
              int tx = Math.Min(CdTex - 1, Math.Max(0, (int)((uu * 0.5f + 0.5f) * CdTex)));
              int ty = Math.Min(CdTex - 1, Math.Max(0, (int)((v * 0.5f + 0.5f) * CdTex)));
              col = cdArt[ty * CdTex + tx];
            }
            else col = Surface.Hsv(0.78f + 0.12f * v, 0.65f, 0.55f + 0.2f * u);   // plain printed label
            if (edge) col = Surface.Rgb(220, 220, 230);
          }
          else
          {
            // data side: silver with a rainbow that slides round as it spins
            float ang = (float)Math.Atan2(v, u) / (float)(Math.PI * 2) + 0.5f;
            float hue = ang * 2 + r * 0.6f + cdAngle * 0.15f;
            hue -= (float)Math.Floor(hue);
            int rainbow = Surface.Hsv(hue, 0.45f, 0.95f);
            int groove = (int)(r * 60) % 2 == 0 ? 205 : 185;
            col = Surface.Lerp(Surface.Rgb(groove, groove, groove + 12), rainbow, (int)(110 * (0.4f + 0.6f * Math.Abs((float)Math.Sin(ang * Math.PI * 4)))));
            if (edge) col = Surface.Rgb(235, 235, 245);
          }
          if (!outline)
          {
            col = Surface.Scale(col, (int)(shade * 256));
            float sh = 1f - Math.Abs(u - sheenX) * 3.2f;          // moving highlight band
            if (sh > 0) col = Surface.AddSat(col, Surface.Rgb((int)(70 * sh), (int)(70 * sh), (int)(80 * sh)));
          }
          s.Px[py * s.W + pxx] = col;
        }
      }
    }

    // ---------------- turbo flames out of the diffuser, sparks on each pop ----------------
    struct Spark { public double X, Z; public float Y, VX, VY, VZ, Age, Life; }
    readonly List<Spark> sparks = new List<Spark>();

    void UpdateSparks(float dt)
    {
      for (int i = sparks.Count - 1; i >= 0; i--)
      {
        var p = sparks[i]; p.Age += dt;
        if (p.Age > p.Life) { sparks.RemoveAt(i); continue; }
        p.X += p.VX * dt; p.Z += p.VZ * dt; p.Y += p.VY * dt; p.VY -= 9f * dt;
        if (p.Y < 0.02f) { p.Y = 0.02f; p.VY = Math.Abs(p.VY) * 0.35f; }
        sparks[i] = p;
      }
    }

    void DrawTurbo(Surface s, AudioData a, float dt)
    {
      if (carModel == null || (turbo < 0.02f && sparks.Count == 0)) return;
      leanBody = true;
      float flick = 0.75f + 0.25f * (float)Math.Sin(a.Time * 61) * (float)Math.Sin(a.Time * 37 + 1);
      float len = (0.35f + 0.55f * turbo + 0.6f * pop) * flick;
      foreach (var ep in ExhaustPos)
      {
        var root = L(ep.X, ep.Y, ep.Z - 0.02f);
        var tip = L(ep.X, ep.Y + 0.02f, ep.Z - 0.02f - len * 1.6f);
        if (turbo > 0.02f)
          for (int k = 0; k <= 10; k++)
          {
            float f = k / 10f;
            var p = root + (tip - root) * f;
            if (!r3.Project(p, out float x, out float y, out float z) || z < 0.3f) continue;
            if (k == 0 && !r3.ProjectVisible(p, out x, out y)) break;           // exhaust hidden: no flame
            float wr = (0.09f + 0.07f * pop) * (1 - 0.75f * f) * turbo;
            float pr = Math.Max(1.2f, wr * r3.F / z);
            int c;
            if (Preset == 1) c = Neon(0.5f + 0.3f * f);
            else if (f < 0.25f) c = Surface.Lerp(Surface.Rgb(220, 235, 255), Surface.Rgb(90, 140, 255), (int)(f * 4 * 256));   // hot blue-white core
            else c = Surface.Lerp(Surface.Rgb(255, 170, 40), Surface.Rgb(200, 40, 10), (int)((f - 0.25f) / 0.75f * 256));    // orange tail
            s.Glow(x, y, pr * 2.2f, Surface.Scale(c, (int)(230 * (1 - 0.6f * f) * turbo)));
          }
        // pops throw sparks out of the back
        if (pop > 0.9f && Preset != 1)
          for (int n = 0; n < 6; n++)
          {
            float sp = 6 + 8 * (float)rnd.NextDouble();
            var back = carF * -sp + carR * (float)(rnd.NextDouble() - 0.5) * 3f;
            sparks.Add(new Spark { X = root.X + originX, Z = root.Z + originZ, Y = root.Y, VX = back.X, VZ = back.Z, VY = 1 + 2.5f * (float)rnd.NextDouble(), Life = 0.35f + 0.35f * (float)rnd.NextDouble() });
          }
      }
      // ember sparks: short bright streaks
      foreach (var p in sparks)
      {
        var w = new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ));
        var w2 = w - new V3(p.VX, p.VY, p.VZ) * 0.025f;
        float f = 1 - p.Age / p.Life;
        r3.Line(w2, w, Surface.Scale(Surface.Rgb(255, 190, 80), (int)(255 * f)));
      }
      // warm halo round the diffuser
      if (turbo > 0.05f && Preset != 1 && r3.ProjectVisible(L(0, ExhaustPos[0].Y, ExhaustPos[0].Z - 0.1f), out float hx, out float hy))
        s.Glow(hx, hy, 10 + 18 * turbo + 14 * pop, Surface.Scale(Surface.Rgb(255, 120, 40), (int)(120 * turbo)));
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
      int bg = Biome((long)(carS / Step));
      if (bg == City) DrawSkyline(s);
      else if (bg == Vapor) DrawPeaks(s);
      else s.Line(0, HorizonAt(0), s.W, HorizonAt(s.W), Neon(0.5f, 0.7f));   // open sea: just the horizon
    }

    // The sun on the sea: its mirror image broken into wavering horizontal streaks, drawn only on water.
    void DrawSunReflection(Surface s, AudioData a)
    {
      if (Preset == 1 || Biome((long)(carS / Step)) != Coast) return;
      if (!r3.SkyPoint(0.4f, 0f, out float cx, out float cy)) return;
      float R = s.H * (0.22f + 0.035f * Clamp(a.BassAtt - 1, -0.5f, 1.5f) + 0.03f * kick);
      int top = Preset == 2 ? Surface.Rgb(255, 240, 150) : Surface.Rgb(255, 220, 90);
      int bot = Preset == 2 ? Surface.Rgb(255, 80, 60) : Surface.Rgb(255, 40, 140);
      var tag = r3.Tag; var px = s.Px; int W = s.W;
      float t0 = (float)a.Time;
      int yStart = Math.Max(0, (int)HorizonAt(cx) + 1);
      for (int y = yStart; y < s.H; y++)
      {
        float hy = HorizonAt(cx);
        float d = (y - hy) / Math.Max(1f, s.H - hy);                       // 0 at the horizon .. 1 at the bottom
        if (d < 0) continue;
        // ripples: chunky 3-pixel rows that come and go, each sliding left/right in steps (PS1 style)
        int yb = y / 3;
        float row = (float)Math.Sin(yb * 1.4f + Math.Floor(t0 * 8) * 0.9f);
        if (row < -0.5f) continue;
        float shift = R * 0.25f * (float)Math.Sin(yb * 0.7f + Math.Floor(t0 * 6) * 0.8f) * (0.5f + d);
        shift = (float)Math.Round(shift / 6f) * 6f;
        float half = R * (0.8f + 0.4f * d) * (0.6f + 0.4f * (float)Math.Abs(Math.Sin(yb * 0.5f)));
        float fade = (1 - d) * Clamp((row + 0.5f) / 0.7f, 0, 1);
        int col = Surface.Scale(Surface.Lerp(bot, top, (int)(Clamp(d * 2.2f, 0, 1) * 256)), (int)(256 * fade));
        if (fade < 0.02f) continue;
        int x0 = Math.Max(0, (int)(cx + shift - half)), x1 = Math.Min(W - 1, (int)(cx + shift + half));
        int rowI = y * W;
        for (int x = x0; x <= x1; x++)
        {
          if (tag[rowI + x] != 1) continue;
          px[rowI + x] = Surface.AddSat(px[rowI + x], col);                   // flat, hard-edged streaks
        }
      }
    }

    // Vaporwave: wireframe mountain peaks all round the horizon, each one riding a spectrum band.
    void DrawPeaks(Surface s)
    {
      const int N = 40;
      int fill = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(70, 30, 80) : Surface.Rgb(20, 6, 44);
      for (int i = 0; i < N; i++)
      {
        float az0 = i * (float)(Math.PI * 2 / N) - 0.06f, az1 = (i + 1.6f) * (float)(Math.PI * 2 / N);
        int bi = (i * 5) % bands.Length;
        float v = Clamp(smooth[bi], 0, 1);
        float el = (0.03f + 0.12f * v) * (0.6f + 0.4f * (float)Math.Abs(Math.Sin(i * 2.3)));
        if (!r3.SkyPoint(az0, 0, out float ax, out float ay) || !r3.SkyPoint(az1, 0, out float bx, out float by) ||
            !r3.SkyPoint((az0 + az1) * 0.5f, el, out float cx, out float cy)) continue;
        s.FillPoly(fill, ax, ay, bx, by, cx, cy);
        int oc = Neon(0.75f + i / (float)N * 0.25f, 0.9f);
        s.Line(ax, ay, cx, cy, oc); s.Line(bx, by, cx, cy, oc);
        s.Line((ax + cx) * 0.5f, (ay + cy) * 0.5f, (bx + cx) * 0.5f, (by + cy) * 0.5f, Surface.Scale(oc, 110));
      }
      s.Line(0, HorizonAt(0), s.W, HorizonAt(s.W), Neon(0.85f));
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
        int bio = Biome(i);
        bool tunnelHere = InTunnel(i);
        if (bio == Vapor && Preset != 1) grass = Surface.Scale(Preset == 2 ? Surface.Rgb(70, 30, 80) : Surface.Rgb(16, 4, 36), shade);
        if (bio != Coast || tunnelHere)
        {
          Quad(pa - ra * 90 + down, pa - ra * k1 + down, pb - rb * k1 + down, pb - rb * 90 + down, grass, 0, false);
          Quad(pa + ra * k1 + down, pa + ra * 90 + down, pb + rb * 90 + down, pb + rb * k1 + down, grass, 0, false);
        }

        int edge = Neon(0f);
        r3.Line(pa - ra * k1, pb - rb * k1, edge);
        r3.Line(pa + ra * k1, pb + rb * k1, edge);
        if ((i & 3) < 2)
        {
          var lu = new V3(0, 0.02f, 0); const float lw = 0.16f;
          int lc = Preset == 2 ? Surface.Rgb(240, 220, 160) : Neon(0.5f, 0.8f);
          Quad(pa - ra * lw + lu, pa + ra * lw + lu, pb + rb * lw + lu, pb - rb * lw + lu, lc, 0, false, true);
        }
        if (i % 6 == 0 && (bio != Coast || tunnelHere))
        {
          int gc = Neon(0.66f, Preset == 2 ? 0.35f : 0.55f);
          r3.Line(pa - ra * 90 + down, pa - ra * k1 + down, gc);
          r3.Line(pa + ra * k1 + down, pa + ra * 90 + down, gc);
        }
        for (int g = 1; g <= 5 && (bio == City || tunnelHere); g++)
        {
          float off = k1 + g * 14;
          int gc = Neon(0.66f + g * 0.02f, Preset == 2 ? 0.3f : 0.45f);
          r3.Line(pa - ra * off + down, pb - rb * off + down, gc);
          r3.Line(pa + ra * off + down, pb + rb * off + down, gc);
        }

        // set pieces: tunnels, overpasses, sign gantries, roadside signs
        bool tunnel = InTunnel(i);
        if (tunnel) TunnelSegment(i, pa, pb, ra, rb);
        else if (bio == City && i % OverpassEvery == 90 && !NearTunnel(i)) Overpass(pa, ra, Fwd(a.Heading));
        else if (bio != Coast && i % 140 == 40 && !NearTunnel(i)) Gantry(pa, ra, Fwd(a.Heading));
        else if (i % 70 == 20 && !NearTunnel(i)) RoadSign(pa, ra, Fwd(a.Heading));

        if (!tunnelHere && bio == Vapor) VaporSegment(i, pa, ra, k1);
        if (!tunnelHere && bio == Coast) CoastSegment(i, pa, pb, ra, rb, k1);

        // roadside buildings, heights from the spectrum
        if (bio == City && i % 4 == 0 && !NearTunnel(i))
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
            long ahead = i - (long)(carS / Step);
            if (ahead < 90) Windows(c, ra, Fwd(a.Heading), w * 0.5f, d * 0.5f, h, sd, hsh, Clamp((90 - ahead) / 30f, 0, 1));
          }
      }
    }

    // ---------------- vaporwave: a wireframe landscape that rises and falls with the music ----------------
    static float Hash01(uint x) => (Hash(x) & 0xFFFF) / 65535f;

    float VaporHeight(long i, int k, int sd)
    {
      if (k == 0) return 0;
      float ramp = Math.Min(1f, k / 3f);                                       // flat by the road, hills further out
      float bas = 1.5f + 9f * Hash01((uint)(i / 2) * 31u + (uint)k * 7919u + (uint)(sd + 1) * 104729u);
      float v = Clamp(smooth[(int)((k * 5 + (i / 4) * 3 + (sd + 1) * 7) % bands.Length)], 0, 1.2f);
      return ramp * bas * (0.25f + 1.1f * v);
    }

    void VaporSegment(long i, V3 pa, V3 ra, float k1)
    {
      if ((i & 1) != 0) return;
      var nb = At(i + 2); V3 pc = W3(nb), rc = Right(nb.Heading);
      int fill = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(60, 24, 72) : Surface.Rgb(14, 4, 32);
      for (int sd = -1; sd <= 1; sd += 2)
        for (int k = 0; k < 7; k++)
        {
          float x0 = k1 + 4 + k * 13, x1 = x0 + 13;
          V3 a0 = pa + ra * (sd * x0) + Up * VaporHeight(i, k, sd), a1 = pa + ra * (sd * x1) + Up * VaporHeight(i, k + 1, sd);
          V3 b0 = pc + rc * (sd * x0) + Up * VaporHeight(i + 2, k, sd), b1 = pc + rc * (sd * x1) + Up * VaporHeight(i + 2, k + 1, sd);
          int oc = Neon(0.8f + 0.03f * k, 0.95f);
          Quad(a0, a1, b1, b0, fill, oc, false);
        }
      // palm trees along the verge, swaying on the beat
      if (i % 12 == 0)
      {
        int sd = (i / 12) % 2 == 0 ? -1 : 1;
        var f = (pc - pa).Norm();
        var foot = pa + ra * (sd * (k1 + 2.2f));
        float hgt = 7f + 2f * Hash01((uint)i * 13u);
        var lean = ra * (sd * 0.9f);
        var top = foot + Up * hgt + lean;
        int trunk = Preset == 1 ? 0 : Surface.Rgb(40, 14, 50), tl = Neon(0.9f, 0.9f);
        for (int seg = 0; seg < 4; seg++)                                         // curved trunk in four pieces
        {
          float t0 = seg / 4f, t1 = (seg + 1) / 4f;
          V3 c0 = foot + Up * (hgt * t0) + lean * (t0 * t0), c1 = foot + Up * (hgt * t1) + lean * (t1 * t1);
          float w0 = 0.32f - 0.12f * t0, w1 = 0.32f - 0.12f * t1;
          Quad(c0 - f * w0, c0 + f * w0, c1 + f * w1, c1 - f * w1, trunk, tl, false);
        }
        float droop = 1.3f + 0.8f * kick;
        int leaf = Preset == 1 ? 0 : Surface.Rgb(10, 60, 60), lc = Neon(0.45f, 1f);
        for (int l = 0; l < 7; l++)
        {
          double an = l * Math.PI * 2 / 7 + i;
          var dir = ra * (float)Math.Cos(an) + f * (float)Math.Sin(an);
          var side = V3.Cross(dir, Up).Norm() * 0.55f;
          V3 mid = top + dir * 2.0f + Up * 0.3f, tip = top + dir * 3.8f - Up * droop;
          Quad(top, mid + side, tip, mid - side, leaf, lc, false);
        }
      }
    }

    // ---------------- coast: cliff on one side, a drop to the sea on the other ----------------
    float Noise1(double x, uint seed)
    {
      long xi = (long)Math.Floor(x); float t = (float)(x - xi); t = t * t * (3 - 2 * t);
      float a = Hash01((uint)xi * 747796405u + seed), b = Hash01((uint)(xi + 1) * 747796405u + seed);
      return a + (b - a) * t;
    }

    void CoastSegment(long i, V3 pa, V3 pb, V3 ra, V3 rb, float k1)
    {
      int cs = CliffSide(i);
      bool outline = Preset == 1;
      // cliff: a rocky face rising from the verge, then the top running back inland
      float h0 = 16 + 22 * Noise1(i / 7.0, 11u), h1 = 16 + 22 * Noise1((i + 1) / 7.0, 11u);
      float j0 = 2.5f * Noise1(i / 2.0, 23u), j1 = 2.5f * Noise1((i + 1) / 2.0, 23u);
      float[] px = { k1 + 0.8f, k1 + 2.0f, k1 + 4.5f, k1 + 7.5f, 90 };
      float[] py = { 0, 0.35f, 0.7f, 1f, 1.15f };
      int rock = outline ? 0 : Preset == 2 ? Surface.Rgb(130, 85, 95) : Surface.Rgb(78, 58, 104);
      for (int k = 0; k + 1 < px.Length; k++)
      {
        float jo = k == 0 ? 0 : 1;
        V3 a0 = pa + ra * (cs * (px[k] + j0 * jo)) + Up * (h0 * py[k]), a1 = pa + ra * (cs * (px[k + 1] + j0)) + Up * (h0 * py[k + 1]);
        V3 b0 = pb + rb * (cs * (px[k] + j1 * jo)) + Up * (h1 * py[k]), b1 = pb + rb * (cs * (px[k + 1] + j1)) + Up * (h1 * py[k + 1]);
        int oc = outline || (i % 4 == 0 && k < 3) ? Neon(0.75f + 0.05f * k, 0.45f) : 0;   // strata lines
        Quad(a0, a1, b1, b0, Surface.Scale(rock, 220 + 12 * k), oc, true);
      }
      r3.Line(pa + ra * (cs * (px[3] + j0)) + Up * h0, pb + rb * (cs * (px[3] + j1)) + Up * h1, Neon(0.08f, 0.8f));   // cliff top edge

      // sea side: a guard rail, the drop, and the water
      int ss = -cs;
      float yA = pa.Y, yB = pb.Y;
      V3 ea = pa + ra * (ss * k1), eb = pb + rb * (ss * k1);
      V3 da = pa + ra * (ss * (k1 + 4)), db = pb + rb * (ss * (k1 + 4));
      da = new V3(da.X, SeaY, da.Z); db = new V3(db.X, SeaY, db.Z);
      Quad(ea, da, db, eb, Surface.Scale(rock, 200), 0, true);
      int water = outline ? 0 : Preset == 2 ? Surface.Rgb(100, 60, 100) : Surface.Rgb(16, 24, 78);
      V3 fa = pa + ra * (ss * 400), fb = pb + rb * (ss * 400);
      fa = new V3(fa.X, SeaY, fa.Z); fb = new V3(fb.X, SeaY, fb.Z);
      r3.WriteTag = 1; Quad(da, fa, fb, db, water, 0, false); r3.WriteTag = 0;
      // waves: lines across the water that swell with the music
      if (i % 2 == 0)
      {
        int bi = (int)((i / 2) % bands.Length);
        float v = Clamp(smooth[bi], 0, 1);
        int wc = Preset == 2 ? Surface.Scale(Surface.Rgb(255, 190, 140), (int)(60 + 180 * v)) : Neon(0.5f + 0.1f * v, 0.25f + 0.75f * v);
        float off = (float)((i * 7) % 11);
        V3 w0 = da + ra * (ss * (2 + off)) + Up * 0.05f, w1 = da + ra * (ss * (14 + off + 30 * v)) + Up * 0.05f;
        r3.Line(w0, w1, wc);
        V3 w2 = da + ra * (ss * (40 + off * 3)) + Up * 0.05f, w3 = da + ra * (ss * (60 + off * 3 + 40 * v)) + Up * 0.05f;
        r3.Line(w2, w3, Surface.Scale(wc, 170));
      }
      // marker posts along the edge, well spaced
      var rail = Up * 0.9f;
      if (i % 12 == 0) Quad(ea + ra * (ss * 0.25f), ea + ra * (ss * 0.35f), ea + ra * (ss * 0.35f) + rail, ea + ra * (ss * 0.25f) + rail, outline ? 0 : Surface.Rgb(160, 160, 170), outline ? Neon(0.02f) : 0, false);
    }

    // Lit windows, floor by floor like the LED segments of an EQ meter: green at street level, through
    // yellow, to red at the top, so as a building grows with its band it reads as an EQ bar.
    void Windows(V3 c, V3 r, V3 f, float hw, float hd, float h, int sd, uint hsh, float near)
    {
      const float Floor = 1.5f, Gap = 1.25f;
      if (near <= 0.01f) return;
      near = near * near * (3 - 2 * near);
      int wall = Preset == 2 ? Surface.Rgb(70, 35, 70) : Surface.Rgb(22, 12, 48);
      if (Preset == 1) wall = 0;
      // the face towards the road, and the face towards the camera (back along the road)
      for (int face = 0; face < 2; face++)
      {
        V3 o, u, n; float len;
        if (face == 0) { float x = -sd * hw; o = c + r * x - f * hd; u = f; len = 2 * hd; n = r * (-sd); }
        else { o = c - r * hw - f * hd; u = r; len = 2 * hw; n = f * -1; }
        o = o + n * 0.04f;
        int cols = Math.Max(1, (int)((len - 0.5f) / Gap));
        float start = (len - cols * Gap) * 0.5f + 0.25f;
        float hTop = h - 0.4f;
        for (int k = 0; ; k++)
        {
          float y0 = 0.8f + k * Floor, y1 = y0 + Floor * 0.55f;
          if (y0 > hTop - 0.05f) break;
          // a floor brightens gradually as the building grows past it (smoothstep over ~2.5 floors)
          float fade = Clamp((hTop - y0) / (Floor * 2.5f), 0, 1);
          fade = fade * fade * (3 - 2 * fade) * near;
          if (fade < 0.02f) continue;
          y1 = Math.Min(y1, hTop);
          if (y1 - y0 < 0.05f) continue;
          float t = Clamp(y0 / 24f, 0, 1);
          int col;
          if (Preset == 1) col = Neon(0.33f - 0.33f * t, 0.9f);
          else col = t < 0.5f ? Surface.Lerp(Surface.Rgb(40, 255, 110), Surface.Rgb(255, 225, 40), (int)(t * 2 * 256))
                               : Surface.Lerp(Surface.Rgb(255, 225, 40), Surface.Rgb(255, 40, 50), (int)((t - 0.5f) * 2 * 256));
          // the floors nearest the roof glow brighter, blending smoothly as the roof moves
          float peak = Clamp(1 - (hTop - y1) / (Floor * 1.5f), 0, 1);
          col = Surface.Lerp(Surface.Scale(col, 200), Surface.AddSat(col, Surface.Rgb(70, 70, 70)), (int)(peak * 256));
          col = Surface.Lerp(wall, col, (int)(fade * 256));
          for (int j = 0; j < cols; j++)
          {
            if (((hsh >> ((k * 3 + j + face * 7) & 31)) & 7) == 0) continue;   // a few dark windows
            float u0 = start + j * Gap, u1 = u0 + Gap * 0.6f;
            V3 a0 = o + u * u0 + new V3(0, y0, 0), a1 = o + u * u1 + new V3(0, y0, 0);
            Quad(a0, a1, a1 + new V3(0, y1 - y0, 0), a0 + new V3(0, y1 - y0, 0), col, 0, false, true);
          }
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

    // ---------------- the car model (Hot Wheels MS-T Suzuka, by maregajavier, CC-BY 4.0) ----------------
    static Model3D carModel; static bool carTried;
    public static bool FlipCar;                       // which end is the nose (set once the model is checked)
    float carHalfW = 0.8f, carRearZ = -2.1f, carRearAxle = -1.3f;

    static Model3D CarModel()
    {
      if (carTried) return carModel;
      carTried = true;
      try
      {
        using (var st = typeof(NightDrive).Assembly.GetManifestResourceStream("RetroVis.car.glb"))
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
      for (int i = 0; i < m.Tris.Count; i++)
      {
        var t = m.Tris[i]; var c = (t.A + t.B + t.C) * (1f / 3);
        wheelOf[i] = -1;
        var n = V3.Cross(t.B - t.A, t.C - t.A).Norm();
        rearFace[i] = t.Mat != wheelMat && Math.Abs(n.Z) > 0.6f && c.Z < m.Min.Z * 0.8f;
      }
      // Split the model into connected pieces (triangles sharing a corner, same material). In each
      // corner of the car the biggest piece of tyre material is the tyre; arch liners that share its
      // material stay with the body. Every other piece (spokes, hub, rim barrel) lying inside a tyre's
      // outline belongs to that wheel.
      var comp = Components(m);
      int nComp = 0; foreach (int c in comp) nComp = Math.Max(nComp, c + 1);
      var cnt = new int[nComp]; var clo = new V3[nComp]; var chi = new V3[nComp]; var cmat = new int[nComp];
      for (int k = 0; k < nComp; k++) { clo[k] = new V3(99, 99, 99); chi[k] = new V3(-99, -99, -99); }
      for (int i = 0; i < m.Tris.Count; i++)
      {
        int k = comp[i]; cnt[k]++; cmat[k] = m.Tris[i].Mat;
        foreach (var p in new[] { m.Tris[i].A, m.Tris[i].B, m.Tris[i].C })
        { clo[k] = new V3(Math.Min(clo[k].X, p.X), Math.Min(clo[k].Y, p.Y), Math.Min(clo[k].Z, p.Z)); chi[k] = new V3(Math.Max(chi[k].X, p.X), Math.Max(chi[k].Y, p.Y), Math.Max(chi[k].Z, p.Z)); }
      }
      var tyre = new int[] { -1, -1, -1, -1 };
      for (int k = 0; k < nComp; k++)
      {
        if (cmat[k] != wheelMat || cnt[k] < 8) continue;
        var c = (clo[k] + chi[k]) * 0.5f;
        if (c.Y > m.Max.Y * 0.5f) continue;
        int w = (c.X < 0 ? 0 : 1) + (c.Z < 0 ? 0 : 2);                     // 0,1 rear  2,3 front
        if (tyre[w] < 0 || cnt[k] > cnt[tyre[w]]) tyre[w] = k;
      }
      for (int w = 0; w < 4; w++)
      {
        if (tyre[w] < 0) continue;
        V3 tl = clo[tyre[w]], th = chi[tyre[w]];
        for (int k = 0; k < nComp; k++)
        {
          bool inside = k == tyre[w] || (cmat[k] != wheelMat && clo[k].X >= tl.X - 0.03f && chi[k].X <= th.X + 0.03f && clo[k].Y >= tl.Y - 0.03f && chi[k].Y <= th.Y + 0.03f && clo[k].Z >= tl.Z - 0.03f && chi[k].Z <= th.Z + 0.03f);
          if (!inside) continue;
          for (int i = 0; i < m.Tris.Count; i++) if (comp[i] == k) { wheelOf[i] = w; rearFace[i] = false; if (k != tyre[w]) RimTris++; }
        }
      }
      FindLightsAndExhaust(m);
      // Some models ship with the front wheels already turned (the Charger: ~20°): straighten those.
      // Rear wheels are always left as they are.
      for (int pass = 0; pass < 2; pass++) for (int w = 2; w < 4; w++) StraightenWheel(m, w);
      for (int w = 0; w < 4; w++)
      {
        var lo = new V3(99, 99, 99); var hi = new V3(-99, -99, -99);
        for (int i = 0; i < m.Tris.Count; i++)
          if (wheelOf[i] == w && m.Tris[i].Mat == wheelMat)
            foreach (var p in new[] { m.Tris[i].A, m.Tris[i].B, m.Tris[i].C })
            { lo = new V3(Math.Min(lo.X, p.X), Math.Min(lo.Y, p.Y), Math.Min(lo.Z, p.Z)); hi = new V3(Math.Max(hi.X, p.X), Math.Max(hi.Y, p.Y), Math.Max(hi.Z, p.Z)); }
        if (lo.X > hi.X) { wheelCenter[w] = new V3(0, 0.3f, 0); wheelRadius[w] = 0.3f; wheelEll[w] = 1; continue; }
        wheelCenter[w] = (lo + hi) * 0.5f;
        wheelRadius[w] = (hi.Y - lo.Y) * 0.5f;
        wheelFront[w] = w >= 2;
        // this toy-car model has oval wheels (longer than tall): squeeze each wheel, tyre and rim, into a
        // circle as tall as the tyre so it rolls round
        float e = (hi.Z - lo.Z) / Math.Max(1e-3f, hi.Y - lo.Y);
        if (e > 1.03f)
        {
          float cz = wheelCenter[w].Z, k = 1f / e;
          V3 Sq(V3 p) => new V3(p.X, p.Y, cz + (p.Z - cz) * k);
          for (int i = 0; i < m.Tris.Count; i++)
            if (wheelOf[i] == w) { var t = m.Tris[i]; t.A = Sq(t.A); t.B = Sq(t.B); t.C = Sq(t.C); m.Tris[i] = t; }
          Rounded++;
        }
        wheelEll[w] = 1;
      }
      // The model's low-profile tyres leave almost no sidewall (the rim reaches ~85% of the tyre radius),
      // so it looks like it rolls on its rims. Keep the rims as they are and make the tyres taller instead
      // (sidewall about a third of the radius), raising the whole car so they still sit on the road.
      var rimR = new float[4]; float lift = 0;
      for (int w = 0; w < 4; w++)
      {
        var wc = wheelCenter[w];
        for (int i = 0; i < m.Tris.Count; i++)
          if (wheelOf[i] == w && m.Tris[i].Mat != wheelMat)
            foreach (var p in new[] { m.Tris[i].A, m.Tris[i].B, m.Tris[i].C })
              rimR[w] = Math.Max(rimR[w], (float)Math.Sqrt((p.Y - wc.Y) * (p.Y - wc.Y) + (p.Z - wc.Z) * (p.Z - wc.Z)));
        if (rimR[w] > wheelRadius[w] * 0.72f && rimR[w] < wheelRadius[w]) lift = Math.Max(lift, rimR[w] / 0.72f - wheelRadius[w]);
      }
      if (lift > 0)
      {
        for (int w = 0; w < 4; w++)
        {
          var wc = wheelCenter[w]; float R = wheelRadius[w], newR = wc.Y + lift, rr = rimR[w];
          if (rr <= 0 || rr >= R) continue;
          float lim = rr + (R - rr) * 0.3f, k = (newR - rr) / (R - rr);
          V3 Grow(V3 p)
          {
            float dy = p.Y - wc.Y, dz = p.Z - wc.Z, r = (float)Math.Sqrt(dy * dy + dz * dz);
            if (r <= lim) return p;
            float s2 = (rr + (r - rr) * k) / r; return new V3(p.X, wc.Y + dy * s2, wc.Z + dz * s2);
          }
          for (int i = 0; i < m.Tris.Count; i++)
            if (wheelOf[i] == w && m.Tris[i].Mat == wheelMat) { var t = m.Tris[i]; t.A = Grow(t.A); t.B = Grow(t.B); t.C = Grow(t.C); m.Tris[i] = t; }
          wheelRadius[w] = newR; Sidewalls++;
        }
        var up = new V3(0, lift, 0);
        for (int i = 0; i < m.Tris.Count; i++) { var t = m.Tris[i]; t.A = t.A + up; t.B = t.B + up; t.C = t.C + up; m.Tris[i] = t; }
        for (int w = 0; w < 4; w++) wheelCenter[w] = wheelCenter[w] + up;
        for (int k2 = 0; k2 < 2; k2++) { TailPos[k2] = TailPos[k2] + up; ExhaustPos[k2] = ExhaustPos[k2] + up; }
        m.Bounds();
      }
      // glass: any other textured material that isn't the body (most triangles) or the tyres
      int body = -1, most = -1;
      for (int i = 0; i < m.Materials.Count; i++) { int n = m.Tris.FindAll(t => t.Mat == i).Count; if (n > most) { most = n; body = i; } }
      GlassMat = -1;
      for (int i = 0; i < m.Materials.Count; i++) if (i != body && i != wheelMat && m.Materials[i].Tex != null && m.Tris.Exists(t => t.Mat == i)) GlassMat = i;
    }
    static int GlassMat = -1;
    static readonly float[] wheelEll = { 1, 1, 1, 1 };

    // Connected pieces: triangles that share a corner position and a material.
    static int[] Components(Model3D m)
    {
      int n = m.Tris.Count; var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
      int Find(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
      var first = new Dictionary<(int, int, int, int), int>();
      for (int i = 0; i < n; i++)
        foreach (var p in new[] { m.Tris[i].A, m.Tris[i].B, m.Tris[i].C })
        {
          var key = (m.Tris[i].Mat, (int)Math.Round(p.X * 2000), (int)Math.Round(p.Y * 2000), (int)Math.Round(p.Z * 2000));
          if (first.TryGetValue(key, out int j)) par[Find(i)] = Find(j); else first[key] = i;
        }
      var id = new Dictionary<int, int>(); var r = new int[n];
      for (int i = 0; i < n; i++) { int root = Find(i); if (!id.TryGetValue(root, out int k)) id[root] = k = id.Count; r[i] = k; }
      return r;
    }

    // Tail lights: rear-facing triangles whose texture is red there. Exhaust: the dark diffuser low
    // down at the back; the turbo flames come out of its two channels.
    public static V3[] TailPos = { new V3(-0.6f, 0.55f, -2.1f), new V3(0.6f, 0.55f, -2.1f) };
    public static V3[] ExhaustPos = { new V3(-0.25f, 0.2f, -2.1f), new V3(0.25f, 0.2f, -2.1f) };
    public static int TailTris, ExhaustTris;

    static int Texel(Model3D m, Model3D.Tri t)
    {
      var tex = m.Materials[t.Mat].Tex;
      if (tex == null) return m.Materials[t.Mat].Color;
      float u = (t.Au + t.Bu + t.Cu) / 3, v = (t.Av + t.Bv + t.Cv) / 3;
      int x = (int)((u - Math.Floor(u)) * tex.W) % tex.W, y = (int)((v - Math.Floor(v)) * tex.H) % tex.H;
      return tex.Px[y * tex.W + x];
    }

    static void FindLightsAndExhaust(Model3D m)
    {
      float len = m.Max.Z - m.Min.Z;
      var tail = new V3[2]; var tn = new int[2];
      float exLo = 99, exHi = -99, exYLo = 99, exYHi = -99, exZ = 99;
      for (int i = 0; i < m.Tris.Count; i++)
      {
        if (wheelOf[i] >= 0) continue;
        var t = m.Tris[i]; var c = (t.A + t.B + t.C) * (1f / 3);
        int col = Texel(m, t), r = (col >> 16) & 255, g = (col >> 8) & 255, b = col & 255;
        if (rearFace[i] && r > 90 && r > g * 2.2f && r > b * 2f)
        { int sd = c.X < 0 ? 0 : 1; tail[sd] = tail[sd] + c; tn[sd]++; TailTris++; }
        if (c.Z < m.Min.Z + len * 0.12f && c.Y < m.Max.Y * 0.4f && Math.Abs(c.X) < m.Max.X * 0.6f && r + g + b < 60)
        {
          exLo = Math.Min(exLo, c.X); exHi = Math.Max(exHi, c.X);
          exYLo = Math.Min(exYLo, c.Y); exYHi = Math.Max(exYHi, c.Y);
          exZ = Math.Min(exZ, Math.Min(t.A.Z, Math.Min(t.B.Z, t.C.Z)));
          ExhaustTris++;
        }
      }
      if (tn[0] > 0 && tn[1] > 0) for (int sd = 0; sd < 2; sd++) TailPos[sd] = tail[sd] * (1f / tn[sd]);
      if (ExhaustTris >= 4)
      {
        float mid = (exLo + exHi) * 0.5f, half = (exHi - exLo) * 0.5f, y = (exYLo + exYHi) * 0.5f;
        ExhaustPos[0] = new V3(mid - half * 0.45f, y, exZ);
        ExhaustPos[1] = new V3(mid + half * 0.45f, y, exZ);
      }
    }
    public static string LightInfo() => $"tail tris {TailTris}: L ({TailPos[0].X:F2},{TailPos[0].Y:F2},{TailPos[0].Z:F2}) R ({TailPos[1].X:F2},{TailPos[1].Y:F2},{TailPos[1].Z:F2}); exhaust tris {ExhaustTris}: ({ExhaustPos[0].X:F2},{ExhaustPos[0].Y:F2},{ExhaustPos[0].Z:F2}) / ({ExhaustPos[1].X:F2},{ExhaustPos[1].Y:F2},{ExhaustPos[1].Z:F2})";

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
    public static int Straightened, Rounded, Sidewalls;
    static int WheelMat = -1;
    public static int RimTris;
    public static bool DebugTurbo = Environment.GetEnvironmentVariable("ND_TURBO") == "1";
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
      for (int w = 0; w < 4; w++) sb.Append($"wheel {w}: centre ({wheelCenter[w].X:F3},{wheelCenter[w].Y:F3},{wheelCenter[w].Z:F3}) r {wheelRadius[w]:F3} oval {wheelEll[w]:F2}\n");
      return sb.ToString();
    }

    float wheelSpin, steer, lastBass = 1;

    // Wheel vertex: spin about the axle (X), then steer (front wheels) about the vertical.
    V3 WheelPoint(V3 p, int w, bool spin = true)
    {
      var c = wheelCenter[w];
      float y = p.Y - c.Y, z = p.Z - c.Z, x = p.X - c.X;
      float y2 = y, z2 = z;
      if (spin)
      {
        // rotate in the wheel's own (possibly oval) shape, so the rim stays inside the tyre
        float e = wheelEll[w], zc = z / e;
        float cs = (float)Math.Cos(wheelSpin), sn = (float)Math.Sin(wheelSpin);
        y2 = y * cs - zc * sn; z2 = (y * sn + zc * cs) * e;
      }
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
      // in a tunnel the car goes dark between lamps and catches warm light as it passes under each one
      bool inTunnel = Preset != 1 && InTunnel((long)(carS / Step));
      float lamp = inTunnel ? LampOnCar() : 0, tunnelShade = inTunnel ? 0.5f + 0.5f * lamp : 1f;
      int lampCol = Surface.Scale(CeilingLampColor(), 170);
      for (int ti = 0; ti < m.Tris.Count; ti++)
      {
        var t = m.Tris[ti];
        r3.ModelTint = 0;
        int w = wheelOf != null ? wheelOf[ti] : -1;
        V3 pa = t.A, pb = t.B, pc = t.C;
        if (w >= 0)
        {
          bool spin = t.Mat != WheelMat || wheelEll[w] < 1.05f;                   // a plain oval tyre only steers
          pa = WheelPoint(pa, w, spin); pb = WheelPoint(pb, w, spin); pc = WheelPoint(pc, w, spin);
        }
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
        r3.ModelTint = inTunnel ? Surface.Scale(lampCol, (int)(256 * 1.4f * lamp * (0.3f + 0.7f * Math.Max(0, n.Y)))) : 0;
        if (t.Mat == GlassMat && w < 0) { r3.ModelTri(a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, GlassColor(a, b, c, n, t, false), 256, false); continue; }
        if (w >= 0 && t.Mat != WheelMat) { r3.ModelTri(a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, GlassColor(a, b, c, n, t, true), 256, false); continue; }   // chrome rims
        int shade = (int)(256 * tunnelShade * (0.6f + 0.25f * Math.Abs(V3.Dot(n, ModelLight))));   // matte body: little highlight
        if (mat.Tex != null) r3.ModelTri(a, b, c, t.Au, t.Av, t.Bu, t.Bv, t.Cu, t.Cv, mat.Tex.Px, mat.Tex.W, mat.Tex.H, 0, shade, false, tail ? glowRed : 0);
        else r3.ModelTri(a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, mat.Color, shade, false);
      }
      r3.ModelTint = 0;
      leanBody = true;
      // halos around the tail lights (hidden when something is in front of them)
      if (Preset != 1)
        foreach (var tp in TailPos)
          if (r3.ProjectVisible(L(tp.X, tp.Y, tp.Z - 0.08f), out float hx, out float hy))
          {
            r3.Project(L(tp.X, tp.Y, tp.Z - 0.08f), out _, out _, out float hz);
            float px = Math.Max(1f, r3.F / Math.Max(0.5f, hz));                     // pixels per metre there
            float pulse = 0.85f + 0.3f * (glowRed - 230) / 180f;
            r3Surface.Glow(hx, hy, px * 0.35f * pulse, Surface.Rgb(170, 14, 30));   // wide soft halo
            r3Surface.Glow(hx, hy, px * 0.12f, Surface.Rgb(255, 150, 160));         // hot centre
            for (int k = 1; k <= 6; k++)                                            // horizontal flare streak
            {
              float off = k * px * 0.11f; int fc = Surface.Scale(Surface.Rgb(200, 30, 50), 150 - k * 22);
              r3Surface.Glow(hx - off, hy, px * 0.06f, fc); r3Surface.Glow(hx + off, hy, px * 0.06f, fc);
            }
          }
    }

    // Windows reflect the sky (faceted, PS1 style), glint where they catch the light, and a bright
    // sheen sweeps across them as the car passes street lights.
    int GlassColor(V3 a, V3 b, V3 c, V3 n, Model3D.Tri t, bool chrome)
    {
      var mid = (a + b + c) * (1f / 3);
      var v = (mid - camPosW).Norm();
      if (V3.Dot(n, v) > 0) n = n * -1;
      var rd = v - n * (2 * V3.Dot(v, n));
      int skyLo, skyHi;
      switch (Preset)
      {
        case 2: skyLo = Surface.Rgb(250, 140, 80); skyHi = Surface.Rgb(60, 30, 90); break;
        default: skyLo = Surface.Rgb(120, 40, 150); skyHi = Surface.Rgb(14, 10, 40); break;
      }
      int refl = rd.Y > 0 ? Surface.Lerp(skyLo, skyHi, (int)(Math.Min(1f, rd.Y * 1.6f) * 256)) : Surface.Scale(RoadColor, 200);
      refl = Surface.AddSat(refl, Surface.Scale(Neon(0.5f), 40));                   // city neon in the glass
      int col = chrome ? Surface.AddSat(Surface.Rgb(70, 74, 84), Surface.Scale(refl, 230))   // polished metal: bright base, strong mirror
                       : Surface.AddSat(Surface.Rgb(6, 8, 16), Surface.Scale(refl, 190));
      float glint = Math.Max(0, V3.Dot(rd, ModelLight)); glint = glint * glint; glint *= glint; glint *= glint;   // ^8
      float lz = (t.A.Z + t.B.Z + t.C.Z) / 3;
      float sweep = (float)Math.Sin(carS * 0.35 + lz * 2.2); sweep = Math.Max(0, sweep); sweep *= sweep; sweep *= sweep; sweep *= sweep;
      if (chrome) sweep = 0;
      int g = (int)(255 * Math.Min(1f, glint * (chrome ? 1.2f : 0.9f) + sweep * 0.55f));
      return Surface.AddSat(col, Surface.Rgb(g, g, Math.Min(255, g + 20)));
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

    // Areas: each tunnel leads somewhere new (the switch happens out of sight, halfway through it).
    const int City = 0, Vapor = 1, Coast = 2;
    readonly Dictionary<long, int> biomeOf = new Dictionary<long, int>();
    readonly Random areaRnd = new Random();
    static readonly int forcedArea = int.TryParse(Environment.GetEnvironmentVariable("ND_AREA"), out int fa) ? fa : -1;
    static long Zone(long i) => (i + TunnelEvery - TunnelStart - TunnelLen / 2) / TunnelEvery;
    int Biome(long i) => BiomeOfZone(Zone(i));
    int BiomeOfZone(long z)
    {
      if (z <= 0) return City;
      if (forcedArea >= 0) return forcedArea;                              // test hook: ND_AREA=0/1/2
      if (biomeOf.TryGetValue(z, out int b)) return b;
      int prev = BiomeOfZone(z - 1);
      b = areaRnd.Next(3);                                              // any area, the same one included
      if (biomeOf.Count > 64) { var keep = biomeOf.ContainsKey(z - 1) ? prev : -1; biomeOf.Clear(); if (keep >= 0) biomeOf[z - 1] = keep; }
      biomeOf[z] = b;
      return b;
    }
    readonly Dictionary<long, int> cliffOf = new Dictionary<long, int>();
    int CliffSide(long i)                                                      // the sea is on the other side
    {
      long z = Zone(i);
      if (!cliffOf.TryGetValue(z, out int c)) { if (cliffOf.Count > 64) cliffOf.Clear(); c = cliffOf[z] = areaRnd.Next(2) == 0 ? -1 : 1; }
      return c;
    }
    const float SeaY = -9f;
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

    const int LampEvery = 6;                              // a ceiling light every 12 m
    struct LampPool { public V3 At, Fw, Rt; public float Wx, H; }
    readonly List<LampPool> lampPools = new List<LampPool>();
    int CeilingLampColor()
    {
      float v = 0.4f + 0.6f * Clamp(smooth[8] * 1.3f, 0, 1);
      return Preset == 2 ? Surface.Scale(Surface.Rgb(255, 230, 180), (int)(256 * v)) : Neon(0.1f, v);
    }

    void DrawLampPools()
    {
      int c = Surface.Scale(CeilingLampColor(), 150);
      foreach (var p in lampPools)
      {
        // a pool on the road straight below, and a softer one high on each wall
        var floor = p.At - Up * (p.H - 0.06f);
        r3.LightFan(floor, p.Fw, p.Rt, 3.0f, 5.6f, c);
        for (int sd = -1; sd <= 1; sd += 2)
          r3.LightFan(p.At + p.Rt * (sd * (p.Wx - 0.03f)) - Up * (p.H * 0.42f), p.Fw, Up, 2.6f, 2.4f, Surface.Scale(c, 150));
      }
      lampPools.Clear();
    }

    // How lit the car is by the nearest ceiling light (0 outside tunnels).
    float LampOnCar()
    {
      double seg = carS / Step;
      if (!InTunnel((long)seg)) return 0;
      double ph = (seg - 0.25) % LampEvery; if (ph < 0) ph += LampEvery;
      double d = Math.Min(ph, LampEvery - ph) * Step;                                  // metres to the nearest light
      float k = Clamp(1 - (float)d / 3.6f, 0, 1);
      return k * k * (3 - 2 * k);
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
      // ceiling lights pulse with the mids; each one throws a pool of its own colour on the road
      // and walls below, so driving through gives the on/off strobe of a real tunnel
      if (i % LampEvery == 0)
      {
        V3 m0 = pa + Up * (h - 0.03f), m1 = pa + (pb - pa) * 0.5f + Up * (h - 0.03f);
        int lc = CeilingLampColor();
        Quad(m0 - ra * 1.6f, m0 + ra * 1.6f, m1 + ra * 1.6f, m1 - ra * 1.6f, lc, 0, false, true);
        if (Preset != 1) lampPools.Add(new LampPool { At = (m0 + m1) * 0.5f, Fw = (pb - pa).Norm(), Rt = ra, Wx = wx, H = h });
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
          // portal: a big half-circle concrete arch around the opening, running back over the tunnel
          var fwd = (pb - pa).Norm();
          bool entry = m == TunnelStart;
          V3 f = fwd * (entry ? -0.4f : 0.4f), inward = fwd * (entry ? 1f : -1f);
          const int N = 16; float Ro = wx + 5.5f, depthIn = 10f;
          V3[] prof = { pa - ra * wx, pa - ra * wx + Up * wallTop, pa - ra * (wx - arch) + Up * h, pa + ra * (wx - arch) + Up * h, pa + ra * wx + Up * wallTop, pa + ra * wx };
          float[] cum = new float[prof.Length];
          for (int k = 1; k < prof.Length; k++) cum[k] = cum[k - 1] + (prof[k] - prof[k - 1]).Length();
          V3 Inner(float t)
          {
            float d = t * cum[cum.Length - 1]; int k = 1;
            while (k < cum.Length - 1 && cum[k] < d) k++;
            float u = (d - cum[k - 1]) / Math.Max(1e-4f, cum[k] - cum[k - 1]);
            return prof[k - 1] + (prof[k] - prof[k - 1]) * u;
          }
          V3 Outer(float t) { double th = Math.PI * (1 - t); return pa + ra * (Ro * (float)Math.Cos(th)) + Up * (Ro * (float)Math.Sin(th)); }
          int face = Preset == 1 ? 0 : Surface.AddSat(Concrete, Surface.Rgb(20, 16, 28)), shell = Surface.Scale(Concrete, 215);
          for (int k = 0; k < N; k++)
          {
            float u0 = k / (float)N, u1 = (k + 1) / (float)N;
            V3 i0 = Inner(u0) + f, i1 = Inner(u1) + f, o0 = Outer(u0) + f, o1 = Outer(u1) + f;
            Quad(i0, i1, o1, o0, face, 0, true);                                    // the arch face
            Quad(o0, o1, o1 + inward * depthIn, o0 + inward * depthIn, shell, 0, true);   // its top, back over the tunnel
            r3.Line(o0, o1, rc);
            r3.Line(i0, i1, Surface.Scale(rc, 180));
            if (k % 4 == 0) r3.Line(o0, o0 + inward * depthIn, Surface.Scale(rc, 140));
          }
          // a raised keystone band around the rim
          for (int k = 0; k < N; k++)
          {
            float u0 = k / (float)N, u1 = (k + 1) / (float)N;
            V3 a0 = Outer(u0) + f, a1 = Outer(u1) + f;
            V3 b0 = pa + (a0 - pa - f) * 0.9f + f - fwd * (entry ? 0.35f : -0.35f), b1 = pa + (a1 - pa - f) * 0.9f + f - fwd * (entry ? 0.35f : -0.35f);
            r3.Line(b0, b1, Surface.Scale(rc, 200));
          }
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

    // ---------------- blimps: drift high over the city with the song's time on an LED screen ----------------
    sealed class Blimp { public double X, Z; public float Y, Heading, Age; }
    readonly List<Blimp> blimps = new List<Blimp>();
    float blimpTimer = 1f;
    Sign ledSign; int ledSecond = -1, ledDur = -1;

    void UpdateBlimps(float dt)
    {
      blimpTimer -= dt;
      if (blimpTimer <= 0 && blimps.Count < 2)
      {
        blimpTimer = 14f + (float)rnd.NextDouble() * 10f;
        double at = carS + 330 + rnd.NextDouble() * 80;
        Pose(at, out V3 p, out float hd);
        float side = rnd.Next(2) == 0 ? -1 : 1;
        var bp = p + Right(hd) * (side * (55 + (float)rnd.NextDouble() * 30));
        blimps.Add(new Blimp { X = bp.X + originX, Z = bp.Z + originZ, Y = p.Y + 58 + (float)rnd.NextDouble() * 10, Heading = hd + (float)Math.PI * 0.5f });
      }
      for (int i = blimps.Count - 1; i >= 0; i--)
      {
        var b = blimps[i]; b.Age += dt;
        // turn broadside to the camera so the screen faces it (either flank will do: pick the nearer turn)
        var toCam = new V3((float)(b.X - originX) - camPosW.X, 0, (float)(b.Z - originZ) - camPosW.Z);
        float want = (float)Math.Atan2(toCam.X, toCam.Z) + (float)Math.PI * 0.5f;
        float diff = Wrap(want - b.Heading);
        if (diff > Math.PI * 0.5) diff -= (float)Math.PI; else if (diff < -Math.PI * 0.5) diff += (float)Math.PI;
        b.Heading += diff * Math.Min(1f, dt * (b.Age < 0.1f ? 100f : 1.5f));
        b.X += Math.Sin(b.Heading) * 2 * dt; b.Z += Math.Cos(b.Heading) * 2 * dt;      // slow drift
        var rel = new V3((float)(b.X - originX) - carP.X, 0, (float)(b.Z - originZ) - carP.Z);
        if (b.Age > 4 && V3.Dot(rel, carF) < -40) blimps.RemoveAt(i);
      }
      // the screen: elapsed / total for the current song
      int pos = TrackInfo.Position / 1000, dur = TrackInfo.Duration / 1000;
      if (ledSign == null || pos != ledSecond) { ledSecond = pos; ledDur = dur; ledSign = MakeLed(pos, dur); }
    }

    static string Clock(int sec) => sec < 0 ? "0:00" : sec >= 3600 ? $"{sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}" : $"{sec / 60}:{sec % 60:00}";

    static Sign MakeLed(int pos, int dur)
    {
      const int w = 256, h = 96;
      using (var bmp = new System.Drawing.Bitmap(w, h))
      using (var g = System.Drawing.Graphics.FromImage(bmp))
      {
        g.Clear(System.Drawing.Color.FromArgb(255, 8, 6, 14));
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        string t = Clock(pos);
        using (var f = new System.Drawing.Font("Consolas", 84, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
        using (var br = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 255, 170, 40)))
        {
          var sz = g.MeasureString(t, f);
          g.DrawString(t, f, br, (w - sz.Width) / 2, (h - sz.Height) / 2 + 2);
        }
        // LED dot grid look
        using (var grid = new System.Drawing.Pen(System.Drawing.Color.FromArgb(120, 0, 0, 0)))
        {
          for (int x = 0; x < w; x += 3) g.DrawLine(grid, x, 0, x, h);
          for (int y = 0; y < h; y += 3) g.DrawLine(grid, 0, y, w, y);
        }
        var s = new Sign { W = w, H = h, Px = new int[w * h] };
        var d = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, s.Px, y * w, w);
        bmp.UnlockBits(d);
        return s;
      }
    }

    void DrawBlimps()
    {
      // big and bright: they show through the haze from much further away than the street
      float fs = r3.FogStart, fe = r3.FogEnd; r3.FogStart = ViewDist * 0.8f; r3.FogEnd = ViewDist * 2.5f;
      float bs = ViewDist * 0.8f, be = ViewDist * 2.5f;
      try { foreach (var b in blimps) { r3.FogStart = bs; r3.FogEnd = be; DrawBlimp(b); } } finally { r3.FogStart = fs; r3.FogEnd = fe; }
    }

    void DrawBlimp(Blimp b)
    {
      {
        var c = new V3((float)(b.X - originX), b.Y + (float)Math.Sin(b.Age * 0.6) * 0.6f, (float)(b.Z - originZ));
        var f = Fwd(b.Heading); var r = Right(b.Heading); var up = new V3(0, 1, 0);
        const float Len = 30f, Rad = 8f; const int Rings = 9, Segs = 12;
        int hull = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(190, 170, 175) : Surface.Rgb(120, 124, 150);
        // fade in out of the haze over the first few seconds: push the fog in so it starts fully hidden
        float appear = Clamp(b.Age / 5f, 0, 1); appear = appear * appear * (3 - 2 * appear);
        float dist = (c - camPosW).Length();
        float fs0 = r3.FogStart, fe0 = r3.FogEnd;
        float kNormal = Clamp((dist - fs0) / (fe0 - fs0), 0, 1);
        if (1 - appear > kNormal) { const float L = 200f; r3.FogStart = dist - (1 - appear) * L; r3.FogEnd = r3.FogStart + L; }
        int line = Surface.Scale(Neon(0.6f, Preset == 1 ? 0.9f : 0.35f), (int)(256 * appear));
        V3 P(int i, int k)
        {
          float t = -1 + 2f * i / Rings;
          float rr = Rad * (float)Math.Sqrt(Math.Max(0, 1 - t * t)) * (t > 0 ? 1 : 0.92f);
          double ang = k * Math.PI * 2 / Segs;
          return c + f * (t * Len) + r * (rr * (float)Math.Cos(ang)) + up * (rr * (float)Math.Sin(ang));
        }
        for (int i = 0; i < Rings; i++)
          for (int k = 0; k < Segs; k++)
            Quad(P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), hull, i % 3 == 0 || Preset == 1 ? line : 0);
        // tail fins and gondola
        var tail = c - f * (Len * 0.82f);
        int fin = Preset == 1 ? 0 : Surface.Rgb(200, 40, 70);
        Quad(tail, tail - f * 7.5f, tail - f * 7.5f + up * 11f, tail - f * 1.6f + up * 7f, fin, line);
        Quad(tail, tail - f * 7.5f, tail - f * 7.5f - up * 11f, tail - f * 1.6f - up * 7f, fin, line);
        Quad(tail, tail - f * 7.5f, tail - f * 7.5f + r * 11f, tail - f * 1.6f + r * 7f, fin, line);
        Quad(tail, tail - f * 7.5f, tail - f * 7.5f - r * 11f, tail - f * 1.6f - r * 7f, fin, line);
        Box(c - up * (Rad + 0.9f) + f * 1.5f, r, f, 2.2f, 5.5f, 2.4f, Preset == 1 ? 0 : Surface.Rgb(40, 40, 55), line);
        // LED screens on both flanks
        if (ledSign == null) return;
        for (int sd = -1; sd <= 1; sd += 2)
        {
          var o = c + r * (sd * (Rad + 0.15f));
          var a1 = o - f * (sd * 15f) + up * 4.6f; var b1 = o + f * (sd * 15f) + up * 4.6f;
          var c1 = o + f * (sd * 15f) - up * 4.6f; var d1 = o - f * (sd * 15f) - up * 4.6f;
          r3.TexQuad(a1, b1, c1, d1, ledSign.Px, ledSign.W, ledSign.H, outlineOnly: Preset == 1);
        }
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
    const float PlaneFadeAt = 10f, PlaneFadeLen = 6f;                       // fade into a light, then the light fades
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
        float alt = 36 + (float)rnd.NextDouble() * 6, speed = speedNow + 26 + (float)rnd.NextDouble() * 12;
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
        bool fading = p.Age > PlaneFadeAt + PlaneFadeLen * 0.5f;            // the contrail stops halfway through the fade
        if (!fading && (p.Trail.Count == 0 || Math.Abs(p.Trail[p.Trail.Count - 1].X - tail.X) + Math.Abs(p.Trail[p.Trail.Count - 1].Z - tail.Z) > 1.5)) p.Trail.Add(tail);
        if (p.Age > PlaneFadeAt + PlaneFadeLen && p.Trail.Count == 0) planes.RemoveAt(i);
      }
    }

    void DrawPlanes()
    {
      int body = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(90, 80, 100) : Surface.Rgb(46, 44, 70);
      int sky = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(70, 35, 85) : Surface.Rgb(22, 10, 48);
      foreach (var p in planes)
      {
        float ft = Clamp((p.Age - PlaneFadeAt) / PlaneFadeLen, 0, 1);
        float vis = 1 - Clamp(ft / 0.55f, 0, 1);                                   // the jet itself is gone a little past halfway
        vis = vis * vis * (3 - 2 * vis);
        float glow = ft < 0.4f ? ft / 0.4f : 1 - (ft - 0.4f) / 0.6f;               // a light swells as it goes, then dims away
        glow = glow * glow * (3 - 2 * glow);
        int Fd(int col) => Surface.Lerp(sky, col, (int)(vis * 256));
        var c = new V3((float)(p.X - originX), p.Y, (float)(p.Z - originZ));
        var f = Fwd(p.Heading); var r0 = Right(p.Heading);
        float bank = p.Bank;
        var r = r0 * (float)Math.Cos(bank) + Up * (float)Math.Sin(bank);
        var upP = Up * (float)Math.Cos(bank) - r0 * (float)Math.Sin(bank);
        int o = Fd(Neon(0.9f, 1f));
        const float sc = 1.0f;
        V3 P(float x, float y, float z) => c + r * (x * sc) + upP * (y * sc) + f * (z * sc);
        // small fighter: slim fuselage, delta wings, twin canted fins (not fogged, so they read against the sky)
        int pb = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(120, 110, 130) : Surface.Rgb(78, 74, 110);
        int pw = Preset == 1 ? 0 : Fd(Surface.Scale(pb, 200));
        pb = Preset == 1 ? 0 : Fd(pb);
        if (vis > 0.01f)
        {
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
            r3Surface.Glow(ax, ay, 5, Surface.Scale(Surface.Rgb(255, 150, 60), (int)(vis * 256)));                            // afterburner
          // blinking navigation lights
          bool on = (p.Blink % 1.0f) < 0.5f;
          if (on)
          {
            if (r3.ProjectVisible(P(-3.4f, 0, -2.5f), out float lx, out float ly)) r3Surface.Glow(lx, ly, 3, Surface.Scale(Surface.Rgb(255, 40, 40), (int)(vis * 256)));
            if (r3.ProjectVisible(P(3.4f, 0, -2.5f), out float gx, out float gy)) r3Surface.Glow(gx, gy, 3, Surface.Scale(Surface.Rgb(40, 255, 80), (int)(vis * 256)));
          }
        }
        if (glow > 0.01f && Preset != 1 && r3.ProjectVisible(c, out float gx2, out float gy2))
        {
          int lc = Preset == 2 ? Surface.Rgb(255, 220, 180) : Surface.Rgb(230, 225, 255);
          r3Surface.Glow(gx2, gy2, 3 + 9 * glow, Surface.Scale(lc, (int)(120 * glow)));
          r3Surface.Glow(gx2, gy2, 1.5f + 2.5f * glow, Surface.Scale(lc, (int)(255 * glow)));
        }
        else if (glow > 0.01f && Preset == 1 && r3.ProjectVisible(c, out float gx3, out float gy3))
          r3Surface.Glow(gx3, gy3, 2 + 4 * glow, Surface.Scale(Neon(0.9f), (int)(255 * glow)));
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
        Push(streaks[w], L(TailPos[w].X, TailPos[w].Y, TailPos[w].Z - 0.05f), true, 0.25f);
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

    // Light trail as a rope: a chain of points pinned to each tail light, with gravity and air drag
    // (Verlet integration + length constraints), so it streams and drapes behind the car
    // like a cape and swings out when it drifts. Drawn as a thin glowing line.
    const int RopeN = 56; const float RopeSeg = 0.18f;               // 10 m
    readonly V3[][] rope = { new V3[RopeN], new V3[RopeN] }, ropeOld = { new V3[RopeN], new V3[RopeN] };
    bool ropeInit; double ropeOX, ropeOZ; float ropeT;

    void UpdateRope(float dt, AudioData a)
    {
      if (carModel == null || carF.X == 0 && carF.Z == 0) return;
      // the world is re-centred every frame: move the rope with it
      var shift = new V3((float)(ropeOX - originX), 0, (float)(ropeOZ - originZ));
      ropeOX = originX; ropeOZ = originZ;
      leanBody = true;
      for (int sd = 0; sd < 2; sd++)
      {
        var tp = TailPos[sd];
        var anchor = L(tp.X, tp.Y, tp.Z - 0.05f);
        var p = rope[sd]; var o = ropeOld[sd];
        if (!ropeInit || V3.Dot(p[0] + shift - anchor, p[0] + shift - anchor) > 400)
          for (int i = 0; i < RopeN; i++) { p[i] = anchor - carF * (RopeSeg * i); o[i] = p[i]; }
        else
          for (int i = 0; i < RopeN; i++) { p[i] = p[i] + shift; o[i] = o[i] + shift; }
        const int Sub = 4; float h = Math.Min(dt, 1 / 20f) / Sub;
        var start = p[0];
        for (int st = 1; st <= Sub; st++)
        {
          ropeT += h;
          p[0] = start + (anchor - start) * (st / (float)Sub);              // the pinned end follows the light
          for (int i = 1; i < RopeN; i++)
          {
            var v = (p[i] - o[i]) * 0.985f;                                   // air drag
            o[i] = p[i];
            var acc = new V3(0, -4f, 0);
            p[i] = p[i] + v + acc * (h * h);
            float floor = carP.Y + 0.04f;
            if (p[i].Y < floor) { p[i] = new V3(p[i].X, floor, p[i].Z); }
          }
          for (int it = 0; it < 10; it++)
            for (int i = 1; i < RopeN; i++)
            {
              var d = p[i] - p[i - 1]; float len = (float)Math.Sqrt(V3.Dot(d, d));
              if (len < 1e-5f) continue;
              var corr = d * ((len - RopeSeg) / len);
              if (i == 1) p[i] = p[i] - corr;
              else { p[i] = p[i] - corr * 0.5f; p[i - 1] = p[i - 1] + corr * 0.5f; }
            }
        }
      }
      ropeInit = true;
    }

    void DrawRope()
    {
      if (carModel == null || !ropeInit) return;
      int baseCol = Preset == 1 ? Neon(0f) : Surface.Rgb(255, 30, 50);
      for (int sd = 0; sd < 2; sd++)
      {
        var p = rope[sd];
        for (int i = 1; i < RopeN; i++)
        {
          if (!r3.Project(p[i - 1], out float x0, out float y0, out float z0) || !r3.Project(p[i], out float x1, out float y1, out float z1) || z0 < 1f || z1 < 1f) continue;
          if (Math.Min(z0, z1) < 3f && Math.Min(y0, y1) < r3Surface.H * 0.45f) continue;   // just over the lens
          float f = 1 - 0.75f * i / RopeN;
          int c = Surface.Scale(baseCol, (int)(255 * f));
          int px = (int)Math.Max(1, Math.Min(5, 0.05f * r3.F / Math.Min(z0, z1)));
          for (int k = -px; k <= px; k++)
          {
            float t = Math.Abs(k) / (float)(px + 1);
            int cc = k == 0 ? Surface.AddSat(c, Surface.Scale(Surface.Rgb(255, 170, 180), (int)(160 * f))) : Surface.Scale(c, (int)(230 * (1 - t)));
            r3.Line(p[i - 1] + new V3(0, k * 0.012f, 0), p[i] + new V3(0, k * 0.012f, 0), cc);
          }
        }
      }
    }

    // Glow particles: small embers shed by the tail lights that hang in the air and fade.
    struct Ember { public double X, Z; public float Y, VY, Age, Life, Size; }
    readonly List<Ember> embers = new List<Ember>();
    float emberAcc;
    void UpdateEmbers(float dt)
    {
      for (int i = embers.Count - 1; i >= 0; i--)
      {
        var e = embers[i]; e.Age += dt; e.Y += e.VY * dt;
        if (e.Age > e.Life) embers.RemoveAt(i); else embers[i] = e;
      }
      if (carModel == null || Preset == 1) return;
      emberAcc += dt * (18 + 30 * lastBass * 0.5f);
      while (emberAcc >= 1)
      {
        emberAcc -= 1;
        var tp = TailPos[rnd.Next(2)];
        var p = L(tp.X + (float)(rnd.NextDouble() - 0.5) * 0.2f, tp.Y + (float)(rnd.NextDouble() - 0.5) * 0.08f, tp.Z - 0.05f);
        embers.Add(new Ember { X = p.X + originX, Z = p.Z + originZ, Y = p.Y, VY = 0.2f + 0.5f * (float)rnd.NextDouble(), Life = 0.25f + 0.45f * (float)rnd.NextDouble(), Size = 0.03f + 0.04f * (float)rnd.NextDouble() });
      }
      if (embers.Count > 400) embers.RemoveRange(0, embers.Count - 400);
    }
    void DrawEmbers(Surface s)
    {
      foreach (var e in embers)
      {
        var w = new V3((float)(e.X - originX), e.Y, (float)(e.Z - originZ));
        if (!r3.Project(w, out float x, out float y, out float z) || z < 2.5f) continue;
        if (!r3.ProjectVisible(w, out _, out _)) continue;
        float f = 1 - e.Age / e.Life;
        s.Glow(x, y, Math.Max(1.2f, e.Size * r3.F / z * 3), Surface.Scale(Surface.Rgb(255, 60, 70), (int)(200 * f)));
      }
    }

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
    public float Length() => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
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
      if (Tag.Length != s.W * s.H) Tag = new byte[s.W * s.H]; else Array.Clear(Tag, 0, Tag.Length);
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
          depth[i] = iz; px[i] = color; Tag[i] = WriteTag;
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
    public int ModelTint;                              // added to every model pixel (tunnel lamps on the car)
    public byte[] Tag = new byte[1]; public byte WriteTag;   // which pixels show water (for the sun's reflection)

    // Additive light pool: a fan from a bright centre to a dark rim, depth-tested but not written,
    // so it brightens whatever surface it lies on (floor, wall) and is hidden by anything in front.
    readonly float[] lx = new float[3], ly = new float[3], lz = new float[3], lk = new float[3];
    public void LightFan(V3 centre, V3 ax, V3 ay, float rx, float ry, int color, int segs = 14)
    {
      V3 prev = centre + ax * rx;
      for (int k = 1; k <= segs; k++)
      {
        double an = k * Math.PI * 2 / segs;
        V3 cur = centre + ax * (rx * (float)Math.Cos(an)) + ay * (ry * (float)Math.Sin(an));
        LightTri(centre, prev, cur, color);
        prev = cur;
      }
    }

    readonly V3[] lcIn = new V3[3], lcOut = new V3[4];
    readonly float[] lkIn = new float[3], lkOut = new float[4];
    void LightTri(V3 a, V3 b, V3 c, int color)
    {
      // camera space, centre weight 1 at a and 0 at b/c; clip against the near plane
      lcIn[0] = ToCam(a); lcIn[1] = ToCam(b); lcIn[2] = ToCam(c);
      lkIn[0] = 1; lkIn[1] = 0; lkIn[2] = 0;
      int m = 0;
      for (int i = 0; i < 3; i++)
      {
        V3 p = lcIn[i], q = lcIn[(i + 1) % 3]; float kp = lkIn[i], kq = lkIn[(i + 1) % 3];
        bool ip = p.Z >= Near, iq = q.Z >= Near;
        if (ip) { lcOut[m] = p; lkOut[m] = kp; m++; }
        if (ip != iq) { float t = (Near - p.Z) / (q.Z - p.Z); lcOut[m] = p + (q - p) * t; lkOut[m] = kp + (kq - kp) * t; m++; }
      }
      if (m < 3) return;
      float fz = Math.Max(0, Math.Min(1, (lcIn[0].Z - FogStart) / (FogEnd - FogStart)));
      color = Surface.Scale(color, (int)(256 * (1 - fz)));
      for (int i = 1; i + 1 < m; i++) LightRaster(0, i, i + 1, color);
    }

    void LightRaster(int ia, int ib, int ic, int color)
    {
      int[] id = { ia, ib, ic };
      for (int j = 0; j < 3; j++)
      {
        var p = lcOut[id[j]];
        lz[j] = 1f / p.Z; lx[j] = Cx + p.X * lz[j] * F; ly[j] = Cy - p.Y * lz[j] * F; lk[j] = lkOut[id[j]] * lz[j];
      }
      float area = (lx[1] - lx[0]) * (ly[2] - ly[0]) - (lx[2] - lx[0]) * (ly[1] - ly[0]);
      if (Math.Abs(area) < 1e-3f) return;
      int x0 = Math.Max(0, (int)Math.Floor(Math.Min(lx[0], Math.Min(lx[1], lx[2])))), x1 = Math.Min(s.W - 1, (int)Math.Ceiling(Math.Max(lx[0], Math.Max(lx[1], lx[2]))));
      int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ly[0], Math.Min(ly[1], ly[2])))), y1 = Math.Min(s.H - 1, (int)Math.Ceiling(Math.Max(ly[0], Math.Max(ly[1], ly[2]))));
      if (x0 > x1 || y0 > y1) return;
      float inv = 1f / area;
      var px = s.Px; int W = s.W;
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f;
        for (int x = x0; x <= x1; x++)
        {
          float pxs = x + 0.5f;
          float w0 = ((lx[1] - pxs) * (ly[2] - py) - (lx[2] - pxs) * (ly[1] - py)) * inv;
          float w1 = ((lx[2] - pxs) * (ly[0] - py) - (lx[0] - pxs) * (ly[2] - py)) * inv;
          float w2 = 1 - w0 - w1;
          if (w0 < 0 || w1 < 0 || w2 < 0) continue;
          float iz = w0 * lz[0] + w1 * lz[1] + w2 * lz[2];
          int i = y * W + x;
          if (iz < depth[i] * 0.995f) continue;                   // behind something (small bias: the surface it lies on)
          float k = (w0 * lk[0] + w1 * lk[1] + w2 * lk[2]) / iz;   // perspective-correct centre weight
          if (k <= 0) continue;
          k = k * k;                                               // soft falloff to the rim
          px[i] = Surface.AddSat(px[i], Surface.Scale(color, (int)(Math.Min(1f, k) * 256)));
        }
      }
    }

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
          if (ModelTint != 0) t = Surface.AddSat(t, ModelTint);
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

    public void DitherTriangle(float ax, float ay, float bx, float by, float cx, float cy, float iz, int color, float alpha)
    {
      if (alpha > 0.02f) DitherTri(ax, ay, bx, by, cx, cy, iz, color, alpha);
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
