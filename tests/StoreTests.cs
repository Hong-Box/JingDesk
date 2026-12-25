using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using LiteDesk;
public static class StoreTests {
 static int n;
 static void A(bool ok,string message){ n++; if(!ok) throw new Exception(message); }
 static void Reject(Action a, string msg){bool caught=false; try{a();}catch(InvalidDataException){caught=true;}catch(ArgumentException){caught=true;}catch(UnauthorizedAccessException){caught=true;} A(caught,msg);}
 public static int Main(){
  string root=Path.Combine(Path.GetTempPath(),"LiteDesk-StoreTests-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try{
   Rectangle area=new Rectangle(-1200,10,1200,760);
   foreach(Rectangle r in new [] {area,new Rectangle(0,0,800,600),new Rectangle(0,0,420,660),new Rectangle(0,0,1920,1080)}){
    DeskConfig d=DeskDefaults.Create(r); A(d.Schema==1 && d.Zones.Count==2,"two default zones"); var known=new HashSet<string>(); foreach(var z in d.Zones){A(r.Contains(z.Bounds),"fitted geometry");A(known.Add(z.Id),"unique ID");}
    foreach(string id in new[]{"apps","docs"})A(known.Contains(id),"known default zone");
    foreach(var rule in d.Rules)A(known.Contains(rule.ZoneId),"no dangling defaults");
    for(int i=0;i<d.Zones.Count;i++)for(int j=i+1;j<d.Zones.Count;j++) A(!d.Zones[i].Bounds.IntersectsWith(d.Zones[j].Bounds),"non-overlap"); 
   }
   string configDir=Path.Combine(root,"config"); ConfigStore s=new ConfigStore(configDir); DeskConfig c=s.Load(area);
   A(!Directory.Exists(configDir),"load default doesn't create files"); A(!c.StartWithWindows,"startup opt-in"); A(s.LastWarning=="","no initial warning");
   string primary=Path.Combine(configDir,"config.json"), prev=Path.Combine(configDir,"config.prev.json");
   string pin=Path.Combine(root,"虚构 的文件.txt"); c.Zones[0].Pins.Add(pin); c.Zones[0].Title="快捷方式测试"; c.Zones[0].X=-312;
   s.Save(c); A(File.Exists(primary),"first commit"); A(!File.Exists(pin),"pin never created"); A(!File.ReadAllText(primary).Contains("\"Bounds\""),"one geometry representation");
   var first=s.Load(area); A(first.Zones[0].Title=="快捷方式测试" && first.Zones[0].X==-312 && first.Zones[0].Pins[0]==pin,"UTF8 round trip, negative screen coords");
   c.Zones[0].Title="第二次"; s.Save(c); A(File.Exists(prev),"previous generation captured");
   string exported=Path.Combine(root,"布局.json"); c.StartWithWindows=true;s.Backup(exported,c); A(File.Exists(exported),"layout exported"); A(!File.ReadAllText(exported).Contains("\"StartWithWindows\":true"),"backup does not export autorun");c.StartWithWindows=false;
   string unrelated=Path.Combine(root,"unrelated.json"); File.WriteAllText(unrelated,"{\"unrelated\":42}");
   Reject(delegate{s.Backup(unrelated,c);},"refuse overwriting unrelated JSON"); A(File.ReadAllText(unrelated)=="{\"unrelated\":42}","unrelated data preserved");
   Reject(delegate{s.Backup(primary,c);},"backup destination cannot be running primary");
   File.WriteAllText(primary,"{corrupt"); var fallback=s.Load(area); A(fallback.Zones[0].Title=="快捷方式测试" && s.LastWarning.Length>0,"recover last good");
   s.Save(c); A(File.ReadAllText(prev).Contains("快捷方式测试"),"bad primary never rotates over last good");
   c.StartWithWindows=true;s.Save(c); s.Restore(exported,area); A(s.Load(area).Zones[0].Title=="第二次","restore persisted"); A(s.Load(area).StartWithWindows,"restore preserves existing local startup preference");
   var bad=DeskDefaults.Create(area); bad.Zones.Add(bad.Zones[0]); string before=File.ReadAllText(primary);
   Reject(delegate{s.Save(bad);},"duplicate ID rejected"); A(File.ReadAllText(primary)==before,"bad save untouched");
   foreach(string payload in new[]{"{}","{\"Schema\":99,\"Zones\":[]}","{\"Schema\":1,\"Zones\":[],\"Rules\":[]}","{\"Schema\":1,\"Zones\":[{\"Id\":\"z\",\"Kind\":\"folder\",\"FolderPath\":\"..\\\\..\\\\fake\"}]}","{","[]",new string('x',3*1024*1024)}){
     string malicious=Path.Combine(root,"invalid.json"); File.WriteAllText(malicious,payload); Reject(delegate{s.Restore(malicious,area);},"invalid restore refused"); A(File.ReadAllText(primary)==before,"failed restore leaves current config");
   }
   var unsafePaths=DeskDefaults.Create(area); unsafePaths.Zones[0].Pins.Add(@"\\.\PhysicalDrive0");
   Reject(delegate{s.Save(unsafePaths);},"device path refused"); A(!File.Exists(pin),"no user file touched");
   Console.WriteLine("StoreTests: "+n+" assertions passed");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
  finally{string temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;string abs=Path.GetFullPath(root);if(abs.StartsWith(temp,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(abs).StartsWith("LiteDesk-StoreTests-",StringComparison.Ordinal))Directory.Delete(abs,true);}
 }
}