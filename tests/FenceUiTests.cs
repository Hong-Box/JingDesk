using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Windows.Forms;
using LiteDesk;
public static class FenceUiTests {
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 static void Check(bool a,string why) {if(!a)throw new Exception(why);}
 static object Invoke(FenceForm f,string method,params object[] args){return typeof(FenceForm).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(f,args);}
 [STAThread] public static int Main(string[] args) {
  string dir=args.Length==0?Path.GetTempPath():args[0];
  Directory.CreateDirectory(dir);
  if(args.Length>1 && args[1]=="--dpi") SetProcessDPIAware();
  float scale;using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
  var z=new ZoneConfig{Id="desk-docs",Title="工作资料",X=-20000,Y=-20000,Width=(int)(470*scale),Height=(int)(325*scale),View="grid"};
  Application.EnableVisualStyles();
  using(var f=new FenceForm(z,"dark",false)){
   int changed=0, opened=0, reveal=0,refresh=0, edits=0, remove=0, drop=0;
   f.ZoneChanged+=delegate{changed++;};f.OpenRequested+=delegate{opened++;};f.RevealRequested+=delegate{reveal++;};f.RefreshRequested+=delegate{refresh++;};f.EditRequested+=delegate{edits++;};f.RemoveRequested+=delegate{remove++;};f.PathsDropped+=delegate{drop++;};
   var list=new List<DeskItem>();
   string[] names={"项目规划.md","参考资料","设计方案.pdf","图标样式.png","年度报表.xlsx","迭代清单.txt","工具入口.lnk","旅行照片.jpg","资料包.zip","品牌手册.pdf","讨论纪要.md","日程.xlsx"};
   for(int i=0;i<names.Length;i++)list.Add(new DeskItem{Path=Path.Combine(dir,names[i]),Name=names[i],Extension=Path.GetExtension(names[i]),IsDirectory=i==1,IsPinned=i==5,ModifiedUtc=DateTime.UtcNow.AddDays(-i)});
   f.UpdateItems(list); f.CreateControl(); var h=f.Handle;
   Check(!f.TopMost&&!f.ShowInTaskbar,"window flags");
   Check(object.ReferenceEquals(z,f.Zone),"zone instance");
   Check(changed==0,"refresh must not edit config");
   int x=z.Height, formHeight=f.Height;
   f.ToggleCollapse();Check(z.Collapsed && z.Height==x && f.Height<formHeight,"collapse preserves saved height"); 
   f.ToggleCollapse();Check(!z.Collapsed && f.Height==formHeight,"restore height");
   f.SetView("list");Check(z.View=="list","list");f.SetSort("modified");Check(z.Sort=="modified","sort");
   f.SetView("grid"); Check(changed==5,"one notify per user action");
   using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(dir,"fence-dark.png"));}
   f.ApplyAppearance("light",true);f.SetView("list");
   using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(dir,"fence-light.png"));}
   Check(opened+reveal+refresh+edits+remove+drop==0,"no implicit shell actions");
   var ordered=(List<DeskItem>)typeof(FenceForm).GetField("entries",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
   var box=(Rectangle)Invoke(f,"Cell",0);var point=new Point(box.Left+box.Width/2,box.Top+box.Height/2);
   Invoke(f,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));Check(opened==0,"single-click only selects");
   Invoke(f,"OnMouseDoubleClick",new MouseEventArgs(MouseButtons.Left,2,point.X,point.Y,0));Check(opened==1,"explicit activation");
   var msg=Message.Create(f.Handle,0x0100,(IntPtr)13,IntPtr.Zero);Invoke(f,"ProcessCmdKey",msg,Keys.Enter);Check(opened==2,"enter activates selection");
   Invoke(f,"ProcessCmdKey",msg,Keys.F5);Check(refresh==1,"refresh requested");
   int pi=ordered.FindIndex(delegate(DeskItem item){return item.IsPinned;});
   int ui=ordered.FindIndex(delegate(DeskItem item){return !item.IsPinned;});int unpinned=0;
   f.UnpinRequested+=delegate(ZoneConfig zone, DeskItem it){if(zone==z && it.IsPinned)unpinned++;};
   Invoke(f,"BuildMenu",pi);var menu=(ContextMenuStrip)typeof(FenceForm).GetField("menu",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
   var pinCmd=menu.Items[2];Check(pinCmd.Text.StartsWith("取消固定"),"pinned context");pinCmd.PerformClick();Check(unpinned==1,"request only");
   Invoke(f,"BuildMenu",ui);foreach(ToolStripItem it in menu.Items)Check(!it.Text.StartsWith("取消固定"),"unpinned item hides unpin");
   var d=new DataObject();d.SetData(DataFormats.FileDrop,new string[]{Path.Combine(dir,"sample.pdf")});var drag=new DragEventArgs(d,0,0,0,DragDropEffects.Copy|DragDropEffects.Link,DragDropEffects.None);
   Invoke(f,"OnDragEnter",drag);Check(drag.Effect==DragDropEffects.Link,"references only");Invoke(f,"OnDragDrop",drag);Check(drop==1,"drop request");
   for(int i=0;i<5000;i++)list.Add(new DeskItem{Name="大目录项目 "+i,Path=Path.Combine(dir,"sample-"+i+".txt"),Extension=".txt"});
   f.UpdateItems(list);using(var b=new Bitmap(f.Width,f.Height)) f.DrawToBitmap(b,f.ClientRectangle);
   Check(!File.Exists(Path.Combine(dir,names[0])),"must not touch reference");
   Console.WriteLine("Fence UI tests passed: native flags, no auto actions, expanded bounds, sorting/view events, dark/light drawing, 5K virtual rows. DPI="+(scale*96));
  }
  return 0;
 }
}