using System;
using System.Drawing;
using System.IO;
using Microsoft.Win32;
namespace LiteDesk{
 internal static class IntegrationTests{
  static int count;
  static void Must(bool v,string label){if(!v)throw new Exception(label);count++;}
  static void Reject(Action f,string label){try{f();}catch(ArgumentException){count++;return;}throw new Exception(label);}
  public static int Main(){
   var left=new Rectangle(-1600,40,1600,960);var main=new Rectangle(0,0,1920,1040);
   Must(DesktopIntegration.Clamp(new Rectangle(-2000,100,400,300),new[]{main,left})==new Rectangle(-1600,100,400,300),"left offscreen");
   Must(DesktopIntegration.Clamp(new Rectangle(1600,800,500,500),new[]{left,main})==new Rectangle(1420,540,500,500),"bottom right");
   Must(DesktopIntegration.Clamp(new Rectangle(-250,100,300,35),new[]{main,left})==new Rectangle(-300,100,300,35),"overlap negative unchanged height");
   Must(DesktopIntegration.Clamp(new Rectangle(0,0,9999,9999),new[]{Rectangle.Empty,main})==main,"oversize invalid monitor");
   Must(DesktopIntegration.Clamp(new Rectangle(int.MaxValue,int.MinValue,-1,0),new[]{main})==new Rectangle(1919,0,1,1),"extreme clamp");
   Must(DesktopIntegration.Clamp(new Rectangle(25,40,45,50),null)==new Rectangle(25,40,45,50),"fallback");
   string baseDir=Path.Combine(Path.GetTempPath(),"LiteDesk-integrate-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(baseDir);
   string file=Path.Combine(baseDir,"test (1)& 2.txt");try{
    File.WriteAllText(file,"synthetic");
    Must(DesktopIntegration.ExistingLocal(file)==file,"ordinary local path with literals");
    Must(DesktopIntegration.ExistingLocal(baseDir)==baseDir,"ordinary folder");
    try{DesktopIntegration.ExistingLocal(Path.Combine(baseDir,"missing"));throw new Exception("missing");}catch(FileNotFoundException){count++;}
    foreach(var path in new[]{@"\\server\share\a",@"\\?\C:\test",@"C:foo",@"C:\test\..\other",@"C:\temp\a:b",@"C:\temp\con.txt",@"C:\temp\AUX",@"C:\temp\aux .txt",@"C:\temp\sub." ,"https://example.invalid/a","\"C:\\a.exe\" /test"}){string p=path;Reject(delegate{DesktopIntegration.NormalizeLocal(p);},p);}
    Must(!DesktopIntegration.AllowAttributes(FileAttributes.System,false),"system");
    Must(!DesktopIntegration.AllowAttributes(FileAttributes.ReparsePoint,false),"reparse");
    Must(!DesktopIntegration.AllowAttributes(FileAttributes.ReparsePoint,true),"reparse ancestor");
   }finally{if(File.Exists(file))File.Delete(file);Directory.Delete(baseDir);}
   string q="\"C:\\Test Folder\\LiteDesk.exe\"";
   Must(DesktopIntegration.MakeCommand(@"C:\Test Folder\LiteDesk.exe")==q,"exact startup quote");
   Must(DesktopIntegration.StartupAction(false,null,RegistryValueKind.None,q,true)==1,"create");
   Must(DesktopIntegration.StartupAction(true,q,RegistryValueKind.String,q,false)==-1,"remove owned only");
   Must(DesktopIntegration.StartupAction(true,q,RegistryValueKind.String,q,true)==0,"idempotent");
   Must(DesktopIntegration.StartupAction(false,null,RegistryValueKind.None,q,false)==0,"disable absent");
   Must(DesktopIntegration.StartupAction(true,q+" -flag",RegistryValueKind.String,q,true)==2,"foreign text");
   Must(DesktopIntegration.StartupAction(true,q,RegistryValueKind.ExpandString,q,false)==2,"foreign type");
   Console.WriteLine("Integration: "+count+" assertions passed; no shell launch, registry writes or hotkey registration.");return 0;
  }
 }
}
