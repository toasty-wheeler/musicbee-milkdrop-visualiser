using System;
using System.Diagnostics;

namespace RetroVis
{
  // One frame of analysed audio handed to the visualizers.
  public sealed class AudioData
  {
    public const int WaveLen = 576;   // the classic scope sample count
    public const int SpecLen = 512;
    public readonly float[] Wave = new float[WaveLen];   // mono, -1..1
    public readonly float[] WaveL = new float[WaveLen];  // left / right, for lissajous
    public readonly float[] WaveR = new float[WaveLen];
    public readonly float[] Spec = new float[SpecLen];   // 0..1, linear bins 0..SampleRate/2
    public float SampleRate = 48000;
    public float Bass = 1, Mid = 1, Treb = 1;            // ~1 = average loudness for this song
    public float BassAtt = 1, MidAtt = 1, TrebAtt = 1;   // smoothed versions
    public float Volume;                                  // 0..1 rms-ish
    public bool Beat;
    public float Time;                                    // seconds since start
    public string Source = "";

    // Spectrum value at a frequency in Hz (max over a band from f0 to f1).
    public float Band(float f0, float f1)
    {
      float binHz = SampleRate * 0.5f / SpecLen;
      int a = Math.Max(1, (int)(f0 / binHz)), b = Math.Min(SpecLen - 1, Math.Max(a, (int)(f1 / binHz)));
      float m = 0;
      for (int i = a; i <= b; i++) if (Spec[i] > m) m = Spec[i];
      return m;
    }

    // N log-spaced bands between 40 Hz and 16 kHz.
    public void Bands(float[] dst, float lo = 40, float hi = 16000)
    {
      int n = dst.Length;
      double r = Math.Log(hi / lo);
      for (int i = 0; i < n; i++)
      {
        float f0 = (float)(lo * Math.Exp(r * i / n)), f1 = (float)(lo * Math.Exp(r * (i + 1) / n));
        dst[i] = Band(f0, f1);
      }
    }
  }

  public interface IAudioFeed
  {
    // Fill the latest samples (interleaved stereo float) into l/r, newest last. Return false if no data.
    bool ReadWave(float[] l, float[] r, out float sampleRate);
  }

  // Turns raw samples (or a borrowed spectrum) into AudioData each frame.
  public sealed class Analyzer
  {
    const int N = 1024;
    readonly float[] l = new float[N], r = new float[N], re = new float[N], im = new float[N], win = new float[N];
    readonly float[] mbSpec = new float[1024];
    float bassLong = 0.01f, midLong = 0.01f, trebLong = 0.01f;
    float lastBeat = -10;
    readonly Stopwatch clock = Stopwatch.StartNew();
    public static double FixedStep; double fixedTime;                       // test hook: time moves by this much a frame, not by the clock
    float synthPhase;

    public IAudioFeed Feed;                       // system loopback (or synthetic in the harness)
    public Func<float[], int> MusicBeeSpectrum;   // MusicBee's own FFT, used when loopback is silent
    public Func<bool> IsPlaying;                  // null = always
    public int SourceMode;                        // 0 auto, 1 system loopback, 2 MusicBee

    float silentFor;

    public Analyzer()
    {
      for (int i = 0; i < N; i++) win[i] = 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * i / (N - 1));
    }

    public void Update(AudioData a, float dt)
    {
      a.Time = (float)(FixedStep > 0 ? fixedTime += FixedStep : clock.Elapsed.TotalSeconds);
      bool playing = IsPlaying == null || SafePlaying();
      bool haveWave = false;
      float sr = 48000;

      if (playing && SourceMode != 2 && Feed != null)
      {
        try { haveWave = Feed.ReadWave(l, r, out sr); } catch { haveWave = false; }
        if (haveWave)
        {
          float e = 0;
          for (int i = N - 2048 / 4; i < N; i++) e += l[i] * l[i] + r[i] * r[i];
          if (e < 1e-7f) silentFor += dt; else silentFor = 0;
          if (SourceMode == 0 && silentFor > 0.6f) haveWave = false;
        }
      }

      if (haveWave)
      {
        a.SampleRate = sr;
        a.Source = "system audio";
        for (int i = 0; i < N; i++) { re[i] = (l[i] + r[i]) * 0.5f * win[i]; im[i] = 0; }
        Fft(re, im);
        float norm = 4f / N;
        for (int i = 0; i < AudioData.SpecLen; i++)
        {
          float m = (float)Math.Sqrt(re[i] * re[i] + im[i] * im[i]) * norm;
          a.Spec[i] = ToLevel(m * (1 + i * 0.02f)); // gentle tilt so highs are visible
        }
        int off = N - AudioData.WaveLen;
        for (int i = 0; i < AudioData.WaveLen; i++)
        {
          a.WaveL[i] = l[off + i]; a.WaveR[i] = r[off + i];
          a.Wave[i] = (l[off + i] + r[off + i]) * 0.5f;
        }
      }
      else if (playing && SourceMode != 1 && MusicBeeSpectrum != null && ReadMusicBee(a))
      {
        a.Source = "MusicBee";
      }
      else
      {
        a.Source = playing ? "no signal" : "stopped";
        for (int i = 0; i < AudioData.SpecLen; i++) a.Spec[i] *= 0.85f;
        for (int i = 0; i < AudioData.WaveLen; i++) { a.Wave[i] *= 0.8f; a.WaveL[i] *= 0.8f; a.WaveR[i] *= 0.8f; }
      }

      // Band energies relative to the song's own running average (MilkDrop-like bass/mid/treb).
      float binHz = a.SampleRate * 0.5f / AudioData.SpecLen;
      float bass = Energy(a.Spec, 20 / binHz, 160 / binHz);
      float mid = Energy(a.Spec, 160 / binHz, 2500 / binHz);
      float treb = Energy(a.Spec, 2500 / binHz, 12000 / binHz);
      float k = Math.Min(1f, dt * 0.35f);
      bassLong += (bass - bassLong) * k; midLong += (mid - midLong) * k; trebLong += (treb - trebLong) * k;
      a.Bass = Clamp(bass / Math.Max(bassLong, 0.02f), 0, 3);
      a.Mid = Clamp(mid / Math.Max(midLong, 0.02f), 0, 3);
      a.Treb = Clamp(treb / Math.Max(trebLong, 0.02f), 0, 3);
      float ka = Math.Min(1f, dt * 6f);
      a.BassAtt += (a.Bass - a.BassAtt) * ka; a.MidAtt += (a.Mid - a.MidAtt) * ka; a.TrebAtt += (a.Treb - a.TrebAtt) * ka;

      float v = 0;
      for (int i = 0; i < AudioData.WaveLen; i++) v += a.Wave[i] * a.Wave[i];
      v = (float)Math.Sqrt(v / AudioData.WaveLen) * 2.5f;
      if (!haveWave) v = Math.Max(v, (bass + mid) * 0.6f);
      a.Volume += (Clamp(v, 0, 1) - a.Volume) * Math.Min(1f, dt * 12f);

      a.Beat = false;
      if (a.Bass > 1.35f && a.Bass > a.BassAtt * 1.12f && a.Time - lastBeat > 0.28f && bass > 0.05f)
      {
        a.Beat = true; lastBeat = a.Time;
      }
    }

    bool SafePlaying() { try { return IsPlaying(); } catch { return true; } }

    bool ReadMusicBee(AudioData a)
    {
      int n;
      try
      {
        Array.Clear(mbSpec, 0, mbSpec.Length);
        n = MusicBeeSpectrum(mbSpec);
      }
      catch { return false; }
      if (n <= 0 || n > mbSpec.Length) n = 512;
      float sum = 0;
      for (int i = 0; i < n; i++) sum += mbSpec[i];
      if (sum <= 1e-6f) return false;
      a.SampleRate = 44100;
      for (int i = 0; i < AudioData.SpecLen; i++)
      {
        float src = i * (n / (float)AudioData.SpecLen);
        int j = Math.Min(n - 1, (int)src);
        a.Spec[i] = ToLevel(Math.Abs(mbSpec[j]) * (1 + i * 0.02f));
      }
      // MusicBee doesn't expose the live waveform, so build a plausible one from the strongest bins.
      synthPhase += 0.016f;
      for (int i = 0; i < AudioData.WaveLen; i++)
      {
        float s = 0;
        for (int b = 2; b < 64; b += 3)
          s += a.Spec[b] * a.Spec[b] * (float)Math.Sin(i * b * 0.011f + synthPhase * (b + 3) + b * 1.7f);
        s *= 0.35f;
        a.Wave[i] = s; a.WaveL[i] = s;
        a.WaveR[i] = s * 0.8f + 0.2f * (float)Math.Sin(i * 0.05f + synthPhase * 3);
      }
      return true;
    }

    static float ToLevel(float m)
    {
      float db = 20f * (float)Math.Log10(m + 1e-9f);
      return Clamp((db + 72f) / 66f, 0, 1);
    }

    static float Energy(float[] s, float a, float b)
    {
      int i0 = Math.Max(1, (int)a), i1 = Math.Min(s.Length - 1, Math.Max(i0, (int)b));
      float e = 0;
      for (int i = i0; i <= i1; i++) e += s[i] * s[i];
      return e / (i1 - i0 + 1);
    }

    static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

    static void Fft(float[] re, float[] im)
    {
      int n = re.Length;
      for (int i = 1, j = 0; i < n; i++)
      {
        int bit = n >> 1;
        for (; (j & bit) != 0; bit >>= 1) j ^= bit;
        j ^= bit;
        if (i < j) { float t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
      }
      for (int len = 2; len <= n; len <<= 1)
      {
        double ang = -2 * Math.PI / len;
        float wr = (float)Math.Cos(ang), wi = (float)Math.Sin(ang);
        for (int i = 0; i < n; i += len)
        {
          float cr = 1, ci = 0;
          for (int j = 0; j < len / 2; j++)
          {
            int a = i + j, b = a + len / 2;
            float tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
            re[b] = re[a] - tr; im[b] = im[a] - ti;
            re[a] += tr; im[a] += ti;
            float ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
          }
        }
      }
    }
  }
}
