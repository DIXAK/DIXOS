// Alles wat DIXOS van de Mac zelf wil weten: programma's, games, systeem, schijven, muziek, weer en achtergrond.
const { app, nativeImage } = require('electron');
const { execFile } = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');

const mac = process.platform === 'darwin';

const draai = (cmd, args) => new Promise(klaar =>
  execFile(cmd, args, { timeout: 8000, maxBuffer: 4 << 20 }, (fout, uit) => klaar(fout ? '' : uit)));

const lees = map => {
  try { return fs.readdirSync(map, { withFileTypes: true }); } catch { return []; }
};

// ---- Programma's ----
function programmas() {
  const uit = new Map();
  const kijk = (map, diep) => {
    for (const d of lees(map)) {
      const p = path.join(map, d.name);
      if (d.name.endsWith('.app')) {
        const naam = d.name.slice(0, -4);
        if (naam !== 'DIXOS' && !uit.has(naam)) uit.set(naam, { id: p, naam });
      } else if (diep && d.isDirectory()) kijk(p, false);
    }
  };
  for (const m of ['/Applications', path.join(os.homedir(), 'Applications'), '/System/Applications']) kijk(m, true);
  return [...uit.values()].sort((a, b) => a.naam.localeCompare(b.naam, 'nl'));
}

async function icoon(pad) {
  try {
    if (mac) {
      const p = await nativeImage.createThumbnailFromPath(pad, { width: 256, height: 256 });
      if (!p.isEmpty()) return p.toDataURL();
    }
  } catch { }
  try {
    const p = await app.getFileIcon(pad, { size: 'normal' });
    return p.isEmpty() ? null : p.toDataURL();
  } catch {
    return null;
  }
}

// ---- Steam ----
function games() {
  const steam = path.join(os.homedir(), 'Library/Application Support/Steam');
  const mappen = new Set([path.join(steam, 'steamapps')]);
  try {
    const t = fs.readFileSync(path.join(steam, 'steamapps/libraryfolders.vdf'), 'utf8');
    for (const m of t.matchAll(/"path"\s+"([^"]+)"/g)) mappen.add(path.join(m[1], 'steamapps'));
  } catch { }
  const uit = [];
  for (const map of mappen)
    for (const d of lees(map)) {
      if (!/^appmanifest_\d+\.acf$/.test(d.name)) continue;
      let t;
      try { t = fs.readFileSync(path.join(map, d.name), 'utf8'); } catch { continue; }
      const v = k => (t.match(new RegExp(`"${k}"\\s+"([^"]*)"`, 'i')) || [])[1];
      const id = v('appid'), naam = v('name');
      if (!id || !naam || /steamworks|redistributable|proton|steam linux/i.test(naam)) continue;
      const cdn = `https://cdn.cloudflare.steamstatic.com/steam/apps/${id}/`;
      uit.push({
        id: 'steam:' + id,
        naam,
        laatst: +v('LastPlayed') || 0,
        uren: 0,
        poster: cdn + 'library_600x900.jpg',
        held: cdn + 'library_hero.jpg',
        logo: cdn + 'logo.png',
        icoon: null
      });
    }
  return uit.sort((a, b) => b.laatst - a.laatst);
}

// ---- Systeem ----
let vorigeCpu = null, vorigNet = null;

function cpu() {
  let stil = 0, alles = 0;
  for (const c of os.cpus()) {
    stil += c.times.idle;
    alles += Object.values(c.times).reduce((a, b) => a + b, 0);
  }
  const v = vorigeCpu;
  vorigeCpu = { stil, alles };
  return v && alles > v.alles ? 100 * (1 - (stil - v.stil) / (alles - v.alles)) : 0;
}

async function geheugen() {
  if (mac) {
    const t = await draai('vm_stat', []);
    const blad = +(t.match(/page size of (\d+)/) || [])[1];
    const n = k => +(t.match(new RegExp(k + ':\\s+(\\d+)')) || [0, 0])[1];
    // Zoals Activiteitenweergave: programma's, vastgezet en gecomprimeerd
    const bezet = (n('Anonymous pages') - n('Pages purgeable') + n('Pages wired down')
      + n('Pages occupied by compressor')) * blad;
    if (bezet > 0) return Math.round(100 * bezet / os.totalmem());
  }
  return Math.round(100 * (1 - os.freemem() / os.totalmem()));
}

async function net() {
  if (!mac) return [0, 0];
  const t = await draai('netstat', ['-ibn']);
  let i = 0, u = 0;
  const gezien = new Set();
  for (const r of t.split('\n')) {
    const k = r.trim().split(/\s+/);
    if (!/^en\d+$/.test(k[0]) || !String(k[2]).startsWith('<Link') || gezien.has(k[0])) continue;
    gezien.add(k[0]);
    const n = k.length;
    i += +k[n - 5] || 0;
    u += +k[n - 2] || 0;
  }
  const nu = Date.now(), v = vorigNet;
  vorigNet = { i, u, nu };
  if (!v || nu <= v.nu || i < v.i || u < v.u) return [0, 0];
  const s = (nu - v.nu) / 1000;
  return [(i - v.i) / s, (u - v.u) / s];
}

async function accu() {
  if (!mac) return null;
  const t = await draai('pmset', ['-g', 'batt']);
  const p = t.match(/(\d+)%/);
  return p ? { p: +p[1], laadt: /AC Power/.test(t) } : null;
}

async function drukste() {
  if (!mac) return [];
  const t = await draai('ps', ['-Aceo', 'pcpu=,comm=', '-r']);
  const som = new Map();
  for (const r of t.split('\n')) {
    const m = r.trim().match(/^([\d.]+)\s+(.+)$/);
    if (m) som.set(m[2], (som.get(m[2]) || 0) + +m[1] / os.cpus().length);
  }
  return [...som].sort((a, b) => b[1] - a[1]).slice(0, 4).map(([naam, c]) => ({ naam, cpu: Math.round(c * 10) / 10 }));
}

async function systeem() {
  const [ram, [i, u], a, top] = await Promise.all([geheugen(), net(), accu(), drukste()]);
  return {
    cpu: Math.round(cpu() * 10) / 10,
    gpu: null,
    gpuTemp: null,
    ram,
    in: Math.round(i),
    uit: Math.round(u),
    aan: Math.round(os.uptime()),
    top,
    accu: a
  };
}

function schijven() {
  const paden = [['Mac', '/']];
  if (mac)
    for (const d of lees('/Volumes'))
      if (d.isDirectory() && !d.name.startsWith('.')) paden.push([d.name, path.join('/Volumes', d.name)]);
  const uit = [];
  for (const [letter, p] of paden) {
    try {
      const s = fs.statfsSync(p);
      if (s.blocks) uit.push({ letter, vrij: s.bavail * s.bsize, totaal: s.blocks * s.bsize });
    } catch { }
  }
  return uit;
}

// ---- Muziek: Spotify en Muziek, via AppleScript. Alleen als ze al open zijn. ----
const SPELERS = ['Spotify', 'Music'];
const hoezen = new Map();

async function muziek() {
  if (!mac) return [];
  const uit = [];
  for (const s of SPELERS) {
    if (!(await draai('pgrep', ['-x', s]))) continue;
    const hoes = s === 'Spotify' ? 'artwork url of current track' : '""';
    const t = await draai('osascript', ['-e', `tell application "${s}"
      if player state is stopped then return ""
      set t to current track
      return (name of t) & linefeed & (artist of t) & linefeed & (album of t) & linefeed & (player state as text) & linefeed & (player position) & linefeed & (duration of t) & linefeed & ${hoes}
    end tell`]);
    const [titel, artiest, album, stand, pos, duur, h] = t.trimEnd().split('\n');
    if (!titel) continue;
    const getal = x => +String(x || 0).replace(',', '.') || 0;
    uit.push({
      id: s,
      app: s === 'Music' ? 'Muziek' : s,
      titel,
      artiest,
      album,
      hoes: h || hoezen.get(s) || null,
      speelt: stand === 'playing',
      positie: getal(pos),
      duur: getal(duur) / (s === 'Spotify' ? 1000 : 1)
    });
  }
  return uit.sort((a, b) => b.speelt - a.speelt);
}

async function speler(id, wat, waarde) {
  if (!mac || !SPELERS.includes(id)) return;
  const opdracht = {
    speel: 'playpause',
    volgende: 'next track',
    vorige: 'previous track',
    naar: 'set player position to ' + (Number(waarde) || 0)
  }[wat];
  if (opdracht) await draai('osascript', ['-e', `tell application "${id}" to ${opdracht}`]);
}

// ---- Weer (Open-Meteo), zelfde vorm als op Windows ----
const haal = async url => {
  const r = await fetch(url, { headers: { 'User-Agent': 'DIXOS/1.0' }, signal: AbortSignal.timeout(10000) });
  if (!r.ok) throw new Error('weer ' + r.status);
  return r.json();
};

async function weer(p) {
  if (!p || p.lat == null) return { geen: true };
  const j = await haal('https://api.open-meteo.com/v1/forecast?latitude=' + (+p.lat).toFixed(2)
    + '&longitude=' + (+p.lon).toFixed(2)
    + '&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,is_day'
    + '&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max'
    + '&timezone=auto&forecast_days=6');
  const n = j.current, d = j.daily;
  return {
    plaats: p.naam || '',
    nu: {
      temp: n.temperature_2m,
      voelt: n.apparent_temperature,
      code: n.weather_code,
      vocht: n.relative_humidity_2m,
      wind: n.wind_speed_10m,
      nacht: !n.is_day
    },
    dagen: d.time.slice(1).map((t, k) => ({
      naam: new Date(t + 'T12:00').toLocaleDateString('nl-NL', { weekday: 'short' }).replace('.', ''),
      code: d.weather_code[k + 1],
      max: d.temperature_2m_max[k + 1],
      min: d.temperature_2m_min[k + 1],
      regen: d.precipitation_probability_max[k + 1]
    }))
  };
}

async function plaatsen(zoek) {
  const j = await haal('https://geocoding-api.open-meteo.com/v1/search?count=6&language=nl&format=json&name='
    + encodeURIComponent(zoek));
  return (j.results || []).map(x => ({
    naam: x.name,
    streek: x.country_code === 'NL' ? x.admin1 || '' : x.country || '',
    lat: x.latitude,
    lon: x.longitude
  }));
}

// ---- Achtergrond ----
async function achtergrondPad(schermNr) {
  if (!mac) return process.env.DIXOS_ACHTERGROND || null;
  const t = await draai('osascript', ['-l', 'JavaScript', '-e',
    `ObjC.import('AppKit'); const s = $.NSScreen.screens; const x = s.objectAtIndex(Math.min(${schermNr}, s.count - 1)); `
    + 'ObjC.unwrap($.NSWorkspace.sharedWorkspace.desktopImageURLForScreen(x).path)']);
  return t.trim() || null;
}

// Verkleind tot een kwart (het glas vervaagt het toch), met de pixels als BGRA, plus kleuren die erbij passen
async function achtergrond(schermNr, breed, hoog) {
  const pad = await achtergrondPad(schermNr);
  let p = null;
  if (pad) {
    let bron = pad;
    if (mac && !/\.(jpe?g|png)$/i.test(pad)) { // HEIC en dergelijke eerst omzetten
      bron = path.join(app.getPath('userData'), `achtergrond-${schermNr}.jpg`);
      await draai('sips', ['-s', 'format', 'jpeg', '-Z', '1600', pad, '--out', bron]);
    }
    p = nativeImage.createFromPath(bron);
  }
  const w = Math.max(2, Math.round(breed / 4)), h = Math.max(2, Math.round(hoog / 4));
  let punten, url = null;
  if (p && !p.isEmpty()) {
    const m = p.getSize(), s = Math.max(w / m.width, h / m.height);
    const g = p.resize({ width: Math.ceil(m.width * s), height: Math.ceil(m.height * s), quality: 'good' });
    const n = g.getSize();
    punten = g.crop({ x: (n.width - w) >> 1, y: (n.height - h) >> 1, width: w, height: h }).toBitmap();
    // Het venster is niet doorzichtig: de achtergrond zelf gaat als plaatje mee
    url = 'data:image/jpeg;base64,' + p.resize({ width: Math.min(m.width, Math.round(breed) * 2) }).toJPEG(88).toString('base64');
  }
  if (!punten || punten.length !== w * h * 4) { // geen leesbare foto: een rustig verloop
    punten = Buffer.alloc(w * h * 4);
    for (let y = 0; y < h; y++)
      for (let x = 0; x < w; x++)
        punten.set([96 + 60 * x / w, 40 + 30 * y / h, 30 + 50 * (1 - x / w), 255], (y * w + x) * 4);
  }
  return { w, h, url, punten: new Uint8Array(punten), sleutel: `${pad}|${w}x${h}`, palet: palet(punten) };
}

function palet(b) {
  let r = 0, g = 0, bl = 0, n = 0, beste = [0, [124, 196, 255]];
  for (let i = 0; i < b.length; i += 4 * 37) {
    const k = [b[i + 2], b[i + 1], b[i]];
    r += k[0];
    g += k[1];
    bl += k[2];
    n++;
    const mx = Math.max(...k), kracht = (mx - Math.min(...k)) * mx;
    if (kracht > beste[0]) beste = [kracht, k];
  }
  const gem = [r / n, g / n, bl / n];
  const licht = (0.2126 * gem[0] + 0.7152 * gem[1] + 0.0722 * gem[2]) / 255;
  const meng = (k, naar, t) => k.map(v => Math.round(v + (naar - v) * t));
  return {
    a1: meng(beste[1], 255, .35),
    a2: meng([beste[1][2], beste[1][0], beste[1][1]], 255, .4),
    tint: meng(gem, 0, .55),
    helder: Math.round(licht ** 2.2 * 1000) / 1000
  };
}

module.exports = {
  mac, draai, programmas, icoon, games, systeem, schijven, muziek, speler, weer, plaatsen, achtergrond
};
