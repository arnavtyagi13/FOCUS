using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

/// <summary>Temporary desktop covers. Playback keeps its original rendering surface.</summary>
internal sealed class StudyWorkspace : IDisposable {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    readonly List<Form> covers=new List<Form>();
    Dictionary<string,object>[] windows;
    readonly Form controls;
    readonly uint ownPid;
    bool arranged;
    internal static Dictionary<string,object> Describe(Dictionary<string,object> window){
        var copy=new Dictionary<string,object>(window);
        copy["wasTopmost"]=(GetWindowLong(new IntPtr(Int64.Parse(Convert.ToString(window["handle"]))),-20)&8)!=0;
        return copy;
    }
    internal static bool Matches(Dictionary<string,object> window){
        var handle=new IntPtr(Int64.Parse(Convert.ToString(window["handle"])));
        uint pid;LectureTarget.GetWindowThreadProcessId(handle,out pid);
        if(!LectureTarget.IsWindow(handle)||pid!=Convert.ToUInt32(window["pid"]))return false;
        try{using(var process=Process.GetProcessById((int)pid))return process.StartTime.ToUniversalTime().Ticks.ToString()==Convert.ToString(window["started"]);}
        catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch(System.ComponentModel.Win32Exception){return false;}
    }
    internal static void Restore(Dictionary<string,object> session){
        if(session==null||!session.ContainsKey("workspaceWindows"))return;
        foreach(var window in AllowlistSession.Objects(session["workspaceWindows"]))
            if(Matches(window))SetWindowPos(new IntPtr(Int64.Parse(Convert.ToString(window["handle"]))),new IntPtr(Convert.ToBoolean(window["wasTopmost"])?-1:-2),0,0,0,0,0x4013);
    }
    internal StudyWorkspace(Dictionary<string,object> session,Form controls,Action returnToStudy,Action showControls){
        this.controls=controls;windows=AllowlistSession.Objects(session["workspaceWindows"]);
        using(var process=Process.GetCurrentProcess())ownPid=(uint)process.Id;
        try{
            foreach(var screen in Screen.AllScreens){
                var cover=new Cover{Bounds=screen.Bounds};
                var content=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
                content.Controls.Add(new Label{Text="Your study space",AutoSize=true,ForeColor=FocusStyle.Ink,Font=new Font("Segoe UI",20,FontStyle.Bold),Margin=new Padding(0,0,0,16)});
                var back=new FocusButton{Text="Back to study",Width=250,Height=44};
                back.Click+=delegate{returnToStudy();};
                var panel=new FocusButton{Text="Show controls",Quiet=true,Width=250,Height=40};
                panel.Click+=delegate{showControls();};
                content.Controls.Add(back);content.Controls.Add(panel);
                content.Controls.Add(new Label{Text="Safety unlock: hold Ctrl + Alt + Shift + F12 for 8 seconds.",Width=300,Height=48,ForeColor=FocusStyle.Muted,Margin=new Padding(0,16,0,0)});
                cover.Controls.Add(content);
                cover.Shown+=delegate{content.Location=new Point(Math.Max(16,(cover.ClientSize.Width-content.Width)/2),Math.Max(16,(cover.ClientSize.Height-content.Height)/2));};
                covers.Add(cover);cover.Show();
            }
            Raise();
        }catch{Dispose();throw;}
    }
    internal void Raise(){
        IntPtr foreground=LectureTarget.GetForegroundWindow(),root=GetAncestor(foreground,3);uint pid;LectureTarget.GetWindowThreadProcessId(foreground,out pid);
        var active=windows.FirstOrDefault(window=>{var handle=new IntPtr(Int64.Parse(Convert.ToString(window["handle"])));return (handle==foreground||handle==root)&&Matches(window);});
        bool rebuild=!arranged||(pid!=ownPid&&active==null);
        if(rebuild)foreach(var cover in covers)SetWindowPos(cover.Handle,new IntPtr(-1),0,0,0,0,0x13);
        // Always reserve the control window's position, including while hidden.
        SetWindowPos(controls.Handle,new IntPtr(-1),0,0,0,0,0x13);
        if(rebuild)foreach(var window in windows.OrderBy(window=>window==active?1:0))
            if(Matches(window))SetWindowPos(new IntPtr(Int64.Parse(Convert.ToString(window["handle"]))),controls.Handle,0,0,0,0,0x4013);
        arranged=true;
    }
    internal bool Contains(IntPtr window){
        IntPtr root=GetAncestor(window,3);
        return windows.Any(item=>{var handle=new IntPtr(Int64.Parse(Convert.ToString(item["handle"])));return (window==handle||root==handle)&&Matches(item);});
    }
    internal bool HasLiveWindow{get{return windows.Any(Matches);}}
    internal void Update(Dictionary<string,object> session){windows=AllowlistSession.Objects(session["workspaceWindows"]);arranged=false;Raise();}
    public void Dispose(){
        foreach(Cover cover in covers){cover.AllowClosing=true;cover.Close();cover.Dispose();}
        covers.Clear();
    }
    sealed class Cover:Form{
        internal bool AllowClosing;
        internal Cover(){
            Text="Focus study space";FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;BackColor=FocusStyle.Background;
            FormClosing+=(sender,args)=>{if(!AllowClosing&&args.CloseReason==CloseReason.UserClosing)args.Cancel=true;};
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override void WndProc(ref Message message){
            if(message.Msg==0x21){message.Result=new IntPtr(1);return;}
            base.WndProc(ref message);
        }
    }
}
