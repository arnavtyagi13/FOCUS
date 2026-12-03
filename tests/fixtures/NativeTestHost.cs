using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

// Chrome test host: always isolates helper storage, even if Chromium filters its environment.
internal static class NativeTestHost {
    static void Pump(Stream input,Stream output){byte[] buffer=new byte[8192];int count;while((count=input.Read(buffer,0,buffer.Length))>0){output.Write(buffer,0,count);output.Flush();}}
    static int Main(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        var start=new ProcessStartInfo(File.ReadAllText(Path.Combine(root,"helper-path.txt")).Trim()){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        start.EnvironmentVariables["FOCUS_TEST_DATA_DIR"]=Path.Combine(root,"state");
        if(File.Exists(Path.Combine(root,"workspace-test.flag")))start.EnvironmentVariables["FOCUS_STUDY_WORKSPACE"]="1";
        using(var helper=Process.Start(start)){
            Task.Run(()=>{try{Pump(Console.OpenStandardInput(),helper.StandardInput.BaseStream);}finally{helper.StandardInput.Close();}});
            Pump(helper.StandardOutput.BaseStream,Console.OpenStandardOutput());
            if(!helper.WaitForExit(3000)){helper.Kill();return 1;}
            return helper.ExitCode;
        }
    }
}
