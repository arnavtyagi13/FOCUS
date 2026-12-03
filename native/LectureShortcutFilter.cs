using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

/// <summary>A dedicated message thread. The keyboard callback never reads disk or waits on locks.</summary>
internal sealed class LectureShortcutFilter : IDisposable {
    delegate IntPtr HookProc(int code,IntPtr message,IntPtr data);
    [StructLayout(LayoutKind.Sequential)] struct KeyboardData {internal uint key,scan,flags,time;internal IntPtr extra;}
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int kind,HookProc callback,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll",CharSet=CharSet.Auto)] static extern IntPtr GetModuleHandle(string name);
    readonly bool[] down=new bool[256];
    readonly LecturePolicy.Lifetime lifetime;
    readonly Action<string> release;
    readonly bool enforce,allowSwitching,singleBrowser,exactPagesOnly;
    struct AllowedWindow{internal IntPtr Handle;internal uint Pid;}
    volatile AllowedWindow[] allowedForegroundWindows;
    readonly uint ownPid;
    readonly Thread thread;
    readonly ManualResetEvent ready=new ManualResetEvent(false);
    readonly Stopwatch clock=Stopwatch.StartNew();
    HookProc callback; IntPtr hook; uint threadId; Exception startupError;
    readonly LecturePolicy.DeliberateHold recovery=new LecturePolicy.DeliberateHold(LecturePolicy.EmergencyHoldSeconds);
    long lastPulse,lastUiPulse=Stopwatch.GetTimestamp();
    readonly bool watchUi;
    internal void MarkUiResponsive(){Interlocked.Exchange(ref lastUiPulse,Stopwatch.GetTimestamp());}
    internal bool Responsive { get { return !released && thread.IsAlive && Stopwatch.GetTimestamp()-Interlocked.Read(ref lastPulse)<Stopwatch.Frequency*2; } }
    volatile bool released;
    internal volatile bool ToggleRequested;
    internal LectureShortcutFilter(LecturePolicy.Lifetime lifetime,Action<string> release,bool enforce=true,bool allowSwitching=false,bool singleBrowser=false,bool exactPagesOnly=false,bool watchUi=false,IntPtr[] allowedForegroundWindows=null) {
        UpdateAllowedWindows(allowedForegroundWindows);
        using(var process=Process.GetCurrentProcess())ownPid=(uint)process.Id;
        this.watchUi=watchUi;
        this.exactPagesOnly=exactPagesOnly;
        this.singleBrowser=singleBrowser;
        this.allowSwitching=allowSwitching;this.lifetime=lifetime;this.release=release;this.enforce=enforce;
        thread=new Thread(Run){IsBackground=true,Name="Focus shortcut filter"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
        if(!ready.WaitOne(3000)){Dispose();throw new Exception("Keyboard protection did not start. Focus was cancelled.");}
        if(startupError!=null){Dispose();throw startupError;}
    }
    static double Now(){return (DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;}
    internal void UpdateAllowedWindows(IntPtr[] windows){
        if(windows==null){allowedForegroundWindows=null;return;}
        allowedForegroundWindows=Array.ConvertAll(windows,window=>{uint pid;GetWindowThreadProcessId(window,out pid);return new AllowedWindow{Handle=window,Pid=pid};});
    }
    bool Held(int generic,int left,int right){return down[generic]||down[left]||down[right];}
    bool Emergency(){return Held(0x11,0xA2,0xA3)&&Held(0x12,0xA4,0xA5)&&Held(0x10,0xA0,0xA1)&&down[0x7B];}
    void CheckLifetime() {
        long now=Stopwatch.GetTimestamp(),previous=Interlocked.Exchange(ref lastPulse,now);
        // Give the UI a fresh lease after the whole process wakes from sleep.
        if(previous>0 && now-previous>Stopwatch.Frequency*2)MarkUiResponsive();
        if(released)return;
        if(watchUi && now-Interlocked.Read(ref lastUiPulse)>Stopwatch.Frequency*3){Release("controls-unresponsive");return;}
        if(lifetime.Expired(Now())){Release("timer");return;}
        if(recovery.Update(Emergency(),clock.Elapsed.TotalSeconds))Release("emergency");
    }
    void Release(string reason){if(released)return;released=true;release(reason);}
    IntPtr Filter(int code,IntPtr message,IntPtr pointer) {
        if(code<0||released)return CallNextHookEx(hook,code,message,pointer);
        CheckLifetime();if(released)return CallNextHookEx(hook,code,message,pointer);
        int key=(int)Marshal.PtrToStructure<KeyboardData>(pointer).key;
        bool isDown=message.ToInt32()==0x100||message.ToInt32()==0x104;
        bool wasDown=key>=0&&key<down.Length&&down[key];
        if(key>=0&&key<down.Length)down[key]=isDown;
        bool control=Held(0x11,0xA2,0xA3),alt=Held(0x12,0xA4,0xA5),windows=down[0x5B]||down[0x5C];
        if(key==0x46&&control&&Held(0x10,0xA0,0xA1)&&!alt){if(isDown&&!wasDown)ToggleRequested=true;return enforce?new IntPtr(1):CallNextHookEx(hook,code,message,pointer);}
        var allowedWindows=allowedForegroundWindows;
        if(isDown&&allowedWindows!=null){
            var window=GetForegroundWindow();uint pid;GetWindowThreadProcessId(window,out pid);
            var root=GetAncestor(window,3);uint rootPid;GetWindowThreadProcessId(root,out rootPid);
            if(pid!=ownPid&&!Array.Exists(allowedWindows,allowed=>(allowed.Handle==window&&allowed.Pid==pid)||(allowed.Handle==root&&allowed.Pid==rootPid)))
                return enforce?new IntPtr(1):CallNextHookEx(hook,code,message,pointer);
        }
        if(singleBrowser && isDown && LecturePolicy.SwitchesWindow(key,alt,control))return new IntPtr(1);
        if(singleBrowser && exactPagesOnly && isDown && LecturePolicy.AddressShortcut(key,alt,control,Held(0x10,0xA0,0xA1)))return new IntPtr(1);
        if(allowSwitching)return CallNextHookEx(hook,code,message,pointer);
        // Keep modifier key-up events flowing so Windows never inherits a stuck modifier.
        if(key==0x11||key==0x12||(key>=0xA2&&key<=0xA5))return enforce&&isDown?new IntPtr(1):CallNextHookEx(hook,code,message,pointer);
        if(key==0x10||key==0xA0||key==0xA1)return CallNextHookEx(hook,code,message,pointer);
        return enforce&&LecturePolicy.BlockKey(key,control,alt,windows)?new IntPtr(1):CallNextHookEx(hook,code,message,pointer);
    }
    void Run() {
        try {
            if(released)return;
            threadId=GetCurrentThreadId();callback=Filter;hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(hook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Windows could not start shortcut protection.");
            using(var timer=new System.Windows.Forms.Timer{Interval=50}){
                timer.Tick+=(s,e)=>CheckLifetime();timer.Start();Interlocked.Exchange(ref lastPulse,Stopwatch.GetTimestamp());ready.Set();if(!released)Application.Run();
            }
        }catch(Exception e){startupError=e;ready.Set();Release("guard-error");}
        finally{released=true;if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);}
    }
    public void Dispose(){released=true;if(threadId!=0)PostThreadMessage(threadId,0x12,IntPtr.Zero,IntPtr.Zero);if(Thread.CurrentThread!=thread)thread.Join(2000);if(!thread.IsAlive)ready.Dispose();}
    internal static void PassiveLifecycleTest(){
        using(var ended=new ManualResetEvent(false)){
            string reason=null;var lifetime=new LecturePolicy.Lifetime((DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds+250,(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds);
            using(var filter=new LectureShortcutFilter(lifetime,value=>{reason=value;ended.Set();},false))if(!ended.WaitOne(3000)||reason!="timer")throw new Exception("Passive hook did not release on deadline.");
        }
        Console.WriteLine("Passive Windows hook lifecycle passed. No input was blocked.");
        using(var ended=new ManualResetEvent(false)){
            string reason=null;var lifetime=new LecturePolicy.Lifetime(Now()+60000,Now());lifetime.Update(true,Now()+60000,Now());
            using(var filter=new LectureShortcutFilter(lifetime,value=>{reason=value;ended.Set();},false,true,false,false,true))
                if(!ended.WaitOne(5000)||reason!="controls-unresponsive")throw new Exception("Paused timer did not release after controls stopped checking in.");
        }
        Console.WriteLine("Independent paused-control watchdog passed. No input was blocked.");
    }
}
