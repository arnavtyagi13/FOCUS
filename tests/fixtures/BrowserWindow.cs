using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
internal static class BrowserWindow {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [STAThread] static void Main(string[] args){
        using(var form=new Form{Text="Disposable lecture window",Width=800,Height=600}){
            Action save=delegate{using(var process=Process.GetCurrentProcess()){var data=new Dictionary<string,object>{{"browserHandle",form.Handle.ToInt64().ToString()},{"browserPid",process.Id},{"browserStarted",process.StartTime.ToUniversalTime().Ticks.ToString()},{"browserTopmost",(GetWindowLong(form.Handle,-20)&8)!=0}};File.WriteAllText(args[0]+".tmp",new JavaScriptSerializer().Serialize(data));if(File.Exists(args[0]))File.Replace(args[0]+".tmp",args[0],null);else File.Move(args[0]+".tmp",args[0]);}};
            using(var timer=new Timer{Interval=100}){
            form.Shown+=delegate{save();timer.Start();};timer.Tick+=delegate{save();};
            Application.Run(form);
            }
        }
    }
}
