using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace LiteDesk {
 // One shared, bounded, lazy icon queue. The paint path never opens files or calls the Shell.
 internal static class NativeIcons {
  const int Capacity=192, QueueLimit=96;
  sealed class Job { public string Key; public DeskItem Item; public int Size, Generation; }
  sealed class Entry { public Bitmap Image; public LinkedListNode<string> Order; }
  static readonly object Gate=new object();
  static readonly Dictionary<string,Entry> Cache=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
  static readonly LinkedList<string> Lru=new LinkedList<string>();
  static readonly Queue<Job> Jobs=new Queue<Job>();
  static readonly HashSet<string> Pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  static Thread worker;
  static int users,generation;
  internal static event Action Changed;
  internal static void Attach(){lock(Gate){users++;}}
  internal static void Detach(){lock(Gate){if(users>0&&--users==0){generation++;Jobs.Clear();Pending.Clear();foreach(var e in Cache.Values)if(e.Image!=null)e.Image.Dispose();Cache.Clear();Lru.Clear();Monitor.PulseAll(Gate);}}}
  static string Extension(DeskItem item){
   string ext=item.Extension??"";
   if(ext.Length>20 || !ext.StartsWith("."))return "";
   for(int i=1;i<ext.Length;i++) if(!char.IsLetterOrDigit(ext[i]))return "";
   return ext.ToLowerInvariant();
  }
  static bool HasOwnIcon(string ext){return ext==".exe"||ext==".ico"||ext==".lnk";}
  static string Key(DeskItem item,int size){
   if(item.IsDirectory)return "folder|"+size;
   string ext=Extension(item);
   if(HasOwnIcon(ext))return ext+"|"+item.Path+"|"+item.ModifiedUtc.Ticks+"|"+item.Size+"|"+size;
   return "type|"+ext+"|"+size;
  }
  internal static bool TryPaint(Graphics g,DeskItem item,Rectangle r){
   int size=Math.Max(12,Math.Min(128,r.Width));
   string key=Key(item,size);
   lock(Gate){
    Entry entry;
    if(Cache.TryGetValue(key,out entry)){
     Lru.Remove(entry.Order);Lru.AddLast(entry.Order);
     if(entry.Image==null)return false;
     g.DrawImage(entry.Image,r);return true;
    }
    if(users==0||Pending.Contains(key)||Jobs.Count>=QueueLimit)return false;
    Pending.Add(key);
    Jobs.Enqueue(new Job{Key=key,Item=new DeskItem{Path=item.Path,Extension=item.Extension,IsDirectory=item.IsDirectory},Size=size,Generation=generation});
    if(worker==null){worker=new Thread(Work){IsBackground=true,Name="LiteDesk icon cache"};worker.SetApartmentState(ApartmentState.STA);worker.Start();}
    Monitor.Pulse(Gate);
   }
   return false;
  }
  static void Work(){
   for(;;){
    Job job;
    lock(Gate){
     while(Jobs.Count==0){if(users==0){worker=null;return;}Monitor.Wait(Gate);}
     job=Jobs.Dequeue();
    }
    Bitmap b=null;try{b=Load(job.Item,job.Size);}catch{if(b!=null)b.Dispose();b=null;}
    Action changed=null;
    lock(Gate){
     if(job.Generation!=generation || users==0){if(b!=null)b.Dispose();continue;}
     Pending.Remove(job.Key);
     while(Cache.Count>=Capacity){string victim=Lru.First.Value;Entry old=Cache[victim];Lru.RemoveFirst();Cache.Remove(victim);if(old.Image!=null)old.Image.Dispose();}
     Cache[job.Key]=new Entry{Image=b,Order=Lru.AddLast(job.Key)};
     changed=Changed;
    }
    if(changed!=null)try{changed();}catch{}
   }
  }
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct ShellInfo {
   public IntPtr Icon;public int IconIndex;public uint Attributes;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string DisplayName;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string TypeName;
  }
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attrs,out ShellInfo info,uint size,uint flags);
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint ExtractIconEx(string file,int index,IntPtr[] large,IntPtr[] small,uint count);
  [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
  static Bitmap ConvertIcon(Icon icon,int size){
   using(var source=icon.ToBitmap()){
    var result=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
    using(var g=Graphics.FromImage(result)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(source,new Rectangle(0,0,size,size));}
    return result;
   }
  }
  static Bitmap FromHandle(IntPtr handle,int size){
   if(handle==IntPtr.Zero)return null;
   try{using(var i=Icon.FromHandle(handle))return ConvertIcon(i,size);}
   finally{DestroyIcon(handle);}
  }
  // Only absolute local paths on fixed disks, with no junction, symlink, cloud placeholder, ADS or UNC.
  // Check parents before leaf to avoid traversing mounted or network locations.
  static bool SafeLocalFile(string path){
   try{
    if(String.IsNullOrEmpty(path)||path.Length>259||path.Length<4||!char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0)return false;
    string full=Path.GetFullPath(path);
    if(!String.Equals(full,path,StringComparison.OrdinalIgnoreCase)||new DriveInfo(full.Substring(0,3)).DriveType!=DriveType.Fixed)return false;
    string[] parts=full.Substring(3).Split('\\');
    string cur=full.Substring(0,3);
    for(int i=0;i<parts.Length;i++){
     if(parts[i].Length==0||parts[i]=="."||parts[i]=="..")return false;
     cur=Path.Combine(cur,parts[i]);var a=File.GetAttributes(cur);
     if((a&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return false;
     if(i<parts.Length-1&&(a&FileAttributes.Directory)==0)return false;
     if(i==parts.Length-1&&(a&FileAttributes.Directory)!=0)return false;
    }
    return true;
   }catch{return false;}
  }
  static Bitmap LocalResource(string path,int index,int size){
   if(!SafeLocalFile(path))return null;
   string ext=Path.GetExtension(path).ToLowerInvariant();
   if(ext==".ico"){
    if(new FileInfo(path).Length>4*1024*1024)return null;
    using(var i=new Icon(path,new Size(size,size)))return ConvertIcon(i,size);
   }
   if(ext!=".exe" && ext!=".dll" && ext!=".cpl")return null;
   IntPtr[] handles=new IntPtr[1];
   try{
    if(ExtractIconEx(path,index,handles,null,1)==0)return null;
    IntPtr handle=handles[0];handles[0]=IntPtr.Zero;return FromHandle(handle,size);
   }finally{if(handles[0]!=IntPtr.Zero)DestroyIcon(handles[0]);}
  }
  static uint U32(byte[] b,int p){if(p<0||p>b.Length-4)throw new InvalidDataException();return BitConverter.ToUInt32(b,p);}
  static int U16(byte[] b,int p){if(p<0||p>b.Length-2)throw new InvalidDataException();return BitConverter.ToUInt16(b,p);}
  static string ZString(byte[] b,int p,int end,bool unicode){
   if(p<0||p>=end||end>b.Length)return null;
   int stop=p,step=unicode?2:1;
   while(stop+step<=end){if(b[stop]==0&&(!unicode||b[stop+1]==0))return (unicode?Encoding.Unicode:Encoding.Default).GetString(b,p,stop-p);stop+=step;}
   return null;
  }
  // Parse MS-SHLLINK binary fields directly. Never use IShellLink.Resolve or execute the target.
  static Bitmap ShortcutIcon(string path,int size){
   try{
    if(!SafeLocalFile(path))return null;
    byte[] b;using(var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
     if(stream.Length<76||stream.Length>256*1024)return null;
     b=new byte[(int)stream.Length];int pos=0;while(pos<b.Length){int got=stream.Read(b,pos,b.Length-pos);if(got==0)return null;pos+=got;}
    }
    if(U32(b,0)!=76)return null;var clsid=new byte[16];Array.Copy(b,4,clsid,0,16);if(new Guid(clsid)!=new Guid("00021401-0000-0000-C000-000000000046"))return null;
    uint flags=U32(b,20);int index=unchecked((int)U32(b,56)),p=76;
    if((flags&1)!=0)p=checked(p+2+U16(b,p));
    string local=null,suffix=null,icon=null;
    if((flags&2)!=0){
     int length=checked((int)U32(b,p)),end=checked(p+length),header=checked((int)U32(b,p+4));
     if(length<28||header<28||header>length||end>b.Length)return null;
     uint locFlags=U32(b,p+8);
     if((locFlags&3)==1){
      uint offset=header>=36?U32(b,p+28):0;
      bool unicode=offset>=header&&offset<length;
      if(!unicode)offset=U32(b,p+16);
      if(offset>=header&&offset<length)local=ZString(b,p+(int)offset,end,unicode);
      uint suffixOffset=header>=36?U32(b,p+32):0;bool unicodeSuffix=suffixOffset>=header&&suffixOffset<length;
      if(!unicodeSuffix)suffixOffset=U32(b,p+24);if(suffixOffset>=header&&suffixOffset<length)suffix=ZString(b,p+(int)suffixOffset,end,unicodeSuffix);
     }
     p=end;
    }
    for(uint flag=4;flag<=64;flag*=2)if((flags&flag)!=0){
     int count=U16(b,p);p+=2;bool unicode=(flags&128)!=0;int len=count*(unicode?2:1);
     if(p>b.Length-len)return null;
     if(flag==64)icon=(unicode?Encoding.Unicode:Encoding.Default).GetString(b,p,len);
     p+=len;
    }
    Bitmap result=null;
    if(icon!=null)try{result=LocalResource(Environment.ExpandEnvironmentVariables(icon),index,size);}catch{}
    if(result==null && local!=null)try{result=LocalResource(local,0,size);if(result==null&&!String.IsNullOrEmpty(suffix)&&!Path.IsPathRooted(suffix))result=LocalResource(Path.Combine(local,suffix),0,size);}catch{}
    return result;
   }catch{return null;}
  }
  static Bitmap Load(DeskItem item,int size){
   string ext=Extension(item);
   if(!item.IsDirectory)try{
    Bitmap b=ext==".lnk"?ShortcutIcon(item.Path,size):HasOwnIcon(ext)?LocalResource(item.Path,0,size):null;
    if(b!=null)return b;
   }catch{}
   ShellInfo info;
   // No real path passed to the Shell: use file attributes and synthetic name only.
   IntPtr result=SHGetFileInfo(item.IsDirectory?"folder":"file"+ext,item.IsDirectory?0x10u:0x80u,out info,(uint)Marshal.SizeOf(typeof(ShellInfo)),0x100u|0x10u|(size<=16?1u:0u));
   return result!=IntPtr.Zero?FromHandle(info.Icon,size):null;
  }
 }
}