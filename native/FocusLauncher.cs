using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

internal static partial class FocusLauncher {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr handle,int command);
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static string Root { get { return Path.GetDirectoryName(Application.ExecutablePath); } }
    static string ExtensionDir { get { return Path.Combine(Root,"dist","extension"); } }
    static string ConfigPath { get { return Path.Combine(Root,".focus-launch.json"); } }
    static string ManifestPath { get { return Path.Combine(Root,"dist","com.focus.study.json"); } }
    internal static string ExtensionId() {
        var manifest=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(ExtensionDir,"manifest.json")));
        byte[] key=Convert.FromBase64String(Convert.ToString(manifest["key"]));
        using(var sha=SHA256.Create()) {var hash=sha.ComputeHash(key);var result=new StringBuilder();for(int i=0;i<16;i++){result.Append((char)('a'+(hash[i]>>4)));result.Append((char)('a'+(hash[i]&15)));}return result.ToString();}
    }
    sealed class Browser {
        public string Key, Name, Path, Data;
        public override string ToString() {return Name;}
    }
    sealed class Profile {
        public string Folder, Name;
        public override string ToString() {return Name;}
    }
    static Browser[] Browsers() {
        var result=new List<Browser>();
        foreach(var key in new[]{"chrome","edge"}) {
            string exe=key=="chrome"?"chrome.exe":"msedge.exe";
            string relative=key=="chrome"?@"Google\Chrome\Application\chrome.exe":@"Microsoft\Edge\Application\msedge.exe";
            var candidates=new List<string>();
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})using(var reg=hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\"+exe)){if(reg!=null)candidates.Add(Convert.ToString(reg.GetValue("")));}
            foreach(string baseDir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)})if(!String.IsNullOrEmpty(baseDir))candidates.Add(System.IO.Path.Combine(baseDir,relative));
            string path=candidates.FirstOrDefault(p=>!String.IsNullOrEmpty(p)&&File.Exists(p));
            if(path!=null)result.Add(new Browser{Key=key,Name=key=="chrome"?"Google Chrome":"Microsoft Edge",Path=path,Data=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),key=="chrome"?@"Google\Chrome\User Data":@"Microsoft\Edge\User Data")});
        }
        return result.ToArray();
    }
    static bool ValidProfile(string value) {return !String.IsNullOrEmpty(value)&&Regex.IsMatch(value,@"^(Default|Profile [0-9]+)$");}
    static Profile[] Profiles(Browser browser) {
        var profiles=new List<Profile>();
        try {
            string file=System.IO.Path.Combine(browser.Data,"Local State");
            var state=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
            var profile=state["profile"] as Dictionary<string,object>;var cache=profile["info_cache"] as Dictionary<string,object>;
            foreach(var pair in cache) {var info=pair.Value as Dictionary<string,object>;if(ValidProfile(pair.Key))profiles.Add(new Profile{Folder=pair.Key,Name=(info!=null&&info.ContainsKey("name")?Convert.ToString(info["name"]):pair.Key)});}
        } catch {}
        if(profiles.Count==0)profiles.Add(new Profile{Folder="Default",Name="Your usual browser window"});
        return profiles.OrderBy(p=>p.Folder).ToArray();
    }
    static void Open(Browser browser, string profile, string url, bool appWindow) {
        if(!ValidProfile(profile))throw new Exception("Choose a valid browser profile.");
        Process.Start(new ProcessStartInfo(browser.Path,LaunchArguments(profile,url,appWindow)){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Normal});
    }
    static string LaunchArguments(string profile,string url,bool appWindow) {return "--profile-directory=\""+profile+"\" "+(appWindow?"--new-window ":"")+"\""+url+"\"";}
    static void Register(Browser browser) {
        string helper=System.IO.Path.Combine(Root,"dist","FocusHost.exe");
        if(!File.Exists(helper))throw new Exception("The Windows helper is missing. Extract the complete download, including its dist folder.");
        var manifest=new Dictionary<string,object>{{"name","com.focus.study"},{"description","Focus Windows study companion"},{"path",helper},{"type","stdio"},{"allowed_origins",new[]{"chrome-extension://"+ExtensionId()+"/"}}};
        File.WriteAllText(ManifestPath,Json.Serialize(manifest),new UTF8Encoding(false));
        using(var key=Registry.CurrentUser.CreateSubKey(@"Software\"+(browser.Key=="chrome"?@"Google\Chrome":@"Microsoft\Edge")+@"\NativeMessagingHosts\com.focus.study"))key.SetValue("",ManifestPath);
    }
    static void Shortcut(string file) {
        Type type=Type.GetTypeFromProgID("WScript.Shell");
        if(type==null)throw new Exception("Desktop shortcuts are unavailable on this PC. You can open Focus Desktop.exe directly.");
        object shell=Activator.CreateInstance(type),link=null;
        try {
            link=type.InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{file});
            string target=Convert.ToString(link.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.GetProperty,null,link,null));
            if(File.Exists(file)&&!String.Equals(target,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)&&!String.Equals(target,Path.Combine(Root,"Focus.exe"),StringComparison.OrdinalIgnoreCase))throw new Exception("A different Focus shortcut already exists. Untick the shortcut option to continue.");
            foreach(var pair in new[]{new[]{"TargetPath",Application.ExecutablePath},new[]{"WorkingDirectory",Root},new[]{"Description","Open your Focus study session"}})link.GetType().InvokeMember(pair[0],System.Reflection.BindingFlags.SetProperty,null,link,new object[]{pair[1]});
            link.GetType().InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,link,null);
        } finally {if(link!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}
    }
    static Form Wizard() { return new BrowserSetupWizard(); }
    internal static bool ReconnectBrowser(){
        if(!File.Exists(ConfigPath))return false;
        Dictionary<string,object> config;
        try{config=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(ConfigPath));}catch{return false;}
        if(!config.ContainsKey("browser")||!config.ContainsKey("profile"))return false;
        var browser=Browsers().FirstOrDefault(b=>b.Key==Convert.ToString(config["browser"]));
        string profile=Convert.ToString(config["profile"]);
        if(browser==null||!ValidProfile(profile))return false;
        var manifest=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(ExtensionDir,"manifest.json")));
        Register(browser);Open(browser,profile,"chrome-extension://"+ExtensionId()+"/connect.html?version="+Uri.EscapeDataString(Convert.ToString(manifest["version"])),false);return true;
    }
    internal static async Task<bool> WakeBrowser(){
        if(!ReconnectBrowser())return false;
        // Reloading an unpacked extension closes its pages and leaves its worker dormant.
        await Task.Delay(1200);
        var status=await Task.Run(()=>FocusHost.DesktopRequest(new Dictionary<string,object>{{"command","status"}}));
        if(!Convert.ToBoolean(status["browserConnected"]))ReconnectBrowser();
        return true;
    }
    internal static Form BrowserSetup(){return Wizard();}
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(args.Contains("--reconnect-browser"))return WakeBrowser().GetAwaiter().GetResult()?0:1;
            if(args.Length>0&&args[0]=="--allowlist-ui-test"){AllowlistHome.SelfTest();return 0;}
            if(args.Length>0&&args[0]=="--study-pages-ui-test"){StudyPages.IntegrationTest().GetAwaiter().GetResult();return 0;}
            if(args.Length>0&&args[0]=="--setup-ui-test"){BrowserSetupWizard.IntegrationTest();return 0;}
            if(args.Length>0&&args[0]=="--self-test") {
                string id=ExtensionId();if(!Regex.IsMatch(id,"^[a-p]{32}$")||ValidProfile("../escape")||!ValidProfile("Default")||!ValidProfile("Profile 2")||!LaunchArguments("Profile 2","chrome-extension://"+id+"/index.html",true).StartsWith("--profile-directory=\"Profile 2\" --new-window \"chrome-extension://"))throw new Exception("Launcher self-test failed.");
                Console.WriteLine("Launcher self-test passed. Stable extension ID: "+id+". Browsers detected: "+Browsers().Length+". No settings changed.");return 0;
            }
            if(args.Length==2&&args[0]=="--test-shortcut") {Shortcut(System.IO.Path.GetFullPath(args[1]));Console.WriteLine("Test shortcut created in the requested folder.");return 0;}
            if(args.Length==3&&args[0]=="--render-setup-step") {
                using(var form=new BrowserSetupWizard()){form.Preview(Int32.Parse(args[1]));form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);form.Show();Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(args[2]);}form.Close();}return 0;
            }
            if(args.Length==2&&args[0]=="--render-setup") {
                using(var form=Wizard()){form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);form.Show();Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(args[1]);}form.Close();}return 0;
            }
            if(args.Length==2&&args[0]=="--render-app"){using(var form=new AllowlistHome())form.Render(args[1]);return 0;}
            if(args.Length==2&&args[0]=="--render-small-app"){using(var form=new AllowlistHome())form.Render(args[1],true);return 0;}
            if(args.Length==3&&args[0]=="--render-page"&&new[]{"Stats","Sessions","Library","Settings"}.Contains(args[1])){using(var form=new AllowlistHome())form.Render(args[2],false,args[1]);return 0;}
            if(args.Length==2&&(args[0]=="--render-controls"||args[0]=="--render-exit-controls")){AllowlistGuard.Render(args[1],args[0]=="--render-exit-controls");return 0;}
            if(args.Length>0&&(args.Length!=1||args[0]!="--setup")){Console.Error.WriteLine("Unknown or incomplete Focus command.");return 1;}
            if(args.Contains("--setup")){using(var setup=Wizard())setup.ShowDialog();}
            var current=FocusHost.DesktopRequest(new Dictionary<string,object>{{"command","status"}});
            var session=current["session"] as Dictionary<string,object>;
            if(Convert.ToBoolean(current["active"])&&session!=null&&new[]{"allowlist","lecture"}.Contains(Convert.ToString(session["source"]))){FocusHost.DesktopRequest(new Dictionary<string,object>{{"command","showPanel"},{"id",session["id"]}});return 0;}
            using(var oneWindow=new Mutex(false,@"Local\FocusDesktopWindow-"+Environment.UserName)){
                bool owns;try{owns=oneWindow.WaitOne(0);}catch(AbandonedMutexException){owns=true;}
                if(!owns){foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Application.ExecutablePath)))using(p){try{if(p.Id!=Process.GetCurrentProcess().Id&&p.MainModule.FileName.Equals(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)&&p.MainWindowHandle!=IntPtr.Zero){ShowWindow(p.MainWindowHandle,9);SetForegroundWindow(p.MainWindowHandle);break;}}catch{}}return 0;}
                try{using(var form=new AllowlistHome()){
                    if(session!=null && session.ContainsKey("finishReason") && Convert.ToString(session["finishReason"])=="shutdown" && Convert.ToDouble(session["remainingMs"])>0
                        && MessageBox.Show("Restore the study session saved when Windows shut down?","Continue studying",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)
                        form.RestoreShutdown(session);
                    Application.Run(form);
                }}finally{oneWindow.ReleaseMutex();}
            }return 0;
        } catch(Exception e) {if(args.Contains("--setup-ui-test")||args.Contains("--allowlist-ui-test")||args.Contains("--study-pages-ui-test")){Console.Error.WriteLine(e);return 1;}MessageBox.Show(e.Message+"\n\nKeep Focus Desktop.exe together with the dist folder, or extract the complete download again.","Focus",MessageBoxButtons.OK,MessageBoxIcon.Information);return 1;}
    }
}
