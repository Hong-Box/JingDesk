$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
function Rounded($x,$y,$w,$h,$r) {
 $p=[Drawing.Drawing2D.GraphicsPath]::new();$d=2*$r
 $p.AddArc($x,$y,$d,$d,180,90);$p.AddArc($x+$w-$d,$y,$d,$d,270,90);$p.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90);$p.AddArc($x,$y+$h-$d,$d,$d,90,90);$p.CloseFigure();return $p
}
function Color($hex){[Drawing.ColorTranslator]::FromHtml($hex)}
$b=[Drawing.Bitmap]::new(512,512,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g=[Drawing.Graphics]::FromImage($b);$g.Clear([Drawing.Color]::Transparent);$g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
$bg=Rounded 12 12 488 488 104
$brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(512,512),(Color '#233B55'),(Color '#0A1828'))
$edge=[Drawing.Pen]::new((Color '#709CB9'),3)
$g.FillPath($brush,$bg);$g.DrawPath($edge,$bg);$edge.Dispose();$brush.Dispose();$bg.Dispose()
$light=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(116,133),[Drawing.Point]::new(367,382),(Color '#E0FAFF'),(Color '#75CFE8'))
$p=Rounded 116 133 108 116 22;$g.FillPath($light,$p);$p.Dispose()
$jp=[Drawing.Drawing2D.GraphicsPath]::new();$jp.AddLine(278,153,367,153);$jp.AddLine(367,153,367,302);$jp.AddBezier(367,302,367,351,338,382,290,382);$jp.AddLine(290,382,239,382);$jp.AddBezier(239,382,193,382,162,354,162,312)
$pen=[Drawing.Pen]::new($light,48);$pen.StartCap=[Drawing.Drawing2D.LineCap]::Round;$pen.EndCap=[Drawing.Drawing2D.LineCap]::Round;$pen.LineJoin=[Drawing.Drawing2D.LineJoin]::Round
$g.DrawPath($pen,$jp);$pen.Dispose();$jp.Dispose();$light.Dispose()
$hl=[Drawing.Pen]::new([Drawing.Color]::FromArgb(87,255,255,255),4);$hl.StartCap=[Drawing.Drawing2D.LineCap]::Round;$hl.EndCap=[Drawing.Drawing2D.LineCap]::Round;$g.DrawLine($hl,139,155,201,155);$hl.Dispose();$g.Dispose()
$b.Save((Join-Path $PSScriptRoot 'assets\logo-512.png'),[Drawing.Imaging.ImageFormat]::Png)
$frames=New-Object System.Collections.Generic.List[object]
foreach($size in @(16,24,32,48,64,128,256)){
 $bmp=[Drawing.Bitmap]::new($size,$size,[Drawing.Imaging.PixelFormat]::Format32bppArgb);$gg=[Drawing.Graphics]::FromImage($bmp);$gg.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic;$gg.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
 $gg.DrawImage($b,0,0,$size,$size);$gg.Dispose()
 $ms=[IO.MemoryStream]::new();$bmp.Save($ms,[Drawing.Imaging.ImageFormat]::Png);$frames.Add([pscustomobject]@{Size=$size;Bytes=$ms.ToArray()});$ms.Dispose();$bmp.Dispose()
}
$b.Dispose();$fs=[IO.File]::Create((Join-Path $PSScriptRoot 'src\desk.ico'));$bw=[IO.BinaryWriter]::new($fs)
try{ $bw.Write([uint16]0);$bw.Write([uint16]1);$bw.Write([uint16]$frames.Count);$offset=6+16*$frames.Count
 foreach($f in $frames){ $dim=if($f.Size -eq 256){0}else{$f.Size};$bw.Write([byte]$dim);$bw.Write([byte]$dim);$bw.Write([byte]0);$bw.Write([byte]0);$bw.Write([uint16]1);$bw.Write([uint16]32);$bw.Write([uint32]$f.Bytes.Length);$bw.Write([uint32]$offset);$offset+=$f.Bytes.Length }
 foreach($f in $frames){$bw.Write([byte[]]$f.Bytes)}
}finally{$bw.Dispose();$fs.Dispose()}