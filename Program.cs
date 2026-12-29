using System; using System.IO; using System.Net; using System.Reflection; using System.Runtime.CompilerServices; using System.Threading; using System.Windows.Forms;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
[assembly: AssemblyTitle("LockOn Pilot")] [assembly: AssemblyProduct("LockOn Pilot")] [assembly: AssemblyVersion("6.2.5.0")] [assembly: AssemblyFileVersion("6.2.5.0")]
namespace LockOn5 {
  static class Program {
    public const string EngineHash = "0bbdce7e111bf3dcb637b6e9bc785c49f5d3fbe57757d59b5b59d0f7821fdd4e";
    [STAThread] static void Main(string[] args) {
      Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
      string engine = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GSM_VAPE.exe");
      if (!File.Exists(engine)) { Box("Brakuje pliku GSM_VAPE.exe.\n\nZainstaluj program ponownie z pliku LockOn-Pilot-Setup.exe."); return; }
      try {
        string have; using (var h = System.Security.Cryptography.SHA256.Create()) have = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(engine))).Replace("-", "").ToLowerInvariant();
        if (have != EngineHash) { Box("Plik GSM_VAPE.exe jest w innej wersji niż ta, do której przygotowano ten program.\n\nUżyj pliku GSM_VAPE.exe z paczki."); return; }
        Start(args);
      } catch (Exception x) { Box("Nie udało się uruchomić programu:\n" + x.Message); }
    }
    // Stary program mógł mieć inną nazwę pliku, więc rozpoznajemy też jego (także ukryte) okno.
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    static bool OldWindow() { try { return FindWindow(null, "LockOn — Arkusze GSM / VAPE") != IntPtr.Zero; } catch (EntryPointNotFoundException) { return false; } }
    static void Box(string t) { MessageBox.Show(t, "LockOn Pilot", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    [MethodImpl(MethodImplOptions.NoInlining)] static void Start(string[] args) {
      bool first; using (var m = new Mutex(true, "Local\\LockOn5_Okno", out first)) {
        bool tray = Array.IndexOf(args, "--tray") >= 0;
        if (!first) { Shell.ShowExisting(); return; }
        if (System.Diagnostics.Process.GetProcessesByName("GSM_VAPE").Length > 0) {
          Box("Stara wersja programu jest jeszcze uruchomiona.\n\nZamknij ją: prawy przycisk myszy na ikonie LockOn obok zegara, potem Zakończ. Następnie uruchom LockOn Pilot ponownie."); return; }
        if (OldWindow()) { Box("Stara wersja LockOn działa w tle.\n\nZamknij ją: prawy przycisk myszy na ikonie LockOn obok zegara, potem Zakończ. Następnie uruchom ten program ponownie."); return; }
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var w = new GsmVapePortable.MainWindow(tray); var shell = new Shell(w); if (Array.IndexOf(args, "--telefactory") >= 0 && !tray) w.Shown += (s, e) => shell.Go(4); Application.Run(w); GC.KeepAlive(m);
      }
    }
  }
}


