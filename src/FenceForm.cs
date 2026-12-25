using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LiteDesk {
 /// <summary>Independent, non-topmost native fence. All file operations are requests to its host.</summary>
 public sealed class FenceForm : Form {
  public ZoneConfig Zone {get; private set;}
  public event Action<ZoneConfig> ZoneChanged, EditRequested, RemoveRequested, RefreshRequested;
  public event Action<DeskItem> OpenRequested, RevealRequested;
  public event Action<ZoneConfig,string[]> PathsDropped;
  public event Action<ZoneConfig,DeskItem> UnpinRequested;
  readonly List<DeskItem> entries=new List<DeskItem>();
  readonly List<DeskItem> sourceEntries=new List<DeskItem>();
  readonly List<string> filterKinds=new List<string>();
  readonly ContextMenuStrip filterMenu=new ContextMenuStrip();
  string filterKind="all",filterQuery="";
  static readonly string[] KindKeys={"all","app","document","picture","folder","archive","media","other"};
  static readonly string[] KindNames={"全部","应用","文档","图片","文件夹","压缩包","影音","其他"};
  bool iconsAttached; int iconRepaintPending;
  readonly ToolTip tip=new ToolTip(); readonly ContextMenuStrip menu=new ContextMenuStrip();
  Font titleFont, textFont, tagFont, smallFont;
  bool dark, locked, ready, draggingThumb, hoverDrop, metricBusy; float scale=1;
  int offset, selected=-1, hover=-1, hoverTool=-1, hoverTip=-99, thumbGrab, wheelRemainder; Point moveAnchor; bool pendingDrag;
  static readonly StringComparer NameComparer=StringComparer.CurrentCultureIgnoreCase;
  Color bg,header,ink,sub,edge,accent,hot,accentPale;
  int P(float n){return (int)Math.Round(n*scale);}
  int HeaderH{get{return P(45);}} int FooterH{get{return P(24);}} int FilterH{get{return P(30);}}
  bool ListMode{get{return Zone!=null && Zone.View=="list";}}
  Rectangle Body{get{return new Rectangle(P(7),HeaderH+FilterH+P(5),Math.Max(1,ClientSize.Width-P(18)),Math.Max(1,ClientSize.Height-HeaderH-FilterH-FooterH-P(9)));}}
  int Columns{get{return ListMode?1:Math.Max(1,Body.Width/Math.Max(1,P(84)));}}
  int RowH{get{return P(ListMode?34:(IsAppZone?84:71));}}
  int MaxOffset{get{return Math.Max(0,((entries.Count+Columns-1)/Columns)*RowH-Body.Height);}}
  int ToolAt(Point p){if(p.Y<0||p.Y>=HeaderH)return -1;return (p.X>=ClientSize.Width-P(36))?1:(p.X>=ClientSize.Width-P(67)?0:-1);}
  [DllImport("user32.dll")]static extern bool ReleaseCapture();
  [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
  protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
  protected override bool ShowWithoutActivation {get{return true;}}
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
  protected override void OnHandleCreated(EventArgs e){
   base.OnHandleCreated(e);
   // Optional Win11 native corner preference; older/layered-window combinations can keep square corners.
   // No window region, alpha mask, per-frame blur or cursor hit-test alteration.
   try{int round=2;DwmSetWindowAttribute(Handle,33,ref round,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  }
  public FenceForm(ZoneConfig zone,string theme,bool isLocked) {
   if(zone==null)throw new ArgumentNullException("zone");Zone=zone;
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=false;StartPosition=FormStartPosition.Manual;
   AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;AllowDrop=true;Text=zone.Title;AccessibleName=zone.Title+" 桌面分区";
   SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
   tip.InitialDelay=550;tip.ReshowDelay=100;tip.AutoPopDelay=5000; 
   titleFont=new Font("Microsoft YaHei UI",10f,FontStyle.Bold);textFont=new Font("Microsoft YaHei UI",8.75f);
   smallFont=new Font("Microsoft YaHei UI",8f);tagFont=new Font("Segoe UI",7f,FontStyle.Bold);
   using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Max(.75f,g.DpiX/96f);
   RebuildKinds();ApplyAppearance(theme,isLocked); Bounds=new Rectangle(zone.X,zone.Y,Math.Max(P(205),zone.Width),zone.Collapsed?HeaderH:Math.Max(P(159),zone.Height));
   MinimumSize=new Size(P(205),zone.Collapsed?HeaderH:P(159));ready=true;
   NativeIcons.Attach();iconsAttached=true;NativeIcons.Changed+=IconReady;
  }
  protected override void Dispose(bool disposing){
   if(disposing){if(iconsAttached){iconsAttached=false;NativeIcons.Changed-=IconReady;NativeIcons.Detach();}tip.Dispose();menu.Dispose();filterMenu.Dispose(); titleFont.Dispose();textFont.Dispose();smallFont.Dispose();tagFont.Dispose();} base.Dispose(disposing);
  }
  void IconReady(){
   if(IsDisposed||Disposing||!IsHandleCreated||System.Threading.Interlocked.Exchange(ref iconRepaintPending,1)!=0)return;
   try{BeginInvoke((MethodInvoker)delegate{System.Threading.Interlocked.Exchange(ref iconRepaintPending,0);if(!IsDisposed&&!Zone.Collapsed)Invalidate(Body);});}
   catch(InvalidOperationException){System.Threading.Interlocked.Exchange(ref iconRepaintPending,0);}
  }
  public void ApplyAppearance(string theme,bool isLocked){
   var p=DeskTheme.Get(theme);dark=p.IsDark;locked=isLocked;
   bg=p.Surface;header=p.Background;edge=p.Edge;ink=p.Ink;sub=p.Muted;hot=p.Soft;
   // A fully hidden diagnostic/benchmark form must remain hidden across appearance changes.
   if(Opacity>0&&Math.Abs(Opacity-p.FenceOpacity)>.005)Opacity=p.FenceOpacity;
   try{accent=ColorTranslator.FromHtml(Zone.Accent);} catch{accent=Color.FromArgb(92,207,192);} if(accent.IsEmpty)accent=Color.FromArgb(92,207,192);
   accentPale=Mix(accent,bg,dark?.25:.15);BackColor=bg;ForeColor=ink;Invalidate();
  }
  static Color Mix(Color a,Color b,double ratio){return Color.FromArgb((int)(a.R*ratio+b.R*(1-ratio)),(int)(a.G*ratio+b.G*(1-ratio)),(int)(a.B*ratio+b.B*(1-ratio)));}
  void Changed(){if(ZoneChanged!=null)ZoneChanged(Zone);}
  public void UpdateItems(IList<DeskItem> items) {
   string saved=(selected>=0&&selected<entries.Count)?entries[selected].Path:null;
   sourceEntries.Clear();if(items!=null)for(int i=0;i<items.Count;i++)if(items[i]!=null)sourceEntries.Add(items[i]);
   RebuildKinds();RebuildEntries();
   SortEntries(); selected=saved==null?-1:entries.FindIndex(delegate(DeskItem item){return string.Equals(item.Path,saved,StringComparison.OrdinalIgnoreCase);});
   hover=-1;hoverTip=-99;tip.SetToolTip(this,null);Text=Zone.Title;offset=Math.Min(MaxOffset,offset);Invalidate();
  }
  bool IsAppZone{get{return AppCategories.IsAppZone(Zone);}}
  bool IsFilesZone{get{return Zone.Kind=="desktop"&&(Zone.Title=="文件资料"||String.Equals(Zone.Id,"docs",StringComparison.OrdinalIgnoreCase));}}
  bool UseCategoryTabs{get{return IsAppZone||IsFilesZone;}}
  string ItemKind(DeskItem item){
   if(IsAppZone)return AppCategories.Resolve(Zone,item);
   if(item.IsDirectory)return "folder";if(IsFilesZone&&item.Kind=="app")return "other";
   for(int i=1;i<KindKeys.Length;i++)if(String.Equals(item.Kind,KindKeys[i],StringComparison.OrdinalIgnoreCase))return KindKeys[i];
   return "other";
  }
  string KindTitle(string kind){if(IsAppZone)return AppCategories.Title(kind);if(IsFilesZone&&kind=="archive")return "压缩";int i=Array.IndexOf(KindKeys,kind);return i<0?KindNames[0]:KindNames[i];}
  void RebuildKinds(){
   var present=new HashSet<string>(StringComparer.Ordinal);foreach(var item in sourceEntries)present.Add(ItemKind(item));
   filterKinds.Clear();filterKinds.Add("all");
   if(IsAppZone){
    foreach(string key in AppCategories.Keys)if(present.Contains(key)||key==filterKind)filterKinds.Add(key);
    foreach(string name in Zone.AppCategories)filterKinds.Add("custom:"+name);
    if(!filterKinds.Contains(filterKind))filterKind="all";
   }else if(IsFilesZone){filterKinds.AddRange(new[]{"folder","document","picture","archive","media","other"});if(!filterKinds.Contains(filterKind))filterKind="all";}else for(int i=1;i<KindKeys.Length;i++)if(present.Contains(KindKeys[i])||filterKind==KindKeys[i])filterKinds.Add(KindKeys[i]);
  }
  bool IsFiltered{get{return filterKind!="all"||filterQuery.Length>0;}}
  string CaptionCount(){return IsFiltered?ShortCount(entries.Count)+"/"+ShortCount(sourceEntries.Count):ShortCount(entries.Count);}
  static string ShortCount(int n){return n>9999?"9999+":n.ToString();}
  void RebuildEntries(){
   entries.Clear();foreach(var item in sourceEntries)
    if((filterKind=="all"||ItemKind(item)==filterKind)&&(filterQuery.Length==0||(item.Name??"").IndexOf(filterQuery,StringComparison.CurrentCultureIgnoreCase)>=0))entries.Add(item);
  }
  void SetFilter(string kind,string query){
   if(IsAppZone?(kind!="all"&&!AppCategories.IsKey(Zone,kind)):Array.IndexOf(KindKeys,kind)<0)kind="all";query=(query??"").Trim();
   if(kind==filterKind&&query==filterQuery)return;
   var old=selected>=0&&selected<entries.Count?entries[selected]:null;
   filterKind=kind;filterQuery=query;RebuildKinds();RebuildEntries();SortEntries();
   selected=old==null?-1:entries.IndexOf(old);hover=-1;hoverTip=-99;tip.SetToolTip(this,null);offset=0;Invalidate();
  }
  int TabWidth(string kind){
   if(IsAppZone){if(kind=="+")return P(27);if(kind=="more")return P(43);return P(Math.Max(38,Math.Min(104,KindTitle(kind).Length*13+13)));}
   if(IsFilesZone)return P(kind=="more"?43:kind=="folder"?49:36);return P(KindTitle(kind).Length>2?58:42);
  }
  List<string> AppTabKeys(){
   var tabs=new List<string>();int avail=SearchBounds.Left-P(9);
   if(avail<P(170))return tabs;
   int plus=IsAppZone?TabWidth("+"):0;int used=0,total=plus;foreach(string key in filterKinds)total+=TabWidth(key);
   bool more=total>avail;int room=avail-plus-(more?TabWidth("more"):0);
   foreach(string key in filterKinds){int w=TabWidth(key);if(used+w>room)break;tabs.Add(key);used+=w;}
   // Keep a selected hidden category visible by replacing the last ordinary tab.
   if(filterKind!="all"&&!tabs.Contains(filterKind)&&tabs.Count>1){
    string last=tabs[tabs.Count-1];if(used-TabWidth(last)+TabWidth(filterKind)<=room)tabs[tabs.Count-1]=filterKind;
   }
   if(more)tabs.Add("more");if(IsAppZone)tabs.Add("+");return tabs;
  }
  Rectangle AppTabBounds(List<string> tabs,int index){
   if(index<0||index>=tabs.Count)return Rectangle.Empty;
   int x=P(7);for(int i=0;i<index;i++)x+=TabWidth(tabs[i]);
   return new Rectangle(x,HeaderH+P(3),TabWidth(tabs[index])-P(2),FilterH-P(6));
  }
  Rectangle SearchBounds{get{int right=IsFilesZone?85:105;return new Rectangle(Math.Max(P(90),ClientSize.Width-P(right)),HeaderH+P(3),Math.Min(P(right-7),ClientSize.Width-P(97)),FilterH-P(6));}}
  bool CompactFilter{get{if(UseCategoryTabs)return SearchBounds.Left-P(9)<P(170);int width=0;foreach(string kind in filterKinds)width+=TabWidth(kind);return width+P(6)>SearchBounds.Left;}}
  Rectangle FilterBounds(int index){
   int x=P(7);if(CompactFilter)return index==0?new Rectangle(x,HeaderH+P(3),Math.Max(P(40),SearchBounds.Left-x-P(3)),FilterH-P(6)):Rectangle.Empty;
   if(UseCategoryTabs){var tabs=AppTabKeys();return index>=0&&index<filterKinds.Count?AppTabBounds(tabs,tabs.IndexOf(filterKinds[index])):Rectangle.Empty;}for(int i=0;i<index;i++)x+=TabWidth(filterKinds[i]);
   return new Rectangle(x,HeaderH+P(3),TabWidth(filterKinds[index])-P(2),FilterH-P(6));
  }
  void PaintFilters(Graphics g){
   var sr=SearchBounds;FillRound(g,sr,P(5),filterQuery.Length>0?accentPale:hot);
   int x=sr.Left+P(9),y=sr.Top+sr.Height/2;using(var pen=new Pen(sub,Math.Max(1,P(1)))){g.DrawEllipse(pen,x,y-P(5),P(8),P(8));g.DrawLine(pen,x+P(7),y+P(2),x+P(11),y+P(6));}
   Txt(g,filterQuery.Length>0?filterQuery:"搜索",smallFont,new Rectangle(x+P(17),sr.Y,Math.Max(1,sr.Right-x-P(21)),sr.Height),filterQuery.Length>0?ink:sub,false);
   if(UseCategoryTabs&&!CompactFilter){
    var tabs=AppTabKeys();
    for(int i=0;i<tabs.Count;i++){string key=tabs[i];var r=AppTabBounds(tabs,i);bool active=key==filterKind;
     if(active||key=="+")FillRound(g,r,P(4),active?accentPale:hot);
     Txt(g,key=="+"?"+":key=="more"?"更多 ▾":KindTitle(key),smallFont,r,active?ink:sub,true);
    }
    return;
   }
   int count=CompactFilter?1:filterKinds.Count;
   for(int i=0;i<count;i++){
    string kind=CompactFilter?filterKind:filterKinds[i];var r=FilterBounds(i);bool active=kind==filterKind;
    if(active||CompactFilter)FillRound(g,r,P(4),active?accentPale:hot);
    Txt(g,KindTitle(kind)+(CompactFilter?"  ▾":""),smallFont,r,active?ink:sub,true);
   }
  }
  void ShowFilterMenu(Point location,bool search){
   for(int i=filterMenu.Items.Count-1;i>=0;i--)filterMenu.Items[i].Dispose();
   if(search){
    var label=new ToolStripLabel("按文件名筛选");filterMenu.Items.Add(label);
    var box=new ToolStripTextBox();box.AutoSize=false;box.Width=P(160);box.Text=filterQuery;
    box.TextChanged+=delegate{SetFilter(filterKind,box.Text);};
    box.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Escape){e.Handled=true;e.SuppressKeyPress=true;filterMenu.Close();Focus();}};
    filterMenu.Items.Add(box);var clear=filterMenu.Items.Add("清除搜索");clear.Click+=delegate{SetFilter(filterKind,"");};
    var reset=filterMenu.Items.Add("恢复全部");reset.Click+=delegate{SetFilter("all","");};
    filterMenu.Show(this,location);box.Focus();box.SelectAll();
   }else{
    foreach(string kind in filterKinds){string k=kind;var item=new ToolStripMenuItem(KindTitle(k)){Checked=k==filterKind};item.Click+=delegate{SetFilter(k,filterQuery);};filterMenu.Items.Add(item);}
    if(IsAppZone){
     filterMenu.Items.Add(new ToolStripSeparator());var create=filterMenu.Items.Add("+ 新建分类");
     create.Click+=delegate{BeginInvoke((MethodInvoker)delegate{ShowAppCategoryEditor(location);});};
    }
    if(IsFiltered){filterMenu.Items.Add(new ToolStripSeparator());var reset=filterMenu.Items.Add("恢复全部");reset.Click+=delegate{SetFilter("all","");};}
    filterMenu.Show(this,location);
   }
  }
  bool CreateAppCategory(string name){
   if(!AppCategories.Add(Zone,name))return false;
   RebuildKinds();SetFilter("custom:"+name.Trim(),"");Changed();return true;
  }
  bool DeleteAppCategory(string key){
   if(!AppCategories.Remove(Zone,key))return false;
   if(filterKind==key)SetFilter("all",filterQuery);else{RebuildKinds();RebuildEntries();SortEntries();selected=-1;offset=0;Invalidate();}
   Changed();return true;
  }
  void AssignAppCategory(DeskItem item,string key){
   if(!AppCategories.Assign(Zone,item.Path,key))return;
   RebuildKinds();RebuildEntries();SortEntries();selected=entries.FindIndex(x=>String.Equals(x.Path,item.Path,StringComparison.OrdinalIgnoreCase));offset=Math.Min(offset,MaxOffset);Invalidate();Changed();
  }
  void ShowAppCategoryEditor(Point location){
   if(!IsAppZone)return;
   for(int i=filterMenu.Items.Count-1;i>=0;i--)filterMenu.Items[i].Dispose();
   var title=new ToolStripLabel("新建应用分类（1 到 16 字）");filterMenu.Items.Add(title);
   var box=new ToolStripTextBox(){AutoSize=false,Width=P(165),MaxLength=AppCategories.MaxName};filterMenu.Items.Add(box);
   var submit=filterMenu.Items.Add("创建");
   Action create=delegate{if(CreateAppCategory(box.Text))filterMenu.Close();else title.Text="名称重复或无效，请修改";};
   submit.Click+=delegate{create();};box.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.Handled=true;e.SuppressKeyPress=true;create();}};
   filterMenu.Show(this,location);box.Focus();
  }
  int CompareItems(DeskItem a, DeskItem b){
   int c=0; if(Zone.Sort=="modified"||Zone.Sort=="date"||Zone.Sort=="time")c=b.ModifiedUtc.CompareTo(a.ModifiedUtc);
   else if(Zone.Sort=="type"||Zone.Sort=="kind") c=StringComparer.OrdinalIgnoreCase.Compare(a.Extension,b.Extension);
   else if(Zone.Sort=="size")c=b.Size.CompareTo(a.Size);
   if(c==0)c=NameComparer.Compare(a.Name,b.Name);if(c==0)c=StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path);return c;}
  void SortEntries(){for(int i=1;i<entries.Count;i++) if(CompareItems(entries[i-1],entries[i])>0){entries.Sort(CompareItems);return;}}
  public void SetView(string view){if(view!="grid"&&view!="list"||Zone.View==view)return;Zone.View=view;offset=0;Invalidate();Changed();}
  public void SetSort(string sort){if(sort!="name"&&sort!="modified"&&sort!="type"&&sort!="size"||Zone.Sort==sort)return;
   var old=selected>=0&&selected<entries.Count?entries[selected]:null;Zone.Sort=sort;SortEntries();selected=old==null?-1:entries.IndexOf(old);offset=0;Invalidate();Changed();}
  internal void ResetForCollection(){if(Zone.Collapsed)ToggleCollapse();SetFilter("all","");}
    public void ToggleCollapse(){
   bool collapse=!Zone.Collapsed;if(collapse && !metricBusy)Zone.Height=Height;
   Zone.Collapsed=collapse;MinimumSize=new Size(P(205),collapse?HeaderH:P(159));Height=collapse?HeaderH:Math.Max(P(159),Zone.Height);Invalidate();Changed();}
  static GraphicsPath Round(Rectangle r,int radius){var p=new GraphicsPath();if(r.Width<3||r.Height<3||radius<1){p.AddRectangle(r);return p;}
   int d=Math.Min(radius*2,Math.Min(r.Width,r.Height));p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  static void FillRound(Graphics g,Rectangle r,int radius,Color c){using(var p=Round(r,radius))using(var b=new SolidBrush(c))g.FillPath(b,p);}
  static void Txt(Graphics g,string s,Font f,Rectangle r,Color c,bool center){if(r.Width<=0||r.Height<=0)return;
   TextRenderer.DrawText(g,s??"",f,r,c,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));}
  static void Line(Graphics g,Color c,float width,int x1,int y1,int x2,int y2){using(var p=new Pen(c,width)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLine(p,x1,y1,x2,y2);}}
  protected override void OnPaint(PaintEventArgs e) {
   base.OnPaint(e); if(Zone==null)return;var g=e.Graphics;g.Clear(bg);g.SmoothingMode=SmoothingMode.AntiAlias;int w=ClientSize.Width,h=ClientSize.Height;
   using(var b=new SolidBrush(header))g.FillRectangle(b,1,1,w-2,HeaderH-1);
   int baseY=HeaderH/2;
   FillRound(g,new Rectangle(P(12),baseY-P(9),P(4),P(18)),P(2),accent);
   string count=CaptionCount();int badgeW=Math.Max(P(20),TextRenderer.MeasureText(g,count,tagFont,Size.Empty,TextFormatFlags.NoPadding).Width+P(11));
   int left=P(25),right=w-P(67),titleW=Math.Min(Math.Max(1,right-left-badgeW-P(12)),TextRenderer.MeasureText(g,Zone.Title??"",titleFont,Size.Empty,TextFormatFlags.NoPadding).Width+P(2));
   Txt(g,Zone.Title,titleFont,new Rectangle(left,0,titleW,HeaderH),ink,false);
   var badge=new Rectangle(left+titleW+P(5),baseY-P(8),badgeW,P(16));FillRound(g,badge,P(6),hot);Txt(g,count,tagFont,badge,sub,true);
   int cx=w-P(52),mx=w-P(19);
   if(hoverTool>=0){int x=hoverTool==0?cx:mx;FillRound(g,new Rectangle(x-P(12),baseY-P(12),P(24),P(24)),P(5),hot);}
   int sy=Zone.Collapsed?1:-1;Line(g,sub,P(1),cx-P(4),baseY-sy*P(2),cx,baseY+sy*P(2));Line(g,sub,P(1),cx,baseY+sy*P(2),cx+P(4),baseY-sy*P(2));
   using(var b=new SolidBrush(sub)) for(int i=-1;i<=1;i++)g.FillEllipse(b,mx+i*P(4)-P(1),baseY-P(1),Math.Max(2,P(2)),Math.Max(2,P(2)));
   if(!Zone.Collapsed){
    Line(g,edge,1,1,HeaderH,w-2,HeaderH);PaintFilters(g);var body=Body;var state=g.Save();g.SetClip(body);int col=Columns;
    int start=offset/RowH; int end=Math.Min((entries.Count+col-1)/col,(offset+body.Height)/RowH+1);
    for(int row=start;row<end;row++)for(int j=0;j<col;j++){
     int idx=row*col+j;if(idx>=entries.Count)break;PaintItem(g,entries[idx],Cell(idx),idx==selected,idx==hover);}
    if(entries.Count==0){
     int cy=body.Top+body.Height/2; Txt(g,IsFiltered?"没有符合的项目":"拖入文件或文件夹",textFont,new Rectangle(body.X,cy-P(20),body.Width,P(23)),ink,true);
     Txt(g,IsFiltered?(IsAppZone&&filterKind.StartsWith("custom:")?"右击应用，归入此分类":"更改分类或清除搜索"):"仅添加引用，原文件留在原处",smallFont,new Rectangle(body.X,cy+P(4),body.Width,P(20)),sub,true);
    }
    g.Restore(state);if(MaxOffset>0){var th=Thumb;FillRound(g,th,P(2),Mix(sub,bg,.64));}
    var footer=new Rectangle(P(12),h-FooterH,w-P(26),FooterH-P(1));
    Txt(g,(Zone.Kind=="folder"?"映射文件夹":(Zone.Kind=="manual"?"手动分区":"桌面分区"))+"  /  "+(ListMode?"列表":"图标"),smallFont,footer,sub,false);
    if(!locked){Line(g,edge,1,w-P(11),h-P(4),w-P(4),h-P(11));Line(g,edge,1,w-P(7),h-P(4),w-P(4),h-P(7));}
   }
   using(var pen=new Pen(hoverDrop?accent:edge,hoverDrop?P(3):1))g.DrawRectangle(pen,0,0,Math.Max(1,w-1),Math.Max(1,h-1));
  }
  Rectangle Cell(int idx){var b=Body;int cols=Columns,col=idx%cols;int left=b.Left+col*b.Width/cols, right=b.Left+(col+1)*b.Width/cols;
   return new Rectangle(left,b.Top+(idx/cols)*RowH-offset,right-left,RowH);}
  int IndexAt(Point pt){var b=Body;if(Zone.Collapsed||!b.Contains(pt))return -1;int idx=((pt.Y-b.Y+offset)/RowH)*Columns+Math.Min(Columns-1,(pt.X-b.X)*Columns/b.Width);return idx<entries.Count?idx:-1;}
  Rectangle Thumb{get{var b=Body;int h=Math.Min(b.Height,Math.Max(P(22),(int)((long)b.Height*b.Height/(b.Height+(long)MaxOffset))));
   return new Rectangle(ClientSize.Width-P(6),b.Top+(MaxOffset==0?0:(int)((long)offset*(b.Height-h)/MaxOffset)),P(3),h);}}
  void PaintItem(Graphics g,DeskItem it,Rectangle cell,bool isSel,bool isHot) {
   cell.Inflate(-P(2),-P(2)); if(isSel||isHot)FillRound(g,cell,P(5),isSel?accentPale:hot);
   int iconSize=P(ListMode?22:32),left=ListMode?cell.Left+P(6):cell.Left+(cell.Width-iconSize)/2,top=ListMode?cell.Top+(cell.Height-iconSize)/2:cell.Top+P(6);
   var iconRect=new Rectangle(left,top,iconSize,iconSize);
   if(!NativeIcons.TryPaint(g,it,iconRect))DrawGlyph(g,it,iconRect);
   else if(it.IsPinned)using(var b=new SolidBrush(accent))g.FillEllipse(b,iconRect.Right-P(5),iconRect.Top-P(1),P(6),P(6));
   var title=ListMode?new Rectangle(left+iconSize+P(9),cell.Top,Math.Max(1,cell.Right-(left+iconSize+P(9))-P(9)),cell.Height):new Rectangle(cell.X+P(2),top+iconSize+P(3),Math.Max(1,cell.Width-P(4)),P(22));
   string caption=it.Name??"";if(IsAppZone&&it.Kind=="app"&&!it.IsDirectory&&!String.IsNullOrEmpty(it.Extension)&&caption.EndsWith(it.Extension,StringComparison.OrdinalIgnoreCase))caption=caption.Substring(0,caption.Length-it.Extension.Length);
   if(IsAppZone&&!ListMode){title.Height=Math.Max(1,cell.Bottom-title.Top);TextRenderer.DrawText(g,caption,textFont,title,ink,TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter);}
   else Txt(g,caption,textFont,title,ink,!ListMode);
  }
  void DrawGlyph(Graphics g,DeskItem it,Rectangle r){
   string ext=(it.Extension??"").TrimStart('.').ToUpperInvariant();
   Color hue; string mark=ext==""?"•":ext.Substring(0,Math.Min(3,ext.Length));if(it.IsDirectory){hue=Color.FromArgb(226,170,88);mark="";}
   else if(ext=="PDF"){hue=Color.FromArgb(224,130,125);}
   else if(ext=="JPG"||ext=="JPEG"||ext=="PNG"||ext=="WEBP"||ext=="GIF"){hue=Color.FromArgb(103,181,165);mark="";}
   else if(ext=="ZIP"||ext=="RAR"||ext=="7Z"){hue=Color.FromArgb(178,147,210);}
   else if(ext=="XLSX"||ext=="XLS"||ext=="CSV"){hue=Color.FromArgb(109,177,136);}
   else {hue=Color.FromArgb(113,167,207);}
   var glyph=dark?Mix(hue,Color.White,.92):Mix(hue,Color.FromArgb(10,24,43),.58);var pale=Mix(hue,bg,dark?.21:.16);
   FillRound(g,r,P(6),pale);int mid=r.Left+r.Width/2,cy=r.Top+r.Height/2;
   if(it.IsDirectory){int aw=(int)(r.Width*.63), ah=(int)(r.Height*.40);int x=mid-aw/2,y=cy-ah/2;
    FillRound(g,new Rectangle(x,y-P(2),aw/2,P(6)),P(2),glyph);FillRound(g,new Rectangle(x,y,aw,ah),P(2),glyph);}
   else if(mark==""){int w=r.Width/2;using(var p=new Pen(glyph,Math.Max(1,P(1)))){g.DrawRectangle(p,mid-w/2,cy-w/2,w,w);g.DrawLines(p,new[]{new Point(mid-w/2+1,cy+w/2-1),new Point(mid,cy),new Point(mid+w/4,cy+w/4),new Point(mid+w/2-1,cy)});} }
   else if(r.Width<P(28)&&mark.Length>2)Txt(g,mark.Substring(0,2),tagFont,r,glyph,true);else Txt(g,mark,tagFont,r,glyph,true);
   if(it.IsPinned)using(var b=new SolidBrush(accent))g.FillEllipse(b,r.Right-P(5),r.Top-P(1),P(6),P(6));
  }
  void ScrollTo(int n){int v=Math.Max(0,Math.Min(MaxOffset,n));if(v!=offset){offset=v;hover=-1;tip.SetToolTip(this,null);hoverTip=-99;Invalidate();}}
  protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);if(!Zone.Collapsed){
   wheelRemainder+=e.Delta;int steps=wheelRemainder/120;wheelRemainder-=120*steps;int lines=SystemInformation.MouseWheelScrollLines;
   int delta=(lines<0)?Math.Max(RowH,Body.Height-RowH):Math.Max(0,lines)*Math.Max(1,P(14));ScrollTo(offset-steps*delta);}}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();int tool=ToolAt(e.Location);
   if(e.Y<HeaderH){if(tool==0){ToggleCollapse();return;}if(tool==1){ContextAt(e.Location,-1);return;}if(!locked){pendingDrag=true;moveAnchor=PointToScreen(e.Location);Capture=true;}return;}
   if(!Zone.Collapsed&&e.Y<HeaderH+FilterH){
    if(SearchBounds.Contains(e.Location)){ShowFilterMenu(new Point(SearchBounds.Left,SearchBounds.Bottom),true);return;}
    if(UseCategoryTabs&&!CompactFilter){
     var tabs=AppTabKeys();for(int i=0;i<tabs.Count;i++)if(AppTabBounds(tabs,i).Contains(e.Location)){
      string key=tabs[i];var r=AppTabBounds(tabs,i);
      if(key=="+")ShowAppCategoryEditor(new Point(r.Left,r.Bottom));
      else if(key=="more")ShowFilterMenu(new Point(r.Left,r.Bottom),false);
      else SetFilter(key,filterQuery);return;
     }return;
    }
    int count=CompactFilter?1:filterKinds.Count;
    for(int i=0;i<count;i++)if(FilterBounds(i).Contains(e.Location)){
     if(CompactFilter)ShowFilterMenu(new Point(FilterBounds(i).Left,FilterBounds(i).Bottom),false);
     else SetFilter(filterKinds[i],filterQuery);return;
    }return;
   }
   if(MaxOffset>0&&e.X>=ClientSize.Width-P(10)&&e.Y>=Body.Top&&e.Y<Body.Bottom){var t=Thumb;
    if(e.Y<t.Top||e.Y>=t.Bottom)ScrollTo(offset+(e.Y<t.Top?-1:1)*Body.Height);else{thumbGrab=e.Y-t.Top;draggingThumb=true;Capture=true;}return;}
   selected=IndexAt(e.Location);Invalidate();
  }
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Right){int idx=IndexAt(e.Location);selected=idx;Invalidate();ContextAt(e.Location,idx);}
   if(e.Button==MouseButtons.Left){pendingDrag=false;draggingThumb=false;Capture=false;}}
  protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){draggingThumb=false;pendingDrag=false;}}
  protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);
   if(pendingDrag&&!locked){var now=PointToScreen(e.Location);if(Math.Abs(now.X-moveAnchor.X)>=SystemInformation.DragSize.Width/2||Math.Abs(now.Y-moveAnchor.Y)>=SystemInformation.DragSize.Height/2){
    pendingDrag=false;Capture=false;ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);SaveBounds();return;}}
   if(draggingThumb){var b=Body;int denom=b.Height-Thumb.Height;if(denom>0)ScrollTo((int)((long)(e.Y-thumbGrab-b.Top)*MaxOffset/denom));return;}
   var hit=IndexAt(e.Location);int t=ToolAt(e.Location);if(hit!=hover||t!=hoverTool){hover=hit;hoverTool=t;Invalidate();}
   int key=t>=0?-4-t:hit;if(key!=hoverTip){hoverTip=key;tip.SetToolTip(this,t==0?(Zone.Collapsed?"展开分区":"折叠分区"):t==1?"分区选项":hit>=0?entries[hit].Name+"\n"+entries[hit].Path:null);}
  }
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;hoverTool=-1;hoverTip=-99;Invalidate();}
  protected override void OnMouseDoubleClick(MouseEventArgs e){base.OnMouseDoubleClick(e);if(e.Button!=MouseButtons.Left)return;
   if(e.Y<HeaderH&&ToolAt(e.Location)<0){pendingDrag=false;Capture=false;ToggleCollapse();return;}int hit=IndexAt(e.Location);if(hit>=0&&OpenRequested!=null)OpenRequested(entries[hit]);}
  void ActionItem(string title,Action action,bool enabled){var i=menu.Items.Add(title); i.Enabled=enabled;i.Click+=delegate{action();};}
  void Options(ToolStripMenuItem parent,string title,string value,bool view){var mi=new ToolStripMenuItem(title);
   mi.Checked=(view?Zone.View:Zone.Sort)==value;mi.Click+=delegate{if(view)SetView(value);else SetSort(value);};parent.DropDownItems.Add(mi);}
  void ContextAt(Point p,int index){BuildMenu(index);menu.Show(this,p);}
  void BuildMenu(int index){
   // Items own event closures; disposing them avoids retaining stale DeskItem lists.
   for(int k=menu.Items.Count-1;k>=0;k--) menu.Items[k].Dispose(); var item=(index>=0&&index<entries.Count)?entries[index]:null;
   if(item!=null){ActionItem("打开",delegate{if(OpenRequested!=null)OpenRequested(item);},true);ActionItem("在文件夹中显示",delegate{if(RevealRequested!=null)RevealRequested(item);},true);if(item.IsPinned)ActionItem("取消固定（保留文件）",delegate{if(UnpinRequested!=null)UnpinRequested(Zone,item);},true);
    if(IsAppZone){var assign=new ToolStripMenuItem("归入分类");
     var auto=new ToolStripMenuItem("自动分类"){Checked=!Zone.AppOverrides.ContainsKey(item.Path)};auto.Click+=delegate{AssignAppCategory(item,null);};assign.DropDownItems.Add(auto);assign.DropDownItems.Add(new ToolStripSeparator());
     foreach(string key in AppCategories.Keys){string k=key;var mi=new ToolStripMenuItem(KindTitle(k)){Checked=ItemKind(item)==k&&Zone.AppOverrides.ContainsKey(item.Path)};mi.Click+=delegate{AssignAppCategory(item,k);};assign.DropDownItems.Add(mi);}
     foreach(string name in Zone.AppCategories){string k="custom:"+name;var mi=new ToolStripMenuItem(name){Checked=ItemKind(item)==k};mi.Click+=delegate{AssignAppCategory(item,k);};assign.DropDownItems.Add(mi);}
     menu.Items.Add(assign);
    }
    menu.Items.Add(new ToolStripSeparator());}
   ActionItem(Zone.Collapsed?"展开分区":"折叠分区",ToggleCollapse,true);
   var view=new ToolStripMenuItem("显示方式");Options(view,"图标","grid",true);Options(view,"列表","list",true);menu.Items.Add(view);
   var sort=new ToolStripMenuItem("排序");Options(sort,"名称 A → Z","name",false);Options(sort,"最近修改","modified",false);Options(sort,"文件类型","type",false);Options(sort,"文件大小","size",false);menu.Items.Add(sort);
   var filters=new ToolStripMenuItem("分类筛选");foreach(string kind in filterKinds){string k=kind;var mi=new ToolStripMenuItem(KindTitle(k)){Checked=k==filterKind};mi.Click+=delegate{SetFilter(k,filterQuery);};filters.DropDownItems.Add(mi);}menu.Items.Add(filters);
   if(IsAppZone){
    ActionItem("新建应用分类…",delegate{if(Zone.Collapsed)ToggleCollapse();BeginInvoke((MethodInvoker)delegate{ShowAppCategoryEditor(new Point(P(7),HeaderH+FilterH));});},true);
    if(Zone.AppCategories.Count>0){var remove=new ToolStripMenuItem("删除自定义分类（保留应用）");foreach(string name in Zone.AppCategories){string key="custom:"+name;var mi=new ToolStripMenuItem(name);mi.Click+=delegate{DeleteAppCategory(key);};remove.DropDownItems.Add(mi);}menu.Items.Add(remove);}
   }
   ActionItem("搜索文件名",delegate{if(Zone.Collapsed)ToggleCollapse();BeginInvoke((MethodInvoker)delegate{ShowFilterMenu(new Point(SearchBounds.Left,SearchBounds.Bottom),true);});},true);
   if(IsFiltered)ActionItem("清除筛选",delegate{SetFilter("all","");},true);
   menu.Items.Add(new ToolStripSeparator()); ActionItem("刷新分区",delegate{if(RefreshRequested!=null)RefreshRequested(Zone);},true);
   ActionItem("编辑分区…",delegate{if(EditRequested!=null)EditRequested(Zone);},true);
   ActionItem("移除分区（保留文件）…",delegate{if(RemoveRequested!=null)RemoveRequested(Zone);},true);
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
   if(keyData==Keys.Apps||keyData==(Keys.Shift|Keys.F10)){ContextAt(new Point(P(12),HeaderH),selected);return true;}
   if(keyData==Keys.F5){if(RefreshRequested!=null)RefreshRequested(Zone);return true;}if(Zone.Collapsed)return base.ProcessCmdKey(ref msg,keyData);
   if(keyData==(Keys.Control|Keys.F)){ShowFilterMenu(new Point(SearchBounds.Left,SearchBounds.Bottom),true);return true;}
   if(keyData==Keys.Escape&&IsFiltered){SetFilter("all","");return true;}
   if(keyData==Keys.Enter&&selected>=0){if(OpenRequested!=null)OpenRequested(entries[selected]);return true;}
   int n=selected;if(keyData==Keys.Right)n++;else if(keyData==Keys.Left)n--;else if(keyData==Keys.Down)n+=Columns;else if(keyData==Keys.Up)n-=Columns;
   else if(keyData==Keys.Home)n=0;else if(keyData==Keys.End)n=entries.Count-1;else if(keyData==Keys.PageDown)n+=Columns*Math.Max(1,Body.Height/RowH);else if(keyData==Keys.PageUp)n-=Columns*Math.Max(1,Body.Height/RowH);else return base.ProcessCmdKey(ref msg,keyData);
   if(entries.Count!=0){if(selected<0&&keyData!=Keys.End)n=0;selected=Math.Max(0,Math.Min(entries.Count-1,n));int y=(selected/Columns)*RowH;
    if(y<offset)ScrollTo(y);else if(y+RowH>offset+Body.Height)ScrollTo(y+RowH-Body.Height);Invalidate();}return true;
  }
  protected override void OnDragEnter(DragEventArgs e){base.OnDragEnter(e);hoverDrop=e.Data!=null&&e.Data.GetDataPresent(DataFormats.FileDrop);
   e.Effect=hoverDrop?((e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:(e.AllowedEffect&DragDropEffects.Copy)):DragDropEffects.None;Invalidate();}
  protected override void OnDragLeave(EventArgs e){base.OnDragLeave(e);hoverDrop=false;Invalidate();}
  protected override void OnDragDrop(DragEventArgs e){base.OnDragDrop(e);hoverDrop=false;Invalidate();if(e.Data==null||!e.Data.GetDataPresent(DataFormats.FileDrop))return;
   var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null&&paths.Length>0&&PathsDropped!=null)PathsDropped(Zone,paths);}
  void SaveBounds(){if(!ready||locked||metricBusy)return;var now=Bounds;int h=Zone.Collapsed?Zone.Height:now.Height;
   if(now.X!=Zone.X||now.Y!=Zone.Y||now.Width!=Zone.Width||Zone.Height!=h){Zone.X=now.X;Zone.Y=now.Y;Zone.Width=now.Width;Zone.Height=h;Changed();}}
  protected override void WndProc(ref Message m){
   if(m.Msg==0x84&&ready&&!locked&&!Zone.Collapsed){long q=m.LParam.ToInt64();var p=PointToClient(new Point((short)(q&65535),(short)((q>>16)&65535)));int pad=Math.Max(3,P(4));
    bool l=p.X<pad,r=p.X>=ClientSize.Width-pad,t=p.Y<pad,b=p.Y>=ClientSize.Height-pad;int h=0;
    if(t)h=l?13:r?14:12;else if(b)h=l?16:r?17:15;else if(l)h=10;else if(r)h=11;if(h!=0){m.Result=(IntPtr)h;return;}}
   if(m.Msg==0x02E0&&ready){metricBusy=true;try{int dpi=(int)(m.WParam.ToInt64()&65535);if(dpi>0)scale=dpi/96f;
     base.WndProc(ref m); MinimumSize=new Size(P(205),Zone.Collapsed?HeaderH:P(159));if(Zone.Collapsed)Height=HeaderH;offset=Math.Min(offset,MaxOffset);Invalidate();}finally{metricBusy=false;}return;}
   base.WndProc(ref m);if(m.Msg==0x0232)SaveBounds();
  }
 }
}