using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Short-lived browser discovery/start requests, not preferences or activity history.</summary>
internal sealed class LectureBridge {
    readonly string directory;
    internal LectureBridge(string directory){this.directory=directory;}
    static double Now(){return (DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;}
    static string Text(Dictionary<string,object> value,string key){return value!=null&&value.ContainsKey(key)?Convert.ToString(value[key]):"";}
    Dictionary<string,object> Read(string file){return LocalJsonStore.Read(Path.Combine(directory,file));}
    void Write(string file,object value){LocalJsonStore.Write(Path.Combine(directory,file),value);}
    internal Dictionary<string,object> Request {get{return Read("bridge-request.json");}}
    internal Dictionary<string,object>[] Profiles {
        get {
            var record=Read("browser-profiles.json");
            return record==null?new Dictionary<string,object>[0]:((IEnumerable)record["items"]).Cast<object>().Select(x=>(Dictionary<string,object>)x).Where(x=>Now()-Convert.ToDouble(x["reportedAt"])<120000).ToArray();
        }
    }
    internal void ReportProfile(Dictionary<string,object> message) {
        var profile=(Dictionary<string,object>)message["profile"];
        profile["reportedAt"]=Now();
        var items=Profiles.Where(x=>Text(x,"clientId")!=Text(profile,"clientId")).Concat(new[]{profile}).Take(6).ToArray();
        Write("browser-profiles.json",new Dictionary<string,object>{{"items",items}});
    }
    internal Dictionary<string,object>[] Ready {
        get {
            var record=Read("allowlist-ready.json");var request=Request;
            return record==null||request==null||Text(record,"requestId")!=Text(request,"id")?new Dictionary<string,object>[0]:((IEnumerable)record["items"]).Cast<object>().Select(x=>(Dictionary<string,object>)x).ToArray();
        }
    }
    internal void ReportReady(Dictionary<string,object> message) {
        var request=Request;
        if(request==null||Text(request,"kind")!="prepareAllowlist"||Text(request,"id")!=Text(message,"requestId")||request.ContainsKey("completedAt")||Now()-Convert.ToDouble(request["createdAt"])>22000)return;
        var reply=(Dictionary<string,object>)message["reply"];
        var items=Ready.Where(x=>Text(x,"clientId")!=Text(reply,"clientId")).Concat(new[]{reply}).Take(12).ToArray();
        Write("allowlist-ready.json",new Dictionary<string,object>{{"requestId",request["id"]},{"items",items}});
    }
    internal Dictionary<string,object> Candidate {
        get{
            var record=Read("bridge-candidates.json");if(record==null)return null;
            var items=((IEnumerable)record["items"]).Cast<object>().Select(x=>x as Dictionary<string,object>).Where(x=>x!=null&&Now()-Convert.ToDouble(x["reportedAt"])<60000);
            return items.OrderByDescending(x=>Convert.ToDouble(x["activityAt"])).ThenByDescending(x=>Convert.ToDouble(x["reportedAt"])).FirstOrDefault();
        }
    }
    internal Dictionary<string,object> Queue(string kind,Dictionary<string,object> input=null){
        var pending=Request;
        if(pending!=null&&Text(pending,"kind")=="prepareAllowlist"&&!pending.ContainsKey("completedAt")&&Now()-Convert.ToDouble(pending["createdAt"])<25000){
            if(kind=="inventory")return pending;
            throw new Exception("Focus is already preparing a session. Wait for it to finish or cancel it.");
        }
        var request=new Dictionary<string,object>{{"id",Guid.NewGuid().ToString()},{"kind",kind},{"createdAt",Now()}};
        if(kind=="prepareAllowlist")request["input"]=input;
        if(kind=="connect")request["browser"]=input["browser"];
        if(kind=="start"){
            var candidate=Candidate;if(candidate==null)throw new Exception("Open a supported lecture and return to Focus.");
            request["candidate"]=candidate;request["clientId"]=candidate["clientId"];request["input"]=input;
        }
        if(kind=="detect")Write("bridge-candidates.json",new Dictionary<string,object>{{"requestId",request["id"]},{"items",new object[0]}});
        Write("bridge-request.json",request);return request;
    }
    internal void Report(Dictionary<string,object> message){
        var request=Request;if(request==null||Text(request,"id")!=Text(message,"requestId")||Text(request,"kind")!="detect")return;
        var candidate=message.ContainsKey("candidate")?message["candidate"] as Dictionary<string,object>:null;
        var old=Read("bridge-candidates.json");var items=old!=null&&Text(old,"requestId")==Text(request,"id")?((IEnumerable)old["items"]).Cast<object>().Select(x=>x as Dictionary<string,object>).Where(x=>x!=null&&Text(x,"clientId")!=Text(message,"clientId")).ToList():new List<Dictionary<string,object>>();
        if(candidate!=null){candidate["clientId"]=Text(message,"clientId");candidate["reportedAt"]=Now();items.Add(candidate);}
        Write("bridge-candidates.json",new Dictionary<string,object>{{"requestId",request["id"]},{"items",items.Take(12).ToArray()}});
    }
    internal void Complete(Dictionary<string,object> message){var request=Request;if(request==null||Text(request,"id")!=Text(message,"requestId"))return;request["completedAt"]=Now();request["error"]=Text(message,"error");Write("bridge-request.json",request);}
}
