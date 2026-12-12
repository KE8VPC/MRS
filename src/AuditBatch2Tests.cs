using System.Diagnostics;
using System.IO;
namespace MRS;

// Audit batch item 2 (Dec 12, 2026): crash diagnostics (H1) and owned child-process containment (A1-1).
internal static class AuditBatch2Tests
{
 internal static void Run(Action<bool,string> check)
 {
  string root=Path.Combine(Path.GetTempPath(),"mrs-audit2-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  string log;try{throw new InvalidOperationException("synthetic failure for the crash log");}catch(Exception ex){log=CrashGuard.Write(ex,"Self-test",root);}
  string text=File.Exists(log)?File.ReadAllText(log):"";
  check(text.Contains("synthetic failure for the crash log")&&text.Contains("Self-test")&&text.Contains("M.R.S. "),"An unexpected error is written to a crash log with the version, where it happened and the full details");
  for(int i=0;i<25;i++)File.WriteAllText(Path.Combine(root,$"crash-20000101-0000{i:00}-000.log"),"old");CrashGuard.Write(new Exception("newest"),"Self-test",root);
  check(Directory.GetFiles(root,"crash-*.log").Length==20&&Directory.GetFiles(root,"crash-*.log").Any(f=>File.ReadAllText(f).Contains("newest")),"Only the newest 20 crash logs are kept");
  var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec")??"cmd.exe","/c ping -n 30 127.0.0.1 >nul"){UseShellExecute=false,CreateNoWindow=true};
  using var child=OwnedProcesses.Attach(Process.Start(start)!);
  bool inside=OwnedProcesses.Contains(child);try{child.Kill(true);child.WaitForExit(3000);}catch{}
  check(inside&&OwnedProcesses.Error.Length==0,"Helper processes are placed in M.R.S.'s kill-on-close job, so they end with M.R.S. even after a crash");
  try{Directory.Delete(root,true);}catch{}
 }
}
