// The chunk worker: pieces made from the seed and meshed off the page's own thread, and far ground drawn coarse. It
// keeps its own copy of the world, made from the same seed, and the page sends each piece that was changed as it is.
import { World, CHUNK, SEA } from './world.js';
import { meshCells, farMesh, buffersOf } from './mesher.js';

let world = null, info = [], tiles = [], colours = [], markers = false, waterId = 0;
// For far ground: each changed column with the top of its highest changed piece or bits, the bits' colours, and the
// world as the seed made it.
const built = { cols: new Map(), bits: new Map(), seed: null, bit: (x, y, z) => (built.bits.size ? built.bits.get(x + ',' + y + ',' + z) : undefined) };
function raise(x, y, z) { const k = Math.floor(x / CHUNK) + ',' + Math.floor(z / CHUNK), was = built.cols.get(k); if (was === undefined || y > was) built.cols.set(k, y); }
function bit(cell, colour) {
  if (!colour) { built.bits.delete(cell); return; }
  const [x, y, z] = cell.split(',').map(Number);
  built.bits.set(cell, colour); raise(x, y, z);
}
const src = {
  get: (x, y, z) => world.get(x, y, z),
  facing: (x, y, z, b) => world.facingAt(x, y, z, b),
  get info() { return info; },
  tile: (id, side) => (tiles[id] ? tiles[id][side] : 0),
  get water() { return waterId; },
  get markers() { return markers; },
  autumn: id => (info[id] ? info[id].autumn : null),
  placed: (x, y, z, id) => built.seed.get(x, y, z) !== id,
};

// The blocks as the world needs them: a name for each id and what kind each is.
function blocksOf(names, kinds) {
  const list = names.map((name, id) => Object.assign({ id, name }, kinds[id] || {})), byName = {};
  for (const b of list) byName[b.name] = b;
  return { list, byName };
}

function blocks(m) {
  info = m.info; tiles = m.tiles; colours = m.colours; waterId = m.water;
  if (world) world.blocks = built.seed.blocks = blocksOf(m.names, m.info);
}

// A changed piece as the page has it, with the turns of its cells.
function put(m) {
  const [cx, cy, cz] = m.k.split(',').map(Number);
  world.chunks.set(m.k, Uint16Array.from(m.cells)); world.changedChunks.add(m.k); raise(cx * CHUNK, cy * CHUNK + CHUNK - 1, cz * CHUNK);
  for (const cell of [...world.facing.keys()]) {
    const [x, y, z] = cell.split(',').map(Number);
    if (Math.floor(x / CHUNK) === cx && Math.floor(y / CHUNK) === cy && Math.floor(z / CHUNK) === cz) world.facing.delete(cell);
  }
  for (const [cell, f] of m.facing) world.facing.set(cell, f);
}

onmessage = e => {
  const m = e.data;
  if (m.kind === 'world') {
    blocks(m);
    world = new World(m.seed, blocksOf(m.names, m.info), { flat: m.flat });
    built.seed = new World(m.seed, world.blocks, { flat: m.flat }); built.cols.clear(); built.bits.clear();
    markers = m.markers;
    for (const piece of m.pieces) put(piece);
    for (const [cell, colour] of m.bits || []) bit(cell, colour);
  } else if (m.kind === 'blocks') blocks(m);
  else if (m.kind === 'markers') markers = m.on;
  else if (!world) return;
  else if (m.kind === 'put') put(m);
  else if (m.kind === 'bit') bit(m.cell, m.colour);
  else if (m.kind === 'make') {
    const parts = meshCells(src, m.cx, m.cy, m.cz, CHUNK, m.merge);
    // A piece nobody changed goes back too, so the page needn't make it again for walking and looking.
    const cells = world.changedChunks.has(m.k) ? null : world.chunk(m.cx, m.cy, m.cz).slice();
    postMessage({ kind: 'made', k: m.k, ask: m.ask, parts, cells }, [...buffersOf(parts), ...(cells ? [cells.buffer] : [])]);
  } else if (m.kind === 'far') {
    const q = world.flat ? null : farMesh(world, m.cx, m.cz, CHUNK, m.step, colours, SEA, waterId, built);
    postMessage({ kind: 'far', k: m.k, ask: m.ask, step: m.step, q }, q ? [q.p.buffer, q.n.buffer, q.c.buffer, q.i.buffer] : []);
  }
};
