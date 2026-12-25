using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
namespace LiteDesk {
 class DefaultLayoutUi119 {
  [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr x);
  [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr x);
  static int n;
  static void A(bool x,string m){if(!x)throw new Exception(m);Console.WriteLine("PASS "+m);n++;}
  static T Get<T>(DeskApplication a,string name){return (T)typeof(DeskApplication).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(a);}
  static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(15);}}
  [STAThread]static int Main(string[] args){try{
   SetProcessDpiAwarenessContext(new IntPtr(-4));if(args.Length>1&&args[1]=="96")SetThreadDpiAwarenessContext(new IntPtr(-1));
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   var area=Screen.PrimaryScreen.WorkingArea;var dpi=Graphics.FromHwnd(IntPtr.Zero);Console.WriteLine("DPI "+dpi.DpiX+" area "+area);dpi.Dispose();
   using(var app=new DeskApplication(true,null)){try{
    Pump(1100);Get<DashboardForm>(app,"dashboard").Hide();var p=DesktopLayoutPreset.Current();A(p.Wide,"wide on connected display");
    var fences=Get<List<FenceForm>>(app,"fences");var apps=fences.Single(f=>f.Zone.Id=="apps");var files=fences.Single(f=>f.Zone.Id=="docs");
    var clock=Application.OpenForms.Cast<Form>().Single(f=>f.Name=="deskClock");var cal=Application.OpenForms.Cast<Form>().Single(f=>f.Name=="deskCalendar");var note=Application.OpenForms.Cast<Form>().Single(f=>f.Name=="deskNote");
    var forms=new Form[]{apps,cal,files,clock,note};
    A(forms.All(f=>f.Visible&&!f.TopMost&&!f.ShowInTaskbar),"five default desktop panels");
    foreach(var f in forms){Console.WriteLine(f.Text+" "+f.Bounds); A(area.Contains(f.Bounds),"inside "+f.Name);foreach(Control c in f.Controls){if(c.Visible)A(c.Left>=0&&c.Top>=0&&c.Right<=f.ClientSize.Width&&c.Bottom<=f.ClientSize.Height,"control "+c.Name+" fits");}}
    for(int i=0;i<forms.Length;i++)for(int j=i+1;j<forms.Length;j++)A(!forms[i].Bounds.IntersectsWith(forms[j].Bounds),"no overlap "+i+" "+j);
    A(apps.Left==cal.Left&&apps.Bottom<cal.Top,"left apps and todo");A(files.Top==apps.Top&&files.Bottom==cal.Bottom,"right file panel fills height");A(clock.Top==files.Top&&clock.Right<files.Left,"right upper clock");A(note.Top>clock.Bottom&&note.Top-clock.Bottom<files.Width/12&&Math.Abs(note.Left-clock.Left)<files.Width/20,"note directly under clock");
    A(Get<CatalogSnapshot>(app,"snapshot").ByZone["docs"].Any(x=>x.Kind=="picture"),"pictures in unified files");
    A(Get<DeskConfig>(app,"config").Theme=="crystal","ice crystal remains default");
    using(var bmp=new Bitmap(area.Width,area.Height)){using(var g=Graphics.FromImage(bmp)){g.Clear(Color.FromArgb(30,61,94));foreach(var f in forms){using(var panel=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(panel,new Rectangle(Point.Empty,panel.Size));g.DrawImageUnscaled(panel,f.Left-area.Left,f.Top-area.Top);}}}bmp.Save(Path.Combine(args[0],"layout-"+(args.Length>1?args[1]:"240")+".png"));}
    Pump(2000);var proc=Process.GetCurrentProcess();var cpu=proc.TotalProcessorTime;var watch=Stopwatch.StartNew();Pump(5000);proc.Refresh();Console.WriteLine("FULL_UI private_commit_mib="+(proc.PrivateMemorySize64/1048576d).ToString("F2")+" working_set_mib="+(proc.WorkingSet64/1048576d).ToString("F2")+" idle_cpu_pct="+((proc.TotalProcessorTime-cpu).TotalMilliseconds/watch.Elapsed.TotalMilliseconds*100/Environment.ProcessorCount).ToString("F3"));var edit=(TextBox)note.Controls.Find("noteText",true).Single();edit.Text="保留便签记录";var config=Get<DeskConfig>(app,"config");config.Zones[0].AppCategories.Add("我的分类");
    var tray=Get<NotifyIcon>(app,"tray");A(tray.Text.Contains("简境桌面 JingDesk 1.2.0"),"new tray brand");tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(x=>x.Text=="应用推荐桌面布局").PerformClick();Pump(150);
    A(config.Zones[0].AppCategories.Contains("我的分类"),"recommended layout preserves app category");
    A(((TextBox)Application.OpenForms.Cast<Form>().Single(f=>f.Name=="deskNote").Controls.Find("noteText",true).Single()).Text=="保留便签记录","recommended layout preserves note");
    A(!Application.OpenForms.Cast<Form>().Any(x=>x.Text.Contains("快捷工具")),"recommendation never opens toolbox");A(!tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(x=>x.Text.Contains("桌面工具")||x.Text.Contains("快捷工具")),"no tray toolbox");A(Get<DashboardForm>(app,"dashboard").Controls.Find("toolbox",true).Length==0,"no workbench toolbox");A(typeof(DeskApplication).Assembly.GetType("LiteDesk.ToolboxForm")==null&&typeof(DeskApplication).Assembly.GetType("LiteDesk.LocalTools")==null,"toolbox code removed");
   }finally{app.ExitThread();}}
   Console.WriteLine("PASS "+n+" UI checks");return 0;
  }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}}
 }
}