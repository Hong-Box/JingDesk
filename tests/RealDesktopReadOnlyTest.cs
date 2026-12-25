using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
namespace LiteDesk{
 class RealDesktopReadOnlyTest{
 [STAThread]static void Main(){
  var cfg=DeskDefaults.Create(new Rectangle(0,0,1920,1080));
  var roots=new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)}.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  int expected=roots.Sum(r=>new DirectoryInfo(r).EnumerateFileSystemInfos().Count(f=>(f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))==0));
  var snap=Catalog.Scan(cfg,roots,CancellationToken.None);
  Console.WriteLine("Actual desktop expected={0}; collected={1}; errors={2}",expected,snap.All.Count,snap.Errors.Count);
  foreach(var z in cfg.Zones)Console.WriteLine("{0}={1}",z.Id,snap.ByZone[z.Id].Count);
  if(expected!=snap.All.Count||snap.ByZone.Values.Sum(x=>x.Count)!=expected||snap.Errors.Count!=0)Environment.Exit(1);
  foreach(var item in snap.All)DesktopIntegration.ExistingLocal(item.Path);
  Console.WriteLine("PASS all real local desktop items resolve to existing paths; no file altered.");
 }
 }
}