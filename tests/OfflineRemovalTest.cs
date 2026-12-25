using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
namespace LiteDesk{
 class OfflineRemovalTest{
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 [STAThread]static int Main(string[] args){try{
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 using(var app=new DeskApplication(true,null)){try{
 var tray=(NotifyIcon)typeof(DeskApplication).GetField("tray",flags).GetValue(app);
 Check(!tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(x=>x.Text.Contains("天气")||x.Text.Contains("桌面工具")||x.Text.Contains("快捷工具")),"removed tray entry remains");
 Check(typeof(DeskApplication).Assembly.GetTypes().All(x=>!x.Name.StartsWith("Weather")&&!x.Name.Contains("Toolbox")&&x.Name!="LocalTools"),"removed runtime types remain");
 var n=Application.OpenForms.Cast<Form>().Single(x=>x.Name=="deskNote");Check(n.Visible,"default note missing");n.Close();
 tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(x=>x.Text=="桌面便签").PerformClick();Application.DoEvents();Check(Application.OpenForms.Cast<Form>().Any(x=>x.Name=="deskNote"&&x.Visible),"note entry failed");
 Console.WriteLine("PASS offline tray, no toolbox/weather, direct note routing");
 }finally{app.ExitThread();}}
 return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex.Message);return 1;}}
 }
}