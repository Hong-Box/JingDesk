using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using LiteDesk;
class DefaultCollectionTests {
 static void Check(bool value,string name){if(!value)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static void Main(){
  string root=Path.Combine(Path.GetTempPath(),"LiteDeskDefault-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  string desktop=Path.Combine(root,"desktop"),common=Path.Combine(root,"common");Directory.CreateDirectory(desktop);Directory.CreateDirectory(common);
  string[] names={"Editor.lnk","Utility.exe","工作计划.md","记录.txt","图像.png","未知数据.dat","音频.mp3","打包.zip"};
  foreach(string n in names)File.WriteAllText(Path.Combine(desktop,n),"isolated fixture");
  Directory.CreateDirectory(Path.Combine(desktop,"项目文件夹"));File.WriteAllText(Path.Combine(common,"Public App.lnk"),"isolated fixture"); File.SetAttributes(common,File.GetAttributes(common)|FileAttributes.Hidden); File.WriteAllText(Path.Combine(common,"desktop.ini"),"fixture"); File.SetAttributes(Path.Combine(common,"desktop.ini"),FileAttributes.Hidden|FileAttributes.System);
  var cfg=DeskDefaults.Create(new Rectangle(0,0,1920,1080));var snap=Catalog.Scan(cfg,new[]{desktop,common},CancellationToken.None);
  Check(cfg.Zones.Count==2&&cfg.Zones.All(z=>!z.Collapsed),"two default zones");Check(cfg.ShowZones&&cfg.Watch&&cfg.Zones.All(z=>z.View=="grid"&&z.Kind=="desktop"),"default virtual zones visible, grid, automatic scan");
  Check(snap.All.Count==10&&snap.ByZone.Values.Sum(z=>z.Count)==10,"all eligible default files and folders collected exactly once");
  Check(snap.ByZone["apps"].Count==3&&snap.ByZone["docs"].Count==7&&!snap.ByZone.ContainsKey("pics")&&!snap.ByZone.ContainsKey("folders")&&!snap.ByZone.ContainsKey("other"),"apps, docs, photos, folders and remaining types grouped");
  Check(names.All(n=>File.Exists(Path.Combine(desktop,n)))&&Directory.Exists(Path.Combine(desktop,"项目文件夹")),"original fixtures remain where they were");
 }
}