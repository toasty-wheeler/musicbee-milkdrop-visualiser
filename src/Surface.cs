using System;

namespace RetroVis
{
  // Software framebuffer, 0x00RRGGBB pixels. Px is the frame being drawn; Back holds the
  // previous frame for feedback effects (Warp reads Back and writes Px).
  public sealed class Surface
  {
    public int W, H;
    public int[] Px = new int[1], Back = new int[1];

    public Surface(int w, int h) { Resize(w, h); }

    public bool Resize(int w, int h)
    {
      w = Math.Max(8, w); h = Math.Max(8, h);
      if (w == W && h == H) return false;
      W = w; H = h;
      Px = new int[w * h];
      Back = new int[w * h];
      return true;
    }

    public void Swap() { var t = Px; Px = Back; Back = t; }

    public void Clear(int c = 0)
    {
      var p = Px;
      for (int i = 0; i < p.Length; i++) p[i] = c;
    }

    public void CopyBack() { Buffer.BlockCopy(Px, 0, Back, 0, Px.Length * 4); }

    // ---------- color helpers ----------
    public static int Rgb(int r, int g, int b)
    {
      if (r < 0) r = 0; else if (r > 255) r = 255;
      if (g < 0) g = 0; else if (g > 255) g = 255;
      if (b < 0) b = 0; else if (b > 255) b = 255;
      return (r << 16) | (g << 8) | b;
    }

    public static int Rgbf(float r, float g, float b) => Rgb((int)(r * 255), (int)(g * 255), (int)(b * 255));

    public static int Hsv(float h, float s, float v)
    {
      h -= (float)Math.Floor(h);
      h *= 6f;
      int i = (int)h; float f = h - i;
      float p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
      switch (i)
      {
        case 0: return Rgbf(v, t, p);
        case 1: return Rgbf(q, v, p);
        case 2: return Rgbf(p, v, t);
        case 3: return Rgbf(p, q, v);
        case 4: return Rgbf(t, p, v);
        default: return Rgbf(v, p, q);
      }
    }

    public static int AddSat(int a, int b)
    {
      int r = ((a >> 16) & 255) + ((b >> 16) & 255); if (r > 255) r = 255;
      int g = ((a >> 8) & 255) + ((b >> 8) & 255); if (g > 255) g = 255;
      int bl = (a & 255) + (b & 255); if (bl > 255) bl = 255;
      return (r << 16) | (g << 8) | bl;
    }

    // k in 0..256
    public static int Scale(int c, int k)
    {
      uint rb = (uint)c & 0xFF00FF, g = (uint)c & 0x00FF00;
      rb = ((rb * (uint)k) >> 8) & 0xFF00FF;
      g = ((g * (uint)k) >> 8) & 0x00FF00;
      return (int)(rb | g);
    }

    public static int Lerp(int a, int b, int k) // k 0..256
    {
      return AddRaw(Scale(a, 256 - k), Scale(b, k));
    }

    static int AddRaw(int a, int b) => AddSat(a, b);

    // ---------- primitives ----------
    public void Set(int x, int y, int c)
    {
      if ((uint)x < (uint)W && (uint)y < (uint)H) Px[y * W + x] = c;
    }

    public void Add(int x, int y, int c)
    {
      if ((uint)x < (uint)W && (uint)y < (uint)H) { int i = y * W + x; Px[i] = AddSat(Px[i], c); }
    }

    public void FillRect(int x, int y, int w, int h, int c)
    {
      int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(W, x + w), y1 = Math.Min(H, y + h);
      for (int yy = y0; yy < y1; yy++)
      {
        int row = yy * W;
        for (int xx = x0; xx < x1; xx++) Px[row + xx] = c;
      }
    }

    public void AddRect(int x, int y, int w, int h, int c)
    {
      int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(W, x + w), y1 = Math.Min(H, y + h);
      for (int yy = y0; yy < y1; yy++)
      {
        int row = yy * W;
        for (int xx = x0; xx < x1; xx++) Px[row + xx] = AddSat(Px[row + xx], c);
      }
    }

    // Antialiased additive line (Wu-style coverage on the minor axis).
    public void Line(float x0, float y0, float x1, float y1, int c)
    {
      float dx = x1 - x0, dy = y1 - y0;
      float adx = Math.Abs(dx), ady = Math.Abs(dy);
      if (adx < 0.01f && ady < 0.01f) { Add((int)x0, (int)y0, c); return; }
      if (adx >= ady)
      {
        if (x1 < x0) { float t = x0; x0 = x1; x1 = t; t = y0; y0 = y1; y1 = t; }
        float g = (y1 - y0) / (x1 - x0);
        int xs = (int)Math.Max(0, Math.Ceiling(x0)), xe = (int)Math.Min(W - 1, Math.Floor(x1));
        float y = y0 + g * (xs - x0);
        for (int x = xs; x <= xe; x++, y += g)
        {
          int iy = (int)Math.Floor(y); int f = (int)((y - iy) * 256);
          Add(x, iy, Scale(c, 256 - f));
          Add(x, iy + 1, Scale(c, f));
        }
      }
      else
      {
        if (y1 < y0) { float t = x0; x0 = x1; x1 = t; t = y0; y0 = y1; y1 = t; }
        float g = (x1 - x0) / (y1 - y0);
        int ys = (int)Math.Max(0, Math.Ceiling(y0)), ye = (int)Math.Min(H - 1, Math.Floor(y1));
        float x = x0 + g * (ys - y0);
        for (int y = ys; y <= ye; y++, x += g)
        {
          int ix = (int)Math.Floor(x); int f = (int)((x - ix) * 256);
          Add(ix, y, Scale(c, 256 - f));
          Add(ix + 1, y, Scale(c, f));
        }
      }
    }

    public void ThickLine(float x0, float y0, float x1, float y1, int c, float thick)
    {
      if (thick <= 1.2f) { Line(x0, y0, x1, y1, c); return; }
      float dx = x1 - x0, dy = y1 - y0, len = (float)Math.Sqrt(dx * dx + dy * dy);
      if (len < 0.001f) { Glow(x0, y0, thick, c); return; }
      float nx = -dy / len, ny = dx / len;
      int n = (int)Math.Ceiling(thick);
      int cc = Scale(c, (int)(256 * Math.Min(1f, 1.6f / n + 0.25f)));
      for (int i = 0; i < n; i++)
      {
        float o = (i - (n - 1) * 0.5f) * (thick / n);
        Line(x0 + nx * o, y0 + ny * o, x1 + nx * o, y1 + ny * o, cc);
      }
    }

    // Plain non-AA line using Set (for the pixel-art visualizers).
    public void PixLine(int x0, int y0, int x1, int y1, int c)
    {
      int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, err = dx + dy;
      for (int guard = 0; guard < 4096; guard++)
      {
        Set(x0, y0, c);
        if (x0 == x1 && y0 == y1) break;
        int e2 = 2 * err;
        if (e2 >= dy) { err += dy; x0 += sx; }
        if (e2 <= dx) { err += dx; y0 += sy; }
      }
    }

    // Solid triangle (opaque), scanline fill.
    public void FillTri(float x0, float y0, float x1, float y1, float x2, float y2, int c)
    {
      if (y1 < y0) { Sw(ref x0, ref x1); Sw(ref y0, ref y1); }
      if (y2 < y0) { Sw(ref x0, ref x2); Sw(ref y0, ref y2); }
      if (y2 < y1) { Sw(ref x1, ref x2); Sw(ref y1, ref y2); }
      int ys = Math.Max(0, (int)Math.Ceiling(y0 - 0.5f)), ye = Math.Min(H - 1, (int)Math.Ceiling(y2 - 0.5f) - 1);
      for (int y = ys; y <= ye; y++)
      {
        float py = y + 0.5f;
        float xa = Edge(x0, y0, x2, y2, py);
        float xb = py < y1 ? Edge(x0, y0, x1, y1, py) : Edge(x1, y1, x2, y2, py);
        if (xa > xb) { float t = xa; xa = xb; xb = t; }
        int xs = Math.Max(0, (int)Math.Ceiling(xa - 0.5f)), xe = Math.Min(W - 1, (int)Math.Ceiling(xb - 0.5f) - 1);
        int row = y * W;
        for (int x = xs; x <= xe; x++) Px[row + x] = c;
      }
    }

    // Convex polygon (opaque) as a triangle fan; pts = x0,y0,x1,y1,...
    public void FillPoly(int c, params float[] pts)
    {
      for (int i = 2; i + 3 < pts.Length; i += 2) FillTri(pts[0], pts[1], pts[i], pts[i + 1], pts[i + 2], pts[i + 3], c);
    }

    // Closed outline (additive, antialiased).
    public void Outline(int c, float thick, params float[] pts)
    {
      int n = pts.Length / 2;
      for (int i = 0; i < n; i++)
      {
        int j = (i + 1) % n;
        ThickLine(pts[i * 2], pts[i * 2 + 1], pts[j * 2], pts[j * 2 + 1], c, thick);
      }
    }

    static float Edge(float xa, float ya, float xb, float yb, float y) => Math.Abs(yb - ya) < 1e-6f ? xa : xa + (xb - xa) * (y - ya) / (yb - ya);
    static void Sw(ref float a, ref float b) { float t = a; a = b; b = t; }

    // Soft additive glow dot.
    public void Glow(float cx, float cy, float r, int c)
    {
      if (r < 0.5f) r = 0.5f;
      int x0 = (int)(cx - r), x1 = (int)(cx + r + 1), y0 = (int)(cy - r), y1 = (int)(cy + r + 1);
      if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0; if (x1 >= W) x1 = W - 1; if (y1 >= H) y1 = H - 1;
      if (r > 60) { Raster3D.Rows(y0, y1 + 1, (a, b) => GlowRows(cx, cy, r, c, x0, x1, a, b - 1)); return; }   // big ones on several threads
      GlowRows(cx, cy, r, c, x0, x1, y0, y1);
    }

    void GlowRows(float cx, float cy, float r, int c, int x0, int x1, int y0, int y1)
    {
      float ir2 = 1f / (r * r);
      for (int y = y0; y <= y1; y++)
      {
        float ddy = (y - cy) * (y - cy);
        int row = y * W;
        for (int x = x0; x <= x1; x++)
        {
          float d = ((x - cx) * (x - cx) + ddy) * ir2;
          if (d >= 1f) continue;
          float w = 1f - d; w *= w;
          Px[row + x] = AddSat(Px[row + x], Scale(c, (int)(w * 256)));
        }
      }
    }

    public void Ring(float cx, float cy, float r, int c, int segs = 0)
    {
      if (segs <= 0) segs = Math.Max(12, (int)(r * 0.8f));
      float px = cx + r, py = cy;
      for (int i = 1; i <= segs; i++)
      {
        double a = i * Math.PI * 2 / segs;
        float x = cx + (float)Math.Cos(a) * r, y = cy + (float)Math.Sin(a) * r;
        Line(px, py, x, y, c);
        px = x; py = y;
      }
    }

    // Multiply every pixel by k/256.
    public void Fade(int k)
    {
      var p = Px;
      for (int i = 0; i < p.Length; i++) p[i] = Scale(p[i], k);
    }

    // 3-tap separable blur, in place on Px.
    public void Blur()
    {
      var p = Px; int w = W, h = H;
      for (int y = 0; y < h; y++)
      {
        int row = y * w; int prev = p[row];
        for (int x = 0; x < w - 1; x++)
        {
          int cur = p[row + x];
          p[row + x] = Avg3(prev, cur, p[row + x + 1]);
          prev = cur;
        }
      }
      for (int x = 0; x < w; x++)
      {
        int prev = p[x];
        for (int y = 0; y < h - 1; y++)
        {
          int i = y * w + x; int cur = p[i];
          p[i] = Avg3(prev, cur, p[i + w]);
          prev = cur;
        }
      }
    }

    static int Avg3(int a, int b, int c)
    {
      uint rb = (((uint)a & 0xFF00FF) + (((uint)b & 0xFF00FF) << 1) + ((uint)c & 0xFF00FF)) >> 2;
      uint g = (((uint)a & 0xFF00) + (((uint)b & 0xFF00) << 1) + ((uint)c & 0xFF00)) >> 2;
      return (int)((rb & 0xFF00FF) | (g & 0xFF00));
    }

    // ---------- feedback warp ----------
    // fn maps a destination point (x,y in 0..1) to the source point (0..1) in the previous frame.
    public delegate void WarpFn(float x, float y, out float sx, out float sy);

    const int GW = 32, GH = 24;
    readonly float[] gu = new float[(GW + 1) * (GH + 1)], gv = new float[(GW + 1) * (GH + 1)];

    public void Warp(WarpFn fn, float decay, bool wrap)
    {
      for (int j = 0; j <= GH; j++)
        for (int i = 0; i <= GW; i++)
        {
          fn(i / (float)GW, j / (float)GH, out float sx, out float sy);
          gu[j * (GW + 1) + i] = sx * W * 256f - 128f;
          gv[j * (GW + 1) + i] = sy * H * 256f - 128f;
        }

      int dk = (int)(Math.Max(0f, Math.Min(1f, decay)) * 256);
      var src = Back; var dst = Px; int w = W, h = H;
      int wmax = (w - 1) << 8, hmax = (h - 1) << 8;
      for (int y = 0; y < h; y++)
      {
        float fy = (y + 0.5f) * GH / h; int cy = Math.Min(GH - 1, (int)fy); float ty = fy - cy;
        int r0 = cy * (GW + 1), r1 = r0 + GW + 1;
        int row = y * w;
        for (int cx = 0; cx < GW; cx++)
        {
          int xs = cx * w / GW, xe = (cx + 1) * w / GW;
          if (xe <= xs) continue;
          float uL = gu[r0 + cx] + (gu[r1 + cx] - gu[r0 + cx]) * ty;
          float vL = gv[r0 + cx] + (gv[r1 + cx] - gv[r0 + cx]) * ty;
          float uR = gu[r0 + cx + 1] + (gu[r1 + cx + 1] - gu[r0 + cx + 1]) * ty;
          float vR = gv[r0 + cx + 1] + (gv[r1 + cx + 1] - gv[r0 + cx + 1]) * ty;
          float span = (float)w / GW;
          float du = (uR - uL) / span, dv = (vR - vL) / span;
          float off = xs + 0.5f - cx * span;
          float u = uL + du * off, v = vL + dv * off;
          int iu = (int)u, iv = (int)v, idu = (int)du, idv = (int)dv;
          for (int x = xs; x < xe; x++, iu += idu, iv += idv)
          {
            int su = iu, sv = iv;
            if (wrap)
            {
              int ww = w << 8, hh = h << 8;
              su %= ww; if (su < 0) su += ww;
              sv %= hh; if (sv < 0) sv += hh;
            }
            else
            {
              if (su < 0) su = 0; else if (su > wmax) su = wmax;
              if (sv < 0) sv = 0; else if (sv > hmax) sv = hmax;
            }
            int x0 = su >> 8, y0 = sv >> 8, fx = su & 255, fyy = sv & 255;
            int x1 = x0 + 1; if (x1 >= w) x1 = wrap ? 0 : w - 1;
            int y1 = y0 + 1; if (y1 >= h) y1 = wrap ? 0 : h - 1;
            uint p00 = (uint)src[y0 * w + x0], p10 = (uint)src[y0 * w + x1], p01 = (uint)src[y1 * w + x0], p11 = (uint)src[y1 * w + x1];
            uint w00 = (uint)((256 - fx) * (256 - fyy)) >> 8, w10 = (uint)(fx * (256 - fyy)) >> 8, w01 = (uint)((256 - fx) * fyy) >> 8, w11 = (uint)(fx * fyy) >> 8;
            uint rb = ((p00 & 0xFF00FF) * w00 + (p10 & 0xFF00FF) * w10 + (p01 & 0xFF00FF) * w01 + (p11 & 0xFF00FF) * w11) >> 8;
            uint g = ((p00 & 0xFF00) * w00 + (p10 & 0xFF00) * w10 + (p01 & 0xFF00) * w01 + (p11 & 0xFF00) * w11) >> 8;
            rb = ((rb & 0xFF00FF) * (uint)dk >> 8) & 0xFF00FF;
            g = ((g & 0xFF00) * (uint)dk >> 8) & 0xFF00;
            dst[row + x] = (int)(rb | g);
          }
        }
      }
    }

    // Blend a premultiplied-ish ARGB image (alpha in top byte) additively-over at (dx,dy).
    public void BlendOver(int[] img, int iw, int ih, int dx, int dy, float alpha)
    {
      int ka = (int)(Math.Max(0, Math.Min(1, alpha)) * 256);
      if (ka <= 0) return;
      for (int y = 0; y < ih; y++)
      {
        int ty = dy + y; if ((uint)ty >= (uint)H) continue;
        for (int x = 0; x < iw; x++)
        {
          int tx = dx + x; if ((uint)tx >= (uint)W) continue;
          int s = img[y * iw + x];
          int a = (int)(((uint)s >> 24) * (uint)ka) >> 8;
          if (a == 0) continue;
          int i = ty * W + tx;
          Px[i] = Lerp(Px[i], s & 0xFFFFFF, a);
        }
      }
    }
  }
}
