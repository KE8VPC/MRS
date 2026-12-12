using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
namespace MRS;

// Audit H1 (Dec 12, 2026; Codex cautions applied): unexpected errors are written to crash-<time>.log and explained.
// Nothing is blindly continued or force-saved: on the UI thread the user chooses a normal close (each window saves
// through its usual close path) or to keep running; a background-thread crash (process ending) only writes the log
// and the IDs list, which refuses to save if it did not load cleanly. Unobserved task errors are logged, not fatal.
internal static class CrashGuard
{
 internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MRS");
 private static int reporting;private static bool installed;
 private static bool Interactive=>Environment.GetCommandLineArgs().Length==1;
 internal static void Install(Application app)
 {
  if(installed)return;installed=true;
  app.DispatcherUnhandledException+=(_,e)=>OnUiException(app,e);
  AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{if(e.ExceptionObject is Exception ex){Write(ex,"Background thread (M.R.S. is closing)");try{IdsBook.Shared.Save();}catch{}}};
  TaskScheduler.UnobservedTaskException+=(_,e)=>{Write(e.Exception,"Background task (not fatal)");e.SetObserved();};
 }
 private static void OnUiException(Application app,DispatcherUnhandledExceptionEventArgs e)
 {
  string log=Write(e.Exception,"User interface");
  if(!Interactive||Interlocked.Exchange(ref reporting,1)==1){return;} // tests and repeat errors: logged; tests keep default behavior
  try{
   bool started=app.Windows.OfType<MainWindow>().Any(w=>w.IsLoaded);
   if(!started){
    MessageBox.Show($"M.R.S. could not start:\n\n{e.Exception.Message}\n\nDetails were saved to:\n{log}\n\nIf this started after a settings change, a .damaged copy of the file may explain it. Send the log to Claude or Codex.","M.R.S. could not start",MessageBoxButton.OK,MessageBoxImage.Error);
    e.Handled=true;app.Shutdown(1);return;
   }
   var answer=MessageBox.Show($"M.R.S. hit an unexpected error:\n\n{e.Exception.Message}\n\nDetails were saved to:\n{log}\n\nYes: close M.R.S. normally (settings, library, IDs and discovery progress save as usual).\nNo: keep running. It may be unstable; close and restart when convenient.","M.R.S. unexpected error",MessageBoxButton.YesNo,MessageBoxImage.Error,MessageBoxResult.Yes);
   e.Handled=true;
   if(answer==MessageBoxResult.Yes)foreach(var w in app.Windows.OfType<MainWindow>().ToArray())try{w.Close();}catch(Exception ex){Write(ex,"Closing after error");}
  }finally{Interlocked.Exchange(ref reporting,0);}
 }
 // Returns the log path ("" if it could not be written). Keeps the newest 20 crash logs.
 internal static string Write(Exception ex,string where,string? folder=null)
 {
  try{
   string dir=folder??Folder;Directory.CreateDirectory(dir);string path=Path.Combine(dir,$"crash-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log");
   var text=new StringBuilder();text.AppendLine($"M.R.S. {typeof(CrashGuard).Assembly.GetName().Version} · {DateTimeOffset.Now:O} · {where}");
   text.AppendLine($"Process {Environment.ProcessId} · args: {string.Join(' ',Environment.GetCommandLineArgs().Skip(1))} · OS {Environment.OSVersion}");
   text.AppendLine();text.AppendLine(ex.ToString());
   File.WriteAllText(path,text.ToString());
   foreach(var old in new DirectoryInfo(dir).GetFiles("crash-*.log").OrderByDescending(f=>f.Name).Skip(20))try{old.Delete();}catch{}
   return path;
  }catch{return "";}
 }
}
