using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;

namespace LiteDesk {
 public sealed partial class DashboardForm : Form {
  public event Action Changed, RefreshRequested, ShowZonesRequested, HideZonesRequested, SearchRequested, BackupRequested, RestoreRequested, ResetRequested, ExitRequested;
  public event Action<bool> StartupRequested, AutoCollectRequested;
  DeskConfig cfg; CatalogSnapshot snap; readonly bool demo;
  readonly Font normal=new Font("Microsoft YaHei UI",9F), small=new Font("Microsoft YaHei UI",8.5F), bold=new Font("Microsoft YaHei UI",10F,FontStyle.Bold), big=new Font("Microsoft YaHei UI",19F,FontStyle.Bold), brandFont=new Font("Microsoft YaHei UI",16F,FontStyle.Bold);
  float scale; Color paper,panel,slab,ink,dim,line,teal,mark; bool dark;
  Panel main,content; Label status; Button[] navButtons; ListView zones,rules; Panel overview; readonly List<Label> metrics=new List<Label>(); Label sectionCount;
  int page=0; bool creating=false;
  class Pick{ public string Key,Text; public Pick(string k,string t){Key=k;Text=t;} public override string ToString(){return Text;} }
  public DashboardForm(DeskConfig config,CatalogSnapshot snapshot,bool isDemo){
   cfg=config??new DeskConfig(); snap=snapshot??new CatalogSnapshot(); demo=isDemo;
   using(Graphics g=CreateGraphics()){scale=Math.Max(1,g.DpiX/96F);}
   AutoScaleMode=AutoScaleMode.None; Font=normal; Text="简境桌面 · 桌面整理"; AccessibleName=Text; StartPosition=FormStartPosition.CenterScreen;
   Rectangle w=Screen.FromControl(this).WorkingArea;
   MinimumSize=new Size(Math.Min(S(690),w.Width),Math.Min(S(490),w.Height));
   Size=new Size(Math.Min(S(940),w.Width),Math.Min(S(635),w.Height)); KeyPreview=true;
   SetStyle(ControlStyles.OptimizedDoubleBuffer,true); SetPalette(); Build();
  }
  int S(int x){return (int)Math.Round(scale*x);} Padding P(int x){return new Padding(S(x));} Padding P(int a,int b,int c,int d){return new Padding(S(a),S(b),S(c),S(d));}
  static Color C(string hex){return ColorTranslator.FromHtml(hex);} void SetPalette(){var p=DeskTheme.Get(cfg.Theme);dark=p.IsDark;paper=p.Background;panel=p.Surface;slab=p.Soft;ink=p.Ink;dim=p.Muted;line=p.Edge;teal=p.Accent;mark=p.Accent; }
  Label Txt(string text,Font f,Color c){return new Label{Text=text,Font=f,ForeColor=c,AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty,UseMnemonic=false};}
  Button Btn(string caption,Action action,bool primary=false){
   Button b=new Button{Text=caption,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(S(68),S(32)),Padding=P(10,3,10,3),Margin=P(0,3,6,3),Font=normal,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,ForeColor=primary?DeskTheme.Get(cfg.Theme).PrimaryInk:ink,BackColor=primary?mark:panel,UseVisualStyleBackColor=false};
   b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=primary?mark:line; b.Click+=(s,e)=>action();return b;
  }
  void FitCell(Control c){c.Dock=DockStyle.Fill;c.Margin=Padding.Empty;}
  TableLayoutPanel Row(params float[] cols){var t=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=Padding.Empty,ColumnCount=cols.Length,RowCount=1};foreach(float v in cols)t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,v));t.RowStyles.Add(new RowStyle(SizeType.Percent,100));return t;}
  FlowLayoutPanel Actions(){return new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=Padding.Empty,Margin=Padding.Empty,WrapContents=true,AutoScroll=false};}
  void Fire(Action a){if(a!=null)a();}
  static void ClearOwned(Control c){while(c.Controls.Count>0){var old=c.Controls[0]; c.Controls.RemoveAt(0);old.Dispose();}}
  void Build(){
   creating=true;SuspendLayout();try{
    ClearOwned(this); BackColor=paper;ForeColor=ink; metrics.Clear();overview=null;zones=null;rules=null;
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(152)));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(layout);
    var rail=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=P(12,22,12,12),BackColor=panel,ColumnCount=1,RowCount=8};rail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
    int[] hs={28,49,42,42,42,42,-1,46};foreach(int n in hs)rail.RowStyles.Add(new RowStyle(n<0?SizeType.Percent:SizeType.Absolute,n<0?100:S(n)));layout.Controls.Add(rail,0,0);
    var brand=Txt("简境桌面",brandFont,ink);brand.TextAlign=ContentAlignment.MiddleCenter;FitCell(brand);rail.Controls.Add(brand,0,0);
    var by=Txt("J I N G D E S K",small,teal);by.TextAlign=ContentAlignment.MiddleCenter;FitCell(by);rail.Controls.Add(by,0,1);
    string[] names={"工作台","桌面分区","分类规则","偏好设置"}; navButtons=new Button[4];
    for(int i=0;i<names.Length;i++){int g=i;var b=Btn("  "+(i+1).ToString("00")+"   "+names[i],delegate{Go(g);});b.AutoSize=false;b.Dock=DockStyle.Fill;b.Margin=P(0,2,0,2);b.Padding=Padding.Empty;b.TextAlign=ContentAlignment.MiddleLeft;b.FlatAppearance.BorderSize=0;b.Name="nav"+i;b.AccessibleName=names[i];rail.Controls.Add(b,0,i+2);navButtons[i]=b;}
    var foot=Txt(demo?"  演示工作区":"  本地工作区",small,dim);FitCell(foot);rail.Controls.Add(foot,0,7);
    main=new Panel{Dock=DockStyle.Fill,Padding=P(21,14,21,11),Margin=Padding.Empty};layout.Controls.Add(main,1,0);RenderPage();
   }finally{ ResumeLayout(true); creating=false; }
  }
  void Go(int n){if(page==n)return;page=n;RenderPage();} public void ShowPreferences(){Go(3);}
  string[] Titles={"工作台","桌面分区","分类规则","偏好设置"};
  string[] Captions={"你的桌面，一目了然。","管理独立分区、映射文件夹与手动收藏。","按顺序匹配，第一条命中的规则决定分区。","定制显示方式，以及简境桌面在后台的行为。"};
  void RenderPage(){
   main.SuspendLayout();try{
    ClearOwned(main);zones=null;rules=null;overview=null;metrics.Clear();sectionCount=null;
    for(int i=0;i<4;i++){var b=navButtons[i];b.BackColor=(i==page?slab:panel);b.ForeColor=(i==page?teal:dim);b.Font=i==page?bold:normal;}
    var frame=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));frame.RowStyles.Add(new RowStyle(SizeType.Absolute,S(79)));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));frame.RowStyles.Add(new RowStyle(SizeType.Absolute,S(25)));main.Controls.Add(frame);
    var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty};head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));head.RowStyles.Add(new RowStyle(SizeType.Percent,58));head.RowStyles.Add(new RowStyle(SizeType.Percent,42));frame.Controls.Add(head,0,0);
    var title=Txt(Titles[page],big,ink);FitCell(title);head.Controls.Add(title,0,0);
    var cap=Txt(Captions[page],normal,dim);FitCell(cap);head.Controls.Add(cap,0,1);head.SetColumnSpan(cap,2);
    var find=Btn("搜索文件",delegate{Fire(SearchRequested);},true);find.Name="find";find.Anchor=AnchorStyles.Right;head.Controls.Add(find,1,0);
    content=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};frame.Controls.Add(content,0,1);
    status=Txt("",small,dim);FitCell(status);frame.Controls.Add(status,0,2);
    if(page==0)Overview();if(page==1)ZoneList();if(page==2)RuleList();if(page==3)Prefs();UpdateStatus();
   }finally{main.ResumeLayout(true);}
  }
  void UpdateStatus(){if(status!=null)status.Text=(cfg.Watch?"自动刷新已开启":"手动刷新")+"    ·    "+snap.ScanMs+" ms 扫描"+(snap.Errors.Count==0?"":"    ·    "+snap.Errors.Count+" 条读取提示");}
  void ListStyle(ListView v){v.Dock=DockStyle.Fill;v.BackColor=panel;v.ForeColor=ink;v.BorderStyle=BorderStyle.None;v.Font=normal;v.View=View.Details;v.HeaderStyle=ColumnHeaderStyle.Nonclickable;v.FullRowSelect=true;v.HideSelection=false;v.MultiSelect=false;v.Margin=Padding.Empty;v.ShowItemToolTips=true;}
  void AutoCols(ListView v,params int[] weights){Action resize=delegate{int w=Math.Max(0,v.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-2);int used=0;for(int i=0;i<weights.Length;i++){int n=i==weights.Length-1?w-used:(w*weights[i]/100);v.Columns[i].Width=Math.Max(0,n);used+=n;}};v.Resize+=(s,e)=>resize();resize();}
  void Overview(){
   var table=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1,Margin=Padding.Empty};table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   foreach(int n in new[]{91,47,-1,50,30})table.RowStyles.Add(new RowStyle(n<0?SizeType.Percent:SizeType.Absolute,n<0?100:S(n)));content.Controls.Add(table);
   var stats=Row(34,33,33);stats.BackColor=slab;table.Controls.Add(stats,0,0);
   string[] caps={"已索引文件 / 项","活动分区 / 个","已启用规则 / 条"};
   for(int i=0;i<3;i++){var tile=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty,Padding=P(12,6,4,6)};tile.RowStyles.Add(new RowStyle(SizeType.Percent,44));tile.RowStyles.Add(new RowStyle(SizeType.Percent,56));tile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));stats.Controls.Add(tile,i,0);var l=Txt(caps[i],small,dim);FitCell(l);tile.Controls.Add(l,0,0);var val=Txt("—",big,i==0?teal:ink);FitCell(val);tile.Controls.Add(val,0,1);metrics.Add(val);}
   var h=Row(62,38);table.Controls.Add(h,0,1);var h1=Txt("分区一览",bold,ink);FitCell(h1);h.Controls.Add(h1,0,0);sectionCount=Txt("",small,dim);FitCell(sectionCount);sectionCount.TextAlign=ContentAlignment.MiddleRight;h.Controls.Add(sectionCount,1,0);
   overview=new Panel{Dock=DockStyle.Fill,BackColor=panel,Margin=Padding.Empty,Padding=P(9,3,9,3)};table.Controls.Add(overview,0,2);
   var act=Actions();act.Padding=P(0,6,0,0);table.Controls.Add(act,0,3);act.Controls.Add(Btn("管理分区",delegate{Go(1);}));act.Controls.Add(Btn("一键整理",delegate{Fire(RefreshRequested);}));act.Controls.Add(Btn(cfg.ShowZones?"隐藏桌面分区":"显示桌面分区",ToggleZones));act.Controls.Add(Btn("扫描详情",ScanDetails));
   var note=Txt("一键整理：自动分类并收起重复的 Windows 图标，原文件不搬动。",small,dim);FitCell(note);table.Controls.Add(note,0,4);RefreshOverview();
  }
  void ScanDetails(){string msg=snap.Errors.Count==0?"扫描完成，没有读取异常。":String.Join(Environment.NewLine,snap.Errors.Take(15).ToArray())+(snap.Errors.Count>15?"\r\n仅显示前 15 条。":"");MessageBox.Show(this,msg,"扫描详情",MessageBoxButtons.OK,MessageBoxIcon.Information);}
  void RefreshOverview(){if(overview==null||metrics.Count!=3)return;metrics[0].Text=snap.All.Count.ToString("N0");metrics[1].Text=cfg.Zones.Count.ToString();metrics[2].Text=cfg.Rules.Count(r=>r.Enabled).ToString();sectionCount.Text=cfg.ShowZones?"分区可见":"分区已隐藏";
   ListView v=overview.Controls.Count==0?null:overview.Controls[0] as ListView;if(v==null){v=new ListView();ListStyle(v);v.Name="overviewZones";v.HeaderStyle=ColumnHeaderStyle.None;v.Columns.Add("名称");v.Columns.Add("类型");v.Columns.Add("数量");overview.Controls.Add(v); DesignOverviewRows(v);AutoCols(v,50,26,24);v.DoubleClick+=(s,e)=>{if(v.SelectedItems.Count>0)EditZone(v.SelectedItems[0].Tag as ZoneConfig);};}
   FillZones(v,true);
  }
  void DesignOverviewRows(ListView list){
   var heights=new ImageList{ImageSize=new Size(S(1),Math.Min(240,S(42))),ColorDepth=ColorDepth.Depth32Bit};list.SmallImageList=heights;
   list.Disposed+=(s,e)=>heights.Dispose();
   list.OwnerDraw=true;list.DrawItem+=(s,e)=>{};list.DrawSubItem+=(s,e)=>{
    var z=e.Item.Tag as ZoneConfig;if(z==null){e.DrawDefault=true;return;}
    Rectangle r=e.Bounds;bool sel=e.Item.Selected;using(var b=new SolidBrush(sel?slab:panel)){e.Graphics.FillRectangle(b,r);}
    using(var sep=new Pen(line)){e.Graphics.DrawLine(sep,r.X,r.Bottom-1,r.Right,r.Bottom-1);}
    Color tint=teal;try{if(!String.IsNullOrEmpty(z.Accent))tint=C(z.Accent);}catch(ArgumentException){}
    var fmt=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
    if(e.ColumnIndex==0){var a=new Rectangle(r.X+S(6),r.Y+r.Height/2-S(6),S(4),S(12));using(var b=new SolidBrush(tint))e.Graphics.FillRectangle(b,a);var tx=new Rectangle(a.Right+S(9),r.Y,Math.Max(1,r.Right-a.Right-S(12)),r.Height);TextRenderer.DrawText(e.Graphics,z.Title,normal,tx,ink,fmt);}
    else if(e.ColumnIndex==1){TextRenderer.DrawText(e.Graphics,e.SubItem.Text,small,r,dim,fmt);}
    else{int barWidth=Math.Min(S(64),Math.Max(0,r.Width-S(66)));Rectangle bar=new Rectangle(r.X+S(1),r.Y+r.Height/2-S(2),barWidth,Math.Max(2,S(4)));if(barWidth>0){using(var b=new SolidBrush(line))e.Graphics.FillRectangle(b,bar);int n=CountFor(z.Id);if(n>0){float all=Math.Max(1,snap.All.Count);int fill=Math.Max(1,Math.Min(barWidth,(int)Math.Round(barWidth*n/all)));using(var b=new SolidBrush(tint))e.Graphics.FillRectangle(b,new Rectangle(bar.X,bar.Y,fill,bar.Height));}}
    Rectangle tx=new Rectangle(bar.Right+S(4),r.Y,Math.Max(1,r.Right-bar.Right-S(8)),r.Height);TextRenderer.DrawText(e.Graphics,e.SubItem.Text,small,tx,ink,fmt|TextFormatFlags.Right);}
   };
  }
  static string ZoneType(ZoneConfig z){return z.Kind=="folder"?"文件夹映射":z.Kind=="custom"?"手动收藏":"智能分区";}
  int CountFor(string id){List<DeskItem> l;return snap.ByZone.TryGetValue(id??"",out l)?l.Count:0;}
  void FillZones(ListView v,bool simple){object tag=v.SelectedItems.Count==0?null:v.SelectedItems[0].Tag;v.BeginUpdate();try{v.Items.Clear();foreach(var z in cfg.Zones){var i=new ListViewItem(z.Title);i.Tag=z;i.ToolTipText=z.Kind=="folder"?z.FolderPath:z.Title;i.SubItems.Add(ZoneType(z));i.SubItems.Add(CountFor(z.Id)+" 项");if(!simple)i.SubItems.Add(z.Kind=="folder"?z.FolderPath:z.Kind=="custom"?"手动添加引用":"根据分类规则显示");v.Items.Add(i);if(z==tag)i.Selected=true;}}finally{v.EndUpdate();}}
  void ToggleZones(){cfg.ShowZones=!cfg.ShowZones; Fire(cfg.ShowZones?ShowZonesRequested:HideZonesRequested);Fire(Changed);if(!IsDisposed)RenderPage();}
  Panel ListPage(FlowLayoutPanel act,out Panel host,int toolbar){var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,S(toolbar)));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));content.Controls.Add(shell);shell.Controls.Add(act,0,0);host=new Panel{Dock=DockStyle.Fill,BackColor=panel,Padding=P(7),Margin=Padding.Empty};shell.Controls.Add(host,0,1);return host;}
  ZoneConfig SelectedZone(){return zones!=null&&zones.SelectedItems.Count>0?zones.SelectedItems[0].Tag as ZoneConfig:null;}
  void ZoneList(){var a=Actions();Panel host;ListPage(a,out host,46);a.Controls.Add(Btn("+ 新建分区",()=>EditZone(null),true));var ed=Btn("编辑",()=>{var z=SelectedZone();if(z!=null)EditZone(z);});var rm=Btn("移除",RemoveZone);ed.Enabled=rm.Enabled=false;a.Controls.Add(ed);a.Controls.Add(rm);
   zones=new ListView();ListStyle(zones);zones.Name="zoneList";foreach(var h in new[]{"分区名称","类型","数量","来源"})zones.Columns.Add(h);host.Controls.Add(zones);AutoCols(zones,31,19,12,38);zones.SelectedIndexChanged+=(s,e)=>{var z=SelectedZone();ed.Enabled=z!=null;rm.Enabled=z!=null&&!String.Equals(z.Id,"other",StringComparison.OrdinalIgnoreCase)&&!(z.Kind=="desktop"&&cfg.Zones.Count(v=>v.Kind=="desktop")<=1);};zones.DoubleClick+=(s,e)=>{var z=SelectedZone();if(z!=null)EditZone(z);};FillZones(zones,false);
  }
  void RemoveZone(){var z=SelectedZone();if(z==null||String.Equals(z.Id,"other",StringComparison.OrdinalIgnoreCase))return;var other=cfg.Zones.FirstOrDefault(a=>a.Id=="other"&&a.Kind=="desktop"&&a!=z)??cfg.Zones.FirstOrDefault(a=>a.Kind=="desktop"&&a!=z);if(other==null&&z.Kind=="desktop")return;
   bool used=cfg.Rules.Any(x=>x.ZoneId==z.Id);if(used&&other==null)return;
   string msg="移除「"+z.Title+"」？只移除分区及其中的引用，不改动任何原文件。"+(used?"\n指向它的规则将改为「"+other.Title+"」。":"");if(MessageBox.Show(this,msg,"移除分区",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;foreach(var r in cfg.Rules.Where(x=>x.ZoneId==z.Id))r.ZoneId=other.Id;cfg.Zones.Remove(z);NotifyEdited();
  }
  void NotifyEdited(){Fire(Changed);if(!IsDisposed)RenderPage();}
  public void SetConfig(DeskConfig config){if(config==null)return;cfg=config;SetPalette();Build();}
  public void UpdateSnapshot(CatalogSnapshot snapshot){if(snapshot==null||IsDisposed)return;if(InvokeRequired){if(IsHandleCreated)BeginInvoke(new Action<CatalogSnapshot>(UpdateSnapshot),snapshot);return;}snap=snapshot;if(zones!=null)FillZones(zones,false);if(overview!=null)RefreshOverview();UpdateStatus();}
  RuleConfig SelectedRule(){return rules!=null&&rules.SelectedItems.Count>0?rules.SelectedItems[0].Tag as RuleConfig:null;}
  void RuleList(){var a=Actions();Panel host;ListPage(a,out host,46);a.Controls.Add(Btn("+ 添加规则",()=>EditRule(null),true));var ed=Btn("编辑",()=>{var r=SelectedRule();if(r!=null)EditRule(r);});var up=Btn("上移",()=>MoveRule(-1));var down=Btn("下移",()=>MoveRule(1));var rm=Btn("移除",()=>{var r=SelectedRule();if(r!=null&&MessageBox.Show(this,"移除「"+r.Name+"」规则？原文件不受影响。","移除规则",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK){cfg.Rules.Remove(r);NotifyEdited();}});foreach(var b in new[]{ed,up,down,rm}){b.MinimumSize=new Size(S(49),S(32));b.Enabled=false;a.Controls.Add(b);}
   rules=new ListView();ListStyle(rules);rules.Name="ruleList";foreach(var str in new[]{"顺序","规则名称","匹配条件","目标分区","状态"})rules.Columns.Add(str);host.Controls.Add(rules);AutoCols(rules,9,25,34,21,11);
   foreach(var r in cfg.Rules){var z=cfg.Zones.FirstOrDefault(a1=>a1.Id==r.ZoneId);var item=new ListViewItem((rules.Items.Count+1).ToString("00"));item.Tag=r;item.SubItems.Add(r.Name);item.SubItems.Add((r.Kind=="keyword"?"包含 ":r.Kind=="kind"?"类型 ":"扩展名 ")+r.Pattern);item.SubItems.Add(z==null?"未指定":z.Title);item.SubItems.Add(r.Enabled?"启用":"停用");item.ToolTipText=r.Pattern;rules.Items.Add(item);}
   rules.SelectedIndexChanged+=(s,e)=>{var r=SelectedRule();int i=r==null?-1:cfg.Rules.IndexOf(r);ed.Enabled=rm.Enabled=i>=0;up.Enabled=i>0;down.Enabled=i>=0&&i<cfg.Rules.Count-1;};rules.DoubleClick+=(s,e)=>{var r=SelectedRule();if(r!=null)EditRule(r);};}
  void MoveRule(int move){var r=SelectedRule();if(r==null)return;int i=cfg.Rules.IndexOf(r),j=i+move;if(i<0||j<0||j>=cfg.Rules.Count)return;cfg.Rules.RemoveAt(i);cfg.Rules.Insert(j,r);NotifyEdited();if(rules!=null&&rules.Items.Count>j){rules.Items[j].Selected=true;rules.Items[j].EnsureVisible();rules.Focus();}}
  protected override void OnFormClosing(FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}base.OnFormClosing(e);}
  protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing){normal.Dispose();small.Dispose();bold.Dispose();big.Dispose();brandFont.Dispose();}}
 }
}
namespace LiteDesk {
 public sealed partial class DashboardForm {
  TextBox Input(string value){return new TextBox{Text=value??"",Font=normal,BorderStyle=BorderStyle.FixedSingle,BackColor=panel,ForeColor=ink,Dock=DockStyle.Fill,Margin=P(0,5,0,0)};}
  ComboBox Choices(Pick[] options,string selected){var c=new ComboBox{Dock=DockStyle.Fill,Font=normal,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=panel,ForeColor=ink,Margin=P(0,3,0,0)};foreach(var p in options)c.Items.Add(p);int i=Array.FindIndex(options,p=>p.Key==selected);if(c.Items.Count>0)c.SelectedIndex=Math.Max(0,i);return c;}
  static string Choice(ComboBox c){var p=c.SelectedItem as Pick;return p==null?"":p.Key;}
  CheckBox Check(string title,bool value){return new CheckBox{AutoSize=false,Dock=DockStyle.Fill,Checked=value,Text=title,ForeColor=ink,Font=normal,Margin=Padding.Empty,TextAlign=ContentAlignment.MiddleLeft};}
  class Editor {public Form F;public TableLayoutPanel Fields;public FlowLayoutPanel Actions;public Label Err;public int Index;}
  Editor NewEditor(string title,string sub,int rows){
   var ed=new Editor();Rectangle wa=Screen.FromControl(this).WorkingArea;ed.F=new Form{Text=title,Font=normal,StartPosition=FormStartPosition.CenterParent,BackColor=paper,ForeColor=ink,ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.Sizable,AutoScaleMode=AutoScaleMode.None,ClientSize=new Size(Math.Min(S(550),wa.Width-S(20)),Math.Min(S(163+rows*45),wa.Height-S(70)))};
   ed.F.MinimumSize=new Size(Math.Min(S(410),wa.Width),Math.Min(S(335),wa.Height));
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=P(16,8,16,10),Margin=Padding.Empty};
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(48)));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(37)));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,S(44)));ed.F.Controls.Add(layout);
   var intro=Txt(sub,normal,dim);FitCell(intro);layout.Controls.Add(intro,0,0);
   var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};layout.Controls.Add(scroll,0,1);ed.Fields=new TableLayoutPanel{Dock=DockStyle.Top,Height=S(rows*45),RowCount=rows,ColumnCount=2,Margin=Padding.Empty,Padding=P(0,0,3,0)};ed.Fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(88)));ed.Fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<rows;i++)ed.Fields.RowStyles.Add(new RowStyle(SizeType.Absolute,S(45)));scroll.Controls.Add(ed.Fields);ed.Err=Txt("",small,C(dark?"#FFB6A7":"#A53226"));FitCell(ed.Err);ed.Err.AccessibleName="输入提示";layout.Controls.Add(ed.Err,0,2);ed.Actions=Actions();ed.Actions.FlowDirection=FlowDirection.RightToLeft;layout.Controls.Add(ed.Actions,0,3);return ed;
  }
  void Field(Editor ed,string title,Control ctl){var l=Txt(title,normal,dim);FitCell(l);ed.Fields.Controls.Add(l,0,ed.Index);ctl.AccessibleName=title;ed.Fields.Controls.Add(ctl,1,ed.Index++);}
  void EndEditor(Editor ed,Func<string> save){var yes=Btn("保存",delegate{string err=save();if(!String.IsNullOrEmpty(err)){ed.Err.Text=err;return;} ed.F.DialogResult=DialogResult.OK;},true);var no=Btn("取消",delegate{ed.F.DialogResult=DialogResult.Cancel;});no.DialogResult=DialogResult.Cancel;ed.F.AcceptButton=yes;ed.F.CancelButton=no;ed.Actions.Controls.Add(yes);ed.Actions.Controls.Add(no);}
  public void EditZone(ZoneConfig zone){
   if(IsDisposed)return;
   var work=zone??new ZoneConfig{Id=Guid.NewGuid().ToString("N"),Title="",X=100+24*(cfg.Zones.Count%6),Y=110+24*(cfg.Zones.Count%6)};
   var ed=NewEditor(zone==null?"新建分区":"编辑分区","分区只保存引用。文件始终留在原位置。",7);
   using(ed.F){
    var title=Input(work.Title);title.MaxLength=60;title.Name="zoneTitle";Field(ed,"分区名称",title);
    var kind=Choices(new[]{new Pick("desktop","智能分区 · 按规则收纳"),new Pick("folder","文件夹映射 · 显示目录内容"),new Pick("custom","手动收藏 · 自选文件引用")},work.Kind);kind.Enabled=zone==null;Field(ed,"分区类型",kind);
    var frow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};frow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));frow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));var path=Input(work.FolderPath);var browse=Btn("选择…",delegate{using(var f=new FolderBrowserDialog{Description="选择要映射的文件夹（不移动文件）",ShowNewFolderButton=false}){if(Directory.Exists(path.Text))f.SelectedPath=path.Text;if(f.ShowDialog(ed.F)==DialogResult.OK)path.Text=f.SelectedPath;}});frow.Controls.Add(path,0,0);frow.Controls.Add(browse,1,0);Field(ed,"映射路径",frow);
    var colors=new List<Pick>{new Pick("#5CCFC0","薄荷青"),new Pick("#75A9E8","雾蓝"),new Pick("#D9A96F","琥珀"),new Pick("#B5A1DB","淡紫"),new Pick("#DC91A5","玫瑰"),new Pick("#95C981","青苔")};if(!colors.Any(x=>String.Equals(x.Key,work.Accent,StringComparison.OrdinalIgnoreCase)))colors.Insert(0,new Pick(work.Accent,"当前分区颜色"));var accent=Choices(colors.ToArray(),work.Accent);Field(ed,"分区颜色",accent);
    var sort=Choices(new[]{new Pick("name","文件名称"),new Pick("type","文件类型"),new Pick("modified","修改日期"),new Pick("size","文件大小")},work.Sort);Field(ed,"排序方式",sort);
    var view=Choices(new[]{new Pick("grid","网格"),new Pick("list","列表")},work.View);Field(ed,"显示方式",view);
    var collapse=Check("折叠分区内容",work.Collapsed);Field(ed,"展开状态",collapse);Action toggle=delegate{frow.Enabled=Choice(kind)=="folder";};kind.SelectedIndexChanged+=(s,e)=>toggle();toggle();
    EndEditor(ed,delegate{
     string t=title.Text.Trim(),k=Choice(kind),fp=path.Text.Trim();if(t.Length==0)return "请输入分区名称。";if(cfg.Zones.Any(z=>z!=zone&&String.Equals(z.Title,t,StringComparison.OrdinalIgnoreCase)))return "已有同名分区，请换一个名称。";
     if(k=="folder"){try{if(!Path.IsPathRooted(fp)||!Directory.Exists(fp))return "请选择一个可以访问的完整文件夹路径。";fp=Path.GetFullPath(fp);}catch{return "文件夹路径无效。";}}
     work.Title=t;work.Kind=k;work.FolderPath=k=="folder"?fp:"";work.Accent=Choice(accent);work.Sort=Choice(sort);work.View=Choice(view);work.Collapsed=collapse.Checked;if(zone==null)cfg.Zones.Add(work);return null;
    });if(ed.F.ShowDialog(this)==DialogResult.OK)NotifyEdited();
   }
  }
  void EditRule(RuleConfig rule){var targets=cfg.Zones.Where(z=>z.Kind=="desktop").Select(z=>new Pick(z.Id,z.Title)).ToArray();if(targets.Length==0){MessageBox.Show(this,"请先创建一个智能分区。","分类规则");return;}
   var work=rule??new RuleConfig();var ed=NewEditor(rule==null?"添加分类规则":"编辑分类规则","从上向下应用规则。相同文件只匹配第一条启用的规则。",6);
   using(ed.F){
    var name=Input(work.Name);name.MaxLength=60;Field(ed,"规则名称",name);
    var typ=Choices(new[]{new Pick("extension","扩展名"),new Pick("keyword","名称包含"),new Pick("kind","文件类型")},work.Kind);Field(ed,"匹配方式",typ);
    var host=new Panel{Dock=DockStyle.Fill,Padding=P(0,4,0,0),Margin=Padding.Empty};var pat=Input(work.Kind=="kind"?"":work.Pattern);var kinds=Choices(new[]{new Pick("app","应用 / 快捷方式"),new Pick("document","文档"),new Pick("picture","图片"),new Pick("archive","压缩包"),new Pick("media","音频 / 视频"),new Pick("folder","文件夹"),new Pick("other","其他")},work.Pattern);host.Controls.Add(pat);host.Controls.Add(kinds);Field(ed,"匹配条件",host);
    var hint=Txt("",small,dim);FitCell(hint); Field(ed,"填写示例",hint);
    var dest=Choices(targets,work.ZoneId);Field(ed,"目标分区",dest);var enabled=Check("启用此规则",work.Enabled);Field(ed,"状态",enabled);
    Action switcher=delegate{string k=Choice(typ);kinds.Visible=k=="kind";pat.Visible=k!="kind";if(k=="kind")kinds.BringToFront();else pat.BringToFront();hint.Text=k=="kind"?"使用内置文件类型。":k=="extension"?"例如 .txt;.docx;.pdf":"例如 发票（匹配包含该词的文件名）";};typ.SelectedIndexChanged+=(s,e)=>switcher();switcher();
    EndEditor(ed,delegate{var n=name.Text.Trim();string k=Choice(typ),p=k=="kind"?Choice(kinds):pat.Text.Trim();if(n.Length==0)return "请填写规则名称。";if(p.Length==0||p.Length>512)return "请填写匹配条件（最多 512 个字符）。";if(k=="extension"){var parts=p.Split(new[]{';',',',' ','；','，'},StringSplitOptions.RemoveEmptyEntries);if(parts.Length==0||parts.Any(s=>{string t=s.StartsWith("*.")?s.Substring(2):s.TrimStart('.');return t.Length==0||t.Length>30||t.IndexOfAny(new[]{'*','?','/','\\',':','"'})>=0;}))return "扩展名格式无效，例如 .docx;.pdf。";p=String.Join(";",parts);}work.Name=n;work.Kind=k;work.Pattern=p;work.ZoneId=Choice(dest);work.Enabled=enabled.Checked;if(rule==null)cfg.Rules.Add(work);return null;});if(ed.F.ShowDialog(this)==DialogResult.OK)NotifyEdited();
   }
  }
  void Prefs(){
   var sc=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=Padding.Empty};content.Controls.Add(sc);
   var t=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty,Padding=P(3,0,6,5),ColumnCount=1,RowCount=0,BackColor=panel};t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));sc.Controls.Add(t);
   Action<Control,int> add=delegate(Control x,int h){int i=t.RowCount++;t.RowStyles.Add(new RowStyle(SizeType.Absolute,S(h)));t.Controls.Add(x,0,i);};
   var th=SettingRow("界面外观","即时预览，玻璃主题仅桌面分区半透明。");var theme=Choices(DeskTheme.All.Select(p=>new Pick(p.Key,p.Label)).ToArray(),cfg.Theme);theme.Name="theme";theme.AccessibleName="外观主题";theme.DropDownWidth=S(170);theme.Margin=P(6,14,0,0);th.Controls.Add(theme,1,0);theme.SelectedIndexChanged+=(s,e)=>{if(creating||Choice(theme)==cfg.Theme)return;cfg.Theme=Choice(theme);SetPalette();Fire(Changed);if(!IsDisposed)Build();};add(th,63);
   var op=SettingRow("分区透明度","仅桌面收纳分区，越低越透，文字与图标保持可读。");var levels=Choices(new[]{new Pick("0","跟随主题"),new Pick("100","100%"),new Pick("90","90%"),new Pick("80","80%"),new Pick("70","70%"),new Pick("60","60%")},cfg.PanelOpacity.ToString(System.Globalization.CultureInfo.InvariantCulture));levels.Name="panelOpacity";levels.AccessibleName="分区透明度";levels.Margin=P(6,14,0,0);op.Controls.Add(levels,1,0);levels.SelectedIndexChanged+=(s,e)=>{int v;if(creating||!Int32.TryParse(Choice(levels),out v))return;cfg.PanelOpacity=v;Fire(Changed);};add(op,63);
   add(SettingToggle("自动收纳原桌面图标","收纳完整后隐藏重复图标，退出恢复；关闭可保留原图标。","autoCollect",cfg.AutoCollect,delegate(bool b){cfg.AutoCollect=b;if(AutoCollectRequested!=null)AutoCollectRequested(b);Fire(Changed);}),59);
     add(SettingToggle("自动刷新","桌面或映射文件夹有变化时刷新索引。","watch",cfg.Watch,delegate(bool b){cfg.Watch=b;Fire(Changed);UpdateStatus();}),59);
   add(SettingToggle("显示桌面分区","关闭分区时恢复本程序隐藏的原桌面图标。","show",cfg.ShowZones,delegate(bool b){cfg.ShowZones=b;Fire(b?ShowZonesRequested:HideZonesRequested);Fire(Changed);}),59);
   add(SettingToggle("锁定布局","防止误拖动或调整窗口大小。","lock",cfg.LockLayout,delegate(bool b){cfg.LockLayout=b;Fire(Changed);}),59);
   add(SettingToggle("全局快捷键","Ctrl+Alt+Space 打开文件搜索。","keys",cfg.Hotkeys,delegate(bool b){cfg.Hotkeys=b;Fire(Changed);}),59);
   add(SettingToggle("登录时启动","仅当前 Windows 用户，可随时关闭。","startup",cfg.StartWithWindows,delegate(bool b){if(StartupRequested!=null)StartupRequested(b);}),59);
   var settingHeader=Txt("   布局与维护",bold,ink);FitCell(settingHeader);add(settingHeader,43);
   var acts=Actions();acts.Padding=P(8,2,0,0);acts.Controls.Add(Btn("导出布局",()=>Fire(BackupRequested)));acts.Controls.Add(Btn("导入布局",()=>Fire(RestoreRequested)));acts.Controls.Add(Btn("恢复默认",()=>Fire(ResetRequested)));acts.Controls.Add(Btn("退出简境桌面",()=>Fire(ExitRequested)));add(acts,52);
  }
  TableLayoutPanel SettingRow(string title,string desc){var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=P(10,2,8,2),Margin=Padding.Empty};t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(116)));t.RowStyles.Add(new RowStyle(SizeType.Percent,100));var it=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=1,RowCount=2};it.RowStyles.Add(new RowStyle(SizeType.Percent,54));it.RowStyles.Add(new RowStyle(SizeType.Percent,46));var h=Txt(title,bold,ink);FitCell(h);var d=Txt(desc,small,dim);FitCell(d);it.Controls.Add(h,0,0);it.Controls.Add(d,0,1);t.Controls.Add(it,0,0);return t;}
  Control SettingToggle(string title,string desc,string id,bool initial,Action<bool> callback){var t=SettingRow(title,desc);var cb=Check(initial?"已开启":"已关闭",initial);cb.Name=id;cb.AccessibleName=title;cb.Margin=P(12,0,0,0);cb.CheckedChanged+=(s,e)=>{cb.Text=cb.Checked?"已开启":"已关闭";if(!creating)callback(cb.Checked);};t.Controls.Add(cb,1,0);return t;}
 }
}


