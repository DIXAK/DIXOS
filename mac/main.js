// DIXOS voor macOS: dezelfde schermen als op Windows (werk/web), met een eigen onderkant.
const { app, BrowserWindow, Menu, Tray, dialog, globalShortcut, ipcMain, nativeImage, net, protocol, screen, shell }
  = require('electron');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { pathToFileURL } = require('url');
const pc = require('./pc');

const WEB = app.isPackaged ? path.join(process.resourcesPath, 'web') : path.join(__dirname, '../werk/web');
const SNELTOETS = 'CommandOrControl+Shift+D';

protocol.registerSchemesAsPrivileged([
  { scheme: 'dixos', privileges: { standard: true, secure: true, supportFetchAPI: true } }
]);

let inst = null, home = null, paneel = null, vak = null, bureau = false, bewaarTel = 0;
const laatste = new Map(); // berichten die een nieuw geladen scherm ook moet krijgen
const vensters = () => [home, paneel].filter(v => v && !v.isDestroyed());
const instPad = () => path.join(app.getPath('userData'), 'instellingen.json');

const post = (v, m) => { if (v && !v.isDestroyed()) v.webContents.send('dixos', m); };
const stuur = (t, g) => {
  const m = { t, ...g };
  laatste.set(t, m);
  for (const v of vensters()) post(v, m);
};
const meld = tekst => { for (const v of vensters()) if (v.isVisible()) post(v, { t: 'melding', tekst }); };

function leesInst() {
  try { inst = JSON.parse(fs.readFileSync(instPad(), 'utf8')); } catch { inst = null; }
}

function schrijfInst() {
  clearTimeout(bewaarTel);
  bewaarTel = 0;
  if (!inst) return;
  fs.writeFileSync(instPad() + '.nieuw', JSON.stringify(inst));
  fs.renameSync(instPad() + '.nieuw', instPad());
}

// ---- Vensters ----
function maak(soort, s) {
  const v = new BrowserWindow({
    ...s.workArea,
    frame: false,
    show: false,
    backgroundColor: '#0b1020',
    title: soort === 'home' ? 'DIXOS' : 'DIXOS Paneel',
    fullscreenable: true,
    webPreferences: { preload: path.join(__dirname, 'preload.js'), backgroundThrottling: false }
  });
  v.soort = soort;
  v.plek = s;
  v.sleutel = null;
  v.once('ready-to-show', () => {
    if (pc.mac) v.setSimpleFullScreen(true);
    v.show();
  });
  // De schermen openen zelf nooit iets; alles gaat via berichten
  v.webContents.setWindowOpenHandler(() => ({ action: 'deny' }));
  v.webContents.on('will-navigate', e => e.preventDefault());
  v.loadURL(`dixos://app/${soort === 'home' ? 'home' : 'philips'}.html`);
  return v;
}

// Het hoofdscherm krijgt het startscherm, een tweede scherm (liefst een staand) het bedieningspaneel
function indelen() {
  const eerste = screen.getPrimaryDisplay();
  let tweede = screen.getAllDisplays()
    .filter(s => s.id !== eerste.id)
    .sort((a, b) => (b.size.height > b.size.width) - (a.size.height > a.size.width))[0];
  // Om te testen met maar een scherm: DIXOS_PROEF_PANEEL=1080x1920
  const proef = (process.env.DIXOS_PROEF_PANEEL || '').match(/^(\d+)x(\d+)$/);
  if (!app.isPackaged && proef) {
    const vlak = { x: 0, y: 0, width: +proef[1], height: +proef[2] };
    tweede = { id: -1, bounds: vlak, workArea: vlak, size: vlak };
  }
  const wil = tweede && !(inst && inst.algemeen.paneel === false);
  const zet = (v, soort, s) => {
    if (v && !v.isDestroyed() && v.plek.id === s.id && JSON.stringify(v.plek.bounds) === JSON.stringify(s.bounds))
      return v;
    if (v && !v.isDestroyed()) v.destroy();
    return maak(soort, s);
  };
  home = zet(home, 'home', eerste);
  if (wil) paneel = zet(paneel, 'philips', tweede);
  else if (paneel) {
    if (!paneel.isDestroyed()) paneel.destroy();
    paneel = null;
  }
}

function toonThuis() {
  bureau = false;
  if (pc.mac) app.show();
  for (const v of vensters()) v.show();
  if (home) home.focus();
  post(home, { t: 'stand', bureau: false });
  post(home, { t: 'wek' });
}

function naarBureau() {
  bureau = true;
  if (!home) return;
  post(home, { t: 'stand', bureau: true });
  if (pc.mac) app.hide(); else home.minimize();
}

const wissel = () => (bureau || !home.isVisible() ? toonThuis() : naarBureau());

// ---- Bronnen die af en toe verversen ----
let gekend = '';

async function beelden() {
  for (const [n, v] of vensters().entries()) {
    const b = v.getBounds();
    const a = await pc.achtergrond(n, b.width, b.height);
    if (v.isDestroyed() || v.sleutel === a.sleutel) continue;
    v.sleutel = a.sleutel;
    v.achter = a.url;
    post(v, { t: 'achter', url: a.url });
    post(v, { t: 'palet', ...a.palet });
    post(v, { t: 'beeld', w: a.w, h: a.h, punten: a.punten, duur: 700 });
  }
}

let gemeld = false;

function lijsten() {
  const p = pc.programmas(), g = pc.games();
  if (!gemeld) console.log(`gevonden: ${p.length} programma's, ${g.length} games, ${pc.schijven().length} schijven`);
  gemeld = true;
  stuur('programmas', { lijst: p });
  stuur('games', { lijst: g });
}

async function weer() {
  try {
    stuur('weer', await pc.weer(inst && inst.algemeen.plaats));
  } catch (e) {
    console.error('Weer:', e.message);
  }
}

async function tik() {
  if (!vensters().some(v => v.isVisible())) return;
  stuur('systeem', await pc.systeem());
  const l = pc.schijven(), t = l.map(d => d.letter + (d.vrij >> 26)).join('|');
  if (t !== gekend) {
    gekend = t;
    stuur('schijven', { lijst: l });
  }
}

let muziekBezig = false, muziekTekst = '';

async function muziekTik(altijd) {
  if (muziekBezig || !vensters().some(v => v.isVisible())) return;
  muziekBezig = true;
  try {
    const spelers = await pc.muziek();
    const t = spelers.map(s => [s.id, s.titel, s.speelt, Math.round(s.positie / 5)].join('~')).join('|');
    if (altijd || t !== muziekTekst) {
      muziekTekst = t;
      stuur('muziek', { spelers });
    }
  } finally {
    muziekBezig = false;
  }
}

const mappen = () => [
  ['Downloads', 'downloads'], ['Documenten', 'documents'], ['Afbeeldingen', 'pictures'], ["Video's", 'videos']
].map(([naam, p]) => ({ naam, pad: app.getPath(p) }));

// ---- Openen ----
async function open(soort, doel) {
  if (!doel) return;
  let fout = '';
  if (soort === 'game') {
    const [winkel, id] = String(doel).split(':');
    if (winkel !== 'steam' || !/^\d+$/.test(id)) return;
    await shell.openExternal('steam://rungameid/' + id);
  } else if (soort === 'site') {
    if (doel === 'ms-settings:display') return instellingen('com.apple.Displays-Settings.extension');
    if (/^https?:\/\//i.test(doel)) await shell.openExternal(doel);
  } else {
    if (doel === 'Spotify') doel = '/Applications/Spotify.app';
    if (path.isAbsolute(doel) && fs.existsSync(doel)) fout = await shell.openPath(doel);
    else fout = 'weg';
  }
  if (fout) meld('Dat staat niet (meer) op deze Mac');
}

const instellingen = paneelId => shell.openExternal('x-apple.systempreferences:' + paneelId);

async function kies(v, wat, vraag) {
  const r = await dialog.showOpenDialog(v, {
    defaultPath: wat === 'map' ? os.homedir() : '/Applications',
    properties: [wat === 'map' ? 'openDirectory' : 'openFile']
  });
  const pad = r.canceled ? null : r.filePaths[0];
  post(v, {
    t: 'gekozen',
    vraag,
    pad,
    naam: pad ? path.basename(pad, wat === 'map' ? '' : path.extname(pad)) : null,
    beeld: pad && wat !== 'map' ? await pc.icoon(pad) : null
  });
}

function energie(wat) {
  if (!pc.mac) return;
  const opdracht = { slaap: 'sleep', opnieuw: 'restart', uit: 'shut down' }[wat];
  if (opdracht) pc.draai('osascript', ['-e', `tell application "System Events" to ${opdracht}`]);
}

async function snel(wat) {
  if (wat === 'whatsapp') await shell.openExternal('https://web.whatsapp.com');
  else if (wat === 'revolut') await shell.openExternal('https://app.revolut.com');
  else if (wat === 'airdrop') await shell.openPath('/System/Library/CoreServices/Finder.app/Contents/Applications/AirDrop.app');
  else if (wat === 'geluid') await instellingen('com.apple.Sound-Settings.extension');
  else if (wat === 'mullvad') {
    const m = '/usr/local/bin/mullvad';
    if (!fs.existsSync(m)) return shell.openExternal('https://mullvad.net/download/vpn/macos');
    const aan = /^Connected/m.test(await pc.draai(m, ['status']));
    await pc.draai(m, [aan ? 'disconnect' : 'connect']);
    meld(aan ? 'Mullvad uit' : 'Mullvad aan');
    stuur('snel', { mullvad: aan ? 'uit' : 'aan' });
  }
}

// ---- Berichten van de schermen ----
async function bericht(v, m) {
  switch (m.t) {
    case 'klaar':
      post(v, {
        t: 'begin',
        inst,
        mappen: mappen(),
        autostart: app.getLoginItemSettings().openAtLogin,
        pijl: false,
        files: false,
        mac: true,
        browser: '',
        randen: [0, 0, 0, 0],
        achter: v.achter || false,
        win11: false,
        taal: app.getLocale().startsWith('nl') ? 'nl' : 'en'
      });
      for (const x of laatste.values()) post(v, x);
      v.sleutel = null;
      await beelden();
      break;
    case 'bewaar':
      inst = m.inst;
      clearTimeout(bewaarTel);
      bewaarTel = setTimeout(schrijfInst, 400);
      for (const a of vensters()) if (a !== v) post(a, { t: 'instellingen', inst });
      break;
    case 'open': await open(m.soort, m.doel); break;
    case 'stand': wissel(); break;
    case 'muziek':
      await pc.speler(m.id, m.wat, m.waarde);
      await muziekTik(true);
      break;
    case 'iconen': {
      const lijst = {};
      for (const id of m.ids) {
        const p = fs.existsSync(id) ? await pc.icoon(id) : null;
        if (p) lijst[id] = p;
      }
      post(v, { t: 'iconen', lijst });
      break;
    }
    case 'kies': await kies(v, m.wat, m.vraag); break;
    case 'plaats': {
      const lijst = await pc.plaatsen(m.zoek);
      post(v, { t: 'plaatsen', lijst });
      if (!lijst.length) meld('Geen plaats gevonden');
      break;
    }
    case 'weer': await weer(); break;
    case 'energie': energie(m.wat); break;
    case 'autostart': app.setLoginItemSettings({ openAtLogin: !!m.waarde }); break;
    case 'snel': await snel(m.wat); break;
    case 'app':
      if (m.wat === 'herstart') app.relaunch();
      app.quit();
      break;
    case 'log': console.log(`[${v.soort}] ${m.tekst}`); break;
  }
}

if (!app.requestSingleInstanceLock()) app.quit();
else {
  app.on('second-instance', () => home && toonThuis());
  app.whenReady().then(() => {
    protocol.handle('dixos', verzoek => {
      const p = path.join(WEB, decodeURIComponent(new URL(verzoek.url).pathname));
      if (!p.startsWith(WEB + path.sep)) return new Response('', { status: 403 });
      return net.fetch(pathToFileURL(p).toString());
    });
    ipcMain.on('dixos', (e, m) => {
      const v = vensters().find(x => x.webContents === e.sender);
      if (v && m) bericht(v, m).catch(f => {
        console.error(m.t + ':', f);
        meld('Dat lukte niet');
      });
    });
    leesInst();
    if (pc.mac) {
      vak = new Tray(nativeImage.createEmpty());
      vak.setTitle('DIXOS');
      vak.setContextMenu(Menu.buildFromTemplate([
        { label: 'Startscherm', click: toonThuis },
        { label: 'Bureaublad', click: naarBureau },
        { type: 'separator' },
        { label: 'Stop DIXOS', click: () => app.quit() }
      ]));
    }
    globalShortcut.register(SNELTOETS, wissel);
    indelen();
    lijsten();
    weer();
    setInterval(tik, 2000);
    setInterval(muziekTik, 2000);
    setInterval(beelden, 15000);
    setInterval(lijsten, 60000);
    setInterval(weer, 20 * 60000);
    for (const g of ['display-added', 'display-removed', 'display-metrics-changed'])
      screen.on(g, () => setTimeout(indelen, 800));
  });
  app.on('activate', () => home && toonThuis());
  app.on('window-all-closed', () => app.quit());
  app.on('will-quit', () => {
    globalShortcut.unregisterAll();
    if (bewaarTel) schrijfInst();
  });
}
