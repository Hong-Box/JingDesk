using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using LiteDesk;
class AppMigrationTests {
 static int n;
 static void A(bool b,string m){if(!b)throw new Exception(m);n++;}
 static int Main(){string root=Path.Combine(Path.GetTempPath(),"LiteDesk-AppMigration-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
 try{
 var area=new Rectangle(0,0,1920,1080);var store=new ConfigStore(root);var c=DeskDefaults.Create(area);var docs=c.Zones.Single(z=>z.Id=="docs");var other=new ZoneConfig{Id="other",Title="其他项目",Kind="desktop"};c.Zones.Add(other);docs.Title="文档资料";var apps=c.Zones.Single(z=>z.Id=="apps");
 string p=Path.Combine(root,"photo.png"),p2=Path.Combine(root,"a.txt");File.WriteAllText(p,"fixture");File.WriteAllText(p2,"fixture");
 docs.Pins.Add(p2);docs.Pins.Add(p);other.Collapsed=false;apps.Title="应用捷径";var pics=new ZoneConfig{Id="pics",Title="图片素材",Kind="desktop",Pins=new List<string>{p,p2}};
 c.Zones.Add(pics);c.Rules.Single(r=>r.Pattern=="picture").ZoneId="pics";c.Rules.Add(new RuleConfig{Name="旧规则",Kind="extension",Pattern=".webp",ZoneId="pics"});
 store.Save(c);string raw=File.ReadAllText(Path.Combine(root,"config.json"));raw=raw.Replace(",\"AppCategories\":[],\"AppOverrides\":{}","");File.WriteAllText(Path.Combine(root,"config.json"),raw);
 var migrated=store.Load(area);A(migrated.Zones.Count==2,"two zones after migration");A(migrated.Zones.Single(z=>z.Id=="apps").Title=="全部应用","legacy default title migrates");A(!migrated.Zones.Any(z=>z.Id=="other"),"legacy Other merged");
 A(migrated.Zones.Single(z=>z.Id=="docs").Pins.Count==2,"merged pins without duplicates");A(migrated.Rules.Count==c.Rules.Count&&migrated.Rules.Where(r=>r.Pattern=="picture"||r.Pattern==".webp").All(r=>r.ZoneId=="docs"),"all photo rules merged");
 A(File.Exists(p)&&File.Exists(p2),"original files stay in place");store.Save(migrated);A(store.Load(area).Zones.Count==2,"migration idempotent");
 pics.Title="我的照片项目";store.Save(c);var custom=store.Load(area);A(custom.Zones.Count==3&&custom.Zones.Any(z=>z.Id=="pics"),"rename preserved");A(custom.Rules.Any(r=>r.ZoneId=="pics"),"custom rules untouched");
 Console.WriteLine("PASS "+n+" migration assertions");return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}
 finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}