using System.IO;
namespace MRS;

// Audit M1 (Dec 12, 2026): settings and state are written to a temporary file and then moved into place, so a
// crash or power loss during a save can never leave a half-written file behind.
internal static class AtomicFile
{
 internal static void WriteAllText(string path,string text)
 {
  string? dir=Path.GetDirectoryName(path);if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
  string temp=path+".tmp";File.WriteAllText(temp,text);File.Move(temp,path,true);
 }
}
