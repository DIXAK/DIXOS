// Panelen en menu's die boven het scherm zweven, met bediening voor muis, toetsenbord en controller.
import { Veer, klem, el, veilig, wek } from './motor.js';
import { icoon } from './iconen.js';
import { zeg, op } from './brug.js';
import {
  staat,
  kijk,
  Schuif,
  Schakelaar,
  Muziek,
  knop,
  lampZin,
  zetKamer,
  zetHelder,
  zetStand,
  STANDEN,
  schermNaam,
  opSlot
} from './blokken.js';
import { HDR_ZIN } from './editor.js';
import { nieuwId } from './tegels.js';

// Een kaartje met titel, uitleg en bediening, onderaan in g
function kaartje(g, titel, uitleg, ...bediening) {
  const k = el('div', 'kaartje', `<div class="tk"><b>${titel}</b>${uitleg ? `<span>${uitleg}</span>` : ''}</div>`);
  k.append(...bediening);
  g.append(k);
  return k;
}

export class Panelen {
  constructor({ laag, maat }) {
    this.laag = laag;
    this.maat = maat;
    this.stapel = [];
    this.v = new Veer(0, .46, .8, .0008);
    this.weggaand = [];
    this.menuEl = null;
    this.doel = null;
    laag.addEventListener('pointerdown', e => {
      if (e.target === laag) {
        if (this.menuEl) this.sluitMenu(); else this.sluit();
      }
    });
  }

  get top() { return this.stapel[this.stapel.length - 1] || null; }
  get open() { return !!this.top || !!this.menuEl; }

  toon({ titel, breed = 720, hoog = null, bouw, klasse = '', bijSluiten, kop }) {
    this.sluitMenu();
    const [W, H] = this.maat();
    const p = { el: el('div', 'paneel ' + klasse), v: new Veer(0, .46, .8, .0008), uit: [], bijSluiten };
    breed = Math.min(breed, W - 90);
    if (titel) {
      const k = el('div', 'p-kop', `<h2>${veilig(titel)}</h2>`);
      if (kop) kop(k, p);
      k.append(knop('kruis', 'Sluiten', () => this.sluit()));
      p.el.append(k);
      p.titel = k.querySelector('h2');
    }
    const lijf = el('div', 'p-lijf');
    p.el.append(lijf);
    p.lijf = lijf;
    p.el.style.width = breed + 'px';
    if (hoog) p.el.style.height = Math.min(hoog, H - 120) + 'px'; else p.el.style.maxHeight = (H - 120) + 'px';
    p.el.style.visibility = 'hidden';
    if (this.top) this.top.v.naar(0);
    this.stapel.push(p);
    this.laag.append(p.el);
    this.laag.style.pointerEvents = 'auto';
    bouw(lijf, p);
    this.meet(p);
    p.el.style.visibility = '';
    p.v.naar(1);
    this.v.naar(1);
    this.doel = null;
    if (document.body.classList.contains('knoppen')) this.eerste();
    return p;
  }

  meet(p) {
    const [W, H] = this.maat();
    p.w = p.el.offsetWidth;
    p.h = p.el.offsetHeight;
    p.x = (W - p.w) / 2;
    p.y = Math.max(50, (H - p.h) / 2);
    p.el.style.left = p.x + 'px';
    p.el.style.top = p.y + 'px';
    wek();
  }

  sluit() {
    if (this.menuEl) {
      this.sluitMenu();
      return;
    }
    const p = this.stapel.pop();
    if (!p) return;
    p.v.naar(0);
    this.weggaand.push(p);
    p.el.style.pointerEvents = 'none';
    for (const f of p.uit) f();
    if (p.bijSluiten) p.bijSluiten();
    this.doel = null;
    if (this.top) {
      this.top.v.naar(1);
      this.meet(this.top);
      if (document.body.classList.contains('knoppen')) this.eerste();
    } else {
      this.v.naar(0);
      this.laag.style.pointerEvents = 'none';
    }
    wek();
  }

  sluitAlles() {
    while (this.stapel.length || this.menuEl) this.sluit();
  }

  stap(dt) {
    let b = this.v.stap(dt);
    for (const p of [...this.stapel, ...this.weggaand])
      if (p.v.stap(dt)) b = true;
    this.weggaand = this.weggaand.filter(p => {
      if (p.v.stil && p.v.v === 0) {
        p.el.remove();
        return false;
      }
      return true;
    });
    return b;
  }

  teken(glas) {
    for (const p of [...this.weggaand, ...this.stapel]) {
      if (p.x === undefined) continue;
      if (p.el.offsetHeight !== p.h && p.v.d === 1) this.meet(p);
      const v = p.v.v, s = .9 + .1 * v, a = klem(v * 1.3, 0, 1), dy = (1 - v) * 34;
      p.el.style.transform = `translate3d(0,${dy.toFixed(2)}px,0) scale(${s.toFixed(4)})`;
      p.el.style.opacity = a.toFixed(3);
      p.el.style.pointerEvents = p === this.top ? 'auto' : 'none';
      const ax = p.x + p.w / 2, ay = p.y + p.h * .4 + dy, cy = p.y + p.h / 2 + dy;
      const my = ay + (cy - ay) * s;
      glas.vlak(ax - p.w / 2, my - p.h / 2, p.w, p.h, 44, {
        schaal: s,
        alfa: a,
        waas: .9,
        wit: .05,
        tint: .26,
        focus: .15
      });
    }
  }

  menu(x, y, regels) {
    this.sluitMenu();
    const m = this.menuEl = el('div', 'menu');
    m.style.cssText += 'background:rgba(26,32,44,.80);backdrop-filter:blur(30px) saturate(1.6);border-radius:22px;'
      + 'box-shadow:inset 0 0 0 1px rgba(255,255,255,.12),inset 0 1px 0 rgba(255,255,255,.2),0 '
      + '24px 60px rgba(0,0,0,.5)';
    for (const r of regels) {
      const b = el('button', r.rood ? 'rood' : '', icoon(r.icoon) + `<span>${veilig(r.naam)}</span>`);
      b.dataset.focus = '';
      b.addEventListener('click', () => {
        this.sluitMenu();
        r.op();
      });
      m.append(b);
    }
    this.laag.append(m);
    this.laag.style.pointerEvents = 'auto';
    const [W, H] = this.maat();
    m.style.left = Math.min(x, W - m.offsetWidth - 20) + 'px';
    m.style.top = Math.min(y, H - m.offsetHeight - 20) + 'px';
    m.animate([
      { opacity: 0, transform: 'scale(.88)' },
      { opacity: 1, transform: 'none' }
    ], { duration: 260, easing: 'cubic-bezier(.22,1,.36,1)' });
    this.doel = null;
    if (document.body.classList.contains('knoppen')) this.eerste();
  }

  sluitMenu() {
    if (!this.menuEl) return;
    const m = this.menuEl;
    this.menuEl = null;
    m.style.pointerEvents = 'none';
    m.animate([{ opacity: 1 }, { opacity: 0, transform: 'scale(.95)' }], { duration: 130 }).onfinish = () => m.remove();
    this.doel = null;
    if (!this.top) this.laag.style.pointerEvents = 'none';
  }

  // Bediening zonder muis
  get wortel() { return this.menuEl || (this.top && this.top.el); }

  lijst() {
    return this.wortel
      ? [...this.wortel.querySelectorAll('[data-focus]')].filter(e => e.offsetParent !== null
        || e.getClientRects().length)
      : [];
  }

  zetDoel(e) {
    if (this.doel) this.doel.classList.remove('doel');
    this.doel = e;
    if (e) {
      e.classList.add('doel');
      e.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    }
  }

  wisDoel() {
    if (this.doel) this.doel.classList.remove('doel');
    this.doel = null;
  }

  eerste() {
    const l = this.lijst(), lijf = this.top && !this.menuEl ? l.filter(e => this.top.lijf.contains(e)) : l;
    this.zetDoel(lijf[0] || l[0] || null);
  }

  knop(k) {
    if (k === 'terug') {
      this.sluit();
      return true;
    }
    if (!this.doel || !this.doel.isConnected) {
      this.eerste();
      if (!['ok'].includes(k)) return true;
    }
    const d = this.doel;
    if (!d) return true;
    if (k === 'ok') {
      if (d.schuif) return true;
      if (d.tagName === 'INPUT') d.focus(); else d.click();
      return true;
    }
    if (d.schuif
      && ((d.schuif.staand && (k === 'omhoog' || k === 'omlaag'))
        || (!d.schuif.staand && (k === 'links' || k === 'rechts')))) {
          d.schuif.schuif(k === 'omhoog' || k === 'rechts' ? d.schuif.stap : -d.schuif.stap);
          return true;
        }
    const richting = { links: [-1, 0], rechts: [1, 0], omhoog: [0, -1], omlaag: [0, 1] }[k];
    if (!richting) return false;
    const a = d.getBoundingClientRect(), ax = a.left + a.width / 2, ay = a.top + a.height / 2;
    let beste = null, laagste = 1e9;
    for (const e of this.lijst()) {
      if (e === d) continue;
      const b = e.getBoundingClientRect(), bx = b.left + b.width / 2, by = b.top + b.height / 2;
      const h = (bx - ax) * richting[0] + (by - ay) * richting[1];
      if (h < 6) continue;
      const over = richting[0]
        ? Math.max(0, Math.max(a.top, b.top) - Math.min(a.bottom, b.bottom))
        : Math.max(0, Math.max(a.left, b.left) - Math.min(a.right, b.right));
      const dwars = richting[0] ? Math.abs(by - ay) : Math.abs(bx - ax);
      const kosten = h + over * 3 + dwars * .35;
      if (kosten < laagste) {
        laagste = kosten;
        beste = e;
      }
    }
    if (beste) this.zetDoel(beste);
    return true;
  }

  // ---- Inhoud ----
  hdr() {
    zeg('hdr', { wat: 'lees' });
    this.toon({
      titel: 'HDR', breed: 620, bouw: (l, p) => {
        const g = el('div', 'instel');
        l.append(g);
        let beeld = '', schuiven = {};
        const regel = (t, s, ...r) => kaartje(g, t, s, ...r);
        const pil = (n, wat, kl = '') => {
          const b = el('button', 'pil ' + kl, n);
          b.dataset.focus = '';
          b.addEventListener('click', () => zeg('hdr', { wat }));
          return b;
        };
        const bouw = () => {
          const h = staat.hdr;
          const nu = h
            ? JSON.stringify([
              h.auto,
              h.kalibratie,
              Object.entries(h.schermen).map(([k, s]) => [k, s.naam, s.kan, s.aan])
            ])
            : '';
          if (nu === beeld) {
            if (h)
              for (const k in schuiven)
                if (h.schermen[k]) schuiven[k].zet(h.schermen[k].sdr);
            return;
          }
          beeld = nu;
          g.innerHTML = '';
          schuiven = {};
          if (!h) {
            g.append(el('div', 'p-uitleg', 'Je schermen worden gelezen…'));
            return;
          }
          for (const [k, s] of Object.entries(h.schermen)) {
            if (!s.kan) {
              regel(
                veilig(s.naam),
                'Dit scherm doet nu niet aan HDR. Ondersteunt het dat wel, zet HDR dan aan in '
                  + 'het menu van het scherm zelf.'
              );
              continue;
            }
            regel(
              veilig(s.naam),
              s.aan ? 'HDR staat aan' : 'HDR staat uit',
              new Schakelaar(s.aan, v => zeg('hdr', { wat: 'aan', scherm: k, waarde: v ? 1 : 0 })).el
            );
            if (s.aan) {
              const q = schuiven[k] = new Schuif({
                icoon: 'zon',
                naam: 'Gewone inhoud (SDR)',
                waarde: s.sdr,
                op: (w, klaar) => zeg('hdr', { wat: 'sdr', scherm: k, waarde: w, klaar })
              });
              g.append(q.el);
            }
          }
          regel(
            'Auto HDR',
            'Geeft gewone games ook HDR. Werkt vanaf de volgende keer dat je een game start.',
            new Schakelaar(h.auto, v => zeg('hdr', { wat: 'auto', waarde: v ? 1 : 0 })).el
          );
          const r = el('div', 'rijtje');
          r.append(
            pil(h.kalibratie ? 'HDR kalibreren' : 'Kalibratie-app ophalen', 'kalibreer', 'hoofd'),
            pil('Windows-instellingen', 'instellingen')
          );
          g.append(r);
          if (p.x !== undefined) this.meet(p);
        };
        bouw();
        p.uit.push(kijk('hdr', bouw));
      }
    });
  }

  muziek() {
    let m;
    this.toon({ breed: 480, bouw: (l, p) => {
      l.style.cssText = 'padding:0;position:relative;flex:none;height:690px;border-radius:44px;overflow:hidden';
      m = new Muziek({ vorm: 'groot' });
      l.append(m.el);
    }, bijSluiten: () => m.sluit() });
  }

  helder() {
    let s;
    const samen = () => staat.inst.algemeen.samen;
    this.toon({
      titel: 'Helderheid', breed: 560, bouw: (l, p) => {
        const v = el('div', 's2'), vak = {}, uitleg = el('p', 'uitleg');
        uitleg.style.display = 'none';
        s = {};
        for (const n of ['home', 'philips']) {
          const c = el('div', 'sch-vak');
          s[n] = new Schuif({
            staand: true,
            icoon: 'zon',
            waarde: staat.schermen[n],
            op: (w, k) => zetHelder(n, w, k)
          });
          c.append(s[n].el, el('span', '', schermNaam(n)));
          vak[n] = c;
          v.append(c);
        }
        l.append(v, uitleg);
        // Eén of twee schermen, en een duidelijke zin als een scherm niet antwoordt (bijvoorbeeld omdat het uit staat)
        const bij = () => {
          for (const n in s) s[n].slot(opSlot(n));
          const er = ['home', 'philips'].filter(n => staat.schermNamen[n]),
            stil = er.filter(n => !opSlot(n)).filter(n => staat.schermen[n] == null).map(schermNaam);
          for (const n in vak) {
            vak[n].style.display = er.includes(n) ? '' : 'none';
            vak[n].lastChild.textContent = schermNaam(n);
          }
          v.classList.toggle('een', er.length === 1);
          const t = er.some(opSlot)
            ? HDR_ZIN
            : stil.length
            ? `${stil.join(' en ')} ${stil.length > 1 ? 'geven' : 'geeft'} nu geen antwoord. `
              + `Staat het scherm zelf aan? Dan verschijnt de stand hier vanzelf.`
            : '';
          if (uitleg.textContent !== t) {
            uitleg.textContent = t;
            uitleg.style.display = t ? '' : 'none';
            if (p.x !== undefined) this.meet(p);
          }
        };
        bij();
        const r = el('div', 'rijtje vol');
        r.style.marginTop = '26px';
        const g = el('div', 'rijtje');
        for (const [n, a, b] of STANDEN) {
          const k = el('button', 'pil', n);
          k.dataset.focus = '';
          k.addEventListener('click', () => {
            zetStand(a, b);
            for (const q in s) s[q].dwing(staat.schermen[q]);
          });
          g.append(k);
        }
        const t = el('div', 'rijtje');
        const sw = new Schakelaar(samen(), a => {
          staat.inst.algemeen.samen = a;
          zeg('bewaar', { inst: staat.inst });
        });
        t.append(el('span', '', 'Samen'), sw.el);
        r.append(g, t);
        l.append(r);
        p.uit.push(kijk('schermen', () => {
          for (const q in s) s[q].zet(staat.schermen[q]);
          bij();
          vloeiend();
        }));
        // Kan een scherm vaker per seconde verversen dan hij nu doet, dan kun je dat hier aanzetten
        const vl = el('div', 'instel');
        vl.style.marginTop = '22px';
        let was = '', tel = 0;
        const vloeiend = () => {
          const h = staat.hz || {}, nu = JSON.stringify(h);
          if (nu === was) return;
          was = nu;
          clearInterval(tel);
          vl.innerHTML = '';
          for (const n of ['home', 'philips']) {
            const q = h[n];
            if (!q || !staat.schermNamen[n] || (!q.over && q.max < q.nu + 10)) continue;
            let over = q.over;
            const k = el('div', 'kaartje'),
              t = el('div', 'tk'),
              b = el('button', 'pil hoofd', over ? 'Houden' : `Naar ${q.max} Hz`);
            b.dataset.focus = '';
            const tekst = () => {
              t.innerHTML = over
                ? `<b>Ziet alles er goed uit?</b><span>Zo niet: over ${over} seconden gaat het terug.</span>`
                : `<b>${veilig(schermNaam(n))} kan vloeiender</b>`
                  + `<span>Nu ${q.nu} beelden per seconde, kan er ${q.max}.</span>`;
            };
            tekst();
            if (over)
              tel = setInterval(() => {
                over = Math.max(1, over - 1);
                tekst();
              }, 1000);
            b.addEventListener('click', () => {
              b.disabled = true;
              zeg('hz', { scherm: n, wat: q.over ? 'houd' : 'hoger' });
            });
            k.append(t, b);
            vl.append(k);
          }
          vl.style.display = vl.children.length ? '' : 'none';
          if (p.x !== undefined) this.meet(p);
        };
        l.append(vl);
        vloeiend();
        p.uit.push(() => clearInterval(tel));
      }, bijSluiten: () => {
        for (const q in s) s[q].weg();
      }
    });
  }

  energie() {
    this.toon({ titel: 'Tot straks', breed: 620, bouw: l => {
      const r = el('div', 'energie');
      for (const [w, n, i] of [
        ['slaap', 'Slaapstand', 'slaap'],
        ['opnieuw', 'Opnieuw starten', 'opnieuw'],
        ['uit', 'Uitzetten', 'uit']
      ]) {
        const b = el('button', '', `<i>${icoon(i)}</i><span>${n}</span>`);
        b.dataset.focus = '';
        b.addEventListener('click', () => {
          if (w !== 'slaap' && !b.classList.contains('zeker')) {
            for (const x of r.children) {
              x.classList.remove('zeker');
              x.lastChild.textContent = x.naam;
            }
            b.classList.add('zeker');
            b.lastChild.textContent = 'Zeker weten?';
            return;
          }
          this.sluitAlles();
          zeg('energie', { wat: w });
        });
        b.naam = n;
        r.append(b);
      }
      l.append(r);
    } });
  }

  lampen() {
    let schuiven = [], stand = '';
    const p = this.toon({
      titel: 'Lampen', breed: 940, bouw: (l, p) => {
        const ververs = () => {
          const h = staat.hue,
            nu = h.status === 'ok' ? 'ok:' + h.kamers.map(k => k.id + k.scenes.length).join() : h.status;
          if (nu !== stand) {
            stand = nu;
            for (const s of schuiven) s.weg();
            schuiven = [];
            l.innerHTML = '';
            p.kaarten = null;
            this.wisDoel();
            if (h.status === 'ok') {
              const r = el('div', 'kamers');
              p.kaarten = h.kamers.map(k => {
                const c = el('div', 'kaartje kamer'),
                  kop = el('div', 'l-kop'),
                  t = el('div', 'l-tekst'),
                  bol = el('div', 'l-bol', icoon('lamp'));
                const vind = () => staat.hue.kamers.find(x => x.id === k.id) || k;
                const sw = new Schakelaar(k.aan, a => {
                  zetKamer(vind(), { aan: a });
                  zeg('hue', { wat: 'aan', kamer: k.id, waarde: a });
                });
                kop.append(bol, t, sw.el);
                const s = new Schuif({ icoon: 'zon', waarde: k.helderheid, op: (v, klaar) => {
                  zetKamer(vind(), { helderheid: v });
                  zeg('hue', { wat: 'helder', kamer: k.id, waarde: v, klaar });
                } });
                schuiven.push(s);
                const sc = el('div', 'scenes');
                const sf = el('button', 'scene sfeer', 'Kleur van achtergrond');
                sf.dataset.focus = '';
                sf.addEventListener('click', () => {
                  zetKamer(vind(), { aan: true });
                  zeg('hue', { wat: 'sfeer', kamer: k.id });
                });
                sc.append(sf);
                for (const x of k.scenes.slice(0, 7)) {
                  const b = el('button', 'scene', veilig(x.naam));
                  b.dataset.focus = '';
                  b.addEventListener('click', () => {
                    zetKamer(vind(), { aan: true });
                    zeg('hue', { wat: 'scene', kamer: k.id, scene: x.id });
                  });
                  sc.append(b);
                }
                c.append(kop, s.el, sc);
                r.append(c);
                return { c, t, sw, s, bol, vind };
              });
              l.append(r);
              if (h.kamers.length > 1) {
                const v = el('div', 'rijtje vol');
                v.style.marginTop = '20px';
                const u = el('button', 'pil', 'Alles uit');
                u.dataset.focus = '';
                u.addEventListener('click', () => {
                  for (const k of staat.hue.kamers)
                    if (k.soort !== 'zone') {
                      zetKamer(k, { aan: false });
                      zeg('hue', { wat: 'aan', kamer: k.id, waarde: false });
                    }
                });
                v.append(el('span', 'p-uitleg', 'Bridge: ' + veilig(h.naam || 'Philips Hue')), u);
                l.append(v);
              }
            } else {
              const w = h.status === 'wachten';
              const c = el('div', 'koppel' + (w ? ' wachtend' : ''));
              c.append(el('div', 'bridge'));
              const t = el('div', 'p-uitleg');
              c.append(t);
              if (h.status === 'koppelen') {
                t.innerHTML = (h.uitleg ? `<b style="color:#fff">${veilig(h.uitleg)}</b><br>` : '')
                  + 'Je bridge is gevonden. Klik op Koppelen en druk daarna op de ronde knop boven '
                  + 'op de bridge.<br>De sleutel blijft op deze pc.';
                const b = el('button', 'pil hoofd', 'Koppelen');
                b.dataset.focus = '';
                b.addEventListener('click', () => zeg('hue', { wat: 'koppel' }));
                c.append(b);
              }
              else if (w)
                t.innerHTML = '<b style="color:#fff;font-size:20px">Druk nu op de ronde knop van je bridge</b>'
                  + '<br>Dat kan nog <span id="hue-over"></span> seconden.';
              else {
                t.textContent = h.status === 'zoeken'
                  ? 'Je bridge wordt gezocht…'
                  : h.uitleg || 'Er is geen Hue-bridge gevonden. Staat hij aan en hangt hij aan je router?';
                if (h.status !== 'zoeken') {
                  const b = el('button', 'pil', 'Opnieuw zoeken');
                  b.dataset.focus = '';
                  b.addEventListener('click', () => zeg('hue', { wat: 'zoek' }));
                  c.append(b);
                }
              }
              l.append(c);
            }
            if (p.x !== undefined) {
              this.meet(p);
              if (document.body.classList.contains('knoppen')) this.eerste();
            }
          }
          const o = l.querySelector('#hue-over');
          if (o) o.textContent = h.over ?? 60;
          if (p.kaarten)
            for (const q of p.kaarten) {
              const k = q.vind();
              q.t.innerHTML = `<b>${veilig(k.naam)}</b><span>${lampZin(k)}</span>`;
              q.sw.zet(k.aan);
              q.s.zet(k.aan ? k.helderheid : 0);
              q.bol.classList.toggle('aan', k.aan);
              q.c.style.setProperty('--lamp', (k.kleur || [255, 200, 120]).join(','));
            }
        };
        ververs();
        p.uit.push(kijk('hue', ververs));
        zeg('hue', { wat: 'kijk', waarde: true });
      }, bijSluiten: () => {
        for (const s of schuiven) s.weg();
        zeg('hue', { wat: 'kijk', waarde: false });
      }
    });
  }

  kiezer({ titel = 'Wat wil je hier neerzetten?', eerst = 'app', klaar }) {
    const TABS = [
      ['app', "Programma's", 'apps'],
      ['game', 'Games', 'controller'],
      ['map', 'Mappen', 'map'],
      ['site', 'Website', 'wereld'],
      ['bestand', 'Bestand', 'bestand']
    ];
    const [W, H] = this.maat();
    this.toon({
      titel, breed: Math.min(1120, W - 120), hoog: Math.min(820, H - 160), bouw: (l, p) => {
        let tab = eerst, zoek = '';
        const zv = el('div', 'zoekvak', icoon('zoek')), inv = el('input');
        inv.placeholder = 'Zoeken';
        inv.spellcheck = false;
        inv.dataset.focus = '';
        zv.append(inv);
        const tabs = el('div', 'k-tabs'), r = el('div', 'k-raster');
        l.append(zv, tabs, r);
        const kies = it => {
          this.sluit();
          klaar({ id: nieuwId(), ...it });
        };
        const wachtrij = new Set();
        let tk = 0;
        const oog = new IntersectionObserver(es => {
          for (const e of es)
            if (e.isIntersecting) {
              oog.unobserve(e.target);
              wachtrij.add(e.target.dataset.app);
            }
          if (wachtrij.size) {
            clearTimeout(tk);
            tk = setTimeout(() => {
              zeg('iconen', { ids: [...wachtrij] });
              wachtrij.clear();
            }, 60);
          }
        }, { root: l, rootMargin: '300px' });
        p.uit.push(() => oog.disconnect());
        const item = (naam, beeld, f, kader) => {
          const b = el('button', 'k-item', beeld + `<span>${veilig(naam)}</span>`);
          b.dataset.focus = '';
          b.title = naam;
          b.addEventListener('click', f);
          r.append(b);
          return b;
        };
        const letter = n => `<div class="letter">${veilig((n || '?')[0].toUpperCase())}</div>`;
        const toon = () => {
          r.innerHTML = '';
          r.style.display = '';
          for (const t of tabs.children) t.classList.toggle('aan', t.dataset.tab === tab);
          zv.style.display = tab === 'app' || tab === 'game' ? '' : 'none';
          const z = zoek.trim().toLowerCase(), past = n => !z || n.toLowerCase().includes(z);
          if (tab === 'app') {
            const li = staat.programmas.filter(a => past(a.naam));
            for (const a of li) {
              const u = staat.iconen[a.id];
              const b = item(a.naam, u
                ? `<img src="${veilig(u)}" alt="">`
                : letter(a.naam), () => kies({ soort: 'app', naam: a.naam, doel: a.id, beeld: staat.iconen[a.id] }));
              if (!u) {
                b.dataset.app = a.id;
                oog.observe(b);
              }
            }
            if (!li.length)
              r.append(el(
                'div',
                'k-leeg',
                staat.programmas.length ? 'Niets gevonden.' : "Programma's worden opgehaald…"
              ));
          }
          if (tab === 'game') {
            const li = staat.games.filter(g => past(g.naam));
            for (const g of li)
              item(g.naam, g.poster
                ? `<img class="kader" src="${veilig(g.poster)}" alt="">`
                : g.icoon
                ? `<img src="${veilig(g.icoon)}" alt="">`
                : icoon('controller'), () => kies({ soort: 'game', naam: g.naam, doel: g.id }));
            if (!li.length) r.append(el('div', 'k-leeg', 'Geen games gevonden.'));
          }
          if (tab === 'map') {
            item('Zelf een map kiezen…', icoon('zoek'), () => vraag('map'));
            for (const m of staat.mappen || [])
              item(m.naam, icoon(/^[A-Z]:\\$/.test(m.pad)
                ? 'schijf'
                : 'map'), () => kies({ soort: 'map', naam: m.naam, doel: m.pad }));
          }
          if (tab === 'bestand') item('Zelf een bestand kiezen…', icoon('bestand'), () => vraag('bestand'));
          if (tab === 'site') {
            r.style.display = 'block';
            const f = el('div', 'instel');
            f.innerHTML = `<div class="zoekvak">${icoon('wereld')}<input id="s-url" placeholder="Adres, `
              + `bijvoorbeeld youtube.com" spellcheck="false" data-focus>`
              + `</div><div class="zoekvak">${icoon('potlood')}<input id="s-naam" placeholder="Naam" `
              + `spellcheck="false" data-focus></div>`;
            const b = el('button', 'pil hoofd', 'Neerzetten');
            b.dataset.focus = '';
            b.style.justifySelf = 'start';
            f.append(b);
            r.append(f);
            const u = f.querySelector('#s-url'), n = f.querySelector('#s-naam');
            const ga = () => {
              let a = u.value.trim();
              if (!a) return;
              if (!/^https?:\/\//i.test(a)) a = 'https://' + a;
              let h;
              try {
                h = new URL(a).hostname.replace(/^www\./, '');
              } catch {
                return;
              }
              kies({ soort: 'site', naam: n.value.trim() || h, doel: a });
            };
            b.addEventListener('click', ga);
            f.addEventListener('keydown', e => {
              if (e.key === 'Enter') ga();
            });
            setTimeout(() => u.focus(), 80);
          }
        };
        const vraag = w => {
          const v = nieuwId();
          this.vraag = { v, f: m => {
            if (m.pad) kies({ soort: w, naam: m.naam, doel: m.pad, beeld: m.beeld || undefined });
          } };
          zeg('kies', { wat: w, vraag: v });
        };
        for (const [t, n, i] of TABS) {
          const b = el('button', 'k-tab', icoon(i) + n);
          b.dataset.tab = t;
          b.dataset.focus = '';
          b.addEventListener('click', () => {
            tab = t;
            l.scrollTop = 0;
            toon();
          });
          tabs.append(b);
        }
        inv.addEventListener('input', () => {
          zoek = inv.value;
          toon();
        });
        inv.addEventListener('keydown', e => {
          if (e.key === 'Enter') {
            const b = r.querySelector('.k-item');
            if (b) b.click();
          }
        });
        toon();
        p.uit.push(
          kijk('programmas', () => tab === 'app' && toon()),
          kijk('games', () => tab === 'game' && toon()),
          kijk('iconen', () => {
            for (const b of r.querySelectorAll('[data-app]')) {
              const u = staat.iconen[b.dataset.app];
              if (u) {
                delete b.dataset.app;
                b.firstChild.replaceWith(el('img'));
                b.firstChild.src = u;
              }
            }
          })
        );
        if (!document.body.classList.contains('knoppen')) setTimeout(() => inv.focus(), 120);
      }
    });
  }

  hernoem(item, klaar) {
    this.toon({ titel: 'Naam wijzigen', breed: 520, bouw: l => {
      const f = el('div', 'instel'), v = el('div', 'zoekvak', icoon('potlood')), i = el('input');
      i.value = item.naam;
      i.dataset.focus = '';
      i.spellcheck = false;
      v.append(i);
      const b = el('button', 'pil hoofd', 'Opslaan');
      b.dataset.focus = '';
      b.style.justifySelf = 'start';
      const ga = () => {
        const n = i.value.trim();
        this.sluit();
        if (n) klaar(n);
      };
      b.addEventListener('click', ga);
      i.addEventListener('keydown', e => {
        if (e.key === 'Enter') ga();
      });
      f.append(v, b);
      l.append(f);
      setTimeout(() => {
        i.focus();
        i.select();
      }, 90);
    } });
  }

  aanpassen({ scherm, bewerk, lijsten, ververs }) {
    const a = staat.inst.algemeen, bewaar = () => {
      zeg('bewaar', { inst: staat.inst });
      ververs();
    };
    this.toon({
      titel: 'Aanpassen', breed: 820, hoog: scherm === 'philips' ? null : 900, bouw: l => {
        const g = el('div', 'instel');
        l.append(g);
        const regel = (t, s, ...r) => kaartje(g, t, s, ...r);
        const sub = t => g.append(el('div', 'sub', t));
        const keuze = (o, w, f) => {
          const k = el('div', 'keuze');
          for (const [v, n] of o) {
            const b = el('button', v === w ? 'aan' : '', n);
            b.dataset.focus = '';
            b.addEventListener('click', () => {
              for (const x of k.children) x.classList.toggle('aan', x === b);
              f(v);
              bewaar();
            });
            k.append(b);
          }
          return k;
        };
        const pil = (n, f, kl = '') => {
          const b = el('button', 'pil ' + kl, n);
          b.dataset.focus = '';
          b.addEventListener('click', f);
          return b;
        };
        regel(
          'Tegels verplaatsen of weghalen',
          'Slepen met de muis, of met je controller oppakken en verschuiven.',
          pil('Beginnen', () => {
            this.sluitAlles();
            bewerk();
          }, 'hoofd')
        );
        sub('Uiterlijk');
        regel(
          'Glas',
          'Hoe doorzichtig het glas is.',
          keuze([[0, 'Helder'], [.3, 'Normaal'], [.75, 'Mat']], a.mat, v => a.mat = v)
        );
        const st = el('div', 'rijtje');
        const stalen = [
          [null, 'auto'],
          [[124, 196, 255]],
          [[150, 140, 255]],
          [[255, 130, 170]],
          [[255, 170, 90]],
          [[120, 225, 170]],
          [[235, 238, 245]]
        ];
        for (const [k, n] of stalen) {
          const b = el('button', 'staal ' + (n || '') + (JSON.stringify(k) === JSON.stringify(a.kleur) ? ' aan' : ''));
          if (k) b.style.background = `rgb(${k})`;
          b.title = k ? 'Vaste kleur' : 'Past bij je achtergrond';
          b.dataset.focus = '';
          b.addEventListener('click', () => {
            for (const x of st.children) x.classList.toggle('aan', x === b);
            a.kleur = k;
            bewaar();
          });
          st.append(b);
        }
        regel('Kleur', 'De eerste volgt je achtergrond vanzelf.', st);
        if (scherm === 'home') {
          regel(
            'Vervagen als je niets doet',
            'Spaart je scherm, vooral een OLED: alleen je achtergrond blijft over.',
            keuze([[60, '1 min'], [180, '3 min'], [600, '10 min'], [0, 'Nooit']], a.vervaag, v => a.vervaag = v)
          );
        }
        for (const L of lijsten()) {
          sub(L.naam);
          const vak = el('div', 'instel');
          g.append(vak);
          const bouw = () => {
            vak.innerHTML = '';
            L.items.forEach((it, i) => {
              const k = el('div', 'kaartje');
              k.style.minHeight = '60px';
              k.style.padding = '8px 14px 8px 22px';
              const o = knop(it.uit ? 'oogdicht' : 'oog', it.uit ? 'Tonen' : 'Verbergen', () => {
                it.uit = !it.uit;
                bewaar();
                bouw();
              }), u = knop('op', 'Omhoog', () => {
                if (i) {
                  L.items.splice(i - 1, 0, L.items.splice(i, 1)[0]);
                  bewaar();
                  bouw();
                }
              }), d = knop('neer', 'Omlaag', () => {
                if (i < L.items.length - 1) {
                  L.items.splice(i + 1, 0, L.items.splice(i, 1)[0]);
                  bewaar();
                  bouw();
                }
              });
              k.append(el('div', 'tk', `<b style="opacity:${it.uit ? .45 : 1}">${veilig(L.titel(it))}</b>`), u, d, o);
              vak.append(k);
            });
          };
          bouw();
        }
        if (scherm === 'home') {
          sub('Controller');
          const m = new Schakelaar(a.muis, v => {
            a.muis = v;
            bewaar();
          }), h = new Schakelaar(a.thuisknop, v => {
            a.thuisknop = v;
            bewaar();
          });
          regel(
            "Muis in programma's",
            'Open je een programma met je controller, dan stuur je de muis met de linkerstick.',
            m.el
          );
          regel('Terug naar huis', 'Houd de PS- of Xbox-knop even vast om overal terug te komen op dit scherm.', h.el);
          if (!staat.opMac) {
          sub('Windows');
          regel(
            'Meekleuren met je achtergrond',
            'Knoppen en selecties in Windows en je dock krijgen de kleur van je achtergrond.',
            new Schakelaar(a.winkleur, v => {
              a.winkleur = v;
              bewaar();
            }).el
          );
          regel(
            'Ronde vensters',
            'Ronde hoeken en een glazen balk met drie bolletjes, zoals op een Mac.',
            new Schakelaar(a.rond !== false, v => {
              a.rond = v;
              bewaar();
            }).el
          );
          if (staat.files)
            regel(
              'Mappen openen in Files',
              'Lijkt op Finder. Uit is de gewone Verkenner.',
              new Schakelaar(a.files, v => {
                a.files = v;
                bewaar();
              }).el
            );
          regel('Muispijl van een Mac', 'Zwart met een witte rand, in heel Windows.', new Schakelaar(staat.pijl, v => {
            staat.pijl = v;
            zeg('pijl', { waarde: v });
          }).el);
          regel(
            'Knop naast de klok van Windows',
            'Eén klik wisselt tussen dit scherm en je bureaublad.',
            new Schakelaar(a.vak !== false, v => {
              a.vak = v;
              bewaar();
            }).el
          );
          }
        }
        const eind = () => {
          if (scherm !== 'home') return;
          sub('Dit startscherm');
          const s = new Schakelaar(staat.autostart, v => {
            staat.autostart = v;
            zeg('autostart', { waarde: v });
          });
          regel(staat.opMac ? 'Starten bij inloggen' : 'Starten met Windows', 'Je startscherm staat klaar zodra je '
            + (staat.opMac ? 'Mac' : 'pc') + ' aan is.', s.el);
          let t = 0;
          const af = pil('Afsluiten', () => {
            if (t) return zeg('app', { wat: 'stop' });
            af.textContent = 'Zeker weten?';
            af.classList.add('rood');
            t = setTimeout(() => {
              t = 0;
              af.textContent = 'Afsluiten';
              af.classList.remove('rood');
            }, 3500);
          });
          regel(
            'Opnieuw starten of afsluiten',
            staat.opMac ? 'Weer openen? Zoek in Programma\'s naar DIXOS.' : 'Weer openen? Zoek in het Startmenu naar DIXOS.',
            pil('Opnieuw starten', () => zeg('app', { wat: 'herstart' })),
            af
          );
        };
        sub('Weer');
        const [z, pl] = this.plaatsZoeker(n => {
          wk.querySelector('.tk span').textContent = n;
          ververs();
        }), wk = regel('Plaats', a.plaats ? veilig(a.plaats.naam) : 'Nog niet gekozen', z);
        z.style.flex = '1';
        g.append(pl);
        eind();
      }
    });
  }

  // Zoekveld voor de plaats van het weer, met de gevonden plaatsen eronder
  plaatsZoeker(na) {
    const z = el('div', 'zoekvak', icoon('speld')), i = el('input'), pl = el('div', 'rijtje');
    i.placeholder = 'Plaats zoeken';
    i.spellcheck = false;
    i.dataset.focus = '';
    z.append(i);
    let t = 0;
    i.addEventListener('input', () => {
      clearTimeout(t);
      t = setTimeout(() => {
        if (i.value.trim().length > 1) zeg('plaats', { zoek: i.value.trim() }); else pl.innerHTML = '';
      }, 350);
    });
    this.plaatsen = m => {
      pl.innerHTML = '';
      for (const q of m.lijst) {
        const b = el('button', 'pil', veilig(q.naam + (q.streek ? ', ' + q.streek : '')));
        b.dataset.focus = '';
        b.addEventListener('click', () => {
          staat.inst.algemeen.plaats = { naam: q.naam, lat: q.lat, lon: q.lon };
          zeg('bewaar', { inst: staat.inst });
          pl.innerHTML = '';
          i.value = '';
          zeg('weer');
          na(q.naam);
        });
        pl.append(b);
      }
      if (this.top) this.meet(this.top);
    };
    return [z, pl, i];
  }

  plaats() {
    this.toon({ titel: 'Weer', breed: 620, bouw: l => {
      const f = el('div', 'instel'), [z, pl, i] = this.plaatsZoeker(() => this.sluit());
      f.append(el('div', 'p-uitleg', 'Voor welke plaats wil je het weer zien?'), z, pl);
      l.append(f);
      setTimeout(() => i.focus(), 120);
    } });
  }

  // De eerste keer: kort kennismaken en de paar dingen kiezen die een pc niet zelf kan weten
  welkom({ kleur, klaar }) {
    this.toon({
      titel: 'Welkom bij DIXOS', breed: 800, klasse: 'welkom', bijSluiten: klaar, bouw: l => {
        const g = el('div', 'instel'), a = staat.inst.algemeen, regel = (t, u, e) => {
          const k = el('div', 'kaartje', `<div class="tk"><b>${t}</b><span>${u}</span></div>`);
          k.append(e);
          g.append(k);
          return k;
        };
        const tips = el(
          'div',
          'tips',
          [
            ['apps', 'Openen', 'Klik op een tegel. Sluit je het programma, dan ben je vanzelf weer hier.'],
            ['potlood', 'Aanpassen', 'Klik met rechts op een tegel om hem te veranderen of weg te halen.'],
            ['venster', 'Je bureaublad', staat.opMac ? 'Met Cmd+Shift+D wissel je tussen DIXOS en je bureaublad.'
              : 'Met Bureaublad rechtsboven ga je naar je gewone Windows.']
          ]
            .map(([i, t, u]) => `<div>${icoon(i)}<b>${t}</b><span>${u}</span></div>`)
            .join('')
        );
        l.append(tips, g);
        const [z, pl] = this.plaatsZoeker(n => {
          w.querySelector('.tk span').textContent = n;
        }), w = regel('Waar woon je?', 'Alleen voor het weer.', z);
        z.style.flex = '1.3';
        g.append(pl);
        if (!staat.opMac) {
        regel(
          'Windows laten meekleuren',
          'Knoppen en selecties krijgen de kleur van je achtergrond.',
          new Schakelaar(a.winkleur, v => {
            a.winkleur = v;
            kleur();
          }).el
        );
        regel('Muispijl van een Mac', 'Zwart met een witte rand, in heel Windows.', new Schakelaar(staat.pijl, v => {
          staat.pijl = v;
          zeg('pijl', { waarde: v });
        }).el);
        }
        const v = el('div', 'rijtje vol'), b = el('button', 'pil hoofd', 'Beginnen');
        v.style.marginTop = '22px';
        b.dataset.focus = '';
        b.addEventListener('click', () => this.sluit());
        v.append(el('span', 'p-uitleg', 'Alles is later te veranderen bij Aanpassen.'), b);
        l.append(v);
      }
    });
  }

  antwoord(m) {
    if (this.vraag && this.vraag.v === m.vraag) {
      const f = this.vraag.f;
      this.vraag = null;
      f(m);
    }
  }
}

let mt = 0;

export function meldKort(t) {
  let m = document.getElementById('melding');
  if (!m) {
    m = el('div');
    m.id = 'melding';
    document.body.append(m);
  }
  m.textContent = t;
  m.classList.add('er');
  clearTimeout(mt);
  mt = setTimeout(() => m.classList.remove('er'), 2600);
}
