using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>Only voluntary overrides consume this ledger; callers serialize access.</summary>
internal sealed class EmergencyBudget {
    readonly string path;
    internal EmergencyBudget(string directory){path=Path.Combine(directory,"emergency-days.json");}
    static string Day(DateTime local){return local.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    Dictionary<string,object> Read(){
        var ledger=LocalJsonStore.Read(path)??new Dictionary<string,object>();
        foreach(var pair in ledger){
            DateTime day;var values=pair.Value as IEnumerable;
            if(!DateTime.TryParseExact(pair.Key,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day)||values==null||pair.Value is string)throw new InvalidDataException("Emergency ledger is invalid. Restore a verified backup; independent safety recovery remains available.");
            var used=values.Cast<object>().ToArray();
            if(used.Length>2||used.Any(item=>!(item is string)||String.IsNullOrWhiteSpace((string)item))||used.Distinct().Count()!=used.Length)throw new InvalidDataException("Emergency ledger entries are invalid. No allowance was reset.");
        }
        return ledger;
    }
    static string[] Used(Dictionary<string,object> ledger,string day){return ledger.ContainsKey(day)?((IEnumerable)ledger[day]).Cast<object>().Select(Convert.ToString).ToArray():new string[0];}
    internal int Remaining(DateTime local){return Math.Max(0,2-Used(Read(),Day(local)).Length);}
    internal bool Consume(string session,DateTime local){
        var ledger=Read();string day=Day(local);var used=Used(ledger,day);
        if(used.Contains(session))return true;
        if(used.Length>=2)return false;
        ledger[day]=used.Concat(new[]{session}).ToArray();
        // Retain past local dates so clock/timezone changes do not grant an immediate refill.
        var bounded=ledger.Where(pair=>pair.Key==day).Concat(ledger.Where(pair=>pair.Key!=day).OrderByDescending(pair=>pair.Key,StringComparer.Ordinal).Take(31)).ToDictionary(pair=>pair.Key,pair=>pair.Value);
        LocalJsonStore.Write(path,bounded,1048576,true);return true;
    }
    internal static void SelfTest(string directory){
        var budget=new EmergencyBudget(directory);var day=new DateTime(2030,3,4,23,59,0);
        if(budget.Remaining(day)!=2||!budget.Consume("a",day)||!budget.Consume("a",day)||budget.Remaining(day)!=1||!budget.Consume("b",day)||budget.Consume("c",day)||budget.Remaining(day)!=0||budget.Remaining(day.AddDays(1))!=2||new EmergencyBudget(directory).Remaining(day)!=0)throw new Exception("Daily emergency ledger test failed.");
        var futureDirectory=Path.Combine(directory,"future-dates");Directory.CreateDirectory(futureDirectory);
        var future=new Dictionary<string,object>();for(int i=1;i<=32;i++)future[Day(day.AddDays(i))]=new[]{"future-session"};
        LocalJsonStore.Write(Path.Combine(futureDirectory,"emergency-days.json"),future);
        var shifted=new EmergencyBudget(futureDirectory);if(!shifted.Consume("today",day)||shifted.Remaining(day)!=1||!shifted.Consume("today",day)||shifted.Remaining(day)!=1)throw new Exception("Future dates evicted today's emergency quota.");
        string badPath=Path.Combine(futureDirectory,"emergency-days.json");LocalJsonStore.Write(badPath,new Dictionary<string,object>{{Day(day),new[]{"duplicate","duplicate"}}});
        bool rejected=false;try{shifted.Remaining(day);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Corrupt quota data was accepted.");
        Console.WriteLine("Emergency ledger passed: daily limits, idempotence, persistence, midnight, future-date retention and corrupt-data rejection.");
    }
}
