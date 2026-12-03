using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Never calls SwitchDesktop or SendInput. Both test windows and hooks stay on a
// private, non-input desktop. Only child processes created here are terminated.
internal static partial class GuardDesktopTest {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup {
        internal int cb;internal string reserved,desktop,title;internal int x,y,w,h,xChars,yChars,fill,flags;internal short show,reserved2;internal IntPtr data,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Child {internal IntPtr process,thread;internal int pid,tid;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,int flags,uint access,IntPtr security);
    [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(int flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder info,int length,out int needed);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr window,IntPtr rect,IntPtr region,uint flags);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string app,StringBuilder command,IntPtr processSecurity,IntPtr threadSecurity,bool inherit,uint flags,IntPtr environment,string cwd,ref Startup startup,out Child child);
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
    static string desktopName;
    static double Now(){return (DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;}
    static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
    static string InputDesktop(){using(var name=new DisposableDesktop(OpenInputDesktop(0,false,1))){var text=new StringBuilder(256);int needed;Assert(name.Handle!=IntPtr.Zero&&GetUserObjectInformation(name.Handle,2,text,512,out needed),"Cannot identify input desktop.");return text.ToString();}}
    sealed class DisposableDesktop:IDisposable{internal IntPtr Handle;internal DisposableDesktop(IntPtr h){Handle=h;}public void Dispose(){if(Handle!=IntPtr.Zero)CloseDesktop(Handle);}}
    static Process Launch(string file,string args,bool hidden=false){
        var startup=new Startup{cb=Marshal.SizeOf(typeof(Startup)),desktop=desktopName,flags=hidden?1:0,show=0};Child child;
        if(!CreateProcess(file,new StringBuilder("\""+file+"\" "+args),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Path.GetDirectoryName(file),ref startup,out child))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Private desktop process failed.");
        CloseHandle(child.process);CloseHandle(child.thread);return Process.GetProcessById(child.pid);
    }
    static void Wait(Func<bool> condition,int milliseconds,string error){var timer=Stopwatch.StartNew();while(true){try{if(condition())return;}catch(IOException){/* Atomic fixture replacement may race a sample. */}if(timer.ElapsedMilliseconds>=milliseconds)throw new Exception(error);Thread.Sleep(40);}}
    static Dictionary<string,object> Read(string file){
        Func<Dictionary<string,object>> read=()=>{using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var reader=new StreamReader(stream))return Json.Deserialize<Dictionary<string,object>>(reader.ReadToEnd());};
        return Path.GetFileName(file)=="session.json"?StateLocked(file,read):read();
    }
    static T StateLocked<T>(string file,Func<T> action){
        // Fixture reads and writes follow the real helper's interprocess state lock.
        string name;using(var sha=System.Security.Cryptography.SHA256.Create())name=@"Local\FocusBrowser-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetDirectoryName(file)))).Replace("-","").Substring(0,24)+"-v7-state";
        using(var mutex=new Mutex(false,name)){bool held=false;try{try{held=mutex.WaitOne(5000);}catch(AbandonedMutexException){held=true;}Assert(held,"Fixture state lock timed out.");return action();}finally{if(held)mutex.ReleaseMutex();}}
    }
    static void Write(string file,Dictionary<string,object> value){StateLocked(file,()=>{File.WriteAllText(file+".tmp",Json.Serialize(value));if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);return true;});}
    static Dictionary<string,object> Measure(params Process[] processes) {
        double before=0;foreach(var p in processes){p.Refresh();before+=p.TotalProcessorTime.TotalSeconds;}
        var timer=Stopwatch.StartNew();double working=0,privateBytes=0;int samples=0;
        while(timer.Elapsed.TotalSeconds<15){Thread.Sleep(1000);foreach(var p in processes){p.Refresh();working+=p.WorkingSet64;privateBytes+=p.PrivateMemorySize64;}samples++;}
        double after=0;foreach(var p in processes){p.Refresh();after+=p.TotalProcessorTime.TotalSeconds;}
        return new Dictionary<string,object>{{"wallSeconds",timer.Elapsed.TotalSeconds},{"cpuSeconds",after-before},{"cpuPercentOfOneCore",100*(after-before)/timer.Elapsed.TotalSeconds},{"averageSummedWorkingSetBytes",working/samples},{"averagePrivateBytes",privateBytes/samples}};
    }
    [STAThread] static int Main(string[] args){
        if(args.Length!=3&&args.Length!=4)return 2;string helper=Path.GetFullPath(args[0]),browser=Path.GetFullPath(args[1]),dir=Path.GetFullPath(args[2]);
        Directory.CreateDirectory(dir);Environment.SetEnvironmentVariable("FOCUS_TEST_DATA_DIR",dir);
        string originalInput=InputDesktop();IntPtr originalThreadDesktop=GetThreadDesktop(GetCurrentThreadId());IntPtr desktop=IntPtr.Zero;
        Process target=null,guard=null;
        try{
            string name="FocusGuardTest-"+Guid.NewGuid().ToString("N");desktopName=@"winsta0\"+name;
            desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x1FF,IntPtr.Zero);Assert(desktop!=IntPtr.Zero,"Private test desktop was denied.");
            if(args.Length==4&&args[3]=="home"){
                target=Launch(helper,"");int pid=target.Id;IntPtr home=IntPtr.Zero;
                Wait(()=>{
                    home=OnDesktop(desktop,()=>{IntPtr found=IntPtr.Zero;EnumTestWindows((window,data)=>{uint owner;WindowProcess(window,out owner);if(owner==pid&&IsWindowVisible(window)){found=window;return false;}return true;},IntPtr.Zero);return found;});
                    return home!=IntPtr.Zero;
                },8000,"The isolated home window did not open.");
                OnDesktop(desktop,()=>{Assert(RedrawWindow(home,IntPtr.Zero,IntPtr.Zero,0x181),"Home redraw failed.");return IntPtr.Zero;});
                Thread.Sleep(1500);
                var homeMetrics=new Dictionary<string,object>{{"app",helper},{"appBytes",new FileInfo(helper).Length},{"os",Environment.OSVersion.VersionString},{"logicalProcessors",Environment.ProcessorCount},{"idle",Measure(target)},{"scope","One idle native home on a private non-input desktop after an explicit redraw; isolated storage, no session, browser, guard, audio or animation. This is not an on-screen GPU/battery or active-study benchmark."}};
                Assert(InputDesktop()==originalInput,"The input desktop changed.");
                File.WriteAllText(Path.Combine(dir,"home-resources.json"),Json.Serialize(homeMetrics));
                Assert(PostMessage(home,0x10,IntPtr.Zero,IntPtr.Zero),"Home close failed.");Assert(target.WaitForExit(3000),"The isolated home did not close.");
                Console.WriteLine("Isolated home idle resource measurement saved; no focus session or input-desktop switch.");return 0;
            }
            string bindingFile=Path.Combine(dir,"window-"+Guid.NewGuid().ToString("N")+".json");target=Launch(browser,"\""+bindingFile+"\"");
            Wait(()=>File.Exists(bindingFile),5000,"Disposable browser window did not start.");var binding=Read(bindingFile);var handle=new IntPtr(Int64.Parse(Convert.ToString(binding["browserHandle"])));
            string stateFile=Path.Combine(dir,"session.json");
            if(args.Length==4){if(args[3]=="shortcuts")RunShortcuts(helper,stateFile,desktop,binding,ref guard);else RunAllowlist(helper,browser,stateFile,desktop,ref guard);Assert(InputDesktop()==originalInput,"The input desktop changed.");return 0;}
            Func<int,string,Dictionary<string,object>> session=(length,level)=>new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"source","lecture"},{"lectureLock",true},{"level",level},{"startedAt",Now()},{"endsAt",Now()+length},{"lastBrowserAt",Now()},{"browserHandle",binding["browserHandle"]},{"browserPid",binding["browserPid"]},{"browserStarted",binding["browserStarted"]},{"browserWasTopmost",false},{"stopped",false}};
            bool benchmark=Environment.GetEnvironmentVariable("FOCUS_BENCHMARK")=="1";
            Dictionary<string,object> baseline=benchmark?Measure(target):null;
            var timed=session(15000,"easy");Write(stateFile,timed);
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+timed["id"])){
            guard=Launch(helper,"--lecture-guard "+timed["id"]);Assert(ready.WaitOne(8000),"Guard did not acknowledge ready after installing protection.");
            Assert(Convert.ToDouble(Read(stateFile)["lastGuardAt"])>0,"Ready was acknowledged without a guard health pulse.");
            timed=Read(stateFile);timed["endsAt"]=Now()+2000;timed["revision"]=Convert.ToDouble(timed["revision"])+1;Write(stateFile,timed);
            Assert(guard.WaitForExit(10000),"Guard did not release at deadline.");guard.Dispose();guard=null;
            }
            var result=Read(stateFile);Assert(Convert.ToBoolean(result["stopped"])&&Convert.ToString(result["finishReason"])=="timer","Deadline did not cleanly unlock.");Wait(()=>!Convert.ToBoolean(Read(bindingFile)["browserTopmost"]),2000,"Target topmost state was not restored.");
            var paused=session(60000,"hard");Write(stateFile,paused);guard=Launch(helper,"--lecture-guard "+paused["id"]);Wait(()=>Convert.ToBoolean(Read(bindingFile)["browserTopmost"]),4000,"Pause test guard did not start.");
            Wait(()=>Read(stateFile).ContainsKey("lastGuardAt"),5000,"Pause guard did not pulse.");paused=Read(stateFile);paused["endsAt"]=Now()+500;paused["timerPausedAt"]=Now();paused["remainingMs"]=2000;paused["revision"]=Convert.ToDouble(paused["revision"])+1;Write(stateFile,paused);Thread.Sleep(4000);Assert(!guard.HasExited,"Paused timer released restrictions at the old deadline.");
            paused=Read(stateFile);paused["timerPausedAt"]=null;paused["endsAt"]=Now()+2000;paused["revision"]=Convert.ToDouble(paused["revision"])+1;Write(stateFile,paused);Assert(guard.WaitForExit(6000),"Resumed timer did not release at its new deadline.");guard.Dispose();guard=null;
            var emergency=session(60000,"extreme");Write(stateFile,emergency);guard=Launch(helper,"--lecture-guard "+emergency["id"]);
            Wait(()=>Convert.ToBoolean(Read(bindingFile)["browserTopmost"]),4000,"Guard did not protect the disposable target.");
            guard.Refresh();Console.WriteLine("Guard startup snapshot: "+guard.WorkingSet64+" working-set bytes; "+guard.PrivateMemorySize64+" private bytes; "+guard.TotalProcessorTime.TotalSeconds+" cumulative CPU seconds. Not a playback baseline.");
            if(benchmark){var results=new Dictionary<string,object>{{"os",Environment.OSVersion.VersionString},{"logicalProcessors",Environment.ProcessorCount},{"runtime",Environment.Version.ToString()},{"baseline",baseline},{"active",Measure(target,guard)},{"scope","Private non-input desktop: disposable browser-window fixture vs same fixture plus real Windows guard. Excludes real Chromium and native messaging bridge; working sets may share pages."}};File.WriteAllText(Path.Combine(Path.GetDirectoryName(dir),"native-resources.json"),Json.Serialize(results));Console.WriteLine("Native baseline/active measurement recorded.");}
            using(var recovery=Launch(helper,"--recover"))Assert(recovery.WaitForExit(5000),"Recovery process timed out.");
            Assert(guard.WaitForExit(5000),"Emergency recovery did not stop the guard.");guard.Dispose();guard=null;
            Assert(Convert.ToString(Read(stateFile)["finishReason"])=="recovery","Recovery reason was lost.");Wait(()=>!Convert.ToBoolean(Read(bindingFile)["browserTopmost"]),2000,"Recovery left target topmost.");
            var closed=session(60000,"hard");Write(stateFile,closed);guard=Launch(helper,"--lecture-guard "+closed["id"]);
            Wait(()=>Convert.ToBoolean(Read(bindingFile)["browserTopmost"]),4000,"Third guard did not start.");target.Kill();target.WaitForExit(3000);target.Dispose();target=null;
            Assert(guard.WaitForExit(5000),"Closed target left a guard running.");guard.Dispose();guard=null;
            Assert(Convert.ToString(Read(stateFile)["finishReason"])=="browser-closed","Target-loss recovery failed.");
            Assert(InputDesktop()==originalInput,"The active user desktop changed.");
            Console.WriteLine("Private desktop guard passed: real hook/window lifecycle, automatic deadline, Extreme recovery, closed-browser fail-open, topmost cleanup. User input desktop unchanged.");return 0;
        }catch(Exception error){Console.Error.WriteLine(error);return 1;}
        finally{
            foreach(var process in new[]{guard,target})if(process!=null){try{if(!process.HasExited){process.Kill();process.WaitForExit(3000);}}catch{}process.Dispose();}
            SetThreadDesktop(originalThreadDesktop);if(desktop!=IntPtr.Zero)CloseDesktop(desktop);
        }
    }
}
