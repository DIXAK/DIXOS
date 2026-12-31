// Dashboard op je tweede scherm, staand of liggend: zelfde glas, zelfde onderdelen, alles zelf in te delen.
import { locale } from './taal.js';
import { Veer, klem, glad, el, wek } from './motor.js';
import { icoon } from './iconen.js';
import { op, zeg } from './brug.js';
import { staat, kijk, Weer, Systeem, Schijven, Muziek, Schermen, Lampen, knop } from './blokken.js';
import { Raster } from './tegels.js';
import { Scherm, leeg } from './basis.js';
import { meldKort } from './panelen.js';
import { Apparaat, apparaten } from './apparaten.js';
import { Snel } from './extra.js';
import { gereedschap, Timer, Notitie, Kalender } from './editor.js';

const $ = s => document.querySelector(s);

const NAMEN = {
  weer: 'Weer',
  apps: "Programma's",
  mappen: 'Snelkoppelingen',
  bluetooth: 'Bluetooth',
  bediening: 'Helderheid en lampen',
  systeem: 'Systeem',
  schijven: 'Schijven',
  muziek: 'Muziek',
  snel: 'Geluid en delen',
  kalender: 'Kalender',
  timer: 'Timer',
  notitie: 'Notitie'
};

const HOOG = {
  bluetooth: 84,
  weer: 236,
  bediening: 196,
  systeem: 232,
  schijven: 134,
  muziek: 168,
  mappen: 66,
  snel: 92,
  kalender: 300,
  timer: 150,
  notitie: 170
};

const WIDGET = { weer: Weer, systeem: Systeem, schijven: Schijven, kalender: Kalender, timer: Timer, notitie: Notitie };
// Zoveel lager mag een blok worden als het krap wordt, bijvoorbeeld met twee muziekspelers
const KRIMP = { weer: 20, bediening: 10, systeem: 20, schijven: 12, muziek: 24, apps: 32 };
const RAND = 56, KOP = 246;

// Blokken op volgorde over de kolommen verdelen, zo dat ze ongeveer even vol zijn. Boven de eerste staat de klok, dus
// daar is minder plek.
function verdeel(h, k, ruimte) {
  let beste = [h.length], laagst = 1e9;
  const vol = (a, b, r) => {
    let s = 0;
    for (let i = a; i < b; i++) s += h[i] + 17;
    return Math.max(0, s - 17) / r;
  };
  const zoek = (van, c, snee, ergst) => {
    if (ergst >= laagst) return;
    const r = ruimte[Math.min(c, 1)];
    if (c === k - 1) {
      const e = Math.max(ergst, vol(van, h.length, r));
      if (e < laagst) {
        laagst = e;
        beste = [...snee, h.length];
      }
      return;
    }
    for (let t = van + 1; t <= h.length; t++) zoek(t, c + 1, [...snee, t], Math.max(ergst, vol(van, t, r)));
  };
  zoek(0, 0, [], 0);
  return beste;
}

class Dash extends Scherm {
  constructor() {
    super('philips');
    this.blokken = [];
    this.zicht = new Veer(0, .9, 1, .002);
    this.bewerken = false;
    document.body.insertAdjacentHTML('afterbegin', '');
    setInterval(() => this.klok(), 1000);
    this.klok();
    gereedschap(this);
    this.klaarBalk();
    $('#klaar button.hoofd').addEventListener('click', () => this.zetBewerken(false));
    addEventListener('keydown', e => {
      if (e.key === 'Escape') {
        if (this.panelen.open) this.panelen.sluit(); else if (this.bewerken) this.zetBewerken(false);
      }
    });
    $('#wereld').addEventListener('contextmenu', e => {
      if (e.target.closest('.tegel')) return;
      this.panelen.menu(e.clientX, e.clientY, this.algemeenMenu());
    });
    addEventListener('pointermove', () => { this.muisWeg = performance.now() + 6000; });
    document.documentElement.addEventListener('pointerleave', () => {
      for (const b of this.blokken)
        if (b.raster && b.raster.focus) {
          const f = b.raster.focus;
          b.raster.focus = null;
          f.kantel(0, 0);
          b.raster.doel();
        }
    });
  }

  klok() {
    const n = new Date(),
      t = n.toLocaleTimeString(locale(), { hour: '2-digit', minute: '2-digit' }),
      a = staat.systeem ? staat.systeem.aan : 0;
    const m = Math.floor(a / 60),
      ac = staat.systeem && staat.systeem.accu,
      aan = (ac
        ? 'accu ' + ac.p + '%' + (ac.laadt ? ', laadt op' : '') + '  ·  '
        : '') + (a
          ? 'aan sinds ' + (m < 60
            ? m + ' min'
            : m < 1440
            ? Math.floor(m / 60) + ' u ' + (m % 60) + ' min'
            : Math.floor(m / 1440) + ' d ' + Math.floor(m % 1440 / 60) + ' u')
          : '');
    const s = t + aan;
    if (this.kt === s) return;
    this.kt = s;
    const d = new Date(Date.UTC(n.getFullYear(), n.getMonth(), n.getDate())), dag = d.getUTCDay() || 7;
    d.setUTCDate(d.getUTCDate() + 4 - dag);
    const week = Math.ceil(((d - Date.UTC(d.getUTCFullYear(), 0, 1)) / 86400000 + 1) / 7);
    $('#p-klok').textContent = t;
    $('#p-datum b').textContent = n.toLocaleDateString(locale(), { weekday: 'long', day: 'numeric', month: 'long' });
    $('#p-datum span').textContent = 'week ' + week + (aan ? '  ·  ' + aan : '');
  }

  algemeenMenu() {
    return [
      { naam: 'Aanpassen', icoon: 'regel', op: () => this.aanpassen() },
      { naam: 'Tegels verplaatsen', icoon: 'greep', op: () => this.zetBewerken(true) },
      ...[
        ['schermen', { naam: 'Helderheid', icoon: 'zon', op: () => this.panelen.helder() }],
        ['lampen', { naam: 'Lampen', icoon: 'lamp', op: () => this.panelen.lampen() }],
        ['bluetooth', { naam: 'Bluetooth', icoon: 'bluetooth', op: () => this.panelen.bluetooth() }]
      ]
        .filter(k => !this.isAuto(k[0]))
        .map(k => k[1])
    ];
  }

  aanpassen() {
    this.panelen.aanpassen({
      scherm: 'philips',
      bewerk: () => this.zetBewerken(true),
      ververs: () => {
        this.pasToe();
        this.ververs();
      },
      lijsten: () => [{ naam: 'Blokken op dit scherm', items: staat.inst.philips.blokken, titel: b => NAMEN[b.id] }]
    });
  }

  raster(id) {
    const lijst = () => staat.inst.philips[id], apps = id === 'apps';
    const zoek = t => lijst().findIndex(x => x.id === t.item.id);
    const vervang = t => this.panelen.kiezer({ eerst: apps ? 'app' : 'map', klaar: it => {
      const l = lijst(), i = t.item.soort === 'plus' ? -1 : zoek(t);
      if (i < 0) l.push(it); else l.splice(i, 1, it);
      this.bewaar();
      this.ververs();
    } });
    const weg = t => {
      const l = lijst(), i = zoek(t);
      if (i >= 0) l.splice(i, 1, leeg());
      while (l.length > (apps ? 3 : 5) && l.slice(-(apps ? 3 : 5)).every(x => x.soort === 'leeg'))
        l.splice(-(apps ? 3 : 5));
      this.bewaar();
      this.ververs();
    };
    const r = new Raster({
      klasse: id,
      kolommen: apps ? 3 : 5,
      gatX: apps ? 22 : 14,
      gatY: apps ? 22 : 14,
      breed: apps ? (this.kolom()[1] - 44) / 3 : (this.kolom()[1] - 56) / 5,
      hoog: apps ? 168 : 66,
      straal: apps ? 36 : 33,
      naamBinnen: apps,
      regels: !apps,
      vergroot: 1.045,
      kantel: .7,
      waas: .34,
      muisAan: () => !this.panelen.open,
      beeldVan: i => {
        if (i.soort !== 'game') return i.beeld || staat.iconen[i.doel];
        const g = staat.games.find(g => g.id === i.doel) || {};
        return apps ? g.held || g.poster : g.poster || g.icoon;
      },
      vraagBewerken: () => this.zetBewerken(true),
      haalWeg: weg,
      gewijzigd: items => {
        staat.inst.philips[id] = items.filter(i => i.soort !== 'plus');
        this.bewaar();
      },
      actie: t => {
        const i = t.item;
        if (i.soort === 'leeg' || i.soort === 'plus') return vervang(t);
        if (this.bewerken) {
          const v = r.schermVak(t);
          return this.tegelMenu(r, t, v.x + v.w / 2, v.y + v.h / 2, { vervang, weg });
        }
        t.s.v *= .95;
        wek();
        this.openen(i);
      },
      menu: (t, m) => this.tegelMenu(r, t, m.clientX, m.clientY, { vervang, weg })
    });
    return r;
  }

  // Wat er nu te zien hoort te zijn. Helderheid en lampen staan samen; heeft deze pc er maar een van, dan krijgt die de
  // hele breedte
  lijst() {
    return staat.inst.philips.blokken.filter(d => !d.uit
      && NAMEN[d.id]
      && (d.id !== 'bediening' || this.regelaars().length));
  }

  regelaars() { return ['schermen', 'lampen'].filter(id => !this.isAuto(id)); }
  sleutel() { return this.lijst().map(d => d.id).join() + '|' + this.regelaars().join(); }

  opbouw() {
    this.gebouwd = this.sleutel();
    for (const b of this.blokken) {
      b.el.remove();
      for (const k of b.kaarten) k.blok.sluit();
    }
    this.blokken = [];
    for (const d of this.lijst()) {
      const b = { id: d.id, y: new Veer(0, .55, .86, .04), kaarten: [], el: el('section', 'pblok'), raster: null };
      if (d.id === 'apps' || d.id === 'mappen') {
        b.raster = this.raster(d.id);
        b.el.append(b.raster.el);
      }
      else if (d.id === 'bediening') {
        const r = this.regelaars();
        r.forEach((q, i) =>
          b.kaarten.push({
            blok: q === 'schermen'
              ? new Schermen({ vorm: 'smal' })
              : new Lampen({ vorm: 'smal', open: () => this.panelen.lampen() }),
            x: i / r.length,
            w: 1 / r.length
          }));
      }
      else if (d.id === 'bluetooth')
        for (let i = 0; i < 3; i++)
          b.kaarten.push({ blok: new Apparaat({ nummer: i, panelen: this.panelen }), x: i / 3, w: 1 / 3 });
      else if (d.id === 'muziek')
        b.kaarten.push({
          blok: new Muziek({ vorm: 'breed', nummer: 0 }),
          x: 0,
          w: 1,
          speler: 0
        }, { blok: new Muziek({ vorm: 'breed', nummer: 1 }), x: 0, w: 1, speler: 1 });
      else if (d.id === 'snel')
        b.kaarten.push({ blok: new Snel({ panelen: this.panelen }), x: 0, w: 1 });
      else b.kaarten.push({ blok: new WIDGET[d.id]({ vorm: 'breed', panelen: this.panelen }), x: 0, w: 1 });
      for (const k of b.kaarten) b.el.append(k.blok.el);
      if (!b.raster) {
        const g = el('div', 'greep', `<b>${NAMEN[d.id]}</b>`);
        const schuif = r => () => {
          const l = staat.inst.philips.blokken, i = l.indexOf(d), z = l.filter(q => !q.uit), j = z.indexOf(d) + r;
          if (j < 0 || j >= z.length) return;
          const n = l.indexOf(z[j]);
          l.splice(i, 1);
          l.splice(n, 0, d);
          this.bewaar();
          this.ververs();
        };
        const maat = r => () => {
          const was = d.maat || 1, wordt = klem(Math.round((was + r) * 100) / 100, .85, 1.5);
          this.alsHetPast(() => d.maat = wordt, () => d.maat = was);
        };
        this.sleepbaar(g, b, d);
        g.append(
          knop('min', 'Kleiner', maat(-.1)),
          knop('plus', 'Groter', maat(.1)),
          knop('op', 'Omhoog', schuif(-1)),
          knop('neer', 'Omlaag', schuif(1)),
          knop('oogdicht', 'Verbergen', () => {
            d.uit = true;
            this.bewaar();
            this.ververs();
          })
        );
        b.el.append(g);
        b.greep = g;
      }
      $('#blokken').append(b.el);
      this.blokken.push(b);
    }
    this.vul(true);
    this.indeling(true);
    this.zicht.naar(1);
    this.entree();
    this.vraagIconen();
    if (!this.geluisterd) {
      this.geluisterd = true;
      kijk('spelers', () => {
        const n = Math.min(2, Math.max(1, staat.spelers.length));
        if (n !== this.ns) {
          this.ns = n;
          this.indeling();
        }
      });
      kijk('bluetooth', () => {
        if (this.nb !== this.aantalBt()) this.indeling();
      });
      kijk('iconen', () => {
        for (const b of this.blokken)
          if (b.raster)
            for (const t of b.raster.tegels)
              if (t.item.soort === 'app' && !t.vlak.querySelector('.icoon') && staat.iconen[t.item.doel]) t.vul();
      });
      kijk('systeem', () => this.klok());
      kijk('games', () => {
        for (const b of this.blokken)
          if (b.raster)
            for (const t of b.raster.tegels)
              if (t.item.soort === 'game') t.vul();
      });
    }
  }

  vraagIconen() {
    const n = [...staat.inst.philips.apps, ...staat.inst.philips.mappen]
      .filter(i => i.soort === 'app' && !i.beeld && !staat.iconen[i.doel])
      .map(i => i.doel);
    if (n.length) zeg('iconen', { ids: n });
  }

  vul(ineens) {
    for (const b of this.blokken)
      if (b.raster) {
        const l = [...staat.inst.philips[b.id]];
        if (this.bewerken && l.length < (b.id === 'apps' ? 12 : 15) && !l.some(x => x.soort === 'leeg'))
          l.push({ id: 'plus-' + b.id, soort: 'plus' });
        b.raster.zet(l, ineens);
      }
  }

  ververs() {
    if (this.gebouwd !== this.sleutel()) {
      const oud = new Map(this.blokken.map(b => [b.id, b.y.v]));
      this.opbouw2(oud);
      return;
    }
    this.vul();
    this.indeling();
    this.vraagIconen();
  }

  opbouw2(oud) {
    const v = this.zicht.v;
    const e = this.entree;
    this.entree = () => { };
    this.opbouw();
    this.entree = e;
    this.zicht.zet(v);
    for (const b of this.blokken) {
      const d = b.y.d;
      if (oud.has(b.id)) b.y.zet(oud.get(b.id)); else b.y.zet(d + 40);
      b.y.naar(d);
      if (b.raster) b.raster.zetBewerken(this.bewerken);
    }
  }

  aantalBt() { return klem(apparaten(true).length, 1, 3); }

  // Staand scherm: alles onder elkaar. Liggend scherm: kolommen naast elkaar, met de klok boven de eerste.
  kolom() {
    const [rb, rr, ro, rl] = this.rand,
      W = innerWidth - rl - rr,
      H = innerHeight - ro - rb,
      n = W > H * 1.05 ? klem(Math.round(W / 640), 2, 4) : 1,
      k = Math.min(n, Math.max(1, this.lijst().length));
    return [k, (W - (k + 1) * RAND) / k];
  }

  indeling(ineens) {
    const [rb, rr, ro, rl] = this.rand,
      H = innerHeight - ro,
      [kol, B] = this.kolom(),
      onder = ro ? 34 : 54,
      nb = this.nb = this.aantalBt();
    this.B = B;
    document.body.classList.toggle('krap', B < 860);
    const ns = this.ns || Math.min(2, Math.max(1, staat.spelers.length));
    for (const b of this.blokken)
      if (b.raster) b.raster.zetBreed((B - (b.raster.kolommen - 1) * b.raster.gatX) / b.raster.kolommen);
    const meet = (L, f) => {
      let som = 0;
      for (const b of L) {
        const eraf = Math.round((KRIMP[b.id] || 0) * f);
        const m = staat.inst.philips.blokken.find(d => d.id === b.id)?.maat || 1;
        if (b.raster) {
          if (b.id === 'apps') b.raster.zetHoog(Math.round(168 * m) - eraf);
          b.h = b.raster.hoogte;
        } else if (b.id === 'muziek') {
          const h = Math.round((ns > 1 ? 128 : HOOG.muziek) * m) - Math.round(eraf / ns);
          b.h = ns > 1 ? 2 * h + 14 : h;
          b.kaarten.forEach((k, i) => {
            k.y = i * (h + 14);
            k.h = h;
            k.uit = i >= ns;
          });
        } else {
          b.h = Math.round(HOOG[b.id] * m) - eraf;
          b.kaarten.forEach((k, i) => {
            k.y = 0;
            k.h = b.h;
            if (b.id === 'bluetooth') {
              k.uit = i >= nb;
              k.w = 1 / nb;
              k.x = i / nb;
            }
          });
        }
        som += b.h;
      }
      return som;
    };
    const top = [KOP + rb, 62 + rb];
    meet(this.blokken, 0);
    const delen = verdeel(this.blokken.map(b => b.h), kol, top.map(t => H - t - onder));
    let van = 0;
    this.past = true;
    delen.forEach((tot, c) => {
      const L = this.blokken.slice(van, tot),
        n = L.length,
        hoog = H - top[Math.min(c, 1)] - onder,
        x = rl + RAND + c * (B + RAND);
      van = tot;
      if (!n) return;
      const past = hoog - (n - 1) * 17,
        veel = meet(L, 1),
        gewoon = meet(L, 0),
        som = gewoon > past && gewoon > veel ? meet(L, klem((gewoon - past) / (gewoon - veel), 0, 1)) : gewoon,
        gat = klem((hoog - som) / Math.max(1, n - 1), 14, 30);
      let y = top[Math.min(c, 1)];
      if (som + (n - 1) * 14 > hoog + 2) this.past = false;
      for (const b of L) {
        b.x = x;
        if (ineens && !this.gestart) b.y.zet(y); else b.y.naar(y);
        y += b.h + gat;
        for (const k of b.kaarten) {
          const aantal = Math.round(1 / k.w),
            bw = (B - (aantal - 1) * 22) / aantal,
            bx = Math.round(k.x * aantal) * (bw + 22);
          k.px = bx;
          k.pw = bw;
          const s = k.blok.el.style;
          s.display = k.uit ? 'none' : '';
          s.inset = 'auto';
          s.left = bx + 'px';
          s.top = k.y + 'px';
          s.width = bw + 'px';
          s.height = k.h + 'px';
        }
        if (b.greep) {
          b.greep.style.width = B + 'px';
          b.greep.style.height = b.h + 'px';
        }
        if (b.raster) b.raster.doel();
      }
    });
    this.gestart = true;
    const k = $('#p-kop').style, q = $('#p-gereedschap').style;
    k.left = rl + RAND + 2 + 'px';
    k.right = 'auto';
    k.width = B - 4 + 'px';
    k.top = 66 + rb + 'px';
    $('#p-datum').style.top = '62px';
    q.right = 'auto';
    q.right = rr + RAND + 'px';
    q.top = 14 + rb + 'px';
    wek();
  }

  // Onder in beeld tijdens het indelen: een widget erbij, en alles groter of kleiner
  klaarBalk() {
    const balk = $('#klaar'), maak = (tekst, doen) => {
      const b = document.createElement('button');
      b.className = 'pil';
      b.textContent = tekst;
      b.addEventListener('click', doen);
      balk.insertBefore(b, balk.querySelector('.hoofd'));
    };
    const schaal = r => () => {
      const a = staat.inst.algemeen;
      a.schaalPhilips = klem(Math.round(((a.schaalPhilips || 1) + r) * 100) / 100, .8, 1.3);
      this.bewaar();
    };
    maak('+ Widget', () => {
      const weg = staat.inst.philips.blokken.filter(d => d.uit === true && NAMEN[d.id]);
      if (!weg.length) return meldKort('Alle widgets staan er al');
      const v = balk.getBoundingClientRect();
      this.panelen.menu(
        v.left,
        v.bottom + 8,
        weg.map(d => ({
          naam: NAMEN[d.id],
          icoon: 'plus',
          op: () => this.alsHetPast(() => delete d.uit, () => d.uit = true)
        }))
      );
    });
    maak('Alles kleiner', schaal(-.05));
    maak('Alles groter', schaal(.05));
  }

  // Iets erbij of groter mag alleen als het nog op het scherm past
  alsHetPast(doe, terug) {
    const paste = this.past;
    doe();
    this.ververs();
    if (paste && !this.past) {
      terug();
      this.ververs();
      meldKort('Geen plek meer: verberg eerst iets of zet alles kleiner');
    } else this.bewaar();
  }

  // Een blok met de muis naar een andere plek slepen
  sleepbaar(g, b, d) {
    g.addEventListener('pointerdown', e => {
      if (e.button !== 0 || e.target.closest('button')) return;
      g.setPointerCapture(e.pointerId);
      g.classList.add('sleept');
      const dy = e.clientY - b.y.v;
      const beweeg = m => {
        b.y.zet(m.clientY - dy);
        wek();
        const onder = this.blokken.find(q => q !== b
          && m.clientX >= q.x
          && m.clientX <= q.x + this.B
          && m.clientY >= q.y.d
          && m.clientY <= q.y.d + q.h);
        if (!onder) return;
        const l = staat.inst.philips.blokken, van = l.indexOf(d), naar = l.findIndex(q => q.id === onder.id);
        if (van < 0 || naar < 0) return;
        l.splice(van, 1);
        l.splice(naar, 0, d);
        this.blokken.sort((p, q) => l.findIndex(x => x.id === p.id) - l.findIndex(x => x.id === q.id));
        const nu = b.y.v;
        this.indeling();
        b.y.zet(nu);
        this.gebouwd = this.sleutel();
      };
      const los = () => {
        g.classList.remove('sleept');
        g.removeEventListener('pointermove', beweeg);
        g.removeEventListener('pointerup', los);
        g.removeEventListener('pointercancel', los);
        this.bewaar();
        this.indeling();
      };
      g.addEventListener('pointermove', beweeg);
      g.addEventListener('pointerup', los);
      g.addEventListener('pointercancel', los);
    });
  }

  entree() {
    this.blokken.forEach((b, i) => {
      const d = b.y.d;
      b.y.stel(.55 + i * .045, .84);
      b.y.zet(d + 60 + i * 16);
      b.y.naar(d);
    });
    setTimeout(() => {
      for (const b of this.blokken) b.y.stel(.55, .86);
    }, 1600);
  }

  zetBewerken(b) {
    this.bewerken = b;
    document.body.classList.toggle('bewerkt', b);
    this.vul();
    for (const q of this.blokken)
      if (q.raster) q.raster.zetBewerken(b);
    this.indeling();
    if (!b) this.bewaar();
  }

  stap(dt, t) {
    let b = this.zicht.stap(dt);
    for (const q of this.blokken) {
      if (q.y.stap(dt)) b = true;
      if (q.raster && q.raster.stap(dt, t)) b = true;
    }
    return b;
  }

  teken(g) {
    const p = klem(this.panelen.v.v, 0, 1), z = klem(this.zicht.v, 0, 1), uit = z * (1 - glad(0, .7, p));
    g.waas = p * .97;
    g.dim = p;
    g.vignet = 0;
    g.boven = z * (1 - p);
    const w = $('#wereld'), o = uit.toFixed(3);
    if (this.wo !== o) {
      this.wo = o;
      w.style.visibility = uit < .004 ? 'hidden' : '';
      $('#p-kop').style.opacity = o;
      $('#p-gereedschap').style.visibility = uit < .5 ? 'hidden' : '';
    }
    if (uit < .003) return;
    for (const b of this.blokken) {
      const y = b.y.v + p * 24, tr = `translate3d(${b.x}px,${y.toFixed(2)}px,0)`;
      if (b.tr !== tr) {
        b.tr = tr;
        b.el.style.transform = tr;
      }
      if (b.raster) {
        b.raster.teken(g, b.x, y, uit, innerWidth, innerHeight);
        continue;
      }
      if (b.op !== o) {
        b.op = o;
        b.el.style.opacity = o;
      }
      for (const k of b.kaarten)
        if (!k.uit) g.vlak(b.x + k.px, y + k.y, k.pw, k.h, 38, { alfa: uit, waas: .46, wit: .05, tint: .18 });
    }
  }
}

const d = window.dash = new Dash();
d.begin();
