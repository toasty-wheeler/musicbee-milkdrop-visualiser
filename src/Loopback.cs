using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace RetroVis
{
  // WASAPI shared-mode loopback capture of the default output device (what you hear).
  // Gives a real waveform, which MusicBee's plugin API doesn't expose.
  public sealed class Loopback : IAudioFeed, IDisposable
  {
    const int Cap = 8192;
    readonly float[] ringL = new float[Cap], ringR = new float[Cap];
    int head; // next write index
    long lastDataTicks;
    readonly object gate = new object();
    float sampleRate = 48000;
    Thread thread;
    volatile bool running;
    public string Status = "starting";

    static Loopback shared; static int refs;
    public static Loopback Acquire()
    {
      lock (typeof(Loopback))
      {
        if (shared == null) { shared = new Loopback(); shared.Start(); }
        refs++;
        return shared;
      }
    }
    public static void Release()
    {
      lock (typeof(Loopback))
      {
        if (--refs <= 0 && shared != null) { shared.Dispose(); shared = null; refs = 0; }
      }
    }

    void Start()
    {
      running = true;
      thread = new Thread(Run) { IsBackground = true, Name = "RetroVis loopback" };
      thread.SetApartmentState(ApartmentState.MTA);
      thread.Start();
    }

    public void Dispose()
    {
      running = false;
      thread?.Join(1000);
    }

    public bool ReadWave(float[] l, float[] r, out float sr)
    {
      sr = sampleRate;
      lock (gate)
      {
        // No packets for a while means nothing is playing (loopback sends nothing when silent).
        if (DateTime.UtcNow.Ticks - lastDataTicks > TimeSpan.TicksPerMillisecond * 300)
        {
          Array.Clear(l, 0, l.Length); Array.Clear(r, 0, r.Length);
          return lastDataTicks != 0;
        }
        int n = l.Length, start = head - n;
        for (int i = 0; i < n; i++)
        {
          int j = (start + i) & (Cap - 1);
          l[i] = ringL[j]; r[i] = ringR[j];
        }
      }
      return true;
    }

    void Run()
    {
      while (running)
      {
        try { Capture(); }
        catch (Exception e) { Status = "error: " + e.Message; }
        // Device changed or failed; retry shortly.
        for (int i = 0; i < 20 && running; i++) Thread.Sleep(100);
      }
    }

    void Capture()
    {
      var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCo();
      IMMDevice dev = null; IAudioClient client = null; IAudioCaptureClient cap = null; IntPtr fmt = IntPtr.Zero;
      try
      {
        Check(enumerator.GetDefaultAudioEndpoint(0 /*eRender*/, 1 /*eMultimedia*/, out dev));
        var iid = typeof(IAudioClient).GUID;
        Check(dev.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out object o));
        client = (IAudioClient)o;
        Check(client.GetMixFormat(out fmt));
        int tag = Marshal.ReadInt16(fmt, 0), ch = Marshal.ReadInt16(fmt, 2), rate = Marshal.ReadInt32(fmt, 4);
        int align = Marshal.ReadInt16(fmt, 12), bits = Marshal.ReadInt16(fmt, 14);
        bool isFloat = tag == 3;
        if (tag == unchecked((short)0xFFFE))
        {
          var sub = new byte[16]; Marshal.Copy(fmt + 24, sub, 0, 16);
          isFloat = new Guid(sub) == new Guid("00000003-0000-0010-8000-00aa00389b71");
        }
        Check(client.Initialize(0 /*shared*/, 0x00020000 /*LOOPBACK*/, 10_000_000 / 5, 0, fmt, IntPtr.Zero));
        var cid = typeof(IAudioCaptureClient).GUID;
        Check(client.GetService(ref cid, out object co));
        cap = (IAudioCaptureClient)co;
        sampleRate = rate;
        Check(client.Start());
        Status = $"capturing {rate} Hz {ch}ch {(isFloat ? "float" : bits + "-bit")}";
        long devCheck = DateTime.UtcNow.Ticks;

        while (running)
        {
          Thread.Sleep(8);
          while (cap.GetNextPacketSize(out uint pkt) == 0 && pkt > 0)
          {
            if (cap.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _) != 0) break;
            Push(data, (int)frames, ch, align, bits, isFloat, (flags & 2) != 0);
            cap.ReleaseBuffer(frames);
          }
          // Follow default-device changes (e.g. headphones plugged in) every few seconds.
          if (DateTime.UtcNow.Ticks - devCheck > TimeSpan.TicksPerSecond * 3)
          {
            devCheck = DateTime.UtcNow.Ticks;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out IMMDevice now) == 0)
            {
              bool changed = Id(now) != Id(dev);
              Marshal.ReleaseComObject(now);
              if (changed) break;
            }
          }
        }
        client.Stop();
      }
      finally
      {
        if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt);
        if (cap != null) Marshal.ReleaseComObject(cap);
        if (client != null) Marshal.ReleaseComObject(client);
        if (dev != null) Marshal.ReleaseComObject(dev);
        Marshal.ReleaseComObject(enumerator);
      }
    }

    static string Id(IMMDevice d)
    {
      if (d.GetId(out IntPtr p) != 0) return "";
      string s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s;
    }

    unsafe void Push(IntPtr data, int frames, int ch, int align, int bits, bool isFloat, bool silent)
    {
      lock (gate)
      {
        lastDataTicks = DateTime.UtcNow.Ticks;
        byte* b = (byte*)data;
        for (int f = 0; f < frames; f++)
        {
          float lv = 0, rv = 0;
          if (!silent && data != IntPtr.Zero)
          {
            byte* p = b + f * align;
            if (isFloat && bits == 32) { lv = ((float*)p)[0]; rv = ch > 1 ? ((float*)p)[1] : lv; }
            else if (bits == 16) { lv = ((short*)p)[0] / 32768f; rv = ch > 1 ? ((short*)p)[1] / 32768f : lv; }
            else if (bits == 24) { lv = S24(p) ; rv = ch > 1 ? S24(p + 3) : lv; }
            else if (bits == 32) { lv = ((int*)p)[0] / 2147483648f; rv = ch > 1 ? ((int*)p)[1] / 2147483648f : lv; }
          }
          ringL[head & (Cap - 1)] = lv; ringR[head & (Cap - 1)] = rv;
          head++;
        }
        if (head > 1 << 30) head &= Cap - 1;
      }
    }

    static unsafe float S24(byte* p) => ((p[0] << 8) | (p[1] << 16) | (p[2] << 24)) / 2147483648f;

    static void Check(int hr) { if (hr != 0) Marshal.ThrowExceptionForHR(hr); }

    // ---- COM interop ----
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCo { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
      [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
      [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
      [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
      [PreserveSig] int OpenPropertyStore(int access, out IntPtr props);
      [PreserveSig] int GetId(out IntPtr id);
      [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
      [PreserveSig] int Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
      [PreserveSig] int GetBufferSize(out uint frames);
      [PreserveSig] int GetStreamLatency(out long latency);
      [PreserveSig] int GetCurrentPadding(out uint padding);
      [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
      [PreserveSig] int GetMixFormat(out IntPtr format);
      [PreserveSig] int GetDevicePeriod(out long def, out long min);
      [PreserveSig] int Start();
      [PreserveSig] int Stop();
      [PreserveSig] int Reset();
      [PreserveSig] int SetEventHandle(IntPtr handle);
      [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
      [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
      [PreserveSig] int ReleaseBuffer(uint frames);
      [PreserveSig] int GetNextPacketSize(out uint frames);
    }
  }
}
