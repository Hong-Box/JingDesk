using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Reflection;

[assembly: AssemblyTitle("简境桌面 JingDesk")]
[assembly: AssemblyDescription("Windows lightweight virtual desktop organizer")]
[assembly: AssemblyCompany("Hong")]
[assembly: AssemblyProduct("简境桌面 JingDesk")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace LiteDesk {
 static class Program {
  [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
  [STAThread] static void Main(string[] args) {
   try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch(Exception) {}
   Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
   bool measure=args.Contains("--benchmark"),demo=measure||args.Contains("--demo");
   string benchmarkRoot=null;
   if(measure) {
    int i=Array.IndexOf(args,"--benchmark");
    if(i+1>=args.Length){Environment.ExitCode=2;return;}
    benchmarkRoot=Path.GetFullPath(args[i+1]);
    if(Directory.Exists(benchmarkRoot)||File.Exists(benchmarkRoot)){Environment.ExitCode=2;return;}
   }
   bool owns; using(var mutex=new Mutex(true,"Local\\Hong.LiteDesk.1."+ (demo?Guid.NewGuid().ToString("N"):"normal"),out owns)) {
    if(!owns){MessageBox.Show("简境桌面已运行。请在系统托盘点击图标，或按 Ctrl+Alt+Space 打开搜索。","简境桌面",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
    try { using(var context=new DeskApplication(demo,benchmarkRoot)) Application.Run(context); }
    catch(Exception ex){if(measure){try{Directory.CreateDirectory(benchmarkRoot);File.WriteAllText(Path.Combine(benchmarkRoot,"failure.txt"),ex.ToString());}catch{}Environment.ExitCode=1;}else MessageBox.Show(ex.Message,"简境桌面启动失败",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   }
  }
 }

 sealed class DeskApplication : ApplicationContext {
  readonly bool demo,measure,freshLayout;
  readonly string desktopRoot,commonDesktopRoot,dataRoot,benchmarkRoot;
  readonly ConfigStore store;
  readonly List<FenceForm> fences=new List<FenceForm>();
  readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
  readonly Stopwatch boot=Stopwatch.StartNew();
  readonly System.Windows.Forms.Timer saveTimer,scanTimer;
  readonly NotifyIcon tray;
  readonly Icon trayIcon;
  DeskConfig config;
  CatalogSnapshot snapshot=new CatalogSnapshot();
  DashboardForm dashboard;
  SearchForm search;
  DeskHotkeys hotkeys; DeskWidgets widgets; DesktopIconSession desktopIcons;
  CancellationTokenSource scanCancel;
  int generation;
  bool disposing,reconciling,benchStarted,watchProbeStarted,autoPending=true,initialScan=true;long initialReadyMs,initialScanMs;
  DateTime scanRequestedUtc;

  internal DeskApplication(bool demo,string benchmarkRoot) {
   this.demo=demo;this.benchmarkRoot=benchmarkRoot;measure=benchmarkRoot!=null;
   if(demo){
    string basePath=benchmarkRoot??Path.Combine(Path.GetTempPath(),"LiteDesk-demo-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(basePath);desktopRoot=Path.Combine(basePath,"DemoDesktop");dataRoot=Path.Combine(basePath,"data");
    Directory.CreateDirectory(desktopRoot); Directory.CreateDirectory(dataRoot);SeedDemo(desktopRoot,measure?1000:0);
   }else {
    desktopRoot=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);commonDesktopRoot=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    dataRoot=DataDirectory();
   }
   store=new ConfigStore(dataRoot); bool fresh=!File.Exists(Path.Combine(dataRoot,"config.json"))&&!File.Exists(Path.Combine(dataRoot,"config.prev.json")); config=store.Load(Screen.PrimaryScreen.WorkingArea); freshLayout=fresh;if(fresh)config=DefaultLayout();
   if(demo){config.StartWithWindows=false;config.Hotkeys=false;config.AutoCollect=false;}
   else try{config.StartWithWindows=DesktopIntegration.StartupEnabled(Application.ExecutablePath);}catch{config.StartWithWindows=false;}
   saveTimer=new System.Windows.Forms.Timer{Interval=450};saveTimer.Tick+=(s,e)=>{saveTimer.Stop();SaveConfig();};
   scanTimer=new System.Windows.Forms.Timer{Interval=350};scanTimer.Tick+=(s,e)=>{scanTimer.Stop();BeginScan();};
   dashboard=new DashboardForm(config,snapshot,demo);
   if(measure){dashboard.Opacity=0;dashboard.ShowInTaskbar=false;}
   WireDashboard();
   trayIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??(Icon)SystemIcons.Application.Clone();
   dashboard.Icon=trayIcon;tray=new NotifyIcon{Icon=trayIcon,Text="简境桌面 JingDesk 1.2.0",Visible=!measure};
   var menu=new ContextMenuStrip();
   menu.Items.Add("整理工作台",null,(s,e)=>ShowDashboard());
   menu.Items.Add("快捷查找  Ctrl+Alt+Space",null,(s,e)=>ShowSearch());menu.Items.Add("桌面时钟",null,(s,e)=>Widgets().ShowClock());menu.Items.Add("日历与待办",null,(s,e)=>Widgets().ShowCalendar());menu.Items.Add("桌面便签",null,(s,e)=>Widgets().ShowNote());menu.Items.Add("纯净桌面 / 恢复原图标",null,(s,e)=>ToggleNativeIcons());
   menu.Items.Add("显示 / 隐藏分区  Ctrl+Alt+G",null,(s,e)=>ToggleZones());
   menu.Items.Add("应用推荐桌面布局",null,(s,e)=>ApplyRecommendedLayout());menu.Items.Add("一键整理",null,(s,e)=>Organize());menu.Items.Add("恢复原桌面图标",null,(s,e)=>ChangeAutoCollect(false));menu.Items.Add("桌面图标显示说明",null,(s,e)=>MessageBox.Show("简境桌面不改变原文件。若想只看分区：在 Windows 桌面空白处右击 → 查看 → 取消勾选显示桌面图标。需要恢复时重新勾选即可。","简境桌面 · 桌面显示",MessageBoxButtons.OK,MessageBoxIcon.Information));
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("退出简境桌面",null,(s,e)=>ExitThread());
   tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>ShowDashboard();
   SystemEvents.DisplaySettingsChanged+=DisplayChanged;
   dashboard.Show(); ReconcileZones(); dashboard.Activate();if(!measure&&!String.IsNullOrEmpty(store.LastWarning))MessageBox.Show(dashboard,store.LastWarning,"布局恢复提示",MessageBoxButtons.OK,MessageBoxIcon.Information);
   if(!demo){desktopIcons=new DesktopIconSession(new ShellDesktopIconView(),dataRoot);if(desktopIcons.Pending)tray.ShowBalloonTip(4000,"简境桌面","上次纯净桌面未恢复。可从托盘一键恢复原 Windows 图标。",ToolTipIcon.Info);}if(!measure)Widgets().ShowSaved();SetHotkeys(); RebuildWatchers(); BeginScan();
  }

  static DeskConfig DefaultLayout(){
   Rectangle area=Screen.PrimaryScreen.WorkingArea;float scale=1;
   using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Max(.75f,g.DpiX/96f);
   var logical=new Rectangle(0,0,Math.Max(1,(int)(area.Width/scale)),Math.Max(1,(int)(area.Height/scale)));
   var c=DeskDefaults.Create(logical);
   foreach(var z in c.Zones)z.Bounds=new Rectangle(area.X+(int)Math.Round(z.X*scale),area.Y+(int)Math.Round(z.Y*scale),(int)Math.Round(z.Width*scale),(int)Math.Round(z.Height*scale));
   var preset=DesktopLayoutPreset.Create(area,scale);if(preset.Wide){c.Zones[0].Bounds=preset.Apps;c.Zones[1].Bounds=preset.Files;}
   return c;
  }
  static string DataDirectory() {
   // Portable configuration beside the executable when that directory is writable.
   string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data");
   try{Directory.CreateDirectory(path);string probe=Path.Combine(path,".probe-"+Guid.NewGuid().ToString("N"));using(var f=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){}return path;}
   catch {path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Hong","LiteDesk");Directory.CreateDirectory(path);return path;}
  }
  static void SeedDemo(string root,int bulk) {
   string[] names={"工作计划.txt","会议纪要.md","产品说明.pdf","旅行清单.txt","预算表.xlsx","开发记录.md","素材包.zip","归档清单.csv","灵感草图.png","风景.jpeg","录屏演示.mp4","音频笔记.wav","快速入口.url","说明文档.docx","项目备份.7z"};
   foreach(string name in names)File.WriteAllText(Path.Combine(root,name),"LiteDesk isolated demonstration fixture; not an actual document or executable.");
   foreach(string name in new[]{"研发项目","今日任务","设计素材"})Directory.CreateDirectory(Path.Combine(root,name));File.Copy(Application.ExecutablePath,Path.Combine(root,"示例应用.exe"));
   for(int i=0;i<bulk;i++)File.WriteAllText(Path.Combine(root,"测例 "+i.ToString("D4")+".txt"),"synthetic test");
  }
  void WireDashboard(){
   dashboard.Changed+=()=>{SaveSoon();ReconcileZones();ApplyAuxTheme();SetHotkeys();RebuildWatchers();QueueScan();};
   dashboard.RefreshRequested+=()=>Organize();dashboard.AutoCollectRequested+=enabled=>ChangeAutoCollect(enabled);
   dashboard.ShowZonesRequested+=()=>SetZonesVisible(true);
   dashboard.HideZonesRequested+=()=>SetZonesVisible(false);
   dashboard.SearchRequested+=()=>ShowSearch();
   dashboard.BackupRequested+=()=>Backup();
   dashboard.RestoreRequested+=()=>Restore();
   dashboard.ResetRequested+=()=>Reset();
   dashboard.StartupRequested+=enabled=>ChangeStartup(enabled);
   dashboard.ExitRequested+=()=>ExitThread();
   dashboard.FormClosing+=(s,e)=>{if(disposing)return;if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;dashboard.Hide();}};
  }
  void SaveSoon(){if(disposing)return;saveTimer.Stop();saveTimer.Start();}
  void SaveConfig(){try{store.Save(config);}catch(Exception ex){if(!measure&&!disposing)MessageBox.Show(dashboard,"无法保存布局："+ex.Message,"简境桌面",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
  void ShowDashboard(){if(disposing)return;if(!dashboard.Visible)dashboard.Show();if(dashboard.WindowState==FormWindowState.Minimized)dashboard.WindowState=FormWindowState.Normal;dashboard.Activate();dashboard.BringToFront();}
  void ShowSearch(){
   if(disposing)return;
   if(search!=null&&!search.IsDisposed&&search.BackColor!=DeskTheme.Get(config.Theme).Background){search.Dispose();search=null;}
   if(search==null||search.IsDisposed){search=new SearchForm(config,snapshot);search.Icon=trayIcon;search.OpenRequested+=item=>OpenItem(item,false);search.RevealRequested+=item=>OpenItem(item,true);search.FormClosed+=(s,e)=>search=null;}
   search.Show();search.Activate();search.FocusQuery();
  }
  void SetZonesVisible(bool value){if(!value)TryRestoreNativeIcons();config.ShowZones=value;ReconcileZones();SaveSoon();dashboard.UpdateSnapshot(snapshot);if(value&&config.AutoCollect){autoPending=true;QueueScan();}}
  void ToggleZones(){SetZonesVisible(!config.ShowZones);}
  void Organize(){
   config.ShowZones=true;if(!demo){config.AutoCollect=true;autoPending=true;}
   ReconcileZones();foreach(var f in fences){f.ResetForCollection();f.Show();f.BringToFront();}
   dashboard.SetConfig(config);SaveSoon();QueueScan();
  }
  void ChangeAutoCollect(bool enabled){
   config.AutoCollect=enabled&&!demo;autoPending=config.AutoCollect;
   if(!config.AutoCollect){TryRestoreNativeIcons();if(!demo&&desktopIcons!=null&&desktopIcons.Pending){try{if(desktopIcons.Hidden())desktopIcons.Toggle();}catch(Exception ex){MessageBox.Show(dashboard,ex.Message,"恢复桌面图标");}}}
   else{config.ShowZones=true;ReconcileZones();QueueScan();}
   SaveSoon();dashboard.SetConfig(config);
  }
  void ApplyAutoCollection(){
   if(demo||desktopIcons==null)return;
   bool complete=config.ShowZones&&snapshot.Errors.Count==0&&snapshot.All.Count>0&&config.Zones.Any(z=>z.Kind=="desktop")&&fences.All(f=>f.Visible);
   try{
    if(!config.AutoCollect||!complete){desktopIcons.ApplyCollectedView(false,false);if(config.AutoCollect&&autoPending&&!complete){tray.ShowBalloonTip(4000,"简境桌面","收纳未完成，已保留原桌面图标。可在工作台查看扫描详情。",ToolTipIcon.Warning);autoPending=false;}return;}
    if(autoPending){desktopIcons.ApplyCollectedView(true,true);autoPending=false;if(initialScan){dashboard.Hide();}tray.ShowBalloonTip(3000,"简境桌面","桌面文件已分类收纳。托盘可恢复原图标。",ToolTipIcon.Info);}
   }catch(Exception ex){autoPending=false;try{desktopIcons.RestoreOwned();}catch{}tray.ShowBalloonTip(5000,"简境桌面","收纳已完成，但 Windows 图标显示切换未确认："+ex.Message,ToolTipIcon.Warning);}
   finally{initialScan=false;}
  }
  DeskWidgets Widgets(){if(widgets==null)widgets=new DeskWidgets(dataRoot,config.Theme,demo,()=>DeskWidgets.SuggestedNoteLocation(fences.Where(f=>f.Visible).Select(f=>f.Bounds)),()=>fences.Where(f=>f.Visible).Select(f=>f.Bounds),freshLayout?DesktopLayoutPreset.Current():null);return widgets;}
  void ApplyAuxTheme(){if(widgets!=null)widgets.ApplyTheme(config.Theme);}
  void ApplyRecommendedLayout(){
   var p=DesktopLayoutPreset.Current();if(!p.Wide){MessageBox.Show("当前工作区较小，请手动调整分区位置。","简境桌面");return;}
   foreach(var z in config.Zones){if(z.Kind!="desktop")continue;if(z.Id=="apps"){z.Bounds=p.Apps;z.Collapsed=false;}else if(z.Id=="docs"){z.Bounds=p.Files;z.Collapsed=false;}}
   config.ShowZones=true;foreach(var f in fences.ToArray())f.Dispose();fences.Clear();ReconcileZones();
   
   Widgets().ApplyRecommendedLayout(p);dashboard.SetConfig(config);SaveSoon();dashboard.Hide();
  }
  void ToggleNativeIcons(){
   if(demo||desktopIcons==null){MessageBox.Show(dashboard,"演示模式不改变系统桌面图标。正式运行时可选择纯净显示。","简境桌面");return;}
   try{
    if(!desktopIcons.Hidden()){
     if(MessageBox.Show(dashboard,"隐藏原 Windows 桌面图标，仅显示简境桌面分区。此操作不移动或删除文件，退出简境桌面时自动恢复已隐藏的图标；也可随时恢复。是否开启？","纯净桌面",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     SetZonesVisible(true);
    }
    bool hidden=desktopIcons.Toggle();config.AutoCollect=hidden;autoPending=false;SaveSoon();dashboard.SetConfig(config);
    tray.ShowBalloonTip(3000,"简境桌面",hidden?"已设置隐藏原桌面图标。可从托盘恢复；若 Windows 没有立即刷新，请在桌面右键 → 查看确认。":"已恢复原桌面图标显示。",ToolTipIcon.Info);
   }catch(Exception ex){MessageBox.Show(dashboard,ex.Message+"\n可通过 Windows 桌面右键 → 查看 → 显示桌面图标恢复。","简境桌面",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
  void TryRestoreNativeIcons(){
   if(desktopIcons==null)return;
   try{desktopIcons.RestoreOwned();}catch(Exception ex){if(!measure)MessageBox.Show(dashboard,"未能确认原图标已恢复："+ex.Message+"\n可在桌面右键 → 查看 → 显示桌面图标恢复。","简境桌面",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
  void SetHotkeys(){
   if(config.Hotkeys&&!measure&&hotkeys==null){try{hotkeys=new DeskHotkeys(()=>ShowSearch(),()=>ToggleZones());if(!hotkeys.SearchRegistered||!hotkeys.ToggleRegistered)tray.ShowBalloonTip(3000,"简境桌面","部分全局快捷键已被其他应用占用，可继续使用托盘菜单。",ToolTipIcon.Info);}catch{}}
   if(!config.Hotkeys&&hotkeys!=null){hotkeys.Dispose();hotkeys=null;}
  }
  void ChangeStartup(bool enabled){
   if(demo){config.StartWithWindows=false;dashboard.SetConfig(config);return;}
   try{DesktopIntegration.SetStartup(Application.ExecutablePath,enabled);config.StartWithWindows=DesktopIntegration.StartupEnabled(Application.ExecutablePath);SaveSoon();}
   catch(Exception ex){MessageBox.Show(dashboard,"开机启动未修改："+ex.Message,"简境桌面",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   dashboard.SetConfig(config);
  }
  void DisplayChanged(object s,EventArgs e){if(disposing||dashboard.IsDisposed)return;try{dashboard.BeginInvoke((Action)(()=>{foreach(var f in fences){f.Zone.Bounds=SafeBounds(f.Zone);f.Location=f.Zone.Bounds.Location;if(!f.Zone.Collapsed)f.Size=f.Zone.Bounds.Size;}ReconcileZones();SaveSoon();}));}catch{}}
  Rectangle SafeBounds(ZoneConfig z){return DesktopIntegration.Clamp(z.Bounds,Screen.AllScreens.Select(s=>s.WorkingArea));}
  void ReconcileZones(){
   if(disposing||reconciling)return; reconciling=true;
   try{
    var ids=new HashSet<string>(config.Zones.Select(z=>z.Id),StringComparer.OrdinalIgnoreCase);
    foreach(var f in fences.Where(f=>!ids.Contains(f.Zone.Id)||!config.Zones.Any(z=>Object.ReferenceEquals(z,f.Zone))).ToArray()){fences.Remove(f);f.Dispose();}
    foreach(var z in config.Zones){
     var f=fences.FirstOrDefault(x=>String.Equals(x.Zone.Id,z.Id,StringComparison.OrdinalIgnoreCase));
     if(f==null){
      z.Bounds=SafeBounds(z); f=new FenceForm(z,config.Theme,config.LockLayout);
      f.ZoneChanged+=zone=>{if(reconciling||disposing)return;SaveSoon();QueueScan();};
      f.EditRequested+=zone=>{ShowDashboard();dashboard.EditZone(zone);};
      f.RemoveRequested+=zone=>RemoveZone(zone);f.RefreshRequested+=zone=>QueueScan();
      f.OpenRequested+=item=>OpenItem(item,false);f.RevealRequested+=item=>OpenItem(item,true);
      f.PathsDropped+=(zone,paths)=>PinPaths(zone,paths);
      f.UnpinRequested+=(zone,item)=>{if(zone.Pins.RemoveAll(p=>String.Equals(p,item.Path,StringComparison.OrdinalIgnoreCase))>0){SaveSoon();QueueScan();}};
      if(measure)f.Opacity=0;
      fences.Add(f);
     }
     f.ApplyAppearance(config.Theme,config.LockLayout);if(measure)f.Opacity=0;else if(config.PanelOpacity>0)f.Opacity=config.PanelOpacity/100.0;
     List<DeskItem> items;f.UpdateItems(snapshot.ByZone.TryGetValue(z.Id,out items)?items:new List<DeskItem>());
     if(config.ShowZones){if(!f.Visible)f.Show();} else if(f.Visible)f.Hide();
    }
   }finally{reconciling=false;}
  }
  void RemoveZone(ZoneConfig zone){
   if(config.Zones.Count<=1){MessageBox.Show(dashboard,"至少保留一个分区。","简境桌面");return;}
   if(MessageBox.Show(dashboard,"解散「"+zone.Title+"」？仅移除分区显示，不删除任何源文件。","解散分区",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   config.Zones.Remove(zone);config.Rules.RemoveAll(r=>String.Equals(r.ZoneId,zone.Id,StringComparison.OrdinalIgnoreCase));dashboard.SetConfig(config);SaveSoon();ReconcileZones();RebuildWatchers();QueueScan();
  }
  static bool OrdinaryPin(string path){
   try{if(String.IsNullOrEmpty(path)||path.Length<4||!Char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOfAny(new[]{'"','*','?','\0','\r','\n'})>=0)return false;string full=Path.GetFullPath(path);if(!File.Exists(full)&&!Directory.Exists(full))return false;for(string q=full;!String.IsNullOrEmpty(q);q=Path.GetDirectoryName(q)){if(q.TrimEnd('\\')==Path.GetPathRoot(q).TrimEnd('\\'))break;var a=File.GetAttributes(q);if((a&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Hidden|FileAttributes.Offline))!=0)return false;}return true;}catch{return false;}
  }
  void PinPaths(ZoneConfig zone,string[] paths){
   if(paths==null)return;int added=0;
   foreach(var raw in paths.Take(500)){
    if(!OrdinaryPin(raw))continue;var path=Path.GetFullPath(raw);if(zone.Pins.Any(p=>String.Equals(p,path,StringComparison.OrdinalIgnoreCase)))continue;
    if(zone.Pins.Count>=1000)break;
    if(zone.Kind=="desktop"||zone.Kind=="custom")foreach(var other in config.Zones.Where(z=>z!=zone&&z.Kind!="folder"))other.Pins.RemoveAll(p=>String.Equals(p,path,StringComparison.OrdinalIgnoreCase));
    zone.Pins.Add(path);added++;
   }
   if(added>0){SaveSoon();QueueScan();}
   else if(!measure)MessageBox.Show(dashboard,"没有可添加的本机普通文件或文件夹，已存在的条目不会重复添加。","简境桌面",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
  void OpenItem(DeskItem item,bool reveal){
   if(demo){if(!measure)MessageBox.Show(dashboard,"这是演示条目，不会打开真实文件。","简境桌面演示",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
   try{if(reveal)DesktopIntegration.Reveal(item);else DesktopIntegration.Open(item);}
   catch(Exception ex){MessageBox.Show(dashboard,ex.Message,"无法打开",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
  static DeskConfig Clone(DeskConfig c){
   var n=new DeskConfig{Schema=c.Schema,Theme=c.Theme,PanelOpacity=c.PanelOpacity,AutoCollect=c.AutoCollect,Watch=c.Watch,StartWithWindows=c.StartWithWindows,ShowZones=c.ShowZones,LockLayout=c.LockLayout,Hotkeys=c.Hotkeys};
   foreach(var z in c.Zones)n.Zones.Add(new ZoneConfig{Id=z.Id,Title=z.Title,Kind=z.Kind,FolderPath=z.FolderPath,Accent=z.Accent,Sort=z.Sort,View=z.View,X=z.X,Y=z.Y,Width=z.Width,Height=z.Height,Collapsed=z.Collapsed,Pins=new List<string>(z.Pins)});
   foreach(var r in c.Rules)n.Rules.Add(new RuleConfig{Name=r.Name,Kind=r.Kind,Pattern=r.Pattern,ZoneId=r.ZoneId,Enabled=r.Enabled});return n;
  }
  void QueueScan(){if(disposing)return;scanRequestedUtc=DateTime.UtcNow;scanTimer.Stop();scanTimer.Start();}
  void BeginScan(){
   if(disposing)return; if(scanCancel!=null)scanCancel.Cancel();var cts=new CancellationTokenSource();scanCancel=cts;int g=++generation;var input=Clone(config);
   Task.Run(()=>Catalog.Scan(input,new[]{desktopRoot,commonDesktopRoot},cts.Token),cts.Token).ContinueWith(t=>{
    if(disposing){cts.Dispose();return;}try{dashboard.BeginInvoke((Action)(()=>{
     if(!disposing&&g==generation){if(t.Status==TaskStatus.RanToCompletion){snapshot=t.Result;dashboard.UpdateSnapshot(snapshot);if(search!=null&&!search.IsDisposed)search.UpdateSnapshot(snapshot);ReconcileZones();ApplyAutoCollection();if(measure&&!benchStarted){foreach(var fence in fences)try{using(var bmp=new Bitmap(fence.Width,fence.Height)){fence.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));}}catch{}if(!watchProbeStarted){watchProbeStarted=true;initialReadyMs=boot.ElapsedMilliseconds;initialScanMs=snapshot.ScanMs;File.WriteAllText(Path.Combine(desktopRoot,"实时整理验证.txt"),"synthetic watcher probe");}else if(snapshot.All.Any(i=>i.Name=="实时整理验证.txt"))StartBenchmark();}}
      else if(t.IsFaulted){snapshot.Errors.Add(t.Exception.GetBaseException().Message);dashboard.UpdateSnapshot(snapshot);}}
     if(Object.ReferenceEquals(scanCancel,cts))scanCancel=null;cts.Dispose();
    }));}catch{cts.Dispose();}
   });
  }
  void RebuildWatchers(){
   foreach(var w in watchers)w.Dispose();watchers.Clear();
   if(!config.Watch||disposing)return;
   var roots=new[]{desktopRoot,commonDesktopRoot}.Concat(config.Zones.Where(z=>z.Kind=="folder").Select(z=>z.FolderPath)).Concat(config.Zones.SelectMany(z=>z.Pins).Select(p=>{try{return Path.GetDirectoryName(p);}catch{return null;}})).Where(x=>!String.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(20);
   foreach(string dir in roots)try{
    bool known=String.Equals(dir,desktopRoot,StringComparison.OrdinalIgnoreCase)||String.Equals(dir,commonDesktopRoot,StringComparison.OrdinalIgnoreCase);if(!Directory.Exists(dir)||!(known?Catalog.SafeDesktopRoot(dir):OrdinaryPin(dir)))continue;
    var w=new FileSystemWatcher(dir){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size};
    FileSystemEventHandler changed=(s,e)=>SafeRefresh();w.Created+=changed;w.Deleted+=changed;w.Changed+=changed;w.Renamed+=(s,e)=>SafeRefresh();w.Error+=(s,e)=>SafeRefresh();w.EnableRaisingEvents=true;watchers.Add(w);
   }catch{}
  }
  void SafeRefresh(){if(disposing)return;try{dashboard.BeginInvoke((Action)(()=>QueueScan()));}catch{}}
  void Backup(){
   using(var pick=new SaveFileDialog{Filter="简境桌面布局 (*.json)|*.json",FileName="JingDesk-layout-"+DateTime.Now.ToString("yyyyMMdd")+".json",OverwritePrompt=true}){
    if(pick.ShowDialog(dashboard)!=DialogResult.OK)return;
    try{store.Backup(pick.FileName,config);MessageBox.Show(dashboard,"布局已导出，不包含文件内容。","简境桌面");}catch(Exception ex){MessageBox.Show(dashboard,ex.Message,"备份失败");}
   }
  }
  void Restore(){
   using(var pick=new OpenFileDialog{Filter="简境桌面布局 (*.json)|*.json",CheckFileExists=true,Multiselect=false}){
    if(pick.ShowDialog(dashboard)!=DialogResult.OK)return;
    if(MessageBox.Show(dashboard,"导入布局将替换当前虚拟分区、规则和外观，但不会搬动文件。继续？","导入布局",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    try{var next=store.Restore(pick.FileName,Screen.PrimaryScreen.WorkingArea);next.StartWithWindows=config.StartWithWindows;ReplaceConfig(next);}catch(Exception ex){MessageBox.Show(dashboard,ex.Message,"导入失败");}
   }
  }
  void Reset(){
   if(MessageBox.Show(dashboard,"重置为默认虚拟分区与分类规则？原文件不变。","重置布局",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   var next=DefaultLayout();next.StartWithWindows=config.StartWithWindows;ReplaceConfig(next);
  }
  void ReplaceConfig(DeskConfig next){store.Save(next);config=next;dashboard.SetConfig(config);if(search!=null&&!search.IsDisposed)search.Close();ReconcileZones();ApplyAuxTheme();SetHotkeys();RebuildWatchers();QueueScan();}
  void StartBenchmark(){
   benchStarted=true;var p=Process.GetCurrentProcess();var elapsed=initialReadyMs;var cpu=p.TotalProcessorTime;var start=Stopwatch.StartNew();
   var timer=new System.Windows.Forms.Timer{Interval=5000};timer.Tick+=(s,e)=>{
    timer.Stop();timer.Dispose();p.Refresh();var span=start.Elapsed.TotalMilliseconds;var delta=(p.TotalProcessorTime-cpu).TotalMilliseconds;
    string report=String.Format(System.Globalization.CultureInfo.InvariantCulture,"items={0}\r\nzones={1}\r\nstartup_ms={2}\r\ninitial_scan_ms={3}\r\nwatch_refresh=PASS\r\nworking_set_mib={4:F2}\r\nprivate_commit_mib={5:F2}\r\nidle_cpu_percent_total_capacity={6:F3}\r\nsample_ms={7:F0}\r\n",snapshot.All.Count,config.Zones.Count,elapsed,initialScanMs,p.WorkingSet64/1048576d,p.PrivateMemorySize64/1048576d,delta/span*100/Environment.ProcessorCount,span);
    File.WriteAllText(Path.Combine(benchmarkRoot,"benchmark.txt"),report);try{using(var bmp=new Bitmap(dashboard.Width,dashboard.Height)){dashboard.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(benchmarkRoot,"dashboard.png"));}}catch{}
    ExitThread();
   };timer.Start();
  }
  protected override void ExitThreadCore(){
   if(disposing)return;disposing=true;SystemEvents.DisplaySettingsChanged-=DisplayChanged;
   saveTimer.Stop();scanTimer.Stop();if(scanCancel!=null)scanCancel.Cancel();
   TryRestoreNativeIcons();if(widgets!=null)widgets.Dispose();SaveConfig();foreach(var w in watchers)w.Dispose();watchers.Clear();
   if(hotkeys!=null)hotkeys.Dispose();if(search!=null&&!search.IsDisposed)search.Close();
   foreach(var f in fences.ToArray())f.Dispose();fences.Clear();dashboard.Close();dashboard.Dispose();tray.Visible=false;tray.Dispose();trayIcon.Dispose();saveTimer.Dispose();scanTimer.Dispose();
   base.ExitThreadCore();
  }
 }
}