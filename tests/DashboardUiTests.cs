using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using LiteDesk;
class DashboardUiTests{
 static int n;static void A(bool b,string m){if(!b)throw new Exception(m);n++;}
 static T Ctrl<T>(Control f,string name) where T:Control{return (T)f.Controls.Find(name,true).Single();}
 static System.Collections.Generic.IEnumerable<Control> All(Control c){foreach(Control x in c.Controls){yield return x;foreach(var child in All(x))yield return child;}}
 static Button ButtonText(Control c,string text){foreach(Control x in c.Controls){Button b=x as Button;if(b!=null&&b.Text==text)return b;var nested=ButtonText(x,text);if(nested!=null)return nested;}return null;}
 static void Pump(){for(int j=0;j<5;j++)Application.DoEvents();}
 static void Shot(Form f,string dir,string name){if(dir==null)return;using(var pic=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(pic,new Rectangle(0,0,pic.Width,pic.Height));pic.Save(Path.Combine(dir,name+".png"),ImageFormat.Png);}}
 [STAThread]public static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var cfg=new DeskConfig();cfg.Zones.AddRange(new[]{new ZoneConfig{Id="docs",Title="项目文档"},new ZoneConfig{Id="photos",Title="灵感图集",Kind="folder"},new ZoneConfig{Id="pins",Title="手动收藏",Kind="custom"},new ZoneConfig{Id="other",Title="待归类"}});
  cfg.Rules.Add(new RuleConfig{Name="办公文档",Kind="extension",Pattern=".pdf;.md",ZoneId="docs"});cfg.Rules.Add(new RuleConfig{Name="本周交付",Kind="keyword",Pattern="交付",ZoneId="docs"});
  var snap=new CatalogSnapshot{ScanMs=7};foreach(var z in cfg.Zones)snap.ByZone[z.Id]=new System.Collections.Generic.List<DeskItem>();for(int i=0;i<24;i++){var z=cfg.Zones[i%cfg.Zones.Count];var item=new DeskItem{Name="演示 "+i,ZoneId=z.Id};snap.All.Add(item);snap.ByZone[z.Id].Add(item);}
  string dir=args.Length==0?null:args[0];if(dir!=null)Directory.CreateDirectory(dir);
  using(var f=new DashboardForm(cfg,snap,true)){int changed=0,start=0,find=0,refresh=0,hide=0,back=0,restore=0,reset=0;bool requested=false;
    f.Changed+=()=>changed++;f.StartupRequested+=b=>{requested=b;start++;};f.SearchRequested+=()=>find++;f.RefreshRequested+=()=>refresh++;f.HideZonesRequested+=()=>hide++;f.BackupRequested+=()=>back++;f.RestoreRequested+=()=>restore++;f.ResetRequested+=()=>reset++;
    f.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);f.Show();Pump();A(f.Text.Contains("简境桌面"),"new dashboard brand");var brand=All(f).OfType<Label>().Single(x=>x.Text.Trim()=="简境桌面");A(TextRenderer.MeasureText(brand.Text,brand.Font).Width<=brand.ClientSize.Width,"Chinese brand fits rail");A(All(f).OfType<Label>().Any(x=>x.Text.Trim()=="J I N G D E S K"),"English brand changed");A(Ctrl<ListView>(f,"overviewZones").Items.Count==4,"overview rows");Shot(f,dir,"dashboard");
    Ctrl<Button>(f,"find").PerformClick();ButtonText(f,"一键整理").PerformClick();A(find==1&&refresh==1,"quick actions");ButtonText(f,"隐藏桌面分区").PerformClick();A(hide==1&&!cfg.ShowZones,"hide event");
    Ctrl<Button>(f,"nav1").PerformClick();A(Ctrl<ListView>(f,"zoneList").Items.Count==4,"zones");var list=Ctrl<ListView>(f,"zoneList");list.Items[3].Selected=true;Pump();A(!ButtonText(f,"移除").Enabled,"protect fallback");
    using(var timer=new Timer{Interval=100}){timer.Tick+=(s,e)=>{var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(x=>x!=f&&x.Text=="新建分区");if(dialog==null)return;timer.Stop();Ctrl<TextBox>(dialog,"zoneTitle").Text="交付资料";ButtonText(dialog,"保存").PerformClick();};timer.Start();f.EditZone(null);}A(cfg.Zones.Any(z=>z.Title=="交付资料"),"new zone");
    Ctrl<Button>(f,"nav2").PerformClick();A(Ctrl<ListView>(f,"ruleList").Items.Count==2,"rule rows");Ctrl<ListView>(f,"ruleList").Items[1].Selected=true;Pump();ButtonText(f,"上移").PerformClick();A(cfg.Rules[0].Name=="本周交付","rule priority");Shot(f,dir,"rules");
    Ctrl<Button>(f,"nav3").PerformClick();Pump();A(start==0,"opening settings has no startup side effect");Ctrl<CheckBox>(f,"watch").Checked=false;A(!cfg.Watch,"watch setting");Ctrl<CheckBox>(f,"lock").Checked=true;A(cfg.LockLayout,"lock");Ctrl<CheckBox>(f,"startup").Checked=true;A(start==1&&requested&&!cfg.StartWithWindows,"startup is requested, host owns persistence");ButtonText(f,"导出布局").PerformClick();ButtonText(f,"导入布局").PerformClick();ButtonText(f,"恢复默认").PerformClick();A(back==1&&restore==1&&reset==1,"backup restore reset events");
    Ctrl<ComboBox>(f,"theme").SelectedIndex=1;Pump();A(cfg.Theme=="light"&&start==1,"theme no startup event");Shot(f,dir,"preferences-light");cfg.StartWithWindows=true;f.SetConfig(cfg);Pump();A(Ctrl<CheckBox>(f,"startup").Checked&&start==1,"sync settings no startup callback"); f.UpdateSnapshot(new CatalogSnapshot());Ctrl<Button>(f,"nav0").PerformClick();Pump();A(Ctrl<ListView>(f,"overviewZones").Items[0].SubItems[2].Text=="0 项","refresh snapshot");f.Close();A(!f.Visible&&!f.IsDisposed,"close hides");A(changed>=4,"changed notifications");}
  Console.WriteLine("PASS "+n+" dashboard UI checks; synthetic config, no file moves or startup registration.");return 0;
 }
}
