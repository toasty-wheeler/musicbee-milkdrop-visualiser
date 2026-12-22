using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace RetroVis
{
  // Rivals in the city: an MS-T Suzuka and a Phantom Racer racing ahead of the car. The car reels them in slowly
  // and settles behind them; each turbo overtakes exactly one. The race carries on through tunnels and the other
  // areas until both are overtaken; the next one starts in a later city stretch.
  public sealed partial class NightDrive
  {
    // ================= models (assets/car/*.car: palette PNG + triangles in 1/4000 m, nose towards +z) =================
    sealed class RacerModel
    {
      public V3[] P; public float[] U, V; public byte[] Kind, Wheel; public int[] Px; public int W, H, N;
      public readonly V3[] Hub = new V3[5]; public readonly float[] HubR = new float[5]; public readonly V3[] Tail = new V3[2];
      public readonly List<int> Edges = new List<int>();         // vertex pairs along creases, for the outlines preset
    }
    const byte KBody = 0, KGlass = 1, KRim = 2, KTyre = 3, KTail = 4;
    static readonly RacerModel[] racerModels = new RacerModel[2]; static bool racersTried;

    // The two car models are not in the public repository (no licence for them). A build without them has no races.
    static bool HaveRivals => RacerCar(0) != null && RacerCar(1) != null;

    static RacerModel RacerCar(int which)
    {
      if (!racersTried)
      {
        racersTried = true;
        for (int i = 0; i < 2; i++) try { racerModels[i] = LoadRacer(i == 0 ? "RetroVis.racer.suzuka2" : "RetroVis.racer.phantom"); } catch { racerModels[i] = null; }
      }
      return racerModels[which];
    }

    static RacerModel LoadRacer(string res)
    {
      using (var st = typeof(NightDrive).Assembly.GetManifestResourceStream(res))
      using (var r = new BinaryReader(st))
      {
        int png = r.ReadInt32(), n = r.ReadInt32();
        var m = new RacerModel { N = n, P = new V3[n * 3], U = new float[n * 3], V = new float[n * 3], Kind = new byte[n], Wheel = new byte[n] };
        using (var ms = new MemoryStream(r.ReadBytes(png))) using (var src = new Bitmap(ms)) using (var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppRgb))
        {
          using (var g = Graphics.FromImage(b)) g.DrawImage(src, new Rectangle(0, 0, b.Width, b.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
          m.W = b.Width; m.H = b.Height; m.Px = new int[m.W * m.H];
          var d = b.LockBits(new Rectangle(0, 0, m.W, m.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
          System.Runtime.InteropServices.Marshal.Copy(d.Scan0, m.Px, 0, m.Px.Length); b.UnlockBits(d);
        }
        for (int i = 0; i < n; i++)
        {
          m.Kind[i] = r.ReadByte(); m.Wheel[i] = r.ReadByte();
          for (int k = i * 3; k < i * 3 + 3; k++)
          {
            m.P[k] = new V3(r.ReadInt16() / 4000f, r.ReadInt16() / 4000f, r.ReadInt16() / 4000f);
            m.U[k] = r.ReadUInt16() / 65536f; m.V[k] = r.ReadUInt16() / 65536f;
          }
        }
        // wheel hubs, tail lights
        for (int w = 1; w <= 4; w++)
        {
          float y0 = 99, y1 = -99, z0 = 99, z1 = -99;
          for (int k = 0; k < n * 3; k++) if (m.Wheel[k / 3] == w) { var p = m.P[k]; y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
          m.Hub[w] = new V3(0, (y0 + y1) / 2, (z0 + z1) / 2); m.HubR[w] = (y1 - y0) / 2;
        }
        var cnt = new int[2];
        for (int k = 0; k < n * 3; k++) if (m.Kind[k / 3] == KTail) { int s = m.P[k].X < 0 ? 0 : 1; m.Tail[s] = m.Tail[s] + m.P[k]; cnt[s]++; }
        for (int s = 0; s < 2; s++) m.Tail[s] = cnt[s] > 0 ? m.Tail[s] * (1f / cnt[s]) : new V3(s == 0 ? -0.7f : 0.7f, 0.6f, -2.1f);
        // outline edges: where two faces meet at a crease, where the material changes, and open borders
        var seen = new Dictionary<(long, long), (int tri, int a, int b)>();
        long Key(V3 p) => ((long)Math.Round(p.X * 500) + 5000) * 100000000L + ((long)Math.Round(p.Y * 500) + 5000) * 10000L + (long)Math.Round(p.Z * 500) + 5000;
        V3 Nrm(int t) => V3.Cross(m.P[t * 3 + 1] - m.P[t * 3], m.P[t * 3 + 2] - m.P[t * 3]).Norm();
        for (int t = 0; t < n; t++)
          for (int e = 0; e < 3; e++)
          {
            int a = t * 3 + e, b = t * 3 + (e + 1) % 3; long ka = Key(m.P[a]), kb = Key(m.P[b]); if (ka == kb) continue;
            var key = ka < kb ? (ka, kb) : (kb, ka);
            if (!seen.TryGetValue(key, out var o)) { seen[key] = (t, a, b); continue; }
            if (o.tri < 0) continue;
            if (m.Kind[o.tri] != m.Kind[t] || V3.Dot(Nrm(o.tri), Nrm(t)) < 0.72f) { m.Edges.Add(a); m.Edges.Add(b); }
            seen[key] = (-1, 0, 0);
          }
        foreach (var o in seen.Values) if (o.tri >= 0) { m.Edges.Add(o.a); m.Edges.Add(o.b); }
        return m;
      }
    }

    // ================= the race =================
    sealed class Racer { public double S; public float Lat, Yaw, Roll, Spin, Closing, Phase; public int Car, Side; public bool Passing, Passed; }
    readonly List<Racer> racers = new List<Racer>();
    long racedZone = -1; bool wasBoost; float raceCam;    // raceCam: 0..1, how far the camera has risen to look over the car at a rival
    static readonly bool alwaysRace = Environment.GetEnvironmentVariable("ND_RACE") == "1";   // test hook
    const float RaceGap = 12f, PassSep = 3.7f;       // metres behind a rival the car settles at; side by side distance needed to go past

    void ClearRacers() { racers.Clear(); racedZone = -1; wasBoost = false; raceCam = 0; }

    void UpdateRacers(float dt)
    {
      long seg = (long)(carS / Step); long m = seg % TunnelEvery; long toTunnel = ((TunnelStart - m) % TunnelEvery + TunnelEvery) % TunnelEvery;
      bool inTun = InTunnel(seg); long zone = inTun ? Zone(seg + TunnelLen) : Zone(seg);
      // some city stretches have a race: the rivals are already out on the road as the car leaves the tunnel
      if (racers.Count == 0 && trucks.Count == 0 && zone != racedZone && (inTun || toTunnel > 260) && BiomeOfZone(zone) == City && HaveRivals)
      {
        racedZone = zone;
        uint h = Hash((uint)zone * 7919u + 31u);
        if (alwaysRace || h % 5 < 3)
          for (int i = 0; i < 2; i++)
            racers.Add(new Racer { S = carS + 172 + i * 13, Car = (int)(zone & 1) ^ i, Phase = i * 2.1f, Lat = i == 0 ? -1.5f : 1.5f });
      }
      bool boost = turboHold > 0, fired = boost && !wasBoost; wasBoost = boost;
      float wantCam = 0; foreach (var r in racers) { float g = (float)(r.S - carS); if (!r.Passed && g > 2) wantCam = Math.Max(wantCam, Clamp((60 - g) / 25f, 0, 1)); }
      raceCam += (wantCam - raceCam) * Math.Min(1f, dt * 1.1f);
      if (racers.Count == 0) return;
      racers.Sort((a, b) => a.S.CompareTo(b.S));

      if (fired)
        foreach (var r in racers)                                                  // nearest one still ahead
          if (!r.Passed && !r.Passing) { r.Passing = true; r.Side = InsideAhead(r.S - carS); break; }

      int queue = 0; double behind = double.MinValue;
      for (int i = 0; i < racers.Count; i++)
      {
        var r = racers[i]; float gap = (float)(r.S - carS);
        float want;                                                                 // how fast the gap shrinks
        if (r.Passed) want = 13;
        else if (r.Passing) want = Math.Min(48f, Math.Max(11f, (gap + 6) / 1.9f));
        else
        {
          float hold = RaceGap * (1 + queue) + (queue > 0 ? 2 : 0); queue++;
          float d = gap - hold; want = d > 6 ? 2.4f + 0.75f * (d - 6) : d > 0 ? Math.Min(2.4f, d * 0.8f) : Math.Max(-14f, d * 2f);
          want = Math.Min(want, 60f);
        }
        r.Closing += (want - r.Closing) * Math.Min(1f, dt * 3f);
        // never through each other: only level with the car once there is room beside it
        float sep = Math.Abs(r.Lat - lat);
        if (r.Passing && gap > 0 && sep < PassSep) r.Closing = Math.Min(r.Closing, Math.Max(0, (gap - 6.2f) * 3f));
        r.S += (speedNow - r.Closing) * dt;
        if (!r.Passing && !r.Passed) { if (r.S < behind + 6.5) r.S = behind + 6.5; behind = r.S; }   // nor through the one behind it
        gap = (float)(r.S - carS);
        if (r.Passing && gap < -5) { r.Passing = false; r.Passed = true; }

        float k = Curvature(r.S + 12);
        // rivals hug the inside of every bend; the car drifts round the outside, so the way past is always open
        float line = Clamp(Curvature(r.S + 25) * 5f, -2.9f, 2.9f) + 0.25f * (float)Math.Sin(cityTime * 0.8f + r.Phase);
        if (r.Passing || r.Passed) line = r.Side * 2.9f;
        float before = r.Lat; r.Lat += (line - r.Lat) * Math.Min(1f, dt * (r.Passing ? 2.6f : 1.3f));
        float side = dt > 0 ? (r.Lat - before) / dt : 0, drive = r.Passing || r.Passed ? 0.12f : 0.3f;     // tidier while being passed
        float yaw = (Clamp(k * drive, -0.34f, 0.34f) + Clamp(side * 0.05f, -0.12f, 0.12f)) * playing;
        r.Yaw += (yaw - r.Yaw) * Math.Min(1f, dt * 4f); r.Roll += (Clamp(r.Yaw * 0.28f, -0.1f, 0.1f) - r.Roll) * Math.Min(1f, dt * 6f);
        r.Spin = (r.Spin + 13f * dt) % (float)(Math.PI * 2);
      }
      racers.RemoveAll(r => r.S - carS < -30 || r.S - carS > ViewDist + 20);
    }

    // Which side is the inside of the bend over the stretch where a pass will happen.
    int InsideAhead(double gap)
    {
      double run = speedNow * 0.6 + 45 + gap * 1.5, len = 80; float sum = 0;                  // roughly where the two are side by side
      for (int i = 0; i <= 6; i++) sum += Curvature(carS + run + len * i / 6);
      return sum >= 0 ? 1 : -1;
    }

    // While going past a rival the car keeps to the other side of the road.
    float GiveRoom(float wantLat)
    {
      foreach (var r in racers)
      {
        float gap = (float)(r.S - carS);
        if (!(r.Passing || r.Passed) || gap < -7) continue;
        if (wantLat * -r.Side < 2.1f) wantLat = -r.Side * 2.1f;
      }
      return wantLat;
    }

    V3[] racerPts = new V3[0];
    void DrawRacers()
    {
      for (int i = racers.Count - 1; i >= 0; i--)
      {
        var r = racers[i]; float gap = (float)(r.S - carS);
        if (gap < -7 || gap > ViewDist - 6) continue;
        var m = RacerCar(r.Car); if (m != null) DrawRacer(r, m, gap);
      }
    }

    void DrawRacer(Racer r, RacerModel m, float gap)
    {
      Pose(r.S, out V3 p, out float hd); Pose(r.S + 2, out V3 fr, out _); Pose(r.S - 2, out V3 bk, out _);
      var c = p + Right(hd) * r.Lat; float yaw = hd + r.Yaw;
      V3 rt = Right(yaw), f = Fwd(yaw) + Up * ((fr.Y - bk.Y) / 4f);
      float cl = (float)Math.Cos(r.Roll), sl = (float)Math.Sin(r.Roll), cs = (float)Math.Cos(r.Spin), sn = (float)Math.Sin(r.Spin);
      if (racerPts.Length < m.P.Length) racerPts = new V3[m.P.Length];
      Raster3D.Chunks(m.P.Length, (k0, k1) => { for (int k = k0; k < k1; k++)
      {
        var q = m.P[k]; int w = m.Wheel[k / 3];
        if (w > 0) { float y = q.Y - m.Hub[w].Y, z = q.Z - m.Hub[w].Z; q = new V3(q.X, m.Hub[w].Y + y * cs - z * sn, m.Hub[w].Z + y * sn + z * cs); }
        else { float y = q.Y - 0.2f; q = new V3(q.X * cl - y * sl, 0.2f + q.X * sl + y * cl, q.Z); }
        racerPts[k] = c + rt * q.X + Up * (q.Y + 0.02f) + f * q.Z;
      } });
      if (Preset == 1)
      {
        for (int t = 0; t < m.N; t++) r3.ModelTri(racerPts[t * 3], racerPts[t * 3 + 1], racerPts[t * 3 + 2], 0, 0, 0, 0, 0, 0, null, 0, 0, 0, 256, false);
        int o = Neon(r.Car == 0 ? 0.6f : 0.38f, 0.9f);
        for (int k = 0; k < m.Edges.Count; k += 2) r3.Line(racerPts[m.Edges[k]], racerPts[m.Edges[k + 1]], o);
        return;
      }
      float dark = InTunnel((long)(r.S / Step)) ? 0.6f : 1f;
      int glow = (int)(256 * Math.Min(1.6f, 0.9f + 0.5f * Clamp(lastBass - 0.6f, 0, 1.4f)));
      int slot = r3.Reserve(m.N), tint = r3.ModelTint;
      Raster3D.Chunks(m.N, (t0, t1) => { for (int t = t0; t < t1; t++)
      {
        int k = t * 3; V3 a = racerPts[k], b = racerPts[k + 1], d = racerPts[k + 2]; var n = V3.Cross(b - a, d - a).Norm();
        int kind = m.Kind[t];
        if (kind == KTyre) { r3.ModelTriAt(slot + t, a, b, d, 0, 0, 0, 0, 0, 0, null, 0, 0, Surface.Rgb(20, 20, 24), 256, 0, tint); continue; }
        int shade = (int)(256 * dark * (0.5f + 0.32f * Math.Abs(V3.Dot(n, ModelLight))));
        r3.ModelTriAt(slot + t, a, b, d, m.U[k], m.V[k], m.U[k + 1], m.V[k + 1], m.U[k + 2], m.V[k + 2], m.Px, m.W, m.H, 0, shade, kind == KTail ? glow : 0, tint);
      } });
      // tail lights, and the headlights' pool on the road ahead
      r3.LightFan(c + f * 6.2f + Up * 0.05f, f, rt, 4.6f, 2f, Surface.Rgb(70, 70, 62), 10);
      r3.LightFan(c - f * 2.7f + Up * 0.05f, f, rt, 1.3f, 1.5f, Surface.Rgb(70, 8, 14), 8);
      foreach (var tl in m.Tail)
      {
        var tp = c + rt * tl.X + Up * tl.Y + f * (tl.Z - 0.12f);
        if (!r3.ProjectVisible(tp, out float x, out float y) || !r3.Project(tp, out _, out _, out float z)) continue;
        float size = Dot * Clamp(130f / z, 1.6f, 15f);
        r3Surface.Glow(x, y, size, Surface.Rgb(165, 16, 30)); r3Surface.Glow(x, y, size * 0.35f, Surface.Rgb(255, 150, 160));
      }
    }
  }
}
