using System; using System.Drawing; using System.Windows.Forms;
namespace LockOn5 {
  // Okno w rogu ekranu po nowym raporcie. Nie zabiera klawiatury i zostaje, dopóki ktoś go nie zamknie.
  class Popup : Form {
    static Popup current; static readonly System.Collections.Generic.List<Popup> waiting = new System.Collections.Generic.List<Popup>(); string id, head; public static bool OnlyUpdate { get { return IsOpen && current.head == "AKTUALIZACJA" && waiting.Count == 0; } } public static void CloseUpdate() { if (OnlyUpdate) current.Close(); } public static bool IsOpen { get { return current != null && !current.IsDisposed && current.Visible; } }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80; return c; } }
    Popup(string title, string text, int review, Totals sums, Action check, Action folder, string head, string button) {
      FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; Text = "LockOn — sprawdź raport"; BackColor = Ui.Card; DoubleBuffered = true;
      Size = new Size(Ui.S(480), Ui.S(226)); var a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Right - Width - Ui.S(18), a.Bottom - Height - Ui.S(18)); Padding = new Padding(Ui.S(22), Ui.S(16), Ui.S(18), Ui.S(16));
      var t = Ui.Table("100% 128 88", "26 34 44 28 100% 40"); t.At(L(head ?? (review > 0 ? "RAPORT WYMAGA UZUPEŁNIENIA" : "NOWY RAPORT GOTOWY"), 8.5f, true, Ui.Text(review > 0 ? Ui.Warn : Ui.Ok)), 0, 0, 3); t.At(L(title, 15, true, Ui.Ink), 0, 1, 3); t.At(L(text, 10, false, Ui.Muted), 0, 2, 3);
      if (sums != null) t.At(L("GSM " + Money.Zl(sums.Gsm) + "     VAPE " + Money.Zl(sums.Vape), 10, true, Ui.Ink), 0, 3, 3);
      t.At(Ui.Btn(button ?? "Sprawdź raport", Kind.Primary, () => { Close(); check(); }), 0, 5); if (folder != null) t.At(Ui.Btn("Pokaż folder", Kind.Secondary, folder), 1, 5); var later = Ui.Btn("Później", Kind.Ghost, Close); later.Margin = new Padding(0); t.At(later, 2, 5); Controls.Add(t);
      var col = review > 0 ? Ui.Warn : head == "AKTUALIZACJA" || head == "ZAKTUALIZOWANO" ? Ui.Ok : head == "INFORMACJA" || head == "PRZYPOMNIENIE" ? Ui.Gsm : Ui.Ok; var icon = review > 0 ? "alert" : head == "AKTUALIZACJA" || head == "ZAKTUALIZOWANO" ? "download" : head == "INFORMACJA" || head == "PRZYPOMNIENIE" ? "bell" : "check";
      Padding = new Padding(Ui.S(70), Ui.S(16), Ui.S(18), Ui.S(16)); DoubleBuffered = true;
      Load += (s, e) => { BackColor = Ui.Card; using (var p = Ui.Round(new RectangleF(0, 0, Width, Height), Ui.S(18))) Region = new Region(p); };
      Paint += (s, e) => { var g = e.Graphics; g.Clear(Ui.Card); Ui.Fill(g, new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), Ui.S(18), Ui.Card, Ui.Line); Ui.Chip(g, new Rectangle(Ui.S(20), Ui.S(20), Ui.S(36), Ui.S(36)), icon, col); };
    }
    static Label L(string t, float size, bool bold, Color c) { return new Label { Text = t, Font = Ui.F(size, bold), ForeColor = c, BackColor = Color.Transparent, Dock = DockStyle.Fill, Margin = new Padding(0), TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, AutoEllipsis = true }; }
    // Jedno okno naraz. Kolejne czeka, aż poprzednie zostanie zamknięte, więc nic się nie nakłada ani nie ginie.
    public static void Open(string title, string text, int review, Totals sums, Action check, Action folder, string head = null, string button = null) {
      var id = head + "|" + title + "|" + text; if (IsOpen && current.id == id || waiting.Exists(w => w.id == id)) return; var p = new Popup(title, text, review, sums, check, folder, head, button) { id = id, head = head };
      p.FormClosed += (s, e) => { if (waiting.Count > 0) { var n = waiting[0]; waiting.RemoveAt(0); Display(n); } }; if (IsOpen) waiting.Add(p); else Display(p);
    }
    static void Display(Popup p) { current = p; p.Show(); System.Media.SystemSounds.Asterisk.Play(); }
  }
}
