// Gedeelde basis van beide schermen: instellingen, kleuren uit de achtergrond, berichten en invoer.
import { el, Veer, wek, bijElkBeeld, meng } from './motor.js';
import { maakGlas } from './glas.js';
import { op, zeg, start, beeldPunten } from './brug.js';
import { staat, meld } from './blokken.js';
import { oled, HDR_ZIN } from './editor.js';
import { Panelen, meldKort } from './panelen.js';
import { nieuwId } from './tegels.js';
import './apparaten.js';
import { zetTaal } from './taal.js';

const app = (naam, doel, beeld) => ({ id: nieuwId(), soort: 'app', naam, doel, beeld });
const map = (naam, doel) => ({ id: nieuwId(), soort: 'map', naam, doel });
export const leeg = () => ({ id: nieuwId(), soort: 'leeg' });
// Zo begint het op een nieuwe pc. 'auto' = nog niet te zien, tot blijkt dat deze pc het echt heeft (zie ontdek)
const vast = id => ({ id }), auto = id => ({ id, uit: 'auto' }), uit = id => ({ id, uit: true });

export function standaard() {
  return {
    versie: 1,
    algemeen: {
      mat: 0,
      kleur: null,
      vervaag: 180,
      muis: true,
      thuisknop: true,
      winkleur: false,
      files: true,
      rond: true,
      samen: false,
      kamer: null,
      plaats: null,
      btVast: []
    },
    home: {
      rijen: [
        { id: 'apps', naam: 'Apps' },
        { id: 'games', naam: 'Games', uit: 'auto' },
        { id: 'blokken', naam: 'Bediening' },
        { id: 'mappen', naam: 'Mappen' }
      ],
      apps: [],
      games: { auto: true, items: [], weg: [] },
      blokken: [
        vast('muziek'),
        auto('bluetooth'),
        auto('lampen'),
        auto('schermen'),
        vast('weer'),
        vast('systeem'),
        vast('schijven')
      ],
      mappen: []
    },
    philips: {
      blokken: [
        vast('weer'),
        vast('apps'),
        vast('snel'),
        vast('mappen'),
        auto('bluetooth'),
        vast('bediening'),
        vast('systeem'),
        vast('schijven'),
        vast('muziek'),
        uit('kalender'),
        uit('timer'),
        uit('notitie')
      ],
      apps: [],
      mappen: []
    }
  };
}

// Bij de eerste start komen er tegels voor programma's die op deze pc staan, de bekendste eerst. Je eigen browser
// krijgt de eerste plek.
const BROWSER = [
  ['Brave', /^brave$/i],
  ['Chrome', /^google chrome$/i],
  ['Firefox', /^(mozilla )?firefox$/i],
  ['Opera', /^opera/i],
  ['Vivaldi', /^vivaldi$/i],
  ['MSEdge', /^microsoft edge$/i]
];

const BEKEND = [
  /^brave$/i,
  /^google chrome$/i,
  /^(mozilla )?firefox$/i,
  /^safari$/i,
  /^spotify$/i,
  /^apple music$/i,
  /^steam$/i,
  /^epic games launcher$/i,
  /^discord$/i,
  /^netflix$/i,
  /^disney\+$/i,
  /^(amazon )?prime video/i,
  /^apple tv$/i,
  /^youtube$/i,
  /^plex$/i,
  /^kodi$/i,
  /^vlc media player$/i,
  /^whatsapp$/i,
  /^telegram/i,
  /^adobe photoshop/i,
  /^xbox$/i,
  /^battle\.net$/i,
  /^ea( app)?$/i,
  /^ubisoft connect$/i,
  /^gog galaxy$/i,
  /^riot client$/i,
  /^roblox player$/i,
  /^minecraft launcher$/i,
  /^geforce now$/i,
  /^itunes$/i,
  /^obs studio$/i,
  /^word$/i,
  /^excel$/i,
  /^powerpoint$/i,
  /^outlook/i,
  /^microsoft teams/i,
  /^adobe (lightroom|premiere pro|illustrator)/i,
  /^davinci resolve$/i,
  /^blender/i,
  /^claude$/i,
  /^chatgpt$/i,
  /^icloud$/i
];

const VANWINDOWS = [
  /^Microsoft\.Windows\.Explorer$/i,
  /^MSEdge$/i,
  /^Microsoft\.Windows\.Photos_/i,
  /^Microsoft\.WindowsStore_/i,
  /^windows\.immersivecontrolpanel_/i
];

// Ontbrekende stukken aanvullen, zodat oude instellingen blijven werken
// Nieuwe onderdelen komen op hun bedoelde plek, zonder jouw eigen volgorde te veranderen
const erbij = (lijst, vast) => vast.forEach((d, n) => {
  if (lijst.some(r => r.id === d.id)) return;
  let p = 0;
  for (let k = n - 1; k >= 0; k--) {
    const j = lijst.findIndex(r => r.id === vast[k].id);
    if (j >= 0) {
      p = j + 1;
      break;
    }
  }
  lijst.splice(p, 0, d);
});

function vulAan(i) {
  const s = standaard();
  if (!i || !i.home) return s;
  i.algemeen = { ...s.algemeen, ...i.algemeen };
  i.home = { ...s.home, ...i.home };
  i.philips = { ...s.philips, ...i.philips };
  erbij(i.home.rijen, s.home.rijen);
  erbij(i.home.blokken, s.home.blokken);
  erbij(i.philips.blokken, s.philips.blokken);
  return i;
}

export class Scherm {
  constructor(soort) {
    this.soort = soort;
    this.rand = [0, 0, 0, 0];
    this.tn = this.ts = 0;
    this.glas = maakGlas(document.getElementById('glas'));
    if (this.glas.fout) setTimeout(() => zeg('log', { tekst: 'Eenvoudig glas: ' + this.glas.fout }), 1500);
    this.panelen = new Panelen({ laag: document.getElementById('paneel-laag'), maat: () => [innerWidth, innerHeight] });
    this.tv = [0, 1, 2].map(i => new Veer([.05, .08, .13][i], 2.2, 1, .0005));
    this.hv = new Veer(.2, 2.2, 1, .001);
    this.matv = new Veer(0, .6, 1, .001);
    this.begonnen = false;
    this.mengStap = this.mengStap.bind(this);
    document.addEventListener('contextmenu', e => e.preventDefault());
    document.addEventListener('dragstart', e => e.preventDefault());
    document.addEventListener('opslot', () => meldKort(HDR_ZIN));
    addEventListener('resize', () => {
      this.maat();
      wek();
    });
    this.berichten();
    bijElkBeeld((dt, t) => this.beeldje(dt, t));
  }

  maat() {
    this.glas.maat(innerWidth, innerHeight, devicePixelRatio || 1);
    if (this.begonnen) this.indeling(true);
  }

  bewaar() { zeg('bewaar', { inst: staat.inst }); }

  beeldje(dt, t) {
    if (this.glas.zwak) this.tempo(dt);
    let b = false;
    for (const v of [...this.tv, this.hv, this.matv])
      if (v.stap(dt)) b = true;
    this.glas.tint = this.tv.map(v => v.v);
    this.glas.helder = this.hv.v;
    this.glas.mat = this.matv.v;
    if (this.panelen.stap(dt)) b = true;
    if (this.begonnen && this.stap(dt, t)) b = true;
    this.glas.begin();
    if (this.begonnen) this.teken(this.glas);
    this.panelen.teken(this.glas);
    this.glas.teken();
    return b;
  }

  // Kan een kleine videokaart het niet bijhouden, dan wordt het glas wat grover getekend. De tekst blijft scherp.
  tempo(dt) {
    if (dt === 1 / 120) {
      this.tn = this.ts = 0;
      return;
    }
    this.tn++;
    this.ts += dt;
    if (this.tn < 50) return;
    const g = this.ts / this.tn;
    this.tn = this.ts = 0;
    if (g < .026 || this.glas.kwal <= .5) return;
    this.glas.kwal = this.glas.kwal > .8 ? .75 : .5;
    zeg('log', { tekst: 'Glas grover getekend: ' + Math.round(g * 1000) + ' ms per beeld' });
    this.maat();
  }

  // ---- De eerste keer op een pc ----
  // Mappen zijn meteen bekend; programma's, games, Bluetooth en lampen komen zodra Windows ze heeft opgenoemd
  eersteKeer(m) {
    const i = staat.inst,
      l = m.mappen || [],
      kies = () =>
        [
          ...['Downloads', 'Documenten', 'Afbeeldingen', "Video's"].map(n => l.find(x => x.naam === n)).filter(Boolean),
          ...l.filter(x => /-schijf$/.test(x.naam)).slice(0, 2)
        ].map(x => map(x.naam, x.pad));
    i.algemeen.eerste = true;
    i.home.mappen = kies();
    i.philips.mappen = kies().slice(0, 5);
  }

  eersteTegels() {
    const i = staat.inst;
    if (!i || !i.algemeen.eerste || i.home.apps.length || !staat.programmas.length) return;
    const uit = [], pak = f => {
      const p = staat.programmas.find(q => !uit.includes(q) && f(q));
      if (p) uit.push(p);
    };
    for (const [k, r] of BROWSER)
      if ((staat.browser || '').startsWith(k)) pak(q => r.test(q.naam));
    for (const r of BEKEND)
      if (uit.length < 8) pak(q => r.test(q.naam));
    for (const r of VANWINDOWS)
      if (uit.length < 5) pak(q => r.test(q.id));
    i.home.apps = uit.map(q => app(q.naam, q.id));
    i.philips.apps = uit.slice(0, 6).map(q => app(q.naam, q.id));
    this.bewaar();
    this.ververs();
    this.kies(this.rijen[0], 0, true);
  }

  // Iets dat op 'auto' stond blijkt er te zijn: dan komt het tevoorschijn. Heb je het zelf verborgen, dan blijft het
  // weg.
  ontdek(id, er) {
    const i = staat.inst;
    if (!er || !i || !this.begonnen) return;
    let n = 0;
    for (const l of [i.home.rijen, i.home.blokken, i.philips.blokken])
      for (const b of l)
        if (b.id === id && b.uit === 'auto') {
          delete b.uit;
          n++;
        }
    if (!n) return;
    if (this.soort === 'home') this.bewaar();
    this.ververs();
  }

  isAuto(id) { return (staat.inst.home.blokken.find(b => b.id === id) || {}).uit === 'auto'; }

  kijkRond() {
    const h = staat.hue.status, b = staat.bluetooth.radio;
    this.ontdek('games', staat.games.length);
    this.ontdek('bluetooth', b === 'aan' || b === 'uit');
    this.ontdek('lampen', !['zoeken', 'weg'].includes(h));
    this.ontdek('schermen', Object.values(staat.schermen).some(v => v != null));
  }

  beginnen(nieuw) {
    this.begonnen = true;
    this.opbouw();
    this.pasToe();
    this.maat();
    if (this.soort === 'home') {
      if (nieuw) this.bewaar();
      this.eersteTegels();
      if (staat.inst.algemeen.eerste) setTimeout(() => this.welkom && this.welkom(), 1100);
    }
    this.kijkRond();
  }

  mengStap() {
    this.mengKlok = 0;
    const v = Math.min(1, (performance.now() - this.mengSinds) / this.mengDuur);
    this.glas.mengT = v;
    this.glas.vers = true;
    wek();
    if (v < 1) this.mengKlok = setTimeout(this.mengStap, 66);
  }

  kleuren() {
    const p = staat.palet;
    if (!p) return;
    const a = staat.inst && staat.inst.algemeen.kleur, r = document.documentElement.style;
    r.setProperty('--a1r', `rgb(${(a || p.a1).map(Math.round)})`);
    r.setProperty('--a2r', `rgb(${p.a2.map(Math.round)})`);
    this.tv.forEach((v, i) => v.naar(p.tint[i] / 255));
    this.hv.naar(p.helder);
  }

  pasToe() {
    this.matv.naar(staat.inst.algemeen.mat);
    this.kleuren();
    oled();
  }

  berichten() {
    op('begin', m => {
      zetTaal(m.taal);
      const nieuw = !m.inst;
      staat.mappen = m.mappen || [];
      staat.autostart = !!m.autostart;
      staat.pijl = !!m.pijl;
      staat.files = !!m.files;
      staat.win11 = !!m.win11;
      staat.opMac = !!m.mac;
      if (staat.opMac) document.documentElement.classList.add('macos');
      staat.browser = m.browser;
      if (m.randen) this.rand = m.randen;
      this.achter(m.achter);
      if (nieuw && this.soort !== 'home') return; /* de eerste keer deelt het startscherm alles in */
      staat.inst = vulAan(m.inst);
      if (nieuw) this.eersteKeer(m);
      this.beginnen(nieuw);
    });
    op('instellingen', m => {
      staat.inst = vulAan(m.inst);
      if (this.begonnen) {
        this.pasToe();
        this.ververs();
      } else this.beginnen();
      meld('schermen');
      meld('hue');
    });
    op('randen', m => {
      this.rand = m.r;
      this.maat();
    });
    op('achter', m => this.achter(m.url));
    op('palet', m => {
      staat.palet = m;
      this.kleuren();
    });
    op('beeld', m => {
      const u = beeldPunten(m);
      if (!u) return;
      const eerste = !this.glas.heeftBeeld;
      if (this.mengKlok) {
        clearTimeout(this.mengKlok);
        this.mengKlok = 0;
      }
      this.glas.beeld(u, m.w, m.h);
      this.mengSinds = performance.now();
      this.mengDuur = eerste ? 1 : Math.max(120, m.duur || 500);
      if (this.glas.mengT < 1) this.mengStap(); else wek();
    });
    op('weer', m => {
      staat.weer = m.geen ? null : m;
      staat.weerGeen = !!m.geen;
      meld('weer');
    });
    op('muziek', m => {
      staat.spelers = m.spelers;
      meld('spelers');
    });
    op('systeem', m => {
      staat.systeem = m;
      meld('systeem');
    });
    op('schijven', m => {
      staat.schijven = m.lijst;
      meld('schijven');
    });
    op('schermen', m => {
      if (m.heel) {
        staat.hdrAan = m.hdr || [];
        staat.schermen = {};
        staat.schermNamen = m.namen;
        staat.hz = m.hz || {};
      }
      Object.assign(staat.schermen, m.waarden);
      meld('schermen');
      if (this.begonnen) this.kijkRond();
    });
    op('hue', m => {
      staat.hue = { kamers: [], ...m };
      meld('hue');
      if (this.begonnen) this.kijkRond();
    });
    op('hdr', m => {
      staat.hdr = m;
      meld('hdr');
    });
    op('bluetooth', m => {
      staat.bluetooth = m;
      meld('bluetooth');
      if (this.begonnen) this.kijkRond();
    });
    op('programmas', m => {
      staat.programmas = m.lijst;
      meld('programmas');
      if (this.begonnen && this.soort === 'home') this.eersteTegels();
    });
    op('games', m => {
      staat.games = m.lijst;
      meld('games');
      if (this.begonnen) this.kijkRond();
    });
    op('iconen', m => {
      Object.assign(staat.iconen, m.lijst);
      meld('iconen');
    });
    op('gekozen', m => this.panelen.antwoord(m));
    op('plaatsen', m => this.panelen.plaatsen && this.panelen.plaatsen(m));
    op('melding', m => meldKort(m.tekst));
  }

  // Vlak na het inloggen is Wallpaper Engine er nog niet: dan staat het laatste beeld ervan alvast achter het glas
  achter(url) {
    const oud = this.achterEl;
    if (url && !oud) {
      const e = this.achterEl = el('div');
      e.id = 'achter';
      e.style.backgroundImage = `url("${url}")`;
      document.body.prepend(e);
    } else if (!url && oud) {
      this.achterEl = null;
      oud.classList.add('weg');
      setTimeout(() => oud.remove(), 1700);
    }
  }

  begin() {
    this.glas.maat(innerWidth, innerHeight, devicePixelRatio || 1);
    return start();
  }

  // Iets openen; games via Steam of Epic, de rest via Windows
  openen(i) {
    if (['app', 'game', 'map', 'site', 'bestand'].includes(i.soort))
      zeg('open', { soort: i.soort, doel: i.doel, naam: i.naam });
  }

  tegelMenu(raster, t, x, y, { vervang, weg }) {
    const i = t.item;
    if (i.soort === 'blok') return this.panelen.menu(x, y, this.algemeenMenu());
    if (i.soort === 'plus' || i.soort === 'leeg') return vervang(t);
    this.panelen.menu(x, y, [
      { naam: 'Openen', icoon: 'rechts', op: () => this.openen(i) },
      { naam: 'Iets anders kiezen', icoon: 'plus', op: () => vervang(t) },
      ...(i.soort === 'game' ? [] : [{ naam: 'Naam wijzigen', icoon: 'potlood', op: () => this.panelen.hernoem(i, n => {
        i.naam = n;
        t.vul();
        this.bewaar();
        this.ververs();
      }) }]),
      { naam: 'Tegels verplaatsen', icoon: 'greep', op: () => this.zetBewerken(true) },
      { naam: 'Weghalen', icoon: 'kruis', rood: true, op: () => weg(t) }
    ]);
  }
}

export { meng };
