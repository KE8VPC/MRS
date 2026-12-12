using System.Diagnostics;
using System.Runtime.InteropServices;
namespace MRS;

// Audit A1-1 (Dec 12, 2026): helper processes M.R.S. starts (SDR workers, decoders, transmit helpers) are placed
// in one Windows Job Object with kill-on-close. When M.R.S. exits for any reason, including a crash, Windows
// ends them too, so an orphaned worker can no longer hold an SDR ("device busy" on the next start).
// User-facing programs (web links, media players, folders) are not attached and stay open.
internal static class OwnedProcesses
{
 private const uint KillOnJobClose=0x2000;private const int ExtendedLimitInformation=9;
 [StructLayout(LayoutKind.Sequential)] private struct BasicLimit{public long PerProcessUserTimeLimit,PerJobUserTimeLimit;public uint LimitFlags;public UIntPtr MinimumWorkingSetSize,MaximumWorkingSetSize;public uint ActiveProcessLimit;public UIntPtr Affinity;public uint PriorityClass,SchedulingClass;}
 [StructLayout(LayoutKind.Sequential)] private struct IoCounters{public ulong ReadOperationCount,WriteOperationCount,OtherOperationCount,ReadTransferCount,WriteTransferCount,OtherTransferCount;}
 [StructLayout(LayoutKind.Sequential)] private struct ExtendedLimit{public BasicLimit Basic;public IoCounters Io;public UIntPtr ProcessMemoryLimit,JobMemoryLimit,PeakProcessMemoryUsed,PeakJobMemoryUsed;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr CreateJobObject(IntPtr attributes,string? name);
 [DllImport("kernel32.dll",SetLastError=true)] private static extern bool SetInformationJobObject(IntPtr job,int infoClass,ref ExtendedLimit info,uint length);
 [DllImport("kernel32.dll",SetLastError=true)] private static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll",SetLastError=true)] private static extern bool IsProcessInJob(IntPtr process,IntPtr job,out bool result);
 private static readonly Lazy<IntPtr> job=new(Create);
 internal static string Error{get;private set;}="";
 private static IntPtr Create()
 {
  if(!OperatingSystem.IsWindows())return IntPtr.Zero;
  IntPtr h=CreateJobObject(IntPtr.Zero,null);if(h==IntPtr.Zero){Error="CreateJobObject failed: "+Marshal.GetLastWin32Error();return IntPtr.Zero;}
  var info=new ExtendedLimit{Basic=new BasicLimit{LimitFlags=KillOnJobClose}};
  if(!SetInformationJobObject(h,ExtendedLimitInformation,ref info,(uint)Marshal.SizeOf<ExtendedLimit>())){Error="SetInformationJobObject failed: "+Marshal.GetLastWin32Error();return IntPtr.Zero;}
  return h; // Intentionally never closed: the handle closes when M.R.S. exits, which ends every attached helper.
 }
 // Call right after Start(). Never throws; containment is best effort and a failure is recorded in Error.
 internal static Process Attach(Process process)
 {
  try{if(job.Value!=IntPtr.Zero&&!process.HasExited&&!AssignProcessToJobObject(job.Value,process.Handle))Error="AssignProcessToJobObject failed: "+Marshal.GetLastWin32Error();}
  catch(Exception ex){Error=ex.Message;}
  return process;
 }
 internal static bool Contains(Process process)=>job.Value!=IntPtr.Zero&&!process.HasExited&&IsProcessInJob(process.Handle,job.Value,out bool inside)&&inside;
}
