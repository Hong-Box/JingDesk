using System;
using System.Drawing;
using System.Linq;
namespace LiteDesk {
 class DefaultLayout119Tests {
  static int n;
  static void A(bool x,string m){if(!x)throw new Exception(m);n++;}
  static void Main(){
   foreach(var area in new[]{new Rectangle(0,0,1536,816),new Rectangle(0,0,1280,720),new Rectangle(-1920,40,1920,1040),new Rectangle(0,0,3840,2040)}){
    float dpi=area.Width==3840?2.5f:1f;
    var l=DesktopLayoutPreset.Create(area,dpi);
    A(l.Wide,"wide layout");var r=new[]{l.Apps,l.Calendar,l.Files,l.Clock,l.Note};
    A(r.All(x=>area.Contains(x)&&x.Width>0&&x.Height>0),"all panels in work area");
    for(int i=0;i<r.Length;i++)for(int j=i+1;j<r.Length;j++)A(!r[i].IntersectsWith(r[j]),"no overlap");
    A(l.Apps.Left==l.Calendar.Left&&l.Apps.Bottom<l.Calendar.Top,"left stack");
    A(l.Files.Top==l.Apps.Top&&l.Files.Bottom==l.Calendar.Bottom,"files fill right stack");
    A(l.Clock.Right<l.Files.Left&&l.Clock.Top==l.Files.Top,"clock upper right");
    A(l.Clock.Left>l.Apps.Right,"central gap");
    A(l.Note.Top>l.Clock.Bottom&&l.Note.Top-l.Clock.Bottom<25*dpi&&Math.Abs(l.Note.Left-l.Clock.Left)<10*dpi,"note directly below clock");
   }
   var small=DesktopLayoutPreset.Create(new Rectangle(0,0,420,660),1);A(!small.Wide,"tiny screen fallback");
   Console.WriteLine("PASS "+n+" default layout assertions");
  }
 }
}