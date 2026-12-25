using System;
using System.IO;
namespace LiteDesk {
 class DesktopIconSessionTest {
  sealed class Fake:IDesktopIconView {public bool hidden;public bool reject; public int calls; public bool Hidden(){return hidden;}public void SetHidden(bool value){calls++;if(reject)throw new IOException("fixture failure");hidden=value;}}
  static void A(bool v,string title){if(!v)throw new Exception(title);Console.WriteLine("PASS "+title);}
  static void Main(){
   var root=Path.Combine(Path.GetTempPath(),"LiteDeskIconsView-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var fake=new Fake();
   var a=new DesktopIconSession(fake,root);A(!a.Pending&&fake.calls==0,"startup does not change Windows");
   A(a.Toggle()&&a.Pending&&fake.hidden,"explicit hide records recovery");a.RestoreOwned();A(!fake.hidden&&!a.Pending,"normal exit restores");
   fake.hidden=true;var b=new DesktopIconSession(fake,root);b.RestoreOwned();A(fake.hidden,"previously hidden stays hidden without changing");
   A(!b.Toggle()&&!fake.hidden&&!b.Pending,"explicit restore from originally hidden");
   a.Toggle();var c=new DesktopIconSession(fake,root);A(c.Pending&&fake.hidden,"crash marker survives next session");A(!c.Toggle()&&!fake.hidden&&!c.Pending,"explicit recovery");
   a.ApplyCollectedView(true,false);A(!fake.hidden,"unsafe or incomplete scan preserves originals");a.ApplyCollectedView(true,true);A(fake.hidden&&a.Pending,"successful collection hides originals");a.ApplyCollectedView(true,true);A(fake.hidden,"repeated scan does not toggle originals back");a.ApplyCollectedView(true,false);A(!fake.hidden&&!a.Pending,"scan failure restores originals");
   fake.reject=true;try{a.Toggle();throw new Exception("failure not surfaced");}catch(IOException){}A(!fake.hidden&&!a.Pending,"failed hide never claims success");
   Console.WriteLine("PASS fake-only desktop view tests; no real shell modification");
  }
 }
}