using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

/// <summary>Pure policy: input decisions and fail-open lifetime, without Windows mutations.</summary>
internal static class LecturePolicy {
    internal static double ExitWaitMs(Dictionary<string,object> session){
        double value=session.ContainsKey("exitWaitMs")?Convert.ToDouble(session["exitWaitMs"]):Convert.ToString(session["level"])=="easy"?30000:300000;
        if(Double.IsNaN(value)||Double.IsInfinity(value)||value<1000||value>3600000||value%1000!=0)throw new Exception("Choose an early-exit wait of 1–3600 whole seconds.");
        return value;
    }
    internal const int EmergencyHoldSeconds = 8;
    internal const int BrowserTimeoutSeconds = 30;
    internal static string ReadyEvent(string id){return @"Local\FocusLectureReady-"+id;}

    internal static bool SwitchesWindow(int key,bool alt,bool control) {
        return key==0x5B || key==0x5C || (alt && (key==9 || key==0x1B || key==0x73)) || (control && (key==0x1B || key==0x57 || key==0x73));
    }

    internal static bool AddressShortcut(int key,bool alt,bool control,bool shift){
        return !shift && ((control && !alt && key==0x4C) || (alt && !control && key==0x44));
    }

    internal static bool BlockKey(int key, bool control, bool alt, bool windows) {
        if (key == 0x5B || key == 0x5C || windows) return true;
        if (alt || control) return true;
        if (key == 0x1B || key == 0x2C || key == 0x5D || (key >= 0x70 && key <= 0x87)) return true;
        // F toggles YouTube fullscreen; preserve the fixed lecture surface instead.
        return key == 0x46;
    }

    internal sealed class Lifetime {
        long deadlineBits,monotonicDeadline;volatile bool paused;
        internal Lifetime(double deadline, double now) {
            if (Double.IsNaN(deadline) || Double.IsInfinity(deadline) || deadline <= now)
                throw new ArgumentException("The lecture deadline must be in the future.");
            Update(false,deadline,now);
        }
        internal void Update(bool pause,double deadline,double now){
            if(pause){paused=true;return;}
            if(!paused&&Interlocked.Read(ref deadlineBits)==BitConverter.DoubleToInt64Bits(deadline))return;
            Interlocked.Exchange(ref deadlineBits,BitConverter.DoubleToInt64Bits(deadline));
            Interlocked.Exchange(ref monotonicDeadline,Stopwatch.GetTimestamp()+(long)(Math.Max(0,deadline-now)/1000*Stopwatch.Frequency));paused=false;
        }
        internal bool Expired(double now) {return !paused&&(now>=BitConverter.Int64BitsToDouble(Interlocked.Read(ref deadlineBits))||Stopwatch.GetTimestamp()>=Interlocked.Read(ref monotonicDeadline));}
    }
    internal sealed class DeliberateHold {
        readonly double seconds;double started=-1;
        internal DeliberateHold(double seconds){this.seconds=seconds;}
        internal bool Update(bool held,double elapsed){if(!held){started=-1;return false;}if(started<0)started=elapsed;return elapsed-started>=seconds;}
    }

    internal static void SelfTest() {
        int count = 0;
        Action<bool> check = value => { if (!value) throw new Exception("Lecture policy test failed at " + count); count++; };
        var exit=new Dictionary<string,object>{{"level","hard"},{"exitWaitMs",120000}};check(ExitWaitMs(exit)==120000);
        exit["exitWaitMs"]=0;bool invalidWait=false;try{ExitWaitMs(exit);}catch{invalidWait=true;}check(invalidWait);
        check(SwitchesWindow(9,true,false));check(!SwitchesWindow(9,false,true));
        check(AddressShortcut(0x4C,false,true,false));check(AddressShortcut(0x44,true,false,false));
        check(!AddressShortcut(0x4C,false,false,false));check(!AddressShortcut(0x4C,true,true,false));
        check(!AddressShortcut(0x4C,false,true,true));check(!AddressShortcut(0x46,false,true,false));
        check(SwitchesWindow(0x57,false,true));check(SwitchesWindow(0x73,false,true));check(!SwitchesWindow(0x57,false,false));
        check(!SwitchesWindow(0x46,false,true));check(!SwitchesWindow(0x20,false,false));
        check(BlockKey(9, false, true, false)); // Alt+Tab
        check(BlockKey(0x4C, true, false, false)); // Ctrl+L
        check(BlockKey(0x5B, false, false, false));
        check(BlockKey(0x1B, false, false, false));
        check(BlockKey(0x7A, false, false, false)); // F11
        foreach (int key in new[]{0x20,0x4B,0x4A,0x4C,0x43,0x4D,0x25,0x27,0x26,0x28,0xBE,0xBC,0xAF,0xAE})
            check(!BlockKey(key,false,false,false)); // player and volume controls
        var lifetime = new Lifetime(2000,1000);
        check(!lifetime.Expired(1500));
        check(lifetime.Expired(2000));
        lifetime.Update(true,2000,1500);check(!lifetime.Expired(9000));lifetime.Update(false,10000,9000);check(!lifetime.Expired(9500));check(lifetime.Expired(10000));
        var hold=new DeliberateHold(8);check(!hold.Update(true,0));check(!hold.Update(true,7.99));check(hold.Update(true,8));check(!hold.Update(false,9));check(!hold.Update(true,10));check(!hold.Update(true,17));check(hold.Update(true,18));
        Console.WriteLine("Lecture policy checks passed: " + count + ". No keyboard hook installed.");
    }
}
