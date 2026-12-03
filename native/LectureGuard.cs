using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.IO;
using System.Threading;
using System.Windows.Forms;

/// <summary>Temporary, user-level restriction. Nothing is written to Windows policy or registry.</summary>
internal sealed class LectureGuard : Form {
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    readonly Dictionary<string,object> initial;
    readonly Func<Dictionary<string,object>> snapshot;
    readonly Action<string> stop;
    readonly Func<string,Dictionary<string,object>> command;
    FileSystemWatcher clockWatcher;
    int readingClock;
    readonly object clockGate=new object();double clockRevision=-1;
    readonly IntPtr target;
    readonly int processId;
    readonly LecturePolicy.Lifetime lifetime;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=100};
    readonly List<Form> covers=new List<Form>();
    readonly Stopwatch clock=Stopwatch.StartNew();
    LectureShortcutFilter filter;
    bool wasTopmost,finishing,targetModified;
    double heldSince=-1,lastCheck,lastPulse;
    string reason="guard-closed";
    readonly ToolTip recoveryTip=new ToolTip();
    readonly Button recover=new Button{Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,ForeColor=Color.FromArgb(226,232,240),BackColor=Color.FromArgb(25,31,43),Text="Emergency · hold 8s",Font=new Font("Segoe UI",9),TabStop=false};
    static double Now(){return (DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;}
    static double Number(Dictionary<string,object>s,string key){return s!=null&&s.ContainsKey(key)&&s[key]!=null?Convert.ToDouble(s[key]):0;}
    static string Value(Dictionary<string,object>s,string key){return s!=null&&s.ContainsKey(key)?Convert.ToString(s[key]):"";}
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
    LectureGuard(Dictionary<string,object> session,Func<Dictionary<string,object>> snapshot,Action<string> stop,Func<string,Dictionary<string,object>> command) {
        using(var process=Process.GetCurrentProcess())processId=process.Id;
        initial=session;this.snapshot=snapshot;this.stop=stop;this.command=command;
        target=new IntPtr(Int64.Parse(Value(session,"browserHandle")));
        lifetime=new LecturePolicy.Lifetime(Number(session,"endsAt"),Now());
        var screen=Screen.FromHandle(target);
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        Bounds=new Rectangle(screen.Bounds.Left+16,screen.Bounds.Top+16,178,34);BackColor=Color.FromArgb(25,31,43);
        recover.FlatAppearance.BorderSize=0;Controls.Add(recover);
        recover.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){heldSince=clock.Elapsed.TotalSeconds;recover.Capture=true;}};
        recover.MouseUp+=(s,e)=>{heldSince=-1;recover.Text="Emergency · hold 8s";};
        recover.MouseCaptureChanged+=(s,e)=>{if(!recover.Capture)heldSince=-1;};
        Shown+=(s,e)=>StartGuard();timer.Tick+=(s,e)=>Tick();
        FormClosed+=(s,e)=>Cleanup();
    }
    void Finish(string why){if(finishing)return;finishing=true;reason=why;Close();}
    void StartGuard(){
        try {
            var live=snapshot();if(live==null||Value(live,"id")!=Value(initial,"id")||Value(live,"stopped")=="True")throw new Exception("The lecture start was cancelled.");
            if(!LectureTarget.Matches(initial,false))throw new Exception("The selected browser window is no longer available.");
            wasTopmost=(GetWindowLong(target,-20)&8)!=0;
            targetModified=SetWindowPos(target,new IntPtr(-1),0,0,0,0,0x13);
            if(!targetModified)throw new Exception("Windows could not protect the lecture window.");
            // Other monitors cannot become an alternate workspace during the lecture.
            var targetScreen=Screen.FromHandle(target);
            foreach(var screen in Screen.AllScreens)if(screen.DeviceName!=targetScreen.DeviceName){
                var cover=new Cover{Bounds=screen.Bounds};covers.Add(cover);cover.Show();
            }
            filter=new LectureShortcutFilter(lifetime,why=>ThreadPool.QueueUserWorkItem(_=>{try{stop(why);}catch{}try{if(!IsDisposed)BeginInvoke(new Action(()=>Finish(why)));}catch(InvalidOperationException){}}));
            clockWatcher=new FileSystemWatcher(Path.GetDirectoryName(FocusHost.LectureStatePath),"session.json"){NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName};
            clockWatcher.Changed+=(s,e)=>UpdateClock();clockWatcher.Renamed+=(s,e)=>UpdateClock();clockWatcher.EnableRaisingEvents=true;UpdateClock();
            timer.Start();SetForegroundWindow(target);command("guardPulse");
            try{using(var ready=System.Threading.EventWaitHandle.OpenExisting(LecturePolicy.ReadyEvent(Value(initial,"id"))))ready.Set();}catch(System.Threading.WaitHandleCannotBeOpenedException){/* Direct test/recovery guards have no startup waiter. */}
        } catch {Finish("guard-error");}
    }
    void Tick(){
        try {
            if(filter!=null&&filter.ToggleRequested){filter.ToggleRequested=false;command("showPanel");}
            if(lifetime.Expired(Now())){Finish("timer");return;}
            if(clock.Elapsed.TotalSeconds-lastPulse>=2){
                lastPulse=clock.Elapsed.TotalSeconds;
                if(filter==null||!filter.Responsive){Finish("guard-unresponsive");return;}
                if((GetWindowLong(target,-20)&8)==0&&!SetWindowPos(target,new IntPtr(-1),0,0,0,0,0x13)){Finish("guard-error");return;}
                command("guardPulse");
            }
            if(heldSince>=0){double remaining=LecturePolicy.EmergencyHoldSeconds-(clock.Elapsed.TotalSeconds-heldSince);if(remaining<=0){heldSince=-1;try{command("voluntaryEmergency");Finish("voluntary-emergency");}catch(Exception error){recover.Text="Exit unavailable · safety key";recoveryTip.SetToolTip(recover,error.Message);}return;}recover.Text="Keep holding · "+Math.Ceiling(remaining)+"s";}
            if(clock.Elapsed.TotalSeconds-lastCheck>=1){
                lastCheck=clock.Elapsed.TotalSeconds;var state=snapshot();
                if(state!=null){ApplyClock(state);bool show=!state.ContainsKey("panelVisible")||Convert.ToBoolean(state["panelVisible"]);if(Visible!=show){if(!show)heldSince=-1;Visible=show;}}
                if(state==null||Value(state,"id")!=Value(initial,"id")||Value(state,"stopped")=="True"){Finish("stopped");return;}
                if(Now()-Number(state,"lastBrowserAt")>LecturePolicy.BrowserTimeoutSeconds*1000){Finish("browser-connection-lost");return;}
                if(!LectureTarget.Matches(initial,false)){Finish("browser-closed");return;}
            }
            var foreground=LectureTarget.GetForegroundWindow();uint pid;LectureTarget.GetWindowThreadProcessId(foreground,out pid);
            if(foreground!=target&&pid!=(uint)processId)SetForegroundWindow(target);
        }catch{Finish("guard-error");}
    }
    void ApplyClock(Dictionary<string,object> state){lock(clockGate){double revision=Number(state,"revision");if(revision<clockRevision)return;clockRevision=revision;lifetime.Update(Number(state,"timerPausedAt")>0,Number(state,"endsAt"),Now());}}
    void UpdateClock(){if(Interlocked.CompareExchange(ref readingClock,1,0)!=0)return;try{var state=snapshot();if(state!=null&&Value(state,"id")==Value(initial,"id")){ApplyClock(state);if(Value(state,"stopped")=="True"&&!IsDisposed)BeginInvoke(new Action(()=>Finish("stopped")));}}catch{}finally{Interlocked.Exchange(ref readingClock,0);}}
    void Cleanup(){
        timer.Stop();timer.Dispose();recoveryTip.Dispose();if(filter!=null)filter.Dispose();
        if(clockWatcher!=null)clockWatcher.Dispose();
        foreach(var cover in covers){cover.Close();cover.Dispose();}
        if(targetModified&&LectureTarget.Matches(initial,false)&&!wasTopmost)SetWindowPos(target,new IntPtr(-2),0,0,0,0,0x13);
        try{stop(reason);}catch{/* The input hook is already removed even if storage is unavailable. */}
    }
    internal static void Run(Dictionary<string,object> session,Func<Dictionary<string,object>> snapshot,Action<string> stop,Func<string,Dictionary<string,object>> command){
        if(session==null)return;
        Application.EnableVisualStyles();
        using(var guard=new LectureGuard(session,snapshot,stop,command))Application.Run(guard);
    }
    sealed class Cover:Form {
        internal Cover(){FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;BackColor=Color.FromArgb(13,18,28);Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.FromArgb(148,163,184),Font=new Font("Segoe UI",15),Text="Your lecture has your attention.\n\nEmergency recovery: hold Ctrl + Alt + Shift + F12 for 8 seconds."});}
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
    }
}
