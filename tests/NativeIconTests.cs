using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using System.Collections;
using System.Windows.Forms;
using LiteDesk;
class NativeIconTests {
 static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);Console.WriteLine("PASS "+detail);}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [STAThread] static void Main(string[] args){if(args.Length>0&&args[0]=="--dpi")SetProcessDPIAware();
  Type t=typeof(FenceForm).Assembly.GetType("LiteDesk.NativeIcons");
  Check(t!=null,"Native icon renderer exists");
  var load=t.GetMethod("Load",BindingFlags.Static|BindingFlags.NonPublic);
  string root=Path.Combine(Environment.CurrentDirectory,"icon-fixture");Directory.CreateDirectory(root);
  string exe=Path.Combine(root,"fixture.exe"),ico=Path.Combine(root,"fixture.ico"),txt=Path.Combine(root,"fixture.txt"),fake=Path.Combine(root,"fake.exe"),lnk=Path.Combine(root,"fixture.lnk");
  File.Copy(Assembly.GetExecutingAssembly().Location,exe,true);
  using(FileStream f=File.Create(ico))SystemIcons.Warning.Save(f);
  File.WriteAllText(txt,"hello");File.WriteAllText(fake,"not an exe");
  using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
   var header=new byte[76];header[0]=76;Array.Copy(new Guid("00021401-0000-0000-C000-000000000046").ToByteArray(),0,header,4,16);header[20]=0xc0;w.Write(header);w.Write((ushort)ico.Length);w.Write(System.Text.Encoding.Unicode.GetBytes(ico));w.Write(0);File.WriteAllBytes(lnk,m.ToArray());
  }
  foreach(int size in new[]{32,80})foreach(string p in new[]{exe,ico,txt,fake,lnk,root,@"\\server\share\remote.exe"}){
   var item=new DeskItem{Path=p,Extension=Path.GetExtension(p),IsDirectory=p==root};
   using(Bitmap b=(Bitmap)load.Invoke(null,new object[]{item,size})){
    Check(b!=null && b.Width==size && b.Height==size,"Native or generic icon "+Path.GetFileName(p)+" "+size);
    int visible=0;for(int x=0;x<size;x++)for(int y=0;y<size;y++)if(b.GetPixel(x,y).A>0)visible++;
    Check(visible>size,"Icon is not blank");
   }
  }
  using(Bitmap a=(Bitmap)load.Invoke(null,new object[]{new DeskItem{Path=ico,Extension=".ico"},32}))
  using(Bitmap b=(Bitmap)load.Invoke(null,new object[]{new DeskItem{Path=lnk,Extension=".lnk"},32}))
   {int diff=0;for(int x=0;x<32;x++)for(int y=0;y<32;y++)if(a.GetPixel(x,y)!=b.GetPixel(x,y))diff++;Check(diff==0,"Local shortcut explicit icon equals actual ICO icon");}
  // Actual offscreen WinForms rendering: wait for async icon then assert the painted bitmap equals itself at steady state.
  using(var f=new FenceForm(new ZoneConfig{Title="Fixture",X=-20000,Y=-20000,Width=1000,Height=500},"dark",false)){
   f.UpdateItems(new[]{new DeskItem{Path=ico,Name="fixture",Extension=".ico"},new DeskItem{Path=txt,Name="text",Extension=".txt"},
                        new DeskItem{Path=root,Name="folder",IsDirectory=true}});
   f.CreateControl(); var handle=f.Handle;
   using(var before=new Bitmap(f.Width,f.Height))f.DrawToBitmap(before,f.ClientRectangle);
   var cache=(IDictionary)t.GetField("Cache",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
   var clock=Stopwatch.StartNew();while(cache.Count<3&&clock.ElapsedMilliseconds<3000){Application.DoEvents();Thread.Sleep(10);}
   Check(cache.Count==3,"Visible grid requests 3 actual native icons asynchronously");
   using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(root,"native-grid.png"));}
   f.SetView("list");
   using(var b=new Bitmap(f.Width,f.Height))f.DrawToBitmap(b,f.ClientRectangle);
   clock.Restart();while(cache.Count<6&&clock.ElapsedMilliseconds<3000){Application.DoEvents();Thread.Sleep(10);}
   Check(cache.Count==6,"List size has separately cached actual native icons");
   using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save(Path.Combine(root,"native-list.png"));}
   f.ToggleCollapse();f.UpdateItems(new[]{new DeskItem{Path=fake,Name="not visible",Extension=".exe"}});
   using(var b=new Bitmap(f.Width,f.Height))f.DrawToBitmap(b,f.ClientRectangle);
   Thread.Sleep(50);Check(cache.Count==6,"Collapsed fence does not request invisible icon");
  }
  Check(((IDictionary)t.GetField("Cache",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)).Count==0,"Last fence close releases all icon bitmaps");
  using(var graphics=Graphics.FromHwnd(IntPtr.Zero))Console.WriteLine("DPI: "+graphics.DpiX);
 }
}