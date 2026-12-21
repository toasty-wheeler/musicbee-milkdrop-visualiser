using System;
using System.Drawing;
using System.Windows.Forms;

namespace RetroVis
{
  // Holds either the Retro Visualizer canvas or the embedded MilkDrop 3, and switches between
  // them from either one's right-click menu. Used for MusicBee tabs, the docked panel and the
  // Now Playing window.
  public sealed class VisTab : UserControl
  {
    Control current;
    readonly bool showCard, rememberCard;
    bool fullscreenHost;
    IAudioFeed feed;

    public event EventHandler FullscreenToggle;   // double-click / F on the Retro canvas
    public event EventHandler PopOut;             // "Open Now Playing window" in the menu
    public event MouseEventHandler ContentMouseMove;

    public Canvas Canvas => current as Canvas;
    public bool IsMilkDrop => current is MilkDropHost;

    public VisTab(bool milkDrop, bool showCard = true, bool rememberCard = true)
    {
      this.showCard = showCard; this.rememberCard = rememberCard;
      BackColor = Color.Black;
      AutoScroll = false;
      TabStop = false;
      if (milkDrop) ShowMilkDrop(); else ShowRetro(-1, -1);
    }

    public bool IsFullscreenHost
    {
      get => fullscreenHost;
      set { fullscreenHost = value; if (Canvas != null) Canvas.IsFullscreenHost = value; if (bar != null) bar.IsFullscreen = value; }
    }

    // ---------- hover buttons ----------
    OverlayBar bar;
    public bool PointerOnBar => bar != null && bar.PointerInside;

    protected override void OnHandleCreated(EventArgs e)
    {
      base.OnHandleCreated(e);
      if (bar != null) return;
      bar = new OverlayBar(this) { IsFullscreen = fullscreenHost };
      bar.HoldOpen = () => current is MilkDropHost h ? h.PopupOpen : Canvas != null && Canvas.MenuOpen;
      bar.FullscreenClicked += (s, a) => FullscreenToggle?.Invoke(this, EventArgs.Empty);
      bar.PresetsClicked += (s, a) =>
      {
        var p = bar.PresetsAnchor;
        if (current is MilkDropHost md) md.ShowPresetPopup(p);
        else Canvas?.ShowMenuAt(new Point(p.X - 220, p.Y));
      };
    }

    protected override void Dispose(bool disposing)
    {
      if (disposing && bar != null) { bar.Close(); bar.Dispose(); bar = null; }
      base.Dispose(disposing);
    }

    // Visualizer and preset currently shown (Retro only), so a full-screen copy can match it.
    public (int vis, int preset) RetroSelection()
    {
      if (Canvas == null) return (-1, -1);
      var all = Canvas.Engine.All; var cur = Canvas.Engine.Current;
      return (Array.IndexOf(all, cur), cur.Preset);
    }

    public void UseFeed(IAudioFeed f) { feed = f; Canvas?.UseFeed(f); }

    public void ShowRetro(int vis, int preset)
    {
      var canvas = new Canvas
      {
        Dock = DockStyle.Fill,
        RememberCard = rememberCard,
        NowPlayingMode = showCard && (!rememberCard || Settings.ShowCard),
        IsFullscreenHost = fullscreenHost,
      };
      if (feed != null) canvas.UseFeed(feed);
      canvas.MilkDropRequested += (s, e) => BeginInvoke((Action)ShowMilkDrop);
      canvas.PopOut += (s, e) => PopOut?.Invoke(this, EventArgs.Empty);
      canvas.FullscreenToggle += (s, e) => FullscreenToggle?.Invoke(this, EventArgs.Empty);
      canvas.MouseMove += (s, e) => ContentMouseMove?.Invoke(this, e);
      if (vis >= 0) canvas.Engine.Select(vis, preset);
      Replace(canvas);
      if (Visible) canvas.Focus();
    }

    public void ShowMilkDrop()
    {
      var host = new MilkDropHost { Dock = DockStyle.Fill, Font = Font };
      host.RetroRequested = (v, p) => BeginInvoke((Action)(() => ShowRetro(v, p)));
      host.FullscreenRequested = () => FullscreenToggle?.Invoke(this, EventArgs.Empty);
      host.MouseMove += (s, e) => ContentMouseMove?.Invoke(this, e);
      Replace(host);
    }

    public void FocusContent() { current?.Focus(); }

    void Replace(Control c)
    {
      var old = current;
      current = c;
      Controls.Add(c);
      if (old != null) { Controls.Remove(old); old.Dispose(); }
    }
  }
}
