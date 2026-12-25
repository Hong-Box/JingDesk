using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace LiteDesk
{
 // All persistence is metadata. Referenced files and folders are never opened by this class.
 public static class DeskDefaults
 {
  public static DeskConfig Create(Rectangle workArea)
  {
   if(workArea.Width<1 || workArea.Height<1) workArea=new Rectangle(0,0,1280,720);
   DeskConfig c=new DeskConfig();
   string[] ids={"apps","docs"};
   string[] titles={"全部应用","文件资料"};
   string[] accents={"#68CCBC","#79A9EA"};
   int cols=workArea.Width>=474 ? 2 : 1;
   int rows=(ids.Length+cols-1)/cols;
   int gutter=workArea.Width<650 || workArea.Height<600 ? 6 : 12;
   int margin=Math.Min(22,Math.Max(2,Math.Min(workArea.Width,workArea.Height)/45));
   if(rows*130+2*margin+(rows-1)*gutter>workArea.Height && workArea.Height>=rows*130+rows+3){margin=2;gutter=1;}
   int w=Math.Max(1,Math.Min(430,(workArea.Width-margin*2-(cols-1)*gutter)/cols));
   int h=Math.Max(1,Math.Min(300,(workArea.Height-margin*2-(rows-1)*gutter)/rows));
   int left=workArea.Left+Math.Max(0,workArea.Width-margin-cols*w-(cols-1)*gutter);
   for(int i=0;i<ids.Length;i++)
    c.Zones.Add(new ZoneConfig {Id=ids[i],Title=titles[i],Accent=accents[i],X=cols==2?(i==0?workArea.Left+margin:workArea.Right-margin-w):left,Y=workArea.Top+margin+(i/cols)*(h+gutter),Width=w,Height=h});
   var layout=DesktopLayoutPreset.Create(workArea,1);
   if(layout.Wide){c.Zones[0].Bounds=layout.Apps;c.Zones[1].Bounds=layout.Files;}
   string[] kinds={"app","document","picture","folder","archive","media"};
   string[] names={"应用与快捷方式","文档与表格","图片与照片","文件夹","压缩包","影音文件"};
   int[] map={0,1,1,1,1,1};
   for(int i=0;i<kinds.Length;i++) c.Rules.Add(new RuleConfig{Name=names[i],Kind="kind",Pattern=kinds[i],ZoneId=ids[map[i]]});
   return c;
  }
 }

 public sealed class ConfigStore
 {
  private const int MaxBytes=2*1024*1024, MaxZones=64, MaxRules=512, MaxPins=8192;
  private readonly string root, primary, previous;
  private static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
  public string LastWarning {get; private set;}
  public ConfigStore(string root)
  {
   this.root=NormalizePath(root);
   primary=Path.Combine(this.root,"config.json");
   previous=Path.Combine(this.root,"config.prev.json");
   LastWarning="";
  }

  public DeskConfig Load(Rectangle workArea)
  {
   LastWarning=""; bool degraded=false;
   try{CheckNormalPath(root);}catch(Exception e){if(!Recoverable(e))throw;LastWarning="配置目录不可用，本次使用初始布局。";return DeskDefaults.Create(workArea);}
   if(File.Exists(primary))
   {
    try{return ReadConfig(primary);}catch(Exception e){if(!Recoverable(e))throw; degraded=true;}
   }
   if(File.Exists(previous))
   {
    try{DeskConfig c=ReadConfig(previous); LastWarning="当前布局不可用，已读取上一次有效的布局。"; return c;}
    catch(Exception e){if(!Recoverable(e))throw; degraded=true;}
   }
   if(degraded) LastWarning="当前布局及其备份不可用，本次使用初始布局；未改写原配置。";
   return DeskDefaults.Create(workArea);
  }

  public void Save(DeskConfig config)
  {
   byte[] bytes=Encode(config,false);
   CheckNormalPath(root);
   Directory.CreateDirectory(root);
   CheckNormalPath(primary); CheckNormalPath(previous);
   bool rotate=false;
   if(File.Exists(primary))
   {
    try{ReadConfig(primary);rotate=true;}
    catch(Exception e){if(!Recoverable(e))throw;}
   }
   string backup=rotate?previous:(File.Exists(primary)?Path.Combine(root,"config.recovered-"+Guid.NewGuid().ToString("N")+".json"):null);
   AtomicWrite(primary,bytes,backup);
  }

  // A layout export never enables Windows startup on another machine.
  public void Backup(string destination,DeskConfig config)
  {
   string file=NormalizePath(destination); CheckTransferPath(file); CheckNormalPath(file);
   if(!Directory.Exists(Path.GetDirectoryName(file))) throw new DirectoryNotFoundException("备份目标目录不存在。");
   // Don't turn an unrelated user file into a layout when a caller supplies a mistaken path.
   if(File.Exists(file)) ReadConfig(file);
   AtomicWrite(file,Encode(config,true),null);
  }
  public DeskConfig Restore(string source,Rectangle workArea)
  {
   string file=NormalizePath(source); CheckNormalPath(file);
   DeskConfig imported=ReadConfig(file); 
   // Autostart is an explicit local choice, never imported from external JSON.
   var local=Load(workArea);imported.StartWithWindows=local.StartWithWindows;imported.AutoCollect=local.AutoCollect;
   Save(imported); LastWarning=""; return imported;
  }
  private void CheckTransferPath(string file)
  {
   if(String.Equals(file,primary,StringComparison.OrdinalIgnoreCase) || String.Equals(file,previous,StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("请选择独立的布局备份文件，而不是程序正在使用的配置。");
   if(!String.Equals(Path.GetExtension(file),".json",StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("布局备份文件扩展名必须是 .json。");
  }

  private static void AtomicWrite(string target,byte[] bytes,string prev)
  {
   string temp=Path.Combine(Path.GetDirectoryName(target),".litedesk-"+Guid.NewGuid().ToString("N")+".tmp");
   try{
    using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,8192,FileOptions.WriteThrough)){fs.Write(bytes,0,bytes.Length);fs.Flush(true);}
    if(File.Exists(target)) File.Replace(temp,target,prev,true); else File.Move(temp,target);
   }finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
  }
  private static bool Recoverable(Exception e)
  {
   return e is IOException || e is ArgumentException || e is UnauthorizedAccessException || e is InvalidOperationException || e is InvalidDataException;
  }
  private static void CheckNormalPath(string path)
  {
   // Only metadata files themselves and their parents are examined. Avoid writing through a junction or symbolic link.
   string drive=Path.GetPathRoot(path);
   if(new DriveInfo(drive).DriveType==DriveType.Network)throw new UnauthorizedAccessException("配置只支持本地磁盘路径。");
   var chain=new Stack<string>();for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))chain.Push(p);
   while(chain.Count>0){string p=chain.Pop();
    try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException("配置路径不能经过链接或重解析点。");}
    catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
   }
  }
  private static string NormalizePath(string value)
  {
   if(String.IsNullOrWhiteSpace(value) || value.Length>4096) throw new ArgumentException("路径为空或过长。");
   string s=value.Replace('/','\\');
   if(s.Length<3 || !((s[0]>='A'&&s[0]<='Z')||(s[0]>='a'&&s[0]<='z')) || s[1]!=':' || s[2]!='\\')
    throw new ArgumentException("需要本地磁盘的绝对路径。");
   for(int i=2;i<s.Length;i++){char k=s[i];if(k<' ' || ":*?\"<>|".IndexOf(k)>=0)throw new ArgumentException("路径含非法字符。");}
   foreach(string part in s.Substring(3).Split('\\')){
    if(part.Length==0)continue;
    if(part=="." || part==".." || part.EndsWith(".",StringComparison.Ordinal) || part.EndsWith(" ",StringComparison.Ordinal)) throw new ArgumentException("路径不能包含相对段或含糊尾缀。");
    string stem=part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
    if(stem=="CON"||stem=="PRN"||stem=="AUX"||stem=="NUL"||stem=="CONIN$"||stem=="CONOUT$"||
       (stem.Length==4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && "123456789¹²³".IndexOf(stem[3])>=0))
     throw new ArgumentException("保留设备名称不能用作文件路径。");
   }
   return Path.GetFullPath(s);
  }
  private static DeskConfig ReadConfig(string filename)
  {
   CheckNormalPath(filename);
   byte[] bytes;
   using(var fs=new FileStream(filename,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
    long size=fs.Length; if(size<2||size>MaxBytes) throw Bad("布局文件大小异常。");
    bytes=new byte[(int)size];int off=0;
    while(off<bytes.Length){int read=fs.Read(bytes,off,bytes.Length-off);if(read<=0)throw new EndOfStreamException();off+=read;}
   }
   try{
    int bom=bytes.Length>=3&&bytes[0]==0xef&&bytes[1]==0xbb&&bytes[2]==0xbf ? 3 : 0;
    var raw=Json().DeserializeObject(Utf8.GetString(bytes,bom,bytes.Length-bom));return Parse(raw);
   }catch(InvalidDataException){throw;}catch(Exception e){if(!Recoverable(e))throw;throw new InvalidDataException("布局文件格式无效。",e);}
  }
  private static InvalidDataException Bad(string s){return new InvalidDataException(s);}
  private static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=12};}
  private static void Check(bool pass,string message){if(!pass)throw Bad(message);}
  private static string StrOk(string v,int length,bool empty,string what)
  {
   Check(v!=null && v.Length<=length && (empty || !String.IsNullOrWhiteSpace(v)),what+"无效。");
   for(int i=0;i<v.Length;i++)Check(!Char.IsControl(v[i]),what+"含控制字符。");
   return v;
  }
  private static void Option(string s,string allowed,string what)
  {
   Check(s!=null && s.IndexOf('|')<0 && ("|"+allowed+"|").IndexOf("|"+s+"|",StringComparison.Ordinal)>=0,what+"不受支持。");
  }
  private static bool HexColor(string s)
  {
   if(s==null||s.Length!=7||s[0]!='#')return false;
   for(int i=1;i<7;i++)if(!Uri.IsHexDigit(s[i]))return false;return true;
  }
  private static void Validate(DeskConfig c)
  {
   Check(c!=null && c.Schema==1,"布局版本不受支持");
   Check(c.Zones!=null&&c.Zones.Count>0&&c.Zones.Count<=MaxZones,"分区数量不正确");
   Check(c.Rules!=null&&c.Rules.Count<=MaxRules,"规则过多"); Option(c.Theme,"light|dark|ocean|forest|sand|violet|crystal|rose|smoke|crimson","主题");Check(c.PanelOpacity==0||(c.PanelOpacity>=60&&c.PanelOpacity<=100),"分区透明度无效");
   var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);int pins=0,assignments=0;long rawChars=0;
   foreach(var z in c.Zones){
    Check(z!=null,"分区无效");StrOk(z.Id,128,false,"分区标识");Check(ids.Add(z.Id),"分区标识重复");
    StrOk(z.Title,180,false,"分区名称");Option(z.Kind,"desktop|folder|custom","分区类型");
    Option(z.Sort,"name|type|modified|size","排序");Option(z.View,"grid|list","视图");Check(HexColor(z.Accent),"强调色不正确");
    Check(z.X>=-131072&&z.X<=131072&&z.Y>=-131072&&z.Y<=131072&&z.Width>=1&&z.Width<=16384&&z.Height>=1&&z.Height<=16384,"分区位置或大小不合理");
    if(z.Kind=="folder" || !String.IsNullOrEmpty(z.FolderPath))NormalizePath(z.FolderPath);
    Check(z.Pins!=null,"固定项无效"); pins+=z.Pins.Count;Check(pins<=MaxPins,"固定项目过多");
    foreach(string pin in z.Pins){NormalizePath(pin);rawChars+=pin.Length;Check(rawChars<=MaxBytes,"固定项总长度过大");}
    Check(z.AppCategories!=null&&z.AppCategories.Count<=AppCategories.MaxCustom,"应用分类数量无效");
    Check(z.AppOverrides!=null&&z.AppOverrides.Count<=AppCategories.MaxOverrides,"应用分类分配过多");
    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(string name in z.AppCategories)Check(AppCategories.ValidName(name)&&names.Add(name),"应用分类名称无效或重复");
    assignments+=z.AppOverrides.Count;Check(assignments<=AppCategories.MaxOverrides,"应用分类分配过多");
    foreach(var entry in z.AppOverrides){NormalizePath(entry.Key);rawChars+=entry.Key.Length;Check(rawChars<=MaxBytes,"元数据路径总长度过大");Check(AppCategories.IsKey(z,entry.Value),"应用分类分配无效");}
   }
   foreach(var r in c.Rules){
    Check(r!=null,"规则无效");StrOk(r.Name,180,false,"规则名称");StrOk(r.Pattern,2048,false,"规则模式");
    Option(r.Kind,"kind|extension|keyword","匹配方式");Check(r.ZoneId!=null&&ids.Contains(r.ZoneId),"规则指向不存在的分区");
   }
  }
  private static Dictionary<string,object> Body(params object[] pairs)
  {
   var x=new Dictionary<string,object>(StringComparer.Ordinal);for(int i=0;i<pairs.Length;i+=2)x.Add((string)pairs[i],pairs[i+1]);return x;
  }
  private static byte[] Encode(DeskConfig c,bool export)
  {
   Validate(c);
   var zones=new List<object>();
   foreach(var z in c.Zones)
    zones.Add(Body("Id",z.Id,"Title",z.Title,"Kind",z.Kind,"FolderPath",z.FolderPath??"","Accent",z.Accent,"Sort",z.Sort,"View",z.View,"X",z.X,"Y",z.Y,"Width",z.Width,"Height",z.Height,"Collapsed",z.Collapsed,"Pins",z.Pins,"AppCategories",z.AppCategories,"AppOverrides",z.AppOverrides));
   var rules=new List<object>();foreach(var r in c.Rules)rules.Add(Body("Name",r.Name,"Kind",r.Kind,"Pattern",r.Pattern,"ZoneId",r.ZoneId,"Enabled",r.Enabled));
   string json=Json().Serialize(Body("Schema",1,"Theme",c.Theme,"PanelOpacity",c.PanelOpacity,"AutoCollect",!export&&c.AutoCollect,"Watch",c.Watch,"StartWithWindows",!export&&c.StartWithWindows,"ShowZones",c.ShowZones,"LockLayout",c.LockLayout,"Hotkeys",c.Hotkeys,"Zones",zones,"Rules",rules));
   int length=Utf8.GetByteCount(json);Check(length<=MaxBytes,"布局文件过大");return Utf8.GetBytes(json);
  }
  private static IDictionary<string,object> Obj(object o){var d=o as IDictionary<string,object>;if(d==null)throw Bad("预期布局对象。");return d;}
  private static T V<T>(IDictionary<string,object> d,string k,T fallback){
   object v;if(!d.TryGetValue(k,out v))return fallback; if(!(v is T))throw Bad(k+" 类型不正确。");return (T)v;
  }
  private static object[] Arr(IDictionary<string,object> d,string k,int max,bool mandatory){
   object v;if(!d.TryGetValue(k,out v)){if(mandatory)throw Bad("布局缺少 "+k);return new object[0];}
   var a=v as object[];Check(a!=null&&a.Length<=max,k+" 数组无效。");return a;
  }
  private static DeskConfig Parse(object raw)
  {
   var d=Obj(raw);DeskConfig c=new DeskConfig();c.Schema=V(d,"Schema",-1);Check(c.Schema==1,"未知的布局版本");
   c.Theme=V(d,"Theme",c.Theme);c.PanelOpacity=V(d,"PanelOpacity",0);Check(c.PanelOpacity==0||(c.PanelOpacity>=60&&c.PanelOpacity<=100),"分区透明度无效");c.AutoCollect=V(d,"AutoCollect",true);c.Watch=V(d,"Watch",c.Watch);c.StartWithWindows=V(d,"StartWithWindows",false);c.ShowZones=V(d,"ShowZones",true);c.LockLayout=V(d,"LockLayout",false);c.Hotkeys=V(d,"Hotkeys",true);
   int pins=0;
   foreach(object item in Arr(d,"Zones",MaxZones,true)){
    var v=Obj(item);var z=new ZoneConfig();z.Id=V(v,"Id","");z.Title=V(v,"Title","");z.Kind=V(v,"Kind",z.Kind);
    z.FolderPath=V(v,"FolderPath","");z.Accent=V(v,"Accent",z.Accent);z.View=V(v,"View",z.View);z.Sort=V(v,"Sort",z.Sort);
    z.X=V(v,"X",z.X);z.Y=V(v,"Y",z.Y);z.Width=V(v,"Width",z.Width);z.Height=V(v,"Height",z.Height);z.Collapsed=V(v,"Collapsed",false);
    object[] a=Arr(v,"Pins",MaxPins,false);pins+=a.Length;Check(pins<=MaxPins,"固定项目过多");
    foreach(object p in a){string path=p as string;Check(path!=null,"固定项必须是路径");z.Pins.Add(path);}
    foreach(object entry in Arr(v,"AppCategories",AppCategories.MaxCustom,false)){string name=entry as string;Check(name!=null,"应用分类必须是名称");z.AppCategories.Add(name);}
    object assignments;if(v.TryGetValue("AppOverrides",out assignments)){var map=Obj(assignments);Check(map.Count<=AppCategories.MaxOverrides,"应用分类分配过多");foreach(var entry in map){var key=entry.Value as string;Check(key!=null&&!z.AppOverrides.ContainsKey(entry.Key),"应用类别分配无效");z.AppOverrides.Add(entry.Key,key);}}
    c.Zones.Add(z);
   }
   foreach(object item in Arr(d,"Rules",MaxRules,false)){
    var v=Obj(item);c.Rules.Add(new RuleConfig{Name=V(v,"Name",""),Kind=V(v,"Kind","extension"),Pattern=V(v,"Pattern",""),ZoneId=V(v,"ZoneId",""),Enabled=V(v,"Enabled",true)});
   }
   Validate(c);MigrateDefaults(c);Validate(c);return c;
  }
  private static bool StandardFileZone(ZoneConfig z){
   if(z==null||z.Kind!="desktop"||z.AppCategories.Count!=0||z.AppOverrides.Count!=0||!String.IsNullOrEmpty(z.FolderPath))return false;
   switch(z.Id.ToLowerInvariant()){
    case "docs":return z.Title=="文档资料"||z.Title=="文件资料";
    case "pics":return z.Title=="图片素材"||z.Title=="文件资料";
    case "folders":return z.Title=="文件夹"||z.Title=="文件资料";
    case "other":return z.Title=="其他项目"||z.Title=="文件资料";
    default:return false;
   }
  }
  private static void MigrateDefaults(DeskConfig c){
   var apps=c.Zones.Find(z=>String.Equals(z.Id,"apps",StringComparison.OrdinalIgnoreCase)&&z.Kind=="desktop");
   if(apps!=null&&apps.Title=="应用捷径")apps.Title="全部应用";
   var groups=c.Zones.FindAll(StandardFileZone);
   if(groups.Count==0)return;
   var target=groups.Find(z=>String.Equals(z.Id,"docs",StringComparison.OrdinalIgnoreCase))??groups.Find(z=>z.Title=="文件资料")??groups[0];
   bool merged=groups.Count>1||target.Title!="文件资料";
   target.Title="文件资料";if(merged)target.Collapsed=false;
   var paths=new HashSet<string>(target.Pins,StringComparer.OrdinalIgnoreCase);
   foreach(var group in groups){
    if(Object.ReferenceEquals(group,target))continue;
    foreach(var pin in group.Pins)if(paths.Add(pin))target.Pins.Add(pin);
    foreach(var rule in c.Rules)if(String.Equals(rule.ZoneId,group.Id,StringComparison.OrdinalIgnoreCase))rule.ZoneId=target.Id;
    c.Zones.Remove(group);
   }
  }
 }
}