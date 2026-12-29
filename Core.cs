using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Security.Cryptography; using System.Text; using System.Windows.Forms; using GsmVapePortable;
namespace LockOn5 {
  // Dostęp do okna i funkcji oryginalnego programu (GSM_VAPE.exe). Podział i zapis arkuszy odbywa się wyłącznie tam.
  class Host {
    const BindingFlags B = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    public readonly MainWindow W; public Host(MainWindow w) { W = w; }
    public T F<T>(string n) { return (T)typeof(MainWindow).GetField(n, B).GetValue(W); }
    public object Call(string n, params object[] a) { try { return typeof(MainWindow).GetMethod(n, B).Invoke(W, a); } catch (TargetInvocationException x) { throw x.InnerException ?? x; } }
    public Preferences Prefs { get { return F<Preferences>("prefs"); } }
    public GoogleDriveClient Google { get { return F<GoogleDriveClient>("google"); } }
    public Workbook Book { get { return F<Workbook>("book"); } }
    public bool Idle { get { return !F<bool>("busy") && !F<bool>("syncBusy") && !F<bool>("accountBusy"); } }
    public void Log(string t) { Call("AddLog", t); }
    public void Notify(string t, string m) { Call("Notify", t, m, false); }
    public Control Find(string text) { return All(W).First(c => c.Text == text); }
    public static IEnumerable<Control> All(Control c) { foreach (Control x in c.Controls) { yield return x; foreach (var y in All(x)) yield return y; } }
  }
  public class Settings {
    public bool Dark; public bool TestingProject = true; public bool AutoLogin = true; public string LoginUtc = ""; public string LoginMark = ""; public string LastLoginTry = ""; public bool LoggedOutByUser;
    public bool Watch = true; public string WatchFolder = ""; public string WatchSince = ""; public List<string> Watched = new List<string>();
    public bool Retry = true; public bool Backup = true; public bool OpenAfter; public bool Popup = true; public bool PopupReady; public bool AutoUpdate = true; public bool XExits; public string UpdateTried = ""; public int UpdateTries; public string LastVersion = ""; public string NewNotes = ""; public string UpdateAsked = ""; public List<string> PopupSeen = new List<string>(); public List<string> BackedUp = new List<string>();
    static string PathOf { get { return Path.Combine(LocalStore.Folder, "LockOn5.json"); } }
    public static Settings Load() {
      Settings s = null; try { if (File.Exists(PathOf)) s = LocalStore.Json.Deserialize<Settings>(File.ReadAllText(PathOf, Encoding.UTF8)); } catch (Exception) { }
      s = s ?? new Settings(); if (string.IsNullOrEmpty(s.WatchFolder)) s.WatchFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); if (string.IsNullOrEmpty(s.WatchSince)) s.WatchSince = DateTime.UtcNow.ToString("o"); return s;
    }
    public void Save() { try { LocalStore.Write(PathOf, LocalStore.Json.Serialize(this)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static DateTime? Time(string v) { DateTime d; return DateTime.TryParse(v, null, System.Globalization.DateTimeStyles.RoundtripKind, out d) ? d.ToUniversalTime() : (DateTime?)null; }
    public static string Hash(byte[] b) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
  }
  // Czysta logika daty wygaśnięcia sesji Google
  static class Session {
    public const int TestDays = 7;
    public static double? DaysLeft(Settings s, DateTime nowUtc) { var t = Settings.Time(s.LoginUtc); return !s.TestingProject || t == null ? (double?)null : Math.Max(0, TestDays - (nowUtc - t.Value).TotalDays); }
    public static bool ShouldRenew(Settings s, bool connected, bool needsLogin, DateTime nowUtc) {
      if (!s.AutoLogin || s.LoggedOutByUser || string.IsNullOrEmpty(s.LoginMark)) return false;
      var last = Settings.Time(s.LastLoginTry); if (last != null && (nowUtc - last.Value).TotalHours < 6) return false;
      if (needsLogin || !connected) return true; var d = DaysLeft(s, nowUtc); return d != null && d.Value < 0.75;
    }
  }
}
