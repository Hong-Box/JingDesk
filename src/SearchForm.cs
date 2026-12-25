using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
namespace LiteDesk {
 internal sealed class SearchResult {
  internal int Total;
  internal List<DeskItem> Items=new List<DeskItem>();
 }
 internal sealed class SearchIndex {
  sealed class Row {
   internal DeskItem Item;
   internal string Name,Ext,Path;
   internal bool Pin;
   internal readonly HashSet<string> Zones=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  }
  readonly Dictionary<string,Row> byPath=new Dictionary<string,Row>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,string> titles=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly List<Row> rows=new List<Row>();
  static string S(string x){return x??"";}
  internal SearchIndex(DeskConfig c,CatalogSnapshot snap){
   if(c!=null && c.Zones!=null) foreach(var z in c.Zones) if(z!=null && !string.IsNullOrEmpty(z.Id)) titles[z.Id]=S(z.Title);
   if(snap!=null){
    if(snap.All!=null)foreach(var item in snap.All)Add(item,null);
    if(snap.ByZone!=null)foreach(var kv in snap.ByZone)if(kv.Value!=null)foreach(var item in kv.Value)Add(item,kv.Key);
   }
   rows.AddRange(byPath.Values);
   rows.Sort(delegate(Row a,Row b){int n=StringComparer.OrdinalIgnoreCase.Compare(a.Name,b.Name);return n==0?StringComparer.OrdinalIgnoreCase.Compare(a.Path,b.Path):n;});
  }
  internal string ZoneTitle(DeskItem d){string title;return d!=null && d.ZoneId!=null && titles.TryGetValue(d.ZoneId,out title)?title:"";}
  void Zone(Row r,string id){string title;if(string.IsNullOrEmpty(id))return;r.Zones.Add(id);if(titles.TryGetValue(id,out title)&&title.Length>0)r.Zones.Add(title);}
  void Add(DeskItem it,string zone){
   if(it==null||string.IsNullOrWhiteSpace(it.Path))return;string p=it.Path.Replace('/','\\');Row r;
   if(!byPath.TryGetValue(p,out r)){
    int sep=p.LastIndexOf('\\');string n=string.IsNullOrWhiteSpace(it.Name)?p.Substring(sep+1):it.Name;string ext=S(it.Extension).TrimStart('.');
    if(ext.Length==0&&!it.IsDirectory){int dot=n.LastIndexOf('.');if(dot>0 && dot+1<n.Length)ext=n.Substring(dot+1);}
    r=new Row{Item=it,Path=p,Name=n,Ext=ext,Pin=it.IsPinned};byPath[p]=r;
   }else if(it.IsPinned&&!r.Pin){r.Item=it;r.Pin=true;}
   Zone(r,it.ZoneId);Zone(r,zone);
  }
  static bool Contains(string a,string b){return a.IndexOf(b,StringComparison.OrdinalIgnoreCase)>=0;}
  static bool Starts(string a,string b){return a.StartsWith(b,StringComparison.OrdinalIgnoreCase);}
  static List<string> Split(string q){
   var a=new List<string>();var b=new StringBuilder();bool quote=false;
   foreach(char ch in S(q)){if(ch=='"'){quote=!quote;continue;}if(!quote&&char.IsWhiteSpace(ch)){if(b.Length>0){a.Add(b.ToString());b.Clear();}}else b.Append(ch);}
   if(b.Length>0)a.Add(b.ToString());return a;
  }
  internal SearchResult Find(string q,int limit){
   limit=Math.Max(0,Math.Min(200,limit));var tokens=new List<string>();var ext=new List<string>();var zones=new List<string>();
   foreach(var t in Split(q)){
    if(Starts(t,"ext:")||Starts(t,"扩展:"))ext.Add(t.Substring(t.IndexOf(':')+1).TrimStart('.'));
    else if(Starts(t,"zone:")||Starts(t,"区:")||Starts(t,"分区:"))zones.Add(t.Substring(t.IndexOf(':')+1));
    else if(t.Length>1 && t[0]=='.' && t.IndexOfAny(new[]{'\\','/'})<0)ext.Add(t.Substring(1));
    else tokens.Add(t);
   }
   var res=new SearchResult();var buckets=new List<DeskItem>[10];
   foreach(var r in rows){
    bool ok=true;foreach(var e in ext)if(e.Length==0||!string.Equals(e,r.Ext,StringComparison.OrdinalIgnoreCase)){ok=false;break;}if(!ok)continue;
    foreach(var z in zones){bool has=false;if(z.Length!=0)foreach(string s in r.Zones)if(Contains(s,z)){has=true;break;}if(!has){ok=false;break;}}if(!ok)continue;
    int score=0;
    foreach(var t in tokens){
     int level;if(string.Equals(r.Name,t,StringComparison.OrdinalIgnoreCase))level=0;
     else if(Starts(r.Name,t))level=1;else if(Contains(r.Name,t))level=2;else if(Contains(r.Path,t))level=3;
     else {bool has=false;foreach(string s in r.Zones)if(Contains(s,t)){has=true;break;}if(!has){ok=false;break;}level=4;}
     score=Math.Max(level,score);
    }
    if(!ok)continue;res.Total++;int rank=score*2+(r.Pin?0:1);if(buckets[rank]==null)buckets[rank]=new List<DeskItem>();
    if(buckets[rank].Count<limit)buckets[rank].Add(r.Item);
   }
   foreach(var bucket in buckets){if(bucket!=null)foreach(var item in bucket){if(res.Items.Count>=limit)return res;res.Items.Add(item);}}
   return res;
  }
 }
 public sealed class SearchForm:Form {
  public event Action<DeskItem> OpenRequested,RevealRequested;
  readonly DeskConfig cfg; SearchIndex index;
  readonly TextBox input=new TextBox();readonly ListBox results=new ListBox();readonly Label hint=new Label(),status=new Label();readonly Timer debounce=new Timer();
  readonly Color bg,surface,ink,sub,accent,active,edge;
  readonly Font normal,small,strong,title;
  int D(float n){return Math.Max(1,(int)Math.Round(n*factor));}float factor=1;
  const int MaxItems=75;
  public SearchForm(DeskConfig config,CatalogSnapshot snapshot){
   cfg=config??new DeskConfig();index=new SearchIndex(cfg,snapshot);
   var palette=DeskTheme.Get(cfg.Theme);bg=palette.Background;surface=palette.Surface;ink=palette.Ink;sub=palette.Muted;accent=palette.Accent;active=palette.Soft;edge=palette.Edge;
   AutoScaleMode=AutoScaleMode.None;using(var g=CreateGraphics())factor=g.DpiX/96f;
   normal=new Font("Microsoft YaHei UI",10f);small=new Font("Microsoft YaHei UI",8.6f);strong=new Font("Microsoft YaHei UI",10f,FontStyle.Bold);title=new Font("Microsoft YaHei UI",18f,FontStyle.Bold);
   Font=normal;BackColor=bg;ForeColor=ink;Text="简境桌面 · 快速查找";FormBorderStyle=FormBorderStyle.SizableToolWindow;StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=false;KeyPreview=true;
   Rectangle wa=Screen.FromPoint(Cursor.Position).WorkingArea;
   MinimumSize=new Size(Math.Min(D(425),wa.Width),Math.Min(D(335),wa.Height));ClientSize=new Size(Math.Min(D(650),Math.Max(350,wa.Width-D(45))),Math.Min(D(495),Math.Max(300,wa.Height-D(75))));
   var outer=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(D(22),D(15),D(22),D(10)),ColumnCount=1,RowCount=5,BackColor=bg,Margin=Padding.Empty};
   outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in new[]{55,43,32})outer.RowStyles.Add(new RowStyle(SizeType.Absolute,D(h)));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,D(28)));Controls.Add(outer);
   var heading=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
   var head=new Label{Dock=DockStyle.Left,AutoSize=false,Width=D(210),Text="快速查找",Font=title,ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft};
   var brand=new Label{Dock=DockStyle.Right,Width=D(130),Text="J I N G D E S K",ForeColor=accent,Font=small,TextAlign=ContentAlignment.MiddleRight};heading.Controls.Add(head);heading.Controls.Add(brand);outer.Controls.Add(heading,0,0);
   var box=new Panel{BackColor=surface,Dock=DockStyle.Fill,Margin=Padding.Empty};
   box.Paint+=delegate(object o,PaintEventArgs e){using(var p=new Pen(input.Focused?accent:edge)){e.Graphics.DrawRectangle(p,0,0,Math.Max(1,box.Width-1),Math.Max(1,box.Height-1));}};
   var glass=new Panel{Width=D(34),Dock=DockStyle.Left};glass.Paint+=delegate(object o,PaintEventArgs e){e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;int cy=glass.Height/2;using(var p=new Pen(accent,Math.Max(1.5f,1.6f*factor))){e.Graphics.DrawEllipse(p,D(11),cy-D(7),D(10),D(10));e.Graphics.DrawLine(p,D(20),cy+D(2),D(25),cy+D(7));}};
   input.BorderStyle=BorderStyle.None;input.ForeColor=ink;input.BackColor=surface;input.Font=normal;input.MaxLength=384;input.AccessibleName="搜索名称、路径或分区";
   box.Controls.Add(glass);box.Controls.Add(input);box.Resize+=delegate{input.SetBounds(D(39),(box.ClientSize.Height-input.PreferredHeight)/2,Math.Max(25,box.ClientSize.Width-D(50)),input.PreferredHeight);};
   input.GotFocus+=delegate{box.Invalidate();};input.LostFocus+=delegate{box.Invalidate();};box.Click+=delegate{input.Focus();};glass.Click+=delegate{input.Focus();};outer.Controls.Add(box,0,1);
   status.Dock=DockStyle.Fill;status.Font=small;status.ForeColor=sub;status.TextAlign=ContentAlignment.MiddleLeft;outer.Controls.Add(status,0,2);
   var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=surface};
   results.Dock=DockStyle.Fill;results.IntegralHeight=false;results.BorderStyle=BorderStyle.None;results.DrawMode=DrawMode.OwnerDrawFixed;results.ItemHeight=D(52);results.BackColor=surface;results.ForeColor=ink;results.Font=normal;results.AccessibleName="搜索结果";results.DrawItem+=DrawResult;
   results.DoubleClick+=delegate(object o,EventArgs e){Point p=results.PointToClient(Cursor.Position);int i=results.IndexFromPoint(p);if(i>=0&&i<results.Items.Count){results.SelectedIndex=i;ActivateSelection(false);}};body.Controls.Add(results);
   hint.Dock=DockStyle.Fill;hint.TextAlign=ContentAlignment.MiddleCenter;hint.Font=normal;hint.ForeColor=sub;hint.BackColor=surface;body.Controls.Add(hint);outer.Controls.Add(body,0,3);
   var footer=new Label{Dock=DockStyle.Fill,Margin=Padding.Empty,Font=small,ForeColor=sub,Text="↑ ↓ 选择     Enter 打开     Ctrl + Enter 定位     Esc 收起",TextAlign=ContentAlignment.BottomLeft,AutoEllipsis=true};outer.Controls.Add(footer,0,4);
   debounce.Interval=75;debounce.Tick+=delegate{debounce.Stop();RefreshResults();};input.TextChanged+=delegate{debounce.Stop();debounce.Start();};
   Shown+=delegate{FocusQuery();};VisibleChanged+=delegate{if(!Visible)debounce.Stop();};RefreshResults();
  }
  public void FocusQuery(){if(!IsDisposed){input.Focus();input.SelectAll();}}
  public void UpdateSnapshot(CatalogSnapshot snapshot){if(IsDisposed||Disposing)return;if(IsHandleCreated&&InvokeRequired){BeginInvoke(new Action<CatalogSnapshot>(UpdateSnapshot),snapshot);return;}index=new SearchIndex(cfg,snapshot);RefreshResults();}
  void RefreshResults(){
   var hit=index.Find(input.Text,MaxItems);results.BeginUpdate();
   try{results.Items.Clear();foreach(var it in hit.Items)results.Items.Add(it);if(results.Items.Count>0)results.SelectedIndex=0;}finally{results.EndUpdate();}
   hint.Text=string.IsNullOrWhiteSpace(input.Text)?"这里还没有索引文件\r\n添加分区或映射文件夹后再来查找":"没有匹配结果\r\n试试较短的文件名，或移除筛选条件";
   hint.Visible=hit.Total==0;if(hint.Visible)hint.BringToFront();
   status.Text=(hit.Total>MaxItems?"前 "+MaxItems+" / "+hit.Total:hit.Total+" 个结果")+"    ·    可组合筛选：.pdf  区:文档";status.AccessibleName=status.Text;
  }
  void DrawResult(object sender,DrawItemEventArgs e){
   if(e.Index<0||e.Index>=results.Items.Count)return;var item=results.Items[e.Index] as DeskItem;if(item==null)return;var r=e.Bounds;bool sel=(e.State&DrawItemState.Selected)!=0;
   using(var b=new SolidBrush(sel?active:surface))e.Graphics.FillRectangle(b,r);if(sel)using(var b=new SolidBrush(accent))e.Graphics.FillRectangle(b,r.X,r.Y,D(3),r.Height);
   const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
   string ext=(item.Extension??"").TrimStart('.').ToUpperInvariant();if(ext.Length==0&&!item.IsDirectory){int k=(item.Name??"").LastIndexOf('.');if(k>0)ext=item.Name.Substring(k+1).ToUpperInvariant();}
   string kind=item.IsDirectory?"目录":(ext.Length==0?"文件":ext);var chip=new Rectangle(r.X+D(11),r.Y+(r.Height-D(25))/2,D(43),D(25));using(var p=new Pen(edge))e.Graphics.DrawRectangle(p,chip);
   TextRenderer.DrawText(e.Graphics,kind,small,chip,accent,flags|TextFormatFlags.HorizontalCenter);
   int left=r.X+D(64),right=r.Right-D(10);string zone=index.ZoneTitle(item);int zw=zone.Length==0||right-left<D(220)?0:Math.Min(D(98),TextRenderer.MeasureText(zone,small).Width+D(4));
   if(zw>0)TextRenderer.DrawText(e.Graphics,zone,small,new Rectangle(right-zw,r.Y+D(3),zw,D(22)),sub,flags|TextFormatFlags.Right);
   TextRenderer.DrawText(e.Graphics,item.Name??"",strong,new Rectangle(left,r.Y+D(3),Math.Max(2,right-left-zw),D(24)),ink,flags);
   TextRenderer.DrawText(e.Graphics,item.Path??"",small,new Rectangle(left,r.Y+D(26),Math.Max(2,right-left),D(20)),sub,flags|TextFormatFlags.PathEllipsis);
  }
  void ActivateSelection(bool reveal){var it=results.SelectedItem as DeskItem;if(it==null)return;var cb=reveal?RevealRequested:OpenRequested;if(cb!=null){Hide();cb(it);}}
  internal bool RouteSearchKey(Keys key){
   if(key==Keys.Escape){Hide();return true;}
   if(key==Keys.Enter||key==(Keys.Enter|Keys.Control)){if(debounce.Enabled){debounce.Stop();RefreshResults();}ActivateSelection(key!=Keys.Enter);return true;}
   if(key==Keys.Up||key==Keys.Down){if(debounce.Enabled){debounce.Stop();RefreshResults();}if(results.Items.Count>0)results.SelectedIndex=Math.Max(0,Math.Min(results.Items.Count-1,results.SelectedIndex+(key==Keys.Up?-1:1)));return true;}return false;
  }
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData){return RouteSearchKey(keyData)||base.ProcessCmdKey(ref msg,keyData);}
  internal void SetQueryForTest(string s){input.Text=s;debounce.Stop();RefreshResults();}
  protected override void Dispose(bool disposing){if(disposing){debounce.Dispose();}base.Dispose(disposing);if(disposing){normal.Dispose();small.Dispose();strong.Dispose();title.Dispose();}}
 }
}