using System;
using System.Threading.Tasks;

namespace RetroVis
{
  // Smooth enlarging on all cores. Windows' own smooth stretch runs on one core and takes 20 ms or more for a full
  // screen, longer than drawing the picture, so a lower resolution never made up for it.
  public sealed class Upscale
  {
    int[] dst = new int[0], x0 = new int[0], fx = new int[0];
    int mapW, mapCw;

    public unsafe int[] Run(int[] src, int w, int h, int cw, int ch)
    {
      if (dst.Length != cw * ch) dst = new int[cw * ch];
      if (mapW != w || mapCw != cw)
      {
        x0 = new int[cw]; fx = new int[cw]; mapW = w; mapCw = cw;
        for (int x = 0; x < cw; x++) Spot(x, w, cw, out x0[x], out fx[x]);
      }
      const int Bands = 32;
      Parallel.For(0, Bands, b =>
      {
        fixed (int* s = src, d = dst, xs = x0, fs = fx)
          for (int y = ch * b / Bands; y < ch * (b + 1) / Bands; y++)
          {
            Spot(y, h, ch, out int sy, out int fy);
            int* r0 = s + sy * w, r1 = s + Math.Min(h - 1, sy + 1) * w, o = d + y * cw;
            for (int x = 0; x < cw; x++)
            {
              int i = xs[x], j = i + 1 < w ? i + 1 : i; uint f = (uint)fs[x], g = (uint)fy;
              uint k11 = f * g >> 8, k10 = g - k11, k01 = f - k11, k00 = 256 - f - g + k11;
              uint a = (uint)r0[i], c = (uint)r0[j], e = (uint)r1[i], q = (uint)r1[j];
              uint rb = ((a & 0xFF00FF) * k00 + (c & 0xFF00FF) * k01 + (e & 0xFF00FF) * k10 + (q & 0xFF00FF) * k11) >> 8 & 0xFF00FF;
              uint gr = ((a & 0xFF00) * k00 + (c & 0xFF00) * k01 + (e & 0xFF00) * k10 + (q & 0xFF00) * k11) >> 8 & 0xFF00;
              o[x] = (int)(0xFF000000 | rb | gr);
            }
          }
      });
      return dst;
    }

    // Where output pixel i falls in the source: the pixel to its left and how far past it (0-255).
    static void Spot(int i, int n, int m, out int at, out int part)
    {
      long p = Math.Max(0, ((2L * i + 1) * n * 128) / m - 128);
      at = (int)Math.Min(n - 1, p >> 8); part = (int)(p & 255);
    }
  }
}
