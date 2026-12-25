using System;
using System.Drawing;
using System.Windows.Forms;
namespace LiteDesk {
 public sealed class DesktopLayoutPreset {
  internal Rectangle Apps,Calendar,Files,Clock,Note;
  internal bool Wide;
  internal float ScaleFactor;
  internal static DesktopLayoutPreset Current(){
   float dpi;using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96f;
   return Create(Screen.PrimaryScreen.WorkingArea,dpi);
  }
  internal static DesktopLayoutPreset Create(Rectangle a,float dpi){
   dpi=Math.Max(.75f,dpi);
   var p=new DesktopLayoutPreset();
   float s=Math.Min(dpi,Math.Min(a.Width/1240f,a.Height/786f));
   if(s<dpi*.70f)return p;
   p.Wide=true;p.ScaleFactor=s/dpi;
   int m=(int)(16*s),g=(int)(12*s);
   Func<int,int> q=n=>(int)Math.Round(n*s);
   int x=a.Left+m,y=a.Top+m,right=a.Right-m;
   p.Apps=new Rectangle(x,y,q(440),q(260));
   p.Calendar=new Rectangle(x,p.Apps.Bottom+g,q(440),q(480));
   p.Files=new Rectangle(right-q(388),y,q(388),p.Calendar.Bottom-y);
   int inner=p.Files.Left-g-q(328);
   p.Clock=new Rectangle(inner+q(4),y,q(320),q(146));
   p.Note=new Rectangle(inner,p.Clock.Bottom+g,q(328),q(250));
   return p;
  }
  internal WidgetsLocation At(Rectangle r){return new WidgetsLocation{Set=true,X=r.X,Y=r.Y,Scale=ScaleFactor};}
 }
}