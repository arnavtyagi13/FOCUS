using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

// Nonrestrictive input calibration: two buttons, automatic close, no Focus host or hooks.
internal sealed class FocusButtonWindow : Form {
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void WndProc(ref Message message){if(message.Msg==0x21){message.Result=new IntPtr(1);return;}base.WndProc(ref message);}
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        using(var form=new FocusButtonWindow{Text="Focus input calibration",TopMost=true,StartPosition=FormStartPosition.Manual,Location=new Point(900,120),ClientSize=new Size(314,180)}){
            var native=new Button{Text="Native click",Left=16,Top=20,Width=282,Height=40};
            var styled=new FocusButton{Text="Focus click",Quiet=true,Left=16,Top=80,Width=282,Height=40};
            native.Click+=delegate{Console.WriteLine("native clicked");Console.Out.Flush();};styled.Click+=delegate{Console.WriteLine("focus clicked");Console.Out.Flush();};
            form.Controls.AddRange(new Control[]{native,styled});
            form.Shown+=delegate{Console.WriteLine(Process.GetCurrentProcess().Id);Console.Out.Flush();};
            using(var close=new Timer{Interval=10000}){close.Tick+=delegate{form.Close();};close.Start();Application.Run(form);}
        }
    }
}
