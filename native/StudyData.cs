using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Bounded records and explicitly saved resources. Callers hold the native state lock.</summary>
internal sealed class StudyData {
    readonly string path;
    internal StudyData(string directory){path=Path.Combine(directory,"study-data.json");}
    static double Number(Dictionary<string,object> s,string key){return s.ContainsKey(key)&&s[key]!=null?Convert.ToDouble(s[key]):0;}
    static string Text(Dictionary<string,object> s,string key){return s.ContainsKey(key)?Convert.ToString(s[key]):"";}
    static object[] Items(Dictionary<string,object> s,string key){return s.ContainsKey(key)&&s[key] is IEnumerable?((IEnumerable)s[key]).Cast<object>().ToArray():new object[0];}
    Dictionary<string,object> Read(){
        var data=LocalJsonStore.Read(path,2097152);if(data==null)return new Dictionary<string,object>{{"schemaVersion",1},{"sessions",new object[0]},{"library",new object[0]}};
        bool legacy=!data.ContainsKey("schemaVersion");StudySchema.Validate(data,legacy);
        if(legacy){LocalJsonStore.Backup(path);Save(data);}return data;
    }
    void Save(Dictionary<string,object> data){
        StudySchema.Validate(data,false);LocalJsonStore.Write(path,data,2097152,true);
    }
    internal static void Event(Dictionary<string,object> s,string kind,double now,string detail=""){
        var events=Items(s,"events").ToList();events.Add(new Dictionary<string,object>{{"kind",kind},{"at",now},{"detail",detail.Substring(0,Math.Min(240,detail.Length))}});
        s["events"]=events.Count<=128?events.ToArray():new[]{events[0]}.Concat(events.Skip(events.Count-127)).ToArray();
    }
    internal static void Begin(Dictionary<string,object> s,double now){s["focusElapsedMs"]=0;s["focusRunningSince"]=now;s["events"]=new object[0];Event(s,"started",now);}
    static void Accrue(Dictionary<string,object> s,double now){
        double since=Number(s,"focusRunningSince");if(since==0)since=Number(s,"startedAt");
        s["focusElapsedMs"]=Math.Min(Number(s,"durationMs"),Number(s,"focusElapsedMs")+Math.Max(0,now-since));s["focusRunningSince"]=now;
    }
    internal static void TimerChanged(Dictionary<string,object> s,bool wasPaused,double now,string detail){
        bool paused=Number(s,"timerPausedAt")>0;if(paused==wasPaused)return;
        if(paused)Accrue(s,Number(s,"timerPausedAt"));else s["focusRunningSince"]=now;
        Event(s,paused?"paused":"resumed",now,detail);
    }
    static Dictionary<string,object> Summary(Dictionary<string,object> s,bool legacy){
        var choices=Items(s,"allowedApps").Select(item=>"App · "+Path.GetFileNameWithoutExtension(Convert.ToString(item))).Concat(Items(s,"allowedResources").Cast<Dictionary<string,object>>().Select(item=>{string prefix=Text(item,"kind")=="site"?"Whole website · ":"Page · ",title=Text(item,"title");return title.StartsWith(prefix,StringComparison.Ordinal)?title:prefix+(title==""?Text(item,"value"):title);})).ToList();
        if(choices.Count==0&&Text(s,"lectureTitle")!="")choices.Add(Text(s,"lectureTitle"));
        return new Dictionary<string,object>{{"id",Text(s,"id")},{"level",Text(s,"level")},{"startedAt",Number(s,"startedAt")},{"endedAt",legacy?null:(object)Number(s,"recordedEnd")},{"durationMs",Number(s,"durationMs")},{"exitWaitMs",Number(s,"exitWaitMs")},{"focusMs",legacy?null:(object)Number(s,"focusElapsedMs")},{"reason",Text(s,"finishReason")},{"issue",Text(s,"lastIssue")},{"events",Items(s,"events")},{"choices",choices.Take(20).Select(text=>text.Substring(0,Math.Min(240,text.Length))).ToArray()},{"choiceCount",choices.Count},{"legacy",legacy}};
    }
    internal void Finish(Dictionary<string,object> s,double now){
        if(!s.ContainsKey("recordedEnd")){
            if(Number(s,"timerPausedAt")==0)Accrue(s,now);
            s["recordedEnd"]=now;Event(s,"ended",now,Text(s,"finishReason")+(Text(s,"lastIssue")==""?"":": "+Text(s,"lastIssue")));
        }
        Remember(Summary(s,false));
    }
    void Remember(Dictionary<string,object> summary){
        var data=Read();data["sessions"]=new object[]{summary}.Concat(Items(data,"sessions").Cast<Dictionary<string,object>>().Where(x=>Text(x,"id")!=Text(summary,"id"))).Take(30).ToArray();Save(data);
    }
    internal void RememberPrevious(Dictionary<string,object> s){
        if(s==null||!new[]{"allowlist","lecture"}.Contains(Text(s,"source")))return;
        if(!Items(Read(),"sessions").Cast<Dictionary<string,object>>().Any(x=>Text(x,"id")==Text(s,"id")))Remember(Summary(s,!s.ContainsKey("recordedEnd")));
    }
    static object[] SessionsFrom(Dictionary<string,object> data,Dictionary<string,object> latest){
        var records=Items(data,"sessions");
        if(latest!=null&&Text(latest,"stopped")=="True"&&new[]{"allowlist","lecture"}.Contains(Text(latest,"source"))&&!records.Cast<Dictionary<string,object>>().Any(x=>Text(x,"id")==Text(latest,"id")))return new object[]{Summary(latest,!latest.ContainsKey("recordedEnd"))}.Concat(records).Take(30).ToArray();
        return records;
    }
    internal object[] Sessions(Dictionary<string,object> latest){return SessionsFrom(Read(),latest);}
    internal Dictionary<string,object> Snapshot(Dictionary<string,object> latest){var data=Read();return new Dictionary<string,object>{{"sessions",SessionsFrom(data,latest)},{"library",Items(data,"library")}};}
    internal object[] Library(){return Items(Read(),"library");}
    internal object[] SaveLibrary(Dictionary<string,object>[] entries){
        var data=Read();var items=Items(data,"library").Cast<Dictionary<string,object>>().ToList();
        foreach(var entry in entries){
            string kind=Text(entry,"kind"),value=Text(entry,"value");
            object[] resources=kind=="app"?new object[0]:new object[]{new Dictionary<string,object>{{"kind",kind},{"value",value}}};
            var input=new Dictionary<string,object>{{"minutes",1},{"level","easy"},{"allowedApps",kind=="app"?new[]{value}:new string[0]},{"allowedResources",resources}};
            var validated=AllowlistSession.Create(input);
            if(kind!="app")value=Convert.ToString(AllowlistSession.Objects(validated["allowedResources"])[0]["value"]);
            if(items.Any(x=>Text(x,"kind")==kind&&String.Equals(Text(x,"value"),value,kind=="app"?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal)))continue;
            string title=Text(entry,"title");if(title=="")title=kind=="app"?Path.GetFileNameWithoutExtension(value):value;
            items.Add(new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"kind",kind},{"value",value},{"title",title.Substring(0,Math.Min(120,title.Length))}});
        }
        if(items.Count>100)throw new Exception("The library holds up to 100 saved resources. Remove an unused item first.");
        data["library"]=items.ToArray();Save(data);return items.Cast<object>().ToArray();
    }
    internal object[] RemoveLibrary(string id){var data=Read();data["library"]=Items(data,"library").Cast<Dictionary<string,object>>().Where(x=>Text(x,"id")!=id).ToArray();Save(data);return Items(data,"library");}
    internal static void SelfTest(string directory){
        var store=new StudyData(directory);
        Func<Dictionary<string,object>> sample=()=>new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"source","allowlist"},{"level","hard"},{"startedAt",1000},{"durationMs",60000},{"timerPausedAt",null},{"stopped",false},{"finishReason","window-switch-failed"}};
        var session=sample();Begin(session,1000);session["timerPausedAt"]=11000;TimerChanged(session,false,11000,"Manual");TimerChanged(session,true,12000,"Duplicate");
        session["timerPausedAt"]=null;TimerChanged(session,true,21000,"Manual");session["stopped"]=true;store.Finish(session,31000);store.Finish(session,32000);
        var records=store.Sessions(null).Cast<Dictionary<string,object>>().ToArray();
        if(records.Length!=1||Number(records[0],"focusMs")!=20000||Items(records[0],"events").Length!=4)throw new Exception("Session timeline did not preserve paused time or idempotent completion.");
        var bounded=sample();Begin(bounded,1000);for(int i=0;i<200;i++)Event(bounded,"exit-requested",1001+i);bounded["stopped"]=true;store.Finish(bounded,2000);
        var boundedEvents=Items(bounded,"events").Cast<Dictionary<string,object>>().ToArray();if(boundedEvents.Length!=128||Text(boundedEvents[0],"kind")!="started"||Text(boundedEvents.Last(),"kind")!="ended")throw new Exception("Bounded event history lost its endpoints.");
        for(int i=0;i<32;i++){var next=sample();Begin(next,1000);next["stopped"]=true;store.Finish(next,2000);}
        if(store.Sessions(null).Length!=30)throw new Exception("Session retention exceeded its bound.");
        store.SaveLibrary(new[]{new Dictionary<string,object>{{"kind","site"},{"value","https://www.pw.live/"},{"title","PW"}},new Dictionary<string,object>{{"kind","site"},{"value","pw.live"}}});
        if(store.Library().Length!=1||store.Sessions(null).Length!=30)throw new Exception("Library deduplication overwrote records.");
        bool rejected=false;try{store.SaveLibrary(new[]{new Dictionary<string,object>{{"kind","url"},{"value","https://user:secret@example.com"}}});}catch{rejected=true;}
        if(!rejected||store.Library().Length!=1)throw new Exception("Invalid library entry mutated saved data.");
        string id=Text((Dictionary<string,object>)store.Library()[0],"id");store.RemoveLibrary(id);
        if(store.Library().Length!=0||new StudyData(directory).Sessions(null).Length!=30)throw new Exception("Library removal or record persistence failed.");
        var legacy=sample();legacy["stopped"]=true;var older=(Dictionary<string,object>)store.Sessions(legacy)[0];
        if(older["focusMs"]!=null||older["endedAt"]!=null)throw new Exception("An older session gained fabricated timing.");
        var full=sample();Begin(full,1000);for(int i=0;i<127;i++)Event(full,"paused",1001+i,new string('अ',240));full["recordedEnd"]=2000;full["focusElapsedMs"]=1000;
        var fullRows=Enumerable.Range(0,30).Select(i=>{var row=Summary(full,false);row["id"]="full-"+i;return row;}).ToArray();
        string fullDirectory=Path.Combine(directory,"full-history");LocalJsonStore.Write(Path.Combine(fullDirectory,"study-data.json"),new Dictionary<string,object>{{"schemaVersion",1},{"sessions",fullRows},{"library",new object[0]}},2097152);
        if(((object[])new StudyData(fullDirectory).Snapshot(null)["sessions"]).Length!=30)throw new Exception("The Windows app could not read full Unicode history.");
        Console.WriteLine("Study records passed: pause accounting, duplicate completion, retention, explicit library persistence, validation and older-session timing.");
    }
}
