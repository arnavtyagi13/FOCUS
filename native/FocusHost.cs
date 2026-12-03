using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// No HTTP listener, hosts-file edits, services, scheduled tasks or admin permissions.
internal static class FocusHost {
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 1048576 };
    // Tests use an isolated workspace directory; normal installs use LocalAppData.
    static readonly string DataDir = Environment.GetEnvironmentVariable("FOCUS_TEST_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusStudy");
    static readonly string StatePath = Path.Combine(DataDir, "session.json");
    static readonly string RecordsPath = Path.Combine(DataDir, "desktop-records.json");
    static readonly EmergencyBudget Budget=new EmergencyBudget(DataDir);
    static readonly StudyData Study=new StudyData(DataDir);
    static readonly LectureBridge Bridge=new LectureBridge(DataDir);
    internal static string LectureStatePath {get{return StatePath;}}
    static string HelperPath { get { string own=Process.GetCurrentProcess().MainModule.FileName;return Path.GetFileNameWithoutExtension(own).Equals("FocusHost",StringComparison.OrdinalIgnoreCase)?own:Path.Combine(Path.GetDirectoryName(own),"dist","FocusHost.exe"); } }
    static string ConnectionName { get { using(var sha=SHA256.Create())return @"Local\FocusBrowser-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(DataDir))).Replace("-","").Substring(0,24)+"-v7"; } }
    static bool BrowserConnected() { try { using(var e=EventWaitHandle.OpenExisting(ConnectionName))return true; } catch(WaitHandleCannotBeOpenedException){return false;} }
    static Dictionary<string,object> GuardPulse(string id) {
        return Locked(()=>{
            var s=Read();if(!IsManaged(s)||Text(s,"id")!=id||!Active(s))throw new Exception("The guard session has ended.");
            int pid=Process.GetCurrentProcess().Id;
            if(Number(s,"guardPid")!=0&&Number(s,"guardPid")!=pid)throw new Exception("Guard identity changed.");
            s["guardPid"]=pid;s["lastGuardAt"]=Now();Write(s);return Status(s);
        });
    }
    internal static void RequestBrowserFocus(string id,IntPtr handle){
        Locked(()=>{
            var s=Read();
            if(s!=null && Text(s,"id")==id && Active(s) && Number(s,"guardPid")==Process.GetCurrentProcess().Id){
                s["restoreHandle"]=handle.ToInt64().ToString();s["restoreAt"]=Now();Write(s);
            }
            return true;
        });
    }
    internal static Dictionary<string,object> DesktopRequest(Dictionary<string,object> message) { return Handle(message); }
    internal static Dictionary<string,object> PrepareWorkspace(string id){
        return Locked(()=>{
            var s=Read();
            if(s==null||Text(s,"id")!=id||!Active(s))throw new Exception("The study session has ended.");
            var apps=new HashSet<string>(Strings(s,"allowedApps"),StringComparer.OrdinalIgnoreCase);
            var browsers=new HashSet<string>(AllowlistSession.Objects(s["browserWindows"]).Select(window=>Convert.ToString(window["browserHandle"])));
            bool initial=!s.ContainsKey("workspaceWindows");
            var previous=!initial?AllowlistSession.Objects(s["workspaceWindows"]).Where(StudyWorkspace.Matches).ToList():new List<Dictionary<string,object>>();
            foreach(var window in DesktopResources.Windows().Where(window=>apps.Contains(Convert.ToString(window["path"]))||browsers.Contains(Convert.ToString(window["handle"])))){
                bool tracked=previous.Any(old=>Text(old,"handle")==Text(window,"handle")&&Text(old,"pid")==Text(window,"pid")&&Text(old,"started")==Text(window,"started"));
                // New owned dialogs inherit the tracked owner's temporary topmost state;
                // restoring the owner also restores them, without preserving that inheritance.
                if(!tracked&&(initial||!Convert.ToBoolean(window["owned"])))previous.Add(StudyWorkspace.Describe(window));
            }
            var windows=previous.ToArray();
            if(windows.Length==0)throw new Exception("Open an allowed study window before starting.");
            s["workspaceWindows"]=windows;
            s["guardDesktop"]=DesktopResources.CurrentDesktop();s["inputDesktop"]=DesktopResources.InputDesktop();
            Write(s);return s;
        });
    }
    internal static Dictionary<string,object> SystemPause(string id,int cause,bool pause,bool shutdown=false){
        return Locked(()=>{
            var s=Read();
            if(s==null||Text(s,"id")!=id||Text(s,"stopped")=="True")return s;
            bool wasPaused=Number(s,"timerPausedAt")>0;
            int reasons=(int)Number(s,"systemPauseReasons");
            // Duplicate lock/wake notifications must preserve manual-pause ownership.
            if(!shutdown && (pause?(reasons&cause)!=0:(reasons&cause)==0))return s;
            if(pause){
                if(Number(s,"timerPausedAt")==0 && Number(s,"endsAt")<=Now()){
                    s["stopped"]=true;s["finishReason"]="timer";Write(s);return s;
                }
                if(reasons==0)s["systemOwnsPause"]=Number(s,"timerPausedAt")==0;
                reasons|=cause;
                if(Number(s,"timerPausedAt")==0){s["remainingMs"]=Math.Max(0,Number(s,"endsAt")-Now());s["timerPausedAt"]=Now();}
            }else{
                reasons&=~cause;
                if(reasons==0&&Text(s,"systemOwnsPause")=="True"){
                    s["endsAt"]=Now()+Number(s,"remainingMs");s["timerPausedAt"]=null;s["systemOwnsPause"]=false;
                }
            }
            s["systemPauseReasons"]=reasons;
            if(shutdown){s["stopped"]=true;s["finishReason"]="shutdown";}
            StudyData.TimerChanged(s,wasPaused,Now(),"Windows lock/sleep/shutdown");
            Write(s);return s;
        });
    }
    static bool IsManaged(Dictionary<string,object> s){return s!=null&&(Text(s,"source")=="lecture"||Text(s,"source")=="allowlist");}
    static bool IsLecture(Dictionary<string,object> s){return s!=null&&Text(s,"source")=="lecture";}
    static Dictionary<string,object> Snapshot(){return Locked(Read);}
    internal static void StopLecture(string id,string reason,string issue=null){Locked(()=>{var s=Read();if(s!=null&&Text(s,"id")==id&&IsManaged(s)){if(IsLecture(s))LectureTarget.Release(s);StudyWorkspace.Restore(s);if(Text(s,"stopped")!="True"){s["stopped"]=true;s["finishReason"]=reason;if(issue!=null)s["lastIssue"]=issue;Write(s);}}return true;});}
    static readonly string[] ProtectedNames = { "focushost", "explorer", "taskmgr", "cmd", "powershell", "pwsh", "msedge", "chrome", "firefox", "brave", "opera", "regedit", "mmc", "conhost", "code", "devenv", "applicationframehost", "systemsettings" };
    static readonly Mutex StateMutex = new Mutex(false, ConnectionName+"-state");
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint size; public uint time; }
    static double Now() { return (DateTime.UtcNow - new DateTime(1970,1,1)).TotalMilliseconds; }
    static Dictionary<string,object> Obj(object value) { return value as Dictionary<string,object>; }
    static string Text(Dictionary<string,object> d, string key) { return d.ContainsKey(key) ? Convert.ToString(d[key]) : ""; }
    static double Number(Dictionary<string,object> d, string key) { return d.ContainsKey(key) && d[key] != null ? Convert.ToDouble(d[key]) : 0; }
    static string[] Strings(Dictionary<string,object> d, string key) {
        if (!d.ContainsKey(key) || d[key] == null) return new string[0];
        var values = d[key] as IEnumerable;
        if (values == null || d[key] is string) throw new Exception("Invalid app selection.");
        return values.Cast<object>().Select(Convert.ToString).ToArray();
    }
    static bool Active(Dictionary<string,object> s) { return s != null && (Number(s,"timerPausedAt")>0||Number(s,"endsAt") > Now()) && Text(s,"stopped") != "True"; }
    static T Locked<T>(Func<T> action) {
        bool held = false;
        try { try { held = StateMutex.WaitOne(5000); } catch (AbandonedMutexException) { held = true; }
            if (!held) throw new Exception("Windows helper is busy. Try again.");
            return action();
        } finally { if (held) StateMutex.ReleaseMutex(); }
    }
    static Dictionary<string,object> Read() {
        return LocalJsonStore.Read(StatePath);
    }
    static void Write(Dictionary<string,object> s) {
        if(IsManaged(s)&&Text(s,"stopped")=="True"){
            try{Study.Finish(s,Now());s["recordsIssue"]="";}
            catch(Exception error){s["recordsIssue"]="Session records could not be saved: "+error.Message;}
        }
        s["revision"]=Number(s,"revision")+1;
        LocalJsonStore.Write(StatePath,s);
    }
    static Dictionary<string,object> Records() {
        return LocalJsonStore.Read(RecordsPath)??new Dictionary<string,object>{{"history",new object[0]}};
    }
    static void SaveRecords(Dictionary<string,object> records) {
        LocalJsonStore.Write(RecordsPath,records,1048576,true);
    }
    static void Archive(Dictionary<string,object> s,string reason) {
        if(s==null||Text(s,"source")!="desktop")return;
        var records=Records();var history=((IEnumerable)records["history"]).Cast<object>().Select(Obj).Where(x=>x!=null&&Text(x,"id")!=Text(s,"id")).ToList();
        s["finishedAt"]=Math.Min(Now(),Number(s,"endsAt"));s["reason"]=reason;history.Insert(0,s);records["history"]=history.Take(30).ToArray();SaveRecords(records);
    }
    static Dictionary<string,object> OK() { return new Dictionary<string,object> { {"ok",true} }; }
    static Dictionary<string,object> Status(Dictionary<string,object> s) {
        var r = OK(); r["active"] = Active(s);r["browserConnected"]=BrowserConnected();r["session"]=s;
        r["recordsIssue"]=s==null?"":Text(s,"recordsIssue");
        r["request"]=Bridge.Request;r["candidate"]=Bridge.Candidate;r["profiles"]=Bridge.Profiles;r["ready"]=Bridge.Ready;
        r["guardResponsive"]=Active(s)&&IsManaged(s)&&Number(s,"lastGuardAt")>0&&Now()-Number(s,"lastGuardAt")<6000;
        r["quotaIssue"]="";try{r["emergencyRemaining"]=Budget.Remaining(DateTime.Now);}catch(Exception error){r["emergencyRemaining"]=0;r["quotaIssue"]=error.Message;}
        if (s != null) { r["id"] = Text(s,"id"); r["appSeconds"] = s.ContainsKey("appSeconds") ? s["appSeconds"] : new Dictionary<string,object>(); r["exitAt"] = s.ContainsKey("exitAt") ? s["exitAt"] : null; r["lastIssue"] = Text(s,"lastIssue"); r["guardPid"] = Number(s,"guardPid"); }
        return r;
    }
    static bool Protected(string path) {
        string full = Path.GetFullPath(path);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        string self = Process.GetCurrentProcess().MainModule.FileName;
        string desktop=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(HelperPath)),"Focus Desktop.exe");
        return full.StartsWith(windows,StringComparison.OrdinalIgnoreCase) || full.Equals(self,StringComparison.OrdinalIgnoreCase) || full.Equals(desktop,StringComparison.OrdinalIgnoreCase) || ProtectedNames.Contains(Path.GetFileNameWithoutExtension(full).ToLowerInvariant());
    }
    internal static string[] ValidatePaths(string[] paths, bool blocked) {
        if (paths.Length > 30) throw new Exception("Choose up to 30 apps.");
        return paths.Select(p => {
            if (!Path.IsPathRooted(p) || p.StartsWith(@"\\") || !p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) || !File.Exists(p)) throw new Exception("Select an existing local executable: " + p);
            string full = Path.GetFullPath(p);
            if (blocked && Protected(full)) throw new Exception("Windows controls, browsers and development tools cannot be blocked in this preview: " + Path.GetFileName(full));
            return full;
        }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    static Dictionary<string,object> ValidateSession(Dictionary<string,object> source) {
        if (source == null) throw new Exception("Missing session.");
        Guid id;
        if (!Guid.TryParse(Text(source,"id"),out id)) throw new Exception("Invalid session ID.");
        string level = Text(source,"level");
        if (level != "easy" && level != "hard" && level != "extreme") throw new Exception("Invalid exit level.");
        double end = Number(source,"endsAt"), start = Number(source,"startedAt"), now = Now();
        if (Double.IsNaN(start) || Double.IsInfinity(start) || Double.IsNaN(end) || Double.IsInfinity(end) || end <= now || end > now + 480 * 60000 + 1000 || Math.Abs(start-now) > 60000) throw new Exception("Invalid session deadline.");
        if(Text(source,"source")=="allowlist")return AllowlistSession.Validate(source);
        var study = ValidatePaths(Strings(source,"studyApps"),false); var blocked = ValidatePaths(Strings(source,"blockedApps"),true);
        if (study.Intersect(blocked,StringComparer.OrdinalIgnoreCase).Any()) throw new Exception("Study apps cannot also be blocked.");
        var sites=Strings(source,"sites");var lectures=Strings(source,"lectures");
        if(sites.Length>100||sites.Any(d=>!Regex.IsMatch(d,@"^(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,63}$")))throw new Exception("Use website domains such as web.whatsapp.com.");
        bool platformLecture=Text(source,"source")=="lecture"&&Text(source,"platform")!=""&&Text(source,"platform")!="youtube";
        if(lectures.Length>30||(!platformLecture&&lectures.Any(v=>!Regex.IsMatch(v,@"^[a-zA-Z0-9_-]{11}$"))))throw new Exception("Invalid lecture selection.");
        var tasks=new List<Dictionary<string,object>>();
        if(source.ContainsKey("tasks")&&source["tasks"] is IEnumerable)foreach(object item in (IEnumerable)source["tasks"]) {var task=Obj(item);if(task==null)continue;string text=Text(task,"text");if(text.Length>200)text=text.Substring(0,200);if(text.Length>0&&tasks.Count<20)tasks.Add(new Dictionary<string,object>{{"text",text},{"done",false}});}
        var session=new Dictionary<string,object> {{"id",id.ToString()},{"source",Text(source,"source")=="desktop"?"desktop":Text(source,"source")=="lecture"?"lecture":"browser"},{"level",level},{"startedAt",start},{"endsAt",end},{"studyApps",study},{"blockedApps",blocked},{"sites",sites},{"lectures",lectures},{"tasks",tasks.ToArray()},{"lectureSeconds",new Dictionary<string,object>()},{"exitAt",null},{"appSeconds",new Dictionary<string,object>()},{"stopped",false},{"lastIssue",""}};
        if(IsLecture(session)){
            if(lectures.Length!=1||study.Length+blocked.Length+sites.Length+tasks.Count!=0)throw new Exception("Lecture focus requires exactly one selected video.");
            foreach(string key in new[]{"browserHandle","browserPid","browserStarted","lockedTabId","lockedWindowId","previousWindow","ownerClientId"}){if(!source.ContainsKey(key))throw new Exception("Missing lecture window binding.");session[key]=source[key];}
            if(!LectureTarget.Matches(session,true))throw new Exception("Return to the lecture window and click Start again.");
            session["browserWasTopmost"]=source.ContainsKey("browserWasTopmost")&&Convert.ToBoolean(source["browserWasTopmost"]);
            foreach(string key in new[]{"platform","platformLabel","lockedPageUrl","lockedFrameId","lockedFrameUrl","lectureIdentity"})if(source.ContainsKey(key))session[key]=source[key];
            if(platformLecture){Uri url;if(!Uri.TryCreate(Text(source,"lockedPageUrl"),UriKind.Absolute,out url)||url.Scheme!="https"||lectures[0].Length>2048)throw new Exception("Invalid lecture page.");}
            session["durationMs"]=end-start;session["timerPausedAt"]=null;session["panelVisible"]=true;
            session["lectureLock"]=true;session["lectureTitle"]=Text(source,"lectureTitle").Substring(0,Math.Min(200,Text(source,"lectureTitle").Length));session["playback"]="paused";session["lastBrowserAt"]=now;
        }
        session["exitWaitMs"]=LecturePolicy.ExitWaitMs(source);
        return session;
    }
    static void RequireId(Dictionary<string,object> s, Dictionary<string,object> message) {
        if (s == null || Text(s,"id") != Text(message,"id")) throw new Exception("This Windows session no longer exists.");
    }
    static Dictionary<string,object> Handle(Dictionary<string,object> m) {
        string command = Text(m,"command");
        if(command=="bindWindow")return DesktopResources.Bind(Text(m,"token"));
        if(command=="openApps"){var r=OK();r["apps"]=DesktopResources.Windows().Where(DesktopResources.IsStudyApp).ToArray();return r;}
        if(command=="prepareLecture")return LectureTarget.Capture();
        if(command=="cancelLecture"){
            string reason=Text(m,"reason");
            if(!new[]{"restriction-failed","helper-unavailable","tab-closed"}.Contains(reason))reason="recovery";
            string issue=Text(m,"issue");
            StopLecture(Text(m,"id"),reason,issue.Length==0?null:issue.Substring(0,Math.Min(issue.Length,240)));
            return OK();
        }
        if(command=="startLecture"||command=="startAllowlist"){
            var input=Obj(m.ContainsKey("session")?m["session"]:null);Guid id;
            if(input==null||!IsManaged(input)||!Guid.TryParse(Text(input,"id"),out id))throw new Exception("Invalid lecture session.");
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,LecturePolicy.ReadyEvent(id.ToString()))){
                var start=new Dictionary<string,object>(m);start["command"]="start";Handle(start);
                // Waiting outside the state mutex lets the guard initialize its own snapshot.
                if(!ready.WaitOne(8000)){StopLecture(id.ToString(),"startup-timeout");throw new Exception("Windows protection did not become ready. Focus was cancelled.");}
                var state=Snapshot();if(!Active(state)||Text(state,"id")!=id.ToString())throw new Exception("Windows protection stopped during startup.");return Status(state);
            }
        }
        if(command=="openDesktop") {string exe=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(HelperPath)),"Focus Desktop.exe");if(!File.Exists(exe))throw new Exception("Extract the complete Focus desktop download first.");Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Normal});return OK();}
        if (command == "chooseApps") { var r = OK(); r["apps"] = ChooseApps(Text(m,"kind") != "study"); return r; }
        var response = Locked(() => {
            var s = Read();
            if(command=="sessionRecords"){var result=Study.Snapshot(s);result["ok"]=true;result["recordsIssue"]=s==null?"":Text(s,"recordsIssue");return result;}
            if(command=="saveLibrary"){if(Active(s))throw new Exception("Edit your library after the focus session ends.");var result=OK();var entries=AllowlistSession.Objects(m["entries"]);if(entries.Length>100)throw new Exception("Save at most 100 resources at once.");result["library"]=Study.SaveLibrary(entries);return result;}
            if(command=="removeLibrary"){if(Active(s))throw new Exception("Edit your library after the focus session ends.");var result=OK();result["library"]=Study.RemoveLibrary(Text(m,"entryId"));return result;}
            if(command=="verifyBrowser"){string browser=Text(m,"browser");if(browser!="chrome"&&browser!="edge")throw new Exception("Choose Chrome or Edge.");var r=OK();r["request"]=Bridge.Queue("connect",new Dictionary<string,object>{{"browser",browser}});return r;}
            if(command=="inventory"||command=="prepareAllowlist"){var r=OK();r["request"]=Bridge.Queue(command,m.ContainsKey("input")?Obj(m["input"]):null);return r;}
            if(command=="reportProfile"){Bridge.ReportProfile(m);return OK();}
            if(command=="reportReady"){Bridge.ReportReady(m);return OK();}
            if(command=="discoverLecture"){var r=OK();r["request"]=Bridge.Queue("detect");return r;}
            if(command=="startDetected"){if(Active(s))throw new Exception("A session is already running.");var r=OK();r["request"]=Bridge.Queue("start",Obj(m["input"]));return r;}
            if(command=="reportCandidate"){Bridge.Report(m);return OK();}
            if(command=="completeRequest"){Bridge.Complete(m);return OK();}
            if (command == "status" || command == "desktopState") {
                if(Active(s))EnsureGuard(s);
                else if(s!=null&&Text(s,"source")=="desktop"&&!s.ContainsKey("finishedAt")){Archive(s,Number(s,"endsAt")<=Now()?"timer":"early");Write(s);}
                var status=Status(s);if(command=="desktopState")status["history"]=Records()["history"];return status;
            }
            if(command=="task") {
                var records=Records();var history=((IEnumerable)records["history"]).Cast<object>().Select(Obj).ToArray();var item=history.FirstOrDefault(x=>Text(x,"id")==Text(m,"id"));if(item==null)throw new Exception("Task not found.");
                var tasks=((IEnumerable)item["tasks"]).Cast<object>().Select(Obj).ToArray();int index=(int)Number(m,"index");if(index<0||index>=tasks.Length)throw new Exception("Task not found.");tasks[index]["done"]=m.ContainsKey("done")&&Convert.ToBoolean(m["done"]);SaveRecords(records);return OK();
            }
            if (command == "start") {
                if (Active(s)) throw new Exception("A Windows app session is already running, possibly in another browser. End it there or wait for its timer.");
                if(s!=null&&!s.ContainsKey("finishedAt"))Archive(s,Number(s,"endsAt")<=Now()?"timer":"early");
                var next = ValidateSession(Obj(m.ContainsKey("session") ? m["session"] : null));
                try{Study.RememberPrevious(s);}catch(Exception error){next["recordsIssue"]="Previous records could not be saved: "+error.Message;}
                string resumeId=Text(Obj(m["session"]),"resumeShutdownId");
                if(resumeId!=""){
                    if(s==null||Text(s,"id")!=resumeId||Text(s,"finishReason")!="shutdown"||Number(s,"remainingMs")<=0)throw new Exception("The saved study session is no longer available.");
                    next["durationMs"]=Number(s,"remainingMs");next["endsAt"]=Now()+Number(s,"remainingMs");
                }
                if(IsManaged(next))StudyData.Begin(next,Now());
                Write(next);
                try {
                    EnsureGuard(next,true);
                } catch { next["stopped"] = true;next["finishReason"]="startup-failed"; Write(next); throw; }
                return Status(next);
            }
            RequireId(s,m);
            if(command=="allowlistHeartbeat"){EnsureGuard(s);if(Text(s,"source")!="allowlist"||!Active(s))throw new Exception("The session has ended.");var clients=Obj(s["browserLastSeen"]);string client=Text(m,"clientId");if(!clients.ContainsKey(client))throw new Exception("Unrecognised browser connection.");clients[client]=Now();Write(s);return Status(s);}
            if(command=="pauseLecture"||command=="resumeLecture"){
                if(!IsManaged(s)||!Active(s))throw new Exception("The focus session has ended.");
                bool wasPaused=Number(s,"timerPausedAt")>0;
                if(command=="pauseLecture")s["systemOwnsPause"]=false;
                if(command=="resumeLecture"&&Number(s,"systemPauseReasons")>0)throw new Exception("Unlock Windows before resuming the timer.");
                if(command=="pauseLecture"&&Number(s,"timerPausedAt")==0){s["remainingMs"]=Math.Max(0,Number(s,"endsAt")-Now());s["timerPausedAt"]=Now();}
                if(command=="resumeLecture"&&Number(s,"timerPausedAt")>0){s["endsAt"]=Now()+Number(s,"remainingMs");s["timerPausedAt"]=null;}
                StudyData.TimerChanged(s,wasPaused,Now(),"Manual timer control");
                Write(s);return Status(s);
            }
            if(command=="panelVisibility"||command=="togglePanel"||command=="showPanel"||command=="hidePanel"){
                if(!IsManaged(s)||!Active(s))throw new Exception("The focus session has ended.");
                s["panelVisible"]=command=="hidePanel"?false:command=="showPanel"?true:command=="togglePanel"?!(s.ContainsKey("panelVisible")&&Convert.ToBoolean(s["panelVisible"])):Convert.ToBoolean(m["visible"]);if(Convert.ToBoolean(s["panelVisible"]))s["panelReveal"]=Now();Write(s);return Status(s);
            }
            if(command=="voluntaryEmergency"){
                if(!IsManaged(s)||!Active(s))throw new Exception("The focus session has ended.");
                if(!Budget.Consume(Text(s,"id"),DateTime.Now))throw new Exception("Both voluntary emergency exits are used today. Normal early exit and independent safety recovery remain available.");
                LectureTarget.Release(s);StudyWorkspace.Restore(s);s["stopped"]=true;s["finishReason"]="voluntary-emergency";Write(s);return Status(s);
            }
            if(command=="lectureState"){
                if(IsLecture(s))EnsureGuard(s);
                if(!IsLecture(s)||!Active(s))throw new Exception("Lecture focus has ended.");
                string playback=Text(m,"playback");if(!new[]{"playing","paused","buffering","ended"}.Contains(playback))throw new Exception("Invalid playback state.");
                s["playback"]=playback;s["lastBrowserAt"]=Now();Write(s);return Status(s);
            }
            if(command=="lectureTick") {
                string video=Text(m,"video");double seconds=Number(m,"seconds");if(!Active(s)||!Strings(s,"lectures").Contains(video)||Double.IsNaN(seconds)||seconds<0||seconds>20)throw new Exception("Invalid playback sample.");
                var times=Obj(s["lectureSeconds"]);times[video]=(times.ContainsKey(video)?Convert.ToDouble(times[video]):0)+seconds;Write(s);return Status(s);
            }
            if (command == "cancelExit") {
                if(!Active(s))throw new Exception("The focus session has ended.");
                if(Number(s,"exitAt")>0)StudyData.Event(s,"exit-cancelled",Now());
                s["exitAt"]=null;Write(s);return Status(s);
            }
            if (command == "requestExit") {
                if(!Active(s))throw new Exception("The focus session has ended.");
                if (Text(s,"level") == "extreme" && Active(s)) throw new Exception("Extreme runs until the timer finishes.");
                if (Number(s,"exitAt") == 0){s["exitAt"] = Now() + LecturePolicy.ExitWaitMs(s);StudyData.Event(s,"exit-requested",Now());}
                Write(s); return Status(s);
            }
            if (command == "finish") {
                if(IsManaged(s)&&Text(s,"stopped")=="True")return Status(s);
                if (Active(s) && (Text(s,"level") == "extreme" || Number(s,"exitAt") == 0 || Number(s,"exitAt") > Now())) throw new Exception("The early-exit delay has not finished.");
                if(IsManaged(s)&&Active(s)&&Text(s,"level")=="hard"&&Text(m,"confirmation")!="END")throw new Exception("Type END to confirm the early exit.");
                bool running=Active(s);s["stopped"] = true; s["finishReason"]=running?"early":"timer";Write(s); return Status(s);
            }
            // Used only if browser setup fails immediately after native start, never as a UI exit.
            if (command == "rollback") {
                if (Now() - Number(s,"startedAt") > 15000) throw new Exception("The startup rollback window has passed.");
                s["stopped"] = true;s["finishReason"]="startup-cancelled"; Write(s); return Status(s);
            }
            throw new Exception("Unknown helper action.");
        });
        // Give the independent worker its final sampling interval to flush.
        // This wait is outside the state mutex, so it cannot block that flush.
        if (command == "finish" && !IsManaged(Obj(response["session"]))) { Thread.Sleep(1200); return Locked(() => {var latest=Read();if(latest!=null&&Text(latest,"id")==Text(m,"id")){Archive(latest,Number(latest,"endsAt")<=Now()?"timer":"early");Write(latest);return Status(latest);}return response;}); }
        return response;
    }
    static string ProcessPath(Process p) { try { return p.MainModule.FileName; } catch { return null; } }
    static void EnsureGuard(Dictionary<string,object> s,bool starting=false) {
        try { using(var p=Process.GetProcessById((int)Number(s,"guardPid"))) { if(!p.HasExited && String.Equals(ProcessPath(p),HelperPath,StringComparison.OrdinalIgnoreCase) && (Text(s,"guardStarted")==""||Text(s,"guardStarted")==p.StartTime.ToUniversalTime().Ticks.ToString())) {
            bool stale=IsManaged(s)&&!starting&&Number(s,"systemPauseReasons")==0&&(Number(s,"lastGuardAt")>0?Now()-Number(s,"lastGuardAt")>6000:Now()-Number(s,"startedAt")>10000);
            if(!stale)return;
            LectureTarget.Release(s);StudyWorkspace.Restore(s);s["stopped"]=true;s["finishReason"]="guard-unresponsive";Write(s);return;
        } } } catch {}
        if(IsManaged(s)&&!starting){LectureTarget.Release(s);StudyWorkspace.Restore(s);s["stopped"]=true;s["finishReason"]="guard-lost";Write(s);return;}
        using(var p=Process.Start(new ProcessStartInfo(HelperPath,(IsManaged(s)?"--lecture-guard ":"--guard ")+Text(s,"id")) {UseShellExecute=false,CreateNoWindow=true,WindowStyle=IsManaged(s)?ProcessWindowStyle.Normal:ProcessWindowStyle.Hidden})) {s["guardPid"]=p.Id;s["guardStarted"]=p.StartTime.ToUniversalTime().Ticks.ToString();Write(s);}
    }
    static string[] ChooseApps(bool blocked) {
        var paths = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Process p in Process.GetProcesses()) { using(p) { try { if(p.MainWindowHandle != IntPtr.Zero) { string path=ProcessPath(p); if(path!=null && (!blocked || !Protected(path))) paths.Add(path); } } catch {} } }
        using (var form = new Form { Text="Focus — choose apps", Width=620, Height=500, StartPosition=FormStartPosition.CenterScreen, TopMost=true })
        using (var list = new CheckedListBox { Dock=DockStyle.Fill, CheckOnClick=true, HorizontalScrollbar=true })
        using (var note = new Label { Text=blocked?"Choose distractions to close, or browse for an app. Windows controls and browsers are protected.":"Choose study apps to measure, or browse for an app. Nothing selected here will be closed.", Dock=DockStyle.Top, Height=48, Padding=new Padding(12) })
        using (var bar = new FlowLayoutPanel { Dock=DockStyle.Bottom, Height=55, Padding=new Padding(10) }) {
            foreach(string path in paths) list.Items.Add(path);
            var browse = new Button { Text="Browse…", AutoSize=true };
            var ok = new Button { Text="Use selected apps", AutoSize=true, DialogResult=DialogResult.OK };
            var cancel = new Button { Text="Cancel", AutoSize=true, DialogResult=DialogResult.Cancel };
            browse.Click += delegate { using(var picker = new OpenFileDialog { Filter="Windows apps (*.exe)|*.exe", Multiselect=true }) {
                if(picker.ShowDialog(form)==DialogResult.OK) foreach(string path in picker.FileNames) {
                    if(blocked && Protected(path)) { MessageBox.Show(form,"That app is protected in this preview."); continue; }
                    int index=list.Items.IndexOf(path); if(index<0)index=list.Items.Add(path); list.SetItemChecked(index,true);
                }
            }};
            bar.Controls.AddRange(new Control[]{browse,ok,cancel}); form.Controls.Add(list);form.Controls.Add(note);form.Controls.Add(bar);form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()!=DialogResult.OK) return new string[0];
            return list.CheckedItems.Cast<string>().ToArray();
        }
    }
    static bool UserActive() { var i=new LastInput {size=(uint)Marshal.SizeOf(typeof(LastInput))}; return GetLastInputInfo(ref i) && unchecked((uint)Environment.TickCount-i.time)<60000; }
    static void Guard(string id) {
        var clock=Stopwatch.StartNew(); double previous=clock.Elapsed.TotalSeconds; int samples=0;
        var closing=new Dictionary<int,double>(); var pending=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
        string previousPath=null;
        while(true) {
            var s=Locked(Read); if(!Active(s)||Text(s,"id")!=id) break;
            double current=clock.Elapsed.TotalSeconds, delta=Math.Min(2,Math.Max(0,current-previous)); previous=current;
            string foreground=null;
            var study=new HashSet<string>(Strings(s,"studyApps"),StringComparer.OrdinalIgnoreCase);
            if(study.Count>0&&UserActive()) { uint pid; GetWindowThreadProcessId(GetForegroundWindow(),out pid); try { using(var p=Process.GetProcessById((int)pid))foreground=ProcessPath(p); } catch {} }
            if(foreground!=null&&study.Contains(foreground)&&String.Equals(foreground,previousPath,StringComparison.OrdinalIgnoreCase)) {
                if(!pending.ContainsKey(foreground))pending[foreground]=0; pending[foreground]+=delta;
            }
            previousPath=foreground;
            string issue="";
            var targets=new HashSet<string>(Strings(s,"blockedApps"),StringComparer.OrdinalIgnoreCase);
            if(targets.Count>0 && samples%2==0) {
                var seen=new HashSet<int>();
                var targetNames=new HashSet<string>(targets.Select(Path.GetFileNameWithoutExtension),StringComparer.OrdinalIgnoreCase);
                foreach(var p in Process.GetProcesses()) using(p) {
                    try {
                        if(!targetNames.Contains(p.ProcessName))continue;
                        string path=ProcessPath(p);
                        if(path==null||!targets.Contains(path)||Protected(path))continue;
                        seen.Add(p.Id);
                        if(!closing.ContainsKey(p.Id)) { closing[p.Id]=current; p.CloseMainWindow(); }
                        else if(current-closing[p.Id]>=5) { p.Kill(); closing.Remove(p.Id); }
                    } catch(Exception ex) { if(ex is System.ComponentModel.Win32Exception)issue="Windows refused to close a selected app. It may be running as administrator."; }
                }
                foreach(int pid in closing.Keys.Where(pid=>!seen.Contains(pid)).ToArray())closing.Remove(pid);
            }
            if(samples%10==0) {
                var totals=new Dictionary<string,double>(pending,StringComparer.OrdinalIgnoreCase);
                bool keep=Locked(()=> { var latest=Read(); if(!Active(latest)||Text(latest,"id")!=id)return false; var times=Obj(latest["appSeconds"]); foreach(var pair in totals)times[pair.Key]=(times.ContainsKey(pair.Key)?Convert.ToDouble(times[pair.Key]):0)+pair.Value;latest["lastIssue"]=issue;Write(latest);return true; });
                pending.Clear();if(!keep)break;
            }
            samples++;Thread.Sleep(1000);
        }
        // Flush the final partial interval even when the browser requested an early exit.
        Locked(()=> {var latest=Read();if(latest!=null&&Text(latest,"id")==id) {var times=Obj(latest["appSeconds"]);foreach(var pair in pending)times[pair.Key]=(times.ContainsKey(pair.Key)?Convert.ToDouble(times[pair.Key]):0)+pair.Value;if(!Active(latest))Archive(latest,Number(latest,"endsAt")<=Now()?"timer":"early");Write(latest);}return true;});
    }
    static void Send(Stream output,Dictionary<string,object> response) {
        var serializer=new JavaScriptSerializer{MaxJsonLength=2097152};byte[] result;
        try{result=Encoding.UTF8.GetBytes(serializer.Serialize(response));if(result.Length>1048576)throw new InvalidDataException("Response exceeds the native-message size limit.");}
        catch(InvalidOperationException){result=OversizedResponse(response,serializer);}catch(InvalidDataException){result=OversizedResponse(response,serializer);}
        lock(output){output.Write(BitConverter.GetBytes(result.Length),0,4);output.Write(result,0,result.Length);output.Flush();}
    }
    static byte[] OversizedResponse(Dictionary<string,object> response,JavaScriptSerializer serializer){
        var error=new Dictionary<string,object>{{"ok",false},{"error","Response exceeds the native-message size limit. Open the Windows app to view full session records."}};
        foreach(string key in new[]{"rpcId","requestId","hostPid"})if(response.ContainsKey(key))error[key]=response[key];
        return Encoding.UTF8.GetBytes(serializer.Serialize(error));
    }
    static void Watch(Stream input,Stream output,bool modernClient) {
        Directory.CreateDirectory(DataDir);
        using(var connected=new EventWaitHandle(true,EventResetMode.ManualReset,ConnectionName+(modernClient?"":"-legacy")))
        using(var changed=new AutoResetEvent(false))
        using(var disconnected=new ManualResetEvent(false))
        using(var watcher=new FileSystemWatcher(DataDir,"*.json")) {
            var reader=new Thread(()=>{
                try {
                    while(true){
                        var header=ReadExactly(input,4);if(header==null)break;
                        int size=BitConverter.ToInt32(header,0);if(size<1||size>1048576)throw new InvalidDataException("Invalid native message length.");
                        var body=ReadExactly(input,size);if(body==null)break;
                        var message=new JavaScriptSerializer{MaxJsonLength=1048576}.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(body));
                        Dictionary<string,object> response;
                        try {response=Handle(message);}catch(Exception error){response=new Dictionary<string,object>{{"ok",false},{"error",error.Message}};}
                        string correlation=message.ContainsKey("rpcId")?"rpcId":"requestId";
                        response[correlation]=Text(message,correlation);response["hostPid"]=Process.GetCurrentProcess().Id;Send(output,response);
                    }
                } catch { /* Closing a broken transport triggers browser recovery. */ }
                finally{try{disconnected.Set();}catch(ObjectDisposedException){}}
            });reader.IsBackground=true;reader.SetApartmentState(ApartmentState.STA);reader.Start();
            Action signal=()=>{try{changed.Set();}catch(ObjectDisposedException){}};
            watcher.NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName;watcher.Changed+=(o,e)=>signal();watcher.Created+=(o,e)=>signal();watcher.Renamed+=(o,e)=>signal();watcher.EnableRaisingEvents=true;
            while(true) {Send(output,Locked(()=>Status(Read())));if(WaitHandle.WaitAny(new WaitHandle[]{changed,disconnected})==1)break;Thread.Sleep(80);}
        }
    }
    static byte[] ReadExactly(Stream input, int count) {
        byte[] data=new byte[count];int offset=0;
        while(offset<count) {int n=input.Read(data,offset,count-offset);if(n==0){if(offset==0)return null;throw new EndOfStreamException();}offset+=n;}return data;
    }
    [STAThread] static int Main(string[] args) {
        try {
            if(args.Length>0&&args[0]=="--guard") { Guid id;if(args.Length!=2||!Guid.TryParse(args[1],out id))return 1;Guard(id.ToString());return 0; }
            if(args.Length>0&&args[0]=="--recover") { Locked(()=>{var s=Read();if(s!=null){if(IsLecture(s))LectureTarget.Release(s);StudyWorkspace.Restore(s);if(Text(s,"stopped")!="True"){s["finishReason"]=Active(s)?"recovery":"timer";s["stopped"]=true;Write(s);}}return true;});return 0; }
            if(args.Length>0&&args[0]=="--self-test") return SelfTest();
            if(args.Length>0&&args[0]=="--lecture-self-test"){LecturePolicy.SelfTest();return 0;}
            if(args.Length>0&&args[0]=="--lecture-hook-test"){LectureShortcutFilter.PassiveLifecycleTest();return 0;}
            if(args.Length==2&&args[0]=="--budget-self-test"){EmergencyBudget.SelfTest(args[1]);return 0;}
            if(args.Length==2&&args[0]=="--study-data-self-test"){StudyData.SelfTest(args[1]);return 0;}
            if(args.Length==2&&args[0]=="--lecture-guard"){Guid id;if(!Guid.TryParse(args[1],out id))return 1;var s=Snapshot();if(s==null||Text(s,"id")!=id.ToString())return 0;if(!Active(s)){StopLecture(id.ToString(),"timer");return 0;}Action<string> stop=reason=>StopLecture(id.ToString(),reason);Func<string,Dictionary<string,object>> control=command=>command=="guardPulse"?GuardPulse(id.ToString()):Handle(new Dictionary<string,object>{{"command",command},{"id",id.ToString()}});if(Text(s,"source")=="allowlist")AllowlistGuard.Run(s,Snapshot,stop,control);else LectureGuard.Run(s,Snapshot,stop,control);return 0;}
            var input=Console.OpenStandardInput();var output=Console.OpenStandardOutput();
            byte[] header=ReadExactly(input,4);if(header==null)return 0;
            int length=BitConverter.ToInt32(header,0);if(length<1||length>1048576)return 1;
            byte[] body=ReadExactly(input,length);if(body==null)return 1;
            Dictionary<string,object> response;
            try {var message=Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(body));if(Text(message,"command")=="watch"){Watch(input,output,Number(message,"clientVersion")>=7);return 0;}response=Handle(message);}
            catch(Exception e) {response=new Dictionary<string,object>{{"ok",false},{"error",e.Message}};}
            Send(output,response);return 0;
        } catch {return 1;}
    }
    static int SelfTest() {
        int checks=0;
        Action<bool> assert=condition=>{if(!condition)throw new Exception("Self-test failed at check "+checks);checks++;};
        assert(Protected(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"notepad.exe")));
        assert(Protected(@"C:\Apps\chrome.exe"));
        var window=new Dictionary<string,object>{{"name","FocusWriter"},{"path",@"C:\Apps\FocusWriter.exe"},{"class","Editor"},{"toolWindow",false},{"owned",false}};
        assert(DesktopResources.IsStudyApp(window));
        window["class"]="Progman";assert(!DesktopResources.IsStudyApp(window));window["class"]="Editor";
        window["toolWindow"]=true;assert(!DesktopResources.IsStudyApp(window));window["toolWindow"]=false;
        window["owned"]=true;assert(!DesktopResources.IsStudyApp(window));window["owned"]=false;
        window["name"]="TextInputHost";assert(!DesktopResources.IsStudyApp(window));
        window["name"]="chrome";window["path"]=@"C:\Apps\chrome.exe";assert(!DesktopResources.IsStudyApp(window));
        var valid=new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"level","hard"},{"startedAt",Now()},{"endsAt",Now()+60000},{"studyApps",new string[0]},{"blockedApps",new string[0]}};
        var s=ValidateSession(valid);assert(Active(s));assert(Number(s,"exitAt")==0);
        s["stopped"]=true;assert(!Active(s));s["stopped"]=false;s["endsAt"]=Now()-1;assert(!Active(s));
        bool rejected=false;valid["startedAt"]=Double.NaN;try{ValidateSession(valid);}catch{rejected=true;}assert(rejected);valid["startedAt"]=Now();
        rejected=false;valid["level"]="unknown";try{ValidateSession(valid);}catch{rejected=true;}assert(rejected);
        rejected=false;try{ValidatePaths(new[]{@"relative.exe"},true);}catch{rejected=true;}assert(rejected);
        Console.WriteLine("Native self-tests passed: "+checks+". No app enforcement or user state writes.");return 0;
    }
}
