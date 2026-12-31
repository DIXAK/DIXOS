<div align="center">

# DIXOS

**A console-style home screen and a glass dashboard for your desktop PC.**

[![Release](https://img.shields.io/github/v/release/DIXAK/DIXOS?label=release)](https://github.com/DIXAK/DIXOS/releases/latest)
[![Build](https://github.com/DIXAK/DIXOS/actions/workflows/release.yml/badge.svg)](https://github.com/DIXAK/DIXOS/actions/workflows/release.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
![macOS preview](https://img.shields.io/badge/macOS-preview-999999)
[![MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

[Download](#download) · [Features](#features) · [How it is built](#how-it-is-built) · [Nederlands](README.nl.md)

<img src="docs/home.jpg" alt="The DIXOS home screen" width="900">

</div>

## Download

| System | Download | Branch |
| --- | --- | --- |
| **Windows 11** (64-bit) | [`DIXOS-Setup.exe`](https://github.com/DIXAK/DIXOS/releases/latest/download/DIXOS-Setup.exe) | [`windows`](https://github.com/DIXAK/DIXOS/tree/windows) |
| **macOS**, Apple silicon (preview) | [`DIXOS-mac-arm64.zip`](https://github.com/DIXAK/DIXOS/releases/latest/download/DIXOS-mac-arm64.zip) | [`macos`](https://github.com/DIXAK/DIXOS/tree/macos) |
| **macOS**, Intel (preview) | [`DIXOS-mac-x64.zip`](https://github.com/DIXAK/DIXOS/releases/latest/download/DIXOS-mac-x64.zip) | [`macos`](https://github.com/DIXAK/DIXOS/tree/macos) |

The builds are not code-signed.

- **Windows:** if you see "Windows protected your PC", click **More info**, then **Run anyway**.
- **macOS:** unzip, move `DIXOS.app` to Applications and, if macOS refuses to open it, run
  `xattr -cr /Applications/DIXOS.app` in Terminal.

## Features

**Home screen.** Large tiles for apps, Steam games and folders, readable from the couch, controlled with mouse,
keyboard or an Xbox or PlayStation controller.

**Second-screen dashboard.** Weather, apps, sound, music, brightness, system load and drives. Drag blocks around,
resize them and add widgets. Portrait or landscape.

<div align="center">
<img src="docs/panel.jpg" alt="The dashboard on a portrait monitor" width="320">
<br><br>
<img src="docs/landscape.jpg" alt="The dashboard in landscape" width="900">
</div>

**Display care (Windows).** HDR switch and calibration per monitor, and DIXOLED burn-in protection that dims the
interface and shifts the picture now and then.

<div align="center"><img src="docs/dixoled.jpg" alt="DIXOLED settings" width="520"></div>

**You decide what changes (Windows).** A first-start questionnaire lets you choose what DIXOS may change.

<div align="center"><img src="docs/setup.jpg" alt="The first-start questionnaire" width="380"></div>

**Also:** Bluetooth, Philips Hue, file sharing with iPhone or Mac over your own Wi-Fi with a QR code, controlling a Mac
through Moonlight and Sunshine, and Mac-style window buttons. English and Dutch.

The macOS version is an early preview with a smaller feature set; see its [README](https://github.com/DIXAK/DIXOS/tree/macos#readme).

<sub>Screenshots use sample data.</sub>

## How it is built

One web interface, two native hosts.

| Part | Technology |
| --- | --- |
| Interface (`werk/web`) | HTML, CSS and ES modules with no build step or framework; custom WebGL glass renderer and spring animations |
| Windows host (`werk/bron`) | C# 5, WinForms and WebView2; Win32 and WinRT APIs for audio, displays, HDR, Bluetooth and controllers |
| macOS host (`macos` branch) | Electron with AppleScript and system tools |
| Installer (`maken`) | A single self-contained setup program in C# and WPF |
| Delivery | GitHub Actions builds both systems and publishes the release |

The interface and the host exchange small JSON messages (`werk/web/brug.js`), which is what makes a second platform
possible without rewriting the screens.

## Build it yourself (Windows)

`csc.exe` from .NET Framework 4 is part of Windows. Put these two files from the
[Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) NuGet package in the `werk` folder:

- `lib\net462\Microsoft.Web.WebView2.Core.dll`
- `runtimes\win-x64\native\WebView2Loader.dll`

```powershell
.\werk\bron\bouw.cmd    # the program
.\maken\maak.cmd        # the installer
```

## Privacy

Settings, pairings and logins stay on your own computer. For the weather, only the place name you search and a rounded
location are sent to Open-Meteo.

## License

[MIT](LICENSE). Third-party parts (the Inter font and the WebView2 SDK) keep their own terms, see
[maken/Licenties.txt](maken/Licenties.txt). App and game names belong to their owners.

DIXOS is a personal project, mostly tested on one PC.
