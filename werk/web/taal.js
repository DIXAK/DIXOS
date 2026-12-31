// Engels. De schermen zijn in het Nederlands geschreven; in het Engels vertaalt deze laag elke tekst zodra hij op
// het scherm komt. In het Nederlands doet hij niets.
let engels = false;

export const locale = () => engels ? 'en-GB' : 'nl-NL';

// Per regel: Nederlands | Engels
const WOORDEN = `
Toevoegen|Add
Verbinden…|Connecting…
Loskoppelen…|Disconnecting…
Vergeten…|Forgetting…
Wachten…|Waiting…
Druk nu op de PS-knop|Press the PS button now
Zet je controller nu aan|Turn on your controller now
Zet het apparaat nu aan|Turn on the device now
Bluetooth staat uit|Bluetooth is off
Bluetooth staat uit.|Bluetooth is off.
Verbonden|Connected
Via de kabel|Wired
Nog niet gekoppeld|Not paired yet
In de buurt ·|Nearby ·
Niet verbonden|Not connected
Geen contact|No connection
Koppelen|Pair
Loskoppelen|Disconnect
Uitzetten|Turn off
Verbinden|Connect
Bluetooth gaat aan|Turning Bluetooth on
Deze pc heeft nu geen Bluetooth|This PC has no Bluetooth right now
Alles|All
Klik om te koppelen|Click to pair
Klik om los te koppelen|Click to disconnect
Klik om te verbinden|Click to connect
Doosje|Case
Bluetooth aan of uit|Bluetooth on or off
Andere apparaten|Other devices
Geluid komt uit|Sound plays through
Ander apparaat koppelen|Pair another device
Gekoppelde apparaten verbinden meestal vanzelf zodra je ze aanzet.|Paired devices usually connect by themselves when you turn them on.
Opnieuw koppelen|Pair again
Niet meer tonen|Don't show again
Vergeten|Forget
Meer|More
Geen Bluetooth gevonden|No Bluetooth found
Even kijken…|Checking…
Zet het aan om je koptelefoon of controller te verbinden.|Turn it on to connect your headphones or controller.
Zit de Bluetooth-ontvanger er wel in?|Is the Bluetooth adapter plugged in?
Aanzetten|Turn on
Apparaten|Devices
Nog|More
Virtuele uitgangen van programma’s|Virtual outputs from apps
Apparaat vergeten|Forget device
eerst van deze pc losgehaald.|is first removed from this PC.
Daarna help ik je opnieuw koppelen.|Then I help you pair it again.
Je kunt altijd opnieuw koppelen.|You can always pair it again.
Op je andere apparaten verandert er niets.|Nothing changes on your other devices.
Doorgaan|Continue
Toch niet|Cancel
AirPods Max koppelen|Pair AirPods Max
Houd de lange knop bovenop de rechterschelp zo’n 5 seconden ingedrukt. Dus niet het draaiwieltje.|Hold the long button on top of the right ear cup for about 5 seconds. Not the Digital Crown.
Wacht tot het lampje onderaan|Wait until the light at the bottom
Kies ze hieronder zodra ze verschijnen.|Pick them below when they appear.
AirPods Pro koppelen|Pair AirPods Pro
Doe je AirPods in het doosje en laat het|Put your AirPods in the case and leave it
Houd de knop achter op het doosje zo’n 5 seconden ingedrukt, tot het lampje|Hold the button on the back of the case for about 5 seconds, until the light
DualSense koppelen|Pair DualSense
Haal de kabel los en zorg dat de controller uit is.|Unplug the cable and make sure the controller is off.
Houd de|Hold the
Create-knop|Create button
(links naast het touchpad) en de|(left of the touchpad) and the
PS-knop|PS button
samen minstens 3 seconden ingedrukt, tot de lampjes snel knipperen.|together for at least 3 seconds, until the lights blink quickly.
Kies hem hieronder zodra hij verschijnt.|Pick it below when it appears.
Zet het apparaat in de koppelstand. Vaak is dat de Bluetooth-knop een paar tellen ingedrukt houden.|Put the device in pairing mode. Often that means holding its Bluetooth button for a few seconds.
Kies het hieronder zodra het verschijnt.|Pick it below when it appears.
Gelukt!|Done!
Het apparaat|The device
gekoppeld.|paired.
is|is
Voortaan is de PS-knop genoeg.|From now on the PS button is all you need.
Voortaan is één klik genoeg.|From now on one click is all it takes.
Koppelen…|Pairing…
Even geduld, dit duurt een paar tellen|One moment, this takes a few seconds
Klaar om te koppelen|Ready to pair
Staat jouw apparaat er niet bij? Ik zoek nog even door.|Don't see your device? Still searching.
Ik zoek naar apparaten in de koppelstand…|Looking for devices in pairing mode…
Bediening|Controls
Mappen|Folders
Documenten|Documents
Afbeeldingen|Pictures
Video's|Videos
Openen|Open
Iets anders kiezen|Choose something else
Naam wijzigen|Rename
Tegels verplaatsen|Move tiles
Weghalen|Remove
Vorige|Previous
Afspelen|Play
Volgende|Next
Er speelt niets|Nothing playing
Pauzeren|Pause
Weer ophalen…|Loading weather…
Weer|Weather
Kies eerst je plaats.|Choose your location first.
Plaats kiezen|Choose location
Uit|Off
Deels aan|Partly on
Aan|On
Aan of uit|On or off
Alle kamers|All rooms
Lampen|Lights
Je Hue-bridge wordt gezocht…|Looking for your Hue bridge…
Geen Hue-bridge gevonden op je netwerk.|No Hue bridge found on your network.
Je bridge is gevonden.|Your bridge has been found.
Er zijn nog geen kamers ingesteld.|No rooms have been set up yet.
Even geen contact met je bridge.|No connection to your bridge right now.
Opnieuw zoeken|Search again
Alles is uit|Everything is off
Scherm|Display
Tweede scherm|Second display
Dag|Day
Avond|Evening
Nacht|Night
Helderheid|Brightness
Zet HDR uit om deze functie te ontgrendelen|Turn HDR off to unlock this
Videokaart|Graphics
Geheugen|Memory
Meest actief|Most active
Schijven|Drives
Opschonen|Clean up
Muziek|Music
Systeem|System
Licht|Light
Normaal|Normal
Sterk|Strong
Bescherming tegen inbranden|Burn-in protection
Minder fel, na 2 minuten niets doen nog donkerder, en het beeld schuift af en toe iets op.|Dimmed, darker after 2 minutes of inactivity, and the picture shifts a little now and then.
Hoeveel minder fel|How much dimmer
De balk en het dock van Seelen en je programma's vallen hier niet onder.|This does not cover the Seelen bar and dock or your apps.
Kijkafstand|Viewing distance
Je ziet geen losse beeldpunten.|You can't see individual pixels.
Scherp genoeg voor bijna alles.|Sharp enough for almost anything.
Je zit dichtbij: tekst kan er korrelig uitzien.|You sit close: text may look grainy.
Resolutie:|Resolution:
Houd de eigen resolutie van het scherm, die is het scherpst.|Keep the display's native resolution, it is the sharpest.
Aanbevolen schaal in Windows:|Recommended Windows scaling:
Zo blijft tekst op deze afstand goed leesbaar.|This keeps text readable at this distance.
Afstand tot je scherm|Distance to your screen
Schermmaat|Screen size
Windows-scherminstellingen|Windows display settings
Beeldscherminstellingen|Display settings
DIXOLED: tegen inbranden|DIXOLED: burn-in protection
Kantelen|Rotate
Indelen|Edit layout
Instellingen|Settings
Blijft het zo?|Keep this orientation?
Zonder antwoord gaat het beeld over|Without an answer the picture reverts in
seconden terug.|seconds.
Houden|Keep
Terug|Back
De timer is afgelopen|Time is up
Typ hier een notitie|Type a note here
Notitie|Note
Geluid|Sound
Altijd dit apparaat|Always this device
Gaat je controller aan, dan blijft het geluid waar het was|When your controller turns on, sound stays where it was
Uitgang|Output
Microfoon|Microphone
In gebruik|In use
Gebruik|Use
Verberg|Hide
Terugzetten|Restore
· verborgen|· hidden
Delen met iPhone of Mac|Share with iPhone or Mac
Geen netwerk gevonden. Zit deze pc op je wifi of netwerkkabel?|No network found. Is this PC on Wi-Fi or Ethernet?
Richt de camera van je iPhone op de code. Zelfde wifi als deze pc.|Point your iPhone camera at the code. Same Wi-Fi as this PC.
Vraagt Windows of DIXOS op het netwerk mag, kies dan Toestaan.|If Windows asks whether DIXOS may use the network, choose Allow.
Map voor delen|Shared folder
· zet hier neer wat naar je telefoon moet|· put files for your phone here
Schijven opschonen|Clean up drives
vrijgemaakt.|freed.
Je kunt hier maximaal|You can free up to
besparen.|here.
Bezig…|Working…
Zeker weten?|Are you sure?
Wis|Delete
Delen|Share
Mullvad aan|Mullvad on
, laadt op|, charging
Aanpassen|Customise
Naar je bureaublad|Go to your desktop
Bureaublad|Desktop
Kies zelf wat hier komt te staan|Choose what goes here
Rijen|Rows
Blokken in de rij Bediening|Blocks in the Controls row
Wat wil je toevoegen?|What would you like to add?
Wat komt hier in de plaats?|What should go here instead?
Oppakken of neerzetten|Pick up or put down
Klaar|Done
Opties|Options
Helder|Clear
Vrijwel helder|Mostly clear
Half bewolkt|Partly cloudy
Bewolkt|Cloudy
Mist|Fog
Motregen|Drizzle
Regen|Rain
Zware regen|Heavy rain
Sneeuw|Snow
Buien|Showers
Sneeuwbuien|Snow showers
Onweer|Thunderstorm
Je Mac|Your Mac
Deze pc delen|Share this PC
Ga op je|On your
het bestand|the file
(heeft je Mac een Intel-chip, neem dan x86_64)|(for an Intel Mac, take x86_64)
Open het bestand, sleep|Open the file, drag
naar Apps en start het. Je Mac vraagt een paar keer om toestemming (scherm opnemen, bedienen, netwerk): zet dat steeds|to Applications and start it. Your Mac asks for a few permissions (screen recording, control, network): turn each of them
aan.|on.
naar Apps en start het. Je Mac vraagt een paar keer om toestemming (scherm opnemen, bedienen, netwerk): zet dat steeds aan.|to Applications and start it. Your Mac asks for a few permissions (screen recording, control, network): allow each one.
Zodra Sunshine op je|As soon as Sunshine runs on your
draait, gaat dit scherm vanzelf verder.|this screen continues by itself.
Andere Mac|Another Mac
Eerst een klein programma|First, a small app
Om je|To see your
hier te zien is|here you need
nodig. Dat is gratis. Installeer het op deze pc en start DIXOS daarna opnieuw.|. It is free. Install it on this PC and then restart DIXOS.
Naar de website|Open website
Welke is van jou?|Which one is yours?
Er zijn meer Macs op je wifi. DIXOS onthoudt je keuze.|There are several Macs on your Wi-Fi. DIXOS remembers your choice.
Je|Your
wordt gezocht…|is being searched for…
Dit duurt een paar tellen.|This takes a few seconds.
Geen|No
Klap je|Open your
open en zorg dat hij op dezelfde wifi zit. Hij verschijnt hier dan vanzelf.|and make sure it is on the same Wi-Fi. It then appears here by itself.
Gevonden, maar Sunshine staat daar niet aan. Open op je|Found it, but Sunshine is not running there. On your
bij je apps, dan gaat dit scherm vanzelf verder.|from your apps, and this screen continues by itself.
Altijd klaar laten staan? Zet Sunshine op je|Want it always ready? On your
bij Systeeminstellingen, Algemeen,|add Sunshine under System Settings, General,
Inlogonderdelen|Login Items
Gevonden! Je|Found it! Your
moet nog één keer worden klaargezet. Dat duurt een paar minuten, en daarna is één klik genoeg.|needs to be set up once. That takes a few minutes, and after that one click is enough.
Is dit niet jouw|Not your
? Klap die van jou open, dan verschijnt hij hier ook.|? Open yours and it shows up here too.
Sunshine draait. Nu nog één keer koppelen, zodat alleen deze pc je|Sunshine is running. Now pair once, so only this PC can open your
kan openen.|.
Typ deze code|Type this code
Typ hem op je|Type it on your
, in Sunshine. Hieronder staat waar.|, in Sunshine. See below where.
Stoppen|Stop
Klik op je|On your
in de menubalk op het zonnetje en dan op|click the sun icon in the menu bar and then
Zegt Safari dat de verbinding niet privé is? Klik op|Does Safari say the connection is not private? Click
Toon details|Show Details
: dat is je eigen Mac.|: it is your own Mac.
Kies de eerste keer een naam en wachtwoord, bewaar ze, en log daarmee in.|The first time, choose a name and password, save them, and sign in with them.
Klik bovenin op|At the top, click
. Typ daar de code, geef deze pc een naam en klik op|. Type the code, name this PC and click
De eerste keer vraagt je|The first time, your
of Sunshine hem mag bedienen: zet dat aan.|asks whether Sunshine may control it: allow that.
Terug naar je pc: ga met je muis naast het beeld, of druk op|Back to your PC: move the mouse outside the picture, or press
verschijnt zo op je scherm.|will appear on your screen.
Hij staat achter dit scherm klaar.|It is ready behind this screen.
Verdergaan|Continue
Afsluiten|Quit
Gelukt! Je pc is gekoppeld|Done! Your PC is paired
Deze pc op je|This PC on your
Hiervoor is het gratis programma Sunshine nodig.|This needs the free app Sunshine.
Zet dit aan om je pc op je|Turn this on to see and control your PC on your
te zien en te besturen.|.
Even aanzetten… Dit duurt een halve minuut.|Starting… This takes half a minute.
laat nu een code zien.|now shows a code.
Aan. Nu nog één keer koppelen.|On. Now pair once.
Aan. Koppel hieronder een apparaat.|On. Pair a device below.
Aan. Open Moonlight op je|On. Open Moonlight on your
en klik op|and click
voor macOS en sleep het naar Apps.|for macOS and drag it to Applications.
Open Moonlight en klik op het tandwiel. Zet|Open Moonlight and click the gear. Set
Resolutie|Resolution
Inheems|Native
(Native) en vink|(Native) and tick
Optimaliseer de muis voor remote desktop|Optimize mouse for remote desktop
Ga terug en klik op|Go back and click
. Je krijgt een code te zien, en die typ je hier.|. You get a code, which you type here.
Zodra je|As soon as your
om een code vraagt, verschijnt hier het invulvak.|asks for a code, the input box appears here.
Typ hier de code van je|Type the code from your
Windows vraagt dan één keer om toestemming.|Windows asks for permission once.
Nog een apparaat koppelen|Pair another device
Sluiten|Close
te zien|to see
staat open|is open
Je schermen worden gelezen…|Reading your displays…
Dit scherm doet nu niet aan HDR. Ondersteunt het dat wel, zet HDR dan aan in het menu van het scherm zelf.|This display is not doing HDR right now. If it supports HDR, turn it on in the display's own menu.
HDR staat aan|HDR is on
HDR staat uit|HDR is off
Gewone inhoud (SDR)|Standard content (SDR)
Geeft gewone games ook HDR. Werkt vanaf de volgende keer dat je een game start.|Adds HDR to ordinary games too. Takes effect the next time you start a game.
HDR kalibreren|Calibrate HDR
Kalibratie-app ophalen|Get the calibration app
Windows-instellingen|Windows settings
een|a
nu geen antwoord. Staat het scherm zelf aan? Dan verschijnt de stand hier vanzelf.|no response right now. Is the display turned on? Its state then appears here by itself.
Samen|Together
Naar|To
Ziet alles er goed uit?|Does everything look right?
Zo niet: over|If not, it reverts in
seconden gaat het terug.|seconds.
Nu|Now
beelden per seconde, kan er|frames per second, can do
Tot straks|See you soon
Slaapstand|Sleep
Opnieuw starten|Restart
Kleur van achtergrond|Wallpaper colour
Alles uit|All off
Je bridge is gevonden. Klik op Koppelen en druk daarna op de ronde knop boven op de bridge.|Your bridge has been found. Click Pair and then press the round button on top of the bridge.
De sleutel blijft op deze pc.|The key stays on this PC.
Druk nu op de ronde knop van je bridge|Now press the round button on your bridge
Dat kan nog|You have
seconden.|seconds left.
Je bridge wordt gezocht…|Looking for your bridge…
Er is geen Hue-bridge gevonden. Staat hij aan en hangt hij aan je router?|No Hue bridge was found. Is it on and connected to your router?
Wat wil je hier neerzetten?|What would you like to put here?
Programma's|Apps
Bestand|File
Zoeken|Search
Niets gevonden.|Nothing found.
Programma's worden opgehaald…|Loading your apps…
Geen games gevonden.|No games found.
Zelf een map kiezen…|Choose a folder…
Zelf een bestand kiezen…|Choose a file…
Neerzetten|Place
Opslaan|Save
Tegels verplaatsen of weghalen|Move or remove tiles
Slepen met de muis, of met je controller oppakken en verschuiven.|Drag with the mouse, or pick up and move with your controller.
Beginnen|Start
Uiterlijk|Appearance
Glas|Glass
Hoe doorzichtig het glas is.|How see-through the glass is.
Mat|Frosted
Vaste kleur|Fixed colour
Past bij je achtergrond|Matches your wallpaper
Kleur|Colour
De eerste volgt je achtergrond vanzelf.|The first one follows your wallpaper.
Vervagen als je niets doet|Fade when idle
Spaart je scherm, vooral een OLED: alleen je achtergrond blijft over.|Protects your screen, especially OLED: only your wallpaper remains.
Nooit|Never
Tonen|Show
Verbergen|Hide
Omhoog|Up
Omlaag|Down
Muis in programma's|Mouse in apps
Open je een programma met je controller, dan stuur je de muis met de linkerstick.|Open an app with your controller and the left stick moves the mouse.
Terug naar huis|Back to home
Houd de PS- of Xbox-knop even vast om overal terug te komen op dit scherm.|Hold the PS or Xbox button to return to this screen from anywhere.
Meekleuren met je achtergrond|Match your wallpaper
Knoppen en selecties in Windows en je dock krijgen de kleur van je achtergrond.|Buttons and selections in Windows and your dock take the colour of your wallpaper.
Ronde vensters|Rounded windows
Ronde hoeken en een glazen balk met drie bolletjes, zoals op een Mac.|Rounded corners and a glass title bar with three dots, like on a Mac.
Mappen openen in Files|Open folders in Files
Lijkt op Finder. Uit is de gewone Verkenner.|Looks like Finder. Off means the normal File Explorer.
Muispijl van een Mac|Mac mouse pointer
Zwart met een witte rand, in heel Windows.|Black with a white edge, everywhere in Windows.
Knop naast de klok van Windows|Button next to the Windows clock
Eén klik wisselt tussen dit scherm en je bureaublad.|One click switches between this screen and your desktop.
Dit startscherm|This home screen
Starten met Windows|Start with Windows
Starten bij inloggen|Start at login
Je startscherm staat klaar zodra je pc aan is.|Your home screen is ready as soon as your PC is on.
Je startscherm staat klaar zodra je Mac aan is.|Your home screen is ready as soon as your Mac is on.
Opnieuw starten of afsluiten|Restart or quit
Weer openen? Zoek in het Startmenu naar DIXOS.|To open it again, search for DIXOS in the Start menu.
Weer openen? Zoek in Programma's naar DIXOS.|To open it again, find DIXOS in Applications.
Plaats|Location
Nog niet gekozen|Not chosen yet
Plaats zoeken|Search for a place
Voor welke plaats wil je het weer zien?|Which place do you want the weather for?
Welkom bij DIXOS|Welcome to DIXOS
Klik op een tegel. Sluit je het programma, dan ben je vanzelf weer hier.|Click a tile. Close the app and you are back here.
Klik met rechts op een tegel om hem te veranderen of weg te halen.|Right-click a tile to change or remove it.
Je bureaublad|Your desktop
Met Bureaublad rechtsboven ga je naar je gewone Windows.|Desktop, top right, takes you to your normal Windows.
Met Cmd+Shift+D wissel je tussen DIXOS en je bureaublad.|Cmd+Shift+D switches between DIXOS and your desktop.
Waar woon je?|Where do you live?
Alleen voor het weer.|Only used for the weather.
Windows laten meekleuren|Let Windows match
Knoppen en selecties krijgen de kleur van je achtergrond.|Buttons and selections take the colour of your wallpaper.
Alles is later te veranderen bij Aanpassen.|You can change everything later under Customise.
Snelkoppelingen|Shortcuts
Helderheid en lampen|Brightness and lights
Geluid en delen|Sound and sharing
Kalender|Calendar
Blokken op dit scherm|Blocks on this screen
Kleiner|Smaller
Groter|Larger
Alle widgets staan er al|All widgets are already there
Alles kleiner|Everything smaller
Alles groter|Everything larger
Geen plek meer: verberg eerst iets of zet alles kleiner|No room left: hide something first or make everything smaller
Windows staat dit niet toe|Windows does not allow this
Delen lukt nu niet|Sharing is not working right now
Windows laat dit apparaat niet aanpassen|Windows does not allow changing this device
Mullvad staat nog niet op deze pc|Mullvad is not installed on this PC yet
Dat lukte niet|That didn't work
Dat staat niet (meer) op deze Mac|That is not on this Mac (any more)
Opschonen lukte niet|Clean-up failed
HDR omschakelen lukt niet op dit scherm|HDR can't be switched on this display
De verbinding met je Mac viel weg|The connection to your Mac was lost
Deze map bestaat niet meer|This folder no longer exists
Dit bestand bestaat niet meer|This file no longer exists
Openen is niet gelukt|Could not open it
Dit scherm laat zijn helderheid nu niet aanpassen|This display won't let its brightness change right now
Dat lukt niet op dit scherm|That doesn't work on this display
Kantelen lukt niet op dit scherm|This display can't be rotated
Geen plaats gevonden|No place found
Zoeken lukt nu niet|Search is not working right now
Tijdelijke bestanden|Temporary files
Ouder dan een dag|Older than a day
Brave-cache|Brave cache
Websites laden daarna één keer wat trager; je blijft ingelogd|Websites load a little slower once; you stay signed in
Crashverslagen|Crash reports
Alleen nuttig bij foutzoeken|Only useful for troubleshooting
Alleen nuttig bij foutzoeken · staat niet op C:|Only useful for troubleshooting · not on C:
Games bouwen dit opnieuw op en haperen dan even|Games rebuild this and may stutter briefly
Prullenbak|Recycle Bin
Leegmaken kun je niet terugdraaien|Emptying can't be undone
definitief wissen|delete permanently
ma|Mo
Sleep tegels naar hun plek. Klik op een tegel voor meer.|Drag tiles into place. Click a tile for more.
di|Tu
wo|We
do|Th
vr|Fr
za|Sa
zo|Su
vandaag gespeeld|played today
gisteren gespeeld|played yesterday
kan vloeiender|could be smoother
`;

const NL_EN = new Map();
for (const r of WOORDEN.split('\n')) {
  const i = r.indexOf('|');
  if (i > 0) NL_EN.set(r.slice(0, i), r.slice(i + 1));
}

// Teksten met een getal of naam erin
const PATRONEN = [
  [/^Voelt als (.+)$/, 'Feels like $1'],
  [/^(.*) · wind (\d+) km\/u$/, '$1 · wind $2 km/h'],
  [/^(.+) vrij$/, '$1 free'],
  [/^week (\d+)(.*)$/, (_, w, rest) => 'week ' + w + vertaal(rest)],
  [/^(.*?)(\s*·\s*)?aan sinds (.+)$/, (_, voor, punt, t) => vertaal(voor) + (punt || '') + 'up ' + t.replace(/ u /, ' h ')],
  [/^accu (\d+%)(.*)$/, (_, p, rest) => 'battery ' + p + vertaal(rest)],
  [/^(\d+) dagen geleden gespeeld(.*)$/, (_, n, rest) => `played ${n} days ago` + vertaal(rest)],
  [/^(\d+) weken geleden gespeeld(.*)$/, (_, n, rest) => `played ${n} weeks ago` + vertaal(rest)],
  [/^(vandaag|gisteren) gespeeld( · .+)$/, (_, d, rest) => (d === 'vandaag' ? 'played today' : 'played yesterday') + vertaal(rest)],
  [/^gespeeld in (.+?)( · .+)?$/, (_, d, rest) => 'played in ' + d + vertaal(rest || '')],
  [/^(.*) · (\d+) uur$/, (_, voor, n) => vertaal(voor) + ` · ${n} hours`],
  [/^Start (.+)$/, 'Start $1'],
  [/^Verberg (.+)$/, 'Hide $1'],
  [/^(.+) vrijgemaakt\.$/, '$1 freed.'],
  [/^Ontvangen: (.+)$/, 'Received: $1']
];

export function vertaal(s) {
  if (!engels || !s) return s;
  const kaal = s.replace(/\s+/g, ' ').trim();
  if (!kaal) return s;
  let uit = NL_EN.get(kaal);
  if (uit === undefined)
    for (const [r, n] of PATRONEN)
      if (r.test(kaal)) {
        uit = kaal.replace(r, n);
        break;
      }
  if (uit === undefined || uit === kaal) return s;
  // Spaties rond de tekst blijven staan
  return s.match(/^\s*/)[0] + uit + s.match(/\s*$/)[0];
}

const EIGENSCHAPPEN = ['title', 'placeholder'];

function knoop(n) {
  if (n.nodeType === 3) {
    const t = vertaal(n.data);
    if (t !== n.data) n.data = t;
  } else if (n.nodeType === 1 && n.tagName !== 'SCRIPT' && n.tagName !== 'STYLE') {
    for (const a of EIGENSCHAPPEN) {
      const v = n.getAttribute(a);
      if (v) {
        const t = vertaal(v);
        if (t !== v) n.setAttribute(a, t);
      }
    }
    if (n.tagName !== 'TEXTAREA') for (const k of n.childNodes) knoop(k);
  }
}

export function zetTaal(taal) {
  if (engels || taal !== 'en') return;
  engels = true;
  document.documentElement.lang = 'en';
  new MutationObserver(l => {
    for (const m of l)
      if (m.type === 'childList') m.addedNodes.forEach(knoop);
      else if (m.type === 'characterData') knoop(m.target);
      else {
        const v = m.target.getAttribute(m.attributeName), t = v && vertaal(v);
        if (t && t !== v) m.target.setAttribute(m.attributeName, t);
      }
  }).observe(document.documentElement,
    { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: EIGENSCHAPPEN });
  knoop(document.body);
}
