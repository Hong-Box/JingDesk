using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security;
using System.Threading;

namespace LiteDesk {
 public static class Catalog {
  public const int MaxEntries=10000;
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly FileAttributes Skip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline;
  static readonly Dictionary<string,string> Types=BuildTypes();
  static Dictionary<string,string> BuildTypes(){
   var d=new Dictionary<string,string>(CI);
   Action<string,string> add=(kind,extensions)=>{foreach(var e in extensions.Split(' '))d["."+e]=kind;};
   add("app","exe lnk url appref-ms msi msix appx bat cmd ps1 msc");
   add("document","txt md markdown rtf pdf doc docx docm odt xls xlsx xlsm ods csv tsv ppt pptx odp epub log json yaml yml xml ini html htm");
   add("picture","jpg jpeg jfif png gif bmp webp tiff tif heic heif avif ico svg dng raw");
   add("archive","zip rar 7z tar gz tgz bz2 xz cab iso zst");
   add("media","mp4 mov mkv avi wmv webm m4v ts flv mpg mpeg mp3 wav flac m4a aac ogg opus wma");
   return d;
  }
  static bool DiskException(Exception e){return e is IOException||e is UnauthorizedAccessException||e is ArgumentException||e is NotSupportedException||e is SecurityException;}
  static string LocalPath(string p){
   if(string.IsNullOrWhiteSpace(p)||p.Length<3||!char.IsLetter(p[0])||p[1]!=':'||(p[2]!='\\'&&p[2]!='/')||p.IndexOf(':',2)>=0) throw new IOException("只支持本机磁盘的绝对路径。");
   var full=Path.GetFullPath(p);var root=Path.GetPathRoot(full);
   if(full.Length>root.Length)full=full.TrimEnd('\\','/');return full;
  }
  static void VerifyRoot(string path,Dictionary<string,bool> local,bool desktopRoot=false){
   string root=Path.GetPathRoot(path);bool allowed;
   if(!local.TryGetValue(root,out allowed)){allowed=new DriveInfo(root).DriveType!=DriveType.Network;local[root]=allowed;}
   if(!allowed)throw new IOException("跳过网络磁盘。");
   // Walk from root to leaf, so even reading a child never traverses a surrogate.
   var chain=new Stack<string>();string current=path;
   while(!string.IsNullOrEmpty(current)){chain.Push(current);current=Path.GetDirectoryName(current);}
   while(chain.Count!=0){current=chain.Pop();var a=File.GetAttributes(current);
    if((a&FileAttributes.ReparsePoint)!=0)throw new IOException("跳过链接或重解析路径。");
    if(CI.Equals(current,path)&&!CI.Equals(current,root)&&(a&(FileAttributes.System|FileAttributes.Offline|(desktopRoot?0:FileAttributes.Hidden)))!=0)throw new IOException("跳过隐藏、系统或脱机路径。");
   }
  }
  static DeskItem Read(FileSystemInfo f){
   var a=f.Attributes;if((a&Skip)!=0)return null;bool dir=(a&FileAttributes.Directory)!=0;
   string ext=dir?"":f.Extension.ToLowerInvariant(), kind="folder";
   if(!dir&&!Types.TryGetValue(ext,out kind))kind="other";
   return new DeskItem{Path=f.FullName,Name=f.Name,Extension=ext,Kind=kind,IsDirectory=dir,ModifiedUtc=f.LastWriteTimeUtc,Size=dir?0L:((FileInfo)f).Length};
  }
  sealed class PreparedRule {
   public string Kind,Pattern,Zone;
   public HashSet<string> Tokens;
   public bool Matches(DeskItem i){if(Kind=="extension")return !i.IsDirectory&&Tokens.Contains(i.Extension);
    if(Kind=="kind")return Tokens.Contains(i.Kind);
    return i.Name.IndexOf(Pattern,StringComparison.OrdinalIgnoreCase)>=0;}
  }
  static List<PreparedRule> Prepare(DeskConfig cfg,Dictionary<string,ZoneConfig> zones){
   var result=new List<PreparedRule>();if(cfg.Rules==null)return result;
   foreach(var r in cfg.Rules){ZoneConfig z;if(r==null||!r.Enabled||string.IsNullOrWhiteSpace(r.ZoneId)||!zones.TryGetValue(r.ZoneId,out z)||!CI.Equals(z.Kind,"desktop")||string.IsNullOrWhiteSpace(r.Pattern))continue;
    string k=(r.Kind??"").Trim().ToLowerInvariant();if(k!="extension"&&k!="keyword"&&k!="kind")continue;
    var rr=new PreparedRule{Kind=k,Pattern=r.Pattern.Trim(),Zone=z.Id,Tokens=new HashSet<string>(CI)};
    if(k!="keyword")foreach(string segment in r.Pattern.Split(new char[]{';',',','|',' '},StringSplitOptions.RemoveEmptyEntries)){string s=segment.Trim();if(k=="extension"){s=s.TrimStart('*','.');if(s.Length==0)continue;s="."+s;}rr.Tokens.Add(s);}
    result.Add(rr);
   }return result;
  }
  sealed class Scanner {
   public readonly CatalogSnapshot Result=new CatalogSnapshot();
   readonly CancellationToken ct;int visited,emittedErrors;
   readonly Dictionary<string,bool> local=new Dictionary<string,bool>(CI);
   readonly Dictionary<string,List<DeskItem>> mapped=new Dictionary<string,List<DeskItem>>(CI);
   readonly Dictionary<string,DeskItem> all=new Dictionary<string,DeskItem>(CI);
   readonly HashSet<string> pins=new HashSet<string>(CI);
   readonly List<ZoneConfig> ordered=new List<ZoneConfig>();
   readonly Dictionary<string,ZoneConfig> zones=new Dictionary<string,ZoneConfig>(CI);
   public Scanner(CancellationToken ct){this.ct=ct;}
   void Error(string msg){if(emittedErrors<24){Result.Errors.Add(msg);emittedErrors++;}else if(emittedErrors==24){Result.Errors.Add("另有部分项目未列出。");emittedErrors++;}}
   bool Admit(){ct.ThrowIfCancellationRequested();if(visited>=MaxEntries){if(visited==MaxEntries){Result.Errors.Add("已达到本次扫描上限（"+MaxEntries+" 项），部分项目未列出。");visited++;}return false;}visited++;return true;}
   DeskItem Item(FileSystemInfo file){try{return Read(file);}catch(Exception e){if(!DiskException(e))throw;Error(file.FullName+"："+e.Message);return null;}}
   List<DeskItem> Children(string source,bool desktopRoot=false){
    var list=new List<DeskItem>();try{var path=LocalPath(source);List<DeskItem> previous;if(mapped.TryGetValue(path,out previous))return previous;mapped[path]=list;
     VerifyRoot(path,local,desktopRoot);var di=new DirectoryInfo(path);
     foreach(var f in di.EnumerateFileSystemInfos()){if(!Admit())break;var item=Item(f);if(item!=null)list.Add(item);else if(desktopRoot&&(f.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0)Error("桌面存在暂不支持的项目，保留原桌面图标。");}
    }catch(Exception e){if(!DiskException(e))throw;Error((source??"（未选择目录）")+"："+e.Message);}return list;
   }
   void Emit(DeskItem i,string z,string source){
    // Shared maps may refer to the same file; each row carries its own zone context.
    var row=new DeskItem{Path=i.Path,Name=i.Name,Kind=i.Kind,Extension=i.Extension,ZoneId=z,Source=source,IsDirectory=i.IsDirectory,IsPinned=source=="pin",ModifiedUtc=i.ModifiedUtc,Size=i.Size};
    Result.ByZone[z].Add(row);if(!all.ContainsKey(row.Path)){all.Add(row.Path,row);Result.All.Add(row);}
   }
   bool Pin(string value,ZoneConfig z){
    if(!Admit())return false;
    try{var path=LocalPath(value);if(pins.Contains(path))return true;VerifyRoot(path,local);
     var attr=File.GetAttributes(path);FileSystemInfo f=(attr&FileAttributes.Directory)!=0?(FileSystemInfo)new DirectoryInfo(path):new FileInfo(path);
     var item=Item(f);if(item!=null){pins.Add(path);Emit(item,z.Id,"pin");}
    }catch(Exception e){if(!DiskException(e))throw;Error("固定引用 "+(value??"")+"："+e.Message);}return true;
   }
   static int Compare(DeskItem a,DeskItem b,string sort){
    int c=0;if(CI.Equals(sort,"size"))c=b.Size.CompareTo(a.Size);else if(CI.Equals(sort,"modified"))c=b.ModifiedUtc.CompareTo(a.ModifiedUtc);
    else if(CI.Equals(sort,"type"))c=CI.Compare(a.Extension,b.Extension);if(c!=0)return c;
    c=StringComparer.CurrentCultureIgnoreCase.Compare(a.Name,b.Name);return c!=0?c:CI.Compare(a.Path,b.Path);
   }
   public void Run(DeskConfig cfg,IEnumerable<string> roots){
    ct.ThrowIfCancellationRequested();if(cfg==null)throw new ArgumentNullException("config");
    if(cfg.Zones!=null)foreach(var z in cfg.Zones){if(z==null||string.IsNullOrWhiteSpace(z.Id)||zones.ContainsKey(z.Id))continue;zones.Add(z.Id,z);ordered.Add(z);Result.ByZone[z.Id]=new List<DeskItem>();}
    var rules=Prepare(cfg,zones);var desktop=ordered.Where(z=>CI.Equals(z.Kind,"desktop")).ToList();
    var fallback=desktop.FirstOrDefault(z=>z.Title=="文件资料")??desktop.FirstOrDefault(z=>CI.Equals(z.Id,"other"))??desktop.FirstOrDefault(z=>CI.Equals(z.Id,"docs"))??desktop.FirstOrDefault();
    foreach(var z in ordered){ct.ThrowIfCancellationRequested();if(z.Pins!=null)foreach(var p in z.Pins)if(!Pin(p,z))break;}
    var seenDesktop=new HashSet<string>(CI);if(fallback!=null)foreach(var root in roots.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct(CI))foreach(var i in Children(root,true)){ct.ThrowIfCancellationRequested();if(pins.Contains(i.Path)||!seenDesktop.Add(i.Path))continue;string to=fallback.Id;foreach(var rule in rules){if(rule.Matches(i)){to=rule.Zone;break;}}Emit(i,to,"desktop");}
    foreach(var z in ordered){ct.ThrowIfCancellationRequested();if(!CI.Equals(z.Kind,"folder"))continue;
      foreach(var i in Children(z.FolderPath)){ct.ThrowIfCancellationRequested();if(!pins.Contains(i.Path))Emit(i,z.Id,"folder");}}
    foreach(var z in ordered){ct.ThrowIfCancellationRequested();Result.ByZone[z.Id].Sort((a,b)=>Compare(a,b,z.Sort));}
   }
  }
  internal static bool SafeDesktopRoot(string path){try{VerifyRoot(LocalPath(path),new Dictionary<string,bool>(CI),true);return Directory.Exists(path);}catch{return false;}}
  public static CatalogSnapshot Scan(DeskConfig config,IEnumerable<string> desktopRoots,CancellationToken ct){
   var w=Stopwatch.StartNew();var s=new Scanner(ct);s.Run(config,desktopRoots??new string[0]);w.Stop();s.Result.ScanMs=w.ElapsedMilliseconds;return s.Result;
  }
  public static CatalogSnapshot Scan(DeskConfig config,string desktopRoot,CancellationToken ct){
   return Scan(config,new[]{desktopRoot},ct);
  }
 }
}
