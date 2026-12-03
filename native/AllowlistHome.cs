using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>Explicit, ephemeral choices: open resources plus manually added addresses/apps.</summary>
internal sealed class AllowlistHome : Form {
    sealed class Choice {
        internal string Kind,Value,Title,Client,DisplayTitle;
        internal int Tab,Window,LabelWidth;
        public override string ToString(){return DisplayTitle??Title;}
        internal string Key {get{return Kind=="tab"?"tab|"+Client+"|"+Tab:Kind+"|"+Value;}}
    }
    readonly CheckedListBox apps=List(40,280,560,40),pages=List(40,152,560,72);
    readonly ComboBox addressKind=new ComboBox{Left=28,Top=372,Width=138,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly TextBox address=new TextBox{Left=190,Top=375,Width=298,BorderStyle=BorderStyle.None};
    readonly NumericUpDown minutes=new NumericUpDown{Left=28,Top=450,Width=118,Minimum=1,Maximum=480,Value=60,Font=new Font("Segoe UI",15),BorderStyle=BorderStyle.FixedSingle};
    readonly ComboBox intensity=new ComboBox{Left=170,Top=454,Width=164,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Label status=new Label{Left=28,Width=584,Height=36,ForeColor=FocusStyle.Muted,Font=new Font("Segoe UI",9)};
    readonly Label policy=new Label{Left=354,Top=450,Width=258,Height=42,ForeColor=FocusStyle.Muted,Font=new Font("Segoe UI",9)};
    readonly Label emptyApps=Label("Open your notes app, or choose one above.",40,287,560,28,10,false),emptyPages=Label("Open a lecture in your browser. It will appear here.",40,165,560,48,10,false);
    readonly Button start;
    readonly Panel workspace=new Panel{Dock=DockStyle.Fill,Width=640};
    readonly StudyArtwork artwork=new StudyArtwork{Dock=DockStyle.Right,Width=328};
    readonly StudyRail binding=new StudyRail{Dock=DockStyle.Left,Width=100};
    readonly StudyPages secondary;
    readonly Panel content=new Panel{Dock=DockStyle.Fill,AutoScroll=true,AutoScrollMinSize=new Size(0,502)};
    readonly Panel footer=new Panel{Dock=DockStyle.Bottom,Height=104,Width=640};
    readonly ToolTip choiceTips=new ToolTip{ShowAlways=true};
    readonly Timer poll=new Timer{Interval=1000};
    string resumeShutdownId;
    readonly Func<Dictionary<string,object>,Task<Dictionary<string,object>>> send;
    Dictionary<string,object>[] profiles=new Dictionary<string,object>[0];
    bool busy,loading,reading,connecting,connected,preview,cancelStartup;
    DateTime lastInventory=DateTime.MinValue;
    string preparation;
    string pendingError;

    internal AllowlistHome(Func<Dictionary<string,object>,Task<Dictionary<string,object>>> send=null){
        this.send=send??(message=>Task.Run(()=>FocusHost.DesktopRequest(message)));
        secondary=new StudyPages(Send,SelectedEntries,UseSaved){Visible=false};secondary.SettingsChanged+=delegate{UpdatePolicy();};
        Text="Focus · The Scholar’s Sanctuary";ClientSize=new Size(1080,606);Font=new Font("Segoe UI",10);BackColor=FocusStyle.Background;ForeColor=FocusStyle.Ink;DoubleBuffered=true;
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        var brand=Label("The Scholar’s Sanctuary",28,16,584,22,11,false);brand.Font=new Font("Georgia",11,FontStyle.Italic);brand.ForeColor=FocusStyle.Accent;Controls.Add(brand);
        var heading=Label("Make room to focus.",26,40,586,44,27,false);heading.Font=new Font("Georgia",27,FontStyle.Regular);heading.AutoEllipsis=true;Controls.Add(heading);
        var introduction=Label("Only the apps and pages you choose. One clear intention.",28,88,584,24,10,false);introduction.ForeColor=FocusStyle.Muted;Controls.Add(introduction);
        var pagesTitle=Label("Pages & Websites",40,120,380,24,12,true);pagesTitle.Font=new Font("Georgia",12,FontStyle.Bold);pagesTitle.ForeColor=FocusStyle.PaperInk;pagesTitle.AutoEllipsis=true;
        var appsTitle=Label("Study Apps",40,248,380,24,12,true);appsTitle.Font=new Font("Georgia",12,FontStyle.Bold);appsTitle.ForeColor=FocusStyle.PaperInk;appsTitle.AutoEllipsis=true;
        foreach(var title in new[]{pagesTitle,appsTitle}){title.BackColor=Color.Transparent;Controls.Add(title);}
        var scope=Label("Add a page or website",28,342,584,20,9,false);scope.ForeColor=FocusStyle.Muted;Controls.Add(scope);
        Controls.AddRange(new Control[]{apps,pages,addressKind,address,minutes,intensity,status,policy});
        foreach(var hint in new[]{emptyApps,emptyPages}){hint.BackColor=FocusStyle.Paper;hint.ForeColor=FocusStyle.PaperMuted;Controls.Add(hint);}
        addressKind.Items.AddRange(new object[]{"Specific page","Whole website"});addressKind.SelectedIndex=0;
        addressKind.SelectedIndexChanged+=delegate{scope.Text=addressKind.SelectedIndex==0?"Paste a lecture link to allow just that page":"Whole website allows every page on it, including other YouTube videos.";};
        var add=Button("Add",512,366,100);add.Height=36;add.Click+=delegate{AddAddress();};Controls.Add(add);
        var choose=Button("Choose app…",478,244,122);((FocusButton)choose).OnPaper=true;choose.Height=28;choose.Click+=delegate{ChooseApp();};Controls.Add(choose);
        var help=Button("Browser help",478,116,122);((FocusButton)help).OnPaper=true;help.Height=28;help.Click+=async delegate{await Connect();};Controls.Add(help);
        Controls.Add(Label("MINUTES",28,424,118,20,9,true));Controls.Add(Label("EARLY EXIT",170,424,170,20,9,true));
        intensity.Items.AddRange(new object[]{"Easy","Hard","Extreme"});intensity.SelectedIndex=1;intensity.SelectedIndexChanged+=delegate{UpdatePolicy();UpdateStart();};minutes.ValueChanged+=delegate{UpdateStart();};UpdatePolicy();
        start=Button("Start focus",28,0,584);((FocusButton)start).Quiet=false;start.Height=46;start.Font=new Font("Georgia",13,FontStyle.Bold);
        start.Click+=async delegate{if(pages.CheckedItems.Count>0&&!connected)await Connect();if(!IsDisposed&&(pages.CheckedItems.Count==0||connected))await Begin();};Controls.Add(start);
        apps.ItemCheck+=Changed;pages.ItemCheck+=Changed;
        Shown+=async delegate{if(!preview)await RefreshResources();};
        Activated+=async delegate{if(!preview)await RefreshResources();};
        poll.Tick+=async delegate{if(!preview)await ReadStatus();};poll.Start();
        address.KeyDown+=(sender,args)=>{if(args.KeyCode==Keys.Enter){AddAddress();args.SuppressKeyPress=true;}};
        address.BackColor=minutes.BackColor=FocusStyle.Surface;address.ForeColor=minutes.ForeColor=FocusStyle.Ink;
        foreach(var box in new[]{addressKind,intensity})FocusStyle.StyleSelector(box);
        apps.AccessibleName="Allowed apps";pages.AccessibleName="Allowed websites and pages";address.AccessibleName="Website or page address";minutes.AccessibleName="Focus duration in minutes";intensity.AccessibleName="Early exit difficulty";
        pages.TabIndex=0;help.TabIndex=1;apps.TabIndex=2;choose.TabIndex=3;addressKind.TabIndex=4;address.TabIndex=5;add.TabIndex=6;minutes.TabIndex=7;intensity.TabIndex=8;
        content.TabIndex=0;footer.TabIndex=1;start.TabIndex=0;
        foreach(Control control in Controls.Cast<Control>().ToArray())if(control!=start&&control!=status)content.Controls.Add(control);
        footer.Controls.AddRange(new Control[]{start,status});start.Top=12;status.Top=68;start.Anchor=status.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
        content.Paint+=delegate(object sender,PaintEventArgs args){
            args.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach(var list in new[]{pages,apps})args.Graphics.DrawPaper(new Rectangle(list.Left-12,list.Top-40,list.Width+24,list.Height+50));
            args.Graphics.DrawSurface(new Rectangle(address.Left-12,address.Top-9,address.Width+24,36),FocusStyle.Surface,FocusStyle.Border,8);
        };
        footer.Paint+=delegate(object sender,PaintEventArgs args){using(var pen=new Pen(FocusStyle.Border))args.Graphics.DrawLine(pen,28,0,footer.ClientSize.Width-28,0);};
        workspace.Controls.Add(content);workspace.Controls.Add(footer);workspace.Controls.Add(secondary);
        Controls.Add(workspace);Controls.Add(artwork);Controls.Add(binding);
        binding.Selected+=async delegate(string name){await Navigate(name);};
        SizeChanged+=delegate{
            binding.Width=ClientSize.Width<600?76:100;
            bool showArt=ClientSize.Width>=1040;artwork.Visible=showArt;
            if(showArt)artwork.Width=Math.Min(360,ClientSize.Width-740);
        };
        bool arranging=false;
        content.SizeChanged+=delegate{
            if(arranging)return;arranging=true;content.SuspendLayout();
            try{
                content.AutoScrollPosition=Point.Empty;
                int width=content.ClientSize.Width;bool narrow=width<560;int shift=narrow?44:0;
                foreach(var label in new[]{brand,heading,introduction,scope})label.Width=Math.Max(40,width-56);
                pages.Width=apps.Width=Math.Max(40,width-80);
                emptyPages.Width=emptyApps.Width=Math.Max(40,width-80);
                help.Left=choose.Left=Math.Max(156,width-162);add.Left=width-128;
                address.Left=narrow?40:190;address.Top=375+shift;
                address.Width=Math.Max(40,width-(narrow?180:342));add.Top=366+shift;
                minutes.Top=450+shift;intensity.Top=454+shift;
                intensity.Width=Math.Min(164,Math.Max(120,width-198));
                policy.Left=narrow?28:354;policy.Top=narrow?538:450;
                policy.Width=Math.Max(40,width-policy.Left-28);
                content.AutoScrollMinSize=new Size(0,narrow?590:502);
                foreach(var label in content.Controls.OfType<Label>().Where(label=>label.Text=="MINUTES"||label.Text=="EARLY EXIT")){label.Top=424+shift;if(label.Text=="EARLY EXIT")label.Width=Math.Min(170,Math.Max(100,width-198));}
                pagesTitle.Width=appsTitle.Width=Math.Max(40,width-222);
                content.Invalidate();
            }finally{content.ResumeLayout();arranging=false;}
            content.PerformLayout();
        };
        var area=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(1080,Math.Max(400,area.Width-40)),Math.Min(606,Math.Max(300,area.Height-60)));
        FormClosed+=delegate{poll.Stop();poll.Dispose();choiceTips.Dispose();};
        foreach(var list in new[]{apps,pages}){var target=list;target.MouseMove+=(sender,args)=>{int index=target.IndexFromPoint(args.Location);string text=index<0?"":((Choice)target.Items[index]).Title+"\n"+((Choice)target.Items[index]).Value;if(choiceTips.GetToolTip(target)!=text)choiceTips.SetToolTip(target,text);};}
        FormClosing+=(sender,args)=>{if(busy&&args.CloseReason==CloseReason.UserClosing){args.Cancel=true;cancelStartup=true;status.Text="Cancelling startup…";}};
        UpdateStart();
    }

    static CheckedListBox List(int x,int y,int width,int height){return new FocusChoiceList{Left=x,Top=y,Width=width,Height=height,Font=new Font("Georgia",11),CheckOnClick=true,IntegralHeight=false,HorizontalScrollbar=false,BorderStyle=BorderStyle.None,BackColor=FocusStyle.Paper,ForeColor=FocusStyle.PaperInk};}
    static Label Label(string text,int x,int y,int width,int height,float size,bool bold){return new Label{Text=text,UseMnemonic=false,Left=x,Top=y,Width=width,Height=height,ForeColor=bold&&size<=9?FocusStyle.Muted:FocusStyle.Ink,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};}
    Button Button(string text,int x,int y,int width){return new FocusButton{Quiet=true,Text=text,Left=x,Top=y,Width=width,Height=33};}
    static Dictionary<string,object> Message(string command){return new Dictionary<string,object>{{"command",command}};}
    Task<Dictionary<string,object>> Send(Dictionary<string,object> message){return send(message);}
    void CheckCancellation(){if(cancelStartup||IsDisposed)throw new OperationCanceledException("Starting was cancelled.");}
    void Changed(object sender,ItemCheckEventArgs args){if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(UpdateStart));}
    void UpdatePolicy(){if(policy==null)return;int seconds=intensity.SelectedIndex==0?secondary.EasySeconds:secondary.HardSeconds;string wait=seconds%60==0?(seconds/60)+"-minute":seconds+"-second";policy.Text=intensity.SelectedIndex==0?wait+" wait, then confirm.":intensity.SelectedIndex==1?wait+" wait, then type END.":"Until the timer ends. Safety recovery stays available.";}
    void UpdateStart(){
        emptyApps.Visible=apps.Items.Count==0;emptyPages.Visible=pages.Items.Count==0;if(start==null)return;
        bool selected=apps.CheckedItems.Count+pages.CheckedItems.Count>0;start.Enabled=!busy&&!connecting&&selected;binding.Enabled=!busy&&!connecting;
        start.Text=connecting?"Connecting your browser…":busy?"Preparing your choices…":!selected?"Choose an app or page above":pages.CheckedItems.Count>0&&!connected?"Connect browser to start":"Start focus · "+minutes.Value+" min · "+intensity.SelectedItem;
    }
    Dictionary<string,object>[] SelectedEntries(){return apps.CheckedItems.Cast<Choice>().Concat(pages.CheckedItems.Cast<Choice>()).Select(choice=>new Dictionary<string,object>{{"kind",choice.Kind=="tab"?"url":choice.Kind},{"value",choice.Value},{"title",choice.Title}}).ToArray();}
    void UseSaved(Dictionary<string,object> item){
        string kind=Convert.ToString(item["kind"]);var list=kind=="app"?apps:pages;
        var choice=new Choice{Kind=kind,Value=Convert.ToString(item["value"]),Title=Convert.ToString(item["title"])};
        var existing=list.Items.Cast<Choice>().FirstOrDefault(x=>x.Key==choice.Key);
        if(existing==null)AddChoice(list,choice,true);else list.SetItemChecked(list.Items.IndexOf(existing),true);
        ShowFocus();UpdateStart();
    }
    void ShowFocus(){secondary.Visible=false;content.Visible=footer.Visible=true;binding.SetSelected("Focus");}
    async Task Navigate(string name){
        if(name=="Focus"){ShowFocus();return;}
        content.Visible=footer.Visible=false;secondary.Visible=true;
        await secondary.ShowSection(name);
    }
    internal void RestoreShutdown(Dictionary<string,object> saved){
        if(saved.ContainsKey("exitWaitMs"))secondary.RestoreWait(Convert.ToString(saved["level"]),Convert.ToDouble(saved["exitWaitMs"]));
        minutes.Value=Math.Max(1,Math.Min(480,(decimal)Math.Ceiling(Convert.ToDouble(saved["remainingMs"])/60000)));
        intensity.SelectedItem=Convert.ToString(saved["level"]).Substring(0,1).ToUpperInvariant()+Convert.ToString(saved["level"]).Substring(1);
        foreach(var resource in AllowlistSession.Objects(saved["allowedResources"]))
            AddChoice(pages,new Choice{Kind=Convert.ToString(resource["kind"]),Value=Convert.ToString(resource["value"]),Title=Convert.ToString(resource["value"])},true);
        foreach(var path in ((System.Collections.IEnumerable)saved["allowedApps"]).Cast<object>().Select(Convert.ToString))
            AddChoice(apps,new Choice{Kind="app",Value=path,Title=Path.GetFileNameWithoutExtension(path)},true);
        resumeShutdownId=Convert.ToString(saved["id"]);
        minutes.ValueChanged+=delegate{resumeShutdownId=null;UpdateStart();};
        pendingError="Saved study time: "+Math.Ceiling(Convert.ToDouble(saved["remainingMs"])/1000)+" seconds. Start resumes this time; changing minutes starts a new duration.";
        UpdateStart();
    }
    static void FitLabel(Choice item,CheckedListBox list){
        int width=Math.Max(40,list.ClientSize.Width-36);if(item.DisplayTitle!=null&&item.LabelWidth==width)return;
        item.LabelWidth=width;item.DisplayTitle=item.Title;
        if(TextRenderer.MeasureText(item.Title,list.Font).Width<=width)return;
        int low=0,high=item.Title.Length;
        while(low<high){int middle=(low+high+1)/2;if(TextRenderer.MeasureText(item.Title.Substring(0,middle)+"…",list.Font).Width<=width)low=middle;else high=middle-1;}
        if(low>0&&Char.IsHighSurrogate(item.Title[low-1]))low--;
        item.DisplayTitle=item.Title.Substring(0,low)+"…";
    }
    static void AddChoice(CheckedListBox list,Choice item,bool selected){FitLabel(item,list);list.Items.Add(item,selected);}

    async Task Connect(){
        if(connecting||busy)return;pendingError=null;connecting=true;UpdateStart();
        try{
            bool opened=await FocusLauncher.WakeBrowser();
            if(opened){status.Text="Connecting to your browser…";var wait=Stopwatch.StartNew();do{await ReadStatus();if(connected)break;await Task.Delay(200);}while(wait.Elapsed.TotalSeconds<6&&!IsDisposed);}
            if(IsDisposed)return;
            if(!connected)using(var form=FocusLauncher.BrowserSetup())form.ShowDialog(this);
            await RefreshResources();if(connected)pendingError=null;
        }catch(Exception error){pendingError=error.Message;if(!IsDisposed)status.Text=error.Message;}
        finally{connecting=false;if(!IsDisposed)UpdateStart();}
    }

    void AddAddress(){
        try{
            string value=address.Text.Trim(),kind=addressKind.SelectedIndex==1?"site":"url";
            var item=new Dictionary<string,object>{{"kind",kind},{"value",value}};
            AllowlistSession.Create(new Dictionary<string,object>{{"minutes",1},{"level","easy"},{"allowedApps",new string[0]},{"allowedResources",new[]{item}}});
            var choice=new Choice{Kind=kind,Value=value,Title=(kind=="site"?"Whole website · ":"Page · ")+value+(kind=="site"?" · all pages":"")};
            var existing=pages.Items.Cast<Choice>().FirstOrDefault(x=>x.Key==choice.Key);
            if(existing==null)AddChoice(pages,choice,true);else pages.SetItemChecked(pages.Items.IndexOf(existing),true);
            address.Clear();pendingError=null;UpdateStart();
        }catch(Exception error){pendingError=error.Message;status.Text=error.Message;}
    }
    void ChooseApp(){using(var picker=new OpenFileDialog{Title="Choose an app to allow",Filter="Windows app (*.exe)|*.exe"}){if(picker.ShowDialog(this)!=DialogResult.OK)return;try{if(DesktopResources.Browser(picker.FileName))throw new Exception("For browsers, tick a page or add its web address instead.");var existing=apps.Items.Cast<Choice>().FirstOrDefault(x=>String.Equals(x.Value,picker.FileName,StringComparison.OrdinalIgnoreCase));if(existing==null)AddChoice(apps,new Choice{Kind="app",Value=picker.FileName,Title=Path.GetFileNameWithoutExtension(picker.FileName)},true);else apps.SetItemChecked(apps.Items.IndexOf(existing),true);UpdateStart();}catch(Exception error){status.Text=error.Message;}}}

    async Task RefreshResources(){
        if(busy||loading||IsDisposed)return;loading=true;
        try{
            var selected=new HashSet<string>(apps.CheckedItems.Cast<Choice>().Select(x=>x.Key));
            var added=apps.Items.Cast<Choice>().ToArray();
            var result=await Send(Message("openApps"));if(IsDisposed||busy)return;
            var windows=AllowlistSession.Objects(result["apps"]);
            var choices=windows
                .GroupBy(w=>Convert.ToString(w["path"]),StringComparer.OrdinalIgnoreCase).Select(group=>new Choice{Kind="app",Value=group.Key,Title=Convert.ToString(group.First()["title"])}).ToList();
            foreach(var old in added.Where(x=>selected.Contains(x.Key)))if(!choices.Any(x=>x.Key==old.Key))choices.Add(old);
            ReplaceChoices(apps,choices);
            await Send(Message("inventory"));lastInventory=DateTime.UtcNow;await ReadStatus();
        }catch(Exception error){if(!IsDisposed)status.Text=error.Message;}
        finally{loading=false;if(!IsDisposed)UpdateStart();}
    }

    static void ReplaceChoices(CheckedListBox list,IEnumerable<Choice> values){
        var next=values.ToArray();
        Func<Choice,string> signature=x=>x.Key+"|"+x.Value+"|"+x.Title;
        if(list.Items.Cast<Choice>().Select(signature).SequenceEqual(next.Select(signature)))return;
        var selected=new HashSet<string>(list.CheckedItems.Cast<Choice>().Select(x=>x.Key));
        string active=list.SelectedItem==null?null:((Choice)list.SelectedItem).Key;int top=list.TopIndex;
        list.BeginUpdate();try{list.Items.Clear();foreach(var item in next)AddChoice(list,item,selected.Contains(item.Key));if(next.Length>0)list.TopIndex=Math.Min(top,next.Length-1);list.SelectedIndex=Array.FindIndex(next,x=>x.Key==active);}finally{list.EndUpdate();}
    }

    void UpdatePages(){
        var manual=pages.Items.Cast<Choice>().Where(x=>x.Kind!="tab").ToArray();
        var fresh=new List<Choice>();
        foreach(var profile in profiles)foreach(var tab in AllowlistSession.Objects(profile["tabs"]))fresh.Add(new Choice{Kind="tab",Value=Convert.ToString(tab["url"]),Title=Convert.ToString(tab["title"])+" · "+Convert.ToString(profile["browser"]),Client=Convert.ToString(profile["clientId"]),Tab=Convert.ToInt32(tab["id"]),Window=Convert.ToInt32(tab["windowId"])});
        ReplaceChoices(pages,manual.Concat(fresh));
    }

    async Task ReadStatus(){
        if(busy||IsDisposed||reading)return;reading=true;
        try{
            if(!loading&&(DateTime.UtcNow-lastInventory).TotalSeconds>30){await Send(Message("inventory"));lastInventory=DateTime.UtcNow;}
            var result=await Send(Message("status"));if(IsDisposed||busy)return;
            connected=Convert.ToBoolean(result["browserConnected"]);profiles=AllowlistSession.Objects(result["profiles"]);UpdatePages();
            var previous=result["session"] as Dictionary<string,object>;
            bool lost=previous!=null&&previous.ContainsKey("finishReason")&&new[]{"window-switch-failed","restriction-failed","guard-error","guard-lost","controls-unresponsive"}.Contains(Convert.ToString(previous["finishReason"]));
            status.Text=pendingError??(lost?"The previous session lost protection. Open Sessions to see the recorded reason.":connected?"Browser connected · your open pages stay up to date.":"Choose apps now, or connect your browser to include websites.");UpdateStart();
        }catch(Exception error){if(!IsDisposed)status.Text=error.Message;}
        finally{reading=false;}
    }

    async Task EnsureBrowserConnection() {
        if (connected && profiles.Length > 0) return;
        status.Text = "Connecting to your browser…";
        await Send(Message("inventory"));
        var waiting = Stopwatch.StartNew();
        do {
            CheckCancellation();
            var result = await Send(Message("status"));
            profiles = AllowlistSession.Objects(result["profiles"]);
            connected = Convert.ToBoolean(result["browserConnected"]);
            if (connected && profiles.Length > 0) return;
            await Task.Delay(200);
        } while (waiting.Elapsed.TotalSeconds < 6 && !IsDisposed);
        throw new Exception("Your browser is not connected yet. Use Connect browser once, then start again.");
    }

    async Task<Dictionary<string,object>[]> PrepareBrowser(Dictionary<string,object> input, Choice[] selected) {
        if (selected.Length == 0) return new Dictionary<string,object>[0];
        await EnsureBrowserConnection();
        var tabs = selected.Where(x => x.Kind == "tab").Select(x => new Dictionary<string,object> {
            {"clientId", x.Client}, {"id", x.Tab}, {"windowId", x.Window}
        }).ToArray();
        string anchor = tabs.Length > 0 ? Convert.ToString(tabs[0]["clientId"]) : Convert.ToString(profiles[0]["clientId"]);
        var clients = tabs.Select(x => Convert.ToString(x["clientId"])).Concat(new[] {anchor}).Distinct().ToArray();
        var request = new Dictionary<string,object> {
            {"id", input["id"]}, {"anchor", anchor}, {"clients", clients},
            {"selectedTabs", tabs}, {"allowedResources", input["allowedResources"]}
        };
        var queued = await Send(new Dictionary<string,object> {{"command", "prepareAllowlist"}, {"input", request}});
        preparation = Convert.ToString(((Dictionary<string,object>)queued["request"])["id"]);
        status.Text = "Preparing your browser choices…";
        var timeout = Stopwatch.StartNew();
        while (true) {
            CheckCancellation();
            var result = await Send(Message("status"));
            var replies = AllowlistSession.Objects(result["ready"]);
            var error = replies.FirstOrDefault(x => Convert.ToString(x["error"]) != "");
            if (error != null) throw new Exception(Convert.ToString(error["error"]));
            if (clients.All(client => replies.Any(reply => Convert.ToString(reply["clientId"]) == client)))
                return replies.SelectMany(reply => AllowlistSession.Objects(reply["windows"])).ToArray();
            if (timeout.Elapsed.TotalSeconds > 18)
                throw new Exception("The browser took too long to respond. Your session did not start; try Start again.");
            await Task.Delay(100);
        }
    }

    async Task OpenSelectedApps(string[] paths, bool waitForWindow) {
        CheckCancellation();
        if (paths.Length == 0) return;
        var open = DesktopResources.Windows();
        foreach (string path in paths) {
            if (!open.Any(w => String.Equals(Convert.ToString(w["path"]), path, StringComparison.OrdinalIgnoreCase)))
                Process.Start(new ProcessStartInfo(path) {UseShellExecute=true, WindowStyle=ProcessWindowStyle.Normal});
        }
        if (!waitForWindow) return;
        var wait = Stopwatch.StartNew();
        while (!DesktopResources.Windows().Any(w => paths.Contains(Convert.ToString(w["path"]), StringComparer.OrdinalIgnoreCase))) {
            CheckCancellation();
            if (wait.Elapsed.TotalSeconds > 4) throw new Exception("Open a selected app first, then try again.");
            await Task.Delay(100);
        }
    }

    async Task CompletePreparation(string error) {
        if (preparation != null)
            await Send(new Dictionary<string,object> {{"command", "completeRequest"}, {"requestId", preparation}, {"error", error}});
    }

    async Task Begin() {
        if (busy) return;
        pendingError = null;
        cancelStartup = false;
        busy = true;
        content.Enabled = false;
        UpdateStart();
        string failure = null, startingId = null;
        bool cleanupFailed = false;
        try {
            secondary.ValidateWaits();
            var paths = apps.CheckedItems.Cast<Choice>().Select(x => x.Value).ToArray();
            var selected = pages.CheckedItems.Cast<Choice>().ToArray();
            var input = new Dictionary<string,object> {
                {"id", Guid.NewGuid().ToString()}, {"minutes", (int)minutes.Value},
                {"exitWaitMs", (intensity.SelectedIndex==0?secondary.EasySeconds:secondary.HardSeconds)*1000},
                {"level", intensity.SelectedItem.ToString().ToLowerInvariant()}, {"allowedApps", paths},
                {"allowedResources", selected.Select(x => new Dictionary<string,object> {
                    {"kind", x.Kind == "site" ? "site" : "url"}, {"value", x.Value},{"title",x.Title}
                }).ToArray()}
            };
            var draft = AllowlistSession.Create(input);
            startingId = Convert.ToString(draft["id"]);
            // Validation normalizes resources before the browser sees them.
            input["allowedResources"] = draft["allowedResources"];
            var bindings = await PrepareBrowser(input, selected);
            await OpenSelectedApps(paths, selected.Length == 0);
            draft = AllowlistSession.Create(input, bindings); // Countdown starts after preparation.
            if(resumeShutdownId!=null)draft["resumeShutdownId"]=resumeShutdownId;
            CheckCancellation();
            await Send(new Dictionary<string,object> {{"command", "startAllowlist"}, {"session", draft}});
            CheckCancellation();
            await CompletePreparation("");
            CheckCancellation();
            busy = false;
            if (!IsDisposed) Close();
        } catch (Exception error) {
            failure = error.Message;
            pendingError = failure;
            if (!IsDisposed) status.Text = failure;
        }

        // Cleanup remains outside catch: the installed compiler supports C# 5.
        if (failure != null && startingId != null) {
            try {await Send(new Dictionary<string,object> {{"command", "cancelLecture"}, {"id", startingId}});}
            catch (Exception error) {cleanupFailed = true; pendingError = failure + " Recovery: " + error.Message;}
        }
        if (failure != null) {
            try {await CompletePreparation(failure);}
            catch (Exception error) {cleanupFailed = true; pendingError = failure + " Browser cleanup: " + error.Message;}
        }
        preparation = null;
        busy = false;
        if (IsDisposed) return;
        content.Enabled = true;
        UpdateStart();
        if (cleanupFailed) status.Text = pendingError;
        else if (cancelStartup) Close();
    }

    internal static void SelfTest(){
        using(var resumed=new AllowlistHome()){
            resumed.preview=true;
            resumed.RestoreShutdown(new Dictionary<string,object>{
                {"id","saved-session"},{"level","hard"},{"remainingMs",75001},
                {"allowedResources",new[]{new Dictionary<string,object>{{"kind","url"},{"value","https://study.test/lecture"}}}},
                {"allowedApps",new string[0]}
            });
            if(resumed.resumeShutdownId!="saved-session"||resumed.pages.CheckedItems.Count!=1||resumed.minutes.Value!=2)throw new Exception("Shutdown choices were not restored.");
            resumed.minutes.Value=3;
            if(resumed.resumeShutdownId!=null)throw new Exception("Changing duration did not replace the saved countdown.");
        }
        using(var form=new AllowlistHome()){
            form.preview=true;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);form.Show();Application.DoEvents();
            form.addressKind.SelectedIndex=1;form.address.Text="pw.live";form.AddAddress();
            form.addressKind.SelectedIndex=0;form.address.Text="https://www.youtube.com/watch?v=abcdefghijk";form.AddAddress();form.connected=true;form.UpdateStart();
            if(form.pages.CheckedItems.Count!=2||!form.start.Enabled)throw new Exception("Explicit allowlist selection did not enable Start.");
            form.minutes.Value=45;if(!form.start.Text.Contains("45 min")||!form.start.Text.Contains("Hard"))throw new Exception("Start does not show the chosen duration and intensity.");
            var sample=new Dictionary<string,object>{{"id",7},{"windowId",1},{"url","https://study.test/first"},{"title","First page"}};
            form.profiles=new[]{new Dictionary<string,object>{{"clientId","test"},{"browser","Chrome"},{"tabs",new[]{sample}}}};
            form.UpdatePages();form.pages.SetItemChecked(2,true);
            var tab=AllowlistSession.Objects(form.profiles[0]["tabs"])[0];tab["url"]="https://study.test/second";tab["title"]="Updated page";form.UpdatePages();
            if(form.pages.CheckedItems.Count!=3||((Choice)form.pages.Items[2]).Value!="https://study.test/second"||!form.pages.Items[2].ToString().Contains("Updated page"))throw new Exception("Automatic page updates lost a checked tab or kept stale details.");
            tab["title"]=new string('W',300);form.UpdatePages();form.UpdateStart();
            var longTitle=(Choice)form.pages.Items[2];
            if(!longTitle.ToString().EndsWith("…")||TextRenderer.MeasureText(longTitle.ToString(),form.pages.Font).Width>form.pages.ClientSize.Width-36||!longTitle.Title.Contains(new string('W',300)))throw new Exception("Long titles must fit while retaining their full text.");
            if(form.pages.Bottom>form.apps.Top||form.apps.Bottom>form.addressKind.Top||form.policy.Bottom>form.content.AutoScrollMinSize.Height)throw new Exception("Study controls overlap or exceed the scrollable layout.");
            form.profiles=new Dictionary<string,object>[0];form.UpdatePages();
            if(form.pages.CheckedItems.Count!=2)throw new Exception("Closing a tab removed manual choices.");
            form.address.Text="https://name:secret@example.test";form.AddAddress();
            if(form.pages.CheckedItems.Count!=2)throw new Exception("Invalid address was added.");
            form.ClientSize=new Size(600,440);Application.DoEvents();
            if(form.content.Bottom>form.footer.Top||form.footer.Bottom>form.ClientSize.Height||form.start.Bottom>form.footer.Height||form.start.Right>form.footer.ClientSize.Width)throw new Exception("The Start control is not reachable on a small screen.");
            form.ClientSize=new Size(400,580);Application.DoEvents();
            if(form.artwork.Visible||!form.binding.Visible)throw new Exception("Artwork must collapse while sidebar navigation remains available.");
            if(form.content.HorizontalScroll.Visible||form.address.Right>form.content.ClientSize.Width||form.policy.Right>form.content.ClientSize.Width||form.intensity.Right>form.content.ClientSize.Width)throw new Exception("Narrow layout clips study controls or requires horizontal scrolling: width="+form.content.ClientSize.Width+", display="+form.content.DisplayRectangle+", overflow="+String.Join("; ",form.content.Controls.Cast<Control>().Where(c=>c.Right>form.content.ClientSize.Width).Select(c=>c.Text+" "+c.Bounds)));
            if(form.address.Top<=form.addressKind.Bottom||form.policy.Top<=form.minutes.Bottom)throw new Exception("Narrow layout does not stack the manual address and policy.");
            form.ClientSize=new Size(1080,606);Application.DoEvents();
            if(!form.artwork.Visible||!form.binding.Visible||form.content.HorizontalScroll.Visible||form.workspace.Width<640)throw new Exception("Wide study artwork obscures the focus controls.");
            form.secondary.Sample();foreach(string name in new[]{"Stats","Sessions","Library","Settings"}){form.binding.Choose(name);Application.DoEvents();if(!form.secondary.Visible||form.content.Visible||form.secondary.Section!=name)throw new Exception("Sidebar page did not open: "+name);}
            form.binding.Choose("Focus");Application.DoEvents();if(!form.content.Visible||!form.footer.Visible||form.secondary.Visible)throw new Exception("Sidebar did not restore Focus choices.");
            form.Close();
        }
        CancellationTest();
        Console.WriteLine("Allowlist UI passed: manual entry, automatic tab updates retain checks, closed tabs retain manual choices, invalid address rejection. No session started.");
    }
    static void CancellationTest(){
        AllowlistHome form=null;var commands=new List<Dictionary<string,object>>();
        form=new AllowlistHome(message=>{
            commands.Add(message);var reply=new Dictionary<string,object>{{"ok",true}};
            if(Convert.ToString(message["command"])=="prepareAllowlist"){
                form.Close();if(form.IsDisposed)throw new Exception("The window closed before startup cleanup.");
                reply["request"]=new Dictionary<string,object>{{"id","cancel-test"}};
            }
            return Task.FromResult(reply);
        });
        using(form){form.preview=true;form.connected=true;form.profiles=new[]{new Dictionary<string,object>{{"clientId","test"}}};form.Location=new Point(-10000,-10000);form.StartPosition=FormStartPosition.Manual;form.Show();form.address.Text="https://study.test/lecture";form.AddAddress();
            var task=form.Begin();var wait=Stopwatch.StartNew();while(!task.IsCompleted&&wait.Elapsed.TotalSeconds<3){Application.DoEvents();System.Threading.Thread.Sleep(10);}if(!task.IsCompleted)throw new Exception("Cancellation did not finish.");task.GetAwaiter().GetResult();
            if(!form.IsDisposed||commands.Any(x=>Convert.ToString(x["command"])=="startAllowlist")||!commands.Any(x=>Convert.ToString(x["command"])=="cancelLecture")||!commands.Any(x=>Convert.ToString(x["command"])=="completeRequest"))throw new Exception("Startup cancellation did not finish cleanup before closing.");
        }
    }
    internal void Render(string path,bool small=false,string section="Focus"){
        preview=true;secondary.Sample();
        apps.Items.Add(new Choice{Kind="app",Title="Notepad · Study notes",Value=@"C:\Study\Notepad.exe"},true);
        pages.Items.Add(new Choice{Kind="url",Title="Page · Chemistry lecture",Value="https://www.youtube.com/watch?v=abcdefghijk"},true);
        pages.Items.Add(new Choice{Kind="site",Title="Website · pw.live",Value="pw.live"},true);
        connected=true;status.Text="Preview · sample choices. No session is running.";UpdateStart();
        if(small)ClientSize=new Size(600,440);StartPosition=FormStartPosition.Manual;Location=new Point(-10000,-10000);Show();Application.DoEvents();
        if(section!="Focus"){binding.Choose(section);Application.DoEvents();}
        using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(0,0,Width,Height));image.Save(path);}Close();
    }
}
