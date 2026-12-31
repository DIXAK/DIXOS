# DIXOS

[English](README.md)

Een eigen startscherm en dashboard voor Windows 11, in de stijl van een tv: grote tegels, bediening met muis,
toetsenbord of controller, en op een tweede scherm een paneel met knoppen voor alles wat je vaak gebruikt.

Versie 2.3. DIXOS is een persoonlijk project en is vooral op één pc getest.

## Wat het kan

- Startscherm met je apps, games (Steam) en mappen, en een wisselknop tussen dit scherm en je gewone bureaublad.
- Paneel voor een tweede scherm: geluid, muziek, Bluetooth, weer, systeemgegevens en schijven.
- HDR, helderheid en kalibreren per scherm; Philips Hue-lampen.
- Controllers (Xbox en PlayStation), ook om de muis te bedienen.
- Bestanden heen en weer met je iPhone of Mac over je eigen wifi, via een QR-code.
- Een Mac zien en besturen (met de gratis programma's Moonlight en Sunshine).
- Installatieprogramma en vragenlijst in het Nederlands of Engels.
- Een vragenlijst bij de eerste start waarin je kiest wat DIXOS wel en niet in Windows aanpast.

## Downloaden

Download `DIXOS-Setup.exe` bij [Releases](https://github.com/DIXAK/DIXOS/releases/latest) en dubbelklik erop.
Zegt Windows "Uw pc is beschermd"? Klik op "Meer informatie" en dan op "Toch uitvoeren": DIXOS heeft geen
betaald keurmerk.

## Wat je nodig hebt

- Windows 11 (64-bit).
- De Microsoft Edge WebView2-runtime (zit standaard in Windows 11).
- Om zelf te bouwen: niets extra's voor de compiler; `csc.exe` van .NET Framework 4 zit al in Windows.
- Twee bestanden uit het NuGet-pakket
  [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2), die niet in deze repository staan.
  Een `.nupkg` is een zip-bestand. Zet deze twee in de map `werk`:
  - `lib\net462\Microsoft.Web.WebView2.Core.dll`
  - `runtimes\win-x64\native\WebView2Loader.dll`

## Bouwen

```powershell
.\werk\bron\bouw.cmd
```

Dit maakt `werk\DixOS.exe`. Start het programma vanuit een map waarin naast `DixOS.exe` ook de twee
WebView2-bestanden en de map `web` (een kopie van `werk\web`) staan. Je instellingen komen dan in de map
`gegevens` ernaast.

### Proefkopie

Een proefkopie draait naast de gewone DIXOS en blijft van Windows af:

```powershell
.\werk\bron\bouw.cmd proef C:\Temp\dixos-proef\DixOS.exe
```

Zet in `C:\Temp\dixos-proef\gegevens\los.txt` op de eerste regel waar de schermen moeten komen
(`x,y,breedte,hoogte`, meerdere schermen met `;` ertussen), bijvoorbeeld `-9000,0,1920,1080` om buiten beeld te
draaien. Let op: knoppen voor apparaten (Bluetooth, geluid) werken ook in een proefkopie echt.

### Installatiebestand

```powershell
.\maken\maak.cmd
```

Dit maakt `DIXOS-Setup.exe` in de map `Voor andere computers`, twee mappen boven `maken`. Zet vooraf in
`maken\priveewoorden.txt` (een woord per regel) wat er niet in mag zitten, zoals je naam en je pc-naam.

## Mappen

| Map | Inhoud |
| --- | --- |
| `werk\bron` | Het programma in C# (WinForms met WebView2) |
| `werk\bron\balk` | De knop in de balk van Seelen UI |
| `werk\web` | De schermen: HTML, CSS en JavaScript (ES-modules), zonder bouwstap |
| `maken` | Het installatieprogramma en de controle voor publiceren |
| `Inlogscherm` | De afbeelding voor het vergrendelscherm en de profielfoto |

De code is geschreven voor de C# 5-compiler van Windows: geen nieuwere taalfuncties gebruiken.

## Privacy

- Instellingen, koppelingen en logins staan alleen op je eigen pc, in de map `gegevens`. Die staat in `.gitignore`.
- Het weer komt van Open-Meteo. Alleen de plaatsnaam die je zoekt en de afgeronde plek worden meegestuurd.

Controle voor je iets publiceert:

```powershell
powershell -ExecutionPolicy Bypass -File .\maken\controleer.ps1
```

## Onderdelen van anderen

Het lettertype Inter en de Microsoft Edge WebView2 SDK; de voorwaarden staan in
[maken/Licenties.txt](maken/Licenties.txt). Namen en logo's van apps en games zijn van hun eigen makers.

## Licentie

De code valt onder de [MIT-licentie](LICENSE). De onderdelen van anderen houden hun eigen voorwaarden.
