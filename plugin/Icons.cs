using System.Drawing;
using System.Drawing.Drawing2D;

namespace MusicBeePlugin
{
  // 16x16 navigator icons, drawn in code so there are no resource files.
  internal static class Icons
  {
    public static Bitmap Bars()
    {
      var b = new Bitmap(16, 16);
      using (var g = Graphics.FromImage(b))
      {
        int[] h = { 6, 11, 8, 14, 10, 5 };
        Color[] c = { Color.FromArgb(40, 190, 60), Color.FromArgb(120, 210, 40), Color.FromArgb(220, 210, 30), Color.FromArgb(240, 140, 20), Color.FromArgb(230, 60, 30), Color.FromArgb(120, 210, 40) };
        for (int i = 0; i < h.Length; i++)
          using (var br = new SolidBrush(c[i])) g.FillRectangle(br, 1 + i * 2 + i / 2, 16 - h[i], 2, h[i]);
      }
      return b;
    }

    public static Bitmap Swirl()
    {
      var b = new Bitmap(16, 16);
      using (var g = Graphics.FromImage(b))
      {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = new GraphicsPath())
        {
          path.AddEllipse(0.5f, 0.5f, 15, 15);
          using (var pg = new PathGradientBrush(path) { CenterColor = Color.FromArgb(255, 255, 240, 140), SurroundColors = new[] { Color.FromArgb(255, 90, 20, 160) } })
            g.FillPath(pg, path);
        }
        using (var p = new Pen(Color.FromArgb(220, 40, 230, 255), 1.4f))
        {
          g.DrawArc(p, 3, 3, 10, 10, 0, 250);
          g.DrawArc(p, 5.5f, 5.5f, 5, 5, 180, 250);
        }
      }
      return b;
    }
  }
}
