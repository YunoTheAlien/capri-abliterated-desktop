// A body part grown in bits: its stock boxes filled into bits a sixteenth of a block, kept in 16 x 16 x 16 chunks so
// only the space used costs memory, each chunk one mesh hung on the part. Bits go as far as the reach past the stock
// box, and a figure's bits stop at its limit; both are settings, raised as far as wished.
import * as THREE from './shared/three.module.min.js';

export const GROW = { reach: 500, cap: 1000000 };
try { const k = JSON.parse(localStorage.getItem('placer.grow') || '{}') || {}; growSet(k.reach, k.cap); } catch (e) {}
// The reach in bits past a part's stock box and the bits a figure may hold, kept; each held to a sane span.
export function growSet(reach, cap) {
  if (Number.isFinite(+reach) && reach !== null) GROW.reach = Math.max(16, Math.min(60000, Math.round(+reach)));
  if (Number.isFinite(+cap) && cap !== null) GROW.cap = Math.max(1000, Math.min(100000000, Math.round(+cap)));
  try { localStorage.setItem('placer.grow', JSON.stringify(GROW)); } catch (e) {}
  return { reach: GROW.reach, cap: GROW.cap };
}
const C = 16, CC = C * C * C, OFF = 65536, SPAN = 131072;
export const growKey = (x, y, z) => ((x + OFF) * SPAN + (y + OFF)) * SPAN + (z + OFF);
const chunkKey = (cx, cy, cz) => cx + ',' + cy + ',' + cz;
const inChunk = (x, y, z) => (((y & 15) * C + (z & 15)) * C + (x & 15));
const DIRS = [[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]];
const QUADS = {
  '1,0,0': [[1, 0, 0], [1, 1, 0], [1, 1, 1], [1, 0, 1]], '-1,0,0': [[0, 0, 1], [0, 1, 1], [0, 1, 0], [0, 0, 0]],
  '0,1,0': [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], '0,-1,0': [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]],
  '0,0,1': [[1, 0, 1], [1, 1, 1], [0, 1, 1], [0, 0, 1]], '0,0,-1': [[0, 0, 0], [0, 1, 0], [1, 1, 0], [1, 0, 0]]
};
const worldMat = new THREE.MeshLambertMaterial({ vertexColors: true });

// A chunk's bits as runs (count, colour), in base64 for the save.
function packRuns(a) {
  const out = [];
  for (let i = 0; i < CC;) { let n = 1; while (i + n < CC && a[i + n] === a[i]) n++; out.push(n, a[i]); i += n; }
  const bytes = new Uint8Array(out.length / 2 * 6), dv = new DataView(bytes.buffer);
  for (let i = 0; i < out.length; i += 2) { dv.setUint16(i * 3, out[i]); dv.setUint32(i * 3 + 2, out[i + 1]); }
  let s = ''; for (let i = 0; i < bytes.length; i++) s += String.fromCharCode(bytes[i]);
  return btoa(s);
}
function unpackRuns(text) {
  let s; try { s = atob(text); } catch (e) { return null; }
  if (s.length % 6) return null;
  const bytes = new Uint8Array(s.length); for (let i = 0; i < s.length; i++) bytes[i] = s.charCodeAt(i);
  const dv = new DataView(bytes.buffer), a = new Uint32Array(CC); let at = 0;
  for (let i = 0; i < bytes.length; i += 6) { const n = dv.getUint16(i), v = dv.getUint32(i + 2); if (!n || at + n > CC) return null; a.fill(v, at, at + n); at += n; }
  return at === CC ? a : null;
}

export class Grown {
  // limits: { reach, cap, count }, one for the whole figure, its count every grown part's bits together.
  // res: bits across one block; a part keeps the resolution it was grown at, chunks stay sixteen bits a side.
  constructor(limits, res = C) {
    this.limits = limits; this.res = res; this.chunks = new Map(); this.counts = new Map(); this.shared = new WeakSet();
    this.dirty = new Set(); this.meshes = new Map(); this.stock = []; this.lo = [0, 0, 0]; this.hi = [0, 0, 0];
    this.space = new THREE.Group(); this.space.scale.setScalar(1 / res); this.space.userData.grown = this;
    this.material = worldMat; this.solids = null; this.changes = 0; this.full = false;
  }

  // The part's own boxes filled in: a bit is in a box when its middle is; each takes its box's colour.
  static fromBoxes(boxes, limits, res = C) {
    const g = new Grown(limits, res), m = new THREE.Matrix4(), inv = new THREE.Matrix4(), p = new THREE.Vector3(), lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
    for (const b of boxes) {
      m.compose(b.at, b.turn, new THREE.Vector3(1, 1, 1)); inv.copy(m).invert();
      const half = b.size.map(v => v / 2), box = new THREE.Box3();
      for (let i = 0; i < 8; i++) box.expandByPoint(p.set(i & 1 ? half[0] : -half[0], i & 2 ? half[1] : -half[1], i & 4 ? half[2] : -half[2]).applyMatrix4(m));
      const from = box.min.toArray().map(v => Math.floor(v * res)), to = box.max.toArray().map(v => Math.ceil(v * res));
      for (let y = from[1]; y < to[1]; y++) for (let z = from[2]; z < to[2]; z++) for (let x = from[0]; x < to[0]; x++) {
        p.set((x + 0.5) / res, (y + 0.5) / res, (z + 0.5) / res).applyMatrix4(inv);
        if (Math.abs(p.x) > half[0] || Math.abs(p.y) > half[1] || Math.abs(p.z) > half[2]) continue;
        if (!g.get(x, y, z)) g.stock.push(x, y, z);
        g.raw(x, y, z, (0xff000000 | b.colour) >>> 0);
        const c = [x, y, z]; for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], c[k]); hi[k] = Math.max(hi[k], c[k] + 1); }
      }
    }
    if (lo[0] === Infinity) lo.fill(0), hi.fill(1);
    g.lo = lo; g.hi = hi; g.changes = 0;
    return g;
  }

  within(x, y, z) { const r = this.limits.reach; return x >= this.lo[0] - r && y >= this.lo[1] - r && z >= this.lo[2] - r && x < this.hi[0] + r && y < this.hi[1] + r && z < this.hi[2] + r; }
  get(x, y, z) { const a = this.chunks.get(chunkKey(x >> 4, y >> 4, z >> 4)); return a ? a[inChunk(x, y, z)] : 0; }
  total() { let n = 0; for (const c of this.counts.values()) n += c; return n; }

  // A bit set (0 takes it away): false for a new bit past the reach or over the figure's limit.
  set(x, y, z, v) {
    if (v && !this.within(x, y, z)) return false;
    const was = this.get(x, y, z);
    if (was === v) return true;
    if (!was && v && this.limits.count >= this.limits.cap) { this.full = true; return false; }
    this.raw(x, y, z, v); return true;
  }
  raw(x, y, z, v) {
    const cx = x >> 4, cy = y >> 4, cz = z >> 4, key = chunkKey(cx, cy, cz), i = inChunk(x, y, z);
    let a = this.chunks.get(key);
    if (!a) { if (!v) return; a = new Uint32Array(CC); this.chunks.set(key, a); this.counts.set(key, 0); }
    else if (this.shared.has(a)) { a = a.slice(); this.chunks.set(key, a); }
    const was = a[i]; a[i] = v >>> 0;
    const d = (v ? 1 : 0) - (was ? 1 : 0);
    if (d) {
      const n = this.counts.get(key) + d; this.limits.count += d;
      if (n) this.counts.set(key, n); else { this.chunks.delete(key); this.counts.delete(key); }
    }
    this.dirty.add(key); this.changes++;
    // A bit at a chunk's edge opens or shuts its neighbour's face too.
    const lx = x & 15, ly = y & 15, lz = z & 15;
    if (lx === 0) this.dirty.add(chunkKey(cx - 1, cy, cz)); if (lx === 15) this.dirty.add(chunkKey(cx + 1, cy, cz));
    if (ly === 0) this.dirty.add(chunkKey(cx, cy - 1, cz)); if (ly === 15) this.dirty.add(chunkKey(cx, cy + 1, cz));
    if (lz === 0) this.dirty.add(chunkKey(cx, cy, cz - 1)); if (lz === 15) this.dirty.add(chunkKey(cx, cy, cz + 1));
  }

  // An undo step: the chunks as they are, shared until one is written to.
  save() { for (const a of this.chunks.values()) this.shared.add(a); return { chunks: new Map(this.chunks), counts: new Map(this.counts) }; }
  restore(s) {
    this.limits.count -= this.total();
    for (const k of this.chunks.keys()) this.dirty.add(k);
    this.chunks = new Map(s.chunks); this.counts = new Map(s.counts);
    for (const [k, a] of this.chunks) { this.shared.add(a); this.dirty.add(k); }
    this.limits.count += this.total(); this.changes++;
  }

  // Each changed chunk meshed again: its bits' open faces, each bit its own colour.
  remesh() {
    for (const key of this.dirty) {
      const old = this.meshes.get(key);
      if (old) { this.space.remove(old); old.geometry.dispose(); this.meshes.delete(key); if (this.solids) { const i = this.solids.indexOf(old); if (i >= 0) this.solids.splice(i, 1); } }
      const a = this.chunks.get(key); if (!a) continue;
      const [cx, cy, cz] = key.split(',').map(Number), ox = cx * C, oy = cy * C, oz = cz * C;
      const p = [], c = [], nrm = [], uv = [], idx = [], col = new THREE.Color();
      for (let ly = 0; ly < C; ly++) for (let lz = 0; lz < C; lz++) for (let lx = 0; lx < C; lx++) {
        const v = a[(ly * C + lz) * C + lx]; if (!v) continue;
        col.setHex(v & 0xffffff);
        const x = ox + lx, y = oy + ly, z = oz + lz;
        for (const d of DIRS) {
          const nx = lx + d[0], ny = ly + d[1], nz = lz + d[2];
          if (nx >= 0 && ny >= 0 && nz >= 0 && nx < C && ny < C && nz < C ? a[(ny * C + nz) * C + nx] : this.get(x + d[0], y + d[1], z + d[2])) continue;
          const base = p.length / 3;
          QUADS[d.join(',')].forEach((k, i) => { p.push(x + k[0], y + k[1], z + k[2]); c.push(col.r, col.g, col.b); nrm.push(d[0], d[1], d[2]); uv.push(i === 0 || i === 3 ? 0 : 1, i < 2 ? 0 : 1); });
          idx.push(base, base + 1, base + 2, base, base + 2, base + 3);
        }
      }
      if (!idx.length) continue;
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3));
      g.setAttribute('normal', new THREE.Float32BufferAttribute(nrm, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx);
      const mesh = new THREE.Mesh(g, this.material); mesh.userData.chunk = key;
      this.space.add(mesh); this.meshes.set(key, mesh); if (this.solids) this.solids.push(mesh);
    }
    this.dirty.clear();
  }

  // Hung on its part (its meshes among the body's solids), or taken off it.
  attach(pivot, solids) { this.remesh(); pivot.add(this.space); this.solids = solids; for (const m of this.meshes.values()) solids.push(m); }
  detach() {
    if (this.space.parent) this.space.parent.remove(this.space);
    if (this.solids) for (const m of this.meshes.values()) { const i = this.solids.indexOf(m); if (i >= 0) this.solids.splice(i, 1); }
    this.solids = null;
  }
  dispose() { this.detach(); for (const m of this.meshes.values()) m.geometry.dispose(); this.meshes.clear(); this.limits.count -= this.total(); this.chunks.clear(); this.counts.clear(); }
  look(material) { this.material = material || worldMat; for (const m of this.meshes.values()) m.material = this.material; }

  // The bit under a ray and the way out of the face it was hit on, in the part's bits.
  hit(ray) {
    this.space.updateMatrixWorld(true);
    const h = ray.intersectObjects([...this.meshes.values()], false)[0]; if (!h || !h.face) return null;
    const p = this.space.worldToLocal(h.point.clone()), n = h.face.normal, out = [Math.round(n.x), Math.round(n.y), Math.round(n.z)];
    const bit = [Math.floor(p.x - out[0] * 0.5), Math.floor(p.y - out[1] * 0.5), Math.floor(p.z - out[2] * 0.5)];
    return this.get(bit[0], bit[1], bit[2]) ? { bit, out, distance: h.distance } : null;
  }

  // Every bit as x, y, z and its colour.
  each(fn) {
    for (const [key, a] of this.chunks) {
      const [cx, cy, cz] = key.split(',').map(Number);
      for (let i = 0; i < CC; i++) if (a[i]) fn(cx * C + (i & 15), cy * C + (i >> 8), cz * C + ((i >> 4) & 15), a[i]);
    }
  }
  // Its size in bits across, as the editor shows it.
  size() {
    const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
    this.each((x, y, z) => { const c = [x, y, z]; for (let k = 0; k < 3; k++) { if (c[k] < lo[k]) lo[k] = c[k]; if (c[k] > hi[k]) hi[k] = c[k]; } });
    return lo[0] === Infinity ? [0, 0, 0] : [0, 1, 2].map(k => hi[k] - lo[k] + 1);
  }

  // Trim: every bit not joined face to face to the part's own stock bits taken away; with none of those left, the
  // biggest piece stays. How many went comes back.
  trim() {
    const seen = new Set(), flood = starts => {
      const piece = [], stack = starts.slice();
      while (stack.length) {
        const z = stack.pop(), y = stack.pop(), x = stack.pop(), k = growKey(x, y, z);
        if (seen.has(k) || !this.get(x, y, z)) continue;
        seen.add(k); piece.push(k);
        for (const d of DIRS) stack.push(x + d[0], y + d[1], z + d[2]);
      }
      return piece;
    };
    const starts = [];
    for (let i = 0; i < this.stock.length; i += 3) if (this.get(this.stock[i], this.stock[i + 1], this.stock[i + 2])) starts.push(this.stock[i], this.stock[i + 1], this.stock[i + 2]);
    if (starts.length) flood(starts);
    else {
      let best = [];
      this.each((x, y, z) => { if (!seen.has(growKey(x, y, z))) { const p = flood([x, y, z]); if (p.length > best.length) best = p; } });
      seen.clear(); for (const k of best) seen.add(k);
    }
    const gone = []; this.each((x, y, z) => { if (!seen.has(growKey(x, y, z))) gone.push(x, y, z); });
    for (let i = 0; i < gone.length; i += 3) this.raw(gone[i], gone[i + 1], gone[i + 2], 0);
    return gone.length / 3;
  }

  // A colour key's new colour on the bits still in its old one.
  recolour(from, to) {
    from &= 0xffffff; to &= 0xffffff; if (from === to) return;
    for (const [key, a] of [...this.chunks]) {
      let b = a;
      for (let i = 0; i < CC; i++) if (b[i] && (b[i] & 0xffffff) === from) { if (b === a && this.shared.has(a)) { b = a.slice(); this.chunks.set(key, b); } b[i] = ((b[i] & 0xff000000) | to) >>> 0; this.dirty.add(key); }
    }
  }

  // Kept with the world: each chunk by its place, its bits as runs.
  // A part finer than sixteen bits a block says so first; older readers pass over that entry.
  saved() { const list = [...this.chunks].map(([k, a]) => [k, packRuns(a)]); if (this.res !== C) list.unshift(['res', this.res]); return list; }
  // The saved chunks over the stock bits: a chunk out of reach, a bad one or one over the limit is left out. Bits
  // saved at another resolution are scaled to this part's, so an older coarse edit keeps its shape.
  load(list) {
    for (const k of this.chunks.keys()) this.dirty.add(k);
    this.limits.count -= this.total(); this.chunks.clear(); this.counts.clear();
    const mark = (Array.isArray(list) ? list : []).find(one => Array.isArray(one) && one[0] === 'res'), from = mark && Number.isInteger(mark[1]) && mark[1] > 0 ? mark[1] : C;
    if (from !== this.res) { this.loadScaled(list, from); return; }
    for (const one of Array.isArray(list) ? list : []) {
      if (!Array.isArray(one) || typeof one[0] !== 'string' || !/^-?\d+,-?\d+,-?\d+$/.test(one[0]) || typeof one[1] !== 'string') continue;
      const [cx, cy, cz] = one[0].split(',').map(Number), a = unpackRuns(one[1]);
      if (!a || !this.within(cx * C, cy * C, cz * C) || !this.within(cx * C + 15, cy * C + 15, cz * C + 15)) continue;
      let n = 0; for (let i = 0; i < CC; i++) if (a[i]) n++;
      if (!n || this.limits.count + n > this.limits.cap) continue;
      this.chunks.set(one[0], a); this.counts.set(one[0], n); this.limits.count += n; this.dirty.add(one[0]);
    }
    this.changes++;
  }
  loadScaled(list, from) {
    const f = this.res / from, n = Math.max(1, Math.round(f));
    for (const one of list) {
      if (!Array.isArray(one) || typeof one[0] !== 'string' || !/^-?\d+,-?\d+,-?\d+$/.test(one[0]) || typeof one[1] !== 'string') continue;
      const [cx, cy, cz] = one[0].split(',').map(Number), a = unpackRuns(one[1]); if (!a) continue;
      for (let i = 0; i < CC; i++) {
        if (!a[i]) continue;
        const x = Math.floor((cx * C + (i & 15)) * f), y = Math.floor((cy * C + (i >> 8)) * f), z = Math.floor((cz * C + ((i >> 4) & 15)) * f);
        for (let dy = 0; dy < n; dy++) for (let dz = 0; dz < n; dz++) for (let dx = 0; dx < n; dx++) if (!this.set(x + dx, y + dy, z + dz, a[i])) { this.changes++; return; }
      }
    }
    this.changes++;
  }
}
