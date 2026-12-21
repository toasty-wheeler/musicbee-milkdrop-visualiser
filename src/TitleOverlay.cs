using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RetroVis
{
  // MusicBee's current song, faded in over MilkDrop on track change. A per-pixel-alpha layered
  // window (click-through, never activated) so it sits above MilkDrop's Direct3D window.
  public sealed class TitleOverlay : Form
  {
    readonly Control anchor;
    readonly Timer tick = new Timer { Interval = 33 };
    Bitmap image;
    float age = 99;
    int seenVersion = -1;
    const float Hold = 5.5f, FadeIn = 0.5f, FadeOut = 1.2f;

    public TitleOverlay(Control anchor)
    {
      this.anchor = anchor;
      FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
      seenVersion = Engine.NowPlayingVersion;
      tick.Tick += (s, e) => Step();
      tick.Start();
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
      get
      {
        var cp = base.CreateParams;
        cp.ExStyle |= 0x80000 /*LAYERED*/ | 0x20 /*TRANSPARENT*/ | 0x08000000 /*NOACTIVATE*/ | 0x80 /*TOOLWINDOW*/;
        return cp;
      }
    }

    public void ShowNow() { seenVersion = -1; }

    void Step()
    {
      if (anchor.IsDisposed) { Close(); return; }
      int v = Engine.NowPlayingVersion;
      if (v != seenVersion)
      {
        seenVersion = v;
        if (Settings.ShowTitles && !string.IsNullOrEmpty(Engine.NowPlaying)) { age = 0; Build(); }
      }
      var form = anchor.IsHandleCreated ? anchor.FindForm() : null;
      bool usable = form != null && anchor.Visible && IsWindowVisible(anchor.Handle) && !IsIconic(form.Handle) && image != null;
      if (!usable || age > Hold + FadeOut) { if (Visible) Hide(); return; }

      age += tick.Interval / 1000f;
      float a = age < FadeIn ? age / FadeIn : age > Hold ? 1 - (age - Hold) / FadeOut : 1;
      if (Owner != form) Owner = form;
      var r = anchor.RectangleToScreen(anchor.ClientRectangle);
      int m = Math.Max(12, r.Height / 30);
      var pos = new Point(r.Left + m, r.Bottom - image.Height - m);
      if (!Visible) Show();
      Push(pos, (byte)(Math.Max(0, Math.Min(1, a)) * 255));
    }

    void Build()
    {
      var r = anchor.ClientRectangle;
      float size = Math.Max(14, Math.Min(42, r.Height / 18f));
      string text = Engine.NowPlaying;
      using (var probe = new Bitmap(1, 1))
      using (var g0 = Graphics.FromImage(probe))
      using (var font = new Font("Segoe UI Semibold", size, GraphicsUnit.Pixel))
      {
        var sz = g0.MeasureString(text, font, Math.Max(100, r.Width - 40));
        int w = (int)Math.Ceiling(sz.Width) + 12, h = (int)Math.Ceiling(sz.Height) + 12;
        image?.Dispose();
        image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(image))
        using (var path = new GraphicsPath())
        {
          g.Clear(Color.Transparent);
          g.SmoothingMode = SmoothingMode.AntiAlias;
          path.AddString(text, font.FontFamily, (int)FontStyle.Bold, size, new RectangleF(4, 4, w - 8, h - 8), StringFormat.GenericDefault);
          using (var shadow = new Pen(Color.FromArgb(170, 0, 0, 0), Math.Max(3f, size / 7f)) { LineJoin = LineJoin.Round }) g.DrawPath(shadow, path);
          g.FillPath(Brushes.White, path);
        }
      }
    }

    // Draw the bitmap with per-pixel alpha (UpdateLayeredWindow).
    void Push(Point pos, byte alpha)
    {
      IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
      IntPtr hbmp = image.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, hbmp);
      try
      {
        var size = new SIZE { cx = image.Width, cy = image.Height };
        var src = new POINT(); var dst = new POINT { x = pos.X, y = pos.Y };
        var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
        UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
      }
      finally
      {
        SelectObject(mem, old); DeleteObject(hbmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen);
      }
    }

    protected override void Dispose(bool disposing) { if (disposing) { tick.Dispose(); image?.Dispose(); } base.Dispose(disposing); }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dstDc, ref POINT dst, ref SIZE size, IntPtr srcDc, ref POINT src, int key, ref BLENDFUNCTION blend, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  }
}
