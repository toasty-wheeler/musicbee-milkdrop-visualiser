using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using RetroVis;

// --menutest: on a hidden desktop (nothing shows or takes focus), open a menu from the hover bar
// and report whether it survives the bar fading out, with and without HoldOpen.
static class MenuTest
{
  [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateDesktop(string n, IntPtr d, IntPtr m, int f, uint access, IntPtr sa);
  [DllImport("user32.dll", SetLastError = true)] static extern bool SetThreadDesktop(IntPtr h);

  public static int Run()
  {
    foreach (bool hold in new[] { false, true })
    {
      var t = new Thread(() => One(hold)); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
    }
    var ft = new Thread(Full); ft.SetApartmentState(ApartmentState.STA); ft.Start(); ft.Join();
    return 0;
  }

  static void Full()
  {
    if (!SetThreadDesktop(CreateDesktop("RetroVisTest", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero))) return;
    var w = new VisWindow(nowPlaying: false);
    w.Shown += (s, e) =>
    {
      void Say(string t)
      {
        string on = ""; foreach (var sc in Screen.AllScreens) { var c = new Point(sc.Bounds.X + 200 - w.Left, sc.Bounds.Y + 200 - w.Top); if (w.Region == null ? w.ClientRectangle.Contains(c) : w.Region.IsVisible(c)) on += " " + sc.DeviceName; }
        Console.WriteLine(t + ": " + w.Bounds + " covers" + on);
      }
      var a = Screen.AllScreens;
      w.SetFullscreen(true); Say("all");
      if (a.Length > 1) { Display.ToggleFullScreen(a[1]); Say("without " + a[1].DeviceName); }
      if (a.Length > 2) { Display.ToggleFullScreen(a[2]); Say("also without " + a[2].DeviceName); }
      Display.ToggleFullScreen(a[0]); Say("last one can't be switched off");
      var end = new System.Windows.Forms.Timer { Interval = 1500 };
      end.Tick += (x, y) => { end.Stop(); w.SetFullscreen(false); Say("back to a window"); w.Close(); };
      end.Start();
    };
    Application.Run(w);
  }

  static void One(bool hold)
  {
    var desk = CreateDesktop("RetroVisTest", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
    if (!SetThreadDesktop(desk)) { Console.WriteLine("no hidden desktop " + Marshal.GetLastWin32Error()); return; }
    var f = new Form { ClientSize = new Size(900, 600), StartPosition = FormStartPosition.Manual, Location = new Point(300, 300) };
    var p = new Panel { Dock = DockStyle.Fill }; f.Controls.Add(p);
    ContextMenuStrip m = null; string log = "";
    f.Shown += (s, e) =>
    {
      var bar = new OverlayBar(p) { Owner = f };
      if (hold) bar.HoldOpen = () => m != null && m.Visible;
      bar.PresetsClicked += (a, b) =>
      {
        m = new ContextMenuStrip(); m.Items.Add("one"); m.Items.Add("two");
        m.Closed += (c, d) => log += " closed:" + d.CloseReason;
        m.Show(new Point(700, 420));
      };
      bar.Show(); bar.Opacity = 0.9;
      var btn = (Button)typeof(OverlayBar).GetField("presets", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(bar);
      bar.Activate(); btn.Focus(); btn.PerformClick();
      Console.WriteLine("hold=" + hold + " menu open=" + m.Visible + " cursor=" + Cursor.Position);
      var end = new System.Windows.Forms.Timer { Interval = 2500 };
      end.Tick += (a, b) => { end.Stop(); Console.WriteLine("  after 2.5 s: menu open=" + m.Visible + " bar visible=" + bar.Visible + log); bar.Dispose(); f.Close(); };
      end.Start();
    };
    Application.Run(f);
  }
}
