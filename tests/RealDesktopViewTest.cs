using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
namespace LiteDesk{
 class RealDesktopViewTest{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string c,string t);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string c,string t);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 static IntPtr DesktopList(){IntPtr p=FindWindow("Progman",null);IntPtr d=FindWindowEx(p,IntPtr.Zero,"SHELLDLL_DefView",null);if(d==IntPtr.Zero){IntPtr w=IntPtr.Zero;for(int i=0;i<128;i++){w=FindWindowEx(IntPtr.Zero,w,"WorkerW",null);if(w==IntPtr.Zero)break;d=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null);if(d!=IntPtr.Zero)break;}}return d==IntPtr.Zero?IntPtr.Zero:FindWindowEx(d,IntPtr.Zero,"SysListView32",null);}
 [STAThread]static void Main(){
 var v=new ShellDesktopIconView();IntPtr h=DesktopList();
 if(h==IntPtr.Zero){Console.WriteLine("SKIP desktop shell view unavailable in current session");return;}
 bool initial=v.Hidden(), original=IsWindowVisible(h);Console.WriteLine("Initial setting hidden={0}, live list visible={1}",initial,original);
 if(initial||!original){Console.WriteLine("SKIP initially hidden; preserve existing desktop state");return;}
 var root=Path.Combine(Path.GetTempPath(),"LiteDeskViewCheck-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var s=new DesktopIconSession(v,root);
 try{s.ApplyCollectedView(true,true);Thread.Sleep(400);Console.WriteLine("After hide setting={0}, live list visible={1}",v.Hidden(),IsWindowVisible(h));if(!v.Hidden()||IsWindowVisible(h))Environment.ExitCode=1;}
 finally{s.RestoreOwned();Thread.Sleep(400);Console.WriteLine("Restored setting={0}, live list visible={1}",v.Hidden(),IsWindowVisible(h));if(v.Hidden()!=initial||IsWindowVisible(h)!=original)Environment.ExitCode=2;}
 }
 }
}