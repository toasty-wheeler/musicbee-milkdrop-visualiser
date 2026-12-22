using System;
using System.Collections.Generic;

namespace RetroVis
{
  // A car drifting endlessly along a winding, hilly road, rendered in real 3D (software rasterizer
  // with a depth buffer, flat shading and fog). Low, wide, tilted chase camera; the drift angle
  // follows the bends and the music; spring-based weight transfer (body roll, inner rear wheel
  // lifting on direction changes); tyre marks and tail-light trails. Roadside buildings and a 360°
  // skyline follow the spectrum, the sun pulses with the bass, outlines cycle colour on beats.
  public sealed partial class NightDrive : Vis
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
    struct Sample { public double X, Z; public float Y, Heading, Lift; }   // Lift: how far the road is raised above the ground (flyovers)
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
        float lift = LiftAt(firstIndex + track.Count);
        track.Add(new Sample { Lift = lift, Heading = h, X = p.X + Math.Sin(h) * Step, Z = p.Z + Math.Cos(h) * Step, Y = Height(s) + lift });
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
      gulls.Clear(); whale = null; boats.Clear(); boatTimer = 0; boltAge = 9;
      foreach (var l in marks) l.Clear(); foreach (var l in streaks) l.Clear(); foreach (var l in heads) l.Clear(); foreach (var l in smokeTr) l.Clear(); planes.Clear(); puffs.Clear(); trucks.Clear(); ClearRacers(); ClearCity(); ClearDesert();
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

    public override bool Sharp => true;
    public override bool Pixelated => Settings.Pixels > 0;                  // the pixelated look: fewer, hard-edged pixels
    public override int FixedLines => Settings.Pixels;
    public override void Resized(Surface s) { meteors.Clear(); }           // everything else lives in the 3D world and carries on
    float Dot => surface.H / 270f;                                       // glow sizes are given for a 270-line picture

    Surface surface;
    Surface r3Surface { get { r3.Flush(); return surface; } }               // for painting straight onto the picture: finishes queued 3D first
    public override void Render(Surface s, AudioData a, float dt)
    {
      surface = s;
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
      while (track.Count > 2 && firstIndex < (long)(carS / Step) - 130) { track.RemoveAt(0); firstIndex++; }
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
      UpdateTrucks(dt);
      UpdatePulse(dt);
      UpdateRacers(dt);
      wantLat = GiveRoom(AvoidTrucks(wantLat));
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
      Pose(carS + 2, out V3 fr, out _); Pose(carS - 2, out V3 bk, out _);
      carPitch += ((fr.Y - bk.Y) / 4f - carPitch) * Math.Min(1f, dt * 10f);
      camY += (carPos.Y - camY) * Math.Min(1f, dt * 4f);
      camY = Clamp(camY, carPos.Y - 0.35f, carPos.Y + 0.5f);                 // never left behind (or under the road) on a ramp
      // sit off to one side (rear three-quarter view), swinging to the outside of each bend
      float wantSide = Math.Abs(k) > 0.15f ? -Math.Sign(k) * (1.3f + Math.Min(0.7f, Math.Abs(k) * 0.5f)) : (camSide >= 0 ? 1.3f : -1.3f);
      camSide += (wantSide - camSide) * Math.Min(1f, dt * 0.9f);
      camRoll += (Clamp(-k * 0.11f - roll * 0.25f, -0.24f, 0.24f) - camRoll) * Math.Min(1f, dt * 2.5f);
      var cf = Fwd(camYaw); var cr = Right(camYaw);
      var basePos = new V3(carPos.X, camY, carPos.Z);
      var cam = basePos - cf * (4.3f + 0.6f * turbo) + cr * camSide + new V3(0, 1.25f + 0.85f * raceCam, 0);
      var look = basePos + cf * 5.5f - cr * (camSide * 0.15f) + new V3(0, 0.7f + carPitch * 4f, 0);
      camPosW = cam;
      r3.Begin(s, cam, look, 0.68f - 0.07f * turbo, camRoll);               // turbo: wider view, camera drops back
      UpdateScenery(dt, a);

      DrawBackground(s, a);
      r3.Flush();
      UpdateShootingStars(s, dt);
      DrawShootingStars(s);
      r3.Flush();
      DrawWorld();
      r3.Flush();
      DrawLampPools();
      r3.Flush();
      DrawSunReflection(s, a);
      r3.Flush();
      UpdateTrails(dt);
      DrawTrails();
      r3.Flush();
      UpdatePlanes(dt, carPos, heading);
      DrawPlanes();
      r3.Flush();
      UpdateBlimps(dt);
      DrawBlimps();
      r3.Flush();
      UpdateDolphins(dt);
      float fogA = r3.FogStart, fogB = r3.FogEnd; r3.FogStart = ViewDist * 0.7f; r3.FogEnd = ViewDist * 2.1f;   // sea life shows through the haze
      DrawDolphins();
      DrawWhale();
      DrawDesert(a, dt);
      r3.FogStart = ViewDist; r3.FogEnd = ViewDist * 2.8f;                    // boats from further still
      DrawBoats();
      r3.FogStart = fogA; r3.FogEnd = fogB;
      r3.Flush();
      DrawGulls();
      r3.Flush();
      DrawTrucks();
      DrawRacers();
      r3.Flush();
      DrawCar(s, a, carPos, carYaw);
      r3.Flush();
      DrawSmokeRibbons(a);                                                 // depth-tested against the car like everything else
      r3.Flush();
      DrawJetSmoke();
      r3.Flush();
      UpdateSparks(dt);
      DrawTurbo(s, a, dt);
      r3.Flush();
      UpdateEmbers(dt);
      DrawEmbers(s);
      r3.Flush();
      UpdateRope(dt, a);
      DrawRope();
      r3.Flush();
      r3.Flush();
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
      Raster3D.Rows(-R, R + 1, (from, to) => { for (int y = from; y < to; y++)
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
      } }, 40);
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
        var tip = L(ep.X, ep.Y + 0.02f, ep.Z - 0.02f - FlameRecess - len * 2.8f);
        // is the opening itself in view? (tested just outside it, since the flame starts inside)
        if (turbo > 0.02f && r3.ProjectVisible(L(ep.X, ep.Y, ep.Z - FlameRecess - 0.06f), out _, out _))
          for (int k = 0; k <= 16; k++)
          {
            float f = k / 16f;
            var p = root + (tip - root) * f;
            if (!r3.Project(p, out float x, out float y, out float z) || z < 0.3f) continue;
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
      if (turbo > 0.05f && Preset != 1 && r3.ProjectVisible(L(0, ExhaustPos[0].Y, ExhaustPos[0].Z - FlameRecess - 0.1f), out float hx, out float hy))
        s.Glow(hx, hy, Dot * (10 + 18 * turbo + 14 * pop), Surface.Scale(Surface.Rgb(255, 120, 40), (int)(120 * turbo)));
    }

    // ---------------- sky (supports the tilted camera) ----------------
    readonly float[] starAz = new float[120], starEl = new float[120], starB = new float[120];
    bool starsMade;
    float hx1, hy1, hSlope;                               // horizon line on screen
    float HorizonAt(float x) => hy1 + (x - hx1) * hSlope;

    readonly int[] sky = new int[257];
    int SkyStep(float hy, int x, int y, float span)                          // 0 top .. 256 at the horizon, -1 below it
    {
      float d = hy + hSlope * x - y; if (!(d > 0)) return -1;
      float t = 1 - Math.Min(1, d / span); return (int)(t * t * 256);
    }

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
      for (int i = 0; i <= 256; i++) sky[i] = Surface.Lerp(skyTop, skyBottom, i);
      var px = s.Px;
      Raster3D.Rows(0, H, (from, to) =>
      {
        for (int y = from; y < to; y++)
        {
          int row = y * W; float hy = hy1 - hSlope * hx1;
          // the colour changes slowly and only one way along a row, so when both ends of a run match, all of it does
          int k0 = SkyStep(hy, 0, y, span);
          for (int x = 0; x < W;)
          {
            int end = Math.Min(W, x + 32), k1 = SkyStep(hy, end - 1, y, span);
            if (k0 == k1) { int c = k0 < 0 ? fog : sky[k0]; for (; x < end; x++) px[row + x] = c; }
            else for (; x < end; x++) { int k = SkyStep(hy, x, y, span); px[row + x] = k < 0 ? fog : sky[k]; }
            if (x < W) k0 = SkyStep(hy, x, y, span);
          }
        }
      });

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
      else { DrawBolt(s); s.Line(0, HorizonAt(0), s.W, HorizonAt(s.W), Neon(0.5f, 0.7f)); }   // open sea: ships, storms, the horizon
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
      Raster3D.Rows(yStart, s.H, (from, to) => { for (int y = from; y < to; y++)
      {
        float hy = HorizonAt(cx);
        float d = (y - hy) / Math.Max(1f, s.H - hy);                       // 0 at the horizon .. 1 at the bottom
        if (d < 0) continue;
        // ripples: rows come and go, and each row slides left/right on its own wave
        float row = (float)Math.Sin(y * 0.55f + t0 * 4.0f) + 0.6f * (float)Math.Sin(y * 0.23f - t0 * 2.3f);
        if (row < -0.5f) continue;
        float shift = R * (0.22f * (float)Math.Sin(y * 0.13f + t0 * 2.6f) + 0.14f * (float)Math.Sin(y * 0.041f - t0 * 1.7f)) * (0.5f + d);
        float half = R * (0.85f + 0.5f * d) * (0.55f + 0.45f * (float)Math.Abs(Math.Sin(y * 0.09f + t0)));
        float fade = (1 - d) * Clamp((row + 0.5f) / 0.7f, 0, 1);
        int col = Surface.Scale(Surface.Lerp(bot, top, (int)(Clamp(d * 2.2f, 0, 1) * 256)), (int)(256 * fade));
        if (fade < 0.02f) continue;
        int x0 = Math.Max(0, (int)(cx + shift - half)), x1 = Math.Min(W - 1, (int)(cx + shift + half));
        int rowI = y * W;
        for (int x = x0; x <= x1; x++)
        {
          if (tag[rowI + x] != 1) continue;
          float e = 1 - Math.Abs(x - (cx + shift)) / half;                  // soft ends
          if (((x / 7 + y * 3) & 15) == 0) continue;                          // little gaps in each streak
          px[rowI + x] = Surface.AddSat(px[rowI + x], Surface.Scale(col, (int)(256 * Clamp(e * 2.5f, 0, 1))));
        }
      } });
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
      bool sliced = Biome((long)(carS / Step)) == Vapor;
      float sliceBass = Clamp(a.BassAtt - 0.5f, 0, 1.5f) + 0.5f * kick;
      int x0 = Math.Max(0, (int)(cx - R)), x1 = Math.Min(s.W - 1, (int)(cx + R)), y0 = Math.Max(0, (int)(cy - R)), y1 = Math.Min(s.H - 1, (int)(cy + R));
      Raster3D.Rows(y0, y1 + 1, (from, to) => { for (int y = from; y < to; y++)
        for (int x = x0; x <= x1; x++)
        {
          float dx = x - cx, dy = y - cy;
          if (dx * dx + dy * dy > R * R || y >= HorizonAt(x)) continue;
          float t = 1 - (HorizonAt(x) - y) / R;            // 0 top .. 1 at the horizon
          if (sliced)
          {
            // the classic striped sun: slices in the lower half, the gaps opening up with the bass
            if (t > 0.42f)
            {
              float local = (t - 0.42f) / 0.58f * 6f; int k = (int)local; float frac = local - k;
              float gap = Clamp((0.1f + 0.08f * k) * (0.5f + 1.3f * sliceBass), 0.04f, 0.85f);
              if (frac > 1 - gap) continue;
            }
          }
          else
          {
            float band = (float)Math.Sin(((1 - t) * 9 + a.Time * 0.8f) * Math.PI);
            if (t > 0.55f && band > 1.6f - t * 1.4f) continue;
          }
          s.Px[y * s.W + x] = Preset == 1 ? 0 : Surface.Lerp(top, bot, (int)(Clamp(t, 0, 1) * 256));
        }
      }, 60);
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
      PrepareDecks(i0 - 120, (long)((carS + ViewDist) / Step) + 130);
      for (long i = i0; i < i1; i++)
      {
        var a = At(i); var b = At(i + 1);
        V3 pa = W3(a), pb = W3(b);
        V3 downA = down - Up * a.Lift, downB = down - Up * b.Lift;             // the ground stays put where the road climbs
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
        bool junction = InJunction(i); if (junction) rumble = road;
        Quad(pa - ra * k0, pa + ra * k0, pb + rb * k0, pb - rb * k0, road, 0, false);
        Quad(pa - ra * k1, pa - ra * k0, pb - rb * k0, pb - rb * k1, rumble, 0, false);
        Quad(pa + ra * k0, pa + ra * k1, pb + rb * k1, pb + rb * k0, rumble, 0, false);
        int bio = SceneryBiome(i);
        bool tunnelHere = InTunnel(i);
        if (bio == Vapor && Preset != 1) grass = Surface.Scale(Preset == 2 ? Surface.Rgb(70, 30, 80) : Surface.Rgb(16, 4, 36), shade);
        if (bio != Coast || tunnelHere)
        {
          float gw = bio == Vapor ? k1 + 5 : 90;                             // vaporwave: just a verge, VaporTerrain is the ground
          Quad(pa - ra * gw + downA, pa - ra * k1 + downA, pb - rb * k1 + downB, pb - rb * gw + downB, grass, 0, false);
          Quad(pa + ra * k1 + downA, pa + ra * gw + downA, pb + rb * gw + downB, pb + rb * k1 + downB, grass, 0, false);
        }

        int edge = Neon(0f);
        if (!junction) { r3.Line(pa - ra * k1, pb - rb * k1, edge); r3.Line(pa + ra * k1, pb + rb * k1, edge); }
        if ((i & 3) < 2 && !junction)
        {
          var lu = new V3(0, 0.02f, 0); const float lw = 0.16f;
          int lc = Preset == 2 ? Surface.Rgb(240, 220, 160) : Neon(0.5f, 0.8f);
          Quad(pa - ra * lw + lu, pa + ra * lw + lu, pb + rb * lw + lu, pb - rb * lw + lu, lc, 0, false, true);
        }
        if (i % 6 == 0 && bio != Vapor && (bio != Coast || tunnelHere))
        {
          int gc = Neon(0.66f, Preset == 2 ? 0.35f : 0.55f);
          r3.Line(pa - ra * 90 + downA, pa - ra * k1 + downA, gc);
          r3.Line(pa + ra * k1 + downA, pa + ra * 90 + downA, gc);
        }
        for (int g = 1; g <= 5 && bio != Vapor && (bio == City || tunnelHere); g++)
        {
          float off = k1 + g * 14;
          int gc = Neon(0.66f + g * 0.02f, Preset == 2 ? 0.3f : 0.45f);
          r3.Line(pa - ra * off + downA, pb - rb * off + downB, gc);
          r3.Line(pa + ra * off + downA, pb + rb * off + downB, gc);
        }

        // set pieces: tunnels, overpasses, sign gantries, roadside signs
        bool tunnel = InTunnel(i);
        if (tunnel) TunnelSegment(i, pa, pb, ra, rb);
        else if (bio == City && CitySlot(i) == Crossroad) DrawCrossroad(i, pa, ra, Fwd(a.Heading));
        else if (bio == City && CitySlot(i) == UnderStreet) StreetBelow(i, pa, ra, Fwd(a.Heading), a.Lift);
        else if (bio == City ? CitySlot(i) == SignGantry : bio == Vapor && i % 140 == 40 && !NearTunnel(i)) Gantry(pa, ra, Fwd(a.Heading));
        else if (bio == City && a.Lift < 0.01f && !InSkyway(i) && i % 70 == 20 && !NearTunnel(i) && CityClear(i, 1)) RoadSign(pa, ra, Fwd(a.Heading));   // side signs only in the city

        if (!tunnelHere && bio == Vapor) { VaporSegment(i, pa, ra, k1); DesertRoadside(i, pa, ra, Fwd(a.Heading)); }
        if (!tunnelHere && bio == Coast) { CoastSegment(i, pa, pb, ra, rb, k1); CoastExtras(i, pa, pb, ra, rb, Fwd(a.Heading), k1); }
        if (!tunnelHere && bio == Vapor && i % 90 == 45 && !NearTunnel(i)) KanaBillboard(i, pa, ra, Fwd(a.Heading), k1);

        if (bio == City) JunctionPaint(i, pa, pb, ra, rb);
        if (bio == City && a.Lift + b.Lift > 0.02f) FlyoverSegment(i, pa, pb, ra, rb, a.Lift, b.Lift, grass);
        if (bio == City && !tunnel && InSkyway(i)) SkywaySegment(i, pa, pb, ra, rb);

        // roadside buildings, heights from the spectrum
        if (bio == City && i % 4 == 0 && !NearTunnel(i))
          for (int sd = -1; sd <= 1; sd += 2)
          {
            uint hsh = Hash((uint)i * 2u + (uint)(sd + 1));
            if ((hsh & 3) == 0 || !CityClear(i, sd)) continue;
            float dist = RoadHalf + 4 + (hsh >> 8) % 9;
            float w = 4 + (hsh >> 12) % 5, d = 4 + (hsh >> 16) % 6;
            int bi = (int)((hsh >> 20) % (uint)bands.Length);
            float v = Clamp(smooth[bi], 0, 1);
            float h = 3 + ((hsh >> 4) % 6) + 22 * v * v;
            if (a.Lift > 1) { h = Math.Min(h, a.Lift + 9 * v + (hsh % 5 == 0 ? 14 : -3)); dist += a.Lift * 1.3f; }   // from the flyover you look out over the roofs
            var c = pa + ra * (sd * (dist + w * 0.5f)) - Up * a.Lift;
            if (NearDeck(c.X + originX, c.Z + originZ, Math.Max(w, d) * 0.5f + 2)) continue;   // nothing pokes through a bridge
            Box(c, ra, Fwd(a.Heading), w * 0.5f, d * 0.5f, h, Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(70, 35, 70) : Surface.Rgb(22, 12, 48), Neon(bi / (float)bands.Length * 0.4f, 0.95f));
            long ahead = i - (long)(carS / Step);
            if (ahead < 90) Windows(c, ra, Fwd(a.Heading), w * 0.5f, d * 0.5f, h, sd, hsh, Clamp((90 - ahead) / 30f, 0, 1));
          }
      }
      VaporTerrain();
      DrawDecks(i1);
      // the expressway stays in view while it curves off behind the car
      for (long i = Math.Max(firstIndex, i0 - 110); i < i0; i++)
        if (SceneryBiome(i) == City && InSkyway(i) && Math.Abs(SkywayLat(i)) > 6) { var a = At(i); var b = At(i + 1); SkywaySegment(i, W3(a), W3(b), Right(a.Heading), Right(b.Heading)); }
      // lighthouses stay lit well after the car has gone past: their beams still reach the road ahead
      for (long i = Math.Max(firstIndex, i0 - 118); i < i0; i++)
        if (i % 260 == 130 && SceneryBiome(i) == Coast && !InTunnel(i)) { var a = At(i); CoastLandmarks(i, W3(a), Right(a.Heading), Fwd(a.Heading), RoadHalf + Rumble); }
      // far cliffs, out to twice the view distance (the coast's skyline)
      long i2 = (long)((carS + ViewDist * 2) / Step);
      for (long i = Math.Max(i0, i1); i < i2; i++)
      {
        if (SceneryBiome(i) != Coast || InTunnel(i)) continue;
        var a = At(i); var b = At(i + 1);
        CliffPart(i, W3(a), W3(b), Right(a.Heading), Right(b.Heading), RoadHalf + Rumble);
        CoastLandmarks(i, W3(a), Right(a.Heading), Fwd(a.Heading), RoadHalf + Rumble);   // arches etc. load well before they're close
      }
    }

    // ---------------- vaporwave: a wireframe landscape that rises and falls with the music ----------------
    static float Hash01(uint x) => (Hash(x) & 0xFFFF) / 65535f;

    // One heightfield on a world-fixed grid, so bends in the road can never lay one piece of ground over
    // another. Every grid point takes its base height from the road around it and stays flat close to it.
    const float VCell = 13f;
    const int VHalf = 18, VN = VHalf * 2 + 1;
    readonly V3[,] vPos = new V3[VN, VN];
    readonly bool[,] vOn = new bool[VN, VN];
    readonly List<V3> vRoad = new List<V3>();
    readonly List<bool> vRoadOn = new List<bool>();

    void VaporTerrain()
    {
      // the road as points every 6 m, well past the view distance so nothing shifts as new road appears
      vRoad.Clear(); vRoadOn.Clear(); vAny = false;
      bool any = false;
      long last = (long)((carS + ViewDist * 1.6f) / Step);
      for (long i = (Math.Max(firstIndex, (long)(carS / Step) - 20) + 2) / 3 * 3; i <= last; i += 3)
      {
        bool on = SceneryBiome(i) == Vapor; any |= on;
        vRoad.Add(W3(At(i))); vRoadOn.Add(on);
      }
      if (!any) return;
      vAny = true;

      long cx = (long)Math.Floor((camPosW.X + originX) / VCell), cz = (long)Math.Floor((camPosW.Z + originZ) / VCell);
      for (int gx = 0; gx < VN; gx++)
        for (int gz = 0; gz < VN; gz++)
        {
          long wx = cx + gx - VHalf, wz = cz + gz - VHalf;
          float x = (float)(wx * (double)VCell - originX), z = (float)(wz * (double)VCell - originZ);
          float best = float.MaxValue, sw = 0, sy = 0; bool on = false;
          for (int k = 0; k < vRoad.Count; k++)
          {
            var r = vRoad[k];
            float dx = r.X - x, dz = r.Z - z, d2 = dx * dx + dz * dz + 1;
            if (d2 < best) { best = d2; on = vRoadOn[k]; }
            float w = 1 / (d2 * d2); sw += w; sy += w * r.Y;
          }
          float ramp = Clamp(((float)Math.Sqrt(best) - 26) / 34, 0, 1);         // any cell touching the road is flat
          uint h = (uint)(int)wx * 7919u + (uint)(int)wz * 104729u;
          int band = (int)(Hash(h ^ 0x5bd1u) % (uint)bands.Length); float v = Clamp(smooth[band], 0, 1.2f), hop = bandHop[band];
          // each peak follows its own band, and every bass hit runs outwards from the car as a wave
          float ox = x - camPosW.X, oz = z - camPosW.Z, wave = PulseAt((float)Math.Sqrt(ox * ox + oz * oz));
          vPos[gx, gz] = new V3(x, sy / sw - 0.6f + ramp * ((1.5f + 9f * Hash01(h)) * Clamp(0.15f + 0.75f * v + hop + 0.8f * wave, 0.08f, 2.5f) + 5f * wave), z);
          vGlow[gx, gz] = wave;
          vOn[gx, gz] = on;
        }

      int fill = Preset == 1 ? 0 : Preset == 2 ? Surface.Rgb(60, 24, 72) : Surface.Rgb(14, 4, 32);
      for (int gx = 0; gx + 1 < VN; gx++)
        for (int gz = 0; gz + 1 < VN; gz++)
        {
          if (!vOn[gx, gz]) continue;
          var p = vPos[gx, gz];
          float dx = p.X - camPosW.X, dz = p.Z - camPosW.Z;
          if (dx * dx + dz * dz > (ViewDist + VCell) * (ViewDist + VCell)) continue;
          int oc = Neon(0.8f + 0.1f * (float)Math.Sin((cx + gx) * 0.35), Math.Min(1f, 0.5f + 0.6f * vGlow[gx, gz]));
          Quad(p, vPos[gx + 1, gz], vPos[gx + 1, gz + 1], vPos[gx, gz + 1], fill, oc, false);
        }
    }

    void VaporSegment(long i, V3 pa, V3 ra, float k1)
    {
      if ((i & 1) != 0) return;
      var nb = At(i + 2); V3 pc = W3(nb), rc = Right(nb.Heading);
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

    // Cliff height: rocky base shape, swelling and settling with the spectrum (smoothly along the road).
    float CliffHeight(long i)
    {
      float bas = 16 + 22 * Noise1(i / 7.0, 11u);
      double b = i / 5.0; int b0 = (int)(b % bands.Length); float f = (float)(b - Math.Floor(b));
      float v = Clamp(smooth[b0] + (smooth[(b0 + 1) % bands.Length] - smooth[b0]) * f, 0, 1.2f);
      return bas * (0.6f + 0.75f * v);
    }

    void CoastSegment(long i, V3 pa, V3 pb, V3 ra, V3 rb, float k1)
    {
      CliffPart(i, pa, pb, ra, rb, k1);
      SeaPart(i, pa, pb, ra, rb, k1);
    }

    void CliffPart(long i, V3 pa, V3 pb, V3 ra, V3 rb, float k1)
    {
      int cs = CliffSide(i);
      bool outline = Preset == 1;
      // cliffs are big: let them show through the haze from twice as far
      float fs = r3.FogStart, fe = r3.FogEnd; r3.FogStart = ViewDist * 0.6f; r3.FogEnd = ViewDist * 2.2f;
      // cliff: a rocky face rising from the verge, then the top running back inland
      float h0 = CliffHeight(i), h1 = CliffHeight(i + 1);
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
      r3.FogStart = fs; r3.FogEnd = fe;
    }

    void SeaPart(long i, V3 pa, V3 pb, V3 ra, V3 rb, float k1)
    {
      int cs = CliffSide(i);
      bool outline = Preset == 1;
      int rock = outline ? 0 : Preset == 2 ? Surface.Rgb(130, 85, 95) : Surface.Rgb(78, 58, 104);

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
    V3 L(float x, float y, float z) => L(x, y, z, leanBody);
    V3 L(float x, float y, float z, bool leans)
    {
      // body lean about the car's centre line, above the axles only
      if (leans && !DebugNoLean)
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

    const float FlameRecess = 0.3f;                     // flames start this far inside the diffuser openings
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
        // the two outer openings of the diffuser, either side of its centre strakes
        ExhaustPos[0] = new V3(mid - half * 0.6f, y, exZ + FlameRecess);
        ExhaustPos[1] = new V3(mid + half * 0.6f, y, exZ + FlameRecess);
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

    static Model3D.Tri[] carTris; static Model3D carTrisOf;
    // Where a triangle of the car is now (wheels turned, body leaning); returns its wheel, or -1 for the body.
    int CarTri(int ti, out V3 a, out V3 b, out V3 c)
    {
      ref var t = ref carTris[ti];
      int w = wheelOf != null ? wheelOf[ti] : -1;
      V3 pa = t.A, pb = t.B, pc = t.C;
      if (w >= 0)
      {
        bool spin = t.Mat != WheelMat || wheelEll[w] < 1.05f;                   // a plain oval tyre only steers
        pa = WheelPoint(pa, w, spin); pb = WheelPoint(pb, w, spin); pc = WheelPoint(pc, w, spin);
      }
      bool leans = w < 0;                                           // body leans (smoothly by height); wheels stay planted
      a = L(pa.X, pa.Y, pa.Z, leans); b = L(pb.X, pb.Y, pb.Z, leans); c = L(pc.X, pc.Y, pc.Z, leans);
      return w;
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
      if (carTris == null || carTrisOf != m) { carTris = m.Tris.ToArray(); carTrisOf = m; }
      if (Preset == 1)
        for (int ti = 0; ti < carTris.Length; ti++)
        {
          CarTri(ti, out V3 a, out V3 b, out V3 c);
          r3.ModelTri(a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, 0, 256, false);
          r3.Line(a, b, edge); r3.Line(b, c, edge); r3.Line(c, a, edge);
        }
      else
      {
        int slot = r3.Reserve(carTris.Length);
        Raster3D.Chunks(carTris.Length, (from, to) =>
        {
          for (int ti = from; ti < to; ti++)
          {
            ref var t = ref carTris[ti]; int w = CarTri(ti, out V3 a, out V3 b, out V3 c);
            var mat = m.Materials[t.Mat];
            var n = V3.Cross(b - a, c - a).Norm();
            int tint = inTunnel ? Surface.Scale(lampCol, (int)(256 * 1.4f * lamp * (0.3f + 0.7f * Math.Max(0, n.Y)))) : 0;
            if (w < 0 ? t.Mat == GlassMat : t.Mat != WheelMat)                                 // windows, chrome rims
            { r3.ModelTriAt(slot + ti, a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, GlassColor(a, b, c, n, t, w >= 0), 256, 0, tint); continue; }
            int shade = (int)(256 * tunnelShade * (0.6f + 0.25f * Math.Abs(V3.Dot(n, ModelLight))));   // matte body: little highlight
            if (mat.Tex != null) r3.ModelTriAt(slot + ti, a, b, c, t.Au, t.Av, t.Bu, t.Bv, t.Cu, t.Cv, mat.Tex.Px, mat.Tex.W, mat.Tex.H, 0, shade, rearFace != null && rearFace[ti] ? glowRed : 0, tint);
            else r3.ModelTriAt(slot + ti, a, b, c, 0, 0, 0, 0, 0, 0, null, 0, 0, mat.Color, shade, 0, tint);
          }
        });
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
      carP = pos; carR = Right(yaw); carF = Fwd(yaw) + Up * carPitch;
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
    const int TunnelEvery = 650, TunnelStart = 320, TunnelLen = 80;

    // Areas: each tunnel leads somewhere new (the switch happens out of sight, halfway through it).
    const int City = 0, Vapor = 1, Coast = 2;
    readonly Dictionary<long, int> biomeOf = new Dictionary<long, int>();
    readonly Random areaRnd = Environment.GetEnvironmentVariable("ND_SEED") is string sd ? new Random(sd.GetHashCode()) : new Random();   // test hook: the same drive every time
    static readonly int forcedArea = int.TryParse(Environment.GetEnvironmentVariable("ND_AREA"), out int fa) ? fa : -1;
    static long Zone(long i) => (i + TunnelEvery - TunnelStart - TunnelLen / 2) / TunnelEvery;
    int Biome(long i) => BiomeOfZone(Zone(i));
    // What to build at segment i: the next area only shows once the car is inside the tunnel leading there,
    // so its scenery (tall cliffs especially) never peeks over the tunnel from outside.
    int SceneryBiome(long i)
    {
      long car = (long)(carS / Step), zc = Zone(car), zi = Zone(i);
      if (zi <= zc) return BiomeOfZone(zi);
      long m = car % TunnelEvery;
      bool inTunnelToNext = zi == zc + 1 && m >= TunnelStart && m < TunnelStart + TunnelLen;
      return inTunnelToNext ? BiomeOfZone(zi) : BiomeOfZone(zc);
    }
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
    // ---------------- dolphins: pods leaping out of the sea on the coast ----------------
    sealed class Dolphin { public double S; public float Lat, Speed, T, Jump, Gap, Height, Delay; public int JumpsLeft; public bool Up; }
    sealed class Splash { public V3 P; public float Age, Big = 1; }
    readonly List<Dolphin> dolphins = new List<Dolphin>();
    readonly List<Splash> splashes = new List<Splash>();
    float dolphinTimer = 2f;
    static readonly bool manyDolphins = Environment.GetEnvironmentVariable("ND_DOLPHINS") == "1";   // test hook

    void UpdateDolphins(float dt)
    {
      dolphinTimer -= dt;
      if (dolphinTimer <= 0)
      {
        dolphinTimer = manyDolphins ? 0.8f : 10f + (float)rnd.NextDouble() * 9f;
        double at = carS + 55 + rnd.NextDouble() * 50;
        long si = (long)(at / Step);
        if (SceneryBiome(si) == Coast && !InTunnel(si) && dolphins.Count < (manyDolphins ? 30 : 5))
        {
          int ss = -CliffSide(si);
          float outDist = 24 + (float)rnd.NextDouble() * 13;                    // nearer in, the road's edge hides the water
          float sp = speedNow * (0.62f + 0.2f * (float)rnd.NextDouble());       // racing the car, and slowly losing
          int n = 3 + rnd.Next(3);
          for (int k = 0; k < n; k++)
            dolphins.Add(new Dolphin
            {
              S = at + (rnd.NextDouble() - 0.5) * 14, Lat = ss * (outDist + (float)(rnd.NextDouble() - 0.5) * 9), Speed = sp,
              Delay = k * (0.15f + 0.2f * (float)rnd.NextDouble()), Jump = 1.3f + 0.25f * (float)rnd.NextDouble(),
              Gap = 0.3f + 0.3f * (float)rnd.NextDouble(), JumpsLeft = 5 + rnd.Next(3)
            });
        }
      }
      for (int i = dolphins.Count - 1; i >= 0; i--)
      {
        var d = dolphins[i];
        d.S += d.Speed * dt;
        if (d.Delay > 0) { d.Delay -= dt; continue; }
        d.T += dt;
        if (!d.Up && d.T >= d.Gap)
        {
          if (d.JumpsLeft-- <= 0) { dolphins.RemoveAt(i); continue; }
          d.Up = true; d.T = 0; d.Height = 8f + 6f * Clamp(energy, 0, 1);        // louder music, bigger leaps
          splashes.Add(new Splash { P = World(DolphinAt(d, 0.04f)) });
        }
        else if (d.Up && d.T >= d.Jump) { d.Up = false; d.T = 0; splashes.Add(new Splash { P = World(DolphinAt(d, 0.96f)) }); }
        if (d.S < carS - 30 || !CoastHere((long)(d.S / Step) + 8)) dolphins.RemoveAt(i);
      }
      for (int i = splashes.Count - 1; i >= 0; i--) { splashes[i].Age += dt; if (splashes[i].Age > 0.7f * (float)Math.Sqrt(splashes[i].Big)) splashes.RemoveAt(i); }
    }

    // Body centre at fraction u of the current leap (the arc starts and ends a little under the surface).
    V3 DolphinAt(Dolphin d, float u)
    {
      Pose(Math.Max(carS - 60, d.S + (u - (d.Up ? d.T / d.Jump : 1)) * d.Speed * d.Jump), out V3 p, out float hd);
      var c = p + Right(hd) * d.Lat;
      return new V3(c.X, SeaY - 1.6f + (d.Height + 1.6f) * (float)Math.Sin(Math.PI * u), c.Z);
    }
    V3 World(V3 p) => new V3(p.X + (float)originX, p.Y, p.Z + (float)originZ);

    static readonly float[] DolT = { -1.3f, -1.0f, -0.55f, -0.05f, 0.45f, 0.85f, 1.15f };
    static readonly float[] DolR = { 0.05f, 0.13f, 0.27f, 0.33f, 0.28f, 0.15f, 0.07f };
    readonly V3[,] dolRing = new V3[7, 6];

    void DrawDolphins()
    {
      if (dolphins.Count == 0 && splashes.Count == 0) return;
      bool outline = Preset == 1;
      int body = outline ? 0 : Preset == 2 ? Surface.Rgb(165, 140, 175) : Surface.Rgb(120, 146, 205);
      int belly = outline ? 0 : Preset == 2 ? Surface.Rgb(235, 205, 210) : Surface.Rgb(190, 205, 235);
      int edge = outline ? Neon(0.55f, 1f) : 0;
      foreach (var d in dolphins)
      {
        if (!d.Up || d.Delay > 0) continue;
        float u = d.T / d.Jump;
        var c = DolphinAt(d, u);
        float slope = (d.Height + 1.6f) * (float)Math.PI * (float)Math.Cos(Math.PI * u) / (d.Speed * 0.6f * d.Jump);   // steeper than the real path: reads better
        float pitch = (float)Math.Atan(slope);
        Pose(Math.Max(carS - 60, d.S), out _, out float dh); dh += Math.Sign(d.Lat) * 0.55f; var hf = Fwd(dh); var r = Right(dh);      // angled a little out to sea: shows their flanks
        var f = hf * (float)Math.Cos(pitch) + Up * (float)Math.Sin(pitch);
        var up = V3.Cross(f, r).Norm(); if (up.Y < 0) up = up * -1;
        DrawCetacean(c, f, r, up, 2.7f, body, belly, edge, 1f);
      }
      // splashes: a spreading ring and a few drops thrown up
      foreach (var sp in splashes)
      {
        float k = sp.Age / (0.7f * (float)Math.Sqrt(sp.Big));
        int col = Surface.Scale(Preset == 2 ? Surface.Rgb(255, 225, 200) : Surface.Rgb(200, 230, 255), (int)(255 * (1 - k)));
        if (k >= 1) continue;
        float rad = (0.4f + 2.2f * k) * sp.Big;
        var p0 = new V3(sp.P.X - (float)originX, SeaY + 0.05f, sp.P.Z - (float)originZ);
        for (int j = 0; j < 10; j++)
        {
          double a0 = j * Math.PI / 5, a1 = (j + 0.7) * Math.PI / 5;
          r3.Line(p0 + new V3((float)Math.Cos(a0) * rad, 0, (float)Math.Sin(a0) * rad), p0 + new V3((float)Math.Cos(a1) * rad, 0, (float)Math.Sin(a1) * rad), col);
          float h = 2.2f * sp.Big * k * (1 - k) * 4 * (0.6f + 0.4f * Hash01((uint)j * 31u + (uint)(sp.P.X * 10)));
          var dropDir = new V3((float)Math.Cos(a0 + 0.3), 0, (float)Math.Sin(a0 + 0.3));
          var dp = p0 + dropDir * (rad * 0.6f) + Up * h;
          r3.Line(dp, dp + Up * (0.25f * sp.Big), col);
        }
      }
    }

    sealed class Blimp { public double X, Z; public float Y, Heading, Age; }
    readonly List<Blimp> blimps = new List<Blimp>();
    float blimpTimer = 1f;
    Sign ledSign; int ledSecond = -1, ledDur = -1;

    void UpdateBlimps(float dt)
    {
      blimpTimer -= dt;
      if (blimpTimer <= 0 && blimps.Count < 3)
      {
        blimpTimer = 14f + (float)rnd.NextDouble() * 10f;
        double at = carS + 950 + rnd.NextDouble() * 150;                    // far out: they loom in from the horizon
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
      float bs = ViewDist * 1.6f, be = ViewDist * 6f;                        // still clear 1 km out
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

    // ---------------- tyre smoke: solid 3D sawtooth wedges on the road, growing away from the tyre ----------------
    struct SmokePt { public double X, Z, Odo; public float Y, Age, OX, OZ, Big; public bool On; }   // Big: spike scale (outer wheel in a hard turn); Odo: distance the tyre had travelled
    readonly List<SmokePt>[] smokeTr = { new List<SmokePt>(), new List<SmokePt>() };
    const float SmokeLife = 3f;                         // twice as long a trail
    readonly V3[] smokeWheel = new V3[2]; readonly bool[] smokeLive = new bool[2]; readonly double[] smokeOdo = new double[2];

    // The wheel on the outside of the slide throws bigger spikes the harder the car turns; the inner one a bit smaller.
    float SpikeScale(int w)
    {
      float k = Clamp(Math.Abs(drift) / 0.62f, 0, 1);
      bool outer = (w == 0 ? -1 : 1) == -Math.Sign(drift);
      return outer ? 1 + 0.45f * k : 1 - 0.15f * k;
    }

    void AddSmoke(int w, V3 p, bool on)
    {
      var list = smokeTr[w];
      smokeWheel[w] = p; smokeLive[w] = on;
      double X = p.X + originX, Z = p.Z + originZ;
      if (list.Count > 0)
      {
        var last = list[list.Count - 1];
        double dx = X - last.X, dz = Z - last.Z;
        if (dx * dx + dz * dz < 0.12) return;                        // a tooth every ~0.35 m
        if (!on && !last.On) return;
      }
      var outDir = carR * (-Math.Sign(drift == 0 ? 1 : drift));     // blows to the outside of the drift
      double odo = list.Count > 0 ? list[list.Count - 1].Odo + Math.Sqrt((X - list[list.Count - 1].X) * (X - list[list.Count - 1].X) + (Z - list[list.Count - 1].Z) * (Z - list[list.Count - 1].Z)) : smokeOdo[w];
      list.Add(new SmokePt { X = X, Z = Z, Odo = odo, Y = p.Y + 0.01f, OX = outDir.X, OZ = outDir.Z, On = on, Big = SpikeScale(w) });
      if (list.Count > 400) list.RemoveAt(0);
    }

    void UpdateSmoke(float dt)
    {
      foreach (var list in smokeTr)
      {
        for (int i = 0; i < list.Count; i++) { var p = list[i]; p.Age += dt; list[i] = p; }      // stays on the road
        int drop = 0; while (drop < list.Count && list[drop].Age > SmokeLife) drop++;
        if (drop > 0) list.RemoveRange(0, drop);
      }
    }

    readonly float[] rx = new float[4], ry = new float[4];


    readonly List<V3> sawPos = new List<V3>(); readonly List<double> sawOdo = new List<double>();
    readonly List<float> sawAge = new List<float>(), sawBig = new List<float>(); readonly List<bool> sawOn = new List<bool>();
    const float ToothLen = 0.4f;                                         // teeth evenly spaced along the trail

    void DrawSmokeRibbons(AudioData a)
    {
      int edge, core;
      switch (Preset)
      {
        case 1: edge = Neon(0.33f, 1f); core = 0; break;                         // black wedges, neon edges
        case 2: edge = Surface.Rgb(150, 95, 120); core = Surface.Rgb(250, 228, 222); break;
        default: edge = Surface.Rgb(110, 85, 190); core = Surface.Rgb(225, 216, 255); break;
      }
      for (int w = 0; w < 2; w++)
      {
        var list = smokeTr[w];
        if (list.Count == 0) continue;
        // polyline from the tyre backwards, each point tagged with the tyre's odometer reading there
        sawPos.Clear(); sawOdo.Clear(); sawAge.Clear(); sawBig.Clear(); sawOn.Clear();
        var last = list[list.Count - 1];
        var lw = SmokeWorld(last); var dw = smokeWheel[w] - lw; dw.Y = 0;
        double wheelOdo = last.Odo + dw.Length();
        smokeOdo[w] = wheelOdo;
        sawPos.Add(smokeWheel[w]); sawOdo.Add(wheelOdo); sawAge.Add(0); sawBig.Add(SpikeScale(w)); sawOn.Add(smokeLive[w]);
        for (int i = list.Count - 1; i >= 0; i--) { sawPos.Add(SmokeWorld(list[i])); sawOdo.Add(list[i].Odo); sawAge.Add(list[i].Age); sawBig.Add(list[i].Big); sawOn.Add(list[i].On); }
        // teeth sit at fixed odometer marks, so each keeps its own random shape from frame to frame
        int seg = 0;
        long k = (long)Math.Floor(wheelOdo / ToothLen) - 1;
        double oldest = sawOdo[sawOdo.Count - 1];
        while (k * ToothLen >= oldest)
        {
          double o1 = (k + 1) * ToothLen, o0 = k * ToothLen;          // o1 nearer the tyre
          if (!SawAt(o1, ref seg, out V3 pn, out _, out _, out bool on1)) break;
          int seg2 = seg;
          if (!SawAt(o0, ref seg2, out V3 pf, out float ageF, out float bigF, out bool on0)) break;
          if (on1 && on0) DrawTooth(pn, pf, (float)(wheelOdo - o1), (float)(wheelOdo - o0), ageF, bigF, (uint)k * 2654435761u + (uint)w * 40503u, core, edge);
          k--;
        }
      }
    }

    // Position on the trail polyline at a given odometer reading (searching from segment 'seg' backwards in time).
    bool SawAt(double odo, ref int seg, out V3 pos, out float age, out float big, out bool on)
    {
      pos = default; age = 0; big = 1; on = false;
      while (seg < sawPos.Count - 1 && sawOdo[seg + 1] > odo) seg++;
      if (seg >= sawPos.Count - 1) return false;
      double oa = sawOdo[seg], ob = sawOdo[seg + 1];
      float t = oa - ob > 1e-6 ? (float)((oa - odo) / (oa - ob)) : 0;
      t = Clamp(t, 0, 1);
      pos = sawPos[seg] + (sawPos[seg + 1] - sawPos[seg]) * t;
      age = sawAge[seg] + (sawAge[seg + 1] - sawAge[seg]) * t;
      big = sawBig[seg] + (sawBig[seg + 1] - sawBig[seg]) * t;
      var ab = sawPos[seg + 1] - sawPos[seg]; ab.Y = 0;
      on = sawOn[seg] && sawOn[seg + 1] && ab.Length() < 4f;
      return true;
    }

    readonly V3[] tooth = new V3[4];

    readonly float[] tpx = new float[6], tpy = new float[6], tpz = new float[6];

    // One spike on the road, drawn flat in a single colour (no shading): low at the tyre end, rising to a
    // peak that leans a random way, then a sheer drop. Keeps growing all its life, then dissolves away.
    void DrawTooth(V3 pn, V3 wo, float d0, float d1, float age, float big, uint seed, int core, int edge)
    {
      var seg = wo - pn; seg.Y = 0; float len = seg.Length(); if (len < 1e-3f) return;
      float t = age / SmokeLife;
      float alpha = t < 0.6f ? 1.2f : 1.2f * (1 - (t - 0.6f) / 0.4f);   // dissipates at the end
      if (alpha <= 0.03f) return;
      float r1 = Hash01(seed), r2 = Hash01(seed ^ 0x9E3779B9u), r3s = Hash01(seed * 7u + 13u);
      float grow = d1 / (d1 + 4f);                                       // ~0 at the tyre, still growing far back
      float size = (0.6f + 0.8f * r1) * big;
      float hPeak = (0.01f + 1.9f * grow) * size / 1.5f, hLow = hPeak * 0.15f;
      float wn = (0.015f + 0.75f * d0 / (d0 + 4f)) / 1.5f, wf = (0.015f + 0.75f * grow) / 1.5f;
      var fwd = seg * (1f / len); var side = new V3(-fwd.Z, 0, fwd.X); var up = new V3(0, 1, 0);
      float leanS = (r2 - 0.5f) * 1.1f, leanF = (r3s - 0.5f) * 0.9f;
      V3 a1 = pn - side * wn, a2 = pn + side * wn, b1 = wo - side * wf, b2 = wo + side * wf;
      V3 nLow = pn + up * hLow, peak = wo + up * hPeak + side * (leanS * hPeak) + fwd * (leanF * hPeak);
      // fade out instead of filling the lens as it passes the camera
      if (!r3.Project(peak, out _, out _, out float cz)) return;
      alpha *= Clamp((cz - 0.8f) / 1f, 0, 1);
      if (alpha <= 0.03f) return;
      // 0 a1, 1 a2, 2 b1, 3 b2, 4 nLow, 5 peak
      if (!P6(0, a1) || !P6(1, a2) || !P6(2, b1) || !P6(3, b2) || !P6(4, nLow) || !P6(5, peak)) return;
      FlatTri(0, 4, 5, core, alpha); FlatTri(0, 5, 2, core, alpha);       // one side
      FlatTri(4, 1, 3, core, alpha); FlatTri(4, 3, 5, core, alpha);       // other side
      FlatTri(2, 5, 3, core, alpha); FlatTri(1, 4, 0, core, alpha);       // back and front
    }

    bool P6(int i, V3 p)
    {
      if (!r3.Project(p, out tpx[i], out tpy[i], out float z) || z < 0.3f) return false;
      tpz[i] = 1f / z; return true;
    }

    void FlatTri(int a, int b, int c, int color, float alpha) =>
      r3.DitherTriangle(tpx[a], tpy[a], tpx[b], tpy[b], tpx[c], tpy[c], Math.Max(tpz[a], Math.Max(tpz[b], tpz[c])), color, alpha);

    V3 SmokeWorld(SmokePt p)
    {
      float sp = 0.35f * p.Age * p.Age;                                  // edges out to the outside of the drift
      return new V3((float)(p.X - originX + p.OX * sp), p.Y, (float)(p.Z - originZ + p.OZ * sp));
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
        bool onGround = wp.Y - carP.Y < 0.08f + 2f * Math.Abs(carPitch) && Math.Abs(drift) > 0.08f;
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
            float floor = carP.Y + 0.04f - carPitch * V3.Dot(carP - p[i], new V3(carF.X, 0, carF.Z));
            if (p[i].Y < floor) { p[i] = new V3(p[i].X, floor, p[i].Z); }
          }
          for (int it = 0; it < 10; it++)
          {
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
      }
      ropeInit = true;
    }

    V3[] ropeSmooth = new V3[0], ropeEase = new V3[0], ropeEase2 = new V3[0];
    void DrawRope()
    {
      if (carModel == null || !ropeInit) return;
      int baseCol = Preset == 1 ? Neon(0f) : Surface.Rgb(255, 30, 50);
      for (int sd = 0; sd < 2; sd++)
      {
        // ease out kinks first (two passes of neighbour averaging, the pinned end stays put),
        // then a smooth curve through the points (Catmull-Rom, 6 pieces per link)
        if (ropeEase.Length < RopeN) { ropeEase = new V3[RopeN]; ropeEase2 = new V3[RopeN]; }
        var src = rope[sd];
        for (int pass = 0; pass < 2; pass++)
        {
          var dst = pass == 0 ? ropeEase : ropeEase2;
          dst[0] = src[0]; dst[RopeN - 1] = src[RopeN - 1];
          for (int i = 1; i < RopeN - 1; i++) dst[i] = (src[i - 1] + src[i] * 2f + src[i + 1]) * 0.25f;
          src = dst;
        }
        var raw = src;
        const int Div = 6;
        int n = (RopeN - 1) * Div + 1;
        if (ropeSmooth.Length < n) ropeSmooth = new V3[n];
        var p = ropeSmooth;
        for (int j = 0; j < RopeN - 1; j++)
        {
          V3 q0 = raw[Math.Max(0, j - 1)], q1 = raw[j], q2 = raw[j + 1], q3 = raw[Math.Min(RopeN - 1, j + 2)];
          for (int d = 0; d < Div; d++)
          {
            float t = d / (float)Div, t2 = t * t, t3 = t2 * t;
            p[j * Div + d] = (q1 * 2f + (q2 - q0) * t + (q0 * 2f - q1 * 5f + q2 * 4f - q3) * t2 + (q1 * 3f - q0 - q2 * 3f + q3) * t3) * 0.5f;
          }
        }
        p[n - 1] = raw[RopeN - 1];
        for (int i = 1; i < n; i++)
        {
          // clip each piece at a plane just in front of the lens, so the trail runs right off the screen
          // instead of stopping short where it passes the camera
          V3 a = p[i - 1], b = p[i];
          r3.Project(a, out _, out _, out float za); r3.Project(b, out _, out _, out float zb);
          const float Zc = 0.35f;
          if (za < Zc && zb < Zc) continue;
          if (za < Zc) { a = a + (b - a) * ((Zc - za) / (zb - za)); za = Zc; }
          else if (zb < Zc) { b = a + (b - a) * ((Zc - za) / (zb - za)); zb = Zc; }
          float f = (1 - 0.75f * i / n) * Clamp((Math.Min(za, zb) - Zc) / 1.2f, 0.35f, 1f);   // softer where it sweeps past the lens
          int c = Surface.Scale(baseCol, (int)(255 * f));
          // constant thickness on screen: offsets of one pixel at each end's own depth
          int px = (int)Math.Max(1, Math.Min(4, 0.05f * r3.F / Math.Max(Math.Min(za, zb), 2f)));
          float ua = za / r3.F, ub = zb / r3.F;
          for (int k = -px; k <= px; k++)
          {
            float t = Math.Abs(k) / (float)(px + 1);
            int cc = k == 0 ? Surface.AddSat(c, Surface.Scale(Surface.Rgb(255, 170, 180), (int)(160 * f))) : Surface.Scale(c, (int)(230 * (1 - t)));
            r3.Line(a + new V3(0, k * ua, 0), b + new V3(0, k * ub, 0), cc);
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
      s = surf; ncmd = 0;
      int size = s.W * s.H, w = s.W;
      if (depth.Length != size || Tag.Length != size) { depth = new float[size]; Tag = new byte[size]; }
      else Rows(0, s.H, (a, b) => { Array.Clear(depth, a * w, (b - a) * w); Array.Clear(Tag, a * w, (b - a) * w); });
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
      Flush();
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
      int front = 0;
      for (int i = 0; i < n; i++) { cin[i] = ToCam(world[i]); if (cin[i].Z >= Near) front++; }
      if (front == 0) return;
      int m = 0;
      if (front == n) for (; m < n; m++) cout[m] = cin[m];
      else
        for (int i = 0; i < n; i++)   // near-plane clip (Sutherland-Hodgman)
        {
          V3 a = cin[i], b = cin[(i + 1) % n];
          bool ia = a.Z >= Near, ib = b.Z >= Near;
          if (ia) cout[m++] = a;
          if (ia != ib) { float t = (Near - a.Z) / (b.Z - a.Z); cout[m++] = a + (b - a) * t; }
        }
      if (m >= 3)
      {
        int c = color; float zsum = 0, left = float.MaxValue, right = float.MinValue, top = float.MaxValue, bottom = float.MinValue;
        for (int i = 0; i < m; i++)
        {
          float iz = sz[i] = 1f / cout[i].Z, x = sx[i] = Cx + cout[i].X * iz * F, y = sy[i] = Cy - cout[i].Y * iz * F; zsum += cout[i].Z;
          if (x < left) left = x; if (x > right) right = x; if (y < top) top = y; if (y > bottom) bottom = y;
        }
        if (right > -2 && left < s.W + 2 && bottom > -2 && top < s.H + 2)       // anything of it on the screen?
        {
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
      }
      if (outline == 0) return;
      if (front == n && n >= 3) for (int i = 0; i < n; i++) { int j = i + 1 == n ? 0 : i + 1; ScreenLine(sx[i], sy[i], sz[i], sx[j], sy[j], sz[j], outline); }
      else for (int i = 0; i < n; i++) Line(world[i], world[(i + 1) % n], outline);
    }

    // Narrows a row to the part inside the triangle (one pixel generous; the loops still test each
    // pixel). w0/w1 are the edge weights at x0, e0/e1 how much they change per pixel.
    static bool Span(float w0, float w1, float e0, float e1, ref int x0, ref int x1)
    {
      float lo = 0, hi = x1 - x0;
      if (!Cut(w0, e0, ref lo, ref hi) || !Cut(w1, e1, ref lo, ref hi) || !Cut(1 - w0 - w1, -e0 - e1, ref lo, ref hi)) return false;
      int s = x0;
      x0 = Math.Max(s, s + (int)lo - 1); x1 = Math.Min(x1, s + (int)hi + 2);
      return x0 <= x1;
    }
    static bool Cut(float w, float e, ref float lo, ref float hi)
    {
      if (e > 1e-12f) { float k = -w / e; if (k > lo) lo = k; }
      else if (e < -1e-12f) { float k = -w / e; if (k < hi) hi = k; }
      else return w >= -1e-4f;
      return lo <= hi + 2;
    }

    void Tri(int a, int b, int c, int color)
    {
      ref var m = ref Next();
      m.Kind = 0; m.Color = color; m.Tag = WriteTag;
      m.x0 = sx[a]; m.x1 = sx[b]; m.x2 = sx[c]; m.y0 = sy[a]; m.y1 = sy[b]; m.y2 = sy[c]; m.z0 = sz[a]; m.z1 = sz[b]; m.z2 = sz[c];
      if (!Bound(ref m)) ncmd--;
    }

    // ---- deferred drawing: triangles and lines are queued, then drawn in order by several threads,
    // each looking after its own bands of rows. Anything that reads or paints the picture directly flushes first.
    struct Cmd
    {
      public int Kind, Color, Top, Bottom, Left, Right;                       // 0 flat triangle, 1 textured triangle, 2 line, 3 pool of light, 4 dithered triangle, -1 nothing
      public byte Tag; public bool OutlineOnly;
      public float x0, y0, z0, x1, y1, z1, x2, y2, z2, u0, v0, u1, v1, u2, v2, Area;
      public int[] Tex; public int Tw, Th, Fk, Shade, Flat, Glow, Tint, Fog;
    }
    Cmd[] cmds = new Cmd[4096]; int ncmd;
    ref Cmd Next() { if (ncmd == cmds.Length) Array.Resize(ref cmds, ncmd * 2); cmds[ncmd].Tex = null; return ref cmds[ncmd++]; }
    // Works out the part of the screen a triangle covers; false when there is nothing to see.
    bool Bound(ref Cmd m)
    {
      m.Area = (m.x1 - m.x0) * (m.y2 - m.y0) - (m.x2 - m.x0) * (m.y1 - m.y0);
      float l = Math.Min(m.x0, Math.Min(m.x1, m.x2)), r = Math.Max(m.x0, Math.Max(m.x1, m.x2)), t = Math.Min(m.y0, Math.Min(m.y1, m.y2)), b = Math.Max(m.y0, Math.Max(m.y1, m.y2));
      m.Left = Math.Max(0, (int)Math.Floor(l)); m.Right = Math.Min(s.W - 1, (int)Math.Ceiling(r));
      m.Top = Math.Max(0, (int)Math.Floor(t)); m.Bottom = Math.Min(s.H - 1, (int)Math.Ceiling(b));
      if (Math.Abs(m.Area) < 1e-3f || m.Left > m.Right || m.Top > m.Bottom) return false;
      // slips between the pixel centres (most of a detailed car, on a small picture)
      return Math.Ceiling(l - 0.52f) <= Math.Floor(r - 0.48f) && Math.Ceiling(t - 0.52f) <= Math.Floor(b - 0.48f);
    }

    // For big models: sets aside n commands, to be filled in (ModelTriAt) from several threads. The order stays that of the slots.
    public int Reserve(int n)
    {
      while (ncmd + n > cmds.Length) Array.Resize(ref cmds, cmds.Length * 2);
      int at = ncmd; ncmd += n; return at;
    }
    public static void Chunks(int n, Action<int, int> part)
    {
      const int Size = 256; int k = (n + Size - 1) / Size;
      if (k <= 1) { part(0, n); return; }
      System.Threading.Tasks.Parallel.For(0, k, threads, i => part(i * Size, Math.Min(n, (i + 1) * Size)));
    }

    static readonly System.Threading.Tasks.ParallelOptions threads = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(12, Environment.ProcessorCount * 3 / 4)) };
    public static void Rows(int from, int to, Action<int, int> band, int worthIt = 200)
    {
      int n = to - from; if (n <= 0) return;
      int bands = n >= worthIt ? 32 : 1;
      if (bands == 1) { band(from, to); return; }
      System.Threading.Tasks.Parallel.For(0, bands, threads, b => band(from + n * b / bands, from + n * (b + 1) / bands));
    }

    const int Bands = 32;
    readonly int[] binEnd = new int[Bands + 1]; int[] bin = new int[8192];
    public void Flush()
    {
      if (ncmd == 0) return;
      int H = s.H, n = ncmd;
      if (n < 12 || H < 200) { for (int k = 0; k < n; k++) Run(k, 0, H); ncmd = 0; return; }
      // sort the commands into the bands of rows they touch, in order, so each band only looks at its own
      Array.Clear(binEnd, 0, binEnd.Length);
      for (int k = 0; k < n; k++)
        if (InBands(k, H, out int a, out int b)) for (int i = a; i <= b; i++) binEnd[i + 1]++;
      for (int i = 1; i <= Bands; i++) binEnd[i] += binEnd[i - 1];
      int total = binEnd[Bands]; if (bin.Length < total) bin = new int[total * 2];
      for (int i = Bands; i > 0; i--) binEnd[i] = binEnd[i - 1];
      for (int k = 0; k < n; k++)
        if (InBands(k, H, out int a, out int b)) for (int i = a; i <= b; i++) bin[binEnd[i + 1]++] = k;
      binEnd[0] = 0;
      System.Threading.Tasks.Parallel.For(0, Bands, threads, i =>
      {
        int from = H * i / Bands, to = H * (i + 1) / Bands;
        for (int j = binEnd[i]; j < binEnd[i + 1]; j++) Run(bin[j], from, to);
      });
      ncmd = 0;
    }
    bool InBands(int k, int H, out int a, out int b)
    {
      ref var m = ref cmds[k]; a = b = 0;
      if (m.Kind < 0 || m.Bottom < 0 || m.Top >= H) return false;
      a = Math.Max(0, m.Top) * Bands / H; b = Math.Min(H - 1, m.Bottom) * Bands / H;   // the band a row is in, or one before it
      while (H * (a + 1) / Bands <= m.Top) a++;
      while (b + 1 < Bands && H * (b + 1) / Bands <= m.Bottom) b++;
      return true;
    }

    unsafe void Run(int k, int from, int to)
    {
      ref var m = ref cmds[k];
      int a = Math.Max(m.Top, from), b = Math.Min(m.Bottom, to - 1);
      fixed (int* px = s.Px) fixed (float* dp = depth) fixed (byte* tg = Tag)
        switch (m.Kind)
        {
          case 0: RunTri(ref m, a, b, px, dp, tg); break;
          case 1: RunTex(ref m, a, b, px, dp); break;
          case 2: RunLine(ref m, from, to, px, dp); break;
          case 3: RunLight(ref m, a, b, px, dp); break;
          case 4: RunDither(ref m, a, b, px, dp); break;
        }
    }

    unsafe void RunTri(ref Cmd c, int y0, int y1, int* px, float* dp, byte* tg)
    {
      int x0 = c.Left, x1 = c.Right, color = c.Color, W = s.W; byte tag = c.Tag;
      float inv = 1f / c.Area, z0 = c.z0, z1 = c.z1, z2 = c.z2;
      float e0x = (c.y1 - c.y2) * inv, e1x = (c.y2 - c.y0) * inv;
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f, pxs = x0 + 0.5f;
        float w0 = ((c.x1 - pxs) * (c.y2 - py) - (c.x2 - pxs) * (c.y1 - py)) * inv;
        float w1 = ((c.x2 - pxs) * (c.y0 - py) - (c.x0 - pxs) * (c.y2 - py)) * inv;
        int xs = x0, xe = x1;
        if (!Span(w0, w1, e0x, e1x, ref xs, ref xe)) continue;
        w0 += e0x * (xs - x0); w1 += e1x * (xs - x0);
        int i = y * W + xs, end = y * W + xe;
        for (; i <= end; i++, w0 += e0x, w1 += e1x)
        {
          float w2 = 1 - w0 - w1;
          if (w0 < 0 || w1 < 0 || w2 < 0) continue;
          float iz = w0 * z0 + w1 * z1 + w2 * z2;
          if (iz <= dp[i]) continue;
          dp[i] = iz; px[i] = color; tg[i] = tag;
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
      ref var m = ref Next();
      ModelCmd(ref m, wa, wb, wc, au, av, bu, bv, cu, cv, tex, tw, th, flat, shade, outlineOnly, glowRed, ModelTint);
      if (m.Kind < 0) ncmd--;
    }
    // The same into a slot from Reserve; safe from several threads.
    public void ModelTriAt(int slot, V3 wa, V3 wb, V3 wc, float au, float av, float bu, float bv, float cu, float cv, int[] tex, int tw, int th, int flat, int shade, int glowRed, int tint) =>
      ModelCmd(ref cmds[slot], wa, wb, wc, au, av, bu, bv, cu, cv, tex, tw, th, flat, shade, false, glowRed, tint);

    void ModelCmd(ref Cmd m, V3 wa, V3 wb, V3 wc, float au, float av, float bu, float bv, float cu, float cv, int[] tex, int tw, int th, int flat, int shade, bool outlineOnly, int glowRed, int tint)
    {
      var ca = ToCam(wa); var cb = ToCam(wb); var cc = ToCam(wc);
      m.Kind = -1; m.Tex = null;
      if (ca.Z < Near || cb.Z < Near || cc.Z < Near) return;
      m.z0 = 1f / ca.Z; m.x0 = Cx + ca.X * m.z0 * F; m.y0 = Cy - ca.Y * m.z0 * F;
      m.z1 = 1f / cb.Z; m.x1 = Cx + cb.X * m.z1 * F; m.y1 = Cy - cb.Y * m.z1 * F;
      m.z2 = 1f / cc.Z; m.x2 = Cx + cc.X * m.z2 * F; m.y2 = Cy - cc.Y * m.z2 * F;
      if (!Bound(ref m)) return;
      m.u0 = au * m.z0; m.v0 = av * m.z0; m.u1 = bu * m.z1; m.v1 = bv * m.z1; m.u2 = cu * m.z2; m.v2 = cv * m.z2;
      float fz = Math.Max(0, Math.Min(1, ((ca.Z + cb.Z + cc.Z) / 3 - FogStart) / (FogEnd - FogStart)));
      m.Kind = 1; m.Tex = tex; m.Tw = tw; m.Th = th; m.Fk = (int)(fz * 256); m.Fog = Fog; m.OutlineOnly = outlineOnly;
      m.Shade = shade; m.Flat = flat; m.Glow = glowRed; m.Tint = tint;
    }
    public int ModelTint;                              // added to every model pixel (tunnel lamps on the car)
    public byte[] Tag = new byte[1]; public byte WriteTag;   // which pixels show water (for the sun's reflection)

    // Additive light pool: a fan from a bright centre to a dark rim, depth-tested but not written,
    // so it brightens whatever surface it lies on (floor, wall) and is hidden by anything in front.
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
      ref var m = ref Next(); V3 p = lcOut[ia], q = lcOut[ib], r = lcOut[ic];
      m.Kind = 3; m.Color = color;
      m.z0 = 1f / p.Z; m.x0 = Cx + p.X * m.z0 * F; m.y0 = Cy - p.Y * m.z0 * F; m.u0 = lkOut[ia] * m.z0;
      m.z1 = 1f / q.Z; m.x1 = Cx + q.X * m.z1 * F; m.y1 = Cy - q.Y * m.z1 * F; m.u1 = lkOut[ib] * m.z1;
      m.z2 = 1f / r.Z; m.x2 = Cx + r.X * m.z2 * F; m.y2 = Cy - r.Y * m.z2 * F; m.u2 = lkOut[ic] * m.z2;
      if (!Bound(ref m)) ncmd--;
    }

    unsafe void RunLight(ref Cmd c, int y0, int y1, int* px, float* dp)
    {
      float ax = c.x0, ay = c.y0, bx = c.x1, by = c.y1, cx = c.x2, cy = c.y2, inv = 1f / c.Area, z0 = c.z0, z1 = c.z1, z2 = c.z2; int W = s.W, color = c.Color;
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f, cpy = cy - py, bpy = by - py, apy = ay - py, p0 = c.Left + 0.5f;
        int xs = c.Left, xe = c.Right;
        if (!Span(((bx - p0) * cpy - (cx - p0) * bpy) * inv, ((cx - p0) * apy - (ax - p0) * cpy) * inv, (by - cy) * inv, (cy - ay) * inv, ref xs, ref xe)) continue;
        for (int x = xs; x <= xe; x++)
        {
          float pxs = x + 0.5f;
          float w0 = ((bx - pxs) * cpy - (cx - pxs) * bpy) * inv;
          float w1 = ((cx - pxs) * apy - (ax - pxs) * cpy) * inv;
          float w2 = 1 - w0 - w1;
          if (w0 < 0 || w1 < 0 || w2 < 0) continue;
          float iz = w0 * z0 + w1 * z1 + w2 * z2;
          int i = y * W + x;
          if (iz < dp[i] * 0.995f) continue;                       // behind something (small bias: the surface it lies on)
          float k = (w0 * c.u0 + w1 * c.u1 + w2 * c.u2) / iz;       // perspective-correct centre weight
          if (k <= 0) continue;
          k = k * k;                                               // soft falloff to the rim
          px[i] = Surface.AddSat(px[i], Surface.Scale(color, (int)(Math.Min(1f, k) * 256)));
        }
      }
    }

    void TexTri(int a, int b, int c, int[] tex, int tw, int th, float fog, bool outlineOnly)
    {
      ref var m = ref Next();
      m.Kind = 1; m.Tex = tex; m.Tw = tw; m.Th = th; m.Fk = (int)(fog * 256); m.Fog = Fog; m.OutlineOnly = outlineOnly;
      m.Shade = 256; m.Flat = -1; m.Glow = 0; m.Tint = ModelTint;
      m.x0 = tx[a]; m.x1 = tx[b]; m.x2 = tx[c]; m.y0 = ty[a]; m.y1 = ty[b]; m.y2 = ty[c]; m.z0 = tz[a]; m.z1 = tz[b]; m.z2 = tz[c];
      m.u0 = tu[a]; m.u1 = tu[b]; m.u2 = tu[c]; m.v0 = tv[a]; m.v1 = tv[b]; m.v2 = tv[c];
      if (!Bound(ref m)) ncmd--;
    }

    static int Wrap(float v, int n) { int i = (int)v; if (i > v) i--; if ((uint)i < (uint)n) return i; i %= n; return i < 0 ? i + n : i; }   // repeats

    unsafe void RunTex(ref Cmd c, int y0, int y1, int* px, float* dp)
    {
      float ax = c.x0, ay = c.y0, bx = c.x1, by = c.y1, cx = c.x2, cy = c.y2, inv = 1f / c.Area, z0 = c.z0, z1 = c.z1, z2 = c.z2;
      float u0 = c.u0, u1 = c.u1, u2 = c.u2, v0 = c.v0, v1 = c.v1, v2 = c.v2;
      int W = s.W, tw = c.Tw, th = c.Th, fk = c.Fk, fog = c.Fog, shade = c.Shade, tint = c.Tint, glow = c.Glow, flat = c.Flat; var tex = c.Tex; bool outlineOnly = c.OutlineOnly;
      if (tex == null && glow <= 0 && !outlineOnly && flat != -2)                          // one colour all over: work it out once
      {
        if (shade != 256) flat = Surface.Scale(flat, shade);
        if (tint != 0) flat = Surface.AddSat(flat, tint);
        flat = Surface.Lerp(flat, fog, fk); shade = 256; tint = 0; fk = 0;
      }
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f, cpy = cy - py, bpy = by - py, apy = ay - py, p0 = c.Left + 0.5f;
        int xs = c.Left, xe = c.Right;
        if (!Span(((bx - p0) * cpy - (cx - p0) * bpy) * inv, ((cx - p0) * apy - (ax - p0) * cpy) * inv, (by - cy) * inv, (cy - ay) * inv, ref xs, ref xe)) continue;
        for (int x = xs; x <= xe; x++)
        {
          float pxs = x + 0.5f;
          float w0 = ((bx - pxs) * cpy - (cx - pxs) * bpy) * inv;
          float w1 = ((cx - pxs) * apy - (ax - pxs) * cpy) * inv;
          float w2 = 1 - w0 - w1;
          if (w0 < 0 || w1 < 0 || w2 < 0) continue;
          float iz = w0 * z0 + w1 * z1 + w2 * z2;
          int i = y * W + x;
          if (iz <= dp[i]) continue;
          int t;
          if (tex == null)
          {
            if (flat == -2) { dp[i] = iz; continue; }                                     // depth only (hidden-line wireframe)
            t = flat;
          }
          else
          {
            float uu = (w0 * u0 + w1 * u1 + w2 * u2) / iz, vv = (w0 * v0 + w1 * v1 + w2 * v2) / iz;
            int texel = tex[Wrap(vv * th, th) * tw + Wrap(uu * tw, tw)];
            if (((uint)texel >> 24) < 100) continue;                                      // alpha-cut
            t = texel & 0xFFFFFF;
          }
          // lit tail lights: red-dominant texels become emissive (no shading, no fog)
          if (glow > 0)
          {
            int r = (t >> 16) & 255, g = (t >> 8) & 255, bl = t & 255;
            if (r > 70 && r > g * 2.6f && r > bl * 2.2f)
            {
              dp[i] = iz;
              px[i] = Surface.Rgb(Math.Min(255, r * glow / 160 + 40), Math.Min(255, g * glow / 256 + 10), Math.Min(255, bl * glow / 256 + 20));
              continue;
            }
          }
          if (shade != 256) t = Surface.Scale(t, shade);
          if (tint != 0) t = Surface.AddSat(t, tint);
          dp[i] = iz;
          if (outlineOnly)
          {
            int bright = ((t >> 16) & 255) + ((t >> 8) & 255) + (t & 255);
            px[i] = bright > 500 ? Surface.Hsv(0.33f, 0.2f, 1f) : 0;
            continue;
          }
          px[i] = fk == 0 ? t : Surface.Lerp(t, fog, fk);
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
      ref var m = ref Next();
      m.Kind = 4; m.Color = color; m.Shade = (int)(alpha * 16); m.x0 = ax; m.y0 = ay; m.x1 = bx; m.y1 = by; m.x2 = cx; m.y2 = cy; m.z0 = iz;
      if (!Bound(ref m)) ncmd--;
    }

    unsafe void RunDither(ref Cmd c, int y0, int y1, int* px, float* dp)
    {
      float ax = c.x0, ay = c.y0, bx = c.x1, by = c.y1, cx = c.x2, cy = c.y2, inv = 1f / c.Area, iz = c.z0 * 1.02f; int W = s.W, color = c.Color, thr = c.Shade;
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f, cpy = cy - py, bpy = by - py, apy = ay - py, p0 = c.Left + 0.5f;
        int xs = c.Left, xe = c.Right;
        if (!Span(((bx - p0) * cpy - (cx - p0) * bpy) * inv, ((cx - p0) * apy - (ax - p0) * cpy) * inv, (by - cy) * inv, (cy - ay) * inv, ref xs, ref xe)) continue;
        for (int x = xs; x <= xe; x++)
        {
          if (Bayer[(y & 3) * 4 + (x & 3)] >= thr) continue;
          float pxs = x + 0.5f;
          float w0 = ((bx - pxs) * cpy - (cx - pxs) * bpy) * inv;
          float w1 = ((cx - pxs) * apy - (ax - pxs) * cpy) * inv;
          if (w0 < 0 || w1 < 0 || 1 - w0 - w1 < 0) continue;
          int i = y * W + x;
          if (iz < dp[i]) continue;
          px[i] = color;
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
      ScreenLine(xa, ya, iza, xb, yb, izb, color);
    }

    void ScreenLine(float xa, float ya, float iza, float xb, float yb, float izb, int color)
    {
      if ((xa < -8 && xb < -8) || (xa > s.W && xb > s.W) || (ya > s.H && yb > s.H)) return;
      if (Math.Max(Math.Abs(xb - xa), Math.Abs(yb - ya)) > 4000f * Math.Max(1, s.H / 270)) return;
      ref var m = ref Next();
      m.Kind = 2; m.Color = color; m.x0 = xa; m.y0 = ya; m.z0 = iza; m.x1 = xb; m.y1 = yb; m.z1 = izb;
      m.Top = (int)Math.Floor(Math.Min(ya, yb)); m.Bottom = (int)Math.Ceiling(Math.Max(ya, yb)) + 4;
      if (m.Bottom < 0 || m.Top >= s.H) ncmd--;
    }

    unsafe void RunLine(ref Cmd c, int from, int to, int* px, float* dp)
    {
      float xa = c.x0, ya = c.y0, iza = c.z0, izb = c.z1; int color = c.Color;
      float dx = c.x1 - xa, dy = c.y1 - ya;
      int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy))));
      int thick = Math.Max(1, (int)(s.H / 360f + 0.25f)); bool steep = Math.Abs(dy) > Math.Abs(dx); int W = s.W;
      // only the steps that can touch this band
      int k0 = 0, k1 = steps;
      if (Math.Abs(dy) > 1e-3f)
      {
        float ta = (from - thick - 1 - ya) / dy, tb = (to + 1 - ya) / dy; if (ta > tb) { float q = ta; ta = tb; tb = q; }
        k0 = (int)Math.Max(0, Math.Min(steps, ta * steps - 1)); k1 = (int)Math.Max(0, Math.Min(steps, tb * steps + 1));
      }
      for (int k = k0; k <= k1; k++)
      {
        float t = k / (float)steps;
        int x = (int)(xa + dx * t), y = (int)(ya + dy * t);
        float iz = iza + (izb - iza) * t;
        for (int o = 0; o < thick; o++)                                      // thicker on bigger pictures, so the neon keeps its weight
        {
          int xx = steep ? x + o : x, yy = steep ? y : y + o;
          if ((uint)xx >= (uint)W || yy < from || yy >= to) continue;
          int j = yy * W + xx;
          if (iz * 1.03f + 0.002f >= dp[j]) px[j] = Surface.AddSat(px[j], color);
        }
      }
    }
  }
}
