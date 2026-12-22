using System;
using System.Collections.Generic;

namespace RetroVis
{
  // The XFA-36A: a fan-made likeness of the fictional jet from Ace Combat 3, modelled here from scratch.
  // It is made of separate parts on hinges: canards, two flaps on each wing, folding wing tips, and eight petals round each engine.
  // Sizes are in lengths of the plane. Along it, 0 is the tip of the nose and 1 the end of the tail.
  public sealed partial class CanyonRun
  {
    const int GameJet = 4, Canard = 1, InFlap = 3, OutFlap = 5, WingTip = 7, Petal = 9, Petals = 8, Parts = Petal + 2 * Petals;
    const float EngX = 0.066f, EngY = 0.046f, EngT = 0.825f, EngR = 0.041f, Wide = 1.24f;
    static Mesh game; static V3[] gameP, gameN; static int[] gamePart; static readonly V3[] hingeAt = new V3[Parts], hingeAxis = new V3[Parts];
    readonly float[] bend = new float[Parts]; float stickRoll, stickPull, tipsUp, burn, lastRoll, lastPitch; V3 jetOut;
    static V3 G(float x, float y, float t) => new V3(x, y, 0.5f - t);

    // Cross-sections of the right half from the top of the spine to the middle of the belly: x, y (and how far along, where the edge is slanted).
    static readonly float[] noseAt = { 0, 0.03f, 0.08f, 0.13f, 0.18f, 0.235f, 0.285f, 0.40f };
    static readonly float[][] nose =
    {
      new[] { 0f, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
      new[] { 0f, 0.007f, 0.003f, 0.0068f, 0.006f, 0.0055f, 0.0085f, 0.003f, 0.0100f, 0, 0.006f, -0.004f, 0.003f, -0.0052f, 0, -0.0055f },
      new[] { 0f, 0.018f, 0.008f, 0.0175f, 0.016f, 0.014f, 0.022f, 0.008f, 0.0255f, 0.001f, 0.016f, -0.009f, 0.008f, -0.012f, 0, -0.013f },
      new[] { 0f, 0.031f, 0.010f, 0.030f, 0.019f, 0.024f, 0.027f, 0.014f, 0.0330f, 0.002f, 0.021f, -0.011f, 0.010f, -0.014f, 0, -0.015f },
      new[] { 0f, 0.043f, 0.012f, 0.041f, 0.023f, 0.034f, 0.032f, 0.020f, 0.0410f, 0.002f, 0.026f, -0.012f, 0.013f, -0.016f, 0, -0.017f },
      new[] { 0f, 0.053f, 0.014f, 0.051f, 0.026f, 0.042f, 0.037f, 0.025f, 0.0490f, 0.003f, 0.031f, -0.013f, 0.015f, -0.018f, 0, -0.019f },
      new[] { 0f, 0.060f, 0.015f, 0.058f, 0.029f, 0.049f, 0.042f, 0.030f, 0.0560f, 0.003f, 0.035f, -0.014f, 0.018f, -0.020f, 0, -0.021f },
      new[] { 0f, 0.050f, 0.015f, 0.050f, 0.029f, 0.040f, 0.042f, 0.020f, 0.0500f, 0.000f, 0.035f, -0.030f, 0.018f, -0.034f, 0, -0.034f },
    };
    static readonly float[] bodyAt = { 0.285f, 0.36f, 0.46f, 0.56f, 0.65f, 0.735f, EngT };
    static readonly float[][] body =
    {
      new[] { 0f, 0.060f, 0.015f, 0.058f, 0.029f, 0.049f, 0.042f, 0.030f, 0.088f, 0.004f, 0.066f, -0.041f, 0.034f, -0.038f, 0, -0.021f },
      new[] { 0f, 0.068f, 0.016f, 0.066f, 0.033f, 0.054f, 0.058f, 0.034f, 0.100f, 0.004f, 0.074f, -0.043f, 0.036f, -0.043f, 0, -0.036f },
      new[] { 0f, 0.071f, 0.018f, 0.068f, 0.036f, 0.054f, 0.072f, 0.040f, 0.107f, 0.004f, 0.080f, -0.043f, 0.038f, -0.043f, 0, -0.043f },
      new[] { 0f, 0.067f, 0.016f, 0.061f, 0.036f, 0.060f, 0.082f, 0.054f, 0.111f, 0.004f, 0.084f, -0.043f, 0.040f, -0.043f, 0, -0.043f },
      new[] { 0f, 0.059f, 0.014f, 0.052f, 0.032f, 0.076f, 0.092f, 0.071f, 0.112f, 0.005f, 0.085f, -0.042f, 0.042f, -0.042f, 0, -0.041f },
      new[] { 0f, 0.050f, 0.013f, 0.044f, 0.029f, 0.086f, 0.099f, 0.083f, 0.112f, 0.007f, 0.085f, -0.036f, 0.045f, -0.036f, 0, -0.030f },
      new[] { 0f, 0.040f, 0.015f, 0.036f, 0.030f, 0.089f, 0.102f, 0.087f, 0.110f, 0.012f, 0.086f, -0.012f, 0.046f, -0.012f, 0, -0.004f },
    };
    static readonly float[] mouthAt = { 0.285f, 0.285f, 0.285f, 0.285f, 0.297f, 0.358f, 0.350f, 0.310f };      // the intakes are cut at a slant

    static void BuildGame()
    {
      if (game != null) return;
      var pos = new List<V3>(); var mat = new List<int>(); var part = new List<int>();
      void Tri(int p, int m, V3 a, V3 b, V3 c, V3 outward)
      {
        var n = V3.Cross(b - a, c - a); if (n.Length() < 1e-9f) return; if (V3.Dot(n, outward) < 0) { var q = b; b = c; c = q; } pos.Add(a); pos.Add(b); pos.Add(c); mat.Add(m); part.Add(p);
      }
      void Quad(int p, int m, V3 a, V3 b, V3 c, V3 d, V3 outward) { Tri(p, m, a, b, c, outward); Tri(p, m, a, c, d, outward); }
      void Hinge(int p, V3 a, V3 b) { hingeAt[p] = a; hingeAxis[p] = (b - a).Norm(); if (hingeAxis[p].X < 0) hingeAxis[p] = hingeAxis[p] * -1; }
      var up = new V3(0, 1, 0); var down = up * -1;

      for (int k = 0; k < 2; k++)
      {
        int s = k * 2 - 1; V3 Pt(float[] row, int j, float t) => G(row[j * 2] * s, row[j * 2 + 1], t); var side = new V3(s, 0, 0);
        void Loft(float[] at, float[][] rows, float[] cut)
        {
          for (int i = 0; i + 1 < rows.Length; i++) for (int j = 0; j < 7; j++)
            {
              float t0 = i == 0 && cut != null ? cut[j] : at[i], t1 = i == 0 && cut != null ? cut[j + 1] : at[i]; bool top = j < 4, flank = j == 4;
              Quad(0, top ? 0 : 1, Pt(rows[i], j, t0), Pt(rows[i], j + 1, t1), Pt(rows[i + 1], j + 1, at[i + 1]), Pt(rows[i + 1], j, at[i + 1]), top ? up + side * 0.02f : flank ? side - up * 0.8f : down);
            }
        }
        Loft(noseAt, nose, null); Loft(bodyAt, body, mouthAt);
        // intakes: a lip, then darkness
        V3[] rim = { G(0.056f * s, 0.003f, 0.287f), G(0.088f * s, 0.004f, 0.297f), G(0.066f * s, -0.041f, 0.358f), G(0.034f * s, -0.038f, 0.350f) }; var mid = (rim[0] + rim[1] + rim[2] + rim[3]) * 0.25f;
        for (int j = 0; j < 4; j++) { var a = rim[j]; var b = rim[(j + 1) & 3]; var back = new V3(0, 0, -0.05f); var a1 = mid + (a - mid) * 0.90f; var b1 = mid + (b - mid) * 0.90f; Quad(0, 4, a, b, b1, a1, new V3(0, -0.3f, 1)); Quad(0, 2, a1, b1, b1 + back, a1 + back, mid - a); Tri(0, 2, a1 + back, b1 + back, mid + back, new V3(0, 0, 1)); }

        // wings and canards: a sharp front edge, thickest a third of the way back
        void Blade(int p, int m, float[] x, float[] y, float[] front, float[] rear, float[] thick, float f0, float f1)
        {
          for (int i = 0; i + 1 < x.Length; i++)
          {
            V3 E(int q, float c, float h) => G(x[q] * s, y[q] + h * thick[q], Lerp(front[q], rear[q], c)); float[] cs = { 0, 0.33f, 1 }, hs = { f0, 1, f1 };
            foreach (int v in new[] { 1, -1 }) for (int c = 0; c < 2; c++) Quad(p, v > 0 ? 0 : 1, E(i, cs[c], hs[c] * v), E(i + 1, cs[c], hs[c] * v), E(i + 1, cs[c + 1], hs[c + 1] * v), E(i, cs[c + 1], hs[c + 1] * v), up * v);
            Quad(p, 4, E(i, 0, f0), E(i + 1, 0, f0), E(i + 1, 0, -f0), E(i, 0, -f0), new V3(0, 0, 1)); Quad(p, 4, E(i, 1, f1), E(i + 1, 1, f1), E(i + 1, 1, -f1), E(i, 1, -f1), new V3(0, 0, -1));
            foreach (int e in new[] { i, i + 1 }) if (e == 0 || e == x.Length - 1) for (int c = 0; c < 2; c++) Quad(p, 4, E(e, cs[c], hs[c]), E(e, cs[c + 1], hs[c + 1]), E(e, cs[c + 1], -hs[c + 1]), E(e, cs[c], -hs[c]), side * (e == 0 ? -1 : 1));
          }
        }
        Blade(0, 0, new[] { 0.098f, 0.187f, 0.259f }, new[] { 0.006f, 0.000f, -0.005f }, new[] { 0.538f, 0.6075f, 0.664f }, new[] { 0.796f, 0.730f, 0.764f }, new[] { 0.0085f, 0.0065f, 0.0045f }, 0, 0.75f);
        Blade(InFlap + k, 0, new[] { 0.116f, 0.1855f }, new[] { 0.005f, 0.000f }, new[] { 0.7835f, 0.7325f }, new[] { 0.820f, 0.772f }, new[] { 0.0062f, 0.0048f }, 0.8f, 0.08f); Hinge(InFlap + k, G(0.116f * s, 0.005f, 0.7835f), G(0.1855f * s, 0, 0.7325f));
        Blade(OutFlap + k, 0, new[] { 0.1885f, 0.2575f }, new[] { 0.000f, -0.005f }, new[] { 0.7325f, 0.7655f }, new[] { 0.773f, 0.804f }, new[] { 0.0048f, 0.0034f }, 0.8f, 0.08f); Hinge(OutFlap + k, G(0.1885f * s, 0, 0.7325f), G(0.2575f * s, -0.005f, 0.7655f));
        Blade(WingTip + k, 0, new[] { 0.261f, 0.345f }, new[] { -0.005f, -0.009f }, new[] { 0.6655f, 0.726f }, new[] { 0.806f, 0.755f }, new[] { 0.0045f, 0.0018f }, 0, 0.08f); hingeAt[WingTip + k] = G(0.260f * s, -0.005f, 0.73f); hingeAxis[WingTip + k] = new V3(0, 0, s);
        Blade(Canard + k, 0, new[] { 0.084f, 0.181f }, new[] { 0.010f, 0.017f }, new[] { 0.360f, 0.437f }, new[] { 0.510f, 0.463f }, new[] { 0.0065f, 0.0018f }, 0, 0.08f); hingeAt[Canard + k] = G(0.1f * s, 0.011f, 0.445f); hingeAxis[Canard + k] = new V3(1, 0, 0);

        // the back of the engines, and the petals
        for (int j = 0; j < 7; j++) Tri(0, 2, Pt(body[6], j, EngT), Pt(body[6], j + 1, EngT), G(EngX * s, 0.03f, EngT), new V3(0, 0, -1));
        for (int j = 0; j < Petals; j++)
        {
          const float W = (float)Math.PI / Petals; float a = (j * 2 + 1) * W; V3 D(float q) => new V3(Cos(q) * s, Sin(q), 0); V3 At(float q, float r, float t) => G(EngX * s, EngY, t) + D(q) * r; var d = D(a); int p = Petal + k * Petals + j;
          V3 b0 = At(a - W, EngR * 1.03f, EngT - 0.010f), b1 = At(a + W, EngR * 1.03f, EngT - 0.010f), m0 = At(a - W * 0.94f, EngR * 1.02f, EngT + 0.022f), m1 = At(a + W * 0.94f, EngR * 1.02f, EngT + 0.022f), tip = At(a, EngR * 0.88f, EngT + 0.056f), ridge = At(a, EngR * 1.05f, EngT + 0.022f), inset = d * -0.0022f;
          Quad(p, 3, b0, b1, m1, m0, d); Tri(p, 3, m0, ridge, tip, d); Tri(p, 3, ridge, m1, tip, d);
          Quad(p, 5, b0 + inset, b1 + inset, m1 + inset, m0 + inset, d * -1); Tri(p, 5, m0 + inset, m1 + inset, tip, d * -1);
          hingeAt[p] = (b0 + b1) * 0.5f; hingeAxis[p] = new V3(d.Y, -d.X, 0);
        }
        // the flat tail between the engines
        V3[] tl = { G(0, 0.040f, 0.775f), G(0.024f * s, 0.030f, 0.775f), G(0.023f * s, 0.026f, 0.895f), G(0, 0.022f, 0.95f), G(0, 0.032f, 0.895f) }; Quad(0, 0, tl[0], tl[1], tl[2], tl[4], up); Tri(0, 0, tl[4], tl[2], tl[3], up); Quad(0, 1, G(0, 0.004f, 0.775f), G(0.024f * s, 0.018f, 0.775f), tl[2], G(0, 0.016f, 0.895f), down); Tri(0, 1, G(0, 0.016f, 0.895f), tl[2], tl[3], down);
      }

      // the paint is laid out before it is made wider; the engines stay round
      var flat = pos.ToArray(); for (int i = 0; i < pos.Count; i++) { var q = pos[i]; int f = part[i / 3]; q.X = f >= Petal ? q.X + (Wide - 1) * EngX * Math.Sign(hingeAt[f].X) : q.X * Wide; pos[i] = q; }
      for (int i = 1; i < Parts; i++) { var q = hingeAt[i]; q.X = i >= Petal ? q.X + (Wide - 1) * EngX * Math.Sign(q.X) : q.X * Wide; hingeAt[i] = q; if (i < Petal) { q = hingeAxis[i]; q.X *= Wide; hingeAxis[i] = q.Norm(); } }

      // share corners that are smooth, keep the hard edges
      int n3 = mat.Count; var face = new V3[n3]; var near = new Dictionary<(int, int, int, int), List<int>>(); (int, int, int, int) Key(V3 v, int p) => ((int)Math.Round(v.X * 8000), (int)Math.Round(v.Y * 8000), (int)Math.Round(v.Z * 8000), p);
      for (int i = 0; i < n3; i++) { face[i] = V3.Cross(pos[i * 3 + 1] - pos[i * 3], pos[i * 3 + 2] - pos[i * 3]); for (int c = 0; c < 3; c++) { var q = Key(pos[i * 3 + c], part[i]); if (!near.TryGetValue(q, out var l)) near[q] = l = new List<int>(); l.Add(i); } }
      var g = new Mesh { P = pos.ToArray(), N = new V3[n3 * 3], U = new float[n3 * 3], V = new float[n3 * 3], I = new int[n3 * 3], Mat = mat.ToArray(), Out = new SkyVert[n3 * 3] }; gamePart = new int[n3 * 3];
      for (int i = 0; i < n3 * 3; i++)
      {
        int f = i / 3; var fn = face[f].Norm(); var sum = new V3(); foreach (int o in near[Key(pos[i], part[f])]) if (V3.Dot(face[o].Norm(), fn) > 0.80f) sum += face[o]; g.N[i] = sum.Length() > 1e-12f ? sum.Norm() : fn; g.I[i] = i; gamePart[i] = part[f]; g.U[i] = 0.5f + flat[i].X * 1.35f; g.V[i] = 0.5f - flat[i].Z * 0.98f;
      }
      gameP = (V3[])g.P.Clone(); gameN = (V3[])g.N.Clone();
      // 0 upper skin, 1 belly, 2 darkness, 3 engine petals, 4 bare edges, 5 the petals' hot insides
      g.Tex = new[] { new SkyTex(10, (x, y) => Skin(x, y, true)), new SkyTex(9, (x, y) => Skin(x * 2, y * 2, false)), null, null, null, null };
      g.Col = new[] { new V3(1, 1, 1), new V3(1, 1, 1), new V3(0.015f, 0.015f, 0.02f), new V3(0.20f, 0.20f, 0.215f), new V3(0.42f, 0.42f, 0.41f), new V3(0.1f, 0.1f, 0.1f) }; game = g;
    }

    // The paint: two greys in soft-edged patches, panel lines, and a blue badge on the left wing.
    static int Skin(int px, int py, bool top)
    {
      float x = (px / 1024f - 0.5f) / 1.35f, t = 0.5f + (py / 1024f - 0.5f) / 0.98f, ax = Math.Abs(x), u = px / 1024f, v = py / 1024f;
      float patch = Many(u, v, 5, 4, 210), dark = Step01(0.485f, 0.515f, patch), grime = Many(u, v, 24, 4, 215) - 0.5f; var c = Mix(C(0xBDBAB2), C(0x86847F), dark); if (!top) c = Mix(C(0x77756F), C(0x6A6864), dark); if (t < 0.081f) c = Mix(c, C(0xC6C3BB), 0.8f);
      c = c * (1 + 0.22f * grime - 0.10f * Math.Max(0, Many(u, 0.4f, 40, 2, 219) - 0.55f)); float line = 0;
      void Ink(float d, float w, float how) { line = Math.Max(line, how * Clamp(1.4f - Math.Abs(d) / w, 0, 1)); }
      void Seg(float x0, float t0, float x1, float t1, float w, float how) { float dx = x1 - x0, dt = t1 - t0, q = Clamp(((ax - x0) * dx + (t - t0) * dt) / (dx * dx + dt * dt), 0, 1), ex = ax - x0 - dx * q, et = t - t0 - dt * q; Ink((float)Math.Sqrt(ex * ex + et * et), w, how); }
      const float L = 0.0009f; Seg(0, 0.081f, 0.03f, 0.081f, L, 0.7f); Seg(0.056f, 0.285f, 0.016f, 0.40f, L, 0.5f); Seg(0.016f, 0.40f, 0.016f, 0.55f, L, 0.4f); Seg(0.016f, 0.19f, 0.030f, 0.285f, L, 0.4f); Seg(0.10f, 0.40f, 0.04f, 0.44f, L, 0.45f); Seg(0.04f, 0.44f, 0.04f, 0.53f, L, 0.45f); Seg(0.112f, 0.545f, 0.045f, 0.575f, L, 0.45f);
      Seg(0.035f, 0.66f, 0.097f, 0.66f, L, 0.5f); Seg(0.035f, 0.66f, 0.030f, 0.825f, L, 0.4f); Seg(0.060f, 0.70f, 0.060f, 0.775f, L, 0.35f); Seg(0.034f, 0.775f, 0.10f, 0.775f, L, 0.5f); Seg(0.13f, 0.58f, 0.13f, 0.77f, L, 0.35f); Seg(0.187f, 0.61f, 0.187f, 0.77f, L, 0.6f); Seg(0.14f, 0.60f, 0.255f, 0.69f, L, 0.35f); Seg(0.105f, 0.70f, 0.26f, 0.70f, L, 0.3f); Seg(0.12f, 0.40f, 0.12f, 0.49f, L, 0.35f);
      Seg(0.115f, 0.784f, 0.187f, 0.731f, L * 1.6f, 0.8f); Seg(0.187f, 0.731f, 0.26f, 0.766f, L * 1.6f, 0.8f); Seg(0.26f, 0.66f, 0.26f, 0.81f, L * 1.8f, 0.8f);
      if (ax > 0.05f && ax < 0.09f && (Math.Abs(t - 0.60f) < 0.012f || Math.Abs(t - 0.475f) < 0.012f)) { float q = (ax - 0.05f) / 0.008f % 1, m = Math.Abs(t - 0.60f) < 0.012f ? t - 0.60f : t - 0.475f; if (m > -0.004f && m < 0.012f * (1 - q)) line = Math.Max(line, 0.55f); }      // saw-toothed doors
      if (top && t > 0.095f && t < 0.165f) { float w = 0.0105f * (float)Math.Sqrt(Math.Max(0, Math.Sin((t - 0.095f) / 0.07f * Math.PI))); if (ax < w) c = C(0x23272B) * (1.1f - 0.4f * ax / Math.Max(1e-4f, w)); else Ink(ax - w - 0.002f, L, 0.5f); }      // no canopy, only the pilot's sensor window
      if (top && t > 0.795f && ax > 0.024f && ax < 0.108f) c = c * (1 - 0.45f * Step01(0.795f, EngT, t));                                        // scorched by the engines
      c = c * (1 - 0.75f * line);
      if (top && x < 0)
      {
        float bx = (x + 0.192f) / 0.019f, by = (t - 0.672f) / 0.019f, h = Math.Max(Math.Abs(bx), Math.Abs(bx) * 0.5f + Math.Abs(by) * 0.87f); bool ink = h > 0.78f && h < 1 && !(by > 0.1f && bx > 0.2f) || h < 0.48f && by < 0.25f - bx * 0.6f && by > -0.35f - bx * 0.6f;
        if (Math.Abs(t - 0.702f) < 0.004f && bx > -1.1f && bx < 1.1f && (bx + 1.1f) / 0.44f % 1 > 0.28f) ink = true; if (ink) c = Mix(c, C(0x1D7391), 0.88f);
      }
      return SkyTex.Argb(1, c.X, c.Y, c.Z);
    }

    // The stick: what the flight does decides how every surface stands.
    void WorkFlaps(float dt)
    {
      float turn = bank + roll, rate = dt > 1e-4f ? Clamp(Turned(turn - lastRoll) / dt, -9, 9) : 0, lift2 = dt > 1e-4f ? Clamp((pitch - lastPitch) / dt, -2, 2) : 0; lastRoll = turn; lastPitch = pitch;
      stickRoll += (Clamp(rate * 0.24f, -1, 1) - stickRoll) * Ease(dt, 13); stickPull += (Clamp(g_ * 0.75f + lift2 * 0.9f + (rollT >= 0 ? 0.35f : 0), -1, 1) - stickPull) * Ease(dt, 10); tipsUp += (1 - playing - tipsUp) * Ease(dt, 2.2f); burn += (playing * (0.10f + 0.25f * energy + 0.9f * kick) - burn) * Ease(dt, 26);
      bool ours = Preset == GameJet; jetOut = pf * -1; if (!ours) return; float ax = stickRoll * 0.12f, ay = stickPull * 0.30f; jetOut = (jetOut + pr * ax + pu * ay).Norm();
      for (int k = 0; k < 2; k++)
      {
        int s = k * 2 - 1; float r = stickRoll * s, brake = tipsUp * (1 - 0.6f * Math.Abs(stickPull));      // plus = trailing edge up
        bend[Canard + k] = -0.34f * stickPull + 0.26f * r - 0.07f * kick; bend[InFlap + k] = 0.30f * stickPull + 0.34f * r - 0.42f * brake; bend[OutFlap + k] = 0.16f * stickPull + 0.60f * r + 0.34f * brake; bend[WingTip + k] = 0.62f * tipsUp + 0.16f * Math.Abs(stickPull);
        for (int j = 0; j < Petals; j++) { float q = (j * 2 + 1) * (float)Math.PI / Petals; bend[Petal + k * Petals + j] = -0.20f + 0.36f * Math.Min(1, burn) + 1.1f * (Cos(q) * s * ax + Sin(q) * ay); }
      }
      for (int i = 0; i < gameP.Length; i++)
      {
        int p = gamePart[i]; if (p == 0) continue; var k = hingeAxis[p]; float c = Cos(bend[p]), sn = Sin(bend[p]); V3 Turn(V3 v) => v * c + V3.Cross(k, v) * sn + k * (V3.Dot(k, v) * (1 - c)); game.P[i] = hingeAt[p] + Turn(gameP[i] - hingeAt[p]); game.N[i] = Turn(gameN[i]);
      }
      game.Col[5] = new V3(0.07f, 0.07f, 0.08f) + jet5.Flame * (0.15f + 1.1f * Math.Min(1.2f, burn));
    }
    static Jet jet5 => jets[GameJet];
  }
}
