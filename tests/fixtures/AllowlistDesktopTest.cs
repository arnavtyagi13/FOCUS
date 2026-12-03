using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

internal static partial class GuardDesktopTest {
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetWindowText(IntPtr window,System.Text.StringBuilder text,int count);
    static bool IsControlPanel(IntPtr window){
        var title=new System.Text.StringBuilder(128);GetWindowText(window,title,title.Capacity);
        return IsWindowVisible(window)&&title.ToString()=="Focus controls";
    }
    static void ClickPanelButton(IntPtr desktop,int process,string caption){
        OnDesktop(desktop,()=>{
            IntPtr button=IntPtr.Zero;
            Wait(()=>{
                EnumTestWindows((window,data)=>{
                    uint pid;WindowProcess(window,out pid);
                    if(pid!=process||!IsControlPanel(window))return true;
                    EnumChildWindows(window,(child,unused)=>{
                        var text=new System.Text.StringBuilder(128);GetWindowText(child,text,text.Capacity);
                        if(text.ToString()==caption&&IsWindowVisible(child)){button=child;return false;}return true;
                    },IntPtr.Zero);
                    return button==IntPtr.Zero;
                },IntPtr.Zero);
                return button!=IntPtr.Zero;
            },2000,"Missing visible panel button: "+caption);
            Assert(PostMessage(button,0xF5,IntPtr.Zero,IntPtr.Zero),"Button click message failed.");
            return IntPtr.Zero;
        });
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,TestWindowCallback callback,IntPtr data);
    static int CoverCount(int pid){
        int count=0;
        EnumTestWindows((window,data)=>{
            uint owner;WindowProcess(window,out owner);
            var title=new System.Text.StringBuilder(128);GetWindowText(window,title,title.Capacity);
            if(owner==pid&&IsWindowVisible(window)&&title.ToString()=="Focus study space")count++;
            return true;
        },IntPtr.Zero);
        return count;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access,bool inherit,uint id);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SuspendThread(IntPtr thread);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr thread);
    static void RunShortcuts(string helper,string file,IntPtr desktop,Dictionary<string,object> binding,ref Process guard){
        binding["clientId"]="shortcut-test";
        var session=new Dictionary<string,object>{
            {"id",Guid.NewGuid().ToString()},{"source","allowlist"},{"level","hard"},{"startedAt",Now()},{"endsAt",Now()+60000},
            {"allowedApps",new string[0]},{"allowedResources",new[]{new Dictionary<string,object>{{"kind","url"},{"value","https://study.test/lesson"}}}},
            {"browserWindows",new[]{binding}},{"browserLastSeen",new Dictionary<string,object>{{"shortcut-test",Now()}}},
            {"stopped",false},{"panelVisible",true},{"revision",0}
        };
        Write(file,session);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+session["id"])){
            guard=Launch(helper,"--lecture-guard "+session["id"]);
            Assert(ready.WaitOne(8000),"Shortcut guard did not become ready.");
            var studyHandle=new IntPtr(Int64.Parse(Convert.ToString(binding["browserHandle"])));
            var currentGuard=guard;
            OnDesktop(desktop,()=>{Assert(CoverCount(currentGuard.Id)>0,"Study desktop covers missing.");return IntPtr.Zero;});
            Wait(()=>(GetWindowLong(studyHandle,-20)&8)!=0,2000,"Study window was not above desktop covers.");
            var process=guard;
            OnDesktop(desktop,()=>{
                Assert(!RegisterHotKey(IntPtr.Zero,91,0x4002,0x4C),"Ctrl+L was not reserved by the guard.");
                Assert(System.Runtime.InteropServices.Marshal.GetLastWin32Error()==1409,"Unexpected Ctrl+L registration failure.");
                Assert(!RegisterHotKey(IntPtr.Zero,92,0x4001,0x44),"Alt+D was not reserved by the guard.");
                IntPtr panel=IntPtr.Zero;
                EnumTestWindows((window,data)=>{uint pid;WindowProcess(window,out pid);if(pid==process.Id&&IsControlPanel(window)){panel=window;return false;}return true;},IntPtr.Zero);
                Assert(panel!=IntPtr.Zero,"Guard panel missing.");
                for(int i=0;i<10;i++)Assert(PostMessage(panel,0x312,new IntPtr(1),new IntPtr(0x4C0002)),"Hotkey message failed.");
                return IntPtr.Zero;
            });
            Thread.Sleep(500);
            Assert(!guard.HasExited&&!Convert.ToBoolean(Read(file)["stopped"]),"Ctrl+L messages stopped focus.");
            var guardProcess=guard;
            IntPtr guardPanel=OnDesktop(desktop,()=>{
                IntPtr found=IntPtr.Zero;
                EnumTestWindows((window,data)=>{uint pid;WindowProcess(window,out pid);if(pid==guardProcess.Id&&IsControlPanel(window)){found=window;return false;}return true;},IntPtr.Zero);
                Assert(found!=IntPtr.Zero,"Session test panel missing.");
                Assert(PostMessage(found,0x2B1,new IntPtr(7),IntPtr.Zero),"Lock notification failed.");
                return found;
            });
            Thread.Sleep(100);
            session=Read(file);session["browserLastSeen"]=new Dictionary<string,object>{{"shortcut-test",Now()-20000}};session["revision"]=Convert.ToDouble(session["revision"])+1;Write(file,session);
            Thread.Sleep(2500);
            Assert(!guard.HasExited&&!Convert.ToBoolean(Read(file)["stopped"]),"Lock notification or background browser lease ended focus.");
            var locked=Read(file);
            Assert(PostMessage(guardPanel,0x2B1,new IntPtr(7),IntPtr.Zero),"Duplicate lock notification failed.");
            Thread.Sleep(100);
            Assert(Convert.ToDouble(locked["timerPausedAt"])>0,"Lock did not pause the countdown.");
            double remaining=Convert.ToDouble(locked["remainingMs"]);
            Assert(PostMessage(guardPanel,0x218,new IntPtr(4),IntPtr.Zero),"Sleep notification failed.");
            Thread.Sleep(200);
            Assert(Math.Abs(Convert.ToDouble(Read(file)["remainingMs"])-remaining)<1,"Overlapping sleep changed saved remaining time.");
            Assert(PostMessage(guardPanel,0x218,new IntPtr(18),IntPtr.Zero),"Wake notification failed.");
            Thread.Sleep(200);
            Assert(Convert.ToDouble(Read(file)["timerPausedAt"])>0,"Waking while locked resumed the timer.");
            session=Read(file);session["browserLastSeen"]=new Dictionary<string,object>{{"shortcut-test",Now()}};session["revision"]=Convert.ToDouble(session["revision"])+1;Write(file,session);
            Assert(PostMessage(guardPanel,0x2B1,new IntPtr(8),IntPtr.Zero),"Unlock notification failed.");
            Thread.Sleep(200);Assert(!guard.HasExited,"Unlock ended focus.");
            Assert(Read(file)["timerPausedAt"]==null,"Unlock did not resume an automatically paused timer.");
            session=Read(file);session["timerPausedAt"]=Now();session["remainingMs"]=remaining;session["revision"]=Convert.ToDouble(session["revision"])+1;Write(file,session);
            Thread.Sleep(600);
            Assert(PostMessage(guardPanel,0x2B1,new IntPtr(7),IntPtr.Zero),"Second lock failed.");
            Thread.Sleep(100);
            Assert(PostMessage(guardPanel,0x2B1,new IntPtr(8),IntPtr.Zero),"Second unlock failed.");
            Thread.Sleep(200);
            Assert(Convert.ToDouble(Read(file)["timerPausedAt"])>0,"Unlock overrode a manual pause.");
            session=Read(file);session["timerPausedAt"]=null;session["revision"]=Convert.ToDouble(session["revision"])+1;Write(file,session);
            Assert(PostMessage(guardPanel,0x11,IntPtr.Zero,IntPtr.Zero),"Cancelled shutdown query failed.");
            Thread.Sleep(200);Assert(Convert.ToDouble(Read(file)["timerPausedAt"])>0,"Shutdown query did not pause.");
            Assert(PostMessage(guardPanel,0x16,IntPtr.Zero,IntPtr.Zero),"Shutdown cancellation failed.");
            Thread.Sleep(200);Assert(Read(file)["timerPausedAt"]==null,"Cancelled shutdown left an automatic pause.");
            session=Read(file);session["endsAt"]=Now()+300;session["revision"]=Convert.ToDouble(session["revision"])+1;Write(file,session);
            Assert(guard.WaitForExit(5000),"Shortcut guard did not unlock at deadline.");guard.Dispose();guard=null;
            Wait(()=>(GetWindowLong(studyHandle,-20)&8)==0,2000,"Expiry left the lecture always on top.");
            OnDesktop(desktop,()=>{
                Assert(RegisterHotKey(IntPtr.Zero,91,0x4002,0x4C),"Ctrl+L reservation leaked after expiry.");UnregisterHotKey(IntPtr.Zero,91);
                Assert(RegisterHotKey(IntPtr.Zero,92,0x4001,0x44),"Alt+D reservation leaked after expiry.");UnregisterHotKey(IntPtr.Zero,92);
                return IntPtr.Zero;
            });
        }
        session["id"]=Guid.NewGuid().ToString();session["stopped"]=false;session["endsAt"]=Now()+60000;session["timerPausedAt"]=null;session["systemPauseReasons"]=0;
        session["guardPid"]=0;session["guardStarted"]="";session["browserLastSeen"]=new Dictionary<string,object>{{"shortcut-test",Now()}};Write(file,session);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+session["id"])){
            guard=Launch(helper,"--lecture-guard "+session["id"]);Assert(ready.WaitOne(8000),"Shutdown guard was not ready.");
            var process=guard;
            OnDesktop(desktop,()=>{
                IntPtr panel=IntPtr.Zero;EnumTestWindows((window,data)=>{uint pid;WindowProcess(window,out pid);if(pid==process.Id&&IsControlPanel(window)){panel=window;return false;}return true;},IntPtr.Zero);
                Assert(panel!=IntPtr.Zero,"Shutdown panel missing.");
                Assert(PostMessage(panel,0x11,IntPtr.Zero,IntPtr.Zero),"Shutdown query failed.");
                Assert(PostMessage(panel,0x16,new IntPtr(1),IntPtr.Zero),"Shutdown completion failed.");
                return IntPtr.Zero;
            });
            Assert(guard.WaitForExit(5000),"Shutdown did not release the guard.");guard.Dispose();guard=null;
            var saved=Read(file);Assert(Convert.ToString(saved["finishReason"])=="shutdown"&&Convert.ToDouble(saved["remainingMs"])>50000,"Shutdown did not preserve remaining study time.");
        }
        session["id"]=Guid.NewGuid().ToString();session["stopped"]=false;session["endsAt"]=Now()+60000;session["timerPausedAt"]=Now();session["remainingMs"]=60000;
        session["systemPauseReasons"]=0;session["guardPid"]=0;session["guardStarted"]="";session["browserLastSeen"]=new Dictionary<string,object>{{"shortcut-test",Now()}};Write(file,session);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+session["id"])){
            guard=Launch(helper,"--lecture-guard "+session["id"]);Assert(ready.WaitOne(8000),"Watchdog guard was not ready.");
            Thread.Sleep(700);
            var process=guard;IntPtr uiThread=IntPtr.Zero;
            try{
                OnDesktop(desktop,()=>{
                    uint thread=0;
                    EnumTestWindows((window,data)=>{uint pid;uint candidate=WindowProcess(window,out pid);if(pid==process.Id&&IsControlPanel(window)){thread=candidate;return false;}return true;},IntPtr.Zero);
                    Assert(thread!=0,"Watchdog panel missing.");
                    uiThread=OpenThread(2,false,thread);Assert(uiThread!=IntPtr.Zero&&SuspendThread(uiThread)!=UInt32.MaxValue,"Cannot suspend disposable guard UI.");
                    return IntPtr.Zero;
                });
                Assert(guard.WaitForExit(10000),"Paused UI freeze left restrictions running.");
                Assert(Convert.ToString(Read(file)["finishReason"])=="controls-unresponsive","UI watchdog did not record release.");
                Wait(()=>(GetWindowLong(new IntPtr(Int64.Parse(Convert.ToString(binding["browserHandle"]))),-20)&8)==0,2000,"Frozen UI recovery left the lecture always on top.");
            }finally{if(uiThread!=IntPtr.Zero){if(!guard.HasExited)ResumeThread(uiThread);CloseHandle(uiThread);}}
            guard.Dispose();guard=null;
            OnDesktop(desktop,()=>{
                Assert(RegisterHotKey(IntPtr.Zero,93,0x4002,0x4C),"Frozen guard left Ctrl+L reserved.");UnregisterHotKey(IntPtr.Zero,93);
                return IntPtr.Zero;
            });
        }
        Console.WriteLine("Windows tests passed: timer/lock recovery, shutdown save and automatic release after a real UI-thread freeze while paused. Hotkey release verified. Private desktop only.");
    }
    static void RunAllowlist(string helper,string app,string file,IntPtr desktop,ref Process guard){
        Func<int,Dictionary<string,object>> session=length=>new Dictionary<string,object>{
            {"id",Guid.NewGuid().ToString()},{"source","allowlist"},{"level","hard"},{"startedAt",Now()},{"endsAt",Now()+length},
            {"allowedApps",new[]{app}},{"allowedResources",new object[0]},{"browserWindows",new object[0]},
            {"browserLastSeen",new Dictionary<string,object>()},{"stopped",false},{"panelVisible",true},{"exitAt",null},{"revision",0}
        };
        var timed=session(60000);Write(file,timed);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+timed["id"])){
            guard=Launch(helper,"--lecture-guard "+timed["id"],true);Assert(ready.WaitOne(8000),"Allowlist guard did not become ready.");
            Assert(Convert.ToDouble(Read(file)["lastGuardAt"])>0,"Ready without health pulse.");
            ClickPanelButton(desktop,guard.Id,"Pause timer");
            Wait(()=>{var current=Read(file);return current.ContainsKey("timerPausedAt")&&current["timerPausedAt"]!=null;},2000,"Pause button did not pause the authoritative timer.");
            Thread.Sleep(600);
            Assert(!guard.HasExited,"Pause closed the study screen.");
            ClickPanelButton(desktop,guard.Id,"Resume timer");
            Wait(()=>Read(file)["timerPausedAt"]==null,2000,"Resume button did not resume the authoritative timer.");
            double studyDeadline=Convert.ToDouble(Read(file)["endsAt"]);
            ClickPanelButton(desktop,guard.Id,"End session early");
            Wait(()=>Read(file)["exitAt"]!=null,2000,"Exit request was not recorded.");
            var requested=Read(file);double firstExit=Convert.ToDouble(requested["exitAt"]);
            ClickPanelButton(desktop,guard.Id,"Cancel exit request");
            Wait(()=>Read(file)["exitAt"]==null,2000,"Cancel did not clear the exit request.");
            Assert(Convert.ToDouble(Read(file)["endsAt"])==studyDeadline,"Cancel changed study time.");
            Thread.Sleep(250);
            ClickPanelButton(desktop,guard.Id,"End session early");
            Wait(()=>Read(file)["exitAt"]!=null,2000,"Second exit request was not recorded.");
            Assert(Convert.ToDouble(Read(file)["exitAt"])>firstExit,"Second request reused the cancelled countdown.");
            Assert(Convert.ToDouble(Read(file)["exitAt"])>Now()+298000,"Hard mode did not restart its full five-minute wait.");
            ClickPanelButton(desktop,guard.Id,"Pause timer");
            Wait(()=>Read(file)["timerPausedAt"]!=null,2000,"Pause during exit request failed.");
            var pausedExit=Read(file);
            ClickPanelButton(desktop,guard.Id,"Cancel exit request");
            Wait(()=>Read(file)["exitAt"]==null,2000,"Second cancellation failed.");
            var cancelledExit=Read(file);
            Assert(Convert.ToDouble(cancelledExit["timerPausedAt"])==Convert.ToDouble(pausedExit["timerPausedAt"]),"Cancel resumed a paused timer.");
            Assert(Convert.ToDouble(cancelledExit["remainingMs"])==Convert.ToDouble(pausedExit["remainingMs"]),"Cancel changed paused remaining time.");
            ClickPanelButton(desktop,guard.Id,"Resume timer");
            Wait(()=>Read(file)["timerPausedAt"]==null,2000,"Resume after cancellation failed.");
            timed=Read(file);timed["endsAt"]=Now()+1000;timed["revision"]=Convert.ToDouble(timed["revision"])+1;Write(file,timed);
            Assert(guard.WaitForExit(5000),"Deadline left allowlist guard running.");guard.Dispose();guard=null;
        }
        Assert(Convert.ToString(Read(file)["finishReason"])=="timer","Allowlist deadline did not unlock.");
        var paused=session(60000);Write(file,paused);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+paused["id"])){
            guard=Launch(helper,"--lecture-guard "+paused["id"]);Assert(ready.WaitOne(8000),"Pause guard did not become ready.");
            paused=Read(file);paused["timerPausedAt"]=Now();paused["endsAt"]=Now()+350;paused["remainingMs"]=250;paused["revision"]=Convert.ToDouble(paused["revision"])+1;Write(file,paused);
            Thread.Sleep(600);Assert(!guard.HasExited,"Pause failed to preserve restrictions beyond the original deadline.");
            paused=Read(file);paused["timerPausedAt"]=null;paused["endsAt"]=Now()+300;paused["revision"]=Convert.ToDouble(paused["revision"])+1;Write(file,paused);
            Assert(guard.WaitForExit(4000),"Resumed allowlist guard did not unlock.");guard.Dispose();guard=null;
        }
        var resumed=Read(file);Assert(resumed.ContainsKey("finishReason")&&Convert.ToString(resumed["finishReason"])=="timer","Resume did not unlock at new deadline: "+Json.Serialize(resumed));
        var emergency=session(60000);emergency["level"]="extreme";Write(file,emergency);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+emergency["id"])){
            guard=Launch(helper,"--lecture-guard "+emergency["id"]);Assert(ready.WaitOne(8000),"Recovery guard did not become ready.");
            var process=guard;
            var panel=OnDesktop(desktop,()=>{IntPtr window=IntPtr.Zero;EnumTestWindows((handle,data)=>{uint pid;WindowProcess(handle,out pid);if(pid==process.Id&&IsControlPanel(handle)){window=handle;return false;}return true;},IntPtr.Zero);Assert(window!=IntPtr.Zero,"Control panel was not visible.");Assert(PostMessage(window,0x112,new IntPtr(0xF060),IntPtr.Zero),"SC_CLOSE was not delivered.");return window;});
            Thread.Sleep(200);
            Assert(!guard.HasExited&&!Convert.ToBoolean(Read(file)["stopped"]),"Closing the control panel bypassed Extreme mode.");
            Wait(()=>Read(file).ContainsKey("panelVisible")&&!Convert.ToBoolean(Read(file)["panelVisible"]),1000,"Closing the panel should hide it.");
            var hidden=Read(file);hidden["panelVisible"]=true;hidden["revision"]=Convert.ToDouble(hidden["revision"])+1;Write(file,hidden);
            Wait(()=>IsWindowVisible(panel),1000,"Hidden controls could not be restored.");
            guard.Refresh();Console.WriteLine("Allowlist guard startup snapshot: "+guard.WorkingSet64+" working-set bytes, "+guard.PrivateMemorySize64+" private bytes. Not a sustained benchmark.");
            using(var recovery=Launch(helper,"--recover"))Assert(recovery.WaitForExit(4000),"Independent recovery timed out.");
            Assert(guard.WaitForExit(4000),"Independent recovery left allowlist guard running.");guard.Dispose();guard=null;
        }
        Assert(Convert.ToString(Read(file)["finishReason"])=="recovery","Recovery reason lost.");
        var expanded=session(60000);Write(file,expanded);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\FocusLectureReady-"+expanded["id"])){
            guard=Launch(helper,"--lecture-guard "+expanded["id"]);Assert(ready.WaitOne(8000),"Expanded-window guard did not become ready.");
            string extraFile=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file),"extra-"+Guid.NewGuid().ToString("N")+".json");
            using(var extra=Launch(app,"\""+extraFile+"\""))try{
                IntPtr window=IntPtr.Zero;
                Wait(()=>{if(!System.IO.File.Exists(extraFile))return false;window=new IntPtr(Int64.Parse(Convert.ToString(Read(extraFile)["browserHandle"])));return window!=IntPtr.Zero;},4000,"Additional allowed window did not open.");
                OnDesktop(desktop,()=>{SetForegroundWindow(window);return IntPtr.Zero;});
                Wait(()=>((System.Collections.IEnumerable)Read(file)["workspaceWindows"]).Cast<Dictionary<string,object>>().Any(item=>Convert.ToInt32(item["pid"])==extra.Id),4000,"Additional allowed window was not registered.");
                var tracked=((System.Collections.IEnumerable)Read(file)["workspaceWindows"]).Cast<Dictionary<string,object>>().ToArray();
                Assert(tracked.All(item=>!Convert.ToBoolean(item["wasTopmost"])),"Refreshing allowed windows overwrote original topmost flags.");
                using(var recovery=Launch(helper,"--recover"))Assert(recovery.WaitForExit(4000),"Expanded-window recovery timed out.");
                Assert(guard.WaitForExit(4000),"Expanded-window recovery left restrictions running.");guard.Dispose();guard=null;
                foreach(var item in tracked){var handle=new IntPtr(Int64.Parse(Convert.ToString(item["handle"])));Wait(()=>(GetWindowLong(handle,-20)&8)==0,2000,"Additional window remained always on top after recovery.");}
            }finally{if(!extra.HasExited){extra.Kill();extra.WaitForExit(3000);}}
        }
        Console.WriteLine("Allowlist private desktop passed: ready/health, deadline, pause/resume, panel Close hides without ending Extreme, hidden-panel restore, independent recovery. No input desktop switching or input injection.");
    }
    static IntPtr OnDesktop(IntPtr desktop,Func<IntPtr> action){
        IntPtr result=IntPtr.Zero;Exception failure=null;
        var thread=new Thread(()=>{try{Assert(SetThreadDesktop(desktop),"Cannot inspect test desktop.");result=action();}catch(Exception error){failure=error;}});
        thread.SetApartmentState(ApartmentState.MTA);thread.Start();thread.Join();if(failure!=null)throw failure;return result;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    delegate bool TestWindowCallback(IntPtr window,IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="EnumWindows")] static extern bool EnumTestWindows(TestWindowCallback callback,IntPtr data);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")] static extern uint WindowProcess(IntPtr window,out uint pid);
}
