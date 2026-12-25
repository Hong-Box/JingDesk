using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace LiteDesk {
 // View-only Shell setting; no Explorer injection, no file attributes or file operations.
 internal interface IDesktopIconView { bool Hidden(); void SetHidden(bool hidden); }
 internal sealed class ShellDesktopIconView : IDesktopIconView {
  // Microsoft SHELLSTATEW: first packed DWORD flags; fHideIcons is bit 12.
  // SSF_HIDEICONS mask limits the operation to the desktop icon-display preference.
  [StructLayout(LayoutKind.Sequential)] struct ShellState {
   public uint Flags,Win95Unused,UWin95Unused;public int ParamSort,SortDirection;
   public uint Version,NotUsed,Flags2;
  }
  const uint SSF_HIDEICONS=0x00004000,HideBit=1u<<12;
  [DllImport("shell32.dll",EntryPoint="SHGetSetSettings")]static extern void GetSet(ref ShellState state,uint mask,[MarshalAs(UnmanagedType.Bool)]bool set);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string c,string t);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string c,string t);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int command);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  static bool ExplorerWindow(IntPtr h){
   if(h==IntPtr.Zero)return false;uint pid;GetWindowThreadProcessId(h,out pid);if(pid==0)return false;
   try{using(var p=System.Diagnostics.Process.GetProcessById((int)pid))return String.Equals(p.ProcessName,"explorer",StringComparison.OrdinalIgnoreCase);}catch{return false;}
  }
  static IntPtr ListUnder(IntPtr host){
   if(!ExplorerWindow(host))return IntPtr.Zero;
   var view=FindWindowEx(host,IntPtr.Zero,"SHELLDLL_DefView",null);
   if(!ExplorerWindow(view))return IntPtr.Zero;
   var list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
   return ExplorerWindow(list)?list:IntPtr.Zero;
  }
  internal static IntPtr DesktopList(){
   var list=ListUnder(FindWindow("Progman",null));if(list!=IntPtr.Zero)return list;
   IntPtr w=IntPtr.Zero;for(int i=0;i<128;i++){w=FindWindowEx(IntPtr.Zero,w,"WorkerW",null);if(w==IntPtr.Zero)break;list=ListUnder(w);if(list!=IntPtr.Zero)return list;}
   return IntPtr.Zero;
  }
  static bool ReadSetting(){var s=new ShellState();GetSet(ref s,SSF_HIDEICONS,false);return (s.Flags&HideBit)!=0;}
  static void WriteSetting(bool hidden){var s=new ShellState();GetSet(ref s,SSF_HIDEICONS,false);s.Flags=hidden?s.Flags|HideBit:s.Flags&~HideBit;GetSet(ref s,SSF_HIDEICONS,true);}
  public bool Hidden(){var h=DesktopList();return h==IntPtr.Zero?ReadSetting():!IsWindowVisible(h);}
  static void ApplyLive(IntPtr h,bool hide){
   if(h==IntPtr.Zero||!ExplorerWindow(h))throw new IOException("未找到当前 Windows 桌面图标视图。");
   if(IsWindowVisible(h)==hide){
    // SHGetSetSettings may persist the setting without updating the running desktop list.
    // Only the verified Explorer desktop list itself is shown/hidden; never move files or restart Explorer.
    ShowWindowAsync(h,hide?0:5);
    for(int i=0;i<25&&IsWindowVisible(h)==hide;i++)System.Threading.Thread.Sleep(20);
   }
   if(IsWindowVisible(h)==hide)throw new IOException("Windows 未确认桌面图标实际显示状态。");
  }
  public void SetHidden(bool hidden){
   var h=DesktopList();if(h==IntPtr.Zero)throw new IOException("当前会话没有可操作的 Windows 桌面。");
   bool oldSetting=ReadSetting(),oldHidden=!IsWindowVisible(h);
   try{WriteSetting(hidden);if(ReadSetting()!=hidden)throw new IOException("Windows 未确认桌面设置。");ApplyLive(h,hidden);}
   catch{try{WriteSetting(oldSetting);ApplyLive(h,oldHidden);}catch{}throw;}
  }
 }
 internal sealed class DesktopIconSession {
  readonly IDesktopIconView view;readonly string marker;bool owns;
  const string Token="LiteDeskDesktopVisibility-v1";
  internal DesktopIconSession(IDesktopIconView view,string root){this.view=view;marker=Path.Combine(root,"desktop-view-recovery.txt");}
  internal bool Pending {get{try{return File.Exists(marker)&&new FileInfo(marker).Length<128&&(File.GetAttributes(marker)&FileAttributes.ReparsePoint)==0&&File.ReadAllText(marker)==Token;}catch{return false;}}}
  void Mark(){if(Pending)return;if(File.Exists(marker))throw new IOException("桌面恢复标记被其他文件占用，未改变显示。");using(var f=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var bytes=Encoding.UTF8.GetBytes(Token);f.Write(bytes,0,bytes.Length);f.Flush(true);}}
  void DeleteMarker(){if(Pending)File.Delete(marker);}
  internal bool Hidden(){return view.Hidden();}
  internal bool Toggle(){
   bool hidden=view.Hidden();
   if(hidden){view.SetHidden(false);owns=false;DeleteMarker();return false;}
   Mark(); // Before changing, so a crash leaves a clear recovery marker.
   try{view.SetHidden(true);owns=true;return true;}catch{try{if(!view.Hidden())DeleteMarker();}catch{}throw;}
  }
  internal void ApplyCollectedView(bool enabled,bool complete){if(!enabled||!complete){RestoreOwned();return;}if(Pending&&view.Hidden()){owns=true;return;}if(!view.Hidden()){Toggle();}}
  internal void RestoreOwned(){if(!owns)return; if(view.Hidden())view.SetHidden(false);owns=false;DeleteMarker();}
 }
}