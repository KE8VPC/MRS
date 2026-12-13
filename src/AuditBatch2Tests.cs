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
  check(CrashGuard.OnlyCancellation(new AggregateException(new OperationCanceledException(),new TaskCanceledException()))&&!CrashGuard.OnlyCancellation(new AggregateException(new OperationCanceledException(),new IOException("x")))&&CrashGuard.Folder.Contains("MRS-test-crashes"),"Cancelled background operations are not logged as crashes, and test runs keep crash logs out of the user's data folder");
  // A3-2: one failing receiver subscriber no longer ends the receiver; the others still run and it is reported once.
  string crashDir=Path.Combine(root,"rx");using(var rx=new RtlReceiver{CrashFolder=crashDir}){string? status=null;int good=0;rx.Status+=m=>status=m;
   Action bad=()=>throw new InvalidOperationException("synthetic decoder failure");Action ok=()=>good++;var both=(Action)Delegate.Combine(bad,ok)!;
   rx.RaiseEach(both,d=>((Action)d)());string first=status??"";status=null;rx.RaiseEach(both,d=>((Action)d)());
   check(good==2&&first.Contains("kept running")&&status==null&&Directory.GetFiles(crashDir,"crash-*.log").Length==1,"A failing decoder handler is isolated: other subscribers keep running and the failure is reported once with a crash log");}
  // C4: CSV import is all-or-nothing when it would exceed the ID limit.
  var full=new IdsBook(Path.Combine(root,"full.json"));for(int i=1;i<IdsBook.MaxEntries;i++)full.Observe("DMR · Big","Radio",i.ToString(),null,DateTimeOffset.UtcNow);
  string csv=Path.Combine(root,"over.csv");File.WriteAllText(csv,"system,kind,id,alias\nDMR · Big,Radio,1,Existing update\nDMR · Big,Radio,900001,New A\nDMR · Big,Radio,900002,New B\n");bool refused=false;try{full.ImportCsv(csv);}catch(IOException){refused=true;}
  check(refused&&full.Entries().Length==IdsBook.MaxEntries-1&&full.Alias("DMR · Big","Radio","1")=="","An import that would exceed the ID limit changes nothing (not even existing rows) and says why");
  try{Directory.Delete(root,true);}catch{}
 }
}
