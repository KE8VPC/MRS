using System.IO;
namespace MRS;

// Audit A2-2 (user decision Dec 12, 2026): daily session logs are kept for 90 days.
public partial class MainWindow
{
 internal const int SessionLogDays=90;
 private void InitializeHousekeeping()
 {
  if(diagnosticWorkspace||Environment.GetCommandLineArgs().Length>1)return;
  string folder=dataFolder;_=Task.Run(()=>PruneSessionLogs(folder,DateTime.UtcNow));
 }
 internal static int PruneSessionLogs(string folder,DateTime nowUtc,int days=SessionLogDays)
 {
  int removed=0;
  try{foreach(var file in Directory.GetFiles(folder,"session-*.log")){string stamp=Path.GetFileNameWithoutExtension(file)["session-".Length..];
   if(DateTime.TryParseExact(stamp,"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out var day)&&(nowUtc-day).TotalDays>days)
    try{File.Delete(file);removed++;}catch{}}}
  catch{}
  return removed;
 }
}
