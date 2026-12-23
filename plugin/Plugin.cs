// Retro Visualizer for MusicBee: classic media-player visualizers (pixel spectrum analyzer,
// bars & scopes, feedback "plasma" warps, ambient swirls, kaleidoscopes, morphing 3D lines,
// starfield/tunnel) rendered in software. Can be docked as a panel or opened in a window /
// full screen.
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RetroVis;

namespace MusicBeePlugin
{
  public partial class Plugin
  {
    private MusicBeeApiInterface mbApi;
    private readonly PluginInfo about = new PluginInfo();
    private VisWindow window;
    private Control dockHost;
    private VisTab retroTab, milkTab;   // content of the navigator nodes (shown in the main panel / a tab)

    public PluginInfo Initialise(IntPtr apiInterfacePtr)
    {
      mbApi = new MusicBeeApiInterface();
      mbApi.Initialise(apiInterfacePtr);
      about.PluginInfoVersion = PluginInfoVersion;
      about.Name = "MusicBee Milkdrop Visualiser 3.9";
      about.Description = "MilkDrop 3 and classic Winamp / Windows Media Player style visualisers in tabs, a panel, a Now Playing window or full screen";
      about.Author = "Toasty";
      about.TargetApplication = "Milkdrop Visualiser"; // name shown in the panel layout list
      about.Type = PluginType.PanelView;
      about.VersionMajor = 3;
      about.VersionMinor = 10;
      about.Revision = 0;
      about.MinInterfaceVersion = MinInterfaceVersion;
      about.MinApiRevision = MinApiRevision;
      about.ReceiveNotifications = ReceiveNotificationFlags.PlayerEvents;
      about.ConfigurationPanelHeight = 0;

      string store = mbApi.Setting_GetPersistentStoragePath();
      Settings.IniPath = Path.Combine(store, "MilkdropVisualiser.ini");
      // Carry settings over from the plugin's earlier name.
      string old = Path.Combine(store, "RetroVisualizer.ini");
      try { if (!File.Exists(Settings.IniPath) && File.Exists(old)) File.Copy(old, Settings.IniPath); } catch { }
      Settings.Load();

      Engine.DefaultSpectrum = buf => mbApi.NowPlaying_GetSpectrumData(buf);
      Engine.DefaultIsPlaying = () => mbApi.Player_GetPlayState() == PlayState.Playing;

      TrackInfo.PositionMs = () => mbApi.Player_GetPosition();
      TrackInfo.DurationMs = () => mbApi.NowPlaying_GetDuration();

      mbApi.MB_AddMenuItem("mnuView/Milkdrop Visualiser - Now Playing", "Milkdrop Visualiser: Now Playing window", (s, e) => ToggleWindow());
      return about;
    }

    // Docked panel (Arrange Panels -> Retro Visualizer).
    public int OnDockablePanelCreated(Control panel)
    {
      // Small panel: no album-art card by default, and toggling it isn't remembered.
      var tab = new VisTab(milkDrop: false, showCard: false, rememberCard: false) { Dock = DockStyle.Fill };
      tab.FullscreenToggle += (s, e) => OpenFullscreen(tab);
      tab.PopOut += (s, e) => ToggleWindow();
      panel.Controls.Add(tab);
      dockHost = panel;
      float dpi;
      using (var g = panel.CreateGraphics()) dpi = g.DpiY / 96f;
      return (int)(220 * dpi);
    }

    // Full screen across all monitors, showing what this tab/panel shows. MilkDrop moves into the
    // full-screen window and comes back to the tab when it closes.
    private VisWindow fullscreen;
    private void OpenFullscreen(VisTab from)
    {
      if (fullscreen != null && !fullscreen.IsDisposed) { fullscreen.Close(); return; }
      var w = new VisWindow(nowPlaying: false, milkDrop: from.IsMilkDrop) { CloseOnExitFullscreen = true, Font = mbApi.Setting_GetDefaultFont() };
      var sel = from.RetroSelection();
      if (!from.IsMilkDrop && sel.vis >= 0) w.Tab.Canvas?.Engine.Select(sel.vis, sel.preset, false);
      w.FormClosed += (s, e) => fullscreen = null;
      fullscreen = w;
      w.Show();
      w.SetFullscreen(true);
    }

    private void ToggleWindow()
    {
      if (window != null && !window.IsDisposed) { window.Close(); return; }
      window = new VisWindow(nowPlaying: true);
      window.FormClosed += (s, e) => window = null;
      if (Settings.WindowBounds.Width < 200 && Control.FromHandle(mbApi.MB_GetWindowHandle()) is Form owner)
      {
        // First time: open centred on MusicBee's screen.
        var scr = Screen.FromControl(owner).WorkingArea;
        window.StartPosition = FormStartPosition.Manual;
        window.Location = new Point(scr.Left + (scr.Width - window.Width) / 2, scr.Top + (scr.Height - window.Height) / 2);
      }
      window.Show();
      window.Tab.FocusContent();
    }

    // ---------- navigator nodes: open in the main panel, or right-click > Open in New Tab ----------
    private void AddTreeNodes()
    {
      mbApi.MB_AddTreeNode("Services", "Retro Visualizer", Icons.Bars(), OpenRetroTab, CloseRetroTab);
      mbApi.MB_AddTreeNode("Services", "MilkDrop 3", Icons.Swirl(), OpenMilkTab, CloseMilkTab);
    }

    private void OpenRetroTab(object sender, EventArgs e)
    {
      retroTab = NewTab(milkDrop: false);
      mbApi.MB_AddPanel(retroTab, PluginPanelDock.MainPanel);
    }

    private void CloseRetroTab(object sender, EventArgs e)
    {
      Settings.Save();
      retroTab?.Dispose(); retroTab = null;
    }

    private void OpenMilkTab(object sender, EventArgs e)
    {
      milkTab = NewTab(milkDrop: true);
      mbApi.MB_AddPanel(milkTab, PluginPanelDock.MainPanel);
    }

    private void CloseMilkTab(object sender, EventArgs e)
    {
      milkTab?.Dispose(); milkTab = null;
    }

    // Either node opens the same kind of tab; right-click inside switches between
    // Retro Visualizer and MilkDrop 3.
    private VisTab NewTab(bool milkDrop)
    {
      var tab = new VisTab(milkDrop) { Font = mbApi.Setting_GetDefaultFont() };
      tab.PopOut += (s, a) => ToggleWindow();
      tab.FullscreenToggle += (s, a) => OpenFullscreen(tab);
      return tab;
    }

    private void LoadTrack()
    {
      string artist = (mbApi.NowPlaying_GetFileTag(MetaDataType.Artist) ?? "").Trim();
      string title = (mbApi.NowPlaying_GetFileTag(MetaDataType.TrackTitle) ?? "").Trim();
      string album = (mbApi.NowPlaying_GetFileTag(MetaDataType.Album) ?? "").Trim();
      if (title.Length == 0)
      {
        string url = mbApi.NowPlaying_GetFileUrl() ?? "";
        try { title = Path.GetFileNameWithoutExtension(url); } catch { title = url; }
      }
      Engine.NowPlaying = artist.Length > 0 && title.Length > 0 ? artist + " – " + title : artist + title;
      TrackInfo.Set(title, artist, album);
      LoadArt();
    }

    private void LoadArt()
    {
      Bitmap art = null;
      try { art = TrackInfo.Decode(mbApi.NowPlaying_GetArtwork()); } catch { }
      if (art == null) try { art = TrackInfo.Decode(mbApi.NowPlaying_GetDownloadedArtwork()); } catch { }
      TrackInfo.SetArt(art);
    }

    public bool Configure(IntPtr panelHandle)
    {
      MessageBox.Show(
        "Open it from View > Milkdrop Visualiser - Now Playing, from Services > MilkDrop 3 / Retro Visualizer in the left panel, or add it as a panel via Arrange Panels.\n\n" +
        "Right-click the visualizer for all options.\n\n" +
        "Keys:\n  Left / Right  previous / next preset\n  Up / Down  previous / next visualizer\n" +
        "  Space  random\n  A  toggle auto-cycle\n  N  album art and track info on/off\n  T  show song title\n" +
        "  F  full screen (Esc to leave)\n  Double-click the docked panel  open the Now Playing window",
        "MusicBee Milkdrop Visualiser 3.9");
      return true;
    }

    public void SaveSettings() { Settings.Save(); }

    public void Close(PluginCloseReason reason)
    {
      Settings.Save();
      if (window != null && !window.IsDisposed) window.Close();
      MilkDropHost.StopAll();
    }

    public void Uninstall()
    {
      try { if (Settings.IniPath != null && File.Exists(Settings.IniPath)) File.Delete(Settings.IniPath); } catch { }
    }

    public void ReceiveNotification(string sourceFileUrl, NotificationType type)
    {
      switch (type)
      {
        case NotificationType.PluginStartup:
          AddTreeNodes();
          LoadTrack();
          break;
        case NotificationType.TrackChanged:
          LoadTrack();
          if (type == NotificationType.TrackChanged) Engine.NowPlayingVersion++;
          break;
        case NotificationType.NowPlayingArtworkReady:
          LoadArt();
          break;
        case NotificationType.ShutdownStarted:
          // Release MilkDrop before MusicBee starts destroying its windows (see MilkDropHost).
          MilkDropHost.StopAll();
          break;
      }
    }
  }
}
