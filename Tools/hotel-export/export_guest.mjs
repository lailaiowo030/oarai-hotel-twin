// 浴衣の宿泊客を Unity 用に書き出す：node export_guest.mjs <repo root> [natural|map] → <root>/HotelSource/Guest.bin.gz
import fs from 'fs'; import path from 'path'; import zlib from 'zlib'; import { build } from 'esbuild'; import { chromium } from 'playwright-core';
const ROOT = process.argv[2] || '/home/user/OaraiHotelTwin';
const PROPORTION = process.argv[3] || 'natural';   // 'natural' (about 6.8 heads) or 'map' (as in the 3D map)
const SRC = new URL('./src/', import.meta.url).pathname, IN = new URL('./inputs/', import.meta.url).pathname;
const data = fs.readFileSync(IN + 'data.pinned.js', 'utf8'), nav = fs.readFileSync(IN + 'mapnav.pinned.js', 'utf8');
const r = await build({ entryPoints: [SRC + 'export_guest.js'], bundle: true, format: 'iife', write: false, target: 'es2020', legalComments: 'none' });
const safe = (s) => s.replace(/<\/script/gi, '<\\/script');
fs.mkdirSync('/tmp/m3d/dist', { recursive: true });
fs.writeFileSync('/tmp/m3d/dist/export_guest.html', `<!doctype html><meta charset="utf-8"><body><script>${safe(data)}</script><script>${safe(nav)}</script><script>${safe(r.outputFiles[0].text)}</script>`);
const b = await chromium.launch({ executablePath: '/usr/bin/google-chrome', args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--no-sandbox'] });
const p = await b.newPage();
p.on('pageerror', (e) => console.log('[pageerror]', e.message.slice(0, 600)));
p.on('console', (m) => { if (m.type() === 'error') console.log('[error]', m.text().slice(0, 300)); });
await p.goto('file:///tmp/m3d/dist/export_guest.html');
await p.waitForFunction('window.__exportReady === true', null, { timeout: 60000 });
const res = await p.evaluate(`window.__exportGuest(${JSON.stringify(PROPORTION)})`);
const gz = zlib.gzipSync(Buffer.from(res.bin, 'base64'), { level: 9 });
fs.writeFileSync(path.join(ROOT, 'HotelSource', 'Guest.bin.gz'), gz);
console.log(JSON.stringify(res.nodes), JSON.stringify(res.materials.map((m) => m.name)), 'gz', gz.length);
await b.close();
