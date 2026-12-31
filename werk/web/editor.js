// Alles rond zelf indelen: de knoppen rechtsboven, DIXOLED, kantelen, kijkafstand en de extra widgets.
import { locale } from './taal.js';
import { el, klem, veilig } from './motor.js';
import { icoon } from './iconen.js';
import { op, zeg } from './brug.js';
import { staat, Blok, Schakelaar } from './blokken.js';
import { meldKort } from './panelen.js';

export const HDR_ZIN = 'Zet HDR uit om deze functie te ontgrendelen';
const algemeen = () => staat.inst.algemeen;
const bewaar = () => zeg('bewaar', { inst: staat.inst });

const knopje = (tekst, doen, klasse = '') => {
  const b = el('button', 'pil ' + klasse, tekst);
  b.dataset.focus = '';
  b.addEventListener('click', e => {
    e.stopPropagation();
    doen();
  });
  return b;
};

// ---- DIXOLED: minder fel, en na een poosje niets doen nog verder terug. Het beeld schuift af en toe een paar punten
// op ----
const OLED_STERKTE = [[.82, 'Licht'], [.68, 'Normaal'], [.52, 'Sterk']];
let oledKlok = 0, rustKlok = 0, stap = 0;

const wakker = () => {
  document.documentElement.classList.remove('rust');
  clearTimeout(rustKlok);
  if (document.documentElement.classList.contains('oled'))
    rustKlok = setTimeout(() => document.documentElement.classList.add('rust'), 120000);
};

addEventListener('pointermove', wakker);
addEventListener('pointerdown', wakker);
addEventListener('keydown', wakker);

export function oled() {
  if (!staat.inst) return;
  const a = algemeen(), r = document.documentElement, aan = !!a.oled;
  r.classList.toggle('oled', aan);
  r.style.setProperty('--dim', a.oledSterkte || .68);
  clearInterval(oledKlok);
  document.body.style.translate = '';
  if (aan)
    oledKlok = setInterval(() => {
      const [x, y] = [[0, 0], [3, 1], [1, 3], [-3, 1], [-1, -3], [2, -2]][++stap % 6];
      document.body.style.translate = `${x}px ${y}px`;
    }, 60000);
  wakker();
}

export function oledPaneel(panelen) {
  panelen.toon({
    titel: 'DIXOLED', breed: 620, bouw: l => {
      const a = algemeen(), g = el('div', 'instel');
      const zet = () => {
        bewaar();
        oled();
      };
      const aan = el(
        'div',
        'kaartje',
        '<div class="tk"><b>Bescherming tegen inbranden</b>'
          + '<span>Minder fel, na 2 minuten niets doen nog donkerder, en het beeld schuift '
          + 'af en toe iets op.</span></div>'
      );
      aan.append(new Schakelaar(!!a.oled, v => {
        a.oled = v;
        zet();
      }).el);
      const sterkte = el('div', 'kaartje', '<div class="tk"><b>Hoeveel minder fel</b></div>'),
        keuze = el('div', 'keuze');
      for (const [waarde, naam] of OLED_STERKTE) {
        const b = el('button', (a.oledSterkte || .68) === waarde ? 'aan' : '', naam);
        b.dataset.focus = '';
        b.addEventListener('click', () => {
          for (const x of keuze.children) x.classList.toggle('aan', x === b);
          a.oledSterkte = waarde;
          zet();
        });
        keuze.append(b);
      }
      sterkte.append(keuze);
      g.append(
        aan,
        sterkte,
        el('div', 'p-uitleg', 'De balk en het dock van Seelen en je programma\'s vallen hier niet onder.')
      );
      l.append(g);
    }
  });
}

// ---- Kijkafstand: hoe scherp is je scherm van waar je zit, en welke schaal past daarbij ----
export function kijkafstandPaneel(panelen) {
  panelen.toon({
    titel: 'Kijkafstand', breed: 660, bouw: l => {
      const a = algemeen(),
        punten = [Math.round(innerWidth * devicePixelRatio), Math.round(innerHeight * devicePixelRatio)];
      let afstand = a.afstand || 70, inch = a.inch || 24;
      const uit = el('div', 'instel'), schuif = el('div', 'rijtje vol'), maat = el('div', 'rijtje');
      const toon = el('b', 'afstand'), inchTekst = el('b', 'afstand');
      const reken = () => {
        const diagonaal = Math.hypot(...punten), ppi = diagonaal / inch, breedte = punten[0] / ppi * 2.54;
        const graden = 2 * Math.atan(breedte / 2 / afstand) * 180 / Math.PI, perGraad = punten[0] / graden;
        const schaal = klem(Math.round(ppi * afstand / (96 * 71) * 4) / 4, 1, 2.5);
        const scherp = perGraad >= 58
          ? 'Je ziet geen losse beeldpunten.'
          : perGraad >= 40
          ? 'Scherp genoeg voor bijna alles.'
          : 'Je zit dichtbij: tekst kan er korrelig uitzien.';
        toon.textContent = afstand + ' cm';
        inchTekst.textContent = inch + ' inch';
        uit.innerHTML = `<div class="kaartje"><div class="tk"><b>Resolutie: ${punten[0]} × ${punten[1]}</b>`
          + `<span>Houd de eigen resolutie van het scherm, die is het scherpst. ${scherp}</span>`
          + `</div></div>`
          +
          `<div class="kaartje"><div class="tk"><b>Aanbevolen schaal in Windows: ${schaal * 100}%</b>`
          + `<span>Zo blijft tekst op deze afstand goed leesbaar.</span>`
          + `</div></div>`;
      };
      const stapje = (tekst, doen) => knopje(tekst, () => {
        doen();
        a.afstand = afstand;
        a.inch = inch;
        bewaar();
        reken();
      });
      schuif.append(
        el('span', '', 'Afstand tot je scherm'),
        stapje('−', () => afstand = klem(afstand - 5, 30, 200)),
        toon,
        stapje('+', () => afstand = klem(afstand + 5, 30, 200))
      );
      maat.append(
        el('span', '', 'Schermmaat'),
        stapje('−', () => inch = klem(inch - 1, 13, 65)),
        inchTekst,
        stapje('+', () => inch = klem(inch + 1, 13, 65))
      );
      const knoppen = el('div', 'rijtje');
      knoppen.append(knopje(staat.opMac ? 'Beeldscherminstellingen' : 'Windows-scherminstellingen', () =>
        zeg('open', { soort: 'site', doel: 'ms-settings:display', naam: 'Scherm' })));
      l.append(schuif, maat, uit, knoppen);
      reken();
    }
  });
}

// ---- Knoppen rechtsboven op het tweede scherm ----
export function gereedschap(dash) {
  const balk = el('div');
  balk.id = 'p-gereedschap';
  const knoppen = [
    ['maan', 'DIXOLED: tegen inbranden', () => oledPaneel(dash.panelen)],
    ['draaien', 'Kantelen', () => zeg('draai', { wat: 'draai' })],
    ['oog', 'Kijkafstand', () => kijkafstandPaneel(dash.panelen)],
    ['potlood', 'Indelen', () => dash.zetBewerken(!dash.bewerken)],
    ['regel', 'Instellingen', () => dash.aanpassen()]
  ];
  for (const [teken, naam, doen] of knoppen) {
    const b = el('button', '', icoon(teken));
    b.title = naam;
    b.addEventListener('click', doen);
    balk.append(b);
  }
  document.getElementById('p-knop').replaceWith(balk);
  op('draai', m => {
    let over = m.over;
    const p = dash.panelen.toon({
      titel: 'Blijft het zo?', breed: 520, bouw: l => {
        const tekst = el('div', 'p-uitleg'), r = el('div', 'rijtje');
        const zet = () => tekst.textContent = `Zonder antwoord gaat het beeld over ${over} seconden terug.`;
        zet();
        r.append(knopje('Houden', () => {
          zeg('draai', { wat: 'houd' });
          clearInterval(t);
          dash.panelen.sluit();
        }, 'hoofd'), knopje('Terug', () => {
          zeg('draai', { wat: 'terug' });
          clearInterval(t);
          dash.panelen.sluit();
        }));
        l.append(tekst, r);
        const t = setInterval(() => {
          if (--over <= 0) {
            clearInterval(t);
            dash.panelen.sluit();
          } else zet();
        }, 1000);
      }
    });
    return p;
  });
}

// ---- Extra widgets ----
export class Timer extends Blok {
  constructor() {
    super('b-timer breed');
    this.tijd = el('div', 't-tijd', '00:00');
    const r = el('div', 'rijtje');
    for (const min of [5, 10, 25]) r.append(knopje(min + ' min', () => this.start(min)));
    r.append(knopje('Stop', () => this.start(0)));
    this.el.append(el('div', 'kop', 'Timer'), this.tijd, r);
    this.klok = setInterval(() => this.tik(), 500);
    this.tik();
  }

  start(min) {
    algemeen().timerTot = min ? Date.now() + min * 60000 : 0;
    bewaar();
    this.tik();
  }

  tik() {
    const tot = (staat.inst && algemeen().timerTot) || 0, over = Math.max(0, Math.ceil((tot - Date.now()) / 1000));
    this.tijd.textContent = String(Math.floor(over / 60)).padStart(2, '0') + ':' + String(over % 60).padStart(2, '0');
    if (tot && !over) {
      algemeen().timerTot = 0;
      bewaar();
      meldKort('De timer is afgelopen');
      this.el.classList.add('klaar');
      setTimeout(() => this.el.classList.remove('klaar'), 8000);
    }
  }

  sluit() {
    super.sluit();
    clearInterval(this.klok);
  }
}

export class Notitie extends Blok {
  constructor() {
    super('b-notitie breed');
    const vak = el('textarea');
    vak.placeholder = 'Typ hier een notitie';
    vak.spellcheck = false;
    vak.value = algemeen().notitie || '';
    let t = 0;
    vak.addEventListener('input', () => {
      clearTimeout(t);
      t = setTimeout(() => {
        algemeen().notitie = vak.value;
        bewaar();
      }, 600);
    });
    this.el.append(el('div', 'kop', 'Notitie'), vak);
  }
}

export class Kalender extends Blok {
  constructor() {
    super('b-kalender breed');
    this.klok = setInterval(() => this.toon(), 60000);
    this.toon();
  }

  toon() {
    const nu = new Date(), dag = nu.toDateString();
    if (this.dag === dag) return;
    this.dag = dag;
    const eerste = new Date(nu.getFullYear(), nu.getMonth(), 1),
      leeg = (eerste.getDay() + 6) % 7,
      dagen = new Date(nu.getFullYear(), nu.getMonth() + 1, 0).getDate();
    const vakjes = ['ma', 'di', 'wo', 'do', 'vr', 'za', 'zo'].map(d => `<i>${d}</i>`);
    for (let i = 0; i < leeg; i++) vakjes.push('<span></span>');
    for (let d = 1; d <= dagen; d++) vakjes.push(`<span class="${d === nu.getDate() ? 'vandaag' : ''}">${d}</span>`);
    this.el.innerHTML =
      `<div class="kop">${veilig(nu.toLocaleDateString(locale(), { month: 'long', year: 'numeric' }))}</div>`
        + `<div class="k-raster">${vakjes.join('')}</div>`;
  }

  sluit() {
    super.sluit();
    clearInterval(this.klok);
  }
}
