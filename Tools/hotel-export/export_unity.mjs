// 3D 館内図を Unity 用に書き出す：node export_unity.mjs <repo root>
// 出力：<root>/HotelSource/{Site,Floor_n}.bin.gz、materials.json、textures/*.png、<root>/Assets/_Project/Data/Hotel/hotel_data.json
import fs from 'fs'; import path from 'path'; import zlib from 'zlib'; import { build } from 'esbuild'; import { chromium } from 'playwright-core';
const ROOT = process.argv[2] || '/home/user/OaraiHotelTwin';
const SRC = new URL('./src/', import.meta.url).pathname, IN = new URL('./inputs/', import.meta.url).pathname;
const data = fs.readFileSync(IN + 'data.pinned.js', 'utf8'), nav = fs.readFileSync(IN + 'mapnav.pinned.js', 'utf8');
const r = await build({ entryPoints: [SRC + 'export_unity.js'], bundle: true, minify: false, format: 'iife', write: false, target: 'es2020', legalComments: 'none' });
const safe = (s) => s.replace(/<\/script/gi, '<\\/script');
fs.mkdirSync('/tmp/m3d/dist', { recursive: true });
fs.writeFileSync('/tmp/m3d/dist/export_unity.html', `<!doctype html><meta charset="utf-8"><body><script>window.__TEX_HI = 4;</script><script>${safe(data)}</script><script>${safe(nav)}</script><script>${safe(r.outputFiles[0].text)}</script>`);
const exe = '/usr/bin/google-chrome';
const b = await chromium.launch({ executablePath: exe, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--no-sandbox', '--js-flags=--max-old-space-size=8192'] });
const p = await b.newPage();
p.on('console', (m) => { if (m.type() === 'error' || m.type() === 'warning') console.log('[' + m.type() + ']', m.text().slice(0, 300)); });
p.on('pageerror', (e) => console.log('[pageerror]', e.message.slice(0, 600)));
await p.goto('file:///tmp/m3d/dist/export_unity.html');
await p.waitForFunction('window.__exportReady === true', null, { timeout: 180000 });
const t0 = Date.now();
const res = await p.evaluate('window.__exportUnity()');
console.log('export', ((Date.now() - t0) / 1000).toFixed(1), 's', JSON.stringify(res.summary));
const outDir = path.join(ROOT, 'HotelSource'), texDir = path.join(outDir, 'textures');
fs.mkdirSync(texDir, { recursive: true });
for (const f of fs.readdirSync(outDir)) if (f.endsWith('.bin.gz') && !f.startsWith('Guest')) fs.unlinkSync(path.join(outDir, f));
for (const f of fs.readdirSync(texDir)) fs.unlinkSync(path.join(texDir, f));
let total = 0;
for (const [name, b64] of Object.entries(res.chunks)) {
  const raw = Buffer.from(b64, 'base64'), gz = zlib.gzipSync(raw, { level: 9 }); total += gz.length;
  fs.writeFileSync(path.join(outDir, name + '.bin.gz'), gz);
  console.log(name.padEnd(9), JSON.stringify(res.stats[name]), 'gz', (gz.length / 1e6).toFixed(2), 'MB');
}
for (const [name, t] of Object.entries(res.textures)) fs.writeFileSync(path.join(texDir, t.file), Buffer.from(t.png.split(',')[1], 'base64'));
const textures = Object.entries(res.textures).map(([k, t]) => ({ name: k, file: t.file, avg: t.avg, alpha: t.alpha, w: t.w, h: t.h }));
fs.writeFileSync(path.join(outDir, 'materials.json'), JSON.stringify({ materials: res.materials, textures }, null, 1));
const dataDir = path.join(ROOT, 'Assets/_Project/Data/Hotel'); fs.mkdirSync(dataDir, { recursive: true });
fs.writeFileSync(path.join(dataDir, 'hotel_data.json'), JSON.stringify(res.data, null, 1));
console.log('total gz', (total / 1e6).toFixed(1), 'MB; textures', textures.length, '; materials', res.materials.length);
await b.close();
