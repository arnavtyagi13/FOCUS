using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Validates an explicit allowlist; no detection or page-layout dependency.</summary>
internal static class AllowlistSession {
    internal static Dictionary<string,object>[] Objects(object value) {
        var items=value as IEnumerable;if(items==null||value is string)throw new Exception("Invalid resource list.");
        var rows=items.Cast<object>().Select(x=>x as Dictionary<string,object>).ToArray();
        if(rows.Any(row=>row==null))throw new Exception("Resource lists must contain objects only.");return rows;
    }

    internal static Dictionary<string,object> Create(Dictionary<string,object> input, object windows=null) {
        int minutes=Convert.ToInt32(input["minutes"]);string level=Convert.ToString(input["level"]);
        if(minutes<1||minutes>480||!new[]{"easy","hard","extreme"}.Contains(level))throw new Exception("Choose 1–480 minutes and an exit level.");
        double exitWait=LecturePolicy.ExitWaitMs(input);
        var apps=((IEnumerable)input["allowedApps"]).Cast<object>().Select(Convert.ToString).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        apps=FocusHost.ValidatePaths(apps,false);
        if(apps.Any(path=>new[]{"focushost","focus desktop"}.Contains(Path.GetFileNameWithoutExtension(path).ToLowerInvariant())))throw new Exception("Choose a study app, not Focus itself.");
        if(apps.Any(DesktopResources.Browser))throw new Exception("Choose browser pages below instead of allowing the entire browser app.");
        var resources=Objects(input["allowedResources"]);
        if(resources.Length>100)throw new Exception("Choose at most 100 pages or websites.");
        foreach(var resource in resources){
            string kind=Convert.ToString(resource["kind"]),value=Convert.ToString(resource["value"]);
            Uri url;
            if(value.Length>2048||!new[]{"site","url"}.Contains(kind)||!Uri.TryCreate(value.Contains("://")?value:"https://"+value,UriKind.Absolute,out url)||!new[]{"http","https"}.Contains(url.Scheme)||url.UserInfo!="")throw new Exception("Use a normal website or page address.");
            if(kind=="site")resource["value"]=url.IdnHost.ToLowerInvariant().StartsWith("www.")?url.IdnHost.ToLowerInvariant().Substring(4):url.IdnHost.ToLowerInvariant();
            if(kind=="site"&&(url.AbsolutePath!="/"||url.Query!=""||url.Fragment!=""||!url.IsDefaultPort))throw new Exception("For Website, use only the domain, such as pw.live.");
            if(kind=="url")resource["value"]=url.AbsoluteUri;
            if(resource.ContainsKey("title")){string title=Convert.ToString(resource["title"]);resource["title"]=title.Substring(0,Math.Min(120,title.Length));}
        }
        if(apps.Length+resources.Length==0)throw new Exception("Choose at least one app, page or website.");
        var bindings=windows==null?new Dictionary<string,object>[0]:Objects(windows);
        if(bindings.Length>30||bindings.Any(w=>!LectureTarget.Matches(w,false)))throw new Exception("A selected browser window is no longer available. Refresh the list and try again.");
        double now=(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;
        return new Dictionary<string,object>{{"id",input.ContainsKey("id")?input["id"]:Guid.NewGuid().ToString()},{"source","allowlist"},{"level",level},{"startedAt",now},{"endsAt",now+minutes*60000},{"durationMs",minutes*60000},{"exitWaitMs",exitWait},{"timerPausedAt",null},{"panelVisible",true},{"allowedApps",apps},{"allowedResources",resources},{"browserWindows",bindings},{"exitAt",null},{"stopped",false},{"sites",new string[0]},{"lectures",new string[0]},{"studyApps",new string[0]},{"blockedApps",new string[0]},{"tasks",new object[0]},{"appSeconds",new Dictionary<string,object>()},{"lastIssue",""}};
    }

    internal static Dictionary<string,object> Validate(Dictionary<string,object> source) {
        var input=new Dictionary<string,object>{{"id",source["id"]},{"minutes",Convert.ToDouble(source["durationMs"])/60000},{"level",source["level"]},{"allowedApps",source["allowedApps"]},{"allowedResources",source["allowedResources"]}};
        if(source.ContainsKey("exitWaitMs"))input["exitWaitMs"]=source["exitWaitMs"];
        var session=Create(input,source["browserWindows"]);
        if(Objects(session["allowedResources"]).Length>0&&Objects(session["browserWindows"]).Length==0)throw new Exception("Connect a browser before starting a website session.");
        var clients=new Dictionary<string,object>();
        double now=(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;
        foreach(var binding in Objects(session["browserWindows"])){
            if(!binding.ContainsKey("clientId"))throw new Exception("Missing browser connection identity.");
            clients[Convert.ToString(binding["clientId"])]=now;
        }
        session["browserLastSeen"]=clients;
        return session;
    }
}
