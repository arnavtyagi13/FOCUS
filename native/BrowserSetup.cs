using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static partial class FocusLauncher {
    /// <summary>Progressive browser connection. No self-reported installation checkbox.</summary>
    sealed class BrowserSetupWizard : Form {
        static readonly Color Ink = FocusStyle.Ink;
        static readonly Color Muted = FocusStyle.Muted;
        static readonly Color Accent = FocusStyle.Accent;
        readonly Panel body = new Panel { Left=32, Top=193, Width=536, Height=265 };
        readonly Label heading, description, progress, status;
        readonly SetupButton next, back;
        readonly ComboBox browserChoice, personChoice;
        readonly Func<Dictionary<string,object>,Dictionary<string,object>> send;
        readonly System.Windows.Forms.Timer check = new System.Windows.Forms.Timer { Interval=1500 };
        Browser browser;
        Profile person;
        int step;
        bool checking, preview;
        string requestId;
        DateTime requestAt;

        internal BrowserSetupWizard(Func<Dictionary<string,object>,Dictionary<string,object>> send = null) {
            this.send=send??FocusHost.DesktopRequest;
            Text="Connect Focus";
            ClientSize=new Size(600,612);
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            BackColor=FocusStyle.Background;
            ForeColor=Ink;
            Font=new Font("Segoe UI",10);
            Controls.Add(Copy("FOCUS",32,24,500,30,17,Accent,FontStyle.Regular));
            progress=Copy("",32,72,500,22,9,Muted,FontStyle.Regular);
            heading=Copy("",30,104,544,48,27,Ink,FontStyle.Regular);
            heading.Font=new Font("Georgia",23,FontStyle.Regular);
            description=Copy("",32,158,536,39,10,Muted,FontStyle.Regular);
            Controls.AddRange(new Control[]{progress,heading,description,body});
            status=Copy("",32,469,536,42,9,Muted,FontStyle.Regular);
            next=new SetupButton { Left=32,Top=521,Width=536,Height=48 };
            back=new SetupButton { Left=24,Top=576,Width=100,Height=28,Quiet=true,Text="Back" };
            var later=new SetupButton { Left=445,Top=576,Width=130,Height=28,Quiet=true,Text="Do this later" };
            later.Click+=delegate{Close();};
            back.Click+=delegate{ShowStep(Math.Max(0,step-1));};
            next.Click+=async delegate{await Continue();};
            Controls.AddRange(new Control[]{status,next,back,later});
            browserChoice=new ComboBox { Left=20,Top=70,Width=490,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",13) };
            browserChoice.Items.AddRange(Browsers());
            personChoice=new ComboBox { Left=20,Top=176,Width=490,DropDownStyle=ComboBoxStyle.DropDownList };
            FocusStyle.StyleSelector(browserChoice);FocusStyle.StyleSelector(personChoice);
            browserChoice.SelectedIndexChanged+=delegate{SelectBrowser();};
            personChoice.SelectedIndexChanged+=delegate{person=personChoice.SelectedItem as Profile;requestId=null;};
            if(browserChoice.Items.Count>0)browserChoice.SelectedIndex=0;
            check.Tick+=async delegate{await CheckConnection();};
            FormClosed+=delegate{check.Stop();check.Dispose();};
            ShowStep(0);
        }

        static Label Copy(string text,int x,int y,int width,int height,float size,Color color,FontStyle style) {
            return new Label { Text=text,Left=x,Top=y,Width=width,Height=height,ForeColor=color,Font=new Font("Segoe UI",size,style) };
        }

        void SelectBrowser() {
            browser=browserChoice.SelectedItem as Browser;
            personChoice.Items.Clear();
            if(browser==null)return;
            personChoice.Items.AddRange(Profiles(browser));
            string last="Default";
            try {
                var state=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(browser.Data,"Local State")));
                var profile=state["profile"] as Dictionary<string,object>;
                if(profile!=null&&profile.ContainsKey("last_used"))last=Convert.ToString(profile["last_used"]);
            } catch { /* A missing browser state simply uses its first person. */ }
            int index=0;
            for(int i=0;i<personChoice.Items.Count;i++)if(((Profile)personChoice.Items[i]).Folder==last)index=i;
            if(personChoice.Items.Count>0)personChoice.SelectedIndex=index;
            requestId=null;
        }

        void ShowStep(int value) {
            step=value;
            // Detach the reusable selectors before disposing the previous step.
            body.Controls.Remove(browserChoice);body.Controls.Remove(personChoice);
            while(body.Controls.Count>0)body.Controls[0].Dispose();
            status.Text="";
            progress.Text=step==4?"CONNECTED":"ONE-TIME SETUP   /   "+(step+1)+" OF 4";
            back.Visible=step>0&&step<4;
            next.Enabled=true;
            if(step==0) {
                heading.Text="A quieter place to study.";
                description.Text="Connect your browser once. We’ll guide every click.";
                body.BackColor=FocusStyle.Surface;
                body.Controls.Add(Copy("Where do you watch lectures?",20,23,490,28,12,Ink,FontStyle.Bold));
                body.Controls.Add(browserChoice);
                var changePerson=new SetupButton {Left=12,Top=128,Width=506,Height=34,Quiet=true,Text="Using "+(person==null?"your usual browser window":person.Name)+" · Change"};
                personChoice.Visible=false;body.Controls.Add(personChoice);
                changePerson.Click+=delegate{personChoice.Visible=!personChoice.Visible;};body.Controls.Add(changePerson);
                body.Controls.Add(Copy("We chose your last-used browser window. Usually, leave this as it is.",20,216,490,38,9,Muted,FontStyle.Regular));
                next.Text="Let’s connect  →";
                next.Enabled=browser!=null;
                if(browser==null)status.Text="Install Google Chrome or Microsoft Edge, then reopen Focus.";
            } else if(step==1) {
                heading.Text="Let’s open the right page.";
                description.Text="A small browser helper lets Focus recognise your lecture.";
                DrawExample("Your browser  /  Add-ons","Focus helper","Works with the Windows app",false);
                status.Text="We’ll open your browser and copy the helper’s location for you.";
                next.Text="Open "+ShortName()+" and continue  →";
            } else if(step==2) {
                heading.Text="Turn on this switch.";
                description.Text="In the browser page we opened, find “Developer mode”.";
                DrawExample("LOOK FOR THIS IN YOUR BROWSER","Developer mode","Switch it on so you can add Focus.",true);
                status.Text="This is the browser’s name for allowing a helper from your PC.\nYou don’t need to write any code.";
                next.Text="It’s on — next  →";
                AddBrowserLink();
            } else if(step==3) {
                heading.Text="Add your Focus helper.";
                description.Text="Three clicks in the browser. Then we’ll check it for you.";
                body.BackColor=FocusStyle.Surface;
                Instruction("1","Click “Load unpacked”", "Look near the top of the browser’s add-ons page.",14);
                Instruction("2","Paste the location", "In the folder window: click the top address bar.\nPress Ctrl + V, then Enter.",77);
                Instruction("3","Click “Select Folder”", "Focus will appear in your browser’s list.",155);
                var copy=new SetupButton {Left=18,Top=218,Width=228,Height=33,Quiet=true,Text="Copy location again"};
                copy.Click+=delegate{try{Clipboard.SetText(ExtensionDir);status.Text="Copied. Paste into the top address bar of the folder window.";}catch{status.Text="Could not copy. Try again.";}};
                body.Controls.Add(copy);
                next.Text="Check connection";
                status.Text="Waiting for your browser… Already added Focus? Use its reload button.";
                check.Start();
            } else {
                check.Stop();
                heading.Text="You’re ready to focus.";
                description.Text=ShortName()+" and Focus are connected.";
                DrawExample("CONNECTED","Your lecture. Nothing else.","Open a lecture → open Focus → choose time → begin",false);
                status.Text="Next time, just open Focus. This setup is only needed once.";
                next.Text="Open Focus  →";
            }
            next.Invalidate();
        }

        string ShortName(){return browser!=null&&browser.Key=="edge"?"Edge":"Chrome";}

        void DrawExample(string label,string title,string detail,bool toggle) {
            body.BackColor=FocusStyle.Surface;
            body.Controls.Add(Copy(label,24,26,488,25,9,Muted,FontStyle.Regular));
            body.Controls.Add(Copy(title,24,78,toggle?340:488,45,20,Ink,FontStyle.Regular));
            body.Controls.Add(Copy(detail,24,143,488,65,11,Muted,FontStyle.Regular));
            if(toggle)body.Controls.Add(new SwitchExample {Left=420,Top=82,Width=76,Height=36});
        }

        void Instruction(string number,string title,string detail,int y) {
            body.Controls.Add(Copy(number,20,y+2,30,32,16,Accent,FontStyle.Bold));
            body.Controls.Add(Copy(title,65,y,450,28,12,Ink,FontStyle.Bold));
            body.Controls.Add(Copy(detail,65,y+28,450,44,9,Muted,FontStyle.Regular));
        }

        void AddBrowserLink() {
            var open=new SetupButton { Left=14,Top=218,Width=260,Height=33,Quiet=true,Text="Show the browser page again" };
            open.Click+=delegate{try{OpenPage();}catch(Exception e){status.Text=e.Message;}};
            body.Controls.Add(open);
        }

        void OpenPage(){Open(browser,person.Folder,browser.Key=="edge"?"edge://extensions/":"chrome://extensions/",false);}

        async Task Continue() {
            try {
                if(step==0){ShowStep(1);return;}
                if(step==1){Register(browser);Clipboard.SetText(ExtensionDir);OpenPage();ShowStep(2);return;}
                if(step==2){ShowStep(3);await CheckConnection();return;}
                if(step==3){await CheckConnection();return;}
                // Installation identity only; study choices are never remembered.
                File.WriteAllText(ConfigPath,Json.Serialize(new Dictionary<string,object>{{"browser",browser.Key},{"profile",person.Folder}}));
                DialogResult=DialogResult.OK;Close();
            } catch(Exception e){status.Text=e.Message;}
        }

        async Task CheckConnection() {
            if(step!=3||checking||preview||IsDisposed)return;
            checking=true;next.Enabled=false;
            try {
                if(requestId==null||(DateTime.UtcNow-requestAt).TotalSeconds>10) {
                    string selectedBrowser=browser.Key;
                    var queued=await Task.Run(()=>send(new Dictionary<string,object>{{"command","verifyBrowser"},{"browser",selectedBrowser}}));
                    if(IsDisposed)return;
                    requestId=Convert.ToString(((Dictionary<string,object>)queued["request"])["id"]);
                    requestAt=DateTime.UtcNow;
                }
                var state=await Task.Run(()=>send(new Dictionary<string,object>{{"command","status"}}));
                if(IsDisposed||step!=3)return;
                var request=state["request"] as Dictionary<string,object>;
                if(request!=null&&Convert.ToString(request["id"])==requestId&&request.ContainsKey("completedAt")&&String.IsNullOrEmpty(Convert.ToString(request["error"])))ShowStep(4);
                else status.Text="Not connected yet. Finish the three steps above.\nIf Focus is already in the list, click its circular reload arrow.";
            } catch {if(!IsDisposed)status.Text="Still waiting for "+ShortName()+". Keep this window open while you add the helper.";}
            finally {checking=false;if(!IsDisposed)next.Enabled=true;}
        }

        internal void Preview(int page){preview=true;ShowStep(page);}

        internal static void IntegrationTest() {
            bool reply=false;Exception failure=null;
            Func<Dictionary<string,object>,Dictionary<string,object>> fake=message=>{
                string command=Convert.ToString(message["command"]);
                var request=new Dictionary<string,object>{{"id",command=="verifyBrowser"||reply?"wizard-test":"old-request"}};
                if(command=="status"){request["completedAt"]=1;request["error"]="";}
                return new Dictionary<string,object>{{"request",request}};
            };
            using(var form=new BrowserSetupWizard(fake)) {
                form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);
                form.Shown+=async delegate{
                    try {
                        form.browser=new Browser{Key="chrome",Name="Google Chrome"};
                        await form.Continue();
                        if(form.step!=1)throw new Exception("Welcome did not advance.");
                        form.back.PerformClick();
                        if(form.step!=0)throw new Exception("Back did not restore the welcome step.");
                        form.ShowStep(3);form.check.Stop();
                        await form.CheckConnection();
                        if(form.step!=3)throw new Exception("An unrelated reply completed setup.");
                        reply=true;await form.CheckConnection();
                        if(form.step!=4||form.next.Text!="Open Focus  →")throw new Exception("A verified connection did not show success.");
                    } catch(Exception e){failure=e;}finally{form.Close();}
                };
                Application.Run(form);
            }
            if(failure!=null)throw failure;
            Console.WriteLine("Guided setup passed: forward/back, waiting state, stale-reply rejection, verified success. No browser opened or installation settings changed.");
        }

        sealed class SwitchExample : Control {
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var brush=new SolidBrush(Accent))e.Graphics.FillRoundedRectangle(brush,new Rectangle(0,0,72,34),17);
                using(var brush=new SolidBrush(FocusStyle.AccentInk))e.Graphics.FillEllipse(brush,41,4,26,26);
            }
        }

        sealed class SetupButton : FocusButton {}
    }
}
