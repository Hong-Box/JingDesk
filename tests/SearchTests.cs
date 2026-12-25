using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
namespace LiteDesk {
 internal static class SearchTests {
  static void Must(bool ok,string why){if(!ok)throw new Exception(why);}
  static DeskItem It(string name,string zone,string ext,bool pin=false){return new DeskItem { Name=name,Path=@"X:\Synthetic\"+zone+@"\"+name,ZoneId=zone,Extension=ext,IsPinned=pin};}
  [STAThread] public static int Main(string[] args){
   var c=new DeskConfig(); c.Zones.Add(new ZoneConfig{Id="ref",Title="参考资料"});c.Zones.Add(new ZoneConfig{Id="proj",Title="项目"});
   var s=new CatalogSnapshot(); var x=It("月度报告.pdf","proj",".pdf",true);var y=It("月度草稿.txt","ref",".txt");var z=It("Q4-月度报告.pdf","proj",".pdf");s.All.AddRange(new[]{z,y,x});
   s.ByZone["ref"]=new System.Collections.Generic.List<DeskItem>{x,y};
   var idx=new SearchIndex(c,s);
   Must(idx.Find("月度报告",75).Items[0]==x,"exact/prefix order");
   Must(idx.Find("月度 .PDF 区:参考资料",75).Items.SequenceEqual(new[]{x}),"mixed Chinese extension and additional membership");
   Must(idx.Find("ext:txt zone:ref",75).Items.SequenceEqual(new[]{y}),"ASCII filters");
   Must(idx.Find("not-visible",75).Items.Count==0,"no matches");
   Must(idx.Find("",75).Total==3,"path dedup");
   for(int i=0;i<10000;i++)s.All.Add(It("记录"+i+".md","ref",".md"));
   idx=new SearchIndex(c,s);var sw=Stopwatch.StartNew();var hit=idx.Find("记录 ext:md",75);sw.Stop();
   Must(hit.Total==10000 && hit.Items.Count==75,"bounded results + true total");
   Console.WriteLine("Search 10,000 matches: "+sw.ElapsedMilliseconds+" ms; showing "+hit.Items.Count);
   Application.EnableVisualStyles();
   using(var f=new SearchForm(c,s)){
    f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-20000,-20000);f.Show();Application.DoEvents();f.FocusQuery();
    int opened=0,revealed=0;f.OpenRequested+=delegate(DeskItem a){if(a==x)opened++;};f.RevealRequested+=delegate(DeskItem a){if(a==x)revealed++;};
    f.SetQueryForTest("月度报告"); f.RouteSearchKey(Keys.Down);f.RouteSearchKey(Keys.Up);f.RouteSearchKey(Keys.Control|Keys.Enter);Must(revealed==1,"reveal key event");
    f.Show();f.SetQueryForTest("月度报告"); f.RouteSearchKey(Keys.Enter);Must(opened==1,"open key event");
    f.Show();f.UpdateSnapshot(new CatalogSnapshot());f.SetQueryForTest("");f.RouteSearchKey(Keys.Enter);Must(opened==1,"empty selection safe");
    f.UpdateSnapshot(s);f.SetQueryForTest("月度");Application.DoEvents();
    if(args.Length>0){using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(args[0]);}}
    f.RouteSearchKey(Keys.Escape);Must(!f.Visible,"escape hides");
   }
   Console.WriteLine("PASS SearchTests");return 0;
  }
 }
}