using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using LiteDesk;
class NoteTests{
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")]static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 static int checks;
 static void A(bool b,string m){if(!b){Console.WriteLine("FAIL "+m);Environment.Exit(1);}checks++;Console.WriteLine("PASS "+m);}
 static void Pump(int ms){var end=DateTime.UtcNow.AddMilliseconds(ms);do{Application.DoEvents();Thread.Sleep(10);}while(DateTime.UtcNow<end);}
 static Form Note(){return Application.OpenForms.Cast<Form>().SingleOrDefault(f=>f.Name=="deskNote");}
 static void Show(DeskWidgets w){typeof(DeskWidgets).GetMethod("ShowNote").Invoke(w,null);Pump(40);}
 [STAThread]static void Main(string[] args){
  SetProcessDpiAwarenessContext(new IntPtr(-4));if(args.Length>1&&args[1]=="96")SetThreadDpiAwarenessContext(new IntPtr(-1));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string root=Path.Combine(args[0],"note-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  A(DeskDefaults.Create(new Rectangle(0,0,1920,1080)).Theme=="crystal","new default crystal theme");
  string value="明天完成项目整理\r\n备忘：中文、English、123";
  Point pos;
  using(var w=new DeskWidgets(root,"crystal",false)){
   w.ShowSaved();Pump(60);var f=Note();A(f!=null&&f.Visible,"default note visible");A(!f.TopMost&&!f.ShowInTaskbar,"desktop tool window");
   var editor=(TextBox)f.Controls.Find("noteText",true).Single();A(editor.Multiline&&!editor.ReadOnly&&editor.AcceptsReturn,"editable multiline");
   editor.Text=value;Pump(850);A(File.Exists(Path.Combine(root,"widgets.json"))&&File.ReadAllText(Path.Combine(root,"widgets.json")).Contains("明天完成"),"debounced autosave");
   using(var g=f.CreateGraphics()){Console.WriteLine("DPI="+g.DpiX+" panel="+f.ClientSize);A(f.Controls.Cast<Control>().Where(c=>c.Visible).All(c=>c.Right<=f.ClientSize.Width&&c.Bottom<=f.ClientSize.Height),"no control clipping");}
   f.Location=new Point(f.Location.X-30,f.Location.Y-20);pos=f.Location;Pump(850);
   w.ApplyTheme("rose");A(f.BackColor==DeskTheme.Get("rose").Surface,"live theme");w.ApplyTheme("crystal");
   using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(Path.Combine(args[0],"note-"+(args.Length>1&&args[1]=="96"?"96":"240")+".png"));}
   f.Close();Pump(100);A(Note()==null,"close hides note without erasing");
  }
  using(var w=new DeskWidgets(root,"crystal",false)){
   w.ShowSaved();Pump(50);A(Note()==null,"user closed state persists");Show(w);var f=Note();var editor=(TextBox)f.Controls.Find("noteText",true).Single();A(editor.Text==value,"note text survives relaunch");A(f.Location==pos,"note location persists");editor.Text=value+"\r\n最后一行"; // dispose immediately, before debounce
  }
  using(var w=new DeskWidgets(root,"crystal",false)){w.ShowSaved();Pump(50);var f=Note();A(f!=null&&((TextBox)f.Controls.Find("noteText",true).Single()).Text.EndsWith("最后一行"),"exit flushes unsaved edit");}
  var prior=File.ReadAllText(Path.Combine(root,"widgets.json"));using(var w=new DeskWidgets(root,"crystal",true)){w.ShowSaved();Pump(50);((TextBox)Note().Controls.Find("noteText",true).Single()).Text="demo";Pump(550);}
  A(File.ReadAllText(Path.Combine(root,"widgets.json"))==prior,"demo never modifies existing note");
    string legacy=Path.Combine(root,"legacy");Directory.CreateDirectory(legacy);
  File.WriteAllText(Path.Combine(legacy,"widgets.json"),"{\"ClockOpen\":false,\"CalendarOpen\":false,\"Todos\":[]}");
  using(var w=new DeskWidgets(legacy,"crystal",false)){w.ShowSaved();Pump(40);A(Note()!=null&&Note().Visible,"legacy widgets get default visible empty note");}
  var config=DeskDefaults.Create(new Rectangle(0,0,1920,1080));config.Theme="forest";var store=new ConfigStore(legacy);store.Save(config);A(store.Load(new Rectangle(0,0,1920,1080)).Theme=="forest","existing explicit theme preserved");
  Console.WriteLine("PASS "+checks+" note checks");
 }
}