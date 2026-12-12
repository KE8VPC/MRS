using System.IO;
namespace MRS;

// Audit batch 1 (Codex C2): when a saved file cannot be loaded, keep the original beside it before defaults are
// used and saved, so a recoverable file is never silently replaced. Returns the kept copy's path, or "" if none.
internal static class DamagedFiles
{
 internal static string Preserve(string path)
 {
  try{
   if(!File.Exists(path))return "";
   string dir=Path.GetDirectoryName(path)!,name=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);
   string kept=Path.Combine(dir,$"{name}.damaged-{DateTime.Now:yyyyMMdd-HHmmss}{ext}");for(int i=2;File.Exists(kept)&&i<100;i++)kept=Path.Combine(dir,$"{name}.damaged-{DateTime.Now:yyyyMMdd-HHmmss}-{i}{ext}");
   File.Copy(path,kept,false);return kept;
  }catch{return "";}
 }
 internal static string Note(string kept)=>kept.Length>0?" The original was kept as "+Path.GetFileName(kept)+".":"";
}
