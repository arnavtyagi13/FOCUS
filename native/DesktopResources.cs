using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>Visible desktop resources and verifiable browser-window identities.</summary>
internal static class DesktopResources {
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr desktop,int index,StringBuilder text,int size,out int needed);
    static string DesktopName(IntPtr desktop){
        var text=new StringBuilder(256);int needed;
        return desktop!=IntPtr.Zero&&GetUserObjectInformation(desktop,2,text,512,out needed)?text.ToString():"unavailable";
    }
    internal static string CurrentDesktop(){return DesktopName(GetThreadDesktop(GetCurrentThreadId()));}
    internal static string InputDesktop(){
        var desktop=OpenInputDesktop(0,false,1);
        try{return DesktopName(desktop);}finally{if(desktop!=IntPtr.Zero)CloseDesktop(desktop);}
    }
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int count);
    internal static Dictionary<string,object>[] Windows(Func<string,bool> includeTitle=null) {
        var result=new List<Dictionary<string,object>>();
        LectureTarget.EnumWindows((window,data)=>{
            if(!LectureTarget.IsWindowVisible(window))return true;
            var title=new StringBuilder(1024);LectureTarget.GetWindowText(window,title,title.Capacity);
            if(title.Length==0||(includeTitle!=null&&!includeTitle(title.ToString())))return true;
            uint pid;LectureTarget.GetWindowThreadProcessId(window,out pid);
            try {using(var p=Process.GetProcessById((int)pid)){
                string path=p.MainModule.FileName;
                var kind=new StringBuilder(256);GetClassName(window,kind,kind.Capacity);
                result.Add(new Dictionary<string,object>{{"handle",window.ToInt64().ToString()},{"pid",pid},{"started",p.StartTime.ToUniversalTime().Ticks.ToString()},{"path",path},{"name",p.ProcessName},{"title",title.ToString()},{"class",kind.ToString()},{"toolWindow",(GetWindowLong(window,-20)&0x80)!=0},{"owned",GetWindow(window,4)!=IntPtr.Zero}});
            }}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}catch(ArgumentException){}
            return true;
        },IntPtr.Zero);
        return result.ToArray();
    }

    internal static bool IsStudyApp(Dictionary<string,object> window){
        string name=Convert.ToString(window["name"]).ToLowerInvariant();
        return !Browser(Convert.ToString(window["path"]))&&!new[]{"focus","focus desktop","focushost","textinputhost","shellexperiencehost","startmenuexperiencehost","searchhost","systemsettings","lockapp","dwm","ctfmon","sihost"}.Contains(name)
            &&!new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd"}.Contains(Convert.ToString(window["class"]))
            &&!Convert.ToBoolean(window["toolWindow"])&&!Convert.ToBoolean(window["owned"]);
    }

    internal static bool Browser(string path) {
        return new[]{"chrome","chrome_proxy","msedge","msedge_proxy","firefox","brave","opera"}.Contains(Path.GetFileNameWithoutExtension(path).ToLowerInvariant());
    }

    internal static Dictionary<string,object> Bind(string token) {
        Guid id;if(!Guid.TryParse(token,out id))throw new Exception("Invalid browser-window marker.");
        string marker="[Focus:"+id.ToString()+"]";
        var found=Windows(title=>title.StartsWith(marker,StringComparison.Ordinal)).FirstOrDefault(w=>new[]{"chrome","msedge"}.Contains(Convert.ToString(w["name"])));
        if(found==null)throw new Exception("The browser window has not acknowledged its marker yet.");
        return new Dictionary<string,object>{{"ok",true},{"browserHandle",found["handle"]},{"browserPid",found["pid"]},{"browserStarted",found["started"]}};
    }
}
