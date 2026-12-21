using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RetroVis
{
  // Hover buttons (full screen, presets) at the top-right of a visualizer. A separate small
  // window so it sits above MilkDrop's Direct3D window; it fades in while the mouse is near
  // that corner and fades out when it leaves.
  public sealed class OverlayBar : Form
  {
    public event EventHandler FullscreenClicked, PresetsClicked;
    readonly Control anchor;
    readonly Timer poll = new Timer { Interval = 50 };
    readonly Button full, presets;
    double target;
    const double MaxOpacity = 0.9;

    public OverlayBar(Control anchor)
    {
      this.anchor = anchor;
      FormBorderStyle = FormBorderStyle.None;
      ShowInTaskbar = false;
      StartPosition = FormStartPosition.Manual;
      BackColor = Color.FromArgb(18, 18, 22);
      Opacity = 0;
      full = MakeButton("⛶  Full screen", (s, e) => FullscreenClicked?.Invoke(this, EventArgs.Empty));
      presets = MakeButton("☰  Presets", (s, e) => PresetsClicked?.Invoke(this, EventArgs.Empty));
      Controls.Add(presets); Controls.Add(full);
      LayoutButtons();
      poll.Tick += (s, e) => Tick();
      poll.Start();
    }

    Button MakeButton(string text, EventHandler click)
    {
      var b = new Button
      {
        Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(40, 40, 48),
        Font = new Font("Segoe UI", 10f), TabStop = false, Cursor = Cursors.Hand, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 3, 8, 3),
      };
      b.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 92);
      b.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 70, 84);
      b.Click += click;
      return b;
    }

    public bool IsFullscreen { set { full.Text = value ? "✕  Exit full screen" : "⛶  Full screen"; LayoutButtons(); } }

    void LayoutButtons()
    {
      const int pad = 5, gap = 5;
      var a = presets.GetPreferredSize(Size.Empty); var b = full.GetPreferredSize(Size.Empty);
      int h = Math.Max(a.Height, b.Height);
      presets.SetBounds(pad, pad, a.Width, h);
      full.SetBounds(pad + a.Width + gap, pad, b.Width, h);
      ClientSize = new Size(pad * 2 + a.Width + gap + b.Width, pad * 2 + h);
    }

    // Screen point just below the Presets button, for its drop-down.
    public Point PresetsAnchor => presets.PointToScreen(new Point(presets.Width, presets.Height + 4));

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
      get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x80 /*TOOLWINDOW*/; return cp; }
    }

    void Tick()
    {
      if (anchor.IsDisposed) { Close(); return; }
      var form = anchor.IsHandleCreated ? anchor.FindForm() : null;
      bool usable = form != null && anchor.Visible && IsWindowVisible(anchor.Handle) && !IsIconic(form.Handle) && anchor.Width > 120 && anchor.Height > 60;
      if (!usable) { target = 0; if (Visible) Hide(); Opacity = 0; return; }
      if (Owner != form) Owner = form;

      var r = anchor.RectangleToScreen(anchor.ClientRectangle);
      var loc = new Point(r.Right - Width - 12, r.Top + 12);
      if (Location != loc) Location = loc;

      // "Near": within a generous zone around the bar, and inside the visualizer.
      var p = Cursor.Position;
      var zone = new Rectangle(loc.X - 160, loc.Y - 12, Width + 172, Height + 140);
      bool near = r.Contains(p) && zone.Contains(p) || Bounds.Contains(p) || (Control.MouseButtons != MouseButtons.None && Bounds.Contains(p));
      target = near ? MaxOpacity : 0;

      if (target > 0 && !Visible) { Opacity = 0; Show(); }
      double o = Opacity + (target > Opacity ? 0.18 : -0.08);
      o = Math.Max(0, Math.Min(MaxOpacity, o));
      if (Math.Abs(o - Opacity) > 0.001) Opacity = o;
      if (o <= 0 && Visible) Hide();
    }

    protected override void Dispose(bool disposing) { if (disposing) poll.Dispose(); base.Dispose(disposing); }

    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  }
}
