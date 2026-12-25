using System;
using System.IO;
using System.Linq;
using System.Threading;
using LiteDesk;
class MultiRootTest {
 static void Main(){
  var root=Path.Combine(Path.GetTempPath(),"LiteDeskMultiRoot-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  string a=Path.Combine(root,"Private"),b=Path.Combine(root,"Public");Directory.CreateDirectory(a);Directory.CreateDirectory(b);
  File.WriteAllText(Path.Combine(a,"private.txt"),"one");File.WriteAllText(Path.Combine(b,"public.txt"),"two");
  var c=new DeskConfig();c.Zones.Add(new ZoneConfig{Id="other",Title="其他"});
  var s=Catalog.Scan(c,new[]{a,b,a},CancellationToken.None);
  if(s.All.Count!=2||s.ByZone["other"].Count!=2||!File.Exists(Path.Combine(a,"private.txt"))||!File.Exists(Path.Combine(b,"public.txt")))throw new Exception("multi-root scan failed");
  Console.WriteLine("PASS private and public virtual desktop roots, deduplicated, originals intact");
 }
}