# Maakt van de bestanden in ..\werk één installatiebestand: DIXOS-Setup.exe
# Gewoon gebruiken: dubbelklik op maak.cmd. Met -Proef komt er een proefversie met eigen namen in de map tijdelijk.
param([switch]$Proef)
$ErrorActionPreference = 'Stop'
$hier = Split-Path -Parent $MyInvocation.MyCommand.Path; $werk = Join-Path (Split-Path -Parent $hier) 'werk'; $tijd = Join-Path $hier 'tijdelijk'; $pak = Join-Path $tijd 'pakket'
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; $wm = 'C:\Windows\System32\WinMetadata'
function Stop-Maken($t) { Write-Host ''; Write-Host "GESTOPT: $t" -ForegroundColor Red; exit 1 }

Write-Host '1. Map leegmaken'
if (Test-Path -LiteralPath $pak) { if (-not $pak.EndsWith('\maken\tijdelijk\pakket')) { Stop-Maken 'rare map' }; Remove-Item -LiteralPath $pak -Recurse -Force }
New-Item -ItemType Directory -Force $pak | Out-Null

Write-Host '2. Programma bouwen'
& (Join-Path $werk 'bron\bouw.cmd') $(if ($Proef) { 'proef' } else { 'echt' }) (Join-Path $pak 'DixOS.exe'); if ($LASTEXITCODE -ne 0) { Stop-Maken 'het programma bouwt niet' }
$eig = [IO.File]::ReadAllText((Join-Path $werk 'bron\Eigenschappen.cs')); $versie = [regex]::Match($eig, 'AssemblyVersion\("([\d.]+)"\)').Groups[1].Value; if (-not $versie) { Stop-Maken 'geen versienummer gevonden' }

Write-Host '3. Bestanden verzamelen'
foreach ($d in 'Microsoft.Web.WebView2.Core.dll', 'WebView2Loader.dll') { Copy-Item -LiteralPath (Join-Path $werk $d) $pak }
$web = Join-Path $werk 'web'; foreach ($f in Get-ChildItem -LiteralPath $web -Recurse -File) {
    $rel = $f.FullName.Substring($web.Length + 1); if ($rel -like 'iconen\*' -or $rel -like '*\LEESMIJ.txt') { continue } # iconen zijn van de maker van dit pakket zelf
    $naar = Join-Path $pak "web\$rel"; New-Item -ItemType Directory -Force (Split-Path -Parent $naar) | Out-Null; Copy-Item -LiteralPath $f.FullName $naar
}
Copy-Item -LiteralPath (Join-Path $hier 'Licenties.txt') $pak
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $hier) 'Inlogscherm\DIXOS-profiel.png') (Join-Path $pak 'profiel.png')

Write-Host '4. Controleren dat er niets persoonlijks in zit'
$mag = '^(DixOS\.exe|Microsoft\.Web\.WebView2\.Core\.dll|WebView2Loader\.dll|Licenties\.txt|profiel\.png|web\\[a-z]+\.(js|css|html)|web\\lettertypes\\[a-z-]+\.woff2)$'
# priveewoorden.txt (een woord per regel) is van jezelf en staat niet in de repository
$lijst = Join-Path $hier 'priveewoorden.txt'; $woorden = @(); if (Test-Path -LiteralPath $lijst) { $woorden = Get-Content -LiteralPath $lijst -Encoding UTF8 | Where-Object { $_.Trim() } } else { Write-Host 'Let op: geen priveewoorden.txt, alleen de bestandsnamen worden gecontroleerd' -ForegroundColor Yellow }
$l1 = [Text.Encoding]::GetEncoding(28591)
foreach ($f in Get-ChildItem -LiteralPath $pak -Recurse -File) {
    $rel = $f.FullName.Substring($pak.Length + 1); if ($rel -notmatch $mag) { Stop-Maken "onverwacht bestand: $rel" }
    $b = [IO.File]::ReadAllBytes($f.FullName); $teksten = @($l1.GetString($b), [Text.Encoding]::UTF8.GetString($b), [Text.Encoding]::Unicode.GetString($b)); if ($b.Length -gt 1) { $teksten += [Text.Encoding]::Unicode.GetString($b, 1, $b.Length - 1) }
    foreach ($w in $woorden) { foreach ($t in $teksten) { if ($t.IndexOf($w, [StringComparison]::OrdinalIgnoreCase) -ge 0) { Stop-Maken "het woord '$w' staat in $rel" } } }
}

Write-Host '5. Inpakken'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = Join-Path $tijd 'pakket.zip'; if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
$z = [IO.Compression.ZipFile]::Open($zip, 'Create'); try { foreach ($f in Get-ChildItem -LiteralPath $pak -Recurse -File | Sort-Object FullName) { [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $f.FullName.Substring($pak.Length + 1).Replace('\', '/'), 'Optimal') | Out-Null } } finally { $z.Dispose() }

Write-Host '6. Installatieprogramma bouwen'
[IO.File]::WriteAllText((Join-Path $tijd 'Eigenschappen.cs'), (($eig -replace 'Startscherm en dashboard', 'DIXOS installeren') -replace 'AssemblyTitle\("DIXOS"\)', 'AssemblyTitle("DIXOS installeren")'))
if ($Proef) { $uit = Join-Path $tijd 'DIXOS-Setup-proef.exe' } else { $map = Join-Path (Split-Path -Parent (Split-Path -Parent $hier)) 'Voor andere computers'; New-Item -ItemType Directory -Force $map | Out-Null; $uit = Join-Path $map 'DIXOS-Setup.exe' }
$o = @('/nologo', '/utf8output', '/target:winexe', '/platform:anycpu', '/optimize+', '/warn:3', '/nowarn:0162', "/out:$uit", "/win32manifest:$hier\setup\setup.manifest", "/win32icon:$werk\bron\dixos.ico", "/resource:$zip,pakket.zip", "/resource:$hier\setup\venster.xaml,venster.xaml", "/resource:$hier\setup\seelen.json,seelen.json", "/resource:$werk\bron\dixos.ico,dixos.ico")
foreach ($r in "$fw\WPF\PresentationCore.dll", "$fw\WPF\PresentationFramework.dll", "$fw\WPF\WindowsBase.dll", "$fw\System.Xaml.dll", "$fw\System.IO.Compression.dll", "$fw\System.Runtime.WindowsRuntime.dll", "$fw\System.Runtime.dll", "$fw\System.Runtime.InteropServices.WindowsRuntime.dll", "$fw\Microsoft.CSharp.dll", "$wm\Windows.Foundation.winmd", "$wm\Windows.Storage.winmd", "$wm\Windows.System.winmd") { $o += "/r:$r" }
if ($Proef) { $o += '/define:PROEF' }; foreach ($c in Get-ChildItem -LiteralPath (Join-Path $hier 'setup') -Filter *.cs) { $o += $c.FullName }; $o += (Join-Path $tijd 'Eigenschappen.cs'); $o += (Join-Path $werk 'bron\Taal.cs')
& "$fw\csc.exe" $o; if ($LASTEXITCODE -ne 0) { Stop-Maken 'het installatieprogramma bouwt niet' }
Write-Host ''; Write-Host ("Klaar: {0}  (versie {1}, {2:N1} MB)" -f $uit, $versie, ((Get-Item -LiteralPath $uit).Length / 1MB)) -ForegroundColor Green
