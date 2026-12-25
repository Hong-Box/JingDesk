using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using LiteDesk;
class AppCategoryTests{
 static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static int count;
 static void A(bool b,string why){count++;if(!b)throw new Exception(why);}
 static object Call(FenceForm f,string name,params object[] args){var m=typeof(FenceForm).GetMethod(name,flags);A(m!=null,"Missing "+name);return m.Invoke(f,args);}
 static T Field<T>(FenceForm f,string name){return (T)typeof(FenceForm).GetField(name,flags).GetValue(f);}
 static DeskItem I(string name){return new DeskItem{Name=name,Kind="app",Extension=".lnk",Path=@"C:\Synthetic\"+name};}
 [STAThread] static int Main(string[] args){try{
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 var area=new Rectangle(0,0,1920,1080);var cfg=DeskDefaults.Create(area);var z=cfg.Zones[0];
 A(z.Title=="全部应用","fresh app zone title");var items=new List<DeskItem>{I("Adobe Photoshop.lnk"),I("Google Chrome.lnk"),I("Visual Studio Code.lnk"),I("淘宝.lnk"),I("QQ音乐.lnk"),I("unknown.lnk"),I("微信.lnk")};
 foreach(float scale in new[]{1f,2.5f}){
 using(var f=new FenceForm(z,"forest",false)){
 typeof(FenceForm).GetField("scale",flags).SetValue(f,scale);f.MinimumSize=Size.Empty;f.Bounds=new Rectangle(-17000,-17000,(int)(720*scale),(int)(340*scale));f.CreateControl();f.UpdateItems(items);
 var entries=Field<List<DeskItem>>(f,"entries");A(entries.Count==items.Count,"default all");
 var kinds=Field<List<string>>(f,"filterKinds");A(kinds.Contains("app:design")&&kinds.Contains("app:browser")&&kinds.Contains("app:tools")&&kinds.Contains("app:shopping")&&kinds.Contains("app:music")&&kinds.Contains("app:other")&&kinds.Contains("app:social"),"automatic categories");
 Call(f,"SetFilter","app:design","");A(entries.Count==1&&entries[0]==items[0],"design classification");
 Call(f,"SetFilter","all","");A(entries.Count==items.Count,"restore all");
 var tab=(Rectangle)Call(f,"FilterBounds",kinds.IndexOf("app:design"));if(tab.Width>0){Call(f,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,tab.X+tab.Width/2,tab.Y+tab.Height/2,0));A(entries.Count==1&&entries[0]==items[0],"tab click");}
 Call(f,"SetFilter","all","");int changes=0;f.ZoneChanged+=_=>changes++;
 Call(f,"CreateAppCategory","工作");A(kinds.Contains("custom:工作"),"custom tab exists even empty");A(changes==1||scale>1,"category save event");
 Call(f,"SetFilter","all","");int idx=entries.FindIndex(x=>x==items[0]);Call(f,"BuildMenu",idx);
 var menu=Field<ContextMenuStrip>(f,"menu");var assign=menu.Items.OfType<ToolStripMenuItem>().Single(x=>x.Text=="归入分类");assign.DropDownItems.Cast<ToolStripItem>().Single(x=>x.Text=="工作").PerformClick();
 Call(f,"SetFilter","custom:工作","");A(entries.Count==1&&entries[0]==items[0],"context assignment");
 var root=Path.Combine(Path.GetTempPath(),"LiteDesk-AppCats-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
 try{var store=new ConfigStore(root);store.Save(cfg);var loaded=store.Load(area);using(var reopen=new FenceForm(loaded.Zones[0],"forest",false)){reopen.UpdateItems(items);A(Field<List<DeskItem>>(reopen,"entries").Count==items.Count,"new launch all");Call(reopen,"SetFilter","custom:工作","");A(Field<List<DeskItem>>(reopen,"entries").Count==1,"assignment persisted");}
 var raw=File.ReadAllText(Path.Combine(root,"config.json"));File.WriteAllText(Path.Combine(root,"config.json"),raw.Replace("\"AppCategories\":[\"工作\"]","\"AppCategories\":[]"));var safe=store.Load(area);A(safe.Zones.Count==2,"malformed app config recover");
 }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 Call(f,"SetFilter","all","");using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(args[0],"apps-"+(int)(scale*96)+".png"));}
 f.Width=(int)(205*scale);A((bool)typeof(FenceForm).GetProperty("CompactFilter",flags).GetValue(f,null),"narrow uses compact selection");
 var a=(Rectangle)Call(f,"FilterBounds",0);var bnd=(Rectangle)typeof(FenceForm).GetProperty("SearchBounds",flags).GetValue(f,null);A(!a.IntersectsWith(bnd),"narrow controls do not overlap");
 Call(f,"SetFilter","all","");Call(f,"BuildMenu",entries.FindIndex(x=>x==items[0]));assign=menu.Items.OfType<ToolStripMenuItem>().Single(x=>x.Text=="归入分类");assign.DropDownItems.Cast<ToolStripItem>().Single(x=>x.Text=="自动分类").PerformClick();
 Call(f,"SetFilter","app:design","");A(entries.Count==1,"automatic restored");
 Call(f,"DeleteAppCategory","custom:工作");A(!kinds.Contains("custom:工作"),"remove custom tab safely");
 }}
 Console.WriteLine("PASS "+count+" app category checks");return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}}
}