using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;
using LiteDesk;
class ThemeTests {
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)] static extern bool GetLayeredWindowAttributes(IntPtr window,out uint key,out byte alpha,out uint flags);
 static int n;
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);n++;}
 [STAThread] static int Main(string[] args){
  SetProcessDPIAware();
  var root=Path.Combine(args[0],"theme-test-"+Guid.NewGuid().ToString("N"));
  var store=new ConfigStore(root);
  var cfg=DeskDefaults.Create(new Rectangle(0,0,1920,1080));
  Application.EnableVisualStyles();
  var backgrounds=new HashSet<int>();
  var expected=new Dictionary<string,double>{{"dark",1},{"light",1},{"ocean",1},{"forest",.90},{"sand",1},{"violet",1},{"crystal",.88},{"rose",.91},{"smoke",.87},{"crimson",.94}};
  foreach(var key in expected.Keys){
   cfg.Theme=key;store.Save(cfg);Check(store.Load(new Rectangle(0,0,1920,1080)).Theme==key,"theme persisted: "+key);
   using(var fence=new FenceForm(cfg.Zones[0],key,false)){
    backgrounds.Add(fence.BackColor.ToArgb());Check(Math.Abs(fence.Opacity-expected[key])<.005,"native opacity: "+key);
    if(expected[key]<1){
     uint colorKey,flags;byte alpha;Check(GetLayeredWindowAttributes(fence.Handle,out colorKey,out alpha,out flags)&&(flags&2)!=0&&Math.Abs(alpha-255*expected[key])<2,"native alpha channel (not a painted imitation)");
    }
    using(var frame=new Bitmap(fence.Width,fence.Height)){fence.DrawToBitmap(frame,fence.ClientRectangle);}
    fence.Opacity=0;fence.ApplyAppearance("crystal",true);Check(fence.Opacity==0,"hidden measurement remains hidden");
   }
   using(var dash=new DashboardForm(cfg,new CatalogSnapshot(),true))
   using(var search=new SearchForm(cfg,new CatalogSnapshot())) {
    Check(dash.Opacity==1&&search.Opacity==1,"opaque work surfaces");
    Check(dash.BackColor==search.BackColor,"matched theme");
   }
  }
  Check(backgrounds.Count==expected.Count,"unique fence surfaces");
  cfg.PanelOpacity=70;store.Save(cfg);Check(store.Load(new Rectangle(0,0,1920,1080)).PanelOpacity==70,"transparency override persists");cfg.PanelOpacity=0;
  using(var dash=new DashboardForm(cfg,new CatalogSnapshot(),true)){
   dash.StartPosition=FormStartPosition.Manual;dash.Location=new Point(-20000,-20000);dash.Opacity=0;dash.Show();Application.DoEvents();
   ((Button)dash.Controls.Find("nav3",true)[0]).PerformClick();Application.DoEvents();
   // Verify all choices through the real native settings UI with the form offscreen.
   var picker=dash.Controls.Find("theme",true);
   Check(picker.Length==1&&((ComboBox)picker[0]).Items.Count==expected.Count,"all themes available in settings");
   for(int i=0;i<DeskTheme.All.Length;i++){((ComboBox)dash.Controls.Find("theme",true)[0]).SelectedIndex=i;Application.DoEvents();Check(cfg.Theme==DeskTheme.All[i].Key&&dash.BackColor==DeskTheme.All[i].Background&&dash.Opacity==0,"live theme preview");}
  }
  using(var fence=new FenceForm(cfg.Zones[0],"dark",false)){
   fence.ApplyAppearance("crystal",false);Check(Math.Abs(fence.Opacity-.88)<.005,"switch to crystal");
   fence.ApplyAppearance("light",false);Check(fence.Opacity==1,"restore opaque");
  }
  Console.WriteLine("PASS "+n+" theme checks");return 0;
 }
}