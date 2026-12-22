using System;
using System.Collections.Generic;
using System.IO;

namespace RetroVis
{
  public static class Settings
  {
    public static string IniPath;
    public static int VisIndex = 2;
    public static bool AutoCycle = false;
    public static int CycleSeconds = 30;
    public static bool ShowTitles = false;   // song title / visualiser name text over the picture
    public static int Pixels = 315;       // Night Drive, pixelated look: about how many lines (0 = off)
    public static int Quality = 1;        // 0 low, 1 medium, 2 high
    public static int SourceMode = 0;     // 0 auto, 1 system audio, 2 MusicBee only
    public static int Fps = 0;   // 0 = follow the refresh rate of the monitor the visualizer is on
    public static bool MilkRandomise;        // MilkDrop: switch to a random preset every MilkSeconds
    public static int MilkSeconds = 30;
    public static string FullMonitors = "";  // device names to go full screen on, comma separated; empty = every monitor
    public static bool ShowCard = true;
    public static string MilkDropExe;     // path to an installed "MilkDrop 3.exe"   // album art + track info over the visualizer (window/tab)
    public static System.Drawing.Rectangle WindowBounds;
    public static readonly Dictionary<string, int> PresetOf = new Dictionary<string, int>();

    public static void Load()
    {
      if (IniPath == null || !File.Exists(IniPath)) return;
      try
      {
        foreach (var raw in File.ReadAllLines(IniPath))
        {
          int eq = raw.IndexOf('='); if (eq <= 0) continue;
          string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
          int.TryParse(v, out int n);
          switch (k)
          {
            case "vis": VisIndex = n; break;
            case "auto_cycle": AutoCycle = n != 0; break;
            case "cycle_seconds": CycleSeconds = Math.Max(5, Math.Min(600, n)); break;
            case "song_titles": ShowTitles = n != 0; break;   // (old "show_titles" ignored: now off by default)
            case "show_card": ShowCard = n != 0; break;
            case "milkdrop_exe": MilkDropExe = v.Length > 0 ? v : null; break;
            case "pixel_lines": Pixels = n <= 0 ? 0 : Math.Max(120, Math.Min(720, n)); break;
            case "quality": Quality = Math.Max(0, Math.Min(2, n)); break;
            case "source": SourceMode = Math.Max(0, Math.Min(2, n)); break;
            case "fps_cap": Fps = n <= 0 ? 0 : Math.Max(20, Math.Min(360, n)); break;   // (old "fps" key ignored: it was never user-set)
            case "full_monitors": FullMonitors = v; break;
            case "milk_randomise": MilkRandomise = n != 0; break;
            case "milk_seconds": MilkSeconds = Math.Max(3, Math.Min(3600, n)); break;
            case "window":
              var p = v.Split(',');
              if (p.Length == 4 && int.TryParse(p[0], out int x) && int.TryParse(p[1], out int y) && int.TryParse(p[2], out int w) && int.TryParse(p[3], out int h))
                WindowBounds = new System.Drawing.Rectangle(x, y, w, h);
              break;
            default:
              if (k.StartsWith("preset.")) PresetOf[k.Substring(7)] = n;
              break;
          }
        }
      }
      catch { }
    }

    public static void Save()
    {
      if (IniPath == null) return;
      try
      {
        var lines = new List<string>
        {
          "vis=" + VisIndex, "auto_cycle=" + (AutoCycle ? 1 : 0), "cycle_seconds=" + CycleSeconds,
          "song_titles=" + (ShowTitles ? 1 : 0), "show_card=" + (ShowCard ? 1 : 0), "quality=" + Quality, "pixel_lines=" + Pixels, "source=" + SourceMode, "fps_cap=" + Fps, "full_monitors=" + FullMonitors, "milk_randomise=" + (MilkRandomise ? 1 : 0), "milk_seconds=" + MilkSeconds, "milkdrop_exe=" + (MilkDropExe ?? ""),
          $"window={WindowBounds.X},{WindowBounds.Y},{WindowBounds.Width},{WindowBounds.Height}",
        };
        lock (PresetOf) foreach (var kv in PresetOf) lines.Add("preset." + kv.Key + "=" + kv.Value);
        File.WriteAllLines(IniPath, lines);
      }
      catch { }
    }
  }
}
