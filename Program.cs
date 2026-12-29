using System; using System.IO; using System.Net; using System.Reflection; using System.Runtime.CompilerServices; using System.Threading; using System.Windows.Forms;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
[assembly: AssemblyTitle("LockOn Pilot")] [assembly: AssemblyProduct("LockOn Pilot")] [assembly: AssemblyVersion("6.3.1.0")] [assembly: AssemblyFileVersion("6.3.1.0")]
namespace LockOn5 {
  static class Program {
    public const string EngineHash = "ae4c937dc8ca349ef7e9bd53bde9473b54ed3de607ef64c63b378024754d1146";
    static Assembly engineAssembly;
    // The verified, sanitized managed assembly is embedded in the application.
    // Register the resolver before JIT-compiling any code that references it.
    internal static Assembly PrepareEngine() {
      if (engineAssembly != null) return engineAssembly;
      var own=typeof(Program).Assembly;
      var oldPath=Path.Combine(Path.GetDirectoryName(own.Location), "GSM_VAPE.exe");
      if (File.Exists(oldPath)) throw new InvalidOperationException("W katalogu programu pozostał stary silnik GSM_VAPE.exe. Uruchom pełny instalator LockOn Pilot.");
      byte[] data;
      using(var stream=own.GetManifestResourceStream("LockOn5.Engine")){
        if(stream==null||stream.Length>4*1024*1024)throw new InvalidDataException("Brak wbudowanego silnika programu.");
        using(var buffer=new MemoryStream()){stream.CopyTo(buffer);data=buffer.ToArray();}
      }
      using(var sha=System.Security.Cryptography.SHA256.Create()){
        var actual=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        if(actual!=EngineHash)throw new InvalidDataException("Nieprawidłowa suma kontrolna silnika.");
      }
      var loaded=Assembly.Load(data);
      var expected=loaded.GetName().FullName;
      AppDomain.CurrentDomain.AssemblyResolve += (sender,args) => {
        var requested=new AssemblyName(args.Name);
        return requested.FullName==expected?loaded:null;
      };
      engineAssembly=loaded;
      return loaded;
    }
    [STAThread] static void Main(string[] args) {
      Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
      try { PrepareEngine(); Start(args); }
      catch (Exception x) { Box("Nie udało się uruchomić programu:\n" + x.GetBaseException().Message); }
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



