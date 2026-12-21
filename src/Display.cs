using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RetroVis
{
  // Monitor refresh rates, so visualizers run at the rate of the screen they're on.
  public static class Display
  {
    // Monitors chosen for full screen (all of them until the user picks; never none).
    public static Screen[] FullScreens()
    {
      var all = Screen.AllScreens;
      if (string.IsNullOrEmpty(Settings.FullMonitors)) return all;
      var want = Settings.FullMonitors.Split(',');
      var got = Array.FindAll(all, s => Array.IndexOf(want, s.DeviceName) >= 0);
      return got.Length > 0 ? got : all;
    }

    public static event Action FullScreensChanged;
    public static void ToggleFullScreen(Screen s)
    {
      var now = FullScreens();
      bool on = Array.Exists(now, x => x.DeviceName == s.DeviceName);
      if (on && now.Length == 1) return;                                     // at least one stays on
      var next = on ? Array.FindAll(now, x => x.DeviceName != s.DeviceName) : Array.FindAll(Screen.AllScreens, x => x.DeviceName == s.DeviceName || Array.Exists(now, y => y.DeviceName == x.DeviceName));
      Settings.FullMonitors = next.Length == Screen.AllScreens.Length ? "" : string.Join(",", Array.ConvertAll(next, x => x.DeviceName));
      Settings.Save();
      FullScreensChanged?.Invoke();
    }

    // Refresh rate (Hz) of the monitor showing most of this window; 60 if unknown.
    public static int RefreshRate(IntPtr hwnd)
    {
      try { return Rate(Screen.FromHandle(hwnd).DeviceName); } catch { return 60; }
    }

    // Highest refresh rate among all monitors.
    public static int MaxRefreshRate()
    {
      int max = 0;
      try { foreach (var s in Screen.AllScreens) max = Math.Max(max, Rate(s.DeviceName)); } catch { }
      return max > 0 ? max : 60;
    }

    static int Rate(string device)
    {
      var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
      if (EnumDisplaySettings(device, -1 /*ENUM_CURRENT_SETTINGS*/, ref dm) && dm.dmDisplayFrequency > 1) return dm.dmDisplayFrequency;
      return 60;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
      public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
      public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
      public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
      [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
      public short dmLogPixels;
      public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
      public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);
  }
}
