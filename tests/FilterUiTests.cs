using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using LiteDesk;
public static class FilterUiTests {
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static object Call(FenceForm f,string name,params object[] args){var method=typeof(FenceForm).GetMethod(name,Flags);Check(method!=null,"Missing filter behavior: "+name);return method.Invoke(f,args);}
 static T Field<T>(FenceForm f,string name){return (T)typeof(FenceForm).GetField(name,Flags).GetValue(f);}
 static Rectangle Body(FenceForm f){return (Rectangle)typeof(FenceForm).GetProperty("Body",Flags).GetValue(f,null);}
 [STAThread] public static int Main(){
  Application.EnableVisualStyles();
  foreach(float scale in new[]{1f,2.5f}){
   var z=new ZoneConfig{Title="Filter",View="grid",Width=474,Height=285,X=-20000,Y=-20000};
   using(var f=new FenceForm(z,"dark",false)){
    typeof(FenceForm).GetField("scale",Flags).SetValue(f,scale);
    f.MinimumSize=Size.Empty;f.Size=new Size((int)(474*scale),(int)(285*scale));f.CreateControl();
    int changes=0,opened=0;DeskItem open=null;f.ZoneChanged+=delegate{changes++;};f.OpenRequested+=delegate(DeskItem item){opened++;open=item;};
    var source=new List<DeskItem>{new DeskItem{Name="Alpha.PDF",Kind="document",Path=@"X:\Alpha.PDF",Size=10},new DeskItem{Name="beta.png",Kind="picture",Path=@"X:\beta.png"},new DeskItem{Name="Alpha.txt",Kind="document",Path=@"X:\Alpha.txt",Size=20,IsPinned=true},new DeskItem{Name="Apps",Kind="folder",Path=@"X:\Apps",IsDirectory=true},new DeskItem{Name="app.exe",Kind="app",Path=@"X:\app.exe"}};
    f.UpdateItems(source);
        var filterKinds=Field<List<string>>(f,"filterKinds");
    Check(filterKinds.Count==5&&!filterKinds.Contains("archive"),"only relevant kinds shown");
    Check(!(bool)typeof(FenceForm).GetProperty("CompactFilter",Flags).GetValue(f,null),"wide uses tabs");
    var tab=(Rectangle)Call(f,"FilterBounds",filterKinds.IndexOf("document"));
    Call(f,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,tab.X+tab.Width/2,tab.Y+tab.Height/2,0));
    Check(Field<List<DeskItem>>(f,"entries").Count==2,"click category filters");
    Call(f,"SetFilter","document","ALPHA");
    var entries=Field<List<DeskItem>>(f,"entries");
    Check(entries.Count==2&&entries[0].Name=="Alpha.PDF","case insensitive filename + kind");
    Check((string)Call(f,"CaptionCount")=="2/5","count visible/total");
    Check(changes==0&&source.Count==5&&source[2].IsPinned,"filter never changes config or items");
    f.SetSort("size");Check(entries[0].Name=="Alpha.txt","sorting active result");
    var cell=(Rectangle)Call(f,"Cell",0);Call(f,"OnMouseDoubleClick",new MouseEventArgs(MouseButtons.Left,2,cell.X+cell.Width/2,cell.Y+cell.Height/2,0));
    Check(opened==1&&open==source[2],"filtered cell opens correct item");
    Check(Body(f).Top>45*scale,"body clears filter strip");
    Call(f,"SetFilter","picture","z");Check(entries.Count==0,"no match");Check((string)Call(f,"CaptionCount")=="0/5","zero count");
    f.UpdateItems(source);Check(entries.Count==0,"refresh preserves filter");
    Call(f,"SetFilter","all","");Check(entries.Count==5,"reset restores all items");
    Check((string)Call(f,"CaptionCount")=="5","reset count");
    using(var b=new Bitmap(f.Width,f.Height))f.DrawToBitmap(b,f.ClientRectangle);
        f.Width=(int)(205*scale);
    Check((bool)typeof(FenceForm).GetProperty("CompactFilter",Flags).GetValue(f,null),"narrow uses dropdown");
    var category=(Rectangle)Call(f,"FilterBounds",0);
    var search=(Rectangle)typeof(FenceForm).GetProperty("SearchBounds",Flags).GetValue(f,null);
    Check(!category.IntersectsWith(search)&&category.Bottom<=Body(f).Top&&search.Right<=f.ClientSize.Width,"narrow controls not overlapped");
    using(var b=new Bitmap(f.Width,f.Height))f.DrawToBitmap(b,f.ClientRectangle);
    f.SetView("list");f.ToggleCollapse();f.ToggleCollapse();Check(entries.Count==5,"list/collapse keeps filter");
   }
   Console.WriteLine("Filter UI passed synthetic "+(scale*96)+" DPI");
  }
  return 0;
 }
}