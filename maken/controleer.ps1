# Controleert voor het publiceren of er iets persoonlijks in de repository of in de git-geschiedenis staat.
# Zet je eigen woorden (naam, woonplaats, pc-naam, mapnamen) in maken\priveewoorden.txt, een per regel.
$ErrorActionPreference = 'Continue'
Set-Location (Split-Path -Parent $PSScriptRoot)
$lijst = Join-Path $PSScriptRoot 'priveewoorden.txt'
if (-not (Test-Path -LiteralPath $lijst)) { Write-Host "Geen $lijst gevonden." -ForegroundColor Red; exit 2 }
$woorden = Get-Content -LiteralPath $lijst -Encoding UTF8 | Where-Object { $_.Trim() }
$mis = 0
function Meld($t) { Write-Host $t -ForegroundColor Red; $script:mis++ }

foreach ($w in $woorden) {
    foreach ($f in @(git grep --untracked -I -i -l -F -e $w -- .)) { Meld "'$w' staat in $f" }
    foreach ($f in @(git ls-files --cached --others --exclude-standard | Where-Object { $_.IndexOf($w, [StringComparison]::OrdinalIgnoreCase) -ge 0 })) { Meld "'$w' staat in de bestandsnaam $f" }
    $oud = @(git log --all -i --format=%h "-G$([regex]::Escape($w).Replace('\ ', ' '))")
    if ($oud) { Meld "'$w' staat in de geschiedenis: $($oud -join ' ')" }
    $bericht = @(git log --all -i -F "--grep=$w" --format=%h)
    if ($bericht) { Meld "'$w' staat in een commitbericht: $($bericht -join ' ')" }
    $maker = @(git log --all --format='%an %ae %cn %ce' | Where-Object { $_.IndexOf($w, [StringComparison]::OrdinalIgnoreCase) -ge 0 } | Select-Object -First 1)
    if ($maker) { Meld "'$w' staat bij de maker van een commit" }
}

$verboden = '(^|/)(Home|gegevens|Opstarten|origineel)/|\.(log|lnk|exe|dll)$|priveewoorden'
foreach ($f in @(git ls-files | Where-Object { $_ -match $verboden })) { Meld "hoort niet in de repository: $f" }
foreach ($f in @(git log --all --name-only --format= | Sort-Object -Unique | Where-Object { $_ -match $verboden })) { Meld "stond ooit in de geschiedenis: $f" }

if ($mis) { Write-Host "$mis punt(en) gevonden."; exit 1 }
Write-Host 'Niets persoonlijks gevonden.' -ForegroundColor Green
