using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LiteDesk {
 /// <summary>Optional local desktop widgets. No network, services or Explorer hooks.</summary>
 public sealed class DeskWidgets : IDisposable {
  readonly string file;
  readonly bool demo;
  readonly WidgetsState state;
  WidgetsClock clock;
  WidgetsCalendar calendar;
  WidgetsNote note;Timer noteTimer;readonly Func<WidgetsLocation> defaultNoteLocation;readonly Func<IEnumerable<Rectangle>> occupied;
  string theme;
  bool disposed, dirty;
  public bool ClockVisible {get{return clock!=null&&!clock.IsDisposed&&clock.Visible;}}
  public bool CalendarVisible {get{return calendar!=null&&!calendar.IsDisposed&&calendar.Visible;}}
  public bool NoteVisible {get{return note!=null&&!note.IsDisposed&&note.Visible;}}
  public DeskWidgets(string dataRoot,string theme,bool demo,Func<WidgetsLocation> defaultNoteLocation=null,Func<IEnumerable<Rectangle>> occupied=null,DesktopLayoutPreset preset=null){
   this.defaultNoteLocation=defaultNoteLocation;this.occupied=occupied;
   if(String.IsNullOrWhiteSpace(dataRoot))throw new ArgumentException("dataRoot");
   file=Path.Combine(dataRoot,"widgets.json");this.theme=theme;this.demo=demo;
   state=demo?new WidgetsState():WidgetsState.Read(file);if(preset!=null&&preset.Wide&&(demo||!File.Exists(file)))SetPreset(preset);
   if(demo){string today=WidgetsState.DateKey(DateTime.Today);state.Todos.Add(new WidgetsTodo{Date=today,Title="示例 · 整理桌面资料",Description="将常用资料分类收纳",Time="09:30",Done=true});state.Todos.Add(new WidgetsTodo{Date=today,Title="示例 · 项目进度会议",Description="准备方案，记录待办事项",Time="14:00"});state.Todos.Add(new WidgetsTodo{Date=today,Title="示例 · 阅读与复盘",Time="20:00"});}
  }
  void SetPreset(DesktopLayoutPreset p){state.Clock=p.At(p.Clock);state.Calendar=p.At(p.Calendar);state.Note=p.At(p.Note);state.ClockOpen=state.CalendarOpen=state.NoteOpen=true;}
  internal void ApplyRecommendedLayout(DesktopLayoutPreset p){
   if(disposed||!p.Wide)return;
   if(clock!=null){clock.Dispose();clock=null;}if(calendar!=null){calendar.Dispose();calendar=null;}if(note!=null){note.Dispose();note=null;}
   SetPreset(p);ShowSaved();Changed();
  }
  public void ShowSaved(){if(disposed)return;if(state.ClockOpen)ShowClock();if(state.NoteOpen)ShowNote();if(state.CalendarOpen)ShowCalendar();}
  public void ShowClock(){
   if(disposed)return;
   if(clock==null||clock.IsDisposed){
    clock=new WidgetsClock(theme,state.Clock,SaveClockPosition);
    clock.FormClosed+=delegate{if(!disposed){state.ClockOpen=false;Changed();}};
   }
   clock.Show();clock.BringToFront();state.ClockOpen=true;Changed();
  }
  public void ShowCalendar(){
   if(disposed)return;
   if(calendar==null||calendar.IsDisposed){
    var pos=state.Calendar;
    if(pos==null||!pos.Set){var used=new List<Rectangle>();if(occupied!=null)used.AddRange(occupied());if(note!=null&&note.Visible)used.Add(note.Bounds);if(clock!=null&&clock.Visible)used.Add(clock.Bounds);pos=SuggestedWidgetLocation(used,440,480,false);state.Calendar=pos;}
    calendar=new WidgetsCalendar(theme,pos,state.Todos,Changed,SaveCalendarPosition);
    calendar.FormClosed+=delegate{if(!disposed){state.CalendarOpen=false;Changed();}};
   }
   calendar.Show();calendar.BringToFront();state.CalendarOpen=true;Changed();
  }
  public void ShowNote(){
   if(disposed)return;
   if(note==null||note.IsDisposed){
    var pos=state.Note;
    if(pos==null||!pos.Set){if(occupied!=null){var used=occupied().ToList();if(calendar!=null&&calendar.Visible)used.Add(calendar.Bounds);if(clock!=null&&clock.Visible)used.Add(clock.Bounds);pos=SuggestedNoteLocation(used);}else pos=defaultNoteLocation==null?SuggestedNoteLocation(new Rectangle[0]):defaultNoteLocation();}
    note=new WidgetsNote(theme,pos,state.NoteText,OnNoteText,FlushNote);
    note.LocationChanged+=(s,e)=>{if(!disposed&&note!=null&&!note.IsDisposed){state.Note=new WidgetsLocation{X=note.Left,Y=note.Top,Set=true,Scale=state.Note==null?0:state.Note.Scale};QueueNoteSave();}};
    note.FormClosed+=delegate{if(!disposed){state.NoteOpen=false;FlushNote();}};
   }
   bool changed=!state.NoteOpen;state.NoteOpen=true;note.Show();note.BringToFront();if(changed)FlushNote();
  }
  internal static WidgetsLocation SuggestedNoteLocation(IEnumerable<Rectangle> occupied){return SuggestedWidgetLocation(occupied,328,250,true);} internal static WidgetsLocation SuggestedWidgetLocation(IEnumerable<Rectangle> occupied,int width,int height,bool bottom){
   var area=Screen.PrimaryScreen.WorkingArea;float dpi;
   using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96f;
   float scale=Math.Max(.65f,Math.Min(dpi,Math.Min((area.Width-12f)/width,(area.Height-12f)/height)));
   int w=(int)Math.Round(width*scale),h=(int)Math.Round(height*scale),gap=(int)Math.Round(12*scale);
   var used=(occupied??new Rectangle[0]).ToArray();var xs=new List<int>{area.Right-w-gap,area.Left+gap};var ys=new List<int>{area.Bottom-h-gap,area.Top+gap};
   foreach(var b in used){xs.Add(b.Left);xs.Add(b.Right+gap);xs.Add(b.Left-w-gap);ys.Add(b.Top);ys.Add(b.Bottom+gap);ys.Add(b.Top-h-gap);}
   Point best=new Point(area.Left,area.Top);long bestOverlap=long.MaxValue,bestDist=long.MaxValue;
   foreach(int x0 in xs)foreach(int y0 in ys){int x=Math.Max(area.Left,Math.Min(x0,area.Right-w)),y=Math.Max(area.Top,Math.Min(y0,area.Bottom-h));var r=new Rectangle(x,y,w,h);long overlap=0;foreach(var b in used){var q=Rectangle.Intersect(r,b);overlap+=(long)q.Width*q.Height;}long distance=Math.Abs((long)area.Right-r.Right)+(bottom?Math.Abs((long)area.Bottom-r.Bottom):Math.Abs((long)area.Top-r.Top));if(overlap<bestOverlap||(overlap==bestOverlap&&distance<bestDist)){bestOverlap=overlap;bestDist=distance;best=r.Location;}}
   return new WidgetsLocation{X=best.X,Y=best.Y,Set=true};
  }
  void OnNoteText(string text){state.NoteText=text??"";QueueNoteSave();}
  void QueueNoteSave(){
   dirty=true;if(note!=null&&!note.IsDisposed)note.SetSaveState(demo?"演示 · 不写入磁盘":"正在保存…");
   if(demo)return;
   if(noteTimer==null){noteTimer=new Timer{Interval=450};noteTimer.Tick+=delegate{noteTimer.Stop();Save();};}
   noteTimer.Stop();noteTimer.Start();
  }
  void FlushNote(){if(noteTimer!=null)noteTimer.Stop();dirty=true;Save();}
  void SaveClockPosition(Point p){state.Clock=new WidgetsLocation{X=p.X,Y=p.Y,Set=true,Scale=state.Clock==null?0:state.Clock.Scale};Changed();}
  void SaveCalendarPosition(Point p){state.Calendar=new WidgetsLocation{X=p.X,Y=p.Y,Set=true,Scale=state.Calendar==null?0:state.Calendar.Scale};Changed();}
  void Changed(){dirty=true;Save();}
  void Save(){
   if(!dirty||demo)return;
   try{state.Write(file);dirty=false;if(note!=null&&!note.IsDisposed&&!note.Disposing)note.SetSaveState("已保存在本机");}
   catch(Exception ex){if(note!=null&&!note.IsDisposed&&!note.Disposing)note.SetSaveState("未保存 · Ctrl+S 重试");System.Diagnostics.Trace.WriteLine("LiteDesk widget metadata not saved: "+ex.Message);}
  }
  public void ApplyTheme(string theme){this.theme=theme;if(clock!=null&&!clock.IsDisposed)clock.Apply(theme);if(calendar!=null&&!calendar.IsDisposed)calendar.Apply(theme);if(note!=null&&!note.IsDisposed)note.Apply(theme);}
  public void Dispose(){
   if(disposed)return;disposed=true;
   if(noteTimer!=null){noteTimer.Stop();noteTimer.Dispose();}Save();if(clock!=null)clock.Dispose();if(calendar!=null)calendar.Dispose();if(note!=null)note.Dispose();
  }
 }
 public sealed class WidgetsLocation { public int X{get;set;} public int Y{get;set;} public bool Set{get;set;} public float Scale{get;set;} }
 public sealed class WidgetsTodo {
  public string Date{get;set;} public string Title{get;set;} public bool Done{get;set;} public string Description{get;set;} public string Time{get;set;}
  public override string ToString(){return Title??"";}
 }
 public sealed class WidgetsState {
  public bool ClockOpen{get;set;} public bool CalendarOpen{get;set;} public bool NoteOpen{get;set;}
  public string NoteText{get;set;} public WidgetsLocation Note{get;set;}
  public WidgetsLocation Clock{get;set;} public WidgetsLocation Calendar{get;set;}
  public List<WidgetsTodo> Todos{get;set;}
  public WidgetsState(){Clock=new WidgetsLocation();Calendar=new WidgetsLocation();Note=new WidgetsLocation();NoteOpen=true;CalendarOpen=true;NoteText="";Todos=new List<WidgetsTodo>();}
  internal const int MaximumRows=10000, MaximumBytes=48*1024*1024;
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=MaximumBytes,RecursionLimit=16};}
  internal static string DateKey(DateTime d){return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
  internal static WidgetsState Read(string file){
   try{
    if(!File.Exists(file)||new FileInfo(file).Length>MaximumBytes)return new WidgetsState();
    var s=Serializer().Deserialize<WidgetsState>(File.ReadAllText(file,Encoding.UTF8));if(s==null)return new WidgetsState();
    if(s.Clock==null)s.Clock=new WidgetsLocation();if(s.Calendar==null)s.Calendar=new WidgetsLocation();
    if(s.Note==null)s.Note=new WidgetsLocation();if(s.NoteText==null)s.NoteText="";if(s.Todos==null)s.Todos=new List<WidgetsTodo>();
    s.Todos.RemoveAll(t=>{DateTime day;return t==null||String.IsNullOrWhiteSpace(t.Title)||t.Title.Length>200||!DateTime.TryParseExact(t.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day);});
    foreach(var t in s.Todos){if(t.Description!=null&&t.Description.Length>500)t.Description=t.Description.Substring(0,500);DateTime time;if(!String.IsNullOrEmpty(t.Time)&&!DateTime.TryParseExact(t.Time,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out time))t.Time=null;} if(s.Todos.Count>MaximumRows)s.Todos.RemoveRange(MaximumRows,s.Todos.Count-MaximumRows);
    return s;
   }catch(Exception ex){System.Diagnostics.Trace.WriteLine("LiteDesk widget metadata not read: "+ex.Message);return new WidgetsState();}
  }
  internal void Write(string file){
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    byte[] bytes=new UTF8Encoding(false).GetBytes(Serializer().Serialize(this));if(bytes.Length>MaximumBytes)throw new InvalidDataException("待办与便签数据过大，原文件未替换。");
    using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,8192,FileOptions.WriteThrough)){fs.Write(bytes,0,bytes.Length);fs.Flush(true);}
    if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
 internal abstract class WidgetsWindow : Form {
  protected DeskTheme pal;
  protected readonly float scale;
  readonly Font normal,bold;
  readonly Label title;
  readonly Button close;
  readonly Action<Point> moved;
  [DllImport("user32.dll")]static extern bool ReleaseCapture();
  [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
  protected WidgetsWindow(string name,string caption,string theme,WidgetsLocation saved,int width,int height,bool calendar,Action<Point> moved){
   this.moved=moved;
   AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;TopMost=false;ShowInTaskbar=false;DoubleBuffered=true;Name=name;Text=caption;AccessibleName=caption;
   Rectangle area=Screen.PrimaryScreen.WorkingArea;
   if(saved!=null&&saved.Set){var s=Screen.FromPoint(new Point(saved.X,saved.Y));area=s.WorkingArea;}
   float dpi;using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96f;
   scale=Math.Max(.65f,Math.Min(dpi*(saved!=null&&saved.Scale>=.70f&&saved.Scale<=1f?saved.Scale:1f),Math.Min((area.Width-12f)/width,(area.Height-12f)/height)));
   normal=new Font("Microsoft YaHei UI",12f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
   bold=new Font("Microsoft YaHei UI",12f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
   Font=normal;ClientSize=new Size(P(width),P(height));
   int x=saved!=null&&saved.Set?saved.X:area.Right-Width-P(22);
   int y=saved!=null&&saved.Set?saved.Y:area.Top+P(calendar?188:22);
   Location=new Point(Math.Max(area.Left,Math.Min(x,area.Right-Width)),Math.Max(area.Top,Math.Min(y,area.Bottom-Height)));
   title=LabelAt("title",caption,12,0,width-55,30);title.Font=bold;title.Cursor=Cursors.SizeAll;
   title.MouseDown+=Drag;MouseDown+=Drag;close=ButtonAt("close","×",width-37,3,31,24,delegate{Close();});close.AccessibleName="关闭组件";
   using(var path=Rounded(ClientRectangle,P(12)))Region=new Region(path);
   ApplyBase(theme);
  }
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
  protected override bool ShowWithoutActivation{get{return true;}}
  protected int P(int n){return Math.Max(n==0?0:1,(int)Math.Round(n*scale));}
  protected Label LabelAt(string name,string text,int x,int y,int w,int h){
   var l=new Label{Name=name,Text=text,AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,Font=normal};
   Put(l,x,y,w,h);return l;
  }
  protected Button ButtonAt(string name,string text,int x,int y,int w,int h,Action action){
   var b=new Button{Name=name,Text=text,Font=normal,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,Margin=Padding.Empty,Padding=Padding.Empty,Cursor=Cursors.Hand};
   b.FlatAppearance.BorderSize=0;b.Click+=delegate{action();};Put(b,x,y,w,h);return b;
  }
  protected void Put(Control c,int x,int y,int w,int h){c.SetBounds(P(x),P(y),P(w),P(h));Controls.Add(c);}
  void Drag(object o,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);if(moved!=null)moved(Location);}
  static GraphicsPath Rounded(Rectangle r,int radius){var p=new GraphicsPath();int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<1){p.AddRectangle(r);return p;}p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  protected void ApplyBase(string theme){
   pal=DeskTheme.Get(theme);BackColor=pal.Surface;ForeColor=pal.Ink;
   if(Opacity>0)Opacity=pal.FenceOpacity;
   foreach(Control c in Controls){
    c.BackColor=c is Button||c is CheckedListBox||c is TextBox?pal.Soft:pal.Surface;
    c.ForeColor=pal.Ink;
    var b=c as Button;if(b!=null){b.FlatAppearance.MouseOverBackColor=pal.Edge;b.FlatAppearance.MouseDownBackColor=pal.Background;b.FlatAppearance.BorderColor=pal.Edge;}
   }
   title.ForeColor=pal.Muted;close.BackColor=pal.Surface;Invalidate();
  }
  internal virtual void Apply(string theme){ApplyBase(theme);}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   var r=ClientRectangle;r.Width--;r.Height--;
   using(var p=Rounded(r,P(12)))using(var pen=new Pen(pal.Edge,Math.Max(1f,scale)))e.Graphics.DrawPath(pen,p);
  }
  protected override void Dispose(bool disposing){if(disposing){var r=Region;Region=null;if(r!=null)r.Dispose();}base.Dispose(disposing);if(disposing){normal.Dispose();bold.Dispose();}}
 }
 internal sealed class WidgetsNote:WidgetsWindow {
  readonly TextBox editor;readonly Label status;readonly Action commit;
  public WidgetsNote(string theme,WidgetsLocation pos,string text,Action<string> edit,Action commit):base("deskNote","桌面便签",theme,pos,328,250,false,null){
   this.commit=commit;
   editor=new TextBox{Name="noteText",AccessibleName="便签内容",Multiline=true,ReadOnly=false,AcceptsReturn=true,AcceptsTab=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,MaxLength=65536,Text=text??""};
   Put(editor,12,36,304,179);editor.Font=Font;
   status=LabelAt("noteStatus","随手记录 · 自动保存到本机",12,219,304,24);
   editor.TextChanged+=delegate{if(edit!=null)edit(editor.Text);};
   Apply(theme);
   editor.SelectionStart=0;
  }
  internal void SetSaveState(string text){if(status!=null&&!status.IsDisposed)status.Text=text;}
  internal override void Apply(string theme){base.Apply(theme);if(editor!=null){editor.BackColor=pal.Soft;editor.ForeColor=pal.Ink;}if(status!=null)status.ForeColor=pal.Muted;if(Opacity>0)Opacity=Math.Max(.92,pal.FenceOpacity);}
  protected override bool ProcessCmdKey(ref Message m,Keys keyData){if(keyData==(Keys.Control|Keys.S)){if(commit!=null)commit();return true;}return base.ProcessCmdKey(ref m,keyData);}
 }
 internal sealed class ClockFace : Label {
  internal Color Tile,Line;
  protected override void OnPaint(PaintEventArgs e){
   string[] t=(Text??"").Split(':' );if(t.Length!=3){base.OnPaint(e);return;}
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   int gap=Math.Max(3,Width/36),w=(Width-2*gap)/3;
   for(int i=0;i<3;i++){
    var r=new Rectangle(i*(w+gap),1,w,Height-3);
    using(var b=new SolidBrush(Tile))e.Graphics.FillRectangle(b,r);
    TextRenderer.DrawText(e.Graphics,t[i],Font,r,ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
    using(var p=new Pen(Line,1))e.Graphics.DrawLine(p,r.Left,r.Top+r.Height/2,r.Right-1,r.Top+r.Height/2);
   }
  }
 }
 internal sealed class WidgetsClock : WidgetsWindow {
  readonly Label time,date;
  readonly Font large;
  readonly Timer timer;
  public WidgetsClock(string theme,WidgetsLocation pos,Action<Point> moved):base("deskClock","桌面时钟",theme,pos,320,146,false,moved){
   large=new Font("Segoe UI",42f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
   time=new ClockFace{Name="time",Font=large,TextAlign=ContentAlignment.MiddleCenter,AutoSize=false};Put(time,12,32,296,67);
   date=LabelAt("date","",12,104,296,29);date.TextAlign=ContentAlignment.MiddleCenter;
   timer=new Timer{Interval=1000};timer.Tick+=delegate{Tick();};
   VisibleChanged+=delegate{if(Visible){Tick();timer.Start();}else timer.Stop();};
   Apply(theme);Tick();
  }
  void Tick(){
   var now=DateTime.Now;string t=now.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
   string d=now.ToString("yyyy年M月d日  dddd",CultureInfo.GetCultureInfo("zh-CN"));
   if(time.Text!=t)time.Text=t;if(date.Text!=d)date.Text=d;
  }
  internal override void Apply(string theme){base.Apply(theme);time.ForeColor=pal.Ink;var face=(ClockFace)time;face.Tile=pal.Soft;face.Line=pal.Edge;face.Invalidate();date.ForeColor=pal.Muted;}
  protected override void Dispose(bool disposing){if(disposing){timer.Stop();timer.Dispose();}base.Dispose(disposing);if(disposing)large.Dispose();}
 }
}
