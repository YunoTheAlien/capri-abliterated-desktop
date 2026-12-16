// A piece's mesh from its cells, the same on the page and in its chunk worker. Faces hidden behind a neighbour are
// skipped, and flat runs of one block's faces are merged into one quad whose picture repeats once per cell.

// Faces: direction, the four corners, which face picture, and its light.
import { detailedGrid, DETAIL, furniture } from './bench-art.js';
import { SUPPLIES, supplyGrid } from './field-supplies.js';

export const FACES = [
  { d: [0, 1, 0], c: [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], f: 'top', l: 1 },
  { d: [0, -1, 0], c: [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]], f: 'under', l: 0.55 },
  { d: [1, 0, 0], c: [[1, 0, 1], [1, 0, 0], [1, 1, 0], [1, 1, 1]], f: 'right', l: 0.8 },
  { d: [-1, 0, 0], c: [[0, 0, 0], [0, 0, 1], [0, 1, 1], [0, 1, 0]], f: 'left', l: 0.8 },
  { d: [0, 0, 1], c: [[0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]], f: 'front', l: 0.9 },
  { d: [0, 0, -1], c: [[1, 0, 0], [0, 0, 0], [0, 1, 0], [1, 1, 0]], f: 'back', l: 0.7 }
];
export const SIDES = FACES.map(F => F.f);

// The six ways a block can face: where its front (+z as drawn) points. Each is a turn of the whole block, so its other
// faces and their pictures go with it.
const FACINGS = [
  v => [v[0], v[1], v[2]], v => [v[2], v[1], -v[0]], v => [-v[0], v[1], -v[2]],
  v => [-v[2], v[1], v[0]], v => [v[0], v[2], -v[1]], v => [v[0], -v[2], v[1]]
];
// The 24 ways a block can lie: each of the six facings with four spins about its front, so a log's ring end can point
// every way and turn about itself. 0 to 5 are the six facings unspun, as before.
const SPINS = [v => v, v => [-v[1], v[0], v[2]], v => [-v[0], -v[1], v[2]], v => [v[1], -v[0], v[2]]];
export const TURNS = Array.from({ length: 24 }, (_, i) => v => FACINGS[i % 6](SPINS[Math.floor(i / 6)](v)));
export const turnCorner = (f, c) => { const r = TURNS[f]([c[0] - 0.5, c[1] - 0.5, c[2] - 0.5]); return [r[0] + 0.5, r[1] + 0.5, r[2] + 0.5]; };
export const lightOf = d => FACES.find(F => F.d[0] === d[0] && F.d[1] === d[1] && F.d[2] === d[2]).l;

// Each face picture's place in the atlas: PER_ROW tiles a row, a tile's corner in the atlas's own measure.
export const PER_ROW = 32;
const tileAt = s => [(s % PER_ROW) / PER_ROW, 1 - (Math.floor(s / PER_ROW) + 1) / PER_ROW];
// A quad's picture corners in its own cells: across, then up.
const ACROSS = [0, 1, 1, 0], UP = [0, 0, 1, 1];
const WATER_TOP = 0.88;
const axisOf = (a, b) => (a[0] !== b[0] ? 0 : a[1] !== b[1] ? 1 : 2);
const AXES = FACES.map(F => ({ n: F.d[0] ? 0 : F.d[1] ? 1 : 2, u: axisOf(F.c[0], F.c[1]), v: axisOf(F.c[1], F.c[2]) }));

function part() { return { p: [], n: [], u: [], t: [], c: [], i: [] }; }

// One quad: four corners in order, their picture spots in cells, the tile's corner and the light; its facing from its
// corners' turn, so plants and turned blocks light as before.
function quad(to, corners, uv, tile, l, tint) {
  const base = to.p.length / 3, [a, b, c] = corners;
  const e1 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], e2 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
  let nx = e1[1] * e2[2] - e1[2] * e2[1], ny = e1[2] * e2[0] - e1[0] * e2[2], nz = e1[0] * e2[1] - e1[1] * e2[0];
  const len = Math.hypot(nx, ny, nz) || 1; nx /= len; ny /= len; nz /= len;
  for (let k = 0; k < 4; k++) {
    to.p.push(corners[k][0], corners[k][1], corners[k][2]); to.n.push(nx, ny, nz);
    to.u.push(uv[k][0], uv[k][1]); to.t.push(tile[0], tile[1]);
    if (tint) to.c.push(l * tint[0], l * tint[1], l * tint[2]); else to.c.push(l, l, l);
  }
  to.i.push(base, base + 1, base + 2, base, base + 2, base + 3);
}

// Bake the shade under overhangs and around inset controls once per shared mesh.
// The four samples straddle the corner, on the outside of the face.
function cornerLight(grid,q,i) {
  const nx=q.n[i],ny=q.n[i+1],nz=q.n[i+2];
  const x=q.p[i]-(nx>0?0:1),y=q.p[i+1]-(ny>0?0:1),z=q.p[i+2]-(nz>0?0:1);
  let walls=0;
  for(let a=x;a<=x+1-Math.abs(nx);a++) for(let b=y;b<=y+1-Math.abs(ny);b++)
    for(let c=z;c<=z+1-Math.abs(nz);c++) {
      if(a<0 || b<0 || c<0 || a>=DETAIL || b>=DETAIL || c>=DETAIL)continue;
      if(grid[(b*DETAIL+c)*DETAIL+a])walls++;
    }
  return [1.1,.88,.68,.52,.43][walls];
}

// Compile each small model once with the same hidden-face removal and greedy merging as a chunk.
const fieldMeshes = new Map();
export function fieldMesh(name,layer='all') {
  const key=name+'/'+layer;
  if (fieldMeshes.has(key)) return fieldMeshes.get(key);
  const detail=detailedGrid(name,layer), size=detail?DETAIL:16;
  const model=meshModelGrid(detail || supplyGrid(name),size);
  fieldMeshes.set(key,model);return model;
}
// Portable items own their geometry. Keep per-world serials out of the shared model cache.
export function meshModelGrid(grid,size=DETAIL) {
  const palette = [0], ids = new Map(), cells = grid.map(rgb => {
    if (!rgb) return 0;
    if (!ids.has(rgb)) { ids.set(rgb, palette.length); palette.push(rgb); }
    return ids.get(rgb);
  });
  const linear = b => { const c = b / 255; return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4; };
  const q = meshCells({ info: palette.map(() => ({})), get: (x,y,z) =>
    x<0 || y<0 || z<0 || x>=size || y>=size || z>=size ? 0 : cells[(y*size+z)*size+x],
    facing: () => 0, tile: id => id }, 0,0,0,size).solid;
  for (let i=0;i<q.p.length/3;i++) {
    const id = Math.round(q.t[2*i]*PER_ROW) + PER_ROW*(PER_ROW-1-Math.round(q.t[2*i+1]*PER_ROW));
    const light = size===DETAIL ? cornerLight(grid,q,i*3) : 1;
    for (let k=0;k<3;k++) q.c[i*3+k] *= light*linear((palette[id] >>> (16-8*k)) & 255);
  }
  for (let i=0;i<q.p.length;i++) q.p[i] /= size;
  return q;
}
function placeFieldMesh(to, name, x, y, z, turn) {
  const q = fieldMesh(name), base = to.p.length / 3;
  for (let i=0;i<q.p.length;i+=3) {
    const p = turn ? turnCorner(turn,q.p.subarray(i,i+3)) : q.p.subarray(i,i+3);
    const n = turn ? TURNS[turn](q.n.subarray(i,i+3)) : q.n.subarray(i,i+3);
    to.p.push(x+p[0], y+p[1], z+p[2]); to.n.push(...n);
  }
  to.u.push(...q.u); to.t.push(...q.t); to.c.push(...q.c);
  for (const index of q.i) to.i.push(base+index);
}
// The piece's cells and a cell's border all round, read once, a layer at a time from the bottom.
function padded(src, cx, cy, cz, size) {
  const w = size + 2, cells = new Uint16Array(w * w * w);
  for (let y = -1; y <= size; y++) for (let z = -1; z <= size; z++) for (let x = -1; x <= size; x++)
    cells[((y + 1) * w + (z + 1)) * w + (x + 1)] = src.get(cx * size + x, cy * size + y, cz * size + z);
  return cells;
}

// src: get(x, y, z) a cell's block, facing(x, y, z, b) its turn (a plant's block given), info[id] its kind (liquid, alpha, cutout, plant, flat,
// marker), tile(id, side) its face picture's tile, markers whether markers show. Merging is off with merge false.
export function meshCells(src, cx, cy, cz, size, merge = true) {
  const parts = { solid: part(), clear: part(), cut: part(), field: part() }, info = src.info, w = size + 2;
  const cells = padded(src, cx, cy, cz, size), at = (x, y, z) => cells[((y + 1) * w + (z + 1)) * w + (x + 1)];
  const x0 = cx * size, y0 = cy * size, z0 = cz * size;
  // Faces to merge, by side: the block at each cell, kept one past its id so an empty cell stays apart.
  const runs = FACES.map(() => new Int32Array(size * size * size));
  let anyRun = false;
  for (let ly = 0; ly < size; ly++) for (let lz = 0; lz < size; lz++) for (let lx = 0; lx < size; lx++) {
    const b = at(lx, ly, lz);
    if (b === 0) continue;
    const def = info[b] || {}, x = x0 + lx, y = y0 + ly, z = z0 + lz;
    if (def.marker && !src.markers) continue;
    if (furniture(def.name) || (def.plant && SUPPLIES[def.name])) {
      placeFieldMesh(parts.field, def.name, x,y,z,src.facing(x,y,z,b) || 0);
      continue;
    }
    if (def.flat) {
      // One that floats lies on the face of the water below.
      const f = (src.facing(x, y, z) || 0) % 4, uv = [0, 1, 2, 3].map(k => [ACROSS[(k + f) % 4], UP[(k + f) % 4]]), fy = def.floats ? y - 1 + WATER_TOP + 0.01 : y + 0.02;
      quad(parts.cut, [[x, fy, z + 1], [x + 1, fy, z + 1], [x + 1, fy, z], [x, fy, z]], uv, tileAt(src.tile(b, 0)), 1);
      continue;
    }
    if (def.plant) {
      // A plant turns with its facing as a block does: hung from a ceiling or standing out from a wall.
      const tile = tileAt(src.tile(b, 4)), uv = [0, 1, 2, 3].map(k => [ACROSS[k], UP[k]]), f = src.facing(x, y, z, b) || 0;
      for (const q of [[[0, 0, 0], [1, 0, 1], [1, 1, 1], [0, 1, 0]], [[1, 0, 0], [0, 0, 1], [0, 1, 1], [1, 1, 0]]])
        quad(parts.cut, q.map(c => { const t = [0.15 + c[0] * 0.7, c[1], 0.15 + c[2] * 0.7], r = f ? turnCorner(f, t) : t; return [x + r[0], y + r[1], z + r[2]]; }), uv, tile, 1);
      // A wet plant stands in water: the water's own faces where it meets the air.
      if (def.wet && src.water) for (let s = 0; s < 6; s++) {
        const F = FACES[s];
        if (at(lx + F.d[0], ly + F.d[1], lz + F.d[2]) !== 0) continue;
        quad(parts.clear, F.c.map(c => [x + c[0], y + c[1] * WATER_TOP, z + c[2]]), [0, 1, 2, 3].map(k => [ACROSS[k], UP[k]]), tileAt(src.tile(src.water, s)), F.l);
      }
      continue;
    }
    const to = def.liquid || def.alpha ? parts.clear : def.cutout ? parts.cut : parts.solid;
    const f = src.facing(x, y, z) || 0, top = def.liquid ? WATER_TOP : 1;
    // Leaves placed by hand take one tone of their mix for the whole block, kept out of the merged runs.
    const tones = src.autumn && src.autumn(b), tint = tones && src.placed(x, y, z, b) ? tones[((Math.imul(x, 73856093) ^ Math.imul(y, 19349663) ^ Math.imul(z, 83492791)) >>> 0) % tones.length] : null;
    for (let s = 0; s < 6; s++) {
      const F = FACES[s], d = f ? TURNS[f](F.d) : F.d;
      const n = at(lx + d[0], ly + d[1], lz + d[2]), nd = info[n] || {};
      if (n !== 0 && (!nd.alpha || n === b) && !(nd.liquid && !def.liquid) && !nd.plant && !furniture(nd.name) && !(nd.cutout && n !== b)) continue;
      if (def.liquid && (s !== 0 && n !== 0 || nd.wet)) continue;
      // Unturned faces wait to be merged; a turned block's, or water's sides, go in as they are.
      if (merge && !f && !tint && !(def.liquid && s !== 0)) { runs[s][(ly * size + lz) * size + lx] = b + 1; anyRun = true; continue; }
      const corners = F.c.map(c0 => { const c = f ? turnCorner(f, c0) : c0; return [x + c[0], y + c[1] * top, z + c[2]]; });
      quad(to, corners, [0, 1, 2, 3].map(k => [ACROSS[k], UP[k]]), tileAt(src.tile(b, s)), f ? lightOf(d) : F.l, tint);
    }
  }
  if (anyRun) for (let s = 0; s < 6; s++) mergeSide(parts, runs[s], s, src, info, size, x0, y0, z0);
  return finish(parts);
}

// One side's faces in each layer merged greedily: the longest run across, then as many rows up as match it whole.
function mergeSide(parts, run, s, src, info, size, x0, y0, z0) {
  const F = FACES[s], { n, u, v } = AXES[s], cell = [0, 0, 0];
  const idx = c => (c[1] * size + c[2]) * size + c[0];
  const used = new Uint8Array(size * size);
  for (let layer = 0; layer < size; layer++) {
    used.fill(0);
    for (let j = 0; j < size; j++) for (let i = 0; i < size; i++) {
      if (used[j * size + i]) continue;
      cell[n] = layer; cell[u] = i; cell[v] = j;
      const key = run[idx(cell)];
      if (!key) continue;
      let wu = 1;
      while (i + wu < size && !used[j * size + i + wu]) { cell[u] = i + wu; if (run[idx(cell)] !== key) break; wu++; }
      let wv = 1;
      grow: while (j + wv < size) {
        for (let k = 0; k < wu; k++) { cell[u] = i + k; cell[v] = j + wv; if (used[(j + wv) * size + i + k] || run[idx(cell)] !== key) break grow; }
        wv++;
      }
      for (let jj = 0; jj < wv; jj++) for (let ii = 0; ii < wu; ii++) used[(j + jj) * size + i + ii] = 1;
      const b = key - 1, def = info[b] || {}, top = def.liquid ? WATER_TOP : 1;
      const o = [0, 0, 0]; o[n] = layer; o[u] = i; o[v] = j;
      const corners = F.c.map(c => {
        const p = [0, 1, 2].map(a => o[a] + (a === u ? c[a] * wu : a === v ? c[a] * wv : c[a]));
        return [x0 + p[0], y0 + (n === 1 ? o[1] + c[1] * top : p[1]), z0 + p[2]];
      });
      const to = def.liquid || def.alpha ? parts.clear : def.cutout ? parts.cut : parts.solid;
      quad(to, corners, [0, 1, 2, 3].map(k => [ACROSS[k] * wu, UP[k] * wv]), tileAt(src.tile(b, s)), F.l);
    }
  }
}

// Plain arrays into typed ones, ready to send between threads without a copy.
function finish(parts) {
  const out = {};
  for (const [name, q] of Object.entries(parts)) {
    if (!q.i.length) continue;
    out[name] = { p: new Float32Array(q.p), n: new Float32Array(q.n), u: new Float32Array(q.u), t: new Float32Array(q.t), c: new Float32Array(q.c), i: new Uint32Array(q.i) };
  }
  return out;
}
export const buffersOf = parts => Object.values(parts).flatMap(q => [q.p.buffer, q.n.buffer, q.u.buffer, q.t.buffer, q.c.buffer, q.i.buffer]);

// A block of bits seen from afar: the colour showing on most of its outside, a bit's face counted unless another bit
// covers it.
export function primaryColour(grid, size) {
  const count = new Map(), at = (x, y, z) => (y * size + z) * size + x, E = size - 1;
  let best = 0, most = 0;
  for (let y = 0; y < size; y++) for (let z = 0; z < size; z++) for (let x = 0; x < size; x++) {
    const v = grid[at(x, y, z)];
    if (!v) continue;
    const open = (x === 0 || !grid[at(x - 1, y, z)]) + (x === E || !grid[at(x + 1, y, z)]) + (y === 0 || !grid[at(x, y - 1, z)])
      + (y === E || !grid[at(x, y + 1, z)]) + (z === 0 || !grid[at(x, y, z - 1)]) + (z === E || !grid[at(x, y, z + 1)]);
    if (!open) continue;
    const c = v & 0xffffff, n = (count.get(c) || 0) + open;
    count.set(c, n);
    if (n > most) { most = n; best = c; }
  }
  return most ? [(best >> 16 & 255) / 255, (best >> 8 & 255) / 255, (best & 255) / 255] : null;
}

// Far ground: a column of pieces as its top surface only, a quad every step cells at the ground's height there in the
// colour of what lies on top, with walls down to a lower neighbour so no gaps show. Changed columns ask built.
export function farMesh(world, cx, cz, size, step, colours, sea, waterId, built) {
  const q = { p: [], n: [], c: [], i: [] }, cells = size / step;
  const height = (x, z) => { const c = world.column(x, z); return Math.max(c.top, sea) + 1; };
  const colourAt = (x, z) => { const c = world.column(x, z); return c.top < sea ? colours[waterId] : colours[world.id(c.skin)]; };
  // This column and the eight round it, looked up once: none changed and it is the seed's way throughout.
  let round = built && built.cols.size ? [-1, 0, 1].map(dz => [-1, 0, 1].map(dx => built.cols.get((cx + dx) + ',' + (cz + dz)))) : null;
  if (round && round.every(row => row.every(v => v === undefined))) round = null;
  const upTo = (x, z) => (round ? round[Math.floor(z / size) - cz + 1][Math.floor(x / size) - cx + 1] : undefined);
  // A column someone changed: its highest cell that isn't the seed's own above the ground, bits in their primary colour.
  const changed = (x, z, from) => {
    const c = world.column(x, z), list = world.blocks.list;
    for (let y = Math.max(from, c.top, sea), end = Math.min(c.top, sea) - 64; y > end; y--) {
      const bit = built.bit(x, y, z);
      if (bit) return [y + 1, bit];
      const b = world.get(x, y, z), d = list[b];
      if (!b || !d || d.plant || d.marker) continue;
      if (d.liquid) return [y + 1, colours[b]];
      if (y > c.top && b === built.seed.get(x, y, z)) continue;
      return [y + 1, colours[b]];
    }
    return [height(x, z), colourAt(x, z)];
  };
  const face = (corners, nrm, col, l) => {
    const base = q.p.length / 3;
    for (const c of corners) { q.p.push(c[0], c[1], c[2]); q.n.push(nrm[0], nrm[1], nrm[2]); q.c.push(col[0] * l, col[1] * l, col[2] * l); }
    q.i.push(base, base + 1, base + 2, base, base + 2, base + 3);
  };
  for (let j = 0; j < cells; j++) for (let i = 0; i < cells; i++) {
    const x = cx * size + i * step, z = cz * size + j * step, mid = step >> 1;
    const from = upTo(x + mid, z + mid), made = from === undefined ? null : changed(x + mid, z + mid, from);
    const h = made ? made[0] : height(x + mid, z + mid), col = (made ? made[1] : colourAt(x + mid, z + mid)) || [0.5, 0.5, 0.5];
    face([[x, h, z + step], [x + step, h, z + step], [x + step, h, z], [x, h, z]], [0, 1, 0], col, 1);
    for (const [dx, dz, l] of [[1, 0, 0.8], [-1, 0, 0.8], [0, 1, 0.9], [0, -1, 0.7]]) {
      const nx = x + mid + dx * step, nz = z + mid + dz * step, nFrom = upTo(nx, nz);
      const nh = nFrom === undefined ? height(nx, nz) : changed(nx, nz, nFrom)[0];
      if (nh >= h) continue;
      const ex = dx > 0 ? x + step : x, ez = dz > 0 ? z + step : z;
      if (dx) face([[ex, nh, z + (dx > 0 ? step : 0)], [ex, nh, z + (dx > 0 ? 0 : step)], [ex, h, z + (dx > 0 ? 0 : step)], [ex, h, z + (dx > 0 ? step : 0)]], [dx, 0, 0], col, l);
      else face([[x + (dz > 0 ? 0 : step), nh, ez], [x + (dz > 0 ? step : 0), nh, ez], [x + (dz > 0 ? step : 0), h, ez], [x + (dz > 0 ? 0 : step), h, ez]], [0, 0, dz], col, l);
    }
  }
  return { p: new Float32Array(q.p), n: new Float32Array(q.n), c: new Float32Array(q.c), i: new Uint32Array(q.i) };
}
