using System;
using System.Collections.Generic;
using System.Reflection;

namespace RetroVis
{
  // The jets and ships (CC BY models, see assets/jets/CREDITS.txt), the plane's flames and trails, the painted-by-code pictures, and the order the route is drawn in.
  public sealed partial class CanyonRun
  {
    sealed class Mesh
    {
      public V3[] P, N; public float[] U, V; public int[] I, Mat; public SkyTex[] Tex; public V3[] Col; public float Draft; public SkyVert[] Out; public V3 Min, Max; public int Glow = -1;       // the part that shines by itself
    }
    sealed class Jet { public string File; public float Long; public V3[] Nozzle; public V3 Tip; public V3 Flame, Paint; }
    // Sizes in lengths of the plane: nozzles and right wing tip.
    static readonly Jet[] jets =
    {
      new Jet { File = "white", Long = 16, Nozzle = new[] { new V3(0.085f, 0.0f, -0.49f), new V3(-0.085f, 0.0f, -0.49f) }, Tip = new V3(0.42f, 0, -0.27f), Flame = new V3(0.35f, 0.7f, 1.3f), Paint = new V3(1, 1, 1) },
      new Jet { File = "grey", Long = 15.5f, Nozzle = new[] { new V3(0.03f, 0.01f, -0.48f), new V3(-0.03f, 0.01f, -0.48f) }, Tip = new V3(0.43f, 0, -0.22f), Flame = new V3(0.4f, 0.8f, 1.2f), Paint = new V3(0.62f, 0.66f, 0.72f) },
      new Jet { File = "black", Long = 15, Nozzle = new[] { new V3(0.05f, 0.02f, -0.35f), new V3(-0.05f, 0.02f, -0.35f) }, Tip = new V3(0.445f, -0.03f, -0.33f), Flame = new V3(1.3f, 0.35f, 1.1f), Paint = new V3(1.5f, 1.5f, 1.7f) },
      new Jet { File = "red", Long = 16.5f, Nozzle = new[] { new V3(0.05f, 0.01f, -0.48f), new V3(-0.05f, 0.01f, -0.48f) }, Tip = new V3(0.43f, 0, -0.13f), Flame = new V3(1.3f, 0.65f, 0.25f), Paint = new V3(1, 1, 1) },
      new Jet { File = null, Long = 17, Nozzle = new[] { new V3(EngX * Wide, EngY, 0.5f - EngT - 0.012f), new V3(-EngX * Wide, EngY, 0.5f - EngT - 0.012f) }, Tip = new V3(0.345f * Wide, -0.009f, -0.25f), Flame = new V3(0.80f, 0.55f, 1.35f), Paint = new V3(0.70f, 0.70f, 0.70f) },
    };
    static readonly Mesh[] jetMesh = new Mesh[5]; static Mesh battleship, destroyer; Jet jet;

    void LoadModels()
    {
      for (int i = 0; i < jets.Length; i++) if (jetMesh[i] == null) { if (jets[i].File == null) { BuildGame(); jetMesh[i] = game; } else jetMesh[i] = Load(jets[i].File, 38); }
      BuildFleet();
    }

    static Mesh Load(string name, float crease)
    {
      byte[] raw; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("RetroVis.jets." + name + ".glb")) { raw = new byte[s.Length]; int at = 0, got; while (at < raw.Length && (got = s.Read(raw, at, raw.Length - at)) > 0) at += got; }
      var m = Model3D.LoadGlbBytes(raw); float k = 1 / (m.Max.Z - m.Min.Z); var mid = (m.Min + m.Max) * 0.5f; V3 F(V3 p) => new V3(-(p.X - mid.X) * k, (p.Y - mid.Y) * k, (p.Z - mid.Z) * k);
      int n = m.Tris.Count; var tris = m.Tris; var face = new V3[n]; var pos = new V3[n * 3]; var near = new Dictionary<(int, int, int), List<int>>();
      for (int i = 0; i < n; i++)
      {
        pos[i * 3] = F(tris[i].A); pos[i * 3 + 1] = F(tris[i].C); pos[i * 3 + 2] = F(tris[i].B); face[i] = V3.Cross(pos[i * 3 + 1] - pos[i * 3], pos[i * 3 + 2] - pos[i * 3]);
        for (int c = 0; c < 3; c++) { var q = Key(pos[i * 3 + c]); if (!near.TryGetValue(q, out var l)) near[q] = l = new List<int>(); l.Add(i); }
      }
      (int, int, int) Key(V3 p) => ((int)Math.Round(p.X * 4000), (int)Math.Round(p.Y * 4000), (int)Math.Round(p.Z * 4000));
      var P = new List<V3>(); var N = new List<V3>(); var U = new List<float>(); var V = new List<float>(); var r = new Mesh { I = new int[n * 3], Mat = new int[n] }; var seen = new Dictionary<(int, int, int, int, int, int, int, int), int>(); float cos = Cos(crease * 0.01745f);
      for (int i = 0; i < n; i++)
      {
        r.Mat[i] = tris[i].Mat; var fn = face[i].Norm();
        for (int c = 0; c < 3; c++)
        {
          var p = pos[i * 3 + c]; var sum = new V3(); foreach (int o in near[Key(p)]) if (V3.Dot(face[o].Norm(), fn) > cos) sum += face[o]; sum = sum.Length() > 1e-12f ? sum * (1 / sum.Length()) : fn;
          float u = c == 0 ? tris[i].Au : c == 1 ? tris[i].Cu : tris[i].Bu, v = c == 0 ? tris[i].Av : c == 1 ? tris[i].Cv : tris[i].Bv; var q = Key(p); var key = (q.Item1, q.Item2, q.Item3, (int)(sum.X * 60), (int)(sum.Y * 60), (int)(sum.Z * 60), (int)(u * 8192), (int)(v * 8192));
          if (!seen.TryGetValue(key, out int id)) { seen[key] = id = P.Count; P.Add(p); N.Add(sum); U.Add(u); V.Add(v); } r.I[i * 3 + c] = id;
        }
      }
      r.P = P.ToArray(); r.N = N.ToArray(); r.U = U.ToArray(); r.V = V.ToArray(); r.Out = new SkyVert[P.Count]; r.Min = F(m.Max); r.Max = F(m.Min); r.Tex = new SkyTex[m.Materials.Count]; r.Col = new V3[m.Materials.Count];
      for (int i = 0; i < r.Tex.Length; i++)
      {
        var t = m.Materials[i].Tex; r.Col[i] = t == null ? C(m.Materials[i].Color & 0xFFFFFF) : new V3(1, 1, 1); if (t == null) continue; int bits = 5; while ((1 << bits) < Math.Max(t.W, t.H) && bits < 10) bits++; int size = 1 << bits;
        r.Tex[i] = new SkyTex(bits, (x, y) => t.Px[Math.Min(t.H - 1, y * t.H / size) * t.W + Math.Min(t.W - 1, x * t.W / size)] | unchecked((int)0xFF000000));
      }
      return r;
    }

    void DrawMesh(Mesh m, V3 at, V3 r, V3 u, V3 f, float size, Func<V3, V3> light, int mode)
    {
      r = r * size; u = u * size; f = f * size; float inv = 1 / size;
      for (int i = 0; i < m.P.Length; i++) { var p = m.P[i]; var n = m.N[i]; var l = light((r * n.X + u * n.Y + f * n.Z) * inv); m.Out[i] = ras.At(at + r * p.X + u * p.Y + f * p.Z, m.U[i], m.V[i], l.X, l.Y, l.Z); }
      for (int i = 0; i < m.Mat.Length; i++)
      {
        int k = m.Mat[i]; var a = m.Out[m.I[i * 3]]; var b = m.Out[m.I[i * 3 + 1]]; var c = m.Out[m.I[i * 3 + 2]]; if (k == m.Glow) { a.R = b.R = c.R = glowPaint.X; a.G = b.G = c.G = glowPaint.Y; a.B = b.B = c.B = glowPaint.Z; ras.Tri(ref a, ref b, ref c, null, mode | SkyRaster.TwoSided | SkyRaster.Glowing); continue; } if (m.Tex[k] == null || m.Glow >= 0) { var q = m.Col[k]; a.R *= q.X; a.G *= q.Y; a.B *= q.Z; b.R *= q.X; b.G *= q.Y; b.B *= q.Z; c.R *= q.X; c.G *= q.Y; c.B *= q.Z; }
        ras.Tri(ref a, ref b, ref c, m.Tex[k], mode | SkyRaster.TwoSided);
      }
    }

    // ---------------- the plane ----------------
    void DrawPlane()
    {
      int which = Math.Max(0, Math.Min(jets.Length - 1, Preset)); jet = jets[which]; var zone = ZoneAt(flown); bool inside = zone.Kind == Kind.Tunnel; bool glass = inside && flown > zone.Glass0 - 20 && flown < zone.Glass1 + 20;
      float day = inside ? Math.Max(Step01(150, 0, (float)(flown - zone.S0)), Step01(200, 0, (float)(zone.S1 - flown))) : 1; var tint = TunnelTint(flown); float beat = 0.35f + 0.85f * kick; if (!inside) { day = 1 - 0.8f * InRock(flown); tint = Mix(tint, look.Lamp2, 0.8f); } float gloom = (1 - 0.35f * Behind(flown));
      DrawMesh(jetMesh[which], pos, pr, pu, pf, jet.Long, n =>
      {
        var v = (pos - eye).Norm(); float edge = 1 + V3.Dot(n, v); edge = Clamp(edge, 0, 1); edge = edge * edge * edge; var c = new V3();
        if (day > 0) { c = Light(n) * 0.85f; var h = (sunDir - v).Norm(); float s = Math.Max(0, V3.Dot(n, h)); s *= s; s *= s; s *= s; s *= s; c += look.Sun * (0.5f * s) + look.Horizon * (0.35f * edge); c = c * (day * gloom); }
        if (day < 1) { var t = new V3(0.30f, 0.32f, 0.36f) * (0.7f + 0.3f * n.Y) + tint * ((0.25f + 0.5f * Math.Abs(V3.Dot(n, pr))) * beat) + tint * (0.6f * edge); if (glass) t += deepTop * (0.35f + 0.35f * n.Y); c += t * (1 - day); }
        return Mul(c, jet.Paint);
      }, inside ? SkyRaster.Inside : 0);
    }
    V3 On(V3 p) => pos + (pr * p.X + pu * p.Y + pf * p.Z) * jet.Long;

    void DrawFlames()
    {
      float push = playing * (0.12f + 0.25f * energy + 1.15f * kick), len = jet.Long * (0.09f + 0.62f * push);      // a pilot light between beats, full burner on them
      foreach (var z in jet.Nozzle)
      {
        var o = On(z);
        for (int k = 0; k < 3; k++)
        {
          float w = (k == 0 ? 0.62f : k == 1 ? 0.42f : 0.22f) * (0.72f + 0.34f * Math.Min(1.3f, push)) * (0.9f + 0.1f * Sin(time * 71 + k)), L = len * (k == 0 ? 1 : k == 1 ? 0.72f : 0.42f) * (0.94f + 0.06f * Sin(time * 53 + k * 2)); var c = k == 2 ? new V3(1, 1, 1) : jet.Flame; float a = k == 0 ? 0.35f : k == 1 ? 0.6f : 0.95f;
          for (int j = 0; j < 8; j++)
          {
            float a0 = j * 0.7854f, a1 = a0 + 0.7854f; var d0 = pr * Cos(a0) + pu * Sin(a0); var d1 = pr * Cos(a1) + pu * Sin(a1); var p0 = ras.At(o + d0 * w, 0, 0, c.X, c.Y, c.Z, a); var p1 = ras.At(o + d1 * w, 0, 0, c.X, c.Y, c.Z, a);
            var q0 = ras.At(o + jetOut * (L * 0.3f) + d0 * (w * 1.05f), 0, 0, c.X, c.Y, c.Z, a * 0.6f); var q1 = ras.At(o + jetOut * (L * 0.3f) + d1 * (w * 1.05f), 0, 0, c.X, c.Y, c.Z, a * 0.6f); var t = ras.At(o + jetOut * L, 0, 0, c.X * 0.8f, c.Y * 0.6f, c.Z * 0.6f, 0); ras.Quad(ref p0, ref p1, ref q1, ref q0, null, SkyRaster.Additive); ras.Tri(ref q0, ref q1, ref t, null, SkyRaster.Additive);
          }
        }
        for (int j = 1; j <= 4; j++) Bill(o + jetOut * (len * 0.13f * j), 0.5f, 0.5f, glow, new V3(1, 0.95f, 0.9f), Clamp(push * 1.3f - 0.35f - 0.12f * j, 0, 0.9f), true, 0, false);      // shock diamonds
        Bill(o + jetOut * 0.7f, 1.1f + 2.1f * push, 1.1f + 2.1f * push, glow, jet.Flame, 0.12f + 0.42f * push, true, 0, false);
      }
    }

    // White ribbons off the wing tips: long and thick when it pulls hard, a hair when it doesn't.
    struct Bit { public double X, Z; public float Y, A, Age; }
    readonly List<Bit>[] trail = { new List<Bit>(), new List<Bit>() }; float trailT;
    void DrawTrails(float dt)
    {
      trailT += dt; bool add = trailT > 0.012f; if (add) trailT = 0;
      for (int k = 0; k < 2; k++)
      {
        var l = trail[k]; var p = On(new V3(jet.Tip.X * (k * 2 - 1), jet.Tip.Y, jet.Tip.Z)); for (int i = 0; i < l.Count; i++) { var b = l[i]; b.Age += dt; l[i] = b; } l.RemoveAll(b => b.Age > 1.1f);
        var now = new Bit { X = p.X + originX, Y = p.Y, Z = p.Z + originZ, A = Clamp(g_ * 0.95f - 0.22f, 0, 0.8f) }; if (add || l.Count == 0) l.Add(now); else l[l.Count - 1] = now;
        var c = ZoneAt(flown).Kind == Kind.Tunnel ? new V3(0.6f, 0.65f, 0.7f) + TunnelTint(flown) * 0.4f : look.Sky * 0.9f + look.Sun * 0.6f; SkyVert a0 = default, a1 = default;
        for (int i = 0; i < l.Count; i++)
        {
          var b = l[i]; var q = new V3((float)(b.X - originX), b.Y, (float)(b.Z - originZ)); var o = i + 1 < l.Count ? l[i + 1] : i > 0 ? l[i - 1] : b; var d = new V3((float)(o.X - originX), o.Y, (float)(o.Z - originZ)) - q; if (i + 1 == l.Count) d = d * -1; if (d.Length() < 1e-4f) d = pf;
          var s = V3.Cross(d, q - eye).Norm() * (0.06f + b.Age * 0.55f * (0.4f + b.A)); float al = b.A * (1 - b.Age / 1.1f) * Math.Min(1, (V3.Dot(q - eye, ras.Fw) - 2) / 7); if (al < 0) al = 0; var v0 = ras.At(q - s, 0.02f, 0.5f, c.X, c.Y, c.Z, al); var v1 = ras.At(q + s, 0.98f, 0.5f, c.X, c.Y, c.Z, al); if (i > 0) ras.Quad(ref a0, ref a1, ref v1, ref v0, soft, SkyRaster.Blend); a0 = v0; a1 = v1;
        }
      }
    }

    // The next canyon melts out of the haze as it comes nearer: 1 = not to be seen yet.
    float FadeOf(Zone z) => z.S0 <= 0 ? 0 : Step01(620, OutView - 20, (float)(z.S0 - camS));

    void DrawRoute(Zone here)
    {
      long a = (long)(camS / Step) - 1, b = (long)((camS + (here.Kind == Kind.Tunnel && deep ? InView : OutView)) / Step);
      foreach (var z in zones)
      {
        if (z.S1 < camS - Step || z.S0 > b * Step) continue;
        if (z.Kind == Kind.Canyon) { if (deep) continue; float fade = FadeOf(z); if (fade >= 0.995f) continue; if (fade > 0) { ras.Mark = SkyRaster.Faint; ras.Fade = fade; } DrawCanyon(z, a, b); ras.Mark = 0; } else if (z.Kind == Kind.Tunnel) { if (z.S0 < camS + OutView) DrawTunnel(z, a, b); }
      }
    }

    // ---------------- pictures ----------------
    static SkyTex rock, sand, panel, plate, brick, lattice, wood, windows, foam, spume, puff, glow, waves, clouds, hex, beam, foil, soft, ring, disc;
    static float Tile(float x, float y, int n, int seed)                  // noise that repeats every n
    {
      float fx = (float)Math.Floor(x), fy = (float)Math.Floor(y); int ix = ((int)fx % n + n) % n, iy = ((int)fy % n + n) % n, jx = (ix + 1) % n, jy = (iy + 1) % n; fx = Smooth(x - fx); fy = Smooth(y - fy); int s = seed * 57;
      return Lerp(Lerp(Hash(ix + s, iy), Hash(jx + s, iy), fx), Lerp(Hash(ix + s, jy), Hash(jx + s, jy), fx), fy);
    }
    static float Many(float u, float v, int n, int octaves, int seed) { float s = 0, a = 0.5f, t = 0; for (int i = 0; i < octaves; i++, n *= 2, a *= 0.5f) { s += a * Tile(u * n, v * n, n, seed + i); t += a; } return s / t; }

    static void MakePictures()
    {
      if (rock != null) return; int A(float a, float g) => SkyTex.Argb(a, g, g, g); int Gray(float g) => SkyTex.Argb(1, g, g, g);
      rock = new SkyTex(9, (x, y) =>
      {
        float u = x / 512f, v = y / 512f, w = Many(u, v, 4, 3, 1) * 0.05f, bed = Many(u * 0.999f, v + w, 1, 1, 0); float beds = Tile(u * 2, (v + w * 1.6f) * 7, 7, 17), joint = 1 - Clamp(Math.Abs(((v + w * 1.6f) * 7 + 7) % 1 - 0.5f) * 14, 0, 1); float strata = Tile(u * 3 + 5, (v + w) * 40, 40, 11) * 0.6f + Tile(u * 5, (v + w) * 96, 96, 14) * 0.4f, g = Many(u, v, 8, 6, 3);
        float crack = Math.Abs(Tile(u * 14 + 0.6f * g, v * 3, 14, 21) * 0.7f + Tile(u * 28, v * 6, 28, 22) * 0.3f - 0.5f) * 9; float h = Many(u, v, 16, 4, 31) - Many(u + 0.006f, v + 0.008f, 16, 4, 31); float l = 0.72f + 0.26f * (strata - 0.5f) + 0.42f * (g - 0.5f) + 1.0f * h - 0.22f * joint; l *= 0.80f + 0.20f * Clamp(crack, 0, 1); l *= 0.80f + 0.42f * beds; return SkyTex.Argb(1, l * 1.02f, l * (0.80f + 0.30f * beds), l * (0.70f + 0.45f * beds));
      });
      sand = new SkyTex(8, (x, y) => { float u = x / 256f, v = y / 256f; float g = Many(u, v, 6, 5, 40), r = Sin((v * 14 + 1.6f * Many(u, v, 3, 2, 44)) * 6.2832f); float peb = Tile(u * 64, v * 64, 64, 47) > 0.86f ? -0.14f : 0; return Gray(0.72f + 0.45f * (g - 0.5f) + 0.018f * r + peb); });
      panel = new SkyTex(8, (x, y) => { float u = x / 256f, v = y / 256f; float g = Many(u, v, 6, 5, 50); bool seam = x % 128 < 2 || y % 64 < 2; float streak = Many(u, 0.3f, 32, 2, 55) * (y % 64 / 64f); return Gray((seam ? 0.45f : 0.80f) + 0.25f * (g - 0.5f) - 0.12f * streak); });
      plate = new SkyTex(8, (x, y) =>
      {
        float u = x / 256f, v = y / 256f; int cx = x / 64, cy = (y + (cx % 2) * 32) % 256 / 64, px = x % 64, py = (y + (cx % 2) * 32) % 64; float g = 0.62f + 0.22f * Hash(cx * 7, cy * 3 + 1) + 0.16f * (Many(u, v, 8, 4, 60) - 0.5f);
        if (px < 2 || py < 2) g *= 0.35f; else if (px == 2 || py == 2) g *= 1.3f; if ((px == 7 || px == 58) && (py == 7 || py == 58 || py == 32)) g *= 0.5f; if (Hash(cx, cy + 40) > 0.6f && px > 14 && px < 50 && py > 18 && py < 46) g *= (py / 4) % 2 == 0 ? 0.55f : 0.9f; return Gray(g);
      });
      hex = new SkyTex(8, (x, y) => { float gx = x / 64f, gy = y / 64f; float row = (float)Math.Floor(gy); float ox = gx + ((int)row & 1) * 0.5f, fx = ox - (float)Math.Floor(ox) - 0.5f, fy = gy - row - 0.5f; float d = Math.Max(Math.Abs(fx), Math.Abs(fx) * 0.5f + Math.Abs(fy) * 0.87f); return Gray(d > 0.44f ? 0.28f : d > 0.40f ? 1.0f : 0.60f + 0.2f * Hash((int)Math.Floor(ox) & 3, (int)row)); });
      brick = new SkyTex(8, (x, y) => { int row = y / 32, ox = (x + (row & 1) * 32) & 255; bool gap = y % 32 < 3 || ox % 64 < 3; return Gray((gap ? 0.55f : 0.68f + 0.22f * Hash(ox / 64, row)) + 0.3f * (Many(x / 256f, y / 256f, 12, 4, 70) - 0.5f)); });
      lattice = new SkyTex(7, (x, y) => { int a = Math.Min(Math.Abs(x - y), Math.Abs(x - (127 - y))); bool on = a < 9 || x < 7 || x > 120 || y < 9 || y > 118; return SkyTex.Argb(on ? 1 : 0, 0.85f, 0.85f, 0.85f); });
      wood = new SkyTex(7, (x, y) => { float u = x / 128f, v = y / 128f; return Gray(0.62f + 0.5f * (Tile(u * 32, v * 2, 32, 160) - 0.5f) + 0.25f * (Many(u, v, 8, 3, 163) - 0.5f) - (x % 64 < 3 ? 0.3f : 0)); });
      windows = new SkyTex(6, (x, y) => { int p = x % 32; bool on = p > 4 && p < 28 && y > 12 && y < 52; return Gray(on ? 1f : 0.16f); });
      foam = new SkyTex(7, (x, y) => { float u = x / 128f, v = y / 128f; float s = Tile(u * 9, v * 2, 18, 80) * 0.35f + Tile(u * 21, v * 3, 21, 81) * 0.40f + Tile(u * 42, v * 6, 42, 82) * 0.25f, e = Math.Min(1, Math.Min(u, 1 - u) * 9); return A(Clamp((s - 0.27f) * 2.4f, 0, 1) * e, 0.85f + 0.15f * s); });
      spume = new SkyTex(8, (x, y) => { float u = x / 256f, v = y / 256f, big = Many(u, v, 5, 3, 130), lace = 1 - Math.Abs(Many(u, v, 11, 3, 135) * 2 - 1) * 2.4f, fine = Many(u, v, 32, 3, 139); float a = Clamp((big - 0.40f) * 3.2f + (lace - 0.45f) * 0.9f + (fine - 0.5f) * 1.6f, 0, 1); return A(a, 0.82f + 0.2f * fine); });
      puff = new SkyTex(7, (x, y) => { float u = x / 63.5f - 1, v = y / 63.5f - 1, r = (float)Math.Sqrt(u * u + v * v), n = Many(x / 128f, y / 128f, 5, 4, 90); float a = Clamp((1 - r) * 1.7f + (n - 0.55f) * 1.5f, 0, 1) * Clamp((1 - r) * 5, 0, 1); return A(a * a * (3 - 2 * a), 0.82f + 0.22f * (0.5f - 0.5f * v) + 0.2f * (n - 0.5f)); });
      glow = new SkyTex(6, (x, y) => { float u = x / 31.5f - 1, v = y / 31.5f - 1, r = Math.Min(1, (float)Math.Sqrt(u * u + v * v)); float a = 1 - r; return A(a * a * (0.6f + 0.4f * a * a), 1); });
      ring = new SkyTex(5, (x, y) => { float u = x / 15.5f - 1, v = y / 15.5f - 1, r = (float)Math.Sqrt(u * u + v * v); return A(r > 0.95f ? 0 : r > 0.68f ? 0.9f : 0.2f, 1); });
      disc = new SkyTex(7, (x, y) => { float u = x / 63.5f - 1, v = y / 63.5f - 1, r = (float)Math.Sqrt(u * u + v * v); return A(Clamp((0.94f - r) * 30, 0, 1), 0.8f + 0.5f * (Many(x / 128f, y / 128f, 4, 4, 95) - 0.5f)); });
      beam = new SkyTex(5, (x, y) => { float u = Math.Abs(x / 15.5f - 1); return A((1 - u) * (1 - u), 1); });
      soft = new SkyTex(5, (x, y) => { float u = Math.Abs(x / 15.5f - 1); return A(Clamp((1 - u) * 1.6f, 0, 1), 1); });
      foil = new SkyTex(5, (x, y) => Gray(0.8f + 0.2f * Sin(y * 0.8f)));
      waves = new SkyTex(8, (x, y) =>
      {
        float H(float a, float b) => Many(a, b, 5, 5, 100) * 0.65f + (1 - Math.Abs(Many(a, b, 9, 3, 107) * 2 - 1)) * 0.35f; float u = x / 256f, v = y / 256f, e = 1 / 256f, h = H(u, v); return SkyTex.Argb(1, 0.5f + (H(u + e, v) - H(u - e, v)) * 5, 0.5f + (H(u, v + e) - H(u, v - e)) * 5, Clamp(h * 1.8f - 0.4f, 0, 1));
      });
      clouds = new SkyTex(9, (x, y) =>
      {
        float D(float a, float b) { float w = Many(a, b, 3, 2, 120) * 0.12f, big = Many(a + w, b + w, 3, 7, 123); return Clamp((big - 0.47f) * 4.2f, 0, 1); } float u = x / 512f, v = y / 512f, d = D(u, v), toward = D(u + 0.012f, v + 0.02f); return SkyTex.Argb(d * 0.92f, Clamp(0.85f - 0.75f * (toward - 0.2f) * d + 0.25f * (d - toward) * 3, 0, 1), 0, 0);
      });
    }
  }
}
