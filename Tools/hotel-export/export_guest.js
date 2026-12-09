// 探索モードの人物（浴衣の宿泊客）を Unity 用に書き出す。部位ごと（腰から上・すそ・頭・腕・足）に節点を分け、
// 各節点の原点＝その部位の回転中心（世界の向きにそろえる）。Unity 座標＝(−x, y, z)（右手系→左手系＋前を +Z）。
import * as THREE from 'three';
import { makeGuest } from './character.js';

function b64(buf) { let s = ''; const u = new Uint8Array(buf); for (let i = 0; i < u.length; i += 0x8000) s += String.fromCharCode.apply(null, u.subarray(i, i + 0x8000)); return btoa(s); }

window.__exportGuest = (proportion = 'natural') => {
  const { g } = makeGuest();
  const up = g.children[0], feet = g.children.slice(1, 3);
  const skirt = up.children[0];
  const groups = up.children.filter((o) => o.isGroup);
  const head = groups.find((o) => Math.abs(o.position.y - 1.455) < 1e-3);
  if (proportion === 'natural') {
    // About 6.8 heads instead of the map's softer, larger head: same design, less doll-like next to real architecture.
    head.scale.setScalar(0.8); head.position.y = 1.515;
    const neck = up.children.find((o) => o.isMesh && o.geometry.type === 'CylinderGeometry' && Math.abs(o.position.y - 1.31) < 1e-3);
    if (neck) { neck.position.y = 1.345; neck.scale.y = 1.55; }
  }
  g.updateMatrixWorld(true);
  const arms = groups.filter((o) => Math.abs(o.position.y - 1.215) < 1e-3).sort((a, b) => a.position.x - b.position.x);
  // 名前は Unity 側（キャラクターの右＝ Unity の +X）で付ける：three の x<0 が右。
  const nodes = [
    { o: up, name: 'Up', parent: null }, { o: skirt, name: 'Skirt', parent: 'Up' }, { o: head, name: 'Head', parent: 'Up' },
    { o: arms[0], name: 'Arm.R', parent: 'Up' }, { o: arms[1], name: 'Arm.L', parent: 'Up' },
    { o: feet[0].position.x < 0 ? feet[0] : feet[1], name: 'Foot.R', parent: null }, { o: feet[0].position.x < 0 ? feet[1] : feet[0], name: 'Foot.L', parent: null },
  ];
  const owner = (m) => { for (let q = m; q; q = q.parent) { const n = nodes.find((n) => n.o === q); if (n) return n; } return nodes[0]; };
  const mats = [], matIndex = new Map();
  const matOf = (m) => { if (!matIndex.has(m)) { matIndex.set(m, mats.length); mats.push({ name: m.name, color: '#' + m.color.getHexString(), roughness: m.roughness, doubleSided: m.side === THREE.DoubleSide }); } return matIndex.get(m); };
  const buckets = new Map();   // node name -> mat -> {pos, nrm, idx}
  const v = new THREE.Vector3(), n3 = new THREE.Vector3(), nm = new THREE.Matrix3();
  g.traverse((m) => {
    if (!m.isMesh) return;
    const node = owner(m), origin = new THREE.Vector3().setFromMatrixPosition(node.o.matrixWorld);
    const mi = matOf(m.material);
    if (!buckets.has(node.name)) buckets.set(node.name, new Map());
    const per = buckets.get(node.name);
    if (!per.has(mi)) per.set(mi, { pos: [], nrm: [], idx: [] });
    const b = per.get(mi);
    const geo = m.geometry.index ? m.geometry : m.geometry;   // indexed or not
    const P = geo.attributes.position, N = geo.attributes.normal;
    nm.getNormalMatrix(m.matrixWorld);
    const base = b.pos.length / 3;
    for (let i = 0; i < P.count; i++) {
      v.fromBufferAttribute(P, i).applyMatrix4(m.matrixWorld).sub(origin);
      n3.fromBufferAttribute(N, i).applyMatrix3(nm).normalize();
      b.pos.push(-v.x, v.y, v.z); b.nrm.push(-n3.x, n3.y, n3.z);
    }
    const tri = [];
    if (geo.index) for (let i = 0; i < geo.index.count; i++) tri.push(geo.index.getX(i)); else for (let i = 0; i < P.count; i++) tri.push(i);
    for (let i = 0; i < tri.length; i += 3) b.idx.push(base + tri[i], base + tri[i + 2], base + tri[i + 1]);   // winding reversed (mirror)
    if (m.material.side === THREE.DoubleSide) {   // back faces as real triangles
      const base2 = b.pos.length / 3;
      for (let i = 0; i < P.count; i++) { b.pos.push(b.pos[(base + i) * 3], b.pos[(base + i) * 3 + 1], b.pos[(base + i) * 3 + 2]); b.nrm.push(-b.nrm[(base + i) * 3], -b.nrm[(base + i) * 3 + 1], -b.nrm[(base + i) * 3 + 2]); }
      for (let i = 0; i < tri.length; i += 3) b.idx.push(base2 + tri[i], base2 + tri[i + 1], base2 + tri[i + 2]);
    }
  });
  // OHT1 like the hotel chunks
  const chunks = []; let off = 0; const push = (ab) => { const at = off; chunks.push(ab); off += ab.byteLength; const pad = (4 - (off % 4)) % 4; if (pad) { chunks.push(new ArrayBuffer(pad)); off += pad; } return at; };
  const outNodes = [];
  for (const nd of nodes) {
    const w = new THREE.Vector3().setFromMatrixPosition(nd.o.matrixWorld);
    const parts = [];
    for (const [mi, b] of buckets.get(nd.name) || []) {
      const nrm = new Int8Array(b.nrm.length); for (let i = 0; i < b.nrm.length; i++) nrm[i] = Math.round(Math.max(-1, Math.min(1, b.nrm[i])) * 127);
      parts.push({ mat: mi, vcount: b.pos.length / 3, icount: b.idx.length, pos: push(new Float32Array(b.pos).buffer), nrm: push(nrm.buffer), idx: push(new Uint32Array(b.idx).buffer), uv: -1, col: -1 });
    }
    outNodes.push({ name: nd.name, kind: 'character', id: 'guest/' + nd.name, parent: nd.parent || '', floor: 0, roomId: '', pivot: [-w.x, w.y, w.z], size: [0, 0, 0], parts });
  }
  const header = new TextEncoder().encode(JSON.stringify({ chunk: 'Guest', floor: 0, materials: mats, nodes: outNodes }));
  const total = 8 + header.length + off, out = new Uint8Array(total), dv = new DataView(out.buffer);
  out.set([79, 72, 84, 49], 0); dv.setUint32(4, header.length, true); out.set(header, 8);
  let at = 8 + header.length; for (const c of chunks) { out.set(new Uint8Array(c), at); at += c.byteLength; }
  return { bin: b64(out.buffer), materials: mats, nodes: outNodes.map((n) => ({ name: n.name, pivot: n.pivot, parts: n.parts.length, verts: n.parts.reduce((s, p) => s + p.vcount, 0) })) };
};
window.__exportReady = true;
