// Startscherm op je hoofdscherm: rijen zoals op een tv, met muis, toetsenbord en controller.
import { locale } from './taal.js';
import './extra.js';
import { Veer, klem, meng, glad, el, veilig, wek } from './motor.js';
import { icoon, knopTeken, weerIcoon } from './iconen.js';
import { op, zeg } from './brug.js';
import { staat, kijk, SOORTEN, lampenAan } from './blokken.js';
import { Raster } from './tegels.js';
import { Scherm } from './basis.js';
import { verbondenGeluid, tekening, procent } from './apparaten.js';
import { macEr, macTeken, macKlaar } from './mac.js';
import { oledPaneel } from './editor.js';

const $ = s => document.querySelector(s);
const DAG = 86400;
const hdrAan = () => !!staat.hdr && Object.values(staat.hdr.schermen).some(s => s.aan);

const geleden = t => {
  if (!t) return '';
  const d = Math.floor((new Date().setHours(24, 0, 0, 0) / 1000 - t) / DAG);
  return d <= 0
    ? 'vandaag gespeeld'
    : d === 1
    ? 'gisteren gespeeld'
    : d < 7
    ? d + ' dagen geleden gespeeld'
    : d < 60
    ? Math.round(d / 7) + ' weken geleden gespeeld'
    : 'gespeeld in ' + new Date(t * 1000).toLocaleDateString(locale(), { month: 'long', year: 'numeric' });
};

class Rij {
  constructor(s, def) {
    this.s = s;
    this.id = def.id;
    this.def = def;
    this.el = el('section', 'rij');
    this.kop = el('div', 'rij-kop', veilig(def.naam));
    this.el.append(this.kop);
    this.scroll = new Veer(0, .55, .92, .04);
    this.y = 0;
    this.kolom = 0;
    this.alfa = new Veer(1, .4, 1, .003);
    this.av = '';
    const basis = {
      muisAan: () => s.muis && !s.panelen.open && !s.rust,
      gekozen: t => s.kiesTegel(this, t),
      actie: (t, bron) => s.actie(this, t, bron),
      haalWeg: t => s.weg(this, t),
      vraagBewerken: () => s.zetBewerken(true),
      gewijzigd: i => s.volgorde(this, i),
      menu: (t, m) =>
        s.tegelMenu(this.raster, t, m.clientX, m.clientY, {
          vervang: q => s.vervang(this, q),
          weg: q => s.weg(this, q)
        })
    };
    const soort = {
      apps: { vergroot: 1.12, straal: 34 },
      games: {
        vergroot: 1.12,
        straal: 24,
        gatX: 24,
        wit: .05,
        beeldVan: i => (staat.games.find(g => g.id === i.doel) || {}).poster
      },
      blokken: {
        vergroot: 1.045,
        straal: 38,
        kantel: .28,
        vast: true,
        waas: .42,
        maakBlok: i => new SOORTEN[i.blok][0]({ open: () => s.openBlok(i.blok), panelen: s.panelen })
      },
      mappen: { vergroot: 1.08, straal: 30, waas: .3, regels: true }
    }[def.id];
    if (!soort.beeldVan)
      soort.beeldVan = i => {
        if (i.soort !== 'game') return i.beeld || staat.iconen[i.doel];
        const g = staat.games.find(g => g.id === i.doel) || {};
        return def.id === 'apps' ? g.held || g.poster : g.poster || g.icoon;
      };
    this.raster = new Raster({ ...basis, ...soort });
    this.el.append(this.raster.el);
  }

  maat(C) {
    const r = this.raster, past = (doel, gat) => {
      const n = Math.max(1, Math.round((C + gat) / (doel + gat)));
      return (C - (n - 1) * gat) / n;
    };
    if (this.id === 'apps') {
      r.breed = past(292, 28);
      r.hoog = r.breed * .5625;
      this.onder = 36;
    } else if (this.id === 'games') {
      r.breed = past(190, 24);
      r.hoog = r.breed * 1.5;
      this.onder = 36;
    } else if (this.id === 'blokken') {
      r.breed = past(400, 28);
      r.hoog = 236;
      this.onder = 6;
    } else {
      r.breed = past(292, 28);
      r.hoog = 92;
      this.onder = 6;
    }
    for (const t of r.tegels) {
      t.el.style.width = r.breed + 'px';
      t.el.style.height = r.hoog + 'px';
    }
    this.C = C;
  }

  items() {
    const h = staat.inst.home, P = { id: 'plus-' + this.id, soort: 'plus' };
    if (this.id === 'apps') return [...h.apps, P];
    if (this.id === 'mappen') return [...h.mappen, P];
    if (this.id === 'blokken')
      return h.blokken.filter(b => !b.uit && SOORTEN[b.id]).map(b => ({ id: b.id, soort: 'blok', blok: b.id }));
    const g = h.games, naar = x => ({ id: 'g-' + x.id, soort: 'game', naam: x.naam, doel: x.id, icoonUrl: x.icoon });
    let l;
    if (g.auto)
      l = [...staat.games]
        .filter(x => !g.weg.includes(x.id) && (x.laatst || g.items.includes(x.id)))
        .sort((a, b) => (b.laatst || 0) - (a.laatst || 0))
        .slice(0, 17);
    else l = g.items.map(i => staat.games.find(x => x.id === i)).filter(Boolean);
    return [...l.map(naar), P];
  }

  vul(ineens) { this.raster.zet(this.items(), ineens); }

  zorgZichtbaar(t) {
    const r = this.raster,
      x = r.tegels.indexOf(t) * (r.breed + r.gatX),
      vol = r.breedte,
      max = Math.max(0, vol - this.C);
    let d = this.scroll.d;
    if (x - d < r.breed * .35) d = x - r.breed * .6;
    if (x + r.breed - d > this.C - r.breed * .35) d = x + r.breed * 1.6 - this.C;
    this.scroll.naar(klem(d, 0, max));
  }
}

class Home extends Scherm {
  constructor() {
    super('home');
    this.rijen = [];
    this.muis = true;
    this.zone = 'rijen';
    this.ri = 0;
    this.bi = 0;
    this.scroll = new Veer(0, .62, .9, .04);
    this.zicht = new Veer(0, .9, 1, .002);
    this.start = null;
    this.startV = new Veer(0, .62, .95, .001);
    this.heldV = new Veer(0, .9, 1, .002);
    this.bewV = new Veer(0, .3, 1, .004);
    this.rust = false;
    this.laatst = performance.now();
    this.bewerken = false;
    this.stand = 0;
    this.bureau = false;
    this.boven = [];
    this.invoer();
    setInterval(() => this.klok(), 1000);
    this.klok();
    setInterval(() => this.rustKijk(), 2000);
  }

  klok() {
    const n = new Date(),
      t = n.toLocaleTimeString(locale(), { hour: '2-digit', minute: '2-digit' }),
      a = staat.systeem && staat.systeem.accu,
      ac = a ? '  ·  accu ' + a.p + '%' + (a.laadt ? ', laadt op' : '') : '';
    if (this.kt === t + ac + locale()) return;
    this.kt = t + ac + locale();
    $('#klok b').textContent = t;
    $('#klok span').textContent = n.toLocaleDateString(locale(), { weekday: 'long', day: 'numeric', month: 'long' })
      + ac;
  }

  welkom() {
    this.panelen.welkom({ kleur: () => this.bewaar(), klaar: () => {
      delete staat.inst.algemeen.eerste;
      this.bewaar();
    } });
  }

  // ---- Opbouw ----
  opbouw() {
    for (const r of this.rijen) r.el.remove();
    this.rijen = staat.inst.home.rijen.filter(r => !r.uit && r.id !== '').map(d => new Rij(this, d));
    for (const r of this.rijen) $('#rijen').append(r.el);
    this.maakBoven();
    this.indeling();
    for (const r of this.rijen) r.vul(true);
    this.zicht.naar(1);
    this.entree();
    if (!this.geluisterd) {
      this.geluisterd = true;
      kijk('games', () => {
        const r = this.rij('games');
        if (r) {
          r.vul();
          this.indeling();
        }
        for (const q of this.rijen)
          if (q !== r)
            for (const t of q.raster.tegels)
              if (t.item.soort === 'game') t.vul();
      });
      kijk('iconen', () => {
        for (const r of this.rijen)
          for (const t of r.raster.tegels)
            if (t.item.soort === 'app' && !t.vlak.querySelector('.icoon') && staat.iconen[t.item.doel]) t.vul();
      });
      for (const k of ['weer', 'spelers', 'hue', 'bluetooth', 'mac', 'hdr'])
        kijk(k, () => {
          if (k === 'mac' && this.bs !== this.bovenLijst().join()) this.maakBoven(); else this.vulBoven();
        });
    }
    this.kies(this.rijen[0], 0, true);
    this.vraagIconen();
  }

  rij(id) { return this.rijen.find(r => r.id === id); }

  vraagIconen() {
    const n = [...staat.inst.home.apps, ...staat.inst.home.mappen]
      .filter(i => i.soort === 'app' && !i.beeld && !staat.iconen[i.doel])
      .map(i => i.doel);
    if (n.length) zeg('iconen', { ids: n });
  }

  indeling() {
    // Ruimte voor een gewone taakbalk eraf, en op een smal scherm smallere randen
    const [rb, rr, ro, rl] = this.rand,
      W = innerWidth - rl - rr,
      H = innerHeight - rb - ro,
      smal = W < 1500,
      m = smal ? 56 : 96,
      C = W - 2 * m,
      st = document.documentElement.style;
    let y = 0;
    this.y0 = rb + Math.round(H * .512);
    this.l = rl + m;
    document.body.classList.toggle('smal', smal);
    st.setProperty('--rb', rb + 'px');
    st.setProperty('--rl', this.l + 'px');
    st.setProperty('--rr', rr + m + 'px');
    for (const r of this.rijen) {
      r.maat(C);
      r.y = y;
      y += r.raster.hoog + r.onder + 74;
      r.raster.doel();
      r.scroll.naar(klem(r.scroll.d, 0, Math.max(0, r.raster.breedte - C)));
    }
    this.onderkant = y - 74;
    $('#held').style.top = (this.y0 - 254) + 'px';
    $('#hints').style.top = (this.y0 - 46) + 'px';
    if (this.bs !== this.bovenLijst().join()) this.maakBoven();
    this.meetBoven();
    this.naarRij(this.ri);
  }

  ververs() {
    const zelfde = this.rijen.map(r => r.id).join() === staat.inst.home.rijen.filter(r => !r.uit).map(r => r.id).join();
    if (!zelfde) {
      this.ri = 0;
      this.opbouw();
      return;
    }
    for (const r of this.rijen) r.vul();
    this.indeling();
    this.vraagIconen();
  }

  entree() {
    this.rijen.forEach((r, i) => r.raster.tegels.forEach((t, k) => {
      t.s.zet(.82);
      t.s.naar(1);
      t.y.zet(t.y.d + 70 + k * 9 + i * 30);
      t.y.naar(r.raster.plek(k)[1]);
      t.o.zet(0);
      t.o.stel(.35 + k * .03 + i * .08, 1).naar(1);
    }));
    setTimeout(() => {
      for (const r of this.rijen)
        for (const t of r.raster.tegels) t.o.stel(.4, 1);
    }, 1500);
  }

  // ---- Knoppen rechtsboven ----
  // Knoppen voor lampen, Bluetooth en helderheid staan er alleen als deze pc dat heeft
  bovenLijst() {
    return [
      'weer',
      'muziek',
      'bluetooth',
      'lampen',
      'helder',
      'hdr',
      'oled',
      'aanpassen',
      'mac',
      'bureau',
      'energie'
    ].filter(id => id === 'mac' ? !staat.opMac && macEr() : !(staat.opMac && id === 'hdr') && !this.isAuto(id === 'helder' ? 'schermen' : id));
  }

  maakBoven() {
    const h = $('#boven'), er = this.bovenLijst();
    this.bs = er.join();
    this.bi = 0;
    h.innerHTML = '';
    // Verandert een knop van breedte (andere taal, een titel, een plaatje dat laadt), dan schuift het glas mee
    this.maten?.disconnect();
    this.maten = new ResizeObserver(() => this.meetBoven());
    this.maten.observe(h);
    this.boven =
      [
        ['weer', 'Weer', () => staat.weerGeen ? this.panelen.plaats() : this.naarBlok('weer')],
        ['muziek', 'Muziek', () => this.panelen.muziek()],
        ['bluetooth', 'Bluetooth', () => this.panelen.bluetooth()],
        ['lampen', 'Lampen', () => this.panelen.lampen()],
        ['helder', 'Helderheid', () => this.panelen.helder()],
        ['hdr', 'HDR', () => this.panelen.hdr()],
        ['oled', 'DIXOLED: tegen inbranden', () => oledPaneel(this.panelen)],
        ['aanpassen', 'Aanpassen', () => this.aanpassen()],
        ['mac', 'MacBook', () => this.panelen.mac()],
        ['bureau', 'Naar je bureaublad', () => zeg('stand')],
        ['energie', 'Uitzetten', () => this.panelen.energie()]
      ]
        .filter(k => er.includes(k[0]))
        .map(([id, n, f]) => {
          const e = el('button', 'bk');
          e.title = n;
          const b = { id, naam: n, el: e, doen: f, v: new Veer(0, .35, .75, .001), x: 0, y: 0, w: 58, h: 58 };
          e.addEventListener('pointerenter', () => {
            if (this.muis) b.v.naar(1);
          });
          e.addEventListener('pointerleave', () => {
            if (this.zone !== 'boven' || this.muis) b.v.naar(0);
          });
          e.addEventListener('click', f);
          h.append(e);
          this.maten.observe(e);
          return b;
        });
    this.vulBoven();
  }

  vulBoven() {
    if (!this.boven.length) return;
    const zet = (id, k, h) => {
      const b = this.boven.find(b => b.id === id);
      if (b && b.h1 !== k + h) {
        b.h1 = k + h;
        b.el.className = 'bk ' + k;
        b.el.innerHTML = h;
      }
    };
    const w = staat.weer, s = staat.spelers[0];
    zet(
      'weer',
      'breed',
      w
        ? weerIcoon(w.nu.code, w.nu.nacht) + `<span>${Math.round(w.nu.temp)}°</span>`
        : staat.weerGeen
        ? icoon('speld') + '<span>Weer</span>'
        : icoon('zon') + '<span>–°</span>'
    );
    zet(
      'muziek',
      s && s.titel ? 'muz' : '',
      s && s.titel
        ? (s.hoes ? `<img src="${veilig(s.hoes)}" alt="">` : icoon('noot')) + `<span>${veilig(s.titel)}</span>`
        : icoon('noot')
    );
    const g = verbondenGeluid(), pr = g && procent(g.accu);
    zet(
      'bluetooth',
      g ? 'breed bt' : '',
      g ? tekening(g.soort) + (pr != null ? `<span>${pr}%</span>` : '<span>Aan</span>') : icoon('bluetooth')
    );
    zet('lampen', lampenAan() ? 'lampaan' : '', icoon('lamp'));
    zet('helder', '', icoon('zon'));
    zet('hdr', hdrAan() ? 'breed hdr aan' : 'breed hdr', '<span>HDR</span>');
    zet('oled', staat.inst.algemeen.oled ? 'lampaan' : '', icoon('maan'));
    zet('aanpassen', '', icoon('regel'));
    zet('mac', macKlaar() ? 'mac er' : 'mac', macTeken());
    zet('bureau', 'breed bureau', icoon('venster') + '<span>Bureaublad</span>');
    zet('energie', '', icoon('uit'));
    this.meetBoven();
  }

  meetBoven() {
    const h = $('#boven');
    for (const b of this.boven) {
      b.x = h.offsetLeft + b.el.offsetLeft;
      b.y = h.offsetTop + b.el.offsetTop;
      b.w = b.el.offsetWidth;
      b.h = b.el.offsetHeight;
    }
    wek();
  }

  // ---- Kiezen en bewegen ----
  naarRij(i) {
    if (!this.rijen.length) return;
    this.ri = klem(i, 0, this.rijen.length - 1);
    const max = Math.max(0, this.y0 + this.onderkant - (innerHeight - Math.max(118, this.rand[2] + 50)));
    this.scroll.naar(klem(this.rijen[this.ri].y, 0, max));
  }

  kies(rij, k, stil) {
    const r = rij.raster;
    if (!r.tegels.length) return;
    k = klem(k, 0, r.tegels.length - 1);
    rij.kolom = k;
    r.kies(r.tegels[k], true);
    this.kiesTegel(rij, r.tegels[k], true);
    if (!stil || !this.muis) rij.zorgZichtbaar(r.tegels[k]);
  }

  kiesTegel(rij, t, zonder) {
    for (const o of this.rijen)
      if (o !== rij && o.raster.focus) {
        const f = o.raster.focus;
        o.raster.focus = null;
        f.kantel(0, 0);
        o.raster.doel();
      }
    for (const b of this.boven)
      if (this.zone === 'boven') b.v.naar(0);
    this.zone = 'rijen';
    this.actief = { rij, t };
    rij.kolom = rij.raster.tegels.indexOf(t);
    if (!zonder) this.focusRij = this.rijen.indexOf(rij);
    clearTimeout(this.ht);
    this.ht = setTimeout(() => this.held(rij, t), this.muis ? 90 : 40);
  }

  held(rij, t) {
    const i = t.item;
    let h, p = '';
    const g = i.soort === 'game' ? staat.games.find(g => g.id === i.doel) : null;
    if (g) {
      h = g.logo ? `<img src="${veilig(g.logo)}" alt="${veilig(g.naam)}">` : `<h1>${veilig(g.naam)}</h1>`;
      p = [g.uren ? g.uren + ' uur' : '', geleden(g.laatst)].filter(Boolean).join('  ·  ');
    } else if (i.soort === 'plus' || i.soort === 'leeg') {
      h = '<h1>Toevoegen</h1>';
      p = 'Kies zelf wat hier komt te staan';
    } else if (i.soort === 'blok') {
      h = `<h1>${SOORTEN[i.blok][1]}</h1>`;
    } else {
      h = i.logo ? `<img class="merk" src="${veilig(i.logo)}" alt="${veilig(i.naam)}">` : `<h1>${veilig(i.naam)}</h1>`;
      p = i.soort === 'map' ? i.doel : i.soort === 'site' ? i.doel.replace(/^https?:\/\/(www\.)?/, '') : '';
    }
    const s = h + p;
    if (this.hs === s) return;
    this.hs = s;
    const v = $('#held'), oud = [...v.children], n = el('div', 'held-laag in', h + (p ? `<p>${veilig(p)}</p>` : ''));
    v.append(n);
    n.offsetWidth;
    n.classList.remove('in');
    for (const o of oud) {
      o.classList.add('uit');
      setTimeout(() => o.remove(), 380);
    }
    // groot gamebeeld op de achtergrond
    clearTimeout(this.gt);
    const url = g && g.held || null;
    if (url !== this.heldUrl) {
      this.heldV.naar(0);
      this.heldUrl = url;
      if (url)
        this.gt = setTimeout(() => {
          const b = new Image();
          b.crossOrigin = 'anonymous';
          b.onload = async () => {
            try { await b.decode(); } catch { }
            if (this.heldUrl !== url) return;
            const w = Math.max(0, 240 - (performance.now() - t0));
            setTimeout(() => {
              if (this.heldUrl !== url) return;
              this.glas.held(b);
              this.heldV.zet(Math.min(this.heldV.v, .02)).naar(1);
            }, w);
          };
          const t0 = performance.now();
          b.src = url;
        }, 260);
    }
  }

  naarBlok(id) {
    const r = this.rij('blokken');
    if (!r) return;
    const i = r.raster.tegels.findIndex(t => t.item.blok === id);
    this.naarRij(this.rijen.indexOf(r));
    this.kies(r, Math.max(0, i));
  }

  richting(k) {
    if (this.zone === 'boven') {
      if (k === 'links' || k === 'rechts') {
        this.bi = klem(this.bi + (k === 'links' ? -1 : 1), 0, this.boven.length - 1);
        this.boven.forEach((b, i) => b.v.naar(i === this.bi ? 1 : 0));
      }
      if (k === 'omlaag') {
        this.boven.forEach(b => b.v.naar(0));
        this.kies(this.rijen[this.ri], this.rijen[this.ri].kolom);
      }
      return;
    }
    const rij = this.rijen[this.ri], r = rij.raster;
    const pak = r.pak;
    if (k === 'links' || k === 'rechts') {
      const d = k === 'links' ? -1 : 1;
      if (pak) {
        if (r.verplaats(pak, r.tegels.indexOf(pak) + d)) {
          rij.kolom = r.tegels.indexOf(pak);
          rij.zorgZichtbaar(pak);
        }
        return;
      }
      const n = rij.kolom + d;
      if (n < 0 || n >= r.tegels.length) {
        const t = r.focus;
        if (t) {
          t.x.s += d * 520;
          wek();
        }
        return;
      }
      this.kies(rij, n);
      return;
    }
    if (pak) return;
    if (k === 'omhoog' && this.ri === 0) {
      if (this.bewerken) return;
      this.zone = 'boven';
      if (r.focus) {
        r.focus = null;
        r.doel();
      }
      const x = 1e9;
      this.bi = this.bi || Math.min(2, this.boven.length - 1);
      this.boven.forEach((b, i) => b.v.naar(i === this.bi ? 1 : 0));
      return;
    }
    const n = this.ri + (k === 'omhoog' ? -1 : 1);
    if (n < 0 || n >= this.rijen.length) return;
    const midden = rij.kolom * (r.breed + r.gatX) + r.breed / 2 - rij.scroll.d, q = this.rijen[n];
    this.naarRij(n);
    this.kies(q, Math.round((midden + q.scroll.d - q.raster.breed / 2) / (q.raster.breed + q.raster.gatX)));
  }

  // ---- Doen ----
  actie(rij, t, bron) {
    const i = t.item;
    if (this.bewerken && !['plus', 'leeg'].includes(i.soort)) {
      if (bron === 'muis') {
        if (i.soort !== 'blok') this.tegelMenuBewerk(rij, t);
      } else {
        const r = rij.raster;
        r.pak = r.pak === t ? null : t;
        r.doel();
        if (!r.pak) this.volgorde(rij, r.tegels.map(q => q.item));
      }
      return;
    }
    if (i.soort === 'plus' || i.soort === 'leeg') return this.vervang(rij, t);
    if (i.soort === 'blok') return this.openBlok(i.blok);
    this.lanceer(rij, t);
    this.openen(i);
  }

  tegelMenuBewerk(rij, t) {
    const v = rij.raster.schermVak(t);
    this.tegelMenu(rij.raster, t, v.x + v.w / 2, v.y + v.h / 2, {
      vervang: q => this.vervang(rij, q),
      weg: q => this.weg(rij, q)
    });
  }

  openBlok(b) {
    if (b === 'muziek')
      this.panelen.muziek();
    else if (b === 'lampen')
      this.panelen.lampen();
    else if (b === 'schermen')
      this.panelen.helder();
    else if (b === 'bluetooth') this.panelen.bluetooth(); else if (b === 'weer'
      && staat.weerGeen) this.panelen.plaats();
  }

  aanpassen() {
    this.panelen.aanpassen({
      scherm: 'home',
      bewerk: () => this.zetBewerken(true),
      ververs: () => {
        this.pasToe();
        this.ververs();
      },
      lijsten: () => [
        { naam: 'Rijen', items: staat.inst.home.rijen, titel: r => r.naam },
        { naam: 'Blokken in de rij Bediening', items: staat.inst.home.blokken, titel: b => SOORTEN[b.id][1] }
      ]
    });
  }

  algemeenMenu() {
    return [
      { naam: 'Naar je bureaublad', icoon: 'venster', op: () => zeg('stand') },
      { naam: 'Aanpassen', icoon: 'regel', op: () => this.aanpassen() },
      { naam: 'Tegels verplaatsen', icoon: 'greep', op: () => this.zetBewerken(true) },
      { naam: 'Helderheid', icoon: 'zon', op: () => this.panelen.helder() },
      { naam: 'Lampen', icoon: 'lamp', op: () => this.panelen.lampen() },
      { naam: 'Bluetooth', icoon: 'bluetooth', op: () => this.panelen.bluetooth() },
      ...(macEr() ? [{ naam: 'MacBook', icoon: 'laptop', op: () => this.panelen.mac() }] : []),
      { naam: 'Uitzetten', icoon: 'uit', op: () => this.panelen.energie() }
    ];
  }

  vervang(rij, t) {
    const h = staat.inst.home, nieuw = !t || t.item.soort === 'plus';
    this.panelen.kiezer({
      eerst: rij.id === 'games' ? 'game' : rij.id === 'mappen' ? 'map' : 'app',
      titel: nieuw ? 'Wat wil je toevoegen?' : 'Wat komt hier in de plaats?',
      klaar: it => {
        if (rij.id === 'games') {
          const g = h.games;
          if (it.soort !== 'game') {
            h.apps.push(it);
          } else {
            g.weg = g.weg.filter(x => x !== it.doel);
            if (g.auto) {
              if (!g.items.includes(it.doel)) g.items.push(it.doel);
            } else if (!g.items.includes(it.doel)) {
              const p = nieuw ? g.items.length : g.items.indexOf(t.item.doel);
              g.items.splice(p, nieuw ? 0 : 1, it.doel);
            }
          }
        }
        else {
          if (it.soort === 'game') {
            it.beeld = undefined;
          }
          const l = h[rij.id];
          if (nieuw) l.push(it); else l.splice(l.findIndex(x => x.id === t.item.id), 1, it);
        }
        this.bewaar();
        this.ververs();
        const k = rij.raster.tegels.findIndex(q => q.item.id === it.id
          || (it.soort === 'game' && q.item.doel === it.doel));
        if (k >= 0) this.kies(rij, k);
      }
    });
  }

  weg(rij, t) {
    const h = staat.inst.home;
    if (rij.id === 'games') {
      h.games.items = h.games.items.filter(x => x !== t.item.doel);
      if (h.games.auto && !h.games.weg.includes(t.item.doel)) h.games.weg.push(t.item.doel);
    } else h[rij.id] = h[rij.id].filter(x => x.id !== t.item.id);
    this.bewaar();
    this.ververs();
  }

  volgorde(rij, items) {
    const h = staat.inst.home, l = items.filter(i => i.soort !== 'plus');
    if (rij.id === 'games') {
      h.games.auto = false;
      h.games.items = l.map(i => i.doel);
    } else if (rij.id === 'blokken') {
      const uit = h.blokken.filter(b => b.uit);
      h.blokken = [...l.map(i => h.blokken.find(b => b.id === i.id)), ...uit];
    } else h[rij.id] = l;
    this.bewaar();
  }

  zetBewerken(b) {
    this.bewerken = b;
    this.bewV.naar(b ? 1 : 0);
    document.body.classList.toggle('bewerkt', b);
    for (const r of this.rijen) r.raster.zetBewerken(b);
    this.hint();
    if (!b) this.bewaar();
  }

  lanceer(rij, t) {
    const v = rij.raster.schermVak(t), img = t.vlak.querySelector('.icoon:not(.mini),.poster');
    this.start = { v, r: rij.raster.straal, kleur: t.kleur };
    if (img) {
      const c = img.cloneNode();
      c.className = '';
      const b = img.getBoundingClientRect();
      c.style.cssText = `position:fixed;left:${b.left}px;top:${b.top}px;width:${b.width}px;height:${b.height}px;`
        + `object-fit:contain;border-radius:${img.classList.contains('poster') ? 24 : 0}px;`
        + `pointer-events:none;z-index:15;filter:drop-shadow(0 20px 50px rgba(0,0,0,.45))`;
      document.body.append(c);
      this.losBeeld = c;
      const s = 190 / b.height,
        dx = innerWidth / 2 - b.left - b.width / 2,
        dy = innerHeight * .47 - b.top - b.height / 2;
      const a = c.animate([
        { transform: 'none', opacity: 1 },
        { transform: `translate(${dx}px,${dy}px) scale(${s})`, opacity: 1, offset: .5, easing: 'linear' },
        { transform: `translate(${dx}px,${dy}px) scale(${s * 1.03})`, opacity: 1, offset: .84 },
        { transform: `translate(${dx}px,${dy}px) scale(${s * 1.16})`, opacity: 0 }
      ], { duration: 1700, easing: 'cubic-bezier(.22,1,.36,1)' });
      a.onfinish = () => c.remove();
    }
    this.startV.zet(0).naar(1);
    clearTimeout(this.st);
    this.st = setTimeout(() => this.startV.naar(0), 1650);
  }

  // ---- Big Picture of bureaublad ----
  // Gaat er een venster open, of kies je voor je bureaublad, dan vervaagt alles hier en haalt het programma dit scherm
  // weg. Bij terugkomst begint het fris.
  zetStand(bureau) {
    if (this.bureau === bureau) return;
    this.bureau = bureau;
    if (bureau) {
      document.body.classList.add('naarbureau');
      return;
    }
    this.panelen.sluitAlles();
    if (this.bewerken) this.zetBewerken(false);
    clearTimeout(this.st);
    this.startV.zet(0);
    if (this.losBeeld) {
      this.losBeeld.remove();
      this.losBeeld = null;
    }
    this.rust = false;
    this.laatst = performance.now();
    this.zicht.zet(0).stel(.5, 1).naar(1);
    this.entree();
    document.body.classList.remove('naarbureau');
  }

  // ---- Tekenen ----
  stap(dt, t) {
    let b = false;
    for (const v of [this.scroll, this.zicht, this.startV, this.heldV, this.bewV])
      if (v.stap(dt)) b = true;
    if (this.heldV.v !== this.glas.heldA) {
      this.glas.heldA = this.heldV.v * this.zicht.v * (1 - this.panelen.v.v);
      this.glas.vers = true;
    }
    for (const r of this.rijen) {
      if (r.scroll.stap(dt)) b = true;
      if (r.raster.stap(dt, t)) b = true;
    }
    for (const k of this.boven)
      if (k.v.stap(dt)) b = true;
    return b;
  }

  teken(g) {
    const W = innerWidth,
      H = innerHeight,
      p = klem(this.panelen.v.v, 0, 1),
      s = klem(this.startV.v, 0, 1),
      z = klem(this.zicht.v, 0, 1),
      uit = z * (1 - glad(0, .7, p)) * (1 - glad(0, .45, s));
    g.waas = Math.max(p * .97, 0);
    g.dim = p;
    g.vignet = z * (1 - p);
    const w = $('#wereld'), o = uit.toFixed(3);
    if (this.wo !== o) {
      this.wo = o;
      w.style.visibility = uit < .004 ? 'hidden' : '';
      for (const q of ['#klok', '#boven', '#held', '#hints']) $(q).style.opacity = o === '1.000' ? '' : o;
    }
    if (uit > .003) {
      const zak = (1 - z) * 46 + p * 24;
      for (const r of this.rijen) {
        const y = this.y0 + r.y - this.scroll.v + zak,
          x = this.l - r.scroll.v,
          boven = this.y0 - y,
          a = uit * (1 - glad(70, 210, boven)) * (1 - glad(H - 60, H + 40, y) * .999),
          ver = this.bewerken ? 1 : 1 - .30 * glad(120, 420, y - this.y0);
        const tr = `translate3d(0,${y.toFixed(2)}px,0)`;
        if (r.tr !== tr) {
          r.tr = tr;
          r.el.style.transform = tr;
        }
        const tx = `translate3d(${x.toFixed(2)}px,0,0)`;
        if (r.tx !== tx) {
          r.tx = tx;
          r.raster.el.style.transform = tx;
          r.kop.style.transform = `translate3d(${this.l}px,0,0)`;
        }
        const ko = (a * ver).toFixed(2);
        if (r.ko !== ko) {
          r.ko = ko;
          r.kop.style.opacity = ko;
          r.el.style.pointerEvents = a < .3 ? 'none' : '';
        }
        r.raster.teken(g, x, y, a * ver, W, H);
      }
      const bz = 1 - klem(this.bewV.v, 0, 1), bo = bz.toFixed(2);
      if (this.bo !== bo) {
        this.bo = bo;
        const e = $('#boven');
        e.style.setProperty('--z', bo);
        e.style.pointerEvents = bz < .5 ? 'none' : '';
      }
      if (bz > .004)
        for (const b of this.boven) {
          const f = b.v.v;
          g.vlak(b.x, b.y, b.w, b.h, 29, {
            schaal: 1 + f * .09,
            focus: f,
            alfa: uit * bz,
            wit: .06 + f * .16,
            waas: .3,
            tint: .16
          });
          const q = `scale(${(1 + f * .09).toFixed(3)})`;
          if (b.tr !== q) {
            b.tr = q;
            b.el.style.transform = q;
          }
        }
    }
    if (s > .003 && this.start) {
      const v = this.start.v,
        e = glad(0, 1, s),
        x = meng(v.x, -60, e),
        y = meng(v.y, -60, e),
        bw = meng(v.w, W + 120, e),
        bh = meng(v.h, H + 120, e);
      g.vlak(x, y, bw, bh, meng(this.start.r, 60, e), {
        waas: .4 + .6 * e,
        wit: .06,
        alfa: glad(0, .12, s),
        focus: .4 * (1 - e),
        gloed: this.start.kleur,
        gloedkracht: .5
      });
    }
  }

  // ---- Invoer ----
  hint() {
    const h = $('#hints'), k = this.soortKnop || 'ps', b = (t, n) => `<span>${knopTeken(t, k)}${n}</span>`;
    h.innerHTML = this.bewerken
      ? b('ok', 'Oppakken of neerzetten') + b('x', 'Weghalen') + b('terug', 'Klaar')
      : b('ok', 'Openen') + b('y', 'Opties');
  }

  zetMuis(m) {
    if (this.muis === m) return;
    this.muis = m;
    document.body.classList.toggle('knoppen', !m);
    if (m) {
      this.panelen.wisDoel();
      this.boven.forEach(b => b.v.naar(0));
    } else {
      this.hint();
      if (this.panelen.open)
        this.panelen.eerste();
      else if (!this.rijen.some(r => r.raster.focus)) this.kies(this.rijen[this.ri], this.rijen[this.ri].kolom);
    }
  }

  wakker() {
    this.laatst = performance.now();
    if (this.rust) {
      this.rust = false;
      this.zicht.stel(.55, 1).naar(1);
      this.entree();
      return true;
    }
    return false;
  }

  rustKijk() {
    const v = staat.inst && staat.inst.algemeen.vervaag;
    if (!v || this.rust || this.bureau || this.bewerken || this.panelen.open) return;
    if (performance.now() - this.laatst > v * 1000) {
      this.rust = true;
      this.zicht.stel(1.8, 1).naar(0);
    }
  }

  toets(k, bron = 'toets', soort) {
    if (soort && soort !== this.soortKnop) {
      this.soortKnop = soort;
      this.hint();
    }
    const nu = performance.now();
    if (bron !== 'controller'
      && this.laatsteKnop === k
      && nu - this.laatsteTijd < 110
      && this.laatsteBron === 'controller')
      return;
    this.laatsteKnop = k;
    this.laatsteTijd = nu;
    this.laatsteBron = bron;
    const was = this.wakker();
    this.zetMuis(false);
    if (was || k === 'thuis') {
      if (k === 'thuis') {
        this.panelen.sluitAlles();
        if (this.bewerken) this.zetBewerken(false);
        this.naarRij(0);
        this.kies(this.rijen[0], 0);
      }
      return;
    }
    if (this.panelen.open) {
      this.panelen.knop(k);
      return;
    }
    if (['links', 'rechts', 'omhoog', 'omlaag'].includes(k)) {
      this.richting(k);
      return;
    }
    const a = this.actief, rij = this.rijen[this.ri];
    if (k === 'ok') {
      if (this.zone === 'boven')
        this.boven[this.bi].doen();
      else if (rij.raster.focus) this.druk(rij, rij.raster.focus);
    } else if (k === 'terug') {
      if (this.bewerken) {
        rij.raster.pak = null;
        this.zetBewerken(false);
      } else if (this.ri > 0) {
        this.naarRij(0);
        this.kies(this.rijen[0], this.rijen[0].kolom);
      }
    } else if (k === 'y' && this.zone === 'rijen' && rij.raster.focus) {
      const t = rij.raster.focus, v = rij.raster.schermVak(t);
      if (this.bewerken) return;
      this.tegelMenu(rij.raster, t, v.x + v.w * .8, v.y + v.h * .3, {
        vervang: q => this.vervang(rij, q),
        weg: q => this.weg(rij, q)
      });
    } else if (k === 'x'
      && this.bewerken
      && rij.raster.focus
      && !rij.raster.vast
      && rij.raster.focus.item.soort !== 'plus') {
        const i = rij.kolom;
        this.weg(rij, rij.raster.focus);
        this.kies(rij, i);
      } else if (k === 'menu')
        this.aanpassen();
      else if (k === 'l1' || k === 'r1') {
        const n = klem(this.ri + (k === 'l1' ? -1 : 1), 0, this.rijen.length - 1);
        if (n !== this.ri) {
          this.naarRij(n);
          this.kies(this.rijen[n], this.rijen[n].kolom);
        }
      }
  }

  druk(rij, t) {
    t.s.v *= .95;
    t.s.s = -1.2;
    wek();
    this.actie(rij, t, 'knop');
  }

  invoer() {
    let mx = -1, my = -1, wiel = 0, wt = 0;
    addEventListener('pointermove', e => {
      if (e.clientX === mx && e.clientY === my) return;
      const eerste = mx < 0;
      mx = e.clientX;
      my = e.clientY;
      if (eerste || (this.laatsteBron === 'controller' && performance.now() - this.laatsteTijd < 180)) return;
      this.wakker();
      this.zetMuis(true);
    });
    addEventListener('pointerdown', e => {
      this.wakker();
      this.zetMuis(true);
    });
    $('#wereld').addEventListener('contextmenu', e => {
      if (e.defaultPrevented && e.target.closest('.tegel')) return;
      this.panelen.menu(e.clientX, e.clientY, this.algemeenMenu());
    });
    addEventListener('wheel', e => {
      if (this.panelen.open || !this.rijen.length) return;
      this.wakker();
      const nu = performance.now();
      if (e.shiftKey || Math.abs(e.deltaX) > Math.abs(e.deltaY)) {
        const r =
          this.rijen.find(r => my > this.y0 + r.y - this.scroll.v && my < this.y0 + r.y - this.scroll.v + r.raster.hoog)
            || this.rijen[this.ri];
        r.scroll.naar(klem(r.scroll.d + (e.deltaX || e.deltaY) * 1.6, 0, Math.max(0, r.raster.breedte - r.C)));
        return;
      }
      if (nu - wt > 260) wiel = 0;
      wt = nu;
      wiel += e.deltaY;
      if (Math.abs(wiel) < 60 || nu - (this.wl || 0) < 170) return;
      this.wl = nu;
      this.naarRij(this.ri + Math.sign(wiel));
      wiel = 0;
    }, { passive: true });
    const T = {
      ArrowLeft: 'links',
      ArrowRight: 'rechts',
      ArrowUp: 'omhoog',
      ArrowDown: 'omlaag',
      Enter: 'ok',
      ' ': 'ok',
      Escape: 'terug',
      Backspace: 'terug',
      ContextMenu: 'y',
      Home: 'thuis'
    };
    addEventListener('keydown', e => {
      const inv = e.target.tagName === 'INPUT';
      if (inv && e.key !== 'Escape' && !(e.key === 'ArrowDown' || e.key === 'ArrowUp')) return;
      const k = T[e.key];
      if (!k) return;
      e.preventDefault();
      if (inv) e.target.blur();
      this.toets(k);
    });
    op('knop', m => this.toets(m.k, 'controller', m.soort));
    op('stick', m => {
      const t = this.rijen[this.ri] && this.rijen[this.ri].raster.focus;
      if (t && !this.muis) t.kantel(m.x, m.y);
    });
    op('wek', () => this.wakker());
    op('stand', m => this.zetStand(!!m.bureau));
    op('zicht', m => {
      if (m.aan) this.laatst = performance.now();
    });
    $('#klaar button').addEventListener('click', () => this.zetBewerken(false));
  }
}

const h = window.home = new Home();
h.begin();
