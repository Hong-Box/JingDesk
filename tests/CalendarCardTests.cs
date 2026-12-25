using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using LiteDesk;
class CalendarCardTests {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 static int n;
 static void A(bool b,string m){if(!b)throw new Exception(m);n++;Console.WriteLine("PASS "+m);}
 static T C<T>(Form f,string k) where T:Control{return (T)f.Controls.Find(k,true).Single();}
 static Form F(string k){return Application.OpenForms.Cast<Form>().SingleOrDefault(f=>f.Name==k);}
 static void Pump(int ms=60){var until=DateTime.UtcNow.AddMilliseconds(ms);do{Application.DoEvents();Thread.Sleep(5);}while(DateTime.UtcNow<until);}
 [STAThread]static int Main(string[] a){try{
 SetProcessDpiAwarenessContext(new IntPtr(-4));if(a.Length>1&&a[1]=="96")SetThreadDpiAwarenessContext(new IntPtr(-1));
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 var root=Path.Combine(a[0],"calendar-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
 using(var w=new DeskWidgets(root,"crystal",false)){
 w.ShowSaved();Pump();A(w.CalendarVisible&&w.NoteVisible,"fresh calendar and note visible");
 var f=F("deskCalendar");f.Opacity=0;
 A(!f.TopMost&&!f.ShowInTaskbar,"native desktop widget");
 A(C<Button>(f,"modeDay").Text=="日"&&C<Button>(f,"modeWeek").Text=="周"&&C<Button>(f,"modeMonth").Text=="月","calendar modes");
 var visibleDays=f.Controls.Cast<Control>().Where(x=>x.Name.StartsWith("day")&&x.Visible).ToArray();
 A(visibleDays.Length==7,"default seven day strip");
 A(visibleDays.Any(b=>b.Text.Contains("\n")),"lunar secondary labels");
 var rows=C<ListBox>(f,"todos");var entry=C<TextBox>(f,"entry");entry.Text="测试任务";C<Button>(f,"add").PerformClick();
 A(rows.Items.Count==1,"add selected day task");rows.SelectedIndex=0;entry.Text="更改标题";C<Button>(f,"edit").PerformClick();A(rows.Items[0].ToString()=="更改标题","edit task");
 C<Button>(f,"complete").PerformClick();A(((WidgetsTodo)rows.Items[0]).Done,"complete task");
 var selected=C<Label>(f,"selectedDate").Text;C<Button>(f,"next").PerformClick();A(rows.Items.Count==0,"date navigation filters tasks");C<Button>(f,"today").PerformClick();A(C<Label>(f,"selectedDate").Text==selected&&rows.Items.Count==1,"today returns");
 C<Button>(f,"modeWeek").PerformClick();A(rows.Items.Count==1,"week displays tasks");C<Button>(f,"modeMonth").PerformClick();A(f.Controls.Cast<Control>().Count(x=>x.Name.StartsWith("day")&&x.Visible)>7,"month expands days");
 C<Button>(f,"modeDay").PerformClick();A(f.Controls.Cast<Control>().Count(x=>x.Name.StartsWith("day")&&x.Visible)==7,"day restores strip");
 A(f.Controls.Cast<Control>().Where(c=>c.Visible).All(c=>c.Right<=f.ClientSize.Width&&c.Bottom<=f.ClientSize.Height),"no clipping");
 using(var g=f.CreateGraphics())Console.WriteLine("DPI="+g.DpiX+" bounds="+f.ClientSize);
 }
 using(var w=new DeskWidgets(root,"crystal",false)){w.ShowSaved();Pump();var f=F("deskCalendar");A(f!=null&&C<ListBox>(f,"todos").Items.Count==1&&((WidgetsTodo)C<ListBox>(f,"todos").Items[0]).Done,"persist completed task");f.Close();}
 using(var w=new DeskWidgets(root,"crystal",false)){w.ShowSaved();Pump();A(!w.CalendarVisible&&w.NoteVisible,"persist closed calendar");}
  var detailRoot=Path.Combine(root,"detail-persist");Directory.CreateDirectory(detailRoot);
 using(var w=new DeskWidgets(detailRoot,"crystal",false)){w.ShowSaved();Pump();var f=F("deskCalendar");var rows=C<ListBox>(f,"todos");C<TextBox>(f,"entry").Text="待办详情持久化";C<Button>(f,"add").PerformClick();rows.SelectedIndex=0;
 var timer=new System.Windows.Forms.Timer{Interval=150};timer.Tick+=delegate{var d=Application.OpenForms.Cast<Form>().SingleOrDefault(x=>x.Name=="todoDetails");if(d!=null){timer.Stop();C<TextBox>(d,"taskDescription").Text="说明保留";C<TextBox>(d,"taskTime").Text="16:40";C<DateTimePicker>(d,"taskDate").Value=DateTime.Today.AddDays(1);C<Button>(d,"saveDetails").PerformClick();}};timer.Start();C<Button>(f,"details").PerformClick();timer.Dispose();Pump();A(rows.Items.Count==1&&((WidgetsTodo)rows.Items[0]).Date==DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"),"detail dialog moves task to chosen date");}
 using(var w=new DeskWidgets(detailRoot,"crystal",false)){w.ShowSaved();Pump();var f=F("deskCalendar");C<Button>(f,"modeMonth").PerformClick();var rows=C<ListBox>(f,"todos");A(rows.Items.Count==1&&((WidgetsTodo)rows.Items[0]).Description=="说明保留"&&((WidgetsTodo)rows.Items[0]).Time=="16:40","detail metadata persists after restart");}
 var old=Path.Combine(root,"legacy");Directory.CreateDirectory(old);File.WriteAllText(Path.Combine(old,"widgets.json"),"{\"CalendarOpen\":false,\"NoteOpen\":true,\"NoteText\":\"旧便签\",\"Todos\":[{\"Date\":\"2026-12-25\",\"Title\":\"旧任务\",\"Done\":true}]}");
 using(var w=new DeskWidgets(old,"crystal",false)){w.ShowSaved();Pump();A(!w.CalendarVisible&&w.NoteVisible,"legacy explicit closed retained");A(C<TextBox>(F("deskNote"),"noteText").Text=="旧便签","legacy note intact");w.ShowCalendar();Pump();A(C<ListBox>(F("deskCalendar"),"todos").Items.Count==1,"legacy task intact");}
  using(var w=new DeskWidgets(root,"crystal",true)){w.ShowSaved();Pump();var f=F("deskCalendar");
 var note=F("deskNote");A(Rectangle.Intersect(f.Bounds,note.Bounds).IsEmpty,"default calendar and note avoid overlap on current screen");
 var rows=C<ListBox>(f,"todos");A(rows.Items.Count==3,"demo has labelled sample cards");
 rows.SelectedIndex=1;var timer=new System.Windows.Forms.Timer{Interval=200};timer.Tick+=delegate{var d=Application.OpenForms.Cast<Form>().SingleOrDefault(x=>x.Name=="todoDetails");if(d!=null){timer.Stop(); C<TextBox>(d,"taskDescription").Text="编辑后的说明";C<TextBox>(d,"taskTime").Text="08:45";C<Button>(d,"saveDetails").PerformClick();}};timer.Start();C<Button>(f,"details").PerformClick();timer.Dispose();Pump();
 A(((WidgetsTodo)rows.SelectedItem).Description=="编辑后的说明"&&((WidgetsTodo)rows.SelectedItem).Time=="08:45","task detail dialog saves description/time");
 rows.SelectedIndex=-1;Pump();using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(a[0],"calendar-cards-"+(a.Length>1?"96":"240")+".png"));}
 }
 Console.WriteLine("PASS "+n+" calendar checks");return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex.Message);return 1;}}
}