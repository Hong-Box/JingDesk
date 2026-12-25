using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using LiteDesk;
class GreenWidgetTests {
 static int n;
 static void A(bool v,string m){if(!v)throw new Exception(m);n++;}
 static T C<T>(Form f,string key) where T:Control{return (T)f.Controls.Find(key,true).Single();}
 static Form F(string name){return Application.OpenForms.Cast<Form>().Single(f=>f.Name==name);}
 static void Pump(int ms=0){var until=DateTime.UtcNow.AddMilliseconds(ms);do{Application.DoEvents();Thread.Sleep(5);}while(DateTime.UtcNow<until);}
 [STAThread]static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string root=Path.Combine(args[0],"fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var process=System.Diagnostics.Process.GetCurrentProcess();process.Refresh();long baseline=process.PrivateMemorySize64;
  using(var w=new DeskWidgets(root,"crystal",false)){
   w.ShowSaved();A(!w.ClockVisible&&w.CalendarVisible,"fresh calendar visible, clock closed");
   w.ShowClock();var clock=F("deskClock");Pump();clock.Opacity=0;A(w.ClockVisible&&!clock.TopMost&&!clock.ShowInTaskbar,"clock tool window");
   w.ShowClock();A(Application.OpenForms.Cast<Form>().Count(f=>f.Name=="deskClock")==1,"single clock instance");var lbl=C<Label>(clock,"time");var original=lbl.Text;Pump(1200);A(lbl.Text!=original,"clock seconds advance");
   w.ShowCalendar();var cal=F("deskCalendar");Pump();cal.Opacity=0;A(w.CalendarVisible&&!cal.TopMost&&!cal.ShowInTaskbar,"calendar tool window");
   var date=C<Label>(cal,"selectedDate").Text;var month=C<Label>(cal,"month").Text;
   C<Button>(cal,"modeMonth").PerformClick();C<Button>(cal,"next").PerformClick();A(C<Label>(cal,"month").Text!=month,"next month");
   C<Button>(cal,"previous").PerformClick();A(C<Label>(cal,"month").Text==month,"previous month");
   C<Button>(cal,"modeDay").PerformClick();C<Button>(cal,"today").PerformClick();A(C<Label>(cal,"selectedDate").Text==date,"today");
   var entry=C<TextBox>(cal,"entry");var rows=C<ListBox>(cal,"todos");
   entry.Text="Review synthetic task";C<Button>(cal,"add").PerformClick();A(rows.Items.Count==1,"add");
   rows.SelectedIndex=0;entry.Text="Edited synthetic task";C<Button>(cal,"edit").PerformClick();A(rows.Items[0].ToString()=="Edited synthetic task","edit");
   C<Button>(cal,"complete").PerformClick();A(((WidgetsTodo)rows.Items[0]).Done,"complete");
   C<Button>(cal,"next").PerformClick();A(rows.Items.Count==0,"per-day isolation");
   C<Button>(cal,"today").PerformClick();A(rows.Items.Count==1&&((WidgetsTodo)rows.Items[0]).Done,"restore date check");
   var another=cal.Controls.OfType<Button>().First(b=>b.Name.StartsWith("day")&&b.Visible&&b.Tag is DateTime&&(DateTime)b.Tag!=DateTime.Today);another.PerformClick();A(rows.Items.Count==0,"direct day selection");C<Button>(cal,"today").PerformClick();A(rows.Items.Count==1,"today returns to tasks");var bg=cal.BackColor;w.ApplyTheme("forest");A(cal.BackColor!=bg,"live theme");
   A(!cal.Controls.Cast<Control>().Any(c=>c.Bottom>cal.ClientSize.Height||c.Right>cal.ClientSize.Width),"DPI layout fits");
   using(var g=Graphics.FromHwnd(IntPtr.Zero))Console.WriteLine("DPI "+g.DpiX+" calendar "+cal.Width+"x"+cal.Height+" clock "+clock.Width+"x"+clock.Height);
   process.Refresh();Console.WriteLine("Private commit delta after clock + calendar UI: "+((process.PrivateMemorySize64-baseline)/1048576.0).ToString("F1")+" MiB (includes UI test and CLR warm-up)");var cpu=process.TotalProcessorTime;Pump(1500);process.Refresh();Console.WriteLine("Idle CPU time across both widgets for 1500ms: "+(process.TotalProcessorTime-cpu).TotalMilliseconds+" ms");clock.Close();A(!w.ClockVisible,"user close");
  }
  A(File.Exists(Path.Combine(root,"widgets.json")),"store exists");
  using(var w=new DeskWidgets(root,"dark",false)){
   w.ShowSaved();A(!w.ClockVisible&&w.CalendarVisible,"visibility survives restart");
   var cal=F("deskCalendar");cal.Opacity=0;var rows=C<ListBox>(cal,"todos");A(rows.Items.Count==1&&((WidgetsTodo)rows.Items[0]).Done,"todo completion persists");
   rows.SelectedIndex=0;C<Button>(cal,"delete").PerformClick();A(rows.Items.Count==0,"delete");
   cal.Close();
  }
  using(var w=new DeskWidgets(root,"dark",false)){w.ShowSaved();A(!w.ClockVisible&&!w.CalendarVisible,"closed windows stay closed");}
  var before=File.ReadAllText(Path.Combine(root,"widgets.json"));
  using(var w=new DeskWidgets(root,"crystal",true)){w.ShowSaved();A(!w.ClockVisible&&w.CalendarVisible,"demo starts isolated");w.ShowClock();F("deskClock").Opacity=0;}
  A(File.ReadAllText(Path.Combine(root,"widgets.json"))==before,"demo never writes fixture");
  Console.WriteLine("PASS "+n+" widget UI checks");return 0;
 }
}