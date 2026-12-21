using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RetroVis
{
  // Searchable list of MilkDrop presets (shown in the Presets popup). Selecting a preset (click
  // or arrow keys) shows it. Uses its own list control: the native ListBox handles high-resolution
  // "smooth" wheels badly (sluggish, beeps).
  public sealed class PresetPicker : UserControl
  {
    readonly List<string> all;
    readonly TextBox search = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle };
    readonly SmoothList list = new SmoothList { Dock = DockStyle.Fill };
    readonly Label header = new Label { Dock = DockStyle.Top, Height = 24, TextAlign = ContentAlignment.MiddleLeft, Text = "  MilkDrop presets" };
    readonly Label count = new Label { Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleLeft };
    readonly Action<string> load;
    readonly Timer debounce = new Timer { Interval = 350 };
    string current;
    public event EventHandler CloseRequested;

    public PresetPicker(List<string> files, string current, Action<string> load)
    {
      all = files; this.current = current; this.load = load;
      BackColor = Color.FromArgb(24, 24, 28); ForeColor = Color.Gainsboro;
      list.BackColor = BackColor; list.ForeColor = ForeColor;
      search.BackColor = Color.FromArgb(40, 40, 46); search.ForeColor = Color.White;
      header.ForeColor = Color.White; count.ForeColor = Color.Gray;
      Controls.Add(list); Controls.Add(search); Controls.Add(header); Controls.Add(count);
      search.TextChanged += (s, e) => Fill();
      search.KeyDown += OnKey;
      list.KeyDown += OnKey;
      list.KeyPress += (s, e) =>
      {
        // Typing while the list has focus goes to the search box.
        if (!char.IsControl(e.KeyChar)) { search.Focus(); search.AppendText(e.KeyChar.ToString()); }
        else if (e.KeyChar == '\b' && search.TextLength > 0) { search.Focus(); search.Text = search.Text.Substring(0, search.TextLength - 1); search.SelectionStart = search.TextLength; }
        e.Handled = true;
      };
      // Loading goes through MilkDrop's own list, so wait until the selection settles.
      list.SelectionChanged += (s, e) => { debounce.Stop(); debounce.Start(); };
      debounce.Tick += (s, e) => { debounce.Stop(); LoadSelected(); };
      Fill();
    }

    void OnKey(object sender, KeyEventArgs e)
    {
      switch (e.KeyCode)
      {
        case Keys.Down: list.MoveSelection(1); break;
        case Keys.Up: list.MoveSelection(-1); break;
        case Keys.PageDown: list.MoveSelection(Math.Max(1, list.VisibleRows - 1)); break;
        case Keys.PageUp: list.MoveSelection(-Math.Max(1, list.VisibleRows - 1)); break;
        case Keys.Home when sender == list: list.MoveSelection(-list.Count); break;
        case Keys.End when sender == list: list.MoveSelection(list.Count); break;
        case Keys.Enter: if (list.Selected < 0 && list.Count > 0) list.Select(0, false); debounce.Stop(); LoadSelected(); break;
        case Keys.Escape:
          if (search.TextLength > 0) search.Clear(); else CloseRequested?.Invoke(this, EventArgs.Empty);
          break;
        default: return;
      }
      e.Handled = true; e.SuppressKeyPress = true;
    }

    void Fill()
    {
      string q = search.Text.Trim();
      var paths = new List<string>(); var names = new List<string>(); int sel = -1;
      foreach (var f in all)
      {
        string name = System.IO.Path.GetFileNameWithoutExtension(f);
        if (q.Length > 0 && name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
        if (current != null && string.Equals(f, current, StringComparison.OrdinalIgnoreCase)) sel = paths.Count;
        paths.Add(f); names.Add(name + (f.EndsWith(".milk2", StringComparison.OrdinalIgnoreCase) ? "  (double)" : ""));
      }
      list.SetItems(paths, names, sel);
      count.Text = $"  {paths.Count} of {all.Count}  ·  ↑↓ choose, type to search,\n  Esc closes the list";
    }

    void LoadSelected()
    {
      string p = list.SelectedPath;
      if (p == null || string.Equals(p, current, StringComparison.OrdinalIgnoreCase)) return;
      current = p;
      load(p);
    }

    public void SetCurrent(string path) { if (path != null) current = path; }

    // Highlight and scroll to the preset that is (being) shown, without loading it again.
    public void ShowCurrent(string path)
    {
      if (path == null) return;
      current = path;
      debounce.Stop();
      list.SelectPath(path);
    }
    public void TakeFocus() { if (search.TextLength > 0) search.Focus(); else list.Focus(); }
    protected override void Dispose(bool disposing) { if (disposing) debounce.Dispose(); base.Dispose(disposing); }
  }

  // Owner-drawn virtual list with pixel-smooth scrolling. Accepts any wheel delta (including the
  // small ones smooth-scrolling mice send), animates toward the target offset, and handles every
  // input itself so nothing reaches a default handler that might beep.
  public sealed class SmoothList : Control
  {
    List<string> paths = new List<string>(), names = new List<string>();
    int selected = -1, hot = -1;
    float offset, target;                       // pixels scrolled
    readonly Timer anim = new Timer { Interval = 15 };
    bool dragThumb; int dragY; float dragOffset;
    public event EventHandler SelectionChanged;

    public SmoothList()
    {
      SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
      TabStop = true;
      anim.Tick += (s, e) =>
      {
        float d = target - offset;
        if (Math.Abs(d) < 0.5f) { offset = target; anim.Stop(); } else offset += d * 0.35f;
        Invalidate();
      };
    }

    int RowH => Font.Height + 8;
    public int Count => paths.Count;
    public int Selected => selected;
    public string SelectedPath => selected >= 0 && selected < paths.Count ? paths[selected] : null;
    public int VisibleRows => Math.Max(1, ClientSize.Height / RowH);
    float MaxOffset => Math.Max(0, paths.Count * RowH - ClientSize.Height);

    public void SetItems(List<string> p, List<string> n, int sel)
    {
      paths = p; names = n; selected = sel; hot = -1;
      offset = target = 0;
      if (sel >= 0) EnsureVisible(sel, center: true, instant: true);
      Invalidate();
    }

    public void Select(int i, bool notify = true)
    {
      if (paths.Count == 0) return;
      i = Math.Max(0, Math.Min(paths.Count - 1, i));
      if (i == selected) return;
      selected = i;
      EnsureVisible(i, false, false);
      Invalidate();
      if (notify) SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SelectPath(string path)
    {
      int i = paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
      if (i < 0 || i == selected) return;
      selected = i;
      EnsureVisible(i, false, false);
      Invalidate();
    }

    public void MoveSelection(int d) => Select((selected < 0 ? (d > 0 ? -1 : 0) : selected) + d);

    void EnsureVisible(int i, bool center, bool instant)
    {
      float top = i * RowH, bottom = top + RowH;
      float t = target;
      if (center) t = top - (ClientSize.Height - RowH) / 2f;
      else if (top < t) t = top;
      else if (bottom > t + ClientSize.Height) t = bottom - ClientSize.Height;
      ScrollTo(t, instant);
    }

    void ScrollTo(float t, bool instant)
    {
      target = Math.Max(0, Math.Min(MaxOffset, t));
      if (instant) { offset = target; Invalidate(); } else if (!anim.Enabled) anim.Start();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
      // 120 = one notch = 3 rows; smaller deltas scroll proportionally.
      int lines = SystemInformation.MouseWheelScrollLines; if (lines <= 0) lines = 3;
      ScrollTo(target - e.Delta / 120f * lines * RowH, false);
      if (e is HandledMouseEventArgs h) h.Handled = true;
    }

    protected override void WndProc(ref Message m)
    {
      // Wheel messages are fully handled here; never pass them on.
      if (m.Msg == 0x020A /*WM_MOUSEWHEEL*/)
      {
        int delta = (short)((long)m.WParam >> 16 & 0xFFFF);
        OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 0, 0, delta));
        m.Result = IntPtr.Zero;
        return;
      }
      if (m.Msg == 0x020E /*WM_MOUSEHWHEEL*/) { m.Result = IntPtr.Zero; return; }
      base.WndProc(ref m);
    }

    protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || k == Keys.PageUp || k == Keys.PageDown || k == Keys.Home || k == Keys.End || base.IsInputKey(k);

    Rectangle Thumb()
    {
      int h = ClientSize.Height; float total = paths.Count * RowH;
      if (total <= h) return Rectangle.Empty;
      int th = Math.Max(24, (int)(h * h / total));
      int ty = (int)((h - th) * (offset / Math.Max(1, total - h)));
      return new Rectangle(ClientSize.Width - 7, ty, 5, th);
    }

    int RowAt(int y) { int i = (int)((y + offset) / RowH); return i >= 0 && i < paths.Count ? i : -1; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
      Focus();
      var th = Thumb();
      if (!th.IsEmpty && e.X >= ClientSize.Width - 12)
      {
        if (th.Contains(new Point(th.X, e.Y))) { dragThumb = true; dragY = e.Y; dragOffset = offset; Capture = true; }
        else ScrollTo(target + (e.Y < th.Y ? -1 : 1) * ClientSize.Height, false);
        return;
      }
      int i = RowAt(e.Y); if (i >= 0) Select(i);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
      if (dragThumb)
      {
        float total = paths.Count * RowH, h = ClientSize.Height, th = Thumb().Height;
        ScrollTo(dragOffset + (e.Y - dragY) * (total - h) / Math.Max(1, h - th), true);
        target = offset;
        return;
      }
      int i = RowAt(e.Y); if (i != hot) { hot = i; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e) { dragThumb = false; Capture = false; }
    protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); ScrollTo(target, true); }

    protected override void OnPaint(PaintEventArgs e)
    {
      var g = e.Graphics; g.Clear(BackColor);
      int rh = RowH, first = Math.Max(0, (int)(offset / rh)), w = ClientSize.Width - 10;
      using (var selBrush = new SolidBrush(Color.FromArgb(60, 90, 160)))
      using (var hotBrush = new SolidBrush(Color.FromArgb(40, 40, 50)))
        for (int i = first; i < paths.Count; i++)
        {
          int y = (int)(i * rh - offset);
          if (y > ClientSize.Height) break;
          var r = new Rectangle(0, y, w + 10, rh);
          if (i == selected) g.FillRectangle(selBrush, r); else if (i == hot) g.FillRectangle(hotBrush, r);
          TextRenderer.DrawText(g, names[i], Font, new Rectangle(8, y, w - 8, rh), i == selected ? Color.White : ForeColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
      var th = Thumb();
      if (!th.IsEmpty) using (var b = new SolidBrush(Color.FromArgb(110, 110, 125))) g.FillRectangle(b, th);
      if (Focused && selected < 0 && paths.Count > 0) ControlPaint.DrawFocusRectangle(g, new Rectangle(0, 0, ClientSize.Width, rh));
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }
  }
}
