// Je Mac op deze pc, en deze pc op je Mac: de knop rechtsboven en het paneel erachter. Het zoeken, koppelen en openen
// doet het programma zelf (Mac.cs).
import { el, veilig } from './motor.js';
import { icoon } from './iconen.js';
import { zeg, op } from './brug.js';
import { staat, kijk, meld, Schakelaar } from './blokken.js';
import { Panelen, meldKort } from './panelen.js';

staat.mac = {
  kijker: null,
  deler: false,
  logo: false,
  gezocht: false,
  macs: [],
  stand: 'klaar',
  koppel: null,
  fout: '',
  pc: { vragen: [] }
};

op('mac', m => {
  staat.mac = m;
  meld('mac');
});

const alg = () => staat.inst.algemeen, bewaar = () => zeg('bewaar', { inst: staat.inst });

// De knop staat er zodra er een Mac te zien is, of als je dit al gebruikt
export const macEr = () => staat.mac.macs.length > 0 || staat.mac.kijker || !!alg().mac;
export const macTeken = () => staat.mac.logo ? '<img class="mac-logo" src="iconen/Apple.svg" alt="">' : icoon('laptop');

// Welke Mac? De gekozen of laatst gebruikte, anders een die al gekoppeld is. Zijn er meer (van huisgenoten
// bijvoorbeeld) en is het niet zeker, dan kies je zelf
const zelfde = (m, v) => !!v && (!!m.id && m.id === v.id || m.naam === v.naam),
  eerder = () => !!(alg().mac && alg().mac.open);

export function deMac() {
  const l = staat.mac.macs, v = alg().mac, een = f => {
    const k = l.filter(f);
    return k.length === 1 ? k[0] : null;
  };
  return l.find(m => zelfde(m, v)) || l.find(m => m.gekoppeld) || (v ? null : een(m => m.deelt) || een(() => true));
}

export const macKlaar = () => {
  const m = deMac();
  return !!m && m.deelt && m.gekoppeld;
};

const heet = m => m && !/book/i.test(m.model + m.naam) ? 'Mac' : 'MacBook';

// "M1 MacBook Pro van (naam)" wordt "M1 MacBook Pro"
const kort = m => {
  const n = (m.naam || '').replace(/\s+(van|de|di|von)\s+\S+(\s+\S+)?$/i, '').replace(/^\S+[’'`]s\s+/i, '');
  return n || 'Je Mac';
};

const LAPTOP = `<svg class="m-beeld" viewBox="0 0 340 212"><defs>
<linearGradient id="mDek" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e9edf3"/><stop offset=".45" stop-color="#b9c2cf"/><stop offset="1" stop-color="#7d8797"/></linearGradient>
<linearGradient id="mRand" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8d97a6"/><stop offset="1" stop-color="#4c5563"/></linearGradient>
<linearGradient id="mLucht" x1="0" y1="0" x2="1" y2="1"><stop offset="0" class="k1"/><stop offset="1" class="k2"/></linearGradient>
<radialGradient id="mGloed" cx=".5" cy=".5" r=".5"><stop offset="0" stop-color="#fff" stop-opacity=".75"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></radialGradient><clipPath id="mVak"><path d="M52 24a7 7 0 0 1 7-7h222a7 7 0 0 1 7 7v139H52Z"/></clipPath></defs>
<path d="M42 21A14 14 0 0 1 56 7h228a14 14 0 0 1 14 14v154H42Z" fill="url(#mRand)"/><path d="M44 21A12 12 0 0 1 56 9h228a12 12 0 0 1 12 12v153H44Z" fill="#07090d"/>
<g clip-path="url(#mVak)" class="m-scherm"><rect x="52" y="17" width="236" height="147" fill="url(#mLucht)"/><circle cx="118" cy="150" r="96" fill="url(#mGloed)" opacity=".5"/><circle cx="262" cy="34" r="80" fill="url(#mGloed)" opacity=".32"/><path d="M40 138c52-46 92-6 138-34s72-40 124-26v90H40Z" fill="#fff" opacity=".16"/><path d="M40 158c60-34 104 0 152-18s70-22 110-12v40H40Z" fill="#fff" opacity=".2"/><rect x="52" y="17" width="236" height="9" fill="#000" opacity=".22"/><rect x="120" y="148" width="100" height="12" rx="4.500" fill="#fff" opacity=".34"/><g fill="#fff" opacity=".92"><rect x="125" y="150.500" width="7" height="7" rx="2"/><rect x="136" y="150.500" width="7" height="7" rx="2"/><rect x="147" y="150.500" width="7" height="7" rx="2"/><rect x="158" y="150.500" width="7" height="7" rx="2"/><rect x="169" y="150.500" width="7" height="7" rx="2"/><rect x="180" y="150.500" width="7" height="7" rx="2"/><rect x="191" y="150.500" width="7" height="7" rx="2"/><rect x="202" y="150.500" width="7" height="7" rx="2"/></g></g>
<path d="M150 17h40v5a4 4 0 0 1-4 4h-32a4 4 0 0 1-4-4Z" fill="#07090d"/><path d="M8 175h324v5c0 9-9 15-20 15H28c-11 0-20-6-20-15Z" fill="url(#mDek)"/><path d="M8 175h324v2H8Z" fill="#fff" opacity=".55"/><path d="M141 175h58v2.500a5 5 0 0 1-5 5h-48a5 5 0 0 1-5-5Z" fill="#6d7787"/></svg>`;

// Waar je op je Mac moet zijn. De korte adressen zijn de officiële pagina's van de makers
const SUNSHINE = 'github.com/LizardByte/Sunshine/releases/latest', MOONLIGHT = 'moonlight-stream.org';

const intel = m =>
  /^(MacBookPro(\d|1[0-6])|MacBookAir\d|MacBook\d+|Macmini[1-8]|iMac(Pro)?(\d|1\d|20)|MacPro\d),/.test(m.model || '');

const lijst = s => `<ol>${s.map(x => `<li><span>${x}</span></li>`).join('')}</ol>`;
const cijfers = c => `<div class="m-code">${[...c].map(x => `<b>${x}</b>`).join('')}</div>`;

Panelen.prototype.mac = function () {
  let s1 = '', s2 = '', sw;
  let naam = heet(deMac()), kiezen = false;
  this.toon({
    titel: naam, breed: 860, klasse: 'p-mac', bouw: (l, p) => {
      const kaart = el(
        'div',
        'm-kaart',
        `<div class="m-links">${LAPTOP}<i class="draai"></i></div><div class="m-rechts"></div>`
      ),
        r = kaart.lastChild,
        gids = el('div', 'm-gids'),
        pc = el('div', 'kaartje m-pc'),
        kop = el('div', 'm-pckop'),
        t = el('div', 'tk'),
        lijf = el('div', 'm-pclijf');
      l.append(kaart, gids, pc);
      sw = new Schakelaar(false, a => {
        alg().pcdelen = a;
        bewaar();
        zeg('mac', { wat: 'delen', waarde: a });
        s2 = '';
        setTimeout(ververs, 30);
      }, 'Deze pc delen');
      kop.append(el('div', 'm-ic', icoon('scherm')), t, sw.el);
      pc.append(kop, lijf);
      const druk = (tekst, f, soort = '') => {
        const b = el('button', 'pil ' + soort, tekst);
        b.dataset.focus = '';
        b.addEventListener('click', f);
        return b;
      };
      const site = u => () => zeg('open', { soort: 'site', doel: 'https://' + u });
      const pas = () => {
        if (p.x === undefined) return;
        this.meet(p);
        if (document.body.classList.contains('knoppen') && (!this.doel || !this.doel.isConnected)) this.eerste();
      };

      // Wat je één keer op de Mac doet
      const stappen = m =>
        lijst([
          `Ga op je ${naam} naar <b class="adres">${SUNSHINE}</b> en download onder <b>Assets</b> `
            + `het bestand <b>Sunshine-macOS-${m && intel(m) ? 'x86_64' : 'arm64'}.dmg</b>`
            + `${m ? '' : ' (heeft je Mac een Intel-chip, neem dan x86_64)'}.`,
          'Open het bestand, sleep <b>Sunshine</b> naar Apps en start het. Je Mac vraagt '
            + 'een paar keer om toestemming (scherm opnemen, bedienen, netwerk): zet dat steeds '
            + 'aan.'
        ])
          + `<div class="bt-zoek"><i class="draai"></i><span>Zodra Sunshine op je ${naam} `
          + `draait, gaat dit scherm vanzelf verder.</span>`
          + `</div>`;

      // Boven: de Mac
      const boven = () => {
        const q = staat.mac,
          m = deMac(),
          ken = m && (m.gekoppeld || eerder() && zelfde(m, alg().mac)),
          meer = q.macs.length > (m ? 1 : 0),
          w = q.kijker === false
            ? 'programma'
            : q.stand !== 'klaar'
            ? q.stand
            : meer && !q.koppel && (kiezen || !m && !alg().mac)
            ? 'kies'
            : !m
            ? (q.gezocht ? 'weg' : 'zoekt')
            : !m.deelt
            ? (ken ? 'dicht' : 'uitleg')
            : q.koppel
            ? 'code'
            : !m.gekoppeld
            ? 'koppel'
            : 'klaar',
          nu = [
            w,
            m && m.naam,
            q.fout,
            q.koppel && q.koppel.code,
            meer,
            w === 'kies' && q.macs.map(x => x.naam).join()
          ].join('|');
        if (nu === s1) return;
        const was = s1.split('|')[0];
        s1 = nu;
        if (was === 'open' && w === 'klaar' && !q.fout) {
          this.sluit();
          return;
        }
        naam = heet(m);
        const titel = m && (meer || !m.gekoppeld ? m.naam : kort(m)),
          ander = (soort = 'stil') => druk('Andere Mac', () => {
            kiezen = true;
            ververs();
          }, soort);
        kaart.className = 'm-kaart w-' + w;
        r.innerHTML = gids.innerHTML = '';
        const tekst = (h, u) => r.append(el('h3', '', veilig(h)), el('p', 'p-uitleg', u)), knoppen = (...k) => {
          const v = el('div', 'rijtje');
          v.append(...k);
          r.append(v);
        };
        if (w === 'programma') {
          tekst(
            'Eerst een klein programma',
            `Om je ${naam} hier te zien is <b>Moonlight</b> nodig. Dat is gratis. Installeer `
              + `het op deze pc en start DIXOS daarna opnieuw.`
          );
          knoppen(druk('Naar de website', site(MOONLIGHT), 'hoofd'));
        }
        else if (w === 'kies') {
          tekst('Welke is van jou?', 'Er zijn meer Macs op je wifi. DIXOS onthoudt je keuze.');
          knoppen(...q.macs.map(x => druk(veilig(x.naam), () => {
            if (!zelfde(x, alg().mac)) alg().mac = { id: x.id || '', naam: x.naam };
            bewaar();
            kiezen = false;
            ververs();
          })));
          r.lastChild.classList.add('m-keuze');
        }
        else if (w === 'zoekt')
          tekst(`Je ${naam} wordt gezocht…`, 'Dit duurt een paar tellen.');
        else if (w === 'weg') {
          tekst(
            `Geen ${naam} te zien`,
            `Klap je ${naam} open en zorg dat hij op dezelfde wifi zit. Hij verschijnt hier dan vanzelf.`
          );
          if (meer) knoppen(ander());
          if (!eerder()) gids.innerHTML = stappen(null);
        }
        else if (w === 'dicht') {
          tekst(
            titel,
            `Gevonden, maar Sunshine staat daar niet aan. Open op je ${naam} <b>Sunshine</b> `
              + `bij je apps, dan gaat dit scherm vanzelf verder.<br>`
              + `<br>Altijd klaar laten staan? Zet Sunshine op je ${naam} bij Systeeminstellingen, `
              + `Algemeen, <b>Inlogonderdelen</b>.`
          );
          if (meer) knoppen(ander());
        }
        else if (w === 'uitleg') {
          tekst(
            titel,
            `Gevonden! Je ${naam} moet nog één keer worden klaargezet. Dat duurt een paar `
              + `minuten, en daarna is één klik genoeg.${alg().mac || meer ? '' : `<br><br>Is dit niet jouw ${naam}? Klap die van jou open, dan verschijnt hij hier ook.`}`
          );
          if (meer) knoppen(ander());
          gids.innerHTML = stappen(m);
        }
        else if (w === 'koppel') {
          tekst(titel, `Sunshine draait. Nu nog één keer koppelen, zodat alleen deze pc je ${naam} kan openen.`);
          knoppen(
            druk('Koppelen', () => zeg('mac', { wat: 'koppel', id: m.id }), 'hoofd groot'),
            ...(meer ? [ander()] : [])
          );
        }
        else if (w === 'code') {
          tekst('Typ deze code', `Typ hem op je ${naam}, in Sunshine. Hieronder staat waar.`);
          r.append(el('div', '', cijfers(q.koppel.code)));
          knoppen(druk('Stoppen', () => zeg('mac', { wat: 'stop' })));
          gids.innerHTML = lijst([
            `Klik op je ${naam} in de menubalk op het zonnetje en dan op <b>Open Sunshine</b>. `
              + `Zegt Safari dat de verbinding niet privé is? Klik op <b>Toon details</b> en `
              + `op <b>bezoek deze website</b>: dat is je eigen Mac.`,
            'Kies de eerste keer een naam en wachtwoord, bewaar ze, en log daarmee in.',
            'Klik bovenin op <b>PIN</b>. Typ daar de code, geef deze pc een naam en klik op <b>Send</b>.'
          ]);
        }
        else if (w === 'klaar') {
          tekst(
            titel,
            `${eerder() ? '' : `De eerste keer vraagt je ${naam} of Sunshine hem mag bedienen: zet dat aan. `}`
              + `Terug naar je pc: ga met je muis naast het beeld, of druk op <b>Ctrl + Alt `
              + `+ Shift + Q</b>.`
          );
          knoppen(druk('Openen', () => {
            alg().mac = { id: m.id, naam: m.naam, open: true };
            bewaar();
            zeg('mac', { wat: 'open', id: m.id });
          }, 'hoofd groot'), ...(q.macs.some(x => x !== m && x.deelt) ? [ander()] : []));
        }
        else if (w === 'verbinden') {
          tekst('Verbinden…', `Je ${naam} verschijnt zo op je scherm.`);
          knoppen(druk('Stoppen', () => zeg('mac', { wat: 'stop' })));
        }
        else if (w === 'open') {
          tekst(`Je ${naam} staat open`, 'Hij staat achter dit scherm klaar.');
          knoppen(
            druk('Verdergaan', () => zeg('mac', { wat: 'verder' }), 'hoofd groot'),
            druk('Afsluiten', () => zeg('mac', { wat: 'terug' }))
          );
        }
        if (q.fout) r.insertBefore(el('div', 'bt-fout', veilig(q.fout)), r.children[2] || null);
        gids.style.display = gids.innerHTML ? '' : 'none';
        pas();
      };

      // Onder: deze pc op je Mac
      const onder = () => {
        const q = staat.mac.pc,
          er = staat.mac.deler,
          wil = !!alg().pcdelen,
          al = alg().pcOp,
          vraag = (q.vragen || [])[0];
        sw.zet(wil && er);
        sw.el.style.display = er ? '' : 'none';
        if (q.gelukt && al !== q.gelukt) {
          alg().pcOp = q.gelukt;
          bewaar();
          meldKort('Gelukt! Je pc is gekoppeld');
          s2 = '';
        }
        const w = !er
          ? 'programma'
          : !wil
          ? 'uit'
          : q.fout && !q.aan
          ? 'fout'
          : !q.klaar
          ? 'start'
          : vraag
          ? 'code'
          : alg().pcOp && !this.nogEen
          ? 'klaar'
          : q.kan || !q.ingesteld
          ? 'uitleg'
          : 'opnieuw',
          nu = [w, q.fout, q.bezig, q.naam, vraag && vraag.id].join('|');
        if (nu === s2) return;
        const code = w === 'code' && s2.startsWith('code') && lijf.querySelector('input');
        s2 = nu;
        const pcn = veilig(q.naam || 'deze pc');
        t.innerHTML =
          `<b>Deze pc op je ${naam}</b><span>${{ programma: 'Hiervoor is het gratis programma Sunshine nodig.', uit: `Zet dit aan om je pc op je ${naam} te zien en te besturen.`, fout: veilig(q.fout), start: 'Even aanzetten… Dit duurt een halve minuut.', code: `Je ${naam} laat nu een code zien.`, uitleg: 'Aan. Nu nog één keer koppelen.', opnieuw: 'Aan. Koppel hieronder een apparaat.', klaar: `Aan. Open Moonlight op je ${naam} en klik op ${pcn}.` }[w]}`
            + `</span>`;
        if (code) {
          lijf.querySelector('.bt-fout').textContent = q.fout || '';
          code.disabled = !!q.bezig;
          return;
        }
        lijf.innerHTML = '';
        if (w === 'programma') {
          lijf.append(druk('Naar de website', site(SUNSHINE)));
        }
        else if (w === 'uitleg')
          lijf.append(el(
            'div',
            'm-gids',
            lijst([
              `Ga op je ${naam} naar <b class="adres">${MOONLIGHT}</b>. Download Moonlight `
                + `voor macOS en sleep het naar Apps.`,
              'Open Moonlight en klik op het tandwiel. Zet <b>Resolutie</b> op <b>Inheems</b> '
                + '(Native) en vink <b>Optimaliseer de muis voor remote desktop</b> aan.',
              `Ga terug en klik op <b>${pcn}</b>. Je krijgt een code te zien, en die typ je hier.`
            ])
              + `<div class="bt-fout">${veilig(q.fout || '')}</div>`
              + `<div class="bt-zoek"><i class="draai"></i><span>Zodra je ${naam} om een code `
              + `vraagt, verschijnt hier het invulvak.</span></div>`
          ));
        else if (w === 'code') {
          const v = el('div', 'm-invul', `<div class="bt-fout">${veilig(q.fout || '')}</div>`), i = el('input');
          i.maxLength = 4;
          i.inputMode = 'numeric';
          i.placeholder = '••••';
          i.dataset.focus = '';
          i.spellcheck = false;
          i.disabled = !!q.bezig;
          i.addEventListener('input', () => {
            i.value = i.value.replace(/\D/g, '');
            if (i.value.length === 4) {
              i.blur();
              zeg('mac', { wat: 'code', id: i.value });
            }
          });
          v.prepend(el('span', '', `Typ hier de code van je ${veilig(kort(vraag))}`), i);
          lijf.append(v);
          setTimeout(() => i.focus(), 60);
        }
        else if (w === 'opnieuw') {
          lijf.append(
            druk('Koppelen', () => zeg('mac', { wat: 'opnieuw' }), 'hoofd'),
            el('span', 'p-uitleg', 'Windows vraagt dan één keer om toestemming.')
          );
          if (q.fout) lijf.append(el('div', 'bt-fout', veilig(q.fout)));
        }
        else if (w === 'klaar')
          lijf.append(druk('Nog een apparaat koppelen', () => {
            this.nogEen = true;
            s2 = '';
            ververs();
          }, 'stil'));
        pas();
      };
      const ververs = () => {
        boven();
        onder();
      };
      ververs();
      p.uit.push(kijk('mac', ververs));
      zeg('mac', { wat: 'kijk', waarde: true });
    }, bijSluiten: () => {
      this.nogEen = false;
      zeg('mac', { wat: 'kijk', waarde: false });
    }
  });
};
