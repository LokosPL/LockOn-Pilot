using System;
using System.IO;
using System.Reflection;
using System.Linq;

// No network access or real account login. Verify the actual installed app.
class EmbeddedEngineTests {
  static void Assert(bool b,string text){if(!b)throw new Exception(text);}
  static bool Flag(object client,string name){return (bool)client.GetType().GetProperty(name).GetValue(client,null);}
  [STAThread] static int Main(string[] args){
    try{
      var app=Assembly.LoadFrom(Path.Combine(args[0],"LockOn Pilot.exe"));
      var engine=(Assembly)app.GetType("LockOn5.Program",true).GetMethod("PrepareEngine",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
      Assert(engine!=null&&engine.Location=="","Engine must be loaded from memory");
      Assert(engine.GetManifestResourceNames().Contains("LockOn.NoGoogleData")&&!engine.GetManifestResourceNames().Contains("LockOn.GoogleClient"),"Bundled OAuth resource removed");
      Assert(!File.Exists(Path.Combine(args[0],"GSM_VAPE.exe")),"Separate engine must not exist");
      var ct=engine.GetType("GsmVapePortable.GoogleDriveClient",true);
      var main=engine.GetType("GsmVapePortable.MainWindow",true);
      Assert(main.GetMethod("UpdateConnection",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!=null,"Google status refresh method");
      using(var client=(IDisposable)Activator.CreateInstance(ct)){
        Assert(!Flag(client,"HasBundledClient"),"No bundled OAuth client");
        if(args[1]=="fresh"){
          Assert(!Flag(client,"HasClient"),"Clean install does not contain Google credentials");
          var tmp=Path.GetTempFileName();
          try{
            File.WriteAllText(tmp,"{\"installed\":{\"client_id\":\"lockon-test-desktop.apps.googleusercontent.com\",\"client_secret\":\"synthetic-local-test-only\"}}");
            ct.GetMethod("ImportClient").Invoke(client,new object[]{tmp});
            Assert(Flag(client,"HasClient"),"Local desktop client import");
          }finally{File.Delete(tmp);}
        }else Assert(Flag(client,"HasClient"),"Existing local Google configuration migrated");
      }
      using(var client=(IDisposable)Activator.CreateInstance(ct)){
        Assert(Flag(client,"HasClient"),"Local Google client reload");
        Assert(!Flag(client,"HasBundledClient"),"No public credentials on reload");
      }
      Console.WriteLine("Embedded engine and local Google configuration tests passed: "+args[1]);return 0;
    }catch(Exception e){Console.Error.WriteLine(e.GetBaseException().GetType().Name+": "+e.GetBaseException().Message);return 1;}
  }
}
