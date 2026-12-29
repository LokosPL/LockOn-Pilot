using System; using System.Collections; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Net; using System.Net.Http; using System.Reflection; using System.Text.RegularExpressions; using System.Threading.Tasks; using GsmVapePortable;
namespace LockOn5 {
  class Release { public Version Version; public string Url, Sha256; public long Size; public string Notes = ""; public bool Urgent; }
  // Aktualizacje z publicznych wydań GitHub. Pobierany jest wyłącznie instalator z tego repozytorium, a jego suma SHA-256 musi się zgadzać.
  class Updater {
    public const string Repo = "LokosPL/LockOn-Pilot", Asset = "LockOn-Pilot-Setup.exe"; const long Max = 60L * 1024 * 1024;
    readonly HttpClient http; public string Folder = Path.Combine(LocalStore.Folder, "Aktualizacja"); public static Version Current { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }
    public Updater(HttpMessageHandler handler = null) { http = handler == null ? new HttpClient() : new HttpClient(handler); http.Timeout = TimeSpan.FromMinutes(5); http.DefaultRequestHeaders.UserAgent.ParseAdd("LockOnPilot/" + Current); }
    public static bool Installed { get { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Odinstaluj.exe")); } }
    // Aktualizacje leżą w gałęzi „aktualizacje”: wersja.json + instalator. Adres instalatora jest stały, plik musi mieć sumę z wersja.json.
    public const string Branch = "aktualizacje"; public static string Raw(string file, string at = Branch) { return "https://raw.githubusercontent.com/" + Repo + "/" + at + "/" + file; }
    public static Release Parse(string json, string at = Branch) {
      var d = LocalStore.Json.Deserialize<Dictionary<string, object>>(json); Func<string, string> S = k => { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : ""; };
      var m = Regex.Match(S("wersja"), @"^v?(\d+)\.(\d+)(?:\.(\d+))?$"); var dig = Regex.Match(S("sha256"), "^(sha256:)?([0-9a-fA-F]{64})$"); long size; long.TryParse(S("rozmiar"), out size);
      if (!m.Success || !dig.Success || size <= 0 || size > Max) return null; var body = S("opis").Replace("\r", "");
      return new Release { Version = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0), Url = Raw(Asset, at), Sha256 = dig.Groups[2].Value.ToLowerInvariant(), Size = size, Notes = body, Urgent = S("pilne") == "True" || body.IndexOf("[pilne]", StringComparison.OrdinalIgnoreCase) >= 0 };
    }
    // Adres z numerem commita nie jest buforowany starszą kopią, więc wersja.json i instalator zawsze pochodzą z tej samej wersji gałęzi.
    async Task<string> Head() {
      try { using (var q = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repo + "/commits/" + Branch)) { q.Headers.Accept.ParseAdd("application/vnd.github.sha"); using (var r = await http.SendAsync(q)) { var s = r.IsSuccessStatusCode ? (await r.Content.ReadAsStringAsync()).Trim() : ""; return Regex.IsMatch(s, "^[0-9a-f]{40}$") ? s : null; } } }
      catch (HttpRequestException) { return null; }
    }
    public async Task<Release> Latest() { var at = await Head() ?? Branch; using (var r = await http.GetAsync(Raw("wersja.json", at) + (at == Branch ? "?t=" + DateTime.UtcNow.Ticks : ""))) { if (r.StatusCode == HttpStatusCode.NotFound) return null; r.EnsureSuccessStatusCode(); return Parse(await r.Content.ReadAsStringAsync(), at); } }
    public async Task<string> Download(Release rel) {
      Directory.CreateDirectory(Folder); var target = Path.Combine(Folder, "LockOn-Pilot-Setup-" + rel.Version + ".exe"); if (File.Exists(target) && await Task.Run(() => Settings.Hash(File.ReadAllBytes(target))) == rel.Sha256) return target;
      foreach (var f in Directory.GetFiles(Folder, "LockOn-Pilot-Setup-*")) try { File.Delete(f); } catch (IOException) { } var part = target + ".czesc";
      using (var r = await http.GetAsync(rel.Url, HttpCompletionOption.ResponseHeadersRead)) { r.EnsureSuccessStatusCode(); using (var i = await r.Content.ReadAsStreamAsync()) using (var o = File.Create(part)) { var b = new byte[81920]; long all = 0; int n; while ((n = await i.ReadAsync(b, 0, b.Length)) > 0) { all += n; if (all > rel.Size) throw new InvalidDataException("Plik aktualizacji ma zły rozmiar."); await o.WriteAsync(b, 0, n); } } }
      if (await Task.Run(() => Settings.Hash(File.ReadAllBytes(part))) != rel.Sha256) { File.Delete(part); throw new InvalidDataException("Suma kontrolna aktualizacji się nie zgadza. Plik usunięto."); } File.Move(part, target); return target;
    }
    public static void Run(string setup, bool show) { Process.Start(new ProcessStartInfo(setup, "/S /UPDATE" + (show ? " /SHOW" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(setup) }); }
  }
}
