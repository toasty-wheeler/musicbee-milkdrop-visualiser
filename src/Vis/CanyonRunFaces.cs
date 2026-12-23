using System;
using System.Collections.Generic;

namespace RetroVis
{
  // A long, tight bend whose outer cliff has four faces in it. They are the cliff: the same rock, strata and light, pushed out from behind.
  // A headland on the inside of the bend hides them until the plane is well into the turn, and uncovers them one after another.
  // They sing whatever is in the range of a voice.
  public sealed partial class CanyonRun
  {
    sealed class Heads { public double S0, S1; public int Side, Look, Made = -1; public double[] At = new double[4]; public Relief[] Cut = new Relief[4]; public float Along; public readonly float[] X = new float[4], Y = new float[4], Size = new float[4], Tilt = new float[4]; }
    // One face, worked out once: the bare wall (from its middle), how far each point is pushed out, and the wall's own paint.
    sealed class Relief { public V3[] Wall, Paint; public float[] Deep, U, V; public V3 Out, Rise; }
    const int FaceU = 36, FaceV = 34, LipRow = 25, VoiceLow = 6, VoiceHigh = 14; const float FaceWide = 27, FaceHigh = 35, FaceY = 43, FaceSpan = 1.7f, FaceTop = 1.55f, FaceFoot = -1.06f, MouthY = -0.42f, MouthHalf = 0.46f; float voice;      // bands 6 to 14: about 290 to 2900 Hz

    double MakeHeads(Zone z, double s)
    {
      float a = 1.8f * (routeHeading > 0 ? -1 : 1), radius = 148; routeHeading += a; float len = 2 * Math.Abs(a) * radius; z.Turns.Add((s, len, a));
      z.Heads = new Heads { S0 = s, S1 = s + len, Side = -Math.Sign(a), Look = rnd.Next(900) }; Crowd(z.Heads, s + len * 0.80, 2 * Math.Abs(a) / len); z.Marks["faces"] = s - 260; return s + len;
    }
    // Four of them grown into one another: big and small, high and low, heads together or turned away.
    static readonly float[][] crowdSize = { new[] { 1.28f, 0.78f, 1.12f, 0.88f }, new[] { 0.86f, 1.32f, 0.76f, 1.10f }, new[] { 1.06f, 0.80f, 1.36f, 0.74f } }, crowdHigh = { new[] { 51f, 35, 62, 36 }, new[] { 37f, 54, 33, 60 }, new[] { 58f, 34, 53, 31 } }, crowdTilt = { new[] { -0.13f, 0.30f, -0.09f, -0.34f }, new[] { 0.32f, -0.10f, -0.28f, 0.16f }, new[] { -0.24f, 0.22f, 0.07f, 0.38f } };
    void Crowd(Heads q, double at, float bend)
    {
      int k = q.Look % 3; q.Along = 1 / (1 + bend * 0.55f * 66); float x = 0; for (int i = 0; i < 4; i++) { q.Size[i] = crowdSize[k][i]; q.Y[i] = crowdHigh[k][i]; q.Tilt[i] = crowdTilt[k][i] + 0.06f * (Hash(q.Look, i) - 0.5f); if (i > 0) x += (q.Size[i - 1] + q.Size[i]) * FaceWide * (0.70f + 0.07f * Hash(q.Look, i + 9)); q.X[i] = x; q.At[i] = at + x * q.Along; }
    }
    // From a point of face f to metres along and up the cliff, and back.
    static void ToWall(Heads q, int f, float u, float y, out float x, out float high) { float a = u * FaceWide * q.Size[f], b = y * FaceHigh * q.Size[f], c = Cos(q.Tilt[f]), s = Sin(q.Tilt[f]); x = q.X[f] + a * c - b * s; high = q.Y[f] + a * s + b * c; }
    static void ToFace(Heads q, int f, float x, float high, out float u, out float y) { float a = x - q.X[f], b = high - q.Y[f], c = Cos(q.Tilt[f]), s = Sin(q.Tilt[f]); u = (a * c + b * s) / (FaceWide * q.Size[f]); y = (b * c - a * s) / (FaceHigh * q.Size[f]); }
    // How far the rock stands out there. Between two faces one runs into the other. `mine`: how much of it belongs to face f.
    static float Crowded(Heads q, int f, float x, float high, out float mine)
    {
      float sum = 0, all = 1e-5f, own = 0, top = 0; for (int i = 0; i < 4; i++) { ToFace(q, i, x, high, out float u, out float y); float r = u * u / 1.1f + (y + 0.05f) * (y + 0.05f) / 1.15f; if (r > 5) continue; float w = (float)Math.Exp(-3.6f * r), d = Carve(u, y, q.Look + i * 37) * (0.55f + 0.45f * q.Size[i]); sum += w * d; all += w; if (i == f) own = w; else top = Math.Max(top, w); }
      mine = own / Math.Max(1e-6f, own + top); return all < 2e-5f ? -0.8f : sum / all;
    }
    // The cliff steps back to make room for them.
    float Alcove(double s, int side)
    {
      foreach (var z in zones) { var q = z.Heads; if (q == null || side != q.Side || s < q.At[0] - 190 || s > q.At[3] + 90) continue; return Smooth(Clamp((float)(s - q.At[0] + 190) / 90, 0, 1)) * Smooth(Clamp((float)(q.At[3] + 90 - s) / 45, 0, 1)); } return 0;
    }
    // And the inner one comes forward, so the faces stay round the corner.
    float Headland(double s, int side)
    {
      foreach (var z in zones) { var q = z.Heads; if (q == null || side == q.Side || s < q.S0 - 60 || s > q.S1) continue; double len = q.S1 - q.S0; return Smooth(Clamp((float)(s - q.S0 + 40) / 90, 0, 1)) * Smooth(Clamp((float)(q.S0 + len * 0.80 - s) / 90, 0, 1)); } return 0;
    }

    static float Hump(float x, float y) => (float)Math.Exp(-x * x - y * y);
    static float FaceY0(int j) => j <= LipRow ? Lerp(FaceTop, MouthY, j / (float)LipRow) : Lerp(MouthY, FaceFoot, (j - LipRow - 1) / (float)(FaceV - LipRow - 1));
    static float FaceX(int i) => FaceSpan * (i * 2f / FaceU - 1);
    // How far the stone is pushed out, in metres; nothing at the rim. u grows along the way we fly.
    static float Carve(float u, float y, int look)
    {
      float m = Math.Abs(u), wide = 0.9f + 0.3f * Hash(look, 1), brow = 0.36f + (0.10f + 0.12f * Hash(look, 2)) * m, rag = 0.5f * (Noise(u * 2.3f + 30, y * 2.1f + look % 60) - 0.5f), r = (float)Math.Sqrt(u * u / 2.4f + (y - 0.12f) * (y - 0.12f) / (y > 0.12f ? 1.7f : 1.9f)) + rag, body = Smooth(Clamp((1 - r) * 1.7f, 0, 1)), f = Smooth(Clamp((1.06f - m) * 3.2f, 0, 1)) * Smooth(Clamp((1.0f - y) * 3, 0, 1)) * Smooth(Clamp((y + 1.06f) * 7, 0, 1));
      float d = body * (14 + 7 * u), k = 0;
      k += 8.5f * Hump(0, (y - brow) / 0.085f) * Clamp((0.92f - m) * 4, 0, 1) - 11.5f * Hump((m - 0.38f) / 0.20f, (y - 0.22f) / 0.115f);
      float t = (0.36f - y) / 0.50f; if (t > 0 && t < 1.06f) k += (5 + (10 + 5 * Hash(look, 3)) * t) * Smooth(Clamp(1.2f - m / ((0.11f + 0.11f * t) * wide), 0, 1));
      k += 5.5f * Hump((m - 0.60f) / 0.19f, (y + 0.02f) / 0.14f) - 5f * Hump((m - 0.72f) / 0.17f, (y + 0.36f) / 0.18f) + 4f * Hump(u / 0.5f, (y - MouthY) / 0.14f) + (4 + 4 * Hash(look, 4)) * Hump(u / 0.34f, (y + 0.86f) / 0.14f);
      // ledges and cracks run on through the face
      float ledge = 3.4f * (Noise(y * 11 + look % 50, u * 1.3f + 9) - 0.5f) + 3.0f * (Noise(u * 9 + 20, y * 6 + look % 90) - 0.5f); return Math.Max(body * 1.5f, d + k * f) + ledge * body - 0.8f;
    }
    static float Droop(float u, float y) { float k = Math.Min(1.5f, Math.Abs(u) / MouthHalf); return -0.085f * k * k * Hump(0, (y - MouthY) / 0.22f); }      // the corners of the mouth hang
    static float Lips(float u) { float k = u / MouthHalf; return k * k >= 1 ? 0 : (float)Math.Sqrt(1 - k * k); }
    float Gape(int i) => 0.035f + 0.27f * voice * (0.85f + 0.15f * Sin(time * 2 + i * 1.7f));
    V3 EyeColor() => Mix(look.Lamp, new V3(1.6f, 0.55f, 0.12f), 0.35f) * (0.75f + 0.55f * kick + 0.5f * voice);

    void RunHeads(float dt)
    {
      float v = 0, top = 0; for (int b = VoiceLow; b <= VoiceHigh; b++) { v += Band(b); top = Math.Max(top, Band(b)); } v = Clamp(0.65f * v / (VoiceHigh - VoiceLow + 1) * 1.4f + 0.40f * top, 0, 1) * playing; voice += (v - voice) * Ease(dt, v > voice ? 22 : 10);
    }

    // The bare cliff at height y: where it is, its paint and its place in the picture.
    V3 WallAt(double s, int side, float y, out V3 paint, out float v)
    {
      long i = (long)Math.Floor(s / Step); float t = (float)(s / Step - i); int k = side > 0 ? Rows : 0; V3 c0, c1; float v0, v1;
      V3 One(long at, out V3 c, out float w)
      {
        var n = At(at); Shape(n); var a = At(at - 1); var b = At(at + 1); Shape(a); Shape(b); Shine(n, a, b); int j = 3; while (j < 11 && n.P[k + j + 1].Y + n.Y < y) j++; float y0 = n.P[k + j].Y + n.Y, y1 = n.P[k + j + 1].Y + n.Y, q = Clamp((y - y0) / Math.Max(0.5f, y1 - y0), 0, 1); c = n.L[k + j] + (n.L[k + j + 1] - n.L[k + j]) * q; w = Lerp(n.V[k + j], n.V[k + j + 1], q); return Base(n) + n.P[k + j] + (n.P[k + j + 1] - n.P[k + j]) * q;
      }
      var p0 = One(i, out c0, out v0); var p1 = One(i + 1, out c1, out v1); paint = c0 + (c1 - c0) * t; v = Lerp(v0, v1, t); return p0 + (p1 - p0) * t;
    }
    V3 HeadBase(Heads q, int f) { Pose(q.At[f], out var c, out _); return c; }
    Relief ReliefOf(Heads q, int f)
    {
      if (q.Made != madeLook) { q.Made = madeLook; q.Cut = new Relief[4]; } if (q.Cut[f] != null) return q.Cut[f]; const int W = FaceU + 1; int N = W * (FaceV + 1), lk = q.Look + f * 37; var m = q.Cut[f] = new Relief { Wall = new V3[N], Paint = new V3[N], Deep = new float[N], U = new float[N], V = new float[N] };
      Pose(q.At[f], out var c, out float h); m.Out = (Side(h) * (-0.80f * q.Side) - Fwd(h) * 0.60f).Norm(); m.Rise = (FacePoint(q, f, m, 0, 0.5f, 0) - FacePoint(q, f, m, 0, -0.5f, 0)) * 1f;
      for (int j = 0; j <= FaceV; j++) for (int i = 0; i <= FaceU; i++) { ToWall(q, f, FaceX(i), FaceY0(j), out float x, out float high); int k = j * W + i; m.Wall[k] = WallAt(q.At[0] + x * q.Along, q.Side, high, out m.Paint[k], out m.V[k]) - c; m.U[k] = (float)((q.At[0] % 4200 + x * q.Along) / 42); float d = Crowded(q, f, x, high, out float mine); m.Deep[k] = d - 5 * Smooth(Clamp((0.44f - mine) * 9, 0, 1)); }      // past its half it dives under its neighbour
      return m;
    }
    // A point of face f, `d` metres out from the bare wall.
    V3 FacePoint(Heads q, int f, Relief m, float u, float y, float d) { ToWall(q, f, u, y, out float x, out float high); return WallAt(q.At[0] + x * q.Along, q.Side, high, out _, out _) + m.Out * d; }
    float Relief1(Heads q, int f, float u, float y) { ToWall(q, f, u, y, out float x, out float high); return Crowded(q, f, x, high, out _); }

    readonly SkyVert[] faceGrid = new SkyVert[(FaceU + 1) * (FaceV + 1)]; readonly V3[] facePos = new V3[(FaceU + 1) * (FaceV + 1)];
    void DrawHeads(Zone z)
    {
      var q = z.Heads; if (q == null || camS > q.At[3] + 40) return; var glowC = EyeColor(); var mouthC = Mix(look.Lamp2, glowC, 0.25f); const int W = FaceU + 1;
      for (int f = 0; f < 4; f++)
      {
        const float up = 1, open = 1; if (q.At[f] < camS - 45 || q.At[f] > camS + 640) continue; var m = ReliefOf(q, f); var c = HeadBase(q, f); if (!ras.Sees(c + m.Wall[LipRow / 2 * W + FaceU / 2], 75)) continue; int lk = q.Look + f * 37; float gape = Gape(f) * (0.8f + 0.5f * Hash(lk, 6));
        for (int j = 0; j <= FaceV; j++) for (int i = 0; i <= FaceU; i++) { float u = FaceX(i), y0 = FaceY0(j); int k = j * W + i; facePos[k] = c + m.Wall[k] + m.Out * (m.Deep[k] * up - 0.4f) + m.Rise * ((Droop(u, y0) * up - (j > LipRow ? gape * Lips(u) * Clamp((y0 - FaceFoot) * 5, 0, 1) : 0))); }
        var key = (Up * 0.75f + m.Out * 0.5f + sunDir * 0.35f).Norm();
        for (int j = 0; j <= FaceV; j++) for (int i = 0; i <= FaceU; i++)
          {
            // the wall's own light, changed by as much as the carving turns the stone
            int k = j * W + i, l = Math.Max(0, i - 1), r = Math.Min(FaceU, i + 1), t = j == LipRow + 1 ? j : Math.Max(0, j - 1), b = j == LipRow ? j : Math.Min(FaceV, j + 1); if (t == b) t = Math.Max(0, j - 1); V3 Nor(V3 x, V3 y) { var n = V3.Cross(x, y).Norm(); return V3.Dot(n, m.Out) < 0 ? n * -1 : n; }
            var nn = Nor(facePos[j * W + r] - facePos[j * W + l], facePos[t * W + i] - facePos[b * W + i]); var nw = Nor(m.Wall[j * W + r] - m.Wall[j * W + l], m.Wall[t * W + i] - m.Wall[b * W + i]);
            float u = FaceX(i), y0 = FaceY0(j), hollow = m.Deep[k] - 0.25f * (m.Deep[j * W + Math.Max(0, i - 3)] + m.Deep[j * W + Math.Min(FaceU, i + 3)] + m.Deep[Math.Max(0, j - 3) * W + i] + m.Deep[Math.Min(FaceV, j + 3) * W + i]), shade = Clamp(1 + 1.25f * (V3.Dot(nn, key) - V3.Dot(nw, key)) + 0.055f * hollow * up, 0.20f, 1.7f); var p = m.Paint[k] * shade;
            float near = Hump((Math.Abs(u) - 0.40f) / 0.22f, (y0 - 0.22f) / 0.15f), lip = Hump(u / 0.55f, (y0 - MouthY) / 0.16f) * (0.10f + voice); p = p + Mul(glowC, look.RockC) * (0.35f * near * open) + Mul(mouthC, look.RockC) * (0.45f * lip * open); faceGrid[k] = ras.At(facePos[k], m.U[k], m.V[k], p.X, p.Y, p.Z);
          }
        for (int j = 0; j < FaceV; j++) if (j != LipRow) for (int i = 0; i < FaceU; i++) ras.Quad(ref faceGrid[j * W + i], ref faceGrid[j * W + i + 1], ref faceGrid[(j + 1) * W + i + 1], ref faceGrid[(j + 1) * W + i], rock, SkyRaster.TwoSided);
        // the eyes: slits of light deep under the brow
        const int G = SkyRaster.TwoSided | SkyRaster.Glowing; float slant = 0.05f + 0.06f * Hash(lk, 2), de = 0; foreach (int s in new[] { -1, 1 })
          for (int k = 0; k < 2; k++) { if (k == 0) de = Math.Max(Relief1(q, f, s * 0.40f, 0.22f), Relief1(q, f, s * 0.30f, 0.20f)); float w = k == 0 ? 0.88f : 0.42f, d = de + 1.6f + k * 0.5f; V3 E(float x, float y) => FacePoint(q, f, m, s * (0.40f + x * w), 0.215f + y * w * open, d); var col = k == 0 ? glowC : Mix(glowC, new V3(2, 2, 1.8f), 0.55f); Flat(E(-0.17f, -0.03f - slant), E(-0.02f, 0.012f), E(0.17f, 0.040f + slant), E(0.03f, -0.050f), null, col * open, G); }
        // the mouth: a dark cave, and in it the voice as a row of bars, low notes in the middle
        const int K = 17; float dm = Relief1(q, f, 0, MouthY) - 6.5f; for (int i = 0; i < K; i++)
        {
          float u0 = Lerp(-MouthHalf, MouthHalf, i / (float)K), u1 = Lerp(-MouthHalf, MouthHalf, (i + 1) / (float)K), um = (u0 + u1) / 2, g0 = gape * Lips(u0) + 0.02f, g1 = gape * Lips(u1) + 0.02f, gm = gape * Lips(um), h0 = Droop(u0, MouthY), h1 = Droop(u1, MouthY), hm = Droop(um, MouthY); V3 T(float u, float y, float d) => FacePoint(q, f, m, u, y, d + 6 * u);
          Flat(T(u0, MouthY + 0.03f + h0, dm), T(u1, MouthY + 0.03f + h1, dm), T(u1, MouthY - g1 + h1, dm), T(u0, MouthY - g0 + h0, dm), null, mouthC * 0.05f, G);
          int b = VoiceLow + Math.Abs(i - K / 2); float lv = Band(b) * playing, bar = gm * 0.5f * (0.10f + 0.90f * lv), mid = MouthY - gm / 2 + hm, x0 = Lerp(u0, u1, 0.14f), x1 = Lerp(u0, u1, 0.86f); var col = Mix(mouthC, new V3(1.7f, 1.7f, 1.6f), 0.5f * lv) * (0.45f + 1.0f * lv); Flat(T(x0, mid + bar, dm + 1), T(x1, mid + bar, dm + 1), T(x1, mid - bar, dm + 1), T(x0, mid - bar, dm + 1), null, col, G);
        }
      }
    }
    void HeadGlow(Zone z)
    {
      var q = z.Heads; if (q == null || camS > q.At[3]) return; var c0 = EyeColor(); var m0 = Mix(look.Lamp2, c0, 0.25f);
      for (int f = 0; f < 4; f++)
      {
        const float open = 1; if (q.At[f] < camS - 5 || q.At[f] > camS + 640) continue; var m = ReliefOf(q, f); int lk = q.Look + f * 37; float d = Relief1(q, f, 0.40f, 0.22f) + 4; var mid = FacePoint(q, f, m, 0, 0, 0); if (V3.Dot(eye - mid, m.Out) < 20) continue;
        foreach (int s in new[] { -1, 1 }) Bill(FacePoint(q, f, m, s * 0.40f, 0.215f, d), 10, 7, glow, c0, 0.5f * open, true); Bill(FacePoint(q, f, m, 0, MouthY - Gape(f) / 2, Relief1(q, f, 0, MouthY) + 1), 17, 5 + 13 * voice, glow, m0, (0.12f + 0.45f * voice) * open, true);
      }
    }
    static int headsMet; static float headRoom = 99;
    void CheckHeads(Zone z, double was)
    {
      var q = z.Heads; if (q == null) return; for (int f = 0; f < 4; f++)
      {
        if (q.At[f] > was && q.At[f] <= flown) headsMet++; if (Math.Abs(flown - q.At[f]) > 60) continue; var m = ReliefOf(q, f); var c = HeadBase(q, f); for (int k = 0; k < m.Wall.Length; k += 5) { var p = c + m.Wall[k] + m.Out * m.Deep[k]; headRoom = Math.Min(headRoom, Math.Min((p - pos).Length() - 8, (p - eye).Length())); }
      }
    }
  }
}
