# DIXOS voor macOS

Eigen startscherm en dashboard voor de Mac. Versie 0.1, een proefversie. De Windows-versie staat op de branch `windows`.

## Werkt

Startscherm en paneel op een tweede scherm, programma's, Steam-games, mappen, weer, processor, geheugen, netwerk,
schijven, Spotify en Muziek, AirDrop, geluidsinstellingen, WhatsApp, Revolut, Mullvad, starten bij inloggen.
Cmd+Shift+D wisselt tussen DIXOS en je bureaublad.

## Alleen op Windows

HDR, helderheid, Hue, Bluetooth, controllers, ronde vensters (de Mac heeft die zelf), schijven opschonen,
delen via QR-code (op de Mac: AirDrop).

## Zelf bouwen

```sh
cd mac
npm ci
npm start      # proberen
npm run app    # DIXOS.app in mac/uit
```

De app is niet door Apple ondertekend. Zegt macOS dat hij niet geopend kan worden: open Terminal en typ
`xattr -cr /Applications/DIXOS.app`.
