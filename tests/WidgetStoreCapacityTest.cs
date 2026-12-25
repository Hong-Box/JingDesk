using System;
using System.IO;
using LiteDesk;
class WidgetStoreCapacityTest {
 static int Main(){try{
 var root=Path.Combine(Path.GetTempPath(),"LiteDesk-capacity-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var file=Path.Combine(root,"widgets.json");
 var s=new WidgetsState();for(int i=0;i<3500;i++)s.Todos.Add(new WidgetsTodo{Date="2026-12-25",Title=new String('任',200),Description=new String('务',500),Time="10:40"});
 s.Write(file);var back=WidgetsState.Read(file);if(back.Todos.Count!=3500||back.Todos[3499].Description.Length!=500)throw new Exception("Valid large todo store did not round-trip, bytes="+new FileInfo(file).Length+" returned "+back.Todos.Count);
 Console.WriteLine("PASS 3500 long Chinese tasks, "+new FileInfo(file).Length+" bytes");return 0;
 }catch(Exception ex){Console.WriteLine("FAIL "+ex.Message);return 1;}}
}