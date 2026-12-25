using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace LiteDesk{
 class TrayPanelTest{
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [STAThread]static void Main(string[] a){
 SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 using(var app=new DeskApplication(true,null)){try{
 var tray=(NotifyIcon)typeof(DeskApplication).GetField("tray",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(app);
 foreach(var name in new[]{"桌面便签","桌面时钟","日历与待办"}){
 string id=name=="桌面便签"?"deskNote":name=="桌面时钟"?"deskClock":"deskCalendar";
 var old=Application.OpenForms.Cast<Form>().Single(existing=>existing.Name==id);old.Close();
 var menu=tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Single(i=>i.Text==name);menu.PerformClick();Application.DoEvents();menu.PerformClick();Application.DoEvents();
 var f=Application.OpenForms.Cast<Form>().Single(x=>x.Name==id);if(!f.Visible)throw new Exception(name);
 }Console.WriteLine("PASS all three direct tray widget routes and reuse");
 }finally{app.ExitThread();}}
 }
 }
}