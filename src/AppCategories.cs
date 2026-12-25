using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace LiteDesk {
 // Application classification is virtual metadata only. Never dereference or launch shortcuts.
 internal static class AppCategories {
  internal const int MaxCustom=24, MaxOverrides=4096, MaxName=16;
  internal static readonly string[] Keys={"app:office","app:design","app:browser","app:tools","app:shopping","app:music","app:social","app:video","app:game","app:other"};
  internal static readonly string[] Names={"办公","设计","浏览器","工具","购物","音乐","社交","视频","游戏","其他"};
  // Deliberately conservative known product names, not file extension or executable inspection.
  static readonly string[][] Known={
   new[]{"word","excel","powerpoint","outlook","microsoft office","microsoft 365","wps","libreoffice","onenote","notion","obsidian","印象笔记","有道云笔记","腾讯文档","飞书文档"},
   new[]{"adobe photoshop","photoshop","adobe illustrator","illustrator","adobe after effects","after effects","adobe premiere","premiere pro","blender","figma","autocad","sketchup","coreldraw","剪映","达芬奇","美图秀秀"},
   new[]{"google chrome","chrome","microsoft edge","edge","mozilla firefox","firefox","火狐","brave","opera","vivaldi","safari","qq浏览器","360安全浏览器"},
   new[]{"visual studio code","visual studio","vscode","vs code","notepad++","notepad","7-zip","winrar","bandizip","powershell","windows terminal","terminal","everything","powertoys","github desktop","git","postman","putty","winscp","filezilla","cursor","codex","计算器","记事本","资源管理器","万能box","轻桌面","简境桌面","jingdesk","鲁大师","微信开发者工具","deepseek","chatgpt","豆包"},
   new[]{"淘宝","天猫","京东","拼多多","闲鱼","唯品会","amazon","ebay","aliexpress"},
   new[]{"qq音乐","网易云音乐","酷狗音乐","酷我音乐","汽水音乐","spotify","apple music","foobar2000","aimp","itunes"},
   new[]{"微信","wechat","qq","tim","飞书","钉钉","企业微信","telegram","discord","slack","microsoft teams","小红书","微博","whatsapp","skype"},
   new[]{"腾讯视频","爱奇艺","优酷","哔哩哔哩","bilibili","potplayer","vlc","mpv","netflix","抖音","youtube","电影和电视"},
   new[]{"steam","epic games","battle.net","暴雪战网","xbox","ubisoft connect","ea app","wegame","原神","英雄联盟"},
   new string[0]
  };
  internal static bool IsAppZone(ZoneConfig z){return z!=null&&String.Equals(z.Id,"apps",StringComparison.OrdinalIgnoreCase)&&z.Kind=="desktop";}
  internal static bool ValidName(string name){
   return !String.IsNullOrWhiteSpace(name)&&name==name.Trim()&&name.Length<=MaxName&&!name.Any(Char.IsControl)&&
    !String.Equals(name,"全部",StringComparison.OrdinalIgnoreCase)&&!String.Equals(name,"全部应用",StringComparison.OrdinalIgnoreCase)&&
    !String.Equals(name,"更多",StringComparison.OrdinalIgnoreCase)&&!String.Equals(name,"自动分类",StringComparison.OrdinalIgnoreCase)&&
    !Names.Any(x=>String.Equals(x,name,StringComparison.OrdinalIgnoreCase));
  }
  internal static bool IsKey(ZoneConfig z,string kind){
   if(Array.IndexOf(Keys,kind)>=0)return true;
   return kind!=null&&kind.StartsWith("custom:",StringComparison.Ordinal)&&z.AppCategories.Any(x=>String.Equals("custom:"+x,kind,StringComparison.OrdinalIgnoreCase));
  }
  internal static string Title(string kind){
   if(kind=="all")return "全部应用";
   int i=Array.IndexOf(Keys,kind);if(i>=0)return Names[i];
   return kind!=null&&kind.StartsWith("custom:",StringComparison.Ordinal)?kind.Substring(7):"其他";
  }
  internal static bool Add(ZoneConfig z,string name){
   name=(name??"").Trim();if(!IsAppZone(z)||!ValidName(name)||z.AppCategories.Count>=MaxCustom||z.AppCategories.Any(x=>String.Equals(x,name,StringComparison.OrdinalIgnoreCase)))return false;
   z.AppCategories.Add(name);return true;
  }
  internal static bool Remove(ZoneConfig z,string key){
   if(!IsAppZone(z)||key==null||!key.StartsWith("custom:",StringComparison.Ordinal))return false;
   if(z.AppCategories.RemoveAll(x=>String.Equals("custom:"+x,key,StringComparison.OrdinalIgnoreCase))==0)return false;
   foreach(string path in z.AppOverrides.Where(x=>String.Equals(x.Value,key,StringComparison.OrdinalIgnoreCase)).Select(x=>x.Key).ToArray())z.AppOverrides.Remove(path);
   return true;
  }
  internal static bool Assign(ZoneConfig z,string path,string key){
   if(!IsAppZone(z)||String.IsNullOrWhiteSpace(path)||path.Length>4096)return false;
   if(key==null)return z.AppOverrides.Remove(path);
   if(!IsKey(z,key))return false;
   if(z.AppOverrides.Count>=MaxOverrides&&!z.AppOverrides.ContainsKey(path))return false;
   string old;if(z.AppOverrides.TryGetValue(path,out old)&&String.Equals(old,key,StringComparison.OrdinalIgnoreCase))return false;
   z.AppOverrides[path]=key;return true;
  }
  static bool Match(string name,string key){
   if(name==key)return true;
   if(key.Any(x=>x>127)){return name.StartsWith(key,StringComparison.Ordinal);}
   // English words may be followed by version or edition separators; not arbitrary substrings.
   if(!name.StartsWith(key,StringComparison.Ordinal)||name.Length<=key.Length)return false;
   char c=name[key.Length];return Char.IsWhiteSpace(c)||Char.IsDigit(c)||c=='-'||c=='_'||c=='('||c=='['||c=='.';
  }
  internal static string Resolve(ZoneConfig z,DeskItem item){
   string assigned;if(item.Path!=null&&z.AppOverrides.TryGetValue(item.Path,out assigned)&&IsKey(z,assigned)){if(assigned.StartsWith("custom:",StringComparison.Ordinal))return "custom:"+z.AppCategories.First(x=>String.Equals("custom:"+x,assigned,StringComparison.OrdinalIgnoreCase));return assigned;}
   if(item.IsDirectory||item.Kind!="app")return "app:other";
   string name=(item.Name??"").Trim().ToLowerInvariant();
   // Remove only collected file suffix; shortcut destinations are not inspected.
   string ext=(item.Extension??"").ToLowerInvariant();if(ext.Length>0&&name.EndsWith(ext,StringComparison.Ordinal))name=name.Substring(0,name.Length-ext.Length).Trim();
   for(int i=0;i<Known.Length;i++)foreach(string term in Known[i])if(Match(name,term))return Keys[i];
   return "app:other";
  }
 }
}