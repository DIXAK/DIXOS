// Eigen pictogrammen: dunne ronde lijnen, zoals op een Mac.
const lijn = {
  draaien: '<path d="M4.5 12a7.5 7.5 0 0 1 13-5.1M19.5 12a7.5 7.5 0 0 1-13 5.1M17.8 3.2v4h-4M6.2 20.8v-4h4"/>',
  zon: '<circle cx="12" cy="12" r="4.2"/><path d="M12 2.8v2M12 19.2v2M2.8 12h2M19.2 '
    + '12h2M5.5 5.5l1.4 1.4M17.1 17.1l1.4 1.4M18.5 5.5l-1.4 1.4M6.9 17.1l-1.4 1.4"/>',
  maan: '<path d="M20.2 14.4A8.6 8.6 0 0 1 9.6 3.8a8.6 8.6 0 1 0 10.6 10.6Z"/>',
  lamp: '<path d="M9.2 18h5.6M10.2 21h3.6M12 2.8a6.6 6.6 0 0 0-4.2 11.7c.8.7 1.3 1.5 '
    + '1.3 2.5v1h5.8v-1c0-1 .5-1.8 1.3-2.5A6.6 6.6 0 0 0 12 2.8Z"/>',
  scherm: '<rect x="2.8" y="4.2" width="18.4" height="12.2" rx="2.4"/><path d="M8.8 20.2h6.4M12 16.6v3.4"/>',
  venster: '<rect x="2.8" y="4.2" width="18.4" height="15.6" rx="3"/>'
    + '<path d="M2.8 9h18.4M6.2 6.6h.1M8.9 6.6h.1"/>',
  laptop: '<rect x="4.6" y="4.6" width="14.8" height="10.6" rx="2"/><path d="M2.6 18.6h18.8"/>',
  staand: '<rect x="6.6" y="2.6" width="10.8" height="15.8" rx="2.2"/><path d="M9.2 21.4h5.6"/>',
  regel: '<path d="M3.5 7.2h8.8M17 7.2h3.5M3.5 16.8H7M11.7 16.8h8.8"/>'
    + '<circle cx="14.6" cy="7.2" r="2.3"/><circle cx="9.4" cy="16.8" r="2.3"/>',
  bluetooth: '<path d="M7 7.200l10 9.600-5 4.700V2.500l5 4.700L7 16.800"/>',
  koptelefoon: '<path d="M4.200 15.500v-3.300a7.800 7.800 0 0 1 15.600 0v3.300"/>'
    + '<rect x="3.200" y="13.600" width="4.600" height="6.800" rx="2.100"/>'
    + '<rect x="16.200" y="13.600" width="4.600" height="6.800" rx="2.100"/>',
  luidspreker: '<rect x="6" y="2.800" width="12" height="18.400" rx="3"/>'
    + '<circle cx="12" cy="14.600" r="3.300"/><path d="M12 7.200h.1"/>',
  toetsenbord: '<rect x="2.600" y="6.400" width="18.800" height="11.200" rx="2.600"/>'
    + '<path d="M6.400 10h.1M9.600 10h.1M12.800 10h.1M16 10h.1M6.400 14h.1M9.400 14h5.200M17.600 '
    + '14h.1"/>',
  muis: '<rect x="7" y="3" width="10" height="18" rx="5"/><path d="M12 7v3"/>',
  telefoon: '<rect x="7" y="2.600" width="10" height="18.800" rx="2.600"/><path d="M11 18.400h2"/>',
  meer: '<path d="M6 12h.1M12 12h.1M18 12h.1" stroke-width="2.800"/>',
  uit: '<path d="M12 3v8.4M7.1 6.6a7.8 7.8 0 1 0 9.8 0"/>',
  plus: '<path d="M12 4.8v14.4M4.8 12h14.4"/>',
  min: '<path d="M5 12h14"/>',
  kruis: '<path d="M6.4 6.4l11.2 11.2M17.6 6.4 6.4 17.6"/>',
  vink: '<path d="M4.8 12.6l4.6 4.6L19.2 7.2"/>',
  map: '<path d="M2.9 7.6c0-1.5 1.1-2.6 2.6-2.6h3.2c.7 0 1.3.3 1.8.8l1.3 1.4h6.7c1.5 '
    + '0 2.6 1.1 2.6 2.6v6.6c0 1.5-1.1 2.6-2.6 2.6h-13c-1.5 0-2.6-1.1-2.6-2.6V7.6Z"/>',
  schijf: '<path d="M5 13.2l1.9-7A2 2 0 0 1 8.8 4.8h6.4a2 2 0 0 1 1.9 1.4l1.9 7"/>'
    + '<rect x="3" y="13.2" width="18" height="6" rx="2.2"/>'
    + '<path d="M16.8 16.2h.1"/>',
  chip: '<rect x="6.4" y="6.4" width="11.2" height="11.2" rx="2.6"/>'
    + '<path d="M9.6 3.2v3M14.4 3.2v3M9.6 17.8v3M14.4 17.8v3M3.2 9.6h3M3.2 14.4h3M17.8 '
    + '9.6h3M17.8 14.4h3"/>',
  zoek: '<circle cx="10.8" cy="10.8" r="6.6"/><path d="M15.8 15.8l4.6 4.6"/>',
  wereld: '<circle cx="12" cy="12" r="9"/><path d="M3.2 12h17.6M12 3c2.5 2.5 3.8 5.5 3.8 '
    + '9s-1.3 6.5-3.8 9c-2.5-2.5-3.8-5.5-3.8-9S9.500 5.500 12 3Z"/>',
  bestand: '<path d="M13.8 3H7.4C6 3 5 4 5 5.400v13.200C5 20 6 21 7.400 21h9.200c1.400 '
    + '0 2.400-1 2.400-2.400V8.200L13.800 3Z"/><path d="M13.6 3.200v5.200H19"/>',
  controller: '<path d="M7.6 7.400h8.800a5 5 0 0 1 4.900 4l1 4.800a2.500 2.500 0 0 1-4.400 '
    + '2.100l-2-2.300H8.100l-2 2.300a2.500 2.500 0 0 1-4.400-2.100l1-4.800a5 5 0 0 '
    + '1 4.900-4Z"/><path d="M8.400 10.200v3M6.900 11.700h3M15.200 10.900h.1M17 12.700h.1"/>',
  apps: '<rect x="3.600" y="3.600" width="7" height="7" rx="2"/>'
    + '<rect x="13.400" y="3.600" width="7" height="7" rx="2"/>'
    + '<rect x="3.600" y="13.400" width="7" height="7" rx="2"/>'
    + '<rect x="13.400" y="13.400" width="7" height="7" rx="2"/>',
  potlood: '<path d="M4 20l1.100-4.300L16.400 4.400a2.300 2.300 0 0 1 3.200 3.200L8.300 18.900 4 20Z"/>',
  op: '<path d="M6 14.500l6-6 6 6"/>',
  neer: '<path d="M6 9.500l6 6 6-6"/>',
  rechts: '<path d="M9.500 6l6 6-6 6"/>',
  links: '<path d="M14.500 6l-6 6 6 6"/>',
  oog: '<path d="M2.600 12S6 5.800 12 5.800 21.400 12 21.400 12 18 18.200 12 18.200 '
    + '2.600 12 2.600 12Z"/><circle cx="12" cy="12" r="2.900"/>',
  oogdicht: '<path d="M4 9.500c1.600 2.400 4.300 4.500 8 4.500s6.400-2.100 8-4.500M6.600 '
    + '12.700l-1.500 2.400M12 14v3M17.400 12.700l1.500 2.400"/>',
  greep: '<path d="M5 9h14M5 15h14"/>',
  slaap: '<path d="M20.200 14.400A8.600 8.600 0 0 1 9.600 3.800a8.600 8.600 0 1 0 10.600 '
    + '10.600Z"/><path d="M14.500 4h4.500l-4.500 5H19"/>',
  opnieuw: '<path d="M19.800 12a7.800 7.800 0 1 1-2.500-5.700M19.900 3.600v4.200h-4.200"/>',
  schakel: '<path d="M10 14a4 4 0 0 0 5.700 0l3-3A4 4 0 0 0 13 5.300l-1 1M14 10a4 4 0 0 '
    + '0-5.700 0l-3 3A4 4 0 0 0 11 18.700l1-1"/>',
  speld: '<path d="M12 21s-6.800-5.600-6.800-11A6.800 6.800 0 0 1 12 3.200 6.800 6.800 '
    + '0 0 1 18.800 10C18.800 15.400 12 21 12 21Z"/>'
    + '<circle cx="12" cy="10" r="2.500"/>',
  bank: '<path d="M4.600 11V8.600A2.600 2.600 0 0 1 7.200 6h9.600a2.600 2.600 0 0 1 '
    + '2.600 2.600V11M4.600 11a2 2 0 0 1 2 2v1h10.800v-1a2 2 0 1 1 3.400 1.400V17H3.200v-2.600A2 '
    + '2 0 0 1 4.600 11ZM5.500 17v1.800M18.500 17v1.800"/>',
  bed: '<path d="M3.200 18.500v-13M3.200 15.500h17.600v3M20.800 15.500v-2.300a3 3 0 '
    + '0 0-3-3H10v5.300"/><circle cx="6.700" cy="11.600" r="1.700"/>',
  muur: '<path d="M4 20h16M6 20V6a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v14M14.500 12h.1"/>',
  palet: '<path d="M12 3a9 9 0 1 0 0 18c1.300 0 2-.9 2-1.900 0-1.300-1-1.700-1-2.900 '
    + '0-1 .8-1.700 1.900-1.700H17a4 4 0 0 0 4-4C21 6.300 17 3 12 3Z"/>'
    + '<path d="M7.500 12h.1M9.500 7.800h.1M14.500 7.800h.1"/>'
};

const vol = {
  speel: '<path d="M7.400 5.300v13.400c0 1 1.100 1.600 2 1.100l10.900-6.700c.8-.500.800-1.700 '
    + '0-2.200L9.400 4.200c-.900-.500-2 .1-2 1.100Z"/>',
  pauze: '<rect x="6" y="4.600" width="4.300" height="14.800" rx="1.500"/>'
    + '<rect x="13.700" y="4.600" width="4.300" height="14.800" rx="1.500"/>',
  bliksem: '<path d="M13.600 2.400 5.300 13.200c-.4.500 0 1.200.6 1.200h4.700l-1.500 6.800c-.2.900.9 '
    + '1.400 1.400.7l8.300-10.900c.4-.500 0-1.200-.6-1.200h-4.600l1.400-6.700c.2-.900-.9-1.400-1.400-.700Z"/>',
  volgende: '<path d="M3 6.700v10.600c0 .9 1 1.400 1.700.9l7-5.100v4.200c0 .9 1 1.400 1.700.9l7.500-5.400c.600-.400.600-1.300 '
    + '0-1.700l-7.500-5.400c-.700-.500-1.700 0-1.700.9v4.200l-7-5.100C4 5.300 3 5.800 '
    + '3 6.700Z"/>',
  vorige: '<g transform="translate(24 0) scale(-1 1)"><path d="M3 6.700v10.600c0 .9 1 '
    + '1.400 1.700.9l7-5.100v4.200c0 .9 1 1.400 1.700.9l7.500-5.400c.600-.400.600-1.300 '
    + '0-1.700l-7.500-5.400c-.700-.500-1.700 0-1.700.9v4.200l-7-5.100C4 5.300 3 5.800 '
    + '3 6.700Z"/></g>',
  praat: '<path d="M4 20l1.3-3.9A8 8 0 1 1 8 18.7z"/>',
  grafiek: '<path d="M3.5 17.5l5.5-6 4 4 7.5-8.5"/><path d="M15 7h5.5v5.5"/>',
  schild: '<path d="M12 3l7.5 2.8v5.4c0 4.6-3.1 8.3-7.5 9.8-4.4-1.5-7.5-5.2-7.5-9.8V5.8z"/>',
  noot: '<path d="M19.500 3.300v11.900a3.300 3.300 0 1 1-2-3V7.600L9.800 9.300v8.400a3.300 '
    + '3.300 0 1 1-2-3V6.600c0-.7.500-1.300 1.200-1.400l9.100-2.100c.7-.2 1.400.3 '
    + '1.400 1Z"/>'
};

export function icoon(naam, klasse = '') {
  if (vol[naam]) return `<svg class="ic vol ${klasse}" viewBox="0 0 24 24">${vol[naam]}</svg>`;
  return `<svg class="ic ${klasse}" viewBox="0 0 24 24">${lijn[naam] || lijn.apps}</svg>`;
}

// Knopaanduiding op het scherm: PlayStation of Xbox
export function knopTeken(k, soort) {
  if (soort === 'xbox') {
    const l = { ok: ['A', '#7bd66b'], terug: ['B', '#ff7a70'], x: ['X', '#6fb4ff'], y: ['Y', '#ffd24d'] }[k];
    return `<i class="knop" style="color:${l[1]}">${l[0]}</i>`;
  }
  const t = {
    ok: ['#9fc3ff', '<path d="M7.500 7.500l9 9M16.500 7.500l-9 9"/>'],
    terug: ['#ff9b93', '<circle cx="12" cy="12" r="5.200"/>'],
    x: ['#f3a6dc', '<rect x="7.200" y="7.200" width="9.600" height="9.600" rx=".6"/>'],
    y: ['#7fe0c4', '<path d="M12 6.600l5.700 9.900H6.300L12 6.600Z"/>']
  }[k];
  return `<i class="knop" style="color:${t[0]}"><svg class="ic" viewBox="0 0 24 24">${t[1]}</svg></i>`;
}

// Weer
const verloop =
  `<defs><linearGradient id="wZon" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffe07a"/><stop offset="1" stop-color="#ff9f2e"/></linearGradient>
<linearGradient id="wWolk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff"/><stop offset="1" stop-color="#c3d2e6"/></linearGradient>
<linearGradient id="wGrijs" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#c9d4e4"/><stop offset="1" stop-color="#8fa2bd"/></linearGradient>
<linearGradient id="wMaan" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fff6d6"/><stop offset="1" stop-color="#f0cf7a"/></linearGradient></defs>`;

const wolk = (x, y, s, f = 'wWolk') =>
  `<path transform="translate(${x} ${y}) scale(${s})" fill="url(#${f})" d="M13.500 `
    + `34a9.500 9.500 0 0 1-.8-19A12.500 12.500 0 0 1 36.600 18.700 7.800 7.800 0 `
    + `0 1 36 34Z"/>`;

const zon = (x, y, r) => {
  let s = '';
  for (let i = 0; i < 8; i++) {
    const a = i * Math.PI / 4, c = Math.cos(a), t = Math.sin(a);
    s += `M${(x + c * r * 1.45).toFixed(1)} ${(y + t * r * 1.45).toFixed(1)}L${(x + c * r * 1.85).toFixed(1)}`
      + ` ${(y + t * r * 1.85).toFixed(1)}`;
  }
  return `<circle cx="${x}" cy="${y}" r="${r}" fill="url(#wZon)"/>`
    + `<path d="${s}" stroke="#ffb93e" stroke-width="${(r * .3).toFixed(1)}" stroke-linecap="round" `
    + `fill="none"/>`;
};

const maan = (x, y, s) =>
  `<path transform="translate(${x} ${y}) scale(${s})" fill="url(#wMaan)" d="M20.200 `
    + `14.400A8.600 8.600 0 0 1 9.600 3.800a8.600 8.600 0 1 0 10.600 10.600Z"/>`;

const druppels = (n, l) => {
  let s = '';
  for (let i = 0; i < n; i++) {
    const x = 17 + i * (15 / Math.max(1, n - 1));
    s += `M${x.toFixed(1)} ${(36 + (i % 2) * 1.500).toFixed(1)}l-${(l * .35).toFixed(1)} ${l}`;
  }
  return `<path d="${s}" stroke="#6cc3ff" stroke-width="2.600" stroke-linecap="round"/>`;
};

export function weerIcoon(code, nacht = false) {
  const hemel = nacht ? maan(17, 1, 1.150) : zon(32, 14, 7);
  let s;
  if (code <= 1)
    s = nacht ? maan(6, 5, 1.550) : zon(24, 24, 10);
  else if (code === 2)
    s = hemel + wolk(0, 5, 1);
  else if (code === 3)
    s = wolk(11, -1, .8, 'wGrijs') + wolk(-1, 5, 1);
  else if (code <= 48)
    s = wolk(0, -3, 1) + '<path d="M11 36h26M15 42h18" stroke="#c3d2e6" stroke-width="2.800" stroke-linecap="round"/>';
  else if (code <= 57)
    s = hemel + wolk(0, -1, 1) + druppels(3, 4);
  else if (code <= 67)
    s = wolk(0, -2, 1, 'wGrijs') + druppels(4, 7);
  else if (code <= 77 || code === 85 || code === 86)
    s = wolk(0, -3, 1)
      + '<path d="M16 37h.1M24 40h.1M32 37h.1M20 44h.1M28 44h.1" stroke="#fff" stroke-width="3.400" '
      + 'stroke-linecap="round"/>';
  else if (code <= 82)
    s = hemel + wolk(0, -2, 1) + druppels(4, 6);
  else s = wolk(0, -3, 1, 'wGrijs') + '<path d="M25.500 28l-6 9h5l-2 8 8-10.500h-5l3-6.500Z" fill="#ffd34d"/>';
  return `<svg class="weer-ic" viewBox="0 0 48 48">${verloop}${s}</svg>`;
}

export function weerWoord(c) {
  if (c === 0) return 'Helder';
  if (c === 1) return 'Vrijwel helder';
  if (c === 2) return 'Half bewolkt';
  if (c === 3) return 'Bewolkt';
  if (c <= 48) return 'Mist';
  if (c <= 57) return 'Motregen';
  if (c <= 63) return 'Regen';
  if (c <= 67) return 'Zware regen';
  if (c <= 77) return 'Sneeuw';
  if (c <= 82) return 'Buien';
  if (c <= 86) return 'Sneeuwbuien';
  return 'Onweer';
}
