// The world: 16 x 16 x 16 pieces made the same way in every direction as people go there (662 A). Above the ground is
// air; below it stone, caves and ores carry on down, rarer and finer deeper. Heights come from FastNoiseLite's fBm, with
// water below the sea line and snow above the tree line. A cell can also hold bits: a 16x16x16 grid of its own, and a
// placed block can face one of six ways. Only
// pieces that were changed are saved; the rest are made again from the seed.
import FastNoiseLite from '../vendor/FastNoiseLite.js';
import { SINCE_V2, SINCE_V2_COUNT } from './kenney.js';

export const CHUNK = 16, SEA = 10, SNOW = 26, BITS = 16;
// Far out of reach, where positions are still exact.
export const CAP = 30000;
export const AIR = 0;
// The blueprint world: flat for ever, its floor's top at this level, nothing at or below it changed.
export const FLOOR = 0;

export function rng(seed) {
  let s = (seed >>> 0) || 1;
  return () => { s ^= s << 13; s >>>= 0; s ^= s >> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; };
}
export function childSeed(seed, name) {
  let h = seed >>> 0;
  for (let i = 0; i < name.length; i++) h = Math.imul(h ^ name.charCodeAt(i), 16777619) >>> 0;
  return h;
}

const ORES = [['stone_coal', 0.020, 0], ['stone_iron', 0.012, 4], ['stone_browniron', 0.008, 6], ['stone_silver', 0.006, 10],
              ['stone_gold', 0.004, 14], ['stone_diamond', 0.0025, 20], ['redstone_emerald', 0.002, 16], ['greystone_ruby', 0.002, 16]];

export class World {
  constructor(seed, blocks, opts) {
    this.seed = seed >>> 0;
    this.flat = !!(opts && opts.flat);
    this.blocks = blocks;
    this.chunks = new Map();
    this.changedChunks = new Set();
    this.bits = new Map();
    // Which way a placed block lies, 1 to 23 (six facings, four spins each); 0 (as drawn) is not kept.
    this.facing = new Map();
    this.built = new Set();
    this.changed = [];
    const noise = (name, f, fractal) => {
      const n = new FastNoiseLite(childSeed(this.seed, name));
      n.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2); n.SetFrequency(f);
      if (fractal) { n.SetFractalType(FastNoiseLite.FractalType.FBm); n.SetFractalOctaves(4); }
      return n;
    };
    this.noise = { ground: noise('ground', 0.012, true), hills: noise('hills', 0.004), caves: noise('caves', 0.06), heat: noise('heat', 0.006), wet: noise('wet', 0.008) };
    this.columns = new Map();
  }

  key(cx, cy, cz) { return cx + ',' + cy + ',' + cz; }
  id(name) { const b = this.blocks.byName[name]; return b ? b.id : this.blocks.byName.stone.id; }

  // A hash of a cell and a salt: the same seed always makes the same choice there.
  hash(x, y, z, salt) { return (Math.imul(x * 73856093 ^ y * 19349663 ^ z * 83492791 ^ salt ^ this.seed, 2654435761) >>> 0) / 4294967296; }

  surface(x, z) {
    const n = this.noise.ground.GetNoise(x, z), big = this.noise.hills.GetNoise(x, z);
    return Math.round(SEA + 2 + n * 7 + Math.max(0, big) * 14);
  }

  // What a column is: its ground's height, its biome and what grows on it. Kept a while, as pieces above and below ask too.
  column(x, z) {
    if (this.flat) return { top: FLOOR, dry: false, skin: 'bp_floor', grows: null, tree: null };
    const k = x + ',' + z;
    let c = this.columns.get(k);
    if (c) return c;
    const top = this.surface(x, z), hot = this.noise.heat.GetNoise(x, z), damp = this.noise.wet.GetNoise(x, z);
    // Cold wins over dry: the dry red sand stays below the snowy tops.
    const cold = top >= SNOW - 3 && top < SNOW, dry = hot > 0.25 && damp < -0.1 && top > SEA + 1 && top < SNOW - 3;
    let skin = top <= SEA ? 'sand' : top >= SNOW ? (this.hash(x, 0, z, 7) < 0.15 ? 'ice' : 'snow') : dry ? 'redsand' : cold ? 'stone_snow' : 'grass';
    let grows = null, tree = null;
    const r = this.hash(x, 0, z, 23);
    if (top > SEA) {
      // What grows follows the ground it's on: cactus only on red sand; trees, mushrooms, grasses and wheat only on grass.
      if (skin === 'redsand') { if (r < 0.02) grows = { block: 'cactus', tall: 2 + Math.floor(this.hash(x, 0, z, 29) * 2) }; }
      else if (skin === 'grass') {
        if (r < 0.012) { const birch = hot < -0.1; tree = { trunk: birch ? 'trunk_white' : 'log', leaf: birch ? 'leaves_orange' : 'leaves', tall: 4 + Math.floor(this.hash(x, 0, z, 31) * 2) }; skin = 'dirt'; }
        else if (r < 0.03) grows = { block: ['mushroom_red', 'mushroom_brown', 'mushroom_tan'][Math.floor(this.hash(x, 0, z, 37) * 3)], tall: 1 };
        else if (r < 0.09) grows = { block: (hot > 0.15 ? ['grass_brown', 'grass1', 'grass2'] : hot < -0.3 ? ['grass_tan', 'grass3', 'grass4'] : ['grass1', 'grass2', 'grass3'])[Math.floor(this.hash(x, 0, z, 41) * 3)], tall: 1 };
        else if (r < 0.12 && top <= SEA + 2) grows = { block: ['wheat1', 'wheat2', 'wheat3', 'wheat4'][Math.floor(this.hash(x, 0, z, 43) * 4)], tall: 1 };
      }
    }
    c = { top, dry, skin, grows, tree };
    if (this.columns.size > 40000) this.columns.clear();
    this.columns.set(k, c);
    return c;
  }

  // The block the seed puts at a cell, before anyone changed anything.
  natural(x, y, z, col) {
    if (this.flat) return y <= FLOOR ? this.id('bp_floor') : AIR;
    const top = col.top;
    if (y > top) {
      if (col.grows && y <= top + col.grows.tall) return this.id(col.grows.block);
      if (col.tree && y <= top + col.tree.tall) return this.id(col.tree.trunk);
      return y <= SEA ? this.id('water') : AIR;
    }
    if (y === top) return this.id(col.skin);
    if (y >= top - 3) return this.id(col.dry ? 'redstone_sand' : 'dirt');
    // Underground, forever down: caves as bands of 3D noise, ores rarer and finer the deeper they lie.
    if (y < top - 4 && Math.abs(this.noise.caves.GetNoise(x, y * 1.6, z)) < 0.08) return AIR;
    const depth = top - y, r = this.hash(x, y, z, 11);
    let sum = 0;
    for (const [name, p, from] of ORES) { sum += p * Math.min(1, depth / 40 + 0.4); if (r < sum && depth >= from) return this.id(this.hash(x, y, z, 13) < 0.5 ? name : name + '_alt'); }
    if (this.hash(x, y, z, 17) < 0.01) return this.id('gravel_dirt');
    return this.id('stone');
  }

  // A piece, made the first time it is asked for: its cells from the seed, then the tree crowns that reach into it.
  chunk(cx, cy, cz) {
    const k = this.key(cx, cy, cz);
    let c = this.chunks.get(k);
    if (c) return c;
    c = new Uint8Array(CHUNK * CHUNK * CHUNK);
    const y0 = cy * CHUNK;
    for (let lx = 0; lx < CHUNK; lx++) for (let lz = 0; lz < CHUNK; lz++) {
      const x = cx * CHUNK + lx, z = cz * CHUNK + lz, col = this.column(x, z);
      if (y0 > col.top + 8 && y0 > SEA) continue;
      for (let ly = 0; ly < CHUNK; ly++) c[(ly * CHUNK + lz) * CHUNK + lx] = this.natural(x, y0 + ly, z, col);
    }
    for (let tx = cx * CHUNK - 2; tx < cx * CHUNK + CHUNK + 2; tx++) for (let tz = cz * CHUNK - 2; tz < cz * CHUNK + CHUNK + 2; tz++) {
      const col = this.column(tx, tz);
      if (!col.tree) continue;
      const crown = col.top + col.tree.tall, leaf = this.id(col.tree.leaf);
      for (let dx = -2; dx <= 2; dx++) for (let dz = -2; dz <= 2; dz++) for (let dy = -1; dy <= 1; dy++) {
        if (Math.abs(dx) + Math.abs(dz) + Math.abs(dy) > 3 || (dx === 0 && dz === 0 && dy < 1)) continue;
        const x = tx + dx, y = crown + dy, z = tz + dz;
        if (x < cx * CHUNK || x >= cx * CHUNK + CHUNK || z < cz * CHUNK || z >= cz * CHUNK + CHUNK || y < y0 || y >= y0 + CHUNK) continue;
        const i = ((y - y0) * CHUNK + (z - cz * CHUNK)) * CHUNK + (x - cx * CHUNK);
        if (c[i] === AIR) c[i] = leaf;
      }
    }
    this.chunks.set(k, c);
    this.trim(k);
    return c;
  }

  // Far pieces nobody changed are let go, and made again if asked; keep is the one just made.
  trim(keep) {
    if (this.chunks.size > 3000) for (const [old] of this.chunks) { if (this.chunks.size <= 2500) break; if (!this.changedChunks.has(old) && old !== keep) this.chunks.delete(old); }
  }

  // A piece made elsewhere from the same seed, taken as it is unless this world has it already.
  adopt(cx, cy, cz, cells) {
    const k = this.key(cx, cy, cz);
    if (this.chunks.has(k) || cells.length !== CHUNK * CHUNK * CHUNK) return false;
    this.chunks.set(k, cells); this.trim(k); return true;
  }

  where(x, y, z) {
    const cx = Math.floor(x / CHUNK), cy = Math.floor(y / CHUNK), cz = Math.floor(z / CHUNK);
    return { cx, cy, cz, i: ((y - cy * CHUNK) * CHUNK + (z - cz * CHUNK)) * CHUNK + (x - cx * CHUNK) };
  }

  get(x, y, z) {
    if (Math.abs(x) > CAP || Math.abs(y) > CAP || Math.abs(z) > CAP) return AIR;
    const w = this.where(x, y, z);
    return this.chunk(w.cx, w.cy, w.cz)[w.i];
  }

  // The blueprint world's floor stays as it is.
  floor(y) { return this.flat && y <= FLOOR; }

  set(x, y, z, b, by) {
    if (Math.abs(x) > CAP || Math.abs(y) > CAP || Math.abs(z) > CAP || this.floor(y)) return false;
    const w = this.where(x, y, z), c = this.chunk(w.cx, w.cy, w.cz), was = c[w.i];
    if (was === b) return false;
    c[w.i] = b;
    this.changedChunks.add(this.key(w.cx, w.cy, w.cz));
    const cell = x + ',' + y + ',' + z;
    this.facing.delete(cell);
    if (b === AIR) { this.built.delete(cell); this.bits.delete(cell); } else this.built.add(cell);
    this.changed.push({ x, y, z, was, now: b, by: by || 'you', at: Date.now() });
    return true;
  }

  solid(x, y, z) {
    const b = this.get(x, y, z), d = this.blocks.list[b];
    if (b !== AIR && !d.liquid && !d.marker && !d.plant) return true;
    return this.bits.has(x + ',' + y + ',' + z);
  }

  setBit(x, y, z, bx, by, bz, colour) {
    if (this.floor(y)) return false;
    const cell = x + ',' + y + ',' + z, here = this.get(x, y, z);
    if (here !== AIR && !this.blocks.list[here].liquid) return false;
    let grid = this.bits.get(cell);
    if (!grid) { grid = new Uint32Array(BITS * BITS * BITS); this.bits.set(cell, grid); }
    grid[(by * BITS + bz) * BITS + bx] = colour === null ? 0 : (0xff000000 | colour) >>> 0;
    if (!grid.some(v => v)) this.bits.delete(cell); else this.built.add(cell);
    this.changed.push({ x, y, z, bit: [bx, by, bz], now: colour, by: 'you', at: Date.now() });
    return true;
  }

  // A whole grid of bits into one cell, in place of what was there: a block cut into, or a copied piece placed.
  fill(x, y, z, grid, by) {
    if (this.floor(y)) return false;
    const cell = x + ',' + y + ',' + z;
    if (this.get(x, y, z) !== AIR) this.set(x, y, z, AIR, by);
    if (grid && grid.some(v => v)) { this.bits.set(cell, grid); this.built.add(cell); } else { this.bits.delete(cell); this.built.delete(cell); }
    this.changed.push({ x, y, z, fill: true, by: by || 'you', at: Date.now() });
    return true;
  }

  turn(x, y, z, f, by) {
    if (this.floor(y)) return false;
    const cell = x + ',' + y + ',' + z, b = this.get(x, y, z);
    if (b === AIR && !this.bits.has(cell) || this.blocks.list[b].liquid) return false;
    f = ((f | 0) % 24 + 24) % 24;
    if (f) this.facing.set(cell, f); else this.facing.delete(cell);
    this.changed.push({ x, y, z, turn: f, by: by || 'you', at: Date.now() });
    return true;
  }

  // Where it is safe to stand: just above the ground, or the water's top.
  spawn(x, z) {
    const top = this.column(x, z).top;
    for (let y = Math.max(top, SEA) + 8; y > top - 64; y--) if (this.solid(x, y, z)) return { x: x + 0.5, y: y + 1, z: z + 0.5 };
    return { x: x + 0.5, y: Math.max(top, SEA) + 1, z: z + 0.5 };
  }

  // Only changed pieces are saved, as the cells that differ from the seed's.
  save() {
    const edits = [];
    for (const k of this.changedChunks) {
      const c = this.chunks.get(k); if (!c) continue;
      const fresh = new World(this.seed, this.blocks, { flat: this.flat }), [cx, cy, cz] = k.split(',').map(Number), f = fresh.chunk(cx, cy, cz);
      for (let i = 0; i < c.length; i++) if (c[i] !== f[i]) edits.push([k, i, c[i]]);
    }
    const bits = [];
    for (const [cell, grid] of this.bits) bits.push([cell, Array.from(grid)]);
    // Blocks by name (version 3), so blocks added to the page later never change what a save holds.
    return { seed: this.seed, version: 3, flat: this.flat || undefined, names: this.blocks.list.map(b => b.name), edits, bits, facing: [...this.facing] };
  }

  load(data) {
    this.chunks.clear(); this.bits.clear(); this.built.clear(); this.changedChunks.clear(); this.facing.clear();
    if (data.version !== 2 && data.version !== 3) return;
    const since = this.blocks.byName[SINCE_V2].id;
    const idOf = data.version === 3 ? data.names.map(n => this.blocks.byName[n] ? this.blocks.byName[n].id : this.id('stone')) : null;
    for (const [k, i, n] of data.edits || []) {
      const b = idOf ? idOf[n] : n >= since ? n + SINCE_V2_COUNT : n;
      const [cx, cy, cz] = k.split(',').map(Number), c = this.chunk(cx, cy, cz);
      c[i] = b; this.changedChunks.add(k);
      const lx = i % CHUNK, lz = Math.floor(i / CHUNK) % CHUNK, ly = Math.floor(i / (CHUNK * CHUNK));
      if (b !== AIR) this.built.add((cx * CHUNK + lx) + ',' + (cy * CHUNK + ly) + ',' + (cz * CHUNK + lz));
    }
    for (const [cell, grid] of data.bits || []) { this.bits.set(cell, Uint32Array.from(grid)); this.built.add(cell); }
    for (const [cell, f] of data.facing || []) this.facing.set(cell, f);
  }
}
