using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Linq; using System.Windows.Forms;
namespace LockOn5 {
  enum Kind { Primary, Secondary, Ghost, Nav, Seg }
  // Paleta i wspólny wygląd kontrolek. Wszystko czyta kolory w chwili rysowania, więc motyw zmienia się bez restartu.
  static class Ui {
    public static bool Dark; public static float K = 1f;
    public static readonly Color Accent = C(0xD22030), Gsm = C(0x2F6FED), Vape = C(0x8B5CF6), Warn = C(0xD97706), Ok = C(0x16A34A), Other = C(0x8A90A0);
    public static Color Bg { get { return Dark ? C(0x15161B) : C(0xF4F5F8); } }
    public static Color Card { get { return Dark ? C(0x1E2027) : C(0xFFFFFF); } }
    public static Color Line { get { return Dark ? C(0x30333E) : C(0xE2E4EB); } }
    public static Color Ink { get { return Dark ? C(0xF1F2F6) : C(0x1A1C23); } }
    public static Color Muted { get { return Dark ? C(0xA0A6B4) : C(0x656B7A); } }
    public static Color Field { get { return Dark ? C(0x282B34) : C(0xF6F7FA); } }
    public static Color Side { get { return Dark ? C(0x0F1014) : C(0x17181D); } }
    public static Color Text(Color c) { return !Dark ? c : c == Gsm ? C(0x7FA8FF) : c == Vape ? C(0xB79CFF) : c == Warn ? C(0xF5B04C) : c == Ok ? C(0x4ADE80) : c == Accent ? C(0xFF6B78) : c; }
    static Color C(int v) { return Color.FromArgb(255, v >> 16 & 255, v >> 8 & 255, v & 255); }
    public static int S(double v) { return (int)Math.Round(v * K); }
    public static Font F(float size, bool bold = false) { return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular); }
    static readonly List<Action> themed = new List<Action>();
    public static void Themed(Action a) { themed.Add(a); a(); }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr wp, IntPtr lp);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr region, uint flags);
    static readonly HashSet<Control> batching = new HashSet<Control>();
    public static void Buffer(Control root) { var p = typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); if (p != null) { p.SetValue(root, true, null); foreach (var c in Host.All(root).Where(c => c is Panel || c is TableLayoutPanel || c is DataGridView)) p.SetValue(c, true, null); } }
    public static void Batch(Control root, Action work) { if (!batching.Add(root)) { work(); return; } bool redraw = root.IsHandleCreated && root.Visible; root.SuspendLayout(); try { if (redraw) SendMessage(root.Handle, 0x000B, IntPtr.Zero, IntPtr.Zero); work(); } finally { root.ResumeLayout(true); batching.Remove(root); if (redraw && !root.IsDisposed && root.IsHandleCreated) { SendMessage(root.Handle, 0x000B, (IntPtr)1, IntPtr.Zero); RedrawWindow(root.Handle, IntPtr.Zero, IntPtr.Zero, 0x0085); } } }
    public static void ApplyTheme(Control root) { Batch(root, () => { foreach (var a in themed.ToArray()) a(); root.Invalidate(true); }); }

    public static GraphicsPath Round(RectangleF r, float d) {
      var p = new GraphicsPath(); d = Math.Max(1, Math.Min(d, Math.Min(r.Width, r.Height)));
      p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static void Fill(Graphics g, RectangleF r, float d, Color fill, Color? line = null) {
      g.SmoothingMode = SmoothingMode.AntiAlias;
      using (var p = Round(r, d)) { using (var b = new SolidBrush(fill)) g.FillPath(b, p); if (line.HasValue) using (var n = new Pen(line.Value)) g.DrawPath(n, p); }
    }
    static Color Mix(Color a, Color b, double t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    public static Color Back(Control c) { c = c.Parent; while (c != null && c.BackColor.A < 255) c = c.Parent; return c == null ? Bg : c.BackColor; }

    // Działa na zwykłym Button, więc przyciski oryginału zachowują swoje zdarzenia, tekst i stan Enabled.
    public static Button Skin(Button b, Kind kind, string icon = null) {
      bool hover = false, down = false;
      b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false; b.AutoSize = false;
      if (kind != Kind.Nav) b.Font = F(9.5f, kind == Kind.Primary || kind == Kind.Seg);
      b.MouseEnter += (s, e) => { hover = true; b.Invalidate(); }; b.MouseLeave += (s, e) => { hover = down = false; b.Invalidate(); };
      b.MouseDown += (s, e) => { down = true; b.Invalidate(); }; b.MouseUp += (s, e) => { down = false; b.Invalidate(); };
      b.Paint += (s, e) => {
        var g = e.Graphics; var r = new RectangleF(.5f, .5f, b.Width - 1.5f, b.Height - 1.5f); g.Clear(Back(b));
        bool active = b.BackColor.ToArgb() == Accent.ToArgb(); Color fill, text; Color? line = null;
        if (kind == Kind.Nav) { fill = active ? Accent : hover ? Color.FromArgb(36, 38, 47) : Side; text = active || hover ? Color.White : Color.FromArgb(176, 180, 192); }
        else if (kind == Kind.Seg) { active = Equals(b.Tag, true); fill = active ? Accent : hover ? Field : Back(b); text = active ? Color.White : Muted; }
        else if (!b.Enabled) { fill = kind == Kind.Ghost ? Back(b) : Field; line = kind == Kind.Ghost ? (Color?)null : Line; text = Mix(Muted, Field, .35); }
        else if (kind == Kind.Primary) { fill = down ? Mix(Accent, Color.Black, .22) : hover ? Mix(Accent, Color.White, .1) : Accent; text = Color.White; }
        else if (kind == Kind.Ghost) { fill = hover ? Field : Back(b); text = Text(Accent); }
        else { fill = down ? Line : hover ? Field : Card; line = Line; text = Ink; }
        if (kind == Kind.Nav && active) { using (var p = Round(r, S(12))) using (var gb = new LinearGradientBrush(new PointF(0, 0), new PointF(b.Width, b.Height), C(0xE63343), C(0xB3172A))) g.FillPath(gb, p); using (var p = Round(new RectangleF(1, 1, b.Width - 3, b.Height / 2f), S(10))) using (var hl = new SolidBrush(Color.FromArgb(22, 255, 255, 255))) g.FillPath(hl, p); } else Fill(g, r, S(kind == Kind.Nav ? 12 : 14), fill, line);
        if (b.Focused && kind != Kind.Nav && b.Enabled) using (var p = Round(new RectangleF(2.5f, 2.5f, b.Width - 6, b.Height - 6), S(11))) using (var n = new Pen(Color.FromArgb(120, text))) g.DrawPath(n, p);
        var tr = new Rectangle(S(8), 0, b.Width - S(16), b.Height); var fl = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix;
        if (icon != null) {
          if (kind == Kind.Nav) { Icon(g, icon, new RectangleF(S(14), b.Height / 2f - S(9), S(18), S(18)), text); tr = new Rectangle(S(44), 0, b.Width - S(50), b.Height); fl = fl & ~TextFormatFlags.HorizontalCenter; }
          else { int w = TextRenderer.MeasureText(b.Text, b.Font).Width; float x = Math.Max(S(10), (b.Width - w - S(22)) / 2f); Icon(g, icon, new RectangleF(x, b.Height / 2f - S(8), S(16), S(16)), text); tr = new Rectangle((int)x + S(20), 0, b.Width - (int)x - S(22), b.Height); fl = fl & ~TextFormatFlags.HorizontalCenter; }
        }
        TextRenderer.DrawText(g, b.Text, b.Font, tr, text, fl);
      };
      return b;
    }
    public static Button Btn(string text, Kind kind, Action click, string icon = null) { var b = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(10), 0) }; Skin(b, kind, icon); b.Click += (s, e) => click(); return b; }

    public static CheckBox Switch(CheckBox c, string sub = null) {
      c.AutoSize = false; c.Dock = DockStyle.Fill; c.Margin = new Padding(0); c.Cursor = Cursors.Hand; c.Font = F(10);
      c.Paint += (s, e) => {
        var g = e.Graphics; g.Clear(Back(c)); float h = S(22), w = S(40), y = (c.Height - h) / 2;
        Fill(g, new RectangleF(1, y, w, h), h, c.Checked ? (c.Enabled ? Accent : Muted) : Dark ? Color.FromArgb(74, 79, 94) : Color.FromArgb(196, 200, 211));
        float d = h - S(6); using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, c.Checked ? w - d - S(2) : S(4), y + S(3), d, d);
        int x = S(54), th = sub == null ? c.Height : c.Height / 2; var fl = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, c.Text, c.Font, new Rectangle(x, 0, c.Width - x, th), Ink, fl | (sub == null ? TextFormatFlags.VerticalCenter : TextFormatFlags.Bottom));
        if (sub != null) using (var f = F(8.5f)) TextRenderer.DrawText(g, sub, f, new Rectangle(x, th, c.Width - x, c.Height - th), Muted, fl | TextFormatFlags.Top);
        if (c.Focused) ControlPaint.DrawFocusRectangle(g, new Rectangle(x - S(4), S(2), c.Width - x, c.Height - S(4)));
      };
      return c;
    }
    // Nagłówek karty: kolorowa ikonka + pogrubiony tytuł
    public static Control Head(string text, string icon, Color color, float size = 12) { var c = new Canvas(); c.Draw = (g, r) => { int s = S(28); Chip(g, new Rectangle(0, (r.Height - s) / 2, s, s), icon, color); using (var f = F(size, true)) TextRenderer.DrawText(g, text, f, new Rectangle(s + S(10), 0, r.Width - s - S(10), r.Height), Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix); }; return c; }
    public static void Chip(Graphics g, Rectangle r, string icon, Color color) { Fill(g, r, S(9), Color.FromArgb(Dark ? 55 : 28, color)); int p = r.Width / 4; Icon(g, icon, new RectangleF(r.X + p, r.Y + p, r.Width - 2 * p, r.Height - 2 * p), Text(color)); }
    public static void Pill(Graphics g, Rectangle r, string text, Color color, Font f) { int w = Math.Min(r.Width, TextRenderer.MeasureText(text, f).Width + S(14)), h = Math.Min(r.Height - S(6), S(22)); var p = new Rectangle(r.X, r.Y + (r.Height - h) / 2, w, h); Fill(g, p, h, Color.FromArgb(Dark ? 60 : 30, color)); TextRenderer.DrawText(g, text, f, p, Text(color), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix); }
    public static Label Lbl(string text, float size, bool bold = false, bool muted = false) { return Style(new Label { Text = text }, size, bold, muted); }
    public static Label Style(Label l, float size, bool bold = false, bool muted = false) {
      l.AutoSize = false; l.Dock = DockStyle.Fill; l.Margin = new Padding(0); l.Padding = new Padding(0); l.TextAlign = ContentAlignment.MiddleLeft; l.Font = F(size, bold); l.UseMnemonic = false; l.AutoEllipsis = true;
      Themed(() => { l.BackColor = Color.Transparent; l.ForeColor = muted ? Muted : Ink; }); return l;
    }
    public static Control Box(TextBox t) {
      t.BorderStyle = BorderStyle.None; t.Font = F(10.5f); t.Dock = DockStyle.None; t.Margin = new Padding(0);
      var p = new Surface { Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(10), 0), Radius = 12, Fills = () => Field, Pad = 0 };
      Action fit = () => { t.SetBounds(S(12), Math.Max(1, (p.Height - t.PreferredHeight) / 2), Math.Max(10, p.Width - S(24)), t.PreferredHeight); if (t.ReadOnly) t.Select(0, 0); };
      p.Controls.Add(t); p.Resize += (s, e) => fit(); t.VisibleChanged += (s, e) => { if (t.ReadOnly && t.Visible) { var v = t.Text; t.Text = ""; t.Text = v; t.Select(0, 0); } }; p.Click += (s, e) => t.Focus(); Themed(() => { t.BackColor = Field; t.ForeColor = Ink; }); fit(); return p;
    }
    public static Control Combo(ComboBox c) {
      c.FlatStyle = FlatStyle.Flat; c.Font = F(10); c.Dock = DockStyle.None; c.Margin = new Padding(0); var p = new Surface { Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(10), 0), Radius = 12, Fills = () => Field, Pad = 0 };
      Action fit = () => c.SetBounds(S(6), Math.Max(1, (p.Height - c.Height) / 2), Math.Max(10, p.Width - S(12)), c.Height); p.Controls.Add(c); p.Resize += (s, e) => fit(); Themed(() => { c.BackColor = Field; c.ForeColor = Ink; }); fit(); return p;
    }
    public static DataGridView Grid(DataGridView g) {
      g.Dock = DockStyle.Fill; g.Margin = new Padding(0); g.BorderStyle = BorderStyle.None; g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal; g.RowHeadersVisible = false; g.EnableHeadersVisualStyles = false;
      g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing; g.ColumnHeadersHeight = S(40); g.RowTemplate.Height = S(34); g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false; g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
      g.DefaultCellStyle.Font = F(9.5f); g.ColumnHeadersDefaultCellStyle.Font = F(9f, true); g.DefaultCellStyle.Padding = g.ColumnHeadersDefaultCellStyle.Padding = new Padding(S(8), 0, S(4), 0);
      Themed(() => {
        g.BackgroundColor = Card; g.GridColor = Line; var h = g.ColumnHeadersDefaultCellStyle; h.BackColor = h.SelectionBackColor = Field; h.ForeColor = h.SelectionForeColor = Muted;
        foreach (var d in new[] { g.DefaultCellStyle, g.RowsDefaultCellStyle, g.AlternatingRowsDefaultCellStyle }) { d.BackColor = Card; d.ForeColor = Ink; d.SelectionBackColor = Dark ? C(0x3A2329) : C(0xFDECEE); d.SelectionForeColor = Ink; }
      });
      var pi = typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (pi != null) pi.SetValue(g, true, null);
      return g;
    }
    public static DataGridView NewGrid(params object[] cols) { // nazwa, waga, nazwa, waga…
      var g = new DataGridView { ReadOnly = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, MultiSelect = false, ScrollBars = ScrollBars.Vertical }; Grid(g);
      for (int i = 0; i < cols.Length; i += 2) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = (string)cols[i], Name = "c" + i / 2, FillWeight = (int)cols[i + 1] }); return g;
    }
    // "100%" | "190" | liczba pikseli przy 96 dpi
    public static TableLayoutPanel Table(string cols, string rows) {
      var t = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(0), BackColor = Color.Transparent };
      foreach (var c in cols.Split(' ')) t.ColumnStyles.Add(c.EndsWith("%") ? new ColumnStyle(SizeType.Percent, float.Parse(c.TrimEnd('%'))) : new ColumnStyle(SizeType.Absolute, S(int.Parse(c))));
      foreach (var r in rows.Split(' ')) t.RowStyles.Add(r.EndsWith("%") ? new RowStyle(SizeType.Percent, float.Parse(r.TrimEnd('%'))) : r == "auto" ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Absolute, S(int.Parse(r))));
      t.ColumnCount = t.ColumnStyles.Count; t.RowCount = t.RowStyles.Count; return t;
    }
    public static T At<T>(this TableLayoutPanel t, T c, int col, int row, int span = 1) where T : Control { if (c.Parent != null) c.Parent.Controls.Remove(c); t.Controls.Add(c, col, row); if (span > 1) t.SetColumnSpan(c, span); return c; }
    public static Control Scroll(TableLayoutPanel t, int height) { var p = new Panel { AutoScroll = true, BackColor = Color.Transparent }; t.Dock = DockStyle.Top; t.Height = S(height); p.Controls.Add(t); return p; }
    public static Surface CardOf(Control inner, int pad = 20) { var s = new Surface { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, S(14)), Pad = pad }; inner.Dock = DockStyle.Fill; s.Controls.Add(inner); return s; }

    public static void Icon(Graphics g, string n, RectangleF r, Color c) {
      g.SmoothingMode = SmoothingMode.AntiAlias; var st = g.Save(); g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 20f, r.Height / 20f);
      using (var p = new Pen(c, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
        Action<float[]> L = a => g.DrawLines(p, Enumerable.Range(0, a.Length / 2).Select(i => new PointF(a[i * 2], a[i * 2 + 1])).ToArray());
        switch (n) {
          case "home": L(new float[] { 2, 9, 10, 2, 18, 9 }); L(new float[] { 4, 8, 4, 18, 16, 18, 16, 8 }); L(new float[] { 8, 18, 8, 12, 12, 12, 12, 18 }); break;
          case "key": g.DrawEllipse(p, 2, 7, 8, 8); L(new float[] { 10, 11, 18, 11, 18, 15 }); L(new float[] { 14.5f, 11, 14.5f, 14 }); break;
          case "bolt": L(new float[] { 11, 2, 4, 11, 10, 11, 9, 18, 16, 8, 10, 8, 11, 2 }); break;
          case "clock": g.DrawEllipse(p, 2, 2, 16, 16); L(new float[] { 10, 6, 10, 10, 13, 12 }); break;
          case "tools": for (int i = 0; i < 4; i++) g.DrawRectangle(p, 2 + i % 2 * 9, 2 + i / 2 * 9, 6.5f, 6.5f); break;
          case "folder": L(new float[] { 2, 16, 2, 4, 8, 4, 10, 6.5f, 18, 6.5f, 18, 16, 2, 16 }); break;
          case "moon": g.DrawArc(p, 3, 2, 15, 15, 60, 240); g.DrawArc(p, 8, 2, 10, 12, 80, 190); break;
          case "sun": g.DrawEllipse(p, 6, 6, 8, 8); for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.DrawLine(p, 10 + 7 * (float)Math.Cos(a), 10 + 7 * (float)Math.Sin(a), 10 + 9 * (float)Math.Cos(a), 10 + 9 * (float)Math.Sin(a)); } break;
          case "refresh": g.DrawArc(p, 3, 3, 14, 14, -20, 290); L(new float[] { 13, 8, 17, 7.5f, 17, 3.5f }); break;
          case "gear": g.DrawEllipse(p, 6.5f, 6.5f, 7, 7); for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.DrawLine(p, 10 + 6.5f * (float)Math.Cos(a), 10 + 6.5f * (float)Math.Sin(a), 10 + 8.8f * (float)Math.Cos(a), 10 + 8.8f * (float)Math.Sin(a)); } break;
          case "list": for (int i = 0; i < 3; i++) { g.DrawLine(p, 7, 5 + i * 5, 17, 5 + i * 5); g.DrawEllipse(p, 2.5f, 4 + i * 5, 2, 2); } break;
          case "move": L(new float[] { 3, 10, 16, 10 }); L(new float[] { 11, 5, 16, 10, 11, 15 }); break;
          case "alert": L(new float[] { 10, 2.5f, 18.5f, 17, 1.5f, 17, 10, 2.5f }); L(new float[] { 10, 8, 10, 11.5f }); L(new float[] { 10, 14.3f, 10, 14.4f }); break;
          case "check": L(new float[] { 4, 10.5f, 8.5f, 15, 16.5f, 5 }); break;
          case "cloud": g.DrawArc(p, 2, 8, 7, 8, 90, 180); g.DrawArc(p, 5, 3, 10, 10, 180, 180); g.DrawArc(p, 11, 8, 7, 8, 270, 180); L(new float[] { 5.5f, 16, 14.5f, 16 }); break;
          case "bell": g.DrawArc(p, 4, 3, 12, 12, 180, 180); L(new float[] { 4, 9, 4, 13, 2.5f, 15, 17.5f, 15, 16, 13, 16, 9 }); L(new float[] { 8.5f, 17.5f, 11.5f, 17.5f }); break;
          case "download": L(new float[] { 10, 3, 10, 13 }); L(new float[] { 6, 9, 10, 13, 14, 9 }); L(new float[] { 3, 17, 17, 17 }); break;
          case "user": g.DrawEllipse(p, 6.5f, 2.5f, 7, 7); g.DrawArc(p, 3, 11, 14, 12, 180, 180); break;
          case "box": L(new float[] { 10, 2, 17, 6, 17, 14, 10, 18, 3, 14, 3, 6, 10, 2 }); L(new float[] { 3, 6, 10, 10, 17, 6 }); L(new float[] { 10, 10, 10, 18 }); break;
          case "sum": L(new float[] { 15, 3, 5, 3, 11, 10, 5, 17, 15, 17 }); break;
          case "file": L(new float[] { 4, 2, 12, 2, 16, 6, 16, 18, 4, 18, 4, 2 }); L(new float[] { 7, 10, 13, 10 }); L(new float[] { 7, 13.5f, 13, 13.5f }); break;
        }
      }
      g.Restore(st);
    }
  }
  static class Brand {
    static Bitmap logo; static Icon icon;
    public static Bitmap Logo { get { return logo ?? (logo = new Bitmap(typeof(Brand).Assembly.GetManifestResourceStream("LockOn5.logo256.png"))); } }
    public static Icon AppIcon { get { if (icon == null) using (var b = new Bitmap(Logo, 32, 32)) icon = Icon.FromHandle(b.GetHicon()); return icon; } }
    // Znak i nazwa: ikona + „LockOn” + „Pilot”
    public static void Draw(Graphics g, Rectangle r, bool dark) {
      g.InterpolationMode = InterpolationMode.HighQualityBicubic; int s = Math.Min(r.Height, Ui.S(44)); g.DrawImage(Logo, r.X, r.Y + (r.Height - s) / 2, s, s);
      using (var a = new Font("Segoe UI", 16, FontStyle.Bold)) using (var b = new Font("Segoe UI", 16, FontStyle.Regular)) {
        int x = r.X + s + Ui.S(10), w1 = TextRenderer.MeasureText(g, "LockOn", a, Size.Empty, TextFormatFlags.NoPadding).Width; var fl = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, "LockOn", a, new Rectangle(x, r.Y, w1 + 2, r.Height), dark ? Color.White : Ui.Ink, fl); TextRenderer.DrawText(g, "Pilot", b, new Rectangle(x + w1 + Ui.S(4), r.Y, r.Width, r.Height), Color.FromArgb(255, 92, 104), fl);
      }
    }
  }
  class Surface : Panel {
    public int Radius = 16; public Func<Color> Fills = () => Ui.Card; int pad;
    public int Pad { get { return pad; } set { pad = value; Padding = new Padding(Ui.S(value)); } }
    public Surface() { DoubleBuffered = true; ResizeRedraw = true; Pad = 20; Ui.Themed(() => { BackColor = Fills(); }); }
    public bool Shadow = true; protected override void OnPaintBackground(PaintEventArgs e) { BackColor = Fills(); var g = e.Graphics; g.Clear(Ui.Back(this)); float d = Shadow ? Ui.S(3) : 0; if (Shadow) { Ui.Fill(g, new RectangleF(1, 2, Width - 2, Height - 2), Ui.S(Radius), Color.FromArgb(Ui.Dark ? 70 : 9, 0, 0, 0)); Ui.Fill(g, new RectangleF(.5f, 1, Width - 1, Height - 1.5f), Ui.S(Radius), Color.FromArgb(Ui.Dark ? 40 : 7, 0, 0, 0)); } Ui.Fill(g, new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f - d), Ui.S(Radius), Fills(), Ui.Line); }
  }
  // Panel, który tylko rysuje (wykresy, paski)
  class Canvas : Panel { public Action<Graphics, Rectangle> Draw; public Canvas() { DoubleBuffered = true; ResizeRedraw = true; Dock = DockStyle.Fill; Margin = new Padding(0); BackColor = Color.Transparent; } protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; if (Draw != null && Width > 10 && Height > 10) Draw(e.Graphics, ClientRectangle); } }
}
