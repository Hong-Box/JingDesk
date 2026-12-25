using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace LiteDesk {
 internal sealed class WidgetsCalendar:WidgetsWindow {
  readonly List<WidgetsTodo> all;readonly Action save;
  readonly Label month,selectedDate,status;
  readonly Button[] days=new Button[42];readonly Label[] weekdays=new Label[7];readonly Button previous,next,today,dayMode,weekMode,monthMode,add,edit,details,delete,complete;
  readonly ListBox list;readonly TextBox entry;readonly Font cardTitle,cardSmall;
  readonly ToolTip toolTip=new ToolTip();readonly ContextMenuStrip monthMenu=new ContextMenuStrip();
  DateTime selected=DateTime.Today;string mode="day";bool loading;
  static readonly ChineseLunisolarCalendar lunar=new ChineseLunisolarCalendar();
  static readonly string[] LunarNames={"初一","初二","初三","初四","初五","初六","初七","初八","初九","初十","十一","十二","十三","十四","十五","十六","十七","十八","十九","二十","廿一","廿二","廿三","廿四","廿五","廿六","廿七","廿八","廿九","三十"};
  static readonly string[] LunarMonths={"正月","二月","三月","四月","五月","六月","七月","八月","九月","十月","冬月","腊月"};
  internal WidgetsCalendar(string theme,WidgetsLocation pos,List<WidgetsTodo> todos,Action save,Action<Point> moved):base("deskCalendar","待办 · 日历",theme,pos,440,480,true,moved){
   all=todos;this.save=save;
   cardTitle=new Font("Microsoft YaHei UI",13f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
   cardSmall=new Font("Microsoft YaHei UI",11f*scale,FontStyle.Regular,GraphicsUnit.Pixel);
   previous=ButtonAt("previous","‹",12,38,32,28,()=>Jump(-1));next=ButtonAt("next","›",174,38,32,28,()=>Jump(1));
   month=LabelAt("month","",48,38,122,28);month.TextAlign=ContentAlignment.MiddleCenter;month.Cursor=Cursors.Hand;month.Click+=delegate{ChooseMonth();};
   today=ButtonAt("today","今",224,38,40,28,()=>SelectDate(DateTime.Today));
   dayMode=ButtonAt("modeDay","日",272,38,48,28,()=>SetMode("day"));
   weekMode=ButtonAt("modeWeek","周",325,38,48,28,()=>SetMode("week"));
   monthMode=ButtonAt("modeMonth","月",378,38,50,28,()=>SetMode("month"));
   string[] names={"周日","周一","周二","周三","周四","周五","周六"};
   for(int i=0;i<7;i++){weekdays[i]=LabelAt("week"+i,names[i],12+i*59,74,57,20);weekdays[i].TextAlign=ContentAlignment.MiddleCenter;}
   for(int i=0;i<42;i++){int j=i;days[i]=ButtonAt("day"+i,"",12+(i%7)*59,98+(i/7)*23,57,21,()=>{if(days[j].Tag is DateTime)SelectDate((DateTime)days[j].Tag);});days[i].TabStop=false;}
   selectedDate=LabelAt("selectedDate","",12,165,266,24);
   status=LabelAt("status","",279,165,149,24);status.TextAlign=ContentAlignment.MiddleRight;
   list=new ListBox{Name="todos",AccessibleName="待办任务列表，空格键或左侧圆圈切换完成状态",IntegralHeight=false,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=P(64),HorizontalScrollbar=false};
   Put(list,12,192,416,201);list.DrawItem+=DrawCard;
   list.MouseDown+=CardMouseDown;list.DoubleClick+=delegate{EditDetails();};list.KeyDown+=delegate(object o,KeyEventArgs e){if(e.KeyCode==Keys.Space){e.SuppressKeyPress=true;Toggle();}};
   entry=new TextBox{Name="entry",MaxLength=200,BorderStyle=BorderStyle.FixedSingle};Put(entry,12,400,325,28);entry.Font=Font;
   add=ButtonAt("add","＋ 新增",344,400,84,29,Add);
   edit=ButtonAt("edit","修改标题",12,438,100,29,Edit);
   details=ButtonAt("details","日期 / 详情",118,438,112,29,EditDetails);
   complete=ButtonAt("complete","完成 / 恢复",236,438,103,29,Toggle);
   delete=ButtonAt("delete","删除",345,438,83,29,Delete);
   list.SelectedIndexChanged+=delegate{if(!loading){var t=list.SelectedItem as WidgetsTodo;entry.Text=t==null?"":t.Title;UpdateButtons();}};
   entry.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Add();}};entry.TextChanged+=delegate{UpdateButtons();};
   toolTip.SetToolTip(month,"选择年份与月份");toolTip.SetToolTip(today,"回到今天");toolTip.SetToolTip(details,"编辑日期、标题、说明与计划时间");
   Apply(theme);SelectDate(selected);
  }
  internal static string LunarLabel(DateTime date){
   if(date<lunar.MinSupportedDateTime.Date||date>lunar.MaxSupportedDateTime.Date)return "";
   try{int y=lunar.GetYear(date),m=lunar.GetMonth(date),d=lunar.GetDayOfMonth(date),leap=lunar.GetLeapMonth(y);
    if(d==1){bool isLeap=m==leap;if(leap>0&&m>=leap)m--;return (isLeap?"闰":"")+LunarMonths[Math.Max(0,Math.Min(11,m-1))];}return LunarNames[d-1];}
   catch(ArgumentException){return "";}
  }
  DateTime WeekStart(DateTime d){var day=(int)d.DayOfWeek;return d.Ticks<DateTime.MinValue.AddDays(day).Ticks?DateTime.MinValue:d.AddDays(-day).Date;}
  DateTime WeekEnd(DateTime d){var first=WeekStart(d);return first>DateTime.MaxValue.Date.AddDays(-6)?DateTime.MaxValue.Date:first.AddDays(6);}
  bool HasTaskOn(DateTime d){var key=WidgetsState.DateKey(d);return all.Any(t=>t.Date==key);}
  void SetMode(string mode){this.mode=mode;SelectDate(selected);}
  void MatrixLayout(){
   bool m=mode=="month";
   for(int i=0;i<42;i++){days[i].Visible=m||i<7;days[i].SetBounds(P(12+(i%7)*59),P(98+(m?(i/7)*24:0)),P(57),P(m?22:60));}
   selectedDate.SetBounds(P(12),P(m?247:165),P(266),P(24));status.SetBounds(P(279),P(m?247:165),P(149),P(24));
   list.SetBounds(P(12),P(m?274:192),P(416),P(m?119:201));
  }
  void Jump(int delta){try{SelectDate(mode=="month"?selected.AddMonths(delta):selected.AddDays(7*delta));}catch(ArgumentOutOfRangeException){}}
  void ChooseMonth(){
   monthMenu.Items.Clear();var year=new ToolStripMenuItem(selected.Year.ToString()+" 年");
   var before=new ToolStripMenuItem("上一年");var after=new ToolStripMenuItem("下一年");before.Enabled=selected.Year>1;after.Enabled=selected.Year<9999;
   before.Click+=delegate{SelectDate(selected.AddYears(-1));ChooseMonth();};after.Click+=delegate{SelectDate(selected.AddYears(1));ChooseMonth();};year.DropDownItems.Add(before);year.DropDownItems.Add(after);monthMenu.Items.Add(year);
   for(int i=1;i<=12;i++){int value=i;var item=new ToolStripMenuItem(i.ToString()+" 月"){Checked=i==selected.Month};item.Click+=delegate{SelectDate(new DateTime(selected.Year,value,Math.Min(selected.Day,DateTime.DaysInMonth(selected.Year,value))));};monthMenu.Items.Add(item);}
   monthMenu.Show(month,new Point(0,month.Height));
  }
  void SelectDate(DateTime d){
   selected=d.Date;month.Text=selected.ToString("yyyy.MM")+" ▾";
   selectedDate.Text=selected.ToString("M月d日  dddd",CultureInfo.GetCultureInfo("zh-CN"))+(mode=="week"?" · 本周":mode=="month"?" · 本月":"");
   MatrixLayout();DrawDays();RefreshList();
  }
  void DrawDays(){
   var first=mode=="month"?WeekStart(new DateTime(selected.Year,selected.Month,1)):WeekStart(selected);
   var marked=new HashSet<string>(all.Select(t=>t.Date));
   for(int i=0;i<42;i++){
    var b=days[i];if(mode!="month"&&i>=7){b.Tag=null;b.Visible=false;continue;}
    DateTime d;try{d=first.AddDays(i);}catch(ArgumentOutOfRangeException){b.Tag=null;b.Text="";b.Enabled=false;continue;}b.Tag=d;b.Enabled=true;
    bool sel=d==selected,mark=marked.Contains(WidgetsState.DateKey(d));
    b.Text=mode=="month"?d.Day.ToString()+(mark?" ·":""):d.Day.ToString()+(mark?" ·":"")+"\n"+LunarLabel(d);
    b.AccessibleName=d.ToString("M月d日")+(mark?" 有待办":"");
    b.BackColor=sel?pal.Accent:pal.Soft;b.ForeColor=sel?pal.PrimaryInk:d==DateTime.Today?pal.Accent:mode=="month"&&d.Month!=selected.Month?pal.Muted:pal.Ink;
   }
   foreach(var button in new[]{dayMode,weekMode,monthMode}){var key=button==dayMode?"day":button==weekMode?"week":"month";button.BackColor=key==mode?pal.Accent:pal.Soft;button.ForeColor=key==mode?pal.PrimaryInk:pal.Ink;}
  }
  IEnumerable<WidgetsTodo> VisibleRows(){
   string key=WidgetsState.DateKey(selected);string from=WidgetsState.DateKey(WeekStart(selected)),to=WidgetsState.DateKey(WeekEnd(selected));
   return all.Where(t=>mode=="day"?t.Date==key:mode=="week"?StringComparer.Ordinal.Compare(t.Date,from)>=0&&StringComparer.Ordinal.Compare(t.Date,to)<=0:t.Date!=null&&t.Date.StartsWith(selected.ToString("yyyy-MM",CultureInfo.InvariantCulture),StringComparison.Ordinal))
    .OrderBy(t=>t.Date,StringComparer.Ordinal).ThenBy(t=>String.IsNullOrEmpty(t.Time)?"99:99":t.Time,StringComparer.Ordinal);
  }
  void RefreshList(WidgetsTodo keep=null){
   loading=true;list.BeginUpdate();try{list.Items.Clear();foreach(var t in VisibleRows())list.Items.Add(t);if(keep!=null&&list.Items.Contains(keep))list.SelectedItem=keep;entry.Text=keep==null||list.SelectedItem==null?"":keep.Title;}finally{list.EndUpdate();loading=false;}
   UpdateSummary();UpdateButtons();list.Invalidate();
  }
  void UpdateSummary(){int done=0;foreach(WidgetsTodo t in list.Items)if(t.Done)done++;status.Text=done+" / "+list.Items.Count+" 已完成";}
  void UpdateButtons(){if(entry==null||add==null||edit==null||delete==null)return;bool selected=list.SelectedItem!=null;add.Enabled=entry.Text.Trim().Length>0&&all.Count<WidgetsState.MaximumRows;edit.Enabled=selected&&entry.Text.Trim().Length>0;details.Enabled=delete.Enabled=complete.Enabled=selected;}
  void Add(){string title=entry.Text.Trim();if(title.Length==0||all.Count>=WidgetsState.MaximumRows)return;all.Add(new WidgetsTodo{Date=WidgetsState.DateKey(selected),Title=title});save();DrawDays();RefreshList();}
  void Edit(){var t=list.SelectedItem as WidgetsTodo;string title=entry.Text.Trim();if(t==null||title.Length==0)return;t.Title=title;save();RefreshList(t);}
  void EditDetails(){var t=list.SelectedItem as WidgetsTodo;if(t==null)return;using(var dialog=new TodoDetailsDialog(t,pal,scale)){if(dialog.ShowDialog(this)==DialogResult.OK){t.Title=dialog.TaskTitle;t.Description=dialog.Description;t.Date=WidgetsState.DateKey(dialog.Day);t.Time=dialog.ScheduledTime;save();SelectDate(dialog.Day);RefreshList(t);}}}
  void Delete(){var t=list.SelectedItem as WidgetsTodo;if(t==null)return;all.Remove(t);save();DrawDays();RefreshList();}
  void Toggle(){var t=list.SelectedItem as WidgetsTodo;if(t==null)return;t.Done=!t.Done;save();UpdateSummary();list.Invalidate();}
  void CardMouseDown(object sender,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;int i=list.IndexFromPoint(e.Location);if(i<0)return;list.SelectedIndex=i;if(e.X<P(32))Toggle();}
  void DrawCard(object sender,DrawItemEventArgs e){
   if(e.Index<0||e.Index>=list.Items.Count)return;var task=(WidgetsTodo)list.Items[e.Index];var g=e.Graphics;var r=e.Bounds;g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var bg=new SolidBrush(pal.Surface))g.FillRectangle(bg,r);
   r.Inflate(-P(2),-P(3));var active=(e.State&DrawItemState.Selected)!=0;
   using(var card=new SolidBrush(active?pal.Edge:pal.Soft))g.FillRectangle(card,r);
   using(var strip=new SolidBrush(task.Done?pal.Muted:pal.Accent))g.FillRectangle(strip,r.Left,r.Top,P(2),r.Height);
   int d=P(17),cx=r.Left+P(11),cy=r.Top+P(8);var cir=new Rectangle(cx,cy,d,d);
   using(var pen=new Pen(task.Done?pal.Muted:pal.Accent,Math.Max(1,P(1))))g.DrawEllipse(pen,cir);
   if(task.Done){using(var fill=new SolidBrush(pal.Muted))g.FillEllipse(fill,cir);using(var pen=new Pen(pal.Surface,Math.Max(1,P(2)))){g.DrawLines(pen,new[]{new Point(cx+P(4),cy+P(8)),new Point(cx+P(7),cy+P(12)),new Point(cx+P(13),cy+P(5))});}}
   int tx=r.Left+P(37),tw=Math.Max(1,r.Right-tx-P(9));
   var title=new Rectangle(tx,r.Top+P(5),tw,P(19));var fg=task.Done?pal.Muted:pal.Ink;
   TextRenderer.DrawText(g,task.Title??"",cardTitle,title,fg,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
   if(task.Done){var size=TextRenderer.MeasureText(g,task.Title??"",cardTitle,new Size(tw,P(20)),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);using(var pen=new Pen(pal.Muted,Math.Max(1,P(1))))g.DrawLine(pen,tx,title.Top+title.Height/2,tx+Math.Min(tw,size.Width),title.Top+title.Height/2);}
   var desc=new Rectangle(tx,r.Top+P(24),tw,P(16));TextRenderer.DrawText(g,String.IsNullOrWhiteSpace(task.Description)?"":task.Description,cardSmall,desc,pal.Muted,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
   string meta=(mode=="day"?"":task.Date+"  ")+(String.IsNullOrEmpty(task.Time)?"未设时间":"◷ "+task.Time+" 计划")+(task.Done?"    已完成":"");
   TextRenderer.DrawText(g,meta,cardSmall,new Rectangle(tx,r.Top+P(42),tw,P(16)),pal.Muted,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
  }
  internal override void Apply(string theme){base.Apply(theme);status.ForeColor=pal.Muted;selectedDate.ForeColor=pal.Ink;month.ForeColor=pal.Accent;foreach(var w in weekdays)w.ForeColor=pal.Muted;list.BackColor=pal.Surface;list.ForeColor=pal.Ink;add.BackColor=pal.Accent;add.ForeColor=pal.PrimaryInk;DrawDays();list.Invalidate();}
  protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing){cardTitle.Dispose();cardSmall.Dispose();toolTip.Dispose();monthMenu.Dispose();}}
 }
 internal sealed class TodoDetailsDialog:Form {
  readonly TextBox title,description,time;readonly DateTimePicker date;readonly Label error;readonly Font font;
  internal string TaskTitle{get{return title.Text.Trim();}}internal string Description{get{return description.Text.Trim();}}internal DateTime Day{get{return date.Value.Date;}}internal string ScheduledTime{get{return time.Text.Trim();}}
  internal TodoDetailsDialog(WidgetsTodo task,DeskTheme p,float scale){
   Name="todoDetails";Text="编辑待办";FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;MinimizeBox=MaximizeBox=false;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;
   int W=(int)Math.Round(360*scale),H=(int)Math.Round(286*scale);ClientSize=new Size(W,H);
   font=new Font("Microsoft YaHei UI",12f*scale,FontStyle.Regular,GraphicsUnit.Pixel);Font=font;BackColor=p.Surface;ForeColor=p.Ink;
   Func<int,int> S=v=>(int)Math.Round(v*scale);
   Action<Control,int,int,int,int> put=(c,x,y,w,h)=>{c.SetBounds(S(x),S(y),S(w),S(h));Controls.Add(c);};
   Action<string,int> lbl=(v,y)=>{put(new Label{Text=v,TextAlign=ContentAlignment.MiddleLeft,ForeColor=p.Muted},14,y,72,28);};
   lbl("标题",12);title=new TextBox{Name="taskTitle",Text=task.Title??"",MaxLength=200,BackColor=p.Soft,ForeColor=p.Ink};put(title,86,12,260,28);
   lbl("日期",48);date=new DateTimePicker{Name="taskDate",Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd"};DateTime d;if(DateTime.TryParseExact(task.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)&&d>=date.MinDate&&d<=date.MaxDate)date.Value=d;put(date,86,48,260,28);
   lbl("计划时间",84);time=new TextBox{Name="taskTime",MaxLength=5,Text=task.Time??"",BackColor=p.Soft,ForeColor=p.Ink};put(time,86,84,90,28);put(new Label{Text="24 小时 HH:mm，可留空",ForeColor=p.Muted},181,84,165,28);
   lbl("说明",120);description=new TextBox{Name="taskDescription",Multiline=true,MaxLength=500,ScrollBars=ScrollBars.Vertical,Text=task.Description??"",BackColor=p.Soft,ForeColor=p.Ink};put(description,86,120,260,84);
   error=new Label{ForeColor=p.Accent};put(error,14,207,332,26);
   var ok=new Button{Name="saveDetails",Text="保存",BackColor=p.Accent,ForeColor=p.PrimaryInk,FlatStyle=FlatStyle.Flat};ok.Click+=delegate{DateTime parsed;if(TaskTitle.Length==0){error.Text="请输入标题";return;}if(ScheduledTime.Length>0&&!DateTime.TryParseExact(ScheduledTime,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed)){error.Text="时间需为 HH:mm，例如 09:30";return;}DialogResult=DialogResult.OK;Close();};put(ok,172,242,82,31);AcceptButton=ok;
   var cancel=new Button{Text="取消",BackColor=p.Soft,ForeColor=p.Ink,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};put(cancel,264,242,82,31);CancelButton=cancel;
  }
  protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing)font.Dispose();}
 }
}