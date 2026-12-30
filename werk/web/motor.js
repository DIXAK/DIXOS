// Beweging: veren zoals Apple ze gebruikt (reactietijd + demping) en één gezamenlijke tekenlus.
export const klem = (v, a, b) => v < a ? a : v > b ? b : v;
export const meng = (a, b, t) => a + (b - a) * t;

export const glad = (a, b, v) => {
  const t = klem((v - a) / (b - a), 0, 1);
  return t * t * (3 - 2 * t);
};

const stappers = new Set();
let draait = false, vorige = 0;
// In de testbrowser loopt de beweging ook door als het venster niet zichtbaar is
const proef = !(window.dixos || window.chrome && window.chrome.webview);
let tik = null;
const wachters = [];

if (proef) {
  const k = new Worker(URL.createObjectURL(new Blob(['setInterval(()=>postMessage(0),16)'])));
  k.onmessage = () => {
    const l = wachters.splice(0);
    for (const f of l) f(performance.now());
  };
  tik = k;
}

const volgende = f => {
  if (tik) wachters.push(f); else requestAnimationFrame(f);
};

export function wek() {
  if (draait) return;
  draait = true;
  vorige = 0;
  volgende(lus);
}

function lus(t) {
  const dt = vorige ? Math.min((t - vorige) / 1000, .05) : 1 / 120;
  vorige = t;
  let bezig = false;
  for (const f of stappers)
    if (f(dt, t)) bezig = true;
  if (bezig) volgende(lus); else draait = false;
}

export function bijElkBeeld(f) {
  stappers.add(f);
  wek();
  return () => stappers.delete(f);
}

export class Veer {
  constructor(v = 0, reactie = .42, demping = .82, rust = .001) {
    this.v = this.d = v;
    this.s = 0;
    this.rust = rust;
    this.stel(reactie, demping);
  }

  stel(reactie, demping) {
    this.w = 2 * Math.PI / reactie;
    this.z = demping;
    return this;
  }

  naar(d) {
    if (d !== this.d) {
      this.d = d;
      wek();
    }
    return this;
  }

  zet(v) {
    this.v = this.d = v;
    this.s = 0;
    wek();
    return this;
  }

  get stil() { return this.v === this.d && this.s === 0; }

  // Exacte oplossing van de veer: blijft vloeiend en stabiel bij elke beeldsnelheid.
  stap(dt) {
    const x0 = this.v - this.d, v0 = this.s;
    if (x0 === 0 && v0 === 0) return false;
    if (Math.abs(x0) < this.rust && Math.abs(v0) < this.rust * 12) {
      this.v = this.d;
      this.s = 0;
      return true;
    }
    const w = this.w, z = this.z;
    if (z < .999) {
      const wd = w * Math.sqrt(1 - z * z), e = Math.exp(-z * w * dt), c = Math.cos(wd * dt), s = Math.sin(wd * dt);
      const B = (v0 + z * w * x0) / wd;
      this.v = this.d + e * (x0 * c + B * s);
      this.s = e * ((B * wd - z * w * x0) * c - (x0 * wd + z * w * B) * s);
    } else {
      const B = v0 + w * x0, e = Math.exp(-w * dt), x = x0 + B * dt;
      this.v = this.d + x * e;
      this.s = (B - w * x) * e;
    }
    return true;
  }
}

export function el(soort, klasse, html) {
  const e = document.createElement(soort);
  if (klasse) e.className = klasse;
  if (html !== undefined) e.innerHTML = html;
  return e;
}

export const veilig = s =>
  String(s ?? '').replace(/[&<>"']/g, c =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

// Meest sprekende kleur uit een plaatje (pictogram of albumhoes)
const kleurGeheugen = new Map();

export function plaatjeKleur(url) {
  if (!url) return Promise.resolve(null);
  if (kleurGeheugen.has(url)) return kleurGeheugen.get(url);
  const belofte = new Promise(klaar => {
    const i = new Image();
    i.crossOrigin = 'anonymous';
    i.onload = () => {
      try {
        const n = 28, c = document.createElement('canvas');
        c.width = c.height = n;
        const x = c.getContext('2d', { willReadFrequently: true });
        x.drawImage(i, 0, 0, n, n);
        const d = x.getImageData(0, 0, n, n).data, vakken = new Map();
        let gr = 0, gg = 0, gb = 0, gn = 0;
        for (let p = 0; p < d.length; p += 4) {
          if (d[p + 3] < 120) continue;
          const r = d[p], g = d[p + 1], b = d[p + 2], mx = Math.max(r, g, b), mn = Math.min(r, g, b);
          gr += r;
          gg += g;
          gb += b;
          gn++;
          const verz = mx ? (mx - mn) / mx : 0;
          if (verz < .22 || mx < 50) continue;
          let h = mx === r ? ((g - b) / (mx - mn)) % 6 : mx === g ? (b - r) / (mx - mn) + 2 : (r - g) / (mx - mn) + 4;
          h = Math.round(((h * 60 + 360) % 360) / 24);
          const w = verz * verz * (mx / 255), v = vakken.get(h) || [0, 0, 0, 0];
          v[0] += r * w;
          v[1] += g * w;
          v[2] += b * w;
          v[3] += w;
          vakken.set(h, v);
        }
        let beste = null;
        for (const v of vakken.values())
          if (!beste || v[3] > beste[3]) beste = v;
        if (beste && beste[3] > 4)
          klaar([beste[0] / beste[3], beste[1] / beste[3], beste[2] / beste[3]]);
        else klaar(gn ? [gr / gn, gg / gn, gb / gn].map(v => meng(v, 235, .45)) : null);
      } catch {
        klaar(null);
      }
    };
    i.onerror = () => klaar(null);
    i.src = url;
  });
  kleurGeheugen.set(url, belofte);
  return belofte;
}
