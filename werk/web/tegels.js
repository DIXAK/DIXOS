// Tegels in een rij of raster: vergroten, kantelen, schuiven, verslepen. Het glas eronder beweegt precies mee.
import { Veer, klem, el, veilig, plaatjeKleur, wek } from './motor.js';
import { icoon } from './iconen.js';

let teller = 1;
export const nieuwId = () => 't' + Date.now().toString(36) + (teller++).toString(36);
const LEEG = new Set(['plus', 'leeg']);

export class Tegel {
  constructor(raster, item) {
    this.r = raster;
    this.item = item;
    this.el = el('div', 'tegel s-' + item.soort);
    this.vlak = el('div', 'tegel-vlak');
    this.naam = el('div', 'tegel-naam');
    this.el.append(this.vlak, this.naam);
    this.x = new Veer(0, .5, .84, .03);
    this.y = new Veer(0, .5, .84, .03);
    this.s = new Veer(1, .4, .68, .0004);
    this.f = new Veer(0, .32, 1, .002);
    this.o = new Veer(0, .4, 1, .003);
    this.kx = new Veer(0, .45, .7, .0004);
    this.ky = new Veer(0, .45, .7, .0004);
    this.kleur = null;
    this.fase = Math.random() * 6;
    this.vorige = '';
    this.vul();
    this.luister();
  }

  vul() {
    const i = this.item, r = this.r;
    let h = '';
    this.el.className = 'tegel s-' + i.soort + (r.naamBinnen ? ' binnen' : '');
    this.el.style.width = r.breed + 'px';
    this.el.style.height = r.hoog + 'px';
    this.vlak.style.borderRadius = r.straal + 'px';
    const plaat = r.beeldVan ? r.beeldVan(i) : i.beeld;
    // Eén tekentje per soort; in een smalle rij staat het klein met de naam ernaast, in een groot vak groot met de naam
    // eronder
    const teken = {
      map: /^[A-Z]:\\?$/i.test(i.doel || '') ? 'schijf' : 'map',
      site: 'wereld',
      bestand: 'bestand',
      game: 'controller'
    }[i.soort],
      regel = r.regels ? !LEEG.has(i.soort) && i.soort !== 'blok' : i.soort === 'map' && !r.naamBinnen;
    if (LEEG.has(i.soort))
      h = `<div class="plus">${icoon('plus')}</div>`;
    else if (i.soort === 'blok')
      h = '';
    else if (regel)
      h =
        `<div class="regel">${plaat ? `<img class="icoon mini" decoding="sync" crossorigin="anonymous" src="${veilig(plaat)}" alt="">` : icoon(teken || 'apps')}`
          + `<b>${veilig(i.naam)}</b></div>`;
    else if (i.soort === 'game')
      h = (plaat
        ? `<img class="poster" decoding="sync" crossorigin="anonymous" src="${veilig(plaat)}" alt="">`
        : `<div class="posterloos">${i.icoonUrl ? `<img decoding="sync" src="${veilig(i.icoonUrl)}" alt="">` : icoon('controller')}`
          + `<b>${veilig(i.naam)}</b></div>`)
        + '<div class="glans"></div>';
    else
      h = (plaat
        ? `<img class="icoon${i.logo ? ' merk' : ''}" decoding="sync" crossorigin="anonymous" `
          + `src="${veilig(plaat)}" alt="">`
        : `<div class="letter">${teken ? icoon(teken) : veilig((i.naam || '?')[0].toUpperCase())}</div>`);
    if (i.soort === 'blok') {
      if (!this.blok) {
        this.blok = r.maakBlok(i);
        this.vlak.append(this.blok.el);
      }
    }
    else this.vlak.innerHTML = h;
    if (!LEEG.has(i.soort) && !r.vast) {
      const w = el('button', 'weg', icoon('min'));
      w.title = 'Weghalen';
      w.addEventListener('pointerdown', e => e.stopPropagation());
      w.addEventListener('click', e => {
        e.stopPropagation();
        r.haalWeg(this);
      });
      this.vlak.append(w);
    }
    this.naam.textContent = i.soort === 'plus' || i.soort === 'leeg'
      ? (r.naamBinnen || i.soort === 'leeg' ? '' : 'Toevoegen')
      : regel || i.soort === 'blok' || (r.naamBinnen && i.soort === 'game' && !plaat)
      ? ''
      : i.naam;
    this.kleur = null;
    if (plaat && i.soort !== 'game')
      plaatjeKleur(plaat).then(k => {
        this.kleur = k;
        wek();
      });
  }

  luister() {
    const e = this.el, r = this.r;
    let neer = null, lang = 0;
    e.addEventListener('pointerenter', () => {
      if (r.muisAan()) r.kies(this);
    });
    e.addEventListener('pointerleave', () => { this.kantel(0, 0); });
    e.addEventListener('pointermove', m => {
      if (neer
        && r.bewerken
        && !r.sleep
        && !LEEG.has(this.item.soort)
        && Math.hypot(m.clientX - neer.x, m.clientY - neer.y) > 6)
        r.beginSleep(this, m);
      if (!r.muisAan()) return;
      if (r.focus !== this && !r.sleep) r.kies(this);
      const b = r.schermVak(this);
      this.kantel(klem((m.clientX - b.x) / b.w * 2 - 1, -1, 1), klem((m.clientY - b.y) / b.h * 2 - 1, -1, 1));
    });
    e.addEventListener('pointerdown', m => {
      if (m.button !== 0) return;
      neer = { x: m.clientX, y: m.clientY };
      this.druk = true;
      this.r.doel();
      clearTimeout(lang);
      lang = setTimeout(() => {
        if (neer && !r.bewerken && !r.vast) {
          r.vraagBewerken();
          neer.lang = true;
        }
      }, 620);
    });
    const los = () => {
      clearTimeout(lang);
      this.druk = false;
      this.r.doel();
    };
    e.addEventListener('pointerup', m => {
      const n = neer;
      neer = null;
      los();
      if (r.sleep || !n || m.button !== 0 || n.lang) return;
      if (Math.hypot(m.clientX - n.x, m.clientY - n.y) < 8) r.actie(this, 'muis');
    });
    e.addEventListener('pointercancel', () => {
      neer = null;
      los();
    });
    e.addEventListener('contextmenu', m => {
      m.preventDefault();
      neer = null;
      los();
      r.menu(this, m);
    });
  }

  kantel(nx, ny) {
    const k = this.r.kantel;
    this.ky.naar(-nx * .13 * k);
    this.kx.naar(ny * .13 * k);
  }
}

export class Raster {
  constructor(o) {
    Object.assign(
      this,
      {
        breed: 295,
        hoog: 166,
        gatX: 28,
        gatY: 28,
        kolommen: 999,
        straal: 32,
        naamBinnen: false,
        regels: false,
        vergroot: 1.1,
        kantel: 1,
        vast: false,
        wit: .06,
        waas: .12,
        actie() { },
        menu() { },
        haalWeg() { },
        gekozen() { },
        vraagBewerken() { },
        gewijzigd() { },
        muisAan: () => true,
        beeldVan: null,
        maakBlok: null
      },
      o
    );
    this.el = el('div', 'raster ' + (o.klasse || ''));
    this.tegels = [];
    this.focus = null;
    this.bewerken = false;
    this.sleep = null;
    this.ox = this.oy = 0;
    this.pak = null;
  }

  // Items bijwerken: bestaande tegels blijven staan en schuiven naar hun nieuwe plek
  zet(items, ineens = false) {
    const oud = new Map(this.tegels.map(t => [t.item.id, t]));
    const nieuw = [];
    items.forEach((it, i) => {
      let t = oud.get(it.id);
      if (t) {
        oud.delete(it.id);
        const zelfde = t.item === it || JSON.stringify(t.item) === JSON.stringify(it);
        t.item = it;
        if (!zelfde) t.vul();
      }
      else {
        t = new Tegel(this, it);
        const [x, y] = this.plek(i);
        t.x.zet(x);
        t.y.zet(y);
        if (ineens) t.o.zet(1); else {
          t.s.zet(.7);
          t.o.zet(0);
        }
        this.el.append(t.el);
        t.o.naar(1);
      }
      nieuw.push(t);
    });
    for (const t of oud.values()) {
      t.el.remove();
      if (t.blok && t.blok.sluit) t.blok.sluit();
      if (this.focus === t) this.focus = null;
    }
    this.tegels = nieuw;
    this.doel();
    wek();
  }

  plek(i) {
    const k = i % this.kolommen, r = Math.floor(i / this.kolommen);
    return [k * (this.breed + this.gatX), r * (this.hoog + this.gatY)];
  }

  zetBreed(b) {
    if (Math.abs(b - this.breed) < .01) return;
    this.breed = b;
    for (const t of this.tegels) t.el.style.width = b + 'px';
    this.doel();
  }

  zetHoog(h) {
    h = Math.round(h);
    if (h === this.hoog) return;
    this.hoog = h;
    for (const t of this.tegels) t.el.style.height = h + 'px';
    this.doel();
  }

  get breedte() {
    const n = Math.min(this.tegels.length, this.kolommen);
    return n ? n * this.breed + (n - 1) * this.gatX : 0;
  }

  get hoogte() {
    const r = Math.ceil(this.tegels.length / this.kolommen);
    return r ? r * this.hoog + (r - 1) * this.gatY : 0;
  }

  schermVak(t) { return { x: this.ox + t.x.v, y: this.oy + t.y.v, w: this.breed, h: this.hoog }; }

  kies(t, stil) {
    if (this.focus === t) return;
    if (this.focus) this.focus.kantel(0, 0);
    this.focus = t;
    this.doel();
    if (!stil) this.gekozen(t);
  }

  doel() {
    const fi = this.focus && !this.bewerken ? this.tegels.indexOf(this.focus) : -1,
      ruim = fi >= 0 ? this.breed * (this.vergroot - 1) * .42 : 0;
    this.tegels.forEach((t, i) => {
      if (this.sleep && this.sleep.t === t) return;
      let [x, y] = this.plek(i);
      if (fi >= 0 && i !== fi && Math.floor(i / this.kolommen) === Math.floor(fi / this.kolommen))
        x += i < fi ? -ruim : ruim;
      const aan = t === this.focus;
      t.x.naar(x);
      t.y.naar(y);
      t.f.naar(aan ? 1 : 0);
      const basis = this.pak === t ? this.vergroot * 1.06 : aan ? (this.bewerken ? 1.04 : this.vergroot) : 1;
      t.s.naar(t.druk ? basis * .955 : basis);
      t.el.classList.toggle('aan', aan);
      t.el.style.zIndex = this.pak === t ? 5 : aan ? 4 : 1;
    });
    wek();
  }

  // Bewerken: tegels wiebelen, verslepen kan
  zetBewerken(b) {
    this.bewerken = b;
    this.pak = null;
    this.el.classList.toggle('bewerken', b);
    this.doel();
  }

  beginSleep(t, m) {
    const b = this.schermVak(t);
    this.sleep = { t, dx: m.clientX - b.x, dy: m.clientY - b.y };
    t.el.setPointerCapture(m.pointerId);
    t.el.classList.add('sleept');
    t.el.style.zIndex = 9;
    t.s.naar(1.1);
    this.kies(t, true);
    const beweeg = e => {
      const x = e.clientX - this.ox - this.sleep.dx, y = e.clientY - this.oy - this.sleep.dy;
      t.x.zet(x);
      t.y.zet(y);
      const k = klem(Math.round(x / (this.breed + this.gatX)), 0, Math.min(this.kolommen, this.tegels.length) - 1),
        r = klem(Math.round(y / (this.hoog + this.gatY)), 0, Math.ceil(this.tegels.length / this.kolommen) - 1);
      this.verplaats(t, r * this.kolommen + k);
    };
    const klaar = () => {
      t.el.removeEventListener('pointermove', beweeg);
      t.el.removeEventListener('pointerup', klaar);
      t.el.removeEventListener('pointercancel', klaar);
      t.el.classList.remove('sleept');
      setTimeout(() => {
        this.sleep = null;
        this.doel();
        this.gewijzigd(this.tegels.map(q => q.item));
      }, 0);
    };
    t.el.addEventListener('pointermove', beweeg);
    t.el.addEventListener('pointerup', klaar);
    t.el.addEventListener('pointercancel', klaar);
  }

  verplaats(t, naar) {
    const van = this.tegels.indexOf(t);
    let laatste = this.tegels.length - 1;
    if (this.tegels[laatste].item.soort === 'plus') laatste--;
    naar = klem(naar, 0, laatste);
    if (van === naar || van < 0) return false;
    this.tegels.splice(van, 1);
    this.tegels.splice(naar, 0, t);
    this.doel();
    return true;
  }

  stap(dt, t) {
    let b = this.bewerken;
    for (const q of this.tegels) {
      for (const v of [q.x, q.y, q.s, q.f, q.o, q.kx, q.ky])
        if (v.stap(dt)) b = true;
    }
    this.tijd = t;
    return b;
  }

  // Zet alles op zijn plek; (ox, oy) is de linkerbovenhoek van het raster op het scherm
  teken(glas, ox, oy, alfa, vensterB = 1e9, vensterH = 1e9) {
    this.ox = ox;
    this.oy = oy;
    for (const t of this.tegels) {
      const x = t.x.v,
        y = t.y.v,
        a = alfa * t.o.v,
        uit = a < .004
          || ox + x > vensterB + 60
          || ox + x + this.breed < -60
          || oy + y > vensterH + 60
          || oy + y + this.hoog < -60;
      if (uit) {
        if (t.vorige !== 'uit') {
          t.el.style.visibility = 'hidden';
          t.vorige = 'uit';
        }
        continue;
      }
      const wieb = this.bewerken && !(this.sleep && this.sleep.t === t)
        ? Math.sin((this.tijd || 0) / 1000 * 13 + t.fase) * .0085 * Math.min(1, 260 / this.breed)
        : 0;
      const s = t.s.v, kx = t.kx.v, ky = t.ky.v, f = t.f.v;
      const tr = `translate3d(${x.toFixed(2)}px,${y.toFixed(2)}px,0)|perspective(1400px) rotateX(${kx.toFixed(4)}`
        + `rad) rotateY(${ky.toFixed(4)}rad) rotateZ(${wieb.toFixed(4)}rad) scale(${s.toFixed(4)})|${a.toFixed(3)}`
        + `|${f.toFixed(2)}`;
      if (tr !== t.vorige) {
        const [p, v] = tr.split('|');
        if (t.vorige === 'uit' || !t.vorige) t.el.style.visibility = '';
        t.el.style.transform = p;
        t.vlak.style.transform = v;
        t.el.style.opacity = a >= .999 ? '' : a.toFixed(3);
        const groei = this.hoog * (s - 1) / 2;
        t.naam.style.transform = `translate3d(0,${Math.max(0, groei).toFixed(2)}px,0)`;
        t.naam.style.opacity = (.62 + .38 * f).toFixed(2);
        t.vlak.style.setProperty('--gx', (50 - ky / .13 * 32).toFixed(1) + '%');
        t.vlak.style.setProperty('--gy', (22 + kx / .13 * 30).toFixed(1) + '%');
        t.vlak.style.setProperty('--ga', f.toFixed(2));
        t.vorige = tr;
      }
      const leeg = LEEG.has(t.item.soort);
      glas.vlak(ox + x, oy + y, this.breed, this.hoog, this.straal, {
        schaal: s,
        kx,
        ky,
        draai: wieb,
        alfa: a * (leeg ? .62 + .38 * f : 1),
        focus: f,
        wit: (leeg ? .015 : this.wit) + f * .085,
        waas: this.waas,
        tint: leeg ? .06 : .13,
        lx: -ky * 5,
        ly: kx * 5,
        gloed: t.kleur,
        gloedkracht: .05 + f * .40
      });
    }
  }
}
