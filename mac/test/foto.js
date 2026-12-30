// Start DIXOS, maakt van elk scherm een foto en meldt fouten. Gebruik: node test/foto.js
const { _electron } = require('playwright');
const fs = require('fs');
const os = require('os');
const path = require('path');

(async () => {
  const uit = path.join(__dirname, 'uit'), gegevens = fs.mkdtempSync(path.join(os.tmpdir(), 'dixos-'));
  fs.mkdirSync(uit, { recursive: true });
  const a = await _electron.launch({
    executablePath: require('electron'),
    args: [path.join(__dirname, '..'), '--user-data-dir=' + gegevens, ...(process.platform === 'linux' ? ['--no-sandbox'] : [])],
    env: { ...process.env, DIXOS_PROEF_PANEEL: process.env.DIXOS_PROEF_PANEEL || '1080x1920',
      DIXOS_ACHTERGROND: process.env.DIXOS_ACHTERGROND || path.join(__dirname, '../../Inlogscherm/DIXOS-inlogscherm.png') }
  });
  const fouten = [];
  a.process().stdout.on('data', d => process.stdout.write('  app: ' + d));
  const volg = p => {
    p.on('pageerror', e => fouten.push(e.message));
    p.on('console', m => m.type() === 'error' && fouten.push(m.text()));
  };
  a.on('window', volg);
  await a.firstWindow();
  a.windows().forEach(volg);
  await new Promise(r => setTimeout(r, 9000));
  // Sluit het welkomstscherm, zodat het startscherm zelf op de foto komt
  for (const p of a.windows())
    if (p.url().includes('home')) await p.getByText('Beginnen', { exact: true }).click().catch(() => { });
  await new Promise(r => setTimeout(r, 2500));
  for (const p of a.windows()) {
    const naam = p.url().includes('philips') ? 'paneel' : 'start';
    await p.screenshot({ path: path.join(uit, naam + '.png') });
    console.log('foto', naam);
  }
  console.log(fouten.length ? 'FOUTEN:\n' + fouten.join('\n') : 'geen fouten');
  await a.close();
})();
