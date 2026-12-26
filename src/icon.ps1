# Draws Suat.ico: a winding road sign, its curve an S.
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($s in 256, 64, 48, 32, 16) {
  $b = New-Object Drawing.Bitmap $s, $s; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.ScaleTransform($s / 256, $s / 256)
  $yellow = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 199, 44)); $ink = [Drawing.Color]::FromArgb(23, 25, 26)
  $line = New-Object Drawing.Pen $ink, $(if ($s -lt 40) { 13 } else { 9 }); $line.LineJoin = 'Round'; $curve = New-Object Drawing.Pen $ink, 25; $curve.StartCap = $curve.EndCap = 'Round'
  $m = $g.Transform.Clone(); $g.TranslateTransform(128, 128); $g.RotateTransform(45)
  $r = { param($a, $c) $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = 2 * $c; $p.AddArc(-$a, -$a, $d, $d, 180, 90); $p.AddArc($a - $d, -$a, $d, $d, 270, 90); $p.AddArc($a - $d, $a - $d, $d, $d, 0, 90); $p.AddArc(-$a, $a - $d, $d, $d, 90, 90); $p.CloseFigure(); $p }
  $g.FillPath($yellow, (& $r 88 20)); if ($s -gt 24) { $g.DrawPath($line, (& $r 71 12)) }; $g.Transform = $m
  $p = New-Object Drawing.Drawing2D.GraphicsPath; $p.AddBezier(158, 88, 142, 71, 101, 73, 101, 98); $p.AddBezier(101, 98, 101, 128, 160, 122, 160, 154); $p.AddBezier(160, 154, 160, 182, 116, 184, 97, 164); $g.DrawPath($curve, $p)
  $g.Dispose(); $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , @($s, $m.ToArray())
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$PSScriptRoot\Suat.ico")); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count); $at = 6 + 16 * $pngs.Count
foreach ($p in $pngs) { $d = [byte]($p[0] % 256); $w.Write($d); $w.Write($d); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$p[1].Length); $w.Write([uint32]$at); $at += $p[1].Length }
foreach ($p in $pngs) { $w.Write([byte[]]$p[1]) }; $w.Dispose()
