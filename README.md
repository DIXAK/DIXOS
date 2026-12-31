# DIXOS for macOS

**A console-style home screen and a glass dashboard for your Mac.** Early preview.

[Download](https://github.com/DIXAK/DIXOS/releases/latest) · [Windows version](https://github.com/DIXAK/DIXOS/tree/windows)

## Works

Home screen, dashboard on a second display, apps, Steam games, folders, weather, processor, memory, network, drives,
Spotify and Music, AirDrop, sound settings, WhatsApp, Revolut, Mullvad and start at login.
`Cmd+Shift+D` switches between DIXOS and your desktop. English and Dutch, following your system language.

## Windows only

HDR, brightness, Philips Hue, Bluetooth, controllers, drive clean-up and QR file sharing (use AirDrop). Mac-style
window buttons are not needed: macOS has its own.

## Install

Download `DIXOS-mac-arm64.zip` (Apple silicon) or `DIXOS-mac-x64.zip` (Intel), unzip it and move `DIXOS.app` to
Applications. The app is not signed by Apple. If macOS refuses to open it, run this in Terminal:

```sh
xattr -cr /Applications/DIXOS.app
```

## Build

```sh
cd mac
npm ci
npm start      # try it
npm run app    # DIXOS.app in mac/uit
```

The interface in `werk/web` is shared with the Windows version; `mac/` is the macOS host (Electron).
