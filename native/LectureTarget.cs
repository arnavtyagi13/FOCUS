using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>Binds a session to the foreground browser window, not a process-name guess.</summary>
internal static class LectureTarget {
    internal delegate bool WindowCallback(IntPtr window,IntPtr parameter);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(WindowCallback callback,IntPtr parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    internal static Dictionary<string,object> Capture() {
        IntPtr handle=GetForegroundWindow(); uint pid; GetWindowThreadProcessId(handle,out pid);
        using(var process=Process.GetProcessById((int)pid)) {
            if(process.ProcessName!="chrome" && process.ProcessName!="msedge")
                throw new Exception("Click Start from the YouTube lecture in Chrome or Edge.");
            return new Dictionary<string,object>{{"ok",true},{"browserHandle",handle.ToInt64().ToString()},
                {"browserPid",pid},{"browserStarted",process.StartTime.ToUniversalTime().Ticks.ToString()},
                {"browserWasTopmost",(GetWindowLong(handle,-20)&8)!=0}};
        }
    }
    internal static bool Matches(Dictionary<string,object> session, bool requireForeground) {
        try {
            var handle=new IntPtr(Int64.Parse(Convert.ToString(session["browserHandle"])));
            uint pid; GetWindowThreadProcessId(handle,out pid);
            if(!IsWindow(handle) || pid!=Convert.ToUInt32(session["browserPid"]) || (requireForeground&&GetForegroundWindow()!=handle))return false;
            using(var process=Process.GetProcessById((int)pid))return (process.ProcessName=="chrome"||process.ProcessName=="msedge")&&process.StartTime.ToUniversalTime().Ticks.ToString()==Convert.ToString(session["browserStarted"]);
        } catch {return false;}
    }
    internal static void Release(Dictionary<string,object> session){
        if(!Matches(session,false))return;
        if(!session.ContainsKey("browserWasTopmost")||!Convert.ToBoolean(session["browserWasTopmost"]))SetWindowPos(new IntPtr(Int64.Parse(Convert.ToString(session["browserHandle"]))),new IntPtr(-2),0,0,0,0,0x13);
    }
}
