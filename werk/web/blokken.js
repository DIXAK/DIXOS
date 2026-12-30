// De onderdelen die op beide schermen voorkomen: muziek, weer, lampen, helderheid, systeem en schijven.
import { Veer, klem, el, veilig, bijElkBeeld, plaatjeKleur } from './motor.js';
import { icoon, weerIcoon, weerWoord } from './iconen.js';
import { zeg } from './brug.js';

export const staat = {
  inst: null,
  palet: null,
  weer: null,
  spelers: [],
  systeem: null,
  schijven: [],
  schermen: {},
  schermNamen: {},
  hz: {},
  hue: { status: 'zoeken', kamers: [] },
  bluetooth: { radio: 'zoeken', toestellen: [], gevonden: [], uit: [] },
  programmas: [],
  games: [],
  iconen: {},
  hdr: null
};

const kijkers = {};

export function kijk(t, f) {
  (kijkers[t] ||= new Set()).add(f);
  return () => kijkers[t].delete(f);
}

export function meld(t) {
  for (const f of [...(kijkers[t] || [])]) f();
}

const tijd = s => {
  s = Math.max(0, Math.round(s));
  return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0');
};

export const grootte = b => b >= 1e12
  ? (b / 1099511627776).toFixed(1).replace('.', ',') + ' TB'
  : b >= 1073741824 * 10
  ? Math.round(b / 1073741824) + ' GB'
  : (b / 1073741824).toFixed(1).replace('.', ',') + ' GB';

const snel = b => b > 1048576 ? (b / 1048576).toFixed(1).replace('.', ',') + ' MB/s' : Math.round(b / 1024) + ' kB/s';

export function knop(ic, titel, f, klasse = '') {
  const k = el('button', 'rond ' + klasse, icoon(ic));
  k.title = titel;
  k.dataset.focus = '';
  k.addEventListener('click', e => {
    e.stopPropagation();
    f(e);
  });
  stil(k);
  return k;
}

// Bediening binnen een tegel mag de tegel zelf niet aanzetten
export function stil(e) {
  for (const s of ['pointerdown', 'pointerup']) e.addEventListener(s, m => m.stopPropagation());
  return e;
}

// Dikke schuif zoals in het bedieningspaneel van een iPhone
export class Schuif {
  constructor(o) {
    Object.assign(
      this,
      { staand: false, waarde: 50, icoon: 'zon', naam: '', eenheid: '%', stap: 5, op() { }, uit: false },
      o
    );
    this.el = el('div', 'schuif ' + (this.staand ? 'staand' : 'liggend'));
    this.el.dataset.focus = 'schuif';
    this.el.schuif = this;
    this.vulEl = el('div', 'schuif-vul');
    this.ic = el('div', 'schuif-ic', icoon(this.icoon));
    this.getal = el('div', 'schuif-getal');
    this.label = el('div', 'schuif-naam', veilig(this.naam));
    this.el.append(this.vulEl, this.ic, this.label, this.getal);
    if (this.waarde == null) {
      this.onbekend = true;
      this.waarde = 0;
    }
    this.veer = new Veer(this.waarde / 100, .3, 1, .0004);
    this.toon(this.waarde / 100);
    this.weg = bijElkBeeld(dt => {
      if (!this.veer.stap(dt)) return false;
      this.toon(this.veer.v);
      return true;
    });
    stil(this.el);
    // Wieltje werkt alleen vlak nadat je de schuif zelf hebt vastgepakt; anders verandert er per ongeluk iets terwijl
    // je scrolt
    this.el.addEventListener('pointerdown', m => this.pak(m));
    this.el.addEventListener('wheel', m => {
      if (this.dicht || performance.now() > (this.geraakt || 0)) return;
      m.preventDefault();
      m.stopPropagation();
      this.schuif(m.deltaY < 0 ? this.stap : -this.stap);
      this.geraakt = performance.now() + 2500;
    }, { passive: false });
  }

  toon(v) {
    const p = (klem(v, 0, 1) * 100);
    this.vulEl.style.transform = this.staand
      ? `translate3d(0,${(100 - p).toFixed(2)}%,0)`
      : `translate3d(${(p - 100).toFixed(2)}%,0,0)`;
    this.getal.textContent = this.onbekend ? '–' : Math.round(p) + this.eenheid;
    this.el.classList.toggle('laag', p < 16);
    if (!this.staand) {
      const in_ = p > 80;
      this.getal.classList.toggle('in', in_);
      this.getal.style.right = in_ ? `calc(${(100 - p).toFixed(2)}% + 14px)` : '';
    }
  }

  zet(v) {
    if (this.sleept || performance.now() < (this.wacht || 0) || v == null) return;
    const eerst = this.onbekend;
    this.onbekend = false;
    this.waarde = v;
    this.veer.naar(v / 100);
    if (eerst) this.toon(this.veer.v);
  }

  dwing(v) {
    this.wacht = 0;
    this.zet(v);
  }

  // Op slot: grijs, en een klik vertelt waarom
  slot(dicht) {
    this.dicht = !!dicht;
    this.el.classList.toggle('dicht', this.dicht);
  }

  schuif(d) {
    if (this.dicht) return this.opSlot();
    this.geef(klem(Math.round((this.onbekend ? 50 : this.waarde) / this.stap) * this.stap + d, 0, 100), true);
  }

  geef(v, klaar) {
    if (!Number.isFinite(v)) return;
    this.onbekend = false;
    this.waarde = v;
    this.wacht = performance.now() + 2500;
    this.veer.naar(v / 100);
    this.op(Math.round(v), klaar);
  }

  opSlot() { this.el.dispatchEvent(new CustomEvent('opslot', { bubbles: true })); }

  pak(m) {
    if (m.button !== 0) return;
    if (this.dicht) return this.opSlot();
    this.sleept = true;
    this.el.setPointerCapture(m.pointerId);
    this.el.classList.add('bezig');
    const b = this.el.getBoundingClientRect();
    const naar = (e, k) => {
      const v = this.staand ? 1 - (e.clientY - b.top) / b.height : (e.clientX - b.left) / b.width;
      this.geef(klem(v * 100, 0, 100), k);
    };
    const beweeg = e => naar(e, false), los = e => {
      this.sleept = false;
      this.el.classList.remove('bezig');
      this.el.removeEventListener('pointermove', beweeg);
      this.el.removeEventListener('pointerup', los);
      this.el.removeEventListener('pointercancel', los);
      this.geraakt = performance.now() + 2500;
      naar(e, true);
    };
    naar(m, false);
    this.el.addEventListener('pointermove', beweeg);
    this.el.addEventListener('pointerup', los);
    this.el.addEventListener('pointercancel', los);
  }
}

export class Schakelaar {
  constructor(aan, f, titel = '') {
    this.el = el('button', 'schakelaar', '<i></i>');
    this.el.dataset.focus = '';
    this.el.title = titel;
    this.zet(aan);
    stil(this.el);
    this.el.addEventListener('click', e => {
      e.stopPropagation();
      this.zet(!this.aan);
      f(this.aan);
    });
  }

  zet(a) {
    this.aan = a;
    this.el.classList.toggle('aan', !!a);
  }
}

export class Blok {
  constructor(klasse) {
    this.el = el('div', 'blok ' + klasse);
    this.uit = [];
  }

  volg(t, f) {
    this.uit.push(kijk(t, f));
    f();
  }

  sluit() {
    for (const f of this.uit) f();
  }
}

// ---- Muziek ----
export class Muziek extends Blok {
  constructor({ vorm = 'kaart', nummer = 0 } = {}) {
    super('b-muziek ' + vorm);
    this.nummer = nummer;
    this.vorm = vorm;
    this.el.innerHTML = `<div class="hoes-waas"></div><div class="hoes">`
      + `<div class="hoes-leeg">${icoon('noot')}</div>`
      + `<img alt=""></div><div class="m-tekst"><b></b>`
      + `<span></span><em></em></div><div class="m-balk" data-focus="">`
      + `<i></i></div><div class="m-tijd"><span></span>`
      + `<span></span></div><div class="m-knoppen"></div>`;
    this.q = s => this.el.querySelector(s);
    const d = w =>
      () => this.s ? zeg('muziek', { id: this.s.id, wat: w }) : zeg('open', { soort: 'app', doel: this.spotify() });
    this.vorige = knop('vorige', 'Vorige', d('vorige'));
    this.speel = knop('speel', 'Afspelen', d('speel'), 'groot');
    this.volgende = knop('volgende', 'Volgende', d('volgende'));
    this.q('.m-knoppen').append(this.vorige, this.speel, this.volgende);
    const b = this.q('.m-balk');
    stil(b);
    b.addEventListener('click', e => {
      if (!this.s || !this.s.duur) return;
      const r = b.getBoundingClientRect(), v = klem((e.clientX - r.left) / r.width, 0, 1);
      this.start = v * this.s.duur;
      this.sinds = performance.now();
      this.tik();
      zeg('muziek', { id: this.s.id, wat: 'naar', waarde: this.start });
    });
    this.volg('spelers', () => this.toon());
    this.klok = setInterval(() => this.tik(), 500);
  }

  spotify() {
    const p = staat.programmas.find(p => p.naam === 'Spotify');
    return p ? p.id : 'Spotify';
  }

  sluit() {
    super.sluit();
    clearInterval(this.klok);
  }

  toon() {
    const s = this.s = staat.spelers[this.nummer] || null;
    this.el.classList.toggle('leeg', !s);
    this.el.classList.toggle('speelt', !!(s && s.speelt));
    const t = s ? [s.titel || s.app, s.artiest || s.app, s.app] : ['Er speelt niets', 'Start Spotify', ''];
    const [b, a, m] = [this.q('.m-tekst b'), this.q('.m-tekst span'), this.q('.m-tekst em')];
    if (b.textContent !== t[0]) b.textContent = t[0];
    a.textContent = t[1];
    m.textContent = t[2];
    this.speel.innerHTML = icoon(s && s.speelt ? 'pauze' : 'speel');
    this.speel.title = s && s.speelt ? 'Pauzeren' : 'Afspelen';
    const h = s && s.hoes || '';
    if (h !== this.hoes) {
      this.hoes = h;
      const i = this.q('.hoes img'), w = this.q('.hoes-waas');
      if (h) {
        const n = new Image();
        n.onload = () => {
          if (this.hoes !== h) return;
          i.src = h;
          i.classList.add('er');
          w.style.backgroundImage = `url("${h}")`;
          w.classList.add('er');
        };
        n.src = h;
      } else {
        i.classList.remove('er');
        w.classList.remove('er');
      }
      plaatjeKleur(h).then(k => {
        if (this.hoes === h) this.el.style.setProperty('--hoeskleur', k ? k.map(v => v | 0).join(',') : '');
      });
    }
    if (s) {
      this.start = s.positie;
      this.sinds = performance.now();
    }
    this.tik();
  }

  tik() {
    const s = this.s, d = s && s.duur || 0;
    let p = s ? this.start + (s.speelt ? (performance.now() - this.sinds) / 1000 : 0) : 0;
    p = klem(p, 0, d || 0);
    this.q('.m-balk i').style.transform = `scaleX(${d ? (p / d).toFixed(4) : 0})`;
    const [a, b] = this.el.querySelectorAll('.m-tijd span');
    a.textContent = d ? tijd(p) : '';
    b.textContent = d ? '-' + tijd(d - p) : '';
    this.el.classList.toggle('duurloos', !d);
  }
}

// ---- Weer ----
export class Weer extends Blok {
  constructor({ vorm = 'kaart', panelen } = {}) {
    super('b-weer ' + vorm);
    this.panelen = panelen;
    this.volg('weer', () => this.toon());
  }

  toon() {
    const w = staat.weer;
    this.el.classList.toggle('zonder', !w);
    if (!w) {
      this.el.innerHTML = '<div class="wacht">Weer ophalen…</div>';
      if (staat.weerGeen) {
        const l = el(
          'div',
          'l-leeg',
          `<div class="l-bol">${icoon('speld')}</div><b>Weer</b><span>Kies eerst je plaats.</span>`
        ),
          b = stil(el('button', 'pil', 'Plaats kiezen'));
        b.dataset.focus = '';
        b.addEventListener('click', e => {
          e.stopPropagation();
          if (this.panelen) this.panelen.plaats();
        });
        l.append(b);
        this.el.firstChild.replaceWith(l);
      }
      return;
    }
    this.el.innerHTML =
      `<div class="w-nu">${weerIcoon(w.nu.code, w.nu.nacht)}<div class="w-graad">${Math.round(w.nu.temp)}°</div><div class="w-tekst"><b>${weerWoord(w.nu.code)}</b> <span>Voelt als ${Math.round(w.nu.voelt)}°</span><span class="w-extra">${veilig(w.plaats)} · wind ${Math.round(w.nu.wind)} km/u</span></div></div>
<div class="w-dagen">${w.dagen.slice(0, 4).map(d => `<div><span>${veilig(d.naam)}</span>${weerIcoon(d.code)}<b>` + `${Math.round(d.max)}°<i>${Math.round(d.min)}°</i>` + `</b><em>${d.regen}%</em></div>`).join('')}</div>`;
  }
}

// ---- Lampen (Philips Hue) ----
const kamerIcoon = s => /living|lounge|tv|recreation|man_cave/i.test(s)
  ? 'bank'
  : /bed|nursery|guest/i.test(s)
  ? 'bed'
  : /office|computer|studio/i.test(s)
  ? 'scherm'
  : /hall|front|closet|stair|toilet|bathroom/i.test(s)
  ? 'muur'
  : 'lamp';

export const lampZin = k => !k.aan ? 'Uit' : (k.deels ? 'Deels aan' : 'Aan') + ' · ' + k.helderheid + '%';
export function lampenAan() { return staat.hue.kamers.filter(k => k.aan).length; }

export function favorieteKamer() {
  const k = staat.hue.kamers, f = staat.inst && staat.inst.algemeen.kamer;
  return k.find(x => x.id === f) || k.find(x => x.aan) || k[0] || null;
}

export function zetKamer(k, wat) {
  Object.assign(k, wat);
  if ('helderheid' in wat) k.aan = wat.helderheid > 0;
  meld('hue');
}

export class Lampen extends Blok {
  constructor({ vorm = 'kaart', open } = {}) {
    super('b-lampen ' + vorm);
    this.open = open;
    this.stand = '';
    this.volg('hue', () => this.toon());
  }

  toon() {
    const h = staat.hue, k = favorieteKamer(), stand = h.status === 'ok' && k ? 'ok' + k.id : h.status;
    if (stand !== this.stand) {
      this.stand = stand;
      this.el.innerHTML = '';
      if (this.sch) {
        this.sch.weg();
        this.sch = null;
      }
      if (h.status === 'ok' && k) {
        this.kop = el('div', 'l-kop');
        this.sw = new Schakelaar(k.aan, a => {
          const n = favorieteKamer();
          zetKamer(n, { aan: a });
          zeg('hue', { wat: 'aan', kamer: n.id, waarde: a });
        }, 'Aan of uit');
        this.tekst = el('div', 'l-tekst');
        this.bol = el('div', 'l-bol', icoon(kamerIcoon(k.soort)));
        this.kop.append(this.bol, this.tekst, this.sw.el);
        this.sch = new Schuif({ icoon: 'lamp', waarde: k.aan ? k.helderheid : 0, op: (v, klaar) => {
          const n = favorieteKamer();
          zetKamer(n, { helderheid: v });
          zeg('hue', { wat: 'helder', kamer: n.id, waarde: v, klaar });
        } });
        const meer = stil(el('button', 'l-meer', 'Alle kamers'));
        meer.dataset.focus = '';
        meer.addEventListener('click', e => {
          e.stopPropagation();
          this.open && this.open();
        });
        this.voet = el('div', 'l-voet');
        this.voet.append(el('span'), meer);
        this.el.append(this.kop, this.sch.el, this.voet);
      } else {
        const t = {
          zoeken: ['Lampen', 'Je Hue-bridge wordt gezocht…'],
          weg: ['Lampen', 'Geen Hue-bridge gevonden op je netwerk.'],
          koppelen: ['Philips Hue', 'Je bridge is gevonden.'],
          ok: ['Philips Hue', 'Er zijn nog geen kamers ingesteld.']
        }[h.status]
          || ['Lampen', h.uitleg || 'Even geen contact met je bridge.'];
        this.el.append(el(
          'div',
          'l-leeg',
          `<div class="l-bol aan">${icoon('lamp')}</div><b>${t[0]}</b><span>${t[1]}</span>`
        ));
        if (h.status === 'koppelen' || h.status === 'weg') {
          const b = stil(el('button', 'pil', h.status === 'weg' ? 'Opnieuw zoeken' : 'Koppelen'));
          b.dataset.focus = '';
          b.addEventListener('click', e => {
            e.stopPropagation();
            if (h.status === 'weg') zeg('hue', { wat: 'zoek' }); else this.open && this.open();
          });
          this.el.firstChild.append(b);
        }
      }
    }
    if (h.status === 'ok' && k && this.sch) {
      this.tekst.innerHTML = `<b>${veilig(k.naam)}</b><span>${lampZin(k)}</span>`;
      this.sw.zet(k.aan);
      this.sch.zet(k.aan ? k.helderheid : 0);
      this.bol.classList.toggle('aan', k.aan);
      this.el.style.setProperty('--lamp', (k.kleur || [255, 200, 120]).join(','));
      const n = lampenAan();
      this.voet.firstChild.textContent = n ? n + (n === 1 ? ' kamer aan' : ' kamers aan') : 'Alles is uit';
    }
  }
}

// ---- Helderheid van beide schermen ----
export const opSlot = n => (staat.hdrAan || []).includes(n);

export function zetHelder(scherm, v, klaar) {
  const s = staat.schermen, samen = staat.inst && staat.inst.algemeen.samen;
  if (opSlot(scherm)) return;
  s[scherm] = v;
  zeg('helder', { scherm, waarde: v, klaar });
  const a = scherm === 'home' ? 'philips' : 'home';
  if (samen && staat.schermNamen[a] && !opSlot(a)) {
    s[a] = v;
    zeg('helder', { scherm: a, waarde: v, klaar });
  }
  meld('schermen');
}

export const schermNaam = n => staat.schermNamen[n] || (n === 'home' ? 'Scherm' : 'Tweede scherm');
export const STANDEN = [['Dag', 85, 80], ['Avond', 45, 40], ['Nacht', 15, 12]];

export function zetStand(a, b) {
  const i = staat.inst.algemeen, was = i.samen;
  i.samen = false;
  if (staat.schermNamen.home) zetHelder('home', a, true);
  if (staat.schermNamen.philips) zetHelder('philips', b, true);
  i.samen = was;
}

export class Schermen extends Blok {
  constructor({ vorm = 'kaart' } = {}) {
    super('b-schermen ' + vorm);
    const kop = el('div', 'kop', 'Helderheid');
    this.vakken = el('div', 'sch-vakken');
    this.s = {};
    const plat = vorm === 'smal';
    this.v = {};
    for (const n of ['home', 'philips']) {
      this.s[n] = new Schuif({
        staand: !plat,
        icoon: plat ? (n === 'home' ? 'scherm' : 'staand') : 'zon',
        naam: ' ',
        waarde: staat.schermen[n],
        op: (v, k) => zetHelder(n, v, k)
      });
      const v = this.v[n] = el('div', 'sch-vak');
      v.append(this.s[n].el);
      if (!plat) v.append(el('span'));
      this.vakken.append(v);
    }
    if (!plat) {
      this.standen = el('div', 'sch-standen');
      for (const [n, a, b] of STANDEN) {
        const k = stil(el('button', 'pil', n));
        k.dataset.focus = '';
        k.addEventListener('click', e => {
          e.stopPropagation();
          zetStand(a, b);
          for (const q in this.s) this.s[q].dwing(staat.schermen[q]);
        });
        this.standen.append(k);
      }
      const links = el('div', 'sch-links');
      links.append(kop, this.standen);
      this.el.append(links, this.vakken);
    } else this.el.append(kop, this.vakken);
    const uitleg = el('div', 'sch-slot', 'Zet HDR uit om deze functie te ontgrendelen');
    (plat ? this.el : this.el.firstElementChild).append(uitleg);
    this.volg('schermen', () => {
      uitleg.hidden = !Object.keys(this.s).some(opSlot);
      for (const n in this.s) {
        this.s[n].slot(opSlot(n));
        this.s[n].zet(staat.schermen[n]);
        this.v[n].style.display = staat.schermNamen[n] ? '' : 'none';
        (plat ? this.s[n].label : this.v[n].lastChild).textContent = schermNaam(n);
      }
    });
  }

  sluit() {
    super.sluit();
    for (const n in this.s) this.s[n].weg();
  }
}

// ---- Systeem ----
const ring = (r, k) => {
  const o = 2 * Math.PI * r;
  return `<circle class="r-baan" cx="60" cy="60" r="${r}"/>`
    + `<circle class="r-${k}" cx="60" cy="60" r="${r}" stroke-dasharray="${o.toFixed(1)}" `
    + `stroke-dashoffset="${o.toFixed(1)}" data-o="${o}"/>`;
};

export class Systeem extends Blok {
  constructor({ vorm = 'kaart' } = {}) {
    super('b-systeem ' + vorm);
    this.el.innerHTML =
      `<svg class="ringen" viewBox="0 0 120 120">${ring(52, 'a')}${ring(38.500, 'b')}${ring(25, 'c')}</svg>`
        + `<div class="s-lijst"><div class="ka"><i></i><span>Processor</span>`
        + `<b></b></div><div class="kb"><i></i><span>Videokaart</span>`
        + `<b></b></div><div class="kc"><i></i><span>Geheugen</span>`
        + `<b></b></div><p></p></div>`
        + (vorm === 'breed'
          ? '<div class="s-top"><div class="kop">Meest actief</div><ol></ol></div>'
          : '');
    this.volg('systeem', () => this.toon());
  }

  toon() {
    const s = staat.systeem;
    if (!s) return;
    const v = { a: s.cpu, b: s.gpu, c: s.ram };
    for (const k in v) {
      const c = this.el.querySelector('.r-' + k);
      c.style.strokeDashoffset = (c.dataset.o * (1 - klem(v[k], .5, 100) / 100)).toFixed(1);
      this.el.querySelector('.k' + k + ' b').textContent = Math.round(v[k]) + '%';
    }
    if (s.gpuTemp) this.el.querySelector('.kb span').innerHTML = `Videokaart <small>${s.gpuTemp}°</small>`;
    this.el.querySelector('p').textContent = '↓ ' + snel(s.in) + '    ↑ ' + snel(s.uit);
    const o = this.el.querySelector('ol');
    if (o)
      o.innerHTML = s.top
        .slice(0, 5)
        .map(p => `<li><span>${veilig(p.naam)}</span><b>${p.cpu.toFixed(1).replace('.', ',')}%</b></li>`)
        .join('');
  }
}

// ---- Schijven ----
export class Schijven extends Blok {
  constructor({ vorm = 'kaart' } = {}) {
    super('b-schijven ' + vorm);
    this.volg('schijven', () => this.toon());
    this.panelen = arguments[0] && arguments[0].panelen;
  }

  toon() {
    this.el.innerHTML = `<div class="kop">Schijven</div><div class="d-lijst">`
      + `${staat.schijven.map(d => { const v = 1 - d.vrij / d.totaal; return `<div class="${v > .93 ? 'vol' : ''}"><b>${veilig(d.letter)}</b>` + `<div class="d-balk"><i style="transform:scaleX(${v.toFixed(3)})">` + `</i></div><span>${grootte(d.vrij)} vrij</span>` + `</div>`; }).join('')}`
      + `</div>`;
    if (!this.panelen) return;
    const k = el('button', 'opschoon', 'Opschonen');
    k.dataset.focus = '';
    k.addEventListener('click', e => {
      e.stopPropagation();
      this.panelen.opschonen();
    });
    this.el.querySelector('.kop').append(stil(k));
  }
}

export const SOORTEN = {
  muziek: [Muziek, 'Muziek', 'noot'],
  weer: [Weer, 'Weer', 'zon'],
  lampen: [Lampen, 'Lampen', 'lamp'],
  schermen: [Schermen, 'Helderheid', 'scherm'],
  systeem: [Systeem, 'Systeem', 'chip'],
  schijven: [Schijven, 'Schijven', 'schijf']
};
