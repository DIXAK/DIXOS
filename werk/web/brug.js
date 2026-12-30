// Verbinding tussen het scherm en het programma eromheen. Zonder programma (test in een browser) speelt demo.js de
// tegenpartij.
// Windows: window.chrome.webview. macOS: window.dixos (zie mac/preload.js).
const w = window.dixos || window.chrome && window.chrome.webview;
export const inApp = !!w;
const oren = {};
let geheugen = null, demo = null;

export function op(t, f) { (oren[t] ||= []).push(f); }

export function ontvang(m) {
  for (const f of oren[m.t] || []) {
    try {
      f(m);
    } catch (e) {
      zeg('log', { tekst: m.t + ': ' + (e.stack || e) });
      if (!inApp) console.error(e);
    }
  }
}

export function zeg(t, g = {}) {
  if (w) w.postMessage({ t, ...g }); else if (demo) demo.vraag(t, g, ontvang);
}

export async function start() {
  if (w) {
    w.addEventListener('sharedbufferreceived', e => {
      const oud = geheugen;
      geheugen = e.getBuffer();
      if (oud)
        try { w.releaseBuffer(oud); } catch { }
    });
    w.addEventListener('message', e => ontvang(e.data));
    window.addEventListener('error', e => zeg('log', { tekst: e.message + ' ' + (e.filename || '') + ':' + e.lineno }));
    window.addEventListener('unhandledrejection', e =>
      zeg('log', { tekst: String(e.reason && (e.reason.stack || e.reason)) }));
  } else demo = await import('./demo.js');
  zeg('klaar');
}

export function beeldPunten(m) { return m.punten
  || (geheugen ? new Uint8Array(geheugen, m.plek, m.w * m.h * 4) : null); }
