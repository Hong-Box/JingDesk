using System;
using System.Collections.Generic;
using System.Drawing;
namespace LiteDesk {
 /// <summary>Shared native color system. Fixed, restrained opacity is only applied to desktop fences.</summary>
 internal sealed class DeskTheme {
  internal readonly string Key,Label;
  internal readonly bool IsDark;
  internal readonly Color Background,Surface,Soft,Ink,Muted,Edge,Accent,PrimaryInk;
  internal readonly double FenceOpacity;
  DeskTheme(string key,string label,bool dark,string background,string surface,string soft,string ink,string muted,string edge,string accent,double opacity=1) {
   Key=key;Label=label;IsDark=dark;Background=C(background);Surface=C(surface);Soft=C(soft);Ink=C(ink);Muted=C(muted);Edge=C(edge);Accent=C(accent);
   PrimaryInk=dark?C("#101B22"):Color.White;FenceOpacity=opacity;
  }
  static Color C(string h){return ColorTranslator.FromHtml(h);}
  internal static readonly DeskTheme[] All={
   new DeskTheme("dark","深海墨绿",true,"#151D24","#1E2A32","#25353D","#EDF5F2","#AEBCBA","#384950","#96DEBD"),
   new DeskTheme("light","晨雾浅色",false,"#F5F6F3","#FFFFFF","#E7F0EB","#1B3632","#4E6662","#CAD8D3","#186B59"),
   new DeskTheme("ocean","星海蓝",true,"#101A2B","#182942","#243B58","#EFF6FF","#B3C9E4","#354D6B","#91C8FF"),
   new DeskTheme("forest","松林绿玻璃",true,"#142922","#20382E","#304A3C","#F4FFF6","#C4D9CA","#658374","#B6EBC0",.90),
   new DeskTheme("sand","暖砂杏",false,"#F4ECE0","#FFFAF2","#F1E0C8","#3C3026","#705D4D","#CFBCA7","#85502A"),
   new DeskTheme("violet","暮紫",true,"#20182C","#30233F","#423359","#FAF1FF","#D1C0E4","#544466","#D3B5FA"),
   new DeskTheme("crystal","冰晶蓝玻璃",true,"#172530","#253B4A","#314C5D","#F4FAFF","#D1E4EF","#7AA4B8","#A4E7F2",.88),
   new DeskTheme("rose","柔粉玻璃",false,"#F6D9E3","#FDE8F0","#F1CCD9","#51313D","#72525C","#C78EA1","#934668",.91),
   new DeskTheme("smoke","烟灰玻璃",true,"#212327","#33363B","#44484E","#F5F7FA","#D4D9E0","#787E86","#AFC8E3",.87),
   new DeskTheme("crimson","赤红机甲",true,"#20191F","#34232C","#492D38","#FFF4F6","#E5C1C9","#935361","#FF9AAE",.94)
  };
  internal static DeskTheme Get(string key){foreach(var t in All)if(String.Equals(t.Key,key,StringComparison.Ordinal))return t;return All[0];}
 }
 public sealed class DeskConfig {
  public int Schema=1;
  public List<ZoneConfig> Zones=new List<ZoneConfig>();
  public List<RuleConfig> Rules=new List<RuleConfig>();
  public string Theme="crystal"; public int PanelOpacity=0;
  public bool AutoCollect=true, Watch=true, StartWithWindows=false, ShowZones=true, LockLayout=false, Hotkeys=true;
 }
 public sealed class ZoneConfig {
  public string Id="", Title="", Kind="desktop", FolderPath="", Accent="#5CCFC0", Sort="name", View="grid";
  public int X=80,Y=80,Width=350,Height=265;
  public bool Collapsed=false;
  public List<string> Pins=new List<string>();
  public List<string> AppCategories=new List<string>();
  public Dictionary<string,string> AppOverrides=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public Rectangle Bounds { get {return new Rectangle(X,Y,Width,Height);} set {X=value.X;Y=value.Y;Width=value.Width;Height=value.Height;} }
 }
 public sealed class RuleConfig {
  public string Name="", Kind="extension", Pattern="", ZoneId="";
  public bool Enabled=true;
 }
 public sealed class DeskItem {
  public string Path="", Name="", Kind="", Extension="", ZoneId="", Source="";
  public bool IsDirectory=false, IsPinned=false;
  public DateTime ModifiedUtc;
  public long Size;
 }
 public sealed class CatalogSnapshot {
  public List<DeskItem> All=new List<DeskItem>();
  public Dictionary<string,List<DeskItem>> ByZone=new Dictionary<string,List<DeskItem>>(StringComparer.OrdinalIgnoreCase);
  public List<string> Errors=new List<string>();
  public long ScanMs;
 }
}