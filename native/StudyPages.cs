using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

/// <summary>Sidebar pages; session authority and persistence stay in the native host.</summary>
internal sealed class StudyPages : Panel {
    readonly Func<Dictionary<string,object>,Task<Dictionary<string,object>>> send;
    readonly Func<Dictionary<string,object>[]> selected;
    readonly Action<Dictionary<string,object>> use;
    readonly Label heading,description,message,outcomes,recent;
    readonly Label[] totals=new Label[4];
    readonly ListBox sessions,library;
    readonly TextBox details;
    readonly Panel statsPage=new Panel{Dock=DockStyle.Fill},sessionsPage=new Panel{Dock=DockStyle.Fill},libraryPage=new Panel{Dock=DockStyle.Fill},settingsPage=new Panel{Dock=DockStyle.Fill};
    readonly NumericUpDown easy=new NumericUpDown{Minimum=1,Maximum=3600,Value=30,Left=28,Top=70,Width=160},hard=new NumericUpDown{Minimum=1,Maximum=3600,Value=300,Left=28,Top=164,Width=160};
    Dictionary<string,object>[] records=new Dictionary<string,object>[0],saved=new Dictionary<string,object>[0];
    string section;
    int generation;
    internal bool Preview;
    internal event Action SettingsChanged;
    internal int EasySeconds{get{return (int)easy.Value;}}
    internal int HardSeconds{get{return (int)hard.Value;}}
    internal string Section{get{return section;}}
    internal StudyPages(Func<Dictionary<string,object>,Task<Dictionary<string,object>>> send,Func<Dictionary<string,object>[]> selected,Action<Dictionary<string,object>> use){
        this.send=send;this.selected=selected;this.use=use;Width=640;Dock=DockStyle.Fill;BackColor=FocusStyle.Background;ForeColor=FocusStyle.Ink;
        heading=Copy("",28,24,560,48,25);heading.Font=new Font("Georgia",25);
        description=Copy("",28,82,560,54,10);description.ForeColor=FocusStyle.Muted;
        message=Copy("",28,134,560,48,9);message.ForeColor=FocusStyle.Accent;
        var body=new Panel{Width=640,Dock=DockStyle.Fill,Padding=new Padding(0,180,0,20)};
        foreach(var page in new[]{statsPage,sessionsPage,libraryPage,settingsPage}){page.Visible=false;page.AutoScroll=true;body.Controls.Add(page);}
        Controls.Add(body);Controls.AddRange(new Control[]{heading,description,message});
        foreach(var label in new[]{heading,description,message})label.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        for(int i=0;i<totals.Length;i++){
            totals[i]=Copy("",28,0,260,92,13);totals[i].BackColor=FocusStyle.Indigo;totals[i].Padding=new Padding(14,12,8,8);statsPage.Controls.Add(totals[i]);
        }
        outcomes=Copy("",28,224,550,150,11);recent=Copy("",28,390,550,240,11);statsPage.Controls.AddRange(new Control[]{outcomes,recent});
        sessions=new ListBox{Left=28,Top=0,Width=550,Height=128,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle,BackColor=FocusStyle.Surface,ForeColor=FocusStyle.Ink,Font=new Font("Segoe UI",10),AccessibleName="Recorded sessions, newest first"};
        details=new TextBox{Left=28,Top=148,Width=550,Height=270,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=FocusStyle.Background,ForeColor=FocusStyle.Ink,Font=new Font("Segoe UI",11),AccessibleName="Selected session summary and event timeline"};
        sessions.Anchor=details.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;sessions.SelectedIndexChanged+=delegate{ShowTimeline();};sessionsPage.Controls.AddRange(new Control[]{sessions,details});
        library=new ListBox{Left=28,Top=0,Width=550,Height=180,BorderStyle=BorderStyle.FixedSingle,BackColor=FocusStyle.Surface,ForeColor=FocusStyle.Ink,AccessibleName="Saved study resources"};library.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        sessions.DrawMode=DrawMode.OwnerDrawFixed;sessions.ItemHeight=56;sessions.DrawItem+=DrawSession;FocusStyle.StyleList(library);
        var save=Button("Save checked Focus choices",28,198,280);save.Click+=async delegate{await Run(async()=>{var items=selected();if(items.Length==0)throw new Exception("Check pages or apps in Focus first, then save them here.");await send(new Dictionary<string,object>{{"command","saveLibrary"},{"entries",items}});await Load();});};
        var open=Button("Use selected resource",28,246,280);open.Click+=delegate{if(library.SelectedIndex>=0)use(saved[library.SelectedIndex]);else message.Text="Select a saved resource first.";};
        var remove=Button("Remove selected saved item",28,294,280);remove.Click+=async delegate{await Run(async()=>{if(library.SelectedIndex<0)throw new Exception("Select a saved resource first.");await send(new Dictionary<string,object>{{"command","removeLibrary"},{"entryId",saved[library.SelectedIndex]["id"]}});await Load();});};
        libraryPage.Controls.AddRange(new Control[]{library,save,open,remove});
        settingsPage.Controls.Add(Copy("Easy · wait before confirming an early exit",28,20,540,35,12));settingsPage.Controls.Add(easy);
        settingsPage.Controls.Add(Copy("Hard · wait, then type END",28,114,540,35,12));settingsPage.Controls.Add(hard);
        var easyUnits=Copy("seconds",204,75,300,28,10);var hardUnits=Copy("seconds (5 minutes)",204,169,300,28,10);settingsPage.Controls.AddRange(new Control[]{easyUnits,hardUnits});
        hard.ValueChanged+=delegate{hardUnits.Text="seconds ("+(hard.Value/60).ToString("0.#")+" minutes)";};
        settingsPage.Controls.Add(Copy("Seconds · 1–3600 each. Hard must be at least as long as Easy.\n\nExtreme has no normal early exit before timer completion.\nSafety recovery stays available.\n\nChanges apply to your next session in this window.\nNo study choices are saved automatically.",28,216,540,150,10));
        settingsPage.Controls.Add(Copy("During study, use the floating panel to pause/resume the timer, request or cancel an exit, and hide the controls.\n\nShow controls: Ctrl + Shift + F\nIndependent recovery: hold Ctrl + Alt + Shift + F12 for 8 seconds.\nVoluntary emergency exits remain limited to two per day.",28,394,540,160,10));
        foreach(var number in new[]{easy,hard}){number.BackColor=FocusStyle.Surface;number.ForeColor=FocusStyle.Ink;number.Font=new Font("Segoe UI",14);number.ValueChanged+=delegate{if(SettingsChanged!=null)SettingsChanged();};}
        SizeChanged+=delegate{ArrangePages();};foreach(var page in new[]{statsPage,sessionsPage,libraryPage,settingsPage})page.SizeChanged+=delegate{ArrangePages();};ArrangePages();
    }
    void ArrangePages(){
        sessions.Width=details.Width=Math.Max(160,sessionsPage.ClientSize.Width-56);library.Width=Math.Max(160,libraryPage.ClientSize.Width-56);
        details.Height=Math.Max(270,sessionsPage.ClientSize.Height-details.Top-20);
        foreach(var page in new[]{statsPage,sessionsPage,libraryPage,settingsPage})foreach(Control control in page.Controls)if(control is Label&&!totals.Contains(control))control.Width=Math.Max(100,page.ClientSize.Width-control.Left-28);
        int width=Math.Max(160,statsPage.ClientSize.Width-56),columns=width>=420?2:1;
        for(int i=0;i<totals.Length;i++){totals[i].SetBounds(28+(i%columns)*((width-12)/columns+12),(i/columns)*104,(width-(columns-1)*12)/columns,92);}
        outcomes.Top=((totals.Length+columns-1)/columns)*104+16;
        outcomes.Height=Math.Max(150,TextRenderer.MeasureText(outcomes.Text,outcomes.Font,new Size(outcomes.Width,Int32.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+8);
        recent.Top=outcomes.Bottom+16;recent.Height=Math.Max(240,TextRenderer.MeasureText(recent.Text,recent.Font,new Size(recent.Width,Int32.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+8);
    }
    static Label Copy(string text,int x,int y,int width,int height,float size){return new Label{Text=text,Left=x,Top=y,Width=width,Height=height,UseMnemonic=false,Font=new Font("Segoe UI",size)};}
    static Button Button(string text,int x,int y,int width){return new FocusButton{Text=text,Quiet=true,Left=x,Top=y,Width=width,Height=36};}
    internal void ValidateWaits(){if(HardSeconds<EasySeconds)throw new Exception("Hard's exit wait must be at least as long as Easy's. Adjust it in Settings.");}
    internal void RestoreWait(string level,double milliseconds){
        decimal seconds=Math.Max(1,Math.Min(3600,(decimal)milliseconds/1000));
        if(level=="easy"){easy.Value=seconds;hard.Value=Math.Max(hard.Value,seconds);}
        if(level=="hard"){hard.Value=seconds;easy.Value=Math.Min(easy.Value,seconds);}
    }
    internal async Task ShowSection(string name){
        section=name;generation++;message.Text="";heading.Text=name;
        statsPage.Visible=name=="Stats";sessionsPage.Visible=name=="Sessions";libraryPage.Visible=name=="Library";settingsPage.Visible=name=="Settings";
        description.Text=name=="Stats"?"Your last 30 recorded sessions. Timer time excludes timer pauses; it does not measure attention.":name=="Sessions"?"Newest first. Select a session for its time, allowed resources and event history.":name=="Library"?"Save resources deliberately. Use one to add it to your next Focus choices.":"Choose your early-exit waits before starting. Active sessions keep their original wait.";
        if(Preview)description.Text+="\nPreview only · sample records and resources.";
        if(name!="Settings"&&!Preview)await Run(Load);else RenderData();
    }
    async Task Run(Func<Task> action){try{await action();}catch(Exception error){if(!IsDisposed)message.Text=error.Message;}}
    async Task Load(){
        int expected=generation;var result=await send(new Dictionary<string,object>{{"command","sessionRecords"}});if(IsDisposed||generation!=expected)return;
        records=AllowlistSession.Objects(result["sessions"]);saved=AllowlistSession.Objects(result["library"]);message.Text=Convert.ToString(result["recordsIssue"]);RenderData();
    }
    static double Number(Dictionary<string,object> item,string key){return item.ContainsKey(key)&&item[key]!=null?Convert.ToDouble(item[key]):0;}
    static string ValueText(Dictionary<string,object> item,string key){return item.ContainsKey(key)?Convert.ToString(item[key]):"";}
    static DateTime? LocalDate(double value){return Double.IsNaN(value)||Double.IsInfinity(value)||value<=0||value>253402300799999?null:(DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(value).ToLocalTime();}
    static string Time(double value){var date=LocalDate(value);return date.HasValue?date.Value.ToString("ddd, dd MMM yyyy · HH:mm:ss"):"Time not recorded";}
    static bool HasTime(Dictionary<string,object> record){return record.ContainsKey("focusMs")&&record["focusMs"]!=null;}
    static string Count(int value,string word){return value+" "+word+(value==1?"":"s");}
    static string Duration(double milliseconds){
        if(Double.IsNaN(milliseconds)||Double.IsInfinity(milliseconds)||milliseconds<0)return "Unavailable";
        var time=TimeSpan.FromSeconds(Math.Floor(milliseconds/1000));
        return time.TotalHours>=1?String.Format("{0}h {1:00}m {2:00}s",(int)time.TotalHours,time.Minutes,time.Seconds):time.TotalMinutes>=1?String.Format("{0}m {1:00}s",(int)time.TotalMinutes,time.Seconds):time.Seconds+"s";
    }
    static string Category(string reason){
        if(new[]{"window-switch-failed","restriction-failed","browser-connection-lost","guard-error","guard-unresponsive","guard-lost","guard-closed","browser-closed","allowed-resources-closed","startup-failed","startup-timeout"}.Contains(reason))return "protection";
        return reason=="recovery"||reason=="emergency"?"safety":reason;
    }
    static string Reason(string reason){
        switch(reason){
            case "timer":return "Completed";case "early":return "Ended early";case "shutdown":return "Saved at Windows shutdown";
            case "window-switch-failed":return "Protection stopped: app switching";case "restriction-failed":return "Protection check failed";
            case "voluntary-emergency":return "Voluntary emergency exit";case "recovery":case "emergency":return "Independent safety recovery";
            case "browser-connection-lost":return "Browser connection lost";case "browser-closed":return "Study browser closed";
            case "allowed-resources-closed":return "Allowed study windows closed";case "guard-error":return "Protection encountered an error";
            case "guard-unresponsive":return "Protection stopped responding";case "guard-lost":case "guard-closed":return "Protection stopped unexpectedly";
            case "startup-failed":case "startup-timeout":return "Session could not start";case "startup-cancelled":return "Start cancelled";
            case "":return "Outcome not recorded";default:return reason.Replace('-',' ');
        }
    }
    sealed class SessionItem {
        internal readonly Dictionary<string,object> Record;
        internal SessionItem(Dictionary<string,object> record){Record=record;}
        public override string ToString(){return Reason(ValueText(Record,"reason"))+" · "+Time(Number(Record,"startedAt"))+" · "+ValueText(Record,"level");}
    }
    void DrawSession(object sender,DrawItemEventArgs args){
        if(args.Index<0||args.Index>=sessions.Items.Count)return;bool active=(args.State&DrawItemState.Selected)!=0;
        using(var brush=new SolidBrush(active?FocusStyle.Accent:FocusStyle.Surface))args.Graphics.FillRectangle(brush,args.Bounds);
        var record=((SessionItem)sessions.Items[args.Index]).Record;Color ink=active?FocusStyle.AccentInk:FocusStyle.Ink;
        var flags=TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(args.Graphics,Reason(ValueText(record,"reason"))+" · "+(HasTime(record)?Duration(Number(record,"focusMs")):"Time unavailable"),sessions.Font,new Rectangle(10,args.Bounds.Top+6,args.Bounds.Width-20,23),ink,flags);
        TextRenderer.DrawText(args.Graphics,Time(Number(record,"startedAt"))+" · "+ValueText(record,"level").ToUpperInvariant(),sessions.Font,new Rectangle(10,args.Bounds.Top+29,args.Bounds.Width-20,21),active?ink:FocusStyle.Muted,flags);
        args.DrawFocusRectangle();
    }
    void RenderData(){
        if(Preview)message.Text="Preview · sample records and resources. No session is running.";
        var timed=records.Where(HasTime).ToArray();double focus=timed.Sum(x=>Number(x,"focusMs"));
        var today=timed.Where(x=>LocalDate(Number(x,"startedAt")).GetValueOrDefault().Date==DateTime.Today).ToArray();
        totals[0].Text="RECORDED TIMER TIME\n"+(timed.Length==0?"—":Duration(focus));
        totals[1].Text="STARTED TODAY\n"+(today.Length==0?"—":Duration(today.Sum(x=>Number(x,"focusMs"))))+" · "+today.Length+" timed sessions";
        totals[2].Text="COMPLETED\n"+records.Count(x=>ValueText(x,"reason")=="timer")+" of "+records.Length+" recorded sessions";
        totals[3].Text="AVERAGE TIMER TIME\n"+(timed.Length==0?"—":Duration(focus/timed.Length));
        outcomes.Text="SESSION OUTCOMES\n"+String.Format("Early exits: {0}    ·    Emergency exits: {1}\nProtection stops: {2}    ·    Safety recoveries: {3}\nSaved at shutdown: {4}    ·    Other outcomes: {5}",records.Count(x=>Category(ValueText(x,"reason"))=="early"),records.Count(x=>Category(ValueText(x,"reason"))=="voluntary-emergency"),records.Count(x=>Category(ValueText(x,"reason"))=="protection"),records.Count(x=>Category(ValueText(x,"reason"))=="safety"),records.Count(x=>Category(ValueText(x,"reason"))=="shutdown"),records.Count(x=>!new[]{"timer","early","voluntary-emergency","protection","safety","shutdown"}.Contains(Category(ValueText(x,"reason")))))+"\n\n"+timed.Length+" sessions have timing; "+(records.Length-timed.Length)+" do not. Averages use timed records only.";
        var week=new StringBuilder("LAST 7 DAYS · grouped by session start date\n");
        for(int day=0;day<7;day++){var date=DateTime.Today.AddDays(-day);var daily=timed.Where(x=>LocalDate(Number(x,"startedAt")).GetValueOrDefault().Date==date).ToArray();week.AppendLine(date.ToString("ddd, dd MMM")+"    "+(daily.Length==0?"No timed records":Duration(daily.Sum(x=>Number(x,"focusMs")))+" · "+daily.Length+" sessions"));}
        recent.Text=records.Length==0?"No sessions recorded yet. Your first ended session will appear here.":week.ToString();
        var previous=sessions.SelectedItem as SessionItem;string selectedId=previous==null?"":ValueText(previous.Record,"id");
        sessions.BeginUpdate();sessions.Items.Clear();foreach(var record in records)sessions.Items.Add(new SessionItem(record));
        if(sessions.Items.Count>0)sessions.SelectedIndex=Math.Max(0,Array.FindIndex(records,record=>ValueText(record,"id")==selectedId));else details.Text="No recorded sessions yet. New sessions will appear here when they end.";sessions.EndUpdate();
        library.Items.Clear();foreach(var entry in saved){string kind=ValueText(entry,"kind");library.Items.Add(ValueText(entry,"title")+" · "+(kind=="url"?"Page":kind=="site"?"Whole website":"App"));}
        if(saved.Length==0&&section=="Library")message.Text="Your library is empty. Check resources in Focus, then choose Save checked Focus choices.";
        ArrangePages();
    }
    void ShowTimeline(){
        var selectedSession=sessions.SelectedItem as SessionItem;if(selectedSession==null)return;var record=selectedSession.Record;var text=new StringBuilder();
        text.AppendLine("SESSION SUMMARY");text.AppendLine(Reason(ValueText(record,"reason"))+" · "+ValueText(record,"level").ToUpperInvariant());
        text.AppendLine("Timer time: "+(HasTime(record)?Duration(Number(record,"focusMs")):"Unavailable for this older record"));
        text.AppendLine("Planned duration: "+(Number(record,"durationMs")>0?Duration(Number(record,"durationMs")):"Not recorded"));
        if(Number(record,"exitWaitMs")>0)text.AppendLine("Early-exit wait: "+Duration(Number(record,"exitWaitMs")));
        text.AppendLine("Started: "+Time(Number(record,"startedAt")));text.AppendLine("Ended: "+Time(Number(record,"endedAt")));
        var events=AllowlistSession.Objects(record.ContainsKey("events")?record["events"]:new object[0]);
        text.AppendLine(events.Length==0?"Event counts: unavailable for this older record.":"Recorded events: "+Count(events.Count(x=>ValueText(x,"kind")=="paused"),"pause")+" · "+Count(events.Count(x=>ValueText(x,"kind")=="exit-requested"),"exit request")+" · "+Count(events.Count(x=>ValueText(x,"kind")=="exit-cancelled"),"cancelled request"));
        if(events.Length>=128)text.AppendLine("Only the start and latest 127 events are retained. Event counts may be partial.");
        text.AppendLine("Timer pauses are excluded. Video pauses and buffering do not pause the timer.");
        if(ValueText(record,"issue")!=""){text.AppendLine();text.AppendLine("RECORDED ISSUE");text.AppendLine(ValueText(record,"issue"));}
        if(record.ContainsKey("choices")){
            text.AppendLine();text.AppendLine("ALLOWED RESOURCES · configured choices, not measured usage");
            foreach(var choice in (System.Collections.IEnumerable)record["choices"])text.AppendLine("• "+Convert.ToString(choice));
            if(Number(record,"choiceCount")>20)text.AppendLine("… "+Number(record,"choiceCount")+" resources were configured in total.");
        }
        text.AppendLine();text.AppendLine("EVENT TIMELINE · local time");
        foreach(var item in events){
            string kind=ValueText(item,"kind"),detail=ValueText(item,"detail");
            string label=kind=="started"?"Session started":kind=="paused"?"Timer paused":kind=="resumed"?"Timer resumed":kind=="exit-requested"?"Early exit requested":kind=="exit-cancelled"?"Early exit cancelled · full wait resets":kind=="ended"?Reason(ValueText(record,"reason")):kind.Replace('-',' ');
            text.AppendLine(Time(Number(item,"at"))) ;text.AppendLine("  "+label+(detail==""||kind=="ended"?"":" · "+detail));text.AppendLine();
        }
        if(events.Length==0)text.AppendLine("No event history available for this older session.");
        details.Text=text.ToString();details.SelectionStart=0;details.ScrollToCaret();
    }
    internal void Sample(){
        Preview=true;double now=(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;
        records=new[]{new Dictionary<string,object>{{"id","sample"},{"level","hard"},{"startedAt",now-1620000},{"endedAt",now},{"durationMs",1500000},{"exitWaitMs",300000},{"focusMs",1500000},{"reason","timer"},{"choices",new[]{"Page · Chemistry lecture","App · Notepad"}},{"events",new[]{new Dictionary<string,object>{{"at",now-1620000},{"kind","started"},{"detail",""}},new Dictionary<string,object>{{"at",now-1200000},{"kind","paused"},{"detail","Manual timer control"}},new Dictionary<string,object>{{"at",now-1080000},{"kind","resumed"},{"detail","Manual timer control"}},new Dictionary<string,object>{{"at",now-600000},{"kind","exit-requested"},{"detail",""}},new Dictionary<string,object>{{"at",now-540000},{"kind","exit-cancelled"},{"detail",""}},new Dictionary<string,object>{{"at",now},{"kind","ended"},{"detail","timer"}}}}},
            new Dictionary<string,object>{{"id","sample-early"},{"level","easy"},{"startedAt",now-7200000},{"endedAt",now-6600000},{"durationMs",1200000},{"focusMs",600000},{"reason","early"}},
            new Dictionary<string,object>{{"id","sample-older"},{"level","hard"},{"startedAt",now-86400000},{"focusMs",null},{"reason","window-switch-failed"},{"issue","Windows could not bring your study window back."}}};
        saved=new[]{new Dictionary<string,object>{{"id","sample-resource"},{"kind","url"},{"title","Chemistry lecture"},{"value","https://www.youtube.com/watch?v=abcdefghijk"}}};
    }
    internal static async Task IntegrationTest(){
        var entries=new List<Dictionary<string,object>>();bool used=false;
        Func<Dictionary<string,object>,Task<Dictionary<string,object>>> fake=command=>{
            string kind=Convert.ToString(command["command"]);
            if(kind=="saveLibrary")entries.Add(new Dictionary<string,object>{{"id","test-resource"},{"kind","url"},{"value","https://study.test/lesson"},{"title","Test lecture"}});
            if(kind=="removeLibrary")entries.Clear();
            return Task.FromResult(new Dictionary<string,object>{{"sessions",new object[0]},{"library",entries.ToArray()},{"recordsIssue",""}});
        };
        using(var form=new Form{Location=new Point(-10000,-10000),StartPosition=FormStartPosition.Manual,ClientSize=new Size(640,606)})
        using(var pages=new StudyPages(fake,()=>new[]{new Dictionary<string,object>{{"kind","url"},{"value","https://study.test/lesson"}}},item=>used=Convert.ToString(item["id"])=="test-resource")){
            form.Controls.Add(pages);form.Show();Application.DoEvents();pages.Sample();await pages.ShowSection("Stats");
            if(!pages.totals[0].Text.Contains("35m 00s")||!pages.totals[3].Text.Contains("17m 30s")||!pages.outcomes.Text.Contains("Protection stops: 1")||!pages.outcomes.Text.Contains("2 sessions have timing; 1 do not"))throw new Exception("Stats miscounted mixed outcomes or unavailable older timing.");
            await pages.ShowSection("Sessions");
            if(!pages.details.Text.Contains("25m 00s")||!pages.details.Text.Contains("1 pause · 1 exit request · 1 cancelled request")||!pages.details.Text.Contains("full wait resets"))throw new Exception("Readable session summary lost timing or exit events.");
            pages.sessions.SelectedIndex=2;pages.RenderData();if(pages.sessions.SelectedIndex!=2||!pages.details.Text.Contains("Unavailable for this older record")||!pages.details.Text.Contains("Event counts: unavailable"))throw new Exception("Session selection or older missing time was not preserved.");
            if(Duration(3661000)!="1h 01m 01s"||Duration(0)!="0s"||Category("recovery")!="safety"||Category("unknown")!="unknown")throw new Exception("Duration boundaries or outcome categories were misrepresented.");
            form.ClientSize=new Size(400,606);Application.DoEvents();if(pages.totals.Any(label=>label.Right>pages.statsPage.ClientSize.Width)||pages.totals[0].Bounds.IntersectsWith(pages.totals[1].Bounds))throw new Exception("Stats cards overflowed or overlapped at narrow width.");
            form.ClientSize=new Size(640,606);pages.Preview=false;await pages.ShowSection("Library");
            pages.libraryPage.Controls.OfType<Button>().Single(button=>button.Text=="Save checked Focus choices").PerformClick();
            if(pages.library.Items.Count!=1)throw new Exception("Library Save did not update the page.");
            pages.library.SelectedIndex=0;pages.libraryPage.Controls.OfType<Button>().Single(button=>button.Text=="Use selected resource").PerformClick();
            if(!used)throw new Exception("Library Use did not return the chosen resource.");
            pages.libraryPage.Controls.OfType<Button>().Single(button=>button.Text=="Remove selected saved item").PerformClick();
            if(pages.library.Items.Count!=0||entries.Count!=0)throw new Exception("Library Remove did not persist.");
            await pages.ShowSection("Settings");pages.RestoreWait("hard",120000);if(pages.HardSeconds!=120)throw new Exception("Custom Hard wait did not update.");
            pages.hard.Value=1;bool rejected=false;try{pages.ValidateWaits();}catch{rejected=true;}if(!rejected)throw new Exception("Settings accepted a shorter Hard wait than Easy.");
            form.Close();
        }
        Console.WriteLine("Sidebar UI passed: mixed-outcome stats, unavailable timing, readable event counts, selection retention, narrow layout, explicit library save/use/remove and adjustable wait validation. Fake storage; no browser or focus session.");
    }
}
