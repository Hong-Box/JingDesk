using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using LiteDesk;

public static class CatalogTests {
 static int count;
 static void Check(bool b,string text){if(!b)throw new Exception(text);count++;}
 static ZoneConfig Zone(string id,string kind){return new ZoneConfig{Id=id,Title=id,Kind=kind};}
 static RuleConfig Rule(string k,string p,string z){return new RuleConfig{Kind=k,Pattern=p,ZoneId=z};}
 static string Put(string dir,string n,string v){string p=Path.Combine(dir,n);File.WriteAllText(p,v);return p;}
 public static int Main(){string tmp=Path.Combine(Path.GetTempPath(),"LiteDesk-CatalogTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
 try{
 string desk=Directory.CreateDirectory(Path.Combine(tmp,"Desktop")).FullName;
 string mapped=Directory.CreateDirectory(Path.Combine(tmp,"Mapped")).FullName;
 string child=Directory.CreateDirectory(Path.Combine(desk,"nested")).FullName;Put(child,"never.txt","deep");
 string doc=Put(desk,"note.TXT","doc"), pin=Put(desk,"pinned.TXT","pinned"), special=Put(desk,"invoice.PDF","6"), other=Put(desk,"a.xyz","4");
 string app=Put(desk,"tool.EXE","7"), ext=Put(tmp,"external.txt","8"), hidden=Put(desk,"hidden.txt","9");File.SetAttributes(hidden,FileAttributes.Hidden);
 Put(mapped,"m.png","pngdata");Put(mapped,"a.txt","x");
 var cfg=new DeskConfig();var docs=Zone("docs","desktop");var specials=Zone("special","desktop");var apps=Zone("apps","desktop");var fallback=Zone("other","desktop");var manual=Zone("pins","custom");var map1=Zone("map1","folder");var map2=Zone("map2","folder");map1.FolderPath=map2.FolderPath=mapped;map1.Sort="size";
 manual.Pins.Add(pin);manual.Pins.Add(ext);manual.Pins.Add(ext.ToUpperInvariant());manual.Pins.Add(Path.Combine(tmp,"gone"));manual.Pins.Add(@"\\server\share\reject");
 cfg.Zones.AddRange(new[]{docs,specials,apps,fallback,manual,map1,map2});cfg.Rules.Add(Rule("keyword","INVOICE","special"));cfg.Rules.Add(Rule("extension","*.txt; .pdf,MD","docs"));cfg.Rules.Add(Rule("kind","app","apps"));
 var snap=Catalog.Scan(cfg,desk,CancellationToken.None);
 Check(snap.ByZone["docs"].Select(x=>x.Path).SequenceEqual(new[]{doc}),"extension categorization & pin override");
 Check(snap.ByZone["special"].Single().Path==special,"keyword precedes extension");Check(snap.ByZone["apps"].Single().Path==app,"kind app");
 Check(snap.ByZone["other"].Count==2 && snap.ByZone["other"].Any(x=>x.IsDirectory&&x.Path==child),"fallback includes top-level folder");
 Check(snap.ByZone["pins"].Count==2&&snap.ByZone["pins"].All(x=>x.IsPinned),"pins dedup and missing ignored");
 Check(snap.ByZone["map1"].Count==2&&snap.ByZone["map2"].Count==2,"two mapped panels");
 Check(snap.ByZone["map1"][0].Name=="m.png","sort size descending");Check(snap.ByZone["map2"][0].Name=="a.txt","sort name ascending");
 Check(snap.All.Count==9&&snap.All.Select(x=>x.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()==9,"dedup search across maps");
 Check(!snap.All.Any(x=>x.Name=="hidden.txt"||x.Name=="never.txt"),"nonrecursive visible only");Check(snap.Errors.Count>0,"diagnostics");
 Check(File.Exists(doc)&&File.ReadAllText(pin)=="pinned"&&File.Exists(other),"non-destructive");
 var t=new CancellationToken(true);bool cancelled=false;try{Catalog.Scan(cfg,desk,t);}catch(OperationCanceledException){cancelled=true;}Check(cancelled,"cancellation");
 cfg.Rules[0].Enabled=false;cfg.Rules.Insert(0,Rule("extension",".pdf","map1"));snap=Catalog.Scan(cfg,desk,CancellationToken.None);Check(snap.ByZone["docs"].Any(x=>x.Path==special),"disabled rule and bad target skipped");
 var perf=new DeskConfig();perf.Zones.Add(Zone("other","desktop"));string bulk=Directory.CreateDirectory(Path.Combine(tmp,"bench")).FullName;for(int i=0;i<1000;i++)Put(bulk,i.ToString("D4")+".txt","x");var sw=Stopwatch.StartNew();var batch=Catalog.Scan(perf,bulk,CancellationToken.None);sw.Stop();Check(batch.All.Count==1000,"1000-item real scan");long first=sw.ElapsedMilliseconds;
 cfg.Zones.Find(z=>z.Id=="map1").Sort="modified";File.SetLastWriteTimeUtc(Path.Combine(mapped,"a.txt"),DateTime.UtcNow.AddDays(-3));File.SetLastWriteTimeUtc(Path.Combine(mapped,"m.png"),DateTime.UtcNow.AddDays(-1));
 cfg.Zones.Find(z=>z.Id=="map2").Sort="type";snap=Catalog.Scan(cfg,desk,CancellationToken.None);Check(snap.ByZone["map1"][0].Name=="m.png"&&snap.ByZone["map2"][0].Name=="m.png","modified descending/type ascending");
 string sys=Put(desk,"system.txt","secret");File.SetAttributes(sys,FileAttributes.System);snap=Catalog.Scan(cfg,desk,CancellationToken.None);Check(!snap.All.Any(i=>i.Path==sys),"system file skipped");
 var broken=Zone("missing","folder");broken.FolderPath=Path.Combine(tmp,"not-present");cfg.Zones.Add(broken);snap=Catalog.Scan(cfg,desk,CancellationToken.None);Check(snap.ByZone["missing"].Count==0&&snap.Errors.Any(s=>s.Contains("not-present")),"missing folder panel remains usable");
 for(int i=1000;i<10005;i++)Put(bulk,i.ToString("D5")+".bin","x");sw.Restart();var capped=Catalog.Scan(perf,bulk,CancellationToken.None);sw.Stop();Check(capped.All.Count==Catalog.MaxEntries&&capped.Errors.Any(x=>x.Contains("10000")),"hard bounded enumeration signals truncation");
 Check(Directory.EnumerateFileSystemEntries(bulk).Count()==10005,"no real file removed by scan cap");
 Console.WriteLine("PASS "+count+" assertions; synthetic 1000-entry scan: "+first+" ms; capped 10005: "+sw.ElapsedMilliseconds+" ms ("+capped.All.Count+" rows)");return 0;
 }finally{Directory.Delete(tmp,true);}}
}

