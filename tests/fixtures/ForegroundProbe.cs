using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Used only by the explicitly authorized interactive desktop test.
internal static class ForegroundProbe {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,System.Text.StringBuilder text,int count,out int needed);
    static string DesktopName(IntPtr handle){
        var text=new System.Text.StringBuilder(256);int needed;
        return handle!=IntPtr.Zero&&GetUserObjectInformation(handle,2,text,512,out needed)?text.ToString():"(unavailable)";
    }
    [StructLayout(LayoutKind.Sequential)] struct Point {internal int x,y;}
    [StructLayout(LayoutKind.Sequential)] struct Rect {internal int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)] struct MouseInput {internal int x,y;internal uint data,flags,time;internal UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)] struct Input {internal uint type;internal MouseInput mouse;}
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] input,int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect rect);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    delegate bool WindowCallback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,System.Text.StringBuilder text,int size);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();
        if(args.Length==1&&args[0]=="--desktop"){
            var input=OpenInputDesktop(0,false,1);
            try{Console.WriteLine("thread="+DesktopName(GetThreadDesktop(GetCurrentThreadId()))+" input="+DesktopName(input));}
            finally{if(input!=IntPtr.Zero)CloseDesktop(input);}
            return 0;
        }
        if(args.Length==2&&args[0]=="--inspect"){
            uint owner=UInt32.Parse(args[1]);
            EnumWindows((window,data)=>{
                uint pid;GetWindowThreadProcessId(window,out pid);if(pid!=owner)return true;
                var title=new System.Text.StringBuilder(256);GetWindowText(window,title,title.Capacity);
                Rect area;GetWindowRect(window,out area);
                Console.WriteLine(window.ToInt64()+" visible="+IsWindowVisible(window)+" bounds="+area.left+","+area.top+","+area.right+","+area.bottom+" "+title);
                return true;
            },IntPtr.Zero);
            return 0;
        }
        if(args.Length==2&&args[0]=="--visible-window"){
            var target=new IntPtr(Int64.Parse(args[1]));Rect bounds;
            if(!GetWindowRect(target,out bounds))return 1;
            var point=new Point{x=(bounds.left+bounds.right)/2,y=(bounds.top+bounds.bottom)/2};
            return GetAncestor(WindowFromPoint(point),2)==target?0:2;
        }
        if(args.Length>0){
            var input=OpenInputDesktop(0,false,1);
            bool same=input!=IntPtr.Zero&&DesktopName(input)==DesktopName(GetThreadDesktop(GetCurrentThreadId()));
            if(input!=IntPtr.Zero)CloseDesktop(input);
            if(!same){Console.Error.WriteLine("Refusing input injection outside the active input desktop.");return 7;}
        }
        if(args.Length==3&&args[0]=="--button"){
            uint owner=UInt32.Parse(args[1]);IntPtr button=IntPtr.Zero;
            EnumWindows((window,data)=>{
                uint pid;GetWindowThreadProcessId(window,out pid);if(pid!=owner)return true;
                EnumChildWindows(window,(child,unused)=>{
                    var text=new System.Text.StringBuilder(128);GetWindowText(child,text,text.Capacity);
                    if(text.ToString()==args[2]){
                        Rect area;
                        if(GetWindowRect(child,out area)&&WindowFromPoint(new Point{x=(area.left+area.right)/2,y=(area.top+area.bottom)/2})==child){button=child;return false;}
                    }
                    return true;
                },IntPtr.Zero);
                return button==IntPtr.Zero;
            },IntPtr.Zero);
            if(button==IntPtr.Zero)return 4;
            Rect bounds;Point old;
            if(!GetWindowRect(button,out bounds)||!GetCursorPos(out old))return 5;
            var point=new Point{x=(bounds.left+bounds.right)/2,y=(bounds.top+bounds.bottom)/2};
            if(WindowFromPoint(point)!=button)return 6;
            try{
                if(!SetCursorPos(point.x,point.y))return 9;
                Point actual;GetCursorPos(out actual);
                if(WindowFromPoint(actual)!=button)return 10;
                var screen=new Rectangle(GetSystemMetrics(76),GetSystemMetrics(77),GetSystemMetrics(78),GetSystemMetrics(79));
                var move=new Input{mouse=new MouseInput{x=(int)Math.Round((point.x-screen.Left)*65535d/(screen.Width-1)),y=(int)Math.Round((point.y-screen.Top)*65535d/(screen.Height-1)),flags=0xC001}};
                uint moved=SendInput(1,new[]{move},Marshal.SizeOf(typeof(Input)));
                Thread.Sleep(100);
                GetCursorPos(out actual);Console.Error.WriteLine("Moved cursor to "+actual.x+","+actual.y+"; intended "+point.x+","+point.y+"; virtual screen "+screen);
                if(WindowFromPoint(actual)!=button)return 10;
                uint sent=SendInput(1,new[]{new Input{mouse=new MouseInput{flags=2}}},Marshal.SizeOf(typeof(Input)));
                Thread.Sleep(100);
                sent+=SendInput(1,new[]{new Input{mouse=new MouseInput{flags=4}}},Marshal.SizeOf(typeof(Input)));
                Console.Error.WriteLine("Injected move: "+moved+" mouse events: "+sent+" at "+point.x+","+point.y+" error="+Marshal.GetLastWin32Error());
                if(sent!=2)return 11;
                Thread.Sleep(750);
            }
            finally{SetCursorPos(old.x,old.y);}
            return 0;
        }
        if((args.Length==2&&args[0]=="--click")||(args.Length==4&&args[0]=="--click-protected")){
            var target=new IntPtr(Int64.Parse(args[1]));Rect rect;Point previous;
            if(!GetWindowRect(target,out rect)||!GetCursorPos(out previous))return 1;
            var point=new Point{x=(rect.left+rect.right)/2,y=(rect.top+rect.bottom)/2};
            var hit=WindowFromPoint(point);
            if(args[0]=="--click"){
                if(GetAncestor(hit,2)!=target)return 2;
            }else{
                uint pid;GetWindowThreadProcessId(hit,out pid);
                if(GetAncestor(hit,2)==target||(pid!=UInt32.Parse(args[2])&&GetAncestor(hit,2)!=new IntPtr(Int64.Parse(args[3]))))return 3;
            }
            try{
                SetCursorPos(point.x,point.y);mouse_event(2,0,0,0,UIntPtr.Zero);mouse_event(4,0,0,0,UIntPtr.Zero);
                Thread.Sleep(50);
            }finally{SetCursorPos(previous.x,previous.y);}
            return 0;
        }
        Application.EnableVisualStyles();
        using(var form=new Form{Text="Focus disposable click test",StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(40,Screen.PrimaryScreen.WorkingArea.Bottom-180),Size=new Size(260,140),TopMost=true}){
            form.Shown+=delegate{Console.WriteLine(form.Handle.ToInt64());Console.Out.Flush();};
            form.Controls.Add(new Label{Dock=DockStyle.Fill,Text="Disposable window for the approved Focus test.\nAutomatic recovery runs within 20 seconds.",TextAlign=ContentAlignment.MiddleCenter});
            var testButton=new Button{Text="Click test",Dock=DockStyle.Bottom};
            testButton.Click+=delegate{Console.WriteLine("clicked");Console.Out.Flush();};
            form.Controls.Add(testButton);testButton.BringToFront();
            Application.Run(form);
        }
        return 0;
    }
}
