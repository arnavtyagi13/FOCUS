using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>Version 1 record integrity. Ambiguous/corrupt data is never silently discarded.</summary>
internal static class StudySchema {
    static InvalidDataException Invalid(string field){return new InvalidDataException("Invalid study-data.json field: "+field+". Original data was preserved; restore a verified backup or repair a copy.");}
    static string Text(Dictionary<string,object> row,string key,int limit,bool required=false){
        object value;if(!row.TryGetValue(key,out value)||value==null){if(required)throw Invalid(key);return "";}
        var text=value as string;if(text==null||text.Length>limit||(required&&String.IsNullOrWhiteSpace(text)))throw Invalid(key);return text;
    }
    static double? Number(Dictionary<string,object> row,string key,double limit){
        object value;if(!row.TryGetValue(key,out value)||value==null)return null;
        if(value is string||value is bool||!(value is IConvertible))throw Invalid(key);
        double number;try{number=Convert.ToDouble(value);}catch(Exception){throw Invalid(key);}
        if(Double.IsNaN(number)||Double.IsInfinity(number)||number<0||number>limit)throw Invalid(key);return number;
    }
    static object[] Items(Dictionary<string,object> row,string key,int limit){
        object value;if(!row.TryGetValue(key,out value))return new object[0];
        var array=value as IEnumerable;if(array==null||value is string||value is IDictionary)throw Invalid(key);
        var items=array.Cast<object>().ToArray();if(items.Length>limit)throw Invalid(key);return items;
    }
    static bool Equal(object left,object right){
        var a=left as Dictionary<string,object>;var b=right as Dictionary<string,object>;
        if(a!=null&&b!=null)return a.Count==b.Count&&a.All(pair=>b.ContainsKey(pair.Key)&&Equal(pair.Value,b[pair.Key]));
        if(left is IEnumerable&&right is IEnumerable&&!(left is string)&&!(right is string)){
            var x=((IEnumerable)left).Cast<object>().ToArray();var y=((IEnumerable)right).Cast<object>().ToArray();return x.Length==y.Length&&x.Zip(y,Equal).All(same=>same);
        }
        return Object.Equals(left,right);
    }
    static Dictionary<string,object>[] Rows(Dictionary<string,object> data,string key,int limit,bool migrate){
        var rows=new List<Dictionary<string,object>>();var ids=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);
        foreach(var item in Items(data,key,1000)){
            var row=item as Dictionary<string,object>;if(row==null)throw Invalid(key);string id=Text(row,"id",128,true);
            Dictionary<string,object> prior;if(ids.TryGetValue(id,out prior)){if(migrate&&Equal(prior,row))continue;throw Invalid(key+" duplicate ID");}
            ids.Add(id,row);rows.Add(row);
        }
        if(rows.Count>limit)throw Invalid(key+" retention limit");return rows.ToArray();
    }
    internal static void Validate(Dictionary<string,object> data,bool migrate){
        if(!migrate&&Number(data,"schemaVersion",1)!=1)throw Invalid("schemaVersion (unsupported version)");
        var sessions=Rows(data,"sessions",30,migrate);var library=Rows(data,"library",100,migrate);
        foreach(var row in sessions){
            if(!new[]{"easy","hard","extreme"}.Contains(Text(row,"level",16,true)))throw Invalid("session level");
            Number(row,"startedAt",253402300799999);Number(row,"endedAt",253402300799999);
            double? duration=Number(row,"durationMs",28800000),focus=Number(row,"focusMs",28800000);
            if(duration.HasValue&&focus.HasValue&&focus>duration)throw Invalid("focusMs exceeds planned duration");
            Number(row,"exitWaitMs",3600000);Text(row,"reason",240);Text(row,"issue",65536);
            foreach(var item in Items(row,"events",128)){
                var entry=item as Dictionary<string,object>;if(entry==null)throw Invalid("events");Text(entry,"kind",120,true);Number(entry,"at",253402300799999);Text(entry,"detail",240);
            }
            foreach(var choice in Items(row,"choices",20))if(!(choice is string)||((string)choice).Length>240)throw Invalid("choices");
            Number(row,"choiceCount",130);
        }
        var resources=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);var uniqueLibrary=new List<Dictionary<string,object>>();
        foreach(var row in library){
            string kind=Text(row,"kind",8,true),value=Text(row,"value",32767,true);Text(row,"title",120,true);
            if(!new[]{"app","site","url"}.Contains(kind))throw Invalid("library kind");
            if(kind=="app"){
                if(!Path.IsPathRooted(value)||Path.GetPathRoot(value).Length!=3||value.StartsWith(@"\\")||!value.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw Invalid("library app path");
                // A saved app may have been moved/uninstalled. Never delete it during schema validation.
            }else{
                var input=new Dictionary<string,object>{{"minutes",1},{"level","easy"},{"allowedApps",new string[0]},{"allowedResources",new object[]{new Dictionary<string,object>{{"kind",kind},{"value",value}}}}};
                var valid=AllowlistSession.Create(input);string canonical=Convert.ToString(AllowlistSession.Objects(valid["allowedResources"])[0]["value"]);
                if(migrate)row["value"]=canonical;else if(value!=canonical)throw Invalid("noncanonical library value");value=canonical;
            }
            string identity=kind+"\n"+(kind=="app"?Path.GetFullPath(value).ToUpperInvariant():value);
            Dictionary<string,object> prior;
            if(resources.TryGetValue(identity,out prior)){
                var left=new Dictionary<string,object>(prior);var right=new Dictionary<string,object>(row);left.Remove("id");right.Remove("id");
                if(kind=="app"){left["value"]=identity;right["value"]=identity;}
                if(migrate&&Equal(left,right))continue;throw Invalid("conflicting duplicate library resource");
            }
            resources.Add(identity,row);uniqueLibrary.Add(row);
        }
        data["schemaVersion"]=1;data["sessions"]=sessions;data["library"]=uniqueLibrary.ToArray();
    }
}
