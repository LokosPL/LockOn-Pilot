using System; using System.Collections.Generic; using System.Globalization; using System.Text.RegularExpressions; using GsmVapePortable;
namespace LockOn5 {
  static class Money { public static readonly CultureInfo Pl = CultureInfo.GetCultureInfo("pl-PL"); public static string Zl(decimal v) { return v.ToString("N2", Pl) + " zł"; } }
  // Wszystko liczone z arkusza. Paczki i inne wydatki nie są liczone jako sprzedaż, nawet gdy w opisie jest „vape”.
  class Totals {
    public decimal Gsm, Vape, PackGsm, PackVape, Other; public int PackGsmN, PackVapeN, OtherN, GsmN, VapeN; public decimal Sales { get { return Gsm + Vape; } } public decimal Costs { get { return PackGsm + PackVape + Other; } }
    static readonly Regex Pack = new Regex(@"\b(paczk\w*|paczek|hurtown\w*|dostaw\w*)\b"); static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> seen = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
    static string Norm(string t) { return seen.GetOrAdd(t ?? "", x => Engine.Normalize(x)); }
    public static bool IsPack(Sale s) { return Pack.IsMatch(Norm(s.Description)); }
    public static decimal Value(Sale s) { return (s.Amount ?? 0) + (s.SecondAmount ?? 0); }
    public static bool Unclear(Sale s) { return s.Column != "H" && s.Category == "CHECK"; }
    public static bool IsCost(string section) { return section.StartsWith("Paczka") || section == "Inny wydatek"; }
    public static string Section(Sale s) {
      if (IsPack(s)) { var n = Norm(s.Description); if (Regex.IsMatch(n, @"\bgsm\b")) return "Paczka GSM"; if (s.Column == "H" || s.Category == "VAPE" || n.Contains("vape")) return "Paczka VAPE"; return s.Category == "GSM" ? "Paczka GSM" : "Paczka"; }
      return s.Column == "H" ? "VAPE" : s.Category == "CHECK" ? "Do sprawdzenia" : s.Category == "INNE" ? "Inny wydatek" : s.Category; // po zapisie wszystko w kolumnie H to VAPE
    }
    public static Totals Of(IEnumerable<Sale> sales) { var t = new Totals(); if (sales != null) foreach (var s in sales) { var v = Value(s); switch (Section(s)) { case "GSM": t.Gsm += v; t.GsmN++; break; case "VAPE": t.Vape += v; t.VapeN++; break; case "Paczka GSM": t.PackGsm += Math.Abs(v); t.PackGsmN++; break; case "Paczka VAPE": t.PackVape += Math.Abs(v); t.PackVapeN++; break; case "Paczka": case "Inny wydatek": t.Other += Math.Abs(v); t.OtherN++; break; } } return t; }
  }
}
