# DIXOS

[Nederlands](README.nl.md)

**Your Windows 11 PC, with a console-style home screen and a touch-friendly dashboard on your second monitor.**

![The DIXOS home screen](docs/home.jpg)

**[Download DIXOS 2.1](https://github.com/DIXAK/DIXOS/releases/latest)**

The installer and first-start questionnaire are in English or Dutch; the home screen and dashboard are still in Dutch. DIXOS is a personal project and has mostly been tested on one PC.

## The home screen

Big tiles for your apps, Steam games and folders, readable from the couch. Use it with a mouse, a keyboard or an
Xbox or PlayStation controller. One button takes you back to your normal desktop.

## The second-screen dashboard

<img src="docs/panel.jpg" alt="The dashboard on a portrait monitor" width="360">

Weather, apps, sound, music, Bluetooth, brightness, system load and drives, all one click away.

- **Make it yours:** drag blocks around, make them bigger or smaller and add widgets (calendar, timer, note).
- **Portrait or landscape:** rotate with one button, the layout follows.

![The dashboard in landscape](docs/landscape.jpg)

## DIXOLED: burn-in protection

<img src="docs/dixoled.jpg" alt="DIXOLED settings" width="520">

Dims the interface, dims further when you are away and nudges the picture now and then.

## You decide what changes

<img src="docs/setup.jpg" alt="The first-start questionnaire" width="420">

On first start a short questionnaire lets you choose what DIXOS may and may not change in Windows.

## Also included

- HDR switch and calibration per monitor. Brightness is locked, with a hint, while HDR is on.
- A viewing-distance helper that suggests a Windows scaling setting.
- Send files to and from your iPhone or Mac over your own Wi-Fi with a QR code.
- Philips Hue lights.
- View and control a Mac with the free apps Moonlight and Sunshine.
- Mac-style window buttons, and optionally a top bar and dock through Seelen UI.

## Install

1. Download `DIXOS-Setup.exe` from [Releases](https://github.com/DIXAK/DIXOS/releases/latest) and run it.
2. Windows may say "Windows protected your PC". Click **More info**, then **Run anyway**. DIXOS is not code-signed.
3. Answer the questionnaire.

You need Windows 11 (64-bit) with the Microsoft Edge WebView2 runtime, which Windows 11 already includes.

## Privacy

Settings, pairings and logins stay on your own PC. For the weather, only the place name you search and a rounded
location are sent to Open-Meteo.

## Build it yourself

No extra compiler is needed: `csc.exe` from .NET Framework 4 is part of Windows. Put these two files from the
[Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) NuGet package (a `.nupkg` is a zip)
in the `werk` folder:

- `lib\net462\Microsoft.Web.WebView2.Core.dll`
- `runtimes\win-x64\native\WebView2Loader.dll`

Then run:

```powershell
.\werk\bron\bouw.cmd
```

The source is in `werk\bron` (C# 5, WinForms and WebView2) and `werk\web` (HTML, CSS and ES modules); the installer is
in `maken`. More detail, including how to run a test copy, is in the [Dutch README](README.nl.md).

## License

[MIT](LICENSE). Third-party parts (the Inter font and the WebView2 SDK) keep their own terms, see
[maken/Licenties.txt](maken/Licenties.txt). App and game names and logos belong to their owners.
