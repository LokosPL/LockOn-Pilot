using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Globalization; using System.IO; using System.Linq; using System.Net.Http; using System.Net.NetworkInformation; using System.Reflection; using System.Runtime.InteropServices; using System.Threading.Tasks; using System.Windows.Forms; using GsmVapePortable; using Microsoft.Win32; using Timer = System.Windows.Forms.Timer;
namespace LockOn5 {
  class Shell {
    public readonly Host H; public readonly Settings Cfg = Settings.Load(); readonly MainWindow w; readonly Control pages; readonly List<Control> views; readonly List<Button> nav; readonly TelefactoryPage telefactory;
    readonly Label title = Ui.Lbl("", 22, true), subtitle = Ui.Lbl("", 10, false, true), session = Ui.Lbl("", 10, false, true), watchInfo = Ui.Lbl("", 9, false, true), updateInfo = Ui.Lbl("", 9.5f, false, true);
    readonly Canvas split = new Canvas(), sessionBar = new Canvas(); readonly Timer fast = new Timer { Interval = 1000 }, auto = new Timer { Interval = 20000 };
    Workbook shown; Dictionary<string, Sale> byAddress = new Dictionary<string, Sale>(); int retries; DateTime nextRetry = DateTime.MaxValue; bool working; static readonly int[] Order = { 0, 2, 1, 4 }, MenuOrder = { 0, 2, 4, 1 }; readonly Dictionary<string, long> sizes = new Dictionary<string, long>();
    static readonly string[,] Titles = { { "Arkusze pod kontrolą", "Automatyczny odbiór, podział i kopia gotowa do importu" }, { "Ustawienia", "Konto Google, raporty, powiadomienia i program w jednym miejscu" }, { "Historia", "Zapisane kopie i dziennik działania" }, { "Ustawienia", "Konto Google, raporty, powiadomienia i program w jednym miejscu" }, { "Rozliczenia Telefactory", "Import zestawień, wspólne zmiany i prowizje od telefonów" } };
    static readonly string[] Names = { "Pulpit", "Ustawienia", "Historia", "", "Telefactory" }, Icons = { "home", "gear", "clock", "gear", "list" };

    public Shell(MainWindow window) {
      w = window; H = new Host(w); Ui.Dark = Cfg.Dark; w.PerformAutoScale(); w.AutoScaleMode = AutoScaleMode.None; using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.K = g.DpiX / 96f;
      w.SuspendLayout(); pages = H.F<Control>("pages"); views = H.F<List<Control>>("pageViews"); nav = H.F<List<Button>>("navigation");
      Control openFolder = H.Find("Otwórz folder na Pulpicie"), saveFilter = H.Find("Zapisz filtr"), openFile = H.Find("Otwórz wybrany plik"), testNote = H.Find("Test powiadomienia"), old = w.Controls[0]; var logo = Host.All(w).OfType<PictureBox>().First();
      telefactory = new TelefactoryPage(); var jump = new Panel { BackColor = Color.Transparent }; var fresh = new Control[] { Dashboard(), SettingsPage((Button)saveFilter, (Button)testNote), History((Button)openFile), jump, telefactory }; OneChannel((Button)testNote);
      pages.Parent.Controls.Remove(pages); pages.Controls.Clear(); views.Clear(); nav.Clear();
      foreach (var v in fresh) { v.Dock = DockStyle.Fill; v.Visible = false; pages.Controls.Add(v); views.Add(v); }
      // Oryginał otwiera stronę 1 (Google) i 3 (automatyzacja). Obie prowadzą teraz do Ustawień.
      fresh[1].VisibleChanged += (s, e) => { if (fresh[1].Visible && !selfNav) Section(0); }; jump.VisibleChanged += (s, e) => { if (jump.Visible && w.IsHandleCreated) w.BeginInvoke((Action)(() => { Go(1); Section(1); })); };
      w.Controls.Remove(old); // stary układ zostaje w pamięci, bo oryginalny kod nadal ustawia jego wiersze
      var root = Ui.Table("224 100%", "100%"); root.At(Side(logo), 0, 0);
      var main = Ui.Table("100%", "84 auto 100% 34"); main.Padding = new Padding(Ui.S(28), Ui.S(18), Ui.S(28), Ui.S(8));
      var head = Ui.Table("100% 250 190", "46 32"); head.At(title, 0, 0); head.At(subtitle, 0, 1);
      var badge = head.At(H.F<Label>("badge"), 1, 0); badge.AutoSize = false; badge.Dock = DockStyle.Fill; badge.Margin = new Padding(0, Ui.S(8), Ui.S(12), Ui.S(4)); badge.Font = Ui.F(8.5f, true); badge.Paint += Badge;
      openFolder.Dock = DockStyle.Fill; openFolder.Margin = new Padding(0, Ui.S(4), 0, 0); Ui.Skin((Button)openFolder, Kind.Secondary, "folder"); openFolder.Text = "Otwórz folder"; head.At(openFolder, 2, 0);
      main.At(head, 0, 0); main.At(Banner(), 0, 1); pages.Dock = DockStyle.Fill; pages.Margin = new Padding(0); main.At(pages, 0, 2); main.At(Ui.Style(H.F<Label>("status"), 9.5f, false, true), 0, 3); root.At(main, 1, 0);
      Ui.Themed(() => { w.BackColor = root.BackColor = main.BackColor = pages.BackColor = Ui.Bg; }); w.Controls.Add(root);
      var area = Screen.PrimaryScreen.WorkingArea; w.MinimumSize = new Size(Math.Min(Ui.S(1120), area.Width), Math.Min(Ui.S(720), area.Height)); w.Size = new Size(Math.Min(Ui.S(1340), area.Width), Math.Min(Ui.S(880), area.Height)); w.StartPosition = FormStartPosition.CenterScreen; w.Text = "LockOn Pilot — Arkusze GSM / VAPE"; w.Icon = Brand.AppIcon; var tray = H.F<NotifyIcon>("tray"); tray.Icon = Brand.AppIcon; tray.Text = "LockOn Pilot"; w.KeyPreview = true;
      w.KeyDown += (s, e) => { if (e.Control && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D4) { Go(Order[e.KeyCode - Keys.D1]); e.Handled = true; } };
      Ui.Buffer(w); w.ResumeLayout(true); Go(0);
      w.FormClosing += (s, e) => { if (telefactory.IsBusy) { e.Cancel = true; return; } if (!e.Cancel && telefactory.HasPending && MessageBox.Show(w, "Rozliczenia Telefactory mają niezapisane zmiany. Zakończyć bez zapisu?", "LockOn Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { e.Cancel = true; return; } if (!e.Cancel || e.CloseReason != CloseReason.UserClosing || w.Visible) return; reminded = DateTime.UtcNow; if (Cfg.XExits) w.BeginInvoke((Action)Exit); };
      if (Cfg.LastVersion != Updater.Current.ToString()) { if (Cfg.LastVersion != "") { H.Log("Zaktualizowano program do wersji " + Updater.Current + "."); var notes = Notes(Cfg.NewNotes); var once = new Timer { Interval = 4000 }; once.Tick += (s2, e2) => { once.Stop(); once.Dispose(); Popup.Open("Wersja " + Updater.Current, notes == "" ? "Program został zaktualizowany." : notes, 0, null, ShowMain, null, "ZAKTUALIZOWANO", "Otwórz program"); }; once.Start(); } Cfg.NewNotes = ""; Cfg.LastVersion = Updater.Current.ToString(); Cfg.UpdateTried = ""; Cfg.UpdateTries = 0; Cfg.Save(); }
      fast.Tick += (s, e) => Refresh(); fast.Start(); auto.Tick += async (s, e) => { await Guard(Automate); if (Cfg.AutoUpdate && DateTime.UtcNow >= nextUpdate) await Update(false); }; auto.Start(); Refresh();
      NetworkChange.NetworkAvailabilityChanged += (s, e) => { if (e.IsAvailable) Soon(); }; SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Resume) Soon(); };
    }
    void Exit() { typeof(MainWindow).GetField("exitRequested", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(w, true); w.Close(); if (!w.IsDisposed) typeof(MainWindow).GetField("exitRequested", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(w, false); }
    // ---------- Aktualizacje ----------
    DateTime nextUpdate = DateTime.UtcNow.AddSeconds(20); static string Notes(string body) { return string.Join(" ", (body ?? "").Split('\n').Select(x => x.Trim().TrimStart('-', '*', '#', ' ')).Where(x => x != "" && x.IndexOf("[pilne]", StringComparison.OrdinalIgnoreCase) < 0).Take(3)); } bool updating; public Updater Upd = new Updater(); public Action<string, bool> RunSetup = Updater.Run; public Func<bool> IsInstalled = () => Updater.Installed;
    bool Quiet { get { return !telefactory.HasPending && !telefactory.Editing && H.Idle && !working && !H.F<bool>("dirty") && (!Popup.IsOpen || Popup.OnlyUpdate) && Application.OpenForms.Cast<Form>().All(f => !f.Visible || f == w || f is Popup) && (!w.Visible || w.WindowState == FormWindowState.Minimized); } }
    public async Task Update(bool manual) {
      if (updating) return; if (telefactory.HasPending || telefactory.Editing) { if (manual) updateInfo.Text = "Zapisz albo wyczyść rozliczenia Telefactory przed aktualizacją."; return; } updating = true; nextUpdate = DateTime.UtcNow.AddHours(3);
      try {
        if (manual) updateInfo.Text = "Sprawdzam…"; var rel = await Upd.Latest(); if (rel == null) { updateInfo.Text = "Nie opublikowano jeszcze żadnej aktualizacji."; return; }
        if (rel.Version <= Updater.Current) { updateInfo.Text = "Masz najnowszą wersję: " + Updater.Current + "."; return; }
        if (!IsInstalled()) { updateInfo.Text = "Jest wersja " + rel.Version + ". Aktualizacje działają po instalacji z LockOn-Pilot-Setup.exe."; return; }
        if (!manual && Cfg.UpdateTried == rel.Version.ToString() && Cfg.UpdateTries >= 2) { updateInfo.Text = "Wersja " + rel.Version + " nie zainstalowała się automatycznie. Kliknij „Sprawdź aktualizacje”."; return; }
        updateInfo.Text = "Pobieram wersję " + rel.Version + "…"; var setup = await Upd.Download(rel); if (telefactory.HasPending || telefactory.Editing) { updateInfo.Text = "Zapisz albo wyczyść rozliczenia Telefactory przed aktualizacją."; return; }
        if (manual) { if (!H.Idle || H.F<bool>("dirty")) { updateInfo.Text = "Najpierw zapisz otwarte zmiany."; return; } if (MessageBox.Show(w, "Wersja " + rel.Version + " jest gotowa. Program zamknie się na chwilę i uruchomi ponownie. Zainstalować teraz?", "LockOn Pilot", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { updateInfo.Text = "Wersja " + rel.Version + " czeka na instalację."; return; } }
        else if (!Quiet && !(rel.Urgent && H.Idle && !H.F<bool>("dirty") && IdleSeconds() > 600)) {
          updateInfo.Text = "Wersja " + rel.Version + " zainstaluje się, gdy schowasz program."; nextUpdate = DateTime.UtcNow.AddSeconds(30);
          if (Cfg.UpdateAsked != rel.Version.ToString() && !Popup.IsOpen && H.Idle) { Cfg.UpdateAsked = rel.Version.ToString(); Cfg.Save(); var n = Notes(rel.Notes); Popup.Open("Wersja " + rel.Version + " jest gotowa", (n == "" ? "" : n + " ") + "Zainstaluje się sama po schowaniu programu.", 0, null, async () => await Update(true), null, "AKTUALIZACJA", "Zainstaluj teraz"); }
          return; }
        if (Cfg.UpdateTried != rel.Version.ToString()) { Cfg.UpdateTried = rel.Version.ToString(); Cfg.UpdateTries = 0; } Cfg.UpdateTries++; Cfg.NewNotes = rel.Notes ?? ""; Cfg.Save(); Popup.CloseUpdate(); RunSetup(setup, manual || w.Visible); Exit();
      } catch (Exception x) { updateInfo.Text = "Nie udało się sprawdzić aktualizacji: " + x.Message; if (!(x is HttpRequestException) && !(x is TaskCanceledException)) H.Log("Aktualizacja: " + x.Message); nextUpdate = DateTime.UtcNow.AddMinutes(30); } finally { updating = false; }
    }
    void Soon() { if (Cfg.Retry) { retries = 0; nextRetry = DateTime.UtcNow.AddSeconds(15); } }
    public void Go(int i) { Ui.Batch(w, () => { selfNav = true; try {
        if (i == 4) {
          H.Call("Navigate", 0);
          foreach(var v in views) v.Visible=ReferenceEquals(v,telefactory);
          foreach(var b in nav) b.BackColor=ReferenceEquals(b,nav[4])?Ui.Accent:Ui.Side;
          telefactory.BringToFront(); if(w.Visible&&!telefactory.Visible)throw new InvalidOperationException("Nie udało się otworzyć zakładki Telefactory.");
        } else { telefactory.Visible=false; H.Call("Navigate", i); nav[4].BackColor=Ui.Side; }
      } finally { selfNav = false; } Titled(); }); }
    void Titled() { int i = views.FindIndex(v => IsOn(v)); if (i < 0) return; var caption = i == 4 ? "LockOn Pilot — Rozliczenia Telefactory" : "LockOn Pilot — Arkusze GSM / VAPE"; if(w.Text!=caption)w.Text=caption; if (title.Text != Titles[i, 0]) { title.Text = Titles[i, 0]; subtitle.Text = Titles[i, 1]; foreach (var b in nav) b.Invalidate(); } }
    bool IsOn(Control v) { return nav[views.IndexOf(v)].BackColor.ToArgb() == Ui.Accent.ToArgb(); }

    Control Side(PictureBox logo) {
      var side = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) }; Ui.Themed(() => side.BackColor = Ui.Side); var t = Ui.Table("100%", "96 28 46 46 46 46 100% 46 56"); t.Padding = new Padding(Ui.S(14), Ui.S(14), Ui.S(14), Ui.S(12)); side.Controls.Add(t);
      var mark = new Canvas { Margin = new Padding(Ui.S(8), Ui.S(10), 0, Ui.S(14)) }; mark.Draw = (g, r) => Brand.Draw(g, r, true); t.At(mark, 0, 0);
      var cap = new Label { Text = "ARKUSZE GSM + VAPE", Dock = DockStyle.Fill, Font = Ui.F(8, true), ForeColor = Color.FromArgb(139, 143, 156), TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(Ui.S(10), 0, 0, 0) }; t.At(cap, 0, 1);
      var made = new Button[5];
      for (int i = 0; i < 5; i++) { int n = i; made[i] = new Button { Text = Names[i], Font = Ui.F(10.5f), Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, Ui.S(5)), BackColor = Color.FromArgb(28, 29, 35) }; Ui.Skin(made[i], Kind.Nav, Icons[i]); made[i].Click += (s, e) => Go(n); if (i != 3) { made[i].TabIndex = Array.IndexOf(MenuOrder, i); t.At(made[i], 0, 2 + Array.IndexOf(MenuOrder, i)); } nav.Add(made[i]); }
      Button th = null; th = new Button { Text = Cfg.Dark ? "Jasny motyw" : "Ciemny motyw", Font = Ui.F(9.5f), Dock = DockStyle.Fill, Margin = new Padding(0) }; themeBtn = th; th.Click += (s, e) => ToggleTheme(); Ui.Skin(th, Kind.Nav, "moon"); t.At(th, 0, 7);
      sideStatus = new Canvas { Margin = new Padding(0, Ui.S(6), 0, 0) }; sideStatus.Draw = (g, r) => { bool on = H.Google.Connected && !H.Google.NeedsLogin; Ui.Fill(g, new RectangleF(0, 0, r.Width - 1, r.Height - 1), Ui.S(12), Color.FromArgb(26, 27, 33), Color.FromArgb(44, 46, 56)); using (var b = new SolidBrush(on ? Ui.Ok : Ui.Warn)) g.FillEllipse(b, Ui.S(12), Ui.S(13), Ui.S(8), Ui.S(8));
        using (var f = Ui.F(9, true)) TextRenderer.DrawText(g, on ? "Google połączone" : "Google niepołączone", f, new Point(Ui.S(26), Ui.S(8)), Color.FromArgb(226, 228, 235)); using (var f = Ui.F(8.5f)) TextRenderer.DrawText(g, "LockOn Pilot " + Updater.Current, f, new Point(Ui.S(26), Ui.S(27)), Color.FromArgb(139, 143, 156)); }; t.At(sideStatus, 0, 8); return side;
    }
    Button themeBtn; CheckBox darkSwitch; Canvas sideStatus;
    void ToggleTheme() { Cfg.Dark = Ui.Dark = !Ui.Dark; Cfg.Save(); themeBtn.Text = Ui.Dark ? "Jasny motyw" : "Ciemny motyw"; if (darkSwitch != null && darkSwitch.Checked != Ui.Dark) darkSwitch.Checked = Ui.Dark; Ui.ApplyTheme(w); int i = views.FindIndex(IsOn); if (i >= 0 && i != 3) Go(i); }
    Control Banner() {
      var p = H.F<Panel>("tasksBanner"); p.Parent = null; var text = H.F<Label>("tasksText"); var open = H.F<Button>("tasksOpen"); p.Controls.Clear(); p.AutoSize = false; p.Dock = DockStyle.Fill; p.MinimumSize = new Size(0, Ui.S(66)); p.Height = Ui.S(66); p.Margin = new Padding(0, 0, 0, Ui.S(12)); p.Padding = new Padding(Ui.S(16), Ui.S(10), Ui.S(14), Ui.S(10));
      var t = Ui.Table("100% 240", "100%"); text.AutoSize = false; text.Dock = DockStyle.Fill; text.Font = Ui.F(10, true); text.TextAlign = ContentAlignment.MiddleLeft; t.At(text, 0, 0); open.Dock = DockStyle.Fill; open.Margin = new Padding(0, Ui.S(3), 0, Ui.S(3)); Ui.Skin(open, Kind.Primary); t.At(open, 1, 0); p.Controls.Add(t);
      p.Padding = new Padding(Ui.S(58), Ui.S(10), Ui.S(14), Ui.S(10)); t.BackColor = Color.Transparent; typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(p, true, null);
      p.Paint += (s, e) => { var g = e.Graphics; g.Clear(Ui.Bg); Ui.Fill(g, new RectangleF(.5f, .5f, p.Width - 1.5f, p.Height - 1.5f), Ui.S(14), Ui.Dark ? Color.FromArgb(58, 35, 41) : Color.FromArgb(255, 238, 240), Color.FromArgb(Ui.Dark ? 90 : 60, Ui.Accent)); Ui.Chip(g, new Rectangle(Ui.S(16), (p.Height - Ui.S(30)) / 2, Ui.S(30), Ui.S(30)), "alert", Ui.Accent); };
      Ui.Themed(() => { p.BackColor = Ui.Bg; text.BackColor = Color.Transparent; text.ForeColor = Ui.Text(Ui.Accent); }); return p;
    }
    void Badge(object s, PaintEventArgs e) {
      var l = (Label)s; var g = e.Graphics; bool ok = l.Text.EndsWith("POŁĄCZONE") && !l.Text.Contains("NIEPO"); var c = ok ? Ui.Ok : Ui.Warn; g.Clear(Ui.Back(l)); Ui.Fill(g, new RectangleF(.5f, .5f, l.Width - 1.5f, l.Height - 1.5f), l.Height, Ui.Card, Ui.Line);
      using (var b = new SolidBrush(c)) g.FillEllipse(b, Ui.S(13), l.Height / 2f - Ui.S(4), Ui.S(8), Ui.S(8)); TextRenderer.DrawText(g, ok ? "Google połączone" : l.Text.Contains("NIEAKTYWNE") ? "Google nieaktywne" : "Google: zaloguj się", l.Font, new Rectangle(Ui.S(28), 0, l.Width - Ui.S(34), l.Height), Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    // ---------- Pulpit ----------
    Control Dashboard() {
      var t = Ui.Table("100%", "142 116 52 100%");
      var src = Ui.Table("100% 190 190", "24 42 100%"); src.At(Ui.Style(H.F<Label>("sourceTitle"), 8.5f, true, true), 0, 0); src.At(Ui.Box(H.F<TextBox>("input")), 0, 1);
      var choose = H.F<Button>("choose"); choose.Dock = DockStyle.Fill; choose.Margin = new Padding(0, 0, Ui.S(10), 0); Ui.Skin(choose, Kind.Secondary, "file"); src.At(choose, 1, 1);
      var save = H.F<Button>("save"); save.Dock = DockStyle.Fill; save.Margin = new Padding(0); Ui.Skin(save, Kind.Primary); src.At(save, 2, 1);
      var foot = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Color.Transparent }; var tip = Ui.Lbl("Możesz też przeciągnąć plik .xlsx na to okno.", 9, false, true); tip.Dock = DockStyle.Fill;
      var per = H.F<FlowLayoutPanel>("reportPeriodPanel"); per.Parent = null; per.Dock = DockStyle.Left; per.Width = Ui.S(420); per.WrapContents = false; per.AutoSize = false; per.Margin = new Padding(0); per.Padding = new Padding(0); foreach (Control c in per.Controls.Cast<Control>().ToList()) { if (c is Label) { c.Margin = new Padding(0, Ui.S(8), Ui.S(8), 0); Ui.Themed(() => c.ForeColor = Ui.Muted); continue; } int at = per.Controls.GetChildIndex(c); var box = new Surface { Radius = 10, Fills = () => Ui.Field, Pad = 0, Shadow = false, Size = new Size(Ui.S(c is ComboBox ? 150 : 96), Ui.S(30)), Margin = new Padding(0, Ui.S(2), Ui.S(10), 0) }; per.Controls.Remove(c); var x = c; if (x is ComboBox) ((ComboBox)x).FlatStyle = FlatStyle.Flat; if (x is NumericUpDown) ((NumericUpDown)x).BorderStyle = BorderStyle.None; x.Font = Ui.F(10); box.Controls.Add(x); box.Resize += (s, e) => x.SetBounds(Ui.S(6), Math.Max(0, (box.Height - x.Height) / 2), box.Width - Ui.S(12), x.Height); Ui.Themed(() => { x.BackColor = Ui.Field; x.ForeColor = Ui.Ink; }); per.Controls.Add(box); per.Controls.SetChildIndex(box, at); box.Width++; box.Width--; } Ui.Themed(() => per.BackColor = Ui.Card);
      foot.Controls.Add(tip); foot.Controls.Add(per); per.BringToFront(); src.At(foot, 0, 2, 3); t.At(Ui.CardOf(src, 16), 0, 0);
      var m = Ui.Table("18% 18% 18% 46%", "100%"); Metric(m, 0, "Pozycje w raporcie", "metricTotal", null); Metric(m, 1, "Do przeniesienia", "metricMove", null); Metric(m, 2, "Do sprawdzenia", "metricReview", Ui.Warn);
      split.Draw = DrawSplit; var sc = Ui.CardOf(split, 14); m.At(sc, 3, 0); t.At(m, 0, 1);
      var bar = Ui.Table("190 100% 190", "40 100%"); bar.At(Ui.Combo(H.F<ComboBox>("filter")), 0, 0); bar.At(Ui.Box(H.F<TextBox>("search")), 1, 0); Hint(H.F<TextBox>("search"), "Szukaj po opisie lub komórce"); var ss = H.F<Button>("showSaved"); ss.Dock = DockStyle.Fill; ss.Margin = new Padding(0); Ui.Skin(ss, Kind.Secondary); bar.At(ss, 2, 0); t.At(bar, 0, 2);
      var grid = Ui.Grid(H.F<DataGridView>("grid")); grid.Columns["Amount"].HeaderText = "Kwota (D/I)"; grid.Columns["Amount"].Width = Ui.S(120); grid.Columns["Source"].Width = Ui.S(120); grid.Columns["Category"].Width = Ui.S(165); ((DataGridViewComboBoxColumn)grid.Columns["Category"]).FlatStyle = FlatStyle.Flat; ((DataGridViewComboBoxColumn)grid.Columns["Category"]).DisplayStyleForCurrentCellOnly = true;
      foreach (DataGridViewColumn c in grid.Columns) c.DefaultCellStyle.Alignment = c.Name == "Amount" ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
      var k2 = new DataGridViewTextBoxColumn { Name = "Amount2", HeaderText = "Kwota (E/J)", ReadOnly = true, Width = Ui.S(120) }; k2.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; grid.Columns.Add(k2); var ord = new[] { "Source", "Description", "Amount", "Amount2", "Category", "Action" }; for (int i = 0; i < ord.Length * 2; i++) grid.Columns[ord[i % ord.Length]].DisplayIndex = i % ord.Length;
      grid.CellFormatting += (s, e) => {
        if (e.RowIndex < 0) return; var n = grid.Columns[e.ColumnIndex].Name; e.CellStyle.BackColor = Ui.Card; e.CellStyle.ForeColor = Ui.Ink;
        if (n == "Amount2") { Sale sale; e.Value = byAddress.TryGetValue(Convert.ToString(grid.Rows[e.RowIndex].Cells["Source"].Value), out sale) && sale.SecondAmount != null ? sale.SecondAmount.Value.ToString("N2", Money.Pl) : "—"; e.FormattingApplied = true; }
        if (n == "Category") { var v = Convert.ToString(e.Value); e.CellStyle.ForeColor = Ui.Text(v == "GSM" ? Ui.Gsm : v == "VAPE" ? Ui.Vape : v == "Inne" ? Ui.Other : Ui.Warn); e.CellStyle.Font = bold; } if (n == "Source" || n == "Action") e.CellStyle.ForeColor = Ui.Muted;
      };
      grid.CellPainting += (s, e) => {
        if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].Name != "Category" || grid.CurrentCell != null && grid.CurrentCell.RowIndex == e.RowIndex && grid.CurrentCell.ColumnIndex == e.ColumnIndex) return;
        var v = Convert.ToString(e.FormattedValue); e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0); if (v != "") Ui.Pill(e.Graphics, new Rectangle(e.CellBounds.X + Ui.S(8), e.CellBounds.Y, e.CellBounds.Width - Ui.S(12), e.CellBounds.Height), v, v == "GSM" ? Ui.Gsm : v == "VAPE" ? Ui.Vape : v == "Inne" ? Ui.Other : Ui.Warn, bold); e.Handled = true;
      };
      grid.Paint += (s, e) => { if (grid.Rows.Count > 0) return; var g = e.Graphics; int top = grid.ColumnHeadersHeight, cy = top + (grid.Height - top) / 2; int sz = Ui.S(44); Ui.Chip(g, new Rectangle((grid.Width - sz) / 2, cy - sz - Ui.S(6), sz, sz), H.Book == null ? "file" : "check", H.Book == null ? Ui.Other : Ui.Ok);
        using (var f = Ui.F(11, true)) TextRenderer.DrawText(g, H.Book == null ? "Czekam na raport" : "Brak pozycji w tym widoku", f, new Rectangle(0, cy + Ui.S(4), grid.Width, Ui.S(24)), Ui.Ink, TextFormatFlags.HorizontalCenter);
        using (var f = Ui.F(9.5f)) TextRenderer.DrawText(g, H.Book == null ? "Program pobierze go sam albo przeciągnij plik .xlsx na to okno." : "Zmień filtr powyżej, aby zobaczyć inne pozycje.", f, new Rectangle(0, cy + Ui.S(30), grid.Width, Ui.S(20)), Ui.Muted, TextFormatFlags.HorizontalCenter); };
      t.At(Ui.CardOf(grid, 3), 0, 3); return t;
    }
    readonly Font bold = Ui.F(9.5f, true);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr wp, string lp);
    public static void Hint(TextBox t, string text) { Action set = () => { try { SendMessage(t.Handle, 0x1501, (IntPtr)1, text); } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { } }; if (t.IsHandleCreated) set(); t.HandleCreated += (s, e) => set(); }
    void Metric(TableLayoutPanel m, int col, string name, string field, Color? c) { var t = Ui.Table("100%", "30 100%"); var ic = col == 0 ? "list" : col == 1 ? "move" : "alert"; var cc = col == 0 ? Ui.Gsm : col == 1 ? Ui.Vape : Ui.Warn; var hd = new Canvas(); hd.Draw = (g, r) => { int s = Ui.S(26); Ui.Chip(g, new Rectangle(0, 0, s, s), ic, cc); using (var f = Ui.F(9)) TextRenderer.DrawText(g, name, f, new Rectangle(s + Ui.S(8), 0, r.Width - s, s), Ui.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis); }; t.At(hd, 0, 0); var v = H.F<Label>(field); Ui.Style(v, 22, true); if (c.HasValue) Ui.Themed(() => v.ForeColor = Ui.Text(c.Value)); t.At(v, 0, 1); var card = Ui.CardOf(t, 12); card.Margin = new Padding(0, 0, Ui.S(12), Ui.S(14)); m.At(card, col, 0); }
    void DrawSplit(Graphics g, Rectangle r) {
      var f = Ui.F(9); var fb = Ui.F(9, true); TextRenderer.DrawText(g, "Wartość sprzedaży w raporcie", f, new Point(0, 0), Ui.Muted); var tot = Totals.Of(shown == null ? null : shown.Sales); decimal all = tot.Gsm + tot.Vape;
      TextRenderer.DrawText(g, all == 0 ? "—" : Money.Zl(all), fb, new Rectangle(r.Width - Ui.S(160), 0, Ui.S(160), Ui.S(20)), Ui.Ink, TextFormatFlags.Right); float y = Ui.S(30), h = Ui.S(14); Ui.Fill(g, new RectangleF(0, y, r.Width - 1, h), h, Ui.Field);
      if (all > 0) { float gw = (float)(tot.Gsm / all) * (r.Width - 1); if (gw > 2) Ui.Fill(g, new RectangleF(0, y, Math.Max(h, gw - 2), h), h, Ui.Gsm); if (r.Width - gw > 4) Ui.Fill(g, new RectangleF(gw + 1, y, Math.Max(4, r.Width - gw - 3), h), h, Ui.Vape); }
      int ly = Ui.S(54); Dot(g, 0, ly, Ui.Gsm, "GSM  " + (all == 0 ? "—" : Money.Zl(tot.Gsm)), f); Dot(g, r.Width / 2, ly, Ui.Vape, "VAPE  " + (all == 0 ? "—" : Money.Zl(tot.Vape)), f); f.Dispose(); fb.Dispose();
    }
    public static void Dot(Graphics g, int x, int y, Color c, string t, Font f) { using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y + Ui.S(4), Ui.S(9), Ui.S(9)); TextRenderer.DrawText(g, t, f, new Point(x + Ui.S(14), y), Ui.Ink); }

    // ---------- Ustawienia ----------
    readonly List<Button> segs = new List<Button>(); readonly List<Control> secs = new List<Control>(); bool selfNav;
    public void Section(int k) { Ui.Batch(w, () => { for (int i = 0; i < segs.Count; i++) { bool on = i == k; if (!Equals(segs[i].Tag, on)) { segs[i].Tag = on; segs[i].Invalidate(); } if (secs[i].Visible != on) secs[i].Visible = on; } }); }
    Control SettingsPage(Button saveFilter, Button testNote) {
      var t = Ui.Table("100%", "50 100%"); var bar = Ui.Table("150 120 150 120 100%", "40"); var body = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Color.Transparent };
      string[] n = { "Konto Google", "Raporty", "Powiadomienia", "Program" }; Control[] p = { SecGoogle(), SecReports(saveFilter), SecNotes(testNote), SecProgram() };
      for (int i = 0; i < n.Length; i++) { int k = i; var b = Ui.Btn(n[i], Kind.Seg, () => Section(k)); b.Margin = new Padding(0, 0, Ui.S(6), Ui.S(6)); bar.At(b, i, 0); segs.Add(b); p[i].Dock = DockStyle.Fill; p[i].Visible = false; body.Controls.Add(p[i]); secs.Add(p[i]); }
      t.At(bar, 0, 0); t.At(body, 0, 1); Section(0); return t;
    }
    Control SecGoogle() {
      var t = Ui.Table("100%", "336 176"); var c = Ui.Table("100% 190", "32 44 46 46 14 24 12 24 44");
      c.At(Ui.Head("Połączenie z Google", "user", Ui.Gsm), 0, 0, 2); c.At(Ui.Style(H.F<Label>("connectionText"), 10, false, true), 0, 1, 2);
      var con = H.F<Button>("connect"); con.Dock = DockStyle.Fill; con.Margin = new Padding(0, Ui.S(2), Ui.S(10), Ui.S(2)); Ui.Skin(con, Kind.Primary); c.At(con, 0, 2); var dis = H.F<Button>("disconnect"); dis.Dock = DockStyle.Fill; dis.Margin = new Padding(0, Ui.S(2), 0, Ui.S(2)); Ui.Skin(dis, Kind.Secondary); c.At(dis, 1, 2); con.Click += (s, e) => { wasOut = true; Cfg.LoggedOutByUser = false; Cfg.Save(); }; dis.Click += (s, e) => { wasOut = true; Cfg.LoggedOutByUser = true; Cfg.LoginMark = ""; Cfg.LoginUtc = ""; Cfg.Save(); };
      var config=Ui.Btn("Wczytaj konfigurację Google (JSON)", Kind.Secondary, ImportGoogleConfig, "file"); c.At(config,0,3);
      c.At(Ui.Lbl("Firmowy plik klienta Desktop",9,false,true),1,3);
      c.At(session, 0, 5, 2); sessionBar.Draw = (g, r) => { var d = Session.DaysLeft(Cfg, DateTime.UtcNow); float h = Ui.S(7); Ui.Fill(g, new RectangleF(0, 1, r.Width - 1, h), h, Ui.Field); if (d != null && H.Google.Connected) Ui.Fill(g, new RectangleF(0, 1, Math.Max(h, (float)(d.Value / Session.TestDays) * (r.Width - 1)), h), h, d < 1.5 ? Ui.Warn : Ui.Ok); }; c.At(sessionBar, 0, 6, 2);
      c.At(Toggle("Odnawiaj logowanie automatycznie", "Gdy sesja się kończy, program sam otworzy stronę Google. Zostaje wybór konta i zgoda.", () => Cfg.AutoLogin, v => Cfg.AutoLogin = v), 0, 7, 2); t.At(Ui.CardOf(c), 0, 0);
      var p = Ui.Table("100% 270", "30 44 50"); p.At(Ui.Head("Logowanie na stałe", "key", Ui.Warn), 0, 0, 2); p.At(Ui.Lbl("W trybie testowym Google kończy sesję po 7 dniach. Kliknij „Publish app” na stronie projektu Google, a potem odłącz i połącz konto ponownie. To jednorazowa zmiana.", 9.5f, false, true), 0, 1, 2);
      p.At(Toggle("Projekt Google jest w trybie testowym", "Wyłącz po opublikowaniu projektu i ponownym połączeniu.", () => Cfg.TestingProject, v => Cfg.TestingProject = v), 0, 2); var pub = Ui.Btn("Otwórz ustawienia projektu", Kind.Secondary, () => Open("https://console.cloud.google.com/auth/audience")); pub.Margin = new Padding(0, Ui.S(5), 0, Ui.S(5)); p.At(pub, 1, 2); t.At(Ui.CardOf(p), 0, 1); return Ui.Scroll(t, 526);
    }
    void ImportGoogleConfig() {
      if(!H.Idle){MessageBox.Show(w,"Poczekaj na zakończenie bieżącej operacji.","LockOn Pilot");return;}
      if(H.Google.Connected){MessageBox.Show(w,"Najpierw odłącz dotychczasowe konto Google.","LockOn Pilot");return;}
      using(var d=new OpenFileDialog{Title="Wybierz firmową konfigurację klienta OAuth Google",Filter="Konfiguracja JSON (*.json)|*.json",CheckFileExists=true}){
        if(d.ShowDialog(w)!=DialogResult.OK)return;
        try{
          H.Google.ImportClient(d.FileName);
          H.Call("UpdateConnection");
          Cfg.LoggedOutByUser=false;Cfg.Save();
          MessageBox.Show(w,"Konfiguracja została zapisana lokalnie. Kliknij Połącz z Google.","LockOn Pilot",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }catch(Exception){MessageBox.Show(w,"Nie udało się wczytać konfiguracji. Wybierz poprawny plik JSON klienta OAuth typu aplikacja komputerowa.","LockOn Pilot",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
      }
    }
    Control SecReports(Button saveFilter) {
      var t = Ui.Table("100%", "180 240 206");
      var f = Ui.Table("50% 50% 150", "30 24 40 100%"); f.At(Ui.Head("Jakich arkuszy szukamy?", "file", Ui.Gsm), 0, 0, 3); f.At(Ui.Lbl("Właściciel (e-mail)", 9, false, true), 0, 1); f.At(Ui.Lbl("Miejscowość w tytule", 9, false, true), 1, 1); f.At(Ui.Box(H.F<TextBox>("ownerBox")), 0, 2); f.At(Ui.Box(H.F<TextBox>("placeBox")), 1, 2); saveFilter.Dock = DockStyle.Fill; saveFilter.Margin = new Padding(0); Ui.Skin(saveFilter, Kind.Secondary); f.At(saveFilter, 2, 2);
      var h1 = Ui.Lbl("Nazwa arkusza musi zawierać: Sprzedaż + miejscowość + miesiąc + rok.", 9, false, true); h1.TextAlign = ContentAlignment.TopLeft; h1.Padding = new Padding(0, Ui.S(10), 0, 0); f.At(h1, 0, 3, 3); t.At(Ui.CardOf(f), 0, 0);
      var a = Ui.Table("50% 50%", "32 44 44 12 40 100%"); a.At(Ui.Head("Pobieranie z Dysku Google", "cloud", Ui.Vape), 0, 0, 2);
      a.At(Ui.Switch(H.F<CheckBox>("autoGoogle")), 0, 1); a.At(Ui.Switch(H.F<CheckBox>("remember")), 1, 1); a.At(Toggle("Ponawiaj po braku internetu", "Co 1–5 minut i po wybudzeniu komputera", () => Cfg.Retry, v => Cfg.Retry = v), 0, 2);
      var row = Ui.Table("190 100%", "100%"); var chk = H.F<Button>("checkNow"); chk.Dock = DockStyle.Fill; chk.Margin = new Padding(0, 0, Ui.S(12), 0); Ui.Skin(chk, Kind.Primary, "refresh"); row.At(chk, 0, 0); row.At(Ui.Style(H.F<Label>("lastCheck"), 9.5f, false, true), 1, 0); a.At(row, 0, 4, 2); t.At(Ui.CardOf(a), 0, 1);
      var w2 = Ui.Table("100% 150", "32 50 12 40 100%"); w2.At(Ui.Head("Folder obserwowany", "folder", Ui.Warn), 0, 0, 2); w2.At(Toggle("Podziel raport, gdy tylko pojawi się w folderze", "Działa też bez Google: wystarczy pobrać raport. Pozostałe pliki są pomijane.", () => Cfg.Watch, v => { Cfg.Watch = v; if (v) Cfg.WatchSince = DateTime.UtcNow.ToString("o"); }), 0, 1, 2);
      var path = new TextBox { ReadOnly = true, Text = Cfg.WatchFolder }; w2.At(Ui.Box(path), 0, 3); var ch = Ui.Btn("Zmień folder", Kind.Secondary, () => { using (var d = new FolderBrowserDialog { SelectedPath = Cfg.WatchFolder, Description = "Wybierz folder, do którego trafiają raporty" }) if (d.ShowDialog(w) == DialogResult.OK) { Cfg.WatchFolder = path.Text = d.SelectedPath; Cfg.WatchSince = DateTime.UtcNow.ToString("o"); Cfg.Save(); } }); ch.Margin = new Padding(0); w2.At(ch, 1, 3); w2.At(watchInfo, 0, 4, 2); t.At(Ui.CardOf(w2), 0, 2); return Ui.Scroll(t, 626);
    }
    Control SecNotes(Button testNote) {
      var t = Ui.Table("100%", "232"); var x = Ui.Table("50% 50%", "32 52 52 12 40 100%"); x.At(Ui.Head("Powiadomienia", "bell", Ui.Accent), 0, 0, 2);
      popupSwitch = x.At(Toggle("Okno „Sprawdź raport”", "W rogu ekranu, zostaje do zamknięcia. Zastępuje dymki Windows.", () => Cfg.Popup, v => Cfg.Popup = v), 0, 1); x.At(Ui.Switch(H.F<CheckBox>("notifications")), 1, 1);
      x.At(Toggle("Otwieraj gotowy plik", "Po podziale raportu z folderu", () => Cfg.OpenAfter, v => Cfg.OpenAfter = v), 0, 2);
      var row = Ui.Table("210 210 100%", "100%"); row.At(Ui.Btn("Zobacz przykład okna", Kind.Secondary, () => Popup.Open("grudzień 2026", "To tylko przykład. Pozycje w raporcie: 70, wszystkie rozpoznane.", 0, null, ShowMain, () => { })), 0, 0); testNote.Dock = DockStyle.Fill; testNote.Margin = new Padding(0, 0, Ui.S(10), 0); Ui.Skin(testNote, Kind.Secondary); row.At(testNote, 1, 0); x.At(row, 0, 4, 2); t.At(Ui.CardOf(x), 0, 0); return Ui.Scroll(t, 232);
    }
    Control SecProgram() {
      var t = Ui.Table("100%", "200 196"); var a = Ui.Table("50% 50%", "32 52 52 100%"); a.At(Ui.Head("Działanie programu", "gear", Ui.Other), 0, 0, 2);
      a.At(Ui.Switch(H.F<CheckBox>("startup")), 0, 1); a.At(Toggle("Przycisk X zamyka program całkowicie", "Wyłączone: X chowa go przy zegarze i dalej pilnuje raportów", () => Cfg.XExits, v => Cfg.XExits = v), 1, 1);
      a.At(Toggle("Kopie zapasowe", "Dokumenty / LockOn kopie", () => Cfg.Backup, v => Cfg.Backup = v), 0, 2); darkSwitch = a.At(Toggle("Ciemny motyw", "Można też przełączyć na dole menu", () => Cfg.Dark, v => { if (v != Ui.Dark) ToggleTheme(); }), 1, 2); t.At(Ui.CardOf(a), 0, 0);
      var u = Ui.Table("50% 50%", "32 52 12 40 100%"); u.At(Ui.Head("Aktualizacje", "download", Ui.Ok), 0, 0, 2); u.At(Toggle("Aktualizuj automatycznie", "Po cichu, gdy okno jest schowane", () => Cfg.AutoUpdate, v => { Cfg.AutoUpdate = v; nextUpdate = DateTime.UtcNow.AddSeconds(5); }), 0, 1);
      var src = Ui.Lbl("Stworzona przez Bartłomiej Motłoch - Nowogard Sklep\nZainstalowana wersja: " + Updater.Current, 9.5f, false, true); u.At(src, 1, 1);
      var ur = Ui.Table("190 100%", "100%"); ur.At(Ui.Btn("Sprawdź aktualizacje", Kind.Primary, async () => await Update(true), "refresh"), 0, 0); ur.At(updateInfo, 1, 0); u.At(ur, 0, 3, 2); t.At(Ui.CardOf(u), 0, 1); return Ui.Scroll(t, 396);
    }
    CheckBox Toggle(string text, string sub, Func<bool> get, Action<bool> set) { var c = new CheckBox { Text = text, Checked = get() }; Ui.Switch(c, sub); c.CheckedChanged += (s, e) => { set(c.Checked); Cfg.Save(); Refresh(); }; return c; }
    static void Open(string what) { try { Process.Start(what); } catch (Exception x) { MessageBox.Show("Nie udało się otworzyć:\n" + what + "\n\n" + x.Message, "LockOn Pilot"); } }

    // ---------- Historia ----------
    Control History(Button open) {
      var t = Ui.Table("100%", "58% 42%"); var a = Ui.Table("100% 200", "38 100%"); a.At(Ui.Head("Zapisane kopie", "file", Ui.Gsm), 0, 0); open.Dock = DockStyle.Fill; open.Margin = new Padding(0, 0, 0, Ui.S(4)); Ui.Skin(open, Kind.Secondary); a.At(open, 1, 0);
      var l = H.F<ListView>("history"); l.Dock = DockStyle.Fill; l.BorderStyle = BorderStyle.None; l.Font = Ui.F(10); l.FullRowSelect = true; l.Margin = new Padding(0, Ui.S(8), 0, 0); l.OwnerDraw = true; l.GridLines = false; l.SmallImageList = new ImageList { ImageSize = new Size(1, Ui.S(30)) };
      l.DrawColumnHeader += (s, e) => { using (var b = new SolidBrush(Ui.Field)) e.Graphics.FillRectangle(b, e.Bounds); using (var f = Ui.F(9, true)) TextRenderer.DrawText(e.Graphics, e.Header.Text, f, Rectangle.Inflate(e.Bounds, -Ui.S(6), 0), Ui.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left); };
      l.DrawItem += (s, e) => { }; l.DrawSubItem += (s, e) => { using (var b = new SolidBrush(e.Item.Selected ? (Ui.Dark ? Color.FromArgb(58, 35, 41) : Color.FromArgb(253, 236, 238)) : Ui.Card)) e.Graphics.FillRectangle(b, e.Bounds); TextRenderer.DrawText(e.Graphics, e.SubItem.Text, l.Font, Rectangle.Inflate(e.Bounds, -Ui.S(6), 0), Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left); };
      Action fit = () => { if (l.Columns.Count == 3) { int wd = l.ClientSize.Width - Ui.S(4); l.Columns[0].Width = wd * 22 / 100; l.Columns[1].Width = wd * 18 / 100; l.Columns[2].Width = wd * 60 / 100; } }; l.Resize += (s, e) => fit(); Ui.Themed(() => { l.BackColor = Ui.Card; l.ForeColor = Ui.Ink; }); a.At(l, 0, 1, 2); t.At(Ui.CardOf(a), 0, 0);
      var b2 = Ui.Table("100%", "32 100%"); b2.At(Ui.Head("Dziennik działania", "list", Ui.Other), 0, 0); var log = H.F<TextBox>("log"); log.Dock = DockStyle.Fill; log.BorderStyle = BorderStyle.None; log.Margin = new Padding(0); log.Font = new Font("Consolas", 9.5f); Ui.Themed(() => { log.BackColor = Ui.Card; log.ForeColor = Ui.Muted; }); b2.At(log, 0, 1); t.At(Ui.CardOf(b2), 0, 1); return t;
    }

    // ---------- Praca w tle ----------
    void Refresh() {
      Announce(); Remind(); TellErrors(); Titled(); if (sideStatus != null) sideStatus.Invalidate(); if (!ReferenceEquals(shown, H.Book)) { shown = H.Book; byAddress = new Dictionary<string, Sale>(); if (shown != null) foreach (var s in shown.Sales) byAddress[s.Address] = s; H.F<DataGridView>("grid").Invalidate(); } split.Invalidate();
      if(!H.Google.HasClient) H.F<Label>("connectionText").Text = "Google jest opcjonalny. Wczytaj firmowy plik konfiguracji klienta Desktop, a następnie połącz konto.";
      var d = Session.DaysLeft(Cfg, DateTime.UtcNow); bool on = H.Google.Connected && !H.Google.NeedsLogin; session.Text = !on ? "Konto nie jest połączone." : !Cfg.TestingProject ? "Sesja bez limitu 7 dni. Odświeża się sama." : d == null ? "Połączono w starszej wersji. Licznik 7 dni ruszy po następnym logowaniu." : d.Value <= 0 ? "Minęło 7 dni od logowania. Google może w każdej chwili poprosić o ponowne." : "Sesja testowa: zostało około " + Days(d.Value) + ". Połączenie odświeża się samo.";
      sessionBar.Invalidate(); watchInfo.Text = !Cfg.Watch ? "Obserwowanie wyłączone." : !Directory.Exists(Cfg.WatchFolder) ? "Ten folder nie istnieje. Wybierz inny." : "Szukam plików .xlsx ze słowem „Sprzedaż”, miejscowością „" + H.Prefs.GooglePlace + "”, miesiącem i rokiem w nazwie.";
    }
    void ShowMain() { H.Call("ShowMain"); w.Activate(); }
    void Tell(string title, string text) { if (Cfg.Popup) Popup.Open(title.Replace("LockOn — ", ""), text, 1, null, ShowMain, null, "INFORMACJA", "Otwórz program"); else H.Notify(title, text); }
    // Jeden kanał powiadomień: okno programu albo dymki Windows, nigdy oba.
    CheckBox popupSwitch, windowsSwitch; string lastTold = ""; DateTime reminded = DateTime.MinValue; readonly DateTime started = DateTime.UtcNow;
    void OneChannel(Button test) {
      windowsSwitch = H.F<CheckBox>("notifications"); lastTold = H.F<string>("lastError") ?? ""; if (Cfg.Popup && windowsSwitch.Checked) windowsSwitch.Checked = false; test.Visible = !Cfg.Popup;
      popupSwitch.CheckedChanged += (s, e) => { if (popupSwitch.Checked) windowsSwitch.Checked = false; test.Visible = !Cfg.Popup; }; windowsSwitch.CheckedChanged += (s, e) => { if (windowsSwitch.Checked) popupSwitch.Checked = false; };
      var old = H.F<AttentionWindow>("attention"); old.VisibleChanged += (s, e) => { if (Cfg.Popup && old.Visible) old.BeginInvoke((Action)(() => { old.Hide(); })); };
    }
    // Przypomnienie o niedokończonym raporcie: zamiast starego okna, po uruchomieniu i potem co 4 godziny. Gdy okno programu jest używane, wystarcza czerwony pasek.
    void Remind() {
      if (!Cfg.Popup || !H.Idle || Popup.IsOpen || (DateTime.UtcNow - reminded).TotalHours < 4 || (DateTime.UtcNow - started).TotalSeconds < 5 || H.F<bool>("dirty") || w.Visible && w.WindowState != FormWindowState.Minimized && Form.ActiveForm == w) return; int n = ReportWorkflow.ReviewCount(H.Prefs); if (n == 0) return; reminded = DateTime.UtcNow;
      Popup.Open("Pozycje do uzupełnienia: " + n, "Rozpoznana część raportu jest już zapisana.", n, null, async () => { ShowMain(); await Guard(() => (Task)H.Call("ShowReviewQueue")); }, null, "PRZYPOMNIENIE", "Uzupełnij");
    }
    // Błędy, o których oryginał informował dymkiem Windows
    void TellErrors() { var now = H.F<string>("lastError") ?? ""; if (now == lastTold) return; lastTold = now; if (H.Google.NeedsLogin && Session.ShouldRenew(Cfg, H.Google.Connected, true, DateTime.UtcNow)) return; /* o logowaniu powie RenewLogin */ if (Cfg.Popup && now != "") Tell("LockOn — Sprawdź program", now); }
    static string Count(int n) { return "Pozycje w raporcie: " + n; }
    // Raporty pobrane z Dysku zapisuje oryginał. Tu tylko zauważamy nowy wynik i pokazujemy okno, raz na każdą wersję arkusza.
    static string JobKey(ReportJob j) { return j.Year + "-" + j.Month + "|" + j.SourceId + "|" + j.ProcessedModified; }
    void Announce() {
      if (!H.Idle) return; var jobs = H.Prefs.ReportJobs.Values.Where(j => !string.IsNullOrEmpty(j.ProcessedModified) && !string.IsNullOrEmpty(j.OutputPath)).ToList();
      var fresh = jobs.Where(j => !Cfg.PopupSeen.Contains(JobKey(j))).ToList(); bool first = !Cfg.PopupReady; if (fresh.Count == 0 && !first) return;
      Cfg.PopupReady = true; foreach (var j in fresh) Cfg.PopupSeen.Add(JobKey(j)); while (Cfg.PopupSeen.Count > 300) Cfg.PopupSeen.RemoveAt(0); Cfg.Save(); if (first || fresh.Count == 0) return;
      var job = fresh.OrderBy(j => j.Period().Order).Last(); if (!File.Exists(job.OutputPath)) return; var also = fresh.Count > 1 ? " Nowe raporty razem: " + fresh.Count + "." : "";
      reminded = DateTime.UtcNow; ShowPopup(job.Period(), job.OutputPath, job.ReviewCount, also, async () => { ShowMain(); if (job.ReviewCount > 0) await Guard(() => (Task)H.Call("ShowReviewQueue")); else Open(job.OutputPath); });
    }
    async void ShowPopup(ReportPeriod period, string file, int review, string also, Action check) {
      if (!Cfg.Popup) return; List<Sale> sales = null; var rules = new Dictionary<string, string>(H.Prefs.Rules); try { sales = await Task.Run(() => Engine.Load(file, rules).Sales); } catch (Exception) { }
      var text = (sales == null ? "Raport został podzielony." : Count(sales.Count) + ".") + (review > 0 ? " Do sprawdzenia: " + review + "." : " Wszystkie rozpoznane.") + also; 
      Popup.Open(period.Title, text, review, Totals.Of(sales), check, () => H.Call("Reveal", file));
    }
    static string Days(double d) { int n = (int)Math.Ceiling(d); return n == 1 ? "1 dzień" : n + " dni"; }
    public async Task Guard(Func<Task> work) { if (working) return; working = true; try { await work(); } catch (Exception x) { H.Log("Automatyzacja: " + x.Message); } finally { working = false; } }
    async Task Automate() {
      if (w.IsDisposed) return; TrackLogin(); if (Cfg.Backup) await BackupNew(); if (!H.Idle) return;
      var now = DateTime.UtcNow; if (Cfg.Retry && H.Prefs.AutomaticGoogle && H.Google.Connected) {
        bool offline = H.F<Label>("status").Text.StartsWith("Brak połączenia z Google"); if (offline && nextRetry == DateTime.MaxValue) { nextRetry = now.AddMinutes(Math.Min(5, ++retries)); } if (!offline && retries > 0 && nextRetry == DateTime.MaxValue) retries = 0;
        if (now >= nextRetry) { nextRetry = DateTime.MaxValue; await (Task)H.Call("CheckGoogle", false); }
      }
      if (!H.Idle) return; if (Cfg.Watch) await WatchFolder(); if (H.Idle) await RenewLogin();
    }
    // Rozpoznaje nowe logowanie po skrócie tokena; sam token zostaje tylko w zaszyfrowanym pliku oryginału.
    void TrackLogin() {
      if (!H.Google.Connected) { wasOut = true; return; } var a = LocalStore.LoadAccount(); if (a == null || string.IsNullOrEmpty(a.RefreshToken)) return; var mark = Settings.Hash(System.Text.Encoding.UTF8.GetBytes("LockOn5|" + a.RefreshToken)).Substring(0, 20);
      if (mark == Cfg.LoginMark) return; bool firstLook = Cfg.LoginMark == "" && Cfg.LoginUtc == "" && !wasOut; Cfg.LoginMark = mark; Cfg.LoginUtc = firstLook ? "" : DateTime.UtcNow.ToString("o"); Cfg.LastLoginTry = ""; Cfg.LoggedOutByUser = false; Cfg.Save();
    }
    bool wasOut; // true, gdy w tej sesji programu konto było odłączone, więc nowy token oznacza świeże logowanie
    async Task RenewLogin() {
      if (!H.Google.HasClient || !Session.ShouldRenew(Cfg, H.Google.Connected, H.Google.NeedsLogin, DateTime.UtcNow) || IdleSeconds() > 60 || !NetworkInterface.GetIsNetworkAvailable()) return;
      Cfg.LastLoginTry = DateTime.UtcNow.ToString("o"); Cfg.Save(); Tell("LockOn — Odnów logowanie Google", "Otwieram stronę Google. Wybierz konto i zatwierdź dostęp."); H.Log("Sesja Google się kończy. Otwieram stronę logowania."); await (Task)H.Call("ConnectGoogle"); TrackLogin();
    }
    [StructLayout(LayoutKind.Sequential)] struct Last { public uint Size, Time; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Last l);
    static double IdleSeconds() { try { var l = new Last { Size = 8 }; return GetLastInputInfo(ref l) ? unchecked((uint)Environment.TickCount - l.Time) / 1000.0 : 0; } catch (EntryPointNotFoundException) { return 0; } }

    public static bool IsReport(string file, string place, out ReportPeriod period) {
      period = null; var n = Path.GetFileNameWithoutExtension(file); if (n.StartsWith("~$") || !file.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return false; var x = Engine.Normalize(n.Replace('_', ' ')); var p = Engine.Normalize(place ?? "");
      return x.Contains("sprzedaz") && (p == "" || x.Contains(p)) && MonthlyNaming.TryParse(Regexy(n), out period);
    }
    static string Regexy(string n) { return System.Text.RegularExpressions.Regex.Replace(n.Replace('_', ' '), @"\s*\(\d+\)$", ""); }
    async Task WatchFolder() {
      if (!Directory.Exists(Cfg.WatchFolder)) return; var since = Settings.Time(Cfg.WatchSince) ?? DateTime.UtcNow;
      foreach (var file in Directory.GetFiles(Cfg.WatchFolder, "*.xlsx")) {
        ReportPeriod period; var i = new FileInfo(file); var written = i.LastWriteTimeUtc > i.CreationTimeUtc ? i.LastWriteTimeUtc : i.CreationTimeUtc; if (written < since || !IsReport(file, H.Prefs.GooglePlace, out period)) continue;
        string key = i.Name + "|" + i.Length + "|" + i.LastWriteTimeUtc.Ticks; if (Cfg.Watched.Contains(key)) continue;
        long last; if (!sizes.TryGetValue(file, out last) || last != i.Length) { sizes[file] = i.Length; continue; } // plik może się jeszcze pobierać
        Workbook book; var rules = new Dictionary<string, string>(H.Prefs.Rules);
        try { book = await Task.Run(() => Engine.Load(file, rules)); } catch (IOException) { continue; } catch (Exception x) { Done(key); H.Log("Folder: nie udało się odczytać " + i.Name + ": " + x.Message); Tell("LockOn — Raport wymaga uwagi", i.Name + "\n" + x.Message); continue; }
        if (!H.Idle) return; var folder = MonthlyNaming.DesktopFolder;
        if (SyncPlanner.FindCompleted(period, H.Prefs, folder) != null) { Done(key); H.Log("Folder: pominięto " + i.Name + ", bo " + period.Title + " jest już zapisany."); Tell("LockOn — Miesiąc już zapisany", "Pominięto " + i.Name + ". Aby zapisać nową kopię, wczytaj plik ręcznie."); continue; }
        int review = book.Sales.Count(s => s.NeedsReview);
        if (review > 0) {
          if (H.F<bool>("dirty")) continue; Done(key); await (Task)H.Call("LoadFile", file); if (!Cfg.Popup) H.Notify("LockOn — uzupełnij raport", period.Title + ": pozycje do sprawdzenia: " + review + ". Wybierz dział i zapisz."); H.Log("Folder: " + i.Name + " czeka na uzupełnienie, pozycje: " + review + "."); Go(0); ShowPopup(period, file, review, "", ShowMain); return;
        }
        Directory.CreateDirectory(folder); var saved = await Task.Run(() => Engine.Save(book, folder, period.FileStem)); Done(key); H.Call("RegisterSaved", saved); H.Log("Folder: podzielono " + i.Name + " i zapisano " + Path.GetFileName(saved) + "."); if (!Cfg.Popup) H.Notify("LockOn — arkusz gotowy", period.Title + " zapisany na Pulpicie. Wszystkie pozycje rozpoznane."); if (Cfg.OpenAfter) Open(saved); ShowPopup(period, saved, 0, "", () => Open(saved));
      }
    }
    void Done(string key) { Cfg.Watched.Add(key); if (Cfg.Watched.Count > 300) Cfg.Watched.RemoveAt(0); Cfg.Save(); }
    public static string BackupFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LockOn kopie"); } }
    async Task BackupNew() {
      foreach (var file in H.Prefs.SavedFiles.ToArray()) {
        if (!File.Exists(file)) continue; var i = new FileInfo(file); var key = file + "|" + i.LastWriteTimeUtc.Ticks; if (Cfg.BackedUp.Contains(key)) continue; var target = Path.Combine(BackupFolder, Path.GetFileNameWithoutExtension(file) + " " + i.LastWriteTime.ToString("yyyy-MM-dd HHmmss") + ".xlsx");
        try { await Task.Run(() => { Directory.CreateDirectory(BackupFolder); if (!File.Exists(target)) File.Copy(file, target); }); } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
        Cfg.BackedUp.Add(key); if (Cfg.BackedUp.Count > 500) Cfg.BackedUp.RemoveAt(0); Cfg.Save();
      }
    }
    public static void ShowExisting() { typeof(MainWindow).Assembly.GetType("GsmVapePortable.Native").GetMethod("ShowExisting", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null); }
  }
}


