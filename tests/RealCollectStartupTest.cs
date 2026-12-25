using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Collections.Generic;
namespace LiteDesk{
 class RealCollectStartupTest{
  [STAThread]static void Main(){
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   var view=new ShellDesktopIconView();bool original=view.Hidden();if(original){Console.WriteLine("SKIP original desktop already hidden");return;}
   DeskApplication app=null;int checks=0;bool passed=false;var flags=BindingFlags.NonPublic|BindingFlags.Instance;var timer=new System.Windows.Forms.Timer{Interval=200};
   try{
    app=new DeskApplication(false,null);
    timer.Tick+=(s,e)=>{
     checks++;
     var snapshot=(CatalogSnapshot)typeof(DeskApplication).GetField("snapshot",flags).GetValue(app);
     var fences=(List<FenceForm>)typeof(DeskApplication).GetField("fences",flags).GetValue(app);
     if(snapshot.All.Count>0&&view.Hidden()){
      int displayed=fences.Sum(f=>((System.Collections.ICollection)typeof(FenceForm).GetField("sourceEntries",flags).GetValue(f)).Count);
      passed=displayed==snapshot.All.Count&&snapshot.Errors.Count==0&&fences.All(f=>f.Visible);
      Console.WriteLine("Actual startup: collected={0}; panel rows={1}; visible panels={2}; native hidden={3}; errors={4}",snapshot.All.Count,displayed,fences.Count(f=>f.Visible),view.Hidden(),snapshot.Errors.Count);
      timer.Stop();app.ExitThread();
     }else if(checks>=35){Console.WriteLine("FAIL startup timeout; collected={0}, hidden={1}, errors={2}",snapshot.All.Count,view.Hidden(),snapshot.Errors.Count);timer.Stop();app.ExitThread();}
    };
    timer.Start();Application.Run(app);
   }finally{timer.Dispose();if(app!=null)app.Dispose();if(view.Hidden()!=original)view.SetHidden(original);}
   Console.WriteLine("After exit original restored={0}",view.Hidden()==original);
   if(!passed||view.Hidden()!=original)Environment.ExitCode=1;
  }
 }
}