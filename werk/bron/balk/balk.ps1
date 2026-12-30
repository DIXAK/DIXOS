# Zet "DIXOS" linksboven in de balk van Seelen UI, op de plek van je naam. Klik erop = wisselen tussen Big Picture en bureaublad.
#   balk.ps1 -Nu      direct zichtbaar maken in de balk die nu draait (geen herstart nodig)
#   balk.ps1 -Vast    onthouden, zodat het er na een herstart ook staat
#   balk.ps1 -Terug   alles weer zoals het was (je naam terug)
#   balk.ps1          alleen laten zien hoe het nu staat
# Draai dit in een gewoon PowerShell-venster of het Terminal-paneel. De Claude-app zelf schrijft in een eigen kopie van AppData.
param([switch]$Nu, [switch]$Vast, [switch]$Terug)
$ErrorActionPreference = 'Stop'
$map = Split-Path -Parent $MyInvocation.MyCommand.Path
# dixos.yml is een sjabloon: vul in waar de snelkoppeling op deze pc staat (balk.ps1 staat in werk\bron\balk)
$lnk = Join-Path (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $map))) 'Home\gegevens\DIXOS.lnk'
$bron = Join-Path $env:TEMP 'dixos-balk.yml'
[IO.File]::WriteAllText($bron, [IO.File]::ReadAllText("$map\dixos.yml").Replace('__SNELKOPPELING__', $lnk.Replace('\', '\\\\')))
$gegevens = "$env:APPDATA\com.seelen.seelen-ui"; $balk = "$gegevens\data\seelen-fancy-toolbar\state.yml"; $kopie = "$map\origineel"
$pakket = (Get-AppxPackage Seelen.SeelenUI).InstallLocation; $slu = "$pakket\slu.exe"; $utf8 = New-Object Text.UTF8Encoding($false)

# In de vaste indeling staat het onder een eigen nummer; het sjabloon komt uit hetzelfde bestand als de directe versie
$nummer = '5d1ca805-0b1c-4e0a-9c51-d1ca805ba1c0'; $naam = "- '@seelen/tb-user-menu'`n"
$zoek = "(?m)^- id: $nummer[^\n]*\n(?:[ \t][^\n]*\n|\n)*"
$m = [regex]::Match(([IO.File]::ReadAllText($bron) -replace "`r", ''), '(?ms)^  template: \|-\n(.*?)^  style:\n(.*)\z'); if (-not $m.Success) { "sjabloon niet gevonden in $map\dixos.yml"; exit 1 }
$eigen = "- id: $nummer`n  scopes:`n  - User`n  template: |-`n" + $m.Groups[1].Value + "  render: null`n  canvasSize: null`n  tooltip: null`n  badge: null`n  onClick: null`n  onWheelUp: null`n  onWheelDown: null`n  style:`n" + $m.Groups[2].Value.TrimEnd() + "`n  remoteData: {}`n"

# Reservekopie: alleen de eerste keer, zodat het echte origineel bewaard blijft
if (($Nu -or $Vast) -and -not (Test-Path -LiteralPath "$kopie\state.yml")) {
    New-Item -ItemType Directory -Force $kopie | Out-Null; Copy-Item -LiteralPath $balk "$kopie\state.yml"; Copy-Item -LiteralPath "$gegevens\settings.json" "$kopie\settings.json"; "reservekopie gemaakt in $kopie"
}
if ($Nu) { & $slu resource load plugin $bron; "direct laden: code $LASTEXITCODE" }
if ($Vast) {
    $t = [IO.File]::ReadAllText($balk); $n = ([regex]::Matches($t, [regex]::Escape($naam))).Count
    if ([regex]::IsMatch($t, $zoek)) { $nieuw = [regex]::Replace($t, $zoek, { param($x) $eigen }) } elseif ($n -eq 1) { $nieuw = $t.Replace($naam, $eigen) } else { "je naam staat $n keer in de indeling, verwacht 1; niets veranderd"; exit 1 }
    if ($nieuw -ne $t) { [IO.File]::WriteAllText($balk, $nieuw, $utf8); 'vastgelegd' } else { 'stond er al goed in' }
}
if ($Terug) {
    $t = [IO.File]::ReadAllText($balk); if ([regex]::IsMatch($t, $zoek)) { [IO.File]::WriteAllText($balk, [regex]::Replace($t, $zoek, { param($x) $naam }), $utf8); 'indeling teruggezet' }
    & $slu resource load plugin "$pakket\static\widgets\user\toolbar-plugin.yml"; "je naam direct terug: code $LASTEXITCODE"
}
$t = [IO.File]::ReadAllText($balk); "na een herstart staat er: " + $(if ([regex]::IsMatch($t, $zoek)) { 'DIXOS' } elseif ($t.Contains($naam)) { 'je naam' } else { 'iets anders (zelf aangepast)' }); "laatst gewijzigd: $((Get-Item -LiteralPath $balk).LastWriteTime)"
