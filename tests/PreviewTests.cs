using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using LiteDesk;
class PreviewTests {
 static void Pause(int ms){var end=DateTime.UtcNow.AddMilliseconds(ms);do{Application.DoEvents();Thread.Sleep(10);}while(DateTime.UtcNow<end);}
 static Bitmap Frame(Form f){var b=new Bitmap(f.Width,f.Height,PixelFormat.Format32bppArgb);f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));return b;}
 static void Fit(Graphics g,Bitmap b,Rectangle dst,float alpha){using(var ia=new ImageAttributes()){ia.SetColorMatrix(new ColorMatrix(new float[][]{new[]{1f,0,0,0,0},new[]{0f,1,0,0,0},new[]{0f,0,1,0,0},new[]{0f,0,0,alpha,0},new[]{0f,0,0,0,1f}}));g.DrawImage(b,dst,0,0,b.Width,b.Height,GraphicsUnit.Pixel,ia);}}
 [STAThread]static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);string root=args[0];Directory.CreateDirectory(root);string files=Path.Combine(root,"fixture");Directory.CreateDirectory(files);
  File.Copy(Application.ExecutablePath,Path.Combine(files,"示例应用.exe"));foreach(string name in new[]{"工作计划.txt","项目说明.md","预算表.xlsx","素材包.zip","旅行照片.png"})File.WriteAllText(Path.Combine(files,name),"synthetic");
  Directory.CreateDirectory(Path.Combine(files,"研发项目"));var cfg=DeskDefaults.Create(new Rectangle(0,0,1920,1080));var snap=Catalog.Scan(cfg,files,CancellationToken.None);
  var items=snap.All;var keys=new[]{"rose","forest","smoke","crimson","crystal","ocean"};
  using(var sheet=new Bitmap(1800,1180))using(var g=Graphics.FromImage(sheet)){
   using(var bg=new LinearGradientBrush(new Rectangle(0,0,1800,1180),Color.FromArgb(57,94,119),Color.FromArgb(22,28,47),28))g.FillRectangle(bg,0,0,1800,1180);
   using(var brush=new SolidBrush(Color.FromArgb(60,112,171,195))){g.FillEllipse(brush,820,-280,1320,1030);g.FillEllipse(brush,-360,320,880,880);}
   using(var title=new Font("Microsoft YaHei UI",28,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("简境桌面 · 原生玻璃分区 / 合成壁纸展示",title,Brushes.White,42,28);
   using(var subtitle=new Font("Microsoft YaHei UI",17,FontStyle.Regular,GraphicsUnit.Pixel))g.DrawString("真实 WinForms 分区截图，按主题透明度合成；未读取用户桌面壁纸",subtitle,Brushes.Gainsboro,44,65);
   var forms=new List<FenceForm>();
   for(int i=0;i<keys.Length;i++){var z=new ZoneConfig{Id="preview"+i,Title="桌面示例",Kind="desktop",Accent="#80D8C8",X=-18000,Y=-18000,Width=540,Height=350,View="grid"};var f=new FenceForm(z,keys[i],false);f.Opacity=0;f.ShowInTaskbar=false;f.Location=new Point(-18000,-18000);f.UpdateItems(items);using(var temp=Frame(f)){}forms.Add(f);}
   Pause(700);
   using(var label=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel))for(int i=0;i<keys.Length;i++){
    int x=40+(i%3)*590,y=124+(i/3)*495;var t=DeskTheme.Get(keys[i]);g.DrawString(t.Label+"  "+Math.Round(t.FenceOpacity*100)+"%",label,Brushes.White,x,y);
    using(var bmp=Frame(forms[i]))Fit(g,bmp,new Rectangle(x,y+40,540,375),(float)t.FenceOpacity);
   }
   foreach(var f in forms)f.Dispose();sheet.Save(Path.Combine(root,"玻璃主题预览.png"));
  }
  using(var w=new DeskWidgets(root,"crystal",true)){
   w.ShowClock();w.ShowCalendar();foreach(Form f in Application.OpenForms.Cast<Form>().ToArray()){f.Opacity=0;f.Location=new Point(-18000,-18000);}
   Pause(80);foreach(Form f in Application.OpenForms.Cast<Form>().ToArray())if(f.Name=="deskClock"||f.Name=="deskCalendar")using(var b=Frame(f))b.Save(Path.Combine(root,f.Name+".png"));
  }
  Console.WriteLine("PASS preview generated from synthetic forms only");return 0;
 }
}