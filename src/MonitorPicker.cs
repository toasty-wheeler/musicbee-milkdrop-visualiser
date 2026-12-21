using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RetroVis
{
  // Little map of the monitors, shown under the full-screen button: click one to switch it on or
  // off for full screen. Takes effect straight away when already full screen.
  public sealed class MonitorPicker : Form
  {
    const int Pad = 12, MapW = 260, Head = 24;
    Rectangle[] boxes = new Rectangle[0]; Screen[] screens = new Screen[0];
    int hot = -1;

    public MonitorPicker()
    {
      FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
      BackColor = Color.FromArgb(24, 24, 28); Font = new Font("Segoe UI", 9f);
      SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
      Cursor = Cursors.Hand;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
      get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x80 /*TOOLWINDOW*/; return cp; }
    }

    public void LayoutMap()
    {
      screens = Screen.AllScreens;
      Array.Sort(screens, (a, b) => string.CompareOrdinal(a.DeviceName, b.DeviceName));
      var all = screens[0].Bounds; foreach (var s in screens) all = Rectangle.Union(all, s.Bounds);
      float k = Math.Min(MapW / (float)all.Width, 170f / all.Height);
      boxes = Array.ConvertAll(screens, s => new Rectangle(Pad + (int)((s.Bounds.X - all.X) * k) + 2, Head + Pad + (int)((s.Bounds.Y - all.Y) * k) + 2, (int)(s.Bounds.Width * k) - 4, (int)(s.Bounds.Height * k) - 4));
      ClientSize = new Size(Math.Max(200, (int)(all.Width * k) + Pad * 2), Head + (int)(all.Height * k) + Pad * 2);
    }

    public void ShowUnder(Form owner, Point topRight)
    {
      LayoutMap(); hot = -1;
      Location = new Point(topRight.X - Width, topRight.Y);
      Owner = owner.Owner;
      Show();
      Invalidate();
    }

    int At(Point p) => Array.FindIndex(boxes, b => b.Contains(p));
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
      base.OnMouseDown(e);
      int i = At(e.Location);
      if (e.Button == MouseButtons.Left && i >= 0) { Display.ToggleFullScreen(screens[i]); Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
      TextRenderer.DrawText(g, "Full screen on", Font, new Point(Pad - 2, 8), Color.Gainsboro);
      var on = Display.FullScreens();
      for (int i = 0; i < boxes.Length; i++)
      {
        bool sel = Array.Exists(on, s => s.DeviceName == screens[i].DeviceName);
        var fill = sel ? Color.FromArgb(i == hot ? 235 : 210, 40, 110) : Color.FromArgb(i == hot ? 66 : 44, i == hot ? 66 : 44, i == hot ? 78 : 52);
        using (var b = new SolidBrush(fill)) g.FillRectangle(b, boxes[i]);
        using (var pen = new Pen(sel ? Color.FromArgb(255, 150, 190) : Color.FromArgb(90, 90, 104))) g.DrawRectangle(pen, boxes[i]);
        TextRenderer.DrawText(g, (sel ? "\u2713 " : "") + (i + 1), Font, boxes[i], sel ? Color.White : Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
      }
      using (var pen = new Pen(Color.FromArgb(70, 70, 80))) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
  }
}
