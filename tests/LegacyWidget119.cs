using System;
using System.IO;
using System.Linq;
using System.Drawing;
namespace LiteDesk{
 class LegacyWidget119{
 static int Main(){try{
 string root=Path.Combine(Path.GetTempPath(),"LiteDesk119-legacy-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var f=Path.Combine(root,"widgets.json");
 File.WriteAllText(f,"{\"ToolboxOpen\":true,\"Toolbox\":{\"X\":99,\"Y\":99,\"Set\":true},\"ClockOpen\":false,\"NoteOpen\":false,\"NoteText\":\"旧便签\",\"Note\":{\"X\":123,\"Y\":456,\"Set\":true},\"Todos\":[{\"Date\":\"2026-12-25\",\"Title\":\"旧待办\"}]}");
 var s=WidgetsState.Read(f);if(s.NoteText!="旧便签"||s.NoteOpen||s.ClockOpen||s.Note.X!=123||s.Todos.Count!=1||s.Todos[0].Title!="旧待办")throw new Exception("legacy widget data lost");
 s.Write(f);if(File.ReadAllText(f).Contains("Toolbox"))throw new Exception("obsolete state serialized");
 Console.WriteLine("PASS obsolete toolbox settings ignored, data and custom visibility retained");return 0;
 }catch(Exception e){Console.WriteLine("FAIL "+e.Message);return 1;}}
 }
}