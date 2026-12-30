// Snel: geluid, delen met je iPhone, WhatsApp en Mullvad. Plus de schijfopschoner bij Schijven.
import { el, veilig, wek } from './motor.js';
import { icoon } from './iconen.js';
import { zeg, op } from './brug.js';
import { staat, kijk, meld, Schakelaar, stil, grootte } from './blokken.js';
import { Panelen } from './panelen.js';

for (const t of ['geluid', 'delen', 'opschonen', 'snel'])
  op(t, m => {
    staat[t] = m;
    meld(t);
  });

const pil = (naam, f, klasse = '') => {
  const b = el('button', 'pil ' + klasse, naam);
  b.dataset.focus = '';
  b.addEventListener('click', e => {
    e.stopPropagation();
    f(b);
  });
  return stil(b);
};

const regel = (waar, titel, uitleg, ...rechts) => {
  const k = el(
    'div',
    'kaartje',
    `<div class="tk"><b>${veilig(titel)}</b>${uitleg ? `<span>${veilig(uitleg)}</span>` : ''}</div>`
  );
  k.append(...rechts);
  waar.append(k);
  return k;
};

const klein = b => b < 1073741824 ? Math.round(b / 1048576) + ' MB' : grootte(b);

// Een paneel dat zich opnieuw tekent zodra het programma nieuwe gegevens stuurt
function venster(panelen, titel, soort, vul, bijSluiten) {
  panelen.toon({ titel, breed: 660, bijSluiten, bouw: (l, p) => {
    const g = el('div', 'instel rol');
    l.append(g);
    const teken = () => {
      const boven = g.scrollTop;
      g.innerHTML = '';
      if (staat[soort]) vul(g, staat[soort], teken); else g.append(el('div', 'p-uitleg', 'Even kijken…'));
      g.scrollTop = boven;
      if (p.x !== undefined) panelen.meet(p);
      wek();
    };
    staat[soort] = null;
    teken();
    p.uit.push(kijk(soort, teken));
  } });
}

Object.assign(Panelen.prototype, {
  geluid() {
    venster(this, 'Geluid', 'geluid', (g, m) => {
      const zet = (wat, id, waarde) => zeg('geluid', { wat, id, waarde });
      regel(
        g,
        'Altijd dit apparaat',
        'Gaat je controller aan, dan blijft het geluid waar het was',
        new Schakelaar(m.vast, v => zet('vast', '', v)).el
      );
      for (const [kop, lijst, kies] of [['Uitgang', m.uit, true], ['Microfoon', m.in, false]]) {
        g.append(el('div', 'kop', kop));
        for (const u of [...lijst].sort((a, b) => b.zichtbaar - a.zichtbaar)) {
          const knoppen = [];
          if (kies && u.zichtbaar)
            knoppen.push(pil(u.aan ? 'In gebruik' : 'Gebruik', () => zet('kies', u.id), u.aan ? 'hoofd' : ''));
          knoppen.push(pil(u.zichtbaar ? 'Verberg' : 'Terugzetten', () => zet('toon', u.id, !u.zichtbaar)));
          regel(
            g,
            u.bij || u.naam,
            u.bij ? u.naam + (u.zichtbaar ? '' : ' · verborgen') : '',
            ...knoppen
          ).classList.toggle('flauw', !u.zichtbaar);
        }
      }
    });
    zeg('geluid', { wat: 'lees' });
  },
  delen() {
    venster(this, 'Delen met iPhone of Mac', 'delen', (g, m) => {
      if (!m.url) {
        g.append(el('div', 'p-uitleg', 'Geen netwerk gevonden. Zit deze pc op je wifi of netwerkkabel?'));
        return;
      }
      const n = m.qr.length + 8;
      const q = el(
        'div',
        'qr',
        `<svg viewBox="0 0 ${n} ${n}" shape-rendering="crispEdges">`
          + `<rect width="${n}" height="${n}" fill="#fff"/>`
          + `<path fill="#000" d="${m.qr.map((r, y) => [...r].map((c, x) => c === '1' ? `M${x + 4} ${y + 4}h1v1h-1z` : '').join('')).join('')}`
          + `"/></svg>`
      );
      g.append(
        q,
        el(
          'div',
          'p-uitleg',
          `Richt de camera van je iPhone op de code. Zelfde wifi als deze pc.<br>`
            + `<small>${veilig(m.url)}</small><br><small>Vraagt Windows of DIXOS op het netwerk `
            + `mag, kies dan Toestaan.</small>`
        )
      );
      regel(
        g,
        'Map voor delen',
        m.map + ' · zet hier neer wat naar je telefoon moet',
        pil('Openen', () => zeg('delen', { wat: 'map' }))
      );
    }, () => zeg('delen', { wat: 'uit' }));
    zeg('delen', { wat: 'aan' });
  },
  opschonen() {
    const keuze = new Map();
    let zeker = false, bezig = false, laatste = null;
    venster(this, 'Schijven opschonen', 'opschonen', (g, m, teken) => {
      if (m !== laatste) {
        laatste = m;
        bezig = false;
        zeker = false;
      }
      for (const s of m.lijst)
        if (!keuze.has(s.id)) keuze.set(s.id, s.aan);
      const som = m.lijst.filter(s => keuze.get(s.id)).reduce((a, s) => a + s.maat, 0),
        alles = m.lijst.reduce((a, s) => a + s.maat, 0);
      g.append(el(
        'div',
        'p-uitleg',
        (m.gewist >= 0
          ? `<b>${klein(m.gewist)} vrijgemaakt.</b><br>`
          : '') + `Je kunt hier maximaal <b>${klein(alles)}</b> besparen.`
      ));
      for (const s of m.lijst)
        regel(g, s.naam + '  ·  ' + klein(s.maat), s.uitleg, new Schakelaar(keuze.get(s.id), v => {
          keuze.set(s.id, v);
          zeker = false;
          teken();
        }).el);
      const k = pil(
        bezig ? 'Bezig…' : zeker ? `Zeker weten? ${klein(som)} definitief wissen` : `Wis ${klein(som)}`,
        () => {
          if (bezig || !som) return;
          if (!zeker) {
            zeker = true;
            teken();
            return;
          }
          bezig = true;
          teken();
          zeg('opschonen', { wat: 'wis', id: m.lijst.filter(s => keuze.get(s.id)).map(s => s.id).join(',') });
        },
        'hoofd'
      );
      const r = el('div', 'rijtje');
      r.append(k);
      g.append(r);
    });
    zeg('opschonen', { wat: 'meet' });
  }
});

// De rij met vier knoppen op het tweede scherm
export class Snel {
  constructor({ panelen }) {
    this.el = el('div', 'b-snel');
    const maak = (ic, naam, f) => {
      const b = el('button', 'snelknop', `${icoon(ic)}<span>${naam}</span>`);
      b.dataset.focus = '';
      b.addEventListener('click', f);
      this.el.append(stil(b));
      return b;
    };
    maak('noot', 'Geluid', () => staat.opMac ? zeg('snel', { wat: 'geluid' }) : panelen.geluid());
    maak('op', staat.opMac ? 'AirDrop' : 'Delen', () => staat.opMac ? zeg('snel', { wat: 'airdrop' }) : panelen.delen());
    maak('praat', 'WhatsApp', () => zeg('snel', { wat: 'whatsapp' }));
    maak('grafiek', 'Revolut', () => zeg('snel', { wat: 'revolut' }));
    const mv = maak('schild', 'Mullvad', () => zeg('snel', { wat: 'mullvad' }));
    const toon = () => {
      const s = staat.snel && staat.snel.mullvad;
      mv.classList.toggle('aan', s === 'aan');
      mv.querySelector('span').textContent = s === 'aan' ? 'Mullvad aan' : 'Mullvad';
    };
    this.weg = kijk('snel', toon);
    toon();
    zeg('snel', { wat: 'lees' });
  }

  sluit() { this.weg(); }
}
