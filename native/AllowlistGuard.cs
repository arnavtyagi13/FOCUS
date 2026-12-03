using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>Foreground access control. Selected apps can switch normally; no page layout changes.</summary>
internal sealed class AllowlistGuard : Form {
    delegate void WinEvent(IntPtr hook,uint kind,IntPtr window,int objectId,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("wtsapi32.dll",SetLastError=true)] static extern bool WTSRegisterSessionNotification(IntPtr window,uint flags);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr window);
    readonly Func<Dictionary<string,object>> snapshot;
    readonly Func<string,Dictionary<string,object>> control;
    readonly Action<string> stop;
    readonly HashSet<string> apps;
    readonly Dictionary<string,object>[] browsers;
    readonly string id;
    readonly int ownPid;
    readonly LecturePolicy.Lifetime lifetime;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer tick=new Timer{Interval=100};
    readonly Label time=new Label{Left=16,Top=8,Width=175,Height=48,Font=new Font("Georgia",27,FontStyle.Regular)};
    readonly Label mode=new Label{Left=202,Top=21,Width=96,Height=24,TextAlign=ContentAlignment.MiddleRight,ForeColor=FocusStyle.Accent,Font=new Font("Segoe UI",9,FontStyle.Bold)};
    readonly Label status=new Label{Left=16,Top=160,Width=282,Height=42,ForeColor=FocusStyle.Muted};
    readonly Button pause,hide,end,cancelExit,recovery;
    readonly TextBox confirmation=new TextBox{Left=16,Top=121,Width=90,Visible=false};
    readonly ToolTip tips=new ToolTip();
    Dictionary<string,object> state;
    LectureShortcutFilter filter;
    StudyWorkspace workspace;
    readonly bool useWorkspace=Environment.GetEnvironmentVariable("FOCUS_STUDY_WORKSPACE")!="0";
    double lastWorkspaceRaise=-1;
    WinEvent onForeground,onWindowShown;
    IntPtr eventHook,windowHook,lastAllowed,verifiedWindow;
    bool updatingWorkspace;
    uint verifiedPid;double verifiedAt=-5;
    double lastRead=-1,lastPulse=-3,heldAt=-1,violationAt=-1;
    bool finishing;
    bool addressHotkeys;
    bool sessionNotifications,workstationLocked;
    bool sleeping,endingWindows;
    double unlockedAt=-10;

    protected override void WndProc(ref Message message){
        // Show without stealing lecture focus at startup, but accept the first
        // click on a control instead of using it only to activate the panel.
        if(message.Msg==0x21){message.Result=new IntPtr(1);return;}
        if(message.Msg==0x2B1){
            if(message.WParam.ToInt32()==7){workstationLocked=true;violationAt=-1;heldAt=-1;PauseForSystem(1,true);}
            if(message.WParam.ToInt32()==8){workstationLocked=false;unlockedAt=clock.Elapsed.TotalSeconds;violationAt=-1;PauseForSystem(1,false);}
        }
        if(message.Msg==0x218){
            if(message.WParam.ToInt32()==4){sleeping=true;PauseForSystem(2,true);}
            if(message.WParam.ToInt32()==7||message.WParam.ToInt32()==18){sleeping=false;unlockedAt=clock.Elapsed.TotalSeconds;PauseForSystem(2,false);}
        }
        if(message.Msg==0x11){endingWindows=true;PauseForSystem(4,true);message.Result=new IntPtr(1);return;}
        if(message.Msg==0x16){
            if(message.WParam!=IntPtr.Zero){FocusHost.SystemPause(id,4,true,true);Finish("shutdown");return;}
            endingWindows=false;PauseForSystem(4,false);
        }
        // Reserved address shortcuts are consumed without changing window focus.
        if(message.Msg==0x312 && (message.WParam.ToInt32()==1||message.WParam.ToInt32()==2))return;
        base.WndProc(ref message);
    }
    void PauseForSystem(int cause,bool pause){
        Act(()=>{
            if(pause)lifetime.Update(true,Number(state,"endsAt"),Now());
            var next=FocusHost.SystemPause(id,cause,pause);
            if(next!=null)Apply(next);
        });
    }
    Exception failure;
    string reason="guard-closed",lastError;
    static double Now(){return (DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;}
    static double Number(Dictionary<string,object> value,string key){return value.ContainsKey(key)&&value[key]!=null?Convert.ToDouble(value[key]):0;}
    protected override bool ShowWithoutActivation{get{return true;}}

    AllowlistGuard(Dictionary<string,object> initial,Func<Dictionary<string,object>> snapshot,Action<string> stop,Func<string,Dictionary<string,object>> control,bool preview=false) {
        this.snapshot=snapshot;this.stop=stop;this.control=control;state=initial;id=Convert.ToString(initial["id"]);
        using(var p=Process.GetCurrentProcess())ownPid=p.Id;
        apps=new HashSet<string>(((System.Collections.IEnumerable)initial["allowedApps"]).Cast<object>().Select(Convert.ToString),StringComparer.OrdinalIgnoreCase);
        browsers=AllowlistSession.Objects(initial["browserWindows"]);
        lifetime=new LecturePolicy.Lifetime(Number(initial,"endsAt"),Now());
        Text="Focus controls";ClientSize=new Size(314,246);FormBorderStyle=FormBorderStyle.FixedToolWindow;
        ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        Location=new Point(Screen.PrimaryScreen.WorkingArea.Right-334,Screen.PrimaryScreen.WorkingArea.Top+24);
        BackColor=FocusStyle.Background;ForeColor=FocusStyle.Ink;Font=new Font("Segoe UI",9);
        pause=Button("Pause timer",16,72,135);hide=Button("Hide · Ctrl+Shift+F",163,72,135);
        end=Button("End session",16,116,282);recovery=Button("Emergency · hold 8s",16,206,282);
        cancelExit=Button("Cancel exit request",16,160,282);cancelExit.Visible=false;
        Controls.AddRange(new Control[]{time,mode,pause,hide,end,cancelExit,confirmation,status,recovery});
        cancelExit.Click+=delegate{Act(()=>Apply((Dictionary<string,object>)control("cancelExit")["session"]));};
        pause.Click+=delegate{Act(ToggleTimer);};
        hide.Click+=delegate{Act(HidePanel);};
        FormClosing+=(sender,args)=>{if(!finishing&&args.CloseReason==CloseReason.UserClosing){args.Cancel=true;Act(HidePanel);}};
        end.Click+=delegate{Act(()=>{
            bool ready=Number(state,"exitAt")>0&&Now()>=Number(state,"exitAt");
            if(ready&&Convert.ToString(state["level"])=="hard"&&confirmation.Text!="END")throw new Exception("Type END to confirm.");
            // Confirmation is supplied only after the deliberate delay.
            var message=new Dictionary<string,object>{{"command",ready?"finish":"requestExit"},{"id",id},{"confirmation",confirmation.Text}};
            var result=FocusHost.DesktopRequest(message);Apply((Dictionary<string,object>)result["session"]);
        });};
        recovery.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){heldAt=clock.Elapsed.TotalSeconds;recovery.Capture=true;}};
        recovery.MouseUp+=delegate{heldAt=-1;};recovery.MouseCaptureChanged+=delegate{if(!recovery.Capture)heldAt=-1;};
        tips.SetToolTip(recovery,"Independent safety: hold Ctrl + Alt + Shift + F12 for 8 seconds. Safety recovery has no daily limit.");
        Paint+=delegate(object sender,PaintEventArgs args){using(var pen=new Pen(FocusStyle.Border))args.Graphics.DrawLine(pen,16,62,298,62);};
        Shown+=delegate{if(preview)RenderState();else Start();};tick.Tick+=delegate{Check();};FormClosed+=delegate{Cleanup();};
    }

    Button Button(string text,int x,int y,int width){return new FocusButton{Quiet=true,Text=text,Left=x,Top=y,Width=width,Height=33,Font=new Font("Segoe UI",9),TabStop=true};}
    void Act(Action action){lastError=null;try{action();}catch(Exception error){lastError=error.Message;status.Text=lastError;tips.SetToolTip(status,error.Message);}}
    void HidePanel(){Apply((Dictionary<string,object>)control("hidePanel")["session"]);}
    void ToggleTimer(){
        bool paused=Number(state,"timerPausedAt")>0;
        // Protect the local deadline while the authoritative pause is being committed.
        if(!paused)lifetime.Update(true,Number(state,"endsAt"),Now());
        try{Apply((Dictionary<string,object>)control(paused?"resumeLecture":"pauseLecture")["session"]);}
        finally{lifetime.Update(Number(state,"timerPausedAt")>0,Number(state,"endsAt"),Now());}
    }
    void Apply(Dictionary<string,object> next){
        if(next==null||Convert.ToString(next["id"])!=id){Finish("session-replaced");return;}
        if(Number(next,"revision")<Number(state,"revision"))return;
        state=next;lifetime.Update(Number(state,"timerPausedAt")>0,Number(state,"endsAt"),Now());
        if(Convert.ToBoolean(state["stopped"])){Finish(Convert.ToString(state.ContainsKey("finishReason")?state["finishReason"]:"stopped"));return;}
        bool visible=!state.ContainsKey("panelVisible")||Convert.ToBoolean(state["panelVisible"]);
        if(Visible!=visible){if(!visible)heldAt=-1;Visible=visible;}
    }

    bool Allowed(IntPtr window){
        if(window==IntPtr.Zero||!LectureTarget.IsWindow(window))return false;
        uint pid;LectureTarget.GetWindowThreadProcessId(window,out pid);if(pid==ownPid)return true;
        if(window==verifiedWindow&&pid==verifiedPid&&clock.Elapsed.TotalSeconds-verifiedAt<1.5)return true;
        IntPtr owner=GetAncestor(window,3);
        if(browsers.Any(b=>(Convert.ToString(b["browserHandle"])==window.ToInt64().ToString()||Convert.ToString(b["browserHandle"])==owner.ToInt64().ToString())&&LectureTarget.Matches(b,false))){verifiedWindow=window;verifiedPid=pid;verifiedAt=clock.Elapsed.TotalSeconds;return true;}
        bool allowed=AllowedApp(pid);
        if(!allowed&&owner!=window){uint ownerPid;LectureTarget.GetWindowThreadProcessId(owner,out ownerPid);allowed=AllowedApp(ownerPid);}
        if(allowed){verifiedWindow=window;verifiedPid=pid;verifiedAt=clock.Elapsed.TotalSeconds;}return allowed;
    }
    bool AllowedApp(uint pid){
        try{using(var p=Process.GetProcessById((int)pid))return apps.Contains(p.MainModule.FileName)&&!DesktopResources.Browser(p.MainModule.FileName);}
        catch(System.ComponentModel.Win32Exception){return false;}catch(InvalidOperationException){return false;}catch(ArgumentException){return false;}
    }

    IntPtr Fallback(){
        var browser=browsers.FirstOrDefault(b=>LectureTarget.Matches(b,false));
        if(browser!=null)return new IntPtr(Int64.Parse(Convert.ToString(browser["browserHandle"])));
        var app=DesktopResources.Windows().FirstOrDefault(w=>apps.Contains(Convert.ToString(w["path"])));
        return app==null?IntPtr.Zero:new IntPtr(Int64.Parse(Convert.ToString(app["handle"])));
    }

    void Enforce(){
        if(finishing||workstationLocked||sleeping||endingWindows)return;
        IntPtr current=LectureTarget.GetForegroundWindow();
        if(Allowed(current)){
            uint pid;LectureTarget.GetWindowThreadProcessId(current,out pid);
            if(pid!=ownPid)TrackWindow(current);
            if(current!=Handle)lastAllowed=current;violationAt=-1;return;
        }
        if(workspace!=null){workspace.Raise();return;}
        if(!Allowed(lastAllowed))lastAllowed=Fallback();
        if(lastAllowed==IntPtr.Zero){Finish("allowed-resources-closed");return;}
        bool firstAttempt=violationAt<0;
        if(firstAttempt)violationAt=clock.Elapsed.TotalSeconds;
        SetForegroundWindow(lastAllowed);
        if(Allowed(LectureTarget.GetForegroundWindow())){violationAt=-1;return;}
        if(firstAttempt){
            if(browsers.Any(b=>Convert.ToString(b["browserHandle"])==lastAllowed.ToInt64().ToString()))
                FocusHost.RequestBrowserFocus(id,lastAllowed);
        }
        // Report failure instead of claiming protection while Windows refuses it.
        if(clock.Elapsed.TotalSeconds-violationAt>1.5)Finish("window-switch-failed");
    }

    void TrackWindow(IntPtr window){
        if(workspace==null||updatingWorkspace||finishing||workspace.Contains(window)||lifetime.Expired(Now()))return;
        updatingWorkspace=true;
        try{
            Apply(FocusHost.PrepareWorkspace(id));if(finishing)return;
            filter.UpdateAllowedWindows(AllowlistSession.Objects(state["workspaceWindows"]).Select(item=>new IntPtr(Int64.Parse(Convert.ToString(item["handle"])))).ToArray());
            workspace.Update(state);
        }catch{if(lifetime.Expired(Now()))Finish("timer");else throw;}
        finally{updatingWorkspace=false;}
    }

    void Start(){
        try{
            lastAllowed=Fallback();if(lastAllowed==IntPtr.Zero)throw new Exception("Open a selected app or browser page before starting.");
            if(!WTSRegisterSessionNotification(Handle,0))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Windows session monitoring did not start.");
            sessionNotifications=true;
            bool exactPagesOnly=AllowlistSession.Objects(state["allowedResources"]).All(resource=>Convert.ToString(resource["kind"])=="url");
            if(apps.Count==0 && browsers.Length==1 && exactPagesOnly){
                if(!RegisterHotKey(Handle,1,0x4002,0x4C))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Windows could not reserve Ctrl+L.");
                addressHotkeys=true;
                if(!RegisterHotKey(Handle,2,0x4001,0x44))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Windows could not reserve Alt+D.");
            }
            if(useWorkspace)Apply(FocusHost.PrepareWorkspace(id));
            var allowedWindows=useWorkspace?AllowlistSession.Objects(state["workspaceWindows"]).Select(window=>new IntPtr(Int64.Parse(Convert.ToString(window["handle"])))).ToArray():null;
            filter=new LectureShortcutFilter(lifetime,ReleaseFromInputThread,true,true,apps.Count==0 && browsers.Length==1,exactPagesOnly,true,allowedWindows);
            if(useWorkspace)workspace=new StudyWorkspace(state,this,
                ()=>{var target=Fallback();if(IsIconic(target))ShowWindow(target,9);workspace.Raise();SetForegroundWindow(target);},
                ()=>Apply((Dictionary<string,object>)control("showPanel")["session"]));
            onForeground=(hook,kind,window,obj,child,thread,stamp)=>{try{Enforce();}catch(Exception error){failure=error;Finish("guard-error");}};
            eventHook=SetWinEventHook(3,3,IntPtr.Zero,onForeground,0,0,2);
            if(eventHook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Windows focus monitoring did not start.");
            if(workspace!=null){
                onWindowShown=(hook,kind,window,obj,child,thread,stamp)=>{
                    if(obj!=0||child!=0||GetAncestor(window,2)!=window||!LectureTarget.IsWindowVisible(window))return;
                    try{if(Allowed(window))TrackWindow(window);}catch(Exception error){failure=error;Finish("guard-error");}
                };
                windowHook=SetWinEventHook(0x8002,0x8002,IntPtr.Zero,onWindowShown,0,0,2);
                if(windowHook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Windows app-window monitoring did not start.");
            }
            control("guardPulse");tick.Start();
            using(var ready=System.Threading.EventWaitHandle.OpenExisting(LecturePolicy.ReadyEvent(id)))ready.Set();
        }catch(Exception error){failure=error;Finish("guard-error");}
    }

    void Check(){
        try{
            filter.MarkUiResponsive();
            if(workspace!=null && clock.Elapsed.TotalSeconds-lastWorkspaceRaise>.5){
                lastWorkspaceRaise=clock.Elapsed.TotalSeconds;workspace.Raise();
            }
            if(filter.ToggleRequested){filter.ToggleRequested=false;Apply((Dictionary<string,object>)control("showPanel")["session"]);}
            if(lifetime.Expired(Now())){Finish("timer");return;}
            Enforce();if(finishing)return;
            if(clock.Elapsed.TotalSeconds-lastRead>=.5){lastRead=clock.Elapsed.TotalSeconds;Apply(snapshot());if(finishing)return;if(workspace!=null&&!workspace.HasLiveWindow){Finish("allowed-resources-closed");return;}}
            if(clock.Elapsed.TotalSeconds-lastPulse>=2){
                lastPulse=clock.Elapsed.TotalSeconds;if(!filter.Responsive){Finish("guard-unresponsive");return;}
                var clients=(Dictionary<string,object>)state["browserLastSeen"];
                if(!workstationLocked && !sleeping && !endingWindows && clock.Elapsed.TotalSeconds-unlockedAt>10 && clients.Values.Any(value=>Now()-Convert.ToDouble(value)>10000)){Finish("browser-connection-lost");return;}
                var health=control("guardPulse");
                if(health.ContainsKey("emergencyRemaining")){int left=Convert.ToInt32(health["emergencyRemaining"]);recovery.Enabled=left>0;recovery.Text=health.ContainsKey("quotaIssue")&&!String.IsNullOrEmpty(Convert.ToString(health["quotaIssue"]))?"Quota unavailable · use safety key":"Emergency · hold 8s · "+left+" left today";}
            }
            if(heldAt>=0&&clock.Elapsed.TotalSeconds-heldAt>=8){heldAt=-1;Act(()=>{control("voluntaryEmergency");Finish("voluntary-emergency");});}
            RenderState();
        }catch(Exception error){failure=error;Finish("guard-error");}
    }

    void RenderState(){
        double seconds=Number(state,"timerPausedAt")>0?Number(state,"remainingMs")/1000:(Number(state,"endsAt")-Now())/1000;
        int remaining=Math.Max(0,(int)Math.Ceiling(seconds));time.Text=(remaining/60).ToString("00")+":"+(remaining%60).ToString("00");
        string level=Convert.ToString(state["level"]);mode.Text=Char.ToUpperInvariant(level[0])+level.Substring(1)+" mode";
        pause.Text=Number(state,"timerPausedAt")>0?"Resume timer":"Pause timer";
        bool ready=Number(state,"exitAt")>0&&Now()>=Number(state,"exitAt");
        bool pending=Number(state,"exitAt")>0;
        cancelExit.Visible=pending;
        status.Top=pending?198:160;recovery.Top=pending?244:206;
        int height=pending?284:246;if(ClientSize.Height!=height)ClientSize=new Size(314,height);
        if(!pending)confirmation.Clear();
        confirmation.Visible=ready&&level=="hard";end.Left=confirmation.Visible?116:16;end.Width=confirmation.Visible?182:282;
        end.Enabled=level!="extreme"&&(Number(state,"exitAt")==0||ready);
        end.Text=level=="extreme"?"Extreme · until timer ends":ready?"Confirm end session":Number(state,"exitAt")>0?"Exit in "+Math.Ceiling((Number(state,"exitAt")-Now())/1000)+"s":"End session early";
        status.Text=lastError??(ready&&level=="hard"?"Type END in the box, then confirm.":Number(state,"timerPausedAt")>0?"Timer paused · restrictions remain active":"Only your chosen apps and pages are available.");
    }

    internal static void Render(string path,bool pending){
        var sample=new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"level","hard"},{"endsAt",Now()+25*60000},{"allowedApps",new string[0]},{"browserWindows",new object[0]},{"exitAt",pending?(object)(Now()+5*60000):null}};
        using(var form=new AllowlistGuard(sample,()=>sample,reason=>{},command=>new Dictionary<string,object>(),true)){
            form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);form.Show();Application.DoEvents();
            using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(path);}form.finishing=true;form.Close();
        }
    }

    void Finish(string why){if(finishing)return;finishing=true;reason=why;Close();}
    void ReleaseFromInputThread(string why){
        System.Threading.ThreadPool.QueueUserWorkItem(_=>{
            try{stop(why);}catch{}
            StudyWorkspace.Restore(state);
            // A stalled UI cannot run cleanup. Ending this guard process releases
            // its hooks, hotkeys and windows through Windows itself.
            if(why=="controls-unresponsive"){Environment.Exit(1);return;}
            try{BeginInvoke(new Action(()=>Finish(why)));}catch(InvalidOperationException){}
        });
    }
    void Cleanup(){
        if(workspace!=null)workspace.Dispose();
        StudyWorkspace.Restore(state);
        if(sessionNotifications)WTSUnRegisterSessionNotification(Handle);
        if(addressHotkeys){
            UnregisterHotKey(Handle,1);
            UnregisterHotKey(Handle,2);
        }
        tick.Stop();
        tick.Dispose();
        if(eventHook!=IntPtr.Zero)UnhookWinEvent(eventHook);
        if(windowHook!=IntPtr.Zero)UnhookWinEvent(windowHook);
        if(filter!=null)filter.Dispose();
        tips.Dispose();
        try{
            if(failure!=null)FocusHost.StopLecture(id,reason,failure.ToString());
            else stop(reason);
        }catch{
            // Input filtering and hotkey reservations have already been removed.
        }
    }
    internal static void Run(Dictionary<string,object> session,Func<Dictionary<string,object>> snapshot,Action<string> stop,Func<string,Dictionary<string,object>> control){Application.EnableVisualStyles();using(var form=new AllowlistGuard(session,snapshot,stop,control)){
        Application.Run(form);
        if(form.reason=="window-switch-failed"||form.reason=="restriction-failed"||form.reason=="browser-connection-lost"||form.reason=="guard-error")
        {
            string detail=form.reason=="window-switch-failed"?"Windows could not bring your study window back.":form.reason=="browser-connection-lost"?"The browser stopped checking in.":"Focus could not verify protection.";
            if(form.reason=="restriction-failed" && form.state.ContainsKey("lastIssue") && !String.IsNullOrWhiteSpace(Convert.ToString(form.state["lastIssue"])))detail=Convert.ToString(form.state["lastIssue"]);
            MessageBox.Show(detail+"\n\nYour timer stopped and your laptop is unlocked.","Focus session ended early",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }}
}
