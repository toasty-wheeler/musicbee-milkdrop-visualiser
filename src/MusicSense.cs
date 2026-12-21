using System;

namespace RetroVis
{
  // Listens for the parts of the music worth moving to, instead of raw loudness:
  //   the beat      - tempo and a beat clock that runs along with the song (Bpm, BeatPos, Conf)
  //   beat accents  - how hard each beat was really hit (Beats)
  //   notes         - per band, a note that starts and rings out (Level), not every flicker of the spectrum
  //   energy        - quiet verse or full chorus (Energy)
  public sealed class MusicSense
  {
    public const int Bands = 20;
    const int Rate = 60, Ring = 600, MinLag = 20, MaxLag = 64;       // 56 .. 180 beats per minute

    public float Bpm = 110, Conf, Energy;
    public double BeatPos;                      // whole numbers are beats
    public readonly float[] Level = new float[Bands];
    public struct Beat { public float Age, Strength; }
    public readonly Beat[] Beats = new Beat[8]; // newest first
    public bool NewBeat;                        // a beat landed this frame

    readonly float[] raw = new float[Bands], last = new float[Bands], sustain = new float[Bands], note = new float[Bands], jitter = new float[Bands], since = new float[Bands];
    readonly float[] low = new float[Bands], high = new float[Bands];
    readonly float[,] past = new float[7, Bands]; int pastAt;
    readonly float[] onset = new float[Ring], score = new float[MaxLag + 1], sorted = new float[7];
    long hop; float clock, fluxMean, fluxDev = 0.05f, phaseErr, sinceBeat = 9, loud, loudest = 0.05f, period = Rate * 60f / 110, hit;
    long beatNo; int offCount;

    static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

    public void Update(AudioData a, float dt)
    {
      NewBeat = false;
      clock += dt * Rate; int hops = (int)clock; clock -= hops;
      if (hops > 0) Listen(a, Math.Min(hops, 6));

      // The beat clock never jumps: it runs a little faster or slower until it sits on the beat.
      float rate = Rate / period;
      BeatPos += dt * rate * (1 + Clamp(phaseErr * 0.9f, -0.3f, 0.3f));
      phaseErr -= dt * rate * Clamp(phaseErr * 0.9f, -0.3f, 0.3f);
      Bpm = rate * 60;

      sinceBeat += dt; hit *= (float)Math.Exp(-dt * 14);
      for (int i = 0; i < Beats.Length; i++) Beats[i].Age += dt;
      long n = (long)Math.Floor(BeatPos + 0.02 * rate);
      bool strong = hit > 0.55f;
      if (Conf > 0.3f ? n > beatNo && sinceBeat > 0.2f : strong && sinceBeat > 0.45f)      // on the beat; without a steady beat, only on clear accents
      {
        for (int i = Beats.Length - 1; i > 0; i--) Beats[i] = Beats[i - 1];
        Beats[0] = new Beat { Strength = hit }; NewBeat = true; sinceBeat = 0;
      }
      beatNo = Math.Max(beatNo, n);
      if (Beats[0].Age < 0.1f && hit > Beats[0].Strength) Beats[0].Strength = hit;         // the drum may land a moment after the clock

      float beatLen = period / Rate;
      for (int b = 0; b < Bands; b++)
      {
        since[b] += dt; note[b] *= (float)Math.Exp(-dt / (0.8f * beatLen));                // notes ring out over about a beat
        float want = Math.Max(note[b], sustain[b] * 0.55f);
        Level[b] += (want - Level[b]) * Math.Min(1, dt * (want > Level[b] ? 26 : 9));
      }
    }

    void Listen(AudioData a, int hops)
    {
      a.Bands(raw, 60, 11000);
      float flux = 0, sum = 0, wsum = 0, beatLen = period / Rate, step = hops / (float)Rate, ease = Math.Min(1, step * 0.2f);
      for (int b = 0; b < Bands; b++)
      {
        float v = raw[b], w = b < 5 ? 2.2f : 1;
        flux += w * Math.Max(0, v - last[b] - 0.015f); wsum += w; last[b] = v; sum += v * v;

        // The steady part of the band is its middle value over the last tenth of a second; a note is a clear step above it.
        for (int i = 0; i < 7; i++) sorted[i] = past[i, b];
        Array.Sort(sorted); float mid = sorted[3], rise = v - mid;
        past[pastAt, b] = v;
        low[b] = v < low[b] ? v : low[b] + (v - low[b]) * ease; high[b] = v > high[b] ? v : high[b] + (v - high[b]) * ease;
        float span = Math.Max(0.2f, high[b] - low[b]), gate = Clamp((v - 0.12f) * 6, 0, 1);
        if (rise > 0.05f + 2.4f * jitter[b] && rise > 0.16f * span && since[b] > 0.22f * beatLen)
        {
          float size = Clamp(0.35f + 0.75f * (v - low[b]) / span, 0, 1) * gate;
          if (size > note[b]) { note[b] = size; since[b] = 0; }
        }
        jitter[b] += (Math.Abs(rise) - jitter[b]) * Math.Min(1, step * 1.5f);
        float s = Clamp((mid - low[b]) / span, 0, 1) * Clamp((mid - 0.12f) * 6, 0, 1);
        sustain[b] += Clamp(s - sustain[b], -1.6f * step, 1.6f * step);
      }
      pastAt = (pastAt + 1) % 7;
      flux /= wsum;

      // Energy: how full the last couple of seconds were compared with the fullest part of the song so far.
      float now = (float)Math.Sqrt(sum / Bands) * (0.4f + 0.6f * Clamp(a.Volume * 2.5f, 0, 1));
      loud += (now - loud) * Math.Min(1, step * 0.8f);
      loudest = Math.Max(loud, loudest - loudest * step * 0.008f); loudest = Math.Max(loudest, 0.12f);
      Energy = Clamp(loud / loudest, 0, 1); Energy *= Energy;

      // Attacks that stand out from their surroundings.
      float over = Math.Max(0, flux - fluxMean), norm = Math.Min(4, over / Math.Max(0.012f, fluxDev));
      fluxMean += (flux - fluxMean) * Math.Min(1, step * 1.5f); fluxDev += (over * 2 - fluxDev) * Math.Min(1, step * 0.7f);
      if (flux < 0.01f) norm = 0;
      hit = Math.Max(hit, Clamp((norm - 1.2f) / 2.4f, 0, 1));
      for (int i = 0; i < hops; i++) { onset[(int)(hop % Ring)] = norm / hops; hop++; }
      if (hop / 15 != (hop - hops) / 15) Follow((hop / 15) % 2 == 0);
    }

    float At(long back) => onset[(int)(((hop - 1 - back) % Ring + Ring) % Ring)];

    float Alike(int lag)      // how well the attacks repeat after this many steps
    {
      float s = 0; int n = Math.Min(Ring - lag, 420);
      for (int i = 0; i < n; i++) s += At(i) * (At(i + lag) + 0.5f * (At(i + lag - 1) + At(i + lag + 1)));
      return s / n;
    }

    void Follow(bool tempo)
    {
      if (hop < 200) return;
      if (tempo)
      {
        float power = 1e-4f, mean = 0; for (int i = 0; i < 420; i++) { float o = At(i); power += o * o; mean += o; }
        power /= 420; mean /= 420; float chance = 2 * mean * mean, room = Math.Max(1e-3f, power * 1.2f - chance);
        int best = MinLag;
        for (int lag = MinLag; lag <= MaxLag; lag++)
        {
          double oct = Math.Log(3600.0 / lag / 112, 2);
          float v = (Alike(lag) + 0.6f * Alike(lag * 2) + 0.4f * Alike(lag * 4 > 250 ? lag * 3 : lag * 4)) / 2 - chance;
          v = v / room * (float)Math.Exp(-0.5 * oct * oct / 0.5);
          score[lag] += (v - score[lag]) * 0.25f;
          if (score[lag] > score[best]) best = lag;
        }
        int cur = (int)Clamp((float)Math.Round(period), MinLag, MaxLag), near = cur;
        for (int l = Math.Max(MinLag, cur - 2); l <= Math.Min(MaxLag, cur + 2); l++) if (score[l] > score[near]) near = l;
        int pick = score[best] > score[near] * 1.2f + 0.02f ? best : near;                // change tempo only for a clearly better one
        Conf += (Clamp(score[pick] * 2.2f, 0, 1) - Conf) * 0.4f;
        if (Conf > 0.2f)
        {
          // refine on four beats at once: a quarter step of precision
          int c = pick * 4, top = c; float most = -1, l0 = 0, l1 = 0;
          for (int l = c - 3; l <= c + 3; l++) { float v = Alike(l); if (v > most) { most = v; top = l; } }
          l0 = Alike(top - 1); l1 = Alike(top + 1); float bend = l0 - 2 * most + l1;
          float exact = (top + (bend < -1e-6f ? Clamp(0.5f * (l0 - l1) / bend, -0.5f, 0.5f) : 0)) / 4;
          period = Math.Abs(exact - period) > 1.5f ? exact : period + (exact - period) * 0.3f;
        }
      }
      if (Conf < 0.2f) { phaseErr = 0; return; }
      // Where in the beat the attacks fall.
      float bestSum = 0, bestAt = 0; int steps = (int)(period * 2);
      for (int p = 0; p < steps; p++)
      {
        float at = p * 0.5f, s = 0, w = 1;
        for (int k = 0; k < 10; k++, w *= 0.88f) { float x = at + k * period; int i = (int)x; float f = x - i; s += w * (At(i) * (1 - f) + At(i + 1) * f + 0.35f * (i > 0 ? At(i - 1) : 0) + 0.35f * At(i + 2)); }
        if (s > bestSum) { bestSum = s; bestAt = at; }
      }
      double frac = BeatPos - Math.Floor(BeatPos);
      float err = (bestAt + 0.5f) / period + 0.015f * Rate / period - (float)frac; err -= (float)Math.Floor(err + 0.5f);
      if (Math.Abs(err) > 0.2f && ++offCount < 4) return;                                  // one odd bar doesn't throw it off
      if (Math.Abs(err) <= 0.2f) offCount = 0;
      phaseErr = err;
    }
  }
}
