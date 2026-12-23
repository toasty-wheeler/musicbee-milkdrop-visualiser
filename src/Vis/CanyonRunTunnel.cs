using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The tunnel: walls with rings of light that run on the music, revolver doors, forks with closing doors,
  // and the stretch of glass on the sea floor with what swims outside.
  public sealed partial class CanyonRun
  {
    const float Bore = 26; const int Seg = 24;

    // A door across the tunnel. Either a revolver (a drum with one empty chamber that never stops turning, pushed on by the beat)
    // or a fork (several branches; the doors slam shut one by one until a single way is left).
    sealed class Gate
    {
      public double S; public bool Split; public int N, Dir, Way; public float Dist, Hole, Ang, Turn, Len, Since, Flash, Turn0, Rate, Pace; public double From; public bool Locked;
      public float[] Shut; public bool[] Closing;
      // Or a run of barricades, each shutting exactly half of the tube: where they stand, and which way the open half faces.
      // Or the blast doors at the way out, which slide shut from both sides just as the plane gets there.
      public bool Slam, Fan; public bool Plain => Walls == null && !Slam;
      public float Gap(double at, float speed)                             // half of what is left open
      {
        float left = (float)(S - at); if (left > 0) return 3 + (Bore - 3) * Clamp(left / (speed * 2.3f), 0, 1); return left > -36 ? 3 + left / 36 : Math.Max(0, 2 + (left + 36) / 8);
      }
      public double[] Walls; public float[] Faces; public double End => S + (Walls != null || Split ? Len : 0) + (Split ? 0 : 16);
      public float AngleOf(int k) => Ang + (Dir * Turn + k) * (float)(Math.PI * 2) / N;
      public int Open { get { int n = 0; foreach (bool c in Closing) if (!c) n++; return n; } }

      public void Steer(CanyonRun v, ref float x, ref float y, ref float T)
      {
        if (!Slam) return;                                                 // the others: see PickLine
        float t = (float)(S - v.flown) / v.speed;
        if (Slam) { if (t < 2.6f) { x = y = 0; T = Math.Max(0.3f, t); } return; }
      }
    }

    // Through drums, fans and barricades the plane is flown the way a pilot would: look where the gap is going to be, pick one
    // smooth line from here through it and back to the middle, and bank into every turn of that line.
    sealed class Line
    {
      public double[] S; public float[] X, Y; float[] mx, my; float dx, dy, over;            // m: how hard the line bends at each point; d: what it takes to leave the bend the plane is in without a jolt
      public double Last => S[S.Length - 1];
      // The preset one for a run of barricades: a corkscrew that turns at one steady rate, always past the middle of the open half. Eased into, eased out of.
      public bool Spin; double w0, w1; float at0, rate, sx, sy, kx, ky, cx, cy; const float Round = 9.2f, Out = 340;
      public Line(double from, double first, double last, float angle, float rate, float x, float y, float vx, float vy, float bx, float by) { Spin = true; w0 = first; w1 = last; at0 = angle; this.rate = rate; sx = x; sy = y; kx = vx; ky = vy; cx = bx; cy = by; S = new[] { from, last + 20 + Out }; }
      static float Soft(double q) { float t = Clamp((float)q, 0, 1); return t * t * t * (t * (6 * t - 15) + 10); }
      public float Hold(double s) => Soft((s - S[0]) / (w0 - 25 - S[0])) * (1 - Soft((s - w1 - 20) / Out));                        // how much of it is the corkscrew
      public float Phase(double s) => at0 + rate * (float)(s - w0);
      void Spot(double s, out double x, out double y)
      {
        double u = s - S[0], keep = 1 - Soft(u / (w0 - 25 - S[0])), go = 110 * (1 - Math.Exp(-u / 110)), ease = 0.5 * u * u * Math.Exp(-Math.Max(0, u) / 45), hold = Hold(s) * (Round + 0.7 * Math.Sin(s / 71)), a = at0 + rate * (s - w0); x = keep * (sx + kx * go + (cx + kx / 110) * ease) + hold * Math.Cos(a); y = keep * (sy + ky * go + (cy + ky / 110) * ease) + hold * Math.Sin(a);
      }
      public Line(double[] s, float[] x, float[] y, float x0, float y0, float bx, float by) { S = s; X = x; Y = y; mx = Bend(x, x0); my = Bend(y, y0); dx = bx - mx[0]; dy = by - my[0]; over = (float)Math.Min(220, s[1] - s[0]); }
      float[] Bend(float[] v, float slope)                               // a cubic spline: starts along `slope`, ends level
      {
        int n = v.Length; var c = new double[n]; var d = new double[n]; var m = new float[n];
        for (int i = 0; i < n; i++)
        {
          double h0 = i > 0 ? S[i] - S[i - 1] : 0, h1 = i < n - 1 ? S[i + 1] - S[i] : 0, left = i > 0 ? (v[i] - v[i - 1]) / h0 : slope, right = i < n - 1 ? (v[i + 1] - v[i]) / h1 : 0, w = 2 * (h0 + h1) - (i > 0 ? h0 * c[i - 1] : 0);
          c[i] = h1 / w; d[i] = (6 * (right - left) - (i > 0 ? h0 * d[i - 1] : 0)) / w;
        }
        for (int i = n - 1; i >= 0; i--) m[i] = (float)(d[i] - (i < n - 1 ? c[i] * m[i + 1] : 0)); return m;
      }
      public void At(double s, out float x, out float y, out float ax, out float ay)
      {
        if (Spin) { Spot(s, out double x1, out double y1); Spot(s - 3, out double xa, out double ya); Spot(s + 3, out double xb, out double yb); x = (float)x1; y = (float)y1; ax = (float)((xa + xb - 2 * x1) / 9); ay = (float)((ya + yb - 2 * y1) / 9); return; }
        int i = 0; while (i + 2 < S.Length && s > S[i + 1]) i++; float h = (float)(S[i + 1] - S[i]), b = Clamp((float)(s - S[i]) / h, 0, 1), a = 1 - b, p = (a * a * a - a) * h * h / 6, q = (b * b * b - b) * h * h / 6;
        x = a * X[i] + b * X[i + 1] + p * mx[i] + q * mx[i + 1]; y = a * Y[i] + b * Y[i + 1] + p * my[i] + q * my[i + 1]; ax = a * mx[i] + b * mx[i + 1]; ay = a * my[i] + b * my[i + 1]; float u = (float)(s - S[0]) / over; if (u >= 1 || u < 0) return; float e = 1 - u, off = 0.5f * u * u * e * e * e * over * over, pull = e * e * e - 6 * u * e * e + 3 * u * u * e; x += dx * off; y += dy * off; ax += dx * pull; ay += dy * pull;
      }
    }
    Gate drum; Line line; float leanTo, bendX, bendY;                      // bend: how hard the plane's own line bends right now
    void PickLine(Gate g, float dt)
    {
      if (g.Walls != null) { line = new Line(flown - speed * dt, g.Walls[0] + 2, g.Walls[g.Walls.Length - 1] + 2, g.Faces[0], (g.Faces[g.Faces.Length - 1] - g.Faces[0]) / (float)(g.Walls[g.Walls.Length - 1] - g.Walls[0]), ox, oy, vx / speed, vy / speed, bendX, bendY); leanTo = bank; return; }
      var s = new List<double> { flown - speed * dt }; var x = new List<float> { ox }; var y = new List<float> { oy }; void Via(double at, float px, float py) { if (at > s[s.Count - 1] + 5) { s.Add(at); x.Add(px); y.Add(py); } }
      // halfway there it is halfway over, so it does not swing out the other side first
      void Half(double at, float px, float py) { double d = at - flown; if (d < 160) return; float mx = (ox + vx / speed * 50 + px) / 2, my = (oy + vy / speed * 50 + py) / 2, r = (float)Math.Sqrt(mx * mx + my * my); if (r > 13) { mx *= 13 / r; my *= 13 / r; } Via(flown + d / 2, mx, my); }
      if (g.Split) { float a = g.AngleOf(g.Way), px = g.Dist * Cos(a), py = g.Dist * Sin(a); Half(g.S - 12, px, py); foreach (float d in new[] { -12f, 8f, 70f, 140f, g.Len - 60, g.Len + 4 }) Via(g.S + d, px, py); }
      else
      {
        // the drum keeps the pace it has now, so it is plain where the empty chamber will be
        g.From = flown; g.Turn0 = g.Turn; g.Rate = g.Pace / speed; foreach (float d in new[] { -70f, -8f, 15f, 80f }) { float r = g.Dist * (d < -10 ? 0.93f : d > 20 ? 0.90f : 1); float a = g.Ang + g.Dir * (g.Turn0 + g.Rate * (float)(g.S + d - flown)) * (float)(Math.PI * 2) / g.N; if (d < -10) Half(g.S + d, r * Cos(a), r * Sin(a)); Via(g.S + d, r * Cos(a), r * Sin(a)); }
      }
      float ex = x[x.Count - 1], ey = y[y.Count - 1]; Via(s[s.Count - 1] + 340, ex * 0.1f, ey * 0.1f); line = new Line(s.ToArray(), x.ToArray(), y.ToArray(), vx / speed, vy / speed, bendX, bendY); leanTo = bank;
    }
    bool Swoop(Gate g, float dt, out float lean)
    {
      lean = 0; float t = g == null ? 99 : (float)(g.S - flown) / speed;
      if (g != null && !g.Slam && drum != g)
      {
        // a roll for the fun of it, if there is time and room
        if (g.Walls == null && !g.Split && t < 3.5f && t > 3.3f && rollT < 0 && sinceRoll > 3.5f && playing > 0.3f && ox * ox + oy * oy < 64) { rollT = 0; rollDir = rnd.Next(2) * 2 - 1; rolls = 1; sinceRoll = 0; }
        if (t < (g.Split ? 2.1f : g.Walls != null ? 2.5f : 2.3f)) { drum = g; PickLine(g, dt); }
      }
      if (line != null && flown > line.Last) line = null; if (line == null) return false; if (g != null && g == drum && g.Walls == null && !g.Split) g.Locked = t < 0.35f;
      line.At(flown, out float x, out float y, out float ax, out float ay); if (dt > 1e-5f) { vx = (x - ox) / dt; vy = (y - oy) / dt; } ox = x; oy = y; bendX = ax; bendY = ay;
      // the wings lean so that lift points where the line is about to bend: first the bank, then the turn. When it hardly bends, that is up
      line.At(Math.Min(line.Last, flown + speed * 0.16f), out _, out _, out ax, out ay);
      ax = ax * speed * speed + At((long)(flown / Step)).K * 2600; ay = ay * speed * speed + 17; if (line.Spin) { double s = flown + speed * 0.16f; float w = line.Hold(s), a = line.Phase(s); ax = ax * (1 - w) - Cos(a) * 60 * w; ay = ay * (1 - w) - Sin(a) * 60 * w; } float force = (float)Math.Sqrt(ax * ax + ay * ay); leanTo += Turned((float)Math.Atan2(ax, ay) - leanTo) * Ease(dt, 11 * Clamp(force / 16, 0, 1)); lean = bank + Turned(leanTo - bank); return true;
    }
    static float Turned(float a) { a %= (float)(Math.PI * 2); return a > Math.PI ? a - (float)(Math.PI * 2) : a < -Math.PI ? a + (float)(Math.PI * 2) : a; }

    int turnWay = 1;
    void MakeTunnel(Zone z)
    {
      double Snap(double s) => Math.Round(s / Step) * Step; double s0 = z.S0, s = s0 + 400;
      void Drum(double at) { int n = rnd.Next(3) == 0 ? 5 : 6; turnWay = -turnWay; z.Gates.Add(new Gate { S = Snap(at), N = n, Dist = n == 5 ? 15f : 16.2f, Hole = n == 5 ? 8.5f : 7.8f, Ang = Rnd(0, 6), Dir = turnWay }); }
      void Fork(double at) { int n = rnd.Next(3, 5); z.Gates.Add(new Gate { S = Snap(at), Split = true, N = n, Dist = n == 3 ? 14 : 15.2f, Hole = n == 3 ? 9.6f : 9f, Ang = n == 3 ? 1.5708f : 0.7854f, Way = rnd.Next(n), Len = 264, Shut = new float[n], Closing = new bool[n] }); }
      void Barricades(int pattern)
      {
        // a corkscrew: in quarter turns, in quick sixths, or in half turns. It starts beside the plane, so the roll into it and out of it begins and ends upright
        int n = pattern == 0 ? 7 : pattern == 1 ? 10 : 4; double gap = pattern == 0 ? 116 : pattern == 1 ? 86 : 196; int way = rnd.Next(2) * 2 - 1; float step = way * (pattern == 0 ? 1.5708f : pattern == 1 ? 1.0472f : 3.14159f), a = way > 0 ? 0 : 3.14159f;
        var g = new Gate { S = Snap(s), Dist = 12, Walls = new double[n], Faces = new float[n] };
        for (int i = 0; i < n; i++) { g.Walls[i] = Snap(s + i * gap); g.Faces[i] = a + step * i; }
        g.Len = (float)(g.Walls[n - 1] - g.S); z.Gates.Add(g); s += g.Len + 560;
      }
      int first = rnd.Next(3);
      // about three seconds between one thing and the next
      Drum(s); s += 520; Barricades(first); MakeFan(z, Snap(s)); s += 420;
      Fork(s + 130); s += 130 + 264;
      z.Glass0 = Snap(s + 170); z.Glass1 = Snap(z.Glass0 + 1100); z.Marks["jelly"] = z.Glass0 + 330; z.Marks["leak"] = z.Glass1 - 620; s = z.Glass1 + 260;
      Fork(s); s += 264 + 260;
      s += 260; Barricades((first + 1 + rnd.Next(2)) % 3); Drum(s); s += 460;
      z.S1 = Snap(s + 420); z.Gates.Add(new Gate { S = z.S1 - 64, Slam = true, Dir = rnd.Next(2) * 2 - 1 }); foreach (var g in z.Gates) if (g.Split) g.S = Snap(g.S);
      z.Height.Add((s0 + 60, 36)); z.Height.Add((z.Glass0 - 60, -62)); z.Height.Add((z.Glass1 + 60, -66)); z.Height.Add((z.S1 - 120, 36));
      double q = s0 + 220; while (q < z.S1 - 700) { bool wide = q > z.Glass0 - 200 && q < z.Glass1; q = AddTurn(z, q, wide ? Rnd(0.35f, 0.5f) : Rnd(0.35f, 0.6f), wide ? 700 : Rnd(420, 560)) + Rnd(20, 90); }
      z.Turns.RemoveAll(t => t.S + t.Len > z.S1 - 250);
      AddTurn(z, z.S1 - 640, 0.42f, 430);                                 // hides the way out until the last moment
    }

    Gate NextGate(double s) { foreach (var z in zones) { if (z.Kind != Kind.Tunnel) continue; foreach (var g in z.Gates) if (g.End > s) return g.S < s + 1400 ? g : null; } return null; }

    void RunGates(float dt)
    {
      foreach (var z in zones) foreach (var g in z.Gates)
        {
          double left = g.S - flown; if (left > 1100 || left < -400 || !g.Plain) continue; float t = (float)left / speed; g.Since += dt; g.Flash *= (float)Math.Exp(-dt * 4);
          if (g.Split)
          {
            int open = g.Open;
            if (open > 1 && t < 2.0f + (open - 1) * Math.Max(0.33f, Math.Min(0.75f, 60 / ears.Bpm)) && (ears.NewBeat && g.Since > 0.3f || t < 1.8f + (open - 1) * 0.32f && g.Since > 0.12f || t < 1.6f))
            {
              int k; do k = rnd.Next(g.N); while (k == g.Way || g.Closing[k]); g.Closing[k] = true; g.Since = 0; g.Flash = 1;
            }
            for (int k = 0; k < g.N; k++) if (g.Closing[k]) g.Shut[k] = Math.Min(1, g.Shut[k] + dt / 0.28f);
          }
          else
          {
            // always turning; every beat gives it a push
            float beats = Clamp(ears.Bpm, 70, 160) / 60; float make = beats * (g.Fan ? 0.95f : 1); g.Pace = make * (0.44f + 0.16f * energy); if (g.Rate > 0) g.Turn = g.Turn0 + g.Rate * (float)(flown - g.From); else g.Turn += dt * make * (0.28f + 0.16f * energy + 0.55f * kick);
          }
        }
    }

    // For the tests: how far from the middle of each hole the plane was as it went through, and how well it stayed inside.
    static int doorsMet, doorsHit; static float worstMiss; double lastDoor = -1;
    public static string DoorLog() => $"{FeelLog()}; {doorsMet} doors, {doorsHit} hit, worst miss {worstMiss:0.0} m, camera {eyeMiss:0.0} m; {wallsMet} half walls, closest {wallGap:0.0} m, camera {wallCam:0.0} m; {RollCount} rolls; wing tips {tubeRoom:0.0} m from the tunnel wall at the closest, {tubeAt}; {spans} bridges, closest pass {gap:0.0} m, lowest flight {low:0.0} m; {overs} trestles, camera {ridgeCam:0.0} m above; {slams} blast doors, {squeeze:0.0} m to spare, camera {slamCam:0.0} m; {shots} rounds, nearest {nearest:0.0} m, {dodges} dodges, ships {shipGap:0.0} m; {soaked} waterfalls; {TrickLog()}; war {fired} shots, lowest {warLow:0}, {taken} taken";
    // How it feels to sit in it, in the tunnel: sideways pull, how fast that changes, and how fast it rolls. The middle, the worst twentieth and the peak of each.
    static readonly List<float>[] feel = { new List<float>(), new List<float>(), new List<float>() }; float feelVx, feelVy, feelAx, feelAy;
    void Feel(Zone z, float dt)
    {
      if (dt < 1e-5f) return; float k = Ease(dt, 25), px = feelVx, py = feelVy; feelVx += (vx - feelVx) * k; feelVy += (vy - feelVy) * k; float ax = (feelVx - px) / dt, ay = (feelVy - py) / dt, jx = ax - feelAx, jy = ay - feelAy; feelAx = ax; feelAy = ay; if (z.Kind != Kind.Tunnel || flown < z.S0 + 100 || flown > z.S1 - 100 || feel[0].Count > 60000) return;
      if (Environment.GetEnvironmentVariable("CR_FEEL") == "1" && (ax * ax + ay * ay > 6000)) { var q = NextGate(flown - 200); Console.WriteLine($"HARD {Math.Sqrt(ax * ax + ay * ay):0} at {(q == null ? 0 : flown - q.S):0} {(q == null ? "-" : q.Walls != null ? "walls" : q.Split ? "fork" : q.Slam ? "slam" : q.Fan ? "fan" : "drum")} line {line != null} from start {flown - z.S0:0} ox {ox:0.0} oy {oy:0.0}"); }
      feel[0].Add((float)Math.Sqrt(ax * ax + ay * ay)); feel[1].Add((float)Math.Sqrt(jx * jx + jy * jy) / dt); feel[2].Add(Math.Abs(bankV));
    }
    public static string FeelLog() { string s = ""; for (int i = 0; i < 3; i++) { var l = feel[i]; if (l.Count == 0) continue; l.Sort(); s += $"{(i == 0 ? "pull" : i == 1 ? ", change" : ", roll rate")} {l[l.Count / 2]:0.0}/{l[l.Count * 95 / 100]:0.0}/{l[l.Count - 1]:0.0}"; } return s; }
    static float tubeRoom = 99; static string tubeAt = "";
    static int slams; static float squeeze = 99, slamCam = 99; static int overs; static float ridgeCam = 99, shipGap = 999;
    static int wallsMet; static float wallGap = 99, wallCam = 99; static int spans; static float eyeMiss; public static int RollCount; static float gap = 99, low = 99;
    void CheckDoors(double was)
    {
      Pose(flown, out var o, out float oh); { var z = ZoneAt(flown); bool fork = false; if (z.Kind == Kind.Tunnel && flown > z.S0 + 30 && flown < z.S1 - 30) { string by = "open tunnel"; foreach (var g in z.Gates) { if (g.Split && flown > g.S - 5 && flown < g.S + g.Len + 12) fork = true; if (flown > g.S - 330 && flown < g.End + 330) by = (g.Walls != null ? "barricades" : g.Fan ? "fan" : g.Slam ? "blast doors" : g.Split ? "fork" : "drum") + $" {flown - g.S:0} m, plane {Math.Sqrt(ox * ox + oy * oy):0.0} m out"; } if (!fork) foreach (int k in new[] { -1, 1 }) { var tip = pos + pr * (k * jet.Tip.X * jet.Long) - o; float x = V3.Dot(tip, Side(oh)), room = Bore - (float)Math.Sqrt(x * x + tip.Y * tip.Y); if (room < tubeRoom) { tubeRoom = room; tubeAt = by; } } } }
      foreach (var z in zones) foreach (var g in z.Gates) if (g.Walls != null) for (int i = 0; i < g.Walls.Length; i++)
            {
              float c = Cos(g.Faces[i]), n = Sin(g.Faces[i]); double at = g.Walls[i]; if (at > was && at <= flown) wallsMet++;
              if (flown > at - 9 && flown < at + 13) { float m = ox * c + oy * n - 7 * Math.Abs(Cos(bank + roll) * c - Sin(bank + roll) * n); wallGap = Math.Min(wallGap, m); if (m < 1) doorsHit++; }      // wing tips too
              if (camS > at - 3 && camS < at + 6) { Passed(camS, out float hx, out float hy); wallCam = Math.Min(wallCam, hx * c + (hy + camUp) * n); }
            }
      foreach (var z in zones) foreach (var b in z.Bridges) if (b.S > was && b.S <= flown) { spans++; float y = pos.Y, clear = !b.Over ? b.Y - 2 - y : Math.Min(y - b.Y - (b.Kind == 5 ? 6 : 1), b.Kind == 6 ? b.Y + WindowHigh - 2 - y : 99); if (b.Kind == 1) clear = Math.Min(clear, 30 - Math.Abs(ox)); else clear = Math.Min(clear, 32 - Math.Abs(ox)); gap = Math.Min(gap, clear); }
      foreach (var z in zones) foreach (var q in z.Ships) if (Math.Abs(q.S - flown) < 150) { var c = ShipAt(q, out var qf, out var qr, out _); var e = pos - c; shipGap = Math.Min(shipGap, Math.Max(Math.Abs(V3.Dot(e, qf)) - q.Size * 0.5f, Math.Abs(V3.Dot(e, qr)) - q.Size * (q.Big ? 0.128f : 0.05f)) - 7); }
      foreach (var z in zones) foreach (var g in z.Gates) if (g.Slam)
          {
            if (g.S > was && g.S <= flown) slams++; if (flown > g.S - 9 && flown < g.S + 13) { float room = g.Gap(flown, speed) - Math.Abs(ox) - 6.6f * Math.Abs(Cos(bank + roll)) - 1.5f * Math.Abs(Sin(bank + roll)); squeeze = Math.Min(squeeze, room); if (room < 0) doorsHit++; }
            if (camS > g.S - 2 && camS < g.S + 5) { Passed(camS, out float hx, out _); slamCam = Math.Min(slamCam, g.Gap(flown, speed) - Math.Abs(hx)); }
          }
      foreach (var z in zones) foreach (var b in z.Bridges) if (b.Over) { if (b.S > was && b.S <= flown) overs++; if (Math.Abs(camS - b.S) < 9) ridgeCam = Math.Min(ridgeCam, eye.Y - b.Y - (b.Kind == 5 ? 6 : 1)); if (b.Kind == 6 && Math.Abs(camS - b.S) < 9) ridgeCam = Math.Min(ridgeCam, b.Y + WindowHigh - 2 - eye.Y); }
      foreach (var z in zones) foreach (var r in z.Rails) if (flown > r.S0 && flown < r.S1) gap = Math.Min(gap, Math.Abs(ox - (float)RailX(r, flown)) - 1.5f);
      foreach (var z in zones) foreach (var g in z.Gates) if (g.Plain && g.S > was && g.S <= flown && g.S > lastDoor)
          { lastDoor = g.S; doorsMet++; if (g.Split && (g.Open > 1 || g.Closing[g.Way])) doorsHit++; }
      // for as long as any of the plane is in the hole, and then the camera
      foreach (var z in zones) foreach (var g in z.Gates) if (g.Plain && flown > g.S - 8 && flown < g.S + 15) { float a = g.AngleOf(g.Way), dx = ox - g.Dist * Cos(a), dy = oy - g.Dist * Sin(a), d = (float)Math.Sqrt(dx * dx + dy * dy); worstMiss = Math.Max(worstMiss, d); if (d > 0.7f) doorsHit++; }
      foreach (var z in zones) foreach (var g in z.Gates) if (g.Plain && camS > g.S - 2 && camS < g.S + 8 && !g.Split) { Passed(camS, out float hx, out float hy); float a = g.AngleOf(0), dx = hx - g.Dist * Cos(a), dy = hy + camUp - g.Dist * Sin(a); eyeMiss = Math.Max(eyeMiss, (float)Math.Sqrt(dx * dx + dy * dy)); }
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
      DrawLeakDamage(z);
      foreach (var g in z.Gates) if (g.Walls != null) { for (int w = 0; w < g.Walls.Length; w++) if (g.Walls[w] > camS - 8 && g.Walls[w] < b * Step) DrawBarricade(g, w); } else if (g.Slam) { if (g.S > camS - 1 && g.S < b * Step) DrawSlam(g); } else if (g.S > camS - 12 && g.S < b * Step) if (g.Split) DrawFork(g); else if (g.Fan) DrawFan(g); else DrawDrum(g);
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

    // Two halves of a blast door sliding together, with the daylight in the gap between them.
    void DrawSlam(Gate g) { float w = g.Gap(flown, speed); Jaws(g.S, w, 0, w < Bore - 0.05f ? 0.35f + 0.65f * Math.Max(0, Sin(time * 22)) : 0.25f + 0.3f * kick, 5); }
    void Jaws(double at, float w, float turn, float blink, float thick)
    {
      const int I = SkyRaster.TwoSided | SkyRaster.Inside, G = I | SkyRaster.Glowing, N = 14; const float R = Bore + 0.4f; Pose(at, out var o, out float h); var flat = Side(h); var r = flat * Cos(turn) + Up * Sin(turn); var up = Up * Cos(turn) - flat * Sin(turn); var f = Fwd(h); if (!ras.Sees(o, Bore)) return;
      float high = (float)Math.Sqrt(Math.Max(1, R * R - w * w)); bool moving = w < Bore - 0.05f; var red = new V3(1.5f, 0.18f, 0.10f) * blink; var c = o - f * (thick / 2);
      Washer(c - f * 0.4f, flat, Bore - 1.7f, Bore, null, red, SkyRaster.Glowing, 36); if (!moving) return; var steel = new V3(0.50f, 0.51f, 0.54f) + new V3(0.25f, 0.03f, 0.02f) * blink;
      foreach (int s in new[] { -1, 1 })
      {
        V3 P(float x, float y, float d = 0) => c + r * (s * x) + up * y + f * d; float Rim(float y) => Math.Max(w, (float)Math.Sqrt(Math.Max(0, R * R - y * y)));
        for (int i = 0; i < N; i++)
        {
          float y0 = Lerp(-high, high, i / (float)N), y1 = Lerp(-high, high, (i + 1) / (float)N), x0 = Rim(y0), x1 = Rim(y1), sh = 0.85f + 0.2f * y0 / R; var l = steel * sh;
          var a0 = ras.At(P(w, y0), 0, y0 / 16, l.X, l.Y, l.Z); var a1 = ras.At(P(w, y1), 0, y1 / 16, l.X, l.Y, l.Z); var a2 = ras.At(P(x1, y1), (x1 - w) / 16, y1 / 16, l.X * 0.7f, l.Y * 0.7f, l.Z * 0.7f); var a3 = ras.At(P(x0, y0), (x0 - w) / 16, y0 / 16, l.X * 0.7f, l.Y * 0.7f, l.Z * 0.7f); ras.Quad(ref a0, ref a1, ref a2, ref a3, plate, I);
          // the closing edge: slanted warning stripes in front, the same along its thickness
          float e0 = Math.Min(x0, w + 2.4f), e1 = Math.Min(x1, w + 2.4f); var paint = i % 2 == 0 ? new V3(0.95f, 0.68f, 0.12f) : new V3(0.10f, 0.10f, 0.11f); paint = paint * (0.7f + 0.3f * blink); Flat(P(w, y0, -0.12f), P(w, y1, -0.12f), P(e1, Math.Min(high, y1 + 2), -0.12f), P(e0, Math.Min(high, y0 + 2), -0.12f), null, paint, I); Flat(P(w, y0), P(w, y1), P(w, y1, thick), P(w, y0, thick), null, paint * 0.75f, I);
        }
        Flat(P(w + 2.5f, -high * 0.95f, -0.2f), P(w + 2.5f, high * 0.95f, -0.2f), P(w + 3.1f, high * 0.95f, -0.2f), P(w + 3.1f, -high * 0.95f, -0.2f), null, red, G);
        // arrows pointing at the gap that is left
        if (w < Bore - 9) for (int k = -1; k <= 1; k++) for (int q = -1; q <= 1; q += 2) { float y = k * 11, x = w + 4.4f; Flat(P(x, y, -0.2f), P(x + 3, y + q * 3, -0.2f), P(x + 4.6f, y + q * 3, -0.2f), P(x + 1.6f, y, -0.2f), null, red * 0.8f, G); }
      }
    }

    // Half of the tube walled off, with arrows that run towards the open half.
    void DrawBarricade(Gate g, int no)
    {
      const int I = SkyRaster.TwoSided | SkyRaster.Inside, G = I | SkyRaster.Glowing, N = 14; const float R = Bore + 0.4f, thick = 5;
      double at = g.Walls[no]; Pose(at, out var o, out float h); var r = Side(h); var f = Fwd(h); if (!ras.Sees(o, Bore)) return;
      float a = g.Faces[no], beat = Kick(Math.Max(0, (float)(at - flown)) / 380); var e = r * Cos(a) + Up * Sin(a); var t = Up * Cos(a) - r * Sin(a); var tint = TunnelTint(at);
      var steel = (no % 2 == 0 ? new V3(0.50f, 0.52f, 0.57f) : new V3(0.42f, 0.44f, 0.50f)) + tint * (0.10f + 0.22f * beat); var warn = new V3(1.4f, 0.42f, 0.10f); var c = o - f * (thick / 2);
      for (int i = 0; i < N; i++)
      {
        float q0 = -1.5708f + i * 3.14159f / N, q1 = q0 + 3.14159f / N, x0 = Sin(q0) * R, x1 = Sin(q1) * R, y0 = -Cos(q0) * R, y1 = -Cos(q1) * R; float sh = 0.8f + 0.25f * (t.Y * x0 + e.Y * y0) / R; var l = steel * sh;
        var p0 = ras.At(c + t * x0, x0 / 16, 0, l.X * 1.15f, l.Y * 1.15f, l.Z * 1.15f); var p1 = ras.At(c + t * x1, x1 / 16, 0, l.X * 1.15f, l.Y * 1.15f, l.Z * 1.15f); var p2 = ras.At(c + t * x1 + e * y1, x1 / 16, y1 / 16, l.X * 0.7f, l.Y * 0.7f, l.Z * 0.7f); var p3 = ras.At(c + t * x0 + e * y0, x0 / 16, y0 / 16, l.X * 0.7f, l.Y * 0.7f, l.Z * 0.7f);
        ras.Quad(ref p0, ref p1, ref p2, ref p3, plate, I);
        // the lip: striped, and lit along the middle
        var top = i % 2 == 0 ? new V3(0.75f, 0.55f, 0.12f) : new V3(0.12f, 0.12f, 0.13f); Flat(c + t * x0, c + t * x1, c + t * x1 + f * thick, c + t * x0 + f * thick, null, top * (0.6f + 0.6f * beat), I);
      }
      var lip = c - f * 0.25f; Flat(lip - t * R, lip + t * R, lip + t * R - e * 1.3f, lip - t * R - e * 1.3f, null, Mix(look.Lamp2, new V3(1, 1, 1), 0.25f * beat) * (0.45f + 1.1f * beat), G);
      for (int k = 0; k < 3; k++)
      {
        float y = -20 + k * 6, on = ((beatNo + no) % 3 + 3) % 3 == k ? 0.35f + 1.0f * kick : 0.22f; var tip = lip + e * (y + 4.5f); var glowing = warn * on;
        for (int s = -1; s <= 1; s += 2) { var end = lip + e * y + t * (s * 7f); Flat(tip, end, end - e * 2.6f, tip - e * 2.6f, null, glowing, G); }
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
      DrawDeep(z);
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
