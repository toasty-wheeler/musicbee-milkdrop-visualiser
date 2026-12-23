using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace RetroVis
{
  // Water on the lens: flying through the great waterfall leaves a film and drops on the camera, and the rush of air
  // wipes them off, from the middle outwards.
  public sealed partial class CanyonRun
  {
    struct Drop { public float X, Y, R, Size, Wait, V; }                    // X, Y: which way it sits from the middle; R: how far, in picture heights
    readonly List<Drop> drops = new List<Drop>(); float film = 9; double lensS = -1; int[] dry = new int[1]; static int soaked;

    // Wets the lens: this many drops, and a film of water that is already so far along.
    void Splash(int many, float from)
    {
      film = Math.Min(film, from * 1.25f); for (int i = 0; i < many; i++) { float x = Rnd(-0.95f, 0.95f), y = Rnd(-0.52f, 0.52f), r = Math.Max(0.01f, (float)Math.Sqrt(x * x + y * y)), q = Rnd(0, 1); drops.Add(new Drop { X = x / r, Y = y / r, R = r, Size = 0.004f + 0.026f * q * q * q, Wait = 0.22f + r * 1.15f + Rnd(0, 0.35f) }); }
    }

    void WatchWater(float dt)
    {
      film += dt * Clamp(speed / 150, 0.35f, 1.3f); if (lensS < 0 || camS - lensS > 200 || camS < lensS - 200) lensS = camS;
      foreach (var z in zones)
        {
          if (z.Falls == null) continue; double at = z.Falls.Burst; float gone = (float)(flown - at);
          if (gone > -8 && gone < 14) for (int i = 0; i < 5; i++) Emit(pos + new V3(Rnd(-7, 7), Rnd(-2, 3), Rnd(-7, 7)), Fwd(heading) * (speed * 0.5f) + new V3(Rnd(-12, 12), Rnd(-4, 14), Rnd(-12, 12)), Rnd(0.3f, 0.7f), 1.2f, 9, 0.5f, look.Sky * 1.05f + look.Sun * 0.45f);      // the jet bursts through
          if (at <= lensS || at > camS) continue; soaked++; Splash(230, 0);
        }
      foreach (var z in zones) if (z.Kind == Kind.Tunnel && LeakAt(z) > lensS && LeakAt(z) <= camS) { soaked++; Splash(200, 0); }
      foreach (var z in zones) if (z.Dam != null && z.Dam.S - 20 > lensS && z.Dam.S - 20 <= camS) Splash(150, 0.25f);
      foreach (var z in zones) if (z.Leap > lensS && z.Leap <= camS) Splash(170, 0.1f);
      lensS = camS;
      float air = Clamp(speed / 150, 0.35f, 1.3f); for (int i = drops.Count - 1; i >= 0; i--) { var d = drops[i]; d.Wait -= dt * air; if (d.Wait < 0) { d.V += dt * air * (1.3f + 45 * d.Size); d.R += d.V * dt; } drops[i] = d; if (d.R > 1.25f) drops.RemoveAt(i); }
    }

    void WetLens(Surface s)
    {
      if (film > 1.25f && drops.Count == 0) return; int W = s.W, H = s.H; var px = s.Px; if (dry.Length != W * H) dry = new int[W * H];
      if (film < 1.25f)
      {
        // the film: everything swims, and the dry patch grows from the middle
        Buffer.BlockCopy(px, 0, dry, 0, W * H * 4); float front = film * film * 0.9f + film * 0.12f - 0.12f, amp = H * 0.045f * (1 - film / 1.25f), zoom = 230f / H * (1 - 0.35f * film), pale = 0.42f * (float)Math.Exp(-film * 5); var bump = waves.Mip[0]; int milk = ToInt(look.Sky * 1.0f + look.Sun * 0.35f);
        Parallel.For(0, H, y =>
        {
          float dy = y - H * 0.5f, in2 = front * H; in2 = in2 > 0 ? in2 * in2 - dy * dy : -1; int pair = W > 1300 ? 2 : 1; for (int x = 0; x < W; x += pair)
          {
            float dx = x - W * 0.5f; if (dx * dx < in2) continue; float m = ((float)Math.Sqrt(dx * dx + dy * dy) / H - front) * 5; if (m <= 0) continue; if (m > 1) m = 1;
            int c = bump[((int)(dy * zoom) + 512 & 255) << 8 | (int)(dx * zoom) + 1024 & 255]; int sx = x + (int)(((c >> 16 & 255) - 128) * amp * m / 64), sy = y + (int)(((c >> 8 & 255) - 128) * amp * m / 64);
            sx = sx < 0 ? 0 : sx >= W ? W - 1 : sx; sy = sy < 0 ? 0 : sy >= H ? H - 1 : sy; int p = dry[sy * W + sx], k = (int)(256 * m * pale); p = Blend(p, milk, k); px[y * W + x] = p; if (pair == 2 && x + 1 < W) px[y * W + x + 1] = Blend(dry[sy * W + Math.Min(W - 1, sx + 1)], milk, k);
          }
        });
      }
      if (drops.Count == 0) return; Buffer.BlockCopy(px, 0, dry, 0, W * H * 4);
      Parallel.For(0, drops.Count, i =>
      {
        // each drop is a little lens: the picture upside down in it, a dark rim and a glint; the wind draws it out into a streak
        var d = drops[i]; float cx = W * 0.5f + d.X * d.R * H, cy = H * 0.5f + d.Y * d.R * H, rad = Math.Max(1.2f, d.Size * H), run = 1 + Math.Min(5, d.V * 5), thin = 1 / (float)Math.Sqrt(run), la = rad * run, lb = rad * thin; float ex = Math.Abs(d.X) * la + Math.Abs(d.Y) * lb, ey = Math.Abs(d.Y) * la + Math.Abs(d.X) * lb;
        int x0 = Math.Max(0, (int)(cx - ex)), x1 = Math.Min(W - 1, (int)(cx + ex) + 1), y0 = Math.Max(0, (int)(cy - ey)), y1 = Math.Min(H - 1, (int)(cy + ey) + 1);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
          {
            float dx = x + 0.5f - cx, dy = y + 0.5f - cy, a = (dx * d.X + dy * d.Y) / la, b = (dy * d.X - dx * d.Y) / lb, q = a * a + b * b; if (q >= 1) continue;
            int sx = (int)(cx - dx * 4.5f), sy = (int)(cy - dy * 4.5f); sx = sx < 0 ? 0 : sx >= W ? W - 1 : sx; sy = sy < 0 ? 0 : sy >= H ? H - 1 : sy;
            int p = Blend(dry[sy * W + sx], 0, (int)(120 * q * q * q)); float g = 1 - ((dx / rad + 0.35f) * (dx / rad + 0.35f) + (dy / rad + 0.4f) * (dy / rad + 0.4f)) * 9; if (g > 0) p = Blend(p, 0xFFFFFF, (int)(200 * g));
            px[y * W + x] = Blend(px[y * W + x], p, (int)(256 * Math.Min(1, (1 - q) * 3.5f)));
          }
      });
    }
    static int Blend(int a, int b, int k) => (int)(((uint)(a & 0xFF00FF) * (uint)(256 - k) + (uint)(b & 0xFF00FF) * (uint)k >> 8 & 0xFF00FF) | ((uint)(a & 0xFF00) * (uint)(256 - k) + (uint)(b & 0xFF00) * (uint)k >> 8 & 0xFF00));
  }
}
