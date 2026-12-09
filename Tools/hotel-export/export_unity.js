/* 3D 館内図（探索モードの姿）を Unity 用に書き出す。
 * - 見え方は Stylized（角の丸い家具・植木・草花）、探索モードで足す壁・天井・窓・扉を含める。地図専用の切り口の縁などは除く。
 * - 形は頂点シェーダーでしていた面取り・丸みを焼き込み、Unity の座標（左手系：x, y, -z）に直す。
 * - 什器（tag のあるもの）は 1 つずつ別の物として、元の座標と固定の ID（階-部屋-種類-番号）を付ける。
 * - 扉は葉ごとに別の物（開き方：引き戸のずれ／開き戸の角度）。
 * 出力：チャンク（Site, Floor_1…9）ごとのバイナリ、材質の一覧、模様の PNG、hotel_data.json。 */
import * as THREE from 'three';
import { LV, ROOMS, LABELS, M, T, BUILD_OPT, buildLevels, buildSite, buildShell, lv, SHAFT } from './model.js';
import { BEVEL } from './core.js';
import { buildGrid, buildEnclosure, entranceDoors, LIFTS, STAIRS, SITE, EXIT, MW } from './walkworld.js';
import { setStyle } from './style.js';

// 材質に名前をつける（Unity 側で材質の種類を見分けるため）。形を組む前に。
for (const [k, v] of Object.entries(M)) {
  if (v && v.isMaterial) v.name = k;
  else if (v && typeof v === 'object') for (const [k2, v2] of Object.entries(v)) if (v2 && v2.isMaterial) v2.name = k + '_' + k2;
}
for (const [k, v] of Object.entries(T)) if (v && v.isMaterial) v.name = 'tex_' + k;
BUILD_OPT.stylized = true;
const scene = new THREE.Scene();
buildLevels(scene);
const site = buildSite(scene) || scene.children.find((o) => o.userData && o.userData.sea);
const shell = buildShell(scene);
setStyle(true, scene);
// 天井まで足した壁は、Unity では下の壁と同じ色にする（Web の Stylized は下の壁に上へ明るくなるぼかしがあり、その上端に合わせて 1.07 倍していた。Unity にはそのぼかしがないので、そのままだと腰の高さに明るさの段が出る）
for (const [u, m] of [[MW.wallUp, M.wall], [MW.extUp, M.ext], [MW.bohUp, M.bohSide]]) u.color.copy(m.color);
for (const l of LV) { l.g.position.y = l.y; l.g.visible = true; }
scene.updateMatrixWorld(true);

/* ---------- 探索モードの姿にそろえる ---------- */
const doorRecs = [];
for (const l of LV) {
  const grid = buildGrid(l.id, site);
  l.walk = buildEnclosure(l, grid); l.walk.group.visible = true; l.g.add(l.walk.group);
  for (const o of l.g.children) { const m = o.material, m0 = m && (m.userData.bevelOf || m); if (m0 === M.wallCap || m0 === M.ext) o.userData.skipExport = true; }
  for (const d of l.walk.doors) doorRecs.push(d);
}
for (const d of entranceDoors(site)) doorRecs.push(d);
// 外観：1〜2F の高さ（0〜8.4 m）の面は探索モードの壁に替わる。またがる面は 8.4 m より上だけ残す
const BAND = 8.4, planeSet = new Set(shell.userData.planeMats || []), clipLow = new Map();
shell.traverse((o) => {
  if (!o.isMesh || !planeSet.has(o.material)) return;
  const h = o.geometry.parameters.height, y0 = o.position.y - h / 2, y1 = o.position.y + h / 2;
  if (y0 >= -0.01 && y1 <= BAND + 0.01) o.userData.skipExport = true;
  else if (y0 < BAND - 0.01 && y1 > 0.01) clipLow.set(o, { y: BAND, h });
});
{ // 看板の塔：8.4 m より上だけ、下は外壁と同じ白の箱
  const tw = shell.userData.tower;
  if (tw) {
    const hT = tw.h - BAND; tw.mesh.scale.y = hT / tw.h; tw.mesh.position.y = BAND + hT / 2;
    const [x0, x1, z0] = tw.rect, stub = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), tw.mat);
    stub.scale.set(x1 - x0, BAND, -0.16 - z0); stub.position.set((x0 + x1) / 2 - 59, BAND / 2, 10 - (z0 - 0.16) / 2); stub.name = 'walk_tower_base'; shell.add(stub);
  }
}
// 画面専用のシェーダー（海・遠くの地面）は普通の材質に
scene.traverse((o) => {
  if (!o.isMesh || !o.material) return;
  if (o.name === 'site_sea' || o.material.isShaderMaterial) o.material = Object.assign(new THREE.MeshStandardMaterial({ color: '#2f8fb8', roughness: 0.1, transparent: true, opacity: 0.9 }), { name: 'sea' });
  else if (o.material.name === 'sty_ground') o.material = Object.assign(new THREE.MeshStandardMaterial({ color: '#b3b79a', roughness: 1 }), { name: 'far_ground' });
});
scene.updateMatrixWorld(true);

/* ---------- 材質 ---------- */
const MATS = [], matIndex = new Map(), texFiles = new Map(), TEXTURES = {};
const hex = (c) => '#' + c.getHexString();
function baseOf(m) { return (m.userData && (m.userData.bevelOf || m.userData.softOf)) || m; }
function texName(map, matName) {
  const img = map.image; if (!img || !img.getContext) return null;
  if (!texFiles.has(img)) {
    const n = 'tex_' + matName.replace(/^tex_/, '').replace(/[^A-Za-z0-9_]/g, '_') + (texFiles.size ? '' : '');
    let name = n, k = 1; while (Object.values(TEXTURES).some((t) => t.file === name + '.png')) name = n + '_' + ++k;
    const d = img.getContext('2d').getImageData(0, 0, img.width, img.height).data; let r = 0, g = 0, b = 0, a = 0, cnt = 0;
    for (let i = 0; i < d.length; i += 4) { r += d[i]; g += d[i + 1]; b += d[i + 2]; a += d[i + 3]; cnt++; }
    TEXTURES[name] = { file: name + '.png', png: img.toDataURL('image/png'), avg: '#' + [r, g, b].map((v) => Math.round(v / cnt).toString(16).padStart(2, '0')).join(''), alpha: a / cnt / 255, w: img.width, h: img.height };
    texFiles.set(img, name);
  }
  return texFiles.get(img);
}
function matId(m0) {
  const m = baseOf(m0);
  let name = m.name || ('m_' + (m.color ? m.color.getHexString() : 'x'));
  const key = m.uuid;
  if (matIndex.has(key)) return matIndex.get(key);
  // 同じ名前で中身の違う材質（複製して色を変えたもの）は名前に番号を付ける
  let unique = name, k = 1; while (MATS.some((q) => q.name === unique)) unique = name + '_' + ++k;
  const e = {
    name: unique, base: name, color: m.color ? hex(m.color) : '#ffffff', opacity: m.opacity ?? 1, transparent: !!m.transparent,
    roughness: m.roughness ?? 0.8, metalness: m.metalness ?? 0, emissive: m.emissive ? hex(m.emissive) : '#000000', emissiveIntensity: m.emissiveIntensity ?? 0,
    vertexColors: !!m.vertexColors, doubleSided: m.side === THREE.DoubleSide, alphaTest: m.alphaTest || 0, fabric: !!(m.userData && m.userData.fabric),
    map: m.map ? texName(m.map, name) : null,
  };
  if (m.map && m.map.image && m.map.image.getContext) { e.avg = TEXTURES[e.map].avg; }
  MATS.push(e); matIndex.set(key, MATS.length - 1); return MATS.length - 1;
}

/* ---------- 形の焼き込み ---------- */
const v3 = new THREE.Vector3(), n3 = new THREE.Vector3(), q4 = new THREE.Quaternion(), s3 = new THREE.Vector3(), t3 = new THREE.Vector3();
const nm3 = new THREE.Matrix3(), mTR = new THREE.Matrix4(), mW = new THREE.Matrix4();
/** 1 つの形（インスタンス 1 個分）の頂点を世界座標で返す。kind: 'plain' | 'bevel' | 'soft' | 'softcyl' */
function bakeOne(geo, world, inst, kind, aR, aArcAttr, clip, uvM) {
  const pos = geo.attributes.position, nor = geo.attributes.normal, uvA = geo.attributes.uv, col = geo.attributes.color;
  const n = pos.count, P = new Float32Array(n * 3), N = new Float32Array(n * 3), U = uvA ? new Float32Array(n * 2) : null, C = col ? new Float32Array(n * 3) : null;
  let S = [1, 1, 1];
  if (kind !== 'plain' && inst) { inst.decompose(t3, q4, s3); S = [s3.x, s3.y, s3.z]; mTR.compose(t3, q4, new THREE.Vector3(1, 1, 1)); mW.multiplyMatrices(world, mTR); }
  else if (inst) mW.multiplyMatrices(world, inst); else mW.copy(world);
  nm3.getNormalMatrix(mW);
  const bv = Math.min(BEVEL, 0.2 * Math.min(S[0], S[1], S[2]));
  for (let i = 0; i < n; i++) {
    let px = pos.getX(i), py = pos.getY(i), pz = pos.getZ(i), nx = nor ? nor.getX(i) : 0, ny = nor ? nor.getY(i) : 1, nz = nor ? nor.getZ(i) : 0;
    if (kind === 'bevel') {
      const c = [Math.sign(px), Math.sign(py), Math.sign(pz)], nn = [nx, ny, nz];
      px = c[0] * 0.5 * S[0] - bv * (c[0] - nn[0]); py = c[1] * 0.5 * S[1] - bv * (c[1] - nn[1]); pz = c[2] * 0.5 * S[2] - bv * (c[2] - nn[2]);
    } else if (kind === 'soft') {
      const hs = S.map((s) => s * 0.5), r = Math.min(aR, 0.49 * Math.min(S[0], S[1], S[2])), fl = hs.map((h) => h - r), p = [px, py, pz];
      const pm = p.map((v, k) => { const t = Math.min(1, Math.max(0, (Math.abs(v) * 2 - 0.5) * 2)); return Math.sign(v) * (fl[k] + t * r); });
      const q = pm.map((v, k) => Math.min(fl[k], Math.max(-fl[k], v))), dn = pm.map((v, k) => v - q[k]), dl = Math.hypot(dn[0], dn[1], dn[2]);
      const nn = dl > 1e-6 ? dn.map((v) => v / dl) : [nx, ny, nz];
      px = q[0] + nn[0] * r; py = q[1] + nn[1] * r; pz = q[2] + nn[2] * r; [nx, ny, nz] = nn;
    } else if (kind === 'softcyl') {
      const r = Math.min(aR, 0.49 * Math.min(S[1], 2 * Math.min(S[0], S[2]))), f = Math.hypot(px, pz) >= 0.5 ? 1 : 0, sy = Math.sign(py) || 1, arc = aArcAttr ? aArcAttr.getX(i) : 0, sn = Math.sin(arc), cs = Math.cos(arc);
      const x = px * f * (S[0] - r + r * sn), y = sy * (S[1] * 0.5 - r + r * cs), z = pz * f * (S[2] - r + r * sn);
      const nn = f > 0.5 ? [px * sn, sy * cs, pz * sn] : [0, sy, 0];
      px = x; py = y; pz = z; [nx, ny, nz] = nn;
    }
    v3.set(px, py, pz).applyMatrix4(mW); n3.set(nx, ny, nz).applyMatrix3(nm3).normalize();
    if (clip && v3.y < clip.y) { if (U) clip.dv = (clip.y - v3.y) / clip.h; v3.y = clip.y; } else if (clip) clip.dv = 0;
    P[i * 3] = v3.x; P[i * 3 + 1] = v3.y; P[i * 3 + 2] = v3.z; N[i * 3] = n3.x; N[i * 3 + 1] = n3.y; N[i * 3 + 2] = n3.z;
    if (U) {
      let u = uvA.getX(i), v = uvA.getY(i) + (clip ? clip.dv : 0);
      if (uvM) { const e = uvM.elements, uu = e[0] * u + e[3] * v + e[6], vv = e[1] * u + e[4] * v + e[7]; u = uu; v = vv; }
      U[i * 2] = u; U[i * 2 + 1] = v;
    }
    if (C) { C[i * 3] = col.getX(i); C[i * 3 + 1] = col.getY(i); C[i * 3 + 2] = col.getZ(i); }
  }
  let I;
  if (geo.index) I = Array.from(geo.index.array); else { I = new Array(n); for (let i = 0; i < n; i++) I[i] = i; }
  return { P, N, U, C, I, n };
}

/* ---------- 出力のまとまり（ノード） ---------- */
const CHUNKS = new Map();   // chunk -> Map(key -> node)
const FURN = [];            // 什器の記録
function chunkOf(name) { if (!CHUNKS.has(name)) CHUNKS.set(name, new Map()); return CHUNKS.get(name); }
function nodeOf(chunk, key, init) { const c = chunkOf(chunk); if (!c.has(key)) c.set(key, { ...init(), parts: new Map() }); return c.get(key); }
function addPart(node, mi, b, color, sway) {
  if (!node.parts.has(mi)) node.parts.set(mi, { P: [], N: [], U: [], C: [], I: [], n: 0, hasU: false, hasC: false });
  const p = node.parts.get(mi), base = p.n;
  for (let i = 0; i < b.n; i++) {
    p.P.push(b.P[i * 3], b.P[i * 3 + 1], b.P[i * 3 + 2]); p.N.push(b.N[i * 3], b.N[i * 3 + 1], b.N[i * 3 + 2]);
    if (b.U) { p.U.push(b.U[i * 2], b.U[i * 2 + 1]); p.hasU = true; } else p.U.push(0, 0);
    const vc = b.C ? [b.C[i * 3], b.C[i * 3 + 1], b.C[i * 3 + 2]] : [1, 1, 1], ic = color || [1, 1, 1];
    const a = sway ? sway(i) : 0;
    p.C.push(vc[0] * ic[0], vc[1] * ic[1], vc[2] * ic[2], a); if (b.C || color || sway) p.hasC = true;
  }
  for (const k of b.I) p.I.push(base + k);
  p.n += b.n;
}

const CELL = 16, SITE_CELL = 40;
const VEG = new Set(['leaf', 'pine', 'sty_leaf', 'sty_leaf_outdoor', 'sty_foliage', 'sty_needle', 'sty_grass', 'sty_flower', 'sty_stem', 'grass_tuft']);
const TRUNK = new Set(['trunk', 'sty_limb', 'sty_trunk']);
const WATER = new Set(['water', 'poolWater', 'onsen', 'sea']);
const GROUND = new Set(['base', 'road', 'asphalt', 'line', 'ground', 'grass', 'sand', 'sandW', 'far_ground', 'tex_pave', 'tex_beach', 'deck', 'tex_deck', 'tex_poolDeck', 'lawn']);
function staticKind(mname, chunk) {
  const n = mname.replace(/_\d+$/, '').replace(/_fabric$/, '');
  if (WATER.has(n)) return 'water';
  if (/glass|mirror/i.test(n)) return 'glass';
  if (VEG.has(n) || /^sty_(leaf|grass|flower|stem|needle|foliage)/.test(n)) return 'vegetation';
  if (TRUNK.has(n)) return 'trunk';
  if (chunk === 'Site' && GROUND.has(n)) return 'ground';
  if (/halo|flame/.test(n)) return 'decor';
  return 'architecture';
}
const SWAY_KINDS = new Set(['leaf', 'leafS', 'tuft', 'needle', 'stem', 'head']);

// どのチャンクか（階のグループ・敷地・外観）
const chunkRoot = new Map();
for (const l of LV) chunkRoot.set(l.g, 'Floor_' + l.id);
chunkRoot.set(site, 'Site'); chunkRoot.set(shell, 'Site');
function chunkFor(o) { for (let q = o; q; q = q.parent) if (chunkRoot.has(q)) return chunkRoot.get(q); return null; }
function hidden(o) { for (let q = o; q; q = q.parent) { if (!q.visible || q.userData.skipExport || q.userData.classicOnly || q.userData.mapOnly) return true; } return false; }   // 地図だけの形（ロビーの出口のガラス・2F 吹き抜けの壁）は探索モードと同じく出さない
// 扉の葉
const doorOf = new Map();
doorRecs.forEach((d, i) => doorOf.set(d.o, i));
function doorFor(o) { for (let q = o; q; q = q.parent) if (doorOf.has(q)) return doorOf.get(q); return -1; }
const LAMPS = [];
const floorOfChunk = (c) => (c.startsWith('Floor_') ? +c.slice(6) : 0);
function roomAtPlan(floor, X, Z) {
  for (const r of ROOMS) if ((r.lvl === floor || (floor <= 1 && r.out && r.lvl === 1)) && X >= r.rect[0] && X <= r.rect[1] && Z >= r.rect[2] && Z <= r.rect[3]) return r.id;
  return null;
}
const wingAt = (X) => (X < 40 ? 'east' : X < 82 ? 'central' : 'west');

const tagNodes = new Map();   // tag.id -> node
const counters = new Map();
function furnitureNode(chunk, tag, center) {
  if (tagNodes.has(tag.id)) return tagNodes.get(tag.id);
  const floor = floorOfChunk(chunk) || 1, X = center.x + 59, Z = 10 - center.z;
  const room = roomAtPlan(floor, X, Z) || wingAt(X);
  const kind = tag.kind === 'lift' ? 'liftshaft' : tag.kind;
  const base = `${floor}F-${room}-${kind}`, k = (counters.get(base) || 0) + 1; counters.set(base, k);
  const id = `${base}-${String(k).padStart(2, '0')}`;
  const node = nodeOf(chunk, 'F:' + tag.id, () => ({ name: id, kind: kind === 'liftshaft' ? 'architecture' : kind, id, floor, roomId: room, tagSeq: tag.id }));
  tagNodes.set(tag.id, node); return node;
}

const world = new THREE.Matrix4(), inst = new THREE.Matrix4(), ctr = new THREE.Vector3();
let meshes = 0, instances = 0;
scene.traverse((o) => {
  if (!(o.isMesh || o.isInstancedMesh) || o.isSprite) return;
  const chunk = chunkFor(o); if (!chunk) return;
  if (o.name === 'sty_halos' || (o.material && o.material.name === 'sty_halo')) {   // 灯りのにじみ → 灯りの位置として記録
    if (o.isInstancedMesh) for (let i = 0; i < o.count; i++) { o.getMatrixAt(i, inst); inst.premultiply(o.matrixWorld); inst.decompose(t3, q4, s3); const c = new THREE.Color(); if (o.instanceColor) o.getColorAt(i, c); LAMPS.push({ chunk, x: t3.x, y: t3.y, z: -t3.z, size: s3.x, color: hex(c) }); }
    return;
  }
  if (hidden(o)) return;
  const mat = o.material; if (!mat || Array.isArray(mat)) return;
  const mi = matId(mat), mname = MATS[mi].name, geo = o.geometry;
  const bm = baseOf(mat); let uvM = null; if (bm.map) { bm.map.updateMatrix(); uvM = bm.map.matrix; }
  const kind = mat.userData && mat.userData.bevelOf && geo.userData.bevel ? 'bevel' : mat.userData && mat.userData.softOf ? (geo.attributes.aArc ? 'softcyl' : 'soft') : 'plain';
  const di = doorFor(o);
  const swayKind = o.name && o.name.startsWith('sty_') ? o.name.slice(4) : null;
  const swayFn = swayKind && SWAY_KINDS.has(swayKind) ? (pos) => (i) => Math.max(0, Math.min(1, pos.getY(i))) : null;
  world.copy(o.matrixWorld); meshes++;
  const tags = o.userData.tags;
  const count = o.isInstancedMesh ? o.count : 1;
  for (let i = 0; i < count; i++) {
    let im = null; if (o.isInstancedMesh) { o.getMatrixAt(i, inst); im = inst; instances++; }
    const aR = geo.attributes.aR ? geo.attributes.aR.getX(i) : 0;
    const b = bakeOne(geo, world, im, kind, aR, geo.attributes.aArc, clipLow.get(o) ? { ...clipLow.get(o) } : null, uvM);
    let color = null; if (o.isInstancedMesh && o.instanceColor) { const c = new THREE.Color(); o.getColorAt(i, c); color = [c.r, c.g, c.b]; }
    const sway = swayFn ? swayFn(geo.attributes.position) : null;
    let node;
    if (di >= 0) node = nodeOf(chunk, 'D:' + di, () => ({ name: 'Door_' + di, kind: 'door', door: di }));
    else if (tags && tags[i]) { ctr.set(0, 0, 0); for (let k = 0; k < b.n; k++) { ctr.x += b.P[k * 3]; ctr.y += b.P[k * 3 + 1]; ctr.z += b.P[k * 3 + 2]; } ctr.multiplyScalar(1 / b.n); node = furnitureNode(chunk, tags[i], ctr); }
    else {
      const sk = staticKind(mname, chunk);
      // 置き場所のます（インスタンスは中心、ふつうの形は三角形ごとに分ける）
      if (o.isInstancedMesh || b.n < 400) {
        let cx = 0, cz = 0; for (let k = 0; k < b.n; k++) { cx += b.P[k * 3]; cz += b.P[k * 3 + 2]; } cx /= b.n; cz /= b.n;
        const cs = chunk === 'Site' ? SITE_CELL : CELL, key = `S:${sk}:${Math.floor(cx / cs)}:${Math.floor(cz / cs)}`;
        node = nodeOf(chunk, key, () => ({ name: `${sk}_${Math.floor(cx / cs)}_${Math.floor(cz / cs)}`, kind: sk }));
      } else { splitByCell(chunk, sk, mi, b, color, sway); continue; }
    }
    addPart(node, mi, b, color, sway);
  }
});
function splitByCell(chunk, sk, mi, b, color, sway) {
  const cs = chunk === 'Site' ? SITE_CELL : CELL, groups = new Map();
  for (let t = 0; t < b.I.length; t += 3) {
    const a = b.I[t], c = b.I[t + 1], d = b.I[t + 2];
    const cx = (b.P[a * 3] + b.P[c * 3] + b.P[d * 3]) / 3, cz = (b.P[a * 3 + 2] + b.P[c * 3 + 2] + b.P[d * 3 + 2]) / 3;
    // 大きな面（遠くの地面・海）は 1 つのますにまとめる
    const big = Math.max(Math.abs(b.P[a * 3] - b.P[c * 3]), Math.abs(b.P[a * 3 + 2] - b.P[d * 3 + 2])) > 400;
    const key = big ? 'far' : `${Math.floor(cx / cs)}:${Math.floor(cz / cs)}`;
    if (!groups.has(key)) groups.set(key, []); groups.get(key).push(a, c, d);
  }
  for (const [key, tris] of groups) {
    const remap = new Map(), sub = { P: [], N: [], U: b.U ? [] : null, C: b.C ? [] : null, I: [], n: 0 };
    for (const v of tris) {
      if (!remap.has(v)) { remap.set(v, sub.n++); sub.P.push(b.P[v * 3], b.P[v * 3 + 1], b.P[v * 3 + 2]); sub.N.push(b.N[v * 3], b.N[v * 3 + 1], b.N[v * 3 + 2]); if (b.U) sub.U.push(b.U[v * 2], b.U[v * 2 + 1]); if (b.C) sub.C.push(b.C[v * 3], b.C[v * 3 + 1], b.C[v * 3 + 2]); }
      sub.I.push(remap.get(v));
    }
    const nk = `S:${sk}:${key}`, node = nodeOf(chunk, nk, () => ({ name: `${sk}_${key.replace(':', '_')}`, kind: sk }));
    addPart(node, mi, { P: sub.P, N: sub.N, U: sub.U, C: sub.C, I: sub.I, n: sub.n }, color, sway ? () => 0 : null);
  }
}

/* ---------- 書き出し（Unity の座標：x, y, -z。三角形の向きを逆に） ---------- */
function encodeChunk(name, nodes) {
  const header = { chunk: name, floor: floorOfChunk(name), nodes: [] }, blobs = []; let off = 0;
  const push = (typed) => { const pad = (4 - (off % 4)) % 4; if (pad) { blobs.push(new Uint8Array(pad)); off += pad; } const u8 = new Uint8Array(typed.buffer, typed.byteOffset, typed.byteLength); blobs.push(u8); const at = off; off += u8.byteLength; return at; };
  for (const node of nodes.values()) {
    // 基準点：箱の底面の中心（扉は葉のグループの原点）
    let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9, z0 = 1e9, z1 = -1e9;
    for (const p of node.parts.values()) for (let i = 0; i < p.n; i++) { const x = p.P[i * 3], y = p.P[i * 3 + 1], z = -p.P[i * 3 + 2]; x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); z0 = Math.min(z0, z); z1 = Math.max(z1, z); }
    let pivot = [(x0 + x1) / 2, y0, (z0 + z1) / 2];
    if (node.kind === 'door') { const d = doorRecs[node.door], w = new THREE.Vector3(); d.o.getWorldPosition(w); pivot = [w.x, w.y, -w.z]; }
    const out = { name: node.name, kind: node.kind, id: node.id || null, floor: node.floor ?? header.floor, roomId: node.roomId || null, pivot, size: [x1 - x0, y1 - y0, z1 - z0], parts: [] };
    if (node.kind === 'door') {
      const d = doorRecs[node.door];
      out.door = { index: node.door, type: d.type, floor: d.lvl, x: d.X, z: d.Z, reach: d.reach, lift: d.lift || null,
        slide: d.type === 'slide' ? [d.dx || 0, 0, -(d.dz || 0)] : null, slideIn: d.dzIn ? -d.dzIn : 0, hingeDeg: d.type === 'hinge' ? -(d.swing || 0) * 180 / Math.PI : 0 };
      out.id = `${d.lvl}F-door-${String(node.door).padStart(3, '0')}`;
    }
    for (const [mi, p] of node.parts) {
      const P = new Float32Array(p.n * 3), N = new Int8Array(p.n * 3), I = new Uint32Array(p.I.length);
      for (let i = 0; i < p.n; i++) {
        P[i * 3] = p.P[i * 3] - pivot[0]; P[i * 3 + 1] = p.P[i * 3 + 1] - pivot[1]; P[i * 3 + 2] = -p.P[i * 3 + 2] - pivot[2];
        N[i * 3] = Math.round(p.N[i * 3] * 127); N[i * 3 + 1] = Math.round(p.N[i * 3 + 1] * 127); N[i * 3 + 2] = Math.round(-p.N[i * 3 + 2] * 127);
      }
      for (let t = 0; t < p.I.length; t += 3) { I[t] = p.I[t]; I[t + 1] = p.I[t + 2]; I[t + 2] = p.I[t + 1]; }
      const part = { mat: mi, vcount: p.n, icount: p.I.length, pos: push(P), nrm: push(N), idx: push(I), uv: -1, col: -1 };
      if (p.hasU && MATS[mi].map) { const map = MATS[mi]; part.uv = push(Float32Array.from(p.U)); }
      if (p.hasC) { const C = new Uint8Array(p.n * 4); for (let i = 0; i < p.n * 4; i++) C[i] = Math.max(0, Math.min(255, Math.round(p.C[i] * 255))); part.col = push(C); }
      out.parts.push(part);
    }
    header.nodes.push(out);
  }
  const hj = new TextEncoder().encode(JSON.stringify(header)), total = 8 + hj.length + off, buf = new Uint8Array(total), dv = new DataView(buf.buffer);
  buf.set([79, 72, 84, 49], 0); dv.setUint32(4, hj.length, true); buf.set(hj, 8); let at = 8 + hj.length;
  for (const b of blobs) { buf.set(b, at); at += b.byteLength; }
  return { buf, stats: { nodes: header.nodes.length, verts: header.nodes.reduce((s, n) => s + n.parts.reduce((t, p) => t + p.vcount, 0), 0), tris: header.nodes.reduce((s, n) => s + n.parts.reduce((t, p) => t + p.icount / 3, 0), 0) } };
}

/* 模様の材質の UV：テクスチャの行列（repeat・rotation）を焼き込む */
scene.traverse(() => {});

/* ---------- 館のデータ（hotel_data.json） ---------- */
const L4 = (o, fb) => ({ zh: (o && o.zh) || fb || '', ja: (o && o.ja) || fb || '', en: (o && o.en) || fb || '', ko: (o && o.ko) || fb || '' });
const FLOOR_NAMES = { 1: L4({ zh: '1F 大廳樓層', ja: '1F ロビー階', en: '1F Lobby', ko: '1F 로비층' }), 2: L4({ zh: '2F 餐廳・宴會', ja: '2F ダイニング・宴会場', en: '2F Dining & Banquet', ko: '2F 다이닝・연회장' }), 9: L4({ zh: '9F 展望大浴場', ja: '9F 展望大浴場', en: '9F Panoramic Bath', ko: '9F 전망 대욕장' }) };
const rect = (r) => ({ x0: r[0], x1: r[1], z0: r[2], z1: r[3] });
function hotelData() {
  const floors = LV.map((l) => ({ id: l.id, elevation: l.y, height: l.h, rects: l.rects.map(rect), name: FLOOR_NAMES[l.id] || L4({ zh: `${l.id}F 客房樓層`, ja: `${l.id}F 客室階`, en: `${l.id}F Guest Rooms`, ko: `${l.id}F 객실층` }) }));
  const rooms = ROOMS.map((r) => ({ id: r.id, floor: r.lvl, rect: rect(r.rect), outdoor: !!r.out, open: !!r.open, category: r.cat || 'service', icon: r.icon || '', name: L4(r.name, r.id), labelX: r.cx, labelZ: r.cz }));
  const facilities = []; for (const r of ROOMS) for (const p of r.places || []) facilities.push({ id: p, roomId: r.id, category: r.cat || 'service', floor: r.lvl, x: r.cx, z: r.cz, name: L4(r.name, p) });
  const elevators = LIFTS.map((s) => ({ id: s.id, wing: s.id === 'east' ? 'east' : 'west', x: s.X, z: s.Z, floors: LV.filter((l) => l.id <= s.top && (s.id === 'east' || l.rects.some((q) => s.X >= q[0] && s.X <= q[1] && s.Z >= q[2] && s.Z <= q[3]))).map((l) => l.id) }));
  const stairs = STAIRS.map((s) => ({ id: s.id, fromFloor: 1, toFloor: 2, x: (s.foot[0] + s.foot[1]) / 2, z: (s.foot[2] + s.foot[3]) / 2 }));
  const sp = (id, floor, x, z, yaw, name) => ({ id, floor, x, y: floor === 1 ? 0 : lv(floor).y, z, yaw, name });
  const spawns = [
    sp('entrance', 1, 67.2, -9, 0, L4({ zh: '正門', ja: '正面玄関', en: 'Main entrance', ko: '정문 현관' })),
    sp('lobby', 1, 74.5, 19.5, 0, L4({ zh: '主大廳', ja: 'メインロビー', en: 'Main Lobby', ko: '메인 로비' })),
    sp('terrace', 1, 63, 28.5, 0, L4({ zh: '花園露台', ja: 'ガーデンテラス', en: 'Garden Terrace', ko: '가든 테라스' })),
    sp('pool', 1, 28.4, 31.6, 0, L4({ zh: '泳池', ja: 'プール', en: 'Pool', ko: '수영장' })),
    sp('beach', 1, 62, 47, 0, L4({ zh: '海・沙灘', ja: '海・砂浜', en: 'Sea & beach', ko: '바다・해변' })),
    sp('dining', 2, 19.5, 15.6, 0, L4({ zh: '餐廳', ja: 'ダイニング', en: 'Dining', ko: '다이닝' })),
    sp('bath', 9, 20, 16, 0, L4({ zh: '展望大浴場', ja: '展望大浴場', en: 'Panoramic Bath', ko: '전망 대욕장' })),
  ];
  for (let k = 3; k <= 8; k++) spawns.push(sp('floor' + k, k, 36.5, 13.4, 90, L4({ zh: `${k}F 電梯廳`, ja: `${k}F エレベーターホール`, en: `${k}F Lift hall`, ko: `${k}F 엘리베이터 홀` })));
  const furniture = [];
  for (const [chunk, nodes] of CHUNKS) for (const n of nodes.values()) if (n.id && n.kind !== 'door') {
    let x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9, z0 = 1e9, z1 = -1e9;
    for (const p of n.parts.values()) for (let i = 0; i < p.n; i++) { x0 = Math.min(x0, p.P[i * 3]); x1 = Math.max(x1, p.P[i * 3]); y0 = Math.min(y0, p.P[i * 3 + 1]); y1 = Math.max(y1, p.P[i * 3 + 1]); z0 = Math.min(z0, p.P[i * 3 + 2]); z1 = Math.max(z1, p.P[i * 3 + 2]); }
    furniture.push({ id: n.id, kind: n.kind, floor: n.floor, roomId: n.roomId, x: (x0 + x1) / 2 + 59, y: (y0 + y1) / 2 - (n.floor > 1 ? lv(n.floor).y : 0), z: 10 - (z0 + z1) / 2, sx: x1 - x0, sy: y1 - y0, sz: z1 - z0 });
  }
  const doors = doorRecs.map((d, i) => ({ id: `${d.lvl}F-door-${String(i).padStart(3, '0')}`, floor: d.lvl, type: d.type, automatic: true, x: d.X, z: d.Z, openX: d.type === 'slide' ? d.dx || 0 : 0, openZ: d.type === 'slide' ? -(d.dz || 0) : 0, elevatorId: d.lift || '' }));
  const lamps = LAMPS.map((l) => ({ floor: floorOfChunk(l.chunk), x: l.x, y: l.y, z: l.z, size: l.size, color: l.color }));
  return { version: new Date().toISOString().slice(0, 10), source: '3D 館内図（探索モード・Stylized）', site: { x0: SITE[0], x1: SITE[1], z0: SITE[2], z1: SITE[3] }, floors, rooms, facilities, elevators, stairs, spawns, furniture, doors, lamps };
}

window.__exportUnity = () => {
  const out = { chunks: {}, stats: {} };
  for (const [name, nodes] of CHUNKS) {
    const { buf, stats } = encodeChunk(name, nodes); let s = ''; const CH = 0x8000;
    for (let i = 0; i < buf.length; i += CH) s += String.fromCharCode.apply(null, buf.subarray(i, i + CH));
    out.chunks[name] = btoa(s); out.stats[name] = { ...stats, bytes: buf.length };
  }
  out.materials = MATS; out.textures = TEXTURES; out.data = hotelData();
  out.summary = { meshes, instances, doors: doorRecs.length, lamps: LAMPS.length, furniture: out.data.furniture.length, materials: MATS.length, textures: Object.keys(TEXTURES).length };
  return out;
};
window.__exportReady = true;
