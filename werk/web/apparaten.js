// Bluetooth: tekeningen van de apparaten, het blok voor beide schermen, het grote menu en de koppelhulp.
import { el, veilig } from './motor.js';
import { icoon } from './iconen.js';
import { zeg } from './brug.js';
import { staat, kijk, Blok, Schakelaar, stil, knop, SOORTEN } from './blokken.js';
import { Panelen, meldKort } from './panelen.js';

// ---- Tekeningen ----
const KLEUR = `<defs>
<linearGradient id="aWit" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#ccd4e0"/></linearGradient>
<linearGradient id="aWitZij" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#c9d1dd"/><stop offset=".38" stop-color="#fff"/><stop offset="1" stop-color="#dbe1ea"/></linearGradient>
<linearGradient id="aStaal" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#aab4c4"/><stop offset=".5" stop-color="#fff"/><stop offset="1" stop-color="#aab4c4"/></linearGradient>
<linearGradient id="aKussen" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#7f8a9c"/><stop offset="1" stop-color="#b4becc"/></linearGradient>
<linearGradient id="aZwart" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3a4150"/><stop offset="1" stop-color="#12151c"/></linearGradient>
<linearGradient id="aTip" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#eef1f6"/><stop offset="1" stop-color="#a5b0c0"/></linearGradient></defs>`;

const oortje = `<ellipse cx="20.500" cy="46" rx="8" ry="10.500" transform="rotate(14 20.500 `
  + `46)" fill="url(#aTip)"/><path d="M44.500 44h11.500v49.500a5.750 5.750 0 0 1-11.500 `
  + `0Z" fill="url(#aWitZij)"/><ellipse cx="38.500" cy="39.500" rx="19" ry="16.500" `
  + `transform="rotate(-16 38.500 39.500)" fill="url(#aWit)"/>`
  + `<rect x="47.200" y="30" width="4.400" height="12.500" rx="2.200" transform="rotate(18 `
  + `49.400 36)" fill="url(#aZwart)"/><path d="M44.700 92.500h11.100v1a5.550 5.550 `
  + `0 0 1-11.100 0Z" fill="#a3aebf"/>`;

const TEKENING = {
  airpodsmax: `<path d="M30.500 45C34 25.500 45.500 17.500 60 17.500S86 25.500 89.500 45C81.500 `
    + `32.500 72 28 60 28s-21.500 4.500-29.500 17Z" fill="#fff" opacity=".34"/>`
    + `<path d="M24.500 68V50C24.500 25.500 40.500 11.500 60 11.500S95.500 25.500 `
    + `95.500 50v18" fill="none" stroke="url(#aStaal)" stroke-width="4.600" stroke-linecap="round"/>`
    + `<rect x="28" y="60" width="13.500" height="47" rx="6.700" fill="url(#aKussen)"/>`
    + `<rect x="78.500" y="60" width="13.500" height="47" rx="6.700" fill="url(#aKussen)" `
    + `transform="matrix(-1 0 0 1 170.500 0)"/><path d="M31 61.500h-6c-8.500 0-13 `
    + `6-13 14.500v15c0 8.500 4.500 14.500 13 14.500h6Z" fill="url(#aWitZij)"/>`
    + `<path d="M89 61.500h6c8.500 0 13 6 13 14.500v15c0 8.500-4.500 14.500-13 14.500h-6Z" `
    + `fill="url(#aWitZij)"/><rect x="95.500" y="57.800" width="7.500" height="5" `
    + `rx="1.600" fill="#b5bfcd"/>`,
  airpodspro: `${oortje}<g transform="matrix(-1 0 0 1 120 0)">${oortje}</g>`,
  dualsense: `<path d="M34 32c5.500-2.600 46.500-2.600 52 0 10 3 16.500 14 20.500 30s5.500 `
    + `31-1.700 35.800c-7.600 4.700-14.800-3.800-19.800-12.300-2.500-4.300-6-6.500-11-6.500H46c-5 `
    + `0-8.500 2.200-11 6.500-5 8.500-12.200 17-19.800 12.300C8 93 9.500 78 13.500 `
    + `62S24 35 34 32Z" fill="url(#aWit)"/><path d="M38.500 58.500C45 55 50 57.500 `
    + `60 57.500s15-2.500 21.500 1c5 3.500 6 12 3.500 17.500-1.500 3-5.500 3-11 3H46c-5.500 `
    + `0-9.500 0-11-3-2.500-5.500-1.500-14 3.500-17.500Z" fill="url(#aZwart)"/>`
    + `<path d="M41.500 30.500h37l-2.800 20.200c-.4 2.600-2 3.800-4.700 3.800H49c-2.700 `
    + `0-4.300-1.200-4.700-3.800Z" fill="#fff" stroke="#c2cbd9" stroke-width=".8"/>`
    + `<path d="M41 31.500l2.700 19.500M79 31.500l-2.700 19.500" stroke="#4c9dff" `
    + `stroke-width="2" stroke-linecap="round"/><g fill="#9aa6b8">`
    + `<rect x="27.300" y="41.500" width="4" height="6.500" rx="1.500"/>`
    + `<rect x="27.300" y="52" width="4" height="6.500" rx="1.500"/>`
    + `<rect x="20.800" y="48" width="6.500" height="4" rx="1.500"/>`
    + `<rect x="31.300" y="48" width="6.500" height="4" rx="1.500"/>`
    + `<circle cx="90.700" cy="43.500" r="2.900"/><circle cx="90.700" cy="56.500" `
    + `r="2.900"/><circle cx="84.200" cy="50" r="2.900"/>`
    + `<circle cx="97.200" cy="50" r="2.900"/></g><circle cx="45.500" cy="69" r="8.600" `
    + `fill="#0d1016"/><circle cx="74.500" cy="69" r="8.600" fill="#0d1016"/>`
    + `<circle cx="45.500" cy="69" r="5.900" fill="#434b5b"/>`
    + `<circle cx="74.500" cy="69" r="5.900" fill="#434b5b"/>`
    + `<rect x="56.800" y="66.500" width="6.400" height="3.400" rx="1.700" fill="#aeb8c7"/>`
};

TEKENING.airpods = TEKENING.airpodspro;

const LIJN = {
  koptelefoon: 'koptelefoon',
  luidspreker: 'luidspreker',
  controller: 'controller',
  toetsenbord: 'toetsenbord',
  muis: 'muis',
  telefoon: 'telefoon',
  computer: 'scherm'
};

export const tekening = s => TEKENING[s]
  ? `<svg class="a-beeld" viewBox="0 0 120 120">${KLEUR}${TEKENING[s]}</svg>`
  : `<div class="a-beeld lijn">${icoon(LIJN[s] || 'bluetooth')}</div>`;

// ---- Gegevens ----
const NAAM = { airpodsmax: 'AirPods Max', airpodspro: 'AirPods Pro 2', dualsense: 'DualSense' };
// Apparaten die altijd een plek houden, ook als ze nog gekoppeld moeten worden (instelling btVast)
const vast = () => ((staat.inst && staat.inst.algemeen.btVast) || []).filter(s => NAAM[s]);
const hoorbaar = t => /^airpods|koptelefoon|luidspreker/.test(t.soort);

// Eerst de vaste, dan de rest. In een blok met plek over komt er zonder vaste apparaten een knop om iets te koppelen
// bij
export function apparaten(blok) {
  const b = staat.bluetooth, weg = (staat.inst && staat.inst.algemeen.btWeg) || [], l = [], v = vast();
  for (const soort of v) {
    const naam = NAAM[soort];
    const g = b.toestellen.filter(t => t.soort === soort);
    if (g.length)
      l.push(...g);
    else if (!weg.includes(soort))
      l.push({ id: 'nieuw-' + soort, soort, naam, nieuw: true, kabel: soort === 'dualsense' && b.kabel });
  }
  l.push(...b.toestellen.filter(t => !v.includes(t.soort)));
  if (blok && !v.length && l.length < 3)
    l.push({ id: 'nieuw-anders', soort: 'anders', naam: 'Toevoegen', nieuw: true });
  return l;
}

export function procent(a) {
  if (!a) return null;
  if (a.een != null) return a.een;
  const p = [a.l, a.r].filter(v => v != null);
  return p.length ? Math.min(...p) : null;
}

export const verbondenGeluid = () => staat.bluetooth.toestellen.find(t => t.verbonden && hoorbaar(t)) || null;
const BEZIG = { verbind: 'Verbinden…', verbreek: 'Loskoppelen…', vergeet: 'Vergeten…', wacht: 'Wachten…' };
// Reageert een controller niet, dan is opnieuw koppelen bijna altijd de oplossing
const opnieuw = t => !!t.fout && !t.bezig && !t.verbonden && !t.nieuw && !hoorbaar(t);

const roept = t => t.soort === 'dualsense'
  ? 'Druk nu op de PS-knop'
  : t.soort === 'controller'
  ? 'Zet je controller nu aan'
  : 'Zet het apparaat nu aan';

// Een DualSense heet in Windows "DualSense Wireless Controller": kort is duidelijker
export const heet = t => t.soort === 'dualsense' ? (/edge/i.test(t.naam) ? 'DualSense Edge' : 'DualSense') : t.naam;

// In een klein vak: "AirPods Max van (naam)" wordt "AirPods Max"
const heetKort = t => {
  const m = /airpods(\s+(max|pro))?(\s*\d)?/i.exec(t.naam);
  return m ? m[0] : heet(t);
};

export function zin(t) {
  if (staat.bluetooth.radio === 'uit') return 'Bluetooth staat uit';
  if (t.bezig) return t.bezig === 'wacht' ? roept(t) : BEZIG[t.bezig];
  if (t.fout) return t.fout;
  const p = procent(t.accu);
  if (t.verbonden) return 'Verbonden' + (p != null ? ' · ' + p + '%' : '');
  if (t.kabel) return 'Via de kabel' + (p != null ? ' · ' + p + '%' : '');
  return t.nieuw ? 'Nog niet gekoppeld' : p != null ? 'In de buurt · ' + p + '%' : 'Niet verbonden';
}

const zinKort = t => t.fout && !t.bezig
  ? 'Geen contact'
  : t.nieuw && !t.kabel && staat.bluetooth.radio !== 'uit'
  ? 'Koppelen'
  : zin(t);

const doet = t => t.nieuw
  ? 'Koppelen'
  : t.verbonden
  ? (hoorbaar(t) ? 'Loskoppelen' : t.soort === 'dualsense' || t.soort === 'controller' ? 'Uitzetten' : 'Loskoppelen')
  : 'Verbinden';

export function tik(t, panelen) {
  const b = staat.bluetooth;
  if (t.bezig) return;
  if (b.radio !== 'aan') {
    if (b.radio === 'uit') {
      zeg('bluetooth', { wat: 'radio', waarde: true });
      meldKort('Bluetooth gaat aan');
    } else meldKort('Deze pc heeft nu geen Bluetooth');
    return;
  }
  if (t.nieuw) {
    panelen.koppel(t.soort);
    return;
  }
  if (t.verbonden)
    zeg('bluetooth', { wat: 'verbreek', id: t.id });
  else {
    zeg('bluetooth', { wat: 'verbind', id: t.id });
    if (!hoorbaar(t)) meldKort(roept(t));
  }
}

// ---- Blok op het startscherm (drie apparaten naast elkaar) ----
class Apparaten extends Blok {
  constructor({ open, panelen } = {}) {
    super('b-apparaten kaart');
    this.open = open;
    const k = el('div', 'a-kop', '<div class="kop">Bluetooth</div>'), m = stil(el('button', 'l-meer', 'Alles'));
    m.dataset.focus = '';
    m.addEventListener('click', e => {
      e.stopPropagation();
      open && open();
    });
    k.append(m);
    this.rij = el('div', 'a-rij');
    this.el.append(k, this.rij);
    this.k = [];
    for (let i = 0; i < 3; i++) {
      const b = stil(el('button', 'a-knop', '<i></i><b></b><span></span>'));
      b.dataset.focus = '';
      b.addEventListener('click', e => {
        e.stopPropagation();
        if (b.t) tik(b.t, panelen);
      });
      this.k.push(b);
      this.rij.append(b);
    }
    this.volg('bluetooth', () => this.toon());
  }

  toon() {
    const l = apparaten(true);
    this.k.forEach((b, i) => {
      const t = b.t = l[i];
      b.style.display = t ? '' : 'none';
      if (!t) return;
      if (b.soort !== t.soort) {
        b.soort = t.soort;
        b.firstChild.innerHTML = tekening(t.soort);
      }
      b.className = 'a-knop' + (t.verbonden ? ' aan' : '') + (t.bezig ? ' bezig' : '') + (t.nieuw ? ' nieuw' : '');
      b.children[1].textContent = heetKort(t);
      b.title = t.naam;
      b.children[2].textContent = zinKort(t);
    });
  }
}

// ---- Eén apparaat als brede knop (Philips-scherm) ----
export class Apparaat extends Blok {
  constructor({ nummer = 0, panelen }) {
    super('b-apparaat');
    this.nummer = nummer;
    this.el.innerHTML = '<i></i><div><b></b><span></span></div>';
    stil(this.el);
    this.el.addEventListener('click', () => {
      if (this.t) tik(this.t, panelen);
    });
    this.el.addEventListener('contextmenu', e => {
      e.preventDefault();
      e.stopPropagation();
      panelen.bluetooth();
    });
    this.volg('bluetooth', () => this.toon());
  }

  toon() {
    const t = this.t = apparaten(true)[this.nummer], e = this.el;
    e.style.visibility = t ? '' : 'hidden';
    if (!t) return;
    if (this.soort !== t.soort) {
      this.soort = t.soort;
      e.firstChild.innerHTML = tekening(t.soort);
    }
    e.className = 'blok b-apparaat' + (t.verbonden ? ' aan' : '') + (t.bezig ? ' bezig' : '') + (t.nieuw
      ? ' nieuw'
      : '');
    e.querySelector('b').textContent = heetKort(t);
    e.querySelector('span').textContent = zinKort(t);
    e.title = t.nieuw ? 'Klik om te koppelen' : t.verbonden ? 'Klik om los te koppelen' : 'Klik om te verbinden';
  }
}

SOORTEN.bluetooth = [Apparaten, 'Bluetooth', 'bluetooth'];

// ---- Het grote menu ----
const accuPil = (naam, v, laadt) => v == null
  ? ''
  : `<span class="accu${v <= 20 && !laadt ? ' leeg' : ''}">`
    + `${naam ? `<em>${naam}</em>` : ''}<i style="--v:${v}%">`
    + `</i>${v}%${laadt ? icoon('bliksem') : ''}</span>`;

const accuPillen = a => !a
  ? ''
  : a.een != null
  ? accuPil('', a.een, a.laadt)
  : accuPil('L', a.l, a.laadt) + accuPil('R', a.r, a.laadt) + accuPil('Doosje', a.d, a.dLaadt);

Panelen.prototype.bluetooth = function () {
  let sw;
  const uitLijst = l => l.map(u => u.id).join();
  this.toon({
    titel: 'Bluetooth', breed: 900, kop: k => {
      sw = new Schakelaar(
        staat.bluetooth.radio === 'aan',
        a => zeg('bluetooth', { wat: 'radio', waarde: a }),
        'Bluetooth aan of uit'
      );
      k.append(sw.el);
    }, bouw: (l, p) => {
      const raster = el('div', 'bt-raster'),
        rest = el('div', 'instel'),
        restKop = el('div', 'sub', 'Andere apparaten'),
        uitKop = el('div', 'sub', 'Geluid komt uit'),
        uit = el('div', 'rijtje'),
        voet = el('div', 'rijtje vol bt-voet'),
        leeg = el('div', 'bt-uit');
      const vak = new Map();
      let us = null, alles = false;
      const erbij = el('button', 'pil', 'Ander apparaat koppelen');
      erbij.dataset.focus = '';
      erbij.addEventListener('click', () => this.koppel('anders'));
      voet.append(el('span', 'p-uitleg', 'Gekoppelde apparaten verbinden meestal vanzelf zodra je ze aanzet.'), erbij);
      l.append(leeg, raster, restKop, rest, uitKop, uit, voet);
      const meer = (t, e) => {
        const v = e.getBoundingClientRect();
        this.menu(v.left, v.bottom + 8, [
          ...(t.nieuw
            ? []
            : [
              { naam: doet(t), icoon: 'schakel', op: () => tik(nu(t.id), this) },
              { naam: 'Opnieuw koppelen', icoon: 'opnieuw', op: () => this.vergeet(t, () => this.koppel(t.soort)) }
            ]),
          ...(t.nieuw ? [{ naam: 'Niet meer tonen', icoon: 'oogdicht', op: () => {
            const a = staat.inst.algemeen;
            a.btWeg = [...(a.btWeg || []), t.soort];
            zeg('bewaar', { inst: staat.inst });
            ververs();
          } }] : [{ naam: 'Vergeten', icoon: 'kruis', rood: true, op: () => this.vergeet(t) }])
        ]);
      };
      const nu = id => apparaten().find(t => t.id === id) || {};
      const kaart = t => {
        const groot = !!TEKENING[t.soort],
          c = el(
            'div',
            'kaartje ' + (groot ? 'bt-kaart' : 'bt-regel'),
            `<div class="bt-beeld">${tekening(t.soort)}</div>`
              + `<div class="tk"><b></b><span></span></div><div class="bt-accu">`
              + `</div>`
          ),
          b = el('button', 'pil'),
          m = knop('meer', 'Meer', () => meer(nu(t.id), m));
        b.dataset.focus = '';
        b.addEventListener('click', () => {
          const q = nu(t.id);
          if (opnieuw(q)) this.vergeet(q, () => this.koppel(q.soort)); else tik(q, this);
        });
        m.classList.add('bt-meer');
        c.append(b, m);
        return { c, groot, zet: t => {
          c.classList.toggle('aan', !!t.verbonden);
          c.classList.toggle('bezig', !!t.bezig);
          c.classList.toggle('mis', !!t.fout && !t.bezig);
          c.querySelector('b').textContent = heet(t);
          c.title = t.naam;
          c.querySelector('.tk span').textContent = t.verbonden || t.kabel
            ? (t.bezig ? zin(t) : t.verbonden ? 'Verbonden' : 'Via de kabel')
            : zin(t);
          const a = t.verbonden || t.kabel ? accuPillen(t.accu) : '';
          const q = c.querySelector('.bt-accu');
          if (q.innerHTML !== a) q.innerHTML = a;
          b.textContent = t.bezig ? BEZIG[t.bezig] : opnieuw(t) ? 'Opnieuw koppelen' : doet(t);
          b.classList.toggle('hoofd', !t.verbonden && !t.bezig && !t.kabel);
          b.disabled = !!t.bezig;
        } };
      };
      const ververs = () => {
        const b = staat.bluetooth, aan = b.radio === 'aan', lijst = aan ? apparaten() : [];
        sw.zet(aan);
        leeg.style.display = aan ? 'none' : '';
        const lt = b.radio === 'uit' ? 'uit' : b.radio;
        if (leeg.dataset.s !== lt) {
          leeg.dataset.s = lt;
          leeg.innerHTML = `<div class="l-bol">${icoon('bluetooth')}</div>`
            + `<b>${lt === 'uit' ? 'Bluetooth staat uit' : lt === 'geen' ? 'Geen Bluetooth gevonden' : 'Even kijken…'}`
            + `</b><span>${lt === 'uit' ? 'Zet het aan om je koptelefoon of controller te verbinden.' : lt === 'geen' ? 'Zit de Bluetooth-ontvanger er wel in?' : ''}`
            + `</span>`;
          if (lt === 'uit') {
            const k = el('button', 'pil hoofd', 'Aanzetten');
            k.dataset.focus = '';
            k.addEventListener('click', () => zeg('bluetooth', { wat: 'radio', waarde: true }));
            leeg.append(k);
          }
        }
        for (const [id, v] of vak)
          if (!lijst.some(t => t.id === id)) {
            v.c.remove();
            vak.delete(id);
          }
        for (const t of lijst) {
          let v = vak.get(t.id);
          if (!v) {
            v = kaart(t);
            vak.set(t.id, v);
          }
          v.zet(t);
          const h = v.groot ? raster : rest;
          if (v.c.parentNode !== h) h.append(v.c);
        }
        let i = 0;
        for (const t of lijst) {
          const v = vak.get(t.id);
          if (v.groot) {
            if (raster.children[i] !== v.c) raster.insertBefore(v.c, raster.children[i]);
            i++;
          }
        }
        restKop.style.display = rest.children.length ? '' : 'none';
        restKop.textContent = raster.children.length ? 'Andere apparaten' : 'Apparaten';
        const nep = u => !u.aan
          && /steam streaming|virtual|oculus|nvidia broadcast|voicemeeter/i.test(u.naam + ' ' + u.bij),
          uitg = alles ? b.uit : b.uit.filter(u => !nep(u)),
          meerUit = b.uit.length - uitg.length,
          s = uitLijst(uitg) + uitg.findIndex(u => u.aan) + meerUit;
        if (us !== s) {
          us = s;
          const had = uit.contains(this.doel) ? [...uit.children].indexOf(this.doel) : -1;
          uit.innerHTML = '';
          for (const u of uitg) {
            const k = el(
              'button',
              'pil bt-uitgang' + (u.aan ? ' gekozen' : ''),
              `${veilig(u.naam)}${u.bij ? ` <em>${veilig(u.bij)}</em>` : ''}`
            );
            k.dataset.focus = '';
            k.title = u.naam + ' ' + u.bij;
            k.addEventListener('click', () => zeg('bluetooth', { wat: 'uitgang', id: u.id }));
            uit.append(k);
          }
          if (meerUit > 0) {
            const k = el('button', 'pil stil', 'Nog ' + meerUit);
            k.dataset.focus = '';
            k.title = 'Virtuele uitgangen van programma’s';
            k.addEventListener('click', () => {
              alles = true;
              ververs();
            });
            uit.append(k);
          }
          if (had >= 0) this.zetDoel(uit.children[had] || null);
        }
        uitKop.style.display = uit.style.display = b.uit.length ? '' : 'none';
        voet.style.display = aan ? '' : 'none';
        if (p.x !== undefined && p.el.offsetHeight !== p.h) this.meet(p);
      };
      ververs();
      p.uit.push(kijk('bluetooth', ververs));
      zeg('bluetooth', { wat: 'kijk', waarde: true });
    }, bijSluiten: () => zeg('bluetooth', { wat: 'kijk', waarde: false })
  });
};

Panelen.prototype.vergeet = function (t, daarna) {
  this.toon({ titel: daarna ? 'Opnieuw koppelen' : 'Apparaat vergeten', breed: 520, bouw: l => {
    const w = hoorbaar(t) && t.soort !== 'luidspreker';
    l.append(el(
      'div',
      'p-uitleg',
      `${veilig(heet(t))} ${w ? 'worden' : 'wordt'} eerst van deze pc losgehaald.${daarna ? ' Daarna help ik je opnieuw koppelen.' : ' Je kunt altijd opnieuw koppelen.'}`
        + ` Op je andere apparaten verandert er niets.`
    ));
    const r = el('div', 'rijtje');
    r.style.marginTop = '24px';
    const ja = el('button', 'pil ' + (daarna ? 'hoofd' : 'rood'), daarna ? 'Doorgaan' : 'Vergeten'),
      nee = el('button', 'pil', 'Toch niet');
    for (const b of [ja, nee]) b.dataset.focus = '';
    ja.addEventListener('click', () => {
      zeg('bluetooth', { wat: 'vergeet', id: t.id });
      this.sluit();
      if (daarna) setTimeout(daarna, 500);
    });
    nee.addEventListener('click', () => this.sluit());
    r.append(ja, nee);
    l.append(r);
  } });
};

// ---- Koppelhulp ----
const GIDS = {
  airpodsmax: [
    'AirPods Max koppelen',
    [
      'Houd de lange knop bovenop de rechterschelp zo’n 5 seconden ingedrukt. Dus niet het draaiwieltje.',
      'Wacht tot het lampje onderaan <b>wit knippert</b>.',
      'Kies ze hieronder zodra ze verschijnen.'
    ]
  ],
  airpodspro: [
    'AirPods Pro koppelen',
    [
      'Doe je AirPods in het doosje en laat het <b>deksel open</b>.',
      'Houd de knop achter op het doosje zo’n 5 seconden ingedrukt, tot het lampje <b>wit knippert</b>.',
      'Kies ze hieronder zodra ze verschijnen.'
    ]
  ],
  dualsense: [
    'DualSense koppelen',
    [
      'Haal de kabel los en zorg dat de controller uit is.',
      'Houd de <b>Create-knop</b> (links naast het touchpad) en de <b>PS-knop</b> '
        + 'samen minstens 3 seconden ingedrukt, tot de lampjes snel knipperen.',
      'Kies hem hieronder zodra hij verschijnt.'
    ]
  ],
  anders: [
    'Ander apparaat koppelen',
    [
      'Zet het apparaat in de koppelstand. Vaak is dat de Bluetooth-knop een paar ' + 'tellen ingedrukt houden.',
      'Kies het hieronder zodra het verschijnt.'
    ]
  ]
};

GIDS.airpods = GIDS.airpodspro;

GIDS.koptelefoon =
  GIDS.luidspreker = GIDS.controller = GIDS.toetsenbord = GIDS.muis = GIDS.telefoon = GIDS.computer = GIDS.anders;

Panelen.prototype.koppel = function (soort) {
  const [titel, stappen] = GIDS[soort] || GIDS.anders,
    past = v => soort === 'anders'
      ? 0
      : v.soort === soort
      ? 2
      : soort.startsWith('airpods')
      ? (/^airpods/.test(v.soort) ? 2 : hoorbaar(v) ? 1 : 0)
      : v.soort === 'controller'
      ? 1
      : 0;
  let klaar = false;
  this.toon({
    titel, breed: 760, bouw: (l, p) => {
      const boven = el(
        'div',
        'bt-gids',
        `<div class="bt-beeld zoekt">${tekening(soort === 'anders' ? '' : soort)}</div>`
          + `<ol>${stappen.map(s => `<li><span>${s}</span></li>`).join('')}</ol>`
      ),
        lijst = el('div', 'instel'),
        zoek = el('div', 'bt-zoek', '<i class="draai"></i><span></span>'),
        fout = el('div', 'bt-fout');
      l.append(boven, fout, lijst, zoek);
      const vak = new Map();
      const ververs = () => {
        const b = staat.bluetooth;
        if (klaar) return;
        if (b.gelukt) {
          klaar = true;
          const t = b.toestellen.find(q => q.id === b.gelukt);
          boven.innerHTML = `<div class="bt-goed"><div class="bt-beeld">${tekening((t || {}).soort || soort)}</div>`
            + `<i>${icoon('vink')}</i><b>Gelukt!</b><span>${veilig(t ? heet(t) : 'Het apparaat')} `
            + `${t && hoorbaar(t) && t.soort !== 'luidspreker' ? 'zijn' : 'is'} gekoppeld. `
            + `${soort === 'dualsense' ? 'Voortaan is de PS-knop genoeg.' : 'Voortaan is één klik genoeg.'}</span>`
            + `</div>`;
          lijst.innerHTML = fout.innerHTML = '';
          zoek.style.display = 'none';
          if (p.x !== undefined) this.meet(p);
          setTimeout(() => {
            if (this.top === p) this.sluit();
          }, 2600);
          return;
        }
        fout.textContent = b.koppelFout || '';
        const g = [...b.gevonden].sort((x, y) => past(y) - past(x));
        for (const [id, v] of vak)
          if (!g.some(q => q.id === id)) {
            v.remove();
            vak.delete(id);
          }
        for (const q of g) {
          let c = vak.get(q.id);
          if (!c) {
            c = el(
              'div',
              'kaartje bt-regel',
              `<div class="bt-beeld">${tekening(q.soort)}</div>`
                + `<div class="tk"><b>${veilig(q.naam)}</b><span>`
                + `</span></div>`
            );
            const k = el('button', 'pil', 'Koppelen');
            k.dataset.focus = '';
            k.addEventListener('click', () => {
              if (!staat.bluetooth.koppelt) zeg('bluetooth', { wat: 'koppel', id: q.id });
            });
            c.append(k);
            vak.set(q.id, c);
            lijst.append(c);
          }
          const bezig = b.koppelt === q.id;
          c.classList.toggle('bezig', bezig);
          c.lastChild.textContent = bezig ? 'Koppelen…' : 'Koppelen';
          c.lastChild.disabled = !!b.koppelt;
          c.lastChild.classList.toggle('hoofd', past(q) === 2);
          c.querySelector('span').textContent = bezig
            ? 'Even geduld, dit duurt een paar tellen'
            : 'Klaar om te koppelen';
        }
        g.forEach((q, i) => {
          const c = vak.get(q.id);
          if (lijst.children[i] !== c) lijst.insertBefore(c, lijst.children[i]);
        });
        zoek.lastChild.textContent = b.radio !== 'aan'
          ? 'Bluetooth staat uit.'
          : g.length
          ? 'Staat jouw apparaat er niet bij? Ik zoek nog even door.'
          : 'Ik zoek naar apparaten in de koppelstand…';
        if (p.x !== undefined && p.el.offsetHeight !== p.h) this.meet(p);
        if (!this.doel && document.body.classList.contains('knoppen')) this.eerste();
      };
      staat.bluetooth = { ...staat.bluetooth, gelukt: null, koppelFout: null };
      ververs();
      p.uit.push(kijk('bluetooth', ververs));
      zeg('bluetooth', { wat: 'kijk', waarde: true });
      zeg('bluetooth', { wat: 'zoek', waarde: true });
    }, bijSluiten: () => {
      zeg('bluetooth', { wat: 'zoek', waarde: false });
      zeg('bluetooth', { wat: 'kijk', waarde: false });
    }
  });
};
