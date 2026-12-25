using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Collections;
using LiteDesk;
class AppCategoryIconUiTest{
 static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static object Call(FenceForm f,string method,params object[] args){return typeof(FenceForm).GetMethod(method,flags).Invoke(f,args);}
 static T Field<T>(FenceForm f,string field){return (T)typeof(FenceForm).GetField(field,flags).GetValue(f);}
 static void A(bool x,string m){if(!x)throw new Exception(m);}
 static DeskItem Fixture(string dir,string name,Icon icon){
  var ico=Path.Combine(dir,name+".ico");var shortcut=Path.Combine(dir,name+".lnk");
  using(var stream=File.Create(ico))icon.Save(stream);
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){var header=new byte[76];header[0]=76;Array.Copy(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray(),0,header,4,16);header[20]=0xc0;w.Write(header);w.Write((ushort)ico.Length);w.Write(Encoding.Unicode.GetBytes(ico));w.Write(0);File.WriteAllBytes(shortcut,m.ToArray());}
  return new DeskItem{Kind="app",Extension=".lnk",Name=name+".lnk",Path=shortcut};
 }
 [STAThread]static int Main(string[] a){try{
  Application.EnableVisualStyles();var root=Path.Combine(a[0],"app-icon-fixtures");Directory.CreateDirectory(root);
  var items=new[]{Fixture(root,"Photoshop",SystemIcons.Information),Fixture(root,"Figma",SystemIcons.Warning),Fixture(root,"Google Chrome",SystemIcons.Question),Fixture(root,"QQ音乐",SystemIcons.Application),Fixture(root,"淘宝",SystemIcons.Shield),Fixture(root,"微信",SystemIcons.WinLogo)};
  var native=typeof(FenceForm).Assembly.GetType("LiteDesk.NativeIcons");var cache=(IDictionary)native.GetField("Cache",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
  using(var f=new FenceForm(new ZoneConfig{Id="apps",Title="全部应用",Width=950,Height=600,X=-18000,Y=-18000},"forest",false)){
   f.UpdateItems(items);f.CreateControl();var handle=f.Handle;
   float dpi;using(var graphics=f.CreateGraphics())dpi=graphics.DpiX;
   float factor=Field<float>(f,"scale");f.MinimumSize=Size.Empty;f.Size=new Size((int)(380*factor),(int)(300*factor));
   var tabs=(List<string>)Call(f,"AppTabKeys");A(tabs.Count>=4&&tabs[0]=="all"&&tabs.Contains("more")&&tabs.Contains("+"),"normal width has all + populated category + overflow + add");
   for(int i=0;i<tabs.Count;i++){var b=(Rectangle)Call(f,"AppTabBounds",tabs,i);var search=(Rectangle)typeof(FenceForm).GetProperty("SearchBounds",flags).GetValue(f,null);A(!b.IntersectsWith(search),"tab overlap");}
   using(var b=new Bitmap(f.Width,f.Height))f.DrawToBitmap(b,f.ClientRectangle);
   var sw=Stopwatch.StartNew();while(cache.Count<items.Length&&sw.ElapsedMilliseconds<4000){Application.DoEvents();Thread.Sleep(10);}
   A(cache.Count>=items.Length,"actual local shortcut icons requested async");
   using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(a[0],"apps-real-normal.png"));}
   f.Size=new Size((int)(590*factor),(int)(290*factor));
   tabs=(List<string>)Call(f,"AppTabKeys");var addBounds=(Rectangle)Call(f,"AppTabBounds",tabs,tabs.IndexOf("+"));
   Call(f,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,addBounds.X+addBounds.Width/2,addBounds.Y+addBounds.Height/2,0));
   var filter=Field<ContextMenuStrip>(f,"filterMenu");var box=filter.Items.OfType<ToolStripTextBox>().Single();box.Text="工作项目";filter.Items.Cast<ToolStripItem>().Single(x=>x.Text=="创建").PerformClick();
   A(f.Zone.AppCategories.Contains("工作项目"),"plus button creates custom category");
   Call(f,"SetFilter","all","");using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(a[0],"apps-real-wide.png"));}
   A(items.All(x=>File.Exists(x.Path)&&x.Name.EndsWith(".lnk")),"real shortcut paths and full names unchanged");
   Console.WriteLine("PASS real local icon extraction, normal tab overflow, plus UI and original references; DPI="+dpi);
  }
  return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}}
}