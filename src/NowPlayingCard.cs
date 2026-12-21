using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace RetroVis
{
  // Current track, filled in by the host (MusicBee plugin or the preview harness).
  public static class TrackInfo
  {
    public static readonly object Lock = new object();
    public static string Title = "", Artist = "", Album = "";
    public static Bitmap Art;              // owned here; only touched under Lock
    public static int Version;
    public static Func<int> PositionMs, DurationMs;

    public static void Set(string title, string artist, string album)
    {
      lock (Lock) { Title = title ?? ""; Artist = artist ?? ""; Album = album ?? ""; Version++; }
    }

    public static void SetArt(Bitmap art)
    {
      lock (Lock) { Art?.Dispose(); Art = art; Version++; }
    }

    // MusicBee hands artwork back as base64 image data (or sometimes a file path).
    public static Bitmap Decode(string data)
    {
      if (string.IsNullOrEmpty(data)) return null;
      try
      {
        byte[] bytes = data.Length < 400 && File.Exists(data) ? File.ReadAllBytes(data) : Convert.FromBase64String(data);
        using (var ms = new MemoryStream(bytes))
        using (var img = Image.FromStream(ms))
          return new Bitmap(img); // copy so the stream can close
      }
      catch { return null; }
    }

    static int Safe(Func<int> f) { try { return f?.Invoke() ?? 0; } catch { return 0; } }
    public static int Position => Safe(PositionMs);
    public static int Duration => Safe(DurationMs);
  }

  // Album art + title/artist/album + progress, drawn as a translucent card over the visualizer.
  // Rebuilt only when something visible changes (track, size, the clock's second, the bar's pixel).
  public sealed class NowPlayingCard : IDisposable
  {
    public Bitmap Image;   // 32bpp premultiplied ARGB
    public int X, Y;
    Bitmap baked;          // art + text, rebuilt only per track / size
    float barX, barY, barH, timeY, timeSize; int barW;
    int bVer = -1, bW, bH, bSec = -1, bBar = -1, bakedVer = -1, bakedW, bakedH;

    public bool Update(int cw, int ch)
    {
      int pos = TrackInfo.Position, dur = TrackInfo.Duration;
      int S = (int)Math.Min(ch * 0.46f, cw * 0.3f);
      if (S < 40) { if (Image != null) { Image.Dispose(); Image = null; return true; } return false; }
      float pad = S * 0.08f;
      int textW = (int)Math.Min(cw * 0.52f, S * 2.3f);
      int w = (int)(S + pad * 3 + textW), h = (int)(S + pad * 2);
      int barW = textW;
      int bar = dur > 0 ? (int)((long)barW * Math.Min(pos, dur) / dur) : -1;
      int sec = pos / 1000;
      int ver; lock (TrackInfo.Lock) ver = TrackInfo.Version;
      if (Image != null && ver == bVer && cw == bW && ch == bH && sec == bSec && bar == bBar) return false;
      bVer = ver; bW = cw; bH = ch; bSec = sec; bBar = bar;

      X = (cw - w) / 2; Y = (ch - h) / 2;
      if (baked == null || ver != bakedVer || cw != bakedW || ch != bakedH)
      {
        Bake(w, h, S, pad, textW, dur > 0);
        bakedVer = ver; bakedW = cw; bakedH = ch;
      }
      if (Image == null || Image.Width != w || Image.Height != h)
      {
        Image?.Dispose();
        Image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
      }
      using (var g = Graphics.FromImage(Image))
      {
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImageUnscaled(baked, 0, 0);
        g.CompositingMode = CompositingMode.SourceOver;
        if (dur > 0)
        {
          g.SmoothingMode = SmoothingMode.AntiAlias;
          g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
          g.FillRectangle(Brushes.White, barX, barY, Math.Max(0, bar), barH);
          g.FillEllipse(Brushes.White, barX + bar - barH, barY - barH * 0.5f, barH * 2, barH * 2);
          using (var fTime = new Font("Segoe UI", timeSize, GraphicsUnit.Pixel))
          using (var dim = new SolidBrush(Color.FromArgb(200, 220, 220, 230)))
          {
            g.DrawString(Clock(pos), fTime, dim, barX, timeY);
            string right = Clock(dur);
            var rs = g.MeasureString(right, fTime);
            g.DrawString(right, fTime, dim, barX + barW - rs.Width, timeY);
          }
        }
      }
      return true;
    }

    void Bake(int w, int h, int S, float pad, int textW, bool hasBar)
    {
      if (baked == null || baked.Width != w || baked.Height != h)
      {
        baked?.Dispose();
        baked = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
      }
      using (var g = Graphics.FromImage(baked))
      {
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using (var path = Rounded(new RectangleF(0, 0, w - 1, h - 1), pad))
        using (var bg = new SolidBrush(Color.FromArgb(175, 0, 0, 0)))
        using (var edge = new Pen(Color.FromArgb(40, 255, 255, 255)))
        { g.FillPath(bg, path); g.DrawPath(edge, path); }

        var artRect = new RectangleF(pad, pad, S, S);
        for (int i = 4; i >= 1; i--)
          using (var sh = new SolidBrush(Color.FromArgb(28, 0, 0, 0)))
            g.FillRectangle(sh, artRect.X + i * 1.5f, artRect.Y + i * 2f, S, S);
        lock (TrackInfo.Lock)
        {
          if (TrackInfo.Art != null) g.DrawImage(TrackInfo.Art, artRect);
          else Placeholder(g, artRect);
        }
        using (var border = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawRectangle(border, artRect.X, artRect.Y, S, S);

        string title, artist, album;
        lock (TrackInfo.Lock) { title = TrackInfo.Title; artist = TrackInfo.Artist; album = TrackInfo.Album; }
        if (title.Length == 0 && artist.Length == 0) title = "Nothing playing";

        float tx = pad * 2 + S, ty = pad + S * 0.04f;
        var fmt = new StringFormat(StringFormatFlags.LineLimit) { Trimming = StringTrimming.EllipsisCharacter };
        using (var fTitle = new Font("Segoe UI Semibold", Math.Max(14f, S * 0.135f), GraphicsUnit.Pixel))
        using (var fArtist = new Font("Segoe UI", Math.Max(12f, S * 0.095f), GraphicsUnit.Pixel))
        using (var fAlbum = new Font("Segoe UI", Math.Max(11f, S * 0.078f), FontStyle.Italic, GraphicsUnit.Pixel))
        using (var dim = new SolidBrush(Color.FromArgb(200, 220, 220, 230)))
        using (var dimmer = new SolidBrush(Color.FromArgb(160, 200, 200, 215)))
        {
          float lineT = fTitle.GetHeight(g);
          var tr = new RectangleF(tx, ty, textW, lineT * 2.05f);
          var used = g.MeasureString(title, fTitle, new SizeF(textW, tr.Height), fmt);
          g.DrawString(title, fTitle, Brushes.White, tr, fmt);
          ty += Math.Max(lineT, used.Height) + S * 0.03f;
          if (artist.Length > 0)
          {
            g.DrawString(artist, fArtist, dim, new RectangleF(tx, ty, textW, fArtist.GetHeight(g) * 1.1f), fmt);
            ty += fArtist.GetHeight(g) * 1.1f;
          }
          if (album.Length > 0)
            g.DrawString(album, fAlbum, dimmer, new RectangleF(tx, ty, textW, fAlbum.GetHeight(g) * 1.1f), fmt);

          timeSize = Math.Max(10.5f, S * 0.065f);
          float timeH;
          using (var fTime = new Font("Segoe UI", timeSize, GraphicsUnit.Pixel)) timeH = fTime.GetHeight(g);
          barH = Math.Max(3f, S * 0.022f); barX = tx; barW = textW;
          barY = pad + S - timeH - barH - S * 0.03f;
          timeY = barY + barH + S * 0.02f;
          if (hasBar)
            using (var track = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
              g.FillRectangle(track, barX, barY, barW, barH);
        }
      }
    }

    static string Clock(int ms)
    {
      int s = Math.Max(0, ms / 1000);
      return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    static void Placeholder(Graphics g, RectangleF r)
    {
      using (var lg = new LinearGradientBrush(r, Color.FromArgb(255, 40, 44, 70), Color.FromArgb(255, 15, 15, 25), 45f))
        g.FillRectangle(lg, r);
      using (var f = new Font("Segoe UI Symbol", r.Height * 0.45f, GraphicsUnit.Pixel))
      using (var b = new SolidBrush(Color.FromArgb(90, 255, 255, 255)))
      {
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("♫", f, b, r, sf);
      }
    }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
      var p = new GraphicsPath(); float d = rad * 2;
      p.AddArc(r.X, r.Y, d, d, 180, 90);
      p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
      p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
      p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
      p.CloseFigure();
      return p;
    }

    public void Dispose() { Image?.Dispose(); Image = null; baked?.Dispose(); baked = null; bakedVer = -1; }
  }
}
