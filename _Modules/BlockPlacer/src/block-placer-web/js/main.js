// The block placer: walk at eye level and place, clear or chisel blocks in a world made from a seed. Every action
// is also a call (window.placer and the host's messages), so she places, builds and learns as you do.
import * as THREE from './shared/three.module.min.js';
import { World, CHUNK, AIR, BITS, SEA, SNOW, FLOOR } from './world.js';
import { FACES, TURNS, turnCorner, lightOf, PER_ROW, SIDES, meshCells, farMesh, primaryColour } from './mesher.js';
import { buildBlocks } from './blocks.js';
import { KENNEY } from './kenney.js';
import { Painter } from './shared/painter.js';
import { makeWindow } from './shared/win.js';
import { QuickPick } from './quickpick.js';
import { STOCK_BODY, makeBody, bodyPose, legDrop, makeCreature, CREATURES, figureChecks, makeAnimator, makeStill, STOCK_CLIPS, clipChecks, drives, samplePose, below } from './figure.js';
import { makeMaker } from './animate.js';
import { makeBrain, newGraph, NODES, limbPattern, CAPTURE_SECONDS, graphChecks, guardGraph } from './graph.js';
import { makeBlueprinting } from './blueprinting.js';

const params = new URLSearchParams(location.search);
const blocks = buildBlocks();
// SkinMaker's seamless faces, 64 x 64, where there are some: <name>.png, or <name>_top/_side/_bottom.png. The rest keep
// the faces drawn here from a seed.
async function takeFaces() {
  // The one-file build carries its faces inside it (window.placerFaces); the page reads its textures folder.
  const inside = window.placerFaces;
  let files = inside ? Object.keys(inside) : [];
  if (!inside) try { files = await (await fetch('textures/index.json')).json(); } catch (e) { return; }
  const load = f => new Promise(ok => { const im = new Image(); im.onload = () => ok(im); im.onerror = () => ok(null); im.src = inside ? inside[f] : 'textures/' + f; });
  for (const b of blocks.list) {
    if (!b.faces) continue;
    const byFile = b.files || KENNEY[b.name];
    for (const part of ['top', 'side', 'bottom', 'front']) {
      if (part === 'front' && !(byFile && byFile.front)) continue;
      const own = files.includes(b.name + '_' + part + '.png') ? b.name + '_' + part + '.png' : files.includes(b.name + '.png') ? b.name + '.png' : null;
      const file = byFile && files.includes(byFile[part]) ? byFile[part] : own;
      if (!file) continue;
      const im = await load(file); if (!im) continue;
      const c = document.createElement('canvas'); c.width = c.height = 64; c.getContext('2d').drawImage(im, 0, 0, 64, 64);
      b.faces[part] = c;
    }
    b.icon = (b.faces.front || b.faces.side).toDataURL();
  }
}
await takeFaces();
let world = new World(Number(params.get('seed')) || 48213, blocks);

// The atlas: every face of every block in one picture, so a chunk is one mesh.
const TILE = 64;
// The atlas is 1024 x 1024: 256 faces.
const atlas = document.createElement('canvas');
atlas.width = TILE * PER_ROW; atlas.height = TILE * PER_ROW;
const ag = atlas.getContext('2d');
ag.imageSmoothingEnabled = false;
const slot = {};
let next = 0;
// Each side of a block has its slot: a stock block's four sides share one picture, a painted block's each have their own.
const SIDE_OF = { top: 'top', under: 'bottom', right: 'side', left: 'side', front: 'side', back: 'side' };
function lay(b) {
  const seen = new Map();
  for (const side of Object.keys(SIDE_OF)) {
    const pic = b.faces[side] || b.faces[SIDE_OF[side]];
    if (!seen.has(pic)) { const i = next++; ag.clearRect((i % PER_ROW) * TILE, Math.floor(i / PER_ROW) * TILE, TILE, TILE); ag.drawImage(pic, (i % PER_ROW) * TILE, Math.floor(i / PER_ROW) * TILE, TILE, TILE); seen.set(pic, i); }
    slot[b.id + side] = seen.get(pic);
  }
}
for (const b of blocks.list) if (b.faces) lay(b);
const atlasTex = new THREE.CanvasTexture(atlas);
atlasTex.magFilter = THREE.NearestFilter; atlasTex.minFilter = THREE.NearestFilter; atlasTex.colorSpace = THREE.SRGBColorSpace;
const solidMat = new THREE.MeshLambertMaterial({ map: atlasTex, vertexColors: true });
const clearMat = new THREE.MeshLambertMaterial({ map: atlasTex, vertexColors: true, transparent: true, opacity: 0.8, depthWrite: false, side: THREE.DoubleSide });
// Leaves and plants: their see-through pixels cut out, the rest solid.
const cutMat = new THREE.MeshLambertMaterial({ map: atlasTex, vertexColors: true, alphaTest: 0.4, side: THREE.DoubleSide });
// The pieces' own: a merged quad's picture repeats once a cell, read from its tile by the cell's place in the quad.
function tiled(mat) {
  mat.onBeforeCompile = shader => {
    shader.vertexShader = 'attribute vec2 tile;\nvarying vec2 vTile;\n' + shader.vertexShader.replace('#include <uv_vertex>', '#include <uv_vertex>\n\tvTile = tile;');
    shader.fragmentShader = 'varying vec2 vTile;\n' + shader.fragmentShader.replace('#include <map_fragment>',
      '#ifdef USE_MAP\n\tdiffuseColor *= texture2D( map, vTile + fract( vMapUv ) * ' + (1 / PER_ROW).toFixed(8) + ' );\n#endif');
  };
  mat.customProgramCacheKey = () => 'tiled';
  return mat;
}
const chunkMat = { solid: tiled(solidMat.clone()), clear: tiled(clearMat.clone()), cut: tiled(cutMat.clone()) };
// Far ground: plain colours, no pictures.
const farMat = new THREE.MeshLambertMaterial({ vertexColors: true });

const canvas = document.getElementById('world');
const renderer = new THREE.WebGLRenderer({ canvas, antialias: false, preserveDrawingBuffer: params.has('still') });
renderer.setPixelRatio(Math.min(devicePixelRatio, 1.5));
const scene = new THREE.Scene();
scene.background = new THREE.Color(0x86b8dc);
// Pieces near are drawn whole; far ground out to FAR pieces is drawn coarse, the fog closing in before its edge.
const VIEW = 3, FAR = 10, FOG_NEAR = 40, FOG_FAR = FAR * CHUNK + 4;
scene.fog = new THREE.Fog(0xa8c9e0, FOG_NEAR, FOG_FAR);
const camera = new THREE.PerspectiveCamera(72, 1, 0.05, FOG_FAR + 40);
scene.add(new THREE.HemisphereLight(0xffffff, 0x445533, 1.5));
const sun = new THREE.DirectionalLight(0xfff1dd, 1.6); sun.position.set(30, 60, 20); scene.add(sun);

const WAYS = 24;
const bitAt = (x, y, z) => (y * BITS + z) * BITS + x;
// A grid of bits turned the same way, about its middle.
// A block into a cell: one made in the block editor with bits taken away goes in as its bits.
function setBlock(x, y, z, b, by) {
  if (!b.bits) return world.set(x, y, z, b.id, by);
  if (!world.fill(x, y, z, b.bits.slice(), by)) return false;
  meshBits(x + ',' + y + ',' + z); return true;
}
function turnGrid(grid, f) {
  if (!f) return grid.slice();
  const out = new Uint32Array(grid.length), h = (BITS - 1) / 2;
  for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) {
    const v = grid[bitAt(x, y, z)]; if (!v) continue;
    const r = TURNS[f]([x - h, y - h, z - h]);
    out[bitAt(Math.round(r[0] + h), Math.round(r[1] + h), Math.round(r[2] + h))] = v;
  }
  return out;
}

// A grid turned back from facing f to as drawn.
function unturnGrid(grid, f) {
  if (!f) return grid.slice();
  const out = new Uint32Array(grid.length), h = (BITS - 1) / 2, c = [0, 1, 2].map(i => TURNS[f]([i === 0 ? 1 : 0, i === 1 ? 1 : 0, i === 2 ? 1 : 0]));
  for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) {
    const v = grid[bitAt(x, y, z)]; if (!v) continue;
    const p = [x - h, y - h, z - h], r = c.map(col => col[0] * p[0] + col[1] * p[1] + col[2] * p[2]);
    out[bitAt(Math.round(r[0] + h), Math.round(r[1] + h), Math.round(r[2] + h))] = v;
  }
  return out;
}

const meshes = new Map();
// The page's side of the mesher: its world, its blocks' kinds, their face tiles and whether markers show.
const tileOf = (id, side) => slot[id + SIDES[side]] || 0;
const pageCells = {
  get: (x, y, z) => world.get(x, y, z),
  facing: (x, y, z) => (world.facing.size ? world.facing.get(x + ',' + y + ',' + z) : 0),
  get info() { return blocks.list; },
  tile: tileOf,
  get markers() { return markersOn(); },
};
const chunking = { merge: true, worker: true, far: true, made: 0, asked: 0 };
// A piece's mesh in the scene in place of what it had.
function showChunk(k, parts) {
  const old = meshes.get(k);
  if (old) for (const m of old) { scene.remove(m); m.geometry.dispose(); }
  const made = partMeshes(parts);
  for (const m of made) scene.add(m);
  meshes.set(k, made);
}
// The mesher's parts as meshes, each in its kind's material.
function partMeshes(parts) {
  const made = [];
  for (const [name, q] of Object.entries(parts)) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(q.p, 3));
    g.setAttribute('normal', new THREE.BufferAttribute(q.n, 3));
    g.setAttribute('uv', new THREE.BufferAttribute(q.u, 2));
    g.setAttribute('tile', new THREE.BufferAttribute(q.t, 2));
    g.setAttribute('color', new THREE.BufferAttribute(q.c, 3));
    g.setIndex(new THREE.BufferAttribute(q.i, 1));
    g.computeBoundingSphere();
    made.push(new THREE.Mesh(g, chunkMat[name]));
  }
  return made;
}
// A piece meshed here and now, as a change needs: the worker's copy gets the piece as it now is, and an answer it
// was still working on for it is let go.
function meshChunk(cx, cy, cz) {
  const k = cx + ',' + cy + ',' + cz;
  chunkAsks.delete(k);
  showChunk(k, meshCells(pageCells, cx, cy, cz, CHUNK, chunking.merge));
  if (world.changedChunks.has(k)) { if (chunker) chunkPut(k); farStale(cx, cz); }
}

// The chunk worker, when the page can start one: pieces made and meshed off this thread, nearest first.
const chunkAsks = new Map(), farAsks = new Map(), farMeshes = new Map();
let chunker = null, askNo = 0;
try {
  // The one-file page brings its worker whole, as the page itself can't be a worker's neighbour there.
  chunker = new Worker(window.placerWorker || new URL('./chunks.worker.js', import.meta.url), { type: 'module' });
  chunker.onerror = e => { window.placerErrors.push('chunk worker: ' + (e.message || 'failed')); chunker = null; chunkAsks.clear(); farAsks.clear(); };
  chunker.onmessage = e => chunkAnswer(e.data);
} catch (e) { chunker = null; }
// Each block's face tiles and plain colour, and what kind it is, as the worker needs them.
function blocksMessage(kind) {
  const info = blocks.list.map(b => ({ liquid: !!b.liquid, alpha: !!b.alpha, cutout: !!b.cutout, plant: !!b.plant, flat: !!b.flat, marker: !!b.marker }));
  const tiles = blocks.list.map(b => SIDES.map((_, side) => tileOf(b.id, side)));
  const colours = blocks.list.map(b => {
    if (b.primary) return b.primary;
    if (!b.faces || !b.faces.top) return [0.5, 0.5, 0.5];
    if (!b.plainColour) { const c = b.faces.top.getContext ? b.faces.top.getContext('2d').getImageData(4, 4, 1, 1).data : [128, 128, 128]; b.plainColour = [c[0] / 255, c[1] / 255, c[2] / 255]; }
    return b.plainColour;
  });
  return { kind, names: blocks.list.map(b => b.name), info, tiles, colours, water: blocks.byName.water.id };
}
function chunkPiece(k) {
  const cells = world.chunks.get(k), [cx, cy, cz] = k.split(',').map(Number), facing = [];
  for (const [cell, f] of world.facing) { const [x, y, z] = cell.split(',').map(Number); if (Math.floor(x / CHUNK) === cx && Math.floor(y / CHUNK) === cy && Math.floor(z / CHUNK) === cz) facing.push([cell, f]); }
  return { k, cells: cells ? cells.slice() : new Uint8Array(CHUNK * CHUNK * CHUNK), facing };
}
function chunkPut(k) { if (chunker) chunker.postMessage(Object.assign({ kind: 'put' }, chunkPiece(k))); }
// Far ground of changed columns: each cell of bits by its primary colour, the changed columns with the top of their
// highest changed piece or bits, and a world as the seed made it to tell built cells from its own.
const farBits = new Map();
let farSeed = null;
function farBuilt() {
  const cols = new Map(), raise = (x, y, z) => { const k = Math.floor(x / CHUNK) + ',' + Math.floor(z / CHUNK), was = cols.get(k); if (was === undefined || y > was) cols.set(k, y); };
  for (const k of world.changedChunks) { const [cx, cy, cz] = k.split(',').map(Number); raise(cx * CHUNK, cy * CHUNK + CHUNK - 1, cz * CHUNK); }
  for (const cell of farBits.keys()) { const [x, y, z] = cell.split(',').map(Number); raise(x, y, z); }
  if (!farSeed || farSeed.seed !== world.seed || farSeed.flat !== world.flat) farSeed = new World(world.seed, blocks, { flat: world.flat });
  return { cols, seed: farSeed, bit: (x, y, z) => (farBits.size ? farBits.get(x + ',' + y + ',' + z) : undefined) };
}
// A column changed out past the near pieces: its far ground goes and is asked for again as it now is.
function farStale(cx, cz) {
  const [pcx, , pcz] = playerPiece(), k = cx + ',' + cz;
  if (Math.max(Math.abs(cx - pcx), Math.abs(cz - pcz)) <= VIEW) return;
  const m = farMeshes.get(k);
  if (m) { scene.remove(m); m.geometry.dispose(); farMeshes.delete(k); }
  farAsks.delete(k);
}
// A cell of bits changed: its primary colour kept, and told to the worker when it differs.
function farBit(cell, grid) {
  const was = farBits.get(cell), now = grid ? primaryColour(grid, BITS) : null;
  if (String(was || '') === String(now || '')) return;
  if (now) farBits.set(cell, now); else farBits.delete(cell);
  if (chunker) chunker.postMessage({ kind: 'bit', cell, colour: now });
  const [x, , z] = cell.split(',').map(Number);
  farStale(Math.floor(x / CHUNK), Math.floor(z / CHUNK));
}
// A new world, or one loaded: the worker starts its copy again with every changed piece, and what was drawn goes.
function chunksReset() {
  wearReset();
  for (const list of meshes.values()) for (const m of list) { scene.remove(m); m.geometry.dispose(); }
  meshes.clear(); chunkAsks.clear(); farAsks.clear();
  for (const m of farMeshes.values()) { scene.remove(m); m.geometry.dispose(); }
  farMeshes.clear(); farBits.clear();
  for (const [cell, grid] of world.bits) farBits.set(cell, primaryColour(grid, BITS));
  if (chunker) chunker.postMessage(Object.assign(blocksMessage('world'), { seed: world.seed, flat: world.flat, markers: markersOn(), pieces: [...world.changedChunks].map(chunkPiece), bits: [...farBits] }));
}
function chunkAnswer(m) {
  if (m.kind === 'made') {
    if (chunkAsks.get(m.k) !== m.ask) return;
    chunkAsks.delete(m.k);
    const [cx, cy, cz] = m.k.split(',').map(Number);
    if (m.cells && !world.chunks.has(m.k)) world.adopt(cx, cy, cz, m.cells);
    if (!nearPiece(cx, cy, cz, 2)) return;
    showChunk(m.k, m.parts); chunking.made++;
  } else if (m.kind === 'far') {
    if (farAsks.get(m.k) !== m.ask) return;
    farAsks.delete(m.k);
    if (m.q) showFar(m.k, m.q, m.step);
  }
}
function showFar(k, q, step) {
  const old = farMeshes.get(k);
  if (old) { scene.remove(old); old.geometry.dispose(); }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(q.p, 3));
  g.setAttribute('normal', new THREE.BufferAttribute(q.n, 3));
  g.setAttribute('color', new THREE.BufferAttribute(q.c, 3));
  g.setIndex(new THREE.BufferAttribute(q.i, 1));
  g.computeBoundingSphere();
  const m = new THREE.Mesh(g, farMat); m.userData.step = step;
  scene.add(m); farMeshes.set(k, m);
}
const playerPiece = () => [Math.floor(player.pos.x / CHUNK), Math.floor(player.pos.y / CHUNK), Math.floor(player.pos.z / CHUNK)];
// Within the near pieces kept, with room to spare before one is let go.
function nearPiece(cx, cy, cz, spare) {
  const [pcx, pcy, pcz] = playerPiece();
  return Math.abs(cx - pcx) <= VIEW + spare && Math.abs(cz - pcz) <= VIEW + spare && Math.abs(cy - pcy) <= 2 + spare;
}

// Bits: each cell with a grid is one mesh of its bits' open faces, each bit its own colour.
const bitMeshes = new Map();
const bitMat = new THREE.MeshLambertMaterial({ vertexColors: true });
function bitGeometry(grid, ox, oy, oz, open) {
  const p = [], c = [], idx = [], s = 1 / BITS, col = new THREE.Color();
  for (let by = 0; by < BITS; by++) for (let bz = 0; bz < BITS; bz++) for (let bx = 0; bx < BITS; bx++) {
    const v = grid[bitAt(bx, by, bz)];
    if (!v) continue;
    col.setHex(v & 0xffffff);
    for (const F of FACES) {
      const nx = bx + F.d[0], ny = by + F.d[1], nz = bz + F.d[2];
      const inside = nx >= 0 && ny >= 0 && nz >= 0 && nx < BITS && ny < BITS && nz < BITS;
      if (inside ? grid[bitAt(nx, ny, nz)] : !open(F.d)) continue;
      const base = p.length / 3;
      for (const k of F.c) { p.push(ox + (bx + k[0]) * s, oy + (by + k[1]) * s, oz + (bz + k[2]) * s); c.push(col.r * F.l, col.g * F.l, col.b * F.l); }
      idx.push(base, base + 1, base + 2, base, base + 2, base + 3);
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3));
  g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3));
  g.setIndex(idx); g.computeVertexNormals();
  return g;
}
function meshBits(cell) {
  const old = bitMeshes.get(cell);
  if (old) { scene.remove(old); old.geometry.dispose(); bitMeshes.delete(cell); }
  const grid = world.bits.get(cell);
  farBit(cell, grid);
  if (!grid) return;
  const [x, y, z] = cell.split(',').map(Number);
  // A bit's face at the cell's edge shows unless a whole block covers it.
  const open = d => { const n = world.get(x + d[0], y + d[1], z + d[2]), nd = blocks.list[n]; return n === AIR || !!(nd.liquid || nd.alpha || nd.plant || nd.cutout || nd.marker); };
  const m = new THREE.Mesh(bitGeometry(grid, x, y, z, open), bitMat);
  scene.add(m); bitMeshes.set(cell, m);
}

// A block as bits, for cutting into: each bit takes the colour of the nearest face's picture where it lies, and a
// see-through pixel leaves its bit empty, so a block cut into looks as it did.
const asBits = new Map();
function bitsOf(id, f = 0) {
  const key = id + ':' + f;
  if (asBits.has(key)) return asBits.get(key);
  const b = blocks.list[id], px = {};
  for (const side of Object.keys(SIDE_OF)) { const pic = b.faces[side] || b.faces[SIDE_OF[side]]; px[side] = { d: pic.getContext('2d').getImageData(0, 0, pic.width, pic.height).data, w: pic.width }; }
  const grid = new Uint32Array(BITS * BITS * BITS), E = BITS - 1;
  for (let y = 0; y < BITS; y++) for (let z = 0; z < BITS; z++) for (let x = 0; x < BITS; x++) {
    const near = [[E - y, 'top', x, z], [y, 'under', x, E - z], [E - x, 'right', E - z, E - y], [x, 'left', z, E - y], [E - z, 'front', x, E - y], [z, 'back', E - x, E - y]];
    let n = near[0]; for (const m of near) if (m[0] < n[0]) n = m;
    const { d, w } = px[n[1]], i = (Math.floor((n[3] + 0.5) * w / BITS) * w + Math.floor((n[2] + 0.5) * w / BITS)) * 4;
    if (d[i + 3] < 128) continue;
    grid[bitAt(x, y, z)] = (0xff000000 | d[i] << 16 | d[i + 1] << 8 | d[i + 2]) >>> 0;
  }
  const out = turnGrid(grid, f);
  asBits.set(key, out);
  return out;
}

// Pieces: a cell of bits copied with the middle mouse, held in the bar as ids -2, -3 and on.
const pieces = [];
const pieceOf = id => pieces[-2 - id];
function addPiece(grid) {
  const c = document.createElement('canvas'); c.width = c.height = BITS; const g = c.getContext('2d');
  for (let y = 0; y < BITS; y++) for (let x = 0; x < BITS; x++) for (let z = BITS - 1; z >= 0; z--) {
    const v = grid[bitAt(x, y, z)]; if (!v) continue;
    g.fillStyle = '#' + (v & 0xffffff).toString(16).padStart(6, '0'); g.fillRect(x, BITS - 1 - y, 1, 1); break;
  }
  pieces.push({ grid: grid.slice(), icon: c.toDataURL() });
  return -2 - (pieces.length - 1);
}

// The player: a box 0.6 wide and 1.7 tall, eyes at 1.6; walks, jumps and falls, stepping up nothing taller than its jump.
const player = { pos: new THREE.Vector3(), vel: new THREE.Vector3(), yaw: 0, pitch: 0, ground: false };
Object.assign(player.pos, world.spawn(8, 8));
const keys = new Set();
function collides(p) {
  const x0 = p.x - 0.3, x1 = p.x + 0.3, y0 = p.y, y1 = p.y + 1.7, z0 = p.z - 0.3, z1 = p.z + 0.3;
  const lo = (v, c) => Math.max(0, Math.floor((v - c) * BITS)), hi = (v, c) => Math.min(BITS - 1, Math.ceil((v - c) * BITS) - 1);
  for (let x = Math.floor(x0); x <= Math.floor(x1); x++)
    for (let y = Math.floor(y0); y <= Math.floor(y1); y++)
      for (let z = Math.floor(z0); z <= Math.floor(z1); z++) {
        const b = world.get(x, y, z), d = blocks.list[b];
        if (b !== AIR && !d.liquid && !d.marker && !d.plant) return true;
        // A cell of bits stops you only where its bits are, so a box with holes can be walked into.
        const g = world.bits.get(x + ',' + y + ',' + z); if (!g) continue;
        for (let by = lo(y0, y); by <= hi(y1, y); by++) for (let bz = lo(z0, z); bz <= hi(z1, z); bz++) for (let bx = lo(x0, x); bx <= hi(x1, x); bx++)
          if (g[bitAt(bx, by, bz)]) return true;
      }
  return false;
}
// Whether a box (a block, or one bit) would be placed inside you.
function inPlayer(x, y, z, size) {
  const p = player.pos;
  return x < p.x + 0.3 && x + size > p.x - 0.3 && y < p.y + 1.7 && y + size > p.y && z < p.z + 0.3 && z + size > p.z - 0.3;
}
const physics = { on: !params.has('still') };
const sky = { bg: new THREE.Color(0x86b8dc), fog: new THREE.Color(0xa8c9e0) }, deep = new THREE.Color(0x1f5f75);
const wet = (x, y, z) => { const b = world.get(Math.floor(x), Math.floor(y), Math.floor(z)); return b !== AIR && !!blocks.list[b].liquid && y - Math.floor(y) < 0.88; };
// One body's step, the player's or hers. held names the controls down: KeyW, KeyS, KeyA, KeyD, Space, ShiftLeft, and
// Crouch (hers only), which walks slowly and never off the edge of what she stands on.
function stepBody(b, held, dt, walk = true) {
  const p = b.pos;
  // In water: slower, sinking slowly, Space to rise; at the bank, Space lifts you out over a block as a swimmer climbs out.
  const feet = wet(p.x, p.y + 0.1, p.z), waist = wet(p.x, p.y + 0.9, p.z), swim = feet || waist, crouch = held.has('Crouch');
  const speed = (crouch ? 1.3 : held.has('ShiftLeft') ? 6.5 : 4.3) * (swim ? 0.55 : 1), f = new THREE.Vector3(), s = new THREE.Vector3();
  f.set(-Math.sin(b.yaw), 0, -Math.cos(b.yaw)); s.set(-f.z, 0, f.x);
  const want = new THREE.Vector3();
  if (walk) {
    if (held.has('KeyW')) want.add(f); if (held.has('KeyS')) want.sub(f);
    if (held.has('KeyD')) want.add(s); if (held.has('KeyA')) want.sub(s);
  }
  if (want.lengthSq()) want.normalize().multiplyScalar(speed);
  b.vel.x = want.x; b.vel.z = want.z;
  if (physics.on) {
    if (swim) {
      b.vel.y += (-1.2 - 2.5 * b.vel.y) * dt;
      if (held.has('Space')) b.vel.y = Math.min(2.2, b.vel.y + 9 * dt);
      if (held.has('Space') && b.bump && !waist) b.vel.y = 8.2;
    } else b.vel.y -= 24 * dt;
  }
  if (held.has('Space') && b.ground && !swim) b.vel.y = 8.2;
  const stood = b.ground;
  b.ground = false; b.bump = false;
  for (const axis of ['x', 'y', 'z']) {
    const was = p[axis];
    p[axis] += b.vel[axis] * dt;
    if (axis !== 'y' && crouch && stood && !collides(p) && !collides({ x: p.x, y: p.y - 0.1, z: p.z })) { p[axis] = was; continue; }
    if (collides(p)) {
      // Walking into something low (bits, up to half a block) steps up onto it.
      if (axis !== 'y' && stood) {
        const y0 = p.y;
        for (let h = 1; h <= BITS / 2 && collides(p); h++) p.y = y0 + h / BITS;
        if (!collides(p)) continue;
        p.y = y0;
      }
      p[axis] = was;
      if (axis === 'y') { if (b.vel.y < 0) b.ground = true; b.vel.y = 0; } else b.bump = true;
    }
  }
  // Standing on ground is remembered; falling out of the world brings you back to it.
  if (b.ground) b.safe = p.clone();
  if (p.y < (b.safe ? b.safe.y : SEA) - 256 || Math.abs(p.y) > 30000) { Object.assign(p, b.safe || world.spawn(8, 8)); b.vel.set(0, 0, 0); }
}
function move(dt) {
  // With a fish on the line, W, A, S and D fight the fish instead of walking.
  stepBody(player, keys, dt, fishing.phase !== 'fight');
  const p = player.pos;
  camera.position.set(p.x, p.y + 1.6, p.z);
  camera.rotation.set(player.pitch, player.yaw, 0, 'YXZ');
  // Under water the view goes blue and near.
  const under = wet(camera.position.x, camera.position.y, camera.position.z);
  scene.background.copy(under ? deep : sky.bg); scene.fog.color.copy(under ? deep : sky.fog);
  scene.fog.near = under ? 0.5 : FOG_NEAR; scene.fog.far = under ? 12 : FOG_FAR;
}

// What the crosshair points at, a sixteenth at a time so bits are hit as bits: the cell, the cell before it, the bit
// hit and the empty bit before it (bits counted in sixteenths across the world).
const cellOfBit = g => g.map(v => Math.floor(v / BITS));
const localOfBit = g => g.map(v => ((v % BITS) + BITS) % BITS);
function pointAt(max = 7, eyes = camera.position, turn = camera.rotation) {
  const o = eyes.clone().multiplyScalar(BITS), d = new THREE.Vector3(0, 0, -1).applyEuler(turn);
  const at = [Math.floor(o.x), Math.floor(o.y), Math.floor(o.z)], step = [Math.sign(d.x), Math.sign(d.y), Math.sign(d.z)];
  const tDelta = [Math.abs(1 / d.x), Math.abs(1 / d.y), Math.abs(1 / d.z)];
  const tMax = [0, 1, 2].map(i => { const v = [o.x, o.y, o.z][i], s = step[i]; return s > 0 ? (Math.floor(v) + 1 - v) * tDelta[i] : s < 0 ? (v - Math.floor(v)) * tDelta[i] : Infinity; });
  let cell = cellOfBit(at), from = null, before = null;
  for (let t = 0; t < max * BITS;) {
    const c = cellOfBit(at);
    if (c[0] !== cell[0] || c[1] !== cell[1] || c[2] !== cell[2]) { from = cell; cell = c; }
    const b = world.get(c[0], c[1], c[2]);
    // Water and level markers are passed through unless the same is in hand: then they can be cleared and built against.
    let hit = b !== AIR && (!blocks.list[b].liquid || b === heldId()) && !(blocks.list[b].marker && !markersOn());
    if (!hit) { const g = world.bits.get(c.join(',')); if (g) { const l = localOfBit(at); hit = !!g[bitAt(l[0], l[1], l[2])]; } }
    if (hit) return { x: c[0], y: c[1], z: c[2], from, bit: at.slice(), before, t: t / BITS };
    before = at.slice();
    const a = tMax[0] < tMax[1] ? (tMax[0] < tMax[2] ? 0 : 2) : (tMax[1] < tMax[2] ? 1 : 2);
    t = tMax[a]; tMax[a] += tDelta[a]; at[a] += step[a];
  }
  return null;
}

// The nine bars of nine: the one in use is large, the next above and below small; Shift and the wheel move between them.
const bars = [];
const order = ['planks', 'cobble', 'flagstone', 'brick', 'glass', 'grass', 'dirt', 'stone', 'sand', 'snow', 'log', 'leaves', 'water'];
for (let b = 0; b < 9; b++) bars.push(Array.from({ length: 9 }, (_, i) => blocks.byName[order[(b * 9 + i) % order.length]].id));
// The colour bits tool: a bar slot that places single bits of one solid colour on and against normal blocks; E changes its colour.
const TOOL = -1;
bars[0][8] = TOOL;
// The empty hand: a tenth slot at the side of every bar. Holding it, nothing is placed and nothing shows where you look.
const HAND = 9, EMPTY = -1000;
// Q's modes; bits are placed with the colour bits tool, not a mode.
const MODES = ['block', 'flat', 'down'];
// Fills: from the open cell a placement would go in, the hole at that level (closed in all round, or nothing) or the
// column straight down to the next block. A fill that would run into the open fills nothing.
// A drag to size starts only after the press is held HOLD ms; let go sooner, it was a single click.
const FILL_MOST = 4096, FILL_REACH = 64, AREA_SIDE = 64, HOLD = 500;
const openCell = (x, y, z) => world.get(x, y, z) === AIR && !world.bits.has(x + ',' + y + ',' + z);
function fillCells(kind, x, y, z) {
  if (!openCell(x, y, z)) return [];
  if (kind === 'down') {
    const out = [];
    for (let at = y; out.length < 256 && openCell(x, at, z); at--) out.push([x, at, z]);
    return openCell(x, y - out.length, z) ? [] : out;
  }
  const seen = new Set([x + ',' + z]), out = [[x, y, z]];
  for (let i = 0; i < out.length; i++) {
    const [cx, , cz] = out[i];
    for (const [dx, dz] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
      const nx = cx + dx, nz = cz + dz, k = nx + ',' + nz;
      if (seen.has(k) || !openCell(nx, y, nz)) continue;
      if (out.length >= FILL_MOST || Math.abs(nx - x) > FILL_REACH || Math.abs(nz - z) > FILL_REACH) return [];
      seen.add(k); out.push([nx, y, nz]);
    }
  }
  return out;
}
function heldId() { return state.slot === HAND ? EMPTY : bars[state.bar][state.slot]; }
// Whatever is picked or copied goes in the slot in use, or, from the empty hand, back in the last slot used.
function markersOn() { const id = heldId(); return id >= 0 && id < ITEM && !!blocks.list[id] && !!blocks.list[id].marker; }
let markersWere = false;
// Shown or hidden on a change of what's in hand: only the pieces holding a marker are drawn again.
function markersChanged() {
  const on = markersOn(); if (on === markersWere) return; markersWere = on;
  if (chunker) chunker.postMessage({ kind: 'markers', on });
  const redo = new Set();
  for (const cell of world.built) { const [x, y, z] = cell.split(',').map(Number), b = blocks.list[world.get(x, y, z)]; if (b && b.marker) redo.add([Math.floor(x / CHUNK), Math.floor(y / CHUNK), Math.floor(z / CHUNK)].join(',')); }
  for (const k of redo) { const [cx, cy, cz] = k.split(',').map(Number); if (meshes.has(k)) meshChunk(cx, cy, cz); }
  drawMap();
}
function setHeld(id) { if (state.slot === HAND) state.slot = state.last || 0; bars[state.bar][state.slot] = id; }
// Items held in the bar as blocks are, ids from ITEM on, and what goes in the bag: Kenney's pictures (CC0,
// textures/kenney/CREDITS.txt).
const ITEM = 10000;
const picUrl = f => window.placerFaces ? window.placerFaces[f] : 'textures/' + f;
const items = [{ name: 'rod', label: 'Fishing rod', folder: 'Tools', file: 'kenney/items/fishingPole.png', held: 'kenney/items/fishingPole_held.png' },
  { name: 'pickaxe', label: 'Pickaxe', folder: 'Tools', file: 'kenney/items/pick_iron.png' },
  { name: 'axe', label: 'Axe', folder: 'Tools', file: 'kenney/items/axe_iron.png' },
  { name: 'shovel', label: 'Shovel', folder: 'Tools', file: 'kenney/items/shovel_iron.png' },
  { name: 'wand', label: 'Wand', folder: 'Tools', file: 'kenney/items/hammer_gold.png' }];
for (const it of items) it.icon = picUrl(it.file);
const itemOf = id => id >= ITEM ? items[id - ITEM] : null;
const catches = { fish: { label: 'Fish', icon: picUrl('kenney/items/fish.png') }, bark: { label: 'Bark', icon: barkIcon() } };
// Bark as it comes off a log, drawn here: strips of the log's own browns.
function barkIcon() {
  const c = document.createElement('canvas'); c.width = c.height = 16; const g = c.getContext('2d'), tones = ['#5a3e22', '#6b4a2a', '#4a321b'];
  for (let x = 3; x < 13; x++) for (let y = 2; y < 14; y++) { g.fillStyle = tones[(x * 7 + (y >> 2) * 3) % 3]; g.fillRect(x + (y > 7 ? 1 : 0), y, 1, 1); }
  return c.toDataURL();
}
// What a bag entry shows: a catch or a drop by its own picture, a block by its face.
const bagLook = name => catches[name] || (blocks.byName[name] ? { label: blocks.byName[name].label || name, icon: blocks.byName[name].icon } : { label: name, icon: '' });
const bag = [];
bars[0][7] = ITEM;
const state = { wand: Number(localStorage.getItem('placer.wand') || 0) || blocks.byName.planks.id, drag: localStorage.getItem('placer.drag') === '1', grid: localStorage.getItem('placer.grid') === '1', bar: 0, slot: 0, mode: 'block', colour: 0x8a5a2b, tool: Number(localStorage.getItem('placer.tool') || 0xe0466c), turning: false, facing: 0 };
const hexOf = n => '#' + (n >>> 0 & 0xffffff).toString(16).padStart(6, '0');
function slotLook(el, id) {
  if (id === TOOL) { el.style.backgroundImage = 'none'; el.style.backgroundColor = hexOf(state.tool); el.classList.add('tool'); }
  else { el.style.backgroundImage = 'url(' + (id <= -2 ? pieceOf(id).icon : id >= ITEM ? itemOf(id).icon : blocks.list[id].icon) + ')'; el.style.backgroundColor = ''; }
  if (id >= ITEM && itemOf(id).name === 'wand' && state.wand !== null && blocks.list[state.wand]) { const w = document.createElement('i'); w.className = 'wandblock'; w.style.backgroundImage = 'url(' + blocks.list[state.wand].icon + ')'; el.appendChild(w); }
}
function drawBars() {
  const big = document.getElementById('bar'); big.innerHTML = '';
  if (state.slot !== HAND) state.last = state.slot;
  markersChanged();
  bars[state.bar].forEach((id, i) => {
    const d = document.createElement('div'); d.className = i === state.slot ? 'on' : '';
    slotLook(d, id);
    d.innerHTML = '<span>' + (i + 1) + '</span>' + (id === TOOL ? '<i class="bitglyph"></i><b class="ekey">E</b>' : ''); dropOn(d, state.bar, i); big.appendChild(d);
  });
  const hand = document.createElement('div'); hand.className = 'hand' + (state.slot === HAND ? ' on' : '');
  hand.innerHTML = '<span>0</span><svg width="22" height="24" viewBox="0 0 22 24"><path d="M6 13V5.5a1.5 1.5 0 0 1 3 0V11M9 11V3.5a1.5 1.5 0 0 1 3 0V11M12 11V4.5a1.5 1.5 0 0 1 3 0V12M15 12V7.5a1.5 1.5 0 0 1 3 0V15c0 4-3 7-7 7s-6-2-7.5-5L2 13.5a1.4 1.4 0 0 1 2.3-1.6L6 14" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/></svg>';
  big.appendChild(hand);
  for (const [el, b] of [['barUp', (state.bar + 8) % 9], ['barDown', (state.bar + 1) % 9]]) {
    const row = document.getElementById(el); row.innerHTML = '';
    bars[b].forEach((id, n) => { const i = document.createElement('i'); slotLook(i, id); dropOn(i, b, n); row.appendChild(i); });
  }
  const dots = document.getElementById('barDots'); dots.innerHTML = '';
  for (let i = 0; i < 9; i++) { const d = document.createElement('i'); if (i === state.bar) d.className = 'on'; dots.appendChild(d); }
  for (const s of document.querySelectorAll('#mode span[data-mode]')) s.className = s.dataset.mode === state.mode ? 'on' : '';
  document.getElementById('turnTag').className = state.turning ? 'on' : '';
  heldShow();
}

// Undo (Z) and redo (C): every action, yours and hers, keeps the cells it touched as they were and as they became, one
// step each; an action made of others (placing a block turned) is one step.
const undos = [], redos = [];
let recording = 0;
const snap = ([x, y, z]) => { const cell = x + ',' + y + ',' + z, g = world.bits.get(cell); return { b: world.get(x, y, z), f: world.facing.get(cell) || 0, g: g ? g.slice() : null }; };
function record(cells, act) {
  if (recording) return act();
  const before = cells.map(snap);
  recording++;
  let done;
  try { done = act(); } finally { recording--; }
  if (done) { undos.push({ cells, before, after: cells.map(snap) }); if (undos.length > 300) undos.shift(); redos.length = 0; }
  return done;
}
function layBack([x, y, z], s, by) {
  const cell = x + ',' + y + ',' + z;
  world.fill(x, y, z, null, by);
  if (s.g) world.fill(x, y, z, s.g.slice(), by);
  else if (s.b !== AIR) world.set(x, y, z, s.b, by);
  if (s.f) world.facing.set(cell, s.f);
  meshBits(cell); remesh(x, y, z);
}
function step(from, to, side, by) {
  const one = from.pop(); if (!one) return false;
  one.cells.forEach((c, i) => layBack(c, one[side][i], by));
  to.push(one);
  tell({ did: side === 'before' ? 'undo' : 'redo', cells: one.cells, by: by || 'you' });
  return true;
}

// Her calls, the same actions as the mouse; each says what it did, for her log and for what she learns.
const placer = {
  undo(by) { return step(undos, redos, 'before', by); },
  redo(by) { return step(redos, undos, 'after', by); },
  place(x, y, z, name, by) { return record([[x, y, z], [x, y - 1, z]], () => {
    const b = blocks.byName[name]; if (!b || world.bits.has(x + ',' + y + ',' + z) || world.get(x, y, z) !== AIR && !blocks.list[world.get(x, y, z)].liquid) return false;
    if (!setBlock(x, y, z, b, by)) return false;
    // Grass under a placed block turns to dirt (the owner); a plant, a marker or water on it leaves it grass.
    if (world.get(x, y - 1, z) === blocks.byName.grass.id && !b.plant && !b.marker && !b.liquid) world.set(x, y - 1, z, blocks.byName.dirt.id, by);
    remesh(x, y, z); remesh(x, y - 1, z); tell({ did: 'place', x, y, z, block: name, by: by || 'you' }); return true;
  }); },
  // The whole cell, a block or a block cut into bits, in one go.
  clear(x, y, z, by) { return record([[x, y, z]], () => {
    if (world.get(x, y, z) === AIR && !world.bits.has(x + ',' + y + ',' + z)) return false;
    world.fill(x, y, z, null, by); meshBits(x + ',' + y + ',' + z); remesh(x, y, z); tell({ did: 'clear', x, y, z, by: by || 'you' }); return true;
  }); },
  // One bit added (a colour) or taken away (null). A whole block is cut into: it becomes its bits first, then loses one.
  bit(x, y, z, bx, by_, bz, colour, by) { return record([[x, y, z]], () => {
    const here = world.get(x, y, z), def = blocks.list[here];
    if (here !== AIR && !def.liquid) {
      if (def.plant || def.marker) { if (colour !== null) return false; world.set(x, y, z, AIR, by); }
      else world.fill(x, y, z, bitsOf(here, world.facing.get(x + ',' + y + ',' + z) || 0).slice(), by);
      remesh(x, y, z);
    }
    if (!world.setBit(x, y, z, bx, by_, bz, colour)) return false;
    meshBits(x + ',' + y + ',' + z); remesh(x, y, z); tell({ did: colour === null ? 'carve' : 'chisel', x, y, z, bit: [bx, by_, bz], by: by || 'you' }); return true;
  }); },
  // A cell edited in the Block editor put back as its bits, its facing kept; all bits taken away leaves it empty.
  edit(x, y, z, grid, by) { return record([[x, y, z]], () => {
    const cell = x + ',' + y + ',' + z, f = world.facing.get(cell) || 0;
    if (!grid || grid.length !== BITS * BITS * BITS || !world.fill(x, y, z, Uint32Array.from(grid), by)) return false;
    if (f && world.bits.has(cell)) world.facing.set(cell, f);
    meshBits(cell); remesh(x, y, z); tell({ did: 'edit', x, y, z, by: by || 'you' }); return true;
  }); },
  // A whole grid of bits (4096 colours, 0 for none, as save gives them) into an empty cell.
  fill(x, y, z, grid, by) { return record([[x, y, z]], () => {
    if (world.get(x, y, z) !== AIR && !blocks.list[world.get(x, y, z)].liquid || world.bits.has(x + ',' + y + ',' + z)) return false;
    world.fill(x, y, z, Uint32Array.from(grid), by); meshBits(x + ',' + y + ',' + z); remesh(x, y, z);
    tell({ did: 'fill', x, y, z, by: by || 'you' }); return true;
  }); },
  // Which way a placed cell faces, 0 to 5: its front to +z, +x, -z, -x, up, down. A cell of bits turns as one block, its
  // bits keeping their places on it.
  turn(x, y, z, f, by) { return record([[x, y, z]], () => {
    const cell = x + ',' + y + ',' + z, g = world.bits.get(cell);
    f = ((f | 0) % WAYS + WAYS) % WAYS;
    if (g) { const turned = turnGrid(unturnGrid(g, world.facing.get(cell) || 0), f); world.bits.set(cell, turned); }
    if (!world.turn(x, y, z, f, by)) return false;
    if (g) meshBits(cell);
    remesh(x, y, z); tell({ did: 'turn', x, y, z, facing: world.facing.get(cell) || 0, by: by || 'you' }); return true;
  }); },
  // The block or bits in a cell, into the slot in use, facing as it does.
  copy(x, y, z, by) {
    const cell = x + ',' + y + ',' + z, b = world.get(x, y, z), g = world.bits.get(cell);
    let id = null;
    if (g) id = addPiece(g);
    else if (b !== AIR && blocks.list[b].faces) id = b;
    if (id === null) return false;
    setHeld(id); state.facing = g ? 0 : world.facing.get(cell) || 0; drawBars();
    tell({ did: 'copy', x, y, z, block: g ? 'bits' : blocks.list[b].name, by: by || 'you' });
    return g ? 'bits' : blocks.list[b].name;
  },
  look(x, z, r = 8) {
    const rows = [];
    for (let dz = -r; dz <= r; dz++) { let row = ''; for (let dx = -r; dx <= r; dx++) { const y = world.spawn(x + dx, z + dz).y - 1; row += blocks.list[world.get(x + dx, y, z + dz)].name[0] || '.'; } rows.push(row); }
    return { at: [x, z], rows, built: world.built.size };
  },
  pick(bar, slotIndex) { state.bar = bar % 9; state.slot = slotIndex % 10; drawBars(); return true; },
  facing(f) { state.facing = ((f | 0) % WAYS + WAYS) % WAYS; drawBars(); return state.facing; },
  // She fishes in the water nearest you: what she catches goes in the bag.
  fish(by) {
    const p = player.pos, water = blocks.byName.water.id;
    let near = false;
    for (let r = 0; r <= 12 && !near; r++) for (let dx = -r; dx <= r && !near; dx++) for (let dz = -r; dz <= r && !near; dz++) for (let dy = -4; dy <= 2; dy++)
      if (world.get(Math.floor(p.x) + dx, Math.floor(p.y) + dy, Math.floor(p.z) + dz) === water) { near = true; break; }
    if (!near) return { water: false, caught: null };
    const caught = Math.random() < 0.6 ? 'fish' : null;
    if (caught) landCatch(caught, by || 'her');
    return { water: true, caught };
  },
  bag() { const n = {}; for (const c of bag) n[c.item] = (n[c.item] || 0) + 1; return n; },
  // A fill of one block from an open cell: 'flat' the hole at that level, 'down' to the next block below. One undo step.
  fillWith(kind, x, y, z, name, by) {
    const b = blocks.byName[name], cells = b ? fillCells(kind, x, y, z) : [];
    if (!cells.length) return 0;
    const under = cells.map(([cx, cy, cz]) => [cx, cy - 1, cz]);
    return record(cells.concat(under), () => {
      const chunks = new Set();
      for (const [cx, cy, cz] of cells) {
        world.set(cx, cy, cz, b.id, by);
        if (state.facing && !b.liquid) world.turn(cx, cy, cz, state.facing, by);
        if (world.get(cx, cy - 1, cz) === blocks.byName.grass.id && !b.plant && !b.marker && !b.liquid) world.set(cx, cy - 1, cz, blocks.byName.dirt.id, by);
        for (const [ax, ay, az] of [[cx, cy, cz], [cx, cy - 1, cz]]) chunks.add([Math.floor(ax / CHUNK), Math.floor(ay / CHUNK), Math.floor(az / CHUNK)].join(','));
      }
      for (const k of chunks) { const [a, c2, d] = k.split(',').map(Number); meshChunk(a, c2, d); }
      for (const [cx, cy, cz] of cells) remesh(cx, cy, cz);
      tell({ did: 'fill ' + kind, x, y, z, block: name, cells: cells.length, by: by || 'you' });
      return cells.length;
    });
  },
  // A box from x, y, z, w by h by d cells (each 1 to 64, 4,096 cells at most): 'fill' puts the block in each open
  // cell, 'clear' empties each built one. One undo step; gives the number of cells changed.
  area(kind, x, y, z, w, h, d, name, by) {
    const span = v => Math.max(1, Math.min(AREA_SIDE, Math.floor(v) || 1)), b = kind === 'fill' ? blocks.byName[name] : null;
    w = span(w); h = span(h); d = span(d);
    if (kind !== 'clear' && !b || w * h * d > FILL_MOST) return 0;
    const cells = [];
    for (let ay = y; ay < y + h; ay++) for (let az = z; az < z + d; az++) for (let ax = x; ax < x + w; ax++) {
      const here = world.get(ax, ay, az), cut = world.bits.has(ax + ',' + ay + ',' + az);
      if (kind === 'clear' ? here !== AIR || cut : (here === AIR || blocks.list[here].liquid) && !cut && !inPlayer(ax, ay, az, 1)) cells.push([ax, ay, az]);
    }
    if (!cells.length) return 0;
    const touched = new Map();
    for (const [cx, cy, cz] of cells) for (const c of kind === 'fill' ? [[cx, cy, cz], [cx, cy - 1, cz]] : [[cx, cy, cz]]) touched.set(c.join(','), c);
    return record([...touched.values()], () => {
      const chunks = new Set(), grass = blocks.byName.grass.id;
      for (const [cx, cy, cz] of cells) {
        if (kind === 'clear') { world.fill(cx, cy, cz, null, by); meshBits(cx + ',' + cy + ',' + cz); }
        else {
          setBlock(cx, cy, cz, b.bits ? { bits: turnGrid(b.bits, state.facing) } : b, by);
          if (state.facing && !b.liquid) world.turn(cx, cy, cz, state.facing, by);
          if (world.get(cx, cy - 1, cz) === grass && !b.plant && !b.marker && !b.liquid) world.set(cx, cy - 1, cz, blocks.byName.dirt.id, by);
        }
        for (const [ax, ay, az] of [[cx, cy, cz], [cx, cy - 1, cz]]) chunks.add([Math.floor(ax / CHUNK), Math.floor(ay / CHUNK), Math.floor(az / CHUNK)].join(','));
      }
      for (const k of chunks) { const [a, c2, e] = k.split(',').map(Number); meshChunk(a, c2, e); }
      for (const [cx, cy, cz] of cells) remesh(cx, cy, cz);
      tell({ did: kind === 'clear' ? 'clear area' : 'fill area', x, y, z, w, h, d, block: b ? name : null, cells: cells.length, by: by || 'you' });
      return cells.length;
    });
  },
  // A box of bits from x, y, z, w by h by d, all counted in sixteenths across the world (each side 1 to 64, 65,536
  // bits at most): a colour adds a bit in each open place, null takes each away, cutting into whole blocks. One undo
  // step; gives the number of bits changed.
  bitArea(colour, x, y, z, w, h, d, by) {
    const span = v => Math.max(1, Math.min(AREA_SIDE, Math.floor(v) || 1));
    w = span(w); h = span(h); d = span(d); x = Math.floor(x); y = Math.floor(y); z = Math.floor(z);
    if (w * h * d > 65536) return 0;
    const cells = new Map();
    for (let cy = Math.floor(y / BITS); cy <= Math.floor((y + h - 1) / BITS); cy++) for (let cz = Math.floor(z / BITS); cz <= Math.floor((z + d - 1) / BITS); cz++) for (let cx = Math.floor(x / BITS); cx <= Math.floor((x + w - 1) / BITS); cx++) cells.set(cx + ',' + cy + ',' + cz, [cx, cy, cz]);
    const put = colour === null || colour === undefined ? 0 : (0xff000000 | colour) >>> 0;
    return record([...cells.values()], () => {
      let n = 0;
      for (const [k, c] of cells) {
        const here = world.get(c[0], c[1], c[2]), def = blocks.list[here];
        let g = world.bits.get(k);
        if (g) g = g.slice();
        else if (here !== AIR && !def.liquid) { if (def.plant || def.marker || !def.faces) continue; g = bitsOf(here, world.facing.get(k) || 0).slice(); }
        else if (!put) continue;
        else g = new Uint32Array(BITS * BITS * BITS);
        let changed = 0;
        const lo = [x, y, z].map((v, i) => Math.max(v, c[i] * BITS)), hi = [x + w, y + h, z + d].map((v, i) => Math.min(v, (c[i] + 1) * BITS));
        for (let by_ = lo[1]; by_ < hi[1]; by_++) for (let bz = lo[2]; bz < hi[2]; bz++) for (let bx = lo[0]; bx < hi[0]; bx++) {
          const i = bitAt(bx - c[0] * BITS, by_ - c[1] * BITS, bz - c[2] * BITS);
          if (put ? g[i] || inPlayer(bx / BITS, by_ / BITS, bz / BITS, 1 / BITS) : !g[i]) continue;
          g[i] = put; changed++;
        }
        if (!changed) continue;
        world.fill(c[0], c[1], c[2], g, by); meshBits(k); remesh(c[0], c[1], c[2]); n += changed;
      }
      if (n) tell({ did: put ? 'chisel area' : 'carve area', x, y, z, w, h, d, colour: put ? hexOf(put) : null, bits: n, by: by || 'you' });
      return n;
    });
  },
  toolColour(c) { state.tool = c >>> 0 & 0xffffff; drawBars(); return hexOf(state.tool); },
  // The block the wand builds.
  wandBlock(name) {
    const b = blocks.byName[name]; if (!b || !b.faces) return null;
    state.wand = b.id; try { localStorage.setItem('placer.wand', String(b.id)); } catch (e) {}
    drawBars(); return name;
  },
  mode(m) { state.mode = MODES.includes(m) ? m : 'block'; drawBars(); return state.mode; },
  // How heavy drawing is: the last frame's triangles and draw calls, pieces near and far, asks waiting, whether the
  // worker is on and how many pieces it made.
  drawn() {
    return { triangles: renderer.info.render.triangles, calls: renderer.info.render.calls, near: meshes.size, far: farMeshes.size,
      waiting: chunkAsks.size + farAsks.size, worker: !!chunker && chunking.worker, made: chunking.made, merge: chunking.merge };
  },
  // A far column as drawn: its step, its highest top and that top's colour, or null while it isn't drawn.
  farAt(cx, cz) { const m = farMeshes.get(cx + ',' + cz); return m ? farTopOf(m.geometry.attributes.position.array, m.geometry.attributes.normal.array, m.geometry.attributes.color.array, m.userData.step) : null; },
  // Breaking's settings as they stand, changed by any given (healAfter, healTime, left, hands, handTimes, regrow) and kept.
  breaking(set) {
    if (set && typeof set === 'object') {
      for (const k of Object.keys(breakDefaults)) if (k in set && typeof set[k] === typeof breakDefaults[k]) breaking[k] = set[k];
      if (!['becomes', 'keeps'].includes(breaking.left)) breaking.left = breakDefaults.left;
      if (!['slow', 'floor'].includes(breaking.hands)) breaking.hands = breakDefaults.hands;
      try { localStorage.setItem('placer.breaking', JSON.stringify(breaking)); } catch (e) {}
    }
    return Object.assign({}, breaking);
  },
  // A cell's wear: its block, the kind its break began as, its stage of how many, how much of the stage is left (0 to
  // 1), and the seconds a whole break takes with its own tool; null with nothing there to break.
  health(x, y, z) {
    const id = world.get(x, y, z), b = blocks.list[id], r = wear.get(x + ',' + y + ',' + z), st = r && r.now === id ? r : b && id !== AIR ? stageOf(b) : null;
    if (!st) return null;
    const i = st.i, floor = st.chain.stages[i][1], end = i + 1 < st.chain.stages.length ? st.chain.stages[i + 1][1] : 1, done = r && r.now === id ? r.done : floor;
    return { block: b.name, first: r && r.now === id ? r.first : b.name, stage: i, stages: st.chain.stages.length, left: Math.max(0, Math.min(1, (end - done) / (end - floor))), seconds: BREAK_SECONDS * (st.chain.hard || 1), tool: st.chain.tool };
  },
  // Held on a cell for the seconds given with a tool's name (or none, the hand): what it came to, as a press does.
  hold(x, y, z, tool, seconds, by) {
    let got = null;
    for (let t = Math.max(0, Number(seconds) || 0); t > 1e-9; t -= 0.05) { got = wearCell(x, y, z, typeof tool === 'string' ? tool : null, Math.min(0.05, t), by) || got; if (got === 'taken' || got === null) break; }
    return got;
  },
  // A blast at a cell reaching so many cells round: each pushed on a stage, the last taken.
  blast(x, y, z, reach, by) { return [x, y, z].every(Number.isInteger) ? blast(x, y, z, Math.max(0, Math.min(6, Number.isFinite(reach) ? Math.round(reach) : 1)), by) : 0; },
  // Far columns nobody changed, the seed's way and then asking which were changed, in ms.
  farCost() { const [plain, asked] = farCost(); return { plain, asked, changed: farBuilt().cols.size }; },
  // Standing at a spot on its ground, turned and looking as asked in degrees, as where() gives them.
  stand(x, z, turn, look) {
    if (![x, z].every(Number.isFinite)) return false;
    const at = world.spawn(Math.floor(x), Math.floor(z));
    Object.assign(player.pos, { x, y: at.y, z }); player.vel.set(0, 0, 0);
    player.yaw = -(Number(turn) || 0) * Math.PI / 180; player.pitch = (Number(look) || 0) * Math.PI / 180;
    return true;
  },
  // The ways of drawing at scale on or off (merge, worker, far), for a measure of what each saves; what was drawn goes
  // and is drawn again the chosen way.
  scale(ways) {
    for (const way of ['merge', 'worker', 'far']) if (ways && typeof ways[way] === 'boolean') chunking[way] = ways[way];
    for (const list of meshes.values()) for (const m of list) { scene.remove(m); m.geometry.dispose(); }
    for (const m of farMeshes.values()) { scene.remove(m); m.geometry.dispose(); }
    meshes.clear(); farMeshes.clear(); chunkAsks.clear(); farAsks.clear();
    keepChunks(true);
    return { merge: chunking.merge, worker: chunking.worker && !!chunker, far: chunking.far };
  },
  // A straight fast flight: blocks a second, height over the ground. flyStop gives its frame times in milliseconds.
  flyStart(speed, up) { Object.assign(flight, { on: true, speed: Number(speed) || 40, up: Number(up) || 12, times: [] }); return true; },
  flyStop() {
    flight.on = false;
    const t = flight.times.slice(1).sort((a, b) => a - b), n = t.length;
    if (!n) return { frames: 0 };
    return { frames: n, mean: t.reduce((a, b) => a + b, 0) / n, p95: t[Math.floor(n * 0.95)], worst: t[n - 1], over33: t.filter(v => v > 33.4).length };
  },
  where() { return { x: player.pos.x, y: player.pos.y, z: player.pos.z, turn: -player.yaw * 180 / Math.PI, look: player.pitch * 180 / Math.PI, seed: world.seed }; },
  save() { const d = world.save(); d.bag = bag.slice(); d.kept = keptKinds(); if (!world.flat) d.name = mapName; return d; },
  load(data, savedBlocks) {
    for (const made of savedBlocks || []) addBlock(made, true);
    if (!data) { drawBars(); return true; }
    world = new World(data.seed, blocks, { flat: !!data.flat }); world.load(data); bag.splice(0, bag.length, ...(data.bag || []));
    if (data.name && !data.flat) mapName = data.name;
    chunksReset(); keepKinds(data.kept);
    for (const [cell, m] of [...bitMeshes]) { scene.remove(m); m.geometry.dispose(); bitMeshes.delete(cell); }
    for (const cell of [...world.bits.keys()]) meshBits(cell);
    Object.assign(player.pos, world.spawn(8, 8)); keepChunks(true); drawMap(); return true;
  },
  paint(made, by) { made.by = by || 'you'; const b = addBlock(made); saved.push(made); tell({ did: 'save block', block: made, by: made.by }); return b.name; },
  blocks() { return blocks.list.filter(b => b.faces && !b.hidden).map(b => ({ name: b.name, label: b.label, folder: b.folder })); },
  // A build for Neoni's house: every built block with what it is for, the level markers' heights, and the area it covers.
  house(by) {
    const cells = [], levels = new Set();
    let minX = Infinity, minZ = Infinity, maxX = -Infinity, maxZ = -Infinity;
    for (const cell of world.built) {
      const [x, y, z] = cell.split(',').map(Number), b = blocks.list[world.get(x, y, z)];
      if (b && b.marker) { levels.add(y); continue; }
      cells.push({ x, y, z, block: b && b.id !== AIR ? b.name : 'bits', facing: world.facing.get(cell) || 0, use: b && b.use && b.use !== 'None' ? b.use : null });
      minX = Math.min(minX, x); minZ = Math.min(minZ, z); maxX = Math.max(maxX, x); maxZ = Math.max(maxZ, z);
    }
    const house = { seed: world.seed, cells, levels: [...levels].sort((a, b) => a - b), area: cells.length ? [minX, minZ, maxX, maxZ] : null };
    tell({ did: 'export to neoni', house, by: by || 'you' });
    return house;
  }
};
window.placer = placer;

// Her in the world: a body of the player's size and physics, driven by her calls as a player presses keys. Each call
// waits its turn; a held control (forward, back, left, right, jump, crouch, run, or several joined with +) is held for
// the seconds asked, turn and look move her view by degrees, slot picks from the bar in use, place and use act where
// she looks, and break wears it until taken. She stands as a jointed body of plain blocks, or as her picture.
const HER_HOLD = { forward: 'KeyW', back: 'KeyS', left: 'KeyA', right: 'KeyD', jump: 'Space', crouch: 'Crouch', run: 'ShiftLeft' };
const HER_ONCE = ['turn', 'look', 'slot', 'place', 'use'];
const HER_QUEUE = 64, HER_LONGEST = 10, HER_REACH = 5, HER_TALL = 1.8;
const her = { pos: new THREE.Vector3(), vel: new THREE.Vector3(), yaw: 0, pitch: 0, ground: false, bump: false, held: new Set(), queue: [], doing: null, slot: 0, on: false, look: 'body', phase: 0, stride: 0, goal: null, build: null };
const HER_BUILD_MOST = 512, HER_BUILD_EVERY = 0.3, HER_WALK_LONGEST = 20;
const herBody = makeBody(STOCK_BODY);
herBody.root.visible = false; scene.add(herBody.root);
const herBoard = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ transparent: true, alphaTest: 0.1, side: THREE.DoubleSide }));
herBoard.visible = false; scene.add(herBoard);
function herPictureFrom(img) {
  const tex = new THREE.Texture(img); tex.colorSpace = THREE.SRGBColorSpace; tex.needsUpdate = true;
  if (herBoard.material.map) herBoard.material.map.dispose();
  herBoard.material.map = tex; herBoard.material.needsUpdate = true;
  herBoard.scale.set(HER_TALL * img.width / Math.max(1, img.height), HER_TALL, 1);
}
// Until her own picture comes: a plain standing figure, a head and a body in the menu edge's pink.
function herPlain() {
  const c = document.createElement('canvas'); c.width = 64; c.height = 128;
  const g = c.getContext('2d'); g.fillStyle = '#ff4fa3'; g.strokeStyle = '#2a0f22'; g.lineWidth = 3;
  g.beginPath(); g.arc(32, 20, 14, 0, Math.PI * 2); g.fill(); g.stroke();
  g.beginPath(); g.roundRect(16, 38, 32, 50, 10); g.fill(); g.stroke();
  g.beginPath(); g.roundRect(18, 86, 11, 38, 5); g.roundRect(35, 86, 11, 38, 5); g.fill(); g.stroke();
  herPictureFrom(c);
}
function herEyes() { return new THREE.Vector3(her.pos.x, her.pos.y + 1.6, her.pos.z); }
function herLooks() { return pointAt(HER_REACH, herEyes(), new THREE.Euler(her.pitch, her.yaw, 0, 'YXZ')); }
const herIn = (x, y, z) => x < her.pos.x + 0.3 && x + 1 > her.pos.x - 0.3 && y < her.pos.y + 1.7 && y + 1 > her.pos.y && z < her.pos.z + 0.3 && z + 1 > her.pos.z - 0.3;
// One call done at once: a turn or look, a slot, or a place, break or use where she looks.
function herOnce(d) {
  const held = bars[state.bar][her.slot];
  if (d.act === 'turn') her.yaw -= d.amount * Math.PI / 180;
  else if (d.act === 'look') her.pitch = Math.max(-1.5, Math.min(1.5, her.pitch + d.amount * Math.PI / 180));
  else if (d.act === 'slot') her.slot = ((d.amount | 0) % 9 + 9) % 9;
  else if (d.act === 'use' && held >= ITEM && itemOf(held).name === 'rod') d.done = placer.fish('her');
  else if (d.act === 'place' || d.act === 'use') {
    const hit = herLooks(), at = hit && hit.from;
    d.done = !!at && held >= 0 && held < ITEM && !herIn(...at) && !inPlayer(at[0], at[1], at[2], 1) && placer.place(at[0], at[1], at[2], blocks.list[held].name, 'her');
  }
  tell({ did: 'her', act: d.act, done: d.done !== false, by: 'her' });
}
function herTick(dt) {
  if (!her.on) return;
  if (!her.doing && her.queue.length) {
    const d = her.queue.shift();
    if (HER_ONCE.includes(d.act)) herOnce(d);
    else if (d.act === 'break') her.doing = d;
    else { her.doing = d; for (const one of d.act.split('+')) her.held.add(HER_HOLD[one]); }
  }
  const d = her.doing;
  // Breaking: what she looks at worn with what she holds, until it is taken or her time is up.
  if (d && d.act === 'break') { const hit = herLooks(), got = hit ? wearCell(hit.x, hit.y, hit.z, heldName(bars[state.bar][her.slot]), dt, 'her') : null; if (got === 'taken' || !hit) { d.done = got === 'taken'; d.left = 0; } }
  if (d && (d.left -= dt) < -1e-9) { her.held.clear(); her.doing = null; tell({ did: 'her', act: d.act, done: d.done !== false, by: 'her' }); }
  if (!her.doing && !her.queue.length) herAim(dt);
  stepBody(her, her.held, dt);
  herBoard.position.set(her.pos.x, her.pos.y + HER_TALL / 2, her.pos.z);
  herBoard.rotation.set(0, Math.atan2(camera.position.x - her.pos.x, camera.position.z - her.pos.z), 0);
  herBoard.visible = her.on && her.look === 'picture'; herBody.root.visible = her.on && her.look === 'body';
  herMove(dt);
}
// Her own walks and builds, between her queued controls: toward her goal, jumping a step when blocked; with a build,
// the next block once she is within reach of it, a block every HER_BUILD_EVERY seconds, lowest first.
function herAim(dt) {
  const b = her.build, g = her.goal;
  if (g) {
    const dx = g.x - her.pos.x, dz = g.z - her.pos.z, far = Math.hypot(dx, dz);
    her.held.clear();
    if (far > g.near && (g.left -= dt) > 0) { her.yaw = Math.atan2(-dx, -dz); her.held.add('KeyW'); if (her.bump && her.ground) her.held.add('Space'); return; }
    her.goal = null;
    if (b && far > g.near) b.todo.shift();
    if (!b) tell({ did: 'her', act: 'walk', done: far <= g.near, by: 'her' });
    return;
  }
  if (!b || (b.wait -= dt) > 0) return;
  const c = b.todo[0];
  if (!c) { her.build = null; tell({ did: 'her', act: 'build', name: b.name, placed: b.placed, done: true, by: 'her' }); return; }
  const dx = c.x + 0.5 - her.pos.x, dz = c.z + 0.5 - her.pos.z;
  if (Math.hypot(dx, dz) > HER_REACH - 1) { her.goal = { x: c.x + 0.5, z: c.z + 0.5, near: HER_REACH - 2, left: HER_WALK_LONGEST }; return; }
  her.yaw = Math.atan2(-dx, -dz); b.todo.shift(); b.wait = HER_BUILD_EVERY;
  if (c.put()) b.placed++;
}
// A blueprint's blocks and bits as her build, its lowest corner at x, y, z: each a spot and how to put it there. Only
// empty spots off the floor, not where she or the player stands.
function herBuildOf(bp, x, y, z) {
  const free = (cx, cy, cz) => world.get(cx, cy, cz) === AIR && !world.bits.has(cx + ',' + cy + ',' + cz) && !world.floor(cy) && !herIn(cx, cy, cz) && !inPlayer(cx, cy, cz, 1);
  const todo = [];
  for (const c of bp.cells || []) {
    const at = { x: x + c[0], y: y + c[1], z: z + c[2] }, name = c[3], f = c[4] || 0;
    at.put = () => free(at.x, at.y, at.z) && placer.place(at.x, at.y, at.z, name, 'her') && (!f || placer.turn(at.x, at.y, at.z, f, 'her') || true);
    todo.push(at);
  }
  for (const c of bp.bits || []) {
    const at = { x: x + c[0], y: y + c[1], z: z + c[2] }, f = c[3] || 0, grid = Uint32Array.from(c[4] || []);
    at.put = () => free(at.x, at.y, at.z) && placer.fill(at.x, at.y, at.z, grid, 'her') && (!f || placer.turn(at.x, at.y, at.z, f, 'her') || true);
    todo.push(at);
  }
  todo.sort((a, b) => a.y - b.y || a.x - b.x || a.z - b.z);
  return todo.slice(0, HER_BUILD_MOST);
}
// Her body's pose: the stride follows how fast she goes, the legs bend as she crouches or leaves the ground, the head
// follows her look, and the hips come down so her feet stay where they stand.
function herMove(dt) {
  const speed = Math.hypot(her.vel.x, her.vel.z), want = her.ground ? Math.min(1, speed / 4.3) : 0;
  her.stride += (want - her.stride) * Math.min(1, dt * 8);
  her.phase = (her.phase + dt * speed * 2.6) % (Math.PI * 2);
  if (her.held_pose != null) { her.phase = her.held_pose; her.stride = 1; }
  herBody.pose(bodyPose(her.phase, her.stride, her.held.has('Crouch'), !her.ground && her.held_pose == null, her.pitch * 180 / Math.PI));
  herBody.root.position.set(her.pos.x, her.pos.y - legDrop(herBody), her.pos.z);
  herBody.root.rotation.set(0, her.yaw + Math.PI, 0);
}
Object.assign(placer, {
  // In at x and z, or on dry ground 3 to 8 blocks ahead of the player (straight ahead first, then a little aside).
  herEnter(x, z) {
    let at = null;
    if (Number.isFinite(x) && Number.isFinite(z)) at = world.spawn(x, z);
    else for (let d = 3; d <= 8 && !at; d++) for (const side of [0, 1, -1, 2, -2]) {
      const sx = Math.floor(player.pos.x - Math.sin(player.yaw) * d + Math.cos(player.yaw) * side);
      const sz = Math.floor(player.pos.z - Math.cos(player.yaw) * d - Math.sin(player.yaw) * side);
      const here = world.spawn(sx, sz);
      if (!wet(here.x, here.y + 0.1, here.z)) { at = here; break; }
    }
    if (!at) at = world.spawn(Math.floor(player.pos.x - Math.sin(player.yaw) * 3), Math.floor(player.pos.z - Math.cos(player.yaw) * 3));
    Object.assign(her.pos, at); her.vel.set(0, 0, 0); her.yaw = player.yaw + Math.PI; her.pitch = 0;
    her.queue.length = 0; her.held.clear(); her.doing = null; her.on = true; her.stride = 0;
    if (!herBoard.material.map) herPlain();
    herTick(0); return placer.herWhere();
  },
  herLeave() { her.on = false; her.queue.length = 0; her.held.clear(); her.doing = null; her.goal = null; her.build = null; herBoard.visible = false; herBody.root.visible = false; return true; },
  // A control held for seconds (up to 10), or a turn or look in degrees, a slot 0 to 8, or place, break or use.
  herDo(act, amount) {
    act = String(act || '').toLowerCase().replace(/\s+/g, '');
    const hold = act.split('+').every(one => one in HER_HOLD), wears = act === 'break';
    if (!her.on || !hold && !wears && !HER_ONCE.includes(act) || her.queue.length >= HER_QUEUE) return false;
    const n = Number.isFinite(amount) ? amount : hold ? 0.5 : wears ? HER_LONGEST : 0;
    her.queue.push(hold || wears ? { act, left: Math.max(0.05, Math.min(HER_LONGEST, n)) } : { act, amount: n });
    return her.queue.length;
  },
  herStop() { her.queue.length = 0; her.held.clear(); her.doing = null; her.goal = null; her.build = null; return true; },
  // She walks to x and z in the shown world until within near blocks (2 when not given), up to 20 seconds.
  herWalkTo(x, z, near) {
    if (!her.on || !Number.isFinite(x) || !Number.isFinite(z)) return false;
    her.goal = { x, z, near: Number.isFinite(near) ? Math.max(0.5, near) : 2, left: HER_WALK_LONGEST }; return true;
  },
  // Over to the player, stopping 2 to 3 blocks off.
  herCome() { return placer.herWalkTo(player.pos.x, player.pos.z, 2.5); },
  // A short wander: a dry spot 4 to 8 blocks from where she stands.
  herWander() {
    if (!her.on) return false;
    for (let i = 0; i < 8; i++) {
      const a = Math.random() * Math.PI * 2, d = 4 + Math.random() * 4, here = world.spawn(Math.floor(her.pos.x + Math.cos(a) * d), Math.floor(her.pos.z + Math.sin(a) * d));
      if (!wet(here.x, here.y + 0.1, here.z)) return placer.herWalkTo(here.x + 0.5, here.z + 0.5, 1);
    }
    return false;
  },
  // A saved blueprint built by her in the shown world, block by block, walking to each; at x, y, z as its lowest corner,
  // or on the ground 4 blocks to the player's side when not given. True once it is found and started.
  herBuild(name, x, y, z) {
    if (!her.on || typeof name !== 'string' || !name) return false;
    const start = bp => {
      if (!bp || !her.on) { tell({ did: 'her', act: 'build', name, placed: 0, done: false, by: 'her' }); return; }
      let at = [x, y, z].every(Number.isFinite) ? { x: Math.floor(x), y: Math.floor(y), z: Math.floor(z) } : null;
      if (!at) {
        const side = world.spawn(Math.floor(player.pos.x + Math.cos(player.yaw) * 4), Math.floor(player.pos.z - Math.sin(player.yaw) * 4));
        at = { x: side.x - Math.floor(((bp.size || [1])[0] - 1) / 2), y: side.y, z: side.z };
      }
      her.goal = null; her.build = { name: bp.name || name, todo: herBuildOf(bp, at.x, at.y, at.z), placed: 0, wait: 0 };
    };
    const kept = items.find(it => it.bp && it.label === safeName(name));
    if (kept) start(kept.bp); else readFile('blueprints', safeName(name), start);
    return true;
  },
  // Her practice plot: a fresh blueprint world of her own, never shown, so whoever is looking stays where they are.
  // Its corner on top of the floor comes back; herPlace builds in it and herSave keeps it as a blueprint.
  herPractice(name) {
    practice.world = new World(world.seed, blocks, { flat: true });
    practice.name = safeName(name);
    return { x: 0, y: FLOOR + 1, z: 0 };
  },
  herPlace(x, y, z, name) {
    const w = practice.world, b = blocks.byName[name];
    if (!w || !b || b.bits || ![x, y, z].every(Number.isInteger) || y <= FLOOR || y > FLOOR + PRACTICE_REACH || Math.abs(x) > PRACTICE_REACH || Math.abs(z) > PRACTICE_REACH || w.get(x, y, z) !== AIR) return false;
    w.set(x, y, z, b.id, 'her'); return w.get(x, y, z) === b.id;
  },
  herSave(name, kind, by) {
    if (!practice.world) return null;
    const data = blueprintOf(safeName(name || practice.name), null, by === undefined && kind === 'her' ? null : kind, practice.world);
    if (!data) return null;
    writeFile('blueprints', data.name, data); blueprintItem(data); tell({ did: 'save blueprint', name: data.name, by: 'her' });
    return data.name;
  },
  // A box of the world kept as a blueprint, as the Save button keeps one: in the Blueprints list, its picture the block
  // used most. The saved name comes back, or null for an empty or oversized box.
  blueprintFrom(name, x0, y0, z0, x1, y1, z1, kind, by) {
    const c = [x0, y0, z0, x1, y1, z1].map(Math.floor);
    if (c.some(v => !Number.isFinite(v))) return null;
    const lo = [Math.min(c[0], c[3]), Math.min(c[1], c[4]), Math.min(c[2], c[5])], hi = [Math.max(c[0], c[3]), Math.max(c[1], c[4]), Math.max(c[2], c[5])];
    if ((hi[0] - lo[0] + 1) * (hi[1] - lo[1] + 1) * (hi[2] - lo[2] + 1) > BP_BOX_MOST) return null;
    const data = blueprintOf(safeName(name), [lo, hi], by === undefined && kind === 'her' ? null : kind);
    if (!data) return null;
    writeFile('blueprints', data.name, data); blueprintItem(data); tell({ did: 'save blueprint', name: data.name, by: 'her' });
    return data.name;
  },
  herWhere() {
    return { on: her.on, x: her.pos.x, y: her.pos.y, z: her.pos.z, turn: -her.yaw * 180 / Math.PI, look: her.pitch * 180 / Math.PI,
      ground: her.ground, slot: her.slot, waiting: her.queue.length + (her.doing ? 1 : 0), walking: !!her.goal, building: her.build ? her.build.todo.length + 1 : 0 };
  },
  // Her picture as a data URL (png, jpeg or webp), drawn as she stands; nothing fetched.
  herPicture(url) {
    if (typeof url !== 'string' || !/^data:image\/(png|jpeg|webp);base64,[A-Za-z0-9+\/=]+$/.test(url)) return false;
    const img = new Image(); img.onload = () => herPictureFrom(img); img.src = url; return true;
  },
  // How she stands: 'body' (her jointed blocks) or 'picture' (her picture turned to the camera).
  herLook(kind) {
    if (kind !== 'body' && kind !== 'picture') return false;
    her.look = kind; herTick(0); return true;
  },
  // Her body's colours as they are now, by part.
  herTint() {
    const now = {};
    for (const key of ['skin', 'hair', 'top', 'bottom', 'shoes']) now[key] = herBody.colour(key);
    return now;
  },
  // Her body's colours by part (skin, hair, top, bottom, shoes), each a #rrggbb.
  herColours(colours) {
    if (!colours || typeof colours !== 'object') return false;
    const good = {};
    for (const key of ['skin', 'hair', 'top', 'bottom', 'shoes']) if (typeof colours[key] === 'string' && /^#[0-9a-f]{6}$/i.test(colours[key])) good[key] = colours[key];
    herBody.tint(good); return Object.keys(good).length > 0;
  },
  // Her walk held still at a point in its step (0 to 360 degrees, 90 the widest), for a look at it; null lets it go.
  herStep(at) {
    her.held_pose = Number.isFinite(at) ? at * Math.PI / 180 : null; herTick(0); return her.held_pose != null;
  },
  // Her skeleton drawn over her blocks, or not.
  herWire(on) { return herBody.wire(on); },
});

// Creatures (Medium 9): bodies of any list (spider, chicken, fox, ferret) walking the world on their own loops. Before
// each step a creature reads the way ahead: water deeper than its legs, a wall or a drop read as deep, and it walks round.
const creatureList = new Map();
let creatureNext = 1;
function depthAt(x, z, y) {
  const cx = Math.floor(x), cz = Math.floor(z), cy = Math.round(y), water = blocks.byName.water.id;
  const open = b => b === AIR || !!(blocks.list[b].plant || blocks.list[b].marker);
  let n = 0;
  for (let k = cy; world.get(cx, k, cz) === water && n < 16; k++) n++;
  for (let k = cy - 1; world.get(cx, k, cz) === water && n < 16; k--) n++;
  if (n) return n - 0.12;
  return !open(world.get(cx, cy, cz)) || open(world.get(cx, cy - 1, cz)) ? Infinity : 0;
}
function creatureTick(dt) {
  for (const c of creatureList.values()) {
    if (!c.held) { if (c.brain) c.brain.tick(dt); c.walker.step(dt, depthAt); c.anim.step(dt); }
    if (c.anim.busy()) c.anim.apply();
    if (c.twin) twinOf(c);
  }
}
// A creature's clips: the ones made in the animation maker for its kind over the stock ones of the same name.
const clipLib = new Map();
function clipsOf(kind) {
  if (!clipLib.has(kind)) {
    clipLib.set(kind, (STOCK_CLIPS[kind] || []).slice());
    readFile('animations', kind, data => { if (data && Array.isArray(data.clips)) clipLib.set(kind, (STOCK_CLIPS[kind] || []).filter(c => !data.clips.some(m => m.name === c.name)).concat(data.clips)); });
  }
  return clipLib.get(kind);
}
function makeFigure(kind) { return kind === 'body' ? makeStill(makeBody(STOCK_BODY), 'body') : makeCreature(kind); }
// The wire beside the blocks: a second body a little to the side, its blocks hidden, posed as the first each frame.
function twinOf(c) {
  const from = c.walker.body, to = c.twin, side = 1.5 * Math.max(...c.walker.legs.map(l => Math.abs(l.rest.x))) * c.walker.scale + 0.6;
  for (const [name, j] of from.joints) { const t = to.joints.get(name); t.pivot.quaternion.copy(j.pivot.quaternion); t.pivot.position.copy(j.pivot.position); }
  to.base.position.copy(from.base.position); to.root.quaternion.copy(from.root.quaternion); to.root.scale.copy(from.root.scale);
  to.root.position.copy(from.root.position).add(new THREE.Vector3(Math.cos(c.walker.heading) * side, 0, -Math.sin(c.walker.heading) * side));
}
Object.assign(placer, {
  // A creature set down at x and z (or on dry ground ahead of the player), facing heading degrees; held, it only
  // walks when stepped. Its id comes back, or null for a kind there is none of or a spot deeper than its legs.
  creature(kind, x, z, heading, held) {
    if (!CREATURES[kind] && kind !== 'body') return null;
    let at = null;
    if (Number.isFinite(x) && Number.isFinite(z)) at = world.spawn(Math.floor(x), Math.floor(z));
    else for (let d = 3; d <= 8 && !at; d++) {
      const sx = Math.floor(player.pos.x - Math.sin(player.yaw) * d), sz = Math.floor(player.pos.z - Math.cos(player.yaw) * d), s = world.spawn(sx, sz);
      if (depthAt(s.x, s.z, s.y) === 0) at = s;
    }
    const walker = makeFigure(kind);
    if (!at || depthAt(at.x, at.z, at.y) > Math.max(walker.wade, 0.05)) return null;
    walker.place(at.x, at.y, at.z, (Number(heading) || 0) * Math.PI / 180);
    scene.add(walker.body.root);
    const id = creatureNext++;
    creatureList.set(id, { walker, held: !!held, twin: null, anim: makeAnimator(walker.body), brain: null, name: '', graphName: '' });
    brainFor(id);
    return id;
  },
  creatures() { return [...creatureList].map(([id, c]) => ({ id, kind: c.walker.kind, x: c.walker.x, z: c.walker.z, heading: c.walker.heading * 180 / Math.PI, moving: c.walker.moving })); },
  // Stepped by seconds; free, it walks straight on without reading the way ahead.
  creatureStep(id, seconds, free) {
    const c = creatureList.get(id); if (!c || !(seconds >= 0)) return false;
    for (let t = 0; t < seconds - 1e-9; t += 1 / 30) {
      const dt = Math.min(1 / 30, seconds - t);
      c.walker.step(dt, free ? null : depthAt); c.anim.step(dt);
      if (c.anim.busy()) c.anim.apply();
    }
    if (c.twin) twinOf(c);
    return true;
  },
  // Its wire 'over' the blocks, 'beside' them, or 'off'.
  creatureWire(id, how) {
    const c = creatureList.get(id); if (!c || !['over', 'beside', 'off'].includes(how)) return false;
    if (c.twin) { scene.remove(c.twin.root); c.twin = null; }
    c.walker.body.wire(how === 'over');
    if (how === 'beside') { c.twin = makeFigure(c.walker.kind).body; c.twin.wire(true); c.twin.solid(false); scene.add(c.twin.root); twinOf(c); }
    return true;
  },
  creatureGone(id) {
    const c = creatureList.get(id); if (!c) return false;
    capture.drop(id, true);
    scene.remove(c.walker.body.root); if (c.twin) scene.remove(c.twin.root);
    return creatureList.delete(id);
  },
  // A clip by name on a layer (0 the base), swapping what was on it; a higher layer wins on a joint both drive, and
  // the joints in off fall to the layers below. The layer comes back.
  playClip(id, name, layer = 0, opts) {
    const c = creatureList.get(id), clip = c && clipsOf(c.walker.kind).find(x => x.name === name);
    const off = opts && Array.isArray(opts.off) ? opts.off.filter(n => typeof n === 'string') : [];
    return clip ? c.anim.play(clip, Number.isInteger(layer) && layer >= 0 ? layer : 0, { off }) : null;
  },
  stopLayer(id, layer) { const c = creatureList.get(id); return !!c && c.anim.stop(layer); },
  // The head turned toward 'player', another creature's id or [x, y, z] each frame, on a layer (the top unless given),
  // faded in over seconds; null lets it go.
  lookAt(id, target, layer, fade) {
    const c = creatureList.get(id); if (!c) return false;
    if (target == null) return c.anim.look(null);
    const other = creatureList.get(target);
    const at = target === 'player' ? () => camera.position.clone() : other ? () => other.walker.body.parts.get(other.walker.body.rootName).getWorldPosition(new THREE.Vector3())
      : Array.isArray(target) && target.length === 3 && target.every(Number.isFinite) ? () => new THREE.Vector3(...target) : null;
    return at ? c.anim.look(at, { layer, fade: Number.isFinite(fade) ? fade : 0 }) : false;
  },
  // A joint (with below, every joint under it too) Animated, Limp, Held or Hidden: strength 0 (loose) to 1 (stiff) for
  // Limp, fade in seconds, layer its level (the top unless given). The joints set come back.
  setJoint(id, joint, mode, opts) {
    const c = creatureList.get(id), o = opts || {}; if (!c) return [];
    return c.anim.setJoint(joint, mode, { strength: Number.isFinite(o.strength) ? o.strength : undefined, below: !!o.below, fade: Number.isFinite(o.fade) ? o.fade : 0, layer: o.layer });
  },
  // The weight 0 to 1 an override ('limp', 'held' or 'look') fades to on the joints given; how many took it comes back.
  override(id, joints, kind, weight) { const c = creatureList.get(id); return c ? c.anim.override(joints, kind, weight) : 0; },
  clipsOf(kind) { return clipsOf(kind).map(c => ({ name: c.name, kind: c.kind, joints: drives(c), seconds: c.frames / (c.fps || 12) })); },
  // The animation maker opened in the blueprint world on a figure ('body' or a creature kind), or closed.
  animate(on, kind) { return on === false ? maker.close() : maker.open(kind); },
});
// The world's step: graphs, walkers and their clips step at a set rate in id order, the same every run, and drawing
// slides each near body between its last two steps. Near ones (and the watched or captured) step every time; loaded far
// ones take turns in id order with the time since their last turn; unloaded ones freeze.
const SIM_HZ = 30, SIM_DT = 1 / SIM_HZ, SIM_CATCH_UP = 4, NEAR_BLOCKS = 24, FAR_TURNS = 12, TURN_PART = 0.25, TURN_PARTS = 8;
const sim = { time: 0, acc: 0, steps: 0, cursor: 0, lod: true, cost: { steps: 0, ms: 0, worst: 0 }, seen: { near: 0, turns: 0, asleep: 0, frozen: 0, woken: 0, ms: 0, order: [] } };
// Standing with nothing to do: its graph waiting on a timer or an event, its clips still. It leaves the list until that
// is due (in whole steps) or an event, a call or a sense wakes it; asleep it costs a comparison a step.
function sleepsTill(c) {
  if (!c.walker.settled || c.anim.busy() || c.said && c.said.until > performance.now()) return 0;
  const idle = c.brain ? c.brain.idleFor() : Infinity;
  return idle > 0 ? sim.steps + (idle === Infinity ? Infinity : Math.max(1, Math.floor(idle / SIM_DT + 1e-9))) : 0;
}
function wakeCreature(id) { const c = creatureList.get(id); if (c) c.wake = true; }
const tracked = (id, c) => (c.brain && c.brain.captured) || (blueprinting.on && blueprinting.st.watch === id);
// One creature's turn of dt seconds: its graph with the whole time, its walker and clips in parts of at most a quarter
// second, a set number at most, so a long turn neither jumps walls nor costs without end.
function creatureTurn(c, dt) {
  if (c.brain) c.brain.tick(dt);
  for (let left = dt, k = 0; left > 1e-9 && k < TURN_PARTS; k++) { const d = Math.min(left, TURN_PART); c.walker.step(d, depthAt); c.anim.step(d); left -= d; }
  if (c.anim.busy()) c.anim.apply();
  if (c.twin) twinOf(c);
  c.last = sim.time; c.lastStep = sim.steps; c.wake = false;
}
function simStep() {
  // Counted in whole steps, so a turn's time is the same however long the world has run.
  sim.steps++; sim.time = sim.steps * SIM_DT;
  const from = performance.now(), px = player.pos.x, pz = player.pos.z, pcx = Math.floor(px / CHUNK), pcz = Math.floor(pz / CHUNK);
  const seen = { near: 0, turns: 0, asleep: 0, frozen: 0, woken: 0, ms: 0, order: [] }, far = [];
  for (const [id, c] of creatureList) {
    if (c.held) continue;
    if (c.lastStep == null) { c.lastStep = sim.steps - 1; c.last = sim.time - SIM_DT; }
    if (c.sleepTill > sim.steps && !c.wake) { seen.asleep++; continue; }
    const x = c.walker.x, z = c.walker.z, near = !sim.lod || Math.hypot(x - px, z - pz) <= NEAR_BLOCKS || tracked(id, c);
    const loaded = near || Math.max(Math.abs(Math.floor(x / CHUNK) - pcx), Math.abs(Math.floor(z / CHUNK) - pcz)) <= VIEW;
    if (!loaded && !c.wake) { c.last = sim.time; c.lastStep = sim.steps; seen.frozen++; continue; }
    if (near || c.wake) {
      if (c.wake && !near) seen.woken++;
      c.from = [x, c.walker.y || 0, z, c.walker.heading];
      creatureTurn(c, (sim.steps - c.lastStep) * SIM_DT); seen.near++;
      c.sleepTill = sim.lod ? sleepsTill(c) : 0;
    } else far.push([id, c]);
  }
  // Far ones by id from where the last step left off, a set number a step.
  if (far.length) {
    const start = sim.cursor % far.length, n = Math.min(FAR_TURNS, far.length);
    for (let k = 0; k < n; k++) { const [id, c] = far[(start + k) % far.length]; c.from = null; creatureTurn(c, (sim.steps - c.lastStep) * SIM_DT); c.sleepTill = sleepsTill(c); seen.turns++; seen.order.push(id); }
    sim.cursor = start + n;
  }
  seen.ms = performance.now() - from;
  sim.seen = seen; sim.cost.steps++; sim.cost.ms += seen.ms; sim.cost.worst = Math.max(sim.cost.worst, seen.ms);
}
// A frame: the steps owed since the last, a few at most, then each near body slid between its last two steps.
function simFrame(dt) {
  sim.acc += dt;
  let n = 0;
  while (sim.acc >= SIM_DT && n < SIM_CATCH_UP) { simStep(); sim.acc -= SIM_DT; n++; }
  if (n === SIM_CATCH_UP) sim.acc = Math.min(sim.acc, SIM_DT);
  const a = sim.acc / SIM_DT;
  for (const c of creatureList.values()) {
    if (!c.from) continue;
    const root = c.walker.body.root;
    // Asleep or taking turns now: put where its walker is and left there.
    if (c.held || c.last !== sim.time) { root.position.set(c.walker.x, c.walker.y || 0, c.walker.z); root.rotation.y = c.walker.heading; c.from = null; continue; }
    const f = c.from, dh = Math.atan2(Math.sin(c.walker.heading - f[3]), Math.cos(c.walker.heading - f[3]));
    root.position.set(f[0] + (c.walker.x - f[0]) * a, f[1] + ((c.walker.y || 0) - f[1]) * a, f[2] + (c.walker.z - f[2]) * a);
    root.rotation.y = f[3] + dh * a;
  }
}
for (const k of ['playClip', 'stopLayer', 'lookAt', 'setJoint', 'override', 'creatureWire']) {
  const call = placer[k];
  placer[k] = (id, ...rest) => { wakeCreature(id); return call(id, ...rest); };
}
Object.assign(placer, {
  // The world's step as it stands: steps so far, what the last one did (near, far turns, asleep, frozen, woken, its ms),
  // its mean and worst ms since last set; with lod false every creature steps every time (for measuring the two ways).
  sim(set) {
    if (set && typeof set === 'object' && 'lod' in set) { sim.lod = !!set.lod; sim.cost = { steps: 0, ms: 0, worst: 0 }; for (const c of creatureList.values()) c.sleepTill = 0; }
    return Object.assign({ steps: sim.steps, time: sim.time, lod: sim.lod, stepMean: sim.cost.steps ? sim.cost.ms / sim.cost.steps : 0, stepWorst: sim.cost.worst }, sim.seen);
  },
});
// Creatures spread round the player for checks and measures, the same spots each time: a quarter near, half far and
// loaded, a quarter past what is loaded; each runs the graph named, or none.
function herd(n, graph) {
  const kinds = ['chicken', 'fox', 'ferret', 'spider'], ids = [];
  for (let i = 0; i < n; i++) {
    const band = i % 4, a = i * 2.399963, r = band === 0 ? 6 + (i % 7) * 2 : band === 3 ? 90 + (i % 5) * 10 : 28 + (i % 6);
    for (let k = 0; k < 6; k++) {
      const id = placer.creature(kinds[i % 4], player.pos.x + Math.cos(a) * (r + k), player.pos.z + Math.sin(a) * (r + k), (i * 37) % 360);
      if (id == null) continue;
      const c = creatureList.get(id); c.graphName = graph || ''; brainFor(id); if (!graph) c.brain = null;
      ids.push(id); break;
    }
  }
  return ids;
}
Object.assign(placer, {
  herd(n, graph) { return herd(Math.max(0, Math.min(400, Number(n) || 0)), typeof graph === 'string' ? graph : ''); },
  herdGone(ids) { let n = 0; for (const id of ids || []) if (placer.creatureGone(id)) n++; return n; },
});
// The world's step with two hundred creatures: far turns by id with the time since the last, a far one woken by a call
// at once, a sleeping one left alone, the frozen ones untouched, a step's cost held, and two runs the same.
const SIM_GRAPHS = {
  count: { name: 'Sim count', kind: '', vars: [{ name: 'n', type: 'number', value: 0 }], events: [], pages: [{ kind: 'state', name: 'Main', wires: [{ from: [2, ''], to: [3, ''] }, { from: [4, ''], to: [3, 'value'] }, { from: [5, ''], to: [4, 'a'] }],
    nodes: [{ id: 1, type: 'state', x: 0, y: 0, set: { loop: false } }, { id: 2, type: 'timer', x: 0, y: 0, set: { every: 1 } }, { id: 3, type: 'set', x: 0, y: 0, set: { var: 'n' } }, { id: 4, type: 'maths', x: 0, y: 0, set: { op: '+', b: 1 } }, { id: 5, type: 'get', x: 0, y: 0, set: { var: 'n' } }] }] },
  help: { name: 'Sim help', kind: '', vars: [{ name: 'helped', type: 'number', value: 0 }], events: ['help'], pages: [{ kind: 'state', name: 'Main', wires: [{ from: [2, ''], to: [3, ''] }, { from: [4, ''], to: [3, 'value'] }],
    nodes: [{ id: 1, type: 'state', x: 0, y: 0, set: { loop: false } }, { id: 2, type: 'call', x: 0, y: 0, set: { event: 'help', range: 500 } }, { id: 3, type: 'set', x: 0, y: 0, set: { var: 'helped' } }, { id: 4, type: 'numval', x: 0, y: 0, set: { value: 1 } }] }] },
  nap: { name: 'Sim nap', kind: '', vars: [], events: [], pages: [{ kind: 'state', name: 'Main', wires: [{ from: [2, ''], to: [3, ''] }, { from: [3, ''], to: [4, ''] }],
    nodes: [{ id: 1, type: 'state', x: 0, y: 0, set: { loop: false } }, { id: 2, type: 'start', x: 0, y: 0, set: {} }, { id: 3, type: 'halt', x: 0, y: 0, set: {} }, { id: 4, type: 'wait', x: 0, y: 0, set: { for: 30 } }] }] },
};
function simChecks() {
  const wrong = [], lodWas = sim.lod;
  for (const g of Object.values(SIM_GRAPHS)) graphLib.set(g.name, JSON.parse(JSON.stringify(g)));
  const away = c => Math.hypot(c.walker.x - player.pos.x, c.walker.z - player.pos.z);
  const once = () => {
    sim.lod = true; sim.cursor = 0;
    const ids = herd(200, 'Sim count'), list = ids.map(id => [id, creatureList.get(id)]);
    const nearOnes = list.filter(([, c]) => away(c) <= NEAR_BLOCKS), far = list.filter(([, c]) => away(c) > NEAR_BLOCKS && away(c) <= 40);
    const frozen = list.filter(([, c]) => away(c) > 85), helper = far[0], napper = nearOnes[0];
    helper[1].graphName = 'Sim help'; brainFor(helper[0]); napper[1].graphName = 'Sim nap'; brainFor(napper[0]);
    let turnsMost = 0, wraps = 0, turns = 0, lastId = -1;
    const took = [];
    for (let k = 0; k < 300; k++) {
      simStep(); took.push(sim.seen.ms); turnsMost = Math.max(turnsMost, sim.seen.turns);
      for (const id of sim.seen.order) { if (id <= lastId) wraps++; lastId = id; turns++; }
    }
    // Ten seconds stepped: what each counted, the ones that stayed on their side only.
    const counted = (side, keep) => side.filter(([id, c]) => id !== helper[0] && id !== napper[0] && keep(away(c))).map(([, c]) => c.brain.vars.get('n'));
    const nearN = counted(nearOnes, d => d <= NEAR_BLOCKS), farN = counted(far, d => d > NEAR_BLOCKS && d <= 46), frozenN = counted(frozen, d => d > 60);
    // Woken at once: called just after its turn, it steps again on the next step, its call answered.
    for (let k = 0; k < 40 && helper[1].last !== sim.time; k++) simStep();
    nearOnes[1][1].brain.callOut('help', 'all in range', 500);
    simStep();
    const woken = helper[1].brain.vars.get('helped') === 1 && helper[1].last === sim.time;
    // Asleep: standing, its graph waiting out its wait; steps go by and its clock doesn't move.
    const napTime = napper[1].brain.time;
    for (let k = 0; k < 30; k++) simStep();
    const slept = napper[1].sleepTill > sim.steps && napper[1].brain.time === napTime;
    const at = list.map(([, c]) => [c.walker.x.toFixed(6), c.walker.z.toFixed(6), c.walker.heading.toFixed(6), c.brain.vars.get('n')].join(' ')).join(';');
    for (const id of ids) placer.creatureGone(id);
    // Held at the slowest but one in a hundred: one pause for the page's memory isn't the step's own cost.
    took.sort((p, q) => p - q);
    const worst = took[took.length - 1], most = took[Math.floor(took.length * 0.99)];
    return { count: ids.length, farCount: far.length, turnsMost, worst, most, wraps, turns, woken, slept, nearN, farN, frozenN, at };
  };
  const a = once(), b = once();
  sim.lod = lodWas;
  for (const g of Object.values(SIM_GRAPHS)) graphLib.delete(g.name);
  const kinds = list => [...new Set(list)].sort().join('/');
  if (a.count < 190) wrong.push('only ' + a.count + ' creatures set down');
  if (a.turnsMost > FAR_TURNS) wrong.push('far turns ' + a.turnsMost + ' in a step, past ' + FAR_TURNS);
  // In id order: the turns wrap back to the lowest once a round of the far ones, give or take the ones that crossed.
  if (a.wraps > a.turns / (a.farCount * 0.8) + 2) wrong.push('far turns not in id order: ' + a.wraps + ' wraps in ' + a.turns + ' turns of ' + a.farCount);
  if (!a.nearN.length || a.nearN.some(v => v < 9 || v > 10)) wrong.push('near ones counted ' + kinds(a.nearN) + ' in ten seconds');
  if (!a.farN.length || a.farN.some(v => v < 8 || v > 10)) wrong.push('far ones counted ' + kinds(a.farN) + ' in ten seconds');
  if (!a.frozenN.length || a.frozenN.some(v => v !== 0)) wrong.push('unloaded ones stepped: ' + kinds(a.frozenN));
  if (!a.woken) wrong.push('a far one called was not woken at once');
  if (!a.slept) wrong.push('a standing one waiting out its wait was still stepped');
  if (a.at !== b.at) wrong.push('two runs differ');
  if (a.most > 16) wrong.push('one step in a hundred of two hundred creatures took ' + a.most.toFixed(1) + ' ms or more, the worst ' + a.worst.toFixed(1));
  return wrong;
}

// The animation maker (chapter 60): its figure set down held in front of the player in the blueprint world, the game's
// bars and marks hidden while it is open; its clips saved per figure kind in animations\.
const maker = makeMaker({
  scene, camera, canvas, toast, readFile, writeFile: (kind, name, data) => { writeFile(kind, name, data); clipLib.delete(name); },
  enter(then) { if (bpWorld.on) then(); else enterBlueprint('Animation', then); },
  figure(kind) {
    const d = 3, x = player.pos.x - Math.sin(player.yaw) * d, z = player.pos.z - Math.cos(player.yaw) * d;
    const walker = makeFigure(kind);
    walker.place(x, Math.floor(player.pos.y), z, player.yaw);
    scene.add(walker.body.root);
    return { walker, body: walker.body, anim: makeAnimator(walker.body), gone() { scene.remove(walker.body.root); } };
  },
  show(on) {
    for (const id of ['bars', 'map', 'cross', 'her']) { const e = document.getElementById(id); if (e) e.style.visibility = on ? '' : 'hidden'; }
    if (on) backToGame(); else document.getElementById('paused').hidden = true;
  },
});
{
  const b = document.createElement('button'); b.textContent = 'Animate'; b.id = 'bpAnimate';
  b.onclick = () => maker.open(); document.getElementById('bpbar').insertBefore(b, document.getElementById('bpLeave'));
  document.getElementById('bpLeave').addEventListener('click', () => maker.close());
  window.placerMaker = maker;
  document.addEventListener('pointerlockchange', () => { if (maker.on && document.pointerLockElement) document.exitPointerLock(); });
}

// Blueprinting (chapter 60): graphs saved by name in graphs\, each run on the creatures of the kind it is set to (or
// on one creature given it by name), a brain per creature; the window opens with B or the blueprint bar's button.
const graphLib = new Map(), graphAsked = new Set();
function graphsListed() {
  for (const f of files.graphs) if (!graphLib.has(f.name) && !graphAsked.has(f.name)) {
    graphAsked.add(f.name);
    readFile('graphs', f.name, data => { graphAsked.delete(f.name); if (data && data.pages && !graphLib.has(f.name)) attachGraph(data); });
  }
}
function attachGraph(g) {
  graphLib.set(g.name, g);
  for (const id of creatureList.keys()) brainFor(id);
}
// The graph a creature runs: the one named for it, else the one set to its kind; a new brain only when that changes.
function brainFor(id) {
  const c = creatureList.get(id); if (!c) return null;
  const g = (c.graphName && graphLib.get(c.graphName)) || [...graphLib.values()].find(g => g.kind && g.kind === c.walker.kind) || null;
  if (!g) { c.brain = null; return null; }
  if (!c.brain || c.brain.graph !== g) { c.brain = makeBrain(g, graphHost, id); c.brain.captured = capture.picks().includes(id); c.brain.woke = () => { c.wake = true; }; c.sleepTill = 0; }
  return c.brain;
}
const posOf = who => {
  if (who === 'player') return [player.pos.x, player.pos.y, player.pos.z];
  const c = creatureList.get(who); return c ? [c.walker.x, c.walker.y || 0, c.walker.z] : null;
};
// Cells that stop sight: anything but air, water, plants, markers and glass.
const blocksSight = (x, y, z) => { const b = world.get(x, y, z), d = blocks.list[b]; return b !== AIR && !!d && !d.liquid && !d.plant && !d.marker && d.name !== 'glass'; };
function clearLine(a, b) {
  const d = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]), n = Math.ceil(d * 4);
  for (let i = 1; i < n; i++) { const t = i / n; if (blocksSight(Math.floor(a[0] + (b[0] - a[0]) * t), Math.floor(a[1] + (b[1] - a[1]) * t), Math.floor(a[2] + (b[2] - a[2]) * t))) return false; }
  return true;
}
const lightList = [];
function noiseAt(at, loudness, by) { for (const c of creatureList.values()) if (c.brain) c.brain.event('noise', { spot: at, loudness, by }); }
const jointsOfKind = new Map();
const graphHost = {
  pos: posOf,
  go(id, to, speed) { const c = creatureList.get(id); if (!c || !to || !c.walker.go) return; c.walker.go(Math.atan2(to[0] - c.walker.x, to[2] - c.walker.z), speed); },
  halt(id) { const c = creatureList.get(id); if (c && c.walker.halt) c.walker.halt(); },
  face(id, to, deg) { const c = creatureList.get(id); if (!c || !c.walker.face) return; c.walker.face(to ? Math.atan2(to[0] - c.walker.x, to[2] - c.walker.z) : c.walker.heading + (deg || 0) * Math.PI / 180); },
  say(id, text, secs) { const c = creatureList.get(id); if (!c) return; c.said = { text, until: performance.now() + secs * 1000 }; tell({ did: 'say', by: nameOf(id), text }); },
  place(p, block, id) { return placer.place(Math.floor(p[0]), Math.floor(p[1]), Math.floor(p[2]), block, 'creature') && (noiseAt(p, 0.8, id), true); },
  clear(p, id) { return placer.clear(Math.floor(p[0]), Math.floor(p[1]), Math.floor(p[2]), 'creature') && (noiseAt(p, 0.8, id), true); },
  noise: noiseAt,
  creatures: () => [...creatureList].map(([id, c]) => ({ id, kind: c.walker.kind, at: posOf(id) })),
  kindOf: id => (creatureList.get(id) || { walker: {} }).walker.kind,
  brainOf: id => (creatureList.get(id) || {}).brain || null,
  inWater(id) { const p = posOf(id); return !!p && wet(p[0], p[1] + 0.3, p[2]); },
  // In view: inside the creature's view cone (degrees across) and range, and, if asked, nothing solid between.
  sees(id, at, view, range, needSight) {
    const c = creatureList.get(id), me = posOf(id); if (!c || !me || !at) return false;
    const dx = at[0] - me[0], dz = at[2] - me[2], d = Math.hypot(dx, dz); if (d > range) return false;
    const off = Math.abs(Math.atan2(Math.sin(Math.atan2(dx, dz) - c.walker.heading), Math.cos(Math.atan2(dx, dz) - c.walker.heading))) * 180 / Math.PI;
    if (d > 0.5 && off > view / 2) return false;
    return !needSight || clearLine([me[0], me[1] + 0.6, me[2]], [at[0], at[1] + 0.8, at[2]]);
  },
  lights: () => lightList.slice(),
  play(id, clip, layer, off) { placer.playClip(id, clip, layer, { off }); },
  stopLayer(id, layer) { placer.stopLayer(id, layer); },
  lookAt(id, target, layer, fade, weight) { if (target == null) { const c = creatureList.get(id); if (c) { if (fade > 0) c.anim.override([], 'look', 0); else c.anim.look(null); } return; } placer.lookAt(id, target, layer, fade); if (weight != null) placer.override(id, ['neck'], 'look', weight); },
  setJoint(id, joint, mode, opts) { return placer.setJoint(id, joint, mode, opts); },
  override(id, joint, all, kind, w) { const c = creatureList.get(id); if (!c) return; placer.override(id, kind === 'look' ? ['neck'] : all ? below(c.walker.body, joint) : [joint], kind, w); },
  limbJoints(id, limbs) { const c = creatureList.get(id); if (!c) return []; return [...c.walker.body.joints.keys()].filter(n => limbs.some(l => limbPattern[l] && limbPattern[l].test(n))); },
};
// Names on the capture and its log: kind_number, or kind_Name for a named creature.
function nameOf(id) {
  if (id === 'player') return 'player';
  const c = creatureList.get(id); if (!c) return 'gone_' + id;
  return c.walker.kind + '_' + (c.name || String((id * 104729 + 10101) % 1000000).padStart(6, '0'));
}
// The capture: at most ten creatures picked (by the player or her); an eleventh lets go of the oldest with a warning.
// Picked creatures glow and their boxes with capture on keep the last five minutes of what came in.
const capture = (() => {
  const picks = [], MAX = 10, glowMat = new THREE.MeshBasicMaterial({ color: 0xffe27a, transparent: true, opacity: 0.75, side: THREE.BackSide, depthWrite: false });
  let warning = '';
  const glow = (id, on) => {
    const c = creatureList.get(id); if (!c) return;
    for (const o of c.glow || []) o.parent && o.parent.remove(o);
    c.glow = on ? c.walker.body.solids.map(m => { const o = new THREE.Mesh(m.geometry, glowMat); o.scale.setScalar(1.2); o.userData.glow = true; m.add(o); return o; }) : null;
  };
  const let_ = id => { const c = creatureList.get(id); if (c && c.brain) { c.brain.captured = false; c.brain.logs.clear(); } glow(id, false); };
  return {
    max: MAX, picks: () => picks.slice(), warning: () => warning,
    pick(id) {
      const c = creatureList.get(id); if (!c || picks.includes(id)) return false;
      picks.push(id); if (c.brain || brainFor(id)) c.brain.captured = true; glow(id, true); warning = '';
      if (picks.length > MAX) { const old = picks.shift(); warning = nameOf(old) + ' removed from tracking'; let_(old); }
      return true;
    },
    drop(id, quiet) { const i = picks.indexOf(id); if (i < 0) return false; picks.splice(i, 1); let_(id); if (!quiet) warning = ''; return true; },
    clear() { for (const id of picks) { const c = creatureList.get(id); if (c && c.brain) c.brain.logs.clear(); } return true; },
    dropAll() { for (const id of picks.splice(0)) let_(id); warning = ''; return true; },
    glowing: id => !!(creatureList.get(id) || {}).glow,
  };
})();
// What creatures say: a bubble over each for its time.
const saysEl = document.getElementById('says');
function saysTick() {
  let h = '';
  for (const [id, c] of creatureList) {
    if (!c.said || performance.now() > c.said.until) { c.said = null; continue; }
    const at = projectOf(id, 0.9); if (at) h += '<div style="left:' + at[0] + 'px;top:' + at[1] + 'px">' + c.said.text.replace(/[&<>]/g, '') + '</div>';
  }
  if (saysEl.innerHTML !== h) saysEl.innerHTML = h;
}
function projectOf(id, up = 1.4) {
  const p = posOf(id); if (!p) return null;
  const v = new THREE.Vector3(p[0], p[1] + up, p[2]).project(camera);
  return v.z > 1 || Math.abs(v.x) > 1.2 || Math.abs(v.y) > 1.2 ? null : [(v.x + 1) / 2 * innerWidth, (1 - v.y) / 2 * innerHeight];
}
const blueprinting = makeBlueprinting({
  readFile, writeFile, attach: attachGraph,
  graphNames: () => [...new Set(files.graphs.map(f => f.name).concat([...graphLib.keys()]))],
  creatures: () => [...creatureList].map(([id, c]) => ({ id, kind: c.walker.kind, brain: c.brain })),
  clips: kind => clipsOf(kind).map(c => c.name),
  joints(kind) { if (!jointsOfKind.has(kind)) jointsOfKind.set(kind, [...makeFigure(kind).body.joints.keys()]); return jointsOfKind.get(kind); },
  blocks: () => blocks.list.filter(b => b && b.name && b.name !== 'air' && !b.item).map(b => b.name),
  capture, nameOf, project: id => projectOf(id),
  show(on) {
    for (const id of ['cross']) { const e = document.getElementById(id); if (e) e.style.visibility = on ? '' : 'hidden'; }
    if (on) backToGame(); else { if (document.pointerLockElement) document.exitPointerLock(); document.getElementById('paused').hidden = true; }
  },
});
{
  const b = document.createElement('button'); b.textContent = 'Blueprinting'; b.id = 'bpGraphs';
  b.onclick = () => blueprinting.open(); document.getElementById('bpbar').insertBefore(b, document.getElementById('bpLeave'));
  window.placerGraphs = blueprinting;
  // The guard graph for the self-test's pictures.
  blueprinting.sample = guardGraph;
  document.addEventListener('pointerlockchange', () => { if (blueprinting.on && document.pointerLockElement) document.exitPointerLock(); });
}
Object.assign(placer, {
  // Graphs by name; one given to a creature by name (or '' for its kind's), a creature named, a light set or put out.
  graphs() { return [...new Set(files.graphs.map(f => f.name).concat([...graphLib.keys()]))]; },
  creatureGraph(id, name) { const c = creatureList.get(id); if (!c) return false; c.graphName = String(name || ''); return !!brainFor(id) || !name; },
  creatureName(id, name) { const c = creatureList.get(id); if (!c) return false; c.name = String(name || '').replace(/[^A-Za-z0-9]/g, '').slice(0, 24); return nameOf(id); },
  // A custom event sent into a creature's graph, as if called; its state, running node and flags read back.
  graphEvent(id, name, value) { const c = creatureList.get(id); if (!c || !c.brain) return false; c.brain.event('custom', { name, by: 'player', value }); return true; },
  graphState(id) { const c = creatureList.get(id); if (!c || !c.brain) return null; const n = c.brain.nowNode(); return { state: c.brain.state, node: n ? NODES[n.type].title : null, flags: c.brain.flags() }; },
  light(x, y, z, on) { const k = [x, y, z].join(), i = lightList.findIndex(l => l.join() === k); if (i >= 0) lightList.splice(i, 1); if (on !== false) lightList.push([x, y, z]); return lightList.length; },
  noise(x, y, z, loudness) { noiseAt([x, y, z], Number.isFinite(loudness) ? loudness : 1, 'player'); return true; },
  // The capture, from her side too: one shared cap of ten.
  capturePick(id) { return capture.pick(id); }, captureDrop(id) { return capture.drop(id); },
  captureClear() { return capture.clear(); }, captureDropAll() { return capture.dropAll(); },
  captureList() { return { picks: capture.picks().map(nameOf), of: capture.max, warning: capture.warning() }; },
  blueprinting(on, name) { if (on === false) { blueprinting.close(); return false; } blueprinting.open(name); return true; },
  // Views of the open blueprint, of a saved one by name, or of one given whole: {count, shadow, name, blueprint};
  // what was written comes back.
  views(opts, by) {
    const o = opts && typeof opts === 'object' ? opts : {}, count = Number(o.count) === 8 ? 8 : 4, shadow = o.shadow === true, g = o.blueprint;
    if (g && Array.isArray(g.size) && Array.isArray(g.cells)) return exportViews({ size: g.size, cells: g.cells, bits: g.bits || [], name: safeName(g.name) }, count, shadow);
    if (o.name && !(bpWorld.on && safeName(o.name) === bpWorld.name)) {
      const name = safeName(o.name);
      readFile('blueprints', name, bp => { if (bp) { bp.name = name; exportViews(bp, count, shadow); } tell({ did: 'views', name, made: !!bp, by: by || 'you' }); });
      return { reading: name };
    }
    const bp = bpWorld.on ? blueprintOf(bpWorld.name) : null;
    return bp ? exportViews(bp, count, shadow) : null;
  },
});

const host = window.chrome && window.chrome.webview;
function tell(msg) {
  if (host) host.postMessage(msg);
  // Blocks placed and broken make a noise the creatures' graphs can hear.
  if ((msg.did === 'place' || msg.did === 'clear') && msg.by !== 'creature') noiseAt([msg.x + 0.5, msg.y + 0.5, msg.z + 0.5], 1, 'player');
}
if (host) host.addEventListener('message', e => {
  const m = e.data || {};
  if (fromHost(m)) return;
  if (typeof placer[m.call] !== 'function') return;
  const result = m.call === 'load' ? placer.load(...(m.args || [])) : placer[m.call](...(m.args || []), 'her');
  // A caller's tag comes back with the answer, so it can match answers to its calls.
  if (m.id) tell({ id: m.id, result, tag: m.tag });
  if (['place', 'clear', 'bit', 'fill', 'area', 'bitArea', 'herDo'].includes(m.call)) {
    const badge = document.getElementById('her'); badge.hidden = false;
    const n = world.changed.filter(c => c.by === 'her').length;
    badge.querySelector('span').textContent = "She's building: " + n + (n === 1 ? ' block placed' : ' blocks placed');
  }
});

// Saves (686 A, _Check/1706): worlds, blueprints and exported blocks as files in the mod's own folder (saves\,
// blueprints\, exports\), so a file copied in from another PC shows in its list. A page on its own (no host) keeps
// them in its own storage instead, as does the self-test.
const files = { worlds: [], blueprints: [], exports: [], graphs: [] };
let seenExports = JSON.parse(localStorage.getItem('placer.seenExports') || '[]');
let mapName = 'My world', testing = false;
const useHost = () => !!host && !testing;
const safeName = s => String(s || '').trim().replace(/[^A-Za-z0-9 _.-]/g, '_').slice(0, 60) || 'Untitled';
const FOLDER_OF = { worlds: 'saves', blueprints: 'blueprints', exports: 'exports', graphs: 'graphs' };
const stored = () => { try { return JSON.parse(localStorage.getItem(testing ? 'placer.testFiles' : 'placer.files')) || {}; } catch (e) { return {}; } };
function store(kind, name, data) {
  const all = stored(); all[kind] = all[kind] || {};
  if (data === null) delete all[kind][name]; else all[kind][name] = { data, saved: Date.now() };
  try { localStorage.setItem(testing ? 'placer.testFiles' : 'placer.files', JSON.stringify(all)); } catch (e) {}
}
function listFiles() {
  if (useHost()) { tell({ did: 'list files' }); return; }
  const all = stored();
  for (const kind of Object.keys(files)) files[kind] = Object.entries(all[kind] || {}).map(([name, f]) => ({ name, saved: f.saved, bytes: JSON.stringify(f.data).length, size: f.data && f.data.size, kind: f.data && f.data.kind, icon: f.data && f.data.icon }));
  if (savesShown()) drawSaves();
  graphsListed();
}
const waitingFor = new Map();
function readFile(kind, name, then) {
  if (!useHost()) { const f = (stored()[kind] || {})[name]; then(f ? f.data : null); return; }
  waitingFor.set(kind + '/' + name, then); tell({ did: 'read file', kind, name });
}
function writeFile(kind, name, data) {
  if (useHost()) tell({ did: 'write file', kind, name, data }); else { store(kind, name, data); listFiles(); }
}
function fromHost(m) {
  if (m.files) { for (const kind of Object.keys(files)) files[kind] = m.files[kind] || []; if (savesShown()) drawSaves(); graphsListed(); return true; }
  if (m.file) { const k = m.file.kind + '/' + m.file.name, then = waitingFor.get(k); waitingFor.delete(k); if (then) then(m.file.data || null); return true; }
  return false;
}

// A map: saved by name, loaded, or a new one made from a fresh seed (the open one saved first).
function saveMap(name) { mapName = safeName(name); writeFile('worlds', mapName, placer.save()); toast('Saved ' + mapName); }
function loadMap(name, then) {
  readFile('worlds', name, data => {
    if (!data) { toast('No map ' + name); return; }
    placer.load(data); mapName = name; savedCount = world.changed.length; if (!testing) tell({ did: 'save world', world: placer.save() });
    if (savesShown()) drawSaves();
    if (then) then();
  });
}
function newMap(name) {
  saveMap(mapName);
  placer.load({ seed: (Math.random() * 4294967295) >>> 0, version: 3, names: [], edits: [], name: safeName(name) });
  saveMap(name); if (!testing) tell({ did: 'save world', world: placer.save() });
}

// Blueprints in hand: items, each its own slot id, placed as one object.
function blueprintItem(data) {
  const icon = (blocks.byName[data.icon] || blocks.byName.planks).icon;
  let i = items.findIndex(it => it.bp && it.label === data.name);
  if (i < 0) { items.push({ name: 'blueprint', label: data.name, folder: 'Blueprints', bp: data, icon }); i = items.length - 1; }
  else Object.assign(items[i], { bp: data, icon });
  heldMeshes.delete(ITEM + i);
  return ITEM + i;
}
// Everything built in the blueprint world, or every block in a box of any world, from its lowest corner: blocks by name,
// cells of bits with their grids, each with its facing; the block used most is its picture. The floor is never taken.
function blueprintOf(name, box, kind, w = world) {
  const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity], kept = [], counts = {};
  const take = p => {
    const cell = p.join(','), b = w.get(p[0], p[1], p[2]), g = w.bits.get(cell);
    if (b === AIR && !g || b === blocks.byName.bp_floor.id) return;
    kept.push([p, b, g, w.facing.get(cell) || 0]);
    for (let i = 0; i < 3; i++) { lo[i] = Math.min(lo[i], p[i]); hi[i] = Math.max(hi[i], p[i]); }
  };
  if (box) { for (let x = box[0][0]; x <= box[1][0]; x++) for (let y = box[0][1]; y <= box[1][1]; y++) for (let z = box[0][2]; z <= box[1][2]; z++) take([x, y, z]); }
  else for (const cell of w.built) take(cell.split(',').map(Number));
  if (!kept.length) return null;
  const cells = [], bits = [];
  for (const [p, b, g, f] of kept) {
    const d = [p[0] - lo[0], p[1] - lo[1], p[2] - lo[2]];
    if (g) bits.push([...d, f, Array.from(g)]);
    else { const n = blocks.list[b].name; cells.push([...d, n, f]); counts[n] = (counts[n] || 0) + 1; }
  }
  const icon = Object.keys(counts).sort((a, b) => counts[b] - counts[a])[0] || 'planks';
  return { name, kind: kind ? safeName(kind) : 'Build', size: [hi[0] - lo[0] + 1, hi[1] - lo[1] + 1, hi[2] - lo[2] + 1], icon, version: 1, cells, bits };
}
// Quarter turns about up: facings 0 to 3 are fronts to +z, +x, -z, -x. A block's facing turned with its blueprint.
const quarterOf = f => { const d = TURNS[f]([0, 0, 1]); return d[1] ? 0 : d[2] > 0 ? 0 : d[0] > 0 ? 1 : d[2] < 0 ? 2 : 3; };
const sameV = (a, b) => a[0] === b[0] && a[1] === b[1] && a[2] === b[2];
const TURNED = [0, 1, 2, 3].map(q => Array.from({ length: WAYS }, (_, f) => {
  const x = TURNS[q](TURNS[f]([1, 0, 0])), y = TURNS[q](TURNS[f]([0, 1, 0]));
  return TURNS.findIndex(t => sameV(t([1, 0, 0]), x) && sameV(t([0, 1, 0]), y));
}));
// Where a blueprint goes: centred on the block pointed at, its bottom on that block's top, turned by R's facing.
function blueprintSpot(bp, hit) {
  const q = quarterOf(state.facing), [w, h, d] = bp.size, W = q % 2 ? d : w, D = q % 2 ? w : d;
  return { q, W, h, D, ox: hit.x - Math.floor((W - 1) / 2), oy: hit.y + 1, oz: hit.z - Math.floor((D - 1) / 2) };
}
function layBlueprint(bp, at, by) {
  const { q, W, D, ox, oy, oz } = at, [w, , d] = bp.size;
  const spot = p => { const r = TURNS[q]([p[0] - (w - 1) / 2, 0, p[2] - (d - 1) / 2]); return [ox + Math.round(r[0] + (W - 1) / 2), oy + p[1], oz + Math.round(r[2] + (D - 1) / 2)]; };
  const blocksAt = bp.cells.map(spot), bitsAt = bp.bits.map(spot);
  return record(blocksAt.concat(bitsAt), () => {
    const chunks = new Set(), cells = [];
    const touch = ([x, y, z]) => { chunks.add([Math.floor(x / CHUNK), Math.floor(y / CHUNK), Math.floor(z / CHUNK)].join(',')); cells.push(x + ',' + y + ',' + z); };
    bp.cells.forEach((c, i) => {
      const [x, y, z] = blocksAt[i], b = blocks.byName[c[3]]; if (!b || world.floor(y)) return;
      world.set(x, y, z, AIR, by); world.set(x, y, z, b.id, by);
      const f = TURNED[q][c[4]]; if (f) world.turn(x, y, z, f, by);
      touch(blocksAt[i]);
    });
    bp.bits.forEach((c, i) => {
      const [x, y, z] = bitsAt[i]; if (world.floor(y)) return;
      const f = TURNED[q][c[3]];
      world.set(x, y, z, AIR, by); world.fill(x, y, z, turnGrid(unturnGrid(Uint32Array.from(c[4]), c[3]), f), by);
      if (f) world.turn(x, y, z, f, by);
      touch(bitsAt[i]);
    });
    if (!cells.length) return false;
    for (const k of chunks) { const [cx, cy, cz] = k.split(',').map(Number); for (const [dx, dy, dz] of [[0, 0, 0], [1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]]) meshChunk(cx + dx, cy + dy, cz + dz); }
    for (const cell of cells) if (world.bits.has(cell)) meshBits(cell);
    drawMap();
    tell({ did: 'place blueprint', name: bp.name, x: ox, y: oy, z: oz, by: by || 'you' });
    return true;
  });
}
// A blueprint as a house for Neoni, as placer.house sends one.
function houseOfBlueprint(bp) {
  const cells = [], levels = new Set();
  for (const [x, y, z, name, f] of bp.cells) { const b = blocks.byName[name]; if (b && b.marker) { levels.add(y); continue; } cells.push({ x, y, z, block: name, facing: f, use: b && b.use && b.use !== 'None' ? b.use : null }); }
  for (const [x, y, z, f] of bp.bits) cells.push({ x, y, z, block: 'bits', facing: f, use: null });
  return { seed: world.seed, cells, levels: [...levels].sort((a, b) => a - b), area: [0, 0, bp.size[0] - 1, bp.size[2] - 1], name: bp.name };
}

// The blueprint world: flat for ever with an unbreakable floor; what is built on it is the blueprint. Leaving saves it
// and goes back to the map as it was left.
const bpWorld = { on: false, name: '', outside: null }, BP_BOX_MOST = 64 * 64 * 64;
const practice = { world: null, name: '' }, PRACTICE_REACH = 32;
function enterBlueprint(name, then) {
  name = safeName(name);
  readFile('blueprints', name, data => {
    if (!bpWorld.on) bpWorld.outside = { world: placer.save(), x: player.pos.x, y: player.pos.y, z: player.pos.z, yaw: player.yaw, pitch: player.pitch };
    bpWorld.on = true; bpWorld.name = name;
    placer.load({ seed: world.seed, version: 3, flat: true, names: [], edits: [] });
    if (data) { layBlueprint(data, { q: 0, W: data.size[0], h: data.size[1], D: data.size[2], ox: -Math.floor(data.size[0] / 2), oy: FLOOR + 1, oz: -Math.floor(data.size[2] / 2) }, 'you'); }
    undos.length = 0; redos.length = 0;
    Object.assign(player.pos, { x: 0.5, y: FLOOR + 1, z: -Math.floor((data ? data.size[2] : 2) / 2) - 9.5 }); player.yaw = Math.PI; player.pitch = -0.3;
    keepChunks(true); move(0);
    document.getElementById('bpbar').hidden = false; document.getElementById('bpName').textContent = name;
    openBlocks(false); if (!params.has('still')) backToGame();
    if (then) then();
  });
}
function saveBlueprint() {
  const data = blueprintOf(bpWorld.name);
  if (!data) { toast('Nothing built'); return null; }
  writeFile('blueprints', bpWorld.name, data); blueprintItem(data); toast('Saved ' + bpWorld.name);
  return data;
}
function leaveBlueprint() {
  if (!bpWorld.on) return;
  if (world.built.size) saveBlueprint();
  const o = bpWorld.outside; bpWorld.on = false;
  placer.load(o.world); Object.assign(player.pos, { x: o.x, y: o.y, z: o.z }); player.yaw = o.yaw; player.pitch = o.pitch;
  undos.length = 0; redos.length = 0; savedCount = world.changed.length;
  keepChunks(true); move(0);
  document.getElementById('bpbar').hidden = true;
}
document.getElementById('bpSave').onclick = () => { saveBlueprint(); backToGame(); };
document.getElementById('bpLeave').onclick = () => { leaveBlueprint(); backToGame(); };

// Views: a blueprint drawn as the map maker sees a house, from above with a little of each front showing,
// once a turn, around it see-through. Its pictures and views.json go beside the blueprint save.
const VIEW_PX = 60, VIEW_PAD = 2, VIEW_PITCH = Math.atan(2);
let viewRenderer = null, shadowTex = null;
// A face's light as the pieces bake it, taken back off so each turn is lit alike by the view's own lights.
function unbake(g) {
  const n = g.getAttribute('normal'), c = g.getAttribute('color');
  for (let i = 0; i < c.count; i++) {
    const d = [Math.round(n.getX(i)), Math.round(n.getY(i)), Math.round(n.getZ(i))];
    const F = FACES.find(F => F.d[0] === d[0] && F.d[1] === d[1] && F.d[2] === d[2]);
    if (F) c.setXYZ(i, c.getX(i) / F.l, c.getY(i) / F.l, c.getZ(i) / F.l);
  }
  return g;
}
// A blueprint's meshes, its lowest corner at the origin, read from its own cells and not from any world.
function blueprintMeshes(bp) {
  const [W, H, D] = bp.size, at = new Map(), turned = new Map(), made = [], key = (x, y, z) => x + ',' + y + ',' + z;
  for (const [x, y, z, n, f] of bp.cells) { const b = blocks.byName[n]; if (!b) continue; at.set(key(x, y, z), b.id); if (f) turned.set(key(x, y, z), f); }
  for (const [x, y, z, f] of bp.bits) if (f) turned.set(key(x, y, z), f);
  const src = { get: (x, y, z) => at.get(key(x, y, z)) || AIR, facing: (x, y, z) => turned.get(key(x, y, z)) || 0, info: blocks.list, tile: tileOf, markers: false };
  for (let cy = 0; cy * CHUNK < H; cy++) for (let cz = 0; cz * CHUNK < D; cz++) for (let cx = 0; cx * CHUNK < W; cx++)
    for (const m of partMeshes(meshCells(src, cx, cy, cz, CHUNK, true))) { unbake(m.geometry); made.push(m); }
  for (const [x, y, z, , grid] of bp.bits) {
    const open = d => { const n = src.get(x + d[0], y + d[1], z + d[2]), nd = blocks.list[n]; return n === AIR || !!(nd.liquid || nd.alpha || nd.plant || nd.cutout || nd.marker); };
    made.push(new THREE.Mesh(unbake(bitGeometry(Uint32Array.from(grid), x, y, z, open)), bitMat));
  }
  return made;
}
// Where a point of the piece falls on the picture, turned by a about up: across, and up the picture.
function viewPoint(x, y, z, a) {
  const tx = x * Math.cos(a) + z * Math.sin(a), tz = -x * Math.sin(a) + z * Math.cos(a);
  return [tx, y * Math.cos(VIEW_PITCH) - tz * Math.sin(VIEW_PITCH)];
}
// The pictures, one a turn, all one size so each turn stands on the same spot: their PNGs and how they lie.
function viewsOf(bp, count = 4, shadow = false) {
  const [W, H, D] = bp.size, turns = Array.from({ length: count }, (_, k) => k * 2 * Math.PI / count), spread = shadow ? 1.25 : 1;
  let x0 = Infinity, x1 = -Infinity, y0 = Infinity, y1 = -Infinity;
  for (const a of turns) for (const sx of [-1, 1]) for (const sz of [-1, 1]) for (const y of [0, H]) {
    const s = y ? 1 : spread, [px, py] = viewPoint(sx * W / 2 * s, y, sz * D / 2 * s, a);
    x0 = Math.min(x0, px); x1 = Math.max(x1, px); y0 = Math.min(y0, py); y1 = Math.max(y1, py);
  }
  const w = Math.ceil((x1 - x0) * VIEW_PX) + 2 * VIEW_PAD, h = Math.ceil((y1 - y0) * VIEW_PX) + 2 * VIEW_PAD;
  const left = x0 - VIEW_PAD / VIEW_PX, top = y1 + VIEW_PAD / VIEW_PX;
  const cam = new THREE.OrthographicCamera(left, left + w / VIEW_PX, top, top - h / VIEW_PX, 1, 600);
  cam.position.set(0, Math.sin(VIEW_PITCH) * 250, Math.cos(VIEW_PITCH) * 250); cam.lookAt(0, 0, 0);
  const sc = new THREE.Scene(), turn = new THREE.Group(), piece = new THREE.Group();
  sc.add(new THREE.HemisphereLight(0xffffff, 0x445533, 1.3));
  const light = new THREE.DirectionalLight(0xfff1dd, 1.4); light.position.set(-0.5, 2, 1); sc.add(light);
  piece.position.set(-W / 2, 0, -D / 2); turn.add(piece); sc.add(turn);
  const meshes = blueprintMeshes(bp);
  for (const m of meshes) piece.add(m);
  if (shadow) {
    if (!shadowTex) {
      const c = document.createElement('canvas'); c.width = c.height = 64;
      const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 4, 32, 32, 32);
      r.addColorStop(0, 'rgba(0,0,0,0.45)'); r.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = r; g.fillRect(0, 0, 64, 64);
      shadowTex = new THREE.CanvasTexture(c);
    }
    const s = new THREE.Mesh(new THREE.PlaneGeometry(W * spread, D * spread), new THREE.MeshBasicMaterial({ map: shadowTex, transparent: true, depthWrite: false }));
    s.rotation.x = -Math.PI / 2; s.position.y = 0.01; s.renderOrder = -1; turn.add(s); meshes.push(s);
  }
  if (!viewRenderer) { viewRenderer = new THREE.WebGLRenderer({ alpha: true, antialias: true, preserveDrawingBuffer: true }); viewRenderer.setPixelRatio(1); }
  viewRenderer.setSize(w, h, false); viewRenderer.setClearColor(0x000000, 0);
  const flat = document.createElement('canvas'); flat.width = w; flat.height = h;
  const g2 = flat.getContext('2d', { willReadFrequently: true }), pictures = [];
  for (const a of turns) {
    turn.rotation.y = a; viewRenderer.render(sc, cam);
    g2.clearRect(0, 0, w, h); g2.drawImage(viewRenderer.domElement, 0, 0);
    const px = g2.getImageData(0, 0, w, h).data, alpha = (x, y) => px[(y * w + x) * 4 + 3];
    let bx0 = w, by0 = h, bx1 = -1, by1 = -1;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) if (alpha(x, y) > 8) { bx0 = Math.min(bx0, x); bx1 = Math.max(bx1, x); by0 = Math.min(by0, y); by1 = Math.max(by1, y); }
    pictures.push({ turn: Math.round(a * 180 / Math.PI), png: flat.toDataURL('image/png'), box: [bx0, by0, bx1, by1], corners: [alpha(0, 0), alpha(w - 1, 0), alpha(0, h - 1), alpha(w - 1, h - 1)] });
  }
  for (const m of meshes) { m.geometry.dispose(); if (m.material.map === shadowTex) m.material.dispose(); }
  return { w, h, anchor: [Math.round(-left * VIEW_PX), Math.round(top * VIEW_PX)], pictures };
}
// The views written beside the blueprint, each named by its turn, and a views file saying how they lie.
function exportViews(bp, count, shadow) {
  const v = viewsOf(bp, count, shadow), files = v.pictures.map((p, k) => bp.name + '_r' + k + '.png');
  const about = { name: bp.name, blocks: bp.size, px: VIEW_PX, pitch: Math.round(VIEW_PITCH * 1800 / Math.PI) / 10, size: [v.w, v.h], anchor: v.anchor, shadow: !!shadow,
    views: v.pictures.map((p, k) => ({ file: files[k], turn: p.turn })) };
  lastViews = { about, pictures: v.pictures };
  if (!testing) {
    const put = (file, data) => {
      if (useHost()) { tell({ did: 'write view', file, data }); return; }
      const a = document.createElement('a'); a.download = file;
      a.href = typeof data === 'string' ? data : 'data:application/json,' + encodeURIComponent(JSON.stringify(data)); a.click();
    };
    v.pictures.forEach((p, k) => put(files[k], p.png));
    put(bp.name + '_views.json', about);
  }
  return about;
}
let lastViews = null;
function viewsHere() {
  const bp = blueprintOf(bpWorld.name);
  if (!bp) { toast('Nothing built'); return null; }
  const about = exportViews(bp, Number(document.getElementById('bpTurns').value) === 8 ? 8 : 4, document.getElementById('bpShadow').checked);
  toast('Views of ' + bp.name + ': ' + about.views.length);
  return about;
}
document.getElementById('bpViews').onclick = () => { viewsHere(); backToGame(); };

// The Saves tab: Worlds, Blueprints and Exports, each a name box, its buttons and its files.
function savesShown() { return !document.getElementById('blocks').hidden && state.tab === 'saves'; }
const when = t => { const d = new Date(t); return d.getDate() + ' ' + d.toLocaleString('en-GB', { month: 'short' }) + ', ' + String(d.getHours()).padStart(2, '0') + ':' + String(d.getMinutes()).padStart(2, '0'); };
const bytesOf = n => n >= 1048576 ? (n / 1048576).toFixed(1) + ' MB' : Math.max(1, Math.round(n / 1024)) + ' KB';
function drawSaves() {
  const kind = state.saveKind || 'worlds', list = files[kind];
  const side = document.getElementById('saveKinds'); side.innerHTML = '';
  for (const [k, label] of [['worlds', 'Worlds'], ['blueprints', 'Blueprints'], ['exports', 'Exports']]) {
    const d = document.createElement('div'); d.className = k === kind ? 'sel' : ''; d.textContent = label;
    if (k === 'exports' && k !== kind && files.exports.some(f => !seenExports.includes(f.name))) d.appendChild(document.createElement('i'));
    d.onclick = () => { state.saveKind = k; state.savePick = null; drawSaves(); };
    side.appendChild(d);
  }
  if (kind === 'exports') { seenExports = files.exports.map(f => f.name); try { localStorage.setItem('placer.seenExports', JSON.stringify(seenExports)); } catch (e) {} }
  const box = document.getElementById('saveName'), row = document.getElementById('saveRow');
  box.value = state.savePick || (kind === 'worlds' ? mapName : kind === 'blueprints' ? 'New blueprint' : '');
  for (const b of [...row.querySelectorAll('button')]) b.remove();
  const button = (label, gold, act) => { const b = document.createElement('button'); b.innerHTML = label; if (gold) b.className = 'gold'; b.onclick = () => act(safeName(box.value)); row.appendChild(b); };
  const has = name => list.some(f => f.name === name);
  if (kind === 'worlds') {
    button('Save map', true, () => saveMap(mapName));
    button('Save as', false, name => saveMap(name));
    button('Load', false, name => { if (has(name)) loadMap(name); });
    button('New world', false, name => newMap(has(name) || name === mapName ? name + ' 2' : name));
  } else if (kind === 'blueprints') {
    button('&#9998; Blueprint world', true, name => enterBlueprint(name));
    button('Place', false, name => { if (has(name)) readFile('blueprints', name, data => { if (data) { setHeld(blueprintItem(data)); drawBars(); openBlocks(false); backToGame(); } }); });
    button('Send to her house', false, name => { if (has(name)) readFile('blueprints', name, data => { if (!data) return; data.kind = 'House'; writeFile('blueprints', name, data); tell({ did: 'export to neoni', house: houseOfBlueprint(data), by: 'you' }); toast('Sent ' + name); }); });
  } else button('Load', true, name => { if (has(name)) readFile('exports', name, made => { if (!made || !made.pixels) return; made.by = 'you'; const i = saved.findIndex(s => s.name === made.name); if (i >= 0) saved[i] = made; else saved.push(made); const b = addBlock(made); setHeld(b.id); drawBars(); tell({ did: 'save block', block: made }); toast('Loaded ' + made.label); }); });
  const out = document.getElementById('saveList'); out.innerHTML = '';
  const head = document.createElement('div'); head.className = 'h';
  head.innerHTML = '<span></span><span>NAME</span>' + (kind === 'blueprints' ? '<span>SIZE</span><span>SAVED</span>' : '<span>SAVED</span><span>SIZE</span>');
  out.appendChild(head);
  for (const f of list.slice().sort((a, b) => b.saved - a.saved)) {
    const r = document.createElement('div'); r.className = 'r' + (f.name === box.value ? ' sel' : '');
    const pic = kind === 'blueprints' ? (blocks.byName[f.icon] || blocks.byName.planks).icon : kind === 'exports' ? (blocks.byName[f.name] || blocks.byName.planks).icon : blocks.byName.grass.icon;
    const tag = kind === 'blueprints' && f.kind && f.kind !== 'Build' ? '<span class="tag">' + f.kind + '</span>' : '';
    const size = kind === 'blueprints' && f.size ? f.size.join(' x ') : bytesOf(f.bytes || 0);
    r.innerHTML = '<span class="ic"></span><span></span>' + (kind === 'blueprints' ? '<span class="s">' + size + '</span><span class="s">' + when(f.saved) + '</span>' : '<span class="s">' + when(f.saved) + '</span><span class="s">' + size + '</span>');
    r.firstChild.style.backgroundImage = 'url(' + pic + ')'; r.children[1].textContent = f.name; r.children[1].insertAdjacentHTML('beforeend', tag);
    r.onclick = () => { state.savePick = f.name; drawSaves(); };
    if (kind === 'blueprints') dragOf(r, put => readFile('blueprints', f.name, data => { if (data) put(blueprintItem(data)); }));
    out.appendChild(r);
  }
  document.getElementById('saveFoot').textContent = 'mods\\block-placer\\' + FOLDER_OF[kind];
}

// Dragging from Tab onto any slot of the three bars (a filled slot takes the new one); a click still fills the slot in
// use. A blueprint row is read from its file as it drops.
let dragging = null;
function dragOf(el, id) {
  el.draggable = true;
  el.ondragstart = e => { dragging = id; e.dataTransfer.setData('text/plain', 'placer'); e.dataTransfer.effectAllowed = 'copy'; };
  el.ondragend = () => { dragging = null; };
}
function dropOn(el, bar, i) {
  el.ondragover = e => { if (dragging === null) return; e.preventDefault(); el.classList.add('drop'); };
  el.ondragleave = () => el.classList.remove('drop');
  el.ondrop = e => {
    e.preventDefault(); el.classList.remove('drop');
    const id = dragging; dragging = null; if (id === null) return;
    const put = v => { bars[bar][i] = v; drawBars(); if (!document.getElementById('blocks').hidden) openBlocks(true); };
    if (typeof id === 'function') id(put); else put(id);
  };
}

function remesh(x, y, z) {
  const cx = Math.floor(x / CHUNK), cy = Math.floor(y / CHUNK), cz = Math.floor(z / CHUNK);
  meshChunk(cx, cy, cz);
  const lx = x - cx * CHUNK, ly = y - cy * CHUNK, lz = z - cz * CHUNK;
  if (lx === 0) meshChunk(cx - 1, cy, cz); if (lx === CHUNK - 1) meshChunk(cx + 1, cy, cz);
  if (ly === 0) meshChunk(cx, cy - 1, cz); if (ly === CHUNK - 1) meshChunk(cx, cy + 1, cz);
  if (lz === 0) meshChunk(cx, cy, cz - 1); if (lz === CHUNK - 1) meshChunk(cx, cy, cz + 1);
  for (const F of FACES) { const k = (x + F.d[0]) + ',' + (y + F.d[1]) + ',' + (z + F.d[2]); if (world.bits.has(k)) meshBits(k); }
  drawMap();
}

// Chunks around her: made and drawn as she walks, only those near; far ground beyond them, coarser further out. Asked
// of the worker nearest first, a few at a time; now is true where pieces must be drawn before going on (a jump to a
// new place, a check): the pieces round her are then made here at once. Without a worker, all are made here.
const ASKS_AT_ONCE = 6;
function keepChunks(now) {
  const [pcx, pcy, pcz] = playerPiece(), still = params.has('still'), wanted = [], off = !chunker || !chunking.worker;
  for (let dx = -VIEW; dx <= VIEW; dx++) for (let dz = -VIEW; dz <= VIEW; dz++) for (let dy = -2; dy <= 2; dy++) {
    const k = (pcx + dx) + ',' + (pcy + dy) + ',' + (pcz + dz);
    if (meshes.has(k)) continue;
    const by = Math.max(Math.abs(dx), Math.abs(dz), Math.abs(dy));
    if (off || still || (now && by <= 1)) meshChunk(pcx + dx, pcy + dy, pcz + dz);
    else if (!chunkAsks.has(k)) wanted.push([dx * dx + dz * dz + dy * dy * 2, k, pcx + dx, pcy + dy, pcz + dz]);
  }
  wanted.sort((p, q) => p[0] - q[0]);
  for (const [, k, cx, cy, cz] of wanted) {
    if (chunkAsks.size >= ASKS_AT_ONCE) break;
    chunkAsks.set(k, ++askNo); chunking.asked++;
    chunker.postMessage({ kind: 'make', k, cx, cy, cz, ask: askNo, merge: chunking.merge });
  }
  // Pieces gone far behind are let go, so walking on and on never fills the memory.
  for (const [k, list] of meshes) {
    const [cx, cy, cz] = k.split(',').map(Number);
    if (Math.abs(cx - pcx) > VIEW + 2 || Math.abs(cz - pcz) > VIEW + 2 || Math.abs(cy - pcy) > 4) { for (const m of list) { scene.remove(m); m.geometry.dispose(); } meshes.delete(k); }
  }
  for (const [k] of chunkAsks) { const [cx, cy, cz] = k.split(',').map(Number); if (!nearPiece(cx, cy, cz, 2)) chunkAsks.delete(k); }
  keepFar(pcx, pcy, pcz);
}
// Far ground by column: a quad every two cells out to half way, every four beyond; a column goes once its near
// pieces are all drawn, and none in the blueprint world.
function keepFar(pcx, pcy, pcz) {
  const stepAt = (dx, dz) => (Math.max(Math.abs(dx), Math.abs(dz)) <= FAR / 2 ? 2 : 4);
  for (const [k, m] of farMeshes) {
    const [cx, cz] = k.split(',').map(Number), dx = cx - pcx, dz = cz - pcz;
    let gone = world.flat || !chunking.far || Math.abs(dx) > FAR + 1 || Math.abs(dz) > FAR + 1 || m.userData.step !== stepAt(dx, dz) && Math.max(Math.abs(dx), Math.abs(dz)) > VIEW;
    if (!gone && Math.abs(dx) <= VIEW && Math.abs(dz) <= VIEW) { gone = true; for (let dy = -2; dy <= 2; dy++) if (!meshes.has(cx + ',' + (pcy + dy) + ',' + cz)) gone = false; }
    if (gone) { scene.remove(m); m.geometry.dispose(); farMeshes.delete(k); }
  }
  if (world.flat || !chunking.far) return;
  const wanted = [];
  for (let dx = -FAR; dx <= FAR; dx++) for (let dz = -FAR; dz <= FAR; dz++) {
    if (Math.abs(dx) <= VIEW && Math.abs(dz) <= VIEW) continue;
    const k = (pcx + dx) + ',' + (pcz + dz);
    if (!farMeshes.has(k) && !farAsks.has(k)) wanted.push([dx * dx + dz * dz, k, pcx + dx, pcz + dz, stepAt(dx, dz)]);
  }
  wanted.sort((p, q) => p[0] - q[0]);
  for (const [, k, cx, cz, step] of wanted) {
    if (!chunker || !chunking.worker) { showFar(k, farMesh(world, cx, cz, CHUNK, step, blocksMessage('blocks').colours, SEA, blocks.byName.water.id, farBuilt()), step); continue; }
    if (farAsks.size >= ASKS_AT_ONCE) break;
    farAsks.set(k, ++askNo);
    chunker.postMessage({ kind: 'far', k, cx, cz, step, ask: askNo });
  }
}


// The minimap: the level she stands on, cut through; what's built hides what's under it, natural ground doesn't.
const mapc = document.getElementById('mapc').getContext('2d');
function drawMap() {
  const px = Math.floor(player.pos.x), pz = Math.floor(player.pos.z), py = Math.floor(player.pos.y), R = 30, s = 122 / (R * 2 + 1);
  for (let dz = -R; dz <= R; dz++) for (let dx = -R; dx <= R; dx++) {
    const x = px + dx, z = pz + dz;
    let col = null, fade = 1;
    for (let y = py + 2; y >= py - 3; y--) {
      const b = world.get(x, y, z);
      if (b === AIR || blocks.list[b].plant || blocks.list[b].marker && !markersOn()) continue;
      const c = blocks.list[b].faces.top.getContext('2d').getImageData(4, 4, 1, 1).data;
      col = 'rgb(' + c[0] + ',' + c[1] + ',' + c[2] + ')'; fade = y > py ? 0.45 : y < py - 1 ? 0.55 : 1; break;
    }
    mapc.globalAlpha = col ? fade : 1; mapc.fillStyle = col || '#151413';
    mapc.fillRect((dx + R) * s, (dz + R) * s, s + 0.5, s + 0.5);
  }
  mapc.globalAlpha = 1; mapc.fillStyle = '#fff';
  mapc.save(); mapc.translate(61, 61); mapc.rotate(-player.yaw); mapc.beginPath(); mapc.moveTo(0, -5); mapc.lineTo(-4, 4); mapc.lineTo(4, 4); mapc.fill(); mapc.restore();
  document.getElementById('maptext').textContent = 'Current level ' + py + ' · seed ' + world.seed;
}

// Blocks window (Tab): every block and saved block, picked into the slot in use.
function openBlocks(show) {
  document.getElementById('blocks').hidden = !show; document.getElementById('dim').hidden = !show;
  if (show && document.pointerLockElement) document.exitPointerLock();
  if (!show) return;
  for (const t of document.querySelectorAll('#blockTabs span')) t.className = t.dataset.tab === (state.tab || 'all') ? 'on' : '';
  document.getElementById('blockBody').hidden = state.tab === 'saves'; document.getElementById('savesBody').hidden = state.tab !== 'saves';
  if (state.tab === 'saves') { drawSaves(); return; }
  const q = document.getElementById('search').value.toLowerCase();
  const folders = ['All', ...new Set(blocks.list.filter(b => b.faces && !b.hidden).map(b => b.folder)), ...items.filter(i => !i.bp).map(i => i.folder), 'My blocks', 'Hers', 'Bag'].filter((f, i, a) => a.indexOf(f) === i);
  const side = document.getElementById('folders'); side.innerHTML = '';
  for (const f of folders) { const d = document.createElement('div'); d.textContent = f; d.className = (state.folder || 'All') === f ? 'sel' : ''; d.onclick = () => { state.folder = f; openBlocks(true); }; side.appendChild(d); }
  const grid = document.getElementById('blockGrid'); grid.innerHTML = '';
  for (const b of blocks.list) {
    if (!b.faces || b.hidden || (state.folder && state.folder !== 'All' && b.folder !== state.folder) || (q && !b.label.toLowerCase().includes(q))) continue;
    const d = document.createElement('div'); d.style.backgroundImage = 'url(' + b.icon + ')'; d.innerHTML = '<span>' + b.label + '</span>';
    if (heldId() === b.id) d.className = 'on';
    d.onclick = () => { setHeld(b.id); drawBars(); openBlocks(true); }; dragOf(d, b.id);
    grid.appendChild(d);
  }
  if ((!state.folder || state.folder === 'All' || state.folder === 'Tools') && (!q || 'colour bits tool'.includes(q))) {
    const d = document.createElement('div'); d.style.backgroundColor = hexOf(state.tool); d.innerHTML = '<span>Colour bits tool</span>';
    if (heldId() === TOOL) d.className = 'on';
    d.onclick = () => { setHeld(TOOL); drawBars(); openBlocks(true); }; dragOf(d, TOOL);
    grid.appendChild(d);
  }
  items.forEach((it, i) => {
    if (it.bp || (state.folder && state.folder !== 'All' && it.folder !== state.folder) || (q && !it.label.toLowerCase().includes(q))) return;
    const d = document.createElement('div'); d.style.backgroundImage = 'url(' + it.icon + ')'; d.innerHTML = '<span>' + it.label + '</span>';
    if (heldId() === ITEM + i) d.className = 'on';
    d.onclick = () => { setHeld(ITEM + i); drawBars(); openBlocks(true); }; dragOf(d, ITEM + i);
    grid.appendChild(d);
  });
  if (state.folder === 'Bag') for (const [name, n] of Object.entries(placer.bag())) {
    const look = bagLook(name), d = document.createElement('div'); d.style.backgroundImage = 'url(' + look.icon + ')'; d.innerHTML = '<span>' + look.label + ' x' + n + '</span>';
    grid.appendChild(d);
  }
}
// The block painter, its own window from Tab. A saved block joins My blocks and the world at once.
const painterRoot = document.getElementById('painter');
const saved = JSON.parse(localStorage.getItem('placer.blocks') || '[]');
const colours = JSON.parse(localStorage.getItem('placer.colours') || '{}');
function faceOf(pixels) {
  const c = document.createElement('canvas'); c.width = c.height = 16; const g = c.getContext('2d');
  for (let i = 0; i < 256; i++) { g.fillStyle = '#' + pixels[i].toString(16).padStart(6, '0'); g.fillRect(i % 16, i >> 4, 1, 1); }
  return c;
}
function addBlock(made, quiet) {
  let b = blocks.byName[made.name];
  if (!b) { b = { id: blocks.list.length, name: made.name }; blocks.list.push(b); blocks.byName[made.name] = b; }
  Object.assign(b, { label: made.label, folder: made.by === 'her' ? 'Hers' : 'My blocks', use: made.use, pixels: made.pixels, by: made.by, bits: made.bits && made.bits.length === BITS * BITS * BITS ? Uint32Array.from(made.bits) : null });
  b.faces = {}; for (const side of Object.keys(made.pixels)) b.faces[side] = faceOf(made.pixels[side]);
  b.faces.side = b.faces.front; b.faces.bottom = b.faces.under; b.icon = b.faces.front.toDataURL();
  lay(b); atlasTex.needsUpdate = true; b.plainColour = null;
  // Made of bits, it shows from afar in its primary colour: kept with the block, worked out once for older ones.
  const kept = Array.isArray(made.primary) && made.primary.length === 3 && made.primary.every(v => v >= 0 && v <= 1);
  b.primary = b.bits ? (kept ? made.primary : (made.primary = primaryColour(b.bits, BITS))) : null;
  if (chunker) chunker.postMessage(blocksMessage('blocks'));
  if (!quiet) { for (const k of [...meshes.keys()]) { const [cx, cy, cz] = k.split(',').map(Number); meshChunk(cx, cy, cz); } drawBars(); }
  return b;
}
for (const s of saved) addBlock(s, true);
let painter = null;
// F: the block or cell of bits pointed at, opened in the Block editor as its bits; saved, it goes back in its place
// (facing kept, one undo step) and the editor closes to the game, not to the Tab window.
let editing = null;
function editHere(hit = pointAt()) {
  if (!hit) return false;
  const { x, y, z } = hit, cell = x + ',' + y + ',' + z, g = world.bits.get(cell), b = world.get(x, y, z), def = blocks.list[b];
  if (!g && (b === AIR || !def.faces || def.liquid || def.plant || def.marker)) return false;
  const grid = g ? g.slice() : bitsOf(b, world.facing.get(cell) || 0).slice();
  if (document.pointerLockElement) document.exitPointerLock();
  openPainter({ name: g ? 'bits_' + x + '_' + y + '_' + z : def.name, label: g ? 'Bits' : def.label || def.name, pixels: {}, bits: grid }, { x, y, z, was: grid });
  return true;
}
function openPainter(start, here = null) {
  editing = here;
  document.getElementById('blocks').hidden = true; painterRoot.hidden = false; document.getElementById('dim').hidden = false;
  if (!painter) painter = new Painter(painterRoot, {
    recent: colours.recent, presets: colours.presets,
    close: () => { painterRoot.hidden = true; if (editing) { editing = null; backToGame(); } else openBlocks(true); },
    save: (made, recent, presets) => {
      if (editing) {
        const { x, y, z, was } = editing, now = Array.from(painter.bits); editing = null;
        if (now.some((v, i) => v !== was[i])) placer.edit(x, y, z, now);
        painterRoot.hidden = true; backToGame(); return;
      }
      const i = saved.findIndex(s => s.name === made.name); if (i >= 0) saved[i] = made; else saved.push(made);
      made.primary = made.bits && made.bits.length === BITS * BITS * BITS ? primaryColour(made.bits, BITS) : undefined;
      try { localStorage.setItem('placer.blocks', JSON.stringify(saved)); localStorage.setItem('placer.colours', JSON.stringify({ recent, presets })); } catch (e) {}
      const b = addBlock(made); setHeld(b.id); drawBars(); tell({ did: 'save block', block: made });
      painterRoot.hidden = true; openBlocks(true);
    },
    export: made => tell({ did: 'export block', file: made.name + '.block.json', block: made })
  });
  const from = blocks.list[heldId()] || blocks.byName.planks;
  const name = start && start.pixels ? start.name : 'block_' + Date.now().toString().slice(-8);
  painterRoot.querySelector('[data-save]').textContent = editing ? 'Save in place' : 'Save to My blocks';
  painter.load(start && start.pixels ? { name: start.name, label: start.label, use: start.use, by: start.by, pixels: start.pixels, bits: start.bits } : { name, label: name, from: (side, x, y) => { const pic = from.faces[side] || from.faces[SIDE_OF[side]]; const d = pic.getContext('2d').getImageData(x, y, 1, 1).data; return (d[0] << 16) | (d[1] << 8) | d[2]; } });
}
const quickRoot = document.getElementById('quick');
const quick = new QuickPick(quickRoot, {
  picked: c => { state.tool = c; try { localStorage.setItem('placer.tool', String(c)); } catch (e) {} const rec = (colours.recent || []).filter(x => x !== c); colours.recent = [c].concat(rec).slice(0, 12); try { localStorage.setItem('placer.colours', JSON.stringify(colours)); } catch (e) {} drawBars(); },
  close: () => { quickRoot.hidden = true; backToGame(); },
  flag: (name, on) => { if (on !== undefined) { state[name] = !!on; try { localStorage.setItem('placer.' + name, on ? '1' : '0'); } catch (e) {} } return state[name]; }
});
function openQuick() { if (document.pointerLockElement) document.exitPointerLock(); document.getElementById('dim').hidden = false; quick.open(state.tool, colours.recent || []); }
document.getElementById('openPainter').onclick = () => { const b = blocks.list[heldId()]; openPainter(b && b.pixels ? b : null); };
document.getElementById('search').addEventListener('input', () => openBlocks(true));
document.querySelector('[data-close=blocks]').onclick = () => { openBlocks(false); backToGame(); };
makeWindow(document.getElementById('blocks'), () => { openBlocks(false); backToGame(); });

// The held item in a small cube by the bar, seen from a corner, turning live to its facing.
const heldCanvas = document.getElementById('heldc');
const heldRenderer = new THREE.WebGLRenderer({ canvas: heldCanvas, alpha: true, antialias: true, preserveDrawingBuffer: params.has('still') });
heldRenderer.setPixelRatio(Math.min(devicePixelRatio, 2)); heldRenderer.setSize(48, 48, false);
const heldScene = new THREE.Scene();
heldScene.add(new THREE.HemisphereLight(0xffffff, 0x445533, 2));
const heldSun = new THREE.DirectionalLight(0xffffff, 1.4); heldSun.position.set(1.5, 3, 2); heldScene.add(heldSun);
const heldCam = new THREE.OrthographicCamera(-0.95, 0.95, 0.95, -0.95, 0.1, 10);
heldCam.position.set(2, 1.63, 2); heldCam.lookAt(0, 0, 0);
const held = new THREE.Group(), heldWant = new THREE.Quaternion(); heldScene.add(held);
const seeThrough = a => { for (const m of [a.line.material, a.cone.material]) { m.depthTest = false; m.depthWrite = false; m.transparent = true; m.opacity = 0.75; } a.renderOrder = a.line.renderOrder = a.cone.renderOrder = 999; return a; };
const heldArrow = seeThrough(new THREE.ArrowHelper(new THREE.Vector3(0, 0, 1), new THREE.Vector3(0, 0, 0), 0.92, 0x4ad9e8, 0.3, 0.2));
// Its top: a shorter gold arrow, so the spin shows as well as the facing.
const heldUp = seeThrough(new THREE.ArrowHelper(new THREE.Vector3(0, 1, 0), new THREE.Vector3(0, 0, 0), 0.7, 0xe6b450, 0.22, 0.16));
// A plant's own shape about its cell's middle: the two crossed pictures it is placed as (0.15 to 0.85 across, as in
// the chunk mesh), or a track's one picture lying on the floor; a box for every other block.
function plantGeometry(b) {
  const g = new THREE.BufferGeometry(), p = [], u = [], ix = [];
  const quads = b.flat ? [[[0, 0, 1], [1, 0, 1], [1, 0, 0], [0, 0, 0]]] : [[[0, 0, 0], [1, 0, 1], [1, 1, 1], [0, 1, 0]], [[1, 0, 0], [0, 0, 1], [0, 1, 1], [1, 1, 0]]];
  for (const q of quads) {
    const base = p.length / 3;
    for (const c of q) p.push(b.flat ? c[0] - 0.5 : c[0] * 0.7 - 0.35, b.flat ? -0.48 : c[1] - 0.5, b.flat ? c[2] - 0.5 : c[2] * 0.7 - 0.35);
    u.push(0, 0, 1, 0, 1, 1, 0, 1); ix.push(base, base + 1, base + 2, base, base + 2, base + 3);
  }
  g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(u, 2));
  g.setIndex(ix); g.computeVertexNormals();
  return g;
}
const heldMeshes = new Map();
function heldMesh(id) {
  if (heldMeshes.has(id)) return heldMeshes.get(id);
  let m;
  if (id === TOOL) m = new THREE.Mesh(new THREE.BoxGeometry(0.4, 0.4, 0.4), new THREE.MeshLambertMaterial({ color: state.tool }));
  else if (id <= -2) m = new THREE.Mesh(bitGeometry(pieceOf(id).grid, -0.5, -0.5, -0.5, () => true), bitMat);
  else if (id >= ITEM) {
    const t = new THREE.TextureLoader().load(itemOf(id).icon, () => { if (params.has('still')) heldRenderer.render(heldScene, heldCam); });
    t.colorSpace = THREE.SRGBColorSpace;
    m = new THREE.Mesh(new THREE.PlaneGeometry(1.5, 1.5), new THREE.MeshBasicMaterial({ map: t, transparent: true, alphaTest: 0.1, side: THREE.DoubleSide }));
    m.quaternion.copy(heldCam.quaternion);
  }
  else {
    const b = blocks.list[id];
    const mat = side => { const t = new THREE.CanvasTexture(b.faces[side] || b.faces[SIDE_OF[side]]); t.magFilter = t.minFilter = THREE.NearestFilter; t.colorSpace = THREE.SRGBColorSpace; return new THREE.MeshLambertMaterial({ map: t, alphaTest: 0.4, side: THREE.DoubleSide }); };
    m = b.plant ? new THREE.Mesh(plantGeometry(b), mat(b.flat ? 'top' : 'front')) : new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), ['right', 'left', 'top', 'under', 'front', 'back'].map(mat));
  }
  heldMeshes.set(id, m);
  return m;
}
function heldShow() {
  const id = heldId();
  held.clear();
  if (id === EMPTY) { heldRenderer.render(heldScene, heldCam); return; }
  const m = heldMesh(id);
  if (id === TOOL) m.material.color.setHex(state.tool);
  held.add(m); if (id !== TOOL && id < ITEM) held.add(heldArrow, heldUp);
  const f = id === TOOL || id >= ITEM ? 0 : state.facing, axes = [0, 1, 2].map(i => new THREE.Vector3(...TURNS[f]([i === 0 ? 1 : 0, i === 1 ? 1 : 0, i === 2 ? 1 : 0])));
  heldWant.setFromRotationMatrix(new THREE.Matrix4().makeBasis(axes[0], axes[1], axes[2]));
  if (typeof handRod !== 'undefined') handRod.visible = id >= ITEM && itemOf(id).name === 'rod';
  if (params.has('still')) { held.quaternion.copy(heldWant); heldRenderer.render(heldScene, heldCam); }
}
// While turning, an arrow on the cell you'd place into shows the facing, seen through blocks and walls.
const arrow = seeThrough(new THREE.ArrowHelper(new THREE.Vector3(0, 0, 1), new THREE.Vector3(), 1, 0x4ad9e8, 0.34, 0.24));
const arrowUp = seeThrough(new THREE.ArrowHelper(new THREE.Vector3(0, 1, 0), new THREE.Vector3(), 0.7, 0xe6b450, 0.24, 0.18));
arrow.visible = arrowUp.visible = false; scene.add(arrow, arrowUp);
// Where you're working: the cell a placement lands in, outlined as a wireframe only (its 12 edges), so a bit going over
// into the next cell shows; and what you'd place there as a see-through ghost, with its pictures and facing.
const outline = new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1.004, 1.004, 1.004)), new THREE.LineBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.85 }));
outline.visible = false; scene.add(outline);
const bpBox = new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)), new THREE.LineBasicMaterial({ color: 0x4ad9e8, transparent: true, opacity: 0.9 }));
bpBox.visible = false; scene.add(bpBox);
const ghostBit = new THREE.Mesh(new THREE.BoxGeometry(1.06 / BITS, 1.06 / BITS, 1.06 / BITS), new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.6, depthWrite: false }));
ghostBit.visible = false; scene.add(ghostBit);
const ghosts = new Map();
let ghostShown = null;
function ghostOf(id) {
  if (ghosts.has(id)) return ghosts.get(id);
  let m;
  if (id <= -2) m = new THREE.Mesh(bitGeometry(pieceOf(id).grid, -0.5, -0.5, -0.5, () => true), new THREE.MeshLambertMaterial({ vertexColors: true, transparent: true, opacity: 0.45, depthWrite: false }));
  else {
    const b = blocks.list[id];
    const mat = side => { const t = new THREE.CanvasTexture(b.faces[side] || b.faces[SIDE_OF[side]]); t.magFilter = t.minFilter = THREE.NearestFilter; t.colorSpace = THREE.SRGBColorSpace; return new THREE.MeshLambertMaterial({ map: t, transparent: true, opacity: 0.45, depthWrite: false, alphaTest: b.plant ? 0.05 : 0, side: b.plant ? THREE.DoubleSide : THREE.FrontSide }); };
    m = b.plant ? new THREE.Mesh(plantGeometry(b), mat(b.flat ? 'top' : 'front')) : new THREE.Mesh(new THREE.BoxGeometry(1.002, 1.002, 1.002), ['right', 'left', 'top', 'under', 'front', 'back'].map(mat));
  }
  m.renderOrder = 10; m.visible = false; scene.add(m);
  ghosts.set(id, m);
  return m;
}

// Mirrors (chapter 60): one per builder, of a block's size or a bit's; a see-through marker in its cell or bit and a
// faint sheet a few cells wide through its middle, across X, across Z or level.
const mirrorLine = new THREE.LineBasicMaterial({ color: 0x4ad9e8 });
const mirrorFill = new THREE.MeshBasicMaterial({ color: 0x4ad9e8, transparent: true, opacity: 0.22, depthWrite: false });
const mirrorSheet = new THREE.MeshBasicMaterial({ color: 0x4ad9e8, transparent: true, opacity: 0.13, side: THREE.DoubleSide, depthWrite: false });
const mirrors = new Map();
function showMirror(owner, m) {
  const old = mirrors.get(owner); if (old && old.look) scene.remove(old.look);
  if (!m) { mirrors.delete(owner); return; }
  const s = m.bit ? 1 / BITS : 1, span = m.bit ? 2 : 5, g = new THREE.Group();
  const box = new THREE.BoxGeometry(s * 1.02, s * 1.02, s * 1.02);
  g.add(new THREE.Mesh(box, mirrorFill), new THREE.LineSegments(new THREE.EdgesGeometry(box), mirrorLine));
  const sheet = new THREE.Mesh(new THREE.PlaneGeometry(span, span), mirrorSheet);
  if (m.axis === 'x') sheet.rotation.y = Math.PI / 2; else if (m.axis === 'y') sheet.rotation.x = Math.PI / 2;
  sheet.renderOrder = 11; g.add(sheet);
  const c = m.bit ? m.bit.map(v => (v + 0.5) / BITS) : [m.x + 0.5, m.y + 0.5, m.z + 0.5];
  g.position.set(c[0], c[1], c[2]); scene.add(g);
  mirrors.set(owner, Object.assign({}, m, { look: g }));
}
// A blueprint in hand shows its whole build see-through where it would land, turned as it would be placed.
const bpGhosts = new WeakMap(), ghostBitMat = new THREE.MeshLambertMaterial({ vertexColors: true, transparent: true, opacity: 0.45, depthWrite: false });
let bpGhostShown = null;
function bpGhost(bp, q) {
  let byQ = bpGhosts.get(bp); if (!byQ) { byQ = new Map(); bpGhosts.set(bp, byQ); }
  if (byQ.has(q)) return byQ.get(q);
  const g = new THREE.Group(), [w, , d] = bp.size, W = q % 2 ? d : w, D = q % 2 ? w : d;
  const spot = p => { const r = TURNS[q]([p[0] - (w - 1) / 2, 0, p[2] - (d - 1) / 2]); return [Math.round(r[0] + (W - 1) / 2), p[1], Math.round(r[2] + (D - 1) / 2)]; };
  const byBlock = new Map(), m4 = new THREE.Matrix4();
  for (const c of bp.cells) { const b = blocks.byName[c[3]]; if (!b) continue; if (!byBlock.has(b.id)) byBlock.set(b.id, []); byBlock.get(b.id).push([spot(c), TURNED[q][c[4]]]); }
  for (const [id, list] of byBlock) {
    const inst = new THREE.InstancedMesh(ghostOf(id).geometry, ghostOf(id).material, list.length);
    list.forEach(([p, f], i) => {
      const axes = [0, 1, 2].map(k => new THREE.Vector3(...TURNS[f]([k === 0 ? 1 : 0, k === 1 ? 1 : 0, k === 2 ? 1 : 0])));
      m4.makeBasis(axes[0], axes[1], axes[2]); m4.setPosition(p[0] + 0.5, p[1] + 0.5, p[2] + 0.5); inst.setMatrixAt(i, m4);
    });
    inst.renderOrder = 10; inst.frustumCulled = false; g.add(inst);
  }
  for (const c of bp.bits) { const p = spot(c), f = TURNED[q][c[3]]; g.add(new THREE.Mesh(bitGeometry(turnGrid(unturnGrid(Uint32Array.from(c[4]), c[3]), f), p[0], p[1], p[2], () => true), ghostBitMat)); }
  g.visible = false; scene.add(g); byQ.set(q, g);
  return g;
}

// Tools (681 B, 682 A, _Check/1708): which tool is a block's own. Plants, wool and whatever has no tool here (water,
// lava, level markers, painted blocks, cells of bits) clear at once; the rest break over a held press.
const PICKAXE = /^(stone|cobble|flagstone|brick|brick_grey|glass|glass_clear|ice|oven|redstone|greystone_sand)$|^(stone_|greystone_|redstone_(?!sand)|track_)/;
const AXE = /^(log|planks|wood_red|table|fence_wood|fence_stone|cactus)$|^(trunk_|leaves)/;
const SHOVEL = /^(grass|dirt|dirt_sand|sand|redsand|greysand|snow|gravel_dirt|redstone_sand)$/;
function toolFor(b) { return !b || b.pixels ? null : PICKAXE.test(b.name) ? 'pickaxe' : AXE.test(b.name) ? 'axe' : SHOVEL.test(b.name) ? 'shovel' : null; }
// Breaking (759): a held press wears a block down and a click never takes it. A whole break is BREAK_SECONDS times its
// hardness with its own tool; some pass through stages on the way, each from a share of the whole.
const BREAK_SECONDS = 1.5, HARD = { leaves: 0.2, glass: 0.3, glass_clear: 0.3, snow: 0.3, ice: 0.5, sand: 0.6, redsand: 0.6 };
const CHAINS = [
  { tool: 'pickaxe', stages: [['stone', 0], ['cobble', 0.3], ['gravel_dirt', 0.6]] },
  { tool: 'axe', stages: [['log', 0], ['log_stripped', 0.5]], drops: { 1: 'bark' } },
  { tool: 'shovel', stages: [['grass', 0], ['dirt', 0.5]] }
];
// Settings, each default to confirm with the owner: the wait before healing and the time to heal a stage; a block left
// at a stage is that block from then on ('becomes') or keeps its first kind ('keeps'); bare hands slow or held to a stage.
const breakDefaults = { healAfter: 3, healTime: 2, left: 'becomes', hands: 'slow', handTimes: 5, regrow: 60 };
const breaking = Object.assign({}, breakDefaults, (() => { try { return JSON.parse(localStorage.getItem('placer.breaking') || '{}'); } catch (e) { return {}; } })());
const ownChains = new Map();
// Where a block stands: its chain and stage, a chain of one for any other with a tool, none for what clears at once.
function stageOf(b) {
  for (const chain of CHAINS) { const i = chain.stages.findIndex(st => st[0] === b.name); if (i >= 0) return { chain, i }; }
  if (!toolFor(b)) return null;
  if (!ownChains.has(b.name)) ownChains.set(b.name, { tool: toolFor(b), stages: [[b.name, 0]], hard: HARD[b.name] || 1 });
  return { chain: ownChains.get(b.name), i: 0 };
}
// Worn cells: the kind the break began as, its chain and stage, how much of the whole is done, when it was last hit.
const wear = new Map(), regrow = new Map();
let wearClock = 0;
const wearEnd = r => (r.i + 1 < r.chain.stages.length ? r.chain.stages[r.i + 1][1] : 1);
const heldName = id => (id >= ITEM && itemOf(id) ? itemOf(id).name : null);
function dropOf(item, by) { bag.push({ item, by: by || 'you', at: Date.now() }); tell({ did: 'drop', item, by: by || 'you' }); }
// A cell turned to its next stage as one step to undo, keeping which way it faces.
function stageCell(x, y, z, b, by) {
  return record([[x, y, z]], () => {
    const cell = x + ',' + y + ',' + z, f = world.facing.get(cell);
    if (!world.set(x, y, z, b.id, by)) return false;
    if (f) world.facing.set(cell, f);
    remesh(x, y, z); tell({ did: 'stage', x, y, z, block: b.name, by: by || 'you' }); return true;
  });
}
// Worn on: through a stage it becomes the next (with what that stage drops); through the last it is taken and gives the
// kind it began as.
function wearOn(x, y, z, r, by) {
  const cell = x + ',' + y + ',' + z, stages = r.chain.stages;
  let did = 'worn';
  while (r.i + 1 < stages.length && r.done >= stages[r.i + 1][1] - 1e-9) {
    const to = blocks.byName[stages[r.i + 1][0]];
    if (!to || !stageCell(x, y, z, to, by)) break;
    r.i++; r.now = to.id; did = 'staged';
    if (r.chain.drops && r.chain.drops[r.i]) dropOf(r.chain.drops[r.i], by);
    if (to.name === 'dirt' && r.first === 'grass') regrow.set(cell, wearClock + breaking.regrow);
  }
  if (r.done < 1 - 1e-9) return did;
  hideWear(r); wear.delete(cell);
  if (!placer.clear(x, y, z, by)) return did;
  dropOf(r.first, by);
  return 'taken';
}
// A cell worked dt seconds with what is held: 'taken', 'staged', 'worn', or null when nothing is there to break.
function wearCell(x, y, z, held, dt, by) {
  const cell = x + ',' + y + ',' + z, id = world.get(x, y, z), b = blocks.list[id];
  if (world.bits.has(cell)) return placer.clear(x, y, z, by) ? 'taken' : null;
  if (id === AIR || !b) return null;
  let r = wear.get(cell);
  if (!r || r.now !== id) {
    const st = stageOf(b);
    if (!st) { if (!placer.clear(x, y, z, by)) return null; if (!b.liquid && !b.marker) dropOf(b.name, by); return 'taken'; }
    if (world.floor(y)) return null;
    if (r) hideWear(r);
    r = { first: b.name, chain: st.chain, i: st.i, done: st.chain.stages[st.i][1], now: id, last: wearClock, mesh: null };
    wear.set(cell, r);
  }
  const right = held === r.chain.tool || held === toolFor(b), secs = BREAK_SECONDS * (r.chain.hard || 1) * (right ? 1 : breaking.handTimes);
  r.done = Math.min(!right && breaking.hands === 'floor' ? wearEnd(r) - 1e-6 : 1, r.done + Math.max(0, dt) / secs);
  r.last = wearClock;
  return wearOn(x, y, z, r, by);
}
// A blast: each cell in reach pushed on a stage, the last stage taken, what clears at once cleared.
function blast(x, y, z, reach, by) {
  let n = 0;
  for (let dx = -reach; dx <= reach; dx++) for (let dy = -reach; dy <= reach; dy++) for (let dz = -reach; dz <= reach; dz++) {
    if (dx * dx + dy * dy + dz * dz > reach * reach + 0.01) continue;
    const cx = x + dx, cy = y + dy, cz = z + dz, b = blocks.list[world.get(cx, cy, cz)];
    if (!b || b.id === AIR || b.liquid || world.floor(cy)) continue;
    const before = wearCell(cx, cy, cz, null, 0, by), r = wear.get(cx + ',' + cy + ',' + cz);
    if (before === 'taken') { n++; continue; }
    if (!r) continue;
    r.done = wearEnd(r); r.last = wearClock;
    if (wearOn(cx, cy, cz, r, by) !== 'worn') n++;
  }
  return n;
}
// Wear shows on the block as cracks, more the less of its stage is left.
function crackFace(level) {
  const c = document.createElement('canvas'); c.width = c.height = 16; const g = c.getContext('2d'); g.fillStyle = 'rgba(20,20,22,0.85)';
  const lines = [[[8, 8], [5, 4], [2, 1]], [[8, 8], [12, 5], [15, 3]], [[8, 8], [9, 12], [7, 15]], [[8, 8], [4, 10], [1, 11]], [[8, 8], [12, 12], [15, 15]], [[5, 4], [1, 6]], [[12, 5], [14, 9]]];
  for (const pts of lines.slice(0, [0, 1, 3, 5, 7][level])) for (let i = 1; i < pts.length; i++) {
    const [x0, y0] = pts[i - 1], [x1, y1] = pts[i], n = Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0));
    for (let s = 0; s <= n; s++) g.fillRect(Math.round(x0 + (x1 - x0) * s / n), Math.round(y0 + (y1 - y0) * s / n), 1, 1);
  }
  const t = new THREE.CanvasTexture(c); t.magFilter = t.minFilter = THREE.NearestFilter;
  return new THREE.MeshBasicMaterial({ map: t, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2 });
}
const crackMats = [null, crackFace(1), crackFace(2), crackFace(3), crackFace(4)], crackBox = new THREE.BoxGeometry(1.004, 1.004, 1.004);
function hideWear(r) { if (r.mesh) { scene.remove(r.mesh); r.mesh = null; } }
function showWear(cell, r, lost) {
  const level = lost <= 0.001 ? 0 : Math.min(4, 1 + Math.floor(lost * 4));
  if (!level) { hideWear(r); return; }
  if (!r.mesh) { const [x, y, z] = cell.split(',').map(Number); r.mesh = new THREE.Mesh(crackBox, crackMats[level]); r.mesh.renderOrder = 12; r.mesh.position.set(x + 0.5, y + 0.5, z + 0.5); scene.add(r.mesh); }
  r.mesh.material = crackMats[level];
}
// Each frame: cells left alone a while heal back toward their stage's start, never past it; grass broken to dirt grows
// back when its time comes.
function wearTick(dt) {
  wearClock += dt;
  for (const [cell, r] of wear) {
    const [x, y, z] = cell.split(',').map(Number), floor = r.chain.stages[r.i][1], end = wearEnd(r);
    if (world.get(x, y, z) !== r.now) { hideWear(r); wear.delete(cell); continue; }
    const resting = wearClock - r.last >= breaking.healAfter;
    if (resting && r.done > floor) r.done = Math.max(floor, r.done - dt * (end - floor) / Math.max(0.01, breaking.healTime));
    if (resting && r.done <= floor + 1e-9) { hideWear(r); if (r.i === 0 || breaking.left !== 'keeps') wear.delete(cell); continue; }
    showWear(cell, r, (r.done - floor) / (end - floor));
  }
  for (const [cell, at] of regrow) {
    if (wearClock < at) continue;
    regrow.delete(cell);
    const [x, y, z] = cell.split(',').map(Number), r = wear.get(cell);
    if (world.get(x, y, z) !== blocks.byName.dirt.id || world.get(x, y + 1, z) !== AIR || r && r.done > r.chain.stages[r.i][1] + 1e-9) continue;
    if (r) { hideWear(r); wear.delete(cell); }
    stageCell(x, y, z, blocks.byName.grass, 'world');
  }
}
// Cells left at a stage that keep their first kind, as a save holds them, and laid back on loading.
function keptKinds() { return [...wear].filter(([, r]) => r.i > 0 && r.done <= r.chain.stages[r.i][1] + 1e-9).map(([cell, r]) => [cell, r.first]); }
function keepKinds(list) {
  for (const [cell, first] of Array.isArray(list) ? list : []) {
    const [x, y, z] = String(cell).split(',').map(Number), id = world.get(x, y, z), b = blocks.list[id], st = b && stageOf(b);
    if (!st || !st.chain.stages.some(one => one[0] === first)) continue;
    wear.set(cell, { first, chain: st.chain, i: st.i, done: st.chain.stages[st.i][1], now: id, last: -Infinity, mesh: null });
  }
}
function wearReset() { for (const r of wear.values()) hideWear(r); wear.clear(); regrow.clear(); }
// The left button held in Block mode: what the crosshair points at is worn each frame until it is let go.
const holdBreak = { on: false };
addEventListener('mouseup', e => { if (e.button === 0) holdBreak.on = false; });
document.addEventListener('pointerlockchange', () => { if (document.pointerLockElement !== canvas) holdBreak.on = false; });
function holdTick(dt) {
  if (!holdBreak.on || document.pointerLockElement !== canvas) return;
  const hit = pointAt(); if (hit) wearCell(hit.x, hit.y, hit.z, heldName(heldId()), dt, 'you');
}
// Drag with the colour bits tool (on from its E menu) or the wand: pressed on a face, a rectangle on that face's layer
// follows the crosshair, 64 a side at most, in bits or (the wand) whole blocks; let go, left takes them away and right
// adds them in front, the wand building its own block. A press with no drag is that one.
let bitDrag = null;
const dragBox = new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)), new THREE.LineBasicMaterial({ color: 0xe5a93a, transparent: true, opacity: 0.95, depthTest: false }));
dragBox.visible = false; dragBox.renderOrder = 13; scene.add(dragBox);
function bitDragStart(hit, erase, whole = false) {
  const cell = [hit.x, hit.y, hit.z];
  if (whole ? !hit.from || !erase && !state.wand : !hit.before) return false;
  const start = (whole ? (erase ? cell : hit.from) : (erase ? hit.bit : hit.before)).slice(), other = whole ? (erase ? hit.from : cell) : (erase ? hit.before : hit.bit);
  bitDrag = { a: [0, 1, 2].find(i => other[i] !== start[i]), erase, whole, s: whole ? 1 : BITS, start, end: start.slice(), button: erase ? 0 : 2, at: performance.now() };
  bitDragShow(); return true;
}
function bitDragMove() {
  if (!bitDrag || performance.now() - bitDrag.at < HOLD) return;
  const o = camera.position.clone().multiplyScalar(bitDrag.s), d = new THREE.Vector3(0, 0, -1).applyEuler(camera.rotation), a = bitDrag.a, k = 'xyz'[a];
  if (Math.abs(d[k]) < 1e-4) return;
  const t = (bitDrag.start[a] + 0.5 - o[k]) / d[k];
  if (!(t > 0 && t < 96 * bitDrag.s)) return;
  const p = [o.x + d.x * t, o.y + d.y * t, o.z + d.z * t].map(Math.floor);
  p[a] = bitDrag.start[a];
  bitDrag.end = p.map((v, i) => Math.max(bitDrag.start[i] - AREA_SIDE + 1, Math.min(bitDrag.start[i] + AREA_SIDE - 1, v)));
  bitDragShow();
}
function bitDragBounds() {
  const lo = [0, 1, 2].map(i => Math.min(bitDrag.start[i], bitDrag.end[i]));
  return { lo, size: [0, 1, 2].map(i => Math.max(bitDrag.start[i], bitDrag.end[i]) - lo[i] + 1) };
}
function bitDragShow() {
  const { lo, size } = bitDragBounds();
  const s = bitDrag.s, pad = bitDrag.whole ? 0.02 : 0.004;
  dragBox.scale.set(...size.map(v => v / s + pad));
  dragBox.position.set(...[0, 1, 2].map(i => (lo[i] + size[i] / 2) / s));
  dragBox.visible = true;
}
function bitDragEnd() {
  if (!bitDrag) return 0;
  if (performance.now() - bitDrag.at < HOLD) bitDrag.end = bitDrag.start.slice();
  const { lo, size } = bitDragBounds(), erase = bitDrag.erase, whole = bitDrag.whole;
  bitDrag = null; dragBox.visible = false;
  if (whole) return placer.area(erase ? 'clear' : 'fill', lo[0], lo[1], lo[2], size[0], size[1], size[2], blocks.list[state.wand] ? blocks.list[state.wand].name : null);
  return placer.bitArea(erase ? null : state.tool, lo[0], lo[1], lo[2], size[0], size[1], size[2]);
}
addEventListener('mouseup', e => { if (bitDrag && e.button === bitDrag.button) bitDragEnd(); });
// Plane grid (on from the E menu): with the colour bits tool in hand, the 16 x 16 places for bits drawn on the face
// pointed at, across the cell the next bit goes in.
const planeGrid = (() => {
  const p = [];
  for (let i = 0; i <= BITS; i++) p.push(i / BITS, 0, 0, i / BITS, 1, 0, 0, i / BITS, 0, 1, i / BITS, 0);
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3));
  return new THREE.LineSegments(g, new THREE.LineBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.4 }));
})();
planeGrid.visible = false; scene.add(planeGrid);
function placeGrid(hit) {
  const a = [0, 1, 2].find(i => hit.before[i] !== hit.bit[i]), out = hit.before[a] - hit.bit[a], cell = cellOfBit(hit.before);
  planeGrid.rotation.set(a === 1 ? Math.PI / 2 : 0, a === 0 ? -Math.PI / 2 : 0, 0);
  const at = cell.slice(); at[a] = Math.max(hit.bit[a], hit.before[a]) / BITS + out * 0.003;
  planeGrid.position.set(at[0], at[1], at[2]);
  planeGrid.visible = true;
}
let fillGhost = null;
function showFillGhost(id, cells) {
  if (!cells.length) return;
  if (!fillGhost || fillGhost.userData.id !== id) {
    if (fillGhost) { scene.remove(fillGhost); fillGhost.dispose(); }
    fillGhost = new THREE.InstancedMesh(ghostOf(id).geometry, ghostOf(id).material, FILL_MOST);
    fillGhost.userData.id = id; fillGhost.renderOrder = 10; fillGhost.frustumCulled = false; scene.add(fillGhost);
  }
  const m = new THREE.Matrix4();
  cells.forEach(([x, y, z], i) => { m.makeTranslation(x + 0.5, y + 0.5, z + 0.5); fillGhost.setMatrixAt(i, m); });
  fillGhost.count = cells.length; fillGhost.instanceMatrix.needsUpdate = true; fillGhost.visible = true;
}
function aim() {
  bitDragMove(); planeGrid.visible = false;
  const id = heldId();
  const hit = document.pointerLockElement === canvas || params.has('still') ? pointAt() : null;
  outline.visible = ghostBit.visible = false;
  if (ghostShown) { ghostShown.visible = false; ghostShown = null; }
  if (fillGhost) fillGhost.visible = false;
  const dir = new THREE.Vector3(...TURNS[state.facing]([0, 0, 1]));
  arrow.visible = arrowUp.visible = state.turning;
  if (arrow.visible) {
    const centre = hit && hit.from ? new THREE.Vector3(hit.from[0] + 0.5, hit.from[1] + 0.5, hit.from[2] + 0.5) : camera.position.clone().add(new THREE.Vector3(0, 0, -2.5).applyEuler(camera.rotation));
    arrow.position.copy(centre).addScaledVector(dir, -0.5); arrow.setDirection(dir);
    const up = new THREE.Vector3(...TURNS[state.facing]([0, 1, 0]));
    arrowUp.position.copy(centre).addScaledVector(up, -0.35); arrowUp.setDirection(up);
  }
  // The empty hand shows nothing where you look: no outline, no ghost.
  bpBox.visible = false; if (bpGhostShown) { bpGhostShown.visible = false; bpGhostShown = null; }
  if (hit && id >= ITEM && itemOf(id).bp) {
    const bp = itemOf(id).bp, at = blueprintSpot(bp, hit);
    bpBox.scale.set(at.W + 0.02, at.h + 0.02, at.D + 0.02); bpBox.position.set(at.ox + at.W / 2, at.oy + at.h / 2, at.oz + at.D / 2); bpBox.visible = true;
    bpGhostShown = bpGhost(bp, at.q); bpGhostShown.position.set(at.ox, at.oy, at.oz); bpGhostShown.visible = true;
  }
  if (!hit || id >= ITEM || id === EMPTY) return;
  let cell = [hit.x, hit.y, hit.z];
  if (id === TOOL && hit.before) {
    cell = cellOfBit(hit.before);
    const l = localOfBit(hit.before);
    ghostBit.position.set((hit.before[0] + 0.5) / BITS, (hit.before[1] + 0.5) / BITS, (hit.before[2] + 0.5) / BITS);
    ghostBit.material.color.setHex(colourFor(id, l[0], l[1], l[2]));
    ghostBit.visible = !bitDrag;
    if (id === TOOL && state.grid) placeGrid(hit);
  } else if ((state.mode === 'flat' || state.mode === 'down') && id >= 0 && hit.from) {
    cell = hit.from;
    const cells = fillCells(state.mode, cell[0], cell[1], cell[2]);
    showFillGhost(id, cells);
  } else if (id !== TOOL && hit.from) {
    cell = hit.from;
    const g = ghostOf(id), axes = [0, 1, 2].map(i => new THREE.Vector3(...TURNS[state.facing]([i === 0 ? 1 : 0, i === 1 ? 1 : 0, i === 2 ? 1 : 0])));
    g.position.set(cell[0] + 0.5, cell[1] + 0.5, cell[2] + 0.5);
    g.quaternion.setFromRotationMatrix(new THREE.Matrix4().makeBasis(axes[0], axes[1], axes[2]));
    // Placed, a plant stands upright whatever the facing, and a track only spins its picture on the floor.
    if (id >= 0 && blocks.list[id].plant) g.quaternion.setFromAxisAngle(new THREE.Vector3(0, 1, 0), blocks.list[id].flat ? -(state.facing % 4) * Math.PI / 2 : 0);
    g.visible = true; ghostShown = g;
  }
  outline.position.set(cell[0] + 0.5, cell[1] + 0.5, cell[2] + 0.5);
  outline.visible = true;
}
// The colour of the bit a hit points at: a cell of bits by its own bit, a whole block by its bit as if cut into.
function colourAt(hit) {
  const c = cellOfBit(hit.bit), l = localOfBit(hit.bit), cell = c.join(','), g = world.bits.get(cell), b = world.get(c[0], c[1], c[2]);
  const grid = g || (b !== AIR && blocks.list[b].faces ? bitsOf(b, world.facing.get(cell) || 0) : null);
  const v = grid ? grid[bitAt(l[0], l[1], l[2])] : 0;
  return v ? v & 0xffffff : null;
}
// What a bit placed here would be: the tool's colour, a piece's bit or a block's own bit there, as if the whole were placed.
function colourFor(id, bx, by, bz) {
  if (id === TOOL) return state.tool;
  const grid = id <= -2 ? turnGrid(pieceOf(id).grid, state.facing) : bitsOf(id, state.facing);
  const v = grid[bitAt(bx, by, bz)] || grid.find(c => c);
  return v ? v & 0xffffff : state.colour;
}

// Fishing: right click with the rod into water casts; the float bobs until a bite dips it, with a sound; a click in
// time hooks the fish, too slow and it gets away. Any click while waiting reels the line in. Hooked, the fish pulls the
// float one way (W, A, S or D) and turns every half second to three seconds. Holding that way drains its bar at the
// top, slower for a bigger fish; anything else runs red round the ring from the side to press, and at full red the line
// snaps. The red stays when the fish turns. An empty bar lands it. The waits, the bite's window and the fight's rates
// (seconds) are here.
const FISH = { waitMin: 2000, waitMax: 6000, bite: 900, reach: 16, turnMin: 500, turnMax: 3000, drainSmall: 4, drainLarge: 12, redUp: 2.2, redDown: 1.1, pull: 0.6, pullHeld: 0.15 };
const fishing = { on: false, at: null, phase: '', until: 0, last: 0, dir: 'W', turnAt: 0, size: 0, bar: 1, red: 0, shown: 0 };
// Where each key sits on the ring, as an angle on screen: W at the top, D on the right.
const FISH_SIDES = { W: -Math.PI / 2, D: 0, S: Math.PI / 2, A: Math.PI };
const bobber = new THREE.Group();
bobber.add(new THREE.Mesh(new THREE.SphereGeometry(0.08, 10, 8), new THREE.MeshLambertMaterial({ color: 0xe8443a })));
const bobTop = new THREE.Mesh(new THREE.SphereGeometry(0.05, 8, 6), new THREE.MeshLambertMaterial({ color: 0xf4f0e8 })); bobTop.position.y = 0.08; bobber.add(bobTop);
const fishLine = new THREE.Line(new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(), new THREE.Vector3()]), new THREE.LineBasicMaterial({ color: 0xf2ead8 }));
bobber.visible = fishLine.visible = false; scene.add(bobber, fishLine);
// The rod in hand: Kenney's fishing pole at the lower right of the view while it's held, drawn over the world, the stick
// alone (its hanging line and hook cut off; the toolbar keeps the whole rod); the line leaves from its tip once cast.
const rodTex = new THREE.TextureLoader().load(picUrl(items[0].held)); rodTex.colorSpace = THREE.SRGBColorSpace;
const handRod = new THREE.Mesh(new THREE.PlaneGeometry(0.34, 0.34), new THREE.MeshBasicMaterial({ map: rodTex, transparent: true, alphaTest: 0.1, depthTest: false, depthWrite: false }));
handRod.position.set(0.4, -0.2, -0.6); handRod.renderOrder = 1000; handRod.visible = false;
camera.add(handRod); scene.add(camera);
const ROD_TIP = new THREE.Vector3(0.475, -0.075, -0.6);
function castAt() {
  const o = camera.position, d = new THREE.Vector3(0, 0, -1).applyEuler(camera.rotation), water = blocks.byName.water.id;
  for (let t = 0.5; t < FISH.reach; t += 0.05) {
    const x = Math.floor(o.x + d.x * t), y = Math.floor(o.y + d.y * t), z = Math.floor(o.z + d.z * t), b = world.get(x, y, z);
    if (b === water) { let top = y; while (world.get(x, top + 1, z) === water) top++; return new THREE.Vector3(o.x + d.x * t, top + 0.88, o.z + d.z * t); }
    if (world.solid(x, y, z)) return null;
  }
  return null;
}
let audio = null;
function plop() {
  try {
    audio = audio || new AudioContext();
    const o = audio.createOscillator(), g = audio.createGain(), t = audio.currentTime;
    o.frequency.setValueAtTime(700, t); o.frequency.exponentialRampToValueAtTime(180, t + 0.18);
    g.gain.setValueAtTime(0.25, t); g.gain.exponentialRampToValueAtTime(0.001, t + 0.22);
    o.connect(g).connect(audio.destination); o.start(t); o.stop(t + 0.25);
  } catch (e) {}
}
let toastAt = 0;
function toast(text) { const el = document.getElementById('toast'); el.textContent = text; el.hidden = false; toastAt = performance.now(); }
function landCatch(item, by) {
  bag.push({ item, by: by || 'you', at: Date.now() });
  world.changed.push({ did: 'catch', item, by: by || 'you', at: Date.now() });
  tell({ did: 'catch', item, by: by || 'you' });
  toast(bagLook(item).label + ' (' + bag.filter(c => c.item === item).length + ')');
}
function cast(now = performance.now()) {
  const at = castAt(); if (!at) return false;
  Object.assign(fishing, { on: true, at, phase: 'wait', until: now + FISH.waitMin + Math.random() * (FISH.waitMax - FISH.waitMin) });
  bobber.visible = fishLine.visible = true; fishTick(now); tell({ did: 'cast', by: 'you' });
  return true;
}
// A click: on a bite it hooks the fish; while waiting it reels in; while hooked the fight decides, not the mouse.
function reel(now = performance.now()) {
  if (fishing.phase === 'bite') { hook(now); return; }
  if (fishing.phase === 'fight') return;
  endFishing();
}
function endFishing() { fishing.on = false; fishing.phase = ''; bobber.visible = fishLine.visible = false; fishHud(false); }
function hook(now) {
  Object.assign(fishing, { phase: 'fight', last: now, size: Math.random(), bar: 1, red: 0 });
  turnFish(now); fishing.shown = FISH_SIDES[fishing.dir];
  fishHud(true); drawFishHud();
}
function turnFish(now) {
  const others = Object.keys(FISH_SIDES).filter(d => d !== fishing.dir);
  fishing.dir = others[Math.floor(Math.random() * others.length)];
  fishing.turnAt = now + FISH.turnMin + Math.random() * (FISH.turnMax - FISH.turnMin);
}
// The float stays on open water: the point and a little round it over water with nothing on top.
function floatOnWater(p) {
  const y = Math.round(p.y - 0.88), water = blocks.byName.water.id;
  for (const [ox, oz] of [[0, 0], [0.2, 0], [-0.2, 0], [0, 0.2], [0, -0.2]]) {
    const x = Math.floor(p.x + ox), z = Math.floor(p.z + oz);
    if (world.get(x, y, z) !== water || world.get(x, y + 1, z) !== AIR) return false;
  }
  return true;
}
function fightTick(now) {
  const dt = Math.min(0.1, Math.max(0, (now - fishing.last) / 1000)); fishing.last = now;
  if (now >= fishing.turnAt) turnFish(now);
  const pressed = keys.has('Key' + fishing.dir);
  if (pressed) {
    fishing.bar -= dt / (FISH.drainSmall + fishing.size * (FISH.drainLarge - FISH.drainSmall));
    fishing.red = Math.max(0, fishing.red - dt / FISH.redDown);
  } else fishing.red = Math.min(1, fishing.red + dt / FISH.redUp);
  // The float goes the way the fish pulls, as you'd walk that way, slower while held.
  const f = new THREE.Vector3(-Math.sin(player.yaw), 0, -Math.cos(player.yaw)), s = new THREE.Vector3(-f.z, 0, f.x);
  const way = { W: f, S: f.clone().negate(), D: s, A: s.clone().negate() }[fishing.dir];
  const next = fishing.at.clone().add(way.multiplyScalar((pressed ? FISH.pullHeld : FISH.pull) * dt));
  if (floatOnWater(next) && next.distanceTo(player.pos) < FISH.reach) fishing.at.copy(next);
  // The ring's colour turns round to the new side rather than jumping.
  const d = FISH_SIDES[fishing.dir] - fishing.shown;
  fishing.shown += Math.atan2(Math.sin(d), Math.cos(d)) * Math.min(1, dt * 10);
  if (fishing.bar <= 0) { landCatch('fish', 'you'); endFishing(); return; }
  if (fishing.red >= 1) { toast('Line snapped'); endFishing(); return; }
  drawFishHud();
}
const ringc = document.getElementById('ringc'), ringx = ringc.getContext('2d');
const fishLook = getComputedStyle(document.documentElement);
const ringBlue = new THREE.Color(fishLook.getPropertyValue('--fish-blue').trim() || '#3f8ef0');
const ringRed = new THREE.Color(fishLook.getPropertyValue('--fish-red').trim() || '#e8443a');
const ringRest = '#' + new THREE.Color(fishLook.getPropertyValue('--fish-rest').trim() || '#f4f0e8').getHexString();
document.querySelector('#fishbar i').style.backgroundImage = 'url(' + catches.fish.icon + ')';
function fishHud(show) {
  document.getElementById('fishbar').hidden = document.getElementById('ring').hidden = !show;
  if (show) document.getElementById('ring').style.bottom = (innerHeight - document.getElementById('bars').getBoundingClientRect().top + 14) + 'px';
}
// The ring: white wherever nothing is needed; only the quarter on the side to press shows colour, drawn thicker, blue
// while the fish is held and red spreading out from its middle as the fish gets away, all red when the line snaps.
// The key sits just outside that side.
function drawFishHud() {
  document.querySelector('#fishbar b').style.width = Math.max(0, fishing.bar) * 100 + '%';
  const c = 60, r = 40, n = 96, part = Math.PI / 4, reach = fishing.red * part, soft = 0.15, mix = new THREE.Color();
  ringx.clearRect(0, 0, 120, 120);
  for (let i = 0; i < n; i++) {
    const a0 = i / n * Math.PI * 2, a1 = (i + 1.15) / n * Math.PI * 2, mid = (a0 + a1) / 2;
    const off = Math.abs(Math.atan2(Math.sin(mid - fishing.shown), Math.cos(mid - fishing.shown)));
    if (off > part) { ringx.strokeStyle = ringRest; ringx.lineWidth = 6; }
    else {
      const t = Math.max(0, Math.min(1, (reach - off) / soft + 0.5)) * Math.min(1, fishing.red / 0.08);
      ringx.strokeStyle = '#' + mix.copy(ringBlue).lerp(ringRed, fishing.red >= 1 ? 1 : t).getHexString(); ringx.lineWidth = 10;
    }
    ringx.beginPath(); ringx.arc(c, c, r, a0, a1); ringx.stroke();
  }
  const key = document.getElementById('ringKey'), at = fishing.shown;
  key.textContent = fishing.dir;
  key.style.left = c + Math.cos(at) * (r + 18) + 'px'; key.style.top = c + Math.sin(at) * (r + 18) + 'px';
}
function fishTick(now) {
  if (toastAt && now - toastAt > 1500) { document.getElementById('toast').hidden = true; toastAt = 0; }
  if (!fishing.on) return;
  if (fishing.at.distanceTo(player.pos) > FISH.reach + 8) { if (fishing.phase === 'fight') toast('Got away'); endFishing(); return; }
  const id = heldId();
  if (!(id >= ITEM && itemOf(id).name === 'rod')) { if (fishing.phase === 'fight') toast('Got away'); endFishing(); return; }
  if (fishing.phase === 'wait' && now >= fishing.until) { fishing.phase = 'bite'; fishing.until = now + FISH.bite; plop(); }
  else if (fishing.phase === 'bite' && now >= fishing.until) { fishing.phase = 'wait'; fishing.until = now + FISH.waitMin + Math.random() * (FISH.waitMax - FISH.waitMin); toast('Got away'); }
  else if (fishing.phase === 'fight') { fightTick(now); if (!fishing.on) return; }
  bobber.position.copy(fishing.at); bobber.position.y += fishing.phase === 'bite' ? -0.14 : fishing.phase === 'fight' ? -0.06 + Math.sin(now / 90) * 0.02 : Math.sin(now / 300) * 0.03;
  const tip = camera.position.clone().add(ROD_TIP.clone().applyEuler(camera.rotation));
  fishLine.geometry.setFromPoints([tip, bobber.position.clone().add(new THREE.Vector3(0, 0.1, 0))]);
}

// Input.
addEventListener('keydown', e => {
  if (!painterRoot.hidden) return;
  if (maker.on) { maker.key(e); return; }
  if (blueprinting.on) return;
  if (e.code === 'KeyB' && !e.repeat && document.getElementById('blocks').hidden && quickRoot.hidden) { blueprinting.open(); return; }
  if (!quickRoot.hidden) { if (e.code === 'Escape' || e.code === 'KeyE') { quickRoot.hidden = true; backToGame(); } return; }
  if (e.code === 'Tab') { e.preventDefault(); const show = document.getElementById('blocks').hidden; openBlocks(show); if (!show) backToGame(); return; }
  if (!document.getElementById('blocks').hidden) return;
  keys.add(e.code);
  if (e.code === 'KeyQ') placer.mode(MODES[(MODES.indexOf(state.mode) + 1) % MODES.length]);
  if (e.code === 'KeyR' && !e.repeat) { state.turning = !state.turning; drawBars(); }
  if (e.code === 'KeyZ') placer.undo();
  if (e.code === 'KeyC') placer.redo();
  if (e.code === 'KeyE' && heldId() === TOOL) openQuick();
  if (e.code === 'KeyF' && !e.repeat) editHere();
  if (/^Digit[1-9]$/.test(e.code)) { state.slot = Number(e.code.slice(5)) - 1; drawBars(); }
  if (e.code === 'Digit0') { state.slot = HAND; drawBars(); }
});
addEventListener('keyup', e => keys.delete(e.code));
addEventListener('wheel', e => {
  if (!document.getElementById('blocks').hidden || maker.on || blueprinting.on) return;
  const d = Math.sign(e.deltaY);
  // Turning holds the wheel to the facing until R again.
  if (state.turning && e.shiftKey) {
    const hit = document.pointerLockElement === canvas ? pointAt() : null;
    if (hit) placer.turn(hit.x, hit.y, hit.z, (world.facing.get(hit.x + ',' + hit.y + ',' + hit.z) || 0) + d);
    return;
  }
  if (state.turning) { state.facing = (state.facing + d + WAYS) % WAYS; drawBars(); return; }
  if (e.shiftKey) state.bar = (state.bar + d + 9) % 9; else state.slot = (state.slot + d + 10) % 10;
  drawBars();
}, { passive: true });
canvas.addEventListener('mousedown', () => { if (!document.pointerLockElement && !maker.on && !blueprinting.on) backToGame(); });
// Back to the game when a key or a button closes a window: the mouse is taken again in the same press, which counts as
// the person's own action. Where the browser says no (Esc just used, or the page not in front), a small Paused mark
// shows until a click brings it back.
function backToGame() {
  document.getElementById('dim').hidden = true;
  try {
    const asked = canvas.requestPointerLock();
    if (asked && asked.catch) asked.catch(() => showPaused());
  } catch (e) { showPaused(); }
}
function windowOpen() { return !document.getElementById('blocks').hidden || !painterRoot.hidden || !quickRoot.hidden || maker.on || blueprinting.on; }
function showPaused() { document.getElementById('paused').hidden = !!document.pointerLockElement || windowOpen() || params.has('still'); }
document.addEventListener('pointerlockchange', showPaused);
document.addEventListener('pointerlockerror', showPaused);
// The click-in guard: however the mouse was lost (Esc, Alt+Tab, another window), the click that brings it back only
// brings it back; nothing is placed, cleared, cut or cast until the next one.
let lockedAt = 0;
document.addEventListener('pointerlockchange', () => { if (document.pointerLockElement === canvas) lockedAt = performance.now(); });
addEventListener('blur', showPaused);
addEventListener('mousemove', e => {
  if (document.pointerLockElement !== canvas) return;
  player.yaw -= e.movementX * 0.0025; player.pitch = Math.max(-1.5, Math.min(1.5, player.pitch - e.movementY * 0.0025));
});
addEventListener('mousedown', e => {
  if (document.pointerLockElement !== canvas || performance.now() - lockedAt < 100) return;
  if (e.button === 1) e.preventDefault();
  act(e.button);
});
// A click: 0 left, 1 middle, 2 right, at what the crosshair points at.
function act(button) {
  const e = { button };
  if (button === 1) {
    // The colour bits tool takes the colour pointed at; any other tool keeps its slot, so nothing is added to the bar.
    const inHand = heldId();
    if (inHand === TOOL) { const hit = pointAt(); const c = hit ? colourAt(hit) : null; if (c !== null) quick.opts.picked(c); return; }
    if (inHand >= ITEM && itemOf(inHand).name === 'wand') { const near = pointAt(3), b = near && !world.bits.has(near.x + ',' + near.y + ',' + near.z) ? world.get(near.x, near.y, near.z) : AIR; if (b !== AIR && blocks.list[b].faces) placer.wandBlock(blocks.list[b].name); return; }
    if (inHand >= ITEM && itemOf(inHand).folder === 'Tools') return;
    const near = pointAt(3);
    if (!near) { state.slot = HAND; drawBars(); return; }
    placer.copy(near.x, near.y, near.z); return;
  }
  const inHand = heldId();
  // The rod: right click casts; any click while the line is in reels it.
  if (inHand >= ITEM && itemOf(inHand).name === 'rod' && fishing.on) { reel(); return; }
  // The wand: left held clears, right held builds, over the rectangle of whole blocks dragged out on the face pressed.
  if (inHand >= ITEM && itemOf(inHand).name === 'wand') { const hit = pointAt(); if (hit && (button === 0 || button === 2)) bitDragStart(hit, button === 0, true); return; }
  // A left press in Block mode starts wearing what it points at; what clears at once goes now.
  if (button === 0 && inHand !== TOOL) { holdBreak.on = true; const hit = pointAt(); if (hit) wearCell(hit.x, hit.y, hit.z, heldName(inHand), 0, 'you'); return; }
  if (inHand === EMPTY) return;
  if (inHand >= ITEM && itemOf(inHand).name === 'rod') { if (button === 2) cast(); return; }
  const hit = pointAt(); if (!hit) return;
  const id = heldId();
  if (id >= ITEM && itemOf(id).bp) { if (e.button === 2) layBlueprint(itemOf(id).bp, blueprintSpot(itemOf(id).bp, hit), 'you'); return; }
  if (id >= ITEM) return;
  if ((state.mode === 'flat' || state.mode === 'down') && id >= 0 && e.button === 2) {
    if (hit.from) placer.fillWith(state.mode, hit.from[0], hit.from[1], hit.from[2], blocks.list[id].name);
    return;
  }
  if (id !== TOOL) {
    if (e.button === 0) placer.clear(hit.x, hit.y, hit.z);
    else if (e.button === 2 && hit.from) {
      const [x, y, z] = hit.from;
      if (inPlayer(x, y, z, 1)) return;
      if (id <= -2) placer.fill(x, y, z, turnGrid(pieceOf(id).grid, state.facing));
      else record([[x, y, z], [x, y - 1, z]], () => placer.place(x, y, z, blocks.list[id].name) && (!state.facing || placer.turn(x, y, z, state.facing)));
    }
  } else if (id === TOOL && state.drag && (e.button === 0 || e.button === 2)) bitDragStart(hit, e.button === 0);
  else {
    // 1/16 builds as whole blocks do, a sixteenth the size: left takes away the bit pointed at (cutting into a whole
    // block), right adds one against the face pointed at.
    if (e.button === 0) { const c = cellOfBit(hit.bit), l = localOfBit(hit.bit); placer.bit(c[0], c[1], c[2], l[0], l[1], l[2], null); }
    else if (e.button === 2 && hit.before) {
      const c = cellOfBit(hit.before), l = localOfBit(hit.before);
      if (inPlayer(hit.before[0] / BITS, hit.before[1] / BITS, hit.before[2] / BITS, 1 / BITS)) return;
      placer.bit(c[0], c[1], c[2], l[0], l[1], l[2], colourFor(id, l[0], l[1], l[2]));
    }
  }
}
addEventListener('contextmenu', e => e.preventDefault());

// Resizing the canvas clears it, so a still frame is drawn again after.
function size() { const w = innerWidth, h = innerHeight; renderer.setSize(w, h, false); camera.aspect = w / h; camera.updateProjectionMatrix(); if (params.has('still')) renderer.render(scene, camera); }
addEventListener('resize', size); size();

// A straight flight for a measure: on at a speed in blocks a second along where the player looks, a height over the
// ground; each frame's time kept until it stops.
const flight = { on: false, speed: 0, up: 0, times: [] };
function fly(dt, took) {
  player.pos.x -= Math.sin(player.yaw) * flight.speed * dt; player.pos.z -= Math.cos(player.yaw) * flight.speed * dt;
  player.pos.y = Math.max(world.column(Math.floor(player.pos.x), Math.floor(player.pos.z)).top, SEA) + 1 + flight.up;
  player.vel.set(0, 0, 0); flight.times.push(took);
  camera.position.set(player.pos.x, player.pos.y + 1.6, player.pos.z); camera.rotation.set(player.pitch, player.yaw, 0, 'YXZ');
}
// One frame clock: drawn only while visible, so a hidden window costs nothing.
let last = performance.now(), mapAt = 0;
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000), took = now - last; last = now;
  if (!document.hidden) {
    if (flight.on) fly(dt, took); else move(dt); holdTick(dt); wearTick(dt); herTick(dt); simFrame(dt); maker.tick(dt); blueprinting.tick(); saysTick(); keepChunks(); aim(); fishTick(now);
    if (now - mapAt > 500) { drawMap(); mapAt = now; }
    renderer.render(scene, camera);
    held.quaternion.slerp(heldWant, Math.min(1, dt * 10)); heldRenderer.render(heldScene, heldCam);
  }
  requestAnimationFrame(frame);
}
chunksReset();
keepChunks(true); drawBars(); move(0); drawMap();
if (params.has('still')) {
  // A still frame from a chosen place: x and z, up above the ground, and the blocks window open with ?tab.
  if (params.has('x')) { Object.assign(player.pos, world.spawn(Number(params.get('x')), Number(params.get('z') || 0))); player.pos.y += Number(params.get('up') || 0); keepChunks(true); }
  if (params.has('bp')) enterBlueprint(params.get('bp'));
  if (!params.has('bp') || params.has('yaw')) { player.yaw = Number(params.get('yaw') || 0.6); player.pitch = Number(params.get('pitch') || -0.25); }
  move(0);
  if (params.has('fish')) { placer.pick(0, 7); cast(); }
  // A still of the fight: ?fight=<key>&red=<0 to 1>&bar=<0 to 1>.
  if (params.has('fight') && fishing.on) {
    hook(performance.now());
    fishing.dir = (params.get('fight') || 'D').toUpperCase(); fishing.shown = FISH_SIDES[fishing.dir] ?? 0;
    fishing.red = Number(params.get('red') || 0); fishing.bar = Number(params.get('bar') || 0.7);
    fishTick(performance.now() + 1); drawFishHud();
  }
  // Named blocks in a row two ahead of where she stands, each turned by ?facing: ?row=rock,fence_wood&facing=1.
  if (params.has('row')) {
    const bx = Math.floor(player.pos.x), bz = Math.floor(player.pos.z) - 3, by = Math.floor(player.pos.y);
    params.get('row').split(',').forEach((name, i) => { if (placer.place(bx - 3 + i, by, bz, name, 'her')) placer.turn(bx - 3 + i, by, bz, Number(params.get('facing') || 0), 'her'); });
  }
  // ?mirror=x|z|y stands a mirror in the middle of ?row's cells; ?bitmirror=x|z|y one at a bit, with bits either side.
  if (params.has('mirror')) showMirror('you', { x: Math.floor(player.pos.x), y: Math.floor(player.pos.y), z: Math.floor(player.pos.z) - 3, axis: params.get('mirror') });
  if (params.has('bitmirror')) {
    const cx = Math.floor(player.pos.x), cy = Math.floor(player.pos.y), cz = Math.floor(player.pos.z) - 1;
    state.slot = HAND; drawBars();
    for (const [bx, by, bz, c] of [[3, 0, 8, 0xe0466c], [4, 1, 8, 0xe0466c], [5, 2, 8, 0xe5a93a], [5, 0, 7, 0x3f8ef0]]) for (const x of [bx, 2 * 8 - bx]) placer.bit(cx, cy, cz, x, by, bz, c, 'you');
    showMirror('you', { bit: [cx * BITS + 8, cy * BITS + 1, cz * BITS + 8], axis: params.get('bitmirror') });
  }
  if (params.has('turn')) { state.turning = true; state.facing = Number(params.get('turn')) || 0; drawBars(); }
  if (params.has('mode')) placer.mode(params.get('mode'));
  // ?hold=<block> puts that block in hand, its ghost on the cell looked at; a blueprint's name holds the blueprint below.
  if (params.has('hold') && blocks.byName[params.get('hold')]) { setHeld(blocks.byName[params.get('hold')].id); drawBars(); heldShow(); }
  aim();
  // ?tab=saves&kind=blueprints opens Saves on that list; ?bp=<name> stands in that blueprint's world.
  if (params.has('folder')) state.folder = params.get('folder');
  if (params.has('hold')) readFile('blueprints', params.get('hold'), data => { if (data) { setHeld(blueprintItem(data)); drawBars(); aim(); } });
  if (params.get('tab') === 'saves') { state.tab = 'saves'; state.saveKind = params.get('kind') || 'worlds'; }
  if (params.has('tab')) setTimeout(() => openBlocks(true), 200);
  setTimeout(() => { size(); window.ready = true; }, 300);
} else requestAnimationFrame(frame);
if (params.has('painter')) setTimeout(() => openPainter(), 400);
tell({ did: 'open', seed: world.seed });
// Saved to the host a little after each change, and on leaving: the seed and what was changed, never the whole world.
let saveAt = 0, savedCount = 0;
setInterval(() => { if (!bpWorld.on && world.changed.length !== savedCount && Date.now() - saveAt > 5000) { saveAt = Date.now(); savedCount = world.changed.length; tell({ did: 'save world', world: placer.save() }); } }, 2000);
addEventListener('beforeunload', () => { if (bpWorld.on) saveBlueprint(); tell({ did: 'save world', world: bpWorld.on ? bpWorld.outside.world : placer.save() }); });
for (const t of document.querySelectorAll('#blockTabs span')) t.onclick = () => {
  state.tab = t.dataset.tab;
  if (state.tab === 'all') state.folder = 'All'; else if (state.tab === 'mine') state.folder = 'My blocks'; else if (state.tab === 'hers') state.folder = 'Hers';
  if (state.tab === 'saves') listFiles();
  openBlocks(true);
};
listFiles();

// Its own check, run with ?selftest: place, carve, paint, save and load again, as her calls do them; then 1/16 cutting
// and building, copying, turning, and a swim (in, up, out over a one-block bank).
// window.placerSelfTest() runs it on demand (the host's check) and gives the same line back.
function selfTest() {
  const wrong = [], p = world.spawn(20, 20), x = 20, y = Math.floor(p.y) + 1, z = 20;
  if (!placer.place(x, y, z, 'brick', 'her') || world.get(x, y, z) !== blocks.byName.brick.id) wrong.push('place');
  const gx = 22, gy = world.spawn(gx, 20).y; world.set(gx, gy - 1, 20, blocks.byName.grass.id); placer.place(gx, gy, 20, 'planks', 'her');
  if (world.get(gx, gy - 1, 20) !== blocks.byName.dirt.id) wrong.push('grass under a block');
  if (!placer.bit(x + 1, y, z, 3, 4, 5, 0xe0466c, 'her') || !world.bits.has((x + 1) + ',' + y + ',' + z)) wrong.push('bit');
  const pix = {}; for (const s of ['top', 'under', 'right', 'left', 'front', 'back']) pix[s] = new Array(256).fill(0x2fc4d8);
  const named = placer.paint({ name: 'block_selftest', label: 'Self test', use: 'Seat', pixels: pix }, 'her');
  if (!blocks.byName[named] || blocks.byName[named].folder !== 'Hers') wrong.push('paint');
  if (!placer.place(x, y + 1, z, named, 'her')) wrong.push('place painted');
  const data = placer.save();
  placer.clear(x, y, z, 'her');
  placer.load(data);
  if (world.get(x, y, z) !== blocks.byName.brick.id || !world.bits.has((x + 1) + ',' + y + ',' + z) || world.get(x, y + 1, z) !== blocks.byName[named].id) wrong.push('save and load');
  if (world.changed.length && world.changed.some(c => c.by !== 'her' && c.by !== 'you')) wrong.push('who');
  // 1/16: a bit cut out of a whole block leaves the rest as bits; one added beside it; walking into its hole.
  const cx = 26, cy = y + 20, cz = 20, first = bars[0][0];
  placer.place(cx, cy, cz, 'stone', 'her'); placer.bit(cx, cy, cz, 0, 15, 0, null, 'her');
  const cut = world.bits.get(cx + ',' + cy + ',' + cz);
  if (world.get(cx, cy, cz) !== AIR || !cut || cut[bitAt(0, 15, 0)] || cut.filter(v => v).length !== 4095) wrong.push('cut a whole block');
  if (!placer.bit(cx + 1, cy, cz, 0, 0, 0, 0x2fc4d8, 'her') || !world.bits.has((cx + 1) + ',' + cy + ',' + cz)) wrong.push('bit beside');
  // The crosshair finds the bit, not the cell: looking down at the cut corner from above hits the bit under it.
  Object.assign(camera.position, { x: cx + 0.5 / BITS, y: cy + 1.5, z: cz + 0.5 / BITS }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ');
  const seen = pointAt();
  if (!seen || seen.bit[1] !== cy * BITS + 14 || !seen.before || seen.before[1] !== cy * BITS + 15) wrong.push('point at a bit');
  // Copy, bits and all, and place the piece turned.
  if (placer.copy(cx, cy, cz, 'her') !== 'bits' || bars[state.bar][state.slot] > -2) wrong.push('copy bits');
  placer.facing(1);
  if (!placer.fill(cx, cy + 2, cz, Array.from(turnGrid(pieceOf(bars[state.bar][state.slot]).grid, state.facing)), 'her')) wrong.push('place a piece');
  const turned = world.bits.get(cx + ',' + (cy + 2) + ',' + cz);
  if (!turned || turned[bitAt(0, 15, 15)] || !turned[bitAt(0, 15, 0)]) wrong.push('piece turned');
  placer.place(cx, cy + 4, cz, 'log', 'her');
  if (!placer.turn(cx, cy + 4, cz, 1, 'her')) wrong.push('turn');
  const kept = placer.save(); placer.load(kept);
  if ((world.facing.get(cx + ',' + (cy + 4) + ',' + cz) || 0) !== 1) wrong.push('turn kept');
  placer.facing(0); bars[0][0] = first; placer.pick(0, 0);
  // Undo and redo: a block placed, undone and redone; a cut block cleared whole in Block mode and brought back by undo;
  // a bit cut out of a whole block undone back to the whole block.
  const ux = 30, uy = y + 20, uz = 20, cellU = ux + ',' + uy + ',' + uz;
  placer.place(ux, uy, uz, 'brick', 'her');
  placer.undo('her');
  if (world.get(ux, uy, uz) !== AIR) wrong.push('undo a place');
  placer.redo('her');
  if (world.get(ux, uy, uz) !== blocks.byName.brick.id) wrong.push('redo a place');
  placer.bit(ux, uy, uz, 5, 5, 0, null, 'her');
  if (!world.bits.has(cellU)) wrong.push('cut before undo');
  placer.undo('her');
  if (world.get(ux, uy, uz) !== blocks.byName.brick.id || world.bits.has(cellU)) wrong.push('undo a cut back to the whole block');
  placer.redo('her');
  placer.clear(ux, uy, uz, 'her');
  if (world.bits.has(cellU) || world.get(ux, uy, uz) !== AIR) wrong.push('clear a cut block whole');
  placer.undo('her');
  const back = world.bits.get(cellU);
  if (!back || back.filter(v => v).length !== 4095) wrong.push('undo the clear of a cut block');
  // A cell of bits turned as one block: the cut corner goes round with it, and turning back puts it back.
  placer.turn(ux, uy, uz, 1, 'her');
  const turnedCell = world.bits.get(cellU);
  if (!turnedCell || turnedCell[bitAt(5, 5, 0)] === 0 || turnedCell[bitAt(0, 5, 10)] !== 0) wrong.push('turn a cell of bits');
  placer.turn(ux, uy, uz, 0, 'her');
  if (world.bits.get(cellU)[bitAt(5, 5, 0)] !== 0) wrong.push('turn a cell of bits back');
  // A chiseled block copied, placed, cleared with a Block mode left click, and brought back by Z.
  const keep = bars[0][0];
  placer.copy(ux, uy, uz, 'her');
  const px = ux + 2, cellP = px + ',' + uy + ',' + uz;
  if (!placer.fill(px, uy, uz, Array.from(turnGrid(pieceOf(bars[0][0]).grid, 0)), 'her') || !world.bits.has(cellP)) wrong.push('place a copied chiseled block');
  placer.clear(px, uy, uz, 'her');
  if (world.bits.has(cellP)) wrong.push('clear a copied chiseled block');
  placer.undo('her');
  if (!world.bits.has(cellP) || world.bits.get(cellP).filter(v => v).length !== 4095) wrong.push('Z brings a copied chiseled block back');
  bars[0][0] = keep; placer.pick(0, 0);
  // What grows follows the ground: across a few thousand columns, a cactus only on red sand, trees, mushrooms, grasses and
  // wheat only on grass, nothing on snow, ice or sand.
  let misgrown = 0, swept = 0;
  for (let gx = -1500; gx < 1500; gx += 47) for (let gz = -1500; gz < 1500; gz += 47) {
    const col = world.column(gx, gz); swept++;
    const on = col.grows ? col.grows.block : null;
    if (on === 'cactus' && col.skin !== 'redsand') misgrown++;
    else if (on && on !== 'cactus' && col.skin !== 'grass') misgrown++;
    if (col.tree && (col.skin !== 'dirt' || col.top >= SNOW)) misgrown++;
    if (col.dry && col.top >= SNOW - 3) misgrown++;
  }
  if (misgrown) wrong.push('plants on the wrong ground (' + misgrown + ' of ' + swept + ' columns)');


  // Breaking (759): held, never a click; stages at their shares of the time; healing back to the stage only; bark off a
  // log; grass to dirt halfway and grown back; a blast pushing stages; what drops never changing with the stage.
  for (const w of breakChecks(120, y + 30, 120)) wrong.push('breaking: ' + w);
  // Saves (686 A), kept in the page's test storage: a map saved by name and loaded back; a version 2 save's numbers
  // after the blocks added since read as the same blocks; the blueprint world's floor unbreakable; a blueprint built,
  // saved, left, placed turned as one object and taken back with one Z.
  testing = true;
  try { localStorage.removeItem('placer.testFiles'); } catch (e) {}
  const svx = 26, svy = world.spawn(26, 20).y, svz = 20;
  placer.place(svx, svy, svz, 'cobble', 'her'); placer.place(svx, svy + 1, svz, named, 'her');
  saveMap('Self test map');
  placer.clear(svx, svy, svz, 'her');
  loadMap('Self test map');
  if (world.get(svx, svy, svz) !== blocks.byName.cobble.id || mapName !== 'Self test map') wrong.push('save a map and load it');
  const old2 = world.save(), mine = blocks.byName[named].id;
  old2.version = 2; delete old2.names; old2.edits = old2.edits.map(([k, i, b]) => [k, i, b >= blocks.byName.leaves_solid.id ? b - 4 : b]);
  const v2 = new World(old2.seed, blocks); v2.load(old2);
  if (v2.get(svx, svy + 1, svz) !== mine || v2.get(svx, svy, svz) !== blocks.byName.cobble.id) wrong.push('a version 2 save read by its old numbers');
  const keepYaw = player.yaw;
  enterBlueprint('Self test blueprint');
  if (!world.flat || !bpWorld.on) wrong.push('enter the blueprint world');
  placer.clear(0, FLOOR, 0, 'her'); placer.bit(1, FLOOR, 1, 2, 2, 2, null, 'her');
  if (world.get(0, FLOOR, 0) !== blocks.byName.bp_floor.id || world.bits.has('1,' + FLOOR + ',1')) wrong.push('the blueprint floor unbreakable');
  placer.place(0, FLOOR + 1, 0, 'brick', 'her'); placer.place(1, FLOOR + 1, 0, 'log', 'her'); placer.turn(1, FLOOR + 1, 0, 1, 'her');
  placer.bit(0, FLOOR + 2, 0, 3, 3, 3, 0xe0466c, 'her');
  const svBp = saveBlueprint();
  if (!svBp || svBp.size.join() !== '2,2,1' || svBp.cells.length !== 2 || svBp.bits.length !== 1) wrong.push('save a blueprint (' + (svBp ? svBp.size.join('x') : 'none') + ')');
  const boxName = placer.blueprintFrom('Self test box', 1, FLOOR, 0, 0, FLOOR + 3, 0, 'Bed');
  const boxItem = items.find(it => it.bp && it.label === 'Self test box');
  if (boxName !== 'Self test box' || !boxItem || boxItem.bp.size.join() !== '2,2,1' || boxItem.bp.kind !== 'Bed' || boxItem.bp.cells.length !== 2 || boxItem.bp.bits.length !== 1
    || placer.blueprintFrom('Self test empty', 5, FLOOR + 5, 5, 6, FLOOR + 6, 6) !== null || placer.blueprintFrom('Self test huge', 0, 0, 0, 99, 99, 99) !== null) wrong.push('save a box as a blueprint');
  const shownWorld = world, shownChanged = world.changed.length, corner = placer.herPractice('Self test practice');
  const placedOk = placer.herPlace(corner.x, corner.y, corner.z, 'planks', 'her') && placer.herPlace(corner.x, corner.y + 1, corner.z, 'planks', 'her');
  const refused = placer.herPlace(corner.x, corner.y, corner.z, 'planks', 'her') || placer.herPlace(0, FLOOR, 0, 'planks', 'her') || placer.herPlace(99, corner.y, 0, 'planks', 'her');
  const tried = placer.herSave('Self test practice', 'Practice', 'her'), tryItem = items.find(it => it.bp && it.label === 'Self test practice');
  if (world !== shownWorld || !placedOk || refused || tried !== 'Self test practice' || !tryItem || tryItem.bp.kind !== 'Practice' || tryItem.bp.size.join() !== '1,2,1' || world.changed.length !== shownChanged)
    wrong.push('her practice plot, built and saved out of sight');
  leaveBlueprint();
  if (world.flat || bpWorld.on || world.get(svx, svy, svz) !== blocks.byName.cobble.id || player.yaw !== keepYaw) wrong.push('leave the blueprint world back to the map');
  if (svBp) {
    const gh = bpGhost(svBp, 1);
    if (gh.children.length !== 3 || gh.children.filter(m => m.isInstancedMesh).reduce((n, m) => n + m.count, 0) !== 2) wrong.push('a blueprint in hand shows its build as a ghost');
    const keepFacing = state.facing; state.facing = 1;
    const svAt = blueprintSpot(svBp, { x: svx, y: svy + 1, z: svz });
    layBlueprint(svBp, svAt, 'her');
    const logAt = [0, 1].map(dx => [svAt.ox, svAt.oy, svAt.oz + dx]).find(([a, b, c]) => world.get(a, b, c) === blocks.byName.log.id);
    if (svAt.W !== 1 || svAt.D !== 2 || !logAt || (world.facing.get(logAt.join(',')) || 0) !== TURNED[1][1] || !world.bits.has(svAt.ox + ',' + (svAt.oy + 1) + ',' + (logAt[2] === svAt.oz ? svAt.oz + 1 : svAt.oz))) wrong.push('place a blueprint turned');
    placer.undo('her');
    if (world.get(svAt.ox, svAt.oy, svAt.oz) !== AIR || world.get(svAt.ox, svAt.oy, svAt.oz + 1) !== AIR) wrong.push('Z takes a placed blueprint back whole');
    state.facing = keepFacing;
  }
  // A plant's ghost, fill ghost and the one in hand are its two crossed pictures, never a box; a block's stay a box.
  const crossed = g => g.type !== 'BoxGeometry' && g.attributes.position.count === 8 && g.index.count === 12;
  const mush = blocks.byName.mushroom_red || blocks.list.find(b => b.plant && !b.flat);
  if (mush) {
    showFillGhost(mush.id, [[0, FLOOR + 1, 0]]);
    if (!crossed(ghostOf(mush.id).geometry) || !crossed(fillGhost.geometry) || !crossed(heldMesh(mush.id).geometry)) wrong.push("a plant's ghost is two crossed pictures");
    fillGhost.visible = false;
  }
  if (ghostOf(blocks.byName.brick.id).geometry.type !== 'BoxGeometry') wrong.push("a block's ghost is a box");
  testing = false;
  try { localStorage.removeItem('placer.testFiles'); } catch (e) {}
  // A picture with see-through pixels on a block drawn solid shows them black: each one needs a flag that cuts them out.
  const black = blocks.list.filter(b => b.faces && (b.files || KENNEY[b.name]) && !(b.plant || b.cutout || b.alpha || b.liquid || b.marker) && ['top', 'side', 'bottom'].some(part => {
    const d = b.faces[part].getContext('2d').getImageData(0, 0, 64, 64).data;
    let clear = 0; for (let i = 3; i < d.length; i += 4) if (d[i] < 128) clear++;
    return clear > 40;
  }));
  if (black.length) wrong.push('see-through pictures drawn solid: ' + black.map(b => b.name).join(' '));
  // The oven's front on one side only: its other five faces a different picture.
  const ov = blocks.byName.oven.id;
  if (['top', 'under', 'right', 'left', 'back'].some(s => slot[ov + s] === slot[ov + 'front'])) wrong.push('the oven shows its front on more than one side');
  // Digging 100 down: the pieces around still draw and the minimap still reads the level (it stopped below 0 once).
  const hx = 8, hz = 8, hTop = world.column(hx, hz).top;
  for (let d = 0; d <= 100; d++) world.set(hx, hTop - d, hz, AIR);
  Object.assign(player.pos, { x: hx + 0.5, y: hTop - 100, z: hz + 0.5 }); player.vel.set(0, 0, 0); move(0); keepChunks(true); drawMap();
  const deepCy = Math.floor(player.pos.y / CHUNK);
  if (![...meshes.entries()].some(([k, list]) => Number(k.split(',')[1]) === deepCy && list.length)) wrong.push('no world drawn 100 down');
  const deepMap = mapc.getImageData(0, 0, 122, 122).data;
  let lit = 0; for (let i = 0; i < deepMap.length; i += 4) if (deepMap[i] + deepMap[i + 1] + deepMap[i + 2] > 96) lit++;
  if (lit < 1000) wrong.push('the minimap went blank 100 down (' + lit + ' pixels lit)');
  if (Math.abs(player.pos.y - (hTop - 100)) > 1.5) wrong.push('sent back while 100 down');
  // Turning through all 24 ways: every way different, and a log's ring end (its top) pointing each of the six ways.
  const ways = new Set(), ends = new Set();
  for (let w = 0; w < WAYS; w++) { ways.add([0, 1, 2].map(a => TURNS[w]([a === 0 ? 1 : 0, a === 1 ? 1 : 0, a === 2 ? 1 : 0]).join(',')).join('|')); ends.add(TURNS[w]([0, 1, 0]).join(',')); }
  if (ways.size !== 24 || ends.size !== 6) wrong.push('turning reaches ' + ways.size + ' ways and ' + ends.size + ' ring ends');
  const lx = 34, ly = y + 20, lz = 20;
  placer.place(lx, ly, lz, 'log', 'her');
  const logEnds = new Set();
  for (let w = 0; w < WAYS; w++) { placer.turn(lx, ly, lz, w, 'her'); logEnds.add(TURNS[world.facing.get(lx + ',' + ly + ',' + lz) || 0]([0, 1, 0]).join(',')); }
  if (logEnds.size !== 6) wrong.push('a placed log turned through 24 shows its ring end ' + logEnds.size + ' ways');
  // The minimap far down too: 200, 500 and 1,000 below the ground.
  for (const deep of [200, 500, 1000]) {
    for (let d = 101; d <= deep; d++) world.set(hx, hTop - d, hz, AIR);
    Object.assign(player.pos, { x: hx + 0.5, y: hTop - deep, z: hz + 0.5 }); player.vel.set(0, 0, 0); player.safe = player.pos.clone(); move(0); keepChunks(true); drawMap();
    if (Math.abs(player.pos.y - (hTop - deep)) > 1.5) wrong.push('sent back ' + deep + ' down');
    const pic = mapc.getImageData(0, 0, 122, 122).data;
    let on = 0; for (let i = 0; i < pic.length; i += 4) if (pic[i] + pic[i + 1] + pic[i + 2] > 96) on++;
    if (on < 1000 || ![...meshes.entries()].some(([k, list]) => Number(k.split(',')[1]) === Math.floor(player.pos.y / CHUNK) && list.length)) wrong.push('the world or minimap ' + deep + ' down (' + on + ' lit)');
  }
  // The empty hand: middle click into the air takes it; holding it, clicks place and clear nothing and nothing shows; a
  // middle click on a block within reach copies it into the last slot used.
  const ex = 40, ey = y + 30, ez = 20;
  placer.place(ex, ey, ez, 'brick', 'her');
  placer.pick(0, 3);
  Object.assign(camera.position, { x: ex + 0.5, y: ey + 20, z: ez + 0.5 }); camera.rotation.set(Math.PI / 2, 0, 0, 'YXZ');
  act(1);
  if (state.slot !== HAND || heldId() !== EMPTY) wrong.push('middle click into the air takes the empty hand');
  Object.assign(camera.position, { x: ex + 0.5, y: ey + 2.5, z: ez + 0.5 }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ');
  const emptyBefore = world.changed.length;
  act(2); act(0); aim();
  if (world.changed.length !== emptyBefore || world.get(ex, ey, ez) !== blocks.byName.brick.id) wrong.push('the empty hand placed or cleared');
  if (ghostShown || ghostBit.visible || outline.visible) wrong.push('the empty hand showed a ghost or an outline');
  act(1);
  if (state.slot !== 3 || bars[0][3] !== blocks.byName.brick.id) wrong.push('middle click on a block within reach copies it');
  placer.pick(0, 0);
  // Level markers: drawn and pointed at only while one is in hand; hidden otherwise, still in the world.
  const mx = 200, my = y + 30, mz = 200, markerCell = [Math.floor(mx / CHUNK), Math.floor(my / CHUNK), Math.floor(mz / CHUNK)].join(',');
  bars[0][1] = blocks.byName.level.id; placer.pick(0, 1);
  placer.place(mx, my, mz, 'level', 'her');
  Object.assign(camera.position, { x: mx + 0.5, y: my + 2.5, z: mz + 0.5 }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ');
  const seenHeld = pointAt(), drawnHeld = (meshes.get(markerCell) || []).length;
  placer.pick(0, 0);
  const seenNot = pointAt(), drawnNot = (meshes.get(markerCell) || []).length;
  if (!seenHeld || seenHeld.y !== my || !drawnHeld) wrong.push('a level marker in hand shows and is pointed at');
  if ((seenNot && seenNot.y === my) || drawnNot || world.get(mx, my, mz) !== blocks.byName.level.id) wrong.push('a level marker hides when not in hand and stays in the world');
  bars[0][1] = blocks.byName[order[1]].id;
  // Water: passed through unless water is in hand; with it, the crosshair finds water and a left click clears it.
  const wx = 210, wy = y + 30, wz = 210, waterId = blocks.byName.water.id;
  world.set(wx, wy, wz, waterId);
  Object.assign(camera.position, { x: wx + 0.5, y: wy + 2.5, z: wz + 0.5 }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ');
  const throughWater = pointAt();
  bars[0][1] = waterId; placer.pick(0, 1);
  const onWater = pointAt();
  act(0);
  if ((throughWater && throughWater.y === wy) || !onWater || onWater.y !== wy || world.get(wx, wy, wz) !== AIR) wrong.push('water is found and cleared only with water in hand');
  bars[0][1] = blocks.byName[order[1]].id; placer.pick(0, 0);
  // Fills, for any block: a closed hole at one level filled in one step and undone in one; one open to the world fills
  // nothing; down fills to the next block; Q steps through all four; the colour bits tool is in Tools.
  const qx = 300, qy = y + 40, qz = 300, stoneId = blocks.byName.stone.id;
  for (let ax = -1; ax <= 3; ax++) for (let az = -1; az <= 3; az++) { world.set(qx + ax, qy - 1, qz + az, stoneId); if (ax < 0 || az < 0 || ax > 2 || az > 2) world.set(qx + ax, qy, qz + az, stoneId); }
  const filled = placer.fillWith('flat', qx, qy, qz, 'water', 'her');
  let wet = 0; for (let ax = 0; ax <= 2; ax++) for (let az = 0; az <= 2; az++) if (world.get(qx + ax, qy, qz + az) === blocks.byName.water.id) wet++;
  if (filled !== 9 || wet !== 9) wrong.push('flat fill of a closed hole (' + filled + ', ' + wet + ')');
  placer.undo('her');
  let dry = 0; for (let ax = 0; ax <= 2; ax++) for (let az = 0; az <= 2; az++) if (world.get(qx + ax, qy, qz + az) === AIR) dry++;
  if (dry !== 9) wrong.push('flat fill undone in one step');
  world.set(qx + 3, qy, qz + 1, AIR);
  if (placer.fillWith('flat', qx, qy, qz, 'brick', 'her') !== 0) wrong.push('a hole open to the world filled');
  if (placer.fillWith('down', qx + 1, qy + 5, qz + 1, 'brick', 'her') !== 6 || world.get(qx + 1, qy, qz + 1) !== blocks.byName.brick.id) wrong.push('fill down to the next block');
  placer.mode('block'); const qSeen = [];
  for (let i = 0; i < 3; i++) { dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyQ' })); dispatchEvent(new KeyboardEvent('keyup', { code: 'KeyQ' })); qSeen.push(state.mode); }
  if (qSeen.join(',') !== 'flat,down,block') wrong.push('Q through three modes: ' + qSeen.join(','));
  if (placer.mode('bit') !== 'block' || document.querySelector('#mode [data-mode="bit"]')) wrong.push('no 1/16 mode left in the bar or by a call');
  state.folder = 'Tools'; openBlocks(true);
  const toolTile = [...document.querySelectorAll('#blockGrid div span')].some(sp => sp.textContent === 'Colour bits tool');
  openBlocks(false); state.folder = 'All';
  if (!toolTile) wrong.push('the colour bits tool in Tools');
  // The click-in guard: clicks while the mouse is out never act; Tab opens the blocks window and Tab closes it again.
  const changedBefore = world.changed.length;
  dispatchEvent(new MouseEvent('mousedown', { button: 2 })); dispatchEvent(new MouseEvent('mousedown', { button: 0 }));
  if (world.changed.length !== changedBefore) wrong.push('a click while the mouse was out acted');
  dispatchEvent(new KeyboardEvent('keydown', { code: 'Tab' }));
  const tabOpened = !document.getElementById('blocks').hidden;
  dispatchEvent(new KeyboardEvent('keydown', { code: 'Tab' }));
  if (!tabOpened || !document.getElementById('blocks').hidden || !document.getElementById('dim').hidden) wrong.push('Tab opens and closes the blocks window');
  // A swim, in a pool up in the air: water two deep, walls round it, a bank one block above the water.
  const sx = 40, sy = 200, sz = 0, stone = blocks.byName.stone.id, water = blocks.byName.water.id;
  for (let px = -2; px <= 7; px++) for (let pz = -2; pz <= 2; pz++) for (let py = sy; py <= sy + 8; py++) {
    const edge = py === sy || Math.abs(pz) === 2 || px === -2 || px === 7;
    world.set(sx + px, py, sz + pz, edge && py <= sy + 7 ? stone : px >= 4 && py <= sy + 3 ? stone : px < 4 && py <= sy + 2 ? water : AIR);
  }
  physics.on = true; keys.clear(); player.vel.set(0, 0, 0); player.yaw = -Math.PI / 2; player.pitch = 0;
  Object.assign(player.pos, { x: sx + 1.5, y: sy + 1.6, z: sz + 0.5 });
  const run = (secs, ...held) => { keys.clear(); for (const k of held) keys.add(k); for (let i = 0; i < secs * 20; i++) move(0.05); keys.clear(); };
  run(0.5);
  if (!(player.pos.y < sy + 1.6 && player.pos.y > sy + 1.1)) wrong.push('sink slowly (' + player.pos.y.toFixed(2) + ')');
  run(1.5, 'Space');
  if (!(player.pos.y > sy + 2.4)) wrong.push('rise (' + player.pos.y.toFixed(2) + ')');
  run(3, 'KeyW', 'Space'); run(1.5);
  if (!(player.pos.x > sx + 4 && player.pos.y >= sy + 4 && player.ground)) wrong.push('climb out (' + player.pos.x.toFixed(2) + ', ' + player.pos.y.toFixed(2) + ')');
  // Bits by the mouse with the colour bits tool: three in a row on the floor ahead, one taken away, then walking on over them.
  const fy = 230, fx = 60;
  for (let px = -1; px <= 8; px++) for (let pz = -2; pz <= 2; pz++) for (let py = fy; py <= fy + 3; py++)
    world.set(fx + px, py, pz, py === fy || px === -1 || px === 8 || Math.abs(pz) === 2 ? stone : AIR);
  keys.clear(); player.vel.set(0, 0, 0); Object.assign(player.pos, { x: fx + 0.5, y: fy + 1, z: 0.5 }); player.yaw = -Math.PI / 2; player.pitch = -1.2;
  move(0.05); bars[0][0] = TOOL; placer.pick(0, 0);
  for (let i = 0; i < 3; i++) act(2);
  const row = world.bits.get((fx + 1) + ',' + (fy + 1) + ',0'), count = g => g ? g.filter(v => v).length : 0;
  if (count(row) !== 3) wrong.push('three bits in a row (' + count(row) + ')');
  act(0);
  if (count(world.bits.get((fx + 1) + ',' + (fy + 1) + ',0')) !== 2) wrong.push('one taken away');
  player.pitch = 0; run(1.2, 'KeyW'); run(0.5);
  if (!(player.pos.x > fx + 3)) wrong.push('walk on over bits (' + player.pos.x.toFixed(2) + ')');
  placer.mode('block'); bars[0][0] = first; placer.pick(0, 0);
  // Fishing from the pool's bank: cast, a bite landed in time, one let go, her own cast, and the bag kept.
  Object.assign(player.pos, { x: sx + 5.5, y: sy + 4, z: sz + 0.5 }); player.vel.set(0, 0, 0); player.yaw = Math.PI / 2; player.pitch = -0.6; move(0);
  placer.pick(0, 7);
  act(2);
  if (!fishing.on || fishing.phase !== 'wait') wrong.push('cast');
  else {
    fishTick(fishing.until + 1);
    if (fishing.phase !== 'bite') wrong.push('bite');
    act(0);
    if (fishing.phase !== 'fight' || document.getElementById('ring').hidden || document.getElementById('fishbar').hidden) wrong.push('hooked');
    // Hooked, W, A, S and D fight the fish and don't walk.
    const stood = player.pos.clone(); keys.add('KeyW'); keys.add('KeyD'); move(0.2); keys.clear();
    if (Math.hypot(player.pos.x - stood.x, player.pos.z - stood.z) > 0.001) wrong.push('no walking while hooked');
    // Held the way the fish pulls each step: the bar empties and it's landed; the float stays on the water.
    let t = fishing.last, steps = 0, stayed = true;
    while (fishing.phase === 'fight' && steps++ < 800) { keys.clear(); keys.add('Key' + fishing.dir); t += 50; fishTick(t); if (fishing.on && !floatOnWater(fishing.at)) stayed = false; }
    keys.clear();
    if (placer.bag().fish !== 1 || fishing.on) wrong.push('catch (' + steps + ' steps)');
    if (!stayed) wrong.push('float on the water');
    if (!document.getElementById('ring').hidden) wrong.push('ring gone after');
    // Red builds with nothing held, stays when the fish turns, falls when the new way is held, and at full red the line
    // snaps with nothing caught.
    act(2); fishTick(fishing.until + 1); act(0);
    t = fishing.last;
    for (let i = 0; i < 20; i++) { t += 50; fishing.turnAt = t + 5000; fishTick(t); }
    const built = fishing.red, was = fishing.dir; turnFish(t); fishTick(t);
    if (!(built > 0.3) || fishing.red !== built || fishing.dir === was) wrong.push('red kept on a turn');
    for (let i = 0; i < 10; i++) { keys.clear(); keys.add('Key' + fishing.dir); t += 50; fishing.turnAt = t + 5000; fishTick(t); }
    keys.clear();
    if (!(fishing.red < built)) wrong.push('red falls when held');
    steps = 0;
    while (fishing.phase === 'fight' && steps++ < 200) { t += 50; fishTick(t); }
    if (fishing.on || placer.bag().fish !== 1 || steps > 60) wrong.push('line snaps (' + steps + ' steps)');
    act(2); fishTick(fishing.until + 1); fishTick(fishing.until + 1);
    if (fishing.phase !== 'wait' || placer.bag().fish !== 1) wrong.push('got away');
    act(0);
    if (fishing.on) wrong.push('reel in');
  }
  const hers = placer.fish('her');
  if (!hers.water) wrong.push('her fishing');
  const n = bag.length, kept2 = placer.save(); placer.load(kept2);
  if (bag.length !== n) wrong.push('bag kept');
  // Middle click: the colour bits tool takes the colour pointed at, the rod keeps its slot. Her area fill and clear:
  // one box filled where open, cleared, both undone in one step, a box past 4,096 cells refused.
  const ax0 = 340, ay0 = y + 40, az0 = 340, toolWas = state.tool, recentWas = (colours.recent || []).slice(), rodAt = bars[0][7];
  const painted = new Array(BITS * BITS * BITS).fill((0xff000000 | 0x123456) >>> 0);
  placer.fill(ax0, ay0 + 3, az0, painted, 'her');
  Object.assign(camera.position, { x: ax0 + 0.5, y: ay0 + 5, z: az0 + 0.5 }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ');
  placer.pick(0, 8); act(1);
  if (state.tool !== 0x123456) wrong.push('middle click with the colour bits tool');
  placer.pick(0, 7); act(1);
  if (bars[0][7] !== rodAt) wrong.push('middle click with the rod in hand');
  state.tool = toolWas; colours.recent = recentWas;
  try { localStorage.setItem('placer.tool', String(toolWas)); localStorage.setItem('placer.colours', JSON.stringify(colours)); } catch (e) {}
  const bricks = () => { let n = 0; for (let ax = 0; ax < 3; ax++) for (let az = 0; az < 3; az++) if (world.get(ax0 + ax, ay0, az0 + az) === blocks.byName.brick.id) n++; return n; };
  if (placer.area('fill', ax0, ay0, az0, 3, 1, 3, 'brick', 'her') !== 9 || bricks() !== 9) wrong.push('area fill');
  if (placer.area('fill', ax0, ay0, az0, 3, 1, 3, 'brick', 'her') !== 0) wrong.push('area fill of a full box');
  if (placer.area('clear', ax0, ay0, az0, 3, 4, 3, null, 'her') !== 10 || bricks() !== 0 || world.bits.has(ax0 + ',' + (ay0 + 3) + ',' + az0)) wrong.push('area clear');
  placer.undo('her');
  if (bricks() !== 9 || !world.bits.has(ax0 + ',' + (ay0 + 3) + ',' + az0)) wrong.push('area clear undone in one step');
  if (placer.area('fill', ax0, ay0 + 10, az0, 64, 64, 64, 'brick', 'her') !== 0) wrong.push('an area past 4,096 cells');
  // The colour bits tool's Drag: a rectangle dragged on a floor builds its bits in one step and is undone in one; a press
  // with no drag takes one bit, cutting the block; her bitArea across two cells; Plane grid on the face pointed at.
  const gx0 = 420, gy0 = y + 40, gz0 = 420, dragWas = state.drag, gridWas = state.grid, tool8 = bars[0][8];
  for (let ax = -1; ax <= 3; ax++) for (let az = -1; az <= 3; az++) world.set(gx0 + ax, gy0 - 1, gz0 + az, blocks.byName.stone.id);
  Object.assign(camera.position, { x: gx0 + 0.5, y: gy0 + 1.6, z: gz0 + 0.5 }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ'); camera.updateMatrixWorld();
  bars[0][8] = TOOL; placer.pick(0, 8); state.drag = true; state.grid = true;
  const bitsIn = (lo, size) => { let n = 0; for (let by_ = lo[1]; by_ < lo[1] + size[1]; by_++) for (let bz = lo[2]; bz < lo[2] + size[2]; bz++) for (let bx = lo[0]; bx < lo[0] + size[0]; bx++) { const g = world.bits.get(cellOfBit([bx, by_, bz]).join(',')); if (g && g[bitAt(...localOfBit([bx, by_, bz]))]) n++; } return n; };
  act(2);
  const dragged = bitDrag ? bitDrag.start.slice() : null;
  if (bitDrag) { bitDrag.at -= HOLD; bitDrag.end = [dragged[0] + 15, dragged[1], dragged[2] + 7]; bitDragShow(); }
  const laid = bitDragEnd();
  if (!dragged || dragged[1] !== gy0 * BITS || laid !== 128 || bitsIn(dragged, [16, 1, 8]) !== 128) wrong.push('a rectangle of bits dragged (' + laid + ')');
  placer.undo();
  if (dragged && bitsIn(dragged, [16, 1, 8]) !== 0) wrong.push('the dragged bits undone in one step');
  act(2); if (bitDrag) bitDrag.end = [dragged[0] + 15, dragged[1], dragged[2] + 7];
  const quick = bitDragEnd();
  if (quick !== 1 || bitsIn(dragged, [16, 1, 8]) !== 1) wrong.push('a drag let go before the hold building one bit (' + quick + ')');
  placer.undo();
  const pressed = pointAt(); act(0); const took = bitDragEnd();
  const carved = world.bits.get(gx0 + ',' + (gy0 - 1) + ',' + gz0);
  if (!carved || !pressed || carved[bitAt(...localOfBit(pressed.bit))] || carved.filter(v => !v).length !== 1) wrong.push('a press with Drag taking one bit (' + took + ' at ' + (pressed && pressed.bit) + ')');
  placer.undo();
  if (world.get(gx0, gy0 - 1, gz0) !== blocks.byName.stone.id || world.bits.has(gx0 + ',' + (gy0 - 1) + ',' + gz0)) wrong.push('the cut undone');
  if (placer.bitArea(0x00ff00, gx0 * BITS + 8, gy0 * BITS, gz0 * BITS, 16, 1, 16, 'her') !== 256 || bitsIn([gx0 * BITS + 8, gy0 * BITS, gz0 * BITS], [16, 1, 16]) !== 256) wrong.push('her bitArea across two cells');
  if (placer.bitArea(null, gx0 * BITS + 8, gy0 * BITS, gz0 * BITS, 16, 1, 16, 'her') !== 256 || world.bits.has(gx0 + ',' + gy0 + ',' + gz0)) wrong.push('her bitArea taking them away');
  const gridHit = pointAt(); if (gridHit) placeGrid(gridHit);
  if (!gridHit || !planeGrid.visible || Math.abs(planeGrid.position.y - gy0) > 0.01 || Math.abs(planeGrid.rotation.x - Math.PI / 2) > 1e-6) wrong.push('the plane grid on the floor');
  planeGrid.visible = false; state.drag = dragWas; state.grid = gridWas; bars[0][8] = tool8;
  // The block editor: Fill spreads over near shades across a face, undone with Z; the size slider sets the brush; Edit
  // takes a square away and puts it back; a block with bits away saves its bits and is placed as them.
  const shown = ['blocks', 'dim'].map(k => document.getElementById(k).hidden);
  openPainter();
  const sides = {}; for (const sd of ['top', 'under', 'left', 'right', 'front', 'back']) sides[sd] = Array.from({ length: 256 }, (_, i) => 0x806040 + (i * 7 % 9));
  const layer = (yy, c) => { let n = 0; for (let bz = 0; bz < BITS; bz++) for (let bx = 0; bx < BITS; bx++) if (c === undefined ? !painter.bits[bitAt(bx, yy, bz)] : (painter.bits[bitAt(bx, yy, bz)] & 0xffffff) === c) n++; return n; };
  painter.load({ name: 'selftest_edit', label: 'selftest_edit', pixels: sides });
  // The bit under the mouse found as the world finds it: the top's middle, then the bit under it once that is taken.
  painter.turnTo('top'); painter.fit();
  const box = painter.cubeCanvas.getBoundingClientRect(), mid = { clientX: box.left + box.width / 2, clientY: box.top + box.height / 2 };
  const topHit = painter.hit(mid);
  if (!topHit || topHit.bit[1] !== 15 || topHit.out[1] !== 1) wrong.push('the editor finding the bit under the mouse');
  else {
    painter.tool = 'edit'; painter.brush = 4; painter.use(topHit, false);
    const deeper = painter.hit(mid);
    if (!deeper || deeper.bit[1] !== 14 || deeper.out[1] !== 1) wrong.push('the editor going deeper (' + (deeper && deeper.bit) + ')');
  }
  painter.load({ name: 'selftest_edit', label: 'selftest_edit', pixels: sides });
  painter.tool = 'edit'; painter.lay({ start: [0, 15, 0], end: [3, 15, 3], out: [0, 1, 0], more: false });
  if (layer(15) !== 16) wrong.push('a rectangle dragged in the editor (' + layer(15) + ')');
  painter.load({ name: 'selftest_edit', label: 'selftest_edit', pixels: sides });
  painter.tool = 'paint'; painter.fill = true; painter.setColour(0xff0000); painter.keep(); painter.use({ bit: [5, 15, 5], out: [0, 1, 0] });
  if (layer(15, 0xff0000) !== 256 || layer(14, 0xff0000) !== 0) wrong.push('the editor fill over near shades (' + layer(15, 0xff0000) + ')');
  painter.step(painter.undos, painter.redos);
  if (layer(15, 0xff0000) !== 0) wrong.push('the editor fill undone');
  const size = painterRoot.querySelector('[data-size]'); size.value = 16; size.dispatchEvent(new Event('input'));
  painter.fill = false; painter.setColour(0x00ff00); painter.use({ bit: [8, 15, 8], out: [0, 1, 0] });
  if (painter.brush !== 16 || layer(15, 0x00ff00) !== 256) wrong.push('the size slider');
  size.value = 2; size.dispatchEvent(new Event('input')); painter.tool = 'edit';
  painter.use({ bit: [8, 15, 8], out: [0, 1, 0] });
  if (layer(15) !== 4) wrong.push('the editor taking bits away');
  painter.use({ bit: [8, 14, 8], out: [0, 1, 0] }, true);
  if (layer(15) !== 0) wrong.push('the editor adding bits');
  painter.use({ bit: [8, 15, 8], out: [0, 1, 0] });
  const made = painter.result();
  if (!made.bits || made.pixels.top[8 * 16 + 8] !== (painter.bits[bitAt(8, 14, 8)] & 0xffffff)) wrong.push('the editor result');
  painter.load({ name: 'selftest_edit', label: 'selftest_edit', pixels: sides }); painter.tool = 'edit';
  painter.bits[bitAt(5, 15, 5)] = 0;
  const layerBox = painter.startBox({ bit: [4, 15, 4], out: [0, 1, 0] }, true); layerBox.at -= 500; layerBox.end = [6, 15, 6]; painter.endBox(layerBox);
  if (layerBox.start[1] !== 15 || !painter.bits[bitAt(5, 15, 5)]) wrong.push('the editor drag working the layer pressed');
  const quickBox = painter.startBox({ bit: [2, 15, 2], out: [0, 1, 0] }, false); quickBox.end = [8, 15, 8]; painter.endBox(quickBox);
  if (layer(15) !== 1 || painter.bits[bitAt(2, 15, 2)]) wrong.push('an editor drag let go before the hold taking one bit (' + layer(15) + ')');
  painter.load({ name: 'selftest_edit', label: 'selftest_edit', pixels: sides }); painter.tool = 'paint'; painter.turnTo('top'); painter.fit();
  const under = painter.hit(mid);
  if (under) { painter.bits[bitAt(...under.bit)] = 0xff123456; painter.remesh(); }
  painter.setColour(0, true);
  painter.cubeCanvas.dispatchEvent(new MouseEvent('mousedown', { button: 1, clientX: mid.clientX, clientY: mid.clientY }));
  dispatchEvent(new MouseEvent('mouseup', { button: 1, clientX: mid.clientX, clientY: mid.clientY }));
  if (!under || painter.colour !== 0x123456) wrong.push('middle click in the editor taking the colour');
  if (painter.recent[0] !== 0x123456) wrong.push('a colour taken going into the history');
  const svBox = painter.sv.getBoundingClientRect();
  painter.sv.dispatchEvent(new MouseEvent('mousedown', { clientX: svBox.left + svBox.width * 0.3, clientY: svBox.top + svBox.height * 0.4 }));
  dispatchEvent(new MouseEvent('mouseup', {}));
  if (painter.recent[0] !== painter.colour || painter.colour === 0x123456) wrong.push('a colour picked on the square going into the history');
  painterRoot.hidden = true; ['blocks', 'dim'].forEach((k, i) => { document.getElementById(k).hidden = shown[i]; });
  // Every window: Esc closes the one open (the editor back to Tab's, then Tab's), and its title bar moves it.
  const esc = () => dispatchEvent(new KeyboardEvent('keydown', { code: 'Escape', key: 'Escape' }));
  const tabWin = document.getElementById('blocks');
  openBlocks(true); esc();
  if (!tabWin.hidden) wrong.push('Esc closing the Tab window');
  openPainter(); esc();
  if (!painterRoot.hidden || tabWin.hidden) wrong.push('Esc closing the block editor back to the Tab window');
  const bar = tabWin.querySelector('.wt'), at0 = tabWin.getBoundingClientRect();
  bar.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, clientX: at0.left + 60, clientY: at0.top + 10 }));
  dispatchEvent(new MouseEvent('mousemove', { clientX: at0.left + 20, clientY: at0.top + 40 }));
  dispatchEvent(new MouseEvent('mouseup', {}));
  const at1 = tabWin.getBoundingClientRect();
  if (Math.abs(at1.left - Math.max(0, at0.left - 40)) > 1 || Math.abs(at1.top - (at0.top + 30)) > 1) wrong.push('a window moved by its title bar (' + Math.round(at0.left) + ',' + Math.round(at0.top) + ' to ' + Math.round(at1.left) + ',' + Math.round(at1.top) + ')');
  const grip = tabWin.querySelector('.wgrip'), g0 = grip.getBoundingClientRect(), s0 = tabWin.getBoundingClientRect();
  grip.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, button: 0, clientX: g0.left + 8, clientY: g0.top + 8 }));
  dispatchEvent(new MouseEvent('mousemove', { clientX: g0.left - 52, clientY: g0.top - 22 }));
  dispatchEvent(new MouseEvent('mouseup', {}));
  const s1 = tabWin.getBoundingClientRect();
  if (Math.abs(s1.width - Math.max(300, s0.width - 60)) > 1 || Math.abs(s1.height - Math.max(200, s0.height - 30)) > 1) wrong.push('a window resized by its corner grip (' + Math.round(s0.width) + 'x' + Math.round(s0.height) + ' to ' + Math.round(s1.width) + 'x' + Math.round(s1.height) + ')');
  esc();
  openQuick(); esc();
  if (!quickRoot.hidden) wrong.push('Esc closing the bit colour menu');
  ['blocks', 'dim'].forEach((k, i) => { document.getElementById(k).hidden = shown[i]; });
  addBlock(made, true);
  if (!placer.place(ax0, ay0 + 20, az0, 'selftest_edit', 'her') || !world.bits.has(ax0 + ',' + (ay0 + 20) + ',' + az0) || world.bits.get(ax0 + ',' + (ay0 + 20) + ',' + az0)[bitAt(8, 15, 8)]) wrong.push('an edited block placed as its bits');
  placer.clear(ax0, ay0 + 20, az0, 'her');
  const kx = ax0, ky = ay0 + 22, kz = az0, fCell = kx + ',' + ky + ',' + kz;
  placer.place(kx, ky, kz, 'stone', 'her');
  if (!editHere({ x: kx, y: ky, z: kz }) || painterRoot.hidden || painter.bits.filter(v => v).length !== 4096 || painterRoot.querySelector('[data-save]').textContent !== 'Save in place') wrong.push('F opening the block pointed at in the editor');
  painter.bits[bitAt(8, 15, 8)] = 0;
  painterRoot.querySelector('[data-save]').click();
  const fGrid = world.bits.get(fCell);
  if (!painterRoot.hidden || !fGrid || fGrid[bitAt(8, 15, 8)] || !fGrid[bitAt(0, 0, 0)] || !tabWin.hidden) wrong.push('F saving the edited block back in its place');
  placer.undo('her');
  if (world.bits.has(fCell) || world.get(kx, ky, kz) !== blocks.byName.stone.id) wrong.push('F saving undone in one step');
  editHere({ x: kx, y: ky, z: kz }); esc();
  if (!painterRoot.hidden || !tabWin.hidden || world.get(kx, ky, kz) !== blocks.byName.stone.id) wrong.push('Esc from F back to the game, the block unchanged');
  placer.clear(kx, ky, kz, 'her');
  ['blocks', 'dim'].forEach((k, i) => { document.getElementById(k).hidden = shown[i]; });
  const wx0 = 380, wy0 = y + 40, wz0 = 380, wandAt = ITEM + items.findIndex(it => it.name === 'wand'), slotWas = bars[0][6], wandWas = state.wand;
  for (let ax = -1; ax <= 5; ax++) for (let az = -1; az <= 5; az++) world.set(wx0 + ax, wy0 - 1, wz0 + az, blocks.byName.stone.id);
  bars[0][6] = wandAt; placer.pick(0, 6);
  Object.assign(camera.position, { x: wx0 + 0.5, y: wy0 + 1.6, z: wz0 + 0.5 }); camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ');
  act(1);
  if (bars[0][6] !== wandAt || blocks.list[state.wand].name !== 'stone') wrong.push('middle click with the wand');
  placer.wandBlock('planks');
  const planks = () => { let n = 0; for (let ax = 0; ax < 4; ax++) for (let az = 0; az < 3; az++) if (world.get(wx0 + ax, wy0, wz0 + az) === blocks.byName.planks.id) n++; return n; };
  act(2); if (bitDrag) bitDrag.at -= HOLD; camera.rotation.set(-1.0, -0.7, 0, 'YXZ'); camera.updateMatrixWorld(); bitDragMove();
  const wandDragged = bitDrag ? bitDragBounds() : null;
  if (bitDrag) { bitDrag.end = [wx0 + 3, wy0, wz0 + 2]; bitDragShow(); }
  bitDragEnd();
  if (!wandDragged || wandDragged.lo[1] !== wy0 || wandDragged.size[1] !== 1 || planks() !== 12) wrong.push('a floor dragged with the wand (' + planks() + ')');
  placer.undo('her');
  if (planks() !== 0) wrong.push('the dragged floor undone in one step');
  camera.rotation.set(-Math.PI / 2, 0, 0, 'YXZ'); act(0); bitDragEnd();
  if (world.get(wx0, wy0 - 1, wz0) !== AIR) wrong.push('a click with the wand clears one');
  placer.undo('her');
  bars[0][6] = slotWas; state.wand = wandWas;
  placer.pick(0, 0);
  // Her: on a floor up in the air, a second's walk about four blocks, a turn, a step aside, a jump, a crouch stopping
  // at the edge, a block placed and broken where she looks, her picture upright and turned to the camera.
  const hx0 = 60, hy0 = 220, hz0 = 0;
  for (let px = -1; px <= 12; px++) for (let pz = -3; pz <= 3; pz++) { world.set(hx0 + px, hy0, hz0 + pz, blocks.byName.stone.id); for (let py = 1; py <= 5; py++) world.set(hx0 + px, hy0 + py, hz0 + pz, AIR); }
  physics.on = true;
  const herRun = secs => { for (let i = 0; i < Math.round(secs * 20); i++) herTick(0.05); };
  const herAt = (ax, ay, yaw) => { Object.assign(her.pos, { x: hx0 + ax, y: hy0 + ay, z: hz0 + 0.5 }); her.vel.set(0, 0, 0); her.yaw = yaw; her.pitch = 0; herRun(0.3); };
  placer.herEnter();
  herAt(1.5, 1, -Math.PI / 2);
  const herFrom = her.pos.x;
  if (placer.herDo('forward', 1) !== 1 || placer.herDo('dance') !== false) wrong.push('her calls queued');
  herRun(1.3);
  const walked = her.pos.x - herFrom;
  if (walked < 4 || walked > 4.8 || Math.abs(her.pos.z - (hz0 + 0.5)) > 0.01 || !her.ground) wrong.push('her walk of a second (' + walked.toFixed(2) + ')');
  placer.herDo('turn', 90); placer.herDo('left', 0.5); herRun(0.8);
  if (Math.abs(her.yaw + Math.PI) > 1e-9 || her.pos.x - herFrom - walked < 1.8 || Math.abs(her.pos.z - (hz0 + 0.5)) > 0.01) wrong.push('her turn and step aside (' + her.pos.x.toFixed(2) + ')');
  placer.herDo('jump', 0.05);
  let herTop = 0; for (let i = 0; i < 30; i++) { herTick(0.05); herTop = Math.max(herTop, her.pos.y - hy0 - 1); }
  if (herTop < 1 || herTop > 1.7 || !her.ground || Math.abs(her.pos.y - hy0 - 1) > 0.07) wrong.push('her jump (' + herTop.toFixed(2) + ' up)');
  herAt(11.5, 1, -Math.PI / 2); placer.herDo('crouch+forward', 2); herRun(2.3);
  if (her.pos.x < hx0 + 12.5 || her.pos.x > hx0 + 13.3 || Math.abs(her.pos.y - hy0 - 1) > 1e-6) wrong.push('her crouch stopping at the edge (' + (her.pos.x - hx0).toFixed(2) + ')');
  herAt(3.5, 1, -Math.PI / 2);
  placer.herDo('slot', 0); placer.herDo('look', -45); placer.herDo('place'); herRun(0.3);
  const herPlaced = world.get(hx0 + 5, hy0 + 1, hz0) === bars[state.bar][0];
  placer.herDo('break'); herRun(8);
  if (!herPlaced || world.get(hx0 + 5, hy0 + 1, hz0) !== AIR || world.get(hx0 + 5, hy0, hz0) !== blocks.byName.stone.id) wrong.push('her place and break where she looks');
  if (!herBody.root.visible || herBoard.visible || Math.abs(herBody.root.rotation.y - her.yaw - Math.PI) > 1e-9) wrong.push('her body standing as her, turned her way');
  if (herBody.joints.size !== 10 || JSON.stringify(herBody.turn('leftKnee', -90, 30, 0)) !== '[0,0,0]' || herBody.turn('neck', 0, 200, 0)[1] !== 70) wrong.push('her ten joints held inside their limits');
  if (Math.abs(herBody.root.position.y - her.pos.y) > 0.02) wrong.push('her feet on the ground standing (' + (herBody.root.position.y - her.pos.y).toFixed(3) + ')');
  let herKnee = 0, herHip = 0;
  placer.herDo('forward', 1); for (let i = 0; i < 20; i++) { herTick(0.05); herKnee = Math.max(herKnee, herBody.angle('leftKnee')[0]); herHip = Math.max(herHip, Math.abs(herBody.angle('rightHip')[0])); }
  if (herKnee < 20 || herHip < 20) wrong.push('her legs stepping as she walks (knee ' + herKnee.toFixed(0) + ', hip ' + herHip.toFixed(0) + ')');
  herRun(1);
  if (Math.abs(herBody.angle('leftHip')[0]) > 6) wrong.push('her legs settling when she stops (' + herBody.angle('leftHip')[0].toFixed(1) + ')');
  placer.herDo('crouch', 0.5); for (let i = 0; i < 4; i++) herTick(0.05);
  const herLow = her.pos.y - herBody.root.position.y;
  herRun(0.6);
  if (herLow < 0.12 || herBody.angle('rightKnee')[0] > 20) wrong.push('her knees bending to crouch and up again (' + herLow.toFixed(2) + ' down)');
  if (!placer.herColours({ top: '#00ff00', bottom: 'red' }) || herBody.colour('top') !== '#00ff00' || herBody.colour('bottom') === '#ff0000' || placer.herColours(null) || placer.herTint().top !== '#00ff00') wrong.push('her colours by part');
  placer.herStep(90);
  const wide = [herBody.angle('leftHip')[0], herBody.angle('rightHip')[0], herBody.angle('rightKnee')[0]];
  if (placer.herStep(null) !== false || wide[0] > -30 || wide[1] < 30 || wide[2] < 30) wrong.push('her step held at its widest (' + wide.map(v => v.toFixed(0)).join(', ') + ')');
  herRun(0.5);
  if (!placer.herWire(true) || !herBody.wireShown() || placer.herWire(false) || herBody.wireShown()) wrong.push('her skeleton shown and hidden');
  if (placer.herLook('sideways') || !placer.herLook('picture') || herBody.root.visible || !herBoard.visible) wrong.push('her picture in place of her body');
  const face = Math.atan2(camera.position.x - her.pos.x, camera.position.z - her.pos.z);
  if (!herBoard.visible || !herBoard.material.map || Math.abs(herBoard.rotation.y - face) > 1e-9 || herBoard.rotation.x || Math.abs(herBoard.position.y - her.pos.y - HER_TALL / 2) > 1e-9) wrong.push('her billboard upright and turned to the camera');
  if (placer.herPicture('https://example.com/her.png') || !placer.herPicture(document.createElement('canvas').toDataURL('image/png'))) wrong.push('her picture from a data URL only');
  placer.herLook('body'); placer.herColours({ top: '#ff4fa3', bottom: '#3b3552' });
  // Her walk to a point, then her own blueprint built beside the player, a block at a time, walking to each.
  herAt(1.5, 1, -Math.PI / 2);
  const walkSet = placer.herWalkTo(hx0 + 8.5, hz0 + 0.5, 1), walkingNow = placer.herWhere().walking;
  herRun(4);
  const walkedTo = walkSet && walkingNow && Math.abs(her.pos.x - hx0 - 8.5) <= 1.05 && !placer.herWhere().walking;
  const tiny = { name: 'Self test her build', kind: 'Practice', size: [2, 2, 1], icon: 'planks', version: 1, cells: [[0, 0, 0, 'planks', 0], [1, 0, 0, 'planks', 0], [0, 1, 0, 'stone', 0]], bits: [] };
  blueprintItem(tiny);
  const buildSet = placer.herBuild('Self test her build', hx0 + 2, hy0 + 1, hz0 - 2), buildingNow = placer.herWhere().building;
  herRun(8);
  const built = world.get(hx0 + 2, hy0 + 1, hz0 - 2) === blocks.byName.planks.id && world.get(hx0 + 3, hy0 + 1, hz0 - 2) === blocks.byName.planks.id
    && world.get(hx0 + 2, hy0 + 2, hz0 - 2) === blocks.byName.stone.id && !placer.herWhere().building;
  const nowhere = placer.herBuild('Self test no such build') && (herRun(0.3), !placer.herWhere().building);
  items.splice(items.findIndex(it => it.bp && it.label === tiny.name), 1);
  for (const [bx, by] of [[2, 1], [3, 1], [2, 2]]) world.set(hx0 + bx, hy0 + by, hz0 - 2, AIR);
  if (!walkedTo || !buildSet || buildingNow !== 4 || !built || !nowhere) wrong.push('her walk and build in the shown world (' + [walkedTo, buildSet, buildingNow, built, nowhere].join(', ') + ')');
  placer.herLeave();
  if (herBoard.visible || herBody.root.visible || placer.herDo('forward', 1) !== false) wrong.push('her leaving');
  for (const w of figureChecks()) wrong.push('creatures: ' + w);
  for (const w of clipChecks()) wrong.push('clips: ' + w);
  for (const w of makerChecks()) wrong.push('animation maker: ' + w);
  for (const w of graphChecks()) wrong.push('blueprinting: ' + w);
  for (const w of blueprintingChecks()) wrong.push('blueprinting: ' + w);
  for (const w of chunkChecks()) wrong.push('pieces: ' + w);
  for (const w of farBuildChecks()) wrong.push('far builds: ' + w);
  for (const w of viewChecks()) wrong.push('views: ' + w);
  for (const w of simChecks()) wrong.push('world step: ' + w);
  physics.on = !params.has('still');
  return wrong.length ? 'SELFTEST FAIL ' + wrong.join(', ') : 'SELFTEST PASS place, grass to dirt, bit, Q through Block, Flat fill and Fill down with no 1/16 mode, paint, save and load, 1/16 cut and build, point at a bit, copy, turn, swim in, up and out, three bits in a row and walking on, fishing, the fight (hooked, no walking, landed, the float on water, red kept on a turn, the line snapping), undo and redo, clear a cut block, turn a cell of bits, copy a chiseled block, place it, clear it, bring it back, the click-in guard, Tab in and out, plants on their own ground, no see-through picture drawn solid, one oven front, a map saved and loaded, a version 2 save, the blueprint floor, a blueprint built, saved, left, placed turned and undone, its ghost in hand, tools in one hit and the rest in three, digging 100 down, all 24 ways a block can lie, the minimap 1,000 down, the empty hand, level markers only while held, water only with water in hand, flat fill and fill down, Q through four, the colour bits tool in Tools, plant ghosts as their two crossed pictures, middle click taking a colour with the bits tool and nothing with the rod, her area fill and clear in one undo step, F editing the block pointed at in place and undone in one step, the wand taking the block pointed at, a floor dragged with it and undone in one step, a click with it clearing one, the block editor fill, size slider, taking away and adding, and its block placed as bits, Esc closing each window, a window moved by its title bar and resized by its corner grip, the editor drag on the layer pressed, an editor drag let go before the hold one bit, middle click in the editor taking a colour, colour changes in the history, a drag let go before the hold one bit, her walk, turn, step aside, jump, crouch at an edge, place and break, her body of ten joints inside their limits, standing on its feet, stepping as she walks and settling when she stops, crouching and up again, her colours by part, her step held at its widest, her skeleton shown and hidden, her picture in place of her body turned to the camera, her picture from a data URL only, her walk to a point and her blueprint built beside the player block by block, the colour bits tool Drag (a rectangle built and undone in one step, a press taking one bit), her bitArea, the plane grid, creatures (spider, chicken, fox, ferret) walking with stance feet held and knees inside their limits, carried by their anchors, wading the shallow and round the deep, clips on layers (walk on 0 and aim on 1, aim with the left arm off following walk, prepare sword swapped onto 1 with walk going on), look-at inside the neck limits, joint overrides (a limp arm swinging more walking and settling after, inside its limits, look-at on 2 over head keys on 1, halfway at 0.5, under them on 0, a fade, Hidden and back, set through the calls), the animation maker (rings on the joint O, ring axes on the part axes after three turns, keyed, held in limits, each joint O and one outer ball, a keyed joint driven alone, the anchor rings), Blueprinting (a guard heard a noise, set its flags, walked to the spot, looked around through a function and went back to Patrol on its flag, a lower state refused, a state timer, a function output, for each, pick nearest, stepping one node at a time, a backup call reaching an ally in range and not one out of it; capture: 12 foxes with 2 picked logging alone, the last 5 minutes kept after 6, nothing with capture off, an 11th pick letting go of the oldest with its warning, kind_number and kind_Name names, Clear keeping the picks, a row let go, Remove all leaving 0 of 10, picked foxes glowing and let go not; boxes with INPUT and SETTINGS, plain wires each from its pin to its pin and none under a box, Esc closing it)';
}
// Merged faces cover what single faces cover with fewer triangles; a block placed on a piece's edge draws that piece
// and the one beside it again; the far ground has walls down to a lower neighbour.
// Views: a two block piece makes four pictures of one size, see-through at the corners, the second the first turned.
function viewChecks() {
  const wrong = [], bp = { name: 'Views test', size: [2, 1, 1], cells: [[0, 0, 0, 'planks', 0], [1, 0, 0, 'planks', 0]], bits: [] };
  const about = exportViews(bp, 4, false), pics = lastViews.pictures, sin = Math.sin(VIEW_PITCH), cos = Math.cos(VIEW_PITCH);
  const w = Math.ceil(2 * VIEW_PX) + 2 * VIEW_PAD, h = Math.ceil((2 * sin + cos) * VIEW_PX) + 2 * VIEW_PAD;
  if (pics.length !== 4 || about.views.length !== 4 || about.views[1].file !== 'Views test_r1.png') wrong.push('four pictures named by turn');
  if (about.size[0] !== w || about.size[1] !== h) wrong.push('size ' + about.size + ' not ' + [w, h]);
  if (pics.some(p => p.corners.some(a => a !== 0))) wrong.push('corners see-through');
  const across = p => p.box[2] - p.box[0] + 1, down = p => p.box[3] - p.box[1] + 1;
  if (pics.some(p => p.box[2] < 0)) wrong.push('every picture drawn');
  else {
    if (Math.abs(across(pics[1]) - across(pics[0]) / 2) > 4 || down(pics[1]) <= down(pics[0])) wrong.push('the second turned: ' + across(pics[0]) + 'x' + down(pics[0]) + ' then ' + across(pics[1]) + 'x' + down(pics[1]));
    if (Math.abs(across(pics[2]) - across(pics[0])) > 2) wrong.push('the third as wide as the first');
  }
  return wrong;
}
// The highest top of a far mesh, with its colour.
function farTopOf(p, n, c, step) {
  let top = -Infinity, colour = null;
  for (let v = 0; v < p.length / 3; v += 4) if (n[v * 3 + 1] > 0.9 && p[v * 3 + 1] > top) { top = p[v * 3 + 1]; colour = [c[v * 3], c[v * 3 + 1], c[v * 3 + 2]]; }
  return { step, top, colour };
}
// Breaking at a spot in the air, each case on a fresh block, the settings as they were after.
function breakChecks(tx, ty, tz) {
  const wrong = [], was = Object.assign({}, breaking), bagWas = bag.length, at = () => blocks.list[world.get(tx, ty, tz)].name;
  const fresh = name => { placer.clear(tx, ty, tz, 'test'); placer.place(tx, ty, tz, name, 'test'); wearTick(60); };
  const dropped = () => bag.slice(bagWas).map(c => c.item).join(',');
  const rest = secs => { for (let t = 0; t < secs - 1e-9; t += 0.05) wearTick(0.05); };
  Object.assign(breaking, breakDefaults);
  // A click with the pick, then the stages at 30 and 60 of a second and a half, then taken, giving stone.
  fresh('stone');
  placer.hold(tx, ty, tz, 'pickaxe', 0.05);
  if (at() !== 'stone') wrong.push('a click took stone to ' + at());
  placer.hold(tx, ty, tz, 'pickaxe', 0.35);
  if (at() !== 'stone') wrong.push('stone was ' + at() + ' at a quarter of its time');
  placer.hold(tx, ty, tz, 'pickaxe', 0.1);
  if (at() !== 'cobble') wrong.push('stone was ' + at() + ' past 30 percent, not cobble');
  placer.hold(tx, ty, tz, 'pickaxe', 0.45);
  if (at() !== 'gravel_dirt') wrong.push('stone was ' + at() + ' past 60 percent, not gravel');
  const shown = wear.get(tx + ',' + ty + ',' + tz);
  wearTick(0);
  if (!shown || !shown.mesh) wrong.push('worn stone showed no cracks');
  placer.hold(tx, ty, tz, 'pickaxe', 0.65);
  if (world.get(tx, ty, tz) !== AIR || dropped() !== 'stone') wrong.push('stone broken through its stages gave ' + dropped() + ', the cell ' + at());
  // Let go at cobble: no healing for the wait, then back to the stage's start in its time, still cobble.
  fresh('stone'); placer.hold(tx, ty, tz, 'pickaxe', 0.75);
  const worn = placer.health(tx, ty, tz);
  rest(2.8);
  const waiting = placer.health(tx, ty, tz);
  rest(2.5);
  const healed = placer.health(tx, ty, tz);
  if (!worn || worn.block !== 'cobble' || worn.left > 0.7 || !waiting || Math.abs(waiting.left - worn.left) > 1e-6) wrong.push('cobble healed before its wait: ' + JSON.stringify([worn, waiting]));
  if (!healed || healed.block !== 'cobble' || healed.left !== 1) wrong.push('cobble healed to ' + JSON.stringify(healed));
  // Left at cobble: from then on cobble, giving cobble; kept as its first kind, it gives stone.
  placer.hold(tx, ty, tz, 'pickaxe', 1.5);
  if (!dropped().endsWith('cobble')) wrong.push('cobble left a while gave ' + dropped());
  breaking.left = 'keeps';
  fresh('stone'); placer.hold(tx, ty, tz, 'pickaxe', 0.5); rest(6);
  const kept = placer.health(tx, ty, tz);
  placer.hold(tx, ty, tz, 'pickaxe', 1.5);
  if (!kept || kept.first !== 'stone' || !dropped().endsWith('stone')) wrong.push('cobble kept as stone gave ' + dropped() + ' (' + JSON.stringify(kept) + ')');
  breaking.left = 'becomes';
  // A log with the axe: stripped halfway with bark dropped.
  const bags = bag.length;
  fresh('log'); placer.hold(tx, ty, tz, 'axe', 0.7);
  if (at() !== 'log') wrong.push('a log was ' + at() + ' before half way');
  placer.hold(tx, ty, tz, 'axe', 0.1);
  if (at() !== 'log_stripped' || bag.slice(bags).map(c => c.item).join() !== 'bark') wrong.push('a log half way was ' + at() + ', bag ' + bag.slice(bags).map(c => c.item).join());
  // Grass with the shovel: dirt at half way, grass again once its time comes with nothing on it.
  fresh('grass'); placer.hold(tx, ty, tz, 'shovel', 0.7);
  if (at() !== 'grass') wrong.push('grass was ' + at() + ' before half way');
  placer.hold(tx, ty, tz, 'shovel', 0.1);
  if (at() !== 'dirt') wrong.push('grass half way was ' + at());
  rest(breaking.healAfter + breaking.healTime + 0.5);
  if (at() !== 'dirt') wrong.push('dirt grew back too soon');
  wearTick(breaking.regrow);
  if (at() !== 'grass') wrong.push('dirt from grass never grew back: ' + at());
  // Bare hands: slow, a whole stone five times the pick's time; held to a stage, never past cobble's start.
  fresh('stone'); placer.hold(tx, ty, tz, null, 1.6);
  if (at() !== 'stone') wrong.push('bare hands took stone to ' + at() + ' in a pick\'s time');
  placer.hold(tx, ty, tz, null, 6);
  if (world.get(tx, ty, tz) !== AIR) wrong.push('bare hands never broke stone in five times the time');
  breaking.hands = 'floor';
  fresh('stone'); placer.hold(tx, ty, tz, null, 10);
  if (at() !== 'stone') wrong.push('bare hands held to a stage took stone to ' + at());
  breaking.hands = 'slow';
  // A blast pushes stone on a stage each time; a plank, one stage only, goes.
  fresh('stone'); placer.blast(tx, ty, tz, 0, 'test');
  const once = at(); placer.blast(tx, ty, tz, 0, 'test');
  if (once !== 'cobble' || at() !== 'gravel_dirt') wrong.push('blasts took stone to ' + once + ' then ' + at());
  fresh('planks'); placer.blast(tx, ty, tz, 0, 'test');
  if (world.get(tx, ty, tz) !== AIR) wrong.push('a blast left planks');
  // What clears at once still does, with a press.
  fresh('cotton_red'); placer.hold(tx, ty, tz, null, 0.05);
  if (world.get(tx, ty, tz) !== AIR) wrong.push('wool stood a press');
  placer.clear(tx, ty, tz, 'test');
  Object.assign(breaking, was);
  bag.length = bagWas; wearTick(60);
  return wrong;
}
// Far builds: a tower in a far column stands up in its far ground in the colour of its top, a cell of bits red outside
// and blue inside shows red, and columns nobody changed cost what they did.
function farBuildChecks() {
  const wrong = [], [pcx, , pcz] = playerPiece(), cx = pcx + 6, cz = pcz + 7, colours = blocksMessage('blocks').colours, water = blocks.byName.water.id;
  const x = cx * CHUNK + 6, z = cz * CHUNK + 6, ground = world.column(x, z).top, brick = blocks.byName.brick.id;
  const topNow = () => { const f = farMesh(world, cx, cz, CHUNK, 4, colours, SEA, water, farBuilt()); return farTopOf(f.p, f.n, f.c, 4); };
  const near = (a, b) => a && b && a.every((v, i) => Math.abs(v - b[i]) < 0.02);
  const before = topNow();
  for (let y = ground + 1; y <= ground + 30; y++) world.set(x, y, z, brick, 'test');
  const tower = topNow();
  if (tower.top !== ground + 31) wrong.push('a tower of thirty bricks stood ' + tower.top + ' far off, the ground at ' + ground + ', before ' + before.top);
  if (!near(tower.colour, colours[brick])) wrong.push('the tower drew far as ' + tower.colour + ', not its brick');
  // Red all round, blue within: more blue bits, but red shows.
  const grid = new Uint32Array(BITS * BITS * BITS);
  for (let by = 0; by < BITS; by++) for (let bz = 0; bz < BITS; bz++) for (let bx = 0; bx < BITS; bx++) {
    const edge = [bx, by, bz].some(v => v === 0 || v === BITS - 1);
    grid[bitAt(bx, by, bz)] = (0xff000000 | (edge ? 0xff0000 : 0x0000ff)) >>> 0;
  }
  if (!near(primaryColour(grid, BITS), [1, 0, 0])) wrong.push('a block red outside and blue inside was ' + primaryColour(grid, BITS));
  const cell = x + ',' + (ground + 31) + ',' + z;
  world.fill(x, ground + 31, z, grid, 'test'); meshBits(cell);
  const capped = topNow();
  if (capped.top !== tower.top + 1 || !near(capped.colour, [1, 0, 0])) wrong.push('a red bit block on the tower drew far at ' + capped.top + ' as ' + capped.colour);
  world.fill(x, ground + 31, z, null, 'test'); meshBits(cell);
  for (let y = ground + 1; y <= ground + 30; y++) world.set(x, y, z, AIR, 'test');
  const after = topNow();
  if (after.top !== before.top || !near(after.colour, before.colour)) wrong.push('taken down, the column drew ' + after.top + ' not ' + before.top);
  const [plain, withBuilt] = farCost();
  if (withBuilt > plain * 2 + 2) wrong.push('untouched far columns took ' + withBuilt.toFixed(1) + ' ms with changed ones about, ' + plain.toFixed(1) + ' without');
  return wrong;
}
// Forty far columns nobody changed drawn the seed's way, then asking which were changed: the best of three each, in ms.
function farCost() {
  const [pcx, , pcz] = playerPiece(), colours = blocksMessage('blocks').colours, water = blocks.byName.water.id, built = farBuilt();
  const time = b => { const from = performance.now(); for (let i = 0; i < 40; i++) farMesh(world, pcx - 4 - (i % 5), pcz - 9 - Math.floor(i / 5), CHUNK, 4, colours, SEA, water, b); return performance.now() - from; };
  time(null);
  const plain = Math.min(time(null), time(null), time(null)), asked = Math.min(time(built), time(built), time(built));
  return [plain, asked];
}
function chunkChecks() {
  const wrong = [], [pcx, pcy, pcz] = playerPiece();
  const area = parts => {
    let sum = 0;
    for (const q of Object.values(parts)) for (let k = 0; k < q.i.length; k += 6) {
      const at = n => [q.p[q.i[k + n] * 3], q.p[q.i[k + n] * 3 + 1], q.p[q.i[k + n] * 3 + 2]], [a, b, c] = [at(0), at(1), at(2)];
      const e1 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], e2 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
      sum += Math.hypot(e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]);
    }
    return sum;
  };
  const tris = parts => Object.values(parts).reduce((n, q) => n + q.i.length / 3, 0);
  let fewer = 0, same = true;
  for (let dy = -2; dy <= 1; dy++) {
    const one = meshCells(pageCells, pcx, pcy + dy, pcz, CHUNK, false), merged = meshCells(pageCells, pcx, pcy + dy, pcz, CHUNK, true);
    if (Math.abs(area(one) - area(merged)) > 0.01) same = false;
    if (tris(merged) < tris(one)) fewer++;
  }
  if (!same) wrong.push('merged faces cover a different area than single ones');
  if (!fewer) wrong.push('merging made no piece lighter');
  // A flat square slab in the air: its top merges into one quad.
  const sx = pcx * CHUNK + 4, sy = (pcy + 1) * CHUNK + 8, sz = pcz * CHUNK + 4;
  for (let a = 0; a < 4; a++) for (let b = 0; b < 4; b++) world.set(sx + a, sy, sz + b, blocks.byName.planks.id, 'her');
  const slab = meshCells(pageCells, pcx, pcy + 1, pcz, CHUNK, true).solid;
  let tops = 0;
  if (slab) for (let v = 0; v < slab.p.length / 3; v += 4) if (slab.n[v * 3 + 1] > 0.9 && Math.abs(slab.p[v * 3 + 1] - (sy + 1)) < 1e-4) tops++;
  if (tops !== 1) wrong.push('a 4 by 4 slab\'s top made ' + tops + ' quads');
  for (let a = 0; a < 4; a++) for (let b = 0; b < 4; b++) world.set(sx + a, sy, sz + b, AIR, 'her');
  // On the edge between two pieces: both drawn again.
  const ex = pcx * CHUNK, ey = (pcy + 1) * CHUNK + 4, ez = pcz * CHUNK + 5;
  keepChunks(true);
  const k = pcx + ',' + (pcy + 1) + ',' + pcz, kBeside = (pcx - 1) + ',' + (pcy + 1) + ',' + pcz;
  if (!meshes.has(k)) meshChunk(pcx, pcy + 1, pcz);
  if (!meshes.has(kBeside)) meshChunk(pcx - 1, pcy + 1, pcz);
  const was = meshes.get(k), wasBeside = meshes.get(kBeside);
  placer.place(ex, ey, ez, 'brick', 'her');
  const placedRedrawn = meshes.get(k) !== was && meshes.get(kBeside) !== wasBeside;
  const nowBeside = meshes.get(kBeside);
  placer.clear(ex, ey, ez, 'her');
  const brokenRedrawn = meshes.get(kBeside) !== nowBeside;
  if (!placedRedrawn || !brokenRedrawn) wrong.push('a block placed or broken on a piece\'s edge didn\'t draw both pieces again (' + placedRedrawn + ', ' + brokenRedrawn + ')');
  // Far ground: a column's quads cover it once on top, with walls where the ground steps down.
  const colours = blocksMessage('blocks').colours, far = farMesh(world, pcx + 6, pcz + 6, CHUNK, 4, colours, SEA, blocks.byName.water.id);
  let topArea = 0, walls = 0;
  for (let v = 0; v < far.p.length / 3; v += 4) { if (far.n[v * 3 + 1] > 0.9) topArea += 16; else walls++; }
  if (topArea !== CHUNK * CHUNK) wrong.push('far ground covers ' + topArea + ' of ' + CHUNK * CHUNK + ' cells on top');
  if (far.c.some(v => !(v >= 0 && v <= 1))) wrong.push('far ground colours out of range');
  return wrong;
}

// The animation maker in the blueprint world: a joint picked shows its rings on its O; after turns on three axes each
// ring's axis is the part's own axis; the turns are keyed; clips played on a creature's layers.
function makerChecks() {
  const wrong = [], near = (a, b) => a.distanceTo(b) < 1e-4;
  testing = true;
  try { localStorage.removeItem('placer.testFiles'); } catch (e) {}
  maker.open('body');
  if (!maker.on || !bpWorld.on || !maker.st.fig) { wrong.push('opening it in the blueprint world'); testing = false; return wrong; }
  maker.clip('walk'); maker.frameAt(3);
  if (!maker.pickJoint('leftShoulder')) wrong.push('picking her left shoulder');
  if ([...maker.st.fig.body.joints.keys()].some(n => maker.st.fig.body.handles.filter(h => h.userData.joint === n).length > 2)) wrong.push('a joint with more than its O and outer ball');
  if (!near(maker.ringCentre(), maker.jointCentre())) wrong.push('the rings not on the joint O');
  maker.turnRing(0, -40); maker.turnRing(2, 35); maker.turnRing(1, 20);
  const ra = maker.ringAxes(), pa = maker.partAxes();
  if (ra.length !== 3 || ra.some((v, i) => !near(v, pa[i]))) wrong.push('a ring axis off the part axis after three turns');
  if (!near(maker.ringCentre(), maker.jointCentre())) wrong.push('the rings left the joint after turning');
  const key = (maker.st.clip.keys.leftShoulder || []).find(k => k.f === 3), now = maker.st.fig.body.angle('leftShoulder');
  if (!key || key.v.some((v, i) => Math.abs(v - now[i]) > 0.01)) wrong.push('the turn not keyed at the playhead');
  const lim = maker.st.fig.body.joints.get('leftShoulder').limits;
  maker.turnRing(2, 400);
  if (maker.st.fig.body.angle('leftShoulder').some((v, i) => v < lim[i][0] - 1e-6 || v > lim[i][1] + 1e-6)) wrong.push('a ring turned past the joint limits');
  // A new clip keyed on one joint drives that joint alone.
  maker.st.clips.push({ name: 'arm test', kind: 'once', frames: 6, fps: 12, keys: {} });
  maker.clip('arm test'); maker.pickJoint('rightElbow'); maker.turnRing(0, -30);
  if (drives(maker.st.clip).join() !== 'rightElbow') wrong.push('a keyed joint not driven alone: ' + drives(maker.st.clip));
  maker.pickJoint('anchor');
  if (!near(maker.ringCentre(), maker.st.fig.body.diamond.getWorldPosition(new THREE.Vector3()))) wrong.push('the anchor rings not on the diamond');
  maker.close();
  if (maker.on || maker.st.fig) wrong.push('closing it');
  leaveBlueprint();
  // A creature (her body) with walk on layer 0 and aim on 1, aim with the left arm off, then prepare sword swapped onto
  // layer 1, looking at the player.
  const id = placer.creature('body');
  if (id == null) wrong.push('her body as a creature'); else {
    const body = creatureList.get(id).walker.body, anim = creatureList.get(id).anim;
    const on = (n, j) => { const l = anim.layers.get(n); return samplePose(l.clip, l.t)[j].every((v, i) => Math.abs(v - body.angle(j)[i]) < 0.6); };
    const run = () => { for (let i = 0; i < 10; i++) creatureTick(1 / 12); };
    if (placer.playClip(id, 'walk', 0) !== 0 || placer.playClip(id, 'aim', 1) !== 1) wrong.push('playClip on layers 0 and 1');
    run();
    if (!on(0, 'leftHip') || !on(1, 'rightShoulder') || !on(1, 'leftShoulder')) wrong.push('legs not walking or arms not aiming');
    placer.playClip(id, 'aim', 1, { off: ['leftShoulder', 'leftElbow'] }); run();
    if (!on(0, 'leftShoulder') || !on(0, 'leftElbow') || !on(1, 'rightShoulder')) wrong.push('the left arm off on aim not following walk');
    if (placer.playClip(id, 'prepare sword', 1) !== 1 || !placer.lookAt(id, 'player')) wrong.push('the swap or lookAt');
    run();
    if (anim.layers.size !== 2 || anim.layers.get(1).clip.name !== 'prepare sword' || anim.layers.get(0).clip.name !== 'walk' || !on(0, 'leftHip')) wrong.push('walk lost under prepare sword');
    if (!placer.stopLayer(id, 1) || anim.layers.size !== 1 || placer.lookAt(id, null)) wrong.push('stopLayer or lookAt off');
    // Through the calls: her left arm limp, look-at on a level, a weight.
    if (placer.setJoint(id, 'leftShoulder', 'limp', { strength: 0.2, below: true }).length !== 2 || !placer.lookAt(id, 'player', 2) || anim.overrides.get('leftElbow').mode !== 'limp') wrong.push('setJoint limp or lookAt on a layer');
    run();
    if (placer.override(id, ['neck'], 'look', 0.5) !== 1 || placer.override(id, ['leftShoulder', 'leftElbow'], 'limp', 0) !== 2) wrong.push('override weights');
    run();
    if (anim.overrides.size || placer.lookAt(id, null)) wrong.push('a limp weighted to 0 not let go');
    placer.creatureGone(id);
  }
  testing = false;
  return wrong;
}
// Blueprinting in the page: 12 foxes on one graph with 2 picked log alone; ten picks at most, an eleventh letting go of
// the oldest with a warning naming it; Clear and Remove all; picked creatures glow; the window's boxes, wires and Esc.
function blueprintingChecks() {
  const wrong = [];
  testing = true;
  try { localStorage.removeItem('placer.testFiles'); } catch (e) {}
  capture.dropAll();
  const g = guardGraph('selftest_guard', ''), ids = [];
  const box = g.pages[1].nodes.find(n => n.id === 13); box.capture = true;
  for (let i = 0; i < 12; i++) {
    const id = placer.creature('fox', player.pos.x - 4 + (i % 6) * 1.6, player.pos.z + 5 + Math.floor(i / 6) * 1.6, 180, true) ?? placer.creature('fox', undefined, undefined, 180, true);
    if (id != null) { ids.push(id); placer.creatureGraph(id, 'selftest_guard'); }
  }
  blueprinting.use(g);
  const brainOf = id => creatureList.get(id).brain, glowing = id => { const c = creatureList.get(id); return !!(c.glow && c.glow.length && c.glow.every(o => o.parent)); };
  if (ids.length !== 12 || ids.some(id => !brainOf(id) || brainOf(id).graph !== g)) { wrong.push('12 foxes on one graph (' + ids.length + ')'); }
  else {
    placer.capturePick(ids[2]); placer.capturePick(ids[5]);
    for (let s = 0; s < 360; s++) { if (s % 10 === 0) placer.noise(player.pos.x, player.pos.y, player.pos.z + 6, 1); for (const id of ids) brainOf(id).tick(1); }
    const logged = ids.filter(id => brainOf(id).logOf(box).length);
    if (logged.join() !== [ids[2], ids[5]].join()) wrong.push('only the 2 picked logging (' + logged.length + ')');
    const log = brainOf(ids[2]).logOf(box), oldest = log.length ? brainOf(ids[2]).time - log[log.length - 1].t : 0;
    if (!log.length || oldest > CAPTURE_SECONDS) wrong.push('the log after 6 minutes holding more than the last 5 (' + oldest + ' s)');
    if (!glowing(ids[2]) || !glowing(ids[5]) || glowing(ids[0])) wrong.push('picked foxes glowing and the rest not');
    for (let i = 0; i < 10; i++) placer.capturePick(ids[i]);
    const ten = placer.captureList();
    placer.capturePick(ids[10]);
    const left = placer.captureList();
    if (ten.picks.length !== 10 || left.picks.length !== 10 || left.picks.includes(nameOf(ids[2])) || left.picks[9] !== nameOf(ids[10]) || left.warning !== nameOf(ids[2]) + ' removed from tracking'
      || !/^fox_\d{6} removed from tracking$/.test(left.warning)) wrong.push('an 11th pick: ' + JSON.stringify(left));
    if (glowing(ids[2]) || !glowing(ids[10])) wrong.push('the glow going with the oldest and coming on the 11th');
    if (placer.creatureName(ids[11], 'Rusty') !== 'fox_Rusty' || nameOf(ids[11]) !== 'fox_Rusty') wrong.push('a named fox as fox_Rusty');
    blueprinting.open('selftest_guard'); blueprinting.watch(ids[5]); blueprinting.page('Patrol');
    const side = document.querySelector('#bpw [data-a="side"]').textContent;
    if (!side.includes('10 of 10: ') || !side.includes(left.warning)) wrong.push('the capture count, names and warning shown');
    placer.captureClear();
    if (placer.captureList().picks.length !== 10 || ids.some(id => brainOf(id).logs.size)) wrong.push('Clear keeping the picks with an empty log');
    document.querySelector('#bpw [data-drop="' + ids[5] + '"]').click();
    if (placer.captureList().picks.includes(nameOf(ids[5])) || glowing(ids[5]) || placer.captureList().picks.length !== 9) wrong.push('one let go from its row');
    placer.captureDropAll(); blueprinting.draw();
    if (placer.captureList().picks.length || ids.some(id => brainOf(id).logs.size || glowing(id)) || !document.querySelector('#bpw [data-a="side"]').textContent.includes('0 of 10')) wrong.push('Remove all leaving 0 of 10, no log and no glow');
    // The window: each box with INPUT and SETTINGS, plain wires (no words on them), every wire drawn; Esc closes it.
    const hear = blueprinting.box(12), walk = (blueprinting.page('Investigate'), blueprinting.box(3));
    const heads = b => [...b.querySelectorAll('.ns .sh')].map(h => h.firstChild.textContent).join();
    if (!hear || !walk || heads(hear) !== 'INPUT,SETTINGS' || heads(walk) !== 'INPUT,SETTINGS') wrong.push('boxes with INPUT and SETTINGS');
    const svg = document.querySelector('#bpw [data-a="wires"]');
    if (blueprinting.wireCount() !== g.pages[0].wires.length || svg.querySelector('text') || svg.textContent.trim()) wrong.push('plain wires, each drawn (' + blueprinting.wireCount() + ')');
    for (const z of [1, 0.9]) for (const name of ['Investigate', 'Patrol', 'Look around']) {
      blueprinting.st.view = { x: 0, y: 0, z }; blueprinting.page(name);
      for (const f of blueprinting.wireFaults()) wrong.push(name + ' at ' + z + ': ' + f);
    }
    blueprinting.st.view = { x: 0, y: 0, z: 1 };
    if (!document.getElementById('bpw').classList.contains('movable') || !document.querySelector('#bpw .wgrip')) wrong.push('the window moved and resized like the others');
    dispatchEvent(new KeyboardEvent('keydown', { code: 'Escape', key: 'Escape' }));
    if (blueprinting.on || !document.getElementById('bpw').hidden) wrong.push('Esc closing it');
  }
  for (const id of ids) placer.creatureGone(id);
  graphLib.delete('selftest_guard');
  testing = false;
  return wrong;
}
window.placerSelfTest = selfTest;
if (params.has('selftest')) setTimeout(() => console.log(selfTest()), 600);
