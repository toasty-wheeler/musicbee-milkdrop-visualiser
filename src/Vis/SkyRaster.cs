using System;
using System.Threading.Tasks;

namespace RetroVis
{
  // A square picture with smaller copies of itself for the distance. Pixels are ARGB.
  public sealed class SkyTex
  {
    public readonly int[][] Mip; public readonly int Bits, Size;
    public SkyTex(int bits, Func<int, int, int> pixel)
    {
      Bits = bits; Size = 1 << bits; Mip = new int[bits + 1][];
      var p = new int[Size * Size];
      Parallel.For(0, Size, y => { for (int x = 0; x < Size; x++) p[y * Size + x] = pixel(x, y); });
      Mip[0] = p;
      for (int m = 1; m <= bits; m++)
      {
        int n = Size >> m, o = n * 2; var q = new int[n * n]; var b = Mip[m - 1];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
          {
            int a0 = b[2 * y * o + 2 * x], a1 = b[2 * y * o + 2 * x + 1], a2 = b[(2 * y + 1) * o + 2 * x], a3 = b[(2 * y + 1) * o + 2 * x + 1], r = 0;
            for (int sh = 0; sh < 32; sh += 8) r |= ((((a0 >> sh) & 255) + ((a1 >> sh) & 255) + ((a2 >> sh) & 255) + ((a3 >> sh) & 255) + 2) >> 2) << sh;
            q[y * n + x] = r;
          }
        Mip[m] = q;
      }
    }
    public static int Argb(float a, float r, float g, float b) => (B(a) << 24) | (B(r) << 16) | (B(g) << 8) | B(b);
    static int B(float v) => v <= 0 ? 0 : v >= 1 ? 255 : (int)(v * 255 + 0.5f);
  }

  // Corner of a triangle, in camera space: position, texture place, light colour (1 = as painted), opacity.
  public struct SkyVert { public float X, Y, Z, U, V, R, G, B, A; }

  // The 3D painter behind Canyon Run: textured triangles with a light colour per corner and a depth buffer,
  // then one pass that lays the haze, the sky and the reflecting water over the picture, then see-through things.
  // Everything is queued and drawn by several threads, each looking after its own rows.
  public sealed unsafe class SkyRaster
  {
    public const int Inside = 1, Glowing = 2, Cut = 4, TwoSided = 8, Additive = 16, Blend = 32, Faint = 64;   // Inside: in the tunnel (own haze, no water, no sky)
    const float Near = 0.6f;

    public int W, H; int[] px; float[] zb = new float[1];
    public int Mark; public float Fade;                 // Mark = Faint: what is queued now is still melting out of the sky, Fade of the way hidden
    public V3 Cam, R, U, Fw; public float F, Cx, Cy;

    struct Cmd
    {
      public SkyTex Tex; public int Mode, Y0, Y1;
      public float Xa, Ya, Dl, Xb, Yb, D0, Xc, D1;      // edges: long, upper, lower
      public bool LongLeft;
      public float I, Ix, Iy, U, Ux, Uy, V, Vx, Vy, R, Rx, Ry, G, Gx, Gy, B, Bx, By, A, Ax, Ay, Dens;
    }
    Cmd[] cmds = new Cmd[16384]; int n;
    const int Bands = 40;
    readonly int[][] bin = new int[Bands][]; readonly int[] binN = new int[Bands];
    public int Count => n;

    static readonly ParallelOptions threads = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(12, Environment.ProcessorCount * 3 / 4)) };
    public SkyRaster() { for (int i = 0; i < Bands; i++) bin[i] = new int[4096]; }

    public void Begin(Surface s, V3 cam, V3 target, float fov, float roll)
    {
      W = s.W; H = s.H; px = s.Px;
      if (zb.Length != W * H) zb = new float[W * H];
      Cam = cam; Fw = (target - cam).Norm();
      var r0 = V3.Cross(new V3(0, 1, 0), Fw).Norm(); var u0 = V3.Cross(Fw, r0);
      float c = (float)Math.Cos(roll), sn = (float)Math.Sin(roll);
      R = r0 * c + u0 * sn; U = u0 * c - r0 * sn;
      F = H * fov; Cx = W * 0.5f; Cy = H * 0.5f; n = 0; Array.Clear(binN, 0, Bands);
      Parallel.For(0, Bands, threads, b => { int a = H * b / Bands * W, e = H * (b + 1) / Bands * W; Array.Clear(zb, a, e - a); });
    }

    public SkyVert At(V3 p)
    {
      float x = p.X - Cam.X, y = p.Y - Cam.Y, z = p.Z - Cam.Z; SkyVert v;
      v.X = x * R.X + y * R.Y + z * R.Z; v.Y = x * U.X + y * U.Y + z * U.Z; v.Z = x * Fw.X + y * Fw.Y + z * Fw.Z;
      v.U = v.V = 0; v.R = v.G = v.B = v.A = 1; return v;
    }
    public SkyVert At(V3 p, float u, float v, float r, float g, float b, float a = 1)
    {
      var q = At(p); q.U = u; q.V = v; q.R = r; q.G = g; q.B = b; q.A = a; return q;
    }
    public bool Project(V3 p, out float x, out float y, out float z)
    {
      var v = At(p); z = v.Z; if (z < Near) { x = y = 0; return false; }
      x = Cx + v.X / z * F; y = Cy - v.Y / z * F; return true;
    }
    // Is any of this ball in the picture?
    public bool Sees(V3 p, float r)
    {
      var v = At(p); if (v.Z < -r) return false;
      float hx = Cx / F, hy = Cy / F, z = Math.Max(0, v.Z);
      return Math.Abs(v.X) - r * (1 + hx) < z * hx && Math.Abs(v.Y) - r * (1 + hy) < z * hy;
    }

    public void Quad(ref SkyVert a, ref SkyVert b, ref SkyVert c, ref SkyVert d, SkyTex t, int mode) { Tri(ref a, ref b, ref c, t, mode); Tri(ref a, ref c, ref d, t, mode); }

    static SkyVert Mix(ref SkyVert a, ref SkyVert b, float t)
    {
      SkyVert r; float s = 1 - t;
      r.X = a.X * s + b.X * t; r.Y = a.Y * s + b.Y * t; r.Z = Near; r.U = a.U * s + b.U * t; r.V = a.V * s + b.V * t;
      r.R = a.R * s + b.R * t; r.G = a.G * s + b.G * t; r.B = a.B * s + b.B * t; r.A = a.A * s + b.A * t; return r;
    }

    // Corners clockwise as seen from the front; the back isn't drawn unless TwoSided (or see-through).
    public void Tri(ref SkyVert a, ref SkyVert b, ref SkyVert c, SkyTex t, int mode)
    {
      bool na = a.Z < Near, nb = b.Z < Near, nc = c.Z < Near;
      if (na && nb && nc) return;
      float hx = Cx / F, hy = Cy / F;                                     // wholly past one side of the picture?
      if (a.X > a.Z * hx && b.X > b.Z * hx && c.X > c.Z * hx || -a.X > a.Z * hx && -b.X > b.Z * hx && -c.X > c.Z * hx
        || a.Y > a.Z * hy && b.Y > b.Z * hy && c.Y > c.Z * hy || -a.Y > a.Z * hy && -b.Y > b.Z * hy && -c.Y > c.Z * hy) return;
      float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
      float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nzz = ux * vy - uy * vx, face = nx * a.X + ny * a.Y + nzz * a.Z;
      if (face >= 0 && (mode & (TwoSided | Additive | Blend)) == 0) return;
      float dens = 0;
      if (t != null)
      {
        float area = (float)Math.Sqrt(nx * nx + ny * ny + nzz * nzz) + 1e-9f, mx = a.X + b.X + c.X, my = a.Y + b.Y + c.Y, mz = a.Z + b.Z + c.Z;
        float uv = Math.Abs((b.U - a.U) * (c.V - a.V) - (c.U - a.U) * (b.V - a.V));
        float cos = Math.Abs(face) * 3 / (area * (float)Math.Sqrt(mx * mx + my * my + mz * mz) + 1e-9f);
        dens = (float)Math.Sqrt(uv / area / Math.Max(0.12f, cos)) * t.Size / F;
      }
      if (!na && !nb && !nc) { Put(ref a, ref b, ref c, t, mode, dens); return; }
      // cut off what is behind the eye
      SkyVert p0 = default, p1 = default, p2 = default, p3 = default; int m = 0;
      void Add(ref SkyVert v) { if (m == 0) p0 = v; else if (m == 1) p1 = v; else if (m == 2) p2 = v; else p3 = v; m++; }
      if (!na) Add(ref a); if (na != nb) { var q = Mix(ref a, ref b, (Near - a.Z) / (b.Z - a.Z)); Add(ref q); }
      if (!nb) Add(ref b); if (nb != nc) { var q = Mix(ref b, ref c, (Near - b.Z) / (c.Z - b.Z)); Add(ref q); }
      if (!nc) Add(ref c); if (nc != na) { var q = Mix(ref c, ref a, (Near - c.Z) / (a.Z - c.Z)); Add(ref q); }
      Put(ref p0, ref p1, ref p2, t, mode, dens); if (m == 4) Put(ref p0, ref p2, ref p3, t, mode, dens);
    }

    void Put(ref SkyVert a, ref SkyVert b, ref SkyVert c, SkyTex t, int mode, float dens)
    {
      float ia = 1 / a.Z, ib = 1 / b.Z, ic = 1 / c.Z;
      float ax = a.X * ia * F, ay = -a.Y * ia * F, bx = b.X * ib * F, by = -b.Y * ib * F, cx = c.X * ic * F, cy = -c.Y * ic * F;    // from the middle of the picture
      float x1 = bx - ax, y1 = by - ay, x2 = cx - ax, y2 = cy - ay, area = x1 * y2 - x2 * y1;
      if (area > -0.02f && area < 0.02f || float.IsNaN(area)) return;
      // corners from top to bottom
      float tx = ax, ty = ay, mx = bx, my = by, lx = cx, ly = cy, q;
      if (my < ty) { q = tx; tx = mx; mx = q; q = ty; ty = my; my = q; }
      if (ly < ty) { q = tx; tx = lx; lx = q; q = ty; ty = ly; ly = q; }
      if (ly < my) { q = mx; mx = lx; lx = q; q = my; my = ly; ly = q; }
      int top = (int)Math.Max(0, Math.Ceiling(ty + Cy - 0.5f)), bot = (int)Math.Min(H - 1, Math.Ceiling(ly + Cy - 0.5f) - 1);
      if (top > bot) return;
      float left = Math.Min(ax, Math.Min(bx, cx)) + Cx, right = Math.Max(ax, Math.Max(bx, cx)) + Cx;
      if (right < 0.5f || left > W - 0.5f || Math.Floor(right - 0.5f) < Math.Ceiling(left - 0.5f)) return;
      if (n == cmds.Length) Array.Resize(ref cmds, n * 2);
      ref Cmd m = ref cmds[n];
      m.Tex = t; m.Mode = mode | Mark; m.Y0 = top; m.Y1 = bot; m.Dens = dens;
      m.Xa = tx; m.Ya = ty; m.Dl = (lx - tx) / (ly - ty); m.Yb = my; m.Xb = tx; m.D0 = my > ty ? (mx - tx) / (my - ty) : 0; m.Xc = mx; m.D1 = ly > my ? (lx - mx) / (ly - my) : 0;
      m.LongLeft = tx + (my - ty) * m.Dl < mx;
      float k = 1 / area, d1, d2;
      d1 = ib - ia; d2 = ic - ia; m.Ix = (d1 * y2 - d2 * y1) * k; m.Iy = (d2 * x1 - d1 * x2) * k; m.I = ia - m.Ix * ax - m.Iy * ay;
      if (t != null)
      {
        float s = a.U * ia; d1 = b.U * ib - s; d2 = c.U * ic - s; m.Ux = (d1 * y2 - d2 * y1) * k; m.Uy = (d2 * x1 - d1 * x2) * k; m.U = s - m.Ux * ax - m.Uy * ay;
        s = a.V * ia; d1 = b.V * ib - s; d2 = c.V * ic - s; m.Vx = (d1 * y2 - d2 * y1) * k; m.Vy = (d2 * x1 - d1 * x2) * k; m.V = s - m.Vx * ax - m.Vy * ay;
      }
      { float s = a.R * ia; d1 = b.R * ib - s; d2 = c.R * ic - s; m.Rx = (d1 * y2 - d2 * y1) * k; m.Ry = (d2 * x1 - d1 * x2) * k; m.R = s - m.Rx * ax - m.Ry * ay; }
      { float s = a.G * ia; d1 = b.G * ib - s; d2 = c.G * ic - s; m.Gx = (d1 * y2 - d2 * y1) * k; m.Gy = (d2 * x1 - d1 * x2) * k; m.G = s - m.Gx * ax - m.Gy * ay; }
      { float s = a.B * ia; d1 = b.B * ib - s; d2 = c.B * ic - s; m.Bx = (d1 * y2 - d2 * y1) * k; m.By = (d2 * x1 - d1 * x2) * k; m.B = s - m.Bx * ax - m.By * ay; }
      if ((mode & (Blend | Additive)) != 0) { float s = a.A * ia; d1 = b.A * ib - s; d2 = c.A * ic - s; m.Ax = (d1 * y2 - d2 * y1) * k; m.Ay = (d2 * x1 - d1 * x2) * k; m.A = s - m.Ax * ax - m.Ay * ay; }
      int b0 = top * Bands / H, b1 = bot * Bands / H;
      while (b0 > 0 && H * b0 / Bands > top) b0--; while (b1 < Bands - 1 && H * (b1 + 1) / Bands <= bot) b1++;
      for (int i = b0; i <= b1; i++) { if (binN[i] == bin[i].Length) Array.Resize(ref bin[i], binN[i] * 2); bin[i][binN[i]++] = n; }
      n++;
    }

    // Draws what is queued. Solid things first, then (after Air) the see-through ones.
    public void Flush()
    {
      if (n == 0) return;
      Parallel.For(0, Bands, threads, b =>
      {
        int from = H * b / Bands, to = H * (b + 1) / Bands; var list = bin[b];
        fixed (int* p = px) fixed (float* z = zb)
          for (int i = 0; i < binN[b]; i++) Run(ref cmds[list[i]], from, to, p, z);
      });
      n = 0; Array.Clear(binN, 0, Bands);
    }

    static int Fix(float v) => v > 1048576f ? 1048576 : v < -1048576f ? -1048576 : (int)v;

    void Run(ref Cmd m, int from, int to, int* p, float* z)
    {
      int y0 = Math.Max(m.Y0, from), y1 = Math.Min(m.Y1, to - 1), mode = m.Mode, flag = (mode & 3 | (mode & Faint) >> 3) << 24;
      bool see = (mode & (Blend | Additive)) != 0, add = (mode & Additive) != 0, cut = (mode & Cut) != 0; var tex = m.Tex;
      for (int y = y0; y <= y1; y++)
      {
        float py = y + 0.5f - Cy, xl = m.Xa + (py - m.Ya) * m.Dl, xs = py < m.Yb ? m.Xb + (py - m.Ya) * m.D0 : m.Xc + (py - m.Yb) * m.D1;
        if (!m.LongLeft) { float q = xl; xl = xs; xs = q; }
        int x0 = (int)Math.Max(0, Math.Ceiling(xl + Cx - 0.5f)), x1 = (int)Math.Min(W - 1, Math.Ceiling(xs + Cx - 0.5f) - 1);
        if (x0 > x1) continue;
        float fx = x0 + 0.5f - Cx, iz = m.I + m.Ix * fx + m.Iy * py, zz = 1 / iz;
        float uz = m.U + m.Ux * fx + m.Uy * py, vz = m.V + m.Vx * fx + m.Vy * py, rz = m.R + m.Rx * fx + m.Ry * py, gz = m.G + m.Gx * fx + m.Gy * py, bz = m.B + m.Bx * fx + m.By * py, az = see ? m.A + m.Ax * fx + m.Ay * py : 0;
        float u = uz * zz, v = vz * zz; int r = Fix(rz * zz * 65536), g = Fix(gz * zz * 65536), b = Fix(bz * zz * 65536), a = see ? Fix(az * zz * 65536) : 0;
        int* d = p + y * W + x0; float* dz = z + y * W + x0; int left = x1 - x0 + 1;
        while (left > 0)
        {
          int len = left < 16 ? left : 16; float ie = iz + m.Ix * len, ze = 1 / (ie > 1e-7f ? ie : 1e-7f), inv = len == 16 ? 0.0625f : 1f / len;
          uz += m.Ux * len; vz += m.Vx * len; rz += m.Rx * len; gz += m.Gx * len; bz += m.Bx * len;
          float ue = uz * ze, ve = vz * ze; int re = Fix(rz * ze * 65536), ge = Fix(gz * ze * 65536), be = Fix(bz * ze * 65536);
          int dr = (int)((re - r) * inv), dg = (int)((ge - g) * inv), db = (int)((be - b) * inv), da = 0, ae = 0;
          if (see) { az += m.Ax * len; ae = Fix(az * ze * 65536); da = (int)((ae - a) * inv); }
          // anything of this piece in front?
          bool any = false; { float i = iz; for (int k = 0; k < len; k++, i += m.Ix) if (i > dz[k]) { any = true; break; } }
          if (any)
          {
            if (tex != null)
            {
              float du = (ue - u) * inv, dv = (ve - v) * inv, wide = Math.Max(m.Dens * Math.Min(zz, ze), Math.Max(Math.Abs(du), Math.Abs(dv)) * tex.Size);
              int mip = 0; while (wide > 1.35f && mip < tex.Bits) { wide *= 0.5f; mip++; }
              int bits = tex.Bits - mip, mask = (1 << bits) - 1; float size = 65536f * (1 << bits);
              int ui = (int)((u - (float)Math.Floor(u)) * size) - 32768, vi = (int)((v - (float)Math.Floor(v)) * size) - 32768, dui = Fix(du * size), dvi = Fix(dv * size);
              fixed (int* t = tex.Mip[mip])
                for (int k = 0; k < len; k++, iz += m.Ix, ui += dui, vi += dvi, r += dr, g += dg, b += db, a += da)
                {
                  if (iz <= dz[k]) continue;
                  int tx = ui >> 16 & mask, ty = (vi >> 16 & mask) << bits, tx1 = tx + 1 & mask, ty1 = ty + (1 << bits) & (mask << bits); uint qx = (uint)ui >> 8 & 255, qy = (uint)vi >> 8 & 255;
                  uint c0 = (uint)t[ty + tx], c1 = (uint)t[ty + tx1], c2 = (uint)t[ty1 + tx], c3 = (uint)t[ty1 + tx1];
                  uint l0 = ((c0 & 0xFF00FF) * (256 - qx) + (c1 & 0xFF00FF) * qx) >> 8 & 0xFF00FF, l1 = ((c2 & 0xFF00FF) * (256 - qx) + (c3 & 0xFF00FF) * qx) >> 8 & 0xFF00FF;
                  uint h0 = ((c0 >> 8 & 0xFF00FF) * (256 - qx) + (c1 >> 8 & 0xFF00FF) * qx) >> 8 & 0xFF00FF, h1 = ((c2 >> 8 & 0xFF00FF) * (256 - qx) + (c3 >> 8 & 0xFF00FF) * qx) >> 8 & 0xFF00FF;
                  uint rb = (l0 * (256 - qy) + l1 * qy) >> 8, ag = (h0 * (256 - qy) + h1 * qy) >> 8;
                  int alpha = (int)(ag >> 16 & 255);
                  if (cut && alpha < 120) continue;
                  int cr = (int)(rb >> 16 & 255) * (r >> 8) >> 8, cg = (int)(ag & 255) * (g >> 8) >> 8, cb = (int)(rb & 255) * (b >> 8) >> 8;
                  if (see) { Over(ref d[k], cr, cg, cb, alpha * (a >> 8) >> 8, add); continue; }
                  if (cr > 255) cr = 255; if (cg > 255) cg = 255; if (cb > 255) cb = 255;
                  dz[k] = iz; d[k] = flag | cr << 16 | cg << 8 | cb;
                }
            }
            else
              for (int k = 0; k < len; k++, iz += m.Ix, r += dr, g += dg, b += db, a += da)
              {
                if (iz <= dz[k]) continue;
                int cr = r >> 8, cg = g >> 8, cb = b >> 8;
                if (see) { Over(ref d[k], cr, cg, cb, a >> 8, add); continue; }
                if (cr > 255) cr = 255; if (cg > 255) cg = 255; if (cb > 255) cb = 255;
                dz[k] = iz; d[k] = flag | cr << 16 | cg << 8 | cb;
              }
          }
          iz = ie; zz = ze; u = ue; v = ve; r = re; g = ge; b = be; a = ae; d += len; dz += len; left -= len;
        }
      }
    }

    static void Over(ref int d, int r, int g, int b, int a, bool add)
    {
      if (a <= 0) return; if (a > 256) a = 256;
      int o = d, or = o >> 16 & 255, og = o >> 8 & 255, ob = o & 255;
      if (add) { or += r * a >> 8; og += g * a >> 8; ob += b * a >> 8; }
      else { or += (r - or) * a >> 8; og += (g - og) * a >> 8; ob += (b - ob) * a >> 8; }
      if (or > 255) or = 255; if (og > 255) og = 255; if (ob > 255) ob = 255;
      if (or < 0) or = 0; if (og < 0) og = 0; if (ob < 0) ob = 0;
      d = o & ~0xFFFFFF | or << 16 | og << 8 | ob;
    }

    // ---------------- haze, sky, water ----------------
    public Func<V3, V3> Backdrop;                       // colour of the open air (or open sea) in a direction, 0..1 each
    public V3 InsideFog = new V3(0, 0, 0);
    public float OutDensity = 0.001f, InDensity = 0.002f;
    public SkyTex Clouds; public float CloudHigh = 900, CloudScale = 1 / 5200f, CloudAmount = 1; public double CloudX, CloudZ; public V3 CloudLit = new V3(1, 1, 1), CloudDark = new V3(0.6f, 0.65f, 0.75f);
    public bool Water; public SkyTex Waves; public double WaveX, WaveZ; public float WaveTime, WaveRough = 0.05f; public V3 WaterDeep, SunDir, SunColor; public float FoamLight = 1;
    V3[] grid = new V3[1]; int gw, gh; const int Cell = 24;
    readonly int[] fogOut = new int[1024], fogIn = new int[1024], fogFar = new int[1024]; public float FarFrom = 850, FarTo = 1230; const float FogStep = 1 / 3f;

    public float Haze(float z, bool inside) { float q = z * (inside ? InDensity : OutDensity); return 1 - (float)Math.Exp(-q * q * 1.2f - q * 0.35f); }

    public void Air()
    {
      for (int i = 0; i < 1024; i++) { fogOut[i] = (int)(256 * Haze(i / FogStep, false)); fogIn[i] = (int)(256 * Haze(i / FogStep, true)); float k = Math.Max(0, Math.Min(1, (i / FogStep - FarFrom) / (FarTo - FarFrom))); fogFar[i] = 256 - (int)((256 - fogOut[i]) * (1 - k * k * (3 - 2 * k))); }
      gw = W / Cell + 2; gh = H / Cell + 2; if (grid.Length < gw * gh) grid = new V3[gw * gh];
      Parallel.For(0, gh, threads, y => { for (int x = 0; x < gw; x++) grid[y * gw + x] = Backdrop(Ray(x * Cell, y * Cell).Norm()) * 255f; });
      Parallel.For(0, Bands, threads, b => { fixed (int* p = px) fixed (float* z = zb) for (int y = H * b / Bands; y < H * (b + 1) / Bands; y++) AirRow(y, p + y * W, z + y * W); });
      if (Water && Cam.Y > 0.05f) 
      {
        // every other pixel of every other row is worked out; the ones between are blends, unless they are at an edge
        waveA = (float)((WaveX / 46 + WaveTime * 0.11) % 1); waveB = (float)((WaveZ / 46 + WaveTime * 0.07) % 1); waveC = (float)((WaveX / 171 - WaveTime * 0.021) % 1); waveD = (float)((WaveZ / 171 + WaveTime * 0.031) % 1);
        bool big = W > 1300; int half = (H + 1) / 2, rows = big ? half : H, m = big ? 2 : 1;
        Parallel.For(0, Bands, threads, b => { fixed (int* p = px) fixed (float* z = zb) for (int y = rows * b / Bands; y < rows * (b + 1) / Bands; y++) WaterRow(y * m, p, z, big, false); });
        if (big) Parallel.For(0, Bands, threads, b => { fixed (int* p = px) fixed (float* z = zb) for (int y = half * b / Bands; y < half * (b + 1) / Bands; y++) if (y * 2 + 1 < H) WaterRow(y * 2 + 1, p, z, true, true); });
      }
    }

    V3 Ray(float x, float y) { float a = (x - Cx) / F, b = (Cy - y) / F; return new V3(Fw.X + R.X * a + U.X * b, Fw.Y + R.Y * a + U.Y * b, Fw.Z + R.Z * a + U.Z * b); }

    void AirRow(int y, int* p, float* z)
    {
      int gy = y / Cell, fy = y - gy * Cell; float ty = fy / (float)Cell;
      int show = 256 - (int)(256 * Fade), inR = (int)(InsideFog.X * 255), inG = (int)(InsideFog.Y * 255), inB = (int)(InsideFog.Z * 255);
      for (int gx = 0; gx * Cell < W; gx++)
      {
        V3 a = grid[gy * gw + gx] * (1 - ty) + grid[(gy + 1) * gw + gx] * ty, b = grid[gy * gw + gx + 1] * (1 - ty) + grid[(gy + 1) * gw + gx + 1] * ty;
        int r = (int)(a.X * 65536), g = (int)(a.Y * 65536), bl = (int)(a.Z * 65536), dr = (int)((b.X - a.X) * (65536f / Cell)), dg = (int)((b.Y - a.Y) * (65536f / Cell)), db = (int)((b.Z - a.Z) * (65536f / Cell));
        int x0 = gx * Cell, x1 = Math.Min(W, x0 + Cell);
        bool sky = false; float seen = -1; int fo = 0, fi = 0, inside = inR << 16 | inG << 8 | inB;
        for (int x = x0; x < x1; x += 4, r += dr * 4, g += dg * 4, bl += db * 4)
        {
          int air = Clip(r + dr >> 16) << 16 | Clip(g + dg >> 16) << 8 | Clip(bl + db >> 16);
          for (int i = x; i < x + 4 && i < x1; i++)
          {
            float iz = z[i];
            if (iz <= 0) { int k = i - x, dith = ((i ^ y) & 1) * 24576 + ((i >> 1 ^ y >> 1) & 1) * 12288; p[i] = Clip(r + dr * k + dith >> 16) << 16 | Clip(g + dg * k + dith >> 16) << 8 | Clip(bl + db * k + dith >> 16); sky = true; continue; }   // speckled a little, so smooth skies have no bands
            float d = iz - seen; if (d > iz * 0.01f || d < iz * -0.01f) { seen = iz; float far = FogStep / iz; int at = far > 1023 ? 1023 : (int)far; fo = fogFar[at]; fi = fogIn[at]; }
            int c = p[i], fl = c >> 24, to, f; if ((fl & Inside) != 0) { f = fi; to = inside; } else { f = fo; to = air; }
            if ((fl & Glowing) != 0) f = f * 5 >> 3; if ((fl & 8) != 0) { f = 256 - ((256 - f) * show >> 8); sky = true; } int q = 256 - f;
            p[i] = c & ~0xFFFFFF | (int)(((uint)(c & 0xFF00FF) * (uint)q + (uint)(to & 0xFF00FF) * (uint)f >> 8 & 0xFF00FF) | ((uint)(c & 0xFF00) * (uint)q + (uint)(to & 0xFF00) * (uint)f >> 8 & 0xFF00));
          }
        }
        if (sky && Clouds != null && CloudAmount > 0) CloudCell(x0, x1, y, p, z);
      }
    }
    static int Clip(int v) => v < 0 ? 0 : v > 255 ? 255 : v;

    // The cloud deck: a flat layer high up, lit from the sun's side. Red in the picture = light, alpha = how thick.
    void CloudCell(int x0, int x1, int y, int* p, float* z)
    {
      V3 d0 = Ray(x0 + 0.5f, y + 0.5f), d1 = Ray(x1 + 0.5f, y + 0.5f);
      if (d0.Y < 0.03f || d1.Y < 0.03f) return;
      float t0 = CloudHigh / d0.Y, t1 = CloudHigh / d1.Y, far = CloudHigh / (0.5f * (d0.Y + d1.Y));
      float fade = Math.Min(1, (Math.Min(d0.Y, d1.Y) - 0.03f) * 9) * CloudAmount; int n = x1 - x0; if (fade <= 0) return;
      float u0 = (float)((CloudX + Cam.X + d0.X * t0) * CloudScale % 1), v0 = (float)((CloudZ + Cam.Z + d0.Z * t0) * CloudScale % 1);
      float du = (d1.X * t1 - d0.X * t0) * CloudScale / n, dv = (d1.Z * t1 - d0.Z * t0) * CloudScale / n;
      float wide = Math.Max(Math.Max(Math.Abs(du), Math.Abs(dv)), far * CloudScale / F * (1 + 0.35f / d0.Y)) * Clouds.Size;
      int mip = 0; while (wide > 1.4f && mip < Clouds.Bits) { wide *= 0.5f; mip++; }
      int bits = Clouds.Bits - mip; int[] m = Clouds.Mip[mip]; float s = 1 << bits;
      int pair = W > 1300 ? 2 : 1; du *= pair; dv *= pair;
      for (int x = x0; x < x1; x += pair, u0 += du, v0 += dv)
      {
        bool f0 = (p[x] >> 24 & 8) != 0, f1 = x + 1 < W && (p[x + 1] >> 24 & 8) != 0, a0 = z[x] <= 0 || f0, a1 = pair == 2 && x + 1 < x1 && (z[x + 1] <= 0 || f1); if (!a0 && !a1) continue;
        int c = Tap(m, bits, u0 * s, v0 * s), a = (int)((c >> 24 & 255) * fade); if (a == 0) continue;
        float l = (c >> 16 & 255) / 255f; int r = (int)((CloudDark.X + (CloudLit.X - CloudDark.X) * l) * 255), g = (int)((CloudDark.Y + (CloudLit.Y - CloudDark.Y) * l) * 255), b = (int)((CloudDark.Z + (CloudLit.Z - CloudDark.Z) * l) * 255);
        if (a0) Over(ref p[x], r, g, b, f0 ? (int)(a * Fade) : a, false); if (a1) Over(ref p[x + 1], r, g, b, f1 ? (int)(a * Fade) : a, false);
      }
    }

    static int Tap(int[] m, int bits, float u, float v)
    {
      int ui = (int)(u * 256) - 128, vi = (int)(v * 256) - 128, mask = (1 << bits) - 1, x = ui >> 8 & mask, y = vi >> 8 & mask, x1 = x + 1 & mask, y1 = y + 1 & mask; uint fx = (uint)ui & 255, fy = (uint)vi & 255;
      uint a = (uint)m[(y << bits) + x], b = (uint)m[(y << bits) + x1], c = (uint)m[(y1 << bits) + x], d = (uint)m[(y1 << bits) + x1];
      uint l = (((a & 0xFF00FF) * (256 - fx) + (b & 0xFF00FF) * fx) >> 8 & 0xFF00FF) * (256 - fy) + (((c & 0xFF00FF) * (256 - fx) + (d & 0xFF00FF) * fx) >> 8 & 0xFF00FF) * fy;
      uint h = (((a >> 8 & 0xFF00FF) * (256 - fx) + (b >> 8 & 0xFF00FF) * fx) >> 8 & 0xFF00FF) * (256 - fy) + (((c >> 8 & 0xFF00FF) * (256 - fx) + (d >> 8 & 0xFF00FF) * fx) >> 8 & 0xFF00FF) * fy;
      return (int)(l >> 8 & 0xFF00FF | h & 0xFF00FF00);
    }

    // The water is the plane y = 0. Each pixel of it looks up what stands above it in the finished picture.
    float waveA, waveB, waveC, waveD;                    // where the two sets of ripples have slid to
    const int Wet = 4 << 24;
    static int Half(int a, int b) => (int)(((uint)(a & 0xFEFEFE) >> 1) + ((uint)(b & 0xFEFEFE) >> 1)) | Wet;
    void WaterRow(int y, int* pic, float* zz, bool big, bool between)
    {
      int* p = pic + y * W; float* z = zz + y * W;
      float gx = R.Y / F, gy = -U.Y / F, g2 = gx * gx + gy * gy; if (g2 < 1e-12f) return;
      float dy0 = Fw.Y + R.Y * (0.5f - Cx) / F + U.Y * (Cy - y - 0.5f) / F, ih = 1 / Cam.Y; between &= y + 1 < H;
      if (dy0 > -0.0012f && dy0 + gx * W > -0.0012f) return;
      for (int pass = big && !between ? 0 : 1; pass < 2; pass++)
        for (int x = 0; x < W; x += pass == 0 ? 2 : 1)
        {
          float dy = dy0 + gx * x, iw = -dy * ih; if (dy > -0.0012f || iw <= z[x] || (p[x] & (Inside << 24 | Wet)) != 0) continue;
          if (between) { int a = p[x - W], b = p[x + W]; if ((a & b & Wet) != 0) { p[x] = Half(a, b); continue; } }
          else if (big && pass == 1 && x > 0 && x + 1 < W) { int a = p[x - 1], b = p[x + 1]; if ((a & b & Wet) != 0) { p[x] = Half(a, b); continue; } }
          p[x] = WaterAt(x, y, dy, iw, z[x], p[x], pic, zz, gx, gy, g2) | Wet;
        }
      for (int x = 0; x < W; x++) if ((p[x] & Wet) != 0) z[x] = -(dy0 + gx * x) * ih;
    }

    int WaterAt(int x, int y, float dy, float iw, float iz, int gc, int* pic, float* zz, float gx, float gy, float g2)
    {
        float h = Cam.Y; var wm = Waves;
        float t = 1 / iw, a = (x + 0.5f - Cx) / F, b = (Cy - y - 0.5f) / F, dx = Fw.X + R.X * a + U.X * b, dz = Fw.Z + R.Z * a + U.Z * b;
        float wx = Cam.X + dx * t, wz = Cam.Z + dz * t;
        // ripples: two sets of waves sliding over each other
        float grain = t / F * (1 + 0.25f / (-dy + 0.05f)), wide = grain * wm.Size / 46f; int mip = 0; while (wide > 1.2f && mip < wm.Bits - 1) { wide *= 0.5f; mip++; }
        int bits = wm.Bits - mip; float s = 1 << bits; int[] m = wm.Mip[mip];
        float ua = waveA + wx * (1 / 46f), va = waveB + wz * (1 / 46f), ub = waveC + wx * (1 / 171f), vb = waveD + wz * (1 / 171f);
        int c1 = Tap(m, bits, ua * s, va * s), c2 = Tap(m, bits, ub * s, vb * s);
        float nx = ((c1 >> 16 & 255) + (c2 >> 16 & 255) - 256) / 256f, nz = ((c1 >> 8 & 255) + (c2 >> 8 & 255) - 256) / 256f, crest = ((c1 & 255) + (c2 & 255)) / 510f;
        float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz), cos = -dy / len;
        // mirror
        float up = -dy + nz * WaveRough * (0.35f + cos), sx = x + nx * WaveRough * F * (0.25f + cos); if (up < 0.002f) up = 0.002f;
        int rc = Mirror(sx, y, dy, up, pic, zz, gx, gy, g2, h);
        float f = 1 - cos; f = f * f; f = 0.05f + 0.8f * f * f * (1 - cos) * (1 - 0.3f * crest);
        float shade = 0.75f + 0.5f * crest;
        float r = WaterDeep.X * shade * 255, g = WaterDeep.Y * shade * 255, bl = WaterDeep.Z * shade * 255;
        // shallows: the ground shows through, foam where it meets the shore
        if (iz > 0)
        {
          float deep = (1 / iz - t) * -dy; if (deep < 7)
          {
            float k = deep / 7; k = 1 - k; k *= k * 0.75f; r += ((gc >> 16 & 255) - r) * k; g += ((gc >> 8 & 255) - g) * k; bl += ((gc & 255) - bl) * k;
            float fo = 1 - deep / (0.15f + 0.9f * crest * crest); if (fo > 0) { fo *= 120 * FoamLight; r += fo; g += fo; bl += fo; }
          }
        }
        r += ((rc >> 16 & 255) - r) * f; g += ((rc >> 8 & 255) - g) * f; bl += ((rc & 255) - bl) * f;
        // the sun on the ripples
        float qx = dx / len - nx * 0.5f, qy = cos + 0.03f, qz = dz / len - nz * 0.5f, sp = (qx * SunDir.X + qy * SunDir.Y + qz * SunDir.Z) / (float)Math.Sqrt(qx * qx + qy * qy + qz * qz);
        if (sp > 0.93f) { sp = (sp - 0.93f) / 0.07f; sp *= sp; sp *= sp; sp *= sp * 230; r += sp * SunColor.X; g += sp * SunColor.Y; bl += sp * SunColor.Z; }
        // haze
        float fa = t * FogStep; int fk = fogOut[fa > 1023 ? 1023 : (int)fa];
        if (fk > 6) { V3 q = grid[Math.Min(gh - 1, y / Cell) * gw + x / Cell]; r += (q.X - r) * fk / 256; g += (q.Y - g) * fk / 256; bl += (q.Z - bl) * fk / 256; }
        return Clip((int)r) << 16 | Clip((int)g) << 8 | Clip((int)bl);
    }

    int Mirror(float x, float y, float dy, float up, int* pic, float* zz, float gx, float gy, float g2, float h)
    {
      float k = (up - dy) / g2; int ix = (int)(x + gx * k), iy = (int)(y + gy * k); float iz = 0;
      if ((uint)ix < (uint)W && (uint)iy < (uint)H) iz = zz[iy * W + ix];
      float want = up - 2 * h * iz; if (want < 0.004f) want = 0.004f;
      k = (want - dy) / g2; ix = Math.Max(0, Math.Min(W - 1, (int)(x + gx * k))); iy = (int)(y + gy * k);
      if ((uint)ix < (uint)W && (uint)iy < (uint)H) return pic[iy * W + ix];
      int cx = Math.Max(0, Math.Min(gw - 1, ix / Cell)), cy = Math.Max(0, Math.Min(gh - 1, iy / Cell)); V3 q = grid[cy * gw + cx];
      return Clip((int)q.X) << 16 | Clip((int)q.Y) << 8 | Clip((int)q.Z);
    }

    // Clears the marks the passes left in the top byte.
    public void Finish() { Parallel.For(0, Bands, threads, b => { for (int i = H * b / Bands * W; i < H * (b + 1) / Bands * W; i++) px[i] &= 0xFFFFFF; }); }
  }
}
