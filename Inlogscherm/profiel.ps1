# Maakt de DIXOS-profielfoto (1080x1080). Windows knipt hem rond, dus alles staat in het midden.
Add-Type -AssemblyName System.Drawing
$b = New-Object Drawing.Bitmap 1080, 1080
$g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
$g.Clear([Drawing.Color]::FromArgb(11, 13, 22))
function Gloed($x, $y, $straal, $kleur) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath; $p.AddEllipse($x - $straal, $y - $straal, 2 * $straal, 2 * $straal)
    $q = New-Object Drawing.Drawing2D.PathGradientBrush $p
    $q.CenterColor = [Drawing.Color]::FromArgb(150, $kleur); $q.SurroundColors = @([Drawing.Color]::FromArgb(0, $kleur))
    $g.FillPath($q, $p)
}
$teal = [Drawing.Color]::FromArgb(94, 226, 232); $blauw = [Drawing.Color]::FromArgb(84, 148, 255); $paars = [Drawing.Color]::FromArgb(158, 104, 255)
Gloed 180 900 640 $teal; Gloed 920 880 640 $paars; Gloed 560 1080 600 $blauw
$vlak = New-Object Drawing.Rectangle 90, 90, 900, 900
$rand = New-Object Drawing.Drawing2D.LinearGradientBrush $vlak, $teal, $paars, 45.0
$g.DrawEllipse((New-Object Drawing.Pen $rand, 18), $vlak)
$letter = New-Object Drawing.Font 'Segoe UI', 230, ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)
$maat = [Drawing.StringFormat]::GenericTypographic
$a = $g.MeasureString('DIX', $letter, 2000, $maat).Width; $c = $g.MeasureString('OS', $letter, 2000, $maat).Width
$x = (1080 - $a - $c - 22) / 2
$g.DrawString('DIX', $letter, [Drawing.Brushes]::White, $x, 380, $maat)
$g.DrawString('OS', $letter, (New-Object Drawing.SolidBrush $teal), ($x + $a + 22), 380, $maat)
$g.Dispose(); $b.Save("$PSScriptRoot\DIXOS-profiel.png"); $b.Dispose()
