// De schermen praten met dit programma via window.dixos, zoals op Windows via window.chrome.webview.
const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('dixos', {
  postMessage: m => ipcRenderer.send('dixos', m),
  addEventListener: (soort, f) => {
    if (soort === 'message') ipcRenderer.on('dixos', (_, data) => f({ data }));
  }
});
