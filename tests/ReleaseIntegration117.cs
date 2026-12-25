using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
namespace LiteDesk{
 class ReleaseIntegration117{
 static void Check(bool b,string m){if(!b)throw new Exception(m);Console.WriteLine("PASS "+m);}
 static T Get<T>(DeskApplication app,string n){return (T)typeof(DeskApplication).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(app);}
 [STAThread]static int Main(string[] a){try{
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 using(var app=new DeskApplication(true,null)){try{
 var sw=Stopwatch.StartNew();
 while(Get<CatalogSnapshot>(app,"snapshot").All.Count==0&&sw.ElapsedMilliseconds<10000){Application.DoEvents();Thread.Sleep(25);}
 Application.DoEvents();
 var config=Get<DeskConfig>(app,"config");var snap=Get<CatalogSnapshot>(app,"snapshot");
 Check(config.Zones.All(z=>z.Id!="pics"),"fresh profile has no separate picture zone");
 Check(config.Zones.Count==2&&config.Zones.Any(z=>z.Title=="文件资料"),"two default zones");
 Check(new[]{"picture","document","folder","archive","media"}.All(k=>snap.ByZone["docs"].Any(i=>i.Kind==k)),"all file types collected under files");
 Check(snap.ByZone["apps"].Count>0,"apps collected");
 var fences=Get<List<FenceForm>>(app,"fences");
 Check(fences.Single(f=>f.Zone.Id=="docs").Visible,"unified files visible");
 Check(fences.Single(f=>f.Zone.Id=="apps").Text.Contains("应用"),"application fence is present");
 var tray=Get<NotifyIcon>(app,"tray");
 Check(!tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(x=>x.Text.Contains("天气")),"weather still removed");
 tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(x=>x.Text=="日历与待办").PerformClick();Application.DoEvents();
 var cal=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x.Name=="deskCalendar");
 Check(cal!=null&&cal.Visible,"calendar and todo opens from tray");
 Check(Application.OpenForms.Cast<Form>().Any(x=>x.Name=="deskNote"&&x.Visible),"default note still visible");
 var apps=fences.Single(f=>f.Zone.Id=="apps"); var files=fences.Single(f=>f.Zone.Id=="docs"); using(var bmp=new Bitmap(files.Width,files.Height)){files.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(a[0],"文件资料.png"));}
 using(var bmp=new Bitmap(apps.Width,apps.Height)){apps.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(a[0],"应用分区.png"));}
 using(var bmp=new Bitmap(cal.Width,cal.Height)){cal.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(a[0],"日历待办.png"));}
 }finally{app.ExitThread();}}
 return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex.Message);return 1;}}
 }
}