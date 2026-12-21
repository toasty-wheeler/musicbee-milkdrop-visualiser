using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RetroVis
{
  // Monitor refresh rates, so visualizers run at the rate of the screen they're on.
  public static class Display
  {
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
