using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The tunnel: walls with rings of light that run on the music, revolver doors, forks with closing doors,
  // and the stretch of glass on the sea floor with what swims outside.
  public sealed partial class CanyonRun
  {
    const float Bore = 26; const int Seg = 24;

    // A door across the tunnel. Either a revolver (a drum with one empty chamber, clicking round on every beat)
    // or a fork (several branches; the doors slam shut one by one until a single way is left).
    sealed class Gate
    {
      public double S; public bool Split; public int N, Dir, Steps, Way; public float Dist, Hole, Ang, Turn, Len, Since, Flash; public bool Locked;
      public float[] Shut; public bool[] Closing;
      public float AngleOf(int k) => Ang + (Dir * Turn + k) * (float)(Math.PI * 2) / N;
      public int Open { get { int n = 0; foreach (bool c in Closing) if (!c) n++; return n; } }

      public void Steer(CanyonRun v, ref float x, ref float y, ref float T)
      {
        float left = (float)(S - v.flown), t = left / v.speed, a;
        if (left <= 0) { a = AngleOf(Way); x = Dist * Cos(a); y = Dist * Sin(a); T = 0.25f; if (Split) { float k = Step01(0, 60, -left) * Step01(0, 60, Len + left); x += k * 1.2f * Sin((float)v.flown / 40); y += k * 1.0f * Cos((float)v.flown / 53); } return; }
        if (t > 2.6f) return;
        if (Split)
        {
          if (Open > 1 && t > 1.0f) { x *= 0.5f; y *= 0.5f; T = 0.9f; return; }              // hold the middle until the way is clear
          a = Ang + Way * (float)(Math.PI * 2) / N;
        }
        else
        {
          // where will the empty chamber be when the drum stops?
          int more = 0; float wait = t - LockTime; if (!Locked && wait > 0 && v.ears.Conf > 0.3f) more = (int)(Math.Floor(v.ears.BeatPos + 0.03 + wait * v.ears.Bpm / 60) - Math.Floor(v.ears.BeatPos + 0.03));
          a = Ang + Dir * (Steps + more) * (float)(Math.PI * 2) / N;
        }
        x = Dist * Cos(a); y = Dist * Sin(a); T = t;
      }
    }
    const float LockTime = 0.95f;

    void MakeTunnel(Zone z)
    {
      double Snap(double s) => Math.Round(s / Step) * Step; double s0 = z.S0, s = s0 + 400;
      void Drum(double at) { int n = rnd.Next(3) == 0 ? 5 : 6; z.Gates.Add(new Gate { S = Snap(at), N = n, Dist = n == 5 ? 15f : 16.2f, Hole = n == 5 ? 7.9f : 7.3f, Ang = Rnd(0, 6), Dir = rnd.Next(2) * 2 - 1 }); }
      void Fork(double at) { int n = rnd.Next(3, 5); z.Gates.Add(new Gate { S = Snap(at), Split = true, N = n, Dist = n == 3 ? 14 : 15.2f, Hole = n == 3 ? 9.6f : 9f, Ang = n == 3 ? 1.5708f : 0.7854f, Way = rnd.Next(n), Len = 264, Shut = new float[n], Closing = new bool[n] }); }
      for (int i = 0; i < 4; i++) { Drum(s); s += 250; }
      Fork(s + 130); s += 130 + 264;
      z.Glass0 = Snap(s + 170); z.Glass1 = Snap(z.Glass0 + 960); s = z.Glass1 + 260;
      Fork(s); s += 264 + 260;
      for (int i = 0; i < 3; i++) { Drum(s); s += 215; }
      z.S1 = Snap(s + 420); foreach (var g in z.Gates) if (g.Split) g.S = Snap(g.S);
      z.Height.Add((s0 + 60, 36)); z.Height.Add((z.Glass0 - 60, -62)); z.Height.Add((z.Glass1 + 60, -66)); z.Height.Add((z.S1 - 120, 36));
      double q = s0 + 220; while (q < z.S1 - 700) { bool wide = q > z.Glass0 - 200 && q < z.Glass1; q = AddTurn(z, q, wide ? Rnd(0.35f, 0.5f) : Rnd(0.35f, 0.6f), wide ? 700 : Rnd(420, 560)) + Rnd(20, 90); }
      z.Turns.RemoveAll(t => t.S + t.Len > z.S1 - 250);
      AddTurn(z, z.S1 - 640, 0.42f, 430);                                 // hides the way out until the last moment
    }

    Gate NextGate(double s) { foreach (var z in zones) { if (z.Kind != Kind.Tunnel) continue; foreach (var g in z.Gates) if (g.S + (g.Split ? g.Len : 9) > s) return g.S < s + 1400 ? g : null; } return null; }

    void RunGates(float dt)
    {
      foreach (var z in zones) foreach (var g in z.Gates)
        {
          double left = g.S - flown; if (left > 1100 || left < -400) continue; float t = (float)left / speed; g.Since += dt; g.Flash *= (float)Math.Exp(-dt * 4);
          if (g.Split)
          {
            int open = g.Open;
            if (open > 1 && t < 1.1f + (open - 1) * Math.Max(0.33f, Math.Min(0.75f, 60 / ears.Bpm)) && (ears.NewBeat && g.Since > 0.3f || t < 0.9f + (open - 1) * 0.32f && g.Since > 0.12f || t < 0.85f))
            {
              int k; do k = rnd.Next(g.N); while (k == g.Way || g.Closing[k]); g.Closing[k] = true; g.Since = 0; g.Flash = 1;
            }
            for (int k = 0; k < g.N; k++) if (g.Closing[k]) g.Shut[k] = Math.Min(1, g.Shut[k] + dt / 0.28f);
          }
          else
          {
            if (!g.Locked && t < LockTime) { g.Locked = true; g.Flash = 1; }
            if (!g.Locked && (ears.NewBeat || g.Since > 1.15f)) { g.Steps++; g.Since = 0; }
            g.Turn += (g.Steps - g.Turn) * Ease(dt, 17);
          }
        }
    }

    // For the tests: how far from the middle of each hole the plane was as it went through, and how well it stayed inside.
    static int doorsMet, doorsHit; static float worstMiss; double lastDoor = -1;
    public static string DoorLog() => $"{doorsMet} doors, {doorsHit} hit, worst miss {worstMiss:0.0} m; {spans} bridges, closest pass {gap:0.0} m, lowest flight {low:0.0} m";
    static int spans; static float gap = 99, low = 99;
    void CheckDoors(double was)
    {
      Pose(flown, out var o, out _); if (ZoneAt(flown).Kind != Kind.Tunnel) low = Math.Min(low, o.Y + oy);
      foreach (var z in zones) foreach (var b in z.Bridges) if (b.S > was && b.S <= flown) { spans++; float y = o.Y + oy, clear = b.Low ? y - b.Y - 2 : b.Y - 2 - y; if (b.Kind == 1) clear = Math.Min(clear, 30 - Math.Abs(ox)); else if (!b.Low) clear = Math.Min(clear, 32 - Math.Abs(ox)); gap = Math.Min(gap, clear); }
      foreach (var z in zones) foreach (var r in z.Rails) if (flown > r.S0 && flown < r.S1) gap = Math.Min(gap, Math.Abs(ox - (float)RailX(r, flown)) - 1.5f);
      foreach (var z in zones) foreach (var g in z.Gates) if (g.S > was && g.S <= flown && g.S > lastDoor)
          { lastDoor = g.S; float a = g.AngleOf(g.Way), dx = ox - g.Dist * Cos(a), dy = oy - g.Dist * Sin(a), d = (float)Math.Sqrt(dx * dx + dy * dy); doorsMet++; worstMiss = Math.Max(worstMiss, d); if (d > 1.5f || g.Split && (g.Open > 1 || g.Closing[g.Way]) || !g.Split && Math.Abs(g.Steps - g.Turn) > 0.03f) doorsHit++; }
    }

    V3 TunnelTint(double s) => Mix(look.Lamp, look.Lamp2, 0.5f + 0.5f * Sin((float)(s % 100000) / 330));

    void DrawTunnel(Zone z, long from, long to)
    {
      long a = Math.Max(from, (long)(z.S0 / Step)), b = Math.Min(to, (long)(z.S1 / Step)); b = Math.Min(b, a + (long)(InView / Step)); if (a >= b) return;
      if (camS < z.Glass1 && b * Step > z.Glass0) DrawSeaFloor(z);
      long i = a; Gate stop = null;
      foreach (var g in z.Gates) if (g.Split && (g.S + g.Len) / Step > a && g.S / Step < b)
        {
          long g0 = (long)(g.S / Step), g1 = (long)((g.S + g.Len) / Step); if (g0 > i) Tube(z, i, g0, 0, 0, Bore, 0);
          for (int k = 0; k < g.N; k++)
          {
            bool mine = k == g.Way; if (!mine && (g.Shut[k] >= 1 || camS > g.S)) continue; float an = g.AngleOf(k);
            Tube(z, Math.Max(a, g0), Math.Min(b, mine ? g1 : g0 + 15), g.Dist * Cos(an), g.Dist * Sin(an), g.Hole, 1); if (!mine) Cap(g0 + 15);
          }
          i = Math.Min(b, g1); stop = g;
        }
      if (i < b) Tube(z, i, b, 0, 0, Bore, 0);
      if (b * Step < z.S1) Cap(b);
      foreach (var g in z.Gates) if (g.S > camS - 12 && g.S < b * Step) if (g.Split) DrawFork(g); else DrawDrum(g);
    }

    void Cap(long i)
    {
      var n = At(i); var o = Base(n); var r = Side(n.H) * (Bore + 2); var u = Up * (Bore + 2); Flat(o - r + u, o + r + u, o + r - u, o - r - u, null, ras.InsideFog, SkyRaster.TwoSided | SkyRaster.Inside);
    }

    // The tunnel wall between two nodes, with its lamps. style 0: the main bore, 1: a branch.
    void Tube(Zone z, long from, long to, float cx, float cy, float R, int style)
    {
      const int I = SkyRaster.TwoSided | SkyRaster.Inside, G = I | SkyRaster.Glowing; var p = ringA; var q = ringB; int every = style == 1 ? 3 : 5;
      for (long i = from; i <= to; i++)
      {
        var n = At(i); var o = Base(n); var r = Side(n.H); o += r * cx + Up * cy; float far = (float)(n.S - flown); var tint = TunnelTint(n.S); float wave = Kick(far / 380), near = 0.12f + 0.10f * energy + 0.62f * wave;
        bool glass = n.S >= z.Glass0 && n.S <= z.Glass1, glassNext = n.S + Step <= z.Glass1; float mouth = Math.Max(Step01(260, 0, (float)(n.S - z.S0)), Step01(260, 0, (float)(z.S1 - n.S))); // daylight at both ends
        int ph = (int)((i % every + every) % every); float rib = ph == 0 ? 1 : ph == 1 || ph == every - 1 ? 0.62f : 0.30f;
        for (int j = 0; j <= Seg; j++)
        {
          float an = j * (float)Math.PI * 2 / Seg - 1.5708f, c = Cos(an), s = Sin(an);
          var l = new V3(0.08f, 0.09f, 0.115f) * (1.15f - 0.25f * s) + tint * (near * rib) + new V3(0.22f, 0.235f, 0.26f) * (rib * rib) + (look.Sky + look.Sun * 0.35f) * mouth; if (glass) l += deepTop * 0.25f;
          q[j] = ras.At(o + r * (c * R) + Up * (s * R), i % 64 / (style == 1 ? 1.5f : 3f), j * 6f / Seg, l.X, l.Y, l.Z);
        }
        if (i > from && ras.Sees(o, R + 12))
        {
          bool pane = z.Glass0 < n.S && n.S <= z.Glass1; var tex = style == 1 ? hex : plate;
          for (int j = 0; j < Seg; j++) { if (pane && Pane(j)) continue; ras.Quad(ref p[j], ref p[j + 1], ref q[j + 1], ref q[j], pane ? panel : tex, I); }
          var m = At(i - 1); var mo = Base(m) + Side(m.H) * cx + Up * cy; var mr = Side(m.H);
          if (pane)                                                       // the frame that holds the glass
          {
            foreach (int j in new[] { 4, 8, 12, 16, 20 }) { float an = j * (float)Math.PI * 2 / Seg - 1.5708f; Beam(mo + (mr * Cos(an) + Up * Sin(an)) * (R - 0.2f), o + (r * Cos(an) + Up * Sin(an)) * (R - 0.2f), 1.1f, 1.1f, null, new V3(0.30f, 0.34f, 0.38f) + tint * (0.25f * wave), 12, SkyRaster.Inside, 1, false); }
            foreach (int s in new[] { -1, 1 }) { float an = -1.5708f + s * 0.85f; var d0 = mr * Cos(an) + Up * Sin(an); var d1 = r * Cos(an) + Up * Sin(an); Flat(mo + d0 * (R - 0.5f), o + d1 * (R - 0.5f), o + d1 * (R - 0.5f) + Up, mo + d0 * (R - 0.5f) + Up, null, look.Lamp * (0.35f + 1.2f * wave), G); }
          }
          else if (i % 2 == 0 || style == 1)                              // lamps along the walls
            for (int k = 0; k < 4; k++)
            {
              float an = 0.6f + k * 1.5708f, an1 = an + (style == 1 ? 0.10f : 0.035f); V3 D(V3 rr, float x) => rr * Cos(x) + Up * Sin(x); var lamp = tint * (0.5f + 1.3f * wave) + new V3(0.12f, 0.12f, 0.12f);
              Flat(mo + D(mr, an) * (R - 0.25f), o + D(r, an) * (R - 0.25f), o + D(r, an1) * (R - 0.25f), mo + D(mr, an1) * (R - 0.25f), null, lamp, G);
            }
        }
        if (ph == 0 || glass && i % 2 == 0 && style == 0) if (n.S > z.S0 + 4 && ras.Sees(o, R + 2)) Ring(o, r, Fwd(n.H), R, glass ? 1.3f : style == 1 ? 0.8f : 2.0f, tint, wave, far, glass);
        var sw = p; p = q; q = sw;
      }
    }
    static bool Pane(int j) => j >= 4 && j < 20;                          // everything but the floor is glass

    // A rib: bass at the bottom, treble at the top, both sides alike. Each ring plays what was heard a moment ago.
    void Ring(V3 o, V3 r, V3 f, float R, float thick, V3 tint, float wave, float far, bool glass)
    {
      const int I = SkyRaster.TwoSided | SkyRaster.Inside, G = I | SkyRaster.Glowing; var body = new V3(0.09f, 0.10f, 0.13f) + tint * (0.10f + 0.22f * wave);
      for (int j = 0; j < Seg; j++)
      {
        float a0 = j * (float)Math.PI * 2 / Seg - 1.5708f, a1 = a0 + (float)Math.PI * 2 / Seg; var d0 = r * Cos(a0) + Up * Sin(a0); var d1 = r * Cos(a1) + Up * Sin(a1); int up = j < Seg / 2 ? j : Seg - 1 - j;
        Flat(o + d0 * (R + 0.4f) - f, o + d1 * (R + 0.4f) - f, o + d1 * (R - thick) - f, o + d0 * (R - thick) - f, null, body, I); Flat(o + d0 * (R - thick) - f, o + d1 * (R - thick) - f, o + d1 * (R - thick) + f, o + d0 * (R - thick) + f, null, body * 1.4f, I);
        float lv = Band(1 + up * 3 / 2); lv = (0.08f + 1.35f * lv * lv) * (0.55f + 0.45f * wave + 0.25f * energy); if (glass) lv *= 0.8f;
        float g0 = R - thick * 0.72f, g1 = R - thick * 0.28f; var c = Mix(tint, new V3(1, 1, 1), Clamp(lv - 0.8f, 0, 0.6f)) * (0.12f + lv);
        var e0 = d0 * 0.96f + d1 * 0.04f; var e1 = d1 * 0.96f + d0 * 0.04f; var ff = f * 1.06f; Flat(o + e0 * g1 - ff, o + e1 * g1 - ff, o + e1 * g0 - ff, o + e0 * g0 - ff, null, c, G);
      }
    }

    // ---------------- plates with round holes ----------------
    // One wedge of the plate, seen from the middle of its hole: how far to the wedge's edge in each direction.
    static readonly Dictionary<int, (float[] Phi, float[] Out)> wedges = new Dictionary<int, (float[], float[])>();
    static (float[] Phi, float[] Out) Wedge(int n, float d, float R)
    {
      int key = n * 100000 + (int)(d * 100) * 10; if (wedges.TryGetValue(key, out var w)) return w;
      float half = (float)Math.PI / n; var phi = new List<float>(); for (int i = 0; i <= 24; i++) phi.Add(-(float)Math.PI + i * (float)Math.PI / 12);
      float corner = (float)Math.Atan2(R * Math.Sin(half), R * Math.Cos(half) - d); phi.Add(corner); phi.Add(-corner); phi.Sort(); var far = new float[phi.Count];
      for (int i = 0; i < far.Length; i++)
      {
        float c = Cos(phi[i]), s = Sin(phi[i]), t = -d * c + (float)Math.Sqrt(Math.Max(0, R * R - d * d * s * s));
        foreach (int k in new[] { -1, 1 }) { float nx = -Sin(half), ny = k * Cos(half), at = c * nx + s * ny; if (at > 1e-5f) t = Math.Min(t, -d * nx / at); }
        far[i] = t;
      }
      return wedges[key] = (phi.ToArray(), far);
    }

    void Plate(V3 o, V3 r, V3 f, int n, float d, float hole, float ang, float R, float thick, SkyTex t, V3 light, V3 tint)
    {
      const int I = SkyRaster.TwoSided | SkyRaster.Inside; var w = Wedge(n, d, R); var a = ringA; var b = ringB; var c = ringC;
      for (int k = 0; k < n; k++)
      {
        float an = ang + k * (float)(Math.PI * 2) / n; var x = r * Cos(an) + Up * Sin(an); var y = Up * Cos(an) - r * Sin(an); var m = o + x * d;
        for (int i = 0; i < w.Phi.Length; i++)
        {
          float cs = Cos(w.Phi[i]), sn = Sin(w.Phi[i]), far = Math.Max(hole, w.Out[i]); var e = x * cs + y * sn; float sh = 0.8f + 0.25f * (e.Y); var l = light * sh + tint;
          a[i] = ras.At(m + e * hole, (d + cs * hole) / 14, sn * hole / 14, l.X * 1.25f, l.Y * 1.25f, l.Z * 1.25f); b[i] = ras.At(m + e * far, (d + cs * far) / 14, sn * far / 14, l.X * 0.8f, l.Y * 0.8f, l.Z * 0.8f);
          c[i] = ras.At(m + e * hole + f * thick, (d + cs * hole) / 14 + thick / 14, sn * hole / 14, l.X * 0.35f, l.Y * 0.35f, l.Z * 0.35f);
        }
        for (int i = 0; i + 1 < w.Phi.Length; i++) { ras.Quad(ref a[i], ref b[i], ref b[i + 1], ref a[i + 1], t, I); ras.Quad(ref a[i], ref c[i], ref c[i + 1], ref a[i + 1], t, I); }
      }
    }
    readonly SkyVert[] ringC = new SkyVert[64];

    // A flat ring (or disc, inner = 0) facing the camera.
    void Washer(V3 m, V3 r, float inner, float outer, SkyTex t, V3 c, int mode, int segs = 24, float turn = 0)
    {
      for (int i = 0; i < segs; i++)
      {
        float a0 = turn + i * (float)(Math.PI * 2) / segs, a1 = turn + (i + 1) * (float)(Math.PI * 2) / segs; var d0 = r * Cos(a0) + Up * Sin(a0); var d1 = r * Cos(a1) + Up * Sin(a1); float sh = 0.85f + 0.3f * d0.Y;
        Flat(m + d0 * inner, m + d1 * inner, m + d1 * outer, m + d0 * outer, t, (mode & SkyRaster.Glowing) != 0 ? c : c * sh, mode | SkyRaster.TwoSided | SkyRaster.Inside);
      }
    }

    void DrawDrum(Gate g)
    {
      Pose(g.S, out var o, out float h); var r = Side(h); var f = Fwd(h); if (!ras.Sees(o, Bore)) return; float ang = g.AngleOf(0); var tint = TunnelTint(g.S);
      var open = g.Locked ? new V3(0.25f, 1.3f, 0.55f) : look.Lamp * (0.8f + 0.7f * kick); var hot = new V3(1.2f, 0.25f, 0.12f) * (0.55f + 0.6f * kick);
      Plate(o, r, f, g.N, g.Dist, g.Hole, ang, Bore + 0.5f, 7, plate, new V3(0.42f, 0.44f, 0.49f), tint * (0.10f + 0.25f * kick));
      Washer(o - f * 0.6f, r, 0, 4.4f, plate, new V3(0.45f, 0.47f, 0.52f), 0, 12, ang); Washer(o - f * 0.8f, r, 1.4f, 2.3f, null, g.Locked ? open : look.Lamp2 * (0.6f + 0.8f * kick), SkyRaster.Glowing, 12, ang);
      Washer(o - f * 0.5f, r, Bore - 1.5f, Bore, null, Mix(look.Lamp2 * 0.5f, open, g.Flash) * (0.5f + kick), SkyRaster.Glowing, 36, ang);
      for (int k = 0; k < g.N; k++)
      {
        float an = g.AngleOf(k); var m = o + (r * Cos(an) + Up * Sin(an)) * g.Dist;
        if (k == 0) { Washer(m - f * 0.4f, r, g.Hole, g.Hole + 0.75f, null, open, SkyRaster.Glowing); continue; }
        // a loaded chamber: brass, with its primer
        var brass = new V3(0.95f, 0.68f, 0.30f) * 0.75f + tint * (0.15f * kick); Washer(m + f * 1.4f, r, 2.1f, g.Hole - 0.7f, foil, brass, 0); Washer(m + f * 1.0f, r, g.Hole - 1.5f, g.Hole + 0.05f, foil, brass * 1.2f, 0); Washer(m + f * 1.7f, r, 0, 2.2f, foil, brass * 0.7f, 0, 14); Washer(m + f * 1.35f, r, 1.9f, 2.2f, null, hot, SkyRaster.Glowing, 14);
      }
    }

    void DrawFork(Gate g)
    {
      if (camS > g.S) return; Pose(g.S, out var o, out float h); var r = Side(h); var f = Fwd(h); if (!ras.Sees(o, Bore)) return; var tint = TunnelTint(g.S);
      Plate(o, r, f, g.N, g.Dist, g.Hole, g.Ang, Bore + 0.5f, 5, panel, new V3(0.40f, 0.42f, 0.47f), tint * (0.10f + 0.25f * kick));
      for (int k = 0; k < g.N; k++)
      {
        float an = g.AngleOf(k), shut = g.Shut[k]; shut = shut * shut * (3 - 2 * shut); var m = o + (r * Cos(an) + Up * Sin(an)) * g.Dist; bool last = k == g.Way && g.Open == 1;
        var lamp = last ? new V3(0.25f, 1.35f, 0.55f) : g.Closing[k] ? new V3(1.4f, 0.16f, 0.1f) * (0.7f + 0.5f * kick) : new V3(1.2f, 0.75f, 0.15f) * (0.5f + 0.7f * kick);
        Washer(m - f * 0.5f, r, g.Hole, g.Hole + 1.1f, null, lamp, SkyRaster.Glowing); if (shut <= 0) continue;
        // an iris of ten blades
        const int B = 10; float gap = g.Hole * (1 - shut); V3 D(float a) => r * Cos(a) + Up * Sin(a);
        for (int i = 0; i < B; i++)
        {
          float a0 = i * (float)(Math.PI * 2) / B, a1 = a0 + (float)(Math.PI * 2) / B, tw = 1.1f * shut; var c = new V3(0.58f, 0.60f, 0.64f) * (i % 2 == 0 ? 1 : 0.72f) + new V3(0.5f, 0.05f, 0.03f) * (0.25f + 0.4f * kick);
          Flat(m + D(a0) * (g.Hole + 0.3f) + f * 1.2f, m + D(a1) * (g.Hole + 0.3f) + f * 1.2f, m + D(a1 + tw) * gap + f * 0.7f, m + D(a0 + tw) * gap + f * 0.7f, plate, c, SkyRaster.TwoSided | SkyRaster.Inside, 0, 0, 0.5f, 0.6f);
        }
        if (shut > 0.98f) { Washer(m + f * 0.3f, r, 0, 1.5f, null, new V3(1.4f, 0.16f, 0.1f) * (0.6f + 0.6f * kick), SkyRaster.Glowing, 10); }
      }
    }

    // ---------------- outside the glass ----------------
    const int BedW = 17; const float BedY = -104;
    void MakeBed(Node n)
    {
      if (n.Bed != null && n.BedL != null) return; var r = Side(n.H); n.Bed = new V3[BedW]; n.BedL = new V3[BedW];
      for (int i = 0; i < BedW; i++)
      {
        float q = i - BedW / 2, x = Math.Sign(q) * (Math.Abs(q) * 14 + q * q * 3.2f), s = (float)(n.S % 100000);
        float High(float xx, float ss) => 26 * Smooth((Math.Abs(xx) - 40) / 180) * (0.4f + Noise(ss / 90, xx / 70)) + 9 * Noise(ss / 38 + 7, xx / 30) + 3 * Noise(ss / 11, xx / 11);
        float y = High(x, s), dx = High(x + 6, s) - y, dz = High(x, s + 6) - y; n.Bed[i] = r * x + Up * (BedY + y - n.Y); float sh = Clamp(0.75f - dx * 0.05f - dz * 0.04f, 0.35f, 1.15f);
        n.BedL[i] = Mul(Mix(C(0xBFD6B4), C(0x5E7F74), Noise(s / 60, x / 40)), new V3(0.42f, 0.78f, 0.82f)) * (sh * (look.Night ? 0.6f : 0.95f));
      }
    }
    void DrawSeaFloor(Zone z)
    {
      double s0 = Math.Max(camS - 24, z.Glass0 - 80), s1 = Math.Min(camS + InView + 60, z.Glass1 + 300); long a = (long)(s0 / Step), b = (long)(s1 / Step); var p = ringA; var q = ringB; bool have = false;
      for (long i = a; i <= b; i += 1)
      {
        var n = At(i); if (n.Zone != z) break; MakeBed(n); var o = Base(n);
        for (int j = 0; j < BedW; j++)
        {
          // sunlight through the waves, dancing on the ground
          float w = (float)(n.S % 9973), cau = Sin(w * 0.21f + j * 1.7f + time * 1.9f) * Sin(j * 2.3f - w * 0.13f + time * 1.3f); var l = n.BedL[j] * (0.85f + 0.55f * Math.Max(0, cau) + 0.25f * Kick((float)(n.S - flown) / 380)); q[j] = ras.At(o + n.Bed[j], w / 26, j * 1.3f, l.X, l.Y, l.Z);
        }
        if (have) for (int j = 0; j + 1 < BedW; j++) ras.Quad(ref p[j], ref p[j + 1], ref q[j + 1], ref q[j], sand, SkyRaster.TwoSided);
        have = true; var sw = p; p = q; q = sw;
        // coral, rocks and weed
        for (int e = 0; e < 4; e++)
        {
          float hs = Hash((int)i, e * 7 + 1); int j = 1 + (int)(Hash((int)i, e * 7 + 2) * (BedW - 2)); if (hs > 0.62f || Math.Abs(j - BedW / 2) < 1) continue; var at = o + n.Bed[j]; float big = 3 + 8 * Hash((int)i, e * 7 + 3);
          if (e % 2 == 0)
          {
            // weed: sways, and glows with one band of the music
            int band = (int)(Hash((int)i, e + 50) * 18); var c0 = new V3(0.05f, 0.20f, 0.17f); var c1 = Mix(new V3(0.12f, 0.5f, 0.35f), e == 0 ? look.Lamp : look.Lamp2, 0.35f + 0.5f * Band(band)) * (0.5f + 0.9f * Band(band)); var side = Side(n.H + hs * 9);
            for (int t = 0; t < 3; t++) { var root = at + new V3((t - 1) * 2.2f, -1, (Hash(t, (int)i) - 0.5f) * 5); float hi = big * (1.6f + 0.5f * t), lean = Sin(time * 0.9f + t + hs * 20) * 2.2f; var v0 = ras.At(root - side * 0.5f, 0, 0, c0.X, c0.Y, c0.Z); var v1 = ras.At(root + side * 0.5f, 0, 0, c0.X, c0.Y, c0.Z); var mid = root + Up * (hi * 0.55f) + side * (lean * 0.4f); var v2 = ras.At(mid + side * 0.55f, 0, 0, c1.X * 0.6f, c1.Y * 0.6f, c1.Z * 0.6f); var v3 = ras.At(mid - side * 0.55f, 0, 0, c1.X * 0.6f, c1.Y * 0.6f, c1.Z * 0.6f); var v4 = ras.At(root + Up * hi + side * lean, 0, 0, c1.X, c1.Y, c1.Z); ras.Quad(ref v0, ref v1, ref v2, ref v3, null, SkyRaster.TwoSided); ras.Tri(ref v3, ref v2, ref v4, null, SkyRaster.TwoSided); }
          }
          else Boulder(at, big * 0.8f, (int)i * 5 + e, Mul(C(0x7E9088), new V3(0.4f, 0.75f, 0.8f)) * (look.Night ? 0.5f : 0.9f));
        }
      }
      // a warship that didn't make it
      if (battleship != null) { double ws = z.Glass0 + 470; if (ws > camS - 60 && ws < camS + InView) { int sd = z.Seed % 2 * 2 - 1; Pose(ws, out var wp, out float wh); var at = wp + Side(wh) * (sd * 78); at.Y = BedY + 14; var fw = (Fwd(wh + 0.5f) + Up * 0.10f).Norm(); var ri = (Side(wh + 0.5f) + Up * (0.42f * sd)).Norm(); var up = V3.Cross(fw, ri); DrawMesh(battleship, at, ri, up, fw, 125, nn => new V3(0.10f, 0.24f, 0.26f) * (0.8f + 0.8f * Math.Max(0, nn.Y)), 0); } }
      DrawFish(z);
    }

    void Boulder(V3 at, float r, int seed, V3 col)
    {
      SkyVert top = default; for (int ring = 0; ring < 3; ring++)
        for (int j = 0; j <= 7; j++)
        {
          float an = j % 7 * 0.8976f + seed, k = ring == 0 ? 1.1f : ring == 1 ? 0.85f : 0.35f, y = ring == 0 ? -0.4f : ring == 1 ? 0.45f : 0.85f; k *= 0.75f + 0.5f * Hash(seed + j % 7, ring); var c = col * (0.45f + 0.4f * ring * 0.7f + 0.2f * Cos(an)); var v = ras.At(at + new V3(Cos(an) * k * r, y * r, Sin(an) * k * r), j * 0.3f, ring * 0.3f, c.X, c.Y, c.Z);
          var to = ring == 0 ? ringC : ring == 1 ? ringD : ringE; to[j] = v; if (ring > 0 && j > 0) { var lo = ring == 1 ? ringC : ringD; ras.Quad(ref lo[j - 1], ref lo[j], ref to[j], ref to[j - 1], rock, SkyRaster.TwoSided); }
          if (ring == 2) { if (j == 0) top = v; else ras.Tri(ref top, ref to[j - 1], ref to[j], rock, SkyRaster.TwoSided); }
        }
    }
    readonly SkyVert[] ringD = new SkyVert[64], ringE = new SkyVert[64];

    void DrawFish(Zone z)
    {
      // schools keep to their own stretch and circle there; a beat scatters them for a moment
      for (int c = 0; c < 9; c++)
      {
        double s = z.Glass0 + 60 + c * 105; if (s < camS - 20 || s > camS + 560) continue; int sd = c % 2 * 2 - 1; Pose(s, out var m, out float h); m += Side(h) * (sd * (46 + 26 * Hash(c, z.Seed))) + Up * (Hash(c, 5) * 34 - 12); int hue = (c + z.Seed) % 3;
        var col = hue == 0 ? new V3(1.0f, 0.55f, 0.18f) : hue == 1 ? new V3(0.75f, 0.85f, 0.95f) : new V3(0.95f, 0.85f, 0.25f); col = col * (look.Night ? 0.6f : 0.9f) + look.Lamp * (0.35f * Band(3 + c));
        for (int i = 0; i < 34; i++)
        {
          float a = time * (0.5f + 0.1f * Hash(i, c)) * sd + i * 0.37f, rad = 9 + 9 * Hash(i, c + 9) + 5 * kick; var p = m + new V3(Cos(a) * rad * 1.5f, (Hash(i, c + 20) - 0.5f) * 13 + Sin(a * 2 + i), Sin(a) * rad); var d = new V3(-Sin(a) * 1.5f, 0.15f * Cos(a * 2 + i), Cos(a)).Norm() * sd; float L = 1.3f + 0.7f * Hash(i, 3), wag = Sin(time * 14 + i) * 0.35f; var sdv = V3.Cross(Up, d);
          var nose = ras.At(p + d * L); var t0 = ras.At(p + Up * (L * 0.45f)); var t1 = ras.At(p - Up * (L * 0.45f)); var pe = ras.At(p - d * (L * 0.8f) + sdv * (wag * 0.5f)); var f0 = ras.At(p - d * (L * 1.35f) + Up * (L * 0.4f) + sdv * wag); var f1 = ras.At(p - d * (L * 1.35f) - Up * (L * 0.4f) + sdv * wag);
          Paint(ref nose, 1); Paint(ref t0, 0.7f); Paint(ref t1, 1.25f); Paint(ref pe, 0.8f); Paint(ref f0, 0.7f); Paint(ref f1, 0.7f); ras.Quad(ref nose, ref t0, ref pe, ref t1, null, SkyRaster.TwoSided); ras.Tri(ref pe, ref f0, ref f1, null, SkyRaster.TwoSided);
        }
        void Paint(ref SkyVert v, float k) { v.R = col.X * k; v.G = col.Y * k; v.B = col.Z * k; }
      }
      DrawWhale(z);
    }

    // A whale that crosses over the glass, just ahead.
    void DrawWhale(Zone z)
    {
      double mid = z.Glass0 + 620; float t = (float)((flown - (mid - 430)) / 560); if (t < -0.3f || t > 1.3f) return; int sd = z.Seed % 2 * 2 - 1; Pose(mid + 40 * t, out var c, out float h); var r = Side(h); var f = Fwd(h);
      var d = (r * -sd + f * 0.45f).Norm(); var o = c + d * ((t - 0.55f) * 125) + Up * (40 + 5 * Sin(time * 0.8f)); var side = V3.Cross(Up, d); const int N = 12; var p = ringA; var q = ringB;
      for (int i = 0; i <= N; i++)
      {
        float u = i / (float)N, x = 24 - 50 * u, bend = Sin(time * 1.5f - u * 2.6f) * u * u * 5, w = (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1, 0.06 + u * 0.62 + 0.30 * u * u)), 0.75) * 6.2f + 0.25f;
        for (int j = 0; j <= 10; j++) { float a = j * (float)Math.PI / 5, ca = Cos(a), sa = Sin(a); var col = Mix(new V3(0.62f, 0.75f, 0.78f), new V3(0.10f, 0.22f, 0.30f), Step01(-0.55f, -0.2f, sa)) * (0.55f + 0.35f * Math.Max(0, sa) + 0.25f); if (look.Night) col = col * 0.55f; q[j] = ras.At(o + d * x + side * (ca * w) + Up * (sa * w * 0.85f + bend), u, a, col.X, col.Y, col.Z); }
        if (i > 0) for (int j = 0; j < 10; j++) ras.Quad(ref p[j], ref p[j + 1], ref q[j + 1], ref q[j], null, SkyRaster.TwoSided); var sw = p; p = q; q = sw;
      }
      float fl = Sin(time * 1.5f - 2.6f) * 5; var dark = new V3(0.12f, 0.25f, 0.33f) * (look.Night ? 0.55f : 1); var tail = o - d * 25 + Up * fl;
      foreach (int k in new[] { -1, 1 })
      {
        Flat(tail + d * 2, tail + side * (k * 8.5f) - d * 5 + Up * (fl * 0.25f), tail + side * (k * 3) - d * 3.4f, tail - d * 1.6f, null, dark, SkyRaster.TwoSided);
        float flap = Sin(time * 1.1f + k) * 2.5f; Flat(o + d * 11 + side * (k * 5), o + d * 7 + side * (k * 5), o + d * 0.5f + side * (k * 15) - Up * (3 - flap), o + d * 3 + side * (k * 15.5f) - Up * (3 - flap), null, dark, SkyRaster.TwoSided);
      }
    }

    void DrawGlass(Zone z)
    {
      if (z.Kind != Kind.Tunnel || camS > z.Glass1 || camS + InView < z.Glass0) return;
      // light falling through the water
      for (double s = Math.Floor(Math.Max(camS, z.Glass0 - 40) / 46) * 46; s < Math.Min(camS + 520, z.Glass1 + 120); s += 46)
      {
        int k = (int)(s / 46); Pose(s, out var p, out float h); var at = p + Side(h) * ((Hash(k, 1) - 0.5f) * 230); if (Math.Abs(Hash(k, 1) - 0.5f) < 0.14f) continue; float w = 6 + 16 * Hash(k, 2), a = (0.10f + 0.10f * Hash(k, 3) + 0.10f * Band(k % 12)) * (1 - ras.Haze((float)(s - camS), false)); var lean = new V3(sunDir.X, 0, sunDir.Z) * 45; var r = ras.R; r.Y = 0; r = r.Norm() * w; var c = deepTop * 1.1f;
        var v0 = ras.At(at + Up * 95 + lean - r, 0, 0, c.X, c.Y, c.Z, a); var v1 = ras.At(at + Up * 95 + lean + r, 1, 0, c.X, c.Y, c.Z, a); var v2 = ras.At(at - Up * 45 - lean * 0.5f + r * 1.6f, 1, 1, c.X, c.Y, c.Z, 0); var v3 = ras.At(at - Up * 45 - lean * 0.5f - r * 1.6f, 0, 1, c.X, c.Y, c.Z, 0); ras.Quad(ref v0, ref v1, ref v2, ref v3, beam, SkyRaster.Additive);
      }
      for (int i = 0; i < 70; i++) { double s = Math.Floor(camS / 7) * 7 + i * 7 + 14; if (s < z.Glass0 || s > z.Glass1) continue; int k = (int)(s / 7); Pose(s, out var p, out float h); float rise = (time * (0.05f + 0.05f * Hash(k, 8)) + Hash(k, 9)) % 1; float x = (Hash(k, 7) - 0.5f) * 130; if (Math.Abs(x) < 30) continue; Bill(p + Side(h) * x + Up * (rise * 110 - 50), 0.5f, 0.5f, ring, new V3(0.7f, 0.95f, 1), 0.6f, true); }
      // the panes: a faint sheen that slides over them as the light runs past
      long a0 = (long)(Math.Max(camS, z.Glass0) / Step), b0 = (long)(Math.Min(camS + 420, z.Glass1) / Step);
      for (long i = b0 - 1; i >= a0; i--)
      {
        var n = At(i); var m = At(i + 1); var o = Base(n); var e = Base(m); var r = Side(n.H); var q = Side(m.H); float wave = Kick((float)(n.S - flown) / 380), hz = 1 - ras.Haze((float)(n.S - camS), false); var tint = TunnelTint(n.S);
        for (int j = 4; j < 20; j++)
        {
          float a1 = j * (float)Math.PI * 2 / Seg - 1.5708f, a2 = a1 + (float)Math.PI * 2 / Seg, sh = Sin(j * 1.3f + (float)(n.S % 1000) * 0.06f); float al = (0.05f + 0.10f * Math.Max(0, sh) + 0.10f * wave) * hz; var c = Mix(new V3(0.55f, 0.8f, 0.9f), tint, 0.5f * wave);
          Flat(o + (r * Cos(a1) + Up * Sin(a1)) * Bore, e + (q * Cos(a1) + Up * Sin(a1)) * Bore, e + (q * Cos(a2) + Up * Sin(a2)) * Bore, o + (r * Cos(a2) + Up * Sin(a2)) * Bore, null, c, SkyRaster.Additive, 0, 0, 1, 1, al);
        }
      }
    }
  }
}
